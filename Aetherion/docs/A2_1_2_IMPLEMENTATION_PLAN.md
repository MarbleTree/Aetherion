# A2.1.2 — Implementation Plan

**Status:** Proposed plan only; no implementation is authorized by A2.1.2.0. Architectural review, data authorization and dependency decisions are gates.

## Project and namespace ownership

| Responsibility | Proposed owner | Boundary |
|---|---|---|
| Financial import reference, observation admission, calendars/closures, eligibility, origin schedule, source/date mapping, cohort selection, result compatibility, comparison policy and orchestration | `Aetherion.Application.Research` plus existing `Aetherion.Analysis.Contracts` | Compose existing A2.1.0 preparation and A2.1.1 transformation APIs. Do not create a generalized pipeline, plugin catalog, analysis profile engine or new finance-data store. |
| General numerical summaries and discrete differences needed by the metric definitions | TensorSpace public signal-processing API (proposed narrow prerequisite) | Domain-neutral `SampledSeries` input, units/coordinate assumptions explicit, immutable outputs, diagnostics, bounds/cancellation and known-answer tests. No finance calendars, dates, admission or cohort rules. |
| Paired financial comparisons, direction classification, cohort metrics and interpretation | Aetherion Research/Application | Operate on aligned TensorSpace results and original mapped metadata; do not duplicate reusable numerical algorithms. |
| A2 experiment specification, canonical identity, artifact schemas, result validation and future artifact-store adapter | `Aetherion.Research` contracts; `Aetherion.Application` workflow/store adapter | Separate `aetherion.a2.*` schemas. Reuse verified A1 import references and proven generic integrity patterns only. No A1 schema/fingerprint change. |
| Numerical smoothing | TensorSpace T4 | Continue through accepted package API; no duplicate SMA or TensorSpace source change. |

Actual namespace/class contracts are not created in this design phase. Existing `EffectiveSignalIdentity`, transformation result and preparation contracts remain authoritative. Result readers must verify signal/residual identities against configuration, descriptor/options and origin mapping (R1-N3); no A2.1.1 production refactor is included.

## Prerequisites and staged scope

### Before A2.1.2.1

1. Obtain architecture approval of the protocol, metrics, artifact identities, execution context, failure/cancellation and data boundaries.
2. Decide the narrow TensorSpace descriptive-numeric prerequisite. The accepted T4 inventory has no general-purpose statistics or discrete-difference API. Proposed minimum: finite-series min/max/mean/population dispersion, safe RMS/mean-absolute summaries, and first/second discrete differences with endpoint coordinate alignment. Do not add quantiles, broad statistical distributions, autocorrelation, peak/extrema detectors or a generalized analytics library. The TensorSpace owner should assign/version a small public API proposal, test it independently against synthetic vectors, and provide package/source identity evidence. If not accepted, pause and seek a reviewed ownership exception; do not duplicate generic math silently in Aetherion.
3. Freeze bounded resource limits for candidate origins, result rows, canonical artifact sizes and closure/config metadata. Existing A2.1.0 maximum prepared count is 100,000 combined fit/warm-up observations; TensorSpace operation work/memory/time budgets remain separate. The deferred exceptional-closure materialization observation stays open until a specific bounded contract is approved.
4. Preflight an authorized verified import and disclose source/availability limitations; no market run without license, provenance review and adequate history.

### A2.1.2.1 — Controlled descriptive experiment

- Add only a callable descriptive experiment specification/request, preflight/cohort/result contracts, bounded orchestration and validators after approval.
- Freeze E01–E04 and the rolling 126 fit count; derive exact warm-up 0/1/2/4. Use one canonical common preflight cohort; preserve every candidate, exclusion and execution status.
- Call A2.1.1 for each transform; call TensorSpace summary/difference operations for required generic numerical metrics. Aetherion computes domain-aware pairing and relative metrics.
- Produce deterministic per-origin metric/results and matched summaries. Keep individual metric trade-offs; no composite ranking, p-values, model forecast or spectral analysis.
- Later persistence (if approved) consumes the artifact proposal; it is not required to prove in-memory calculation correctness and does not change A1 stores.

### A2.1.2.2 — Separate follow-on studies

**2.2a training-window sensitivity:** compare predeclared A2 eligible-observation rolling/expanding lengths as a separate factor, with full outputs and common-coordinate measurements. Preserve the existing A1 scheduled-session sensitivity as a distinct study. Do not choose the best window/configuration on an exposed holdout.

**2.2b predictive comparison:** blocked until a reviewed model/adapter explicitly accepts each effective transformed domain, creates only causal origin-time forecasts and supplies matching future target semantics. Use exact prospective scheduled-session date mappings, unchanged targets after missing outcomes, transformed-domain outcome generation/mapping that is predeclared without leakage, naive/drift baselines and a chronologically later untouched period. If this requires A2.2 fitting/forecasting capability, sequence after that capability; A1 harmonic v1.0 remains unchanged. A2.1.2.2 may be renumbered/subdivided only by an explicit roadmap decision.

## Validation plan for future implementation

No production tests are added in A2.1.2.0. The implementation must add focused synthetic tests before any market analysis:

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

Architectural review must decide whether to approve the narrow TensorSpace prerequisite and the proposed schema/identity names; confirm dependency evidence must be verified inside the actual runner; choose final bounded artifact/origin/closure limits; and approve how runtime/platform metadata participates in the numerical-result digest. Scientific review must approve the population SD convention, direction tolerances, equal-origin descriptive summaries and the distinction between complete and pairwise cohorts. Data review must establish authorized source, history, adjustment vintages, availability evidence and an untouched evaluation period. No execution begins until those gates close.
