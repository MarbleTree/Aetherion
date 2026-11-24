# Trading Calendar (A0.2)

## Contract and semantics

`ITradingCalendar` works in market sessions, not calendar-day offsets. The initial `UsEquityTradingCalendar` requires an explicit exchange selection and supports `NYSE`/`XNYS`, `NASDAQ`/`XNAS`, and `NYSEARCA`/`ARCX`. Unknown exchanges and dates outside 1971–2200 fail explicitly.

- `IsTradingSession(date)` reports whether the date is open under this rule set.
- `NextTradingSession(date)` and `PreviousTradingSession(date)` return a session strictly after or before the input, whether or not the input itself is a session.
- `AddTradingSessions(date, n)` counts strictly after the input for positive `n` and strictly before for negative `n`; zero returns the input unchanged.
- `CountTradingSessions(start, end)` is inclusive at both ends and rejects a reversed range.
- `FirstSupportedTradingSession` and `LastSupportedTradingSession` expose the inclusive trading-session bounds supported by that calendar instance.

The legacy `IMarketCalendar` contract remains available. `UsEquityTradingCalendar` implements both interfaces with the same arithmetic semantics.

## Included rules

### Calculated recurring closures

Weekends are closed. From the supported 1971 start, the calculated rules close for New Year's Day, Washington's Birthday/Presidents' Day (third Monday in February), Good Friday, Memorial Day (last Monday in May), Independence Day, Labor Day, Thanksgiving, and Christmas. Martin Luther King Jr. Day is included from 1998; Juneteenth is included from 2022. For New Year's Day specifically, Sunday January 1 is observed on Monday January 2; Saturday January 1 does **not** close the preceding Friday. Independence Day and Christmas use the Friday observation when they fall on Saturday and the Monday observation when they fall on Sunday. Cross-year observed dates are assigned to the year of the weekday closure.

`UsEquityHolidayRules` calculates these recurring weekday closures. It does not contain a historical archive of official exchange calendars.

### Manually supplied exceptional closures

Known exceptional closures can be supplied explicitly to a calendar instance. These dates are copied into an immutable set and affect only that instance. They are not sourced from a service or bundled historical list; the caller is responsible for supplying authoritative dates.

## Coverage limits

The supported range begins in 1971 because the implementation uses the Uniform Monday Holiday Act rules for Washington's Birthday and Memorial Day; it makes no claim to model their pre-1971 fixed-date rules. The calendar also does not model early closes, exchange-specific one-off differences, emergency closures unless explicitly supplied, or every historical rule change. It is not evidence of actual past exchange operations and should be checked against an authoritative source for historical research. Unsupported exchange identifiers and dates are never silently treated as US sessions.
