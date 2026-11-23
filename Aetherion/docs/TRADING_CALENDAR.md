# Trading Calendar (A0.2)

## Contract and semantics

`ITradingCalendar` works in market sessions, not calendar-day offsets. The initial `UsEquityTradingCalendar` requires an explicit exchange selection and supports `NYSE`/`XNYS`, `NASDAQ`/`XNAS`, and `NYSEARCA`/`ARCX`. Unknown exchanges and dates outside 1900–2200 fail explicitly.

- `IsTradingSession(date)` reports whether the date is open under this rule set.
- `NextTradingSession(date)` and `PreviousTradingSession(date)` return a session strictly after or before the input, whether or not the input itself is a session.
- `AddTradingSessions(date, n)` counts strictly after the input for positive `n` and strictly before for negative `n`; zero returns the input unchanged.
- `CountTradingSessions(start, end)` is inclusive at both ends and rejects a reversed range.

The legacy `IMarketCalendar` contract remains available. `UsEquityTradingCalendar` implements both interfaces with the same arithmetic semantics.

## Included rules

Weekends are closed. The rule calendar closes for New Year's Day, Martin Luther King Jr. Day (from 1998), Washington's Birthday/Presidents' Day, Good Friday, Memorial Day, Juneteenth (from 2022), Independence Day, Labor Day, Thanksgiving, and Christmas. Fixed-date holidays are observed Friday when they fall on Saturday and Monday when they fall on Sunday. Cross-year observed dates are assigned to the year of the observed session closure.

Known exceptional closures can be supplied explicitly to a calendar instance. They are immutable after construction and affect only that instance. The separate `UsEquityHolidayRules` class exposes generated recurring holiday dates for deterministic testing.

## Coverage limits

This is a compact rule calendar, not an official historical NYSE/Nasdaq calendar database. It does not model early closes, exchange-specific one-off differences, emergency closures unless supplied, historical rule changes beyond the encoded MLK and Juneteenth start years, or all legacy calendar anomalies. It should not be used as evidence of historical exchange operations without comparing to an authoritative source. Unsupported exchange identifiers are never silently treated as US sessions.