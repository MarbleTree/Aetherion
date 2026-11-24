using System.Globalization;
using System.Text;
using System.Text.Json;
using Aetherion.Application.Contracts;
using Aetherion.Application.Research;
using Aetherion.Application.Storage;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.IntegrationTests;

public sealed class ResearchCliWorkflowIntegrationTests
{
    [Fact]
    public async Task RepeatedRuns_KeepResearchContentDeterministicAndPersistDistinctAudits()
    {
        string firstDirectory = CreateConfigurationDirectory();
        string secondDirectory = CreateConfigurationDirectory();
        string exportDirectory = CreateTemporaryDirectory();
        try
        {
            string firstConfiguration = WriteConfiguration(firstDirectory);
            string secondConfiguration = WriteConfiguration(secondDirectory);
            ResearchRunOutcome first = await new ResearchRunWorkflow().RunAsync(firstConfiguration, CancellationToken.None);
            ResearchRunOutcome second = await new ResearchRunWorkflow().RunAsync(secondConfiguration, CancellationToken.None);
            string firstStore = Path.Combine(firstDirectory, "store");
            string secondStore = Path.Combine(secondDirectory, "store");
            string firstJson = Path.Combine(exportDirectory, "first.json");
            string secondJson = Path.Combine(exportDirectory, "second.json");
            string firstCsv = Path.Combine(exportDirectory, "first.csv");
            string secondCsv = Path.Combine(exportDirectory, "second.csv");

            Assert.NotEqual(first.ExecutionRecord.ExecutionId, second.ExecutionRecord.ExecutionId);
            Assert.Equal(first.ExecutionRecord.SpecificationFingerprint, second.ExecutionRecord.SpecificationFingerprint);
            Assert.Equal(first.ExecutionRecord.Manifest.SnapshotContentFingerprint, second.ExecutionRecord.Manifest.SnapshotContentFingerprint);
            Assert.Equal(ExperimentExecutionStatus.Completed, first.ExecutionRecord.Status);
            Assert.Equal(2, first.ExecutionRecord.Revision);
            Assert.Single(first.ExecutionRecord.ArtifactReferences);
            ExperimentExecutionRecord firstReloaded = await new JsonFileExperimentExecutionStore(firstStore)
                .GetAsync(first.ExecutionRecord.ExecutionId, CancellationToken.None);
            ExperimentExecutionRecord secondReloaded = await new JsonFileExperimentExecutionStore(secondStore)
                .GetAsync(second.ExecutionRecord.ExecutionId, CancellationToken.None);
            Assert.Equal(first.ExecutionRecord.Status, firstReloaded.Status);
            Assert.True(first.ExecutionRecord.ArtifactReferences.SequenceEqual(firstReloaded.ArtifactReferences));
            Assert.Equal(first.ExecutionRecord.Revision, firstReloaded.Revision);
            Assert.Equal(second.ExecutionRecord.Status, secondReloaded.Status);
            Assert.True(second.ExecutionRecord.ArtifactReferences.SequenceEqual(secondReloaded.ArtifactReferences));
            Assert.Equal(second.ExecutionRecord.Revision, secondReloaded.Revision);

            await new ResearchExportService(firstStore).ExportContentAsync(
                first.ExecutionRecord.ExecutionId,
                ResearchExportFormat.Json,
                firstJson,
                overwrite: false,
                CancellationToken.None);
            await new ResearchExportService(secondStore).ExportContentAsync(
                second.ExecutionRecord.ExecutionId,
                ResearchExportFormat.Json,
                secondJson,
                overwrite: false,
                CancellationToken.None);
            await new ResearchExportService(firstStore).ExportContentAsync(
                first.ExecutionRecord.ExecutionId,
                ResearchExportFormat.Csv,
                firstCsv,
                overwrite: false,
                CancellationToken.None);
            await new ResearchExportService(secondStore).ExportContentAsync(
                second.ExecutionRecord.ExecutionId,
                ResearchExportFormat.Csv,
                secondCsv,
                overwrite: false,
                CancellationToken.None);

            Assert.Equal(await File.ReadAllBytesAsync(firstJson), await File.ReadAllBytesAsync(secondJson));
            Assert.Equal(await File.ReadAllBytesAsync(firstCsv), await File.ReadAllBytesAsync(secondCsv));
            using JsonDocument content = JsonDocument.Parse(await File.ReadAllBytesAsync(firstJson));
            Assert.Equal(1, content.RootElement.GetProperty("schemaVersion").GetInt32());
            Assert.Equal("research-content", content.RootElement.GetProperty("exportType").GetString());
            Assert.False(content.RootElement.TryGetProperty("executionId", out _));
            JsonElement[] forecastRows = content.RootElement.GetProperty("forecasts").EnumerateArray().ToArray();
            Assert.Equal(4, forecastRows.Length);
            Assert.Equal(new[] { 1, 2, 3, 5 }, forecastRows
                .Select(row => row.GetProperty("horizonTradingSessions").GetInt32())
                .ToArray());
            Assert.Equal(new[] { "2024-01-09", "2024-01-10", "2024-01-11", "2024-01-16" }, forecastRows
                .Select(row => row.GetProperty("targetSession").GetString())
                .ToArray());
            Assert.DoesNotContain(firstDirectory, Encoding.UTF8.GetString(await File.ReadAllBytesAsync(firstJson)), StringComparison.Ordinal);
            byte[] jsonBytes = await File.ReadAllBytesAsync(firstJson);
            Assert.False(jsonBytes.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }));
            string csvContent = await File.ReadAllTextAsync(firstCsv);
            Assert.Contains("2024-01-08", csvContent, StringComparison.Ordinal);
            Assert.Contains("\"SYNTH,\"\"QUOTED\"", csvContent, StringComparison.Ordinal);
            Assert.EndsWith("\r\n", csvContent, StringComparison.Ordinal);
            byte[] csvBytes = await File.ReadAllBytesAsync(firstCsv);
            Assert.False(csvBytes.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }));

            string firstAudit = Path.Combine(exportDirectory, "first-audit.json");
            string secondAudit = Path.Combine(exportDirectory, "second-audit.json");
            await new ResearchExportService(firstStore).ExportAuditJsonAsync(first.ExecutionRecord.ExecutionId, firstAudit, false, CancellationToken.None);
            await new ResearchExportService(secondStore).ExportAuditJsonAsync(second.ExecutionRecord.ExecutionId, secondAudit, false, CancellationToken.None);
            Assert.NotEqual(await File.ReadAllBytesAsync(firstAudit), await File.ReadAllBytesAsync(secondAudit));
            using JsonDocument audit = JsonDocument.Parse(await File.ReadAllBytesAsync(firstAudit));
            Assert.Equal("execution-audit", audit.RootElement.GetProperty("exportType").GetString());
            Assert.Equal(first.ExecutionRecord.ExecutionId.ToString(), audit.RootElement.GetProperty("executionId").GetString());
        }
        finally
        {
            DeleteDirectory(firstDirectory);
            DeleteDirectory(secondDirectory);
            DeleteDirectory(exportDirectory);
        }
    }

    [Theory]
    [InlineData("unsupported-model", "a0")]
    [InlineData("constant-price-scaffold", "a1")]
    public async Task Workflow_RejectsUnsupportedScaffoldModelIdentityAndVersion(string modelIdentifier, string modelVersion)
    {
        string directory = CreateConfigurationDirectory();
        try
        {
            string configuration = WriteConfiguration(
                directory,
                modelIdentifier: modelIdentifier,
                modelVersion: modelVersion);

            ResearchConfigurationException exception = await Assert.ThrowsAsync<ResearchConfigurationException>(
                () => new ResearchRunWorkflow().RunAsync(configuration, CancellationToken.None));

            Assert.Contains(ResearchRunWorkflow.SupportedScaffoldModelIdentifier, exception.Message, StringComparison.Ordinal);
            Assert.Contains(ResearchRunWorkflow.SupportedScaffoldModelVersion, exception.Message, StringComparison.Ordinal);
            Assert.False(Directory.Exists(Path.Combine(directory, "store")));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task RelativePaths_AreResolvedFromConfigurationDirectory_NotCurrentDirectory()
    {
        string firstDirectory = CreateConfigurationDirectory();
        string secondDirectory = CreateConfigurationDirectory();
        string originalCurrentDirectory = Environment.CurrentDirectory;
        try
        {
            string firstConfiguration = WriteConfiguration(firstDirectory);
            string secondConfiguration = WriteConfiguration(secondDirectory);
            Environment.CurrentDirectory = firstDirectory;
            ResearchRunOutcome first = await new ResearchRunWorkflow().RunAsync(firstConfiguration, CancellationToken.None);
            Environment.CurrentDirectory = secondDirectory;
            ResearchRunOutcome second = await new ResearchRunWorkflow().RunAsync(secondConfiguration, CancellationToken.None);

            Assert.Equal(first.ExecutionRecord.SpecificationFingerprint, second.ExecutionRecord.SpecificationFingerprint);
            Assert.Equal(first.ExecutionRecord.Manifest.SnapshotContentFingerprint, second.ExecutionRecord.Manifest.SnapshotContentFingerprint);
            Assert.True(Directory.Exists(Path.Combine(firstDirectory, "store")));
            Assert.True(Directory.Exists(Path.Combine(secondDirectory, "store")));
        }
        finally
        {
            Environment.CurrentDirectory = originalCurrentDirectory;
            DeleteDirectory(firstDirectory);
            DeleteDirectory(secondDirectory);
        }
    }

    [Fact]
    public async Task DataAndResearchConfigurationMutations_ChangeOnlyRelevantFingerprints()
    {
        string baselineDirectory = CreateConfigurationDirectory();
        string changedDataDirectory = CreateConfigurationDirectory();
        string changedConfigDirectory = CreateConfigurationDirectory();
        try
        {
            string baselineConfiguration = WriteConfiguration(baselineDirectory);
            string changedDataConfiguration = WriteConfiguration(changedDataDirectory);
            string changedConfig = WriteConfiguration(changedConfigDirectory, horizons: [1, 2, 4], randomSeed: 18);
            string changedCsv = await File.ReadAllTextAsync(Path.Combine(changedDataDirectory, "fixture.csv"));
            await File.WriteAllTextAsync(
                Path.Combine(changedDataDirectory, "fixture.csv"),
                changedCsv.Replace("2024-01-08,103,105,102,104,104,1300", "2024-01-08,103,105,102,104,103.5,1300", StringComparison.Ordinal),
                new UTF8Encoding(false));

            ResearchRunOutcome baseline = await new ResearchRunWorkflow().RunAsync(baselineConfiguration, CancellationToken.None);
            ResearchRunOutcome dataMutation = await new ResearchRunWorkflow().RunAsync(changedDataConfiguration, CancellationToken.None);
            ResearchRunOutcome configurationMutation = await new ResearchRunWorkflow().RunAsync(changedConfig, CancellationToken.None);

            Assert.NotEqual(baseline.ExecutionRecord.Manifest.SnapshotContentFingerprint, dataMutation.ExecutionRecord.Manifest.SnapshotContentFingerprint);
            Assert.NotEqual(baseline.ExecutionRecord.SpecificationFingerprint, dataMutation.ExecutionRecord.SpecificationFingerprint);
            Assert.Equal(baseline.ExecutionRecord.Manifest.SnapshotContentFingerprint, configurationMutation.ExecutionRecord.Manifest.SnapshotContentFingerprint);
            Assert.NotEqual(baseline.ExecutionRecord.SpecificationFingerprint, configurationMutation.ExecutionRecord.SpecificationFingerprint);
        }
        finally
        {
            DeleteDirectory(baselineDirectory);
            DeleteDirectory(changedDataDirectory);
            DeleteDirectory(changedConfigDirectory);
        }
    }

    [Fact]
    public async Task Workflow_IsCultureIndependent_AndConfigurationSchemaIsStrict()
    {
        string invariantDirectory = CreateConfigurationDirectory();
        string localizedDirectory = CreateConfigurationDirectory();
        string originalCulture = CultureInfo.CurrentCulture.Name;
        string exportDirectory = CreateTemporaryDirectory();
        try
        {
            string invariantConfiguration = WriteConfiguration(invariantDirectory);
            string localizedConfiguration = WriteConfiguration(localizedDirectory);
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            ResearchRunOutcome invariant = await new ResearchRunWorkflow().RunAsync(invariantConfiguration, CancellationToken.None);
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            ResearchRunOutcome localized = await new ResearchRunWorkflow().RunAsync(localizedConfiguration, CancellationToken.None);

            Assert.Equal(invariant.ExecutionRecord.SpecificationFingerprint, localized.ExecutionRecord.SpecificationFingerprint);
            Assert.Equal(invariant.ExecutionRecord.Manifest.SnapshotContentFingerprint, localized.ExecutionRecord.Manifest.SnapshotContentFingerprint);
            string invariantExport = Path.Combine(exportDirectory, "invariant.json");
            string localizedExport = Path.Combine(exportDirectory, "localized.json");
            await new ResearchExportService(Path.Combine(invariantDirectory, "store")).ExportContentAsync(
                invariant.ExecutionRecord.ExecutionId, ResearchExportFormat.Json, invariantExport, false, CancellationToken.None);
            await new ResearchExportService(Path.Combine(localizedDirectory, "store")).ExportContentAsync(
                localized.ExecutionRecord.ExecutionId, ResearchExportFormat.Json, localizedExport, false, CancellationToken.None);
            Assert.Equal(await File.ReadAllBytesAsync(invariantExport), await File.ReadAllBytesAsync(localizedExport));

            string unsupportedDirectory = CreateConfigurationDirectory();
            string duplicateDirectory = CreateConfigurationDirectory();
            try
            {
                string unsupported = WriteConfiguration(unsupportedDirectory, schemaVersion: 2);
                await Assert.ThrowsAsync<UnsupportedResearchConfigurationSchemaException>(
                    () => new ResearchRunWorkflow().RunAsync(unsupported, CancellationToken.None));

                string duplicate = WriteConfiguration(duplicateDirectory);
                string duplicateJson = await File.ReadAllTextAsync(duplicate);
                await File.WriteAllTextAsync(
                    duplicate,
                    duplicateJson.Replace("\"schemaVersion\": 1,", "\"schemaVersion\": 1,\n  \"schemaVersion\": 1,", StringComparison.Ordinal),
                    new UTF8Encoding(false));
                ResearchConfigurationException duplicateException = await Assert.ThrowsAsync<ResearchConfigurationException>(
                    () => new ResearchRunWorkflow().RunAsync(duplicate, CancellationToken.None));
                Assert.Contains("duplicate property", duplicateException.Message, StringComparison.Ordinal);
            }
            finally
            {
                DeleteDirectory(unsupportedDirectory);
                DeleteDirectory(duplicateDirectory);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(originalCulture);
            DeleteDirectory(invariantDirectory);
            DeleteDirectory(localizedDirectory);
            DeleteDirectory(exportDirectory);
        }
    }

    [Fact]
    public async Task Cli_MapsConfigurationValidationExecutionAndCancellationToDocumentedExitCodes()
    {
        string configurationDirectory = CreateConfigurationDirectory();
        string marketDataDirectory = CreateConfigurationDirectory();
        string executionFailureDirectory = CreateConfigurationDirectory();
        string canceledDirectory = CreateConfigurationDirectory();
        try
        {
            string invalidConfiguration = WriteConfiguration(configurationDirectory, schemaVersion: 2);
            using StringWriter configurationOutput = new();
            Assert.Equal(2, await AetherionCliHost.RunAsync(
                ["research", "run", "--config", invalidConfiguration], configurationOutput, CancellationToken.None));

            string invalidMarketData = WriteConfiguration(marketDataDirectory);
            string invalidCsv = await File.ReadAllTextAsync(Path.Combine(marketDataDirectory, "fixture.csv"));
            await File.WriteAllTextAsync(
                Path.Combine(marketDataDirectory, "fixture.csv"),
                invalidCsv.Replace("2024-01-08,103,105,102,104,104,1300", "2024-01-08,106,105,102,104,104,1300", StringComparison.Ordinal),
                new UTF8Encoding(false));
            using StringWriter marketDataOutput = new();
            Assert.Equal(3, await AetherionCliHost.RunAsync(
                ["research", "run", "--config", invalidMarketData], marketDataOutput, CancellationToken.None));

            string executionFailure = WriteConfiguration(executionFailureDirectory);
            string executionConfigJson = await File.ReadAllTextAsync(executionFailure);
            await File.WriteAllTextAsync(
                executionFailure,
                executionConfigJson.Replace("\"adjustmentPolicy\": \"SplitAdjusted\"", "\"adjustmentPolicy\": \"Unknown\"", StringComparison.Ordinal),
                new UTF8Encoding(false));
            string missingAdjustedCloseCsv = await File.ReadAllTextAsync(Path.Combine(executionFailureDirectory, "fixture.csv"));
            await File.WriteAllTextAsync(
                Path.Combine(executionFailureDirectory, "fixture.csv"),
                missingAdjustedCloseCsv.Replace("2024-01-08,103,105,102,104,104,1300", "2024-01-08,103,105,102,104,,1300", StringComparison.Ordinal),
                new UTF8Encoding(false));
            using StringWriter executionOutput = new();
            Assert.Equal(1, await AetherionCliHost.RunAsync(
                ["research", "run", "--config", executionFailure], executionOutput, CancellationToken.None));
            Assert.Contains("failed", executionOutput.ToString(), StringComparison.OrdinalIgnoreCase);

            string canceledConfiguration = WriteConfiguration(canceledDirectory);
            using CancellationTokenSource cancellationSource = new();
            cancellationSource.Cancel();
            using StringWriter canceledOutput = new();
            Assert.Equal(130, await AetherionCliHost.RunAsync(
                ["research", "run", "--config", canceledConfiguration], canceledOutput, cancellationSource.Token));
            Assert.Contains("canceled", canceledOutput.ToString(), StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            DeleteDirectory(configurationDirectory);
            DeleteDirectory(marketDataDirectory);
            DeleteDirectory(executionFailureDirectory);
            DeleteDirectory(canceledDirectory);
        }
    }

    [Fact]
    public async Task Cli_ResearchCommandsRunInspectListAndExport()
    {
        string configurationDirectory = CreateConfigurationDirectory();
        string exportDirectory = CreateTemporaryDirectory();
        try
        {
            using StringWriter helpOutput = new();
            Assert.Equal(0, await AetherionCliHost.RunAsync(["research", "--help"], helpOutput, CancellationToken.None));
            Assert.Contains("Exit codes:", helpOutput.ToString(), StringComparison.Ordinal);

            string configuration = WriteConfiguration(configurationDirectory);
            using StringWriter runOutput = new();
            int runCode = await AetherionCliHost.RunAsync(
                ["research", "run", "--config", configuration], runOutput, CancellationToken.None);
            Assert.Equal(0, runCode);
            string executionId = ExtractValue(runOutput.ToString(), "Execution ID: ");
            string specificationFingerprint = ExtractValue(runOutput.ToString(), "Specification fingerprint: ");
            string store = Path.Combine(configurationDirectory, "store");

            using StringWriter inspectOutput = new();
            Assert.Equal(0, await AetherionCliHost.RunAsync(
                ["research", "inspect", "--execution", executionId, "--store", store], inspectOutput, CancellationToken.None));
            Assert.Contains("Status: Completed", inspectOutput.ToString(), StringComparison.Ordinal);

            using StringWriter listOutput = new();
            Assert.Equal(0, await AetherionCliHost.RunAsync(
                ["research", "list", "--specification", specificationFingerprint, "--store", store], listOutput, CancellationToken.None));
            Assert.Contains(executionId, listOutput.ToString(), StringComparison.Ordinal);

            string outputPath = Path.Combine(exportDirectory, "cli.json");
            using StringWriter exportOutput = new();
            Assert.Equal(0, await AetherionCliHost.RunAsync(
                ["research", "export", "--execution", executionId, "--store", store, "--format", "json", "--output", outputPath],
                exportOutput,
                CancellationToken.None));
            Assert.True(File.Exists(outputPath));

            string csvOutputPath = Path.Combine(exportDirectory, "cli.csv");
            using StringWriter csvOutput = new();
            Assert.Equal(0, await AetherionCliHost.RunAsync(
                ["research", "export", "--execution", executionId, "--store", store, "--format", "csv", "--output", csvOutputPath],
                csvOutput,
                CancellationToken.None));
            Assert.True(File.Exists(csvOutputPath));

            string auditOutputPath = Path.Combine(exportDirectory, "cli-audit.json");
            using StringWriter auditOutput = new();
            Assert.Equal(0, await AetherionCliHost.RunAsync(
                ["research", "export", "--execution", executionId, "--store", store, "--format", "json", "--audit", "--output", auditOutputPath],
                auditOutput,
                CancellationToken.None));
            using JsonDocument audit = JsonDocument.Parse(await File.ReadAllBytesAsync(auditOutputPath));
            Assert.Equal("execution-audit", audit.RootElement.GetProperty("exportType").GetString());

            using StringWriter overwriteOutput = new();
            Assert.Equal(4, await AetherionCliHost.RunAsync(
                ["research", "export", "--execution", executionId, "--store", store, "--format", "json", "--output", outputPath],
                overwriteOutput,
                CancellationToken.None));
            Assert.Contains("already exists", overwriteOutput.ToString(), StringComparison.Ordinal);

            using StringWriter missingOutput = new();
            Assert.Equal(4, await AetherionCliHost.RunAsync(
                ["research", "inspect", "--execution", ExperimentExecutionId.New().ToString(), "--store", store],
                missingOutput,
                CancellationToken.None));
            Assert.Contains("was not found", missingOutput.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            DeleteDirectory(configurationDirectory);
            DeleteDirectory(exportDirectory);
        }
    }

    [Fact]
    public async Task Cli_ReportsArtifactPersistenceFailureAsStorageErrorAndPersistsFailedExecution()
    {
        string configurationDirectory = CreateConfigurationDirectory();
        try
        {
            string configuration = WriteConfiguration(configurationDirectory);
            string store = Path.Combine(configurationDirectory, "store");
            Directory.CreateDirectory(store);
            File.WriteAllText(Path.Combine(store, "results"), "blocks the result directory");
            using StringWriter output = new();

            int exitCode = await AetherionCliHost.RunAsync(
                ["research", "run", "--config", configuration], output, CancellationToken.None);

            Assert.Equal(4, exitCode);
            Assert.Contains("Storage error during execution", output.ToString(), StringComparison.Ordinal);
            string recordPath = Assert.Single(Directory.GetFiles(store, "*.json", SearchOption.TopDirectoryOnly));
            ExperimentExecutionRecord record = await new JsonFileExperimentExecutionStore(store).GetAsync(
                ExperimentExecutionId.Parse(Path.GetFileNameWithoutExtension(recordPath)),
                CancellationToken.None);
            Assert.Equal(ExperimentExecutionStatus.Failed, record.Status);
            Assert.Equal("research.execution_failed", record.FailureInformation!.Code);
            Assert.Empty(record.ArtifactReferences);
        }
        finally
        {
            DeleteDirectory(configurationDirectory);
        }
    }

    [Fact]
    public async Task Export_RejectsStorageConflictsMissingOrCorruptArtifactsAndCancellation()
    {
        string configurationDirectory = CreateConfigurationDirectory();
        string outputDirectory = CreateTemporaryDirectory();
        try
        {
            string configuration = WriteConfiguration(configurationDirectory);
            ResearchRunOutcome outcome = await new ResearchRunWorkflow().RunAsync(configuration, CancellationToken.None);
            string storeDirectory = Path.Combine(configurationDirectory, "store");
            ResearchExportService exporter = new(storeDirectory);
            await Assert.ThrowsAsync<ResearchExportException>(() => exporter.ExportContentAsync(
                outcome.ExecutionRecord.ExecutionId,
                ResearchExportFormat.Json,
                Path.Combine(storeDirectory, "conflict.json"),
                overwrite: false,
                CancellationToken.None));
            await Assert.ThrowsAsync<ResearchExportException>(() => exporter.ExportContentAsync(
                outcome.ExecutionRecord.ExecutionId,
                ResearchExportFormat.Json,
                outputDirectory,
                overwrite: false,
                CancellationToken.None));

            string resultPath = Path.Combine(storeDirectory, "results", outcome.ResultArtifact.ArtifactReference);
            byte[] validArtifact = await File.ReadAllBytesAsync(resultPath);
            await File.WriteAllTextAsync(resultPath, "{broken", new UTF8Encoding(false));
            await Assert.ThrowsAsync<CorruptResearchResultArtifactException>(() => exporter.ExportContentAsync(
                outcome.ExecutionRecord.ExecutionId,
                ResearchExportFormat.Json,
                Path.Combine(outputDirectory, "corrupt.json"),
                overwrite: false,
                CancellationToken.None));
            File.Delete(resultPath);
            await Assert.ThrowsAsync<ResearchResultArtifactException>(() => exporter.ExportContentAsync(
                outcome.ExecutionRecord.ExecutionId,
                ResearchExportFormat.Json,
                Path.Combine(outputDirectory, "missing.json"),
                overwrite: false,
                CancellationToken.None));
            await using (FileStream stream = new(resultPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.SetLength((64L * 1024 * 1024) + 1);
            }

            await Assert.ThrowsAsync<CorruptResearchResultArtifactException>(() => exporter.ExportContentAsync(
                outcome.ExecutionRecord.ExecutionId,
                ResearchExportFormat.Json,
                Path.Combine(outputDirectory, "oversized.json"),
                overwrite: false,
                CancellationToken.None));
            await File.WriteAllBytesAsync(resultPath, validArtifact);

            using CancellationTokenSource cancellationSource = new();
            cancellationSource.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => exporter.ExportContentAsync(
                outcome.ExecutionRecord.ExecutionId,
                ResearchExportFormat.Json,
                Path.Combine(outputDirectory, "canceled.json"),
                overwrite: false,
                cancellationSource.Token));
            Assert.False(File.Exists(Path.Combine(outputDirectory, "canceled.json")));
            Assert.Empty(Directory.GetFiles(outputDirectory, "*.tmp", SearchOption.TopDirectoryOnly));
        }
        finally
        {
            DeleteDirectory(configurationDirectory);
            DeleteDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task FailedValidationCreatesNoExecution_AndCancellationPersistsCanceledLifecycle()
    {
        string invalidDirectory = CreateConfigurationDirectory();
        string unknownAvailabilityDirectory = CreateConfigurationDirectory();
        string canceledDirectory = CreateConfigurationDirectory();
        string failedDirectory = CreateConfigurationDirectory();
        try
        {
            string invalidConfiguration = WriteConfiguration(invalidDirectory);
            await File.WriteAllTextAsync(Path.Combine(invalidDirectory, "fixture.csv"), "not a valid fixture");
            await Assert.ThrowsAsync<ResearchMarketDataException>(
                () => new ResearchRunWorkflow().RunAsync(invalidConfiguration, CancellationToken.None));
            Assert.False(Directory.Exists(Path.Combine(invalidDirectory, "store")));

            string unknownAvailabilityConfiguration = WriteConfiguration(unknownAvailabilityDirectory);
            string unknownAvailabilityCsv = await File.ReadAllTextAsync(Path.Combine(unknownAvailabilityDirectory, "fixture.csv"));
            await File.WriteAllTextAsync(
                Path.Combine(unknownAvailabilityDirectory, "fixture.csv"),
                unknownAvailabilityCsv.Replace("2024-01-08T22:00:00Z,fixture-r1", ",fixture-r1", StringComparison.Ordinal),
                new UTF8Encoding(false));
            await Assert.ThrowsAsync<ResearchMarketDataException>(
                () => new ResearchRunWorkflow().RunAsync(unknownAvailabilityConfiguration, CancellationToken.None));
            Assert.False(Directory.Exists(Path.Combine(unknownAvailabilityDirectory, "store")));

            string canceledConfiguration = WriteConfiguration(canceledDirectory);
            using CancellationTokenSource cancellationSource = new();
            ResearchRunWorkflow workflow = new(new CancelingRunner(cancellationSource));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => workflow.RunAsync(canceledConfiguration, cancellationSource.Token));
            string[] recordPaths = Directory.GetFiles(Path.Combine(canceledDirectory, "store"), "*.json", SearchOption.TopDirectoryOnly);
            string executionIdText = Path.GetFileNameWithoutExtension(Assert.Single(recordPaths));
            ExperimentExecutionRecord canceled = await new JsonFileExperimentExecutionStore(Path.Combine(canceledDirectory, "store"))
                .GetAsync(ExperimentExecutionId.Parse(executionIdText), CancellationToken.None);
            Assert.Equal(ExperimentExecutionStatus.Canceled, canceled.Status);
            Assert.Equal(2, canceled.Revision);
            Assert.NotNull(canceled.StartedAtUtc);

            string failedConfiguration = WriteConfiguration(failedDirectory);
            await Assert.ThrowsAsync<ResearchExecutionFailedException>(
                () => new ResearchRunWorkflow(new FailingRunner()).RunAsync(failedConfiguration, CancellationToken.None));
            string[] failedRecordPaths = Directory.GetFiles(Path.Combine(failedDirectory, "store"), "*.json", SearchOption.TopDirectoryOnly);
            string failedExecutionIdText = Path.GetFileNameWithoutExtension(Assert.Single(failedRecordPaths));
            ExperimentExecutionRecord failed = await new JsonFileExperimentExecutionStore(Path.Combine(failedDirectory, "store"))
                .GetAsync(ExperimentExecutionId.Parse(failedExecutionIdText), CancellationToken.None);
            Assert.Equal(ExperimentExecutionStatus.Failed, failed.Status);
            Assert.Equal(2, failed.Revision);
            Assert.Equal("research.execution_failed", failed.FailureInformation!.Code);
        }
        finally
        {
            DeleteDirectory(invalidDirectory);
            DeleteDirectory(unknownAvailabilityDirectory);
            DeleteDirectory(canceledDirectory);
            DeleteDirectory(failedDirectory);
        }
    }

    private static string CreateConfigurationDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"aetherion-a04-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "fixture.csv"), CreateCsv(), new UTF8Encoding(false));
        return directory;
    }

    private static string WriteConfiguration(
        string directory,
        int schemaVersion = 1,
        int[]? horizons = null,
        long randomSeed = 17,
        string modelIdentifier = "constant-price-scaffold",
        string modelVersion = "a0")
    {
        horizons ??= [1, 2, 3, 5];
        string horizonJson = string.Join(", ", horizons.Select(value => value.ToString(CultureInfo.InvariantCulture)));
        string configuration = $$"""
        {
          "schemaVersion": {{schemaVersion}},
          "experimentName": "A0.4 Integration Fixture",
          "marketData": {
            "csvPath": "fixture.csv",
            "instrumentId": "SYNTH,\"QUOTED",
            "symbol": "SYNTH",
            "exchange": "XNAS",
            "currency": "USD",
            "assetType": "Equity",
            "sourceId": "synthetic-fixture",
            "datasetId": "integration-fixture",
            "datasetVersion": "1",
            "adjustmentPolicy": "SplitAdjusted"
          },
          "research": {
            "horizons": [{{horizonJson}}],
            "modelId": "{{modelIdentifier}}",
            "modelVersion": "{{modelVersion}}",
            "modelConfiguration": {},
            "evaluationConfiguration": {},
            "randomSeed": {{randomSeed}},
            "dataAvailableByUtc": "2024-01-09T00:00:00Z"
          },
          "storage": { "directory": "store" }
        }
        """;
        string path = Path.Combine(directory, "config.json");
        File.WriteAllText(path, configuration, new UTF8Encoding(false));
        return path;
    }

    private static string CreateCsv() =>
        "# Aetherion Market Data Fixture v1\n"
        + "SessionDate,Open,High,Low,Close,AdjustedClose,Volume,DataAvailableAtUtc,ProviderRevisionId\n"
        + "2024-01-03,100,102,99,101,101,1000,2024-01-03T22:00:00Z,fixture-r1\n"
        + "2024-01-04,101,103,100,102,102,1100,2024-01-04T22:00:00Z,fixture-r1\n"
        + "2024-01-05,102,104,101,103,103,1200,2024-01-05T22:00:00Z,fixture-r1\n"
        + "2024-01-08,103,105,102,104,104,1300,2024-01-08T22:00:00Z,fixture-r1\n";

    private static string ExtractValue(string output, string prefix) => output
        .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
        .Single(line => line.StartsWith(prefix, StringComparison.Ordinal))[prefix.Length..].Trim();

    private static void DeleteDirectory(string directory)
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"aetherion-a04-export-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }

    private sealed class CancelingRunner(CancellationTokenSource cancellationSource) : IResearchExperimentRunner
    {
        public Task<ResearchExperimentResult> RunAsync(ResearchExperimentRequest request, CancellationToken cancellationToken)
        {
            cancellationSource.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidOperationException("Cancellation should have been observed.");
        }
    }

    private sealed class FailingRunner : IResearchExperimentRunner
    {
        public Task<ResearchExperimentResult> RunAsync(ResearchExperimentRequest request, CancellationToken cancellationToken) =>
            Task.FromException<ResearchExperimentResult>(new InvalidOperationException("Synthetic runner failure."));
    }
}
