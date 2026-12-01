# A2.1.2 — Implementation Plan

**Status:** A2.1.2.1a descriptive metric foundation is implemented. A2.1.2.1b orchestration/experiment and all persistence remain deferred pending architectural review, data authorization and dependency evidence for its runner.

## Project and namespace ownership

| Responsibility | Owner | Boundary |
|---|---|---|
| Financial import reference, observation admission, calendars/closures, eligibility, origin schedule, source/date mapping, cohort selection, result compatibility, comparison policy and orchestration | `Aetherion.Application.Research` plus existing `Aetherion.Analysis.Contracts` | Compose existing A2.1.0 preparation and A2.1.1 transformation APIs. Do not create a generalized pipeline, plugin catalog, analysis profile engine or new finance-data store. |
| General numerical summaries and discrete differences needed by the metric definitions | Accepted TensorSpace T5 public SignalProcessing API | `DescriptiveStatisticsAnalyzer`, `BackwardDifferenceAnalyzer`, and `ResidualDescriber`; all numerical operations use a fresh effective `NumericContext`. No finance calendars, dates, admission or cohort rules. |
| Paired financial comparisons, direction classification, cohort metrics and interpretation | Aetherion Research/Application | Operate on aligned TensorSpace results and original mapped metadata; do not duplicate reusable numerical algorithms. |
| A2 experiment specification, canonical identity, artifact schemas, result validation and future artifact-store adapter | `Aetherion.Research` contracts; `Aetherion.Application` workflow/store adapter | Separate `aetherion.a2.*` schemas. Reuse verified A1 import references and proven generic integrity patterns only. No A1 schema/fingerprint change. |
| Numerical smoothing | TensorSpace T4 APIs included in accepted T5 package closure | Continue through the existing package API; no duplicate SMA or TensorSpace source change. |

The callable numerical surface is `Aetherion.Analysis.TensorSpace.TensorSpaceDescriptiveMetricAdapter`, with immutable contracts in `Aetherion.Analysis.Contracts.DescriptiveMetricContracts`. It accepts an actual A2.1.1 `SignalTransformationResult`; it does not replace the preparation or transformation workflow. The consumer revalidates effective signal/residual identities against configuration, algorithm descriptor/options, source mapping, units and residual origin (A2.1.1 R1-N3), without redesigning A2.1.1 contracts.

## Prerequisites and staged scope

### A2.1.2.1a — Descriptive metric foundation (implemented)

1. Use accepted T5 T1 statistics and T2 raw backward-difference APIs; do not duplicate their algorithms in Aetherion.
2. Keep mean-absolute-magnitude distinct from T5 mean absolute deviation. Where needed, compose a bounded pointwise absolute-value projection with selected T5 Mean or Maximum operations. The accepted `ResidualDescriber` directly supplies selected residual Mean and RMS, but not mean absolute magnitude or maximum absolute magnitude.
3. Keep cross-origin median deferred; initial later summaries use mean, min/max, defined count and coverage while retaining per-origin values.
4. Validate collection/resource bounds before adapter allocations. The 100,000 combined fitting/warm-up cap remains Aetherion-owned; TensorSpace NumericBudget is enforced per operation and is not cumulative across a composition.
5. The accepted transformation result, original decimal source series, dates/rows, effective identities and provenance remain authoritative. No market import or experiment is run by this foundation.

### A2.1.2.1b — Controlled descriptive experiment (deferred)

- Add only a callable descriptive experiment specification/request, preflight/cohort/result contracts, bounded orchestration and validators after approval.
- Freeze E01–E04 and the rolling 126 fit count; derive exact warm-up 0/1/2/4. Use one canonical common preflight cohort; preserve every candidate, exclusion and execution status.
- Call A2.1.1 for each transform; call TensorSpace summary/difference operations for required generic numerical metrics. Aetherion computes domain-aware pairing and relative metrics.
- Produce deterministic per-origin metric/results and matched summaries. Keep individual metric trade-offs; no composite ranking, p-values, model forecast or spectral analysis.
- Later persistence (if approved) consumes the artifact proposal; it is not required to prove in-memory calculation correctness and does not change A1 stores.

### A2.1.2.2 — Separate follow-on studies

**2.2a training-window sensitivity:** compare predeclared A2 eligible-observation rolling/expanding lengths as a separate factor, with full outputs and common-coordinate measurements. Preserve the existing A1 scheduled-session sensitivity as a distinct study. Do not choose the best window/configuration on an exposed holdout.

**2.2b predictive comparison:** blocked until a reviewed model/adapter explicitly accepts each effective transformed domain, creates only causal origin-time forecasts and supplies matching future target semantics. Use exact prospective scheduled-session date mappings, unchanged targets after missing outcomes, transformed-domain outcome generation/mapping that is predeclared without leakage, naive/drift baselines and a chronologically later untouched period. If this requires A2.2 fitting/forecasting capability, sequence after that capability; A1 harmonic v1.0 remains unchanged. A2.1.2.2 may be renumbered/subdivided only by an explicit roadmap decision.

## Validation plan for future implementation

Focused A2.1.2.1a R1 tests cover independently calculated financial-positive known-answer vectors for constant, increasing/decreasing ramps, alternating, sinusoidal, spike, level shift, reversal, mixed, and seeded irregular inputs; population SD; singleton net-change/difference minimums; exact Identity residuals; signed residual mean; mean absolute magnitude vs mean absolute deviation semantics; maximum absolute magnitude; RMS/net change; original endpoint/evaluation/availability mapping; expanding omitted prefixes; budget failures; ordered operation diagnostics and estimate versions; failed expected/realized support; deterministic cancellation checkpoints; canonical options; and effective identity validation. Historical-import integration tests cover rolling-126 Identity/SMA-2/3/5 with exact warm-up, original dates/source rows and identities, expanding prefixes, strict delayed-observation exclusion, genuine compressed missing sessions, future mutation invariance, append prefix invariance, and repeatability.

Before A2.1.2.1b market research, retain these additional coverage gates:

- Independent known-answer vectors for each listed fixture and all metric formulas; tolerance and undefined cases; population SD convention; zero-denominator statuses; finite-number enforcement.
- Configuration validation: Identity/SMA-1/2/3/5/custom supported configuration identities, contradictory config rejection, exact warm-up and no extra context.
- Rolling 126 alignment: four configurations have identical source/date/fit coordinates; correct 0/1/2/4 warm-up; 126 outputs on complete inputs; unchanged raw decimal source; endpoint residual values copied from TensorSpace.
- Cohort: preflight all four configurations before execution; deterministic membership/reason ordering and digest; outcome-independent selection; failed/canceled configuration remains in rows and coverage; pairwise versus complete matched counts correct.
- Coordinate/expanding semantics: full results retained; matched level, first-difference and second-difference endpoint intersections are distinct; no differences bridge omitted coordinates; source mapping and date preservation.
- Financial eligibility: missing sessions and closures stay metadata; strict delayed/unavailable observations excluded from fit and warm-up; retrospective limitations explicit; valid future price/availability mutations cannot affect origin transformation; source/import provenance retained.
- Effective domain integrity: stable family and effective identities are distinct; configuration/algorithm/options/residual-origin mismatch is rejected; source count/operational metadata excluded from domain identity; forecast compatibility remains unimplemented here.
- Determinism/cancellation/budgets: repeated canonical identities/content; linked application/NumericContext cancellation; no completed publication after cancellation; distinct Aetherion preparation versus TensorSpace work/memory/time failures; no successful partial result.
- Dependency/artifacts: reject source/package/assembly mismatch; verify the assemblies loaded by the actual future runner; isolated restore and evidence checks; canonical JSON/fixed vector, per-file checksums, tamper/schema/domain/coordinate validation, bounded reader, immutable publication and staging cleanup behavior.
- Retain A1/A2-V regression tests and run full Release regressions in addition to focused tests before acceptance.

Synthetic outputs are not market findings. Future market data must not be committed unless explicitly authorized; the previously examined SPY data is development-only.

## Gates and unresolved design choices

Architectural/source review of the completed A2.1.2.1a implementation is requested before A2.1.2.1b. The latter must define runner-loaded assembly verification, final origin/artifact/closure bounds, cohort semantics and permitted outputs. Scientific review is still required for cross-origin summaries, direction tolerances and matched comparison. Data review must establish authorized source, history, adjustment vintages, availability evidence and any untouched evaluation period. No experiment or A2.1.2.1b execution begins until those gates close.
