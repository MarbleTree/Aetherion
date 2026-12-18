using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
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
