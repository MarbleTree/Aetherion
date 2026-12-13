using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Aetherion.FD5.Verifier;

namespace Aetherion.FD5.Tests;

public sealed class Fd5SelectionAnchorTests
{
    private const string FrozenProtocolCommit = "a07cbace8096add2674c94f6d7e04ecea5393a7d";
    private const string ReportPath = "Aetherion/docs/evidence/FD5/FD5_2_SCIENTIFIC_REPORT_R1.md";

    [Fact]
    public void ReboundReportAndManifestHashesDoNotMatchThePinnedAnchor()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            byte[] originalReport = Encoding.UTF8.GetBytes("# report\n");
            byte[] originalManifestBytes = Encoding.UTF8.GetBytes("original-manifest\n");
            string originalManifestDigest = Hash(originalManifestBytes);
            byte[] originalAnchor = CreateAnchor(originalManifestDigest, originalManifestBytes.Length, originalReport);
            string anchorPath = Path.Combine(directory, "anchor.json");
            File.WriteAllBytes(anchorPath, originalAnchor);
            using JsonDocument originalManifest = ParseManifest(Hash(originalReport));

            Fd5SelectionPackageVerifier.VerifyExternalAnchor(anchorPath, Hash(originalAnchor), Fd5VerificationMode.ReviewCandidate,
                originalManifest.RootElement, originalManifestDigest, originalManifestBytes.Length, originalReport);

            byte[] changedReport = Encoding.UTF8.GetBytes("# changed report claim\n");
            byte[] reboundManifestBytes = Encoding.UTF8.GetBytes("rebound-manifest\n");
            string reboundManifestDigest = Hash(reboundManifestBytes);
            using JsonDocument reboundManifest = ParseManifest(Hash(changedReport));

            Assert.Throws<InvalidDataException>(() => Fd5SelectionPackageVerifier.VerifyExternalAnchor(anchorPath,
                Hash(originalAnchor), Fd5VerificationMode.ReviewCandidate, reboundManifest.RootElement,
                reboundManifestDigest, reboundManifestBytes.Length, changedReport));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void MutatedAnchorFailsEvenWhenItsNewDigestIsSupplied()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            byte[] report = Encoding.UTF8.GetBytes("# report\n");
            byte[] manifestBytes = Encoding.UTF8.GetBytes("manifest\n");
            string manifestDigest = Hash(manifestBytes);
            byte[] mutatedAnchor = JsonSerializer.SerializeToUtf8Bytes(new
            {
                schema_id = "aetherion.a2.fd5.external-acceptance-anchor.v1",
                status = "accepted",
                package_identity = "aetherion.a2.fd5.frequency-component-selection.v1:" + manifestDigest,
                manifest_sha256 = manifestDigest,
                manifest_bytes = manifestBytes.Length,
                report_copy_path = ReportPath,
                report_sha256 = Hash(report),
                report_bytes = report.Length,
                implementation_revision = "747b3ce77d7caa9133c3998295b668842763a196",
                frozen_protocol_revision = FrozenProtocolCommit,
            });
            string anchorPath = Path.Combine(directory, "mutated-anchor.json");
            File.WriteAllBytes(anchorPath, mutatedAnchor);
            using JsonDocument manifest = ParseManifest(Hash(report));

            Assert.Throws<InvalidDataException>(() => Fd5SelectionPackageVerifier.VerifyExternalAnchor(anchorPath,
                Hash(mutatedAnchor), Fd5VerificationMode.ReviewCandidate, manifest.RootElement,
                manifestDigest, manifestBytes.Length, report));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static JsonDocument ParseManifest(string reportDigest) => JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(new
    {
        report_copy = new { raw_sha256 = reportDigest },
        implementation_commit = "747b3ce77d7caa9133c3998295b668842763a196",
    }));

    private static byte[] CreateAnchor(string manifestDigest, int manifestBytes, byte[] report)
    {
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            schema_id = "aetherion.a2.fd5.external-acceptance-anchor.v1",
            status = "review_candidate",
            package_identity = "aetherion.a2.fd5.frequency-component-selection.v1:" + manifestDigest,
            manifest_sha256 = manifestDigest,
            manifest_bytes = manifestBytes,
            report_copy_path = ReportPath,
            report_sha256 = Hash(report),
            report_bytes = report.Length,
            implementation_revision = "747b3ce77d7caa9133c3998295b668842763a196",
            frozen_protocol_revision = FrozenProtocolCommit,
        });
    }

    private static string CreateTemporaryDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), "fd5-selection-anchor-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static string Hash(byte[] value) => Convert.ToHexString(SHA256.HashData(value)).ToLowerInvariant();
}