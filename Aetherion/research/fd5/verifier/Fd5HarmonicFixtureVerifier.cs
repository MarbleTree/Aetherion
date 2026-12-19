using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Aetherion.FD5.Verifier;

public static class Fd5HarmonicFixtureVerifier
{
    private const double Epsilon = 2.2204460492503130808472633361816e-16;
    private const string DefinitionCommit = "3a4e119da391440dcbf873a6fda86f64d5e168c6";
    private const string Fd1Path = "Aetherion/docs/evidence/FD1/EXPECTATIONS_V1.md";
    private const string Fd4Path = "Aetherion/docs/evidence/FD4/EXPECTATIONS_V1.md";
    private const string Fd1Blob = "9a7f5df915f5ffd413d4fe1b6d23915f527a41a6";
    private const string Fd4Blob = "eda30b1b5a426d77a849ddeb3d1eeef07892eb09";
    private const string Fd51Manifest = "421604c6c1c56ea110edda208d8d66b46bbb744d3f514643c149464c09f81ce8";
    private const string Fd4Manifest = "e8db810cf7142c0e050a8906d1deaa1296d1bcd845bfc2ee65cb78bd4c2f7ab2";
    public const string AcceptedObservedFixtureDirectory = "Aetherion/docs/evidence/A2_1_2_2A_3_1_source_fixtures";

    private static readonly string[] FixtureOrder =
        ["C03", "C08", "C09", "A04c", "A09", "A10", "A02", "C07", "L10", "L11", "L12", "L13", "A01"];

    private static readonly IReadOnlyDictionary<string, (string CsvHash, string DatasetIdentity, string SegmentIdentity, string SegmentHash)> ObservedPins =
        new Dictionary<string, (string, string, string, string)>(StringComparer.Ordinal)
        {
            ["L10"] = ("898b8c0b7346ee70b851336f67af0ca428d92a0689e6695fb2c5c36ac32b21c1", "aetherion.a1.historical-import.v1:d486b370fa8064cdd69a51171149423c235d23100f4448d256316efe67a5ed18", "aetherion.a2.segmented-manifest.v1:faccfdf8f7a36ec4281323435bb2df0a0dc02c4826c2435e931ccc10d56daa3f", "e42a87fffeb633867776ad855ffb4c947fe68b72fb4208747d637322291ad301"),
            ["L11"] = ("ad3413a6962af02dcf6853237376f268153adaeca706578a309e73c3d0e526be", "aetherion.a1.historical-import.v1:dcaea9d02e9e14f081ccb16b98143fd08a036ac0f354c44eef243e388cd3ff27", "aetherion.a2.segmented-manifest.v1:df0d509fb8208bee00bb98d4547ac836b166b06f97bf3401d4bb7104b1301305", "d6598f494404685a824025f037df84a905eb2dfc890bebd5e2796bcc5974937c"),
            ["L12"] = ("0ad97b52fa9cf508883c7a286e3808469e82b28a033cba87c53e1beb7e23583c", "aetherion.a1.historical-import.v1:ed9fce4569802037515d8065bed0a08f2e8afc427851aa51bc0e563e4f480e5d", "aetherion.a2.segmented-manifest.v1:fdedf30fae1cc3f6623354c38f5d7b1199104690ed9324959021cb94453733e2", "597160da503bc84d778760bf95b3c5400b633671ab210988cee11def5d81abaa"),
            ["L13"] = ("70613003243a66dfe36ce9edd3dd00368c305e1bde6f7b8311949e6cb8557469", "aetherion.a1.historical-import.v1:88e8d80edb0ad3b2e5da2776747579020ae72ea95cafd28646e15b726400601a", "aetherion.a2.segmented-manifest.v1:78a8fb7f1e5d71a60289d811b29ce2a1721641af1f687c5345674e6e925bcf3d", "ae41281e155d359d2d1852f54fe0786951fbb2d03ffece93c099609fe3c60882"),
        };

    public static Dictionary<string, Dictionary<string, double[]>> Verify(
        string repositoryRoot,
        IReadOnlyDictionary<string, List<Dictionary<string, string>>> tables)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);
        ArgumentNullException.ThrowIfNull(tables);
        List<Dictionary<string, string>> provenance = tables["fixture_provenance.csv.gz"];
        Dictionary<string, FixtureSource> sources = FixtureOrder.ToDictionary(
            id => id, id => LoadSource(repositoryRoot, id), StringComparer.Ordinal);
        VerifyProvenanceRows(repositoryRoot, provenance, sources);

        Dictionary<string, Dictionary<string, string>> configurations = tables["study_configurations.csv.gz"]
            .ToDictionary(row => row["configuration_id"], StringComparer.Ordinal);
        Dictionary<string, Dictionary<string, Dictionary<int, double>>> representations = tables["representation_samples.csv.gz"]
            .GroupBy(row => row["configuration_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key,
                group => group.GroupBy(row => row["representation_id"], StringComparer.Ordinal)
                    .ToDictionary(series => series.Key,
                        series => series.ToDictionary(row => ParseInt(row["sample_index"]), row => ParseDouble(row["value"])),
                        StringComparer.Ordinal), StringComparer.Ordinal);
        List<Dictionary<string, string>> representationRows = tables["representation_samples.csv.gz"];
        string[] representationOrder = ["P", "S", "D", "R", "w", "W"];
        int rowIndex = 0;
        foreach (Dictionary<string, string> configuration in tables["study_configurations.csv.gz"])
        {
            int sampleCount = ParseInt(configuration["observation_count"]);
            for (int representationIndex = 0; representationIndex < representationOrder.Length; representationIndex++)
            {
                string representationId = representationOrder[representationIndex];
                for (int sample = 0; sample < sampleCount; sample++)
                {
                    Dictionary<string, string> row = representationRows[rowIndex++];
                    if (row["configuration_id"] != configuration["configuration_id"]
                        || row["fixture_id"] != configuration["fixture_id"]
                        || row["representation_id"] != representationId
                        || ParseInt(row["sample_index"]) != sample
                        || ParseInt(row["coordinate"]) != ParseInt(configuration["coordinate_origin"]) + sample
                        || row["availability_status"] != "available"
                        || row["value_unit"] != (representationId == "w" ? "1" : "arbitrary-signal-unit"))
                    {
                        throw new InvalidDataException("FD5.3 representation rows differ from their exact canonical configuration/representation/sample order or units.");
                    }
                }
            }
        }

        Dictionary<string, Dictionary<string, double[]>> independentlyReconstructed = new(StringComparer.Ordinal);

        foreach (Dictionary<string, string> configuration in configurations.Values)
        {
            string configurationId = configuration["configuration_id"];
            string fixtureId = configuration["fixture_id"];
            FixtureSource source = sources[fixtureId];
            string transform = configuration["transform_id"];
            string windowId = configuration["window_id"];
            if (!representations.TryGetValue(configurationId, out Dictionary<string, Dictionary<int, double>>? recorded))
            {
                throw new InvalidDataException($"FD5.3 fixture representations are missing for {configurationId}.");
            }

            double[] smoothed = IndependentlySmooth(source, transform);
            (double[] removed, double[] residual) = IndependentlyRemove(smoothed, transform);
            double[] window = IndependentlyCreateWindow(source.Values.Length, windowId);
            double[] weighted = residual.Select((value, index) => window[index] * value).ToArray();
            independentlyReconstructed.Add(configurationId, new Dictionary<string, double[]>(StringComparer.Ordinal)
            {
                ["P"] = source.Values,
                ["S"] = smoothed,
                ["D"] = removed,
                ["R"] = residual,
                ["w"] = window,
                ["W"] = weighted,
            });
            VerifySeries(recorded, "P", source.Values, configurationId, source.Values);
            VerifySeries(recorded, "S", smoothed, configurationId, source.Values);
            VerifySeries(recorded, "D", removed, configurationId, source.Values);
            VerifySeries(recorded, "R", residual, configurationId, source.Values);
            VerifySeries(recorded, "w", window, configurationId, source.Values);
            VerifySeries(recorded, "W", weighted, configurationId, source.Values);
        }

        return independentlyReconstructed;
    }

    public static IReadOnlyDictionary<string, string> VerifyAcceptedObservedSources(string repositoryRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);
        string root = Path.GetFullPath(repositoryRoot);
        Dictionary<string, string> hashes = new(StringComparer.Ordinal);
        foreach (string fixtureId in ObservedPins.Keys.OrderBy(id => id, StringComparer.Ordinal))
        {
            _ = LoadSource(root, fixtureId);
            hashes.Add(fixtureId, ObservedPins[fixtureId].CsvHash);
        }

        foreach ((string path, string blob) in new[] { (Fd1Path, Fd1Blob), (Fd4Path, Fd4Blob) })
        {
            string fullPath = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullPath)
                || RunGit(root, $"rev-parse {DefinitionCommit}:{path}").Trim() != blob
                || RunGit(root, $"hash-object {path}").Trim() != blob)
            {
                throw new InvalidDataException($"Accepted historical fixture definition is missing or differs from its pinned Git blob: {path}.");
            }
        }

        return hashes;
    }

    internal static (int CoordinateOrigin, string FormulaReference, string SourceManifestSha256, double[] Values, double[] Warmup)
        LoadObservedFixtureForTesting(string repositoryRoot, string fixtureId)
    {
        FixtureSource source = LoadSource(repositoryRoot, fixtureId);
        return (source.CoordinateOrigin, source.FormulaReference, source.SourceManifest ?? "\\N",
            source.Values, source.Warmup);
    }

    internal static void VerifyObservedFixtureProvenanceForTesting(
        string repositoryRoot,
        string fixtureId,
        Dictionary<string, string> row) => VerifyProvenance(repositoryRoot, row, LoadSource(repositoryRoot, fixtureId));

    internal static void VerifyFixtureProvenanceRowsForTesting(
        string repositoryRoot,
        IReadOnlyList<Dictionary<string, string>> rows)
    {
        Dictionary<string, FixtureSource> sources = FixtureOrder.ToDictionary(
            id => id, id => LoadSource(repositoryRoot, id), StringComparer.Ordinal);
        VerifyProvenanceRows(repositoryRoot, rows, sources);
    }

    internal static double[] SmoothForTesting(
        IReadOnlyList<double> samples,
        IReadOnlyList<double> warmup,
        int width)
    {
        FixtureSource fixture = new("synthetic", "fd4_control", Fd4Path, Fd4Blob,
            $"SUP/synthetic/N{samples.Count}/ORIGIN0", 0, "synthetic", null,
            samples.ToArray(), warmup.ToArray());
        return IndependentlySmooth(fixture, $"MA{width}");
    }

    internal static Dictionary<string, double[]> ReconstructForTesting(
        IReadOnlyList<double> samples,
        IReadOnlyList<double> warmup,
        string transform,
        string windowId)
    {
        FixtureSource fixture = new("synthetic", "fd4_control", Fd4Path, Fd4Blob,
            $"SUP/synthetic/N{samples.Count}/ORIGIN0", 0, "synthetic", null,
            samples.ToArray(), warmup.ToArray());
        double[] smoothed = IndependentlySmooth(fixture, transform);
        (double[] removed, double[] residual) = IndependentlyRemove(smoothed, transform);
        double[] window = IndependentlyCreateWindow(samples.Count, windowId);
        return new(StringComparer.Ordinal)
        {
            ["P"] = samples.ToArray(),
            ["S"] = smoothed,
            ["D"] = removed,
            ["R"] = residual,
            ["w"] = window,
            ["W"] = residual.Select((value, index) => window[index] * value).ToArray(),
        };
    }

    private static FixtureSource LoadSource(string root, string fixtureId)
    {
        if (ObservedPins.TryGetValue(fixtureId, out var pin))
        {
            string path = Path.Combine(root, AcceptedObservedFixtureDirectory.Replace('/', Path.DirectorySeparatorChar), fixtureId + ".csv");
            byte[] raw = File.ReadAllBytes(path);
            if (Hash(raw) != pin.CsvHash)
            {
                throw new InvalidDataException($"Accepted FD4 {fixtureId} source CSV digest differs from its fixed pin.");
            }

            string[] lines = new UTF8Encoding(false, true).GetString(raw).Split('\n');
            if (lines[0] != "Date,Open,High,Low,Close,AdjustedClose,Volume,DataAvailableAtUtc,ProviderRevisionId"
                || lines.Length < 434 || lines[0].Contains('\r'))
            {
                throw new InvalidDataException($"Accepted FD4 {fixtureId} source CSV has an unexpected schema or support.");
            }

            double Read(int coordinate)
            {
                string[] fields = lines[coordinate + 1].Split(',');
                if (fields.Length != 9 || fields[8] != $"aetherion.synthetic.long-window.v1:{coordinate:D4}")
                {
                    throw new InvalidDataException($"Accepted FD4 {fixtureId} source mapping failed at actual coordinate {coordinate}.");
                }

                return ParseDouble(fields[4]);
            }

            return new(fixtureId, "accepted_observed", Fd4Path, Fd4Blob, $"SUP/{fixtureId}/N32/ORIGIN400", 400,
                $"FD4/{fixtureId};source_identity={pin.DatasetIdentity};segmented_manifest={pin.SegmentIdentity}:{pin.SegmentHash}",
                Fd4Manifest, Enumerable.Range(400, 32).Select(Read).ToArray(), Enumerable.Range(396, 4).Select(Read).ToArray());
        }

        if (fixtureId == "A02")
        {
            double[] values = Enumerable.Range(0, 64).Select(EvaluateA02).ToArray();
            return new(fixtureId, "fd4_control", Fd4Path, Fd4Blob, "SUP/A02/N64/ORIGIN0", 0,
                "FD5.3/G2/A02", null, values, Enumerable.Range(-4, 4).Select(EvaluateA02).ToArray());
        }

        string sourcePath = fixtureId is "C03" or "C08" or "C09" or "C07" ? Fd1Path : Fd4Path;
        string sourceBlob = sourcePath == Fd1Path ? Fd1Blob : Fd4Blob;
        string fixtureType = sourcePath == Fd1Path ? "fd1_control" : "fd4_control";
        string formula = (fixtureType == "fd4_control" ? "FD4/" : "FD1/")
            + fixtureId + " in frozen accepted expectations V1";

        int count = fixtureId is "C03" or "C08" ? 16 : fixtureId == "C09" ? 32 : fixtureId == "C07" ? 40 : 64;
        double[] samples = Enumerable.Range(0, count).Select(index => EvaluateAnalytical(fixtureId, index)).ToArray();
        double[] warmup = Enumerable.Range(-4, 4).Select(index => EvaluateAnalyticalWarmup(fixtureId, index)).ToArray();
        return new(fixtureId, fixtureType, sourcePath, sourceBlob, $"SUP/{fixtureId}/N{count}/ORIGIN0", 0,
            formula, Fd51Manifest, samples, warmup);
    }

    private static void VerifyProvenance(string root, Dictionary<string, string> row, FixtureSource expected)
    {
        List<string> mismatches = CollectProvenanceMismatches(row, expected);
        AddHistoricalBlobMismatches(root, [expected], mismatches);
        ThrowProvenanceMismatches(mismatches);
    }

    private static void VerifyProvenanceRows(
        string root,
        IReadOnlyList<Dictionary<string, string>> rows,
        IReadOnlyDictionary<string, FixtureSource> sources)
    {
        List<string> mismatches = [];
        if (rows.Count != FixtureOrder.Length)
        {
            mismatches.Add($"Fixture provenance row count: expected '{FixtureOrder.Length}', actual '{rows.Count}' (FD5.3 frozen 13-fixture inventory).");
        }

        int comparableRows = Math.Min(rows.Count, FixtureOrder.Length);
        for (int index = 0; index < comparableRows; index++)
        {
            string expectedId = FixtureOrder[index];
            Dictionary<string, string> row = rows[index];
            if (!row.TryGetValue("fixture_id", out string? actualId) || actualId != expectedId)
            {
                AddProvenanceMismatch(mismatches, expectedId, "fixture_id", expectedId,
                    actualId ?? "<missing>", "FD5.3 frozen 13-fixture order");
            }

            mismatches.AddRange(CollectProvenanceMismatches(row, sources[expectedId]));
        }

        for (int index = comparableRows; index < FixtureOrder.Length; index++)
        {
            string fixtureId = FixtureOrder[index];
            AddProvenanceMismatch(mismatches, fixtureId, "fixture_id", fixtureId, "<missing row>", "FD5.3 frozen 13-fixture inventory");
        }

        for (int index = FixtureOrder.Length; index < rows.Count; index++)
        {
            string actualId = rows[index].TryGetValue("fixture_id", out string? value) ? value : "<missing>";
            AddProvenanceMismatch(mismatches, actualId, "fixture_id", "<no additional fixture>", actualId,
                "FD5.3 frozen 13-fixture inventory");
        }

        AddHistoricalBlobMismatches(root, sources.Values, mismatches);
        ThrowProvenanceMismatches(mismatches);
    }

    private static List<string> CollectProvenanceMismatches(Dictionary<string, string> row, FixtureSource expected)
    {
        string definitionVersion = expected.Type == "accepted_observed" ? "FD4-V1" : "V1";
        string sourceConfiguration = expected.Type == "accepted_observed"
            ? $"{expected.Id}-N32-s400-identity" : $"AC/G0/{expected.Id}/CS0";
        string manifestToken = expected.Id == "A02" ? "\\N" : expected.SourceManifest ?? "\\N";
        string definitionReference = expected.Id == "A02"
            ? "FD5.3 frozen protocol: analytic A02 fixture definition"
            : $"{expected.ProtocolPath} ({expected.Id}) at {DefinitionCommit}";
        string sourceReference = expected.Type == "accepted_observed"
            ? $"accepted FD4 source binding and {Fd4Manifest}"
            : expected.Id == "A02"
                ? "FD5.3 frozen protocol: analytic A02 fixture definition"
                : $"accepted FD5.1 package manifest {Fd51Manifest} and source configuration {sourceConfiguration}";
        (string Field, string Value, string Reference)[] fields =
        [
            ("fixture_type", expected.Type, definitionReference),
            ("source_protocol_path", expected.ProtocolPath, definitionReference),
            ("source_protocol_git_blob", expected.ProtocolBlob, definitionReference),
            ("source_commit", DefinitionCommit, definitionReference),
            ("definition_version", definitionVersion, definitionReference),
            ("observation_count", expected.Values.Length.ToString(CultureInfo.InvariantCulture), definitionReference),
            ("support_id", expected.SupportId, definitionReference),
            ("coordinate_origin", expected.CoordinateOrigin.ToString(CultureInfo.InvariantCulture), definitionReference),
            ("coordinate_unit", "observation", "FD5.3 frozen protocol support coordinates"),
            ("signal_unit", "arbitrary-signal-unit", "FD5.3 frozen protocol signal-unit contract"),
            ("formula_reference", expected.FormulaReference, definitionReference),
            ("source_configuration_id", sourceConfiguration, sourceReference),
            ("source_manifest_sha256", manifestToken, sourceReference),
        ];
        List<string> mismatches = [];
        foreach ((string field, string expectedValue, string reference) in fields)
        {
            string actualValue = row.TryGetValue(field, out string? value) ? value : "<missing>";
            if (actualValue != expectedValue)
            {
                AddProvenanceMismatch(mismatches, expected.Id, field, expectedValue, actualValue, reference);
            }
        }

        return mismatches;
    }

    private static void AddHistoricalBlobMismatches(
        string root,
        IEnumerable<FixtureSource> sources,
        List<string> mismatches)
    {
        foreach (FixtureSource source in sources.GroupBy(item => item.ProtocolPath, StringComparer.Ordinal).Select(group => group.First()))
        {
            string gitBlob = RunGit(root, $"rev-parse {DefinitionCommit}:{source.ProtocolPath}").Trim();
            if (gitBlob != source.ProtocolBlob)
            {
                foreach (FixtureSource fixture in sources.Where(item => item.ProtocolPath == source.ProtocolPath))
                {
                    AddProvenanceMismatch(mismatches, fixture.Id, "source_protocol_git_blob", fixture.ProtocolBlob,
                        gitBlob, $"historical Git object {DefinitionCommit}:{fixture.ProtocolPath}");
                }
            }
        }
    }

    private static void AddProvenanceMismatch(
        List<string> mismatches,
        string fixtureId,
        string field,
        string expected,
        string actual,
        string sourceReference) => mismatches.Add(
            $"fixture='{fixtureId}', field='{field}', expected='{expected}', actual='{actual}', source='{sourceReference}'.");

    private static void ThrowProvenanceMismatches(List<string> mismatches)
    {
        if (mismatches.Count > 0)
        {
            throw new InvalidDataException("FD5.3 fixture provenance mismatches:\n- " + string.Join("\n- ", mismatches));
        }
    }

    private static double[] IndependentlySmooth(FixtureSource source, string transform)
    {
        int width = transform switch
        {
            "MA2" => 2,
            "MA3" => 3,
            "MA5" => 5,
            _ => 1,
        };
        if (width == 1)
        {
            return source.Values.ToArray();
        }

        if (source.Warmup.Length != 4)
        {
            throw new InvalidDataException($"Fixture {source.Id} lacks the four frozen historical warm-up observations.");
        }

        double[] extended = source.Warmup.Skip(source.Warmup.Length - (width - 1)).Concat(source.Values).ToArray();
        double[] result = new double[source.Values.Length];
        for (int sample = 0; sample < result.Length; sample++)
        {
            double sum = 0;
            for (int offset = 0; offset < width; offset++)
            {
                sum += extended[sample + offset] / width;
            }

            result[sample] = sum;
        }

        return result;
    }

    private static (double[] Removed, double[] Residual) IndependentlyRemove(IReadOnlyList<double> values, string transform)
    {
        double[] removed = new double[values.Count];
        if (transform == "D-MEAN")
        {
            Array.Fill(removed, values.Average());
        }
        else if (transform == "D-LINEAR")
        {
            double xMean = (values.Count - 1) / 2d;
            double yMean = values.Average();
            double covariance = 0;
            double variance = 0;
            for (int index = 0; index < values.Count; index++)
            {
                double x = index - xMean;
                covariance += x * (values[index] - yMean);
                variance += x * x;
            }

            double slope = covariance / variance;
            for (int index = 0; index < values.Count; index++)
            {
                removed[index] = yMean + slope * (index - xMean);
            }
        }

        return (removed, values.Select((value, index) => value - removed[index]).ToArray());
    }

    private static double[] IndependentlyCreateWindow(int count, string windowId)
    {
        double[] window = new double[count];
        for (int sample = 0; sample < count; sample++)
        {
            window[sample] = windowId switch
            {
                "RECT" or "NONE" => 1,
                "PER-HANN" => 0.5 - (0.5 * Math.Cos((2 * Math.PI * sample) / count)),
                "PER-HAMM" => 0.54 - (0.46 * Math.Cos((2 * Math.PI * sample) / count)),
                _ => throw new InvalidDataException($"Unknown frozen FD5.3 window {windowId}.")
            };
        }

        return window;
    }

    internal static void VerifySeries(
        IReadOnlyDictionary<string, Dictionary<int, double>> recorded,
        string name,
        IReadOnlyList<double> expected,
        string configurationId,
        IReadOnlyList<double> source)
    {
        if (!recorded.TryGetValue(name, out Dictionary<int, double>? actual) || actual.Count != expected.Count)
        {
            throw new InvalidDataException($"FD5.3 {name} series is incomplete for {configurationId}.");
        }

        double tolerance = 64 * Epsilon * source.Count * Math.Max(1, source.Sum(Math.Abs));
        for (int sample = 0; sample < expected.Count; sample++)
        {
            if (!double.IsFinite(actual[sample]) || Math.Abs(actual[sample] - expected[sample]) > tolerance)
            {
                throw new InvalidDataException($"FD5.3 {name} series differs from its independently reconstructed fixture/preprocessing at {configurationId}/{sample}.");
            }
        }
    }

    private static double EvaluateAnalyticalWarmup(string fixtureId, int n) => EvaluateAnalytical(fixtureId, n);

    private static double EvaluateAnalytical(string fixtureId, int n)
    {
        double irregular = (0.22 * Math.Sin((2 * Math.PI * n * Math.Sqrt(2)) / 17 + 0.23))
            + (0.13 * Math.Cos((2 * Math.PI * n * Math.Sqrt(3)) / 11 - 0.41))
            + (0.09 * ((((5 * n) % 13) - 6) / 6d));
        return fixtureId switch
        {
            "C03" => 2 * Math.Cos((2 * Math.PI * 3 * n) / 16),
            "C07" => 100 + (4 * Math.Sin((2 * Math.PI * n) / 20)) + (1.5 * Math.Sin((2 * Math.PI * n) / 4)),
            "C08" => n == 3 ? 1 : 0,
            "C09" => Math.Cos((2 * Math.PI * 2.5 * n) / 32),
            "A01" => 4 + (1.2 * Math.Cos((2 * Math.PI * (1d / 8) * n) + 0.20)) + (0.7 * Math.Cos((2 * Math.PI * (5.25 / 64) * n) - 0.35)),
            "A04c" => Math.Cos((2 * Math.PI * (3.25 / 64) * n) + 0.25)
                + (0.5 * Math.Cos((2 * Math.PI * (1d / 4) * n) - 0.30)) + (n == 63 ? 2 : 0),
            "A09" => (0.020 * n) + Math.Cos((2 * Math.PI * (1d / 96) * n) + 0.30),
            "A10" => 4,
            _ => throw new InvalidDataException($"No accepted analytical definition for fixture {fixtureId}.")
        };
    }

    private static double EvaluateA02(int n) => (0.020 * n)
        + (1.2 * Math.Cos((2 * Math.PI * (1d / 8) * n) + 0.20))
        + (0.7 * Math.Cos((2 * Math.PI * (5.25 / 64) * n) - 0.35));

    private static string RunGit(string root, string arguments)
    {
        using System.Diagnostics.Process process = new()
        {
            StartInfo = new System.Diagnostics.ProcessStartInfo("git", arguments)
            {
                WorkingDirectory = root,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            }
        };
        process.Start();
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidDataException($"Historical fixture source verification failed: {error}");
        }

        return output;
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static int ParseInt(string value) => int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
    private static double ParseDouble(string value) => double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);

    private sealed record FixtureSource(
        string Id,
        string Type,
        string ProtocolPath,
        string ProtocolBlob,
        string SupportId,
        int CoordinateOrigin,
        string FormulaReference,
        string? SourceManifest,
        double[] Values,
        double[] Warmup);
}
