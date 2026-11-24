using System.Globalization;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Models;

namespace Aetherion.ResearchTests;

public sealed class HistoricalDriftForecastModelTests
{
    private static readonly Instrument Instrument = new("US:NYSE:TEST", "TEST", "NYSE", "USD");
    private readonly HistoricalDriftForecastModel model = new();

    [Fact]
    public async Task ForecastAsync_ConstantPricesRemainConstant()
    {
        ForecastModelRequest request = CreateRequest(
            [100m, 100m, 100m],
            [new(2025, 1, 6), new(2025, 1, 7), new(2025, 1, 8)],
            [1, 5],
            [new(2025, 1, 9), new(2025, 1, 16)]);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        Assert.All(result.Forecasts, forecast =>
        {
            Assert.Equal(ForecastStatus.Success, forecast.Status);
            Assert.Equal(100m, forecast.PredictedAdjustedClose);
        });
    }

    [Fact]
    public async Task ForecastAsync_PositiveDriftCompoundsOneSessionReturn()
    {
        ForecastModelRequest request = CreateRequest(
            [10m, 11m],
            [new(2025, 1, 7), new(2025, 1, 8)],
            [1, 2],
            [new(2025, 1, 9), new(2025, 1, 10)]);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        Assert.Equal(new decimal?[] { 12.1m, 13.31m }, result.Forecasts.Select(forecast => forecast.PredictedAdjustedClose));
    }

    [Fact]
    public async Task ForecastAsync_NegativeDriftCompoundsOneSessionReturn()
    {
        ForecastModelRequest request = CreateRequest(
            [100m, 90m],
            [new(2025, 1, 7), new(2025, 1, 8)],
            [1, 2],
            [new(2025, 1, 9), new(2025, 1, 10)]);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        Assert.Equal(new decimal?[] { 81m, 72.9m }, result.Forecasts.Select(forecast => forecast.PredictedAdjustedClose));
    }

    [Fact]
    public async Task ForecastAsync_TwoObservationsAreSufficient()
    {
        ForecastModelRequest request = CreateRequest(
            [100m, 110m],
            [new(2025, 1, 7), new(2025, 1, 8)],
            [1],
            [new(2025, 1, 9)]);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        Assert.Equal(ForecastStatus.Success, Assert.Single(result.Forecasts).Status);
        Assert.Equal(121m, result.Forecasts[0].PredictedAdjustedClose);
    }

    [Fact]
    public async Task ForecastAsync_OneObservationReturnsInsufficientHistoryForEveryTarget()
    {
        ForecastModelRequest request = CreateRequest(
            [100m],
            [new(2025, 1, 8)],
            [1, 3],
            [new(2025, 1, 9), new(2025, 1, 13)]);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        Assert.Equal(2, result.Forecasts.Length);
        Assert.All(result.Forecasts, forecast =>
        {
            Assert.Equal(ForecastStatus.InsufficientHistory, forecast.Status);
            Assert.Null(forecast.PredictedAdjustedClose);
            Assert.Equal("baseline.drift.insufficient_history", Assert.Single(forecast.Diagnostics).Code);
        });
    }

    [Fact]
    public async Task ForecastAsync_ProducesOneForecastForHorizonsOneTwoThreeAndFive()
    {
        DateOnly[] sessions = [new(2025, 1, 7), new(2025, 1, 8)];
        DateOnly[] targets = [new(2025, 1, 9), new(2025, 1, 10), new(2025, 1, 13), new(2025, 1, 16)];
        ForecastModelRequest request = CreateRequest([100m, 110m], sessions, [1, 2, 3, 5], targets);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        Assert.Equal(targets, result.Forecasts.Select(forecast => forecast.TargetSession));
        Assert.Equal(new[] { 1, 2, 3, 5 }, result.Forecasts.Select(forecast => forecast.Horizon.TradingDays));
        Assert.Equal(new decimal?[] { 121m, 133.1m, 146.41m, 177.1561m }, result.Forecasts.Select(forecast => forecast.PredictedAdjustedClose));
    }

    [Fact]
    public async Task ForecastAsync_UsesExactDecimalArithmeticWithoutRounding()
    {
        ForecastModelRequest request = CreateRequest(
            [10m, 10.10m],
            [new(2025, 1, 7), new(2025, 1, 8)],
            [1],
            [new(2025, 1, 9)]);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        Assert.Equal(10.201m, Assert.Single(result.Forecasts).PredictedAdjustedClose);
    }

    [Fact]
    public async Task ForecastAsync_PreservesExplicitTargetSession()
    {
        DateOnly target = new(2025, 1, 13);
        ForecastModelRequest request = CreateRequest([100m, 105m], [new(2025, 1, 7), new(2025, 1, 8)], [1], [target]);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        Assert.Equal(target, Assert.Single(result.Forecasts).TargetSession);
    }

    [Fact]
    public async Task ForecastAsync_AcceptsCalendarValidatedSessionsAcrossWeekend()
    {
        ForecastModelRequest request = CreateRequest(
            [100m, 110m],
            [new(2025, 1, 10), new(2025, 1, 13)],
            [1],
            [new(2025, 1, 14)]);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        Assert.Equal(ForecastStatus.Success, Assert.Single(result.Forecasts).Status);
        Assert.Equal(121m, result.Forecasts[0].PredictedAdjustedClose);
    }

    [Fact]
    public async Task ForecastAsync_AcceptsCalendarValidatedSessionsAcrossExchangeHoliday()
    {
        ForecastModelRequest request = CreateRequest(
            [100m, 110m],
            [new(2024, 1, 12), new(2024, 1, 16)],
            [1],
            [new(2024, 1, 17)]);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        Assert.Equal(ForecastStatus.Success, Assert.Single(result.Forecasts).Status);
        Assert.Equal(121m, result.Forecasts[0].PredictedAdjustedClose);
    }

    [Fact]
    public async Task ForecastAsync_RejectsMissingTradingSessionWithoutGuessingFromDates()
    {
        ForecastModelRequest request = CreateRequest(
            [100m, 110m],
            [new(2025, 1, 8), new(2025, 1, 10)],
            [1],
            [new(2025, 1, 13)],
            expectedTrainingSessions: [new(2025, 1, 8), new(2025, 1, 9), new(2025, 1, 10)]);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        ForecastHorizonResult forecast = Assert.Single(result.Forecasts);
        Assert.Equal(ForecastStatus.InvalidInput, forecast.Status);
        Assert.Null(forecast.PredictedAdjustedClose);
        Assert.Equal("baseline.drift.non_contiguous_sessions", Assert.Single(forecast.Diagnostics).Code);
    }

    [Fact]
    public async Task ForecastAsync_RejectsMissingLeadingTradingSession()
    {
        ForecastModelRequest request = CreateRequest(
            [100m, 110m],
            [new(2025, 1, 7), new(2025, 1, 8)],
            [1],
            [new(2025, 1, 9)],
            expectedTrainingSessions: [new(2025, 1, 6), new(2025, 1, 7), new(2025, 1, 8)]);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        ForecastHorizonResult forecast = Assert.Single(result.Forecasts);
        Assert.Equal(ForecastStatus.InvalidInput, forecast.Status);
        Assert.Equal("baseline.drift.non_contiguous_sessions", Assert.Single(forecast.Diagnostics).Code);
    }

    [Fact]
    public async Task ForecastAsync_RequiresCalendarValidatedSessionSequence()
    {
        ForecastModelRequest request = CreateRequest(
            [100m, 110m],
            [new(2025, 1, 7), new(2025, 1, 8)],
            [1],
            [new(2025, 1, 9)],
            includeSessionSequence: false);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        Assert.Equal(ForecastStatus.InvalidInput, Assert.Single(result.Forecasts).Status);
        Assert.Equal("baseline.drift.session_sequence_required", result.Forecasts[0].Diagnostics[0].Code);
    }

    [Fact]
    public async Task ForecastAsync_RejectsUnsupportedModelConfiguration()
    {
        ForecastModelRequest request = CreateRequest(
            [100m, 110m],
            [new(2025, 1, 7), new(2025, 1, 8)],
            [1],
            [new(2025, 1, 9)],
            configuration: new CanonicalJsonConfiguration("{\"unexpected\":1}"));

        await Assert.ThrowsAsync<ArgumentException>(async () => await model.ForecastAsync(request, CancellationToken.None));
    }

    [Fact]
    public async Task ForecastAsync_ReportsReturnCalculationOverflowForEveryHorizon()
    {
        ForecastModelRequest request = CreateRequest(
            [0.0000000000000000000000000001m, decimal.MaxValue],
            [new(2025, 1, 7), new(2025, 1, 8)],
            [1, 2],
            [new(2025, 1, 9), new(2025, 1, 10)]);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        Assert.All(result.Forecasts, forecast =>
        {
            Assert.Equal(ForecastStatus.NumericalFailure, forecast.Status);
            Assert.Null(forecast.PredictedAdjustedClose);
            Assert.Equal("baseline.drift.return_calculation_overflow", Assert.Single(forecast.Diagnostics).Code);
        });
    }

    [Fact]
    public async Task ForecastAsync_ReportsNonpositiveGrowthFactorAsNumericalFailure()
    {
        ForecastModelRequest request = CreateRequest(
            [decimal.MaxValue, 0.0000000000000000000000000001m],
            [new(2025, 1, 7), new(2025, 1, 8)],
            [1],
            [new(2025, 1, 9)]);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        ForecastHorizonResult forecast = Assert.Single(result.Forecasts);
        Assert.Equal(ForecastStatus.NumericalFailure, forecast.Status);
        Assert.Null(forecast.PredictedAdjustedClose);
        Assert.Equal("baseline.drift.nonpositive_growth_factor", Assert.Single(forecast.Diagnostics).Code);
    }

    [Fact]
    public async Task ForecastAsync_PreservesSuccessfulShortHorizonWhenLongHorizonOverflows()
    {
        ForecastModelRequest request = CreateRequest(
            [0.5m, 1m],
            [new(2025, 1, 7), new(2025, 1, 8)],
            [1, 200],
            [new(2025, 1, 9), new(2026, 1, 8)]);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        Assert.Equal(ForecastStatus.Success, result.Forecasts[0].Status);
        Assert.Equal(2m, result.Forecasts[0].PredictedAdjustedClose);
        Assert.Equal(ForecastStatus.NumericalFailure, result.Forecasts[1].Status);
        Assert.Null(result.Forecasts[1].PredictedAdjustedClose);
        Assert.Equal("baseline.drift.compounding_overflow", Assert.Single(result.Forecasts[1].Diagnostics).Code);
    }

    [Fact]
    public void Identity_UsesStableBaselineIdentifierAndVersion()
    {
        HistoricalDriftForecastModel secondModel = new();

        Assert.Equal("baseline.drift", model.Identity.ModelIdentifier);
        Assert.Equal("1.0", model.Identity.ModelVersion);
        Assert.Equal(model.Identity, secondModel.Identity);
    }

    [Fact]
    public async Task ForecastAsync_ReturnsResultValidForRequest()
    {
        ForecastModelRequest request = CreateRequest(
            [100m, 110m],
            [new(2025, 1, 7), new(2025, 1, 8)],
            [1, 2],
            [new(2025, 1, 9), new(2025, 1, 10)]);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        result.ValidateFor(request, model.Identity);
        Assert.Equal(request.Targets.Length, result.Forecasts.Length);
    }

    [Fact]
    public async Task ForecastAsync_PropagatesCancellation()
    {
        ForecastModelRequest request = CreateRequest(
            [100m, 110m],
            [new(2025, 1, 7), new(2025, 1, 8)],
            [1],
            [new(2025, 1, 9)]);
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await model.ForecastAsync(request, cancellation.Token));
    }

    [Fact]
    public async Task ForecastAsync_IsDeterministicAndIgnoresRandomSeed()
    {
        DateOnly[] sessions = [new(2025, 1, 6), new(2025, 1, 7), new(2025, 1, 8)];
        DateOnly[] targets = [new(2025, 1, 9), new(2025, 1, 10)];
        ForecastModelRequest firstRequest = CreateRequest([100m, 105m, 110.25m], sessions, [1, 3], targets, randomSeed: 1);
        ForecastModelRequest secondRequest = CreateRequest([100m, 105m, 110.25m], sessions, [1, 3], targets, randomSeed: 42);

        ForecastModelResult first = await model.ForecastAsync(firstRequest, CancellationToken.None);
        ForecastModelResult repeated = await model.ForecastAsync(firstRequest, CancellationToken.None);
        ForecastModelResult otherSeed = await model.ForecastAsync(secondRequest, CancellationToken.None);

        Assert.Equal(Project(first), Project(repeated));
        Assert.Equal(Project(first), Project(otherSeed));
    }

    [Fact]
    public async Task ForecastAsync_IsIndependentOfCurrentCulture()
    {
        ForecastModelRequest request = CreateRequest(
            [1000m, 1010m],
            [new(2025, 1, 7), new(2025, 1, 8)],
            [1, 2],
            [new(2025, 1, 9), new(2025, 1, 10)]);
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);
            Assert.Equal(new decimal?[] { 1020.1m, 1030.301m }, result.Forecasts.Select(forecast => forecast.PredictedAdjustedClose));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public async Task ForecastAsync_DoesNotUseFutureObservationsOutsideRequest()
    {
        ForecastModelRequest request = CreateRequest(
            [100m, 110m],
            [new(2025, 1, 7), new(2025, 1, 8)],
            [1],
            [new(2025, 1, 9)]);
        MarketBar futureObservation = CreateBar(new DateOnly(2025, 1, 9), 10_000m);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        Assert.Equal(10_000m, futureObservation.AdjustedClose);
        Assert.DoesNotContain(request.TrainingObservations, observation => observation.Bar.SessionDate == futureObservation.SessionDate);
        Assert.Equal(121m, Assert.Single(result.Forecasts).PredictedAdjustedClose);
    }

    private static ForecastModelRequest CreateRequest(
        decimal[] prices,
        DateOnly[] observationSessions,
        int[] horizons,
        DateOnly[] targetSessions,
        DateOnly[]? expectedTrainingSessions = null,
        bool includeSessionSequence = true,
        CanonicalJsonConfiguration? configuration = null,
        long? randomSeed = null)
    {
        ForecastTrainingObservation[] observations = observationSessions
            .Select((session, index) => new ForecastTrainingObservation(CreateBar(session, prices[index]), AvailabilityAt(session)))
            .ToArray();
        ForecastTarget[] targets = horizons
            .Select((horizon, index) => new ForecastTarget(new ForecastHorizon(horizon), targetSessions[index]))
            .ToArray();
        TrainingSessionSequence? sessionSequence = includeSessionSequence
            ? new TrainingSessionSequence(
                "test.exchange",
                "test-calendar-v1",
                expectedTrainingSessions ?? observationSessions)
            : null;
        DateOnly originSession = observationSessions[^1];
        return new ForecastModelRequest(
            Instrument,
            originSession,
            AvailabilityAt(originSession),
            observations,
            targets,
            configuration ?? CanonicalJsonConfiguration.Empty,
            randomSeed,
            sessionSequence);
    }

    private static MarketBar CreateBar(DateOnly session, decimal price)
    {
        DateTimeOffset availableAtUtc = AvailabilityAt(session);
        MarketDataProvenance provenance = new(
            "synthetic",
            availableAtUtc,
            PriceAdjustmentPolicy.Raw,
            dataAvailableAtUtc: availableAtUtc);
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
    }

    private static DateTimeOffset AvailabilityAt(DateOnly session) =>
        new(session.Year, session.Month, session.Day, 22, 0, 0, TimeSpan.Zero);

    private static object[] Project(ForecastModelResult result) =>
        result.Forecasts
            .Select(forecast => new object[]
            {
                forecast.Horizon.TradingDays,
                forecast.TargetSession,
                forecast.Status,
                forecast.PredictedAdjustedClose!
            })
            .SelectMany(fields => fields)
            .ToArray();
}
