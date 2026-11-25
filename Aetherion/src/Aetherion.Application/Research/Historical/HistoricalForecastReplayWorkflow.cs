using System.Collections.Immutable;
using System.Globalization;
using Aetherion.Application.Research;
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
    private const int MovingAverageWarmupObservations = 19;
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
        DisplayContextBuildResult displayContextBuild = BuildDisplayContext(
            request.DisplayContextObservationCount,
            origin,
            calendar,
            dataset.Snapshot.Bars,
            dataset.Snapshot.Provenance,
            request.ResearchMode,
            originCutoff,
            cancellationToken);
        HistoricalForecastReplayDisplayContext displayContext = displayContextBuild.Context;
        ImmutableArray<HistoricalForecastReplayPricePoint>.Builder historicalPrices = ImmutableArray.CreateBuilder<HistoricalForecastReplayPricePoint>();
        foreach (MarketBar bar in displayContextBuild.EligibleBars)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!displayContext.ScheduledHistoricalSessions.Contains(bar.SessionDate))
            {
                continue;
            }

            Aetherion.Domain.MarketData.MarketDataProvenance provenance = bar.Provenance ?? dataset.Snapshot.Provenance;
            historicalPrices.Add(new HistoricalForecastReplayPricePoint(
                bar.SessionDate,
                bar.AdjustedClose!.Value,
                bar.SessionDate >= displayContext.RequestedDisplayStartSession,
                new HistoricalForecastReplayObservationSourceMetadata(
                    CreateSourceObservationIdentity(provenance, bar.SessionDate),
                    provenance.SourceId,
                    provenance.DatasetId,
                    provenance.ProviderRevisionId,
                    provenance.RetrievedAtUtc,
                    provenance.DataAvailableAtUtc)));
        }
        ImmutableArray<HistoricalResearchDiagnostic> diagnostics = BuildDiagnostics(
            storedRun.Report,
            forecastRows,
            evaluationRows,
            cancellationToken);
        ImmutableArray<string> provenanceLimitations = storedRun.Report.MethodologicalLimitations.Add(
            "A single-origin replay contains at most one outcome per model and horizon; its metrics are descriptive and are not evidence of predictive superiority.");
        HistoricalResearchExperimentSpecificationData specification = storedRun.Specification.Data;
        string requestFingerprint = request.CreateRequestFingerprint(
            specification.HistoricalImportFingerprint,
            origin,
            specification.Models);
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
        WalkForwardOriginStatus[] originStatuses = forecastRows
            .Select(row => Enum.Parse<WalkForwardOriginStatus>(row.OriginStatus, ignoreCase: false))
            .Distinct()
            .ToArray();
        if (originStatuses.Length != 1)
        {
            throw new InvalidOperationException("Forecast ledger rows disagree on the replay origin status.");
        }

        WalkForwardOriginStatus originStatus = originStatuses[0];
        bool originAvailable = originStatus != WalkForwardOriginStatus.OriginUnavailable;
        bool trainingWindowEligible = originStatus == WalkForwardOriginStatus.Completed;
        DateOnly? expectedStart = null;
        int expectedCount = 0;
        int availableCount = 0;
        PointInTimeTrainingWindow? pointInTimeWindow = null;
        WalkForwardOriginStatus reconstructedStatus = originStatus;
        if (originAvailable)
        {
            if (request.ResearchMode == HistoricalResearchMode.StrictPointInTime)
            {
                PointInTimeTrainingWindowBuilder builder = new();
                if (originCutoff.HasValue
                    && builder.TryResolveStartSession(
                        dataset.Snapshot,
                        origin,
                        originCutoff.Value,
                        request.TrainingWindow,
                        calendar,
                        cancellationToken,
                        out DateOnly start,
                        out _))
                {
                    expectedStart = start;
                    Dictionary<DateOnly, MarketBar> barsBySession = dataset.Snapshot.Bars.ToDictionary(bar => bar.SessionDate);
                    pointInTimeWindow = builder.Build(
                        dataset.Snapshot,
                        origin,
                        originCutoff.Value,
                        start,
                        request.TrainingWindow,
                        calendar,
                        dataset.Imported.Result.Specification.CalendarIdentifier,
                        dataset.Imported.Result.Specification.CalendarVersion,
                        barsBySession,
                        cancellationToken);
                    reconstructedStatus = pointInTimeWindow.Status switch
                    {
                        PointInTimeTrainingWindowStatus.Ready => WalkForwardOriginStatus.Completed,
                        PointInTimeTrainingWindowStatus.RejectedForMissingSessions => WalkForwardOriginStatus.TrainingWindowRejected,
                        PointInTimeTrainingWindowStatus.InsufficientHistory => WalkForwardOriginStatus.InsufficientHistory,
                        _ => throw new ArgumentOutOfRangeException(nameof(pointInTimeWindow), "Unsupported point-in-time window status.")
                    };
                    expectedCount = calendar.CountTradingSessions(start, origin);
                    availableCount = pointInTimeWindow.Observations.Length;
                }
                else
                {
                    reconstructedStatus = WalkForwardOriginStatus.InsufficientHistory;
                }
            }
            else if (TryGetExpectedStartSession(request.TrainingWindow, dataset, origin, calendar, cancellationToken, out DateOnly start))
            {
                expectedStart = start;
                expectedCount = calendar.CountTradingSessions(start, origin);
                HashSet<DateOnly> expectedDates = GetScheduledSessions(start, origin, calendar, cancellationToken);
                foreach (MarketBar bar in dataset.Snapshot.Bars)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (expectedDates.Contains(bar.SessionDate))
                    {
                        availableCount++;
                    }
                }
                bool hasMissingSessions = availableCount < expectedCount;
                reconstructedStatus = hasMissingSessions && request.TrainingWindow.MissingSessionBehavior == MissingSessionBehavior.RejectWindow
                    ? WalkForwardOriginStatus.TrainingWindowRejected
                    : availableCount < request.TrainingWindow.MinimumObservationCount
                        ? WalkForwardOriginStatus.InsufficientHistory
                        : WalkForwardOriginStatus.Completed;
            }
            else
            {
                reconstructedStatus = WalkForwardOriginStatus.InsufficientHistory;
            }
        }

        if (reconstructedStatus != originStatus)
        {
            throw new InvalidOperationException(
                $"Reconstructed training-window status '{reconstructedStatus}' disagrees with the verified forecast ledger status '{originStatus}'.");
        }

        ImmutableArray<HistoricalResearchDiagnostic> diagnostics = forecastRows
            .SelectMany(row => row.Diagnostics)
            .DistinctBy(item => (item.Code, item.Message))
            .ToImmutableArray();

        ImmutableArray<HistoricalForecastReplayModelExecution>.Builder modelExecutions = ImmutableArray.CreateBuilder<HistoricalForecastReplayModelExecution>();
        foreach (IGrouping<string, HistoricalResearchForecastLedgerRow> modelRows in forecastRows.GroupBy(row => row.ModelIdentifier, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            HistoricalResearchForecastLedgerRow[] rows = modelRows.ToArray();
            bool[] attempts = rows.Select(row => row.ForecastAttempted).Distinct().ToArray();
            if (attempts.Length != 1)
            {
                throw new InvalidOperationException($"Forecast ledger rows disagree on whether model '{modelRows.Key}' was invoked.");
            }

            bool attempted = attempts[0];
            if (attempted != trainingWindowEligible)
            {
                throw new InvalidOperationException($"Model '{modelRows.Key}' invocation does not agree with the recorded training-window eligibility.");
            }

            WalkForwardModelExecutionStatus executionStatus = !attempted
                ? WalkForwardModelExecutionStatus.NotInvoked
                : rows.All(row => row.ForecastStatus == ForecastStatus.ModelFailure)
                    ? WalkForwardModelExecutionStatus.ModelFailure
                    : WalkForwardModelExecutionStatus.Completed;
            DateOnly? actualStart = null;
            DateOnly? actualEnd = null;
            int? actualCount = null;
            if (attempted)
            {
                if (request.ResearchMode == HistoricalResearchMode.Retrospective)
                {
                    (actualStart, actualEnd, actualCount) = ReadRetrospectiveTrainingMetadata(rows, modelRows.Key);
                }
                else
                {
                    if (pointInTimeWindow is null || pointInTimeWindow.Status != PointInTimeTrainingWindowStatus.Ready)
                    {
                        throw new InvalidOperationException("A strict forecast was attempted without an eligible point-in-time training window.");
                    }

                    actualCount = pointInTimeWindow.Observations.Length;
                    actualStart = pointInTimeWindow.Observations[0].Bar.SessionDate;
                    actualEnd = pointInTimeWindow.Observations[^1].Bar.SessionDate;
                }
            }

            modelExecutions.Add(new HistoricalForecastReplayModelExecution(
                modelRows.Key,
                executionStatus,
                attempted,
                actualStart,
                actualEnd,
                actualCount,
                rows.SelectMany(row => row.Diagnostics)
                    .DistinctBy(item => (item.Code, item.Message))
                    .ToImmutableArray()));
        }

        HistoricalForecastReplayModelExecution[] invokedModels = modelExecutions.Where(model => model.ForecastAttempted).ToArray();
        DateOnly? actualTrainingStart = invokedModels.Select(model => model.TrainingStartSession).Distinct().SingleOrDefault();
        DateOnly? actualTrainingEnd = invokedModels.Select(model => model.TrainingEndSession).Distinct().SingleOrDefault();
        int? actualTrainingCount = invokedModels.Select(model => model.TrainingObservationCount).Distinct().SingleOrDefault();
        if (invokedModels.Length > 0
            && (actualTrainingStart is null || actualTrainingEnd is null || actualTrainingCount is null))
        {
            throw new InvalidOperationException("Invoked models do not expose a complete consistent training interval and observation count.");
        }

        return new HistoricalForecastReplayTrainingWindow(
            request.TrainingWindow,
            expectedStart,
            origin,
            expectedCount,
            availableCount,
            actualTrainingStart,
            actualTrainingEnd,
            actualTrainingCount,
            originAvailable,
            originStatus,
            trainingWindowEligible,
            modelExecutions.ToImmutable(),
            diagnostics);
    }

    private static bool TryGetExpectedStartSession(
        TrainingWindowSpecification specification,
        HistoricalResearchDataset dataset,
        DateOnly origin,
        ITradingCalendar calendar,
        CancellationToken cancellationToken,
        out DateOnly startSession)
    {
        if (specification.Mode == TrainingWindowMode.Expanding)
        {
            startSession = dataset.Snapshot.Bars[0].SessionDate;
            return startSession <= origin;
        }

        startSession = origin;
        try
        {
            for (int index = 1; index < specification.MaximumLookbackTradingSessions; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (startSession == calendar.FirstSupportedTradingSession)
                {
                    return false;
                }

                startSession = calendar.PreviousTradingSession(startSession);
            }
        }
        catch (NotSupportedException)
        {
            return false;
        }

        return true;
    }

    private static HashSet<DateOnly> GetScheduledSessions(
        DateOnly start,
        DateOnly end,
        ITradingCalendar calendar,
        CancellationToken cancellationToken)
    {
        HashSet<DateOnly> sessions = [];
        DateOnly current = start;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sessions.Add(current);
            if (current == end)
            {
                return sessions;
            }

            current = calendar.NextTradingSession(current);
            if (current > end)
            {
                throw new InvalidOperationException("The configured calendar did not enumerate the requested training window.");
            }
        }
    }

    private static (DateOnly? Start, DateOnly? End, int? Count) ReadRetrospectiveTrainingMetadata(
        HistoricalResearchForecastLedgerRow[] rows,
        string modelIdentifier)
    {
        (DateOnly? Start, DateOnly? End, int? Count)[] metadata = rows
            .Select(row => (row.TrainingWindowStartSession, row.TrainingWindowEndSession, row.TrainingObservationCount))
            .Distinct()
            .ToArray();
        if (metadata.Length != 1 || metadata[0].Start is null || metadata[0].End is null || metadata[0].Count is null)
        {
            throw new InvalidOperationException($"Retrospective ledger lacks consistent actual training metadata for invoked model '{modelIdentifier}'.");
        }

        return metadata[0];
    }

    private static DisplayContextBuildResult BuildDisplayContext(
        int displayContextLength,
        DateOnly origin,
        ITradingCalendar calendar,
        ImmutableArray<MarketBar> bars,
        Aetherion.Domain.MarketData.MarketDataProvenance snapshotProvenance,
        HistoricalResearchMode researchMode,
        DateTimeOffset? originCutoff,
        CancellationToken cancellationToken)
    {
        Dictionary<DateOnly, MarketBar> barsByDate = [];
        List<MarketBar> eligibleBars = [];
        foreach (MarketBar bar in bars)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!barsByDate.TryAdd(bar.SessionDate, bar))
            {
                throw new InvalidOperationException("Historical display input contains duplicate source sessions.");
            }

            if (bar.SessionDate <= origin
                && bar.AdjustedClose is > 0
                && IsEligibleAtOrigin(bar, snapshotProvenance, researchMode, originCutoff))
            {
                eligibleBars.Add(bar);
            }
        }

        eligibleBars.Sort(static (left, right) => left.SessionDate.CompareTo(right.SessionDate));
        int displayStartIndex = Math.Max(0, eligibleBars.Count - displayContextLength);
        DateOnly displayStart = eligibleBars.Count > 0
            ? eligibleBars[displayStartIndex].SessionDate
            : MoveBackward(calendar, origin, displayContextLength - 1, cancellationToken);
        List<MarketBar> warmupBars = [];
        for (int index = displayStartIndex - 1; index >= 0 && warmupBars.Count < MovingAverageWarmupObservations; index--)
        {
            cancellationToken.ThrowIfCancellationRequested();
            warmupBars.Add(eligibleBars[index]);
        }

        DateOnly warmupStart = warmupBars.Count > 0 ? warmupBars[^1].SessionDate : displayStart;
        int expectedCount = calendar.CountTradingSessions(warmupStart, origin);
        HashSet<DateOnly> expectedSessions = GetScheduledSessions(warmupStart, origin, calendar, cancellationToken);
        ImmutableArray<DateOnly> scheduledSessions = expectedSessions.Order().ToImmutableArray();
        if (scheduledSessions.Length != expectedCount)
        {
            throw new InvalidOperationException("The configured calendar returned an inconsistent historical display session count.");
        }

        HashSet<DateOnly> availableSessions = [];
        foreach (MarketBar bar in eligibleBars)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (expectedSessions.Contains(bar.SessionDate))
            {
                availableSessions.Add(bar.SessionDate);
            }
        }
        DateOnly? firstAvailable = availableSessions.Count > 0 ? availableSessions.Min() : null;
        ImmutableArray<HistoricalForecastReplayMissingSession>.Builder missingSessions = ImmutableArray.CreateBuilder<HistoricalForecastReplayMissingSession>();
        foreach (DateOnly session in scheduledSessions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (availableSessions.Contains(session))
            {
                continue;
            }

            HistoricalForecastReplayMissingSessionReason reason;
            if (!barsByDate.TryGetValue(session, out MarketBar? bar))
            {
                reason = HistoricalForecastReplayMissingSessionReason.NoSourceObservation;
            }
            else if (!IsEligibleAtOrigin(bar, snapshotProvenance, researchMode, originCutoff))
            {
                reason = HistoricalForecastReplayMissingSessionReason.NotEligibleAtResearchCutoff;
            }
            else
            {
                reason = HistoricalForecastReplayMissingSessionReason.NoNormalizedAdjustedClose;
            }

            missingSessions.Add(new HistoricalForecastReplayMissingSession(session, reason));
        }

        HistoricalForecastReplayDisplayContext context = new(
            eligibleBars.Count - displayStartIndex,
            displayStart,
            origin,
            scheduledSessions,
            warmupStart,
            firstAvailable,
            expectedCount,
            availableSessions.Count,
            expectedCount - availableSessions.Count,
            5,
            HistoricalForecastReplayDisplayMissingSessionBehavior.PreserveGapsWithoutImputation,
            missingSessions.ToImmutable());
        ImmutableArray<MarketBar>.Builder selectedBars = ImmutableArray.CreateBuilder<MarketBar>(availableSessions.Count);
        foreach (MarketBar bar in eligibleBars)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (expectedSessions.Contains(bar.SessionDate))
            {
                selectedBars.Add(bar);
            }
        }

        return new DisplayContextBuildResult(context, selectedBars.ToImmutable());
    }

    private static bool IsEligibleAtOrigin(
        MarketBar bar,
        Aetherion.Domain.MarketData.MarketDataProvenance snapshotProvenance,
        HistoricalResearchMode researchMode,
        DateTimeOffset? originCutoff)
    {
        if (researchMode != HistoricalResearchMode.StrictPointInTime)
        {
            return true;
        }

        DateTimeOffset? availableAtUtc = (bar.Provenance ?? snapshotProvenance).DataAvailableAtUtc;
        return originCutoff.HasValue && availableAtUtc.HasValue && availableAtUtc.Value <= originCutoff.Value;
    }

    private static string CreateSourceObservationIdentity(
        Aetherion.Domain.MarketData.MarketDataProvenance provenance,
        DateOnly sessionDate)
    {
        byte[] identity = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
        {
            provenance.SourceId,
            provenance.DatasetId,
            sessionDate = sessionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            provenance.ProviderRevisionId
        });
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(identity)).ToLowerInvariant();
    }

    private sealed record DisplayContextBuildResult(
        HistoricalForecastReplayDisplayContext Context,
        ImmutableArray<MarketBar> EligibleBars);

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