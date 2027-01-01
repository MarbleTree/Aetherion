using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Historical;

namespace Aetherion.Desktop.MarketData;

public sealed record HistoricalDatasetListItem(
    string ImportId,
    string DatasetIdentifier,
    string SourceIdentifier,
    Instrument Instrument,
    string SourceSha256,
    string ResearchFingerprint,
    int ObservationCount,
    DateOnly? FirstObservationDate,
    DateOnly? LastObservationDate,
    PriceAdjustmentPolicy PriceAdjustmentPolicy,
    HistoricalResearchReadinessStatus ReadinessStatus)
{
    public string InstrumentText => $"{Instrument.Symbol} ({Instrument.InstrumentId})";
}
