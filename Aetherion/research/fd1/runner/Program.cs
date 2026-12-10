using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using TensorSpace.Core.Data;
using TensorSpace.Core.Diagnostics;
using TensorSpace.Core.Execution;
using TensorSpace.SignalProcessing.Spectral;
using TensorSpace.SignalProcessing.Windows;

if (args.Length != 2 || args[0] != "--fixture-root")
{
    throw new ArgumentException("Usage: Aetherion.FD1.Runner --fixture-root <accepted fixture directory>");
}

string fixtureRoot = Path.GetFullPath(args[1]);
List<ProbeSeries> inputs = CreateControls();
foreach (FixtureSpec spec in GetFixtureSpecs())
{
    string path = Path.Combine(fixtureRoot, spec.FileName);
    string digest = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
    if (!string.Equals(digest, spec.Sha256, StringComparison.Ordinal))
    {
        throw new InvalidDataException($"Accepted fixture digest mismatch for {spec.FileName}.");
    }

    List<FixturePoint> points = ReadFixture(path, spec.FixtureId);
    double[] samples = points.Select(point => point.Close).ToArray();
    inputs.Add(new ProbeSeries(
        $"F-{spec.FixtureId}-I",
        spec.FixtureId,
        "accepted-fixture-identity",
        $"Accepted baseline {spec.FixtureId} Close at scheduled ordinals 400-439",
        samples,
        points));
}

List<ProbeSeries> allSeries = [.. inputs];
foreach (ProbeSeries input in inputs.Where(item => item.Id.StartsWith("M", StringComparison.Ordinal)
    || item.Id.StartsWith("F-", StringComparison.Ordinal)))
{
    allSeries.Add(CreateMa2(input));
}

List<SeriesSpectrum> spectra = allSeries.Select(Analyze).ToList();
var result = new RunnerResult(
    "TensorSpace.SignalProcessing.Spectral.SpectralEstimator",
    "MathNet.Numerics.IntegralTransforms.Fourier.Forward / FourierOptions.NoScaling",
    "Rectangular",
    "cycles per observation",
    spectra);
Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    WriteIndented = false,
}));

static List<ProbeSeries> CreateControls()
{
    List<ProbeSeries> result = [];
    Add("C01", "zero", 16, n => 0, "x[n]=0");
    Add("C02", "constant", 15, _ => 3, "x[n]=3");
    Add("C03", "bin-centered-cosine", 16, n => 2 * Math.Cos(2 * Math.PI * 3 * n / 16), "x[n]=2 cos(2π·3n/16)");
    Add("C04", "bin-centered-sine", 15, n => 1.25 * Math.Sin(2 * Math.PI * 2 * n / 15), "x[n]=1.25 sin(2π·2n/15)");
    Add("C05", "phase-shifted-sinusoid", 40, n => 3 * Math.Cos(2 * Math.PI * 2 * n / 40 + 0.37), "x[n]=3 cos(2π·2n/40+0.37)");
    Add("C06", "alternating-nyquist", 16, n => n % 2 == 0 ? 1 : -1, "x[n]=(-1)^n");
    Add("C07", "illustrative-two-component", 40, n => 100 + (4 * Math.Sin(2 * Math.PI * n / 20)) + (1.5 * Math.Sin(2 * Math.PI * n / 4)), "x[n]=100+4 sin(2πn/20)+1.5 sin(2πn/4)");
    Add("C08", "isolated-impulse", 16, n => n == 3 ? 1 : 0, "x[n]=1 for n=3, otherwise 0");
    Add("C09", "non-bin-centered-cosine", 32, n => Math.Cos(2 * Math.PI * 2.5 * n / 32), "x[n]=cos(2π·2.5n/32)");
    Add("C10", "odd-length-control", 15, n => 1 + (0.75 * Math.Cos(2 * Math.PI * 3 * n / 15 + 0.2)), "x[n]=1+0.75 cos(2π·3n/15+0.2)");
    Add("M01", "long-period", 40, n => 4 * Math.Sin(2 * Math.PI * n / 20), "x[n]=4 sin(2πn/20)");
    Add("M02", "short-period", 40, n => 1.5 * Math.Sin(2 * Math.PI * n / 4), "x[n]=1.5 sin(2πn/4)");
    Add("M03", "illustrative-two-component", 40, n => 100 + (4 * Math.Sin(2 * Math.PI * n / 20)) + (1.5 * Math.Sin(2 * Math.PI * n / 4)), "x[n]=100+4 sin(2πn/20)+1.5 sin(2πn/4)");
    Add("M04", "alternating", 40, n => n % 2 == 0 ? 1 : -1, "x[n]=(-1)^n");
    return result;

    void Add(string id, string kind, int count, Func<int, double> sample, string formula)
    {
        result.Add(new ProbeSeries(id, kind, "mathematical-input", formula,
            Enumerable.Range(0, count).Select(sample).ToArray(), null));
    }
}

static ProbeSeries CreateMa2(ProbeSeries input)
{
    double warmup = input.FixturePoints is null
        ? EvaluateFormula(input.Id, -1)
        : input.FixturePoints[0].WarmupClose;
    double[] output = new double[input.Samples.Length];
    for (int i = 0; i < output.Length; i++)
    {
        double previous = i == 0 ? warmup : input.Samples[i - 1];
        output[i] = (input.Samples[i] + previous) / 2;
    }

    return new ProbeSeries(input.Id + "-MA2", input.Kind, input.Category + "-trailing-ma2",
        "y[n]=(x[n]+x[n-1])/2; complete support with frozen n=-1 warm-up", output, input.FixturePoints);
}

static double EvaluateFormula(string id, int n) => id switch
{
    "M01" => 4 * Math.Sin(2 * Math.PI * n / 20),
    "M02" => 1.5 * Math.Sin(2 * Math.PI * n / 4),
    "M03" => 100 + (4 * Math.Sin(2 * Math.PI * n / 20)) + (1.5 * Math.Sin(2 * Math.PI * n / 4)),
    "M04" => n % 2 == 0 ? 1 : -1,
    _ => throw new InvalidOperationException($"No analytic warm-up formula is registered for {id}.")
};

static List<FixturePoint> ReadFixture(string path, string fixtureId)
{
    string[] lines = File.ReadAllLines(path);
    string[] headers = lines[0].Split(',');
    Dictionary<string, int> column = headers.Select((value, index) => (value, index))
        .ToDictionary(pair => pair.value, pair => pair.index, StringComparer.Ordinal);
    string[] required = ["Date", "Close", "DataAvailableAtUtc", "ProviderRevisionId"];
    if (required.Any(name => !column.ContainsKey(name)))
    {
        throw new InvalidDataException($"Accepted fixture {fixtureId} has an unexpected header.");
    }

    List<FixturePoint> all = [];
    for (int lineIndex = 1; lineIndex < lines.Length; lineIndex++)
    {
        string[] fields = lines[lineIndex].Split(',');
        if (fields.Length != headers.Length)
        {
            throw new InvalidDataException($"Accepted fixture {fixtureId} row {lineIndex + 1} has an unexpected field count.");
        }

        all.Add(new FixturePoint(
            int.Parse(fields[column["ProviderRevisionId"]].Split(':').Last(), CultureInfo.InvariantCulture),
            lineIndex + 1,
            fields[column["Date"]],
            fields[column["DataAvailableAtUtc"]],
            fields[column["ProviderRevisionId"]],
            double.Parse(fields[column["Close"]], CultureInfo.InvariantCulture)));
    }

    if (all.Count != 512 || all.Select(point => point.Ordinal).Where((value, index) => value != index).Any())
    {
        throw new InvalidDataException($"Accepted fixture {fixtureId} does not retain the frozen 512-row source-history mapping.");
    }

    FixturePoint warmup = all[399];
    return all.Skip(400).Take(40).Select(point => point with
    {
        WarmupClose = warmup.Close,
        WarmupPhysicalSourceRow = warmup.PhysicalSourceRow,
        WarmupSessionDate = warmup.SessionDate,
        WarmupDataAvailableAtUtc = warmup.DataAvailableAtUtc,
        WarmupProviderRevisionId = warmup.ProviderRevisionId,
    }).ToList();
}

static SeriesSpectrum Analyze(ProbeSeries input)
{
    int count = input.Samples.Length;
    SampledSeries sampled = new(input.Samples, TimeAxis.CreateUniform(count, 1, "observation"), "synthetic-unit");
    NumericResult<SpectrumResult> result = new SpectralEstimator().Estimate(
        sampled,
        WindowFunction.Create(count, WindowType.Rectangular, WindowConvention.Periodic),
        new NumericContext());
    if (!result.IsSuccess)
    {
        throw new InvalidOperationException($"TensorSpace FFT failed for {input.Id}: {result.ErrorCode}: {result.ErrorMessage}");
    }

    SpectrumResult spectrum = result.Value;
    return new SeriesSpectrum(
        input.Id,
        input.Kind,
        input.Category,
        input.Formula,
        input.Samples,
        input.FixturePoints,
        spectrum.SampleCount,
        spectrum.FrequencyResolution,
        spectrum.ScalingConvention.ToString(),
        spectrum.Bins.Select(bin => new PositiveBin(
            bin.Index,
            bin.FrequencyCyclesPerSample,
            bin.DftReal,
            bin.DftImaginary,
            bin.OneSidedAmplitude,
            bin.OneSidedPowerSpectralDensity)).ToArray());
}

static FixtureSpec[] GetFixtureSpecs() =>
[
    new("L04", "L04.csv", "060ad968f29b4127f71742ab205da2e4e90cf76eb6431f102ce8c042ad90387f"),
    new("L05", "L05.csv", "267950511f8382902ecbd5bbe417f935d4b08fa7798689586c61544296f1380a"),
    new("L06", "L06.csv", "8920c3b7706f17a36589c6389ebed1ffcd1f04b07109ce9516c8ec5e51ca691a"),
];

sealed record FixtureSpec(string FixtureId, string FileName, string Sha256);
sealed record ProbeSeries(string Id, string Kind, string Category, string Formula, double[] Samples, List<FixturePoint>? FixturePoints);
sealed record FixturePoint(int Ordinal, int PhysicalSourceRow, string SessionDate, string DataAvailableAtUtc,
    string ProviderRevisionId, double Close, double WarmupClose = double.NaN, int WarmupPhysicalSourceRow = 0,
    string WarmupSessionDate = "", string WarmupDataAvailableAtUtc = "", string WarmupProviderRevisionId = "");
sealed record PositiveBin(int Index, double FrequencyCyclesPerObservation, double DftReal, double DftImaginary,
    double OneSidedAmplitude, double TensorSpaceOneSidedPowerSpectralDensity);
sealed record SeriesSpectrum(string Id, string Kind, string Category, string Formula, double[] Samples,
    List<FixturePoint>? FixturePoints, int SampleCount, double FrequencyResolution, string ScalingConvention,
    PositiveBin[] PositiveBins);
sealed record RunnerResult(string Implementation, string Backend, string Window, string FrequencyUnit,
    List<SeriesSpectrum> Series);
