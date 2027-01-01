using System.Collections.Immutable;
using System.IO;
using Aetherion.Application.HistoricalData;

namespace Aetherion.Desktop.MarketData;

public sealed class HistoricalDatasetWorkspaceReader : IHistoricalDatasetWorkspaceReader
{
    private readonly HistoricalDatasetArtifactStore _store;

    public HistoricalDatasetWorkspaceReader(string storageRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageRoot);
        _store = new HistoricalDatasetArtifactStore(storageRoot);
    }

    public Task<ImmutableArray<HistoricalDatasetStoredImport>> ListAsync(CancellationToken cancellationToken) =>
        _store.ListAsync(cancellationToken);

    public Task<HistoricalDatasetStoredImport> GetAsync(string importId, CancellationToken cancellationToken) =>
        _store.GetAsync(importId, cancellationToken);

    public static string GetDefaultStorageRoot() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Aetherion",
            "MarketData");
}
