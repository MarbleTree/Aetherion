using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Aetherion.FD5.Verifier;

namespace Aetherion.FD5.Tests;

public sealed class Fd5SelectionValidationTests : IClassFixture<Fd5SelectionValidationFixture>
{
    private const string ManifestSha256 = "99194323e975bcb669515bdcf985045a137f95e4f1f75549555be5e2e01881bd";
    private const string ReportSha256 = "8f7cb9b13e0ffe381f6da5413a84b9170cabde173a84c05e9e8bc23b3a87b629";
    private const string ReviewAnchorSha256 = "af408ff2f6c2625c730b5c0015dcc2d440efc96a055698225ac7c9ab86ac32d8";
    private readonly Fd5SelectionValidationFixture _fixture;

    public Fd5SelectionValidationTests(Fd5SelectionValidationFixture fixture) => _fixture = fixture;

    [Fact]
    public void AcceptsOriginalR1EvidenceAndPreservesItsPinnedIdentities()
    {
        byte[] manifest = File.ReadAllBytes(Path.Combine(_fixture.PackagePath, "analysis_manifest.v1.json"));
        byte[] report = File.ReadAllBytes(_fixture.ReportPath);
        byte[] anchor = File.ReadAllBytes(Path.Combine(_fixture.RepositoryRoot, "Aetherion", "docs", "evidence", "FD5", "FD5_2_R1_REVIEW_ANCHOR.json"));

        Assert.Equal(ManifestSha256, Hash(manifest));
        Assert.Equal(18_222, manifest.Length);
        Assert.Equal(ReportSha256, Hash(report));
        Assert.Equal(7_433, report.Length);
        Assert.Equal(ReviewAnchorSha256, Hash(anchor));
        Assert.Equal(709, anchor.Length);

        Fd5SelectionVerificationSummary result = Fd5SelectionPackageVerifier.Verify(
            _fixture.PackagePath, _fixture.ReportPath, _fixture.RepositoryRoot, Fd5VerificationMode.PackageOnly);

        Assert.Equal(ManifestSha256, result.ManifestSha256);
        Assert.Equal(11, result.ArtifactCount);
        Assert.Equal(1_445, result.NumericChecks);
        Assert.Equal("PackageOnly", result.VerificationMode);
        Assert.Null(result.ExternalAnchorSha256);
    }

    [Theory]
    [InlineData("wrong-subject-id")]
    [InlineData("wrong-subject-type")]
    [InlineData("noncanonical-order")]
    [InlineData("altered-expected-value")]
    [InlineData("altered-observed-value")]
    [InlineData("altered-absolute-error")]
    [InlineData("altered-tolerance")]
    [InlineData("wrong-unit")]
    [InlineData("null-numeric-field")]
    [InlineData("fabricated-pass")]
    [InlineData("altered-detail")]
    public void PackageOnlyRejectsReboundNumericValidationTampering(string attack)
    {
        string package = _fixture.CopyPackage(attack);
        string report = _fixture.CopyReport(attack);
        MutateAndRebindNumericValidation(package, attack);

        Assert.Throws<InvalidDataException>(() => Fd5SelectionPackageVerifier.Verify(
            package, report, _fixture.RepositoryRoot, Fd5VerificationMode.PackageOnly));
    }

    private static void MutateAndRebindNumericValidation(string package, string attack)
    {
        string artifactPath = Path.Combine(package, "numeric_validation.csv.gz");
        byte[] originalBytes = File.ReadAllBytes(artifactPath);
        byte[] decoded = Decompress(originalBytes);
        string text = new UTF8Encoding(false, true).GetString(decoded);
        List<string> lines = text.Split('\n').ToList();

        if (attack == "noncanonical-order")
        {
            (lines[1], lines[2]) = (lines[2], lines[1]);
        }
        else
        {
            int lineIndex = attack == "fabricated-pass"
                ? FindValidationLine(lines, "SELECTOR_DECISION_RECOMPUTATION")
                : FindValidationLine(lines, "CONFIGURATION_INVENTORY");
            string[] row = lines[lineIndex].Split(',');
            switch (attack)
            {
                case "wrong-subject-id":
                    row[2] = "AC/G5/UNEXPECTED/CS1-K1";
                    break;
                case "wrong-subject-type":
                    row[1] = "fixture";
                    break;
                case "altered-expected-value":
                    row[4] = "34";
                    break;
                case "altered-observed-value":
                    row[5] = "34";
                    break;
                case "altered-absolute-error":
                    row[6] = "1";
                    break;
                case "altered-tolerance":
                    row[7] = "1";
                    break;
                case "wrong-unit":
                    row[8] = "arbitrary-signal-unit";
                    break;
                case "null-numeric-field":
                    row[5] = "\\N";
                    break;
                case "fabricated-pass":
                    row[3] = "pass";
                    row[4] = "0";
                    row[5] = "0";
                    row[6] = "0";
                    break;
                case "altered-detail":
                    row[9] = "fabricated but passing";
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(attack), attack, "Unknown numeric-validation attack.");
            }

            lines[lineIndex] = string.Join(',', row);
        }

        byte[] changedDecoded = new UTF8Encoding(false, true).GetBytes(string.Join('\n', lines));
        byte[] changedCompressed = Compress(changedDecoded);
        File.WriteAllBytes(artifactPath, changedCompressed);
        RebindArtifact(package, changedCompressed, changedDecoded);
    }

    private static int FindValidationLine(IReadOnlyList<string> lines, string checkId)
    {
        for (int index = 1; index < lines.Count - 1; index++)
        {
            if (lines[index].StartsWith(checkId + ",", StringComparison.Ordinal))
            {
                return index;
            }
        }

        throw new InvalidDataException($"Numeric-validation check {checkId} is absent from the source package.");
    }

    private static void RebindArtifact(string package, byte[] raw, byte[] decoded)
    {
        string manifestPath = Path.Combine(package, "analysis_manifest.v1.json");
        JsonObject manifest = JsonNode.Parse(File.ReadAllBytes(manifestPath))!.AsObject();
        JsonObject artifact = manifest["artifacts"]!.AsArray()
            .Single(item => item!["path"]!.GetValue<string>() == "numeric_validation.csv.gz")!.AsObject();
        artifact["raw_sha256"] = Hash(raw);
        artifact["raw_bytes"] = raw.LongLength;
        artifact["decoded_sha256"] = Hash(decoded);
        artifact["decoded_bytes"] = decoded.LongLength;
        string json = manifest.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        byte[] serialized = new UTF8Encoding(false).GetBytes(json.Replace("\r\n", "\n", StringComparison.Ordinal) + "\n");
        File.WriteAllBytes(manifestPath, serialized);
    }

    private static byte[] Decompress(byte[] raw)
    {
        using MemoryStream input = new(raw, writable: false);
        using GZipStream gzip = new(input, CompressionMode.Decompress);
        using MemoryStream output = new();
        gzip.CopyTo(output);
        return output.ToArray();
    }

    private static byte[] Compress(byte[] decoded)
    {
        using MemoryStream output = new();
        using (GZipStream gzip = new(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            gzip.Write(decoded);
        }

        return output.ToArray();
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}

public sealed class Fd5SelectionValidationFixture : IDisposable
{
    private readonly string _temporaryRoot = Path.Combine(Path.GetTempPath(), "fd5-selection-validation-tests-" + Guid.NewGuid().ToString("N"));

    public string RepositoryRoot { get; }
    public string PackagePath { get; }
    public string ReportPath { get; }

    public Fd5SelectionValidationFixture()
    {
        RepositoryRoot = FindRepositoryRoot();
        PackagePath = Path.Combine(_temporaryRoot, "base-package");
        ReportPath = Path.Combine(_temporaryRoot, "base-report.md");
        CopyDirectory(Path.Combine(RepositoryRoot, "Aetherion", "research", "fd5", "results-fd5-2-r1"), PackagePath);
        File.Copy(Path.Combine(RepositoryRoot, "Aetherion", "docs", "evidence", "FD5", "FD5_2_SCIENTIFIC_REPORT_R1.md"), ReportPath);
    }

    public string CopyPackage(string label)
    {
        string path = Path.Combine(_temporaryRoot, label + "-package");
        CopyDirectory(PackagePath, path);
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
            if (File.Exists(Path.Combine(directory.FullName, "Aetherion", "research", "fd5", "results-fd5-2-r1", "analysis_manifest.v1.json")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root containing the FD5.2 R1 package.");
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        }
    }
}
