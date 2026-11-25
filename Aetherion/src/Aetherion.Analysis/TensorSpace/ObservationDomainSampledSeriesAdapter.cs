using Aetherion.Analysis.Contracts;
using TensorSpace.Core.Data;

namespace Aetherion.Analysis.TensorSpace;

public static class ObservationDomainSampledSeriesAdapter
{
    public const string SampleIntervalUnit = "observation";

    public static SampledSeries ToFittingSeries(
        ObservationDomainSeries series,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(series);
        cancellationToken.ThrowIfCancellationRequested();
        if (series.FittingValues.IsEmpty || series.FittingValues.Length != series.FittingCoordinates.Length)
        {
            throw new ObservationDomainSampleConversionException(
                "aetherion.analysis.observation_domain.invalid_series",
                "A nonempty fitting series with aligned coordinates is required.");
        }

        double[] samples = new double[series.FittingValues.Length];
        for (int index = 0; index < samples.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            decimal sourceValue = series.FittingValues[index];
            if (sourceValue <= 0)
            {
                throw new ObservationDomainSampleConversionException(
                    "aetherion.analysis.observation_domain.invalid_numeric_input",
                    $"Fitting value at observation coordinate {index} must be positive.",
                    index);
            }

            double converted = decimal.ToDouble(sourceValue);
            if (!double.IsFinite(converted))
            {
                throw new ObservationDomainSampleConversionException(
                    "aetherion.analysis.observation_domain.non_finite_conversion",
                    $"Fitting value at observation coordinate {index} did not convert to a finite binary64 value.",
                    index);
            }

            samples[index] = converted;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SampledSeries(
            samples,
            TimeAxis.CreateUniform(samples.Length, 1, SampleIntervalUnit),
            series.Metadata.NumericalUnit);
    }
}

public sealed class ObservationDomainSampleConversionException : Exception
{
    public ObservationDomainSampleConversionException(string code, string message, int? observationCoordinate = null)
        : base(message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        if (observationCoordinate is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(observationCoordinate));
        }

        Code = code.Trim();
        ObservationCoordinate = observationCoordinate;
    }

    public string Code { get; }

    public int? ObservationCoordinate { get; }
}