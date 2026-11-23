using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Contracts;
using Aetherion.MarketData.Validation;

namespace Aetherion.MarketData.Fixtures;

public sealed record CsvFixtureLoadOptions(
    Instrument Instrument,
    MarketDataProvenance SnapshotProvenance,
    ITradingCalendar Calendar,
    string SnapshotId,
    DateTimeOffset SnapshotCreatedAtUtc,
    string DatasetVersion,
    MarketDataValidationOptions? ValidationOptions = null);