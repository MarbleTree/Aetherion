# A1 Historical Import Specification v1

Configuration schema identifier: `aetherion.a1.historical-import-config.v1`
Research fingerprint schema identifier: `aetherion.a1.historical-import.v1`
Import schema version: `1`
Supported source format: `csv`

This specification describes the configuration accepted by the offline historical CSV importer. Unknown/unprovided semantics stay explicit; neither a provider name nor retrieval date implies an adjustment or availability policy.

## Required configuration

```json
{
  "schemaId": "aetherion.a1.historical-import-config.v1",
  "schemaVersion": 1,
  "sourceCsvPath": "prices.csv",
  "storageDirectory": "historical-store",
  "specification": {
	"importSchemaVersion": 1,
	"datasetIdentifier": "example-daily-v1",
	"instrument": { "instrumentId": "example-us-equity", "symbol": "EXAMPLE", "exchange": "XNYS", "currency": "USD", "assetType": "Equity" },
	"sourceIdentifier": "user-supplied",
	"sourceFormat": "csv",
	"sourceFormatVersion": "1",
	"sourceFilename": "prices.csv",
	"declaredMarket": "US",
	"declaredTimeZoneId": "America/New_York",
	"priceAdjustmentPolicy": "Unknown",
	"volumeAdjustmentPolicy": "Unknown",
	"providerRevisionIdentifier": null,
	"providerAdjustmentMethodology": null,
	"providerVolumeAdjustmentMethodology": null,
	"sourceRetrievedAtUtc": "2026-02-01T12:00:00Z",
	"availabilityPolicy": "UnknownHistoricalAvailability",
	"calendarIdentifier": "us-equity",
	"calendarVersion": "1.0",
	"exceptionalCalendarClosures": [],
	"missingSessionPolicy": "Warn",
	"duplicateSessionPolicy": "RejectImport",
	"invalidRowPolicy": "RejectImport",
	"importAdjustedCloseColumn": false,
	"importAvailabilityColumn": false,
	"importProviderRevisionColumn": false,
	"closeEqualsAdjustedCloseDeclared": false
  }
}
```

`sourceIdentifier`, market/time zone, retrieval time, provider revision, and methodologies may be null where unknown; the schema requires explicit policy choices. Currency is part of the `Instrument`. `sourceFilename` is a basename, not an arbitrary path. Timestamps must have UTC offset zero. Optional column flags must agree with the source header. `exceptionalCalendarClosures` are explicit, sorted, unique dates used with the supported calendar.

## Policy values

- `priceAdjustmentPolicy`: `Unknown`, `Raw`, `SplitAdjusted`, `DividendAdjusted`, `TotalReturnAdjusted`, `ProviderDefined`. `ProviderDefined` requires a nonempty `providerAdjustmentMethodology`; the value is recorded, never interpreted as an adjustment algorithm.
- `volumeAdjustmentPolicy`: `Unknown`, `Raw`, `SplitAdjusted`, `ProviderDefined`. `ProviderDefined` similarly requires an explicit methodology.
- `availabilityPolicy`: `UnknownHistoricalAvailability` or `ExplicitPerObservation`. The reserved `DocumentedProviderPolicy` value is not accepted in v1. Explicit availability requires importing `DataAvailableAtUtc`; unknown availability forbids that import flag.
- `missingSessionPolicy`: `Warn` or `RejectImport` for gaps between accepted observations.
- `duplicateSessionPolicy`: `RejectImport` or `ExcludeDuplicateRows` (the first source row wins and other rows are reported).
- `invalidRowPolicy`: `RejectImport` or `ExcludeInvalidRows`. Exclusion is explicit and every rejected row remains in the quality report; header/encoding/source-level errors remain fatal.

An optional adjusted-close column is retained separately from normalized adjusted close. Under `Unknown` or `Raw`, a supplied `AdjustedClose` is retained as source data but is not assigned normalized adjusted-close semantics; `Raw` also requires the supplied value to equal `Close`. `SplitAdjusted`, `DividendAdjusted`, `TotalReturnAdjusted`, or `ProviderDefined` explicitly declare the interpretation for that source value. `closeEqualsAdjustedCloseDeclared` is a separate explicit declaration; it is valid only for `Raw` policy when the adjusted-close column is not configured. `Close` is never substituted otherwise.

## CSV schema

Required exact header names, in any order:

```csv
Date,Open,High,Low,Close,Volume
```

Optional exact header names must each be enabled in the import configuration:

```csv
AdjustedClose,DataAvailableAtUtc,ProviderRevisionId
```

UTF-8 is required; one leading UTF-8 BOM is accepted. Dates use ISO `yyyy-MM-dd`; decimal values, including volume, use invariant-culture `.` notation; volume must be nonnegative. UTC availability values use a non-default ISO timestamp ending in `Z`. The CSV parser supports quoted fields/escaped quotes and rejects malformed records. Header names are case-sensitive; duplicate, missing, unconfigured, or configured-but-absent columns are errors.

The importer accepts up to 16 MiB. It records exact source bytes before normalization. Rows may arrive unsorted; normalized rows are stably ordered by date/source-row and a warning identifies reordered input.

## Row and calendar rules

Every accepted row must have a parseable session date, complete required fields, positive OHLC prices, a valid high/low relationship, valid adjusted close when supplied, nonnegative volume, a unique date under the chosen duplicate policy, and a trading session under the declared calendar. Invalid values are reported with source row and session where available. No forward-fill, interpolation, or adjustment is performed.

Missing sessions are detected only within the observed accepted date range. No expected start/end dates are inferred. `Warn` retains available observations and emits gap diagnostics; `RejectImport` makes gap findings fatal. Nontrading dates are never silently moved to another session.

## Availability semantics

`sourceRetrievedAtUtc` is when a source was retrieved. It is not used to populate per-row `DataAvailableAtUtc`. A row without an explicit valid availability timestamp under unknown availability remains unknown, even when retrieval time is supplied. Under `ExplicitPerObservation`, each accepted row must contain a UTC availability timestamp. No guessed end-of-day rule is implemented.

Provider revision metadata can be per row via `ProviderRevisionId` or declared as a dataset-level `providerRevisionIdentifier`; these identities are preserved separately. Neither proves complete historical revision history.

Timestamps and revision identifiers are declared source metadata, not independently verified evidence. A1.7.1 has no provider authentication, publication archive, or vintage-verification mechanism. A complete timestamp/revision set can indicate metadata completeness but cannot make the dataset independently verified or establish that adjusted values were historically available in their imported form.

## Import fingerprint

Research-content identity uses SHA-256 schema `aetherion.a1.historical-import.v1` and includes normalization algorithm identity `aetherion.a1.csv-importer.v1`, source-byte checksum, and canonical research-relevant configuration, including data interpretation, optional columns, calendar/closures, and row/session policies. An algorithm behavior change requires a new algorithm identity and therefore a different fingerprint. The manifest and normalized artifact retain the algorithm identity and readers reject unsupported versions. The fingerprint excludes operational ID, import timestamp, output/store/config paths, source filename, and source retrieval timestamp. A0 and A1 fingerprint schema v1 contracts/vectors are unchanged.
