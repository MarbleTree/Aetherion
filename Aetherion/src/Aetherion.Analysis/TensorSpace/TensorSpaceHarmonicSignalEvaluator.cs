using Aetherion.Analysis.Contracts;
using TensorSpace.Core.Diagnostics;
using TensorSpace.Core.Execution;
using TensorSpace.SignalProcessing.Harmonic;

namespace Aetherion.Analysis.TensorSpace;

public sealed class TensorSpaceHarmonicSignalEvaluator : IHarmonicSignalEvaluator
{
    private readonly HarmonicModelEvaluator _evaluator;

    public TensorSpaceHarmonicSignalEvaluator()
        : this(new HarmonicModelEvaluator())
    {
    }

    public TensorSpaceHarmonicSignalEvaluator(HarmonicModelEvaluator evaluator)
    {
        _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
    }

    public NumericResult<HarmonicEvaluationResult> EvaluateMany(
        HarmonicModelSnapshot model,
        IReadOnlyList<double> sampleIndices,
        NumericContext context,
        bool allowExtrapolation = false)
    {
        HarmonicEvaluationOptions options = new(allowExtrapolation);
        return _evaluator.EvaluateMany(model, sampleIndices, context, options);
    }
}