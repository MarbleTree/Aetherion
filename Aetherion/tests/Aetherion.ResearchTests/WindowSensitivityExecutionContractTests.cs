using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.ResearchTests;

public sealed class WindowSensitivityExecutionContractTests
{
    [Fact]
    public void ResourcePolicyBoundsMatchTheFixedExecutionInventory()
    {
        WindowSensitivityExecutionResourcePolicy policy = WindowSensitivityExecutionResourcePolicy.Default;

        Assert.Equal(4_096 * 5 + 3_072 + 24_576 + 1_872, policy.MaximumAdapterInvocations);
        Assert.Equal(4_096 * 10 + 3_072 + 24_576 + 1_872, policy.MaximumTensorSpaceOperations);
        Assert.Equal(1_281_024, policy.MaximumC03PrimaryPoints);
        Assert.True(new WindowSensitivityExecutionResourcePolicy(maximumAdapterInvocations: 100)
            .IsNoGreaterThan(policy));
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
            "aetherion.a2.window-sensitivity-result-content.v1:2b89d30b63431fcd4804666a059c6f38bc27d2aeebf82f804316423cb21ba191",
            identity);
    }
}
