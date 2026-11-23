# Aetherion Migration / Development Log

## 2026-11-22 — Design baseline v0.1
- Initial project design drafted; **no implementation claimed**.
- Next action: A0 market data fixture and CLI, following TensorSpace T0/T1.

## 2026-11-23 — A0.0 repository and solution foundation
- Created `Aetherion.slnx` with source projects:
  - `Aetherion.Domain`, `Aetherion.Analysis`, `Aetherion.Research`, `Aetherion.Application`, `Aetherion.MarketData`, `Aetherion.Cli`
- Created test projects:
  - `Aetherion.UnitTests`, `Aetherion.ResearchTests`, `Aetherion.IntegrationTests`
- Added centralized build/analyzer settings in `Directory.Build.props` and central package management in `Directory.Packages.props`.
- Added initial domain, market-data contracts, research runner scaffold, application coordinator, and CLI host/help output.
- Added architecture integration tests to verify:
  - Project dependency boundaries
  - TensorSpace package version pin (`TensorSpace.SignalProcessing` 1.0.0)
  - No TensorSpace dependency on Aetherion
- Temporary TensorSpace integration approach: consume local `.nupkg` artifacts via `RestoreAdditionalProjectSources` until published feeds are configured.
- Constraints honored: no forecasting-model implementation beyond deterministic baseline scaffold; no external market data provider integration, desktop UI, or database persistence.

## 2026-11-23 — A0.0 refinement
- Made the local TensorSpace NuGet feed configurable via `TensorSpaceLocalPackageFeed`; default: `TensorSpace/artifacts/packages`.
- Kept TensorSpace package versions centrally pinned (`TensorSpace.SignalProcessing` 1.0.0); Aetherion continues to consume public package contracts without TensorSpace project references or duplicated source.
- Documented package preparation and restore order in the repository README: pack TensorSpace.Core, pack TensorSpace.SignalProcessing into the local feed, then restore Aetherion with the feed property.
- Clarified the research runner and CLI output as a deterministic constant-price scaffold, not a validated forecasting model. No model identity/version was added because A0.0 has no existing model identity contract.
- Tightened CLI argument handling; supported forms remain `--help`/`-h`/`help`, `run`, and the existing no-argument run behavior. Unsupported commands/arguments return exit code 1; cancellation returns exit code 130.
- Added test coverage for package-only TensorSpace integration, CLI run/help/errors/cancellation, and scaffold labeling.
- Verification:
  - Packed TensorSpace.Core and TensorSpace.SignalProcessing 1.0.0 into `TensorSpace/artifacts/packages`.
	- `dotnet restore Aetherion.slnx` — succeeded using the default local feed.
  - `dotnet build Aetherion.slnx` — succeeded, 0 warnings, 0 errors.
  - `dotnet test Aetherion.slnx` — succeeded: 13 passed, 0 failed, 0 skipped.
  - `dotnet run --project src/Aetherion.Cli -- --help` — succeeded.
- Remaining limitations are unchanged: no validated forecasting model, provider, persistence, or UI; published TensorSpace feed/distribution is still undecided.

## 2026-11-23 — A0.1 financial domain contracts
- Added stable instrument identity with ordinal ID equality, validated generic exchange/currency tokens, current ticker metadata, and Equity/ETF asset types.
- Refined `MarketBar` with positive raw OHLC validation, nullable adjusted close, decimal volume, explicit adjustment policy, optional immutable provenance, and default-date rejection.
- Added UTC-validated `MarketDataProvenance`, explicit adjustment policies, and Domain-owned immutable `MarketDataSnapshot` with copied ordered bars, dataset version, coverage dates, and instrument/adjustment consistency checks.
- Added point-in-time status and filtered-bar methods: known availability at the cutoff is included; later and unknown observations are excluded. Bar-level provenance overrides snapshot-level defaults.
- Hardened `ResearchExperimentRequest` by copying input collections and requiring ordered bars for the requested stable instrument identity. Kept the deterministic A0.0 scaffold; it now fails explicitly instead of substituting raw close when adjusted close is missing.
- Compatibility changes are documented in `docs/MARKET_DATA_CONTRACTS.md`: `Instrument` equality now uses stable ID; `AdjustedClose` is nullable; `Volume` is decimal; `MarketDataSnapshot` moved from MarketData.Contracts to Domain.MarketData, and the snapshot-store interface now uses the Domain type.
- No TensorSpace or external dependencies were added. No ingestion, calendar, provider, persistence implementation, corporate-action processing, forecasting, or UI work was performed.
- Deferred: canonical SHA-256 snapshot fingerprinting (snapshot ID and dataset version are caller-supplied), symbol history, provider revision registry, and a complete walk-forward engine.
- Verification:
  - `dotnet restore Aetherion.slnx` — succeeded using the configured TensorSpace local package feed.
  - `dotnet build Aetherion.slnx` — succeeded, 0 warnings, 0 errors.
  - `dotnet test Aetherion.slnx` — succeeded: 49 unit, 5 research, and 10 integration tests passed (64 total; 0 failed, 0 skipped).
  - `dotnet run --project src/Aetherion.Cli -- --help` — succeeded.
  - `dotnet run --project src/Aetherion.Cli -- run` — succeeded and retained the deterministic A0.0 scaffold output.

## 2026-11-23 — A0.2 trading calendar, validation, and CSV fixtures
- Verified the committed A0.1 baseline before implementation: solution build succeeded with 0 warnings/errors and all 64 existing tests passed.
- Added `ITradingCalendar` and a deterministic US equity/ETF calendar for explicit NYSE, Nasdaq, and NYSE Arca selection. Recurring holiday rules cover weekends, observed fixed holidays, MLK Day (from 1998), Good Friday, Memorial Day, Juneteenth (from 2022), Independence Day, Labor Day, Thanksgiving, and Christmas. Exceptional closures are supplied per instance. The legacy `IMarketCalendar` remains implemented for compatibility.
- The initial calendar coverage claim of 1900–2200 was corrected in the A0.2 refinement below. Current support is 1971–2200; the calendar does not model early closes or provide an authoritative historical exchange schedule.
- Added structured, stable-code market-data diagnostics and configurable validation for instrument/session/order/duplicate/provenance/adjustment consistency, missing sessions and adjusted close, availability, suspicious price/volume changes, and expected coverage.
- Added CSV fixture schema v1 and a strict offline UTF-8 parser with invariant decimal/date/timestamp formats, quoted-field escaping and multiline handling, physical source line diagnostics, and no sorting, interpolation, or silent repair. Candidate data becomes an immutable snapshot only after blocking errors are absent.
- Enforced source, dataset, and adjustment metadata consistency for bar-level provenance in `MarketDataSnapshot`. CSV configuration retains explicit dataset identity and does not substitute retrieval or snapshot timestamps for unknown historical availability.
- Added synthetic deterministic fixtures plus calendar, validator, CSV, and CSV-to-snapshot integration tests. No provider, network dependency, database, external package, forecast model, or A0.3 experiment feature was added.
- Documentation updated: `README.md`, `docs/ARCHITECTURE.md`, `docs/MARKET_DATA_CONTRACTS.md`; created `docs/TRADING_CALENDAR.md` and `docs/CSV_FIXTURE_FORMAT.md`.
- Verification:
  - `dotnet restore Aetherion.slnx` — succeeded.
  - `dotnet build Aetherion.slnx` — succeeded, 0 warnings, 0 errors.
  - `dotnet test Aetherion.slnx` — 114 passed, 0 failed, 0 skipped.
  - `dotnet run --project src/Aetherion.Cli -- --help` and `dotnet run --project src/Aetherion.Cli -- run` — succeeded; the existing A0.0 scaffold remains unchanged.
- A0.3 snapshot/experiment fingerprints, providers, persistence, full historical calendars, and walk-forward work remain deferred.

## 2026-11-23 — A0.2 calendar and missing-session refinement
- Reviewed A0.2 implementation commit `2d33fd6`.
- Corrected NYSE New Year's observance: when January 1 falls on Saturday, the preceding Friday remains a trading session; when January 1 falls on Sunday, Monday January 2 remains the observed closure. Corrected the December 31, 2021 assertion and added Saturday cases for 2005, 2011, and 2022 and Sunday cases for 1984, 2006, 2017, and 2023.
- Restricted calculated calendar support to 1971–2200 instead of claiming pre-1971 reliability. Washington's Birthday and Memorial Day use modern Monday rules, so pre-1971 dates are explicitly unsupported. `docs/TRADING_CALENDAR.md` now distinguishes calculated recurring closures from caller-supplied exceptional closures and explains the historical-coverage limitations.
- Missing expected sessions remain warnings by default. Added opt-in `RequireCompleteSessions` strict mode, which promotes detected missing-session diagnostics to errors and blocks CSV snapshot creation; data is never filled or repaired.
- Verification: `dotnet restore Aetherion.slnx` succeeded; `dotnet build Aetherion.slnx` succeeded with 0 warnings and 0 errors; `dotnet test Aetherion.slnx` passed 104 unit, 5 research, and 13 integration tests (122 total; 0 failed, 0 skipped).
- Refinement implementation commit: `3fa617a285118dccb0c703d9bd2561c0475ca63a`.

## Log template
Date / milestone / commit / change / tests / deviations / decisions / next steps.
