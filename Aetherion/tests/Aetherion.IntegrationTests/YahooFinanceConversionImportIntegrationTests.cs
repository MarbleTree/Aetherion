using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aetherion.Application.HistoricalData;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Conversion;
using Aetherion.MarketData.Historical;

namespace Aetherion.IntegrationTests;

public sealed class YahooFinanceConversionImportIntegrationTests
{
    private static readonly Instrument Instrument = new("US:NYSE:SYNTH", "SYNTH", "NYSE", "USD", AssetType.Etf);

    [Fact]
    public async Task ConvertedCsv_PassesThroughExistingA17ImportWorkflowAndPreservesFingerprintAndProvenance()
    {
        string directory = NewDirectory();
        try
        {
            MarketDataConversionResult converted = Convert(CreateYahooJson());
            Assert.True(converted.Succeeded);
            string csvPath = Path.Combine(directory, "converted.csv");
            await File.WriteAllBytesAsync(csvPath, converted.CsvContent.ToArray());
            await File.WriteAllBytesAsync(
                Path.Combine(directory, "conversion-report.json"),
                MarketDataConversionReportSerializer.Serialize(converted.Report));
            string configurationPath = await WriteImportConfigurationAsync(directory, PriceAdjustmentPolicy.ProviderDefined);

            HistoricalDatasetImportWorkflow workflow = new();
            HistoricalDatasetImportOutcome first = await workflow.ImportAsync(configurationPath, CancellationToken.None);
            HistoricalDatasetImportOutcome second = await workflow.ImportAsync(configurationPath, CancellationToken.None);
            HistoricalDatasetArtifactStore store = new(Path.Combine(directory, "store"));
            HistoricalDatasetStoredImport restored = await store.GetAsync(first.StoredImport.ImportId, CancellationToken.None);

            Assert.True(restored.Result.Succeeded);
            Assert.Equal(3, restored.Result.QualityReport.AcceptedRows);
            Assert.Equal(converted.Report.ConvertedCsvSha256, restored.Result.SourceSha256);
            Assert.Equal(Hash(converted.CsvContent.AsSpan()), restored.Result.SourceSha256);
            Assert.NotEqual(converted.Report.SourceSha256, restored.Result.SourceSha256);
            Assert.Equal(first.StoredImport.Result.ResearchFingerprint, second.StoredImport.Result.ResearchFingerprint);
            Assert.Equal("yahoo-finance", restored.Result.Specification.SourceIdentifier);
            Assert.Null(restored.Result.Specification.SourceRetrievedAtUtc);
            Assert.Equal(HistoricalAvailabilityPolicy.UnknownHistoricalAvailability, restored.Result.Specification.AvailabilityPolicy);
            Assert.Equal(PriceAdjustmentPolicy.ProviderDefined, restored.Result.Specification.PriceAdjustmentPolicy);
            Assert.All(restored.Result.Observations, item => Assert.Null(item.DataAvailableAtUtc));
            Assert.Equal("ProviderDefined", restored.Result.Specification.PriceAdjustmentPolicy.ToString());
            Assert.False(restored.Result.ReadinessAssessment.HistoricalEvidenceIndependentlyVerified);
            Assert.Equal(5, restored.ArtifactChecksums.Length);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task MissingAdjustedClose_RemainsMissingThroughExistingImporter()
    {
        string directory = NewDirectory();
        try
        {
            MarketDataConversionResult converted = Convert(CreateYahooJson(includeAdjustedClose: false));
            Assert.True(converted.Succeeded);
            await File.WriteAllBytesAsync(Path.Combine(directory, "converted.csv"), converted.CsvContent.ToArray());
            string configurationPath = await WriteImportConfigurationAsync(directory, PriceAdjustmentPolicy.Unknown);

            HistoricalDatasetImportOutcome outcome = await new HistoricalDatasetImportWorkflow()
                .ImportAsync(configurationPath, CancellationToken.None);

            Assert.True(outcome.StoredImport.Result.Succeeded);
            Assert.Equal(3, outcome.StoredImport.Result.QualityReport.MissingAdjustedCloseValues);
            Assert.All(outcome.StoredImport.Result.Observations, item =>
            {
                Assert.Null(item.ProviderAdjustedClose);
                Assert.Null(item.NormalizedAdjustedClose);
            });
            Assert.Equal(PriceAdjustmentPolicy.Unknown, outcome.StoredImport.Result.Specification.PriceAdjustmentPolicy);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task NullRequiredValue_ConvertsToAlignedBlankAndExistingImporterRejectsIt()
    {
        string directory = NewDirectory();
        try
        {
            MarketDataConversionResult converted = Convert(CreateYahooJson(open: "100,null,102"));
            Assert.True(converted.Succeeded);
            await File.WriteAllBytesAsync(Path.Combine(directory, "converted.csv"), converted.CsvContent.ToArray());
            string configurationPath = await WriteImportConfigurationAsync(directory, PriceAdjustmentPolicy.ProviderDefined);

            HistoricalDatasetImportOutcome outcome = await new HistoricalDatasetImportWorkflow()
                .ImportAsync(configurationPath, CancellationToken.None);
            HistoricalDatasetStoredImport restored = await new HistoricalDatasetArtifactStore(Path.Combine(directory, "store"))
                .GetAsync(outcome.StoredImport.ImportId, CancellationToken.None);

            Assert.False(restored.Result.Succeeded);
            Assert.Equal(HistoricalResearchReadinessStatus.ImportRejected, restored.Result.ReadinessAssessment.Status);
            Assert.Contains(restored.Result.QualityReport.Diagnostics, item => item.Code == "csv.required_value_missing");
            Assert.Equal(converted.Report.ConvertedCsvSha256, restored.Result.SourceSha256);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task DuplicateExchangeLocalDates_AreReportedByConverterAndRejectedByA17DefaultPolicy()
    {
        string directory = NewDirectory();
        try
        {
            string json = CreateYahooJson(
                timestamps: string.Join(',', Unix("2024-01-08T15:00:00Z"), Unix("2024-01-08T20:00:00Z"), Unix("2024-01-09T15:00:00Z")));
            MarketDataConversionResult converted = Convert(json);
            Assert.True(converted.Succeeded);
            Assert.Contains(converted.Report.Diagnostics, item => item.Code == "yahoo.duplicate_session_date");
            await File.WriteAllBytesAsync(Path.Combine(directory, "converted.csv"), converted.CsvContent.ToArray());
            string configurationPath = await WriteImportConfigurationAsync(directory, PriceAdjustmentPolicy.ProviderDefined);

            HistoricalDatasetImportOutcome outcome = await new HistoricalDatasetImportWorkflow()
                .ImportAsync(configurationPath, CancellationToken.None);

            Assert.False(outcome.StoredImport.Result.Succeeded);
            Assert.Equal(1, outcome.StoredImport.Result.QualityReport.DuplicateSessionRows);
            Assert.Contains(outcome.StoredImport.Result.QualityReport.Diagnostics, item => item.Code == "data.duplicate_session");
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static MarketDataConversionResult Convert(string json)
    {
        MarketDataInstrumentMapping mapping = new(
            "SYNTH",
            Instrument,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["NYS"] = "NYSE",
                ["NYSE"] = "NYSE"
            },
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["America/New_York"] = "America/New_York"
            });
        MarketDataConversionRequest request = new(
            YahooFinanceChartJsonConverter.ProviderId,
            YahooFinanceChartJsonConverter.FormatId,
            "synthetic-yahoo.json",
            Encoding.UTF8.GetBytes(json),
            mapping,
            HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
            HistoricalImportCalendarResolver.UsEquityCalendarVersion,
            MarketDataCompletionPolicy.ThroughLastCompletedSession(new DateOnly(2024, 1, 10)));
        return new YahooFinanceChartJsonConverter().Convert(request);
    }

    private static async Task<string> WriteImportConfigurationAsync(string directory, PriceAdjustmentPolicy priceAdjustmentPolicy)
    {
        object configuration = new
        {
            schemaId = HistoricalDatasetImportConfigurationLoader.SchemaIdentifier,
            schemaVersion = 1,
            sourceCsvPath = "converted.csv",
            storageDirectory = "store",
            specification = new
            {
                datasetIdentifier = "synthetic-yahoo-import",
                instrument = new
                {
                    instrumentId = Instrument.InstrumentId,
                    symbol = Instrument.Symbol,
                    exchange = Instrument.Exchange,
                    currency = Instrument.Currency,
                    assetType = "Etf"
                },
                sourceIdentifier = "yahoo-finance",
                sourceFormat = "csv",
                sourceFormatVersion = "1",
                sourceFilename = "converted.csv",
                declaredMarket = Instrument.Exchange,
                declaredTimeZoneId = "America/New_York",
                priceAdjustmentPolicy = priceAdjustmentPolicy.ToString(),
                volumeAdjustmentPolicy = "Unknown",
                providerRevisionIdentifier = (string?)null,
                providerAdjustmentMethodology = priceAdjustmentPolicy == PriceAdjustmentPolicy.ProviderDefined
                    ? "Yahoo chart adjclose series used as supplied; provider methodology, revision history, and historical vintage are not independently verified."
                    : null,
                providerVolumeAdjustmentMethodology = (string?)null,
                sourceRetrievedAtUtc = (string?)null,
                availabilityPolicy = "UnknownHistoricalAvailability",
                calendarIdentifier = HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
                calendarVersion = HistoricalImportCalendarResolver.UsEquityCalendarVersion,
                missingSessionPolicy = "Warn",
                duplicateSessionPolicy = "RejectImport",
                invalidRowPolicy = "RejectImport",
                importAdjustedCloseColumn = true,
                importAvailabilityColumn = false,
                importProviderRevisionColumn = false,
                closeEqualsAdjustedCloseDeclared = false,
                exceptionalCalendarClosures = Array.Empty<string>(),
                importSchemaVersion = 1
            }
        };
        string path = Path.Combine(directory, "historical-import.json");
        await File.WriteAllBytesAsync(path, JsonSerializer.SerializeToUtf8Bytes(configuration));
        return path;
    }

    private static string CreateYahooJson(
        string? timestamps = null,
        string open = "100,101,102",
        bool includeAdjustedClose = true)
    {
        timestamps ??= string.Join(',', Unix("2024-01-08T15:00:00Z"), Unix("2024-01-09T15:00:00Z"), Unix("2024-01-10T15:00:00Z"));
        JsonObject quote = new()
        {
            ["open"] = ParseArray(open),
            ["high"] = ParseArray("102,103,104"),
            ["low"] = ParseArray("99,100,101"),
            ["close"] = ParseArray("101,102,103"),
            ["volume"] = ParseArray("1000,1100,1200")
        };
        JsonObject indicators = new() { ["quote"] = new JsonArray(quote) };
        if (includeAdjustedClose)
        {
            indicators["adjclose"] = new JsonArray(new JsonObject { ["adjclose"] = ParseArray("101,102,103") });
        }

        JsonObject result = new()
        {
            ["meta"] = new JsonObject
            {
                ["symbol"] = "SYNTH",
                ["instrumentType"] = "ETF",
                ["exchangeName"] = "NYS",
                ["fullExchangeName"] = "NYSE",
                ["exchangeTimezoneName"] = "America/New_York",
                ["currency"] = "USD",
                ["dataGranularity"] = "1d"
            },
            ["timestamp"] = ParseArray(timestamps),
            ["indicators"] = indicators
        };
        return new JsonObject
        {
            ["chart"] = new JsonObject
            {
                ["result"] = new JsonArray(result),
                ["error"] = null
            }
        }.ToJsonString();
    }

    private static JsonArray ParseArray(string values) => JsonNode.Parse("[" + values + "]")!.AsArray();

    private static long Unix(string value) => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture).ToUnixTimeSeconds();

    private static string Hash(ReadOnlySpan<byte> content) => System.Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();

    private static string NewDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"aetherion-yahoo-import-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }
}
