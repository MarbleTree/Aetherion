using Aetherion.Domain.MarketData;

namespace Aetherion.MarketData.Contracts;

public interface IDataSnapshotStore
{
    Task SaveAsync(MarketDataSnapshot snapshot, CancellationToken cancellationToken);

    Task<MarketDataSnapshot?> LoadAsync(string snapshotId, CancellationToken cancellationToken);
}