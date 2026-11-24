using System.Globalization;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Models;

namespace Aetherion.ResearchTests;

public sealed class NaiveForecastModelTests
{
    private static readonly Instrument Instrument = new("US:NYSE:TEST", "TEST", "NYSE", "USD");
    private readonly NaiveForecastModel model = new();

    [Fact]
    public async Task ForecastAsync_ForecastsOneSessionUsingOriginAdjustedClose()
    {
        ForecastModelRequest request = CreateRequest([99m, 101.25m], [1], [new DateOnly(2025, 1, 9)]);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        ForecastHorizonResult forecast = Assert.Single(result.Forecasts);
        Assert.Equal(ForecastStatus.Success, forecast.Status);
        Assert.Equal(101.25m, forecast.PredictedAdjustedClose);
        Assert.Equal(new DateOnly(2025, 1, 9), forecast.TargetSession);
    }

    [Fact]
    public async Task ForecastAsync_PreservesTargetsForHorizonsOneTwoThreeAndFive()
    {
        DateOnly[] targets = [new(2025, 1, 9), new(2025, 1, 10), new(2025, 1, 13), new(2025, 1, 16)];
        ForecastModelRequest request = CreateRequest([80m, 103.75m], [1, 2, 3, 5], targets);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        Assert.Equal(new[] { 1, 2, 3, 5 }, result.Forecasts.Select(forecast => forecast.Horizon.TradingDays));
        Assert.Equal(targets, result.Forecasts.Select(forecast => forecast.TargetSession));
        Assert.All(result.Forecasts, forecast =>
        {
            Assert.Equal(ForecastStatus.Success, forecast.Status);
            Assert.Equal(103.75m, forecast.PredictedAdjustedClose);
        });
    }

    [Fact]
    public async Task ForecastAsync_UsesEachRequestOriginPrice()
    {
        ForecastModelRequest firstRequest = CreateRequest([80m, 87m], [1], [new DateOnly(2025, 1, 9)]);
        ForecastModelRequest secondRequest = CreateRequest([80m, 95m], [1], [new DateOnly(2025, 1, 9)]);

        ForecastModelResult first = await model.ForecastAsync(firstRequest, CancellationToken.None);
        ForecastModelResult second = await model.ForecastAsync(secondRequest, CancellationToken.None);

        Assert.Equal(87m, Assert.Single(first.Forecasts).PredictedAdjustedClose);
        Assert.Equal(95m, Assert.Single(second.Forecasts).PredictedAdjustedClose);
    }

    [Fact]
    public async Task ForecastAsync_DoesNotUseFutureObservationOutsideRequest()
    {
        ForecastModelRequest request = CreateRequest([100m, 120m], [1], [new DateOnly(2025, 1, 9)]);
        MarketBar futureObservation = CreateBar(new DateOnly(2025, 1, 9), 1_000_000m);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        Assert.Equal(1_000_000m, futureObservation.AdjustedClose);
        Assert.DoesNotContain(request.TrainingObservations, observation => observation.Bar.SessionDate == futureObservation.SessionDate);
        Assert.Equal(120m, Assert.Single(result.Forecasts).PredictedAdjustedClose);
    }

    [Fact]
    public async Task ForecastAsync_RejectsUnsupportedModelConfiguration()
    {
        ForecastModelRequest request = CreateRequest(
            [100m, 101m],
            [1],
            [new DateOnly(2025, 1, 9)],
            new CanonicalJsonConfiguration("{\"unexpected\":1}"));

        await Assert.ThrowsAsync<ArgumentException>(async () => await model.ForecastAsync(request, CancellationToken.None));
    }

    [Fact]
    public void Identity_UsesStableBaselineIdentifierAndVersion()
    {
        NaiveForecastModel secondModel = new();

        Assert.Equal("baseline.naive", model.Identity.ModelIdentifier);
        Assert.Equal("1.0", model.Identity.ModelVersion);
        Assert.Equal(model.Identity, secondModel.Identity);
    }

    [Fact]
    public async Task ForecastAsync_ReturnsResultValidForRequest()
    {
        ForecastModelRequest request = CreateRequest([100m, 105m], [1, 3], [new DateOnly(2025, 1, 9), new DateOnly(2025, 1, 13)]);

        ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);

        result.ValidateFor(request, model.Identity);
        Assert.Equal(Instrument.InstrumentId, result.InstrumentId);
        Assert.Equal(request.OriginSession, result.OriginSession);
        Assert.Equal(request.OriginInformationCutoffUtc, result.OriginInformationCutoffUtc);
    }

    [Fact]
    public async Task ForecastAsync_PropagatesCancellation()
    {
        ForecastModelRequest request = CreateRequest([100m, 105m], [1], [new DateOnly(2025, 1, 9)]);
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await model.ForecastAsync(request, cancellation.Token));
    }

    [Fact]
    public async Task ForecastAsync_IsDeterministicAndIgnoresRandomSeed()
    {
        DateOnly[] targets = [new(2025, 1, 9), new(2025, 1, 10), new(2025, 1, 13)];
        ForecastModelRequest firstRequest = CreateRequest([98m, 100.25m], [1, 2, 3], targets, randomSeed: 11);
        ForecastModelRequest secondRequest = CreateRequest([98m, 100.25m], [1, 2, 3], targets, randomSeed: 987654321);

        ForecastModelResult first = await model.ForecastAsync(firstRequest, CancellationToken.None);
        ForecastModelResult repeated = await model.ForecastAsync(firstRequest, CancellationToken.None);
        ForecastModelResult otherSeed = await model.ForecastAsync(secondRequest, CancellationToken.None);

        Assert.Equal(Project(first), Project(repeated));
        Assert.Equal(Project(first), Project(otherSeed));
    }

    [Fact]
    public async Task ForecastAsync_IsIndependentOfCurrentCulture()
    {
        ForecastModelRequest request = CreateRequest([100m, 1234.56m], [1, 5], [new DateOnly(2025, 1, 9), new DateOnly(2025, 1, 16)]);
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);
            Assert.All(result.Forecasts, forecast => Assert.Equal(1234.56m, forecast.PredictedAdjustedClose));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    private static ForecastModelRequest CreateRequest(
        decimal[] prices,
        int[] horizons,
        DateOnly[] targetSessions,
        CanonicalJsonConfiguration? configuration = null,
        long? randomSeed = null)
    {
        DateOnly[] sessions = Enumerable.Range(0, prices.Length)
            .Select(index => new DateOnly(2025, 1, 6).AddDays(index))
            .ToArray();
        ForecastTrainingObservation[] observations = sessions
            .Select((session, index) => new ForecastTrainingObservation(CreateBar(session, prices[index]), AvailabilityAt(session)))
            .ToArray();
        ForecastTarget[] targets = horizons
            .Select((horizon, index) => new ForecastTarget(new ForecastHorizon(horizon), targetSessions[index]))
            .ToArray();
        return new ForecastModelRequest(
            Instrument,
            sessions[^1],
            AvailabilityAt(sessions[^1]),
            observations,
            targets,
            configuration ?? CanonicalJsonConfiguration.Empty,
            randomSeed);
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
