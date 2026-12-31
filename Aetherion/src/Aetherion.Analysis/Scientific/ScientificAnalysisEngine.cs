using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using Aetherion.Analysis.TensorSpace;
using TensorSpace.Core.Data;
using TensorSpace.Core.Diagnostics;
using TensorSpace.Core.Execution;
using TensorSpace.Core.Metadata;
using TensorSpace.SignalProcessing.Harmonic;
using TensorSpace.SignalProcessing.Spectral;
using TensorSpace.SignalProcessing.Windows;

namespace Aetherion.Analysis.Scientific;

public sealed class ScientificAnalysisEngine
{
    private const double Epsilon = 2.2204460492503130808472633361816e-16;
    private const double MaximumHarmonicConditionNumber = 67_108_864d;

    public ScientificAnalysisResult Analyze(
        ScientificAnalysisInput input,
        ScientificAnalysisConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(configuration);
        return AnalyzeCore(input, configuration, new AnalysisRequestCache(), cancellationToken);
    }

    public ScientificComparisonResult Compare(
        string comparisonId,
        ScientificAnalysisInput input,
        IReadOnlyList<ScientificAnalysisConfiguration> configurations,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(comparisonId);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(configurations);
        if (configurations.Count == 0 || configurations.Any(configuration => configuration is null))
        {
            throw new ArgumentException("At least one non-null analysis configuration is required.", nameof(configurations));
        }

        if (configurations.Select(configuration => configuration.ConfigurationId)
            .Distinct(StringComparer.Ordinal).Count() != configurations.Count)
        {
            throw new ArgumentException("Configuration IDs must be unique within a comparison request.", nameof(configurations));
        }

        AnalysisRequestCache cache = new();
        ScientificAnalysisResult[] analyses = configurations
            .Select(configuration => AnalyzeCore(input, configuration, cache, cancellationToken))
            .ToArray();
        List<ScientificAnalysisComparison> comparisons = [];
        for (int firstIndex = 0; firstIndex < analyses.Length; firstIndex++)
        {
            for (int secondIndex = firstIndex + 1; secondIndex < analyses.Length; secondIndex++)
            {
                comparisons.Add(CompareReconstructions(analyses[firstIndex], analyses[secondIndex]));
            }
        }

        return new(comparisonId.Trim(), Array.AsReadOnly(analyses), comparisons.AsReadOnly());
    }

    private static ScientificAnalysisResult AnalyzeCore(
        ScientificAnalysisInput input,
        ScientificAnalysisConfiguration configuration,
        AnalysisRequestCache cache,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateInput(input, configuration.ObservationWindow);

        ScientificObservationWindow window = configuration.ObservationWindow;
        int warmupCount = SmoothingWidth(configuration.Smoothing) - 1;
        if (window.StartIndex < warmupCount)
        {
            throw new ArgumentException(
                $"{configuration.Smoothing} requires {warmupCount} actual preceding observations before the configured window.",
                nameof(configuration));
        }

        int endIndex = checked(window.StartIndex + window.Count);
        string supportId = $"{input.SupportId}/WINDOW/{window.StartIndex.ToString(CultureInfo.InvariantCulture)}/{window.Count.ToString(CultureInfo.InvariantCulture)}";
        long[] absoluteCoordinates = Enumerable.Range(0, window.Count)
            .Select(index => checked(input.AbsoluteObservationOrigin + window.StartIndex + index)).ToArray();
        int[] localCoordinates = Enumerable.Range(0, window.Count)
            .Select(index => checked(input.LocalSampleOrigin + window.StartIndex + index)).ToArray();
        ScientificWarmupSupport warmup = CreateWarmup(input, window.StartIndex, warmupCount);
        double[] original = input.Observations.Skip(window.StartIndex).Take(window.Count).ToArray();
        double[] smoothed = Smooth(input.Observations, window.StartIndex, endIndex, configuration.Smoothing);
        RemovedFit removed = RemoveComponent(smoothed, configuration.RemovedComponent);
        double[] residual = Subtract(smoothed, removed.Values, "untapered residual");
        WindowDefinition windowDefinition = WindowFunction.Create(window.Count, ToWindowType(configuration.SpectralWindow), WindowConvention.Periodic);
        double[] weights = windowDefinition.Coefficients.ToArray();
        double[] taperedResidual = Multiply(residual, weights, "tapered residual");

        ScientificSeriesRepresentation originalRepresentation = Representation("P", "P", input.SourceUnit, supportId, original, absoluteCoordinates, localCoordinates);
        ScientificSeriesRepresentation smoothedRepresentation = Representation("S", "S", input.SignalUnit, supportId, smoothed, absoluteCoordinates, localCoordinates);
        ScientificSeriesRepresentation removedRepresentation = Representation("D", "D", input.SignalUnit, supportId, removed.Values, absoluteCoordinates, localCoordinates);
        ScientificSeriesRepresentation residualRepresentation = Representation("R", "R", input.SignalUnit, supportId, residual, absoluteCoordinates, localCoordinates);
        ScientificSeriesRepresentation weightsRepresentation = Representation("w", "window_weight", "1", supportId, weights, absoluteCoordinates, localCoordinates);
        ScientificSeriesRepresentation taperedRepresentation = Representation("W", "W", input.SignalUnit, supportId, taperedResidual, absoluteCoordinates, localCoordinates);

        string? compatibilityReason = CompatibilityReason(configuration);
        if (compatibilityReason is not null)
        {
            ScientificFrequencyAnalysis notRun = new("not_run_incompatible_reconstruction", compatibilityReason,
                "X", string.Empty, input.SignalUnit, "cycles/observation", configuration.SpectralWindow,
                Array.Empty<ScientificFrequencyBin>(), null);
            ScientificReconstruction incompatible = UnavailableReconstruction(configuration, input.SignalUnit,
                "incompatible", compatibilityReason);
            return new(configuration.ConfigurationId, configuration.ConfigurationId, "incompatible", compatibilityReason,
                input.SourceUnit, input.SignalUnit, supportId, warmup, originalRepresentation, smoothedRepresentation,
                removedRepresentation, residualRepresentation, weightsRepresentation, taperedRepresentation,
                notRun, incompatible, UnavailableOriginalFidelity("unavailable_incompatible_reconstruction", compatibilityReason));
        }

        bool inverseFromTapered = configuration.ReconstructionMethod is ScientificReconstructionMethod.Rm1
            or ScientificReconstructionMethod.Rm3;
        string sourceRepresentationId = inverseFromTapered ? "W" : "R";
        double[] spectralInput = residual;
        ScientificSpectralWindow spectralWindow = inverseFromTapered ? configuration.SpectralWindow : ScientificSpectralWindow.Rectangular;
        WindowDefinition spectralWindowDefinition = WindowFunction.Create(window.Count, ToWindowType(spectralWindow), WindowConvention.Periodic);
        SpectrumComputation spectrum = GetSpectrum(spectralInput, input.SignalUnit, spectralWindowDefinition, cache, cancellationToken);
        if (spectrum.Status != "available")
        {
            ScientificFrequencyAnalysis failedFrequency = new(spectrum.Status, spectrum.Reason, "X", sourceRepresentationId,
                input.SignalUnit, "cycles/observation", spectralWindow, Array.Empty<ScientificFrequencyBin>(), null);
            ScientificReconstruction failedReconstruction = UnavailableReconstruction(configuration, input.SignalUnit,
                "failed", spectrum.Reason ?? "Spectral estimation failed.");
            return new(configuration.ConfigurationId, configuration.ConfigurationId, "failed", spectrum.Reason,
                input.SourceUnit, input.SignalUnit, supportId, warmup, originalRepresentation, smoothedRepresentation,
                removedRepresentation, residualRepresentation, weightsRepresentation, taperedRepresentation,
                failedFrequency, failedReconstruction, UnavailableOriginalFidelity("unavailable_reconstruction", spectrum.Reason));
        }

        IReadOnlyList<double> selectionSamples = spectralWindow == ScientificSpectralWindow.Rectangular
            ? residual
            : taperedResidual;
        Fd5SelectionResult selection = Select(supportId, selectionSamples, spectrum.FullSpectrum, configuration.Selection, cache, spectrum.CacheKey);
        ScientificFrequencyAnalysis frequencyAnalysis = new("available", null, "X", sourceRepresentationId,
            input.SignalUnit, "cycles/observation", spectralWindow, spectrum.Bins, selection);
        if (selection.SelectedCount == 0 && configuration.ReconstructionMethod != ScientificReconstructionMethod.Rm3)
        {
            string reason = $"No frequency components were selected ({selection.Status}).";
            ScientificReconstruction unavailable = UnavailableReconstruction(configuration, input.SignalUnit, "unavailable", reason);
            return new(configuration.ConfigurationId, configuration.ConfigurationId, "unavailable", reason,
                input.SourceUnit, input.SignalUnit, supportId, warmup, originalRepresentation, smoothedRepresentation,
                removedRepresentation, residualRepresentation, weightsRepresentation, taperedRepresentation,
                frequencyAnalysis, unavailable, UnavailableOriginalFidelity("unavailable_reconstruction", reason));
        }

        ScientificReconstruction reconstruction = configuration.ReconstructionMethod switch
        {
            ScientificReconstructionMethod.Rm1 or ScientificReconstructionMethod.Rm2 => ReconstructByInverse(
                input.SignalUnit, supportId, absoluteCoordinates, localCoordinates, smoothed, removed, residual,
                taperedResidual, spectrum.FullSpectrum, selection, configuration, cancellationToken),
            ScientificReconstructionMethod.Rm3 => ReconstructByHarmonicFit(
                input.SignalUnit, supportId, absoluteCoordinates, localCoordinates, smoothed, residual, taperedResidual, removed,
                selection, configuration, cache, spectrum.CacheKey, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(configuration.ReconstructionMethod)),
        };

        ScientificOriginalDomainFidelity originalFidelity = reconstruction.AvailabilityStatus != "available"
            ? UnavailableOriginalFidelity("unavailable_reconstruction", reconstruction.AvailabilityReason)
            : configuration.ReconstructionTarget == ScientificReconstructionTarget.TaperedResidual
                ? UnavailableOriginalFidelity("not_applicable_tapered_domain", "A tapered-residual reconstruction is not an original-signal reconstruction.")
                : CreateOriginalDomainFidelity(originalRepresentation, reconstruction, supportId, absoluteCoordinates,
                    localCoordinates, configuration.Smoothing);
        string status = reconstruction.AvailabilityStatus;
        return new(configuration.ConfigurationId, configuration.ConfigurationId, status, reconstruction.AvailabilityReason,
            input.SourceUnit, input.SignalUnit, supportId, warmup, originalRepresentation, smoothedRepresentation,
            removedRepresentation, residualRepresentation, weightsRepresentation, taperedRepresentation,
            frequencyAnalysis, reconstruction, originalFidelity);
    }

    private static ScientificReconstruction ReconstructByInverse(
        string unit,
        string supportId,
        IReadOnlyList<long> absoluteCoordinates,
        IReadOnlyList<int> localCoordinates,
        IReadOnlyList<double> smoothed,
        RemovedFit removed,
        IReadOnlyList<double> residual,
        IReadOnlyList<double> taperedResidual,
        IReadOnlyList<Complex> fullSpectrum,
        Fd5SelectionResult selection,
        ScientificAnalysisConfiguration configuration,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        HashSet<int> selectedBins = selection.Components.Where(component => component.IsSelected)
            .Select(component => component.PositiveBinIndex).ToHashSet();
        Complex[] inverse = FrequencyComponentSelector.Reconstruct(fullSpectrum, selectedBins);
        double[] targetDomainValues = inverse.Select(value => value.Real).ToArray();
        double maximumImaginaryResidual = inverse.Max(value => Math.Abs(value.Imaginary));
        double inputScale = Math.Max(1, (configuration.ReconstructionMethod == ScientificReconstructionMethod.Rm1
            ? taperedResidual : residual).Sum(value => Math.Abs(value)));
        double imaginaryTolerance = 64 * Epsilon * inverse.Length * inputScale;
        if (maximumImaginaryResidual > imaginaryTolerance)
        {
            return UnavailableReconstruction(configuration, unit, "failed",
                $"Inverse reconstruction has imaginary residual {maximumImaginaryResidual:R}, above tolerance {imaginaryTolerance:R}.",
                imaginaryResidual: maximumImaginaryResidual);
        }

        List<ScientificComponentContribution> contributions = CreateInverseContributions(
            fullSpectrum, selection, unit);
        List<ScientificComponentContribution> restored = RestoreRemovedComponent(removed, configuration, unit);
        double[] output = AddRestored(targetDomainValues, restored, configuration.ReconstructionTarget);
        string domain = TargetDomain(configuration.ReconstructionTarget);
        ScientificSeriesRepresentation target = TargetRepresentation(configuration, unit, supportId, smoothed,
            residual, taperedResidual, absoluteCoordinates, localCoordinates);
        ScientificPointwiseFidelity fidelity = ComputePointwiseFidelity(domain, supportId, unit, target.Values, output);
        Fd5DynamicFidelityAnalysis dynamic = AnalyzeDynamic(target, output, domain, supportId,
            absoluteCoordinates, localCoordinates);
        if (!ContributionsReconcile(output, contributions, restored, configuration.ReconstructionTarget))
        {
            return UnavailableReconstruction(configuration, unit, "failed",
                "Component and restored contributions do not reconcile to the declared reconstruction domain.",
                imaginaryResidual: maximumImaginaryResidual);
        }

        return new("available", null, configuration.ReconstructionMethod, configuration.ReconstructionTarget,
            domain, "Q", unit, Array.AsReadOnly(output), contributions.AsReadOnly(), restored.AsReadOnly(), null,
            maximumImaginaryResidual, fidelity, dynamic);
    }

    private static ScientificReconstruction ReconstructByHarmonicFit(
        string unit,
        string supportId,
        IReadOnlyList<long> absoluteCoordinates,
        IReadOnlyList<int> localCoordinates,
        IReadOnlyList<double> smoothed,
        IReadOnlyList<double> residual,
        IReadOnlyList<double> taperedResidual,
        RemovedFit removed,
        Fd5SelectionResult selection,
        ScientificAnalysisConfiguration configuration,
        AnalysisRequestCache cache,
        string spectrumCacheKey,
        CancellationToken cancellationToken)
    {
        bool selectedNyquist = selection.Components.Any(component => component.IsSelected && component.ComponentKind == "nyquist");
        if (selectedNyquist)
        {
            ScientificFitDiagnostics unsupportedNyquist = new("unavailable_unsupported_frequency_endpoint",
                "tensorspace.harmonic.unsupported_nyquist",
                "RM3 does not support a selected Nyquist singleton; no frequency was discarded or refitted.",
                residual.Count, null, null, null, null, null, HarmonicRegressor.AlgorithmDescriptor.Id,
                HarmonicRegressor.AlgorithmDescriptor.Version.ToString(), null, null);
            return UnavailableReconstruction(configuration, unit, "unavailable", unsupportedNyquist.ErrorMessage!,
                fitDiagnostics: unsupportedNyquist);
        }

        bool selectedDc = selection.Components.Any(component => component.IsSelected && component.ComponentKind == "dc");
        double[] frequencies = selection.Components
            .Where(component => component.IsSelected && component.ComponentKind == "conjugate_pair")
            .OrderBy(component => component.PositiveBinIndex)
            .Select(component => (double)component.PositiveBinIndex / residual.Count)
            .ToArray();
        if (frequencies.Length == 0 && !selectedDc)
        {
            ScientificFitDiagnostics emptyFit = new("unavailable_empty_frequency_set", "tensorspace.harmonic.empty_frequency_set",
                "RM3 requires at least one selected interior conjugate pair; DC is represented by the fit intercept.",
                residual.Count, null, null, null, null, null, HarmonicRegressor.AlgorithmDescriptor.Id,
                HarmonicRegressor.AlgorithmDescriptor.Version.ToString(), null, null);
            return UnavailableReconstruction(configuration, unit, "unavailable", emptyFit.ErrorMessage!,
                fitDiagnostics: emptyFit);
        }

        string fitKey = $"{spectrumCacheKey}|R={HashSamples(residual)}|RM3|{string.Join(",", frequencies.Select(value => value.ToString("R", CultureInfo.InvariantCulture)))}";
        if (!cache.Fits.TryGetValue(fitKey, out HarmonicFitComputation? fit))
        {
            SampledSeries sampled = new(residual.ToArray(), TimeAxis.CreateUniform(residual.Count, 1, "observation"), unit);
            HarmonicFitOptions options = new(frequencies, includeLinearTrend: false, illConditioningPolicy: IllConditioningPolicy.Reject);
            NumericResult<HarmonicFitResult> result = new HarmonicRegressor().Fit(sampled, options,
                new NumericContext(cancellationToken: cancellationToken));
            fit = result.IsSuccess
                ? HarmonicFitComputation.Success(result.Value)
                : HarmonicFitComputation.Failure(result.ErrorCode, result.ErrorMessage);
            cache.Fits.Add(fitKey, fit);
        }

        if (fit.Result is null)
        {
            ScientificFitDiagnostics failedFit = new("failed", fit.ErrorCode, fit.ErrorMessage, residual.Count,
                1 + (2 * frequencies.Length), null, null, null, null,
                HarmonicRegressor.AlgorithmDescriptor.Id, HarmonicRegressor.AlgorithmDescriptor.Version.ToString(), null, null);
            return UnavailableReconstruction(configuration, unit, "failed",
                $"TensorSpace harmonic fit failed: {fit.ErrorCode}: {fit.ErrorMessage}",
                fitDiagnostics: failedFit);
        }

        HarmonicFitResult fitResult = fit.Result;
        HarmonicFitDiagnostics diagnostics = fitResult.Diagnostics;
        if (!double.IsFinite(diagnostics.ConditionNumber) || diagnostics.ConditionNumber > MaximumHarmonicConditionNumber)
        {
            ScientificFitDiagnostics failedFit = CreateFitDiagnostics(fitResult, "failed",
                "tensorspace.harmonic.condition_number_exceeded",
                $"Condition number {diagnostics.ConditionNumber:R} exceeds the existing FD5 RM3 limit {MaximumHarmonicConditionNumber:R}.");
            return UnavailableReconstruction(configuration, unit, "failed", failedFit.ErrorMessage!,
                fitDiagnostics: failedFit);
        }

        double[] fitValues = Enumerable.Range(0, fitResult.ReconstructedSeries.Count)
            .Select(index => fitResult.ReconstructedSeries[index]).ToArray();
        List<ScientificComponentContribution> contributions = [];
        double center = (residual.Count - 1) / 2d;
        for (int componentIndex = 0; componentIndex < fitResult.Components.Length; componentIndex++)
        {
            FittedHarmonicComponent component = fitResult.Components[componentIndex];
            double[] values = Enumerable.Range(0, residual.Count).Select(index =>
            {
                double angle = 2 * Math.PI * component.FrequencyCyclesPerSample * (index - center);
                return (component.CosineCoefficient * Math.Cos(angle)) + (component.SineCoefficient * Math.Sin(angle));
            }).ToArray();
            int bin = checked((int)Math.Round(component.FrequencyCyclesPerSample * residual.Count));
            contributions.Add(new($"FIT/K{bin}", bin, component.FrequencyCyclesPerSample, unit, Array.AsReadOnly(values)));
        }

        double[] interceptValues = Enumerable.Repeat(fitResult.InterceptAtCenter, residual.Count).ToArray();
        contributions.Add(new("fit_intercept", null, null, unit, Array.AsReadOnly(interceptValues)));
        List<ScientificComponentContribution> restored = RestoreRemovedComponent(removed, configuration, unit);
        double[] output = AddRestored(fitValues, restored, configuration.ReconstructionTarget);
        string domain = TargetDomain(configuration.ReconstructionTarget);
        ScientificSeriesRepresentation target = TargetRepresentation(configuration, unit, supportId,
            smoothed, residual, taperedResidual, absoluteCoordinates, localCoordinates);
        ScientificPointwiseFidelity fidelity = ComputePointwiseFidelity(domain, supportId, unit, target.Values, output);
        Fd5DynamicFidelityAnalysis dynamic = AnalyzeDynamic(target, output, domain, supportId,
            absoluteCoordinates, localCoordinates);
        ScientificFitDiagnostics fitDiagnostics = CreateFitDiagnostics(fitResult, "available", null, null);
        if (!ContributionsReconcile(output, contributions, restored, configuration.ReconstructionTarget))
        {
            return UnavailableReconstruction(configuration, unit, "failed",
                "Harmonic component and restored contributions do not reconcile to the declared reconstruction domain.",
                fitDiagnostics: fitDiagnostics);
        }

        return new("available", null, configuration.ReconstructionMethod, configuration.ReconstructionTarget,
            domain, "Q", unit, Array.AsReadOnly(output), contributions.AsReadOnly(), restored.AsReadOnly(),
            fitDiagnostics, null, fidelity, dynamic);
    }

    private static ScientificAnalysisComparison CompareReconstructions(
        ScientificAnalysisResult first,
        ScientificAnalysisResult second)
    {
        if (first.Reconstruction.AvailabilityStatus != "available" || second.Reconstruction.AvailabilityStatus != "available")
        {
            return new(first.AnalysisId, second.AnalysisId, "unavailable_reconstruction",
                "Both analyses must have an available reconstruction for comparison.", null, null);
        }

        if (first.SupportId != second.SupportId)
        {
            return new(first.AnalysisId, second.AnalysisId, "unavailable_incompatible_support",
                "The explicit observation supports differ.", null, null);
        }

        if (first.Reconstruction.DomainId != second.Reconstruction.DomainId
            || first.Reconstruction.Unit != second.Reconstruction.Unit)
        {
            return new(first.AnalysisId, second.AnalysisId, "unavailable_incompatible_domain",
                "Reconstruction domains or signal units differ; the results are not comparable as equivalent methods.", null, null);
        }

        ScientificPointwiseFidelity pointwise = ComputePointwiseFidelity(first.Reconstruction.DomainId,
            first.SupportId, first.Reconstruction.Unit, first.Reconstruction.Values, second.Reconstruction.Values);
        ScientificSeriesRepresentation firstSeries = Representation(first.Reconstruction.RepresentationId,
            first.Reconstruction.DomainId, first.Reconstruction.Unit, first.SupportId, first.Reconstruction.Values,
            first.Original.AbsoluteObservationCoordinates, first.Original.LocalSampleCoordinates);
        ScientificSeriesRepresentation secondSeries = Representation(second.Reconstruction.RepresentationId,
            second.Reconstruction.DomainId, second.Reconstruction.Unit, second.SupportId, second.Reconstruction.Values,
            second.Original.AbsoluteObservationCoordinates, second.Original.LocalSampleCoordinates);
        Fd5DynamicFidelityAnalysis dynamic = Fd5DynamicFidelityAnalyzer.Analyze(
            ToDynamicSeries(firstSeries), ToDynamicSeries(secondSeries));
        return new(first.AnalysisId, second.AnalysisId, "available", null, pointwise, dynamic);
    }

    private static ScientificOriginalDomainFidelity CreateOriginalDomainFidelity(
        ScientificSeriesRepresentation original,
        ScientificReconstruction reconstruction,
        string supportId,
        IReadOnlyList<long> absoluteCoordinates,
        IReadOnlyList<int> localCoordinates,
        ScientificSmoothing smoothing)
    {
        if (original.Values.Count != reconstruction.Values.Count || original.SupportId != supportId)
        {
            return UnavailableOriginalFidelity("unavailable_incompatible_support", "Original and reconstructed supports differ.");
        }

        if (original.Unit != reconstruction.Unit)
        {
            return UnavailableOriginalFidelity("unavailable_incompatible_unit", "Source and signal units differ.");
        }

        ScientificPointwiseFidelity pointwise = ComputePointwiseFidelity("RT4_ORIGINAL_DISCREPANCY", supportId,
            original.Unit, original.Values, reconstruction.Values);
        ScientificSeriesRepresentation reconstructed = Representation(reconstruction.RepresentationId,
            reconstruction.DomainId, reconstruction.Unit, supportId, reconstruction.Values, absoluteCoordinates, localCoordinates);
        Fd5DynamicFidelityAnalysis dynamic = Fd5DynamicFidelityAnalyzer.AnalyzeRt4OriginalDiscrepancy(
            ToDynamicSeries(original), ToDynamicSeries(reconstructed));
        return smoothing == ScientificSmoothing.Identity
            ? new("available_reconstruction_vs_original", null, pointwise, dynamic)
            : new("available_transformed_vs_original_discrepancy", null, pointwise, dynamic);
    }

    private static ScientificPointwiseFidelity ComputePointwiseFidelity(
        string domain,
        string supportId,
        string unit,
        IReadOnlyList<double> target,
        IReadOnlyList<double> estimate)
    {
        if (target.Count != estimate.Count || target.Count == 0)
        {
            ScientificPointwiseMetric unavailable = new(null, null, 0, unit, "unavailable_incompatible_support",
                "Pointwise metrics require nonempty equal-length support.");
            return new(domain, supportId, 0, unavailable, unavailable, unavailable);
        }

        double[] errors = new double[target.Count];
        for (int index = 0; index < errors.Length; index++)
        {
            errors[index] = target[index] - estimate[index];
            if (!double.IsFinite(errors[index]))
            {
                ScientificPointwiseMetric unavailable = new(null, null, target.Count, unit,
                    "unavailable_non_finite_difference", $"Pointwise difference at index {index} is not finite.");
                return new(domain, supportId, target.Count, unavailable, unavailable, unavailable);
            }
        }

        double maximum = errors.Max(value => Math.Abs(value));
        double scale = Math.Max(1, maximum);
        double normalizedSum = errors.Sum(value => Math.Abs(value) / scale);
        double mae = (normalizedSum / errors.Length) * scale;
        double normalizedSquares = errors.Sum(value =>
        {
            double normalized = value / scale;
            return normalized * normalized;
        });
        double rmse = Math.Sqrt(normalizedSquares / errors.Length) * scale;
        if (!double.IsFinite(mae) || !double.IsFinite(rmse))
        {
            ScientificPointwiseMetric unavailable = new(null, null, errors.Length, unit,
                "unavailable_numerical_overflow", "Pointwise metric aggregation exceeded finite binary64 range.");
            return new(domain, supportId, errors.Length, unavailable, unavailable, unavailable);
        }

        double maeNumerator = normalizedSum * scale;
        double? rmseNumerator = scale <= Math.Sqrt(double.MaxValue / Math.Max(1, normalizedSquares))
            ? normalizedSquares * scale * scale
            : null;
        ScientificPointwiseMetric maeMetric = new(mae, double.IsFinite(maeNumerator) ? maeNumerator : null,
            errors.Length, unit, "available",
            double.IsFinite(maeNumerator) ? null : "Absolute-error numerator exceeds finite binary64 range.");
        ScientificPointwiseMetric rmseMetric = new(rmse, rmseNumerator, errors.Length, unit, "available",
            rmseNumerator.HasValue ? null : "Squared-error numerator exceeds finite binary64 range.");
        ScientificPointwiseMetric maximumMetric = new(maximum, maximum, errors.Length, unit, "available", null);
        return new(domain, supportId, errors.Length, maeMetric, rmseMetric, maximumMetric);
    }

    private static Fd5DynamicFidelityAnalysis AnalyzeDynamic(
        ScientificSeriesRepresentation target,
        IReadOnlyList<double> output,
        string domain,
        string supportId,
        IReadOnlyList<long> absoluteCoordinates,
        IReadOnlyList<int> localCoordinates)
    {
        ScientificSeriesRepresentation reconstructed = Representation("Q", domain, target.Unit, supportId,
            output, absoluteCoordinates, localCoordinates);
        return Fd5DynamicFidelityAnalyzer.Analyze(ToDynamicSeries(target), ToDynamicSeries(reconstructed));
    }

    private static Fd5DynamicSeries ToDynamicSeries(ScientificSeriesRepresentation representation) => new(
        representation.RepresentationId,
        representation.DomainId,
        representation.SupportId,
        representation.Unit,
        representation.Values,
        representation.AbsoluteObservationCoordinates,
        representation.LocalSampleCoordinates);

    private static ScientificSeriesRepresentation TargetRepresentation(
        ScientificAnalysisConfiguration configuration,
        string unit,
        string supportId,
        IReadOnlyList<double> smoothed,
        IReadOnlyList<double> residual,
        IReadOnlyList<double> taperedResidual,
        IReadOnlyList<long> absoluteCoordinates,
        IReadOnlyList<int> localCoordinates) => configuration.ReconstructionTarget switch
    {
        ScientificReconstructionTarget.TaperedResidual => Representation("W", "W", unit, supportId, taperedResidual, absoluteCoordinates, localCoordinates),
        ScientificReconstructionTarget.UntaperedResidual => Representation("R", "R", unit, supportId, residual, absoluteCoordinates, localCoordinates),
        ScientificReconstructionTarget.TransformedSignal => Representation("S", "S", unit, supportId, smoothed, absoluteCoordinates, localCoordinates),
        _ => throw new ArgumentOutOfRangeException(nameof(configuration.ReconstructionTarget)),
    };

    private static ScientificSeriesRepresentation Representation(
        string id,
        string domain,
        string unit,
        string supportId,
        IReadOnlyList<double> values,
        IReadOnlyList<long> absoluteCoordinates,
        IReadOnlyList<int> localCoordinates) => new(
            id, domain, supportId, unit, Array.AsReadOnly(values.ToArray()),
            Array.AsReadOnly(absoluteCoordinates.ToArray()), Array.AsReadOnly(localCoordinates.ToArray()));

    private static ScientificWarmupSupport CreateWarmup(
        ScientificAnalysisInput input,
        int windowStart,
        int warmupCount)
    {
        int start = windowStart - warmupCount;
        double[] values = input.Observations.Skip(start).Take(warmupCount).ToArray();
        long[] absoluteCoordinates = Enumerable.Range(0, warmupCount)
            .Select(index => checked(input.AbsoluteObservationOrigin + start + index)).ToArray();
        int[] localCoordinates = Enumerable.Range(0, warmupCount)
            .Select(index => checked(input.LocalSampleOrigin + start + index)).ToArray();
        return new($"{input.SupportId}/WARMUP/{start}/{warmupCount}", input.SignalUnit,
            Array.AsReadOnly(values), Array.AsReadOnly(absoluteCoordinates), Array.AsReadOnly(localCoordinates));
    }

    private static List<ScientificComponentContribution> CreateInverseContributions(
        IReadOnlyList<Complex> spectrum,
        Fd5SelectionResult selection,
        string unit)
    {
        List<ScientificComponentContribution> contributions = [];
        foreach (Fd5SelectionComponent component in selection.Components.Where(component => component.IsSelected))
        {
            int count = spectrum.Count;
            int bin = component.PositiveBinIndex;
            Complex coefficient = spectrum[bin];
            bool dc = bin == 0;
            bool nyquist = component.ComponentKind == "nyquist";
            double[] values = Enumerable.Range(0, count).Select(sample =>
            {
                if (dc)
                {
                    return coefficient.Real / count;
                }

                if (nyquist)
                {
                    return coefficient.Real / count * (sample % 2 == 0 ? 1 : -1);
                }

                double angle = 2 * Math.PI * bin * sample / count;
                return (2d / count) * ((coefficient.Real * Math.Cos(angle)) - (coefficient.Imaginary * Math.Sin(angle)));
            }).ToArray();
            contributions.Add(new(component.ComponentGroupId, component.PositiveBinIndex,
                (double)component.PositiveBinIndex / spectrum.Count, unit,
                Array.AsReadOnly(values)));
        }

        return contributions;
    }

    private static List<ScientificComponentContribution> RestoreRemovedComponent(
        RemovedFit removed,
        ScientificAnalysisConfiguration configuration,
        string unit)
    {
        if (configuration.ReconstructionTarget != ScientificReconstructionTarget.TransformedSignal)
        {
            return [];
        }

        return removed.Kind switch
        {
            ScientificRemovedComponent.None => [new("D:none", null, null, unit, Array.AsReadOnly(removed.Values.ToArray()))],
            ScientificRemovedComponent.Mean => [new("D:mean_level", null, null, unit, Array.AsReadOnly(removed.Values.ToArray()))],
            ScientificRemovedComponent.LinearTrend =>
            [
                new("D:intercept", null, null, unit, Array.AsReadOnly(removed.InterceptValues.ToArray())),
                new("D:linear_trend", null, null, unit, Array.AsReadOnly(removed.TrendValues.ToArray())),
            ],
            _ => throw new ArgumentOutOfRangeException(nameof(removed.Kind)),
        };
    }

    private static double[] AddRestored(
        IReadOnlyList<double> values,
        IReadOnlyList<ScientificComponentContribution> restored,
        ScientificReconstructionTarget target)
    {
        double[] output = values.ToArray();
        if (target == ScientificReconstructionTarget.TransformedSignal)
        {
            foreach (ScientificComponentContribution contribution in restored)
            {
                for (int index = 0; index < output.Length; index++)
                {
                    output[index] += contribution.Values[index];
                }
            }
        }

        EnsureFinite(output, "reconstruction");
        return output;
    }

    private static bool ContributionsReconcile(
        IReadOnlyList<double> output,
        IReadOnlyList<ScientificComponentContribution> contributions,
        IReadOnlyList<ScientificComponentContribution> restored,
        ScientificReconstructionTarget target)
    {
        if (output.Count == 0 || contributions.Count == 0)
        {
            return false;
        }

        double tolerance = 512 * Epsilon * output.Count * Math.Max(1, output.Max(value => Math.Abs(value)));
        for (int index = 0; index < output.Count; index++)
        {
            double sum = contributions.Sum(contribution => contribution.Values[index]);
            if (target == ScientificReconstructionTarget.TransformedSignal)
            {
                sum += restored.Sum(contribution => contribution.Values[index]);
            }

            if (!double.IsFinite(sum) || Math.Abs(sum - output[index]) > tolerance)
            {
                return false;
            }
        }

        return true;
    }

    private static ScientificReconstruction UnavailableReconstruction(
        ScientificAnalysisConfiguration configuration,
        string unit,
        string status,
        string? reason,
        double? imaginaryResidual = null,
        ScientificFitDiagnostics? fitDiagnostics = null) => new(
            status, reason, configuration.ReconstructionMethod, configuration.ReconstructionTarget,
            TargetDomain(configuration.ReconstructionTarget), "Q", unit, Array.Empty<double>(),
            Array.Empty<ScientificComponentContribution>(), Array.Empty<ScientificComponentContribution>(),
            fitDiagnostics, imaginaryResidual, null, null);

    private static ScientificOriginalDomainFidelity UnavailableOriginalFidelity(string status, string? reason) =>
        new(status, reason, null, null);

    private static string? CompatibilityReason(ScientificAnalysisConfiguration configuration)
    {
        if (configuration.ReconstructionMethod == ScientificReconstructionMethod.Rm1
            && configuration.ReconstructionTarget != ScientificReconstructionTarget.TaperedResidual)
        {
            return "RM1 is compatible only with the tapered-residual RT1/W target.";
        }

        if (configuration.ReconstructionMethod == ScientificReconstructionMethod.Rm2
            && configuration.ReconstructionTarget == ScientificReconstructionTarget.TaperedResidual)
        {
            return "RM2 is compatible only with the untapered residual or transformed-signal target.";
        }

        if (configuration.ReconstructionMethod == ScientificReconstructionMethod.Rm2
            && configuration.SpectralWindow != ScientificSpectralWindow.Rectangular)
        {
            return "RM2 requires a rectangular spectrum of the untapered residual.";
        }

        if (configuration.ReconstructionMethod == ScientificReconstructionMethod.Rm3
            && configuration.ReconstructionTarget == ScientificReconstructionTarget.TaperedResidual)
        {
            return "RM3 fits the untapered residual and cannot target the tapered residual.";
        }

        return null;
    }

    private static string TargetDomain(ScientificReconstructionTarget target) => target switch
    {
        ScientificReconstructionTarget.TaperedResidual => "W",
        ScientificReconstructionTarget.UntaperedResidual => "R",
        ScientificReconstructionTarget.TransformedSignal => "S",
        _ => throw new ArgumentOutOfRangeException(nameof(target)),
    };

    private static Fd5SelectionResult Select(
        string supportId,
        IReadOnlyList<double> samples,
        IReadOnlyList<Complex> fullSpectrum,
        ScientificSelectionConfiguration configuration,
        AnalysisRequestCache cache,
        string spectrumCacheKey)
    {
        string key = $"{spectrumCacheKey}|{supportId}|{configuration.Method}|{configuration.TopK}|{configuration.CumulativeEnergyFraction:R}";
        if (cache.Selections.TryGetValue(key, out Fd5SelectionResult? cached))
        {
            return cached;
        }

        Fd5SelectionResult result = configuration.Method switch
        {
            ScientificComponentSelection.Cs0 => FrequencyComponentSelector.SelectAll(supportId, samples, fullSpectrum),
            ScientificComponentSelection.Cs1 => FrequencyComponentSelector.SelectTopK(supportId, samples, fullSpectrum, configuration.TopK!.Value),
            ScientificComponentSelection.Cs2 => FrequencyComponentSelector.SelectLowFrequencyBand(supportId, samples, fullSpectrum),
            ScientificComponentSelection.Cs3 => FrequencyComponentSelector.SelectCumulativeEnergy(supportId, samples, fullSpectrum, configuration.CumulativeEnergyFraction!.Value),
            _ => throw new ArgumentOutOfRangeException(nameof(configuration.Method)),
        };
        Fd5SelectionResult immutableResult = result with
        {
            Components = Array.AsReadOnly(result.Components.ToArray()),
            KnownCoverage = Array.AsReadOnly(result.KnownCoverage.ToArray()),
        };
        cache.Selections.Add(key, immutableResult);
        return immutableResult;
    }

    private static SpectrumComputation GetSpectrum(
        IReadOnlyList<double> samples,
        string unit,
        WindowDefinition window,
        AnalysisRequestCache cache,
        CancellationToken cancellationToken)
    {
        string cacheKey = SpectrumKey(samples, unit, window);
        if (cache.Spectra.TryGetValue(cacheKey, out SpectrumComputation? cached))
        {
            return cached;
        }

        SampledSeries input = new(samples.ToArray(), TimeAxis.CreateUniform(samples.Count, 1, "observation"), unit);
        NumericResult<SpectrumResult> result = new SpectralEstimator().Estimate(input, window,
            new NumericContext(cancellationToken: cancellationToken));
        if (!result.IsSuccess)
        {
            SpectrumComputation failed = new(cacheKey, "failed", $"{result.ErrorCode}: {result.ErrorMessage}", [], []);
            cache.Spectra.Add(cacheKey, failed);
            return failed;
        }

        SpectrumResult spectrum = result.Value;
        if (spectrum.SampleCount != samples.Count || spectrum.ScalingConvention != DftScalingConvention.UnnormalizedForward
            || spectrum.Bins.Length != samples.Count / 2 + 1)
        {
            SpectrumComputation failed = new(cacheKey, "failed",
                "TensorSpace returned an unexpected sample count, forward convention, or one-sided bin count.", [], []);
            cache.Spectra.Add(cacheKey, failed);
            return failed;
        }

        Complex[] full = new Complex[samples.Count];
        for (int bin = 0; bin < spectrum.Bins.Length; bin++)
        {
            SpectrumBin coefficient = spectrum.Bins[bin];
            if (coefficient.Index != bin)
            {
                SpectrumComputation failed = new(cacheKey, "failed",
                    $"TensorSpace spectrum bin at position {bin} has index {coefficient.Index}.", [], []);
                cache.Spectra.Add(cacheKey, failed);
                return failed;
            }

            Complex value = new(coefficient.DftReal, coefficient.DftImaginary);
            full[bin] = value;
            bool singleton = bin == 0 || samples.Count % 2 == 0 && bin == samples.Count / 2;
            if (!singleton)
            {
                full[samples.Count - bin] = Complex.Conjugate(value);
            }
        }

        ScientificFrequencyBin[] frequencyBins = Enumerable.Range(0, full.Length).Select(bin =>
        {
            int signedBin = bin <= full.Length / 2 ? bin : bin - full.Length;
            double frequency = (double)signedBin / full.Length;
            return new ScientificFrequencyBin(signedBin, frequency,
                signedBin == 0 ? null : 1 / Math.Abs(frequency), full[bin], full[bin].Magnitude);
        }).ToArray();
        SpectrumComputation available = new(cacheKey, "available", null,
            Array.AsReadOnly(full), Array.AsReadOnly(frequencyBins));
        cache.Spectra.Add(cacheKey, available);
        return available;
    }

    private static string SpectrumKey(IReadOnlyList<double> samples, string unit, WindowDefinition window)
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendString(hash, unit);
        AppendString(hash, window.Type.ToString());
        AppendString(hash, window.Convention.ToString());
        AppendString(hash, samples.Count.ToString(CultureInfo.InvariantCulture));
        Span<byte> bytes = stackalloc byte[sizeof(long)];
        for (int index = 0; index < samples.Count; index++)
        {
            System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(bytes, BitConverter.DoubleToInt64Bits(samples[index]));
            hash.AppendData(bytes);
        }

        for (int index = 0; index < window.Coefficients.Length; index++)
        {
            System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(bytes, BitConverter.DoubleToInt64Bits(window.Coefficients[index]));
            hash.AppendData(bytes);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private static string HashSamples(IReadOnlyList<double> samples)
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> bytes = stackalloc byte[sizeof(long)];
        for (int index = 0; index < samples.Count; index++)
        {
            System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(bytes, BitConverter.DoubleToInt64Bits(samples[index]));
            hash.AppendData(bytes);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private static void AppendString(IncrementalHash hash, string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        hash.AppendData(bytes);
        hash.AppendData([0]);
    }

    private static ScientificFitDiagnostics CreateFitDiagnostics(
        HarmonicFitResult fit,
        string status,
        string? errorCode,
        string? errorMessage)
    {
        HarmonicFitDiagnostics diagnostics = fit.Diagnostics;
        return new(status, errorCode, errorMessage, diagnostics.SampleCount, diagnostics.ParameterCount,
            diagnostics.NumericalRank, diagnostics.ConditionNumber, fit.ResidualRootMeanSquare,
            fit.ResidualDegreesOfFreedom, HarmonicRegressor.AlgorithmDescriptor.Id,
            HarmonicRegressor.AlgorithmDescriptor.Version.ToString(), diagnostics.SolverName, diagnostics.SolverVersion)
        {
            PackageVersion = TensorSpaceIntegrationInfo.SignalProcessingPackageVersion.ToString(),
            RankTolerance = diagnostics.RankTolerance,
            CenterSampleIndex = diagnostics.CenterSampleIndex,
            SampleInterval = diagnostics.SampleInterval,
            SampleIntervalUnit = diagnostics.SampleIntervalUnit,
            FrequencyUnit = diagnostics.FrequencyUnit,
            IllConditioningPolicy = diagnostics.IllConditioningPolicy.ToString(),
            Warnings = diagnostics.Warnings.Select(warning => $"{warning.Code}: {warning.Message}").ToArray(),
        };
    }

    private static int SmoothingWidth(ScientificSmoothing smoothing) => smoothing switch
    {
        ScientificSmoothing.Identity => 1,
        ScientificSmoothing.TrailingMa2 => 2,
        ScientificSmoothing.TrailingMa3 => 3,
        ScientificSmoothing.TrailingMa5 => 5,
        _ => throw new ArgumentOutOfRangeException(nameof(smoothing)),
    };

    private static double[] Smooth(IReadOnlyList<double> source, int startIndex, int endIndex, ScientificSmoothing smoothing)
    {
        int width = SmoothingWidth(smoothing);
        double[] result = new double[endIndex - startIndex];
        for (int index = startIndex; index < endIndex; index++)
        {
            double sum = 0;
            for (int offset = 0; offset < width; offset++)
            {
                sum += source[index - width + 1 + offset] / width;
            }

            result[index - startIndex] = sum;
        }

        EnsureFinite(result, "causally smoothed signal");
        return result;
    }

    private static RemovedFit RemoveComponent(IReadOnlyList<double> signal, ScientificRemovedComponent kind)
    {
        if (kind == ScientificRemovedComponent.None)
        {
            double[] zeros = new double[signal.Count];
            return new(kind, zeros, zeros.ToArray(), zeros.ToArray());
        }

        if (kind == ScientificRemovedComponent.Mean)
        {
            double scale = Math.Max(1, signal.Max(value => Math.Abs(value)));
            double mean = signal.Average(value => value / scale) * scale;
            double[] values = Enumerable.Repeat(mean, signal.Count).ToArray();
            EnsureFinite(values, "removed mean level");
            return new(kind, values, values.ToArray(), new double[signal.Count]);
        }

        double center = (signal.Count - 1) / 2d;
        double scaleForFit = Math.Max(1, signal.Max(value => Math.Abs(value)));
        double meanScaled = signal.Average(value => value / scaleForFit);
        double denominator = Enumerable.Range(0, signal.Count).Sum(index => Math.Pow(index - center, 2));
        double slopeScaled = Enumerable.Range(0, signal.Count)
            .Sum(index => (index - center) * ((signal[index] / scaleForFit) - meanScaled)) / denominator;
        double intercept = meanScaled * scaleForFit;
        double slope = slopeScaled * scaleForFit;
        double[] interceptValues = Enumerable.Repeat(intercept, signal.Count).ToArray();
        double[] trendValues = Enumerable.Range(0, signal.Count).Select(index => slope * (index - center)).ToArray();
        double[] removed = interceptValues.Select((value, index) => value + trendValues[index]).ToArray();
        EnsureFinite(removed, "removed linear trend");
        return new(kind, removed, interceptValues, trendValues);
    }

    private static double[] Subtract(IReadOnlyList<double> first, IReadOnlyList<double> second, string description)
    {
        double[] result = first.Select((value, index) => value - second[index]).ToArray();
        EnsureFinite(result, description);
        return result;
    }

    private static double[] Multiply(IReadOnlyList<double> first, IReadOnlyList<double> second, string description)
    {
        double[] result = first.Select((value, index) => value * second[index]).ToArray();
        EnsureFinite(result, description);
        return result;
    }

    private static WindowType ToWindowType(ScientificSpectralWindow window) => window switch
    {
        ScientificSpectralWindow.Rectangular => WindowType.Rectangular,
        ScientificSpectralWindow.PeriodicHann => WindowType.Hann,
        ScientificSpectralWindow.PeriodicHamming => WindowType.Hamming,
        _ => throw new ArgumentOutOfRangeException(nameof(window)),
    };

    private static void ValidateInput(ScientificAnalysisInput input, ScientificObservationWindow window)
    {
        if (input.Observations.Count == 0 || input.Observations.Any(value => !double.IsFinite(value)))
        {
            throw new ArgumentException("Scientific analysis requires a nonempty finite observation series.", nameof(input));
        }

        if ((long)window.StartIndex + window.Count > input.Observations.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(window), "The explicit observation window exceeds the supplied series.");
        }

        _ = checked(input.AbsoluteObservationOrigin + input.Observations.Count - 1);
        _ = checked(input.LocalSampleOrigin + input.Observations.Count - 1);
    }

    private static void EnsureFinite(IEnumerable<double> values, string description)
    {
        if (values.Any(value => !double.IsFinite(value)))
        {
            throw new ArithmeticException($"Scientific analysis produced a non-finite value in {description}.");
        }
    }

    private sealed class AnalysisRequestCache
    {
        public Dictionary<string, SpectrumComputation> Spectra { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, Fd5SelectionResult> Selections { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, HarmonicFitComputation> Fits { get; } = new(StringComparer.Ordinal);
    }

    private sealed record SpectrumComputation(
        string CacheKey,
        string Status,
        string? Reason,
        IReadOnlyList<Complex> FullSpectrum,
        IReadOnlyList<ScientificFrequencyBin> Bins);

    private sealed record HarmonicFitComputation(HarmonicFitResult? Result, string? ErrorCode, string? ErrorMessage)
    {
        public static HarmonicFitComputation Success(HarmonicFitResult result) => new(result, null, null);

        public static HarmonicFitComputation Failure(string? errorCode, string? errorMessage) => new(null, errorCode, errorMessage);
    }

    private sealed record RemovedFit(
        ScientificRemovedComponent Kind,
        double[] Values,
        double[] InterceptValues,
        double[] TrendValues);
}
