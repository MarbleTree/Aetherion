using Aetherion.Domain.Entities;
using Aetherion.Domain.Research;

namespace Aetherion.Research.Contracts;

public sealed record ResearchExperimentRequest
{
    public ResearchExperimentRequest(
        string experimentName,
        Instrument instrument,
        IReadOnlyList<MarketBar> trainingBars,
        IReadOnlyList<ForecastHorizon> horizons)
    {
        if (string.IsNullOrWhiteSpace(experimentName))
        {
            throw new ArgumentException("Experiment name is required.", nameof(experimentName));
        }

        ArgumentNullException.ThrowIfNull(instrument);
        ArgumentNullException.ThrowIfNull(trainingBars);
        ArgumentNullException.ThrowIfNull(horizons);

        if (trainingBars.Count == 0)
        {
            throw new ArgumentException("At least one training bar is required.", nameof(trainingBars));
        }

        if (horizons.Count == 0)
        {
            throw new ArgumentException("At least one forecast horizon is required.", nameof(horizons));
        }

        ExperimentName = experimentName.Trim();
        Instrument = instrument;
        TrainingBars = trainingBars;
        Horizons = horizons;
    }

    public string ExperimentName { get; }

    public Instrument Instrument { get; }

    public IReadOnlyList<MarketBar> TrainingBars { get; }

    public IReadOnlyList<ForecastHorizon> Horizons { get; }
}