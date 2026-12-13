using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aetherion.FD5.Verifier;

namespace Aetherion.FD5.Tests;

public sealed class Fd5PackageVerifierTests : IClassFixture<PackageFixture>
{
    private readonly PackageFixture _fixture;

    public Fd5PackageVerifierTests(PackageFixture fixture) => _fixture = fixture;

    [Fact]
    public void AcceptsFrozenPackageInPackageOnlyMode()
    {
        Fd5VerificationSummary result = Fd5PackageVerifier.Verify(
            _fixture.PackagePath,
            _fixture.ReportPath,
            _fixture.RepositoryRoot,
            Fd5VerificationMode.PackageOnly);

        Assert.Equal(9, result.ArtifactCount);
        Assert.Equal(469, result.NumericChecks);
        Assert.Equal("PackageOnly", result.VerificationMode);
        Assert.Null(result.ExternalAnchorSha256);
    }

    [Fact]
    public void AcceptsReviewCandidateOnlyWithThePinnedExternalAnchor()
    {
        Fd5VerificationSummary result = Fd5PackageVerifier.Verify(
            _fixture.PackagePath,
            _fixture.ReportPath,
            _fixture.RepositoryRoot,
            Fd5VerificationMode.ReviewCandidate,
            _fixture.AnchorPath,
            _fixture.AnchorSha256);

        Assert.Equal("ReviewCandidate", result.VerificationMode);
        Assert.Equal(_fixture.AnchorSha256, result.ExternalAnchorSha256);
    }

    [Fact]
    public void RejectsReboundPackageUnderUnchangedExternalAnchor()
    {
        string package = _fixture.CopyPackage("rebound-under-anchor");
        string report = _fixture.CopyReport("rebound-under-anchor");
        ApplyAttack("altered-metric-rebound-digest", package, report);

        Assert.Throws<InvalidDataException>(() => Fd5PackageVerifier.Verify(
            package,
            report,
            _fixture.RepositoryRoot,
            Fd5VerificationMode.ReviewCandidate,
            _fixture.AnchorPath,
            _fixture.AnchorSha256));
    }

    [Fact]
    public void RejectsMutatedAnchorWithoutANewExternalPin()
    {
        string alteredAnchor = Path.Combine(Path.GetDirectoryName(_fixture.AnchorPath)!, "altered-anchor.json");
        JsonObject anchor = JsonNode.Parse(File.ReadAllBytes(_fixture.AnchorPath))!.AsObject();
        anchor["status"] = "accepted";
        File.WriteAllText(alteredAnchor, JsonSerializer.Serialize(anchor, new JsonSerializerOptions { WriteIndented = true }).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n", new UTF8Encoding(false));

        Assert.Throws<InvalidDataException>(() => Fd5PackageVerifier.Verify(
            _fixture.PackagePath,
            _fixture.ReportPath,
            _fixture.RepositoryRoot,
            Fd5VerificationMode.ReviewCandidate,
            alteredAnchor,
            _fixture.AnchorSha256));
    }

    [Fact]
    public void ReviewCandidateAnchorCannotDeclareFinalAcceptance()
    {
        Assert.Throws<InvalidDataException>(() => Fd5PackageVerifier.Verify(
            _fixture.PackagePath,
            _fixture.ReportPath,
            _fixture.RepositoryRoot,
            Fd5VerificationMode.AcceptedComplete,
            _fixture.AnchorPath,
            _fixture.AnchorSha256));
    }

    [Fact]
    public void AcceptsR1WithTheSeparatelyPinnedAcceptedAnchor()
    {
        string packagePath = Path.Combine(_fixture.RepositoryRoot, "Aetherion", "research", "fd5", "results-fd5-1-r1");
        string reportPath = Path.Combine(_fixture.RepositoryRoot, "Aetherion", "docs", "evidence", "FD5", "FD5_1_SCIENTIFIC_REPORT_R1.md");
        string acceptanceAnchorPath = Path.Combine(_fixture.RepositoryRoot, "Aetherion", "docs", "evidence", "FD5", "FD5_1_R1_ACCEPTANCE_ANCHOR.json");
        Fd5VerificationSummary result = Fd5PackageVerifier.Verify(
            packagePath,
            reportPath,
            _fixture.RepositoryRoot,
            Fd5VerificationMode.AcceptedComplete,
            acceptanceAnchorPath,
            _fixture.AcceptanceAnchorSha256);

        Assert.Equal("AcceptedComplete", result.VerificationMode);
        Assert.Equal(_fixture.AcceptanceAnchorSha256, result.ExternalAnchorSha256);
    }

    [Fact]
    public void HistoricalSourceDigestUsesPinnedGitObjectsNotCurrentVerifier()
    {
        string currentVerifier = Path.Combine(_fixture.RepositoryRoot, "Aetherion", "research", "fd5", "verifier", "Fd5PackageVerifier.cs");
        Assert.Contains("VerifyHistoricalImplementationSource", File.ReadAllText(currentVerifier), StringComparison.Ordinal);

        Fd5PackageVerifier.VerifyHistoricalImplementationSource(
            _fixture.RepositoryRoot,
            "ef6de39e8b6c2e72439af257f5f066734ac2f307",
            "f0f11fec48406fa05d94efff1fd99b728449ddd6f7ba061af0f9a59aab34062d");
    }

    [Fact]
    public void RejectsIncorrectHistoricalSourceRevisionAssociation()
    {
        Assert.Throws<InvalidDataException>(() => Fd5PackageVerifier.VerifyHistoricalImplementationSource(
            _fixture.RepositoryRoot,
            "3668c384965205704c0afcc42345fe4ade41f7a6",
            "f0f11fec48406fa05d94efff1fd99b728449ddd6f7ba061af0f9a59aab34062d"));
    }

    [Fact]
    public void RejectsHistoricalSourceDigestMismatch()
    {
        Assert.Throws<InvalidDataException>(() => Fd5PackageVerifier.VerifyHistoricalImplementationSource(
            _fixture.RepositoryRoot,
            "ef6de39e8b6c2e72439af257f5f066734ac2f307",
            new string('0', 64)));
    }

    [Fact]
    public void RejectsReboundScientificReportWithIncorrectClaim()
    {
        string package = _fixture.CopyPackage("false-report-rebound");
        string report = _fixture.CopyReport("false-report-rebound");
        ApplyAttack("scientifically-false-report-rebound", package, report);

        Assert.Throws<InvalidDataException>(() => Fd5PackageVerifier.Verify(
            package,
            report,
            _fixture.RepositoryRoot,
            Fd5VerificationMode.PackageOnly));
    }

    [Theory]
    [InlineData("missing-signed-bin")]
    [InlineData("duplicate-signed-bin")]
    [InlineData("wrong-inverse-normalization")]
    [InlineData("wrong-exponent-sign")]
    [InlineData("corrupt-conjugate")]
    [InlineData("duplicate-dc")]
    [InlineData("duplicate-even-nyquist")]
    [InlineData("false-odd-nyquist")]
    [InlineData("missing-component-group")]
    [InlineData("extra-component-group")]
    [InlineData("missing-table-row")]
    [InlineData("extra-table-row")]
    [InlineData("altered-metric-stale-digest")]
    [InlineData("altered-metric-rebound-digest")]
    [InlineData("wrong-source-blob")]
    [InlineData("wrong-source-definition")]
    [InlineData("wrong-configuration-key")]
    [InlineData("wrong-output-key")]
    [InlineData("wrong-rt4-status")]
    [InlineData("wrong-rt4-support")]
    [InlineData("altered-report-bytes")]
    [InlineData("scientifically-false-report-rebound")]
    [InlineData("wrong-report-path")]
    [InlineData("wrong-protocol-identity")]
    [InlineData("unsafe-artifact-path")]
    [InlineData("extra-unmanifested-file")]
    [InlineData("wrong-tensorspace-revision")]
    [InlineData("manifest-report-cycle")]
    public void RejectsAdversarialPackageChanges(string attack)
    {
        string package = _fixture.CopyPackage(attack);
        string report = _fixture.CopyReport(attack);
        ApplyAttack(attack, package, report);

        Assert.Throws<InvalidDataException>(() => Fd5PackageVerifier.Verify(
            package,
            report,
            _fixture.RepositoryRoot,
            Fd5VerificationMode.PackageOnly));
    }

    [Fact]
    public void AcceptedCompleteRequiresAnExternalManifestDigest()
    {
        Assert.Throws<InvalidDataException>(() => Fd5PackageVerifier.Verify(
            _fixture.PackagePath,
            _fixture.ReportPath,
            _fixture.RepositoryRoot,
            Fd5VerificationMode.AcceptedComplete));
    }

    private static void ApplyAttack(string attack, string package, string report)
    {
        switch (attack)
        {
            case "missing-signed-bin":
                EditCsv(package, "spectral_coefficients.csv.gz", rows => rows.RemoveAt(1), rebind: true);
                break;
            case "duplicate-signed-bin":
                EditCsv(package, "spectral_coefficients.csv.gz", rows => rows.Insert(1, rows[1]), rebind: true);
                break;
            case "wrong-inverse-normalization":
                EditCsv(package, "reconstruction_samples.csv.gz", rows => EditFirst(rows, row => row[2] == "C03" && row[3] == "RM1", row => row[8] = (double.Parse(row[8], System.Globalization.CultureInfo.InvariantCulture) / 16).ToString("R", System.Globalization.CultureInfo.InvariantCulture)), rebind: true);
                break;
            case "wrong-exponent-sign":
                EditCsv(package, "reconstruction_samples.csv.gz", rows =>
                {
                    Dictionary<int, string> reversed = ReadFixtureValues(package, "C03");
                    foreach (List<string> row in rows.Where(row => row[2] == "C03" && row[3] == "RM1"))
                    {
                        int index = int.Parse(row[6], System.Globalization.CultureInfo.InvariantCulture);
                        row[8] = reversed[(16 - index) % 16];
                    }
                }, rebind: true);
                break;
            case "corrupt-conjugate":
                EditCsv(package, "spectral_coefficients.csv.gz", rows => EditFirst(rows, row => row[1] == "C03" && row[3] == "1", row => row[7] = (double.Parse(row[7], System.Globalization.CultureInfo.InvariantCulture) + 1).ToString("R", System.Globalization.CultureInfo.InvariantCulture)), rebind: true);
                break;
            case "duplicate-dc":
                EditCsv(package, "spectral_coefficients.csv.gz", rows => rows.Insert(1, rows.First(row => row[1] == "C01" && row[3] == "0").ToList()), rebind: true);
                break;
            case "duplicate-even-nyquist":
                EditCsv(package, "spectral_coefficients.csv.gz", rows => rows.Insert(1, rows.First(row => row[1] == "C01" && row[3] == "8").ToList()), rebind: true);
                break;
            case "false-odd-nyquist":
                EditCsv(package, "spectral_coefficients.csv.gz", rows => EditFirst(rows, row => row[1] == "C02" && row[3] == "7", row => row[6] = "nyquist_even"), rebind: true);
                break;
            case "missing-component-group":
                EditCsv(package, "selection_components.csv.gz", rows => rows.RemoveAt(2), rebind: true);
                break;
            case "extra-component-group":
                EditCsv(package, "selection_components.csv.gz", rows => rows.Insert(2, rows[1]), rebind: true);
                break;
            case "missing-table-row":
                EditCsv(package, "metric_results.csv.gz", rows => rows.RemoveAt(0), rebind: true);
                break;
            case "extra-table-row":
                EditCsv(package, "metric_results.csv.gz", rows => rows.Insert(0, rows[0]), rebind: true);
                break;
            case "altered-metric-stale-digest":
                EditCsv(package, "metric_results.csv.gz", rows => EditFirst(rows, _ => true, row => row[6] = "99"), rebind: false);
                break;
            case "altered-metric-rebound-digest":
                EditCsv(package, "metric_results.csv.gz", rows => EditFirst(rows, _ => true, row => row[6] = "99"), rebind: true);
                break;
            case "wrong-source-blob":
                EditCsv(package, "study_configurations.csv.gz", rows => EditFirst(rows, _ => true, row => row[4] = new string('0', 40)), rebind: true);
                break;
            case "wrong-source-definition":
                EditCsv(package, "representation_samples.csv.gz", rows => EditFirst(rows, row => row[1] == "C03" && row[3] == "P" && row[4] == "0", row => row[6] = "99"), rebind: true);
                break;
            case "wrong-configuration-key":
                EditCsv(package, "study_configurations.csv.gz", rows => EditFirst(rows, _ => true, row => row[0] = "AC/G0/WRONG/CS0"), rebind: true);
                break;
            case "wrong-output-key":
                EditCsv(package, "reconstruction_samples.csv.gz", rows => EditFirst(rows, _ => true, row => row[1] = "OUT/WRONG"), rebind: true);
                break;
            case "wrong-rt4-status":
                EditCsv(package, "rt4_availability.csv.gz", rows => EditFirst(rows, _ => true, row => row[6] = "unavailable"), rebind: true);
                break;
            case "wrong-rt4-support":
                EditCsv(package, "rt4_availability.csv.gz", rows => EditFirst(rows, _ => true, row => row[5] = "SUP/WRONG"), rebind: true);
                break;
            case "altered-report-bytes":
                File.AppendAllText(report, "tampered", Encoding.UTF8);
                break;
            case "scientifically-false-report-rebound":
                string text = File.ReadAllText(report, Encoding.UTF8).Replace("No forecasting, extrapolation", "Forecasting success established, extrapolation", StringComparison.Ordinal);
                File.WriteAllText(report, text, new UTF8Encoding(false));
                byte[] reportBytes = File.ReadAllBytes(report);
                EditManifest(package, manifest =>
                {
                    manifest["report_copy"]!["raw_sha256"] = Hash(reportBytes);
                    manifest["report_copy"]!["byte_length"] = reportBytes.LongLength;
                });
                break;
            case "wrong-report-path":
                EditManifest(package, manifest => manifest["report_copy"]!["path"] = "elsewhere.md");
                break;
            case "wrong-protocol-identity":
                EditManifest(package, manifest => manifest["frozen_protocol_commit"] = new string('0', 40));
                break;
            case "unsafe-artifact-path":
                EditManifest(package, manifest => manifest["artifacts"]![0]!["path"] = "../metric_results.csv.gz");
                break;
            case "extra-unmanifested-file":
                File.WriteAllText(Path.Combine(package, "unexpected.txt"), "not permitted", Encoding.UTF8);
                break;
            case "wrong-tensorspace-revision":
                EditManifest(package, manifest => manifest["tensor_space"]!["source_commit"] = new string('0', 40));
                break;
            case "manifest-report-cycle":
                byte[] manifestBytes = File.ReadAllBytes(Path.Combine(package, "analysis_manifest.v1.json"));
                string digest = Convert.ToHexString(SHA256.HashData(manifestBytes)).ToLowerInvariant();
                EditManifest(package, manifest => manifest["report_copy"]!["raw_sha256"] = digest);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(attack), attack, "Unknown adversarial mutation.");
        }
    }

    private static Dictionary<int, string> ReadFixtureValues(string package, string fixtureId)
    {
        List<List<string>> rows = ReadCsv(package, "representation_samples.csv.gz");
        return rows.Where(row => row[1] == fixtureId && row[3] == "P")
            .ToDictionary(row => int.Parse(row[4], System.Globalization.CultureInfo.InvariantCulture), row => row[6]);
    }

    private static void EditFirst(List<List<string>> rows, Predicate<List<string>> match, Action<List<string>> edit)
    {
        List<string>? row = rows.FirstOrDefault(candidate => match(candidate));
        Assert.NotNull(row);
        edit(row!);
    }

    private static void EditCsv(string package, string fileName, Action<List<List<string>>> edit, bool rebind)
    {
        List<List<string>> rows = ReadCsv(package, fileName);
        edit(rows);
        string decoded = string.Join('\n', rows.Select(row => string.Join(',', row))) + "\n";
        byte[] decodedBytes = Encoding.UTF8.GetBytes(decoded);
        byte[] compressed = FixedGzip(decodedBytes);
        File.WriteAllBytes(Path.Combine(package, fileName), compressed);
        if (rebind)
        {
            UpdateArtifactRecord(package, fileName, compressed, decodedBytes, rows.Count - 1);
        }
    }

    private static List<List<string>> ReadCsv(string package, string fileName)
    {
        byte[] raw = File.ReadAllBytes(Path.Combine(package, fileName));
        using MemoryStream input = new(raw, writable: false);
        using GZipStream gzip = new(input, CompressionMode.Decompress);
        using MemoryStream output = new();
        gzip.CopyTo(output);
        string[] lines = Encoding.UTF8.GetString(output.ToArray()).Split('\n');
        List<List<string>> rows = lines.Take(lines.Length - 1).Select(line => line.Split(',').ToList()).ToList();
        rows.RemoveAt(0);
        return rows;
    }

    private static void UpdateArtifactRecord(string package, string fileName, byte[] raw, byte[] decoded, int rowCount)
    {
        EditManifest(package, manifest =>
        {
            JsonObject artifact = manifest["artifacts"]!.AsArray().Single(item => item!["path"]!.GetValue<string>() == fileName)!.AsObject();
            artifact["raw_sha256"] = Hash(raw);
            artifact["raw_bytes"] = raw.LongLength;
            artifact["decoded_sha256"] = Hash(decoded);
            artifact["decoded_bytes"] = decoded.LongLength;
            artifact["row_count"] = rowCount;
        });
    }

    private static void EditManifest(string package, Action<JsonObject> edit)
    {
        string path = Path.Combine(package, "analysis_manifest.v1.json");
        JsonObject manifest = JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
        edit(manifest);
        byte[] serialized = JsonSerializer.SerializeToUtf8Bytes(manifest, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllBytes(path, [.. serialized, (byte)'\n']);
    }

    private static byte[] FixedGzip(byte[] decoded)
    {
        using MemoryStream stream = new();
        stream.Write([0x1f, 0x8b, 0x08, 0x00, 0, 0, 0, 0, 0x00, 0xff]);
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

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}

public sealed class PackageFixture : IDisposable
{
    private readonly string _temporaryRoot = Path.Combine(Path.GetTempPath(), "fd5-verifier-tests-" + Guid.NewGuid().ToString("N"));

    public string RepositoryRoot { get; }
    public string PackagePath => Path.Combine(_temporaryRoot, "base-package");
    public string ReportPath => Path.Combine(_temporaryRoot, "base-report.md");
    public string AnchorPath => Path.Combine(_temporaryRoot, "review-anchor.json");
    public string AcceptanceAnchorPath => Path.Combine(_temporaryRoot, "acceptance-anchor.json");
    public string AnchorSha256 { get; private set; } = string.Empty;
    public string AcceptanceAnchorSha256 { get; } = "2e060a50b19e3fd75320d9fc32b96e8599096e291148924732a78785d997f245";

    public PackageFixture()
    {
        RepositoryRoot = FindRepositoryRoot();
        Directory.CreateDirectory(_temporaryRoot);
        CopyDirectory(Path.Combine(RepositoryRoot, "Aetherion", "research", "fd5", "results-fd5-1-r1"), PackagePath);
        File.Copy(Path.Combine(RepositoryRoot, "Aetherion", "docs", "evidence", "FD5", "FD5_1_SCIENTIFIC_REPORT_R1.md"), ReportPath);
        File.Copy(Path.Combine(RepositoryRoot, "Aetherion", "docs", "evidence", "FD5", "FD5_1_R1_REVIEW_ANCHOR.json"), AnchorPath);
        File.Copy(Path.Combine(RepositoryRoot, "Aetherion", "docs", "evidence", "FD5", "FD5_1_R1_ACCEPTANCE_ANCHOR.json"), AcceptanceAnchorPath);
        AnchorSha256 = Hash(File.ReadAllBytes(AnchorPath));
    }

    public string CopyPackage(string label)
    {
        string path = Path.Combine(_temporaryRoot, label + "-package");
        Directory.CreateDirectory(path);
        foreach (string file in Directory.GetFiles(PackagePath))
        {
            File.Copy(file, Path.Combine(path, Path.GetFileName(file)));
        }

        return path;
    }

    public string CopyReport(string label)
    {
        string path = Path.Combine(_temporaryRoot, label + "-report.md");
        File.Copy(ReportPath, path);
        return path;
    }

    public void Dispose()
    {
        if (Directory.Exists(_temporaryRoot))
        {
            Directory.Delete(_temporaryRoot, recursive: true);
        }
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Aetherion", "docs", "FD5_1_FROZEN_PROTOCOL.md")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root containing the frozen FD5.1 protocol.");
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        }
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
