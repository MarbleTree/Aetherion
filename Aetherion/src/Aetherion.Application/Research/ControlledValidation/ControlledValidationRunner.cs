using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Calendars;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Evaluation;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Models;
using Aetherion.Research.Specifications;

namespace Aetherion.Application.Research;

public sealed class ControlledValidationRunner
{
    private static readonly ImmutableArray<ForecastMetric> CommonCohortMetrics =
    [
        ForecastMetric.MeanAbsoluteError,
        ForecastMetric.RootMeanSquaredError,
        ForecastMetric.DirectionalAccuracy
    ];

    private readonly A1ResearchExperimentRunner experimentRunner;
    private readonly WalkForwardCoordinator walkForwardCoordinator;
    private readonly ForecastEvaluationCalculator evaluationCalculator;

    public ControlledValidationRunner(
        A1ResearchExperimentRunner? experimentRunner = null,
        WalkForwardCoordinator? walkForwardCoordinator = null,
        ForecastEvaluationCalculator? evaluationCalculator = null)
    {
        this.experimentRunner = experimentRunner ?? new A1ResearchExperimentRunner();
        this.walkForwardCoordinator = walkForwardCoordinator ?? new WalkForwardCoordinator();
        this.evaluationCalculator = evaluationCalculator ?? new ForecastEvaluationCalculator();
    }

    public async Task<ValidationReport> RunAsync(
        ControlledValidationSpecification specification,
        string outputDirectory,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        cancellationToken.ThrowIfCancellationRequested();
        string fullOutputDirectory = Path.GetFullPath(outputDirectory);
        Directory.CreateDirectory(fullOutputDirectory);
        string reportPath = Path.Combine(fullOutputDirectory, "validation-report.json");
        if (File.Exists(reportPath))
        {
            throw new IOException("The validation report already exists; choose an empty output directory.");
        }

        A1ResearchExecutionStore store = new(Path.Combine(fullOutputDirectory, "research-artifacts"));
        ImmutableArray<ValidationScenarioResult>.Builder results = ImmutableArray.CreateBuilder<ValidationScenarioResult>(specification.ScenarioIds.Length);
        foreach (string scenarioId in specification.ScenarioIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ValidationScenario scenario = ControlledValidationScenarioFactory.Create(scenarioId);
            A1ResearchRunOutcome outcome = await experimentRunner.RunAsync(
                scenario.ForecastRequest,
                scenario.OutcomeSnapshot,
                new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero),
                CreateCalendarConfiguration(scenario.ForecastRequest.CalendarIdentifier),
                ControlledValidationScenarioFactory.SessionPolicyVersion,
                store,
                RuntimeInformation.FrameworkDescription,
                cancellationToken).ConfigureAwait(false);
            A1StoredResearchArtifacts storedArtifacts = await store.GetArtifactsAsync(outcome.Execution, cancellationToken).ConfigureAwait(false);
            ImmutableArray<ValidationArtifactChecksum> checksums = ReadArtifactChecksums(storedArtifacts.Manifest);
            CohortCalculation cohorts = CalculateCommonCohorts(outcome.Evaluation, cancellationToken);
            ImmutableArray<ValidationModelHorizonResult> modelResults = CreateModelResults(outcome, cohorts);
            ImmutableArray<ValidationCheckResult> checks = await CreateChecksAsync(
                scenario,
                outcome,
                cohorts,
                checksums,
                storedArtifacts,
                cancellationToken).ConfigureAwait(false);
            (ImmutableArray<string> mathematical, ImmutableArray<string> methodology, ImmutableArray<string> performance) =
                CreateInterpretation(scenario, outcome, modelResults, checks);

            results.Add(new ValidationScenarioResult(
                scenario.Identifier,
                scenario.Version,
                scenario.Purpose,
                scenario.Parameters,
                scenario.GeneratorSeed,
                outcome.Specification.Fingerprint.Value,
                outcome.Execution.ExecutionId,
                outcome.Specification.Models
                    .Select(model => $"{model.Identity.ModelIdentifier}/{model.Identity.ModelVersion}:{model.Configuration.CanonicalJson}")
                    .Order(StringComparer.Ordinal)
                    .ToImmutableArray(),
                outcome.Specification.CalendarIdentifier,
                outcome.Specification.CalendarVersion,
                outcome.Specification.MarketDataFingerprint.Value,
                outcome.Specification.OutcomeSnapshotFingerprint.Value,
                outcome.Specification.WalkForward.OriginStartSession,
                outcome.Specification.WalkForward.OriginEndSession,
                outcome.Specification.WalkForward.Evaluation.TargetWindowStartSession,
                outcome.Specification.WalkForward.Evaluation.TargetWindowEndSession,
                outcome.Specification.WalkForward.ForecastHorizons.Select(horizon => horizon.TradingDays).Order().ToImmutableArray(),
                outcome.Specification.EvaluationAsOfUtc,
                outcome.Specification.WalkForward.CutoffPolicy.ToString(),
                outcome.Specification.WalkForward.TrainingWindow.Mode.ToString(),
                outcome.Specification.WalkForward.TrainingWindow.MinimumObservationCount,
                outcome.Specification.WalkForward.TrainingWindow.MaximumLookbackTradingSessions,
                outcome.Specification.WalkForward.TrainingWindow.MissingSessionBehavior.ToString(),
                outcome.Specification.WalkForward.Evaluation.MissingOutcomePolicy.ToString(),
                outcome.Specification.WalkForward.Evaluation.DirectionalAccuracyTiePolicy.ToString(),
                outcome.Specification.WalkForward.Evaluation.RelativeMetricDenominatorPolicy.ToString(),
                "Eligibility determined from supplied per-observation availability at the fixed evaluation-as-of timestamp; unknown availability is never treated as available.",
                scenario.RegimeChangeSession == default ? null : scenario.RegimeChangeSession,
                checksums,
                modelResults,
                checks,
                mathematical,
                methodology,
                performance));
        }

        ValidationReport report = new(
            ControlledValidationSpecification.CurrentVersion,
            DateTimeOffset.UtcNow,
            results.ToImmutable());
        byte[] reportContent = ValidationReportSerializer.Serialize(report);
        await using FileStream reportStream = new(reportPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous | FileOptions.WriteThrough);
        await reportStream.WriteAsync(reportContent, cancellationToken).ConfigureAwait(false);
        await reportStream.FlushAsync(cancellationToken).ConfigureAwait(false);
        return report;
    }

    private async Task<ImmutableArray<ValidationCheckResult>> CreateChecksAsync(
        ValidationScenario scenario,
        A1ResearchRunOutcome outcome,
        CohortCalculation cohorts,
        ImmutableArray<ValidationArtifactChecksum> checksums,
        A1StoredResearchArtifacts storedArtifacts,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidationCheckResult pointInTime = await CheckFutureMutationIsolationAsync(scenario, outcome, cancellationToken).ConfigureAwait(false);
        WalkForwardResult repeated = await walkForwardCoordinator.ExecuteAsync(scenario.ForecastRequest, cancellationToken).ConfigureAwait(false);
        ValidationCheckResult determinism = new(
            "forecastDeterminism",
            ForecastsEqual(outcome.Forecasts, repeated) ? ValidationCheckStatus.Passed : ValidationCheckStatus.Failed,
            "Repeated the same A1 walk-forward request and compared ordered origins, forecast statuses, target sessions, predictions, and diagnostic codes.");
        ValidationCheckResult calendar = CheckCalendar(scenario, outcome);
        ValidationCheckResult eligibility = CheckOutcomeEligibility(outcome);
        bool artifactsVerified = storedArtifacts.Artifacts.Count == 4
            && checksums.Length == storedArtifacts.Artifacts.Count
            && checksums.All(checksum => checksum.Sha256.Length == 64 && checksum.Sha256.All(Uri.IsHexDigit));
        ValidationCheckResult artifacts = new(
            "artifactIntegrity",
            artifactsVerified ? ValidationCheckStatus.Passed : ValidationCheckStatus.Failed,
            "Read the persisted A1 artifacts through A1ResearchExecutionStore checksum and semantic validation.");
        ValidationCheckResult cohort = new(
            "cohortMatching",
            cohorts.IsConsistent ? ValidationCheckStatus.Passed : ValidationCheckStatus.Failed,
            cohorts.IsConsistent
                ? "The validation-only common cohort is the intersection of all configured models' scoreable origin/target identities; empty intersections remain unavailable."
                : "Common-cohort matching or metric denominators did not match the scoreable three-model intersection.");
        ValidationCheckResult analytical = scenario.RequiresAnalyticalBaselineCheck
            ? CheckAnalyticalBaseline(scenario, outcome)
            : new ValidationCheckResult(
                "expectedAnalyticalBaselineBehavior",
                ValidationCheckStatus.NotApplicable,
                "No closed-form synthetic baseline assertion is defined for this scenario.");
        return
        [
            pointInTime,
            determinism,
            calendar,
            eligibility,
            artifacts,
            cohort,
            analytical
        ];
    }

    private async Task<ValidationCheckResult> CheckFutureMutationIsolationAsync(
        ValidationScenario scenario,
        A1ResearchRunOutcome original,
        CancellationToken cancellationToken)
    {
        WalkForwardOriginResult? origin = original.Forecasts.Origins.LastOrDefault(candidate => candidate.InformationCutoffUtc.HasValue);
        if (origin is null)
        {
            return new ValidationCheckResult("pointInTimeIsolation", ValidationCheckStatus.Inconclusive, "No origin with known availability was available for future-price mutation.");
        }

        MarketDataSnapshot snapshot = scenario.ForecastRequest.Snapshot;
        MarketBar[] mutatedBars = snapshot.Bars.Select(bar => bar.SessionDate > origin.OriginSession
            ? Mutate(bar)
            : bar).ToArray();
        MarketDataSnapshot mutatedSnapshot = new(
            snapshot.SnapshotId,
            snapshot.Instrument,
            mutatedBars,
            snapshot.Provenance,
            snapshot.CreatedAtUtc,
            snapshot.DatasetVersion);
        WalkForwardRequest mutatedRequest = new(
            mutatedSnapshot,
            scenario.ForecastRequest.Specification,
            scenario.ForecastRequest.Models,
            scenario.ForecastRequest.TradingCalendar,
            scenario.ForecastRequest.CalendarIdentifier,
            scenario.ForecastRequest.CalendarVersion,
            scenario.ForecastRequest.RandomSeed);
        WalkForwardResult mutated = await walkForwardCoordinator.ExecuteAsync(mutatedRequest, cancellationToken).ConfigureAwait(false);
        WalkForwardOriginResult? changedOrigin = mutated.Origins.SingleOrDefault(candidate => candidate.OriginSession == origin.OriginSession);
        bool unchanged = changedOrigin is not null && OriginForecastsEqual(origin, changedOrigin);
        return new ValidationCheckResult(
            "pointInTimeIsolation",
            unchanged ? ValidationCheckStatus.Passed : ValidationCheckStatus.Failed,
            $"Changed all market prices strictly after origin {origin.OriginSession:yyyy-MM-dd} and compared every model and horizon at that origin.");
    }

    private static MarketBar Mutate(MarketBar bar)
    {
        decimal price = checked(bar.AdjustedClose!.Value * 2m);
        return new MarketBar(
            bar.Instrument,
            bar.SessionDate,
            price,
            price,
            price,
            price,
            price,
            bar.Volume,
            bar.AdjustmentPolicy,
            bar.Provenance);
    }

    private static bool OriginForecastsEqual(WalkForwardOriginResult left, WalkForwardOriginResult right)
    {
        if (left.Status != right.Status || left.OriginAdjustedClose != right.OriginAdjustedClose || left.ModelResults.Length != right.ModelResults.Length)
        {
            return false;
        }

        for (int modelIndex = 0; modelIndex < left.ModelResults.Length; modelIndex++)
        {
            WalkForwardModelResult leftModel = left.ModelResults[modelIndex];
            WalkForwardModelResult rightModel = right.ModelResults[modelIndex];
            if (!leftModel.ModelIdentity.Equals(rightModel.ModelIdentity)
                || leftModel.ExecutionStatus != rightModel.ExecutionStatus
                || leftModel.Forecasts.Length != rightModel.Forecasts.Length)
            {
                return false;
            }

            for (int forecastIndex = 0; forecastIndex < leftModel.Forecasts.Length; forecastIndex++)
            {
                ForecastHorizonResult leftForecast = leftModel.Forecasts[forecastIndex];
                ForecastHorizonResult rightForecast = rightModel.Forecasts[forecastIndex];
                if (leftForecast.Horizon != rightForecast.Horizon
                    || leftForecast.TargetSession != rightForecast.TargetSession
                    || leftForecast.Status != rightForecast.Status
                    || leftForecast.PredictedAdjustedClose != rightForecast.PredictedAdjustedClose
                    || !leftForecast.Diagnostics.Select(diagnostic => diagnostic.Code).SequenceEqual(rightForecast.Diagnostics.Select(diagnostic => diagnostic.Code), StringComparer.Ordinal))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool ForecastsEqual(WalkForwardResult left, WalkForwardResult right)
    {
        if (left.Origins.Length != right.Origins.Length)
        {
            return false;
        }

        for (int index = 0; index < left.Origins.Length; index++)
        {
            WalkForwardOriginResult leftOrigin = left.Origins[index];
            WalkForwardOriginResult rightOrigin = right.Origins[index];
            if (leftOrigin.OriginSession != rightOrigin.OriginSession
                || leftOrigin.InformationCutoffUtc != rightOrigin.InformationCutoffUtc
                || !OriginForecastsEqual(leftOrigin, rightOrigin))
            {
                return false;
            }
        }

        return true;
    }

    private static ValidationCheckResult CheckCalendar(ValidationScenario scenario, A1ResearchRunOutcome outcome)
    {
        bool correct = outcome.Forecasts.Origins.All(origin => origin.Targets.All(target =>
            scenario.ForecastRequest.TradingCalendar.AddTradingSessions(origin.OriginSession, target.Horizon.TradingDays) == target.TargetSession));
        return new ValidationCheckResult(
            "calendarCorrectness",
            correct ? ValidationCheckStatus.Passed : ValidationCheckStatus.Failed,
            "Checked every planned target against the configured trading calendar and declared trading-session horizon.");
    }

    private static ValidationCheckResult CheckOutcomeEligibility(A1ResearchRunOutcome outcome)
    {
        bool correct = outcome.Evaluation.Records.All(record =>
            (record.OutcomeStatus != ForecastOutcomeStatus.Available
                || (record.OutcomeAvailableAtUtc.HasValue && record.OutcomeAvailableAtUtc.Value <= outcome.Evaluation.EvaluationAsOfUtc && record.ObservedAdjustedClose.HasValue))
            && (record.IsScoreable == (record.ForecastStatus == ForecastStatus.Success
                && record.OutcomeStatus == ForecastOutcomeStatus.Available
                && record.Disposition == ForecastEvaluationDisposition.IncludedInEvaluationWindow)));
        return new ValidationCheckResult(
            "outcomeEligibility",
            correct ? ValidationCheckStatus.Passed : ValidationCheckStatus.Failed,
            "Verified that only successful forecasts with outcomes available by evaluation-as-of and inside the declared target window are scoreable.");
    }

    private ValidationCheckResult CheckAnalyticalBaseline(ValidationScenario scenario, A1ResearchRunOutcome outcome)
    {
        bool matches = true;
        List<string> failures = [];
        string detail;
        if (scenario.Identifier == "constant-price")
        {
            foreach (ForecastEvaluationRecord record in outcome.Evaluation.Records.Where(record =>
                record.Identity.ModelIdentity.ModelIdentifier is "baseline.naive" or "baseline.drift"))
            {
                matches &= record.IsScoreable && record.AbsoluteError == 0m;
                if (!record.IsScoreable || record.AbsoluteError != 0m)
                {
                    failures.Add($"{record.Identity.ModelIdentity.ModelIdentifier} h={record.Identity.HorizonTradingDays} at {record.Identity.OriginSession:yyyy-MM-dd} was not an exact zero-error score.");
                }
            }

            matches &= outcome.Evaluation.Aggregates.Where(aggregate => aggregate.ModelIdentity.ModelIdentifier != "baseline.naive")
                .All(aggregate => aggregate.BaselineComparison.RelativeMae.Status == ForecastMetricCalculationStatus.UndefinedZeroNaiveMae);
            detail = "Naive and drift forecasts match the constant future prices with zero error; zero-naive-MAE relative scores remain undefined under the existing denominator policy.";
        }
        else
        {
            Dictionary<DateOnly, decimal> prices = scenario.ForecastRequest.Snapshot.Bars.ToDictionary(bar => bar.SessionDate, bar => bar.AdjustedClose!.Value);
            foreach (ForecastEvaluationRecord record in outcome.Evaluation.Records.Where(record => record.IsScoreable))
            {
                decimal originPrice = prices[record.Identity.OriginSession];
                decimal targetPrice = prices[record.Identity.TargetSession];
                if (record.Identity.ModelIdentity.ModelIdentifier == "baseline.naive")
                {
                    bool correctNaive = record.PredictedAdjustedClose == originPrice
                        && record.AbsoluteError == Math.Abs(targetPrice - originPrice);
                    matches &= correctNaive;
                    if (!correctNaive)
                    {
                        failures.Add($"naive h={record.Identity.HorizonTradingDays} at {record.Identity.OriginSession:yyyy-MM-dd} did not match the analytical origin/target price change.");
                    }
                }
                else if (record.Identity.ModelIdentity.ModelIdentifier == "baseline.drift")
                {
                    decimal[] eligiblePrices = scenario.ForecastRequest.Snapshot.Bars
                        .Where(bar => bar.SessionDate <= record.Identity.OriginSession)
                        .Select(bar => bar.AdjustedClose!.Value)
                        .ToArray();
                    decimal sumOfSimpleReturns = 0m;
                    for (int index = 1; index < eligiblePrices.Length; index++)
                    {
                        sumOfSimpleReturns += (eligiblePrices[index] / eligiblePrices[index - 1]) - 1m;
                    }

                    decimal growthFactor = 1m + (sumOfSimpleReturns / (eligiblePrices.Length - 1));
                    decimal expected = eligiblePrices[^1];
                    for (int step = 0; step < record.Identity.HorizonTradingDays; step++) expected = checked(expected * growthFactor);
                    bool correctDrift = record.PredictedAdjustedClose.HasValue
                        && Math.Abs(record.PredictedAdjustedClose.Value - expected) <= 0.000000000000000000000001m;
                    matches &= correctDrift;
                    if (!correctDrift)
                    {
                        failures.Add($"drift h={record.Identity.HorizonTradingDays} at {record.Identity.OriginSession:yyyy-MM-dd} expected {expected.ToString(CultureInfo.InvariantCulture)} but observed {record.PredictedAdjustedClose?.ToString(CultureInfo.InvariantCulture) ?? "null"}.");
                    }
                }
            }

            detail = "Naive errors were checked against generated target minus origin prices; drift predictions were checked against the arithmetic mean of per-session simple returns and compounded growth, allowing only a 1e-24 decimal rounding tolerance.";
        }

        if (failures.Count > 0) detail += $" First mismatch: {failures[0]}";
        return new ValidationCheckResult(
            "expectedAnalyticalBaselineBehavior",
            matches ? ValidationCheckStatus.Passed : ValidationCheckStatus.Failed,
            detail);
    }

    private CohortCalculation CalculateCommonCohorts(ForecastEvaluationResult evaluation, CancellationToken cancellationToken)
    {
        ImmutableArray<int> horizons = evaluation.Records.Select(record => record.Identity.HorizonTradingDays).Distinct().Order().ToImmutableArray();
        ImmutableArray<ForecastModelIdentity> models = evaluation.Records.Select(record => record.Identity.ModelIdentity)
            .Distinct().OrderBy(model => model.ModelIdentifier, StringComparer.Ordinal).ThenBy(model => model.ModelVersion, StringComparer.Ordinal).ToImmutableArray();
        ImmutableDictionary<int, CommonHorizonResult>.Builder byHorizon = ImmutableDictionary.CreateBuilder<int, CommonHorizonResult>();
        bool consistent = models.Length == 3;
        foreach (int horizon in horizons)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ForecastEvaluationRecord[] horizonRows = evaluation.Records.Where(record => record.Identity.HorizonTradingDays == horizon
                && record.Disposition == ForecastEvaluationDisposition.IncludedInEvaluationWindow).ToArray();
            Dictionary<ForecastModelIdentity, HashSet<CohortKey>> scoreableKeys = models.ToDictionary(
                model => model,
                model => horizonRows.Where(record => record.IsScoreable && record.Identity.ModelIdentity.Equals(model))
                    .Select(record => CohortKey.From(record.Identity)).ToHashSet());
            HashSet<CohortKey> common = scoreableKeys.Count == 0 ? [] : new(scoreableKeys[models[0]]);
            foreach (ForecastModelIdentity model in models.Skip(1)) common.IntersectWith(scoreableKeys[model]);
            ForecastEvaluationSpecification specification = evaluation.EvaluationSpecification;
            ForecastEvaluationCalculationResult? calculated = null;
            if (common.Count > 0)
            {
                ForecastEvaluationSpecification commonSpecification = new(
                    specification.TargetWindowStartSession,
                    specification.TargetWindowEndSession,
                    CommonCohortMetrics,
                    MissingOutcomePolicy.RetainAsUnscored,
                    specification.DirectionalAccuracyTiePolicy,
                    specification.RelativeMetricDenominatorPolicy);
                ForecastEvaluationInput[] inputs = horizonRows.Where(record => record.IsScoreable && common.Contains(CohortKey.From(record.Identity)))
                    .Select(record => record.Input)
                    .ToArray();
                calculated = evaluationCalculator.Calculate(commonSpecification, inputs, evaluation.EvaluationAsOfUtc, cancellationToken);
                consistent &= inputs.Length == checked(common.Count * models.Length)
                    && calculated.Aggregates.Length == models.Length
                    && calculated.Aggregates.All(aggregate => aggregate.ScoreableRows == common.Count);
            }

            ImmutableDictionary<ForecastModelIdentity, CommonModelMetrics>.Builder modelMetrics = ImmutableDictionary.CreateBuilder<ForecastModelIdentity, CommonModelMetrics>();
            foreach (ForecastModelIdentity model in models)
            {
                ForecastEvaluationAggregate? aggregate = calculated?.Aggregates.SingleOrDefault(item => item.ModelIdentity.Equals(model));
                modelMetrics[model] = aggregate is null
                    ? CommonModelMetrics.Empty
                    : new CommonModelMetrics(
                        ToValidationMetric(aggregate.Metrics.Single(metric => metric.Metric == ForecastMetric.MeanAbsoluteError)),
                        ToValidationMetric(aggregate.Metrics.Single(metric => metric.Metric == ForecastMetric.RootMeanSquaredError)),
                        ToValidationMetric(aggregate.Metrics.Single(metric => metric.Metric == ForecastMetric.DirectionalAccuracy)));
            }

            byHorizon[horizon] = new CommonHorizonResult(common.Count, modelMetrics.ToImmutable(), consistent);
        }

        return new CohortCalculation(byHorizon.ToImmutable(), consistent);
    }

    private static ImmutableArray<ValidationModelHorizonResult> CreateModelResults(A1ResearchRunOutcome outcome, CohortCalculation cohorts)
    {
        ImmutableArray<ValidationModelHorizonResult>.Builder results = ImmutableArray.CreateBuilder<ValidationModelHorizonResult>();
        foreach (ForecastModelIdentity model in outcome.Forecasts.ModelIdentities.OrderBy(item => item.ModelIdentifier, StringComparer.Ordinal).ThenBy(item => item.ModelVersion, StringComparer.Ordinal))
        {
            foreach (int horizon in outcome.Forecasts.Specification.ForecastHorizons.Select(item => item.TradingDays).Order())
            {
                ForecastEvaluationRecord[] records = outcome.Evaluation.Records.Where(record =>
                    record.Identity.ModelIdentity.Equals(model) && record.Identity.HorizonTradingDays == horizon).ToArray();
                ForecastEvaluationAggregate aggregate = outcome.Evaluation.Aggregates.Single(item =>
                    item.ModelIdentity.Equals(model) && item.HorizonTradingDays == horizon);
                CommonHorizonResult cohort = cohorts.ByHorizon[horizon];
                CommonModelMetrics commonMetrics = cohort.Models[model];
                ImmutableArray<string> diagnostics = records.SelectMany(record => record.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}"))
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal)
                    .ToImmutableArray();
                results.Add(new ValidationModelHorizonResult(
                    model.ModelIdentifier,
                    model.ModelVersion,
                    horizon,
                    records.Length,
                    records.Count(record => record.ForecastStatus == ForecastStatus.Success),
                    records.Count(record => record.ForecastStatus != ForecastStatus.Success),
                    aggregate.OutcomesAvailable,
                    aggregate.OutcomesMissing,
                    aggregate.OutcomesNotYetAvailable,
                    aggregate.OutcomesAvailabilityUnknown,
                    aggregate.OutcomesInvalid,
                    records.Count(record => record.IsScoreable),
                    cohort.Count,
                    cohort.Count == 0 ? "No origin/target identity was scoreable for every configured model at this horizon." : null,
                    commonMetrics.Mae,
                    commonMetrics.Rmse,
                    commonMetrics.DirectionalAccuracy,
                    aggregate.BaselineComparison.RelativeMae.Status.ToString(),
                    aggregate.BaselineComparison.RelativeMae.Value,
                    aggregate.BaselineComparison.MatchedRows,
                    diagnostics));
            }
        }

        return results.ToImmutable();
    }

    private static ValidationMetricResult ToValidationMetric(ForecastMetricResult metric) => new(
        metric.Status.ToString(),
        metric.Value,
        metric.ExactPriceValue,
        metric.Denominator);

    private static (ImmutableArray<string> Mathematical, ImmutableArray<string> Methodology, ImmutableArray<string> Performance) CreateInterpretation(
        ValidationScenario scenario,
        A1ResearchRunOutcome outcome,
        ImmutableArray<ValidationModelHorizonResult> modelResults,
        ImmutableArray<ValidationCheckResult> checks)
    {
        ImmutableArray<string>.Builder mathematical = ImmutableArray.CreateBuilder<string>();
        if (scenario.Identifier == "constant-price")
        {
            mathematical.Add("The naive baseline and historical drift were checked for exact zero error on a constant price path.");
            mathematical.Add("The naive denominator policy is unchanged; relative MAE remains undefined when naive MAE is zero.");
        }
        else if (scenario.Identifier == "linear-trend")
        {
            mathematical.Add("Naive price error is evaluated against the exact generated target-minus-origin change at each horizon.");
            mathematical.Add("Historical drift is checked using the mean of one-session simple returns and the documented compounded growth factor.");
        }

        ImmutableArray<string> methodology = checks.Select(check => $"{check.CheckId}: {check.Status} — {check.Detail}").ToImmutableArray();
        ImmutableArray<string> performance = modelResults.Select(result =>
        {
            string mae = result.CommonCohortMae.Value?.ToString("R", CultureInfo.InvariantCulture) ?? result.CommonCohortMae.Status;
            return $"{result.ModelIdentifier}/h{result.HorizonTradingSessions}: scoreable={result.ScoreableForecasts}/{result.ForecastRowCount}; common={result.CommonCohortCount}; common-cohort MAE={mae}; A1.4 relative-MAE={result.RelativeMaeStatus}";
        }).ToImmutableArray();
        _ = outcome;
        return (mathematical.ToImmutable(), methodology, performance);
    }

    private static ImmutableArray<ValidationArtifactChecksum> ReadArtifactChecksums(byte[] manifestContent)
    {
        using JsonDocument manifest = JsonDocument.Parse(manifestContent);
        return manifest.RootElement.GetProperty("artifactInventory").EnumerateArray()
            .Select(artifact => new ValidationArtifactChecksum(
                artifact.GetProperty("name").GetString() ?? throw new InvalidDataException("A1 artifact inventory has an empty name."),
                artifact.GetProperty("sha256").GetString() ?? throw new InvalidDataException("A1 artifact inventory has an empty SHA-256 checksum.")))
            .OrderBy(item => item.Name, StringComparer.Ordinal)
            .ToImmutableArray();
    }

    private static CanonicalJsonConfiguration CreateCalendarConfiguration(string calendarIdentifier)
    {
        string json = "{"
            + "\"implementationIdentifier\":\"aetherion.marketdata.us-equity-calendar\","
            + "\"implementationVersion\":\"1.0\","
            + "\"exceptionalClosures\":[],"
            + $"\"sessionPolicyVersion\":\"{ControlledValidationScenarioFactory.SessionPolicyVersion}\","
            + $"\"calendarIdentifier\":\"{calendarIdentifier}\","
            + $"\"calendarVersion\":\"{ControlledValidationScenarioFactory.CalendarVersion}\"}}";
        return new CanonicalJsonConfiguration(json);
    }

    private readonly record struct CohortKey(string InstrumentId, DateOnly OriginSession, DateTimeOffset? OriginCutoffUtc, DateOnly TargetSession, int Horizon)
    {
        public static CohortKey From(ForecastEvaluationIdentity identity) => new(
            identity.InstrumentId,
            identity.OriginSession,
            identity.OriginInformationCutoffUtc,
            identity.TargetSession,
            identity.HorizonTradingDays);
    }

    private sealed record CommonModelMetrics(
        ValidationMetricResult Mae,
        ValidationMetricResult Rmse,
        ValidationMetricResult DirectionalAccuracy)
    {
        public static CommonModelMetrics Empty { get; } = new(
            new ValidationMetricResult(ForecastMetricCalculationStatus.UndefinedEmptyCohort.ToString(), null, null, 0),
            new ValidationMetricResult(ForecastMetricCalculationStatus.UndefinedEmptyCohort.ToString(), null, null, 0),
            new ValidationMetricResult(ForecastMetricCalculationStatus.UndefinedEmptyCohort.ToString(), null, null, 0));
    }

    private sealed record CommonHorizonResult(
        int Count,
        ImmutableDictionary<ForecastModelIdentity, CommonModelMetrics> Models,
        bool IsConsistent);

    private sealed record CohortCalculation(
        ImmutableDictionary<int, CommonHorizonResult> ByHorizon,
        bool IsConsistent);
}