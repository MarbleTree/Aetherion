using System.Collections.Immutable;
using System.Globalization;
using Aetherion.Analysis.Contracts;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;
using TensorSpace.Core.Data;
using TensorSpace.Core.Execution;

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
    public void ExternallySuppliedDeduplicatedCollections_EnforceConsumedElementLimits()
    {
        DescriptiveExperimentConfiguration configuration = DescriptiveExperimentConfiguration.FixedMatrix[0];
        Assert.Throws<ArgumentException>(() => new DescriptiveExperimentConfigurationPreflight(
            configuration.ExperimentIdentifier,
            configuration.Transformation.ConfigurationIdentity,
            126,
            configuration.RequiredWarmupObservationCount,
            DescriptiveExperimentEligibilityStatus.Excluded,
            "aetherion.a2.preflight.insufficient_fitting_history",
            "InsufficientHistory",
            Enumerable.Repeat("aetherion.a2.preflight.repeated", 65),
            null,
            null));

        DescriptiveExperimentCandidateOrigin candidate = CreateExcludedCandidate(0, new DateOnly(2024, 1, 2));
        Assert.Throws<ArgumentException>(() => new DescriptiveExperimentCandidateOrigin(
            0,
            candidate.ScheduledOriginDate,
            null,
            candidate.Configurations,
            false,
            Enumerable.Repeat("aetherion.a2.preflight.insufficient_fitting_history", 65)));

        Assert.Throws<ArgumentException>(() => CreateSpecification(exceptionalCalendarClosures: Enumerable.Repeat(new DateOnly(2024, 1, 2), 1_025)));
    }

    [Fact]
    public void ConfigurationPreflight_RejectsContradictoryPreparationAndIdentityStates()
    {
        DescriptiveExperimentConfiguration configuration = DescriptiveExperimentConfiguration.FixedMatrix[0];

        Assert.Throws<ArgumentException>(() => new DescriptiveExperimentConfigurationPreflight(
            configuration.ExperimentIdentifier,
            configuration.Transformation.ConfigurationIdentity,
            126,
            0,
            DescriptiveExperimentEligibilityStatus.Excluded,
            "aetherion.a2.preflight.insufficient_fitting_history",
            "Ready",
            [],
            null,
            null));
        Assert.Throws<ArgumentException>(() => new DescriptiveExperimentConfigurationPreflight(
            configuration.ExperimentIdentifier,
            configuration.Transformation.ConfigurationIdentity,
            126,
            0,
            DescriptiveExperimentEligibilityStatus.Eligible,
            null,
            "Ready",
            [],
            "wrong-schema:" + new string('a', 64),
            DescriptiveExperimentSupportFingerprinter.WarmupSupportSchemaIdentifier + ":" + new string('b', 64)));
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
        Assert.NotEqual(baseline.SpecificationIdentity, CreateSpecification(numericSettings: new(
            18,
            1e-10,
            1e-8,
            DescriptiveExperimentNumericSettings.RejectMissingValuePolicyIdentifier,
            DescriptiveExperimentNumericSettings.RejectInfiniteValuePolicyIdentifier,
            10_000,
            2 * DescriptiveExperimentNumericSettings.BytesPerMegabyte,
            1_000)).SpecificationIdentity);
        Assert.NotEqual(baseline.SpecificationIdentity, CreateSpecification(resourcePolicy: new(100, 400, 1_024, 25_000, 36_600, 100_000)).SpecificationIdentity);
        Assert.Throws<ArgumentException>(() => _ = CreateSpecification(directionPolicy: new(absoluteTolerance: 1e-12)));
        Assert.Equal(
            baseline.SpecificationIdentity,
            CreateSpecification(numericalDependency: new NumericalDependencyBaseline(
                NumericalDependencyBaseline.AcceptedTensorSpaceT5.SourceCommit,
                new string('c', 64),
                new string('d', 64))).SpecificationIdentity);
    }

    [Fact]
    public void Specification_RejectsUnsupportedPoliciesAndNumericalSourceBaselines()
    {
        Assert.Throws<ArgumentException>(() => CreateSpecification(cohortPolicyIdentifier: "unsupported.cohort.v1"));
        Assert.Throws<ArgumentException>(() => CreateSpecification(cohortPolicyVersion: 2));
        Assert.Throws<ArgumentException>(() => CreateSpecification(deterministicResultPolicyIdentifier: "unsupported.results.v1"));
        Assert.Throws<ArgumentException>(() => CreateSpecification(deterministicResultPolicyVersion: 2));
        Assert.Throws<ArgumentException>(() => CreateSpecification(numericalDependency: new NumericalDependencyBaseline(
            new string('1', 40), new string('a', 64), new string('b', 64))));
        Assert.Throws<ArgumentException>(() => _ = new DirectionClassificationPolicy(identifier: "unsupported.direction.v1"));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new DirectionClassificationPolicy(version: 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new DirectionClassificationPolicy(absoluteTolerance: double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new DirectionClassificationPolicy(relativeTolerance: -1d));
    }

    [Fact]
    public void DirectionClassification_UsesClosedFlatBoundariesAndSignalSpecificThresholds()
    {
        DirectionClassificationPolicy policy = DirectionClassificationPolicy.Initial;

        Assert.True(DescriptiveExperimentComparisonEngine.TryClassify(1d, 0d, 10_000_000_000d, policy, out DirectionClass positiveBoundary));
        Assert.Equal(DirectionClass.Flat, positiveBoundary);
        Assert.True(DescriptiveExperimentComparisonEngine.TryClassify(-1d, 0d, 10_000_000_000d, policy, out DirectionClass negativeBoundary));
        Assert.Equal(DirectionClass.Flat, negativeBoundary);
        Assert.True(DescriptiveExperimentComparisonEngine.TryClassify(1.0001d, 0d, 10_000_000_000d, policy, out DirectionClass up));
        Assert.Equal(DirectionClass.Up, up);
        Assert.True(DescriptiveExperimentComparisonEngine.TryClassify(-1.0001d, 0d, 10_000_000_000d, policy, out DirectionClass down));
        Assert.Equal(DirectionClass.Down, down);
        Assert.True(DescriptiveExperimentComparisonEngine.TryClassify(1d, 0d, 1_000_000_000d, policy, out DirectionClass signalSpecificUp));
        Assert.Equal(DirectionClass.Up, signalSpecificUp);
        Assert.True(DescriptiveExperimentComparisonEngine.TryClassify(1d, 0d, 10_000_000_000d, policy, out DirectionClass signalSpecificFlat));
        Assert.Equal(DirectionClass.Flat, signalSpecificFlat);
    }

    [Fact]
    public void DirectionContingency_UsesEveryDownFlatUpRowAndColumnCell()
    {
        DirectionClass[] classes = [DirectionClass.Down, DirectionClass.Flat, DirectionClass.Up];
        int[] cells = classes
            .SelectMany(identityClass => classes.Select(transformedClass =>
                DescriptiveExperimentComparisonEngine.DirectionContingencyCellIndex(identityClass, transformedClass)))
            .Order()
            .ToArray();

        Assert.Equal(Enumerable.Range(0, 9), cells);
        Assert.Equal(0, DescriptiveExperimentComparisonEngine.DirectionContingencyCellIndex(DirectionClass.Down, DirectionClass.Down));
        Assert.Equal(4, DescriptiveExperimentComparisonEngine.DirectionContingencyCellIndex(DirectionClass.Flat, DirectionClass.Flat));
        Assert.Equal(8, DescriptiveExperimentComparisonEngine.DirectionContingencyCellIndex(DirectionClass.Up, DirectionClass.Up));
        Assert.Throws<ArgumentOutOfRangeException>(() => DescriptiveExperimentComparisonEngine.DirectionContingencyCellIndex((DirectionClass)3, DirectionClass.Up));
    }

    [Fact]
    public void CanonicalBinary64Identity_NormalizesNegativeZeroAndRejectsNonfiniteValues()
    {
        Assert.Equal(
            "aetherion.a2.canonical-binary64.v1:444b57a82b529385fbbff27163edc9e79ebace4cc3d2844c7c05a9c670d26606",
            DescriptiveExperimentExecutionIdentity.CalculateBinary64KnownAnswerIdentity([0d, -0d, 1.5d]));
        Assert.Equal(
            DescriptiveExperimentExecutionIdentity.CalculateBinary64KnownAnswerIdentity([0d]),
            DescriptiveExperimentExecutionIdentity.CalculateBinary64KnownAnswerIdentity([-0d]));
        Assert.Throws<ArgumentOutOfRangeException>(() => DescriptiveExperimentExecutionIdentity.CalculateBinary64KnownAnswerIdentity([double.PositiveInfinity]));
        Assert.Throws<ArgumentOutOfRangeException>(() => DescriptiveExperimentExecutionIdentity.CalculateBinary64KnownAnswerIdentity([double.NaN]));
    }

    [Fact]
    public void SpecificationIdentity_HasAnIndependentlyFrozenVector()
    {
        Assert.Equal(
            "aetherion.a2.descriptive-experiment-specification.v2:6a32715a9586e04182ad02086f08738629522ab0dfa22e4996f538e3026185f5",
            CreateSpecification().SpecificationIdentity);
    }

    [Fact]
    public void Cohort_RejectsUnorderedAndContradictoryCandidateRecords()
    {
        DescriptiveExperimentSpecification specification = CreateSpecification();
        DescriptiveExperimentCandidateOrigin candidate = CreateExcludedCandidate(0, new DateOnly(2024, 1, 2));

        Assert.Throws<ArgumentException>(() => DescriptiveExperimentCohort.Create(
            specification,
            DescriptiveExperimentResourcePolicy.Default,
            [new DateOnly(2024, 1, 2)],
            [CreateExcludedCandidate(1, new DateOnly(2024, 1, 2))]));
        Assert.Throws<ArgumentException>(() => DescriptiveExperimentCohort.Create(
            specification,
            DescriptiveExperimentResourcePolicy.Default,
            [new DateOnly(2024, 1, 2), new DateOnly(2024, 1, 3)],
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
        DescriptiveExperimentSpecification specification = CreateSpecification();
        DescriptiveExperimentCohort cohort = DescriptiveExperimentCohort.Create(
            specification,
            DescriptiveExperimentResourcePolicy.Default,
            [new DateOnly(2024, 1, 2)],
            [CreateExcludedCandidate(0, new DateOnly(2024, 1, 2))]);

        Assert.Equal("aetherion.a2.descriptive-preflight-cohort.v1:ce1781bcccce009f935d2d891c7cee3721390772a3b1bc03e1fe98709ede7f81", cohort.CohortIdentity);
    }

    [Fact]
    public void NumericSettings_ValidateTensorSpacePoliciesAndExactBudgetConversions()
    {
        DescriptiveExperimentNumericSettings settings = new(
            int.MaxValue,
            0,
            double.Epsilon,
            DescriptiveExperimentNumericSettings.AllowMissingValuePolicyIdentifier,
            DescriptiveExperimentNumericSettings.AllowInfiniteValuePolicyIdentifier,
            int.MaxValue,
            (2 * DescriptiveExperimentNumericSettings.BytesPerMegabyte) + 17,
            TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond);

        Assert.Equal(int.MaxValue, settings.TensorSpaceMaximumIterations);
        Assert.Equal(2, settings.TensorSpaceMaximumMemoryMegabytes);
        Assert.Equal(2 * DescriptiveExperimentNumericSettings.BytesPerMegabyte, settings.EffectiveMaximumMemoryBytes);
        Assert.True(settings.EffectiveMaximumMemoryBytes <= settings.MaximumMemoryBytes);
        Assert.Equal(
            TimeSpan.FromTicks((TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond) * TimeSpan.TicksPerMillisecond),
            settings.TensorSpaceMaximumWallClockTime);
        NumericContext numericContext = settings.CreateNumericContext();
        Assert.Equal(int.MaxValue, numericContext.Seed);
        Assert.Equal(int.MaxValue, numericContext.Budget.MaxIterations);
        Assert.Equal(2, numericContext.Budget.MaxMemoryMegabytes);
        Assert.Equal(settings.TensorSpaceMaximumWallClockTime, numericContext.Budget.MaxWallClockTime);
        Assert.Equal(0, numericContext.AbsoluteTolerance);
        Assert.Equal(double.Epsilon, numericContext.RelativeTolerance);
        Assert.Equal(MissingValuePolicy.AllowMissing, numericContext.MissingValuePolicy);
        Assert.Equal(InfiniteValuePolicy.AllowInfinity, numericContext.InfiniteValuePolicy);

        Assert.Throws<ArgumentException>(() => new DescriptiveExperimentNumericSettings(
            null, 0, 1e-8, "missing.reject.v1", DescriptiveExperimentNumericSettings.RejectInfiniteValuePolicyIdentifier,
            1, DescriptiveExperimentNumericSettings.BytesPerMegabyte, 1));
        Assert.Throws<ArgumentException>(() => new DescriptiveExperimentNumericSettings(
            null, 0, 1e-8, DescriptiveExperimentNumericSettings.RejectMissingValuePolicyIdentifier, "infinite.reject.v1",
            1, DescriptiveExperimentNumericSettings.BytesPerMegabyte, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DescriptiveExperimentNumericSettings(
            null, 0, 0, DescriptiveExperimentNumericSettings.RejectMissingValuePolicyIdentifier,
            DescriptiveExperimentNumericSettings.RejectInfiniteValuePolicyIdentifier, 1,
            DescriptiveExperimentNumericSettings.BytesPerMegabyte, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DescriptiveExperimentNumericSettings(
            null, 0, 1e-8, DescriptiveExperimentNumericSettings.RejectMissingValuePolicyIdentifier,
            DescriptiveExperimentNumericSettings.RejectInfiniteValuePolicyIdentifier, (long)int.MaxValue + 1,
            DescriptiveExperimentNumericSettings.BytesPerMegabyte, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DescriptiveExperimentNumericSettings(
            null, 0, 1e-8, DescriptiveExperimentNumericSettings.RejectMissingValuePolicyIdentifier,
            DescriptiveExperimentNumericSettings.RejectInfiniteValuePolicyIdentifier, 1,
            DescriptiveExperimentNumericSettings.BytesPerMegabyte - 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DescriptiveExperimentNumericSettings(
            null, 0, 1e-8, DescriptiveExperimentNumericSettings.RejectMissingValuePolicyIdentifier,
            DescriptiveExperimentNumericSettings.RejectInfiniteValuePolicyIdentifier, 1,
            ((long)int.MaxValue + 1) * DescriptiveExperimentNumericSettings.BytesPerMegabyte, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DescriptiveExperimentNumericSettings(
            null, 0, 1e-8, DescriptiveExperimentNumericSettings.RejectMissingValuePolicyIdentifier,
            DescriptiveExperimentNumericSettings.RejectInfiniteValuePolicyIdentifier, 1,
            DescriptiveExperimentNumericSettings.BytesPerMegabyte,
            (TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond) + 1));
    }

    private static DescriptiveExperimentSpecification CreateSpecification(
        IEnumerable<DescriptiveExperimentConfiguration>? configurations = null,
        IEnumerable<DateOnly>? exceptionalCalendarClosures = null,
        DescriptiveExperimentOriginSchedule? schedule = null,
        ObservationGapPolicy gapPolicy = ObservationGapPolicy.CompressEligibleObservations,
        bool acceptQualityWarnings = true,
        DescriptiveExperimentNumericSettings? numericSettings = null,
        DescriptiveExperimentResourcePolicy? resourcePolicy = null,
        NumericalDependencyBaseline? numericalDependency = null,
        string cohortPolicyIdentifier = DescriptiveExperimentSpecification.CommonCohortPolicyIdentifier,
        int cohortPolicyVersion = 1,
        string deterministicResultPolicyIdentifier = DescriptiveExperimentSpecification.DefaultDeterministicResultPolicyIdentifier,
        int deterministicResultPolicyVersion = 1,
        DirectionClassificationPolicy? directionPolicy = null) => new(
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
            exceptionalCalendarClosures ?? [],
            gapPolicy,
            acceptQualityWarnings,
            schedule ?? new DescriptiveExperimentOriginSchedule(new DateOnly(2024, 1, 2), new DateOnly(2024, 2, 1), 1),
            resourcePolicy ?? DescriptiveExperimentResourcePolicy.Default,
            numericSettings ?? new(
                17,
                1e-10,
                1e-8,
                DescriptiveExperimentNumericSettings.RejectMissingValuePolicyIdentifier,
                DescriptiveExperimentNumericSettings.RejectInfiniteValuePolicyIdentifier,
                10_000,
                2 * DescriptiveExperimentNumericSettings.BytesPerMegabyte,
                1_000),
            configurations,
            numericalDependency,
            cohortPolicyIdentifier,
            cohortPolicyVersion,
            deterministicResultPolicyIdentifier,
            deterministicResultPolicyVersion,
            directionPolicy);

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