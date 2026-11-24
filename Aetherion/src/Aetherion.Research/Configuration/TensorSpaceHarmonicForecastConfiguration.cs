using System.Globalization;
using System.Text.Json;
using Aetherion.Analysis.Contracts;

namespace Aetherion.Research.Configuration;

public sealed record TensorSpaceHarmonicForecastConfiguration
{
    public const int CurrentSchemaVersion = 1;

    public static TensorSpaceHarmonicForecastConfiguration Default { get; } = new(
        frequencyCyclesPerSession: 0.05,
        includeLinearTrend: true,
        minimumObservations: 60,
        maximumConditionNumber: 10_000_000,
        relativeTolerance: 1e-8,
        absoluteTolerance: 1e-10);

    public TensorSpaceHarmonicForecastConfiguration(
        double frequencyCyclesPerSession,
        bool includeLinearTrend,
        int minimumObservations,
        double maximumConditionNumber,
        double relativeTolerance,
        double absoluteTolerance)
    {
        if (!double.IsFinite(frequencyCyclesPerSession)
            || frequencyCyclesPerSession <= 0
            || frequencyCyclesPerSession >= 0.5)
        {
            throw new ArgumentOutOfRangeException(
                nameof(frequencyCyclesPerSession),
                frequencyCyclesPerSession,
                "Frequency must be finite and strictly between zero and Nyquist (0.5 cycles per trading session).");
        }

        int parameterCount = 1 + (includeLinearTrend ? 1 : 0) + 2;
        if (minimumObservations < parameterCount
            || minimumObservations > HarmonicRegressionResourcePolicy.MaximumTrainingObservations)
        {
            throw new ArgumentOutOfRangeException(
                nameof(minimumObservations),
                minimumObservations,
                $"Minimum observations must be at least {parameterCount} and no more than {HarmonicRegressionResourcePolicy.MaximumTrainingObservations}.");
        }

        if (!double.IsFinite(maximumConditionNumber) || maximumConditionNumber <= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumConditionNumber), maximumConditionNumber, "Maximum condition number must be finite and greater than one.");
        }

        if (!double.IsFinite(relativeTolerance) || relativeTolerance <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(relativeTolerance), relativeTolerance, "Relative tolerance must be finite and greater than zero.");
        }

        if (!double.IsFinite(absoluteTolerance) || absoluteTolerance < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(absoluteTolerance), absoluteTolerance, "Absolute tolerance must be finite and nonnegative.");
        }

        FrequencyCyclesPerSession = frequencyCyclesPerSession;
        IncludeLinearTrend = includeLinearTrend;
        MinimumObservations = minimumObservations;
        MaximumConditionNumber = maximumConditionNumber;
        RelativeTolerance = relativeTolerance;
        AbsoluteTolerance = absoluteTolerance;
    }

    public double FrequencyCyclesPerSession { get; }

    public bool IncludeLinearTrend { get; }

    public int MinimumObservations { get; }

    public double MaximumConditionNumber { get; }

    public double RelativeTolerance { get; }

    public double AbsoluteTolerance { get; }

    public CanonicalJsonConfiguration ToCanonicalConfiguration()
    {
        string json = "{"
            + $"\"absoluteTolerance\":{AbsoluteTolerance.ToString("R", CultureInfo.InvariantCulture)},"
            + $"\"frequencyCyclesPerSession\":{FrequencyCyclesPerSession.ToString("R", CultureInfo.InvariantCulture)},"
            + $"\"includeLinearTrend\":{IncludeLinearTrend.ToString().ToLowerInvariant()},"
            + $"\"maximumConditionNumber\":{MaximumConditionNumber.ToString("R", CultureInfo.InvariantCulture)},"
            + $"\"minimumObservations\":{MinimumObservations.ToString(CultureInfo.InvariantCulture)},"
            + $"\"relativeTolerance\":{RelativeTolerance.ToString("R", CultureInfo.InvariantCulture)},"
            + $"\"schemaVersion\":{CurrentSchemaVersion.ToString(CultureInfo.InvariantCulture)}"
            + "}";
        return new CanonicalJsonConfiguration(json);
    }

    public static TensorSpaceHarmonicForecastConfiguration Parse(CanonicalJsonConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        using JsonDocument document = JsonDocument.Parse(configuration.CanonicalJson);
        JsonElement root = document.RootElement;
        HashSet<string> expectedNames = new(StringComparer.Ordinal)
        {
            "absoluteTolerance",
            "frequencyCyclesPerSession",
            "includeLinearTrend",
            "maximumConditionNumber",
            "minimumObservations",
            "relativeTolerance",
            "schemaVersion"
        };

        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (!expectedNames.Remove(property.Name))
            {
                throw new ArgumentException($"Harmonic configuration contains unsupported property '{property.Name}'.", nameof(configuration));
            }
        }

        if (expectedNames.Count > 0)
        {
            string missingNames = string.Join(", ", expectedNames.Order(StringComparer.Ordinal));
            throw new ArgumentException($"Harmonic configuration is missing required properties: {missingNames}.", nameof(configuration));
        }

        int schemaVersion = GetRequiredInt32(root, "schemaVersion", nameof(configuration));
        if (schemaVersion != CurrentSchemaVersion)
        {
            throw new NotSupportedException($"Harmonic configuration schema version {schemaVersion} is not supported.");
        }

        return new TensorSpaceHarmonicForecastConfiguration(
            GetRequiredDouble(root, "frequencyCyclesPerSession", nameof(configuration)),
            GetRequiredBoolean(root, "includeLinearTrend", nameof(configuration)),
            GetRequiredInt32(root, "minimumObservations", nameof(configuration)),
            GetRequiredDouble(root, "maximumConditionNumber", nameof(configuration)),
            GetRequiredDouble(root, "relativeTolerance", nameof(configuration)),
            GetRequiredDouble(root, "absoluteTolerance", nameof(configuration)));
    }

    private static double GetRequiredDouble(JsonElement root, string propertyName, string parameterName)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement property)
            || property.ValueKind != JsonValueKind.Number
            || !property.TryGetDouble(out double value)
            || !double.IsFinite(value))
        {
            throw new ArgumentException($"Harmonic configuration property '{propertyName}' must be a finite JSON number.", parameterName);
        }

        return value;
    }

    private static int GetRequiredInt32(JsonElement root, string propertyName, string parameterName)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement property)
            || property.ValueKind != JsonValueKind.Number
            || !property.TryGetInt32(out int value))
        {
            throw new ArgumentException($"Harmonic configuration property '{propertyName}' must be a 32-bit integer.", parameterName);
        }

        return value;
    }

    private static bool GetRequiredBoolean(JsonElement root, string propertyName, string parameterName)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement property)
            || property.ValueKind is not JsonValueKind.True and not JsonValueKind.False)
        {
            throw new ArgumentException($"Harmonic configuration property '{propertyName}' must be a JSON boolean.", parameterName);
        }

        return property.GetBoolean();
    }
}