using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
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
        if (resources.MaximumPreparedObservations < 256)
        {
            return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, null, "prepared_observation_limit");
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
        long warmupEntries = 0;
        long populationRecords = 0;
        long supportStates = 0;
        long supportKeyEntries = 0;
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
            int admittedCountForCandidate = candidateExclusion is null
                ? CountAdmitted(sourceObservations, scheduledOrigin.SessionDate, cutoff, specification.AdmissionMode)
                : 0;
            bool expandingGapExcluded = candidateExclusion is null
                && HasRejectedGap(imported, sourceObservations, scheduledOrigin.SessionDate, cutoff, specification.AdmissionMode, specification.MissingSessionPolicy);
            for (int configurationIndex = 0; configurationIndex < 16; configurationIndex++)
            {
                checkpoint(WindowSensitivityPreflightCheckpoint.BeforeCellPreparation, cancellationToken);
                WindowSensitivityConfiguration configuration = WindowSensitivityConfiguration.FixedMatrix[configurationIndex];
                if (candidateExclusion is not null)
                {
                    cells.Add(Excluded(configuration, candidateExclusion, "OriginUnavailable", null, [], [], false));
                    continue;
                }

                int admittedCount = admittedCountForCandidate;
                WindowSensitivityWindowDefinition window = configuration.Window;
                if (window.Policy == WindowSensitivityWindowPolicy.ExpandingHistory)
                {
                    if (expandingGapExcluded)
                    {
                        string reason = DiagnosticPrefix + "gap_policy_exclusion";
                        cells.Add(Excluded(configuration, reason, "MissingSessionsRejected", admittedCount, [], [], false));
                        continue;
                    }
                    if (admittedCount < 256)
                    {
                        cells.Add(Excluded(configuration, DiagnosticPrefix + "expanding_minimum_not_met", "ExpandingMinimumNotMet", admittedCount, [], [], false));
                        continue;
                    }
                    if (admittedCount > resources.MaximumExpandingFittingObservations)
                    {
                        return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, specification, "expanding_fitting_observation_limit");
                    }
                    if (admittedCount > resources.MaximumPreparedObservations)
                    {
                        return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, specification, "prepared_observation_limit");
                    }
                }

                ObservationDomainPreparationRequest configurationRequest = CreateConfigurationRequest(
                    request.HistoricalDataStoreDirectory,
                    specificationRequest,
                    scheduledOrigin.SessionDate,
                    cutoff,
                    configuration);
                ObservationDomainPreparationResult prepared = preparationWorkflow.PrepareAdmittedDatasetForPreflight(dataset!, configurationRequest, cancellationToken);
                if (prepared.Status == ObservationDomainPreparationStatus.Ready)
                {
                    ObservationDomainSeries series = prepared.Series!;
                    temporaryPreparationEntries = checked(temporaryPreparationEntries
                        + series.FittingValues.Length
                        + series.WarmupValues.Length);
                    if (temporaryPreparationEntries > resources.MaximumTemporaryPreparationMappingValueEntries)
                    {
                        return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, specification, "temporary_preparation_limit");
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
                }
            }

            for (int configurationIndex = 0; configurationIndex < 16; configurationIndex++)
            {
                WindowSensitivityConfigurationPreflight cell = cells[configurationIndex];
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
                expectedSupports = BuildExpectedSupports(immutableCells, resources, ref supportKeyEntries, cancellationToken);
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
                scheduledOrigin,
                cutoff,
                immutableCells,
                populations,
                expectedSupports,
                exclusionReasons));
        }

        WindowSensitivityPreflightRetentionCounts actualCounts = new(
            candidates.Count,
            checked((long)candidates.Count * 16),
            fittingSnapshots,
            fittingEntries,
            warmupEntries,
            populationRecords,
            supportStates,
            supportKeyEntries,
            diagnosticReferences,
            warningReferences,
            temporaryPreparationEntries);
        if (actualCounts.ConfigurationRecords > resources.MaximumConfigurationRecords
            || actualCounts.ExpectedSupportKeyEntries > resources.MaximumExpectedSupportKeyEntries)
        {
            return Failure(WindowSensitivityPreflightLifecycleStatus.ResourceLimit, specification, "preflight_retention_limit");
        }

        checkpoint(WindowSensitivityPreflightCheckpoint.BeforeIdentity, cancellationToken);
        ImmutableArray<WindowSensitivityCandidatePreflight> immutableCandidates = candidates.ToImmutableArray();
        string preflightIdentity = WindowSensitivityIdentity.CalculatePreflightIdentity(specification, immutableCandidates, expectedCounts, actualCounts);
        checkpoint(WindowSensitivityPreflightCheckpoint.BeforePublication, cancellationToken);
        return WindowSensitivityPreflightResult.Completed(specification, immutableCandidates, expectedCounts, actualCounts, preflightIdentity);
    }

    private static ObservationDomainPreparationRequest CreateAdmissionRequest(string store, WindowSensitivitySpecificationRequest request) => new(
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

    private static ObservationDomainPreparationRequest CreateConfigurationRequest(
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

    private static int CountAdmitted(
        ImmutableArray<HistoricalDatasetObservation> observations,
        DateOnly origin,
        DateTimeOffset? cutoff,
        DescriptiveExperimentAdmissionMode admissionMode)
    {
        int count = 0;
        foreach (HistoricalDatasetObservation observation in observations)
        {
            if (observation.SessionDate > origin) break;
            if (admissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime
                && observation.DataAvailableAtUtc > cutoff) continue;
            count = checked(count + 1);
        }
        return count;
    }

    private static bool HasRejectedGap(
        HistoricalDatasetStoredImport imported,
        ImmutableArray<HistoricalDatasetObservation> observations,
        DateOnly origin,
        DateTimeOffset? cutoff,
        DescriptiveExperimentAdmissionMode admissionMode,
        ObservationGapPolicy gapPolicy)
    {
        if (gapPolicy != ObservationGapPolicy.Reject) return false;
        DateOnly? firstAdmitted = null;
        foreach (HistoricalDatasetObservation observation in observations)
        {
            if (observation.SessionDate > origin) break;
            if (admissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime && observation.DataAvailableAtUtc > cutoff) continue;
            firstAdmitted = observation.SessionDate;
            break;
        }
        if (!firstAdmitted.HasValue) return false;
        return imported.Result.QualityReport.Diagnostics.Any(diagnostic =>
            diagnostic.Code == "data.missing_trading_session"
            && diagnostic.SessionDate.HasValue
            && diagnostic.SessionDate.Value >= firstAdmitted.Value
            && diagnostic.SessionDate.Value <= origin);
    }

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

    private static string? FindSourceMismatch(HistoricalDatasetStoredImport imported, WindowSensitivitySpecificationRequest request)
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
        ref long retainedKeyEntries,
        CancellationToken cancellationToken)
    {
        ImmutableArray<WindowExpectedComparisonSupport>.Builder supports = ImmutableArray.CreateBuilder<WindowExpectedComparisonSupport>(88);
        foreach (string supportKey in WindowExpectedSupportKeys.ForCandidate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string[] parts = supportKey.Split('-');
            WindowExpectedSupportRole role;
            WindowSupportDomain domain;
            int[] configurationIndexes;
            if (parts[0] == "C01")
            {
                role = WindowExpectedSupportRole.C01Pair;
                int windowIndex = WindowIndex(parts[1]);
                domain = Domain(string.Join('-', parts.Skip(4)));
                configurationIndexes = [windowIndex * 4, (windowIndex * 4) + TransformationIndex(parts[3])];
            }
            else if (parts[0] == "C03")
            {
                role = WindowExpectedSupportRole.C03Pair;
                int leftWindow = WindowIndex(parts[1]);
                domain = Domain(string.Join('-', parts.Skip(4)));
                int transformation = TransformationIndex(parts[3]);
                configurationIndexes = [(leftWindow * 4) + transformation, 4 + transformation];
            }
            else
            {
                role = WindowExpectedSupportRole.Complete16Matrix;
                domain = Domain(string.Join('-', parts.Skip(1)));
                configurationIndexes = Enumerable.Range(0, 16).ToArray();
            }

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
                Dictionary<string, ExpectedSupportPointTemplate>[] indexed = configurationIndexes
                    .Select(index => BuildExpectedPointTemplates(cells[index], index, domain, cancellationToken))
                    .ToArray();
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
                                operand.LocalNumericalIndex,
                                operand.FittingRelativeCoordinate,
                                operand.SourceMapping));
                        }
                    }
                    long nextKeyEntries = checked(retainedKeyEntries + operands.Count);
                    if (nextKeyEntries > resources.MaximumExpectedSupportKeyEntries)
                    {
                        throw new WindowSensitivityResourceLimitException("expected_support_key_limit");
                    }
                    retainedKeyEntries = nextKeyEntries;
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
            ImmutableArray<ExpectedTemplateOperand>.Builder operands = ImmutableArray.CreateBuilder<ExpectedTemplateOperand>(stencilWidth);
            StringBuilder keyBuilder = new();
            for (int stencilIndex = 0; stencilIndex < stencilWidth; stencilIndex++)
            {
                int fittingCoordinate = checked(prefix + localIndex + stencilIndex);
                ObservationCoordinateMapping mapping = snapshot.FittingMappings[fittingCoordinate];
                if (stencilIndex > 0) keyBuilder.Append('>');
                keyBuilder.Append(SourceEndpointKey(snapshot.Metadata, mapping));
                operands.Add(new ExpectedTemplateOperand(
                    configurationIndex,
                    localIndex,
                    fittingCoordinate,
                    mapping));
            }
            string key = keyBuilder.ToString();
            if (!points.TryAdd(key, new ExpectedSupportPointTemplate(operands.ToImmutable())))
            {
                throw new InvalidOperationException("Expected source endpoint or stencil identity was duplicated.");
            }
        }
        return points;
    }

    private static string SourceEndpointKey(ObservationDomainSeriesMetadata metadata, ObservationCoordinateMapping mapping)
    {
        string canonical = string.Join('\n',
            metadata.HistoricalImportId,
            metadata.HistoricalImportFingerprint,
            metadata.SourceSha256,
            metadata.SourceIdentifier,
            metadata.DatasetIdentifier ?? "<null>",
            metadata.Instrument.InstrumentId,
            metadata.Instrument.Symbol,
            metadata.Instrument.Exchange,
            metadata.Instrument.Currency,
            metadata.Instrument.AssetType.ToString(),
            metadata.PriceBasis,
            metadata.PriceAdjustmentPolicy.ToString(),
            metadata.ProviderAdjustmentMethodology ?? "<null>",
            metadata.CalendarIdentifier,
            metadata.CalendarVersion,
            metadata.AdmissionMode.ToString(),
            metadata.GapPolicy.ToString(),
            metadata.InformationCutoffUtc.HasValue ? CanonicalJsonEncoding.FormatUtcTimestamp(metadata.InformationCutoffUtc.Value) : "<null>",
            mapping.OriginalSessionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            mapping.SourceRowNumber.ToString(CultureInfo.InvariantCulture),
            mapping.DataAvailableAtUtc.HasValue ? CanonicalJsonEncoding.FormatUtcTimestamp(mapping.DataAvailableAtUtc.Value) : "<null>",
            mapping.ProviderRevisionIdentifier ?? "<null>",
            mapping.AvailabilityEvidence.ToString());
        string digest = Convert.ToHexStringLower(SHA256.HashData(CanonicalJsonEncoding.StrictUtf8.GetBytes(canonical)));
        return mapping.OriginalSessionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            + "|" + mapping.SourceRowNumber.ToString("D10", CultureInfo.InvariantCulture)
            + "|" + digest;
    }

    private static bool DirectSupportMatches(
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
        return new WindowSensitivityPreflightRetentionCounts(
            candidates,
            checked(candidates * 16),
            checked(candidates * 4),
            checked(candidates * (63 + 126 + 252 + expandingMaximum)),
            checked(candidates * 21),
            checked(candidates * 57),
            checked(candidates * 88),
            checked(candidates * (34_856L + (24L * expandingMaximum))),
            resources.MaximumDiagnosticReferenceOccurrences,
            resources.MaximumWarningReferenceOccurrences,
            checked(candidates * (4L * (63 + 126 + 252 + expandingMaximum) + 21)));
    }

    private static bool TryAdd(ref long value, long increment, long maximum)
    {
        value = checked(value + increment);
        return value <= maximum;
    }

    private static int WindowIndex(string windowIdentifier) => windowIdentifier switch
    {
        "W01" => 0,
        "W02" => 1,
        "W03" => 2,
        "W04" => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(windowIdentifier)),
    };

    private static int TransformationIndex(string identifier) => identifier switch
    {
        "E01" => 0,
        "E02" => 1,
        "E03" => 2,
        "E04" => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(identifier)),
    };

    private static WindowSupportDomain Domain(string identifier) => identifier switch
    {
        "levels" => WindowSupportDomain.Levels,
        "residuals" => WindowSupportDomain.EndpointAlignedResiduals,
        "first-differences" => WindowSupportDomain.FirstDifferences,
        "second-differences" => WindowSupportDomain.SecondDifferences,
        _ => throw new ArgumentOutOfRangeException(nameof(identifier)),
    };

    private sealed record ExpectedTemplateOperand(
        int ConfigurationIndex,
        int LocalNumericalIndex,
        int FittingRelativeCoordinate,
        ObservationCoordinateMapping SourceMapping);

    private sealed record ExpectedSupportPointTemplate(ImmutableArray<ExpectedTemplateOperand> Operands);
}
