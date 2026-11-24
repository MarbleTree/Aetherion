using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aetherion.Application.HistoricalData;
using Aetherion.Application.Research.Historical;
using Aetherion.MarketData.Calendars;
using Aetherion.MarketData.Historical;
using Aetherion.Research.Contracts;

namespace Aetherion.IntegrationTests;

public sealed class HistoricalResearchWorkflowIntegrationTests
{
    [Fact]
    public async Task RetrospectiveWorkflow_ExecutesAllModelsAndHorizons_PersistsVerifiedArtifactsAndRunsCliCommands()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(root, includeAvailability: false);
            string configuration = await WriteResearchConfigurationAsync(root, importId, HistoricalResearchMode.Retrospective);
            using StringWriter runOutput = new();
            int runExit = await AetherionCliHost.RunAsync(["a1", "historical", "run", "--config", configuration], runOutput, CancellationToken.None);
            Assert.Equal(0, runExit);
            Assert.Contains("RESEARCH MODE: RETROSPECTIVE", runOutput.ToString(), StringComparison.Ordinal);
            string runId = Assert.Single(runOutput.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries),
                line => line.StartsWith("Historical research run completed:", StringComparison.Ordinal)).Split(' ')[4];

            HistoricalResearchArtifactStore store = new(
                Path.Combine(root, "research-store"),
                Path.Combine(root, "historical-store"));
            HistoricalResearchStoredRun stored = await store.GetAsync(runId, CancellationToken.None);
            Assert.Equal(HistoricalResearchMode.Retrospective, stored.Report.Experiment.ResearchMode);
            Assert.False(stored.Report.Experiment.CutoffEnforcementPerformed);
            Assert.False(stored.Report.Dataset.AvailabilityMetadataComplete);
            Assert.False(stored.Report.Dataset.HistoricalEvidenceIndependentlyVerified);
            Assert.Equal(150, stored.ForecastLedger.Length);
            Assert.Equal(150, stored.EvaluationLedger.Length);
            Assert.All(stored.ForecastLedger, row => Assert.Null(row.OriginInformationCutoffUtc));
            Assert.Equal(new[] { 1, 2, 3, 4, 5 }, stored.Report.ModelResults.Select(item => item.HorizonTradingSessions).Distinct().Order().ToArray());
            Assert.Contains(stored.Report.ModelResults, item => item.ModelIdentifier == "baseline.naive");
            Assert.Contains(stored.Report.ModelResults, item => item.ModelIdentifier == "baseline.drift");
            Assert.Contains(stored.Report.ModelResults, item => item.ModelIdentifier == "tensorspace.harmonic");
            Assert.Equal(15, stored.Report.ModelResults.Length);
            Assert.All(stored.Report.ModelResults, item => Assert.Equal(item.EligibleOriginCount, item.ForecastAttemptCount));
            Assert.All(stored.EvaluationLedger, row => Assert.Null(row.OutcomeAvailableAtUtc));
            Assert.All(stored.EvaluationLedger.Where(row => row.ObservedAdjustedClose.HasValue), row => Assert.Equal(ForecastOutcomeStatus.RetrospectiveValue, row.OutcomeStatus));
            Assert.Equal(HistoricalResearchArtifactStore.Export(stored), HistoricalResearchArtifactStore.Export(stored));
            Assert.Contains(stored.Report.MatchedCohorts, cohort => cohort.CommonScoreableOriginTargetCount > 0);

            using StringWriter output = new();
            int inspect = await AetherionCliHost.RunAsync(
                ["a1", "historical", "inspect", "--run", runId, "--store", Path.Combine(root, "research-store"), "--historical-data-store", Path.Combine(root, "historical-store")],
                output,
                CancellationToken.None);
            Assert.Equal(0, inspect);
            Assert.Contains("RESEARCH MODE: RETROSPECTIVE", output.ToString(), StringComparison.Ordinal);
            Assert.Contains("Matched three-model cohort", output.ToString(), StringComparison.Ordinal);

            output.GetStringBuilder().Clear();
            int list = await AetherionCliHost.RunAsync(
                ["a1", "historical", "list", "--store", Path.Combine(root, "research-store"), "--historical-data-store", Path.Combine(root, "historical-store")],
                output,
                CancellationToken.None);
            Assert.Equal(0, list);
            Assert.Contains(runId, output.ToString(), StringComparison.Ordinal);

            string exportPath = Path.Combine(root, "historical-export.json");
            int export = await AetherionCliHost.RunAsync(
                ["a1", "historical", "export", "--run", runId, "--store", Path.Combine(root, "research-store"), "--historical-data-store", Path.Combine(root, "historical-store"), "--output", exportPath],
                output,
                CancellationToken.None);
            Assert.Equal(0, export);
            using JsonDocument exportDocument = JsonDocument.Parse(await File.ReadAllBytesAsync(exportPath));
            Assert.Equal("aetherion.a1.historical-research-export.v1", exportDocument.RootElement.GetProperty("schemaId").GetString());

            string artifactDirectory = Path.Combine(root, "research-store", "historical-research", "runs", runId);
            string reportPath = Path.Combine(artifactDirectory, "report.json");
            byte[] reportBytes = await File.ReadAllBytesAsync(reportPath);
            await File.AppendAllTextAsync(reportPath, " ", new UTF8Encoding(false));
            await Assert.ThrowsAsync<CorruptHistoricalResearchArtifactException>(
                () => store.GetAsync(runId, CancellationToken.None));
            await File.WriteAllBytesAsync(reportPath, reportBytes);

            JsonNode report = JsonNode.Parse(reportBytes)!;
            report["modelResults"]![0]!["metrics"]![0]!["value"] = JsonValue.Create(987.0);
            byte[] changedReport = JsonSerializer.SerializeToUtf8Bytes(report, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllBytesAsync(reportPath, changedReport);
            string manifestPath = Path.Combine(artifactDirectory, "manifest.json");
            JsonNode manifest = JsonNode.Parse(await File.ReadAllTextAsync(manifestPath))!;
            JsonObject reportChecksum = Assert.IsType<JsonObject>(Assert.Single(
                manifest["checksums"]!.AsArray(),
                item => item!["name"]!.GetValue<string>() == "report.json"));
            reportChecksum["sha256"] = Convert.ToHexString(SHA256.HashData(changedReport)).ToLowerInvariant();
            await File.WriteAllTextAsync(manifestPath, manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            await Assert.ThrowsAsync<CorruptHistoricalResearchArtifactException>(
                () => store.GetAsync(runId, CancellationToken.None));
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task GetAsync_RejectsRechecksummedReportDescriptionAndInterpretationTampering()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(root, includeAvailability: false, omitSessionIndex: 75);
            string configuration = await WriteResearchConfigurationAsync(root, importId, HistoricalResearchMode.Retrospective);
            HistoricalResearchRunOutcome outcome = await new HistoricalResearchRunWorkflow().RunAsync(configuration, CancellationToken.None);
            string artifactDirectory = Path.Combine(root, "research-store", "historical-research", "runs", outcome.RunId);
            HistoricalResearchArtifactStore store = new(Path.Combine(root, "research-store"), Path.Combine(root, "historical-store"));
            byte[] originalReport = await File.ReadAllBytesAsync(Path.Combine(artifactDirectory, "report.json"));
            byte[] originalManifest = await File.ReadAllBytesAsync(Path.Combine(artifactDirectory, "manifest.json"));
            Action<JsonNode>[] mutations =
            [
                report => report["dataset"]!["observationCount"] = report["dataset"]!["observationCount"]!.GetValue<int>() + 1,
                report => report["dataset"]!["firstSession"] = "2022-01-03",
                report => report["dataset"]!["lastSession"] = "2026-01-03",
                report => report["dataset"]!["qualityWarningCount"] = report["dataset"]!["qualityWarningCount"]!.GetValue<int>() + 1,
                report => report["dataset"]!["missingTradingSessionCount"] = report["dataset"]!["missingTradingSessionCount"]!.GetValue<int>() + 1,
                report => report["dataset"]!["rejectedRowCount"] = report["dataset"]!["rejectedRowCount"]!.GetValue<int>() + 1,
                report => report["dataset"]!["qualityFindings"]!.AsArray().Add(new JsonObject { ["code"] = "tampered", ["message"] = "forged diagnostic" }),
                report => report["methodologicalLimitations"]!.AsArray().RemoveAt(0),
                report => report["interpretationGuidance"]![0] = "TensorSpace harmonic forecasting guarantees profitable trades.",
                report => SetMetricValue(report, "meanAbsoluteError", 987.0),
                report => SetMetricValue(report, "rootMeanSquaredError", 987.0),
                report => SetMetricValue(report, "directionalAccuracy", 987.0),
                report => report["matchedCohorts"]![0]!["models"]![0]!["meanAbsoluteError"]!["value"] = 987.0
            ];

            foreach (Action<JsonNode> mutate in mutations)
            {
                await RewriteReportAndChecksumAsync(artifactDirectory, mutate);
                try
                {
                    await Assert.ThrowsAsync<CorruptHistoricalResearchArtifactException>(
                        () => store.GetAsync(outcome.RunId, CancellationToken.None));
                }
                finally
                {
                    await File.WriteAllBytesAsync(Path.Combine(artifactDirectory, "report.json"), originalReport);
                    await File.WriteAllBytesAsync(Path.Combine(artifactDirectory, "manifest.json"), originalManifest);
                }
            }

            HistoricalResearchStoredRun validRun = await store.GetAsync(outcome.RunId, CancellationToken.None);
            Assert.Equal(importId, validRun.Report.Dataset.HistoricalImportId);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task GetAsync_RejectsSubstitutedAndMissingReferencedHistoricalImports()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(root, includeAvailability: false);
            string replacementImportId = await ImportFixtureAsync(root, includeAvailability: false, alterPricesFromIndex: 85);
            string configuration = await WriteResearchConfigurationAsync(root, importId, HistoricalResearchMode.Retrospective);
            HistoricalResearchRunOutcome outcome = await new HistoricalResearchRunWorkflow().RunAsync(configuration, CancellationToken.None);
            HistoricalResearchArtifactStore store = new(Path.Combine(root, "research-store"), Path.Combine(root, "historical-store"));
            HistoricalResearchStoredRun validRun = await store.GetAsync(outcome.RunId, CancellationToken.None);
            Assert.Equal(importId, validRun.Report.Dataset.HistoricalImportId);

            string importsDirectory = Path.Combine(root, "historical-store", "historical-data", "imports");
            string referencedImportDirectory = Path.Combine(importsDirectory, importId);
            string replacementImportDirectory = Path.Combine(importsDirectory, replacementImportId);
            Directory.Delete(referencedImportDirectory, recursive: true);
            Directory.Move(replacementImportDirectory, referencedImportDirectory);
            HistoricalResearchArtifactStoreException substituted = await Assert.ThrowsAsync<HistoricalResearchArtifactStoreException>(
                () => store.GetAsync(outcome.RunId, CancellationToken.None));
            Assert.Contains(importId, substituted.Message, StringComparison.Ordinal);
            Assert.Contains("could not be located or verified", substituted.Message, StringComparison.Ordinal);

            Directory.Delete(referencedImportDirectory, recursive: true);
            HistoricalResearchArtifactStoreException missing = await Assert.ThrowsAsync<HistoricalResearchArtifactStoreException>(
                () => store.GetAsync(outcome.RunId, CancellationToken.None));
            Assert.Contains(importId, missing.Message, StringComparison.Ordinal);
            Assert.Contains("could not be located or verified", missing.Message, StringComparison.Ordinal);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task StrictWorkflow_EnforcesDeclaredCutoffsWithoutClaimingIndependentVerification()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(root, includeAvailability: true);
            string configuration = await WriteResearchConfigurationAsync(root, importId, HistoricalResearchMode.StrictPointInTime);
            HistoricalResearchRunOutcome outcome = await new HistoricalResearchRunWorkflow().RunAsync(configuration, CancellationToken.None);

            Assert.Equal(HistoricalResearchMode.StrictPointInTime, outcome.Execution.Report.Experiment.ResearchMode);
            Assert.True(outcome.Execution.Report.Experiment.CutoffEnforcementPerformed);
            Assert.True(outcome.Execution.Report.Experiment.AvailabilityMetadataSupplied);
            Assert.True(outcome.Execution.Report.Dataset.AvailabilityMetadataComplete);
            Assert.False(outcome.Execution.Report.Experiment.IndependentHistoricalEvidenceVerified);
            Assert.False(outcome.Execution.Report.Dataset.HistoricalEvidenceIndependentlyVerified);
            Assert.All(outcome.Execution.ForecastLedger, row => Assert.NotNull(row.OriginInformationCutoffUtc));
            Assert.All(outcome.Execution.EvaluationLedger, row => Assert.NotNull(row.OriginInformationCutoffUtc));
            Assert.All(outcome.Execution.EvaluationLedger.Where(row => row.OutcomeStatus == ForecastOutcomeStatus.Available), row => Assert.NotNull(row.OutcomeAvailableAtUtc));
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task RetrospectiveWorkflow_PreservesUnknownSourceRetrievalTimeThroughArtifacts()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(
                root,
                includeAvailability: false,
                includeSourceRetrievedAt: false);
            HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(Path.Combine(root, "historical-store"))
                .GetAsync(importId, CancellationToken.None);
            HistoricalResearchRunConfiguration configuration = await LoadRetrospectiveConfigurationAsync(root, importId);
            HistoricalResearchDataset dataset = new HistoricalResearchDatasetAdapter().Adapt(imported, configuration);

            Assert.Null(imported.Result.Specification.SourceRetrievedAtUtc);
            Assert.Null(dataset.Snapshot.Provenance.RetrievedAtUtc);
            Assert.All(dataset.Snapshot.Bars, bar => Assert.Null(bar.Provenance?.RetrievedAtUtc));
            Assert.Equal(imported.ImportedAtUtc, dataset.Snapshot.CreatedAtUtc);

            JsonElement snapshotJson = JsonSerializer.SerializeToElement(dataset.Snapshot);
            Assert.Equal(JsonValueKind.Null, snapshotJson.GetProperty("Provenance").GetProperty("RetrievedAtUtc").ValueKind);
            Assert.Equal(JsonValueKind.Null, snapshotJson.GetProperty("Bars")[0].GetProperty("Provenance").GetProperty("RetrievedAtUtc").ValueKind);

            HistoricalResearchRunOutcome outcome = await new HistoricalResearchRunWorkflow().RunAsync(
                await WriteResearchConfigurationAsync(root, importId, HistoricalResearchMode.Retrospective),
                CancellationToken.None);
            HistoricalResearchArtifactStore store = new(Path.Combine(root, "research-store"), Path.Combine(root, "historical-store"));
            HistoricalResearchStoredRun stored = await store.GetAsync(outcome.RunId, CancellationToken.None);

            Assert.Null(stored.Specification.Data.SourceRetrievedAtUtc);
            Assert.Null(stored.Report.Dataset.SourceRetrievedAtUtc);
            Assert.Contains(stored.Report.MethodologicalLimitations, item => item.Contains("Source retrieval time is unknown", StringComparison.Ordinal));
            Assert.Contains(stored.Report.MethodologicalLimitations, item => item.Contains("Historical per-observation availability is unknown", StringComparison.Ordinal));
            Assert.Contains(stored.Report.MethodologicalLimitations, item => item.Contains("no retrieval timestamp or historical availability timestamp was inferred or fabricated", StringComparison.Ordinal));

            using StringWriter inspectOutput = new();
            int inspectExit = await AetherionCliHost.RunAsync(
                ["a1", "historical", "inspect", "--run", outcome.RunId, "--store", Path.Combine(root, "research-store"), "--historical-data-store", Path.Combine(root, "historical-store")],
                inspectOutput,
                CancellationToken.None);
            Assert.Equal(0, inspectExit);
            Assert.Contains("Source retrieval time: UNKNOWN", inspectOutput.ToString(), StringComparison.Ordinal);

            string runDirectory = Path.Combine(root, "research-store", "historical-research", "runs", outcome.RunId);
            using JsonDocument specificationDocument = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(runDirectory, "specification.json")));
            Assert.Equal(JsonValueKind.Null, specificationDocument.RootElement.GetProperty("specification").GetProperty("sourceRetrievedAtUtc").ValueKind);
            using JsonDocument reportDocument = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(runDirectory, "report.json")));
            Assert.Equal(JsonValueKind.Null, reportDocument.RootElement.GetProperty("dataset").GetProperty("sourceRetrievedAtUtc").ValueKind);
            using JsonDocument manifestDocument = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(runDirectory, "manifest.json")));
            Assert.False(manifestDocument.RootElement.TryGetProperty("sourceRetrievedAtUtc", out _));
            using JsonDocument exportDocument = JsonDocument.Parse(HistoricalResearchArtifactStore.Export(stored));
            Assert.Equal(JsonValueKind.Null, exportDocument.RootElement.GetProperty("specification").GetProperty("specification").GetProperty("sourceRetrievedAtUtc").ValueKind);
            Assert.Equal(JsonValueKind.Null, exportDocument.RootElement.GetProperty("report").GetProperty("dataset").GetProperty("sourceRetrievedAtUtc").ValueKind);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task RetrospectiveAdmission_RejectsStructurallyInvalidImport()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(root, includeAvailability: false, includeSourceRetrievedAt: false, invalidOhlc: true);
            HistoricalResearchRunConfiguration configuration = await LoadRetrospectiveConfigurationAsync(root, importId);
            HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(Path.Combine(root, "historical-store"))
                .GetAsync(importId, CancellationToken.None);

            HistoricalResearchAdmissionException exception = Assert.Throws<HistoricalResearchAdmissionException>(
                () => new HistoricalResearchDatasetAdapter().Adapt(imported, configuration));

            Assert.Contains("structurally invalid", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task RetrospectiveAdmission_RejectsMissingUsableAdjustedClose()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(
                root,
                includeAvailability: false,
                includeSourceRetrievedAt: false,
                priceAdjustmentPolicy: "Unknown");
            HistoricalResearchRunConfiguration configuration = await LoadRetrospectiveConfigurationAsync(root, importId);
            HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(Path.Combine(root, "historical-store"))
                .GetAsync(importId, CancellationToken.None);

            HistoricalResearchAdmissionException exception = Assert.Throws<HistoricalResearchAdmissionException>(
                () => new HistoricalResearchDatasetAdapter().Adapt(imported, configuration));

            Assert.Contains("semantically usable normalized adjusted close", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Theory]
    [InlineData("instrument")]
    [InlineData("calendar")]
    public async Task RetrospectiveAdmission_RejectsConfiguredIdentityMismatch(string mismatch)
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(root, includeAvailability: false, includeSourceRetrievedAt: false);
            string configurationPath = await WriteResearchConfigurationAsync(
                root,
                importId,
                HistoricalResearchMode.Retrospective,
                expectedInstrumentId: mismatch == "instrument" ? "US:NASDAQ:OTHER" : null,
                calendarIdentifier: mismatch == "calendar" ? "other-calendar" : null);
            HistoricalResearchRunConfiguration configuration = await HistoricalResearchRunConfiguration.LoadAsync(configurationPath, CancellationToken.None);
            HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(Path.Combine(root, "historical-store"))
                .GetAsync(importId, CancellationToken.None);

            HistoricalResearchAdmissionException exception = Assert.Throws<HistoricalResearchAdmissionException>(
                () => new HistoricalResearchDatasetAdapter().Adapt(imported, configuration));

            Assert.Contains(mismatch == "instrument" ? "instrument identity" : "calendar identity", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Theory]
    [InlineData("source")]
    [InlineData("market")]
    [InlineData("time-zone")]
    public async Task RetrospectiveAdmission_RejectsMissingUnrelatedProvenance(string missingField)
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(
                root,
                includeAvailability: false,
                includeSourceRetrievedAt: false,
                sourceIdentifier: missingField == "source" ? null : "synthetic-integration-fixture-not-market-data",
                declaredMarket: missingField == "market" ? null : "NYSE",
                declaredTimeZoneId: missingField == "time-zone" ? null : "America/New_York");
            HistoricalResearchRunConfiguration configuration = await LoadRetrospectiveConfigurationAsync(root, importId);
            HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(Path.Combine(root, "historical-store"))
                .GetAsync(importId, CancellationToken.None);

            HistoricalResearchAdmissionException exception = Assert.Throws<HistoricalResearchAdmissionException>(
                () => new HistoricalResearchDatasetAdapter().Adapt(imported, configuration));

            Assert.Contains("compatible dataset", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task StrictAdmission_RejectsUnknownSourceRetrievalTimeEvenWhenAvailabilityIsComplete()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(
                root,
                includeAvailability: true,
                includeSourceRetrievedAt: false);
            HistoricalResearchRunConfiguration configuration = await HistoricalResearchRunConfiguration.LoadAsync(
                await WriteResearchConfigurationAsync(root, importId, HistoricalResearchMode.StrictPointInTime),
                CancellationToken.None);
            HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(Path.Combine(root, "historical-store"))
                .GetAsync(importId, CancellationToken.None);

            HistoricalResearchAdmissionException exception = Assert.Throws<HistoricalResearchAdmissionException>(
                () => new HistoricalResearchDatasetAdapter().Adapt(imported, configuration));

            Assert.Contains("source retrieval time", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task StrictAdmission_RejectsUnknownAvailabilityAndFingerprintIgnoresOperationalImportId()
    {
        string root = CreateDirectory();
        try
        {
            string importId = await ImportFixtureAsync(root, includeAvailability: false);
            string configurationPath = await WriteResearchConfigurationAsync(root, importId, HistoricalResearchMode.StrictPointInTime);
            HistoricalResearchRunConfiguration configuration = await HistoricalResearchRunConfiguration.LoadAsync(configurationPath, CancellationToken.None);
            HistoricalDatasetStoredImport stored = await new HistoricalDatasetArtifactStore(Path.Combine(root, "historical-store"))
                .GetAsync(importId, CancellationToken.None);
            HistoricalResearchAdmissionException exception = Assert.Throws<HistoricalResearchAdmissionException>(
                () => new HistoricalResearchDatasetAdapter().Adapt(stored, configuration));
            Assert.Contains("complete explicit availability metadata", exception.Message, StringComparison.Ordinal);

            string secondImportId = await ImportFixtureAsync(root, includeAvailability: false);
            HistoricalDatasetStoredImport secondStored = await new HistoricalDatasetArtifactStore(Path.Combine(root, "historical-store"))
                .GetAsync(secondImportId, CancellationToken.None);
            HistoricalResearchRunConfiguration firstRetrospectiveConfiguration = await LoadRetrospectiveConfigurationAsync(root, importId);
            HistoricalResearchRunConfiguration secondConfiguration = await LoadRetrospectiveConfigurationAsync(root, secondImportId);
            HistoricalResearchDataset firstDataset = new HistoricalResearchDatasetAdapter().Adapt(stored, firstRetrospectiveConfiguration);
            HistoricalResearchDataset secondDataset = new HistoricalResearchDatasetAdapter().Adapt(secondStored, secondConfiguration);
            HistoricalResearchExperimentSpecification firstSpecification = HistoricalResearchExperimentSpecification.Create(firstRetrospectiveConfiguration, firstDataset);
            HistoricalResearchExperimentSpecification secondSpecification = HistoricalResearchExperimentSpecification.Create(secondConfiguration, secondDataset);
            Assert.Equal(stored.Result.ResearchFingerprint, secondStored.Result.ResearchFingerprint);
            Assert.Equal(firstSpecification.ResearchFingerprint, secondSpecification.ResearchFingerprint);
            Assert.NotEqual(firstSpecification.Data.HistoricalImportId, secondSpecification.Data.HistoricalImportId);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task RetrospectiveExecution_ExcludesFuturePriceChangesAndNeverInterpolatesMissingSessions()
    {
        string root = CreateDirectory();
        try
        {
            string originalImportId = await ImportFixtureAsync(root, includeAvailability: false);
            string changedFutureImportId = await ImportFixtureAsync(root, includeAvailability: false, alterPricesFromIndex: 85);
            HistoricalResearchRunConfiguration originalConfiguration = await HistoricalResearchRunConfiguration.LoadAsync(
                await WriteResearchConfigurationAsync(root, originalImportId, HistoricalResearchMode.Retrospective),
                CancellationToken.None);
            HistoricalResearchRunConfiguration changedConfiguration = await HistoricalResearchRunConfiguration.LoadAsync(
                await WriteResearchConfigurationAsync(root, changedFutureImportId, HistoricalResearchMode.Retrospective),
                CancellationToken.None);
            HistoricalDatasetArtifactStore importStore = new(Path.Combine(root, "historical-store"));
            HistoricalResearchDatasetAdapter adapter = new();
            HistoricalResearchDataset originalDataset = adapter.Adapt(await importStore.GetAsync(originalImportId, CancellationToken.None), originalConfiguration);
            HistoricalResearchDataset changedDataset = adapter.Adapt(await importStore.GetAsync(changedFutureImportId, CancellationToken.None), changedConfiguration);
            HistoricalResearchExecution original = await new HistoricalResearchExecutor().ExecuteAsync(originalConfiguration, originalDataset);
            HistoricalResearchExecution changed = await new HistoricalResearchExecutor().ExecuteAsync(changedConfiguration, changedDataset);
            Assert.Equal(
                original.ForecastLedger.Select(row => (row.ModelIdentifier, row.OriginSession, row.HorizonTradingSessions, row.ForecastStatus, row.PredictedAdjustedClose)),
                changed.ForecastLedger.Select(row => (row.ModelIdentifier, row.OriginSession, row.HorizonTradingSessions, row.ForecastStatus, row.PredictedAdjustedClose)));

            string missingImportId = await ImportFixtureAsync(root, includeAvailability: false, omitSessionIndex: 75);
            HistoricalResearchRunConfiguration missingConfiguration = await HistoricalResearchRunConfiguration.LoadAsync(
                await WriteResearchConfigurationAsync(root, missingImportId, HistoricalResearchMode.Retrospective),
                CancellationToken.None);
            HistoricalResearchDataset missingDataset = adapter.Adapt(await importStore.GetAsync(missingImportId, CancellationToken.None), missingConfiguration);
            HistoricalResearchExecution missing = await new HistoricalResearchExecutor().ExecuteAsync(missingConfiguration, missingDataset);
            Assert.Contains(missing.ForecastLedger, row =>
                !row.OriginEligible
                && row.Diagnostics.Any(diagnostic => diagnostic.Code == "historical.research.training_window.incomplete"));
            Assert.DoesNotContain(missing.ForecastLedger, row =>
                row.OriginSession > missing.Dataset.Snapshot.Bars[75].SessionDate
                && row.OriginEligible);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    private static async Task<string> ImportFixtureAsync(
        string root,
        bool includeAvailability,
        int? alterPricesFromIndex = null,
        int? omitSessionIndex = null,
        bool includeSourceRetrievedAt = true,
        bool invalidOhlc = false,
        string priceAdjustmentPolicy = "SplitAdjusted",
        string? sourceIdentifier = "synthetic-integration-fixture-not-market-data",
        string? declaredMarket = "NYSE",
        string? declaredTimeZoneId = "America/New_York")
    {
        string csvPath = Path.Combine(root, "synthetic.csv");
        string importConfigurationPath = Path.Combine(root, $"import-{Guid.NewGuid():N}.json");
        string storePath = Path.Combine(root, "historical-store");
        UsEquityTradingCalendar calendar = new("NYSE");
        DateOnly firstSession = new(2023, 1, 3);
        List<DateOnly> sessions = [firstSession];
        for (int index = 1; index < 130; index++)
        {
            sessions.Add(calendar.NextTradingSession(sessions[^1]));
        }

        StringBuilder csv = new();
        csv.Append(includeAvailability
            ? "Date,Open,High,Low,Close,AdjustedClose,Volume,DataAvailableAtUtc,ProviderRevisionId\n"
            : "Date,Open,High,Low,Close,AdjustedClose,Volume\n");
        for (int index = 0; index < sessions.Count; index++)
        {
            if (index == omitSessionIndex)
            {
                continue;
            }

            decimal price = 100m + (index * 0.12m) + (decimal)Math.Sin(index * 0.17) * 2m;
            if (alterPricesFromIndex.HasValue && index >= alterPricesFromIndex.Value)
            {
                price += 500m;
            }
            string value = price.ToString("0.0000", CultureInfo.InvariantCulture);
            string openValue = invalidOhlc && index == 10
                ? (price + 2m).ToString("0.0000", CultureInfo.InvariantCulture)
                : value;
            string date = sessions[index].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            csv.Append(date).Append(',').Append(openValue).Append(',').Append(value).Append(',').Append(value).Append(',').Append(value).Append(',').Append(value).Append(",1000");
            if (includeAvailability)
            {
                DateTimeOffset availability = new(sessions[index].ToDateTime(new TimeOnly(22, 0), DateTimeKind.Utc));
                csv.Append(',').Append(availability.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)).Append(",rev-").Append(index.ToString(CultureInfo.InvariantCulture));
            }

            csv.Append('\n');
        }

        await File.WriteAllTextAsync(csvPath, csv.ToString(), new UTF8Encoding(false));
        object importConfiguration = new
        {
            schemaId = HistoricalDatasetImportConfigurationLoader.SchemaIdentifier,
            schemaVersion = 1,
            sourceCsvPath = Path.GetFileName(csvPath),
            storageDirectory = "historical-store",
            specification = new
            {
                datasetIdentifier = "synthetic-historical-integration-fixture",
                instrument = new { instrumentId = "US:NYSE:DEMO", symbol = "DEMO", exchange = "NYSE", currency = "USD", assetType = "Equity" },
                sourceIdentifier,
                sourceFormat = "csv",
                sourceFormatVersion = "1",
                sourceFilename = "synthetic.csv",
                declaredMarket,
                declaredTimeZoneId,
                priceAdjustmentPolicy,
                volumeAdjustmentPolicy = "Raw",
                providerRevisionIdentifier = (string?)null,
                providerAdjustmentMethodology = (string?)null,
                providerVolumeAdjustmentMethodology = (string?)null,
                sourceRetrievedAtUtc = includeSourceRetrievedAt ? "2025-01-01T00:00:00Z" : null,
                availabilityPolicy = includeAvailability ? "ExplicitPerObservation" : "UnknownHistoricalAvailability",
                calendarIdentifier = HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
                calendarVersion = HistoricalImportCalendarResolver.UsEquityCalendarVersion,
                missingSessionPolicy = omitSessionIndex.HasValue ? "Warn" : "RejectImport",
                duplicateSessionPolicy = "RejectImport",
                invalidRowPolicy = "RejectImport",
                importAdjustedCloseColumn = true,
                importAvailabilityColumn = includeAvailability,
                importProviderRevisionColumn = includeAvailability,
                closeEqualsAdjustedCloseDeclared = false,
                exceptionalCalendarClosures = Array.Empty<string>(),
                importSchemaVersion = 1
            }
        };
        await File.WriteAllTextAsync(importConfigurationPath, JsonSerializer.Serialize(importConfiguration), new UTF8Encoding(false));
        HistoricalDatasetImportOutcome outcome = await new HistoricalDatasetImportWorkflow().ImportAsync(importConfigurationPath, CancellationToken.None);
        return outcome.StoredImport.ImportId;
    }

    private static async Task<string> WriteResearchConfigurationAsync(
        string root,
        string importId,
        HistoricalResearchMode mode,
        string? expectedInstrumentId = null,
        string? calendarIdentifier = null)
    {
        HistoricalResearchRunConfigurationMetadata metadata = GetFixtureRange();
        object configuration = new
        {
            schemaVersion = 1,
            historicalDataStore = "historical-store",
            historicalImportId = importId,
            researchStore = "research-store",
            expectedInstrumentId = expectedInstrumentId ?? "US:NYSE:DEMO",
            calendar = new
            {
                identifier = calendarIdentifier ?? HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
                version = HistoricalImportCalendarResolver.UsEquityCalendarVersion
            },
            researchMode = mode.ToString(),
            originStartSession = metadata.OriginStartSession.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            originEndSession = metadata.OriginEndSession.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            originStrideTradingSessions = 1,
            evaluationStartSession = metadata.EvaluationStartSession.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            evaluationEndSession = metadata.EvaluationEndSession.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            horizons = new[] { 1, 2, 3, 4, 5 },
            trainingWindow = new { mode = "Expanding", minimumObservationCount = 60, maximumLookbackTradingSessions = (int?)null, missingSessionBehavior = "RejectWindow" },
            evaluation = new { metrics = new[] { "MeanAbsoluteError", "RootMeanSquaredError", "DirectionalAccuracy", "RelativeMaeVsNaive" }, missingOutcomePolicy = "RetainAsUnscored", directionalAccuracyTiePolicy = "CountAsIncorrect", relativeMetricDenominatorPolicy = "MarkUndefinedWhenNaiveMaeIsZero" },
            evaluationAsOfPolicy = mode == HistoricalResearchMode.StrictPointInTime ? "ExplicitUtcTimestamp" : "RetrospectiveImportedSnapshot",
            evaluationAsOfUtc = mode == HistoricalResearchMode.StrictPointInTime ? "2025-02-01T00:00:00Z" : null,
            acceptQualityWarnings = true,
            models = new object[]
            {
                new { identifier = "baseline.naive", version = "1.0", configuration = new { } },
                new { identifier = "baseline.drift", version = "1.0", configuration = new { } },
                new { identifier = "tensorspace.harmonic", version = "1.0", configuration = new { schemaVersion = 1, frequencyCyclesPerSession = 0.05, includeLinearTrend = true, minimumObservations = 60, maximumConditionNumber = 10000000, relativeTolerance = 1e-8, absoluteTolerance = 1e-10 } }
            }
        };
        string path = Path.Combine(root, $"research-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(configuration), new UTF8Encoding(false));
        return path;
    }

    private static async Task<HistoricalResearchRunConfiguration> LoadRetrospectiveConfigurationAsync(string root, string importId) =>
        await HistoricalResearchRunConfiguration.LoadAsync(
            await WriteResearchConfigurationAsync(root, importId, HistoricalResearchMode.Retrospective),
            CancellationToken.None);

    private static void SetMetricValue(JsonNode report, string metricName, double value)
    {
        JsonNode metric = report["modelResults"]!.AsArray()
            .SelectMany(result => result!["metrics"]!.AsArray())
            .First(item => string.Equals(item!["metric"]!.GetValue<string>(), metricName, StringComparison.Ordinal))!;
        metric["value"] = value;
    }

    private static async Task RewriteReportAndChecksumAsync(string artifactDirectory, Action<JsonNode> mutate)
    {
        string reportPath = Path.Combine(artifactDirectory, "report.json");
        string manifestPath = Path.Combine(artifactDirectory, "manifest.json");
        JsonNode report = JsonNode.Parse(await File.ReadAllBytesAsync(reportPath))!;
        mutate(report);
        byte[] reportBytes = JsonSerializer.SerializeToUtf8Bytes(report, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllBytesAsync(reportPath, reportBytes);
        JsonNode manifest = JsonNode.Parse(await File.ReadAllBytesAsync(manifestPath))!;
        JsonObject reportChecksum = Assert.IsType<JsonObject>(Assert.Single(
            manifest["checksums"]!.AsArray(),
            item => item!["name"]!.GetValue<string>() == "report.json"));
        reportChecksum["sha256"] = Convert.ToHexString(SHA256.HashData(reportBytes)).ToLowerInvariant();
        await File.WriteAllTextAsync(manifestPath, manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    private static HistoricalResearchRunConfigurationMetadata GetFixtureRange()
    {
        UsEquityTradingCalendar calendar = new("NYSE");
        DateOnly start = new(2023, 1, 3);
        DateOnly originStart = start;
        for (int index = 0; index < 70; index++) originStart = calendar.NextTradingSession(originStart);
        DateOnly originEnd = originStart;
        for (int index = 0; index < 9; index++) originEnd = calendar.NextTradingSession(originEnd);
        DateOnly evaluationStart = calendar.NextTradingSession(originStart);
        DateOnly evaluationEnd = originEnd;
        for (int index = 0; index < 5; index++) evaluationEnd = calendar.NextTradingSession(evaluationEnd);
        return new HistoricalResearchRunConfigurationMetadata(originStart, originEnd, evaluationStart, evaluationEnd);
    }

    private static string CreateDirectory()
    {
        string root = Path.Combine(Path.GetTempPath(), $"aetherion-historical-research-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        return root;
    }

    private static void DeleteDirectory(string root)
    {
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
    }

    private sealed record HistoricalResearchRunConfigurationMetadata(
        DateOnly OriginStartSession,
        DateOnly OriginEndSession,
        DateOnly EvaluationStartSession,
        DateOnly EvaluationEndSession);
}
