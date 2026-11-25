using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.MarketData.Historical;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Models;

namespace Aetherion.Application.Research.Historical;

public enum HistoricalForecastReplayPriceBasis
{
    NormalizedAdjustedClose = 0
}

public enum HistoricalForecastReplayDisplayMissingSessionBehavior
{
    PreserveGapsWithoutImputation = 0
}

public enum HistoricalForecastReplayEvaluationStatus
{
    Scored = 0,
    ForecastFailed = 1,
    MissingOutcome = 2,
    OutcomeNotYetAvailable = 3,
    OutcomeAvailabilityUnknown = 4,
    InvalidAdjustedClose = 5,
    IncompatibleAdjustmentPolicy = 6,
    OutsideEvaluationWindow = 7,
    RejectedByEvaluationPolicy = 8,
    Unscored = 9
}

public sealed class HistoricalForecastReplayRequest
{
    private const int MinimumHarmonicObservations = 60;
    private const int MaximumDisplayContextObservations = 10_000;
    private static readonly ImmutableArray<ForecastHorizon> FixedHorizons =
    [
        new(1),
        new(2),
        new(3),
        new(4),
        new(5)
    ];
    private static readonly ImmutableArray<ForecastModelIdentity> FixedModelIdentities = CreateFixedModelIdentities();

    public HistoricalForecastReplayRequest(
        string historicalDataStoreDirectory,
        string historicalImportId,
        string researchStoreDirectory,
        string expectedInstrumentId,
        string calendarIdentifier,
        string calendarVersion,
        DateOnly? forecastOriginSession,
        TrainingWindowSpecification trainingWindow,
        HistoricalResearchMode researchMode,
        DateTimeOffset? evaluationAsOfUtc,
        DirectionalAccuracyTiePolicy directionalAccuracyTiePolicy,
        bool acceptQualityWarnings,
        int displayContextObservationCount = 90,
        HistoricalForecastReplayPriceBasis priceBasis = HistoricalForecastReplayPriceBasis.NormalizedAdjustedClose,
        IEnumerable<ForecastModelIdentity>? modelIdentities = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historicalDataStoreDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(historicalImportId);
        ArgumentException.ThrowIfNullOrWhiteSpace(researchStoreDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedInstrumentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(calendarIdentifier);
        ArgumentException.ThrowIfNullOrWhiteSpace(calendarVersion);
        ArgumentNullException.ThrowIfNull(trainingWindow);
        if (!Enum.IsDefined(researchMode)
            || !Enum.IsDefined(directionalAccuracyTiePolicy)
            || !Enum.IsDefined(priceBasis))
        {
            throw new ArgumentOutOfRangeException(nameof(researchMode), "Replay mode, price basis, and evaluation policy must be supported.");
        }

        if (priceBasis != HistoricalForecastReplayPriceBasis.NormalizedAdjustedClose)
        {
            throw new ArgumentException("Historical replay supports normalized adjusted close only.", nameof(priceBasis));
        }

        if (trainingWindow.MinimumObservationCount < MinimumHarmonicObservations)
        {
            throw new ArgumentException(
                $"Training windows must require at least {MinimumHarmonicObservations} observations for the fixed harmonic model.",
                nameof(trainingWindow));
        }

        if (displayContextObservationCount is < 1 or > MaximumDisplayContextObservations)
        {
            throw new ArgumentOutOfRangeException(
                nameof(displayContextObservationCount),
                $"Display context must be between 1 and {MaximumDisplayContextObservations} eligible observations.");
        }

        if (forecastOriginSession.HasValue && forecastOriginSession.Value == default)
        {
            throw new ArgumentOutOfRangeException(nameof(forecastOriginSession));
        }

        if (researchMode == HistoricalResearchMode.StrictPointInTime)
        {
            if (!evaluationAsOfUtc.HasValue
                || evaluationAsOfUtc.Value == default
                || evaluationAsOfUtc.Value.Offset != TimeSpan.Zero)
            {
                throw new ArgumentException("Strict point-in-time replay requires a non-default UTC evaluation cutoff.", nameof(evaluationAsOfUtc));
            }
        }
        else if (evaluationAsOfUtc.HasValue)
        {
            throw new ArgumentException("Retrospective replay does not accept a point-in-time evaluation cutoff.", nameof(evaluationAsOfUtc));
        }

        ImmutableArray<ForecastModelIdentity> suppliedModels = modelIdentities?.ToImmutableArray() ?? FixedModelIdentities;
        if (suppliedModels.Any(model => model is null)
            || suppliedModels.Length != FixedModelIdentities.Length
            || !suppliedModels.OrderBy(model => model.ModelIdentifier, StringComparer.Ordinal)
                .Zip(FixedModelIdentities.OrderBy(model => model.ModelIdentifier, StringComparer.Ordinal))
                .All(pair => SameIdentity(pair.First, pair.Second)))
        {
            throw new ArgumentException(
                "Replay requires the installed A1.7.2 naive, drift, and TensorSpace harmonic model identities and versions.",
                nameof(modelIdentities));
        }

        HistoricalDataStoreDirectory = Path.GetFullPath(historicalDataStoreDirectory);
        HistoricalImportId = historicalImportId.Trim();
        ResearchStoreDirectory = Path.GetFullPath(researchStoreDirectory);
        ExpectedInstrumentId = NormalizeIdentifier(expectedInstrumentId, nameof(expectedInstrumentId));
        CalendarIdentifier = NormalizeIdentifier(calendarIdentifier, nameof(calendarIdentifier));
        CalendarVersion = NormalizeIdentifier(calendarVersion, nameof(calendarVersion));
        ForecastOriginSession = forecastOriginSession;
        TrainingWindow = trainingWindow;
        ResearchMode = researchMode;
        EvaluationAsOfUtc = evaluationAsOfUtc;
        DirectionalAccuracyTiePolicy = directionalAccuracyTiePolicy;
        AcceptQualityWarnings = acceptQualityWarnings;
        DisplayContextObservationCount = displayContextObservationCount;
        PriceBasis = priceBasis;
        ModelIdentities = suppliedModels.OrderBy(model => model.ModelIdentifier, StringComparer.Ordinal).ToImmutableArray();
        Horizons = FixedHorizons;
    }

    public string HistoricalDataStoreDirectory { get; }

    public string HistoricalImportId { get; }

    public string ResearchStoreDirectory { get; }

    public string ExpectedInstrumentId { get; }

    public string CalendarIdentifier { get; }

    public string CalendarVersion { get; }

    public DateOnly? ForecastOriginSession { get; }

    public ImmutableArray<ForecastHorizon> Horizons { get; }

    public TrainingWindowSpecification TrainingWindow { get; }

    public ImmutableArray<ForecastModelIdentity> ModelIdentities { get; }

    public HistoricalForecastReplayPriceBasis PriceBasis { get; }

    public HistoricalResearchMode ResearchMode { get; }

    public DateTimeOffset? EvaluationAsOfUtc { get; }

    public DirectionalAccuracyTiePolicy DirectionalAccuracyTiePolicy { get; }

    public bool AcceptQualityWarnings { get; }

    public int DisplayContextObservationCount { get; }

    public int DisplayContextLengthTradingSessions => DisplayContextObservationCount;

    internal string CreateRequestFingerprint(
        string importFingerprint,
        DateOnly resolvedOrigin,
        ImmutableArray<HistoricalResearchModelSpecification> effectiveModels)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(importFingerprint);
        if (effectiveModels.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Effective A1.7.2 model configurations are required for the replay fingerprint.", nameof(effectiveModels));
        }

        object identity = new
        {
            schemaIdentifier = HistoricalForecastReplayContent.CurrentSchemaIdentifier,
            schemaVersion = HistoricalForecastReplayContent.CurrentSchemaVersion,
            importFingerprint,
            requestedOriginSession = ForecastOriginSession?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            resolvedOriginSession = resolvedOrigin.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            ExpectedInstrumentId,
            CalendarIdentifier,
            CalendarVersion,
            researchMode = ResearchMode.ToString(),
            evaluationAsOfUtc = EvaluationAsOfUtc?.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            priceBasis = PriceBasis.ToString(),
            trainingWindow = new
            {
                mode = TrainingWindow.Mode.ToString(),
                TrainingWindow.MinimumObservationCount,
                TrainingWindow.MaximumLookbackTradingSessions,
                missingSessionBehavior = TrainingWindow.MissingSessionBehavior.ToString()
            },
            directionalAccuracyTiePolicy = DirectionalAccuracyTiePolicy.ToString(),
            AcceptQualityWarnings,
            DisplayContextObservationCount,
            horizons = Horizons.Select(horizon => horizon.TradingDays).ToArray(),
            models = effectiveModels.Select(model => new
            {
                model.ModelIdentifier,
                model.ModelVersion,
                model.ImplementationMetadata,
                model.CanonicalConfiguration
            }).ToArray()
        };
        byte[] canonicalBytes = JsonSerializer.SerializeToUtf8Bytes(identity);
        return "aetherion.a2-v.historical-forecast-replay.v4:"
            + Convert.ToHexString(SHA256.HashData(canonicalBytes)).ToLowerInvariant();
    }

    private static ImmutableArray<ForecastModelIdentity> CreateFixedModelIdentities() =>
    [
        A1ResearchRunConfiguration.CreateModel("baseline.naive", "1.0").Identity,
        A1ResearchRunConfiguration.CreateModel("baseline.drift", "1.0").Identity,
        A1ResearchRunConfiguration.CreateModel(TensorSpaceHarmonicForecastModel.ModelIdentifier, TensorSpaceHarmonicForecastModel.ModelVersion).Identity
    ];

    private static bool SameIdentity(ForecastModelIdentity left, ForecastModelIdentity right) =>
        string.Equals(left.ModelIdentifier, right.ModelIdentifier, StringComparison.Ordinal)
        && string.Equals(left.ModelVersion, right.ModelVersion, StringComparison.Ordinal)
        && string.Equals(left.ImplementationMetadata?.CanonicalJson, right.ImplementationMetadata?.CanonicalJson, StringComparison.Ordinal);

    private static string NormalizeIdentifier(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        string normalized = value.Trim();
        if (normalized.Length > 256 || normalized.Any(char.IsControl))
        {
            throw new ArgumentException("Replay identity values must be at most 256 characters and contain no control characters.", parameterName);
        }

        return normalized;
    }
}

public sealed record HistoricalForecastReplayPricePoint(
    DateOnly SessionDate,
    decimal NormalizedAdjustedClose,
    bool IsWithinDisplayContext,
    HistoricalForecastReplayObservationSourceMetadata? SourceMetadata = null);

public sealed record HistoricalForecastReplayObservationSourceMetadata(
    string SourceObservationIdentity,
    string SourceIdentifier,
    string? DatasetIdentifier,
    string? ProviderRevisionIdentifier,
    DateTimeOffset? SourceRetrievedAtUtc,
    DateTimeOffset? DataAvailableAtUtc);

public enum HistoricalForecastReplayMissingSessionReason
{
    NoSourceObservation = 0,
    NotEligibleAtResearchCutoff = 1,
    NoNormalizedAdjustedClose = 2
}

public sealed record HistoricalForecastReplayMissingSession(
    DateOnly SessionDate,
    HistoricalForecastReplayMissingSessionReason Reason);

public sealed record HistoricalForecastReplayTrainingWindow(
    TrainingWindowSpecification RequestedPolicy,
    DateOnly? ExpectedStartSession,
    DateOnly ExpectedEndSession,
    int ExpectedScheduledSessionCount,
    int AvailableEligibleObservationCount,
    DateOnly? ActualTrainingStartSession,
    DateOnly? ActualTrainingEndSession,
    int? ActualTrainingObservationCount,
    bool OriginAvailable,
    WalkForwardOriginStatus OriginStatus,
    bool TrainingWindowEligible,
    ImmutableArray<HistoricalForecastReplayModelExecution> ModelExecutions,
    ImmutableArray<HistoricalResearchDiagnostic> Diagnostics);

public sealed record HistoricalForecastReplayDisplayContext(
    int HistoricalDisplayObservationCount,
    DateOnly RequestedDisplayStartSession,
    DateOnly DisplayEndSession,
    ImmutableArray<DateOnly> ScheduledHistoricalSessions,
    DateOnly RequestedWarmupStartSession,
    DateOnly? FirstAvailableEligibleHistoricalSession,
    int ExpectedHistoricalSessionCount,
    int AvailableEligibleHistoricalObservationCount,
    int MissingScheduledSessionCount,
    int EvaluationSessionCount,
    HistoricalForecastReplayDisplayMissingSessionBehavior MissingSessionBehavior,
    ImmutableArray<HistoricalForecastReplayMissingSession> MissingHistoricalSessions = default)
{
    public int HistoricalDisplaySessionCount => HistoricalDisplayObservationCount;
}

public sealed record HistoricalForecastReplayModelExecution(
    string ModelIdentifier,
    WalkForwardModelExecutionStatus ExecutionStatus,
    bool ForecastAttempted,
    DateOnly? TrainingStartSession,
    DateOnly? TrainingEndSession,
    int? TrainingObservationCount,
    ImmutableArray<HistoricalResearchDiagnostic> Diagnostics);

public sealed record HistoricalForecastReplaySourceMetadata(
    string? SourceIdentifier,
    string SourceFormat,
    string SourceFormatVersion,
    string SourceFilename,
    string? DeclaredMarket,
    string? DeclaredTimeZoneId,
    DateTimeOffset? SourceRetrievedAtUtc,
    string AvailabilityPolicy,
    bool AvailabilityMetadataComplete,
    string? ProviderAdjustmentMethodology,
    string CalendarIdentifier,
    string CalendarVersion);

public sealed record HistoricalForecastReplayForecast(
    string ModelIdentifier,
    string ModelVersion,
    string ModelConfiguration,
    DateOnly OriginDate,
    int HorizonTradingSessions,
    DateOnly TargetDate,
    ForecastStatus ForecastStatus,
    decimal? PredictedAdjustedClose,
    HistoricalForecastReplayEvaluationStatus EvaluationStatus,
    decimal? SignedForecastError,
    decimal? AbsoluteError,
    decimal? PercentageError,
    string? PercentageErrorLimitation,
    ImmutableArray<HistoricalResearchDiagnostic> Diagnostics);

public sealed record HistoricalForecastReplayTarget(
    DateOnly TargetDate,
    ForecastOutcomeStatus ActualStatus,
    decimal? ActualAdjustedClose,
    DateTimeOffset? ActualAvailableAtUtc,
    bool ActualIsDisplayOnly,
    ImmutableArray<HistoricalForecastReplayForecast> Forecasts);

public sealed record HistoricalForecastReplayReproducibilityMetadata(
    string HistoricalImportFingerprint,
    string HistoricalResearchFingerprint,
    string NormalizationAlgorithmIdentifier,
    ImmutableArray<HistoricalResearchModelSpecification> Models);

public sealed record HistoricalForecastReplayContent(
    string SchemaIdentifier,
    int SchemaVersion,
    string ReplayRequestFingerprint,
    HistoricalResearchDatasetSummary Dataset,
    HistoricalResearchMode ResearchMode,
    Instrument Instrument,
    HistoricalForecastReplaySourceMetadata SourceMetadata,
    HistoricalForecastReplayPriceBasis PriceBasis,
    PriceAdjustmentPolicy PriceAdjustmentPolicy,
    DateOnly ForecastOrigin,
    DateTimeOffset? OriginInformationCutoffUtc,
    HistoricalForecastReplayTrainingWindow TrainingWindow,
    HistoricalForecastReplayDisplayContext DisplayContext,
    ImmutableArray<HistoricalForecastReplayPricePoint> HistoricalPriceSeries,
    ImmutableArray<DateOnly> ScheduledTargetDates,
    ImmutableArray<HistoricalForecastReplayTarget> Targets,
    ImmutableArray<HistoricalResearchModelHorizonResult> ModelHorizonMetrics,
    ImmutableArray<HistoricalResearchMatchedCohortResult> MatchedCohorts,
    ImmutableArray<string> ProvenanceLimitations,
    ImmutableArray<HistoricalResearchDiagnostic> Diagnostics,
    HistoricalForecastReplayReproducibilityMetadata Reproducibility)
{
    public const string CurrentSchemaIdentifier = "aetherion.a2-v.historical-forecast-replay.v4";

    public const int CurrentSchemaVersion = 4;
}

public sealed record HistoricalForecastReplayOperationalMetadata(
    string HistoricalResearchRunId,
    DateTimeOffset HistoricalResearchExecutedAtUtc,
    DateTimeOffset ReplayExecutedAtUtc);

public sealed record HistoricalForecastReplayResult(
    HistoricalForecastReplayContent Content,
    HistoricalForecastReplayOperationalMetadata OperationalMetadata);

public sealed class HistoricalForecastReplayException(string code, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public string Code { get; } = string.IsNullOrWhiteSpace(code)
        ? throw new ArgumentException("Replay failure code is required.", nameof(code))
        : code;
}