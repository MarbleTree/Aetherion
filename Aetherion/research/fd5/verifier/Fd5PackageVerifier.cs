using System.Diagnostics;
using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Aetherion.FD5.Tests")]

namespace Aetherion.FD5.Verifier;

public enum Fd5VerificationMode
{
    PackageOnly,
    ReviewCandidate,
    AcceptedComplete,
    Portable,
}

public sealed record Fd5VerificationSummary(string ManifestSha256, long ManifestBytes, int ArtifactCount, int NumericChecks, string VerificationMode, string? ExternalAnchorSha256);
public sealed record Fd5ExternalAcceptanceAnchor(
    string SchemaId,
    string Status,
    string PackageIdentity,
    string ManifestSha256,
    long ManifestBytes,
    string ReportCopyPath,
    string ReportSha256,
    long ReportBytes,
    string ImplementationRevision,
    string FrozenProtocolRevision);

public static class Fd5PackageVerifier
{
    private const double Epsilon = 2.2204460492503130808472633361816e-16;
    private const string AcceptedFd50Commit = "952d8074fb242c69c5c96a13695f1846685045a9";
    private const string FrozenProtocolCommit = "6021981cbab689db1a6b882eaa7ed72067470e78";
    private const string FrozenProtocolBlob = "15ad66e31b67d9a09984ffa23f803c6e00ffe94d";
    private const string HistoricalImplementationCommit = "ef6de39e8b6c2e72439af257f5f066734ac2f307";
    private const string HistoricalImplementationSourceSha256 = "f0f11fec48406fa05d94efff1fd99b728449ddd6f7ba061af0f9a59aab34062d";
    private const string AcceptedDefinitionCommit = "3a4e119da391440dcbf873a6fda86f64d5e168c6";
    private const string Fd1Path = "Aetherion/docs/evidence/FD1/EXPECTATIONS_V1.md";
    private const string Fd4Path = "Aetherion/docs/evidence/FD4/EXPECTATIONS_V1.md";
    private const string Fd1Blob = "9a7f5df915f5ffd413d4fe1b6d23915f527a41a6";
    private const string Fd4Blob = "eda30b1b5a426d77a849ddeb3d1eeef07892eb09";
    private const string EstimatorPath = "TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectralEstimator.cs";
    private const string SpectrumResultPath = "TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumResult.cs";
    private const string TensorProjectPath = "TensorSpace/src/TensorSpace.SignalProcessing/TensorSpace.SignalProcessing.csproj";
    private const string EstimatorBlob = "79411366299f8e32e577eeffe59a2b3f2ccb6aab";
    private const string SpectrumResultBlob = "2c6bb591895a5039d3011e0b7b337a74ef0b77a1";
    private const string TensorProjectBlob = "f14e44071676a2ff1216ed18ae68a37b41597cb4";
    private const string ReportRelativePath = "Aetherion/docs/evidence/FD5/FD5_1_SCIENTIFIC_REPORT_R1.md";
    private const string SignalUnit = "arbitrary-signal-unit";
    private static readonly string[] HistoricalImplementationPaths =
    [
        "Aetherion/research/fd5/runner/Aetherion.FD5.Runner.csproj",
        "Aetherion/research/fd5/runner/Fd5Study.cs",
        "Aetherion/research/fd5/runner/Program.cs",
        "Aetherion/research/fd5/tests/Aetherion.FD5.Tests.csproj",
        "Aetherion/research/fd5/tests/Fd5PackageVerifierTests.cs",
        "Aetherion/research/fd5/verifier/Aetherion.FD5.Verifier.csproj",
        "Aetherion/research/fd5/verifier/Fd5PackageVerifier.cs",
        "Aetherion/research/fd5/verifier/Program.cs",
    ];

    private static readonly FixtureSpec[] Fixtures =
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

    private static readonly string[] ArtifactNames =
    [
        "study_configurations.csv.gz", "representation_samples.csv.gz", "spectral_coefficients.csv.gz",
        "selection_components.csv.gz", "reconstruction_samples.csv.gz", "metric_results.csv.gz",
        "fixture_provenance.csv.gz", "rt4_availability.csv.gz", "numeric_validation.csv.gz",
    ];

    private static readonly Dictionary<string, int> CheckCounts = new(StringComparer.Ordinal)
    {
        ["FIXTURE_SOURCE_MATCH"] = 18,
        ["CONFIGURATION_KEY"] = 18,
        ["OUTPUT_KEY"] = 36,
        ["SUPPORT_COORDINATES"] = 18,
        ["IDENTITY_TRANSFORM"] = 18,
        ["ZERO_REMOVAL"] = 18,
        ["REPRESENTATION_IDENTITIES"] = 18,
        ["RECTANGULAR_WEIGHTS"] = 18,
        ["TAPERED_RESIDUALS"] = 18,
        ["DIRECT_DFT_RECONCILIATION"] = 18,
        ["CONJUGATE_SYMMETRY"] = 18,
        ["DC_NYQUIST_RULES"] = 18,
        ["CS0_COMPONENT_COVERAGE"] = 18,
        ["INVERSE_NORMALIZATION_AND_SIGN"] = 36,
        ["PARSEVAL_ENERGY"] = 18,
        ["IMAGINARY_RESIDUAL"] = 36,
        ["RT1_SAMPLE_RECONSTRUCTION"] = 18,
        ["RT2_SAMPLE_RECONSTRUCTION"] = 18,
        ["RM1_RM2_RECTANGULAR_EQUIVALENCE"] = 18,
        ["METRIC_RECOMPUTATION"] = 36,
        ["RT4_AVAILABILITY_SUPPORT"] = 36,
        ["DETERMINISTIC_REPRODUCTION"] = 1,
    };

    private static readonly Dictionary<string, (int Length, string Sha256)> AcceptedReports = new(StringComparer.Ordinal)
    {
        ["Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_4/A2_1_2_2A_3_3_CP2_4_CROSS_FAMILY_SYNTHESIS_R1.md"] = (10003, "9623008885e40ad659e977ced5e9bd8dd30a82c1a7b66451c88b297769dcaa3b"),
        ["Aetherion/docs/evidence/FD1/FD1_SCIENTIFIC_REPORT_R1.md"] = (8172, "3c79e123229518fe864d83dfc7db3f4bf330cfbb59e1596cdef3fc13a3644aca"),
        ["Aetherion/docs/evidence/FD2/FD2_SCIENTIFIC_REPORT_R1_CORRECTED.md"] = (13065, "8663f1417f75b7cf8f584eb6c9ac78b32e15ed42f22f5d5aa000a1aa185eb7a4"),
        ["Aetherion/docs/evidence/FD3/FD3_SCIENTIFIC_REPORT_R2.md"] = (9900, "f8c20ed20728865543525020d439a3c7a2c78a18660bad0ec1b4ceb8ca61d512"),
        ["Aetherion/docs/evidence/FD3/SUPPLEMENTAL_FIXED_FREQUENCY_RESOLUTION_R1.md"] = (1062, "03ac66f3b91ac06e51bff1128a5e023870f51f17cb63f8a18dc2858286cebfa3"),
        ["Aetherion/docs/evidence/FD4/FD4_SCIENTIFIC_REPORT_R2_CORRECTED.md"] = (4194, "28a8c2bede4f0e8d4b476883ade0d7816fe87f271a2acf81f8681114fa5a866f"),
        ["Aetherion/docs/evidence/FD4/FD4_LONG_PERIOD_SUPPLEMENT_R1.md"] = (3631, "de2c1de70d3a64ee3e1ca00502ad891297a7cd2ab39e765137219501d145c836"),
        ["Aetherion/docs/evidence/FD4/FD4_LONG_PERIOD_SUPPLEMENT_R2_CORRECTED.md"] = (5212, "07c0f4e17ac83433baf6e4bdba02e05eb083071a562b9a1bff970f5c8c82fad9"),
    };

    public static Fd5VerificationSummary Verify(
        string packageDirectory,
        string reportPath,
        string repositoryRoot,
        Fd5VerificationMode mode,
        string? acceptanceAnchorPath = null,
        string? expectedAcceptanceAnchorSha256 = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(reportPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);
        if (mode is not (Fd5VerificationMode.PackageOnly or Fd5VerificationMode.ReviewCandidate or Fd5VerificationMode.AcceptedComplete))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "FD5.1 does not support this verification mode.");
        }

        string package = Path.GetFullPath(packageDirectory);
        string report = Path.GetFullPath(reportPath);
        string root = Path.GetFullPath(repositoryRoot);
        if (!Directory.Exists(package))
        {
            throw new DirectoryNotFoundException($"FD5.1 package directory does not exist: {package}");
        }

        string manifestPath = Path.Combine(package, "analysis_manifest.v1.json");
        byte[] manifestBytes = File.ReadAllBytes(manifestPath);
        string manifestDigest = Hash(manifestBytes);
        Fd5ExternalAcceptanceAnchor? anchor = null;
        string? anchorDigest = null;
        string manifestText;
        try
        {
            manifestText = new UTF8Encoding(false, true).GetString(manifestBytes);
        }
        catch (DecoderFallbackException exception)
        {
            throw new InvalidDataException("Manifest is not valid UTF-8.", exception);
        }

        if (manifestBytes.AsSpan().StartsWith(new byte[] { 0xef, 0xbb, 0xbf }) || manifestText.Contains('\r') || !manifestText.EndsWith('\n'))
        {
            throw new InvalidDataException("Manifest must be UTF-8 without BOM, use LF line endings, and end with LF.");
        }

        if (mode is Fd5VerificationMode.ReviewCandidate or Fd5VerificationMode.AcceptedComplete)
        {
            anchor = ReadAcceptanceAnchor(acceptanceAnchorPath, expectedAcceptanceAnchorSha256, out anchorDigest);
        }

        VerifyPackageFileInventory(package);
        JsonDocument manifestDocument = JsonDocument.Parse(manifestBytes);
        JsonElement manifest = manifestDocument.RootElement;
        if (anchor is not null)
        {
            VerifyExternalAnchor(anchor, manifest, manifestDigest, manifestBytes.LongLength, report,
                mode == Fd5VerificationMode.ReviewCandidate ? "review_candidate" : "accepted");
        }

        ValidateManifestShape(manifest);
        VerifyManifestHeader(manifest);
        VerifyArtifactHashesAndSchemas(package, manifest);
        Dictionary<string, Table> tables = ReadTables(package);
        VerifyConfigurations(tables["study_configurations.csv.gz"]);
        VerifyProvenance(tables["fixture_provenance.csv.gz"]);
        Dictionary<string, double[]> originals = VerifyRepresentations(tables["representation_samples.csv.gz"]);
        Dictionary<string, Coefficient[]> coefficients = VerifyCoefficients(tables["spectral_coefficients.csv.gz"], originals);
        VerifySelections(tables["selection_components.csv.gz"]);
        Dictionary<string, OutputSamples> reconstructions = VerifyReconstructions(tables["reconstruction_samples.csv.gz"], originals, coefficients);
        VerifyMetrics(tables["metric_results.csv.gz"], reconstructions, originals);
        VerifyRt4(tables["rt4_availability.csv.gz"], reconstructions);
        VerifyValidationInventory(tables["numeric_validation.csv.gz"], originals, coefficients, reconstructions);
        VerifyReport(report, manifest.GetProperty("report_copy"));
        VerifyScientificReport(report, manifest.GetProperty("report_copy"), originals, coefficients, reconstructions);

        if (mode == Fd5VerificationMode.AcceptedComplete)
        {
            VerifyAcceptedComplete(root, package, report, manifest, manifestDigest, anchor!);
        }
        else if (mode == Fd5VerificationMode.ReviewCandidate)
        {
            VerifyReviewCandidate(root, anchor!);
        }

        return new Fd5VerificationSummary(manifestDigest, manifestBytes.LongLength, ArtifactNames.Length, 469, mode.ToString(), anchorDigest);
    }

    private static void VerifyPackageFileInventory(string package)
    {
        string[] expected = ArtifactNames.Append("analysis_manifest.v1.json").OrderBy(name => name, StringComparer.Ordinal).ToArray();
        string[] actual = Directory.GetFileSystemEntries(package).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal).ToArray()!;
        if (!actual.SequenceEqual(expected, StringComparer.Ordinal))
        {
            throw new InvalidDataException("FD5.1 package contains missing, extra, or nested files.");
        }
    }

    private static void ValidateManifestShape(JsonElement manifest)
    {
        RequireObjectProperties(manifest,
        [
            "schema_id", "schema_version", "study_id", "frozen_protocol_commit", "frozen_protocol_blob_oid",
            "accepted_fd5_0_commit", "implementation_commit", "implementation_source_sha256", "tensor_space", "runtime",
            "fixture_inventory", "counts", "artifacts", "report_copy", "verification_policy",
        ]);
        RequireObjectProperties(manifest.GetProperty("tensor_space"),
        ["project_id", "package_version", "source_commit", "estimator_blob_oid", "spectrum_result_blob_oid", "project_blob_oid", "mathnet_version", "forward_convention", "fresh_call_count", "public_api_modified"]);
        RequireObjectProperties(manifest.GetProperty("runtime"),
        ["dotnet_sdk", "dotnet_runtime", "operating_system", "process_architecture", "compression", "compression_level"]);
        RequireObjectProperties(manifest.GetProperty("counts"),
        ["configurations", "forward_spectrum_evaluations", "selector_results", "reconstruction_outputs", "RT1", "RT2", "RT3", "RT4_available", "RT4_unavailable", "RT4_not_applicable", "representation_rows", "spectral_rows", "selection_rows", "reconstruction_rows", "metric_rows", "fixture_provenance_rows", "numeric_validation_rows"]);
        RequireObjectProperties(manifest.GetProperty("report_copy"), ["path", "raw_sha256", "byte_length", "encoding", "manifest_digest_embedded"]);
        RequireObjectProperties(manifest.GetProperty("verification_policy"), ["modes", "historical_prerequisites_rerun", "prerequisite_claim"]);
        foreach (JsonElement fixture in manifest.GetProperty("fixture_inventory").EnumerateArray())
        {
            RequireObjectProperties(fixture, ["fixture_id", "source_protocol_path", "source_commit", "source_protocol_git_blob", "observation_count", "support_id"]);
        }

        foreach (JsonElement artifact in manifest.GetProperty("artifacts").EnumerateArray())
        {
            RequireObjectProperties(artifact, ["path", "media_type", "compression", "row_count", "raw_sha256", "raw_bytes", "decoded_sha256", "decoded_bytes"]);
        }
    }

    private static void RequireObjectProperties(JsonElement value, string[] expected)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("Manifest object has the wrong JSON kind.");
        }

        string[] actual = value.EnumerateObject().Select(property => property.Name).ToArray();
        if (!actual.SequenceEqual(expected, StringComparer.Ordinal) || actual.Distinct(StringComparer.Ordinal).Count() != actual.Length)
        {
            throw new InvalidDataException("Manifest properties are missing, extra, duplicated, or out of frozen order.");
        }
    }

    private static void VerifyManifestHeader(JsonElement manifest)
    {
        if (manifest.GetProperty("schema_id").GetString() != "aetherion.a2.fd5.reconstruction-study.v1"
            || manifest.GetProperty("schema_version").GetInt32() != 1
            || manifest.GetProperty("study_id").GetString() != "aetherion.a2.fd5.1.mathematical-reconstruction-controls.v1"
            || manifest.GetProperty("frozen_protocol_commit").GetString() != FrozenProtocolCommit
            || manifest.GetProperty("frozen_protocol_blob_oid").GetString() != FrozenProtocolBlob
            || manifest.GetProperty("accepted_fd5_0_commit").GetString() != AcceptedFd50Commit
            || !IsSha1(manifest.GetProperty("implementation_commit").GetString())
            || !IsSha256(manifest.GetProperty("implementation_source_sha256").GetString()))
        {
            throw new InvalidDataException("Manifest identity or frozen protocol binding is invalid.");
        }

        JsonElement tensor = manifest.GetProperty("tensor_space");
        if (tensor.GetProperty("project_id").GetString() != "TensorSpace.SignalProcessing"
            || tensor.GetProperty("package_version").GetString() != "1.0.0"
            || tensor.GetProperty("source_commit").GetString() != AcceptedFd50Commit
            || tensor.GetProperty("estimator_blob_oid").GetString() != EstimatorBlob
            || tensor.GetProperty("spectrum_result_blob_oid").GetString() != SpectrumResultBlob
            || tensor.GetProperty("project_blob_oid").GetString() != TensorProjectBlob
            || tensor.GetProperty("mathnet_version").GetString() != "5.0.0"
            || tensor.GetProperty("forward_convention").GetString() != "UnnormalizedForward"
            || tensor.GetProperty("fresh_call_count").GetInt32() != 18
            || tensor.GetProperty("public_api_modified").GetBoolean())
        {
            throw new InvalidDataException("TensorSpace provenance does not match the frozen source contract.");
        }

        JsonElement counts = manifest.GetProperty("counts");
        int[] expectedCounts = [18, 18, 18, 36, 18, 18, 0, 36, 0, 0, 6138, 1023, 529, 2046, 108, 18, 469];
        string[] countNames = ["configurations", "forward_spectrum_evaluations", "selector_results", "reconstruction_outputs", "RT1", "RT2", "RT3", "RT4_available", "RT4_unavailable", "RT4_not_applicable", "representation_rows", "spectral_rows", "selection_rows", "reconstruction_rows", "metric_rows", "fixture_provenance_rows", "numeric_validation_rows"];
        for (int index = 0; index < countNames.Length; index++)
        {
            if (counts.GetProperty(countNames[index]).GetInt32() != expectedCounts[index])
            {
                throw new InvalidDataException($"Manifest count {countNames[index]} differs from the frozen expectation.");
            }
        }

        JsonElement policy = manifest.GetProperty("verification_policy");
        string[] modes = policy.GetProperty("modes").EnumerateArray().Select(value => value.GetString() ?? string.Empty).ToArray();
        if (!modes.SequenceEqual(["package_only", "accepted_complete"], StringComparer.Ordinal)
            || policy.GetProperty("historical_prerequisites_rerun").GetBoolean()
            || policy.GetProperty("prerequisite_claim").GetString() != "accepted pins and report copies checked; historical numerical campaigns not rerun")
        {
            throw new InvalidDataException("Manifest verification-mode or historical-prerequisite claim is invalid.");
        }

        JsonElement runtime = manifest.GetProperty("runtime");
        foreach (string field in new[] { "dotnet_sdk", "dotnet_runtime", "operating_system", "process_architecture", "compression", "compression_level" })
        {
            if (string.IsNullOrWhiteSpace(runtime.GetProperty(field).GetString()))
            {
                throw new InvalidDataException($"Runtime provenance field {field} is empty.");
            }
        }

        if (runtime.GetProperty("compression").GetString() != "Aetherion fixed-header gzip; System.IO.Compression.DeflateStream"
            || runtime.GetProperty("compression_level").GetString() != "Optimal")
        {
            throw new InvalidDataException("Compression provenance differs from the frozen implementation.");
        }
    }

    private static void VerifyArtifactHashesAndSchemas(string package, JsonElement manifest)
    {
        JsonElement[] records = manifest.GetProperty("artifacts").EnumerateArray().ToArray();
        if (records.Length != ArtifactNames.Length)
        {
            throw new InvalidDataException("Manifest artifact inventory count is not nine.");
        }

        for (int index = 0; index < ArtifactNames.Length; index++)
        {
            JsonElement record = records[index];
            string expectedName = ArtifactNames[index];
            string path = record.GetProperty("path").GetString() ?? string.Empty;
            if (path != expectedName || Path.IsPathRooted(path) || path.Contains("..", StringComparison.Ordinal)
                || record.GetProperty("media_type").GetString() != "text/csv; charset=utf-8"
                || record.GetProperty("compression").GetString() != "gzip")
            {
                throw new InvalidDataException($"Manifest contains an unsafe or unexpected artifact path: {path}.");
            }

            byte[] raw = File.ReadAllBytes(Path.Combine(package, path));
            byte[] decoded = DecodeGzip(raw);
            string rawHash = Hash(raw);
            string decodedHash = Hash(decoded);
            if (record.GetProperty("raw_sha256").GetString() != rawHash
                || record.GetProperty("raw_bytes").GetInt64() != raw.LongLength
                || record.GetProperty("decoded_sha256").GetString() != decodedHash
                || record.GetProperty("decoded_bytes").GetInt64() != decoded.LongLength)
            {
                throw new InvalidDataException($"Raw/decoded integrity mismatch for {path}.");
            }

            CsvSchema schema = Schemas[index];
            Table table = ParseTable(path, decoded, schema.Header);
            if (record.GetProperty("row_count").GetInt32() != table.Rows.Count || table.Rows.Count != schema.Rows)
            {
                throw new InvalidDataException($"Frozen row count mismatch for {path}.");
            }
        }

        JsonElement fixtures = manifest.GetProperty("fixture_inventory");
        JsonElement[] fixtureRows = fixtures.EnumerateArray().ToArray();
        if (fixtureRows.Length != Fixtures.Length)
        {
            throw new InvalidDataException("Manifest fixture inventory has an unexpected length.");
        }

        for (int index = 0; index < Fixtures.Length; index++)
        {
            FixtureSpec fixture = Fixtures[index];
            JsonElement row = fixtureRows[index];
            if (row.GetProperty("fixture_id").GetString() != fixture.Id
                || row.GetProperty("source_protocol_path").GetString() != fixture.SourcePath
                || row.GetProperty("source_commit").GetString() != AcceptedDefinitionCommit
                || row.GetProperty("source_protocol_git_blob").GetString() != fixture.SourceBlob
                || row.GetProperty("observation_count").GetInt32() != fixture.N
                || row.GetProperty("support_id").GetString() != SupportId(fixture))
            {
                throw new InvalidDataException($"Manifest fixture provenance differs for {fixture.Id}.");
            }
        }
    }

    private static readonly CsvSchema[] Schemas =
    [
        new("study_configurations.csv.gz", 18, "configuration_id,fixture_id,fixture_type,source_protocol_path,source_protocol_git_blob,source_commit,observation_count,support_id,coordinate_origin,coordinate_unit,signal_unit,transform_id,removed_component_id,window_id,selector_id,forward_spectrum_id,selection_id"),
        new("representation_samples.csv.gz", 6138, "configuration_id,fixture_id,support_id,representation_id,sample_index,coordinate,value,value_unit,availability_status"),
        new("spectral_coefficients.csv.gz", 1023, "configuration_id,fixture_id,sample_count,bin_index,signed_frequency_cycles_per_observation,conjugate_partner_bin_index,bin_kind,tensorspace_dft_real,tensorspace_dft_imaginary,direct_dft_real,direct_dft_imaginary"),
        new("selection_components.csv.gz", 529, "configuration_id,fixture_id,selection_id,component_group_id,positive_bin_index,conjugate_bin_index,component_kind,is_selected,selection_status"),
        new("reconstruction_samples.csv.gz", 2046, "configuration_id,output_id,fixture_id,method_id,target_id,support_id,sample_index,coordinate,value_real,imaginary_residual,value_unit,availability_status"),
        new("metric_results.csv.gz", 108, "configuration_id,output_id,fixture_id,method_id,target_id,metric_id,value,value_unit,denominator_count,support_id,availability_status"),
        new("fixture_provenance.csv.gz", 18, "fixture_id,fixture_type,source_protocol_path,source_protocol_git_blob,source_commit,definition_version,observation_count,support_id,coordinate_origin,coordinate_unit,signal_unit,formula_reference"),
        new("rt4_availability.csv.gz", 36, "configuration_id,output_id,fixture_id,comparison_target_id,source_representation_id,support_id,record_status,availability_reason,compared_sample_count,unit"),
        new("numeric_validation.csv.gz", 469, "check_id,subject_type,subject_id,status,expected_value,observed_value,absolute_error,tolerance,unit,detail"),
    ];

    private static Dictionary<string, Table> ReadTables(string package)
    {
        Dictionary<string, Table> result = new(StringComparer.Ordinal);
        for (int index = 0; index < ArtifactNames.Length; index++)
        {
            string name = ArtifactNames[index];
            byte[] decoded = DecodeGzip(File.ReadAllBytes(Path.Combine(package, name)));
            result.Add(name, ParseTable(name, decoded, Schemas[index].Header));
        }

        return result;
    }

    private static Table ParseTable(string name, byte[] decoded, string expectedHeader)
    {
        if (decoded.Length == 0 || decoded[0] == 0xef && decoded.Length >= 3 && decoded[1] == 0xbb && decoded[2] == 0xbf)
        {
            throw new InvalidDataException($"CSV {name} is empty or has a UTF-8 BOM.");
        }

        string text;
        try
        {
            text = new UTF8Encoding(false, true).GetString(decoded);
        }
        catch (DecoderFallbackException exception)
        {
            throw new InvalidDataException($"CSV {name} is not valid UTF-8.", exception);
        }

        if (text.Contains('\r') || !text.EndsWith('\n') || text.Contains("NaN", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Infinity", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"CSV {name} has noncanonical line endings, no final LF, or non-finite text.");
        }

        List<string[]> records = ParseCsvRecords(text);
        string[] header = expectedHeader.Split(',');
        if (records.Count == 0 || !records[0].SequenceEqual(header, StringComparer.Ordinal))
        {
            throw new InvalidDataException($"CSV header differs from the frozen schema for {name}.");
        }

        List<string[]> rows = records.Skip(1).ToList();
        if (rows.Any(row => row.Length != header.Length))
        {
            throw new InvalidDataException($"CSV {name} has a row with an unexpected field count.");
        }

        return new Table(name, header, rows);
    }

    private static List<string[]> ParseCsvRecords(string text)
    {
        List<string[]> records = [];
        List<string> fields = [];
        StringBuilder field = new();
        bool quoted = false;
        bool quoteClosed = false;
        for (int index = 0; index < text.Length; index++)
        {
            char current = text[index];
            if (quoted)
            {
                if (current == '"')
                {
                    if (index + 1 < text.Length && text[index + 1] == '"')
                    {
                        field.Append('"');
                        index++;
                    }
                    else
                    {
                        quoted = false;
                        quoteClosed = true;
                    }
                }
                else
                {
                    field.Append(current);
                }

                continue;
            }

            if (quoteClosed && current is not ',' and not '\n')
            {
                throw new InvalidDataException("CSV has characters after a closing quote.");
            }

            if (current == '"')
            {
                if (field.Length != 0 || quoteClosed)
                {
                    throw new InvalidDataException("CSV quote appears in an invalid position.");
                }

                quoted = true;
            }
            else if (current == ',')
            {
                fields.Add(field.ToString());
                field.Clear();
                quoteClosed = false;
            }
            else if (current == '\n')
            {
                fields.Add(field.ToString());
                field.Clear();
                records.Add(fields.ToArray());
                fields.Clear();
                quoteClosed = false;
            }
            else
            {
                field.Append(current);
            }
        }

        if (quoted || field.Length != 0 || fields.Count != 0)
        {
            throw new InvalidDataException("CSV is not terminated by a final LF or has an unclosed quote.");
        }

        return records;
    }

    private static Dictionary<string, double[]> VerifyRepresentations(Table table)
    {
        Dictionary<string, Dictionary<string, double[]>> perFixture = Fixtures.ToDictionary(
            fixture => fixture.Id,
            fixture => new Dictionary<string, double[]>(StringComparer.Ordinal),
            StringComparer.Ordinal);
        string[] representationOrder = ["P", "S", "D", "R", "w", "W"];
        int expectedRowIndex = 0;
        foreach (FixtureSpec fixture in Fixtures)
        {
            foreach (string representation in representationOrder)
            {
                perFixture[fixture.Id].Add(representation, new double[fixture.N]);
            }

            for (int sample = 0; sample < fixture.N; sample++)
            {
                foreach (string representation in representationOrder)
                {
                    string[] row = table.Rows[expectedRowIndex++];
                    Check(row[0] == ConfigId(fixture) && row[1] == fixture.Id && row[2] == SupportId(fixture)
                        && row[3] == representation && ParseInt(row[4]) == sample && ParseInt(row[5]) == sample,
                        $"Representation key/order mismatch for {fixture.Id}/{representation}/{sample}.");
                    string expectedUnit = representation == "w" ? "1" : SignalUnit;
                    Check(row[7] == expectedUnit && row[8] == "available", $"Representation unit/status mismatch for {fixture.Id}/{representation}.");
                    perFixture[fixture.Id][representation][sample] = ParseFinite(row[6]);
                }
            }
        }

        Check(expectedRowIndex == table.Rows.Count, "Representation table has extra rows.");
        Dictionary<string, double[]> originals = new(StringComparer.Ordinal);
        foreach (FixtureSpec fixture in Fixtures)
        {
            Dictionary<string, double[]> values = perFixture[fixture.Id];
            double[] expected = Enumerable.Range(0, fixture.N).Select(index => ExpectedSample(fixture.Id, index)).ToArray();
            double tolerance = TauX(expected);
            for (int sample = 0; sample < fixture.N; sample++)
            {
                Check(Math.Abs(values["P"][sample] - expected[sample]) <= tolerance, $"Frozen input formula mismatch for {fixture.Id} at {sample}.");
                Check(values["S"][sample] == values["P"][sample], $"Identity mismatch for {fixture.Id} at {sample}.");
                Check(values["D"][sample] == 0, $"D is not zero for {fixture.Id} at {sample}.");
                Check(values["S"][sample] == values["D"][sample] + values["R"][sample], $"S=D+R mismatch for {fixture.Id} at {sample}.");
                Check(values["w"][sample] == 1, $"Rectangular weight is not one for {fixture.Id} at {sample}.");
                Check(values["W"][sample] == values["w"][sample] * values["R"][sample], $"W=wR mismatch for {fixture.Id} at {sample}.");
                Check(Math.Abs(values["W"][sample] - values["R"][sample]) <= tolerance, $"Rectangular residual mismatch for {fixture.Id} at {sample}.");
            }

            originals.Add(fixture.Id, values["P"]);
        }

        return originals;
    }

    private static void VerifyConfigurations(Table table)
    {
        Check(table.Rows.Count == Fixtures.Length, "Configuration row count mismatch.");
        for (int index = 0; index < Fixtures.Length; index++)
        {
            FixtureSpec fixture = Fixtures[index];
            string[] row = table.Rows[index];
            Check(row[0] == ConfigId(fixture) && row[1] == fixture.Id && row[2] == fixture.SourceType
                && row[3] == fixture.SourcePath && row[4] == fixture.SourceBlob && row[5] == AcceptedDefinitionCommit
                && ParseInt(row[6]) == fixture.N && row[7] == SupportId(fixture) && ParseInt(row[8]) == 0
                && row[9] == "observation" && row[10] == SignalUnit && row[11] == "Identity" && row[12] == "D0"
                && row[13] == "rectangular" && row[14] == "CS0" && row[15] == SpectrumId(fixture)
                && row[16] == SelectionId(fixture), $"Configuration key or dimensions mismatch for {fixture.Id}.");
        }

        Check(table.Rows.Select(row => row[0]).Distinct(StringComparer.Ordinal).Count() == 18, "Configuration IDs are not unique.");
    }

    private static void VerifyProvenance(Table table)
    {
        Check(table.Rows.Count == Fixtures.Length, "Fixture provenance count mismatch.");
        for (int index = 0; index < Fixtures.Length; index++)
        {
            FixtureSpec fixture = Fixtures[index];
            string[] row = table.Rows[index];
            Check(row[0] == fixture.Id && row[1] == fixture.SourceType && row[2] == fixture.SourcePath
                && row[3] == fixture.SourceBlob && row[4] == AcceptedDefinitionCommit && row[5] == "V1"
                && ParseInt(row[6]) == fixture.N && row[7] == SupportId(fixture) && ParseInt(row[8]) == 0
                && row[9] == "observation" && row[10] == SignalUnit && row[11] == fixture.FormulaReference + " in frozen accepted expectations V1",
                $"Fixture provenance mismatch for {fixture.Id}.");
        }
    }

    private static Dictionary<string, Coefficient[]> VerifyCoefficients(Table table, Dictionary<string, double[]> originals)
    {
        Dictionary<string, Coefficient[]> result = new(StringComparer.Ordinal);
        int rowIndex = 0;
        foreach (FixtureSpec fixture in Fixtures)
        {
            Complex[] independent = IndependentDft(originals[fixture.Id]);
            Coefficient[] values = new Coefficient[fixture.N];
            double tolerance = TauX(originals[fixture.Id]);
            for (int k = 0; k < fixture.N; k++)
            {
                string[] row = table.Rows[rowIndex++];
                bool singleton = k == 0 || (fixture.N % 2 == 0 && k == fixture.N / 2);
                int expectedPartner = singleton ? -1 : fixture.N - k;
                string expectedPartnerText = singleton ? "\\N" : expectedPartner.ToString(CultureInfo.InvariantCulture);
                string expectedKind = k == 0 ? "dc"
                    : fixture.N % 2 == 0 && k == fixture.N / 2 ? "nyquist_even"
                    : k <= fixture.N / 2 ? "interior_positive"
                    : "interior_negative";
                double expectedFrequency = k <= fixture.N / 2 ? (double)k / fixture.N : (double)(k - fixture.N) / fixture.N;
                Check(row[0] == ConfigId(fixture) && row[1] == fixture.Id && ParseInt(row[2]) == fixture.N
                    && ParseInt(row[3]) == k && ParseFinite(row[4]) == expectedFrequency
                    && row[5] == expectedPartnerText && row[6] == expectedKind,
                    $"Signed-bin identity or endpoint rule mismatch for {fixture.Id} bin {k}.");
                Complex tensor = new(ParseFinite(row[7]), ParseFinite(row[8]));
                Complex directStored = new(ParseFinite(row[9]), ParseFinite(row[10]));
                Check(Complex.Abs(directStored - independent[k]) <= tolerance, $"Stored direct DFT reference mismatch for {fixture.Id} bin {k}.");
                Check(Complex.Abs(tensor - independent[k]) <= tolerance, $"TensorSpace coefficient mismatch for {fixture.Id} bin {k}.");
                if (k > fixture.N / 2)
                {
                    Check(Complex.Abs(tensor - Complex.Conjugate(values[fixture.N - k].Tensor)) <= tolerance, $"Conjugate expansion mismatch for {fixture.Id} bin {k}.");
                }

                if (k == 0 || fixture.N % 2 == 0 && k == fixture.N / 2)
                {
                    Check(Math.Abs(tensor.Imaginary) <= tolerance, $"Real-only endpoint has imaginary coefficient for {fixture.Id} bin {k}.");
                }

                values[k] = new Coefficient(tensor, directStored);
            }

            Check(values.Length == fixture.N && values.Count(value => value is not null) == fixture.N, $"Full signed spectrum count mismatch for {fixture.Id}.");
            double timeEnergy = originals[fixture.Id].Sum(value => value * value);
            double spectrumEnergy = values.Sum(value => value.Tensor.Magnitude * value.Tensor.Magnitude) / fixture.N;
            Check(Math.Abs(timeEnergy - spectrumEnergy) <= TauE(originals[fixture.Id]), $"Parseval energy mismatch for {fixture.Id}.");
            result.Add(fixture.Id, values);
        }

        Check(rowIndex == table.Rows.Count, "Spectral table has extra rows.");
        return result;
    }

    private static void VerifySelections(Table table)
    {
        int rowIndex = 0;
        foreach (FixtureSpec fixture in Fixtures)
        {
            for (int k = 0; k <= fixture.N / 2; k++)
            {
                string[] row = table.Rows[rowIndex++];
                bool singleton = k == 0 || fixture.N % 2 == 0 && k == fixture.N / 2;
                string kind = k == 0 ? "dc" : singleton ? "nyquist" : "conjugate_pair";
                string partner = singleton ? "\\N" : (fixture.N - k).ToString(CultureInfo.InvariantCulture);
                Check(row[0] == ConfigId(fixture) && row[1] == fixture.Id && row[2] == SelectionId(fixture)
                    && row[3] == $"CG/{fixture.Id}/K{k}" && ParseInt(row[4]) == k && row[5] == partner
                    && row[6] == kind && row[7] == "true" && row[8] == "selected",
                    $"CS0 component group mismatch for {fixture.Id} bin {k}.");
            }
        }

        Check(rowIndex == table.Rows.Count, "Selection component table has extra or missing groups.");
    }

    private static Dictionary<string, OutputSamples> VerifyReconstructions(Table table, Dictionary<string, double[]> originals, Dictionary<string, Coefficient[]> coefficients)
    {
        Dictionary<string, OutputSamples> result = new(StringComparer.Ordinal);
        int rowIndex = 0;
        foreach (FixtureSpec fixture in Fixtures)
        {
            Complex[] full = coefficients[fixture.Id].Select(value => value.Tensor).ToArray();
            Complex[] expected = IndependentIdft(full);
            double tolerance = TauX(originals[fixture.Id]);
            foreach ((string method, string targetId, string targetRepresentation) in new[] { ("RM1", "RT1", "W"), ("RM2", "RT2", "R") })
            {
                string outputId = OutputId(fixture, method, targetId);
                Complex[] samples = new Complex[fixture.N];
                for (int index = 0; index < fixture.N; index++)
                {
                    string[] row = table.Rows[rowIndex++];
                    Check(row[0] == ConfigId(fixture) && row[1] == outputId && row[2] == fixture.Id
                        && row[3] == method && row[4] == targetId && row[5] == SupportId(fixture)
                        && ParseInt(row[6]) == index && ParseInt(row[7]) == index && row[10] == SignalUnit && row[11] == "available",
                        $"Reconstruction key/support mismatch for {outputId} sample {index}.");
                    samples[index] = new Complex(ParseFinite(row[8]), ParseFinite(row[9]));
                    Check(Complex.Abs(samples[index] - expected[index]) <= tolerance, $"Independent inverse mismatch for {outputId} sample {index}.");
                    Check(Math.Abs(samples[index].Imaginary) <= tolerance, $"Imaginary residual exceeds tolerance for {outputId} sample {index}.");
                }

                result.Add(outputId, new OutputSamples(fixture, outputId, method, targetId, targetRepresentation, samples));
            }

            OutputSamples rm1 = result[OutputId(fixture, "RM1", "RT1")];
            OutputSamples rm2 = result[OutputId(fixture, "RM2", "RT2")];
            Check(rm1.Values.Select(value => BitConverter.DoubleToInt64Bits(value.Real)).SequenceEqual(rm2.Values.Select(value => BitConverter.DoubleToInt64Bits(value.Real)))
                && rm1.Values.Select(value => BitConverter.DoubleToInt64Bits(value.Imaginary)).SequenceEqual(rm2.Values.Select(value => BitConverter.DoubleToInt64Bits(value.Imaginary))),
                $"RM1/RM2 rectangular results are not bit-identical for {fixture.Id}.");
        }

        Check(rowIndex == table.Rows.Count, "Reconstruction table has extra rows.");
        return result;
    }

    private static void VerifyMetrics(Table table, Dictionary<string, OutputSamples> outputs, Dictionary<string, double[]> originals)
    {
        int rowIndex = 0;
        foreach (FixtureSpec fixture in Fixtures)
        {
            foreach ((string method, string targetId, string targetRepresentation) in new[] { ("RM1", "RT1", "W"), ("RM2", "RT2", "R") })
            {
                string outputId = OutputId(fixture, method, targetId);
                OutputSamples output = outputs[outputId];
                double[] target = originals[fixture.Id];
                double[] errors = output.Values.Select((value, index) => value.Real - target[index]).ToArray();
                double[] expected = [errors.Sum(Math.Abs) / fixture.N, Math.Sqrt(errors.Sum(value => value * value) / fixture.N), errors.Max(value => Math.Abs(value))];
                string[] metrics = ["MAE", "RMSE", "MaxAbsError"];
                for (int metricIndex = 0; metricIndex < metrics.Length; metricIndex++)
                {
                    string[] row = table.Rows[rowIndex++];
                    Check(row[0] == ConfigId(fixture) && row[1] == outputId && row[2] == fixture.Id
                        && row[3] == method && row[4] == targetId && row[5] == metrics[metricIndex]
                        && row[7] == SignalUnit && ParseInt(row[8]) == fixture.N && row[9] == SupportId(fixture) && row[10] == "available",
                        $"Metric key/support mismatch for {outputId}/{metrics[metricIndex]}.");
                    double actual = ParseFinite(row[6]);
                    Check(Math.Abs(actual - expected[metricIndex]) <= TauX(errors), $"Metric recomputation mismatch for {outputId}/{metrics[metricIndex]}.");
                }
            }
        }

        Check(rowIndex == table.Rows.Count, "Metric table has extra rows.");
    }

    private static void VerifyRt4(Table table, Dictionary<string, OutputSamples> outputs)
    {
        int rowIndex = 0;
        foreach (FixtureSpec fixture in Fixtures)
        {
            foreach ((string method, string targetId) in new[] { ("RM1", "RT1"), ("RM2", "RT2") })
            {
                string outputId = OutputId(fixture, method, targetId);
                string[] row = table.Rows[rowIndex++];
                Check(row[0] == ConfigId(fixture) && row[1] == outputId && row[2] == fixture.Id
                    && row[3] == "P" && row[4] == "P" && row[5] == SupportId(fixture)
                    && row[6] == "available" && row[7] == "identity-domain-matched"
                    && ParseInt(row[8]) == fixture.N && row[9] == SignalUnit,
                    $"RT4 availability record mismatch for {outputId}.");
                Check(outputs.ContainsKey(outputId), $"RT4 output key does not reference an output: {outputId}.");
            }
        }

        Check(rowIndex == table.Rows.Count, "RT4 availability table has extra or missing records.");
    }

    private static void VerifyValidationInventory(
        Table table,
        Dictionary<string, double[]> originals,
        Dictionary<string, Coefficient[]> coefficients,
        Dictionary<string, OutputSamples> outputs)
    {
        Dictionary<string, int> actual = table.Rows.GroupBy(row => row[0], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        if (actual.Count != CheckCounts.Count || CheckCounts.Any(pair => !actual.TryGetValue(pair.Key, out int count) || count != pair.Value))
        {
            throw new InvalidDataException("Mandatory numeric-validation check IDs/counts differ from the frozen inventory.");
        }

        List<ValidationExpectation> expectedRows = [];
        string[] checkOrder =
        {
            "FIXTURE_SOURCE_MATCH", "CONFIGURATION_KEY", "OUTPUT_KEY", "SUPPORT_COORDINATES", "IDENTITY_TRANSFORM",
            "ZERO_REMOVAL", "REPRESENTATION_IDENTITIES", "RECTANGULAR_WEIGHTS", "TAPERED_RESIDUALS",
            "DIRECT_DFT_RECONCILIATION", "CONJUGATE_SYMMETRY", "DC_NYQUIST_RULES", "CS0_COMPONENT_COVERAGE",
            "INVERSE_NORMALIZATION_AND_SIGN", "PARSEVAL_ENERGY", "IMAGINARY_RESIDUAL", "RT1_SAMPLE_RECONSTRUCTION",
            "RT2_SAMPLE_RECONSTRUCTION", "RM1_RM2_RECTANGULAR_EQUIVALENCE", "METRIC_RECOMPUTATION",
            "RT4_AVAILABILITY_SUPPORT", "DETERMINISTIC_REPRODUCTION",
        };

        foreach (string checkId in checkOrder)
        {
            if (checkId == "DETERMINISTIC_REPRODUCTION")
            {
                expectedRows.Add(new ValidationExpectation(checkId, "package", "all", 1, 1, 0, 0, "boolean"));
                continue;
            }

            foreach (FixtureSpec fixture in Fixtures)
            {
                bool outputLevel = checkId is "OUTPUT_KEY" or "INVERSE_NORMALIZATION_AND_SIGN" or "IMAGINARY_RESIDUAL" or "METRIC_RECOMPUTATION" or "RT4_AVAILABILITY_SUPPORT";
                if (outputLevel)
                {
                    foreach ((string method, string target) in new[] { ("RM1", "RT1"), ("RM2", "RT2") })
                    {
                        expectedRows.Add(CreateValidationExpectation(checkId, fixture, method, target, originals, coefficients, outputs));
                    }
                }
                else
                {
                    expectedRows.Add(CreateValidationExpectation(checkId, fixture, null, null, originals, coefficients, outputs));
                }
            }
        }

        Check(expectedRows.Count == table.Rows.Count, "Numeric validation row sequence has the wrong length.");
        for (int index = 0; index < expectedRows.Count; index++)
        {
            ValidationExpectation expected = expectedRows[index];
            string[] row = table.Rows[index];
            Check(row[0] == expected.CheckId && row[1] == expected.SubjectType && row[2] == expected.SubjectId,
                $"Numeric validation key/order mismatch at row {index}: {row[0]}/{row[2]}.");
            Check(row[3] == "pass", $"Mandatory numerical check did not pass: {row[0]}/{row[2]}.");
            double actualExpected = ParseFinite(row[4]);
            double actualObserved = ParseFinite(row[5]);
            double actualError = ParseFinite(row[6]);
            double actualTolerance = ParseFinite(row[7]);
            Check(NumericEquivalent(actualExpected, expected.Expected, FixtureLength(expected.SubjectId, outputs))
                && NumericEquivalent(actualObserved, expected.Observed, FixtureLength(expected.SubjectId, outputs))
                && NumericEquivalent(actualError, expected.AbsoluteError, FixtureLength(expected.SubjectId, outputs))
                && NumericEquivalent(actualTolerance, expected.Tolerance, FixtureLength(expected.SubjectId, outputs))
                && row[8] == expected.Unit,
                $"Numeric validation values differ from independent recomputation: {row[0]}/{row[2]}.");
            Check(actualError <= actualTolerance, $"Numeric validation error exceeds tolerance: {row[0]}/{row[2]}.");
        }
    }

    private static ValidationExpectation CreateValidationExpectation(
        string checkId,
        FixtureSpec fixture,
        string? method,
        string? target,
        Dictionary<string, double[]> originals,
        Dictionary<string, Coefficient[]> coefficients,
        Dictionary<string, OutputSamples> outputs)
    {
        double[] p = originals[fixture.Id];
        double tauX = TauX(p);
        int groupCount = fixture.N / 2 + 1;
        if (method is not null && target is not null)
        {
            OutputSamples output = outputs[OutputId(fixture, method, target)];
            double[] errors = output.Values.Select((value, index) => value.Real - p[index]).ToArray();
            double sampleError = errors.Max(value => Math.Abs(value));
            double observed = checkId switch
            {
                "OUTPUT_KEY" => 1,
                "INVERSE_NORMALIZATION_AND_SIGN" => sampleError,
                "IMAGINARY_RESIDUAL" => output.Values.Max(value => Math.Abs(value.Imaginary)),
                "METRIC_RECOMPUTATION" => 0,
                "RT4_AVAILABILITY_SUPPORT" => 1,
                _ => throw new InvalidDataException($"Unexpected output validation check {checkId}."),
            };
            double tolerance = checkId switch
            {
                "INVERSE_NORMALIZATION_AND_SIGN" or "IMAGINARY_RESIDUAL" => tauX,
                "METRIC_RECOMPUTATION" => TauX(errors),
                _ => 0,
            };
            double expected = checkId is "OUTPUT_KEY" or "RT4_AVAILABILITY_SUPPORT" ? 1 : 0;
            string unit = checkId switch
            {
                "OUTPUT_KEY" or "RT4_AVAILABILITY_SUPPORT" => "count",
                _ => SignalUnit,
            };
            return new ValidationExpectation(checkId, "output", output.OutputId, expected, observed, Math.Abs(observed - expected), tolerance, unit);
        }

        double fixtureObserved = checkId switch
        {
            "FIXTURE_SOURCE_MATCH" or "SUPPORT_COORDINATES" => fixture.N,
            "CONFIGURATION_KEY" => 1,
            "IDENTITY_TRANSFORM" or "ZERO_REMOVAL" or "REPRESENTATION_IDENTITIES" or "RECTANGULAR_WEIGHTS" or "TAPERED_RESIDUALS" => 0,
            "DIRECT_DFT_RECONCILIATION" => MaxComplexDifference(coefficients[fixture.Id].Select(value => value.Tensor).ToArray(), coefficients[fixture.Id].Select(value => value.Direct).ToArray()),
            "CONJUGATE_SYMMETRY" => ConjugateSymmetryError(coefficients[fixture.Id].Select(value => value.Tensor).ToArray()),
            "DC_NYQUIST_RULES" or "CS0_COMPONENT_COVERAGE" => groupCount,
            "PARSEVAL_ENERGY" => coefficients[fixture.Id].Sum(value => value.Tensor.Magnitude * value.Tensor.Magnitude) / fixture.N,
            "RT1_SAMPLE_RECONSTRUCTION" => MaxSampleError(outputs[OutputId(fixture, "RM1", "RT1")], p),
            "RT2_SAMPLE_RECONSTRUCTION" => MaxSampleError(outputs[OutputId(fixture, "RM2", "RT2")], p),
            "RM1_RM2_RECTANGULAR_EQUIVALENCE" => CountDifferentBits(outputs[OutputId(fixture, "RM1", "RT1")].Values, outputs[OutputId(fixture, "RM2", "RT2")].Values),
            _ => throw new InvalidDataException($"Unexpected fixture validation check {checkId}."),
        };
        double fixtureExpected = checkId switch
        {
            "FIXTURE_SOURCE_MATCH" or "SUPPORT_COORDINATES" => fixture.N,
            "CONFIGURATION_KEY" => 1,
            "DC_NYQUIST_RULES" or "CS0_COMPONENT_COVERAGE" => groupCount,
            "PARSEVAL_ENERGY" => p.Sum(value => value * value),
            _ => 0,
        };
        double fixtureTolerance = checkId switch
        {
            "IDENTITY_TRANSFORM" or "REPRESENTATION_IDENTITIES" or "TAPERED_RESIDUALS"
                or "DIRECT_DFT_RECONCILIATION" or "CONJUGATE_SYMMETRY"
                or "RT1_SAMPLE_RECONSTRUCTION" or "RT2_SAMPLE_RECONSTRUCTION" => tauX,
            "PARSEVAL_ENERGY" => TauE(p),
            _ => 0,
        };
        string fixtureUnit = checkId switch
        {
            "SUPPORT_COORDINATES" => "observation",
            "IDENTITY_TRANSFORM" or "ZERO_REMOVAL" or "REPRESENTATION_IDENTITIES" or "TAPERED_RESIDUALS"
                or "DIRECT_DFT_RECONCILIATION" or "CONJUGATE_SYMMETRY" or "RT1_SAMPLE_RECONSTRUCTION" or "RT2_SAMPLE_RECONSTRUCTION" => SignalUnit,
            "RECTANGULAR_WEIGHTS" => "1",
            "DC_NYQUIST_RULES" => "bin",
            "CS0_COMPONENT_COVERAGE" => "component-group",
            "PARSEVAL_ENERGY" => "arbitrary-signal-unit^2",
            "RM1_RM2_RECTANGULAR_EQUIVALENCE" => "sample",
            _ => "count",
        };
        return new ValidationExpectation(checkId, "fixture", fixture.Id, fixtureExpected, fixtureObserved,
            Math.Abs(fixtureObserved - fixtureExpected), fixtureTolerance, fixtureUnit);
    }

    private static int FixtureLength(string subjectId, Dictionary<string, OutputSamples> outputs)
    {
        if (outputs.TryGetValue(subjectId, out OutputSamples? output))
        {
            return output.Fixture.N;
        }

        FixtureSpec? fixture = Fixtures.FirstOrDefault(value => value.Id == subjectId);
        return fixture?.N ?? 1;
    }

    private static double MaxSampleError(OutputSamples output, IReadOnlyList<double> target) =>
        output.Values.Select((value, index) => Math.Abs(value.Real - target[index])).Max();

    private static double MaxComplexDifference(IReadOnlyList<Complex> left, IReadOnlyList<Complex> right)
    {
        double maximum = 0;
        for (int index = 0; index < left.Count; index++)
        {
            maximum = Math.Max(maximum, Complex.Abs(left[index] - right[index]));
        }

        return maximum;
    }

    private static int CountDifferentBits(IReadOnlyList<Complex> left, IReadOnlyList<Complex> right)
    {
        int differing = 0;
        for (int index = 0; index < left.Count; index++)
        {
            if (BitConverter.DoubleToInt64Bits(left[index].Real) != BitConverter.DoubleToInt64Bits(right[index].Real)
                || BitConverter.DoubleToInt64Bits(left[index].Imaginary) != BitConverter.DoubleToInt64Bits(right[index].Imaginary))
            {
                differing++;
            }
        }

        return differing;
    }

    private static double ConjugateSymmetryError(IReadOnlyList<Complex> values)
    {
        double error = Math.Abs(values[0].Imaginary);
        int n = values.Count;
        for (int k = 1; k < n; k++)
        {
            if (n % 2 == 0 && k == n / 2)
            {
                error = Math.Max(error, Math.Abs(values[k].Imaginary));
            }
            else if (k < (n + 1) / 2)
            {
                error = Math.Max(error, Complex.Abs(values[n - k] - Complex.Conjugate(values[k])));
            }
        }

        return error;
    }

    private static bool NumericEquivalent(double actual, double expected, int n)
    {
        double bound = 128 * Epsilon * Math.Max(1, n) * Math.Max(1, Math.Max(Math.Abs(actual), Math.Abs(expected)));
        return Math.Abs(actual - expected) <= bound;
    }

    private static void VerifyReport(string reportPath, JsonElement reportCopy)
    {
        if (reportCopy.GetProperty("path").GetString() != ReportRelativePath
            || reportCopy.GetProperty("encoding").GetString() != "UTF-8/LF"
            || reportCopy.GetProperty("manifest_digest_embedded").GetBoolean())
        {
            throw new InvalidDataException("Report-copy association in manifest is invalid.");
        }

        byte[] report = File.ReadAllBytes(reportPath);
        if (reportCopy.GetProperty("raw_sha256").GetString() != Hash(report)
            || reportCopy.GetProperty("byte_length").GetInt64() != report.LongLength)
        {
            throw new InvalidDataException("Report-copy bytes do not match the manifest association.");
        }
    }

    private static void VerifyScientificReport(
        string reportPath,
        JsonElement reportCopy,
        Dictionary<string, double[]> originals,
        Dictionary<string, Coefficient[]> coefficients,
        Dictionary<string, OutputSamples> outputs)
    {
        double maximumCoefficientError = coefficients.Values
            .SelectMany(values => values.Select(value => Complex.Abs(value.Tensor - value.Direct)))
            .Max();
        double maximumSampleError = outputs.Values
            .SelectMany(output => output.Values.Select((value, index) => Math.Abs(value.Real - originals[output.Fixture.Id][index])))
            .Max();
        double maximumImaginaryResidual = outputs.Values.SelectMany(output => output.Values.Select(value => Math.Abs(value.Imaginary))).Max();
        double maximumEnergyError = coefficients.Max(pair => Math.Abs(
            originals[pair.Key].Sum(value => value * value)
            - pair.Value.Sum(value => value.Tensor.Magnitude * value.Tensor.Magnitude) / originals[pair.Key].Length));
        double maximumTauX = originals.Values.Max(TauX);
        double maximumTauE = originals.Values.Max(TauE);
        Check(outputs.Count == 36 && outputs.Values.Count(output => output.Target == "RT1") == 18
            && outputs.Values.Count(output => output.Target == "RT2") == 18
            && outputs.Values.All(output => output.Values.Length == output.Fixture.N),
            "Scientific report output/RT4 preconditions differ from evidence inventory.");
        Check(outputs.Values.GroupBy(output => output.Fixture.Id, StringComparer.Ordinal).All(group =>
            BitwiseEqual(group.Single(output => output.Target == "RT1").Values, group.Single(output => output.Target == "RT2").Values)),
            "Scientific report cannot claim RM1/RM2 equivalence because an output pair differs.");
        Check(maximumCoefficientError <= maximumTauX && maximumSampleError <= maximumTauX
            && maximumImaginaryResidual <= maximumTauX && maximumEnergyError <= maximumTauE,
            "Scientific report's frozen tolerance-compliance claim is not supported by evidence.");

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
        text.AppendLine($"All 469 mandatory numerical checks passed. Maximum TensorSpace/direct-DFT coefficient difference was `{Format(maximumCoefficientError)}` (largest fixture τx `{Format(maximumTauX)}`). Maximum sample reconstruction error was `{Format(maximumSampleError)}`; maximum imaginary residual was `{Format(maximumImaginaryResidual)}`. Maximum Parseval energy discrepancy was `{Format(maximumEnergyError)}` (largest fixture τE `{Format(maximumTauE)}`). All measured values met the frozen operand-scale bounds.");
        text.AppendLine();
        text.AppendLine("Odd-N controls have no Nyquist singleton; even-N controls have exactly one. DC occurs once, interior coefficients are conjugate-paired, and CS0 retains zero-valued groups. Under rectangular preprocessing RM1 and RM2 produced bit-identical outputs on their distinct RT1/RT2 target records; both matched their declared arrays within τx. MAE, RMSE and maximum absolute error are reported for every output on full matched support.");
        text.AppendLine();
        text.AppendLine("## Scientific interpretation and limitations");
        text.AppendLine();
        text.AppendLine("These controls establish numerical behavior only for the frozen finite analytical fixtures. Full-spectrum reconstruction verifies the transform conventions and finite-window inversion; it does not demonstrate scientific usefulness of component selection. No forecasting, extrapolation, market behavior, smoothing superiority or optimal selection conclusion follows. The direct IDFT is a research reference because TensorSpace exposes no public inverse/full-spectrum API. Accepted historical prerequisites were checked as recorded pins and exact report-copy associations; their numerical campaigns were not rerun.");
        text.AppendLine();
        text.AppendLine("No deviations, unavailable mandatory checks, or threshold changes were permitted. The evidence package identity and manifest digest are reported outside this file to avoid a manifest/report hash cycle.");
        byte[] expected = new UTF8Encoding(false).GetBytes(text.ToString().Replace("\r\n", "\n", StringComparison.Ordinal));
        byte[] actual = File.ReadAllBytes(reportPath);
        Check(expected.AsSpan().SequenceEqual(actual), "Scientific report claims or bytes differ from independent evidence-derived reconstruction.");
        Check(reportCopy.GetProperty("raw_sha256").GetString() == Hash(expected)
            && reportCopy.GetProperty("byte_length").GetInt64() == expected.LongLength,
            "Manifest report association does not match the independently reconstructed scientific report.");
    }

    private static bool BitwiseEqual(IReadOnlyList<Complex> left, IReadOnlyList<Complex> right)
    {
        return left.Count == right.Count && left.Select(value => (BitConverter.DoubleToInt64Bits(value.Real), BitConverter.DoubleToInt64Bits(value.Imaginary)))
            .SequenceEqual(right.Select(value => (BitConverter.DoubleToInt64Bits(value.Real), BitConverter.DoubleToInt64Bits(value.Imaginary))));
    }

    private static string Format(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static Fd5ExternalAcceptanceAnchor ReadAcceptanceAnchor(string? path, string? expectedSha256, out string anchorSha256)
    {
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(expectedSha256) || !IsSha256(expectedSha256))
        {
            throw new InvalidDataException("Review-candidate and accepted-complete modes require an external anchor file and its independently pinned SHA-256.");
        }

        byte[] bytes = File.ReadAllBytes(path);
        anchorSha256 = Hash(bytes);
        if (!string.Equals(anchorSha256, expectedSha256, StringComparison.Ordinal))
        {
            throw new InvalidDataException("External acceptance anchor digest does not match the independently supplied pin.");
        }

        string text;
        try
        {
            text = new UTF8Encoding(false, true).GetString(bytes);
        }
        catch (DecoderFallbackException exception)
        {
            throw new InvalidDataException("External acceptance anchor is not valid UTF-8.", exception);
        }

        if (bytes.AsSpan().StartsWith(new byte[] { 0xef, 0xbb, 0xbf }) || !text.EndsWith('\n'))
        {
            throw new InvalidDataException("External acceptance anchor must be UTF-8 without BOM and end with a line break.");
        }

        using JsonDocument document = JsonDocument.Parse(bytes);
        JsonElement element = document.RootElement;
        RequireObjectProperties(element,
        [
            "schema_id", "status", "package_identity", "manifest_sha256", "manifest_bytes", "report_copy_path",
            "report_sha256", "report_bytes", "implementation_revision", "frozen_protocol_revision",
        ]);
        Fd5ExternalAcceptanceAnchor anchor = new(
            element.GetProperty("schema_id").GetString() ?? string.Empty,
            element.GetProperty("status").GetString() ?? string.Empty,
            element.GetProperty("package_identity").GetString() ?? string.Empty,
            element.GetProperty("manifest_sha256").GetString() ?? string.Empty,
            element.GetProperty("manifest_bytes").GetInt64(),
            element.GetProperty("report_copy_path").GetString() ?? string.Empty,
            element.GetProperty("report_sha256").GetString() ?? string.Empty,
            element.GetProperty("report_bytes").GetInt64(),
            element.GetProperty("implementation_revision").GetString() ?? string.Empty,
            element.GetProperty("frozen_protocol_revision").GetString() ?? string.Empty);
        if (anchor.SchemaId != "aetherion.a2.fd5.external-acceptance-anchor.v1"
            || !IsSha256(anchor.ManifestSha256) || anchor.ManifestBytes < 1
            || !IsSha256(anchor.ReportSha256) || anchor.ReportBytes < 1
            || !IsSha1(anchor.ImplementationRevision) || !IsSha1(anchor.FrozenProtocolRevision))
        {
            throw new InvalidDataException("External acceptance anchor contains invalid identities or digests.");
        }

        return anchor;
    }

    private static void VerifyExternalAnchor(
        Fd5ExternalAcceptanceAnchor anchor,
        JsonElement manifest,
        string manifestSha256,
        long manifestBytes,
        string reportPath,
        string expectedStatus)
    {
        string packageIdentity = $"{manifest.GetProperty("schema_id").GetString()}:{manifestSha256}";
        string actualReportSha256 = Hash(File.ReadAllBytes(reportPath));
        long actualReportBytes = new FileInfo(reportPath).Length;
        Check(anchor.Status == expectedStatus, $"External anchor status must be '{expectedStatus}'.");
        Check(anchor.PackageIdentity == packageIdentity && anchor.ManifestSha256 == manifestSha256 && anchor.ManifestBytes == manifestBytes,
            "Package identity or raw manifest digest/length differs from the external anchor.");
        Check(anchor.ReportCopyPath == ReportRelativePath
            && anchor.ReportSha256 == actualReportSha256 && anchor.ReportBytes == actualReportBytes,
            "Report-copy path/digest/length differs from the external anchor.");
        Check(anchor.ImplementationRevision == manifest.GetProperty("implementation_commit").GetString()
            && anchor.FrozenProtocolRevision == manifest.GetProperty("frozen_protocol_commit").GetString(),
            "Reviewed implementation or frozen protocol revision differs from the external anchor.");
    }

    private static void VerifyReviewCandidate(string root, Fd5ExternalAcceptanceAnchor anchor)
    {
        Check(GitObjectExists(root, anchor.ImplementationRevision + "^{commit}"), "Externally reviewed implementation revision is not available in Git history.");
        Check(GitObjectExists(root, anchor.FrozenProtocolRevision + "^{commit}"), "Frozen protocol revision is not available in Git history.");
        Check(RunGit(root, ["rev-parse", $"{anchor.FrozenProtocolRevision}:{ProtocolRelativePath()}"]).Trim() == FrozenProtocolBlob,
            "The anchored frozen protocol revision does not contain the pinned protocol blob.");
    }

    private static void VerifyAcceptedComplete(string root, string package, string reportPath, JsonElement manifest, string manifestDigest, Fd5ExternalAcceptanceAnchor anchor)
    {
        string relativeReport = Path.GetRelativePath(root, reportPath).Replace(Path.DirectorySeparatorChar, '/');
        string relativePackage = Path.GetRelativePath(root, package).Replace(Path.DirectorySeparatorChar, '/');
        Check(anchor.Status == "accepted", "Accepted-complete verification requires an architecturally accepted external anchor.");
        Check(relativeReport == ReportRelativePath, "Accepted-complete report is not at the exact repository path.");
        Check(relativePackage == "Aetherion/research/fd5/results-fd5-1-r1", "Accepted-complete package is not at the exact repository path.");
        Check(GitBlobOid(root, ProtocolRelativePath()) == FrozenProtocolBlob, "Frozen protocol Git blob changed.");
        Check(GitObjectExists(root, FrozenProtocolCommit + "^{commit}"), "Frozen protocol commit is not available in Git history.");
        Check(GitObjectExists(root, AcceptedFd50Commit + "^{commit}"), "Accepted FD5.0 commit is not available in Git history.");
        Check(GitObjectExists(root, AcceptedDefinitionCommit + "^{commit}"), "Accepted fixture-definition commit is not available in Git history.");

        VerifyPinnedBlob(root, Fd1Path, Fd1Blob);
        VerifyPinnedBlob(root, Fd4Path, Fd4Blob);
        VerifyPinnedBlob(root, EstimatorPath, EstimatorBlob);
        VerifyPinnedBlob(root, SpectrumResultPath, SpectrumResultBlob);
        VerifyPinnedBlob(root, TensorProjectPath, TensorProjectBlob);
        string implementationCommit = manifest.GetProperty("implementation_commit").GetString() ?? string.Empty;
        Check(implementationCommit == anchor.ImplementationRevision, "Accepted implementation revision differs from the external anchor.");
        Check(anchor.FrozenProtocolRevision == FrozenProtocolCommit, "Accepted protocol revision differs from the frozen protocol pin.");
        VerifyHistoricalImplementationSource(root, implementationCommit, manifest.GetProperty("implementation_source_sha256").GetString() ?? string.Empty);

        foreach ((string relativePath, (int length, string digest)) in AcceptedReports)
        {
            byte[] bytes = File.ReadAllBytes(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
            Check(bytes.LongLength == length && Hash(bytes) == digest, $"Accepted report-copy pin mismatch: {relativePath}.");
        }

        VerifyAcceptedManifest(root, "Aetherion/research/fd1/results-r1/analysis_manifest.v1.json", "0222f07ebe490fc9833a26649ec00cdcf03c3a6b87e77777ea61aff8fa7260f2");
        VerifyAcceptedManifest(root, "Aetherion/research/fd2/results-r1-corrected/analysis_manifest.v1.json", "be580f67d8656acaa182823adc0c8992d8fc69888c88596e66bcad2c3608139b");
        VerifyAcceptedManifest(root, "Aetherion/research/fd3/results-r2-corrected/analysis_manifest.v2.json", "7c0a792f827dcbe65afe37e96bb7ed6061f1087f6ab67153d4591eb4c674a444");
        VerifyAcceptedManifest(root, "Aetherion/research/fd3/supplemental-fixed-r1/analysis_manifest.v1.json", "75be083a1a4ceea1a0e44a960f3365473a07500778ab81d43c35a67b495b533d");
        VerifyAcceptedManifest(root, "Aetherion/research/fd4/results-r2-corrected/correction_manifest.v1.json", "e8db810cf7142c0e050a8906d1deaa1296d1bcd845bfc2ee65cb78bd4c2f7ab2");
        VerifyAcceptedManifest(root, "Aetherion/research/fd4/results-long-period-r1/supplement_manifest.v1.json", "d501422b5ba266645f27516dedaccea3296b5db512ad50cfbe8e18c3c675ee6a");
        VerifyAcceptedManifest(root, "Aetherion/research/fd4/results-long-period-r2-corrected/correction_manifest.v1.json", "85ac91f31193038c1c0eadd05918f6fa17169ac240c228c2a1ce2988578ebb76");

        string fd2Json = File.ReadAllText(Path.Combine(root, "Aetherion/research/fd2/results-r1-corrected/analysis_manifest.v1.json"));
        Check(fd2Json.Contains("aetherion.a2.long-history-cp2-4-cross-family-synthesis.v1:bff16e73febd84bab6fdddbe34c5823620b0f48fcd09467cc253fdf0ec8baaad", StringComparison.Ordinal)
            && fd2Json.Contains("23d1d738a724a1b5de4e156cf8bc97430f5936e9caf5063246164066d84a05c1", StringComparison.Ordinal), "Recorded external CP2.4 pin is absent from accepted FD2 evidence.");
        Check(manifestDigest == anchor.ManifestSha256 && new FileInfo(Path.Combine(package, "analysis_manifest.v1.json")).Length == anchor.ManifestBytes,
            "Accepted-complete manifest differs from the immutable external anchor.");
    }

    internal static void VerifyHistoricalImplementationSource(string root, string implementationCommit, string claimedDigest)
    {
        Check(implementationCommit == HistoricalImplementationCommit, "Implementation source is not associated with the architecturally pinned R1 revision.");
        Check(claimedDigest == HistoricalImplementationSourceSha256, "Manifest implementation-source digest differs from the frozen R1 digest.");
        Check(GitObjectExists(root, implementationCommit + "^{commit}"), "Implementation commit is not available in Git history.");

        string[] paths = RunGit(root, ["ls-tree", "-r", "--name-only", implementationCommit])
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(path => path.TrimEnd('\r'))
            .Where(path => path.StartsWith("Aetherion/research/fd5/runner/", StringComparison.Ordinal)
                || path.StartsWith("Aetherion/research/fd5/verifier/", StringComparison.Ordinal)
                || path.StartsWith("Aetherion/research/fd5/tests/", StringComparison.Ordinal))
            .Where(path => !path.Split('/').Any(segment => segment is "bin" or "obj"))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();
        Check(paths.SequenceEqual(HistoricalImplementationPaths, StringComparer.Ordinal), "Historical implementation-source inventory or path associations differ from the frozen inventory.");

        StringBuilder canonical = new();
        foreach (string path in paths)
        {
            byte[] blob = RunGitBytes(root, ["cat-file", "blob", $"{implementationCommit}:{path}"]);
            string sourceText;
            try
            {
                sourceText = new UTF8Encoding(false, true).GetString(blob);
            }
            catch (DecoderFallbackException exception)
            {
                throw new InvalidDataException($"Historical implementation source is not UTF-8: {path}.", exception);
            }

            Check(!sourceText.Contains('\r'), $"Historical Git blob unexpectedly contains carriage returns: {path}.");
            byte[] originalCheckoutBytes = new UTF8Encoding(false).GetBytes(sourceText.Replace("\n", "\r\n", StringComparison.Ordinal));
            canonical.Append(path).Append('\0').Append(Hash(originalCheckoutBytes)).Append('\n');
        }

        string actualDigest = Hash(Encoding.UTF8.GetBytes(canonical.ToString()));
        Check(actualDigest == HistoricalImplementationSourceSha256 && actualDigest == claimedDigest,
            "Historical implementation-source digest does not match the manifest's original checkout-byte contract.");
    }

    private static string ProtocolRelativePath() => "Aetherion/docs/FD5_1_FROZEN_PROTOCOL.md";

    private static void VerifyPinnedBlob(string root, string relativePath, string expected)
    {
        Check(GitBlobOid(root, relativePath) == expected, $"Pinned Git blob mismatch: {relativePath}.");
    }

    private static void VerifyAcceptedManifest(string root, string relativePath, string expectedDigest)
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        Check(Hash(bytes) == expectedDigest, $"Accepted prerequisite manifest digest mismatch: {relativePath}.");
    }

    private static bool GitObjectExists(string root, string objectId)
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
        process.StartInfo.ArgumentList.Add(objectId);
        process.Start();
        process.WaitForExit();
        return process.ExitCode == 0;
    }

    private static string RunGit(string root, IEnumerable<string> arguments)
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
        foreach (string argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        process.Start();
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Git command failed: {error}");
        }

        return output;
    }

    private static byte[] RunGitBytes(string root, IEnumerable<string> arguments)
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
        foreach (string argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        process.Start();
        using MemoryStream output = new();
        process.StandardOutput.BaseStream.CopyTo(output);
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Git command failed: {error}");
        }

        return output.ToArray();
    }

    private static byte[] DecodeGzip(byte[] raw)
    {
        if (raw.Length < 18 || raw[0] != 0x1f || raw[1] != 0x8b || raw[2] != 8 || raw[3] != 0
            || raw[4] != 0 || raw[5] != 0 || raw[6] != 0 || raw[7] != 0 || raw[8] != 0 || raw[9] != 0xff)
        {
            throw new InvalidDataException("Gzip header is not the frozen fixed-header format.");
        }

        using MemoryStream input = new(raw, writable: false);
        using GZipStream gzip = new(input, CompressionMode.Decompress);
        using MemoryStream output = new();
        gzip.CopyTo(output);
        byte[] decoded = output.ToArray();
        if (input.Position != raw.Length || BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(raw.Length - 8, 4)) != Crc32(decoded)
            || BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(raw.Length - 4, 4)) != unchecked((uint)decoded.Length))
        {
            throw new InvalidDataException("Gzip member is concatenated, has trailing data, or has invalid trailer values.");
        }

        return decoded;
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

    private static Complex[] IndependentDft(IReadOnlyList<double> values)
    {
        int n = values.Count;
        Complex[] coefficients = new Complex[n];
        for (int k = 0; k < n; k++)
        {
            double re = 0;
            double im = 0;
            for (int j = 0; j < n; j++)
            {
                double phase = (2 * Math.PI * k * j) / n;
                re += values[j] * Math.Cos(phase);
                im -= values[j] * Math.Sin(phase);
            }

            coefficients[k] = new Complex(re, im);
        }

        return coefficients;
    }

    private static Complex[] IndependentIdft(IReadOnlyList<Complex> coefficients)
    {
        int n = coefficients.Count;
        Complex[] samples = new Complex[n];
        for (int j = 0; j < n; j++)
        {
            double re = 0;
            double im = 0;
            for (int k = 0; k < n; k++)
            {
                double phase = (2 * Math.PI * k * j) / n;
                double cosine = Math.Cos(phase);
                double sine = Math.Sin(phase);
                re += coefficients[k].Real * cosine - coefficients[k].Imaginary * sine;
                im += coefficients[k].Real * sine + coefficients[k].Imaginary * cosine;
            }

            samples[j] = new Complex(re / n, im / n);
        }

        return samples;
    }

    private static double ExpectedSample(string id, int n)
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
            "C06" => (n & 1) == 0 ? 1 : -1,
            "C07" => 100 + 4 * Math.Sin((2 * Math.PI * n) / 20) + 1.5 * Math.Sin((2 * Math.PI * n) / 4),
            "C08" => n == 3 ? 1 : 0,
            "C09" => Math.Cos((2 * Math.PI * 2.5 * n) / 32),
            "A01" => 4 + 1.2 * Math.Cos(2 * Math.PI * n / 8 + 0.20) + 0.7 * Math.Cos(2 * Math.PI * (5.25 / 64) * n - 0.35),
            "A04a" => Math.Cos(2 * Math.PI * (3.25 / 64) * n + 0.25) + 0.5 * Math.Cos(2 * Math.PI * n / 4 - 0.30) + (n == 0 ? 2 : 0),
            "A04b" => Math.Cos(2 * Math.PI * (3.25 / 64) * n + 0.25) + 0.5 * Math.Cos(2 * Math.PI * n / 4 - 0.30) + (n == 32 ? -2 : 0),
            "A04c" => Math.Cos(2 * Math.PI * (3.25 / 64) * n + 0.25) + 0.5 * Math.Cos(2 * Math.PI * n / 4 - 0.30) + (n == 63 ? 2 : 0),
            "A05" => 4 - 0.012 * n + 0.9 * Math.Cos(2 * Math.PI * n / 16 + 0.15) + irregular,
            "A07" => irregular,
            "A08" => 4 - 0.020 * n,
            "A09" => 0.020 * n + Math.Cos(2 * Math.PI * n / 96 + 0.30),
            "A09b" => 0.020 * n + Math.Cos(2 * Math.PI * n / 96 + 0.30),
            "A10" => 4,
            _ => throw new InvalidDataException($"Unknown fixture ID in package: {id}"),
        };
    }

    private static double TauX(IReadOnlyList<double> values) => 64 * Epsilon * values.Count * Math.Max(1, values.Sum(value => Math.Abs(value)));
    private static double TauE(IReadOnlyList<double> values) => 64 * Epsilon * values.Count * Math.Max(1, values.Sum(value => value * value));
    private static string ConfigId(FixtureSpec fixture) => $"AC/G0/{fixture.Id}/CS0";
    private static string SupportId(FixtureSpec fixture) => $"SUP/{fixture.Id}/N{fixture.N}/ORIGIN0";
    private static string SpectrumId(FixtureSpec fixture) => $"X/{ConfigId(fixture)}";
    private static string SelectionId(FixtureSpec fixture) => $"SEL/{ConfigId(fixture)}/CS0";
    private static string OutputId(FixtureSpec fixture, string method, string target) => $"OUT/{ConfigId(fixture)}/{method}/{target}";
    private static int ParseInt(string value) => int.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture);

    private static double ParseFinite(string value)
    {
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) || !double.IsFinite(parsed))
        {
            throw new InvalidDataException($"Expected a finite invariant-culture number; found '{value}'.");
        }

        return parsed;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidDataException(message);
        }
    }

    private static bool IsSha1(string? value) => value is { Length: 40 } && value.All(Uri.IsHexDigit);
    private static bool IsSha256(string? value) => value is { Length: 64 } && value.All(Uri.IsHexDigit);
    private static string Hash(byte[] value) => Convert.ToHexString(SHA256.HashData(value)).ToLowerInvariant();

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

    private sealed record FixtureSpec(string Id, int N, string SourcePath, string SourceBlob, string SourceType, string FormulaReference);
    private sealed record Coefficient(Complex Tensor, Complex Direct);
    private sealed record OutputSamples(FixtureSpec Fixture, string OutputId, string Method, string Target, string TargetRepresentation, Complex[] Values);
    private sealed record CsvSchema(string Name, int Rows, string Header);
    private sealed record Table(string Name, string[] Header, List<string[]> Rows);
    private sealed record ValidationExpectation(string CheckId, string SubjectType, string SubjectId, double Expected, double Observed, double AbsoluteError, double Tolerance, string Unit);
}
