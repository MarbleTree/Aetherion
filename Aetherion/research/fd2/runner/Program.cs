using System.Text.Json;
using TensorSpace.Core.Data;
using TensorSpace.Core.Diagnostics;
using TensorSpace.Core.Execution;
using TensorSpace.SignalProcessing.Spectral;
using TensorSpace.SignalProcessing.Windows;

if (args.Length != 2 || args[0] != "--input")
{
    throw new ArgumentException("Usage: Aetherion.FD2.Runner --input <series JSON path>");
}

RunnerInput input = JsonSerializer.Deserialize<RunnerInput>(File.ReadAllText(args[1]), new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true,
}) ?? throw new InvalidDataException("FD2 runner input was empty.");

List<RunnerOutputSeries> output = [];
foreach (RunnerSeries series in input.Series)
{
    if (series.Samples.Length == 0 || series.Samples.Any(value => !double.IsFinite(value)))
    {
        throw new InvalidDataException($"FD2 series {series.SignalId}/{series.Method} has invalid samples.");
    }

    SampledSeries sampled = new(series.Samples, TimeAxis.CreateUniform(series.Samples.Length, 1, "observation"), "synthetic-unit");
    NumericResult<SpectrumResult> result = new SpectralEstimator().Estimate(
        sampled,
        WindowFunction.Create(series.Samples.Length, WindowType.Rectangular, WindowConvention.Periodic),
        new NumericContext());
    if (!result.IsSuccess)
    {
        throw new InvalidOperationException($"TensorSpace FFT failed for {series.SignalId}/{series.Method}: {result.ErrorCode}: {result.ErrorMessage}");
    }

    SpectrumResult spectrum = result.Value;
    output.Add(new RunnerOutputSeries(
        series.SignalId,
        series.Method,
        series.Samples,
        series.Coordinates,
        series.Warmup,
        spectrum.SampleCount,
        spectrum.FrequencyResolution,
        spectrum.ScalingConvention.ToString(),
        spectrum.Bins.Select(bin => new RunnerBin(
            bin.Index,
            bin.FrequencyCyclesPerSample,
            bin.DftReal,
            bin.DftImaginary,
            bin.OneSidedAmplitude)).ToArray()));
}

Console.WriteLine(JsonSerializer.Serialize(new RunnerResult(
    "TensorSpace.SignalProcessing.Spectral.SpectralEstimator",
    "MathNet.Numerics.IntegralTransforms.Fourier.Forward / FourierOptions.NoScaling",
    "Rectangular",
    output), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));

sealed record RunnerInput(RunnerSeries[] Series);
sealed record RunnerSeries(string SignalId, string Method, double[] Samples, string[] Coordinates, WarmupRecord[] Warmup);
sealed record WarmupRecord(string Coordinate, double Value, int? PhysicalSourceRow, string? SessionDate,
    string? DataAvailableAtUtc, string? ProviderRevisionId);
sealed record RunnerBin(int Index, double FrequencyCyclesPerSample, double DftReal, double DftImaginary,
    double OneSidedAmplitude);
sealed record RunnerOutputSeries(string SignalId, string Method, double[] Samples, string[] Coordinates,
    WarmupRecord[] Warmup, int SampleCount, double FrequencyResolution, string ScalingConvention, RunnerBin[] Bins);
sealed record RunnerResult(string Implementation, string Backend, string Window, List<RunnerOutputSeries> Series);