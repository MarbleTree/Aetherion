using Aetherion.Application.Research;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.MarketData.Calendars;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Models;

namespace Aetherion.IntegrationTests;

public sealed class ForecastEvaluationCoordinatorTests
{
    private static readonly Instrument Instrument = new("US:NYSE:EVAL", "EVAL", "NYSE", "USD");
    private static readonly DateOnly OriginSession = new(2025, 1, 8);
    private static readonly DateOnly TargetSession = new(2025, 1, 9);
    private static readonly DateTimeOffset OutcomeAvailableAtUtc = new(2025, 1, 9, 22, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset RetrievedAtUtc = new(2025, 1, 10, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task EvaluateAsync_EnforcesAsOfBoundaryAndPreservesMissingAndUnknownOutcomes()
    {
        MarketDataSnapshot snapshot = CreateSnapshot("evaluation-boundary", 102m, 103m, OutcomeAvailableAtUtc);
        WalkForwardResult walkForward = await CreateWalkForward(snapshot);
        ForecastEvaluationCoordinator coordinator = new();

        ForecastEvaluationResult before = await coordinator.EvaluateAsync(
            new ForecastEvaluationRequest(walkForward, snapshot, OutcomeAvailableAtUtc.AddTicks(-1)));
        ForecastEvaluationResult at = await coordinator.EvaluateAsync(
            new ForecastEvaluationRequest(walkForward, snapshot, OutcomeAvailableAtUtc));
        ForecastEvaluationResult after = await coordinator.EvaluateAsync(
            new ForecastEvaluationRequest(walkForward, snapshot, OutcomeAvailableAtUtc.AddDays(1)));

        Assert.Equal(ForecastOutcomeStatus.NotYetAvailable, Assert.Single(before.Records).OutcomeStatus);
        Assert.Equal(0, Assert.Single(before.Aggregates).ScoreableRows);
        Assert.Equal(ForecastOutcomeStatus.Available, Assert.Single(at.Records).OutcomeStatus);
        Assert.Equal(1, Assert.Single(at.Aggregates).ScoreableRows);
        Assert.Equal(ForecastOutcomeStatus.Available, Assert.Single(after.Records).OutcomeStatus);

        MarketDataSnapshot unknownAvailability = CreateSnapshot("evaluation-boundary", 102m, 103m, null);
        ForecastEvaluationResult unknown = await coordinator.EvaluateAsync(
            new ForecastEvaluationRequest(walkForward, unknownAvailability, OutcomeAvailableAtUtc.AddDays(1)));
        Assert.Equal(ForecastOutcomeStatus.AvailabilityUnknown, Assert.Single(unknown.Records).OutcomeStatus);
        Assert.Equal(0, Assert.Single(unknown.Aggregates).ScoreableRows);

        MarketDataSnapshot missingTarget = CreateSnapshot("evaluation-boundary", 102m, null, null);
        ForecastEvaluationResult missing = await coordinator.EvaluateAsync(
            new ForecastEvaluationRequest(walkForward, missingTarget, OutcomeAvailableAtUtc.AddDays(1)));
        Assert.Equal(ForecastOutcomeStatus.Missing, Assert.Single(missing.Records).OutcomeStatus);
        Assert.Contains(Assert.Single(missing.Records).Diagnostics, diagnostic => diagnostic.Code == "evaluation.outcome.missing");
    }

    [Fact]
    public async Task EvaluateAsync_UsesPreservedOriginPriceAndFlagsChangedOutcomeSnapshot()
    {
        MarketDataSnapshot originalSnapshot = CreateSnapshot("origin-revision", 102m, 103m, OutcomeAvailableAtUtc);
        WalkForwardResult walkForward = await CreateWalkForward(originalSnapshot);
        MarketDataSnapshot revisedSnapshot = CreateSnapshot("origin-revision", 500m, 107m, OutcomeAvailableAtUtc);

        ForecastEvaluationResult result = await new ForecastEvaluationCoordinator().EvaluateAsync(
            new ForecastEvaluationRequest(walkForward, revisedSnapshot, OutcomeAvailableAtUtc));
        ForecastEvaluationRecord record = Assert.Single(result.Records);

        Assert.False(result.IsOutcomeSnapshotContentIdentical);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "evaluation.snapshot.content_differs");
        Assert.Equal(102m, record.OriginAdjustedClose);
        Assert.Equal(102m, record.PredictedAdjustedClose);
        Assert.Equal(ForecastPriceDirection.Flat, record.PredictedDirection);
        Assert.Equal(ForecastPriceDirection.Up, record.ObservedDirection);
        Assert.False(record.DirectionallyCorrect);
        Assert.Equal(5m, record.AbsoluteError);
        Assert.Equal(102m, Assert.Single(walkForward.Origins).OriginAdjustedClose);
    }

    [Fact]
    public async Task EvaluateAsync_FutureOutcomeMutationChangesOnlyEligibleScoresAndNotForecasts()
    {
        MarketDataSnapshot originalSnapshot = CreateSnapshot("future-outcome", 102m, 103m, OutcomeAvailableAtUtc);
        WalkForwardResult walkForward = await CreateWalkForward(originalSnapshot);
        MarketDataSnapshot changedSnapshot = CreateSnapshot("future-outcome", 102m, 117m, OutcomeAvailableAtUtc);
        decimal originalPrediction = Assert.Single(Assert.Single(walkForward.Origins).ModelResults).Forecasts[0].PredictedAdjustedClose!.Value;
        ForecastEvaluationCoordinator coordinator = new();

        ForecastEvaluationResult beforeAvailability = await coordinator.EvaluateAsync(
            new ForecastEvaluationRequest(walkForward, changedSnapshot, OutcomeAvailableAtUtc.AddTicks(-1)));
        ForecastEvaluationResult atAvailability = await coordinator.EvaluateAsync(
            new ForecastEvaluationRequest(walkForward, changedSnapshot, OutcomeAvailableAtUtc));

        Assert.Equal(ForecastOutcomeStatus.NotYetAvailable, Assert.Single(beforeAvailability.Records).OutcomeStatus);
        Assert.Equal(0, Assert.Single(beforeAvailability.Aggregates).ScoreableRows);
        Assert.Equal(ForecastOutcomeStatus.Available, Assert.Single(atAvailability.Records).OutcomeStatus);
        Assert.Equal(1, Assert.Single(atAvailability.Aggregates).ScoreableRows);
        Assert.Equal(15m, Assert.Single(atAvailability.Records).AbsoluteError);
        Assert.Equal(originalPrediction,
            Assert.Single(Assert.Single(walkForward.Origins).ModelResults).Forecasts[0].PredictedAdjustedClose);
    }

    [Fact]
    public async Task EvaluateAsync_IsReproducibleForIdenticalInputs()
    {
        MarketDataSnapshot snapshot = CreateSnapshot("evaluation-repeat", 102m, 103m, OutcomeAvailableAtUtc);
        WalkForwardResult walkForward = await CreateWalkForward(snapshot);
        ForecastEvaluationRequest request = new(walkForward, snapshot, OutcomeAvailableAtUtc);
        ForecastEvaluationCoordinator coordinator = new();

        ForecastEvaluationResult first = await coordinator.EvaluateAsync(request);
        ForecastEvaluationResult second = await coordinator.EvaluateAsync(request);

        Assert.Equal(
            first.Records.Select(record => (
                record.Identity.ModelIdentity.ModelIdentifier,
                record.Identity.OriginSession,
                record.Identity.TargetSession,
                record.ForecastStatus,
                record.OutcomeStatus,
                record.ObservedAdjustedClose,
                record.AbsoluteError,
                record.DirectionallyCorrect)),
            second.Records.Select(record => (
                record.Identity.ModelIdentity.ModelIdentifier,
                record.Identity.OriginSession,
                record.Identity.TargetSession,
                record.ForecastStatus,
                record.OutcomeStatus,
                record.ObservedAdjustedClose,
                record.AbsoluteError,
                record.DirectionallyCorrect)));
        Assert.Equal(
            first.Aggregates.SelectMany(aggregate => aggregate.Metrics.Select(metric => (
                aggregate.ModelIdentity.ModelIdentifier,
                aggregate.HorizonTradingDays,
                metric.Metric,
                metric.Status,
                metric.Value,
                metric.Denominator))),
            second.Aggregates.SelectMany(aggregate => aggregate.Metrics.Select(metric => (
                aggregate.ModelIdentity.ModelIdentifier,
                aggregate.HorizonTradingDays,
                metric.Metric,
                metric.Status,
                metric.Value,
                metric.Denominator))));
        Assert.Equal(
            first.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Message)),
            second.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Message)));
        Assert.Equal(first.Status, second.Status);
    }

    [Fact]
    public async Task EvaluateAsync_RetainsOutOfWindowRowsAndRejectsStrictMissingOutcomePolicy()
    {
        MarketDataSnapshot snapshot = CreateSnapshot("evaluation-window", 102m, null, null);
        WalkForwardResult walkForward = await CreateWalkForward(
            snapshot,
            new DateOnly(2025, 1, 10),
            new DateOnly(2025, 1, 10));
        ForecastEvaluationResult outsideWindow = await new ForecastEvaluationCoordinator().EvaluateAsync(
            new ForecastEvaluationRequest(walkForward, snapshot, OutcomeAvailableAtUtc.AddDays(1)));

        ForecastEvaluationRecord excluded = Assert.Single(outsideWindow.Records);
        Assert.Equal(ForecastEvaluationDisposition.ExcludedFromEvaluationWindow, excluded.Disposition);
        Assert.Contains(excluded.Diagnostics, diagnostic => diagnostic.Code == "evaluation.target.outside_window");
        Assert.Equal(1, Assert.Single(outsideWindow.Aggregates).RowsExcludedFromEvaluationWindow);
        Assert.Equal(0, Assert.Single(outsideWindow.Aggregates).ScoreableRows);

        WalkForwardResult strictWalkForward = await CreateWalkForward(
            snapshot,
            TargetSession,
            TargetSession,
            MissingOutcomePolicy.RequireCompleteWindow);
        ForecastEvaluationResult rejected = await new ForecastEvaluationCoordinator().EvaluateAsync(
            new ForecastEvaluationRequest(strictWalkForward, snapshot, OutcomeAvailableAtUtc.AddDays(1)));
        Assert.Equal(ForecastEvaluationStatus.RejectedByMissingOutcomePolicy, rejected.Status);
        Assert.All(Assert.Single(rejected.Aggregates).Metrics, metric =>
            Assert.Equal(
                metric.Metric == ForecastMetric.RelativeMaeVsNaive
                    ? ForecastMetricCalculationStatus.NotSelected
                    : ForecastMetricCalculationStatus.NotCalculatedPolicyRejected,
                metric.Status));
    }

    [Fact]
    public async Task EvaluateAsync_ValidatesSnapshotCompatibilityAndPropagatesCancellation()
    {
        MarketDataSnapshot snapshot = CreateSnapshot("evaluation-validation", 102m, 103m, OutcomeAvailableAtUtc);
        WalkForwardResult walkForward = await CreateWalkForward(snapshot);
        ForecastEvaluationCoordinator coordinator = new();

        Assert.Throws<ArgumentException>(() => new ForecastEvaluationRequest(
            walkForward,
            CreateSnapshot("unrelated", 102m, 103m, OutcomeAvailableAtUtc),
            OutcomeAvailableAtUtc));
        Assert.Throws<ArgumentException>(() => new ForecastEvaluationRequest(
            walkForward,
            CreateSnapshot("evaluation-validation", 102m, 103m, OutcomeAvailableAtUtc, datasetVersion: "v2"),
            OutcomeAvailableAtUtc));
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await coordinator.EvaluateAsync(
            new ForecastEvaluationRequest(walkForward, snapshot, OutcomeAvailableAtUtc),
            new CancellationToken(canceled: true)));
    }

    private static async Task<WalkForwardResult> CreateWalkForward(
        MarketDataSnapshot snapshot,
        DateOnly? targetWindowStart = null,
        DateOnly? targetWindowEnd = null,
        MissingOutcomePolicy missingOutcomePolicy = MissingOutcomePolicy.RetainAsUnscored)
    {
        ForecastEvaluationSpecification evaluation = new(
            targetWindowStart ?? TargetSession,
            targetWindowEnd ?? TargetSession,
            [ForecastMetric.MeanAbsoluteError, ForecastMetric.RootMeanSquaredError, ForecastMetric.DirectionalAccuracy],
            missingOutcomePolicy,
            DirectionalAccuracyTiePolicy.CountAsCorrectOnlyWhenBothFlat,
            RelativeMetricDenominatorPolicy.MarkUndefinedWhenNaiveMaeIsZero);
        WalkForwardSpecification specification = new(
            OriginSession,
            OriginSession,
            1,
            [new ForecastHorizon(1)],
            ForecastOriginCutoffPolicy.OriginAdjustedCloseAvailableAtUtc,
            new TrainingWindowSpecification(TrainingWindowMode.Expanding, 1, null, MissingSessionBehavior.AllowGapsWithoutImputation),
            evaluation);
        WalkForwardRequest request = new(
            snapshot,
            specification,
            [new WalkForwardModelDefinition(new NaiveForecastModel(), CanonicalJsonConfiguration.Empty)],
            new UsEquityTradingCalendar("NYSE"),
            "test.nyse",
            "test-calendar-v1");
        return await new WalkForwardCoordinator().ExecuteAsync(request, CancellationToken.None);
    }

    private static MarketDataSnapshot CreateSnapshot(
        string snapshotId,
        decimal originAdjustedClose,
        decimal? targetAdjustedClose,
        DateTimeOffset? targetAvailableAtUtc,
        string datasetVersion = "evaluation-data-v1")
    {
        MarketDataProvenance snapshotProvenance = new(
            "synthetic-evaluation",
            RetrievedAtUtc,
            PriceAdjustmentPolicy.Raw,
            dataAvailableAtUtc: null,
            datasetId: "evaluation-dataset");
        MarketBar[] bars =
        [
            CreateBar(new DateOnly(2025, 1, 6), 100m, AvailabilityAt(new DateOnly(2025, 1, 6))),
            CreateBar(new DateOnly(2025, 1, 7), 101m, AvailabilityAt(new DateOnly(2025, 1, 7))),
            CreateBar(OriginSession, originAdjustedClose, AvailabilityAt(OriginSession)),
        ];
        if (targetAdjustedClose.HasValue)
        {
            bars =
            [
                .. bars,
                CreateBar(TargetSession, targetAdjustedClose.Value, targetAvailableAtUtc)
            ];
        }

        return new MarketDataSnapshot(
            snapshotId,
            Instrument,
            bars,
            snapshotProvenance,
            RetrievedAtUtc,
            datasetVersion);
    }

    private static MarketBar CreateBar(DateOnly session, decimal adjustedClose, DateTimeOffset? availableAtUtc)
    {
        MarketDataProvenance provenance = new(
            "synthetic-evaluation",
            RetrievedAtUtc,
            PriceAdjustmentPolicy.Raw,
            availableAtUtc,
            datasetId: "evaluation-dataset");
        return new MarketBar(
            Instrument,
            session,
            adjustedClose,
            adjustedClose,
            adjustedClose,
            adjustedClose,
            adjustedClose,
            100m,
            PriceAdjustmentPolicy.Raw,
            provenance);
    }

    private static DateTimeOffset AvailabilityAt(DateOnly session) =>
        new(session.Year, session.Month, session.Day, 22, 0, 0, TimeSpan.Zero);
}