# Aetherion A2-V — Market Data Conversion Specification

**Status: A2-V.1 R1 accepted; A2-V.4 integrates the conversion-only CLI and replay pipeline.** The conversion path is offline: it parses caller-supplied bytes and never performs acquisition, authentication, retries, or network access. The conversion API remains in `Aetherion.MarketData`; CLI composition does not change A1 schemas, fingerprints, or importer behavior.

## Responsibilities and reuse

`Aetherion.MarketData` owns provider-specific parsing, conversion diagnostics, provider metadata, and export to the existing A1.7.1 CSV interchange. `Aetherion.Application` owns import/replay orchestration. The existing `HistoricalDatasetImportWorkflow`, `CsvHistoricalMarketDataImporter`, `HistoricalDatasetImportSpecification`, validation, fingerprinting, artifact store, and import readiness remain the canonical admission path. The converter must not duplicate `MarketDataSnapshot`, `MarketBar`, market-data validation, calendars, or the A1.7.1 import fingerprint.

The conversion output is a normalized CSV file plus a versioned conversion report. The report carries provider-specific details not represented in A1.7.1 v1 and links source JSON bytes to exact generated CSV bytes. The A1 import fingerprint continues to identify the CSV bytes/configuration under its existing algorithm; it is not changed to pretend it includes the upstream JSON or converter identity.

## Provider-independent conversion API

The provider-independent contracts are implemented in `Aetherion.MarketData.Conversion`:

| Contract | Purpose |
|---|---|
| `IMarketDataConverter` | Synchronously converts a supplied bounded byte sequence for one declared provider/format; no acquisition methods. |
| `MarketDataProviderDescriptor` / `MarketDataFormatDescriptor` | Stable provider, format/version, and supported-interval descriptors. They describe conversion capability, not provider API availability. |
| `MarketDataConversionRequest` | Provider/format, basename, source bytes, explicit `MarketDataInstrumentMapping`, calendar identity, one required completion policy, and optional source-retrieval timestamp plus caller evidence description. Source bytes at or below 16 MiB are copied into the request; larger inputs retain only their length and are neither copied nor retained. The converter rejects them before hashing. |
| `MarketDataConversionResult` | Immutable CSV bytes, versioned report, diagnostics and explicit failure code/message. Failure has empty CSV bytes and no output hash; no partial success-shaped dataset is returned. |
| `MarketDataConversionReport` / `MarketDataConversionDiagnostic` | Versioned provenance and conversion diagnostics, including zero-based original source array indices, sanitized bounded messages, and an explicit diagnostics-truncated flag/count. |
| `MarketDataConverterRegistry` | Explicit provider/format-to-converter mapping with trimmed, invariant-lowercase identifiers at registration and lookup; no assembly scanning, reflection discovery, or complex DI. |
| `MarketDataConversionReportSerializer` | Deterministic UTF-8 JSON serialization of the report shape (operational conversion time is expected to vary). |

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

Reject malformed JSON, duplicate JSON object properties, non-null `chart.error`, missing/empty result, multiple results, unsupported interval, missing required arrays/metadata, and inconsistent array lengths. A present adjusted-close array must have exactly the timestamp count. Unsupported multi-instrument forms fail explicitly. Apply strict UTF-8 parsing, a 16 MiB source-size limit (aligned with the existing importer), a JSON maximum depth of 32, a maximum of 250,000 daily rows, and bounded diagnostics. Exceeding any limit fails before output publication.

Use `System.Text.Json` from the .NET 10 platform; no new JSON package is required. Parse Unix **seconds** as signed 64-bit integers. Missing, null, malformed, fractional, or unrepresentable timestamp values are fatal and report the original zero-based array index. Validate the entire source sequence for chronological ordering **before** applying completion policy; any timestamp earlier than its predecessor is rejected, never sorted or repaired. Equal timestamps remain in source order and duplicate exchange-local dates are diagnosed for the A1.7.1 importer to adjudicate.

Convert each timestamp with `DateTimeOffset.FromUnixTimeSeconds`, then through the response's declared exchange timezone using `TimeZoneInfo`, and take the exchange-local date. Do not use the machine timezone. Daylight-saving transitions are handled by timezone rules for each timestamp. An explicit source-timezone-to-system-timezone mapping can be supplied; unsupported/invalid identifiers fail rather than falling back to UTC or local time.

Align every OHLCV/adjusted-close element to the original timestamp index. Never zip by filtered values, shift later array elements, or sort during conversion. Required arrays must have equal lengths; a mismatch is a source-level error because correspondence is ambiguous. For null individual price/volume elements, preserve the exact row position as a blank CSV cell and emit a row/index diagnostic; the existing importer then applies its configured required-field validation. A missing/null/malformed timestamp is never excluded as a row-level repair: conversion fails with its source index (or a timestamp-array error if the entire array is absent). Keep representable but financially invalid prices/volume in CSV for existing import validation; do not drop extreme movements based on magnitude.

Convert numeric JSON tokens directly to `decimal` without an intermediate `double`. The implementation parses the JSON number lexeme into an integer coefficient and scale, accepts only exactly representable .NET `decimal` values (96-bit coefficient, scale at most 28 after removing insignificant trailing zeroes), and rejects unsupported precision/range instead of rounding. Numeric tokens are limited to 128 characters and exponents to −1000…+1000 before representability checks. Null values become aligned blank fields; non-number JSON values and non-representable numbers fail conversion. Finite, exactly representable but financially invalid values are preserved for the existing importer. Financial bounds, OHLC relationships, nontrading dates, and missing-calendar-session policy are not reimplemented here. Duplicate exchange-local dates produce source-index diagnostics; default A1 import policy remains `RejectImport` unless the user selects its existing duplicate-exclusion policy.

## Resource and byte-format limits

The Yahoo converter exposes and enforces these limits before successful publication:

| Limit | Value and behavior |
|---|---|
| Source JSON bytes | 16 MiB, equal to `CsvHistoricalMarketDataImporter.MaximumSourceBytes`; oversize input is rejected before hashing or parsing, and its request stores only the original length (not a copy/reference to the caller's oversized buffer). |
| JSON nesting | `JsonDocumentOptions.MaxDepth = 32`; deeper input fails as malformed/unsupported JSON. |
| Timestamp rows | 250,000; larger arrays fail before allocating/processing the price arrays. |
| Numeric lexeme | 128 characters; exponent magnitude no greater than 1000; exact decimal representability still required. |
| Generated CSV bytes | 16 MiB including header and final newline, so output always fits the existing A1.7.1 source limit. Overflow fails and returns no CSV bytes/hash. |
| Stored diagnostics | At most 1,000 entries with messages sanitized of control characters and bounded to 512 characters. The report retains total `diagnosticCount` and sets `diagnosticsTruncated=true` when additional entries were suppressed; a fatal diagnostic is retained at the limit, and the failure code/message remain separately available in the result. |

CSV is UTF-8 without BOM, uses exact LF (`\n`) line endings including one final LF, invariant decimal formatting with no exponent and no unnecessary trailing zeroes, and fixed columns/order `Date,Open,High,Low,Close,AdjustedClose,Volume`. Output contains only ASCII date/numeric fields, so byte count is deterministic and equals the encoded byte length. Admitted source bytes are hashed exactly as supplied (including any valid UTF-8 BOM); rejected oversized input is not hashed and has a null source checksum. CSV hash covers the exact emitted bytes.

The A2-V.4 CLI checks source-file size before allocation and performs bounded reads that reject files which grow beyond the existing converter/importer limit during reading. Any future acquisition or file adapter must preserve this bound rather than materialize an unbounded input.

## Daily completion policy

A historical chart response can include an in-progress daily observation. `regularMarketTime`, file timestamps, the source's last timestamp, conversion time, and import time do not prove that the daily bar is complete or establish its historical availability.

The conversion request must make exactly one completion choice; the policy constructor rejects both choices supplied together and rejects neither choice supplied:

- Preferred: require a user-supplied `lastCompletedSessionDate` in the exchange's local calendar, supported by the user's data-acquisition evidence. Include observations on or before that date; retain later rows in conversion diagnostics as excluded with reason `after_declared_last_completed_session`.
- Alternative: an explicit `excludeLastObservation` policy excludes exactly the final source timestamp row and records its source index/date/reason. This user-declared exclusion **does not independently establish that any preceding observation is complete**.

The supplied completion boundary is not historical availability evidence and does not create per-row `DataAvailableAtUtc`. The policy and value are recorded in the conversion report and A2-V configuration. The calendar validates session dates; it does not assert source completeness.

## Canonical CSV and importer compatibility

The output is UTF-8 without BOM, uses invariant-culture numbers, ISO `yyyy-MM-dd` dates, deterministic field order and exact LF line endings. The `AdjustedClose` column is always present; when Yahoo omits the entire adjusted-close array or a particular value is null, its aligned field is blank and a diagnostic is emitted. Default header:

```csv
Date,Open,High,Low,Close,AdjustedClose,Volume
```

When genuine per-row availability or provider-revision fields are available from a separately documented source, append the existing exact optional columns `DataAvailableAtUtc` and/or `ProviderRevisionId` and configure the A1 importer flags accordingly. Yahoo chart JSON alone does not provide trustworthy row-availability timestamps or revision identities; do not infer them from `regularMarketTime`, timestamps, or metadata. In that ordinary case omit those optional columns and use `UnknownHistoricalAvailability`.

Write decimals invariantly without binary floating point, scientific notation, locale-sensitive separators, or rounding. Trailing fractional zeroes are removed; integer values, including volume, have no fractional suffix. Preserve the `adjclose` value in `AdjustedClose`; never synthesize it from `close`. If the adjusted-close array is absent, conversion can still produce an auditable CSV with blank adjusted-close cells and a blocking readiness consequence determined by the existing importer; it does not claim forecast readiness. Null required values remain blank and the importer applies existing rejection/exclusion policy.

The generated A1 import configuration uses `sourceFormat: "csv"`, the existing v1 schema, a source filename matching the generated CSV basename, and the existing import policies. For a supplied Yahoo `adjclose` series, declare `ProviderDefined` only to retain that supplied adjusted value, with a precise caveat such as: `Yahoo chart adjclose series used as supplied; provider methodology, revision history, and historical vintage are not independently verified.` This is a declared interpretation, not a claim that the provider's adjustment methodology is known. Do not manufacture adjustment or volume semantics. If no defensible adjustment declaration can be made, use the existing `Unknown` policy, which must not be presented as a replay-ready adjusted-price dataset.

Default no-evidence import values are null source retrieval, `UnknownHistoricalAvailability`, no provider revision, and unknown volume-adjustment methodology. The request accepts an optional retrieval timestamp only when accompanied by a caller-supplied evidence description; the report records that the description is not independently verified. The converter does not authenticate or prove that assertion. The timestamp remains distinct from conversion/import timestamps. Strict point-in-time research from Yahoo JSON is rejected unless all existing strict A1 per-observation availability requirements are met using genuine external evidence. The expected default is retrospective with an explicit warning.

## Conversion report and provenance

Implemented report identifier: `aetherion.marketdata.conversion-report.v1` (schema version 1), serialized by `MarketDataConversionReportSerializer`. The report contract's `sourceSha256` is nullable: it is the exact SHA-256 for admitted input and null only when an oversized input is rejected before hashing. This additive report-contract adjustment does not change A1 schemas or fingerprints. It records:

- Provider ID, source-format ID/version, converter ID/version, and Aetherion output CSV schema ID.
- Original source filename (basename), source SHA-256 over exact admitted input bytes (null when rejected before hashing), converted CSV SHA-256 over exact output bytes on success (null on failure), source timestamp count, included/excluded/blank-value counts, diagnostic count/truncation, and bounded, sanitized row-index/date/message diagnostics.
- Yahoo metadata as supplied, caller overrides, mapped Aetherion instrument/exchange/currency/timezone, daily interval, declared last-completed-session rule, and configured calendar identity/version.
- Price/volume interpretation and adjustment methodology status; retrieval and historical-availability states; provider revision state; retrieval-evidence description and an explicit `false` independent-verification flag; checksums do not authenticate source or licensing claims.
- Conversion execution UTC as operational metadata only. It must not be labeled or used as source retrieval time or per-observation availability.

The API returns report bytes through the serializer; A2-V.1 does not publish files or create a replay manifest. A later CLI milestone may store the report beside its CSV and reference/hash it in a replay manifest. The A1 import fingerprint remains over the CSV and its existing config only; a future A2-V manifest may bind source JSON hash, converter/version/config, CSV hash, import ID/fingerprint, research run ID/fingerprint, and output artifact checksums without altering A0/A1 schemas. Do not commit provider data or restricted derived CSVs/reports.

## Error and exclusion rules

Fatal conversion errors include malformed UTF-8/JSON, input/depth/row overflow, duplicate object keys, provider error response, unsupported/multiple result, missing required metadata/arrays, unsupported granularity/timezone, array-length mismatch, any invalid timestamp, out-of-order timestamps, unsupported numeric precision/range, CSV output overflow, and inability to create deterministic output. The API returns a failure result with actionable failure code/message, diagnostics where available, no CSV bytes, and no CSV hash; no CLI or partial output bundle is published. Diagnostic messages replace control characters with spaces, collapse whitespace, and are limited to 512 characters. When the diagnostic capacity is exhausted, a fatal error replaces a retained nonfatal item so that its code, severity, and source index remain reportable. Oversized input returns `sourceSha256: null`; no hash is attempted.

The A2-V.4 integration verifies consistency across the conversion request/report, exact generated CSV bytes, effective historical import configuration, and verified stored import before publication. It cross-checks instrument, exchange, calendar, timezone, currency, adjustment/volume semantics, availability policy, retrieval metadata/evidence, source checksum, and generated CSV checksum; after import it verifies the stored import source checksum equals the SHA-256 of the exact canonical CSV bytes used by the pipeline. For Yahoo input, caller declarations that assert unsupported provider facts (including close-equals-adjusted-close or a provider volume-adjustment methodology) are rejected. This restriction is Yahoo-specific; valid provenance supplied for independent canonical CSV input remains governed by the existing A1 contract. The manifest's source, conversion, CSV, import, and research identities therefore describe one data chain. This orchestration is a CLI composition responsibility; conversion remains provider-specific parsing/export only.

Row-level conversion diagnostics preserve original index and available session date. Missing optional adjusted close does not cause close-to-adjusted substitution. Row-level null price/volume values are aligned as blanks; the existing importer applies its selected `RejectImport`/`ExcludeInvalidRows` policy. Duplicate sessions, invalid OHLC, nonpositive prices, negative volume, nontrading dates, and calendar gaps are not silently repaired or removed by the conversion layer. Only the explicit completion policy may exclude observations before CSV, and every such exclusion is recorded. A last-completed-session date excludes later dates; terminal-row exclusion removes exactly the final source row and is not evidence that remaining rows are complete.

## API usage with synthetic input

The following is a local, synthetic example only. Save this response as `SYNTHETIC-chart.json`; its two dates are Jan. 8–9, 2024 in New York and its prices are fabricated. No network request is made by the converter.

```json
{
  "chart": {
	"result": [{
	  "meta": {
		"symbol": "SYNTH",
		"instrumentType": "EQUITY",
		"exchangeName": "NYSE",
		"fullExchangeName": "NYSE",
		"exchangeTimezoneName": "America/New_York",
		"currency": "USD",
		"dataGranularity": "1d"
	  },
	  "timestamp": [1704726000, 1704812400],
	  "indicators": {
		"quote": [{
		  "open": [100, 101], "high": [102, 103],
		  "low": [99, 100], "close": [101, 102], "volume": [1000, 1100]
		}],
		"adjclose": [{ "adjclose": [101, 102] }]
	  }
	}],
	"error": null
  }
}
```

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using Aetherion.Domain.Entities;
using Aetherion.MarketData.Conversion;

byte[] source = File.ReadAllBytes("SYNTHETIC-chart.json");
var instrument = new Instrument(
	"synthetic-test-instrument",
	"SYNTH",
	"NYSE",
	"USD",
	AssetType.Equity);
var mapping = new MarketDataInstrumentMapping(
	"SYNTH",
	instrument,
	[new KeyValuePair<string, string>("NYSE", "NYSE")]);
var request = new MarketDataConversionRequest(
	YahooFinanceChartJsonConverter.ProviderId,
	YahooFinanceChartJsonConverter.FormatId,
	"SYNTHETIC-chart.json",
	source,
	mapping,
	"XNYS",
	"test-calendar-v1",
	MarketDataCompletionPolicy.ThroughLastCompletedSession(new DateOnly(2024, 1, 9)));
var registry = new MarketDataConverterRegistry([new YahooFinanceChartJsonConverter()]);
MarketDataConversionResult result = registry
	.GetConverter(request.ProviderId, request.FormatId)
	.Convert(request);
if (!result.Succeeded)
{
	throw new InvalidDataException($"{result.FailureCode}: {result.FailureMessage}");
}

File.WriteAllBytes("SYNTHETIC-market-data.csv", result.CsvContent.ToArray());
File.WriteAllBytes(
	"SYNTHETIC-conversion-report.json",
	MarketDataConversionReportSerializer.Serialize(result.Report));
```

The generated CSV can then be supplied to `HistoricalDatasetImportWorkflow` with an existing `HistoricalDatasetImportSpecification`; conversion itself does not import data or make a readiness claim. Synthetic fixtures in the converter tests use Yahoo Chart response shape with `chart.result[0]`, `meta`, `timestamp`, `indicators.quote[0]`, and optional `indicators.adjclose[0].adjclose` arrays. No real provider response is required for testing.

## Future providers

A future provider adds a converter descriptor/implementation, explicit metadata mapping, format-specific validation/provenance, and tests. It does not modify forecast models, TensorSpace, or the A1 CSV importer. Acquisition is a distinct future adapter that may deliver bounded streams to a converter but cannot be a dependency of this offline conversion API. No Yahoo downloader, API credential, brokerage integration, or claim that Google Finance/E-Trade/Schwab/etc. expose accessible historical APIs is in scope.
