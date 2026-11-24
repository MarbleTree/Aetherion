# Aetherion — Architecture

## Dependency boundaries
`Aetherion.Domain` owns `Instrument`, `MarketBar`, `MarketDataProvenance`, `MarketDataSnapshot`, and research value types; it has no UI/DB/provider/TensorSpace dependency. `Aetherion.Analysis` defines financial model interfaces and adapters to TensorSpace. `Aetherion.Research` owns experiment specifications, canonical fingerprints, manifests, and execution lifecycle records. `Aetherion.Application` coordinates use cases and owns the local JSON execution-store adapter. Infrastructure adapters implement provider/persistence contracts. Hosts: CLI first, WPF desktop later, ASP.NET Core API/web eventually.

## Target project map
```text
Aetherion/
  src/Aetherion.Domain
  src/Aetherion.Analysis
  src/Aetherion.Research
  src/Aetherion.Application
  src/Aetherion.MarketData
  src/Aetherion.Persistence.Sqlite   (later)
  src/Aetherion.Cli
  src/Aetherion.Desktop             (later)
  src/Aetherion.Api                 (later)
  src/Aetherion.Web                 (later)
  tests/Aetherion.UnitTests
  tests/Aetherion.ResearchTests
  tests/Aetherion.IntegrationTests
  docs/
```

## A0.0 implementation status
- Implemented in `Aetherion/Aetherion.slnx` with all `src/` and `tests/` projects above.
- `Aetherion.Analysis` consumes TensorSpace via `TensorSpace.SignalProcessing` package only.
- Temporary local package feed is configurable with `TensorSpaceLocalPackageFeed` in `Directory.Build.props`; its default is `TensorSpace/artifacts/packages`.
- Build TensorSpace.Core and TensorSpace.SignalProcessing packages into that feed before restoring Aetherion. The exact commands are in the repository README.

## Dependency rule
Aetherion may reference TensorSpace; TensorSpace must never reference Aetherion. Domain and Research do not depend on desktop/web hosts. Market data providers and storage are replaceable adapters. API and desktop invoke the same application use cases, not each other.

## A0.1 financial data contracts
- `Instrument` equality is based on the stable, ordinal instrument ID; symbols are descriptive and may differ across time.
- `MarketBar` contains raw OHLC, optional adjusted close, decimal volume, an explicit adjustment policy, and optional bar-level provenance.
- `MarketDataSnapshot` is an immutable Domain object with ordered bars, dataset version, provenance, creation time, and coverage range. Snapshot storage remains an interface in `Aetherion.MarketData`.
- Point-in-time selection includes only bars with a known availability timestamp at or before the UTC cutoff. Unknown availability is preserved and excluded, never inferred from retrieval or snapshot creation time.
- See [`MARKET_DATA_CONTRACTS.md`](MARKET_DATA_CONTRACTS.md) for validation, compatibility changes, and deferred decisions.

## A0.2 market-data preparation
- `Aetherion.MarketData` now contains the `ITradingCalendar` contract, an explicitly selected US equity/ETF calendar, structured candidate-data validation, and an offline versioned CSV fixture loader.
- The loader parses candidates without sorting or repairing them, runs validation, and constructs the immutable Domain snapshot only when there are no blocking errors. Warnings are retained; missing sessions and suspicious values are never filled or corrected.
- A0.2 enforces one snapshot source and dataset identity across bar provenance, as well as consistent adjustment policy and provider-defined adjustment description. Bar-level historical availability and revision metadata remain intact; unknown availability stays unknown.
- The US calendar implements recurring NYSE-style weekday holidays for supported exchanges and accepts caller-supplied exceptional closures. It is not a comprehensive historical exchange schedule and does not model early closes; see [`TRADING_CALENDAR.md`](TRADING_CALENDAR.md).
- CSV schema v1 and its strict parsing rules are documented in [`CSV_FIXTURE_FORMAT.md`](CSV_FIXTURE_FORMAT.md). No provider, network dependency, database, or numerical/forecasting model was added.

## A0.3 experiment identity and storage
- `Aetherion.Research` computes explicit schema-v1 SHA-256 identities for market-data snapshot content and research-relevant experiment specifications. Display names, assigned snapshot IDs, retrieval/creation timestamps, and execution metadata do not affect those identities.
- `Aetherion.Application` defines asynchronous execution-store contracts and a local versioned JSON implementation with duplicate protection, revision-checked lifecycle updates, and same-process serialization. Cross-process concurrent writers are unsupported; filesystem atomicity and crash durability are limited and documented.
- Implemented A0.3 flow: validated CSV snapshot -> snapshot fingerprint -> immutable specification -> specification fingerprint -> reproducibility manifest and execution record -> local JSON store. The existing constant-price CLI runner remains an A0.0 scaffold, not a validated model.
- Canonical field ordering, number/date rules, schema versioning, manifest metadata, lifecycle, storage behavior, and limitations are specified in [`EXPERIMENT_REPRODUCIBILITY.md`](EXPERIMENT_REPRODUCIBILITY.md).

## A0.4 research CLI and export workflow
- `Aetherion.Application` orchestrates strict versioned JSON configuration, config-relative local CSV loading, A0.2 validation/availability checks, existing A0.3 fingerprints, manifest creation, execution lifecycle persistence, and the unchanged constant-price research scaffold.
- The scaffold's durable result uses a schema-v1 JSON artifact under the execution store's `results/` subdirectory. Execution records remain in the A0.3 store root so existing record listing and storage APIs are preserved. Artifact publication precedes the Completed record update; there is no transaction spanning the files.
- CLI commands support research run, inspect, list, deterministic content export, and a distinct execution-audit JSON export. Content JSON/CSV omit execution-specific metadata; audit JSON intentionally includes it. Export publication is protected against silent overwrite and storage-directory conflicts.
- A0.4 adds no TensorSpace numerical adapter, forecasting model, walk-forward evaluation, metric, market-data provider, persistence database, or UI. Command/configuration and export schemas are described in [`RESEARCH_CLI.md`](RESEARCH_CLI.md) and [`RESEARCH_EXPORT_FORMATS.md`](RESEARCH_EXPORT_FORMATS.md).

## Future research flow
Validated point-in-time snapshot -> future model-specific training/evaluation use cases -> TensorSpace computation through `Aetherion.Analysis` -> immutable experiment results. A0.4 persists only the existing non-predictive constant-price scaffold output; it does not implement validated forecasting, training, walk-forward evaluation, metrics, or backtesting. Persist raw and adjusted data separately where possible.

## Model registry
Stable model ID/version and typed configuration; baseline random walk and drift, fixed-harmonic, later adaptive-wave, cross-asset and custom user equation. A model's fit artifact cannot see future actuals.

## Security and scalability
Local desktop uses trusted built-in model assemblies and SQLite; remote API later uses auth, quotas, tenant isolation, asynchronous jobs and request validation. Never execute user-supplied arbitrary C# or Python from an API request.
