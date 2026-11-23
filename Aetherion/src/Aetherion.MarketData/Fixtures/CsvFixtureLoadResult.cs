using System.Collections.Immutable;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Validation;

namespace Aetherion.MarketData.Fixtures;

public sealed class CsvFixtureLoadResult
{
    public CsvFixtureLoadResult(
        MarketDataSnapshot? snapshot,
        IEnumerable<MarketBar> candidateBars,
        IEnumerable<MarketDataDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(candidateBars);
        ArgumentNullException.ThrowIfNull(diagnostics);
        Snapshot = snapshot;
        CandidateBars = candidateBars.ToImmutableArray();
        Validation = new MarketDataValidationResult(diagnostics);
    }

    public MarketDataSnapshot? Snapshot { get; }

    public ImmutableArray<MarketBar> CandidateBars { get; }

    public MarketDataValidationResult Validation { get; }

    public bool Succeeded => Snapshot is not null && !Validation.HasErrors;
}