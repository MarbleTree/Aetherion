# A1 Readiness Checklist

**Status:** A1.0-A1.8 SPY retrospective validation are complete, with the limitations recorded below. A2.0 design documents are prepared for review; A2.0 is not accepted and A2.1 implementation has not started. A0.5 is the accepted baseline; see [`A0_ACCEPTANCE_REPORT.md`](A0_ACCEPTANCE_REPORT.md). Redistribution rights for the supplied market data remain unconfirmed.

## A1.0 completed contracts and decisions

- [x] Added `IForecastModel` and immutable model identity, point-in-time request, target mapping, per-horizon result/status/diagnostic contracts in `Aetherion.Research.Contracts`.
- [x] Request contracts require explicit UTC origin cutoff, known effective availability for all training observations, origin-session adjusted close at the exact cutoff, consistent known adjusted-price policy, and no future-session observations.
- [x] Added versioned expanding/rolling training-window, walk-forward, and evaluation-policy specifications. Missing data is never imputed; no runner or metrics are implemented.
- [x] Documented forecasting architecture, walk-forward procedure, baselines, TensorSpace public API assessment, and A1 reproducibility/schema design; added four A1 ADRs.
- [x] Preserved A0 fingerprint algorithms/vectors, existing A0 readers/artifacts/exports, TensorSpace public contracts, CLI behavior, and project dependency boundaries.

## A1.1 completed baseline models

- [x] Implemented `NaiveForecastModel` (`baseline.naive`, `1.0`) and `HistoricalDriftForecastModel` (`baseline.drift`, `1.0`) in `Aetherion.Research.Models`.
- [x] Both models accept only empty canonical configuration, use only request observations and target mappings, validate results against the request, ignore random seeds, and propagate cancellation.
- [x] Drift uses checked decimal arithmetic and requires a caller-supplied calendar-derived `TrainingSessionSequence`; it never infers trading-session continuity from calendar-day differences.
- [x] Added deterministic, failure-path, continuity, decimal overflow, culture, cancellation, and interface integration tests. No walk-forward runner, metric, TensorSpace forecasting, or CLI change was added.

## A1.2 completed walk-forward execution

- [x] Added the Application-level `WalkForwardCoordinator`, immutable execution request/result ledger, and point-in-time training-window builder without changing project references.
- [x] Generate strictly chronological trading-session origins and future targets with the configured calendar; support stride, weekends, holidays, exceptional closures, and explicit rejection at unsupported calendar ranges.
- [x] Resolve each cutoff from the effective origin-bar availability timestamp and filter every training bar by instrument, session, adjusted-close policy, known availability, and cutoff. Bar-level provenance overrides snapshot provenance; unknown availability is never inferred.
- [x] Use all eligible pre-evaluation history for expanding windows; rolling windows count scheduled trading sessions and preserve or reject gaps without extending or imputing. Insufficient history and unavailable origins remain explicit ledger rows.
- [x] Execute models sequentially with stable ordering and equivalent data, validate result identity/shape, retain model exceptions as per-horizon failures, and propagate cancellation without returning a completed ledger.
- [x] Added synthetic leakage, calendar/window, failure, cancellation, determinism, and culture tests. Results remain in-memory and non-persisted; no evaluation metrics, A1 fingerprint, CLI command, or persistence schema was added.

## A1.3 completed TensorSpace harmonic forecast model

- [x] Added `TensorSpaceHarmonicForecastModel` (`tensorspace.harmonic`, `1.0`) in Research and a narrow TensorSpace fitting/evaluation adapter in Analysis; TensorSpace remains referenced only by Analysis and was not modified.
- [x] Uses the complete configured schema with fixed frequency default `0.05`, trend enabled, 60 minimum observations, maximum condition number `10,000,000`, relative tolerance `1e-8`, and absolute tolerance `1e-10`. Baseline configurations remain `{}` only; unknown/duplicate/invalid harmonic values are rejected.
- [x] Requires exact calendar-derived training-session continuity, uses contiguous sample indices in the `sample` unit, makes no imputation or calendar-day spacing assumptions, and maps horizon `h` to sample index `(N - 1) + h`.
- [x] Calls TensorSpace `HarmonicRegressor.Fit`, `HarmonicFitResult.ToModelSnapshot`, and `HarmonicModelEvaluator` with explicit extrapolation; retains numerical diagnostics and independent per-horizon evaluation failures.
- [x] Validates decimal/double conversions and financial predictions; propagates cancellation and records model, package, algorithm, configuration, numerical, and fixed-resource details through identity/diagnostics.
- [x] Added synthetic harmonic/trend recovery, constant-series, invalid-frequency, conditioning failure, extrapolation, session continuity, insufficient-history, conversion, cancellation, deterministic rerun, and coordinator leakage/failure-isolation tests. No live market-data service is used.
- [x] Updated TensorSpace integration, forecasting architecture, readiness, migration log, and added [`A1_HARMONIC_FORECAST_MODEL.md`](A1_HARMONIC_FORECAST_MODEL.md). A successful fit is explicitly not evidence of financial predictive value.

## Reusable A0 components

- [x] Stable `Instrument`, OHLCV/adjustment, provenance, availability, and immutable `MarketDataSnapshot` contracts.
- [x] Historical availability queries and filtering; unknown availability remains unknown.
- [x] US equity trading-session calendar with weekends, recurring holidays, supported date range, and caller-supplied exceptional closures.
- [x] Versioned snapshot/specification fingerprints, canonical configuration, experiment manifest, seed/model identity, and fixed test vectors.
- [x] Execution IDs and Created/Running/Completed/Failed/Canceled lifecycle with revision-checked local JSON persistence.
- [x] `IResearchExperimentRunner`, request/result contracts, Application workflow coordination, and offline CLI.
- [x] Versioned result artifact persistence and deterministic research-content JSON/CSV plus execution-audit JSON exports.
- [x] TensorSpace.SignalProcessing 1.0.0 package consumption in `Aetherion.Analysis`; `IHarmonicSignalEvaluator` is a narrow existing adapter to the public TensorSpace harmonic-evaluation contract.

## A1.4 completed forecast evaluation

- [x] Added immutable, versioned Research evaluation identities, records, outcomes, diagnostics, aggregates, coverage counts, metric results, and matched-baseline comparison contracts; calculations remain in Research and coordinator/outcome resolution remains in Application.
- [x] Added `ForecastEvaluationCoordinator` over a completed walk-forward ledger. Evaluation is explicitly as-of, never calls a forecasting model, and retains missing, unknown, delayed, invalid, failed, and out-of-window rows without treating them as numeric scores.
- [x] Preserved the exact eligible origin adjusted close in each walk-forward origin for leakage-safe directional accuracy. Evaluation identity preserves model implementation metadata and canonical configuration without fabricating an A1 fingerprint.
- [x] Implemented MAE, scaled-double RMSE, three configured direction tie policies, and relative MAE on matched naive/model forecast cohorts. Empty cohorts, zero naive denominators, strict missing-outcome rejection, numerical failures, and coverage counts are explicit.
- [x] Added Research metric tests and synthetic integration tests for three-model evaluation, as-of boundaries, unavailable/missing outcomes, origin-price revision, changed outcome-snapshot diagnostics, evaluation-window exclusion, cancellation, reproducibility, failed harmonic forecasts, and matched-cohort coverage.
- [x] Added [`A1_FORECAST_EVALUATION.md`](A1_FORECAST_EVALUATION.md) and updated architecture, walk-forward, reproducibility, readiness, and migration documentation. No CLI, provider, persistence, UI, database, new forecasting algorithm, TensorSpace change, or A1 fingerprint was added.

## A1.5 reproducible research CLI, artifacts, and experiment identity

- [x] Added immutable `A1ResearchExperimentSpecification` and independent `aetherion.a1.research-spec.v1` SHA-256 identity. A0 snapshot fingerprints remain content identities and A0 vectors/schemas were not changed.
- [x] Defined canonical UTF-8 property/array/null/numeric/date/time rules, duplicate/unknown-property rejection, fixed canonical JSON and digest vector, and tests for culture/property/model order and representative identity changes.
- [x] Added Application-level `A1ResearchExperimentRunner` and strict version-1 offline configuration loader. It validates forecast/outcome snapshot and model identities before execution and reuses the A1.2 walk-forward and A1.4 evaluation coordinators.
- [x] Added a separate local A1 execution store with Created/Running/Completed/Failed/Canceled lifecycle, staged versioned specification/forecast/evaluation/metrics artifacts, checksums, manifest, and unsupported/corrupt artifact rejection. Same-process concurrency and non-transactional publication limitations are explicit.
- [x] A1.5 R1 validates persisted artifacts structurally, by checksum, and semantically against the canonical specification/execution record, including planned forecast/evaluation identities, metric coverage, manifest metadata, and lifecycle. It intentionally does not recompute numerical forecasts/metrics or prove source authenticity.
- [x] Manifest retrieval timestamps (when present) are optional operational metadata distinct from source availability and execution times. Missing availability/retrieval is never fabricated; local retrieval is excluded from fingerprints.
- [x] Added `a1 run`, `list`, `inspect`, `export` (research JSON and three CSV formats), and `compare`; compare reports coverage/matched cohorts and warns rather than presenting incompatible cohorts as fair performance comparisons. Existing A0 CLI paths remain unchanged.
- [x] Added an end-to-end synthetic local-CSV integration test covering all three existing models, repeated execution identity, deterministic content export, list/inspect/export/compare, checksum tampering, unsupported schema rejection, and invalid input.
- [x] Added [`A1_RESEARCH_EXPERIMENT_SPECIFICATION.md`](A1_RESEARCH_EXPERIMENT_SPECIFICATION.md), [`A1_FINGERPRINT_SCHEMA_V1.md`](A1_FINGERPRINT_SCHEMA_V1.md), [`A1_ARTIFACT_SCHEMA_V1.md`](A1_ARTIFACT_SCHEMA_V1.md), and [`A1_RESEARCH_CLI.md`](A1_RESEARCH_CLI.md); updated architecture, reproducibility, README, and migration log.
- [x] No model/algorithm, strategy, provider, online service, database, UI, TensorSpace contract, or A0 schema was added/changed.

## A1.6 controlled out-of-sample validation

- [x] Added deterministic, versioned synthetic scenarios for constant prices, linear trend, a fixed-frequency harmonic signal, trend reversal, seeded noise, and missing/delayed/unknown data availability.
- [x] Kept the layer thin: validation delegates forecasts, evaluation, A1 experiment fingerprints, and persisted artifacts to the existing A1.5/A1.2/A1.4 workflow. No forecast calculation or A1.4 metric was duplicated or redefined.
- [x] Added a validation-only three-model common-cohort view for MAE, RMSE, and directional accuracy. Existing relative-MAE matched-naive semantics are labeled and preserved; empty cohorts remain explicitly unavailable, and failures remain visible.
- [x] Added per-scenario checks for future-price mutation isolation, repeated forecast determinism, calendar targets, outcome eligibility, stored-artifact integrity, cohort matching, and analytical baseline behavior, each with Passed/Failed/NotApplicable/Inconclusive status.
- [x] A1.6 R1 exhaustively mutates future prices at every eligible origin; separately mutates delayed and unknown historical prices at every applicable origin while preserving availability; compares only the selected origin; and reports tested/skipped origins, reasons, comparison counts, and mismatches. Missing mutation opportunities cannot count as success.
- [x] Test-only future-reading and training-sensitive models prove that leakage is detected and delayed/unknown observations stay excluded; a no-future-observation case is Inconclusive, and legitimate later-origin changes do not fail an earlier-origin comparison.
- [x] Added report schema `aetherion.a1.controlled-validation.v1`, canonical research-content serialization, CLI config/direct-selection modes, and measured results documentation. The full report retains execution IDs/timestamps and artifact checksums; canonical comparison omits operational fields.
- [x] Integration tests verify deterministic scenario generation, analytical naive errors, availability/window boundaries, evaluation-as-of and outcome-availability isolation, CLI output, empty cohorts, and repeatability across the complete suite.
- [x] No TensorSpace, A0/A1 fingerprint schema, A1.4 metric semantics, external data provider, network dependency, database, UI, or new forecasting algorithm changed.
- [x] Synthetic results are explicitly not represented as historical market performance. Supplied availability/revision metadata remains an external point-in-time truth limitation.

## A1.7.1 historical market-data foundation

- [x] Reused A0 `Instrument`, market-data diagnostics/calendar contracts, and the shared CSV record parser. Added a versioned offline historical-import specification and strict local CSV importer; no A0/A1 fingerprint contracts or TensorSpace components changed.
- [x] Retained source bytes and SHA-256 separately from sorted normalized observations. Required OHLCV and explicitly enabled optional adjusted-close, per-row availability, and provider-revision columns are validated; all invalid/excluded rows, duplicates, gaps, nontrading dates, and ordering changes are reported without filling or interpolation.
- [x] Preserved retrieval time, per-observation availability, provider/dataset revision identity, adjustment methodology, and dataset import time as distinct values. Retrieval time is never substituted for historical availability; unknown availability remains unknown. Raw close is normalized as adjusted close only under the explicit equivalence declaration.
- [x] Added deterministic quality and research-readiness reports and a separate `aetherion.a1.historical-import.v1` research fingerprint. The immutable local package verifies checksums and replays normalization on read; it is not a signed/authenticating archive.
- [x] Added offline `a1 data import|inspect|list|export` commands. They do not execute forecasts or use a network service. A1.7.2 conversion must preserve provenance and remain subject to the existing A1.2/A1.4 safeguards.
- [x] Added [`A1_HISTORICAL_DATA_ARCHITECTURE.md`](A1_HISTORICAL_DATA_ARCHITECTURE.md), [`A1_HISTORICAL_IMPORT_SPECIFICATION_V1.md`](A1_HISTORICAL_IMPORT_SPECIFICATION_V1.md), [`A1_HISTORICAL_DATA_QUALITY.md`](A1_HISTORICAL_DATA_QUALITY.md), [`A1_HISTORICAL_RESEARCH_READINESS.md`](A1_HISTORICAL_RESEARCH_READINESS.md), and [`A1_HISTORICAL_DATA_CLI.md`](A1_HISTORICAL_DATA_CLI.md); updated reproducibility design, README, and migration log.
- [x] Limitations: no provider-specific policy/client, authoritative complete exchange calendar, leading/trailing range coverage inference, provider authenticity, or revision-vintage reconstruction. Adjusted historical prices can incorporate later events; point-in-time labels do not establish external truth.

## A1.7.1 R1 — Historical readiness evidence semantics

- [x] Separated availability metadata completeness and revision metadata completeness from independent historical-evidence verification. `ForecastingCompatible` means potential normalized input compatibility only; `RetrospectiveResearchCompatible` remains an independent suitability dimension.
- [x] Added `PointInTimeEvidenceUnverified` without changing existing enum numeric values. The CSV importer always reports `HistoricalEvidenceIndependentlyVerified = false` and never emits `PointInTimeResearchReady`, regardless of plausible timestamps/revision IDs.
- [x] Versioned the persisted readiness report to schema v2. Legacy v1 readiness packages are checksum-verified and exactly replayed under the old rules, then exposed only as the newly recomputed v2 assessment. No stored package is rewritten; mismatches and unsupported versions are rejected.
- [x] Updated CLI import/inspect summaries to separately show import outcome, readiness/quality, retrospective and forecast-input compatibility, metadata completeness, and independent verification.
- [x] Independent verification requires a future trusted evidence mechanism (such as provider-certified availability metadata or archived point-in-time vintages); none is implemented in R1.

## A1.7.2 R1 — Historical research artifact semantic integrity

- [x] Historical research reads now enforce artifact integrity and research semantic integrity as separate layers. The second layer requires the referenced import from the configured historical-data store and invokes the existing checksum and normalization-replay reader; missing or invalid imports fail closed.
- [x] The reader binds the verified import identity, provenance, calendar, adjustment/availability policies, and readiness to the experiment specification; recalculates A1.4 metrics and matched cohorts from ledgers; rebuilds the complete deterministic report; and rejects rechecksummed tampering of dataset summaries, quality findings, limitations, interpretation guidance, or results.
- [x] `inspect`, `list`, and `export` accept the operational `--historical-data-store` location. No path is persisted in immutable research content; A1.7.2 artifact schemas, experiment fingerprints, A0/A1 fingerprints, and forecast metrics remain unchanged. Previously valid v1 artifacts remain readable when their imports are available and verify successfully.
- [x] Deterministic integration coverage exercises report-summary/date/quality/disclosure/interpretation/model-metric/matched-cohort tampering with recomputed report checksums, valid v1 reads, import substitution, and missing-import rejection.

## A1.8 — First real historical market validation

- [x] User supplied `SPY_Aetherion_A1_8.csv` and provenance. The importer accepted 500 observations (2024-11-25..2026-11-23); expected CSV SHA-256 is retained in the dataset record, but the original JSON is unavailable for replay verification. A1.8.2 removes the CSV from the current Git tree and keeps it at a configurable external local path because provider storage/redistribution terms remain unconfirmed.
- [x] Kept source retrieval time and historical availability unknown. Yahoo's supplied adjusted-close field is `ProviderDefined` only; adjustment methodology/revision lineage remain unverified. Added `2025-01-09` as an exceptional calendar closure using the existing mechanism. Final import quality: 500 warnings for unknown availability, 0 missing sessions, 0 errors.
- [x] Added a narrowly scoped retrospective-only path for unknown source retrieval provenance. Import readiness remains `InsufficientProvenance`; strict mode still requires source retrieval and complete explicit availability. Unknown values remain null through persisted specifications, reports, inspection, export, and replay.
- [x] Fixed evaluation holdout 2025-11-21..2026-11-23, origins 2025-11-14..2026-11-16, daily stride, 252 origins, horizons 1–5, and the fixed 0.05 harmonic frequency before the experiment. The separate date preflight was performed after both reported runs, not before the first; it confirmed all targets existed and matched-cohort sizes were 248, 249, 250, 251, and 252. No boundaries or settings changed after results.
- [x] Executed naive, drift, and TensorSpace harmonic via the existing A1.7.2 workflow. 3,780 forecasts and evaluations completed; all attempts succeeded, with zero missing outcomes or forecast failures. Harmonic matched relative MAE was 3.403, 2.379, 2.101, 1.895, and 1.721 by horizon; no improvement over naive was observed.
- [x] Repeated the identical experiment. Research fingerprint and deterministic specification, forecast ledger, evaluation ledger, and report hashes matched. Run IDs and operational timestamps differed.
- [x] Updated the [plan](A1_8_REAL_MARKET_VALIDATION_PLAN.md), [results](A1_8_REAL_MARKET_VALIDATION_RESULTS.md), [reproduction guide](A1_8_REPRODUCTION_GUIDE.md), [reproducibility report](A1_8_REPRODUCIBILITY_REPORT.md), and dataset provenance record.
- [ ] This is a single-instrument, approximately two-year retrospective study, below the preferred three-year minimum. Historical availability and adjusted-price vintage are unverified; Yahoo data-use terms remain unconfirmed. No cross-instrument/regime inference, trading-strategy claim, or A2 work is included.

## A1.8.2 — Repository cleanup and provenance safeguards

- [x] Preserved the exact local CSV outside the repository and removed its tracked path from the current tree. The narrow ignore rule prevents accidental recommit; SHA-256 remains `ac71a1924d75a63ec97ec8cabd3582b249c480699cfc8a7a31e6c7a6b567efc6`.
- [x] Updated the reproduction guide, provenance/reproducibility/results documentation, and dataset record to require user-supplied authorized local data, configurable paths, checksum preflight, and a clear missing-file stop. No data download or regeneration is performed.
- [x] Added regression coverage for retrospective-only null retrieval, strict missing retrieval/availability rejection, structural and adjusted-close rejection, instrument/calendar identity mismatch, missing source/market/time-zone provenance, snapshot serialization, inspection/export, immutable artifact replay, and separation of operational import time.
- [x] The recorded import/research fingerprints, artifact hashes, cohorts, metrics, and late-preflight disclosure remain unchanged. No model or fingerprint code changed; research remains retrospective and is not point-in-time verified.
- [ ] Earlier Git commits may still contain the CSV. This cleanup only removes it from the current tree; history was not rewritten. Source terms, original JSON, and full export rights remain unresolved.

## A2.0 — Research architecture and experimental design (pending review)

- [ ] Prepared the eight proposed design documents: [vision](A2_RESEARCH_VISION.md), [architecture](A2_RESEARCH_ARCHITECTURE.md), [experimental design](A2_EXPERIMENTAL_DESIGN.md), [short-term dynamics](A2_SHORT_TERM_DYNAMICS.md), [seasonal dynamics](A2_SEASONAL_DYNAMICS.md), [irregular dynamics](A2_IRREGULAR_DYNAMICS.md), [roadmap](A2_ROADMAP.md), and [decision log](A2_DECISION_LOG.md).
- [ ] A2.0 is not accepted until reviewed. No A2 algorithm, forecast, real-market experiment, schema, or TensorSpace change has been implemented; do not begin A2.1 without approval.
- [ ] The inspected A1.8 SPY holdout is exposed evidence, not an untouched A2 selection/confirmation set. A2 retains A1.8's reported metrics and unknown provenance limitations without reinterpretation.

## A2-V — Research visualization and market data integration

- [x] A2-V.0 architecture accepted with refinements V0-R1 through R3; see [roadmap](A2_V_ROADMAP.md), [architecture](A2_V0_ARCHITECTURE.md), [conversion specification](A2_V_DATA_CONVERSION_SPECIFICATION.md), [replay specification](A2_V_REPLAY_SPECIFICATION.md), [chart specification](A2_V_CHART_SPECIFICATION.md), [CLI specification](A2_V_CLI_SPECIFICATION.md), and [test plan](A2_V_TEST_PLAN.md).
- [x] A2-V.1 implements offline Yahoo daily Chart JSON conversion in the existing `Aetherion.MarketData` project, deterministic A1-compatible CSV and versioned provenance report. Synthetic tests exercise the actual A1.7.1 importer workflow/store. No network, provider package, new production project, or real market data is introduced.
- [x] A2-V.1 R1 and A2-V.2 R1 are accepted; A2-V.3 R2 uses a continuous eligible-observation sequence with separate date/provenance and missing-session metadata, observation-index MA-10/20, two chart views, and ScottPlot `5.1.59` headless PNG rendering. Synthetic tests cover missing-session mapping, strict cutoff, five fixed targets, external legend/vertical evaluation region, dimensions/checksums, no-overwrite/cancellation, and unchanged A1 artifact hashes. Windows x64/.NET 10 is the only runtime verified; other RIDs remain unverified. Additive replay schema v4 does not change A1 schemas/fingerprints or model semantics. Observation-domain forecasting changes remain a separate proposal. A2-V.4 remains gated on review and must verify conversion report/CSV/import configuration consistency and bounded input reads.
- [x] A2-V remains separate from A2.0–A2.6 and does not alter A1.8 results, exposed-holdout status, provenance disclosures, artifacts, or fingerprints. SPY redistribution rights remain unconfirmed; no market data is included in this implementation.

## Remaining readiness for later milestones

1. **Source point-in-time truth:** verify source-specific availability timestamps and revision history. A1.2 excludes later/unknown observations, but a timestamp or fingerprint alone does not prove that the source reconstructed historical knowledge correctly or preserved prior provider revisions.
2. **Revision/corporate-action history:** A0 snapshots hold one bar per session, not a complete vintage history. A1.2 cannot reconstruct superseded prices or complete corporate-action adjustment history.
3. **Artifact durability:** A1.5 provides staged local JSON artifacts and checksums, not a multi-file transaction or cross-process locking. If stronger durability/concurrency is needed, design it as a separate storage implementation without changing A0 semantics.
4. **TensorSpace research extensions:** A1.3 supplies a fixed-frequency model only. Any future data-driven frequency selection, preprocessing, or additional numerical method requires a separate research design and must use TensorSpace public APIs without copying or substituting its algorithms.
5. **Future selection risks:** any future tuning/model selection must use only pre-origin training/validation history. Multi-instrument research will also require explicit survivorship/universe-membership treatment.
6. **Calendar limits:** use the configured calendar identity/version and document its supported range and exceptional closures. Historical exceptions absent from configured data remain unknown; do not claim complete historical calendar knowledge.
7. **A0 compatibility and operations:** preserve A0 readers, fixed fingerprint vectors, deterministic exports, and CLI behavior. Keep the local JSON store's same-process-only concurrency and non-transactional artifact/record publication explicit until a demonstrated need justifies different persistence.

## Guardrails for later milestones

- Preserve the A0 domain and layer boundaries; Domain must remain independent of TensorSpace, storage, providers, and hosts.
- Keep Aetherion dependent on TensorSpace public packages only; TensorSpace must not depend on Aetherion.
- Do not introduce a model registry/factory, provider, database, UI, API, or broad abstraction without a demonstrated A1 need.
- Keep experiment identity tied to every research-relevant model/data/evaluation input and exclude display/operational metadata.
- Report negative results and failed/no-signal origins; do not tune on the final holdout.
- Set reproducibility expectations for future floating-point results, including tolerances and supported runtime/package versions, rather than promising universal bitwise equality.
