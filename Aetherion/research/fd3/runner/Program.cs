using System.Text.Json;
using TensorSpace.Core.Data;
using TensorSpace.Core.Diagnostics;
using TensorSpace.Core.Execution;
using TensorSpace.SignalProcessing.Spectral;
using TensorSpace.SignalProcessing.Windows;

if (args.Length != 2 || args[0] != "--input")
{
    throw new ArgumentException("Usage: Aetherion.FD3.Runner --input <series JSON path>");
}

RunnerInput input = JsonSerializer.Deserialize<RunnerInput>(File.ReadAllText(args[1]), new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true,
}) ?? throw new InvalidDataException("FD3 runner input was empty.");

List<RunnerOutput> output = [];
foreach (RunnerSeries series in input.Series)
{
    if (series.ObservationCount <= 0 || series.Samples.Length < series.ObservationCount
        || series.Samples.Any(value => !double.IsFinite(value)))
    {
        throw new InvalidDataException($"FD3 series {series.SeriesId} has invalid samples or observation count.");
    }

    SampledSeries sampled = new(series.Samples, TimeAxis.CreateUniform(series.Samples.Length, 1, "observation"), "weighted-unit");
    WindowDefinition rectangular = WindowFunction.Create(series.Samples.Length, WindowType.Rectangular, WindowConvention.Periodic);
    NumericResult<SpectrumResult> result = new SpectralEstimator().Estimate(sampled, rectangular, new NumericContext());
    if (!result.IsSuccess)
    {
        throw new InvalidOperationException($"TensorSpace FFT failed for {series.SeriesId}: {result.ErrorCode}: {result.ErrorMessage}");
    }

    SpectrumResult spectrum = result.Value;
    output.Add(new RunnerOutput(series.SeriesId, series.ObservationCount, spectrum.SampleCount,
        spectrum.FrequencyResolution, spectrum.ScalingConvention.ToString(), spectrum.Bins.Select(bin =>
            new RunnerBin(bin.Index, bin.FrequencyCyclesPerSample, bin.DftReal, bin.DftImaginary,
                bin.OneSidedAmplitude)).ToArray()));
}

Console.WriteLine(JsonSerializer.Serialize(new RunnerResult(
    "TensorSpace.SignalProcessing.Spectral.SpectralEstimator",
    "MathNet.Numerics.IntegralTransforms.Fourier.Forward / FourierOptions.NoScaling",
    "preweighted samples; explicit rectangular estimator window",
    output), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));

sealed record RunnerInput(RunnerSeries[] Series);
sealed record RunnerSeries(string SeriesId, int ObservationCount, double[] Samples);
sealed record RunnerBin(int Index, double FrequencyCyclesPerSample, double DftReal, double DftImaginary, double EstimatorAmplitude);
sealed record RunnerOutput(string SeriesId, int ObservationCount, int FftLength, double FrequencyResolution,
    string ScalingConvention, RunnerBin[] Bins);
sealed record RunnerResult(string Implementation, string Backend, string Window, List<RunnerOutput> Series);
