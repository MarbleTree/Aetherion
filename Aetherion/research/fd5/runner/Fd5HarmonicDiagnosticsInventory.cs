namespace Aetherion.FD5.Runner;

public sealed record Fd5HarmonicConfiguration(
    string ConfigurationId,
    string Cohort,
    string FixtureId,
    string TransformId,
    string WindowId,
    string SelectorId);

public sealed record Fd5HarmonicOutput(
    string OutputId,
    string ConfigurationId,
    string MethodId,
    string TargetId,
    bool UsesExistingConfiguration);

public static class Fd5HarmonicDiagnosticsInventory
{
    private static readonly string[] G1Fixtures = ["C03", "C08", "C09", "A04c", "A09", "A10"];
    private static readonly string[] G3Fixtures = ["C03", "C07", "C09", "A09", "A10"];
    private static readonly string[] G4Fixtures = ["L10", "L11", "L12", "L13"];
    private static readonly string[] G9Fixtures = ["A01", "A09"];

    public static IReadOnlyDictionary<string, int> FitAttemptCohortCounts { get; } = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["G0"] = 1,
        ["G2"] = 9,
        ["G6"] = 8,
        ["G8"] = 11,
        ["G9"] = 12,
    };

    public static int ExpectedFitAttemptCount => FitAttemptCohortCounts.Values.Sum();

    public static IReadOnlyList<Fd5HarmonicConfiguration> Configurations { get; } = BuildConfigurations();

    public static IReadOnlyList<Fd5HarmonicOutput> Outputs { get; } = BuildOutputs();

    public static IReadOnlyList<string> DirectKnownFrequencies(string fixtureId) => fixtureId switch
    {
        "C03" => ["3/16"],
        "C07" => ["1/20", "1/4"],
        "C09" => ["2.5/32"],
        "A09" => ["1/96"],
        "A01" => ["1/8", "5.25/64"],
        "A10" => [],
        _ => throw new ArgumentOutOfRangeException(nameof(fixtureId), fixtureId, "Fixture has no FD5.3 direct-known RM3 frequency declaration."),
    };

    private static IReadOnlyList<Fd5HarmonicConfiguration> BuildConfigurations()
    {
        List<Fd5HarmonicConfiguration> configurations = [];
        foreach (string fixture in G1Fixtures)
        {
            Add("G1", fixture, "IDENTITY", "PER-HANN", "CS0");
            Add("G1", fixture, "IDENTITY", "PER-HAMM", "CS0");
        }

        Add("G2", "A02", "IDENTITY", "RECT", "CS0");
        foreach (string fixture in new[] { "C07", "A02", "A09", "A10" })
        {
            Add("G2", fixture, "D-MEAN", "RECT", "CS0");
            Add("G2", fixture, "D-LINEAR", "RECT", "CS0");
        }

        foreach (string fixture in G3Fixtures)
        {
            Add("G3", fixture, "MA2", "RECT", "CS0");
            Add("G3", fixture, "MA3", "RECT", "CS0");
            Add("G3", fixture, "MA5", "RECT", "CS0");
        }

        foreach (string fixture in G4Fixtures)
        {
            Add("G4", fixture, "IDENTITY", "RECT", "CS0");
            Add("G4", fixture, "MA5", "RECT", "CS0");
        }

        foreach (string fixture in new[] { "C03", "C07", "C09", "A09" })
        {
            Add("G6", fixture, "IDENTITY", "NONE", "DIRECT-KNOWN");
        }

        foreach (string fixture in new[] { "C09", "A01", "A09" })
        {
            Add("G8", fixture, "IDENTITY", "PER-HANN", "CS1-K1");
            Add("G8", fixture, "IDENTITY", "PER-HANN", "CS1-K2");
        }

        Add("G8", "A01", "IDENTITY", "NONE", "DIRECT-KNOWN");

        foreach (string fixture in G9Fixtures)
        {
            Add("G9", fixture, "MA2", "RECT", "CS1-K1");
            Add("G9", fixture, "MA2", "RECT", "CS1-K2");
            Add("G9", fixture, "MA3", "RECT", "CS1-K1");
            Add("G9", fixture, "MA3", "RECT", "CS1-K2");
            Add("G9", fixture, "MA5", "RECT", "CS1-K1");
            Add("G9", fixture, "MA5", "RECT", "CS1-K2");
        }

        if (configurations.Count != 67 || configurations.Select(value => value.ConfigurationId).Distinct(StringComparer.Ordinal).Count() != 67)
        {
            throw new InvalidOperationException("FD5.3 frozen configuration inventory did not reconcile to 67 unique keys.");
        }

        return configurations.AsReadOnly();

        void Add(string cohort, string fixture, string transform, string window, string selector)
        {
            string id = cohort switch
            {
                "G1" => $"AC/{cohort}/{fixture}/{window}/{selector}",
                "G2" => selector == "CS0" && transform == "IDENTITY"
                    ? $"AC/{cohort}/{fixture}/{selector}"
                    : $"AC/{cohort}/{fixture}/{transform}/{selector}",
                "G3" => $"AC/{cohort}/{fixture}/{transform}/{selector}",
                "G4" => $"AC/{cohort}/{fixture}/{transform}/{selector}",
                "G6" => $"AC/{cohort}/{fixture}/{selector}",
                "G8" => selector == "DIRECT-KNOWN"
                    ? $"AC/{cohort}/{fixture}/{selector}"
                    : $"AC/{cohort}/{fixture}/{selector}",
                "G9" => $"AC/{cohort}/{fixture}/{transform}/{selector}",
                _ => throw new ArgumentOutOfRangeException(nameof(cohort)),
            };
            configurations.Add(new Fd5HarmonicConfiguration(id, cohort, fixture, transform, window, selector));
        }
    }

    private static IReadOnlyList<Fd5HarmonicOutput> BuildOutputs()
    {
        List<Fd5HarmonicOutput> outputs = [];

        AddOutput("AC/G0/A10/CS0", "RM3", "RT2", usesExisting: true);
        foreach (string fixture in new[] { "C07", "A09", "A10" })
        {
            string key = $"AC/G0/{fixture}/CS0";
            AddOutput(key, "RM2", "RT3", usesExisting: true);
            AddOutput(key, "RM3", "RT3", usesExisting: true);
        }
        foreach (Fd5HarmonicConfiguration configuration in Configurations.Where(value => value.Cohort == "G1"))
        {
            AddOutput(configuration.ConfigurationId, "RM1", "RT1");
        }

        foreach (Fd5HarmonicConfiguration configuration in Configurations.Where(value => value.Cohort == "G2"))
        {
            AddOutput(configuration.ConfigurationId, "RM1", "RT1");
            AddOutput(configuration.ConfigurationId, "RM2", "RT2");
            AddOutput(configuration.ConfigurationId, "RM2", "RT3");
            AddOutput(configuration.ConfigurationId, "RM3", "RT2");
            AddOutput(configuration.ConfigurationId, "RM3", "RT3");
        }

        foreach (Fd5HarmonicConfiguration configuration in Configurations.Where(value => value.Cohort is "G3" or "G4"))
        {
            AddOutput(configuration.ConfigurationId, "RM1", "RT1");
            AddOutput(configuration.ConfigurationId, "RM2", "RT2");
        }

        foreach (Fd5HarmonicConfiguration configuration in Configurations.Where(value => value.Cohort == "G6"))
        {
            AddOutput(configuration.ConfigurationId, "RM3", "RT2");
        }

        foreach (string key in new[]
        {
            "AC/G5/C03/CS1-K1", "AC/G5/C07/CS1-K2", "AC/G5/C09/CS1-K1", "AC/G5/A09/CS1-K1",
        })
        {
            AddOutput(key, "RM3", "RT2", usesExisting: true);
        }

        foreach (Fd5HarmonicConfiguration configuration in Configurations.Where(value => value.Cohort == "G8"))
        {
            AddOutput(configuration.ConfigurationId, "RM3", "RT2");
        }

        foreach (string key in new[]
        {
            "AC/G5/A01/CS1-K1", "AC/G5/A01/CS1-K2", "AC/G5/C09/CS1-K2", "AC/G5/A09/CS1-K2",
        })
        {
            AddOutput(key, "RM3", "RT2", usesExisting: true);
        }

        foreach (Fd5HarmonicConfiguration configuration in Configurations.Where(value => value.Cohort == "G9"))
        {
            AddOutput(configuration.ConfigurationId, "RM2", "RT2");
            AddOutput(configuration.ConfigurationId, "RM3", "RT2");
        }

        int[] targetCounts = [
            outputs.Count(value => value.TargetId == "RT1"),
            outputs.Count(value => value.TargetId == "RT2"),
            outputs.Count(value => value.TargetId == "RT3"),
        ];
        if (outputs.Count != 153 || !targetCounts.SequenceEqual([44, 85, 24])
            || outputs.Select(value => value.OutputId).Distinct(StringComparer.Ordinal).Count() != 153)
        {
            throw new InvalidOperationException("FD5.3 frozen method-output inventory did not reconcile to the prescribed 153 keys.");
        }

        return outputs.AsReadOnly();

        void AddOutput(string configurationId, string method, string target, bool usesExisting = false) =>
            outputs.Add(new Fd5HarmonicOutput($"OUT/{configurationId}/{method}/{target}", configurationId, method, target, usesExisting));
    }
}