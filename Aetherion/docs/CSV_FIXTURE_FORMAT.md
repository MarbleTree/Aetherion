# Offline Market-Data CSV Fixture Format (v1)

## File structure

The file is strict UTF-8 (an optional UTF-8 BOM is accepted) and contains:

1. The exact first record `# Aetherion Market Data Fixture v1`.
2. A comma-separated header with each required column exactly once.
3. One or more data records.

Required column names are `SessionDate`, `Open`, `High`, `Low`, `Close`, `AdjustedClose`, `Volume`, `DataAvailableAtUtc`, and `ProviderRevisionId`. Column order is arbitrary; names are case-sensitive. Unknown, repeated, or missing columns are errors. The schema marker and header are single records.

The parser supports quoted fields, commas in quoted fields, escaped quotes represented as `""`, and multiline quoted fields. CRLF, LF, and CR record endings are accepted; line breaks inside a quoted field are normalized to LF. Quotes must follow CSV quoting rules. The source physical line where a record begins is included in row diagnostics.

## Value formats and blanks

- `SessionDate`: exact `yyyy-MM-dd`.
- OHLC, adjusted close, and volume: invariant-culture decimal notation with a decimal point, optional leading sign, and no thousands separators or exponent notation. Market-bar validation still requires positive OHLC, valid OHLC bounds, and non-negative volume.
- `DataAvailableAtUtc`: UTC timestamp `yyyy-MM-ddTHH:mm:ssZ` with optional 1–7 fractional-second digits before `Z`. Other offsets are not accepted.
- `AdjustedClose`: blank means unknown/missing; nonblank values follow the `MarketBar` adjustment-policy constraints.
- `DataAvailableAtUtc`: blank means historical availability is unknown. It is not replaced by retrieval or snapshot creation time or by the dataset-level timestamp.
- `ProviderRevisionId`: blank means use the dataset-level revision if configured; otherwise revision is unknown. A nonblank field is preserved as the bar-level revision.

Instrument identity, source ID, dataset ID, retrieval timestamp, adjustment policy/description, snapshot ID/creation time, and dataset version are supplied through `CsvFixtureLoadOptions`, not repeated in each row. This is a local fixture contract, not an external provider protocol.

## Loading and validation

`CsvMarketDataFixtureLoader` parses into candidate bars, runs `MarketDataValidator`, and creates an immutable `MarketDataSnapshot` only when there are no errors and at least one valid row. A missing trading session is a warning by default; setting `RequireCompleteSessions` makes gaps blocking errors. Other warnings do not modify data. Duplicate dates, invalid values, unknown schema versions, malformed quoting, inconsistent provenance, unsupported session dates, or other blocking errors prevent snapshot creation. Valid candidate rows remain available for diagnostics, but are never represented as a successful partial snapshot.

Input is limited to 16 MiB. The loader enforces this bound while reading both seekable and non-seekable streams and returns `csv.input_too_large` without parsing an oversized fixture.

Rows are not sorted or repaired. Missing sessions are diagnosed; prices and volumes are never interpolated or filled. Suspicious change warnings are emitted only when thresholds are configured. No network service is used.

## Example

```csv
# Aetherion Market Data Fixture v1
SessionDate,Open,High,Low,Close,AdjustedClose,Volume,DataAvailableAtUtc,ProviderRevisionId
2024-01-03,100,102,99,101,101,1000,2024-01-03T22:00:00Z,synthetic-rev-1
2024-01-04,101,103,100,102,102,1100,,synthetic-rev-2
```

The sample values are synthetic. The second row's historical availability is deliberately unknown despite having a revision ID.