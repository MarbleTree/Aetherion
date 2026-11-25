using System.Collections.Immutable;
using Aetherion.Application.Research.Historical;

namespace Aetherion.Visualization;

public sealed record ForecastReplayChartSession(
    int SessionOrdinal,
    DateOnly SessionDate,
    bool IsForecastOrigin,
    bool IsEvaluationTarget,
    bool IsWithinVisibleRange);

public sealed record ForecastReplayChartPoint(
    int SessionOrdinal,
    DateOnly SessionDate,
    decimal? Value,
    bool IsDisplayOnly,
    string Status);

public sealed record ForecastReplayChartModelMetadata(
    string ModelIdentifier,
    string ModelVersion,
    string CanonicalConfiguration);

public sealed record ForecastReplayChartDiagnostic(string Code, string Message);

public sealed record ForecastReplayChartSeries(
    ForecastReplayChartSeriesKind Kind,
    string Label,
    bool IsVisible,
    ForecastReplayChartSeriesStyle Style,
    ForecastReplayChartSeriesStyle? PostOriginStyle,
    ForecastReplayChartModelMetadata? Model,
    ImmutableArray<ForecastReplayChartPoint> Points);

public sealed class ForecastReplayChartData
{
    internal ForecastReplayChartData(
        string replayRequestFingerprint,
        string historicalImportFingerprint,
        string historicalResearchFingerprint,
        string instrumentIdentifier,
        string instrumentSymbol,
        string exchange,
        string currency,
        string priceBasis,
        string priceAdjustmentPolicy,
        HistoricalResearchMode researchMode,
        HistoricalForecastReplaySourceMetadata sourceMetadata,
        HistoricalForecastReplayTrainingWindow trainingWindow,
        ImmutableArray<string> provenanceLimitations,
        ImmutableArray<ForecastReplayChartModelMetadata> models,
        ForecastReplayObservationSequence observationSequence,
        ImmutableArray<ForecastReplayChartSession> sessions,
        ImmutableArray<HistoricalForecastReplayMissingSession> missingExpectedSessions,
        ImmutableArray<ForecastReplayChartSeries> series,
        ImmutableArray<ForecastReplayChartDiagnostic> diagnostics,
        string chartDataFingerprint,
        int visibleHistoricalObservationCount,
        int visibleStartOrdinal,
        int forecastOriginOrdinal,
        DateOnly forecastOriginDate,
        int visibleEndOrdinal,
        string effectiveTitle,
        DateOnly requestedDisplayStartSession,
        DateOnly requestedWarmupStartSession,
        DateOnly? firstAvailableEligibleHistoricalSession,
        string researchIntegrityWarning,
        ForecastReplayChartOptions options)
    {
        ReplayRequestFingerprint = replayRequestFingerprint;
        HistoricalImportFingerprint = historicalImportFingerprint;
        HistoricalResearchFingerprint = historicalResearchFingerprint;
        InstrumentIdentifier = instrumentIdentifier;
        InstrumentSymbol = instrumentSymbol;
        Exchange = exchange;
        Currency = currency;
        PriceBasis = priceBasis;
        PriceAdjustmentPolicy = priceAdjustmentPolicy;
        ResearchMode = researchMode;
        SourceMetadata = sourceMetadata;
        TrainingWindow = trainingWindow;
        ProvenanceLimitations = provenanceLimitations;
        Models = models;
        ObservationSequence = observationSequence;
        Sessions = sessions;
        MissingExpectedSessions = missingExpectedSessions;
        Series = series;
        Diagnostics = diagnostics;
        ChartDataFingerprint = chartDataFingerprint;
        VisibleHistoricalObservationCount = visibleHistoricalObservationCount;
        VisibleStartOrdinal = visibleStartOrdinal;
        ForecastOriginOrdinal = forecastOriginOrdinal;
        ForecastOriginDate = forecastOriginDate;
        VisibleEndOrdinal = visibleEndOrdinal;
        EffectiveTitle = effectiveTitle;
        RequestedDisplayStartSession = requestedDisplayStartSession;
        RequestedWarmupStartSession = requestedWarmupStartSession;
        FirstAvailableEligibleHistoricalSession = firstAvailableEligibleHistoricalSession;
        ResearchIntegrityWarning = researchIntegrityWarning;
        Options = options;
    }

    public string ReplayRequestFingerprint { get; }

    public string HistoricalImportFingerprint { get; }

    public string HistoricalResearchFingerprint { get; }

    public string InstrumentIdentifier { get; }

    public string InstrumentSymbol { get; }

    public string Exchange { get; }

    public string Currency { get; }

    public string PriceBasis { get; }

    public string PriceAdjustmentPolicy { get; }

    public HistoricalResearchMode ResearchMode { get; }

    public HistoricalForecastReplaySourceMetadata SourceMetadata { get; }

    public HistoricalForecastReplayTrainingWindow TrainingWindow { get; }

    public ImmutableArray<string> ProvenanceLimitations { get; }

    public ImmutableArray<ForecastReplayChartModelMetadata> Models { get; }

    public ForecastReplayObservationSequence ObservationSequence { get; }

    public ImmutableArray<ForecastReplayChartSession> Sessions { get; }

    public ImmutableArray<HistoricalForecastReplayMissingSession> MissingExpectedSessions { get; }

    public ImmutableArray<ForecastReplayChartSeries> Series { get; }

    public ImmutableArray<ForecastReplayChartDiagnostic> Diagnostics { get; }

    public string ChartDataFingerprint { get; }

    public int VisibleHistoricalObservationCount { get; }

    public int VisibleHistoricalSessionCount => VisibleHistoricalObservationCount;

    public int VisibleStartOrdinal { get; }

    public int ForecastOriginOrdinal { get; }

    public DateOnly ForecastOriginDate { get; }

    public int VisibleEndOrdinal { get; }

    public string EffectiveTitle { get; }

    public DateOnly RequestedDisplayStartSession { get; }

    public DateOnly RequestedWarmupStartSession { get; }

    public DateOnly? FirstAvailableEligibleHistoricalSession { get; }

    public string ResearchIntegrityWarning { get; }

    public ForecastReplayChartOptions Options { get; }
}

public sealed class ForecastReplayChartDataException(string code, string message)
    : InvalidOperationException(message)
{
    public string Code { get; } = string.IsNullOrWhiteSpace(code)
        ? throw new ArgumentException("Chart data failure code is required.", nameof(code))
        : code;
}