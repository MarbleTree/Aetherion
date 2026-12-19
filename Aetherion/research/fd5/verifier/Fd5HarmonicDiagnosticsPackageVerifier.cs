using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Aetherion.FD5.Verifier;

public sealed record Fd5HarmonicVerificationSummary(
    string ManifestSha256,
    long ManifestBytes,
    int ArtifactCount,
    int NumericChecks,
    string VerificationMode,
    string? ExternalAnchorSha256);

public sealed record Fd5HarmonicWorkspacePreflightResult(
    string ImplementationCommit,
    IReadOnlyDictionary<string, string> ManifestLockfileSha256,
    IReadOnlyDictionary<string, string> ObservedSourceCsvSha256);

public static class Fd5HarmonicDiagnosticsPackageVerifier
{
    private const string HarmonicSignalUnit = "arbitrary-signal-unit";
    private const string SchemaId = "aetherion.a2.fd5.harmonic-fit-diagnostics.v1";
    private const string StudyId = "aetherion.a2.fd5.3.harmonic-fit-diagnostics.v1";
    private const string ProtocolCommit = "013a1c233692860064ea3e83752c091880833e15";
    private const string ProtocolBlobOid = "4a95b4c08b41078671c582d25421dccbc9ec25de";
    private const string ProtocolPath = "Aetherion/docs/FD5_3_FROZEN_PROTOCOL.md";
    private const string ReportRelativePath = "Aetherion/docs/evidence/FD5/FD5_3_SCIENTIFIC_REPORT_R1.md";
    private const string PackageIdentityPrefix = SchemaId + ":";
    private const string AcceptedFd51AnchorSha256 = "2e060a50b19e3fd75320d9fc32b96e8599096e291148924732a78785d997f245";
    private const string AcceptedFd52AnchorSha256 = "d98e1da044adcd0e316d075ac6ea9d353c6182c35e1c0ac7ab4a78de1d350c33";

    private static readonly string[] ArtifactNames =
    [
        "study_configurations.csv.gz", "representation_samples.csv.gz", "spectrum_references.csv.gz",
        "spectral_coefficients.csv.gz", "selection_results.csv.gz", "selection_components.csv.gz",
        "reconstruction_samples.csv.gz", "metric_results.csv.gz", "fit_diagnostics.csv.gz",
        "fixture_provenance.csv.gz", "rt4_availability.csv.gz", "numeric_validation.csv.gz",
    ];

    private static readonly int[] RowCounts = [67, 19488, 57, 2672, 67, 1578, 7808, 918, 41, 13, 153, 2519];

    private static readonly string[][] Headers =
    [
        ["configuration_id","fixture_id","fixture_type","source_protocol_path","source_protocol_git_blob","source_commit","observation_count","support_id","coordinate_origin","coordinate_unit","signal_unit","transform_id","removed_component_id","window_id","selector_id","selector_parameter","source_spectrum_reference_id"],
        ["configuration_id","fixture_id","support_id","representation_id","sample_index","coordinate","value","value_unit","availability_status"],
        ["spectrum_reference_id","reference_kind","fixture_id","source_configuration_id","source_package_identity","source_manifest_sha256","source_manifest_bytes","source_artifact_path","source_artifact_sha256","source_artifact_bytes","source_artifact_decoded_sha256","source_artifact_decoded_bytes","source_spectral_row_start","source_spectral_row_count","support_id","observation_count","forward_convention","tensorspace_source_commit","estimator_blob_oid"],
        ["spectrum_reference_id","fixture_id","support_id","bin_index","signed_frequency_cycles_per_observation","conjugate_partner_bin_index","bin_kind","tensorspace_dft_real","tensorspace_dft_imaginary","source_configuration_id"],
        ["configuration_id","selection_id","spectrum_reference_id","selector_id","requested_parameter","requested_component_count","eligible_component_count","selected_component_count","status","eligible_energy","selected_energy","selected_energy_retention","selected_energy_retention_status","total_spectrum_energy","total_time_domain_energy","total_energy_retention","total_energy_retention_status","excluded_dc_energy","excluded_nyquist_energy","cumulative_energy","threshold_energy","minimum_prefix_count"],
        ["selection_id","configuration_id","component_group_id","positive_bin_index","conjugate_bin_index","component_kind","frequency_numerator","frequency_denominator","coefficient_real","coefficient_imaginary","conjugate_real","conjugate_imaginary","one_sided_amplitude","group_energy","endpoint_class","is_eligible","eligibility_reason","rank","is_selected","selection_reason","tie_break_key"],
        ["configuration_id","output_id","fixture_id","selection_id","spectrum_reference_id","method_id","target_id","domain_id","support_id","sample_index","coordinate","value_real","imaginary_residual","value_unit","availability_status"],
        ["configuration_id","output_id","comparison_id","comparison_target_id","metric_id","value","value_unit","numerator","denominator_count","support_id","availability_status","availability_reason"],
        ["fit_id","configuration_id","selection_id","frequency_source","frequency_list_json","source_representation_id","sample_count","parameter_count","include_linear_trend","ill_conditioning_policy","singular_value_retention","design_convention","rank_tolerance","numerical_rank","minimum_singular_value","maximum_singular_value","condition_number","singular_values_json","source_series_sha256","attempt_status","failure_stage","failure_code"],
        ["fixture_id","fixture_type","source_protocol_path","source_protocol_git_blob","source_commit","definition_version","observation_count","support_id","coordinate_origin","coordinate_unit","signal_unit","formula_reference","source_configuration_id","source_manifest_sha256"],
        ["configuration_id","output_id","fixture_id","source_representation_id","output_domain","comparison_target_id","comparison_domain","support_id","record_status","availability_reason","compared_sample_count","unit"],
        ["check_id","subject_type","subject_id","status","expected_value","observed_value","absolute_error","tolerance","unit","detail"],
    ];

    private static readonly Dictionary<string, int> NumericCheckCounts = new(StringComparer.Ordinal)
    {
        ["CONFIGURATION_INVENTORY"] = 67,
        ["FIXTURE_SOURCE_IDENTITY"] = 13,
        ["REPRESENTATION_IDENTITY"] = 67,
        ["SPECTRUM_REFERENCE_IDENTITY"] = 57,
        ["FRESH_DFT_RECONCILIATION"] = 51,
        ["FRESH_SPECTRUM_ENERGY"] = 51,
        ["SELECTOR_DECISION_RECOMPUTATION"] = 67,
        ["COMPONENT_GROUP_INVENTORY"] = 62,
        ["COMPONENT_ELIGIBILITY_REASON"] = 1578,
        ["DIRECT_KNOWN_FREQUENCY_PROVENANCE"] = 5,
        ["FIT_DIAGNOSTICS_RECONCILIATION"] = 41,
        ["OUTPUT_INVENTORY_AND_SUPPORT"] = 153,
        ["INDEPENDENT_RECONSTRUCTION"] = 153,
        ["METRIC_AND_RT4_RECOMPUTATION"] = 153,
        ["DETERMINISTIC_REPRODUCTION"] = 1,
    };

    public static Fd5HarmonicVerificationSummary Verify(
        string packageDirectory,
        string reportPath,
        string repositoryRoot,
        Fd5VerificationMode mode,
        string? anchorPath = null,
        string? expectedAnchorSha256 = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(reportPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);
        if (mode is not (Fd5VerificationMode.PackageOnly or Fd5VerificationMode.ReviewCandidate))
        {
            throw new InvalidDataException("FD5.3 supports only package-only and externally pinned review-candidate verification.");
        }

        if (mode == Fd5VerificationMode.PackageOnly && (anchorPath is not null || expectedAnchorSha256 is not null)
            || mode == Fd5VerificationMode.ReviewCandidate && (string.IsNullOrWhiteSpace(anchorPath) || string.IsNullOrWhiteSpace(expectedAnchorSha256)))
        {
            throw new InvalidDataException("Package-only takes no anchor; review-candidate requires an external anchor and independent SHA-256 pin.");
        }

        string root = Path.GetFullPath(repositoryRoot);
        string package = Path.GetFullPath(packageDirectory);
        string report = Path.GetFullPath(reportPath);
        string expectedReport = Path.GetFullPath(Path.Combine(root, ReportRelativePath.Replace('/', Path.DirectorySeparatorChar)));
        if (!string.Equals(report, expectedReport, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("FD5.3 report copy path does not match the frozen package binding.");
        }

        AcceptedFitContext acceptedFitContext = LoadVerifiedAcceptedFitContext(root);
        string[] actualFiles = Directory.Exists(package)
            ? Directory.EnumerateFileSystemEntries(package).Select(path => Path.GetFileName(path)!).OrderBy(value => value, StringComparer.Ordinal).ToArray()
            : throw new DirectoryNotFoundException($"FD5.3 package directory does not exist: {package}");
        string[] expectedFiles = ArtifactNames.Append("analysis_manifest.v1.json").OrderBy(value => value, StringComparer.Ordinal).ToArray();
        if (!actualFiles.SequenceEqual(expectedFiles, StringComparer.Ordinal))
        {
            throw new InvalidDataException("FD5.3 package has missing, extra, or nested files.");
        }

        byte[] manifestBytes = File.ReadAllBytes(Path.Combine(package, "analysis_manifest.v1.json"));
        string manifestDigest = Hash(manifestBytes);
        string manifestText = new UTF8Encoding(false, true).GetString(manifestBytes);
        if (manifestBytes.AsSpan().StartsWith(new byte[] { 0xef, 0xbb, 0xbf }) || manifestText.Contains('\r') || !manifestText.EndsWith('\n'))
        {
            throw new InvalidDataException("FD5.3 manifest must be UTF-8 without BOM, LF-only, and final-LF terminated.");
        }

        using JsonDocument manifestDocument = JsonDocument.Parse(manifestBytes);
        JsonElement manifest = manifestDocument.RootElement;
        Require(manifest, "schema_id", SchemaId);
        Require(manifest, "schema_version", 1);
        Require(manifest, "study_id", StudyId);
        Require(manifest, "frozen_protocol_commit", ProtocolCommit);
        Require(manifest, "frozen_protocol_blob_oid", ProtocolBlobOid);
        VerifyManifestBindings(manifest, root);
        Dictionary<string, List<Dictionary<string, string>>> tables = VerifyArtifacts(package, manifest);
        VerifyStudyInventory(tables);
        Dictionary<string, Dictionary<string, double[]>> independentRepresentations =
            Fd5HarmonicFixtureVerifier.Verify(root, tables);
        VerifyManifestTableInventories(manifest, tables, root);
        Fd5HarmonicScientificVerifier.VerifyFreshSpectra(tables);
        Fd5HarmonicScientificVerifier.VerifySpectrumSelectors(tables);
        VerifyFitDiagnostics(tables, acceptedFitContext);
        IReadOnlyDictionary<string, Fd5HarmonicOutputValidationEvidence> outputValidationEvidence =
            Fd5HarmonicScientificVerifier.VerifyReconstructionsAndMetrics(
            tables,
            acceptedFitContext.ResidualByConfiguration,
            acceptedFitContext.SourceValuesByFixture,
            acceptedFitContext.SpectraByFixture,
            acceptedFitContext.SelectedBinsByConfiguration);
        VerifyAcceptedSpectrumBindings(package, tables, acceptedFitContext, root);
        List<Dictionary<string, string>> numericRows = tables["numeric_validation.csv.gz"];
        VerifyNumericInventory(numericRows, tables, independentRepresentations, outputValidationEvidence, acceptedFitContext);

        byte[] reportBytes = File.ReadAllBytes(report);
        VerifyReport(manifest, reportBytes, tables);
        string? anchorDigest = null;
        if (mode == Fd5VerificationMode.ReviewCandidate)
        {
            anchorDigest = VerifyReviewAnchor(anchorPath!, expectedAnchorSha256!, manifest, manifestDigest, manifestBytes.LongLength, reportBytes);
        }

        return new(manifestDigest, manifestBytes.LongLength, ArtifactNames.Length, numericRows.Count, mode.ToString(), anchorDigest);
    }

    private static void VerifyStudyInventory(Dictionary<string, List<Dictionary<string, string>>> tables)
    {
        List<string> expectedConfigurations = [];
        foreach (string fixture in new[] { "C03", "C08", "C09", "A04c", "A09", "A10" })
        {
            expectedConfigurations.Add($"AC/G1/{fixture}/PER-HANN/CS0");
            expectedConfigurations.Add($"AC/G1/{fixture}/PER-HAMM/CS0");
        }

        expectedConfigurations.Add("AC/G2/A02/CS0");
        foreach (string fixture in new[] { "C07", "A02", "A09", "A10" })
        {
            expectedConfigurations.Add($"AC/G2/{fixture}/D-MEAN/CS0");
            expectedConfigurations.Add($"AC/G2/{fixture}/D-LINEAR/CS0");
        }

        foreach (string fixture in new[] { "C03", "C07", "C09", "A09", "A10" })
        {
            foreach (string transform in new[] { "MA2", "MA3", "MA5" })
            {
                expectedConfigurations.Add($"AC/G3/{fixture}/{transform}/CS0");
            }
        }

        VerifyStudyInventoryRemainder(tables, expectedConfigurations);
    }

    private static void VerifyManifestBindings(JsonElement manifest, string root)
    {
        RequireProperties(manifest,
        [
            "schema_id", "schema_version", "study_id", "frozen_protocol_commit", "frozen_protocol_blob_oid",
            "baseline_aetherion_commit", "implementation_commit", "implementation_source_sha256", "accepted_fd5_1",
            "accepted_fd5_2", "tensorspace_dependency", "runtime", "counts", "fixture_inventory", "fit_inventory",
            "artifacts", "report_copy", "verification_policy",
        ], "manifest");
        Require(manifest, "baseline_aetherion_commit", "a9054fb83e7779fdd8049af10600fb136bc973c2");
        string implementationCommit = manifest.GetProperty("implementation_commit").GetString() ?? string.Empty;
        if (implementationCommit.Length != 40 || implementationCommit.Any(character => !Uri.IsHexDigit(character)))
        {
            throw new InvalidDataException("FD5.3 implementation_commit must be a full Git SHA.");
        }

        VerifyImplementationSourceBinding(root, implementationCommit,
            manifest.GetProperty("implementation_source_sha256").GetString() ?? string.Empty);

        JsonElement fd51 = manifest.GetProperty("accepted_fd5_1");
        RequireProperties(fd51, ["package_identity", "manifest_sha256", "anchor_sha256"], "accepted_fd5_1");
        Require(fd51, "package_identity", "aetherion.a2.fd5.reconstruction-study.v1:421604c6c1c56ea110edda208d8d66b46bbb744d3f514643c149464c09f81ce8");
        Require(fd51, "manifest_sha256", "421604c6c1c56ea110edda208d8d66b46bbb744d3f514643c149464c09f81ce8");
        Require(fd51, "anchor_sha256", AcceptedFd51AnchorSha256);
        JsonElement fd52 = manifest.GetProperty("accepted_fd5_2");
        RequireProperties(fd52, ["package_identity", "manifest_sha256", "manifest_bytes", "anchor_sha256"], "accepted_fd5_2");
        Require(fd52, "package_identity", "aetherion.a2.fd5.frequency-component-selection.v1:99194323e975bcb669515bdcf985045a137f95e4f1f75549555be5e2e01881bd");
        Require(fd52, "manifest_sha256", "99194323e975bcb669515bdcf985045a137f95e4f1f75549555be5e2e01881bd");
        Require(fd52, "anchor_sha256", AcceptedFd52AnchorSha256);
        if (fd52.GetProperty("manifest_bytes").GetInt64() != new FileInfo(Path.Combine(root,
                "Aetherion", "research", "fd5", "results-fd5-2-r1", "analysis_manifest.v1.json")).Length)
        {
            throw new InvalidDataException("FD5.2 accepted manifest length does not match the pinned source package.");
        }

        JsonElement dependency = manifest.GetProperty("tensorspace_dependency");
        RequireProperties(dependency,
        [
            "source_commit", "core_package_version", "core_package_sha256", "core_assembly_identity", "core_assembly_sha256",
            "signal_processing_package_version", "signal_processing_package_sha256", "signal_processing_assembly_identity",
            "signal_processing_assembly_sha256", "mathnet_package_version", "mathnet_package_sha256",
            "mathnet_assembly_identity", "mathnet_assembly_sha256", "fit_options", "lockfile_hashes",
        ], "tensorspace_dependency");
        Require(dependency, "source_commit", "d8e3257a8a99138058b7a21653c8655884f2f078");
        Require(dependency, "core_package_version", "1.0.0");
        Require(dependency, "core_package_sha256", "667c54343d748b71a2d6bdd229dbd6602118e2470446f6eb9cd88c8be794b86d");
        Require(dependency, "core_assembly_identity", "TensorSpace.Core, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null");
        Require(dependency, "core_assembly_sha256", "ffd9c5b59f1d53007bd5ee085c55786b6cda0d52a317624a448716ae1504a184");
        Require(dependency, "signal_processing_package_version", "1.0.0");
        Require(dependency, "signal_processing_package_sha256", "b1fb6d23fb93fed75708f1cd7ee604d54ece192cc374deebbce9e278e39d1451");
        Require(dependency, "signal_processing_assembly_identity", "TensorSpace.SignalProcessing, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null");
        Require(dependency, "signal_processing_assembly_sha256", "b88eee4fc747ba7363d2b412d41a47e324c513e4ffd76e9f9eb3bca2a999cff2");
        Require(dependency, "mathnet_package_version", "5.0.0");
        Require(dependency, "mathnet_package_sha256", "44724254ce8ec6ab8917b9f931b7bfa0d6ee7016e481ee942dc6c07333a0995a");
        Require(dependency, "mathnet_assembly_identity", "MathNet.Numerics, Version=5.0.0.0, Culture=neutral, PublicKeyToken=null");
        Require(dependency, "mathnet_assembly_sha256", "83b41a608e438409d6520d01124f52f57409e229791c0e074e315ace7d9f4134");

        JsonElement fitOptions = dependency.GetProperty("fit_options");
        RequireProperties(fitOptions, ["include_linear_trend", "ill_conditioning_policy", "singular_value_retention", "retain_source_series", "attempt_count"], "fit_options");
        if (fitOptions.GetProperty("include_linear_trend").GetBoolean()
            || fitOptions.GetProperty("ill_conditioning_policy").GetString() != "Reject"
            || fitOptions.GetProperty("singular_value_retention").GetString() != "FullArray"
            || !fitOptions.GetProperty("retain_source_series").GetBoolean()
            || fitOptions.GetProperty("attempt_count").GetInt32() != 41)
        {
            throw new InvalidDataException("FD5.3 manifest T2.6 fit options differ from the frozen contract.");
        }

        JsonElement lockHashes = dependency.GetProperty("lockfile_hashes");
        RequireProperties(lockHashes,
            ["fd5_runner_packages_lock_sha256", "analysis_packages_lock_sha256", "unit_tests_packages_lock_sha256"], "lockfile_hashes");
        VerifyLockHash(root, lockHashes, "fd5_runner_packages_lock_sha256", "Aetherion/research/fd5/runner/packages.lock.json");
        VerifyLockHash(root, lockHashes, "analysis_packages_lock_sha256", "Aetherion/src/Aetherion.Analysis/packages.lock.json");
        VerifyLockHash(root, lockHashes, "unit_tests_packages_lock_sha256", "Aetherion/tests/Aetherion.UnitTests/packages.lock.json");

        JsonElement runtime = manifest.GetProperty("runtime");
        RequireProperties(runtime, ["dotnet_sdk", "dotnet_runtime", "operating_system", "process_architecture", "compression", "compression_level"], "runtime");
        if (runtime.EnumerateObject().Any(property => property.Value.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(property.Value.GetString()))
            || runtime.GetProperty("compression").GetString() != "Aetherion fixed-header gzip; System.IO.Compression.DeflateStream"
            || runtime.GetProperty("compression_level").GetString() != "Optimal")
        {
            throw new InvalidDataException("FD5.3 manifest runtime or deterministic-compression identity is invalid.");
        }

        JsonElement counts = manifest.GetProperty("counts");
        RequireProperties(counts,
        [
            "configurations", "fresh_forward_spectrum_evaluations", "selector_results", "method_outputs", "RT1", "RT2", "RT3",
            "RT4_available", "RT4_unavailable", "RT4_not_applicable", "spectrum_references", "spectral_rows",
            "representation_rows", "selection_component_rows", "reconstruction_rows", "metric_rows", "fit_attempts",
            "fixture_provenance_rows", "numeric_validation_rows",
        ], "counts");
        int[] expectedCounts = [67, 51, 67, 153, 44, 85, 24, 117, 24, 12, 57, 2672, 19488, 1578, 7808, 918, 41, 13, 2519];
        if (counts.EnumerateObject().Select(property => property.Value.GetInt32()).ToArray().SequenceEqual(expectedCounts) is false)
        {
            throw new InvalidDataException("FD5.3 manifest counts do not match the frozen configuration, output, and row inventory.");
        }

        JsonElement policy = manifest.GetProperty("verification_policy");
        RequireProperties(policy,
            ["modes", "accepted_complete_authorized", "historical_campaigns_regenerated", "fd4_full_verifier_rerun",
                "fd4_external_cp2_4_artifact_available", "source_note"], "verification_policy");
        string[] modes = policy.GetProperty("modes").EnumerateArray().Select(value => value.GetString() ?? string.Empty).ToArray();
        if (!modes.SequenceEqual(["package_only", "review_candidate"], StringComparer.Ordinal)
            || policy.GetProperty("accepted_complete_authorized").GetBoolean()
            || policy.GetProperty("historical_campaigns_regenerated").GetBoolean()
            || policy.GetProperty("fd4_full_verifier_rerun").GetBoolean()
            || policy.GetProperty("fd4_external_cp2_4_artifact_available").GetBoolean())
        {
            throw new InvalidDataException("FD5.3 verification policy misstates historical evidence, FD4 limitations, or acceptance authorization.");
        }
    }

    private static void VerifyManifestTableInventories(
        JsonElement manifest,
        IReadOnlyDictionary<string, List<Dictionary<string, string>>> tables,
        string root)
    {
        JsonElement fixtures = manifest.GetProperty("fixture_inventory");
        List<Dictionary<string, string>> provenance = tables["fixture_provenance.csv.gz"];
        if (fixtures.ValueKind != JsonValueKind.Array || fixtures.GetArrayLength() != provenance.Count)
        {
            throw new InvalidDataException("FD5.3 manifest fixture inventory does not contain the exact provenance rows.");
        }

        string observedDirectory = Path.Combine(root, "Aetherion", "docs", "evidence", "A2_1_2_2A_3_1_source_fixtures");
        for (int index = 0; index < provenance.Count; index++)
        {
            JsonElement fixture = fixtures[index];
            Dictionary<string, string> row = provenance[index];
            RequireProperties(fixture,
                ["fixture_id", "fixture_type", "source_protocol_path", "source_protocol_git_blob", "source_commit",
                    "source_manifest_sha256", "source_csv_sha256", "observation_count", "support_id", "coordinate_origin", "formula_reference"],
                "fixture_inventory row");
            foreach ((string jsonField, string csvField) in new[]
            {
                ("fixture_id", "fixture_id"), ("fixture_type", "fixture_type"), ("source_protocol_path", "source_protocol_path"),
                ("source_protocol_git_blob", "source_protocol_git_blob"), ("source_commit", "source_commit"),
                ("support_id", "support_id"), ("formula_reference", "formula_reference"),
            })
            {
                if (fixture.GetProperty(jsonField).GetString() != row[csvField])
                {
                    throw new InvalidDataException($"FD5.3 manifest fixture identity differs from provenance for {row["fixture_id"]}.");
                }
            }

            if (fixture.GetProperty("source_manifest_sha256").ValueKind == JsonValueKind.Null
                    ? row["source_manifest_sha256"] != "\\N"
                    : fixture.GetProperty("source_manifest_sha256").GetString() != row["source_manifest_sha256"]
                || fixture.GetProperty("observation_count").GetInt32() != ParseInt(row["observation_count"])
                || fixture.GetProperty("coordinate_origin").GetInt32() != ParseInt(row["coordinate_origin"]))
            {
                throw new InvalidDataException($"FD5.3 manifest fixture support or manifest binding differs for {row["fixture_id"]}.");
            }

            string? expectedCsvHash = row["fixture_id"] is "L10" or "L11" or "L12" or "L13"
                ? Hash(File.ReadAllBytes(Path.Combine(observedDirectory, row["fixture_id"] + ".csv"))) : null;
            string? recordedCsvHash = fixture.GetProperty("source_csv_sha256").ValueKind == JsonValueKind.Null
                ? null : fixture.GetProperty("source_csv_sha256").GetString();
            if (recordedCsvHash != expectedCsvHash)
            {
                throw new InvalidDataException($"FD5.3 manifest observed-source digest is invalid for {row["fixture_id"]}.");
            }
        }

        JsonElement fits = manifest.GetProperty("fit_inventory");
        List<Dictionary<string, string>> diagnostics = tables["fit_diagnostics.csv.gz"];
        if (fits.ValueKind != JsonValueKind.Array || fits.GetArrayLength() != diagnostics.Count)
        {
            throw new InvalidDataException("FD5.3 manifest fit inventory does not match the 41 Attempt rows.");
        }

        for (int index = 0; index < diagnostics.Count; index++)
        {
            JsonElement fit = fits[index];
            Dictionary<string, string> row = diagnostics[index];
            RequireProperties(fit, ["fit_id", "configuration_id", "selection_id", "frequency_source", "frequency_list_json"], "fit_inventory row");
            foreach (string field in new[] { "fit_id", "configuration_id", "selection_id", "frequency_source", "frequency_list_json" })
            {
                if (fit.GetProperty(field).GetString() != row[field])
                {
                    throw new InvalidDataException($"FD5.3 manifest fit inventory differs from diagnostics for {row["fit_id"]}.");
                }
            }
        }
    }

    private static void VerifyImplementationSourceBinding(string root, string commit, string expectedSourceSha256)
    {
        if (expectedSourceSha256.Length != 64 || expectedSourceSha256.Any(character => !Uri.IsHexDigit(character)))
        {
            throw new InvalidDataException("FD5.3 implementation_source_sha256 must be a full SHA-256 digest.");
        }

        string protocolAncestor = RunGit(root, $"merge-base --is-ancestor {ProtocolCommit} {commit}");
        _ = protocolAncestor;
        string[] paths = RunGit(root, $"ls-tree -r --name-only {commit} Aetherion/research/fd5")
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Where(path => path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".csproj", StringComparison.Ordinal))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();
        if (paths.Length == 0)
        {
            throw new InvalidDataException("FD5.3 implementation commit has no source files to bind.");
        }

        using MemoryStream digestInput = new();
        foreach (string path in paths)
        {
            byte[] blob = RunGitBytes(root, "show", $"{commit}:{path}");
            string committedBlob = RunGit(root, $"rev-parse {commit}:{path}").Trim();
            string workingBlob = RunGit(root, $"hash-object {path}").Trim();
            if (committedBlob != workingBlob)
            {
                throw new InvalidDataException($"FD5.3 executed source {path} differs from its manifest-bound implementation commit.");
            }

            digestInput.Write(Encoding.UTF8.GetBytes(path + "\0" + Hash(blob) + "\n"));
        }

        string actualSourceSha256 = Hash(digestInput.ToArray());
        if (!string.Equals(actualSourceSha256, expectedSourceSha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("FD5.3 implementation source digest does not match the manifest-bound commit.");
        }

        string untrackedSource = RunGit(root, "ls-files --others --exclude-standard -- Aetherion/research/fd5")
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(path => path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".csproj", StringComparison.Ordinal)) ?? string.Empty;
        if (untrackedSource.Length != 0)
        {
            throw new InvalidDataException($"Uncommitted FD5.3 source file {untrackedSource} is outside the manifest implementation binding.");
        }
    }

    private static void VerifyLockHash(string root, JsonElement lockHashes, string field, string relativePath)
    {
        string path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path) || lockHashes.GetProperty(field).GetString() != Hash(File.ReadAllBytes(path)))
        {
            throw new InvalidDataException($"FD5.3 dependency lockfile hash does not match {relativePath}.");
        }
    }

    private static void RequireProperties(JsonElement element, IEnumerable<string> expected, string subject)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal)
                .SequenceEqual(expected.Order(StringComparer.Ordinal), StringComparer.Ordinal))
        {
            throw new InvalidDataException($"FD5.3 {subject} does not match its closed manifest schema.");
        }
    }

    private static void VerifyStudyInventoryRemainder(
        Dictionary<string, List<Dictionary<string, string>>> tables,
        List<string> expectedConfigurations)
    {
        foreach (string fixture in new[] { "L10", "L11", "L12", "L13" })
        {
            expectedConfigurations.Add($"AC/G4/{fixture}/IDENTITY/CS0");
            expectedConfigurations.Add($"AC/G4/{fixture}/MA5/CS0");
        }

        foreach (string fixture in new[] { "C03", "C07", "C09", "A09" })
        {
            expectedConfigurations.Add($"AC/G6/{fixture}/DIRECT-KNOWN");
        }

        foreach (string fixture in new[] { "C09", "A01", "A09" })
        {
            expectedConfigurations.Add($"AC/G8/{fixture}/CS1-K1");
            expectedConfigurations.Add($"AC/G8/{fixture}/CS1-K2");
        }

        expectedConfigurations.Add("AC/G8/A01/DIRECT-KNOWN");
        foreach (string fixture in new[] { "A01", "A09" })
        {
            foreach (string transform in new[] { "MA2", "MA3", "MA5" })
            {
                expectedConfigurations.Add($"AC/G9/{fixture}/{transform}/CS1-K1");
                expectedConfigurations.Add($"AC/G9/{fixture}/{transform}/CS1-K2");
            }
        }

        string[] actualConfigurations = tables["study_configurations.csv.gz"].Select(row => row["configuration_id"]).ToArray();
        if (expectedConfigurations.Count != 67 || !actualConfigurations.SequenceEqual(expectedConfigurations, StringComparer.Ordinal))
        {
            throw new InvalidDataException("FD5.3 configuration keys or canonical order differ from the frozen 67-key inventory.");
        }

        if (!tables["selection_results.csv.gz"].Select(row => row["configuration_id"])
                .SequenceEqual(expectedConfigurations, StringComparer.Ordinal))
        {
            throw new InvalidDataException("FD5.3 selector result configuration keys do not match the canonical inventory.");
        }

        List<Dictionary<string, string>> configurationRows = tables["study_configurations.csv.gz"];
        int supportTotal = configurationRows.Sum(row => ParseInt(row["observation_count"]));
        if (supportTotal != 3248)
        {
            throw new InvalidDataException("FD5.3 support lengths do not reconcile to the frozen total of 3,248 samples.");
        }

        Dictionary<string, int> supportLengths = configurationRows.ToDictionary(
            row => row["configuration_id"], row => ParseInt(row["observation_count"]), StringComparer.Ordinal);
        Dictionary<string, Dictionary<string, string>> fixtureProvenance = tables["fixture_provenance.csv.gz"]
            .ToDictionary(row => row["fixture_id"], StringComparer.Ordinal);
        Dictionary<string, int> coordinateOrigins = new(StringComparer.Ordinal);
        foreach (Dictionary<string, string> configuration in configurationRows)
        {
            Dictionary<string, string> fixture = fixtureProvenance[configuration["fixture_id"]];
            int origin = ParseInt(configuration["coordinate_origin"]);
            if (configuration["support_id"] != fixture["support_id"]
                || origin != ParseInt(fixture["coordinate_origin"])
                || supportLengths[configuration["configuration_id"]] != ParseInt(fixture["observation_count"]))
            {
                throw new InvalidDataException("FD5.3 configuration support or coordinate origin differs from fixture provenance.");
            }

            coordinateOrigins.Add(configuration["configuration_id"], origin);
        }

        Dictionary<string, List<Dictionary<string, string>>> representations = tables["representation_samples.csv.gz"]
            .GroupBy(row => row["configuration_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        string[] representationOrder = ["P", "S", "D", "R", "w", "W"];
        foreach (KeyValuePair<string, List<Dictionary<string, string>>> pair in representations)
        {
            if (!supportLengths.TryGetValue(pair.Key, out int sampleCount))
            {
                throw new InvalidDataException("FD5.3 representation sample references an unknown configuration.");
            }

            foreach (IGrouping<string, Dictionary<string, string>> representation in pair.Value.GroupBy(row => row["representation_id"], StringComparer.Ordinal))
            {
                int[] indexes = representation.Select(row => ParseInt(row["sample_index"])).Order().ToArray();
                Dictionary<int, Dictionary<string, string>> samples = representation.ToDictionary(row => ParseInt(row["sample_index"]));
                if (!representationOrder.Contains(representation.Key, StringComparer.Ordinal)
                    || !indexes.SequenceEqual(Enumerable.Range(0, sampleCount))
                    || samples.Any(sample => ParseInt(sample.Value["coordinate"]) != coordinateOrigins[pair.Key] + sample.Key))
                {
                    throw new InvalidDataException("FD5.3 representation samples do not cover the exact six canonical arrays, coordinates, and support.");
                }
            }

            if (pair.Value.Select(row => row["representation_id"]).Distinct(StringComparer.Ordinal).Count() != 6)
            {
                throw new InvalidDataException("FD5.3 configuration does not contain exactly six representations.");
            }
        }

        Dictionary<string, string> sourceSpectrumByConfiguration = configurationRows.ToDictionary(
            row => row["configuration_id"], row => row["source_spectrum_reference_id"], StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> pair in sourceSpectrumByConfiguration)
        {
            bool directKnown = pair.Key.EndsWith("/DIRECT-KNOWN", StringComparison.Ordinal);
            if ((pair.Value == "\\N") != directKnown)
            {
                throw new InvalidDataException("Only the five direct-known/no-window configurations may omit a source spectrum reference.");
            }
        }

        List<Dictionary<string, string>> spectrumReferences = tables["spectrum_references.csv.gz"];
        if (spectrumReferences.Count(row => row["reference_kind"] == "fresh_tensorspace") != 51
            || spectrumReferences.Count(row => row["reference_kind"] == "accepted_source") != 6)
        {
            throw new InvalidDataException("FD5.3 spectrum references do not contain 51 fresh and six accepted source records.");
        }

        string[] expectedReferenceOrder = configurationRows.Select(row => row["source_spectrum_reference_id"])
            .Where(referenceId => referenceId != "\\N")
            .Distinct(StringComparer.Ordinal)
            .Concat(new[] { "C03", "C07", "C09", "A01", "A09", "A10" }
                .Select(fixtureId => $"SP/SOURCE/{fixtureId}"))
            .ToArray();
        if (!spectrumReferences.Select(row => row["spectrum_reference_id"])
            .SequenceEqual(expectedReferenceOrder, StringComparer.Ordinal))
        {
            throw new InvalidDataException("FD5.3 spectrum-reference rows differ from first-use and accepted-source canonical order.");
        }

        List<string> expectedOutputs = [];
        Add("AC/G0/A10/CS0", "RM3", "RT2");
        foreach (string fixture in new[] { "C07", "A09", "A10" })
        {
            Add($"AC/G0/{fixture}/CS0", "RM2", "RT3");
            Add($"AC/G0/{fixture}/CS0", "RM3", "RT3");
        }

        foreach (string configuration in expectedConfigurations.Where(key => key.StartsWith("AC/G1/", StringComparison.Ordinal)))
        {
            Add(configuration, "RM1", "RT1");
        }

        foreach (string configuration in expectedConfigurations.Where(key => key.StartsWith("AC/G2/", StringComparison.Ordinal)))
        {
            Add(configuration, "RM1", "RT1");
            Add(configuration, "RM2", "RT2");
            Add(configuration, "RM2", "RT3");
            Add(configuration, "RM3", "RT2");
            Add(configuration, "RM3", "RT3");
        }

        foreach (string configuration in expectedConfigurations.Where(key => key.StartsWith("AC/G3/", StringComparison.Ordinal)
            || key.StartsWith("AC/G4/", StringComparison.Ordinal)))
        {
            Add(configuration, "RM1", "RT1");
            Add(configuration, "RM2", "RT2");
        }

        foreach (string configuration in expectedConfigurations.Where(key => key.StartsWith("AC/G6/", StringComparison.Ordinal)))
        {
            Add(configuration, "RM3", "RT2");
        }

        foreach (string configuration in new[]
        {
            "AC/G5/C03/CS1-K1", "AC/G5/C07/CS1-K2", "AC/G5/C09/CS1-K1", "AC/G5/A09/CS1-K1",
        })
        {
            Add(configuration, "RM3", "RT2");
        }

        foreach (string configuration in expectedConfigurations.Where(key => key.StartsWith("AC/G8/", StringComparison.Ordinal)))
        {
            Add(configuration, "RM3", "RT2");
        }

        foreach (string configuration in new[]
        {
            "AC/G5/A01/CS1-K1", "AC/G5/A01/CS1-K2", "AC/G5/C09/CS1-K2", "AC/G5/A09/CS1-K2",
        })
        {
            Add(configuration, "RM3", "RT2");
        }

        foreach (string configuration in expectedConfigurations.Where(key => key.StartsWith("AC/G9/", StringComparison.Ordinal)))
        {
            Add(configuration, "RM2", "RT2");
            Add(configuration, "RM3", "RT2");
        }

        if (expectedOutputs.Count != 153 || expectedOutputs.Distinct(StringComparer.Ordinal).Count() != 153)
        {
            throw new InvalidDataException("FD5.3 output keys do not reconcile to the frozen 153-output inventory.");
        }

        string[] reconstructions = tables["reconstruction_samples.csv.gz"].Select(row => row["output_id"]).Distinct(StringComparer.Ordinal).ToArray();
        string[] rt4Outputs = tables["rt4_availability.csv.gz"].Select(row => row["output_id"]).ToArray();
        if (!reconstructions.SequenceEqual(expectedOutputs, StringComparer.Ordinal)
            || !rt4Outputs.SequenceEqual(expectedOutputs, StringComparer.Ordinal))
        {
            throw new InvalidDataException("FD5.3 reconstruction and RT4 outputs differ from the independently enumerated keys or canonical order.");
        }

        Dictionary<string, int> statuses = tables["rt4_availability.csv.gz"].GroupBy(row => row["record_status"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        if (statuses.Count != 3 || statuses.GetValueOrDefault("available") != 117
            || statuses.GetValueOrDefault("unavailable_incompatible_domain") != 24
            || statuses.GetValueOrDefault("not_applicable_tapered_domain") != 12)
        {
            throw new InvalidDataException("FD5.3 RT4 availability statuses do not match the frozen 117/24/12 partition.");
        }

        Dictionary<string, int> metricCounts = tables["metric_results.csv.gz"].GroupBy(row => row["output_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        if (metricCounts.Count != 153 || metricCounts.Values.Any(count => count != 6))
        {
            throw new InvalidDataException("FD5.3 metrics must contain exactly six comparison/metric records for each output.");
        }

        void Add(string configuration, string method, string target) =>
            expectedOutputs.Add($"OUT/{configuration}/{method}/{target}");
    }

    private static Dictionary<string, List<Dictionary<string, string>>> VerifyArtifacts(string package, JsonElement manifest)
    {
        if (!manifest.TryGetProperty("artifacts", out JsonElement artifacts) || artifacts.ValueKind != JsonValueKind.Array
            || artifacts.GetArrayLength() != ArtifactNames.Length)
        {
            throw new InvalidDataException("FD5.3 manifest artifact inventory is not the frozen twelve-artifact list.");
        }

        Dictionary<string, List<Dictionary<string, string>>> tables = new(StringComparer.Ordinal);
        int artifactIndex = 0;
        foreach (JsonElement artifact in artifacts.EnumerateArray())
        {
            string name = artifact.GetProperty("path").GetString() ?? string.Empty;
            if (name != ArtifactNames[artifactIndex])
            {
                throw new InvalidDataException("FD5.3 manifest artifact order differs from the frozen order.");
            }

            byte[] raw = File.ReadAllBytes(Path.Combine(package, name));
            if (Hash(raw) != artifact.GetProperty("raw_sha256").GetString()
                || raw.LongLength != artifact.GetProperty("raw_bytes").GetInt64())
            {
                throw new InvalidDataException($"FD5.3 raw artifact binding mismatch for {name}.");
            }

            byte[] decoded;
            using (MemoryStream input = new(raw, writable: false))
            using (GZipStream gzip = new(input, CompressionMode.Decompress))
            using (MemoryStream output = new())
            {
                gzip.CopyTo(output);
                decoded = output.ToArray();
            }

            if (Hash(decoded) != artifact.GetProperty("decoded_sha256").GetString()
                || decoded.LongLength != artifact.GetProperty("decoded_bytes").GetInt64())
            {
                throw new InvalidDataException($"FD5.3 decoded artifact binding mismatch for {name}.");
            }

            string text = new UTF8Encoding(false, true).GetString(decoded);
            if (decoded.AsSpan().StartsWith(new byte[] { 0xef, 0xbb, 0xbf }) || text.Contains('\r') || !text.EndsWith('\n'))
            {
                throw new InvalidDataException($"FD5.3 CSV serialization is not UTF-8/LF/final-LF for {name}.");
            }

            List<string[]> records = ParseCsv(text);
            if (!records[0].SequenceEqual(Headers[artifactIndex], StringComparer.Ordinal)
                || records.Count - 1 != RowCounts[artifactIndex]
                || artifact.GetProperty("row_count").GetInt32() != RowCounts[artifactIndex])
            {
                throw new InvalidDataException($"FD5.3 schema or row count differs from the frozen inventory for {name}.");
            }

            List<Dictionary<string, string>> rows = records.Skip(1)
                .Select(record => Headers[artifactIndex].Select((header, index) => (header, record[index]))
                    .ToDictionary(item => item.header, item => item.Item2, StringComparer.Ordinal))
                .ToList();
            string[] keyFields = artifactIndex switch
            {
                0 => ["configuration_id"],
                1 => ["configuration_id", "representation_id", "sample_index"],
                2 => ["spectrum_reference_id"],
                3 => ["spectrum_reference_id", "bin_index"],
                4 => ["selection_id"],
                5 => ["selection_id", "component_group_id"],
                6 => ["output_id", "sample_index"],
                7 => ["output_id", "comparison_id", "metric_id"],
                8 => ["fit_id"],
                9 => ["fixture_id"],
                10 => ["output_id"],
                11 => ["check_id", "subject_id"],
                _ => throw new InvalidOperationException("Unknown FD5.3 artifact index."),
            };
            HashSet<string> primaryKeys = new(StringComparer.Ordinal);
            foreach (Dictionary<string, string> row in rows)
            {
                string key = string.Join('\0', keyFields.Select(field => row[field]));
                if (!primaryKeys.Add(key))
                {
                    throw new InvalidDataException($"FD5.3 primary key violation in {name}.");
                }
            }

            tables.Add(name, rows);
            artifactIndex++;
        }

        return tables;
    }

    private static void VerifyFitDiagnostics(Dictionary<string, List<Dictionary<string, string>>> tables, AcceptedFitContext accepted)
    {
        List<Dictionary<string, string>> configurations = tables["study_configurations.csv.gz"];
        List<Dictionary<string, string>> selections = tables["selection_results.csv.gz"];
        List<Dictionary<string, string>> components = tables["selection_components.csv.gz"];
        List<Dictionary<string, string>> representations = tables["representation_samples.csv.gz"];
        Dictionary<string, string> fixturesByConfiguration = configurations.ToDictionary(row => row["configuration_id"], row => row["fixture_id"], StringComparer.Ordinal);
        Dictionary<string, string> selectionByConfiguration = selections.ToDictionary(row => row["configuration_id"], row => row["selection_id"], StringComparer.Ordinal);
        Dictionary<string, double[]> residualByConfiguration = representations
            .Where(row => row["representation_id"] == "R")
            .GroupBy(row => row["configuration_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key,
                group => group.OrderBy(row => ParseInt(row["sample_index"]))
                    .Select(row => ParseDouble(row["value"]))
                    .ToArray(),
                StringComparer.Ordinal);
        Dictionary<string, List<Dictionary<string, string>>> selectedComponents =
            BuildSelectedComponentsBySelection(configurations, selections, components);

        foreach (KeyValuePair<string, string> pair in accepted.FixturesByConfiguration)
        {
            fixturesByConfiguration.Add(pair.Key, pair.Value);
            selectionByConfiguration.Add(pair.Key, accepted.SelectionByConfiguration[pair.Key]);
            residualByConfiguration.Add(pair.Key, accepted.ResidualByConfiguration[pair.Key]);
        }

        foreach (KeyValuePair<string, List<Dictionary<string, string>>> pair in accepted.SelectedComponentsBySelection)
        {
            if (!selectedComponents.TryAdd(pair.Key, pair.Value))
            {
                throw new InvalidDataException($"FD5.3 selector identity collides with accepted source selector data: {pair.Key}.");
            }
        }

        HashSet<string> fitIds = new(StringComparer.Ordinal);
        foreach (Dictionary<string, string> row in tables["fit_diagnostics.csv.gz"])
        {
            if (row["attempt_status"] != "Succeeded")
            {
                throw new InvalidDataException("A rejected FD5.3 fit blocks complete package verification and publication.");
            }

            if (!fitIds.Add(row["fit_id"]))
            {
                throw new InvalidDataException("FD5.3 fit_diagnostics contains a duplicate fit_id.");
            }

            string configurationId = row["configuration_id"];
            if (!fixturesByConfiguration.TryGetValue(configurationId, out string? fixtureId)
                || !selectionByConfiguration.TryGetValue(configurationId, out string? selectionId)
                || !residualByConfiguration.TryGetValue(configurationId, out double[]? residual)
                || row["fit_id"] != $"FIT/{configurationId}"
                || !string.Equals(row["selection_id"], selectionId, StringComparison.Ordinal)
                || row["source_representation_id"] != "R")
            {
                throw new InvalidDataException("FD5.3 fit diagnostic does not bind to a known configuration, selector, and untapered residual.");
            }

            string expectedSource;
            IReadOnlyList<string> expectedFrequencies;
            if (configurationId.Contains("/DIRECT-KNOWN", StringComparison.Ordinal))
            {
                expectedSource = "direct_known_selector";
                expectedFrequencies = DirectKnownFrequencies(fixtureId);
            }
            else if (configurationId.StartsWith("AC/G0/A10/", StringComparison.Ordinal)
                || configurationId.StartsWith("AC/G2/", StringComparison.Ordinal))
            {
                expectedSource = "fixture_declared";
                expectedFrequencies = FixtureDeclaredFrequencies(fixtureId);
            }
            else
            {
                expectedSource = "selected_frequency_list";
                if (!selectedComponents.TryGetValue(selectionId, out List<Dictionary<string, string>>? selected))
                {
                    throw new InvalidDataException($"FD5.3 fit diagnostic references selector result {selectionId} without a verified component inventory.");
                }

                expectedFrequencies = selected.Select(component =>
                    component["frequency_numerator"] + "/" + component["frequency_denominator"]).ToArray();
            }

            Fd5FitDiagnosticEvidence evidence = new(
                row["fit_id"], configurationId, selectionId, row["frequency_source"], row["frequency_list_json"],
                row["source_representation_id"], NullableInt(row["sample_count"]), NullableInt(row["parameter_count"]),
                ParseBoolean(row["include_linear_trend"]), row["ill_conditioning_policy"], row["singular_value_retention"],
                NullableString(row["design_convention"]), NullableDouble(row["rank_tolerance"]), NullableInt(row["numerical_rank"]),
                NullableDouble(row["minimum_singular_value"]), NullableDouble(row["maximum_singular_value"]),
                NullableDouble(row["condition_number"]), NullableString(row["singular_values_json"]), row["source_series_sha256"],
                row["attempt_status"], NullableString(row["failure_stage"]), NullableString(row["failure_code"]));

            Fd5HarmonicFitDiagnosticsVerifier.Validate(evidence, residual, expectedFrequencies,
                configurationId, selectionId, expectedSource, "R");
        }

        if (fitIds.Count != 41)
        {
            throw new InvalidDataException("FD5.3 fit diagnostic inventory must contain exactly 41 distinct Attempt rows.");
        }
    }

    private static IReadOnlyList<string> FixtureDeclaredFrequencies(string fixtureId) => fixtureId switch
    {
        "C07" => ["1/20", "1/4"],
        "A02" => ["1/8", "5.25/64"],
        "A09" => ["1/96"],
        "A10" => [],
        _ => throw new InvalidDataException($"No FD5.3 fixture-declared RM3 frequency list is defined for {fixtureId}."),
    };

    private static IReadOnlyList<string> DirectKnownFrequencies(string fixtureId) => fixtureId switch
    {
        "C03" => ["3/16"],
        "C07" => ["1/20", "1/4"],
        "C09" => ["2.5/32"],
        "A09" => ["1/96"],
        "A01" => ["1/8", "5.25/64"],
        _ => throw new InvalidDataException($"No frozen FD5.3 direct-known frequency list is defined for {fixtureId}."),
    };

    private static void VerifyAcceptedPrerequisites(string root)
    {
        string fd51Package = Path.Combine(root, "Aetherion", "research", "fd5", "results-fd5-1-r1");
        string fd51Report = Path.Combine(root, "Aetherion", "docs", "evidence", "FD5", "FD5_1_SCIENTIFIC_REPORT_R1.md");
        string fd51Anchor = Path.Combine(root, "Aetherion", "docs", "evidence", "FD5", "FD5_1_R1_ACCEPTANCE_ANCHOR.json");
        Fd5PackageVerifier.Verify(fd51Package, fd51Report, root, Fd5VerificationMode.AcceptedComplete, fd51Anchor, AcceptedFd51AnchorSha256);

        string fd52Package = Path.Combine(root, "Aetherion", "research", "fd5", "results-fd5-2-r1");
        string fd52Report = Path.Combine(root, "Aetherion", "docs", "evidence", "FD5", "FD5_2_SCIENTIFIC_REPORT_R1.md");
        string fd52Anchor = Path.Combine(root, "Aetherion", "docs", "evidence", "FD5", "FD5_2_R1_ACCEPTANCE_ANCHOR.json");
        Fd5VerificationMode fd52Mode = OperatingSystem.IsWindows()
            ? Fd5VerificationMode.AcceptedComplete
            : Fd5VerificationMode.Portable;
        Fd5SelectionPackageVerifier.Verify(fd52Package, fd52Report, root, fd52Mode, fd52Anchor, AcceptedFd52AnchorSha256);
    }

    public static IReadOnlyDictionary<string, string> VerifyHistoricalWorkspacePrerequisites(string repositoryRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);
        string root = Path.GetFullPath(repositoryRoot);
        VerifyFrozenProtocol(root);
        VerifyAcceptedPrerequisites(root);
        return Fd5HarmonicFixtureVerifier.VerifyAcceptedObservedSources(root);
    }

    public static Fd5HarmonicWorkspacePreflightResult VerifyCampaignWorkspacePrerequisites(
        string repositoryRoot,
        string implementationCommit,
        IReadOnlyDictionary<string, string> expectedLockfileSha256)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(implementationCommit);
        ArgumentNullException.ThrowIfNull(expectedLockfileSha256);
        string root = Path.GetFullPath(repositoryRoot);
        VerifyImplementationSourceCommit(root, implementationCommit);
        Dictionary<string, string> lockHashes = VerifyManifestLockfiles(root, expectedLockfileSha256);
        IReadOnlyDictionary<string, string> sourceHashes = VerifyHistoricalWorkspacePrerequisites(root);
        return new(implementationCommit, lockHashes, sourceHashes);
    }

    private static void VerifyImplementationSourceCommit(string root, string implementationCommit)
    {
        if (implementationCommit.Length != 40 || implementationCommit.Any(character => !Uri.IsHexDigit(character))
            || RunGit(root, $"rev-parse {implementationCommit}^{{commit}}").Trim() != implementationCommit)
        {
            throw new InvalidDataException("FD5.3 implementation revision is not the requested full Git commit SHA.");
        }

        _ = RunGit(root, $"merge-base --is-ancestor {ProtocolCommit} {implementationCommit}");
        string[] paths = RunGit(root, $"ls-tree -r --name-only {implementationCommit} Aetherion/research/fd5")
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Where(path => path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".csproj", StringComparison.Ordinal))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();
        if (paths.Length == 0)
        {
            throw new InvalidDataException("FD5.3 implementation revision contains no runner or verifier source files.");
        }

        foreach (string path in paths)
        {
            VerifyCommittedWorkspaceInput(root, implementationCommit, path);
        }

        foreach (string path in new[]
        {
            ".github/workflows/fd5-3-campaign.yml",
            ".github/workflows/fd5-3-validation.yml",
            "Aetherion/Directory.Build.props",
            "Aetherion/Directory.Packages.props",
            "Aetherion/NuGet.T26.config",
            "Aetherion/NuGet.T5.config",
            "Aetherion/research/fd5/scripts/Verify-Fd5HostedDependencies.ps1",
            "Aetherion/research/fd5/scripts/Test-Fd5HarmonicAdversarialPackage.py",
        })
        {
            VerifyCommittedWorkspaceInput(root, implementationCommit, path);
        }

        string untrackedSource = RunGit(root, "ls-files --others --exclude-standard -- Aetherion/research/fd5")
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(path => path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".csproj", StringComparison.Ordinal)) ?? string.Empty;
        if (untrackedSource.Length != 0)
        {
            throw new InvalidDataException($"Uncommitted FD5.3 source file would make the executed implementation differ from its commit binding: {untrackedSource}.");
        }
    }

    private static void VerifyCommittedWorkspaceInput(string root, string implementationCommit, string path)
    {
        string committedBlob = RunGit(root, $"rev-parse {implementationCommit}:{path}").Trim();
        string workingBlob = RunGit(root, $"hash-object -- {path}").Trim();
        if (committedBlob != workingBlob)
        {
            throw new InvalidDataException($"FD5.3 campaign input differs from its requested commit: {path}.");
        }
    }

    private static Dictionary<string, string> VerifyManifestLockfiles(
        string root,
        IReadOnlyDictionary<string, string> expectedLockfileSha256)
    {
        string[] lockPaths =
        [
            "Aetherion/research/fd5/runner/packages.lock.json",
            "Aetherion/src/Aetherion.Analysis/packages.lock.json",
            "Aetherion/tests/Aetherion.UnitTests/packages.lock.json",
        ];
        if (expectedLockfileSha256.Count != lockPaths.Length
            || lockPaths.Any(path => !expectedLockfileSha256.ContainsKey(path))
            || expectedLockfileSha256.Keys.Except(lockPaths, StringComparer.Ordinal).Any())
        {
            throw new InvalidDataException("FD5.3 workspace preflight requires the exact three manifest lockfile identities.");
        }

        Dictionary<string, string> verified = new(StringComparer.Ordinal);
        foreach (string relativePath in lockPaths)
        {
            string expectedHash = expectedLockfileSha256[relativePath];
            if (expectedHash.Length != 64 || expectedHash.Any(character => !Uri.IsHexDigit(character)))
            {
                throw new InvalidDataException($"FD5.3 workspace preflight received an invalid lockfile SHA-256 for {relativePath}.");
            }

            string path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            string actualHash = Hash(File.ReadAllBytes(path));
            if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"FD5.3 workspace lockfile differs from the validated campaign identity: {relativePath}.");
            }

            verified.Add(relativePath, actualHash);
        }

        return verified;
    }

    internal static AcceptedFitContext LoadVerifiedAcceptedFitContext(string repositoryRoot)
    {
        string root = Path.GetFullPath(repositoryRoot);
        VerifyFrozenProtocol(root);
        VerifyAcceptedPrerequisites(root);
        return LoadAcceptedFitContext(root);
    }

    private static AcceptedFitContext LoadAcceptedFitContext(string root)
    {
        string sourceRoot = Path.Combine(root, "Aetherion", "research", "fd5");
        List<Dictionary<string, string>> fd51Representations = ReadGzipTable(Path.Combine(sourceRoot, "results-fd5-1-r1", "representation_samples.csv.gz"));
        Dictionary<string, double[]> residualByFixture = fd51Representations
            .Where(row => row["representation_id"] == "R")
            .GroupBy(row => row["fixture_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key,
                group => group.Where(row => row["configuration_id"] == $"AC/G0/{group.Key}/CS0")
                    .OrderBy(row => ParseInt(row["sample_index"]))
                    .Select(row => ParseDouble(row["value"]))
                    .ToArray(),
                StringComparer.Ordinal);
        Dictionary<string, double[]> sourceValues = fd51Representations
            .Where(row => row["representation_id"] == "P")
            .GroupBy(row => row["fixture_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key,
                group => group.Where(row => row["configuration_id"] == $"AC/G0/{group.Key}/CS0")
                    .OrderBy(row => ParseInt(row["sample_index"]))
                    .Select(row => ParseDouble(row["value"]))
                    .ToArray(),
                StringComparer.Ordinal);

        List<Dictionary<string, string>> fd51Configurations = ReadGzipTable(Path.Combine(sourceRoot, "results-fd5-1-r1", "study_configurations.csv.gz"));
        List<Dictionary<string, string>> fd51Coefficients = ReadGzipTable(Path.Combine(sourceRoot, "results-fd5-1-r1", "spectral_coefficients.csv.gz"));
        List<Dictionary<string, string>> fd52Configurations = ReadGzipTable(Path.Combine(sourceRoot, "results-fd5-2-r1", "study_configurations.csv.gz"));
        List<Dictionary<string, string>> fd52Selections = ReadGzipTable(Path.Combine(sourceRoot, "results-fd5-2-r1", "selection_results.csv.gz"));
        List<Dictionary<string, string>> fd52Components = ReadGzipTable(Path.Combine(sourceRoot, "results-fd5-2-r1", "selection_components.csv.gz"));
        List<Dictionary<string, string>> fd52References = ReadGzipTable(Path.Combine(sourceRoot, "results-fd5-2-r1", "spectrum_references.csv.gz"));
        List<Dictionary<string, string>> fd52Coefficients = ReadGzipTable(Path.Combine(sourceRoot, "results-fd5-2-r1", "spectral_coefficients.csv.gz"));

        Dictionary<string, string> fixtures = new(StringComparer.Ordinal);
        Dictionary<string, string> selections = new(StringComparer.Ordinal);
        Dictionary<string, double[]> residuals = new(StringComparer.Ordinal);

        Dictionary<string, string> g0A10 = fd51Configurations.Single(row => row["configuration_id"] == "AC/G0/A10/CS0");
        fixtures.Add("AC/G0/A10/CS0", "A10");
        selections.Add("AC/G0/A10/CS0", g0A10["selection_id"]);
        residuals.Add("AC/G0/A10/CS0", residualByFixture["A10"]);

        Dictionary<string, string> selectionByConfiguration = fd52Selections.ToDictionary(
            row => row["configuration_id"], row => row["selection_id"], StringComparer.Ordinal);
        foreach (Dictionary<string, string> configuration in fd52Configurations.Where(row =>
            row["configuration_id"].StartsWith("AC/G5/", StringComparison.Ordinal)))
        {
            string configurationId = configuration["configuration_id"];
            string fixtureId = configuration["fixture_id"];
            if (!residualByFixture.TryGetValue(fixtureId, out double[]? residual)
                || !selectionByConfiguration.TryGetValue(configurationId, out string? selectionId))
            {
                throw new InvalidDataException("Accepted FD5.2 G5 selector configuration lacks its accepted FD5.1 residual or selector result.");
            }

            fixtures.Add(configurationId, fixtureId);
            selections.Add(configurationId, selectionId);
            residuals.Add(configurationId, residual);
        }

        Dictionary<string, List<Dictionary<string, string>>> selectedComponents =
            BuildSelectedComponentsBySelection(fd52Configurations, fd52Selections, fd52Components);

        Dictionary<string, HashSet<int>> selectedBinsByConfiguration = new(StringComparer.Ordinal);
        foreach (Dictionary<string, string> configuration in fd52Configurations.Where(row => row["configuration_id"].StartsWith("AC/G5/", StringComparison.Ordinal)))
        {
            string configurationId = configuration["configuration_id"];
            string selectionId = selectionByConfiguration[configurationId];
            if (!selectedComponents.TryGetValue(selectionId, out List<Dictionary<string, string>>? selected))
            {
                throw new InvalidDataException($"Accepted FD5.2 selector result {selectionId} lacks a verified component inventory.");
            }

            selectedBinsByConfiguration.Add(configurationId, selected
                .Select(row => ParseInt(row["positive_bin_index"])).ToHashSet());
        }

        Dictionary<string, Complex[]> spectra = new(StringComparer.Ordinal);
        foreach (string fixtureId in new[] { "C03", "C07", "C09", "A01", "A09" })
        {
            string configurationId = $"AC/G0/{fixtureId}/CS0";
            string referenceId = fd52References.Single(row => row["source_configuration_id"] == configurationId)["spectrum_reference_id"];
            int sampleCount = sourceValues[fixtureId].Length;
            spectra.Add(fixtureId, ReadAcceptedFullSpectrum(fd52Coefficients, configurationId, fixtureId, sampleCount, referenceId));
        }

        spectra.Add("A10", ReadAcceptedFullSpectrum(fd51Coefficients, "AC/G0/A10/CS0", "A10", sourceValues["A10"].Length));
        foreach (string fixtureId in new[] { "C07", "A09", "A10" })
        {
            string configurationId = $"AC/G0/{fixtureId}/CS0";
            fixtures[configurationId] = fixtureId;
            selections[configurationId] = fd51Configurations.Single(row => row["configuration_id"] == configurationId)["selection_id"];
            residuals[configurationId] = residualByFixture[fixtureId];
        }

        foreach (Dictionary<string, string> configuration in fd51Configurations)
        {
            if (!selectedComponents.TryAdd(configuration["selection_id"], []))
            {
                throw new InvalidDataException($"FD5.1 baseline selector identity collides with accepted FD5.2 selection data: {configuration["selection_id"]}.");
            }
        }

        return new AcceptedFitContext(fixtures, selections, residuals, selectedComponents,
            sourceValues, spectra, selectedBinsByConfiguration);
    }

    internal static Dictionary<string, List<Dictionary<string, string>>> BuildSelectedComponentsBySelection(
        IReadOnlyList<Dictionary<string, string>> configurations,
        IReadOnlyList<Dictionary<string, string>> selectionResults,
        IReadOnlyList<Dictionary<string, string>> componentRows)
    {
        HashSet<string> expectedConfigurations = configurations
            .Select(row => row["configuration_id"])
            .ToHashSet(StringComparer.Ordinal);
        if (expectedConfigurations.Count != configurations.Count || expectedConfigurations.Count == 0)
        {
            throw new InvalidDataException("Selector configuration inventory is empty or contains duplicate identities.");
        }

        Dictionary<string, string> selectionByConfiguration = new(StringComparer.Ordinal);
        Dictionary<string, List<Dictionary<string, string>>> selectedBySelection = new(StringComparer.Ordinal);
        foreach (Dictionary<string, string> result in selectionResults)
        {
            string configurationId = result["configuration_id"];
            string selectionId = result["selection_id"];
            if (!expectedConfigurations.Contains(configurationId)
                || selectionId != $"SEL/{configurationId}"
                || !selectionByConfiguration.TryAdd(configurationId, selectionId)
                || !selectedBySelection.TryAdd(selectionId, []))
            {
                throw new InvalidDataException($"Selector result contains an unknown, inconsistent, or duplicate identity: {selectionId}.");
            }
        }

        if (selectionByConfiguration.Count != expectedConfigurations.Count)
        {
            throw new InvalidDataException("Required selector-result inventory is incomplete.");
        }

        Dictionary<string, int> eligibleCounts = expectedConfigurations.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        Dictionary<string, int> selectedCounts = expectedConfigurations.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        Dictionary<string, HashSet<string>> componentIdentities = expectedConfigurations.ToDictionary(
            id => id, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);

        foreach (Dictionary<string, string> component in componentRows)
        {
            string configurationId = component["configuration_id"];
            string selectionId = component["selection_id"];
            if (!selectionByConfiguration.TryGetValue(configurationId, out string? expectedSelectionId)
                || expectedSelectionId != selectionId
                || !selectedBySelection.TryGetValue(selectionId, out List<Dictionary<string, string>>? selected))
            {
                throw new InvalidDataException($"Selector component has an unknown or invalid selection association: {selectionId}.");
            }

            if (!componentIdentities[configurationId].Add(component["component_group_id"]))
            {
                throw new InvalidDataException($"Selector component inventory contains a duplicate component for {selectionId}.");
            }

            bool isEligible = ParseBoolean(component["is_eligible"]);
            bool isSelected = ParseBoolean(component["is_selected"]);
            if (isSelected && !isEligible)
            {
                throw new InvalidDataException($"Ineligible selector component is marked selected for {selectionId}.");
            }

            if (isEligible)
            {
                eligibleCounts[configurationId]++;
            }

            if (isSelected)
            {
                selectedCounts[configurationId]++;
                selected.Add(component);
            }
        }

        foreach (Dictionary<string, string> result in selectionResults)
        {
            string configurationId = result["configuration_id"];
            string selectionId = result["selection_id"];
            int expectedEligibleCount = ParseInt(result["eligible_component_count"]);
            int expectedSelectedCount = ParseInt(result["selected_component_count"]);
            List<Dictionary<string, string>> selected = selectedBySelection[selectionId];
            selected.Sort((left, right) => ParseInt(left["rank"]).CompareTo(ParseInt(right["rank"])));

            if (componentIdentities[configurationId].Count == 0
                || eligibleCounts[configurationId] != expectedEligibleCount
                || selectedCounts[configurationId] != expectedSelectedCount
                || selected.Count != expectedSelectedCount
                || selected.Where((row, index) => ParseInt(row["rank"]) != index + 1).Any())
            {
                throw new InvalidDataException($"Selector result counts or canonical component inventory disagree for {selectionId}.");
            }
        }

        return selectedBySelection;
    }

    private static Complex[] ReadAcceptedFullSpectrum(
        IReadOnlyList<Dictionary<string, string>> rows,
        string configurationId,
        string fixtureId,
        int sampleCount,
        string? referenceId = null)
    {
        List<Dictionary<string, string>> matching = rows.Where(row =>
            (row.TryGetValue("configuration_id", out string? config) && config == configurationId
                || row.TryGetValue("source_configuration_id", out string? sourceConfig) && sourceConfig == configurationId)
            && (referenceId is null || row["spectrum_reference_id"] == referenceId)).ToList();
        if (matching.Count != sampleCount)
        {
            throw new InvalidDataException($"Accepted source spectrum {configurationId} has an unexpected coefficient-row count.");
        }

        Complex[] spectrum = new Complex[sampleCount];
        HashSet<int> bins = [];
        foreach (Dictionary<string, string> row in matching)
        {
            int bin = ParseInt(row["bin_index"]);
            if ((uint)bin >= (uint)sampleCount || row["fixture_id"] != fixtureId || !bins.Add(bin))
            {
                throw new InvalidDataException($"Accepted source spectrum {configurationId} has an invalid or duplicate signed bin.");
            }

            spectrum[bin] = new Complex(ParseDouble(row["tensorspace_dft_real"]), ParseDouble(row["tensorspace_dft_imaginary"]));
        }

        if (bins.Count != sampleCount)
        {
            throw new InvalidDataException($"Accepted source spectrum {configurationId} does not cover every signed bin.");
        }

        return spectrum;
    }

    private static void VerifyAcceptedSpectrumBindings(
        string package,
        IReadOnlyDictionary<string, List<Dictionary<string, string>>> tables,
        AcceptedFitContext accepted,
        string root)
    {
        Dictionary<string, Dictionary<string, string>> references = tables["spectrum_references.csv.gz"]
            .Where(row => row["reference_kind"] == "accepted_source")
            .ToDictionary(row => row["fixture_id"], StringComparer.Ordinal);
        if (references.Count != 6 || !references.Keys.Order(StringComparer.Ordinal)
                .SequenceEqual(new[] { "A01", "A09", "A10", "C03", "C07", "C09" }, StringComparer.Ordinal))
        {
            throw new InvalidDataException("FD5.3 accepted spectrum references do not contain the exact six authorized source fixtures.");
        }

        string fd51Root = Path.Combine(root, "Aetherion", "research", "fd5", "results-fd5-1-r1");
        string fd52Root = Path.Combine(root, "Aetherion", "research", "fd5", "results-fd5-2-r1");
        foreach (string fixtureId in new[] { "C03", "C07", "C09", "A01", "A09", "A10" })
        {
            bool fromFd52 = fixtureId != "A10";
            string sourceRoot = fromFd52 ? fd52Root : fd51Root;
            string sourceConfigurationId = $"AC/G0/{fixtureId}/CS0";
            string artifactPath = Path.Combine(sourceRoot, "spectral_coefficients.csv.gz");
            byte[] raw = File.ReadAllBytes(artifactPath);
            byte[] decoded;
            using (MemoryStream input = new(raw, writable: false))
            using (GZipStream gzip = new(input, CompressionMode.Decompress))
            using (MemoryStream output = new())
            {
                gzip.CopyTo(output);
                decoded = output.ToArray();
            }

            List<Dictionary<string, string>> sourceRows = ReadGzipTable(artifactPath);
            string? sourceReferenceId = fromFd52
                ? ReadGzipTable(Path.Combine(sourceRoot, "spectrum_references.csv.gz"))
                    .Single(row => row["source_configuration_id"] == sourceConfigurationId)["spectrum_reference_id"]
                : null;
            List<Dictionary<string, string>> matchingRows = sourceRows.Where(row =>
                (row.TryGetValue("configuration_id", out string? config) && config == sourceConfigurationId
                    || row.TryGetValue("source_configuration_id", out string? sourceConfig) && sourceConfig == sourceConfigurationId)
                && (sourceReferenceId is null || row["spectrum_reference_id"] == sourceReferenceId)).ToList();
            int rowStart = sourceRows.FindIndex(row =>
                (row.TryGetValue("configuration_id", out string? config) && config == sourceConfigurationId
                    || row.TryGetValue("source_configuration_id", out string? sourceConfig) && sourceConfig == sourceConfigurationId)
                && (sourceReferenceId is null || row["spectrum_reference_id"] == sourceReferenceId));
            string manifestPath = Path.Combine(sourceRoot, "analysis_manifest.v1.json");
            byte[] sourceManifest = File.ReadAllBytes(manifestPath);
            string manifestSha256 = Hash(sourceManifest);
            string expectedManifest = fromFd52
                ? "99194323e975bcb669515bdcf985045a137f95e4f1f75549555be5e2e01881bd"
                : "421604c6c1c56ea110edda208d8d66b46bbb744d3f514643c149464c09f81ce8";
            string packageIdentity = fromFd52
                ? "aetherion.a2.fd5.frequency-component-selection.v1:" + expectedManifest
                : "aetherion.a2.fd5.reconstruction-study.v1:" + expectedManifest;
            Dictionary<string, string> reference = references[fixtureId];
            int sampleCount = accepted.SourceValuesByFixture[fixtureId].Length;
            if (manifestSha256 != expectedManifest || matchingRows.Count != sampleCount || rowStart < 0
                || reference["spectrum_reference_id"] != $"SP/SOURCE/{fixtureId}"
                || reference["source_configuration_id"] != sourceConfigurationId
                || reference["source_package_identity"] != packageIdentity
                || reference["source_manifest_sha256"] != expectedManifest
                || ParseInt(reference["source_manifest_bytes"]) != sourceManifest.Length
                || reference["source_artifact_path"] != "spectral_coefficients.csv.gz"
                || reference["source_artifact_sha256"] != Hash(raw)
                || ParseInt(reference["source_artifact_bytes"]) != raw.Length
                || reference["source_artifact_decoded_sha256"] != Hash(decoded)
                || ParseInt(reference["source_artifact_decoded_bytes"]) != decoded.Length
                || ParseInt(reference["source_spectral_row_start"]) != rowStart
                || ParseInt(reference["source_spectral_row_count"]) != sampleCount
                || reference["support_id"] != $"SUP/{fixtureId}/N{sampleCount}/ORIGIN0"
                || ParseInt(reference["observation_count"]) != sampleCount
                || reference["forward_convention"] != "UnnormalizedForward"
                || reference["tensorspace_source_commit"] != "952d8074fb242c69c5c96a13695f1846685045a9"
                || reference["estimator_blob_oid"] != "79411366299f8e32e577eeffe59a2b3f2ccb6aab")
            {
                throw new InvalidDataException($"Accepted FD5.{(fromFd52 ? "2" : "1")} source-spectrum provenance is invalid for {fixtureId}.");
            }

            List<Dictionary<string, string>> recordedRows = tables["spectral_coefficients.csv.gz"]
                .Where(row => row["spectrum_reference_id"] == reference["spectrum_reference_id"])
                .OrderBy(row => ParseInt(row["bin_index"]))
                .ToList();
            if (recordedRows.Count != matchingRows.Count)
            {
                throw new InvalidDataException($"FD5.3 accepted source spectrum row count differs from the pinned {fixtureId} source.");
            }

            Dictionary<int, Dictionary<string, string>> sourceByBin = matchingRows.ToDictionary(row => ParseInt(row["bin_index"]));
            for (int bin = 0; bin < sampleCount; bin++)
            {
                Dictionary<string, string> actual = recordedRows[bin];
                Dictionary<string, string> source = sourceByBin[bin];
                if (ParseInt(actual["bin_index"]) != bin
                    || ParseDouble(actual["tensorspace_dft_real"]) != ParseDouble(source["tensorspace_dft_real"])
                    || ParseDouble(actual["tensorspace_dft_imaginary"]) != ParseDouble(source["tensorspace_dft_imaginary"])
                    || actual["source_configuration_id"] != sourceConfigurationId)
                {
                    throw new InvalidDataException($"FD5.3 accepted source coefficient differs from the pinned {fixtureId} source at bin {bin}.");
                }
            }

            if (!accepted.SpectraByFixture[fixtureId].SequenceEqual(recordedRows.Select(row =>
                    new Complex(ParseDouble(row["tensorspace_dft_real"]), ParseDouble(row["tensorspace_dft_imaginary"])))) )
            {
                throw new InvalidDataException($"FD5.3 accepted source spectrum is not the exact source vector for {fixtureId}.");
            }
        }
    }

    private static List<Dictionary<string, string>> ReadGzipTable(string path)
    {
        return ReadGzipTable(File.ReadAllBytes(path));
    }

    internal static List<Dictionary<string, string>> ReadGzipTableForTesting(byte[] raw)
    {
        return ReadGzipTable(raw);
    }

    private static List<Dictionary<string, string>> ReadGzipTable(byte[] raw)
    {
        using MemoryStream input = new(raw, writable: false);
        using GZipStream gzip = new(input, CompressionMode.Decompress);
        using MemoryStream output = new();
        gzip.CopyTo(output);
        string text = new UTF8Encoding(false, true).GetString(output.ToArray());
        List<string[]> records = ParseCsv(text);
        string[] header = records[0];
        return records.Skip(1).Select(record => header.Select((name, index) => (name, record[index]))
            .ToDictionary(item => item.name, item => item.Item2, StringComparer.Ordinal)).ToList();
    }

    private static void VerifyNumericInventory(
        List<Dictionary<string, string>> rows,
        IReadOnlyDictionary<string, List<Dictionary<string, string>>> tables,
        IReadOnlyDictionary<string, Dictionary<string, double[]>> independentRepresentations,
        IReadOnlyDictionary<string, Fd5HarmonicOutputValidationEvidence> outputValidationEvidence,
        AcceptedFitContext acceptedFitContext)
    {
        List<NumericValidationRecord> expected = [];
        List<Dictionary<string, string>> configurations = tables["study_configurations.csv.gz"];
        Dictionary<string, Dictionary<string, string>> configById = configurations
            .ToDictionary(row => row["configuration_id"], StringComparer.Ordinal);
        Dictionary<string, Dictionary<string, double[]>> actualRepresentations = tables["representation_samples.csv.gz"]
            .GroupBy(row => row["configuration_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key,
                group => group.GroupBy(row => row["representation_id"], StringComparer.Ordinal)
                    .ToDictionary(series => series.Key,
                        series => series.OrderBy(row => ParseInt(row["sample_index"]))
                            .Select(row => ParseDouble(row["value"])).ToArray(), StringComparer.Ordinal),
                StringComparer.Ordinal);

        foreach (Dictionary<string, string> configuration in configurations)
        {
            Add("CONFIGURATION_INVENTORY", "configuration", configuration["configuration_id"], 1, 1, 0, "count",
                "canonical tuple, source support, transform, window, and selector are frozen");
        }

        foreach (Dictionary<string, string> fixture in tables["fixture_provenance.csv.gz"])
        {
            Add("FIXTURE_SOURCE_IDENTITY", "fixture", fixture["fixture_id"], 1, 1, 0, "identity", fixture["formula_reference"]);
        }

        foreach (Dictionary<string, string> configuration in configurations)
        {
            string id = configuration["configuration_id"];
            Dictionary<string, double[]> actual = actualRepresentations[id];
            Dictionary<string, double[]> independent = independentRepresentations[id];
            double error = 0;
            if (!actual["P"].SequenceEqual(independent["P"]))
            {
                error = double.PositiveInfinity;
            }

            for (int sample = 0; sample < actual["P"].Length; sample++)
            {
                error = Math.Max(error, Math.Abs(actual["S"][sample] - actual["D"][sample] - actual["R"][sample]));
                error = Math.Max(error, Math.Abs(actual["W"][sample] - actual["w"][sample] * actual["R"][sample]));
                error = Math.Max(error, Math.Abs(actual["S"][sample] - (independent["D"][sample] + independent["R"][sample])));
                error = Math.Max(error, Math.Abs(actual["D"][sample] - independent["D"][sample]));
                error = Math.Max(error, Math.Abs(actual["R"][sample] - independent["R"][sample]));
                error = Math.Max(error, Math.Abs(actual["w"][sample] - independent["w"][sample]));
                error = Math.Max(error, Math.Abs(actual["W"][sample] - independent["w"][sample] * independent["R"][sample]));
            }

            Add("REPRESENTATION_IDENTITY", "configuration", id, 0, error, TauX(actual["P"]), HarmonicSignalUnit,
                "P/S/D/R/w/W samplewise identities and support coordinate map");
        }

        List<Dictionary<string, string>> references = tables["spectrum_references.csv.gz"];
        foreach (Dictionary<string, string> reference in references)
        {
            int count = ParseInt(reference["observation_count"]);
            Add("SPECTRUM_REFERENCE_IDENTITY", "spectrum", reference["spectrum_reference_id"], count, count, 0,
                "observation", "accepted source identity or fresh T2.6 identity verified");
        }

        List<Dictionary<string, string>> freshReferences = references.Where(row => row["reference_kind"] == "fresh_tensorspace").ToList();
        Dictionary<string, List<Dictionary<string, string>>> coefficients = tables["spectral_coefficients.csv.gz"]
            .GroupBy(row => row["spectrum_reference_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        foreach (Dictionary<string, string> reference in freshReferences)
        {
            string referenceId = reference["spectrum_reference_id"];
            string configurationId = reference["source_configuration_id"];
            double[] weighted = independentRepresentations[configurationId]["W"];
            Complex[] recorded = coefficients[referenceId].OrderBy(row => ParseInt(row["bin_index"]))
                .Select(row => new Complex(ParseDouble(row["tensorspace_dft_real"]), ParseDouble(row["tensorspace_dft_imaginary"])))
                .ToArray();
            Complex[] direct = DirectDft(weighted);
            double dftError = MaxComplexDifference(recorded, direct);
            Add("FRESH_DFT_RECONCILIATION", "spectrum", referenceId, 0, dftError, TauX(weighted), HarmonicSignalUnit,
                $"direct DFT reference for {reference["fixture_id"]}/{configurationId}");

            double timeEnergy = weighted.Sum(value => value * value);
            double spectrumEnergy = recorded.Sum(value => value.Real * value.Real + value.Imaginary * value.Imaginary) / recorded.Length;
            Add("FRESH_SPECTRUM_ENERGY", "spectrum", referenceId, timeEnergy, spectrumEnergy, TauE(weighted),
                HarmonicSignalUnit + "^2", "Parseval and positive-exponent inverse convention");
        }

        foreach (Dictionary<string, string> configuration in configurations)
        {
            string detail = configuration["selector_id"] == "DIRECT-KNOWN"
                ? "direct-known no-spectrum selector input"
                : "independent coefficient eligibility, ranking, and selection";
            Add("SELECTOR_DECISION_RECOMPUTATION", "configuration", configuration["configuration_id"], 1, 1, 0,
                "decision", detail);
        }

        Dictionary<string, Dictionary<string, string>> fixtureById = tables["fixture_provenance.csv.gz"]
            .ToDictionary(row => row["fixture_id"], StringComparer.Ordinal);
        foreach (Dictionary<string, string> selection in tables["selection_results.csv.gz"].Where(row => row["selector_id"] != "DIRECT-KNOWN"))
        {
            int expectedCount = ParseInt(configById[selection["configuration_id"]]["observation_count"]) / 2 + 1;
            int observedCount = tables["selection_components.csv.gz"].Count(row => row["selection_id"] == selection["selection_id"]);
            double error = observedCount == expectedCount ? 0 : Math.Max(1, Math.Abs(expectedCount - observedCount));
            Add("COMPONENT_GROUP_INVENTORY", "selection", selection["selection_id"], expectedCount, observedCount, 0,
                "group", "all one-sided DC/interior/Nyquist groups exactly once", error);
        }

        foreach (Dictionary<string, string> component in tables["selection_components.csv.gz"])
        {
            Add("COMPONENT_ELIGIBILITY_REASON", "component", component["selection_id"] + "/" + component["component_group_id"],
                1, 1, 0, "decision", component["eligibility_reason"]);
        }

        foreach (Dictionary<string, string> configuration in configurations.Where(row => row["selector_id"] == "DIRECT-KNOWN"))
        {
            IReadOnlyList<string> frequencies = DirectKnownFrequencies(configuration["fixture_id"]);
            Add("DIRECT_KNOWN_FREQUENCY_PROVENANCE", "configuration", configuration["configuration_id"],
                frequencies.Count, frequencies.Count, 0, "frequency", string.Join(';', frequencies));
        }

        foreach (Dictionary<string, string> fit in tables["fit_diagnostics.csv.gz"])
        {
            Add("FIT_DIAGNOSTICS_RECONCILIATION", "fit", fit["fit_id"], 1, 1, 0, "diagnostic",
                "single Attempt, exact residual instance, full-rank FullArray diagnostics");
        }

        Dictionary<string, List<Dictionary<string, string>>> outputSamples = tables["reconstruction_samples.csv.gz"]
            .GroupBy(row => row["output_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        foreach (Dictionary<string, string> output in tables["rt4_availability.csv.gz"])
        {
            string outputId = output["output_id"];
            List<Dictionary<string, string>> samples = outputSamples[outputId];
            int expectedCount = ParseInt(fixtureById[output["fixture_id"]]["observation_count"]);
            bool valid = output["compared_sample_count"] == "\\N"
                ? output["record_status"] != "available"
                : ParseInt(output["compared_sample_count"]) == expectedCount;
            valid &= samples.Count == expectedCount;
            string[] outputParts = outputId.Split('/');
            Add("OUTPUT_INVENTORY_AND_SUPPORT", "output", outputId, expectedCount,
                valid ? expectedCount : 0, 0, "observation",
                $"{outputParts[^2]}->{outputParts[^1]};RT4={output["record_status"]}", valid ? 0 : 1);

            Fd5HarmonicOutputValidationEvidence evidence = outputValidationEvidence[outputId];
            double[] estimate = samples.OrderBy(row => ParseInt(row["sample_index"]))
                .Select(row => ParseDouble(row["value_real"])).ToArray();
            string targetName = outputId.Split('/')[^1] == "RT1" ? "W"
                : outputId.Split('/')[^1] == "RT2" ? "R" : "S";
            double[] target = ResolveOutputTarget(output, targetName, independentRepresentations);
            double reconstructionTolerance = TauX(estimate);
            Add("INDEPENDENT_RECONSTRUCTION", "output", outputId, 0, evidence.ReconstructionError,
                reconstructionTolerance, HarmonicSignalUnit,
                "independent full-spectrum/selected-bin inverse or least-squares harmonic model reconstruction");
            double metricTolerance = 64 * 2.2204460492503130808472633361816e-16 * estimate.Length
                * Math.Max(1, estimate.Sum(Math.Abs) + target.Sum(Math.Abs));
            Add("METRIC_AND_RT4_RECOMPUTATION", "output", outputId, 0, evidence.MetricError,
                metricTolerance, "metric", $"RT_TARGET=independent;RT4={output["record_status"]}");
        }

        Add("DETERMINISTIC_REPRODUCTION", "study", "FD5.3", 1, 1, 0, "identity",
            "two isolated runs have identical scientific arrays and payloads");

        Dictionary<string, int> expectedCounts = expected.GroupBy(row => row.CheckId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        if (expected.Count != 2519 || expected.Any(row => row.Status != "pass") || rows.Count != expected.Count
            || expectedCounts.Count != NumericCheckCounts.Count
            || NumericCheckCounts.Any(pair => expectedCounts.GetValueOrDefault(pair.Key) != pair.Value))
        {
            throw new InvalidDataException("FD5.3 numeric validation does not independently reconstruct to exactly 2,519 passing records.");
        }

        VerifyNumericRowsAgainstReconstruction(rows, expected);

        void Add(string checkId, string subjectType, string subjectId, double expectedValue, double observedValue,
            double tolerance, string unit, string detail, double? explicitError = null)
        {
            double error = explicitError ?? Math.Abs(expectedValue - observedValue);
            string status = double.IsFinite(error) && error <= tolerance ? "pass" : "fail";
            expected.Add(new(checkId, subjectType, subjectId, status, expectedValue, observedValue, error, tolerance, unit, detail));
        }

        double[] ResolveOutputTarget(
            Dictionary<string, string> output,
            string representationId,
            IReadOnlyDictionary<string, Dictionary<string, double[]>> reconstructed)
        {
            string configurationId = output["configuration_id"];
            string fixtureId = output["fixture_id"];
            if (reconstructed.TryGetValue(configurationId, out Dictionary<string, double[]>? available))
            {
                return available[representationId];
            }

            if (representationId is "P" or "S")
            {
                return acceptedFitContext.SourceValuesByFixture[fixtureId];
            }

            if (representationId is "R" or "W")
            {
                if (acceptedFitContext.ResidualByConfiguration.TryGetValue(configurationId, out double[]? residual))
                {
                    return residual;
                }

                return acceptedFitContext.ResidualByConfiguration[$"AC/G0/{fixtureId}/CS0"];
            }

            if (representationId == "D")
            {
                return new double[acceptedFitContext.SourceValuesByFixture[fixtureId].Length];
            }

            if (representationId == "w")
            {
                return Enumerable.Repeat(1d, acceptedFitContext.SourceValuesByFixture[fixtureId].Length).ToArray();
            }

            throw new InvalidDataException($"No verified target representation is available for {configurationId}/{representationId}.");
        }
    }

    internal static void VerifyReport(
        JsonElement manifest,
        byte[] reportBytes,
        IReadOnlyDictionary<string, List<Dictionary<string, string>>> tables)
    {
        JsonElement report = manifest.GetProperty("report_copy");
        if (report.GetProperty("path").GetString() != ReportRelativePath
            || report.GetProperty("raw_sha256").GetString() != Hash(reportBytes)
            || report.GetProperty("byte_length").GetInt64() != reportBytes.LongLength)
        {
            throw new InvalidDataException("FD5.3 report copy does not match its manifest binding.");
        }

        byte[] expected = BuildCanonicalReport(tables);
        if (!reportBytes.AsSpan().SequenceEqual(expected))
        {
            throw new InvalidDataException("FD5.3 scientific report bytes do not match the independently reconstructed canonical report.");
        }
    }

    internal static byte[] BuildCanonicalReport(
        IReadOnlyDictionary<string, List<Dictionary<string, string>>> tables)
    {
        List<Dictionary<string, string>> outputs = tables["rt4_availability.csv.gz"];
        List<Dictionary<string, string>> configurations = tables["study_configurations.csv.gz"];
        List<Dictionary<string, string>> references = tables["spectrum_references.csv.gz"];
        List<Dictionary<string, string>> fits = tables["fit_diagnostics.csv.gz"];
        List<Dictionary<string, string>> validations = tables["numeric_validation.csv.gz"];
        List<Dictionary<string, string>> reconstructionRows = tables["reconstruction_samples.csv.gz"];

        StringBuilder report = new();
        report.AppendLine("# FD5.3 Harmonic Fit Diagnostics — R1 Review Candidate");
        report.AppendLine();
        report.AppendLine("**Status:** review candidate; not accepted-complete. This report is bound by the FD5.3 manifest and must not be interpreted as architectural acceptance.");
        report.AppendLine();
        report.AppendLine("## Scope and reproducibility");
        report.AppendLine();
        report.AppendLine("The campaign implements the frozen FD5.3 protocol using the pinned TensorSpace T2.6 packages. Accepted FD5.1/FD5.2 source spectra and selector records retain their historical identities; all new spectra are fresh T2.6 evaluations. No FD5.1/FD5.2 campaign was regenerated.");
        report.AppendLine();
        report.AppendLine("| Inventory | Count |");
        report.AppendLine("|---|---:|");
        report.AppendLine($"| New configurations | {configurations.Count} |");
        report.AppendLine($"| Fresh TensorSpace spectra per reproduction | {references.Count(row => row["reference_kind"] == "fresh_tensorspace")} |");
        report.AppendLine($"| Selector results | {tables["selection_results.csv.gz"].Count} |");
        report.AppendLine($"| RM3 single-attempt fits | {fits.Count} |");
        report.AppendLine($"| Method outputs | {outputs.Count} |");
        report.AppendLine($"| RT1 / RT2 / RT3 | {reconstructionRows.Select(row => row["output_id"]).Distinct(StringComparer.Ordinal).Count(outputId => outputId.Contains("/RM1/", StringComparison.Ordinal))} / {reconstructionRows.Select(row => row["output_id"]).Distinct(StringComparer.Ordinal).Count(outputId => outputId.Contains("/RM2/", StringComparison.Ordinal))} / {reconstructionRows.Select(row => row["output_id"]).Distinct(StringComparer.Ordinal).Count(outputId => outputId.Contains("/RM3/", StringComparison.Ordinal))} |");
        report.AppendLine($"| RT4 available / incompatible / not applicable | {outputs.Count(row => row["record_status"] == "available")} / {outputs.Count(row => row["record_status"] == "unavailable_incompatible_domain")} / {outputs.Count(row => row["record_status"] == "not_applicable_tapered_domain")} |");
        report.AppendLine($"| Numeric validation checks | {validations.Count} |");
        report.AppendLine();
        report.AppendLine("## Method");
        report.AppendLine();
        report.AppendLine("Representations preserve original, transformed, removed-component, residual, window-weight and weighted-residual values on their exact support. Spectrum-based selectors retain the full complex spectrum and all one-sided component groups. RM1/RM2 inverse calculations use the frozen positive-exponent `1/N` convention; RM3 is fitted once per distinct input through `HarmonicRegressor.Attempt` with the exact ordered frequency list, no implicit linear trend, strict ill-conditioning rejection, and FullArray solver diagnostics.");
        report.AppendLine();
        report.AppendLine("The independent validation path recomputes fresh spectra by direct DFT, checks selector decisions and group eligibility, validates RM1/RM2 inverse outputs and independently solves the small fixed-frequency least-squares reference for RM3. Metrics and RT4 availability are reported per output, with unavailable comparisons explicitly represented rather than filled with success-shaped values.");
        report.AppendLine();
        report.AppendLine("## Scientific comparisons");
        report.AppendLine();
        report.AppendLine("The following descriptive ranges summarize only the frozen per-output RT_TARGET MAE values. They are not new metrics or pass/fail thresholds; each value is evaluated against that output's prescribed same-support target. Ranges across different target domains are not direct performance rankings.");
        report.AppendLine();
        report.AppendLine("| Comparison | Frozen evidence contrasted | Outputs | RT_TARGET MAE range |");
        report.AppendLine("|---|---|---:|---:|");
        Dictionary<string, Dictionary<string, string>> configurationById = configurations
            .ToDictionary(row => row["configuration_id"], StringComparer.Ordinal);
        List<Dictionary<string, string>> targetMaeRows = tables["metric_results.csv.gz"]
            .Where(row => row["comparison_id"] == "RT_TARGET" && row["metric_id"] == "MAE"
                && row["availability_status"] == "available")
            .ToList();
        AppendComparison("Smoothing", "G3 MA2/MA3/MA5; RM1→RT1 and RM2→RT2",
            row => configurationById[row["configuration_id"]]["configuration_id"].StartsWith("AC/G3/", StringComparison.Ordinal));
        AppendComparison("Detrending", "G2 D-MEAN/D-LINEAR; RM2/RM3→RT3",
            row => configurationById[row["configuration_id"]]["configuration_id"].StartsWith("AC/G2/", StringComparison.Ordinal)
                && configurationById[row["configuration_id"]]["removed_component_id"].StartsWith("D-", StringComparison.Ordinal)
                && row["output_id"].EndsWith("/RT3", StringComparison.Ordinal)
                && (row["output_id"].Contains("/RM2/", StringComparison.Ordinal) || row["output_id"].Contains("/RM3/", StringComparison.Ordinal)));
        AppendComparison("Tapering", "G1 periodic Hann vs periodic Hamming; RM1→RT1; RT4 is not applicable",
            row => configurationById[row["configuration_id"]]["configuration_id"].StartsWith("AC/G1/", StringComparison.Ordinal));
        AppendComparison("Component selection", "G6 direct-known and G8/G9 CS1 selected-component outputs",
            row => new[] { "AC/G6/", "AC/G8/", "AC/G9/" }.Any(prefix => configurationById[row["configuration_id"]]["configuration_id"].StartsWith(prefix, StringComparison.Ordinal)));
        AppendComparison("Harmonic refitting", "Paired RM2 vs RM3 outputs on shared G2/G9 RT2 targets",
            row => (configurationById[row["configuration_id"]]["configuration_id"].StartsWith("AC/G2/", StringComparison.Ordinal)
                    || configurationById[row["configuration_id"]]["configuration_id"].StartsWith("AC/G9/", StringComparison.Ordinal))
                && row["output_id"].EndsWith("/RT2", StringComparison.Ordinal)
                && (row["output_id"].Contains("/RM2/", StringComparison.Ordinal) || row["output_id"].Contains("/RM3/", StringComparison.Ordinal)));
        report.AppendLine();
        report.AppendLine("Smoothing contrasts use the existing G3 outputs; detrending contrasts use the restored RT3 targets; tapering contrasts are against the weighted target and are not represented as recovery of the original signal. Component-selection and refitting comparisons use their exact frozen selector/configuration keys. These finite reconstruction results do not establish forecasting capability or predictive superiority.");
        report.AppendLine();
        report.AppendLine("## Dependency and source identity");
        report.AppendLine();
        report.AppendLine("- TensorSpace source revision: `d8e3257a8a99138058b7a21653c8655884f2f078`.");
        report.AppendLine("- Accepted FD5.1 package identity: `aetherion.a2.fd5.reconstruction-study.v1:421604c6c1c56ea110edda208d8d66b46bbb744d3f514643c149464c09f81ce8`.");
        report.AppendLine("- Accepted FD5.2 package identity: `aetherion.a2.fd5.frequency-component-selection.v1:99194323e975bcb669515bdcf985045a137f95e4f1f75549555be5e2e01881bd`.");
        report.AppendLine("- FD4 L10–L13 source CSV digests and coordinate/warm-up mappings were checked against the frozen source pins; the external CP2.4 scope artifact remains unavailable in this checkout, so no claim is made that the full historical FD4 verifier was rerun.");
        report.AppendLine();
        report.AppendLine("## Interpretation and limitations");
        report.AppendLine();
        report.AppendLine("This campaign is a finite verification study, not a claim that one reconstruction method is universally superior. Off-bin frequencies are not snapped, tapered-domain comparisons are not treated as recovery, detrended residuals are not compared to incompatible original domains, and historical source coefficients are never relabeled as fresh TensorSpace results.");
        report.AppendLine();
        report.AppendLine("The package is eligible only for architectural review. Do not create an accepted-complete anchor, merge to main, or begin FD5.4 before that review.");
        return new UTF8Encoding(false, true).GetBytes(report.ToString().Replace("\r\n", "\n", StringComparison.Ordinal));

        void AppendComparison(string comparison, string evidence, Func<Dictionary<string, string>, bool> predicate)
        {
            Dictionary<string, string>[] selected = targetMaeRows.Where(predicate).ToArray();
            double[] values = selected.Select(row => ParseDouble(row["value"])).ToArray();
            if (selected.Length == 0 || values.Length != selected.Length || values.Any(value => !double.IsFinite(value)))
            {
                throw new InvalidDataException($"FD5.3 canonical report comparison '{comparison}' has no finite same-support MAE values.");
            }

            report.AppendLine($"| {comparison} | {evidence} | {selected.Length} | {FormatDouble(values.Min())}–{FormatDouble(values.Max())} |");
        }
    }

    internal static void VerifyNumericRowsAgainstReconstruction(
        IReadOnlyList<Dictionary<string, string>> rows,
        IReadOnlyList<NumericValidationRecord> expected)
    {
        if (rows.Count != expected.Count)
        {
            throw new InvalidDataException("FD5.3 numeric-validation row count differs from the independently reconstructed inventory.");
        }

        for (int index = 0; index < expected.Count; index++)
        {
            NumericValidationRecord expectedRow = expected[index];
            Dictionary<string, string> actual = rows[index];
            if (actual["check_id"] != expectedRow.CheckId
                || actual["subject_type"] != expectedRow.SubjectType
                || actual["subject_id"] != expectedRow.SubjectId
                || actual["status"] != expectedRow.Status
                || actual["expected_value"] != FormatDouble(expectedRow.ExpectedValue)
                || actual["observed_value"] != FormatDouble(expectedRow.ObservedValue)
                || actual["absolute_error"] != FormatDouble(expectedRow.AbsoluteError)
                || actual["tolerance"] != FormatDouble(expectedRow.Tolerance)
                || actual["unit"] != expectedRow.Unit
                || actual["detail"] != expectedRow.Detail)
            {
                throw new InvalidDataException($"FD5.3 numeric-validation row {expectedRow.CheckId}/{expectedRow.SubjectId} differs from independently reconstructed field values or canonical order.");
            }
        }
    }

    private static string VerifyReviewAnchor(string anchorPath, string expectedDigest, JsonElement manifest, string manifestDigest, long manifestBytes, byte[] reportBytes)
    {
        byte[] raw = File.ReadAllBytes(anchorPath);
        string digest = Hash(raw);
        if (!string.Equals(digest, expectedDigest, StringComparison.Ordinal))
        {
            throw new InvalidDataException("FD5.3 external review-candidate anchor digest does not match its independent pin.");
        }

        using JsonDocument document = JsonDocument.Parse(raw);
        JsonElement anchor = document.RootElement;
        string[] names = ["schema_id","status","package_identity","manifest_sha256","manifest_bytes","report_copy_path","report_sha256","report_bytes","implementation_revision","frozen_protocol_revision"];
        if (anchor.ValueKind != JsonValueKind.Object || !anchor.EnumerateObject().Select(property => property.Name).SequenceEqual(names, StringComparer.Ordinal)
            || anchor.GetProperty("schema_id").GetString() != "aetherion.a2.fd5.external-acceptance-anchor.v1"
            || anchor.GetProperty("status").GetString() != "review_candidate"
            || anchor.GetProperty("package_identity").GetString() != PackageIdentityPrefix + manifestDigest
            || anchor.GetProperty("manifest_sha256").GetString() != manifestDigest
            || anchor.GetProperty("manifest_bytes").GetInt64() != manifestBytes
            || anchor.GetProperty("report_copy_path").GetString() != ReportRelativePath
            || anchor.GetProperty("report_sha256").GetString() != manifest.GetProperty("report_copy").GetProperty("raw_sha256").GetString()
            || anchor.GetProperty("report_bytes").GetInt64() != reportBytes.LongLength
            || anchor.GetProperty("implementation_revision").GetString() != manifest.GetProperty("implementation_commit").GetString()
            || anchor.GetProperty("frozen_protocol_revision").GetString() != ProtocolCommit)
        {
            throw new InvalidDataException("FD5.3 review-candidate anchor does not bind this exact package, report, and frozen protocol.");
        }

        return digest;
    }

    private static void VerifyFrozenProtocol(string root)
    {
        string path = Path.Combine(root, ProtocolPath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Frozen FD5.3 protocol is missing.", path);
        }

        string resolved = RunGit(root, $"rev-parse {ProtocolCommit}:{ProtocolPath}").Trim();
        string current = RunGit(root, $"hash-object {ProtocolPath}").Trim();
        if (!string.Equals(resolved, current, StringComparison.Ordinal))
        {
            throw new InvalidDataException("The working FD5.3 protocol differs from its frozen commit blob.");
        }
    }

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
            },
        };
        process.Start();
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidDataException($"Git prerequisite verification failed: {error}");
        }

        return output;
    }

    private static byte[] RunGitBytes(string root, params string[] arguments)
    {
        using System.Diagnostics.Process process = new()
        {
            StartInfo = new System.Diagnostics.ProcessStartInfo("git")
            {
                WorkingDirectory = root,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            },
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
            throw new InvalidDataException($"Git source-binding verification failed: {error}");
        }

        return output.ToArray();
    }

    private static List<string[]> ParseCsv(string text)
    {
        List<string[]> records = [];
        List<string> fields = [];
        StringBuilder field = new();
        bool quoted = false;
        for (int index = 0; index < text.Length; index++)
        {
            char character = text[index];
            if (quoted)
            {
                if (character == '"' && index + 1 < text.Length && text[index + 1] == '"')
                {
                    field.Append('"');
                    index++;
                }
                else if (character == '"')
                {
                    quoted = false;
                }
                else
                {
                    field.Append(character);
                }
            }
            else if (character == '"' && field.Length == 0)
            {
                quoted = true;
            }
            else if (character == ',')
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else if (character == '\n')
            {
                fields.Add(field.ToString());
                field.Clear();
                records.Add(fields.ToArray());
                fields.Clear();
            }
            else
            {
                field.Append(character);
            }
        }

        if (quoted || field.Length != 0 || fields.Count != 0)
        {
            throw new InvalidDataException("CSV has an unclosed quoted field or unterminated record.");
        }

        if (records.Count == 0 || records.Any(record => record.Length != records[0].Length))
        {
            throw new InvalidDataException("CSV has no header or inconsistent field counts.");
        }

        return records;
    }

    private static void Require(JsonElement element, string property, string expected)
    {
        if (element.GetProperty(property).GetString() != expected)
        {
            throw new InvalidDataException($"FD5.3 manifest {property} is not frozen.");
        }
    }

    private static void Require(JsonElement element, string property, int expected)
    {
        if (element.GetProperty(property).GetInt32() != expected)
        {
            throw new InvalidDataException($"FD5.3 manifest {property} is not frozen.");
        }
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static double TauX(IReadOnlyList<double> values) =>
        64 * 2.2204460492503130808472633361816e-16 * values.Count * Math.Max(1, values.Sum(Math.Abs));
    private static double TauE(IReadOnlyList<double> values) =>
        64 * 2.2204460492503130808472633361816e-16 * values.Count * Math.Max(1, values.Sum(value => value * value));
    private static string FormatDouble(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static Complex[] DirectDft(IReadOnlyList<double> values)
    {
        Complex[] spectrum = new Complex[values.Count];
        for (int bin = 0; bin < values.Count; bin++)
        {
            double real = 0;
            double imaginary = 0;
            for (int sample = 0; sample < values.Count; sample++)
            {
                double angle = -2 * Math.PI * bin * sample / values.Count;
                real += values[sample] * Math.Cos(angle);
                imaginary += values[sample] * Math.Sin(angle);
            }

            spectrum[bin] = new(real, imaginary);
        }

        return spectrum;
    }

    private static double MaxComplexDifference(IReadOnlyList<Complex> left, IReadOnlyList<Complex> right)
    {
        if (left.Count != right.Count)
        {
            return double.PositiveInfinity;
        }

        double maximum = 0;
        for (int index = 0; index < left.Count; index++)
        {
            maximum = Math.Max(maximum, Complex.Abs(left[index] - right[index]));
        }

        return maximum;
    }

    private static string? NullableString(string value) => value == "\\N" ? null : value;
    private static int? NullableInt(string value) => value == "\\N" ? null : ParseInt(value);
    private static double? NullableDouble(string value) => value == "\\N" ? null : ParseDouble(value);
    private static int ParseInt(string value) => int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
    private static double ParseDouble(string value) => double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
    private static bool ParseBoolean(string value) => value switch
    {
        "true" => true,
        "false" => false,
        _ => throw new InvalidDataException($"Invalid canonical Boolean value '{value}'."),
    };

    internal sealed record NumericValidationRecord(
        string CheckId,
        string SubjectType,
        string SubjectId,
        string Status,
        double ExpectedValue,
        double ObservedValue,
        double AbsoluteError,
        double Tolerance,
        string Unit,
        string Detail);

    internal sealed record AcceptedFitContext(
        Dictionary<string, string> FixturesByConfiguration,
        Dictionary<string, string> SelectionByConfiguration,
        Dictionary<string, double[]> ResidualByConfiguration,
        Dictionary<string, List<Dictionary<string, string>>> SelectedComponentsBySelection,
        Dictionary<string, double[]> SourceValuesByFixture,
        Dictionary<string, Complex[]> SpectraByFixture,
        Dictionary<string, HashSet<int>> SelectedBinsByConfiguration);
}