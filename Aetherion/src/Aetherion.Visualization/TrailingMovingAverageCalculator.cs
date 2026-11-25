using System.Collections.Immutable;

namespace Aetherion.Visualization;

public sealed record TrailingMovingAverageDiagnostic(int ObservationIndex, string Code, string Message);

public sealed record TrailingMovingAverageCalculation(
    ImmutableArray<decimal?> Values,
    ImmutableArray<TrailingMovingAverageDiagnostic> Diagnostics);

public static class TrailingMovingAverageCalculator
{
    public static TrailingMovingAverageCalculation Calculate(
        IReadOnlyList<decimal> observationValues,
        int period,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(observationValues);
        if (period is not 10 and not 20)
        {
            throw new ArgumentOutOfRangeException(nameof(period), "Only SMA-10 and SMA-20 are supported by the replay display context.");
        }

        ImmutableArray<decimal?>.Builder averages = ImmutableArray.CreateBuilder<decimal?>(observationValues.Count);
        ImmutableArray<TrailingMovingAverageDiagnostic>.Builder diagnostics = ImmutableArray.CreateBuilder<TrailingMovingAverageDiagnostic>();
        for (int index = 0; index < observationValues.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (index + 1 < period)
            {
                averages.Add(null);
                continue;
            }

            decimal sum = 0;
            try
            {
                for (int windowIndex = index - period + 1; windowIndex <= index; windowIndex++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    sum = checked(sum + observationValues[windowIndex]);
                }

                averages.Add(checked(sum / period));
            }
            catch (OverflowException)
            {
                averages.Add(null);
                diagnostics.Add(new TrailingMovingAverageDiagnostic(
                    index,
                    "chart.sma_overflow",
                    $"MA-{period} is undefined at observation index {index} because decimal arithmetic overflowed."));
            }
        }

        return new TrailingMovingAverageCalculation(averages.ToImmutable(), diagnostics.ToImmutable());
    }
}