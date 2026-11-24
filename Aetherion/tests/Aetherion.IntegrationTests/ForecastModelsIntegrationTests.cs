using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Models;

namespace Aetherion.IntegrationTests;

public sealed class ForecastModelsIntegrationTests
{
    private static readonly Instrument Instrument = new("US:NYSE:TEST", "TEST", "NYSE", "USD");

    [Fact]
    public async Task BaselineModels_DispatchThroughInterfaceAndMatchRequestInEitherOrder()
    {
        ForecastModelRequest request = CreateRequest();
        IForecastModel[] models = [new NaiveForecastModel(), new HistoricalDriftForecastModel()];

        Dictionary<string, ForecastModelResult> forwardResults = await Run(models, request);
        Dictionary<string, ForecastModelResult> reverseResults = await Run(models.Reverse().ToArray(), request);

        Assert.Equal("baseline.naive", forwardResults["baseline.naive"].ModelIdentity.ModelIdentifier);
        Assert.Equal("baseline.drift", forwardResults["baseline.drift"].ModelIdentity.ModelIdentifier);
        Assert.Equal(Project(forwardResults["baseline.naive"]), Project(reverseResults["baseline.naive"]));
        Assert.Equal(Project(forwardResults["baseline.drift"]), Project(reverseResults["baseline.drift"]));
        foreach (IForecastModel model in models)
        {
            ForecastModelResult result = forwardResults[model.Identity.ModelIdentifier];
            result.ValidateFor(request, model.Identity);
            Assert.Equal(request.Targets.Length, result.Forecasts.Length);
            Assert.All(result.Forecasts, forecast => Assert.Equal(ForecastStatus.Success, forecast.Status));
        }

        Assert.Equal(110m, forwardResults["baseline.naive"].Forecasts[0].PredictedAdjustedClose);
        Assert.Equal(121m, forwardResults["baseline.drift"].Forecasts[0].PredictedAdjustedClose);
    }

    [Fact]
    public async Task BaselineModels_UseOnlySuppliedTrainingObservations()
    {
        ForecastModelRequest request = CreateRequest();
        MarketBar laterObservation = CreateBar(new DateOnly(2025, 1, 9), 10_000m);
        IForecastModel[] models = [new NaiveForecastModel(), new HistoricalDriftForecastModel()];

        Dictionary<string, ForecastModelResult> results = await Run(models, request);

        Assert.DoesNotContain(request.TrainingObservations, observation => observation.Bar.SessionDate == laterObservation.SessionDate);
        Assert.Equal(110m, results["baseline.naive"].Forecasts[0].PredictedAdjustedClose);
        Assert.Equal(121m, results["baseline.drift"].Forecasts[0].PredictedAdjustedClose);
    }

    private static async Task<Dictionary<string, ForecastModelResult>> Run(
        IEnumerable<IForecastModel> models,
        ForecastModelRequest request)
    {
        Dictionary<string, ForecastModelResult> results = new(StringComparer.Ordinal);
        foreach (IForecastModel model in models)
        {
            ForecastModelResult result = await model.ForecastAsync(request, CancellationToken.None);
            results.Add(model.Identity.ModelIdentifier, result);
        }

        return results;
    }

    private static ForecastModelRequest CreateRequest()
    {
        DateOnly[] sessions = [new(2025, 1, 7), new(2025, 1, 8)];
        ForecastTrainingObservation[] observations =
        [
            new(CreateBar(sessions[0], 100m), AvailabilityAt(sessions[0])),
            new(CreateBar(sessions[1], 110m), AvailabilityAt(sessions[1]))
        ];
        TrainingSessionSequence sessionSequence = new("test.exchange", "calendar-v1", sessions);
        ForecastTarget[] targets =
        [
            new(new ForecastHorizon(1), new DateOnly(2025, 1, 9)),
            new(new ForecastHorizon(2), new DateOnly(2025, 1, 10))
        ];
        return new ForecastModelRequest(
            Instrument,
            sessions[^1],
            AvailabilityAt(sessions[^1]),
            observations,
            targets,
            CanonicalJsonConfiguration.Empty,
            trainingSessionSequence: sessionSequence);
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
