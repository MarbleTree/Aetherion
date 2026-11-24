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

## 2026-11-23 — A0.3 experiment identity and local storage
- Added immutable experiment specifications with canonical positive, unique trading-session horizons and constrained immutable JSON model/evaluation configurations. Display names remain descriptive and do not affect research identity.
- Implemented explicit schema-v1 SHA-256 snapshot and experiment fingerprints. Snapshot identity includes stable instrument ID, dataset version, ordered bar dates/OHLCV/adjusted close/policy, and effective per-bar source/dataset/revision/availability/adjustment metadata; assigned snapshot ID, retrieval time, and snapshot creation time are excluded. Experiment identity includes specification/configuration schemas, instrument, snapshot fingerprint, horizons, model ID/version/configuration, evaluation configuration, and optional seed.
- Canonicalization uses explicitly ordered compact JSON, invariant normalized numbers, UTC timestamps, ISO session dates, sorted object keys, preserved array order, explicit nulls, UTF-8 without BOM, and versioned fingerprint identifiers. Fixed snapshot and experiment digest vectors are covered by research tests.
- Added immutable reproducibility manifests and execution records with separate GUID execution IDs, validated Created/Running/Completed/Failed/Canceled lifecycle transitions, immutable warnings/artifact references, and revision increments.
- Added Application execution-store contracts and a local versioned JSON store. Saves reject duplicate IDs; lifecycle updates require an expected revision and legal transition. Writes use same-directory temporary files and file-move publication; per-directory locking supports concurrent access within one process. Cross-process writers are unsupported, and filesystem atomic visibility/crash durability are not guaranteed beyond platform behavior.
- Added offline identity, lifecycle, storage, concurrency, malformed/schema, cancellation, deterministic-serialization, and CSV-to-fingerprint-to-store integration coverage. Updated README and architecture documentation; `docs/EXPERIMENT_REPRODUCIBILITY.md` documents the canonical format, identity semantics, storage guarantees, limitations, and deferred work.
- Preserved A0.0 CLI behavior and its constant-price scaffold; A0.3 does not add forecasting, training, walk-forward evaluation, metrics, providers, database persistence, or CLI export. Software versions unavailable to callers must be represented explicitly as `unknown`; floating-point bitwise equality across hardware/runtimes is not guaranteed.
- Verification using the configured TensorSpace local NuGet feed:
  - `dotnet restore Aetherion.slnx` — succeeded.
  - `dotnet build Aetherion.slnx` — succeeded, 0 warnings, 0 errors.
  - `dotnet test Aetherion.slnx` — 104 unit, 17 research, and 21 integration tests passed (142 total; 0 failed, 0 skipped).
  - `dotnet run --project src/Aetherion.Cli -- --help` and `dotnet run --project src/Aetherion.Cli -- run` — succeeded; CLI help and existing scaffold output are unchanged.
- A0.3 implementation commit: `99e7c59`.
- Stop for review; do not begin A0.4 before approval.

## 2026-11-23 — A0.3 optional lifecycle hardening
- Strengthened `ExperimentExecutionRecord.IsValidTransitionFrom()` to require a non-default UTC start at or after manifest creation for `Created -> Running`, reject a start timestamp for `Created -> Canceled`, and preserve the original start across `Running -> Completed/Failed/Canceled`.
- Kept execution ID, manifest, specification fingerprint, single-step revision sequencing, legal state transitions, and append-only warning/artifact validation. Revision overflow is rejected explicitly.
- Added direct-construction tests for valid and invalid timestamp transitions and identity/revision/append-only invariants; storage APIs and valid helper-driven lifecycle behavior are unchanged.
- Verification: `dotnet test Aetherion.slnx` passed 104 unit, 19 research, and 21 integration tests (144 total; 0 failed, 0 skipped).
- A0.3 remains stopped for review; no A0.4 functionality was started.

## 2026-11-24 — A0.4 research CLI, deterministic export, and reproducibility
- Added strict version-1 JSON run configuration with credential-field rejection, config-relative CSV/storage paths, explicit policy metadata, optional random seed, and optional historical-availability cutoff. The cutoff rejects unknown or unavailable rows; it does not invent availability or claim complete A1 leakage protection.
- Added Application orchestration that reuses A0.2 CSV validation/calendar and A0.3 snapshot/specification fingerprinting, manifest, and execution-store contracts. It persists Created -> Running -> Completed/Failed/Canceled lifecycle updates and reports terminal-state persistence failures without dropping the original failure.
- Added a versioned durable scaffold result artifact under `<store>/results/`, linked from the Completed record. This subdirectory keeps existing A0.3 root-level record listing/storage behavior unchanged. Artifact publication and record update are separate operations; orphan files and missing/corrupt completed-result references are explicit, non-transactional cases.
- Added JSON research-content and CSV content exports with fixed schema/property/column order, invariant values, UTF-8 without BOM, ISO session dates, deterministic row ordering, RFC 4180 CSV escaping, and no-overwrite-by-default safe publication. Added separate execution-audit JSON; execution-specific timestamps/IDs are not presented as deterministic content.
- Added `research run`, `inspect`, `list`, and `export`; kept legacy `run` and its behavior. Inspect/list/export require an explicit `--store` path since each run config may select an arbitrary storage directory. Added exit-code documentation and Ctrl+C cancellation support.
- Added synthetic sample fixture/configuration, `docs/RESEARCH_CLI.md`, `docs/RESEARCH_EXPORT_FORMATS.md`, and updates to README, architecture, reproducibility docs, and `.gitignore` for generated local store data.
- Added end-to-end coverage for repeated executions and identical content bytes, config-relative paths from differing working directories, cultures, data/config mutations, lifecycle reload/failure/cancellation, CSV escaping/BOM/line endings, CLI commands, no-overwrite/protected paths, missing/corrupt artifacts, unknown availability, and unsupported config schemas.
- No TensorSpace API/fingerprint schema changes, forecasting model, walk-forward evaluation, metric, market-data service, database, or UI was added. The existing constant-price scaffold remains explicitly non-predictive.
- Verification:
  - `dotnet build Aetherion.slnx` — succeeded, 0 warnings, 0 errors.
  - Unit tests — 104 passed; Research tests — 19 passed; Integration tests — 28 passed (151 total; 0 failed, 0 skipped).
  - Sample CLI run/help, legacy CLI run, research inspect/list/export, and repeated deterministic fingerprint/export comparison — verified separately before commit.
- A0.4 is complete and stopped for review; do not begin A0.5/A1.

## 2026-11-24 — A0.4 supported scaffold identity correction
- Enforced the implemented scaffold identity `constant-price-scaffold` version `a0` in `ResearchRunWorkflow` immediately after strict configuration parsing and before CSV loading or storage creation. Unsupported model IDs and versions now fail as configuration errors instead of being recorded as if that model had run.
- Added integration cases for an unsupported model ID and unsupported version; both verify rejection and that no execution store is created.
- Verification: `dotnet build Aetherion.slnx` succeeded with 0 warnings/errors; full solution tests passed (104 unit, 19 research, 30 integration; 153 total, 0 failed/skipped).
- This is a narrow A0.4 identity correction; no new model functionality or fingerprint schema change.

## A0.5 integration validation and A0 acceptance
- Verified branch `main` at baseline `ce146017cb70c748303e0420040c9941994ea363`; the worktree was clean before A0.5 changes.
- Reviewed all three test projects, the solution dependency graph, architecture/reproducibility/market-data/CLI/export documentation, and the offline workflow. Source dependencies remain acyclic: Domain has no project dependencies; MarketData -> Domain; Analysis -> Domain + TensorSpace.SignalProcessing 1.0.0; Research -> Domain + Analysis; Application -> Domain + Research + MarketData; CLI -> Application. Existing architecture tests enforce these boundaries and prohibit TensorSpace -> Aetherion references.
- Corrected a CLI error mapping defect: result-artifact persistence failures now attempt to persist `Failed` and return the documented storage error code 4 rather than execution code 1. Added an integration test that blocks artifact-directory creation and verifies both the exit code and persisted failure record.
- Added bounded local input reads: CSV fixtures are limited to 16 MiB; execution records and result artifacts are each limited to 64 MiB per file. Oversized files produce explicit validation/corruption errors. Configuration remains limited to 1 MiB and JSON depth 32.
- Added regression coverage for leap-day session arithmetic, sample forecast target dates crossing the 2024 MLK holiday, CLI audit export, documented research CLI exit-code mappings, duplicate JSON properties, and oversized storage files. Existing fixed fingerprint vectors were preserved.
- Reconciled the stale A0.3 market-data fingerprint description. CSV export is documented as machine-readable and not spreadsheet-safe; RFC 4180 quoting does not neutralize spreadsheet formulas. The export preserves source content rather than modifying identifiers, and users must not open exports containing untrusted strings in spreadsheet software.
- Verification: `dotnet restore Aetherion.slnx`, `dotnet build Aetherion.slnx --no-restore`, and `dotnet test Aetherion.slnx --no-build` succeeded; final test results were 106 Unit, 19 Research, and 33 Integration tests (158 total, 0 failed, 0 skipped). Build reported 0 warnings and 0 errors.
- Executed the committed synthetic configuration and fixture in an isolated temporary store: help, legacy run, research help/run/inspect/list, JSON export, CSV export, and audit JSON export succeeded. Two runs had distinct execution IDs and identical snapshot/specification fingerprints; research JSON and CSV were byte-identical. Target sessions were 2024-01-09, 2024-01-10, 2024-01-11, and 2024-01-16; the last correctly skipped the 2024-01-15 MLK holiday.
- Security findings and limitations are documented in `docs/A0_ACCEPTANCE_REPORT.md` and the export/CLI documents. No new model, data provider, database, UI, or A1 research capability was added. Recommendation: ACCEPT WITH DOCUMENTED LIMITATIONS; stop for review before A1.
- Added `docs/A0_ACCEPTANCE_REPORT.md` and `docs/A1_READINESS.md` as the requested A0.5 deliverables.

## A1.0 — Forecasting research architecture and contracts
- Verified the clean `main` baseline at `1c2b3b96fc984911a4f35a8c5b4ee244120943fc`; reviewed the A0 acceptance/readiness, architecture, reproducibility, market-data, Research, Application, and TensorSpace integration contracts. Baseline restore/build/tests passed with 158 tests.
- Added immutable, cancellation-aware forecast model identity/request/result contracts, explicit UTC point-in-time availability and origin/target mapping, status/diagnostic invariants, and versioned training-window, walk-forward, and evaluation policy specifications in `Aetherion.Research.Contracts`.
- Defined the initial cutoff as the origin adjusted-close observation's actual known UTC availability timestamp. No availability is inferred from dates, retrieval times, or snapshot creation. Unknown source availability cannot support a leakage-free claim.
- Inspected TensorSpace.SignalProcessing 1.0.0 public APIs: sampled uniform series, preprocessing/spectral candidate pipeline, explicit-frequency harmonic fitting, model evaluation/extrapolation, precision, errors, and cancellation limitations. No TensorSpace algorithm or public contract was copied or changed; no Aetherion forecast adapter was added.
- Added A1 forecasting, walk-forward, baseline, TensorSpace integration, and reproducibility designs plus ADR-A1-001 through ADR-A1-004. A1 identity/artifact schemas are planned as new versions; all A0 fingerprint vectors, artifacts, exports, and CLI remain unchanged.
- Added 12 Research contract tests for identity validation, cutoff/availability, request/result invariants, immutability, target mapping, schema versions, training/evaluation policies, and cancellation-token shape.
- Verification: `dotnet restore Aetherion.slnx`, `dotnet build Aetherion.slnx --no-restore`, and `dotnet test Aetherion.slnx --no-build` succeeded. Build: 0 warnings, 0 errors. Tests: 106 Unit, 31 Research, 33 Integration (170 total; 0 failed, 0 skipped). Existing CLI `--help` output was also verified unchanged.
- No baseline calculations, wave-based forecasts, walk-forward execution, metric calculation, persistence format, A1 fingerprint computation, CLI command, provider, or database were implemented. A1.0 stops for architecture/contract review; do not begin A1.1.

## A1.1 — Implement baseline forecast models
- Commit: `e1c2974d646efe580d54ff5249c1d781207f5138` (`A1.1: implement deterministic baseline forecasters`), based on reviewed A1.0 commit `23a3053bbd2e5b7da90dca6d139133b7768b6420`.
- Implemented `Aetherion.Research.Models.NaiveForecastModel` (`baseline.naive`, `1.0`) and `HistoricalDriftForecastModel` (`baseline.drift`, `1.0`). Both require canonical empty model configuration, consume only supplied request observations/targets, validate `ForecastModelResult` against the request, ignore seeds, and propagate cancellation.
- Naive repeats the eligible origin adjusted close at every explicit target. Drift uses consecutive one-session simple returns and integer-horizon compounding with checked decimal arithmetic; overflow and nonpositive growth/predictions become `NumericalFailure`, preserving successful results at unaffected horizons. Fewer than two observations yield per-target `InsufficientHistory`.
- Architectural decision/deviation: added the optional `TrainingSessionSequence` request contract, containing a caller-provided expected trading-session list and calendar identifier/version. Historical drift requires this calendar-derived sequence and returns per-target `InvalidInput` when absent or inconsistent. Research remains independent of the MarketData calendar implementation; the caller must establish the sequence's correctness. No calendar-day gap inference is performed.
- Added naive, drift, continuity-contract, and interface integration tests for deterministic arithmetic, horizons/targets, decimal overflow, per-horizon failures, insufficient history, missing sessions, weekend/holiday crossings, cancellation, culture/seed independence, and execution-order independence.
- Verification: `dotnet restore Aetherion.slnx`, `dotnet build Aetherion.slnx --no-restore`, and `dotnet test Aetherion.slnx --no-build` succeeded. Build: 0 warnings, 0 errors. Tests: 106 Unit, 64 Research, 35 Integration (205 total; 0 failed, 0 skipped). Existing CLI `--help` remains unchanged; A0 fingerprint tests pass.
- Updated baseline, architecture, readiness, walk-forward, and reproducibility documentation. No production project references, A0 fingerprints/artifacts, CLI commands, storage, walk-forward orchestration, evaluation metrics, TensorSpace forecasting, or persistence formats changed.
- A1.1 is complete and stopped for review. Session-sequence correctness still depends on the caller's calendar data; no claim of provider point-in-time truth or forecast accuracy is made. Do not begin A1.2 before review and acceptance.

## A1.2 — Walk-forward execution and leakage prevention
- Verified the accepted baseline at `1b9ca19b5ffd0db891db3af7690d993a4d6e3607` with a clean worktree. Baseline restore/build/tests passed: 205 tests, 0 warnings, 0 errors. The architecture document contained a duplicate A1.1 implementation section; consolidated it while updating the A1.2 documentation.
- Added `WalkForwardRequest`, explicit model/configuration definitions, `WalkForwardCoordinator`, `PointInTimeTrainingWindowBuilder`, and immutable in-memory origin/model/horizon result contracts in `Aetherion.Application.Research`. Application project references and dependency boundaries remain unchanged.
- Origins and targets are generated through the configured `ITradingCalendar` in trading-session order. The caller supplies calendar identifier/version because the existing calendar interface has no identity/version members. Origin cutoff is the exact effective availability timestamp of the origin adjusted-close observation; bar provenance overrides snapshot provenance. Unknown availability, missing adjusted close, and absent origin bars are explicit origin-level outcomes.
- Expanding history starts at the earliest adjusted-close observation eligible at that origin's cutoff, allowing history before evaluation begins. Rolling windows use the configured number of calendar sessions including the origin; they do not extend for missing bars. Strict windows reject gaps; permissive windows retain gaps without imputation. Minimum history counts eligible observations.
- The Research request contract now permits an expected training-session sequence to begin before the first supplied observation so a missing rolling-window prefix can be represented. Historical drift's exact-continuity check is unchanged and still returns `InvalidInput` for any mismatch. This is the only A1.1 public-contract validation change and is required to preserve calendar-derived gaps.
- Models execute sequentially in stable identity order with equivalent eligible observations and fixed seed/configuration. Current baselines accept only `{}` configuration, which is rejected before execution if nonempty. Model exceptions or invalid returned identities/shapes are retained as per-horizon `ModelFailure` outcomes and do not suppress other models/origins. Cancellation propagates and returns no completed ledger; fatal process exceptions propagate.
- Added 23 synthetic walk-forward integration tests plus one drift leading-gap test. Coverage includes future-price/target mutation, post-cutoff availability and delayed revision, model input isolation, fixed configuration, calendar stride/holiday/exception closures, expanding/rolling windows, strict/permissive gaps, insufficient/missing origins, unsupported ranges, result mismatches, failures, cancellation, determinism, and culture independence.
- Updated A1 walk-forward, architecture, baseline, readiness, reproducibility, and migration documentation. Documented that A0 snapshots do not retain full revision history and that source timestamps do not prove historical point-in-time truth. No metrics, TensorSpace forecasting, new CLI commands, persistence formats, A1 fingerprint, providers, or database were added.
- Verification: `dotnet restore Aetherion.slnx`, `dotnet build Aetherion.slnx --no-restore`, and `dotnet test Aetherion.slnx --no-build` succeeded. Build: 0 warnings, 0 errors. Tests: 106 Unit, 65 Research, 58 Integration (229 total; 0 failed, 0 skipped). CLI `--help` remains unchanged; A0 fingerprint tests pass.
- A1.2 stops here for review and acceptance; do not begin A1.3.

## A1.2 R1 — Rolling-window calendar boundary
- Starting from accepted A1.2 commit `5a05b1b9e3f27504efa78373ad5d0622a171af2a`, addressed the case where a valid early origin's rolling lookback requested unsupported earlier sessions and escaped from `PreviousTradingSession()`.
- Added `FirstSupportedTradingSession` and `LastSupportedTradingSession` to `ITradingCalendar`; `UsEquityTradingCalendar` computes these from its supported range and configured exceptional closures. This explicit capability avoids classifying generic calendar exceptions as insufficient history.
- Rolling-start resolution now returns an explicit unresolved outcome when the full configured lookback crosses the first supported session. The origin remains `InsufficientHistory` with its exact cutoff, planned targets, models, and horizons; diagnostic `walkforward.training_window.calendar_history_insufficient` explains that the full window is unavailable. Model calls are skipped, all horizon outcomes have `ForecastStatus.InsufficientHistory`, and no shortened window or predictions are produced. Calendar endpoints outside support remain rejected during origin planning; unexpected calendar errors still propagate.
- Added six regression tests for the first supported origin, nearby origins, earliest complete lookback, continuation across multiple origins, no silent shortening, and complete model/horizon retention. Existing unsupported-range coverage now uses rolling policy to verify invalid evaluation range behavior.
- Updated walk-forward and calendar documentation. Public contract change: implementers of `ITradingCalendar` must now provide first/last supported trading-session properties. No A1.3 work was started.
- Verification: `dotnet restore Aetherion.slnx` succeeded; `dotnet build Aetherion.slnx --no-restore` succeeded with 0 warnings and 0 errors; `dotnet test Aetherion.slnx --no-build` passed 106 Unit, 65 Research, and 64 Integration tests (235 total; 0 failed, 0 skipped).

## A1.3 — TensorSpace fixed-frequency harmonic forecasting
- Started from the accepted A1.2/R1 baseline `821bc45e884d08f2ed05d8b121bb7109b7a2fd4d`; baseline build and 235 tests passed before implementation.
- Added Analysis-owned harmonic regression contracts and a narrow `TensorSpaceHarmonicRegressionAdapter` using TensorSpace.SignalProcessing 1.0.0 public APIs. Added Research's versioned `TensorSpaceHarmonicForecastConfiguration` and `TensorSpaceHarmonicForecastModel` (`tensorspace.harmonic`, `1.0`); no TensorSpace source or public contract was changed.
- Replaced the walk-forward request's universal empty-configuration restriction with explicit validation: naive/drift still require `{}`, while harmonic permits only its strict version-1 schema. Model minimum history remains independent from the shared window minimum.
- The model requires exact expected-session continuity, fits one fixed frequency on dimensionless sample indices with the TensorSpace evaluator's explicit extrapolation option, retains numerical diagnostics, validates positive decimal/double conversions, and preserves independent per-horizon failures. No future outcomes, provider, clock, imputation, metrics, persistence, CLI, or A1 fingerprint was added.
- Added 11 Analysis unit tests, 13 Research tests, and 5 walk-forward integration tests. Synthetic harmonic and trend recovery use combined tolerance `1e-7 + 1e-10 * abs(expected)`; integration tests cover all three models, shared cutoff/targets, weekend/holiday mapping, future-price mutation, delayed data/gaps, model-specific insufficient history, configuration validation, and harmonic numerical failure isolation.
- Updated TensorSpace integration, forecasting architecture, walk-forward design, readiness, and migration documentation; added `docs/A1_HARMONIC_FORECAST_MODEL.md`. Documented that a successful harmonic fit does not establish financial predictive value and listed the fixed-frequency/nonstationarity/extrapolation/provenance/precision limitations.
- Verification: `dotnet restore Aetherion.slnx` succeeded; `dotnet build Aetherion.slnx --no-restore` succeeded with 0 warnings and 0 errors; `dotnet test Aetherion.slnx --no-build` passed 117 Unit, 78 Research, and 69 Integration tests (264 total; 0 failed, 0 skipped). CLI `--help` output was verified unchanged. TensorSpace package references remain confined to `Aetherion.Analysis`.
- A1.3 is complete and stopped for review; do not begin A1.4 before review and acceptance.

## A1.4 — Forecast evaluation and baseline comparison
- Started from the requested accepted A1.3 baseline `63eed731b2a4d26683b8118a55a54ad7d2f604f9`. Before implementation, restore/build succeeded with 0 warnings and 0 errors and the existing 264 tests passed (117 Unit, 78 Research, 69 Integration).
- Added immutable Research evaluation identities, input/record/aggregate/metric/comparison/result contracts, stable diagnostics, and `ForecastEvaluationCalculator`. It calculates decimal MAE, scaled-double RMSE, configured directional accuracy, and relative MAE from exact matched `baseline.naive` cohorts. Empty cohorts, zero naive error, strict missing-outcome rejection, numerical failures, and coverage counts remain explicit.
- Added Application `ForecastEvaluationRequest` and `ForecastEvaluationCoordinator`. It requires an explicit UTC as-of, compatible instrument/snapshot identity/adjustment/source/dataset/version metadata, resolves effective availability from bar provenance before snapshot provenance, and preserves every forecast row. The coordinator never invokes a forecasting model or changes predictions.
- Added origin adjusted-close preservation to `WalkForwardOriginResult`, captured at the exact forecasting cutoff; evaluation uses that saved value for direction comparisons. `WalkForwardResult` also retains model configurations and A0 snapshot content fingerprint for compatibility checks. The fingerprint is not an A1 identity.
- Compatibility decision: outcome snapshots must share snapshot ID and provenance/dataset/adjustment metadata. A changed content fingerprint is permitted under those checks and produces `evaluation.snapshot.content_differs`; supplied outcome data is used, but historical revisions are not reconstructed. The original origin price is never replaced by a revised outcome-snapshot origin price.
- Added Research metric tests for hand-calculated MAE/RMSE, all direction tie policies, relative ratios, zero denominator policies, empty/multiple-horizon cohorts, large values, duplicate/configuration/outcome conflicts, missing baselines, failures, deterministic ordering, and matched 40-versus-100-row coverage. Added Application integration coverage for three models, as-of boundaries, unknown/missing outcomes, revised origin/future outcomes, inclusive-window exclusion, strict policy, cancellation, and repeated evaluation.
- Added `docs/A1_FORECAST_EVALUATION.md`; updated forecasting architecture, walk-forward design, readiness, reproducibility design, and this migration log. No A1 fingerprint, persistent artifact, model tuning/selection, trading strategy, provider, CLI command, database, UI, Analysis/TensorSpace change, or forecasting algorithm change was made.
- Verification: `dotnet restore Aetherion.slnx` succeeded; `dotnet build Aetherion.slnx --no-restore` succeeded with 0 warnings and 0 errors; `dotnet test Aetherion.slnx --no-build` passed 117 Unit, 93 Research, and 75 Integration tests (285 total; 0 failed, 0 skipped). CLI `--help` remains unchanged and was verified. The implementation commit SHA is included in the completion report.
- A1.4 stops here for review and acceptance; do not begin A1.5.

## A1.4 R1 — MAE precision and zero-denominator safety
- Started from accepted A1.4 commit `fe3d88e1b5cda0b066b242f329048eda9559d21d` with a clean worktree. The prior incremental decimal mean could round a positive MAE (for example `(0m + 1e-28m) / 2`) to decimal zero, making the relative-MAE policy confuse underflow with an exactly zero naive-error cohort.
- Replaced the MAE mean calculation with a deterministic compensated binary64 mean over the original materialized decimal errors. Binary64 is authoritative for MAE values, matched MAEs, and relative-MAE division. All original errors are checked for exact zero before interpreting the denominator; a positive cohort must produce a finite positive mean or the metric reports `NumericalFailure`.
- Preserved the existing optional decimal fields without converting an inexact `double` back to `decimal`: `ExactPriceValue`, `ModelMatchedMae`, and `NaiveMatchedMae` are present only when the decimal online-mean steps are verified exact. They are null for decimal rounding/underflow while a valid finite double metric/ratio may still be returned. No public contract changed.
- Relative MAE uses the same materialized matched-cohort errors for exact-zero detection and calculation. Only a genuinely all-zero naive error cohort triggers `UndefinedZeroNaiveMae` or `RejectEvaluationWhenNaiveMaeIsZero`; positive decimal-underflow cohorts use their positive finite double denominator. No epsilon, clamp, or matched-cohort change was introduced.
- Added regression tests for two zero naive errors, one positive and extremely small naive errors, a positive MAE below decimal's minimum, mixed small/ordinary errors, very large values, matched underflow cohorts under the reject policy, repeated deterministic calculations, and existing zero-denominator behavior.
- Updated `docs/A1_FORECAST_EVALUATION.md`, the directly related numerical-policy descriptions in architecture/reproducibility documentation, and this migration log. Forecast generation, point-in-time outcome resolution, direction accuracy, coverage, A0 fingerprints, TensorSpace, and CLI remain unchanged.
- Verification: `dotnet restore Aetherion.slnx` succeeded; `dotnet build Aetherion.slnx --no-restore` succeeded with 0 warnings and 0 errors; `dotnet test Aetherion.slnx --no-build` passed 117 Unit, 97 Research, and 75 Integration tests (289 total; 0 failed, 0 skipped). A0 fingerprint regression tests are included in the passing suite, and CLI `--help` was verified unchanged. A1.4 R1 stops for review; do not begin A1.5.

## A1.5 — Reproducible research CLI, artifacts, and experiment identity
- Started from accepted baseline `1ea50c35d49dc1c46d000f3ee910171bc4489229`. Preflight confirmed the existing A1.2 walk-forward and A1.4 evaluation coordinators, validated CSV pipeline, A0 stores/fingerprint contracts, and CLI; baseline build and 289 tests passed before implementation.
- Added immutable `A1ResearchExperimentSpecification` with separate `aetherion.a1.research-spec.v1` SHA-256 identity. Its canonical JSON includes snapshot content fingerprints/provenance, calendar configuration/version, complete walk-forward/training/model/evaluation policies, explicit UTC evaluation-as-of, outcome snapshot provenance, and actual algorithm/numerical identities. A0 fingerprint bytes and vectors remain unchanged.
- Added strict version-1 offline run configuration and `A1ResearchExperimentRunner`; it validates declared snapshot/model/calendar/evaluation inputs and reuses the A1.2/A1.4 coordinators. Execution IDs/lifecycle are separate from experiment identity.
- Added a separate local A1 execution store and schemas for specification, forecast ledger, evaluation ledger, metrics, and execution manifest. Publication stages and validates JSON, records checksums, publishes the bundle, then transitions to Completed. Failures/cancellation are terminal lifecycle statuses; forecast failures and unknown outcomes remain explicit ledger rows. Same-process concurrency and non-transactional crash windows are documented.
- Added the `a1 run|list|inspect|export|compare` CLI namespace. Exports retain status/coverage and omit operational IDs/timestamps from research-content exports; compare reports input compatibility and cohort counts without ranking models.
- Added fixed fingerprint vector `aetherion.a1.research-spec.v1:346abab490cd073dd6d2f63c127170989fdb543a5021e525aee6d6811ad7c551`, strict-input, fingerprint-sensitivity, synthetic all-model workflow, repeated deterministic export, failed forecast/unknown outcome retention, artifact corruption/version rejection, cancellation, and execution-failure lifecycle tests.
- Added `docs/A1_RESEARCH_EXPERIMENT_SPECIFICATION.md`, `docs/A1_FINGERPRINT_SCHEMA_V1.md`, `docs/A1_ARTIFACT_SCHEMA_V1.md`, and `docs/A1_RESEARCH_CLI.md`; updated README, forecasting architecture, reproducibility design, readiness checklist, and this migration log.
- No forecasting algorithm, strategy, market-data provider, network dependency, database, UI, TensorSpace change, A0 schema migration, or dependency-boundary change was introduced. Limitations include source-availability/revision trust, floating-point cross-platform reproducibility, same-process-only store locking, and lack of a cross-file transaction.
- Verification: `dotnet restore Aetherion.slnx` succeeded; `dotnet build Aetherion.slnx --no-restore` succeeded with 0 warnings and 0 errors; `dotnet test Aetherion.slnx --no-build` passed 117 Unit, 103 Research, and 80 Integration tests (300 total; 0 failed, 0 skipped). The executable CLI ran the committed synthetic config offline through run/list/inspect, all four exports, and compare. It retained the harmonic insufficient-history row and missing next-session outcome. A0 `--help` and legacy `run` both succeeded unchanged. A0 fingerprint tests remain passing. The commit SHA is included in the completion report.
- A1.5 stops for review and acceptance; do not begin A1.6.

## Log template
Date / milestone / commit / change / tests / deviations / decisions / next steps.
