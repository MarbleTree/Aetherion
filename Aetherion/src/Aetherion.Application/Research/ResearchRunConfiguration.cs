using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.MarketData.Calendars;
using Aetherion.Research.Configuration;

namespace Aetherion.Application.Research;

public sealed class ResearchRunConfiguration
{
    private const int MaximumConfigurationBytes = 1_048_576;
    private static readonly string[] UtcFormats =
    [
        "yyyy-MM-dd'T'HH:mm:ss'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"
    ];

    private ResearchRunConfiguration(
        string experimentName,
        string csvPath,
        string instrumentId,
        string symbol,
        string exchange,
        string currency,
        AssetType assetType,
        string sourceId,
        string datasetId,
        string datasetVersion,
        PriceAdjustmentPolicy adjustmentPolicy,
        string? providerAdjustmentDescription,
        ImmutableArray<ForecastHorizon> horizons,
        string modelIdentifier,
        string modelVersion,
        CanonicalJsonConfiguration modelConfiguration,
        CanonicalJsonConfiguration evaluationConfiguration,
        long? randomSeed,
        DateTimeOffset? dataAvailableByUtc,
        string storageDirectory)
    {
        ExperimentName = experimentName;
        CsvPath = csvPath;
        InstrumentId = instrumentId;
        Symbol = symbol;
        Exchange = exchange;
        Currency = currency;
        AssetType = assetType;
        SourceId = sourceId;
        DatasetId = datasetId;
        DatasetVersion = datasetVersion;
        AdjustmentPolicy = adjustmentPolicy;
        ProviderAdjustmentDescription = providerAdjustmentDescription;
        Horizons = horizons;
        ModelIdentifier = modelIdentifier;
        ModelVersion = modelVersion;
        ModelConfiguration = modelConfiguration;
        EvaluationConfiguration = evaluationConfiguration;
        RandomSeed = randomSeed;
        DataAvailableByUtc = dataAvailableByUtc;
        StorageDirectory = storageDirectory;
    }

    public string ExperimentName { get; }

    public string CsvPath { get; }

    public string InstrumentId { get; }

    public string Symbol { get; }

    public string Exchange { get; }

    public string Currency { get; }

    public AssetType AssetType { get; }

    public string SourceId { get; }

    public string DatasetId { get; }

    public string DatasetVersion { get; }

    public PriceAdjustmentPolicy AdjustmentPolicy { get; }

    public string? ProviderAdjustmentDescription { get; }

    public ImmutableArray<ForecastHorizon> Horizons { get; }

    public string ModelIdentifier { get; }

    public string ModelVersion { get; }

    public CanonicalJsonConfiguration ModelConfiguration { get; }

    public CanonicalJsonConfiguration EvaluationConfiguration { get; }

    public long? RandomSeed { get; }

    public DateTimeOffset? DataAvailableByUtc { get; }

    public string StorageDirectory { get; }

    public static async Task<ResearchRunConfiguration> LoadAsync(
        string configurationPath,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(configurationPath);
        string fullConfigurationPath;
        try
        {
            fullConfigurationPath = Path.GetFullPath(configurationPath);
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
        {
            throw new ResearchConfigurationException("Configuration path is invalid.", exception);
        }

        try
        {
            await using FileStream stream = new(fullConfigurationPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > MaximumConfigurationBytes)
            {
                throw new ResearchConfigurationException("Configuration exceeds the 1 MiB size limit.");
            }

            using JsonDocument document = await JsonDocument.ParseAsync(
                stream,
                new JsonDocumentOptions { MaxDepth = 32 },
                cancellationToken).ConfigureAwait(false);
            return Parse(document.RootElement, Path.GetDirectoryName(fullConfigurationPath)!);
        }
        catch (ResearchConfigurationException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            throw new ResearchConfigurationException("Configuration could not be read as strict UTF-8 JSON.", exception);
        }
    }

    private static ResearchRunConfiguration Parse(JsonElement root, string configurationDirectory)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new ResearchConfigurationException("configuration must be a JSON object.");
        }

        int schemaVersion = GetInt32(root, "schemaVersion");
        if (schemaVersion != 1)
        {
            throw new UnsupportedResearchConfigurationSchemaException(schemaVersion);
        }

        ValidateObject(root, "configuration", ["schemaVersion", "experimentName", "marketData", "research", "storage"]);

        string experimentName = GetString(root, "experimentName");
        JsonElement marketData = GetObject(root, "marketData");
        ValidateObject(
            marketData,
            "marketData",
            ["csvPath", "instrumentId", "symbol", "exchange", "currency", "assetType", "sourceId", "datasetId", "datasetVersion", "adjustmentPolicy"],
            "providerAdjustmentDescription");

        string csvPath = ResolveRelativePath(configurationDirectory, GetString(marketData, "csvPath"), "marketData.csvPath");
        string instrumentId = GetString(marketData, "instrumentId");
        string symbol = GetString(marketData, "symbol");
        string exchange = GetString(marketData, "exchange");
        string currency = GetString(marketData, "currency");
        AssetType assetType = ParseEnum<AssetType>(GetString(marketData, "assetType"), "marketData.assetType");
        string sourceId = GetString(marketData, "sourceId");
        string datasetId = GetString(marketData, "datasetId");
        string datasetVersion = GetString(marketData, "datasetVersion");
        PriceAdjustmentPolicy adjustmentPolicy = ParseEnum<PriceAdjustmentPolicy>(
            GetString(marketData, "adjustmentPolicy"),
            "marketData.adjustmentPolicy");
        string? providerAdjustmentDescription = GetOptionalString(marketData, "providerAdjustmentDescription");
        if (adjustmentPolicy == PriceAdjustmentPolicy.ProviderDefined && providerAdjustmentDescription is null)
        {
            throw new ResearchConfigurationException("marketData.providerAdjustmentDescription is required for ProviderDefined adjustment policy.");
        }

        if (adjustmentPolicy != PriceAdjustmentPolicy.ProviderDefined && providerAdjustmentDescription is not null)
        {
            throw new ResearchConfigurationException("marketData.providerAdjustmentDescription is valid only for ProviderDefined adjustment policy.");
        }

        try
        {
            _ = new Instrument(instrumentId, symbol, exchange, currency, assetType);
        }
        catch (ArgumentException exception)
        {
            throw new ResearchConfigurationException("marketData instrument fields are invalid.", exception);
        }

        try
        {
            _ = new UsEquityTradingCalendar(exchange);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            throw new ResearchConfigurationException("marketData.exchange is not supported by the configured trading calendar.", exception);
        }

        JsonElement research = GetObject(root, "research");
        ValidateObject(
            research,
            "research",
            ["horizons", "modelId", "modelVersion", "modelConfiguration", "evaluationConfiguration"],
            "randomSeed",
            "dataAvailableByUtc");
        JsonElement horizonsElement = GetArray(research, "horizons");
        ImmutableArray<ForecastHorizon>.Builder horizons = ImmutableArray.CreateBuilder<ForecastHorizon>();
        foreach (JsonElement element in horizonsElement.EnumerateArray())
        {
            if (!element.TryGetInt32(out int horizon))
            {
                throw new ResearchConfigurationException("research.horizons must contain only positive integers.");
            }

            try
            {
                horizons.Add(new ForecastHorizon(horizon));
            }
            catch (ArgumentOutOfRangeException exception)
            {
                throw new ResearchConfigurationException("research.horizons must contain only positive integers.", exception);
            }
        }

        if (horizons.Count == 0 || horizons.Select(horizon => horizon.TradingDays).Distinct().Count() != horizons.Count)
        {
            throw new ResearchConfigurationException("research.horizons must be nonempty and contain unique positive integers.");
        }

        JsonElement modelConfigurationElement = GetObject(research, "modelConfiguration");
        JsonElement evaluationConfigurationElement = GetObject(research, "evaluationConfiguration");
        RejectCredentialFields(modelConfigurationElement, "research.modelConfiguration");
        RejectCredentialFields(evaluationConfigurationElement, "research.evaluationConfiguration");
        CanonicalJsonConfiguration modelConfiguration = ParseConfiguration(modelConfigurationElement, "research.modelConfiguration");
        CanonicalJsonConfiguration evaluationConfiguration = ParseConfiguration(evaluationConfigurationElement, "research.evaluationConfiguration");
        long? randomSeed = GetOptionalInt64(research, "randomSeed");
        DateTimeOffset? dataAvailableByUtc = GetOptionalUtcTimestamp(research, "dataAvailableByUtc");

        JsonElement storage = GetObject(root, "storage");
        ValidateObject(storage, "storage", ["directory"]);
        string storageDirectory = ResolveRelativePath(configurationDirectory, GetString(storage, "directory"), "storage.directory");

        return new ResearchRunConfiguration(
            experimentName,
            csvPath,
            instrumentId,
            symbol,
            exchange,
            currency,
            assetType,
            sourceId,
            datasetId,
            datasetVersion,
            adjustmentPolicy,
            providerAdjustmentDescription,
            horizons.ToImmutable(),
            GetString(research, "modelId"),
            GetString(research, "modelVersion"),
            modelConfiguration,
            evaluationConfiguration,
            randomSeed,
            dataAvailableByUtc,
            storageDirectory);
    }

    private static CanonicalJsonConfiguration ParseConfiguration(JsonElement element, string propertyName)
    {
        try
        {
            return new CanonicalJsonConfiguration(element.GetRawText());
        }
        catch (Exception exception) when (exception is ArgumentException or JsonException)
        {
            throw new ResearchConfigurationException($"{propertyName} must be a valid JSON object.", exception);
        }
    }

    private static void RejectCredentialFields(JsonElement element, string propertyPath)
    {
        foreach (JsonProperty property in element.EnumerateObject())
        {
            string normalizedName = property.Name.Replace("_", string.Empty, StringComparison.Ordinal)
                .Replace("-", string.Empty, StringComparison.Ordinal);
            if (normalizedName.Equals("apikey", StringComparison.OrdinalIgnoreCase)
                || normalizedName.Equals("password", StringComparison.OrdinalIgnoreCase)
                || normalizedName.Equals("secret", StringComparison.OrdinalIgnoreCase)
                || normalizedName.Equals("credentials", StringComparison.OrdinalIgnoreCase)
                || normalizedName.Equals("accesstoken", StringComparison.OrdinalIgnoreCase)
                || normalizedName.Equals("refreshtoken", StringComparison.OrdinalIgnoreCase))
            {
                throw new ResearchConfigurationException($"{propertyPath} cannot contain credential field '{property.Name}'.");
            }

            if (property.Value.ValueKind == JsonValueKind.Object)
            {
                RejectCredentialFields(property.Value, $"{propertyPath}.{property.Name}");
            }
            else if (property.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement child in property.Value.EnumerateArray())
                {
                    if (child.ValueKind == JsonValueKind.Object)
                    {
                        RejectCredentialFields(child, $"{propertyPath}.{property.Name}");
                    }
                }
            }
        }
    }

    private static string ResolveRelativePath(string baseDirectory, string path, string propertyName)
    {
        try
        {
            return Path.GetFullPath(path, baseDirectory);
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
        {
            throw new ResearchConfigurationException($"{propertyName} is not a valid path.", exception);
        }
    }

    private static void ValidateObject(
        JsonElement element,
        string path,
        string[] requiredProperties,
        params string[] optionalProperties)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new ResearchConfigurationException($"{path} must be a JSON object.");
        }

        HashSet<string> allowed = new(requiredProperties, StringComparer.Ordinal);
        allowed.UnionWith(optionalProperties);
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (!seen.Add(property.Name))
            {
                throw new ResearchConfigurationException($"{path} contains duplicate property '{property.Name}'.");
            }

            if (!allowed.Contains(property.Name))
            {
                throw new ResearchConfigurationException($"{path} contains unknown property '{property.Name}'.");
            }
        }

        foreach (string required in requiredProperties)
        {
            if (!seen.Contains(required))
            {
                throw new ResearchConfigurationException($"{path}.{required} is required.");
            }
        }
    }

    private static JsonElement GetObject(JsonElement parent, string propertyName)
    {
        JsonElement value = GetProperty(parent, propertyName);
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new ResearchConfigurationException($"{propertyName} must be a JSON object.");
        }

        return value;
    }

    private static JsonElement GetArray(JsonElement parent, string propertyName)
    {
        JsonElement value = GetProperty(parent, propertyName);
        if (value.ValueKind != JsonValueKind.Array)
        {
            throw new ResearchConfigurationException($"{propertyName} must be a JSON array.");
        }

        return value;
    }

    private static string GetString(JsonElement parent, string propertyName)
    {
        JsonElement value = GetProperty(parent, propertyName);
        if (value.ValueKind != JsonValueKind.String)
        {
            throw new ResearchConfigurationException($"{propertyName} must be a string.");
        }

        string text = value.GetString()!.Trim();
        if (text.Length == 0 || text.Any(char.IsControl))
        {
            throw new ResearchConfigurationException($"{propertyName} must be nonempty and contain no control characters.");
        }

        return text;
    }

    private static string? GetOptionalString(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out JsonElement value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new ResearchConfigurationException($"{propertyName} must be a string or null.");
        }

        string text = value.GetString()!.Trim();
        if (text.Length == 0 || text.Any(char.IsControl))
        {
            throw new ResearchConfigurationException($"{propertyName} must be nonempty when supplied.");
        }

        return text;
    }

    private static int GetInt32(JsonElement parent, string propertyName)
    {
        JsonElement value = GetProperty(parent, propertyName);
        if (!value.TryGetInt32(out int parsed))
        {
            throw new ResearchConfigurationException($"{propertyName} must be an integer.");
        }

        return parsed;
    }

    private static long? GetOptionalInt64(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out JsonElement value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (!value.TryGetInt64(out long parsed))
        {
            throw new ResearchConfigurationException($"{propertyName} must be an integer or null.");
        }

        return parsed;
    }

    private static DateTimeOffset? GetOptionalUtcTimestamp(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out JsonElement value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String
            || !DateTimeOffset.TryParseExact(
                value.GetString(),
                UtcFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out DateTimeOffset timestamp)
            || timestamp == default)
        {
            throw new ResearchConfigurationException($"{propertyName} must be a non-default UTC timestamp ending in Z.");
        }

        return timestamp;
    }

    private static TEnum ParseEnum<TEnum>(string value, string propertyName)
        where TEnum : struct, Enum
    {
        if (!Enum.TryParse(value, ignoreCase: true, out TEnum parsed) || !Enum.IsDefined(parsed))
        {
            throw new ResearchConfigurationException($"{propertyName} has an unsupported value.");
        }

        return parsed;
    }

    private static JsonElement GetProperty(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out JsonElement value))
        {
            throw new ResearchConfigurationException($"{propertyName} is required.");
        }

        return value;
    }
}

public class ResearchConfigurationException : Exception
{
    public ResearchConfigurationException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

public sealed class UnsupportedResearchConfigurationSchemaException : ResearchConfigurationException
{
    public UnsupportedResearchConfigurationSchemaException(int schemaVersion)
        : base($"Research configuration schema version {schemaVersion} is not supported.")
    {
        SchemaVersion = schemaVersion;
    }

    public int SchemaVersion { get; }
}
