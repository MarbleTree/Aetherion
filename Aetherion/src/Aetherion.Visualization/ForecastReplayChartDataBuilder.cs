using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using Aetherion.Application.Research.Historical;
using Aetherion.Research.Contracts;

namespace Aetherion.Visualization;

public sealed class ForecastReplayChartDataBuilder
{
    private const int RequiredEvaluationSessions = 5;

    public ForecastReplayChartData Build(
        HistoricalForecastReplayResult replay,
        ForecastReplayChartOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(replay);
        cancellationToken.ThrowIfCancellationRequested();
        options ??= new ForecastReplayChartOptions();
        HistoricalForecastReplayContent content = replay.Content
            ?? throw new ForecastReplayChartDataException("chart.replay_content_missing", "The replay result does not contain content.");
        ValidateReplayIdentity(content);

        HistoricalForecastReplayDisplayContext display = content.DisplayContext
            ?? throw new ForecastReplayChartDataException("chart.display_context_missing", "The replay result does not contain display context.");
        ImmutableArray<DateOnly> scheduledSessions = display.ScheduledHistoricalSessions;
        if (scheduledSessions.IsDefaultOrEmpty || scheduledSessions[^1] != content.ForecastOrigin)
        {
            throw new ForecastReplayChartDataException("chart.historical_schedule_invalid", "Scheduled historical sessions must be present and end at the forecast origin.");
        }

        for (int index = 1; index < scheduledSessions.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (scheduledSessions[index - 1] >= scheduledSessions[index])
            {
                throw new ForecastReplayChartDataException("chart.historical_schedule_order_invalid", "Scheduled historical sessions must be strictly increasing and unique.");
            }
        }

        int requestedDisplayStartIndex = scheduledSessions.IndexOf(display.RequestedDisplayStartSession);
        if (requestedDisplayStartIndex < 0
            || scheduledSessions[0] != display.RequestedWarmupStartSession
            || display.ExpectedHistoricalSessionCount != scheduledSessions.Length
            || display.EvaluationSessionCount != RequiredEvaluationSessions
            || display.MissingHistoricalSessions.IsDefault
            || display.MissingSessionBehavior != HistoricalForecastReplayDisplayMissingSessionBehavior.PreserveGapsWithoutImputation)
        {
            throw new ForecastReplayChartDataException("chart.display_context_inconsistent", "Display boundaries, expected schedule count, evaluation count, and missing-session policy are inconsistent.");
        }

        ValidateTargets(content);
        ForecastReplayObservationSequence observationSequence = ForecastReplayObservationSequence.FromReplay(content, cancellationToken);
        ValidateObservationContext(content, display, observationSequence, cancellationToken);
        int defaultVisibleObservationCount = options.View == ForecastReplayChartView.HistoricalOverview ? 90 : 10;
        int requestedVisibleObservationCount = options.HistoricalDisplayObservationCount ?? defaultVisibleObservationCount;
        if (options.HistoricalDisplayObservationCount.HasValue && requestedVisibleObservationCount > observationSequence.Observations.Length)
        {
            throw new ForecastReplayChartDataException("chart.display_range_exceeds_replay", "The requested visible observation range exceeds the history supplied by the replay.");
        }

        int visibleHistoricalObservationCount = Math.Min(requestedVisibleObservationCount, observationSequence.Observations.Length);
        int visibleStartOrdinal = observationSequence.Observations.Length - visibleHistoricalObservationCount;
        ImmutableArray<ForecastReplayChartModelMetadata> modelMetadata = CreateModelMetadata(content);
        ImmutableArray<HistoricalForecastReplayTarget> targets = content.Targets;
        int historyObservationCount = observationSequence.Observations.Length;
        int totalSessionCount = checked(historyObservationCount + targets.Length);
        DateOnly[] allSessionDates = observationSequence.OriginalSessionDates
            .Concat(targets.Select(target => target.TargetDate))
            .ToArray();
        ForecastReplayChartSession[] sessionArray = new ForecastReplayChartSession[totalSessionCount];
        for (int index = 0; index < totalSessionCount; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sessionArray[index] = new ForecastReplayChartSession(
                index,
                allSessionDates[index],
                IsForecastOrigin: index == historyObservationCount - 1,
                IsEvaluationTarget: index >= historyObservationCount,
                IsWithinVisibleRange: index >= visibleStartOrdinal);
        }

        ImmutableArray<ForecastReplayChartDiagnostic>.Builder diagnostics = ImmutableArray.CreateBuilder<ForecastReplayChartDiagnostic>();
        ImmutableArray<ForecastReplayChartPoint> historicalActualPoints = observationSequence.Observations
            .Select(observation => new ForecastReplayChartPoint(
                observation.ObservationIndex,
                observation.SessionDate,
                observation.Value,
                IsDisplayOnly: false,
                "EligibleHistoricalObservation"))
            .ToImmutableArray();
        ForecastReplayChartPoint[] targetActualPoints = new ForecastReplayChartPoint[RequiredEvaluationSessions];
        for (int index = 0; index < RequiredEvaluationSessions; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HistoricalForecastReplayTarget target = targets[index];
            targetActualPoints[index] = new ForecastReplayChartPoint(
                historyObservationCount + index,
                target.TargetDate,
                target.ActualAdjustedClose,
                IsDisplayOnly: true,
                target.ActualStatus.ToString());
        }

        ForecastReplayChartSeriesStyle actualStyle = options.SeriesStyles[ForecastReplayChartSeriesKind.ActualAdjustedClose];
        List<ForecastReplayChartSeries> series =
        [
            new(
                ForecastReplayChartSeriesKind.ActualAdjustedClose,
                "Actual normalized adjusted close (held-out outcomes display-only)",
                options.ShowActualAdjustedClose,
                actualStyle,
                null,
                null,
                historicalActualPoints)
        ];
        ForecastReplayChartSeriesStyle heldOutStyle = options.SeriesStyles[ForecastReplayChartSeriesKind.ActualHeldOutAdjustedClose];
        series.Add(new ForecastReplayChartSeries(
            ForecastReplayChartSeriesKind.ActualHeldOutAdjustedClose,
            "Actual held-out adjusted close (display-only)",
            options.ShowActualHeldOutAdjustedClose,
            heldOutStyle,
            null,
            null,
            targetActualPoints.ToImmutableArray()));

        AddMovingAverageSeries(10, ForecastReplayChartSeriesKind.Sma10, options.ShowSma10);
        AddMovingAverageSeries(20, ForecastReplayChartSeriesKind.Sma20, options.ShowSma20);
        AddForecastSeries(ForecastReplayChartSeriesKind.NaiveForecast, "baseline.naive");
        AddForecastSeries(ForecastReplayChartSeriesKind.HistoricalDriftForecast, "baseline.drift");
        AddForecastSeries(ForecastReplayChartSeriesKind.TensorSpaceHarmonicForecast, "tensorspace.harmonic");

        int totalForecastCount = content.Targets.Sum(target => target.Forecasts.Length);
        int successfulForecastCount = content.Targets.Sum(target => target.Forecasts.Count(
            forecast => forecast.ForecastStatus == ForecastStatus.Success));
        if (totalForecastCount > 0 && successfulForecastCount == 0)
        {
            diagnostics.Add(new ForecastReplayChartDiagnostic(
                "chart.forecasts_unavailable",
                $"No forecast values are available (0/{totalForecastCount} predictions succeeded)."));
            HistoricalResearchDiagnostic? primaryTrainingDiagnostic = content.TrainingWindow.Diagnostics.IsDefaultOrEmpty
                ? null
                : content.TrainingWindow.Diagnostics.FirstOrDefault(
                    diagnostic => diagnostic.Code == "historical.research.training_window.incomplete")
                    ?? content.TrainingWindow.Diagnostics[0];
            if (primaryTrainingDiagnostic is not null)
            {
                diagnostics.Add(new ForecastReplayChartDiagnostic(
                    "chart.primary_training_rejection",
                    $"{primaryTrainingDiagnostic.Code}: {primaryTrainingDiagnostic.Message}"));
            }
        }

        if (!series.Any(item => item.IsVisible && item.Points.Any(point => point.Value.HasValue)))
        {
            throw new ForecastReplayChartDataException(
                "chart.visible_series_without_values",
                "At least one visible chart series must contain a numerical observation or forecast.");
        }

        int forecastOriginOrdinal = historyObservationCount - 1;
        ImmutableArray<ForecastReplayChartSession> chartSessions = sessionArray.ToImmutableArray();
        ImmutableArray<ForecastReplayChartSeries> chartSeries = series.ToImmutableArray();
        ImmutableArray<HistoricalForecastReplayMissingSession> missingExpectedSessions = display.MissingHistoricalSessions.IsDefault
            ? []
            : display.MissingHistoricalSessions;
        string chartDataFingerprint = CreateChartDataFingerprint(
            chartSessions,
            chartSeries,
            observationSequence,
            missingExpectedSessions);
        return new ForecastReplayChartData(
            content.ReplayRequestFingerprint,
            content.Reproducibility.HistoricalImportFingerprint,
            content.Reproducibility.HistoricalResearchFingerprint,
            content.Instrument.InstrumentId,
            content.Instrument.Symbol,
            content.Instrument.Exchange,
            content.Instrument.Currency,
            content.PriceBasis.ToString(),
            content.PriceAdjustmentPolicy.ToString(),
            content.ResearchMode,
            content.SourceMetadata,
            content.TrainingWindow,
            content.ProvenanceLimitations,
            modelMetadata,
            observationSequence,
            chartSessions,
            missingExpectedSessions,
            chartSeries,
            diagnostics.ToImmutable(),
            chartDataFingerprint,
            visibleHistoricalObservationCount,
            visibleStartOrdinal,
            forecastOriginOrdinal,
            content.ForecastOrigin,
            totalSessionCount - 1,
            options.Title ?? $"{(options.View == ForecastReplayChartView.HistoricalOverview ? "Historical overview" : "Forecast detail")} — {content.Instrument.Symbol}",
            display.RequestedDisplayStartSession,
            display.RequestedWarmupStartSession,
            display.FirstAvailableEligibleHistoricalSession,
            content.ResearchMode == HistoricalResearchMode.Retrospective
                ? "WARNING: Retrospective; historical availability is not point-in-time verified."
                : "Strict cutoff enforcement was applied; provider timestamps are not independently authenticated.",
            options);

        void AddMovingAverageSeries(int period, ForecastReplayChartSeriesKind kind, bool visible)
        {
            ImmutableArray<decimal> combinedValues = observationSequence.Values
                .AddRange(targets.Where(target => target.ActualAdjustedClose.HasValue).Select(target => target.ActualAdjustedClose!.Value));
            TrailingMovingAverageCalculation calculation = TrailingMovingAverageCalculator.Calculate(combinedValues, period, cancellationToken);
            diagnostics.AddRange(calculation.Diagnostics.Select(item => new ForecastReplayChartDiagnostic(item.Code, item.Message)));
            HashSet<int> overflowIndices = calculation.Diagnostics.Select(item => item.ObservationIndex).ToHashSet();
            List<ForecastReplayChartPoint> points = [];
            for (int index = 0; index < historyObservationCount; index++)
            {
                points.Add(new ForecastReplayChartPoint(
                    index,
                    observationSequence.OriginalSessionDates[index],
                    calculation.Values[index],
                    IsDisplayOnly: false,
                    GetMovingAverageStatus(index, calculation, overflowIndices, period)));
            }

            int combinedIndex = historyObservationCount;
            for (int targetIndex = 0; targetIndex < targets.Length; targetIndex++)
            {
                HistoricalForecastReplayTarget target = targets[targetIndex];
                if (!target.ActualAdjustedClose.HasValue)
                {
                    points.Add(new ForecastReplayChartPoint(
                        historyObservationCount + targetIndex,
                        target.TargetDate,
                        null,
                        IsDisplayOnly: true,
                        target.ActualStatus.ToString()));
                    continue;
                }

                points.Add(new ForecastReplayChartPoint(
                    historyObservationCount + targetIndex,
                    target.TargetDate,
                    calculation.Values[combinedIndex],
                    IsDisplayOnly: true,
                    GetMovingAverageStatus(combinedIndex, calculation, overflowIndices, period)));
                combinedIndex++;
            }

            ForecastReplayChartSeriesStyle style = options.SeriesStyles[kind];
            ForecastReplayChartSeriesStyle postOriginStyle = style with
            {
                ColorHex = LightenColor(style.ColorHex),
                LinePattern = options.PostOriginMovingAverageLinePattern
            };
            series.Add(new ForecastReplayChartSeries(
                kind,
                $"MA-{period} (observation-index)",
                visible,
                style,
                postOriginStyle,
                null,
                points.ToImmutableArray()));
        }

        void AddForecastSeries(ForecastReplayChartSeriesKind kind, string modelIdentifier)
        {
            ForecastReplayChartModelMetadata model = modelMetadata.Single(item => item.ModelIdentifier == modelIdentifier);
            ForecastReplayChartPoint[] points = new ForecastReplayChartPoint[RequiredEvaluationSessions];
            for (int index = 0; index < RequiredEvaluationSessions; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                HistoricalForecastReplayTarget target = targets[index];
                HistoricalForecastReplayForecast forecast = target.Forecasts.Single(item => item.ModelIdentifier == modelIdentifier);
                points[index] = new ForecastReplayChartPoint(
                    historyObservationCount + index,
                    target.TargetDate,
                    forecast.ForecastStatus == ForecastStatus.Success ? forecast.PredictedAdjustedClose : null,
                    IsDisplayOnly: false,
                    $"{forecast.ForecastStatus}/{forecast.EvaluationStatus}");
            }

            ForecastReplayChartSeriesStyle style = options.SeriesStyles[kind];
            series.Add(new ForecastReplayChartSeries(
                kind,
                $"{modelIdentifier} v{model.ModelVersion}",
                options.VisibleModels.Contains(modelIdentifier),
                style,
                null,
                model,
                points.ToImmutableArray()));
        }

        string GetMovingAverageStatus(
            int index,
            TrailingMovingAverageCalculation calculation,
            HashSet<int> overflowIndices,
            int period) => calculation.Values[index].HasValue
                ? index >= historyObservationCount ? "DisplayOnlyHeldOutActuals" : "TrailingEligibleObservationAverage"
                : overflowIndices.Contains(index)
                    ? "DecimalOverflow"
                    : index + 1 < period
                        ? "InsufficientObservations"
                        : "Unavailable";
    }

    private static void ValidateReplayIdentity(HistoricalForecastReplayContent content)
    {
        if (content.SchemaIdentifier != HistoricalForecastReplayContent.CurrentSchemaIdentifier
            || content.SchemaVersion != HistoricalForecastReplayContent.CurrentSchemaVersion)
        {
            throw new ForecastReplayChartDataException("chart.replay_schema_unsupported", "The replay schema version is not supported by this chart renderer.");
        }

        if (content.Reproducibility is null
            || string.IsNullOrWhiteSpace(content.ReplayRequestFingerprint)
            || string.IsNullOrWhiteSpace(content.Reproducibility.HistoricalImportFingerprint)
            || string.IsNullOrWhiteSpace(content.Reproducibility.HistoricalResearchFingerprint))
        {
            throw new ForecastReplayChartDataException("chart.replay_identity_missing", "Replay and historical artifact fingerprints are required for rendering.");
        }

        HistoricalForecastReplayTrainingWindow trainingWindow = content.TrainingWindow
            ?? throw new ForecastReplayChartDataException("chart.training_metadata_missing", "Authoritative replay training-window metadata is required.");
        HistoricalForecastReplayModelExecution[] executions = trainingWindow.ModelExecutions.ToArray();
        if (executions.Length != ForecastReplayChartOptions.AllSupportedModels.Count
            || executions.Select(execution => execution.ModelIdentifier).ToHashSet(StringComparer.Ordinal)
                .SetEquals(ForecastReplayChartOptions.AllSupportedModels) is false)
        {
            throw new ForecastReplayChartDataException("chart.model_execution_metadata_invalid", "Training metadata must include exactly one execution record for each supported model.");
        }

        bool anyModelInvoked = executions.Any(execution => execution.ForecastAttempted);
        if (anyModelInvoked != trainingWindow.ActualTrainingObservationCount.HasValue
            || (anyModelInvoked && (trainingWindow.ActualTrainingStartSession is null || trainingWindow.ActualTrainingEndSession is null))
            || (!anyModelInvoked && (trainingWindow.ActualTrainingStartSession.HasValue || trainingWindow.ActualTrainingEndSession.HasValue)))
        {
            throw new ForecastReplayChartDataException("chart.actual_training_metadata_inconsistent", "Only invoked model requests may contribute actual training interval and observation metadata.");
        }
    }

    private static void ValidateTargets(HistoricalForecastReplayContent content)
    {
        if (content.ScheduledTargetDates.IsDefaultOrEmpty
            || content.ScheduledTargetDates.Length != RequiredEvaluationSessions
            || content.Targets.IsDefaultOrEmpty
            || content.Targets.Length != RequiredEvaluationSessions
            || content.Reproducibility.Models.IsDefaultOrEmpty)
        {
            throw new ForecastReplayChartDataException("chart.target_count_invalid", "A replay chart requires exactly five scheduled targets and model identities.");
        }

        string[] supportedModels = ForecastReplayChartOptions.AllSupportedModels.Order(StringComparer.Ordinal).ToArray();
        string[] replayModels = content.Reproducibility.Models.Select(model => model.ModelIdentifier).Order(StringComparer.Ordinal).ToArray();
        if (!supportedModels.SequenceEqual(replayModels, StringComparer.Ordinal))
        {
            throw new ForecastReplayChartDataException("chart.model_set_unsupported", "The replay must contain the installed naive, drift, and TensorSpace harmonic models.");
        }

        for (int index = 0; index < RequiredEvaluationSessions; index++)
        {
            HistoricalForecastReplayTarget target = content.Targets[index];
            if (target.TargetDate != content.ScheduledTargetDates[index]
                || target.TargetDate <= content.ForecastOrigin
                || (index > 0 && target.TargetDate <= content.Targets[index - 1].TargetDate)
                || target.ActualAdjustedClose is <= 0
                || !target.ActualIsDisplayOnly
                || target.Forecasts.Length != supportedModels.Length
                || !target.Forecasts.Select(forecast => forecast.ModelIdentifier).Order(StringComparer.Ordinal).SequenceEqual(supportedModels, StringComparer.Ordinal))
            {
                throw new ForecastReplayChartDataException("chart.target_contract_invalid", "Replay target dates, display-only outcomes, and model forecasts must align with the fixed five-session contract.");
            }

            for (int modelIndex = 0; modelIndex < target.Forecasts.Length; modelIndex++)
            {
                HistoricalForecastReplayForecast forecast = target.Forecasts[modelIndex];
                if (forecast.OriginDate != content.ForecastOrigin
                    || forecast.HorizonTradingSessions != index + 1
                    || forecast.TargetDate != target.TargetDate
                    || !Enum.IsDefined(forecast.ForecastStatus)
                    || (forecast.ForecastStatus == ForecastStatus.Success) != forecast.PredictedAdjustedClose.HasValue)
                {
                    throw new ForecastReplayChartDataException("chart.forecast_contract_invalid", "Forecast origin, horizon, status, and value must be internally consistent.");
                }
            }
        }
    }

    private static void ValidateObservationContext(
        HistoricalForecastReplayContent content,
        HistoricalForecastReplayDisplayContext display,
        ForecastReplayObservationSequence sequence,
        CancellationToken cancellationToken)
    {
        Dictionary<DateOnly, HistoricalForecastReplayPricePoint> points = [];
        HashSet<DateOnly> scheduledSessions = display.ScheduledHistoricalSessions.ToHashSet();
        foreach (HistoricalForecastReplayPricePoint point in content.HistoricalPriceSeries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!scheduledSessions.Contains(point.SessionDate)
                || point.SessionDate > content.ForecastOrigin
                || point.NormalizedAdjustedClose <= 0
                || point.IsWithinDisplayContext != (point.SessionDate >= display.RequestedDisplayStartSession)
                || point.SourceMetadata is null
                || !points.TryAdd(point.SessionDate, point))
            {
                throw new ForecastReplayChartDataException("chart.historical_price_invalid", "Historical adjusted-close observations must be positive, unique, and aligned to the replay schedule.");
            }
        }

        HashSet<DateOnly> expectedMissing = scheduledSessions.Except(points.Keys).ToHashSet();
        HashSet<DateOnly> reportedMissing = display.MissingHistoricalSessions
            .Select(item => item.SessionDate)
            .ToHashSet();
        int displayObservationCount = points.Keys.Count(date => date >= display.RequestedDisplayStartSession);
        if (display.AvailableEligibleHistoricalObservationCount != points.Count
            || display.MissingScheduledSessionCount != display.ExpectedHistoricalSessionCount - points.Count
            || display.HistoricalDisplayObservationCount != displayObservationCount
            || sequence.Observations.Length != points.Count
            || !expectedMissing.SetEquals(reportedMissing)
            || display.MissingHistoricalSessions.Length != reportedMissing.Count)
        {
            throw new ForecastReplayChartDataException("chart.observation_counts_inconsistent", "Replay observation counts and missing-session metadata do not match the supplied eligible observations.");
        }
    }

    private static ImmutableArray<ForecastReplayChartModelMetadata> CreateModelMetadata(HistoricalForecastReplayContent content)
    {
        ImmutableArray<ForecastReplayChartModelMetadata>.Builder models = ImmutableArray.CreateBuilder<ForecastReplayChartModelMetadata>(content.Reproducibility.Models.Length);
        foreach (HistoricalResearchModelSpecification model in content.Reproducibility.Models.OrderBy(model => model.ModelIdentifier, StringComparer.Ordinal))
        {
            models.Add(new ForecastReplayChartModelMetadata(model.ModelIdentifier, model.ModelVersion, model.CanonicalConfiguration));
        }

        return models.ToImmutable();
    }

    private static string LightenColor(string colorHex)
    {
        int red = Convert.ToInt32(colorHex.Substring(1, 2), 16);
        int green = Convert.ToInt32(colorHex.Substring(3, 2), 16);
        int blue = Convert.ToInt32(colorHex.Substring(5, 2), 16);
        return $"#{BlendWithWhite(red):X2}{BlendWithWhite(green):X2}{BlendWithWhite(blue):X2}";

        static int BlendWithWhite(int component) => component + ((255 - component) / 2);
    }

    private static string CreateChartDataFingerprint(
        ImmutableArray<ForecastReplayChartSession> sessions,
        ImmutableArray<ForecastReplayChartSeries> series,
        ForecastReplayObservationSequence observationSequence,
        ImmutableArray<HistoricalForecastReplayMissingSession> missingExpectedSessions)
    {
        object identity = new
        {
            sessions = sessions.Select(session => new
            {
                session.SessionOrdinal,
                sessionDate = session.SessionDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                session.IsForecastOrigin,
                session.IsEvaluationTarget,
                session.IsWithinVisibleRange
            }),
            observations = observationSequence.Observations,
            missingExpectedSessions = missingExpectedSessions.Select(item => new
            {
                sessionDate = item.SessionDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                reason = item.Reason.ToString()
            }),
            series = series.Select(item => new
            {
                kind = item.Kind.ToString(),
                item.Label,
                item.IsVisible,
                item.Style,
                item.PostOriginStyle,
                item.Model,
                points = item.Points.Select(point => new
                {
                    point.SessionOrdinal,
                    sessionDate = point.SessionDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                    point.Value,
                    point.IsDisplayOnly,
                    point.Status
                })
            })
        };
        byte[] canonicalBytes = JsonSerializer.SerializeToUtf8Bytes(identity);
        return Convert.ToHexString(SHA256.HashData(canonicalBytes)).ToLowerInvariant();
    }
}