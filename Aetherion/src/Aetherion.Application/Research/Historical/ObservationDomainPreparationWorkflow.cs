using System.Collections.Immutable;
using System.Globalization;
using Aetherion.Analysis.Contracts;
using Aetherion.Application.HistoricalData;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Historical;
using Aetherion.MarketData.Validation;

namespace Aetherion.Application.Research.Historical;

public sealed class ObservationDomainPreparationWorkflow
{
    public const int MaximumPreparedObservationCount = ObservationDomainResourcePolicy.MaximumPreparedObservationCount;

    private const string DiagnosticPrefix = "aetherion.a2.observation_domain.";
    private readonly HistoricalResearchDatasetAdapter datasetAdapter = new();

    public async Task<ObservationDomainPreparationResult> PrepareAsync(
        ObservationDomainPreparationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ObservationDomainPreparationResult? validation = ValidateRequest(request);
        if (validation is not null)
        {
            return validation;
        }

        cancellationToken.ThrowIfCancellationRequested();
        HistoricalDatasetStoredImport imported;
        try
        {
            imported = await new HistoricalDatasetArtifactStore(request.HistoricalDataStoreDirectory)
                .GetAsync(request.HistoricalImportId, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (CorruptHistoricalDatasetArtifactException exception)
        {
            return Failure(
                ObservationDomainPreparationStatus.InvalidSource,
                "import_corrupt",
                "The verified historical import failed artifact integrity or replay validation.",
                exception.Message);
        }
        catch (HistoricalDatasetArtifactStoreException exception)
        {
            return Failure(
                ObservationDomainPreparationStatus.ImportUnavailable,
                "import_unavailable",
                "The requested verified historical import could not be loaded.",
                exception.Message);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failure(
                ObservationDomainPreparationStatus.ImportUnavailable,
                "import_unavailable",
                "The requested verified historical import could not be read.",
                exception.Message);
        }

        ObservationDomainPreparationResult? admissionFailure = TryCreateAdmittedDataset(imported, request, cancellationToken, out HistoricalResearchDataset? dataset);
        if (admissionFailure is not null)
        {
            return admissionFailure;
        }

        ArgumentNullException.ThrowIfNull(dataset);
        return PrepareAdmittedDataset(dataset, request, cancellationToken);
    }

    internal ObservationDomainPreparationResult? TryCreateAdmittedDataset(
        HistoricalDatasetStoredImport imported,
        ObservationDomainPreparationRequest request,
        CancellationToken cancellationToken,
        out HistoricalResearchDataset? dataset)
    {
        ArgumentNullException.ThrowIfNull(imported);
        ArgumentNullException.ThrowIfNull(request);
        dataset = null;
        cancellationToken.ThrowIfCancellationRequested();
        HistoricalDatasetObservation? invalidRevision = null;
        foreach (HistoricalDatasetObservation observation in imported.Result.Observations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (observation.ProviderRevisionId?.Any(char.IsControl) == true)
            {
                invalidRevision = observation;
                break;
            }
        }

        if (invalidRevision is not null)
        {
            return ObservationDomainPreparationResult.Failure(
                ObservationDomainPreparationStatus.InvalidSource,
                new ObservationDomainDiagnostic(
                    DiagnosticPrefix + "provider_revision_invalid",
                    "Source provider revision metadata contains unsupported control characters.",
                    ObservationDomainDiagnosticSeverity.Error,
                    invalidRevision.SessionDate,
                    invalidRevision.SourceRowNumber),
                imported.Result.QualityReport.Diagnostics);
        }

        try
        {
            _ = HistoricalImportCalendarResolver.Resolve(imported.Result.Specification);
        }
        catch (NotSupportedException exception)
        {
            return Failure(
                ObservationDomainPreparationStatus.UnsupportedCalendar,
                "calendar_unsupported",
                "The verified import uses a calendar that is not supported by observation preparation.",
                exception.Message,
                imported.Result.QualityReport.Diagnostics);
        }

        try
        {
            dataset = datasetAdapter.AdaptForObservationDomain(imported, request, cancellationToken);
            return null;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HistoricalResearchAdmissionException exception)
        {
            return Failure(
                ObservationDomainPreparationStatus.ImportRejected,
                "import_not_admissible",
                "The verified import does not satisfy the existing historical research admission rules.",
                exception.Message,
                imported.Result.QualityReport.Diagnostics);
        }
        catch (NotSupportedException exception)
        {
            return Failure(
                ObservationDomainPreparationStatus.UnsupportedCalendar,
                "calendar_range_unsupported",
                "The verified calendar cannot evaluate one or more imported observation dates.",
                exception.Message,
                imported.Result.QualityReport.Diagnostics);
        }
    }

    internal ObservationDomainPreparationResult PrepareAdmittedDatasetForPreflight(
        HistoricalResearchDataset dataset,
        ObservationDomainPreparationRequest request,
        CancellationToken cancellationToken) =>
        PrepareAdmittedDataset(dataset, request, cancellationToken);

    private static ObservationDomainPreparationResult? ValidateRequest(ObservationDomainPreparationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.HistoricalDataStoreDirectory)
            || !Path.IsPathFullyQualified(request.HistoricalDataStoreDirectory)
            || !IsValidImportId(request.HistoricalImportId)
            || string.IsNullOrWhiteSpace(request.ExpectedInstrumentId)
            || string.IsNullOrWhiteSpace(request.CalendarIdentifier)
            || string.IsNullOrWhiteSpace(request.CalendarVersion)
            || request.OriginSession == default
            || !Enum.IsDefined(request.ResearchMode)
            || !Enum.IsDefined(request.WindowPolicy)
            || !Enum.IsDefined(request.GapPolicy)
            || (request.ResearchMode == HistoricalResearchMode.StrictPointInTime
                ? !request.InformationCutoffUtc.HasValue
                    || request.InformationCutoffUtc.Value == default
                    || request.InformationCutoffUtc.Value.Offset != TimeSpan.Zero
                : request.InformationCutoffUtc.HasValue)
            || (request.WindowPolicy == ObservationWindowPolicy.ExpandingHistory
                ? request.RollingObservationCount.HasValue
                : !request.RollingObservationCount.HasValue || request.RollingObservationCount.Value <= 0)
            || request.WarmupObservationCount < 0)
        {
            return Failure(
                ObservationDomainPreparationStatus.InvalidConfiguration,
                "configuration_invalid",
                "Observation preparation requires a valid import, instrument, calendar, origin, mode, window, gap policy, and compatible cutoff.");
        }

        long requestedContextCount = (long)(request.RollingObservationCount ?? 0) + request.WarmupObservationCount;
        if (requestedContextCount > MaximumPreparedObservationCount
            || request.WarmupObservationCount > MaximumPreparedObservationCount)
        {
            return Failure(
                ObservationDomainPreparationStatus.ResourceLimit,
                "resource_limit",
                $"Prepared fitting and warm-up context may not exceed {MaximumPreparedObservationCount.ToString(CultureInfo.InvariantCulture)} observations.");
        }

        return null;
    }

    private static ObservationDomainPreparationResult PrepareAdmittedDataset(
        HistoricalResearchDataset dataset,
        ObservationDomainPreparationRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        HistoricalDatasetImportResult importedResult = dataset.Imported.Result;
        HistoricalDatasetImportSpecification specification = importedResult.Specification;
        ImmutableArray<HistoricalDatasetObservation> sourceObservations = importedResult.Observations;
        ImmutableArray<MarketBar> bars = dataset.Snapshot.Bars;
        ImmutableArray<MarketDataDiagnostic> sourceDiagnostics = importedResult.QualityReport.Diagnostics;
        if (sourceObservations.IsDefaultOrEmpty || sourceObservations.Length != bars.Length)
        {
            return Failure(
                ObservationDomainPreparationStatus.InvalidSource,
                "source_observations_inconsistent",
                "The verified import and admitted market-data snapshot have inconsistent observation counts.",
                sourceQualityDiagnostics: sourceDiagnostics);
        }

        DateOnly? previousDate = null;
        for (int index = 0; index < sourceObservations.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HistoricalDatasetObservation sourceObservation = sourceObservations[index];
            MarketBar bar = bars[index];
            if ((previousDate.HasValue && sourceObservation.SessionDate <= previousDate.Value)
                || sourceObservation.SessionDate != bar.SessionDate
                || sourceObservation.NormalizedAdjustedClose != bar.AdjustedClose)
            {
                return Failure(
                    ObservationDomainPreparationStatus.InvalidSource,
                    "source_observation_mapping_invalid",
                    "Verified source observations are not uniquely ordered or do not align with the admitted snapshot.",
                    sourceQualityDiagnostics: sourceDiagnostics);
            }

            previousDate = sourceObservation.SessionDate;
        }

        bool isOriginSession;
        try
        {
            isOriginSession = dataset.Calendar.IsTradingSession(request.OriginSession);
        }
        catch (NotSupportedException exception)
        {
            return Failure(
                ObservationDomainPreparationStatus.UnsupportedCalendar,
                "calendar_origin_unsupported",
                "The declared calendar does not support the requested origin date.",
                exception.Message,
                sourceDiagnostics);
        }

        if (!isOriginSession)
        {
            return Failure(
                ObservationDomainPreparationStatus.OriginInvalid,
                "origin_not_a_session",
                "The requested origin is not a scheduled session in the verified import calendar.",
                sourceQualityDiagnostics: sourceDiagnostics);
        }

        int originIndex = FindObservationIndex(sourceObservations, request.OriginSession);
        if (originIndex < 0)
        {
            return Failure(
                ObservationDomainPreparationStatus.OriginUnavailable,
                "origin_observation_missing",
                "The requested origin has no admitted source observation.",
                sourceQualityDiagnostics: sourceDiagnostics);
        }

        HistoricalDatasetObservation originObservation = sourceObservations[originIndex];
        if (request.ResearchMode == HistoricalResearchMode.StrictPointInTime
            && originObservation.DataAvailableAtUtc != request.InformationCutoffUtc)
        {
            return Failure(
                ObservationDomainPreparationStatus.OriginUnavailable,
                "origin_not_available_at_cutoff",
                "Strict point-in-time preparation requires the information cutoff to equal the origin adjusted-close availability timestamp.",
                sourceQualityDiagnostics: sourceDiagnostics);
        }

        ImmutableArray<EligibleObservation>.Builder eligibleBuilder = ImmutableArray.CreateBuilder<EligibleObservation>();
        for (int index = 0; index < sourceObservations.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HistoricalDatasetObservation observation = sourceObservations[index];
            if (observation.SessionDate > request.OriginSession)
            {
                continue;
            }

            if (request.ResearchMode == HistoricalResearchMode.StrictPointInTime
                && (!observation.DataAvailableAtUtc.HasValue
                    || observation.DataAvailableAtUtc.Value > request.InformationCutoffUtc!.Value))
            {
                continue;
            }

            ObservationAvailabilityEvidence evidence = request.ResearchMode == HistoricalResearchMode.StrictPointInTime
                ? ObservationAvailabilityEvidence.AvailableByCutoff
                : observation.DataAvailableAtUtc.HasValue
                    ? ObservationAvailabilityEvidence.RetrospectiveAvailabilityKnown
                    : ObservationAvailabilityEvidence.RetrospectiveAvailabilityUnknown;
            eligibleBuilder.Add(new EligibleObservation(observation, bars[index], evidence));
        }

        ImmutableArray<EligibleObservation> eligible = eligibleBuilder.ToImmutable();
        if (eligible.IsEmpty || eligible[^1].Source.SessionDate != request.OriginSession)
        {
            return Failure(
                ObservationDomainPreparationStatus.OriginUnavailable,
                "origin_not_eligible",
                "The origin observation is not eligible under the selected research mode and information boundary.",
                sourceQualityDiagnostics: sourceDiagnostics,
                eligibleObservationCount: eligible.Length);
        }

        int fittingCount;
        int fittingStartIndex;
        if (request.WindowPolicy == ObservationWindowPolicy.ExpandingHistory)
        {
            fittingCount = eligible.Length;
            fittingStartIndex = 0;
            if (fittingCount > MaximumPreparedObservationCount)
            {
                return Failure(
                    ObservationDomainPreparationStatus.ResourceLimit,
                    "resource_limit",
                    $"Expanding history exceeds the {MaximumPreparedObservationCount.ToString(CultureInfo.InvariantCulture)}-observation preparation limit.",
                    sourceQualityDiagnostics: sourceDiagnostics,
                    eligibleObservationCount: fittingCount);
            }
        }
        else
        {
            fittingCount = request.RollingObservationCount!.Value;
            if (eligible.Length < fittingCount)
            {
                return Failure(
                    ObservationDomainPreparationStatus.InsufficientHistory,
                    "insufficient_fitting_history",
                    $"The origin has {eligible.Length.ToString(CultureInfo.InvariantCulture)} eligible observations; exactly {fittingCount.ToString(CultureInfo.InvariantCulture)} are required.",
                    sourceQualityDiagnostics: sourceDiagnostics,
                    eligibleObservationCount: eligible.Length);
            }

            fittingStartIndex = eligible.Length - fittingCount;
        }

        if ((long)fittingCount + request.WarmupObservationCount > MaximumPreparedObservationCount)
        {
            return Failure(
                ObservationDomainPreparationStatus.ResourceLimit,
                "resource_limit",
                $"Prepared fitting and warm-up context may not exceed {MaximumPreparedObservationCount.ToString(CultureInfo.InvariantCulture)} observations.",
                sourceQualityDiagnostics: sourceDiagnostics,
                eligibleObservationCount: eligible.Length);
        }

        int warmupStartIndex = fittingStartIndex - request.WarmupObservationCount;
        if (warmupStartIndex < 0)
        {
            return Failure(
                ObservationDomainPreparationStatus.InsufficientWarmup,
                "insufficient_warmup_history",
                $"The requested {request.WarmupObservationCount.ToString(CultureInfo.InvariantCulture)} warm-up observation(s) precede the available eligible history.",
                sourceQualityDiagnostics: sourceDiagnostics,
                eligibleObservationCount: eligible.Length);
        }

        DateOnly contextStart = eligible[warmupStartIndex].Source.SessionDate;
        DateOnly fittingStart = eligible[fittingStartIndex].Source.SessionDate;
        ImmutableArray<DateOnly> missingSessions = importedResult.QualityReport.Diagnostics
            .Where(item => item.Code == "data.missing_trading_session"
                && item.SessionDate.HasValue
                && item.SessionDate.Value >= contextStart
                && item.SessionDate.Value <= request.OriginSession)
            .Select(item => item.SessionDate!.Value)
            .Distinct()
            .Order()
            .ToImmutableArray();
        if (!missingSessions.IsEmpty && request.GapPolicy == ObservationGapPolicy.Reject)
        {
            ImmutableArray<ObservationDomainDiagnostic> gapDiagnostics = missingSessions
                .Select(session => new ObservationDomainDiagnostic(
                    DiagnosticPrefix + "missing_expected_session",
                    "A genuine missing expected session is not permitted by the selected observation-domain gap policy.",
                    ObservationDomainDiagnosticSeverity.Error,
                    session))
                .ToImmutableArray();
            return ObservationDomainPreparationResult.Failure(
                ObservationDomainPreparationStatus.MissingSessionsRejected,
                gapDiagnostics,
                sourceDiagnostics,
                eligible.Length);
        }

        ImmutableArray<ObservationDomainDiagnostic>.Builder diagnostics = ImmutableArray.CreateBuilder<ObservationDomainDiagnostic>();
        if (!missingSessions.IsEmpty)
        {
            foreach (DateOnly missingSession in missingSessions)
            {
                cancellationToken.ThrowIfCancellationRequested();
                diagnostics.Add(new ObservationDomainDiagnostic(
                    DiagnosticPrefix + "missing_expected_session_compressed",
                    "A genuine missing expected session is omitted from numerical samples; eligible observations remain contiguous.",
                    ObservationDomainDiagnosticSeverity.Warning,
                    missingSession));
            }
        }

        if (request.ResearchMode == HistoricalResearchMode.StrictPointInTime)
        {
            foreach (HistoricalDatasetObservation observation in sourceObservations)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (observation.SessionDate >= contextStart
                    && observation.SessionDate <= request.OriginSession
                    && observation.DataAvailableAtUtc > request.InformationCutoffUtc)
                {
                    diagnostics.Add(new ObservationDomainDiagnostic(
                        DiagnosticPrefix + "observation_unavailable_at_cutoff",
                        "The source observation was excluded because it was not available at the strict information cutoff.",
                        ObservationDomainDiagnosticSeverity.Warning,
                        observation.SessionDate,
                        observation.SourceRowNumber));
                }
            }
        }

        int unknownRetrospectiveAvailabilityCount = eligible
            .Skip(warmupStartIndex)
            .Take(fittingCount + request.WarmupObservationCount)
            .Count(item => !item.Source.DataAvailableAtUtc.HasValue);
        if (unknownRetrospectiveAvailabilityCount > 0)
        {
            diagnostics.Add(new ObservationDomainDiagnostic(
                DiagnosticPrefix + "retrospective_availability_unknown",
                $"{unknownRetrospectiveAvailabilityCount.ToString(CultureInfo.InvariantCulture)} prepared observation(s) have unknown historical availability; retrospective mode does not treat them as point-in-time verified.",
                ObservationDomainDiagnosticSeverity.Warning));
        }

        ImmutableArray<ObservationDomainTarget> targets;
        try
        {
            targets = BuildProspectiveTargets(request.OriginSession, fittingCount, dataset, cancellationToken);
        }
        catch (NotSupportedException exception)
        {
            return Failure(
                ObservationDomainPreparationStatus.UnsupportedCalendar,
                "calendar_target_range_unsupported",
                "The declared calendar cannot represent the next five scheduled target sessions.",
                exception.Message,
                sourceDiagnostics);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            return Failure(
                ObservationDomainPreparationStatus.UnsupportedCalendar,
                "calendar_target_range_unsupported",
                "The declared calendar cannot represent the next five scheduled target sessions.",
                exception.Message,
                sourceDiagnostics);
        }

        ImmutableArray<decimal>.Builder fittingValues = ImmutableArray.CreateBuilder<decimal>(fittingCount);
        ImmutableArray<ObservationCoordinateMapping>.Builder fittingMappings = ImmutableArray.CreateBuilder<ObservationCoordinateMapping>(fittingCount);
        for (int index = 0; index < fittingCount; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            EligibleObservation observation = eligible[fittingStartIndex + index];
            if (observation.Bar.AdjustedClose is not decimal value || value <= 0)
            {
                return Failure(
                    ObservationDomainPreparationStatus.InvalidSource,
                    "adjusted_close_invalid",
                    "Every prepared observation must have a positive normalized adjusted-close value.",
                    sourceQualityDiagnostics: sourceDiagnostics);
            }

            fittingValues.Add(value);
            fittingMappings.Add(CreateMapping(index, observation));
        }

        ImmutableArray<decimal>.Builder warmupValues = ImmutableArray.CreateBuilder<decimal>(request.WarmupObservationCount);
        ImmutableArray<ObservationCoordinateMapping>.Builder warmupMappings = ImmutableArray.CreateBuilder<ObservationCoordinateMapping>(request.WarmupObservationCount);
        for (int index = 0; index < request.WarmupObservationCount; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            EligibleObservation observation = eligible[warmupStartIndex + index];
            if (observation.Bar.AdjustedClose is not decimal value || value <= 0)
            {
                return Failure(
                    ObservationDomainPreparationStatus.InvalidSource,
                    "adjusted_close_invalid",
                    "Every prepared warm-up observation must have a positive normalized adjusted-close value.",
                    sourceQualityDiagnostics: sourceDiagnostics);
            }

            warmupValues.Add(value);
            warmupMappings.Add(CreateMapping(index - request.WarmupObservationCount, observation));
        }

        ObservationDomainSeriesMetadata metadata = new(
            dataset.Snapshot.Instrument,
            dataset.Imported.ImportId,
            importedResult.ResearchFingerprint.Value,
            importedResult.SourceSha256,
            specification.SourceIdentifier!,
            specification.DatasetIdentifier,
            specification.ProviderRevisionIdentifier,
            specification.SourceRetrievedAtUtc,
            specification.DeclaredMarket,
            specification.DeclaredTimeZoneId,
            specification.AvailabilityPolicy.ToString(),
            specification.CalendarIdentifier,
            specification.CalendarVersion,
            specification.ExceptionalCalendarClosures,
            specification.PriceAdjustmentPolicy,
            specification.ProviderAdjustmentMethodology,
            importedResult.ReadinessAssessment.HistoricalEvidenceIndependentlyVerified,
            request.ResearchMode == HistoricalResearchMode.StrictPointInTime
                ? ObservationDomainAdmissionMode.StrictPointInTime
                : ObservationDomainAdmissionMode.Retrospective,
            request.OriginSession,
            request.InformationCutoffUtc,
            request.WindowPolicy,
            request.RollingObservationCount,
            fittingCount,
            fittingStart,
            request.WarmupObservationCount,
            request.WarmupObservationCount > 0 ? eligible[warmupStartIndex].Source.SessionDate : null,
            request.WarmupObservationCount > 0 ? eligible[fittingStartIndex - 1].Source.SessionDate : null,
            request.GapPolicy);

        ObservationDomainSeries series = new(
            fittingValues,
            fittingMappings,
            warmupValues,
            warmupMappings,
            targets,
            missingSessions,
            diagnostics,
            metadata);
        return ObservationDomainPreparationResult.Ready(series, sourceDiagnostics, eligible.Length);
    }

    private static ImmutableArray<ObservationDomainTarget> BuildProspectiveTargets(
        DateOnly origin,
        int fittingCount,
        HistoricalResearchDataset dataset,
        CancellationToken cancellationToken)
    {
        ImmutableArray<ObservationDomainTarget>.Builder targets = ImmutableArray.CreateBuilder<ObservationDomainTarget>(5);
        DateOnly target = origin;
        for (int horizon = 1; horizon <= 5; horizon++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            target = dataset.Calendar.NextTradingSession(target);
            targets.Add(new ObservationDomainTarget(horizon, fittingCount - 1 + horizon, target));
        }

        return targets.ToImmutable();
    }

    private static ObservationCoordinateMapping CreateMapping(int coordinate, EligibleObservation observation) =>
        new(
            coordinate,
            observation.Source.SourceRowNumber,
            observation.Source.SessionDate,
            observation.Source.DataAvailableAtUtc,
            observation.Source.ProviderRevisionId,
            observation.AvailabilityEvidence);

    private static int FindObservationIndex(ImmutableArray<HistoricalDatasetObservation> observations, DateOnly sessionDate)
    {
        int low = 0;
        int high = observations.Length - 1;
        while (low <= high)
        {
            int middle = low + ((high - low) / 2);
            int comparison = observations[middle].SessionDate.CompareTo(sessionDate);
            if (comparison == 0)
            {
                return middle;
            }

            if (comparison < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return -1;
    }

    private static bool IsValidImportId(string? importId) =>
        importId is { Length: 39 }
        && importId.StartsWith("import-", StringComparison.Ordinal)
        && importId.AsSpan(7).ToString().All(character => character is >= '0' and <= '9' or >= 'a' and <= 'f');

    private static ObservationDomainPreparationResult Failure(
        ObservationDomainPreparationStatus status,
        string code,
        string message,
        string? detail = null,
        IEnumerable<MarketDataDiagnostic>? sourceQualityDiagnostics = null,
        int? eligibleObservationCount = null)
    {
        string fullMessage = detail is null ? message : $"{message} {detail}";
        ObservationDomainDiagnostic diagnostic = new(
            DiagnosticPrefix + code,
            fullMessage,
            ObservationDomainDiagnosticSeverity.Error);
        return ObservationDomainPreparationResult.Failure(status, diagnostic, sourceQualityDiagnostics, eligibleObservationCount);
    }

    private sealed record EligibleObservation(
        HistoricalDatasetObservation Source,
        MarketBar Bar,
        ObservationAvailabilityEvidence AvailabilityEvidence);
}
