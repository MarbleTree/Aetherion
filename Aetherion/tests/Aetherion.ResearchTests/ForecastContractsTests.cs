using System.Reflection;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;

namespace Aetherion.ResearchTests;

public sealed class ForecastContractsTests
{
    private static readonly Instrument Instrument = new("US:NYSE:TEST", "TEST", "NYSE", "USD");
    private static readonly DateOnly OriginSession = new(2025, 1, 8);
    private static readonly DateTimeOffset OriginAvailabilityUtc = new(2025, 1, 8, 22, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ForecastModelIdentity_RejectsInvalidIdentifiers()
    {
        Assert.Throws<ArgumentException>(() => new ForecastModelIdentity("invalid id", "1.0"));
        Assert.Throws<ArgumentException>(() => new ForecastModelIdentity("baseline", ""));
    }

    [Fact]
    public void ForecastModelRequest_RequiresUtcCutoffAndOriginAvailability()
    {
        ForecastTrainingObservation observation = CreateObservation(OriginSession, OriginAvailabilityUtc);
        ForecastTarget[] targets = [new(new ForecastHorizon(1), new DateOnly(2025, 1, 9))];
        DateTimeOffset nonUtc = OriginAvailabilityUtc.ToOffset(TimeSpan.FromHours(-5));

        Assert.Throws<ArgumentException>(() => new ForecastModelRequest(
            Instrument,
            OriginSession,
            nonUtc,
            [observation],
            targets,
            CanonicalJsonConfiguration.Empty));
        Assert.Throws<ArgumentException>(() => new ForecastModelRequest(
            Instrument,
            OriginSession,
            OriginAvailabilityUtc.AddMinutes(1),
            [observation],
            targets,
            CanonicalJsonConfiguration.Empty));
    }

    [Fact]
    public void ForecastModelRequest_RejectsFutureAndMismatchedObservations()
    {
        ForecastTrainingObservation origin = CreateObservation(OriginSession, OriginAvailabilityUtc);
        ForecastTrainingObservation future = CreateObservation(new DateOnly(2025, 1, 9), OriginAvailabilityUtc.AddDays(1));

        Assert.Throws<ArgumentException>(() => new ForecastModelRequest(
            Instrument,
            OriginSession,
            OriginAvailabilityUtc,
            [origin, future],
            [new ForecastTarget(new ForecastHorizon(1), new DateOnly(2025, 1, 9))],
            CanonicalJsonConfiguration.Empty));
        Assert.Throws<ArgumentException>(() => new ForecastModelRequest(
            Instrument,
            OriginSession,
            OriginAvailabilityUtc,
            [CreateObservation(OriginSession, OriginAvailabilityUtc.AddMinutes(-1))],
            [new ForecastTarget(new ForecastHorizon(1), new DateOnly(2025, 1, 9))],
            CanonicalJsonConfiguration.Empty));
    }

    [Fact]
    public void ForecastModelRequest_RejectsInvalidAndDuplicateHorizonsAndTargets()
    {
        ForecastTrainingObservation observation = CreateObservation(OriginSession, OriginAvailabilityUtc);
        ForecastTarget target = new(new ForecastHorizon(1), new DateOnly(2025, 1, 9));

        Assert.Throws<ArgumentException>(() => new ForecastModelRequest(
            Instrument,
            OriginSession,
            OriginAvailabilityUtc,
            [observation],
            [default],
            CanonicalJsonConfiguration.Empty));
        Assert.Throws<ArgumentException>(() => new ForecastModelRequest(
            Instrument,
            OriginSession,
            OriginAvailabilityUtc,
            [observation],
            [target, target],
            CanonicalJsonConfiguration.Empty));
        Assert.Throws<ArgumentException>(() => new ForecastModelRequest(
            Instrument,
            OriginSession,
            OriginAvailabilityUtc,
            [observation],
            [
                new ForecastTarget(new ForecastHorizon(1), new DateOnly(2025, 1, 10)),
                new ForecastTarget(new ForecastHorizon(2), new DateOnly(2025, 1, 9))
            ],
            CanonicalJsonConfiguration.Empty));
    }

    [Fact]
    public void ForecastModelRequest_CopiesTrainingObservationsAndTargets()
    {
        List<ForecastTrainingObservation> observations = [CreateObservation(OriginSession, OriginAvailabilityUtc)];
        List<ForecastTarget> targets = [new(new ForecastHorizon(1), new DateOnly(2025, 1, 9))];
        ForecastModelRequest request = new(
            Instrument,
            OriginSession,
            OriginAvailabilityUtc,
            observations,
            targets,
            CanonicalJsonConfiguration.Empty,
            randomSeed: 17);

        observations.Clear();
        targets.Clear();

        Assert.Single(request.TrainingObservations);
        Assert.Single(request.Targets);
        Assert.Equal((long?)17, request.RandomSeed);
    }

    [Fact]
    public void ForecastHorizonResult_EnforcesStatusAndPredictionInvariant()
    {
        ForecastHorizon horizon = new(1);
        DateOnly target = new(2025, 1, 9);

        Assert.Throws<ArgumentException>(() => new ForecastHorizonResult(horizon, target, ForecastStatus.Success));
        Assert.Throws<ArgumentException>(() => new ForecastHorizonResult(horizon, target, ForecastStatus.Success, 0m));
        Assert.Throws<ArgumentException>(() => new ForecastHorizonResult(horizon, target, ForecastStatus.NoSignal, 100m));

        ForecastHorizonResult noSignal = new(horizon, target, ForecastStatus.NoSignal);
        Assert.Null(noSignal.PredictedAdjustedClose);
        Assert.Equal(ForecastStatus.NoSignal, noSignal.Status);
    }

    [Fact]
    public void ForecastModelResult_IsVersionedAndRejectsDuplicateHorizons()
    {
        ForecastModelIdentity identity = new("baseline.naive", "1.0");
        ForecastHorizonResult outcome = CreateSuccessfulOutcome(1, new DateOnly(2025, 1, 9));

        Assert.Throws<ArgumentException>(() => CreateResult(identity, [outcome, outcome]));
        Assert.Throws<NotSupportedException>(() => new ForecastModelResult(
            identity,
            Instrument,
            OriginSession,
            OriginAvailabilityUtc,
            [outcome],
            schemaVersion: 2));
    }

    [Fact]
    public void ForecastModelResult_CopiesOutcomesAndMatchesRequestTargets()
    {
        ForecastModelRequest request = CreateRequest();
        ForecastModelIdentity identity = new("baseline.naive", "1.0");
        List<ForecastHorizonResult> outcomes =
        [
            CreateSuccessfulOutcome(1, new DateOnly(2025, 1, 9)),
            CreateSuccessfulOutcome(2, new DateOnly(2025, 1, 10))
        ];
        ForecastModelResult result = new(identity, Instrument, OriginSession, OriginAvailabilityUtc, outcomes);
        outcomes.Clear();

        result.ValidateFor(request, identity);

        Assert.Equal(2, result.Forecasts.Length);
        Assert.Equal(new DateOnly(2025, 1, 9), result.Forecasts[0].TargetSession);
        Assert.Equal(new DateOnly(2025, 1, 10), result.Forecasts[1].TargetSession);
        Assert.Throws<ArgumentException>(() => result.ValidateFor(request, new ForecastModelIdentity("other", "1.0")));
    }

    [Fact]
    public void ForecastModelRequest_RequiresAdjustedCloseAndKnownAdjustmentPolicy()
    {
        MarketBar rawOnly = new(Instrument, OriginSession, 100m, 101m, 99m, 100m, 100m);
        MarketBar unknownPolicy = new(
            Instrument,
            OriginSession,
            100m,
            101m,
            99m,
            100m,
            100m,
            100m,
            PriceAdjustmentPolicy.Unknown);

        Assert.Throws<ArgumentException>(() => new ForecastTrainingObservation(rawOnly, OriginAvailabilityUtc));
        Assert.Throws<ArgumentException>(() => new ForecastTrainingObservation(unknownPolicy, OriginAvailabilityUtc));
    }

    [Fact]
    public void TrainingSessionSequence_ValidatesCalendarSessionsAndAllowsMissingLeadingObservations()
    {
        Assert.Throws<ArgumentException>(() => new TrainingSessionSequence(
            "test.calendar",
            "1.0",
            [new DateOnly(2025, 1, 8), new DateOnly(2025, 1, 8)]));

        TrainingSessionSequence sequence = new(
            "test.calendar",
            "1.0",
            [new DateOnly(2025, 1, 7), OriginSession]);
        ForecastModelRequest request = new(
            Instrument,
            OriginSession,
            OriginAvailabilityUtc,
            [CreateObservation(OriginSession, OriginAvailabilityUtc)],
            [new ForecastTarget(new ForecastHorizon(1), new DateOnly(2025, 1, 9))],
            CanonicalJsonConfiguration.Empty,
            trainingSessionSequence: sequence);
        Assert.False(sequence.MatchesObservations(request.TrainingObservations));

        TrainingSessionSequence sequenceStartingAfterObservation = new(
            "test.calendar",
            "1.0",
            [OriginSession]);
        Assert.Throws<ArgumentException>(() => new ForecastModelRequest(
            Instrument,
            OriginSession,
            OriginAvailabilityUtc,
            [
                CreateObservation(new DateOnly(2025, 1, 7), new DateTimeOffset(2025, 1, 7, 22, 0, 0, TimeSpan.Zero)),
                CreateObservation(OriginSession, OriginAvailabilityUtc)
            ],
            [new ForecastTarget(new ForecastHorizon(1), new DateOnly(2025, 1, 9))],
            CanonicalJsonConfiguration.Empty,
            trainingSessionSequence: sequenceStartingAfterObservation));
    }

    [Fact]
    public void TrainingWindowSpecification_RejectsInvalidBoundsAndModes()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TrainingWindowSpecification(
            TrainingWindowMode.Expanding,
            0,
            null,
            MissingSessionBehavior.RejectWindow));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TrainingWindowSpecification(
            TrainingWindowMode.Rolling,
            10,
            9,
            MissingSessionBehavior.RejectWindow));
        Assert.Throws<ArgumentException>(() => new TrainingWindowSpecification(
            TrainingWindowMode.Expanding,
            5,
            10,
            MissingSessionBehavior.RejectWindow));
    }

    [Fact]
    public void WalkForwardSpecification_ValidatesAndVersionsResearchPolicies()
    {
        TrainingWindowSpecification trainingWindow = new(
            TrainingWindowMode.Rolling,
            20,
            60,
            MissingSessionBehavior.AllowGapsWithoutImputation);
        ForecastEvaluationSpecification evaluation = new(
            new DateOnly(2025, 1, 9),
            new DateOnly(2025, 3, 31),
            [ForecastMetric.MeanAbsoluteError, ForecastMetric.RelativeMaeVsNaive],
            MissingOutcomePolicy.RetainAsUnscored,
            DirectionalAccuracyTiePolicy.ExcludeFromDenominator,
            RelativeMetricDenominatorPolicy.MarkUndefinedWhenNaiveMaeIsZero);
        WalkForwardSpecification specification = new(
            new DateOnly(2025, 1, 8),
            new DateOnly(2025, 3, 28),
            1,
            [new ForecastHorizon(3), new ForecastHorizon(1)],
            ForecastOriginCutoffPolicy.OriginAdjustedCloseAvailableAtUtc,
            trainingWindow,
            evaluation);

        Assert.Equal(1, specification.SchemaVersion);
        Assert.Equal(new[] { 1, 3 }, specification.ForecastHorizons.Select(horizon => horizon.TradingDays));
        Assert.Equal(60, specification.TrainingWindow.MaximumLookbackTradingSessions);
        Assert.Equal(MissingOutcomePolicy.RetainAsUnscored, specification.Evaluation.MissingOutcomePolicy);
        Assert.Throws<ArgumentOutOfRangeException>(() => new WalkForwardSpecification(
            new DateOnly(2025, 1, 8),
            new DateOnly(2025, 3, 28),
            0,
            [new ForecastHorizon(1)],
            ForecastOriginCutoffPolicy.OriginAdjustedCloseAvailableAtUtc,
            trainingWindow,
            evaluation));
    }

    [Fact]
    public void IForecastModel_ForecastMethodCarriesCancellationToken()
    {
        MethodInfo method = typeof(IForecastModel).GetMethod(nameof(IForecastModel.ForecastAsync))!;

        Assert.Equal(typeof(Task<ForecastModelResult>), method.ReturnType);
        Assert.Equal(typeof(CancellationToken), method.GetParameters()[1].ParameterType);
    }

    private static ForecastModelRequest CreateRequest()
    {
        return new ForecastModelRequest(
            Instrument,
            OriginSession,
            OriginAvailabilityUtc,
            [CreateObservation(OriginSession, OriginAvailabilityUtc)],
            [
                new ForecastTarget(new ForecastHorizon(1), new DateOnly(2025, 1, 9)),
                new ForecastTarget(new ForecastHorizon(2), new DateOnly(2025, 1, 10))
            ],
            CanonicalJsonConfiguration.Empty);
    }

    private static ForecastTrainingObservation CreateObservation(DateOnly session, DateTimeOffset availableAtUtc)
    {
        MarketDataProvenance provenance = new(
            "test-source",
            availableAtUtc,
            PriceAdjustmentPolicy.Raw,
            dataAvailableAtUtc: availableAtUtc);
        MarketBar bar = new(
            Instrument,
            session,
            100m,
            101m,
            99m,
            100m,
            100m,
            1_000m,
            PriceAdjustmentPolicy.Raw,
            provenance);
        return new ForecastTrainingObservation(bar, availableAtUtc);
    }

    private static ForecastHorizonResult CreateSuccessfulOutcome(int horizon, DateOnly targetSession)
    {
        return new ForecastHorizonResult(new ForecastHorizon(horizon), targetSession, ForecastStatus.Success, 101m);
    }

    private static ForecastModelResult CreateResult(ForecastModelIdentity identity, IEnumerable<ForecastHorizonResult> outcomes)
    {
        return new ForecastModelResult(identity, Instrument, OriginSession, OriginAvailabilityUtc, outcomes);
    }
}
