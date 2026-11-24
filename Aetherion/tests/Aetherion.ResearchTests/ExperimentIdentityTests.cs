using System.Globalization;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;

namespace Aetherion.ResearchTests;

public sealed class ExperimentIdentityTests
{
    [Fact]
    public void SnapshotFingerprint_ExcludesAssignedIdAndRetrievalTimes()
    {
        MarketDataSnapshot first = CreateSnapshot();
        MarketDataSnapshot second = CreateSnapshot(
            snapshotId: "different-id",
            retrievedAtUtc: new DateTimeOffset(2025, 2, 1, 15, 0, 0, TimeSpan.Zero),
            createdAtUtc: new DateTimeOffset(2025, 2, 2, 15, 0, 0, TimeSpan.Zero));

        Assert.Equal(MarketDataSnapshotFingerprinter.Compute(first), MarketDataSnapshotFingerprinter.Compute(second));
    }

    [Fact]
    public void SnapshotFingerprint_ChangesForResearchRelevantDataAndProvenance()
    {
        MarketDataSnapshot baseline = CreateSnapshot();
        SnapshotContentFingerprint baselineFingerprint = MarketDataSnapshotFingerprinter.Compute(baseline);
        MarketDataSnapshot adjustedSnapshot = CreateSnapshot(
            adjustmentPolicy: PriceAdjustmentPolicy.SplitAdjusted,
            adjustedClose: 101m);
        MarketDataSnapshot secondSession = CreateSnapshot(sessionDate: new DateOnly(2024, 1, 9));

        MarketDataSnapshot[] changedSnapshots =
        [
            CreateSnapshot(close: 101.5m, adjustedClose: 101.5m),
            CreateSnapshot(volume: 1001m),
            CreateSnapshot(datasetVersion: "v2"),
            CreateSnapshot(sourceId: "other-source"),
            CreateSnapshot(datasetId: "other-dataset"),
            CreateSnapshot(instrumentId: "US:NYSE:OTHER"),
            CreateSnapshot(providerRevisionId: "revision-2"),
            CreateSnapshot(dataAvailableAtUtc: new DateTimeOffset(2024, 1, 9, 22, 0, 0, TimeSpan.Zero)),
            CreateSnapshot(providerAdjustmentDescription: "changed-description", adjustmentPolicy: PriceAdjustmentPolicy.ProviderDefined),
            adjustedSnapshot,
            secondSession
        ];

        foreach (MarketDataSnapshot changed in changedSnapshots)
        {
            Assert.NotEqual(baselineFingerprint, MarketDataSnapshotFingerprinter.Compute(changed));
        }
    }

    [Fact]
    public void SnapshotFingerprint_ChangesAdjustedCloseAndNormalizesDecimalScaleAndCulture()
    {
        MarketDataSnapshot first = CreateSnapshot(
            adjustmentPolicy: PriceAdjustmentPolicy.SplitAdjusted,
            adjustedClose: 100.0m,
            volume: 1000.0m);
        MarketDataSnapshot sameValuesDifferentScale = CreateSnapshot(
            adjustmentPolicy: PriceAdjustmentPolicy.SplitAdjusted,
            adjustedClose: 100.00m,
            volume: 1000.00m);
        SnapshotContentFingerprint expected = MarketDataSnapshotFingerprinter.Compute(first);
        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.Equal(expected, MarketDataSnapshotFingerprinter.Compute(sameValuesDifferentScale));
            Assert.NotEqual(expected, MarketDataSnapshotFingerprinter.Compute(CreateSnapshot(
                adjustmentPolicy: PriceAdjustmentPolicy.SplitAdjusted,
                adjustedClose: 100.01m,
                volume: 1000.00m)));
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [Fact]
    public void SnapshotFingerprint_HasStableVersionOneTestVector()
    {
        SnapshotContentFingerprint fingerprint = MarketDataSnapshotFingerprinter.Compute(CreateSnapshot());

        Assert.Equal(
            "aetherion.snapshot.sha256.v1:84aca26372141632717fd5e049d09da4dffc6fbd69575b4c166d55d244db6fd1",
            fingerprint.Value);
    }

    [Fact]
    public void SpecificationFingerprint_ExcludesDisplayNameAndCanonicalizesHorizonsAndConfiguration()
    {
        ExperimentSpecification first = CreateSpecification(
            name: "Research A",
            horizons: [new ForecastHorizon(5), new ForecastHorizon(1)],
            modelConfiguration: new CanonicalJsonConfiguration("{\"z\":100.00,\"a\":null}"));
        ExperimentSpecification equivalent = CreateSpecification(
            name: "Different display name",
            horizons: [new ForecastHorizon(1), new ForecastHorizon(5)],
            modelConfiguration: new CanonicalJsonConfiguration("{\"a\":null,\"z\":100.0}"));

        Assert.Equal(first.Fingerprint, equivalent.Fingerprint);
        Assert.Equal([1, 5], first.ForecastHorizons.Select(horizon => horizon.TradingDays));
        Assert.Equal("{\"a\":null,\"z\":100}", first.ModelConfiguration.CanonicalJson);
    }

    [Fact]
    public void SpecificationFingerprint_ChangesForEveryIdentityBearingSetting()
    {
        ExperimentSpecification baseline = CreateSpecification();

        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(modelVersion: "2").Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(instrumentId: "US:NYSE:OTHER").Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(modelIdentifier: "other-model").Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(modelConfiguration: new CanonicalJsonConfiguration("{\"rate\":2}")).Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(evaluationConfiguration: new CanonicalJsonConfiguration("{\"metric\":\"other\"}")).Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(snapshotFingerprint: CreateFingerprint('b')).Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(randomSeed: 42).Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(horizons: [new ForecastHorizon(2)]).Fingerprint);
    }

    [Fact]
    public void ManifestCreationTimeDoesNotChangeSpecificationIdentity()
    {
        ExperimentSpecification specification = CreateSpecification();
        ExperimentReproducibilityManifest first = ExperimentReproducibilityManifest.Create(
            specification,
            "1.0.0",
            "TensorSpace.SignalProcessing",
            "1.0.0",
            new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));
        ExperimentReproducibilityManifest second = ExperimentReproducibilityManifest.Create(
            specification,
            "1.0.0",
            "TensorSpace.SignalProcessing",
            "1.0.0",
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

        Assert.NotEqual(first.CreatedAtUtc, second.CreatedAtUtc);
        Assert.Equal(first.SpecificationFingerprint, second.SpecificationFingerprint);
    }

    [Fact]
    public void Specification_RejectsInvalidHorizonsAndIdentifiersAndCopiesCollections()
    {
        ForecastHorizon[] horizons = [new ForecastHorizon(2), new ForecastHorizon(1)];
        ExperimentSpecification specification = CreateSpecification(horizons: horizons);
        horizons[0] = new ForecastHorizon(99);

        Assert.Equal([1, 2], specification.ForecastHorizons.Select(horizon => horizon.TradingDays));
        Assert.Throws<ArgumentException>(() => CreateSpecification(horizons: [new ForecastHorizon(1), new ForecastHorizon(1)]));
        Assert.Throws<ArgumentException>(() => CreateSpecification(horizons: [default]));
        Assert.Throws<ArgumentException>(() => CreateSpecification(modelIdentifier: "model with spaces"));
        Assert.Throws<ArgumentException>(() => new CanonicalJsonConfiguration("{\"duplicate\":1,\"duplicate\":2}"));
    }

    [Fact]
    public void SpecificationFingerprint_HasStableVersionOneTestVector()
    {
        ExperimentSpecification specification = CreateSpecification();

        Assert.Equal(
            "aetherion.experiment.sha256.v1:bd8d9328350962d575e90553095392c86df74a47cfd42b3841e6e0f5f7183a1c",
            specification.Fingerprint.Value);
    }

    private static ExperimentSpecification CreateSpecification(
        string name = "Experiment",
        string instrumentId = "US:NYSE:TEST",
        IEnumerable<ForecastHorizon>? horizons = null,
        string modelIdentifier = "baseline",
        string modelVersion = "1.0",
        CanonicalJsonConfiguration? modelConfiguration = null,
        CanonicalJsonConfiguration? evaluationConfiguration = null,
        SnapshotContentFingerprint? snapshotFingerprint = null,
        long? randomSeed = null) => new(
            name,
            new Instrument(instrumentId, "TEST", "NYSE", "USD"),
            snapshotFingerprint ?? CreateFingerprint('a'),
            horizons ?? [new ForecastHorizon(1), new ForecastHorizon(5)],
            modelIdentifier,
            modelVersion,
            modelConfiguration ?? new CanonicalJsonConfiguration("{\"rate\":1}"),
            evaluationConfiguration ?? new CanonicalJsonConfiguration("{\"metric\":\"mae\"}"),
            randomSeed);

    private static SnapshotContentFingerprint CreateFingerprint(char lastHex) =>
        new($"{SnapshotContentFingerprint.SchemaIdentifier}:{new string(lastHex, 64)}");

    private static MarketDataSnapshot CreateSnapshot(
        string snapshotId = "snapshot-id",
        string instrumentId = "US:NYSE:TEST",
        string sourceId = "source",
        string? datasetId = "dataset",
        string? providerRevisionId = "revision-1",
        string datasetVersion = "dataset-v1",
        DateTimeOffset? retrievedAtUtc = null,
        DateTimeOffset? createdAtUtc = null,
        DateTimeOffset? dataAvailableAtUtc = null,
        decimal close = 101m,
        decimal volume = 1000m,
        decimal? adjustedClose = 101m,
        PriceAdjustmentPolicy adjustmentPolicy = PriceAdjustmentPolicy.Raw,
        string? providerAdjustmentDescription = null,
        DateOnly? sessionDate = null)
    {
        Instrument instrument = new(instrumentId, "TEST", "NYSE", "USD");
        DateTimeOffset retrieved = retrievedAtUtc ?? new DateTimeOffset(2024, 1, 10, 22, 0, 0, TimeSpan.Zero);
        DateTimeOffset available = dataAvailableAtUtc ?? new DateTimeOffset(2024, 1, 8, 22, 0, 0, TimeSpan.Zero);
        MarketDataProvenance provenance = new(
            sourceId,
            retrieved,
            adjustmentPolicy,
            available,
            datasetId,
            providerRevisionId,
            providerAdjustmentDescription);
        MarketBar bar = new(
            instrument,
            sessionDate ?? new DateOnly(2024, 1, 8),
            100m,
            102m,
            99m,
            close,
            adjustedClose,
            volume,
            adjustmentPolicy,
            provenance);
        return new MarketDataSnapshot(
            snapshotId,
            instrument,
            [bar],
            provenance,
            createdAtUtc ?? retrieved,
            datasetVersion);
    }
}