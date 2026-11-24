using Aetherion.MarketData.Calendars;
using Aetherion.MarketData.Contracts;

namespace Aetherion.MarketData.Historical;

public static class HistoricalImportCalendarResolver
{
    public const string UsEquityCalendarIdentifier = "us-equity";
    public const string UsEquityCalendarVersion = "1.0";

    public static ITradingCalendar Resolve(HistoricalDatasetImportSpecification specification)
    {
        ArgumentNullException.ThrowIfNull(specification);
        if (!string.Equals(specification.CalendarIdentifier, UsEquityCalendarIdentifier, StringComparison.Ordinal)
            || !string.Equals(specification.CalendarVersion, UsEquityCalendarVersion, StringComparison.Ordinal))
        {
            throw new NotSupportedException(
                $"Historical import calendar '{specification.CalendarIdentifier}/{specification.CalendarVersion}' is not supported.");
        }

        return new UsEquityTradingCalendar(specification.Instrument.Exchange, specification.ExceptionalCalendarClosures);
    }
}
