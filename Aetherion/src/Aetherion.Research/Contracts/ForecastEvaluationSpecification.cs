using System.Collections.Immutable;

namespace Aetherion.Research.Contracts;

public enum ForecastMetric
{
    MeanAbsoluteError = 0,
    RootMeanSquaredError = 1,
    DirectionalAccuracy = 2,
    RelativeMaeVsNaive = 3,
}

public enum MissingOutcomePolicy
{
    RetainAsUnscored = 0,
    RequireCompleteWindow = 1,
}

public enum DirectionalAccuracyTiePolicy
{
    CountAsIncorrect = 0,
    CountAsCorrectOnlyWhenBothFlat = 1,
    ExcludeFromDenominator = 2,
}

public enum RelativeMetricDenominatorPolicy
{
    MarkUndefinedWhenNaiveMaeIsZero = 0,
    RejectEvaluationWhenNaiveMaeIsZero = 1,
}

public sealed record ForecastEvaluationSpecification
{
    public const int CurrentSchemaVersion = 1;

    public ForecastEvaluationSpecification(
        DateOnly targetWindowStartSession,
        DateOnly targetWindowEndSession,
        IEnumerable<ForecastMetric> metrics,
        MissingOutcomePolicy missingOutcomePolicy,
        DirectionalAccuracyTiePolicy directionalAccuracyTiePolicy,
        RelativeMetricDenominatorPolicy relativeMetricDenominatorPolicy,
        int schemaVersion = CurrentSchemaVersion)
    {
        if (schemaVersion != CurrentSchemaVersion)
        {
            throw new NotSupportedException($"Evaluation schema version {schemaVersion} is not supported.");
        }

        if (targetWindowStartSession == default || targetWindowEndSession == default || targetWindowStartSession > targetWindowEndSession)
        {
            throw new ArgumentException("Evaluation target-session window must have valid, ordered endpoints.");
        }

        ArgumentNullException.ThrowIfNull(metrics);
        ValidateEnum(missingOutcomePolicy, nameof(missingOutcomePolicy));
        ValidateEnum(directionalAccuracyTiePolicy, nameof(directionalAccuracyTiePolicy));
        ValidateEnum(relativeMetricDenominatorPolicy, nameof(relativeMetricDenominatorPolicy));

        ImmutableArray<ForecastMetric> copiedMetrics = metrics.ToImmutableArray();
        if (copiedMetrics.IsEmpty)
        {
            throw new ArgumentException("At least one evaluation metric must be selected.", nameof(metrics));
        }

        HashSet<ForecastMetric> seenMetrics = [];
        foreach (ForecastMetric metric in copiedMetrics)
        {
            ValidateEnum(metric, nameof(metrics));
            if (!seenMetrics.Add(metric))
            {
                throw new ArgumentException("Evaluation metrics must be unique.", nameof(metrics));
            }
        }

        SchemaVersion = schemaVersion;
        TargetWindowStartSession = targetWindowStartSession;
        TargetWindowEndSession = targetWindowEndSession;
        Metrics = copiedMetrics.Order().ToImmutableArray();
        MissingOutcomePolicy = missingOutcomePolicy;
        DirectionalAccuracyTiePolicy = directionalAccuracyTiePolicy;
        RelativeMetricDenominatorPolicy = relativeMetricDenominatorPolicy;
    }

    public int SchemaVersion { get; }

    public DateOnly TargetWindowStartSession { get; }

    public DateOnly TargetWindowEndSession { get; }

    public ImmutableArray<ForecastMetric> Metrics { get; }

    public MissingOutcomePolicy MissingOutcomePolicy { get; }

    public DirectionalAccuracyTiePolicy DirectionalAccuracyTiePolicy { get; }

    public RelativeMetricDenominatorPolicy RelativeMetricDenominatorPolicy { get; }

    private static void ValidateEnum<TEnum>(TEnum value, string parameterName)
        where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "Unsupported evaluation policy value.");
        }
    }
}
