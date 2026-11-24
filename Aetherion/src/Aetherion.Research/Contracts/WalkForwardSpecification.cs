using System.Collections.Immutable;
using Aetherion.Domain.Research;

namespace Aetherion.Research.Contracts;

public enum ForecastOriginCutoffPolicy
{
    OriginAdjustedCloseAvailableAtUtc = 0,
}

public sealed record WalkForwardSpecification
{
    public const int CurrentSchemaVersion = 1;

    public WalkForwardSpecification(
        DateOnly originStartSession,
        DateOnly originEndSession,
        int originStrideTradingSessions,
        IEnumerable<ForecastHorizon> forecastHorizons,
        ForecastOriginCutoffPolicy cutoffPolicy,
        TrainingWindowSpecification trainingWindow,
        ForecastEvaluationSpecification evaluation,
        int schemaVersion = CurrentSchemaVersion)
    {
        if (schemaVersion != CurrentSchemaVersion)
        {
            throw new NotSupportedException($"Walk-forward schema version {schemaVersion} is not supported.");
        }

        if (originStartSession == default || originEndSession == default || originStartSession > originEndSession)
        {
            throw new ArgumentException("Walk-forward origin window must have valid, ordered endpoints.");
        }

        if (originStrideTradingSessions <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(originStrideTradingSessions), originStrideTradingSessions, "Origin stride must be a positive trading-session count.");
        }

        ArgumentNullException.ThrowIfNull(forecastHorizons);
        ArgumentNullException.ThrowIfNull(trainingWindow);
        ArgumentNullException.ThrowIfNull(evaluation);
        if (!Enum.IsDefined(cutoffPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(cutoffPolicy), cutoffPolicy, "Unsupported forecast-origin cutoff policy.");
        }

        ImmutableArray<ForecastHorizon> horizons = forecastHorizons
            .OrderBy(horizon => horizon.TradingDays)
            .ToImmutableArray();
        if (horizons.IsEmpty || horizons.Any(horizon => horizon.TradingDays <= 0))
        {
            throw new ArgumentException("At least one valid positive forecast horizon is required.", nameof(forecastHorizons));
        }

        if (horizons.Select(horizon => horizon.TradingDays).Distinct().Count() != horizons.Length)
        {
            throw new ArgumentException("Forecast horizons must be unique.", nameof(forecastHorizons));
        }

        SchemaVersion = schemaVersion;
        OriginStartSession = originStartSession;
        OriginEndSession = originEndSession;
        OriginStrideTradingSessions = originStrideTradingSessions;
        ForecastHorizons = horizons;
        CutoffPolicy = cutoffPolicy;
        TrainingWindow = trainingWindow;
        Evaluation = evaluation;
    }

    public int SchemaVersion { get; }

    public DateOnly OriginStartSession { get; }

    public DateOnly OriginEndSession { get; }

    public int OriginStrideTradingSessions { get; }

    public ImmutableArray<ForecastHorizon> ForecastHorizons { get; }

    public ForecastOriginCutoffPolicy CutoffPolicy { get; }

    public TrainingWindowSpecification TrainingWindow { get; }

    public ForecastEvaluationSpecification Evaluation { get; }
}
