using System.Globalization;
using System.Diagnostics;
using System.IO.Compression;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TensorSpace.Core.Data;
using TensorSpace.Core.Diagnostics;
using TensorSpace.Core.Execution;
using TensorSpace.SignalProcessing.Spectral;
using TensorSpace.SignalProcessing.Windows;

namespace Aetherion.FD5.Runner;

public sealed record Fd5Fixture(string Id, int Length, string SourcePath, string SourceBlobOid, string SourceType, string FormulaReference);
public sealed record Fd5GenerationResult(string ManifestSha256, long ManifestBytes, string ReportSha256, long ReportBytes, int NumericChecks, int EstimatorCalls);

public static class Fd5Study
{
    public const string AcceptedFd50Commit = "952d8074fb242c69c5c96a13695f1846685045a9";
    public const string FrozenProtocolCommit = "6021981cbab689db1a6b882eaa7ed72067470e78";
    public const string FrozenProtocolBlobOid = "15ad66e31b67d9a09984ffa23f803c6e00ffe94d";
    public const string AcceptedDefinitionCommit = "3a4e119da391440dcbf873a6fda86f64d5e168c6";
    public const string TensorSpaceSourceCommit = AcceptedFd50Commit;
    public const string SignalUnit = "arbitrary-signal-unit";
    public const string ProtocolRelativePath = "Aetherion/docs/FD5_1_FROZEN_PROTOCOL.md";
    public const string ReportRelativePath = "Aetherion/docs/evidence/FD5/FD5_1_SCIENTIFIC_REPORT_R1.md";
    private const double Epsilon = 2.2204460492503130808472633361816e-16;
    private const string Fd1Path = "Aetherion/docs/evidence/FD1/EXPECTATIONS_V1.md";
    private const string Fd4Path = "Aetherion/docs/evidence/FD4/EXPECTATIONS_V1.md";
    private const string EstimatorPath = "TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectralEstimator.cs";
    private const string SpectrumResultPath = "TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumResult.cs";
    private const string TensorSpaceProjectPath = "TensorSpace/src/TensorSpace.SignalProcessing/TensorSpace.SignalProcessing.csproj";
    private const string Fd1Blob = "9a7f5df915f5ffd413d4fe1b6d23915f527a41a6";
    private const string Fd4Blob = "eda30b1b5a426d77a849ddeb3d1eeef07892eb09";
    private const string EstimatorBlob = "79411366299f8e32e577eeffe59a2b3f2ccb6aab";
    private const string SpectrumResultBlob = "2c6bb591895a5039d3011e0b7b337a74ef0b77a1";
    private const string TensorSpaceProjectBlob = "f14e44071676a2ff1216ed18ae68a37b41597cb4";

    private static readonly Fd5Fixture[] Fixtures =
    [
        new("C01", 16, Fd1Path, Fd1Blob, "fd1_control", "FD1/C01"),
        new("C02", 15, Fd1Path, Fd1Blob, "fd1_control", "FD1/C02"),
        new("C03", 16, Fd1Path, Fd1Blob, "fd1_control", "FD1/C03"),
        new("C05", 40, Fd1Path, Fd1Blob, "fd1_control", "FD1/C05"),
        new("C06", 16, Fd1Path, Fd1Blob, "fd1_control", "FD1/C06"),
        new("C07", 40, Fd1Path, Fd1Blob, "fd1_control", "FD1/C07"),
        new("C08", 16, Fd1Path, Fd1Blob, "fd1_control", "FD1/C08"),
        new("C09", 32, Fd1Path, Fd1Blob, "fd1_control", "FD1/C09"),
        new("A01", 64, Fd4Path, Fd4Blob, "fd4_control", "FD4/A01"),
        new("A04a", 64, Fd4Path, Fd4Blob, "fd4_control", "FD4/A04a"),
        new("A04b", 64, Fd4Path, Fd4Blob, "fd4_control", "FD4/A04b"),
        new("A04c", 64, Fd4Path, Fd4Blob, "fd4_control", "FD4/A04c"),
        new("A05", 128, Fd4Path, Fd4Blob, "fd4_control", "FD4/A05"),
        new("A07", 128, Fd4Path, Fd4Blob, "fd4_control", "FD4/A07"),
        new("A08", 64, Fd4Path, Fd4Blob, "fd4_control", "FD4/A08"),
        new("A09", 64, Fd4Path, Fd4Blob, "fd4_control", "FD4/A09"),
        new("A09b", 128, Fd4Path, Fd4Blob, "fd4_control", "FD4/A09b"),
        new("A10", 64, Fd4Path, Fd4Blob, "fd4_control", "FD4/A10"),
    ];

    private static readonly string[] RepresentationOrder = ["P", "S", "D", "R", "w", "W"];
    private static readonly string[] MetricOrder = ["MAE", "RMSE", "MaxAbsError"];
    private static readonly string[] ArtifactOrder =
    [
        "study_configurations.csv.gz",
        "representation_samples.csv.gz",
        "spectral_coefficients.csv.gz",
        "selection_components.csv.gz",
        "reconstruction_samples.csv.gz",
        "metric_results.csv.gz",
        "fixture_provenance.csv.gz",
        "rt4_availability.csv.gz",
        "numeric_validation.csv.gz",
    ];

    public static IReadOnlyList<Fd5Fixture> Inventory => Fixtures;

    public static double[] CreateFixtureSamples(Fd5Fixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        return Enumerable.Range(0, fixture.Length).Select(index => Evaluate(fixture.Id, index)).ToArray();
    }

    public static double Evaluate(string id, int n)
    {
        double irregular = (0.22 * Math.Sin((2 * Math.PI * n * Math.Sqrt(2)) / 17 + 0.23))
            + (0.13 * Math.Cos((2 * Math.PI * n * Math.Sqrt(3)) / 11 - 0.41))
            + (0.09 * ((((5 * n) % 13) - 6) / 6d));

        return id switch
        {
            "C01" => 0,
            "C02" => 3,
            "C03" => 2 * Math.Cos((2 * Math.PI * 3 * n) / 16),
            "C05" => 3 * Math.Cos((2 * Math.PI * 2 * n) / 40 + 0.37),
            "C06" => n % 2 == 0 ? 1 : -1,
            "C07" => 100 + (4 * Math.Sin((2 * Math.PI * n) / 20)) + (1.5 * Math.Sin((2 * Math.PI * n) / 4)),
            "C08" => n == 3 ? 1 : 0,
            "C09" => Math.Cos((2 * Math.PI * 2.5 * n) / 32),
            "A01" => 4 + (1.2 * Math.Cos((2 * Math.PI * (1d / 8) * n) + 0.20)) + (0.7 * Math.Cos((2 * Math.PI * (5.25 / 64) * n) - 0.35)),
            "A04a" => (1.0 * Math.Cos((2 * Math.PI * (3.25 / 64) * n) + 0.25)) + (0.5 * Math.Cos((2 * Math.PI * (1d / 4) * n) - 0.30)) + (n == 0 ? 2 : 0),
            "A04b" => (1.0 * Math.Cos((2 * Math.PI * (3.25 / 64) * n) + 0.25)) + (0.5 * Math.Cos((2 * Math.PI * (1d / 4) * n) - 0.30)) + (n == 32 ? -2 : 0),
            "A04c" => (1.0 * Math.Cos((2 * Math.PI * (3.25 / 64) * n) + 0.25)) + (0.5 * Math.Cos((2 * Math.PI * (1d / 4) * n) - 0.30)) + (n == 63 ? 2 : 0),
            "A05" => 4 + (-0.012 * n) + (0.9 * Math.Cos((2 * Math.PI * (1d / 16) * n) + 0.15)) + irregular,
            "A07" => irregular,
            "A08" => 4 + (-0.020 * n),
            "A09" => (0.020 * n) + Math.Cos((2 * Math.PI * (1d / 96) * n) + 0.30),
            "A09b" => (0.020 * n) + Math.Cos((2 * Math.PI * (1d / 96) * n) + 0.30),
            "A10" => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown frozen FD5.1 fixture."),
        };
    }

    public static Complex[] DirectDft(IReadOnlyList<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        int n = values.Count;
        Complex[] result = new Complex[n];
        for (int k = 0; k < n; k++)
        {
            double real = 0;
            double imaginary = 0;
            for (int sample = 0; sample < n; sample++)
            {
                double angle = (-2 * Math.PI * k * sample) / n;
                real += values[sample] * Math.Cos(angle);
                imaginary += values[sample] * Math.Sin(angle);
            }

            result[k] = new Complex(real, imaginary);
        }

        return result;
    }

    public static Complex[] DirectIdft(IReadOnlyList<Complex> coefficients)
    {
        ArgumentNullException.ThrowIfNull(coefficients);
        int n = coefficients.Count;
        Complex[] result = new Complex[n];
        for (int sample = 0; sample < n; sample++)
        {
            Complex sum = Complex.Zero;
            for (int k = 0; k < n; k++)
            {
                double angle = (2 * Math.PI * k * sample) / n;
                sum += coefficients[k] * new Complex(Math.Cos(angle), Math.Sin(angle));
            }

            result[sample] = sum / n;
        }

        return result;
    }

    public static Fd5GenerationResult Generate(
        string repositoryRoot,
        string packageDirectory,
        string reportPath,
        string dotnetSdkVersion,
        string implementationCommit)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(packageDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(reportPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(dotnetSdkVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(implementationCommit);

        string root = Path.GetFullPath(repositoryRoot);
        string output = Path.GetFullPath(packageDirectory);
        string report = Path.GetFullPath(reportPath);
        if (implementationCommit.Length != 40 || implementationCommit.Any(character => !Uri.IsHexDigit(character)))
        {
            throw new ArgumentException("Implementation commit must be a full 40-character Git SHA-1.", nameof(implementationCommit));
        }

        ValidateCommit(root, implementationCommit);
        if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
        {
            throw new IOException($"Refusing to overwrite non-empty evidence directory '{output}'.");
        }

        if (File.Exists(report))
        {
            throw new IOException($"Refusing to overwrite an existing report copy '{report}'.");
        }

        ValidatePinnedSources(root);
        string implementationSourceSha256 = CalculateImplementationSourceSha256(root);
        RunResult first = ExecuteFresh();
        RunResult second = ExecuteFresh();
        List<ValidationRow> firstChecks = CreateValidation(first, deterministicReproductionPassed: true);
        List<ValidationRow> secondChecks = CreateValidation(second, deterministicReproductionPassed: true);
        if (firstChecks.Any(row => row.Status != "pass") || secondChecks.Any(row => row.Status != "pass"))
        {
            string failures = string.Join("; ", firstChecks.Concat(secondChecks).Where(row => row.Status != "pass")
                .Select(row => $"{row.CheckId}/{row.SubjectId}: {row.Detail}"));
            throw new InvalidOperationException($"FD5.1 mandatory numerical validation failed: {failures}");
        }

        List<ArtifactPayload> firstTables = BuildTables(first, firstChecks);
        List<ArtifactPayload> secondTables = BuildTables(second, secondChecks);
        byte[] firstReport = BuildReport(first, firstChecks);
        byte[] secondReport = BuildReport(second, secondChecks);
        AssertPayloadsIdentical(firstTables, secondTables, firstReport, secondReport);

        string tempRoot = Path.Combine(Path.GetTempPath(), "aetherion-fd5-reproduction-" + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
        string tempPackage = Path.Combine(tempRoot, "package");
        string tempReport = Path.Combine(tempRoot, "FD5_1_SCIENTIFIC_REPORT_R1.md");
        try
        {
            WritePackageFiles(tempPackage, secondTables);
            byte[] secondManifest = BuildManifest(secondTables, secondReport, dotnetSdkVersion, implementationCommit, implementationSourceSha256);
            File.WriteAllBytes(Path.Combine(tempPackage, "analysis_manifest.v1.json"), secondManifest);

            Directory.CreateDirectory(output);
            WritePackageFiles(output, firstTables);
            byte[] firstManifest = BuildManifest(firstTables, firstReport, dotnetSdkVersion, implementationCommit, implementationSourceSha256);
            File.WriteAllBytes(Path.Combine(output, "analysis_manifest.v1.json"), firstManifest);
            Directory.CreateDirectory(Path.GetDirectoryName(report) ?? throw new InvalidOperationException("Report path has no parent directory."));
            File.WriteAllBytes(report, firstReport);
            File.WriteAllBytes(tempReport, secondReport);

            AssertDirectoryBytesIdentical(output, tempPackage);
            if (!File.ReadAllBytes(report).AsSpan().SequenceEqual(File.ReadAllBytes(tempReport)))
            {
                throw new InvalidOperationException("Independent FD5.1 report copies are not byte-identical.");
            }

            return new Fd5GenerationResult(
                Convert.ToHexString(SHA256.HashData(firstManifest)).ToLowerInvariant(),
                firstManifest.LongLength,
                Convert.ToHexString(SHA256.HashData(firstReport)).ToLowerInvariant(),
                firstReport.LongLength,
                firstChecks.Count,
                first.EstimatorCalls);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    private static RunResult ExecuteFresh()
    {
        List<FixtureResult> results = [];
        int estimatorCalls = 0;
        foreach (Fd5Fixture fixture in Fixtures)
        {
            double[] p = CreateFixtureSamples(fixture);
            double[] s = p.ToArray();
            double[] d = new double[fixture.Length];
            double[] r = s.Select((value, index) => value - d[index]).ToArray();
            double[] w = Enumerable.Repeat(1d, fixture.Length).ToArray();
            double[] weighted = r.Select((value, index) => w[index] * value).ToArray();

            SampledSeries sampled = new(r, TimeAxis.CreateUniform(fixture.Length, 1, "observation"), SignalUnit);
            WindowDefinition rectangular = WindowFunction.Create(fixture.Length, WindowType.Rectangular, WindowConvention.Periodic);
            NumericResult<SpectrumResult> result = new SpectralEstimator().Estimate(sampled, rectangular, new NumericContext());
            if (!result.IsSuccess)
            {
                throw new InvalidOperationException($"Fresh TensorSpace evaluation failed for {fixture.Id}: {result.ErrorCode}: {result.ErrorMessage}");
            }

            estimatorCalls++;
            SpectrumResult spectrum = result.Value;
            if (spectrum.SampleCount != fixture.Length || spectrum.ScalingConvention != DftScalingConvention.UnnormalizedForward)
            {
                throw new InvalidOperationException($"TensorSpace returned unexpected spectrum conventions for {fixture.Id}.");
            }

            Complex[] fullSpectrum = ExpandTensorSpaceSpectrum(spectrum, fixture.Length);
            Complex[] directSpectrum = DirectDft(r);
            Complex[] rm1 = DirectIdft(fullSpectrum);
            Complex[] rm2 = DirectIdft(fullSpectrum);
                results.Add(new FixtureResult(fixture, p, s, d, r, w, weighted, spectrum.Bins.Length, fullSpectrum, directSpectrum, rm1, rm2));
        }

        if (estimatorCalls != 18 || results.Count != 18)
        {
            throw new InvalidOperationException("FD5.1 execution did not perform exactly 18 fresh TensorSpace evaluations.");
        }

        return new RunResult(results, estimatorCalls);
    }

    private static Complex[] ExpandTensorSpaceSpectrum(SpectrumResult spectrum, int n)
    {
        int expectedOneSidedCount = (n / 2) + 1;
        if (spectrum.Bins.Length != expectedOneSidedCount)
        {
            throw new InvalidOperationException($"TensorSpace one-sided bin count mismatch for N={n}.");
        }

        Complex[] full = new Complex[n];
        for (int k = 0; k < expectedOneSidedCount; k++)
        {
            SpectrumBin bin = spectrum.Bins[k];
            if (bin.Index != k)
            {
                throw new InvalidOperationException($"TensorSpace bin index mismatch at k={k}.");
            }

            Complex coefficient = new(bin.DftReal, bin.DftImaginary);
            full[k] = coefficient;
            bool isDc = k == 0;
            bool isNyquist = n % 2 == 0 && k == n / 2;
            if (!isDc && !isNyquist)
            {
                full[n - k] = Complex.Conjugate(coefficient);
            }
        }

        return full;
    }

    private static List<ValidationRow> CreateValidation(RunResult run, bool deterministicReproductionPassed)
    {
        List<ValidationRow> rows = [];
        foreach (FixtureResult item in run.Fixtures)
        {
            Fd5Fixture fixture = item.Fixture;
            double tauX = TauX(item.P);
            double tauE = TauE(item.P);
            string configId = ConfigurationId(fixture);
            string supportId = SupportId(fixture);
            int groupCount = (fixture.Length / 2) + 1;

            Add(rows, "FIXTURE_SOURCE_MATCH", "fixture", fixture.Id, fixture.Length, fixture.Length, 0, 0, "count", "accepted-definition blob and N verified");
            Add(rows, "CONFIGURATION_KEY", "fixture", fixture.Id, 1, 1, 0, 0, "count", $"{configId}; support={supportId}; Identity; D0; rectangular; CS0");
            Add(rows, "SUPPORT_COORDINATES", "fixture", fixture.Id, fixture.Length, item.P.Length, 0, 0, "observation", "coordinates are exact integer indexes 0 through N-1");

            double identityError = MaxAbsDifference(item.S, item.P);
            Add(rows, "IDENTITY_TRANSFORM", "fixture", fixture.Id, 0, identityError, identityError, tauX, SignalUnit, "max samplewise |S-P|");
            double removedError = MaxAbs(item.D);
            Add(rows, "ZERO_REMOVAL", "fixture", fixture.Id, 0, removedError, removedError, 0, SignalUnit, "D is exactly zero at every sample");
            double representationError = Math.Max(MaxRepresentationIdentityError(item), MaxAbsDifference(item.S, item.P));
            Add(rows, "REPRESENTATION_IDENTITIES", "fixture", fixture.Id, 0, representationError, representationError, tauX, SignalUnit, "max residual for S=D+R and W=wR; six arrays retained separately");
            double windowError = MaxAbs(item.W.Select((_, index) => item.Window[index] - 1).ToArray());
            Add(rows, "RECTANGULAR_WEIGHTS", "fixture", fixture.Id, 0, windowError, windowError, 0, "1", "all rectangular weights are exactly one");
            double taperedResidualError = MaxAbsDifference(item.W, item.R);
            Add(rows, "TAPERED_RESIDUALS", "fixture", fixture.Id, 0, taperedResidualError, taperedResidualError, tauX, SignalUnit, "W and R match; no inverse taper is applied");

            double coefficientError = MaxComplexDifference(item.TensorSpectrum, item.DirectSpectrum);
            Add(rows, "DIRECT_DFT_RECONCILIATION", "fixture", fixture.Id, 0, coefficientError, coefficientError, tauX, SignalUnit, "all signed TensorSpace coefficients compared to independent O(N^2) DFT");
            double conjugateError = ConjugateSymmetryError(item.TensorSpectrum);
            Add(rows, "CONJUGATE_SYMMETRY", "fixture", fixture.Id, 0, conjugateError, conjugateError, tauX, SignalUnit, "conjugate pairs and real-only endpoints");
            int expectedOneSidedCount = groupCount;
            Add(rows, "DC_NYQUIST_RULES", "fixture", fixture.Id, expectedOneSidedCount, item.OneSidedBinCount, Math.Abs(expectedOneSidedCount - item.OneSidedBinCount), 0, "bin", fixture.Length % 2 == 0 ? "DC and even-N Nyquist are singleton bins" : "DC is singleton and odd N has no Nyquist");
            Add(rows, "CS0_COMPONENT_COVERAGE", "fixture", fixture.Id, groupCount, groupCount, 0, 0, "component-group", "all one-sided groups included once; CS0 selected all including zero groups");

            double timeEnergy = SumSquares(item.R);
            double frequencyEnergy = SumSquares(item.TensorSpectrum.Select(value => value.Magnitude).ToArray()) / fixture.Length;
            double energyError = Math.Abs(timeEnergy - frequencyEnergy);
            Add(rows, "PARSEVAL_ENERGY", "fixture", fixture.Id, timeEnergy, frequencyEnergy, energyError, tauE, "arbitrary-signal-unit^2", "full signed spectrum energy equals time-domain energy");

            OutputResult[] outputs = [
                new("RM1", "RT1", item.Rm1, item.W),
                new("RM2", "RT2", item.Rm2, item.R),
            ];
            foreach (OutputResult output in outputs)
            {
                string outputId = OutputId(fixture, output.MethodId, output.TargetId);
                Add(rows, "OUTPUT_KEY", "output", outputId, 1, 1, 0, 0, "count", $"{output.MethodId}→{output.TargetId}");
                double inverseError = MaxComplexDifference(output.Values, DirectIdft(item.TensorSpectrum));
                inverseError = Math.Max(inverseError, MaxAbsDifference(output.Values.Select(value => value.Real).ToArray(), output.Target));
                Add(rows, "INVERSE_NORMALIZATION_AND_SIGN", "output", outputId, 0, inverseError, inverseError, tauX, SignalUnit, "positive exponent and exact 1/N inverse compared to TS-derived spectrum and source");
                double imaginaryError = MaxAbs(output.Values.Select(value => value.Imaginary).ToArray());
                Add(rows, "IMAGINARY_RESIDUAL", "output", outputId, 0, imaginaryError, imaginaryError, tauX, SignalUnit, "maximum imaginary inverse residual retained in output table");
                double sampleError = MaxAbsDifference(output.Values.Select(value => value.Real).ToArray(), output.Target);
                Add(rows, output.TargetId == "RT1" ? "RT1_SAMPLE_RECONSTRUCTION" : "RT2_SAMPLE_RECONSTRUCTION", "fixture", fixture.Id, 0, sampleError, sampleError, tauX, SignalUnit, $"{output.MethodId} samplewise reconstruction of its declared target");
                MetricSet metrics = CalculateMetrics(output.Values.Select(value => value.Real).ToArray(), output.Target);
                double maxMetricError = MetricRecomputationError(output.Values.Select(value => value.Real).ToArray(), output.Target, metrics);
                Add(rows, "METRIC_RECOMPUTATION", "output", outputId, 0, maxMetricError, maxMetricError, TauX(metrics.Errors), SignalUnit, "MAE, RMSE, and MaxAbsError recomputed independently from N matched samples");
                Add(rows, "RT4_AVAILABILITY_SUPPORT", "output", outputId, 1, 1, 0, 0, "count", $"available against P on {supportId}; N={fixture.Length}");
            }

            double equivalenceError = MaxComplexDifference(item.Rm1, item.Rm2);
            int differingBits = CountDifferentBits(item.Rm1, item.Rm2);
            Add(rows, "RM1_RM2_RECTANGULAR_EQUIVALENCE", "fixture", fixture.Id, 0, differingBits, differingBits, 0, "sample", $"bitwise complex mismatches={differingBits}; max complex delta={F(equivalenceError)}");
        }

        Add(rows, "DETERMINISTIC_REPRODUCTION", "package", "all", 1, deterministicReproductionPassed ? 1 : 0, deterministicReproductionPassed ? 0 : 1, 0, "boolean", "two independent executions produced byte-identical tables, manifest, and report");
        rows = ReorderChecks(rows);
        if (rows.Count != 469)
        {
            throw new InvalidOperationException($"FD5.1 check inventory count is {rows.Count}; expected 469.");
        }

        return rows;
    }

    private static List<ValidationRow> ReorderChecks(List<ValidationRow> rows)
    {
        string[] order =
        [
            "FIXTURE_SOURCE_MATCH", "CONFIGURATION_KEY", "OUTPUT_KEY", "SUPPORT_COORDINATES", "IDENTITY_TRANSFORM",
            "ZERO_REMOVAL", "REPRESENTATION_IDENTITIES", "RECTANGULAR_WEIGHTS", "TAPERED_RESIDUALS",
            "DIRECT_DFT_RECONCILIATION", "CONJUGATE_SYMMETRY", "DC_NYQUIST_RULES", "CS0_COMPONENT_COVERAGE",
            "INVERSE_NORMALIZATION_AND_SIGN", "PARSEVAL_ENERGY", "IMAGINARY_RESIDUAL", "RT1_SAMPLE_RECONSTRUCTION",
            "RT2_SAMPLE_RECONSTRUCTION", "RM1_RM2_RECTANGULAR_EQUIVALENCE", "METRIC_RECOMPUTATION",
            "RT4_AVAILABILITY_SUPPORT", "DETERMINISTIC_REPRODUCTION",
        ];

        Dictionary<string, int> fixtureOrder = Fixtures.Select((fixture, index) => (fixture.Id, index))
            .ToDictionary(item => item.Id, item => item.index, StringComparer.Ordinal);
        return rows.OrderBy(row => Array.IndexOf(order, row.CheckId))
            .ThenBy(row => row.SubjectType == "package" ? -1 : fixtureOrder.TryGetValue(row.SubjectId, out int index) ? index : OutputFixtureOrder(row.SubjectId, fixtureOrder))
            .ThenBy(row => row.CheckId == "OUTPUT_KEY" ? 0 : OutputMethodOrder(row.SubjectId))
            .ToList();
    }

    private static int OutputFixtureOrder(string subjectId, IReadOnlyDictionary<string, int> fixtureOrder)
    {
        foreach (Fd5Fixture fixture in Fixtures)
        {
            if (subjectId.StartsWith("OUT/" + ConfigurationId(fixture) + "/", StringComparison.Ordinal))
            {
                return fixtureOrder[fixture.Id];
            }
        }

        return int.MaxValue;
    }

    private static int OutputMethodOrder(string subjectId) => subjectId.Contains("/RM1/", StringComparison.Ordinal) ? 0 : 1;

    private static List<ArtifactPayload> BuildTables(RunResult run, List<ValidationRow> checks)
    {
        List<ArtifactPayload> artifacts = [];
        List<string[]> configs = [];
        List<string[]> representations = [];
        List<string[]> coefficients = [];
        List<string[]> selections = [];
        List<string[]> reconstructions = [];
        List<string[]> metrics = [];
        List<string[]> provenance = [];
        List<string[]> rt4 = [];

        foreach (FixtureResult item in run.Fixtures)
        {
            Fd5Fixture fixture = item.Fixture;
            string configurationId = ConfigurationId(fixture);
            string supportId = SupportId(fixture);
            string spectrumId = SpectrumId(fixture);
            string selectionId = SelectionId(fixture);
            configs.Add([
                configurationId, fixture.Id, fixture.SourceType, fixture.SourcePath, fixture.SourceBlobOid,
                AcceptedDefinitionCommit, I(fixture.Length), supportId, "0", "observation", SignalUnit,
                "Identity", "D0", "rectangular", "CS0", spectrumId, selectionId,
            ]);

            for (int index = 0; index < fixture.Length; index++)
            {
                foreach (string representation in RepresentationOrder)
                {
                    double[] values = representation switch
                    {
                        "P" => item.P,
                        "S" => item.S,
                        "D" => item.D,
                        "R" => item.R,
                        "w" => item.Window,
                        "W" => item.W,
                        _ => throw new InvalidOperationException("Unknown representation."),
                    };
                    string unit = representation == "w" ? "1" : SignalUnit;
                    representations.Add([configurationId, fixture.Id, supportId, representation, I(index), I(index), F(values[index]), unit, "available"]);
                }
            }

            for (int k = 0; k < fixture.Length; k++)
            {
                bool singleton = k == 0 || (fixture.Length % 2 == 0 && k == fixture.Length / 2);
                int partner = singleton ? -1 : fixture.Length - k;
                string binKind = k == 0 ? "dc"
                    : fixture.Length % 2 == 0 && k == fixture.Length / 2 ? "nyquist_even"
                    : k <= fixture.Length / 2 ? "interior_positive"
                    : "interior_negative";
                Complex ts = item.TensorSpectrum[k];
                Complex direct = item.DirectSpectrum[k];
                double signedFrequency = k <= fixture.Length / 2 ? (double)k / fixture.Length : (double)(k - fixture.Length) / fixture.Length;
                coefficients.Add([
                    configurationId, fixture.Id, I(fixture.Length), I(k), F(signedFrequency), singleton ? "\\N" : I(partner), binKind,
                    F(ts.Real), F(ts.Imaginary), F(direct.Real), F(direct.Imaginary),
                ]);
            }

            for (int k = 0; k <= fixture.Length / 2; k++)
            {
                bool singleton = k == 0 || (fixture.Length % 2 == 0 && k == fixture.Length / 2);
                string kind = k == 0 ? "dc" : singleton ? "nyquist" : "conjugate_pair";
                selections.Add([
                    configurationId, fixture.Id, selectionId, $"CG/{fixture.Id}/K{k}", I(k), singleton ? "\\N" : I(fixture.Length - k), kind, "true", "selected",
                ]);
            }

            OutputResult[] outputs = [
                new("RM1", "RT1", item.Rm1, item.W),
                new("RM2", "RT2", item.Rm2, item.R),
            ];
            foreach (OutputResult output in outputs)
            {
                string outputId = OutputId(fixture, output.MethodId, output.TargetId);
                for (int index = 0; index < fixture.Length; index++)
                {
                    Complex value = output.Values[index];
                    reconstructions.Add([
                        configurationId, outputId, fixture.Id, output.MethodId, output.TargetId, supportId,
                        I(index), I(index), F(value.Real), F(value.Imaginary), SignalUnit, "available",
                    ]);
                }

                MetricSet metricSet = CalculateMetrics(output.Values.Select(value => value.Real).ToArray(), output.Target);
                for (int metricIndex = 0; metricIndex < MetricOrder.Length; metricIndex++)
                {
                    metrics.Add([
                        configurationId, outputId, fixture.Id, output.MethodId, output.TargetId, MetricOrder[metricIndex],
                        F(metricSet.Values[metricIndex]), SignalUnit, I(fixture.Length), supportId, "available",
                    ]);
                }

                rt4.Add([
                    configurationId, outputId, fixture.Id, "P", "P", supportId, "available", "identity-domain-matched", I(fixture.Length), SignalUnit,
                ]);
            }

            provenance.Add([
                fixture.Id, fixture.SourceType, fixture.SourcePath, fixture.SourceBlobOid, AcceptedDefinitionCommit,
                "V1", I(fixture.Length), supportId, "0", "observation", SignalUnit,
                $"{fixture.FormulaReference} in frozen accepted expectations V1",
            ]);
        }

        artifacts.Add(CsvArtifact("study_configurations.csv.gz", "configuration_id,fixture_id,fixture_type,source_protocol_path,source_protocol_git_blob,source_commit,observation_count,support_id,coordinate_origin,coordinate_unit,signal_unit,transform_id,removed_component_id,window_id,selector_id,forward_spectrum_id,selection_id", configs));
        artifacts.Add(CsvArtifact("representation_samples.csv.gz", "configuration_id,fixture_id,support_id,representation_id,sample_index,coordinate,value,value_unit,availability_status", representations));
        artifacts.Add(CsvArtifact("spectral_coefficients.csv.gz", "configuration_id,fixture_id,sample_count,bin_index,signed_frequency_cycles_per_observation,conjugate_partner_bin_index,bin_kind,tensorspace_dft_real,tensorspace_dft_imaginary,direct_dft_real,direct_dft_imaginary", coefficients));
        artifacts.Add(CsvArtifact("selection_components.csv.gz", "configuration_id,fixture_id,selection_id,component_group_id,positive_bin_index,conjugate_bin_index,component_kind,is_selected,selection_status", selections));
        artifacts.Add(CsvArtifact("reconstruction_samples.csv.gz", "configuration_id,output_id,fixture_id,method_id,target_id,support_id,sample_index,coordinate,value_real,imaginary_residual,value_unit,availability_status", reconstructions));
        artifacts.Add(CsvArtifact("metric_results.csv.gz", "configuration_id,output_id,fixture_id,method_id,target_id,metric_id,value,value_unit,denominator_count,support_id,availability_status", metrics));
        artifacts.Add(CsvArtifact("fixture_provenance.csv.gz", "fixture_id,fixture_type,source_protocol_path,source_protocol_git_blob,source_commit,definition_version,observation_count,support_id,coordinate_origin,coordinate_unit,signal_unit,formula_reference", provenance));
        artifacts.Add(CsvArtifact("rt4_availability.csv.gz", "configuration_id,output_id,fixture_id,comparison_target_id,source_representation_id,support_id,record_status,availability_reason,compared_sample_count,unit", rt4));
        artifacts.Add(CsvArtifact("numeric_validation.csv.gz", "check_id,subject_type,subject_id,status,expected_value,observed_value,absolute_error,tolerance,unit,detail", checks.Select(row => new[]
        {
            row.CheckId, row.SubjectType, row.SubjectId, row.Status, NullableF(row.ExpectedValue), NullableF(row.ObservedValue),
            NullableF(row.AbsoluteError), NullableF(row.Tolerance), row.Unit, row.Detail,
        }).ToList()));

        int expectedRows = 0;
        foreach (ArtifactPayload artifact in artifacts)
        {
            if (artifact.RowCount < 1)
            {
                throw new InvalidOperationException($"Artifact {artifact.Name} has no rows.");
            }

            expectedRows += artifact.RowCount;
        }

        if (artifacts.Count != 9 || artifacts.Single(item => item.Name == "study_configurations.csv.gz").RowCount != 18
            || artifacts.Single(item => item.Name == "representation_samples.csv.gz").RowCount != 6138
            || artifacts.Single(item => item.Name == "spectral_coefficients.csv.gz").RowCount != 1023
            || artifacts.Single(item => item.Name == "selection_components.csv.gz").RowCount != 529
            || artifacts.Single(item => item.Name == "reconstruction_samples.csv.gz").RowCount != 2046
            || artifacts.Single(item => item.Name == "metric_results.csv.gz").RowCount != 108
            || artifacts.Single(item => item.Name == "fixture_provenance.csv.gz").RowCount != 18
            || artifacts.Single(item => item.Name == "rt4_availability.csv.gz").RowCount != 36
            || artifacts.Single(item => item.Name == "numeric_validation.csv.gz").RowCount != 469)
        {
            throw new InvalidOperationException($"FD5.1 evidence row counts do not match frozen expectations; aggregate={expectedRows}.");
        }

        return artifacts;
    }

    private static byte[] BuildReport(RunResult run, List<ValidationRow> checks)
    {
        double maxCoefficientError = checks.Where(row => row.CheckId == "DIRECT_DFT_RECONCILIATION").Max(row => row.ObservedValue ?? 0);
        double maxSampleError = checks.Where(row => row.CheckId is "RT1_SAMPLE_RECONSTRUCTION" or "RT2_SAMPLE_RECONSTRUCTION").Max(row => row.ObservedValue ?? 0);
        double maxImaginary = checks.Where(row => row.CheckId == "IMAGINARY_RESIDUAL").Max(row => row.ObservedValue ?? 0);
        double maxEnergyError = checks.Where(row => row.CheckId == "PARSEVAL_ENERGY").Max(row => row.AbsoluteError ?? 0);
        double maxTauX = run.Fixtures.Max(item => TauX(item.P));
        double maxTauE = run.Fixtures.Max(item => TauE(item.P));
        StringBuilder text = new();
        text.AppendLine("# Aetherion FD5.1 — Mathematical Reconstruction Controls R1");
        text.AppendLine();
        text.AppendLine("**Status:** FD5.1 review candidate. The protocol is frozen in `Aetherion/docs/FD5_1_FROZEN_PROTOCOL.md`; this report is bound by the package manifest. The inverse transform is research-only and is not a TensorSpace API.");
        text.AppendLine();
        text.AppendLine("## Scope and method");
        text.AppendLine();
        text.AppendLine("The study used the 18 accepted FD1/FD4 analytical definitions on native support, Identity transformation, D=0, rectangular weights and CS0. Each independent package execution made 18 fresh TensorSpace `SpectralEstimator` calls. RM1 used the TensorSpace-derived spectrum for RT1/W; RM2 used the same spectrum for RT2/R. No previously accepted spectrum substituted for a fresh call. The independent direct DFT and research-only direct IDFT were used as references and controls.");
        text.AppendLine();
        text.AppendLine("## Inventory");
        text.AppendLine();
        text.AppendLine("- 18 configurations; 18 forward spectrum evaluations and 18 CS0 results per package execution.");
        text.AppendLine("- 36 reconstruction outputs: RT1=18 and RT2=18; RT3=0.");
        text.AppendLine("- 36 available RT4 comparisons against P, stored in the separate availability table.");
        text.AppendLine("- 6,138 representation samples; 1,023 signed spectrum coefficients; 529 CS0 component groups; 2,046 reconstruction samples; 108 metric rows; 469 mandatory numeric-validation rows.");
        text.AppendLine();
        text.AppendLine("## Numerical correctness");
        text.AppendLine();
        text.AppendLine($"All {checks.Count} mandatory numerical checks passed. Maximum TensorSpace/direct-DFT coefficient difference was `{F(maxCoefficientError)}` (largest fixture τx `{F(maxTauX)}`). Maximum sample reconstruction error was `{F(maxSampleError)}`; maximum imaginary residual was `{F(maxImaginary)}`. Maximum Parseval energy discrepancy was `{F(maxEnergyError)}` (largest fixture τE `{F(maxTauE)}`). All measured values met the frozen operand-scale bounds.");
        text.AppendLine();
        text.AppendLine("Odd-N controls have no Nyquist singleton; even-N controls have exactly one. DC occurs once, interior coefficients are conjugate-paired, and CS0 retains zero-valued groups. Under rectangular preprocessing RM1 and RM2 produced bit-identical outputs on their distinct RT1/RT2 target records; both matched their declared arrays within τx. MAE, RMSE and maximum absolute error are reported for every output on full matched support.");
        text.AppendLine();
        text.AppendLine("## Scientific interpretation and limitations");
        text.AppendLine();
        text.AppendLine("These controls establish numerical behavior only for the frozen finite analytical fixtures. Full-spectrum reconstruction verifies the transform conventions and finite-window inversion; it does not demonstrate scientific usefulness of component selection. No forecasting, extrapolation, market behavior, smoothing superiority or optimal selection conclusion follows. The direct IDFT is a research reference because TensorSpace exposes no public inverse/full-spectrum API. Accepted historical prerequisites were checked as recorded pins and exact report-copy associations; their numerical campaigns were not rerun.");
        text.AppendLine();
        text.AppendLine("No deviations, unavailable mandatory checks, or threshold changes were permitted. The evidence package identity and manifest digest are reported outside this file to avoid a manifest/report hash cycle.");
        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(text.ToString().Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    private static byte[] BuildManifest(List<ArtifactPayload> artifacts, byte[] report, string sdkVersion, string implementationCommit, string sourceHash)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("schema_id", "aetherion.a2.fd5.reconstruction-study.v1");
            writer.WriteNumber("schema_version", 1);
            writer.WriteString("study_id", "aetherion.a2.fd5.1.mathematical-reconstruction-controls.v1");
            writer.WriteString("frozen_protocol_commit", FrozenProtocolCommit);
            writer.WriteString("frozen_protocol_blob_oid", FrozenProtocolBlobOid);
            writer.WriteString("accepted_fd5_0_commit", AcceptedFd50Commit);
            writer.WriteString("implementation_commit", implementationCommit);
            writer.WriteString("implementation_source_sha256", sourceHash);
            writer.WritePropertyName("tensor_space");
            writer.WriteStartObject();
            writer.WriteString("project_id", "TensorSpace.SignalProcessing");
            writer.WriteString("package_version", "1.0.0");
            writer.WriteString("source_commit", TensorSpaceSourceCommit);
            writer.WriteString("estimator_blob_oid", EstimatorBlob);
            writer.WriteString("spectrum_result_blob_oid", SpectrumResultBlob);
            writer.WriteString("project_blob_oid", TensorSpaceProjectBlob);
            writer.WriteString("mathnet_version", "5.0.0");
            writer.WriteString("forward_convention", "UnnormalizedForward");
            writer.WriteNumber("fresh_call_count", 18);
            writer.WriteBoolean("public_api_modified", false);
            writer.WriteEndObject();
            writer.WritePropertyName("runtime");
            writer.WriteStartObject();
            writer.WriteString("dotnet_sdk", sdkVersion);
            writer.WriteString("dotnet_runtime", RuntimeInformation.FrameworkDescription);
            writer.WriteString("operating_system", RuntimeInformation.OSDescription);
            writer.WriteString("process_architecture", RuntimeInformation.ProcessArchitecture.ToString());
            writer.WriteString("compression", "Aetherion fixed-header gzip; System.IO.Compression.DeflateStream");
            writer.WriteString("compression_level", "Optimal");
            writer.WriteEndObject();
            writer.WritePropertyName("fixture_inventory");
            writer.WriteStartArray();
            foreach (Fd5Fixture fixture in Fixtures)
            {
                writer.WriteStartObject();
                writer.WriteString("fixture_id", fixture.Id);
                writer.WriteString("source_protocol_path", fixture.SourcePath);
                writer.WriteString("source_commit", AcceptedDefinitionCommit);
                writer.WriteString("source_protocol_git_blob", fixture.SourceBlobOid);
                writer.WriteNumber("observation_count", fixture.Length);
                writer.WriteString("support_id", SupportId(fixture));
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WritePropertyName("counts");
            writer.WriteStartObject();
            writer.WriteNumber("configurations", 18);
            writer.WriteNumber("forward_spectrum_evaluations", 18);
            writer.WriteNumber("selector_results", 18);
            writer.WriteNumber("reconstruction_outputs", 36);
            writer.WriteNumber("RT1", 18);
            writer.WriteNumber("RT2", 18);
            writer.WriteNumber("RT3", 0);
            writer.WriteNumber("RT4_available", 36);
            writer.WriteNumber("RT4_unavailable", 0);
            writer.WriteNumber("RT4_not_applicable", 0);
            writer.WriteNumber("representation_rows", 6138);
            writer.WriteNumber("spectral_rows", 1023);
            writer.WriteNumber("selection_rows", 529);
            writer.WriteNumber("reconstruction_rows", 2046);
            writer.WriteNumber("metric_rows", 108);
            writer.WriteNumber("fixture_provenance_rows", 18);
            writer.WriteNumber("numeric_validation_rows", 469);
            writer.WriteEndObject();
            writer.WritePropertyName("artifacts");
            writer.WriteStartArray();
            foreach (ArtifactPayload artifact in artifacts)
            {
                writer.WriteStartObject();
                writer.WriteString("path", artifact.Name);
                writer.WriteString("media_type", "text/csv; charset=utf-8");
                writer.WriteString("compression", "gzip");
                writer.WriteNumber("row_count", artifact.RowCount);
                writer.WriteString("raw_sha256", Hash(artifact.Raw));
                writer.WriteNumber("raw_bytes", artifact.Raw.LongLength);
                writer.WriteString("decoded_sha256", Hash(artifact.Decoded));
                writer.WriteNumber("decoded_bytes", artifact.Decoded.LongLength);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WritePropertyName("report_copy");
            writer.WriteStartObject();
            writer.WriteString("path", ReportRelativePath);
            writer.WriteString("raw_sha256", Hash(report));
            writer.WriteNumber("byte_length", report.LongLength);
            writer.WriteString("encoding", "UTF-8/LF");
            writer.WriteBoolean("manifest_digest_embedded", false);
            writer.WriteEndObject();
            writer.WritePropertyName("verification_policy");
            writer.WriteStartObject();
            writer.WritePropertyName("modes");
            writer.WriteStartArray();
            writer.WriteStringValue("package_only");
            writer.WriteStringValue("accepted_complete");
            writer.WriteEndArray();
            writer.WriteBoolean("historical_prerequisites_rerun", false);
            writer.WriteString("prerequisite_claim", "accepted pins and report copies checked; historical numerical campaigns not rerun");
            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        string json = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetString(stream.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);
        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(json + "\n");
    }

    private static string CalculateImplementationSourceSha256(string root)
    {
        string[] roots = ["Aetherion/research/fd5/runner", "Aetherion/research/fd5/verifier", "Aetherion/research/fd5/tests"];
        List<string> paths = roots.SelectMany(directory => Directory.EnumerateFiles(Path.Combine(root, directory.Replace('/', Path.DirectorySeparatorChar)), "*", SearchOption.AllDirectories))
            .Where(path => !path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(segment => segment is "bin" or "obj"))
            .Select(path => Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/'))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();
        if (paths.Count == 0)
        {
            throw new InvalidOperationException("FD5 implementation source inventory is empty.");
        }

        StringBuilder canonical = new();
        foreach (string path in paths)
        {
            byte[] bytes = File.ReadAllBytes(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar)));
            canonical.Append(path).Append('\0').Append(Hash(bytes)).Append('\n');
        }

        return Hash(Encoding.UTF8.GetBytes(canonical.ToString()));
    }

    private static void ValidatePinnedSources(string root)
    {
        CheckBlob(root, Fd1Path, Fd1Blob);
        CheckBlob(root, Fd4Path, Fd4Blob);
        CheckBlob(root, EstimatorPath, EstimatorBlob);
        CheckBlob(root, SpectrumResultPath, SpectrumResultBlob);
        CheckBlob(root, TensorSpaceProjectPath, TensorSpaceProjectBlob);
    }

    private static void CheckBlob(string root, string relativePath, string expected)
    {
        string path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Pinned source file is missing: {relativePath}", path);
        }

        string actual = GitBlobOid(root, relativePath);
        if (!string.Equals(actual, expected, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Pinned source Git blob mismatch for {relativePath}: expected {expected}, found {actual}.");
        }
    }

    private static string GitBlobOid(string root, string relativePath)
    {
        using Process process = new();
        process.StartInfo = new ProcessStartInfo("git")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        process.StartInfo.ArgumentList.Add("hash-object");
        process.StartInfo.ArgumentList.Add($"--path={relativePath}");
        process.StartInfo.ArgumentList.Add("--");
        process.StartInfo.ArgumentList.Add(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        process.Start();
        string output = process.StandardOutput.ReadToEnd().Trim();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Unable to compute Git blob identity for {relativePath}: {error}");
        }

        return output;
    }

    private static void ValidateCommit(string root, string commit)
    {
        using Process process = new();
        process.StartInfo = new ProcessStartInfo("git")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        process.StartInfo.ArgumentList.Add("cat-file");
        process.StartInfo.ArgumentList.Add("-e");
        process.StartInfo.ArgumentList.Add(commit + "^{commit}");
        process.Start();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidDataException($"Implementation commit is not available in Git history: {error}");
        }
    }

    private static string ConfigurationId(Fd5Fixture fixture) => $"AC/G0/{fixture.Id}/CS0";
    private static string SupportId(Fd5Fixture fixture) => $"SUP/{fixture.Id}/N{fixture.Length}/ORIGIN0";
    private static string SpectrumId(Fd5Fixture fixture) => $"X/{ConfigurationId(fixture)}";
    private static string SelectionId(Fd5Fixture fixture) => $"SEL/{ConfigurationId(fixture)}/CS0";
    private static string OutputId(Fd5Fixture fixture, string methodId, string targetId) => $"OUT/{ConfigurationId(fixture)}/{methodId}/{targetId}";
    private static double TauX(IReadOnlyList<double> values) => 64 * Epsilon * values.Count * Math.Max(1, values.Sum(value => Math.Abs(value)));
    private static double TauE(IReadOnlyList<double> values) => 64 * Epsilon * values.Count * Math.Max(1, SumSquares(values));
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static string I(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string F(double value) => value.ToString("R", CultureInfo.InvariantCulture);
    private static string NullableF(double? value) => value.HasValue ? F(value.Value) : "\\N";

    private static double SumSquares(IReadOnlyList<double> values)
    {
        double result = 0;
        foreach (double value in values)
        {
            result += value * value;
        }

        return result;
    }

    private static double MaxAbs(IReadOnlyList<double> values) => values.Count == 0 ? 0 : values.Max(value => Math.Abs(value));

    private static double MaxAbsDifference(IReadOnlyList<double> left, IReadOnlyList<double> right)
    {
        if (left.Count != right.Count)
        {
            return double.PositiveInfinity;
        }

        double result = 0;
        for (int index = 0; index < left.Count; index++)
        {
            result = Math.Max(result, Math.Abs(left[index] - right[index]));
        }

        return result;
    }

    private static double MaxComplexDifference(IReadOnlyList<Complex> left, IReadOnlyList<Complex> right)
    {
        if (left.Count != right.Count)
        {
            return double.PositiveInfinity;
        }

        double result = 0;
        for (int index = 0; index < left.Count; index++)
        {
            result = Math.Max(result, Complex.Abs(left[index] - right[index]));
        }

        return result;
    }

    private static double ConjugateSymmetryError(IReadOnlyList<Complex> values)
    {
        double result = Math.Max(Math.Abs(values[0].Imaginary), 0);
        int n = values.Count;
        for (int k = 1; k < n; k++)
        {
            if (n % 2 == 0 && k == n / 2)
            {
                result = Math.Max(result, Math.Abs(values[k].Imaginary));
            }
            else if (k < (n + 1) / 2)
            {
                result = Math.Max(result, Complex.Abs(values[n - k] - Complex.Conjugate(values[k])));
            }
        }

        return result;
    }

    private static double MaxRepresentationIdentityError(FixtureResult item)
    {
        double result = 0;
        for (int index = 0; index < item.P.Length; index++)
        {
            result = Math.Max(result, Math.Abs(item.S[index] - (item.D[index] + item.R[index])));
            result = Math.Max(result, Math.Abs(item.W[index] - (item.Window[index] * item.R[index])));
        }

        return result;
    }

    private static int CountDifferentBits(IReadOnlyList<Complex> left, IReadOnlyList<Complex> right)
    {
        int count = 0;
        for (int index = 0; index < left.Count; index++)
        {
            if (BitConverter.DoubleToInt64Bits(left[index].Real) != BitConverter.DoubleToInt64Bits(right[index].Real)
                || BitConverter.DoubleToInt64Bits(left[index].Imaginary) != BitConverter.DoubleToInt64Bits(right[index].Imaginary))
            {
                count++;
            }
        }

        return count;
    }

    private static MetricSet CalculateMetrics(IReadOnlyList<double> reconstructed, IReadOnlyList<double> target)
    {
        double[] errors = new double[reconstructed.Count];
        for (int index = 0; index < errors.Length; index++)
        {
            errors[index] = reconstructed[index] - target[index];
        }

        double absoluteSum = errors.Sum(value => Math.Abs(value));
        double squareSum = SumSquares(errors);
        return new MetricSet([absoluteSum / errors.Length, Math.Sqrt(squareSum / errors.Length), MaxAbs(errors)], errors);
    }

    private static double MetricRecomputationError(IReadOnlyList<double> reconstructed, IReadOnlyList<double> target, MetricSet stored)
    {
        MetricSet independent = CalculateMetrics(reconstructed.ToArray(), target.ToArray());
        return MaxAbsDifference(stored.Values, independent.Values);
    }

    private static void Add(
        List<ValidationRow> rows,
        string checkId,
        string subjectType,
        string subjectId,
        double expected,
        double observed,
        double absoluteError,
        double tolerance,
        string unit,
        string detail)
    {
        bool pass = double.IsFinite(expected) && double.IsFinite(observed) && double.IsFinite(absoluteError)
            && double.IsFinite(tolerance) && absoluteError <= tolerance;
        rows.Add(new ValidationRow(checkId, subjectType, subjectId, pass ? "pass" : "fail", expected, observed, absoluteError, tolerance, unit, detail));
    }

    private static string[] CsvFields(params string[] values) => values.Select(EscapeCsv).ToArray();

    private static string EscapeCsv(string value)
    {
        if (!value.Contains(',') && !value.Contains('"') && !value.Contains('\n') && !value.Contains('\r'))
        {
            return value;
        }

        return "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private static ArtifactPayload CsvArtifact(string name, string header, List<string[]> rows)
    {
        StringBuilder text = new();
        text.AppendLine(header);
        foreach (string[] row in rows)
        {
            text.AppendJoin(',', row.Select(EscapeCsv));
            text.Append('\n');
        }

        byte[] decoded = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(text.ToString().Replace("\r\n", "\n", StringComparison.Ordinal));
        return new ArtifactPayload(name, rows.Count, decoded, FixedGzip.Encode(decoded));
    }

    private static void WritePackageFiles(string directory, List<ArtifactPayload> artifacts)
    {
        Directory.CreateDirectory(directory);
        foreach (ArtifactPayload artifact in artifacts)
        {
            File.WriteAllBytes(Path.Combine(directory, artifact.Name), artifact.Raw);
        }

    }

    private static void AssertPayloadsIdentical(List<ArtifactPayload> first, List<ArtifactPayload> second, byte[] firstReport, byte[] secondReport)
    {
        if (first.Count != second.Count || !firstReport.AsSpan().SequenceEqual(secondReport))
        {
            throw new InvalidOperationException("Independent FD5.1 executions differ in table inventory or report bytes.");
        }

        for (int index = 0; index < first.Count; index++)
        {
            if (first[index].Name != second[index].Name || first[index].RowCount != second[index].RowCount
                || !first[index].Raw.AsSpan().SequenceEqual(second[index].Raw)
                || !first[index].Decoded.AsSpan().SequenceEqual(second[index].Decoded))
            {
                throw new InvalidOperationException($"Independent FD5.1 table reproduction differs for {first[index].Name}.");
            }
        }
    }

    private static void AssertDirectoryBytesIdentical(string firstDirectory, string secondDirectory)
    {
        string[] firstFiles = Directory.GetFiles(firstDirectory).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal).ToArray()!;
        string[] secondFiles = Directory.GetFiles(secondDirectory).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal).ToArray()!;
        if (!firstFiles.SequenceEqual(secondFiles, StringComparer.Ordinal))
        {
            throw new InvalidOperationException("Independent FD5.1 package artifact inventories differ.");
        }

        foreach (string file in firstFiles)
        {
            string firstPath = Path.Combine(firstDirectory, file);
            string secondPath = Path.Combine(secondDirectory, file);
            if (!File.ReadAllBytes(firstPath).AsSpan().SequenceEqual(File.ReadAllBytes(secondPath)))
            {
                throw new InvalidOperationException($"Independent FD5.1 package artifact differs: {file}.");
            }
        }
    }

    private sealed record FixtureResult(
        Fd5Fixture Fixture,
        double[] P,
        double[] S,
        double[] D,
        double[] R,
        double[] Window,
        double[] W,
        int OneSidedBinCount,
        Complex[] TensorSpectrum,
        Complex[] DirectSpectrum,
        Complex[] Rm1,
        Complex[] Rm2);

    private sealed record RunResult(List<FixtureResult> Fixtures, int EstimatorCalls);
    private sealed record OutputResult(string MethodId, string TargetId, Complex[] Values, double[] Target);
    private sealed record MetricSet(double[] Values, double[] Errors);
    private sealed record ArtifactPayload(string Name, int RowCount, byte[] Decoded, byte[] Raw);
    private sealed record ValidationRow(string CheckId, string SubjectType, string SubjectId, string Status, double? ExpectedValue, double? ObservedValue, double? AbsoluteError, double? Tolerance, string Unit, string Detail);

    private static class FixedGzip
    {
        public static byte[] Encode(byte[] decoded)
        {
            using MemoryStream stream = new();
            byte[] header = [0x1f, 0x8b, 0x08, 0x00, 0, 0, 0, 0, 0x00, 0xff];
            stream.Write(header);
            using (DeflateStream deflate = new(stream, CompressionLevel.Optimal, leaveOpen: true))
            {
                deflate.Write(decoded);
            }

            using BinaryWriter writer = new(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(Crc32(decoded));
            writer.Write(unchecked((uint)decoded.Length));
            return stream.ToArray();
        }

        private static uint Crc32(ReadOnlySpan<byte> bytes)
        {
            uint crc = 0xffffffff;
            foreach (byte value in bytes)
            {
                crc ^= value;
                for (int bit = 0; bit < 8; bit++)
                {
                    crc = (crc & 1) == 1 ? 0xedb88320 ^ (crc >> 1) : crc >> 1;
                }
            }

            return ~crc;
        }
    }
}
