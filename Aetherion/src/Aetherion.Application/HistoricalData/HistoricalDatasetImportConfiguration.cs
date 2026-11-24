using Aetherion.MarketData.Contracts;
using Aetherion.MarketData.Historical;

namespace Aetherion.Application.HistoricalData;

public sealed record HistoricalDatasetImportConfiguration(
    string SourceFilePath,
    string StorageDirectory,
    HistoricalDatasetImportSpecification Specification,
    ITradingCalendar Calendar);
