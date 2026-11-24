using System.Text.Json;
using System.Text.Json.Serialization;
using Aetherion.MarketData.Historical;

namespace Aetherion.Application.HistoricalData;

internal static class HistoricalDatasetImportArtifactSerializer
{
    public const string NormalizedSchemaIdentifier = "aetherion.a1.historical-normalized.v1";
    public const string QualitySchemaIdentifier = "aetherion.a1.historical-quality.v1";
    public const string LegacyReadinessSchemaIdentifier = "aetherion.a1.historical-readiness.v1";
    public const string ReadinessSchemaIdentifier = "aetherion.a1.historical-readiness.v2";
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
        Serialize(new ReadinessArtifact(ReadinessSchemaIdentifier, 2, result.ReadinessAssessment));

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

    public static void ValidateAndMatchReadiness(byte[] content, HistoricalDatasetImportResult result)
    {
        using JsonDocument document = ParseDocument(content);
        JsonElement root = document.RootElement;
        string? schemaId = root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("schemaId", out JsonElement schemaElement)
            && schemaElement.ValueKind == JsonValueKind.String
                ? schemaElement.GetString()
                : null;
        int? schemaVersion = root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("schemaVersion", out JsonElement versionElement)
            && versionElement.TryGetInt32(out int parsedVersion)
                ? parsedVersion
                : null;

        if (string.Equals(schemaId, LegacyReadinessSchemaIdentifier, StringComparison.Ordinal))
        {
            ValidateEnvelope(content, LegacyReadinessSchemaIdentifier, ReadinessProperties, expectedVersion: 1);
            EnsureArtifactMatches(content, SerializeLegacyReadiness(result), "legacy readiness.json");
            return;
        }

        if (string.Equals(schemaId, ReadinessSchemaIdentifier, StringComparison.Ordinal))
        {
            ValidateEnvelope(content, ReadinessSchemaIdentifier, ReadinessProperties, expectedVersion: 2);
            EnsureArtifactMatches(content, SerializeReadiness(result), "readiness.json");
            return;
        }

        if (schemaVersion.HasValue)
        {
            throw new UnsupportedHistoricalDatasetArtifactSchemaException(schemaId ?? "unknown", schemaVersion.Value);
        }

        throw new CorruptHistoricalDatasetArtifactException("Stored readiness artifact has an invalid schema envelope.");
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

    private static void ValidateEnvelope(
        byte[] content,
        string expectedSchema,
        string[] expectedProperties,
        int expectedVersion = 1)
    {
        using (JsonDocument document = ParseDocument(content))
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

            if (version != expectedVersion)
            {
                throw new UnsupportedHistoricalDatasetArtifactSchemaException(expectedSchema, version);
            }
        }
    }

    private static JsonDocument ParseDocument(byte[] content)
    {
        try
        {
            return JsonDocument.Parse(content, new JsonDocumentOptions { MaxDepth = 48 });
        }
        catch (JsonException exception)
        {
            throw new CorruptHistoricalDatasetArtifactException("Stored historical-import artifact is malformed JSON.", exception);
        }
    }

    private static byte[] SerializeLegacyReadiness(HistoricalDatasetImportResult result)
    {
        HistoricalResearchReadinessAssessment assessment = result.ReadinessAssessment;
        HistoricalDataQualityReport quality = result.QualityReport;
        bool warningsRequireReview = quality.RejectedRows > 0 || quality.Diagnostics.Any(item =>
            item.Severity == Aetherion.MarketData.Validation.MarketDataDiagnosticSeverity.Warning
            && item.Code is not "data.adjusted_close_missing" and not "data.availability_unknown");
        bool provenanceComplete = IsKnownValue(result.Specification.SourceIdentifier)
            && result.Specification.SourceRetrievedAtUtc.HasValue
            && IsKnownValue(result.Specification.DeclaredMarket)
            && IsKnownValue(result.Specification.DeclaredTimeZoneId)
            && IsKnownValue(result.Specification.Instrument.Exchange)
            && IsKnownValue(result.Specification.Instrument.Currency);

        HistoricalResearchReadinessStatus status;
        if (quality.ErrorCount > 0 || assessment.TotalRows == 0)
        {
            status = HistoricalResearchReadinessStatus.ImportRejected;
        }
        else if (!provenanceComplete || !assessment.AdjustmentSemanticsKnown)
        {
            status = HistoricalResearchReadinessStatus.InsufficientProvenance;
        }
        else if (assessment.ForecastingCompatible
            && assessment.AvailabilityMetadataComplete
            && assessment.RevisionMetadataComplete
            && assessment.CalendarCoverageComplete
            && !warningsRequireReview)
        {
            status = HistoricalResearchReadinessStatus.PointInTimeResearchReady;
        }
        else if (assessment.RetrospectiveResearchCompatible && !warningsRequireReview)
        {
            status = HistoricalResearchReadinessStatus.RetrospectiveResearchReady;
        }
        else
        {
            status = HistoricalResearchReadinessStatus.ImportedWithWarnings;
        }

        List<string> reasons = [];
        if (quality.ErrorCount > 0 || assessment.TotalRows == 0)
        {
            reasons.Add("One or more blocking import errors exist, or no normalized observations remain.");
        }

        if (!provenanceComplete)
        {
            reasons.Add("Source identifier, retrieval time, declared market/time zone, exchange, or currency provenance is incomplete.");
        }

        if (!assessment.AdjustmentSemanticsKnown)
        {
            reasons.Add("Price-adjustment semantics are unknown; provider adjusted values are retained but are not exposed as normalized adjusted close.");
        }

        if (!assessment.AllRowsHaveUsableAdjustedClose)
        {
            reasons.Add("At least one accepted observation has no semantically usable adjusted-close value.");
        }

        if (!assessment.AvailabilityMetadataComplete)
        {
            reasons.Add("Historical observation availability is not verified for every accepted row; retrieval time is not substituted.");
        }

        if (!assessment.RevisionMetadataComplete)
        {
            reasons.Add("Per-observation provider revision coverage is incomplete.");
        }

        if (!assessment.CalendarCoverageComplete)
        {
            reasons.Add("The imported date range contains missing sessions or non-trading observations.");
        }

        if (warningsRequireReview)
        {
            reasons.Add("Quality warnings or explicitly excluded rows require review before research use.");
        }

        if (status == HistoricalResearchReadinessStatus.PointInTimeResearchReady)
        {
            reasons.Add("Structural, provenance, adjusted-price, explicit-availability, revision, calendar, and quality criteria for point-in-time readiness passed.");
        }
        else if (status == HistoricalResearchReadinessStatus.RetrospectiveResearchReady)
        {
            reasons.Add("Structural, provenance, and adjustment criteria support retrospective analysis; stricter point-in-time readiness was not established.");
        }
        else if (status == HistoricalResearchReadinessStatus.ImportedWithWarnings)
        {
            reasons.Add("Imported observations remain, but quality findings prevent an unqualified readiness status.");
        }

        return Serialize(new LegacyReadinessArtifact(
            LegacyReadinessSchemaIdentifier,
            1,
            new LegacyReadinessAssessment(
                status,
                assessment.StructuralValidity,
                assessment.CalendarCoverageComplete,
                assessment.AdjustmentSemanticsKnown,
                assessment.AllRowsHaveUsableAdjustedClose,
                assessment.AvailabilityMetadataComplete,
                assessment.ProviderRevisionRows,
                assessment.RevisionMetadataComplete,
                assessment.TotalRows,
                assessment.ForecastingCompatible,
                assessment.RetrospectiveResearchCompatible,
                reasons)));
    }

    private static bool IsKnownValue(string? value) => value is not null
        && !string.Equals(value, "unknown", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(value, "unspecified", StringComparison.OrdinalIgnoreCase);

    private static void EnsureArtifactMatches(byte[] stored, byte[] expected, string name)
    {
        if (!stored.AsSpan().SequenceEqual(expected))
        {
            throw new CorruptHistoricalDatasetArtifactException($"Stored artifact '{name}' does not match deterministic replay.");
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

    private sealed record LegacyReadinessArtifact(
        string SchemaId,
        int SchemaVersion,
        LegacyReadinessAssessment Assessment);

    private sealed record LegacyReadinessAssessment(
        HistoricalResearchReadinessStatus Status,
        bool StructuralValidity,
        bool CalendarCoverageComplete,
        bool AdjustmentSemanticsKnown,
        bool AllRowsHaveUsableAdjustedClose,
        bool HistoricalAvailabilityVerified,
        int ProviderRevisionRows,
        bool ProviderRevisionCoverageComplete,
        int TotalRows,
        bool ForecastingCompatible,
        bool RetrospectiveResearchCompatible,
        IReadOnlyList<string> Reasons);
}
