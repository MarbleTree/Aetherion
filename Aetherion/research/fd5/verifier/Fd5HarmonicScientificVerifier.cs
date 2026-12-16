using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Aetherion.FD5.Verifier;

public sealed record Fd5HarmonicOutputValidationEvidence(double ReconstructionError, double MetricError);

public static class Fd5HarmonicScientificVerifier
{
    private const double Epsilon = 2.2204460492503130808472633361816e-16;

    public static void VerifyFreshSpectra(IReadOnlyDictionary<string, List<Dictionary<string, string>>> tables)
    {
        ArgumentNullException.ThrowIfNull(tables);
        List<Dictionary<string, string>> freshReferences = tables["spectrum_references.csv.gz"]
            .Where(row => row["reference_kind"] == "fresh_tensorspace")
            .ToList();
        Dictionary<string, Dictionary<string, string>> configurations = tables["study_configurations.csv.gz"]
            .ToDictionary(row => row["configuration_id"], StringComparer.Ordinal);
        Dictionary<string, double[]> weightedResiduals = tables["representation_samples.csv.gz"]
            .Where(row => row["representation_id"] == "W")
            .GroupBy(row => row["configuration_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key,
                group => group.OrderBy(row => ParseInt(row["sample_index"]))
                    .Select(row => ParseDouble(row["value"]))
                    .ToArray(),
                StringComparer.Ordinal);
        Dictionary<string, List<Dictionary<string, string>>> coefficients = tables["spectral_coefficients.csv.gz"]
            .Where(row => freshReferences.Any(reference => reference["spectrum_reference_id"] == row["spectrum_reference_id"]))
            .GroupBy(row => row["spectrum_reference_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

        if (freshReferences.Count != 51)
        {
            throw new InvalidDataException("Independent spectrum verification requires exactly 51 fresh TensorSpace evaluations.");
        }

        foreach (Dictionary<string, string> reference in freshReferences)
        {
            string referenceId = reference["spectrum_reference_id"];
            string configurationId = reference["source_configuration_id"];
            if (!configurations.TryGetValue(configurationId, out Dictionary<string, string>? configuration)
                || !weightedResiduals.TryGetValue(configurationId, out double[]? weightedResidual)
                || !coefficients.TryGetValue(referenceId, out List<Dictionary<string, string>>? rows))
            {
                throw new InvalidDataException($"Fresh spectrum {referenceId} does not resolve to its exact recorded configuration, weighted residual, and coefficients.");
            }

            int sampleCount = ParseInt(configuration["observation_count"]);
            if (weightedResidual.Length != sampleCount || rows.Count != sampleCount
                || ParseInt(reference["observation_count"]) != sampleCount
                || reference["fixture_id"] != configuration["fixture_id"])
            {
                throw new InvalidDataException($"Fresh spectrum {referenceId} has inconsistent support or fixture identity.");
            }

            Complex[] fullSpectrum = new Complex[sampleCount];
            for (int bin = 0; bin < sampleCount; bin++)
            {
                Dictionary<string, string> row = rows.SingleOrDefault(value => ParseInt(value["bin_index"]) == bin)
                    ?? throw new InvalidDataException($"Fresh spectrum {referenceId} is missing signed bin {bin}.");
                if (row["source_configuration_id"] != configurationId
                    || row["fixture_id"] != configuration["fixture_id"]
                    || row["support_id"] != configuration["support_id"])
                {
                    throw new InvalidDataException($"Fresh spectrum {referenceId} coefficient provenance differs at bin {bin}.");
                }

                int expectedPartner = bin == 0 || sampleCount % 2 == 0 && bin == sampleCount / 2 ? -1 : (sampleCount - bin) % sampleCount;
                string expectedKind = bin == 0 ? "dc"
                    : sampleCount % 2 == 0 && bin == sampleCount / 2 ? "nyquist_even"
                    : bin < (sampleCount + 1) / 2 ? "interior_positive" : "interior_negative";
                double signedFrequency = bin <= sampleCount / 2
                    ? bin / (double)sampleCount
                    : (bin - sampleCount) / (double)sampleCount;
                string partner = expectedPartner < 0 ? "\\N" : expectedPartner.ToString(CultureInfo.InvariantCulture);
                if (row["bin_kind"] != expectedKind
                    || row["conjugate_partner_bin_index"] != partner
                    || ParseDouble(row["signed_frequency_cycles_per_observation"]) != signedFrequency)
                {
                    throw new InvalidDataException($"Fresh spectrum {referenceId} signed-bin convention differs at bin {bin}.");
                }

                fullSpectrum[bin] = new(ParseDouble(row["tensorspace_dft_real"]), ParseDouble(row["tensorspace_dft_imaginary"]));
            }

            VerifyFullSpectrum(weightedResidual, fullSpectrum, referenceId);
        }
    }

    public static IReadOnlyDictionary<string, Fd5HarmonicOutputValidationEvidence> VerifyReconstructionsAndMetrics(
        IReadOnlyDictionary<string, List<Dictionary<string, string>>> tables,
        IReadOnlyDictionary<string, double[]> acceptedResidualsByConfiguration,
        IReadOnlyDictionary<string, double[]> acceptedSourceValuesByFixture,
        IReadOnlyDictionary<string, Complex[]> acceptedSpectraByFixture,
        IReadOnlyDictionary<string, HashSet<int>> acceptedSelectedBinsByConfiguration)
    {
        ArgumentNullException.ThrowIfNull(tables);
        Dictionary<string, Dictionary<string, double[]>> representations = tables["representation_samples.csv.gz"]
            .GroupBy(row => row["configuration_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key,
                group => group.GroupBy(row => row["representation_id"], StringComparer.Ordinal)
                    .ToDictionary(series => series.Key,
                        series => series.OrderBy(row => ParseInt(row["sample_index"]))
                            .Select(row => ParseDouble(row["value"]))
                            .ToArray(), StringComparer.Ordinal),
                StringComparer.Ordinal);
        Dictionary<string, Complex[]> spectra = tables["spectral_coefficients.csv.gz"]
            .GroupBy(row => row["spectrum_reference_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key,
                group => group.OrderBy(row => ParseInt(row["bin_index"]))
                    .Select(row => new Complex(ParseDouble(row["tensorspace_dft_real"]), ParseDouble(row["tensorspace_dft_imaginary"])))
                    .ToArray(), StringComparer.Ordinal);
        Dictionary<string, Dictionary<string, string>> fits = tables["fit_diagnostics.csv.gz"]
            .ToDictionary(row => row["configuration_id"], StringComparer.Ordinal);
        Dictionary<string, List<Dictionary<string, string>>> componentsBySelection = tables["selection_components.csv.gz"]
            .Where(row => row["is_selected"] == "true")
            .GroupBy(row => row["selection_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        Dictionary<string, List<Dictionary<string, string>>> reconstructions = tables["reconstruction_samples.csv.gz"]
            .GroupBy(row => row["output_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.OrderBy(row => ParseInt(row["sample_index"])).ToList(), StringComparer.Ordinal);
        Dictionary<string, List<Dictionary<string, string>>> metrics = tables["metric_results.csv.gz"]
            .GroupBy(row => row["output_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        Dictionary<string, Dictionary<string, string>> availability = tables["rt4_availability.csv.gz"]
            .ToDictionary(row => row["output_id"], StringComparer.Ordinal);
        Dictionary<string, Dictionary<string, string>> fixtureProvenance = tables["fixture_provenance.csv.gz"]
            .ToDictionary(row => row["fixture_id"], StringComparer.Ordinal);
        Dictionary<string, Fd5HarmonicOutputValidationEvidence> validationEvidence = new(StringComparer.Ordinal);

        double[] ResolveRepresentation(string configurationId, string fixtureId, string representationId)
        {
            if (representations.TryGetValue(configurationId, out Dictionary<string, double[]>? available)
                && available.TryGetValue(representationId, out double[]? values))
            {
                return values;
            }

            if (representationId == "P")
            {
                return acceptedSourceValuesByFixture[fixtureId];
            }

            if (representationId == "R")
            {
                if (acceptedResidualsByConfiguration.TryGetValue(configurationId, out double[]? residual))
                {
                    return residual;
                }

                return acceptedResidualsByConfiguration[$"AC/G0/{fixtureId}/CS0"];
            }

            double[] p = acceptedSourceValuesByFixture[fixtureId];
            double[] r = ResolveRepresentation(configurationId, fixtureId, "R");
            return representationId switch
            {
                "S" or "P" => p,
                "D" => new double[p.Length],
                "w" => Enumerable.Repeat(1d, p.Length).ToArray(),
                "W" => r,
                _ => throw new InvalidDataException($"No independent source exists for representation {configurationId}/{representationId}."),
            };
        }

        foreach (KeyValuePair<string, List<Dictionary<string, string>>> outputGroup in reconstructions)
        {
            List<Dictionary<string, string>> rows = outputGroup.Value;
            Dictionary<string, string> first = rows[0];
            string configurationId = first["configuration_id"];
            string fixtureId = first["fixture_id"];
            string method = first["method_id"];
            string targetId = first["target_id"];
            int sampleCount = rows.Count;
            string expectedOutputId = $"OUT/{configurationId}/{method}/{targetId}";
            string domain = method == "RM1" ? "W" : targetId == "RT3" ? "S" : "R";
            Dictionary<string, string> provenance = fixtureProvenance[fixtureId];
            int coordinateOrigin = ParseInt(provenance["coordinate_origin"]);
            if (outputGroup.Key != expectedOutputId || sampleCount != ParseInt(provenance["observation_count"])
                || first["support_id"] != provenance["support_id"]
                || first["domain_id"] != domain || rows.Any(row => row["availability_status"] != "available"
                    || row["configuration_id"] != configurationId || row["fixture_id"] != fixtureId
                    || row["method_id"] != method || row["target_id"] != targetId || row["domain_id"] != domain
                    || row["support_id"] != first["support_id"]
                    ) || !rows.Select(row => ParseInt(row["sample_index"]))
                        .SequenceEqual(Enumerable.Range(0, sampleCount))
                || rows.Any(row => ParseInt(row["coordinate"]) != coordinateOrigin + ParseInt(row["sample_index"])))
            {
                throw new InvalidDataException($"Reconstruction {outputGroup.Key} has an invalid canonical key, domain, or support.");
            }

            Complex[] expected;
            if (method == "RM1" || method == "RM2")
            {
                string referenceId = first["spectrum_reference_id"] == "\\N"
                    ? throw new InvalidDataException($"Spectrum reconstruction {outputGroup.Key} has no source spectrum reference.")
                    : first["spectrum_reference_id"];
                if (!spectra.TryGetValue(referenceId, out Complex[]? spectrum))
                {
                    throw new InvalidDataException($"Reconstruction {outputGroup.Key} references absent spectrum {referenceId}.");
                }

                if (method == "RM1")
                {
                    expected = IndependentIdft(spectrum);
                }
                else
                {
                    HashSet<int> selectedBins;
                    if (configurationId.StartsWith("AC/G0/", StringComparison.Ordinal))
                    {
                        selectedBins = Enumerable.Range(0, spectrum.Length / 2 + 1).ToHashSet();
                    }
                    else if (acceptedSelectedBinsByConfiguration.TryGetValue(configurationId, out HashSet<int>? acceptedBins))
                    {
                        selectedBins = acceptedBins;
                    }
                    else
                    {
                        string selectionId = first["selection_id"];
                        if (!componentsBySelection.TryGetValue(selectionId, out List<Dictionary<string, string>>? selectedRows))
                        {
                            selectedRows = [];
                        }

                        selectedBins = selectedRows.Select(row => ParseInt(row["positive_bin_index"])).ToHashSet();
                    }

                    Complex[] filtered = new Complex[spectrum.Length];
                    foreach (int bin in selectedBins)
                    {
                        if (bin < 0 || bin > spectrum.Length / 2)
                        {
                            throw new InvalidDataException($"Reconstruction {outputGroup.Key} selects an invalid signed bin.");
                        }

                        filtered[bin] = spectrum[bin];
                        if (bin != 0 && !(spectrum.Length % 2 == 0 && bin == spectrum.Length / 2))
                        {
                            filtered[spectrum.Length - bin] = spectrum[spectrum.Length - bin];
                        }
                    }

                    expected = IndependentIdft(filtered);
                }
            }
            else if (method == "RM3")
            {
                string fitConfiguration = configurationId switch
                {
                    "AC/G0/C07/CS0" => "AC/G6/C07/DIRECT-KNOWN",
                    "AC/G0/A09/CS0" => "AC/G6/A09/DIRECT-KNOWN",
                    _ => configurationId,
                };
                if (!fits.TryGetValue(fitConfiguration, out Dictionary<string, string>? fit))
                {
                    throw new InvalidDataException($"Reconstruction {outputGroup.Key} has no exact single-attempt fit diagnostic.");
                }

                double[] residual = ResolveRepresentation(fitConfiguration, fixtureId, "R");
                expected = IndependentHarmonicFit(residual, fit["frequency_list_json"]);
            }
            else
            {
                throw new InvalidDataException($"Reconstruction {outputGroup.Key} has an unknown method.");
            }

            if (targetId == "RT3")
            {
                double[] removed = ResolveRepresentation(configurationId, fixtureId, "D");
                for (int sample = 0; sample < expected.Length; sample++)
                {
                    expected[sample] += new Complex(removed[sample], 0);
                }
            }

            double[] target = ResolveRepresentation(configurationId, fixtureId, targetId switch
            {
                "RT1" => "W",
                "RT2" => "R",
                "RT3" => "S",
                _ => throw new InvalidDataException($"Reconstruction {outputGroup.Key} has an unknown target."),
            });
            double tolerance = 64 * Epsilon * sampleCount * Math.Max(1, target.Sum(Math.Abs));
            double reconstructionError = 0;
            for (int sample = 0; sample < sampleCount; sample++)
            {
                Complex recorded = new(ParseDouble(rows[sample]["value_real"]), ParseDouble(rows[sample]["imaginary_residual"]));
                reconstructionError = Math.Max(reconstructionError, Complex.Abs(recorded - expected[sample]));
                if (rows[sample]["selection_id"] != first["selection_id"]
                    || ParseInt(rows[sample]["coordinate"]) != ParseInt(first["coordinate"]) + sample
                    || Complex.Abs(recorded - expected[sample]) > tolerance)
                {
                    throw new InvalidDataException($"Reconstruction {outputGroup.Key} differs from independent method reconstruction at sample {sample}.");
                }
            }

            double metricError = VerifyOutputMetrics(outputGroup.Key, first, rows, target, metrics[outputGroup.Key], availability[outputGroup.Key],
                ResolveRepresentation(configurationId, fixtureId, "P"));
            validationEvidence.Add(outputGroup.Key, new(reconstructionError, metricError));
        }

        return validationEvidence;
    }

    private static double VerifyOutputMetrics(string outputId, Dictionary<string, string> output,
        IReadOnlyList<Dictionary<string, string>> reconstructionRows, IReadOnlyList<double> target,
        IReadOnlyList<Dictionary<string, string>> metricRows, Dictionary<string, string> availability,
        IReadOnlyList<double> original)
    {
        if (metricRows.Count != 6 || availability["output_id"] != outputId)
        {
            throw new InvalidDataException($"Output {outputId} does not have six metrics and one RT4 record.");
        }

        string configurationId = output["configuration_id"];
        string fixtureId = output["fixture_id"];
        string targetId = output["target_id"];
        string domain = output["domain_id"];
        string expectedStatus = configurationId.StartsWith("AC/G1/", StringComparison.Ordinal)
            ? "not_applicable_tapered_domain"
            : configurationId.StartsWith("AC/G2/", StringComparison.Ordinal)
                && (configurationId.Contains("/D-MEAN/", StringComparison.Ordinal)
                    || configurationId.Contains("/D-LINEAR/", StringComparison.Ordinal))
                && targetId != "RT3"
                    ? "unavailable_incompatible_domain" : "available";
        string expectedReason = expectedStatus switch
        {
            "not_applicable_tapered_domain" => "tapered_domain_not_applicable",
            "unavailable_incompatible_domain" => "detrended_residual_domain_incompatible_with_original",
            _ => "identity-domain-matched",
        };
        if (availability["record_status"] != expectedStatus || availability["availability_reason"] != expectedReason
            || availability["output_domain"] != domain || availability["comparison_target_id"] != "P"
            || availability["comparison_domain"] != "P" || availability["source_representation_id"] != "P"
            || availability["fixture_id"] != fixtureId || availability["support_id"] != output["support_id"]
            || availability["compared_sample_count"] != (expectedStatus == "available" ? reconstructionRows.Count.ToString(CultureInfo.InvariantCulture) : "\\N"))
        {
            throw new InvalidDataException($"Output {outputId} RT4 availability does not match the frozen domain/status rules.");
        }

        double[] estimate = reconstructionRows.Select(row => ParseDouble(row["value_real"])).ToArray();
        string[] metricIds = ["MAE", "RMSE", "MaxAbsError"];
        double targetMetricError = 0;
        foreach (string comparison in new[] { "RT_TARGET", "RT4_ORIGINAL" })
        {
            IReadOnlyList<double> comparisonTarget = comparison == "RT_TARGET" ? target : original;
            bool isAvailable = comparison == "RT_TARGET" || expectedStatus == "available";
            (double[] comparisonValues, double[] comparisonNumerators) = isAvailable
                ? IndependentMetricValues(estimate, comparisonTarget)
                : ([], []);
            double metricTolerance = 64 * Epsilon * estimate.Length
                * Math.Max(1, estimate.Sum(Math.Abs) + (isAvailable ? comparisonTarget.Sum(Math.Abs) : 0));
            for (int index = 0; index < metricIds.Length; index++)
            {
                Dictionary<string, string> row = metricRows.SingleOrDefault(value =>
                    value["comparison_id"] == comparison && value["metric_id"] == metricIds[index])
                    ?? throw new InvalidDataException($"Output {outputId} is missing {comparison}/{metricIds[index]}.");
                string status = comparison == "RT_TARGET" ? "available" : expectedStatus;
                string reason = comparison == "RT_TARGET" ? "same-support-target" : expectedReason;
                if (row["comparison_target_id"] != (comparison == "RT_TARGET" ? targetId : "P")
                    || row["value_unit"] != output["value_unit"]
                    || row["support_id"] != output["support_id"]
                    || row["availability_status"] != status || row["availability_reason"] != reason)
                {
                    throw new InvalidDataException($"Output {outputId} metric {comparison}/{metricIds[index]} has invalid comparison provenance/status.");
                }

                if (!isAvailable)
                {
                    if (row["value"] != "\\N" || row["numerator"] != "\\N" || row["denominator_count"] != "\\N")
                    {
                        throw new InvalidDataException($"Unavailable output {outputId} RT4 metric contains success-shaped values.");
                    }

                    continue;
                }

                double[] expectedValues = comparisonValues;
                double[] expectedNumerators = comparisonNumerators;
                if (comparison == "RT_TARGET")
                {
                    targetMetricError = Math.Max(targetMetricError,
                        Math.Abs(ParseDouble(row["value"]) - expectedValues[index]));
                }

                if (!double.IsFinite(ParseDouble(row["value"])) || !double.IsFinite(ParseDouble(row["numerator"]))
                    || Math.Abs(ParseDouble(row["value"]) - expectedValues[index]) > metricTolerance
                    || Math.Abs(ParseDouble(row["numerator"]) - expectedNumerators[index]) > metricTolerance
                    || ParseInt(row["denominator_count"]) != estimate.Length)
                {
                    throw new InvalidDataException($"Output {outputId} metric {comparison}/{metricIds[index]} differs from independent recomputation.");
                }
            }
        }

        return targetMetricError;
    }

    private static (double[] Values, double[] Numerators) IndependentMetricValues(
        IReadOnlyList<double> estimate, IReadOnlyList<double> target)
    {
        if (estimate.Count == 0 || estimate.Count != target.Count)
        {
            throw new InvalidDataException("Independent output metrics require matching nonempty supports.");
        }

        double absolute = 0;
        double squares = 0;
        double maximum = 0;
        for (int sample = 0; sample < estimate.Count; sample++)
        {
            double error = Math.Abs(estimate[sample] - target[sample]);
            absolute += error;
            squares += error * error;
            maximum = Math.Max(maximum, error);
        }

        return ([absolute / estimate.Count, Math.Sqrt(squares / estimate.Count), maximum], [absolute, squares, maximum]);
    }

    private static Complex[] IndependentIdft(IReadOnlyList<Complex> coefficients)
    {
        Complex[] values = new Complex[coefficients.Count];
        for (int sample = 0; sample < values.Length; sample++)
        {
            double real = 0;
            double imaginary = 0;
            for (int bin = 0; bin < coefficients.Count; bin++)
            {
                double angle = 2 * Math.PI * bin * sample / coefficients.Count;
                real += coefficients[bin].Real * Math.Cos(angle) - coefficients[bin].Imaginary * Math.Sin(angle);
                imaginary += coefficients[bin].Real * Math.Sin(angle) + coefficients[bin].Imaginary * Math.Cos(angle);
            }

            values[sample] = new Complex(real / coefficients.Count, imaginary / coefficients.Count);
        }

        return values;
    }

    private static Complex[] IndependentHarmonicFit(IReadOnlyList<double> residual, string frequencyListJson)
    {
        string[] tokens;
        using (JsonDocument document = JsonDocument.Parse(frequencyListJson))
        {
            tokens = document.RootElement.EnumerateArray().Select(value => value.GetString()
                ?? throw new InvalidDataException("Fit frequency list contains a null token.")).ToArray();
        }

        double[] frequencies = tokens.Select(ParseFrequencyToken).ToArray();
        int n = residual.Count;
        int parameters = 1 + 2 * frequencies.Length;
        double[,] design = new double[n, parameters];
        for (int sample = 0; sample < n; sample++)
        {
            double coordinate = sample - (n - 1) / 2d;
            design[sample, 0] = 1;
            for (int frequency = 0; frequency < frequencies.Length; frequency++)
            {
                double angle = 2 * Math.PI * frequencies[frequency] * coordinate;
                design[sample, 1 + 2 * frequency] = Math.Cos(angle);
                design[sample, 2 + 2 * frequency] = Math.Sin(angle);
            }
        }

        double[] coefficients = SolveHouseholderQr(design, residual);
        Complex[] values = new Complex[n];
        for (int sample = 0; sample < n; sample++)
        {
            double coordinate = sample - (n - 1) / 2d;
            double value = coefficients[0];
            for (int frequency = 0; frequency < frequencies.Length; frequency++)
            {
                double angle = 2 * Math.PI * frequencies[frequency] * coordinate;
                value += coefficients[1 + 2 * frequency] * Math.Cos(angle)
                    + coefficients[2 + 2 * frequency] * Math.Sin(angle);
            }

            values[sample] = new Complex(value, 0);
        }

        return values;
    }

    private static double[] SolveHouseholderQr(double[,] matrix, IReadOnlyList<double> observations)
    {
        int rows = matrix.GetLength(0);
        int columns = matrix.GetLength(1);
        double[,] upper = (double[,])matrix.Clone();
        double[] transformed = observations.ToArray();
        for (int pivot = 0; pivot < columns; pivot++)
        {
            double normSquared = 0;
            for (int row = pivot; row < rows; row++)
            {
                normSquared += upper[row, pivot] * upper[row, pivot];
            }

            double norm = Math.Sqrt(normSquared);
            if (norm == 0 || !double.IsFinite(norm))
            {
                throw new InvalidDataException("Independent RM3 design is rank-deficient.");
            }

            double alpha = upper[pivot, pivot] >= 0 ? -norm : norm;
            double[] reflector = new double[rows - pivot];
            double reflectorNormSquared = 0;
            for (int row = pivot; row < rows; row++)
            {
                reflector[row - pivot] = upper[row, pivot] - (row == pivot ? alpha : 0);
                reflectorNormSquared += reflector[row - pivot] * reflector[row - pivot];
            }

            for (int column = pivot; column < columns; column++)
            {
                double projection = 0;
                for (int row = pivot; row < rows; row++)
                {
                    projection += reflector[row - pivot] * upper[row, column];
                }

                double scale = 2 * projection / reflectorNormSquared;
                for (int row = pivot; row < rows; row++)
                {
                    upper[row, column] -= scale * reflector[row - pivot];
                }
            }

            double observationProjection = 0;
            for (int row = pivot; row < rows; row++)
            {
                observationProjection += reflector[row - pivot] * transformed[row];
            }

            double observationScale = 2 * observationProjection / reflectorNormSquared;
            for (int row = pivot; row < rows; row++)
            {
                transformed[row] -= observationScale * reflector[row - pivot];
            }

            upper[pivot, pivot] = alpha;
        }

        double[] coefficients = new double[columns];
        for (int row = columns - 1; row >= 0; row--)
        {
            double value = transformed[row];
            for (int column = row + 1; column < columns; column++)
            {
                value -= upper[row, column] * coefficients[column];
            }

            coefficients[row] = value / upper[row, row];
        }

        return coefficients;
    }

    private static double ParseFrequencyToken(string token)
    {
        string[] parts = token.Split('/');
        if (parts.Length != 2)
        {
            throw new InvalidDataException("Fit frequency token is not a rational numerator/denominator pair.");
        }

        return double.Parse(parts[0], CultureInfo.InvariantCulture) / double.Parse(parts[1], CultureInfo.InvariantCulture);
    }

    public static void VerifySpectrumSelectors(IReadOnlyDictionary<string, List<Dictionary<string, string>>> tables)
    {
        ArgumentNullException.ThrowIfNull(tables);
        Dictionary<string, Dictionary<string, string>> configurations = tables["study_configurations.csv.gz"]
            .ToDictionary(row => row["configuration_id"], StringComparer.Ordinal);
        Dictionary<string, double[]> weightedResiduals = tables["representation_samples.csv.gz"]
            .Where(row => row["representation_id"] == "W")
            .GroupBy(row => row["configuration_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key,
                group => group.OrderBy(row => ParseInt(row["sample_index"]))
                    .Select(row => ParseDouble(row["value"]))
                    .ToArray(),
                StringComparer.Ordinal);
        Dictionary<string, Complex[]> spectra = tables["spectral_coefficients.csv.gz"]
            .GroupBy(row => row["spectrum_reference_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key,
                group => group.OrderBy(row => ParseInt(row["bin_index"]))
                    .Select(row => new Complex(ParseDouble(row["tensorspace_dft_real"]), ParseDouble(row["tensorspace_dft_imaginary"])))
                    .ToArray(),
                StringComparer.Ordinal);
        Dictionary<string, Dictionary<string, string>> selections = tables["selection_results.csv.gz"]
            .ToDictionary(row => row["configuration_id"], StringComparer.Ordinal);
        Dictionary<string, List<Dictionary<string, string>>> componentRows = tables["selection_components.csv.gz"]
            .GroupBy(row => row["selection_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

        foreach (Dictionary<string, string> configuration in configurations.Values)
        {
            string selectorId = configuration["selector_id"];
            if (selectorId is not ("CS0" or "CS1"))
            {
                continue;
            }

            string configurationId = configuration["configuration_id"];
            string selectionId = $"SEL/{configurationId}";
            string spectrumReferenceId = configuration["source_spectrum_reference_id"];
            if (!weightedResiduals.TryGetValue(configurationId, out double[]? samples)
                || !spectra.TryGetValue(spectrumReferenceId, out Complex[]? spectrum)
                || !selections.TryGetValue(configurationId, out Dictionary<string, string>? selection)
                || !componentRows.TryGetValue(selectionId, out List<Dictionary<string, string>>? recordedComponents))
            {
                throw new InvalidDataException($"Spectrum-based selector {selectionId} is missing one of its exact inputs or outputs.");
            }

            int n = samples.Length;
            if (spectrum.Length != n || recordedComponents.Count != n / 2 + 1)
            {
                throw new InvalidDataException($"Spectrum-based selector {selectionId} has the wrong one-sided component inventory.");
            }

            int requestedCount = selectorId == "CS1"
                ? configuration["selector_parameter"] switch
                {
                    "K=1" => 1,
                    "K=2" => 2,
                    _ => throw new InvalidDataException($"Selector {selectionId} has an unknown frozen K parameter."),
                }
                : 0;
            double threshold = 64 * Epsilon * n * Math.Max(1, samples.Sum(Math.Abs));
            List<IndependentGroup> groups = [];
            for (int bin = 0; bin <= n / 2; bin++)
            {
                bool dc = bin == 0;
                bool nyquist = n % 2 == 0 && bin == n / 2;
                Complex coefficient = spectrum[bin];
                bool singleton = dc || nyquist;
                double amplitude = (singleton ? 1 : 2) * coefficient.Magnitude / n;
                double energy = (singleton ? 1 : 2) * coefficient.Magnitude * coefficient.Magnitude / n;
                bool eligible = selectorId == "CS0"
                    || !singleton && coefficient.Magnitude > threshold;
                groups.Add(new(bin, singleton ? null : n - bin, dc ? "dc" : nyquist ? "nyquist" : "conjugate_pair",
                    coefficient, singleton ? null : spectrum[n - bin], amplitude, energy, eligible));
            }

            List<IndependentGroup> eligibleGroups = groups.Where(group => group.IsEligible)
                .OrderByDescending(group => selectorId == "CS1" ? group.OneSidedAmplitude : 0)
                .ThenBy(group => selectorId == "CS1" ? group.Bin : 0)
                .ToList();
            HashSet<int> selectedBins = selectorId == "CS0"
                ? groups.Select(group => group.Bin).ToHashSet()
                : eligibleGroups.Take(requestedCount).Select(group => group.Bin).ToHashSet();
            string expectedStatus = selectorId == "CS0" || eligibleGroups.Count >= requestedCount ? "available" : "insufficient_components";

            Dictionary<int, int> rankByBin = eligibleGroups.Select((group, index) => (group.Bin, Rank: index + 1))
                .ToDictionary(item => item.Bin, item => item.Rank);
            if (!recordedComponents.Select(row => ParseInt(row["positive_bin_index"]))
                .SequenceEqual(Enumerable.Range(0, n / 2 + 1)))
            {
                throw new InvalidDataException($"Selector {selectionId} component rows are not in canonical ascending-bin order.");
            }

            Dictionary<int, Dictionary<string, string>> componentByBin = recordedComponents.ToDictionary(
                row => ParseInt(row["positive_bin_index"]));
            if (componentByBin.Count != groups.Count)
            {
                throw new InvalidDataException($"Selector {selectionId} duplicates or omits a one-sided component group.");
            }

            foreach (IndependentGroup group in groups)
            {
                Dictionary<string, string> row = componentByBin[group.Bin];
                string groupId = $"CG/{configuration["fixture_id"]}/K{group.Bin}";
                if (row["configuration_id"] != configurationId
                    || row["component_group_id"] != groupId
                    || ParseNullableInt(row["conjugate_bin_index"]) != group.ConjugateBin
                    || row["component_kind"] != group.Kind
                    || ParseDouble(row["coefficient_real"]) != group.Coefficient.Real
                    || ParseDouble(row["coefficient_imaginary"]) != group.Coefficient.Imaginary
                    || ParseNullableDouble(row["conjugate_real"]) != group.ConjugateCoefficient?.Real
                    || ParseNullableDouble(row["conjugate_imaginary"]) != group.ConjugateCoefficient?.Imaginary
                    || !NearlyEqual(ParseDouble(row["one_sided_amplitude"]), group.OneSidedAmplitude)
                    || !NearlyEqual(ParseDouble(row["group_energy"]), group.Energy)
                    || ParseBoolean(row["is_eligible"]) != group.IsEligible
                    || ParseBoolean(row["is_selected"]) != selectedBins.Contains(group.Bin)
                    || ParseNullableInt(row["rank"]) != (rankByBin.TryGetValue(group.Bin, out int rank) ? rank : null))
                {
                    throw new InvalidDataException($"Selector {selectionId} component group K{group.Bin} differs from independent recomputation.");
                }

                (int numerator, int denominator) = ReducedFraction(group.Bin, n);
                bool dc = group.Bin == 0;
                bool nyquist = n % 2 == 0 && group.Bin == n / 2;
                string endpointClass = dc ? "dc" : nyquist ? "nyquist_even" : "interior_pair";
                string eligibilityReason = group.IsEligible ? "eligible"
                    : dc ? "excluded_dc" : nyquist ? "excluded_nyquist" : "below_numerical_zero_threshold";
                bool selected = selectedBins.Contains(group.Bin);
                string selectionReason = selected ? "selected"
                    : !group.IsEligible ? "ineligible"
                    : selectorId == "CS1" ? "ranked_beyond_requested_count" : "not_selected";
                string tieBreakKey = selectorId == "CS0"
                    ? $"bin-asc:bin-{group.Bin:D6}"
                    : $"amplitude-desc:{group.OneSidedAmplitude.ToString("R", CultureInfo.InvariantCulture)}:bin-{group.Bin:D6}";
                if (ParseInt(row["frequency_numerator"]) != numerator
                    || ParseInt(row["frequency_denominator"]) != denominator
                    || row["endpoint_class"] != endpointClass
                    || row["eligibility_reason"] != eligibilityReason
                    || row["selection_reason"] != selectionReason
                    || row["tie_break_key"] != tieBreakKey)
                {
                    throw new InvalidDataException($"Selector {selectionId} component provenance/reason/tie-break for group K{group.Bin} differs from independent recomputation.");
                }
            }

            double eligibleEnergy = eligibleGroups.Sum(group => group.Energy);
            double selectedEnergy = groups.Where(group => selectedBins.Contains(group.Bin)).Sum(group => group.Energy);
            double totalSpectrumEnergy = groups.Sum(group => group.Energy);
            double timeEnergy = samples.Sum(value => value * value);
            double excludedDcEnergy = groups.Single(group => group.Bin == 0).Energy;
            double excludedNyquistEnergy = groups.SingleOrDefault(group => group.Kind == "nyquist")?.Energy ?? 0;
            Require(selection["selection_id"] == selectionId && selection["selector_id"] == selectorId
                && selection["status"] == expectedStatus,
                $"Selector {selectionId} identity or status differs from independent recomputation.");
            Require(ParseInt(selection["eligible_component_count"]) == eligibleGroups.Count
                && ParseInt(selection["selected_component_count"]) == selectedBins.Count
                && ParseNullableInt(selection["requested_component_count"]) == (selectorId == "CS1" ? requestedCount : null),
                $"Selector {selectionId} component counts differ from independent recomputation.");
            Require(NearlyEqual(ParseDouble(selection["eligible_energy"]), eligibleEnergy)
                && NearlyEqual(ParseDouble(selection["selected_energy"]), selectedEnergy)
                && NearlyEqual(ParseNullableDouble(selection["selected_energy_retention"]) ?? double.NaN, eligibleEnergy == 0 ? double.NaN : selectedEnergy / eligibleEnergy)
                && NearlyEqual(ParseDouble(selection["total_spectrum_energy"]), totalSpectrumEnergy)
                && NearlyEqual(ParseDouble(selection["total_time_domain_energy"]), timeEnergy)
                && NearlyEqual(ParseNullableDouble(selection["total_energy_retention"]) ?? double.NaN, timeEnergy == 0 ? double.NaN : selectedEnergy / timeEnergy)
                && NearlyEqual(ParseDouble(selection["excluded_dc_energy"]), excludedDcEnergy)
                && NearlyEqual(ParseDouble(selection["excluded_nyquist_energy"]), excludedNyquistEnergy),
                $"Selector {selectionId} energy accounting differs from independent recomputation.");
        }
    }

    public static void VerifyFullSpectrum(IReadOnlyList<double> samples, IReadOnlyList<Complex> spectrum, string subjectId = "spectrum")
    {
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(spectrum);
        ArgumentException.ThrowIfNullOrWhiteSpace(subjectId);
        if (samples.Count < 2 || spectrum.Count != samples.Count || samples.Any(value => !double.IsFinite(value))
            || spectrum.Any(value => !double.IsFinite(value.Real) || !double.IsFinite(value.Imaginary)))
        {
            throw new InvalidDataException($"{subjectId} has an invalid or non-finite full-spectrum input.");
        }

        int n = samples.Count;
        double tolerance = 64 * Epsilon * n * Math.Max(1, samples.Sum(Math.Abs));
        Complex[] direct = DirectDft(samples);
        for (int bin = 0; bin < n; bin++)
        {
            if (Complex.Abs(spectrum[bin] - direct[bin]) > tolerance)
            {
                throw new InvalidDataException($"{subjectId} differs from the independent direct DFT at signed bin {bin}.");
            }

            bool singleton = bin == 0 || n % 2 == 0 && bin == n / 2;
            if (singleton)
            {
                if (Math.Abs(spectrum[bin].Imaginary) > tolerance)
                {
                    throw new InvalidDataException($"{subjectId} endpoint bin {bin} is not real within the frozen tolerance.");
                }
            }
            else if (Complex.Abs(spectrum[(n - bin) % n] - Complex.Conjugate(spectrum[bin])) > tolerance)
            {
                throw new InvalidDataException($"{subjectId} conjugate pair at bin {bin} is inconsistent.");
            }
        }

        double timeEnergy = samples.Sum(value => value * value);
        double spectralEnergy = spectrum.Sum(value => value.Magnitude * value.Magnitude) / n;
        double energyTolerance = 64 * Epsilon * n * Math.Max(1, timeEnergy);
        if (Math.Abs(timeEnergy - spectralEnergy) > energyTolerance)
        {
            throw new InvalidDataException($"{subjectId} violates the frozen Parseval energy tolerance.");
        }
    }

    private static Complex[] DirectDft(IReadOnlyList<double> samples)
    {
        int n = samples.Count;
        Complex[] result = new Complex[n];
        for (int bin = 0; bin < n; bin++)
        {
            double real = 0;
            double imaginary = 0;
            for (int sample = 0; sample < n; sample++)
            {
                double angle = -2 * Math.PI * bin * sample / n;
                real += samples[sample] * Math.Cos(angle);
                imaginary += samples[sample] * Math.Sin(angle);
            }

            result[bin] = new(real, imaginary);
        }

        return result;
    }

    private static int ParseInt(string value) => int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
    private static double ParseDouble(string value) => double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
    private static int? ParseNullableInt(string value) => value == "\\N" ? null : ParseInt(value);
    private static double? ParseNullableDouble(string value) => value == "\\N" ? null : ParseDouble(value);
    private static bool ParseBoolean(string value) => value switch
    {
        "true" => true,
        "false" => false,
        _ => throw new InvalidDataException($"Invalid canonical Boolean value '{value}'."),
    };
    private static bool NearlyEqual(double left, double right) => double.IsFinite(left) && double.IsFinite(right)
        && Math.Abs(left - right) <= 64 * Epsilon * Math.Max(1, Math.Max(Math.Abs(left), Math.Abs(right)));
    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidDataException(message);
        }
    }

    private static (int Numerator, int Denominator) ReducedFraction(int numerator, int denominator)
    {
        if (numerator == 0)
        {
            return (0, 1);
        }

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

    private sealed record IndependentGroup(int Bin, int? ConjugateBin, string Kind, Complex Coefficient,
        Complex? ConjugateCoefficient, double OneSidedAmplitude, double Energy, bool IsEligible);
}
