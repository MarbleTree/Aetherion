using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aetherion.Application.HistoricalData;
using Aetherion.Application.Research.Historical;
using Aetherion.MarketData.Calendars;
using Aetherion.MarketData.Conversion;
using Aetherion.MarketData.Historical;

namespace Aetherion.IntegrationTests;

public sealed class A2VIntegratedPipelineTests
{
    private sealed record PackageArtifact(string Path, string Role, long SizeBytes, string Sha256);

    private sealed record ReplayPackage(
        string InputMode,
        int SourceObservationCount,
        int AdmittedObservationCount,
        DateOnly ForecastOrigin,
        DateOnly[] TargetDates,
        int SuccessfulForecastCount,
        int AvailableOutcomeCount,
        string HistoricalImportId,
        string HistoricalImportFingerprint,
        string HistoricalResearchFingerprint,
        string OutputDirectory,
        string OverviewPngPath,
        string DetailPngPath,
        string ManifestPath,
        PackageArtifact[] Artifacts);

    [Fact]
    public async Task ProviderReplay_PublishesCompleteChecksummedPackage_AndKeepsNumericalExportsDeterministic()
    {
        string directory = NewDirectory();
        try
        {
            (string sourcePath, DateOnly[] dates) = await WriteYahooSourceAsync(directory);
            string configurationPath = await WriteReplayConfigurationAsync(directory, "providerSource", sourcePath: Path.GetFileName(sourcePath));

            ReplayPackage first = await RunReplayAsync(configurationPath);
            ReplayPackage second = await RunReplayAsync(configurationPath);

            Assert.Equal(125, first.SourceObservationCount);
            Assert.Equal(125, first.AdmittedObservationCount);
            Assert.Equal(dates[^6], first.ForecastOrigin);
            Assert.Equal(dates[^5..], first.TargetDates);
            Assert.Equal(15, first.SuccessfulForecastCount);
            Assert.Equal(5, first.AvailableOutcomeCount);
            Assert.NotEqual(first.OutputDirectory, second.OutputDirectory);
            Assert.Equal(first.HistoricalImportFingerprint, second.HistoricalImportFingerprint);
            Assert.Equal(first.HistoricalResearchFingerprint, second.HistoricalResearchFingerprint);
            Assert.True(File.Exists(first.OverviewPngPath));
            Assert.True(File.Exists(first.DetailPngPath));
            Assert.True(File.Exists(first.ManifestPath));

            string comparison = Path.Combine(first.OutputDirectory, "SYNTH_forecast_comparison.csv");
            string comparisonRepeat = Path.Combine(second.OutputDirectory, "SYNTH_forecast_comparison.csv");
            string metrics = Path.Combine(first.OutputDirectory, "SYNTH_forecast_metrics.csv");
            string metricsRepeat = Path.Combine(second.OutputDirectory, "SYNTH_forecast_metrics.csv");
            Assert.Equal(await File.ReadAllBytesAsync(comparison), await File.ReadAllBytesAsync(comparisonRepeat));
            Assert.Equal(await File.ReadAllBytesAsync(metrics), await File.ReadAllBytesAsync(metricsRepeat));
            Assert.Equal(16, (await File.ReadAllLinesAsync(comparison)).Length);
            Assert.Contains("SYNTH_conversion_report.json", first.Artifacts.Select(item => Path.GetFileName(item.Path)));

            string sourceSha256 = Hash(await File.ReadAllBytesAsync(sourcePath));
            string canonicalCsvPath = Path.Combine(first.OutputDirectory, "SYNTH_market_data.csv");
            string canonicalCsvSha256 = Hash(await File.ReadAllBytesAsync(canonicalCsvPath));
            string conversionReportPath = Path.Combine(first.OutputDirectory, "SYNTH_conversion_report.json");
            using JsonDocument conversionReport = JsonDocument.Parse(await File.ReadAllBytesAsync(conversionReportPath));
            Assert.Equal(sourceSha256, conversionReport.RootElement.GetProperty("sourceSha256").GetString());
            Assert.Equal(canonicalCsvSha256, conversionReport.RootElement.GetProperty("convertedCsvSha256").GetString());

            using JsonDocument manifest = JsonDocument.Parse(await File.ReadAllBytesAsync(first.ManifestPath));
            JsonElement manifestRoot = manifest.RootElement;
            Assert.Equal("aetherion.a2v.output-manifest.v1", manifestRoot.GetProperty("schemaId").GetString());
            Assert.Equal(canonicalCsvSha256, manifestRoot.GetProperty("canonicalCsvSha256").GetString());
            Assert.Equal(Hash(await File.ReadAllBytesAsync(conversionReportPath)), manifestRoot.GetProperty("conversionReport").GetProperty("sha256").GetString());
            Assert.Equal(dates[^6].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), manifestRoot.GetProperty("replay").GetProperty("origin").GetString());
            JsonElement targets = manifestRoot.GetProperty("replay").GetProperty("targets");
            Assert.Equal(dates[^5..].Select(date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), targets.EnumerateArray().Select(item => item.GetString()));
            foreach (PackageArtifact artifact in first.Artifacts)
            {
                string artifactPath = Path.Combine(first.OutputDirectory, artifact.Path.Replace('/', Path.DirectorySeparatorChar));
                byte[] bytes = await File.ReadAllBytesAsync(artifactPath);
                Assert.Equal(artifact.SizeBytes, bytes.LongLength);
                Assert.Equal(artifact.Sha256, Hash(bytes));
            }
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task ProviderReplay_UnknownProviderAndFormatReturnUnsupportedConfigurationErrors()
    {
        string directory = NewDirectory();
        try
        {
            string sourcePath = (await WriteYahooSourceAsync(directory)).SourcePath;
            string baseConfigurationPath = await WriteReplayConfigurationAsync(directory, "providerSource", sourcePath: Path.GetFileName(sourcePath));
            JsonObject baseConfiguration = JsonNode.Parse(await File.ReadAllTextAsync(baseConfigurationPath))!.AsObject();
            foreach ((string property, string unsupportedValue) in new[]
            {
                ("providerId", "unsupported-provider"),
                ("formatId", "unsupported-format")
            })
            {
                JsonObject configuration = (JsonObject)baseConfiguration.DeepClone();
                configuration["input"]![property] = unsupportedValue;
                string path = Path.Combine(directory, $"{property}.json");
                await File.WriteAllTextAsync(path, configuration.ToJsonString());
                using StringWriter output = new();

                int exitCode = await AetherionCliHost.RunAsync(
                    ["a1", "historical", "replay", "--config", path],
                    output,
                    CancellationToken.None);

                Assert.Equal(2, exitCode);
                Assert.Contains("No market-data converter is registered", output.ToString(), StringComparison.Ordinal);
            }
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task ProviderReplay_RejectsContradictoryImportMappingBeforeImportOrPublication()
    {
        string directory = NewDirectory();
        try
        {
            string sourcePath = (await WriteYahooSourceAsync(directory)).SourcePath;
            string configurationPath = await WriteReplayConfigurationAsync(directory, "providerSource", sourcePath: Path.GetFileName(sourcePath));
            JsonObject configuration = JsonNode.Parse(await File.ReadAllTextAsync(configurationPath))!.AsObject();
            configuration["importMetadata"]!["instrument"]!["currency"] = "EUR";
            await File.WriteAllTextAsync(configurationPath, configuration.ToJsonString());
            using StringWriter output = new();

            int exitCode = await AetherionCliHost.RunAsync(
                ["a1", "historical", "replay", "--config", configurationPath],
                output,
                CancellationToken.None);

            Assert.Equal(3, exitCode);
            Assert.Contains("consistency", output.ToString(), StringComparison.OrdinalIgnoreCase);
            Assert.False(Directory.Exists(Path.Combine(directory, "historical-store", "historical-data", "imports")));
            Assert.Empty(Directory.GetDirectories(Path.Combine(directory, "results", "SYNTH")));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task ConversionOnly_OversizedSourceAndCancelledReplayDoNotPublishOutputs()
    {
        string directory = NewDirectory();
        try
        {
            string oversizedSource = Path.Combine(directory, "oversized.json");
            await using (FileStream stream = new(oversizedSource, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.SetLength(YahooFinanceChartJsonConverter.MaximumInputBytes + 1L);
            }

            string conversionConfig = await WriteConversionConfigurationAsync(directory, Path.GetFileName(oversizedSource));
            using StringWriter conversionOutput = new();
            int conversionExitCode = await AetherionCliHost.RunAsync(
                ["a1", "data", "convert", "--config", conversionConfig],
                conversionOutput,
                CancellationToken.None);
            Assert.Equal(2, conversionExitCode);
            Assert.False(Directory.Exists(Path.Combine(directory, "converted")));

            string sourcePath = (await WriteYahooSourceAsync(directory)).SourcePath;
            string replayConfig = await WriteReplayConfigurationAsync(directory, "providerSource", sourcePath: Path.GetFileName(sourcePath));
            using CancellationTokenSource cancellation = new();
            cancellation.Cancel();
            using StringWriter replayOutput = new();
            int replayExitCode = await AetherionCliHost.RunAsync(
                ["a1", "historical", "replay", "--config", replayConfig],
                replayOutput,
                cancellation.Token);
            Assert.Equal(130, replayExitCode);
            Assert.False(Directory.Exists(Path.Combine(directory, "historical-store", "historical-data", "imports")));
            Assert.False(Directory.Exists(Path.Combine(directory, "results")));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task ProviderReplay_StrictPointInTimeRejectsMissingEvidenceWithoutPublishingPackage()
    {
        string directory = NewDirectory();
        try
        {
            string sourcePath = (await WriteYahooSourceAsync(directory)).SourcePath;
            string configurationPath = await WriteReplayConfigurationAsync(
                directory,
                "providerSource",
                sourcePath: Path.GetFileName(sourcePath),
                strictPointInTime: true);
            using StringWriter output = new();

            int exitCode = await AetherionCliHost.RunAsync(
                ["a1", "historical", "replay", "--config", configurationPath],
                output,
                CancellationToken.None);

            Assert.Equal(3, exitCode);
            Assert.Contains("Pipeline stage 'replay' failed:", output.ToString(), StringComparison.Ordinal);
            string importsDirectory = Path.Combine(directory, "historical-store", "historical-data", "imports");
            Assert.Single(Directory.GetDirectories(importsDirectory));
            string instrumentOutputDirectory = Path.Combine(directory, "results", "SYNTH");
            Assert.True(Directory.Exists(instrumentOutputDirectory));
            Assert.Empty(Directory.GetDirectories(instrumentOutputDirectory));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task CanonicalCsvAndExistingImportModes_PublishPackagesWithoutInventingConversionArtifacts()
    {
        string directory = NewDirectory();
        try
        {
            string csv = await WriteCanonicalCsvAsync(directory);
            string importConfiguration = await WriteImportConfigurationAsync(directory, Path.GetFileName(csv), "source-store");
            HistoricalDatasetImportOutcome imported = await new HistoricalDatasetImportWorkflow().ImportAsync(importConfiguration, CancellationToken.None);
            string importId = imported.StoredImport.ImportId;

            string csvReplayConfig = await WriteReplayConfigurationAsync(directory, "canonicalCsv", csvPath: Path.GetFileName(csv));
            ReplayPackage csvReplay = await RunReplayAsync(csvReplayConfig);
            string csvPackage = Path.Combine(csvReplay.OutputDirectory, "SYNTH_market_data.csv");
            Assert.Equal(await File.ReadAllBytesAsync(csv), await File.ReadAllBytesAsync(csvPackage));
            Assert.DoesNotContain(csvReplay.Artifacts, item => item.Role == "market-data-conversion-report");

            string existingReplayConfig = await WriteReplayConfigurationAsync(directory, "existingImport", historicalImportId: importId, historicalDataStore: "source-store");
            ReplayPackage existingReplay = await RunReplayAsync(existingReplayConfig);
            string existingPackageCsv = Path.Combine(existingReplay.OutputDirectory, "SYNTH_market_data.csv");
            string storedSourceCsv = Path.Combine(directory, "source-store", "historical-data", "imports", importId, "source.csv");
            Assert.Equal(await File.ReadAllBytesAsync(storedSourceCsv), await File.ReadAllBytesAsync(existingPackageCsv));
            Assert.DoesNotContain(existingReplay.Artifacts, item => item.Role == "market-data-conversion-report");
            Assert.Equal(importId, existingReplay.HistoricalImportId);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task ReplayConfiguration_RejectsDuplicateUnknownAndUnsupportedInputProperties()
    {
        string directory = NewDirectory();
        try
        {
            string duplicatePath = Path.Combine(directory, "duplicate.json");
            await File.WriteAllTextAsync(duplicatePath, "{\"schemaId\":\"aetherion.a2v.replay-config.v1\",\"schemaId\":\"aetherion.a2v.replay-config.v1\"}");
            Assert.Equal(2, await RunReplayExitCodeAsync(duplicatePath));

            string valid = await WriteReplayConfigurationAsync(directory, "existingImport", historicalImportId: "missing");
            string raw = await File.ReadAllTextAsync(valid);
            string unknownPath = Path.Combine(directory, "unknown.json");
            await File.WriteAllTextAsync(unknownPath, raw.Replace("\"acceptQualityWarnings\":false", "\"acceptQualityWarnings\":false,\"unexpected\":true", StringComparison.Ordinal));
            Assert.Equal(2, await RunReplayExitCodeAsync(unknownPath));

            string unsupportedPath = Path.Combine(directory, "unsupported.json");
            await File.WriteAllTextAsync(unsupportedPath, raw.Replace("aetherion.a2v.replay-config.v1", "aetherion.a2v.replay-config.v9", StringComparison.Ordinal));
            Assert.Equal(2, await RunReplayExitCodeAsync(unsupportedPath));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task ConversionOnlyCommand_PublishesCsvAndReportWithoutImportingData()
    {
        string directory = NewDirectory();
        try
        {
            string sourcePath = (await WriteYahooSourceAsync(directory)).SourcePath;
            string configurationPath = await WriteConversionConfigurationAsync(directory, Path.GetFileName(sourcePath));
            using StringWriter output = new();
            int exitCode = await AetherionCliHost.RunAsync(["a1", "data", "convert", "--config", configurationPath], output, CancellationToken.None);

            Assert.Equal(0, exitCode);
            Assert.Contains("Offline market-data conversion completed.", output.ToString(), StringComparison.Ordinal);
            Assert.True(File.Exists(Path.Combine(directory, "converted", "SYNTH_market_data.csv")));
            Assert.True(File.Exists(Path.Combine(directory, "converted", "SYNTH_conversion_report.json")));
            Assert.False(Directory.Exists(Path.Combine(directory, "historical-store")));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    private static async Task<ReplayPackage> RunReplayAsync(string configurationPath)
    {
        using StringWriter output = new();
        int exitCode = await AetherionCliHost.RunAsync(["a1", "historical", "replay", "--config", configurationPath], output, CancellationToken.None);
        Assert.True(exitCode == 0, output.ToString());
        string outputLine = output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
            .Single(line => line.StartsWith("Output directory: ", StringComparison.Ordinal));
        string outputDirectory = outputLine["Output directory: ".Length..];
        string manifestPath = Path.Combine(outputDirectory, "SYNTH_manifest.json");
        using JsonDocument manifest = JsonDocument.Parse(await File.ReadAllBytesAsync(manifestPath));
        JsonElement root = manifest.RootElement;
        JsonElement replay = root.GetProperty("replay");
        string importId = root.GetProperty("historicalImport").GetProperty("importId").GetString()!;
        string importFingerprint = root.GetProperty("historicalImport").GetProperty("fingerprint").GetString()!;
        string researchFingerprint = root.GetProperty("historicalResearchRun").GetProperty("fingerprint").GetString()!;
        JsonElement inventory = root.GetProperty("artifacts");
        PackageArtifact[] artifacts = inventory.EnumerateArray().Select(item => new PackageArtifact(
            item.GetProperty("path").GetString()!,
            item.GetProperty("role").GetString()!,
            item.GetProperty("sizeBytes").GetInt64(),
            item.GetProperty("sha256").GetString()!)).ToArray();
        return new ReplayPackage(
            root.GetProperty("inputMode").GetString()!,
            125,
            125,
            DateOnly.Parse(replay.GetProperty("origin").GetString()!, CultureInfo.InvariantCulture),
            replay.GetProperty("targets").EnumerateArray().Select(item => DateOnly.Parse(item.GetString()!, CultureInfo.InvariantCulture)).ToArray(),
            15,
            5,
            importId,
            importFingerprint,
            researchFingerprint,
            outputDirectory,
            Path.Combine(outputDirectory, "SYNTH_historical_overview.png"),
            Path.Combine(outputDirectory, "SYNTH_forecast_detail.png"),
            manifestPath,
            artifacts);
    }

    private static async Task<int> RunReplayExitCodeAsync(string configurationPath)
    {
        using StringWriter output = new();
        return await AetherionCliHost.RunAsync(["a1", "historical", "replay", "--config", configurationPath], output, CancellationToken.None);
    }

    private static async Task<(string SourcePath, DateOnly[] Dates)> WriteYahooSourceAsync(string directory)
    {
        DateOnly[] dates = CreateSessions(125);
        long[] timestamps = dates.Select(date => new DateTimeOffset(date.ToDateTime(new TimeOnly(17, 0), DateTimeKind.Utc)).ToUnixTimeSeconds()).ToArray();
        decimal[] close = Enumerable.Range(0, dates.Length).Select(index => 100m + (index * 0.25m) + (decimal)Math.Sin(index / 5d)).ToArray();
        var result = new
        {
            chart = new
            {
                result = new[]
                {
                    new
                    {
                        meta = new
                        {
                            symbol = "SYNTH",
                            instrumentType = "EQUITY",
                            exchangeName = "NYSE",
                            fullExchangeName = "New York Stock Exchange",
                            exchangeTimezoneName = "America/New_York",
                            currency = "USD",
                            dataGranularity = "1d"
                        },
                        timestamp = timestamps,
                        indicators = new
                        {
                            quote = new[]
                            {
                                new
                                {
                                    open = close.Select(value => value - 0.3m).ToArray(),
                                    high = close.Select(value => value + 1m).ToArray(),
                                    low = close.Select(value => value - 1m).ToArray(),
                                    close,
                                    volume = Enumerable.Range(0, dates.Length).Select(index => 1_000_000 + index).ToArray()
                                }
                            },
                            adjclose = new[] { new { adjclose = close } }
                        }
                    }
                },
                error = (object?)null
            }
        };
        string path = Path.Combine(directory, "synthetic-yahoo.json");
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(result));
        return (path, dates);
    }

    private static async Task<string> WriteCanonicalCsvAsync(string directory)
    {
        DateOnly[] dates = CreateSessions(125);
        StringBuilder csv = new("Date,Open,High,Low,Close,AdjustedClose,Volume\n");
        for (int index = 0; index < dates.Length; index++)
        {
            decimal close = 100m + (index * 0.25m) + (decimal)Math.Sin(index / 5d);
            csv.Append(dates[index].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
                .Append((close - 0.3m).ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append((close + 1m).ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append((close - 1m).ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(close.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(close.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(1_000_000 + index).Append('\n');
        }

        string path = Path.Combine(directory, "synthetic.csv");
        await File.WriteAllTextAsync(path, csv.ToString(), new UTF8Encoding(false));
        return path;
    }

    private static DateOnly[] CreateSessions(int count)
    {
        UsEquityTradingCalendar calendar = new("NYSE");
        List<DateOnly> dates = [];
        for (DateOnly date = new(2023, 1, 3); dates.Count < count; date = date.AddDays(1))
        {
            if (calendar.IsTradingSession(date)) dates.Add(date);
        }

        return dates.ToArray();
    }

    private static async Task<string> WriteReplayConfigurationAsync(
        string directory,
        string mode,
        string? sourcePath = null,
        string? csvPath = null,
        string? historicalImportId = null,
        string historicalDataStore = "historical-store",
        bool strictPointInTime = false)
    {
        object input = mode switch
        {
            "providerSource" => new
            {
                mode,
                sourcePath,
                providerId = "yahoo-finance",
                formatId = "yahoo-chart-json",
                formatVersion = "1",
                instrumentMapping = InstrumentMapping(),
                calendar = Calendar(),
                completionPolicy = new { kind = "lastCompletedSessionDate", lastCompletedSessionDate = CreateSessions(125)[^1].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
                sourceRetrievedAtUtc = "2024-01-02T18:00:00Z",
                sourceRetrievalEvidenceDescription = "Synthetic fixture retrieval evidence."
            },
            "canonicalCsv" => new { mode, csvPath },
            _ => new { mode, historicalImportId }
        };
        object? importMetadata = mode == "existingImport" ? null : ImportMetadata(mode == "providerSource");
        object configuration = new
        {
            schemaId = "aetherion.a2v.replay-config.v1",
            schemaVersion = 1,
            input,
            historicalDataStore,
            researchStore = "research-store",
            outputDirectory = "results",
            researchMode = strictPointInTime ? "StrictPointInTime" : "Retrospective",
            trainingWindow = new { mode = "Expanding", minimumObservationCount = 60, maximumLookbackTradingSessions = (int?)null, missingSessionBehavior = "RejectWindow" },
            forecastOriginSession = (string?)null,
            evaluationAsOfUtc = strictPointInTime ? "2024-01-03T18:00:00Z" : null,
            directionalAccuracyTiePolicy = "CountAsIncorrect",
            acceptQualityWarnings = true,
            importMetadata,
            chart = new { width = 640, height = 480, historicalOverviewObservationCount = 90, forecastDetailObservationCount = 10 }
        };
        string path = Path.Combine(directory, $"replay-{mode}-{Guid.NewGuid():N}.json");
        JsonObject json = JsonSerializer.SerializeToNode(configuration)!.AsObject();
        if (importMetadata is null) json.Remove("importMetadata");
        await File.WriteAllTextAsync(path, json.ToJsonString());
        return path;
    }

    private static object ImportMetadata(bool provider) => new
    {
        datasetIdentifier = $"synthetic-{Guid.NewGuid():N}",
        instrument = new { instrumentId = "US:NYSE:SYNTH", symbol = "SYNTH", exchange = "NYSE", currency = "USD", assetType = "Equity" },
        sourceIdentifier = provider ? null : "synthetic-csv",
        sourceFormatVersion = provider ? null : "1",
        declaredMarket = "NYSE",
        declaredTimeZoneId = "Eastern Standard Time",
        priceAdjustmentPolicy = "ProviderDefined",
        volumeAdjustmentPolicy = provider ? "Unknown" : "Raw",
        providerRevisionIdentifier = (string?)null,
        providerAdjustmentMethodology = provider ? null : "Synthetic fixture source adjusted-close semantics.",
        providerVolumeAdjustmentMethodology = (string?)null,
        sourceRetrievedAtUtc = "2024-01-02T18:00:00Z",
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
        exceptionalCalendarClosures = Array.Empty<string>()
    };

    private static object InstrumentMapping() => new
    {
        sourceInstrumentIdentifier = "SYNTH",
        instrument = new { instrumentId = "US:NYSE:SYNTH", symbol = "SYNTH", exchange = "NYSE", currency = "USD", assetType = "Equity" },
        exchangeNameMappings = new Dictionary<string, string> { ["NYSE"] = "NYSE", ["New York Stock Exchange"] = "NYSE" },
        timeZoneMappings = new Dictionary<string, string> { ["America/New_York"] = "Eastern Standard Time" }
    };

    private static object Calendar() => new { identifier = HistoricalImportCalendarResolver.UsEquityCalendarIdentifier, version = HistoricalImportCalendarResolver.UsEquityCalendarVersion };

    private static async Task<string> WriteConversionConfigurationAsync(string directory, string sourceFilename)
    {
        object configuration = new
        {
            schemaId = "aetherion.marketdata.conversion-config.v1",
            schemaVersion = 1,
            sourceFile = sourceFilename,
            outputDirectory = "converted",
            providerId = "yahoo-finance",
            formatId = "yahoo-chart-json",
            formatVersion = "1",
            instrumentMapping = InstrumentMapping(),
            calendar = Calendar(),
            completionPolicy = new { kind = "lastCompletedSessionDate", lastCompletedSessionDate = CreateSessions(125)[^1].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
            sourceRetrievedAtUtc = "2024-01-02T18:00:00Z",
            sourceRetrievalEvidenceDescription = "Synthetic fixture retrieval evidence."
        };
        string path = Path.Combine(directory, "conversion.json");
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(configuration));
        return path;
    }

    private static async Task<string> WriteImportConfigurationAsync(string directory, string sourceFilename, string storageDirectory)
    {
        object configuration = new
        {
            schemaId = HistoricalDatasetImportConfigurationLoader.SchemaIdentifier,
            schemaVersion = 1,
            sourceCsvPath = sourceFilename,
            storageDirectory,
            specification = new
            {
                datasetIdentifier = "synthetic-existing-import",
                instrument = new { instrumentId = "US:NYSE:SYNTH", symbol = "SYNTH", exchange = "NYSE", currency = "USD", assetType = "Equity" },
                sourceIdentifier = "synthetic-csv",
                sourceFormat = "csv",
                sourceFormatVersion = "1",
                sourceFilename,
                declaredMarket = "NYSE",
                declaredTimeZoneId = "Eastern Standard Time",
                priceAdjustmentPolicy = "ProviderDefined",
                volumeAdjustmentPolicy = "Raw",
                providerRevisionIdentifier = (string?)null,
                providerAdjustmentMethodology = "Synthetic fixture source adjusted-close semantics.",
                providerVolumeAdjustmentMethodology = (string?)null,
                sourceRetrievedAtUtc = "2024-01-02T18:00:00Z",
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
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(configuration));
        return path;
    }

    private static string NewDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"aetherion-a2v-pipeline-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static void DeleteDirectory(string directory)
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    }

    private static string Hash(ReadOnlySpan<byte> content) => Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
}
