namespace Aetherion.Research.Contracts;

public enum TrainingWindowMode
{
    Expanding = 0,
    Rolling = 1,
}

public enum MissingSessionBehavior
{
    RejectWindow = 0,
    AllowGapsWithoutImputation = 1,
}

public sealed record TrainingWindowSpecification
{
    public const int CurrentSchemaVersion = 1;

    public TrainingWindowSpecification(
        TrainingWindowMode mode,
        int minimumObservationCount,
        int? maximumLookbackTradingSessions,
        MissingSessionBehavior missingSessionBehavior,
        int schemaVersion = CurrentSchemaVersion)
    {
        if (schemaVersion != CurrentSchemaVersion)
        {
            throw new NotSupportedException($"Training-window schema version {schemaVersion} is not supported.");
        }

        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported training-window mode.");
        }

        if (!Enum.IsDefined(missingSessionBehavior))
        {
            throw new ArgumentOutOfRangeException(nameof(missingSessionBehavior), missingSessionBehavior, "Unsupported missing-session behavior.");
        }

        if (minimumObservationCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumObservationCount), minimumObservationCount, "Minimum observations must be positive.");
        }

        if (mode == TrainingWindowMode.Expanding && maximumLookbackTradingSessions.HasValue)
        {
            throw new ArgumentException("Expanding windows must not specify a maximum lookback.", nameof(maximumLookbackTradingSessions));
        }

        if (mode == TrainingWindowMode.Rolling
            && (!maximumLookbackTradingSessions.HasValue
                || maximumLookbackTradingSessions.Value < minimumObservationCount))
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumLookbackTradingSessions),
                maximumLookbackTradingSessions,
                "Rolling-window lookback must be at least the minimum observation count.");
        }

        SchemaVersion = schemaVersion;
        Mode = mode;
        MinimumObservationCount = minimumObservationCount;
        MaximumLookbackTradingSessions = maximumLookbackTradingSessions;
        MissingSessionBehavior = missingSessionBehavior;
    }

    public int SchemaVersion { get; }

    public TrainingWindowMode Mode { get; }

    public int MinimumObservationCount { get; }

    public int? MaximumLookbackTradingSessions { get; }

    public MissingSessionBehavior MissingSessionBehavior { get; }
}
