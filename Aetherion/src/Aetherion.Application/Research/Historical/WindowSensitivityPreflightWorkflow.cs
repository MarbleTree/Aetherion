using System.Collections.Immutable;
using Aetherion.Analysis.Contracts;
using Aetherion.Application.HistoricalData;
using Aetherion.Domain.Entities;
using Aetherion.MarketData.Contracts;
using Aetherion.MarketData.Historical;
using Aetherion.MarketData.Validation;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;

namespace Aetherion.Application.Research.Historical;

public enum WindowSensitivityPreflightCheckpoint
{
    BeforeImport = 0,
    AfterImport = 1,
    BeforeCandidate = 2,
    BeforeCellPreparation = 3,
    DuringSupportReconciliation = 4,
    DuringCommonSupportConstruction = 5,
    BeforeIdentity = 6,
    BeforePublication = 7,
}

public sealed class WindowSensitivityPreflightRequest
{
    public WindowSensitivityPreflightRequest(
        string historicalDataStoreDirectory,
        WindowSensitivitySpecificationRequest specificationRequest,
        WindowSensitivityResourcePolicy? effectiveResourcePolicy = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historicalDataStoreDirectory);
        ArgumentNullException.ThrowIfNull(specificationRequest);
        HistoricalDataStoreDirectory = historicalDataStoreDirectory;
        SpecificationRequest = specificationRequest;
        EffectiveResourcePolicy = effectiveResourcePolicy ?? specificationRequest.ResourcePolicy;
        if (!EffectiveResourcePolicy.IsNoGreaterThan(specificationRequest.ResourcePolicy))
        {
            throw new ArgumentException("Effective preflight resource policy may only lower the specification limits.", nameof(effectiveResourcePolicy));
        }
    }

    public string HistoricalDataStoreDirectory { get; }
    public WindowSensitivitySpecificationRequest SpecificationRequest { get; }
    public WindowSensitivityResourcePolicy EffectiveResourcePolicy { get; }
}

public sealed class WindowSensitivityPreflightWorkflow
{
    private const string DiagnosticPrefix = "aetherion.a2.window_preflight.";
    private readonly ObservationDomainPreparationWorkflow preparationWorkflow = new();
    private readonly Action<WindowSensitivityPreflightCheckpoint, CancellationToken> checkpoint;

    public WindowSensitivityPreflightWorkflow()
        : this(static (_, token) => token.ThrowIfCancellationRequested())
    {
    }

    internal WindowSensitivityPreflightWorkflow(Action<WindowSensitivityPreflightCheckpoint, CancellationToken> checkpoint)
    {
        ArgumentNullException.ThrowIfNull(checkpoint);
        this.checkpoint = checkpoint;
    }

    public async Task<WindowSensitivityPreflightResult> PrepareAsync(
        WindowSensitivityPreflightRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await PrepareCoreAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (OverflowException)
        {
            return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, null, "retention_arithmetic_overflow");
        }
    }

    private async Task<WindowSensitivityPreflightResult> PrepareCoreAsync(
        WindowSensitivityPreflightRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        WindowSensitivitySpecificationRequest specificationRequest = request.SpecificationRequest;
        WindowSensitivityResourcePolicy resources = request.EffectiveResourcePolicy;
        checkpoint(WindowSensitivityPreflightCheckpoint.BeforeImport, cancellationToken);
        if (!Path.IsPathFullyQualified(request.HistoricalDataStoreDirectory))
        {
            return Failure(WindowSensitivityPreflightLifecycleStatus.InvalidRequest, null, "invalid_store_path");
        }
        if (specificationRequest.ExceptionalCalendarClosures.Length > resources.MaximumCalendarDateTraversal)
        {
            return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, null, "exceptional_closure_limit");
        }
        HistoricalDatasetStoredImport imported;
        try
        {
            imported = await new HistoricalDatasetArtifactStore(request.HistoricalDataStoreDirectory)
                .GetAsync(specificationRequest.Source.HistoricalImportId, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (CorruptHistoricalDatasetArtifactException)
        {
            return Failure(WindowSensitivityPreflightLifecycleStatus.ImportCorrupt, null, "verified_import_corrupt");
        }
        catch (HistoricalDatasetArtifactStoreException)
        {
            return Failure(WindowSensitivityPreflightLifecycleStatus.ImportUnavailable, null, "verified_import_unavailable");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failure(WindowSensitivityPreflightLifecycleStatus.ImportUnavailable, null, "verified_import_unavailable");
        }

        checkpoint(WindowSensitivityPreflightCheckpoint.AfterImport, cancellationToken);
        string? mismatch = FindSourceMismatch(imported, specificationRequest);
        if (mismatch is not null)
        {
            return Failure(WindowSensitivityPreflightLifecycleStatus.SourceIdentityMismatch, null, mismatch);
        }

        ObservationDomainPreparationRequest admissionRequest = CreateAdmissionRequest(request.HistoricalDataStoreDirectory, specificationRequest);
        ObservationDomainPreparationResult? admissionFailure = preparationWorkflow.TryCreateAdmittedDataset(
            imported,
            admissionRequest,
            cancellationToken,
            out HistoricalResearchDataset? dataset);
        if (admissionFailure is not null)
        {
            return Failure(MapFatalStatus(admissionFailure.Status), null, MapFatalCode(admissionFailure));
        }
        ArgumentNullException.ThrowIfNull(dataset);

        ImmutableArray<WindowSensitivityScheduledOrigin> candidateSchedule;
        try
        {
            candidateSchedule = WindowSensitivityCandidateScheduler.Resolve(
                dataset.Calendar,
                specificationRequest.OriginSchedule,
                resources,
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (WindowSensitivityResourceLimitException exception)
        {
            return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, null, exception.Code);
        }
        catch (Exception exception) when (exception is NotSupportedException or ArgumentOutOfRangeException)
        {
            return Failure(WindowSensitivityPreflightLifecycleStatus.UnsupportedCalendar, null, "calendar_range_unsupported");
        }

        if (candidateSchedule.Length > resources.MaximumCandidateOrigins
            || checked((long)candidateSchedule.Length * WindowSensitivityConfiguration.FixedMatrix.Length) > resources.MaximumConfigurationRecords)
        {
            return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, null, "candidate_or_configuration_limit");
        }

        WindowSensitivitySpecification specification;
        try
        {
            specification = new WindowSensitivitySpecification(specificationRequest, candidateSchedule, resources);
        }
        catch (ArgumentException)
        {
            return Failure(WindowSensitivityPreflightLifecycleStatus.InvalidRequest, null, "resolved_schedule_invalid");
        }

        WindowSensitivityPreflightRetentionCounts expectedCounts = CalculateExpectedCounts(candidateSchedule.Length, resources);
        if (expectedCounts.ConfigurationRecords > resources.MaximumConfigurationRecords
            || expectedCounts.OriginPopulationRecords > resources.MaximumOriginPopulationRecords
            || expectedCounts.ExpectedSupportStates > resources.MaximumExpectedSupportStates)
        {
            return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, specification, "expected_record_limit");
        }

        List<WindowSensitivityCandidatePreflight> candidates = new(candidateSchedule.Length);
        long fittingSnapshots = 0;
        long fittingEntries = 0;
        long fittingSnapshotReferences = 0;
        long prospectiveTargetReferences = 0;
        long warmupEntries = 0;
        long populationRecords = 0;
        long supportStates = 0;
        long supportOperandOccurrences = 0;
        long temporarySupportIndexOperandOccurrences = 0;
        long peakTemporarySupportIndexEntries = 0;
        long diagnosticReferences = 0;
        long warningReferences = 0;
        long temporaryPreparationEntries = 0;
        ImmutableArray<HistoricalDatasetObservation> sourceObservations = imported.Result.Observations;
        for (int candidateIndex = 0; candidateIndex < candidateSchedule.Length; candidateIndex++)
        {
            checkpoint(WindowSensitivityPreflightCheckpoint.BeforeCandidate, cancellationToken);
            WindowSensitivityScheduledOrigin scheduledOrigin = candidateSchedule[candidateIndex];
            int originIndex = DescriptiveExperimentPreflightWorkflow.FindObservationIndex(sourceObservations, scheduledOrigin.SessionDate);
            DateTimeOffset? cutoff = null;
            string? candidateExclusion = null;
            if (originIndex < 0)
            {
                candidateExclusion = DiagnosticPrefix + "candidate_observation_missing";
            }
            else if (specification.AdmissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime)
            {
                HistoricalDatasetObservation origin = sourceObservations[originIndex];
                if (!origin.DataAvailableAtUtc.HasValue || origin.DataAvailableAtUtc.Value.Offset != TimeSpan.Zero)
                {
                    candidateExclusion = DiagnosticPrefix + "origin_cutoff_evidence_missing";
                }
                else
                {
                    cutoff = origin.DataAvailableAtUtc.Value;
                }
            }

            ImmutableArray<WindowSensitivityConfigurationPreflight>.Builder cells = ImmutableArray.CreateBuilder<WindowSensitivityConfigurationPreflight>(16);
            WindowSensitivityFittingSupportSnapshot?[] windowSnapshots = new WindowSensitivityFittingSupportSnapshot?[4];
            for (int configurationIndex = 0; configurationIndex < 16; configurationIndex++)
            {
                checkpoint(WindowSensitivityPreflightCheckpoint.BeforeCellPreparation, cancellationToken);
                WindowSensitivityConfiguration configuration = WindowSensitivityConfiguration.FixedMatrix[configurationIndex];
                if (candidateExclusion is not null)
                {
                    cells.Add(Excluded(configuration, candidateExclusion, "OriginUnavailable", null, [], [], false));
                    continue;
                }

                WindowSensitivityWindowDefinition window = configuration.Window;
                ObservationDomainPreparationRequest configurationRequest = CreateConfigurationRequest(
                    request.HistoricalDataStoreDirectory,
                    specificationRequest,
                    scheduledOrigin.SessionDate,
                    cutoff,
                    configuration);
                ObservationDomainPreparationResult prepared = preparationWorkflow.PrepareAdmittedDatasetForPreflight(dataset!, configurationRequest, cancellationToken);
                int? admittedCount = prepared.EligibleObservationCount;
                if (prepared.Series is ObservationDomainSeries preparedSeries)
                {
                    temporaryPreparationEntries = checked(temporaryPreparationEntries
                        + preparedSeries.FittingValues.Length
                        + preparedSeries.WarmupValues.Length);
                    if (temporaryPreparationEntries > resources.MaximumTemporaryPreparationMappingValueEntries)
                    {
                        return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, specification, "temporary_preparation_limit");
                    }
                }
                if (window.Policy == WindowSensitivityWindowPolicy.ExpandingHistory)
                {
                    if (admittedCount is null)
                    {
                        if (prepared.Status == ObservationDomainPreparationStatus.ResourceLimit)
                        {
                            return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, specification, "prepared_observation_limit");
                        }
                        return Failure(WindowSensitivityPreflightLifecycleStatus.SupportIntegrityFailure, specification, "authoritative_admission_count_unavailable");
                    }

                    if (prepared.Status == ObservationDomainPreparationStatus.MissingSessionsRejected)
                    {
                        cells.Add(Excluded(configuration, DiagnosticPrefix + "gap_policy_exclusion", prepared.Status.ToString(), admittedCount, [], [], false));
                        continue;
                    }
                    if (IsExpandingMinimumNotMet(configuration, prepared.Status, admittedCount, specification.ExpandingExperimentalMinimum))
                    {
                        cells.Add(Excluded(configuration, DiagnosticPrefix + "expanding_minimum_not_met", "ExpandingMinimumNotMet", admittedCount, [], [], false));
                        continue;
                    }

                    if (admittedCount.Value > resources.MaximumExpandingFittingObservations)
                    {
                        return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, specification, "expanding_fitting_observation_limit");
                    }
                    if (admittedCount.Value > resources.MaximumPreparedObservations)
                    {
                        return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, specification, "prepared_observation_limit");
                    }
                }

                if (prepared.Status == ObservationDomainPreparationStatus.Ready)
                {
                    ObservationDomainSeries series = prepared.Series!;
                    long preparedObservationCount = checked((long)series.FittingValues.Length + series.WarmupValues.Length);
                    if (preparedObservationCount > resources.MaximumPreparedObservations)
                    {
                        return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, specification, "prepared_observation_limit");
                    }
                    if (admittedCount != series.FittingValues.Length && window.Policy == WindowSensitivityWindowPolicy.ExpandingHistory)
                    {
                        return Failure(WindowSensitivityPreflightLifecycleStatus.SupportIntegrityFailure, specification, "authoritative_admission_count_mismatch");
                    }
                    int windowIndex = configurationIndex / 4;
                    WindowSensitivityFittingSupportSnapshot snapshot = windowSnapshots[windowIndex] ??= new WindowSensitivityFittingSupportSnapshot(window, series, cancellationToken);
                    if (!DirectSupportMatches(snapshot, window, series, cancellationToken))
                    {
                        return Failure(WindowSensitivityPreflightLifecycleStatus.SupportIntegrityFailure, specification, "fitting_support_mismatch");
                    }
                    string warmupIdentity = WindowSensitivityIdentity.CalculateWarmupSupportIdentity(
                        snapshot.FittingSupportIdentity,
                        series.WarmupValues,
                        series.WarmupMappings,
                        cancellationToken);
                    WindowSensitivityWarmupSupport warmup = new(
                        snapshot.FittingSupportIdentity,
                        series.WarmupValues,
                        series.WarmupMappings,
                        cancellationToken);
                    if (warmup.WarmupSupportIdentity != warmupIdentity)
                    {
                        return Failure(WindowSensitivityPreflightLifecycleStatus.SupportIntegrityFailure, specification, "warmup_support_identity_mismatch");
                    }
                    (ImmutableArray<string> diagnosticCodes, bool diagnosticsTruncated) = Summarize(prepared.Diagnostics.Select(item => item.Code));
                    (ImmutableArray<string> warningCodes, bool warningsTruncated) = Summarize(prepared.Diagnostics
                        .Where(item => item.Severity == ObservationDomainDiagnosticSeverity.Warning)
                        .Select(item => item.Code));
                    if (!TryAdd(ref diagnosticReferences, checked((long)diagnosticCodes.Length + warningCodes.Length), resources.MaximumDiagnosticReferenceOccurrences)
                        || !TryAdd(ref warningReferences, warningCodes.Length, resources.MaximumWarningReferenceOccurrences))
                    {
                        return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, specification, "diagnostic_reference_limit");
                    }
                    int omittedPrefix = window.Policy == WindowSensitivityWindowPolicy.ExpandingHistory
                        ? configuration.ExpectedExpandingOmittedPrefix
                        : 0;
                    int expectedLength = checked(series.FittingValues.Length - omittedPrefix);
                    cells.Add(new WindowSensitivityConfigurationPreflight(
                        configuration,
                        WindowSensitivityEligibilityStatus.Eligible,
                        "Ready",
                        null,
                        series.FittingValues.Length,
                        snapshot,
                        warmup,
                        expectedLength,
                        omittedPrefix,
                        diagnosticCodes,
                        diagnosticsTruncated,
                        warningCodes,
                        warningsTruncated));
                    continue;
                }

                if (DescriptiveExperimentPreflightWorkflow.IsCandidateExclusion(prepared.Status))
                {
                    string reason = MapExclusion(prepared.Status);
                    (ImmutableArray<string> diagnosticCodes, bool diagnosticsTruncated) = Summarize(prepared.Diagnostics.Select(item => item.Code));
                    (ImmutableArray<string> warningCodes, bool warningsTruncated) = Summarize(prepared.Diagnostics
                        .Where(item => item.Severity == ObservationDomainDiagnosticSeverity.Warning)
                        .Select(item => item.Code));
                    if (!TryAdd(ref diagnosticReferences, checked((long)diagnosticCodes.Length + warningCodes.Length), resources.MaximumDiagnosticReferenceOccurrences)
                        || !TryAdd(ref warningReferences, warningCodes.Length, resources.MaximumWarningReferenceOccurrences))
                    {
                        return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, specification, "diagnostic_reference_limit");
                    }
                    cells.Add(Excluded(configuration, reason, prepared.Status.ToString(), admittedCount, diagnosticCodes, warningCodes, diagnosticsTruncated, warningsTruncated));
                    continue;
                }
                return Failure(MapFatalStatus(prepared.Status), specification, MapFatalCode(prepared));
            }

            for (int windowIndex = 0; windowIndex < 4; windowIndex++)
            {
                checkpoint(WindowSensitivityPreflightCheckpoint.DuringSupportReconciliation, cancellationToken);
                if (windowSnapshots[windowIndex] is not null)
                {
                    fittingSnapshots = checked(fittingSnapshots + 1);
                    fittingEntries = checked(fittingEntries + windowSnapshots[windowIndex]!.AdmittedFittingCount);
                    prospectiveTargetReferences = checked(prospectiveTargetReferences + windowSnapshots[windowIndex]!.ProspectiveTargets.Length);
                }
            }

            for (int configurationIndex = 0; configurationIndex < 16; configurationIndex++)
            {
                WindowSensitivityConfigurationPreflight cell = cells[configurationIndex];
                if (cell.FittingSupport is not null) fittingSnapshotReferences = checked(fittingSnapshotReferences + 1);
                if (cell.WarmupSupport is not null) warmupEntries = checked(warmupEntries + cell.WarmupSupport.Values.Length);
            }
            if (fittingSnapshots > resources.MaximumFittingSnapshots
                || fittingEntries > resources.MaximumFittingMappingValueEntries
                || warmupEntries > resources.MaximumWarmupMappingValueEntries)
            {
                return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, specification, "support_retention_limit");
            }

            ImmutableArray<WindowSensitivityConfigurationPreflight> immutableCells = cells.ToImmutable();
            ImmutableArray<WindowPopulationEligibility> populations = BuildPopulationEligibility(immutableCells, specification, scheduledOrigin);
            ImmutableArray<WindowExpectedComparisonSupport> expectedSupports;
            try
            {
                expectedSupports = BuildExpectedSupports(
                    immutableCells,
                    resources,
                    ref supportOperandOccurrences,
                    ref temporarySupportIndexOperandOccurrences,
                    ref peakTemporarySupportIndexEntries,
                    cancellationToken);
            }
            catch (WindowSensitivityResourceLimitException exception)
            {
                return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, specification, exception.Code);
            }
            supportStates = checked(supportStates + expectedSupports.Length);
            populationRecords = checked(populationRecords + populations.Length);
            if (supportStates > resources.MaximumExpectedSupportStates || populationRecords > resources.MaximumOriginPopulationRecords)
            {
                return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, specification, "support_or_population_record_limit");
            }

            ImmutableArray<string>.Builder exclusionReasons = ImmutableArray.CreateBuilder<string>();
            foreach (WindowSensitivityConfigurationPreflight cell in immutableCells)
            {
                if (cell.ExclusionReasonCode is not null && !exclusionReasons.Contains(cell.ExclusionReasonCode)) exclusionReasons.Add(cell.ExclusionReasonCode);
            }
            if (!TryAdd(ref diagnosticReferences, exclusionReasons.Count, resources.MaximumDiagnosticReferenceOccurrences))
            {
                return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, specification, "diagnostic_reference_limit");
            }
            candidates.Add(new WindowSensitivityCandidatePreflight(
                specification,
                scheduledOrigin,
                cutoff,
                immutableCells,
                populations,
                expectedSupports,
                exclusionReasons,
                cancellationToken));
        }

        long fittingDecimalEntries = fittingEntries;
        long fittingMappingReferences = fittingEntries;
        long warmupDecimalEntries = warmupEntries;
        long warmupMappingReferences = warmupEntries;
        long supportPointObjects = candidates.Sum(candidate => candidate.ExpectedSupports.Sum(support => (long)support.OrderedKeys.Length));
        long supportKeyReferences = supportPointObjects;
        long supportSourceMappingReferences = supportOperandOccurrences;
        long supportConfigurationReferences = supportOperandOccurrences;
        WindowSensitivityPreflightRetentionCounts actualCounts = new(
            candidates.Count,
            checked((long)candidates.Count * 16),
            fittingSnapshots,
            fittingEntries,
            warmupEntries,
            populationRecords,
            supportStates,
            fittingSnapshotReferences,
            fittingDecimalEntries,
            fittingMappingReferences,
            warmupDecimalEntries,
            warmupMappingReferences,
            prospectiveTargetReferences,
            supportPointObjects,
            supportKeyReferences,
            supportOperandOccurrences,
            supportSourceMappingReferences,
            supportConfigurationReferences,
            diagnosticReferences,
            warningReferences,
            temporaryPreparationEntries,
            temporaryPreparationEntries,
            temporaryPreparationEntries,
            temporarySupportIndexOperandOccurrences)
        {
            PeakTemporarySupportIndexOperandEntries = peakTemporarySupportIndexEntries,
        };
        if (actualCounts.ConfigurationRecords > resources.MaximumConfigurationRecords
            || actualCounts.ExpectedSupportOperandOccurrences > resources.MaximumExpectedSupportOperandOccurrences
            || actualCounts.TemporarySupportIndexOperandOccurrences > resources.MaximumExpectedSupportOperandOccurrences
            || actualCounts.ExpectedSupportOperandOccurrences > resources.MaximumExpectedSupportOperandOccurrences - actualCounts.TemporarySupportIndexOperandOccurrences)
        {
            return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, specification, "preflight_retention_limit");
        }

        checkpoint(WindowSensitivityPreflightCheckpoint.BeforeIdentity, cancellationToken);
        ImmutableArray<WindowSensitivityCandidatePreflight> immutableCandidates = candidates.ToImmutableArray();
        string preflightIdentity = WindowSensitivityIdentity.CalculatePreflightIdentity(specification, immutableCandidates, expectedCounts, actualCounts);
        checkpoint(WindowSensitivityPreflightCheckpoint.BeforePublication, cancellationToken);
        return WindowSensitivityPreflightResult.Completed(specification, immutableCandidates, expectedCounts, actualCounts, preflightIdentity);
    }

    internal static ObservationDomainPreparationRequest CreateAdmissionRequest(string store, WindowSensitivitySpecificationRequest request) => new(
        store,
        request.Source.HistoricalImportId,
        request.Source.Instrument.InstrumentId,
        request.CalendarIdentifier,
        request.CalendarVersion,
        request.AdmissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime ? HistoricalResearchMode.StrictPointInTime : HistoricalResearchMode.Retrospective,
        request.OriginSchedule.StartDateInclusive,
        request.AdmissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime ? DateTimeOffset.UnixEpoch : null,
        ObservationWindowPolicy.RollingObservationCount,
        63,
        0,
        request.MissingSessionPolicy,
        request.AcceptQualityWarnings);

    internal static ObservationDomainPreparationRequest CreateConfigurationRequest(
        string store,
        WindowSensitivitySpecificationRequest request,
        DateOnly origin,
        DateTimeOffset? cutoff,
        WindowSensitivityConfiguration configuration) => new(
        store,
        request.Source.HistoricalImportId,
        request.Source.Instrument.InstrumentId,
        request.CalendarIdentifier,
        request.CalendarVersion,
        request.AdmissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime ? HistoricalResearchMode.StrictPointInTime : HistoricalResearchMode.Retrospective,
        origin,
        cutoff,
        configuration.Window.Policy == WindowSensitivityWindowPolicy.RollingObservationCount
            ? ObservationWindowPolicy.RollingObservationCount
            : ObservationWindowPolicy.ExpandingHistory,
        configuration.Window.FittingCount,
        configuration.Window.Policy == WindowSensitivityWindowPolicy.RollingObservationCount
            ? configuration.RequiredRollingWarmup
            : 0,
        request.MissingSessionPolicy,
        request.AcceptQualityWarnings);

    private static WindowSensitivityConfigurationPreflight Excluded(
        WindowSensitivityConfiguration configuration,
        string reason,
        string status,
        int? admittedCount,
        IEnumerable<string> diagnostics,
        IEnumerable<string> warnings,
        bool diagnosticsTruncated,
        bool warningsTruncated = false) => new(
            configuration,
            WindowSensitivityEligibilityStatus.Excluded,
            status,
            reason,
            admittedCount,
            null,
            null,
            0,
            0,
            diagnostics,
            diagnosticsTruncated,
            warnings,
            warningsTruncated);

    private static string MapExclusion(ObservationDomainPreparationStatus status) => status switch
    {
        ObservationDomainPreparationStatus.OriginInvalid => DiagnosticPrefix + "origin_invalid",
        ObservationDomainPreparationStatus.OriginUnavailable => DiagnosticPrefix + "origin_unavailable_at_cutoff",
        ObservationDomainPreparationStatus.InsufficientHistory => DiagnosticPrefix + "insufficient_fitting_history",
        ObservationDomainPreparationStatus.InsufficientWarmup => DiagnosticPrefix + "insufficient_warmup_history",
        ObservationDomainPreparationStatus.MissingSessionsRejected => DiagnosticPrefix + "gap_policy_exclusion",
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };

    private static WindowSensitivityPreflightLifecycleStatus MapFatalStatus(ObservationDomainPreparationStatus status) => status switch
    {
        ObservationDomainPreparationStatus.UnsupportedCalendar => WindowSensitivityPreflightLifecycleStatus.UnsupportedCalendar,
        ObservationDomainPreparationStatus.ResourceLimit => WindowSensitivityPreflightLifecycleStatus.ResourceLimit,
        _ => WindowSensitivityPreflightLifecycleStatus.SourceRejected,
    };

    private static string MapFatalCode(ObservationDomainPreparationResult result) => result.Status switch
    {
        ObservationDomainPreparationStatus.UnsupportedCalendar => DiagnosticPrefix + "calendar_unsupported",
        ObservationDomainPreparationStatus.ResourceLimit => DiagnosticPrefix + "prepared_observation_limit",
        ObservationDomainPreparationStatus.ImportRejected => DiagnosticPrefix + "source_admission_rejected",
        _ => DiagnosticPrefix + "source_admission_invalid",
    };

    private static WindowSensitivityPreflightResult Failure(WindowSensitivityPreflightLifecycleStatus status, WindowSensitivitySpecification? specification, string code) =>
        WindowSensitivityPreflightResult.Failure(status, specification, DiagnosticPrefix + code);

    internal static string? FindSourceMismatch(HistoricalDatasetStoredImport imported, WindowSensitivitySpecificationRequest request)
    {
        HistoricalDatasetImportResult result = imported.Result;
        HistoricalDatasetImportSpecification actual = result.Specification;
        DescriptiveExperimentSourceReference expected = request.Source;
        if (imported.ImportId != expected.HistoricalImportId) return "import_id_mismatch";
        if (result.ResearchFingerprint.Value != expected.ContentFingerprint) return "content_fingerprint_mismatch";
        if (result.SourceSha256 != expected.SourceChecksumSha256) return "source_checksum_mismatch";
        Instrument instrument = actual.Instrument;
        if (instrument.InstrumentId != expected.Instrument.InstrumentId || instrument.Symbol != expected.Instrument.Symbol
            || instrument.Exchange != expected.Instrument.Exchange || instrument.Currency != expected.Instrument.Currency
            || instrument.AssetType != expected.Instrument.AssetType) return "instrument_mismatch";
        if (actual.SourceIdentifier != expected.SourceIdentifier || actual.DatasetIdentifier != expected.DatasetIdentifier) return "source_provenance_mismatch";
        if (actual.PriceAdjustmentPolicy != expected.PriceAdjustmentPolicy || actual.ProviderAdjustmentMethodology != expected.AdjustmentMethodology) return "price_adjustment_mismatch";
        if (actual.AvailabilityPolicy.ToString() != expected.AvailabilityPolicyIdentifier) return "availability_policy_mismatch";
        if (actual.ProviderRevisionIdentifier != expected.SourceRevisionIdentifier || actual.SourceRetrievedAtUtc != expected.SourceRetrievedAtUtc) return "source_revision_or_retrieval_mismatch";
        if (actual.CalendarIdentifier != request.CalendarIdentifier || actual.CalendarVersion != request.CalendarVersion) return "calendar_identity_mismatch";
        if (!actual.ExceptionalCalendarClosures.SequenceEqual(request.ExceptionalCalendarClosures)) return "calendar_closures_mismatch";
        if (result.ReadinessAssessment.HistoricalEvidenceIndependentlyVerified != expected.HistoricalEvidenceIndependentlyVerified) return "historical_evidence_mismatch";
        if (expected.PriceBasisIdentifier != ObservationDomainSeriesMetadata.PriceBasisIdentifier) return "price_basis_mismatch";
        return null;
    }

    private static ImmutableArray<WindowPopulationEligibility> BuildPopulationEligibility(
        ImmutableArray<WindowSensitivityConfigurationPreflight> cells,
        WindowSensitivitySpecification specification,
        WindowSensitivityScheduledOrigin origin)
    {
        List<(string Key, bool Eligible)> populationEvidence = new(57);
        bool Eligible(int windowIndex, int transformationIndex) => cells[(windowIndex * 4) + transformationIndex].EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible;
        for (int index = 0; index < 16; index++) populationEvidence.Add((WindowSensitivityPopulationKeys.FixedKeys[index], cells[index].EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible));
        for (int windowIndex = 0; windowIndex < 4; windowIndex++)
        {
            populationEvidence.Add((WindowSensitivityPopulationKeys.FixedKeys[16 + windowIndex], Enumerable.Range(0, 4).All(transformation => Eligible(windowIndex, transformation))));
        }
        int populationIndex = 20;
        for (int windowIndex = 0; windowIndex < 4; windowIndex++)
        for (int transformation = 1; transformation < 4; transformation++)
            populationEvidence.Add((WindowSensitivityPopulationKeys.FixedKeys[populationIndex++], Eligible(windowIndex, 0) && Eligible(windowIndex, transformation)));
        foreach (int windowIndex in new[] { 0, 2, 3 })
        for (int transformation = 0; transformation < 4; transformation++)
            populationEvidence.Add((WindowSensitivityPopulationKeys.FixedKeys[populationIndex++], Eligible(windowIndex, transformation) && Eligible(1, transformation)));
        foreach (int windowIndex in new[] { 0, 2, 3 })
        for (int transformation = 0; transformation < 4; transformation++)
            populationEvidence.Add((WindowSensitivityPopulationKeys.FixedKeys[populationIndex++], Eligible(windowIndex, transformation) && Eligible(1, transformation)));
        populationEvidence.Add((WindowSensitivityPopulationKeys.FixedKeys[populationIndex], cells.All(cell => cell.EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible)));
        return populationEvidence.Select(population => new WindowPopulationEligibility(
            population.Key,
            population.Eligible,
            WindowSensitivityIdentity.CalculatePopulationIdentity(
                specification.SpecificationIdentity,
                origin.ScheduleOrdinal,
                origin.SessionDate,
                population.Key,
                population.Eligible))).ToImmutableArray();
    }

    private static ImmutableArray<WindowExpectedComparisonSupport> BuildExpectedSupports(
        ImmutableArray<WindowSensitivityConfigurationPreflight> cells,
        WindowSensitivityResourcePolicy resources,
        ref long retainedOperandOccurrences,
        ref long temporarySupportIndexOperandOccurrences,
        ref long peakTemporarySupportIndexEntries,
        CancellationToken cancellationToken)
    {
        ImmutableArray<WindowExpectedComparisonSupport>.Builder supports = ImmutableArray.CreateBuilder<WindowExpectedComparisonSupport>(88);
        foreach (string supportKey in WindowExpectedSupportKeys.ForCandidate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            WindowExpectedSupportDefinition definition = WindowExpectedSupportKeys.GetDefinition(supportKey);
            WindowExpectedSupportRole role = definition.Role;
            WindowSupportDomain domain = definition.Domain;
            int[] configurationIndexes = definition.ConfigurationIndexes.ToArray();

            bool allEligible = configurationIndexes.All(index => cells[index].EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible);
            ImmutableArray<WindowExpectedSupportPoint> keys = [];
            WindowExpectedSupportState state;
            string? unavailable = null;
            if (!allEligible)
            {
                state = WindowExpectedSupportState.Unavailable;
                unavailable = "required_configuration_ineligible";
            }
            else
            {
                int stencilWidth = domain switch
                {
                    WindowSupportDomain.Levels or WindowSupportDomain.EndpointAlignedResiduals => 1,
                    WindowSupportDomain.FirstDifferences => 2,
                    WindowSupportDomain.SecondDifferences => 3,
                    _ => throw new ArgumentOutOfRangeException(nameof(domain)),
                };
                Dictionary<string, ExpectedSupportPointTemplate>[] indexed = new Dictionary<string, ExpectedSupportPointTemplate>[configurationIndexes.Length];
                long retainedIndexEntries = 0;
                for (int index = 0; index < configurationIndexes.Length; index++)
                {
                    int configurationIndex = configurationIndexes[index];
                    indexed[index] = BuildExpectedPointTemplates(
                        cells[configurationIndex],
                        configurationIndex,
                        domain,
                        ref temporarySupportIndexOperandOccurrences,
                        retainedIndexEntries,
                        ref peakTemporarySupportIndexEntries,
                        retainedOperandOccurrences,
                        resources.MaximumExpectedSupportOperandOccurrences,
                        cancellationToken);
                    retainedIndexEntries = checked(retainedIndexEntries + (long)indexed[index].Count * stencilWidth);
                }
                ImmutableArray<WindowExpectedSupportPoint>.Builder intersection = ImmutableArray.CreateBuilder<WindowExpectedSupportPoint>();
                foreach (KeyValuePair<string, ExpectedSupportPointTemplate> first in indexed[0].OrderBy(entry => entry.Key, StringComparer.Ordinal))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!indexed.Skip(1).All(map => map.ContainsKey(first.Key))) continue;
                    ImmutableArray<WindowExpectedSupportOperand>.Builder operands = ImmutableArray.CreateBuilder<WindowExpectedSupportOperand>();
                    foreach (Dictionary<string, ExpectedSupportPointTemplate> map in indexed)
                    {
                        foreach (ExpectedTemplateOperand operand in map[first.Key].Operands)
                        {
                            operands.Add(new WindowExpectedSupportOperand(
                                operand.ConfigurationIndex,
                                operand.ExpectedResultSeriesLocalIndex,
                                operand.TransformedValueOperandLocalIndex,
                                operand.FittingRelativeCoordinate,
                                operand.ExpectedNumericalEvaluationCoordinate,
                                operand.ExpectedAvailabilityCoordinate,
                                operand.SourceMapping));
                        }
                    }
                    if (!TryAdd(ref retainedOperandOccurrences, operands.Count, resources.MaximumExpectedSupportOperandOccurrences)
                        || temporarySupportIndexOperandOccurrences > resources.MaximumExpectedSupportOperandOccurrences - retainedOperandOccurrences)
                    {
                        throw new WindowSensitivityResourceLimitException("expected_support_operand_limit");
                    }
                    intersection.Add(new WindowExpectedSupportPoint(first.Key, operands));
                }
                keys = intersection.ToImmutable();
                state = keys.IsEmpty ? WindowExpectedSupportState.DefinedEmpty : WindowExpectedSupportState.Available;
            }
            ImmutableArray<int> immutableIndexes = configurationIndexes.ToImmutableArray();
            string identity = WindowSensitivityIdentity.CalculateExpectedSupportIdentity(
                supportKey,
                role,
                domain,
                immutableIndexes,
                state,
                unavailable,
                keys);
            supports.Add(new WindowExpectedComparisonSupport(supportKey, role, domain, immutableIndexes, state, unavailable, keys, identity));
        }
        return supports.ToImmutable();
    }

    private static Dictionary<string, ExpectedSupportPointTemplate> BuildExpectedPointTemplates(
        WindowSensitivityConfigurationPreflight cell,
        int configurationIndex,
        WindowSupportDomain domain,
        ref long temporarySupportIndexOperandOccurrences,
        long retainedIndexEntries,
        ref long peakTemporarySupportIndexEntries,
        long retainedOperandOccurrences,
        long maximumOperandOccurrences,
        CancellationToken cancellationToken)
    {
        WindowSensitivityFittingSupportSnapshot snapshot = cell.FittingSupport!;
        int prefix = cell.ExpectedOmittedPrefix;
        int outputLength = cell.ExpectedOutputLength;
        int stencilWidth = domain switch
        {
            WindowSupportDomain.Levels or WindowSupportDomain.EndpointAlignedResiduals => 1,
            WindowSupportDomain.FirstDifferences => 2,
            WindowSupportDomain.SecondDifferences => 3,
            _ => throw new ArgumentOutOfRangeException(nameof(domain)),
        };
        Dictionary<string, ExpectedSupportPointTemplate> points = new(StringComparer.Ordinal);
        int pointCount = Math.Max(0, outputLength - stencilWidth + 1);
        for (int localIndex = 0; localIndex < pointCount; localIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!TryAdd(ref temporarySupportIndexOperandOccurrences, stencilWidth, maximumOperandOccurrences)
                || retainedOperandOccurrences > maximumOperandOccurrences - temporarySupportIndexOperandOccurrences)
            {
                throw new WindowSensitivityResourceLimitException("expected_support_operand_limit");
            }
            ImmutableArray<ExpectedTemplateOperand>.Builder operands = ImmutableArray.CreateBuilder<ExpectedTemplateOperand>(stencilWidth);
            ImmutableArray<string>.Builder endpointIdentities = ImmutableArray.CreateBuilder<string>(stencilWidth);
            int endpointCoordinate = checked(prefix + localIndex + stencilWidth - 1);
            decimal evaluationCoordinate = endpointCoordinate - (domain switch
            {
                WindowSupportDomain.FirstDifferences => 0.5m,
                WindowSupportDomain.SecondDifferences => 1m,
                _ => 0m,
            });
            for (int stencilIndex = 0; stencilIndex < stencilWidth; stencilIndex++)
            {
                int transformedValueIndex = checked(localIndex + stencilIndex);
                int fittingCoordinate = checked(prefix + transformedValueIndex);
                ObservationCoordinateMapping mapping = snapshot.FittingMappings[fittingCoordinate];
                endpointIdentities.Add(WindowSensitivityIdentity.CalculateSourceEndpointIdentity(snapshot.Metadata, mapping));
                operands.Add(new ExpectedTemplateOperand(
                    configurationIndex,
                    localIndex,
                    transformedValueIndex,
                    fittingCoordinate,
                    evaluationCoordinate,
                    endpointCoordinate,
                    mapping));
            }
            string key = WindowSensitivityIdentity.CalculateSourceStencilIdentity(domain, endpointIdentities.ToImmutable());
            if (!points.TryAdd(key, new ExpectedSupportPointTemplate(operands.ToImmutable())))
            {
                throw new InvalidOperationException("Expected source endpoint or stencil identity was duplicated.");
            }
            peakTemporarySupportIndexEntries = Math.Max(
                peakTemporarySupportIndexEntries,
                checked(retainedIndexEntries + (long)points.Count * stencilWidth));
        }
        return points;
    }

    internal static bool DirectSupportMatches(
        WindowSensitivityFittingSupportSnapshot snapshot,
        WindowSensitivityWindowDefinition window,
        ObservationDomainSeries series,
        CancellationToken cancellationToken)
    {
        string identity = WindowSensitivityIdentity.CalculateFittingSupportIdentity(window, series, cancellationToken);
        if (!string.Equals(identity, snapshot.FittingSupportIdentity, StringComparison.Ordinal)
            || series.FittingValues.Length != snapshot.FittingValues.Length
            || series.FittingMappings.Length != snapshot.FittingMappings.Length
            || series.ProspectiveTargets.Length != snapshot.ProspectiveTargets.Length
            || !MetadataSupportMatches(snapshot.Metadata, series.Metadata)) return false;
        for (int index = 0; index < snapshot.FittingValues.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (snapshot.FittingValues[index] != series.FittingValues[index] || snapshot.FittingMappings[index] != series.FittingMappings[index]) return false;
        }
        for (int index = 0; index < snapshot.ProspectiveTargets.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (snapshot.ProspectiveTargets[index] != series.ProspectiveTargets[index]) return false;
        }
        return true;
    }

    internal static bool IsExpandingMinimumNotMet(
        WindowSensitivityConfiguration configuration,
        ObservationDomainPreparationStatus preparationStatus,
        int? admittedObservationCount,
        int expandingExperimentalMinimum) =>
        configuration.Window.Policy == WindowSensitivityWindowPolicy.ExpandingHistory
        && preparationStatus == ObservationDomainPreparationStatus.Ready
        && admittedObservationCount.HasValue
        && admittedObservationCount.Value < expandingExperimentalMinimum;

    private static bool MetadataSupportMatches(ObservationDomainSeriesMetadata left, ObservationDomainSeriesMetadata right) =>
        left.Instrument == right.Instrument
        && left.HistoricalImportId == right.HistoricalImportId
        && left.HistoricalImportFingerprint == right.HistoricalImportFingerprint
        && left.SourceSha256 == right.SourceSha256
        && left.SourceIdentifier == right.SourceIdentifier
        && left.DatasetIdentifier == right.DatasetIdentifier
        && left.ProviderRevisionIdentifier == right.ProviderRevisionIdentifier
        && left.SourceRetrievedAtUtc == right.SourceRetrievedAtUtc
        && left.DeclaredMarket == right.DeclaredMarket
        && left.DeclaredTimeZoneId == right.DeclaredTimeZoneId
        && left.AvailabilityPolicyIdentifier == right.AvailabilityPolicyIdentifier
        && left.CalendarIdentifier == right.CalendarIdentifier
        && left.CalendarVersion == right.CalendarVersion
        && left.ExceptionalCalendarClosures.SequenceEqual(right.ExceptionalCalendarClosures)
        && left.PriceAdjustmentPolicy == right.PriceAdjustmentPolicy
        && left.ProviderAdjustmentMethodology == right.ProviderAdjustmentMethodology
        && left.HistoricalEvidenceIndependentlyVerified == right.HistoricalEvidenceIndependentlyVerified
        && left.AdmissionMode == right.AdmissionMode
        && left.OriginSession == right.OriginSession
        && left.InformationCutoffUtc == right.InformationCutoffUtc
        && left.WindowPolicy == right.WindowPolicy
        && left.RequestedFittingObservationCount == right.RequestedFittingObservationCount
        && left.EffectiveFittingObservationCount == right.EffectiveFittingObservationCount
        && left.FittingStartSession == right.FittingStartSession
        && left.GapPolicy == right.GapPolicy;

    private static (ImmutableArray<string> Codes, bool Truncated) Summarize(IEnumerable<string> source)
    {
        ImmutableArray<string>.Builder values = ImmutableArray.CreateBuilder<string>();
        int consumed = 0;
        foreach (string value in source)
        {
            if (consumed++ >= 64) return (values.ToImmutable(), true);
            string normalized = DescriptiveExperimentSourceReference.RequireText(value, nameof(source));
            if (!values.Contains(normalized)) values.Add(normalized);
        }
        return (values.ToImmutable(), false);
    }

    private static WindowSensitivityPreflightRetentionCounts CalculateExpectedCounts(int candidateCount, WindowSensitivityResourcePolicy resources)
    {
        long candidates = candidateCount;
        int expandingMaximum = resources.MaximumExpandingFittingObservations;
        long maximumFittingEntries = checked(candidates * (63 + 126 + 252 + expandingMaximum));
        long maximumWarmupEntries = checked(candidates * 21);
        long maximumSupportOperands = checked(candidates * (34_856L + (24L * expandingMaximum)));
        long maximumPreparationPairs = checked(candidates * (4L * (63 + 126 + 252 + expandingMaximum) + 21));
        return new WindowSensitivityPreflightRetentionCounts(
            candidates,
            checked(candidates * 16),
            checked(candidates * 4),
            maximumFittingEntries,
            maximumWarmupEntries,
            checked(candidates * 57),
            checked(candidates * 88),
            checked(candidates * 16),
            maximumFittingEntries,
            maximumFittingEntries,
            maximumWarmupEntries,
            maximumWarmupEntries,
            checked(candidates * 20),
            maximumSupportOperands,
            maximumSupportOperands,
            maximumSupportOperands,
            maximumSupportOperands,
            maximumSupportOperands,
            resources.MaximumDiagnosticReferenceOccurrences,
            resources.MaximumWarningReferenceOccurrences,
            maximumPreparationPairs,
            maximumPreparationPairs,
            maximumPreparationPairs,
            resources.MaximumExpectedSupportOperandOccurrences);
    }

    private static bool TryAdd(ref long value, long increment, long maximum)
    {
        if (increment < 0 || value < 0 || value > maximum || increment > maximum - value) return false;
        value += increment;
        return true;
    }

    private sealed record ExpectedTemplateOperand(
        int ConfigurationIndex,
        int ExpectedResultSeriesLocalIndex,
        int TransformedValueOperandLocalIndex,
        int FittingRelativeCoordinate,
        decimal ExpectedNumericalEvaluationCoordinate,
        int ExpectedAvailabilityCoordinate,
        ObservationCoordinateMapping SourceMapping);

    private sealed record ExpectedSupportPointTemplate(ImmutableArray<ExpectedTemplateOperand> Operands);
}
