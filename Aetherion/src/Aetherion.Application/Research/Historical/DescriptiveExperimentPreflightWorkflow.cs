using System.Collections.Immutable;
using Aetherion.Analysis.Contracts;
using Aetherion.Application.HistoricalData;
using Aetherion.Domain.Entities;
using Aetherion.MarketData.Contracts;
using Aetherion.MarketData.Historical;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;

namespace Aetherion.Application.Research.Historical;

public sealed class DescriptiveExperimentPreflightWorkflow
{
    private const string DiagnosticPrefix = "aetherion.a2.preflight.";
    private readonly ObservationDomainPreparationWorkflow preparationWorkflow = new();
    private readonly Func<IReadOnlyList<string>, IReadOnlyList<ObservationDomainSeries>, CancellationToken, bool> supportIntegrityValidator;

    public DescriptiveExperimentPreflightWorkflow()
        : this(ValidateFittingSupportIntegrity)
    {
    }

    internal DescriptiveExperimentPreflightWorkflow(
        Func<IReadOnlyList<string>, IReadOnlyList<ObservationDomainSeries>, CancellationToken, bool> supportIntegrityValidator)
    {
        ArgumentNullException.ThrowIfNull(supportIntegrityValidator);
        this.supportIntegrityValidator = supportIntegrityValidator;
    }

    public async Task<DescriptiveExperimentPreflightResult> PrepareAsync(
        DescriptiveExperimentPreflightRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        DescriptiveExperimentSpecification specification = request.Specification;
        cancellationToken.ThrowIfCancellationRequested();
        if (!Path.IsPathFullyQualified(request.HistoricalDataStoreDirectory))
        {
            return Failure(DescriptiveExperimentPreflightStatus.InvalidRequest, specification, "invalid_store_path");
        }

        if (!request.EffectiveResourcePolicy.IsNoGreaterThan(specification.ResourcePolicy)
            || request.EffectiveResourcePolicy.MaximumPreparedObservations < DescriptiveExperimentSpecification.FittingObservationCount + 4
            || specification.ExceptionalCalendarClosures.Length > request.EffectiveResourcePolicy.MaximumExceptionalClosureEntries)
        {
            return Failure(DescriptiveExperimentPreflightStatus.ResourceLimit, specification, "effective_resource_policy_invalid");
        }

        long dateTraversal = (long)specification.OriginSchedule.EndDateInclusive.DayNumber
            - specification.OriginSchedule.StartDateInclusive.DayNumber + 1;
        if (dateTraversal > request.EffectiveResourcePolicy.MaximumCalendarDateTraversal)
        {
            return Failure(DescriptiveExperimentPreflightStatus.ResourceLimit, specification, "calendar_date_traversal_limit");
        }

        cancellationToken.ThrowIfCancellationRequested();
        HistoricalDatasetStoredImport imported;
        try
        {
            imported = await new HistoricalDatasetArtifactStore(request.HistoricalDataStoreDirectory)
                .GetAsync(specification.Source.HistoricalImportId, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (CorruptHistoricalDatasetArtifactException)
        {
            return Failure(DescriptiveExperimentPreflightStatus.ImportCorrupt, specification, "verified_import_corrupt");
        }
        catch (HistoricalDatasetArtifactStoreException)
        {
            return Failure(DescriptiveExperimentPreflightStatus.ImportUnavailable, specification, "verified_import_unavailable");
        }
        catch (IOException)
        {
            return Failure(DescriptiveExperimentPreflightStatus.ImportUnavailable, specification, "verified_import_unavailable");
        }
        catch (UnauthorizedAccessException)
        {
            return Failure(DescriptiveExperimentPreflightStatus.ImportUnavailable, specification, "verified_import_unavailable");
        }

        cancellationToken.ThrowIfCancellationRequested();
        string? sourceMismatch = FindSourceReferenceMismatch(imported, specification);
        if (sourceMismatch is not null)
        {
            return Failure(DescriptiveExperimentPreflightStatus.SourceIdentityMismatch, specification, sourceMismatch);
        }

        ObservationDomainPreparationRequest admissionRequest = CreateAdmissionRequest(
            request.HistoricalDataStoreDirectory,
            specification);
        ObservationDomainPreparationResult? admissionFailure = preparationWorkflow.TryCreateAdmittedDataset(
            imported,
            admissionRequest,
            cancellationToken,
            out HistoricalResearchDataset? dataset);
        if (admissionFailure is not null)
        {
            return Failure(MapFatalStatus(admissionFailure.Status), specification, MapFatalCode(admissionFailure));
        }

        ArgumentNullException.ThrowIfNull(dataset);
        cancellationToken.ThrowIfCancellationRequested();
        List<DateOnly> candidateDates;
        try
        {
            candidateDates = EnumerateCandidateDates(dataset.Calendar, specification.OriginSchedule, request.EffectiveResourcePolicy, cancellationToken);
        }
        catch (DescriptiveExperimentResourceLimitException exception)
        {
            return Failure(DescriptiveExperimentPreflightStatus.ResourceLimit, specification, exception.Code);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is NotSupportedException or ArgumentOutOfRangeException)
        {
            return Failure(DescriptiveExperimentPreflightStatus.UnsupportedCalendar, specification, "calendar_range_unsupported");
        }

        ImmutableArray<DescriptiveExperimentCandidateOrigin>.Builder candidateRecords =
            ImmutableArray.CreateBuilder<DescriptiveExperimentCandidateOrigin>(candidateDates.Count);
        for (int candidateIndex = 0; candidateIndex < candidateDates.Count; candidateIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DateOnly candidateDate = candidateDates[candidateIndex];
            int originIndex = FindObservationIndex(imported.Result.Observations, candidateDate);
            if (originIndex < 0)
            {
                candidateRecords.Add(CreateExcludedCandidate(candidateIndex, candidateDate, null, "origin_observation_missing"));
                continue;
            }

            HistoricalDatasetObservation origin = imported.Result.Observations[originIndex];
            DateTimeOffset? cutoff = null;
            if (specification.AdmissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime)
            {
                if (!origin.DataAvailableAtUtc.HasValue || origin.DataAvailableAtUtc.Value.Offset != TimeSpan.Zero)
                {
                    candidateRecords.Add(CreateExcludedCandidate(candidateIndex, candidateDate, null, "origin_cutoff_evidence_missing"));
                    continue;
                }

                cutoff = origin.DataAvailableAtUtc.Value;
            }

            ImmutableArray<DescriptiveExperimentConfigurationPreflight>.Builder configurationRecords =
                ImmutableArray.CreateBuilder<DescriptiveExperimentConfigurationPreflight>(DescriptiveExperimentResourcePolicy.FixedConfigurationCount);
            List<ObservationDomainSeries> eligibleSeries = new(DescriptiveExperimentResourcePolicy.FixedConfigurationCount);
            foreach (DescriptiveExperimentConfiguration configuration in specification.Configurations)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ObservationDomainPreparationRequest configurationRequest = CreateConfigurationRequest(
                    request.HistoricalDataStoreDirectory,
                    specification,
                    admissionRequest,
                    candidateDate,
                    cutoff,
                    configuration);
                ObservationDomainPreparationResult prepared = preparationWorkflow.PrepareAdmittedDatasetForPreflight(
                    dataset,
                    configurationRequest,
                    cancellationToken);
                if (prepared.Status == ObservationDomainPreparationStatus.Ready)
                {
                    ObservationDomainSeries series = prepared.Series!;
                    string fittingSupportIdentity = DescriptiveExperimentSupportFingerprinter.CalculateFittingSupportIdentity(series, cancellationToken);
                    string warmupSupportIdentity = DescriptiveExperimentSupportFingerprinter.CalculateWarmupSupportIdentity(series, cancellationToken);
                    (ImmutableArray<string> Codes, bool Truncated) diagnosticSummary = SummarizeDiagnosticCodes(series.Diagnostics.Select(diagnostic => diagnostic.Code));
                    eligibleSeries.Add(series);
                    configurationRecords.Add(new DescriptiveExperimentConfigurationPreflight(
                        configuration.ExperimentIdentifier,
                        configuration.Transformation.ConfigurationIdentity,
                        DescriptiveExperimentSpecification.FittingObservationCount,
                        configuration.RequiredWarmupObservationCount,
                        DescriptiveExperimentEligibilityStatus.Eligible,
                        null,
                        "Ready",
                        diagnosticSummary.Codes,
                        fittingSupportIdentity,
                        warmupSupportIdentity,
                        diagnosticSummary.Truncated));
                    continue;
                }

                if (IsCandidateExclusion(prepared.Status))
                {
                    string reasonCode = MapCandidateReason(prepared.Status);
                    (ImmutableArray<string> Codes, bool Truncated) diagnosticSummary = SummarizeDiagnosticCodes(prepared.Diagnostics.Select(diagnostic => diagnostic.Code));
                    string? expectedFittingSupportIdentity = eligibleSeries.Count > 0
                        ? DescriptiveExperimentSupportFingerprinter.CalculateFittingSupportIdentity(eligibleSeries[0], cancellationToken)
                        : null;
                    configurationRecords.Add(new DescriptiveExperimentConfigurationPreflight(
                        configuration.ExperimentIdentifier,
                        configuration.Transformation.ConfigurationIdentity,
                        DescriptiveExperimentSpecification.FittingObservationCount,
                        configuration.RequiredWarmupObservationCount,
                        DescriptiveExperimentEligibilityStatus.Excluded,
                        reasonCode,
                        prepared.Status.ToString(),
                        diagnosticSummary.Codes,
                        expectedFittingSupportIdentity,
                        null,
                        diagnosticSummary.Truncated));
                    continue;
                }

                return Failure(MapFatalStatus(prepared.Status), specification, MapFatalCode(prepared));
            }

            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<string> eligibleSupportIdentities = configurationRecords
                .Where(configuration => configuration.EligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible)
                .Select(configuration => configuration.FittingSupportIdentity!)
                .ToArray();
            if (!supportIntegrityValidator(eligibleSupportIdentities, eligibleSeries, cancellationToken))
            {
                return Failure(
                    DescriptiveExperimentPreflightStatus.FittingSupportIntegrityFailure,
                    specification,
                    "fitting_support_mismatch");
            }

            ImmutableArray<string>.Builder exclusionReasons = ImmutableArray.CreateBuilder<string>();
            foreach (DescriptiveExperimentConfigurationPreflight configuration in configurationRecords)
            {
                if (configuration.ExclusionReasonCode is not null && !exclusionReasons.Contains(configuration.ExclusionReasonCode))
                {
                    exclusionReasons.Add(configuration.ExclusionReasonCode);
                }
            }

            bool everyConfigurationEligible = configurationRecords.All(item => item.EligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible);
            bool commonMember = everyConfigurationEligible;

            candidateRecords.Add(new DescriptiveExperimentCandidateOrigin(
                candidateIndex,
                candidateDate,
                cutoff,
                configurationRecords,
                commonMember,
                exclusionReasons,
                eligibleSeries.Count > 0
                    ? new DescriptiveExperimentFittingSupport(eligibleSeries[0], cancellationToken)
                    : null));
        }

        cancellationToken.ThrowIfCancellationRequested();
        DescriptiveExperimentCohort cohort = DescriptiveExperimentCohort.Create(
            specification,
            request.EffectiveResourcePolicy,
            candidateDates,
            candidateRecords,
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return DescriptiveExperimentPreflightResult.Completed(
            specification,
            cohort,
            new DescriptiveExperimentPreflightExecutionContext(
                request.HistoricalDataStoreDirectory,
                imported,
                dataset));
    }

    internal static ObservationDomainPreparationRequest CreateAdmissionRequest(
        string historicalDataStoreDirectory,
        DescriptiveExperimentSpecification specification) => new(
            historicalDataStoreDirectory,
            specification.Source.HistoricalImportId,
            specification.Source.Instrument.InstrumentId,
            specification.CalendarIdentifier,
            specification.CalendarVersion,
            specification.AdmissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime
                ? HistoricalResearchMode.StrictPointInTime
                : HistoricalResearchMode.Retrospective,
            specification.OriginSchedule.StartDateInclusive,
            specification.AdmissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime
                ? DateTimeOffset.UnixEpoch
                : null,
            ObservationWindowPolicy.RollingObservationCount,
            DescriptiveExperimentSpecification.FittingObservationCount,
            0,
            specification.MissingSessionPolicy,
            specification.AcceptQualityWarnings);

    internal static ObservationDomainPreparationRequest CreateConfigurationRequest(
        string historicalDataStoreDirectory,
        DescriptiveExperimentSpecification specification,
        ObservationDomainPreparationRequest admissionRequest,
        DateOnly candidateDate,
        DateTimeOffset? cutoff,
        DescriptiveExperimentConfiguration configuration) => new(
            historicalDataStoreDirectory,
            specification.Source.HistoricalImportId,
            specification.Source.Instrument.InstrumentId,
            specification.CalendarIdentifier,
            specification.CalendarVersion,
            admissionRequest.ResearchMode,
            candidateDate,
            cutoff,
            ObservationWindowPolicy.RollingObservationCount,
            DescriptiveExperimentSpecification.FittingObservationCount,
            configuration.RequiredWarmupObservationCount,
            specification.MissingSessionPolicy,
            specification.AcceptQualityWarnings);

    internal static List<DateOnly> EnumerateCandidateDates(
        ITradingCalendar calendar,
        DescriptiveExperimentOriginSchedule schedule,
        DescriptiveExperimentResourcePolicy resourcePolicy,
        CancellationToken cancellationToken)
    {
        long days = (long)schedule.EndDateInclusive.DayNumber - schedule.StartDateInclusive.DayNumber + 1;
        if (days > resourcePolicy.MaximumCalendarDateTraversal)
        {
            throw new DescriptiveExperimentResourceLimitException("calendar_date_traversal_limit");
        }

        List<DateOnly> candidates = new(Math.Min(resourcePolicy.MaximumCandidateOrigins, 256));
        int scheduledSessionCount = 0;
        for (int dayOffset = 0; dayOffset < days; dayOffset++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DateOnly date = schedule.StartDateInclusive.AddDays(dayOffset);
            if (!calendar.IsTradingSession(date))
            {
                continue;
            }

            scheduledSessionCount = checked(scheduledSessionCount + 1);
            if (scheduledSessionCount > resourcePolicy.MaximumScheduledSessions)
            {
                throw new DescriptiveExperimentResourceLimitException("scheduled_session_limit");
            }

            if ((scheduledSessionCount - 1) % schedule.ScheduledSessionStride != 0)
            {
                continue;
            }

            long proposedCount = (long)candidates.Count + 1;
            if (proposedCount > resourcePolicy.MaximumCandidateOrigins)
            {
                throw new DescriptiveExperimentResourceLimitException("candidate_origin_limit");
            }

            if (proposedCount * DescriptiveExperimentResourcePolicy.FixedConfigurationCount
                > resourcePolicy.MaximumConfigurationPreflightRecords)
            {
                throw new DescriptiveExperimentResourceLimitException("configuration_preflight_record_limit");
            }

            candidates.Add(date);
        }

        return candidates;
    }

    internal static string? FindSourceReferenceMismatch(HistoricalDatasetStoredImport imported, DescriptiveExperimentSpecification specification)
    {
        HistoricalDatasetImportResult result = imported.Result;
        HistoricalDatasetImportSpecification source = result.Specification;
        DescriptiveExperimentSourceReference expected = specification.Source;
        Instrument actualInstrument = source.Instrument;
        if (imported.ImportId != expected.HistoricalImportId) return "import_id_mismatch";
        if (result.ResearchFingerprint.Value != expected.ContentFingerprint) return "content_fingerprint_mismatch";
        if (result.SourceSha256 != expected.SourceChecksumSha256) return "source_checksum_mismatch";
        if (actualInstrument.InstrumentId != expected.Instrument.InstrumentId
            || actualInstrument.Symbol != expected.Instrument.Symbol
            || actualInstrument.Exchange != expected.Instrument.Exchange
            || actualInstrument.Currency != expected.Instrument.Currency
            || actualInstrument.AssetType != expected.Instrument.AssetType) return "instrument_mismatch";
        if (source.SourceIdentifier != expected.SourceIdentifier || source.DatasetIdentifier != expected.DatasetIdentifier) return "source_provenance_mismatch";
        if (ObservationDomainSeriesMetadata.PriceBasisIdentifier != expected.PriceBasisIdentifier) return "price_basis_mismatch";
        if (source.PriceAdjustmentPolicy != expected.PriceAdjustmentPolicy) return "price_adjustment_policy_mismatch";
        if (source.ProviderAdjustmentMethodology != expected.AdjustmentMethodology) return "adjustment_methodology_mismatch";
        if (source.AvailabilityPolicy.ToString() != expected.AvailabilityPolicyIdentifier) return "availability_policy_mismatch";
        if (source.ProviderRevisionIdentifier != expected.SourceRevisionIdentifier
            || source.SourceRetrievedAtUtc != expected.SourceRetrievedAtUtc) return "source_revision_or_retrieval_mismatch";
        if (source.CalendarIdentifier != specification.CalendarIdentifier || source.CalendarVersion != specification.CalendarVersion) return "calendar_identity_mismatch";
        if (!source.ExceptionalCalendarClosures.SequenceEqual(specification.ExceptionalCalendarClosures)) return "calendar_closures_mismatch";
        if (result.ReadinessAssessment.HistoricalEvidenceIndependentlyVerified != expected.HistoricalEvidenceIndependentlyVerified) return "historical_evidence_mismatch";
        return null;
    }

    internal static int FindObservationIndex(ImmutableArray<HistoricalDatasetObservation> observations, DateOnly sessionDate)
    {
        int low = 0;
        int high = observations.Length - 1;
        while (low <= high)
        {
            int middle = low + ((high - low) / 2);
            int comparison = observations[middle].SessionDate.CompareTo(sessionDate);
            if (comparison == 0) return middle;
            if (comparison < 0) low = middle + 1; else high = middle - 1;
        }

        return -1;
    }

    private static DescriptiveExperimentCandidateOrigin CreateExcludedCandidate(
        int ordinal,
        DateOnly date,
        DateTimeOffset? cutoff,
        string reason)
    {
        ImmutableArray<DescriptiveExperimentConfigurationPreflight> configurations = DescriptiveExperimentConfiguration.FixedMatrix
            .Select(configuration => new DescriptiveExperimentConfigurationPreflight(
                configuration.ExperimentIdentifier,
                configuration.Transformation.ConfigurationIdentity,
                DescriptiveExperimentSpecification.FittingObservationCount,
                configuration.RequiredWarmupObservationCount,
                DescriptiveExperimentEligibilityStatus.Excluded,
                DiagnosticPrefix + reason,
                "OriginUnavailable",
                [],
                null,
                null))
            .ToImmutableArray();
        return new DescriptiveExperimentCandidateOrigin(ordinal, date, cutoff, configurations, false, [DiagnosticPrefix + reason]);
    }

    internal static bool IsCandidateExclusion(ObservationDomainPreparationStatus status) => status is
        ObservationDomainPreparationStatus.OriginInvalid
        or ObservationDomainPreparationStatus.OriginUnavailable
        or ObservationDomainPreparationStatus.InsufficientHistory
        or ObservationDomainPreparationStatus.InsufficientWarmup
        or ObservationDomainPreparationStatus.MissingSessionsRejected;

    internal static string MapCandidateReason(ObservationDomainPreparationStatus status) => status switch
    {
        ObservationDomainPreparationStatus.OriginInvalid => DiagnosticPrefix + "origin_invalid",
        ObservationDomainPreparationStatus.OriginUnavailable => DiagnosticPrefix + "origin_unavailable",
        ObservationDomainPreparationStatus.InsufficientHistory => DiagnosticPrefix + "insufficient_fitting_history",
        ObservationDomainPreparationStatus.InsufficientWarmup => DiagnosticPrefix + "insufficient_warmup",
        ObservationDomainPreparationStatus.MissingSessionsRejected => DiagnosticPrefix + "missing_sessions_rejected",
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };

    private static DescriptiveExperimentPreflightStatus MapFatalStatus(ObservationDomainPreparationStatus status) => status switch
    {
        ObservationDomainPreparationStatus.UnsupportedCalendar => DescriptiveExperimentPreflightStatus.UnsupportedCalendar,
        ObservationDomainPreparationStatus.ResourceLimit => DescriptiveExperimentPreflightStatus.ResourceLimit,
        _ => DescriptiveExperimentPreflightStatus.SourceRejected,
    };

    private static string MapFatalCode(ObservationDomainPreparationResult result) => result.Status switch
    {
        ObservationDomainPreparationStatus.UnsupportedCalendar => DiagnosticPrefix + "calendar_unsupported",
        ObservationDomainPreparationStatus.ResourceLimit => DiagnosticPrefix + "prepared_observation_limit",
        ObservationDomainPreparationStatus.ImportRejected => DiagnosticPrefix + "source_admission_rejected",
        _ => DiagnosticPrefix + "source_admission_invalid",
    };

    private static bool SupportsAreIdentical(List<ObservationDomainSeries> series, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (series.Count < 2) return true;
        ObservationDomainSeries first = series[0];
        for (int index = 1; index < series.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ObservationDomainSeries other = series[index];
            if (first.FittingValues.Length != other.FittingValues.Length
                || first.FittingMappings.Length != other.FittingMappings.Length
                || first.ProspectiveTargets.Length != other.ProspectiveTargets.Length
                || !MetadataSupportsMatch(first.Metadata, other.Metadata))
            {
                return false;
            }

            for (int supportIndex = 0; supportIndex < first.FittingValues.Length; supportIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (first.FittingValues[supportIndex] != other.FittingValues[supportIndex]
                    || first.FittingMappings[supportIndex] != other.FittingMappings[supportIndex])
                {
                    return false;
                }
            }

            for (int targetIndex = 0; targetIndex < first.ProspectiveTargets.Length; targetIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (first.ProspectiveTargets[targetIndex] != other.ProspectiveTargets[targetIndex])
                {
                    return false;
                }
            }
        }

        return true;
    }

    internal static bool ValidateFittingSupportIntegrity(
        IReadOnlyList<string> fittingSupportIdentities,
        IReadOnlyList<ObservationDomainSeries> series,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fittingSupportIdentities);
        ArgumentNullException.ThrowIfNull(series);
        cancellationToken.ThrowIfCancellationRequested();
        if (fittingSupportIdentities.Count != series.Count)
        {
            return false;
        }

        string? expectedIdentity = null;
        for (int index = 0; index < fittingSupportIdentities.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string identity = fittingSupportIdentities[index];
            if (string.IsNullOrWhiteSpace(identity)
                || (expectedIdentity is not null && !string.Equals(expectedIdentity, identity, StringComparison.Ordinal)))
            {
                return false;
            }

            expectedIdentity = identity;
        }

        return SupportsAreIdentical(series.ToList(), cancellationToken);
    }

    private static bool MetadataSupportsMatch(ObservationDomainSeriesMetadata left, ObservationDomainSeriesMetadata right) =>
        left.Instrument.InstrumentId == right.Instrument.InstrumentId
        && left.Instrument.Symbol == right.Instrument.Symbol
        && left.Instrument.Exchange == right.Instrument.Exchange
        && left.Instrument.Currency == right.Instrument.Currency
        && left.Instrument.AssetType == right.Instrument.AssetType
        && left.HistoricalImportId == right.HistoricalImportId
        && left.HistoricalImportFingerprint == right.HistoricalImportFingerprint
        && left.SourceSha256 == right.SourceSha256
        && left.PriceBasis == right.PriceBasis
        && left.AdmissionMode == right.AdmissionMode
        && left.InformationCutoffUtc == right.InformationCutoffUtc
        && left.OriginSession == right.OriginSession
        && left.EffectiveFittingObservationCount == right.EffectiveFittingObservationCount
        && left.GapPolicy == right.GapPolicy;

    internal static (ImmutableArray<string> Codes, bool Truncated) SummarizeDiagnosticCodes(IEnumerable<string> diagnosticCodes)
    {
        ArgumentNullException.ThrowIfNull(diagnosticCodes);
        ImmutableArray<string>.Builder codes = ImmutableArray.CreateBuilder<string>();
        int consumed = 0;
        foreach (string diagnosticCode in diagnosticCodes)
        {
            if (consumed++ == 64)
            {
                return (codes.ToImmutable(), true);
            }

            ArgumentException.ThrowIfNullOrWhiteSpace(diagnosticCode, nameof(diagnosticCodes));
            string normalized = diagnosticCode.Trim();
            if (normalized.Length > 512 || normalized.Any(char.IsControl))
            {
                throw new ArgumentException("Diagnostic codes must be bounded and contain no control characters.", nameof(diagnosticCodes));
            }

            if (!codes.Contains(normalized))
            {
                codes.Add(normalized);
            }
        }

        return (codes.ToImmutable(), false);
    }

    private static DescriptiveExperimentPreflightResult Failure(
        DescriptiveExperimentPreflightStatus status,
        DescriptiveExperimentSpecification specification,
        string code) => DescriptiveExperimentPreflightResult.Failure(
            status,
            specification,
            code.StartsWith(DiagnosticPrefix, StringComparison.Ordinal) ? code : DiagnosticPrefix + code);

    internal sealed class DescriptiveExperimentResourceLimitException(string code) : Exception
    {
        public string Code { get; } = DiagnosticPrefix + code;
    }
}