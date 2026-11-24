using System.Text.Json;
using System.Text.Json.Serialization;
using Aetherion.MarketData.Historical;

namespace Aetherion.Application.HistoricalData;

internal static class HistoricalDatasetImportArtifactSerializer
{
    public const string NormalizedSchemaIdentifier = "aetherion.a1.historical-normalized.v1";
    public const string QualitySchemaIdentifier = "aetherion.a1.historical-quality.v1";
    public const string ReadinessSchemaIdentifier = "aetherion.a1.historical-readiness.v1";
    public const string ManifestSchemaIdentifier = "aetherion.a1.historical-import-manifest.v1";

    private static readonly JsonSerializerOptions Options = CreateOptions();
    private static readonly string[] SpecificationProperties = ["schemaId", "schemaVersion", "specification"];
    private static readonly string[] NormalizedProperties = ["schemaId", "schemaVersion", "normalizationAlgorithmId", "sourceSha256", "researchFingerprint", "observations"];
    private static readonly string[] QualityProperties = ["schemaId", "schemaVersion", "report"];
    private static readonly string[] ReadinessProperties = ["schemaId", "schemaVersion", "assessment"];
    private static readonly string[] ManifestProperties = ["schemaId", "schemaVersion", "importId", "importedAtUtc", "normalizationAlgorithmId", "sourceSha256", "researchFingerprint", "artifactChecksums"];

    public static byte[] SerializeSpecification(HistoricalDatasetImportSpecification specification) =>
        Serialize(new SpecificationArtifact(
            HistoricalDatasetImportSpecification.SchemaIdentifier,
            1,
            HistoricalDatasetImportSpecificationData.FromSpecification(specification)));

    public static byte[] SerializeNormalized(HistoricalDatasetImportResult result) =>
        Serialize(new NormalizedArtifact(
            NormalizedSchemaIdentifier,
            1,
            CsvHistoricalMarketDataImporter.NormalizationAlgorithmIdentifier,
            result.SourceSha256,
            result.ResearchFingerprint.Value,
            result.Observations));

    public static byte[] SerializeQuality(HistoricalDatasetImportResult result) =>
        Serialize(new QualityArtifact(QualitySchemaIdentifier, 1, result.QualityReport));

    public static byte[] SerializeReadiness(HistoricalDatasetImportResult result) =>
        Serialize(new ReadinessArtifact(ReadinessSchemaIdentifier, 1, result.ReadinessAssessment));

    public static byte[] SerializeManifest(HistoricalImportManifest manifest) => Serialize(manifest);

    public static HistoricalDatasetImportSpecification DeserializeSpecification(byte[] content)
    {
        ValidateEnvelope(content, HistoricalDatasetImportSpecification.SchemaIdentifier, SpecificationProperties);
        SpecificationArtifact artifact = Deserialize<SpecificationArtifact>(content, "specification artifact");
        if (artifact.Specification is null)
        {
            throw new CorruptHistoricalDatasetArtifactException("Stored import specification is missing its specification payload.");
        }

        return artifact.Specification.ToSpecification();
    }

    public static void ValidateNormalized(byte[] content)
    {
        ValidateEnvelope(content, NormalizedSchemaIdentifier, NormalizedProperties);
    }

    public static void ValidateQuality(byte[] content)
    {
        ValidateEnvelope(content, QualitySchemaIdentifier, QualityProperties);
    }

    public static void ValidateReadiness(byte[] content)
    {
        ValidateEnvelope(content, ReadinessSchemaIdentifier, ReadinessProperties);
    }

    public static HistoricalImportManifest DeserializeManifest(byte[] content)
    {
        ValidateEnvelope(content, ManifestSchemaIdentifier, ManifestProperties);
        return Deserialize<HistoricalImportManifest>(content, "import manifest");
    }

    private static byte[] Serialize<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, Options);

    private static T Deserialize<T>(byte[] content, string description)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(content, Options)
                ?? throw new CorruptHistoricalDatasetArtifactException($"Stored {description} is empty.");
        }
        catch (CorruptHistoricalDatasetArtifactException)
        {
            throw;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or FormatException or InvalidOperationException)
        {
            throw new CorruptHistoricalDatasetArtifactException($"Stored {description} violates its versioned schema.", exception);
        }
    }

    private static void ValidateEnvelope(byte[] content, string expectedSchema, string[] expectedProperties)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(content, new JsonDocumentOptions { MaxDepth = 48 });
        }
        catch (JsonException exception)
        {
            throw new CorruptHistoricalDatasetArtifactException("Stored historical-import artifact is malformed JSON.", exception);
        }

        using (document)
        {
            ValidateNoDuplicateProperties(document.RootElement);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new CorruptHistoricalDatasetArtifactException("Historical-import artifact root must be an object.");
            }

            HashSet<string> expected = new(expectedProperties, StringComparer.Ordinal);
            HashSet<string> seen = [];
            foreach (JsonProperty property in root.EnumerateObject())
            {
                if (!expected.Contains(property.Name) || !seen.Add(property.Name))
                {
                    throw new CorruptHistoricalDatasetArtifactException($"Historical-import artifact has an unknown or duplicate property '{property.Name}'.");
                }
            }

            if (!seen.SetEquals(expected))
            {
                throw new CorruptHistoricalDatasetArtifactException("Historical-import artifact is missing one or more required properties.");
            }

            if (root.GetProperty("schemaId").ValueKind != JsonValueKind.String
                || !string.Equals(root.GetProperty("schemaId").GetString(), expectedSchema, StringComparison.Ordinal))
            {
                throw new CorruptHistoricalDatasetArtifactException("Historical-import artifact schema identifier is unsupported.");
            }

            if (!root.GetProperty("schemaVersion").TryGetInt32(out int version))
            {
                throw new CorruptHistoricalDatasetArtifactException("Historical-import artifact schemaVersion must be an integer.");
            }

            if (version != 1)
            {
                throw new UnsupportedHistoricalDatasetArtifactSchemaException(expectedSchema, version);
            }
        }
    }

    private static void ValidateNoDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            HashSet<string> names = new(StringComparer.Ordinal);
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                {
                    throw new CorruptHistoricalDatasetArtifactException($"Historical-import artifact repeats property '{property.Name}'.");
                }

                ValidateNoDuplicateProperties(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                ValidateNoDuplicateProperties(item);
            }
        }
    }

    private static JsonSerializerOptions CreateOptions()
    {
        JsonSerializerOptions options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = false,
            WriteIndented = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            MaxDepth = 48
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }

    private sealed record SpecificationArtifact(
        string SchemaId,
        int SchemaVersion,
        HistoricalDatasetImportSpecificationData Specification);

    private sealed record HistoricalDatasetImportSpecificationData(
        string DatasetIdentifier,
        Aetherion.Domain.Entities.Instrument Instrument,
        string? SourceIdentifier,
        string SourceFormat,
        string SourceFormatVersion,
        string SourceFilename,
        string? DeclaredMarket,
        string? DeclaredTimeZoneId,
        Aetherion.Domain.MarketData.PriceAdjustmentPolicy PriceAdjustmentPolicy,
        HistoricalVolumeAdjustmentPolicy VolumeAdjustmentPolicy,
        string? ProviderRevisionIdentifier,
        string? ProviderAdjustmentMethodology,
        string? ProviderVolumeAdjustmentMethodology,
        DateTimeOffset? SourceRetrievedAtUtc,
        HistoricalAvailabilityPolicy AvailabilityPolicy,
        string CalendarIdentifier,
        string CalendarVersion,
        HistoricalMissingSessionPolicy MissingSessionPolicy,
        HistoricalDuplicateSessionPolicy DuplicateSessionPolicy,
        HistoricalInvalidRowPolicy InvalidRowPolicy,
        bool ImportAdjustedCloseColumn,
        bool ImportAvailabilityColumn,
        bool ImportProviderRevisionColumn,
        bool CloseEqualsAdjustedCloseDeclared,
        DateOnly[] ExceptionalCalendarClosures,
        int ImportSchemaVersion)
    {
        public static HistoricalDatasetImportSpecificationData FromSpecification(HistoricalDatasetImportSpecification specification) => new(
            specification.DatasetIdentifier,
            specification.Instrument,
            specification.SourceIdentifier,
            specification.SourceFormat,
            specification.SourceFormatVersion,
            specification.SourceFilename,
            specification.DeclaredMarket,
            specification.DeclaredTimeZoneId,
            specification.PriceAdjustmentPolicy,
            specification.VolumeAdjustmentPolicy,
            specification.ProviderRevisionIdentifier,
            specification.ProviderAdjustmentMethodology,
            specification.ProviderVolumeAdjustmentMethodology,
            specification.SourceRetrievedAtUtc,
            specification.AvailabilityPolicy,
            specification.CalendarIdentifier,
            specification.CalendarVersion,
            specification.MissingSessionPolicy,
            specification.DuplicateSessionPolicy,
            specification.InvalidRowPolicy,
            specification.ImportAdjustedCloseColumn,
            specification.ImportAvailabilityColumn,
            specification.ImportProviderRevisionColumn,
            specification.CloseEqualsAdjustedCloseDeclared,
            specification.ExceptionalCalendarClosures.ToArray(),
            specification.ImportSchemaVersion);

        public HistoricalDatasetImportSpecification ToSpecification() => new(
            DatasetIdentifier,
            Instrument,
            SourceIdentifier,
            SourceFormat,
            SourceFormatVersion,
            SourceFilename,
            DeclaredMarket,
            DeclaredTimeZoneId,
            PriceAdjustmentPolicy,
            VolumeAdjustmentPolicy,
            ProviderRevisionIdentifier,
            ProviderAdjustmentMethodology,
            ProviderVolumeAdjustmentMethodology,
            SourceRetrievedAtUtc,
            AvailabilityPolicy,
            CalendarIdentifier,
            CalendarVersion,
            MissingSessionPolicy,
            DuplicateSessionPolicy,
            InvalidRowPolicy,
            ImportAdjustedCloseColumn,
            ImportAvailabilityColumn,
            ImportProviderRevisionColumn,
            CloseEqualsAdjustedCloseDeclared,
            ExceptionalCalendarClosures,
            ImportSchemaVersion);
    }

    private sealed record NormalizedArtifact(
        string SchemaId,
        int SchemaVersion,
        string NormalizationAlgorithmId,
        string SourceSha256,
        string ResearchFingerprint,
        IReadOnlyList<HistoricalDatasetObservation> Observations);

    private sealed record QualityArtifact(
        string SchemaId,
        int SchemaVersion,
        HistoricalDataQualityReport Report);

    private sealed record ReadinessArtifact(
        string SchemaId,
        int SchemaVersion,
        HistoricalResearchReadinessAssessment Assessment);
}
