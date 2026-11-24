# A1 Readiness Checklist

**Status:** A1.0 contracts, A1.1 baseline models, and A1.2 walk-forward execution are implemented. A1.2 stops before outcome evaluation, persistence, or A1.3 pending review. A0.5 is the verified baseline; see [`A0_ACCEPTANCE_REPORT.md`](A0_ACCEPTANCE_REPORT.md).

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

## Reusable A0 components

- [x] Stable `Instrument`, OHLCV/adjustment, provenance, availability, and immutable `MarketDataSnapshot` contracts.
- [x] Historical availability queries and filtering; unknown availability remains unknown.
- [x] US equity trading-session calendar with weekends, recurring holidays, supported date range, and caller-supplied exceptional closures.
- [x] Versioned snapshot/specification fingerprints, canonical configuration, experiment manifest, seed/model identity, and fixed test vectors.
- [x] Execution IDs and Created/Running/Completed/Failed/Canceled lifecycle with revision-checked local JSON persistence.
- [x] `IResearchExperimentRunner`, request/result contracts, Application workflow coordination, and offline CLI.
- [x] Versioned result artifact persistence and deterministic research-content JSON/CSV plus execution-audit JSON exports.
- [x] TensorSpace.SignalProcessing 1.0.0 package consumption in `Aetherion.Analysis`; `IHarmonicSignalEvaluator` is a narrow existing adapter to the public TensorSpace harmonic-evaluation contract.

## Remaining readiness for later evaluation milestones

1. **Source point-in-time truth:** verify source-specific availability timestamps and revision history. A1.2 excludes later/unknown observations, but a timestamp alone does not prove that the source reconstructed historical knowledge correctly.
2. **Revision/corporate-action history:** A0 snapshots hold one bar per session, not a complete vintage history. A1.2 cannot reconstruct superseded prices or complete corporate-action adjustment history.
3. **Outcome/evaluation artifacts:** define a separate versioned A1 result schema and fingerprint before persistence. Keep actual outcomes and their availability separate from model results; implement metrics only after their direction, denominator, missing-outcome, grouping, and overlap policies are explicit.
4. **TensorSpace forecast pipeline:** add a Research-compatible Analysis adapter only when needed. Implement training-only preprocessing/frequency choice, fixed-frequency fitting, explicit extrapolation, decimal/double conversion policy, and error mapping using TensorSpace public APIs. Do not copy or substitute TensorSpace algorithms.
5. **Future selection risks:** any future tuning/model selection must use only pre-origin training/validation history. Multi-instrument research will also require explicit survivorship/universe-membership treatment.
6. **Calendar limits:** use the configured calendar identity/version and document its supported range and exceptional closures. Historical exceptions absent from configured data remain unknown; do not claim complete historical calendar knowledge.
7. **A0 compatibility and operations:** preserve A0 readers, fixed fingerprint vectors, deterministic exports, and CLI behavior. Keep the local JSON store's same-process-only concurrency and non-transactional artifact/record publication explicit until a demonstrated need justifies different persistence.

## Guardrails for the next milestone

- Preserve the A0 domain and layer boundaries; Domain must remain independent of TensorSpace, storage, providers, and hosts.
- Keep Aetherion dependent on TensorSpace public packages only; TensorSpace must not depend on Aetherion.
- Do not introduce a model registry/factory, provider, database, UI, API, or broad abstraction without a demonstrated A1 need.
- Keep experiment identity tied to every research-relevant model/data/evaluation input and exclude display/operational metadata.
- Report negative results and failed/no-signal origins; do not tune on the final holdout.
- Set reproducibility expectations for future floating-point results, including tolerances and supported runtime/package versions, rather than promising universal bitwise equality.
