using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Historical;
using Aetherion.MarketData.Validation;

namespace Aetherion.MarketData.Conversion;

public sealed class YahooFinanceChartJsonConverter : IMarketDataConverter
{
    public const string ProviderId = "yahoo-finance";
    public const string FormatId = "yahoo-chart-json";
    public const string FormatVersion = "1";
    public const string ConverterIdentifier = "aetherion.marketdata.yahoo-chart-json";
    public const string ConverterVersion = "1.0.0";
    public const string CsvSchemaIdentifier = "aetherion.marketdata.historical-csv.v1";
    public const int MaximumInputBytes = CsvHistoricalMarketDataImporter.MaximumSourceBytes;
    public const int MaximumOutputBytes = CsvHistoricalMarketDataImporter.MaximumSourceBytes;
    public const int MaximumJsonDepth = 32;
    public const int MaximumRows = 250_000;
    public const int MaximumDiagnostics = 1_000;
    private const int MaximumNumericTokenCharacters = 128;
    private const int MaximumMetadataValueCharacters = 256;
    private const string CsvHeader = "Date,Open,High,Low,Close,AdjustedClose,Volume\n";
    private const string ProviderAdjustmentMethodology =
        "Yahoo chart adjclose series used as supplied; provider methodology, revision history, and historical vintage are not independently verified.";
    private static readonly UTF8Encoding StrictUtf8Encoding = new(false, true);

    private readonly TimeProvider timeProvider;

    public YahooFinanceChartJsonConverter(TimeProvider? timeProvider = null)
    {
        this.timeProvider = timeProvider ?? TimeProvider.System;
        Descriptor = new MarketDataProviderDescriptor(
            ProviderId,
            "Yahoo Finance",
            [new MarketDataFormatDescriptor(FormatId, FormatVersion, ["1d"]) ]);
    }

    public MarketDataProviderDescriptor Descriptor { get; }

    public MarketDataConversionResult Convert(MarketDataConversionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        DateTimeOffset executedAtUtc = timeProvider.GetUtcNow().ToUniversalTime();
        ReadOnlyMemory<byte> sourceContent = request.SourceContent;
        string? sourceSha256 = null;
        DiagnosticCollector diagnostics = new(MaximumDiagnostics);
        ImmutableArray<MarketDataMetadataEntry> sourceMetadata = [];
        string? effectiveTimeZoneId = null;
        MarketDataInstrumentMappingSummary mappingSummary = request.InstrumentMapping.ToSummary(null);
        int sourceTimestampCount = 0;
        int excludedObservationCount = 0;

        try
        {
            if (!string.Equals(request.ProviderId, ProviderId, StringComparison.Ordinal)
                || !string.Equals(request.FormatId, FormatId, StringComparison.Ordinal))
            {
                throw new ConversionFailureException(
                    "conversion.provider_or_format_mismatch",
                    $"This converter supports only '{ProviderId}/{FormatId}'.");
            }

            if (request.SourceContentLength > MaximumInputBytes)
            {
                throw new ConversionFailureException(
                    "conversion.input_too_large",
                    $"Source exceeds the {MaximumInputBytes}-byte input limit.");
            }

            sourceSha256 = Hash(sourceContent.Span);

            string json;
            try
            {
                json = StrictUtf8Encoding.GetString(sourceContent.Span);
            }
            catch (DecoderFallbackException)
            {
                throw new ConversionFailureException("conversion.invalid_utf8", "Input is not valid UTF-8.");
            }

            if (json.Length > 0 && json[0] == '\uFEFF')
            {
                json = json[1..];
            }

            using JsonDocument document = ParseJson(json);
            string? duplicatePath = FindDuplicateProperty(document.RootElement, "$", cancellationToken);
            if (duplicatePath is not null)
            {
                throw new ConversionFailureException(
                    "conversion.duplicate_json_property",
                    $"JSON contains duplicate property '{duplicatePath}'.");
            }

            JsonElement result = ReadSingleResult(document.RootElement);
            YahooMetadata metadata = ReadMetadata(result);
            sourceMetadata = metadata.ToEntries();
            ValidateInstrumentMetadata(metadata, request.InstrumentMapping);
            effectiveTimeZoneId = ResolveTimeZone(metadata.ExchangeTimeZoneName, request.InstrumentMapping);
            mappingSummary = request.InstrumentMapping.ToSummary(effectiveTimeZoneId);
            TimeZoneInfo timeZone = FindTimeZone(effectiveTimeZoneId);

            JsonElement timestampElement = GetRequiredProperty(result, "timestamp", "yahoo.timestamp_missing");
            JsonElement.ArrayEnumerator timestampEnumerator = GetRequiredArray(timestampElement, "yahoo.timestamp_invalid").EnumerateArray();
            JsonElement[] timestampValues = timestampEnumerator.ToArray();
            sourceTimestampCount = timestampValues.Length;
            if (sourceTimestampCount == 0)
            {
                throw new ConversionFailureException("yahoo.timestamp_empty", "The timestamp array must contain at least one observation.");
            }

            if (sourceTimestampCount > MaximumRows)
            {
                throw new ConversionFailureException(
                    "conversion.row_limit_exceeded",
                    $"Source has {sourceTimestampCount} rows; the maximum is {MaximumRows}.");
            }

            DateOnly[] sessionDates = ReadSessionDates(timestampValues, timeZone, diagnostics, cancellationToken);
            QuoteArrays quoteArrays = ReadQuoteArrays(result, sourceTimestampCount);
            excludedObservationCount = ApplyCompletionPolicy(sessionDates, request.CompletionPolicy, diagnostics);

            StringBuilder csv = new(CsvHeader);
            int outputByteCount = Encoding.UTF8.GetByteCount(CsvHeader);
            int includedObservationCount = 0;
            int blankValueCount = 0;
            if (quoteArrays.AdjustedClose is null)
            {
                diagnostics.Add(
                    "yahoo.adjusted_close_array_missing",
                    MarketDataDiagnosticSeverity.Warning,
                    "Yahoo did not supply an adjusted-close array; blank AdjustedClose cells are preserved and import readiness will determine suitability.");
            }

            for (int index = 0; index < sourceTimestampCount; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (IsExcluded(index, sessionDates[index], sourceTimestampCount, request.CompletionPolicy))
                {
                    continue;
                }

                string open = ReadValue(quoteArrays.Open[index], "open", index, sessionDates[index], diagnostics, ref blankValueCount);
                string high = ReadValue(quoteArrays.High[index], "high", index, sessionDates[index], diagnostics, ref blankValueCount);
                string low = ReadValue(quoteArrays.Low[index], "low", index, sessionDates[index], diagnostics, ref blankValueCount);
                string close = ReadValue(quoteArrays.Close[index], "close", index, sessionDates[index], diagnostics, ref blankValueCount);
                string volume = ReadValue(quoteArrays.Volume[index], "volume", index, sessionDates[index], diagnostics, ref blankValueCount);
                string adjustedClose = quoteArrays.AdjustedClose is null
                    ? string.Empty
                    : ReadValue(quoteArrays.AdjustedClose[index], "adjclose", index, sessionDates[index], diagnostics, ref blankValueCount);
                if (quoteArrays.AdjustedClose is null)
                {
                    blankValueCount++;
                }

                string row = string.Join(
                    ',',
                    sessionDates[index].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    open,
                    high,
                    low,
                    close,
                    adjustedClose,
                    volume);
                int rowByteCount = Encoding.UTF8.GetByteCount(row) + 1;
                if (outputByteCount + rowByteCount > MaximumOutputBytes)
                {
                    throw new ConversionFailureException(
                        "conversion.output_too_large",
                        $"Generated CSV would exceed the {MaximumOutputBytes}-byte A1.7.1 import limit.",
                        index,
                        sessionDates[index]);
                }

                csv.Append(row).Append('\n');
                outputByteCount += rowByteCount;
                includedObservationCount++;
            }

            if (includedObservationCount == 0)
            {
                throw new ConversionFailureException(
                    "conversion.no_included_observations",
                    "Completion policy excluded every observation; no importable CSV can be produced.");
            }

            byte[] csvBytes = StrictUtf8Encoding.GetBytes(csv.ToString());
            string csvSha256 = Hash(csvBytes);
            PriceAdjustmentPolicy adjustmentPolicy = quoteArrays.AdjustedClose is null
                ? PriceAdjustmentPolicy.Unknown
                : PriceAdjustmentPolicy.ProviderDefined;
            MarketDataConversionReport report = CreateReport(
                request,
                sourceSha256,
                csvSha256,
                executedAtUtc,
                sourceMetadata,
                mappingSummary,
                sourceTimestampCount,
                includedObservationCount,
                excludedObservationCount,
                blankValueCount,
                diagnostics,
                adjustmentPolicy,
                quoteArrays.AdjustedClose is null ? null : ProviderAdjustmentMethodology);
            return MarketDataConversionResult.CreateSuccess(ImmutableArray.CreateRange(csvBytes), report);
        }
        catch (ConversionFailureException exception)
        {
            diagnostics.Add(
                exception.Code,
                MarketDataDiagnosticSeverity.Error,
                exception.Message,
                exception.SourceArrayIndex,
                exception.SessionDate);
            MarketDataConversionReport report = CreateReport(
                request,
                sourceSha256,
                null,
                executedAtUtc,
                sourceMetadata,
                mappingSummary,
                sourceTimestampCount,
                0,
                excludedObservationCount,
                0,
                diagnostics,
                PriceAdjustmentPolicy.Unknown,
                null);
            return MarketDataConversionResult.CreateFailure(report, exception.Code, diagnostics.LastMessage!);
        }
        catch (JsonException exception)
        {
            const string code = "conversion.malformed_json";
            diagnostics.Add(code, MarketDataDiagnosticSeverity.Error, "Input is malformed JSON: " + ShortMessage(exception.Message));
            MarketDataConversionReport report = CreateReport(
                request,
                sourceSha256,
                null,
                executedAtUtc,
                sourceMetadata,
                mappingSummary,
                sourceTimestampCount,
                0,
                excludedObservationCount,
                0,
                diagnostics,
                PriceAdjustmentPolicy.Unknown,
                null);
            return MarketDataConversionResult.CreateFailure(report, code, diagnostics.LastMessage!);
        }
    }

    private static JsonDocument ParseJson(string json)
    {
        try
        {
            return JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = MaximumJsonDepth });
        }
        catch (JsonException exception)
        {
            throw new JsonException(ShortMessage(exception.Message), exception);
        }
    }

    private static string? FindDuplicateProperty(JsonElement element, string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (element.ValueKind == JsonValueKind.Object)
        {
            HashSet<string> properties = new(StringComparer.Ordinal);
            foreach (JsonProperty property in element.EnumerateObject())
            {
                string propertyPath = path + "." + property.Name;
                if (!properties.Add(property.Name))
                {
                    return propertyPath;
                }

                string? nested = FindDuplicateProperty(property.Value, propertyPath, cancellationToken);
                if (nested is not null)
                {
                    return nested;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            int index = 0;
            foreach (JsonElement item in element.EnumerateArray())
            {
                string? nested = FindDuplicateProperty(item, $"{path}[{index}]", cancellationToken);
                if (nested is not null)
                {
                    return nested;
                }

                index++;
            }
        }

        return null;
    }

    private static JsonElement ReadSingleResult(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("chart", out JsonElement chart)
            || chart.ValueKind != JsonValueKind.Object)
        {
            throw new ConversionFailureException("yahoo.chart_missing", "Input must contain a chart object.");
        }

        if (!chart.TryGetProperty("error", out JsonElement providerError))
        {
            throw new ConversionFailureException("yahoo.chart_error_field_missing", "Yahoo chart response is missing chart.error.");
        }

        if (providerError.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined)
        {
            throw new ConversionFailureException("yahoo.provider_error", "Yahoo chart response contains a provider error: " + ShortMessage(providerError.GetRawText()));
        }

        if (!chart.TryGetProperty("result", out JsonElement results) || results.ValueKind != JsonValueKind.Array)
        {
            throw new ConversionFailureException("yahoo.result_missing", "Yahoo chart response must contain chart.result as an array.");
        }

        if (results.GetArrayLength() == 0)
        {
            throw new ConversionFailureException("yahoo.result_empty", "Yahoo chart response contains no results.");
        }

        if (results.GetArrayLength() != 1)
        {
            throw new ConversionFailureException("yahoo.multiple_results_unsupported", "Only a single Yahoo instrument result is supported.");
        }

        JsonElement result = results[0];
        if (result.ValueKind != JsonValueKind.Object)
        {
            throw new ConversionFailureException("yahoo.result_invalid", "The single chart result must be an object.");
        }

        return result;
    }

    private static YahooMetadata ReadMetadata(JsonElement result)
    {
        JsonElement meta = GetRequiredProperty(result, "meta", "yahoo.metadata_missing");
        if (meta.ValueKind != JsonValueKind.Object)
        {
            throw new ConversionFailureException("yahoo.metadata_invalid", "Yahoo result meta must be an object.");
        }

        return new YahooMetadata(
            ReadRequiredString(meta, "symbol"),
            ReadRequiredString(meta, "instrumentType"),
            ReadRequiredString(meta, "exchangeName"),
            ReadOptionalString(meta, "fullExchangeName"),
            ReadRequiredString(meta, "exchangeTimezoneName"),
            ReadRequiredString(meta, "currency"),
            ReadRequiredString(meta, "dataGranularity"));
    }

    private static void ValidateInstrumentMetadata(YahooMetadata metadata, MarketDataInstrumentMapping mapping)
    {
        if (!string.Equals(metadata.Symbol, mapping.SourceInstrumentIdentifier, StringComparison.OrdinalIgnoreCase))
        {
            throw new ConversionFailureException(
                "yahoo.instrument_mapping_mismatch",
                $"Yahoo symbol '{metadata.Symbol}' does not match the explicitly mapped source symbol '{mapping.SourceInstrumentIdentifier}'.");
        }

        AssetType sourceAssetType = metadata.InstrumentType.ToUpperInvariant() switch
        {
            "EQUITY" => AssetType.Equity,
            "ETF" => AssetType.Etf,
            _ => throw new ConversionFailureException("yahoo.instrument_type_unsupported", $"Yahoo instrument type '{metadata.InstrumentType}' is not supported.")
        };
        if (sourceAssetType != mapping.Instrument.AssetType)
        {
            throw new ConversionFailureException(
                "yahoo.instrument_type_mismatch",
                $"Yahoo instrument type '{metadata.InstrumentType}' does not match the mapped Aetherion asset type '{mapping.Instrument.AssetType}'.");
        }

        if (!string.Equals(metadata.Currency, mapping.Instrument.Currency, StringComparison.OrdinalIgnoreCase))
        {
            throw new ConversionFailureException(
                "yahoo.currency_mismatch",
                $"Yahoo currency '{metadata.Currency}' does not match the mapped Aetherion currency '{mapping.Instrument.Currency}'.");
        }

        List<string> exchangeNames = [metadata.ExchangeName];
        if (metadata.FullExchangeName is not null)
        {
            exchangeNames.Add(metadata.FullExchangeName);
        }

        List<string> mappedExchanges = [];
        foreach (string exchangeName in exchangeNames)
        {
            if (!mapping.ExchangeNameMappings.TryGetValue(exchangeName, out string? mappedExchange))
            {
                throw new ConversionFailureException(
                    "yahoo.exchange_mapping_missing",
                    $"Yahoo exchange name '{exchangeName}' has no explicit Aetherion exchange mapping.");
            }

            if (!string.Equals(mappedExchange, mapping.Instrument.Exchange, StringComparison.OrdinalIgnoreCase))
            {
                throw new ConversionFailureException(
                    "yahoo.exchange_mapping_mismatch",
                    $"Yahoo exchange name '{exchangeName}' maps to '{mappedExchange}', not the instrument exchange '{mapping.Instrument.Exchange}'.");
            }

            mappedExchanges.Add(mappedExchange);
        }

        if (mappedExchanges.Distinct(StringComparer.OrdinalIgnoreCase).Count() != 1)
        {
            throw new ConversionFailureException("yahoo.exchange_metadata_inconsistent", "Yahoo exchange metadata maps to inconsistent Aetherion exchanges.");
        }

        if (!string.Equals(metadata.DataGranularity, "1d", StringComparison.OrdinalIgnoreCase))
        {
            throw new ConversionFailureException(
                "yahoo.interval_unsupported",
                $"Yahoo data granularity '{metadata.DataGranularity}' is unsupported; only daily '1d' data is accepted.");
        }
    }

    private static string ResolveTimeZone(string sourceTimeZoneId, MarketDataInstrumentMapping mapping) =>
        mapping.TimeZoneMappings.TryGetValue(sourceTimeZoneId, out string? mappedTimeZoneId)
            ? mappedTimeZoneId
            : sourceTimeZoneId;

    private static TimeZoneInfo FindTimeZone(string timeZoneId)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException exception)
        {
            throw new ConversionFailureException("yahoo.timezone_unsupported", $"Exchange time zone '{timeZoneId}' is not available on this system.", innerException: exception);
        }
        catch (InvalidTimeZoneException exception)
        {
            throw new ConversionFailureException("yahoo.timezone_invalid", $"Exchange time zone '{timeZoneId}' has invalid rules.", innerException: exception);
        }
    }

    private static QuoteArrays ReadQuoteArrays(JsonElement result, int expectedLength)
    {
        JsonElement indicators = GetRequiredProperty(result, "indicators", "yahoo.indicators_missing");
        if (indicators.ValueKind != JsonValueKind.Object)
        {
            throw new ConversionFailureException("yahoo.indicators_invalid", "Yahoo result indicators must be an object.");
        }

        JsonElement quoteElements = GetRequiredArray(
            GetRequiredProperty(indicators, "quote", "yahoo.quote_missing"),
            "yahoo.quote_invalid");
        if (quoteElements.GetArrayLength() != 1)
        {
            throw new ConversionFailureException("yahoo.multiple_quotes_unsupported", "Only one quote indicator object is supported.");
        }

        JsonElement quote = quoteElements[0];
        if (quote.ValueKind != JsonValueKind.Object)
        {
            throw new ConversionFailureException("yahoo.quote_invalid", "The quote indicator must be an object.");
        }

        JsonElement[] open = ReadAlignedArray(quote, "open", expectedLength);
        JsonElement[] high = ReadAlignedArray(quote, "high", expectedLength);
        JsonElement[] low = ReadAlignedArray(quote, "low", expectedLength);
        JsonElement[] close = ReadAlignedArray(quote, "close", expectedLength);
        JsonElement[] volume = ReadAlignedArray(quote, "volume", expectedLength);
        JsonElement[]? adjustedClose = null;
        if (indicators.TryGetProperty("adjclose", out JsonElement adjustedCloseElements))
        {
            adjustedCloseElements = GetRequiredArray(adjustedCloseElements, "yahoo.adjusted_close_invalid");
            if (adjustedCloseElements.GetArrayLength() != 1)
            {
                throw new ConversionFailureException("yahoo.multiple_adjusted_close_unsupported", "Only one adjusted-close indicator object is supported.");
            }

            JsonElement adjustedCloseObject = adjustedCloseElements[0];
            if (adjustedCloseObject.ValueKind != JsonValueKind.Object)
            {
                throw new ConversionFailureException("yahoo.adjusted_close_invalid", "The adjusted-close indicator must be an object.");
            }

            adjustedClose = ReadAlignedArray(adjustedCloseObject, "adjclose", expectedLength);
        }
        return new QuoteArrays(open, high, low, close, volume, adjustedClose);
    }

    private static JsonElement[] ReadAlignedArray(JsonElement parent, string propertyName, int expectedLength)
    {
        JsonElement array = GetRequiredArray(
            GetRequiredProperty(parent, propertyName, "yahoo.required_array_missing"),
            "yahoo.required_array_invalid");
        if (array.GetArrayLength() != expectedLength)
        {
            throw new ConversionFailureException(
                "yahoo.array_length_mismatch",
                $"Array '{propertyName}' has {array.GetArrayLength()} values; timestamp array has {expectedLength}.");
        }

        return array.EnumerateArray().ToArray();
    }

    private static DateOnly[] ReadSessionDates(
        JsonElement[] timestamps,
        TimeZoneInfo timeZone,
        DiagnosticCollector diagnostics,
        CancellationToken cancellationToken)
    {
        DateOnly[] sessionDates = new DateOnly[timestamps.Length];
        Dictionary<DateOnly, int> firstIndicesByDate = [];
        long previousTimestamp = long.MinValue;
        for (int index = 0; index < timestamps.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            JsonElement timestampElement = timestamps[index];
            if (timestampElement.ValueKind != JsonValueKind.Number || !timestampElement.TryGetInt64(out long timestamp))
            {
                throw new ConversionFailureException(
                    "yahoo.timestamp_invalid",
                    "Timestamp must be a non-null signed 64-bit Unix-seconds integer.",
                    index);
            }

            if (index > 0 && timestamp < previousTimestamp)
            {
                throw new ConversionFailureException(
                    "yahoo.timestamp_out_of_order",
                    $"Source timestamp at index {index} is earlier than the preceding timestamp; source order is not normalized.",
                    index);
            }

            previousTimestamp = timestamp;
            DateTimeOffset utcTimestamp;
            try
            {
                utcTimestamp = DateTimeOffset.FromUnixTimeSeconds(timestamp);
            }
            catch (ArgumentOutOfRangeException exception)
            {
                throw new ConversionFailureException(
                    "yahoo.timestamp_out_of_range",
                    "Timestamp cannot be represented as a .NET date.",
                    index,
                    innerException: exception);
            }

            DateTime localDateTime;
            try
            {
                localDateTime = TimeZoneInfo.ConvertTime(utcTimestamp, timeZone).DateTime;
            }
            catch (ArgumentException exception)
            {
                throw new ConversionFailureException(
                    "yahoo.timestamp_timezone_conversion_failed",
                    "Timestamp cannot be converted using the declared exchange time zone.",
                    index,
                    innerException: exception);
            }

            DateOnly sessionDate = DateOnly.FromDateTime(localDateTime);
            sessionDates[index] = sessionDate;
            if (firstIndicesByDate.TryGetValue(sessionDate, out int firstIndex))
            {
                diagnostics.Add(
                    "yahoo.duplicate_session_date",
                    MarketDataDiagnosticSeverity.Warning,
                    $"Source index {index} has the same exchange-local trading date as source index {firstIndex}; the A1.7.1 duplicate-session policy remains authoritative.",
                    index,
                    sessionDate);
            }
            else
            {
                firstIndicesByDate.Add(sessionDate, index);
            }
        }

        return sessionDates;
    }

    private static int ApplyCompletionPolicy(
        DateOnly[] sessionDates,
        MarketDataCompletionPolicy policy,
        DiagnosticCollector diagnostics)
    {
        diagnostics.Add(
            "yahoo.completion_policy_user_declared",
            MarketDataDiagnosticSeverity.Information,
            "Terminal-session completion policy is user-declared and is not independent evidence that included observations are complete.");
        int excluded = 0;
        for (int index = 0; index < sessionDates.Length; index++)
        {
            if (!IsExcluded(index, sessionDates[index], sessionDates.Length, policy))
            {
                continue;
            }

            excluded++;
            string code = policy.Kind == MarketDataCompletionPolicyKind.LastCompletedSessionDate
                ? "yahoo.after_declared_last_completed_session"
                : "yahoo.terminal_observation_excluded";
            string message = policy.Kind == MarketDataCompletionPolicyKind.LastCompletedSessionDate
                ? $"Observation is after the declared last completed session {policy.LastCompletedSessionDate:yyyy-MM-dd}; it is excluded."
                : "The explicitly selected terminal observation is excluded; this does not verify completion of the preceding observation.";
            diagnostics.Add(code, MarketDataDiagnosticSeverity.Information, message, index, sessionDates[index]);
        }

        return excluded;
    }

    private static bool IsExcluded(int index, DateOnly sessionDate, int count, MarketDataCompletionPolicy policy) =>
        policy.Kind switch
        {
            MarketDataCompletionPolicyKind.LastCompletedSessionDate => sessionDate > policy.LastCompletedSessionDate!.Value,
            MarketDataCompletionPolicyKind.ExcludeLastObservation => index == count - 1,
            _ => throw new ArgumentOutOfRangeException(nameof(policy))
        };

    private static string ReadValue(
        JsonElement element,
        string fieldName,
        int sourceIndex,
        DateOnly sessionDate,
        DiagnosticCollector diagnostics,
        ref int blankValueCount)
    {
        if (element.ValueKind == JsonValueKind.Null)
        {
            blankValueCount++;
            diagnostics.Add(
                "yahoo.observation_value_missing",
                MarketDataDiagnosticSeverity.Warning,
                $"Source value '{fieldName}' is null; the aligned CSV field is blank.",
                sourceIndex,
                sessionDate);
            return string.Empty;
        }

        if (element.ValueKind != JsonValueKind.Number)
        {
            throw new ConversionFailureException(
                "yahoo.observation_value_invalid",
                $"Source value '{fieldName}' must be a JSON number or null.",
                sourceIndex,
                sessionDate);
        }

        if (!TryParseExactDecimal(element.GetRawText(), out decimal value, out string errorCode))
        {
            throw new ConversionFailureException(
                errorCode,
                $"Source value '{fieldName}' at index {sourceIndex} cannot be represented exactly as a .NET decimal.",
                sourceIndex,
                sessionDate);
        }

        return value.ToString("0.############################", CultureInfo.InvariantCulture);
    }

    private static bool TryParseExactDecimal(string raw, out decimal value, out string errorCode)
    {
        value = default;
        errorCode = "yahoo.numeric_precision_unsupported";
        if (raw.Length == 0 || raw.Length > MaximumNumericTokenCharacters)
        {
            errorCode = "yahoo.numeric_token_too_long";
            return false;
        }

        int exponentIndex = raw.IndexOfAny(['e', 'E']);
        string mantissa = exponentIndex < 0 ? raw : raw[..exponentIndex];
        int exponent = 0;
        if (exponentIndex >= 0
            && (!int.TryParse(raw[(exponentIndex + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent)
                || exponent is < -1_000 or > 1_000))
        {
            errorCode = "yahoo.numeric_range_unsupported";
            return false;
        }

        bool negative = mantissa.Length > 0 && mantissa[0] == '-';
        if (negative)
        {
            mantissa = mantissa[1..];
        }

        int decimalPoint = mantissa.IndexOf('.');
        int fractionalDigits = decimalPoint < 0 ? 0 : mantissa.Length - decimalPoint - 1;
        string digits = decimalPoint < 0 ? mantissa : string.Concat(mantissa.AsSpan(0, decimalPoint), mantissa.AsSpan(decimalPoint + 1));
        if (digits.Length == 0)
        {
            return false;
        }

        int firstNonZero = 0;
        while (firstNonZero < digits.Length && digits[firstNonZero] == '0')
        {
            firstNonZero++;
        }

        if (firstNonZero == digits.Length)
        {
            value = decimal.Zero;
            return true;
        }

        digits = digits[firstNonZero..];
        int scale = fractionalDigits - exponent;
        if (scale < 0)
        {
            if (digits.Length - scale > 29)
            {
                errorCode = "yahoo.numeric_range_unsupported";
                return false;
            }

            digits += new string('0', -scale);
            scale = 0;
        }

        BigInteger coefficient = BigInteger.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);
        while (scale > 0 && coefficient % 10 == 0)
        {
            coefficient /= 10;
            scale--;
        }

        if (scale > 28)
        {
            errorCode = "yahoo.numeric_precision_unsupported";
            return false;
        }

        BigInteger maximumCoefficient = (BigInteger.One << 96) - BigInteger.One;
        if (coefficient > maximumCoefficient)
        {
            errorCode = "yahoo.numeric_range_unsupported";
            return false;
        }

        BigInteger mask = uint.MaxValue;
        int low = (int)(uint)(coefficient & mask);
        int middle = (int)(uint)((coefficient >> 32) & mask);
        int high = (int)(uint)((coefficient >> 64) & mask);
        value = new decimal(low, middle, high, negative, (byte)scale);
        return true;
    }

    private static JsonElement GetRequiredProperty(JsonElement parent, string name, string errorCode)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(name, out JsonElement property))
        {
            throw new ConversionFailureException(errorCode, $"Required Yahoo JSON property '{name}' is missing.");
        }

        return property;
    }

    private static JsonElement GetRequiredArray(JsonElement element, string errorCode) =>
        element.ValueKind == JsonValueKind.Array
            ? element
            : throw new ConversionFailureException(errorCode, "Expected a JSON array in the Yahoo chart response.");

    private static string ReadRequiredString(JsonElement parent, string name)
    {
        JsonElement property = GetRequiredProperty(parent, name, "yahoo.metadata_field_missing");
        if (property.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(property.GetString()))
        {
            throw new ConversionFailureException("yahoo.metadata_field_invalid", $"Yahoo metadata '{name}' must be a nonempty string.");
        }

        string value = property.GetString()!.Trim();
        if (value.Length > MaximumMetadataValueCharacters || value.Any(char.IsControl))
        {
            throw new ConversionFailureException(
                "yahoo.metadata_field_invalid",
                $"Yahoo metadata '{name}' must be at most {MaximumMetadataValueCharacters} characters and contain no control characters.");
        }

        return value;
    }

    private static string? ReadOptionalString(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out JsonElement property) || property.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (property.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(property.GetString()))
        {
            throw new ConversionFailureException("yahoo.metadata_field_invalid", $"Yahoo metadata '{name}' must be null or a nonempty string.");
        }

        string value = property.GetString()!.Trim();
        if (value.Length > MaximumMetadataValueCharacters || value.Any(char.IsControl))
        {
            throw new ConversionFailureException(
                "yahoo.metadata_field_invalid",
                $"Yahoo metadata '{name}' must be at most {MaximumMetadataValueCharacters} characters and contain no control characters.");
        }

        return value;
    }

    private static MarketDataConversionReport CreateReport(
        MarketDataConversionRequest request,
        string? sourceSha256,
        string? convertedCsvSha256,
        DateTimeOffset executedAtUtc,
        ImmutableArray<MarketDataMetadataEntry> sourceMetadata,
        MarketDataInstrumentMappingSummary mappingSummary,
        int sourceTimestampCount,
        int includedObservationCount,
        int excludedObservationCount,
        int blankValueCount,
        DiagnosticCollector diagnostics,
        PriceAdjustmentPolicy adjustmentPolicy,
        string? adjustmentMethodology) =>
        new(
            "aetherion.marketdata.conversion-report.v1",
            1,
            ProviderId,
            FormatId,
            FormatVersion,
            ConverterIdentifier,
            ConverterVersion,
            CsvSchemaIdentifier,
            request.SourceFilename,
            sourceSha256,
            convertedCsvSha256,
            request.CalendarIdentifier,
            request.CalendarVersion,
            sourceMetadata,
            mappingSummary,
            new MarketDataCompletionPolicySummary(
                request.CompletionPolicy.Kind,
                request.CompletionPolicy.LastCompletedSessionDate,
                "User-declared completion rule only; not independent evidence of observation availability or completeness."),
            sourceTimestampCount,
            includedObservationCount,
            excludedObservationCount,
            blankValueCount,
            diagnostics.TotalCount,
            diagnostics.Truncated,
            diagnostics.Items.ToImmutableArray(),
            adjustmentPolicy,
            adjustmentMethodology,
            HistoricalVolumeAdjustmentPolicy.Unknown,
            HistoricalAvailabilityPolicy.UnknownHistoricalAvailability,
            false,
            request.SourceRetrievedAtUtc,
            request.SourceRetrievalEvidenceDescription,
            false,
            executedAtUtc);

    private static string Hash(ReadOnlySpan<byte> content) => System.Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
    private static string ShortMessage(string message) => message.Length <= 180 ? message : message[..180];

    private sealed record QuoteArrays(
        JsonElement[] Open,
        JsonElement[] High,
        JsonElement[] Low,
        JsonElement[] Close,
        JsonElement[] Volume,
        JsonElement[]? AdjustedClose);

    private sealed record YahooMetadata(
        string Symbol,
        string InstrumentType,
        string ExchangeName,
        string? FullExchangeName,
        string ExchangeTimeZoneName,
        string Currency,
        string DataGranularity)
    {
        public ImmutableArray<MarketDataMetadataEntry> ToEntries() =>
        [
            new("symbol", Symbol),
            new("instrumentType", InstrumentType),
            new("exchangeName", ExchangeName),
            new("fullExchangeName", FullExchangeName),
            new("exchangeTimezoneName", ExchangeTimeZoneName),
            new("currency", Currency),
            new("dataGranularity", DataGranularity)
        ];
    }

    private sealed class DiagnosticCollector(int maximumCount)
    {
        private readonly List<MarketDataConversionDiagnostic> items = [];

        public int TotalCount { get; private set; }

        public bool Truncated { get; private set; }

        public IReadOnlyList<MarketDataConversionDiagnostic> Items => items;

        public string? LastMessage { get; private set; }

        public void Add(
            string code,
            MarketDataDiagnosticSeverity severity,
            string message,
            int? sourceArrayIndex = null,
            DateOnly? sessionDate = null)
        {
            TotalCount++;
            MarketDataConversionDiagnostic diagnostic = new(code, severity, message, sourceArrayIndex, sessionDate);
            LastMessage = diagnostic.Message;
            if (items.Count < maximumCount)
            {
                items.Add(diagnostic);
                return;
            }

            Truncated = true;
            if (severity == MarketDataDiagnosticSeverity.Error)
            {
                for (int index = items.Count - 1; index >= 0; index--)
                {
                    if (items[index].Severity != MarketDataDiagnosticSeverity.Error)
                    {
                        items[index] = diagnostic;
                        break;
                    }
                }
            }
        }
    }

    private sealed class ConversionFailureException(
        string code,
        string message,
        int? sourceArrayIndex = null,
        DateOnly? sessionDate = null,
        Exception? innerException = null) : Exception(message, innerException)
    {
        public string Code { get; } = code;

        public int? SourceArrayIndex { get; } = sourceArrayIndex;

        public DateOnly? SessionDate { get; } = sessionDate;
    }
}
