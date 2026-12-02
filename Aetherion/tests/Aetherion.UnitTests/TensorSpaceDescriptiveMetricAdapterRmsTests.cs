using Aetherion.Analysis.Contracts;
using Aetherion.Analysis.TensorSpace;
using TensorSpace.Core.Execution;

namespace Aetherion.UnitTests;

public sealed class TensorSpaceDescriptiveMetricAdapterRmsTests
{
    [Fact]
    public void AnalyzeRmsPopulationDelegatesAndRetainsFiniteTensorSpaceResult()
    {
        DescriptiveScalarRmsResult result = TensorSpaceDescriptiveMetricAdapter.AnalyzeRmsPopulation(
            [3d, 4d], "unit", new NumericContext());

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(2, result.ObservationCount);
        Assert.Equal("unit", result.NumericalUnit);
        Assert.Equal(Math.Sqrt(12.5d), result.RootMeanSquare);
        Assert.Single(result.Diagnostics);
    }

    [Fact]
    public void AnalyzeRmsPopulationRejectsEmptyInputBeforeNumericalExecution()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TensorSpaceDescriptiveMetricAdapter.AnalyzeRmsPopulation(
            [], "unit", new NumericContext()));
    }
}
