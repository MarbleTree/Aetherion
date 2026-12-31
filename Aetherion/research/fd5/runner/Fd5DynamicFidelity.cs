using System.Numerics;
using Aetherion.Analysis.Scientific;

namespace Aetherion.FD5.Runner;

public sealed record Fd5DynamicWindowConfiguration(
    string ConfigurationId,
    string Cohort,
    string FixtureId,
    int AbsoluteObservationStart,
    int AbsoluteObservationEnd,
    string WindowId,
    string SelectorId);

public sealed record Fd5DynamicMethodOutput(
    string OutputId,
    string ConfigurationId,
    string MethodId,
    string TargetId,
    string TargetRepresentationId,
    string OutputDomainId,
    Fd5DynamicSeries Target,
    Fd5DynamicSeries Reconstruction,
    Fd5DynamicFidelityAnalysis DynamicFidelity);

public static class Fd5DynamicFidelityInventory
{
    public static IReadOnlyList<Fd5DynamicWindowConfiguration> G7Configurations { get; } = Array.AsReadOnly(new Fd5DynamicWindowConfiguration[]
    {
        new("AC/G7/A09/RECT/CS0", "G7", "A09", 1, 64, "RECT", "CS0"),
        new("AC/G7/A09/PER-HANN/CS0", "G7", "A09", 1, 64, "PER-HANN", "CS0"),
    });

    public static IReadOnlyList<Fd5HarmonicOutput> G7Outputs { get; } = Array.AsReadOnly(new Fd5HarmonicOutput[]
    {
        new("OUT/AC/G7/A09/RECT/CS0/RM1/RT1", "AC/G7/A09/RECT/CS0", "RM1", "RT1", false),
        new("OUT/AC/G7/A09/RECT/CS0/RM2/RT2", "AC/G7/A09/RECT/CS0", "RM2", "RT2", false),
        new("OUT/AC/G7/A09/PER-HANN/CS0/RM1/RT1", "AC/G7/A09/PER-HANN/CS0", "RM1", "RT1", false),
    });
}

public static class Fd5DynamicFidelityStudy
{
    public static Fd5WindowSensitivityComparison CompareExistingOutputs(
        Fd5DynamicMethodOutput first,
        Fd5DynamicMethodOutput second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (first.MethodId != second.MethodId || first.TargetId != second.TargetId
            || first.TargetRepresentationId != second.TargetRepresentationId
            || first.OutputDomainId != second.OutputDomainId)
        {
            throw new ArgumentException("Window sensitivity requires the same reconstruction method and target domain.");
        }

        return Fd5DynamicFidelityAnalyzer.CompareWindowSensitivity(
            first.Target, first.Reconstruction, second.Target, second.Reconstruction);
    }

    public static IReadOnlyList<Fd5DynamicMethodOutput> ExecuteG7EndpointShift()
    {
        List<Fd5DynamicMethodOutput> outputs = [];
        foreach (Fd5DynamicWindowConfiguration configuration in Fd5DynamicFidelityInventory.G7Configurations)
        {
            double[] observations = Enumerable.Range(configuration.AbsoluteObservationStart,
                configuration.AbsoluteObservationEnd - configuration.AbsoluteObservationStart + 1)
                .Select(coordinate => Fd5Study.Evaluate(configuration.FixtureId, coordinate))
                .ToArray();
            double[] window = CreateWindow(observations.Length, configuration.WindowId);
            double[] weighted = observations.Select((value, index) => value * window[index]).ToArray();
            Complex[] spectrum = Fd5SelectionStudy.EstimateWindowedResidualSpectrum(
                observations, configuration.WindowId, configuration.ConfigurationId);
            Fd5SelectionResult selection = Fd5SelectionEngine.SelectAll(configuration.FixtureId, weighted, spectrum);

            foreach (Fd5HarmonicOutput output in Fd5DynamicFidelityInventory.G7Outputs
                .Where(item => item.ConfigurationId == configuration.ConfigurationId))
            {
                Complex[] reconstructed = output.MethodId switch
                {
                    "RM1" => Fd5Study.DirectIdft(spectrum),
                    "RM2" => Fd5SelectionEngine.Reconstruct(spectrum,
                        selection.Components.Where(component => component.IsSelected)
                            .Select(component => component.PositiveBinIndex).ToHashSet()),
                    _ => throw new InvalidOperationException($"Unsupported G7 reconstruction method {output.MethodId}."),
                };
                string targetId = output.TargetId switch
                {
                    "RT1" => "W",
                    "RT2" => "R",
                    _ => throw new InvalidOperationException($"Unsupported G7 target {output.TargetId}."),
                };
                double[] targetValues = output.TargetId == "RT1" ? weighted : observations;
                double[] reconstructedValues = reconstructed.Select(value => value.Real).ToArray();
                Fd5DynamicSeries target = Fd5DynamicSeries.Create(targetId, targetId,
                    $"A09-absolute-{configuration.AbsoluteObservationStart}-{configuration.AbsoluteObservationEnd}",
                    Fd5Study.SignalUnit, targetValues, configuration.AbsoluteObservationStart);
                Fd5DynamicSeries estimate = Fd5DynamicSeries.Create(output.OutputId, targetId, target.SupportId,
                    Fd5Study.SignalUnit, reconstructedValues, configuration.AbsoluteObservationStart);
                outputs.Add(new(output.OutputId, configuration.ConfigurationId, output.MethodId, output.TargetId,
                    targetId, targetId, target, estimate, Fd5DynamicFidelityAnalyzer.Analyze(target, estimate)));
            }
        }

        if (outputs.Count != 3 || outputs.Select(output => output.OutputId).Distinct(StringComparer.Ordinal).Count() != 3)
        {
            throw new InvalidOperationException("FD5.4 G7 output matrix did not reconcile to the three approved method/target outputs.");
        }

        return outputs.AsReadOnly();
    }

    private static double[] CreateWindow(int length, string windowId) => windowId switch
    {
        "RECT" => Enumerable.Repeat(1d, length).ToArray(),
        "PER-HANN" => Enumerable.Range(0, length)
            .Select(index => 0.5 * (1 - Math.Cos((2 * Math.PI * index) / length))).ToArray(),
        _ => throw new ArgumentOutOfRangeException(nameof(windowId), windowId, "Unknown G7 periodic window."),
    };
}
