namespace Aetherion.MarketData.Conversion;

public sealed class MarketDataConverterNotFoundException : NotSupportedException
{
    public MarketDataConverterNotFoundException(string providerId, string formatId)
        : base($"No market-data converter is registered for provider '{providerId}' and format '{formatId}'.")
    {
        ProviderId = providerId;
        FormatId = formatId;
    }

    public string ProviderId { get; }

    public string FormatId { get; }
}

public sealed class MarketDataConverterRegistry
{
    private readonly Dictionary<(string ProviderId, string FormatId), IMarketDataConverter> converters = [];

    public MarketDataConverterRegistry(IEnumerable<IMarketDataConverter> converters)
    {
        ArgumentNullException.ThrowIfNull(converters);
        foreach (IMarketDataConverter converter in converters)
        {
            ArgumentNullException.ThrowIfNull(converter);
            MarketDataProviderDescriptor descriptor = converter.Descriptor
                ?? throw new ArgumentException("Converter descriptor cannot be null.", nameof(converters));
            if (string.IsNullOrWhiteSpace(descriptor.ProviderId)
                || descriptor.Formats.IsDefaultOrEmpty
                || descriptor.Formats.Any(format => string.IsNullOrWhiteSpace(format.FormatId)
                    || string.IsNullOrWhiteSpace(format.FormatVersion)
                    || format.SupportedIntervals.IsDefaultOrEmpty))
            {
                throw new ArgumentException("Each converter must declare a provider and supported format descriptors.", nameof(converters));
            }

            string providerId = NormalizeIdentifier(descriptor.ProviderId, nameof(converters));
            foreach (MarketDataFormatDescriptor format in descriptor.Formats)
            {
                string formatId = NormalizeIdentifier(format.FormatId, nameof(converters));
                if (!this.converters.TryAdd((providerId, formatId), converter))
                {
                    throw new ArgumentException(
                        $"A converter is already registered for '{providerId}/{formatId}'.",
                        nameof(converters));
                }
            }
        }
    }

    public IMarketDataConverter GetConverter(string providerId, string formatId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(formatId);
        string normalizedProvider = NormalizeIdentifier(providerId, nameof(providerId));
        string normalizedFormat = NormalizeIdentifier(formatId, nameof(formatId));
        return converters.TryGetValue((normalizedProvider, normalizedFormat), out IMarketDataConverter? converter)
            ? converter
            : throw new MarketDataConverterNotFoundException(normalizedProvider, normalizedFormat);
    }

    private static string NormalizeIdentifier(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        string normalized = value.Trim().ToLowerInvariant();
        if (normalized.Any(char.IsControl))
        {
            throw new ArgumentException("Provider and format identifiers cannot contain control characters.", parameterName);
        }

        return normalized;
    }
}
