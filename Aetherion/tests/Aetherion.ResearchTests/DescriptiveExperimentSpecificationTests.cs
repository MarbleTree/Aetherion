using System.Collections.Immutable;
using System.Globalization;
using Aetherion.Analysis.Contracts;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Research.Contracts;
using Aetherion.Research.Specifications;

namespace Aetherion.ResearchTests;

public sealed class DescriptiveExperimentSpecificationTests
{
    [Fact]
    public void Specification_UsesTheFixedOrderedMatrixAndDerivesWarmupFromConfiguration()
    {
        DescriptiveExperimentSpecification specification = CreateSpecification();

        Assert.Equal(["E01", "E02", "E03", "E04"], specification.Configurations.Select(configuration => configuration.ExperimentIdentifier));
        Assert.Equal([0, 1, 2, 4], specification.Configurations.Select(configuration => configuration.RequiredWarmupObservationCount));
        Assert.Equal(126, DescriptiveExperimentSpecification.FittingObservationCount);
        Assert.Equal(20, specification.RequiredMetricIdentities.Length);
    }

    [Fact]
    public void Specification_RejectsMissingDuplicateReorderedAndContradictoryMatrices()
    {
        ImmutableArray<DescriptiveExperimentConfiguration> fixedMatrix = DescriptiveExperimentConfiguration.FixedMatrix;
        Assert.Throws<ArgumentException>(() => CreateSpecification(configurations: []));
        Assert.Throws<ArgumentException>(() => CreateSpecification(configurations: [fixedMatrix[0], fixedMatrix[0], fixedMatrix[2], fixedMatrix[3]]));
        Assert.Throws<ArgumentException>(() => CreateSpecification(configurations: fixedMatrix.Reverse()));
        Assert.Throws<ArgumentException>(() => CreateSpecification(configurations: [.. fixedMatrix, fixedMatrix[0]]));
        Assert.Throws<ArgumentException>(() => CreateSpecification(configurations:
        [
            fixedMatrix[0],
            new DescriptiveExperimentConfiguration("E02", SignalTransformationConfiguration.TrailingSimpleMovingAverage(4)),
            fixedMatrix[2],
            fixedMatrix[3],
        ]));
    }

    [Fact]
    public void ResourcePolicy_RejectsHardCeilingViolationsAndAllowsLowerBounds()
    {
        DescriptiveExperimentResourcePolicy lower = new(100, 400, 10, 1_000, 10_000, 10_000);

        Assert.True(lower.IsNoGreaterThan(DescriptiveExperimentResourcePolicy.Default));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DescriptiveExperimentResourcePolicy(maximumCandidateOrigins: 2_001));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DescriptiveExperimentResourcePolicy(maximumConfigurationPreflightRecords: 8_001));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DescriptiveExperimentResourcePolicy(maximumExceptionalClosureEntries: 1_025));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DescriptiveExperimentResourcePolicy(maximumScheduledSessions: 25_001));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DescriptiveExperimentResourcePolicy(maximumCalendarDateTraversal: 36_601));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DescriptiveExperimentResourcePolicy(maximumPreparedObservations: 100_001));
    }

    [Fact]
    public void SpecificationIdentity_IsCultureIndependentAndChangesWithScientificControls()
    {
        DescriptiveExperimentSpecification baseline = CreateSpecification();
        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.Equal(baseline.SpecificationIdentity, CreateSpecification().SpecificationIdentity);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }

        Assert.NotEqual(baseline.SpecificationIdentity, CreateSpecification(schedule: new(new DateOnly(2024, 1, 3), new DateOnly(2024, 2, 1), 2)).SpecificationIdentity);
        Assert.NotEqual(baseline.SpecificationIdentity, CreateSpecification(gapPolicy: ObservationGapPolicy.Reject).SpecificationIdentity);
        Assert.NotEqual(baseline.SpecificationIdentity, CreateSpecification(acceptQualityWarnings: false).SpecificationIdentity);
        Assert.NotEqual(baseline.SpecificationIdentity, CreateSpecification(numericSettings: new(18, 1e-10, 1e-8, "missing.reject", "infinite.reject", 10_000, 20_000, 1_000)).SpecificationIdentity);
        Assert.NotEqual(baseline.SpecificationIdentity, CreateSpecification(resourcePolicy: new(100, 400, 1_024, 25_000, 36_600, 100_000)).SpecificationIdentity);
    }

    [Fact]
    public void SpecificationIdentity_HasAnIndependentlyFrozenVector()
    {
        Assert.Equal(
            "aetherion.a2.descriptive-experiment-specification.v1:86f7688dfa582f01d8cece50fd921734b4e0c8e5a80fcef1913085a76bea93cc",
            CreateSpecification().SpecificationIdentity);
    }

    [Fact]
    public void Cohort_RejectsUnorderedAndContradictoryCandidateRecords()
    {
        string specificationIdentity = CreateSpecification().SpecificationIdentity;
        DescriptiveExperimentCandidateOrigin candidate = CreateExcludedCandidate(0, new DateOnly(2024, 1, 2));

        Assert.Throws<ArgumentException>(() => new DescriptiveExperimentCohort(
            specificationIdentity,
            DescriptiveExperimentResourcePolicy.Default,
            [CreateExcludedCandidate(1, new DateOnly(2024, 1, 2))]));
        Assert.Throws<ArgumentException>(() => new DescriptiveExperimentCohort(
            specificationIdentity,
            DescriptiveExperimentResourcePolicy.Default,
            [candidate, CreateExcludedCandidate(1, new DateOnly(2024, 1, 2))]));
        Assert.Throws<ArgumentException>(() => new DescriptiveExperimentCandidateOrigin(
            0,
            new DateOnly(2024, 1, 2),
            null,
            candidate.Configurations.Reverse(),
            false,
            ["aetherion.a2.preflight.inconsistent"]));
    }

    [Fact]
    public void CohortIdentity_HasAnIndependentlyFrozenVector()
    {
        DescriptiveExperimentCohort cohort = new(
            CreateSpecification().SpecificationIdentity,
            DescriptiveExperimentResourcePolicy.Default,
            [CreateExcludedCandidate(0, new DateOnly(2024, 1, 2))]);

        Assert.Equal("aetherion.a2.descriptive-preflight-cohort.v1:56e52d50bb133aba238f2b0c0c814ecfedbe9d51056f2054b582c81bab17d680", cohort.CohortIdentity);
    }

    private static DescriptiveExperimentSpecification CreateSpecification(
        IEnumerable<DescriptiveExperimentConfiguration>? configurations = null,
        DescriptiveExperimentOriginSchedule? schedule = null,
        ObservationGapPolicy gapPolicy = ObservationGapPolicy.CompressEligibleObservations,
        bool acceptQualityWarnings = true,
        DescriptiveExperimentNumericSettings? numericSettings = null,
        DescriptiveExperimentResourcePolicy? resourcePolicy = null) => new(
            new DescriptiveExperimentSourceReference(
                "import-00000000000000000000000000000000",
                "aetherion.a1.historical-import.v1:" + new string('a', 64),
                new string('b', 64),
                new Instrument("US:NYSE:TEST", "TEST", "NYSE", "USD"),
                "test-source",
                "test-dataset",
                ObservationDomainSeriesMetadata.PriceBasisIdentifier,
                PriceAdjustmentPolicy.SplitAdjusted,
                null,
                "UnknownHistoricalAvailability",
                historicalEvidenceIndependentlyVerified: false),
            DescriptiveExperimentAdmissionMode.Retrospective,
            "aetherion.a2.retrospective-null-cutoff.v1",
            "us-equity",
            "1.0",
            [],
            gapPolicy,
            acceptQualityWarnings,
            schedule ?? new DescriptiveExperimentOriginSchedule(new DateOnly(2024, 1, 2), new DateOnly(2024, 2, 1), 1),
            resourcePolicy ?? DescriptiveExperimentResourcePolicy.Default,
            numericSettings ?? new(17, 1e-10, 1e-8, "missing.reject.v1", "infinite.reject.v1", 10_000, 20_000, 1_000),
            configurations);

    private static DescriptiveExperimentCandidateOrigin CreateExcludedCandidate(int ordinal, DateOnly date)
    {
        ImmutableArray<DescriptiveExperimentConfigurationPreflight> configurations = DescriptiveExperimentConfiguration.FixedMatrix
            .Select(configuration => new DescriptiveExperimentConfigurationPreflight(
                configuration.ExperimentIdentifier,
                configuration.Transformation.ConfigurationIdentity,
                126,
                configuration.RequiredWarmupObservationCount,
                DescriptiveExperimentEligibilityStatus.Excluded,
                "aetherion.a2.preflight.insufficient_fitting_history",
                "InsufficientHistory",
                [],
                null,
                null))
            .ToImmutableArray();
        return new DescriptiveExperimentCandidateOrigin(
            ordinal,
            date,
            null,
            configurations,
            false,
            ["aetherion.a2.preflight.insufficient_fitting_history"]);
    }
}