using System.Collections.Immutable;
using Aetherion.Domain.MarketData;

namespace Aetherion.Application.Research;

public sealed record ValidationScenario(
    string Identifier,
    string Version,
    string Purpose,
    ImmutableSortedDictionary<string, string> Parameters,
    long? GeneratorSeed,
    WalkForwardRequest ForecastRequest,
    MarketDataSnapshot OutcomeSnapshot,
    DateOnly RegimeChangeSession,
    bool RequiresAnalyticalBaselineCheck);