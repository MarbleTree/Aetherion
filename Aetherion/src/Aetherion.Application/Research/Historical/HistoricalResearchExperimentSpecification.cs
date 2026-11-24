using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Aetherion.Application.HistoricalData;
using Aetherion.MarketData.Historical;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;

namespace Aetherion.Application.Research.Historical;

public sealed record HistoricalResearchModelSpecification(
    string ModelIdentifier,
    string ModelVersion,
    string? ImplementationMetadata,
    string CanonicalConfiguration);

public sealed record HistoricalResearchExperimentSpecificationData(
    string HistoricalImportId,
    string HistoricalImportFingerprint,
    string SourceSha256,
    string NormalizationAlgorithmIdentifier,
    string InstrumentIdentifier,
    string Symbol,
    string Exchange,
    string Currency,
    string AssetType,
    string SourceIdentifier,
    DateTimeOffset? SourceRetrievedAtUtc,
    string SourceFormat,
    string SourceFormatVersion,
    string PriceAdjustmentPolicy,
    string? ProviderAdjustmentMethodology,
    string VolumeAdjustmentPolicy,
    string AvailabilityPolicy,
    bool AvailabilityMetadataComplete,
    bool HistoricalEvidenceIndependentlyVerified,
    string ReadinessStatus,
    string CalendarIdentifier,
    string CalendarVersion,
    ImmutableArray<DateOnly> ExceptionalCalendarClosures,
    HistoricalResearchMode ResearchMode,
    DateOnly OriginStartSession,
    DateOnly OriginEndSession,
    int OriginStrideTradingSessions,
    DateOnly EvaluationStartSession,
    DateOnly EvaluationEndSession,
    ImmutableArray<int> Horizons,
    string TrainingWindowMode,
    int MinimumObservationCount,
    int? MaximumLookbackTradingSessions,
    string MissingSessionBehavior,
    ImmutableArray<string> Metrics,
    string MissingOutcomePolicy,
    string DirectionalAccuracyTiePolicy,
    string RelativeMetricDenominatorPolicy,
    string OriginCutoffPolicy,
    string EvaluationAsOfPolicy,
    DateTimeOffset? EvaluationAsOfUtc,
    bool AcceptQualityWarnings,
    string ComparisonCohortPolicy,
    ImmutableArray<HistoricalResearchModelSpecification> Models);

public sealed record HistoricalResearchSpecificationArtifact(
    string SchemaId,
    int SchemaVersion,
    string ResearchFingerprint,
    HistoricalResearchExperimentSpecificationData Specification);

public sealed class HistoricalResearchExperimentSpecification
{
    public const string SchemaIdentifier = "aetherion.a1.historical-research.v1";
    public const int CurrentSchemaVersion = 1;
    public const string ComparisonCohortPolicy = "common-scoreable-origins-across-all-three-models-v1";
    public const string NormalizedAdjustmentField = "normalizedAdjustedClose";

    private static readonly JsonSerializerOptions CanonicalOptions = CreateJsonOptions();
    private const string FingerprintPrefix = "aetherion.a1.historical-research.v1:";

    private HistoricalResearchExperimentSpecification(
        HistoricalResearchExperimentSpecificationData data,
        string researchFingerprint,
        string canonicalResearchJson)
    {
        Data = data;
        ResearchFingerprint = researchFingerprint;
        CanonicalResearchJson = canonicalResearchJson;
    }

    public HistoricalResearchExperimentSpecificationData Data { get; }
    public string ResearchFingerprint { get; }
    public string CanonicalResearchJson { get; }

    public static HistoricalResearchExperimentSpecification Create(
        HistoricalResearchRunConfiguration configuration,
        HistoricalResearchDataset dataset)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(dataset);
        HistoricalDatasetImportSpecification imported = dataset.Imported.Result.Specification;
        HistoricalResearchReadinessAssessment readiness = dataset.Imported.Result.ReadinessAssessment;
        HistoricalResearchExperimentSpecificationData data = new(
            dataset.Imported.ImportId,
            dataset.Imported.Result.ResearchFingerprint.Value,
            dataset.Imported.Result.SourceSha256,
            dataset.Imported.NormalizationAlgorithmId,
            imported.Instrument.InstrumentId,
            imported.Instrument.Symbol,
            imported.Instrument.Exchange,
            imported.Instrument.Currency,
            imported.Instrument.AssetType.ToString(),
            imported.SourceIdentifier!,
            imported.SourceRetrievedAtUtc,
            imported.SourceFormat,
            imported.SourceFormatVersion,
            imported.PriceAdjustmentPolicy.ToString(),
            imported.ProviderAdjustmentMethodology,
            imported.VolumeAdjustmentPolicy.ToString(),
            imported.AvailabilityPolicy.ToString(),
            readiness.AvailabilityMetadataComplete,
            readiness.HistoricalEvidenceIndependentlyVerified,
            readiness.Status.ToString(),
            imported.CalendarIdentifier,
            imported.CalendarVersion,
            imported.ExceptionalCalendarClosures,
            configuration.Mode,
            configuration.OriginStartSession,
            configuration.OriginEndSession,
            configuration.OriginStrideTradingSessions,
            configuration.EvaluationStartSession,
            configuration.EvaluationEndSession,
            configuration.Horizons.Select(item => item.TradingDays).ToImmutableArray(),
            configuration.TrainingWindow.Mode.ToString(),
            configuration.TrainingWindow.MinimumObservationCount,
            configuration.TrainingWindow.MaximumLookbackTradingSessions,
            configuration.TrainingWindow.MissingSessionBehavior.ToString(),
            configuration.Evaluation.Metrics.Select(item => item.ToString()).ToImmutableArray(),
            configuration.Evaluation.MissingOutcomePolicy.ToString(),
            configuration.Evaluation.DirectionalAccuracyTiePolicy.ToString(),
            configuration.Evaluation.RelativeMetricDenominatorPolicy.ToString(),
            configuration.Mode == HistoricalResearchMode.StrictPointInTime
                ? "origin-adjusted-close-availability-utc-v1"
                : "retrospective-session-order-no-cutoff-v1",
            configuration.EvaluationAsOfPolicy,
            configuration.EvaluationAsOfUtc,
            configuration.AcceptQualityWarnings,
            ComparisonCohortPolicy,
            configuration.Models.Select(model => new HistoricalResearchModelSpecification(
                model.Identity.ModelIdentifier,
                model.Identity.ModelVersion,
                model.Identity.ImplementationMetadata?.CanonicalJson,
                model.Configuration.CanonicalJson)).ToImmutableArray());
        string canonical = Canonicalize(FingerprintContent(data));
        string fingerprint = FingerprintPrefix + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
        return new HistoricalResearchExperimentSpecification(data, fingerprint, canonical);
    }

    public static HistoricalResearchExperimentSpecification FromArtifact(HistoricalResearchSpecificationArtifact artifact)
    {
        ArgumentNullException.ThrowIfNull(artifact);
        if (!string.Equals(artifact.SchemaId, SchemaIdentifier, StringComparison.Ordinal)
            || artifact.SchemaVersion != CurrentSchemaVersion)
        {
            throw new HistoricalResearchArtifactSchemaException(artifact.SchemaId, artifact.SchemaVersion);
        }

        ArgumentNullException.ThrowIfNull(artifact.Specification);
        ValidateSpecificationData(artifact.Specification);
        string canonical = Canonicalize(FingerprintContent(artifact.Specification));
        string fingerprint = FingerprintPrefix + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
        if (!string.Equals(fingerprint, artifact.ResearchFingerprint, StringComparison.Ordinal))
        {
            throw new CorruptHistoricalResearchArtifactException("Historical research specification does not match its stored research fingerprint.");
        }

        return new HistoricalResearchExperimentSpecification(artifact.Specification, fingerprint, canonical);
    }

    public HistoricalResearchSpecificationArtifact ToArtifact() =>
        new(SchemaIdentifier, CurrentSchemaVersion, ResearchFingerprint, Data);

    private static void ValidateSpecificationData(HistoricalResearchExperimentSpecificationData data)
    {
        if (string.IsNullOrWhiteSpace(data.HistoricalImportId)
            || string.IsNullOrWhiteSpace(data.HistoricalImportFingerprint)
            || string.IsNullOrWhiteSpace(data.SourceSha256)
            || data.SourceSha256.Length != 64
            || data.SourceSha256.Any(character => !Uri.IsHexDigit(character))
            || string.IsNullOrWhiteSpace(data.InstrumentIdentifier)
            || string.IsNullOrWhiteSpace(data.Symbol)
            || string.IsNullOrWhiteSpace(data.Exchange)
            || string.IsNullOrWhiteSpace(data.Currency)
            || string.IsNullOrWhiteSpace(data.SourceIdentifier)
            || string.IsNullOrWhiteSpace(data.CalendarIdentifier)
            || string.IsNullOrWhiteSpace(data.CalendarVersion)
            || data.SourceRetrievedAtUtc.HasValue
                && (data.SourceRetrievedAtUtc.Value == default || data.SourceRetrievedAtUtc.Value.Offset != TimeSpan.Zero)
            || data.ResearchMode == HistoricalResearchMode.StrictPointInTime && !data.SourceRetrievedAtUtc.HasValue
            || data.OriginStartSession == default
            || data.OriginEndSession < data.OriginStartSession
            || data.OriginStrideTradingSessions <= 0
            || data.EvaluationStartSession == default
            || data.EvaluationEndSession < data.EvaluationStartSession
            || !Enum.IsDefined(data.ResearchMode)
            || data.Horizons.IsDefault
            || !data.Horizons.SequenceEqual([1, 2, 3, 4, 5])
            || data.Models.IsDefaultOrEmpty
            || data.Models.Length != 3
            || data.Models.Any(item => item is null)
            || data.Models.Select(item => item.ModelIdentifier).Distinct(StringComparer.Ordinal).Count() != 3
            || data.Metrics.IsDefault
            || !data.Metrics.Order(StringComparer.Ordinal).SequenceEqual(
                new[] { "DirectionalAccuracy", "MeanAbsoluteError", "RelativeMaeVsNaive", "RootMeanSquaredError" },
                StringComparer.Ordinal)
            || !string.Equals(data.ComparisonCohortPolicy, ComparisonCohortPolicy, StringComparison.Ordinal)
            || data.HistoricalEvidenceIndependentlyVerified)
        {
            throw new CorruptHistoricalResearchArtifactException("Historical research specification contains invalid or unsupported dataset/experiment identity fields.");
        }

        bool strict = data.ResearchMode == HistoricalResearchMode.StrictPointInTime;
        if (strict && !data.AvailabilityMetadataComplete
            || strict != data.EvaluationAsOfUtc.HasValue
            || strict && data.EvaluationAsOfUtc!.Value.Offset != TimeSpan.Zero
            || strict && !string.Equals(data.EvaluationAsOfPolicy, "ExplicitUtcTimestamp", StringComparison.Ordinal)
            || !strict && !string.Equals(data.EvaluationAsOfPolicy, "RetrospectiveImportedSnapshot", StringComparison.Ordinal))
        {
            throw new CorruptHistoricalResearchArtifactException("Historical research mode conflicts with its availability or evaluation-as-of policy.");
        }

        string[] expectedModels = ["baseline.naive", "baseline.drift", "tensorspace.harmonic"];
        foreach (HistoricalResearchModelSpecification modelSpecification in data.Models)
        {
            if (modelSpecification is null || !expectedModels.Contains(modelSpecification.ModelIdentifier, StringComparer.Ordinal))
            {
                throw new CorruptHistoricalResearchArtifactException("Historical research specification has an unsupported model identity.");
            }

            CanonicalJsonConfiguration configuration = new(modelSpecification.CanonicalConfiguration);
            if (!string.Equals(configuration.CanonicalJson, modelSpecification.CanonicalConfiguration, StringComparison.Ordinal))
            {
                throw new CorruptHistoricalResearchArtifactException("Historical research model configuration is not canonical JSON.");
            }

            ForecastModelIdentity identity = new(modelSpecification.ModelIdentifier, modelSpecification.ModelVersion,
                modelSpecification.ImplementationMetadata is null ? null : new CanonicalJsonConfiguration(modelSpecification.ImplementationMetadata));
            IForecastModel model = A1ResearchRunConfiguration.CreateModel(identity.ModelIdentifier, identity.ModelVersion);
            if (!model.Identity.Equals(identity))
            {
                throw new CorruptHistoricalResearchArtifactException("Historical research model implementation metadata does not match the installed model.");
            }

            _ = new WalkForwardModelDefinition(model, configuration);
        }

        if (!data.Models.Select(item => item.ModelIdentifier).Order(StringComparer.Ordinal)
                .SequenceEqual(expectedModels.Order(StringComparer.Ordinal), StringComparer.Ordinal)
            || data.Models.Any(item => item.ModelIdentifier is "baseline.naive" or "baseline.drift"
                && !string.Equals(item.CanonicalConfiguration, CanonicalJsonConfiguration.Empty.CanonicalJson, StringComparison.Ordinal)))
        {
            throw new CorruptHistoricalResearchArtifactException("Historical research specification must contain the three fixed model implementations and baseline configurations.");
        }
    }

    private static object FingerprintContent(HistoricalResearchExperimentSpecificationData data) => new
    {
        schemaId = SchemaIdentifier,
        schemaVersion = CurrentSchemaVersion,
        historicalImportFingerprint = data.HistoricalImportFingerprint,
        sourceSha256 = data.SourceSha256,
        normalizationAlgorithmIdentifier = data.NormalizationAlgorithmIdentifier,
        instrument = new
        {
            data.InstrumentIdentifier,
            data.Symbol,
            data.Exchange,
            data.Currency,
            data.AssetType
        },
        data.SourceIdentifier,
        data.SourceFormat,
        data.SourceFormatVersion,
        data.PriceAdjustmentPolicy,
        data.ProviderAdjustmentMethodology,
        data.VolumeAdjustmentPolicy,
        data.AvailabilityPolicy,
        data.AvailabilityMetadataComplete,
        data.HistoricalEvidenceIndependentlyVerified,
        data.ReadinessStatus,
        data.CalendarIdentifier,
        data.CalendarVersion,
        data.ExceptionalCalendarClosures,
        researchMode = data.ResearchMode.ToString(),
        data.OriginStartSession,
        data.OriginEndSession,
        data.OriginStrideTradingSessions,
        data.EvaluationStartSession,
        data.EvaluationEndSession,
        data.Horizons,
        data.TrainingWindowMode,
        data.MinimumObservationCount,
        data.MaximumLookbackTradingSessions,
        data.MissingSessionBehavior,
        data.Metrics,
        data.MissingOutcomePolicy,
        data.DirectionalAccuracyTiePolicy,
        data.RelativeMetricDenominatorPolicy,
        data.OriginCutoffPolicy,
        data.EvaluationAsOfPolicy,
        data.EvaluationAsOfUtc,
        data.AcceptQualityWarnings,
        data.ComparisonCohortPolicy,
        data.Models
    };

    private static string Canonicalize(object value)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(value, CanonicalOptions);
        return new CanonicalJsonConfiguration(Encoding.UTF8.GetString(bytes)).CanonicalJson;
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        JsonSerializerOptions options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }
}
