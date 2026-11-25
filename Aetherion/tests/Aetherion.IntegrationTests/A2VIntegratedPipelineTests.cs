using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Aetherion.Application.HistoricalData;
using Aetherion.Application.Research.Historical;
using Aetherion.MarketData.Calendars;
using Aetherion.MarketData.Conversion;
using Aetherion.MarketData.Historical;
using Aetherion.Research.Contracts;
using Aetherion.Visualization;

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
        string CanonicalCsvPath,
        string ReplayJsonPath,
        string ComparisonCsvPath,
        string MetricsCsvPath,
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
            Assert.Equal(sourceSha256, manifestRoot.GetProperty("source").GetProperty("sha256").GetString());
            Assert.Equal(canonicalCsvSha256, manifestRoot.GetProperty("canonicalCsvSha256").GetString());
            Assert.Equal(Hash(await File.ReadAllBytesAsync(conversionReportPath)), manifestRoot.GetProperty("conversionReport").GetProperty("sha256").GetString());
            PackageArtifact importConfigurationArtifact = first.Artifacts.Single(item => item.Path == "config/import-config.json");
            using JsonDocument importConfiguration = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(first.OutputDirectory, importConfigurationArtifact.Path.Replace('/', Path.DirectorySeparatorChar))));
            JsonElement importSpecification = importConfiguration.RootElement.GetProperty("specification");
            Assert.Equal("ProviderDefined", importSpecification.GetProperty("priceAdjustmentPolicy").GetString());
            Assert.Equal("Unknown", importSpecification.GetProperty("volumeAdjustmentPolicy").GetString());
            Assert.Equal("UnknownHistoricalAvailability", importSpecification.GetProperty("availabilityPolicy").GetString());
            Assert.Equal(JsonValueKind.Null, importSpecification.GetProperty("providerRevisionIdentifier").ValueKind);
            Assert.Equal(JsonValueKind.Null, importSpecification.GetProperty("providerVolumeAdjustmentMethodology").ValueKind);
            Assert.False(importSpecification.GetProperty("closeEqualsAdjustedCloseDeclared").GetBoolean());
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
    public async Task PipelineCleanupFailure_DoesNotObscureOriginalFailure()
    {
        string directory = NewDirectory();
        try
        {
            string sourcePath = (await WriteYahooSourceAsync(directory)).SourcePath;
            string configurationPath = await WriteReplayConfigurationAsync(directory, "providerSource", sourcePath: Path.GetFileName(sourcePath));
            using StringWriter output = new();

            int exitCode = await RunReplayWithHooksAsync(
                configurationPath,
                output,
                CancellationToken.None,
                new A2VPipelineTestHooks(
                    BeforeRendering: _ => throw new IOException("Synthetic rendering failure."),
                    StagingCleanupFailure: _ => new IOException("Synthetic cleanup failure.")));

            Assert.Equal(4, exitCode);
            Assert.Contains("Pipeline stage 'render' failed: Synthetic rendering failure.", output.ToString(), StringComparison.Ordinal);
            Assert.Contains("Staging cleanup also failed: Synthetic cleanup failure.", output.ToString(), StringComparison.Ordinal);
            Assert.Single(Directory.GetDirectories(Path.Combine(directory, "results", "SYNTH"), "*.staging", SearchOption.TopDirectoryOnly));
            Assert.Empty(Directory.GetDirectories(Path.Combine(directory, "results", "SYNTH"), "replay-*", SearchOption.TopDirectoryOnly));
    }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task ProviderReplay_HeldOutMutationPreservesForecastsAndTrainingHistoryButChangesOutcomes()
    {
        string directory = NewDirectory();
        try
        {
            string sourcePath = (await WriteYahooSourceAsync(directory)).SourcePath;
            string configurationPath = await WriteReplayConfigurationAsync(directory, "providerSource", sourcePath: Path.GetFileName(sourcePath));
            ReplayPackage original = await RunReplayAsync(configurationPath);

            string mutatedDirectory = Path.Combine(directory, "mutated");
            Directory.CreateDirectory(mutatedDirectory);
            string mutatedSource = (await WriteYahooSourceAsync(mutatedDirectory, heldOutPriceDelta: 25m)).SourcePath;
            File.Copy(mutatedSource, sourcePath, overwrite: true);
            ReplayPackage mutated = await RunReplayAsync(configurationPath);

            using JsonDocument originalReplay = JsonDocument.Parse(await File.ReadAllBytesAsync(original.ReplayJsonPath));
            using JsonDocument mutatedReplay = JsonDocument.Parse(await File.ReadAllBytesAsync(mutated.ReplayJsonPath));
            JsonElement originalRoot = originalReplay.RootElement;
            JsonElement mutatedRoot = mutatedReplay.RootElement;
            Assert.Equal(original.ForecastOrigin, mutated.ForecastOrigin);
            Assert.Equal(original.TargetDates, mutated.TargetDates);
            Assert.Equal(ForecastValues(originalRoot), ForecastValues(mutatedRoot));
            Assert.Equal(ModelConfigurations(originalRoot), ModelConfigurations(mutatedRoot));
            Assert.Equal(TrainingInputRows(original.CanonicalCsvPath, original.ForecastOrigin), TrainingInputRows(mutated.CanonicalCsvPath, mutated.ForecastOrigin));
            Assert.Equal(HistoricalPricesThroughOrigin(originalRoot), HistoricalPricesThroughOrigin(mutatedRoot));
            Assert.NotEqual(TargetOutcomes(originalRoot), TargetOutcomes(mutatedRoot));
            Assert.NotEqual(ForecastErrors(originalRoot), ForecastErrors(mutatedRoot));

            ForecastReplayChartData originalChart = BuildOverviewData(originalRoot);
            ForecastReplayChartData mutatedChart = BuildOverviewData(mutatedRoot);
            Assert.Equal(MovingAveragePointsThroughOrigin(originalChart, original.ForecastOrigin),
                MovingAveragePointsThroughOrigin(mutatedChart, mutated.ForecastOrigin));
            Assert.NotEqual(MovingAveragePointsAfterOrigin(originalChart, original.ForecastOrigin),
                MovingAveragePointsAfterOrigin(mutatedChart, mutated.ForecastOrigin));

            using JsonDocument originalManifest = JsonDocument.Parse(await File.ReadAllBytesAsync(original.ManifestPath));
            using JsonDocument mutatedManifest = JsonDocument.Parse(await File.ReadAllBytesAsync(mutated.ManifestPath));
            Assert.NotEqual(originalManifest.RootElement.GetProperty("source").GetProperty("sha256").GetString(),
                mutatedManifest.RootElement.GetProperty("source").GetProperty("sha256").GetString());
            Assert.NotEqual(original.HistoricalImportFingerprint, mutated.HistoricalImportFingerprint);
            Assert.NotEqual(original.HistoricalResearchFingerprint, mutated.HistoricalResearchFingerprint);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task PipelinePublicationFailures_CleanStagingAndPreservePersistedResearchArtifacts()
    {
        (string Name, string ExpectedStage, Func<A2VPipelineTestHooks> Hooks)[] failures =
        [
            ("render", "render", () => new A2VPipelineTestHooks(BeforeRendering: _ => throw new IOException("Synthetic rendering failure."))),
            ("manifest-construction", "manifest", () => new A2VPipelineTestHooks(BeforeManifestConstruction: () => throw new A2VPipelineStageException("manifest", "Synthetic manifest construction failure."))),
            ("manifest-verification", "manifest", () => new A2VPipelineTestHooks(BeforeArtifactVerification: staging => File.WriteAllText(Directory.GetFiles(staging, "*_market_data.csv").Single(), "corrupted"))),
            ("publication", "publish", () => new A2VPipelineTestHooks(BeforePublication: _ => throw new A2VPipelineStageException("publish", "Synthetic publication failure.")))
        ];

        foreach ((string name, string expectedStage, Func<A2VPipelineTestHooks> createHooks) in failures)
        {
            string directory = NewDirectory();
            try
            {
                string sourcePath = (await WriteYahooSourceAsync(directory)).SourcePath;
                string configurationPath = await WriteReplayConfigurationAsync(directory, "providerSource", sourcePath: Path.GetFileName(sourcePath));
                using StringWriter output = new();
                int exitCode = await RunReplayWithHooksAsync(configurationPath, output, CancellationToken.None, createHooks());

                Assert.Equal(4, exitCode);
                Assert.Contains($"Pipeline stage '{expectedStage}' failed:", output.ToString(), StringComparison.Ordinal);
                string instrumentOutputDirectory = Path.Combine(directory, "results", "SYNTH");
                Assert.Empty(Directory.GetDirectories(instrumentOutputDirectory));
                Assert.Empty(Directory.GetFiles(instrumentOutputDirectory));
                string importDirectory = Path.Combine(directory, "historical-store", "historical-data", "imports");
                Assert.Single(Directory.GetDirectories(importDirectory));
                string researchStore = Path.Combine(directory, "research-store");
                ImmutableArray<HistoricalResearchRunSummary> researchRuns = await new HistoricalResearchArtifactStore(
                    researchStore,
                    Path.Combine(directory, "historical-store")).ListAsync(CancellationToken.None);
                Assert.Single(researchRuns);
            }
            finally
            {
                DeleteDirectory(directory);
            }
        }
    }

    [Fact]
    public async Task PipelineInputFailures_CoverConversionImportAdmissionAndPostStagingCancellation()
    {
        string directory = NewDirectory();
        try
        {
            string malformedSource = Path.Combine(directory, "malformed.json");
            await File.WriteAllTextAsync(malformedSource, "{\"chart\":{\"result\":[]}}", new UTF8Encoding(false));
            string conversionFailureConfig = await WriteReplayConfigurationAsync(directory, "providerSource", sourcePath: Path.GetFileName(malformedSource));
            using StringWriter conversionOutput = new();
            Assert.Equal(3, await AetherionCliHost.RunAsync(
                ["a1", "historical", "replay", "--config", conversionFailureConfig],
                conversionOutput,
                CancellationToken.None));
            Assert.Contains("Provider conversion failed", conversionOutput.ToString(), StringComparison.Ordinal);

            string invalidCsvPath = Path.Combine(directory, "invalid.csv");
            await File.WriteAllTextAsync(invalidCsvPath,
                "Date,Open,High,Low,Close,AdjustedClose,Volume\nnot-a-date,1,2,1,1,1,100\n",
                new UTF8Encoding(false));
            string importFailureConfig = await WriteReplayConfigurationAsync(directory, "canonicalCsv", csvPath: Path.GetFileName(invalidCsvPath));
            using StringWriter importOutput = new();
            Assert.Equal(3, await AetherionCliHost.RunAsync(
                ["a1", "historical", "replay", "--config", importFailureConfig],
                importOutput,
                CancellationToken.None));
            Assert.Contains("Pipeline stage 'import' failed:", importOutput.ToString(), StringComparison.Ordinal);
            Assert.Empty(Directory.GetDirectories(Path.Combine(directory, "results", "SYNTH")));

            string validSource = (await WriteYahooSourceAsync(directory)).SourcePath;
            string cancelledConfig = await WriteReplayConfigurationAsync(directory, "providerSource", sourcePath: Path.GetFileName(validSource));
            using CancellationTokenSource cancellation = new();
            using StringWriter cancellationOutput = new();
            int cancelledExit = await RunReplayWithHooksAsync(
                cancelledConfig,
                cancellationOutput,
                cancellation.Token,
                new A2VPipelineTestHooks(AfterStagingCreated: _ => cancellation.Cancel()));
            Assert.Equal(130, cancelledExit);
            Assert.Contains("operation canceled", cancellationOutput.ToString(), StringComparison.OrdinalIgnoreCase);
            Assert.Empty(Directory.GetDirectories(Path.Combine(directory, "results", "SYNTH")));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task PipelineOutputCollision_DoesNotOverwriteExistingFiles()
    {
        string directory = NewDirectory();
        try
        {
            string sourcePath = (await WriteYahooSourceAsync(directory)).SourcePath;
            string configurationPath = await WriteReplayConfigurationAsync(directory, "providerSource", sourcePath: Path.GetFileName(sourcePath));
            string collisionDirectory = Path.Combine(directory, "results", "SYNTH", "replay-fixed");
            Directory.CreateDirectory(collisionDirectory);
            string sentinelPath = Path.Combine(collisionDirectory, "sentinel.txt");
            await File.WriteAllTextAsync(sentinelPath, "preserve me");
            using StringWriter output = new();

            int exitCode = await RunReplayWithHooksAsync(
                configurationPath,
                output,
                CancellationToken.None,
                new A2VPipelineTestHooks(ExecutionIdFactory: () => "replay-fixed"));

            Assert.Equal(4, exitCode);
            Assert.Contains("already exists", output.ToString(), StringComparison.Ordinal);
            Assert.Equal("preserve me", await File.ReadAllTextAsync(sentinelPath));
            Assert.Single(Directory.GetDirectories(Path.Combine(directory, "results", "SYNTH")));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task ExistingImportMode_RejectsCorruptStoredArtifactWithoutPublishingPackage()
    {
        string directory = NewDirectory();
        try
        {
            string csvPath = await WriteCanonicalCsvAsync(directory);
            string importConfiguration = await WriteImportConfigurationAsync(directory, Path.GetFileName(csvPath), "source-store");
            HistoricalDatasetImportOutcome imported = await new HistoricalDatasetImportWorkflow().ImportAsync(importConfiguration, CancellationToken.None);
            string artifactDirectory = Path.Combine(directory, "source-store", "historical-data", "imports", imported.StoredImport.ImportId);
            string corruptArtifact = Path.Combine(artifactDirectory, "normalized.json");
            await File.WriteAllTextAsync(corruptArtifact, "corrupted");
            string replayConfig = await WriteReplayConfigurationAsync(
                directory,
                "existingImport",
                historicalImportId: imported.StoredImport.ImportId,
                historicalDataStore: "source-store");
            using StringWriter output = new();

            int exitCode = await AetherionCliHost.RunAsync(
                ["a1", "historical", "replay", "--config", replayConfig],
                output,
                CancellationToken.None);

            Assert.Equal(4, exitCode);
            Assert.Contains("checksum", output.ToString(), StringComparison.OrdinalIgnoreCase);
            Assert.Equal("corrupted", await File.ReadAllTextAsync(corruptArtifact));
            Assert.False(Directory.Exists(Path.Combine(directory, "results")));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task ReplayChartHistory_UsesTheLargerDisplayRequestAndPreservesAvailableHistory()
    {
        string directory = NewDirectory();
        try
        {
            (string sourcePath, DateOnly[] dates) = await WriteYahooSourceAsync(directory);
            string defaultConfig = await WriteReplayConfigurationAsync(directory, "providerSource", sourcePath: Path.GetFileName(sourcePath));
            ReplayPackage defaults = await RunReplayAsync(defaultConfig);
            using (JsonDocument defaultReplay = JsonDocument.Parse(await File.ReadAllBytesAsync(defaults.ReplayJsonPath)))
            using (JsonDocument defaultManifest = JsonDocument.Parse(await File.ReadAllBytesAsync(defaults.ManifestPath)))
            {
                Assert.Equal(90, defaultReplay.RootElement.GetProperty("displayContext").GetProperty("historicalDisplayObservationCount").GetInt32());
                Assert.True(DateOnly.Parse(defaultReplay.RootElement.GetProperty("displayContext").GetProperty("requestedWarmupStartSession").GetString()!, CultureInfo.InvariantCulture)
                    < DateOnly.Parse(defaultReplay.RootElement.GetProperty("displayContext").GetProperty("requestedDisplayStartSession").GetString()!, CultureInfo.InvariantCulture));
                Assert.Equal(90, defaultManifest.RootElement.GetProperty("rendering").GetProperty("historicalOverviewObservations").GetInt32());
                Assert.Equal(10, defaultManifest.RootElement.GetProperty("rendering").GetProperty("forecastDetailObservations").GetInt32());
            }

            string detailLongerConfig = await WriteReplayConfigurationAsync(
                directory,
                "providerSource",
                sourcePath: Path.GetFileName(sourcePath),
                historicalOverviewObservationCount: 5,
                forecastDetailObservationCount: 12);
            ReplayPackage detailLonger = await RunReplayAsync(detailLongerConfig);
            using (JsonDocument replay = JsonDocument.Parse(await File.ReadAllBytesAsync(detailLonger.ReplayJsonPath)))
            using (JsonDocument baselineReplay = JsonDocument.Parse(await File.ReadAllBytesAsync(defaults.ReplayJsonPath)))
            {
                Assert.Equal(12, replay.RootElement.GetProperty("displayContext").GetProperty("historicalDisplayObservationCount").GetInt32());
                Assert.Equal(defaults.TargetDates, detailLonger.TargetDates);
                Assert.Equal(ForecastValues(baselineReplay.RootElement), ForecastValues(replay.RootElement));
                Assert.Equal(ForecastErrors(baselineReplay.RootElement), ForecastErrors(replay.RootElement));
            }

            string shorterButSufficientSource = (await WriteYahooSourceAsync(directory, observationCount: 100)).SourcePath;
            string shorterButSufficientConfig = await WriteReplayConfigurationAsync(
                directory,
                "providerSource",
                sourcePath: Path.GetFileName(shorterButSufficientSource),
                sourceDates: CreateSessions(100));
            ReplayPackage shorterButSufficient = await RunReplayAsync(shorterButSufficientConfig);
            Assert.Equal(100, shorterButSufficient.SourceObservationCount);
            Assert.Equal(100, shorterButSufficient.AdmittedObservationCount);

            string shortHistorySource = (await WriteYahooSourceAsync(directory, observationCount: 70)).SourcePath;
            string shortHistoryConfig = await WriteReplayConfigurationAsync(
                directory,
                "providerSource",
                sourcePath: Path.GetFileName(shortHistorySource),
                sourceDates: CreateSessions(70));
            using StringWriter shortHistoryOutput = new();
            int shortHistoryExitCode = await AetherionCliHost.RunAsync(
                ["a1", "historical", "replay", "--config", shortHistoryConfig],
                shortHistoryOutput,
                CancellationToken.None);
            Assert.Equal(4, shortHistoryExitCode);
            Assert.Contains("only 65 are available", shortHistoryOutput.ToString(), StringComparison.Ordinal);

            string maximumHistoryConfig = await WriteReplayConfigurationAsync(
                directory,
                "providerSource",
                sourcePath: Path.GetFileName(sourcePath),
                historicalOverviewObservationCount: ForecastReplayChartOptions.MaximumVisibleHistoricalObservations,
                forecastDetailObservationCount: ForecastReplayChartOptions.MaximumVisibleHistoricalObservations,
                sourceDates: dates);
            using StringWriter maximumHistoryOutput = new();
            int maximumHistoryExitCode = await AetherionCliHost.RunAsync(
                ["a1", "historical", "replay", "--config", maximumHistoryConfig],
                maximumHistoryOutput,
                CancellationToken.None);
            Assert.Equal(4, maximumHistoryExitCode);
            Assert.Contains("Configured charts require 10000 eligible historical observations", maximumHistoryOutput.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task ProviderReplay_ExceptionalClosureIsConsistentAcrossImportResearchAndReplay()
    {
        string directory = NewDirectory();
        try
        {
            DateOnly closure = new(2025, 1, 9);
            DateOnly origin = new(2025, 1, 8);
            DateOnly[] historicalDates = CreateSessionsEndingAt(495, origin, [closure]);
            UsEquityTradingCalendar calendar = new("NYSEARCA", [closure]);
            DateOnly[] targetDates = Enumerable.Range(0, 5)
                .Aggregate(new List<DateOnly>(), (targets, _) =>
                {
                    DateOnly previous = targets.Count == 0 ? origin : targets[^1];
                    targets.Add(calendar.NextTradingSession(previous));
                    return targets;
                })
                .ToArray();
            DateOnly[] sourceDates = [.. historicalDates, .. targetDates];
            Assert.Equal(500, sourceDates.Length);
            Assert.DoesNotContain(closure, sourceDates);

            string sourcePath = (await WriteYahooSourceAsync(directory, sourceDates: sourceDates)).SourcePath;
            string configurationPath = await WriteReplayConfigurationAsync(
                directory,
                "providerSource",
                sourcePath: Path.GetFileName(sourcePath),
                sourceDates: sourceDates,
                forecastOriginSession: origin,
                exceptionalCalendarClosures: [closure]);
            ReplayPackage package = await RunReplayAsync(configurationPath);

            Assert.Equal(500, package.SourceObservationCount);
            Assert.Equal(500, package.AdmittedObservationCount);
            Assert.Equal(15, package.SuccessfulForecastCount);
            Assert.Equal(5, package.AvailableOutcomeCount);
            Assert.Equal(origin, package.ForecastOrigin);
            Assert.Equal(targetDates, package.TargetDates);

            using JsonDocument replay = JsonDocument.Parse(await File.ReadAllBytesAsync(package.ReplayJsonPath));
            JsonElement replayRoot = replay.RootElement;
            Assert.Equal(495, replayRoot.GetProperty("trainingWindow").GetProperty("actualTrainingObservationCount").GetInt32());
            Assert.Equal("us-equity", replayRoot.GetProperty("sourceMetadata").GetProperty("calendarIdentifier").GetString());
            Assert.Equal("1.0", replayRoot.GetProperty("sourceMetadata").GetProperty("calendarVersion").GetString());
            Assert.DoesNotContain(
                replayRoot.GetProperty("trainingWindow").GetProperty("diagnostics").EnumerateArray(),
                item => item.GetProperty("code").GetString() == "historical.research.training_window.incomplete");

            using JsonDocument configuration = JsonDocument.Parse(await File.ReadAllBytesAsync(configurationPath));
            string historicalStorePath = Path.GetFullPath(Path.Combine(directory, configuration.RootElement.GetProperty("historicalDataStore").GetString()!));
            HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(historicalStorePath)
                .GetAsync(package.HistoricalImportId, CancellationToken.None);
            HistoricalDatasetImportSpecification importSpecification = imported.Result.Specification;
            Assert.Equal(0, imported.Result.QualityReport.MissingTradingSessions);
            Assert.Equal(closure, Assert.Single(importSpecification.ExceptionalCalendarClosures));
            Assert.Equal("us-equity", importSpecification.CalendarIdentifier);
            Assert.Equal("1.0", importSpecification.CalendarVersion);
            var importCalendar = HistoricalImportCalendarResolver.Resolve(importSpecification);
            Assert.False(importCalendar.IsTradingSession(closure));
            Assert.Equal(new DateOnly(2025, 1, 10), importCalendar.NextTradingSession(origin));

            PackageArtifact conversionArtifact = package.Artifacts.Single(item => item.Role == "market-data-conversion-report");
            using JsonDocument conversion = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(
                package.OutputDirectory,
                conversionArtifact.Path.Replace('/', Path.DirectorySeparatorChar))));
            Assert.Equal(importSpecification.CalendarIdentifier, conversion.RootElement.GetProperty("calendarIdentifier").GetString());
            Assert.Equal(importSpecification.CalendarVersion, conversion.RootElement.GetProperty("calendarVersion").GetString());

            HistoricalResearchArtifactStore researchStore = new(
                Path.Combine(directory, "research-store"),
                historicalStorePath);
            HistoricalResearchRunSummary researchSummary = Assert.Single(await researchStore.ListAsync(CancellationToken.None));
            HistoricalResearchStoredRun research = await researchStore.GetAsync(researchSummary.RunId, CancellationToken.None);
            Assert.Equal(importSpecification.CalendarIdentifier, research.Specification.Data.CalendarIdentifier);
            Assert.Equal(importSpecification.CalendarVersion, research.Specification.Data.CalendarVersion);
            Assert.Equal(closure, Assert.Single(research.Specification.Data.ExceptionalCalendarClosures));
            Assert.All(research.ForecastLedger, row => Assert.Equal(495, row.TrainingObservationCount));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task ProviderReplay_GenuineMissingSessionKeepsTrainingFailureVisibleInChartAndCli()
    {
        string directory = NewDirectory();
        try
        {
            DateOnly closure = new(2025, 1, 9);
            DateOnly origin = new(2025, 1, 8);
            DateOnly missingSession = new(2025, 1, 7);
            DateOnly[] historicalDates = CreateSessionsEndingAt(495, origin, [closure]);
            UsEquityTradingCalendar calendar = new("NYSEARCA", [closure]);
            DateOnly[] targetDates = [];
            DateOnly target = origin;
            for (int index = 0; index < 5; index++)
            {
                target = calendar.NextTradingSession(target);
                targetDates = [.. targetDates, target];
            }

            DateOnly[] sourceDates = [.. historicalDates.Where(date => date != missingSession), .. targetDates];
            string sourcePath = (await WriteYahooSourceAsync(directory, sourceDates: sourceDates)).SourcePath;
            string configurationPath = await WriteReplayConfigurationAsync(
                directory,
                "providerSource",
                sourcePath: Path.GetFileName(sourcePath),
                sourceDates: sourceDates,
                forecastOriginSession: origin,
                exceptionalCalendarClosures: [closure]);
            string cliOutput = string.Empty;
            ReplayPackage package = await RunReplayAsync(configurationPath, value => cliOutput = value);

            Assert.Equal(499, package.SourceObservationCount);
            Assert.Equal(499, package.AdmittedObservationCount);
            Assert.Equal(0, package.SuccessfulForecastCount);
            Assert.Equal(5, package.AvailableOutcomeCount);
            Assert.Contains("FORECASTS UNAVAILABLE", cliOutput, StringComparison.Ordinal);
            Assert.Contains("Prediction counts: successful=0; failed=15; total=15", cliOutput, StringComparison.Ordinal);
            Assert.Contains("historical.research.training_window.incomplete", cliOutput, StringComparison.Ordinal);
            Assert.Contains("1 expected session(s) have no observation; first missing session is 2025-01-07.", cliOutput, StringComparison.Ordinal);

            using JsonDocument configuration = JsonDocument.Parse(await File.ReadAllBytesAsync(configurationPath));
            string historicalStorePath = Path.GetFullPath(Path.Combine(directory, configuration.RootElement.GetProperty("historicalDataStore").GetString()!));
            HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(historicalStorePath)
                .GetAsync(package.HistoricalImportId, CancellationToken.None);
            Assert.Equal(1, imported.Result.QualityReport.MissingTradingSessions);
            Assert.Contains(imported.Result.QualityReport.Diagnostics, item => item.SessionDate == missingSession);
            Assert.DoesNotContain(imported.Result.QualityReport.Diagnostics, item => item.SessionDate == closure && item.Code.Contains("missing", StringComparison.OrdinalIgnoreCase));

            using JsonDocument replay = JsonDocument.Parse(await File.ReadAllBytesAsync(package.ReplayJsonPath));
            JsonElement replayRoot = replay.RootElement;
            Assert.Equal(targetDates.Select(date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                replayRoot.GetProperty("targets").EnumerateArray().Select(item => item.GetProperty("targetDate").GetString()));
            JsonElement primaryDiagnostic = replayRoot.GetProperty("trainingWindow").GetProperty("diagnostics").EnumerateArray()
                .Single(item => item.GetProperty("code").GetString() == "historical.research.training_window.incomplete");
            Assert.Contains("first missing session is 2025-01-07", primaryDiagnostic.GetProperty("message").GetString(), StringComparison.Ordinal);
            Assert.Equal(15, replayRoot.GetProperty("targets").EnumerateArray()
                .SelectMany(item => item.GetProperty("forecasts").EnumerateArray()).Count());

            ForecastReplayChartData chartData = BuildOverviewData(replayRoot);
            Assert.Contains(chartData.Diagnostics, item => item.Code == "chart.forecasts_unavailable");
            Assert.Contains(chartData.Diagnostics, item => item.Code == "chart.primary_training_rejection"
                && item.Message.Contains("historical.research.training_window.incomplete", StringComparison.Ordinal));
            ForecastReplayChartRenderResult chart = new ScottPlotForecastReplayRenderer().Render(
                chartData,
                Path.Combine(directory, "forecast-unavailable.png"));
            Assert.Equal("Unavailable", chart.ResearchMetadata["forecast.status"]);
            Assert.Equal("0", chart.ResearchMetadata["forecast.successfulCount"]);
            Assert.Equal("15", chart.ResearchMetadata["forecast.failedCount"]);
            Assert.Contains(chart.RenderingDiagnostics, item => item.Code == "chart.forecasts_unavailable");
            Assert.Contains("2025-01-07", chart.ResearchMetadata["forecast.primaryTrainingRejection"], StringComparison.Ordinal);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task CanonicalCsvSourceCounts_FollowVerifiedImportRowsForLineEndingsAndBlankLines()
    {
        string directory = NewDirectory();
        try
        {
            string canonicalPath = await WriteCanonicalCsvAsync(directory);
            string canonical = await File.ReadAllTextAsync(canonicalPath);
            (string Name, string Content)[] supportedInputs =
            [
                ("terminal-lf.csv", canonical),
                ("no-terminal-lf.csv", canonical.TrimEnd('\n')),
                ("crlf.csv", canonical.Replace("\n", "\r\n", StringComparison.Ordinal))
            ];
            foreach ((string filename, string content) in supportedInputs)
            {
                await File.WriteAllTextAsync(Path.Combine(directory, filename), content, new UTF8Encoding(false));
                string config = await WriteReplayConfigurationAsync(directory, "canonicalCsv", csvPath: filename);
                ReplayPackage package = await RunReplayAsync(config);
                Assert.Equal(125, package.SourceObservationCount);
                Assert.Equal(125, package.AdmittedObservationCount);
            }

            string blankLinePath = Path.Combine(directory, "blank-line.csv");
            await File.WriteAllTextAsync(blankLinePath, canonical + "\n", new UTF8Encoding(false));
            string blankLineConfig = await WriteReplayConfigurationAsync(directory, "canonicalCsv", csvPath: Path.GetFileName(blankLinePath));
            using StringWriter output = new();
            int exitCode = await AetherionCliHost.RunAsync(
                ["a1", "historical", "replay", "--config", blankLineConfig],
                output,
                CancellationToken.None);
            Assert.Equal(3, exitCode);
            Assert.Contains("Historical import was rejected", output.ToString(), StringComparison.Ordinal);
            Assert.Equal(3, Directory.GetDirectories(Path.Combine(directory, "results", "SYNTH")).Length);
            Assert.Empty(Directory.GetDirectories(Path.Combine(directory, "results", "SYNTH"), "*.staging", SearchOption.TopDirectoryOnly));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task ProviderReplay_IncompleteOutcomesAndInsufficientHistoryExportAccurateStatusesAndChecksums()
    {
        string directory = NewDirectory();
        try
        {
            DateOnly[] dates = CreateSessions(125);
            HashSet<DateOnly> omitted = [dates[40], dates[^4], dates[^2]];
            (string sourcePath, _) = await WriteYahooSourceAsync(
                directory,
                omittedSessions: omitted);
            string configurationPath = await WriteReplayConfigurationAsync(
                directory,
                "providerSource",
                sourcePath: Path.GetFileName(sourcePath),
                minimumObservationCount: 120,
                sourceDates: dates);
            ReplayPackage package = await RunReplayAsync(configurationPath);

            Assert.Equal(122, package.SourceObservationCount);
            Assert.Equal(122, package.AdmittedObservationCount);
            Assert.Equal(dates[^5..], package.TargetDates);
            Assert.Equal(0, package.SuccessfulForecastCount);
            Assert.Equal(3, package.AvailableOutcomeCount);
            Assert.True(File.Exists(package.OverviewPngPath));
            Assert.True(File.Exists(package.DetailPngPath));
            using JsonDocument replay = JsonDocument.Parse(await File.ReadAllBytesAsync(package.ReplayJsonPath));
            JsonElement targets = replay.RootElement.GetProperty("targets");
            Assert.Equal(5, targets.GetArrayLength());
            Assert.Equal(dates[^5..].Select(date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                targets.EnumerateArray().Select(target => target.GetProperty("targetDate").GetString()));
            Assert.Equal(2, targets.EnumerateArray().Count(target => target.GetProperty("actualStatus").GetString() == "missing"));
            JsonElement[] forecastRows = targets.EnumerateArray().SelectMany(target => target.GetProperty("forecasts").EnumerateArray()).ToArray();
            Assert.Equal(15, forecastRows.Length);
            foreach (JsonElement target in targets.EnumerateArray())
            {
                Assert.Equal(3, target.GetProperty("forecasts").GetArrayLength());
                foreach (JsonElement forecast in target.GetProperty("forecasts").EnumerateArray())
                {
                    string status = forecast.GetProperty("forecastStatus").GetString()!;
                    Assert.True(status is "invalidInput" or "insufficientHistory", $"Unexpected forecast status '{status}'.");
                    Assert.Equal("forecastFailed", forecast.GetProperty("evaluationStatus").GetString());
                    Assert.Equal(JsonValueKind.Null, forecast.GetProperty("predictedAdjustedClose").ValueKind);
                    Assert.Equal(JsonValueKind.Null, forecast.GetProperty("signedForecastError").ValueKind);
                }
            }

            string[] comparisonRows = await File.ReadAllLinesAsync(package.ComparisonCsvPath);
            Assert.Equal(16, comparisonRows.Length);
            foreach (string row in comparisonRows.Skip(1))
            {
                string[] cells = row.Split(',');
                Assert.True(cells[8].Length == 0, "Failed forecasts must not export predicted prices.");
                Assert.True(cells[10].Length == 0 && cells[11].Length == 0 && cells[12].Length == 0,
                    "Failed forecasts must not export error values.");
                if (cells[14] == "Missing")
                {
                    Assert.Empty(cells[9]);
                }
            }

            string[] metricsRows = await File.ReadAllLinesAsync(package.MetricsCsvPath);
            Assert.Contains("undefinedReason", metricsRows[0], StringComparison.Ordinal);
            Assert.All(metricsRows.Skip(1), row =>
            {
                string[] cells = row.Split(',');
                Assert.NotEqual("Calculated", cells[15]);
                Assert.Equal(string.Empty, cells[16]);
                Assert.Equal(string.Empty, cells[17]);
                Assert.NotEmpty(cells[20]);
            });

            foreach (JsonElement modelHorizon in replay.RootElement.GetProperty("modelHorizonMetrics").EnumerateArray())
            {
                string modelId = modelHorizon.GetProperty("modelIdentifier").GetString()!;
                string horizon = modelHorizon.GetProperty("horizonTradingSessions").GetInt32().ToString(CultureInfo.InvariantCulture);
                string[][] matchingRows = metricsRows.Skip(1)
                    .Select(row => row.Split(','))
                    .Where(cells => cells[4] == horizon && cells[5] == modelId)
                    .ToArray();
                Assert.Equal(4, matchingRows.Length);
                foreach (string[] cells in matchingRows)
                {
                    Assert.Equal(modelHorizon.GetProperty("eligibleOriginCount").GetInt32().ToString(CultureInfo.InvariantCulture), cells[7]);
                    Assert.Equal(modelHorizon.GetProperty("forecastAttemptCount").GetInt32().ToString(CultureInfo.InvariantCulture), cells[8]);
                    Assert.Equal(modelHorizon.GetProperty("successfulForecastCount").GetInt32().ToString(CultureInfo.InvariantCulture), cells[9]);
                    Assert.Equal(modelHorizon.GetProperty("scoreableForecastCount").GetInt32().ToString(CultureInfo.InvariantCulture), cells[10]);
                    Assert.Equal(modelHorizon.GetProperty("missingOutcomeCount").GetInt32().ToString(CultureInfo.InvariantCulture), cells[11]);
                    Assert.Equal(modelHorizon.GetProperty("modelFailureCount").GetInt32().ToString(CultureInfo.InvariantCulture), cells[12]);
                    Assert.Equal(modelHorizon.GetProperty("otherForecastFailureCount").GetInt32().ToString(CultureInfo.InvariantCulture), cells[13]);
                    string reasonPrefix = $"{cells[14]}: ";
                    string? expectedReason = modelHorizon.GetProperty("undefinedReasons").EnumerateArray()
                        .Select(reason => reason.GetString()!)
                        .FirstOrDefault(reason => reason.StartsWith(reasonPrefix, StringComparison.Ordinal));
                    Assert.Equal(expectedReason is null ? string.Empty : expectedReason[reasonPrefix.Length..], cells[20]);
                }
            }

            using JsonDocument manifest = JsonDocument.Parse(await File.ReadAllBytesAsync(package.ManifestPath));
            foreach (JsonElement artifact in manifest.RootElement.GetProperty("artifacts").EnumerateArray())
            {
                string artifactPath = Path.Combine(package.OutputDirectory, artifact.GetProperty("path").GetString()!.Replace('/', Path.DirectorySeparatorChar));
                Assert.Equal(artifact.GetProperty("sha256").GetString(), Hash(await File.ReadAllBytesAsync(artifactPath)));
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
    public async Task ProviderReplay_RejectsUnsupportedCallerProvenanceDeclarationsBeforeImportOrPublication()
    {
        string directory = NewDirectory();
        try
        {
            string sourcePath = (await WriteYahooSourceAsync(directory)).SourcePath;
            string baseConfigurationPath = await WriteReplayConfigurationAsync(directory, "providerSource", sourcePath: Path.GetFileName(sourcePath));
            JsonObject baseConfiguration = JsonNode.Parse(await File.ReadAllTextAsync(baseConfigurationPath))!.AsObject();
            (string Property, JsonNode Value)[] unsupportedDeclarations =
            [
                ("providerVolumeAdjustmentMethodology", JsonValue.Create("unverified volume methodology")!),
                ("closeEqualsAdjustedCloseDeclared", JsonValue.Create(true)!),
                ("providerRevisionIdentifier", JsonValue.Create("unverified-revision")!),
                ("importAvailabilityColumn", JsonValue.Create(true)!),
                ("importProviderRevisionColumn", JsonValue.Create(true)!)
            ];
            foreach ((string property, JsonNode value) in unsupportedDeclarations)
            {
                JsonObject configuration = (JsonObject)baseConfiguration.DeepClone();
                configuration["importMetadata"]![property] = value.DeepClone();
                string configurationPath = Path.Combine(directory, $"{property}.json");
                await File.WriteAllTextAsync(configurationPath, configuration.ToJsonString());
                using StringWriter output = new();

                int exitCode = await AetherionCliHost.RunAsync(
                    ["a1", "historical", "replay", "--config", configurationPath],
                    output,
                    CancellationToken.None);

                Assert.Equal(3, exitCode);
                Assert.Contains("consistency", output.ToString(), StringComparison.OrdinalIgnoreCase);
            }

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
            JsonObject canonicalConfiguration = JsonNode.Parse(await File.ReadAllTextAsync(csvReplayConfig))!.AsObject();
            canonicalConfiguration["importMetadata"]!["volumeAdjustmentPolicy"] = "ProviderDefined";
            canonicalConfiguration["importMetadata"]!["providerVolumeAdjustmentMethodology"] = "Declared by the synthetic canonical CSV source.";
            await File.WriteAllTextAsync(csvReplayConfig, canonicalConfiguration.ToJsonString());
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

            JsonObject validConfiguration = JsonNode.Parse(raw)!.AsObject();
            validConfiguration["chart"]!["width"] = 70000;
            string invalidDimensionPath = Path.Combine(directory, "invalid-dimension.json");
            await File.WriteAllTextAsync(invalidDimensionPath, validConfiguration.ToJsonString());
            Assert.Equal(2, await RunReplayExitCodeAsync(invalidDimensionPath));

            (string Section, string Property)[] numericFields =
            [
                ("trainingWindow", "minimumObservationCount"),
                ("trainingWindow", "maximumLookbackTradingSessions"),
                ("chart", "width"),
                ("chart", "height"),
                ("chart", "historicalOverviewObservationCount"),
                ("chart", "forecastDetailObservationCount")
            ];
            foreach ((string section, string property) in numericFields)
            {
                JsonObject invalidConfiguration = JsonNode.Parse(raw)!.AsObject();
                invalidConfiguration[section]![property] = "not-a-number";
                string invalidTypePath = Path.Combine(directory, $"invalid-{section}-{property}.json");
                await File.WriteAllTextAsync(invalidTypePath, invalidConfiguration.ToJsonString());
                using StringWriter invalidTypeOutput = new();
                int invalidTypeExitCode = await AetherionCliHost.RunAsync(
                    ["a1", "historical", "replay", "--config", invalidTypePath],
                    invalidTypeOutput,
                    CancellationToken.None);
                Assert.Equal(2, invalidTypeExitCode);
                Assert.Contains(property, invalidTypeOutput.ToString(), StringComparison.Ordinal);
            }
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task ReservedInstrumentNamesAreSanitizedForOutputDirectories()
    {
        string directory = NewDirectory();
        try
        {
            (string Symbol, string SafeName)[] cases = [("CON", "_CON"), ("A/B", "A_B")];
            foreach ((string symbol, string safeName) in cases)
            {
                string caseDirectory = Path.Combine(directory, safeName);
                Directory.CreateDirectory(caseDirectory);
                string sourcePath = (await WriteYahooSourceAsync(caseDirectory)).SourcePath;
                string configurationPath = await WriteReplayConfigurationAsync(
                    caseDirectory,
                    "providerSource",
                    sourcePath: Path.GetFileName(sourcePath));
                JsonObject configuration = JsonNode.Parse(await File.ReadAllTextAsync(configurationPath))!.AsObject();
                configuration["input"]!["instrumentMapping"]!["instrument"]!["symbol"] = symbol;
                configuration["importMetadata"]!["instrument"]!["symbol"] = symbol;
                await File.WriteAllTextAsync(configurationPath, configuration.ToJsonString());

                ReplayPackage package = await RunReplayAsync(configurationPath);
                Assert.Equal(safeName, Path.GetFileName(Path.GetDirectoryName(package.OutputDirectory)));
                Assert.Contains($"{safeName}_market_data.csv", package.Artifacts.Select(item => Path.GetFileName(item.Path)));
            }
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

    private static async Task<ReplayPackage> RunReplayAsync(string configurationPath, Action<string>? captureOutput = null)
    {
        using StringWriter output = new();
        int exitCode = await AetherionCliHost.RunAsync(["a1", "historical", "replay", "--config", configurationPath], output, CancellationToken.None);
        Assert.True(exitCode == 0, output.ToString());
        captureOutput?.Invoke(output.ToString());
        string outputLine = output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
            .Single(line => line.StartsWith("Output directory: ", StringComparison.Ordinal));
        string outputDirectory = outputLine["Output directory: ".Length..];
        string manifestPath = Directory.GetFiles(outputDirectory, "*_manifest.json", SearchOption.TopDirectoryOnly).Single();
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
        string ArtifactPath(string role) => Path.Combine(outputDirectory,
            artifacts.Single(item => item.Role == role).Path.Replace('/', Path.DirectorySeparatorChar));

        using JsonDocument configuration = JsonDocument.Parse(await File.ReadAllBytesAsync(configurationPath));
        string storePath = configuration.RootElement.GetProperty("historicalDataStore").GetString()!;
        if (!Path.IsPathFullyQualified(storePath))
        {
            storePath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(configurationPath)!, storePath));
        }

        HistoricalDatasetStoredImport storedImport = await new HistoricalDatasetArtifactStore(storePath)
            .GetAsync(importId, CancellationToken.None);
        Assert.Equal(
            storedImport.Result.SourceSha256,
            Hash(await File.ReadAllBytesAsync(ArtifactPath("canonical-market-data-csv"))));
        int sourceObservationCount;
        if (root.GetProperty("inputMode").GetString() == "ProviderSource")
        {
            using JsonDocument conversionReport = JsonDocument.Parse(await File.ReadAllBytesAsync(ArtifactPath("market-data-conversion-report")));
            sourceObservationCount = conversionReport.RootElement.GetProperty("sourceTimestampCount").GetInt32();
        }
        else
        {
            sourceObservationCount = storedImport.Result.QualityReport.TotalInputRows;
        }

        string replayJsonPath = ArtifactPath("historical-forecast-replay-v4");
        using JsonDocument replayDocument = JsonDocument.Parse(await File.ReadAllBytesAsync(replayJsonPath));
        JsonElement targets = replayDocument.RootElement.GetProperty("targets");
        int successfulForecastCount = 0;
        int availableOutcomeCount = 0;
        foreach (JsonElement target in targets.EnumerateArray())
        {
            ForecastOutcomeStatus actualStatus = Enum.Parse<ForecastOutcomeStatus>(target.GetProperty("actualStatus").GetString()!, ignoreCase: true);
            if (actualStatus is ForecastOutcomeStatus.Available or ForecastOutcomeStatus.RetrospectiveValue)
            {
                availableOutcomeCount++;
            }

            foreach (JsonElement forecast in target.GetProperty("forecasts").EnumerateArray())
            {
                if (Enum.Parse<ForecastStatus>(forecast.GetProperty("forecastStatus").GetString()!, ignoreCase: true) == ForecastStatus.Success)
                {
                    successfulForecastCount++;
                }
            }
        }

        return new ReplayPackage(
            root.GetProperty("inputMode").GetString()!,
            sourceObservationCount,
            storedImport.Result.Observations.Length,
            DateOnly.Parse(replay.GetProperty("origin").GetString()!, CultureInfo.InvariantCulture),
            replay.GetProperty("targets").EnumerateArray().Select(item => DateOnly.Parse(item.GetString()!, CultureInfo.InvariantCulture)).ToArray(),
            successfulForecastCount,
            availableOutcomeCount,
            importId,
            importFingerprint,
            researchFingerprint,
            outputDirectory,
            ArtifactPath("canonical-market-data-csv"),
            replayJsonPath,
            ArtifactPath("forecast-comparison"),
            ArtifactPath("forecast-metrics"),
            ArtifactPath("historical-overview-chart"),
            ArtifactPath("forecast-detail-chart"),
            manifestPath,
            artifacts);
    }

    private static Task<int> RunReplayWithHooksAsync(
        string configurationPath,
        TextWriter output,
        CancellationToken cancellationToken,
        A2VPipelineTestHooks hooks) =>
        A1HistoricalResearchCliHost.RunAsync(
            ["replay", "--config", configurationPath],
            output,
            cancellationToken,
            new A2VResearchPipelineOrchestrator(hooks));

    private static string[] ForecastValues(JsonElement replay) => replay.GetProperty("targets").EnumerateArray()
        .SelectMany(target => target.GetProperty("forecasts").EnumerateArray())
        .Select(forecast => string.Join('|',
            forecast.GetProperty("modelIdentifier").GetString(),
            forecast.GetProperty("modelVersion").GetString(),
            forecast.GetProperty("targetDate").GetString(),
            forecast.GetProperty("predictedAdjustedClose").ToString()))
        .ToArray();

    private static string[] ModelConfigurations(JsonElement replay) => replay.GetProperty("reproducibility").GetProperty("models").EnumerateArray()
        .Select(model => string.Join('|',
            model.GetProperty("modelIdentifier").GetString(),
            model.GetProperty("modelVersion").GetString(),
            model.GetProperty("canonicalConfiguration").GetString()))
        .ToArray();

    private static string[] TrainingInputRows(string csvPath, DateOnly origin) => File.ReadAllLines(csvPath)
        .Skip(1)
        .Where(row => DateOnly.Parse(row.Split(',')[0], CultureInfo.InvariantCulture) <= origin)
        .ToArray();

    private static string[] HistoricalPricesThroughOrigin(JsonElement replay)
    {
        string origin = replay.GetProperty("forecastOrigin").GetString()!;
        return replay.GetProperty("historicalPriceSeries").EnumerateArray()
            .Where(point => string.CompareOrdinal(point.GetProperty("sessionDate").GetString(), origin) <= 0)
            .Select(point => string.Join('|', point.GetProperty("sessionDate").GetString(), point.GetProperty("normalizedAdjustedClose").ToString()))
            .ToArray();
    }

    private static string[] TargetOutcomes(JsonElement replay) => replay.GetProperty("targets").EnumerateArray()
        .Select(target => string.Join('|',
            target.GetProperty("targetDate").GetString(),
            target.GetProperty("actualStatus").GetString(),
            target.GetProperty("actualAdjustedClose").ToString()))
        .ToArray();

    private static string[] ForecastErrors(JsonElement replay) => replay.GetProperty("targets").EnumerateArray()
        .SelectMany(target => target.GetProperty("forecasts").EnumerateArray())
        .Select(forecast => string.Join('|',
            forecast.GetProperty("modelIdentifier").GetString(),
            forecast.GetProperty("targetDate").GetString(),
            forecast.GetProperty("signedForecastError").ToString(),
            forecast.GetProperty("absoluteError").ToString()))
        .ToArray();

    private static ForecastReplayChartData BuildOverviewData(JsonElement replay)
    {
        JsonSerializerOptions options = new() { PropertyNameCaseInsensitive = true };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        HistoricalForecastReplayContent content = JsonSerializer.Deserialize<HistoricalForecastReplayContent>(replay.GetRawText(), options)!;
        HistoricalForecastReplayResult result = new(content, new("synthetic-run", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch));
        return new ForecastReplayChartDataBuilder().Build(result, new ForecastReplayChartOptions(width: 640, height: 480));
    }

    private static string[] MovingAveragePointsThroughOrigin(ForecastReplayChartData chart, DateOnly origin) =>
        MovingAveragePoints(chart, point => point.SessionDate <= origin);

    private static string[] MovingAveragePointsAfterOrigin(ForecastReplayChartData chart, DateOnly origin) =>
        MovingAveragePoints(chart, point => point.SessionDate > origin);

    private static string[] MovingAveragePoints(ForecastReplayChartData chart, Func<ForecastReplayChartPoint, bool> predicate) => chart.Series
        .Where(series => series.Kind is ForecastReplayChartSeriesKind.Sma10 or ForecastReplayChartSeriesKind.Sma20)
        .SelectMany(series => series.Points.Where(predicate).Select(point => string.Join('|', series.Kind, point.SessionDate, point.Value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty)))
        .ToArray();

    private static async Task<int> RunReplayExitCodeAsync(string configurationPath)
    {
        using StringWriter output = new();
        return await AetherionCliHost.RunAsync(["a1", "historical", "replay", "--config", configurationPath], output, CancellationToken.None);
    }

    private static async Task<(string SourcePath, DateOnly[] Dates)> WriteYahooSourceAsync(
        string directory,
        int observationCount = 125,
        decimal heldOutPriceDelta = 0m,
        IReadOnlySet<DateOnly>? missingAdjustedCloseSessions = null,
        IReadOnlySet<DateOnly>? omittedSessions = null,
        IReadOnlyList<DateOnly>? sourceDates = null)
    {
        DateOnly[] dates = (sourceDates?.ToArray() ?? CreateSessions(observationCount))
            .Where(date => omittedSessions is null || !omittedSessions.Contains(date))
            .ToArray();
        long[] timestamps = dates.Select(date => new DateTimeOffset(date.ToDateTime(new TimeOnly(17, 0), DateTimeKind.Utc)).ToUnixTimeSeconds()).ToArray();
        decimal[] close = Enumerable.Range(0, dates.Length).Select(index =>
            100m + (index * 0.25m) + (decimal)Math.Sin(index / 5d)
            + (index >= dates.Length - 5 ? heldOutPriceDelta : 0m)).ToArray();
        decimal?[] adjustedClose = close.Select((value, index) =>
            missingAdjustedCloseSessions?.Contains(dates[index]) == true ? (decimal?)null : value).ToArray();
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
                            adjclose = new[] { new { adjclose = adjustedClose } }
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

    private static DateOnly[] CreateSessions(int count, DateOnly? startDate = null, IEnumerable<DateOnly>? exceptionalCalendarClosures = null)
    {
        UsEquityTradingCalendar calendar = new("NYSEARCA", exceptionalCalendarClosures);
        List<DateOnly> dates = [];
        for (DateOnly date = startDate ?? new DateOnly(2023, 1, 3); dates.Count < count; date = date.AddDays(1))
        {
            if (calendar.IsTradingSession(date)) dates.Add(date);
        }

        return dates.ToArray();
    }

    private static DateOnly[] CreateSessionsEndingAt(int count, DateOnly endDate, IEnumerable<DateOnly>? exceptionalCalendarClosures = null)
    {
        UsEquityTradingCalendar calendar = new("NYSEARCA", exceptionalCalendarClosures);
        List<DateOnly> dates = [];
        for (DateOnly date = endDate; dates.Count < count; date = date.AddDays(-1))
        {
            if (calendar.IsTradingSession(date)) dates.Add(date);
        }

        dates.Reverse();
        return dates.ToArray();
    }

    private static async Task<string> WriteReplayConfigurationAsync(
        string directory,
        string mode,
        string? sourcePath = null,
        string? csvPath = null,
        string? historicalImportId = null,
        string historicalDataStore = "historical-store",
        bool strictPointInTime = false,
        int historicalOverviewObservationCount = 90,
        int forecastDetailObservationCount = 10,
        int minimumObservationCount = 60,
        DateOnly[]? sourceDates = null,
        DateOnly? forecastOriginSession = null,
        DateOnly[]? exceptionalCalendarClosures = null)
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
                completionPolicy = new { kind = "lastCompletedSessionDate", lastCompletedSessionDate = (sourceDates ?? CreateSessions(125))[^1].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
                sourceRetrievedAtUtc = "2024-01-02T18:00:00Z",
                sourceRetrievalEvidenceDescription = "Synthetic fixture retrieval evidence."
            },
            "canonicalCsv" => new { mode, csvPath },
            _ => new { mode, historicalImportId }
        };
        object? importMetadata = mode == "existingImport" ? null : ImportMetadata(mode == "providerSource", exceptionalCalendarClosures);
        object configuration = new
        {
            schemaId = "aetherion.a2v.replay-config.v1",
            schemaVersion = 1,
            input,
            historicalDataStore,
            researchStore = "research-store",
            outputDirectory = "results",
            researchMode = strictPointInTime ? "StrictPointInTime" : "Retrospective",
            trainingWindow = new { mode = "Expanding", minimumObservationCount, maximumLookbackTradingSessions = (int?)null, missingSessionBehavior = "RejectWindow" },
            forecastOriginSession = forecastOriginSession?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            evaluationAsOfUtc = strictPointInTime ? "2024-01-03T18:00:00Z" : null,
            directionalAccuracyTiePolicy = "CountAsIncorrect",
            acceptQualityWarnings = true,
            importMetadata,
            chart = new { width = 640, height = 480, historicalOverviewObservationCount, forecastDetailObservationCount }
        };
        string path = Path.Combine(directory, $"replay-{mode}-{Guid.NewGuid():N}.json");
        JsonObject json = JsonSerializer.SerializeToNode(configuration)!.AsObject();
        if (importMetadata is null) json.Remove("importMetadata");
        await File.WriteAllTextAsync(path, json.ToJsonString());
        return path;
    }

    private static object ImportMetadata(bool provider, IEnumerable<DateOnly>? exceptionalCalendarClosures = null) => new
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
        exceptionalCalendarClosures = (exceptionalCalendarClosures ?? []).Select(date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToArray()
    };

    private static object InstrumentMapping() => new
    {
        sourceInstrumentIdentifier = "SYNTH",
        instrument = new { instrumentId = "US:NYSE:SYNTH", symbol = "SYNTH", exchange = "NYSE", currency = "USD", assetType = "Equity" },
        exchangeNameMappings = new Dictionary<string, string> { ["NYSE"] = "NYSE", ["New York Stock Exchange"] = "NYSE" },
        timeZoneMappings = new Dictionary<string, string> { ["America/New_York"] = "Eastern Standard Time" }
    };

    private static object Calendar() => new { identifier = HistoricalImportCalendarResolver.UsEquityCalendarIdentifier, version = HistoricalImportCalendarResolver.UsEquityCalendarVersion };

    private static async Task<string> WriteConversionConfigurationAsync(string directory, string sourceFilename, DateOnly[]? sourceDates = null)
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
            completionPolicy = new { kind = "lastCompletedSessionDate", lastCompletedSessionDate = (sourceDates ?? CreateSessions(125))[^1].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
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
