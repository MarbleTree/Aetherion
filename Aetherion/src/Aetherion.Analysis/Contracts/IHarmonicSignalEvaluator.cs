using TensorSpace.Core.Diagnostics;
using TensorSpace.Core.Execution;
using TensorSpace.SignalProcessing.Harmonic;

namespace Aetherion.Analysis.Contracts;

public interface IHarmonicSignalEvaluator
{
    NumericResult<HarmonicEvaluationResult> EvaluateMany(
        HarmonicModelSnapshot model,
        IReadOnlyList<double> sampleIndices,
        NumericContext context,
        bool allowExtrapolation = false);
}