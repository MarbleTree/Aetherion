using System.Globalization;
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
    private const string AcceptedAnchorSha256 = "d98e1da044adcd0e316d075ac6ea9d353c6182c35e1c0ac7ab4a78de1d350c33";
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

    [Fact]
    public void PortableModePreservesAcceptedIdentitiesAndReportsEveryReconciliation()
    {
        string anchor = Path.Combine(_fixture.RepositoryRoot, "Aetherion", "docs", "evidence", "FD5", "FD5_2_R1_ACCEPTANCE_ANCHOR.json");
        Fd5SelectionVerificationSummary result = Fd5SelectionPackageVerifier.Verify(
            _fixture.PackagePath, _fixture.ReportPath, _fixture.RepositoryRoot,
            Fd5VerificationMode.Portable, anchor, AcceptedAnchorSha256);

        Assert.Equal(ManifestSha256, result.ManifestSha256);
        Assert.Equal(11, result.ArtifactCount);
        Assert.Equal(1_445, result.NumericChecks);
        Assert.Equal("Portable", result.VerificationMode);
        Assert.Equal(AcceptedAnchorSha256, result.ExternalAnchorSha256);
        Assert.All(result.NonExactNumericReconciliations, reconciliation =>
        {
            Assert.Contains(reconciliation.Field, reconciliation.CheckId == "OMITTED_ENERGY_ERROR_RECONCILIATION"
                ? new[] { "expected_value", "observed_value", "absolute_error" }
                : new[] { "observed_value", "absolute_error" });
            Assert.Equal(reconciliation.CheckId == "OMITTED_ENERGY_ERROR_RECONCILIATION"
                ? "arbitrary-signal-unit^2"
                : "arbitrary-signal-unit", reconciliation.Unit);
            Assert.Equal(reconciliation.CheckId switch
            {
                "SPECTRUM_COEFFICIENT_REUSE" => "direct-dft-max-coefficient-error",
                "INDEPENDENT_INVERSE_RECONSTRUCTION" => "direct-idft-max-complex-error",
                "OMITTED_ENERGY_ERROR_RECONCILIATION" => "omitted-spectrum-time-domain-energy-reconciliation",
                _ => throw new InvalidDataException($"Unexpected portable reconciliation category {reconciliation.CheckId}."),
            }, reconciliation.NumericalOperation);
            Assert.InRange(reconciliation.AbsoluteDifference, 0, reconciliation.ComparisonBound);
        });

        if (OperatingSystem.IsLinux())
        {
            Assert.NotEmpty(result.NonExactNumericReconciliations);
        }
    }

    [Fact]
    public void PortableModeAcceptsAndReportsBoundedOmittedEnergyReconciliation()
    {
        string package = _fixture.CopyPackage("portable-bounded-omitted-energy");
        string report = _fixture.CopyReport("portable-bounded-omitted-energy");
        MutateAndRebindNumericValidation(package, "bounded-omitted-energy-observed-value");
        string anchor = Path.Combine(_fixture.RepositoryRoot, "Aetherion", "docs", "evidence", "FD5", "FD5_2_R1_ACCEPTANCE_ANCHOR.json");

        Fd5SelectionVerificationSummary result = Fd5SelectionPackageVerifier.Verify(
            package, report, _fixture.RepositoryRoot, Fd5VerificationMode.Portable, anchor, AcceptedAnchorSha256);

        Fd5SelectionNumericReconciliation reconciliation = Assert.Single(result.NonExactNumericReconciliations,
            item => item.CheckId == "OMITTED_ENERGY_ERROR_RECONCILIATION" && item.Field == "observed_value");
        Assert.Equal("arbitrary-signal-unit^2", reconciliation.Unit);
        Assert.Equal("omitted-spectrum-time-domain-energy-reconciliation", reconciliation.NumericalOperation);
        Assert.InRange(reconciliation.AbsoluteDifference, 0, reconciliation.ComparisonBound);
    }

    [Fact]
    public void PortableModeRequiresTheIndependentlyPinnedAcceptedAnchor()
    {
        Assert.Throws<InvalidDataException>(() => Fd5SelectionPackageVerifier.Verify(
            _fixture.PackagePath, _fixture.ReportPath, _fixture.RepositoryRoot,
            Fd5VerificationMode.Portable));

        string anchor = Path.Combine(_fixture.RepositoryRoot, "Aetherion", "docs", "evidence", "FD5", "FD5_2_R1_ACCEPTANCE_ANCHOR.json");
        Assert.Throws<InvalidDataException>(() => Fd5SelectionPackageVerifier.Verify(
            _fixture.PackagePath, _fixture.ReportPath, _fixture.RepositoryRoot,
            Fd5VerificationMode.Portable, anchor, new string('0', 64)));
    }

    [Fact]
    public void PortableModeRejectsCorruptedArtifactBytes()
    {
        string package = _fixture.CopyPackage("portable-corrupt-artifact");
        string artifact = Path.Combine(package, "study_configurations.csv.gz");
        byte[] bytes = File.ReadAllBytes(artifact);
        bytes[0] ^= 0x01;
        File.WriteAllBytes(artifact, bytes);
        string anchor = Path.Combine(_fixture.RepositoryRoot, "Aetherion", "docs", "evidence", "FD5", "FD5_2_R1_ACCEPTANCE_ANCHOR.json");

        Assert.Throws<InvalidDataException>(() => Fd5SelectionPackageVerifier.Verify(
            package, _fixture.ReportPath, _fixture.RepositoryRoot,
            Fd5VerificationMode.Portable, anchor, AcceptedAnchorSha256));
    }

    [Fact]
    public void PortableReconciliationBoundIsOperationSpecificAndInclusive()
    {
        double bound = Fd5SelectionPackageVerifier.GetPortableReconciliationBound("SPECTRUM_COEFFICIENT_REUSE", 16, 1);
        double inverseBound = Fd5SelectionPackageVerifier.GetPortableReconciliationBound("INDEPENDENT_INVERSE_RECONSTRUCTION", 16, 1);
        double energyBound = Fd5SelectionPackageVerifier.GetPortableReconciliationBound("OMITTED_ENERGY_ERROR_RECONCILIATION", 16, 1);

        Assert.True(bound > 0);
        Assert.True(inverseBound > bound);
        Assert.True(energyBound > 0);
        Assert.True(Fd5SelectionPackageVerifier.IsWithinPortableReconciliationBound(bound, bound));
        Assert.False(Fd5SelectionPackageVerifier.IsWithinPortableReconciliationBound(Math.BitIncrement(bound), bound));
        Assert.True(Fd5SelectionPackageVerifier.IsWithinPortableReconciliationBound(energyBound, energyBound));
        Assert.False(Fd5SelectionPackageVerifier.IsWithinPortableReconciliationBound(Math.BitIncrement(energyBound), energyBound));
        Assert.False(Fd5SelectionPackageVerifier.IsWithinPortableReconciliationBound(double.NaN, bound));
        Assert.Throws<InvalidDataException>(() => Fd5SelectionPackageVerifier.GetPortableReconciliationBound("PARSEVAL_SOURCE_ENERGY", 16, 1));
        Assert.Throws<InvalidDataException>(() => Fd5SelectionPackageVerifier.GetPortableReconciliationBound("SPECTRUM_COEFFICIENT_REUSE", 0, 1));
        Assert.Throws<InvalidDataException>(() => Fd5SelectionPackageVerifier.GetPortableReconciliationBound("SPECTRUM_COEFFICIENT_REUSE", 129, 1));
        Assert.Throws<InvalidDataException>(() => Fd5SelectionPackageVerifier.GetPortableReconciliationBound("SPECTRUM_COEFFICIENT_REUSE", 16, double.NaN));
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
    [InlineData("altered-spectrum-observed-value")]
    [InlineData("altered-spectrum-absolute-error-small")]
    [InlineData("altered-spectrum-tolerance")]
    [InlineData("wrong-spectrum-unit")]
    [InlineData("null-spectrum-value")]
    [InlineData("altered-inverse-observed-value")]
    [InlineData("altered-inverse-absolute-error-small")]
    [InlineData("altered-omitted-energy-observed-value-large")]
    public void PortableModeRejectsReboundNumericTampering(string attack)
    {
        string package = _fixture.CopyPackage("portable-" + attack);
        string report = _fixture.CopyReport("portable-" + attack);
        MutateAndRebindNumericValidation(package, attack);
        string anchor = Path.Combine(_fixture.RepositoryRoot, "Aetherion", "docs", "evidence", "FD5", "FD5_2_R1_ACCEPTANCE_ANCHOR.json");

        Assert.Throws<InvalidDataException>(() => Fd5SelectionPackageVerifier.Verify(
            package, report, _fixture.RepositoryRoot, Fd5VerificationMode.Portable, anchor, AcceptedAnchorSha256));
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
            bool portableOperationAttack = attack.StartsWith("altered-spectrum-", StringComparison.Ordinal)
                || attack.StartsWith("wrong-spectrum-", StringComparison.Ordinal)
                || attack == "null-spectrum-value"
                || attack.StartsWith("altered-inverse-", StringComparison.Ordinal)
                || attack.StartsWith("altered-omitted-energy-", StringComparison.Ordinal)
                || attack.StartsWith("bounded-omitted-energy-", StringComparison.Ordinal);
            int lineIndex = attack == "fabricated-pass"
                ? FindValidationLine(lines, "SELECTOR_DECISION_RECOMPUTATION")
                : FindValidationLine(lines, portableOperationAttack
                    ? attack.StartsWith("altered-inverse-", StringComparison.Ordinal)
                        ? "INDEPENDENT_INVERSE_RECONSTRUCTION"
                        : attack.StartsWith("altered-omitted-energy-", StringComparison.Ordinal)
                            ? "OMITTED_ENERGY_ERROR_RECONCILIATION"
                            : "SPECTRUM_COEFFICIENT_REUSE"
                    : "CONFIGURATION_INVENTORY");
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
                case "altered-spectrum-observed-value":
                    row[5] = "1";
                    break;
                case "altered-spectrum-absolute-error-small":
                    row[6] = Math.BitIncrement(double.Parse(row[6], NumberStyles.Float, CultureInfo.InvariantCulture))
                        .ToString("R", CultureInfo.InvariantCulture);
                    break;
                case "altered-spectrum-tolerance":
                    row[7] = "1";
                    break;
                case "wrong-spectrum-unit":
                    row[8] = "wrong-unit";
                    break;
                case "null-spectrum-value":
                    row[5] = "\\N";
                    break;
                case "altered-inverse-observed-value":
                    row[5] = "1";
                    break;
                case "altered-inverse-absolute-error-small":
                    row[6] = Math.BitIncrement(double.Parse(row[6], NumberStyles.Float, CultureInfo.InvariantCulture))
                        .ToString("R", CultureInfo.InvariantCulture);
                    break;
                case "bounded-omitted-energy-observed-value":
                    row[5] = Math.BitIncrement(double.Parse(row[5], NumberStyles.Float, CultureInfo.InvariantCulture))
                        .ToString("R", CultureInfo.InvariantCulture);
                    row[6] = Math.Abs(double.Parse(row[4], NumberStyles.Float, CultureInfo.InvariantCulture)
                        - double.Parse(row[5], NumberStyles.Float, CultureInfo.InvariantCulture)).ToString("R", CultureInfo.InvariantCulture);
                    break;
                case "altered-omitted-energy-observed-value-large":
                    row[5] = "1000";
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
