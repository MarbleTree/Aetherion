using Aetherion.Domain.Entities;

namespace Aetherion.MarketData.Contracts;

public interface IMarketDataSource
{
    Task<IReadOnlyList<MarketBar>> GetBarsAsync(
        Instrument instrument,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken);
}