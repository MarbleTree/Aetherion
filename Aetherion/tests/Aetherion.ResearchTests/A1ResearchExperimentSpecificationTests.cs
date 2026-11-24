using System.Globalization;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;

namespace Aetherion.ResearchTests;

public sealed class A1ResearchExperimentSpecificationTests
{
    [Fact]
    public void Fingerprint_IsStableAcrossModelAndJsonPropertyOrdering()
    {
        A1ResearchExperimentSpecification first = CreateSpecification(
            models: [
                Model("baseline.drift", "{}"),
                Model("baseline.naive", "{}"),
                Model("tensorspace.harmonic", "{\"frequency\":0.05,\"schemaVersion\":1}")],
            calendarJson: "{\"closures\":[\"2024-01-15\"],\"name\":\"NYSE\"}");
        A1ResearchExperimentSpecification reordered = CreateSpecification(
            models: [
                Model("tensorspace.harmonic", "{\"schemaVersion\":1,\"frequency\":0.0500}"),
                Model("baseline.naive", "{}"),
                Model("baseline.drift", "{}")],
            calendarJson: "{\"name\":\"NYSE\",\"closures\":[\"2024-01-15\"]}");

        Assert.Equal(first.Fingerprint, reordered.Fingerprint);
        Assert.Equal(first.CanonicalJson, reordered.CanonicalJson);
    }

    [Fact]
    public void Fingerprint_IsIndependentOfCultureAndOperationalIdentity()
    {
        A1ResearchExperimentSpecification expected = CreateSpecification();
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            A1ResearchExperimentSpecification actual = CreateSpecification();
            Assert.Equal(expected.Fingerprint, actual.Fingerprint);
            Assert.Equal(expected.CanonicalJson, actual.CanonicalJson);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Fingerprint_ChangesWhenResearchInputsChange()
    {
        A1ResearchExperimentSpecification baseline = CreateSpecification();
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(calendarVersion: "2").Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(calendarJson: "{\"closures\":[],\"name\":\"NYSE\"}").Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(originStride: 2).Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(horizons: [1, 3]).Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(asOf: new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero)).Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(outcomeFingerprint: Fingerprint('b')).Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(metrics: [ForecastMetric.MeanAbsoluteError]).Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(trainingMode: TrainingWindowMode.Rolling).Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(models: [Model("baseline.naive", "{\"changed\":true}")]).Fingerprint);
    }

    [Fact]
    public void Fingerprint_ChangesForNumericalCalendarProvenanceAndEvaluationPolicies()
    {
        A1ResearchModelSpecification harmonic = Model(
            "tensorspace.harmonic",
            "{\"absoluteTolerance\":1e-10,\"frequencyCyclesPerSession\":0.05,\"relativeTolerance\":1e-8}",
            seed: 17);
        A1ResearchExperimentSpecification baseline = CreateSpecification(models: [harmonic]);

        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(models: [Model("tensorspace.harmonic", "{\"absoluteTolerance\":1e-10,\"frequencyCyclesPerSession\":0.06,\"relativeTolerance\":1e-8}", seed: 17)]).Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(models: [Model("tensorspace.harmonic", "{\"absoluteTolerance\":1e-9,\"frequencyCyclesPerSession\":0.05,\"relativeTolerance\":1e-8}", seed: 17)]).Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(models: [Model("tensorspace.harmonic", harmonic.Configuration.CanonicalJson, seed: 18)]).Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(calendarIdentifier: "NASDAQ").Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(sourceId: "another-source").Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(datasetVersion: "v2").Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(trainingMinimum: 3).Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(missingSessionBehavior: MissingSessionBehavior.AllowGapsWithoutImputation).Fingerprint);
        Assert.NotEqual(
            CreateSpecification(trainingMode: TrainingWindowMode.Rolling, trainingLookback: 20).Fingerprint,
            CreateSpecification(trainingMode: TrainingWindowMode.Rolling, trainingLookback: 21).Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(missingOutcomePolicy: MissingOutcomePolicy.RequireCompleteWindow).Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(tiePolicy: DirectionalAccuracyTiePolicy.CountAsCorrectOnlyWhenBothFlat).Fingerprint);
        Assert.NotEqual(baseline.Fingerprint, CreateSpecification(denominatorPolicy: RelativeMetricDenominatorPolicy.RejectEvaluationWhenNaiveMaeIsZero).Fingerprint);
    }

    [Fact]
    public void CanonicalSpecification_HasFixedVersionOneFingerprint()
    {
        A1ResearchExperimentSpecification specification = CreateSpecification();

        Assert.Equal("aetherion.a1.research-spec.v1:346abab490cd073dd6d2f63c127170989fdb543a5021e525aee6d6811ad7c551", specification.Fingerprint.Value);
        Assert.Contains("\"fingerprintSchema\":\"aetherion.a1.research-spec.v1\"", specification.CanonicalJson, StringComparison.Ordinal);
    }

    [Fact]
    public void CanonicalConfiguration_RejectsDuplicatePropertiesAndUnsupportedSchemaVersions()
    {
        Assert.Throws<ArgumentException>(() => new CanonicalJsonConfiguration("{\"x\":1,\"x\":2}"));
        Assert.Throws<NotSupportedException>(() => CreateSpecification(schemaVersion: 2));
    }

    private static A1ResearchModelSpecification Model(string identifier, string configuration, long? seed = null) => new(
        new ForecastModelIdentity(identifier, "1.0"),
        new CanonicalJsonConfiguration(configuration),
        seed);

    private static A1ResearchExperimentSpecification CreateSpecification(
        string calendarVersion = "1",
        string calendarJson = "{\"closures\":[\"2024-01-15\"],\"name\":\"NYSE\"}",
        int originStride = 1,
        int[]? horizons = null,
        DateTimeOffset? asOf = null,
        SnapshotContentFingerprint? outcomeFingerprint = null,
        ForecastMetric[]? metrics = null,
        TrainingWindowMode trainingMode = TrainingWindowMode.Expanding,
        IEnumerable<A1ResearchModelSpecification>? models = null,
        string calendarIdentifier = "NYSE",
        string sourceId = "fixture-source",
        string datasetVersion = "v1",
        int trainingMinimum = 2,
        int? trainingLookback = null,
        MissingSessionBehavior missingSessionBehavior = MissingSessionBehavior.RejectWindow,
        MissingOutcomePolicy missingOutcomePolicy = MissingOutcomePolicy.RetainAsUnscored,
        DirectionalAccuracyTiePolicy tiePolicy = DirectionalAccuracyTiePolicy.CountAsIncorrect,
        RelativeMetricDenominatorPolicy denominatorPolicy = RelativeMetricDenominatorPolicy.MarkUndefinedWhenNaiveMaeIsZero,
        int schemaVersion = A1ResearchExperimentSpecification.CurrentSchemaVersion)
    {
        ForecastEvaluationSpecification evaluation = new(
            new DateOnly(2024, 1, 1),
            new DateOnly(2024, 3, 29),
            metrics ?? [ForecastMetric.MeanAbsoluteError, ForecastMetric.RootMeanSquaredError, ForecastMetric.DirectionalAccuracy, ForecastMetric.RelativeMaeVsNaive],
            missingOutcomePolicy,
            tiePolicy,
            denominatorPolicy);
        TrainingWindowSpecification training = new(
            trainingMode,
            trainingMinimum,
            trainingLookback ?? (trainingMode == TrainingWindowMode.Rolling ? 20 : null),
            missingSessionBehavior);
        WalkForwardSpecification walkForward = new(
            new DateOnly(2024, 1, 2),
            new DateOnly(2024, 3, 29),
            originStride,
            (horizons ?? [1, 5]).Select(value => new ForecastHorizon(value)),
            ForecastOriginCutoffPolicy.OriginAdjustedCloseAvailableAtUtc,
            training,
            evaluation);
        return new A1ResearchExperimentSpecification(
            new Instrument("US:NYSE:TEST", "TEST", "NYSE", "USD"),
            Fingerprint('a'),
            PriceAdjustmentPolicy.SplitAdjusted,
            sourceId,
            "fixture-dataset",
            datasetVersion,
            null,
            calendarIdentifier,
            calendarVersion,
            new CanonicalJsonConfiguration(calendarJson),
            "us-equity-session-policy.v1",
            walkForward,
            models ?? [Model("baseline.drift", "{}"), Model("baseline.naive", "{}")],
            asOf ?? new DateTimeOffset(2024, 4, 1, 0, 0, 0, TimeSpan.Zero),
            outcomeFingerprint ?? Fingerprint('a'),
            sourceId,
            "fixture-dataset",
            datasetVersion,
            null,
            new CanonicalJsonConfiguration("{\"aetherion.walkforward\":\"1\",\"aetherion.evaluation\":\"1\"}"),
            schemaVersion);
    }

    private static SnapshotContentFingerprint Fingerprint(char value) =>
        new($"{SnapshotContentFingerprint.SchemaIdentifier}:{new string(value, 64)}");
}
