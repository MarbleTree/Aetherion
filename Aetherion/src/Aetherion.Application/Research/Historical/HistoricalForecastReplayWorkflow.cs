using System.Collections.Immutable;
using System.Globalization;
using Aetherion.Application.HistoricalData;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Contracts;
using Aetherion.MarketData.Historical;
using Aetherion.MarketData.Validation;
using Aetherion.Research.Contracts;

namespace Aetherion.Application.Research.Historical;

public sealed class HistoricalForecastReplayWorkflow
{
    private const int MovingAverageWarmupSessions = 19;
    private readonly TimeProvider timeProvider;

    public HistoricalForecastReplayWorkflow(TimeProvider? timeProvider = null)
    {
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<HistoricalForecastReplayResult> ReplayAsync(
        HistoricalForecastReplayRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        DateTimeOffset replayExecutedAtUtc = timeProvider.GetUtcNow().ToUniversalTime();

        HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(request.HistoricalDataStoreDirectory)
            .GetAsync(request.HistoricalImportId, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        HistoricalDatasetImportResult importResult = imported.Result;
        HistoricalDatasetImportSpecification importSpecification = importResult.Specification;
        if (!string.Equals(imported.ImportId, request.HistoricalImportId, StringComparison.Ordinal))
        {
            throw new HistoricalForecastReplayException("replay.import_id_mismatch", "Verified import ID differs from the requested historical import.");
        }

        if (!string.Equals(importSpecification.Instrument.InstrumentId, request.ExpectedInstrumentId, StringComparison.Ordinal))
        {
            throw new HistoricalForecastReplayException("replay.instrument_mismatch", "Requested instrument identity does not match the verified historical import.");
        }

        if (!string.Equals(importSpecification.CalendarIdentifier, request.CalendarIdentifier, StringComparison.Ordinal)
            || !string.Equals(importSpecification.CalendarVersion, request.CalendarVersion, StringComparison.Ordinal))
        {
            throw new HistoricalForecastReplayException("replay.calendar_mismatch", "Requested calendar identity does not match the verified historical import.");
        }

        if (importResult.Observations.IsDefaultOrEmpty)
        {
            throw new HistoricalForecastReplayException("replay.import_empty", "The verified historical import contains no admitted observations.");
        }

        ITradingCalendar calendar;
        try
        {
            calendar = HistoricalImportCalendarResolver.Resolve(importSpecification);
        }
        catch (NotSupportedException exception)
        {
            throw new HistoricalForecastReplayException("replay.calendar_unsupported", "The verified import's trading calendar is not supported for replay.", exception);
        }

        DateOnly finalAdmittedSession = importResult.Observations[^1].SessionDate;
        DateOnly origin = ResolveOrigin(request, importResult, finalAdmittedSession, calendar, cancellationToken);
        ImmutableArray<DateOnly> targetDates = ResolveTargetDates(origin, finalAdmittedSession, calendar, cancellationToken);
        HistoricalDatasetObservation? originObservation = importResult.Observations
            .FirstOrDefault(observation => observation.SessionDate == origin);
        if (originObservation is null)
        {
            throw new HistoricalForecastReplayException(
                "replay.origin_unavailable",
                $"Forecast origin {origin.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} has no admitted historical observation.");
        }

        if (originObservation.NormalizedAdjustedClose is not > 0)
        {
            throw new HistoricalForecastReplayException(
                "replay.adjusted_close_unavailable",
                $"Forecast origin {origin.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} has no positive normalized adjusted-close observation; raw close is not used as a fallback.");
        }

        if (request.ResearchMode == HistoricalResearchMode.StrictPointInTime
            && (!originObservation.DataAvailableAtUtc.HasValue
                || originObservation.DataAvailableAtUtc.Value > request.EvaluationAsOfUtc!.Value))
        {
            throw new HistoricalForecastReplayException(
                "replay.origin_not_available_by_cutoff",
                "The forecast origin's adjusted close is not available by the required strict-mode evaluation cutoff.");
        }

        HistoricalResearchRunConfiguration configuration = HistoricalResearchRunConfiguration.CreateForReplay(request, origin, targetDates);
        HistoricalResearchDataset dataset = new HistoricalResearchDatasetAdapter().Adapt(imported, configuration, cancellationToken);
        HistoricalResearchRunOutcome run = await new HistoricalResearchRunWorkflow()
            .RunAsync(configuration, dataset, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        HistoricalResearchStoredRun verifiedRun = await new HistoricalResearchArtifactStore(
                request.ResearchStoreDirectory,
                request.HistoricalDataStoreDirectory)
            .GetAsync(run.RunId, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        HistoricalForecastReplayContent content = CreateContent(
            request,
            dataset,
            verifiedRun,
            origin,
            targetDates,
            calendar,
            cancellationToken);
        HistoricalForecastReplayOperationalMetadata operationalMetadata = new(
            verifiedRun.Manifest.RunId,
            verifiedRun.Manifest.ExecutedAtUtc,
            replayExecutedAtUtc);
        return new HistoricalForecastReplayResult(content, operationalMetadata);
    }

    private static DateOnly ResolveOrigin(
        HistoricalForecastReplayRequest request,
        HistoricalDatasetImportResult importResult,
        DateOnly finalAdmittedSession,
        ITradingCalendar calendar,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.ForecastOriginSession.HasValue)
        {
            DateOnly explicitOrigin = request.ForecastOriginSession.Value;
            if (!calendar.IsTradingSession(explicitOrigin))
            {
                throw new HistoricalForecastReplayException(
                    "replay.origin_not_a_session",
                    $"Explicit forecast origin {explicitOrigin.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} is not a session in the imported calendar.");
            }

            if (explicitOrigin >= finalAdmittedSession)
            {
                throw new HistoricalForecastReplayException(
                    "replay.origin_outside_historical_range",
                    "Explicit forecast origin must precede the final admitted historical observation so that historical targets can be evaluated.");
            }

            return explicitOrigin;
        }

        if (importResult.Observations.Length <= 5)
        {
            throw new HistoricalForecastReplayException(
                "replay.insufficient_data",
                "Default replay requires more than five admitted historical observations.");
        }

        DateOnly origin = finalAdmittedSession;
        try
        {
            for (int step = 0; step < 5; step++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                origin = calendar.PreviousTradingSession(origin);
            }
        }
        catch (NotSupportedException exception)
        {
            throw new HistoricalForecastReplayException(
                "replay.calendar_history_insufficient",
                "The imported calendar does not provide five scheduled sessions before the final admitted observation.",
                exception);
        }

        return origin;
    }

    private static ImmutableArray<DateOnly> ResolveTargetDates(
        DateOnly origin,
        DateOnly finalAdmittedSession,
        ITradingCalendar calendar,
        CancellationToken cancellationToken)
    {
        ImmutableArray<DateOnly>.Builder targets = ImmutableArray.CreateBuilder<DateOnly>(5);
        DateOnly target = origin;
        try
        {
            for (int horizon = 1; horizon <= 5; horizon++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                target = calendar.NextTradingSession(target);
                targets.Add(target);
            }
        }
        catch (NotSupportedException exception)
        {
            throw new HistoricalForecastReplayException(
                "replay.target_calendar_range_unsupported",
                "The imported calendar cannot represent all five scheduled target sessions.",
                exception);
        }

        if (targets[^1] > finalAdmittedSession)
        {
            throw new HistoricalForecastReplayException(
                "replay.targets_outside_historical_range",
                "All five scheduled target sessions must fall on or before the final admitted observation; later data is not substituted for missing targets.");
        }

        return targets.ToImmutable();
    }

    private HistoricalForecastReplayContent CreateContent(
        HistoricalForecastReplayRequest request,
        HistoricalResearchDataset dataset,
        HistoricalResearchStoredRun storedRun,
        DateOnly origin,
        ImmutableArray<DateOnly> targetDates,
        ITradingCalendar calendar,
        CancellationToken cancellationToken)
    {
        HistoricalResearchForecastLedgerRow[] forecastRows = storedRun.ForecastLedger.ToArray();
        HistoricalResearchEvaluationLedgerRow[] evaluationRows = storedRun.EvaluationLedger.ToArray();
        if (forecastRows.Length != request.ModelIdentities.Length * request.Horizons.Length
            || evaluationRows.Length != forecastRows.Length
            || forecastRows.Any(row => row.OriginSession != origin)
            || forecastRows.Select(row => row.TargetSession).Distinct().Count() != request.Horizons.Length)
        {
            throw new InvalidOperationException("Verified A1.7.2 artifacts do not contain exactly one single-origin result for each model and horizon.");
        }

        ForecastEvaluationCalculationResult calculation = HistoricalResearchReportBuilder.CalculateEvaluation(
            storedRun.Specification,
            storedRun.EvaluationLedger,
            cancellationToken);
        Dictionary<(string Model, int Horizon), ForecastEvaluationRecord> evaluationRecords = calculation.Records
            .ToDictionary(record => (record.Identity.ModelIdentity.ModelIdentifier, record.Identity.HorizonTradingDays));
        ImmutableArray<HistoricalForecastReplayTarget>.Builder targets = ImmutableArray.CreateBuilder<HistoricalForecastReplayTarget>(targetDates.Length);

        foreach (DateOnly targetDate in targetDates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HistoricalResearchEvaluationLedgerRow[] rowsForTarget = evaluationRows
                .Where(row => row.TargetSession == targetDate)
                .ToArray();
            if (rowsForTarget.Length != request.ModelIdentities.Length
                || rowsForTarget.Select(row => row.ModelIdentifier).Distinct(StringComparer.Ordinal).Count() != request.ModelIdentities.Length)
            {
                throw new InvalidOperationException("Verified A1.7.2 evaluation ledger is missing or duplicates a target/model result.");
            }

            HistoricalResearchEvaluationLedgerRow targetOutcome = rowsForTarget[0];
            if (rowsForTarget.Any(row => row.OutcomeStatus != targetOutcome.OutcomeStatus
                || row.ObservedAdjustedClose != targetOutcome.ObservedAdjustedClose
                || row.OutcomeAvailableAtUtc != targetOutcome.OutcomeAvailableAtUtc))
            {
                throw new InvalidOperationException("A1.7.2 model evaluation rows disagree on the actual outcome for a target session.");
            }

            ImmutableArray<HistoricalForecastReplayForecast>.Builder forecasts = ImmutableArray.CreateBuilder<HistoricalForecastReplayForecast>(request.ModelIdentities.Length);
            foreach (ForecastModelIdentity modelIdentity in request.ModelIdentities)
            {
                HistoricalResearchForecastLedgerRow forecast = forecastRows.Single(row =>
                    row.ModelIdentifier == modelIdentity.ModelIdentifier
                    && row.HorizonTradingSessions == targetDates.IndexOf(targetDate) + 1
                    && row.TargetSession == targetDate);
                if (!evaluationRecords.TryGetValue((modelIdentity.ModelIdentifier, forecast.HorizonTradingSessions), out ForecastEvaluationRecord? evaluation))
                {
                    throw new InvalidOperationException("Verified A1.7.2 evaluation calculation is missing a forecast row.");
                }

                decimal? signedError = evaluation.IsScoreable
                    ? checked(evaluation.PredictedAdjustedClose!.Value - evaluation.ObservedAdjustedClose!.Value)
                    : null;
                decimal? percentageError = null;
                string? percentageErrorLimitation = null;
                if (signedError.HasValue)
                {
                    try
                    {
                        percentageError = checked(signedError.Value / evaluation.ObservedAdjustedClose!.Value * 100m);
                    }
                    catch (OverflowException)
                    {
                        percentageErrorLimitation = "Percentage error exceeds the supported decimal range.";
                    }
                }
                else if (forecast.ForecastStatus != ForecastStatus.Success)
                {
                    percentageErrorLimitation = "Percentage error is undefined because the forecast did not succeed.";
                }
                else if (!evaluation.ObservedAdjustedClose.HasValue)
                {
                    percentageErrorLimitation = "Percentage error is undefined because the actual outcome is unavailable or unscoreable.";
                }

                forecasts.Add(new HistoricalForecastReplayForecast(
                    forecast.ModelIdentifier,
                    forecast.ModelVersion,
                    forecast.ModelConfiguration,
                    forecast.OriginSession,
                    forecast.HorizonTradingSessions,
                    forecast.TargetSession,
                    forecast.ForecastStatus,
                    forecast.PredictedAdjustedClose,
                    GetEvaluationStatus(forecast, evaluation, calculation.Status),
                    signedError,
                    evaluation.AbsoluteError,
                    percentageError,
                    percentageErrorLimitation,
                    evaluation.Diagnostics.Select(item => new HistoricalResearchDiagnostic(item.Code, item.Message)).ToImmutableArray()));
            }

            targets.Add(new HistoricalForecastReplayTarget(
                targetDate,
                targetOutcome.OutcomeStatus,
                targetOutcome.ObservedAdjustedClose,
                targetOutcome.OutcomeAvailableAtUtc,
                ActualIsDisplayOnly: true,
                forecasts.ToImmutable()));
        }

        DateTimeOffset? originCutoff = forecastRows.Select(row => row.OriginInformationCutoffUtc).FirstOrDefault(value => value.HasValue);
        HistoricalForecastReplayTrainingWindow trainingWindow = BuildTrainingWindow(
            request,
            dataset,
            origin,
            originCutoff,
            forecastRows,
            calendar,
            cancellationToken);
        HistoricalForecastReplayDisplayContext displayContext = BuildDisplayContext(
            request.DisplayContextLengthTradingSessions,
            origin,
            calendar,
            cancellationToken);
        ImmutableArray<HistoricalForecastReplayPricePoint>.Builder historicalPrices = ImmutableArray.CreateBuilder<HistoricalForecastReplayPricePoint>();
        foreach (MarketBar bar in dataset.Snapshot.Bars)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (bar.SessionDate > origin
                || (request.ResearchMode == HistoricalResearchMode.StrictPointInTime
                    && (bar.Provenance ?? dataset.Snapshot.Provenance).DataAvailableAtUtc > originCutoff))
            {
                continue;
            }

            historicalPrices.Add(new HistoricalForecastReplayPricePoint(
                bar.SessionDate,
                bar.AdjustedClose!.Value,
                bar.SessionDate >= displayContext.DisplayStartSession));
        }
        ImmutableArray<HistoricalResearchDiagnostic> diagnostics = BuildDiagnostics(
            storedRun.Report,
            forecastRows,
            evaluationRows,
            cancellationToken);
        ImmutableArray<string> provenanceLimitations = storedRun.Report.MethodologicalLimitations.Add(
            "A single-origin replay contains at most one outcome per model and horizon; its metrics are descriptive and are not evidence of predictive superiority.");
        string requestFingerprint = request.CreateRequestFingerprint(
            storedRun.Specification.Data.HistoricalImportFingerprint,
            origin);
        HistoricalResearchExperimentSpecificationData specification = storedRun.Specification.Data;
        HistoricalDatasetImportSpecification importSpecification = dataset.Imported.Result.Specification;
        HistoricalForecastReplaySourceMetadata sourceMetadata = new(
            importSpecification.SourceIdentifier,
            importSpecification.SourceFormat,
            importSpecification.SourceFormatVersion,
            importSpecification.SourceFilename,
            importSpecification.DeclaredMarket,
            importSpecification.DeclaredTimeZoneId,
            importSpecification.SourceRetrievedAtUtc,
            importSpecification.AvailabilityPolicy.ToString(),
            dataset.Imported.Result.ReadinessAssessment.AvailabilityMetadataComplete,
            importSpecification.ProviderAdjustmentMethodology,
            importSpecification.CalendarIdentifier,
            importSpecification.CalendarVersion);
        HistoricalForecastReplayReproducibilityMetadata reproducibility = new(
            specification.HistoricalImportFingerprint,
            storedRun.Specification.ResearchFingerprint,
            specification.NormalizationAlgorithmIdentifier,
            specification.Models);

        return new HistoricalForecastReplayContent(
            HistoricalForecastReplayContent.CurrentSchemaIdentifier,
            HistoricalForecastReplayContent.CurrentSchemaVersion,
            requestFingerprint,
            storedRun.Report.Dataset,
            request.ResearchMode,
            dataset.Snapshot.Instrument,
            sourceMetadata,
            request.PriceBasis,
            PriceAdjustmentPolicy: Enum.Parse<PriceAdjustmentPolicy>(specification.PriceAdjustmentPolicy, ignoreCase: false),
            origin,
            originCutoff,
            trainingWindow,
            displayContext,
            historicalPrices.ToImmutable(),
            targetDates,
            targets.ToImmutable(),
            storedRun.Report.ModelResults,
            storedRun.Report.MatchedCohorts,
            provenanceLimitations,
            diagnostics,
            reproducibility);
    }

    private static HistoricalForecastReplayTrainingWindow BuildTrainingWindow(
        HistoricalForecastReplayRequest request,
        HistoricalResearchDataset dataset,
        DateOnly origin,
        DateTimeOffset? originCutoff,
        HistoricalResearchForecastLedgerRow[] forecastRows,
        ITradingCalendar calendar,
        CancellationToken cancellationToken)
    {
        DateOnly? start = null;
        if (request.TrainingWindow.Mode == TrainingWindowMode.Expanding)
        {
            start = request.ResearchMode == HistoricalResearchMode.Retrospective
                ? dataset.Snapshot.Bars[0].SessionDate
                : dataset.Snapshot.Bars
                    .Where(bar => bar.SessionDate <= origin
                        && (bar.Provenance ?? dataset.Snapshot.Provenance).DataAvailableAtUtc <= originCutoff)
                    .Select(bar => (DateOnly?)bar.SessionDate)
                    .FirstOrDefault();
        }
        else
        {
            DateOnly rollingStart = origin;
            try
            {
                for (int session = 1; session < request.TrainingWindow.MaximumLookbackTradingSessions; session++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    rollingStart = calendar.PreviousTradingSession(rollingStart);
                }

                start = rollingStart;
            }
            catch (NotSupportedException)
            {
                start = null;
            }
        }

        ImmutableArray<HistoricalResearchDiagnostic> diagnostics = forecastRows
            .SelectMany(row => row.Diagnostics)
            .DistinctBy(item => (item.Code, item.Message))
            .ToImmutableArray();
        if (!start.HasValue)
        {
            return new HistoricalForecastReplayTrainingWindow(
                request.TrainingWindow.Mode,
                null,
                origin,
                0,
                0,
                request.TrainingWindow.MinimumObservationCount,
                request.TrainingWindow.MaximumLookbackTradingSessions,
                request.TrainingWindow.MissingSessionBehavior,
                false,
                diagnostics);
        }

        int expectedCount = calendar.CountTradingSessions(start.Value, origin);
        HashSet<DateOnly> expectedDates = [];
        DateOnly current = start.Value;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            expectedDates.Add(current);
            if (current == origin)
            {
                break;
            }

            current = calendar.NextTradingSession(current);
        }

        int observationCount = 0;
        foreach (MarketBar bar in dataset.Snapshot.Bars)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (expectedDates.Contains(bar.SessionDate)
                && (request.ResearchMode != HistoricalResearchMode.StrictPointInTime
                    || (bar.Provenance ?? dataset.Snapshot.Provenance).DataAvailableAtUtc <= originCutoff))
            {
                observationCount++;
            }
        }
        bool eligible = forecastRows.All(row => row.OriginEligible);
        return new HistoricalForecastReplayTrainingWindow(
            request.TrainingWindow.Mode,
            start,
            origin,
            expectedCount,
            observationCount,
            request.TrainingWindow.MinimumObservationCount,
            request.TrainingWindow.MaximumLookbackTradingSessions,
            request.TrainingWindow.MissingSessionBehavior,
            eligible,
            diagnostics);
    }

    private static HistoricalForecastReplayDisplayContext BuildDisplayContext(
        int displayContextLength,
        DateOnly origin,
        ITradingCalendar calendar,
        CancellationToken cancellationToken)
    {
        DateOnly displayStart = MoveBackward(calendar, origin, displayContextLength - 1, cancellationToken);
        DateOnly availableStart = MoveBackward(calendar, displayStart, MovingAverageWarmupSessions, cancellationToken);
        return new HistoricalForecastReplayDisplayContext(
            displayContextLength,
            displayStart,
            origin,
            availableStart,
            5);
    }

    private static HistoricalForecastReplayEvaluationStatus GetEvaluationStatus(
        HistoricalResearchForecastLedgerRow forecast,
        ForecastEvaluationRecord evaluation,
        ForecastEvaluationStatus calculationStatus)
    {
        if (evaluation.IsScoreable)
        {
            return HistoricalForecastReplayEvaluationStatus.Scored;
        }

        if (forecast.ForecastStatus != ForecastStatus.Success)
        {
            return HistoricalForecastReplayEvaluationStatus.ForecastFailed;
        }

        if (evaluation.Disposition == ForecastEvaluationDisposition.ExcludedFromEvaluationWindow)
        {
            return HistoricalForecastReplayEvaluationStatus.OutsideEvaluationWindow;
        }

        if (calculationStatus != ForecastEvaluationStatus.Completed)
        {
            return HistoricalForecastReplayEvaluationStatus.RejectedByEvaluationPolicy;
        }

        return evaluation.OutcomeStatus switch
        {
            ForecastOutcomeStatus.Missing => HistoricalForecastReplayEvaluationStatus.MissingOutcome,
            ForecastOutcomeStatus.NotYetAvailable => HistoricalForecastReplayEvaluationStatus.OutcomeNotYetAvailable,
            ForecastOutcomeStatus.AvailabilityUnknown => HistoricalForecastReplayEvaluationStatus.OutcomeAvailabilityUnknown,
            ForecastOutcomeStatus.InvalidAdjustedClose => HistoricalForecastReplayEvaluationStatus.InvalidAdjustedClose,
            ForecastOutcomeStatus.IncompatibleAdjustmentPolicy => HistoricalForecastReplayEvaluationStatus.IncompatibleAdjustmentPolicy,
            _ => HistoricalForecastReplayEvaluationStatus.Unscored
        };
    }

    private static DateOnly MoveBackward(
        ITradingCalendar calendar,
        DateOnly date,
        int sessionCount,
        CancellationToken cancellationToken)
    {
        DateOnly current = date;
        for (int index = 0; index < sessionCount && current > calendar.FirstSupportedTradingSession; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            current = calendar.PreviousTradingSession(current);
        }

        return current;
    }

    private static ImmutableArray<HistoricalResearchDiagnostic> BuildDiagnostics(
        HistoricalResearchReport report,
        IEnumerable<HistoricalResearchForecastLedgerRow> forecastRows,
        IEnumerable<HistoricalResearchEvaluationLedgerRow> evaluationRows,
        CancellationToken cancellationToken)
    {
        ImmutableArray<HistoricalResearchDiagnostic>.Builder diagnostics = ImmutableArray.CreateBuilder<HistoricalResearchDiagnostic>();
        HashSet<(string Code, string Message)> seen = [];
        foreach (MarketDataDiagnostic item in report.Dataset.QualityFindings)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AddDiagnostic(item.Code, item.Message);
        }

        foreach (HistoricalResearchDiagnostic item in forecastRows.SelectMany(row => row.Diagnostics)
            .Concat(evaluationRows.SelectMany(row => row.Diagnostics)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            AddDiagnostic(item.Code, item.Message);
        }

        return diagnostics.ToImmutable();

        void AddDiagnostic(string code, string message)
        {
            if (seen.Add((code, message)))
            {
                diagnostics.Add(new HistoricalResearchDiagnostic(code, message));
            }
        }
    }
}