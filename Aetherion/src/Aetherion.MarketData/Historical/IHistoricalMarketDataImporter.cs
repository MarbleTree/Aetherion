using Aetherion.MarketData.Contracts;

namespace Aetherion.MarketData.Historical;

public interface IHistoricalMarketDataImporter
{
    HistoricalDatasetImportResult Import(
        HistoricalDatasetImportSpecification specification,
        ITradingCalendar calendar,
        ReadOnlyMemory<byte> sourceContent,
        CancellationToken cancellationToken = default);
}
