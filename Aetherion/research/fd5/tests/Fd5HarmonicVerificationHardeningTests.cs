using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Aetherion.FD5.Runner;
using Aetherion.FD5.Verifier;

namespace Aetherion.FD5.Tests;

public sealed class Fd5HarmonicVerificationHardeningTests
{
    [Theory]
    [InlineData("check_id")]
    [InlineData("subject_type")]
    [InlineData("subject_id")]
    [InlineData("status")]
    [InlineData("expected_value")]
    [InlineData("observed_value")]
    [InlineData("absolute_error")]
    [InlineData("tolerance")]
    [InlineData("unit")]
    [InlineData("detail")]
    public void NumericReconciliationRejectsEveryChangedRecordField(string field)
    {
        Fd5HarmonicDiagnosticsPackageVerifier.NumericValidationRecord expected = new(
            "FRESH_DFT_RECONCILIATION", "spectrum", "SP/FRESH/AC/G1/C03/PER-HANN/CS0",
            "pass", 0, 0, 0, 1e-12, "arbitrary-signal-unit", "direct DFT reference for C03/config");
        Dictionary<string, string> actual = AsRow(expected);
        actual[field] = field switch
        {
            "status" => "fail",
            "check_id" or "subject_type" or "subject_id" or "unit" or "detail" => "tampered",
            "expected_value" => "1",
            "observed_value" => "1",
            "absolute_error" => "0.5",
            "tolerance" => "0.5",
            _ => "\\N",
        };

        Assert.Throws<InvalidDataException>(() => Fd5HarmonicDiagnosticsPackageVerifier.VerifyNumericRowsAgainstReconstruction(
            [actual], [expected]));
    }

    [Fact]
    public void ReboundArtifactAndManifestHashesDoNotAuthorizeAlteredNumericRows()
    {
        Fd5HarmonicDiagnosticsPackageVerifier.NumericValidationRecord expected = new(
            "FRESH_DFT_RECONCILIATION", "spectrum", "SP/FRESH/AC/G1/C03/PER-HANN/CS0",
            "pass", 0, 0, 0, 1e-12, "arbitrary-signal-unit", "direct DFT reference for C03/config");
        Dictionary<string, string> actual = AsRow(expected);
        actual["observed_value"] = "1E-14";
        actual["absolute_error"] = "1E-14";
        byte[] reboundArtifact = Encoding.UTF8.GetBytes(string.Join(',', actual.Values));
        string reboundArtifactHash = Convert.ToHexString(SHA256.HashData(reboundArtifact)).ToLowerInvariant();
        byte[] reboundManifest = JsonSerializer.SerializeToUtf8Bytes(new { numeric_artifact_sha256 = reboundArtifactHash });
        using JsonDocument manifest = JsonDocument.Parse(reboundManifest);

        Assert.Equal(reboundArtifactHash, manifest.RootElement.GetProperty("numeric_artifact_sha256").GetString());
        Assert.Throws<InvalidDataException>(() => Fd5HarmonicDiagnosticsPackageVerifier.VerifyNumericRowsAgainstReconstruction(
            [actual], [expected]));
    }

    [Fact]
    public void NumericReconciliationRejectsReorderedAndMissingRows()
    {
        Fd5HarmonicDiagnosticsPackageVerifier.NumericValidationRecord first = new(
            "CONFIGURATION_INVENTORY", "configuration", "AC/G1/C03/PER-HANN/CS0", "pass", 1, 1, 0, 0, "count", "frozen tuple");
        Fd5HarmonicDiagnosticsPackageVerifier.NumericValidationRecord second = first with
        {
            SubjectId = "AC/G1/C03/PER-HAMM/CS0",
        };
        List<Dictionary<string, string>> rows = [AsRow(second), AsRow(first)];

        Assert.Throws<InvalidDataException>(() => Fd5HarmonicDiagnosticsPackageVerifier.VerifyNumericRowsAgainstReconstruction(
            rows, [first, second]));
        Assert.Throws<InvalidDataException>(() => Fd5HarmonicDiagnosticsPackageVerifier.VerifyNumericRowsAgainstReconstruction(
            [AsRow(first)], [first, second]));
    }

    [Theory]
    [InlineData("changed-count")]
    [InlineData("omitted-limitation")]
    [InlineData("unsupported-statement")]
    public void CanonicalReportRejectsReboundReportHash(string mutation)
    {
        Dictionary<string, List<Dictionary<string, string>>> tables = CreateReportTables();
        byte[] canonical = Fd5HarmonicDiagnosticsPackageVerifier.BuildCanonicalReport(tables);
        byte[] changed = mutation switch
        {
            "changed-count" => Replace(canonical, "| New configurations | 7 |", "| New configurations | 8 |"),
            "omitted-limitation" => Replace(canonical,
                "- FD4 L10–L13 source CSV digests and coordinate/warm-up mappings were checked against the frozen source pins; the external CP2.4 scope artifact remains unavailable in this checkout, so no claim is made that the full historical FD4 verifier was rerun.\n",
                string.Empty),
            "unsupported-statement" => Replace(canonical,
                "The package is eligible only for architectural review.",
                "The package is accepted-complete and eligible for publication. The package is eligible only for architectural review."),
            _ => throw new ArgumentOutOfRangeException(nameof(mutation)),
        };
        using JsonDocument manifestDocument = CreateManifest(changed);

        Assert.Throws<InvalidDataException>(() => Fd5HarmonicDiagnosticsPackageVerifier.VerifyReport(
            manifestDocument.RootElement, changed, tables));
    }

    [Fact]
    public void CanonicalReportAcceptsExactBytesAndRejectsChangedNumericalClaimAfterHashRebinding()
    {
        Dictionary<string, List<Dictionary<string, string>>> tables = CreateReportTables();
        byte[] canonical = Fd5HarmonicDiagnosticsPackageVerifier.BuildCanonicalReport(tables);
        Assert.Contains("TensorSpace source revision: `d8e3257a8a99138058b7a21653c8655884f2f078`.", Encoding.UTF8.GetString(canonical), StringComparison.Ordinal);
        using JsonDocument validManifest = CreateManifest(canonical);
        Fd5HarmonicDiagnosticsPackageVerifier.VerifyReport(validManifest.RootElement, canonical, tables);

        byte[] changed = Replace(canonical, "| Method outputs | 3 |", "| Method outputs | 4 |");
        using JsonDocument reboundManifest = CreateManifest(changed);
        Assert.Throws<InvalidDataException>(() => Fd5HarmonicDiagnosticsPackageVerifier.VerifyReport(
            reboundManifest.RootElement, changed, tables));
    }

    [Fact]
    public void CausalWarmupUsesOnlyActualPrecedingSamplesWithoutWrappingOrLookingAhead()
    {
        double[] samples = [5, 7, 11, 13, 17];
        double[] warmup = [101, 103, 107, 109];

        double[] ma2 = Fd5HarmonicFixtureVerifier.SmoothForTesting(samples, warmup, 2);
        double[] ma5 = Fd5HarmonicFixtureVerifier.SmoothForTesting(samples, warmup, 5);

        Assert.Equal(57, ma2[0]);
        Assert.Equal((101 + 103 + 107 + 109 + 5) / 5d, ma5[0]);
        Assert.NotEqual((samples[^1] + samples[0]) / 2d, ma2[0]);
        Assert.NotEqual((samples[0] + samples[1] + samples[2] + samples[3] + samples[4]) / 5d, ma5[0]);
        Assert.Throws<InvalidDataException>(() => Fd5HarmonicFixtureVerifier.VerifySeries(
            new Dictionary<string, Dictionary<int, double>>
            {
                ["S"] = new[] { 56d, 6, 9, 12, 15 }
                    .Select((value, index) => (value, index)).ToDictionary(item => item.index, item => item.value),
            },
            "S", ma2, "synthetic/wrong-warmup", samples));
    }

    [Theory]
    [InlineData("L10", "898b8c0b7346ee70b851336f67af0ca428d92a0689e6695fb2c5c36ac32b21c1", "aetherion.a1.historical-import.v1:d486b370fa8064cdd69a51171149423c235d23100f4448d256316efe67a5ed18", "aetherion.a2.segmented-manifest.v1:faccfdf8f7a36ec4281323435bb2df0a0dc02c4826c2435e931ccc10d56daa3f", "e42a87fffeb633867776ad855ffb4c947fe68b72fb4208747d637322291ad301")]
    [InlineData("L11", "ad3413a6962af02dcf6853237376f268153adaeca706578a309e73c3d0e526be", "aetherion.a1.historical-import.v1:dcaea9d02e9e14f081ccb16b98143fd08a036ac0f354c44eef243e388cd3ff27", "aetherion.a2.segmented-manifest.v1:df0d509fb8208bee00bb98d4547ac836b166b06f97bf3401d4bb7104b1301305", "d6598f494404685a824025f037df84a905eb2dfc890bebd5e2796bcc5974937c")]
    [InlineData("L12", "0ad97b52fa9cf508883c7a286e3808469e82b28a033cba87c53e1beb7e23583c", "aetherion.a1.historical-import.v1:ed9fce4569802037515d8065bed0a08f2e8afc427851aa51bc0e563e4f480e5d", "aetherion.a2.segmented-manifest.v1:fdedf30fae1cc3f6623354c38f5d7b1199104690ed9324959021cb94453733e2", "597160da503bc84d778760bf95b3c5400b633671ab210988cee11def5d81abaa")]
    [InlineData("L13", "70613003243a66dfe36ce9edd3dd00368c305e1bde6f7b8311949e6cb8557469", "aetherion.a1.historical-import.v1:88e8d80edb0ad3b2e5da2776747579020ae72ea95cafd28646e15b726400601a", "aetherion.a2.segmented-manifest.v1:78a8fb7f1e5d71a60289d811b29ce2a1721641af1f687c5345674e6e925bcf3d", "ae41281e155d359d2d1852f54fe0786951fbb2d03ffece93c099609fe3c60882")]
    public void AcceptedObservedFixtureLoadsExactPinnedSourceAndHistoricalSupport(
        string fixtureId,
        string expectedCsvSha256,
        string datasetIdentity,
        string segmentedManifestIdentity,
        string segmentedManifestSha256)
    {
        string root = FindRepositoryRoot();
        string relativePath = $"{Fd5HarmonicFixtureVerifier.AcceptedObservedFixtureDirectory}/{fixtureId}.csv";
        byte[] raw = File.ReadAllBytes(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        Assert.Equal(expectedCsvSha256, Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant());

        (int coordinateOrigin, string formulaReference, string sourceManifestSha256, double[] values, double[] warmup) =
            Fd5HarmonicFixtureVerifier.LoadObservedFixtureForTesting(root, fixtureId);
        Assert.Equal(400, coordinateOrigin);
        Assert.Equal(32, values.Length);
        Assert.Equal(4, warmup.Length);
        Assert.Equal("e8db810cf7142c0e050a8906d1deaa1296d1bcd845bfc2ee65cb78bd4c2f7ab2", sourceManifestSha256);
        Assert.Equal($"FD4/{fixtureId};source_identity={datasetIdentity};segmented_manifest={segmentedManifestIdentity}:{segmentedManifestSha256}", formulaReference);

        string[] lines = new UTF8Encoding(false, true).GetString(raw).Split('\n');
        for (int coordinate = 396; coordinate < 400; coordinate++)
        {
            string[] fields = lines[coordinate + 1].Split(',');
            Assert.Equal($"aetherion.synthetic.long-window.v1:{coordinate:D4}", fields[8]);
            Assert.Equal(double.Parse(fields[4], System.Globalization.CultureInfo.InvariantCulture), warmup[coordinate - 396]);
        }

        IReadOnlyDictionary<string, string> verified = Fd5HarmonicFixtureVerifier.VerifyAcceptedObservedSources(root);
        Assert.Equal(expectedCsvSha256, verified[fixtureId]);
    }

    [Fact]
    public void AcceptedObservedSourcePreflightRejectsMissingFixture()
    {
        using TemporaryDirectory temporary = new();
        CopyObservedFixtures(temporary.Path, missingFixture: "L13");

        Assert.ThrowsAny<IOException>(() => Fd5HarmonicFixtureVerifier.VerifyAcceptedObservedSources(temporary.Path));
    }

    [Fact]
    public void AcceptedObservedSourcePreflightRejectsModifiedFixture()
    {
        using TemporaryDirectory temporary = new();
        CopyObservedFixtures(temporary.Path, modifiedFixture: "L12");

        Assert.Throws<InvalidDataException>(() => Fd5HarmonicFixtureVerifier.VerifyAcceptedObservedSources(temporary.Path));
    }

    [Fact]
    public void IndependentFixtureVerifierRejectsIncorrectAcceptedSourceAssociation()
    {
        const string fixtureId = "L10";
        string root = FindRepositoryRoot();
        Dictionary<string, string> provenance = new(StringComparer.Ordinal)
        {
            ["fixture_type"] = "accepted_observed",
            ["source_protocol_path"] = "Aetherion/docs/evidence/FD4/EXPECTATIONS_V1.md",
            ["source_protocol_git_blob"] = "eda30b1b5a426d77a849ddeb3d1eeef07892eb09",
            ["source_commit"] = "3a4e119da391440dcbf873a6fda86f64d5e168c6",
            ["definition_version"] = "FD4-V1",
            ["observation_count"] = "32",
            ["support_id"] = "SUP/L10/N32/ORIGIN400",
            ["coordinate_origin"] = "400",
            ["coordinate_unit"] = "observation",
            ["signal_unit"] = "arbitrary-signal-unit",
            ["formula_reference"] = "FD4/L10;source_identity=aetherion.a1.historical-import.v1:d486b370fa8064cdd69a51171149423c235d23100f4448d256316efe67a5ed18;segmented_manifest=aetherion.a2.segmented-manifest.v1:faccfdf8f7a36ec4281323435bb2df0a0dc02c4826c2435e931ccc10d56daa3f:e42a87fffeb633867776ad855ffb4c947fe68b72fb4208747d637322291ad301",
            ["source_configuration_id"] = "L10-N32-s400-identity",
            ["source_manifest_sha256"] = "e8db810cf7142c0e050a8906d1deaa1296d1bcd845bfc2ee65cb78bd4c2f7ab2",
        };

        Fd5HarmonicFixtureVerifier.VerifyObservedFixtureProvenanceForTesting(root, fixtureId, provenance);
        provenance["source_configuration_id"] = "L11-N32-s400-identity";
        Assert.Throws<InvalidDataException>(() => Fd5HarmonicFixtureVerifier.VerifyObservedFixtureProvenanceForTesting(
            root, fixtureId, provenance));
        provenance["source_configuration_id"] = "L10-N32-s400-identity";
        provenance["formula_reference"] = provenance["formula_reference"].Replace(
            "segmented-manifest.v1:faccfdf8f7a36ec4281323435bb2df0a0dc02c4826c2435e931ccc10d56daa3f",
            "segmented-manifest.v1:df0d509fb8208bee00bb98d4547ac836b166b06f97bf3401d4bb7104b1301305",
            StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => Fd5HarmonicFixtureVerifier.VerifyObservedFixtureProvenanceForTesting(
            root, fixtureId, provenance));
    }

    [Fact]
    public void RunnerGeneratedFixtureProvenanceUsesProductionSerializationAndIndependentContract()
    {
        string root = FindRepositoryRoot();
        byte[] raw = Fd5SelectionStudy.BuildHarmonicFixtureProvenanceGzipForTesting(root);
        List<Dictionary<string, string>> rows = Fd5HarmonicDiagnosticsPackageVerifier.ReadGzipTableForTesting(raw);
        string[] fields =
        [
            "fixture_type", "source_protocol_path", "source_protocol_git_blob", "source_commit", "definition_version",
            "observation_count", "support_id", "coordinate_origin", "coordinate_unit", "signal_unit",
            "formula_reference", "source_configuration_id", "source_manifest_sha256",
        ];
        string[] fixtureIds = ["C03", "C08", "C09", "A04c", "A09", "A10", "A02", "C07", "L10", "L11", "L12", "L13", "A01"];

        Assert.Equal(fixtureIds, rows.Select(row => row["fixture_id"]));
        Assert.All(rows, row => Assert.Equal(fields.Length + 1, row.Count));
        Fd5HarmonicFixtureVerifier.VerifyFixtureProvenanceRowsForTesting(root, rows);

        Dictionary<string, string> a04c = rows.Single(row => row["fixture_id"] == "A04c");
        Assert.Equal("FD4/A04c in frozen accepted expectations V1", a04c["formula_reference"]);
        Assert.Equal("421604c6c1c56ea110edda208d8d66b46bbb744d3f514643c149464c09f81ce8",
            a04c["source_manifest_sha256"]);
        Dictionary<string, string> c07 = rows.Single(row => row["fixture_id"] == "C07");
        Assert.Equal("40", c07["observation_count"]);
        Assert.Equal("SUP/C07/N40/ORIGIN0", c07["support_id"]);

        foreach (string field in fields)
        {
            List<Dictionary<string, string>> changed = rows
                .Select(row => new Dictionary<string, string>(row, StringComparer.Ordinal))
                .ToList();
            foreach (Dictionary<string, string> row in changed)
            {
                row[field] = "tampered-" + row["fixture_id"];
            }

            InvalidDataException error = Assert.Throws<InvalidDataException>(
                () => Fd5HarmonicFixtureVerifier.VerifyFixtureProvenanceRowsForTesting(root, changed));
            Assert.Contains($"field='{field}'", error.Message, StringComparison.Ordinal);
            Assert.Contains("expected=", error.Message, StringComparison.Ordinal);
            Assert.Contains("actual=", error.Message, StringComparison.Ordinal);
            foreach (string fixtureId in fixtureIds)
            {
                Assert.Contains($"fixture='{fixtureId}'", error.Message, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void CompleteWorkspacePreflightLoadsSourcesFromCleanDetachedWorktreeBeforeCampaign()
    {
        string root = FindRepositoryRoot();
        string implementationCommit = RunGit(root, "rev-parse", "HEAD").Trim();
        using TemporaryGitWorktree worktree = new(root, implementationCommit);
        string[] lockFiles =
        [
            "Aetherion/research/fd5/runner/packages.lock.json",
            "Aetherion/src/Aetherion.Analysis/packages.lock.json",
            "Aetherion/tests/Aetherion.UnitTests/packages.lock.json",
        ];
        Dictionary<string, string> lockHashes = new(StringComparer.Ordinal);
        foreach (string relativePath in lockFiles)
        {
            string path = Path.Combine(worktree.Path, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            byte[] lockBytes = Encoding.UTF8.GetBytes("{\"version\":1,\"dependencies\":{}}\n");
            File.WriteAllBytes(path, lockBytes);
            lockHashes.Add(relativePath, Convert.ToHexString(SHA256.HashData(lockBytes)).ToLowerInvariant());
        }

        Fd5HarmonicWorkspacePreflightResult preflight =
            Fd5HarmonicDiagnosticsPackageVerifier.VerifyCampaignWorkspacePrerequisites(
                worktree.Path, implementationCommit, lockHashes);

        Assert.Equal(implementationCommit, preflight.ImplementationCommit);
        Assert.Equal(3, preflight.ManifestLockfileSha256.Count);
        Assert.Equal(4, preflight.ObservedSourceCsvSha256.Count);
        foreach (string relativePath in lockFiles)
        {
            Assert.Equal(lockHashes[relativePath], preflight.ManifestLockfileSha256[relativePath]);
        }

        foreach (string fixtureId in new[] { "L10", "L11", "L12", "L13" })
        {
            Assert.Equal(64, preflight.ObservedSourceCsvSha256[fixtureId].Length);
        }
        Fd5HarmonicDiagnosticsPackageVerifier.AcceptedFitContext acceptedContext =
            Fd5HarmonicDiagnosticsPackageVerifier.LoadVerifiedAcceptedFitContext(worktree.Path);
        Assert.Empty(acceptedContext.SelectedComponentsBySelection["SEL/AC/G5/C03/CS2-DCEX-0-2OVER-N"]);
        Assert.Empty(acceptedContext.SelectedComponentsBySelection["SEL/AC/G5/C09/CS4-KNOWN"]);
        Assert.Equal(new[] { 3 }, acceptedContext.SelectedComponentsBySelection["SEL/AC/G5/C03/CS1-K1"]
            .Select(row => int.Parse(row["positive_bin_index"], System.Globalization.CultureInfo.InvariantCulture)));
        Assert.False(File.Exists(Path.Combine(worktree.Path, "Aetherion", "docs", "evidence", "FD5", "FD5_3_SCIENTIFIC_REPORT_R1.md")));
        Assert.False(Directory.Exists(Path.Combine(worktree.Path, "Aetherion", "research", "fd5", "results-fd5-3-r1")));

        string changedLockfile = Path.Combine(worktree.Path, lockFiles[0].Replace('/', Path.DirectorySeparatorChar));
        File.AppendAllText(changedLockfile, "tampered", Encoding.UTF8);
        Assert.Throws<InvalidDataException>(() => Fd5HarmonicDiagnosticsPackageVerifier.VerifyCampaignWorkspacePrerequisites(
            worktree.Path, implementationCommit, lockHashes));
    }

    [Fact]
    public void IndependentPreprocessingReconstructsRemovalAndPeriodicWindows()
    {
        double[] samples = [1, 2, 4, 8];
        Dictionary<string, double[]> mean = Fd5HarmonicFixtureVerifier.ReconstructForTesting(
            samples, [9, 11, 13, 15], "D-MEAN", "PER-HANN");
        AssertNearlyEqual(new[] { 1d, 2, 4, 8 }, mean["S"]);
        AssertNearlyEqual(new[] { 3.75d, 3.75, 3.75, 3.75 }, mean["D"]);
        AssertNearlyEqual(new[] { -2.75d, -1.75, 0.25, 4.25 }, mean["R"]);
        AssertNearlyEqual(new[] { 0d, 0.5, 1, 0.5 }, mean["w"]);
        AssertNearlyEqual(new[] { 0d, -0.875, 0.25, 2.125 }, mean["W"]);

        Dictionary<string, double[]> linear = Fd5HarmonicFixtureVerifier.ReconstructForTesting(
            samples, [9, 11, 13, 15], "D-LINEAR", "PER-HAMM");
        AssertNearlyEqual(new[] { 0.3d, 2.6, 4.9, 7.2 }, linear["D"]);
        AssertNearlyEqual(new[] { 0.7d, -0.6, -0.9, 0.8 }, linear["R"]);
        AssertNearlyEqual(new[] { 0.08d, 0.54, 1, 0.54 }, linear["w"]);
        Assert.Throws<InvalidDataException>(() => Fd5HarmonicFixtureVerifier.VerifySeries(
            new Dictionary<string, Dictionary<int, double>>
            {
                ["D"] = linear["D"].Select((value, index) => (value: value + (index == 1 ? 0.01 : 0), index))
                    .ToDictionary(item => item.index, item => item.value),
            },
            "D", linear["D"], "synthetic/tampered-detrend", samples));
    }

    [Theory]
    [InlineData("source-fixture")]
    [InlineData("transformed-series")]
    public void FixtureAndPreprocessingCorruptionIsRejected(string mutation)
    {
        double[] expected = [2, 4, 6, 8];
        double[] actual = expected.ToArray();
        actual[2] += mutation == "source-fixture" ? 0.1 : 0.25;

        Assert.Throws<InvalidDataException>(() => Fd5HarmonicFixtureVerifier.VerifySeries(
            new Dictionary<string, Dictionary<int, double>>
            {
                ["P"] = actual.Select((value, index) => (value, index))
                    .ToDictionary(item => item.index, item => item.value),
            },
            "P", expected, "synthetic/config", expected));
    }

    [Fact]
    public void SelectorInventoryPreservesValidC03Cs2EmptySelection()
    {
        const string configurationId = "AC/G5/C03/CS2-DCEX-0-2OVER-N";
        Dictionary<string, List<Dictionary<string, string>>> selected = BuildSelectorInventory(
            [configurationId], [SelectorResult(configurationId, 0, 0)],
            [Component(configurationId, 0, isEligible: false, isSelected: false, rank: "\\N")]);

        Assert.True(selected.ContainsKey($"SEL/{configurationId}"));
        Assert.Empty(selected[$"SEL/{configurationId}"]);
    }

    [Fact]
    public void SelectorInventoryPreservesUnavailableC09Cs4EmptySelection()
    {
        const string configurationId = "AC/G5/C09/CS4-KNOWN";
        Dictionary<string, string> result = SelectorResult(configurationId, 0, 0);
        result["status"] = "unavailable";

        Dictionary<string, List<Dictionary<string, string>>> selected = BuildSelectorInventory(
            [configurationId], [result],
            [Component(configurationId, 1, isEligible: false, isSelected: false, rank: "\\N")]);

        Assert.Empty(selected[$"SEL/{configurationId}"]);
    }

    [Fact]
    public void SelectorInventoryPreservesNonemptyComponentsInCanonicalRankOrder()
    {
        const string configurationId = "AC/G5/C03/CS1-K1";
        Dictionary<string, List<Dictionary<string, string>>> selected = BuildSelectorInventory(
            [configurationId], [SelectorResult(configurationId, 2, 2)],
            [
                Component(configurationId, 2, isEligible: true, isSelected: true, rank: "2"),
                Component(configurationId, 1, isEligible: true, isSelected: true, rank: "1"),
            ]);

        Assert.Equal(new[] { "CG/C03/K1", "CG/C03/K2" },
            selected[$"SEL/{configurationId}"].Select(row => row["component_group_id"]));
    }

    [Fact]
    public void SelectorInventoryRejectsUnknownSelectionIdentity()
    {
        const string configurationId = "AC/G5/C03/CS1-K1";
        Dictionary<string, string> component = Component(configurationId, 1, isEligible: true, isSelected: true, rank: "1");
        component["selection_id"] = "SEL/AC/G5/unknown";

        Assert.Throws<InvalidDataException>(() => BuildSelectorInventory(
            [configurationId], [SelectorResult(configurationId, 1, 1)], [component]));
    }

    [Fact]
    public void SelectorInventoryRejectsMissingRequiredSelectorResult()
    {
        Assert.Throws<InvalidDataException>(() => BuildSelectorInventory(
            ["AC/G5/C03/CS1-K1", "AC/G5/C09/CS4-KNOWN"],
            [SelectorResult("AC/G5/C03/CS1-K1", 1, 1)],
            [Component("AC/G5/C03/CS1-K1", 1, isEligible: true, isSelected: true, rank: "1")]));
    }

    [Fact]
    public void SelectorInventoryRejectsInconsistentComponentCountsAndAssociations()
    {
        const string configurationId = "AC/G5/C03/CS1-K1";
        Assert.Throws<InvalidDataException>(() => BuildSelectorInventory(
            [configurationId], [SelectorResult(configurationId, 1, 1)],
            [Component(configurationId, 1, isEligible: true, isSelected: false, rank: "\\N")]));

        Dictionary<string, string> mismatchedAssociation = Component(
            configurationId, 1, isEligible: true, isSelected: true, rank: "1");
        mismatchedAssociation["configuration_id"] = "AC/G5/C09/CS4-KNOWN";
        Assert.Throws<InvalidDataException>(() => BuildSelectorInventory(
            [configurationId], [SelectorResult(configurationId, 1, 1)], [mismatchedAssociation]));
    }

    [Fact]
    public void ActualAcceptedFitContextPreservesEmptyAndNonemptyFd52Selections()
    {
        Fd5HarmonicDiagnosticsPackageVerifier.AcceptedFitContext context =
            Fd5HarmonicDiagnosticsPackageVerifier.LoadVerifiedAcceptedFitContext(FindRepositoryRoot());

        const string emptySelection = "SEL/AC/G5/C03/CS2-DCEX-0-2OVER-N";
        const string unavailableSelection = "SEL/AC/G5/C09/CS4-KNOWN";
        const string nonemptySelection = "SEL/AC/G5/C03/CS1-K1";
        Assert.Empty(context.SelectedComponentsBySelection[emptySelection]);
        Assert.Empty(context.SelectedComponentsBySelection[unavailableSelection]);
        Assert.Equal(new[] { 3 }, context.SelectedComponentsBySelection[nonemptySelection]
            .Select(row => int.Parse(row["positive_bin_index"], System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Empty(context.SelectedBinsByConfiguration["AC/G5/C03/CS2-DCEX-0-2OVER-N"]);
        Assert.Empty(context.SelectedBinsByConfiguration["AC/G5/C09/CS4-KNOWN"]);
    }

    private static Dictionary<string, List<Dictionary<string, string>>> BuildSelectorInventory(
        IReadOnlyList<string> configurationIds,
        IReadOnlyList<Dictionary<string, string>> selectionResults,
        IReadOnlyList<Dictionary<string, string>> componentRows) =>
        Fd5HarmonicDiagnosticsPackageVerifier.BuildSelectedComponentsBySelection(
            configurationIds.Select(id => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["configuration_id"] = id,
            }).ToArray(), selectionResults, componentRows);

    private static Dictionary<string, string> SelectorResult(string configurationId, int eligibleCount, int selectedCount) =>
        new(StringComparer.Ordinal)
        {
            ["configuration_id"] = configurationId,
            ["selection_id"] = $"SEL/{configurationId}",
            ["eligible_component_count"] = eligibleCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["selected_component_count"] = selectedCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["status"] = "selected",
        };

    private static Dictionary<string, string> Component(
        string configurationId, int bin, bool isEligible, bool isSelected, string rank) =>
        new(StringComparer.Ordinal)
        {
            ["selection_id"] = $"SEL/{configurationId}",
            ["configuration_id"] = configurationId,
            ["component_group_id"] = $"CG/C03/K{bin}",
            ["positive_bin_index"] = bin.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["frequency_numerator"] = bin.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["frequency_denominator"] = "16",
            ["is_eligible"] = isEligible ? "true" : "false",
            ["is_selected"] = isSelected ? "true" : "false",
            ["rank"] = rank,
        };

    private static void CopyObservedFixtures(string destinationRoot, string? missingFixture = null, string? modifiedFixture = null)
    {
        string sourceRoot = FindRepositoryRoot();
        string destinationDirectory = Path.Combine(destinationRoot,
            Fd5HarmonicFixtureVerifier.AcceptedObservedFixtureDirectory.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(destinationDirectory);
        foreach (string fixtureId in new[] { "L10", "L11", "L12", "L13" })
        {
            if (fixtureId == missingFixture)
            {
                continue;
            }

            string sourcePath = Path.Combine(sourceRoot,
                Fd5HarmonicFixtureVerifier.AcceptedObservedFixtureDirectory.Replace('/', Path.DirectorySeparatorChar), fixtureId + ".csv");
            byte[] raw = File.ReadAllBytes(sourcePath);
            if (fixtureId == modifiedFixture)
            {
                raw[0] ^= 0x01;
            }

            File.WriteAllBytes(Path.Combine(destinationDirectory, fixtureId + ".csv"), raw);
        }
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory() => Path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "fd5-observed-fixtures-" + Guid.NewGuid().ToString("N"));

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }

    private sealed class TemporaryGitWorktree : IDisposable
    {
        private readonly string _repositoryRoot;

        public TemporaryGitWorktree(string repositoryRoot, string commit)
        {
            _repositoryRoot = repositoryRoot;
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "fd5-preflight-worktree-" + Guid.NewGuid().ToString("N"));
            _ = RunGit(repositoryRoot, "-c", "core.autocrlf=false", "worktree", "add", "--detach", Path, commit);
        }

        public string Path { get; }

        public void Dispose() => _ = RunGit(_repositoryRoot, "worktree", "remove", "--force", Path);
    }

    private static string RunGit(string workingDirectory, params string[] arguments)
    {
        using Process process = new()
        {
            StartInfo = new ProcessStartInfo("git")
            {
                WorkingDirectory = workingDirectory,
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
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Git command failed: {error}");
        }

        return output;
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

    private static Dictionary<string, string> AsRow(Fd5HarmonicDiagnosticsPackageVerifier.NumericValidationRecord row) =>
        new(StringComparer.Ordinal)
        {
            ["check_id"] = row.CheckId,
            ["subject_type"] = row.SubjectType,
            ["subject_id"] = row.SubjectId,
            ["status"] = row.Status,
            ["expected_value"] = Format(row.ExpectedValue),
            ["observed_value"] = Format(row.ObservedValue),
            ["absolute_error"] = Format(row.AbsoluteError),
            ["tolerance"] = Format(row.Tolerance),
            ["unit"] = row.Unit,
            ["detail"] = row.Detail,
        };

    private static Dictionary<string, List<Dictionary<string, string>>> CreateReportTables()
    {
        static Dictionary<string, string> Row(params (string Key, string Value)[] values) =>
            values.ToDictionary(value => value.Key, value => value.Value, StringComparer.Ordinal);
        return new(StringComparer.Ordinal)
        {
            ["rt4_availability.csv.gz"] =
            [
                Row(("record_status", "available")),
                Row(("record_status", "unavailable_incompatible_domain")),
                Row(("record_status", "not_applicable_tapered_domain")),
            ],
            ["study_configurations.csv.gz"] =
            [
                Row(("configuration_id", "AC/G1/C03/PER-HANN/CS0"), ("removed_component_id", "IDENTITY")),
                Row(("configuration_id", "AC/G1/C03/PER-HAMM/CS0"), ("removed_component_id", "IDENTITY")),
                Row(("configuration_id", "AC/G3/C03/MA2/CS0"), ("removed_component_id", "IDENTITY")),
                Row(("configuration_id", "AC/G2/A02/D-MEAN/CS0"), ("removed_component_id", "D-MEAN")),
                Row(("configuration_id", "AC/G6/C03/DIRECT-KNOWN"), ("removed_component_id", "IDENTITY")),
                Row(("configuration_id", "AC/G8/C09/CS1-K1"), ("removed_component_id", "IDENTITY")),
                Row(("configuration_id", "AC/G9/A01/MA2/CS1-K1"), ("removed_component_id", "IDENTITY")),
            ],
            ["spectrum_references.csv.gz"] =
            [
                Row(("reference_kind", "fresh_tensorspace")),
                Row(("reference_kind", "accepted_source")),
            ],
            ["selection_results.csv.gz"] = [Row(("configuration_id", "a"))],
            ["fit_diagnostics.csv.gz"] = [Row(("fit_id", "fit"))],
            ["reconstruction_samples.csv.gz"] =
            [
                Row(("output_id", "OUT/AC/G1/C03/PER-HANN/CS0/RM1/RT1")),
                Row(("output_id", "OUT/AC/G1/C03/PER-HAMM/CS0/RM1/RT1")),
                Row(("output_id", "OUT/AC/G3/C03/MA2/CS0/RM1/RT1")),
                Row(("output_id", "OUT/AC/G3/C03/MA2/CS0/RM2/RT2")),
                Row(("output_id", "OUT/AC/G2/A02/D-MEAN/CS0/RM2/RT3")),
                Row(("output_id", "OUT/AC/G2/A02/D-MEAN/CS0/RM3/RT3")),
                Row(("output_id", "OUT/AC/G2/A02/D-MEAN/CS0/RM2/RT2")),
                Row(("output_id", "OUT/AC/G2/A02/D-MEAN/CS0/RM3/RT2")),
                Row(("output_id", "OUT/AC/G6/C03/DIRECT-KNOWN/RM3/RT2")),
                Row(("output_id", "OUT/AC/G8/C09/CS1-K1/RM3/RT2")),
                Row(("output_id", "OUT/AC/G9/A01/MA2/CS1-K1/RM2/RT2")),
                Row(("output_id", "OUT/AC/G9/A01/MA2/CS1-K1/RM3/RT2")),
            ],
            ["metric_results.csv.gz"] =
            [
                TargetMae("OUT/AC/G1/C03/PER-HANN/CS0/RM1/RT1", "AC/G1/C03/PER-HANN/CS0", "0.1"),
                TargetMae("OUT/AC/G1/C03/PER-HAMM/CS0/RM1/RT1", "AC/G1/C03/PER-HAMM/CS0", "0.2"),
                TargetMae("OUT/AC/G3/C03/MA2/CS0/RM1/RT1", "AC/G3/C03/MA2/CS0", "0.3"),
                TargetMae("OUT/AC/G3/C03/MA2/CS0/RM2/RT2", "AC/G3/C03/MA2/CS0", "0.4"),
                TargetMae("OUT/AC/G2/A02/D-MEAN/CS0/RM2/RT3", "AC/G2/A02/D-MEAN/CS0", "0.5"),
                TargetMae("OUT/AC/G2/A02/D-MEAN/CS0/RM3/RT3", "AC/G2/A02/D-MEAN/CS0", "0.6"),
                TargetMae("OUT/AC/G2/A02/D-MEAN/CS0/RM2/RT2", "AC/G2/A02/D-MEAN/CS0", "0.7"),
                TargetMae("OUT/AC/G2/A02/D-MEAN/CS0/RM3/RT2", "AC/G2/A02/D-MEAN/CS0", "0.8"),
                TargetMae("OUT/AC/G6/C03/DIRECT-KNOWN/RM3/RT2", "AC/G6/C03/DIRECT-KNOWN", "0.9"),
                TargetMae("OUT/AC/G8/C09/CS1-K1/RM3/RT2", "AC/G8/C09/CS1-K1", "1.0"),
                TargetMae("OUT/AC/G9/A01/MA2/CS1-K1/RM2/RT2", "AC/G9/A01/MA2/CS1-K1", "1.1"),
                TargetMae("OUT/AC/G9/A01/MA2/CS1-K1/RM3/RT2", "AC/G9/A01/MA2/CS1-K1", "1.2"),
            ],
            ["numeric_validation.csv.gz"] = [Row(("check_id", "check"))],
        };

        static Dictionary<string, string> TargetMae(string outputId, string configurationId, string value) =>
            Row(("output_id", outputId), ("configuration_id", configurationId), ("comparison_id", "RT_TARGET"),
                ("metric_id", "MAE"), ("availability_status", "available"), ("value", value));
    }

    private static JsonDocument CreateManifest(byte[] report)
    {
        string digest = Convert.ToHexString(SHA256.HashData(report)).ToLowerInvariant();
        string json = JsonSerializer.Serialize(new
        {
            report_copy = new
            {
                path = "Aetherion/docs/evidence/FD5/FD5_3_SCIENTIFIC_REPORT_R1.md",
                raw_sha256 = digest,
                byte_length = report.LongLength,
            }
        });
        return JsonDocument.Parse(json);
    }

    private static byte[] Replace(byte[] content, string oldValue, string newValue)
    {
        string text = new UTF8Encoding(false, true).GetString(content);
        Assert.Contains(oldValue, text, StringComparison.Ordinal);
        return new UTF8Encoding(false, true).GetBytes(text.Replace(oldValue, newValue, StringComparison.Ordinal));
    }

    private static string Format(double value) => value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

    private static void AssertNearlyEqual(double[] expected, double[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (int index = 0; index < expected.Length; index++)
        {
            Assert.True(Math.Abs(expected[index] - actual[index]) <= 1e-14,
                $"Expected {expected[index]} at index {index}, got {actual[index]}.");
        }
    }
}
