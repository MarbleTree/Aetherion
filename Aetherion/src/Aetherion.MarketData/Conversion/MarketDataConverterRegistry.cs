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

            foreach (MarketDataFormatDescriptor format in descriptor.Formats)
            {
                if (!this.converters.TryAdd((descriptor.ProviderId, format.FormatId), converter))
                {
                    throw new ArgumentException(
                        $"A converter is already registered for '{descriptor.ProviderId}/{format.FormatId}'.",
                        nameof(converters));
                }
            }
        }
    }

    public IMarketDataConverter GetConverter(string providerId, string formatId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(formatId);
        string normalizedProvider = providerId.Trim().ToLowerInvariant();
        string normalizedFormat = formatId.Trim().ToLowerInvariant();
        return converters.TryGetValue((normalizedProvider, normalizedFormat), out IMarketDataConverter? converter)
            ? converter
            : throw new MarketDataConverterNotFoundException(normalizedProvider, normalizedFormat);
    }
}
