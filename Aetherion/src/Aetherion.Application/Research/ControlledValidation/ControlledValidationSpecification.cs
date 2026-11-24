using System.Collections.Immutable;

namespace Aetherion.Application.Research;

public sealed class ControlledValidationSpecification
{
    public const string CurrentVersion = "1.0";

    public ControlledValidationSpecification(IEnumerable<string>? scenarioIds = null)
    {
        ImmutableArray<string> selected = scenarioIds?.Select(NormalizeScenarioId).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToImmutableArray()
            ?? ControlledValidationScenarioFactory.DefaultScenarioIds;
        if (selected.IsEmpty)
        {
            throw new ArgumentException("At least one validation scenario must be selected.", nameof(scenarioIds));
        }

        ImmutableArray<string> unsupported = selected.Except(ControlledValidationScenarioFactory.DefaultScenarioIds, StringComparer.Ordinal).ToImmutableArray();
        if (!unsupported.IsEmpty)
        {
            throw new ArgumentException($"Unsupported validation scenario(s): {string.Join(", ", unsupported)}.", nameof(scenarioIds));
        }

        ScenarioIds = selected;
    }

    public string Version => CurrentVersion;

    public ImmutableArray<string> ScenarioIds { get; }

    private static string NormalizeScenarioId(string scenarioId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scenarioId);
        string normalized = scenarioId.Trim().ToLowerInvariant();
        if (normalized.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '-'))
        {
            throw new ArgumentException("Scenario identifiers may contain only ASCII letters, digits, and hyphens.", nameof(scenarioId));
        }

        return normalized;
    }
}