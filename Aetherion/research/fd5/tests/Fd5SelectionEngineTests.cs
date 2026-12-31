using System.Numerics;
using Aetherion.Analysis.Scientific;
using Aetherion.FD5.Runner;

namespace Aetherion.FD5.Tests;

public sealed class Fd5SelectionEngineTests
{
    [Fact]
    public void Cs0SelectsEveryOneSidedGroupIncludingDcAndNyquist()
    {
        double[] samples = [1, -1, 2, -2, 3, -3, 4, -4];
        Complex[] spectrum = CreateSpectrum(8,
            (0, new Complex(8, 0)),
            (1, new Complex(4, 1)),
            (2, new Complex(3, -2)),
            (4, new Complex(2, 0)));

        Fd5SelectionResult result = Fd5SelectionEngine.SelectAll("C03", samples, spectrum);
        Complex[] reconstruction = Fd5SelectionEngine.Reconstruct(spectrum,
            result.Components.Where(component => component.IsSelected).Select(component => component.PositiveBinIndex).ToHashSet());

        Assert.Equal("available", result.Status);
        Assert.Equal(5, result.EligibleCount);
        Assert.Equal(5, result.SelectedCount);
        Assert.All(result.Components, component =>
        {
            Assert.True(component.IsEligible);
            Assert.True(component.IsSelected);
            Assert.Equal("eligible", component.EligibilityReason);
        });
        Assert.Equal(DirectIdft(spectrum), reconstruction);
    }

    [Fact]
    public void TopKUsesLowerPositiveBinForEqualAmplitudeTie()
    {
        double[] samples = new double[8];
        Complex[] spectrum = CreateSpectrum(8, (1, new Complex(4, 0)), (2, new Complex(4, 0)));

        Fd5SelectionResult result = Fd5SelectionEngine.SelectTopK("C03", samples, spectrum, 1);

        Assert.Equal("available", result.Status);
        Assert.Equal(1, result.SelectedCount);
        Assert.Equal(1, Assert.Single(result.Components, component => component.IsSelected).PositiveBinIndex);
        Assert.Equal("ranked_beyond_requested_count", result.Components.Single(component => component.PositiveBinIndex == 2).SelectionReason);
    }

    [Fact]
    public void TopKExcludesNumericalZerosAndReportsInsufficientComponents()
    {
        double[] samples = new double[8];
        Complex[] spectrum = CreateSpectrum(8, (1, Complex.Zero));

        Fd5SelectionResult result = Fd5SelectionEngine.SelectTopK("C03", samples, spectrum, 2);

        Assert.Equal("insufficient_components", result.Status);
        Assert.Equal(0, result.SelectedCount);
        Assert.Equal(0, result.EligibleCount);
        Assert.All(result.Components.Where(component => component.PositiveBinIndex > 0 && component.ComponentKind == "conjugate_pair"),
            component => Assert.Equal("below_numerical_zero_threshold", component.EligibilityReason));
    }

    [Fact]
    public void LowFrequencyBandIncludesTwoOverNAndExcludesDcAndNyquist()
    {
        double[] samples = Enumerable.Repeat(1d, 8).ToArray();
        Complex[] spectrum = CreateSpectrum(8,
            (0, new Complex(8, 0)),
            (2, new Complex(3, 0)),
            (3, new Complex(5, 0)),
            (4, new Complex(8, 0)));

        Fd5SelectionResult result = Fd5SelectionEngine.SelectLowFrequencyBand("C03", samples, spectrum);

        Assert.Equal("available", result.Status);
        Assert.Equal(new[] { 2 }, result.Components.Where(component => component.IsSelected).Select(component => component.PositiveBinIndex));
        Assert.Equal("excluded_dc", result.Components[0].EligibilityReason);
        Assert.Equal("excluded_nyquist", result.Components.Single(component => component.PositiveBinIndex == 4).EligibilityReason);
        Assert.Equal("outside_frequency_band", result.Components.Single(component => component.PositiveBinIndex == 3).EligibilityReason);
    }

    [Fact]
    public void CumulativeEnergyUsesInteriorDenominatorAndShortestBoundaryPrefix()
    {
        double[] samples = Enumerable.Repeat(1d, 8).ToArray();
        Complex[] spectrum = CreateSpectrum(8, (0, new Complex(8, 0)), (1, new Complex(4, 0)), (2, new Complex(2, 0)), (4, new Complex(8, 0)));

        Fd5SelectionResult result = Fd5SelectionEngine.SelectCumulativeEnergy("C07", samples, spectrum, 0.8);

        Assert.Equal("available", result.Status);
        Assert.Equal(5d, result.EligibleEnergy);
        Assert.Equal(4d, result.SelectedEnergy);
        Assert.Equal(0.8d, result.SelectedEnergyRetention);
        Assert.Equal(0.5d, result.TotalEnergyRetention);
        Assert.Equal(1, result.MinimumPrefixCount);
        Assert.Equal(new[] { 1 }, result.Components.Where(component => component.IsSelected).Select(component => component.PositiveBinIndex));
        Assert.Equal(8d, result.ExcludedDcEnergy);
    }

    [Fact]
    public void CumulativeEnergyReturnsExplicitZeroEligibleEnergyStatus()
    {
        double[] samples = Enumerable.Repeat(1d, 8).ToArray();
        Complex[] spectrum = CreateSpectrum(8, (0, new Complex(8, 0)));

        Fd5SelectionResult result = Fd5SelectionEngine.SelectCumulativeEnergy("C07", samples, spectrum, 0.9);

        Assert.Equal("zero_eligible_energy", result.Status);
        Assert.Equal(0, result.SelectedCount);
        Assert.Null(result.SelectedEnergyRetention);
        Assert.Equal("unavailable_zero_denominator", result.SelectedEnergyRetentionStatus);
    }

    [Fact]
    public void OddAndEvenLengthsHaveCorrectNyquistCandidateRules()
    {
        double[] oddSamples = new double[7];
        Fd5SelectionResult odd = Fd5SelectionEngine.SelectTopK("C09", oddSamples,
            CreateSpectrum(7, (3, Complex.One)), 1);
        double[] evenSamples = new double[8];
        Fd5SelectionResult even = Fd5SelectionEngine.SelectTopK("C03", evenSamples,
            CreateSpectrum(8, (1, Complex.One), (4, new Complex(8, 0))), 1);

        Assert.Contains(odd.Components, component => component.PositiveBinIndex == 3 && component.ComponentKind == "conjugate_pair");
        Assert.DoesNotContain(odd.Components, component => component.ComponentKind == "nyquist");
        Assert.Equal("excluded_nyquist", even.Components.Single(component => component.PositiveBinIndex == 4).EligibilityReason);
        Assert.Equal(1, even.SelectedCount);
    }

    [Fact]
    public void Cs4SeparatesExactCoverageFromOffBinRequests()
    {
        double[] samples = Enumerable.Range(0, 8)
            .Select(index => Math.Cos(2 * Math.PI * index / 8) + Math.Cos(2 * Math.PI * 3 * index / 16))
            .ToArray();
        Complex[] spectrum = DirectDft(samples);
        Fd5KnownComponent[] requested =
        [
            new("exact", 1, 8, 1, 0),
            new("off", 3, 16, 1, 0),
        ];

        Fd5SelectionResult result = Fd5SelectionEngine.SelectKnownComponents(samples, spectrum, requested, "A01");

        Assert.Equal("partial", result.Status);
        Assert.Equal("exact_bin", result.KnownCoverage[0].RepresentabilityStatus);
        Assert.True(result.KnownCoverage[0].IsSelected);
        Assert.Equal("off_bin", result.KnownCoverage[1].RepresentabilityStatus);
        Assert.Equal("unavailable_off_bin_component", result.KnownCoverage[1].Status);
    }

    [Fact]
    public void Cs4ReportsUnavailableCoverageWithoutRejectingEmptyReconstruction()
    {
        Fd5KnownComponent requested = new("off-bin", 5, 64, 1, 0);
        Fd5SelectionResult result = Fd5SelectionEngine.SelectKnownComponents(new double[32], CreateSpectrum(32), [requested], "C09");
        Complex[] reconstruction = Fd5SelectionEngine.Reconstruct(CreateSpectrum(32), new HashSet<int>());

        Assert.Equal("unavailable", result.Status);
        Assert.Equal("unavailable_off_bin_component", Assert.Single(result.KnownCoverage).Status);
        Assert.All(reconstruction, value => Assert.Equal(Complex.Zero, value));
    }

    [Fact]
    public void Cs4MarksExactButNumericallyZeroRequestUnavailable()
    {
        Fd5KnownComponent requested = new("zero", 1, 8, 1, 0);
        Fd5SelectionResult result = Fd5SelectionEngine.SelectKnownComponents(new double[8], CreateSpectrum(8), [requested], "A01");

        Assert.Equal("unavailable", result.Status);
        Assert.Equal("exact_bin", Assert.Single(result.KnownCoverage).RepresentabilityStatus);
        Assert.Equal("unavailable_numerically_ineligible", result.KnownCoverage[0].Status);
        Assert.Equal(0, result.SelectedCount);
    }

    [Fact]
    public void BrokenConjugatePairIsRejectedRatherThanSnappedOrDropped()
    {
        Complex[] spectrum = CreateSpectrum(8, (1, new Complex(2, 1)));
        spectrum[7] = new Complex(2, 0);

        Assert.Throws<InvalidDataException>(() => Fd5SelectionEngine.SelectTopK("C03", new double[8], spectrum, 1));
    }

    [Fact]
    public void MissingSpectrumSupportIsRejected()
    {
        Assert.Throws<ArgumentException>(() => Fd5SelectionEngine.SelectTopK("C03", new double[8], new Complex[7], 1));
    }

    [Fact]
    public void InversePreservesSelectedComplexPairAndZerosOmittedBins()
    {
        Complex[] spectrum = CreateSpectrum(8, (1, new Complex(4, 2)), (2, new Complex(9, -3)));

        Complex[] actual = Fd5SelectionEngine.Reconstruct(spectrum, new HashSet<int> { 1 });
        Complex[] expected = DirectIdft(CreateSpectrum(8, (1, new Complex(4, 2))));

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Cs4RejectsDuplicateAndMissingComponentIdentities()
    {
        double[] samples = new double[8];
        Complex[] spectrum = CreateSpectrum(8, (1, Complex.One));
        Fd5KnownComponent duplicateFrequency = new("first", 1, 8, 1, 0);
        Fd5KnownComponent sameFrequency = new("second", 2, 16, 1, 0);

        Assert.Throws<ArgumentException>(() => Fd5SelectionEngine.SelectKnownComponents(samples, spectrum, [duplicateFrequency, sameFrequency], "C03"));
        Assert.Throws<ArgumentException>(() => Fd5SelectionEngine.SelectKnownComponents(samples, spectrum, [], "C03"));
    }

    private static Complex[] CreateSpectrum(int length, params (int Bin, Complex Coefficient)[] values)
    {
        Complex[] spectrum = new Complex[length];
        foreach ((int bin, Complex coefficient) in values)
        {
            spectrum[bin] = coefficient;
            if (bin != 0 && !(length % 2 == 0 && bin == length / 2))
            {
                spectrum[length - bin] = Complex.Conjugate(coefficient);
            }
        }

        return spectrum;
    }

    private static Complex[] DirectDft(IReadOnlyList<double> samples)
    {
        Complex[] result = new Complex[samples.Count];
        for (int bin = 0; bin < samples.Count; bin++)
        {
            Complex sum = Complex.Zero;
            for (int sample = 0; sample < samples.Count; sample++)
            {
                double angle = -2 * Math.PI * bin * sample / samples.Count;
                sum += samples[sample] * new Complex(Math.Cos(angle), Math.Sin(angle));
            }

            result[bin] = sum;
        }

        return result;
    }

    private static Complex[] DirectIdft(IReadOnlyList<Complex> spectrum)
    {
        Complex[] result = new Complex[spectrum.Count];
        for (int sample = 0; sample < spectrum.Count; sample++)
        {
            Complex sum = Complex.Zero;
            for (int bin = 0; bin < spectrum.Count; bin++)
            {
                double angle = 2 * Math.PI * bin * sample / spectrum.Count;
                sum += spectrum[bin] * new Complex(Math.Cos(angle), Math.Sin(angle));
            }

            result[sample] = sum / spectrum.Count;
        }

        return result;
    }
}
