using System.Collections.Immutable;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.Application.Research;

public sealed class ResearchResultArtifact
{
    public const int CurrentSchemaVersion = 1;
    public const string ScaffoldDesignation = "A0.0 constant-price scaffold; not a validated predictive model.";

    public ResearchResultArtifact(
        ExperimentExecutionId executionId,
        ExperimentSpecificationFingerprint specificationFingerprint,
        SnapshotContentFingerprint snapshotContentFingerprint,
        string instrumentId,
        int specificationSchemaVersion,
        int configurationSchemaVersion,
        string modelIdentifier,
        string modelVersion,
        CanonicalJsonConfiguration modelConfiguration,
        CanonicalJsonConfiguration evaluationConfiguration,
        long? randomSeed,
        DateOnly originSession,
        IEnumerable<ResearchResultForecast> forecasts)
    {
        if (executionId.Value == Guid.Empty)
        {
            throw new ArgumentException("Execution ID cannot be empty.", nameof(executionId));
        }

        ArgumentNullException.ThrowIfNull(specificationFingerprint);
        ArgumentNullException.ThrowIfNull(snapshotContentFingerprint);
        ArgumentException.ThrowIfNullOrWhiteSpace(instrumentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelIdentifier);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelVersion);
        ArgumentNullException.ThrowIfNull(modelConfiguration);
        ArgumentNullException.ThrowIfNull(evaluationConfiguration);
        ArgumentNullException.ThrowIfNull(forecasts);
        if (specificationSchemaVersion <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(specificationSchemaVersion));
        }

        if (configurationSchemaVersion <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(configurationSchemaVersion));
        }

        ImmutableArray<ResearchResultForecast> copied = forecasts
            .OrderBy(forecast => forecast.HorizonTradingSessions)
            .ToImmutableArray();
        if (originSession == default || copied.IsEmpty)
        {
            throw new ArgumentException("A result artifact requires an origin session and at least one forecast.", nameof(forecasts));
        }

        if (copied.Any(forecast => forecast.OriginSession != originSession || forecast.TargetSession <= originSession)
            || copied.Select(forecast => forecast.HorizonTradingSessions).Distinct().Count() != copied.Length)
        {
            throw new ArgumentException("Forecast rows must have unique horizons, the shared origin session, and later target sessions.", nameof(forecasts));
        }

        ExecutionId = executionId;
        SpecificationFingerprint = specificationFingerprint;
        SnapshotContentFingerprint = snapshotContentFingerprint;
        InstrumentId = instrumentId.Trim();
        SpecificationSchemaVersion = specificationSchemaVersion;
        ConfigurationSchemaVersion = configurationSchemaVersion;
        ModelIdentifier = modelIdentifier.Trim();
        ModelVersion = modelVersion.Trim();
        ModelConfiguration = modelConfiguration;
        EvaluationConfiguration = evaluationConfiguration;
        RandomSeed = randomSeed;
        OriginSession = originSession;
        Forecasts = copied;
    }

    public int SchemaVersion => CurrentSchemaVersion;

    public ExperimentExecutionId ExecutionId { get; }

    public ExperimentSpecificationFingerprint SpecificationFingerprint { get; }

    public SnapshotContentFingerprint SnapshotContentFingerprint { get; }

    public string InstrumentId { get; }

    public int SpecificationSchemaVersion { get; }

    public int ConfigurationSchemaVersion { get; }

    public string ModelIdentifier { get; }

    public string ModelVersion { get; }

    public CanonicalJsonConfiguration ModelConfiguration { get; }

    public CanonicalJsonConfiguration EvaluationConfiguration { get; }

    public long? RandomSeed { get; }

    public DateOnly OriginSession { get; }

    public ImmutableArray<ResearchResultForecast> Forecasts { get; }

    public string ArtifactReference => $"result-{ExecutionId}.json";

    public bool IsPredictiveModel => false;
}

public sealed record ResearchResultForecast
{
    public ResearchResultForecast(
        int horizonTradingSessions,
        DateOnly originSession,
        DateOnly targetSession,
        decimal predictedAdjustedClose)
    {
        if (horizonTradingSessions <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(horizonTradingSessions));
        }

        if (originSession == default || targetSession <= originSession)
        {
            throw new ArgumentException("Forecast target must follow its origin session.", nameof(targetSession));
        }

        if (predictedAdjustedClose <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(predictedAdjustedClose));
        }

        HorizonTradingSessions = horizonTradingSessions;
        OriginSession = originSession;
        TargetSession = targetSession;
        PredictedAdjustedClose = predictedAdjustedClose;
    }

    public int HorizonTradingSessions { get; }

    public DateOnly OriginSession { get; }

    public DateOnly TargetSession { get; }

    public decimal PredictedAdjustedClose { get; }
}
