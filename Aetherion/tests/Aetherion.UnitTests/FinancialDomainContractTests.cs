using System.Collections.Generic;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;

namespace Aetherion.UnitTests;

public sealed class FinancialDomainContractTests
{
    private static readonly DateTimeOffset RetrievedAt = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset SnapshotCreatedAt = new(2026, 1, 10, 12, 5, 0, TimeSpan.Zero);

    [Fact]
    public void InstrumentCtor_NormalizesIdentifiersAndDefaultsToEquity()
    {
        var instrument = new Instrument(" asset:123 ", "spy", "xnas", "usd");

        Assert.Equal("asset:123", instrument.InstrumentId);
        Assert.Equal("SPY", instrument.Symbol);
        Assert.Equal("XNAS", instrument.Exchange);
        Assert.Equal("USD", instrument.Currency);
        Assert.Equal(AssetType.Equity, instrument.AssetType);
    }

    [Fact]
    public void InstrumentCtor_AcceptsEtfAssetType()
    {
        var instrument = NewInstrument(assetType: AssetType.Etf);

        Assert.Equal(AssetType.Etf, instrument.AssetType);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("")]
    public void InstrumentCtor_BlankStableIdIsRejected(string instrumentId)
    {
        Assert.Throws<ArgumentException>(() => new Instrument(instrumentId, "SPY", "XNAS", "USD"));
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("BAD TICKER")]
    [InlineData("BAD\tTICKER")]
    public void InstrumentCtor_InvalidSymbolIsRejected(string symbol)
    {
        Assert.Throws<ArgumentException>(() => new Instrument("asset:1", symbol, "XNAS", "USD"));
    }

    [Theory]
    [InlineData("NASDAQ MARKET", "USD")]
    [InlineData("XNAS", "US D")]
    public void InstrumentCtor_InvalidExchangeOrCurrencyIdentifierIsRejected(string exchange, string currency)
    {
        Assert.Throws<ArgumentException>(() => new Instrument("asset:1", "SPY", exchange, currency));
    }

    [Fact]
    public void InstrumentIdentity_IsStableAcrossTickerChangesAndDistinctAcrossInstrumentsWithSameTicker()
    {
        var original = NewInstrument("asset:stable", "OLD", AssetType.Equity);
        var renamed = NewInstrument("asset:stable", "NEW", AssetType.Equity);
        var differentAsset = NewInstrument("asset:other", "NEW", AssetType.Equity);

        Assert.Equal(original, renamed);
        Assert.Equal(original.GetHashCode(), renamed.GetHashCode());
        Assert.NotEqual(original, differentAsset);
    }

    [Fact]
    public void InstrumentCtor_UndefinedAssetTypeIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Instrument("asset:1", "SPY", "XNAS", "USD", (AssetType)99));
    }

    [Fact]
    public void MarketBarCtor_AcceptsValidRawOhlcvAndMissingAdjustedClose()
    {
        var instrument = NewInstrument();
        var bar = new MarketBar(instrument, new DateOnly(2026, 1, 5), 10m, 12m, 9m, 11m, 0.125m);

        Assert.Equal(11m, bar.Close);
        Assert.Null(bar.AdjustedClose);
        Assert.Equal(0.125m, bar.Volume);
        Assert.Equal(PriceAdjustmentPolicy.Raw, bar.AdjustmentPolicy);
    }

    [Fact]
    public void MarketBarCtor_AcceptsAdjustedCloseOutsideRawOhlcRange()
    {
        var bar = NewBar(adjustedClose: 500m);

        Assert.Equal(500m, bar.AdjustedClose);
        Assert.Equal(PriceAdjustmentPolicy.SplitAdjusted, bar.AdjustmentPolicy);
    }

    [Fact]
    public void MarketBarCtor_RejectsDefaultSessionDate()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MarketBar(NewInstrument(), default, 10m, 12m, 9m, 11m, 10m));
    }

    [Fact]
    public void MarketBarCtor_RejectsHighBelowLow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MarketBar(NewInstrument(), new DateOnly(2026, 1, 5), 10m, 8m, 9m, 10m, 10m));
    }

    [Theory]
    [InlineData(8, 12, 9, 10)]
    [InlineData(10, 12, 9, 13)]
    public void MarketBarCtor_RejectsOpenOrCloseOutsideRawRange(decimal open, decimal high, decimal low, decimal close)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MarketBar(NewInstrument(), new DateOnly(2026, 1, 5), open, high, low, close, 10m));
    }

    [Fact]
    public void MarketBarCtor_RejectsNegativeVolume()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MarketBar(NewInstrument(), new DateOnly(2026, 1, 5), 10m, 12m, 9m, 11m, -0.01m));
    }

    [Theory]
    [InlineData(0, 12, 9, 11)]
    [InlineData(10, 0, 9, 11)]
    [InlineData(10, 12, 0, 11)]
    [InlineData(10, 12, 9, 0)]
    public void MarketBarCtor_RejectsNonPositiveRawOhlc(decimal open, decimal high, decimal low, decimal close)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MarketBar(NewInstrument(), new DateOnly(2026, 1, 5), open, high, low, close, 10m));
    }

    [Fact]
    public void MarketBarCtor_RejectsNonPositiveAdjustedClose()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MarketBar(
            NewInstrument(), new DateOnly(2026, 1, 5), 10m, 12m, 9m, 11m, 0m, 100m, PriceAdjustmentPolicy.SplitAdjusted));
    }

    [Fact]
    public void MarketBarCtor_RejectsRawPolicyWhenAdjustedCloseDiffersFromClose()
    {
        Assert.Throws<ArgumentException>(() => new MarketBar(
            NewInstrument(), new DateOnly(2026, 1, 5), 10m, 12m, 9m, 11m, 10m, 100m, PriceAdjustmentPolicy.Raw));
    }

    [Fact]
    public void MarketBarCtor_RejectsAdjustmentPolicyWithoutAdjustedClose()
    {
        Assert.Throws<ArgumentException>(() => new MarketBar(
            NewInstrument(), new DateOnly(2026, 1, 5), 10m, 12m, 9m, 11m, null, 100m, PriceAdjustmentPolicy.SplitAdjusted));
    }

    [Fact]
    public void MarketBarCtor_RejectsUndefinedAdjustmentPolicy()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MarketBar(
            NewInstrument(), new DateOnly(2026, 1, 5), 10m, 12m, 9m, 11m, null, 100m, (PriceAdjustmentPolicy)99));
    }

    [Fact]
    public void MarketBarCtor_RejectsAdjustmentPolicyThatConflictsWithProvenance()
    {
        MarketDataProvenance provenance = NewProvenance(PriceAdjustmentPolicy.Raw);

        Assert.Throws<ArgumentException>(() => new MarketBar(
            NewInstrument(), new DateOnly(2026, 1, 5), 10m, 12m, 9m, 11m, 10m, 100m, PriceAdjustmentPolicy.SplitAdjusted, provenance));
    }

    [Fact]
    public void MarketBarCtor_RequiresDescriptionForProviderDefinedAdjustment()
    {
        MarketDataProvenance provenance = NewProvenance(
            PriceAdjustmentPolicy.ProviderDefined,
            providerAdjustmentDescription: "vendor-specific adjustment");

        var bar = new MarketBar(
            NewInstrument(), new DateOnly(2026, 1, 5), 10m, 12m, 9m, 11m, 10m, 100m, PriceAdjustmentPolicy.ProviderDefined, provenance);

        Assert.Equal(PriceAdjustmentPolicy.ProviderDefined, bar.AdjustmentPolicy);
        Assert.Throws<ArgumentException>(() => new MarketBar(
            NewInstrument(), new DateOnly(2026, 1, 5), 10m, 12m, 9m, 11m, 10m, 100m, PriceAdjustmentPolicy.ProviderDefined));
    }

    [Fact]
    public void MarketDataProvenanceCtor_PreservesUtcRetrievalAvailabilityAndRevisionSeparately()
    {
        DateTimeOffset availableAt = new(2026, 1, 9, 21, 0, 0, TimeSpan.Zero);
        MarketDataProvenance provenance = NewProvenance(
            PriceAdjustmentPolicy.SplitAdjusted,
            availableAt: availableAt,
            datasetId: "daily-bars",
            revisionId: "revision-7");

        Assert.Equal(RetrievedAt, provenance.RetrievedAtUtc);
        Assert.Equal(availableAt, provenance.DataAvailableAtUtc);
        Assert.NotEqual(provenance.RetrievedAtUtc, provenance.DataAvailableAtUtc);
        Assert.Equal("daily-bars", provenance.DatasetId);
        Assert.Equal("revision-7", provenance.ProviderRevisionId);
    }

    [Fact]
    public void MarketDataProvenanceCtor_AllowsUnknownHistoricalAvailability()
    {
        MarketDataProvenance provenance = NewProvenance(PriceAdjustmentPolicy.Raw);

        Assert.Null(provenance.DataAvailableAtUtc);
    }

    [Fact]
    public void MarketDataProvenanceCtor_PreservesUnknownRetrievalOnlyWithExplicitRetrospectiveOptIn()
    {
        Assert.Throws<ArgumentNullException>(() => new MarketDataProvenance(
            "source-a",
            null,
            PriceAdjustmentPolicy.Raw));

        MarketDataProvenance provenance = new(
            "source-a",
            null,
            PriceAdjustmentPolicy.Raw,
            allowUnknownRetrievedAtForRetrospectiveResearch: true);

        Assert.Null(provenance.RetrievedAtUtc);
        Assert.Throws<InvalidOperationException>(() => provenance.RequireRetrievedAtUtc());
    }

    [Fact]
    public void MarketDataProvenanceCtor_RejectsNonUtcTimestamps()
    {
        DateTimeOffset nonUtc = new(2026, 1, 10, 12, 0, 0, TimeSpan.FromHours(-8));

        Assert.Throws<ArgumentException>(() => new MarketDataProvenance("source-a", nonUtc, PriceAdjustmentPolicy.Raw));
        Assert.Throws<ArgumentException>(() => new MarketDataProvenance(
            "source-a", RetrievedAt, PriceAdjustmentPolicy.Raw, dataAvailableAtUtc: nonUtc));
        Assert.Throws<ArgumentException>(() => new MarketDataProvenance("source-a", default(DateTimeOffset), PriceAdjustmentPolicy.Raw));
    }

    [Fact]
    public void MarketDataProvenanceCtor_RequiresProviderDefinedAdjustmentDescription()
    {
        Assert.Throws<ArgumentException>(() => NewProvenance(PriceAdjustmentPolicy.ProviderDefined));
    }

    [Fact]
    public void MarketDataSnapshotCtor_CopiesOrderedBarsAndComputesCoverage()
    {
        var instrument = NewInstrument();
        List<MarketBar> input =
        [
            NewBar(instrument, new DateOnly(2026, 1, 5)),
            NewBar(instrument, new DateOnly(2026, 1, 6)),
        ];

        MarketDataSnapshot snapshot = NewSnapshot(instrument, input);
        input.Clear();

        Assert.Equal(2, snapshot.Bars.Length);
        Assert.Equal(new DateOnly(2026, 1, 5), snapshot.CoverageStartDate);
        Assert.Equal(new DateOnly(2026, 1, 6), snapshot.CoverageEndDate);
        Assert.Equal("dataset-v1", snapshot.DatasetVersion);
        Assert.Equal(PriceAdjustmentPolicy.SplitAdjusted, snapshot.AdjustmentPolicy);
    }

    [Fact]
    public void MarketDataSnapshotBars_CannotBeMutatedThroughCollectionInterface()
    {
        MarketDataSnapshot snapshot = NewSnapshot(NewInstrument(), [NewBar()]);
        IList<MarketBar> exposedBars = snapshot.Bars;

        Assert.Throws<NotSupportedException>(() => exposedBars[0] = NewBar(sessionDate: new DateOnly(2026, 1, 7)));
    }

    [Fact]
    public void MarketDataSnapshotCtor_RejectsEmptyBars()
    {
        Assert.Throws<ArgumentException>(() => NewSnapshot(NewInstrument(), []));
    }

    [Fact]
    public void MarketDataSnapshotCtor_RejectsDuplicateAndOutOfOrderSessions()
    {
        var instrument = NewInstrument();
        DateOnly firstDate = new(2026, 1, 5);

        Assert.Throws<ArgumentException>(() => NewSnapshot(instrument, [NewBar(instrument, firstDate), NewBar(instrument, firstDate)]));
        Assert.Throws<ArgumentException>(() => NewSnapshot(instrument, [NewBar(instrument, new DateOnly(2026, 1, 6)), NewBar(instrument, firstDate)]));
    }

    [Fact]
    public void MarketDataSnapshotCtor_RejectsBarsForDifferentInstrumentIdentity()
    {
        Assert.Throws<ArgumentException>(() => NewSnapshot(
            NewInstrument("asset:a"),
            [NewBar(NewInstrument("asset:b"))]));
    }

    [Fact]
    public void MarketDataSnapshotCtor_AllowsTickerChangesForSameInstrumentIdentity()
    {
        var originalTicker = NewInstrument("asset:stable", "OLD");
        var currentTicker = NewInstrument("asset:stable", "NEW");

        MarketDataSnapshot snapshot = NewSnapshot(
            currentTicker,
            [NewBar(originalTicker, new DateOnly(2026, 1, 5)), NewBar(currentTicker, new DateOnly(2026, 1, 6))]);

        Assert.Equal("OLD", snapshot.Bars[0].Instrument.Symbol);
        Assert.Equal("NEW", snapshot.Bars[1].Instrument.Symbol);
    }

    [Fact]
    public void MarketDataSnapshotCtor_RejectsMixedAdjustmentSemantics()
    {
        var instrument = NewInstrument();
        MarketBar rawBar = new(instrument, new DateOnly(2026, 1, 6), 10m, 12m, 9m, 11m, 100m);

        Assert.Throws<ArgumentException>(() => NewSnapshot(instrument, [NewBar(instrument), rawBar]));
    }

    [Fact]
    public void MarketDataSnapshotCtor_RejectsConflictingProviderDefinedAdjustmentDescriptions()
    {
        var instrument = NewInstrument();
        MarketDataProvenance barProvenance = NewProvenance(
            PriceAdjustmentPolicy.ProviderDefined,
            providerAdjustmentDescription: "policy-a");
        MarketDataProvenance snapshotProvenance = NewProvenance(
            PriceAdjustmentPolicy.ProviderDefined,
            providerAdjustmentDescription: "policy-b");
        MarketBar bar = new(
            instrument,
            new DateOnly(2026, 1, 5),
            99m,
            102m,
            98m,
            100m,
            101m,
            1000m,
            PriceAdjustmentPolicy.ProviderDefined,
            barProvenance);

        Assert.Throws<ArgumentException>(() => NewSnapshot(instrument, [bar], snapshotProvenance));
    }

    [Fact]
    public void MarketDataSnapshotCtor_RejectsNonUtcCreationTimestamp()
    {
        Assert.Throws<ArgumentException>(() => new MarketDataSnapshot(
            "snapshot-1",
            NewInstrument(),
            [NewBar()],
            NewProvenance(PriceAdjustmentPolicy.SplitAdjusted),
            new DateTimeOffset(2026, 1, 10, 12, 0, 0, TimeSpan.FromHours(-8)),
            "dataset-v1"));
    }

    [Fact]
    public void MarketDataSnapshot_GetAvailabilityStatus_HandlesBeforeEqualAfterAndUnknown()
    {
        var instrument = NewInstrument();
        DateTimeOffset cutoff = new(2026, 1, 8, 20, 0, 0, TimeSpan.Zero);
        MarketDataSnapshot snapshot = NewSnapshot(instrument,
        [
            NewBar(instrument, new DateOnly(2026, 1, 5), NewProvenance(PriceAdjustmentPolicy.SplitAdjusted, availableAt: cutoff.AddTicks(-1))),
            NewBar(instrument, new DateOnly(2026, 1, 6), NewProvenance(PriceAdjustmentPolicy.SplitAdjusted, availableAt: cutoff)),
            NewBar(instrument, new DateOnly(2026, 1, 7), NewProvenance(PriceAdjustmentPolicy.SplitAdjusted, availableAt: cutoff.AddTicks(1))),
            NewBar(instrument, new DateOnly(2026, 1, 8), NewProvenance(PriceAdjustmentPolicy.SplitAdjusted)),
        ]);

        Assert.Equal(DataAvailabilityStatus.Available, snapshot.GetAvailabilityStatus(new DateOnly(2026, 1, 5), cutoff));
        Assert.Equal(DataAvailabilityStatus.Available, snapshot.GetAvailabilityStatus(new DateOnly(2026, 1, 6), cutoff));
        Assert.Equal(DataAvailabilityStatus.NotAvailable, snapshot.GetAvailabilityStatus(new DateOnly(2026, 1, 7), cutoff));
        Assert.Equal(DataAvailabilityStatus.Unknown, snapshot.GetAvailabilityStatus(new DateOnly(2026, 1, 8), cutoff));
        Assert.Equal(2, snapshot.GetBarsAvailableAt(cutoff).Length);
    }

    [Fact]
    public void MarketDataSnapshot_GetAvailabilityStatus_UsesSnapshotProvenanceOnlyAsExplicitDefault()
    {
        DateTimeOffset availableAt = new(2026, 1, 8, 20, 0, 0, TimeSpan.Zero);
        MarketDataProvenance snapshotProvenance = NewProvenance(PriceAdjustmentPolicy.SplitAdjusted, availableAt: availableAt);
        var instrument = NewInstrument();
        MarketDataSnapshot snapshot = NewSnapshot(instrument,
        [
            NewBar(instrument, new DateOnly(2026, 1, 5)),
            NewBar(instrument, new DateOnly(2026, 1, 6), NewProvenance(PriceAdjustmentPolicy.SplitAdjusted)),
        ], snapshotProvenance);

        Assert.Equal(
            DataAvailabilityStatus.Available,
            snapshot.GetAvailabilityStatus(new DateOnly(2026, 1, 5), availableAt));
        Assert.Equal(
            DataAvailabilityStatus.Unknown,
            snapshot.GetAvailabilityStatus(new DateOnly(2026, 1, 6), availableAt));
    }

    [Fact]
    public void MarketDataSnapshot_GetAvailabilityStatus_RejectsNonUtcCutoff()
    {
        MarketDataSnapshot snapshot = NewSnapshot(NewInstrument(), [NewBar()]);
        DateTimeOffset nonUtc = new(2026, 1, 8, 12, 0, 0, TimeSpan.FromHours(-8));

        Assert.Throws<ArgumentException>(() => snapshot.GetAvailabilityStatus(new DateOnly(2026, 1, 5), nonUtc));
    }

    [Fact]
    public void MarketDataSnapshot_PreservesHistoricalRevisionsAsSeparateVersions()
    {
        var instrument = NewInstrument();
        DateOnly sessionDate = new(2026, 1, 5);
        DateTimeOffset originalAvailability = new(2026, 1, 6, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset revisionAvailability = new(2026, 1, 9, 12, 0, 0, TimeSpan.Zero);
        MarketDataSnapshot original = NewSnapshot(
            instrument,
            [NewBar(instrument, sessionDate, NewProvenance(PriceAdjustmentPolicy.SplitAdjusted, availableAt: originalAvailability, revisionId: "rev-1"))],
            snapshotId: "snapshot-rev-1",
            datasetVersion: "dataset-rev-1");
        MarketDataSnapshot revised = NewSnapshot(
            instrument,
            [NewBar(instrument, sessionDate, NewProvenance(PriceAdjustmentPolicy.SplitAdjusted, availableAt: revisionAvailability, revisionId: "rev-2"))],
            snapshotId: "snapshot-rev-2",
            datasetVersion: "dataset-rev-2");

        Assert.Equal("rev-1", original.Bars[0].Provenance!.ProviderRevisionId);
        Assert.Equal("rev-2", revised.Bars[0].Provenance!.ProviderRevisionId);
        Assert.Equal(DataAvailabilityStatus.Available, original.GetAvailabilityStatus(sessionDate, originalAvailability));
        Assert.Equal(DataAvailabilityStatus.NotAvailable, revised.GetAvailabilityStatus(sessionDate, originalAvailability));
    }

    [Fact]
    public void MarketDataSnapshot_SessionOutsideSnapshotIsRejected()
    {
        MarketDataSnapshot snapshot = NewSnapshot(NewInstrument(), [NewBar()]);

        Assert.Throws<ArgumentOutOfRangeException>(() => snapshot.GetAvailabilityStatus(new DateOnly(2026, 1, 6), RetrievedAt));
    }

    private static Instrument NewInstrument(
        string instrumentId = "asset:spy",
        string symbol = "SPY",
        AssetType assetType = AssetType.Etf)
    {
        return new Instrument(instrumentId, symbol, "XNAS", "USD", assetType);
    }

    private static MarketBar NewBar(
        Instrument? instrument = null,
        DateOnly? sessionDate = null,
        MarketDataProvenance? provenance = null,
        decimal adjustedClose = 101m)
    {
        return new MarketBar(
            instrument ?? NewInstrument(),
            sessionDate ?? new DateOnly(2026, 1, 5),
            99m,
            102m,
            98m,
            100m,
            adjustedClose,
            1000m,
            PriceAdjustmentPolicy.SplitAdjusted,
            provenance);
    }

    private static MarketDataProvenance NewProvenance(
        PriceAdjustmentPolicy adjustmentPolicy,
        DateTimeOffset? availableAt = null,
        string? datasetId = null,
        string? revisionId = null,
        string? providerAdjustmentDescription = null)
    {
        return new MarketDataProvenance(
            "provider-a",
            RetrievedAt,
            adjustmentPolicy,
            availableAt,
            datasetId,
            revisionId,
            providerAdjustmentDescription);
    }

    private static MarketDataSnapshot NewSnapshot(
        Instrument instrument,
        IEnumerable<MarketBar> bars,
        MarketDataProvenance? provenance = null,
        string snapshotId = "snapshot-1",
        string datasetVersion = "dataset-v1")
    {
        return new MarketDataSnapshot(
            snapshotId,
            instrument,
            bars,
            provenance ?? NewProvenance(PriceAdjustmentPolicy.SplitAdjusted),
            SnapshotCreatedAt,
            datasetVersion);
    }
}