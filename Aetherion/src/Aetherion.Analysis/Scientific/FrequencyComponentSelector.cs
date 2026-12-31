using System.Numerics;

namespace Aetherion.Analysis.Scientific;

public sealed record Fd5KnownComponent(
    string Id,
    int FrequencyNumerator,
    int FrequencyDenominator,
    double Amplitude,
    double PhaseRadians);

public sealed record Fd5SelectionComponent(
    string ComponentGroupId,
    int PositiveBinIndex,
    int? ConjugateBinIndex,
    string ComponentKind,
    Complex PositiveCoefficient,
    Complex? ConjugateCoefficient,
    double OneSidedAmplitude,
    double Energy,
    bool IsEligible,
    string EligibilityReason,
    int? Rank,
    bool IsSelected,
    string SelectionReason,
    string TieBreakKey);

public sealed record Fd5KnownComponentCoverage(
    Fd5KnownComponent Requested,
    string RepresentabilityStatus,
    int? PositiveBinIndex,
    bool IsSelected,
    double? ObservedAmplitude,
    double? ObservedPhaseRadians,
    double? AmplitudeError,
    double? WrappedPhaseError,
    string Status,
    string Reason);

public sealed record Fd5SelectionResult(
    string Status,
    IReadOnlyList<Fd5SelectionComponent> Components,
    IReadOnlyList<Fd5KnownComponentCoverage> KnownCoverage,
    int RequestedCount,
    int EligibleCount,
    int SelectedCount,
    double EligibleEnergy,
    double SelectedEnergy,
    double? SelectedEnergyRetention,
    string SelectedEnergyRetentionStatus,
    double TotalSpectrumEnergy,
    double TotalTimeDomainEnergy,
    double? TotalEnergyRetention,
    string TotalEnergyRetentionStatus,
    double ExcludedDcEnergy,
    double ExcludedNyquistEnergy,
    double CumulativeEnergy,
    double? ThresholdEnergy,
    int? MinimumPrefixCount);

public static class FrequencyComponentSelector
{
    private const double Epsilon = 2.2204460492503130808472633361816e-16;

    public static Fd5SelectionResult SelectAll(string fixtureId, IReadOnlyList<double> samples, IReadOnlyList<Complex> spectrum)
    {
        List<Group> groups = CreateGroups(fixtureId, samples, spectrum);
        double threshold = CoefficientThreshold(samples);
        HashSet<int> selected = groups.Select(group => group.PositiveBinIndex).ToHashSet();
        return CreateResult(samples, groups, groups, selected, "available", 0, null, 0, null, threshold, "CS0");
    }

    public static double CoefficientThreshold(IReadOnlyList<double> samples)
    {
        ArgumentNullException.ThrowIfNull(samples);
        if (samples.Count == 0 || samples.Any(value => !double.IsFinite(value)))
        {
            throw new ArgumentException("Selection requires a nonempty finite real signal.", nameof(samples));
        }

        return 64 * Epsilon * samples.Count * Math.Max(1, samples.Sum(Math.Abs));
    }

    public static Fd5SelectionResult SelectTopK(string fixtureId, IReadOnlyList<double> samples, IReadOnlyList<Complex> spectrum, int k)
    {
        if (k <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(k), "K must be positive.");
        }

        List<Group> groups = CreateGroups(fixtureId, samples, spectrum);
        double threshold = CoefficientThreshold(samples);
        List<Group> eligible = groups.Where(group => group.Kind == "conjugate_pair" && group.Coefficient.Magnitude > threshold)
            .OrderByDescending(group => 2 * group.Coefficient.Magnitude / samples.Count)
            .ThenBy(group => group.PositiveBinIndex)
            .ThenBy(group => group.ConjugateBinIndex)
            .ToList();
        HashSet<int> selected = eligible.Take(k).Select(group => group.PositiveBinIndex).ToHashSet();
        string status = eligible.Count < k ? "insufficient_components" : "available";
        return CreateResult(samples, groups, eligible, selected, status, k, null, 0, null, threshold, "CS1");
    }

    public static Fd5SelectionResult SelectLowFrequencyBand(string fixtureId, IReadOnlyList<double> samples, IReadOnlyList<Complex> spectrum)
    {
        List<Group> groups = CreateGroups(fixtureId, samples, spectrum);
        double threshold = CoefficientThreshold(samples);
        List<Group> eligible = groups.Where(group => group.Kind == "conjugate_pair" && group.Coefficient.Magnitude > threshold
                && group.PositiveBinIndex <= 2)
            .OrderBy(group => group.PositiveBinIndex)
            .ToList();
        HashSet<int> selected = eligible.Select(group => group.PositiveBinIndex).ToHashSet();
        string status = selected.Count == 0 ? "no_eligible_components" : "available";
        return CreateResult(samples, groups, eligible, selected, status, 0, null, 0, null, threshold, "CS2");
    }

    public static Fd5SelectionResult SelectCumulativeEnergy(string fixtureId, IReadOnlyList<double> samples, IReadOnlyList<Complex> spectrum, double target)
    {
        if (!double.IsFinite(target) || target <= 0 || target > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(target), "Cumulative-energy target must be finite and in (0,1].");
        }

        List<Group> groups = CreateGroups(fixtureId, samples, spectrum);
        double threshold = CoefficientThreshold(samples);
        List<Group> eligible = groups.Where(group => group.Kind == "conjugate_pair" && group.Coefficient.Magnitude > threshold)
            .OrderByDescending(group => group.Energy)
            .ThenBy(group => group.PositiveBinIndex)
            .ThenBy(group => group.ConjugateBinIndex)
            .ToList();
        double eligibleEnergy = eligible.Sum(group => group.Energy);
        if (eligibleEnergy == 0)
        {
            return CreateResult(samples, groups, eligible, new HashSet<int>(), "zero_eligible_energy", 0, target, 0, 0, threshold, "CS3");
        }

        double targetEnergy = target * eligibleEnergy;
        double cumulativeEnergy = 0;
        List<Group> prefix = [];
        foreach (Group group in eligible)
        {
            prefix.Add(group);
            cumulativeEnergy += group.Energy;
            if (cumulativeEnergy >= targetEnergy)
            {
                break;
            }
        }

        return CreateResult(samples, groups, eligible, prefix.Select(group => group.PositiveBinIndex).ToHashSet(), "available", 0, target, cumulativeEnergy, prefix.Count, threshold, "CS3");
    }

    public static Fd5SelectionResult SelectKnownComponents(
        IReadOnlyList<double> samples,
        IReadOnlyList<Complex> spectrum,
        IReadOnlyList<Fd5KnownComponent> requested,
        string fixtureId)
    {
        ArgumentNullException.ThrowIfNull(requested);
        if (requested.Count == 0 || requested.Select(component => component.Id).Distinct(StringComparer.Ordinal).Count() != requested.Count)
        {
            throw new ArgumentException("CS4 requires a nonempty set of uniquely identified known components.", nameof(requested));
        }

        foreach (Fd5KnownComponent component in requested)
        {
            if (component.FrequencyNumerator <= 0 || component.FrequencyDenominator <= 0
                || 2L * component.FrequencyNumerator >= component.FrequencyDenominator
                || !double.IsFinite(component.Amplitude) || component.Amplitude <= 0 || !double.IsFinite(component.PhaseRadians))
            {
                throw new ArgumentException($"Known component '{component.Id}' has invalid frozen parameters.", nameof(requested));
            }
        }

        if (requested.Select(component => NormalizeFrequency(component.FrequencyNumerator, component.FrequencyDenominator))
            .Distinct().Count() != requested.Count)
        {
            throw new ArgumentException("CS4 known-component frequencies must be unique.", nameof(requested));
        }

        List<Group> groups = CreateGroups(fixtureId, samples, spectrum);
        double threshold = CoefficientThreshold(samples);
        Dictionary<int, Group> byBin = groups.Where(group => group.Kind == "conjugate_pair")
            .ToDictionary(group => group.PositiveBinIndex);
        HashSet<int> selected = [];
        List<Fd5KnownComponentCoverage> coverage = [];
        foreach (Fd5KnownComponent component in requested)
        {
            long scaled = (long)component.FrequencyNumerator * samples.Count;
            if (scaled % component.FrequencyDenominator != 0)
            {
                coverage.Add(new(component, "off_bin", null, false, null, null, null, null,
                    "unavailable_off_bin_component", "requested frequency is not an exact FFT bin"));
                continue;
            }

            int bin = checked((int)(scaled / component.FrequencyDenominator));
            if (bin <= 0 || bin >= samples.Count / 2 || !byBin.TryGetValue(bin, out Group? group))
            {
                throw new InvalidDataException($"Known component '{component.Id}' does not map to a supported interior pair.");
            }

            if (group.Coefficient.Magnitude <= threshold)
            {
                coverage.Add(new(component, "exact_bin", bin, false, null, null, null, null,
                    "unavailable_numerically_ineligible", "exact-bin coefficient is at or below tauX"));
                continue;
            }

            selected.Add(bin);
            double observedAmplitude = 2 * group.Coefficient.Magnitude / samples.Count;
            double observedPhase = group.Coefficient.Phase;
            coverage.Add(new(component, "exact_bin", bin, true, observedAmplitude, observedPhase,
                observedAmplitude - component.Amplitude, WrapPhase(observedPhase - component.PhaseRadians), "available", "exact-bin coefficient diagnostic"));
        }

        int selectedKnownCount = coverage.Count(row => row.IsSelected);
        string status = selectedKnownCount == 0 ? "unavailable"
            : selectedKnownCount == requested.Count ? "complete" : "partial";
        HashSet<int> requestedBins = coverage.Where(row => row.PositiveBinIndex.HasValue)
            .Select(row => row.PositiveBinIndex!.Value).ToHashSet();
        List<Group> eligibleGroups = groups.Where(group => selected.Contains(group.PositiveBinIndex)).ToList();
        return CreateResult(samples, groups, eligibleGroups, selected, status, requested.Count, null, 0, null, threshold, "CS4", coverage, requestedBins);
    }

    public static Complex[] Reconstruct(IReadOnlyList<Complex> sourceSpectrum, IReadOnlySet<int> selectedPositiveBins)
    {
        ArgumentNullException.ThrowIfNull(sourceSpectrum);
        ArgumentNullException.ThrowIfNull(selectedPositiveBins);
        if (sourceSpectrum.Count == 0)
        {
            throw new ArgumentException("Spectrum must not be empty.", nameof(sourceSpectrum));
        }

        int n = sourceSpectrum.Count;
        Complex[] selected = new Complex[n];
        foreach (int bin in selectedPositiveBins)
        {
            if (bin < 0 || bin > n / 2)
            {
                throw new InvalidDataException($"Selected bin {bin} is outside the one-sided spectrum.");
            }

            selected[bin] = sourceSpectrum[bin];
            bool singleton = bin == 0 || n % 2 == 0 && bin == n / 2;
            if (!singleton)
            {
                selected[n - bin] = sourceSpectrum[n - bin];
            }
        }

        Complex[] result = new Complex[n];
        for (int sample = 0; sample < n; sample++)
        {
            Complex sum = Complex.Zero;
            for (int bin = 0; bin < n; bin++)
            {
                double angle = 2 * Math.PI * bin * sample / n;
                sum += selected[bin] * new Complex(Math.Cos(angle), Math.Sin(angle));
            }

            result[sample] = sum / n;
        }

        return result;
    }

    public static double WrapPhase(double angle)
    {
        double wrapped = (angle + Math.PI) % (2 * Math.PI);
        if (wrapped < 0)
        {
            wrapped += 2 * Math.PI;
        }

        return wrapped - Math.PI;
    }

    private static (int Numerator, int Denominator) NormalizeFrequency(int numerator, int denominator)
    {
        int divisor = GreatestCommonDivisor(numerator, denominator);
        return (numerator / divisor, denominator / divisor);
    }

    private static int GreatestCommonDivisor(int left, int right)
    {
        while (right != 0)
        {
            (left, right) = (right, left % right);
        }

        return left;
    }

    private static Fd5SelectionResult CreateResult(
        IReadOnlyList<double> samples,
        IReadOnlyList<Group> groups,
        IReadOnlyList<Group> eligible,
        IReadOnlySet<int> selected,
        string status,
        int requestedCount,
        double? target,
        double cumulativeEnergy,
        int? minimumPrefixCount,
        double threshold,
        string selectorId,
        IReadOnlyList<Fd5KnownComponentCoverage>? knownCoverage = null,
        IReadOnlySet<int>? requestedBins = null)
    {
        double eligibleEnergy = eligible.Sum(group => group.Energy);
        double selectedEnergy = groups.Where(group => selected.Contains(group.PositiveBinIndex)).Sum(group => group.Energy);
        double totalSpectrumEnergy = groups.Sum(group => group.Energy);
        double totalTimeEnergy = samples.Sum(value => value * value);
        double? selectedRetention = eligibleEnergy == 0 ? null : selectedEnergy / eligibleEnergy;
        double? totalRetention = totalTimeEnergy == 0 ? null : selectedEnergy / totalTimeEnergy;
        Dictionary<int, int> rank = eligible.Select((group, index) => (group.PositiveBinIndex, Rank: index + 1))
            .ToDictionary(item => item.PositiveBinIndex, item => item.Rank);
        List<Fd5SelectionComponent> decisions = groups.Select(group =>
        {
            bool isEligible = eligible.Any(candidate => candidate.PositiveBinIndex == group.PositiveBinIndex);
            bool isSelected = selected.Contains(group.PositiveBinIndex);
            string eligibilityReason = selectorId == "CS0"
                ? "eligible"
                : selectorId == "CS4"
                ? requestedBins!.Contains(group.PositiveBinIndex)
                    ? group.Coefficient.Magnitude <= threshold ? "below_numerical_zero_threshold" : "eligible"
                    : "not_requested_known_component"
                : group.PositiveBinIndex == 0 ? "excluded_dc"
                : group.Kind == "nyquist" ? "excluded_nyquist"
                : group.Coefficient.Magnitude <= threshold ? "below_numerical_zero_threshold"
                : selectorId == "CS2" && group.PositiveBinIndex > 2 ? "outside_frequency_band"
                : "eligible";
            string selectionReason = isSelected ? "selected"
                : !isEligible ? "ineligible"
                : selectorId == "CS3" ? "below_cumulative_prefix"
                : selectorId == "CS1" ? "ranked_beyond_requested_count"
                : "not_selected";
            int? conjugate = group.ConjugateBinIndex < 0 ? null : group.ConjugateBinIndex;
            string groupId = $"CG/{group.FixtureId}/K{group.PositiveBinIndex}";
            string tieBreakKey = selectorId switch
            {
                "CS0" => $"bin-asc:bin-{group.PositiveBinIndex:D6}",
                "CS1" => $"amplitude-desc:{group.OneSidedAmplitude.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}:bin-{group.PositiveBinIndex:D6}",
                "CS2" => $"frequency-asc:bin-{group.PositiveBinIndex:D6}",
                "CS3" => $"energy-desc:{group.Energy.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}:bin-{group.PositiveBinIndex:D6}",
                _ => $"requested-frequency-asc:bin-{group.PositiveBinIndex:D6}",
            };
            return new Fd5SelectionComponent(groupId, group.PositiveBinIndex, conjugate, group.Kind,
                group.Coefficient, group.ConjugateCoefficient, group.OneSidedAmplitude, group.Energy,
                isEligible, eligibilityReason, rank.TryGetValue(group.PositiveBinIndex, out int value) ? value : null,
                isSelected, selectionReason, tieBreakKey);
        }).ToList();
        double excludedDc = groups.Single(group => group.PositiveBinIndex == 0).Energy;
        double excludedNyquist = groups.SingleOrDefault(group => group.Kind == "nyquist")?.Energy ?? 0;
        return new Fd5SelectionResult(status, decisions, knownCoverage ?? [], requestedCount, eligible.Count,
            selected.Count, eligibleEnergy, selectedEnergy, selectedRetention,
            eligibleEnergy == 0 ? "unavailable_zero_denominator" : "available", totalSpectrumEnergy, totalTimeEnergy,
            totalRetention, totalTimeEnergy == 0 ? "unavailable_zero_denominator" : "available", excludedDc,
            excludedNyquist, cumulativeEnergy, target.HasValue ? target.Value * eligibleEnergy : null, minimumPrefixCount);
    }

    private static List<Group> CreateGroups(string fixtureId, IReadOnlyList<double> samples, IReadOnlyList<Complex> spectrum)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fixtureId);
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(spectrum);
        if (samples.Count < 2 || spectrum.Count != samples.Count || spectrum.Any(value => !double.IsFinite(value.Real) || !double.IsFinite(value.Imaginary)))
        {
            throw new ArgumentException("Samples and a finite full signed spectrum must have matching support.");
        }

        double tolerance = CoefficientThreshold(samples);
        List<Group> groups = [];
        for (int bin = 0; bin <= samples.Count / 2; bin++)
        {
            bool dc = bin == 0;
            bool nyquist = samples.Count % 2 == 0 && bin == samples.Count / 2;
            Complex coefficient = spectrum[bin];
            if (dc || nyquist)
            {
                if (Math.Abs(coefficient.Imaginary) > tolerance)
                {
                    throw new InvalidDataException($"Self-conjugate endpoint bin {bin} is materially complex.");
                }

                groups.Add(new(fixtureId, bin, -1, dc ? "dc" : "nyquist", coefficient, null,
                    dc || nyquist ? coefficient.Magnitude / samples.Count : 2 * coefficient.Magnitude / samples.Count,
                    coefficient.Magnitude * coefficient.Magnitude / samples.Count));
                continue;
            }

            int partner = samples.Count - bin;
            if (Complex.Abs(spectrum[partner] - Complex.Conjugate(coefficient)) > tolerance)
            {
                throw new InvalidDataException($"Conjugate pair {bin}/{partner} is broken beyond tauX.");
            }

            groups.Add(new(fixtureId, bin, partner, "conjugate_pair", coefficient, spectrum[partner],
                2 * coefficient.Magnitude / samples.Count, 2 * coefficient.Magnitude * coefficient.Magnitude / samples.Count));
        }

        return groups;
    }

    private sealed record Group(
        string FixtureId,
        int PositiveBinIndex,
        int ConjugateBinIndex,
        string Kind,
        Complex Coefficient,
        Complex? ConjugateCoefficient,
        double OneSidedAmplitude,
        double Energy);
}
