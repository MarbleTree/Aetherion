using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using Aetherion.Application.Research;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Calendars;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Models;
using Aetherion.Research.Specifications;

namespace Aetherion.IntegrationTests;

public sealed class ControlledValidationWorkflowIntegrationTests
{
    [Fact]
    public void ScenarioFactory_GeneratesPositiveCalendarBoundedRepeatableScenarios()
    {
        foreach (string scenarioId in ControlledValidationScenarioFactory.DefaultScenarioIds)
        {
            ValidationScenario scenario = ControlledValidationScenarioFactory.Create(scenarioId);
            UsEquityTradingCalendar calendar = new(ControlledValidationScenarioFactory.CalendarIdentifier);
            Assert.All(scenario.ForecastRequest.Snapshot.Bars, bar =>
            {
                Assert.True(bar.AdjustedClose > 0m);
                Assert.True(calendar.IsTradingSession(bar.SessionDate));
            });
        }

        ValidationScenario constant = ControlledValidationScenarioFactory.Create("constant-price");
        Assert.All(constant.ForecastRequest.Snapshot.Bars, bar => Assert.Equal(100m, bar.AdjustedClose));

        ValidationScenario linear = ControlledValidationScenarioFactory.Create("linear-trend");
        Assert.Equal(0.1m, linear.ForecastRequest.Snapshot.Bars[1].AdjustedClose - linear.ForecastRequest.Snapshot.Bars[0].AdjustedClose);

        ValidationScenario harmonic = ControlledValidationScenarioFactory.Create("harmonic-signal");
        Assert.Equal(0.4m, harmonic.ForecastRequest.Snapshot.Bars[20].AdjustedClose - harmonic.ForecastRequest.Snapshot.Bars[0].AdjustedClose);
        Assert.Equal("0.05", harmonic.Parameters["frequencyCyclesPerSession"]);

        ValidationScenario regime = ControlledValidationScenarioFactory.Create("regime-change");
        Assert.Equal(regime.ForecastRequest.Snapshot.Bars[90].SessionDate, regime.RegimeChangeSession);
        Assert.Equal(-0.1m, regime.ForecastRequest.Snapshot.Bars[91].AdjustedClose - regime.ForecastRequest.Snapshot.Bars[90].AdjustedClose);

        ValidationScenario noiseA = ControlledValidationScenarioFactory.Create("deterministic-noise", 42);
        ValidationScenario noiseB = ControlledValidationScenarioFactory.Create("deterministic-noise", 42);
        ValidationScenario noiseC = ControlledValidationScenarioFactory.Create("deterministic-noise", 43);
        Assert.Equal(
            MarketDataSnapshotFingerprinter.Compute(noiseA.ForecastRequest.Snapshot),
            MarketDataSnapshotFingerprinter.Compute(noiseB.ForecastRequest.Snapshot));
        Assert.NotEqual(
            MarketDataSnapshotFingerprinter.Compute(noiseA.ForecastRequest.Snapshot),
            MarketDataSnapshotFingerprinter.Compute(noiseC.ForecastRequest.Snapshot));

        ValidationScenario missing = ControlledValidationScenarioFactory.Create("missing-availability");
        Assert.DoesNotContain(missing.ForecastRequest.Snapshot.Bars, bar => bar.SessionDate == CreateSession(missing, 35) || bar.SessionDate == CreateSession(missing, 36));
        Assert.Equal("rolling-80-minimum-60", missing.Parameters["trainingWindow"]);
        Assert.Null(missing.ForecastRequest.Snapshot.Bars.Single(bar => bar.SessionDate == CreateSession(missing, 100)).Provenance!.DataAvailableAtUtc);
        Assert.Equal(CreateSession(missing, 95), DateOnly.FromDateTime(missing.ForecastRequest.Snapshot.Bars.Single(bar => bar.SessionDate == CreateSession(missing, 85)).Provenance!.DataAvailableAtUtc!.Value.UtcDateTime));
        Assert.DoesNotContain(missing.OutcomeSnapshot.Bars, bar => bar.SessionDate == CreateSession(missing, 95));
        Assert.Equal(
            new DateTimeOffset(2025, 1, 2, 22, 0, 0, TimeSpan.Zero),
            missing.OutcomeSnapshot.Bars.Single(bar => bar.SessionDate == CreateSession(missing, 90)).Provenance!.DataAvailableAtUtc);
        Assert.Null(missing.OutcomeSnapshot.Bars.Single(bar => bar.SessionDate == CreateSession(missing, 91)).Provenance!.DataAvailableAtUtc);
    }

    [Fact]
    public async Task Runner_ExecutesAllScenariosAndKeepsEmptyCommonCohortsUnavailable()
    {
        string outputDirectory = CreateTemporaryDirectory();
        try
        {
            ValidationReport report = await new ControlledValidationRunner().RunAsync(
                new ControlledValidationSpecification(),
                outputDirectory,
                CancellationToken.None);

            Assert.Equal(6, report.Scenarios.Length);
            Assert.Equal(ControlledValidationScenarioFactory.DefaultScenarioIds, report.Scenarios.Select(scenario => scenario.ScenarioIdentifier));
            Assert.True(report.Succeeded, string.Join(Environment.NewLine, report.Scenarios.SelectMany(scenario => scenario.Checks)
                .Where(check => check.Status is ValidationCheckStatus.Failed or ValidationCheckStatus.Inconclusive)
                .Select(check => $"{check.CheckId}: {check.Detail}")));
            Assert.All(report.Scenarios, scenario =>
            {
                Assert.Equal(7, scenario.Checks.Length);
                Assert.All(scenario.Checks, check => Assert.True(check.Status is ValidationCheckStatus.Passed or ValidationCheckStatus.NotApplicable));
                Assert.Equal(4, scenario.ArtifactChecksums.Length);
                Assert.All(scenario.ArtifactChecksums, checksum => Assert.Equal(64, checksum.Sha256.Length));
                Assert.Equal(3, scenario.ModelResults.Select(result => result.ModelIdentifier).Distinct(StringComparer.Ordinal).Count());

                ValidationCheckResult isolation = scenario.Checks.Single(check => check.CheckId == "pointInTimeIsolation");
                int expectedEligibleOrigins = scenario.ScenarioIdentifier == "missing-availability" ? 20 : 11;
                Assert.Contains($"eligibleOrigins={expectedEligibleOrigins}", isolation.Detail, StringComparison.Ordinal);
                Assert.Contains($"futurePriceMutationOrigins={expectedEligibleOrigins}", isolation.Detail, StringComparison.Ordinal);
                int expectedComparisons = scenario.ScenarioIdentifier == "missing-availability" ? 225 : 99;
                Assert.Contains($"modelHorizonForecastComparisons={expectedComparisons}", isolation.Detail, StringComparison.Ordinal);
                Assert.Contains("mismatches=0", isolation.Detail, StringComparison.Ordinal);
                string futureOrigins = isolation.Detail.Split("futurePriceMutationOriginSessions=", 2)[1].Split(';')[0];
                ValidationScenario fixture = ControlledValidationScenarioFactory.Create(scenario.ScenarioIdentifier);
                int firstIndex = scenario.ScenarioIdentifier == "missing-availability" ? 15 : 70;
                int middleIndex = scenario.ScenarioIdentifier == "missing-availability" ? 65 : 95;
                Assert.Contains(CreateSession(fixture, firstIndex).ToString("yyyy-MM-dd"), futureOrigins, StringComparison.Ordinal);
                Assert.Contains(CreateSession(fixture, middleIndex).ToString("yyyy-MM-dd"), futureOrigins, StringComparison.Ordinal);
                Assert.Contains(CreateSession(fixture, 120).ToString("yyyy-MM-dd"), futureOrigins, StringComparison.Ordinal);
            });

            ValidationScenarioResult constant = report.Scenarios.Single(scenario => scenario.ScenarioIdentifier == "constant-price");
            Assert.All(constant.ModelResults.Where(result => result.ModelIdentifier is "baseline.naive" or "baseline.drift"), result =>
            {
                Assert.Equal("Calculated", result.CommonCohortMae.Status);
                Assert.Equal(0d, result.CommonCohortMae.Value);
            });
            Assert.All(constant.ModelResults.Where(result => result.ModelIdentifier != "baseline.naive"), result =>
                Assert.Equal("UndefinedZeroNaiveMae", result.RelativeMaeStatus));

            ValidationScenarioResult linear = report.Scenarios.Single(scenario => scenario.ScenarioIdentifier == "linear-trend");
            Assert.Equal(0.1d, linear.ModelResults.Single(result => result.ModelIdentifier == "baseline.naive" && result.HorizonTradingSessions == 1).CommonCohortMae.Value);
            Assert.Equal(0.5d, linear.ModelResults.Single(result => result.ModelIdentifier == "baseline.naive" && result.HorizonTradingSessions == 5).CommonCohortMae.Value);
            Assert.Equal(1d, linear.ModelResults.Single(result => result.ModelIdentifier == "baseline.naive" && result.HorizonTradingSessions == 10).CommonCohortMae.Value);

            ValidationScenarioResult regime = report.Scenarios.Single(scenario => scenario.ScenarioIdentifier == "regime-change");
            Assert.Equal(CreateSession(ControlledValidationScenarioFactory.Create("regime-change"), 90), regime.RegimeChangeSession);

            ValidationScenarioResult missing = report.Scenarios.Single(scenario => scenario.ScenarioIdentifier == "missing-availability");
            Assert.Contains(missing.ModelResults, result => result.CommonCohortCount == 0
                && result.CommonCohortMae.Value is null
                && result.CommonCohortUnavailableReason is not null);
            Assert.Contains(missing.ModelResults, result => result.FailedForecasts > 0);
            Assert.Contains(missing.ModelResults, result => result.MissingOutcomes > 0);
            Assert.Contains(missing.ModelResults, result => result.NotYetAvailableOutcomes > 0);
            Assert.Contains(missing.ModelResults, result => result.AvailabilityUnknownOutcomes > 0);
            Assert.Equal("Rolling", missing.TrainingWindowMode);
            Assert.Equal(80, missing.MaximumLookbackTradingSessions);
            ValidationCheckResult missingIsolation = missing.Checks.Single(check => check.CheckId == "pointInTimeIsolation");
            Assert.Contains("futurePriceMutationOrigins=20", missingIsolation.Detail, StringComparison.Ordinal);
            Assert.Contains("delayedAvailabilityMutationOrigins=1", missingIsolation.Detail, StringComparison.Ordinal);
            Assert.Contains("unknownAvailabilityMutationOrigins=4", missingIsolation.Detail, StringComparison.Ordinal);
            Assert.Contains("modelHorizonForecastComparisons=225", missingIsolation.Detail, StringComparison.Ordinal);
            Assert.Contains($"delayedAvailabilityMutationOriginSessions={CreateSession(ControlledValidationScenarioFactory.Create("missing-availability"), 90):yyyy-MM-dd}", missingIsolation.Detail, StringComparison.Ordinal);
            string unknownOrigins = missingIsolation.Detail.Split("unknownAvailabilityMutationOriginSessions=", 2)[1].Split(';')[0];
            foreach (int originIndex in new[] { 105, 110, 115, 120 })
            {
                Assert.Contains(CreateSession(ControlledValidationScenarioFactory.Create("missing-availability"), originIndex).ToString("yyyy-MM-dd"), unknownOrigins, StringComparison.Ordinal);
            }

            byte[] fullReport = await File.ReadAllBytesAsync(Path.Combine(outputDirectory, "validation-report.json"));
            using var parsed = ValidationReportSerializer.Parse(fullReport);
            Assert.Equal(ValidationReport.CurrentSchemaId, parsed.RootElement.GetProperty("schemaId").GetString());
            Assert.Throws<NotSupportedException>(() => ValidationReportSerializer.Parse(Encoding.UTF8.GetBytes(
                "{\"schemaId\":\"aetherion.a1.controlled-validation.v1\",\"schemaVersion\":2}")));
        }
        finally
        {
            DeleteTemporaryDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task PointInTimeIsolation_IsInconclusiveWhenNoFutureObservationsCanBeMutated()
    {
        ValidationScenario baseline = ControlledValidationScenarioFactory.Create("constant-price");
        DateOnly finalSession = baseline.ForecastRequest.Snapshot.Bars[^1].SessionDate;
        WalkForwardSpecification originalSpecification = baseline.ForecastRequest.Specification;
        WalkForwardSpecification finalOriginSpecification = new(
            finalSession,
            finalSession,
            1,
            originalSpecification.ForecastHorizons,
            originalSpecification.CutoffPolicy,
            originalSpecification.TrainingWindow,
            originalSpecification.Evaluation);
        WalkForwardRequest request = new(
            baseline.ForecastRequest.Snapshot,
            finalOriginSpecification,
            baseline.ForecastRequest.Models,
            baseline.ForecastRequest.TradingCalendar,
            baseline.ForecastRequest.CalendarIdentifier,
            baseline.ForecastRequest.CalendarVersion,
            baseline.ForecastRequest.RandomSeed);
        ValidationScenario scenario = baseline with { ForecastRequest = request };
        WalkForwardCoordinator coordinator = new();
        WalkForwardResult original = await coordinator.ExecuteAsync(request, CancellationToken.None);

        ValidationCheckResult check = await PointInTimeIsolationValidator.ValidateAsync(
            scenario,
            original,
            coordinator,
            CancellationToken.None);

        Assert.Equal(ValidationCheckStatus.Inconclusive, check.Status);
        Assert.Contains("eligibleOrigins=1", check.Detail, StringComparison.Ordinal);
        Assert.Contains("futurePriceMutationOrigins=0", check.Detail, StringComparison.Ordinal);
        Assert.Contains("futurePrice:no adjusted-close bar exists after origin x1", check.Detail, StringComparison.Ordinal);
        Assert.Contains("modelHorizonForecastComparisons=0", check.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PointInTimeIsolation_FailsWhenTestOnlyModelUsesMutatedFuturePrice()
    {
        ValidationScenario baseline = ControlledValidationScenarioFactory.Create("constant-price");
        TestOnlyFutureReadingModel leakingModel = new();
        WalkForwardRequest request = new(
            baseline.ForecastRequest.Snapshot,
            baseline.ForecastRequest.Specification,
            [new WalkForwardModelDefinition(leakingModel, CanonicalJsonConfiguration.Empty)],
            baseline.ForecastRequest.TradingCalendar,
            baseline.ForecastRequest.CalendarIdentifier,
            baseline.ForecastRequest.CalendarVersion,
            baseline.ForecastRequest.RandomSeed);
        ValidationScenario scenario = baseline with { ForecastRequest = request };
        string originalSnapshotFingerprint = MarketDataSnapshotFingerprinter.Compute(request.Snapshot).Value;
        string outcomeSnapshotFingerprint = MarketDataSnapshotFingerprinter.Compute(scenario.OutcomeSnapshot).Value;
        decimal originalFuturePrice = request.Snapshot.Bars[^1].AdjustedClose!.Value;
        leakingModel.FuturePriceReadOutsideTraining = originalFuturePrice;
        WalkForwardCoordinator coordinator = new();
        WalkForwardResult original = await coordinator.ExecuteAsync(request, CancellationToken.None);
        leakingModel.FuturePriceReadOutsideTraining = checked(originalFuturePrice * 2m);

        ValidationCheckResult check = await PointInTimeIsolationValidator.ValidateAsync(
            scenario,
            original,
            coordinator,
            CancellationToken.None);

        Assert.Equal(ValidationCheckStatus.Failed, check.Status);
        Assert.Contains("futurePriceMutationOrigins=11", check.Detail, StringComparison.Ordinal);
        Assert.Contains("mismatches=33", check.Detail, StringComparison.Ordinal);
        Assert.Equal(originalSnapshotFingerprint, MarketDataSnapshotFingerprinter.Compute(request.Snapshot).Value);
        Assert.Equal(outcomeSnapshotFingerprint, MarketDataSnapshotFingerprinter.Compute(scenario.OutcomeSnapshot).Value);
        Assert.Equal(originalFuturePrice, request.Snapshot.Bars[^1].AdjustedClose);
    }

    [Fact]
    public async Task PointInTimeIsolation_DelayedAndUnknownPriceMutationsRemainExcludedFromTraining()
    {
        ValidationScenario baseline = ControlledValidationScenarioFactory.Create("missing-availability");
        TrainingSensitiveModel model = new();
        WalkForwardRequest request = new(
            baseline.ForecastRequest.Snapshot,
            baseline.ForecastRequest.Specification,
            [new WalkForwardModelDefinition(model, CanonicalJsonConfiguration.Empty)],
            baseline.ForecastRequest.TradingCalendar,
            baseline.ForecastRequest.CalendarIdentifier,
            baseline.ForecastRequest.CalendarVersion,
            baseline.ForecastRequest.RandomSeed);
        ValidationScenario scenario = baseline with { ForecastRequest = request };
        WalkForwardCoordinator coordinator = new();
        WalkForwardResult original = await coordinator.ExecuteAsync(request, CancellationToken.None);
        string snapshotFingerprint = MarketDataSnapshotFingerprinter.Compute(request.Snapshot).Value;
        string outcomeFingerprint = MarketDataSnapshotFingerprinter.Compute(scenario.OutcomeSnapshot).Value;

        ValidationCheckResult check = await PointInTimeIsolationValidator.ValidateAsync(
            scenario,
            original,
            coordinator,
            CancellationToken.None);

        Assert.Equal(ValidationCheckStatus.Passed, check.Status);
        Assert.Contains("eligibleOrigins=20", check.Detail, StringComparison.Ordinal);
        Assert.Contains("futurePriceMutationOrigins=20", check.Detail, StringComparison.Ordinal);
        Assert.Contains("delayedAvailabilityMutationOrigins=1", check.Detail, StringComparison.Ordinal);
        Assert.Contains("unknownAvailabilityMutationOrigins=4", check.Detail, StringComparison.Ordinal);
        Assert.Contains("modelHorizonForecastComparisons=75", check.Detail, StringComparison.Ordinal);
        DateOnly delayedSession = CreateSession(scenario, 85);
        DateOnly delayedTestOrigin = CreateSession(scenario, 90);
        Assert.All(model.ObservedTrainingSessions.Where(item => item.Origin == delayedTestOrigin), item =>
            Assert.DoesNotContain(delayedSession, item.Sessions));
        DateOnly unknownSession = CreateSession(scenario, 100);
        foreach (int originIndex in new[] { 105, 110, 115, 120 })
        {
            DateOnly origin = CreateSession(scenario, originIndex);
            Assert.All(model.ObservedTrainingSessions.Where(item => item.Origin == origin), item =>
                Assert.DoesNotContain(unknownSession, item.Sessions));
        }

        Assert.Equal(snapshotFingerprint, MarketDataSnapshotFingerprinter.Compute(request.Snapshot).Value);
        Assert.Equal(outcomeFingerprint, MarketDataSnapshotFingerprinter.Compute(scenario.OutcomeSnapshot).Value);
    }

    [Fact]
    public async Task PointInTimeIsolation_OnlyComparesSelectedOriginWhenLaterOriginsMayChange()
    {
        ValidationScenario scenario = ControlledValidationScenarioFactory.Create("linear-trend");
        TrainingSensitiveModel model = new();
        WalkForwardRequest request = new(
            scenario.ForecastRequest.Snapshot,
            scenario.ForecastRequest.Specification,
            [new WalkForwardModelDefinition(model, CanonicalJsonConfiguration.Empty)],
            scenario.ForecastRequest.TradingCalendar,
            scenario.ForecastRequest.CalendarIdentifier,
            scenario.ForecastRequest.CalendarVersion,
            scenario.ForecastRequest.RandomSeed);
        WalkForwardCoordinator coordinator = new();
        WalkForwardResult original = await coordinator.ExecuteAsync(request, CancellationToken.None);
        DateOnly firstOrigin = original.Origins[0].OriginSession;
        DateOnly laterOrigin = original.Origins[^1].OriginSession;
        MarketBar[] changedBars = request.Snapshot.Bars.Select(bar =>
        {
            if (bar.SessionDate <= firstOrigin) return bar;
            decimal changedPrice = checked(bar.AdjustedClose!.Value * 2m);
            return new MarketBar(bar.Instrument, bar.SessionDate, changedPrice, changedPrice, changedPrice, changedPrice,
                changedPrice, bar.Volume, bar.AdjustmentPolicy, bar.Provenance);
        }).ToArray();
        MarketDataSnapshot changedSnapshot = new(
            request.Snapshot.SnapshotId,
            request.Snapshot.Instrument,
            changedBars,
            request.Snapshot.Provenance,
            request.Snapshot.CreatedAtUtc,
            request.Snapshot.DatasetVersion);
        WalkForwardRequest changedRequest = new(
            changedSnapshot,
            request.Specification,
            request.Models,
            request.TradingCalendar,
            request.CalendarIdentifier,
            request.CalendarVersion,
            request.RandomSeed);
        WalkForwardResult changed = await coordinator.ExecuteAsync(changedRequest, CancellationToken.None);

        bool firstOriginUnchanged = PointInTimeIsolationValidator.OriginForecastsEqual(
            original,
            changed,
            original.Origins[0],
            changed.Origins[0],
            out int comparisons,
            out int mismatches);
        Assert.True(firstOriginUnchanged);
        Assert.Equal(3, comparisons);
        Assert.Equal(0, mismatches);
        Assert.False(PointInTimeIsolationValidator.OriginForecastsEqual(
            original,
            changed,
            original.Origins[^1],
            changed.Origins[^1],
            out _,
            out int laterMismatches));
        Assert.True(laterMismatches > 0);
        Assert.NotEqual(firstOrigin, laterOrigin);
    }

    [Fact]
    public async Task Cli_ValidatesMultipleSelectedScenariosAndWritesMachineReadableReport()
    {
        string outputDirectory = CreateTemporaryDirectory();
        try
        {
            using StringWriter output = new();
            int exitCode = await A1ResearchCliHost.RunAsync(
                ["validate", "--output-dir", outputDirectory, "--scenario", "linear-trend,constant-price"],
                output,
                CancellationToken.None);

            Assert.Equal(0, exitCode);
            Assert.Contains("Aetherion A1 Controlled Validation", output.ToString(), StringComparison.Ordinal);
            Assert.Contains("Methodology checks: Passed", output.ToString(), StringComparison.Ordinal);
            Assert.Contains("validation-report.json", output.ToString(), StringComparison.Ordinal);
            using JsonDocument document = ValidationReportSerializer.Parse(
                await File.ReadAllBytesAsync(Path.Combine(outputDirectory, "validation-report.json")));
            string[] selectedScenarios = document.RootElement.GetProperty("scenarios").EnumerateArray()
                .Select(item => item.GetProperty("scenarioIdentifier").GetString()!)
                .ToArray();
            Assert.Equal(new[] { "constant-price", "linear-trend" }, selectedScenarios);
        }
        finally
        {
            DeleteTemporaryDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task Cli_ValidationConfigSelectsScenarioAndResolvesOutputRelativeToConfig()
    {
        string configDirectory = CreateTemporaryDirectory();
        try
        {
            string configPath = Path.Combine(configDirectory, "validation.json");
            await File.WriteAllTextAsync(configPath,
                "{\"schemaVersion\":1,\"scenarioIds\":[\"constant-price\"],\"outputDirectory\":\"reports\"}");
            using StringWriter output = new();

            int exitCode = await A1ResearchCliHost.RunAsync(["validate", "--config", configPath], output, CancellationToken.None);

            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(Path.Combine(configDirectory, "reports", "validation-report.json")));
            using JsonDocument document = ValidationReportSerializer.Parse(
                await File.ReadAllBytesAsync(Path.Combine(configDirectory, "reports", "validation-report.json")));
            Assert.Equal("constant-price", document.RootElement.GetProperty("scenarios")[0].GetProperty("scenarioIdentifier").GetString());
        }
        finally
        {
            DeleteTemporaryDirectory(configDirectory);
        }
    }

    [Fact]
    public async Task Cli_RejectsUnsupportedValidationConfigVersionAsInvalidConfiguration()
    {
        string configDirectory = CreateTemporaryDirectory();
        try
        {
            string configPath = Path.Combine(configDirectory, "validation.json");
            await File.WriteAllTextAsync(configPath,
                "{\"schemaVersion\":2,\"outputDirectory\":\"reports\"}");
            using StringWriter output = new();

            int exitCode = await A1ResearchCliHost.RunAsync(["validate", "--config", configPath], output, CancellationToken.None);

            Assert.Equal(2, exitCode);
            Assert.Contains("Validation config schemaVersion must be 1", output.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            DeleteTemporaryDirectory(configDirectory);
        }
    }

    [Fact]
    public async Task Runner_ProducesIdenticalCanonicalContentAcrossExecutions()
    {
        string firstDirectory = CreateTemporaryDirectory();
        string secondDirectory = CreateTemporaryDirectory();
        try
        {
            ControlledValidationSpecification specification = new();
            ControlledValidationRunner runner = new();
            ValidationReport first = await runner.RunAsync(specification, firstDirectory, CancellationToken.None);
            ValidationReport second = await runner.RunAsync(specification, secondDirectory, CancellationToken.None);

            Assert.Equal(first.Scenarios.Length, second.Scenarios.Length);
            for (int index = 0; index < first.Scenarios.Length; index++)
            {
                Assert.NotEqual(first.Scenarios[index].ExecutionId, second.Scenarios[index].ExecutionId);
                Assert.Equal(first.Scenarios[index].ExperimentFingerprint, second.Scenarios[index].ExperimentFingerprint);
                Assert.Equal(first.Scenarios[index].ForecastSnapshotFingerprint, second.Scenarios[index].ForecastSnapshotFingerprint);
                Assert.Equal(first.Scenarios[index].EvaluationSnapshotFingerprint, second.Scenarios[index].EvaluationSnapshotFingerprint);
            }

            byte[] firstCanonical = ValidationReportSerializer.SerializeCanonicalResearchContent(first);
            byte[] secondCanonical = ValidationReportSerializer.SerializeCanonicalResearchContent(second);
            if (!firstCanonical.SequenceEqual(secondCanonical))
            {
                int mismatch = Enumerable.Range(0, Math.Min(firstCanonical.Length, secondCanonical.Length))
                    .First(index => firstCanonical[index] != secondCanonical[index]);
                int start = Math.Max(0, mismatch - 80);
                int length = Math.Min(160, Math.Min(firstCanonical.Length, secondCanonical.Length) - start);
                Assert.Fail($"Canonical validation reports differ near byte {mismatch}: first='{Encoding.UTF8.GetString(firstCanonical, start, length)}'; second='{Encoding.UTF8.GetString(secondCanonical, start, length)}'.");
            }

        }
        finally
        {
            DeleteTemporaryDirectory(firstDirectory);
            DeleteTemporaryDirectory(secondDirectory);
        }
    }

    [Fact]
    public async Task WalkForward_ExcludesDelayedAndUnknownTrainingDataAndEvaluationAsOfDoesNotChangeForecasts()
    {
        string outputDirectory = CreateTemporaryDirectory();
        try
        {
            ValidationScenario scenario = ControlledValidationScenarioFactory.Create("missing-availability");
            CapturingForecastModel capture = new();
            WalkForwardRequest request = new(
                scenario.ForecastRequest.Snapshot,
                scenario.ForecastRequest.Specification,
                [new WalkForwardModelDefinition(capture, CanonicalJsonConfiguration.Empty)],
                scenario.ForecastRequest.TradingCalendar,
                scenario.ForecastRequest.CalendarIdentifier,
                scenario.ForecastRequest.CalendarVersion);
            _ = await new WalkForwardCoordinator().ExecuteAsync(request, CancellationToken.None);

            DateOnly delayedOrigin = CreateSession(scenario, 90);
            CapturedTrainingRequest delayed = capture.Requests[delayedOrigin];
            Assert.DoesNotContain(delayed.ObservationSessions, date => date == CreateSession(scenario, 85));
            Assert.Equal(80, delayed.ExpectedSessions.Length);
            Assert.Equal(
                scenario.ForecastRequest.TradingCalendar.AddTradingSessions(delayedOrigin, -79),
                delayed.ExpectedSessions[0]);
            Assert.Equal(delayedOrigin, delayed.ExpectedSessions[^1]);

            DateOnly unknownOrigin = CreateSession(scenario, 105);
            CapturedTrainingRequest unknown = capture.Requests[unknownOrigin];
            Assert.DoesNotContain(unknown.ObservationSessions, date => date == CreateSession(scenario, 100));

            A1ResearchExecutionStore store = new(Path.Combine(outputDirectory, "a1-store"));
            A1ResearchExperimentRunner experimentRunner = new();
            CanonicalJsonConfiguration calendarConfiguration = new(
                "{\"implementationIdentifier\":\"aetherion.marketdata.us-equity-calendar\",\"implementationVersion\":\"1.0\",\"exceptionalClosures\":[],\"sessionPolicyVersion\":\"1.0\",\"calendarIdentifier\":\"NYSE\",\"calendarVersion\":\"1.0\"}");
            A1ResearchRunOutcome beforeAsOf = await experimentRunner.RunAsync(
                scenario.ForecastRequest,
                scenario.OutcomeSnapshot,
                new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero),
                calendarConfiguration,
                ControlledValidationScenarioFactory.SessionPolicyVersion,
                store,
                ".NET test",
                CancellationToken.None);
            A1ResearchRunOutcome afterAsOf = await experimentRunner.RunAsync(
                scenario.ForecastRequest,
                scenario.OutcomeSnapshot,
                new DateTimeOffset(2025, 1, 3, 0, 0, 0, TimeSpan.Zero),
                calendarConfiguration,
                ControlledValidationScenarioFactory.SessionPolicyVersion,
                store,
                ".NET test",
                CancellationToken.None);
            AssertForecastsEqual(ForecastProjection(beforeAsOf.Forecasts), ForecastProjection(afterAsOf.Forecasts));

            MarketDataSnapshot changedOutcomeAvailability = ChangeOutcomeAvailability(scenario);
            A1ResearchRunOutcome changedAvailability = await experimentRunner.RunAsync(
                scenario.ForecastRequest,
                changedOutcomeAvailability,
                new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero),
                calendarConfiguration,
                ControlledValidationScenarioFactory.SessionPolicyVersion,
                store,
                ".NET test",
                CancellationToken.None);
            AssertForecastsEqual(ForecastProjection(beforeAsOf.Forecasts), ForecastProjection(changedAvailability.Forecasts));
            Assert.Contains(beforeAsOf.Evaluation.Records, record => record.Identity.TargetSession == CreateSession(scenario, 90)
                && record.OutcomeStatus == ForecastOutcomeStatus.NotYetAvailable);
            Assert.Contains(afterAsOf.Evaluation.Records, record => record.Identity.TargetSession == CreateSession(scenario, 90)
                && record.OutcomeStatus == ForecastOutcomeStatus.Available);
            Assert.Contains(changedAvailability.Evaluation.Records, record => record.Identity.TargetSession == CreateSession(scenario, 91)
                && record.OutcomeStatus == ForecastOutcomeStatus.Available);
            Assert.NotEqual(beforeAsOf.Specification.Fingerprint, afterAsOf.Specification.Fingerprint);
            Assert.NotEqual(beforeAsOf.Specification.Fingerprint, changedAvailability.Specification.Fingerprint);
        }
        finally
        {
            DeleteTemporaryDirectory(outputDirectory);
        }
    }

    private static MarketDataSnapshot ChangeOutcomeAvailability(ValidationScenario scenario)
    {
        DateOnly delayedOutcome = CreateSession(scenario, 90);
        DateOnly unknownOutcome = CreateSession(scenario, 91);
        MarketBar[] bars = scenario.OutcomeSnapshot.Bars.Select(bar =>
        {
            if (bar.SessionDate != delayedOutcome && bar.SessionDate != unknownOutcome) return bar;
            MarketDataProvenance original = bar.Provenance!;
            MarketDataProvenance provenance = new(
                original.SourceId,
                original.RetrievedAtUtc,
                original.AdjustmentPolicy,
                new DateTimeOffset(bar.SessionDate.Year, bar.SessionDate.Month, bar.SessionDate.Day, 22, 0, 0, TimeSpan.Zero),
                original.DatasetId,
                original.ProviderRevisionId,
                original.ProviderAdjustmentDescription);
            decimal price = bar.AdjustedClose!.Value;
            return new MarketBar(bar.Instrument, bar.SessionDate, price, price, price, price, price, bar.Volume, bar.AdjustmentPolicy, provenance);
        }).ToArray();
        return new MarketDataSnapshot(
            scenario.OutcomeSnapshot.SnapshotId,
            scenario.OutcomeSnapshot.Instrument,
            bars,
            scenario.OutcomeSnapshot.Provenance,
            scenario.OutcomeSnapshot.CreatedAtUtc,
            scenario.OutcomeSnapshot.DatasetVersion);
    }

    private static ImmutableArray<(string Model, DateOnly Origin, int Horizon, ForecastStatus Status, decimal? Prediction)> ForecastProjection(WalkForwardResult result) =>
        result.Origins.SelectMany(origin => origin.ModelResults.SelectMany(model => model.Forecasts.Select(forecast =>
            (model.ModelIdentity.ModelIdentifier, origin.OriginSession, forecast.Horizon.TradingDays, forecast.Status, forecast.PredictedAdjustedClose))))
            .ToImmutableArray();

    private static void AssertForecastsEqual(
        ImmutableArray<(string Model, DateOnly Origin, int Horizon, ForecastStatus Status, decimal? Prediction)> expected,
        ImmutableArray<(string Model, DateOnly Origin, int Horizon, ForecastStatus Status, decimal? Prediction)> actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (int index = 0; index < expected.Length; index++)
        {
            Assert.True(expected[index] == actual[index], $"Forecast row {index} differs: expected {expected[index]}, actual {actual[index]}.");
        }
    }

    private static DateOnly CreateSession(ValidationScenario scenario, int index)
    {
        UsEquityTradingCalendar calendar = new(ControlledValidationScenarioFactory.CalendarIdentifier);
        DateOnly current = new(2024, 1, 2);
        int found = -1;
        while (found < index)
        {
            if (calendar.IsTradingSession(current)) found++;
            if (found < index) current = current.AddDays(1);
        }

        _ = scenario;
        return current;
    }

    private static string CreateTemporaryDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), $"aetherion-a16-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private static void DeleteTemporaryDirectory(string path)
    {
        if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
    }

    private sealed class CapturingForecastModel : IForecastModel
    {
        public ForecastModelIdentity Identity { get; } = new("test.training-capture", "1.0");

        public Dictionary<DateOnly, CapturedTrainingRequest> Requests { get; } = [];

        public Task<ForecastModelResult> ForecastAsync(ForecastModelRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request.OriginSession, new CapturedTrainingRequest(
                request.TrainingObservations.Select(observation => observation.Bar.SessionDate).ToImmutableArray(),
                request.TrainingSessionSequence!.ExpectedTrainingSessions));
            decimal latestPrice = request.TrainingObservations[^1].Bar.AdjustedClose!.Value;
            ForecastModelResult result = new(
                Identity,
                request.Instrument,
                request.OriginSession,
                request.OriginInformationCutoffUtc,
                request.Targets.Select(target => new ForecastHorizonResult(
                    target.Horizon,
                    target.TargetSession,
                    ForecastStatus.Success,
                    latestPrice)));
            result.ValidateFor(request, Identity);
            return Task.FromResult(result);
        }
    }

    private sealed class TestOnlyFutureReadingModel : IForecastModel
    {
        public ForecastModelIdentity Identity { get; } = new("test-only.future-price-reader", "1.0");

        public decimal FuturePriceReadOutsideTraining { get; set; }

        public Task<ForecastModelResult> ForecastAsync(ForecastModelRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ForecastModelResult result = new(
                Identity,
                request.Instrument,
                request.OriginSession,
                request.OriginInformationCutoffUtc,
                request.Targets.Select(target => new ForecastHorizonResult(
                    target.Horizon,
                    target.TargetSession,
                    ForecastStatus.Success,
                    FuturePriceReadOutsideTraining)));
            result.ValidateFor(request, Identity);
            return Task.FromResult(result);
        }
    }

    private sealed class TrainingSensitiveModel : IForecastModel
    {
        public ForecastModelIdentity Identity { get; } = new("test-only.training-price-sum", "1.0");

        public List<(DateOnly Origin, ImmutableArray<DateOnly> Sessions)> ObservedTrainingSessions { get; } = [];

        public Task<ForecastModelResult> ForecastAsync(ForecastModelRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ObservedTrainingSessions.Add((request.OriginSession,
                request.TrainingObservations.Select(observation => observation.Bar.SessionDate).ToImmutableArray()));
            decimal trainingPriceSum = request.TrainingObservations.Sum(observation => observation.Bar.AdjustedClose!.Value);
            ForecastModelResult result = new(
                Identity,
                request.Instrument,
                request.OriginSession,
                request.OriginInformationCutoffUtc,
                request.Targets.Select(target => new ForecastHorizonResult(
                    target.Horizon,
                    target.TargetSession,
                    ForecastStatus.Success,
                    trainingPriceSum)));
            result.ValidateFor(request, Identity);
            return Task.FromResult(result);
        }
    }

    private sealed record CapturedTrainingRequest(ImmutableArray<DateOnly> ObservationSessions, ImmutableArray<DateOnly> ExpectedSessions);
}