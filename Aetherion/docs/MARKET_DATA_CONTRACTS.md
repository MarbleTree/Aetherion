# Aetherion Market Data Domain Contracts

**Status:** Domain contracts were introduced in A0.1; offline calendar, validation, and CSV fixture preparation were added in A0.2. No external market-data fetching, database persistence, adjustment calculations, or forecasting is implemented.

## Instrument identity

`Instrument.InstrumentId` is the stable identity and is compared using ordinal, case-sensitive equality. Symbol, exchange, currency, and asset type are descriptive attributes and do not participate in equality. A ticker rename is represented by a new immutable `Instrument` value with the same stable ID and updated symbol. A historical snapshot keeps the instrument value attached to each bar, so older and newer ticker symbols can coexist for the same identity. A symbol-history/mapping service is deferred.

Symbols are trimmed and normalized to uppercase, and may not contain whitespace or control characters. Exchange and currency identifiers are trimmed, normalized to uppercase, and accept generic ASCII identifier tokens; no US-only exchange or currency assumption is built in. Asset types currently include `Equity` and `Etf`.

## MarketBar and adjustment semantics

`MarketBar` stores raw OHLC values as positive `decimal`s. High must be at least low; open and close must lie within that raw range. Volume is a non-negative `decimal` so fractional quantities retain precision. `AdjustedClose` is nullable and positive when present; it is deliberately not constrained to the raw OHLC range.

`PriceAdjustmentPolicy` explicitly distinguishes `Raw`, `SplitAdjusted`, `DividendAdjusted`, `TotalReturnAdjusted`, `ProviderDefined`, and `Unknown`. The policy describes the optional adjusted-close value; OHLC remains raw. `Raw` adjusted close, if supplied, must equal raw close. Non-raw adjustment policies require an adjusted-close value. Provider-defined policies require provenance with an explicit provider adjustment description. An unknown policy remains unknown; Aetherion does not guess from the data.

No adjustment factors or corporate actions are calculated in A0.1.

## Provenance and time

`MarketDataProvenance` is immutable and records a source ID, optional dataset ID, optional retrieval timestamp, optional data-availability timestamp, adjustment policy, optional provider revision ID, and optional provider-defined adjustment description. Retrieval time is required by default; only the historical retrospective adapter opts into a null retrieval value when the source time is unknown.

All timestamps use `DateTimeOffset` and constructors require offset zero (UTC); values are not silently converted. The timestamps mean different things:

- Session date: the market session represented by a bar.
- Data availability: when the information was available to a hypothetical strategy.
- Retrieval: when Aetherion obtained it.
- Snapshot creation: when the immutable snapshot was constructed.

Retrieval or snapshot creation time is never substituted for unknown historical availability. Unknown retrieval remains null when explicitly admitted for retrospective historical research; strict point-in-time admission requires known source retrieval time and complete explicit per-observation availability. Bar-level provenance overrides snapshot-level provenance, including when bar-level availability is explicitly unknown.
An independently constructed bar without bar-level provenance has no historical availability claim; when it is included in a snapshot, snapshot-level provenance supplies the explicit dataset-wide default.

## Snapshot and point-in-time selection

`MarketDataSnapshot` is an immutable Domain value containing a caller-supplied snapshot ID, instrument identity, copied immutable ordered bars, snapshot provenance, UTC creation time, dataset version, and derived coverage dates. It rejects empty data, mixed instrument identities, duplicate/out-of-order sessions, adjustment-policy mismatches, and bar provenance with conflicting source ID, dataset ID, or provider-defined adjustment description. Bars may carry their own revision and availability metadata. Different historical revisions are represented as separate immutable snapshots/dataset versions; no revision registry or replacement behavior is implemented.

`GetAvailabilityStatus(sessionDate, cutoffUtc)` returns `Available`, `NotAvailable`, or `Unknown`; availability at the cutoff itself is included. `GetBarsAvailableAt(cutoffUtc)` includes only known-available bars and excludes both later and unknown observations. Future research code should consume this filtered collection rather than the unfiltered snapshot `Bars` collection when constructing a historical training slice.

The snapshot ID and dataset version are supplied by the caller. A0.3 computes a versioned SHA-256 content fingerprint from research-relevant snapshot content; assigned IDs and operational timestamps are excluded. See [`EXPERIMENT_REPRODUCIBILITY.md`](EXPERIMENT_REPRODUCIBILITY.md) for the canonical identity contract.

## A0.2 preparation contracts

`ITradingCalendar` separates trading sessions from calendar days. `UsEquityTradingCalendar` supports the explicitly selected NYSE, Nasdaq, and NYSE Arca identifiers, recurring standard US equity holidays, observed fixed-date holidays, Good Friday, and optional exceptional closures. Its supported date range is 1971–2200. It is a deterministic rule calendar, not a historically authoritative exchange schedule; see [`TRADING_CALENDAR.md`](TRADING_CALENDAR.md).

`MarketDataValidator` checks candidate bars before snapshot construction and emits stable diagnostic codes with error, warning, or informational severity. Errors block CSV snapshot creation. Missing expected trading sessions are warnings by default, so sparse coverage does not automatically prevent snapshot creation. Set `RequireCompleteSessions` to make each detected missing session an error; this strict option blocks CSV snapshot creation when gaps are present. Warnings (including unknown availability, missing adjusted close, missing sessions in default mode, and configured suspicious changes) do not mutate data. Missing expected dates can be checked by supplying an expected range; suspicious price and volume thresholds are opt-in. The validator does not infer a provider's intended adjustment policy or repair data.

Diagnostics are ordered by session date (date-less diagnostics first), source row number, code, and message. Errors include invalid/mixed instruments, non-session or unsupported dates, duplicate/out-of-order sessions, adjustment-policy mismatches, missing dataset identity, inconsistent provenance, and malformed CSV/schema/value data. Warnings include unknown availability, unknown adjustment policy, missing expected sessions, configured suspicious price/volume changes, data outside a requested range, and stale/incomplete coverage. Missing adjusted close is a warning by default and becomes an error when `RequireAdjustedClose` is set. Informational severity is reserved for future non-blocking observations; the initial validator emits no informational diagnostics.

The CSV fixture loader accepts only the versioned schema documented in [`CSV_FIXTURE_FORMAT.md`](CSV_FIXTURE_FORMAT.md). It requires UTF-8 and invariant numeric/date formats, parses quoted fields, reports source physical line numbers, and does not sort, fill gaps, interpolate, or return a successful partial snapshot. A blank historical availability field remains unknown even if the dataset-level provenance has other timestamps. Loader configuration supplies the instrument, single-source dataset provenance, exchange calendar, snapshot ID, creation time, and dataset version.

## Compatibility and deferred work

A0.0 `Instrument` equality compared all record properties; A0.1 deliberately changes equality to stable instrument ID. `MarketBar.AdjustedClose` is now nullable and `Volume` is now decimal; existing constructor calls with a decimal adjusted close and integral volume remain source-compatible through numeric conversion, but callers assigning these properties to non-nullable decimal/long variables may need adjustment. The prior adapter-layer `Aetherion.MarketData.Contracts.MarketDataSnapshot` has moved to `Aetherion.Domain.MarketData.MarketDataSnapshot`; this is an API namespace/constructor change required to make the snapshot a domain contract. The store abstraction now consumes the Domain type.

Deferred: symbol history, provider-specific availability research, adjustment/corporate-action processing, comprehensive historical calendars and early closes, external ingestion, persistence, and walk-forward execution. Unknown availability must remain excluded from a point-in-time training view until a later milestone defines an explicit policy.
