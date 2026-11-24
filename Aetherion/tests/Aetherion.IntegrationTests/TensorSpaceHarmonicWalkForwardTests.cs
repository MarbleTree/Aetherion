using Aetherion.Analysis.Contracts;
using Aetherion.Analysis.TensorSpace;
using Aetherion.Application.Research;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.MarketData.Calendars;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Models;

namespace Aetherion.IntegrationTests;

public sealed class TensorSpaceHarmonicWalkForwardTests
{
    private static readonly Instrument Instrument = new("US:NYSE:TEST", "TEST", "NYSE", "USD");
    private static readonly DateTimeOffset RetrievedAtUtc = new(2025, 2, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly UsEquityTradingCalendar Calendar = new("NYSE");
    private static readonly WalkForwardCoordinator Coordinator = new();
    private static readonly DateOnly Origin = new(2024, 1, 12);

    [Fact]
    public async Task ExecuteAsync_RunsAllThreeModelsWithSharedPointInTimeInputsAndTradingTargets()
    {
        RunBundle original = await RunThreeModelsAsync(futurePrice: 1_000m, snapshotId: "harmonic-original");
        RunBundle mutated = await RunThreeModelsAsync(futurePrice: 1_000_000m, snapshotId: "harmonic-mutated-future");
        WalkForwardOriginResult origin = Assert.Single(original.Result.Origins);

        Assert.Equal(WalkForwardOriginStatus.Completed, origin.Status);
        Assert.Equal(AvailabilityAt(Origin), origin.InformationCutoffUtc);
        Assert.Equal(new[] { new DateOnly(2024, 1, 16), new DateOnly(2024, 1, 18) }, origin.Targets.Select(target => target.TargetSession));
        Assert.Equal(new[] { "baseline.drift", "baseline.naive", "tensorspace.harmonic" }, origin.ModelResults.Select(result => result.ModelIdentity.ModelIdentifier));
        Assert.All(origin.ModelResults, modelResult =>
        {
            Assert.Equal(WalkForwardModelExecutionStatus.Completed, modelResult.ExecutionStatus);
            Assert.Equal(new[] { 1, 3 }, modelResult.Forecasts.Select(forecast => forecast.Horizon.TradingDays));
            Assert.Equal(origin.Targets.Select(target => target.TargetSession), modelResult.Forecasts.Select(forecast => forecast.TargetSession));
            Assert.All(modelResult.Forecasts, forecast => Assert.Equal(ForecastStatus.Success, forecast.Status));
        });

        DateOnly[] naiveTrainingSessions = original.Naive.Requests.Single().TrainingObservations.Select(observation => observation.Bar.SessionDate).ToArray();
        DateOnly[] driftTrainingSessions = original.Drift.Requests.Single().TrainingObservations.Select(observation => observation.Bar.SessionDate).ToArray();
        DateOnly[] harmonicTrainingSessions = original.Harmonic.Requests.Single().TrainingObservations.Select(observation => observation.Bar.SessionDate).ToArray();
        Assert.Equal(naiveTrainingSessions, driftTrainingSessions);
        Assert.Equal(naiveTrainingSessions, harmonicTrainingSessions);
        Assert.Equal(AvailabilityAt(Origin), original.Naive.Requests.Single().OriginInformationCutoffUtc);
        Assert.Equal(
            original.Naive.Requests.Single().Targets.Select(target => (target.Horizon.TradingDays, target.TargetSession)),
            original.Harmonic.Requests.Single().Targets.Select(target => (target.Horizon.TradingDays, target.TargetSession)));
        Assert.Equal(naiveTrainingSessions.Length, original.Adapter.ObservedValues.Length);
        Assert.Equal(
            new[] { naiveTrainingSessions.Length - 1d + 1, naiveTrainingSessions.Length - 1d + 3 },
            original.Adapter.EvaluationCoordinates);

        Assert.Equal(Project(original.Result), Project(mutated.Result));

        ForecastEvaluationResult evaluation = await new ForecastEvaluationCoordinator().EvaluateAsync(
            new ForecastEvaluationRequest(original.Result, original.Snapshot, AvailabilityAt(new DateOnly(2024, 1, 18))));
        Assert.Equal(6, evaluation.Aggregates.Length);
        Assert.Equal(new[] { "baseline.drift", "baseline.naive", "tensorspace.harmonic" },
            evaluation.Aggregates.Select(aggregate => aggregate.ModelIdentity.ModelIdentifier).Distinct());
        Assert.All(evaluation.Aggregates, aggregate =>
        {
            Assert.Equal(1, aggregate.TotalPlannedForecastRows);
            Assert.Equal(1, aggregate.ScoreableRows);
        });
    }

    [Fact]
    public async Task ExecuteAsync_HarmonicInsufficientHistoryDoesNotPreventBaselines()
    {
        DateOnly[] trainingSessions = CreateTrainingSessions(20);
        MarketDataSnapshot snapshot = CreateSnapshot("short-harmonic-history", trainingSessions, [1]);
        RecordingForecastModel naive = new(new NaiveForecastModel());
        RecordingForecastModel drift = new(new HistoricalDriftForecastModel());
        RecordingForecastModel harmonic = new(new TensorSpaceHarmonicForecastModel());
        WalkForwardRequest request = CreateRequest(
            snapshot,
            [Definition(naive), Definition(drift), Definition(harmonic, TensorSpaceHarmonicForecastConfiguration.Default.ToCanonicalConfiguration())],
            [1]);

        WalkForwardResult result = await Coordinator.ExecuteAsync(request, CancellationToken.None);
        WalkForwardOriginResult origin = Assert.Single(result.Origins);

        Assert.Equal(WalkForwardOriginStatus.Completed, origin.Status);
        Assert.Equal(ForecastStatus.Success, Assert.Single(origin.ModelResults.Single(result => result.ModelIdentity.ModelIdentifier == "baseline.naive").Forecasts).Status);
        Assert.Equal(ForecastStatus.Success, Assert.Single(origin.ModelResults.Single(result => result.ModelIdentity.ModelIdentifier == "baseline.drift").Forecasts).Status);
        ForecastHorizonResult harmonicForecast = Assert.Single(origin.ModelResults.Single(result => result.ModelIdentity.ModelIdentifier == "tensorspace.harmonic").Forecasts);
        Assert.Equal(ForecastStatus.InsufficientHistory, harmonicForecast.Status);
        Assert.Equal(20, Assert.Single(harmonic.Requests).TrainingObservations.Length);

        ForecastEvaluationResult evaluation = await new ForecastEvaluationCoordinator().EvaluateAsync(
            new ForecastEvaluationRequest(result, snapshot, AvailabilityAt(Assert.Single(origin.Targets).TargetSession)));
        ForecastEvaluationAggregate harmonicAggregate = Assert.Single(evaluation.Aggregates.Where(
            aggregate => aggregate.ModelIdentity.ModelIdentifier == "tensorspace.harmonic"));
        Assert.Equal(1, harmonicAggregate.TotalPlannedForecastRows);
        Assert.Equal(1, harmonicAggregate.FailedForecastRows);
        Assert.Equal(0, harmonicAggregate.ScoreableRows);
        Assert.Equal(ForecastOutcomeStatus.Available, Assert.Single(evaluation.Records.Where(
            record => record.Identity.ModelIdentity.ModelIdentifier == "tensorspace.harmonic")).OutcomeStatus);
    }

    [Fact]
    public async Task ExecuteAsync_HarmonicNumericalFailureDoesNotSuppressBaselineForecasts()
    {
        DateOnly[] trainingSessions = CreateTrainingSessions(63);
        MarketDataSnapshot snapshot = CreateSnapshot("ill-conditioned-harmonic-fit", trainingSessions, [1]);
        RecordingForecastModel naive = new(new NaiveForecastModel());
        RecordingForecastModel drift = new(new HistoricalDriftForecastModel());
        RecordingForecastModel harmonic = new(new TensorSpaceHarmonicForecastModel());
        TensorSpaceHarmonicForecastConfiguration illConditionedConfiguration = new(
            frequencyCyclesPerSession: 1e-300,
            includeLinearTrend: false,
            minimumObservations: 60,
            maximumConditionNumber: 10_000_000,
            relativeTolerance: 1e-8,
            absoluteTolerance: 1e-10);
        WalkForwardRequest request = CreateRequest(
            snapshot,
            [Definition(naive), Definition(drift), Definition(harmonic, illConditionedConfiguration.ToCanonicalConfiguration())],
            [1]);

        WalkForwardOriginResult origin = Assert.Single((await Coordinator.ExecuteAsync(request, CancellationToken.None)).Origins);

        Assert.Equal(ForecastStatus.Success, Assert.Single(origin.ModelResults.Single(result => result.ModelIdentity.ModelIdentifier == "baseline.naive").Forecasts).Status);
        Assert.Equal(ForecastStatus.Success, Assert.Single(origin.ModelResults.Single(result => result.ModelIdentity.ModelIdentifier == "baseline.drift").Forecasts).Status);
        ForecastHorizonResult harmonicForecast = Assert.Single(origin.ModelResults.Single(result => result.ModelIdentity.ModelIdentifier == "tensorspace.harmonic").Forecasts);
        Assert.Equal(ForecastStatus.NumericalFailure, harmonicForecast.Status);
        Assert.Contains(harmonicForecast.Diagnostics, diagnostic => diagnostic.Code.StartsWith("tensorspace.harmonic.fit.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExecuteAsync_ExcludesDelayedHistoryAndHarmonicModelRejectsTheRemainingGap()
    {
        DateOnly[] trainingSessions = CreateTrainingSessions(63);
        DateOnly delayedSession = trainingSessions[30];
        MarketDataSnapshot snapshot = CreateSnapshot(
            "delayed-historical-observation",
            trainingSessions,
            [1],
            delayedSession,
            AvailabilityAt(Origin).AddHours(1));
        RecordingForecastModel naive = new(new NaiveForecastModel());
        RecordingForecastModel drift = new(new HistoricalDriftForecastModel());
        RecordingForecastModel harmonic = new(new TensorSpaceHarmonicForecastModel());
        WalkForwardRequest request = CreateRequest(
            snapshot,
            [Definition(naive), Definition(drift), Definition(harmonic, TensorSpaceHarmonicForecastConfiguration.Default.ToCanonicalConfiguration())],
            [1]);

        WalkForwardOriginResult origin = Assert.Single((await Coordinator.ExecuteAsync(request, CancellationToken.None)).Origins);

        foreach (RecordingForecastModel model in new[] { naive, drift, harmonic })
        {
            ForecastModelRequest modelRequest = Assert.Single(model.Requests);
            Assert.DoesNotContain(modelRequest.TrainingObservations, observation => observation.Bar.SessionDate == delayedSession);
            Assert.Equal(AvailabilityAt(Origin), modelRequest.OriginInformationCutoffUtc);
        }

        Assert.Equal(ForecastStatus.Success, Assert.Single(origin.ModelResults.Single(result => result.ModelIdentity.ModelIdentifier == "baseline.naive").Forecasts).Status);
        Assert.Equal(ForecastStatus.InvalidInput, Assert.Single(origin.ModelResults.Single(result => result.ModelIdentity.ModelIdentifier == "baseline.drift").Forecasts).Status);
        ForecastHorizonResult harmonicForecast = Assert.Single(origin.ModelResults.Single(result => result.ModelIdentity.ModelIdentifier == "tensorspace.harmonic").Forecasts);
        Assert.Equal(ForecastStatus.InvalidInput, harmonicForecast.Status);
        Assert.Contains(harmonicForecast.Diagnostics, diagnostic => diagnostic.Code == "tensorspace.harmonic.non_contiguous_sessions");
    }

    [Fact]
    public void WalkForwardRequest_AcceptsOnlyTheDocumentedHarmonicConfiguration()
    {
        DateOnly[] trainingSessions = CreateTrainingSessions(1);
        MarketDataSnapshot snapshot = CreateSnapshot("configuration-validation", trainingSessions, [1]);
        WalkForwardSpecification specification = CreateSpecification(Origin, [1]);
        CanonicalJsonConfiguration baselineParameters = new("{\"unsupported\":1}");
        string harmonicJson = TensorSpaceHarmonicForecastConfiguration.Default.ToCanonicalConfiguration().CanonicalJson;
        CanonicalJsonConfiguration unknownHarmonicParameter = new(harmonicJson[..^1] + ",\"unsupported\":1}");

        _ = new WalkForwardRequest(
            snapshot,
            specification,
            [Definition(new TensorSpaceHarmonicForecastModel(), TensorSpaceHarmonicForecastConfiguration.Default.ToCanonicalConfiguration())],
            Calendar,
            "test.nyse",
            "test-calendar-v1");
        Assert.Throws<ArgumentException>(() => new WalkForwardRequest(
            snapshot,
            specification,
            [Definition(new NaiveForecastModel(), baselineParameters)],
            Calendar,
            "test.nyse",
            "test-calendar-v1"));
        Assert.Throws<ArgumentException>(() => new WalkForwardRequest(
            snapshot,
            specification,
            [Definition(new TensorSpaceHarmonicForecastModel(), unknownHarmonicParameter)],
            Calendar,
            "test.nyse",
            "test-calendar-v1"));
    }

    private static async Task<RunBundle> RunThreeModelsAsync(decimal futurePrice, string snapshotId)
    {
        DateOnly[] trainingSessions = CreateTrainingSessions(63);
        MarketDataSnapshot snapshot = CreateSnapshot(snapshotId, trainingSessions, [1, 3], futurePrice: futurePrice);
        RecordingForecastModel naive = new(new NaiveForecastModel());
        RecordingForecastModel drift = new(new HistoricalDriftForecastModel());
        CapturingHarmonicAdapter adapter = new();
        RecordingForecastModel harmonic = new(new TensorSpaceHarmonicForecastModel(adapter));
        WalkForwardRequest request = CreateRequest(
            snapshot,
            [Definition(naive), Definition(drift), Definition(harmonic, TensorSpaceHarmonicForecastConfiguration.Default.ToCanonicalConfiguration())],
            [1, 3]);
        WalkForwardResult result = await Coordinator.ExecuteAsync(request, CancellationToken.None);
        return new RunBundle(result, snapshot, naive, drift, harmonic, adapter);
    }

    private static DateOnly[] CreateTrainingSessions(int count)
    {
        if (!Calendar.IsTradingSession(Origin))
        {
            throw new InvalidOperationException("The synthetic origin must be a trading session.");
        }

        return Enumerable.Range(0, 200)
            .Select(offset => Origin.AddDays(-offset))
            .Where(Calendar.IsTradingSession)
            .Order()
            .TakeLast(count)
            .ToArray();
    }

    private static MarketDataSnapshot CreateSnapshot(
        string snapshotId,
        DateOnly[] trainingSessions,
        int[] horizons,
        DateOnly? delayedSession = null,
        DateTimeOffset? delayedAvailability = null,
        decimal futurePrice = 1_000m)
    {
        DateOnly origin = trainingSessions[^1];
        HashSet<DateOnly> sessionDates = trainingSessions.ToHashSet();
        foreach (int horizon in horizons)
        {
            sessionDates.Add(TargetSession(origin, horizon));
        }

        MarketDataProvenance snapshotProvenance = new(
            "synthetic",
            RetrievedAtUtc,
            PriceAdjustmentPolicy.Raw,
            datasetId: "synthetic-harmonic-v1");
        MarketBar[] bars = sessionDates
            .Order()
            .Select((session, index) =>
            {
                DateTimeOffset availability = session == delayedSession && delayedAvailability.HasValue
                    ? delayedAvailability.Value
                    : AvailabilityAt(session);
                decimal price = session > origin ? futurePrice : 100m + (index / 10m);
                MarketDataProvenance provenance = new(
                    "synthetic",
                    RetrievedAtUtc,
                    PriceAdjustmentPolicy.Raw,
                    availability,
                    datasetId: "synthetic-harmonic-v1");
                return new MarketBar(
                    Instrument,
                    session,
                    price,
                    price,
                    price,
                    price,
                    price,
                    100m,
                    PriceAdjustmentPolicy.Raw,
                    provenance);
            })
            .ToArray();
        return new MarketDataSnapshot(
            snapshotId,
            Instrument,
            bars,
            snapshotProvenance,
            RetrievedAtUtc,
            "synthetic-harmonic-v1");
    }

    private static WalkForwardRequest CreateRequest(
        MarketDataSnapshot snapshot,
        IEnumerable<WalkForwardModelDefinition> models,
        int[] horizons,
        TrainingWindowSpecification? trainingWindow = null)
    {
        WalkForwardSpecification specification = CreateSpecification(Origin, horizons, trainingWindow);
        return new WalkForwardRequest(snapshot, specification, models, Calendar, "test.nyse", "test-calendar-v1");
    }

    private static WalkForwardSpecification CreateSpecification(
        DateOnly originStart,
        int[] horizons,
        TrainingWindowSpecification? trainingWindow = null)
    {
        ForecastEvaluationSpecification evaluation = new(
            new DateOnly(2024, 1, 1),
            new DateOnly(2024, 12, 31),
            [ForecastMetric.MeanAbsoluteError],
            MissingOutcomePolicy.RetainAsUnscored,
            DirectionalAccuracyTiePolicy.CountAsIncorrect,
            RelativeMetricDenominatorPolicy.MarkUndefinedWhenNaiveMaeIsZero);
        return new WalkForwardSpecification(
            originStart,
            Origin,
            1,
            horizons.Select(horizon => new ForecastHorizon(horizon)),
            ForecastOriginCutoffPolicy.OriginAdjustedCloseAvailableAtUtc,
            trainingWindow ?? new TrainingWindowSpecification(
                TrainingWindowMode.Expanding,
                1,
                null,
                MissingSessionBehavior.AllowGapsWithoutImputation),
            evaluation);
    }

    private static WalkForwardModelDefinition Definition(
        IForecastModel model,
        CanonicalJsonConfiguration? configuration = null) =>
        new(model, configuration ?? CanonicalJsonConfiguration.Empty);

    private static DateOnly TargetSession(DateOnly origin, int horizon)
    {
        DateOnly target = origin;
        for (int step = 0; step < horizon; step++)
        {
            target = Calendar.NextTradingSession(target);
        }

        return target;
    }

    private static DateTimeOffset AvailabilityAt(DateOnly session) =>
        new(session.Year, session.Month, session.Day, 22, 0, 0, TimeSpan.Zero);

    private static object[] Project(WalkForwardResult result) =>
        result.Origins
            .SelectMany(origin => origin.ModelResults.SelectMany(model => model.Forecasts.Select(forecast => new object[]
            {
                origin.OriginSession,
                model.ModelIdentity.ModelIdentifier,
                forecast.Horizon.TradingDays,
                forecast.TargetSession,
                forecast.Status,
                forecast.PredictedAdjustedClose ?? 0m
            })))
            .SelectMany(fields => fields)
            .ToArray();

    private sealed record RunBundle(
        WalkForwardResult Result,
        MarketDataSnapshot Snapshot,
        RecordingForecastModel Naive,
        RecordingForecastModel Drift,
        RecordingForecastModel Harmonic,
        CapturingHarmonicAdapter Adapter);

    private sealed class RecordingForecastModel(IForecastModel inner) : IForecastModel
    {
        public ForecastModelIdentity Identity => inner.Identity;

        public List<ForecastModelRequest> Requests { get; } = [];

        public async Task<ForecastModelResult> ForecastAsync(ForecastModelRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return await inner.ForecastAsync(request, cancellationToken);
        }
    }

    private sealed class CapturingHarmonicAdapter : IHarmonicRegressionAdapter
    {
        private readonly TensorSpaceHarmonicRegressionAdapter inner = new();

        public double[] ObservedValues { get; private set; } = [];

        public double[] EvaluationCoordinates { get; private set; } = [];

        public HarmonicRegressionOutcome FitAndEvaluate(
            IReadOnlyList<double> observations,
            IReadOnlyList<double> evaluationCoordinates,
            string valueUnit,
            HarmonicRegressionOptions options,
            CancellationToken cancellationToken)
        {
            ObservedValues = observations.ToArray();
            EvaluationCoordinates = evaluationCoordinates.ToArray();
            return inner.FitAndEvaluate(observations, evaluationCoordinates, valueUnit, options, cancellationToken);
        }
    }
}