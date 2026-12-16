# Aetherion — Architecture

## Dependency boundaries
`Aetherion.Analysis` defines numerical/financial model boundaries and adapters to TensorSpace. `Aetherion.Research` owns experiment specifications, canonical fingerprints, manifests, and execution lifecycle records. `Aetherion.Application` coordinates use cases and owns the local JSON execution-store adapter; it may depend on `Aetherion.Analysis` contracts/adapters, while Analysis remains independent of Application. TensorSpace remains a generic numerical dependency and receives no financial metadata.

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
	src/Aetherion.Visualization        (proposed; A2-V, headless PNG only)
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
- Production projects use the accepted T5 archive feed at `TensorSpace.T5/artifacts/packages`; FD5.3 research projects use the authorized T2.6 feed at `TensorSpace/artifacts/packages`.
- `NuGet.T5.config` and `NuGet.T26.config` source-map `TensorSpace.*` packages exclusively to the matching feed. Keep their package caches, restore assets, build outputs, and test processes separate; never restore or test the full solution as one dependency graph.
- The T5 verifier is archive-only and fails closed if the accepted package bytes are missing or differ from their approved SHA-256 values. It never packs or substitutes a package.
- The FD5.3-R0 cross-platform diagnostic tests run in a separate T2.6-only job and are not production regression evidence. Production tests require the accepted T5 archives; missing archives block that validation rather than falling back to T2.6.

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

## A1.0 forecasting architecture and contracts
- Added immutable, cancellation-aware `IForecastModel` request/result contracts in `Aetherion.Research.Contracts`, including explicit origin information cutoff, eligible training-observation availability, horizon-to-target-session mapping, per-horizon status/diagnostics, and result validation against the request.
- Added versioned training-window, walk-forward, and evaluation-policy specifications. Their implementation defines contracts only; no forecast model, baseline calculation, walk-forward runner, metric, forecast artifact, A1 fingerprint, or CLI command was added.
- Initial cutoff policy is the known UTC availability time of the origin adjusted-close observation. Unknown historical availability is not inferred and cannot support a leakage-free claim. Training windows do not fill or interpolate missing sessions.
- A1 design, TensorSpace public API assessment, baseline definitions, walk-forward rules, and the A0/A1 schema boundary are documented in the A1 design documents and ADRs. A1.0 does not change A0 fingerprints, artifacts, exports, or TensorSpace contracts.

## A1.1 deterministic baseline models
- `Aetherion.Research.Models.NaiveForecastModel` (`baseline.naive`, `1.0`) repeats the request's origin adjusted close at every explicit target.
- `Aetherion.Research.Models.HistoricalDriftForecastModel` (`baseline.drift`, `1.0`) estimates mean consecutive one-session simple returns and compounds by the integer horizon using checked `decimal` arithmetic.
- Both accept only canonical empty model configuration, use the supplied immutable request only, validate results against the request, ignore optional random seeds, and propagate cancellation. Drift requires a caller-supplied calendar-derived `TrainingSessionSequence` (calendar ID/version and expected dates); the model rejects missing/unverified session continuity instead of guessing from calendar dates.
- Insufficient history, missing continuity, numeric overflow, and nonpositive forecasts are explicit per-horizon statuses with stable diagnostics. Per-horizon compounding failure does not discard other successful horizons.
- A1.1 adds no walk-forward runner, evaluation metric, TensorSpace forecast, persistence schema, or CLI command. A0 fingerprints, artifacts, exports, and scaffold behavior remain unchanged.

## Current A1 research flow
Validated point-in-time local snapshot -> Application constructs the versioned training window and calendar target mappings -> Research baseline or fixed-frequency harmonic model receives only eligible observations -> Analysis invokes TensorSpace public contracts where selected -> after prediction, the A1.4 evaluator receives the separate outcome snapshot -> the A1.5 runner fingerprints the complete specification and stages versioned forecast/evaluation/metric artifacts. This workflow is offline and does not provide predictive-performance or strategy claims. Persist raw and adjusted data separately where possible.

A1.7.2 adds a separate historical-research flow over checksum/replay-verified A1.7.1 imports. Strict historical runs reuse the A1.2 cutoff engine and A1.4 as-of evaluator. Retrospective runs use a bounded Application execution path and explicit retrospective evaluator entry point; they preserve unknown availability and never invent a cutoff. Both modes reuse the same model implementations, persist separate immutable research ledgers/reports, and disclose that CSV availability claims and historical adjusted-price vintages are not independently verified. See [`A1_HISTORICAL_RESEARCH_ARCHITECTURE.md`](A1_HISTORICAL_RESEARCH_ARCHITECTURE.md).

## Model identity and future models
`IForecastModel` has a stable identifier/version and optional canonical implementation metadata. A model's request excludes future outcomes; its result preserves per-horizon failure/no-signal status. Naive and historical drift baselines are implemented in A1.1; the fixed-frequency TensorSpace harmonic model is implemented in A1.3. A1.5 supports these existing models without a model registry or plugin framework.

## A1.5 experiment identity and artifacts
Research owns the versioned `A1ResearchExperimentSpecification` and independent A1 fingerprint schema. Application coordinates the existing walk-forward/evaluation coordinators and stores A1-specific schema-v1 specification, forecasts, evaluation, metrics, and manifest artifacts; it does not modify the A0 execution/artifact schemas. CLI owns `a1 run|list|inspect|export|compare`. The local JSON store stages artifact bundles and checksums, but does not provide a multi-file transaction or cross-process locking. See the dedicated A1.5 specification/fingerprint/artifact/CLI documents for canonicalization, lifecycle, reproducibility, and limitations.

## Security and scalability
Local desktop uses trusted built-in model assemblies and SQLite; remote API later uses auth, quotas, tenant isolation, asynchronous jobs and request validation. Never execute user-supplied arbitrary C# or Python from an API request.

## A2 modular analysis boundary (proposed)

The confirmed product requirement treats observation preparation/mapping, optional smoothing/transformation, optional descriptive/spectral analysis, optional curve fitting, optional forecasting/extrapolation, financial interpretation, historical evaluation, and visualization/artifacts as independently selectable capabilities. A configuration may stop after descriptive analysis; it does not have to fit or forecast. A small versioned capability catalog and compatibility validator is preferred to an arbitrary plugin framework. Each stage declares identity/version, configuration schema, input/output domain and units, sample/warm-up needs, coordinate alignment, endpoint/causality/extrapolation behavior, compatibility, diagnostics, and reproducibility identity.

For short-term analysis, Aetherion prepares a contiguous array of eligible observations with `t=0..N-1` and a parallel immutable map to source identity, original date, calendar, availability, eligibility and provenance. Calendar schedules and expected-session gaps remain separate metadata; they continue to determine exact forecast target dates and outcomes. No missing value is fabricated. A1 scheduled-session training and target semantics remain unchanged until a separately versioned design and implementation are accepted. TensorSpace owns reusable domain-neutral numerical algorithms; Aetherion owns financial data, mapping, profiles, composition, interpretation, evaluation and visualization. See [A2 modular analysis design](A2_MODULAR_ANALYSIS_DESIGN.md) and [TensorSpace capability gaps](A2_TENSORSPACE_CAPABILITY_GAPS.md).

### A2.1.1 configurable transformation ownership

`Aetherion.Analysis.Contracts` owns the versioned Identity/trailing-SMA configuration and immutable transformation result with original financial values, provenance, transformed/residual domains and coordinate mappings. `Aetherion.Analysis.TensorSpace` delegates numerical execution and residual calculation to the accepted T4 package, validating TensorSpace alignment diagnostics before mapping outputs to fitting observations. `Aetherion.Application.Research.Historical` composes the existing preparation workflow, derives rolling warm-up, rejects contradictory requests, and applies cancellation. TensorSpace receives only double-valued samples with interval one and unit `observation`; it owns no financial calendar, cutoff, provenance, targets or price semantics. A2.1.1 adds no forecasting, spectral orchestration, fitting, analysis-profile system or A1 contract changes. Dependency source/package hashes and restore instructions are recorded in [A2.1.1 Signal Transformation](A2_1_1_SIGNAL_TRANSFORMATION.md).

### A2.1.2 experimental design boundary (proposed)

The design-only A2.1.2.0 documents versioned descriptive experiment specifications, common cohorts, metric semantics and additive `aetherion.a2.*` artifact proposals. Future Aetherion Research/Application components own financial eligibility, source/date mapping, cohort logic, compatibility and orchestration. Reusable general-purpose statistics and discrete differences are a proposed narrow TensorSpace prerequisite; no A2 experiment runner, persistent store, or numerical capability is implemented here. A1 schemas, fingerprints and artifact infrastructure remain unchanged. See [A2.1.2 protocol](A2_1_2_0_EXPERIMENTAL_PROTOCOL.md), [metrics](A2_1_2_DESCRIPTIVE_METRIC_SPEC.md), [artifacts](A2_1_2_EXPERIMENT_ARTIFACT_SPEC.md), and [implementation plan](A2_1_2_IMPLEMENTATION_PLAN.md).

## A2-V offline visualization boundary (A2-V.4 R1 accepted baseline)
- A2-V is a separate CLI-first workstream; it does not change A2.0–A2.6. A user-supplied Yahoo Finance Chart JSON file is converted offline in `Aetherion.MarketData`, emitted as A1.7.1-compatible CSV, and admitted only through the existing importer/artifact store. No HTTP client, automated download, credential, or provider acquisition service is proposed.
- `Aetherion.Application` composes conversion, existing A1.7.1 import, existing A1.7.2 replay/evaluation, and additive replay v4. Forecasting is complete before actual outcomes are joined; model/evaluation and A1 artifact contracts remain unchanged.
- `Aetherion.Visualization` consumes the replay result and ScottPlot 5.x core for headless PNG only. Integrated CLI and bundle publication remain A2-V.4 scope. No WPF, WinForms, Avalonia, Blazor, or web UI dependency is introduced.
- A2-V.3 R2 uses the existing A1.7.2 fixed naive/drift/harmonic trio, explicit retrospective/strict modes, five scheduled target dates, and adjusted-close basis. Chart history defaults to 90 eligible observations (ten for forecast detail); historical prices and MA-10/20 use continuous observation indices with original dates/provenance mapped separately. Missing scheduled sessions remain quality metadata. Source JSON, CSV, import/run, and output hashes are reserved for the additive A2-V manifest; existing A1 fingerprints/schemas are unchanged.
- The accepted A2-V.4 R1 baseline composes offline conversion, the existing importer/research path, replay, and ScottPlot PNG/CSV/JSON artifacts. The corrected January 9, 2025 closure remains a per-import declaration under `us-equity/1.0`; genuine missing sessions remain validated. Observation-domain forecasting/FFT changes remain separate, versioned proposals. See [A2-V architecture](A2_V0_ARCHITECTURE.md), [observation-domain design](A2_OBSERVATION_DOMAIN_DESIGN.md), [conversion](A2_V_DATA_CONVERSION_SPECIFICATION.md), [replay](A2_V_REPLAY_SPECIFICATION.md), [chart](A2_V_CHART_SPECIFICATION.md), [CLI](A2_V_CLI_SPECIFICATION.md), and [roadmap/review gates](A2_V_ROADMAP.md). A2-V.5 remains gated on architectural review.
