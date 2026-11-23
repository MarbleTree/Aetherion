using Aetherion.Domain.Research;

namespace Aetherion.Research.Contracts;

public sealed record ResearchExperimentResult(
    string ExperimentName,
    DateOnly OriginDate,
    IReadOnlyList<ForecastPoint> Forecasts,
    string Notes);