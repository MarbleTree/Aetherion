using Aetherion.Domain.Research;
using Aetherion.Research.Contracts;

namespace Aetherion.Research;

/// <summary>
/// Provides a deterministic constant-price scaffold for wiring and offline verification.
/// It is not a validated forecasting model and must not be used to support performance claims.
/// </summary>
public sealed class ResearchExperimentRunner : IResearchExperimentRunner
{
    public Task<ResearchExperimentResult> RunAsync(ResearchExperimentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var originBar = request.TrainingBars[^1];
        decimal baselinePrediction = originBar.AdjustedClose
            ?? throw new InvalidOperationException("The A0.0 scaffold requires an adjusted close; raw close is not substituted.");
        ForecastPoint[] forecasts = request.Horizons
            .Select(horizon => new ForecastPoint(originBar.SessionDate, horizon, baselinePrediction))
            .ToArray();

        ResearchExperimentResult result = new(
            request.ExperimentName,
            originBar.SessionDate,
            forecasts,
            "A0.0 constant-price scaffold; not a validated forecasting model. Forecasting research is deferred.");

        return Task.FromResult(result);
    }
}