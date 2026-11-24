using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aetherion.Application.Research;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.MarketData.Calendars;
using Aetherion.MarketData.Fixtures;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;

namespace Aetherion.IntegrationTests;

public sealed class A1ResearchWorkflowIntegrationTests
{
    [Fact]
    public async Task Cli_RunListInspectExportAndCompare_PersistsDeterministicOfflineResearchArtifacts()
    {
        string root = Path.Combine(Path.GetTempPath(), $"aetherion-a1-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            string csvPath = Path.Combine(root, "prices.csv");
            string configPath = Path.Combine(root, "research.json");
            string storagePath = Path.Combine(root, "store");
            DateOnly[] sessions = CreateSessions(80);
            await File.WriteAllTextAsync(csvPath, CreateCsv(sessions), new UTF8Encoding(false));
            await File.WriteAllTextAsync(configPath, CreateConfiguration(csvPath, storagePath, sessions), new UTF8Encoding(false));

            (int firstExit, string firstOutput) = await RunCliAsync("a1", "run", "--config", configPath);
            Assert.True(firstExit == 0, firstOutput);
            string firstId = ParseLine(firstOutput, "Execution ID: ");
            string firstFingerprint = ParseLine(firstOutput, "Experiment fingerprint: ");
            Assert.StartsWith("aetherion.a1.research-spec.v1:", firstFingerprint, StringComparison.Ordinal);

            A1ResearchExecutionStore store = new(storagePath);
            A1ResearchExecutionRecord first = await store.GetAsync(firstId, CancellationToken.None);
            Assert.Equal(A1ResearchExecutionStatus.Completed, first.Status);
            A1StoredResearchArtifacts firstArtifacts = await store.GetArtifactsAsync(first, CancellationToken.None);
            Assert.Equal(4, firstArtifacts.Artifacts.Count);
            using JsonDocument forecasts = JsonDocument.Parse(firstArtifacts.Artifacts["forecasts.json"]);
            JsonElement forecastRows = forecasts.RootElement.GetProperty("rows");
            Assert.Equal(6, forecastRows.GetArrayLength());
            Assert.Contains(forecastRows.EnumerateArray(), row => row.GetProperty("modelIdentity").GetProperty("modelIdentifier").GetString() == "baseline.naive");
            Assert.Contains(forecastRows.EnumerateArray(), row => row.GetProperty("modelIdentity").GetProperty("modelIdentifier").GetString() == "baseline.drift");
            Assert.Contains(forecastRows.EnumerateArray(), row => row.GetProperty("modelIdentity").GetProperty("modelIdentifier").GetString() == "tensorspace.harmonic");
            Assert.All(forecastRows.EnumerateArray(), row =>
            {
                Assert.NotEqual(JsonValueKind.Null, row.GetProperty("originCutoffUtc").ValueKind);
                Assert.NotEqual(JsonValueKind.Null, row.GetProperty("originAdjustedClose").ValueKind);
            });
            using JsonDocument firstEvaluation = JsonDocument.Parse(firstArtifacts.Artifacts["evaluation.json"]);
            JsonElement firstEvaluationRows = firstEvaluation.RootElement.GetProperty("rows");
            Assert.Contains(firstEvaluationRows.EnumerateArray(), row =>
                row.GetProperty("outcomeStatus").GetString() == "Available"
                && row.GetProperty("outcomeAvailableAtUtc").GetString() ==
                    $"{row.GetProperty("targetSession").GetString()}T22:00:00.0000000Z");

            (int listExit, string listOutput) = await RunCliAsync("a1", "list", "--store", storagePath);
            Assert.Equal(0, listExit);
            Assert.Contains(firstId, listOutput, StringComparison.Ordinal);

            (int inspectExit, string inspectOutput) = await RunCliAsync("a1", "inspect", "--execution", firstId, "--store", storagePath);
            Assert.Equal(0, inspectExit);
            Assert.Contains("Forecast success rows:", inspectOutput, StringComparison.Ordinal);
            Assert.Contains("Metric baseline.naive/1.0 h=1 MeanAbsoluteError", inspectOutput, StringComparison.Ordinal);

            string firstJson = Path.Combine(root, "first.json");
            string forecastsCsv = Path.Combine(root, "forecasts.csv");
            string evaluationCsv = Path.Combine(root, "evaluation.csv");
            string metricsCsv = Path.Combine(root, "metrics.csv");
            Assert.Equal(0, (await RunCliAsync("a1", "export", "--execution", firstId, "--store", storagePath, "--format", "json", "--output", firstJson)).Exit);
            Assert.Equal(0, (await RunCliAsync("a1", "export", "--execution", firstId, "--store", storagePath, "--format", "forecasts-csv", "--output", forecastsCsv)).Exit);
            Assert.Equal(0, (await RunCliAsync("a1", "export", "--execution", firstId, "--store", storagePath, "--format", "evaluation-csv", "--output", evaluationCsv)).Exit);
            Assert.Equal(0, (await RunCliAsync("a1", "export", "--execution", firstId, "--store", storagePath, "--format", "metrics-csv", "--output", metricsCsv)).Exit);
            Assert.DoesNotContain(firstId, await File.ReadAllTextAsync(firstJson), StringComparison.Ordinal);
            Assert.Contains("forecastStatus", await File.ReadAllTextAsync(forecastsCsv), StringComparison.Ordinal);
            Assert.Contains("outcomeStatus", await File.ReadAllTextAsync(evaluationCsv), StringComparison.Ordinal);
            Assert.Contains("matchedNaiveComparisonRows", await File.ReadAllTextAsync(metricsCsv), StringComparison.Ordinal);

            await Task.Delay(2);
            (int secondExit, string secondOutput) = await RunCliAsync("a1", "run", "--config", configPath);
            Assert.Equal(0, secondExit);
            string secondId = ParseLine(secondOutput, "Execution ID: ");
            Assert.NotEqual(firstId, secondId);
            Assert.Equal(firstFingerprint, ParseLine(secondOutput, "Experiment fingerprint: "));
            A1ResearchExecutionRecord second = await store.GetAsync(secondId, CancellationToken.None);
            A1StoredResearchArtifacts secondArtifacts = await store.GetArtifactsAsync(second, CancellationToken.None);
            using JsonDocument firstManifest = JsonDocument.Parse(firstArtifacts.Manifest);
            using JsonDocument secondManifest = JsonDocument.Parse(secondArtifacts.Manifest);
            Assert.NotEqual(
                firstManifest.RootElement.GetProperty("forecastSnapshotRetrievedAtUtc").GetString(),
                secondManifest.RootElement.GetProperty("forecastSnapshotRetrievedAtUtc").GetString());
            Assert.Equal(firstFingerprint, ParseLine(secondOutput, "Experiment fingerprint: "));
            string secondJson = Path.Combine(root, "second.json");
            Assert.Equal(0, (await RunCliAsync("a1", "export", "--execution", secondId, "--store", storagePath, "--format", "json", "--output", secondJson)).Exit);
            Assert.Equal(await File.ReadAllBytesAsync(firstJson), await File.ReadAllBytesAsync(secondJson));

            (int compareExit, string compareOutput) = await RunCliAsync("a1", "compare", "--left", firstId, "--right", secondId, "--store", storagePath);
            Assert.Equal(0, compareExit);
            Assert.Contains("Cohort compatibility: comparable", compareOutput, StringComparison.Ordinal);
            Assert.Contains("MeanAbsoluteError", compareOutput, StringComparison.Ordinal);
            Assert.Contains("coverage/scoreableRows", compareOutput, StringComparison.Ordinal);

            string artifactDirectory = Path.Combine(storagePath, "a1", "artifacts", firstId);
            string manifestPath = Path.Combine(artifactDirectory, "manifest.json");
            byte[] manifest = await File.ReadAllBytesAsync(manifestPath);
            JsonObject legacyManifest = JsonNode.Parse(manifest)!.AsObject();
            legacyManifest.Remove("forecastSnapshotRetrievedAtUtc");
            legacyManifest.Remove("outcomeSnapshotRetrievedAtUtc");
            await File.WriteAllTextAsync(manifestPath, legacyManifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            _ = await store.GetArtifactsAsync(first, CancellationToken.None);
            await File.WriteAllBytesAsync(manifestPath, manifest);

            string manifestText = Encoding.UTF8.GetString(manifest);
            await File.WriteAllTextAsync(manifestPath, manifestText.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 99", StringComparison.Ordinal), new UTF8Encoding(false));
            await Assert.ThrowsAsync<UnsupportedA1ResearchSchemaException>(() => store.GetArtifactsAsync(first, CancellationToken.None));
            await File.WriteAllBytesAsync(manifestPath, manifest);

            string forecastsPath = Path.Combine(artifactDirectory, "forecasts.json");
            byte[] forecastsBytes = await File.ReadAllBytesAsync(forecastsPath);
            byte[] corruptForecasts = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(forecastsBytes).Replace("forecastStatus", "forecastStatus-corrupt", StringComparison.Ordinal));
            await File.WriteAllBytesAsync(forecastsPath, corruptForecasts);
            await Assert.ThrowsAsync<CorruptA1ResearchArtifactException>(() => store.GetArtifactsAsync(first, CancellationToken.None));
            await File.WriteAllBytesAsync(forecastsPath, forecastsBytes);

            string changedAsOfConfigPath = Path.Combine(root, "research-different-asof.json");
            string changedAsOfConfig = (await File.ReadAllTextAsync(configPath))
                .Replace("2025-01-01T00:00:00Z", "2025-01-02T00:00:00Z", StringComparison.Ordinal);
            await File.WriteAllTextAsync(changedAsOfConfigPath, changedAsOfConfig, new UTF8Encoding(false));
            (int changedAsOfExit, string changedAsOfOutput) = await RunCliAsync("a1", "run", "--config", changedAsOfConfigPath);
            Assert.Equal(0, changedAsOfExit);
            string changedAsOfId = ParseLine(changedAsOfOutput, "Execution ID: ");
            (int incompatibleCompareExit, string incompatibleCompareOutput) = await RunCliAsync(
                "a1", "compare", "--left", firstId, "--right", changedAsOfId, "--store", storagePath);
            Assert.Equal(0, incompatibleCompareExit);
            Assert.Contains("WARNING: incompatible", incompatibleCompareOutput, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Store_RejectsSemanticArtifactTamperingAfterChecksumsAreRecomputed()
    {
        string root = Path.Combine(Path.GetTempPath(), $"aetherion-a1-semantic-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            DateOnly[] sessions = CreateSessions(80);
            string csvPath = Path.Combine(root, "prices.csv");
            string configPath = Path.Combine(root, "research.json");
            string storagePath = Path.Combine(root, "store");
            await File.WriteAllTextAsync(csvPath, CreateCsv(sessions), new UTF8Encoding(false));
            await File.WriteAllTextAsync(configPath, CreateConfiguration(csvPath, storagePath, sessions), new UTF8Encoding(false));
            (int exit, string output) = await RunCliAsync("a1", "run", "--config", configPath);
            Assert.Equal(0, exit);

            A1ResearchExecutionStore store = new(storagePath);
            A1ResearchExecutionRecord execution = await store.GetAsync(ParseLine(output, "Execution ID: "), CancellationToken.None);
            string artifactDirectory = Path.Combine(storagePath, "a1", "artifacts", execution.ExecutionId);
            string[] artifactNames = ["specification.json", "forecasts.json", "evaluation.json", "metrics.json"];
            Dictionary<string, byte[]> originals = artifactNames.ToDictionary(
                name => name,
                name => File.ReadAllBytes(Path.Combine(artifactDirectory, name)),
                StringComparer.Ordinal);
            byte[] originalManifest = File.ReadAllBytes(Path.Combine(artifactDirectory, "manifest.json"));

            (string File, string Description, Action<JsonNode> Mutate)[] cases =
            [
                ("forecasts.json", "forecast model configuration differs", document =>
                    document["rows"]![0]!["modelConfiguration"]!["tampered"] = JsonValue.Create(true)),
                ("forecasts.json", "undeclared forecast horizon", document =>
                    document["rows"]![0]!["horizonTradingSessions"] = JsonValue.Create(99)),
                ("forecasts.json", "duplicate forecast identity", document =>
                    ((JsonArray)document["rows"]!).Add(document["rows"]![0]!.DeepClone())),
                ("evaluation.json", "evaluation-as-of mismatch", document =>
                    document["evaluationAsOfUtc"] = JsonValue.Create("2025-01-02T00:00:00.0000000Z")),
                ("evaluation.json", "outcome snapshot fingerprint mismatch", document =>
                    document["outcomeSnapshotContentFingerprint"] = JsonValue.Create(
                        $"{SnapshotContentFingerprint.SchemaIdentifier}:{new string('0', 64)}")),
                ("evaluation.json", "unknown forecast identity", document =>
                    document["rows"]![0]!["originSession"] = JsonValue.Create("2020-01-02")),
                ("metrics.json", "undeclared metric model", document =>
                    document["groups"]![0]!["modelIdentity"]!["modelIdentifier"] = JsonValue.Create("unknown.model")),
                ("metrics.json", "invalid metric coverage", document =>
                    document["groups"]![0]!["coverage"]!["scoreableRows"] = JsonValue.Create(10000)),
                ("manifest.json", "manifest model identity mismatch", document =>
                    document["models"]![0]!["modelIdentifier"] = JsonValue.Create("unknown.model")),
                ("specification.json", "specification content does not match embedded fingerprint", document =>
                    document["specification"]!["models"]![0]!["configuration"]!["tampered"] = JsonValue.Create(true))
            ];

            foreach ((string artifactName, string description, Action<JsonNode> mutate) in cases)
            {
                foreach ((string name, byte[] bytes) in originals)
                {
                    await File.WriteAllBytesAsync(Path.Combine(artifactDirectory, name), bytes);
                }

                await File.WriteAllBytesAsync(Path.Combine(artifactDirectory, "manifest.json"), originalManifest);
                string path = Path.Combine(artifactDirectory, artifactName);
                JsonNode document = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
                mutate(document);
                byte[] changed = Encoding.UTF8.GetBytes(document.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                await File.WriteAllBytesAsync(path, changed);

                if (artifactName != "manifest.json")
                {
                    JsonNode manifest = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(artifactDirectory, "manifest.json")))!;
                    JsonArray inventory = (JsonArray)manifest["artifactInventory"]!;
                    JsonObject entry = inventory.Select(item => (JsonObject)item!).Single(item =>
                        string.Equals(item["name"]!.GetValue<string>(), artifactName, StringComparison.Ordinal));
                    entry["sha256"] = JsonValue.Create(Convert.ToHexString(SHA256.HashData(changed)).ToLowerInvariant());
                    await File.WriteAllTextAsync(
                        Path.Combine(artifactDirectory, "manifest.json"),
                        manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }),
                        new UTF8Encoding(false));
                }

                try
                {
                    await store.GetArtifactsAsync(execution, CancellationToken.None);
                    Assert.Fail($"Semantic validation accepted {description}.");
                }
                catch (CorruptA1ResearchArtifactException)
                {
                }
            }
    }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Runner_CancellationPersistsCanceledAndDoesNotPublishCompletedArtifacts()
    {
        string root = Path.Combine(Path.GetTempPath(), $"aetherion-a1-canceled-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            DateOnly[] sessions = CreateSessions(4);
            DateTimeOffset now = DateTimeOffset.UtcNow;
            Instrument instrument = new("SYNTH-CANCEL", "CANCEL", "NYSE", "USD");
            MarketDataProvenance provenance = new("test-source", now, PriceAdjustmentPolicy.SplitAdjusted, datasetId: "test-data");
            UsEquityTradingCalendar calendar = new("NYSE");
            await using MemoryStream csv = new(Encoding.UTF8.GetBytes(CreateCsv(sessions)));
            CsvFixtureLoadResult load = await new CsvMarketDataFixtureLoader().LoadAsync(
                csv,
                new CsvFixtureLoadOptions(instrument, provenance, calendar, "cancel-snapshot", now, "1"),
                CancellationToken.None);
            Assert.True(load.Succeeded, string.Join("; ", load.Validation.Diagnostics.Select(item => item.Message)));
            MarketDataSnapshot snapshot = load.Snapshot!;

            ForecastEvaluationSpecification evaluation = new(
                sessions[3], sessions[3], [ForecastMetric.MeanAbsoluteError],
                MissingOutcomePolicy.RetainAsUnscored,
                DirectionalAccuracyTiePolicy.CountAsIncorrect,
                RelativeMetricDenominatorPolicy.MarkUndefinedWhenNaiveMaeIsZero);
            WalkForwardSpecification walkForward = new(
                sessions[2], sessions[2], 1, [new ForecastHorizon(1)],
                ForecastOriginCutoffPolicy.OriginAdjustedCloseAvailableAtUtc,
                new TrainingWindowSpecification(TrainingWindowMode.Expanding, 2, null, MissingSessionBehavior.RejectWindow),
                evaluation);
            using CancellationTokenSource cancellation = new();
            WalkForwardRequest request = new(
                snapshot,
                walkForward,
                [new WalkForwardModelDefinition(new CancelingForecastModel(cancellation), CanonicalJsonConfiguration.Empty)],
                calendar,
                "NYSE",
                "test-calendar-v1");
            A1ResearchExecutionStore store = new(Path.Combine(root, "store"));

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new A1ResearchExperimentRunner().RunAsync(
                request,
                snapshot,
                new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero),
                new CanonicalJsonConfiguration("{}"),
                "session-policy-v1",
                store,
                ".NET test runtime",
                cancellation.Token));

            A1ResearchExecutionRecord record = Assert.Single(await store.ListAsync(CancellationToken.None));
            Assert.Equal(A1ResearchExecutionStatus.Canceled, record.Status);
            Assert.Null(record.ArtifactReference);
            Assert.False(Directory.Exists(Path.Combine(root, "store", "a1", "artifacts", record.ExecutionId)));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Runner_PersistsExecutionFailureDiagnosticWithoutPublishingArtifacts()
    {
        string root = Path.Combine(Path.GetTempPath(), $"aetherion-a1-failed-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            DateOnly[] sessions = CreateSessions(80);
            string csvPath = Path.Combine(root, "prices.csv");
            string configPath = Path.Combine(root, "research.json");
            string storagePath = Path.Combine(root, "store");
            await File.WriteAllTextAsync(csvPath, CreateCsv(sessions), new UTF8Encoding(false));
            string configuration = CreateConfiguration(csvPath, storagePath, sessions)
                .Replace(sessions[66].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "2201-01-04", StringComparison.Ordinal);
            await File.WriteAllTextAsync(configPath, configuration, new UTF8Encoding(false));

            (int exit, string output) = await RunCliAsync("a1", "run", "--config", configPath);
            Assert.Equal(1, exit);
            Assert.Contains("A1 execution", output, StringComparison.Ordinal);
            A1ResearchExecutionStore store = new(storagePath);
            A1ResearchExecutionRecord failed = Assert.Single(await store.ListAsync(CancellationToken.None));
            Assert.Equal(A1ResearchExecutionStatus.Failed, failed.Status);
            Assert.Contains("NotSupportedException", failed.Failure, StringComparison.Ordinal);
            Assert.Null(failed.ArtifactReference);
            Assert.False(Directory.Exists(Path.Combine(storagePath, "a1", "artifacts", failed.ExecutionId)));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Run_RetainsInsufficientForecastsAndUnknownOutcomeAvailabilityInArtifacts()
    {
        string root = Path.Combine(Path.GetTempPath(), $"aetherion-a1-ledgers-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            string forecastCsv = Path.Combine(root, "forecasts.csv");
            string outcomeCsv = Path.Combine(root, "outcomes.csv");
            string configPath = Path.Combine(root, "research.json");
            string storagePath = Path.Combine(root, "store");
            DateOnly[] sessions = CreateSessions(80);
            await File.WriteAllTextAsync(forecastCsv, CreateCsv(sessions), new UTF8Encoding(false));
            await File.WriteAllTextAsync(outcomeCsv, CreateCsv(sessions, availabilityKnown: false), new UTF8Encoding(false));
            string configuration = CreateConfiguration(forecastCsv, storagePath, sessions, outcomeCsv);
            configuration = configuration.Replace("\"minimumObservations\": 60", "\"minimumObservations\": 80", StringComparison.Ordinal);
            await File.WriteAllTextAsync(configPath, configuration, new UTF8Encoding(false));

            (int exit, string output) = await RunCliAsync("a1", "run", "--config", configPath);
            Assert.Equal(0, exit);
            string executionId = ParseLine(output, "Execution ID: ");
            A1ResearchExecutionStore store = new(storagePath);
            A1ResearchExecutionRecord execution = await store.GetAsync(executionId, CancellationToken.None);
            A1StoredResearchArtifacts artifacts = await store.GetArtifactsAsync(execution, CancellationToken.None);
            using JsonDocument forecasts = JsonDocument.Parse(artifacts.Artifacts["forecasts.json"]);
            JsonElement[] harmonicRows = forecasts.RootElement.GetProperty("rows").EnumerateArray()
                .Where(row => row.GetProperty("modelIdentity").GetProperty("modelIdentifier").GetString() == "tensorspace.harmonic")
                .ToArray();
            Assert.Equal(2, harmonicRows.Length);
            Assert.All(harmonicRows, row =>
            {
                Assert.Equal("InsufficientHistory", row.GetProperty("forecastStatus").GetString());
                Assert.Equal(JsonValueKind.Null, row.GetProperty("predictedAdjustedClose").ValueKind);
            });

            using JsonDocument evaluation = JsonDocument.Parse(artifacts.Artifacts["evaluation.json"]);
            JsonElement[] rows = evaluation.RootElement.GetProperty("rows").EnumerateArray().ToArray();
            Assert.NotEmpty(rows);
            Assert.All(rows, row =>
            {
                Assert.Equal("AvailabilityUnknown", row.GetProperty("outcomeStatus").GetString());
                Assert.Equal(JsonValueKind.Null, row.GetProperty("outcomeAvailableAtUtc").ValueKind);
            });
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Cli_RejectsUnknownA1ConfigurationPropertiesWithoutCreatingExecution()
    {
        string root = Path.Combine(Path.GetTempPath(), $"aetherion-a1-invalid-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            string path = Path.Combine(root, "invalid.json");
            await File.WriteAllTextAsync(path, "{\"schemaVersion\":1,\"unexpected\":true}");
            (int exit, string output) = await RunCliAsync("a1", "run", "--config", path);
            Assert.Equal(2, exit);
            Assert.Contains("unknown property 'unexpected'", output, StringComparison.Ordinal);
            Assert.False(Directory.Exists(Path.Combine(root, "a1")));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private static async Task<(int Exit, string Output)> RunCliAsync(params string[] args)
    {
        using StringWriter output = new(CultureInfo.InvariantCulture);
        int exit = await AetherionCliHost.RunAsync(args, output, CancellationToken.None);
        return (exit, output.ToString());
    }

    private static DateOnly[] CreateSessions(int count)
    {
        UsEquityTradingCalendar calendar = new("NYSE");
        List<DateOnly> dates = [new DateOnly(2024, 1, 2)];
        while (dates.Count < count)
        {
            dates.Add(calendar.NextTradingSession(dates[^1]));
        }

        return dates.ToArray();
    }

    private static string CreateCsv(DateOnly[] sessions, bool availabilityKnown = true)
    {
        StringBuilder csv = new();
        csv.AppendLine("# Aetherion Market Data Fixture v1");
        csv.AppendLine("SessionDate,Open,High,Low,Close,AdjustedClose,Volume,DataAvailableAtUtc,ProviderRevisionId");
        for (int index = 0; index < sessions.Length; index++)
        {
            decimal close = 100m + (index * 0.25m) + (decimal)(Math.Sin(index * 0.3141592653589793) * 2d);
            close = decimal.Round(close, 4, MidpointRounding.ToEven);
            DateTimeOffset available = new(sessions[index].ToDateTime(new TimeOnly(22, 0)), TimeSpan.Zero);
            csv.Append(sessions[index].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
                .Append((close - 0.2m).ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append((close + 1m).ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append((close - 1m).ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(close.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(close.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append("1000,")
                .Append(availabilityKnown ? available.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture) : string.Empty).Append(',')
                .Append("revision-").Append(index.ToString(CultureInfo.InvariantCulture)).AppendLine();
        }

        return csv.ToString();
    }

    private static string CreateConfiguration(string csvPath, string storagePath, DateOnly[] sessions, string? outcomeCsvPath = null)
    {
        string origin = sessions[66].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string targetStart = sessions[67].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string targetEnd = sessions[68].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        DateTimeOffset asOf = new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        return $$"""
        {
          "schemaVersion": 1,
          "marketData": {
            "csvPath": "{{Path.GetFileName(csvPath)}}",
            {{(outcomeCsvPath is null ? string.Empty : $"\"outcomeCsvPath\": \"{Path.GetFileName(outcomeCsvPath)}\",")}}
            "snapshotId": "synthetic-snapshot",
            "instrument": { "instrumentId": "SYNTH-TEST", "symbol": "SYNTH", "exchange": "NYSE", "currency": "USD", "assetType": "Equity" },
            "sourceId": "synthetic-source",
            "datasetId": "synthetic-dataset",
            "datasetVersion": "1",
            "adjustmentPolicy": "SplitAdjusted"
          },
          "calendar": { "identifier": "NYSE", "version": "test-calendar-v1", "sessionPolicyVersion": "session-policy-v1", "exceptionalClosures": [] },
          "walkForward": {
            "originStartSession": "{{origin}}",
            "originEndSession": "{{origin}}",
            "originStrideTradingSessions": 1,
            "horizons": [1, 2],
            "trainingWindow": { "mode": "Expanding", "minimumObservationCount": 2, "maximumLookbackTradingSessions": null, "missingSessionBehavior": "RejectWindow" },
            "evaluation": {
              "targetWindowStartSession": "{{targetStart}}",
              "targetWindowEndSession": "{{targetEnd}}",
              "metrics": ["MeanAbsoluteError", "RootMeanSquaredError", "DirectionalAccuracy", "RelativeMaeVsNaive"],
              "missingOutcomePolicy": "RetainAsUnscored",
              "directionalAccuracyTiePolicy": "CountAsIncorrect",
              "relativeMetricDenominatorPolicy": "MarkUndefinedWhenNaiveMaeIsZero",
              "evaluationAsOfUtc": "{{asOf:yyyy-MM-dd'T'HH:mm:ss'Z'}}"
            }
          },
          "models": [
            { "identifier": "baseline.naive", "version": "1.0", "configuration": {}, "seed": null },
            { "identifier": "baseline.drift", "version": "1.0", "configuration": {}, "seed": null },
            { "identifier": "tensorspace.harmonic", "version": "1.0", "configuration": { "absoluteTolerance": 1e-10, "frequencyCyclesPerSession": 0.05, "includeLinearTrend": true, "maximumConditionNumber": 10000000, "minimumObservations": 60, "relativeTolerance": 1e-8, "schemaVersion": 1 }, "seed": null }
          ],
          "storageDirectory": "{{Path.GetFileName(storagePath)}}"
        }
        """;
    }

    private static string ParseLine(string output, string prefix) => output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
        .Single(line => line.StartsWith(prefix, StringComparison.Ordinal))[prefix.Length..].Trim();

    private sealed class CancelingForecastModel(CancellationTokenSource cancellation) : IForecastModel
    {
        public ForecastModelIdentity Identity { get; } = new("test.cancel", "1");

        public Task<ForecastModelResult> ForecastAsync(ForecastModelRequest request, CancellationToken cancellationToken)
        {
            cancellation.Cancel();
            return Task.FromCanceled<ForecastModelResult>(cancellationToken);
        }
    }
}
