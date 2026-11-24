# A1 Readiness Checklist

**Purpose:** preparation notes for the next milestone, not an A1 implementation specification. A0.5 is complete; review the A0 acceptance report before starting A1. No A1 feature is implemented here.

## Reusable A0 components

- [x] Stable `Instrument`, OHLCV/adjustment, provenance, availability, and immutable `MarketDataSnapshot` contracts.
- [x] Historical availability queries and filtering; unknown availability remains unknown.
- [x] US equity trading-session calendar with weekends, recurring holidays, supported date range, and caller-supplied exceptional closures.
- [x] Versioned snapshot/specification fingerprints, canonical configuration, experiment manifest, seed/model identity, and fixed test vectors.
- [x] Execution IDs and Created/Running/Completed/Failed/Canceled lifecycle with revision-checked local JSON persistence.
- [x] `IResearchExperimentRunner`, request/result contracts, Application workflow coordination, and offline CLI.
- [x] Versioned result artifact persistence and deterministic research-content JSON/CSV plus execution-audit JSON exports.
- [x] TensorSpace.SignalProcessing 1.0.0 package consumption in `Aetherion.Analysis`; `IHarmonicSignalEvaluator` is a narrow existing adapter to the public TensorSpace harmonic-evaluation contract.

## A1 integration points to assess

1. **Point-in-time training slices:** enforce data availability at every walk-forward origin. Use only inputs, revisions, derived features, fitted transformations, frequency choices, and model parameters that were knowable by that origin. The optional A0.4 `dataAvailableByUtc` cutoff only admits/rejects a complete run input; it does not prevent leakage between evaluation origins.
2. **Forecast models:** introduce the pre-specified naive/random-walk and drift baselines before W1. Keep the existing scaffold identity/version distinct; do not relabel its outputs as predictions. Add typed model-specific configuration only when model requirements are concrete.
3. **TensorSpace wave analysis:** build on the existing public-contract adapter and pinned package. Verify that every numerical wave/frequency operation comes from TensorSpace public contracts; do not copy TensorSpace source or implement substitute numerical algorithms. Record exact package/model versions and options in experiment identity/manifests.
4. **Trading-session horizons:** continue to use `ITradingCalendar` for each origin/target mapping. Test weekends, standard holidays, leap/year boundaries, supported-range edges, and caller-supplied exceptional closures. Do not claim automatic knowledge of every historical closure.
5. **Walk-forward evaluation and leakage tests:** define chronological origins, train-only preprocessing, nested/rolling tuning rules, holdout separation, failure/no-signal retention, and tests proving future rows cannot affect a past-origin fit or forecast.
6. **Outcomes and metrics:** specify actual-value alignment and versioned result/evaluation output before adding metrics. Compare models on identical cutoffs/windows; document overlap/dependence and uncertainty. Avoid accuracy claims based on the A0 scaffold.
7. **Contracts and artifacts:** assess whether `ResearchExperimentResult` needs per-origin target dates, actual outcomes, fit metadata, or failure state. If changes are needed, version the persisted artifact/export schema and preserve A0 readers/identities where practical. Do not change A0 fingerprint canonicalization or schema versions casually.
8. **Availability and adjustment research:** verify source-specific historical availability, revisions, corporate-action treatment, universe membership, and adjustment policy for each dataset. A passing A0 cutoff is not proof of complete historical point-in-time correctness.
9. **Operational limits:** retain cancellation and bounded local input handling. Keep the local JSON store's same-process-only concurrency and non-transactional artifact/record publication explicit until a demonstrated need justifies different persistence.

## Guardrails before implementation

- Preserve the A0 domain and layer boundaries; Domain must remain independent of TensorSpace, storage, providers, and hosts.
- Keep Aetherion dependent on TensorSpace public packages only; TensorSpace must not depend on Aetherion.
- Do not introduce a model registry/factory, provider, database, UI, API, or broad abstraction without a demonstrated A1 need.
- Keep experiment identity tied to every research-relevant model/data/evaluation input and exclude display/operational metadata.
- Report negative results and failed/no-signal origins; do not tune on the final holdout.
- Set reproducibility expectations for future floating-point results, including tolerances and supported runtime/package versions, rather than promising universal bitwise equality.
