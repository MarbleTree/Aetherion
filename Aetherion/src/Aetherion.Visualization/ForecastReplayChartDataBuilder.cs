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
        ImmutableArray<DateOnly> historicalSessions = display.ScheduledHistoricalSessions;
        if (historicalSessions.IsDefaultOrEmpty || historicalSessions[^1] != content.ForecastOrigin)
        {
            throw new ForecastReplayChartDataException("chart.historical_schedule_invalid", "Scheduled historical sessions must be present and end at the forecast origin.");
        }

        for (int index = 1; index < historicalSessions.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (historicalSessions[index - 1] >= historicalSessions[index])
            {
                throw new ForecastReplayChartDataException("chart.historical_schedule_order_invalid", "Scheduled historical sessions must be strictly increasing and unique.");
            }
        }

        int requestedDisplayStartIndex = historicalSessions.IndexOf(display.RequestedDisplayStartSession);
        if (requestedDisplayStartIndex < 0
            || historicalSessions[0] != display.RequestedWarmupStartSession
            || display.ExpectedHistoricalSessionCount != historicalSessions.Length
            || display.EvaluationSessionCount != RequiredEvaluationSessions
            || display.MissingSessionBehavior != HistoricalForecastReplayDisplayMissingSessionBehavior.PreserveGapsWithoutImputation)
        {
            throw new ForecastReplayChartDataException("chart.display_context_inconsistent", "Display boundaries, expected schedule count, evaluation count, and missing-session policy are inconsistent.");
        }

        int availableDisplaySessions = historicalSessions.Length - requestedDisplayStartIndex;
        int visibleHistoricalSessionCount = options.HistoricalDisplaySessionCount ?? Math.Min(
            display.HistoricalDisplaySessionCount,
            availableDisplaySessions);
        if (visibleHistoricalSessionCount > availableDisplaySessions)
        {
            throw new ForecastReplayChartDataException("chart.display_range_exceeds_replay", "The requested visible range extends beyond the replay's requested display history.");
        }

        int visibleStartOrdinal = historicalSessions.Length - visibleHistoricalSessionCount;
        if (visibleStartOrdinal < requestedDisplayStartIndex)
        {
            throw new ForecastReplayChartDataException("chart.display_range_exceeds_replay", "The requested visible range extends beyond the replay's requested display history.");
        }

        ValidateTargets(content);
        Dictionary<DateOnly, HistoricalForecastReplayPricePoint> historicalPriceByDate = CreateHistoricalPriceMap(content, display, cancellationToken);
        ImmutableArray<ForecastReplayChartModelMetadata> modelMetadata = CreateModelMetadata(content);
        ImmutableArray<HistoricalForecastReplayTarget> targets = content.Targets;
        int totalSessionCount = checked(historicalSessions.Length + targets.Length);
        DateOnly[] allSessionDates = historicalSessions.Concat(targets.Select(target => target.TargetDate)).ToArray();
        ForecastReplayChartSession[] sessionArray = new ForecastReplayChartSession[totalSessionCount];
        for (int index = 0; index < totalSessionCount; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sessionArray[index] = new ForecastReplayChartSession(
                index,
                allSessionDates[index],
                IsForecastOrigin: index == historicalSessions.Length - 1,
                IsEvaluationTarget: index >= historicalSessions.Length,
                IsWithinVisibleRange: index >= visibleStartOrdinal);
        }

        ImmutableArray<ForecastReplayChartDiagnostic>.Builder diagnostics = ImmutableArray.CreateBuilder<ForecastReplayChartDiagnostic>();
        ImmutableArray<decimal?>.Builder actualValueBuilder = ImmutableArray.CreateBuilder<decimal?>(totalSessionCount);
        for (int index = 0; index < historicalSessions.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (historicalPriceByDate.TryGetValue(historicalSessions[index], out HistoricalForecastReplayPricePoint? point))
            {
                actualValueBuilder.Add(point.NormalizedAdjustedClose);
            }
            else
            {
                actualValueBuilder.Add(null);
            }
        }

        foreach (HistoricalForecastReplayTarget target in targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (target.ActualAdjustedClose is <= 0)
            {
                throw new ForecastReplayChartDataException("chart.target_price_invalid", $"Target session {target.TargetDate:yyyy-MM-dd} contains a non-positive actual adjusted close.");
            }

            actualValueBuilder.Add(target.ActualAdjustedClose);
        }

        ImmutableArray<decimal?> actualValues = actualValueBuilder.ToImmutable();
        ForecastReplayChartPoint[] actualPoints = BuildPoints(
            allSessionDates,
            actualValues,
            historicalSessions.Length - 1,
            index => index >= historicalSessions.Length
                ? actualValues[index].HasValue ? "ActualHeldOutDisplayOnly" : targets[index - historicalSessions.Length].ActualStatus.ToString()
                : actualValues[index].HasValue ? "Observed" : "MissingEligibleObservation");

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
                actualPoints.ToImmutableArray())
        ];

        AddMovingAverageSeries(10, ForecastReplayChartSeriesKind.Sma10, options.ShowSma10);
        AddMovingAverageSeries(20, ForecastReplayChartSeriesKind.Sma20, options.ShowSma20);
        AddForecastSeries(ForecastReplayChartSeriesKind.NaiveForecast, "baseline.naive");
        AddForecastSeries(ForecastReplayChartSeriesKind.HistoricalDriftForecast, "baseline.drift");
        AddForecastSeries(ForecastReplayChartSeriesKind.TensorSpaceHarmonicForecast, "tensorspace.harmonic");

        if (!series.Any(item => item.IsVisible && item.Points.Any(point => point.Value.HasValue)))
        {
            throw new ForecastReplayChartDataException(
                "chart.visible_series_without_values",
                "At least one visible chart series must contain a numerical observation or forecast.");
        }

        int forecastOriginOrdinal = historicalSessions.Length - 1;
        ImmutableArray<ForecastReplayChartSession> chartSessions = sessionArray.ToImmutableArray();
        ImmutableArray<ForecastReplayChartSeries> chartSeries = series.ToImmutableArray();
        string chartDataFingerprint = CreateChartDataFingerprint(chartSessions, chartSeries);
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
            chartSessions,
            chartSeries,
            diagnostics.ToImmutable(),
            chartDataFingerprint,
            visibleHistoricalSessionCount,
            visibleStartOrdinal,
            forecastOriginOrdinal,
            content.ForecastOrigin,
            totalSessionCount - 1,
            options.Title ?? $"Historical forecast replay: {content.Instrument.Symbol}",
            display.RequestedDisplayStartSession,
            display.RequestedWarmupStartSession,
            display.FirstAvailableEligibleHistoricalSession,
            content.ResearchMode == HistoricalResearchMode.Retrospective
                ? "WARNING: Retrospective; historical availability is not point-in-time verified."
                : "Strict cutoff enforcement was applied; provider timestamps are not independently authenticated.",
            options);

        void AddMovingAverageSeries(int period, ForecastReplayChartSeriesKind kind, bool visible)
        {
            TrailingMovingAverageCalculation calculation = TrailingMovingAverageCalculator.Calculate(actualValues, period, cancellationToken);
            diagnostics.AddRange(calculation.Diagnostics.Select(item => new ForecastReplayChartDiagnostic(item.Code, item.Message)));
            HashSet<int> overflowIndices = calculation.Diagnostics.Select(item => item.SessionIndex).ToHashSet();
            ForecastReplayChartPoint[] points = BuildPoints(
                allSessionDates,
                calculation.Values,
                historicalSessions.Length - 1,
                index => calculation.Values[index].HasValue
                    ? index >= historicalSessions.Length ? "DisplayOnlyHeldOutActuals" : "TrailingHistoricalAverage"
                    : overflowIndices.Contains(index)
                        ? "DecimalOverflow"
                        : index + 1 < period
                            ? "InsufficientWarmup"
                            : actualValues.Skip(index - period + 1).Take(period).Any(value => !value.HasValue)
                                ? "MissingScheduledSessionInWindow"
                                : "Unavailable");
            ForecastReplayChartSeriesStyle style = options.SeriesStyles[kind];
            ForecastReplayChartSeriesStyle postOriginStyle = style with
            {
                ColorHex = LightenColor(style.ColorHex),
                LinePattern = options.PostOriginMovingAverageLinePattern
            };
            series.Add(new ForecastReplayChartSeries(
                kind,
                $"SMA-{period}",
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
                    historicalSessions.Length + index,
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

    private static Dictionary<DateOnly, HistoricalForecastReplayPricePoint> CreateHistoricalPriceMap(
        HistoricalForecastReplayContent content,
        HistoricalForecastReplayDisplayContext display,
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
                || !points.TryAdd(point.SessionDate, point))
            {
                throw new ForecastReplayChartDataException("chart.historical_price_invalid", "Historical adjusted-close observations must be positive, unique, and aligned to the replay schedule.");
            }
        }

        if (display.AvailableEligibleHistoricalObservationCount != points.Count
            || display.MissingScheduledSessionCount != display.ExpectedHistoricalSessionCount - points.Count)
        {
            throw new ForecastReplayChartDataException("chart.observation_counts_inconsistent", "Replay display observation and missing-session counts do not match the supplied historical observations.");
        }

        return points;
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

    private static ForecastReplayChartPoint[] BuildPoints(
        IReadOnlyList<DateOnly> dates,
        IReadOnlyList<decimal?> values,
        int originOrdinal,
        Func<int, string> getStatus)
    {
        ForecastReplayChartPoint[] points = new ForecastReplayChartPoint[dates.Count];
        for (int index = 0; index < dates.Count; index++)
        {
            points[index] = new ForecastReplayChartPoint(
                index,
                dates[index],
                values[index],
                index > originOrdinal,
                getStatus(index));
        }

        return points;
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
        ImmutableArray<ForecastReplayChartSeries> series)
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