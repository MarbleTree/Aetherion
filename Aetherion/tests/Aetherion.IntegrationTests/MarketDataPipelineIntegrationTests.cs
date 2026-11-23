using System.Text;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Calendars;
using Aetherion.MarketData.Fixtures;

namespace Aetherion.IntegrationTests;

public sealed class MarketDataPipelineIntegrationTests
{
    [Fact]
    public async Task CsvFixture_LoadsValidatedBarsIntoImmutableSnapshot()
    {
        Instrument instrument = new("US:NYSE:PIPELINE", "PIPELINE", "NYSE", "USD");
        MarketDataProvenance provenance = new(
            "synthetic-source",
            new DateTimeOffset(2024, 1, 8, 22, 0, 0, TimeSpan.Zero),
            PriceAdjustmentPolicy.Raw,
            datasetId: "integration-fixture");
        string csv = $"{CsvMarketDataFixtureLoader.SchemaVersion}\n"
            + "SessionDate,Open,High,Low,Close,AdjustedClose,Volume,DataAvailableAtUtc,ProviderRevisionId\n"
            + "2024-01-05,100,102,99,101,101,1000,2024-01-05T22:00:00Z,rev-1\n"
            + "2024-01-08,101,103,100,102,102,1100,2024-01-08T22:00:00Z,rev-2";
        await using MemoryStream stream = new(Encoding.UTF8.GetBytes(csv));
        CsvFixtureLoadOptions options = new(
            instrument,
            provenance,
            new UsEquityTradingCalendar(instrument.Exchange),
            "integration-snapshot",
            new DateTimeOffset(2024, 1, 9, 0, 0, 0, TimeSpan.Zero),
            "v1");

        CsvFixtureLoadResult result = await new CsvMarketDataFixtureLoader().LoadAsync(stream, options);

        Assert.True(result.Succeeded);
        Assert.Equal(instrument, result.Snapshot!.Instrument);
        Assert.Equal("synthetic-source", result.Snapshot.Provenance.SourceId);
        Assert.Equal("integration-fixture", result.Snapshot.Provenance.DatasetId);
        Assert.Equal([new DateOnly(2024, 1, 5), new DateOnly(2024, 1, 8)], result.Snapshot.Bars.Select(bar => bar.SessionDate));
        Assert.Equal("rev-2", result.Snapshot.Bars[1].Provenance!.ProviderRevisionId);
    }

    [Theory]
    [InlineData("source-b", "dataset-a")]
    [InlineData("source-a", "dataset-b")]
    public void Snapshot_RejectsBarsWithConflictingSingleSourceIdentity(string barSource, string barDataset)
    {
        Instrument instrument = new("US:NYSE:CONSISTENCY", "CONSISTENCY", "NYSE", "USD");
        DateTimeOffset timestamp = new(2024, 1, 8, 22, 0, 0, TimeSpan.Zero);
        MarketDataProvenance snapshotProvenance = new(
            "source-a",
            timestamp,
            PriceAdjustmentPolicy.Raw,
            datasetId: "dataset-a");
        MarketDataProvenance barProvenance = new(
            barSource,
            timestamp,
            PriceAdjustmentPolicy.Raw,
            datasetId: barDataset);
        MarketBar bar = new(
            instrument,
            new DateOnly(2024, 1, 8),
            100m,
            102m,
            99m,
            101m,
            101m,
            1000m,
            PriceAdjustmentPolicy.Raw,
            barProvenance);

        Assert.Throws<ArgumentException>(() => new MarketDataSnapshot(
            "snapshot",
            instrument,
            [bar],
            snapshotProvenance,
            timestamp,
            "v1"));
    }
}