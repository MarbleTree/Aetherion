using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Conversion;
using Aetherion.MarketData.Historical;
using Aetherion.MarketData.Validation;

namespace Aetherion.UnitTests;

public sealed class YahooFinanceChartJsonConverterTests
{
    private static readonly Instrument Spy = new("US:NASDAQ:SPY", "SPY", "NASDAQ", "USD", AssetType.Etf);
    private static readonly DateOnly LastSession = new(2024, 1, 10);

    [Fact]
    public void Convert_ProducesDeterministicA1CsvAndExactSourceAndOutputHashes()
    {
        string json = CreateJson();
        MarketDataConversionResult result = ConvertJson(json);
        byte[] sourceBytes = Encoding.UTF8.GetBytes(json);
        byte[] csvBytes = result.CsvContent.ToArray();

        Assert.True(result.Succeeded);
        Assert.Null(result.FailureCode);
        Assert.Equal(
            "Date,Open,High,Low,Close,AdjustedClose,Volume\n"
            + "2024-01-08,100,102,99,101,101,1000\n"
            + "2024-01-09,101,103,100,102,102,1100\n"
            + "2024-01-10,102,104,101,103,103,1200\n",
            Encoding.UTF8.GetString(csvBytes));
        Assert.False(csvBytes.Length >= 3 && csvBytes[0] == 0xEF && csvBytes[1] == 0xBB && csvBytes[2] == 0xBF);
        Assert.Equal(Hash(sourceBytes), result.Report.SourceSha256);
        Assert.Equal(Hash(csvBytes), result.Report.ConvertedCsvSha256);
        Assert.Equal(3, result.Report.SourceTimestampCount);
        Assert.Equal(3, result.Report.IncludedObservationCount);
        Assert.Equal(0, result.Report.ExcludedObservationCount);
        Assert.Equal(HistoricalAvailabilityPolicy.UnknownHistoricalAvailability, result.Report.AvailabilityPolicy);
        Assert.False(result.Report.ProviderRevisionInformationAvailable);
        Assert.Null(result.Report.SourceRetrievedAtUtc);
        Assert.Equal(PriceAdjustmentPolicy.ProviderDefined, result.Report.PriceAdjustmentPolicy);
        Assert.Equal("NASDAQ", result.Report.InstrumentMapping.Exchange);
        Assert.Equal("America/New_York", result.Report.InstrumentMapping.EffectiveTimeZoneId);
    }

    [Fact]
    public void Convert_UsesExchangeLocalDateAcrossDaylightSavingTransition()
    {
        string json = CreateJson(
            timestamps: string.Join(',', Unix("2024-03-08T15:00:00Z"), Unix("2024-03-11T14:00:00Z")),
            open: "1,2",
            high: "2,3",
            low: "0,1",
            close: "1,2",
            volume: "10,20",
            adjustedClose: "1,2");

        MarketDataConversionResult result = ConvertJson(json, MarketDataCompletionPolicy.ThroughLastCompletedSession(new DateOnly(2024, 3, 11)));

        Assert.True(result.Succeeded);
        string[] rows = Encoding.UTF8.GetString(result.CsvContent.AsSpan()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("2024-03-08", rows[1].Split(',')[0]);
        Assert.Equal("2024-03-11", rows[2].Split(',')[0]);
    }

    [Fact]
    public void Convert_PreservesOriginalArrayIndexWhenAnObservationValueIsNull()
    {
        MarketDataConversionResult result = ConvertJson(CreateJson(open: "100,null,102"));

        Assert.True(result.Succeeded);
        string[] rows = Encoding.UTF8.GetString(result.CsvContent.AsSpan()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("2024-01-09,,103,100,102,102,1100", rows[2]);
        MarketDataConversionDiagnostic diagnostic = Assert.Single(
            result.Report.Diagnostics,
            item => item.Code == "yahoo.observation_value_missing" && item.SourceArrayIndex == 1);
        Assert.Equal(new DateOnly(2024, 1, 9), diagnostic.SessionDate);
        Assert.Equal(1, result.Report.BlankValueCount);
    }

    [Fact]
    public void Convert_PreservesNullVolumeAtItsOriginalIndex()
    {
        MarketDataConversionResult result = ConvertJson(CreateJson(volume: "1000,null,1200"));

        Assert.True(result.Succeeded);
        string[] rows = Encoding.UTF8.GetString(result.CsvContent.AsSpan()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("2024-01-09,101,103,100,102,102,", rows[2]);
        Assert.Contains(result.Report.Diagnostics, item =>
            item.Code == "yahoo.observation_value_missing" && item.SourceArrayIndex == 1 && item.Message.Contains("volume", StringComparison.Ordinal));
    }

    [Fact]
    public void Convert_RejectsOutOfOrderTimestampsBeforeExcludingTerminalObservation()
    {
        string json = CreateJson(timestamps: string.Join(',', Unix("2024-01-09T15:00:00Z"), Unix("2024-01-08T15:00:00Z")));

        MarketDataConversionResult result = ConvertJson(json, MarketDataCompletionPolicy.ExcludeLastObservation());

        Assert.False(result.Succeeded);
        Assert.Equal("yahoo.timestamp_out_of_order", result.FailureCode);
        Assert.Empty(result.CsvContent);
        Assert.Contains(result.Report.Diagnostics, item => item.Code == result.FailureCode && item.SourceArrayIndex == 1);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"not-a-timestamp\"")]
    [InlineData("9223372036854775807")]
    public void Convert_RejectsInvalidOrUnrepresentableTimestampWithSourceIndex(string timestamp)
    {
        string json = CreateJson(timestamps: timestamp);

        MarketDataConversionResult result = ConvertJson(json, MarketDataCompletionPolicy.ExcludeLastObservation());

        Assert.False(result.Succeeded);
        Assert.Empty(result.CsvContent);
        Assert.Equal(0, Assert.Single(result.Report.Diagnostics, item => item.Severity == MarketDataDiagnosticSeverity.Error).SourceArrayIndex);
    }

    [Fact]
    public void Convert_RejectsInvalidUtf8AndMalformedJsonWithoutCsv()
    {
        MarketDataConversionResult invalidUtf8 = ConvertBytes([0xFF, 0xFE]);
        MarketDataConversionResult malformed = ConvertBytes(Encoding.UTF8.GetBytes("{\"chart\":"));

        Assert.False(invalidUtf8.Succeeded);
        Assert.Equal("conversion.invalid_utf8", invalidUtf8.FailureCode);
        Assert.Empty(invalidUtf8.CsvContent);
        Assert.False(malformed.Succeeded);
        Assert.Equal("conversion.malformed_json", malformed.FailureCode);
        Assert.Empty(malformed.CsvContent);
        MarketDataConversionDiagnostic malformedDiagnostic = Assert.Single(malformed.Report.Diagnostics);
        Assert.DoesNotContain(malformedDiagnostic.Message, char.IsControl);
        Assert.InRange(malformedDiagnostic.Message.Length, 1, MarketDataConversionDiagnostic.MaximumMessageCharacters);
    }

    [Fact]
    public void Convert_RejectsDuplicatePropertiesAtAnyJsonDepth()
    {
        string json = CreateJson().Replace("\"symbol\":\"SPY\"", "\"symbol\":\"SPY\",\"symbol\":\"SPY\"", StringComparison.Ordinal);

        MarketDataConversionResult result = ConvertJson(json);

        Assert.False(result.Succeeded);
        Assert.Equal("conversion.duplicate_json_property", result.FailureCode);
        Assert.Empty(result.CsvContent);
    }

    [Fact]
    public void Convert_SanitizesDuplicatePropertyNamesContainingEscapedControlCharacters()
    {
        string json = CreateJson().Replace(
            "\"symbol\":\"SPY\"",
            "\"sym\\nbol\":\"SPY\",\"sym\\nbol\":\"SPY\"",
            StringComparison.Ordinal);

        MarketDataConversionResult result = ConvertJson(json);

        Assert.False(result.Succeeded);
        Assert.Equal("conversion.duplicate_json_property", result.FailureCode);
        MarketDataConversionDiagnostic diagnostic = Assert.Single(result.Report.Diagnostics, item => item.Code == result.FailureCode);
        Assert.DoesNotContain(diagnostic.Message, char.IsControl);
        Assert.Contains("sym bol", diagnostic.Message, StringComparison.Ordinal);
        Assert.Empty(result.CsvContent);
    }

    [Fact]
    public void Convert_RejectsJsonBeyondConfiguredDepth()
    {
        string deepJson = new string('[', YahooFinanceChartJsonConverter.MaximumJsonDepth + 1)
            + "0"
            + new string(']', YahooFinanceChartJsonConverter.MaximumJsonDepth + 1);

        MarketDataConversionResult result = ConvertJson(deepJson);

        Assert.False(result.Succeeded);
        Assert.Equal("conversion.malformed_json", result.FailureCode);
        Assert.Empty(result.CsvContent);
    }

    [Fact]
    public void Convert_ReportsProviderErrorAndRejectsMissingOrMultipleResults()
    {
        MarketDataConversionResult providerError = ConvertJson(CreateJson(providerError: "unauthorized"));
        MarketDataConversionResult noResult = ConvertJson(CreateJson(resultCount: 0));
        MarketDataConversionResult multipleResults = ConvertJson(CreateJson(resultCount: 2));

        Assert.Equal("yahoo.provider_error", providerError.FailureCode);
        Assert.Equal("yahoo.result_empty", noResult.FailureCode);
        Assert.Equal("yahoo.multiple_results_unsupported", multipleResults.FailureCode);
        Assert.Empty(providerError.CsvContent);
        Assert.Empty(noResult.CsvContent);
        Assert.Empty(multipleResults.CsvContent);
    }

    [Fact]
    public void Convert_SanitizesPrettyPrintedProviderErrorDiagnostics()
    {
        string json = "{\n  \"chart\": {\n    \"result\": [],\n    \"error\": {\n      \"code\": \"unauthorized\"\n    }\n  }\n}";

        MarketDataConversionResult result = ConvertBytes(Encoding.UTF8.GetBytes(json));

        Assert.False(result.Succeeded);
        Assert.Equal("yahoo.provider_error", result.FailureCode);
        MarketDataConversionDiagnostic diagnostic = Assert.Single(result.Report.Diagnostics);
        Assert.DoesNotContain(diagnostic.Message, char.IsControl);
        Assert.DoesNotContain(result.FailureMessage!, char.IsControl);
        Assert.InRange(diagnostic.Message.Length, 1, MarketDataConversionDiagnostic.MaximumMessageCharacters);
        Assert.Empty(result.CsvContent);
    }

    [Fact]
    public void Convert_BoundsOversizedSourceDerivedDiagnosticText()
    {
        string json = "{\"chart\":{\"result\":[],\"error\":{\"description\":\"" + new string('x', 10_000) + "\"}}}";

        MarketDataConversionResult result = ConvertBytes(Encoding.UTF8.GetBytes(json));

        Assert.Equal("yahoo.provider_error", result.FailureCode);
        Assert.InRange(result.FailureMessage!.Length, 1, MarketDataConversionDiagnostic.MaximumMessageCharacters);
        Assert.All(result.Report.Diagnostics, diagnostic =>
        {
            Assert.InRange(diagnostic.Message.Length, 1, MarketDataConversionDiagnostic.MaximumMessageCharacters);
            Assert.DoesNotContain(diagnostic.Message, char.IsControl);
        });
        Assert.Empty(result.CsvContent);
    }

    [Theory]
    [InlineData("1m")]
    [InlineData("5d")]
    public void Convert_RejectsUnsupportedGranularity(string granularity)
    {
        MarketDataConversionResult result = ConvertJson(CreateJson(granularity: granularity));

        Assert.False(result.Succeeded);
        Assert.Equal("yahoo.interval_unsupported", result.FailureCode);
    }

    [Fact]
    public void Convert_RejectsArrayLengthMismatchBeforeProducingCsv()
    {
        MarketDataConversionResult result = ConvertJson(CreateJson(volume: "1,2"));

        Assert.False(result.Succeeded);
        Assert.Equal("yahoo.array_length_mismatch", result.FailureCode);
        Assert.Empty(result.CsvContent);
    }

    [Fact]
    public void Convert_MissingAdjustedCloseProducesAlignedBlanksAndUnknownAdjustmentSemantics()
    {
        MarketDataConversionResult result = ConvertJson(CreateJson(adjustedClose: null));

        Assert.True(result.Succeeded);
        string[] rows = Encoding.UTF8.GetString(result.CsvContent.AsSpan()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("2024-01-08,100,102,99,101,,1000", rows[1]);
        Assert.Equal(PriceAdjustmentPolicy.Unknown, result.Report.PriceAdjustmentPolicy);
        Assert.Null(result.Report.ProviderAdjustmentMethodology);
        Assert.Equal(3, result.Report.BlankValueCount);
        Assert.Contains(result.Report.Diagnostics, item => item.Code == "yahoo.adjusted_close_array_missing");
    }

    [Fact]
    public void Convert_RejectsMissingTimestampArrayAndPreservesNoPartialOutput()
    {
        string json = CreateJson().Replace("\"timestamp\":[1704726000,1704812400,1704898800],", string.Empty, StringComparison.Ordinal);

        MarketDataConversionResult result = ConvertJson(json);

        Assert.False(result.Succeeded);
        Assert.Equal("yahoo.timestamp_missing", result.FailureCode);
        Assert.Empty(result.CsvContent);
    }

    [Fact]
    public void Convert_ReportsDuplicateExchangeLocalDatesWithoutSortingOrRemovingThem()
    {
        string json = CreateJson(
            timestamps: string.Join(',', Unix("2024-01-08T15:00:00Z"), Unix("2024-01-08T20:00:00Z")),
            open: "1,2",
            high: "2,3",
            low: "0,1",
            close: "1,2",
            volume: "10,20",
            adjustedClose: "1,2");

        MarketDataConversionResult result = ConvertJson(json, MarketDataCompletionPolicy.ThroughLastCompletedSession(new DateOnly(2024, 1, 8)));

        Assert.True(result.Succeeded);
        Assert.Equal(2, result.Report.IncludedObservationCount);
        Assert.Contains(result.Report.Diagnostics, item => item.Code == "yahoo.duplicate_session_date" && item.SourceArrayIndex == 1);
        Assert.Equal(2, Encoding.UTF8.GetString(result.CsvContent.AsSpan()).Split('\n', StringSplitOptions.RemoveEmptyEntries).Length - 1);
    }

    [Fact]
    public void Convert_AppliesLastCompletedDateAndTerminalExclusionWithExplicitDiagnostics()
    {
        MarketDataConversionResult byDate = ConvertJson(
            CreateJson(),
            MarketDataCompletionPolicy.ThroughLastCompletedSession(new DateOnly(2024, 1, 9)));
        MarketDataConversionResult byExclusion = ConvertJson(CreateJson(), MarketDataCompletionPolicy.ExcludeLastObservation());

        Assert.True(byDate.Succeeded);
        Assert.Equal(2, byDate.Report.IncludedObservationCount);
        Assert.Equal(1, byDate.Report.ExcludedObservationCount);
        Assert.Contains(byDate.Report.Diagnostics, item => item.Code == "yahoo.after_declared_last_completed_session" && item.SourceArrayIndex == 2);
        Assert.True(byExclusion.Succeeded);
        Assert.Equal(2, byExclusion.Report.IncludedObservationCount);
        Assert.Equal(1, byExclusion.Report.ExcludedObservationCount);
        Assert.Contains(byExclusion.Report.Diagnostics, item => item.Code == "yahoo.terminal_observation_excluded" && item.SourceArrayIndex == 2);
        Assert.Contains("not independent evidence", byExclusion.Report.CompletionPolicy.EvidenceLimitation, StringComparison.Ordinal);
    }

    [Fact]
    public void CompletionPolicy_RejectsConflictingOrMissingChoices()
    {
        Assert.Throws<ArgumentException>(() => new MarketDataCompletionPolicy(LastSession, excludeLastObservation: true));
        Assert.Throws<ArgumentException>(() => new MarketDataCompletionPolicy(null, excludeLastObservation: false));
        Assert.Throws<ArgumentException>(() => MarketDataCompletionPolicy.ThroughLastCompletedSession(default));
    }

    [Fact]
    public void Convert_RejectsUnmappedOrInconsistentInstrumentMetadata()
    {
        MarketDataConversionResult unmapped = ConvertJson(
            CreateJson(),
            mapping: CreateMapping([new KeyValuePair<string, string>("NMS", "NASDAQ")]));
        MarketDataConversionResult mismatch = ConvertJson(CreateJson(currency: "CAD"));

        Assert.Equal("yahoo.exchange_mapping_missing", unmapped.FailureCode);
        Assert.Equal("yahoo.currency_mismatch", mismatch.FailureCode);
        Assert.Empty(unmapped.CsvContent);
        Assert.Empty(mismatch.CsvContent);
    }

    [Fact]
    public void Convert_RejectsUnavailableExchangeTimeZoneInsteadOfFallingBack()
    {
        MarketDataConversionResult result = ConvertJson(CreateJson(timezone: "Unavailable/Zone"));

        Assert.False(result.Succeeded);
        Assert.Equal("yahoo.timezone_unsupported", result.FailureCode);
        Assert.Empty(result.CsvContent);
    }

    [Theory]
    [InlineData("1.2345678901234567890123456789", "1.2345678901234567890123456789")]
    [InlineData("1e-28", "0.0000000000000000000000000001")]
    [InlineData("1e+2", "100")]
    [InlineData("79228162514264337593543950335", "79228162514264337593543950335")]
    public void Convert_PreservesExactlyRepresentableDecimalValues(string value, string expected)
    {
        MarketDataConversionResult result = ConvertJson(CreateSingleValueJson(open: value));

        Assert.True(result.Succeeded);
        Assert.Equal(expected, Encoding.UTF8.GetString(result.CsvContent.AsSpan()).Split('\n')[1].Split(',')[1]);
    }

    [Theory]
    [InlineData("1.23456789012345678901234567891", "yahoo.numeric_precision_unsupported")]
    [InlineData("79228162514264337593543950336", "yahoo.numeric_range_unsupported")]
    [InlineData("1e-1001", "yahoo.numeric_range_unsupported")]
    public void Convert_RejectsNumericValuesThatCannotBeRepresentedExactly(string value, string expectedCode)
    {
        MarketDataConversionResult result = ConvertJson(CreateSingleValueJson(open: value));

        Assert.False(result.Succeeded);
        Assert.Equal(expectedCode, result.FailureCode);
        Assert.Empty(result.CsvContent);
    }

    [Fact]
    public void Convert_IsCultureIndependentAndUsesExactLfLineEndings()
    {
        string json = CreateSingleValueJson(open: "1234.5000");
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            MarketDataConversionResult result = ConvertJson(json);
            string csv = Encoding.UTF8.GetString(result.CsvContent.AsSpan());

            Assert.True(result.Succeeded);
            Assert.Contains("2024-01-08,1234.5,2,0,1,1,10\n", csv, StringComparison.Ordinal);
            Assert.DoesNotContain('\r', csv);
            Assert.EndsWith("\n", csv, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void Convert_ReportsEvidenceWithoutManufacturingAvailabilityOrRetrievalTime()
    {
        DateTimeOffset retrievedAt = new(2024, 1, 11, 12, 0, 0, TimeSpan.Zero);
        MarketDataConversionRequest request = CreateRequest(
            CreateJson(),
            MarketDataCompletionPolicy.ThroughLastCompletedSession(LastSession),
            sourceRetrievedAtUtc: retrievedAt,
            sourceRetrievalEvidenceDescription: "Acquisition log record REF-123");
        MarketDataConversionResult result = new YahooFinanceChartJsonConverter(new FixedTimeProvider(retrievedAt.AddHours(1))).Convert(request);

        Assert.True(result.Succeeded);
        Assert.Equal(retrievedAt, result.Report.SourceRetrievedAtUtc);
        Assert.Equal("Acquisition log record REF-123", result.Report.SourceRetrievalEvidenceDescription);
        Assert.False(result.Report.SourceRetrievalEvidenceIndependentlyVerified);
        Assert.Equal(HistoricalAvailabilityPolicy.UnknownHistoricalAvailability, result.Report.AvailabilityPolicy);
        Assert.Equal(retrievedAt.AddHours(1), result.Report.ConversionExecutedAtUtc);
    }

    [Fact]
    public void Request_RequiresIndependentEvidenceDescriptionWithSourceRetrievalTime()
    {
        DateTimeOffset retrievedAt = new(2024, 1, 11, 12, 0, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentException>(() => CreateRequest(
            CreateJson(),
            MarketDataCompletionPolicy.ThroughLastCompletedSession(LastSession),
            sourceRetrievedAtUtc: retrievedAt));
        Assert.Throws<ArgumentException>(() => CreateRequest(
            CreateJson(),
            MarketDataCompletionPolicy.ThroughLastCompletedSession(LastSession),
            sourceRetrievalEvidenceDescription: "Evidence without timestamp"));
    }

    [Fact]
    public void Convert_ReportSerializationIsStableForAnIdenticalOperationalTimestamp()
    {
        DateTimeOffset fixedTime = new(2024, 1, 11, 12, 0, 0, TimeSpan.Zero);
        YahooFinanceChartJsonConverter converter = new(new FixedTimeProvider(fixedTime));
        MarketDataConversionRequest request = CreateRequest(CreateJson(), MarketDataCompletionPolicy.ThroughLastCompletedSession(LastSession));

        MarketDataConversionResult first = converter.Convert(request);
        MarketDataConversionResult second = converter.Convert(request);
        byte[] firstReport = MarketDataConversionReportSerializer.Serialize(first.Report);
        byte[] secondReport = MarketDataConversionReportSerializer.Serialize(second.Report);

        Assert.Equal(first.CsvContent.ToArray(), second.CsvContent.ToArray());
        Assert.Equal(firstReport, secondReport);
        using JsonDocument document = JsonDocument.Parse(firstReport);
        Assert.Equal("aetherion.marketdata.conversion-report.v1", document.RootElement.GetProperty("schemaIdentifier").GetString());
    }

    [Fact]
    public void Convert_EnforcesInputAndRowLimitsWithoutCsv()
    {
        byte[] oversized = new byte[YahooFinanceChartJsonConverter.MaximumInputBytes + 1];
        MarketDataConversionRequest oversizedRequest = new(
            YahooFinanceChartJsonConverter.ProviderId,
            YahooFinanceChartJsonConverter.FormatId,
            "input.json",
            oversized,
            CreateMapping(),
            HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
            HistoricalImportCalendarResolver.UsEquityCalendarVersion,
            MarketDataCompletionPolicy.ThroughLastCompletedSession(LastSession));
        MarketDataConversionResult inputLimit = new YahooFinanceChartJsonConverter().Convert(oversizedRequest);
        string timestamps = string.Join(',', Enumerable.Repeat(Unix("2024-01-08T15:00:00Z").ToString(CultureInfo.InvariantCulture), YahooFinanceChartJsonConverter.MaximumRows + 1));
        MarketDataConversionResult rowLimit = ConvertJson(CreateJson(timestamps: timestamps));

        Assert.Equal(oversized.Length, oversizedRequest.SourceContentLength);
        Assert.True(oversizedRequest.SourceContent.IsEmpty);
        Assert.Equal("conversion.input_too_large", inputLimit.FailureCode);
        Assert.Empty(inputLimit.CsvContent);
        Assert.Null(inputLimit.Report.SourceSha256);
        Assert.Null(inputLimit.Report.ConvertedCsvSha256);
        Assert.Contains(inputLimit.Report.Diagnostics, item => item.Code == inputLimit.FailureCode && item.Severity == MarketDataDiagnosticSeverity.Error);
        using JsonDocument failureReport = JsonDocument.Parse(MarketDataConversionReportSerializer.Serialize(inputLimit.Report));
        Assert.Equal(JsonValueKind.Null, failureReport.RootElement.GetProperty("sourceSha256").ValueKind);
        Assert.Equal("conversion.row_limit_exceeded", rowLimit.FailureCode);
        Assert.Empty(rowLimit.CsvContent);
    }

    [Fact]
    public void Convert_EnforcesGeneratedCsvLimitWithoutPublishingPartialBytes()
    {
        const int rowCount = 100_000;
        string timestamp = Unix("2024-01-08T15:00:00Z").ToString(CultureInfo.InvariantCulture);
        string timestamps = string.Join(',', Enumerable.Repeat(timestamp, rowCount));
        string values = string.Join(',', Enumerable.Repeat("1e-28", rowCount));
        string json = CreateJson(timestamps, values, values, values, values, values, values);

        MarketDataConversionResult result = ConvertJson(json);

        Assert.False(result.Succeeded);
        Assert.Equal("conversion.output_too_large", result.FailureCode);
        Assert.Empty(result.CsvContent);
        Assert.Null(result.Report.ConvertedCsvSha256);
    }

    [Fact]
    public void Convert_BoundsDiagnosticsAndExplicitlyReportsTruncation()
    {
        const int rowCount = 200;
        string timestamps = string.Join(',', Enumerable.Repeat(Unix("2024-01-08T15:00:00Z").ToString(CultureInfo.InvariantCulture), rowCount));
        string nulls = string.Join(',', Enumerable.Repeat("null", rowCount));
        MarketDataConversionResult result = ConvertJson(CreateJson(timestamps, nulls, nulls, nulls, nulls, nulls, nulls));

        Assert.True(result.Succeeded);
        Assert.Equal(YahooFinanceChartJsonConverter.MaximumDiagnostics, result.Report.Diagnostics.Length);
        Assert.True(result.Report.DiagnosticsTruncated);
        Assert.True(result.Report.DiagnosticCount > result.Report.Diagnostics.Length);
    }

    [Fact]
    public void Convert_RetainsFatalDiagnosticWhenEarlierDiagnosticsReachLimit()
    {
        int rowCount = YahooFinanceChartJsonConverter.MaximumDiagnostics + 2;
        string timestamp = Unix("2024-01-08T15:00:00Z").ToString(CultureInfo.InvariantCulture);
        string timestamps = string.Join(',', Enumerable.Repeat(timestamp, rowCount));
        string open = string.Join(',', Enumerable.Repeat("1", rowCount - 1).Append("\"invalid\""));

        MarketDataConversionResult result = ConvertJson(CreateJson(
            timestamps: timestamps,
            open: open,
            high: string.Join(',', Enumerable.Repeat("2", rowCount)),
            low: string.Join(',', Enumerable.Repeat("0", rowCount)),
            close: string.Join(',', Enumerable.Repeat("1", rowCount)),
            volume: string.Join(',', Enumerable.Repeat("10", rowCount)),
            adjustedClose: string.Join(',', Enumerable.Repeat("1", rowCount))));

        Assert.False(result.Succeeded);
        Assert.Equal("yahoo.observation_value_invalid", result.FailureCode);
        Assert.True(result.Report.DiagnosticsTruncated);
        Assert.Equal(YahooFinanceChartJsonConverter.MaximumDiagnostics, result.Report.Diagnostics.Length);
        Assert.Contains(result.Report.Diagnostics, item =>
            item.Code == result.FailureCode
            && item.Severity == MarketDataDiagnosticSeverity.Error
            && item.SourceArrayIndex == rowCount - 1);
        Assert.Empty(result.CsvContent);
    }

    [Fact]
    public void Registry_ResolvesOnlyExplicitlyRegisteredProviderAndFormatPairs()
    {
        DescriptorOnlyConverter converter = new(" YaHoO-FiNaNcE ", " Yahoo-Chart-Json ");
        MarketDataConverterRegistry registry = new([converter]);

        Assert.Same(converter, registry.GetConverter("  YAHOO-FINANCE ", " YAHOO-CHART-JSON  "));
        Assert.Throws<MarketDataConverterNotFoundException>(() => registry.GetConverter("other", "json"));
        Assert.Throws<MarketDataConverterNotFoundException>(() => registry.GetConverter("yahoo-finance", "unknown-format"));
        Assert.Throws<ArgumentException>(() => new MarketDataConverterRegistry([converter, new YahooFinanceChartJsonConverter()]));
    }

    [Fact]
    public void Convert_PropagatesCancellation()
    {
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() => ConvertJson(CreateJson(), cancellationToken: cancellation.Token));
    }

    private static MarketDataConversionResult ConvertJson(
        string json,
        MarketDataCompletionPolicy? completionPolicy = null,
        MarketDataInstrumentMapping? mapping = null,
        CancellationToken cancellationToken = default) =>
        new YahooFinanceChartJsonConverter().Convert(
            CreateRequest(json, completionPolicy ?? MarketDataCompletionPolicy.ThroughLastCompletedSession(LastSession), mapping),
            cancellationToken);

    private static MarketDataConversionResult ConvertBytes(byte[] bytes) =>
        new YahooFinanceChartJsonConverter().Convert(
            new MarketDataConversionRequest(
                YahooFinanceChartJsonConverter.ProviderId,
                YahooFinanceChartJsonConverter.FormatId,
                "input.json",
                bytes,
                CreateMapping(),
                HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
                HistoricalImportCalendarResolver.UsEquityCalendarVersion,
                MarketDataCompletionPolicy.ThroughLastCompletedSession(LastSession)));

    private static MarketDataConversionRequest CreateRequest(
        string json,
        MarketDataCompletionPolicy completionPolicy,
        MarketDataInstrumentMapping? mapping = null,
        DateTimeOffset? sourceRetrievedAtUtc = null,
        string? sourceRetrievalEvidenceDescription = null) =>
        new(
            YahooFinanceChartJsonConverter.ProviderId,
            YahooFinanceChartJsonConverter.FormatId,
            "spy-chart.json",
            Encoding.UTF8.GetBytes(json),
            mapping ?? CreateMapping(),
            HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
            HistoricalImportCalendarResolver.UsEquityCalendarVersion,
            completionPolicy,
            sourceRetrievedAtUtc,
            sourceRetrievalEvidenceDescription);

    private static MarketDataInstrumentMapping CreateMapping(IEnumerable<KeyValuePair<string, string>>? exchangeMappings = null) =>
        new(
            "SPY",
            Spy,
            exchangeMappings ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["NMS"] = "NASDAQ",
                ["NasdaqGS"] = "NASDAQ"
            },
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["America/New_York"] = "America/New_York"
            });

    private static string CreateJson(
        string? timestamps = null,
        string open = "100,101,102",
        string high = "102,103,104",
        string low = "99,100,101",
        string close = "101,102,103",
        string volume = "1000,1100,1200",
        string? adjustedClose = "101,102,103",
        string granularity = "1d",
        string symbol = "SPY",
        string instrumentType = "ETF",
        string exchangeName = "NMS",
        string? fullExchangeName = "NasdaqGS",
        string timezone = "America/New_York",
        string currency = "USD",
        int resultCount = 1,
        string? providerError = null)
    {
        timestamps ??= string.Join(',', Unix("2024-01-08T15:00:00Z"), Unix("2024-01-09T15:00:00Z"), Unix("2024-01-10T15:00:00Z"));
        JsonArray results = [];
        for (int index = 0; index < resultCount; index++)
        {
            JsonObject metadata = new()
            {
                ["symbol"] = symbol,
                ["instrumentType"] = instrumentType,
                ["exchangeName"] = exchangeName,
                ["fullExchangeName"] = fullExchangeName,
                ["exchangeTimezoneName"] = timezone,
                ["currency"] = currency,
                ["dataGranularity"] = granularity
            };
            JsonObject quote = new()
            {
                ["open"] = ParseArray(open),
                ["high"] = ParseArray(high),
                ["low"] = ParseArray(low),
                ["close"] = ParseArray(close),
                ["volume"] = ParseArray(volume)
            };
            JsonObject indicators = new()
            {
                ["quote"] = new JsonArray(quote)
            };
            if (adjustedClose is not null)
            {
                indicators["adjclose"] = new JsonArray(new JsonObject { ["adjclose"] = ParseArray(adjustedClose) });
            }

            results.Add(new JsonObject
            {
                ["meta"] = metadata,
                ["timestamp"] = ParseArray(timestamps),
                ["indicators"] = indicators
            });
        }

        JsonObject chart = new()
        {
            ["result"] = results,
            ["error"] = providerError is null ? null : JsonValue.Create(providerError)
        };
        return new JsonObject { ["chart"] = chart }.ToJsonString();
    }

    private static string CreateSingleValueJson(string open) => CreateJson(
        timestamps: Unix("2024-01-08T15:00:00Z").ToString(CultureInfo.InvariantCulture),
        open: open,
        high: "2",
        low: "0",
        close: "1",
        volume: "10",
        adjustedClose: "1");

    private static JsonArray ParseArray(string values) => JsonNode.Parse("[" + values + "]")!.AsArray();

    private static long Unix(string value) => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture).ToUnixTimeSeconds();

    private static string Hash(ReadOnlySpan<byte> content) => Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class DescriptorOnlyConverter(string providerId, string formatId) : IMarketDataConverter
    {
        public MarketDataProviderDescriptor Descriptor { get; } = new(
            providerId,
            "Test converter",
            [new MarketDataFormatDescriptor(formatId, "1", ["1d"])]);

        public MarketDataConversionResult Convert(MarketDataConversionRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("This test converter only verifies registry descriptors.");
    }
}
