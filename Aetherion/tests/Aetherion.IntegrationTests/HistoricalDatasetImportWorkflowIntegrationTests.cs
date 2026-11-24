using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aetherion.Application.HistoricalData;
using Aetherion.MarketData.Historical;

namespace Aetherion.IntegrationTests;

public sealed class HistoricalDatasetImportWorkflowIntegrationTests
{
    private const string Csv = "Date,Open,High,Low,Close,Volume\n"
        + "2024-01-08,100,102,99,101,1000\n"
        + "2024-01-09,101,103,100,102,1100\n";

    [Fact]
    public async Task ImportWorkflow_PersistsImmutableAuditablePackageAndSupportsCliCommands()
    {
        string directory = NewDirectory();
        try
        {
            string configurationPath = await WriteConfigurationAsync(directory, Csv);
            using StringWriter output = new();
            int importExitCode = await AetherionCliHost.RunAsync(
                ["a1", "data", "import", "--config", configurationPath],
                output,
                CancellationToken.None);

            Assert.Equal(0, importExitCode);
            Assert.Contains("Historical data import:", output.ToString(), StringComparison.Ordinal);
            string importId = Assert.Single(
                output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries),
                line => line.StartsWith("Historical data import:", StringComparison.Ordinal)).Split(' ')[3];
            string storePath = Path.Combine(directory, "store");
            HistoricalDatasetArtifactStore store = new(storePath);
            HistoricalDatasetStoredImport stored = await store.GetAsync(importId, CancellationToken.None);

            Assert.Equal(Csv, Encoding.UTF8.GetString(await File.ReadAllBytesAsync(
                Path.Combine(storePath, "historical-data", "imports", importId, "source.csv"))));
            string packagePath = Path.Combine(storePath, "historical-data", "imports", importId);
            using JsonDocument manifest = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(packagePath, "manifest.json")));
            using JsonDocument normalized = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(packagePath, "normalized.json")));
            Assert.Equal(
                CsvHistoricalMarketDataImporter.NormalizationAlgorithmIdentifier,
                manifest.RootElement.GetProperty("normalizationAlgorithmId").GetString());
            Assert.Equal(
                CsvHistoricalMarketDataImporter.NormalizationAlgorithmIdentifier,
                normalized.RootElement.GetProperty("normalizationAlgorithmId").GetString());
            Assert.Equal(HistoricalResearchReadinessStatus.RetrospectiveResearchReady, stored.Result.ReadinessAssessment.Status);
            Assert.Equal(HistoricalDatasetImportSpecification.SchemaIdentifier, stored.Result.ResearchFingerprint.Value[..^65]);
            Assert.Equal(5, stored.ArtifactChecksums.Length);
            Assert.False(Directory.Exists(Path.Combine(storePath, "a1")));
            Assert.Single(await store.ListAsync(CancellationToken.None));

            output.GetStringBuilder().Clear();
            int inspectExitCode = await AetherionCliHost.RunAsync(
                ["a1", "data", "inspect", "--import-id", importId, "--store", storePath],
                output,
                CancellationToken.None);
            Assert.Equal(0, inspectExitCode);
            Assert.Contains("Source SHA-256:", output.ToString(), StringComparison.Ordinal);
            Assert.Contains("Artifact SHA-256 (source.csv):", output.ToString(), StringComparison.Ordinal);
            Assert.Contains("Readiness: RetrospectiveResearchReady", output.ToString(), StringComparison.Ordinal);

            string exportPath = Path.Combine(directory, "normalized-export.json");
            int exportExitCode = await AetherionCliHost.RunAsync(
                ["a1", "data", "export", "--import-id", importId, "--store", storePath, "--output", exportPath],
                output,
                CancellationToken.None);
            Assert.Equal(0, exportExitCode);
            Assert.True(File.Exists(exportPath));
            Assert.Equal(stored.NormalizedArtifact.ToArray(), await File.ReadAllBytesAsync(exportPath));

            output.GetStringBuilder().Clear();
            int listExitCode = await AetherionCliHost.RunAsync(["a1", "data", "list", "--store", storePath], output, CancellationToken.None);
            Assert.Equal(0, listExitCode);
            Assert.Contains(importId, output.ToString(), StringComparison.Ordinal);

            int helpExitCode = await AetherionCliHost.RunAsync(["a1", "data", "--help"], output, CancellationToken.None);
            Assert.Equal(0, helpExitCode);
            Assert.Contains("aetherion a1 data import", output.ToString(), StringComparison.Ordinal);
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
    public async Task ImportWorkflow_RepeatedImportsKeepResearchIdentityButUseDistinctOperationalIds()
    {
        string directory = NewDirectory();
        try
        {
            string configurationPath = await WriteConfigurationAsync(directory, Csv);
            HistoricalDatasetImportOutcome first = await new HistoricalDatasetImportWorkflow()
                .ImportAsync(configurationPath, CancellationToken.None);
            HistoricalDatasetImportOutcome second = await new HistoricalDatasetImportWorkflow()
                .ImportAsync(configurationPath, CancellationToken.None);

            Assert.NotEqual(first.StoredImport.ImportId, second.StoredImport.ImportId);
            Assert.Equal(first.StoredImport.Result.ResearchFingerprint, second.StoredImport.Result.ResearchFingerprint);
            Assert.Equal(first.StoredImport.Result.SourceSha256, second.StoredImport.Result.SourceSha256);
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
    public async Task ArtifactStore_RejectsCorruptAndUnsupportedArtifacts()
    {
        string directory = NewDirectory();
        try
        {
            string configurationPath = await WriteConfigurationAsync(directory, Csv);
            HistoricalDatasetImportOutcome outcome = await new HistoricalDatasetImportWorkflow()
                .ImportAsync(configurationPath, CancellationToken.None);
            string packagePath = Path.Combine(directory, "store", "historical-data", "imports", outcome.StoredImport.ImportId);
            string normalizedPath = Path.Combine(packagePath, "normalized.json");
            await File.AppendAllTextAsync(normalizedPath, " ");

            await Assert.ThrowsAsync<CorruptHistoricalDatasetArtifactException>(
                () => new HistoricalDatasetArtifactStore(Path.Combine(directory, "store"))
                    .GetAsync(outcome.StoredImport.ImportId, CancellationToken.None));

            await File.WriteAllBytesAsync(normalizedPath, outcome.StoredImport.NormalizedArtifact.ToArray());
            string manifestPath = Path.Combine(packagePath, "manifest.json");
            JsonNode manifest = JsonNode.Parse(await File.ReadAllTextAsync(manifestPath))!;
            manifest["normalizationAlgorithmId"] = "aetherion.a1.unknown-normalizer.v9";
            await File.WriteAllTextAsync(manifestPath, manifest.ToJsonString());

            await Assert.ThrowsAsync<UnsupportedHistoricalDatasetAlgorithmException>(
                () => new HistoricalDatasetArtifactStore(Path.Combine(directory, "store"))
                    .GetAsync(outcome.StoredImport.ImportId, CancellationToken.None));

            manifest["normalizationAlgorithmId"] = CsvHistoricalMarketDataImporter.NormalizationAlgorithmIdentifier;
            manifest["schemaVersion"] = 2;
            await File.WriteAllTextAsync(manifestPath, manifest.ToJsonString());

            await Assert.ThrowsAsync<UnsupportedHistoricalDatasetArtifactSchemaException>(
                () => new HistoricalDatasetArtifactStore(Path.Combine(directory, "store"))
                    .GetAsync(outcome.StoredImport.ImportId, CancellationToken.None));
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
    public async Task ImportWorkflow_PersistsRejectedDatasetWithExplicitQualityAndReadiness()
    {
        string directory = NewDirectory();
        try
        {
            string invalidCsv = "Date,Open,High,Low,Close,Volume\n2024-01-08,0,102,99,101,1000\n";
            string configurationPath = await WriteConfigurationAsync(directory, invalidCsv);
            HistoricalDatasetImportOutcome outcome = await new HistoricalDatasetImportWorkflow()
                .ImportAsync(configurationPath, CancellationToken.None);
            HistoricalDatasetStoredImport reloaded = await new HistoricalDatasetArtifactStore(Path.Combine(directory, "store"))
                .GetAsync(outcome.StoredImport.ImportId, CancellationToken.None);

            Assert.False(reloaded.Result.Succeeded);
            Assert.Equal(HistoricalResearchReadinessStatus.ImportRejected, reloaded.Result.ReadinessAssessment.Status);
            Assert.Equal(1, reloaded.Result.QualityReport.RejectedRows);
            Assert.Contains(reloaded.Result.QualityReport.Diagnostics, item => item.Code == "csv.invalid_price");
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static async Task<string> WriteConfigurationAsync(string directory, string csv)
    {
        string sourcePath = Path.Combine(directory, "source.csv");
        await File.WriteAllTextAsync(sourcePath, csv, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        object configuration = new
        {
            schemaId = HistoricalDatasetImportConfigurationLoader.SchemaIdentifier,
            schemaVersion = 1,
            sourceCsvPath = "source.csv",
            storageDirectory = "store",
            specification = new
            {
                datasetIdentifier = "demo-dataset",
                instrument = new
                {
                    instrumentId = "US:NYSE:DEMO",
                    symbol = "DEMO",
                    exchange = "NYSE",
                    currency = "USD",
                    assetType = "Equity"
                },
                sourceIdentifier = "user-csv",
                sourceFormat = "csv",
                sourceFormatVersion = "1",
                sourceFilename = "source.csv",
                declaredMarket = "NYSE",
                declaredTimeZoneId = "America/New_York",
                priceAdjustmentPolicy = "Raw",
                volumeAdjustmentPolicy = "Raw",
                providerRevisionIdentifier = (string?)null,
                providerAdjustmentMethodology = (string?)null,
                providerVolumeAdjustmentMethodology = (string?)null,
                sourceRetrievedAtUtc = "2024-01-11T12:00:00Z",
                availabilityPolicy = "UnknownHistoricalAvailability",
                calendarIdentifier = HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
                calendarVersion = HistoricalImportCalendarResolver.UsEquityCalendarVersion,
                missingSessionPolicy = "Warn",
                duplicateSessionPolicy = "RejectImport",
                invalidRowPolicy = "RejectImport",
                importAdjustedCloseColumn = false,
                importAvailabilityColumn = false,
                importProviderRevisionColumn = false,
                closeEqualsAdjustedCloseDeclared = false,
                exceptionalCalendarClosures = Array.Empty<string>(),
                importSchemaVersion = 1
            }
        };
        string configurationPath = Path.Combine(directory, "historical-import.json");
        await File.WriteAllTextAsync(configurationPath, JsonSerializer.Serialize(configuration));
        return configurationPath;
    }

    private static string NewDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"aetherion-historical-import-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }
}
