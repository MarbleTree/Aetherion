using System.Collections.Immutable;

namespace Aetherion.Analysis.Contracts;

public sealed class DescriptiveScalarRmsResult
{
    internal DescriptiveScalarRmsResult(
        bool succeeded,
        int observationCount,
        string numericalUnit,
        double? rootMeanSquare,
        EffectiveDescriptiveNumericContext numericContext,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics,
        string? errorCode,
        string? errorMessage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(numericalUnit);
        ArgumentNullException.ThrowIfNull(numericContext);
        if (observationCount < 1
            || diagnostics.IsDefault
            || (succeeded && (errorCode is not null || errorMessage is not null || !rootMeanSquare.HasValue || !double.IsFinite(rootMeanSquare.Value)))
            || (!succeeded && (string.IsNullOrWhiteSpace(errorCode) || rootMeanSquare.HasValue)))
        {
            throw new ArgumentException("Scalar RMS result state and value are inconsistent.");
        }

        Succeeded = succeeded;
        ObservationCount = observationCount;
        NumericalUnit = numericalUnit.Trim();
        RootMeanSquare = rootMeanSquare;
        NumericContext = numericContext;
        Diagnostics = diagnostics;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        ErrorMessage = string.IsNullOrWhiteSpace(errorMessage) ? null : errorMessage.Trim();
    }

    public bool Succeeded { get; }
    public int ObservationCount { get; }
    public string NumericalUnit { get; }
    public double? RootMeanSquare { get; }
    public EffectiveDescriptiveNumericContext NumericContext { get; }
    public ImmutableArray<DescriptiveNumericalDiagnostic> Diagnostics { get; }
    public string? ErrorCode { get; }
    public string? ErrorMessage { get; }
}
