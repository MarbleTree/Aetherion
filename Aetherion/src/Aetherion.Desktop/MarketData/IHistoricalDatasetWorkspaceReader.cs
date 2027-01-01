using System.Collections.Immutable;
using Aetherion.Application.HistoricalData;

namespace Aetherion.Desktop.MarketData;

public interface IHistoricalDatasetWorkspaceReader
{
    Task<ImmutableArray<HistoricalDatasetStoredImport>> ListAsync(CancellationToken cancellationToken);

    Task<HistoricalDatasetStoredImport> GetAsync(string importId, CancellationToken cancellationToken);
}
