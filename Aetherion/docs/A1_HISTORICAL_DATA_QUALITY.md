# A1 Historical Data Quality Report

Each import emits a deterministic `HistoricalDataQualityReport`, even when the data is rejected. Fatal source/specification issues and row/session warnings are distinct; diagnostics carry stable codes, severity, source row number, and session date when known. Excluding a row is never silent.

## Report fields

- `TotalInputRows`: source data records after the header, including empty records and malformed data records the CSV parser can identify. Header and bytes rejected before parsing are not observations.
- `AcceptedRows`: normalized observations retained after duplicate and row/calendar policies.
- `RejectedRows`: input data rows not accepted; it can include invalid, duplicate, or nontrading rows.
- `DuplicateSessionRows`: duplicate-session diagnostics (additional rows, not distinct date count).
- `MissingTradingSessions`: expected trading sessions strictly between the earliest/latest accepted dates that have no observation. Leading/trailing omissions cannot be inferred.
- `NonTradingDates`: source rows whose dates are not sessions on the configured calendar.
- `InvalidPrices`, `InvalidOhlcRelationships`, `InvalidVolumes`: counts of corresponding validation diagnostics, not a count of individual numeric cells.
- `MissingAdjustedCloseValues`: accepted observations with no semantically usable normalized adjusted close.
- `UnknownAvailabilityRows`: accepted observations whose historical availability is not known.
- `ProviderRevisionRows`: accepted observations carrying a per-row provider revision ID. Dataset-level revision identity is preserved in the specification and readiness assessment.
- `EarliestSession`, `LatestSession`: bounds among accepted rows, or null when none were accepted.
- `Warnings`, `Errors`: deterministic issue lists; fatal validation errors set readiness to `ImportRejected`.

## Validation and handling

The importer checks UTF-8, CSV syntax and header shape, ISO session dates, invariant decimal values, required field presence, positive OHLC prices, high/low relationships, adjusted-close validity, nonnegative integer volume, duplicate sessions, configured calendar sessions, and inter-observation gaps. Required fields cannot be missing or malformed. Out-of-order rows are normalized but reported. Exact source data is retained regardless of row exclusions.

Default policies reject duplicates, invalid rows, and missing trading sessions. `KeepFirst`, `ExcludeInvalidRows`, and gap warnings are explicit alternatives in the import specification. Duplicate exclusion retains the earliest source row for a date. A gap warning does not fabricate data. Header, invalid UTF-8, oversized source, or unsupported source/schema errors cannot be downgraded by row policies.

Adjusted-close checks distinguish the provider's source column from normalized research values. A value with unknown adjustment semantics is retained as `ProviderAdjustedClose` but remains unavailable as `NormalizedAdjustedClose`; a warning is emitted. `Close` is never substituted without the explicit equivalence declaration.

## Limits

The report describes checks against the selected calendar version and the supplied CSV only. The initial US-equity calendar is not a full historical exchange calendar and does not model every early close or exceptional event. Gap detection has no declared coverage window, so it cannot identify absent leading/trailing sessions. Quality checks do not prove source licensing, provenance authenticity, historical revision completeness, or correctness of provider corporate-action methodology.
