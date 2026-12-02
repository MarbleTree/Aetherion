using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.ResearchTests;

public sealed class WindowSensitivityExecutionContractTests
{
    [Theory]
    [InlineData(600, 49_256, 89_842, 139_098)]
    [InlineData(345, 43_136, 69_442, 112_578)]
    [InlineData(256, 41_000, 62_322, 103_322)]
    public void FullEligibilitySupportFormulaMatchesCandidateBoundaries(int expandingCount, long retained, long construction, long combined)
    {
        Assert.Equal(retained, WindowSensitivitySupportAccounting.RetainedExpectedSupportOperandOccurrences(expandingCount));
        Assert.Equal(construction, WindowSensitivitySupportAccounting.CumulativeTemporarySupportIndexOperandOccurrences(expandingCount));
        Assert.Equal(combined, WindowSensitivitySupportAccounting.CombinedSupportOperandOccurrences(expandingCount));
    }

    [Fact]
    public void CohortSupportFormulaDistinguishesTheAccepted93And94OriginBoundary()
    {
        Assert.Equal(12_491_202, WindowSensitivitySupportAccounting.CombinedOccurrencesForOriginsEndingAt600(93));
        Assert.Equal(12_620_628, WindowSensitivitySupportAccounting.CombinedOccurrencesForOriginsEndingAt600(94));
        Assert.True(WindowSensitivitySupportAccounting.CombinedOccurrencesForOriginsEndingAt600(93)
            <= WindowSensitivitySupportAccounting.AcceptedCombinedSupportOperandLimit);
        Assert.True(WindowSensitivitySupportAccounting.CombinedOccurrencesForOriginsEndingAt600(94)
            > WindowSensitivitySupportAccounting.AcceptedCombinedSupportOperandLimit);
        Assert.Throws<ArgumentOutOfRangeException>(() => WindowSensitivitySupportAccounting.CombinedOccurrencesForOriginsEndingAt600(346));
    }

    [Fact]
    public void ResourcePolicyBoundsMatchTheFixedExecutionInventory()
    {
        WindowSensitivityExecutionResourcePolicy policy = WindowSensitivityExecutionResourcePolicy.Default;

        Assert.Equal(3_840, policy.MaximumC01MatchedRmsOperations);
        Assert.Equal(4_096 * 5 + 3_840 + 24_576 + 1_872, policy.MaximumAdapterInvocations);
        Assert.Equal(4_096 * 10 + 3_840 + 24_576 + 1_872, policy.MaximumTensorSpaceOperations);
        Assert.Equal(50_768, policy.MaximumAdapterInvocations);
        Assert.Equal(71_248, policy.MaximumTensorSpaceOperations);
        Assert.Equal(764_928, policy.MaximumC03PrimaryPoints);
        Assert.True(new WindowSensitivityExecutionResourcePolicy(maximumAdapterInvocations: 100)
            .IsNoGreaterThan(policy));
        Assert.True(new WindowSensitivityExecutionResourcePolicy(maximumC01MatchedRmsOperations: 0)
            .IsNoGreaterThan(policy));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WindowSensitivityExecutionResourcePolicy(maximumC01MatchedRmsOperations: 3_841));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WindowSensitivityExecutionResourcePolicy(maximumAdapterInvocations: 50_769));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WindowSensitivityExecutionResourcePolicy(maximumTensorSpaceOperations: 71_249));
        Assert.False(policy.IsNoGreaterThan(
            new WindowSensitivityExecutionResourcePolicy(maximumTensorSpaceOperations: 1)));
    }

    [Fact]
    public void C03SubtractionPreservesSignAndRejectsNonFiniteResults()
    {
        Assert.Equal(-7d, WindowSensitivityC03Point.CheckedSubtract(3d, 10d));
        Assert.Throws<ArithmeticException>(() => WindowSensitivityC03Point.CheckedSubtract(double.MaxValue, -double.MaxValue));
    }

    [Fact]
    public void EmptyResultContentIdentity_HasAnIndependentKnownAnswer()
    {
        string identity = WindowSensitivityExecutionIdentity.CalculateResultContentIdentity(
            "aetherion.test.numerical.v1:fixture-empty",
            WindowSensitivityExecutionLifecycleStatus.Completed,
            Array.Empty<WindowSensitivityCandidateExecution>(),
            Array.Empty<WindowSensitivityAggregateRecord>(),
            Array.Empty<string>());

        Assert.Equal(
            "aetherion.a2.window-sensitivity-result-content.v1:c6c06f2400faf5b4e6c8ca0b9bfd37c642be57be79cd6c7bdfd499ac1006db10",
            identity);
    }

    [Fact]
    public void PopulatedResultContentIdentity_BindsNumericalOperationEvidence()
    {
        WindowSensitivityNumericalOperationEvidence[] operations =
        [
            new WindowSensitivityNumericalOperationEvidence(
                -1,
                null,
                "fixture.aggregate.mean",
                WindowSensitivityNumericalOperationKind.AggregateStatistics,
                WindowSensitivityNumericalOperationStatus.AttemptedSucceeded,
                true,
                1,
                null,
                0,
                0),
        ];

        string identity = WindowSensitivityExecutionIdentity.CalculateResultContentIdentity(
            "aetherion.test.numerical.v1:fixture-populated",
            WindowSensitivityExecutionLifecycleStatus.Completed,
            Array.Empty<WindowSensitivityCandidateExecution>(),
            Array.Empty<WindowSensitivityAggregateRecord>(),
            Array.Empty<string>(),
            operationEvidence: operations);

        Assert.Equal(
            "aetherion.a2.window-sensitivity-result-content.v1:c5f06d20353b2e490836229c95a502132f67a04bda09027fb57c743aa5526d2d",
            identity);
        Assert.NotEqual(
            identity,
            WindowSensitivityExecutionIdentity.CalculateResultContentIdentity(
                "aetherion.test.numerical.v1:fixture-populated",
                WindowSensitivityExecutionLifecycleStatus.Completed,
                Array.Empty<WindowSensitivityCandidateExecution>(),
                Array.Empty<WindowSensitivityAggregateRecord>(),
                Array.Empty<string>(),
                operationEvidence:
                [
                    new WindowSensitivityNumericalOperationEvidence(
                        -1, null, "fixture.aggregate.mean",
                        WindowSensitivityNumericalOperationKind.AggregateStatistics,
                        WindowSensitivityNumericalOperationStatus.AttemptedSucceeded,
                        true, 2, null, 0, 0),
                ]));
        string failedOperationIdentity = WindowSensitivityExecutionIdentity.CalculateResultContentIdentity(
            "aetherion.test.numerical.v1:fixture-populated",
            WindowSensitivityExecutionLifecycleStatus.Completed,
            Array.Empty<WindowSensitivityCandidateExecution>(),
            Array.Empty<WindowSensitivityAggregateRecord>(),
            Array.Empty<string>(),
            operationEvidence:
            [
                new WindowSensitivityNumericalOperationEvidence(
                    -1, null, "fixture.aggregate.mean",
                    WindowSensitivityNumericalOperationKind.AggregateStatistics,
                    WindowSensitivityNumericalOperationStatus.AttemptedFailed,
                    true, 1, null, 0, 0),
            ]);
        Assert.NotEqual(identity, failedOperationIdentity);
    }
}
