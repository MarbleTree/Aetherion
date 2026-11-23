namespace Aetherion.Domain.Entities;

public sealed record Instrument
{
    public Instrument(string instrumentId, string symbol, string exchange, string currency)
    {
        if (string.IsNullOrWhiteSpace(instrumentId))
        {
            throw new ArgumentException("Instrument identifier is required.", nameof(instrumentId));
        }

        if (string.IsNullOrWhiteSpace(symbol))
        {
            throw new ArgumentException("Instrument symbol is required.", nameof(symbol));
        }

        if (string.IsNullOrWhiteSpace(exchange))
        {
            throw new ArgumentException("Exchange is required.", nameof(exchange));
        }

        if (string.IsNullOrWhiteSpace(currency))
        {
            throw new ArgumentException("Currency is required.", nameof(currency));
        }

        InstrumentId = instrumentId.Trim();
        Symbol = symbol.Trim().ToUpperInvariant();
        Exchange = exchange.Trim().ToUpperInvariant();
        Currency = currency.Trim().ToUpperInvariant();
    }

    public string InstrumentId { get; }

    public string Symbol { get; }

    public string Exchange { get; }

    public string Currency { get; }
}