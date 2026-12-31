using System.Numerics;
using Aetherion.Analysis.Scientific;

namespace Aetherion.FD5.Runner;

public static class Fd5SelectionEngine
{
    public static Fd5SelectionResult SelectAll(string fixtureId, IReadOnlyList<double> samples, IReadOnlyList<Complex> spectrum) =>
        FrequencyComponentSelector.SelectAll(fixtureId, samples, spectrum);

    public static double CoefficientThreshold(IReadOnlyList<double> samples) =>
        FrequencyComponentSelector.CoefficientThreshold(samples);

    public static Fd5SelectionResult SelectTopK(string fixtureId, IReadOnlyList<double> samples, IReadOnlyList<Complex> spectrum, int k) =>
        FrequencyComponentSelector.SelectTopK(fixtureId, samples, spectrum, k);

    public static Fd5SelectionResult SelectLowFrequencyBand(string fixtureId, IReadOnlyList<double> samples, IReadOnlyList<Complex> spectrum) =>
        FrequencyComponentSelector.SelectLowFrequencyBand(fixtureId, samples, spectrum);

    public static Fd5SelectionResult SelectCumulativeEnergy(string fixtureId, IReadOnlyList<double> samples, IReadOnlyList<Complex> spectrum, double target) =>
        FrequencyComponentSelector.SelectCumulativeEnergy(fixtureId, samples, spectrum, target);

    public static Fd5SelectionResult SelectKnownComponents(
        IReadOnlyList<double> samples,
        IReadOnlyList<Complex> spectrum,
        IReadOnlyList<Fd5KnownComponent> requested,
        string fixtureId) =>
        FrequencyComponentSelector.SelectKnownComponents(samples, spectrum, requested, fixtureId);

    public static Complex[] Reconstruct(IReadOnlyList<Complex> sourceSpectrum, IReadOnlySet<int> selectedPositiveBins) =>
        FrequencyComponentSelector.Reconstruct(sourceSpectrum, selectedPositiveBins);

    public static double WrapPhase(double angle) => FrequencyComponentSelector.WrapPhase(angle);
}
