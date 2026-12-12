using System.Text.Json;
using TensorSpace.Core.Data;
using TensorSpace.Core.Execution;
using TensorSpace.SignalProcessing.Spectral;
using TensorSpace.SignalProcessing.Windows;

if (args.Length != 2 || args[0] != "--input")
{
    throw new ArgumentException("Usage: Aetherion.FD4.Runner --input <series JSON path>");
}

RunnerInput input = JsonSerializer.Deserialize<RunnerInput>(File.ReadAllText(args[1]), new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true,
}) ?? throw new InvalidDataException("FD4 runner input was empty.");

List<RunnerOutput> output = [];
foreach (RunnerSeries series in input.Series)
{
    if (series.Samples.Length == 0 || series.Samples.Any(value => !double.IsFinite(value)))
    {
        throw new InvalidDataException($"FD4 series {series.SeriesId} has invalid samples.");
    }

    SampledSeries sampled = new(series.Samples, TimeAxis.CreateUniform(series.Samples.Length, 1, "observation"), "weighted-unit");
    WindowDefinition rectangular = WindowFunction.Create(series.Samples.Length, WindowType.Rectangular, WindowConvention.Periodic);
    var result = new SpectralEstimator().Estimate(sampled, rectangular, new NumericContext());
    if (!result.IsSuccess)
    {
        throw new InvalidOperationException($"TensorSpace FFT failed for {series.SeriesId}: {result.ErrorCode}: {result.ErrorMessage}");
    }

    var spectrum = result.Value;
    output.Add(new RunnerOutput(series.SeriesId, series.Samples.Length, spectrum.SampleCount,
        spectrum.FrequencyResolution, spectrum.Bins.Select(bin => new RunnerBin(bin.Index,
            bin.FrequencyCyclesPerSample, bin.DftReal, bin.DftImaginary)).ToArray()));
}

Console.WriteLine(JsonSerializer.Serialize(new RunnerResult(
    "TensorSpace.SignalProcessing.Spectral.SpectralEstimator",
    "MathNet.Numerics.IntegralTransforms.Fourier.Forward / FourierOptions.NoScaling",
    output), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));

sealed record RunnerInput(RunnerSeries[] Series);
sealed record RunnerSeries(string SeriesId, double[] Samples);
sealed record RunnerBin(int Index, double FrequencyCyclesPerSample, double DftReal, double DftImaginary);
sealed record RunnerOutput(string SeriesId, int ObservationCount, int FftLength, double FrequencyResolution, RunnerBin[] Bins);
sealed record RunnerResult(string Implementation, string Backend, List<RunnerOutput> Series);
