using Aetherion.Domain.Research;
using Aetherion.Research.Contracts;

namespace Aetherion.Research;

public sealed class ResearchExperimentRunner : IResearchExperimentRunner
{
    public Task<ResearchExperimentResult> RunAsync(ResearchExperimentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var originBar = request.TrainingBars[^1];
        decimal baselinePrediction = originBar.AdjustedClose;
        ForecastPoint[] forecasts = request.Horizons
            .Select(horizon => new ForecastPoint(originBar.SessionDate, horizon, baselinePrediction))
            .ToArray();

        ResearchExperimentResult result = new(
            request.ExperimentName,
            originBar.SessionDate,
            forecasts,
            "A0.0 deterministic baseline scaffold. Forecasting model implementation is deferred.");

        return Task.FromResult(result);
    }
}