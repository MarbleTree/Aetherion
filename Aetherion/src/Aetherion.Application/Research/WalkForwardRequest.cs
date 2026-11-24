using System.Collections.Immutable;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Contracts;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Models;

namespace Aetherion.Application.Research;

public sealed record WalkForwardModelDefinition
{
    public WalkForwardModelDefinition(IForecastModel model, CanonicalJsonConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(configuration);
        ForecastModelIdentity identity = model.Identity;
        ArgumentNullException.ThrowIfNull(identity);

        Model = model;
        Identity = identity;
        Configuration = configuration;
    }

    public IForecastModel Model { get; }

    public ForecastModelIdentity Identity { get; }

    public CanonicalJsonConfiguration Configuration { get; }
}

public sealed record WalkForwardRequest
{
    public WalkForwardRequest(
        MarketDataSnapshot snapshot,
        WalkForwardSpecification specification,
        IEnumerable<WalkForwardModelDefinition> models,
        ITradingCalendar tradingCalendar,
        string calendarIdentifier,
        string calendarVersion,
        long? randomSeed = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(tradingCalendar);

        ImmutableArray<WalkForwardModelDefinition> copiedModels = models.ToImmutableArray();
        if (copiedModels.IsEmpty)
        {
            throw new ArgumentException("At least one forecast model is required.", nameof(models));
        }

        if (copiedModels.Any(model => model is null))
        {
            throw new ArgumentException("Forecast model definitions cannot contain null entries.", nameof(models));
        }

        HashSet<ForecastModelIdentity> identities = [];
        foreach (WalkForwardModelDefinition model in copiedModels)
        {
            if (!identities.Add(model.Identity))
            {
                throw new ArgumentException("Forecast model identities must be unique.", nameof(models));
            }

            ValidateModelConfiguration(model);
        }

        Snapshot = snapshot;
        Specification = specification;
        Models = copiedModels
            .OrderBy(model => model.Identity.ModelIdentifier, StringComparer.Ordinal)
            .ThenBy(model => model.Identity.ModelVersion, StringComparer.Ordinal)
            .ThenBy(model => model.Identity.ImplementationMetadata?.CanonicalJson ?? string.Empty, StringComparer.Ordinal)
            .ToImmutableArray();
        TradingCalendar = tradingCalendar;
        CalendarIdentifier = NormalizeIdentifier(calendarIdentifier, nameof(calendarIdentifier));
        CalendarVersion = NormalizeIdentifier(calendarVersion, nameof(calendarVersion));
        RandomSeed = randomSeed;
    }

    public MarketDataSnapshot Snapshot { get; }

    public WalkForwardSpecification Specification { get; }

    public ImmutableArray<WalkForwardModelDefinition> Models { get; }

    public ITradingCalendar TradingCalendar { get; }

    public string CalendarIdentifier { get; }

    public string CalendarVersion { get; }

    public long? RandomSeed { get; }

    private static void ValidateModelConfiguration(WalkForwardModelDefinition model)
    {
        string modelIdentifier = model.Identity.ModelIdentifier;
        if (string.Equals(modelIdentifier, TensorSpaceHarmonicForecastModel.ModelIdentifier, StringComparison.Ordinal))
        {
            if (!string.Equals(model.Identity.ModelVersion, TensorSpaceHarmonicForecastModel.ModelVersion, StringComparison.Ordinal))
            {
                throw new NotSupportedException($"Harmonic model version '{model.Identity.ModelVersion}' is not supported.");
            }

            _ = TensorSpaceHarmonicForecastConfiguration.Parse(model.Configuration);
            return;
        }

        bool isBaseline = string.Equals(modelIdentifier, "baseline.naive", StringComparison.Ordinal)
            || string.Equals(modelIdentifier, "baseline.drift", StringComparison.Ordinal);
        if (isBaseline && !string.Equals(
            model.Configuration.CanonicalJson,
            CanonicalJsonConfiguration.Empty.CanonicalJson,
            StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Baseline model '{modelIdentifier}' does not support model configuration parameters.",
                nameof(model));
        }

        if (!isBaseline && !string.Equals(
            model.Configuration.CanonicalJson,
            CanonicalJsonConfiguration.Empty.CanonicalJson,
            StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Model '{modelIdentifier}' does not support model configuration parameters.",
                nameof(model));
        }
    }

    private static string NormalizeIdentifier(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        string normalized = value.Trim();
        if (normalized.Length > 256
            || normalized.Any(character =>
                !char.IsAsciiLetterOrDigit(character)
                && character is not '.' and not '-' and not '_' and not ':' and not '+'))
        {
            throw new ArgumentException("Identifier must be a nonempty ASCII token using letters, digits, '.', '-', '_', ':', or '+'.", parameterName);
        }

        return normalized;
    }
}
