# A2.1.2 — Implementation Plan

**Status:** A2.1.2.1c R1 and A2.1.2.1d R1 are architecturally accepted; no standalone R2 is required. A2.1.2.2a.0 is a proposed documentation-only protocol/architecture package pending review. Persistent artifacts, forecasting, market experiments, and visualization remain out of scope.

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

### A2.1.2.1b — Experiment contracts and common-cohort selection (implemented)

- `Aetherion.Research` owns immutable versioned specification, fixed E01–E04 controls, resource policy, cohort/preflight records and canonical specification/fitting-support/cohort identities. `Aetherion.Application.Research` resolves the verified import once, enumerates scheduled candidates, runs exact per-configuration A2.1.0 eligibility preparation, verifies common fitting support and publishes only a completed immutable preflight. Identity or direct-support disagreement is a fatal integrity status with no cohort publication; legitimate per-configuration eligibility failures remain exclusions.
- Freeze the rolling fit count at 126 and derive warm-up 0/1/2/4 through the accepted transformation configuration API. Apply stride to scheduled calendar sessions, retain missing-source candidates as explicit exclusions and keep individual configuration eligibility even when common-cohort membership fails.
- Reuse verified import admission and the existing observation-domain preparation path. Strict mode uses only the candidate origin's exact UTC availability timestamp; retrospective mode preserves the accepted null-cutoff convention. No observation is moved to another origin, interpolated or silently reindexed.
- Enforce bounded materialization before enumeration; request limits may lower but never exceed the hard ceilings. Retain one fitting-support snapshot per candidate when reproducible support is available, not four copies of fitting arrays. See [A2.1.2.1b preflight](A2_1_2_1B_EXPERIMENT_PREFLIGHT.md).
- Apply externally supplied collection limits to consumed elements even when a contract deduplicates retained values. Configuration diagnostics retain at most 64 unique codes after examining no more than 65 inputs; the explicit truncation flag participates in cohort identity.
- Validate numeric settings against TensorSpace T5 before acceptance: exact policy identifiers, finite tolerance bounds, nullable Int32 seed, work units to positive Int32 iterations, byte budgets floored to whole binary MiB without exceeding the declared bytes, and exact in-range millisecond-to-TimeSpan conversion. NumericBudget remains per operation, distinct from Aetherion's orchestration ceilings; no numeric operation executes during preflight.
- Construct completed cohorts through a specification-aware boundary that checks the authoritative application-supplied scheduled-session list, source/import provenance, instrument/currency/price basis, calendar/admission/cutoff/gap policy, origin range, retained support and effective resources. Research does not duplicate calendar enumeration.
- This stage does not invoke signal transformations or descriptive metrics, create execution/result records, aggregate outcomes, persist artifacts or run a market experiment. Numerical execution and result generation remain a separate gated stage; no composite ranking, p-values, forecast, spectral analysis or strategy claim is authorized.

### A2.1.2.1c — Controlled descriptive execution (implemented; review pending)

- `Aetherion.Research` owns immutable execution/result/comparison/coverage/aggregate contracts and explicit versioned identities. `Aetherion.Application.Research` revalidates the authoritative preflight boundary, reconstructs exact fit/warm-up inputs, verifies loaded numerical dependencies and orchestrates sequential execution. `Aetherion.Analysis` reuses the accepted TensorSpace transformation and descriptive adapters. No TensorSpace source or Research calendar logic is introduced.
- The fixed E01–E04 matrix executes every individually eligible configuration, even outside the all-four common cohort. Primary comparisons use the same realized complete four-way cohort; supplementary E01-to-E02/E03/E04 results are separate and labeled. Failed operations retain completed evidence and stable diagnostic context; mathematical undefined metrics do not become execution failures.
- Match by original endpoint coordinate and source mapping, keeping level/first/second difference support distinct. Preserve raw backward-difference units, exact 126/125/124 support, and the original source/fitting coordinate separately from numerical evaluation and causal availability coordinates.
- Freeze direction classification as `aetherion.a2.direction-classification.numeric-deadband.v1` version 1 (absolute 0, relative 1e-10). Specification identity is schema v2. The accepted 1b schema-v1 identity retains its pre-policy meaning; the runner neither silently reinterprets nor automatically upgrades v1.
- Verify the actual restore assets, resolved and intended local-feed archives, package-derived DLLs, and loaded Core/SignalProcessing assemblies and hashes at runtime. Archive hashes are per-build evidence, not source identity; rebuilt archives need not be byte-identical.
- Enforce checked, pre-execution bounds for attempts, adapter invocations, principal numerical values, mappings, metrics, comparisons, matched pairs, diagnostic records, warnings and aggregates. The limits bound retained records and allocations; they do not claim a total-process-memory limit. No process-wide cap or persistent artifact byte-size limit is implemented.
- Cross-origin summaries retain individual values, use equal origin weight over defined metrics, and report expected/eligible/attempted/successful/defined/undefined/unavailable counts. Coverage uses the declared expected-origin population; undefined/failing origins remain in its denominator. Median/quantiles remain deferred; no inference, confidence intervals, rankings or optimization is added.
- Synthetic execution validates constant/ramp results, zero-denominator propagation, matched support, direction policy, identity repeatability, supplementary pairwise eligibility, fabricated-schedule/resource rejection and loaded dependency evidence. It does not claim market evidence or predictive utility.

### A2.1.2.2 — Separate follow-on studies

**2.2a training-window sensitivity:** compare predeclared A2 eligible-observation rolling/expanding lengths as a separate factor, with full outputs and common-coordinate measurements. Preserve the existing A1 scheduled-session sensitivity as a distinct study. Do not choose the best window/configuration on an exposed holdout.

**2.2b predictive comparison:** blocked until a reviewed model/adapter explicitly accepts each effective transformed domain, creates only causal origin-time forecasts and supplies matching future target semantics. Use exact prospective scheduled-session date mappings, unchanged targets after missing outcomes, transformed-domain outcome generation/mapping that is predeclared without leakage, naive/drift baselines and a chronologically later untouched period. If this requires A2.2 fitting/forecasting capability, sequence after that capability; A1 harmonic v1.0 remains unchanged. A2.1.2.2 may be renumbered/subdivided only by an explicit roadmap decision.

## Validation and remaining gates

Focused A2.1.2.1a R1 tests cover independently calculated financial-positive known-answer vectors for constant, increasing/decreasing ramps, alternating, sinusoidal, spike, level shift, reversal, mixed, and seeded irregular inputs; population SD; singleton net-change/difference minimums; exact Identity residuals; signed residual mean; mean absolute magnitude vs mean absolute deviation semantics; maximum absolute magnitude; RMS/net change; original endpoint/evaluation/availability mapping; expanding omitted prefixes; budget failures; ordered operation diagnostics and estimate versions; failed expected/realized support; deterministic cancellation checkpoints; canonical options; and effective identity validation. Historical-import integration tests cover rolling-126 Identity/SMA-2/3/5 with exact warm-up, original dates/source rows and identities, expanding prefixes, strict delayed-observation exclusion, genuine compressed missing sessions, future mutation invariance, append prefix invariance, and repeatability.

For 1c acceptance and subsequent market research, retain these coverage gates:

- Independent known-answer vectors for each listed fixture and all metric formulas; tolerance and undefined cases; population SD convention; zero-denominator statuses; finite-number enforcement.
- Configuration validation: Identity/SMA-1/2/3/5/custom supported configuration identities, contradictory config rejection, exact warm-up and no extra context.
- Rolling 126 alignment: four configurations have identical source/date/fit coordinates; correct 0/1/2/4 warm-up; 126 outputs on complete inputs; unchanged raw decimal source; endpoint residual values copied from TensorSpace.
- Execution/results: extend synthetic tests for ordinary per-operation failures, all-fail/empty populations, interruption/cancellation checkpoints, matched mapping mismatches, future-data invariance and culture-independent execution identities. The current runner returns no completed result after observed cancellation.
- Coordinate/expanding semantics: full results retained; matched level, first-difference and second-difference endpoint intersections are distinct; no differences bridge omitted coordinates; source mapping and date preservation.
- Financial eligibility: missing sessions and closures stay metadata; strict delayed/unavailable observations excluded from fit and warm-up; retrospective limitations explicit; valid future price/availability mutations cannot affect origin transformation; source/import provenance retained.
- Effective domain integrity: stable family and effective identities are distinct; configuration/algorithm/options/residual-origin mismatch is rejected; source count/operational metadata excluded from domain identity; forecast compatibility remains unimplemented here.
- Determinism/cancellation/budgets: repeated canonical identities/content; linked application/NumericContext cancellation; no completed publication after cancellation; distinct Aetherion preparation versus TensorSpace work/memory/time failures; no successful partial result.
- Dependency/artifacts: the T5 source-to-package-to-loaded-consumer verification is implemented and must pass for this correction. Persistent artifact checksums, tamper/schema/domain/coordinate validation, bounded readers, immutable publication and staging cleanup remain future storage work.
- Retain A1/A2-V regression tests and run full Release regressions in addition to focused tests before acceptance.

Synthetic outputs are not market findings. Future market data must not be committed unless explicitly authorized; the previously examined SPY data is development-only.

## A2.1.2.1c R1 disposition

F1 reuses TensorSpace T5 descriptive statistics for cross-origin mean/minimum/maximum through the existing Analysis boundary, with equal-origin weighting, explicit failures, and cancellation. F2 retains partial operation evidence but excludes every non-Succeeded configuration from complete-configuration aggregates, preserving expected denominators and disjoint population counts. F3 applies checked preflight and runtime limits to retained scientific values, mapping references, diagnostics/warnings, summaries, operation calls, and result records, without claiming total-process-memory bounds. F4 separates approved source identity, inherited build-time source evidence, runtime package verification, and loaded-assembly verification; the runtime evidence path does not require Git. F5 adds experiment-runner coverage for scientific families, all direction contingency cells, exact boundaries, roughness/direction distinction, zero denominators, ordinary and aggregate failures, cancellation, empty/all-failed cohorts, strict delayed data, compressed gaps, support integrity failures, future mutation, append-prefix invariance, dependency mismatch, and constructor contracts.

Execution identity additions are pre-acceptance corrections to the initial 1c execution identity schemas, not reinterpretations of accepted specification schemas v1/v2. Fixed vectors were independently recalculated from the documented little-endian length-prefixed UTF-8/integer/binary64 encoding. See the controlled-execution R1 record and migration log for exact test methods, vectors, build/verifier evidence, and remaining limitations.

## A2.1.2.1d scientific integration and validation disposition

- The accepted E01-E04 matrix, 126-observation fit, exact warm-up, eligibility/cutoff, direction policy, and cohort/aggregation rules remain frozen. No tuning or new numerical algorithm was introduced.
- Thirteen explicitly defined positive synthetic signal families ran through the actual verified historical import, immutable artifact reload, strict preflight, and controlled runner. A validation-only Python oracle independently checked values, residuals, raw difference stencils, scalar metrics, all primary and supplementary pair metrics/support/units/mappings, direction counts, and aggregate populations.
- A populated deterministic execution-policy/numerical-result/result-content known-answer input and independent standard-library reference were added; the accepted empty-cohort vectors and schemas remain unchanged. Runtime/architecture and dependency provenance are fixed for the recorded vector.
- P01-P05 runner profiles were measured separately in Release. The observations distinguish allocation volume, managed-heap samples, retained-reference counts, and sampled working set; none is a total-process-memory guarantee.
- The initial smoke-reference residual-sign mistake was discarded and corrected to the accepted `input - transformed` definition before the full study. No fixture or control changed; final independent comparison found no unresolved discrepancies.
- **A2.1.2.1d R1 F1–F5:** The validation-only oracle now requires exact 16-metric and four-paired-metric inventories; reconstructs source, preparation, transformation, residual, warm-up, difference and comparison mappings/admission; independently reconciles all populations and aggregate values; and uses exact rational reference arithmetic over the accepted binary64 operands. Twenty bounded negative tests pass. Documentation now distinguishes zero-based ordinals, the 2,000-origin/8,000-attempt production hard cap from the 500/2,000 largest measured profile, and S04 identical-endpoint fitting support. The retrospective projection retains actual mapping evidence and is independently validated.
- The R1 identity-reference checks include operational elapsed time/timestamp and machine-path exclusion, culture independence, numerical/resource sensitivity, and NaN/+/-infinity rejection. These mutations exercise the independent encoder only; production identity behavior is verified by its generated known-answer vectors. The accepted P01–P05 resource measurements are unchanged because the production runner and result accounting were not modified.

See [the integration/validation record](A2_1_2_1D_SCIENTIFIC_INTEGRATION_AND_VALIDATION.md), [frozen protocol](A2_1_2_1D_SYNTHETIC_EXPERIMENT_PROTOCOL.md), [scientific results](A2_1_2_1D_SCIENTIFIC_RESULTS.md), and [resource characterization](A2_1_2_1D_RESOURCE_CHARACTERIZATION.md). This validation is synthetic-only and authorizes no real-market experiment or A2.1.2.2 work.

## Proposed A2.1.2.2a training-window sensitivity stages

The protocol and architecture package proposes a fixed 16-cell descriptive study, separate from the accepted A2.1.2.1 runner. It does not change the accepted 126-observation experiment or authorize execution.

| Stage | Proposed scope | Gate |
|---|---|---|
| **A2.1.2.2a.0** | Protocol, comparisons/metrics, architecture/compatibility, resource analysis, and implementation plan; documentation only. | Current package; stop for architectural and scientific review. |
| **A2.1.2.2a.1** | Separate specification and 16-cell multi-window preflight, exact rolling/expanding support, eligibility, identities, populations; no numerical execution. | Requires explicit acceptance of this protocol and architecture. |
| **A2.1.2.2a.2** | Sequential controlled execution and C01/C02/C03 comparisons using accepted numerical components; no arbitrary experiment framework. | Separate acceptance after 2a.1 and dependency verification. |
| **A2.1.2.2a.3** | Frozen deterministic synthetic study, independent oracle/negative tests, identity verification, and resource characterization. | Separate scientific and architectural acceptance; real-market research remains separately gated. |

See [training-window protocol](A2_1_2_2A_TRAINING_WINDOW_PROTOCOL.md), [comparison and metric specification](A2_1_2_2A_COMPARISON_AND_METRIC_SPEC.md), [architecture](A2_1_2_2A_ARCHITECTURE.md), and [implementation plan](A2_1_2_2A_IMPLEMENTATION_PLAN.md). This proposed sequence supersedes the earlier single-line 2.2a follow-on description above only for the descriptive window-sensitivity work; predictive comparison remains a distinct future study.

## Gates and unresolved design choices

The 1c R1 and 1d R1 architectural acceptances are recorded; no standalone 1d R2 is required. Prior 1a/1b R1 implementation and review status remains in their respective records. A2.1.2.2a.0 documentation is proposed and does not authorize 2a.1, a scientific study, or real-market execution. Review, data authorization, and scope approval remain gates before any market experiment. The 1b preflight alone does not create an execution result; 1c adds only an in-memory runner, and 1d validates it on synthetic inputs. Data review must establish authorized source, history, adjustment vintages, availability evidence and any untouched evaluation period.
