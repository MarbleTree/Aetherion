using System.Collections.Immutable;

namespace Aetherion.Visualization;

public sealed record TrailingMovingAverageDiagnostic(int SessionIndex, string Code, string Message);

public sealed record TrailingMovingAverageCalculation(
    ImmutableArray<decimal?> Values,
    ImmutableArray<TrailingMovingAverageDiagnostic> Diagnostics);

public static class TrailingMovingAverageCalculator
{
    public static TrailingMovingAverageCalculation Calculate(
        IReadOnlyList<decimal?> scheduledSessionValues,
        int period,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scheduledSessionValues);
        if (period is not 10 and not 20)
        {
            throw new ArgumentOutOfRangeException(nameof(period), "Only SMA-10 and SMA-20 are supported by the replay display context.");
        }

        ImmutableArray<decimal?>.Builder averages = ImmutableArray.CreateBuilder<decimal?>(scheduledSessionValues.Count);
        ImmutableArray<TrailingMovingAverageDiagnostic>.Builder diagnostics = ImmutableArray.CreateBuilder<TrailingMovingAverageDiagnostic>();
        for (int index = 0; index < scheduledSessionValues.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (index + 1 < period)
            {
                averages.Add(null);
                continue;
            }

            decimal sum = 0;
            bool completeWindow = true;
            try
            {
                for (int windowIndex = index - period + 1; windowIndex <= index; windowIndex++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    decimal? value = scheduledSessionValues[windowIndex];
                    if (!value.HasValue)
                    {
                        completeWindow = false;
                        break;
                    }

                    sum = checked(sum + value.Value);
                }

                averages.Add(completeWindow ? checked(sum / period) : null);
            }
            catch (OverflowException)
            {
                averages.Add(null);
                diagnostics.Add(new TrailingMovingAverageDiagnostic(
                    index,
                    "chart.sma_overflow",
                    $"SMA-{period} is undefined at scheduled session index {index} because decimal arithmetic overflowed."));
            }
        }

        return new TrailingMovingAverageCalculation(averages.ToImmutable(), diagnostics.ToImmutable());
    }
}