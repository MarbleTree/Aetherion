using System.Collections.Immutable;

namespace Aetherion.MarketData.Validation;

public sealed class MarketDataValidationResult
{
    public MarketDataValidationResult(IEnumerable<MarketDataDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        Diagnostics = diagnostics
            .OrderBy(diagnostic => diagnostic.SessionDate ?? DateOnly.MinValue)
            .ThenBy(diagnostic => diagnostic.RowNumber ?? 0)
            .ThenBy(diagnostic => diagnostic.Code, StringComparer.Ordinal)
            .ThenBy(diagnostic => diagnostic.Message, StringComparer.Ordinal)
            .ToImmutableArray();
    }

    public ImmutableArray<MarketDataDiagnostic> Diagnostics { get; }

    public bool HasErrors => Diagnostics.Any(diagnostic => diagnostic.Severity == MarketDataDiagnosticSeverity.Error);
}