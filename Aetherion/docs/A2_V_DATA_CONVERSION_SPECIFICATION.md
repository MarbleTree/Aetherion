# Aetherion A2-V — Market Data Conversion Specification

**Status: Proposed for review; no converter or schema is implemented.** The conversion path is offline: it parses caller-supplied bytes and never performs acquisition, authentication, retries, or network access.

## Responsibilities and reuse

`Aetherion.MarketData` owns provider-specific parsing, conversion diagnostics, provider metadata, and export to the existing A1.7.1 CSV interchange. `Aetherion.Application` owns import/replay orchestration. The existing `HistoricalDatasetImportWorkflow`, `CsvHistoricalMarketDataImporter`, `HistoricalDatasetImportSpecification`, validation, fingerprinting, artifact store, and import readiness remain the canonical admission path. The converter must not duplicate `MarketDataSnapshot`, `MarketBar`, market-data validation, calendars, or the A1.7.1 import fingerprint.

The conversion output is a normalized CSV file plus a versioned conversion report. The report carries provider-specific details not represented in A1.7.1 v1 and links source JSON bytes to exact generated CSV bytes. The A1 import fingerprint continues to identify the CSV bytes/configuration under its existing algorithm; it is not changed to pretend it includes the upstream JSON or converter identity.

## Proposed small conversion API

Names are illustrative and can be adapted to repository conventions without changing responsibilities:

| Contract | Purpose |
|---|---|
| `IMarketDataConverter` | Converts a supplied `Stream`/bounded byte sequence for one declared provider and format; no acquisition methods. |
| `MarketDataProviderDescriptor` | Stable provider ID, accepted source-format IDs/versions, and supported intervals/markets. Descriptive only; no claims that a provider API is accessible. |
| `MarketDataConversionRequest` | Provider/format, source filename and supplied bytes, user-declared instrument mapping, source retrieval evidence if independently supplied, last-completed-session policy, output policy, and bounded resource options. |
| `MarketDataConversionResult` | Deterministic canonical CSV bytes plus the conversion report and diagnostics; invalid source-level shape returns an explicit failure, not a partial success-shaped dataset. |
| `MarketDataConverterRegistry` | Small explicit mapping from provider/format ID to converter. Avoid assembly scanning, reflection plugin discovery, broad DI frameworks, and provider-specific logic in CLI. |

A provider-neutral canonical output remains the A1.7.1 CSV contract rather than a parallel internal market-data object. The first registry contains only Yahoo Finance Chart JSON. Generic JSON/CSV and other provider converters are future additions behind the same small request/result boundary; do not assume any provider supplies usable historical data.

## Yahoo Chart JSON scope and structure

Initial supported input is a user-provided UTF-8 Yahoo Finance **daily** chart response for one result/instrument, with the documented structure:

```text
chart.error
chart.result[0].meta
chart.result[0].timestamp
chart.result[0].indicators.quote[0].open
chart.result[0].indicators.quote[0].high
chart.result[0].indicators.quote[0].low
chart.result[0].indicators.quote[0].close
chart.result[0].indicators.quote[0].volume
chart.result[0].indicators.adjclose[0].adjclose
```

Read applicable metadata: `symbol`, `instrumentType`, `exchangeName`, `fullExchangeName`, `exchangeTimezoneName`, `currency`, and `dataGranularity`. The converter requires enough metadata (or explicit caller mapping) to resolve instrument, exchange, currency, timezone, and daily granularity. Map only known exchange/instrument values through a small explicit map; unknown values require an explicit user mapping or are rejected. The stable Aetherion instrument ID must be declared/mapped, not guessed from a ticker alone.

Reject malformed JSON, duplicate JSON object properties, non-null `chart.error`, missing/empty result, multiple results, unsupported interval, missing required arrays/metadata, and inconsistent array lengths. A present adjusted-close array must have exactly the timestamp count. Unsupported multi-instrument forms fail explicitly. Apply strict UTF-8 parsing, a 16 MiB source-size limit (aligned with the existing importer), a JSON maximum depth of 32, a bounded daily-row limit (proposed 250,000), and bounded diagnostics. Exceeding any limit fails before output publication.

Use `System.Text.Json` from the .NET 10 platform; no new JSON package is required. Parse Unix **seconds** as signed 64-bit integers. Convert each timestamp with `DateTimeOffset.FromUnixTimeSeconds`, then through the response's declared exchange timezone using `TimeZoneInfo`, and take the exchange-local date. Do not use the machine timezone. Daylight-saving transitions are handled by the timezone rules for each timestamp. Unsupported/invalid timezone identifiers fail or require an explicit supported mapping; do not fall back to UTC/local time.

Align every OHLCV/adjusted-close element to the original timestamp index. Never zip by filtered values, shift later array elements, or sort during conversion. Required arrays must have equal lengths; a mismatch is a source-level error because correspondence is ambiguous. For null individual elements, preserve the original row position in the output as a blank cell where the A1 CSV schema can represent it and emit a row/index diagnostic; the existing importer then applies its configured required-field/adjusted-close validation and records the row outcome. A null/unparseable timestamp has no session date and is an explicit excluded source index in the report. Keep parseable but invalid prices/volume in the CSV for existing validation to reject/report; do not drop valid-looking extreme movements based on magnitude.

Convert numeric JSON tokens directly to `decimal` when representable, never through `double`. Preserve source decimal precision and integer volume when applicable. Values outside decimal range or nonnumeric values generate explicit diagnostics. Financial bounds, OHLC relationships, duplicate-session policy, nontrading dates, and missing-calendar-session policy are validated by the existing A1.7.1 importer, not reimplemented in the converter. Detect duplicate local session dates and report source indices; default import policy remains `RejectImport` unless the user explicitly selects the existing duplicate exclusion policy.

## Daily completion policy

A historical chart response can include an in-progress daily observation. `regularMarketTime`, file timestamps, the source's last timestamp, conversion time, and import time do not prove that the daily bar is complete or establish its historical availability.

The conversion request must make completion handling explicit:

- Preferred: require a user-supplied `lastCompletedSessionDate` in the exchange's local calendar, supported by the user's data-acquisition evidence. Include observations on or before that date; retain later rows in conversion diagnostics as excluded with reason `after_declared_last_completed_session`.
- Alternative: an explicit `excludeLastObservation` policy excludes exactly the final source timestamp row and records its source index/date/reason.
- If neither policy is supplied and the terminal session cannot be established as complete, fail with `latest_observation_completion_unknown` rather than guessing.

The supplied completion boundary is not historical availability evidence and does not create per-row `DataAvailableAtUtc`. The policy and value are recorded in the conversion report and A2-V configuration. The calendar validates session dates; it does not assert source completeness.

## Canonical CSV and importer compatibility

The output is UTF-8 without BOM, uses invariant-culture numbers, ISO `yyyy-MM-dd` dates, deterministic field order, and deterministic line endings. Default header:

```csv
Date,Open,High,Low,Close,AdjustedClose,Volume
```

When genuine per-row availability or provider-revision fields are available from a separately documented source, append the existing exact optional columns `DataAvailableAtUtc` and/or `ProviderRevisionId` and configure the A1 importer flags accordingly. Yahoo chart JSON alone does not provide trustworthy row-availability timestamps or revision identities; do not infer them from `regularMarketTime`, timestamps, or metadata. In that ordinary case omit those optional columns and use `UnknownHistoricalAvailability`.

Write decimals invariantly without binary floating point or locale-sensitive separators. Serialize integral volume without a fractional suffix where the decimal is integral. Preserve the `adjclose` value in `AdjustedClose`; do not synthesize it from `close`. If the adjusted-close array is absent, conversion can still produce an auditable CSV with the adjusted-close column omitted and a blocking replay-readiness diagnostic; it must not claim forecast readiness. If values are null, keep the aligned blank field and let the existing importer/readiness contract report missing adjusted close.

The generated A1 import configuration uses `sourceFormat: "csv"`, the existing v1 schema, a source filename matching the generated CSV basename, and the existing import policies. For a supplied Yahoo `adjclose` series, declare `ProviderDefined` only to retain that supplied adjusted value, with a precise caveat such as: `Yahoo chart adjclose series used as supplied; provider methodology, revision history, and historical vintage are not independently verified.` This is a declared interpretation, not a claim that the provider's adjustment methodology is known. Do not manufacture adjustment or volume semantics. If no defensible adjustment declaration can be made, use the existing `Unknown` policy, which must not be presented as a replay-ready adjusted-price dataset.

Default no-evidence import values are null source retrieval, `UnknownHistoricalAvailability`, no provider revision, and unknown volume-adjustment methodology. A user-supplied source-retrieval timestamp may be accepted only when supported by an independent acquisition record; it remains distinct from conversion/import timestamps. Strict point-in-time research from Yahoo JSON is rejected unless all existing strict A1 per-observation availability requirements are met using genuine external evidence. The expected default is retrospective with an explicit warning.

## Conversion report and provenance

Proposed report identifier: `aetherion.marketdata.conversion-report.v1`. Include:

- Provider ID, source-format ID/version, converter ID/version, Aetherion output CSV schema ID, and conversion configuration.
- Original source filename (basename), source SHA-256 over exact input bytes, converted CSV SHA-256 over exact output bytes, output row count, source timestamp count, included/excluded/blank-row counts, and row-index/date/reason diagnostics.
- Yahoo metadata as supplied, caller overrides, mapped Aetherion instrument/exchange/currency/timezone, daily interval, declared last-completed-session rule, and configured calendar identity/version.
- Price/volume interpretation and adjustment methodology status; retrieval and historical-availability evidence states; provider revision state; explicit warnings that checksums do not authenticate source or licensing claims.
- Conversion execution UTC as operational metadata only. It must not be labeled or used as source retrieval time or per-observation availability.

The report is stored beside the generated CSV and is included by reference/hash in the A2-V replay manifest. The A1 import fingerprint remains over the CSV and its existing config only; the A2-V manifest binds source JSON hash, converter/version/config, CSV hash, import ID/fingerprint, research run ID/fingerprint, and output artifact checksums without altering A0/A1 schemas. Do not commit provider data or restricted derived CSVs/reports.

## Error and exclusion rules

Fatal conversion errors include malformed/oversized JSON, duplicate object keys, provider error response, unsupported/multiple result, missing required metadata/arrays, unsupported granularity/timezone, array-length mismatch, no usable timestamps, and inability to create deterministic output. They produce an explicit nonzero command result and no published partial conversion bundle.

Row-level conversion diagnostics preserve original index and available session date. Missing optional adjusted close does not cause close-to-adjusted substitution. Row-level required-field errors are then handled by the existing importer and its selected `RejectImport`/`ExcludeInvalidRows` policy; every exclusion remains visible. Duplicate sessions, invalid OHLC, nonpositive prices, negative volume, nontrading dates, and calendar gaps are not silently repaired or removed by the conversion layer. Only the explicit terminal-bar completion policy may exclude that observation before CSV and records the exclusion.

## Future providers

A future provider adds a converter descriptor/implementation, explicit metadata mapping, format-specific validation/provenance, and tests. It does not modify forecast models, TensorSpace, or the A1 CSV importer. Acquisition is a distinct future adapter that may deliver bounded streams to a converter but cannot be a dependency of this offline conversion API. No Yahoo downloader, API credential, brokerage integration, or claim that Google Finance/E-Trade/Schwab/etc. expose accessible historical APIs is in scope.
