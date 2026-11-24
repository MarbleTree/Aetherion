# A1 Readiness Checklist

**Status:** A1.0 architecture and contract milestone complete; execution remains deferred pending review. A0.5 is the verified baseline; see [`A0_ACCEPTANCE_REPORT.md`](A0_ACCEPTANCE_REPORT.md).

## A1.0 completed contracts and decisions

- [x] Added `IForecastModel` and immutable model identity, point-in-time request, target mapping, per-horizon result/status/diagnostic contracts in `Aetherion.Research.Contracts`.
- [x] Request contracts require explicit UTC origin cutoff, known effective availability for all training observations, origin-session adjusted close at the exact cutoff, consistent known adjusted-price policy, and no future-session observations.
- [x] Added versioned expanding/rolling training-window, walk-forward, and evaluation-policy specifications. Missing data is never imputed; no runner or metrics are implemented.
- [x] Documented forecasting architecture, walk-forward procedure, baselines, TensorSpace public API assessment, and A1 reproducibility/schema design; added four A1 ADRs.
- [x] Preserved A0 fingerprint algorithms/vectors, existing A0 readers/artifacts/exports, TensorSpace public contracts, CLI behavior, and project dependency boundaries.

## Reusable A0 components

- [x] Stable `Instrument`, OHLCV/adjustment, provenance, availability, and immutable `MarketDataSnapshot` contracts.
- [x] Historical availability queries and filtering; unknown availability remains unknown.
- [x] US equity trading-session calendar with weekends, recurring holidays, supported date range, and caller-supplied exceptional closures.
- [x] Versioned snapshot/specification fingerprints, canonical configuration, experiment manifest, seed/model identity, and fixed test vectors.
- [x] Execution IDs and Created/Running/Completed/Failed/Canceled lifecycle with revision-checked local JSON persistence.
- [x] `IResearchExperimentRunner`, request/result contracts, Application workflow coordination, and offline CLI.
- [x] Versioned result artifact persistence and deterministic research-content JSON/CSV plus execution-audit JSON exports.
- [x] TensorSpace.SignalProcessing 1.0.0 package consumption in `Aetherion.Analysis`; `IHarmonicSignalEvaluator` is a narrow existing adapter to the public TensorSpace harmonic-evaluation contract.

## Remaining readiness before forecast execution (future milestone)

1. **Point-in-time execution:** build an origin-by-origin selector using actual provider availability and revision history. The A1.0 request enforces explicit cutoff semantics but does not establish that a source's timestamps are historically accurate. The A0.4 `dataAvailableByUtc` cutoff remains only a whole-input admission rule.
2. **Baseline implementations:** implement naive/random-walk and historical drift as separate models before comparing TensorSpace methods. Keep the existing `constant-price-scaffold` identity distinct and never relabel scaffold output as a validated forecast.
3. **TensorSpace forecast pipeline:** add a Research-compatible Analysis adapter only when needed. Implement training-only preprocessing/frequency choice, fixed-frequency fitting, explicit extrapolation, decimal/double conversion policy, and error mapping using TensorSpace public APIs. Do not copy or substitute TensorSpace algorithms.
4. **Calendar mappings:** use `ITradingCalendar` for origin/target mapping and test weekends, holidays, leap/year boundaries, supported-range edges, and exceptional closures. Do not claim complete historical calendar knowledge beyond the implemented rules.
5. **Walk-forward runner and leakage tests:** implement chronological execution, training-only transforms/tuning, holdout separation, cancellation, symmetric model cohorts, and tests proving future rows/revisions cannot affect past-origin predictions.
6. **Outcome/evaluation artifacts:** define a separate versioned A1 forecast/result artifact and A1 fingerprint before persistence. Keep actual outcomes and their availability separate from model results. Implement metrics only after their direction, denominator, missing-outcome, grouping, and overlap policies are explicit.
7. **A0 compatibility:** preserve A0 readers, fixed fingerprint vectors, deterministic exports, and CLI behavior. A1 identity must use a distinct specification/fingerprint schema and must not reinterpret A0 scaffold artifacts.
8. **Data provenance:** verify source-specific historical availability, revisions, corporate-action treatment, universe membership, and adjustment policy for each dataset. A syntactically valid timestamp is not proof of complete point-in-time correctness.
9. **Operational limits:** retain cancellation and bounded local input handling. Keep the local JSON store's same-process-only concurrency and non-transactional artifact/record publication explicit until a demonstrated need justifies different persistence.

## Guardrails before implementation

- Preserve the A0 domain and layer boundaries; Domain must remain independent of TensorSpace, storage, providers, and hosts.
- Keep Aetherion dependent on TensorSpace public packages only; TensorSpace must not depend on Aetherion.
- Do not introduce a model registry/factory, provider, database, UI, API, or broad abstraction without a demonstrated A1 need.
- Keep experiment identity tied to every research-relevant model/data/evaluation input and exclude display/operational metadata.
- Report negative results and failed/no-signal origins; do not tune on the final holdout.
- Set reproducibility expectations for future floating-point results, including tolerances and supported runtime/package versions, rather than promising universal bitwise equality.
