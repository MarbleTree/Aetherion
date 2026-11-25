using System.Globalization;
using System.Text;
using System.Text.Json;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.Application.Research.Historical;
using Aetherion.MarketData.Conversion;
using Aetherion.MarketData.Historical;
using Aetherion.Research.Contracts;

internal sealed record A2VConversionConfiguration(
    string ConfigurationPath,
    byte[] ConfigurationBytes,
    string SourceFilePath,
    string OutputDirectory,
    string ProviderId,
    string FormatId,
    string FormatVersion,
    MarketDataInstrumentMapping InstrumentMapping,
    string CalendarIdentifier,
    string CalendarVersion,
    MarketDataCompletionPolicy CompletionPolicy,
    DateTimeOffset? SourceRetrievedAtUtc,
    string? SourceRetrievalEvidenceDescription);

internal enum A2VReplayInputMode
{
    ExistingImport,
    CanonicalCsv,
    ProviderSource
}

internal sealed record A2VImportMetadata(
    string DatasetIdentifier,
    Instrument Instrument,
    string? SourceIdentifier,
    string? SourceFormatVersion,
    string? DeclaredMarket,
    string? DeclaredTimeZoneId,
    PriceAdjustmentPolicy PriceAdjustmentPolicy,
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
    IReadOnlyList<DateOnly> ExceptionalCalendarClosures)
{
    public HistoricalDatasetImportSpecification CreateSpecification(
        string sourceFilename,
        string sourceIdentifier,
        string sourceFormatVersion,
        DateTimeOffset? sourceRetrievedAtUtc = null,
        PriceAdjustmentPolicy? priceAdjustmentPolicy = null,
        string? providerAdjustmentMethodology = null,
        HistoricalAvailabilityPolicy? availabilityPolicy = null,
        HistoricalVolumeAdjustmentPolicy? volumeAdjustmentPolicy = null,
        string? declaredMarket = null,
        string? declaredTimeZoneId = null) => new(
            DatasetIdentifier,
            Instrument,
            sourceIdentifier,
            "csv",
            sourceFormatVersion,
            sourceFilename,
            declaredMarket ?? DeclaredMarket,
            declaredTimeZoneId ?? DeclaredTimeZoneId,
            priceAdjustmentPolicy ?? PriceAdjustmentPolicy,
            volumeAdjustmentPolicy ?? VolumeAdjustmentPolicy,
            ProviderRevisionIdentifier,
            providerAdjustmentMethodology ?? ProviderAdjustmentMethodology,
            ProviderVolumeAdjustmentMethodology,
            sourceRetrievedAtUtc ?? SourceRetrievedAtUtc,
            availabilityPolicy ?? AvailabilityPolicy,
            CalendarIdentifier,
            CalendarVersion,
            MissingSessionPolicy,
            DuplicateSessionPolicy,
            InvalidRowPolicy,
            ImportAdjustedCloseColumn,
            ImportAvailabilityColumn,
            ImportProviderRevisionColumn,
            CloseEqualsAdjustedCloseDeclared,
            ExceptionalCalendarClosures);
}

internal sealed record A2VReplayConfiguration(
    string ConfigurationPath,
    byte[] ConfigurationBytes,
    A2VReplayInputMode InputMode,
    string HistoricalDataStore,
    string ResearchStore,
    string OutputDirectory,
    string? HistoricalImportId,
    string? CanonicalCsvPath,
    string? ProviderSourcePath,
    string? ProviderId,
    string? FormatId,
    string? FormatVersion,
    MarketDataInstrumentMapping? InstrumentMapping,
    string? ConversionCalendarIdentifier,
    string? ConversionCalendarVersion,
    MarketDataCompletionPolicy? CompletionPolicy,
    DateTimeOffset? SourceRetrievedAtUtc,
    string? SourceRetrievalEvidenceDescription,
    A2VImportMetadata? ImportMetadata,
    HistoricalResearchMode ResearchMode,
    TrainingWindowSpecification TrainingWindow,
    DateOnly? ForecastOriginSession,
    DateTimeOffset? EvaluationAsOfUtc,
    DirectionalAccuracyTiePolicy DirectionalAccuracyTiePolicy,
    bool AcceptQualityWarnings,
    int ChartWidth,
    int ChartHeight,
    int HistoricalOverviewObservationCount,
    int ForecastDetailObservationCount);

internal static class A2VConfigurationLoader
{
    private const int MaximumConfigurationBytes = 1_048_576;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly string[] UtcTimestampFormats =
    [
        "yyyy-MM-dd'T'HH:mm:ss'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"
    ];

    public static async Task<A2VConversionConfiguration> LoadConversionAsync(string path, CancellationToken cancellationToken)
    {
        (string fullPath, byte[] bytes, JsonDocument document) = await LoadDocumentAsync(path, cancellationToken).ConfigureAwait(false);
        using (document)
        {
            JsonElement root = document.RootElement;
            ValidateProperties(root,
                ["schemaId", "schemaVersion", "sourceFile", "outputDirectory", "providerId", "formatId", "formatVersion", "instrumentMapping", "calendar", "completionPolicy", "sourceRetrievedAtUtc", "sourceRetrievalEvidenceDescription"],
                "conversion configuration");
            ValidateSchema(root, "aetherion.marketdata.conversion-config.v1");
            string baseDirectory = Path.GetDirectoryName(fullPath)!;
            JsonElement calendar = GetObject(root, "calendar");
            ValidateProperties(calendar, ["identifier", "version"], "calendar");
            return new A2VConversionConfiguration(
                fullPath,
                bytes,
                ResolvePath(baseDirectory, GetString(root, "sourceFile")),
                ResolvePath(baseDirectory, GetString(root, "outputDirectory")),
                GetString(root, "providerId"),
                GetString(root, "formatId"),
                GetString(root, "formatVersion"),
                ParseInstrumentMapping(GetObject(root, "instrumentMapping")),
                GetString(calendar, "identifier"),
                GetString(calendar, "version"),
                ParseCompletionPolicy(GetObject(root, "completionPolicy")),
                GetNullableUtcTimestamp(root, "sourceRetrievedAtUtc"),
                GetNullableString(root, "sourceRetrievalEvidenceDescription"));
        }
    }

    public static async Task<A2VReplayConfiguration> LoadReplayAsync(string path, CancellationToken cancellationToken)
    {
        (string fullPath, byte[] bytes, JsonDocument document) = await LoadDocumentAsync(path, cancellationToken).ConfigureAwait(false);
        using (document)
        {
            JsonElement root = document.RootElement;
            ValidateProperties(root,
                ["schemaId", "schemaVersion", "input", "historicalDataStore", "researchStore", "outputDirectory", "researchMode", "trainingWindow", "forecastOriginSession", "evaluationAsOfUtc", "directionalAccuracyTiePolicy", "acceptQualityWarnings"],
                "replay configuration",
                ["importMetadata", "chart"]);
            ValidateSchema(root, "aetherion.a2v.replay-config.v1");
            string baseDirectory = Path.GetDirectoryName(fullPath)!;
            JsonElement input = GetObject(root, "input");
            string mode = GetString(input, "mode");
            A2VReplayInputMode inputMode;
            string? historicalImportId = null;
            string? csvPath = null;
            string? sourcePath = null;
            string? providerId = null;
            string? formatId = null;
            string? formatVersion = null;
            MarketDataInstrumentMapping? instrumentMapping = null;
            string? conversionCalendarIdentifier = null;
            string? conversionCalendarVersion = null;
            MarketDataCompletionPolicy? completionPolicy = null;
            DateTimeOffset? sourceRetrievedAtUtc = null;
            string? sourceRetrievalEvidenceDescription = null;

            switch (mode)
            {
                case "existingImport":
                    inputMode = A2VReplayInputMode.ExistingImport;
                    ValidateProperties(input, ["mode", "historicalImportId"], "existingImport input");
                    historicalImportId = GetString(input, "historicalImportId");
                    break;
                case "canonicalCsv":
                    inputMode = A2VReplayInputMode.CanonicalCsv;
                    ValidateProperties(input, ["mode", "csvPath"], "canonicalCsv input");
                    csvPath = ResolvePath(baseDirectory, GetString(input, "csvPath"));
                    break;
                case "providerSource":
                    inputMode = A2VReplayInputMode.ProviderSource;
                    ValidateProperties(input,
                        ["mode", "sourcePath", "providerId", "formatId", "formatVersion", "instrumentMapping", "calendar", "completionPolicy", "sourceRetrievedAtUtc", "sourceRetrievalEvidenceDescription"],
                        "providerSource input");
                    sourcePath = ResolvePath(baseDirectory, GetString(input, "sourcePath"));
                    providerId = GetString(input, "providerId");
                    formatId = GetString(input, "formatId");
                    formatVersion = GetString(input, "formatVersion");
                    instrumentMapping = ParseInstrumentMapping(GetObject(input, "instrumentMapping"));
                    JsonElement providerCalendar = GetObject(input, "calendar");
                    ValidateProperties(providerCalendar, ["identifier", "version"], "provider calendar");
                    conversionCalendarIdentifier = GetString(providerCalendar, "identifier");
                    conversionCalendarVersion = GetString(providerCalendar, "version");
                    completionPolicy = ParseCompletionPolicy(GetObject(input, "completionPolicy"));
                    sourceRetrievedAtUtc = GetNullableUtcTimestamp(input, "sourceRetrievedAtUtc");
                    sourceRetrievalEvidenceDescription = GetNullableString(input, "sourceRetrievalEvidenceDescription");
                    break;
                default:
                    throw new A2VConfigurationException("input.mode must be existingImport, canonicalCsv, or providerSource.");
            }

            bool hasImportMetadata = root.TryGetProperty("importMetadata", out JsonElement importMetadataElement);
            A2VImportMetadata? importMetadata = hasImportMetadata ? ParseImportMetadata(importMetadataElement) : null;
            if ((inputMode == A2VReplayInputMode.ExistingImport) == hasImportMetadata)
            {
                throw new A2VConfigurationException(inputMode == A2VReplayInputMode.ExistingImport
                    ? "existingImport input must not include importMetadata; the verified import is authoritative."
                    : "canonicalCsv and providerSource inputs require complete importMetadata.");
            }

            if (inputMode == A2VReplayInputMode.CanonicalCsv
                && (string.IsNullOrWhiteSpace(importMetadata!.SourceIdentifier)
                    || string.IsNullOrWhiteSpace(importMetadata.SourceFormatVersion)))
            {
                throw new A2VConfigurationException("canonicalCsv importMetadata requires explicit sourceIdentifier and sourceFormatVersion provenance.");
            }

            HistoricalResearchMode researchMode = ParseEnum<HistoricalResearchMode>(root, "researchMode");
            DateTimeOffset? evaluationAsOfUtc = GetNullableUtcTimestamp(root, "evaluationAsOfUtc");
            if (researchMode == HistoricalResearchMode.StrictPointInTime && !evaluationAsOfUtc.HasValue)
            {
                throw new A2VConfigurationException("StrictPointInTime requires evaluationAsOfUtc; retrospective configurations must use null.");
            }

            if (researchMode == HistoricalResearchMode.Retrospective && evaluationAsOfUtc.HasValue)
            {
                throw new A2VConfigurationException("Retrospective mode must not specify evaluationAsOfUtc.");
            }

            JsonElement training = GetObject(root, "trainingWindow");
            ValidateProperties(training, ["mode", "minimumObservationCount", "maximumLookbackTradingSessions", "missingSessionBehavior"], "trainingWindow");
            TrainingWindowSpecification trainingWindow;
            try
            {
                trainingWindow = new TrainingWindowSpecification(
                    ParseEnum<TrainingWindowMode>(training, "mode"),
                    GetInt32(training, "minimumObservationCount"),
                    GetNullableInt32(training, "maximumLookbackTradingSessions"),
                    ParseEnum<MissingSessionBehavior>(training, "missingSessionBehavior"));
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                throw new A2VConfigurationException("trainingWindow is invalid.", exception);
            }

            DateOnly? origin = GetNullableDate(root, "forecastOriginSession");
            DirectionalAccuracyTiePolicy tiePolicy = ParseEnum<DirectionalAccuracyTiePolicy>(root, "directionalAccuracyTiePolicy");
            bool acceptWarnings = GetBoolean(root, "acceptQualityWarnings");
            JsonElement? chart = root.TryGetProperty("chart", out JsonElement chartElement) ? chartElement : null;
            if (chart.HasValue)
            {
                ValidateProperties(chart.Value, [], "chart", ["width", "height", "historicalOverviewObservationCount", "forecastDetailObservationCount"]);
            }

            int width = GetOptionalInt32(chart, "width", Aetherion.Visualization.ForecastReplayChartOptions.DefaultWidth);
            int height = GetOptionalInt32(chart, "height", Aetherion.Visualization.ForecastReplayChartOptions.DefaultHeight);
            int overviewCount = GetOptionalInt32(chart, "historicalOverviewObservationCount", 90);
            int detailCount = GetOptionalInt32(chart, "forecastDetailObservationCount", 10);
            try
            {
                _ = new Aetherion.Visualization.ForecastReplayChartOptions(width, height, historicalDisplayObservationCount: overviewCount);
                _ = new Aetherion.Visualization.ForecastReplayChartOptions(width, height, view: Aetherion.Visualization.ForecastReplayChartView.ForecastDetail, historicalDisplayObservationCount: detailCount);
            }

            catch (ArgumentException exception)
            {
                throw new A2VConfigurationException("Chart dimensions or observation counts are unsupported.", exception);
            }

            return new A2VReplayConfiguration(
                fullPath,
                bytes,
                inputMode,
                ResolvePath(baseDirectory, GetString(root, "historicalDataStore")),
                ResolvePath(baseDirectory, GetString(root, "researchStore")),
                ResolvePath(baseDirectory, GetString(root, "outputDirectory")),
                historicalImportId,
                csvPath,
                sourcePath,
                providerId,
                formatId,
                formatVersion,
                instrumentMapping,
                conversionCalendarIdentifier,
                conversionCalendarVersion,
                completionPolicy,
                sourceRetrievedAtUtc,
                sourceRetrievalEvidenceDescription,
                importMetadata,
                researchMode,
                trainingWindow,
                origin,
                evaluationAsOfUtc,
                tiePolicy,
                acceptWarnings,
                width,
                height,
                overviewCount,
                detailCount);
        }
    }

    private static A2VImportMetadata ParseImportMetadata(JsonElement element)
    {
        ValidateProperties(element,
            ["datasetIdentifier", "instrument", "sourceIdentifier", "sourceFormatVersion", "declaredMarket", "declaredTimeZoneId", "priceAdjustmentPolicy", "volumeAdjustmentPolicy", "providerRevisionIdentifier", "providerAdjustmentMethodology", "providerVolumeAdjustmentMethodology", "sourceRetrievedAtUtc", "availabilityPolicy", "calendarIdentifier", "calendarVersion", "missingSessionPolicy", "duplicateSessionPolicy", "invalidRowPolicy", "importAdjustedCloseColumn", "importAvailabilityColumn", "importProviderRevisionColumn", "closeEqualsAdjustedCloseDeclared", "exceptionalCalendarClosures"],
            "importMetadata");
        JsonElement instrumentElement = GetObject(element, "instrument");
        ValidateProperties(instrumentElement, ["instrumentId", "symbol", "exchange", "currency", "assetType"], "importMetadata.instrument");
        Instrument instrument;
        try
        {
            instrument = new Instrument(
                GetString(instrumentElement, "instrumentId"),
                GetString(instrumentElement, "symbol"),
                GetString(instrumentElement, "exchange"),
                GetString(instrumentElement, "currency"),
                ParseEnum<AssetType>(instrumentElement, "assetType"));
        }
        catch (ArgumentException exception)
        {
            throw new A2VConfigurationException("importMetadata.instrument is invalid.", exception);
        }

        JsonElement closures = GetArray(element, "exceptionalCalendarClosures");
        List<DateOnly> exceptionalClosures = [];
        foreach (JsonElement value in closures.EnumerateArray())
        {
            if (value.ValueKind != JsonValueKind.String
                || !DateOnly.TryParseExact(value.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
            {
                throw new A2VConfigurationException("exceptionalCalendarClosures must contain yyyy-MM-dd dates.");
            }

            exceptionalClosures.Add(date);
        }

        try
        {
            return new A2VImportMetadata(
                GetString(element, "datasetIdentifier"),
                instrument,
                GetNullableString(element, "sourceIdentifier"),
                GetNullableString(element, "sourceFormatVersion"),
                GetNullableString(element, "declaredMarket"),
                GetNullableString(element, "declaredTimeZoneId"),
                ParseEnum<PriceAdjustmentPolicy>(element, "priceAdjustmentPolicy"),
                ParseEnum<HistoricalVolumeAdjustmentPolicy>(element, "volumeAdjustmentPolicy"),
                GetNullableString(element, "providerRevisionIdentifier"),
                GetNullableString(element, "providerAdjustmentMethodology"),
                GetNullableString(element, "providerVolumeAdjustmentMethodology"),
                GetNullableUtcTimestamp(element, "sourceRetrievedAtUtc"),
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
                exceptionalClosures);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            throw new A2VConfigurationException("importMetadata is invalid.", exception);
        }
    }

    private static MarketDataInstrumentMapping ParseInstrumentMapping(JsonElement element)
    {
        ValidateProperties(element, ["sourceInstrumentIdentifier", "instrument", "exchangeNameMappings", "timeZoneMappings"], "instrumentMapping");
        JsonElement instrumentElement = GetObject(element, "instrument");
        ValidateProperties(instrumentElement, ["instrumentId", "symbol", "exchange", "currency", "assetType"], "instrumentMapping.instrument");
        Instrument instrument = new(
            GetString(instrumentElement, "instrumentId"),
            GetString(instrumentElement, "symbol"),
            GetString(instrumentElement, "exchange"),
            GetString(instrumentElement, "currency"),
            ParseEnum<AssetType>(instrumentElement, "assetType"));
        return new MarketDataInstrumentMapping(
            GetString(element, "sourceInstrumentIdentifier"),
            instrument,
            ParseStringMappings(GetObject(element, "exchangeNameMappings")),
            ParseStringMappings(GetObject(element, "timeZoneMappings")));
    }

    private static IEnumerable<KeyValuePair<string, string>> ParseStringMappings(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new A2VConfigurationException("Mapping values must be JSON objects of strings.");
        }

        List<KeyValuePair<string, string>> values = [];
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(property.Value.GetString()))
            {
                throw new A2VConfigurationException($"Mapping '{property.Name}' must have a nonempty string value.");
            }

            values.Add(new KeyValuePair<string, string>(property.Name, property.Value.GetString()!));
        }

        return values;
    }

    private static MarketDataCompletionPolicy ParseCompletionPolicy(JsonElement element)
    {
        ValidateProperties(element, ["kind", "lastCompletedSessionDate"], "completionPolicy");
        string kind = GetString(element, "kind");
        DateOnly? date = GetNullableDate(element, "lastCompletedSessionDate");
        return kind switch
        {
            "lastCompletedSessionDate" when date.HasValue => MarketDataCompletionPolicy.ThroughLastCompletedSession(date.Value),
            "excludeLastObservation" when !date.HasValue => MarketDataCompletionPolicy.ExcludeLastObservation(),
            _ => throw new A2VConfigurationException("completionPolicy requires kind lastCompletedSessionDate with a date, or excludeLastObservation with a null date.")
        };
    }

    private static async Task<(string FullPath, byte[] Bytes, JsonDocument Document)> LoadDocumentAsync(string path, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new A2VConfigurationException("Configuration path is required.");
        }

        string fullPath = Path.GetFullPath(path);
        byte[] bytes = await ReadBoundedFileAsync(fullPath, MaximumConfigurationBytes, cancellationToken).ConfigureAwait(false);
        string text;
        try
        {
            text = StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException exception)
        {
            throw new A2VConfigurationException("Configuration must be strict UTF-8 JSON.", exception);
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
            throw new A2VConfigurationException("Configuration is malformed JSON.", exception);
        }

        try
        {
            ValidateNoDuplicateProperties(document.RootElement);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new A2VConfigurationException("Configuration root must be a JSON object.");
            }

            return (fullPath, bytes, document);
        }
        catch
        {
            document.Dispose();
            throw;
        }
    }

    internal static async Task<byte[]> ReadBoundedFileAsync(string path, int maximumBytes, CancellationToken cancellationToken)
    {
        FileInfo source = new(path);
        if (!source.Exists)
        {
            throw new FileNotFoundException("Configured local input file does not exist.", path);
        }

        if (source.Length > maximumBytes)
        {
            throw new A2VConfigurationException($"Input file exceeds the {maximumBytes}-byte limit.");
        }

        await using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using MemoryStream content = new((int)Math.Min(stream.Length, maximumBytes));
        byte[] buffer = new byte[81920];
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            if (content.Length + read > maximumBytes)
            {
                content.SetLength(0);
                throw new A2VConfigurationException($"Input file grew beyond the {maximumBytes}-byte limit while being read.");
            }

            content.Write(buffer, 0, read);
        }

        return content.ToArray();
    }

    private static void ValidateSchema(JsonElement root, string schemaId)
    {
        if (GetString(root, "schemaId") != schemaId || GetInt32(root, "schemaVersion") != 1)
        {
            throw new A2VConfigurationException($"Configuration must use supported schema '{schemaId}' version 1.");
        }
    }

    private static void ValidateProperties(JsonElement element, string[] required, string description, string[]? optional = null)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new A2VConfigurationException($"{description} must be a JSON object.");
        }

        HashSet<string> requiredSet = new(required, StringComparer.Ordinal);
        HashSet<string> allowed = new(required, StringComparer.Ordinal);
        if (optional is not null)
        {
            allowed.UnionWith(optional);
        }

        HashSet<string> present = new(StringComparer.Ordinal);
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (!allowed.Contains(property.Name) || !present.Add(property.Name))
            {
                throw new A2VConfigurationException($"{description} contains unknown or duplicate property '{property.Name}'.");
            }
        }

        if (!requiredSet.IsSubsetOf(present))
        {
            string missing = required.First(name => !present.Contains(name));
            throw new A2VConfigurationException($"{description} is missing required property '{missing}'.");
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
                    throw new A2VConfigurationException($"Configuration repeats JSON property '{property.Name}'.");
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

    private static JsonElement GetObject(JsonElement parent, string name)
    {
        JsonElement element = GetRequired(parent, name);
        return element.ValueKind == JsonValueKind.Object
            ? element
            : throw new A2VConfigurationException($"'{name}' must be an object.");
    }

    private static JsonElement GetArray(JsonElement parent, string name)
    {
        JsonElement element = GetRequired(parent, name);
        return element.ValueKind == JsonValueKind.Array
            ? element
            : throw new A2VConfigurationException($"'{name}' must be an array.");
    }

    private static string GetString(JsonElement parent, string name)
    {
        JsonElement element = GetRequired(parent, name);
        return element.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(element.GetString())
            ? element.GetString()!.Trim()
            : throw new A2VConfigurationException($"'{name}' must be a nonempty string.");
    }

    private static string? GetNullableString(JsonElement parent, string name)
    {
        JsonElement element = GetRequired(parent, name);
        if (element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return element.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(element.GetString())
            ? element.GetString()!.Trim()
            : throw new A2VConfigurationException($"'{name}' must be null or a nonempty string.");
    }

    private static int GetInt32(JsonElement parent, string name) =>
        GetRequired(parent, name).ValueKind == JsonValueKind.Number
            && GetRequired(parent, name).TryGetInt32(out int value)
            ? value
            : throw new A2VConfigurationException($"'{name}' must be a 32-bit integer.");

    private static int? GetNullableInt32(JsonElement parent, string name)
    {
        JsonElement element = GetRequired(parent, name);
        if (element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out int value)
            ? value
            : throw new A2VConfigurationException($"'{name}' must be null or a 32-bit integer.");
    }

    private static int GetOptionalInt32(JsonElement? parent, string name, int defaultValue)
    {
        if (!parent.HasValue || !parent.Value.TryGetProperty(name, out JsonElement element))
        {
            return defaultValue;
        }

        return element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out int value)
            ? value
            : throw new A2VConfigurationException($"'chart.{name}' must be an integer.");
    }

    private static bool GetBoolean(JsonElement parent, string name)
    {
        JsonElement element = GetRequired(parent, name);
        return element.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? element.GetBoolean()
            : throw new A2VConfigurationException($"'{name}' must be a boolean.");
    }

    private static DateOnly? GetNullableDate(JsonElement parent, string name)
    {
        JsonElement element = GetRequired(parent, name);
        if (element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return element.ValueKind == JsonValueKind.String
            && DateOnly.TryParseExact(element.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date)
                ? date
                : throw new A2VConfigurationException($"'{name}' must be null or a yyyy-MM-dd date.");
    }

    private static DateTimeOffset? GetNullableUtcTimestamp(JsonElement parent, string name)
    {
        JsonElement element = GetRequired(parent, name);
        if (element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return element.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParseExact(element.GetString(), UtcTimestampFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset timestamp)
            && timestamp.Offset == TimeSpan.Zero
                ? timestamp
                : throw new A2VConfigurationException($"'{name}' must be null or an ISO UTC timestamp ending in Z.");
    }

    private static T ParseEnum<T>(JsonElement parent, string name) where T : struct, Enum
    {
        string value = GetString(parent, name);
        string? match = Enum.GetNames<T>().FirstOrDefault(candidate => string.Equals(candidate, value, StringComparison.OrdinalIgnoreCase));
        return match is not null && Enum.TryParse(match, out T parsed)
            ? parsed
            : throw new A2VConfigurationException($"'{name}' contains unsupported {typeof(T).Name} value '{value}'.");
    }

    private static string ResolvePath(string baseDirectory, string path) =>
        Path.GetFullPath(Path.IsPathFullyQualified(path) ? path : Path.Combine(baseDirectory, path));

    private static JsonElement GetRequired(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out JsonElement value)
            ? value
            : throw new A2VConfigurationException($"Configuration is missing '{name}'.");
}

internal sealed class A2VConfigurationException(string message, Exception? innerException = null)
    : Exception(message, innerException);