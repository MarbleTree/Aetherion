using System.Collections.Immutable;
using System.Globalization;
using Aetherion.Analysis.Contracts;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;

namespace Aetherion.ResearchTests;

public sealed class WindowSensitivitySpecificationTests
{
    [Fact]
    public void FixedMatrix_HasSixteenCanonicalWindowMajorCellsAndPreservesSignalIdentities()
    {
        ImmutableArray<WindowSensitivityConfiguration> matrix = WindowSensitivityConfiguration.FixedMatrix;

        Assert.Equal(16, matrix.Length);
        Assert.Equal(
            Enumerable.Range(1, 4).SelectMany(window => Enumerable.Range(1, 4).Select(transformation => $"W{window:D2}-E{transformation:D2}")),
            matrix.Select(configuration => $"{configuration.WindowIdentifier}-{configuration.ExperimentIdentifier}"));
        Assert.Equal(new[] { 63, 126, 252, (int?)null }, WindowSensitivityWindowDefinition.FixedPolicies.Select(window => window.FittingCount));
        Assert.Equal(
            new[] { WindowSensitivityWindowPolicy.RollingObservationCount, WindowSensitivityWindowPolicy.RollingObservationCount, WindowSensitivityWindowPolicy.RollingObservationCount, WindowSensitivityWindowPolicy.ExpandingHistory },
            WindowSensitivityWindowDefinition.FixedPolicies.Select(window => window.Policy));
        Assert.Equal(new[] { 0, 1, 2, 4 }, matrix.Take(4).Select(configuration => configuration.RequiredRollingWarmup));
        Assert.Equal(16, matrix.Select(configuration => configuration.CombinedConfigurationIdentity).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(
        [
            "aetherion.a2.window-sensitivity-configuration.v1:9c1d04d1884137f1023c72f27c1f3e811e96c86f99626399c53986e1003a0338",
            "aetherion.a2.window-sensitivity-configuration.v1:b48a94b54e489ac9e15ee449dc093f072fbd6ad0d526ac882a284f45ef71b1e5",
            "aetherion.a2.window-sensitivity-configuration.v1:a172b61c41d4a296f9e782a6a3ee1f5ef8623191339db5b5daba65e075987c59",
            "aetherion.a2.window-sensitivity-configuration.v1:9990c122dc6a62da3088cf6e29d4d1ef4a2353130b2f15d832614a8235b5bf1a",
            "aetherion.a2.window-sensitivity-configuration.v1:3590fd77f41976c81f57a6d15bd45e1ff2ed16319ed832736f994a57f5f71996",
            "aetherion.a2.window-sensitivity-configuration.v1:fbc0d78f3a7b1cb5e606d53bf624b588728b497c9d1fc4aa756e4da38d14f54e",
            "aetherion.a2.window-sensitivity-configuration.v1:4c5b476de801038d862a85c6f78c2a0f7313645238d17fc06530c7a75ca92961",
            "aetherion.a2.window-sensitivity-configuration.v1:085aa9f4ba3caa65ef144267e424edbe8e3057381c59932847d7c214ba7be2e5",
            "aetherion.a2.window-sensitivity-configuration.v1:9215816edd317cb90dd4c562bf3839d683c538bcfe96c2db4dc5a81dc059110b",
            "aetherion.a2.window-sensitivity-configuration.v1:9492e4acc255e2496940b3697331cc77347d9adf27c7899d274300bad42d310e",
            "aetherion.a2.window-sensitivity-configuration.v1:45fc1eb6ec6a8272beccf70cec3539054d8d7e2ea8fd98e7df92da404ada1f54",
            "aetherion.a2.window-sensitivity-configuration.v1:5988d8f0f75a63ad0d0bc2cf4fb0f51db7ff95e1a7ad868076ac5e8d87690b9f",
            "aetherion.a2.window-sensitivity-configuration.v1:352419f0c97bcbe485587e8639b290de81aa3e1e7a959f129a18ffb5d514ddb9",
            "aetherion.a2.window-sensitivity-configuration.v1:8aa249959f0ae4df383a6f84ec2cdb3c89aefc5a0619163bf4b0ad44ecb3c9c0",
            "aetherion.a2.window-sensitivity-configuration.v1:61d7fc31374abd0dc7277111ef742c5ab9e593c570a2718098294fd6e27193f0",
            "aetherion.a2.window-sensitivity-configuration.v1:418580417afc48542ee5cb8bb5e615da34dda426df13e2c7e9d51446945f0116",
        ], matrix.Select(configuration => configuration.CombinedConfigurationIdentity));

        WindowSensitivityConfiguration shortSma3 = matrix[2];
        WindowSensitivityConfiguration longSma3 = matrix[10];
        Assert.NotEqual(shortSma3.CombinedConfigurationIdentity, longSma3.CombinedConfigurationIdentity);
        Assert.Equal(shortSma3.TransformationIdentity, longSma3.TransformationIdentity);
        Assert.Equal(
            shortSma3.Transformation.CreateEffectiveSignalIdentity().Value,
            longSma3.Transformation.CreateEffectiveSignalIdentity().Value);
    }

    [Fact]
    public void CombinedConfigurationIdentity_HasIndependentKnownAnswer()
    {
        Assert.Equal(
            "aetherion.a2.window-sensitivity-configuration.v1:9c1d04d1884137f1023c72f27c1f3e811e96c86f99626399c53986e1003a0338",
            WindowSensitivityConfiguration.FixedMatrix[0].CombinedConfigurationIdentity);
    }

    [Fact]
    public void ExpectedSupportIdentity_HasIndependentDefinedEmptyAndUnavailableVectors()
    {
        string definedEmpty = WindowSensitivityIdentity.CalculateExpectedSupportIdentity(
            "C01-W01-E01-E02-levels",
            WindowExpectedSupportRole.C01Pair,
            WindowSupportDomain.Levels,
            [0, 1],
            WindowExpectedSupportState.DefinedEmpty,
            null,
            []);
        string unavailable = WindowSensitivityIdentity.CalculateExpectedSupportIdentity(
            "C01-W01-E01-E02-levels",
            WindowExpectedSupportRole.C01Pair,
            WindowSupportDomain.Levels,
            [0, 1],
            WindowExpectedSupportState.Unavailable,
            "required_configuration_ineligible",
            []);

        Assert.Equal(
            "aetherion.a2.window-common-support.v1:e8cad00f8f6249c2607f78ad36c3ea395c0329ca29bc0a6132be479a92fe0677",
            definedEmpty);
        Assert.Equal(
            "aetherion.a2.window-common-support.v1:0e6fe3c598677646d1ae047a2016be15bf9aa31bcb3c2269de1e557608348b21",
            unavailable);
    }

    [Fact]
    public void ExpectedSupportIdentity_BindsPopulatedDifferenceCoordinatesAndOrderedOperands()
    {
        ImmutableArray<WindowExpectedSupportPoint>.Builder points = ImmutableArray.CreateBuilder<WindowExpectedSupportPoint>(2);
        DateOnly baseDate = new(2024, 2, 1);
        for (int pointIndex = 0; pointIndex < 2; pointIndex++)
        {
            DateOnly endpointDate = baseDate.AddDays(7 + pointIndex);
            int endpointRow = 8 + pointIndex;
            ImmutableArray<WindowExpectedSupportOperand>.Builder operands = ImmutableArray.CreateBuilder<WindowExpectedSupportOperand>(4);
            foreach (int configurationIndex in new[] { 0, 1 })
            {
                for (int stencilIndex = 0; stencilIndex < 2; stencilIndex++)
                {
                    int transformedIndex = 6 + stencilIndex;
                    DateOnly sourceDate = endpointDate.AddDays(stencilIndex - 1);
                    int sourceRow = endpointRow + stencilIndex - 1;
                    ObservationCoordinateMapping mapping = new(
                        transformedIndex,
                        sourceRow,
                        sourceDate,
                        new DateTimeOffset(endpointDate.Year, endpointDate.Month, endpointDate.Day, 20, 0, 0, TimeSpan.Zero),
                        null,
                        ObservationAvailabilityEvidence.RetrospectiveAvailabilityKnown);
                    operands.Add(new WindowExpectedSupportOperand(
                        configurationIndex,
                        6,
                        transformedIndex,
                        transformedIndex,
                        6.5m,
                        7,
                        mapping));
                }
            }
            string key = pointIndex == 0 ? "source:2024-02-01:7" : "source:2024-02-02:8";
            points.Add(new WindowExpectedSupportPoint(key, operands));
        }

        ImmutableArray<WindowExpectedSupportPoint> orderedPoints = points.ToImmutable();
        string identity = WindowSensitivityIdentity.CalculateExpectedSupportIdentity(
            "C01-W01-E01-E02-first-differences",
            WindowExpectedSupportRole.C01Pair,
            WindowSupportDomain.FirstDifferences,
            [0, 1],
            WindowExpectedSupportState.Available,
            null,
            orderedPoints);

        Assert.Equal(
            "aetherion.a2.window-common-support.v1:3fcc9487016b8365d8993a197f956554b9e3704767771248792ef74888a99364",
            identity);
    }

    [Fact]
    public void ExpectedSupportContract_RejectsIdentityThatDoesNotMatchItsContents()
    {
        Assert.Throws<ArgumentException>(() => new WindowExpectedComparisonSupport(
            "C01-W01-E01-E02-levels",
            WindowExpectedSupportRole.C01Pair,
            WindowSupportDomain.Levels,
            [0, 1],
            WindowExpectedSupportState.DefinedEmpty,
            null,
            [],
            "aetherion.a2.window-common-support.v1:" + new string('0', 64)));
    }

    [Fact]
    public void ResolvedSpecificationIdentity_BindsTerminalPolicyScheduleAndEffectiveResourcesButNotCulture()
    {
        WindowSensitivitySpecification baseline = CreateResolvedSpecification(includeTerminal: true, schedule: [
            new WindowSensitivityScheduledOrigin(0, new DateOnly(2024, 1, 2)),
            new WindowSensitivityScheduledOrigin(1, new DateOnly(2024, 1, 4)),
            new WindowSensitivityScheduledOrigin(2, new DateOnly(2024, 1, 5)),
        ]);
        WindowSensitivitySpecification withoutTerminal = CreateResolvedSpecification(includeTerminal: false, schedule: [
            new WindowSensitivityScheduledOrigin(0, new DateOnly(2024, 1, 2)),
            new WindowSensitivityScheduledOrigin(1, new DateOnly(2024, 1, 4)),
        ]);
        WindowSensitivitySpecification lowerBudget = CreateResolvedSpecification(
            includeTerminal: true,
            schedule: baseline.CandidateSchedule,
            resources: new WindowSensitivityResourcePolicy(
                maximumCandidateOrigins: 3,
                maximumConfigurationRecords: 48,
                maximumDiagnosticReferenceOccurrences: 50_000,
                maximumWarningReferenceOccurrences: 500_000));
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.Equal(baseline.SpecificationIdentity, CreateResolvedSpecification(includeTerminal: true, schedule: baseline.CandidateSchedule).SpecificationIdentity);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        Assert.NotEqual(baseline.SpecificationIdentity, withoutTerminal.SpecificationIdentity);
        Assert.NotEqual(baseline.SpecificationIdentity, lowerBudget.SpecificationIdentity);
        Assert.Equal(
            "aetherion.a2.window-sensitivity-specification.v1:0f8e68a91e99466cafc9c3cd09c0c4f1d46b8a8aedf8fe8145acbe59da88db67",
            baseline.SpecificationIdentity);
        Assert.Equal(WindowSensitivitySpecification.SchemaIdentifier + ":", baseline.SpecificationIdentity[..(WindowSensitivitySpecification.SchemaIdentifier.Length + 1)]);
    }

    [Fact]
    public void PopulationIdentity_HasIndependentMatrix16KnownAnswer()
    {
        string identity = WindowSensitivityIdentity.CalculatePopulationIdentity(
            "aetherion.a2.window-sensitivity-specification.v1:0f8e68a91e99466cafc9c3cd09c0c4f1d46b8a8aedf8fe8145acbe59da88db67",
            0,
            new DateOnly(2024, 1, 2),
            "P-MATRIX16-REALIZED",
            true);

        Assert.Equal(
            "aetherion.a2.window-sensitivity-population.v1:f8f15ab0775d16ac634993a0d3e740344390b76762cc3ed20328c03e39c68005",
            identity);
    }

    [Fact]
    public void ResourcePolicy_AcceptsLowerLimitsAndRejectsRaisingStructuralOrDiagnosticCaps()
    {
        WindowSensitivityResourcePolicy lower = new(
            maximumCandidateOrigins: 20,
            maximumExpandingFittingObservations: 300,
            maximumConfigurationRecords: 320,
            maximumDiagnosticReferenceOccurrences: 10_000,
            maximumWarningReferenceOccurrences: 100_000);

        Assert.True(lower.IsNoGreaterThan(new WindowSensitivityResourcePolicy()));
        Assert.Equal(100_000, WindowSensitivityResourcePolicy.HardMaximumDiagnosticReferenceOccurrences);
        Assert.Equal(1_000_000, WindowSensitivityResourcePolicy.HardMaximumWarningReferenceOccurrences);
        Assert.Throws<ArgumentOutOfRangeException>(() => new WindowSensitivityResourcePolicy(maximumCandidateOrigins: 257));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WindowSensitivityResourcePolicy(maximumExpandingFittingObservations: 601));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WindowSensitivityResourcePolicy(maximumDiagnosticReferenceOccurrences: 100_001));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WindowSensitivityResourcePolicy(maximumWarningReferenceOccurrences: 1_000_001));
    }

    [Fact]
    public void PopulationInventory_HasExactlyFiftySevenUniqueStableKeys()
    {
        Assert.Equal(57, WindowSensitivityPopulationKeys.FixedKeys.Length);
        Assert.Equal(57, WindowSensitivityPopulationKeys.FixedKeys.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(16, WindowSensitivityPopulationKeys.FixedKeys.Count(key => key.StartsWith("P-IND-", StringComparison.Ordinal)));
        Assert.Equal(4, WindowSensitivityPopulationKeys.FixedKeys.Count(key => key.StartsWith("P-C01-", StringComparison.Ordinal) && key.EndsWith("-FOURWAY", StringComparison.Ordinal)));
        Assert.Equal(12, WindowSensitivityPopulationKeys.FixedKeys.Count(key => key.StartsWith("P-C01-", StringComparison.Ordinal) && !key.EndsWith("-FOURWAY", StringComparison.Ordinal)));
        Assert.Equal(12, WindowSensitivityPopulationKeys.FixedKeys.Count(key => key.StartsWith("P-C02-", StringComparison.Ordinal)));
        Assert.Equal(12, WindowSensitivityPopulationKeys.FixedKeys.Count(key => key.StartsWith("P-C03-", StringComparison.Ordinal)));
        Assert.Equal("P-MATRIX16-REALIZED", WindowSensitivityPopulationKeys.FixedKeys[^1]);
        Assert.Equal(88, WindowExpectedSupportKeys.ForCandidate.Length);
    }

    private static WindowSensitivitySpecification CreateResolvedSpecification(
        bool includeTerminal,
        IEnumerable<WindowSensitivityScheduledOrigin> schedule,
        WindowSensitivityResourcePolicy? resources = null)
    {
        WindowSensitivitySpecificationRequest request = new(
            new DescriptiveExperimentSourceReference(
                "import-00000000000000000000000000000000",
                "aetherion.a1.historical-import.v1:" + new string('a', 64),
                new string('b', 64),
                new Instrument("US:NYSE:TEST", "TEST", "NYSE", "USD"),
                "test-source",
                "test-dataset",
                "NormalizedAdjustedClose",
                PriceAdjustmentPolicy.SplitAdjusted,
                null,
                "UnknownHistoricalAvailability",
                historicalEvidenceIndependentlyVerified: false),
            DescriptiveExperimentAdmissionMode.Retrospective,
            DescriptiveExperimentSpecification.RetrospectiveNullCutoffPolicyIdentifier,
            "us-equity",
            "1.0",
            [],
            ObservationGapPolicy.CompressEligibleObservations,
            true,
            new WindowSensitivityOriginScheduleRequest(
                new DateOnly(2024, 1, 2),
                new DateOnly(2024, 1, 5),
                2,
                new DateOnly(2024, 1, 5),
                includeTerminal),
            resources ?? new WindowSensitivityResourcePolicy(maximumCandidateOrigins: 3, maximumConfigurationRecords: 48),
            new DescriptiveExperimentNumericSettings(
                17,
                1e-10,
                1e-8,
                DescriptiveExperimentNumericSettings.RejectMissingValuePolicyIdentifier,
                DescriptiveExperimentNumericSettings.RejectInfiniteValuePolicyIdentifier,
                10_000,
                2 * DescriptiveExperimentNumericSettings.BytesPerMegabyte,
                1_000));
        return new WindowSensitivitySpecification(request, schedule, resources);
    }
}
