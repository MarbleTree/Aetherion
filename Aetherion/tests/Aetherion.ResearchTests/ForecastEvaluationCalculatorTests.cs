using Aetherion.Domain.Research;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Evaluation;

namespace Aetherion.ResearchTests;

public sealed class ForecastEvaluationCalculatorTests
{
    private static readonly ForecastEvaluationCalculator Calculator = new();
    private static readonly DateTimeOffset AsOfUtc = new(2025, 12, 31, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Calculate_ComputesMaeAndRmseForKnownErrors()
    {
        ForecastEvaluationCalculationResult result = Calculate(
        [
            Input("model.test", 1, 101m, 100m),
            Input("model.test", 2, 103m, 100m)
        ]);
        ForecastEvaluationAggregate aggregate = Assert.Single(result.Aggregates);

        Assert.Equal(2m, Metric(aggregate, ForecastMetric.MeanAbsoluteError).ExactPriceValue);
        Assert.Equal(Math.Sqrt(5), Metric(aggregate, ForecastMetric.RootMeanSquaredError).Value!.Value, 12);
        Assert.Equal(2, Metric(aggregate, ForecastMetric.MeanAbsoluteError).Denominator);
        Assert.Equal(2, aggregate.ScoreableRows);
    }

    [Theory]
    [InlineData(DirectionalAccuracyTiePolicy.CountAsIncorrect, 2, 3)]
    [InlineData(DirectionalAccuracyTiePolicy.CountAsCorrectOnlyWhenBothFlat, 3, 3)]
    [InlineData(DirectionalAccuracyTiePolicy.ExcludeFromDenominator, 2, 2)]
    public void Calculate_AppliesConfiguredDirectionalTiePolicy(
        DirectionalAccuracyTiePolicy tiePolicy,
        int expectedNumerator,
        int expectedDenominator)
    {
        ForecastEvaluationCalculationResult result = Calculate(
        [
            Input("model.test", 1, 102m, 105m, 100m),
            Input("model.test", 2, 98m, 95m, 100m),
            Input("model.test", 3, 100m, 100m, 100m)
        ],
        tiePolicy: tiePolicy,
        metrics: [ForecastMetric.DirectionalAccuracy]);

        ForecastMetricResult metric = Metric(Assert.Single(result.Aggregates), ForecastMetric.DirectionalAccuracy);
        Assert.Equal(ForecastMetricCalculationStatus.Calculated, metric.Status);
        Assert.Equal(expectedNumerator, metric.Numerator);
        Assert.Equal(expectedDenominator, metric.Denominator);
        Assert.Equal(expectedNumerator / (double)expectedDenominator, metric.Value);
    }

    [Theory]
    [InlineData(105, 0.5)]
    [InlineData(100, 1)]
    [InlineData(125, 1.5)]
    public void Calculate_ComputesRelativeMaeOnTheMatchedCohort(decimal modelPrediction, double expectedRatio)
    {
        ForecastEvaluationCalculationResult result = Calculate(
        [
            Input("baseline.naive", 1, 100m, 110m),
            Input("model.test", 1, modelPrediction, 110m)
        ],
        metrics: [ForecastMetric.RelativeMaeVsNaive]);

        ForecastEvaluationAggregate modelAggregate = Assert.Single(result.Aggregates.Where(aggregate => aggregate.ModelIdentity.ModelIdentifier == "model.test"));
        Assert.Equal(expectedRatio, modelAggregate.BaselineComparison.RelativeMae.Value);
        Assert.Equal(1, modelAggregate.BaselineComparison.MatchedRows);
        Assert.Equal(10m, modelAggregate.BaselineComparison.NaiveMatchedMae);
    }

    [Theory]
    [InlineData(RelativeMetricDenominatorPolicy.MarkUndefinedWhenNaiveMaeIsZero, ForecastEvaluationStatus.Completed)]
    [InlineData(RelativeMetricDenominatorPolicy.RejectEvaluationWhenNaiveMaeIsZero, ForecastEvaluationStatus.RejectedByZeroNaiveMaePolicy)]
    public void Calculate_HandlesZeroNaiveMaeAccordingToConfiguredPolicy(
        RelativeMetricDenominatorPolicy denominatorPolicy,
        ForecastEvaluationStatus expectedStatus)
    {
        ForecastEvaluationCalculationResult result = Calculate(
        [
            Input("baseline.naive", 1, 110m, 110m),
            Input("model.test", 1, 108m, 110m)
        ],
        metrics: [ForecastMetric.RelativeMaeVsNaive],
        denominatorPolicy: denominatorPolicy);

        ForecastMetricResult relativeMae = Assert.Single(result.Aggregates.Where(aggregate => aggregate.ModelIdentity.ModelIdentifier == "model.test"))
            .BaselineComparison.RelativeMae;
        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(
            expectedStatus == ForecastEvaluationStatus.RejectedByZeroNaiveMaePolicy
                ? ForecastMetricCalculationStatus.NotCalculatedPolicyRejected
                : ForecastMetricCalculationStatus.UndefinedZeroNaiveMae,
            relativeMae.Status);
        Assert.Null(relativeMae.Value);
        Assert.Equal(1, relativeMae.Denominator);
    }

    [Fact]
    public void Calculate_DetectsAnAllZeroNaiveCohortFromItsUnderlyingErrors()
    {
        ForecastEvaluationCalculationResult result = Calculate(
        [
            Input("baseline.naive", 1, 100m, 100m),
            Input("model.test", 1, 101m, 100m),
            Input("baseline.naive", 2, 100m, 100m),
            Input("model.test", 2, 102m, 100m)
        ],
        metrics: [ForecastMetric.RelativeMaeVsNaive],
        denominatorPolicy: RelativeMetricDenominatorPolicy.MarkUndefinedWhenNaiveMaeIsZero);
        ForecastEvaluationAggregate model = Assert.Single(result.Aggregates.Where(
            aggregate => aggregate.ModelIdentity.ModelIdentifier == "model.test"));

        Assert.Equal(ForecastEvaluationStatus.Completed, result.Status);
        Assert.Equal(ForecastMetricCalculationStatus.UndefinedZeroNaiveMae, model.BaselineComparison.RelativeMae.Status);
        Assert.Equal(0m, model.BaselineComparison.NaiveMatchedMae);
        Assert.Equal(2, model.BaselineComparison.MatchedRows);
    }

    [Fact]
    public void Calculate_PreservesEmptyAndSingleObservationCohortsAndSeparateHorizons()
    {
        ForecastEvaluationCalculationResult empty = Calculate(
            [Input("model.empty", 1, 100m, null, outcomeStatus: ForecastOutcomeStatus.Missing)],
            metrics: [ForecastMetric.MeanAbsoluteError]);
        ForecastEvaluationMetricResultAssert.UndefinedEmpty(Metric(Assert.Single(empty.Aggregates), ForecastMetric.MeanAbsoluteError));

        ForecastEvaluationCalculationResult one = Calculate(
        [
            Input("model.one", 1, 100.01m, 100m, horizon: 1),
            Input("model.one", 2, 100.02m, 100m, horizon: 2)
        ],
        metrics: [ForecastMetric.MeanAbsoluteError]);

        Assert.Equal(2, one.Aggregates.Length);
        Assert.Equal(new[] { 1, 2 }, one.Aggregates.Select(aggregate => aggregate.HorizonTradingDays));
        Assert.Equal(0.01m, Metric(one.Aggregates[0], ForecastMetric.MeanAbsoluteError).ExactPriceValue);
        Assert.Equal(0.02m, Metric(one.Aggregates[1], ForecastMetric.MeanAbsoluteError).ExactPriceValue);
    }

    [Fact]
    public void Calculate_HandlesLargePricesAndProducesFiniteRmse()
    {
        ForecastEvaluationCalculationResult result = Calculate(
        [
            Input("model.large", 1, decimal.MaxValue, 1m),
            Input("model.large", 2, 1m, decimal.MaxValue)
        ],
        metrics: [ForecastMetric.MeanAbsoluteError, ForecastMetric.RootMeanSquaredError]);

        ForecastEvaluationAggregate aggregate = Assert.Single(result.Aggregates);
        Assert.Equal(ForecastMetricCalculationStatus.Calculated, Metric(aggregate, ForecastMetric.RootMeanSquaredError).Status);
        Assert.True(double.IsFinite(Metric(aggregate, ForecastMetric.RootMeanSquaredError).Value!.Value));
        Assert.Equal(decimal.MaxValue - 1m, Metric(aggregate, ForecastMetric.MeanAbsoluteError).ExactPriceValue);
    }

    [Fact]
    public void CalculateMae_ReportsPositiveDoubleWhenDecimalMeanUnderflows()
    {
        ForecastEvaluationCalculationResult result = Calculate(
        [
            Input("model.tiny", 1, 1m, 1m),
            Input("model.tiny", 2, 1.0000000000000000000000000001m, 1m)
        ],
        metrics: [ForecastMetric.MeanAbsoluteError]);
        ForecastMetricResult mae = Metric(Assert.Single(result.Aggregates), ForecastMetric.MeanAbsoluteError);

        Assert.Equal(ForecastMetricCalculationStatus.Calculated, mae.Status);
        Assert.True(mae.Value > 0);
        Assert.Equal(5e-29, mae.Value!.Value, 1e-43);
        Assert.Null(mae.ExactPriceValue);
        Assert.Equal(2, mae.Denominator);
        Assert.Equal(2, Assert.Single(result.Aggregates).ScoreableRows);
    }

    [Fact]
    public void CalculateRelativeMae_DoesNotRejectPositiveUnderflowAsExactZero()
    {
        ForecastEvaluationCalculationResult result = Calculate(
        [
            Input("baseline.naive", 1, 1m, 1m),
            Input("model.test", 1, 1m, 1m),
            Input("baseline.naive", 2, 1.0000000000000000000000000001m, 1m),
            Input("model.test", 2, 1.0000000000000000000000000002m, 1m)
        ],
        metrics: [ForecastMetric.RelativeMaeVsNaive],
        denominatorPolicy: RelativeMetricDenominatorPolicy.RejectEvaluationWhenNaiveMaeIsZero);
        ForecastEvaluationAggregate model = Assert.Single(result.Aggregates.Where(
            aggregate => aggregate.ModelIdentity.ModelIdentifier == "model.test"));

        Assert.Equal(ForecastEvaluationStatus.Completed, result.Status);
        Assert.Equal(ForecastMetricCalculationStatus.Calculated, model.BaselineComparison.RelativeMae.Status);
        Assert.Equal(2d, model.BaselineComparison.RelativeMae.Value);
        Assert.Null(model.BaselineComparison.NaiveMatchedMae);
        Assert.Equal(1e-28m, model.BaselineComparison.ModelMatchedMae);
        Assert.Equal(2, model.BaselineComparison.MatchedRows);
        Assert.Equal(2, model.BaselineComparison.ModelScoreableRows);
        Assert.Equal(2, model.BaselineComparison.NaiveScoreableRows);
        Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.Code == "evaluation.zero_naive_mae_policy_rejected");
    }

    [Fact]
    public void CalculateMae_PreservesMixedSmallAndOrdinaryErrorsDeterministically()
    {
        ForecastEvaluationInput[] inputs =
        [
            Input("model.mixed", 1, 1.25m, 1m),
            Input("model.mixed", 2, 1.0000000000000000000000000001m, 1m)
        ];

        ForecastEvaluationCalculationResult first = Calculate(inputs, metrics: [ForecastMetric.MeanAbsoluteError]);
        ForecastEvaluationCalculationResult repeated = Calculate(inputs, metrics: [ForecastMetric.MeanAbsoluteError]);
        ForecastMetricResult firstMae = Metric(Assert.Single(first.Aggregates), ForecastMetric.MeanAbsoluteError);
        ForecastMetricResult repeatedMae = Metric(Assert.Single(repeated.Aggregates), ForecastMetric.MeanAbsoluteError);

        Assert.Equal(0.125, firstMae.Value);
        Assert.Null(firstMae.ExactPriceValue);
        Assert.Equal(firstMae.Status, repeatedMae.Status);
        Assert.Equal(firstMae.Value, repeatedMae.Value);
        Assert.Equal(firstMae.ExactPriceValue, repeatedMae.ExactPriceValue);
        Assert.Equal(first.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Message)),
            repeated.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Message)));
    }

    [Fact]
    public void Calculate_RejectsDuplicateIdentityAndConflictingModelConfiguration()
    {
        ForecastEvaluationInput duplicate = Input("model.test", 1, 101m, 100m);
        Assert.Throws<ArgumentException>(() => Calculate([duplicate, duplicate]));

        ForecastEvaluationInput first = Input("model.test", 1, 101m, 100m, configuration: CanonicalJsonConfiguration.Empty);
        ForecastEvaluationInput second = Input("model.test", 2, 101m, 100m, configuration: new CanonicalJsonConfiguration("{\"seed\":1}"));
        Assert.Throws<ArgumentException>(() => Calculate([first, second]));
    }

    [Fact]
    public void Calculate_RejectsConflictingOutcomesAndPreservesFailedForecastCounts()
    {
        ForecastEvaluationInput firstOutcome = Input("model.first", 1, 101m, 100m);
        ForecastEvaluationInput secondOutcome = Input("model.second", 1, 102m, 101m);
        Assert.Throws<ArgumentException>(() => Calculate([firstOutcome, secondOutcome]));

        ForecastEvaluationCalculationResult result = Calculate(
        [
            Input("baseline.naive", 1, 100m, 110m),
            Input("model.test", 1, null, 110m, forecastStatus: ForecastStatus.ModelFailure)
        ],
        metrics: [ForecastMetric.MeanAbsoluteError, ForecastMetric.RelativeMaeVsNaive]);
        ForecastEvaluationAggregate failedModel = Assert.Single(result.Aggregates.Where(aggregate => aggregate.ModelIdentity.ModelIdentifier == "model.test"));

        Assert.Equal(1, failedModel.TotalPlannedForecastRows);
        Assert.Equal(0, failedModel.SuccessfulForecastRows);
        Assert.Equal(1, failedModel.FailedForecastRows);
        Assert.Equal(0, failedModel.ScoreableRows);
        Assert.Equal(0, failedModel.MatchedNaiveComparisonRows);
        Assert.Null(Assert.Single(result.Records.Where(record => record.Identity.ModelIdentity.ModelIdentifier == "model.test")).AbsoluteError);
        Assert.Equal(ForecastMetricCalculationStatus.UndefinedEmptyCohort, Metric(failedModel, ForecastMetric.MeanAbsoluteError).Status);
    }

    [Fact]
    public void Calculate_ComparesModelsOnTheSharedSubsetAndReportsFullCoverage()
    {
        List<ForecastEvaluationInput> inputs = [];
        for (int origin = 1; origin <= 100; origin++)
        {
            decimal actual = origin <= 40 ? 110m : 100m;
            inputs.Add(Input("baseline.naive", origin, 100m, actual));
            if (origin <= 40)
            {
                inputs.Add(Input("model.subset", origin, 110m, actual));
            }
        }

        ForecastEvaluationCalculationResult result = Calculate(
            inputs,
            metrics: [ForecastMetric.MeanAbsoluteError, ForecastMetric.RelativeMaeVsNaive]);
        ForecastEvaluationAggregate model = Assert.Single(result.Aggregates.Where(aggregate => aggregate.ModelIdentity.ModelIdentifier == "model.subset"));

        Assert.Equal(40, model.ScoreableRows);
        Assert.Equal(40, model.BaselineComparison.ModelScoreableRows);
        Assert.Equal(100, model.BaselineComparison.NaiveScoreableRows);
        Assert.Equal(40, model.BaselineComparison.MatchedRows);
        Assert.Equal(0m, model.BaselineComparison.ModelMatchedMae);
        Assert.Equal(10m, model.BaselineComparison.NaiveMatchedMae);
        Assert.Equal(0d, model.BaselineComparison.RelativeMae.Value);
    }

    [Fact]
    public void Calculate_ReturnsStableRecordAndAggregateOrderingAndExplicitMissingBaseline()
    {
        ForecastEvaluationInput zed = Input("model.zed", 2, 102m, 100m);
        ForecastEvaluationInput alpha = Input("model.alpha", 1, 102m, 100m);
        ForecastEvaluationCalculationResult first = Calculate([zed, alpha], metrics: [ForecastMetric.RelativeMaeVsNaive]);
        ForecastEvaluationCalculationResult second = Calculate([alpha, zed], metrics: [ForecastMetric.RelativeMaeVsNaive]);

        Assert.Equal(first.Records.Select(record => record.Identity), second.Records.Select(record => record.Identity));
        Assert.Equal(first.Aggregates.Select(aggregate => aggregate.ModelIdentity), second.Aggregates.Select(aggregate => aggregate.ModelIdentity));
        Assert.All(first.Aggregates, aggregate => Assert.Equal(
            ForecastMetricCalculationStatus.UnavailableNaiveBaseline,
            aggregate.BaselineComparison.RelativeMae.Status));
    }

    private static ForecastEvaluationCalculationResult Calculate(
        IEnumerable<ForecastEvaluationInput> inputs,
        DirectionalAccuracyTiePolicy tiePolicy = DirectionalAccuracyTiePolicy.ExcludeFromDenominator,
        IEnumerable<ForecastMetric>? metrics = null,
        RelativeMetricDenominatorPolicy denominatorPolicy = RelativeMetricDenominatorPolicy.MarkUndefinedWhenNaiveMaeIsZero)
    {
        return Calculator.Calculate(
            new ForecastEvaluationSpecification(
                new DateOnly(2025, 1, 1),
                new DateOnly(2026, 1, 1),
                metrics ?? [ForecastMetric.MeanAbsoluteError, ForecastMetric.RootMeanSquaredError, ForecastMetric.DirectionalAccuracy],
                MissingOutcomePolicy.RetainAsUnscored,
                tiePolicy,
                denominatorPolicy),
            inputs,
            AsOfUtc);
    }

    private static ForecastEvaluationInput Input(
        string modelIdentifier,
        int sequence,
        decimal? prediction,
        decimal? observed,
        decimal origin = 100m,
        int horizon = 1,
        ForecastStatus forecastStatus = ForecastStatus.Success,
        ForecastOutcomeStatus outcomeStatus = ForecastOutcomeStatus.Available,
        CanonicalJsonConfiguration? configuration = null)
    {
        DateOnly originSession = new DateOnly(2025, 1, 1).AddDays(sequence * 2 - 1);
        DateOnly targetSession = originSession.AddDays(horizon);
        DateTimeOffset cutoff = new(originSession.Year, originSession.Month, originSession.Day, 22, 0, 0, TimeSpan.Zero);
        return new ForecastEvaluationInput(
            new ForecastEvaluationIdentity(
                "US:NYSE:TEST",
                new ForecastModelIdentity(modelIdentifier, "1.0"),
                configuration ?? CanonicalJsonConfiguration.Empty,
                originSession,
                cutoff,
                targetSession,
                horizon),
            forecastStatus,
            prediction,
            origin,
            outcomeStatus,
            outcomeStatus == ForecastOutcomeStatus.Available ? observed : null,
            outcomeStatus is ForecastOutcomeStatus.Available or ForecastOutcomeStatus.NotYetAvailable or ForecastOutcomeStatus.InvalidAdjustedClose
                ? AsOfUtc.AddDays(-1)
                : null,
            ForecastEvaluationDisposition.IncludedInEvaluationWindow);
    }

    private static ForecastMetricResult Metric(ForecastEvaluationAggregate aggregate, ForecastMetric metric) =>
        Assert.Single(aggregate.Metrics.Where(result => result.Metric == metric));
}

internal static class ForecastEvaluationMetricResultAssert
{
    public static void UndefinedEmpty(ForecastMetricResult metric)
    {
        Assert.Equal(ForecastMetricCalculationStatus.UndefinedEmptyCohort, metric.Status);
        Assert.Null(metric.Value);
        Assert.Equal(0, metric.Denominator);
    }
}