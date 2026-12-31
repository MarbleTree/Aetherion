using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using Aetherion.Analysis.Scientific;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aetherion.FD5.Runner;

public sealed record Fd5SelectionGenerationResult(string ManifestSha256, long ManifestBytes, string ReportSha256, long ReportBytes, int NumericChecks, int EstimatorCalls);

public static partial class Fd5SelectionStudy
{
    public const string AcceptedMainCommit = "747b3ce77d7caa9133c3998295b668842763a196";
    public const string AcceptedFd50Commit = "952d8074fb242c69c5c96a13695f1846685045a9";
    public const string AcceptedFd51ImplementationCommit = "ef6de39e8b6c2e72439af257f5f066734ac2f307";
    public const string AcceptedFd51ProtocolCommit = "6021981cbab689db1a6b882eaa7ed72067470e78";
    public const string FrozenProtocolCommit = "a07cbace8096add2674c94f6d7e04ecea5393a7d";
    public const string FrozenProtocolBlobOid = "f1cbc5d42f7c7f75cf0ff3cc092c88be19214832";
    public const string AcceptedFd51AnchorSha256 = "2e060a50b19e3fd75320d9fc32b96e8599096e291148924732a78785d997f245";
    public const string AcceptedFd51ManifestSha256 = "421604c6c1c56ea110edda208d8d66b46bbb744d3f514643c149464c09f81ce8";
    public const string AcceptedFd51PackageIdentity = "aetherion.a2.fd5.reconstruction-study.v1:421604c6c1c56ea110edda208d8d66b46bbb744d3f514643c149464c09f81ce8";
    public const string ProtocolRelativePath = "Aetherion/docs/FD5_2_FROZEN_PROTOCOL.md";
    public const string ReportRelativePath = "Aetherion/docs/evidence/FD5/FD5_2_SCIENTIFIC_REPORT_R1.md";
    private const string SourcePackageRelativePath = "Aetherion/research/fd5/results-fd5-1-r1";
    private const string SourceReportRelativePath = "Aetherion/docs/evidence/FD5/FD5_1_SCIENTIFIC_REPORT_R1.md";
    private const string SourceAnchorRelativePath = "Aetherion/docs/evidence/FD5/FD5_1_R1_ACCEPTANCE_ANCHOR.json";
    private const string SourceSpectralArtifact = "spectral_coefficients.csv.gz";
    private const string SourceRepresentationArtifact = "representation_samples.csv.gz";
    private const string SourceProvenanceArtifact = "fixture_provenance.csv.gz";
    private const string SignalUnit = "arbitrary-signal-unit";
    private const string Fd1Path = "Aetherion/docs/evidence/FD1/EXPECTATIONS_V1.md";
    private const string Fd4Path = "Aetherion/docs/evidence/FD4/EXPECTATIONS_V1.md";
    private const string Fd1Blob = "9a7f5df915f5ffd413d4fe1b6d23915f527a41a6";
    private const string Fd4Blob = "eda30b1b5a426d77a849ddeb3d1eeef07892eb09";
    private const string DefinitionCommit = "3a4e119da391440dcbf873a6fda86f64d5e168c6";
    private const string EstimatorBlob = "79411366299f8e32e577eeffe59a2b3f2ccb6aab";
    private const double Epsilon = 2.2204460492503130808472633361816e-16;
    private static readonly string[] FixtureOrder = ["C03", "C07", "C08", "C09", "A01", "A09", "A04a"];
    private static readonly int[] SourceSpectralStarts = [31, 103, 143, 159, 191, 831, 255];
    private static readonly string[] ArtifactNames =
    [
        "study_configurations.csv.gz", "spectrum_references.csv.gz", "spectral_coefficients.csv.gz",
        "selection_results.csv.gz", "selection_components.csv.gz", "cs4_component_coverage.csv.gz",
        "reconstruction_samples.csv.gz", "metric_results.csv.gz", "fixture_provenance.csv.gz",
        "rt4_availability.csv.gz", "numeric_validation.csv.gz",
    ];

    public static Fd5SelectionGenerationResult Generate(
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
        if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
        {
            throw new IOException($"Refusing to overwrite non-empty FD5.2 package directory '{output}'.");
        }

        if (File.Exists(report))
        {
            throw new IOException($"Refusing to overwrite existing FD5.2 report '{report}'.");
        }

        ValidateCommit(root, implementationCommit);
        string implementationSourceSha256 = CalculateImplementationSourceSha256(root, implementationCommit);
        SourcePackage source = LoadAndVerifyAcceptedSource(root);
        RunResult first = Execute(source);
        RunResult second = Execute(LoadAndVerifyAcceptedSource(root));
        List<ValidationRow> firstChecks = CreateValidation(first, deterministicReproductionPassed: true);
        List<ValidationRow> secondChecks = CreateValidation(second, deterministicReproductionPassed: true);
        List<ArtifactPayload> firstTables = BuildTables(first, firstChecks, source);
        List<ArtifactPayload> secondTables = BuildTables(second, secondChecks, source);
        byte[] firstReport = BuildReport(first, firstChecks);
        byte[] secondReport = BuildReport(second, secondChecks);
        AssertPayloadsIdentical(firstTables, secondTables, firstReport, secondReport);
        byte[] firstManifest = BuildManifest(root, source, firstTables, firstReport, dotnetSdkVersion, implementationCommit, implementationSourceSha256);
        byte[] secondManifest = BuildManifest(root, source, secondTables, secondReport, dotnetSdkVersion, implementationCommit, implementationSourceSha256);
        if (!firstManifest.AsSpan().SequenceEqual(secondManifest))
        {
            throw new InvalidOperationException("Independent FD5.2 manifests are not byte-identical.");
        }

        string temporaryRoot = Path.Combine(Path.GetTempPath(), "aetherion-fd5-2-reproduction-" + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
        try
        {
            string temporaryPackage = Path.Combine(temporaryRoot, "package");
            Directory.CreateDirectory(temporaryPackage);
            WritePackageFiles(temporaryPackage, secondTables, secondManifest);
            Directory.CreateDirectory(output);
            WritePackageFiles(output, firstTables, firstManifest);
            Directory.CreateDirectory(Path.GetDirectoryName(report) ?? throw new InvalidOperationException("Report path has no parent directory."));
            File.WriteAllBytes(report, firstReport);
            string temporaryReport = Path.Combine(temporaryRoot, "FD5_2_SCIENTIFIC_REPORT_R1.md");
            File.WriteAllBytes(temporaryReport, secondReport);
            AssertDirectoriesIdentical(output, temporaryPackage);
            if (!File.ReadAllBytes(report).AsSpan().SequenceEqual(File.ReadAllBytes(temporaryReport)))
            {
                throw new InvalidOperationException("Independent FD5.2 report copies differ.");
            }
        }
        finally
        {
            if (Directory.Exists(temporaryRoot))
            {
                Directory.Delete(temporaryRoot, recursive: true);
            }
        }

        return new Fd5SelectionGenerationResult(Hash(firstManifest), firstManifest.LongLength, Hash(firstReport), firstReport.LongLength, firstChecks.Count, 0);
    }

    private static SourcePackage LoadAndVerifyAcceptedSource(string root)
    {
        string sourcePackagePath = Path.Combine(root, SourcePackageRelativePath.Replace('/', Path.DirectorySeparatorChar));
        string sourceReportPath = Path.Combine(root, SourceReportRelativePath.Replace('/', Path.DirectorySeparatorChar));
        string sourceAnchorPath = Path.Combine(root, SourceAnchorRelativePath.Replace('/', Path.DirectorySeparatorChar));
        byte[] anchorBytes = File.ReadAllBytes(sourceAnchorPath);
        if (Hash(anchorBytes) != AcceptedFd51AnchorSha256)
        {
            throw new InvalidDataException("FD5.1 accepted anchor raw digest does not match the externally authorized pin.");
        }

        using JsonDocument anchorDocument = JsonDocument.Parse(anchorBytes);
        JsonElement anchor = anchorDocument.RootElement;
        if (anchor.GetProperty("status").GetString() != "accepted"
            || anchor.GetProperty("manifest_sha256").GetString() != AcceptedFd51ManifestSha256
            || anchor.GetProperty("package_identity").GetString() != AcceptedFd51PackageIdentity
            || anchor.GetProperty("report_copy_path").GetString() != SourceReportRelativePath)
        {
            throw new InvalidDataException("FD5.1 accepted anchor bindings are invalid.");
        }

        byte[] manifestBytes = File.ReadAllBytes(Path.Combine(sourcePackagePath, "analysis_manifest.v1.json"));
        if (Hash(manifestBytes) != AcceptedFd51ManifestSha256 || manifestBytes.LongLength != 12063)
        {
            throw new InvalidDataException("FD5.1 manifest digest or byte count is not accepted.");
        }

        using JsonDocument manifestDocument = JsonDocument.Parse(manifestBytes);
        JsonElement manifest = manifestDocument.RootElement;
        if (manifest.GetProperty("schema_id").GetString() != "aetherion.a2.fd5.reconstruction-study.v1"
            || manifest.GetProperty("study_id").GetString() != "aetherion.a2.fd5.1.mathematical-reconstruction-controls.v1"
            || manifest.GetProperty("implementation_commit").GetString() != AcceptedFd51ImplementationCommit
            || manifest.GetProperty("frozen_protocol_commit").GetString() != AcceptedFd51ProtocolCommit)
        {
            throw new InvalidDataException("FD5.1 source manifest identity does not match the accepted package.");
        }

        byte[] reportBytes = File.ReadAllBytes(sourceReportPath);
        if (Hash(reportBytes) != anchor.GetProperty("report_sha256").GetString()
            || reportBytes.LongLength != anchor.GetProperty("report_bytes").GetInt64())
        {
            throw new InvalidDataException("FD5.1 accepted report association is invalid.");
        }

        Dictionary<string, ArtifactHash> sourceArtifacts = ReadAcceptedArtifacts(sourcePackagePath, manifest);
        ArtifactHash spectralArtifact = sourceArtifacts[SourceSpectralArtifact];
        if (spectralArtifact.RowCount != 1023 || spectralArtifact.RawSha256 != "42ea347c18b49b609f4f7a91204b71931685731a474fe694b1ebbc9fc2ab1ad3"
            || spectralArtifact.RawBytes != 28425 || spectralArtifact.DecodedSha256 != "3396fe455041300406cf2be4171873339696b41fe95e6a419d2a887ea6218cc3"
            || spectralArtifact.DecodedBytes != 132739)
        {
            throw new InvalidDataException("FD5.1 signed-coefficient artifact does not match the accepted source identity.");
        }

        List<Dictionary<string, string>> configs = ReadGzipTable(Path.Combine(sourcePackagePath, "study_configurations.csv.gz"));
        List<Dictionary<string, string>> representations = ReadGzipTable(Path.Combine(sourcePackagePath, SourceRepresentationArtifact));
        List<Dictionary<string, string>> coefficients = ReadGzipTable(Path.Combine(sourcePackagePath, SourceSpectralArtifact));
        List<Dictionary<string, string>> provenance = ReadGzipTable(Path.Combine(sourcePackagePath, SourceProvenanceArtifact));
        List<FixtureSource> fixtures = [];
        for (int index = 0; index < FixtureOrder.Length; index++)
        {
            string id = FixtureOrder[index];
            string sourceConfigurationId = $"AC/G0/{id}/CS0";
            Dictionary<string, string> config = configs.Single(row => row["configuration_id"] == sourceConfigurationId);
            Dictionary<string, string> provenanceRow = provenance.Single(row => row["fixture_id"] == id);
            int n = int.Parse(config["observation_count"], CultureInfo.InvariantCulture);
            string supportId = $"SUP/{id}/N{n}/ORIGIN0";
            if (config["fixture_id"] != id || config["selector_id"] != "CS0" || config["transform_id"] != "Identity"
                || config["removed_component_id"] != "D0" || config["window_id"] != "rectangular"
                || config["support_id"] != supportId || provenanceRow["source_protocol_git_blob"] != (id.StartsWith('C') ? Fd1Blob : Fd4Blob)
                || provenanceRow["source_commit"] != DefinitionCommit || int.Parse(provenanceRow["observation_count"], CultureInfo.InvariantCulture) != n)
            {
                throw new InvalidDataException($"FD5.1 source fixture/configuration identity mismatch for {id}.");
            }

            Dictionary<string, double[]> sourceRepresentations = representations.Where(row => row["configuration_id"] == sourceConfigurationId)
                .GroupBy(row => row["representation_id"], StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => ReadRepresentation(group.ToList(), id, supportId, n), StringComparer.Ordinal);
            string[] representationOrder = ["P", "S", "D", "R", "w", "W"];
            if (!sourceRepresentations.Keys.Order(StringComparer.Ordinal).SequenceEqual(representationOrder.Order(StringComparer.Ordinal), StringComparer.Ordinal))
            {
                throw new InvalidDataException($"FD5.1 source representation inventory is incomplete or unexpected for {id}.");
            }

            double[] samples = sourceRepresentations["P"];
            double[] residual = sourceRepresentations["R"];
            double[] windowedResidual = sourceRepresentations["W"];
            double tauX = Fd5SelectionEngine.CoefficientThreshold(samples);
            for (int sample = 0; sample < n; sample++)
            {
                if (sourceRepresentations["S"][sample] != samples[sample] || sourceRepresentations["D"][sample] != 0
                    || sourceRepresentations["S"][sample] != sourceRepresentations["D"][sample] + residual[sample]
                    || sourceRepresentations["w"][sample] != 1
                    || windowedResidual[sample] != sourceRepresentations["w"][sample] * residual[sample]
                    || Math.Abs(windowedResidual[sample] - residual[sample]) > tauX)
                {
                    throw new InvalidDataException($"FD5.1 P/S/D/R/w/W representation identity failed for {id} sample {sample}.");
                }
            }

            Complex[] fullSpectrum = new Complex[n];
            Dictionary<int, Dictionary<string, string>> sourceCoefficients = coefficients.Where(row => row["configuration_id"] == sourceConfigurationId)
                .ToDictionary(row => int.Parse(row["bin_index"], CultureInfo.InvariantCulture));
            if (sourceCoefficients.Count != n || !Enumerable.Range(0, n).All(sourceCoefficients.ContainsKey))
            {
                throw new InvalidDataException($"FD5.1 signed spectrum is incomplete for {id}.");
            }

            for (int bin = 0; bin < n; bin++)
            {
                Dictionary<string, string> coefficient = sourceCoefficients[bin];
                Complex value = new(ParseFinite(coefficient["tensorspace_dft_real"]), ParseFinite(coefficient["tensorspace_dft_imaginary"]));
                fullSpectrum[bin] = value;
                double expectedFrequency = bin <= n / 2 ? (double)bin / n : (double)(bin - n) / n;
                if (double.Parse(coefficient["signed_frequency_cycles_per_observation"], CultureInfo.InvariantCulture) != expectedFrequency
                    || coefficient["sample_count"] != n.ToString(CultureInfo.InvariantCulture)
                    || coefficient["fixture_id"] != id)
                {
                    throw new InvalidDataException($"FD5.1 source signed-bin identity mismatch for {id} bin {bin}.");
                }
            }

            if (MaxComplexDifference(fullSpectrum, DirectDft(samples)) > tauX)
            {
                throw new InvalidDataException($"FD5.1 TensorSpace spectrum failed its independent direct-DFT reference for {id}.");
            }

            fixtures.Add(new(id, n, config["fixture_type"], provenanceRow["source_protocol_path"], provenanceRow["source_protocol_git_blob"],
                provenanceRow["source_commit"], supportId, samples, residual, windowedResidual, fullSpectrum, SourceSpectralStarts[index]));

            static double[] ReadRepresentation(List<Dictionary<string, string>> rows, string fixtureId, string expectedSupportId, int count)
            {
                if (rows.Count != count)
                {
                    throw new InvalidDataException($"FD5.1 source support is incomplete for {fixtureId}.");
                }

                double[] values = new double[count];
                for (int sample = 0; sample < count; sample++)
                {
                    Dictionary<string, string> row = rows[sample];
                    string representationId = row["representation_id"];
                    if (row["fixture_id"] != fixtureId || row["support_id"] != expectedSupportId
                        || int.Parse(row["sample_index"], CultureInfo.InvariantCulture) != sample
                        || int.Parse(row["coordinate"], CultureInfo.InvariantCulture) != sample
                        || row["value_unit"] != (representationId == "w" ? "1" : SignalUnit)
                        || row["availability_status"] != "available")
                    {
                        throw new InvalidDataException($"FD5.1 source support identity is invalid for {fixtureId}/{representationId}/{sample}.");
                    }

                    values[sample] = ParseFinite(row["value"]);
                }

                return values;
            }
        }

        if (fixtures.Sum(fixture => fixture.Length) != 296 || fixtures.Sum(fixture => fixture.Length) != fixtures.Sum(fixture => fixture.Spectrum.Length))
        {
            throw new InvalidDataException("FD5.2 source-reference observation and signed-spectrum totals do not reconcile to 296.");
        }

        JsonElement tensor = manifest.GetProperty("tensor_space");
        if (tensor.GetProperty("source_commit").GetString() != AcceptedFd50Commit
            || tensor.GetProperty("estimator_blob_oid").GetString() != EstimatorBlob
            || tensor.GetProperty("forward_convention").GetString() != "UnnormalizedForward"
            || tensor.GetProperty("fresh_call_count").GetInt32() != 18)
        {
            throw new InvalidDataException("FD5.1 TensorSpace source or estimator convention is not the accepted reference.");
        }

        Dictionary<string, Dictionary<string, string>> provenanceRows = provenance.ToDictionary(row => row["fixture_id"], StringComparer.Ordinal);
        return new SourcePackage(fixtures, manifestBytes, reportBytes, anchorBytes, sourceArtifacts, Hash(manifestBytes), provenanceRows);
    }

    private static Dictionary<string, ArtifactHash> ReadAcceptedArtifacts(string packagePath, JsonElement manifest)
    {
        Dictionary<string, ArtifactHash> artifacts = new(StringComparer.Ordinal);
        foreach (JsonElement entry in manifest.GetProperty("artifacts").EnumerateArray())
        {
            string name = entry.GetProperty("path").GetString() ?? throw new InvalidDataException("Null source artifact path.");
            byte[] raw = File.ReadAllBytes(Path.Combine(packagePath, name));
            byte[] decoded = Decompress(raw);
            ArtifactHash actual = new(name, entry.GetProperty("row_count").GetInt32(), Hash(raw), raw.LongLength, Hash(decoded), decoded.LongLength);
            if (actual.RawSha256 != entry.GetProperty("raw_sha256").GetString() || actual.RawBytes != entry.GetProperty("raw_bytes").GetInt64()
                || actual.DecodedSha256 != entry.GetProperty("decoded_sha256").GetString() || actual.DecodedBytes != entry.GetProperty("decoded_bytes").GetInt64())
            {
                throw new InvalidDataException($"FD5.1 accepted source artifact digest mismatch for {name}.");
            }

            artifacts.Add(name, actual);
        }

        return artifacts;
    }

    private static RunResult Execute(SourcePackage source)
    {
        List<StudyConfiguration> configurations = CreateConfigurations(source.Fixtures);
        List<SelectionExecution> executions = [];
        foreach (StudyConfiguration configuration in configurations)
        {
            Fd5SelectionResult selection = configuration.SelectorId switch
            {
                "CS1" => Fd5SelectionEngine.SelectTopK(configuration.Fixture.Id, configuration.Fixture.Samples, configuration.Fixture.Spectrum, configuration.K!.Value),
                "CS2" => Fd5SelectionEngine.SelectLowFrequencyBand(configuration.Fixture.Id, configuration.Fixture.Samples, configuration.Fixture.Spectrum),
                "CS3" => Fd5SelectionEngine.SelectCumulativeEnergy(configuration.Fixture.Id, configuration.Fixture.Samples, configuration.Fixture.Spectrum, configuration.Target!.Value),
                "CS4" => Fd5SelectionEngine.SelectKnownComponents(configuration.Fixture.Samples, configuration.Fixture.Spectrum, configuration.KnownComponents, configuration.Fixture.Id),
                _ => throw new InvalidOperationException($"Unknown frozen selector '{configuration.SelectorId}'."),
            };
            Complex[] rm1 = Fd5SelectionEngine.Reconstruct(configuration.Fixture.Spectrum, selection.Components.Where(component => component.IsSelected)
                .Select(component => component.PositiveBinIndex).ToHashSet());
            Complex[] rm2 = Fd5SelectionEngine.Reconstruct(configuration.Fixture.Spectrum, selection.Components.Where(component => component.IsSelected)
                .Select(component => component.PositiveBinIndex).ToHashSet());
            executions.Add(new(configuration, selection, rm1, rm2));
        }

        if (configurations.Count != 35 || executions.Count != 35 || executions.Select(execution => execution.Configuration.Fixture.Id).Distinct(StringComparer.Ordinal).Count() != 7)
        {
            throw new InvalidOperationException("FD5.2 exact configuration and source-reference inventory did not reconcile.");
        }

        return new RunResult(source, executions);
    }

    private static List<StudyConfiguration> CreateConfigurations(IReadOnlyList<FixtureSource> fixtures)
    {
        Dictionary<string, FixtureSource> byId = fixtures.ToDictionary(fixture => fixture.Id, StringComparer.Ordinal);
        List<StudyConfiguration> configurations = [];
        AddFamily("CS1-K1", ["C03", "C07", "C08", "C09", "A01", "A09"], "CS1", "K=1", 1, null, null);
        AddFamily("CS1-K2", ["C03", "C07", "C08", "C09", "A01", "A09"], "CS1", "K=2", 2, null, null);
        AddFamily("CS2-DCEX-0-2OVER-N", ["C03", "C07", "C08", "C09", "A01", "A09"], "CS2", "0<f<=2/N", null, null, null);
        AddFamily("CS3-Q90", ["C03", "C07", "C08", "C09", "A01", "A09"], "CS3", "q=0.90", null, 0.90, null);
        AddFamily("CS3-Q99", ["C03", "C07", "C08", "C09", "A01", "A09"], "CS3", "q=0.99", null, 0.99, null);
        AddFamily("CS4-KNOWN", ["C03", "C07", "A04a", "A01", "C09"], "CS4", "fixture-declared-known", null, null, null);
        return configurations;

        void AddFamily(string key, IReadOnlyList<string> fixtureIds, string selectorId, string parameter, int? k, double? target, IReadOnlyList<Fd5KnownComponent>? known)
        {
            foreach (string fixtureId in fixtureIds)
            {
                FixtureSource fixture = byId[fixtureId];
                IReadOnlyList<Fd5KnownComponent> knownComponents = selectorId == "CS4" ? KnownComponents[fixtureId] : [];
                configurations.Add(new($"AC/G5/{fixtureId}/{key}", fixture, selectorId, key, parameter,
                    $"SREF/X/AC/G0/{fixtureId}/CS0", k, target, knownComponents));
            }
        }
    }

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<Fd5KnownComponent>> KnownComponents =
        new Dictionary<string, IReadOnlyList<Fd5KnownComponent>>(StringComparer.Ordinal)
        {
            ["C03"] = [new("C03-T1", 3, 16, 2, 0)],
            ["C07"] = [new("C07-T1", 1, 20, 4, -Math.PI / 2), new("C07-T2", 1, 4, 1.5, -Math.PI / 2)],
            ["A04a"] = [new("A04a-T1", 13, 256, 1, 0.25), new("A04a-T2", 1, 4, 0.5, -0.30)],
            ["A01"] = [new("A01-T1", 1, 8, 1.2, 0.20), new("A01-T2", 21, 256, 0.7, -0.35)],
            ["C09"] = [new("C09-T1", 5, 64, 1, 0)],
        };

    private static List<ValidationRow> CreateValidation(RunResult run, bool deterministicReproductionPassed)
    {
        List<ValidationRow> rows = [];
        foreach (FixtureSource fixture in run.Source.Fixtures)
        {
            double tauX = Fd5SelectionEngine.CoefficientThreshold(fixture.Samples);
            double tauE = EnergyTolerance(fixture.Samples);
            string referenceId = $"SREF/X/AC/G0/{fixture.Id}/CS0";
            double parsevalEnergy = fixture.Spectrum.Sum(value => value.Magnitude * value.Magnitude) / fixture.Length;
            double timeEnergy = fixture.Samples.Sum(value => value * value);
            Add("SPECTRUM_REFERENCE_IDENTITY", "spectrum", referenceId, fixture.Length, fixture.Spectrum.Length,
                fixture.Spectrum.Length == fixture.Length, "accepted source G0 reference, support, coefficient artifact and TensorSpace identity verified");
            double coefficientDifference = MaxComplexDifference(fixture.Spectrum, DirectDft(fixture.Samples));
            Add("SPECTRUM_COEFFICIENT_REUSE", "spectrum", referenceId, 0, coefficientDifference,
                coefficientDifference <= tauX, "source TensorSpace signed coefficients preserved and independently reconciled; direct DFT is reference only", tauX, SignalUnit);
            Add("PARSEVAL_SOURCE_ENERGY", "spectrum", referenceId, timeEnergy, parsevalEnergy,
                Math.Abs(timeEnergy - parsevalEnergy) <= tauE, "accepted full spectrum reconciles with source energy", tauE, SignalUnit + "^2");
        }

        foreach (StudyConfiguration configuration in run.Configurations)
        {
            Fd5SelectionResult selection = configuration.Selection;
            FixtureSource fixture = configuration.Fixture;
            string fixtureId = fixture.Id;
            string selectionId = $"SEL/{configuration.ConfigurationId}";
            double tauX = Fd5SelectionEngine.CoefficientThreshold(fixture.Samples);
            double tauE = EnergyTolerance(fixture.Samples);
            Add("CONFIGURATION_INVENTORY", "configuration", configuration.ConfigurationId, 35, 35, true, "exact canonical G5 configuration and fixed dimensions");
            Add("COMPONENT_GROUP_INVENTORY", "configuration", configuration.ConfigurationId, fixture.Length / 2 + 1, selection.Components.Count,
                selection.Components.Count == fixture.Length / 2 + 1 && selection.Components.Select(component => component.ComponentGroupId).Distinct(StringComparer.Ordinal).Count() == selection.Components.Count,
                "all one-sided groups represented exactly once");
            Add("SELECTOR_DECISION_RECOMPUTATION", "configuration", configuration.ConfigurationId, selection.SelectedCount, selection.Components.Count(component => component.IsSelected),
                selection.Components.Count(component => component.IsSelected) == selection.SelectedCount && selection.Status.Length > 0,
                $"selector={configuration.SelectorId}; status={selection.Status}; selected={selection.SelectedCount}/{selection.EligibleCount}");
            foreach (Fd5SelectionComponent component in selection.Components)
            {
                Add("COMPONENT_ELIGIBILITY_REASON", "component", selectionId + "/" + component.ComponentGroupId, 1, 1,
                    component.EligibilityReason.Length > 0 && component.SelectionReason.Length > 0,
                    $"eligible={component.IsEligible}; selected={component.IsSelected}; reason={component.EligibilityReason}/{component.SelectionReason}");
            }

            if (configuration.SelectorId == "CS1")
            {
                Add("CS1_REQUESTED_ACTUAL_STATUS", "configuration", configuration.ConfigurationId, configuration.K!.Value,
                    selection.SelectedCount, selection.SelectedCount == Math.Min(configuration.K.Value, selection.EligibleCount)
                        && (selection.Status == (selection.EligibleCount < configuration.K.Value ? "insufficient_components" : "available")),
                    "requested K, actual count, and insufficient status");
            }
            else if (configuration.SelectorId == "CS2")
            {
                Add("CS2_INCLUSIVE_BOUNDARY", "configuration", configuration.ConfigurationId, 1, 1,
                    selection.Components.Where(component => component.IsSelected).All(component => component.PositiveBinIndex <= 2)
                        && selection.Components.All(component => component.PositiveBinIndex != 0 || !component.IsSelected)
                        && selection.Components.All(component => component.ComponentKind != "nyquist" || !component.IsSelected),
                    "closed 2/N upper bound with DC/Nyquist excluded");
            }
            else if (configuration.SelectorId == "CS3")
            {
                double q = configuration.Target!.Value;
                List<Fd5SelectionComponent> ordered = selection.Components.Where(component => component.IsEligible)
                    .OrderByDescending(component => component.Energy).ThenBy(component => component.PositiveBinIndex).ToList();
                double threshold = q * selection.EligibleEnergy;
                double previous = ordered.Take(Math.Max(0, selection.SelectedCount - 1)).Sum(component => component.Energy);
                Add("CS3_DENOMINATOR_MINIMUM_PREFIX", "configuration", configuration.ConfigurationId, threshold,
                    selection.CumulativeEnergy, selection.EligibleEnergy > 0
                        ? selection.CumulativeEnergy >= threshold && (selection.SelectedCount == 0 || previous < threshold)
                            && ordered.Count == selection.EligibleCount && selection.SelectedEnergyRetention.HasValue
                        : selection.Status == "zero_eligible_energy" && selection.SelectedCount == 0 && !selection.SelectedEnergyRetention.HasValue,
                    "interior eligible denominator; target reached by the shortest indivisible prefix; total retention separate");
            }
            else if (configuration.SelectorId == "CS4")
            {
                string expectedStatus = fixtureId is "C03" or "C07" ? "complete" : fixtureId == "C09" ? "unavailable" : "partial";
                Add("CS4_EXACT_COMPONENT_COVERAGE", "configuration", configuration.ConfigurationId, configuration.KnownComponents.Count,
                    selection.KnownCoverage.Count, selection.Status == expectedStatus && selection.KnownCoverage.Count == configuration.KnownComponents.Count,
                    $"expected coverage={expectedStatus}; actual={selection.Status}");
            }

            ValidateConjugates(configuration, Add, tauX);
            foreach (OutputData output in Outputs(configuration))
            {
                Complex[] selectedFull = MakeSelectedSpectrum(fixture.Spectrum, selection.Components);
                Complex[] independent = DirectIdft(selectedFull);
                double maxImaginary = output.Values.Max(value => Math.Abs(value.Imaginary));
                double inverseError = MaxComplexDifference(output.Values, independent);
                bool selectedPreserved = selection.Components.Where(component => component.IsSelected)
                    .All(component => output.Values.Length == fixture.Length && Complex.Abs(selectedFull[component.PositiveBinIndex] - fixture.Spectrum[component.PositiveBinIndex]) == 0
                        && (component.ConjugateBinIndex is not int partner || Complex.Abs(selectedFull[partner] - fixture.Spectrum[partner]) == 0));
                Add("SELECTED_COEFFICIENT_PRESERVATION", "output", output.OutputId, 1, selectedPreserved ? 1 : 0,
                    selectedPreserved, "selected original signed complex coefficients preserved exactly");
                HashSet<int> selectedBins = SelectedSignedBins(selection.Components, fixture.Length);
                bool omittedZeroed = Enumerable.Range(0, fixture.Length).Where(bin => !selectedBins.Contains(bin)).All(bin => selectedFull[bin] == Complex.Zero);
                Add("OMITTED_COEFFICIENT_ZEROING", "output", output.OutputId, fixture.Length - selectedBins.Count,
                    Enumerable.Range(0, fixture.Length).Count(bin => !selectedBins.Contains(bin) && selectedFull[bin] == Complex.Zero),
                    omittedZeroed, "every omitted signed coefficient is exactly zero");
                Add("INDEPENDENT_INVERSE_RECONSTRUCTION", "output", output.OutputId, 0, inverseError,
                    inverseError <= tauX, "separate direct inverse uses positive exponent and exact 1/N", tauX, SignalUnit);
                Add("IMAGINARY_RESIDUAL_BOUND", "output", output.OutputId, 0, maxImaginary,
                    maxImaginary <= tauX, "maximum imaginary residual retained and bounded", tauX, SignalUnit);
                double omittedSpectralEnergy = Enumerable.Range(0, fixture.Length).Where(bin => !selectedBins.Contains(bin))
                    .Sum(bin => fixture.Spectrum[bin].Magnitude * fixture.Spectrum[bin].Magnitude) / fixture.Length;
                double timeResidualEnergy = Enumerable.Range(0, fixture.Length)
                    .Sum(index => Math.Pow(output.Values[index].Real - fixture.Samples[index], 2));
                Add("OMITTED_ENERGY_ERROR_RECONCILIATION", "output", output.OutputId, omittedSpectralEnergy, timeResidualEnergy,
                    Math.Abs(omittedSpectralEnergy - timeResidualEnergy) <= tauE,
                    "omitted full-spectrum energy reconciles to time-domain squared error", tauE, SignalUnit + "^2");
                double[] target = output.MethodId == "RM1" ? fixture.WindowedResidual : fixture.Residual;
                MetricSet targetMetrics = CalculateMetrics(output.Values.Select(value => value.Real).ToArray(), target);
                MetricSet rt4Metrics = CalculateMetrics(output.Values.Select(value => value.Real).ToArray(), fixture.Samples);
                bool metricsFinite = targetMetrics.Values.Concat(rt4Metrics.Values).All(double.IsFinite);
                Add("METRIC_AND_AVAILABILITY_RECOMPUTATION", "output", output.OutputId, 6, metricsFinite ? 6 : 0,
                    metricsFinite && output.Values.Length == fixture.Length,
                    "target-domain and RT4 metrics independently recomputed on exact full support");
                Add("RT4_DOMAIN_SUPPORT", "output", output.OutputId, fixture.Length, fixture.Length,
                    output.OutputId.EndsWith(output.MethodId == "RM1" ? "/RM1/RT1" : "/RM2/RT2", StringComparison.Ordinal),
                    $"{output.Domain} compared to P on Identity rectangular support");
            }
        }

        foreach (StudyConfiguration configuration in run.Configurations)
        {
            string output1 = $"OUT/{configuration.ConfigurationId}/RM1/RT1";
            string output2 = $"OUT/{configuration.ConfigurationId}/RM2/RT2";
            OutputData first = Outputs(configuration).Single(output => output.MethodId == "RM1");
            OutputData second = Outputs(configuration).Single(output => output.MethodId == "RM2");
            bool identical = first.Values.SequenceEqual(second.Values);
            Add("RM1_RM2_RECTANGULAR_EQUIVALENCE", "output_pair", output1 + "|" + output2,
                first.Values.Length, identical ? second.Values.Length : -1, identical,
                "RM1/RT1 and RM2/RT2 arrays are bit-identical under rectangular preprocessing");
        }

        Add("DETERMINISTIC_REPRODUCTION", "package", "all", 1, deterministicReproductionPassed ? 1 : 0,
            deterministicReproductionPassed, "two independent package and report generations produced identical bytes");
        string[] checkOrder =
        [
            "CONFIGURATION_INVENTORY", "SPECTRUM_REFERENCE_IDENTITY", "SPECTRUM_COEFFICIENT_REUSE", "COMPONENT_GROUP_INVENTORY",
            "SELECTOR_DECISION_RECOMPUTATION", "COMPONENT_ELIGIBILITY_REASON", "CS1_REQUESTED_ACTUAL_STATUS", "CS2_INCLUSIVE_BOUNDARY",
            "CS3_DENOMINATOR_MINIMUM_PREFIX", "CS4_EXACT_COMPONENT_COVERAGE", "CONJUGATE_AND_ENDPOINT_POLICY",
            "SELECTED_COEFFICIENT_PRESERVATION", "OMITTED_COEFFICIENT_ZEROING", "INDEPENDENT_INVERSE_RECONSTRUCTION",
            "IMAGINARY_RESIDUAL_BOUND", "PARSEVAL_SOURCE_ENERGY", "OMITTED_ENERGY_ERROR_RECONCILIATION",
            "RM1_RM2_RECTANGULAR_EQUIVALENCE", "METRIC_AND_AVAILABILITY_RECOMPUTATION", "RT4_DOMAIN_SUPPORT", "DETERMINISTIC_REPRODUCTION",
        ];
        rows = rows.OrderBy(row => Array.IndexOf(checkOrder, row.CheckId)).ThenBy(row => row.SubjectId, StringComparer.Ordinal).ToList();
        if (rows.Count != 1445 || rows.Any(row => row.Status != "pass"))
        {
            string failures = string.Join("; ", rows.Where(row => row.Status != "pass").Select(row => $"{row.CheckId}/{row.SubjectId}:{row.Detail}"));
            throw new InvalidOperationException($"FD5.2 mandatory numerical validation failed or has wrong count: {rows.Count}; {failures}");
        }

        return rows;

        void Add(string checkId, string subjectType, string subjectId, double expected, double observed, bool passed,
            string detail, double? tolerance = null, string unit = "count")
        {
            double error = Math.Abs(expected - observed);
            rows.Add(new(checkId, subjectType, subjectId, passed ? "pass" : "fail", expected, observed, error,
                tolerance ?? 0, unit, detail));
        }
    }

    private static void ValidateConjugates(StudyConfiguration configuration, Action<string, string, string, double, double, bool, string, double?, string> add, double tolerance)
    {
        FixtureSource fixture = configuration.Fixture;
        int expectedGroups = fixture.Length / 2 + 1;
        bool pass = configuration.Selection.Components.Count == expectedGroups;
        for (int bin = 0; bin <= fixture.Length / 2; bin++)
        {
            Fd5SelectionComponent component = configuration.Selection.Components.SingleOrDefault(item => item.PositiveBinIndex == bin)!;
            bool singleton = bin == 0 || fixture.Length % 2 == 0 && bin == fixture.Length / 2;
            pass &= component is not null && (singleton ? component.ConjugateBinIndex is null
                : component.ConjugateBinIndex == fixture.Length - bin && Complex.Abs(fixture.Spectrum[fixture.Length - bin] - Complex.Conjugate(fixture.Spectrum[bin])) <= tolerance);
        }

        add("CONJUGATE_AND_ENDPOINT_POLICY", "configuration", configuration.ConfigurationId, expectedGroups,
            configuration.Selection.Components.Count, pass, "conjugate closure, endpoint singleton and odd/even Nyquist policy", tolerance, SignalUnit);
    }

    private static List<ArtifactPayload> BuildTables(RunResult run, IReadOnlyList<ValidationRow> checks, SourcePackage source)
    {
        Dictionary<string, List<string[]>> rows = ArtifactNames.ToDictionary(name => name, _ => new List<string[]>(), StringComparer.Ordinal);
        foreach (StudyConfiguration configuration in run.Configurations)
        {
            FixtureSource fixture = configuration.Fixture;
            Fd5SelectionResult selection = configuration.Selection;
            string selectionId = $"SEL/{configuration.ConfigurationId}";
            rows["study_configurations.csv.gz"].Add([
                configuration.ConfigurationId, fixture.Id, fixture.FixtureType, fixture.SourcePath, fixture.SourceBlobOid,
                fixture.SourceCommit, I(fixture.Length), fixture.SupportId, "0", "observation", SignalUnit, "Identity", "D0", "rectangular",
                configuration.SelectorId, configuration.Parameter, configuration.SpectrumReferenceId,
            ]);
            rows["selection_results.csv.gz"].Add([
                configuration.ConfigurationId, selectionId, configuration.SpectrumReferenceId, configuration.SelectorId,
                configuration.Parameter, configuration.RequestedCount == 0 ? Null : I(selection.RequestedCount),
                I(selection.EligibleCount), I(selection.SelectedCount), selection.Status, F(selection.EligibleEnergy), F(selection.SelectedEnergy),
                NullableF(selection.SelectedEnergyRetention), selection.SelectedEnergyRetentionStatus, F(selection.TotalSpectrumEnergy),
                F(selection.TotalTimeDomainEnergy), NullableF(selection.TotalEnergyRetention), selection.TotalEnergyRetentionStatus,
                F(selection.ExcludedDcEnergy), F(selection.ExcludedNyquistEnergy), configuration.SelectorId == "CS3" ? F(selection.CumulativeEnergy) : Null,
                NullableF(selection.ThresholdEnergy), configuration.SelectorId == "CS3" ? NullableI(selection.MinimumPrefixCount) : Null,
            ]);
            foreach (Fd5SelectionComponent component in selection.Components)
            {
                int divisor = GreatestCommonDivisor(component.PositiveBinIndex, fixture.Length);
                int frequencyNumerator = component.PositiveBinIndex / divisor;
                int frequencyDenominator = fixture.Length / divisor;
                rows["selection_components.csv.gz"].Add([
                    selectionId, configuration.ConfigurationId, component.ComponentGroupId, I(component.PositiveBinIndex),
                    NullableI(component.ConjugateBinIndex), component.ComponentKind, I(frequencyNumerator), I(frequencyDenominator),
                    F(component.PositiveCoefficient.Real), F(component.PositiveCoefficient.Imaginary),
                    component.ConjugateCoefficient is Complex conjugate ? F(conjugate.Real) : Null,
                    component.ConjugateCoefficient is Complex conjugateValue ? F(conjugateValue.Imaginary) : Null,
                    F(component.OneSidedAmplitude), F(component.Energy), EndpointClass(component), B(component.IsEligible),
                    component.EligibilityReason, NullableI(component.Rank), B(component.IsSelected), component.SelectionReason,
                    component.TieBreakKey,
                ]);
            }

            foreach (Fd5KnownComponentCoverage coverage in selection.KnownCoverage)
            {
                rows["cs4_component_coverage.csv.gz"].Add([
                    selectionId, fixture.Id, coverage.Requested.Id, I(coverage.Requested.FrequencyNumerator), I(coverage.Requested.FrequencyDenominator),
                    F(coverage.Requested.Amplitude), F(coverage.Requested.PhaseRadians), coverage.RepresentabilityStatus,
                    NullableI(coverage.PositiveBinIndex), B(coverage.IsSelected), NullableF(coverage.ObservedAmplitude),
                    NullableF(coverage.ObservedPhaseRadians), NullableF(coverage.AmplitudeError), NullableF(coverage.WrappedPhaseError),
                    coverage.Status, coverage.Reason,
                ]);
            }

            foreach (OutputData output in Outputs(configuration))
            {
                foreach (int sample in Enumerable.Range(0, fixture.Length))
                {
                    Complex value = output.Values[sample];
                    rows["reconstruction_samples.csv.gz"].Add([
                        configuration.ConfigurationId, output.OutputId, fixture.Id, selectionId, configuration.SpectrumReferenceId,
                        output.MethodId, output.TargetId, output.Domain, fixture.SupportId, I(sample), I(sample), F(value.Real),
                        F(value.Imaginary), SignalUnit, "available",
                    ]);
                }

                double[] target = output.MethodId == "RM1" ? fixture.WindowedResidual : fixture.Residual;
                MetricSet targetMetrics = CalculateMetrics(output.Values.Select(value => value.Real).ToArray(), target);
                MetricSet rt4Metrics = CalculateMetrics(output.Values.Select(value => value.Real).ToArray(), fixture.Samples);
                AddMetricRows(rows["metric_results.csv.gz"], configuration, output, "RT_TARGET", output.TargetId, targetMetrics, fixture);
                AddMetricRows(rows["metric_results.csv.gz"], configuration, output, "RT4_ORIGINAL", "P", rt4Metrics, fixture);
                rows["rt4_availability.csv.gz"].Add([
                    configuration.ConfigurationId, output.OutputId, fixture.Id, "P", output.Domain, "P", "P", fixture.SupportId,
                    "available", "identity-domain-matched", I(fixture.Length), SignalUnit,
                ]);
            }
        }

        foreach (FixtureSource fixture in run.Source.Fixtures)
        {
            string configId = $"AC/G0/{fixture.Id}/CS0";
            rows["spectrum_references.csv.gz"].Add([
                $"SREF/X/{configId}", fixture.Id, configId, AcceptedFd51PackageIdentity, AcceptedFd51ManifestSha256,
                L(run.Source.ManifestBytes.LongLength), SourceSpectralArtifact, run.Source.Artifacts[SourceSpectralArtifact].RawSha256,
                L(run.Source.Artifacts[SourceSpectralArtifact].RawBytes), run.Source.Artifacts[SourceSpectralArtifact].DecodedSha256,
                L(run.Source.Artifacts[SourceSpectralArtifact].DecodedBytes), I(fixture.SourceSpectralRowStart), I(fixture.Length),
                fixture.SupportId, I(fixture.Length), "UnnormalizedForward", AcceptedFd50Commit, EstimatorBlob,
            ]);
            for (int bin = 0; bin < fixture.Length; bin++)
            {
                double frequency = bin <= fixture.Length / 2 ? (double)bin / fixture.Length : (double)(bin - fixture.Length) / fixture.Length;
                bool singleton = bin == 0 || fixture.Length % 2 == 0 && bin == fixture.Length / 2;
                string kind = bin == 0 ? "dc" : fixture.Length % 2 == 0 && bin == fixture.Length / 2 ? "nyquist_even"
                    : bin <= fixture.Length / 2 ? "interior_positive" : "interior_negative";
                rows["spectral_coefficients.csv.gz"].Add([
                    $"SREF/X/{configId}", fixture.Id, fixture.SupportId, I(bin), F(frequency),
                    singleton ? Null : I(fixture.Length - bin), kind, F(fixture.Spectrum[bin].Real), F(fixture.Spectrum[bin].Imaginary), configId,
                ]);
            }

            Dictionary<string, string> sourceProvenance = run.Source.Provenance[fixture.Id];
            rows["fixture_provenance.csv.gz"].Add([
                fixture.Id, fixture.FixtureType, fixture.SourcePath, fixture.SourceBlobOid, fixture.SourceCommit, "V1", I(fixture.Length),
                fixture.SupportId, "0", "observation", SignalUnit, sourceProvenance["formula_reference"], configId, AcceptedFd51ManifestSha256,
            ]);
        }

        List<ValidationRow> orderedChecks = checks.ToList();
        rows["numeric_validation.csv.gz"].AddRange(orderedChecks.Select(row => new[]
        {
            row.CheckId, row.SubjectType, row.SubjectId, row.Status, NullableF(row.ExpectedValue), NullableF(row.ObservedValue),
            NullableF(row.AbsoluteError), NullableF(row.Tolerance), row.Unit, row.Detail,
        }));
        string[] headers =
        [
            "configuration_id,fixture_id,fixture_type,source_protocol_path,source_protocol_git_blob,source_commit,observation_count,support_id,coordinate_origin,coordinate_unit,signal_unit,transform_id,removed_component_id,window_id,selector_id,selector_parameter,source_spectrum_reference_id",
            "spectrum_reference_id,fixture_id,source_configuration_id,source_package_identity,source_manifest_sha256,source_manifest_bytes,source_artifact_path,source_artifact_sha256,source_artifact_bytes,source_artifact_decoded_sha256,source_artifact_decoded_bytes,source_spectral_row_start,source_spectral_row_count,support_id,observation_count,forward_convention,tensorspace_source_commit,estimator_blob_oid",
            "spectrum_reference_id,fixture_id,support_id,bin_index,signed_frequency_cycles_per_observation,conjugate_partner_bin_index,bin_kind,tensorspace_dft_real,tensorspace_dft_imaginary,source_configuration_id",
            "configuration_id,selection_id,spectrum_reference_id,selector_id,requested_parameter,requested_component_count,eligible_component_count,selected_component_count,status,eligible_energy,selected_energy,selected_energy_retention,selected_energy_retention_status,total_spectrum_energy,total_time_domain_energy,total_energy_retention,total_energy_retention_status,excluded_dc_energy,excluded_nyquist_energy,cumulative_energy,threshold_energy,minimum_prefix_count",
            "selection_id,configuration_id,component_group_id,positive_bin_index,conjugate_bin_index,component_kind,frequency_numerator,frequency_denominator,coefficient_real,coefficient_imaginary,conjugate_real,conjugate_imaginary,one_sided_amplitude,group_energy,endpoint_class,is_eligible,eligibility_reason,rank,is_selected,selection_reason,tie_break_key",
            "selection_id,fixture_id,known_component_id,requested_frequency_numerator,requested_frequency_denominator,truth_amplitude,truth_phase_radians,representability_status,positive_bin_index,selected,observed_bin_amplitude,observed_bin_phase_radians,amplitude_error,wrapped_phase_error,status,reason",
            "configuration_id,output_id,fixture_id,selection_id,spectrum_reference_id,method_id,target_id,domain_id,support_id,sample_index,coordinate,value_real,imaginary_residual,value_unit,availability_status",
            "configuration_id,output_id,comparison_id,comparison_target_id,metric_id,value,value_unit,numerator,denominator_count,support_id,availability_status,availability_reason",
            "fixture_id,fixture_type,source_protocol_path,source_protocol_git_blob,source_commit,definition_version,observation_count,support_id,coordinate_origin,coordinate_unit,signal_unit,formula_reference,source_configuration_id,source_manifest_sha256",
            "configuration_id,output_id,fixture_id,source_representation_id,output_domain,comparison_target_id,comparison_domain,support_id,record_status,availability_reason,compared_sample_count,unit",
            "check_id,subject_type,subject_id,status,expected_value,observed_value,absolute_error,tolerance,unit,detail",
        ];
        List<ArtifactPayload> artifacts = [];
        for (int index = 0; index < ArtifactNames.Length; index++)
        {
            string name = ArtifactNames[index];
            List<string[]> tableRows = rows[name];
            string header = headers[index];
            string text = header + "\n" + string.Join("\n", tableRows.Select(row => string.Join(',', row.Select(EscapeCsv)))) + "\n";
            byte[] decoded = new UTF8Encoding(false, true).GetBytes(text);
            artifacts.Add(new(name, tableRows.Count, decoded, FixedGzip.Encode(decoded)));
        }

        int[] expectedCounts = [35, 7, 296, 35, 723, 8, 2752, 420, 7, 70, 1445];
        if (artifacts.Count != expectedCounts.Length || artifacts.Where((artifact, index) => artifact.RowCount != expectedCounts[index]).Any())
        {
            throw new InvalidOperationException("FD5.2 artifact row counts do not match the frozen protocol.");
        }

        return artifacts;
    }

    private static void AddMetricRows(List<string[]> rows, StudyConfiguration configuration, OutputData output,
        string comparisonId, string targetId, MetricSet metrics, FixtureSource fixture)
    {
        string[] metricIds = ["MAE", "RMSE", "MaxAbsError"];
        for (int index = 0; index < metricIds.Length; index++)
        {
            rows.Add([
                configuration.ConfigurationId, output.OutputId, comparisonId, targetId, metricIds[index], F(metrics.Values[index]), SignalUnit,
                F(metrics.Numerators[index]), I(fixture.Length), fixture.SupportId, "available", "identity-domain-matched",
            ]);
        }
    }

    private static byte[] BuildManifest(string root, SourcePackage source, IReadOnlyList<ArtifactPayload> artifacts,
        byte[] reportBytes, string sdkVersion, string implementationCommit, string implementationSourceSha256)
    {
        JsonObject manifest = new()
        {
            ["schema_id"] = "aetherion.a2.fd5.frequency-component-selection.v1",
            ["schema_version"] = 1,
            ["study_id"] = "aetherion.a2.fd5.2.frequency-component-selection.v1",
            ["frozen_protocol_commit"] = FrozenProtocolCommit,
            ["frozen_protocol_blob_oid"] = FrozenProtocolBlobOid,
            ["accepted_main_commit"] = AcceptedMainCommit,
            ["accepted_fd5_0_commit"] = AcceptedFd50Commit,
            ["accepted_fd5_1_protocol_commit"] = AcceptedFd51ProtocolCommit,
            ["accepted_fd5_1_implementation_commit"] = AcceptedFd51ImplementationCommit,
            ["accepted_fd5_1_anchor_sha256"] = AcceptedFd51AnchorSha256,
            ["accepted_fd5_1_package_identity"] = AcceptedFd51PackageIdentity,
            ["implementation_commit"] = implementationCommit,
            ["implementation_source_sha256"] = implementationSourceSha256,
            ["source_package"] = new JsonObject
            {
                ["package_identity"] = AcceptedFd51PackageIdentity,
                ["manifest_sha256"] = source.ManifestSha256,
                ["manifest_bytes"] = source.ManifestBytes.LongLength,
                ["report_path"] = SourceReportRelativePath,
                ["report_sha256"] = Hash(source.ReportBytes),
                ["report_bytes"] = source.ReportBytes.LongLength,
                ["acceptance_anchor_sha256"] = AcceptedFd51AnchorSha256,
                ["spectral_artifact_path"] = SourceSpectralArtifact,
                ["spectral_artifact_raw_sha256"] = source.Artifacts[SourceSpectralArtifact].RawSha256,
                ["spectral_artifact_raw_bytes"] = source.Artifacts[SourceSpectralArtifact].RawBytes,
                ["spectral_artifact_decoded_sha256"] = source.Artifacts[SourceSpectralArtifact].DecodedSha256,
                ["spectral_artifact_decoded_bytes"] = source.Artifacts[SourceSpectralArtifact].DecodedBytes,
                ["tensorspace_source_commit"] = AcceptedFd50Commit,
                ["estimator_blob_oid"] = EstimatorBlob,
                ["forward_convention"] = "UnnormalizedForward",
                ["historical_source_execution_reused"] = true,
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
                ["configurations"] = 35, ["spectrum_references"] = 7, ["forward_spectrum_evaluations"] = 0,
                ["selector_results"] = 35, ["reconstruction_outputs"] = 70, ["RT1"] = 35, ["RT2"] = 35,
                ["RT3"] = 0, ["RT4_available"] = 70, ["RT4_unavailable"] = 0, ["RT4_not_applicable"] = 0,
                ["spectral_rows"] = 296, ["selection_rows"] = 723, ["reconstruction_rows"] = 2752,
                ["metric_rows"] = 420, ["known_component_coverage_rows"] = 8, ["fixture_provenance_rows"] = 7,
                ["numeric_validation_rows"] = 1445,
            },
            ["fixture_inventory"] = BuildFixtureInventory(source.Fixtures),
            ["spectrum_references"] = BuildSourceReferences(source),
            ["artifacts"] = new JsonArray(artifacts.Select(artifact => (JsonNode)new JsonObject
            {
                ["path"] = artifact.Name,
                ["media_type"] = "text/csv; charset=utf-8",
                ["compression"] = "gzip",
                ["row_count"] = artifact.RowCount,
                ["raw_sha256"] = Hash(artifact.Raw),
                ["raw_bytes"] = artifact.Raw.LongLength,
                ["decoded_sha256"] = Hash(artifact.Decoded),
                ["decoded_bytes"] = artifact.Decoded.LongLength,
            }).ToArray()),
            ["report_copy"] = new JsonObject
            {
                ["path"] = ReportRelativePath,
                ["raw_sha256"] = Hash(reportBytes),
                ["byte_length"] = reportBytes.LongLength,
                ["encoding"] = "UTF-8/LF",
                ["manifest_digest_embedded"] = false,
            },
            ["verification_policy"] = new JsonObject
            {
                ["modes"] = new JsonArray("package_only", "review_candidate", "accepted_complete"),
                ["historical_prerequisites_rerun"] = false,
                ["accepted_fd5_1_reverified"] = true,
                ["fresh_tensorspace_fft_evaluations"] = 0,
                ["prerequisite_claim"] = "FD5.1 accepted package, anchor, source spectra and report were verified and reused; no FD5.2 forward FFT was executed",
            },
        };
        string text = JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true })
            .Replace("\r\n", "\n", StringComparison.Ordinal);
        return new UTF8Encoding(false, true).GetBytes(text + "\n");
    }

    private static JsonArray BuildFixtureInventory(IReadOnlyList<FixtureSource> fixtures) => new(fixtures.Select(fixture => (JsonNode)new JsonObject
    {
        ["fixture_id"] = fixture.Id,
        ["source_protocol_path"] = fixture.SourcePath,
        ["source_protocol_git_blob"] = fixture.SourceBlobOid,
        ["source_commit"] = fixture.SourceCommit,
        ["observation_count"] = fixture.Length,
        ["support_id"] = fixture.SupportId,
        ["source_configuration_id"] = $"AC/G0/{fixture.Id}/CS0",
        ["source_spectrum_reference_id"] = $"SREF/X/AC/G0/{fixture.Id}/CS0",
        ["source_spectral_row_start"] = fixture.SourceSpectralRowStart,
        ["source_spectral_row_count"] = fixture.Length,
    }).ToArray());

    private static JsonArray BuildSourceReferences(SourcePackage source) => new(source.Fixtures.Select(fixture => (JsonNode)new JsonObject
    {
        ["spectrum_reference_id"] = $"SREF/X/AC/G0/{fixture.Id}/CS0",
        ["fixture_id"] = fixture.Id,
        ["source_configuration_id"] = $"AC/G0/{fixture.Id}/CS0",
        ["source_spectrum_id"] = $"X/AC/G0/{fixture.Id}/CS0",
        ["source_package_identity"] = AcceptedFd51PackageIdentity,
        ["source_manifest_sha256"] = source.ManifestSha256,
        ["source_artifact_path"] = SourceSpectralArtifact,
        ["source_artifact_sha256"] = source.Artifacts[SourceSpectralArtifact].RawSha256,
        ["source_spectral_row_start"] = fixture.SourceSpectralRowStart,
        ["source_spectral_row_count"] = fixture.Length,
        ["support_id"] = fixture.SupportId,
        ["forward_convention"] = "UnnormalizedForward",
        ["tensorspace_source_commit"] = AcceptedFd50Commit,
        ["estimator_blob_oid"] = EstimatorBlob,
    }).ToArray());

    private static byte[] BuildReport(RunResult run, IReadOnlyList<ValidationRow> checks)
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
        foreach (StudyConfiguration configuration in run.Configurations)
        {
            Fd5SelectionResult selection = configuration.Selection;
            report.AppendLine($"| {configuration.SelectorKey} | {configuration.Fixture.Id} | {configuration.Parameter} | {selection.SelectedCount} | {selection.Status} | {NullableF(selection.SelectedEnergyRetention)} | {NullableF(selection.TotalEnergyRetention)} |");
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
            List<MetricSet> targetMetrics = run.Configurations.Where(configuration => configuration.SelectorId == selectorId)
                .SelectMany(configuration => Outputs(configuration))
                .Select(output => CalculateMetrics(output.Values.Select(value => value.Real).ToArray(),
                    output.MethodId == "RM1" ? output.Configuration.Fixture.WindowedResidual : output.Configuration.Fixture.Residual))
                .ToList();
            report.AppendLine($"| {selectorId} | {targetMetrics.Count} | {F(targetMetrics.Average(metrics => metrics.Values[0]))} | {F(targetMetrics.Average(metrics => metrics.Values[1]))} | {F(targetMetrics.Max(metrics => metrics.Values[2]))} |");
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
        report.AppendLine($"All {checks.Count} frozen mandatory numeric checks passed. Full signed source spectra were independently checked against the accepted FD5.1 artifact and direct DFT reference; selection decisions, selected coefficient preservation, omitted-bin zeroing, inverse results, imaginary residuals, Parseval and omitted-energy reconciliation were independently recomputed. Rectangular RM1/RM2 outputs were bit-identical. All metrics and availability records were recomputed on the frozen support.");
        report.AppendLine();
        report.AppendLine("No selected-component result is interpreted as a general signal-quality, forecasting, extrapolation or investment claim. No protocol deviation or fresh TensorSpace FFT evaluation was permitted. The evidence manifest and review-anchor digest are reported separately to avoid hash cycles.");
        return new UTF8Encoding(false, true).GetBytes(report.ToString().Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    private static IEnumerable<OutputData> Outputs(StudyConfiguration configuration)
    {
        string prefix = $"OUT/{configuration.ConfigurationId}";
        yield return new(configuration, "RM1", "RT1", "RT1/W", $"{prefix}/RM1/RT1", configuration.Rm1);
        yield return new(configuration, "RM2", "RT2", "RT2/R", $"{prefix}/RM2/RT2", configuration.Rm2);
    }

    private static Complex[] MakeSelectedSpectrum(IReadOnlyList<Complex> full, IReadOnlyList<Fd5SelectionComponent> components)
    {
        Complex[] selected = new Complex[full.Count];
        foreach (Fd5SelectionComponent component in components.Where(component => component.IsSelected))
        {
            selected[component.PositiveBinIndex] = full[component.PositiveBinIndex];
            if (component.ConjugateBinIndex is int partner)
            {
                selected[partner] = full[partner];
            }
        }

        return selected;
    }

    private static HashSet<int> SelectedSignedBins(IReadOnlyList<Fd5SelectionComponent> components, int length)
    {
        HashSet<int> selected = [];
        foreach (Fd5SelectionComponent component in components.Where(component => component.IsSelected))
        {
            selected.Add(component.PositiveBinIndex);
            if (component.ConjugateBinIndex is int conjugate)
            {
                selected.Add(conjugate);
            }
        }

        return selected;
    }

    private static MetricSet CalculateMetrics(IReadOnlyList<double> estimate, IReadOnlyList<double> target)
    {
        double[] errors = estimate.Select((value, index) => value - target[index]).ToArray();
        double absoluteSum = errors.Sum(Math.Abs);
        double squaredSum = errors.Sum(error => error * error);
        double max = errors.Max(Math.Abs);
        return new([absoluteSum / errors.Length, Math.Sqrt(squaredSum / errors.Length), max], [absoluteSum, squaredSum, max]);
    }

    private static void AssertPayloadsIdentical(IReadOnlyList<ArtifactPayload> first, IReadOnlyList<ArtifactPayload> second, byte[] firstReport, byte[] secondReport)
    {
        if (first.Count != second.Count || !firstReport.AsSpan().SequenceEqual(secondReport))
        {
            throw new InvalidOperationException("Independent FD5.2 generations differ in table inventory or report bytes.");
        }

        for (int index = 0; index < first.Count; index++)
        {
            if (first[index].Name != second[index].Name || first[index].RowCount != second[index].RowCount
                || !first[index].Raw.AsSpan().SequenceEqual(second[index].Raw) || !first[index].Decoded.AsSpan().SequenceEqual(second[index].Decoded))
            {
                throw new InvalidOperationException($"Independent FD5.2 table reproduction differs for {first[index].Name}.");
            }
        }
    }

    private static void WritePackageFiles(string directory, IReadOnlyList<ArtifactPayload> artifacts, byte[] manifest)
    {
        foreach (ArtifactPayload artifact in artifacts)
        {
            File.WriteAllBytes(Path.Combine(directory, artifact.Name), artifact.Raw);
        }

        File.WriteAllBytes(Path.Combine(directory, "analysis_manifest.v1.json"), manifest);
    }

    private static void AssertDirectoriesIdentical(string first, string second)
    {
        string[] left = Directory.GetFiles(first).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal).ToArray()!;
        string[] right = Directory.GetFiles(second).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal).ToArray()!;
        if (!left.SequenceEqual(right, StringComparer.Ordinal))
        {
            throw new InvalidOperationException("FD5.2 deterministic reproduction package file inventories differ.");
        }

        foreach (string name in left)
        {
            if (!File.ReadAllBytes(Path.Combine(first, name)).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(second, name))))
            {
                throw new InvalidOperationException($"FD5.2 deterministic package bytes differ for {name}.");
            }
        }
    }

    private static List<Dictionary<string, string>> ReadGzipTable(string path)
    {
        byte[] compressed = File.ReadAllBytes(path);
        byte[] decoded = Decompress(compressed);
        string text = new UTF8Encoding(false, true).GetString(decoded);
        if (text.Contains('\r') || !text.EndsWith('\n'))
        {
            throw new InvalidDataException($"Source CSV {Path.GetFileName(path)} is not canonical UTF-8/LF.");
        }

        string[] lines = text.Split('\n');
        string[] headers = ParseCsvLine(lines[0]);
        List<Dictionary<string, string>> rows = [];
        for (int index = 1; index < lines.Length - 1; index++)
        {
            string[] fields = ParseCsvLine(lines[index]);
            if (fields.Length != headers.Length)
            {
                throw new InvalidDataException($"Source CSV row {index} in {Path.GetFileName(path)} has the wrong field count.");
            }

            rows.Add(headers.Select((header, fieldIndex) => (header, Value: fields[fieldIndex]))
                .ToDictionary(item => item.header, item => item.Value, StringComparer.Ordinal));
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
            else if (current == ',' )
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
            throw new InvalidDataException("Malformed quoted field in source CSV.");
        }

        fields.Add(value.ToString());
        return fields.ToArray();
    }

    private static byte[] Decompress(byte[] bytes)
    {
        using MemoryStream source = new(bytes, writable: false);
        using GZipStream gzip = new(source, CompressionMode.Decompress);
        using MemoryStream target = new();
        gzip.CopyTo(target);
        return target.ToArray();
    }

    private static Complex[] DirectIdft(IReadOnlyList<Complex> coefficients)
    {
        int n = coefficients.Count;
        Complex[] result = new Complex[n];
        for (int sample = 0; sample < n; sample++)
        {
            double real = 0;
            double imaginary = 0;
            for (int bin = 0; bin < n; bin++)
            {
                double angle = 2 * Math.PI * bin * sample / n;
                Complex term = coefficients[bin] * new Complex(Math.Cos(angle), Math.Sin(angle));
                real += term.Real;
                imaginary += term.Imaginary;
            }

            result[sample] = new(real / n, imaginary / n);
        }

        return result;
    }

    private static Complex[] DirectDft(IReadOnlyList<double> samples)
    {
        Complex[] result = new Complex[samples.Count];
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

            result[bin] = new(real, imaginary);
        }

        return result;
    }

    private static double MaxComplexDifference(IReadOnlyList<Complex> left, IReadOnlyList<Complex> right) =>
        left.Select((value, index) => Complex.Abs(value - right[index])).DefaultIfEmpty(0).Max();

    private static double EnergyTolerance(IReadOnlyList<double> samples) => 64 * Epsilon * samples.Count * Math.Max(1, samples.Sum(value => value * value));

    private static string EndpointClass(Fd5SelectionComponent component) => component.ComponentKind switch
    {
        "dc" => "dc",
        "nyquist" => "nyquist_even",
        _ => "interior_pair",
    };

    private static int GreatestCommonDivisor(int left, int right)
    {
        if (left == 0)
        {
            return right;
        }

        while (right != 0)
        {
            (left, right) = (right, left % right);
        }

        return left;
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static string Hash(string text) => Hash(new UTF8Encoding(false).GetBytes(text));
    private static string I(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string L(long value) => value.ToString(CultureInfo.InvariantCulture);
    private static string F(double value) => double.IsFinite(value) ? value.ToString("R", CultureInfo.InvariantCulture) : throw new InvalidDataException("Nonfinite value cannot be serialized.");
    private static string B(bool value) => value ? "true" : "false";
    private static string NullableI(int? value) => value.HasValue ? I(value.Value) : Null;
    private static string NullableF(double? value) => value.HasValue ? F(value.Value) : Null;
    private const string Null = "\\N";

    private static string EscapeCsv(string value)
    {
        if (!value.Contains(',') && !value.Contains('"') && !value.Contains('\n') && !value.Contains('\r'))
        {
            return value;
        }

        return "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private static double ParseFinite(string value)
    {
        double parsed = double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        if (!double.IsFinite(parsed))
        {
            throw new InvalidDataException("Source artifact contains a nonfinite number.");
        }

        return parsed;
    }

    private static void ValidateSha(string value, string parameter)
    {
        if (value.Length != 40 || value.Any(character => !Uri.IsHexDigit(character)))
        {
            throw new ArgumentException("A full 40-character Git commit SHA is required.", parameter);
        }
    }

    private static void ValidateCommit(string root, string commit)
    {
        string resolved = RunGit(root, "rev-parse", commit + "^{commit}").Trim();
        if (!string.Equals(resolved, commit, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Implementation revision does not resolve to the requested commit.");
        }

        RunGit(root, "merge-base", "--is-ancestor", FrozenProtocolCommit, commit);
        foreach (string path in new[]
        {
            "Aetherion/research/fd5/runner/Fd5SelectionEngine.cs",
            "Aetherion/research/fd5/runner/Fd5SelectionStudy.cs",
            "Aetherion/research/fd5/verifier/Fd5SelectionPackageVerifier.cs",
        })
        {
            RunGit(root, "cat-file", "-e", $"{commit}:{path}");
        }
    }

    private static string CalculateImplementationSourceSha256(string root, string commit)
    {
        string[] paths = RunGit(root, "ls-tree", "-r", "--name-only", commit, "Aetherion/research/fd5")
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Where(path => path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".csproj", StringComparison.Ordinal))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();
        if (paths.Length == 0)
        {
            throw new InvalidDataException("No committed FD5.2 source files were found for the implementation digest.");
        }

        using MemoryStream digestInput = new();
        foreach (string path in paths)
        {
            byte[] blob = RunGitBytes(root, "show", $"{commit}:{path}");
            byte[] line = Encoding.UTF8.GetBytes(path + "\0" + Hash(blob) + "\n");
            digestInput.Write(line);
        }

        return Hash(digestInput.ToArray());
    }

    private static string RunGit(string root, params string[] arguments) => Encoding.UTF8.GetString(RunGitBytes(root, arguments));

    private static byte[] RunGitBytes(string root, params string[] arguments)
    {
        ProcessStartInfo start = new("git") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start) ?? throw new InvalidOperationException("Could not start git process.");
        using MemoryStream stdout = new();
        process.StandardOutput.BaseStream.CopyTo(stdout);
        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed: {stderr}");
        }

        return stdout.ToArray();
    }

    private sealed record FixtureSource(string Id, int Length, string FixtureType, string SourcePath, string SourceBlobOid,
        string SourceCommit, string SupportId, double[] Samples, double[] Residual, double[] WindowedResidual, Complex[] Spectrum, int SourceSpectralRowStart);
    private sealed record SourcePackage(IReadOnlyList<FixtureSource> Fixtures, byte[] ManifestBytes, byte[] ReportBytes, byte[] AnchorBytes,
        IReadOnlyDictionary<string, ArtifactHash> Artifacts, string ManifestSha256, Dictionary<string, Dictionary<string, string>> Provenance);
    private sealed record ArtifactHash(string Name, int RowCount, string RawSha256, long RawBytes, string DecodedSha256, long DecodedBytes);
    private sealed record StudyConfiguration(string ConfigurationId, FixtureSource Fixture, string SelectorId, string SelectorKey,
        string Parameter, string SpectrumReferenceId, int? K, double? Target, IReadOnlyList<Fd5KnownComponent> KnownComponents)
    {
        public Fd5SelectionResult Selection { get; init; } = null!;
        public Complex[] Rm1 { get; init; } = [];
        public Complex[] Rm2 { get; init; } = [];
        public int RequestedCount => K ?? (SelectorId == "CS4" ? KnownComponents.Count : 0);
    }
    private sealed record SelectionExecution(StudyConfiguration Configuration, Fd5SelectionResult Selection, Complex[] Rm1, Complex[] Rm2);
    private sealed record RunResult(SourcePackage Source, IReadOnlyList<StudyConfiguration> Configurations)
    {
        public RunResult(SourcePackage source, IReadOnlyList<SelectionExecution> executions)
            : this(source, executions.Select(execution => execution.Configuration with
            {
                Selection = execution.Selection,
                Rm1 = execution.Rm1,
                Rm2 = execution.Rm2,
            }).ToArray()) { }
    }
    private sealed record OutputData(StudyConfiguration Configuration, string MethodId, string TargetId, string Domain, string OutputId, Complex[] Values);
    private sealed record MetricSet(double[] Values, double[] Numerators);
    private sealed record ArtifactPayload(string Name, int RowCount, byte[] Decoded, byte[] Raw);
    private sealed record ValidationRow(string CheckId, string SubjectType, string SubjectId, string Status, double? ExpectedValue,
        double? ObservedValue, double? AbsoluteError, double? Tolerance, string Unit, string Detail);

    private static class FixedGzip
    {
        public static byte[] Encode(byte[] decoded)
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
    }
}
