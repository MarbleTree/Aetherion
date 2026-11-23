using Aetherion.Domain.Entities;

namespace Aetherion.MarketData.Contracts;

public sealed record MarketDataSnapshot
{
    public MarketDataSnapshot(
        string snapshotId,
        Instrument instrument,
        IReadOnlyList<MarketBar> bars,
        string provider,
        DateTimeOffset retrievedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(snapshotId))
        {
            throw new ArgumentException("Snapshot identifier is required.", nameof(snapshotId));
        }

        if (string.IsNullOrWhiteSpace(provider))
        {
            throw new ArgumentException("Provider is required.", nameof(provider));
        }

        ArgumentNullException.ThrowIfNull(instrument);
        ArgumentNullException.ThrowIfNull(bars);

        SnapshotId = snapshotId.Trim();
        Instrument = instrument;
        Bars = bars;
        Provider = provider.Trim();
        RetrievedAtUtc = retrievedAtUtc;
    }

    public string SnapshotId { get; }

    public Instrument Instrument { get; }

    public IReadOnlyList<MarketBar> Bars { get; }

    public string Provider { get; }

    public DateTimeOffset RetrievedAtUtc { get; }
}