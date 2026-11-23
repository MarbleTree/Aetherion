using Aetherion.Domain.Entities;
using Aetherion.Domain.Research;
using Aetherion.Research;
using Aetherion.Research.Contracts;

namespace Aetherion.ResearchTests;

public sealed class ResearchExperimentRunnerTests
{
    [Fact]
    public async Task RunAsync_ReturnsForecastsForEachRequestedHorizon()
    {
        var instrument = new Instrument("SPY.US", "SPY", "NYSEARCA", "USD");
        var bars = new[]
        {
            new MarketBar(instrument, new DateOnly(2026, 1, 5), 600m, 606m, 598m, 604m, 604m, 79_412_321),
            new MarketBar(instrument, new DateOnly(2026, 1, 6), 604m, 607m, 602m, 606m, 606m, 72_110_002),
        };

        var request = new ResearchExperimentRequest(
            "unit-test-experiment",
            instrument,
            bars,
            new[] { new ForecastHorizon(1), new ForecastHorizon(2), new ForecastHorizon(5) });

        var runner = new ResearchExperimentRunner();

        ResearchExperimentResult result = await runner.RunAsync(request, CancellationToken.None);

        Assert.Equal("unit-test-experiment", result.ExperimentName);
        Assert.Equal(new DateOnly(2026, 1, 6), result.OriginDate);
        Assert.Equal(3, result.Forecasts.Count);
        Assert.All(result.Forecasts, forecast => Assert.Equal(606m, forecast.PredictedAdjustedClose));
        Assert.Contains("not a validated forecasting model", result.Notes, StringComparison.Ordinal);
    }
}