using System.Collections.Immutable;
using Aetherion.Domain.Entities;

namespace Aetherion.Domain.MarketData;

public sealed class MarketDataSnapshot
{
    public MarketDataSnapshot(
        string snapshotId,
        Instrument instrument,
        IEnumerable<MarketBar> bars,
        MarketDataProvenance provenance,
        DateTimeOffset createdAtUtc,
        string datasetVersion)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        ArgumentNullException.ThrowIfNull(bars);
        ArgumentNullException.ThrowIfNull(provenance);
        MarketDataProvenance.ValidateUtc(createdAtUtc, nameof(createdAtUtc));
        string normalizedSnapshotId = NormalizeRequiredText(snapshotId, nameof(snapshotId));
        string normalizedDatasetVersion = NormalizeRequiredText(datasetVersion, nameof(datasetVersion));

        ImmutableArray<MarketBar>.Builder copiedBars = ImmutableArray.CreateBuilder<MarketBar>();
        DateOnly? previousSessionDate = null;
        foreach (MarketBar? bar in bars)
        {
            ArgumentNullException.ThrowIfNull(bar);
            if (!instrument.Equals(bar.Instrument))
            {
                throw new ArgumentException("Every bar must belong to the snapshot instrument identity.", nameof(bars));
            }

            if (previousSessionDate.HasValue && bar.SessionDate <= previousSessionDate.Value)
            {
                throw new ArgumentException("Bars must have strictly increasing, unique session dates.", nameof(bars));
            }

            if (bar.AdjustmentPolicy != provenance.AdjustmentPolicy)
            {
                throw new ArgumentException("Every bar must use the snapshot adjustment policy.", nameof(bars));
            }

            if (bar.Provenance is not null
                && (!string.Equals(bar.Provenance.SourceId, provenance.SourceId, StringComparison.Ordinal)
                    || !string.Equals(bar.Provenance.DatasetId, provenance.DatasetId, StringComparison.Ordinal)
                    || !string.Equals(
                        bar.Provenance.ProviderAdjustmentDescription,
                        provenance.ProviderAdjustmentDescription,
                        StringComparison.Ordinal)))
            {
                throw new ArgumentException("Bar and snapshot source, dataset, and adjustment metadata must match.", nameof(bars));
            }

            copiedBars.Add(bar);
            previousSessionDate = bar.SessionDate;
        }

        if (copiedBars.Count == 0)
        {
            throw new ArgumentException("A market data snapshot must contain at least one bar.", nameof(bars));
        }

        SnapshotId = normalizedSnapshotId;
        Instrument = instrument;
        Bars = copiedBars.ToImmutable();
        Provenance = provenance;
        CreatedAtUtc = createdAtUtc;
        DatasetVersion = normalizedDatasetVersion;
    }

    public string SnapshotId { get; }

    public Instrument Instrument { get; }

    public ImmutableArray<MarketBar> Bars { get; }

    public MarketDataProvenance Provenance { get; }

    public DateTimeOffset CreatedAtUtc { get; }

    public string DatasetVersion { get; }

    public PriceAdjustmentPolicy AdjustmentPolicy => Provenance.AdjustmentPolicy;

    public DateOnly CoverageStartDate => Bars[0].SessionDate;

    public DateOnly CoverageEndDate => Bars[^1].SessionDate;

    public DataAvailabilityStatus GetAvailabilityStatus(DateOnly sessionDate, DateTimeOffset cutoffUtc)
    {
        MarketDataProvenance.ValidateUtc(cutoffUtc, nameof(cutoffUtc));

        foreach (MarketBar bar in Bars)
        {
            if (bar.SessionDate == sessionDate)
            {
                return EvaluateAvailability(bar.Provenance ?? Provenance, cutoffUtc);
            }
        }

        throw new ArgumentOutOfRangeException(nameof(sessionDate), sessionDate, "Session date is not present in this snapshot.");
    }

    public ImmutableArray<MarketBar> GetBarsAvailableAt(DateTimeOffset cutoffUtc)
    {
        MarketDataProvenance.ValidateUtc(cutoffUtc, nameof(cutoffUtc));
        ImmutableArray<MarketBar>.Builder availableBars = ImmutableArray.CreateBuilder<MarketBar>();

        foreach (MarketBar bar in Bars)
        {
            if (EvaluateAvailability(bar.Provenance ?? Provenance, cutoffUtc) == DataAvailabilityStatus.Available)
            {
                availableBars.Add(bar);
            }
        }

        return availableBars.ToImmutable();
    }

    private static DataAvailabilityStatus EvaluateAvailability(MarketDataProvenance provenance, DateTimeOffset cutoffUtc)
    {
        if (!provenance.DataAvailableAtUtc.HasValue)
        {
            return DataAvailabilityStatus.Unknown;
        }

        return provenance.DataAvailableAtUtc.Value <= cutoffUtc
            ? DataAvailabilityStatus.Available
            : DataAvailabilityStatus.NotAvailable;
    }

    private static string NormalizeRequiredText(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Value is required.", parameterName);
        }

        string normalized = value.Trim();
        if (normalized.Any(char.IsControl))
        {
            throw new ArgumentException("Value must not contain control characters.", parameterName);
        }

        return normalized;
    }
}