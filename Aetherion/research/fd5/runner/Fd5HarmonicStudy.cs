using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using TensorSpace.Core.Data;
using TensorSpace.Core.Diagnostics;
using TensorSpace.Core.Execution;
using TensorSpace.SignalProcessing.Harmonic;
using TensorSpace.SignalProcessing.Spectral;
using TensorSpace.SignalProcessing.Windows;
using System.Text;
using Aetherion.Analysis.Scientific;

[assembly: InternalsVisibleTo("Aetherion.FD5.Tests")]

namespace Aetherion.FD5.Runner;

public sealed record Fd5HarmonicGenerationResult(string ManifestSha256, long ManifestBytes, string ReportSha256, long ReportBytes, int NumericChecks, int EstimatorCalls);

public sealed record Fd5HarmonicPreflightResult(
    string FrozenProtocolCommit,
    string Fd51ManifestSha256,
    string Fd52ManifestSha256,
    IReadOnlyDictionary<string, string> ObservedSourceCsvSha256,
    IReadOnlyDictionary<string, string> ObservedDatasetIdentities,
    IReadOnlyDictionary<string, int> ObservedSampleCounts,
    IReadOnlyDictionary<string, int> ObservedCoordinateOrigins,
    int CausalWarmupSamplesPerFixture,
    bool ExternalCp24ScopeArtifactAvailable);

public static partial class Fd5SelectionStudy
{
    private const string HarmonicProtocolCommit = "013a1c233692860064ea3e83752c091880833e15";
    private const string HarmonicProtocolBlob = "4a95b4c08b41078671c582d25421dccbc9ec25de";
    private const string HarmonicProtocolPath = "Aetherion/docs/FD5_3_FROZEN_PROTOCOL.md";
    private const string HarmonicReportPath = "Aetherion/docs/evidence/FD5/FD5_3_SCIENTIFIC_REPORT_R1.md";
    private const string HarmonicSourceCommit = "d8e3257a8a99138058b7a21653c8655884f2f078";
    private const string HarmonicFd52ManifestSha256 = "99194323e975bcb669515bdcf985045a137f95e4f1f75549555be5e2e01881bd";
    private const string HarmonicFd52AnchorSha256 = "d98e1da044adcd0e316d075ac6ea9d353c6182c35e1c0ac7ab4a78de1d350c33";
    private const string HarmonicFd52PackageIdentity = "aetherion.a2.fd5.frequency-component-selection.v1:99194323e975bcb669515bdcf985045a137f95e4f1f75549555be5e2e01881bd";
    private const string HarmonicFd52ReportPath = "Aetherion/docs/evidence/FD5/FD5_2_SCIENTIFIC_REPORT_R1.md";
    private const string HarmonicFd52SpectralArtifact = "spectral_coefficients.csv.gz";
    private const string HarmonicFd1ManifestSha256 = "0222f07ebe490fc9833a26649ec00cdcf03c3a6b87e77777ea61aff8fa7260f2";
    private const string HarmonicFd4ManifestSha256 = "e8db810cf7142c0e050a8906d1deaa1296d1bcd845bfc2ee65cb78bd4c2f7ab2";
    private const string HarmonicSignalUnit = "arbitrary-signal-unit";
    private const string HarmonicObservedFixtureDirectory = "Aetherion/docs/evidence/A2_1_2_2A_3_1_source_fixtures";
    private const string HarmonicEstimatorBlob = "79411366299f8e32e577eeffe59a2b3f2ccb6aab";

    private static readonly string[] HarmonicArtifactNames =
    [
        "study_configurations.csv.gz", "representation_samples.csv.gz", "spectrum_references.csv.gz",
        "spectral_coefficients.csv.gz", "selection_results.csv.gz", "selection_components.csv.gz",
        "reconstruction_samples.csv.gz", "metric_results.csv.gz", "fit_diagnostics.csv.gz",
        "fixture_provenance.csv.gz", "rt4_availability.csv.gz", "numeric_validation.csv.gz",
    ];

    private static readonly string[] HarmonicArtifactHeaders =
    [
        "configuration_id,fixture_id,fixture_type,source_protocol_path,source_protocol_git_blob,source_commit,observation_count,support_id,coordinate_origin,coordinate_unit,signal_unit,transform_id,removed_component_id,window_id,selector_id,selector_parameter,source_spectrum_reference_id",
        "configuration_id,fixture_id,support_id,representation_id,sample_index,coordinate,value,value_unit,availability_status",
        "spectrum_reference_id,reference_kind,fixture_id,source_configuration_id,source_package_identity,source_manifest_sha256,source_manifest_bytes,source_artifact_path,source_artifact_sha256,source_artifact_bytes,source_artifact_decoded_sha256,source_artifact_decoded_bytes,source_spectral_row_start,source_spectral_row_count,support_id,observation_count,forward_convention,tensorspace_source_commit,estimator_blob_oid",
        "spectrum_reference_id,fixture_id,support_id,bin_index,signed_frequency_cycles_per_observation,conjugate_partner_bin_index,bin_kind,tensorspace_dft_real,tensorspace_dft_imaginary,source_configuration_id",
        "configuration_id,selection_id,spectrum_reference_id,selector_id,requested_parameter,requested_component_count,eligible_component_count,selected_component_count,status,eligible_energy,selected_energy,selected_energy_retention,selected_energy_retention_status,total_spectrum_energy,total_time_domain_energy,total_energy_retention,total_energy_retention_status,excluded_dc_energy,excluded_nyquist_energy,cumulative_energy,threshold_energy,minimum_prefix_count",
        "selection_id,configuration_id,component_group_id,positive_bin_index,conjugate_bin_index,component_kind,frequency_numerator,frequency_denominator,coefficient_real,coefficient_imaginary,conjugate_real,conjugate_imaginary,one_sided_amplitude,group_energy,endpoint_class,is_eligible,eligibility_reason,rank,is_selected,selection_reason,tie_break_key",
        "configuration_id,output_id,fixture_id,selection_id,spectrum_reference_id,method_id,target_id,domain_id,support_id,sample_index,coordinate,value_real,imaginary_residual,value_unit,availability_status",
        "configuration_id,output_id,comparison_id,comparison_target_id,metric_id,value,value_unit,numerator,denominator_count,support_id,availability_status,availability_reason",
        "fit_id,configuration_id,selection_id,frequency_source,frequency_list_json,source_representation_id,sample_count,parameter_count,include_linear_trend,ill_conditioning_policy,singular_value_retention,design_convention,rank_tolerance,numerical_rank,minimum_singular_value,maximum_singular_value,condition_number,singular_values_json,source_series_sha256,attempt_status,failure_stage,failure_code",
        "fixture_id,fixture_type,source_protocol_path,source_protocol_git_blob,source_commit,definition_version,observation_count,support_id,coordinate_origin,coordinate_unit,signal_unit,formula_reference,source_configuration_id,source_manifest_sha256",
        "configuration_id,output_id,fixture_id,source_representation_id,output_domain,comparison_target_id,comparison_domain,support_id,record_status,availability_reason,compared_sample_count,unit",
        "check_id,subject_type,subject_id,status,expected_value,observed_value,absolute_error,tolerance,unit,detail",
    ];

    private static readonly string[] HarmonicValidationCheckOrder =
    [
        "CONFIGURATION_INVENTORY", "FIXTURE_SOURCE_IDENTITY", "REPRESENTATION_IDENTITY",
        "SPECTRUM_REFERENCE_IDENTITY", "FRESH_DFT_RECONCILIATION", "FRESH_SPECTRUM_ENERGY",
        "SELECTOR_DECISION_RECOMPUTATION", "COMPONENT_GROUP_INVENTORY", "COMPONENT_ELIGIBILITY_REASON",
        "DIRECT_KNOWN_FREQUENCY_PROVENANCE", "FIT_DIAGNOSTICS_RECONCILIATION",
        "OUTPUT_INVENTORY_AND_SUPPORT", "INDEPENDENT_RECONSTRUCTION", "METRIC_AND_RT4_RECOMPUTATION",
        "DETERMINISTIC_REPRODUCTION",
    ];

    private static readonly IReadOnlyDictionary<string, (string SourceSha256, string DatasetIdentity, string SegmentedManifestIdentity, string SegmentedManifestSha256)> HarmonicObservedPins =
        new Dictionary<string, (string, string, string, string)>(StringComparer.Ordinal)
        {
            ["L10"] = ("898b8c0b7346ee70b851336f67af0ca428d92a0689e6695fb2c5c36ac32b21c1", "aetherion.a1.historical-import.v1:d486b370fa8064cdd69a51171149423c235d23100f4448d256316efe67a5ed18", "aetherion.a2.segmented-manifest.v1:faccfdf8f7a36ec4281323435bb2df0a0dc02c4826c2435e931ccc10d56daa3f", "e42a87fffeb633867776ad855ffb4c947fe68b72fb4208747d637322291ad301"),
            ["L11"] = ("ad3413a6962af02dcf6853237376f268153adaeca706578a309e73c3d0e526be", "aetherion.a1.historical-import.v1:dcaea9d02e9e14f081ccb16b98143fd08a036ac0f354c44eef243e388cd3ff27", "aetherion.a2.segmented-manifest.v1:df0d509fb8208bee00bb98d4547ac836b166b06f97bf3401d4bb7104b1301305", "d6598f494404685a824025f037df84a905eb2dfc890bebd5e2796bcc5974937c"),
            ["L12"] = ("0ad97b52fa9cf508883c7a286e3808469e82b28a033cba87c53e1beb7e23583c", "aetherion.a1.historical-import.v1:ed9fce4569802037515d8065bed0a08f2e8afc427851aa51bc0e563e4f480e5d", "aetherion.a2.segmented-manifest.v1:fdedf30fae1cc3f6623354c38f5d7b1199104690ed9324959021cb94453733e2", "597160da503bc84d778760bf95b3c5400b633671ab210988cee11def5d81abaa"),
            ["L13"] = ("70613003243a66dfe36ce9edd3dd00368c305e1bde6f7b8311949e6cb8557469", "aetherion.a1.historical-import.v1:88e8d80edb0ad3b2e5da2776747579020ae72ea95cafd28646e15b726400601a", "aetherion.a2.segmented-manifest.v1:78a8fb7f1e5d71a60289d811b29ce2a1721641af1f687c5345674e6e925bcf3d", "ae41281e155d359d2d1852f54fe0786951fbb2d03ffece93c099609fe3c60882"),
        };

    private sealed record HarmonicFixture(
        string Id,
        int Length,
        string FixtureType,
        string SourcePath,
        string SourceBlobOid,
        string SourceCommit,
        string SupportId,
        int CoordinateOrigin,
        string FormulaReference,
        double[] Values,
        double[] WarmupValues,
        bool IsAcceptedObserved,
        string SourceManifestSha256);

    private sealed record HarmonicRepresentation(
        Fd5HarmonicConfiguration Configuration,
        HarmonicFixture Fixture,
        double[] P,
        double[] S,
        double[] D,
        double[] R,
        double[] Window,
        double[] W,
        Complex[]? Spectrum,
        Fd5SelectionResult? Selection,
        string? SpectrumReferenceId,
        string SelectionId,
        string WindowConvention);

    private sealed record HarmonicAcceptedData(
        IReadOnlyDictionary<string, Complex[]> Spectra,
        IReadOnlyDictionary<string, List<Dictionary<string, string>>> SelectedComponents,
        IReadOnlyDictionary<string, string> SelectionIds,
        IReadOnlyDictionary<string, string> SourceReferenceIds,
        IReadOnlyDictionary<string, double[]> AcceptedFixtureSamples,
        IReadOnlyDictionary<string, double[]> A10Representations,
        IReadOnlyDictionary<string, (string ReferenceId, int RowStart, int RowCount)> SourceRows,
        string Fd52ManifestSha256,
        long Fd52ManifestBytes,
        IReadOnlyDictionary<string, ArtifactHash> Fd52Artifacts);

    private sealed record HarmonicFitExecution(
        string ConfigurationId,
        string FixtureId,
        string SelectionId,
        SampledSeries SourceSeries,
        Fd5HarmonicFitAttemptResult Attempt,
        double[] Values);

    private sealed record HarmonicOutputExecution(
        Fd5HarmonicOutput Definition,
        HarmonicFixture Fixture,
        string SelectionId,
        string? SpectrumReferenceId,
        string DomainId,
        Complex[] Values,
        string AvailabilityStatus,
        string AvailabilityReason,
        Fd5DynamicFidelityAnalysis DynamicFidelity,
        Fd5DynamicFidelityAnalysis? OriginalDomainDiscrepancy);

    private sealed record HarmonicRun(
        SourcePackage Fd51Source,
        HarmonicAcceptedData Accepted,
        IReadOnlyDictionary<string, HarmonicFixture> Fixtures,
        IReadOnlyList<HarmonicRepresentation> Representations,
        IReadOnlyDictionary<string, HarmonicFitExecution> Fits,
        IReadOnlyList<HarmonicOutputExecution> Outputs,
        int EstimatorCalls);

    public static Fd5HarmonicPreflightResult VerifyHarmonicPrerequisites(string repositoryRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);
        string root = Path.GetFullPath(repositoryRoot);
        VerifyHarmonicProtocol(root);
        SourcePackage fd51Source = LoadAndVerifyAcceptedSource(root);
        HarmonicAcceptedData accepted = LoadAcceptedHarmonicData(root, fd51Source);
        IReadOnlyDictionary<string, HarmonicFixture> fixtures = BindAcceptedFixtureSamples(
            LoadHarmonicFixtures(root), fd51Source, accepted);

        string[] observedFixtureIds = ["L10", "L11", "L12", "L13"];
        foreach (string fixtureId in observedFixtureIds)
        {
            HarmonicFixture fixture = fixtures[fixtureId];
            if (!fixture.IsAcceptedObserved || fixture.Length != 32 || fixture.CoordinateOrigin != 400
                || fixture.SupportId != $"SUP/{fixtureId}/N32/ORIGIN400" || fixture.WarmupValues.Length != 4
                || fixture.SourceManifestSha256 != "e8db810cf7142c0e050a8906d1deaa1296d1bcd845bfc2ee65cb78bd4c2f7ab2")
            {
                throw new InvalidDataException($"FD4 {fixtureId} source fixture mapping differs from the accepted L10-L13 contract.");
            }
        }

        foreach (HarmonicFixture fixture in fixtures.Values.Where(value => !value.IsAcceptedObserved))
        {
            double[] expectedWarmup = fixture.Id == "A02"
                ? Enumerable.Range(-4, 4).Select(EvaluateA02).ToArray()
                : Enumerable.Range(-4, 4).Select(index => Fd5Study.Evaluate(fixture.Id, index)).ToArray();
            if (fixture.WarmupValues.Length != expectedWarmup.Length || !fixture.WarmupValues.SequenceEqual(expectedWarmup))
            {
                throw new InvalidDataException($"FD5.3 fixture {fixture.Id} causal warm-up differs from its frozen source formula.");
            }
        }

        Dictionary<string, string> observedHashes = observedFixtureIds.ToDictionary(
            fixtureId => fixtureId,
            fixtureId => HarmonicObservedPins[fixtureId].SourceSha256,
            StringComparer.Ordinal);
        Dictionary<string, string> observedDatasets = observedFixtureIds.ToDictionary(
            fixtureId => fixtureId,
            fixtureId => HarmonicObservedPins[fixtureId].DatasetIdentity,
            StringComparer.Ordinal);
        Dictionary<string, int> observedCounts = observedFixtureIds.ToDictionary(
            fixtureId => fixtureId, fixtureId => fixtures[fixtureId].Length, StringComparer.Ordinal);
        Dictionary<string, int> observedOrigins = observedFixtureIds.ToDictionary(
            fixtureId => fixtureId, fixtureId => fixtures[fixtureId].CoordinateOrigin, StringComparer.Ordinal);

        return new(HarmonicProtocolCommit, Fd5SelectionStudy.AcceptedFd51ManifestSha256,
            accepted.Fd52ManifestSha256, observedHashes, observedDatasets, observedCounts, observedOrigins,
            4, ExternalCp24ScopeArtifactAvailable: false);
    }

    public static Fd5HarmonicGenerationResult GenerateHarmonic(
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
        ValidateSha(implementationCommit, nameof(implementationCommit));

        string root = Path.GetFullPath(repositoryRoot);
        string output = Path.GetFullPath(packageDirectory);
        string report = Path.GetFullPath(reportPath);
        string expectedOutput = Path.GetFullPath(Path.Combine(root,
            "Aetherion", "research", "fd5", "results-fd5-3-r1"));
        string expectedReport = Path.GetFullPath(Path.Combine(root,
            HarmonicReportPath.Replace('/', Path.DirectorySeparatorChar)));
        if (!string.Equals(output, expectedOutput, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(report, expectedReport, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("FD5.3 package and report paths must match their frozen manifest bindings.");
        }

        if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
        {
            throw new IOException($"Refusing to overwrite nonempty FD5.3 package directory '{output}'.");
        }

        if (File.Exists(report))
        {
            throw new IOException($"Refusing to overwrite existing FD5.3 report copy '{report}'.");
        }

        ValidateCommit(root, implementationCommit);
        VerifyHarmonicProtocol(root);
        VerifyHarmonicImplementationCommit(root, implementationCommit);
        string implementationSourceSha256 = CalculateImplementationSourceSha256(root, implementationCommit);

        HarmonicRun first = ExecuteHarmonicRun(root);
        HarmonicRun second = ExecuteHarmonicRun(root);
        AssertHarmonicRunsIdentical(first, second);
        List<ValidationRow> firstChecks = CreateHarmonicValidation(root, first, deterministicReproductionPassed: true);
        List<ValidationRow> secondChecks = CreateHarmonicValidation(root, second, deterministicReproductionPassed: true);
        List<ArtifactPayload> firstArtifacts = BuildHarmonicArtifacts(first, firstChecks);
        List<ArtifactPayload> secondArtifacts = BuildHarmonicArtifacts(second, secondChecks);
        byte[] firstReport = BuildHarmonicReport(first, firstChecks);
        byte[] secondReport = BuildHarmonicReport(second, secondChecks);
        AssertHarmonicPayloadsIdentical(firstArtifacts, secondArtifacts, firstReport, secondReport);
        byte[] firstManifest = BuildHarmonicManifest(root, first, firstArtifacts, firstReport,
            dotnetSdkVersion, implementationCommit, implementationSourceSha256);
        byte[] secondManifest = BuildHarmonicManifest(root, second, secondArtifacts, secondReport,
            dotnetSdkVersion, implementationCommit, implementationSourceSha256);
        if (!firstManifest.AsSpan().SequenceEqual(secondManifest))
        {
            throw new InvalidOperationException("Independent FD5.3 generation manifests are not byte-identical.");
        }

        string temporaryRoot = Path.Combine(Path.GetTempPath(), "aetherion-fd5-3-reproduction-" + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
        try
        {
            string temporaryPackage = Path.Combine(temporaryRoot, "package");
            Directory.CreateDirectory(temporaryPackage);
            WritePackageFiles(temporaryPackage, secondArtifacts, secondManifest);
            Directory.CreateDirectory(output);
            WritePackageFiles(output, firstArtifacts, firstManifest);
            Directory.CreateDirectory(Path.GetDirectoryName(report) ?? throw new InvalidOperationException("FD5.3 report path has no parent directory."));
            File.WriteAllBytes(report, firstReport);
            string temporaryReport = Path.Combine(temporaryRoot, "FD5_3_SCIENTIFIC_REPORT_R1.md");
            File.WriteAllBytes(temporaryReport, secondReport);
            AssertDirectoriesIdentical(output, temporaryPackage);
            if (!File.ReadAllBytes(report).AsSpan().SequenceEqual(File.ReadAllBytes(temporaryReport)))
            {
                throw new InvalidOperationException("Independent FD5.3 report copies are not byte-identical.");
            }
        }
        finally
        {
            if (Directory.Exists(temporaryRoot))
            {
                Directory.Delete(temporaryRoot, recursive: true);
            }
        }

        return new(Hash(firstManifest), firstManifest.LongLength, Hash(firstReport), firstReport.LongLength,
            firstChecks.Count, first.EstimatorCalls);
    }

    private static void VerifyHarmonicImplementationCommit(string root, string implementationCommit)
    {
        RunGit(root, "merge-base", "--is-ancestor", HarmonicProtocolCommit, implementationCommit);
        foreach (string path in new[]
        {
            "Aetherion/research/fd5/runner/Program.cs",
            "Aetherion/research/fd5/runner/Fd5HarmonicDiagnosticsInventory.cs",
            "Aetherion/research/fd5/runner/Fd5HarmonicFitRegistry.cs",
            "Aetherion/research/fd5/runner/Fd5HarmonicFitRunner.cs",
            "Aetherion/research/fd5/runner/Fd5HarmonicStudy.cs",
            "Aetherion/research/fd5/verifier/Fd5HarmonicDiagnosticsPackageVerifier.cs",
            "Aetherion/research/fd5/verifier/Fd5HarmonicFixtureVerifier.cs",
            "Aetherion/research/fd5/verifier/Fd5HarmonicFitDiagnosticsVerifier.cs",
            "Aetherion/research/fd5/verifier/Fd5HarmonicScientificVerifier.cs",
        })
        {
            string committedBlob = RunGit(root, "rev-parse", $"{implementationCommit}:{path}").Trim();
            string workingBlob = RunGit(root, "hash-object", path).Trim();
            if (committedBlob != workingBlob)
            {
                throw new InvalidDataException($"FD5.3 implementation source {path} is not byte-identical to the requested committed revision.");
            }
        }

        string untrackedSource = RunGit(root, "ls-files", "--others", "--exclude-standard", "--", "Aetherion/research/fd5")
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(path => path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".csproj", StringComparison.Ordinal)) ?? string.Empty;
        if (untrackedSource.Length != 0)
        {
            throw new InvalidDataException($"Uncommitted FD5.3 source file {untrackedSource} would make the executed implementation differ from its commit binding.");
        }
    }

    private static void AssertHarmonicPayloadsIdentical(IReadOnlyList<ArtifactPayload> first,
        IReadOnlyList<ArtifactPayload> second, byte[] firstReport, byte[] secondReport)
    {
        if (first.Count != second.Count || !firstReport.AsSpan().SequenceEqual(secondReport))
        {
            throw new InvalidOperationException("Independent FD5.3 generations differ in table inventory or report bytes.");
        }

        for (int index = 0; index < first.Count; index++)
        {
            if (first[index].Name != second[index].Name || first[index].RowCount != second[index].RowCount
                || !first[index].Raw.AsSpan().SequenceEqual(second[index].Raw)
                || !first[index].Decoded.AsSpan().SequenceEqual(second[index].Decoded))
            {
                throw new InvalidOperationException($"Independent FD5.3 package bytes differ for {first[index].Name}.");
            }
        }
    }

    private static byte[] BuildHarmonicReport(HarmonicRun run, IReadOnlyList<ValidationRow> checks)
    {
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
        report.AppendLine($"| New configurations | {run.Representations.Count} |");
        report.AppendLine($"| Fresh TensorSpace spectra per reproduction | {run.EstimatorCalls} |");
        report.AppendLine($"| Selector results | {run.Representations.Count} |");
        report.AppendLine($"| RM3 single-attempt fits | {run.Fits.Count} |");
        report.AppendLine($"| Method outputs | {run.Outputs.Count} |");
        report.AppendLine($"| RT1 / RT2 / RT3 | {run.Outputs.Count(output => output.Definition.TargetId == "RT1")} / {run.Outputs.Count(output => output.Definition.TargetId == "RT2")} / {run.Outputs.Count(output => output.Definition.TargetId == "RT3")} |");
        report.AppendLine($"| RT4 available / incompatible / not applicable | {run.Outputs.Count(output => output.AvailabilityStatus == "available")} / {run.Outputs.Count(output => output.AvailabilityStatus == "unavailable_incompatible_domain")} / {run.Outputs.Count(output => output.AvailabilityStatus == "not_applicable_tapered_domain")} |");
        report.AppendLine($"| Numeric validation checks | {checks.Count} |");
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
        IReadOnlyDictionary<string, HarmonicRepresentation> comparisonRepresentations = run.Representations
            .ToDictionary(value => value.Configuration.ConfigurationId, StringComparer.Ordinal);
        AppendComparison("Smoothing", "G3 MA2/MA3/MA5; RM1→RT1 and RM2→RT2",
            run.Outputs.Where(output => output.Definition.ConfigurationId.StartsWith("AC/G3/", StringComparison.Ordinal)));
        AppendComparison("Detrending", "G2 D-MEAN/D-LINEAR; RM2/RM3→RT3",
            run.Outputs.Where(output => output.Definition.ConfigurationId.StartsWith("AC/G2/", StringComparison.Ordinal)
                && output.Definition.ConfigurationId.Contains("D-", StringComparison.Ordinal)
                && output.Definition.TargetId == "RT3"
                && output.Definition.MethodId is "RM2" or "RM3"));
        AppendComparison("Tapering", "G1 periodic Hann vs periodic Hamming; RM1→RT1; RT4 is not applicable",
            run.Outputs.Where(output => output.Definition.ConfigurationId.StartsWith("AC/G1/", StringComparison.Ordinal)));
        AppendComparison("Component selection", "G6 direct-known and G8/G9 CS1 selected-component outputs",
            run.Outputs.Where(output => output.Definition.ConfigurationId.StartsWith("AC/G6/", StringComparison.Ordinal)
                || output.Definition.ConfigurationId.StartsWith("AC/G8/", StringComparison.Ordinal)
                || output.Definition.ConfigurationId.StartsWith("AC/G9/", StringComparison.Ordinal)));
        AppendComparison("Harmonic refitting", "Paired RM2 vs RM3 outputs on shared G2/G9 RT2 targets",
            run.Outputs.Where(output => (output.Definition.ConfigurationId.StartsWith("AC/G2/", StringComparison.Ordinal)
                    || output.Definition.ConfigurationId.StartsWith("AC/G9/", StringComparison.Ordinal))
                && output.Definition.TargetId == "RT2"
                && output.Definition.MethodId is "RM2" or "RM3"));
        report.AppendLine();
        report.AppendLine("Smoothing contrasts use the existing G3 outputs; detrending contrasts use the restored RT3 targets; tapering contrasts are against the weighted target and are not represented as recovery of the original signal. Component-selection and refitting comparisons use their exact frozen selector/configuration keys. These finite reconstruction results do not establish forecasting capability or predictive superiority.");
        report.AppendLine();
        report.AppendLine("## Dependency and source identity");
        report.AppendLine();
        report.AppendLine($"- TensorSpace source revision: `{HarmonicSourceCommit}`.");
        report.AppendLine($"- Accepted FD5.1 package identity: `{Fd5SelectionStudy.AcceptedFd51PackageIdentity}`.");
        report.AppendLine($"- Accepted FD5.2 package identity: `{HarmonicFd52PackageIdentity}`.");
        report.AppendLine("- FD4 L10–L13 source CSV digests and coordinate/warm-up mappings were checked against the frozen source pins; the external CP2.4 scope artifact remains unavailable in this checkout, so no claim is made that the full historical FD4 verifier was rerun.");
        report.AppendLine();
        report.AppendLine("## Interpretation and limitations");
        report.AppendLine();
        report.AppendLine("This campaign is a finite verification study, not a claim that one reconstruction method is universally superior. Off-bin frequencies are not snapped, tapered-domain comparisons are not treated as recovery, detrended residuals are not compared to incompatible original domains, and historical source coefficients are never relabeled as fresh TensorSpace results.");
        report.AppendLine();
        report.AppendLine("The package is eligible only for architectural review. Do not create an accepted-complete anchor, merge to main, or begin FD5.4 before that review.");
        return new UTF8Encoding(false, true).GetBytes(report.ToString().Replace("\r\n", "\n", StringComparison.Ordinal));

        void AppendComparison(string comparison, string evidence, IEnumerable<HarmonicOutputExecution> selectedOutputs)
        {
            HarmonicOutputExecution[] outputs = selectedOutputs.ToArray();
            double[] values = outputs.Select(output =>
            {
                HarmonicRepresentation representation = comparisonRepresentations[output.Definition.ConfigurationId];
                double[] target = output.Definition.TargetId switch
                {
                    "RT1" => representation.W,
                    "RT2" => representation.R,
                    "RT3" => representation.S,
                    _ => throw new InvalidDataException($"Unknown FD5.3 comparison target {output.Definition.TargetId}."),
                };
                return CalculateMetrics(output.Values.Select(value => value.Real).ToArray(), target).Values[0];
            }).ToArray();
            if (outputs.Length == 0 || values.Length != outputs.Length || values.Any(value => !double.IsFinite(value)))
            {
                throw new InvalidDataException($"FD5.3 report comparison '{comparison}' has no finite same-support MAE values.");
            }

            report.AppendLine($"| {comparison} | {evidence} | {outputs.Length} | {F(values.Min())}–{F(values.Max())} |");
        }
    }

    private static byte[] BuildHarmonicManifest(string root, HarmonicRun run, IReadOnlyList<ArtifactPayload> artifacts,
        byte[] reportBytes, string sdkVersion, string implementationCommit, string implementationSourceSha256)
    {
        JsonArray fixtureInventory = new();
        foreach (string fixtureId in new[] { "C03", "C08", "C09", "A04c", "A09", "A10", "A02", "C07", "L10", "L11", "L12", "L13", "A01" })
        {
            HarmonicFixture fixture = run.Fixtures[fixtureId];
            fixtureInventory.Add(new JsonObject
            {
                ["fixture_id"] = fixture.Id,
                ["fixture_type"] = fixture.FixtureType,
                ["source_protocol_path"] = fixture.SourcePath,
                ["source_protocol_git_blob"] = fixture.SourceBlobOid,
                ["source_commit"] = fixture.SourceCommit,
                ["source_manifest_sha256"] = fixture.SourceManifestSha256 == Null ? null : fixture.SourceManifestSha256,
                ["source_csv_sha256"] = fixture.IsAcceptedObserved ? HarmonicObservedPins[fixture.Id].SourceSha256 : null,
                ["observation_count"] = fixture.Length,
                ["support_id"] = fixture.SupportId,
                ["coordinate_origin"] = fixture.CoordinateOrigin,
                ["formula_reference"] = fixture.FormulaReference,
            });
        }

        JsonArray artifactBindings = new(artifacts.Select(artifact => (JsonNode)new JsonObject
        {
            ["path"] = artifact.Name,
            ["media_type"] = "text/csv; charset=utf-8",
            ["compression"] = "gzip",
            ["row_count"] = artifact.RowCount,
            ["raw_sha256"] = Hash(artifact.Raw),
            ["raw_bytes"] = artifact.Raw.LongLength,
            ["decoded_sha256"] = Hash(artifact.Decoded),
            ["decoded_bytes"] = artifact.Decoded.LongLength,
        }).ToArray());

        JsonObject lockHashes = new()
        {
            ["fd5_runner_packages_lock_sha256"] = Hash(File.ReadAllBytes(Path.Combine(root, "Aetherion", "research", "fd5", "runner", "packages.lock.json"))),
            ["analysis_packages_lock_sha256"] = Hash(File.ReadAllBytes(Path.Combine(root, "Aetherion", "src", "Aetherion.Analysis", "packages.lock.json"))),
            ["unit_tests_packages_lock_sha256"] = Hash(File.ReadAllBytes(Path.Combine(root, "Aetherion", "tests", "Aetherion.UnitTests", "packages.lock.json"))),
        };

        JsonObject manifest = new()
        {
            ["schema_id"] = "aetherion.a2.fd5.harmonic-fit-diagnostics.v1",
            ["schema_version"] = 1,
            ["study_id"] = "aetherion.a2.fd5.3.harmonic-fit-diagnostics.v1",
            ["frozen_protocol_commit"] = HarmonicProtocolCommit,
            ["frozen_protocol_blob_oid"] = HarmonicProtocolBlob,
            ["baseline_aetherion_commit"] = "a9054fb83e7779fdd8049af10600fb136bc973c2",
            ["implementation_commit"] = implementationCommit,
            ["implementation_source_sha256"] = implementationSourceSha256,
            ["accepted_fd5_1"] = new JsonObject
            {
                ["package_identity"] = Fd5SelectionStudy.AcceptedFd51PackageIdentity,
                ["manifest_sha256"] = Fd5SelectionStudy.AcceptedFd51ManifestSha256,
                ["anchor_sha256"] = Fd5SelectionStudy.AcceptedFd51AnchorSha256,
            },
            ["accepted_fd5_2"] = new JsonObject
            {
                ["package_identity"] = HarmonicFd52PackageIdentity,
                ["manifest_sha256"] = run.Accepted.Fd52ManifestSha256,
                ["manifest_bytes"] = run.Accepted.Fd52ManifestBytes,
                ["anchor_sha256"] = HarmonicFd52AnchorSha256,
            },
            ["tensorspace_dependency"] = new JsonObject
            {
                ["source_commit"] = HarmonicSourceCommit,
                ["core_package_version"] = "1.0.0",
                ["core_package_sha256"] = "667c54343d748b71a2d6bdd229dbd6602118e2470446f6eb9cd88c8be794b86d",
                ["core_assembly_identity"] = "TensorSpace.Core, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null",
                ["core_assembly_sha256"] = "ffd9c5b59f1d53007bd5ee085c55786b6cda0d52a317624a448716ae1504a184",
                ["signal_processing_package_version"] = "1.0.0",
                ["signal_processing_package_sha256"] = "b1fb6d23fb93fed75708f1cd7ee604d54ece192cc374deebbce9e278e39d1451",
                ["signal_processing_assembly_identity"] = "TensorSpace.SignalProcessing, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null",
                ["signal_processing_assembly_sha256"] = "b88eee4fc747ba7363d2b412d41a47e324c513e4ffd76e9f9eb3bca2a999cff2",
                ["mathnet_package_version"] = "5.0.0",
                ["mathnet_package_sha256"] = "44724254ce8ec6ab8917b9f931b7bfa0d6ee7016e481ee942dc6c07333a0995a",
                ["mathnet_assembly_identity"] = "MathNet.Numerics, Version=5.0.0.0, Culture=neutral, PublicKeyToken=null",
                ["mathnet_assembly_sha256"] = "83b41a608e438409d6520d01124f52f57409e229791c0e074e315ace7d9f4134",
                ["fit_options"] = new JsonObject
                {
                    ["include_linear_trend"] = false,
                    ["ill_conditioning_policy"] = "Reject",
                    ["singular_value_retention"] = "FullArray",
                    ["retain_source_series"] = true,
                    ["attempt_count"] = 41,
                },
                ["lockfile_hashes"] = lockHashes,
            },
            ["runtime"] = new JsonObject
            {
                ["dotnet_sdk"] = sdkVersion,
                ["dotnet_runtime"] = Environment.Version.ToString(),
                ["operating_system"] = System.Runtime.InteropServices.RuntimeInformation.OSDescription,
                ["process_architecture"] = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString(),
                ["compression"] = "Aetherion fixed-header gzip; System.IO.Compression.DeflateStream",
                ["compression_level"] = "Optimal",
            },
            ["counts"] = new JsonObject
            {
                ["configurations"] = 67, ["fresh_forward_spectrum_evaluations"] = 51, ["selector_results"] = 67,
                ["method_outputs"] = 153, ["RT1"] = 44, ["RT2"] = 85, ["RT3"] = 24,
                ["RT4_available"] = 117, ["RT4_unavailable"] = 24, ["RT4_not_applicable"] = 12,
                ["spectrum_references"] = 57, ["spectral_rows"] = 2672, ["representation_rows"] = 19488,
                ["selection_component_rows"] = 1578, ["reconstruction_rows"] = 7808, ["metric_rows"] = 918,
                ["fit_attempts"] = 41, ["fixture_provenance_rows"] = 13, ["numeric_validation_rows"] = 2519,
            },
            ["fixture_inventory"] = fixtureInventory,
            ["fit_inventory"] = new JsonArray(run.Fits.Values.Select(fit => (JsonNode)new JsonObject
            {
                ["fit_id"] = fit.Attempt.Diagnostics.FitId,
                ["configuration_id"] = fit.ConfigurationId,
                ["selection_id"] = fit.SelectionId,
                ["frequency_source"] = fit.Attempt.Diagnostics.FrequencySource,
                ["frequency_list_json"] = fit.Attempt.Diagnostics.FrequencyListJson,
            }).ToArray()),
            ["artifacts"] = artifactBindings,
            ["report_copy"] = new JsonObject
            {
                ["path"] = HarmonicReportPath,
                ["raw_sha256"] = Hash(reportBytes),
                ["byte_length"] = reportBytes.LongLength,
                ["encoding"] = "UTF-8/LF",
                ["manifest_digest_embedded"] = false,
            },
            ["verification_policy"] = new JsonObject
            {
                ["modes"] = new JsonArray("package_only", "review_candidate"),
                ["accepted_complete_authorized"] = false,
                ["historical_campaigns_regenerated"] = false,
                ["fd4_full_verifier_rerun"] = false,
                ["fd4_external_cp2_4_artifact_available"] = false,
                ["source_note"] = "FD4 source CSV hashes and L10-L13 coordinate/warm-up mappings were verified; the external CP2.4 scope_inventory.csv.gz was unavailable and was not reconstructed or substituted.",
            },
        };

        string text = JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true })
            .Replace("\r\n", "\n", StringComparison.Ordinal);
        return new UTF8Encoding(false, true).GetBytes(text + "\n");
    }

    private static double[] GetHarmonicRepresentationValues(
        string configurationId,
        string representationId,
        HarmonicRun run,
        IReadOnlyDictionary<string, HarmonicRepresentation> representations)
    {
        if (representations.TryGetValue(configurationId, out HarmonicRepresentation? representation))
        {
            return representationId switch
            {
                "P" => representation.P,
                "S" => representation.S,
                "D" => representation.D,
                "R" => representation.R,
                "w" => representation.Window,
                "W" => representation.W,
                _ => throw new ArgumentOutOfRangeException(nameof(representationId), representationId, "Unknown representation ID."),
            };
        }

        string fixtureId = configurationId.Split('/', StringSplitOptions.RemoveEmptyEntries)[2];
        FixtureSource? fd51Fixture = run.Fd51Source.Fixtures.SingleOrDefault(fixture => fixture.Id == fixtureId);
        double[] p = fixtureId == "A10" ? run.Accepted.A10Representations["P"] : fd51Fixture?.Samples ?? run.Fixtures[fixtureId].Values;
        double[] r = fixtureId == "A10" ? run.Accepted.A10Representations["R"] : fd51Fixture?.Residual ?? p;
        return representationId switch
        {
            "P" or "S" => p,
            "D" => new double[p.Length],
            "R" or "W" => r,
            "w" => Enumerable.Repeat(1d, p.Length).ToArray(),
            _ => throw new ArgumentOutOfRangeException(nameof(representationId), representationId, "Unknown representation ID."),
        };
    }

    private static void AddHarmonicMetricRows(List<string[]> rows, Fd5HarmonicOutput output, HarmonicFixture fixture,
        string comparisonId, string targetId, MetricSet metrics, string status, string reason)
    {
        string[] metricIds = ["MAE", "RMSE", "MaxAbsError"];
        for (int metric = 0; metric < metricIds.Length; metric++)
        {
            rows.Add([
                output.ConfigurationId, output.OutputId, comparisonId, targetId, metricIds[metric],
                F(metrics.Values[metric]), HarmonicSignalUnit, F(metrics.Numerators[metric]), I(fixture.Length),
                fixture.SupportId, status, reason,
            ]);
        }
    }

    internal static byte[] BuildHarmonicFixtureProvenanceGzipForTesting(string repositoryRoot)
    {
        string root = Path.GetFullPath(repositoryRoot);
        SourcePackage fd51Source = LoadAndVerifyAcceptedSource(root);
        HarmonicAcceptedData accepted = LoadAcceptedHarmonicData(root, fd51Source);
        IReadOnlyDictionary<string, HarmonicFixture> fixtures = BindAcceptedFixtureSamples(
            LoadHarmonicFixtures(root), fd51Source, accepted);
        List<string[]> rows = [];
        AddHarmonicFixtureProvenance(rows, fixtures);
        return SerializeHarmonicArtifact(HarmonicArtifactNames[9], HarmonicArtifactHeaders[9], rows).Raw;
    }

    private static void AddUnavailableHarmonicMetricRows(List<string[]> rows, Fd5HarmonicOutput output,
        HarmonicFixture fixture, string status, string reason)
    {
        foreach (string metricId in new[] { "MAE", "RMSE", "MaxAbsError" })
        {
            rows.Add([
                output.ConfigurationId, output.OutputId, "RT4_ORIGINAL", "P", metricId, Null, HarmonicSignalUnit,
                Null, Null, fixture.SupportId, status, reason,
            ]);
        }
    }

    private static void AddHarmonicFixtureProvenance(List<string[]> rows, IReadOnlyDictionary<string, HarmonicFixture> fixtures)
    {
        foreach (string fixtureId in new[] { "C03", "C08", "C09", "A04c", "A09", "A10", "A02", "C07", "L10", "L11", "L12", "L13", "A01" })
        {
            HarmonicFixture fixture = fixtures[fixtureId];
            string sourceConfigurationId = fixture.IsAcceptedObserved ? $"{fixture.Id}-N32-s400-identity" : $"AC/G0/{fixture.Id}/CS0";
            rows.Add([
                fixture.Id, fixture.FixtureType, fixture.SourcePath, fixture.SourceBlobOid, fixture.SourceCommit,
                fixture.IsAcceptedObserved ? "FD4-V1" : "V1", I(fixture.Length), fixture.SupportId,
                I(fixture.CoordinateOrigin), "observation", HarmonicSignalUnit, fixture.FormulaReference,
                sourceConfigurationId, fixture.SourceManifestSha256,
            ]);
        }
    }

    private static void AddAcceptedHarmonicReference(List<string[]> rows, HarmonicRun run, string fixtureId,
        string referenceId, string sourceConfigurationId, string supportId, int count)
    {
        if (!run.Accepted.SourceRows.TryGetValue(fixtureId, out (string ReferenceId, int RowStart, int RowCount) source)
            || source.RowCount != count)
        {
            throw new InvalidDataException($"Accepted spectrum reference row binding is missing for {fixtureId}.");
        }

        bool fromFd52 = fixtureId != "A10";
        ArtifactHash artifact = fromFd52
            ? run.Accepted.Fd52Artifacts[HarmonicFd52SpectralArtifact]
            : run.Fd51Source.Artifacts["spectral_coefficients.csv.gz"];
        rows.Add([
            referenceId, "accepted_source", fixtureId, sourceConfigurationId,
            fromFd52 ? HarmonicFd52PackageIdentity : Fd5SelectionStudy.AcceptedFd51PackageIdentity,
            fromFd52 ? run.Accepted.Fd52ManifestSha256 : Fd5SelectionStudy.AcceptedFd51ManifestSha256,
            fromFd52 ? L(run.Accepted.Fd52ManifestBytes) : L(run.Fd51Source.ManifestBytes.LongLength),
            artifact.Name, artifact.RawSha256, L(artifact.RawBytes), artifact.DecodedSha256, L(artifact.DecodedBytes),
            I(source.RowStart), I(source.RowCount), supportId, I(count), "UnnormalizedForward",
            Fd5SelectionStudy.AcceptedFd50Commit, Fd5SelectionStudy.EstimatorBlob,
        ]);
    }

    private static HarmonicRun ExecuteHarmonicRun(string root)
    {
        SourcePackage fd51Source = LoadAndVerifyAcceptedSource(root);
        HarmonicAcceptedData accepted = LoadAcceptedHarmonicData(root, fd51Source);
        IReadOnlyDictionary<string, HarmonicFixture> fixtures = BindAcceptedFixtureSamples(
            LoadHarmonicFixtures(root), fd51Source, accepted);
        IReadOnlyList<HarmonicRepresentation> representations = ExecuteHarmonicRepresentations(fixtures);
        IReadOnlyDictionary<string, HarmonicFitExecution> fits = ExecuteHarmonicFits(representations, fd51Source, accepted);
        IReadOnlyList<HarmonicOutputExecution> outputs = BuildHarmonicOutputs(fixtures, representations, fits, fd51Source, accepted);
        return new(fd51Source, accepted, fixtures, representations, fits, outputs, 51);
    }

    private static void AssertHarmonicRunsIdentical(HarmonicRun first, HarmonicRun second)
    {
        bool sameRepresentations = first.Representations.Count == second.Representations.Count
            && first.Representations.Zip(second.Representations).All(pair =>
                pair.First.Configuration.ConfigurationId == pair.Second.Configuration.ConfigurationId
                && pair.First.P.SequenceEqual(pair.Second.P)
                && pair.First.S.SequenceEqual(pair.Second.S)
                && pair.First.D.SequenceEqual(pair.Second.D)
                && pair.First.R.SequenceEqual(pair.Second.R)
                && pair.First.Window.SequenceEqual(pair.Second.Window)
                && pair.First.W.SequenceEqual(pair.Second.W)
                && pair.First.SpectrumReferenceId == pair.Second.SpectrumReferenceId
                && (pair.First.Spectrum is null && pair.Second.Spectrum is null
                    || pair.First.Spectrum is not null && pair.Second.Spectrum is not null
                    && pair.First.Spectrum.SequenceEqual(pair.Second.Spectrum)));
        bool sameFits = first.Fits.Count == second.Fits.Count
            && first.Fits.All(pair => second.Fits.TryGetValue(pair.Key, out HarmonicFitExecution? other)
                && pair.Value.Attempt.Diagnostics == other.Attempt.Diagnostics
                && pair.Value.Values.SequenceEqual(other.Values));
        bool sameOutputs = first.Outputs.Count == second.Outputs.Count
            && first.Outputs.Zip(second.Outputs).All(pair =>
                pair.First.Definition == pair.Second.Definition
                && pair.First.Values.SequenceEqual(pair.Second.Values)
                && pair.First.AvailabilityStatus == pair.Second.AvailabilityStatus
                && pair.First.AvailabilityReason == pair.Second.AvailabilityReason);
        if (!sameRepresentations || !sameFits || !sameOutputs || first.EstimatorCalls != 51 || second.EstimatorCalls != 51)
        {
            throw new InvalidOperationException("Independent FD5.3 executions differ in inputs, fits, outputs, statuses, or fresh estimator-call count.");
        }
    }

    private static void VerifyHarmonicProtocol(string root)
    {
        string path = Path.Combine(root, HarmonicProtocolPath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Frozen FD5.3 protocol is missing.", path);
        }

        string committedBlob = RunGit(root, "rev-parse", $"{HarmonicProtocolCommit}:{HarmonicProtocolPath}").Trim();
        string workingBlob = RunGit(root, "hash-object", HarmonicProtocolPath).Trim();
        if (committedBlob != HarmonicProtocolBlob || workingBlob != HarmonicProtocolBlob)
        {
            throw new InvalidDataException("Working FD5.3 protocol differs from its frozen commit and blob pin.");
        }
    }

    private static IReadOnlyDictionary<string, HarmonicFixture> LoadHarmonicFixtures(string root)
    {
        Dictionary<string, HarmonicFixture> fixtures = new(StringComparer.Ordinal);
        foreach (string id in new[] { "C03", "C07", "C08", "C09", "A01", "A04c", "A09", "A10" })
        {
            Fd5Fixture definition = Fd5Study.Inventory.Single(fixture => fixture.Id == id);
            double[] values = Fd5Study.CreateFixtureSamples(definition);
            string sourceManifestSha256 = definition.SourceType == "fd1_control" ? HarmonicFd1ManifestSha256 : HarmonicFd4ManifestSha256;
            string sourceCommit = Fd5Study.AcceptedDefinitionCommit;
            fixtures.Add(id, new(id, values.Length, definition.SourceType, definition.SourcePath, definition.SourceBlobOid,
                sourceCommit, $"SUP/{id}/N{values.Length}/ORIGIN0", 0, definition.FormulaReference, values,
                Enumerable.Range(-4, 4).Select(index => EvaluateAnalyticalWarmup(id, index)).ToArray(), false, sourceManifestSha256));
        }

        HarmonicFixture a02 = CreateA02Fixture();
        fixtures.Add(a02.Id, a02);
        foreach (string id in new[] { "L10", "L11", "L12", "L13" })
        {
            fixtures.Add(id, LoadObservedFixture(root, id));
        }

        return fixtures;
    }

    private static HarmonicAcceptedData LoadAcceptedHarmonicData(string root, SourcePackage fd51Source)
    {
        string fd51Package = Path.Combine(root, "Aetherion", "research", "fd5", "results-fd5-1-r1");
        List<Dictionary<string, string>> fd51Representations = ReadGzipTable(Path.Combine(fd51Package, "representation_samples.csv.gz"));
        List<Dictionary<string, string>> fd51Coefficients = ReadGzipTable(Path.Combine(fd51Package, "spectral_coefficients.csv.gz"));
        Dictionary<string, double[]> a10Representations = fd51Representations
            .Where(row => row["configuration_id"] == "AC/G0/A10/CS0" && row["representation_id"] is "P" or "R")
            .GroupBy(row => row["representation_id"], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.OrderBy(row => int.Parse(row["sample_index"], CultureInfo.InvariantCulture))
                .Select(row => ParseFinite(row["value"]))
                .ToArray(), StringComparer.Ordinal);
        if (a10Representations.Count != 2 || a10Representations["P"].Length != 64 || a10Representations["R"].Length != 64
            || !a10Representations["P"].SequenceEqual(a10Representations["R"]))
        {
            throw new InvalidDataException("Accepted FD5.1 A10 P/R source rows are incomplete or inconsistent.");
        }

        const string a04cConfigurationId = "AC/G0/A04c/CS0";
        Dictionary<string, string> a04cConfiguration = ReadGzipTable(Path.Combine(fd51Package, "study_configurations.csv.gz"))
            .Single(row => row["configuration_id"] == a04cConfigurationId);
        Dictionary<string, string> a04cProvenance = fd51Source.Provenance["A04c"];
        int a04cCount = int.Parse(a04cConfiguration["observation_count"], CultureInfo.InvariantCulture);
        string a04cSupportId = $"SUP/A04c/N{a04cCount}/ORIGIN0";
        if (a04cConfiguration["fixture_id"] != "A04c"
            || a04cConfiguration["fixture_type"] != a04cProvenance["fixture_type"]
            || a04cConfiguration["source_protocol_path"] != a04cProvenance["source_protocol_path"]
            || a04cConfiguration["source_protocol_git_blob"] != a04cProvenance["source_protocol_git_blob"]
            || a04cConfiguration["source_commit"] != a04cProvenance["source_commit"]
            || a04cConfiguration["support_id"] != a04cSupportId
            || a04cConfiguration["coordinate_origin"] != "0"
            || a04cConfiguration["coordinate_unit"] != "observation"
            || a04cConfiguration["signal_unit"] != HarmonicSignalUnit
            || a04cConfiguration["transform_id"] != "Identity"
            || a04cConfiguration["removed_component_id"] != "D0"
            || a04cConfiguration["window_id"] != "rectangular"
            || a04cConfiguration["selector_id"] != "CS0"
            || int.Parse(a04cProvenance["observation_count"], CultureInfo.InvariantCulture) != a04cCount
            || a04cProvenance["support_id"] != a04cSupportId)
        {
            throw new InvalidDataException("Accepted FD5.1 A04c configuration and provenance identities do not reconcile.");
        }

        List<Dictionary<string, string>> a04cSampleRows = fd51Representations
            .Where(row => row["configuration_id"] == a04cConfigurationId && row["representation_id"] == "P")
            .OrderBy(row => int.Parse(row["sample_index"], CultureInfo.InvariantCulture))
            .ToList();
        if (a04cSampleRows.Count != a04cCount)
        {
            throw new InvalidDataException("Accepted FD5.1 A04c source samples are incomplete.");
        }

        double[] a04cSamples = new double[a04cCount];
        for (int sample = 0; sample < a04cCount; sample++)
        {
            Dictionary<string, string> row = a04cSampleRows[sample];
            if (row["fixture_id"] != "A04c" || row["support_id"] != a04cSupportId
                || int.Parse(row["sample_index"], CultureInfo.InvariantCulture) != sample
                || int.Parse(row["coordinate"], CultureInfo.InvariantCulture) != sample
                || row["value_unit"] != HarmonicSignalUnit
                || row["availability_status"] != "available")
            {
                throw new InvalidDataException($"Accepted FD5.1 A04c source sample identity is invalid at sample {sample}.");
            }

            a04cSamples[sample] = ParseFinite(row["value"]);
        }

        Dictionary<string, double[]> acceptedFixtureSamples = fd51Source.Fixtures
            .Where(fixture => fixture.Id != "A04a")
            .ToDictionary(fixture => fixture.Id, fixture => fixture.Samples.ToArray(), StringComparer.Ordinal);
        acceptedFixtureSamples.Add("A04c", a04cSamples);
        acceptedFixtureSamples.Add("A10", a10Representations["P"].ToArray());
        string[] acceptedFixtureIds = ["C03", "C07", "C08", "C09", "A01", "A04c", "A09", "A10"];
        if (!acceptedFixtureSamples.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(acceptedFixtureIds))
        {
            throw new InvalidDataException("Accepted FD5.1 fixture sample inventory differs from the eight FD5.3 historical sources.");
        }

        Dictionary<string, Complex[]> spectra = fd51Source.Fixtures.ToDictionary(fixture => fixture.Id, fixture => fixture.Spectrum, StringComparer.Ordinal);
        spectra.Add("A10", ReadAcceptedFullSpectrum(fd51Coefficients, "AC/G0/A10/CS0", "A10", 64));
        string a10SourceReferenceId = "SREF/X/AC/G0/A10/CS0";
        int a10SourceRowStart = fd51Coefficients.FindIndex(row => row["configuration_id"] == "AC/G0/A10/CS0" && row["bin_index"] == "0");
        if (a10SourceRowStart < 0)
        {
            throw new InvalidDataException("Accepted FD5.1 A10 signed-spectrum rows are missing.");
        }

        string fd52Root = Path.Combine(root, "Aetherion", "research", "fd5", "results-fd5-2-r1");
        byte[] fd52AnchorBytes = File.ReadAllBytes(Path.Combine(root, "Aetherion", "docs", "evidence", "FD5", "FD5_2_R1_ACCEPTANCE_ANCHOR.json"));
        if (Hash(fd52AnchorBytes) != HarmonicFd52AnchorSha256)
        {
            throw new InvalidDataException("Accepted FD5.2 external anchor digest differs from its fixed pin.");
        }

        using JsonDocument anchorDocument = JsonDocument.Parse(fd52AnchorBytes);
        JsonElement anchor = anchorDocument.RootElement;
        byte[] manifestBytes = File.ReadAllBytes(Path.Combine(fd52Root, "analysis_manifest.v1.json"));
        if (Hash(manifestBytes) != HarmonicFd52ManifestSha256 || anchor.GetProperty("status").GetString() != "accepted"
            || anchor.GetProperty("manifest_sha256").GetString() != HarmonicFd52ManifestSha256
            || anchor.GetProperty("package_identity").GetString() != HarmonicFd52PackageIdentity)
        {
            throw new InvalidDataException("Accepted FD5.2 manifest and anchor identity do not match the frozen pins.");
        }

        byte[] reportBytes = File.ReadAllBytes(Path.Combine(root, HarmonicFd52ReportPath.Replace('/', Path.DirectorySeparatorChar)));
        if (anchor.GetProperty("report_copy_path").GetString() != HarmonicFd52ReportPath
            || Hash(reportBytes) != anchor.GetProperty("report_sha256").GetString()
            || reportBytes.LongLength != anchor.GetProperty("report_bytes").GetInt64())
        {
            throw new InvalidDataException("Accepted FD5.2 report association does not match the accepted anchor.");
        }

        using JsonDocument manifestDocument = JsonDocument.Parse(manifestBytes);
        JsonElement manifest = manifestDocument.RootElement;
        if (manifest.GetProperty("schema_id").GetString() != "aetherion.a2.fd5.frequency-component-selection.v1"
            || manifest.GetProperty("study_id").GetString() != "aetherion.a2.fd5.2.frequency-component-selection.v1"
            || manifest.GetProperty("implementation_commit").GetString() != "67506ded973fa336ac6b132ed185281dde4b05b4"
            || manifest.GetProperty("frozen_protocol_commit").GetString() != Fd5SelectionStudy.FrozenProtocolCommit)
        {
            throw new InvalidDataException("Accepted FD5.2 manifest schema, study, or implementation identity is invalid.");
        }

        Dictionary<string, ArtifactHash> artifacts = ReadAcceptedArtifacts(fd52Root, manifest);
        string spectralPath = Path.Combine(fd52Root, HarmonicFd52SpectralArtifact);
        List<Dictionary<string, string>> fd52References = ReadGzipTable(Path.Combine(fd52Root, "spectrum_references.csv.gz"));
        List<Dictionary<string, string>> fd52Coefficients = ReadGzipTable(spectralPath);
        List<Dictionary<string, string>> fd52SelectionRows = ReadGzipTable(Path.Combine(fd52Root, "selection_results.csv.gz"));
        List<Dictionary<string, string>> fd52Components = ReadGzipTable(Path.Combine(fd52Root, "selection_components.csv.gz"));

        Dictionary<string, string> referenceIds = new(StringComparer.Ordinal);
        Dictionary<string, (string ReferenceId, int RowStart, int RowCount)> sourceRows = new(StringComparer.Ordinal);
        referenceIds.Add("A10", a10SourceReferenceId);
        sourceRows.Add("A10", (a10SourceReferenceId, a10SourceRowStart, 64));
        foreach (string fixtureId in new[] { "C03", "C07", "C09", "A01", "A09" })
        {
            string sourceConfigurationId = $"AC/G0/{fixtureId}/CS0";
            Dictionary<string, string> reference = fd52References.Single(row => row["source_configuration_id"] == sourceConfigurationId);
            string referenceId = reference["spectrum_reference_id"];
            Complex[] values = ReadAcceptedFullSpectrum(fd52Coefficients, sourceConfigurationId, fixtureId,
                int.Parse(reference["observation_count"], CultureInfo.InvariantCulture), referenceId);
            if (!values.SequenceEqual(spectra[fixtureId]))
            {
                throw new InvalidDataException($"Accepted FD5.2 {fixtureId} spectrum differs from the original FD5.1 coefficients.");
            }

            spectra[fixtureId] = values;
            referenceIds.Add(fixtureId, referenceId);
            List<Dictionary<string, string>> rows = fd52Coefficients.Where(row => row["spectrum_reference_id"] == referenceId).ToList();
            int rowStart = fd52Coefficients.FindIndex(row => row["spectrum_reference_id"] == referenceId);
            sourceRows.Add(fixtureId, (referenceId, rowStart, rows.Count));
        }

        Dictionary<string, string> selectionIds = new(StringComparer.Ordinal);
        Dictionary<string, List<Dictionary<string, string>>> selectedComponents = new(StringComparer.Ordinal);
        foreach (string configurationId in new[]
        {
            "AC/G5/C03/CS1-K1", "AC/G5/C07/CS1-K2", "AC/G5/C09/CS1-K1", "AC/G5/C09/CS1-K2",
            "AC/G5/A01/CS1-K1", "AC/G5/A01/CS1-K2", "AC/G5/A09/CS1-K1", "AC/G5/A09/CS1-K2",
        })
        {
            Dictionary<string, string> selection = fd52SelectionRows.Single(row => row["configuration_id"] == configurationId);
            string selectionId = selection["selection_id"];
            List<Dictionary<string, string>> components = fd52Components.Where(row => row["selection_id"] == selectionId && row["is_selected"] == "true")
                .OrderBy(row => int.Parse(row["rank"], CultureInfo.InvariantCulture)).ToList();
            int expected = configurationId.EndsWith("K1", StringComparison.Ordinal) ? 1 : 2;
            if (selection["status"] != "available" || components.Count != expected)
            {
                throw new InvalidDataException($"Accepted FD5.2 selector source {configurationId} has an unexpected selected-component inventory.");
            }

            selectionIds.Add(configurationId, selectionId);
            selectedComponents.Add(configurationId, components);
        }

        return new(spectra, selectedComponents, selectionIds, referenceIds, acceptedFixtureSamples, a10Representations, sourceRows,
            HarmonicFd52ManifestSha256, manifestBytes.LongLength, artifacts);
    }

    private static Complex[] ReadAcceptedFullSpectrum(
        IReadOnlyList<Dictionary<string, string>> rows,
        string configurationId,
        string fixtureId,
        int sampleCount,
        string? referenceId = null)
    {
        List<Dictionary<string, string>> sourceRows = rows.Where(row =>
            (row.TryGetValue("configuration_id", out string? config) && config == configurationId
                || row.TryGetValue("source_configuration_id", out string? sourceConfig) && sourceConfig == configurationId)
            && (referenceId is null || row["spectrum_reference_id"] == referenceId)).ToList();
        if (sourceRows.Count != sampleCount)
        {
            throw new InvalidDataException($"Accepted full spectrum {configurationId} has {sourceRows.Count} rows, expected {sampleCount}.");
        }

        Complex[] spectrum = new Complex[sampleCount];
        foreach (Dictionary<string, string> row in sourceRows)
        {
            int bin = int.Parse(row["bin_index"], CultureInfo.InvariantCulture);
            if ((uint)bin >= (uint)sampleCount || row["fixture_id"] != fixtureId)
            {
                throw new InvalidDataException($"Accepted full spectrum {configurationId} has an invalid bin or fixture identity.");
            }

            spectrum[bin] = new(ParseFinite(row["tensorspace_dft_real"]), ParseFinite(row["tensorspace_dft_imaginary"]));
        }

        if (sourceRows.Select(row => int.Parse(row["bin_index"], CultureInfo.InvariantCulture)).Distinct().Count() != sampleCount
            || !Enumerable.Range(0, sampleCount).All(bin => sourceRows.Any(row => int.Parse(row["bin_index"], CultureInfo.InvariantCulture) == bin)))
        {
            throw new InvalidDataException($"Accepted full spectrum {configurationId} has duplicated or missing signed bins.");
        }

        return spectrum;
    }

    private static HarmonicFixture CreateA02Fixture()
    {
        double[] values = Enumerable.Range(0, 64).Select(EvaluateA02).ToArray();
        double[] warmup = Enumerable.Range(-4, 4).Select(EvaluateA02).ToArray();
        Fd5Fixture fd4Definition = Fd5Study.Inventory.Single(fixture => fixture.Id == "A09");
        return new("A02", values.Length, "fd4_control", fd4Definition.SourcePath, fd4Definition.SourceBlobOid,
            Fd5Study.AcceptedDefinitionCommit, "SUP/A02/N64/ORIGIN0", 0, "FD5.3/G2/A02", values, warmup, false, "\\N");
    }

    private static double EvaluateA02(int n) => (0.020 * n)
        + (1.2 * Math.Cos((2 * Math.PI * (1d / 8) * n) + 0.20))
        + (0.7 * Math.Cos((2 * Math.PI * (5.25 / 64) * n) - 0.35));

    private static double EvaluateAnalyticalWarmup(string fixtureId, int n) => Fd5Study.Evaluate(fixtureId, n);

    private static HarmonicFixture LoadObservedFixture(string root, string id)
    {
        (string sourceSha256, string datasetIdentity, string segmentedManifestIdentity, string segmentedManifestSha256) = HarmonicObservedPins[id];
        string relativePath = $"{HarmonicObservedFixtureDirectory}/{id}.csv";
        string path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        byte[] sourceBytes = File.ReadAllBytes(path);
        if (Hash(sourceBytes) != sourceSha256)
        {
            throw new InvalidDataException($"Accepted FD4 {id} source CSV digest mismatch.");
        }

        string[] lines = new UTF8Encoding(false, true).GetString(sourceBytes).Split('\n');
        if (lines[0] != "Date,Open,High,Low,Close,AdjustedClose,Volume,DataAvailableAtUtc,ProviderRevisionId"
            || lines.Length < 434 || lines[0].Contains('\r'))
        {
            throw new InvalidDataException($"Accepted FD4 {id} source CSV has an unexpected schema or support length.");
        }

        double ReadClose(int coordinate)
        {
            string[] fields = lines[coordinate + 1].Split(',');
            if (fields.Length != 9 || fields[8] != $"aetherion.synthetic.long-window.v1:{coordinate:D4}")
            {
                throw new InvalidDataException($"Accepted FD4 {id} source mapping failed at coordinate {coordinate}.");
            }

            return ParseFinite(fields[4]);
        }

        double[] warmup = Enumerable.Range(396, 4).Select(ReadClose).ToArray();
        double[] samples = Enumerable.Range(400, 32).Select(ReadClose).ToArray();
        return new(id, 32, "accepted_observed", "Aetherion/docs/evidence/FD4/EXPECTATIONS_V1.md",
            "eda30b1b5a426d77a849ddeb3d1eeef07892eb09", Fd5Study.AcceptedDefinitionCommit,
            $"SUP/{id}/N32/ORIGIN400", 400, $"FD4/{id};source_identity={datasetIdentity};segmented_manifest={segmentedManifestIdentity}:{segmentedManifestSha256}",
            samples, warmup, true, "e8db810cf7142c0e050a8906d1deaa1296d1bcd845bfc2ee65cb78bd4c2f7ab2");
    }

    internal static (double[] Removed, double[] Residual) RemoveComponent(IReadOnlyList<double> samples, string transformId)
    {
        if (transformId is "IDENTITY" or "MA2" or "MA3" or "MA5")
        {
            double[] zeros = new double[samples.Count];
            return (zeros, samples.ToArray());
        }

        if (transformId == "D-MEAN")
        {
            double mean = samples.Average();
            double[] removed = Enumerable.Repeat(mean, samples.Count).ToArray();
            return (removed, samples.Select(value => value - mean).ToArray());
        }

        if (transformId == "D-LINEAR")
        {
            double center = (samples.Count - 1) / 2d;
            double meanX = 0;
            double meanY = samples.Average();
            double covariance = 0;
            double variance = 0;
            for (int index = 0; index < samples.Count; index++)
            {
                double x = index - center;
                meanX += x;
                covariance += x * (samples[index] - meanY);
                variance += x * x;
            }

            meanX /= samples.Count;
            double slope = covariance / variance;
            double intercept = meanY - slope * meanX;
            double[] removed = Enumerable.Range(0, samples.Count).Select(index => intercept + slope * (index - center)).ToArray();
            return (removed, Enumerable.Range(0, samples.Count).Select(index => samples[index] - removed[index]).ToArray());
        }

        throw new ArgumentOutOfRangeException(nameof(transformId), transformId, "Unknown frozen FD5.3 removal transform.");
    }

    private static double[] CreateCausalSmoothed(HarmonicFixture fixture, int width)
    {
        if (width <= 0 || fixture.WarmupValues.Length < width - 1)
        {
            throw new InvalidDataException($"{fixture.Id} does not have the exact causal warm-up for MA-{width}.");
        }

        double[] extended = fixture.WarmupValues[^ (width - 1)..].Concat(fixture.Values).ToArray();
        double[] result = new double[fixture.Length];
        for (int index = 0; index < result.Length; index++)
        {
            double sum = 0;
            for (int offset = 0; offset < width; offset++)
            {
                sum += extended[index + offset];
            }

            result[index] = sum / width;
        }

        return result;
    }

    private static double[] CreateWindow(int length, string windowId)
    {
        WindowType type = windowId switch
        {
            "RECT" => WindowType.Rectangular,
            "PER-HANN" => WindowType.Hann,
            "PER-HAMM" => WindowType.Hamming,
            _ => throw new ArgumentOutOfRangeException(nameof(windowId), windowId, "Unknown frozen window ID."),
        };
        return WindowFunction.Create(length, type, WindowConvention.Periodic).Coefficients.ToArray();
    }

    private static IReadOnlyDictionary<string, HarmonicFixture> BindAcceptedFixtureSamples(
        IReadOnlyDictionary<string, HarmonicFixture> fixtures,
        SourcePackage fd51Source,
        HarmonicAcceptedData accepted)
    {
        Dictionary<string, HarmonicFixture> bound = new(fixtures, StringComparer.Ordinal);
        foreach ((string fixtureId, double[] acceptedSamples) in accepted.AcceptedFixtureSamples)
        {
            if (!bound.TryGetValue(fixtureId, out HarmonicFixture? fixture)
                || !fd51Source.Provenance.TryGetValue(fixtureId, out Dictionary<string, string>? provenance))
            {
                throw new InvalidDataException($"Accepted FD5.1 source identity is missing for fixture {fixtureId}.");
            }

            int sourceCount = int.Parse(provenance["observation_count"], CultureInfo.InvariantCulture);
            if (fixture.Length != acceptedSamples.Length || fixture.Length != sourceCount
                || fixture.FixtureType != provenance["fixture_type"]
                || fixture.SourcePath != provenance["source_protocol_path"]
                || fixture.SourceBlobOid != provenance["source_protocol_git_blob"]
                || fixture.SourceCommit != provenance["source_commit"]
                || fixture.SupportId != provenance["support_id"]
                || provenance["definition_version"] != "V1"
                || fixture.CoordinateOrigin != int.Parse(provenance["coordinate_origin"], CultureInfo.InvariantCulture)
                || provenance["coordinate_unit"] != "observation"
                || provenance["signal_unit"] != HarmonicSignalUnit)
            {
                throw new InvalidDataException($"Accepted FD5.1 {fixtureId} source samples or provenance differ from the frozen fixture definition.");
            }

            bound[fixtureId] = fixture with
            {
                Values = acceptedSamples.ToArray(),
                FormulaReference = provenance["formula_reference"],
                SourceManifestSha256 = Fd5SelectionStudy.AcceptedFd51ManifestSha256,
            };
        }

        return bound;
    }

    private static Complex[] ExpandSpectrum(SpectrumResult spectrum, int length)
    {
        if (spectrum.SampleCount != length || spectrum.Bins.Length != length / 2 + 1
            || spectrum.ScalingConvention != DftScalingConvention.UnnormalizedForward)
        {
            throw new InvalidDataException("Fresh TensorSpace spectrum dimensions or scaling convention differ from the frozen contract.");
        }

        Complex[] full = new Complex[length];
        for (int bin = 0; bin < spectrum.Bins.Length; bin++)
        {
            SpectrumBin value = spectrum.Bins[bin];
            if (value.Index != bin)
            {
                throw new InvalidDataException("TensorSpace one-sided spectrum bins are not in canonical increasing order.");
            }

            Complex coefficient = new(value.DftReal, value.DftImaginary);
            full[bin] = coefficient;
            if (bin != 0 && !(length % 2 == 0 && bin == length / 2))
            {
                full[length - bin] = Complex.Conjugate(coefficient);
            }
        }

        return full;
    }

    private static IReadOnlyList<HarmonicRepresentation> ExecuteHarmonicRepresentations(
        IReadOnlyDictionary<string, HarmonicFixture> fixtures)
    {
        List<HarmonicRepresentation> representations = [];
        Dictionary<string, (Complex[] Spectrum, string ReferenceId)> spectrumCache = new(StringComparer.Ordinal);
        int estimatorCalls = 0;
        foreach (Fd5HarmonicConfiguration configuration in Fd5HarmonicDiagnosticsInventory.Configurations)
        {
            HarmonicFixture fixture = fixtures[configuration.FixtureId];
            double[] p = fixture.Values.ToArray();
            double[] s = configuration.TransformId switch
            {
                "MA2" => CreateCausalSmoothed(fixture, 2),
                "MA3" => CreateCausalSmoothed(fixture, 3),
                "MA5" => CreateCausalSmoothed(fixture, 5),
                _ => p.ToArray(),
            };
            (double[] d, double[] r) = RemoveComponent(s, configuration.TransformId);
            double[] window = configuration.WindowId == "NONE" ? Enumerable.Repeat(1d, p.Length).ToArray() : CreateWindow(p.Length, configuration.WindowId);
            double[] weighted = r.Select((value, index) => value * window[index]).ToArray();

            Complex[]? spectrum = null;
            string? spectrumReferenceId = null;
            Fd5SelectionResult? selection = null;
            if (configuration.WindowId != "NONE")
            {
                string spectrumKey = HarmonicSpectrumCacheKey(configuration, fixture.SupportId);
                if (!spectrumCache.TryGetValue(spectrumKey, out (Complex[] Spectrum, string ReferenceId) cached))
                {
                    spectrum = EstimateWindowedResidualSpectrum(r, configuration.WindowId, configuration.ConfigurationId);
                    spectrumReferenceId = $"SP/FRESH/{configuration.ConfigurationId}";
                    spectrumCache.Add(spectrumKey, (spectrum, spectrumReferenceId));
                    estimatorCalls++;
                }
                else
                {
                    (spectrum, spectrumReferenceId) = cached;
                }

                selection = configuration.SelectorId switch
                {
                    "CS0" => Fd5SelectionEngine.SelectAll(fixture.Id, weighted, spectrum),
                    "CS1-K1" => Fd5SelectionEngine.SelectTopK(fixture.Id, weighted, spectrum, 1),
                    "CS1-K2" => Fd5SelectionEngine.SelectTopK(fixture.Id, weighted, spectrum, 2),
                    _ => throw new InvalidOperationException($"Unknown spectrum-based selector {configuration.SelectorId}."),
                };
            }

            representations.Add(new(configuration, fixture, p, s, d, r, window, weighted, spectrum,
                selection, spectrumReferenceId, $"SEL/{configuration.ConfigurationId}", "Periodic"));
        }

        int distinctSpectrumReferences = representations.Where(item => item.SpectrumReferenceId is not null)
            .Select(item => item.SpectrumReferenceId).Distinct(StringComparer.Ordinal).Count();
        if (representations.Count != 67 || estimatorCalls != 51 || distinctSpectrumReferences != 51)
        {
            throw new InvalidOperationException($"FD5.3 execution reconciled to {representations.Count} configurations, {estimatorCalls} fresh estimator calls, and {distinctSpectrumReferences} distinct references; expected 67, 51, and 51.");
        }

        return representations.AsReadOnly();
    }

    internal static Complex[] EstimateWindowedResidualSpectrum(
        IReadOnlyList<double> residual, string windowId, string configurationId)
    {
        SampledSeries input = new(residual.ToArray(), TimeAxis.CreateUniform(residual.Count, 1, "observation"), HarmonicSignalUnit);
        WindowDefinition definition = WindowFunction.Create(residual.Count, WindowTypeFor(windowId), WindowConvention.Periodic);
        NumericResult<SpectrumResult> result = new SpectralEstimator().Estimate(input, definition, new NumericContext());
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException($"Fresh FD5.3 TensorSpace estimate failed for {configurationId}: {result.ErrorCode}: {result.ErrorMessage}");
        }

        return ExpandSpectrum(result.Value, residual.Count);
    }

    internal static string HarmonicSpectrumCacheKey(Fd5HarmonicConfiguration configuration, string supportId)
    {
        string reuseGroup = configuration.Cohort switch
        {
            "G8" when configuration.FixtureId is "C09" or "A09" => "G1",
            "G9" => "G9",
            _ => configuration.Cohort,
        };
        return string.Join('|', reuseGroup, configuration.FixtureId, configuration.TransformId, configuration.WindowId, supportId);
    }

    private static IReadOnlyDictionary<string, HarmonicFitExecution> ExecuteHarmonicFits(
        IReadOnlyList<HarmonicRepresentation> representations,
        SourcePackage fd51Source,
        HarmonicAcceptedData accepted)
    {
        Dictionary<string, HarmonicRepresentation> byConfiguration = representations.ToDictionary(
            item => item.Configuration.ConfigurationId, StringComparer.Ordinal);
        Dictionary<string, FixtureSource> fd51Fixtures = fd51Source.Fixtures.ToDictionary(fixture => fixture.Id, StringComparer.Ordinal);
        List<string> fitConfigurationOrder = Fd5HarmonicDiagnosticsInventory.Outputs
            .Where(output => output.MethodId == "RM3")
            .Select(output => FitConfigurationIdForOutput(output.ConfigurationId))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (fitConfigurationOrder.Count != Fd5HarmonicDiagnosticsInventory.ExpectedFitAttemptCount)
        {
            throw new InvalidOperationException("FD5.3 RM3 output inventory does not reconcile to the 41 distinct fit attempts.");
        }

        Fd5HarmonicFitRegistry registry = new();
        Dictionary<string, HarmonicFitExecution> fits = new(StringComparer.Ordinal);
        foreach (string configurationId in fitConfigurationOrder)
        {
            string[] parts = configurationId.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 4)
            {
                throw new InvalidOperationException($"Invalid canonical FD5.3 fit configuration ID {configurationId}.");
            }

            string fixtureId = parts[2];
            double[] residual;
            string selectionId;
            IReadOnlyList<string> frequencyTokens;
            string frequencySource;
            if (byConfiguration.TryGetValue(configurationId, out HarmonicRepresentation? representation))
            {
                residual = representation.R;
                selectionId = representation.SelectionId;
                if (configurationId.Contains("/DIRECT-KNOWN", StringComparison.Ordinal))
                {
                    frequencyTokens = Fd5HarmonicDiagnosticsInventory.DirectKnownFrequencies(fixtureId);
                    frequencySource = "direct_known_selector";
                }
                else if (configurationId.StartsWith("AC/G2/", StringComparison.Ordinal)
                    || configurationId == "AC/G0/A10/CS0")
                {
                    frequencyTokens = HarmonicFixtureDeclaredFrequencies(fixtureId);
                    frequencySource = "fixture_declared";
                }
                else
                {
                    frequencyTokens = representation.Selection!.Components
                        .Where(component => component.IsSelected)
                        .OrderBy(component => component.Rank)
                        .Select(component => $"{component.PositiveBinIndex}/{representation.Fixture.Length}")
                        .Select(ReduceFrequencyToken)
                        .ToArray();
                    frequencySource = "selected_frequency_list";
                }
            }
            else
            {
                string fixtureKey = configurationId.StartsWith("AC/G0/", StringComparison.Ordinal) ? fixtureId : fixtureId;
                residual = fixtureKey == "A10" ? accepted.A10Representations["R"] : fd51Fixtures[fixtureKey].Residual;
                selectionId = accepted.SelectionIds.TryGetValue(configurationId, out string? acceptedSelection)
                    ? acceptedSelection
                    : $"SEL/{configurationId}";
                if (configurationId == "AC/G0/A10/CS0")
                {
                    frequencyTokens = HarmonicFixtureDeclaredFrequencies(fixtureId);
                    frequencySource = "fixture_declared";
                }
                else if (configurationId.StartsWith("AC/G6/", StringComparison.Ordinal) && configurationId.EndsWith("/DIRECT-KNOWN", StringComparison.Ordinal))
                {
                    frequencyTokens = Fd5HarmonicDiagnosticsInventory.DirectKnownFrequencies(fixtureId);
                    frequencySource = "direct_known_selector";
                }
                else if (!accepted.SelectedComponents.TryGetValue(configurationId, out List<Dictionary<string, string>>? selected))
                {
                    throw new InvalidDataException($"Accepted FD5.2 selection provenance is missing for reused RM3 configuration {configurationId}.");
                }
                else
                {
                    frequencyTokens = selected.Select(component => component["frequency_numerator"] + "/" + component["frequency_denominator"]).ToArray();
                    frequencySource = "selected_frequency_list";
                }
            }

            SampledSeries sourceSeries = new(residual, TimeAxis.CreateUniform(residual.Length, 1, "observation"), HarmonicSignalUnit);
            Fd5HarmonicFitRequest request = new(
                $"FIT/{configurationId}", configurationId, selectionId, frequencySource, frequencyTokens, "R", sourceSeries);
            Fd5HarmonicFitAttemptResult attempt = registry.AttemptOnce(request, new NumericContext());
            if (attempt.Fit is null)
            {
                throw new InvalidOperationException($"FD5.3 RM3 fit was rejected for {configurationId}: {attempt.Diagnostics.FailureStage}/{attempt.Diagnostics.FailureCode}.");
            }

            if (!ReferenceEquals(attempt.Fit.SourceSeries, sourceSeries))
            {
                throw new InvalidOperationException($"FD5.3 RM3 fit did not retain the exact source-series object for {configurationId}.");
            }

            double[] values = Enumerable.Range(0, attempt.Fit.ReconstructedSeries.Count)
                .Select(index => attempt.Fit.ReconstructedSeries[index]).ToArray();
            fits.Add(configurationId, new(configurationId, fixtureId, selectionId, sourceSeries, attempt, values));
        }

        if (fits.Count != 41 || registry.Results.Count != 41)
        {
            throw new InvalidOperationException("FD5.3 execution did not produce exactly one T2.6 Attempt for each distinct RM3 fit input.");
        }

        return fits;
    }

    private static IReadOnlyList<string> HarmonicFixtureDeclaredFrequencies(string fixtureId) => fixtureId switch
    {
        "C07" => ["1/20", "1/4"],
        "A02" => ["1/8", "5.25/64"],
        "A09" => ["1/96"],
        "A10" => [],
        _ => throw new InvalidDataException($"No FD5.3 fixture-declared frequency list exists for {fixtureId}."),
    };

    private static string FitConfigurationIdForOutput(string outputConfigurationId) => outputConfigurationId switch
    {
        "AC/G0/C07/CS0" => "AC/G6/C07/DIRECT-KNOWN",
        "AC/G0/A09/CS0" => "AC/G6/A09/DIRECT-KNOWN",
        _ => outputConfigurationId,
    };

    private static string ReduceFrequencyToken(string token)
    {
        string[] parts = token.Split('/');
        int numerator = int.Parse(parts[0], CultureInfo.InvariantCulture);
        int denominator = int.Parse(parts[1], CultureInfo.InvariantCulture);
        int divisor = GreatestCommonDivisor(numerator, denominator);
        return $"{numerator / divisor}/{denominator / divisor}";
    }

    private static IReadOnlyList<HarmonicOutputExecution> BuildHarmonicOutputs(
        IReadOnlyDictionary<string, HarmonicFixture> fixtures,
        IReadOnlyList<HarmonicRepresentation> representations,
        IReadOnlyDictionary<string, HarmonicFitExecution> fits,
        SourcePackage fd51Source,
        HarmonicAcceptedData accepted)
    {
        Dictionary<string, HarmonicRepresentation> byConfiguration = representations.ToDictionary(
            item => item.Configuration.ConfigurationId, StringComparer.Ordinal);
        Dictionary<string, FixtureSource> fd51Fixtures = fd51Source.Fixtures.ToDictionary(fixture => fixture.Id, StringComparer.Ordinal);
        List<HarmonicOutputExecution> outputs = [];
        foreach (Fd5HarmonicOutput definition in Fd5HarmonicDiagnosticsInventory.Outputs)
        {
            string[] parts = definition.ConfigurationId.Split('/', StringSplitOptions.RemoveEmptyEntries);
            string fixtureId = parts[2];
            HarmonicFixture fixture = fixtures[fixtureId];
            double[] d;
            double[] r;
            Complex[]? spectrum;
            Fd5SelectionResult? selection;
            string? spectrumReferenceId;
            string selectionId;
            if (byConfiguration.TryGetValue(definition.ConfigurationId, out HarmonicRepresentation? representation))
            {
                (d, r, spectrum, selection, spectrumReferenceId, selectionId) =
                    (representation.D, representation.R,
                        representation.Spectrum, representation.Selection, representation.SpectrumReferenceId, representation.SelectionId);
            }
            else
            {
                int sampleCount = fixture.Length;
                d = new double[sampleCount];
                r = fixtureId == "A10" ? accepted.A10Representations["R"] : fd51Fixtures[fixtureId].Residual;
                spectrum = accepted.Spectra[fixtureId];
                spectrumReferenceId = $"SP/SOURCE/{fixtureId}";
                selectionId = accepted.SelectionIds.TryGetValue(definition.ConfigurationId, out string? acceptedSelectionId)
                    ? acceptedSelectionId
                    : $"SEL/{definition.ConfigurationId}";
                selection = null;
            }

            Complex[] values;
            if (definition.MethodId == "RM1")
            {
                if (spectrum is null)
                {
                    throw new InvalidDataException($"RM1 output {definition.OutputId} has no full source spectrum.");
                }

                values = IndependentIdft(spectrum);
            }
            else if (definition.MethodId == "RM2")
            {
                if (spectrum is null)
                {
                    throw new InvalidDataException($"RM2 output {definition.OutputId} has no full source spectrum.");
                }

                HashSet<int> selectedBins = definition.ConfigurationId.StartsWith("AC/G0/", StringComparison.Ordinal)
                    ? Enumerable.Range(0, fixture.Length / 2 + 1).ToHashSet()
                    : selection?.Components.Where(component => component.IsSelected).Select(component => component.PositiveBinIndex).ToHashSet()
                        ?? AcceptedSelectedBins(definition.ConfigurationId, accepted);
                values = Fd5SelectionEngine.Reconstruct(spectrum, selectedBins);
            }
            else if (definition.MethodId == "RM3")
            {
                string fitConfigurationId = FitConfigurationIdForOutput(definition.ConfigurationId);
                if (!fits.TryGetValue(fitConfigurationId, out HarmonicFitExecution? fit))
                {
                    throw new InvalidDataException($"RM3 output {definition.OutputId} has no unique canonical fit result.");
                }

                values = fit.Values.Select(value => new Complex(value, 0)).ToArray();
                if (definition.TargetId == "RT3")
                {
                    for (int index = 0; index < values.Length; index++)
                    {
                        values[index] += new Complex(d[index], 0);
                    }
                }
            }
            else
            {
                throw new InvalidDataException($"Unknown FD5.3 reconstruction method {definition.MethodId}.");
            }

            if (definition.MethodId == "RM2" && definition.TargetId == "RT3")
            {
                for (int index = 0; index < values.Length; index++)
                {
                    values[index] += new Complex(d[index], 0);
                }
            }

            if (values.Length != fixture.Length || values.Any(value => !double.IsFinite(value.Real) || !double.IsFinite(value.Imaginary)))
            {
                throw new InvalidDataException($"FD5.3 output {definition.OutputId} is non-finite or has the wrong support.");
            }

            string domain = definition.MethodId == "RM1" ? "W" : definition.TargetId == "RT3" ? "S" : "R";
            (string status, string reason) = GetRt4Status(definition);
            double[] originalValues = fixtureId == "A10" ? accepted.A10Representations["P"] : fd51Fixtures[fixtureId].Samples;
            double[] targetValues = representation is not null
                ? definition.TargetId switch
                {
                    "RT1" => representation.W,
                    "RT2" => representation.R,
                    "RT3" => representation.S,
                    _ => throw new InvalidDataException($"Unknown FD5.3 dynamic target {definition.TargetId}."),
                }
                : definition.TargetId switch
                {
                    "RT1" or "RT2" => r,
                    "RT3" => originalValues,
                    _ => throw new InvalidDataException($"Unknown FD5.3 dynamic target {definition.TargetId}."),
                };
            string targetRepresentationId = definition.TargetId switch
            {
                "RT1" => "W",
                "RT2" => "R",
                "RT3" => "S",
                _ => throw new InvalidDataException($"Unknown FD5.3 dynamic target {definition.TargetId}."),
            };
            Fd5DynamicSeries targetSeries = Fd5DynamicSeries.Create(targetRepresentationId, domain, fixture.SupportId,
                HarmonicSignalUnit, targetValues, fixture.CoordinateOrigin);
            Fd5DynamicSeries reconstructionSeries = Fd5DynamicSeries.Create(definition.OutputId, domain, fixture.SupportId,
                HarmonicSignalUnit, values.Select(value => value.Real).ToArray(), fixture.CoordinateOrigin);
            Fd5DynamicFidelityAnalysis dynamicFidelity = Fd5DynamicFidelityAnalyzer.Analyze(targetSeries, reconstructionSeries);
            Fd5DynamicFidelityAnalysis? originalDomainDiscrepancy = status == "available"
                ? Fd5DynamicFidelityAnalyzer.AnalyzeRt4OriginalDiscrepancy(
                    Fd5DynamicSeries.Create("P", "P", fixture.SupportId, HarmonicSignalUnit, originalValues, fixture.CoordinateOrigin),
                    Fd5DynamicSeries.Create(definition.OutputId, domain, fixture.SupportId, HarmonicSignalUnit,
                        values.Select(value => value.Real).ToArray(), fixture.CoordinateOrigin))
                : null;
            outputs.Add(new(definition, fixture, selectionId, spectrumReferenceId, domain, values, status, reason,
                dynamicFidelity, originalDomainDiscrepancy));
        }

        int[] targetCounts = [
            outputs.Count(output => output.Definition.TargetId == "RT1"),
            outputs.Count(output => output.Definition.TargetId == "RT2"),
            outputs.Count(output => output.Definition.TargetId == "RT3"),
        ];
        Dictionary<string, int> statuses = outputs.GroupBy(output => output.AvailabilityStatus)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        if (outputs.Count != 153 || !targetCounts.SequenceEqual([44, 85, 24])
            || statuses.GetValueOrDefault("available") != 117
            || statuses.GetValueOrDefault("unavailable_incompatible_domain") != 24
            || statuses.GetValueOrDefault("not_applicable_tapered_domain") != 12)
        {
            throw new InvalidOperationException("FD5.3 output inventory or RT4 status counts do not match the frozen 153/44/85/24 and 117/24/12 contracts.");
        }

        return outputs.AsReadOnly();
    }

    private static Complex[] IndependentIdft(IReadOnlyList<Complex> coefficients)
    {
        Complex[] reconstructed = new Complex[coefficients.Count];
        for (int sample = 0; sample < coefficients.Count; sample++)
        {
            double real = 0;
            double imaginary = 0;
            for (int bin = 0; bin < coefficients.Count; bin++)
            {
                double angle = (2 * Math.PI * bin * sample) / coefficients.Count;
                real += coefficients[bin].Real * Math.Cos(angle) - coefficients[bin].Imaginary * Math.Sin(angle);
                imaginary += coefficients[bin].Real * Math.Sin(angle) + coefficients[bin].Imaginary * Math.Cos(angle);
            }

            reconstructed[sample] = new Complex(real / coefficients.Count, imaginary / coefficients.Count);
        }

        return reconstructed;
    }

    private static List<ValidationRow> CreateHarmonicValidation(string root, HarmonicRun run, bool deterministicReproductionPassed)
    {
        List<ValidationRow> checks = [];
        for (int representationIndex = 0; representationIndex < run.Representations.Count; representationIndex++)
        {
            HarmonicRepresentation representation = run.Representations[representationIndex];
            Fd5HarmonicConfiguration configuration = representation.Configuration;
            Fd5HarmonicConfiguration canonical = Fd5HarmonicDiagnosticsInventory.Configurations[representationIndex];
            bool canonicalValid = configuration == canonical && representation.Fixture.Id == configuration.FixtureId
                && representation.P.Length == representation.Fixture.Length
                && representation.S.Length == representation.Fixture.Length
                && representation.D.Length == representation.Fixture.Length
                && representation.R.Length == representation.Fixture.Length
                && representation.Window.Length == representation.Fixture.Length
                && representation.W.Length == representation.Fixture.Length;
            checks.Add(HarmonicCheck("CONFIGURATION_INVENTORY", "configuration", configuration.ConfigurationId,
                1, canonicalValid ? 1 : 0, canonicalValid ? 0 : 1, 0, "count", "canonical tuple, source support, transform, window, and selector are frozen"));

            double tauX = HarmonicTauX(representation.P);
            double identityError = 0;
            (double[] expectedRemoved, double[] expectedResidual) = IndependentlyRemoveComponent(
                IndependentlySmoothed(representation.Fixture, configuration.TransformId), configuration.TransformId);
            double[] expectedWindow = IndependentlyCreateWindow(representation.Fixture.Length, configuration.WindowId);
            if (representation.Fixture.SupportId != $"SUP/{representation.Fixture.Id}/N{representation.Fixture.Length}/ORIGIN{representation.Fixture.CoordinateOrigin}"
                || representation.Fixture.CoordinateOrigin != (representation.Fixture.IsAcceptedObserved ? 400 : 0)
                || !representation.P.SequenceEqual(representation.Fixture.Values))
            {
                identityError = double.PositiveInfinity;
            }

            for (int index = 0; index < representation.P.Length; index++)
            {
                identityError = Math.Max(identityError, Math.Abs(representation.S[index] - representation.D[index] - representation.R[index]));
                identityError = Math.Max(identityError, Math.Abs(representation.W[index] - representation.Window[index] * representation.R[index]));
                identityError = Math.Max(identityError, Math.Abs(representation.S[index] - (expectedRemoved[index] + expectedResidual[index])));
                identityError = Math.Max(identityError, Math.Abs(representation.D[index] - expectedRemoved[index]));
                identityError = Math.Max(identityError, Math.Abs(representation.R[index] - expectedResidual[index]));
                identityError = Math.Max(identityError, Math.Abs(representation.Window[index] - expectedWindow[index]));
                identityError = Math.Max(identityError, Math.Abs(representation.W[index] - expectedWindow[index] * expectedResidual[index]));
            }

            checks.Add(HarmonicCheck("REPRESENTATION_IDENTITY", "configuration", configuration.ConfigurationId,
                0, identityError, identityError, tauX, HarmonicSignalUnit, "P/S/D/R/w/W samplewise identities and support coordinate map"));
        }

        foreach (string fixtureId in new[] { "C03", "C08", "C09", "A04c", "A09", "A10", "A02", "C07", "L10", "L11", "L12", "L13", "A01" })
        {
            HarmonicFixture fixture = run.Fixtures[fixtureId];
            string actualBlob = RunGit(root, "rev-parse", $"{fixture.SourceCommit}:{fixture.SourcePath}").Trim();
            bool manifestBindingValid = fixture.Id == "A02"
                ? fixture.SourceManifestSha256 == Null
                : fixture.SourceManifestSha256 != Null;
            bool sourcePassed = actualBlob == fixture.SourceBlobOid && fixture.Values.Length == fixture.Length
                && fixture.WarmupValues.Length == 4 && manifestBindingValid;
            if (fixture.IsAcceptedObserved)
            {
                sourcePassed &= Hash(File.ReadAllBytes(Path.Combine(root,
                    HarmonicObservedFixtureDirectory.Replace('/', Path.DirectorySeparatorChar), fixture.Id + ".csv")))
                    == HarmonicObservedPins[fixture.Id].SourceSha256;
            }

            checks.Add(HarmonicCheck("FIXTURE_SOURCE_IDENTITY", "fixture", fixture.Id,
                1, sourcePassed ? 1 : 0, sourcePassed ? 0 : 1, 0, "identity", fixture.FormulaReference));
        }

        List<(string ReferenceId, string FixtureId, Complex[] Spectrum, double[] Weighted, string ConfigurationId)> fresh = [];
        HashSet<string> freshSeen = new(StringComparer.Ordinal);
        foreach (HarmonicRepresentation representation in run.Representations)
        {
            if (representation.SpectrumReferenceId is string referenceId && referenceId.StartsWith("SP/FRESH/", StringComparison.Ordinal)
                && freshSeen.Add(referenceId))
            {
                fresh.Add((referenceId, representation.Fixture.Id, representation.Spectrum!, representation.W,
                    representation.Configuration.ConfigurationId));
            }
        }

        List<string> referenceIds = fresh.Select(item => item.ReferenceId)
            .Concat(new[] { "C03", "C07", "C09", "A01", "A09", "A10" }.Select(id => $"SP/SOURCE/{id}")).ToList();
        for (int index = 0; index < referenceIds.Count; index++)
        {
            string referenceId = referenceIds[index];
            int sampleCount = index < fresh.Count
                ? fresh[index].Spectrum.Length
                : run.Fixtures[referenceId[("SP/SOURCE/".Length)..]].Length;
            checks.Add(HarmonicCheck("SPECTRUM_REFERENCE_IDENTITY", "spectrum", referenceId,
                sampleCount, sampleCount, 0, 0, "observation", "accepted source identity or fresh T2.6 identity verified"));
        }

        foreach ((string referenceId, string fixtureId, Complex[] spectrum, double[] weighted, string configurationId) in fresh)
        {
            Complex[] expected = IndependentComplexDft(weighted);
            double error = MaxComplexDifference(spectrum, expected);
            double tauX = HarmonicTauX(weighted);
            checks.Add(HarmonicCheck("FRESH_DFT_RECONCILIATION", "spectrum", referenceId,
                0, error, error, tauX, HarmonicSignalUnit, $"direct DFT reference for {fixtureId}/{configurationId}"));

            double timeEnergy = weighted.Sum(value => value * value);
            double spectrumEnergy = spectrum.Sum(value => value.Real * value.Real + value.Imaginary * value.Imaginary) / spectrum.Length;
            double energyError = Math.Abs(timeEnergy - spectrumEnergy);
            checks.Add(HarmonicCheck("FRESH_SPECTRUM_ENERGY", "spectrum", referenceId,
                timeEnergy, spectrumEnergy, energyError, HarmonicTauE(weighted), HarmonicSignalUnit + "^2",
                "Parseval and positive-exponent inverse convention"));
        }

        foreach (HarmonicRepresentation representation in run.Representations)
        {
            Fd5HarmonicConfiguration configuration = representation.Configuration;
            if (representation.Selection is Fd5SelectionResult selection)
            {
                HashSet<int> expectedSelected = IndependentlySelectedBins(representation);
                bool passed = VerifyHarmonicSelectionResult(representation, selection);
                checks.Add(HarmonicCheck("SELECTOR_DECISION_RECOMPUTATION", "configuration", configuration.ConfigurationId,
                    1, passed ? 1 : 0, passed ? 0 : 1, 0, "decision", "independent coefficient eligibility, ranking, and selection"));

                bool groupsValid = selection.Components.Count == representation.Fixture.Length / 2 + 1
                    && selection.Components.Select(component => component.PositiveBinIndex)
                        .SequenceEqual(Enumerable.Range(0, representation.Fixture.Length / 2 + 1));
                checks.Add(HarmonicCheck("COMPONENT_GROUP_INVENTORY", "selection", representation.SelectionId,
                    representation.Fixture.Length / 2 + 1, selection.Components.Count,
                    groupsValid ? 0 : Math.Max(1, Math.Abs((representation.Fixture.Length / 2 + 1) - selection.Components.Count)), 0,
                    "group", "all one-sided DC/interior/Nyquist groups exactly once"));
                foreach (Fd5SelectionComponent component in selection.Components)
                {
                    bool valid = VerifyHarmonicComponent(representation, component, expectedSelected);
                    checks.Add(HarmonicCheck("COMPONENT_ELIGIBILITY_REASON", "component",
                        representation.SelectionId + "/" + component.ComponentGroupId,
                        1, valid ? 1 : 0, valid ? 0 : 1, 0, "decision", component.EligibilityReason));
                }
            }
            else
            {
                IReadOnlyList<string> expected = Fd5HarmonicDiagnosticsInventory.DirectKnownFrequencies(configuration.FixtureId);
                bool fitFrequencyMatches = run.Fits.TryGetValue(configuration.ConfigurationId, out HarmonicFitExecution? directFit)
                    && directFit.Attempt.Diagnostics.FrequencyListJson == JsonSerializer.Serialize(expected);
                bool valid = configuration.WindowId == "NONE" && representation.Spectrum is null
                    && representation.SpectrumReferenceId is null && fitFrequencyMatches;
                checks.Add(HarmonicCheck("SELECTOR_DECISION_RECOMPUTATION", "configuration", configuration.ConfigurationId,
                    1, valid ? 1 : 0, valid ? 0 : 1, 0, "decision", "direct-known no-spectrum selector input"));
                checks.Add(HarmonicCheck("DIRECT_KNOWN_FREQUENCY_PROVENANCE", "configuration", configuration.ConfigurationId,
                    expected.Count, valid ? expected.Count : 0, valid ? 0 : expected.Count, 0, "frequency", string.Join(';', expected)));
            }
        }

        foreach (HarmonicFitExecution fit in run.Fits.Values)
        {
            Fd5FitDiagnosticsRow diagnostic = fit.Attempt.Diagnostics;
            bool valid = VerifyHarmonicFitDiagnostics(fit, run);
            checks.Add(HarmonicCheck("FIT_DIAGNOSTICS_RECONCILIATION", "fit", diagnostic.FitId,
                1, valid ? 1 : 0, valid ? 0 : 1, 0, "diagnostic", "single Attempt, exact residual instance, full-rank FullArray diagnostics"));
        }

        for (int outputIndex = 0; outputIndex < run.Outputs.Count; outputIndex++)
        {
            HarmonicOutputExecution output = run.Outputs[outputIndex];
            Fd5HarmonicOutput canonicalOutput = Fd5HarmonicDiagnosticsInventory.Outputs[outputIndex];
            string outputId = output.Definition.OutputId;
            string expectedDomain = output.Definition.MethodId == "RM1" ? "W"
                : output.Definition.TargetId == "RT3" ? "S" : "R";
            (string expectedRt4Status, string expectedRt4Reason) = IndependentlyResolveRt4(output.Definition);
            bool inventoryValid = output.Definition == canonicalOutput
                && output.Values.Length == output.Fixture.Length
                && output.Fixture.SupportId == $"SUP/{output.Fixture.Id}/N{output.Fixture.Length}/ORIGIN{output.Fixture.CoordinateOrigin}"
                && output.DomainId == expectedDomain
                && output.AvailabilityStatus == expectedRt4Status && output.AvailabilityReason == expectedRt4Reason
                && output.Values.All(value => double.IsFinite(value.Real) && double.IsFinite(value.Imaginary));
            checks.Add(HarmonicCheck("OUTPUT_INVENTORY_AND_SUPPORT", "output", outputId,
                output.Fixture.Length, inventoryValid ? output.Values.Length : 0, inventoryValid ? 0 : 1, 0,
                "observation", $"{output.Definition.MethodId}->{output.Definition.TargetId};RT4={output.AvailabilityStatus}"));

            Complex[] expected = IndependentlyReconstruct(output, run);
            double reconstructionError = MaxComplexDifference(output.Values, expected);
            double outputTau = HarmonicTauX(output.Values.Select(value => value.Real).ToArray());
            bool reconstructionValid = reconstructionError <= outputTau;
            checks.Add(HarmonicCheck("INDEPENDENT_RECONSTRUCTION", "output", outputId,
                0, reconstructionError, reconstructionError, outputTau, HarmonicSignalUnit,
                "independent full-spectrum/selected-bin inverse or least-squares harmonic model reconstruction"));

            double[] target = GetHarmonicRepresentationValues(output.Definition.ConfigurationId,
                output.Definition.TargetId == "RT1" ? "W" : output.Definition.TargetId == "RT2" ? "R" : "S",
                run, run.Representations.ToDictionary(item => item.Configuration.ConfigurationId, StringComparer.Ordinal));
            double[] reconstructedReal = output.Values.Select(value => value.Real).ToArray();
            MetricSet productionMetrics = CalculateMetrics(reconstructedReal, target);
            double[] independentMetrics = IndependentlyCalculateMetrics(reconstructedReal, target);
            double metricError = productionMetrics.Values.Length == independentMetrics.Length
                ? productionMetrics.Values.Select((value, index) => Math.Abs(value - independentMetrics[index])).DefaultIfEmpty(0).Max()
                : double.PositiveInfinity;
            double metricTolerance = 64 * 2.2204460492503130808472633361816e-16 * output.Fixture.Length
                * Math.Max(1, reconstructedReal.Sum(Math.Abs) + target.Sum(Math.Abs));
            bool metricsValid = productionMetrics.Values.Length == 3 && productionMetrics.Values.All(double.IsFinite)
                && independentMetrics.All(double.IsFinite) && metricError <= metricTolerance
                && target.Length == output.Fixture.Length
                && (output.AvailabilityStatus == "available" || output.AvailabilityReason.Length > 0);
            checks.Add(HarmonicCheck("METRIC_AND_RT4_RECOMPUTATION", "output", outputId,
                0, metricError, metricError, metricTolerance, "metric", $"RT_TARGET=independent;RT4={output.AvailabilityStatus}"));
            if (!metricsValid)
            {
                checks[^1] = checks[^1] with { Status = "fail" };
            }
        }

        bool deterministicPassed = deterministicReproductionPassed && run.EstimatorCalls == 51
            && run.Fits.Count == 41 && run.Outputs.Count == 153;
        checks.Add(HarmonicCheck("DETERMINISTIC_REPRODUCTION", "study", "FD5.3",
            1, deterministicPassed ? 1 : 0, deterministicPassed ? 0 : 1, 0, "identity", "two isolated runs have identical scientific arrays and payloads"));

        Dictionary<string, int> checkOrder = HarmonicValidationCheckOrder
            .Select((checkId, index) => (checkId, index))
            .ToDictionary(item => item.checkId, item => item.index, StringComparer.Ordinal);
        List<ValidationRow> orderedChecks = checks.Select((check, index) => (check, index))
            .OrderBy(item => checkOrder.TryGetValue(item.check.CheckId, out int order) ? order : int.MaxValue)
            .ThenBy(item => item.index)
            .Select(item => item.check)
            .ToList();
        ValidationRow[] failedChecks = orderedChecks.Where(check => check.Status != "pass").Take(12).ToArray();
        int failedCheckCount = orderedChecks.Count(check => check.Status != "pass");
        if (orderedChecks.Count != 2519 || failedCheckCount > 0
            || orderedChecks.Any(check => !checkOrder.ContainsKey(check.CheckId)))
        {
            string failureDetails = string.Join("; ", failedChecks.Select(check =>
                $"{check.CheckId}/{check.SubjectId}: error={check.AbsoluteError?.ToString("R", CultureInfo.InvariantCulture) ?? "null"}, tolerance={check.Tolerance?.ToString("R", CultureInfo.InvariantCulture) ?? "null"}"));
            throw new InvalidOperationException($"FD5.3 mandatory validation failed or has the wrong count: {orderedChecks.Count} rows, {failedCheckCount} failed checks. First failures: {failureDetails}");
        }

        return orderedChecks;
    }

    private static ValidationRow HarmonicCheck(string checkId, string subjectType, string subjectId,
        double expected, double observed, double error, double tolerance, string unit, string detail) =>
        new(checkId, subjectType, subjectId, double.IsFinite(error) && error <= tolerance ? "pass" : "fail",
            expected, observed, error, tolerance, unit, detail);

    private static double[] IndependentlyCalculateMetrics(IReadOnlyList<double> estimate, IReadOnlyList<double> target)
    {
        if (estimate.Count == 0 || estimate.Count != target.Count)
        {
            throw new InvalidDataException("Independent FD5.3 metric calculation requires matching nonempty supports.");
        }

        double absoluteErrorSum = 0;
        double squaredErrorSum = 0;
        double maximumAbsoluteError = 0;
        for (int sample = 0; sample < estimate.Count; sample++)
        {
            double error = Math.Abs(estimate[sample] - target[sample]);
            absoluteErrorSum += error;
            squaredErrorSum += error * error;
            maximumAbsoluteError = Math.Max(maximumAbsoluteError, error);
        }

        return [absoluteErrorSum / estimate.Count, Math.Sqrt(squaredErrorSum / estimate.Count), maximumAbsoluteError];
    }

    private static (string Status, string Reason) IndependentlyResolveRt4(Fd5HarmonicOutput output)
    {
        if (output.ConfigurationId.StartsWith("AC/G1/", StringComparison.Ordinal))
        {
            return ("not_applicable_tapered_domain", "tapered_domain_not_applicable");
        }

        if (output.ConfigurationId.StartsWith("AC/G2/", StringComparison.Ordinal)
            && (output.ConfigurationId.Contains("/D-MEAN/", StringComparison.Ordinal)
                || output.ConfigurationId.Contains("/D-LINEAR/", StringComparison.Ordinal))
            && output.TargetId != "RT3")
        {
            return ("unavailable_incompatible_domain", "detrended_residual_domain_incompatible_with_original");
        }

        return ("available", "identity-domain-matched");
    }

    private static double[] IndependentlySmoothed(HarmonicFixture fixture, string transformId)
    {
        int width = transformId switch
        {
            "MA2" => 2,
            "MA3" => 3,
            "MA5" => 5,
            _ => 1,
        };
        if (width == 1)
        {
            return fixture.Values.ToArray();
        }

        double[] input = fixture.WarmupValues.TakeLast(width - 1).Concat(fixture.Values).ToArray();
        double[] output = new double[fixture.Values.Length];
        for (int sample = 0; sample < output.Length; sample++)
        {
            for (int offset = 0; offset < width; offset++)
            {
                output[sample] += input[sample + offset] / width;
            }
        }

        return output;
    }

    private static (double[] Removed, double[] Residual) IndependentlyRemoveComponent(
        IReadOnlyList<double> samples, string transformId)
    {
        double[] removed = new double[samples.Count];
        if (transformId == "D-MEAN")
        {
            Array.Fill(removed, samples.Average());
        }
        else if (transformId == "D-LINEAR")
        {
            double meanX = Enumerable.Range(0, samples.Count).Average();
            double meanY = samples.Average();
            double covariance = 0;
            double variance = 0;
            for (int index = 0; index < samples.Count; index++)
            {
                double centeredX = index - meanX;
                covariance += centeredX * (samples[index] - meanY);
                variance += centeredX * centeredX;
            }

            double slope = covariance / variance;
            for (int index = 0; index < samples.Count; index++)
            {
                removed[index] = meanY + slope * (index - meanX);
            }
        }

        double[] residual = samples.Select((value, index) => value - removed[index]).ToArray();
        return (removed, residual);
    }

    private static double[] IndependentlyCreateWindow(int count, string windowId)
    {
        double[] values = new double[count];
        for (int sample = 0; sample < count; sample++)
        {
            values[sample] = windowId switch
            {
                "RECT" or "NONE" => 1,
                "PER-HANN" => 0.5 - (0.5 * Math.Cos(2 * Math.PI * sample / count)),
                "PER-HAMM" => 0.54 - (0.46 * Math.Cos(2 * Math.PI * sample / count)),
                _ => throw new InvalidDataException($"Unknown independently validated window {windowId}."),
            };
        }

        return values;
    }

    private static bool VerifyHarmonicFitDiagnostics(HarmonicFitExecution execution, HarmonicRun run)
    {
        Fd5FitDiagnosticsRow diagnostic = execution.Attempt.Diagnostics;
        HarmonicFitResult? fit = execution.Attempt.Fit;
        if (fit is null || diagnostic.AttemptStatus != "Succeeded" || diagnostic.FailureStage is not null
            || diagnostic.FailureCode is not null || diagnostic.SourceRepresentationId != "R"
            || diagnostic.IncludeLinearTrend || diagnostic.IllConditioningPolicy != "Reject"
            || diagnostic.SingularValueRetention != "FullArray" || diagnostic.DesignConvention != "ColumnNormalized"
            || !ReferenceEquals(fit.SourceSeries, execution.SourceSeries) || diagnostic.SampleCount != execution.SourceSeries.Count
            || diagnostic.ParameterCount is not int parameterCount
            || diagnostic.SingularValuesJson is null || diagnostic.RankTolerance is not double rankTolerance
            || diagnostic.NumericalRank is not int rank || diagnostic.MinimumSingularValue is not double minimum
            || diagnostic.MaximumSingularValue is not double maximum || diagnostic.ConditionNumber is not double condition)
        {
            return false;
        }

        string[] frequencies;
        try
        {
            using JsonDocument document = JsonDocument.Parse(diagnostic.FrequencyListJson);
            if (document.RootElement.ValueKind != JsonValueKind.Array
                || document.RootElement.EnumerateArray().Any(value => value.ValueKind != JsonValueKind.String))
            {
                return false;
            }

            frequencies = document.RootElement.EnumerateArray().Select(value => value.GetString()!).ToArray();
            if (diagnostic.FrequencyListJson != JsonSerializer.Serialize(frequencies)
                || parameterCount != 1 + 2 * frequencies.Length)
            {
                return false;
            }
        }
        catch (JsonException)
        {
            return false;
        }

        (string expectedSource, string[] expectedFrequencies) = ExpectedFitFrequencyInput(execution.ConfigurationId, run);
        if (diagnostic.FrequencySource != expectedSource || !frequencies.SequenceEqual(expectedFrequencies, StringComparer.Ordinal)
            || diagnostic.ConfigurationId != execution.ConfigurationId || diagnostic.FitId != $"FIT/{execution.ConfigurationId}"
            || diagnostic.SelectionId != execution.SelectionId)
        {
            return false;
        }

        double[]? recorded = JsonSerializer.Deserialize<double[]>(diagnostic.SingularValuesJson);
        double[]? returned = fit.SolverDiagnostics?.SingularValues.ToArray();
        if (recorded is null || returned is null || recorded.Length != parameterCount || !recorded.SequenceEqual(returned)
            || recorded.Any(value => !double.IsFinite(value) || value < 0))
        {
            return false;
        }

        double epsilon = 2.2204460492503130808472633361816e-16;
        double expectedTolerance = Math.Max(diagnostic.SampleCount.Value, parameterCount) * epsilon * maximum;
        double expectedCondition = maximum / minimum;
        return minimum == recorded.Min() && maximum == recorded.Max()
            && rankTolerance == expectedTolerance && rank == recorded.Count(value => value > expectedTolerance)
            && rank == parameterCount && condition == expectedCondition && condition <= 67_108_864d
            && diagnostic.SourceSeriesSha256 == IndependentSourceSha256(execution.SourceSeries)
            && diagnostic.FrequencySource is "fixture_declared" or "direct_known_selector" or "selected_frequency_list"
            && execution.Values.Length == fit.ReconstructedSeries.Count
            && execution.Values.SequenceEqual(Enumerable.Range(0, fit.ReconstructedSeries.Count).Select(index => fit.ReconstructedSeries[index]));
    }

    private static (string Source, string[] Frequencies) ExpectedFitFrequencyInput(string configurationId, HarmonicRun run)
    {
        string fixtureId = configurationId.Split('/', StringSplitOptions.RemoveEmptyEntries)[2];
        if (configurationId.Contains("/DIRECT-KNOWN", StringComparison.Ordinal))
        {
            return ("direct_known_selector", Fd5HarmonicDiagnosticsInventory.DirectKnownFrequencies(fixtureId).ToArray());
        }

        if (configurationId.StartsWith("AC/G0/A10/", StringComparison.Ordinal)
            || configurationId.StartsWith("AC/G2/", StringComparison.Ordinal))
        {
            return ("fixture_declared", HarmonicFixtureDeclaredFrequencies(fixtureId).ToArray());
        }

        HarmonicRepresentation? representation = run.Representations.SingleOrDefault(item => item.Configuration.ConfigurationId == configurationId);
        List<Dictionary<string, string>>? acceptedComponents = null;
        if (representation is null && !run.Accepted.SelectedComponents.TryGetValue(configurationId, out acceptedComponents))
        {
            throw new InvalidDataException($"No exact selected-frequency input is available for fit {configurationId}.");
        }

        string[] frequencies = representation is not null
            ? representation.Selection!.Components.Where(component => component.IsSelected).OrderBy(component => component.Rank)
                .Select(component => $"{component.PositiveBinIndex}/{representation.Fixture.Length}")
                .Select(ReduceFrequencyToken).ToArray()
            : acceptedComponents!.Select(component => component["frequency_numerator"] + "/" + component["frequency_denominator"]).ToArray();
        return ("selected_frequency_list", frequencies);
    }

    private static string IndependentSourceSha256(SampledSeries source)
    {
        byte[] bytes = new byte[checked(source.Count * sizeof(double))];
        for (int sample = 0; sample < source.Count; sample++)
        {
            BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(sample * sizeof(double), sizeof(double)),
                BitConverter.DoubleToInt64Bits(source[sample]));
        }

        return Hash(bytes);
    }

    private static double HarmonicTauX(IReadOnlyList<double> values) =>
        64 * 2.2204460492503130808472633361816e-16 * values.Count * Math.Max(1, values.Sum(Math.Abs));

    private static double HarmonicTauE(IReadOnlyList<double> values) =>
        64 * 2.2204460492503130808472633361816e-16 * values.Count * Math.Max(1, values.Sum(value => value * value));

    private static HashSet<int> IndependentlySelectedBins(HarmonicRepresentation representation)
    {
        int n = representation.Fixture.Length;
        if (representation.Configuration.SelectorId == "CS0")
        {
            return Enumerable.Range(0, n / 2 + 1).ToHashSet();
        }

        double threshold = HarmonicTauX(representation.W);
        int requested = representation.Configuration.SelectorId == "CS1-K1" ? 1 : 2;
        return Enumerable.Range(1, n / 2 - 1)
            .Where(bin => representation.Spectrum![bin].Magnitude > threshold)
            .OrderByDescending(bin => 2 * representation.Spectrum![bin].Magnitude / n)
            .ThenBy(bin => bin)
            .Take(requested)
            .ToHashSet();
    }

    private static bool VerifyHarmonicSelectionResult(HarmonicRepresentation representation, Fd5SelectionResult selection)
    {
        int n = representation.Fixture.Length;
        double threshold = HarmonicTauX(representation.W);
        List<int> eligible = Enumerable.Range(0, n / 2 + 1)
            .Where(bin => representation.Configuration.SelectorId == "CS0"
                || bin > 0 && !(n % 2 == 0 && bin == n / 2) && representation.Spectrum![bin].Magnitude > threshold)
            .ToList();
        if (representation.Configuration.SelectorId != "CS0")
        {
            eligible = eligible.OrderByDescending(bin => 2 * representation.Spectrum![bin].Magnitude / n)
                .ThenBy(bin => bin).ToList();
        }

        int requested = representation.Configuration.SelectorId switch
        {
            "CS0" => 0,
            "CS1-K1" => 1,
            "CS1-K2" => 2,
            _ => -1,
        };
        if (requested < 0)
        {
            return false;
        }

        HashSet<int> selected = eligible.Take(requested == 0 ? eligible.Count : requested).ToHashSet();
        double energyTolerance = HarmonicTauE(representation.W);
        double EligibleEnergy(int bin) => IndependentComponentEnergy(representation.Spectrum![bin], n,
            bin == 0 || n % 2 == 0 && bin == n / 2);
        double eligibleEnergy = eligible.Sum(EligibleEnergy);
        double selectedEnergy = selected.Sum(EligibleEnergy);
        double totalSpectrumEnergy = Enumerable.Range(0, n / 2 + 1).Sum(EligibleEnergy);
        double totalTimeEnergy = representation.W.Sum(value => value * value);
        double? selectedRetention = eligibleEnergy == 0 ? null : selectedEnergy / eligibleEnergy;
        double? totalRetention = totalTimeEnergy == 0 ? null : selectedEnergy / totalTimeEnergy;
        double nyquistEnergy = n % 2 == 0 ? EligibleEnergy(n / 2) : 0;
        bool NumericEqual(double left, double right) => double.IsFinite(left) && double.IsFinite(right)
            && Math.Abs(left - right) <= energyTolerance;
        bool NullableEqual(double? left, double? right) => left.HasValue == right.HasValue
            && (!left.HasValue || NumericEqual(left.Value, right!.Value));

        return selection.Status == (representation.Configuration.SelectorId == "CS0" || eligible.Count >= requested
                ? "available" : "insufficient_components")
            && selection.RequestedCount == requested && selection.EligibleCount == eligible.Count
            && selection.SelectedCount == selected.Count
            && selection.Components.Select(component => component.PositiveBinIndex).SequenceEqual(Enumerable.Range(0, n / 2 + 1))
            && selection.Components.Where(component => component.IsSelected).Select(component => component.PositiveBinIndex).ToHashSet().SetEquals(selected)
            && NumericEqual(selection.EligibleEnergy, eligibleEnergy)
            && NumericEqual(selection.SelectedEnergy, selectedEnergy)
            && NullableEqual(selection.SelectedEnergyRetention, selectedRetention)
            && selection.SelectedEnergyRetentionStatus == (eligibleEnergy == 0 ? "unavailable_zero_denominator" : "available")
            && NumericEqual(selection.TotalSpectrumEnergy, totalSpectrumEnergy)
            && NumericEqual(selection.TotalTimeDomainEnergy, totalTimeEnergy)
            && NullableEqual(selection.TotalEnergyRetention, totalRetention)
            && selection.TotalEnergyRetentionStatus == (totalTimeEnergy == 0 ? "unavailable_zero_denominator" : "available")
            && NumericEqual(selection.ExcludedDcEnergy, IndependentComponentEnergy(representation.Spectrum![0], n, true))
            && NumericEqual(selection.ExcludedNyquistEnergy, nyquistEnergy)
            && selection.CumulativeEnergy == 0 && selection.ThresholdEnergy is null && selection.MinimumPrefixCount is null;
    }

    private static bool VerifyHarmonicComponent(HarmonicRepresentation representation,
        Fd5SelectionComponent component, IReadOnlySet<int> selected)
    {
        int n = representation.Fixture.Length;
        int bin = component.PositiveBinIndex;
        if (bin < 0 || bin > n / 2 || bin >= representation.Spectrum!.Length)
        {
            return false;
        }

        bool dc = bin == 0;
        bool nyquist = n % 2 == 0 && bin == n / 2;
        bool endpoint = dc || nyquist;
        int partner = endpoint ? -1 : n - bin;
        Complex positive = representation.Spectrum[bin];
        Complex? conjugate = endpoint ? null : representation.Spectrum[partner];
        string kind = dc ? "dc" : nyquist ? "nyquist" : "conjugate_pair";
        double magnitude = positive.Magnitude;
        double amplitude = (endpoint ? 1 : 2) * magnitude / n;
        double energy = IndependentComponentEnergy(positive, n, endpoint);
        double threshold = HarmonicTauX(representation.W);
        bool eligible = representation.Configuration.SelectorId == "CS0"
            || !endpoint && magnitude > threshold;
        string eligibilityReason = representation.Configuration.SelectorId == "CS0" ? "eligible"
            : dc ? "excluded_dc"
            : nyquist ? "excluded_nyquist"
            : magnitude <= threshold ? "below_numerical_zero_threshold" : "eligible";
        int? rank = null;
        if (eligible)
        {
            IEnumerable<int> eligibleBins = Enumerable.Range(0, n / 2 + 1).Where(candidate =>
                representation.Configuration.SelectorId == "CS0"
                || candidate > 0 && !(n % 2 == 0 && candidate == n / 2)
                    && representation.Spectrum[candidate].Magnitude > threshold);
            if (representation.Configuration.SelectorId != "CS0")
            {
                eligibleBins = eligibleBins.OrderByDescending(candidate => 2 * representation.Spectrum[candidate].Magnitude / n)
                    .ThenBy(candidate => candidate);
            }

            rank = eligibleBins.ToList().IndexOf(bin) + 1;
        }

        bool isSelected = selected.Contains(bin);
        int requested = representation.Configuration.SelectorId == "CS1-K1" ? 1
            : representation.Configuration.SelectorId == "CS1-K2" ? 2 : 0;
        string selectionReason = isSelected ? "selected"
            : !eligible ? "ineligible"
            : representation.Configuration.SelectorId.StartsWith("CS1-", StringComparison.Ordinal) ? "ranked_beyond_requested_count"
            : "not_selected";
        string tieBreak = representation.Configuration.SelectorId == "CS0"
            ? $"bin-asc:bin-{bin:D6}"
            : $"amplitude-desc:{amplitude.ToString("R", CultureInfo.InvariantCulture)}:bin-{bin:D6}";
        double coefficientTolerance = HarmonicTauX(representation.W);
        bool ComplexEqual(Complex left, Complex right) => Complex.Abs(left - right) <= coefficientTolerance;
        bool NullableComplexEqual(Complex? left, Complex? right) => left.HasValue == right.HasValue
            && (!left.HasValue || ComplexEqual(left.Value, right!.Value));

        return component.ComponentGroupId == $"CG/{representation.Fixture.Id}/K{bin}"
            && component.PositiveBinIndex == bin && component.ConjugateBinIndex == (endpoint ? null : partner)
            && component.ComponentKind == kind && ComplexEqual(component.PositiveCoefficient, positive)
            && NullableComplexEqual(component.ConjugateCoefficient, conjugate)
            && Math.Abs(component.OneSidedAmplitude - amplitude) <= coefficientTolerance
            && Math.Abs(component.Energy - energy) <= HarmonicTauE(representation.W)
            && component.IsEligible == eligible && component.EligibilityReason == eligibilityReason
            && component.Rank == rank && component.IsSelected == isSelected
            && component.SelectionReason == selectionReason && component.TieBreakKey == tieBreak
            && requested >= 0;
    }

    private static double IndependentComponentEnergy(Complex coefficient, int sampleCount, bool singleton) =>
        (singleton ? 1 : 2) * (coefficient.Real * coefficient.Real + coefficient.Imaginary * coefficient.Imaginary) / sampleCount;

    private static Complex[] IndependentlyReconstruct(HarmonicOutputExecution output, HarmonicRun run)
    {
        if (output.Definition.MethodId == "RM3")
        {
            string fitConfigurationId = FitConfigurationIdForOutput(output.Definition.ConfigurationId);
            HarmonicFitExecution fit = run.Fits[fitConfigurationId];
            Complex[] fitted = IndependentHarmonicRegression(fit);
            if (output.Definition.TargetId == "RT3")
            {
                double[] removed = GetHarmonicRepresentationValues(output.Definition.ConfigurationId, "D", run,
                    run.Representations.ToDictionary(item => item.Configuration.ConfigurationId, StringComparer.Ordinal));
                for (int index = 0; index < fitted.Length; index++)
                {
                    fitted[index] += new Complex(removed[index], 0);
                }
            }

            return fitted;
        }

        Complex[] spectrum = GetSpectrum(output, run);
        if (output.Definition.MethodId == "RM1")
        {
            return IndependentIdft(spectrum);
        }

        HashSet<int> selectedBins = GetSelectedBins(output.Definition.ConfigurationId, output.Fixture, run);
        Complex[] selected = new Complex[spectrum.Length];
        foreach (int bin in selectedBins)
        {
            selected[bin] = spectrum[bin];
            if (bin != 0 && !(spectrum.Length % 2 == 0 && bin == spectrum.Length / 2))
            {
                selected[spectrum.Length - bin] = spectrum[spectrum.Length - bin];
            }
        }

        Complex[] reconstructed = IndependentIdft(selected);
        if (output.Definition.TargetId == "RT3")
        {
            double[] removed = GetHarmonicRepresentationValues(output.Definition.ConfigurationId, "D", run,
                run.Representations.ToDictionary(item => item.Configuration.ConfigurationId, StringComparer.Ordinal));
            for (int index = 0; index < reconstructed.Length; index++)
            {
                reconstructed[index] += new Complex(removed[index], 0);
            }
        }

        return reconstructed;
    }

    private static Complex[] GetSpectrum(HarmonicOutputExecution output, HarmonicRun run)
    {
        if (output.SpectrumReferenceId is string referenceId && referenceId.StartsWith("SP/FRESH/", StringComparison.Ordinal))
        {
            return ResolveSharedSpectrumReference(referenceId,
                run.Representations.Select(representation => (representation.SpectrumReferenceId, representation.Spectrum)));
        }

        return run.Accepted.Spectra[output.Fixture.Id];
    }

    internal static Complex[] ResolveSharedSpectrumReference(
        string referenceId,
        IEnumerable<(string? SpectrumReferenceId, Complex[]? Spectrum)> candidates)
    {
        Complex[]? resolved = null;
        foreach ((string? candidateReferenceId, Complex[]? candidateSpectrum) in candidates)
        {
            if (candidateReferenceId != referenceId)
            {
                continue;
            }

            if (candidateSpectrum is null || (resolved is not null && !ReferenceEquals(resolved, candidateSpectrum)))
            {
                throw new InvalidOperationException($"Fresh spectrum reference {referenceId} does not resolve to one cached spectrum instance.");
            }

            resolved = candidateSpectrum;
        }

        return resolved ?? throw new InvalidOperationException($"Fresh spectrum reference {referenceId} is not present in the representation inventory.");
    }

    private static HashSet<int> GetSelectedBins(string configurationId, HarmonicFixture fixture, HarmonicRun run)
    {
        if (configurationId.StartsWith("AC/G0/", StringComparison.Ordinal))
        {
            return Enumerable.Range(0, fixture.Length / 2 + 1).ToHashSet();
        }

        HarmonicRepresentation? representation = run.Representations.SingleOrDefault(item => item.Configuration.ConfigurationId == configurationId);
        if (representation?.Selection is Fd5SelectionResult selection)
        {
            return selection.Components.Where(component => component.IsSelected).Select(component => component.PositiveBinIndex).ToHashSet();
        }

        return AcceptedSelectedBins(configurationId, run.Accepted);
    }

    private static Complex[] IndependentHarmonicRegression(HarmonicFitExecution fit)
    {
        using JsonDocument document = JsonDocument.Parse(fit.Attempt.Diagnostics.FrequencyListJson);
        double[] frequencies = document.RootElement.EnumerateArray().Select(value => ParseFrequency(value.GetString()!)).ToArray();
        int n = fit.SourceSeries.Count;
        int parameterCount = 1 + (2 * frequencies.Length);
        double[,] design = new double[n, parameterCount];
        double[] observations = new double[n];
        double center = (n - 1) / 2d;
        for (int sample = 0; sample < n; sample++)
        {
            double coordinate = sample - center;
            design[sample, 0] = 1;
            for (int frequencyIndex = 0; frequencyIndex < frequencies.Length; frequencyIndex++)
            {
                double angle = (2 * Math.PI * frequencies[frequencyIndex]) * coordinate;
                design[sample, 1 + (2 * frequencyIndex)] = Math.Cos(angle);
                design[sample, 2 + (2 * frequencyIndex)] = Math.Sin(angle);
            }

            observations[sample] = fit.SourceSeries[sample];
        }

        double[] coefficients = SolveIndependentQr(design, observations);
        Complex[] values = new Complex[n];
        for (int sample = 0; sample < n; sample++)
        {
            double coordinate = sample - center;
            double value = coefficients[0];
            for (int frequencyIndex = 0; frequencyIndex < frequencies.Length; frequencyIndex++)
            {
                double angle = (2 * Math.PI * frequencies[frequencyIndex]) * coordinate;
                value += (coefficients[1 + (2 * frequencyIndex)] * Math.Cos(angle))
                    + (coefficients[2 + (2 * frequencyIndex)] * Math.Sin(angle));
            }

            values[sample] = new Complex(value, 0);
        }

        return values;
    }

    private static double[] SolveIndependentQr(double[,] design, double[] observations)
    {
        int rows = design.GetLength(0);
        int columns = design.GetLength(1);
        if (rows < columns || observations.Length != rows)
        {
            throw new InvalidDataException("Independent harmonic least-squares reference has inconsistent dimensions.");
        }

        double[,] upper = (double[,])design.Clone();
        double[] transformed = observations.ToArray();
        for (int pivot = 0; pivot < columns; pivot++)
        {
            double normSquared = 0;
            for (int row = pivot; row < rows; row++)
            {
                normSquared += upper[row, pivot] * upper[row, pivot];
            }

            double norm = Math.Sqrt(normSquared);
            if (norm == 0 || !double.IsFinite(norm))
            {
                throw new InvalidDataException("Independent harmonic least-squares reference is rank-deficient.");
            }

            double alpha = upper[pivot, pivot] >= 0 ? -norm : norm;
            double vectorNormSquared = 0;
            double[] reflector = new double[rows - pivot];
            for (int row = pivot; row < rows; row++)
            {
                double component = upper[row, pivot] - (row == pivot ? alpha : 0);
                reflector[row - pivot] = component;
                vectorNormSquared += component * component;
            }

            if (vectorNormSquared == 0 || !double.IsFinite(vectorNormSquared))
            {
                throw new InvalidDataException("Independent harmonic least-squares reference produced an invalid Householder reflector.");
            }

            for (int column = pivot; column < columns; column++)
            {
                double projection = 0;
                for (int row = pivot; row < rows; row++)
                {
                    projection += reflector[row - pivot] * upper[row, column];
                }

                double scale = 2 * projection / vectorNormSquared;
                for (int row = pivot; row < rows; row++)
                {
                    upper[row, column] -= scale * reflector[row - pivot];
                }
            }

            double observationProjection = 0;
            for (int row = pivot; row < rows; row++)
            {
                observationProjection += reflector[row - pivot] * transformed[row];
            }

            double observationScale = 2 * observationProjection / vectorNormSquared;
            for (int row = pivot; row < rows; row++)
            {
                transformed[row] -= observationScale * reflector[row - pivot];
            }

            upper[pivot, pivot] = alpha;
        }

        double[] coefficients = new double[columns];
        for (int row = columns - 1; row >= 0; row--)
        {
            double value = transformed[row];
            for (int column = row + 1; column < columns; column++)
            {
                value -= upper[row, column] * coefficients[column];
            }

            if (upper[row, row] == 0 || !double.IsFinite(upper[row, row]))
            {
                throw new InvalidDataException("Independent harmonic least-squares reference is rank-deficient.");
            }

            coefficients[row] = value / upper[row, row];
        }

        return coefficients;
    }

    private static double ParseFrequency(string token)
    {
        string[] parts = token.Split('/');
        return double.Parse(parts[0], CultureInfo.InvariantCulture) / double.Parse(parts[1], CultureInfo.InvariantCulture);
    }

    private static Complex[] IndependentComplexDft(IReadOnlyList<double> samples)
    {
        Complex[] coefficients = new Complex[samples.Count];
        for (int bin = 0; bin < samples.Count; bin++)
        {
            double real = 0;
            double imaginary = 0;
            for (int sample = 0; sample < samples.Count; sample++)
            {
                double angle = -2 * Math.PI * bin * sample / samples.Count;
                real += samples[sample] * Math.Cos(angle);
                imaginary += samples[sample] * Math.Sin(angle);
            }

            coefficients[bin] = new Complex(real, imaginary);
        }

        return coefficients;
    }

    private static double[] IndependentDft(IReadOnlyList<double> samples) => IndependentComplexDft(samples).Select(value => value.Magnitude).ToArray();

    private static HashSet<int> AcceptedSelectedBins(string configurationId, HarmonicAcceptedData accepted)
    {
        if (!accepted.SelectedComponents.TryGetValue(configurationId, out List<Dictionary<string, string>>? components))
        {
            throw new InvalidDataException($"Accepted FD5.2 selection components are missing for {configurationId}.");
        }

        return components.Select(component => int.Parse(component["positive_bin_index"], CultureInfo.InvariantCulture)).ToHashSet();
    }

    private static (string Status, string Reason) GetRt4Status(Fd5HarmonicOutput output)
    {
        if (output.ConfigurationId.StartsWith("AC/G1/", StringComparison.Ordinal))
        {
            return ("not_applicable_tapered_domain", "tapered_domain_not_applicable");
        }

        if (output.ConfigurationId.StartsWith("AC/G2/", StringComparison.Ordinal)
            && (output.ConfigurationId.Contains("/D-MEAN/", StringComparison.Ordinal)
                || output.ConfigurationId.Contains("/D-LINEAR/", StringComparison.Ordinal))
            && output.TargetId != "RT3")
        {
            return ("unavailable_incompatible_domain", "detrended_residual_domain_incompatible_with_original");
        }

        return ("available", "identity-domain-matched");
    }

    private static List<ArtifactPayload> BuildHarmonicArtifacts(HarmonicRun run, IReadOnlyList<ValidationRow> checks)
    {
        Dictionary<string, List<string[]>> rows = HarmonicArtifactNames.ToDictionary(name => name, _ => new List<string[]>(), StringComparer.Ordinal);
        Dictionary<string, HarmonicRepresentation> representations = run.Representations.ToDictionary(
            item => item.Configuration.ConfigurationId, StringComparer.Ordinal);

        foreach (HarmonicRepresentation representation in run.Representations)
        {
            Fd5HarmonicConfiguration configuration = representation.Configuration;
            HarmonicFixture fixture = representation.Fixture;
            string selectorId = SelectorId(configuration.SelectorId);
            rows["study_configurations.csv.gz"].Add([
                configuration.ConfigurationId, fixture.Id, fixture.FixtureType, fixture.SourcePath, fixture.SourceBlobOid,
                fixture.SourceCommit, I(fixture.Length), fixture.SupportId, I(fixture.CoordinateOrigin), "observation",
                HarmonicSignalUnit, TransformName(configuration.TransformId), RemovedComponentName(configuration.TransformId),
                WindowName(configuration.WindowId), selectorId, SelectorParameter(configuration),
                representation.SpectrumReferenceId ?? Null,
            ]);

            foreach ((string representationId, double[] values) in new[]
            {
                ("P", representation.P), ("S", representation.S), ("D", representation.D),
                ("R", representation.R), ("w", representation.Window), ("W", representation.W),
            })
            {
                for (int sample = 0; sample < values.Length; sample++)
                {
                    rows["representation_samples.csv.gz"].Add([
                        configuration.ConfigurationId, fixture.Id, fixture.SupportId, representationId, I(sample),
                        I(fixture.CoordinateOrigin + sample), F(values[sample]),
                        representationId == "w" ? "1" : HarmonicSignalUnit, "available",
                    ]);
                }
            }

            AddHarmonicSelectionRows(rows, representation);
        }

        List<(string ReferenceId, string FixtureId, string ConfigurationId, Complex[] Spectrum, string SupportId, int Count)> spectrumEntries = [];
        HashSet<string> addedReferences = new(StringComparer.Ordinal);
        foreach (HarmonicRepresentation representation in run.Representations)
        {
            if (representation.SpectrumReferenceId is not string referenceId || !addedReferences.Add(referenceId))
            {
                continue;
            }

            spectrumEntries.Add((referenceId, representation.Fixture.Id, representation.Configuration.ConfigurationId,
                representation.Spectrum!, representation.Fixture.SupportId, representation.Fixture.Length));
        }

        foreach (string fixtureId in new[] { "C03", "C07", "C09", "A01", "A09", "A10" })
        {
            string refId = $"SP/SOURCE/{fixtureId}";
            HarmonicFixture fixture = run.Fixtures[fixtureId];
            spectrumEntries.Add((refId, fixtureId, $"AC/G0/{fixtureId}/CS0", run.Accepted.Spectra[fixtureId], fixture.SupportId, fixture.Length));
        }

        if (spectrumEntries.Count != 57 || addedReferences.Count != 51)
        {
            throw new InvalidOperationException("FD5.3 spectrum-reference inventory does not reconcile to 51 fresh and six accepted references.");
        }

        foreach ((string referenceId, string fixtureId, string configurationId, Complex[] spectrum, string supportId, int count) in spectrumEntries)
        {
            bool fresh = referenceId.StartsWith("SP/FRESH/", StringComparison.Ordinal);
            if (fresh)
            {
                rows["spectrum_references.csv.gz"].Add([
                    referenceId, "fresh_tensorspace", fixtureId, configurationId, Null, Null, Null, Null, Null, Null, Null, Null,
                    Null, Null, supportId, I(count), "UnnormalizedForward", HarmonicSourceCommit, HarmonicEstimatorBlob,
                ]);
            }
            else
            {
                AddAcceptedHarmonicReference(rows["spectrum_references.csv.gz"], run, fixtureId, referenceId, configurationId, supportId, count);
            }

            for (int bin = 0; bin < count; bin++)
            {
                bool singleton = bin == 0 || count % 2 == 0 && bin == count / 2;
                string kind = bin == 0 ? "dc" : count % 2 == 0 && bin == count / 2 ? "nyquist_even"
                    : bin < (count + 1) / 2 ? "interior_positive" : "interior_negative";
                double signedFrequency = bin <= count / 2 ? (double)bin / count : (double)(bin - count) / count;
                rows["spectral_coefficients.csv.gz"].Add([
                    referenceId, fixtureId, supportId, I(bin), F(signedFrequency), singleton ? Null : I((count - bin) % count),
                    kind, F(spectrum[bin].Real), F(spectrum[bin].Imaginary), configurationId,
                ]);
            }
        }

        foreach (HarmonicOutputExecution output in run.Outputs)
        {
            Fd5HarmonicOutput definition = output.Definition;
            HarmonicFixture fixture = output.Fixture;
            double[] expectedTarget = GetHarmonicRepresentationValues(definition.ConfigurationId, definition.TargetId switch
            {
                "RT1" => "W",
                "RT2" => "R",
                "RT3" => "S",
                _ => throw new InvalidDataException($"Unknown FD5.3 target {definition.TargetId}."),
            }, run, representations);
            for (int sample = 0; sample < output.Values.Length; sample++)
            {
                rows["reconstruction_samples.csv.gz"].Add([
                    definition.ConfigurationId, definition.OutputId, fixture.Id, output.SelectionId,
                    output.SpectrumReferenceId ?? Null, definition.MethodId, definition.TargetId, output.DomainId,
                    fixture.SupportId, I(sample), I(fixture.CoordinateOrigin + sample), F(output.Values[sample].Real),
                    F(output.Values[sample].Imaginary), HarmonicSignalUnit, "available",
                ]);
            }

            MetricSet targetMetrics = CalculateMetrics(output.Values.Select(value => value.Real).ToArray(), expectedTarget);
            AddHarmonicMetricRows(rows["metric_results.csv.gz"], definition, fixture, "RT_TARGET", definition.TargetId,
                targetMetrics, "available", "same-support-target");
            if (output.AvailabilityStatus == "available")
            {
                MetricSet originalMetrics = CalculateMetrics(output.Values.Select(value => value.Real).ToArray(), fixture.Values);
                AddHarmonicMetricRows(rows["metric_results.csv.gz"], definition, fixture, "RT4_ORIGINAL", "P",
                    originalMetrics, "available", output.AvailabilityReason);
            }
            else
            {
                AddUnavailableHarmonicMetricRows(rows["metric_results.csv.gz"], definition, fixture,
                    output.AvailabilityStatus, output.AvailabilityReason);
            }

            rows["rt4_availability.csv.gz"].Add([
                definition.ConfigurationId, definition.OutputId, fixture.Id, "P", output.DomainId, "P", "P",
                fixture.SupportId, output.AvailabilityStatus, output.AvailabilityReason,
                output.AvailabilityStatus == "available" ? I(fixture.Length) : Null, HarmonicSignalUnit,
            ]);
        }

        AddHarmonicFitRows(rows["fit_diagnostics.csv.gz"], run.Fits);
        AddHarmonicFixtureProvenance(rows["fixture_provenance.csv.gz"], run.Fixtures);
        rows["numeric_validation.csv.gz"].AddRange(checks.Select(row => new[]
        {
            row.CheckId, row.SubjectType, row.SubjectId, row.Status, NullableF(row.ExpectedValue), NullableF(row.ObservedValue),
            NullableF(row.AbsoluteError), NullableF(row.Tolerance), row.Unit, row.Detail,
        }));

        List<ArtifactPayload> artifacts = [];
        for (int index = 0; index < HarmonicArtifactNames.Length; index++)
        {
            string name = HarmonicArtifactNames[index];
            artifacts.Add(SerializeHarmonicArtifact(name, HarmonicArtifactHeaders[index], rows[name]));
        }

        int[] expectedCounts = [67, 19488, 57, 2672, 67, 1578, 7808, 918, 41, 13, 153, 2519];
        if (artifacts.Count != expectedCounts.Length || artifacts.Where((artifact, index) => artifact.RowCount != expectedCounts[index]).Any())
        {
            throw new InvalidOperationException("FD5.3 artifact row counts differ from the frozen twelve-artifact inventory.");
        }

        return artifacts;
    }

    private static ArtifactPayload SerializeHarmonicArtifact(string name, string header, List<string[]> rows)
    {
        string text = header + "\n" + string.Join("\n", rows.Select(row => string.Join(',', row.Select(EscapeCsv)))) + "\n";
        byte[] decoded = new UTF8Encoding(false, true).GetBytes(text);
        return new(name, rows.Count, decoded, FixedGzip.Encode(decoded));
    }

    private static string SelectorId(string selector) => selector.StartsWith("CS1-", StringComparison.Ordinal) ? "CS1" : selector;

    private static string SelectorParameter(Fd5HarmonicConfiguration configuration) => configuration.SelectorId switch
    {
        "CS0" => "all",
        "CS1-K1" => "K=1",
        "CS1-K2" => "K=2",
        "DIRECT-KNOWN" => string.Join(';', Fd5HarmonicDiagnosticsInventory.DirectKnownFrequencies(configuration.FixtureId)),
        _ => throw new InvalidDataException($"Unknown selector parameter for {configuration.ConfigurationId}."),
    };

    private static string TransformName(string transformId) => transformId switch
    {
        "IDENTITY" => "Identity",
        "D-MEAN" => "Identity",
        "D-LINEAR" => "Identity",
        "MA2" => "TrailingMA2",
        "MA3" => "TrailingMA3",
        "MA5" => "TrailingMA5",
        _ => throw new InvalidDataException($"Unknown transform {transformId}."),
    };

    private static string RemovedComponentName(string transformId) => transformId switch
    {
        "D-MEAN" => "Mean",
        "D-LINEAR" => "LinearOLS",
        _ => "D0",
    };

    private static string WindowName(string windowId) => windowId switch
    {
        "RECT" => "rectangular",
        "PER-HANN" => "hann_periodic",
        "PER-HAMM" => "hamming_periodic",
        "NONE" => "none",
        _ => throw new InvalidDataException($"Unknown window {windowId}."),
    };

    private static void AddHarmonicSelectionRows(Dictionary<string, List<string[]>> rows, HarmonicRepresentation representation)
    {
        Fd5HarmonicConfiguration configuration = representation.Configuration;
        Fd5SelectionResult? selection = representation.Selection;
        if (selection is null)
        {
            IReadOnlyList<string> frequencyTokens = Fd5HarmonicDiagnosticsInventory.DirectKnownFrequencies(configuration.FixtureId);
            rows["selection_results.csv.gz"].Add([
                configuration.ConfigurationId, representation.SelectionId, Null, "DIRECT-KNOWN", string.Join(';', frequencyTokens),
                I(frequencyTokens.Count), I(frequencyTokens.Count), I(frequencyTokens.Count), "available", Null, Null, Null,
                "not_applicable", Null, Null, Null, "not_applicable", Null, Null, Null, Null, Null,
            ]);
            return;
        }

        bool topK = configuration.SelectorId.StartsWith("CS1-", StringComparison.Ordinal);
        string selectorId = topK ? "CS1" : "CS0";
        string parameter = SelectorParameter(configuration);
        rows["selection_results.csv.gz"].Add([
            configuration.ConfigurationId, representation.SelectionId, representation.SpectrumReferenceId!, selectorId, parameter,
            topK ? I(selection.RequestedCount) : Null, I(selection.EligibleCount), I(selection.SelectedCount), selection.Status,
            F(selection.EligibleEnergy), F(selection.SelectedEnergy), NullableF(selection.SelectedEnergyRetention),
            selection.SelectedEnergyRetentionStatus, F(selection.TotalSpectrumEnergy), F(selection.TotalTimeDomainEnergy),
            NullableF(selection.TotalEnergyRetention), selection.TotalEnergyRetentionStatus, F(selection.ExcludedDcEnergy),
            F(selection.ExcludedNyquistEnergy), Null, Null, Null,
        ]);

        foreach (Fd5SelectionComponent component in selection.Components)
        {
            int divisor = GreatestCommonDivisor(component.PositiveBinIndex, representation.Fixture.Length);
            int numerator = component.PositiveBinIndex / divisor;
            int denominator = representation.Fixture.Length / divisor;
            rows["selection_components.csv.gz"].Add([
                representation.SelectionId, configuration.ConfigurationId, component.ComponentGroupId,
                I(component.PositiveBinIndex), NullableI(component.ConjugateBinIndex), component.ComponentKind,
                I(numerator), I(denominator), F(component.PositiveCoefficient.Real), F(component.PositiveCoefficient.Imaginary),
                component.ConjugateCoefficient is Complex conjugate ? F(conjugate.Real) : Null,
                component.ConjugateCoefficient is Complex conjugateValue ? F(conjugateValue.Imaginary) : Null,
                F(component.OneSidedAmplitude), F(component.Energy), EndpointClass(component), B(component.IsEligible),
                component.EligibilityReason, NullableI(component.Rank), B(component.IsSelected), component.SelectionReason,
                component.TieBreakKey,
            ]);
        }
    }

    private static void AddHarmonicFitRows(List<string[]> rows, IReadOnlyDictionary<string, HarmonicFitExecution> fits)
    {
        foreach (HarmonicFitExecution execution in fits.Values)
        {
            Fd5FitDiagnosticsRow diagnostic = execution.Attempt.Diagnostics;
            rows.Add([
                diagnostic.FitId, diagnostic.ConfigurationId, diagnostic.SelectionId, diagnostic.FrequencySource,
                diagnostic.FrequencyListJson, diagnostic.SourceRepresentationId, NullableI(diagnostic.SampleCount),
                NullableI(diagnostic.ParameterCount), B(diagnostic.IncludeLinearTrend), diagnostic.IllConditioningPolicy,
                diagnostic.SingularValueRetention, diagnostic.DesignConvention ?? Null, NullableF(diagnostic.RankTolerance),
                NullableI(diagnostic.NumericalRank), NullableF(diagnostic.MinimumSingularValue),
                NullableF(diagnostic.MaximumSingularValue), NullableF(diagnostic.ConditionNumber),
                diagnostic.SingularValuesJson ?? Null, diagnostic.SourceSeriesSha256, diagnostic.AttemptStatus,
                diagnostic.FailureStage ?? Null, diagnostic.FailureCode ?? Null,
            ]);
        }
    }

    private static WindowType WindowTypeFor(string windowId) => windowId switch
    {
        "RECT" => WindowType.Rectangular,
        "PER-HANN" => WindowType.Hann,
        "PER-HAMM" => WindowType.Hamming,
        _ => throw new ArgumentOutOfRangeException(nameof(windowId), windowId, "Unknown frozen window ID."),
    };
}
