using System.Globalization;
using System.Text;
using System.Text.Json;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Contracts;
using Aetherion.MarketData.Historical;

namespace Aetherion.Application.HistoricalData;

public static class HistoricalDatasetImportConfigurationLoader
{
    public const string SchemaIdentifier = "aetherion.a1.historical-import-config.v1";
    private const int MaximumConfigurationBytes = 1024 * 1024;
    private static readonly UTF8Encoding StrictUtf8Encoding = new(false, true);
    private static readonly string[] TimestampFormats =
    [
        "yyyy-MM-dd'T'HH:mm:ss'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"
    ];

    public static async Task<HistoricalDatasetImportConfiguration> LoadAsync(
        string configurationPath,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(configurationPath);
        string fullPath = Path.GetFullPath(configurationPath);
        FileInfo file = new(fullPath);
        if (!file.Exists)
        {
            throw new HistoricalImportConfigurationException($"Configuration file '{fullPath}' does not exist.");
        }

        if (file.Length > MaximumConfigurationBytes)
        {
            throw new HistoricalImportConfigurationException($"Configuration exceeds {MaximumConfigurationBytes} bytes.");
        }

        byte[] bytes = await ReadBoundedConfigurationAsync(fullPath, cancellationToken).ConfigureAwait(false);

        string text;
        try
        {
            text = StrictUtf8Encoding.GetString(bytes);
        }
        catch (DecoderFallbackException exception)
        {
            throw new HistoricalImportConfigurationException("Configuration must be valid UTF-8.", exception);
        }

        if (text.Length > 0 && text[0] == '\uFEFF')
        {
            text = text[1..];
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 32 });
        }
        catch (JsonException exception)
        {
            throw new HistoricalImportConfigurationException("Configuration is malformed JSON.", exception);
        }

        using (document)
        {
            ValidateNoDuplicateProperties(document.RootElement);
            JsonElement root = document.RootElement;
            ValidateProperties(root, ["schemaId", "schemaVersion", "sourceCsvPath", "storageDirectory", "specification"], "configuration");
            if (GetString(root, "schemaId") != SchemaIdentifier)
            {
                throw new HistoricalImportConfigurationException("Configuration schema identifier is unsupported.");
            }

            int version = GetInt32(root, "schemaVersion");
            if (version != 1)
            {
                throw new HistoricalImportConfigurationException($"Configuration schema version {version} is not supported.");
            }

            string configurationDirectory = Path.GetDirectoryName(fullPath)!;
            string sourceFilePath = ResolvePath(configurationDirectory, GetString(root, "sourceCsvPath"));
            string storageDirectory = ResolvePath(configurationDirectory, GetString(root, "storageDirectory"));
            HistoricalDatasetImportSpecification specification = ParseSpecification(GetProperty(root, "specification"));
            StringComparison pathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (!string.Equals(Path.GetFileName(sourceFilePath), specification.SourceFilename, pathComparison))
            {
                throw new HistoricalImportConfigurationException("specification.sourceFilename must match the basename of sourceCsvPath.");
            }

            ITradingCalendar calendar;
            try
            {
                calendar = HistoricalImportCalendarResolver.Resolve(specification);
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                throw new HistoricalImportConfigurationException("Declared trading calendar cannot be constructed.", exception);
            }

            return new HistoricalDatasetImportConfiguration(sourceFilePath, storageDirectory, specification, calendar);
        }
    }

    private static HistoricalDatasetImportSpecification ParseSpecification(JsonElement element)
    {
        ValidateProperties(
            element,
            [
                "datasetIdentifier", "instrument", "sourceIdentifier", "sourceFormat", "sourceFormatVersion", "sourceFilename",
                "declaredMarket", "declaredTimeZoneId", "priceAdjustmentPolicy", "volumeAdjustmentPolicy",
                "providerRevisionIdentifier", "providerAdjustmentMethodology", "sourceRetrievedAtUtc", "availabilityPolicy",
                "providerVolumeAdjustmentMethodology",
                "calendarIdentifier", "calendarVersion", "missingSessionPolicy", "duplicateSessionPolicy", "invalidRowPolicy",
                "importAdjustedCloseColumn", "importAvailabilityColumn", "importProviderRevisionColumn",
                "closeEqualsAdjustedCloseDeclared", "exceptionalCalendarClosures", "importSchemaVersion"
            ],
            "specification");

        JsonElement instrumentElement = GetProperty(element, "instrument");
        ValidateProperties(instrumentElement, ["instrumentId", "symbol", "exchange", "currency", "assetType"], "instrument");
        Instrument instrument = new(
            GetString(instrumentElement, "instrumentId"),
            GetString(instrumentElement, "symbol"),
            GetString(instrumentElement, "exchange"),
            GetString(instrumentElement, "currency"),
            ParseEnum<AssetType>(instrumentElement, "assetType"));

        DateTimeOffset? retrievedAt = ParseNullableUtcTimestamp(element, "sourceRetrievedAtUtc");
        JsonElement closuresElement = GetProperty(element, "exceptionalCalendarClosures");
        if (closuresElement.ValueKind != JsonValueKind.Array)
        {
            throw new HistoricalImportConfigurationException("exceptionalCalendarClosures must be an array of yyyy-MM-dd dates.");
        }

        List<DateOnly> closures = [];
        foreach (JsonElement item in closuresElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String
                || !DateOnly.TryParseExact(item.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
            {
                throw new HistoricalImportConfigurationException("exceptionalCalendarClosures must contain yyyy-MM-dd dates.");
            }

            closures.Add(date);
        }

        try
        {
            return new HistoricalDatasetImportSpecification(
                GetString(element, "datasetIdentifier"),
                instrument,
                GetNullableString(element, "sourceIdentifier"),
                GetString(element, "sourceFormat"),
                GetString(element, "sourceFormatVersion"),
                GetString(element, "sourceFilename"),
                GetNullableString(element, "declaredMarket"),
                GetNullableString(element, "declaredTimeZoneId"),
                ParseEnum<PriceAdjustmentPolicy>(element, "priceAdjustmentPolicy"),
                ParseEnum<HistoricalVolumeAdjustmentPolicy>(element, "volumeAdjustmentPolicy"),
                GetNullableString(element, "providerRevisionIdentifier"),
                GetNullableString(element, "providerAdjustmentMethodology"),
                GetNullableString(element, "providerVolumeAdjustmentMethodology"),
                retrievedAt,
                ParseEnum<HistoricalAvailabilityPolicy>(element, "availabilityPolicy"),
                GetString(element, "calendarIdentifier"),
                GetString(element, "calendarVersion"),
                ParseEnum<HistoricalMissingSessionPolicy>(element, "missingSessionPolicy"),
                ParseEnum<HistoricalDuplicateSessionPolicy>(element, "duplicateSessionPolicy"),
                ParseEnum<HistoricalInvalidRowPolicy>(element, "invalidRowPolicy"),
                GetBoolean(element, "importAdjustedCloseColumn"),
                GetBoolean(element, "importAvailabilityColumn"),
                GetBoolean(element, "importProviderRevisionColumn"),
                GetBoolean(element, "closeEqualsAdjustedCloseDeclared"),
                closures,
                GetInt32(element, "importSchemaVersion"));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            throw new HistoricalImportConfigurationException("Import specification is invalid or unsupported.", exception);
        }
    }

    private static DateTimeOffset? ParseNullableUtcTimestamp(JsonElement parent, string propertyName)
    {
        JsonElement element = GetProperty(parent, propertyName);
        if (element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.String
            || !DateTimeOffset.TryParseExact(
                element.GetString(),
                TimestampFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out DateTimeOffset timestamp)
            || timestamp.Offset != TimeSpan.Zero)
        {
            throw new HistoricalImportConfigurationException($"'{propertyName}' must be null or an ISO UTC timestamp ending in Z.");
        }

        return timestamp;
    }

    private static T ParseEnum<T>(JsonElement parent, string propertyName) where T : struct, Enum
    {
        string value = GetString(parent, propertyName);
        string? match = Enum.GetNames<T>().FirstOrDefault(name => string.Equals(name, value, StringComparison.OrdinalIgnoreCase));
        return match is not null && Enum.TryParse(match, out T parsed)
            ? parsed
            : throw new HistoricalImportConfigurationException($"'{propertyName}' contains unsupported value '{value}'.");
    }

    private static string ResolvePath(string configurationDirectory, string value) =>
        Path.GetFullPath(Path.IsPathFullyQualified(value) ? value : Path.Combine(configurationDirectory, value));

    private static async Task<byte[]> ReadBoundedConfigurationAsync(string path, CancellationToken cancellationToken)
    {
        await using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        if (stream.Length > MaximumConfigurationBytes)
        {
            throw new HistoricalImportConfigurationException($"Configuration exceeds {MaximumConfigurationBytes} bytes.");
        }

        using MemoryStream content = new((int)stream.Length);
        byte[] buffer = new byte[81920];
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            if (content.Length + read > MaximumConfigurationBytes)
            {
                content.SetLength(0);
                throw new HistoricalImportConfigurationException($"Configuration grew beyond {MaximumConfigurationBytes} bytes while being read.");
            }

            content.Write(buffer, 0, read);
        }

        return content.ToArray();
    }

    private static JsonElement GetProperty(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out JsonElement value)
            ? value
            : throw new HistoricalImportConfigurationException($"Configuration is missing '{name}'.");

    private static string GetString(JsonElement parent, string name)
    {
        JsonElement value = GetProperty(parent, name);
        return value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!.Trim()
            : throw new HistoricalImportConfigurationException($"'{name}' must be a nonempty string.");
    }

    private static string? GetNullableString(JsonElement parent, string name)
    {
        JsonElement value = GetProperty(parent, name);
        if (value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!.Trim()
            : throw new HistoricalImportConfigurationException($"'{name}' must be null or a nonempty string.");
    }

    private static int GetInt32(JsonElement parent, string name) =>
        GetProperty(parent, name).TryGetInt32(out int value)
            ? value
            : throw new HistoricalImportConfigurationException($"'{name}' must be an integer.");

    private static bool GetBoolean(JsonElement parent, string name) =>
        GetProperty(parent, name).ValueKind is JsonValueKind.True or JsonValueKind.False
            ? GetProperty(parent, name).GetBoolean()
            : throw new HistoricalImportConfigurationException($"'{name}' must be a boolean.");

    private static void ValidateProperties(JsonElement element, string[] expected, string description)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new HistoricalImportConfigurationException($"{description} must be a JSON object.");
        }

        HashSet<string> expectedSet = new(expected, StringComparer.Ordinal);
        HashSet<string> seen = [];
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (!expectedSet.Contains(property.Name) || !seen.Add(property.Name))
            {
                throw new HistoricalImportConfigurationException($"{description} contains unknown or duplicate property '{property.Name}'.");
            }
        }

        if (!seen.SetEquals(expectedSet))
        {
            throw new HistoricalImportConfigurationException($"{description} is missing one or more required properties.");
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
                    throw new HistoricalImportConfigurationException($"Configuration repeats JSON property '{property.Name}'.");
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
}

public sealed class HistoricalImportConfigurationException : Exception
{
    public HistoricalImportConfigurationException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
