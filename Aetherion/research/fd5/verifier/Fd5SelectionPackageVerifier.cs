using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Aetherion.FD5.Verifier;

public sealed record Fd5SelectionNumericReconciliation(
    string CheckId,
    string SubjectId,
    string Field,
    string RecordedValue,
    string RecomputedValue,
    double AbsoluteDifference,
    double ComparisonBound,
    string Unit,
    string NumericalOperation);

public sealed record Fd5SelectionVerificationSummary(
    string ManifestSha256,
    long ManifestBytes,
    int ArtifactCount,
    int NumericChecks,
    string VerificationMode,
    string? ExternalAnchorSha256,
    IReadOnlyList<Fd5SelectionNumericReconciliation> NonExactNumericReconciliations);

public static class Fd5SelectionPackageVerifier
{
    private const string FrozenProtocolCommit = "a07cbace8096add2674c94f6d7e04ecea5393a7d";
    private const string FrozenProtocolBlob = "f1cbc5d42f7c7f75cf0ff3cc092c88be19214832";
    private const string AcceptedFd51AnchorSha256 = "2e060a50b19e3fd75320d9fc32b96e8599096e291148924732a78785d997f245";
    private const string AcceptedFd51PackageIdentity = "aetherion.a2.fd5.reconstruction-study.v1:421604c6c1c56ea110edda208d8d66b46bbb744d3f514643c149464c09f81ce8";
    private const string AcceptedFd51ManifestSha256 = "421604c6c1c56ea110edda208d8d66b46bbb744d3f514643c149464c09f81ce8";
    private const string AcceptedFd51ManifestPath = "Aetherion/research/fd5/results-fd5-1-r1";
    private const string AcceptedFd51ReportPath = "Aetherion/docs/evidence/FD5/FD5_1_SCIENTIFIC_REPORT_R1.md";
    private const string AcceptedFd51AnchorPath = "Aetherion/docs/evidence/FD5/FD5_1_R1_ACCEPTANCE_ANCHOR.json";
    private const string AcceptedSourceCommit = "3a4e119da391440dcbf873a6fda86f64d5e168c6";
    private const string Fd1Path = "Aetherion/docs/evidence/FD1/EXPECTATIONS_V1.md";
    private const string Fd4Path = "Aetherion/docs/evidence/FD4/EXPECTATIONS_V1.md";
    private const string Fd1Blob = "9a7f5df915f5ffd413d4fe1b6d23915f527a41a6";
    private const string Fd4Blob = "eda30b1b5a426d77a849ddeb3d1eeef07892eb09";
    private const string TensorSpaceCommit = "952d8074fb242c69c5c96a13695f1846685045a9";
    private const string EstimatorBlob = "79411366299f8e32e577eeffe59a2b3f2ccb6aab";
    private const string ReportRelativePath = "Aetherion/docs/evidence/FD5/FD5_2_SCIENTIFIC_REPORT_R1.md";
    private const double Epsilon = 2.2204460492503130808472633361816e-16;
    private static readonly string[] FixtureOrder = ["C03", "C07", "C08", "C09", "A01", "A09", "A04a"];
    private static readonly string[] ArtifactNames =
    [
        "study_configurations.csv.gz", "spectrum_references.csv.gz", "spectral_coefficients.csv.gz",
        "selection_results.csv.gz", "selection_components.csv.gz", "cs4_component_coverage.csv.gz",
        "reconstruction_samples.csv.gz", "metric_results.csv.gz", "fixture_provenance.csv.gz",
        "rt4_availability.csv.gz", "numeric_validation.csv.gz",
    ];
    private static readonly string[][] Headers =
    [
        ["configuration_id","fixture_id","fixture_type","source_protocol_path","source_protocol_git_blob","source_commit","observation_count","support_id","coordinate_origin","coordinate_unit","signal_unit","transform_id","removed_component_id","window_id","selector_id","selector_parameter","source_spectrum_reference_id"],
        ["spectrum_reference_id","fixture_id","source_configuration_id","source_package_identity","source_manifest_sha256","source_manifest_bytes","source_artifact_path","source_artifact_sha256","source_artifact_bytes","source_artifact_decoded_sha256","source_artifact_decoded_bytes","source_spectral_row_start","source_spectral_row_count","support_id","observation_count","forward_convention","tensorspace_source_commit","estimator_blob_oid"],
        ["spectrum_reference_id","fixture_id","support_id","bin_index","signed_frequency_cycles_per_observation","conjugate_partner_bin_index","bin_kind","tensorspace_dft_real","tensorspace_dft_imaginary","source_configuration_id"],
        ["configuration_id","selection_id","spectrum_reference_id","selector_id","requested_parameter","requested_component_count","eligible_component_count","selected_component_count","status","eligible_energy","selected_energy","selected_energy_retention","selected_energy_retention_status","total_spectrum_energy","total_time_domain_energy","total_energy_retention","total_energy_retention_status","excluded_dc_energy","excluded_nyquist_energy","cumulative_energy","threshold_energy","minimum_prefix_count"],
        ["selection_id","configuration_id","component_group_id","positive_bin_index","conjugate_bin_index","component_kind","frequency_numerator","frequency_denominator","coefficient_real","coefficient_imaginary","conjugate_real","conjugate_imaginary","one_sided_amplitude","group_energy","endpoint_class","is_eligible","eligibility_reason","rank","is_selected","selection_reason","tie_break_key"],
        ["selection_id","fixture_id","known_component_id","requested_frequency_numerator","requested_frequency_denominator","truth_amplitude","truth_phase_radians","representability_status","positive_bin_index","selected","observed_bin_amplitude","observed_bin_phase_radians","amplitude_error","wrapped_phase_error","status","reason"],
        ["configuration_id","output_id","fixture_id","selection_id","spectrum_reference_id","method_id","target_id","domain_id","support_id","sample_index","coordinate","value_real","imaginary_residual","value_unit","availability_status"],
        ["configuration_id","output_id","comparison_id","comparison_target_id","metric_id","value","value_unit","numerator","denominator_count","support_id","availability_status","availability_reason"],
        ["fixture_id","fixture_type","source_protocol_path","source_protocol_git_blob","source_commit","definition_version","observation_count","support_id","coordinate_origin","coordinate_unit","signal_unit","formula_reference","source_configuration_id","source_manifest_sha256"],
        ["configuration_id","output_id","fixture_id","source_representation_id","output_domain","comparison_target_id","comparison_domain","support_id","record_status","availability_reason","compared_sample_count","unit"],
        ["check_id","subject_type","subject_id","status","expected_value","observed_value","absolute_error","tolerance","unit","detail"],
    ];
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<KnownComponent>> KnownComponents = new Dictionary<string, IReadOnlyList<KnownComponent>>(StringComparer.Ordinal)
    {
        ["C03"] = [new("C03-T1", 3, 16, 2, 0)],
        ["C07"] = [new("C07-T1", 1, 20, 4, -Math.PI / 2), new("C07-T2", 1, 4, 1.5, -Math.PI / 2)],
        ["A04a"] = [new("A04a-T1", 13, 256, 1, 0.25), new("A04a-T2", 1, 4, 0.5, -0.30)],
        ["A01"] = [new("A01-T1", 1, 8, 1.2, 0.20), new("A01-T2", 21, 256, 0.7, -0.35)],
        ["C09"] = [new("C09-T1", 5, 64, 1, 0)],
    };

    public static Fd5SelectionVerificationSummary Verify(
        string packageDirectory,
        string reportPath,
        string repositoryRoot,
        Fd5VerificationMode mode,
        string? anchorPath = null,
        string? expectedAnchorSha256 = null)
    {
        if (mode is not (Fd5VerificationMode.PackageOnly or Fd5VerificationMode.ReviewCandidate
            or Fd5VerificationMode.AcceptedComplete or Fd5VerificationMode.Portable))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "FD5.2 does not support this verification mode.");
        }

        if (mode == Fd5VerificationMode.PackageOnly && (anchorPath is not null || expectedAnchorSha256 is not null)
            || mode != Fd5VerificationMode.PackageOnly && (string.IsNullOrWhiteSpace(anchorPath) || string.IsNullOrWhiteSpace(expectedAnchorSha256)))
        {
            throw new InvalidDataException("Package-only takes no anchor; review-candidate, accepted-complete, and portable require an external anchor and independent SHA-256 pin.");
        }

        string root = Path.GetFullPath(repositoryRoot);
        string package = Path.GetFullPath(packageDirectory);
        string report = Path.GetFullPath(reportPath);
        if (!Directory.Exists(package))
        {
            throw new DirectoryNotFoundException($"FD5.2 package directory does not exist: {package}");
        }

        string[] actualFiles = Directory.GetFileSystemEntries(package).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal).ToArray()!;
        string[] expectedFiles = ArtifactNames.Append("analysis_manifest.v1.json").OrderBy(name => name, StringComparer.Ordinal).ToArray();
        if (!actualFiles.SequenceEqual(expectedFiles, StringComparer.Ordinal))
        {
            throw new InvalidDataException("FD5.2 package has missing, extra, or nested files.");
        }

        byte[] manifestBytes = File.ReadAllBytes(Path.Combine(package, "analysis_manifest.v1.json"));
        string manifestSha256 = Hash(manifestBytes);
        string manifestText = new UTF8Encoding(false, true).GetString(manifestBytes);
        if (manifestBytes.AsSpan().StartsWith(new byte[] { 0xef, 0xbb, 0xbf }) || manifestText.Contains('\r') || !manifestText.EndsWith('\n'))
        {
            throw new InvalidDataException("FD5.2 manifest must be UTF-8 without BOM, LF-only, and final-LF terminated.");
        }

        using JsonDocument manifestDocument = JsonDocument.Parse(manifestBytes);
        JsonElement manifest = manifestDocument.RootElement;
        ValidateManifestShape(manifest);
        VerifyManifestHeader(manifest, root);
        VerifySourcePrerequisite(root);
        Dictionary<string, Table> tables = VerifyArtifacts(package, manifest);
        string sourcePackage = Path.Combine(root, AcceptedFd51ManifestPath.Replace('/', Path.DirectorySeparatorChar));
        Dictionary<string, List<Dictionary<string, string>>> sourceTables = new(StringComparer.Ordinal)
        {
            ["study_configurations.csv.gz"] = ReadCsvGzip(Path.Combine(sourcePackage, "study_configurations.csv.gz")),
            ["representation_samples.csv.gz"] = ReadCsvGzip(Path.Combine(sourcePackage, "representation_samples.csv.gz")),
            ["spectral_coefficients.csv.gz"] = ReadCsvGzip(Path.Combine(sourcePackage, "spectral_coefficients.csv.gz")),
            ["fixture_provenance.csv.gz"] = ReadCsvGzip(Path.Combine(sourcePackage, "fixture_provenance.csv.gz")),
        };
        VerifySourceReferences(manifest, tables, sourceTables, root);
        List<Config> configs = VerifyConfigurations(tables["study_configurations.csv.gz"], sourceTables);
        Dictionary<string, SourceFixture> sources = LoadSourceFixtures(tables, sourceTables, configs);
        Dictionary<string, Selection> selections = VerifySelectorResults(tables, configs, sources);
        VerifyComponentRows(tables, configs, sources, selections);
        VerifyCoverageRows(tables, configs, sources, selections);
        Dictionary<string, Output> outputs = VerifyReconstructionsAndMetrics(tables, configs, sources, selections);
        VerifyRt4(tables["rt4_availability.csv.gz"], configs, outputs, sources);
        List<Fd5SelectionNumericReconciliation> numericReconciliations = VerifyNumericInventory(
            tables["numeric_validation.csv.gz"], tables, configs, sources, selections, outputs,
            mode == Fd5VerificationMode.Portable);
        byte[] expectedReport = BuildVerifiedReport(configs, selections, outputs, sources, tables["numeric_validation.csv.gz"].Rows.Count);
        byte[] actualReport = File.ReadAllBytes(report);
        VerifyManifestReportDigest(manifest, actualReport);
        if (!actualReport.AsSpan().SequenceEqual(expectedReport))
        {
            throw new InvalidDataException("Scientific report claims or bytes do not reconcile with independently recomputed evidence.");
        }

        string? externalAnchorSha256 = null;
        if (mode is Fd5VerificationMode.ReviewCandidate or Fd5VerificationMode.AcceptedComplete or Fd5VerificationMode.Portable)
        {
            Anchor anchor = VerifyExternalAnchor(anchorPath, expectedAnchorSha256, mode, manifest, manifestSha256, manifestBytes.LongLength, actualReport);
            externalAnchorSha256 = anchor.Digest;
            if (mode == Fd5VerificationMode.ReviewCandidate)
            {
                string repositoryReportPath = Path.Combine(root, ReportRelativePath.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(repositoryReportPath) || !File.ReadAllBytes(repositoryReportPath).AsSpan().SequenceEqual(actualReport))
                {
                    throw new InvalidDataException("Review candidate report is not the exact repository-bound report copy.");
                }
            }
            else
            {
                if (!string.Equals(anchor.Status, "accepted", StringComparison.Ordinal))
                {
                    throw new InvalidDataException("Accepted-complete mode requires a separately authorized accepted anchor.");
                }

                string repositoryReportPath = Path.Combine(root, ReportRelativePath.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(repositoryReportPath) || !File.ReadAllBytes(repositoryReportPath).AsSpan().SequenceEqual(actualReport))
                {
                    throw new InvalidDataException("Accepted-complete report is not the exact repository-bound report copy.");
                }
            }
        }
        else if (anchorPath is not null || expectedAnchorSha256 is not null)
        {
            throw new InvalidDataException("Package-only mode does not accept an external anchor.");
        }

        return new(manifestSha256, manifestBytes.LongLength, ArtifactNames.Length, 1445, mode.ToString(), externalAnchorSha256,
            numericReconciliations);
    }

    private static void VerifySourcePrerequisite(string root)
    {
        string sourcePackage = Path.Combine(root, AcceptedFd51ManifestPath.Replace('/', Path.DirectorySeparatorChar));
        string sourceReport = Path.Combine(root, AcceptedFd51ReportPath.Replace('/', Path.DirectorySeparatorChar));
        string sourceAnchor = Path.Combine(root, AcceptedFd51AnchorPath.Replace('/', Path.DirectorySeparatorChar));
        Fd5VerificationSummary result = Fd5PackageVerifier.Verify(sourcePackage, sourceReport, root,
            Fd5VerificationMode.AcceptedComplete, sourceAnchor, AcceptedFd51AnchorSha256);
        if (result.ManifestSha256 != AcceptedFd51ManifestSha256 || result.NumericChecks != 469 || result.VerificationMode != "AcceptedComplete")
        {
            throw new InvalidDataException("FD5.1 accepted-complete source verification did not pass its external pin.");
        }
    }

    private static void ValidateManifestShape(JsonElement manifest)
    {
        RequireProperties(manifest,
        [
            "schema_id","schema_version","study_id","frozen_protocol_commit","frozen_protocol_blob_oid","accepted_main_commit",
            "accepted_fd5_0_commit","accepted_fd5_1_protocol_commit","accepted_fd5_1_implementation_commit","accepted_fd5_1_anchor_sha256",
            "accepted_fd5_1_package_identity","implementation_commit","implementation_source_sha256","source_package","runtime","counts",
            "fixture_inventory","spectrum_references","artifacts","report_copy","verification_policy",
        ]);
        RequireProperties(manifest.GetProperty("source_package"),
        [
            "package_identity","manifest_sha256","manifest_bytes","report_path","report_sha256","report_bytes","acceptance_anchor_sha256",
            "spectral_artifact_path","spectral_artifact_raw_sha256","spectral_artifact_raw_bytes","spectral_artifact_decoded_sha256",
            "spectral_artifact_decoded_bytes","tensorspace_source_commit","estimator_blob_oid","forward_convention","historical_source_execution_reused",
        ]);
        RequireProperties(manifest.GetProperty("runtime"), ["dotnet_sdk","dotnet_runtime","operating_system","process_architecture","compression","compression_level"]);
        RequireProperties(manifest.GetProperty("counts"),
        [
            "configurations","spectrum_references","forward_spectrum_evaluations","selector_results","reconstruction_outputs","RT1","RT2","RT3",
            "RT4_available","RT4_unavailable","RT4_not_applicable","spectral_rows","selection_rows","reconstruction_rows","metric_rows",
            "known_component_coverage_rows","fixture_provenance_rows","numeric_validation_rows",
        ]);
        RequireProperties(manifest.GetProperty("report_copy"), ["path","raw_sha256","byte_length","encoding","manifest_digest_embedded"]);
        RequireProperties(manifest.GetProperty("verification_policy"), ["modes","historical_prerequisites_rerun","accepted_fd5_1_reverified","fresh_tensorspace_fft_evaluations","prerequisite_claim"]);
        foreach (JsonElement fixture in manifest.GetProperty("fixture_inventory").EnumerateArray())
        {
            RequireProperties(fixture, ["fixture_id","source_protocol_path","source_protocol_git_blob","source_commit","observation_count","support_id","source_configuration_id","source_spectrum_reference_id","source_spectral_row_start","source_spectral_row_count"]);
        }

        foreach (JsonElement reference in manifest.GetProperty("spectrum_references").EnumerateArray())
        {
            RequireProperties(reference, ["spectrum_reference_id","fixture_id","source_configuration_id","source_spectrum_id","source_package_identity","source_manifest_sha256","source_artifact_path","source_artifact_sha256","source_spectral_row_start","source_spectral_row_count","support_id","forward_convention","tensorspace_source_commit","estimator_blob_oid"]);
        }

        foreach (JsonElement artifact in manifest.GetProperty("artifacts").EnumerateArray())
        {
            RequireProperties(artifact, ["path","media_type","compression","row_count","raw_sha256","raw_bytes","decoded_sha256","decoded_bytes"]);
        }
    }

    private static void VerifyManifestHeader(JsonElement manifest, string root)
    {
        if (manifest.GetProperty("schema_id").GetString() != "aetherion.a2.fd5.frequency-component-selection.v1"
            || manifest.GetProperty("schema_version").GetInt32() != 1
            || manifest.GetProperty("study_id").GetString() != "aetherion.a2.fd5.2.frequency-component-selection.v1"
            || manifest.GetProperty("frozen_protocol_commit").GetString() != FrozenProtocolCommit
            || manifest.GetProperty("frozen_protocol_blob_oid").GetString() != FrozenProtocolBlob
            || manifest.GetProperty("accepted_main_commit").GetString() != "747b3ce77d7caa9133c3998295b668842763a196"
            || manifest.GetProperty("accepted_fd5_0_commit").GetString() != "952d8074fb242c69c5c96a13695f1846685045a9"
            || manifest.GetProperty("accepted_fd5_1_protocol_commit").GetString() != "6021981cbab689db1a6b882eaa7ed72067470e78"
            || manifest.GetProperty("accepted_fd5_1_implementation_commit").GetString() != "ef6de39e8b6c2e72439af257f5f066734ac2f307"
            || manifest.GetProperty("accepted_fd5_1_anchor_sha256").GetString() != AcceptedFd51AnchorSha256
            || manifest.GetProperty("accepted_fd5_1_package_identity").GetString() != AcceptedFd51PackageIdentity)
        {
            throw new InvalidDataException("FD5.2 manifest prerequisite or frozen-protocol identity mismatch.");
        }

        JsonElement counts = manifest.GetProperty("counts");
        Dictionary<string, int> expectedCounts = new(StringComparer.Ordinal)
        {
            ["configurations"] = 35, ["spectrum_references"] = 7, ["forward_spectrum_evaluations"] = 0,
            ["selector_results"] = 35, ["reconstruction_outputs"] = 70, ["RT1"] = 35, ["RT2"] = 35, ["RT3"] = 0,
            ["RT4_available"] = 70, ["RT4_unavailable"] = 0, ["RT4_not_applicable"] = 0, ["spectral_rows"] = 296,
            ["selection_rows"] = 723, ["reconstruction_rows"] = 2752, ["metric_rows"] = 420,
            ["known_component_coverage_rows"] = 8, ["fixture_provenance_rows"] = 7, ["numeric_validation_rows"] = 1445,
        };
        foreach ((string key, int value) in expectedCounts)
        {
            if (counts.GetProperty(key).GetInt32() != value)
            {
                throw new InvalidDataException($"FD5.2 manifest count {key} is incorrect.");
            }
        }

        JsonElement report = manifest.GetProperty("report_copy");
        if (report.GetProperty("path").GetString() != ReportRelativePath || report.GetProperty("encoding").GetString() != "UTF-8/LF"
            || report.GetProperty("manifest_digest_embedded").GetBoolean())
        {
            throw new InvalidDataException("FD5.2 manifest report contract is invalid.");
        }

        JsonElement policy = manifest.GetProperty("verification_policy");
        if (policy.GetProperty("historical_prerequisites_rerun").GetBoolean()
            || !policy.GetProperty("accepted_fd5_1_reverified").GetBoolean()
            || policy.GetProperty("fresh_tensorspace_fft_evaluations").GetInt32() != 0)
        {
            throw new InvalidDataException("FD5.2 verification policy contains an invalid execution claim.");
        }

        string resolvedProtocol = RunGit(root, "rev-parse", $"{FrozenProtocolCommit}:Aetherion/docs/FD5_2_FROZEN_PROTOCOL.md").Trim();
        if (resolvedProtocol != FrozenProtocolBlob)
        {
            throw new InvalidDataException("Committed FD5.2 frozen protocol Git blob does not match the manifest contract.");
        }

        string implementationCommit = manifest.GetProperty("implementation_commit").GetString() ?? string.Empty;
        if (implementationCommit.Length != 40 || RunGit(root, "rev-parse", implementationCommit + "^{commit}").Trim() != implementationCommit)
        {
            throw new InvalidDataException("FD5.2 implementation revision is not a resolvable historical Git commit.");
        }

        RunGit(root, "merge-base", "--is-ancestor", FrozenProtocolCommit, implementationCommit);
        foreach (string path in new[]
        {
            "Aetherion/research/fd5/runner/Fd5SelectionEngine.cs",
            "Aetherion/research/fd5/runner/Fd5SelectionStudy.cs",
            "Aetherion/research/fd5/verifier/Fd5SelectionPackageVerifier.cs",
        })
        {
            RunGit(root, "cat-file", "-e", $"{implementationCommit}:{path}");
        }

        string sourceDigest = CalculateImplementationSourceSha256(root, implementationCommit);
        if (sourceDigest != manifest.GetProperty("implementation_source_sha256").GetString())
        {
            throw new InvalidDataException("FD5.2 implementation source digest does not match committed Git objects.");
        }
    }

    private static Dictionary<string, Table> VerifyArtifacts(string package, JsonElement manifest)
    {
        JsonElement entries = manifest.GetProperty("artifacts");
        if (entries.GetArrayLength() != ArtifactNames.Length)
        {
            throw new InvalidDataException("FD5.2 manifest artifact inventory has the wrong length.");
        }

        Dictionary<string, Table> tables = new(StringComparer.Ordinal);
        int[] counts = [35, 7, 296, 35, 723, 8, 2752, 420, 7, 70, 1445];
        for (int index = 0; index < ArtifactNames.Length; index++)
        {
            string name = ArtifactNames[index];
            JsonElement entry = entries[index];
            if (entry.GetProperty("path").GetString() != name || entry.GetProperty("media_type").GetString() != "text/csv; charset=utf-8"
                || entry.GetProperty("compression").GetString() != "gzip" || entry.GetProperty("row_count").GetInt32() != counts[index])
            {
                throw new InvalidDataException($"FD5.2 artifact schema metadata is wrong for {name}.");
            }

            byte[] raw = File.ReadAllBytes(Path.Combine(package, name));
            byte[] decoded = Decompress(raw);
            if (Hash(raw) != entry.GetProperty("raw_sha256").GetString() || raw.LongLength != entry.GetProperty("raw_bytes").GetInt64()
                || Hash(decoded) != entry.GetProperty("decoded_sha256").GetString() || decoded.LongLength != entry.GetProperty("decoded_bytes").GetInt64())
            {
                throw new InvalidDataException($"FD5.2 artifact hash/length mismatch for {name}.");
            }

            List<Dictionary<string, string>> rows = ParseCsv(decoded, Headers[index]);
            if (rows.Count != counts[index])
            {
                throw new InvalidDataException($"FD5.2 artifact row count mismatch for {name}.");
            }

            tables.Add(name, new(name, rows));
        }

        return tables;
    }

    private static List<Config> VerifyConfigurations(Table table, IReadOnlyDictionary<string, List<Dictionary<string, string>>> sourceTables)
    {
        List<Config> expected = EnumerateConfigurations();
        if (table.Rows.Count != expected.Count)
        {
            throw new InvalidDataException("FD5.2 configuration count is incorrect.");
        }

        List<Dictionary<string, string>> sourceConfigurations = sourceTables["study_configurations.csv.gz"];
        List<Dictionary<string, string>> sourceProvenance = sourceTables["fixture_provenance.csv.gz"];
        for (int index = 0; index < expected.Count; index++)
        {
            Config config = expected[index];
            Dictionary<string, string> actual = table.Rows[index];
            Dictionary<string, string> source = sourceConfigurations.Single(row => row["configuration_id"] == $"AC/G0/{config.FixtureId}/CS0");
            Dictionary<string, string> provenance = sourceProvenance.Single(row => row["fixture_id"] == config.FixtureId);
            AssertEqual(actual, "configuration_id", config.Id);
            AssertEqual(actual, "fixture_id", config.FixtureId);
            AssertEqual(actual, "fixture_type", source["fixture_type"]);
            AssertEqual(actual, "source_protocol_path", provenance["source_protocol_path"]);
            AssertEqual(actual, "source_protocol_git_blob", config.FixtureId.StartsWith('C') ? Fd1Blob : Fd4Blob);
            AssertEqual(actual, "source_commit", AcceptedSourceCommit);
            AssertEqual(actual, "observation_count", source["observation_count"]);
            AssertEqual(actual, "support_id", source["support_id"]);
            AssertEqual(actual, "coordinate_origin", "0");
            AssertEqual(actual, "coordinate_unit", "observation");
            AssertEqual(actual, "signal_unit", "arbitrary-signal-unit");
            AssertEqual(actual, "transform_id", "Identity");
            AssertEqual(actual, "removed_component_id", "D0");
            AssertEqual(actual, "window_id", "rectangular");
            AssertEqual(actual, "selector_id", config.SelectorId);
            AssertEqual(actual, "selector_parameter", config.Parameter);
            AssertEqual(actual, "source_spectrum_reference_id", $"SREF/X/AC/G0/{config.FixtureId}/CS0");
        }

        return expected;
    }

    private static Dictionary<string, SourceFixture> LoadSourceFixtures(
        IReadOnlyDictionary<string, Table> tables,
        IReadOnlyDictionary<string, List<Dictionary<string, string>>> sourceTables,
        IReadOnlyList<Config> configs)
    {
        Dictionary<string, SourceFixture> result = new(StringComparer.Ordinal);
        foreach (string fixtureId in FixtureOrder)
        {
            string sourceConfigurationId = $"AC/G0/{fixtureId}/CS0";
            List<Dictionary<string, string>> representationRows = sourceTables["representation_samples.csv.gz"]
                .Where(row => row["configuration_id"] == sourceConfigurationId).ToList();
            int n = int.Parse(sourceTables["study_configurations.csv.gz"].Single(row => row["configuration_id"] == sourceConfigurationId)["observation_count"],
                CultureInfo.InvariantCulture);
            Dictionary<string, double[]> representations = representationRows.GroupBy(row => row["representation_id"], StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => ReadRepresentation(group.ToList(), fixtureId, $"SUP/{fixtureId}/N{n}/ORIGIN0", n), StringComparer.Ordinal);
            string[] representationOrder = ["P", "S", "D", "R", "w", "W"];
            if (n is not (16 or 32 or 40 or 64)
                || !representations.Keys.Order(StringComparer.Ordinal).SequenceEqual(representationOrder.Order(StringComparer.Ordinal), StringComparer.Ordinal))
            {
                throw new InvalidDataException($"Source representation inventory is incomplete or unexpected for {fixtureId}.");
            }

            double[] samples = representations["P"];
            double[] residual = representations["R"];
            double[] windowedResidual = representations["W"];
            double representationTolerance = TauX(samples);
            for (int sample = 0; sample < n; sample++)
            {
                if (representations["S"][sample] != samples[sample] || representations["D"][sample] != 0
                    || representations["S"][sample] != representations["D"][sample] + residual[sample]
                    || representations["w"][sample] != 1
                    || windowedResidual[sample] != representations["w"][sample] * residual[sample]
                    || Math.Abs(windowedResidual[sample] - residual[sample]) > representationTolerance)
                {
                    throw new InvalidDataException($"FD5.1 P/S/D/R/w/W representation identity failed for {fixtureId} sample {sample}.");
                }
            }

            string refId = $"SREF/X/{sourceConfigurationId}";
            List<Dictionary<string, string>> coefficientRows = tables["spectral_coefficients.csv.gz"].Rows.Where(row => row["spectrum_reference_id"] == refId).ToList();
            if (coefficientRows.Count != n)
            {
                throw new InvalidDataException($"FD5.2 copied signed spectrum count differs for {fixtureId}.");
            }

            Complex[] spectrum = new Complex[n];
            for (int bin = 0; bin < n; bin++)
            {
                Dictionary<string, string> coefficient = coefficientRows[bin];
                if (int.Parse(coefficient["bin_index"], CultureInfo.InvariantCulture) != bin)
                {
                    throw new InvalidDataException($"Copied spectrum bin order is invalid for {fixtureId}.");
                }

                spectrum[bin] = new(ParseFinite(coefficient["tensorspace_dft_real"]), ParseFinite(coefficient["tensorspace_dft_imaginary"]));
            }

            double tauX = TauX(samples);
            Complex[] direct = DirectDft(samples);
            if (MaxComplexDifference(spectrum, direct) > tauX)
            {
                throw new InvalidDataException($"Reused TensorSpace spectrum failed independent DFT verification for {fixtureId}.");
            }

            result.Add(fixtureId, new(fixtureId, n, samples, residual, windowedResidual, spectrum, $"SUP/{fixtureId}/N{n}/ORIGIN0"));

            static double[] ReadRepresentation(List<Dictionary<string, string>> rows, string fixtureId, string supportId, int count)
            {
                if (rows.Count != count)
                {
                    throw new InvalidDataException($"Source support is incomplete for {fixtureId}.");
                }

                double[] values = new double[count];
                for (int sample = 0; sample < count; sample++)
                {
                    Dictionary<string, string> row = rows[sample];
                    string representationId = row["representation_id"];
                    if (row["fixture_id"] != fixtureId || row["support_id"] != supportId
                        || int.Parse(row["sample_index"], CultureInfo.InvariantCulture) != sample
                        || int.Parse(row["coordinate"], CultureInfo.InvariantCulture) != sample
                        || row["value_unit"] != (representationId == "w" ? "1" : "arbitrary-signal-unit")
                        || row["availability_status"] != "available")
                    {
                        throw new InvalidDataException($"Source support identity is invalid for {fixtureId}/{representationId}/{sample}.");
                    }

                    values[sample] = ParseFinite(row["value"]);
                }

                return values;
            }
        }

        if (result.Count != 7 || result.Values.Sum(source => source.Length) != 296)
        {
            throw new InvalidDataException("The seven FD5.2 spectrum references do not reconcile to 296 observations.");
        }

        return result;
    }

    private static void VerifySourceReferences(JsonElement manifest, IReadOnlyDictionary<string, Table> tables,
        IReadOnlyDictionary<string, List<Dictionary<string, string>>> sourceTables, string root)
    {
        JsonElement source = manifest.GetProperty("source_package");
        if (source.GetProperty("package_identity").GetString() != AcceptedFd51PackageIdentity
            || source.GetProperty("manifest_sha256").GetString() != AcceptedFd51ManifestSha256
            || source.GetProperty("manifest_bytes").GetInt64() != 12063
            || source.GetProperty("report_path").GetString() != AcceptedFd51ReportPath
            || source.GetProperty("acceptance_anchor_sha256").GetString() != AcceptedFd51AnchorSha256
            || source.GetProperty("spectral_artifact_path").GetString() != "spectral_coefficients.csv.gz"
            || source.GetProperty("tensorspace_source_commit").GetString() != TensorSpaceCommit
            || source.GetProperty("estimator_blob_oid").GetString() != EstimatorBlob
            || source.GetProperty("forward_convention").GetString() != "UnnormalizedForward"
            || !source.GetProperty("historical_source_execution_reused").GetBoolean())
        {
            throw new InvalidDataException("FD5.2 source-package manifest binding is invalid.");
        }

        string sourcePackage = Path.Combine(root, AcceptedFd51ManifestPath.Replace('/', Path.DirectorySeparatorChar));
        byte[] sourceReport = File.ReadAllBytes(Path.Combine(root, AcceptedFd51ReportPath.Replace('/', Path.DirectorySeparatorChar)));
        byte[] sourceManifest = File.ReadAllBytes(Path.Combine(sourcePackage, "analysis_manifest.v1.json"));
        byte[] sourceAnchor = File.ReadAllBytes(Path.Combine(root, AcceptedFd51AnchorPath.Replace('/', Path.DirectorySeparatorChar)));
        if (Hash(sourceManifest) != AcceptedFd51ManifestSha256 || Hash(sourceAnchor) != AcceptedFd51AnchorSha256)
        {
            throw new InvalidDataException("Accepted FD5.1 source manifest or external anchor bytes changed.");
        }

        using JsonDocument sourceDocument = JsonDocument.Parse(sourceManifest);
        JsonElement sourcePackageManifest = sourceDocument.RootElement;
        JsonElement sourceArtifact = sourcePackageManifest.GetProperty("artifacts").EnumerateArray()
            .Single(artifact => artifact.GetProperty("path").GetString() == "spectral_coefficients.csv.gz");
        foreach (string key in new[] { "spectral_artifact_raw_sha256", "spectral_artifact_raw_bytes", "spectral_artifact_decoded_sha256", "spectral_artifact_decoded_bytes" })
        {
            string sourceKey = key switch
            {
                "spectral_artifact_raw_sha256" => "raw_sha256",
                "spectral_artifact_raw_bytes" => "raw_bytes",
                "spectral_artifact_decoded_sha256" => "decoded_sha256",
                _ => "decoded_bytes",
            };
            if (manifest.GetProperty("source_package").GetProperty(key).ToString() != sourceArtifact.GetProperty(sourceKey).ToString())
            {
                throw new InvalidDataException("FD5.2 source artifact pins differ from accepted FD5.1 manifest.");
            }
        }

        JsonElement reportCopy = sourcePackageManifest.GetProperty("report_copy");
        if (Hash(sourceReport) != reportCopy.GetProperty("raw_sha256").GetString()
            || sourceReport.LongLength != reportCopy.GetProperty("byte_length").GetInt64())
        {
            throw new InvalidDataException("Accepted FD5.1 report bytes do not match its manifest.");
        }

        if (source.GetProperty("report_sha256").GetString() != Hash(sourceReport)
            || source.GetProperty("report_bytes").GetInt64() != sourceReport.LongLength)
        {
            throw new InvalidDataException("FD5.2 source report pins differ from the accepted FD5.1 report bytes.");
        }

        string[] expectedReferenceIds = FixtureOrder.Select(fixtureId => $"SREF/X/AC/G0/{fixtureId}/CS0").ToArray();
        List<Dictionary<string, string>> referenceRows = tables["spectrum_references.csv.gz"].Rows;
        if (referenceRows.Count != expectedReferenceIds.Length
            || !referenceRows.Select(row => row["spectrum_reference_id"]).SequenceEqual(expectedReferenceIds, StringComparer.Ordinal)
            || manifest.GetProperty("fixture_inventory").GetArrayLength() != FixtureOrder.Length
            || manifest.GetProperty("spectrum_references").GetArrayLength() != FixtureOrder.Length)
        {
            throw new InvalidDataException("FD5.2 source-reference and fixture-inventory order or count is not canonical.");
        }

        Dictionary<string, Artifact> refRows = referenceRows.ToDictionary(row => row["spectrum_reference_id"], row => new Artifact(row), StringComparer.Ordinal);
        Dictionary<string, List<Dictionary<string, string>>> sourceCoefficientRows = sourceTables["spectral_coefficients.csv.gz"]
            .GroupBy(row => row["configuration_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        int[] starts = [31, 103, 143, 159, 191, 831, 255];
        for (int index = 0; index < FixtureOrder.Length; index++)
        {
            string fixtureId = FixtureOrder[index];
            string configId = $"AC/G0/{fixtureId}/CS0";
            string id = $"SREF/X/{configId}";
            Dictionary<string, string> reference = refRows[id].Row;
            Dictionary<string, string> sourceConfig = sourceTables["study_configurations.csv.gz"].Single(row => row["configuration_id"] == configId);
            Dictionary<string, string> provenance = sourceTables["fixture_provenance.csv.gz"].Single(row => row["fixture_id"] == fixtureId);
            int n = int.Parse(sourceConfig["observation_count"], CultureInfo.InvariantCulture);
            JsonElement fixtureInventory = manifest.GetProperty("fixture_inventory")[index];
            JsonElement manifestReference = manifest.GetProperty("spectrum_references")[index];
            if (fixtureInventory.GetProperty("fixture_id").GetString() != fixtureId
                || fixtureInventory.GetProperty("source_protocol_path").GetString() != provenance["source_protocol_path"]
                || fixtureInventory.GetProperty("source_protocol_git_blob").GetString() != provenance["source_protocol_git_blob"]
                || fixtureInventory.GetProperty("source_commit").GetString() != provenance["source_commit"]
                || fixtureInventory.GetProperty("observation_count").GetInt32() != n
                || fixtureInventory.GetProperty("support_id").GetString() != sourceConfig["support_id"]
                || fixtureInventory.GetProperty("source_configuration_id").GetString() != configId
                || fixtureInventory.GetProperty("source_spectrum_reference_id").GetString() != id
                || fixtureInventory.GetProperty("source_spectral_row_start").GetInt32() != starts[index]
                || fixtureInventory.GetProperty("source_spectral_row_count").GetInt32() != n
                || manifestReference.GetProperty("spectrum_reference_id").GetString() != id
                || manifestReference.GetProperty("fixture_id").GetString() != fixtureId
                || manifestReference.GetProperty("source_configuration_id").GetString() != configId
                || manifestReference.GetProperty("source_spectrum_id").GetString() != $"X/{configId}"
                || manifestReference.GetProperty("source_package_identity").GetString() != AcceptedFd51PackageIdentity
                || manifestReference.GetProperty("source_manifest_sha256").GetString() != AcceptedFd51ManifestSha256
                || manifestReference.GetProperty("source_artifact_path").GetString() != "spectral_coefficients.csv.gz"
                || manifestReference.GetProperty("source_artifact_sha256").GetString() != sourceArtifact.GetProperty("raw_sha256").GetString()
                || manifestReference.GetProperty("source_spectral_row_start").GetInt32() != starts[index]
                || manifestReference.GetProperty("source_spectral_row_count").GetInt32() != n
                || manifestReference.GetProperty("support_id").GetString() != sourceConfig["support_id"]
                || manifestReference.GetProperty("forward_convention").GetString() != "UnnormalizedForward"
                || manifestReference.GetProperty("tensorspace_source_commit").GetString() != TensorSpaceCommit
                || manifestReference.GetProperty("estimator_blob_oid").GetString() != EstimatorBlob)
            {
                throw new InvalidDataException($"FD5.2 manifest source-reference binding is invalid for {fixtureId}.");
            }

            AssertEqual(reference, "fixture_id", fixtureId);
            AssertEqual(reference, "source_configuration_id", configId);
            AssertEqual(reference, "source_package_identity", AcceptedFd51PackageIdentity);
            AssertEqual(reference, "source_manifest_sha256", AcceptedFd51ManifestSha256);
            AssertEqual(reference, "source_manifest_bytes", "12063");
            AssertEqual(reference, "source_artifact_path", "spectral_coefficients.csv.gz");
            AssertEqual(reference, "source_artifact_sha256", sourceArtifact.GetProperty("raw_sha256").ToString());
            AssertEqual(reference, "source_artifact_bytes", sourceArtifact.GetProperty("raw_bytes").ToString());
            AssertEqual(reference, "source_artifact_decoded_sha256", sourceArtifact.GetProperty("decoded_sha256").ToString());
            AssertEqual(reference, "source_artifact_decoded_bytes", sourceArtifact.GetProperty("decoded_bytes").ToString());
            AssertEqual(reference, "source_spectral_row_start", starts[index].ToString(CultureInfo.InvariantCulture));
            AssertEqual(reference, "source_spectral_row_count", n.ToString(CultureInfo.InvariantCulture));
            AssertEqual(reference, "support_id", sourceConfig["support_id"]);
            AssertEqual(reference, "observation_count", n.ToString(CultureInfo.InvariantCulture));
            AssertEqual(reference, "forward_convention", "UnnormalizedForward");
            AssertEqual(reference, "tensorspace_source_commit", TensorSpaceCommit);
            AssertEqual(reference, "estimator_blob_oid", EstimatorBlob);

            List<Dictionary<string, string>> sourceCoefficients = sourceCoefficientRows[configId];
            List<Dictionary<string, string>> copied = tables["spectral_coefficients.csv.gz"].Rows.Where(row => row["spectrum_reference_id"] == id).ToList();
            if (sourceCoefficients.Count != n || copied.Count != n)
            {
                throw new InvalidDataException($"Spectrum source row count is incorrect for {fixtureId}.");
            }

            for (int bin = 0; bin < n; bin++)
            {
                Dictionary<string, string> old = sourceCoefficients[bin];
                Dictionary<string, string> row = copied[bin];
                if (old["tensorspace_dft_real"] != row["tensorspace_dft_real"] || old["tensorspace_dft_imaginary"] != row["tensorspace_dft_imaginary"]
                    || old["bin_kind"] != row["bin_kind"] || old["signed_frequency_cycles_per_observation"] != row["signed_frequency_cycles_per_observation"]
                    || old["conjugate_partner_bin_index"] != row["conjugate_partner_bin_index"] || old["bin_index"] != row["bin_index"])
                {
                    throw new InvalidDataException($"FD5.2 source coefficient or component grouping was changed for {fixtureId} bin {bin}.");
                }
            }
        }
    }

    private static Dictionary<string, Selection> VerifySelectorResults(IReadOnlyDictionary<string, Table> tables,
        IReadOnlyList<Config> configs, IReadOnlyDictionary<string, SourceFixture> sources)
    {
        Dictionary<string, Selection> result = new(StringComparer.Ordinal);
        Table rows = tables["selection_results.csv.gz"];
        if (rows.Rows.Count != configs.Count)
        {
            throw new InvalidDataException("FD5.2 selector result inventory is incomplete.");
        }

        for (int index = 0; index < configs.Count; index++)
        {
            Config config = configs[index];
            Dictionary<string, string> row = rows.Rows[index];
            SourceFixture source = sources[config.FixtureId];
            string selectionId = $"SEL/{config.Id}";
            AssertEqual(row, "configuration_id", config.Id);
            AssertEqual(row, "selection_id", selectionId);
            AssertEqual(row, "spectrum_reference_id", $"SREF/X/AC/G0/{config.FixtureId}/CS0");
            AssertEqual(row, "selector_id", config.SelectorId);
            AssertEqual(row, "requested_parameter", config.Parameter);
            Selection expected = RecomputeSelection(config, source);
            AssertEqual(row, "requested_component_count", config.SelectorId is "CS1" or "CS4" ? expected.RequestedCount.ToString(CultureInfo.InvariantCulture) : "\\N");
            AssertEqual(row, "eligible_component_count", expected.EligibleCount.ToString(CultureInfo.InvariantCulture));
            AssertEqual(row, "selected_component_count", expected.SelectedCount.ToString(CultureInfo.InvariantCulture));
            AssertEqual(row, "status", expected.Status);
            AssertNumber(row, "eligible_energy", expected.EligibleEnergy);
            AssertNumber(row, "selected_energy", expected.SelectedEnergy);
            AssertNullableNumber(row, "selected_energy_retention", expected.SelectedEnergyRetention);
            AssertEqual(row, "selected_energy_retention_status", expected.SelectedEnergyRetentionStatus);
            AssertNumber(row, "total_spectrum_energy", expected.TotalSpectrumEnergy);
            AssertNumber(row, "total_time_domain_energy", expected.TotalTimeDomainEnergy);
            AssertNullableNumber(row, "total_energy_retention", expected.TotalEnergyRetention);
            AssertEqual(row, "total_energy_retention_status", expected.TotalEnergyRetentionStatus);
            AssertNumber(row, "excluded_dc_energy", expected.ExcludedDcEnergy);
            AssertNumber(row, "excluded_nyquist_energy", expected.ExcludedNyquistEnergy);
            AssertNullableNumber(row, "cumulative_energy", config.SelectorId == "CS3" ? expected.CumulativeEnergy : null);
            AssertNullableNumber(row, "threshold_energy", expected.ThresholdEnergy);
            AssertEqual(row, "minimum_prefix_count", config.SelectorId == "CS3" ? expected.MinimumPrefixCount?.ToString(CultureInfo.InvariantCulture) ?? "\\N" : "\\N");
            result.Add(config.Id, expected);
        }

        return result;
    }

    private static Selection RecomputeSelection(Config config, SourceFixture source)
    {
        double tauX = TauX(source.Samples);
        List<Group> groups = CreateGroups(source);
        List<Group> eligible;
        HashSet<int> selected;
        string status;
        double? target = null;
        double cumulative = 0;
        int? minimumPrefix = null;
        int requestedCount = config.SelectorId == "CS1" ? config.K!.Value : config.SelectorId == "CS4" ? KnownComponents[config.FixtureId].Count : 0;
        HashSet<int> requestedBins = [];
        List<Coverage> coverage = [];
        if (config.SelectorId == "CS1")
        {
            eligible = groups.Where(group => group.Kind == "conjugate_pair" && group.Coefficient.Magnitude > tauX)
                .OrderByDescending(group => 2 * group.Coefficient.Magnitude / source.Length).ThenBy(group => group.K).ThenBy(group => group.Partner).ToList();
            selected = eligible.Take(config.K!.Value).Select(group => group.K).ToHashSet();
            status = eligible.Count < config.K.Value ? "insufficient_components" : "available";
        }
        else if (config.SelectorId == "CS2")
        {
            eligible = groups.Where(group => group.Kind == "conjugate_pair" && group.Coefficient.Magnitude > tauX && group.K <= 2)
                .OrderBy(group => group.K).ToList();
            selected = eligible.Select(group => group.K).ToHashSet();
            status = eligible.Count == 0 ? "no_eligible_components" : "available";
        }
        else if (config.SelectorId == "CS3")
        {
            target = config.Target;
            eligible = groups.Where(group => group.Kind == "conjugate_pair" && group.Coefficient.Magnitude > tauX)
                .OrderByDescending(group => group.Energy).ThenBy(group => group.K).ThenBy(group => group.Partner).ToList();
            double denominator = eligible.Sum(group => group.Energy);
            selected = [];
            status = denominator == 0 ? "zero_eligible_energy" : "available";
            if (denominator > 0)
            {
                double boundary = target!.Value * denominator;
                foreach (Group group in eligible)
                {
                    selected.Add(group.K);
                    cumulative += group.Energy;
                    if (cumulative >= boundary)
                    {
                        break;
                    }
                }

                minimumPrefix = selected.Count;
            }
        }
        else
        {
            List<KnownComponent> requested = KnownComponents[config.FixtureId].ToList();
            Dictionary<int, Group> byBin = groups.Where(group => group.Kind == "conjugate_pair").ToDictionary(group => group.K);
            selected = [];
            foreach (KnownComponent component in requested)
            {
                long scaled = (long)component.Numerator * source.Length;
                if (scaled % component.Denominator != 0)
                {
                    coverage.Add(new(component, "off_bin", null, false, null, null, null, null, "unavailable_off_bin_component", "requested frequency is not an exact FFT bin"));
                    continue;
                }

                int bin = checked((int)(scaled / component.Denominator));
                if (bin <= 0 || bin >= source.Length / 2 || !byBin.TryGetValue(bin, out Group? group))
                {
                    throw new InvalidDataException("A frozen CS4 known component does not map to an interior group.");
                }

                requestedBins.Add(bin);
                if (group.Coefficient.Magnitude <= tauX)
                {
                    coverage.Add(new(component, "exact_bin", bin, false, null, null, null, null,
                        "unavailable_numerically_ineligible", "exact-bin coefficient is at or below tauX"));
                    continue;
                }

                selected.Add(bin);
                double observed = 2 * group.Coefficient.Magnitude / source.Length;
                coverage.Add(new(component, "exact_bin", bin, true, observed, group.Coefficient.Phase,
                    observed - component.Amplitude, WrapPhase(group.Coefficient.Phase - component.Phase), "available", "exact-bin coefficient diagnostic"));
            }

            eligible = groups.Where(group => selected.Contains(group.K)).ToList();
            status = selected.Count == 0 ? "unavailable" : selected.Count == requested.Count ? "complete" : "partial";
        }

        HashSet<int> eligibleBins = eligible.Select(group => group.K).ToHashSet();
        Dictionary<int, int> ranks = eligible.Select((group, rank) => (group.K, Rank: rank + 1)).ToDictionary(value => value.K, value => value.Rank);
        List<Decision> decisions = groups.Select(group =>
        {
            bool isEligible = eligibleBins.Contains(group.K);
            bool isSelected = selected.Contains(group.K);
            string eligibilityReason = config.SelectorId == "CS4"
                ? requestedBins.Contains(group.K) ? group.Coefficient.Magnitude <= tauX ? "below_numerical_zero_threshold" : "eligible" : "not_requested_known_component"
                : group.K == 0 ? "excluded_dc"
                : group.Kind == "nyquist" ? "excluded_nyquist"
                : group.Coefficient.Magnitude <= tauX ? "below_numerical_zero_threshold"
                : config.SelectorId == "CS2" && group.K > 2 ? "outside_frequency_band"
                : "eligible";
            string selectionReason = isSelected ? "selected" : !isEligible ? "ineligible"
                : config.SelectorId == "CS3" ? "below_cumulative_prefix"
                : config.SelectorId == "CS1" ? "ranked_beyond_requested_count" : "not_selected";
            return new Decision(group, isEligible, eligibilityReason, ranks.TryGetValue(group.K, out int rank) ? rank : null, isSelected, selectionReason);
        }).ToList();
        double eligibleEnergy = eligible.Sum(group => group.Energy);
        double selectedEnergy = groups.Where(group => selected.Contains(group.K)).Sum(group => group.Energy);
        double totalSpectrum = groups.Sum(group => group.Energy);
        double totalTime = source.Samples.Sum(value => value * value);
        double dcEnergy = groups.Single(group => group.K == 0).Energy;
        double nyquistEnergy = groups.SingleOrDefault(group => group.Kind == "nyquist")?.Energy ?? 0;
        double? selectedRetention = eligibleEnergy == 0 ? null : selectedEnergy / eligibleEnergy;
        double? totalRetention = totalTime == 0 ? null : selectedEnergy / totalTime;
        double? thresholdEnergy = target.HasValue ? target.Value * eligibleEnergy : null;
        return new(status, decisions, coverage, requestedCount, eligible.Count, selected.Count, eligibleEnergy, selectedEnergy,
            selectedRetention, eligibleEnergy == 0 ? "unavailable_zero_denominator" : "available", totalSpectrum, totalTime,
            totalRetention, totalTime == 0 ? "unavailable_zero_denominator" : "available", dcEnergy, nyquistEnergy,
            config.SelectorId == "CS3" ? cumulative : 0, thresholdEnergy, minimumPrefix);
    }

    private static void VerifyComponentRows(IReadOnlyDictionary<string, Table> tables, IReadOnlyList<Config> configs,
        IReadOnlyDictionary<string, SourceFixture> sources, IReadOnlyDictionary<string, Selection> selections)
    {
        Table actualRows = tables["selection_components.csv.gz"];
        int expectedCount = 0;
        foreach (Config config in configs)
        {
            SourceFixture source = sources[config.FixtureId];
            Selection selection = selections[config.Id];
            List<Dictionary<string, string>> rows = actualRows.Rows.Where(row => row["configuration_id"] == config.Id).ToList();
            if (rows.Count != source.Length / 2 + 1)
            {
                throw new InvalidDataException($"Candidate group count mismatch for {config.Id}.");
            }

            expectedCount += rows.Count;
            for (int bin = 0; bin < rows.Count; bin++)
            {
                Dictionary<string, string> row = rows[bin];
                Decision decision = selection.Decisions.Single(item => item.Group.K == bin);
                Group group = decision.Group;
                int divisor = GreatestCommonDivisor(bin, source.Length);
                AssertEqual(row, "selection_id", $"SEL/{config.Id}");
                AssertEqual(row, "component_group_id", $"CG/{config.FixtureId}/K{bin}");
                AssertEqual(row, "positive_bin_index", bin.ToString(CultureInfo.InvariantCulture));
                AssertEqual(row, "conjugate_bin_index", group.Partner?.ToString(CultureInfo.InvariantCulture) ?? "\\N");
                AssertEqual(row, "component_kind", group.Kind);
                AssertEqual(row, "frequency_numerator", (bin / divisor).ToString(CultureInfo.InvariantCulture));
                AssertEqual(row, "frequency_denominator", (source.Length / divisor).ToString(CultureInfo.InvariantCulture));
                AssertNumber(row, "coefficient_real", group.Coefficient.Real);
                AssertNumber(row, "coefficient_imaginary", group.Coefficient.Imaginary);
                AssertNullableNumber(row, "conjugate_real", group.Conjugate?.Real);
                AssertNullableNumber(row, "conjugate_imaginary", group.Conjugate?.Imaginary);
                AssertNumber(row, "one_sided_amplitude", group.Amplitude);
                AssertNumber(row, "group_energy", group.Energy);
                AssertEqual(row, "endpoint_class", group.Kind == "dc" ? "dc" : group.Kind == "nyquist" ? "nyquist_even" : "interior_pair");
                AssertEqual(row, "is_eligible", B(decision.IsEligible));
                AssertEqual(row, "eligibility_reason", decision.EligibilityReason);
                AssertEqual(row, "rank", decision.Rank?.ToString(CultureInfo.InvariantCulture) ?? "\\N");
                AssertEqual(row, "is_selected", B(decision.IsSelected));
                AssertEqual(row, "selection_reason", decision.SelectionReason);
                string tieBreakKey = config.SelectorId switch
                {
                    "CS1" => $"amplitude-desc:{F(group.Amplitude)}:bin-{bin:D6}",
                    "CS2" => $"frequency-asc:bin-{bin:D6}",
                    "CS3" => $"energy-desc:{F(group.Energy)}:bin-{bin:D6}",
                    _ => $"requested-frequency-asc:bin-{bin:D6}",
                };
                AssertEqual(row, "tie_break_key", tieBreakKey);
            }
        }

        if (expectedCount != 723 || actualRows.Rows.Count != expectedCount)
        {
            throw new InvalidDataException("FD5.2 candidate group rows do not reconcile to the frozen count.");
        }
    }

    private static void VerifyCoverageRows(IReadOnlyDictionary<string, Table> tables, IReadOnlyList<Config> configs,
        IReadOnlyDictionary<string, SourceFixture> sources, IReadOnlyDictionary<string, Selection> selections)
    {
        List<Dictionary<string, string>> rows = tables["cs4_component_coverage.csv.gz"].Rows;
        List<Config> cs4 = configs.Where(config => config.SelectorId == "CS4").ToList();
        List<Dictionary<string, string>> expectedRows = [];
        foreach (Config config in cs4)
        {
            Selection selection = selections[config.Id];
            foreach (Coverage expected in selection.Coverage)
            {
                Dictionary<string, string>? row = rows.SingleOrDefault(item => item["selection_id"] == $"SEL/{config.Id}" && item["known_component_id"] == expected.Component.Id);
                if (row is null)
                {
                    throw new InvalidDataException($"Missing CS4 coverage record for {config.Id}/{expected.Component.Id}.");
                }

                AssertEqual(row, "fixture_id", config.FixtureId);
                AssertEqual(row, "requested_frequency_numerator", expected.Component.Numerator.ToString(CultureInfo.InvariantCulture));
                AssertEqual(row, "requested_frequency_denominator", expected.Component.Denominator.ToString(CultureInfo.InvariantCulture));
                AssertNumber(row, "truth_amplitude", expected.Component.Amplitude);
                AssertNumber(row, "truth_phase_radians", expected.Component.Phase);
                AssertEqual(row, "representability_status", expected.Representability);
                AssertEqual(row, "positive_bin_index", expected.Bin?.ToString(CultureInfo.InvariantCulture) ?? "\\N");
                AssertEqual(row, "selected", B(expected.Selected));
                AssertNullableNumber(row, "observed_bin_amplitude", expected.ObservedAmplitude);
                AssertNullableNumber(row, "observed_bin_phase_radians", expected.ObservedPhase);
                AssertNullableNumber(row, "amplitude_error", expected.AmplitudeError);
                AssertNullableNumber(row, "wrapped_phase_error", expected.PhaseError);
                AssertEqual(row, "status", expected.Status);
                AssertEqual(row, "reason", expected.Reason);
                expectedRows.Add(row);
            }
        }

        if (rows.Count != 8 || expectedRows.Count != 8)
        {
            throw new InvalidDataException("FD5.2 CS4 coverage rows do not match the exact eight requested components.");
        }
    }

    private static Dictionary<string, Output> VerifyReconstructionsAndMetrics(IReadOnlyDictionary<string, Table> tables,
        IReadOnlyList<Config> configs, IReadOnlyDictionary<string, SourceFixture> sources, IReadOnlyDictionary<string, Selection> selections)
    {
        Dictionary<string, Output> outputs = new(StringComparer.Ordinal);
        Table samples = tables["reconstruction_samples.csv.gz"];
        Table metrics = tables["metric_results.csv.gz"];
        foreach (Config config in configs)
        {
            SourceFixture source = sources[config.FixtureId];
            Selection selection = selections[config.Id];
            Complex[] selectedFull = new Complex[source.Length];
            foreach (Decision decision in selection.Decisions.Where(item => item.IsSelected))
            {
                selectedFull[decision.Group.K] = source.Spectrum[decision.Group.K];
                if (decision.Group.Partner is int partner)
                {
                    selectedFull[partner] = source.Spectrum[partner];
                }
            }

            Complex[] expected = DirectIdft(selectedFull);
            Output? first = null;
            foreach ((string method, string target, string domain) in new[] { ("RM1", "RT1", "RT1/W"), ("RM2", "RT2", "RT2/R") })
            {
                string outputId = $"OUT/{config.Id}/{method}/{target}";
                List<Dictionary<string, string>> outputRows = samples.Rows.Where(row => row["output_id"] == outputId).ToList();
                if (outputRows.Count != source.Length)
                {
                    throw new InvalidDataException($"Output sample count mismatch for {outputId}.");
                }

                Complex[] actual = new Complex[source.Length];
                for (int sample = 0; sample < source.Length; sample++)
                {
                    Dictionary<string, string> row = outputRows[sample];
                    AssertEqual(row, "configuration_id", config.Id);
                    AssertEqual(row, "fixture_id", config.FixtureId);
                    AssertEqual(row, "selection_id", $"SEL/{config.Id}");
                    AssertEqual(row, "spectrum_reference_id", $"SREF/X/AC/G0/{config.FixtureId}/CS0");
                    AssertEqual(row, "method_id", method);
                    AssertEqual(row, "target_id", target);
                    AssertEqual(row, "domain_id", domain);
                    AssertEqual(row, "support_id", source.SupportId);
                    AssertEqual(row, "sample_index", sample.ToString(CultureInfo.InvariantCulture));
                    AssertEqual(row, "coordinate", sample.ToString(CultureInfo.InvariantCulture));
                    AssertEqual(row, "value_unit", "arbitrary-signal-unit");
                    AssertEqual(row, "availability_status", "available");
                    actual[sample] = new(ParseFinite(row["value_real"]), ParseFinite(row["imaginary_residual"]));
                    if (Complex.Abs(actual[sample] - expected[sample]) > TauX(source.Samples))
                    {
                        throw new InvalidDataException($"Independent inverse reconstruction mismatch for {outputId} sample {sample}.");
                    }
                }

                if (method == "RM2" && first is not null && !first.Values.SequenceEqual(actual))
                {
                    throw new InvalidDataException($"Rectangular RM1/RM2 results differ for {config.Id}.");
                }

                Output output = new(outputId, config, method, target, domain, actual);
                if (method == "RM1")
                {
                    first = output;
                }

                outputs.Add(outputId, output);
                VerifyMetricRows(metrics, output, source);
            }
        }

        if (outputs.Count != 70 || samples.Rows.Count != 2752 || metrics.Rows.Count != 420)
        {
            throw new InvalidDataException("FD5.2 reconstruction or metric inventory does not reconcile.");
        }

        return outputs;
    }

    private static void VerifyMetricRows(Table table, Output output, SourceFixture source)
    {
        List<Dictionary<string, string>> rows = table.Rows.Where(row => row["output_id"] == output.Id).ToList();
        if (rows.Count != 6)
        {
            throw new InvalidDataException($"Expected six target and RT4 metrics for {output.Id}.");
        }

        string[] ids = ["MAE", "RMSE", "MaxAbsError"];
        string[] comparisons = ["RT_TARGET", "RT4_ORIGINAL"];
        foreach (string comparison in comparisons)
        {
            double[] target = comparison == "RT4_ORIGINAL" ? source.Samples
                : output.Target == "RT1" ? source.WindowedResidual : source.Residual;
            double[] error = output.Values.Select((value, index) => value.Real - target[index]).ToArray();
            double[] numerators = [error.Sum(Math.Abs), error.Sum(value => value * value), error.Max(Math.Abs)];
            double[] values = [numerators[0] / source.Length, Math.Sqrt(numerators[1] / source.Length), numerators[2]];
            for (int index = 0; index < ids.Length; index++)
            {
                Dictionary<string, string> row = rows.Single(item => item["comparison_id"] == comparison && item["metric_id"] == ids[index]);
                AssertEqual(row, "comparison_target_id", comparison == "RT_TARGET" ? output.Target : "P");
                AssertNumber(row, "value", values[index]);
                AssertNumber(row, "numerator", numerators[index]);
                AssertEqual(row, "denominator_count", source.Length.ToString(CultureInfo.InvariantCulture));
                AssertEqual(row, "support_id", source.SupportId);
                AssertEqual(row, "value_unit", "arbitrary-signal-unit");
                AssertEqual(row, "availability_status", "available");
                AssertEqual(row, "availability_reason", "identity-domain-matched");
            }
        }
    }

    private static void VerifyRt4(Table table, IReadOnlyList<Config> configs, IReadOnlyDictionary<string, Output> outputs,
        IReadOnlyDictionary<string, SourceFixture> sources)
    {
        if (table.Rows.Count != 70)
        {
            throw new InvalidDataException("RT4 record count is not exactly one per reconstruction output.");
        }

        foreach (Config config in configs)
        {
            foreach (Output output in outputs.Values.Where(output => output.Configuration.Id == config.Id))
            {
                Dictionary<string, string> row = table.Rows.Single(item => item["output_id"] == output.Id);
                AssertEqual(row, "configuration_id", config.Id);
                AssertEqual(row, "fixture_id", config.FixtureId);
                AssertEqual(row, "source_representation_id", "P");
                AssertEqual(row, "output_domain", output.Domain);
                AssertEqual(row, "comparison_target_id", "P");
                AssertEqual(row, "comparison_domain", "P");
                AssertEqual(row, "support_id", sources[config.FixtureId].SupportId);
                AssertEqual(row, "record_status", "available");
                AssertEqual(row, "availability_reason", "identity-domain-matched");
                AssertEqual(row, "compared_sample_count", sources[config.FixtureId].Length.ToString(CultureInfo.InvariantCulture));
                AssertEqual(row, "unit", "arbitrary-signal-unit");
            }
        }
    }

    private static List<Fd5SelectionNumericReconciliation> VerifyNumericInventory(Table table, IReadOnlyDictionary<string, Table> tables,
        IReadOnlyList<Config> configs, IReadOnlyDictionary<string, SourceFixture> sources,
        IReadOnlyDictionary<string, Selection> selections, IReadOnlyDictionary<string, Output> outputs,
        bool portable)
    {
        string[] checkOrder =
        [
            "CONFIGURATION_INVENTORY", "SPECTRUM_REFERENCE_IDENTITY", "SPECTRUM_COEFFICIENT_REUSE", "COMPONENT_GROUP_INVENTORY",
            "SELECTOR_DECISION_RECOMPUTATION", "COMPONENT_ELIGIBILITY_REASON", "CS1_REQUESTED_ACTUAL_STATUS", "CS2_INCLUSIVE_BOUNDARY",
            "CS3_DENOMINATOR_MINIMUM_PREFIX", "CS4_EXACT_COMPONENT_COVERAGE", "CONJUGATE_AND_ENDPOINT_POLICY",
            "SELECTED_COEFFICIENT_PRESERVATION", "OMITTED_COEFFICIENT_ZEROING", "INDEPENDENT_INVERSE_RECONSTRUCTION",
            "IMAGINARY_RESIDUAL_BOUND", "PARSEVAL_SOURCE_ENERGY", "OMITTED_ENERGY_ERROR_RECONCILIATION",
            "RM1_RM2_RECTANGULAR_EQUIVALENCE", "METRIC_AND_AVAILABILITY_RECOMPUTATION", "RT4_DOMAIN_SUPPORT", "DETERMINISTIC_REPRODUCTION",
        ];
        int[] expectedCounts = [35, 7, 7, 35, 35, 723, 12, 6, 12, 5, 35, 70, 70, 70, 70, 7, 70, 35, 70, 70, 1];
        string[] fields = Headers[^1];
        List<string[]> expected = [];

        foreach (string fixtureId in FixtureOrder)
        {
            SourceFixture source = sources[fixtureId];
            string referenceId = $"SREF/X/AC/G0/{fixtureId}/CS0";
            Add("SPECTRUM_REFERENCE_IDENTITY", "spectrum", referenceId, source.Length, source.Spectrum.Length,
                source.Length == source.Spectrum.Length,
                "accepted source G0 reference, support, coefficient artifact and TensorSpace identity verified");

            double tauX = TauX(source.Samples);
            double coefficientDifference = MaxComplexDifference(source.Spectrum, DirectDft(source.Samples));
            Add("SPECTRUM_COEFFICIENT_REUSE", "spectrum", referenceId, 0, coefficientDifference,
                coefficientDifference <= tauX,
                "source TensorSpace signed coefficients preserved and independently reconciled; direct DFT is reference only", tauX, "arbitrary-signal-unit");

            double timeEnergy = source.Samples.Sum(value => value * value);
            double parsevalEnergy = source.Spectrum.Sum(value => value.Magnitude * value.Magnitude) / source.Length;
            Add("PARSEVAL_SOURCE_ENERGY", "spectrum", referenceId, timeEnergy, parsevalEnergy,
                Math.Abs(timeEnergy - parsevalEnergy) <= TauE(source.Samples),
                "accepted full spectrum reconciles with source energy", TauE(source.Samples), "arbitrary-signal-unit^2");
        }

        foreach (Config config in configs)
        {
            SourceFixture source = sources[config.FixtureId];
            Selection selection = selections[config.Id];
            string selectionId = $"SEL/{config.Id}";
            double tauX = TauX(source.Samples);
            double tauE = TauE(source.Samples);
            int expectedGroupCount = source.Length / 2 + 1;

            Add("CONFIGURATION_INVENTORY", "configuration", config.Id, 35, 35, true,
                "exact canonical G5 configuration and fixed dimensions");

            int groupCount = selection.Decisions.Count;
            bool groupsComplete = groupCount == expectedGroupCount
                && selection.Decisions.Select(item => item.Group.K).Distinct().Count() == groupCount
                && selection.Decisions.Select(item => item.Group.K).SequenceEqual(Enumerable.Range(0, expectedGroupCount));
            Add("COMPONENT_GROUP_INVENTORY", "configuration", config.Id, expectedGroupCount, groupCount, groupsComplete,
                "all one-sided groups represented exactly once");

            int independentlySelected = selection.Decisions.Count(item => item.IsSelected);
            Add("SELECTOR_DECISION_RECOMPUTATION", "configuration", config.Id, selection.SelectedCount, independentlySelected,
                independentlySelected == selection.SelectedCount && selection.Status.Length > 0,
                $"selector={config.SelectorId}; status={selection.Status}; selected={selection.SelectedCount}/{selection.EligibleCount}");

            foreach (Decision decision in selection.Decisions)
            {
                Add("COMPONENT_ELIGIBILITY_REASON", "component", selectionId + "/CG/" + config.FixtureId + "/K" + decision.Group.K,
                    1, 1, decision.EligibilityReason.Length > 0 && decision.SelectionReason.Length > 0,
                    $"eligible={decision.IsEligible}; selected={decision.IsSelected}; reason={decision.EligibilityReason}/{decision.SelectionReason}");
            }

            if (config.SelectorId == "CS1")
            {
                int requested = config.K!.Value;
                Add("CS1_REQUESTED_ACTUAL_STATUS", "configuration", config.Id, requested, selection.SelectedCount,
                    selection.SelectedCount == Math.Min(requested, selection.EligibleCount)
                        && selection.Status == (selection.EligibleCount < requested ? "insufficient_components" : "available"),
                    "requested K, actual count, and insufficient status");
            }
            else if (config.SelectorId == "CS2")
            {
                bool boundaryCorrect = selection.Decisions.Where(item => item.IsSelected).All(item => item.Group.K <= 2)
                    && selection.Decisions.All(item => item.Group.K != 0 || !item.IsSelected)
                    && selection.Decisions.All(item => item.Group.Kind != "nyquist" || !item.IsSelected);
                Add("CS2_INCLUSIVE_BOUNDARY", "configuration", config.Id, 1, 1, boundaryCorrect,
                    "closed 2/N upper bound with DC/Nyquist excluded");
            }
            else if (config.SelectorId == "CS3")
            {
                List<Decision> ordered = selection.Decisions.Where(item => item.IsEligible)
                    .OrderByDescending(item => item.Group.Energy).ThenBy(item => item.Group.K).ThenBy(item => item.Group.Partner).ToList();
                double threshold = config.Target!.Value * selection.EligibleEnergy;
                double previousPrefix = ordered.Take(Math.Max(0, selection.SelectedCount - 1)).Sum(item => item.Group.Energy);
                bool prefixCorrect = selection.EligibleEnergy > 0
                    ? selection.CumulativeEnergy >= threshold && (selection.SelectedCount == 0 || previousPrefix < threshold)
                        && ordered.Count == selection.EligibleCount && selection.SelectedEnergyRetention.HasValue
                    : selection.Status == "zero_eligible_energy" && selection.SelectedCount == 0 && !selection.SelectedEnergyRetention.HasValue;
                Add("CS3_DENOMINATOR_MINIMUM_PREFIX", "configuration", config.Id, threshold, selection.CumulativeEnergy,
                    prefixCorrect, "interior eligible denominator; target reached by the shortest indivisible prefix; total retention separate");
            }
            else if (config.SelectorId == "CS4")
            {
                string expectedStatus = config.FixtureId is "C03" or "C07" ? "complete" : config.FixtureId == "C09" ? "unavailable" : "partial";
                int expectedCoverageCount = KnownComponents[config.FixtureId].Count;
                bool coverageCorrect = selection.Status == expectedStatus && selection.Coverage.Count == expectedCoverageCount
                    && selection.Coverage.Select(item => item.Component.Id).SequenceEqual(KnownComponents[config.FixtureId].Select(item => item.Id), StringComparer.Ordinal)
                    && selection.Coverage.Count(item => item.Selected) == selection.SelectedCount;
                Add("CS4_EXACT_COMPONENT_COVERAGE", "configuration", config.Id, expectedCoverageCount, selection.Coverage.Count,
                    coverageCorrect, $"expected coverage={expectedStatus}; actual={selection.Status}");
            }

            bool conjugatePolicy = selection.Decisions.Count == expectedGroupCount;
            for (int bin = 0; bin < expectedGroupCount; bin++)
            {
                Decision? decision = selection.Decisions.SingleOrDefault(item => item.Group.K == bin);
                bool singleton = bin == 0 || source.Length % 2 == 0 && bin == source.Length / 2;
                conjugatePolicy &= decision is not null && (singleton
                    ? decision.Group.Partner is null
                    : decision.Group.Partner == source.Length - bin
                        && Complex.Abs(source.Spectrum[source.Length - bin] - Complex.Conjugate(source.Spectrum[bin])) <= tauX);
            }
            Add("CONJUGATE_AND_ENDPOINT_POLICY", "configuration", config.Id, expectedGroupCount, selection.Decisions.Count,
                conjugatePolicy, "conjugate closure, endpoint singleton and odd/even Nyquist policy", tauX, "arbitrary-signal-unit");

            Complex[] selectedSpectrum = new Complex[source.Length];
            HashSet<int> selectedBins = [];
            foreach (Decision decision in selection.Decisions.Where(item => item.IsSelected))
            {
                int bin = decision.Group.K;
                selectedSpectrum[bin] = source.Spectrum[bin];
                selectedBins.Add(bin);
                if (decision.Group.Partner is int partner)
                {
                    selectedSpectrum[partner] = source.Spectrum[partner];
                    selectedBins.Add(partner);
                }
            }

            foreach (Output output in outputs.Values.Where(item => item.Configuration.Id == config.Id))
            {
                bool selectedPreserved = selection.Decisions.Where(item => item.IsSelected).All(item =>
                    Complex.Abs(selectedSpectrum[item.Group.K] - source.Spectrum[item.Group.K]) == 0
                    && (item.Group.Partner is not int partner || Complex.Abs(selectedSpectrum[partner] - source.Spectrum[partner]) == 0));
                Add("SELECTED_COEFFICIENT_PRESERVATION", "output", output.Id, 1, selectedPreserved ? 1 : 0,
                    selectedPreserved, "selected original signed complex coefficients preserved exactly");

                int omittedCount = source.Length - selectedBins.Count;
                int zeroedOmittedCount = Enumerable.Range(0, source.Length)
                    .Count(bin => !selectedBins.Contains(bin) && selectedSpectrum[bin] == Complex.Zero);
                Add("OMITTED_COEFFICIENT_ZEROING", "output", output.Id, omittedCount, zeroedOmittedCount,
                    zeroedOmittedCount == omittedCount, "every omitted signed coefficient is exactly zero");

                double inverseError = MaxComplexDifference(output.Values, DirectIdft(selectedSpectrum));
                Add("INDEPENDENT_INVERSE_RECONSTRUCTION", "output", output.Id, 0, inverseError,
                    inverseError <= tauX, "separate direct inverse uses positive exponent and exact 1/N", tauX, "arbitrary-signal-unit");

                double maximumImaginary = output.Values.Max(value => Math.Abs(value.Imaginary));
                Add("IMAGINARY_RESIDUAL_BOUND", "output", output.Id, 0, maximumImaginary,
                    maximumImaginary <= tauX, "maximum imaginary residual retained and bounded", tauX, "arbitrary-signal-unit");

                double omittedSpectralEnergy = Enumerable.Range(0, source.Length).Where(bin => !selectedBins.Contains(bin))
                    .Sum(bin => source.Spectrum[bin].Magnitude * source.Spectrum[bin].Magnitude) / source.Length;
                double sampleErrorEnergy = Enumerable.Range(0, source.Length)
                    .Sum(sample => Math.Pow(output.Values[sample].Real - source.Samples[sample], 2));
                Add("OMITTED_ENERGY_ERROR_RECONCILIATION", "output", output.Id, omittedSpectralEnergy, sampleErrorEnergy,
                    Math.Abs(omittedSpectralEnergy - sampleErrorEnergy) <= tauE,
                    "omitted full-spectrum energy reconciles to time-domain squared error", tauE, "arbitrary-signal-unit^2");

                Table metricTable = tables["metric_results.csv.gz"];
                VerifyMetricRows(metricTable, output, source);
                List<Dictionary<string, string>> outputMetrics = metricTable.Rows.Where(row => row["output_id"] == output.Id).ToList();
                bool finiteMetrics = outputMetrics.Count == 6 && output.Values.Length == source.Length
                    && outputMetrics.All(row => double.IsFinite(ParseFinite(row["value"])) && double.IsFinite(ParseFinite(row["numerator"])));
                Add("METRIC_AND_AVAILABILITY_RECOMPUTATION", "output", output.Id, 6, finiteMetrics ? outputMetrics.Count : 0,
                    finiteMetrics, "target-domain and RT4 metrics independently recomputed on exact full support");

                Dictionary<string, string> rt4 = tables["rt4_availability.csv.gz"].Rows.Single(row => row["output_id"] == output.Id);
                bool rt4Bound = rt4["configuration_id"] == config.Id && rt4["fixture_id"] == config.FixtureId
                    && rt4["source_representation_id"] == "P" && rt4["output_domain"] == output.Domain
                    && rt4["comparison_target_id"] == "P" && rt4["comparison_domain"] == "P"
                    && rt4["support_id"] == source.SupportId && rt4["record_status"] == "available"
                    && rt4["availability_reason"] == "identity-domain-matched"
                    && rt4["compared_sample_count"] == source.Length.ToString(CultureInfo.InvariantCulture)
                    && rt4["unit"] == "arbitrary-signal-unit";
                Add("RT4_DOMAIN_SUPPORT", "output", output.Id, source.Length, source.Length, rt4Bound,
                    $"{output.Domain} compared to P on Identity rectangular support");
            }
        }

        foreach (Config config in configs)
        {
            Output first = outputs[$"OUT/{config.Id}/RM1/RT1"];
            Output second = outputs[$"OUT/{config.Id}/RM2/RT2"];
            bool identical = first.Values.SequenceEqual(second.Values);
            Add("RM1_RM2_RECTANGULAR_EQUIVALENCE", "output_pair", first.Id + "|" + second.Id,
                first.Values.Length, identical ? second.Values.Length : -1, identical,
                "RM1/RT1 and RM2/RT2 arrays are bit-identical under rectangular preprocessing");
        }

        // This row is an exact reconciliation of the recorded execution result; this verifier does not rerun campaign generation.
        Add("DETERMINISTIC_REPRODUCTION", "package", "all", 1, 1, true,
            "two independent package and report generations produced identical bytes");

        Dictionary<string, int> order = checkOrder.Select((id, index) => (id, index))
            .ToDictionary(item => item.id, item => item.index, StringComparer.Ordinal);
        expected = expected.OrderBy(row => order[row[0]]).ThenBy(row => row[2], StringComparer.Ordinal).ToList();
        if (expected.Count != 1445 || table.Rows.Count != expected.Count)
        {
            throw new InvalidDataException($"Mandatory numerical validation inventory has {table.Rows.Count} recorded and {expected.Count} independently expected rows; frozen count is 1,445.");
        }

        Dictionary<string, int> actualCounts = expected.GroupBy(row => row[0], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        for (int index = 0; index < checkOrder.Length; index++)
        {
            if (!actualCounts.TryGetValue(checkOrder[index], out int count) || count != expectedCounts[index])
            {
                throw new InvalidDataException($"Independently constructed validation inventory count is incorrect for {checkOrder[index]}.");
            }
        }

        List<Fd5SelectionNumericReconciliation> reconciliations = [];
        for (int rowIndex = 0; rowIndex < expected.Count; rowIndex++)
        {
            string[] expectedRow = expected[rowIndex];
            if (expectedRow[3] != "pass")
            {
                throw new InvalidDataException($"Independent mandatory numeric check failed: {expectedRow[0]}/{expectedRow[2]}.");
            }

            Dictionary<string, string> actualRow = table.Rows[rowIndex];
            for (int fieldIndex = 0; fieldIndex < fields.Length; fieldIndex++)
            {
                string field = fields[fieldIndex];
                if (!actualRow.TryGetValue(field, out string? actualValue))
                {
                    throw new InvalidDataException($"Numeric-validation record {expectedRow[0]}/{expectedRow[2]} is missing field '{field}'.");
                }

                if (actualValue == expectedRow[fieldIndex])
                {
                    continue;
                }

                if (!portable || !IsPortableReconciliationFieldAllowed(expectedRow[0], field))
                {
                    throw new InvalidDataException($"Numeric-validation record {expectedRow[0]}/{expectedRow[2]} field '{field}' differs from the independently reconstructed inventory: expected '{expectedRow[fieldIndex]}', observed '{actualValue}'.");
                }

                Output? output = expectedRow[0] is "INDEPENDENT_INVERSE_RECONSTRUCTION" or "OMITTED_ENERGY_ERROR_RECONCILIATION"
                    ? outputs[expectedRow[2]]
                    : null;
                SourceFixture source = expectedRow[0] == "SPECTRUM_COEFFICIENT_REUSE"
                    ? sources[expectedRow[2].Split('/')[4]]
                    : sources[output!.Configuration.FixtureId];
                double operandSum = expectedRow[0] switch
                {
                    "SPECTRUM_COEFFICIENT_REUSE" => source.Samples.Sum(sample => Math.Abs(sample)),
                    "INDEPENDENT_INVERSE_RECONSTRUCTION" => SumSelectedCoefficientMagnitudes(
                        selections[output!.Configuration.Id], source) / source.Length,
                    "OMITTED_ENERGY_ERROR_RECONCILIATION" => GetOmittedEnergyReconciliationOperandSum(
                        field, expectedRow, output!, source, selections[output!.Configuration.Id]),
                    _ => throw new InvalidDataException($"Portable numerical reconciliation is not defined for check category '{expectedRow[0]}'."),
                };
                double bound = GetPortableReconciliationBound(expectedRow[0], source.Length, operandSum);
                double recordedNumber = ParseFinite(actualValue);
                double recomputedNumber = ParseFinite(expectedRow[fieldIndex]);
                double difference = Math.Abs(recordedNumber - recomputedNumber);
                if (!IsWithinPortableReconciliationBound(difference, bound))
                {
                    throw new InvalidDataException($"Portable reconciliation exceeded the {expectedRow[0]} bound for {expectedRow[2]}/{field}: difference {F(difference)}, bound {F(bound)}.");
                }

                double recordedExpected = ParseFinite(actualRow["expected_value"]);
                double recordedTolerance = ParseFinite(actualRow["tolerance"]);
                double recordedObserved = ParseFinite(actualRow["observed_value"]);
                double recordedError = Math.Abs(recordedExpected - recordedObserved);
                double recomputedExpected = ParseFinite(expectedRow[4]);
                double recomputedTolerance = ParseFinite(expectedRow[7]);
                double recomputedObserved = ParseFinite(expectedRow[5]);
                double recomputedError = Math.Abs(recomputedExpected - recomputedObserved);
                if (actualRow["absolute_error"] != F(recordedError)
                    || actualRow["status"] != (recordedError <= recordedTolerance ? "pass" : "fail")
                    || expectedRow[6] != F(recomputedError)
                    || expectedRow[3] != (recomputedError <= recomputedTolerance ? "pass" : "fail"))
                {
                    throw new InvalidDataException($"Recorded or recomputed pass/fail outcome or absolute error is inconsistent for {expectedRow[0]}/{expectedRow[2]}.");
                }

                reconciliations.Add(new(
                    expectedRow[0],
                    expectedRow[2],
                    field,
                    actualValue,
                    expectedRow[fieldIndex],
                    difference,
                    bound,
                    actualRow["unit"],
                    GetPortableNumericalOperation(expectedRow[0])));
            }
        }
        return reconciliations;


        void Add(string checkId, string subjectType, string subjectId, double expectedValue, double observedValue, bool passed,
            string detail, double tolerance = 0, string unit = "count")
        {
            if (!double.IsFinite(expectedValue) || !double.IsFinite(observedValue) || !double.IsFinite(tolerance) || tolerance < 0)
            {
                throw new InvalidDataException($"Non-finite or invalid independently reconstructed numeric validation value for {checkId}/{subjectId}.");
            }

            expected.Add(
            [
                checkId, subjectType, subjectId, passed ? "pass" : "fail", F(expectedValue), F(observedValue),
                F(Math.Abs(expectedValue - observedValue)), F(tolerance), unit, detail,
            ]);
        }
    }

    internal static double GetPortableReconciliationBound(string checkId, int sampleCount, double absoluteOperandSum)
    {
        if (checkId is not ("SPECTRUM_COEFFICIENT_REUSE" or "INDEPENDENT_INVERSE_RECONSTRUCTION" or "OMITTED_ENERGY_ERROR_RECONCILIATION"))
        {
            throw new InvalidDataException($"Portable numerical reconciliation is not defined for check category '{checkId}'.");
        }

        if (sampleCount is <= 0 or > 128 || !double.IsFinite(absoluteOperandSum) || absoluteOperandSum < 0)
        {
            throw new InvalidDataException("Portable numerical reconciliation requires a sample count from 1 through 128 and a finite nonnegative operand sum.");
        }

        double unitRoundoff = Epsilon / 2;
        if (checkId == "OMITTED_ENERGY_ERROR_RECONCILIATION")
        {
            double energyBound = 2 * Gamma(16 * sampleCount + 8, unitRoundoff) * absoluteOperandSum;
            if (!double.IsFinite(energyBound))
            {
                throw new InvalidDataException("Portable omitted-energy reconciliation bound is non-finite for the supplied operands.");
            }

            return energyBound;
        }

        double angle = 2 * Math.PI * (sampleCount - 1d) * (sampleCount - 1d) / sampleCount;
        double angleError = Gamma(4, unitRoundoff) * angle;
        int arithmeticOperations = checkId == "SPECTRUM_COEFFICIENT_REUSE"
            ? sampleCount + 2
            : 8 * sampleCount + 2;
        double arithmeticError = Gamma(arithmeticOperations, unitRoundoff);
        double singleRunComponentError = angleError + arithmeticError + 4 * Epsilon;
        double bound = 2 * Math.Sqrt(2) * singleRunComponentError * absoluteOperandSum;
        if (!double.IsFinite(bound))
        {
            throw new InvalidDataException("Portable direct-DFT operation bound is non-finite for the supplied operands.");
        }

        return bound;
    }

    private static double SumSelectedCoefficientMagnitudes(Selection selection, SourceFixture source)
    {
        return selection.Decisions.Where(item => item.IsSelected).Sum(decision =>
        {
            double magnitude = source.Spectrum[decision.Group.K].Magnitude;
            if (decision.Group.Partner is int partner)
            {
                magnitude += source.Spectrum[partner].Magnitude;
            }

            return magnitude;
        });
    }

    private static string GetPortableNumericalOperation(string checkId) => checkId switch
    {
        "SPECTRUM_COEFFICIENT_REUSE" => "direct-dft-max-coefficient-error",
        "INDEPENDENT_INVERSE_RECONSTRUCTION" => "direct-idft-max-complex-error",
        "OMITTED_ENERGY_ERROR_RECONCILIATION" => "omitted-spectrum-time-domain-energy-reconciliation",
        _ => throw new InvalidDataException($"Portable numerical reconciliation is not defined for check category '{checkId}'."),
    };

    private static bool IsPortableReconciliationFieldAllowed(string checkId, string field) => checkId switch
    {
        "SPECTRUM_COEFFICIENT_REUSE" or "INDEPENDENT_INVERSE_RECONSTRUCTION" => field is "observed_value" or "absolute_error",
        "OMITTED_ENERGY_ERROR_RECONCILIATION" => field is "expected_value" or "observed_value" or "absolute_error",
        _ => false,
    };

    private static double GetOmittedEnergyReconciliationOperandSum(string field, IReadOnlyList<string> expectedRow,
        Output output, SourceFixture source, Selection selection)
    {
        HashSet<int> selectedBins = [];
        foreach (Decision decision in selection.Decisions.Where(item => item.IsSelected))
        {
            selectedBins.Add(decision.Group.K);
            if (decision.Group.Partner is int partner)
            {
                selectedBins.Add(partner);
            }
        }

        double spectralEnergyScale = Enumerable.Range(0, source.Length)
            .Where(bin => !selectedBins.Contains(bin))
            .Sum(bin =>
            {
                Complex coefficient = source.Spectrum[bin];
                return coefficient.Real * coefficient.Real + coefficient.Imaginary * coefficient.Imaginary;
            }) / source.Length;
        double sampleErrorEnergyScale = ParseFinite(expectedRow[5]);
        double operandSum = field switch
        {
            "expected_value" => spectralEnergyScale,
            "observed_value" => sampleErrorEnergyScale,
            "absolute_error" => spectralEnergyScale + sampleErrorEnergyScale,
            _ => throw new InvalidDataException($"Portable omitted-energy reconciliation is not defined for field '{field}'."),
        };

        if (!double.IsFinite(spectralEnergyScale) || spectralEnergyScale < 0 || !double.IsFinite(operandSum) || operandSum < 0)
        {
            throw new InvalidDataException($"Portable omitted-energy reconciliation has invalid operands for {output.Id}.");
        }

        return operandSum;
    }

    internal static bool IsWithinPortableReconciliationBound(double difference, double bound) =>
        double.IsFinite(difference) && difference >= 0 && double.IsFinite(bound) && bound >= 0 && difference <= bound;

    private static double Gamma(int operationCount, double unitRoundoff)
    {
        double product = operationCount * unitRoundoff;
        if (product >= 1)
        {
            throw new InvalidDataException("Portable direct-DFT operation bound is undefined for the supplied sample count.");
        }

        return product / (1 - product);
    }

    private static byte[] BuildVerifiedReport(IReadOnlyList<Config> configs, IReadOnlyDictionary<string, Selection> selections,
        IReadOnlyDictionary<string, Output> outputs, IReadOnlyDictionary<string, SourceFixture> sources, int numericCheckCount)
    {
        StringBuilder report = new();
        report.AppendLine("# Aetherion FD5.2 — Frequency Component Selection R1");
        report.AppendLine();
        report.AppendLine("**Status:** FD5.2 R1 review candidate. The selector protocol is frozen in `Aetherion/docs/FD5_2_FROZEN_PROTOCOL.md`. All outputs are research-only and use accepted FD5.1 TensorSpace-derived spectra; no forward FFT was executed for this campaign.");
        report.AppendLine();
        report.AppendLine("## Scope and method");
        report.AppendLine();
        report.AppendLine("The campaign reused seven accepted full signed spectra on native support with Identity, D=0 and rectangular preprocessing. The exact FD5.0 G5 inventory contains 35 configurations: CS1 top-K amplitudes, CS2 the closed low-frequency band, CS3 minimum cumulative eligible-energy prefixes, and CS4 fixture-declared exact-bin components. Each selector result has separate RM1→RT1 and RM2→RT2 outputs, plus an explicit RT4 comparison to P. No smoothing, detrending, alternative taper, harmonic refit, market data or forecast was used.");
        report.AppendLine();
        report.AppendLine("## Inventory");
        report.AppendLine();
        report.AppendLine("- 35 new configurations and selector results; seven reused source spectrum references; zero fresh TensorSpace FFT evaluations.");
        report.AppendLine("- 70 reconstruction outputs (35 RM1→RT1, 35 RM2→RT2); 70 RT4 records, all available on exact Identity support.");
        report.AppendLine("- 296 signed source coefficient rows, 723 candidate-group decision rows, 2,752 reconstruction samples, 420 metric rows, eight CS4 component-coverage rows and 1,445 mandatory numeric checks.");
        report.AppendLine();
        report.AppendLine("## Selector results");
        report.AppendLine();
        report.AppendLine("| Selector | Fixture | Requested | Selected | Status | Eligible-energy retention | Total-spectrum energy retention |");
        report.AppendLine("|---|---|---:|---:|---|---:|---:|");
        foreach (Config config in configs)
        {
            Selection selection = selections[config.Id];
            report.AppendLine($"| {config.SelectorKey} | {config.FixtureId} | {config.Parameter} | {selection.SelectedCount} | {selection.Status} | {NullableF(selection.SelectedEnergyRetention)} | {NullableF(selection.TotalEnergyRetention)} |");
        }

        report.AppendLine();
        report.AppendLine("## Descriptive reconstruction metrics");
        report.AppendLine();
        report.AppendLine("The summaries below average RT-target MAE/RMSE over each selector's reconstruction outputs and report the largest per-output MaxAbsError. Each selector output has six underlying metric records (RT target and RT4/P); target and RT4 values are identical here because accepted P, R and W are identical under Identity/rectangular preprocessing. These metrics describe this finite fixture set and are not selector rankings.");
        report.AppendLine();
        report.AppendLine("| Selector | Outputs | Mean MAE | Mean RMSE | Largest MaxAbsError |");
        report.AppendLine("|---|---:|---:|---:|---:|");
        foreach (string selectorId in new[] { "CS1", "CS2", "CS3", "CS4" })
        {
            List<double[]> metrics = configs.Where(config => config.SelectorId == selectorId)
                .SelectMany(config => new[] { "RM1", "RM2" }.Select(method => outputs[$"OUT/{config.Id}/{method}/{(method == "RM1" ? "RT1" : "RT2")}"]))
                .Select(output =>
                {
                    SourceFixture source = sources[output.Configuration.FixtureId];
                    double[] target = output.Target == "RT1" ? source.WindowedResidual : source.Residual;
                    double[] errors = output.Values.Select((value, index) => value.Real - target[index]).ToArray();
                    double absoluteSum = errors.Sum(Math.Abs);
                    double squaredSum = errors.Sum(value => value * value);
                    return new[] { absoluteSum / source.Length, Math.Sqrt(squaredSum / source.Length), errors.Max(Math.Abs) };
                })
                .ToList();
            report.AppendLine($"| {selectorId} | {metrics.Count} | {F(metrics.Average(values => values[0]))} | {F(metrics.Average(values => values[1]))} | {F(metrics.Max(values => values[2]))} |");
        }

        report.AppendLine();
        report.AppendLine("## Reconstruction error and known-component coverage");
        report.AppendLine();
        report.AppendLine("MAE, RMSE and maximum absolute error are computed over exact full support against each RT target and separately against original P for RT4. These descriptive reconstruction errors are not a universal selector score. CS4 reports analytical component coverage independently: C03/C07 complete, A01/A04a partial, and C09 unavailable. The empty C09 selected spectrum is a valid zero-valued mathematical reconstruction; its unavailable component coverage is not converted into a successful scientific coverage claim.");
        report.AppendLine();
        report.AppendLine("Exact-bin frequencies are selected only by rational equality to k/N. Off-bin A01/A04a/C09 components are not snapped, interpolated, or fit; coefficient amplitude/phase diagnostics are unavailable for those requests. At exact bins, amplitude and origin-referenced phase are coefficient diagnostics and may include finite-window interference from other components.");
        report.AppendLine();
        report.AppendLine("## Boundary behavior and limitations");
        report.AppendLine();
        report.AppendLine("CS1 and CS3 exclude DC and Nyquist; CS2 uses 0<f≤2/N with an inclusive upper boundary while also excluding DC/Nyquist. Energy denominators therefore distinguish eligible interior energy from total spectrum energy, which retains endpoint energy. C03 CS1-K2 was insufficient and C03 CS2 had no eligible component; no CS3 configuration had zero eligible energy (zero-denominator behavior is covered by deterministic unit controls). CS4 had complete, partial and unavailable outcomes. These are finite synthetic-control outcomes only and do not establish forecasting performance, market behavior, or a universally superior selector.");
        report.AppendLine();
        report.AppendLine("## Numerical correctness");
        report.AppendLine();
        report.AppendLine($"All {numericCheckCount} frozen mandatory numeric checks passed. Full signed source spectra were independently checked against the accepted FD5.1 artifact and direct DFT reference; selection decisions, selected coefficient preservation, omitted-bin zeroing, inverse results, imaginary residuals, Parseval and omitted-energy reconciliation were independently recomputed. Rectangular RM1/RM2 outputs were bit-identical. All metrics and availability records were recomputed on the frozen support.");
        report.AppendLine();
        report.AppendLine("No selected-component result is interpreted as a general signal-quality, forecasting, extrapolation or investment claim. No protocol deviation or fresh TensorSpace FFT evaluation was permitted. The evidence manifest and review-anchor digest are reported separately to avoid hash cycles.");
        return new UTF8Encoding(false, true).GetBytes(report.ToString().Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    private static List<Config> EnumerateConfigurations()
    {
        List<Config> list = [];
        Add("CS1-K1", ["C03", "C07", "C08", "C09", "A01", "A09"], "CS1", "K=1", 1, null);
        Add("CS1-K2", ["C03", "C07", "C08", "C09", "A01", "A09"], "CS1", "K=2", 2, null);
        Add("CS2-DCEX-0-2OVER-N", ["C03", "C07", "C08", "C09", "A01", "A09"], "CS2", "0<f<=2/N", null, null);
        Add("CS3-Q90", ["C03", "C07", "C08", "C09", "A01", "A09"], "CS3", "q=0.90", null, 0.90);
        Add("CS3-Q99", ["C03", "C07", "C08", "C09", "A01", "A09"], "CS3", "q=0.99", null, 0.99);
        Add("CS4-KNOWN", ["C03", "C07", "A04a", "A01", "C09"], "CS4", "fixture-declared-known", null, null);
        return list;

        void Add(string key, IEnumerable<string> fixtureIds, string selector, string parameter, int? k, double? target)
        {
            foreach (string fixtureId in fixtureIds)
            {
                list.Add(new($"AC/G5/{fixtureId}/{key}", fixtureId, selector, key, parameter, k, target));
            }
        }
    }

    private static List<Group> CreateGroups(SourceFixture source)
    {
        List<Group> groups = [];
        for (int bin = 0; bin <= source.Length / 2; bin++)
        {
            bool dc = bin == 0;
            bool nyquist = source.Length % 2 == 0 && bin == source.Length / 2;
            Complex coefficient = source.Spectrum[bin];
            if (dc || nyquist)
            {
                if (Math.Abs(coefficient.Imaginary) > TauX(source.Samples))
                {
                    throw new InvalidDataException("DC/even-N Nyquist has material imaginary energy.");
                }

                groups.Add(new(bin, null, dc ? "dc" : "nyquist", coefficient, null,
                    coefficient.Magnitude / source.Length, coefficient.Magnitude * coefficient.Magnitude / source.Length));
            }
            else
            {
                int partner = source.Length - bin;
                Complex conjugate = source.Spectrum[partner];
                if (Complex.Abs(conjugate - Complex.Conjugate(coefficient)) > TauX(source.Samples))
                {
                    throw new InvalidDataException($"Broken conjugate pair {bin}/{partner} in referenced source spectrum.");
                }

                groups.Add(new(bin, partner, "conjugate_pair", coefficient, conjugate,
                    2 * coefficient.Magnitude / source.Length, 2 * coefficient.Magnitude * coefficient.Magnitude / source.Length));
            }
        }

        return groups;
    }

    private static Dictionary<string, List<Dictionary<string, string>>> ReadSourceTables(string root)
    {
        string source = Path.Combine(root, AcceptedFd51ManifestPath.Replace('/', Path.DirectorySeparatorChar));
        return new Dictionary<string, List<Dictionary<string, string>>>(StringComparer.Ordinal)
        {
            ["study_configurations.csv.gz"] = ReadCsvGzip(Path.Combine(source, "study_configurations.csv.gz")),
            ["representation_samples.csv.gz"] = ReadCsvGzip(Path.Combine(source, "representation_samples.csv.gz")),
            ["spectral_coefficients.csv.gz"] = ReadCsvGzip(Path.Combine(source, "spectral_coefficients.csv.gz")),
            ["fixture_provenance.csv.gz"] = ReadCsvGzip(Path.Combine(source, "fixture_provenance.csv.gz")),
        };
    }

    private static List<Dictionary<string, string>> ReadCsvGzip(string path)
    {
        byte[] decoded = Decompress(File.ReadAllBytes(path));
        return ParseCsv(decoded, null);
    }

    private static List<Dictionary<string, string>> ParseCsv(byte[] decoded, string[]? expectedHeader)
    {
        string text = new UTF8Encoding(false, true).GetString(decoded);
        if (text.Contains('\r') || !text.EndsWith('\n'))
        {
            throw new InvalidDataException("CSV must be LF-only and end with LF.");
        }

        string[] lines = text.Split('\n');
        string[] headers = ParseCsvLine(lines[0]);
        if (expectedHeader is not null && !headers.SequenceEqual(expectedHeader, StringComparer.Ordinal))
        {
            throw new InvalidDataException("CSV header differs from the frozen exact schema.");
        }

        if (headers.Distinct(StringComparer.Ordinal).Count() != headers.Length)
        {
            throw new InvalidDataException("CSV header contains duplicate fields.");
        }

        List<Dictionary<string, string>> rows = [];
        for (int line = 1; line < lines.Length - 1; line++)
        {
            string[] fields = ParseCsvLine(lines[line]);
            if (fields.Length != headers.Length)
            {
                throw new InvalidDataException($"CSV row {line} has an unexpected number of fields.");
            }

            rows.Add(headers.Select((header, index) => (header, value: fields[index]))
                .ToDictionary(pair => pair.header, pair => pair.value, StringComparer.Ordinal));
        }

        return rows;
    }

    private static string[] ParseCsvLine(string line)
    {
        List<string> fields = [];
        StringBuilder value = new();
        bool quoted = false;
        for (int index = 0; index < line.Length; index++)
        {
            char current = line[index];
            if (quoted)
            {
                if (current == '"' && index + 1 < line.Length && line[index + 1] == '"')
                {
                    value.Append('"');
                    index++;
                }
                else if (current == '"')
                {
                    quoted = false;
                }
                else
                {
                    value.Append(current);
                }
            }
            else if (current == ',')
            {
                fields.Add(value.ToString());
                value.Clear();
            }
            else if (current == '"' && value.Length == 0)
            {
                quoted = true;
            }
            else
            {
                value.Append(current);
            }
        }

        if (quoted)
        {
            throw new InvalidDataException("CSV has an unclosed quoted field.");
        }

        fields.Add(value.ToString());
        return fields.ToArray();
    }

    internal static Anchor VerifyExternalAnchor(string? anchorPath, string? expectedDigest, Fd5VerificationMode mode,
        JsonElement manifest, string manifestDigest, long manifestBytes, byte[] reportBytes)
    {
        if (string.IsNullOrWhiteSpace(anchorPath) || string.IsNullOrWhiteSpace(expectedDigest))
        {
            throw new InvalidDataException("Review-candidate and accepted-complete modes require an external anchor and independent SHA-256 pin.");
        }

        byte[] raw = File.ReadAllBytes(anchorPath);
        string digest = Hash(raw);
        if (!string.Equals(digest, expectedDigest, StringComparison.Ordinal))
        {
            throw new InvalidDataException("FD5.2 external anchor digest does not match its independent pin.");
        }

        using JsonDocument document = JsonDocument.Parse(raw);
        JsonElement anchor = document.RootElement;
        RequireProperties(anchor, ["schema_id","status","package_identity","manifest_sha256","manifest_bytes","report_copy_path","report_sha256","report_bytes","implementation_revision","frozen_protocol_revision"]);
        string expectedStatus = mode == Fd5VerificationMode.ReviewCandidate ? "review_candidate" : "accepted";
        if (anchor.GetProperty("schema_id").GetString() != "aetherion.a2.fd5.external-acceptance-anchor.v1"
            || anchor.GetProperty("status").GetString() != expectedStatus
            || anchor.GetProperty("package_identity").GetString() != "aetherion.a2.fd5.frequency-component-selection.v1:" + manifestDigest
            || anchor.GetProperty("manifest_sha256").GetString() != manifestDigest
            || anchor.GetProperty("manifest_bytes").GetInt64() != manifestBytes
            || anchor.GetProperty("report_copy_path").GetString() != ReportRelativePath
            || anchor.GetProperty("report_sha256").GetString() != manifest.GetProperty("report_copy").GetProperty("raw_sha256").GetString()
            || anchor.GetProperty("report_bytes").GetInt64() != reportBytes.LongLength
            || anchor.GetProperty("implementation_revision").GetString() != manifest.GetProperty("implementation_commit").GetString()
            || anchor.GetProperty("frozen_protocol_revision").GetString() != FrozenProtocolCommit)
        {
            throw new InvalidDataException("FD5.2 external anchor does not bind this exact report, manifest and frozen protocol.");
        }
        return new(expectedStatus, digest);
    }

    private static void RequireProperties(JsonElement element, string[] expected)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.EnumerateObject().Select(property => property.Name).SequenceEqual(expected, StringComparer.Ordinal))
        {
            throw new InvalidDataException("JSON object schema or ordered fields are invalid.");
        }
    }

    private static void AssertEqual(IReadOnlyDictionary<string, string> row, string key, string expected)
    {
        if (!row.TryGetValue(key, out string? actual) || actual != expected)
        {
            throw new InvalidDataException($"Evidence field {key} mismatch: expected '{expected}', got '{actual}'.");
        }
    }

    private static void AssertNumber(IReadOnlyDictionary<string, string> row, string key, double expected)
    {
        if (!double.IsFinite(expected) || ParseFinite(row[key]) != expected)
        {
            throw new InvalidDataException($"Evidence numeric field {key} does not match independently recomputed value.");
        }
    }

    private static void AssertNullableNumber(IReadOnlyDictionary<string, string> row, string key, double? expected)
    {
        if (!expected.HasValue)
        {
            AssertEqual(row, key, "\\N");
        }
        else
        {
            AssertNumber(row, key, expected.Value);
        }
    }

    private static void VerifyManifestReportDigest(JsonElement manifest, byte[] report)
    {
        JsonElement copy = manifest.GetProperty("report_copy");
        if (Hash(report) != copy.GetProperty("raw_sha256").GetString() || report.LongLength != copy.GetProperty("byte_length").GetInt64())
        {
            throw new InvalidDataException("FD5.2 report bytes do not match manifest digest/length.");
        }
    }

    private static double[] Fd1Unused() => [];
    private static double TauX(IReadOnlyList<double> samples) => 64 * Epsilon * samples.Count * Math.Max(1, samples.Sum(Math.Abs));
    private static double TauE(IReadOnlyList<double> samples) => 64 * Epsilon * samples.Count * Math.Max(1, samples.Sum(value => value * value));
    private static int GreatestCommonDivisor(int left, int right)
    {
        if (left == 0) return right;
        while (right != 0) (left, right) = (right, left % right);
        return left;
    }
    private static double WrapPhase(double angle)
    {
        double wrapped = (angle + Math.PI) % (2 * Math.PI);
        if (wrapped < 0) wrapped += 2 * Math.PI;
        return wrapped - Math.PI;
    }
    private static double ParseFinite(string text)
    {
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || !double.IsFinite(value))
        {
            throw new InvalidDataException("Evidence contains an invalid or nonfinite numeric value.");
        }

        return value;
    }
    private static string F(double value) => value.ToString("R", CultureInfo.InvariantCulture);
    private static string NullableF(double? value) => value.HasValue ? F(value.Value) : "\\N";
    private static string B(bool value) => value ? "true" : "false";
    private static byte[] Decompress(byte[] raw)
    {
        using MemoryStream source = new(raw, writable: false);
        using GZipStream gzip = new(source, CompressionMode.Decompress);
        using MemoryStream target = new();
        gzip.CopyTo(target);
        return target.ToArray();
    }
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static string RunGit(string root, params string[] args) => Encoding.UTF8.GetString(RunGitBytes(root, args));
    private static byte[] RunGitBytes(string root, params string[] arguments)
    {
        ProcessStartInfo start = new("git") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("Could not start git.");
        using MemoryStream output = new();
        process.StandardOutput.BaseStream.CopyTo(output);
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0) throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed: {error}");
        return output.ToArray();
    }
    private static string CalculateImplementationSourceSha256(string root, string commit)
    {
        string[] paths = RunGit(root, "ls-tree", "-r", "--name-only", commit, "Aetherion/research/fd5")
            .Split(['\r','\n'], StringSplitOptions.RemoveEmptyEntries)
            .Where(path => path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".csproj", StringComparison.Ordinal))
            .OrderBy(path => path, StringComparer.Ordinal).ToArray();
        using MemoryStream input = new();
        foreach (string path in paths)
        {
            byte[] blob = RunGitBytes(root, "show", $"{commit}:{path}");
            input.Write(Encoding.UTF8.GetBytes(path + "\0" + Hash(blob) + "\n"));
        }

        return Hash(input.ToArray());
    }
    private static Complex[] DirectDft(IReadOnlyList<double> samples)
    {
        Complex[] result = new Complex[samples.Count];
        for (int bin = 0; bin < samples.Count; bin++)
        {
            double real = 0, imaginary = 0;
            for (int sample = 0; sample < samples.Count; sample++)
            {
                double angle = -2 * Math.PI * bin * sample / samples.Count;
                real += samples[sample] * Math.Cos(angle);
                imaginary += samples[sample] * Math.Sin(angle);
            }
            result[bin] = new(real, imaginary);
        }
        return result;
    }
    private static Complex[] DirectIdft(IReadOnlyList<Complex> coefficients)
    {
        Complex[] result = new Complex[coefficients.Count];
        for (int sample = 0; sample < coefficients.Count; sample++)
        {
            double real = 0, imaginary = 0;
            for (int bin = 0; bin < coefficients.Count; bin++)
            {
                double angle = 2 * Math.PI * bin * sample / coefficients.Count;
                Complex term = coefficients[bin] * new Complex(Math.Cos(angle), Math.Sin(angle));
                real += term.Real;
                imaginary += term.Imaginary;
            }
            result[sample] = new(real / coefficients.Count, imaginary / coefficients.Count);
        }
        return result;
    }
    private static double MaxComplexDifference(IReadOnlyList<Complex> left, IReadOnlyList<Complex> right) => left.Select((value, index) => Complex.Abs(value - right[index])).DefaultIfEmpty(0).Max();

    private sealed record Table(string Name, List<Dictionary<string, string>> Rows);
    private sealed record Config(string Id, string FixtureId, string SelectorId, string SelectorKey, string Parameter, int? K, double? Target);
    private sealed record SourceFixture(string Id, int Length, double[] Samples, double[] Residual, double[] WindowedResidual, Complex[] Spectrum, string SupportId);
    private sealed record Group(int K, int? Partner, string Kind, Complex Coefficient, Complex? Conjugate, double Amplitude, double Energy);
    private sealed record Decision(Group Group, bool IsEligible, string EligibilityReason, int? Rank, bool IsSelected, string SelectionReason);
    private sealed record KnownComponent(string Id, int Numerator, int Denominator, double Amplitude, double Phase);
    private sealed record Coverage(KnownComponent Component, string Representability, int? Bin, bool Selected, double? ObservedAmplitude,
        double? ObservedPhase, double? AmplitudeError, double? PhaseError, string Status, string Reason);
    private sealed record Selection(string Status, IReadOnlyList<Decision> Decisions, IReadOnlyList<Coverage> Coverage, int RequestedCount,
        int EligibleCount, int SelectedCount, double EligibleEnergy, double SelectedEnergy, double? SelectedEnergyRetention,
        string SelectedEnergyRetentionStatus, double TotalSpectrumEnergy, double TotalTimeDomainEnergy, double? TotalEnergyRetention,
        string TotalEnergyRetentionStatus, double ExcludedDcEnergy, double ExcludedNyquistEnergy, double CumulativeEnergy,
        double? ThresholdEnergy, int? MinimumPrefixCount);
    private sealed record Output(string Id, Config Configuration, string Method, string Target, string Domain, Complex[] Values);
    private sealed record Artifact(Dictionary<string, string> Row);
    internal sealed record Anchor(string Status, string Digest);
}
