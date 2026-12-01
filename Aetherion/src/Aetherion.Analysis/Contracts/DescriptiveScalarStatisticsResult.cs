using System.Collections.Immutable;

namespace Aetherion.Analysis.Contracts;

public sealed class DescriptiveScalarStatisticsResult
{
    internal DescriptiveScalarStatisticsResult(
        bool succeeded,
        int observationCount,
        string numericalUnit,
        double? mean,
        double? minimum,
        double? maximum,
        EffectiveDescriptiveNumericContext numericContext,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics,
        string? errorCode,
        string? errorMessage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(numericalUnit);
        ArgumentNullException.ThrowIfNull(numericContext);
        if (observationCount < 1
            || diagnostics.IsDefault
            || (succeeded && (errorCode is not null || errorMessage is not null
                || !mean.HasValue || !minimum.HasValue || !maximum.HasValue
                || !double.IsFinite(mean.Value) || !double.IsFinite(minimum.Value) || !double.IsFinite(maximum.Value)
                || minimum.Value > mean.Value || mean.Value > maximum.Value))
            || (!succeeded && (string.IsNullOrWhiteSpace(errorCode) || mean.HasValue || minimum.HasValue || maximum.HasValue)))
        {
            throw new ArgumentException("Scalar descriptive result state and summary values are inconsistent.");
        }

        Succeeded = succeeded;
        ObservationCount = observationCount;
        NumericalUnit = numericalUnit.Trim();
        Mean = mean;
        Minimum = minimum;
        Maximum = maximum;
        NumericContext = numericContext;
        Diagnostics = diagnostics;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        ErrorMessage = string.IsNullOrWhiteSpace(errorMessage) ? null : errorMessage.Trim();
    }

    public bool Succeeded { get; }
    public int ObservationCount { get; }
    public string NumericalUnit { get; }
    public double? Mean { get; }
    public double? Minimum { get; }
    public double? Maximum { get; }
    public EffectiveDescriptiveNumericContext NumericContext { get; }
    public ImmutableArray<DescriptiveNumericalDiagnostic> Diagnostics { get; }
    public string? ErrorCode { get; }
    public string? ErrorMessage { get; }
}