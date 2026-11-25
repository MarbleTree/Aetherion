using Aetherion.Visualization;

namespace Aetherion.IntegrationTests;

public sealed class TrailingMovingAverageCalculatorTests
{
    [Fact]
    public void Calculate_Sma10UsesCurrentAndNinePreviousScheduledValues()
    {
        decimal?[] values = Enumerable.Range(1, 12).Select(value => (decimal?)value).ToArray();

        TrailingMovingAverageCalculation result = TrailingMovingAverageCalculator.Calculate(values, 10);

        Assert.Equal(12, result.Values.Length);
        Assert.All(result.Values.Take(9), Assert.Null);
        Assert.Equal(5.5m, result.Values[9]);
        Assert.Equal(6.5m, result.Values[10]);
        Assert.Equal(7.5m, result.Values[11]);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void Calculate_Sma20RequiresNineteenPriorValidScheduledValues()
    {
        decimal?[] values = Enumerable.Range(1, 25).Select(value => (decimal?)value).ToArray();

        TrailingMovingAverageCalculation result = TrailingMovingAverageCalculator.Calculate(values, 20);

        Assert.All(result.Values.Take(19), Assert.Null);
        Assert.Equal(10.5m, result.Values[19]);
        Assert.Equal(11.5m, result.Values[20]);
    }

    [Fact]
    public void Calculate_MissingScheduledObservationInvalidatesOnlyWindowsContainingIt()
    {
        decimal?[] values = Enumerable.Range(1, 31).Select(value => (decimal?)value).ToArray();
        values[15] = null;

        TrailingMovingAverageCalculation result = TrailingMovingAverageCalculator.Calculate(values, 10);

        Assert.Null(result.Values[15]);
        Assert.All(result.Values.Skip(15).Take(9), Assert.Null);
        Assert.Equal(21.5m, result.Values[25]);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void Calculate_DecimalOverflowLeavesAffectedAverageUndefinedAndDiagnosticVisible()
    {
        decimal?[] values = Enumerable.Repeat<decimal?>(decimal.MaxValue, 10).ToArray();

        TrailingMovingAverageCalculation result = TrailingMovingAverageCalculator.Calculate(values, 10);

        Assert.Null(result.Values[^1]);
        TrailingMovingAverageDiagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(9, diagnostic.SessionIndex);
        Assert.Equal("chart.sma_overflow", diagnostic.Code);
    }

    [Fact]
    public void Calculate_FutureMutationDoesNotAffectPriorHistoricalValues()
    {
        decimal?[] baseline = Enumerable.Range(1, 25).Select(value => (decimal?)value).ToArray();
        decimal?[] changedFuture = baseline.ToArray();
        changedFuture[20] = 900m;

        TrailingMovingAverageCalculation original = TrailingMovingAverageCalculator.Calculate(baseline, 10);
        TrailingMovingAverageCalculation changed = TrailingMovingAverageCalculator.Calculate(changedFuture, 10);

        Assert.Equal(original.Values.Take(20), changed.Values.Take(20));
        Assert.NotEqual(original.Values[20], changed.Values[20]);
    }

    [Fact]
    public void Calculate_RejectsUnsupportedPeriods()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TrailingMovingAverageCalculator.Calculate([1m, 2m], 5));
    }
}