# Aetherion A2.1.2.2a.0 — Proposed Implementation Plan

**Status: Plan only; architectural and scientific review required before implementation.** This document proposes separately accepted stages. The current A2.1.2.2a.0 milestone has no production-code changes, no numerical execution, no new scientific results, and no resource measurement.

## Recommended staged subdivision

| Stage | Scope | Deliverable and gate |
|---|---|---|
| **A2.1.2.2a.0 — Protocol and architecture** | Current milestone: freeze questions, matrix, eligibility, comparison/population definitions, hypothesis/tolerance policy, synthetic proposal, architecture/identity boundaries, resource bounds, compatibility and implementation sequence. | Documentation-only review. Do not proceed until both scientific protocol and architecture are accepted. |
| **A2.1.2.2a.1 — Specification and multi-window preflight** | Add separate versioned window-sensitivity specification and fixed 16-cell matrix; reuse existing verified import, authoritative calendar and preparation path; independently calculate rolling/expanding eligibility; preserve all scheduled candidates, per-cell support identities, warm-up identities and all required population records. No numerical transformations or descriptive metrics. | Frozen protocol/identities and resource model; tests for all count boundaries, cutoffs, missing/gap policy, source integrity, canonical ordering, matrix validation, population accounting, empty populations, resource rejection, and no numerical adapter invocation. Separate review/acceptance. |
| **A2.1.2.2a.2 — Controlled execution and sensitivity comparisons** | Sequential execution of all eligible cells using accepted transformation and metric components; retain complete outputs; construct C01/C02/C03 pair-specific and all-16 supports; preserve operation failures/undefined metrics; calculate deterministic aggregates under explicit population labels. | Accepted 2a.1 preflight, verified T5 package/loaded assemblies, measured no new study; extensive fake-boundary and known-answer tests. Separate review/acceptance before any scientific study. |
| **A2.1.2.2a.3 — Scientific integration and validation** | Execute only frozen synthetic fixtures through verified import/preflight/runner; independent source/calendar/preparation/transformation/metric/comparison/population/identity oracle; deliberate evidence corruption; characterize actual resources and amend protocol only through explicit revision. | Frozen fixture bytes, session dates, fingerprints, formulas, tolerances, identity vectors, authorized environment. Independent validation and resource evidence; separate scientific/architectural acceptance. Stop before any real-market study unless separately authorized. |

A2.1.2.2a.1 does not begin under this milestone. Every stage must retain the existing rolling-126 public behavior and tests. The predictive study remains distinct and out of scope.

## Resource-bound derivation proposal

The current runner is specialized to four fixed configurations and fit length 126; its 8,000-attempt and retained-value limits cannot be multiplied mechanically. For proposed preflight/execution, cap candidate origins at 256 and admitted expanding fitting history at 600 for the initial protocol. These are proposed ceilings, not accepted limits. The range exceeds the proposed 23-origin/512-observation synthetic schedule by more than tenfold in origin count, allows a single bounded extension of fixture history, and keeps checked retained values finite. A request may lower limits, never raise these proposal ceilings. No candidate/configuration is silently truncated.

For each origin with all cells eligible and `N` expanding observations, transformation output lengths are `N,N-1,N-2,N-4`. Each realized length `L` contributes transformed level, endpoint residual, first difference, and second difference values `L + L + max(L-1,0) + max(L-2,0) = 4L-3` (for study `N>=256`). Each rolling fit length `n` yields `n,n-1,n-2,n-4` transformed lengths only for expanding; rolling SMA warm-up is external and every rolling transform yields `n` fitting outputs. Thus:

- W01 retained numerical values per origin: `4 * (4*63-3) = 996`.
- W02: `4 * (4*126-3) = 2,004`.
- W03: `4 * (4*252-3) = 4,020`.
- W04: `sum_w(4*(N-offset_w)-3) = 16N-28`; at N=600, 9,572.
- All 16 cells: `996 + 2,004 + 4,020 + 9,572 = 16,592` maximum retained series-value occurrences per complete origin; at 256 candidates, 4,247,552. Propose a checked retained-value ceiling of 4,300,000.

Preflight fit-support snapshots retain `4*(63+126+252+600)=4,164` fitting mappings per fully eligible origin, plus exact rolling warm-up context `4*(1+2+4)=28` mappings; at 256, 1,073,152. Count source mapping references separately from copied values and comparison mappings.

For common/pairwise mapping occurrences, bound using the conservative 600-observation maximum, without assuming all supports shrink to one shared matrix: C01 has four windows × three E01-to-SMA pairs × two populations (four-way-primary and pairwise-supplementary) × three support domains; each domain contributes at most 600 matched endpoints. This is `4*3*2*(600+599+598)=43,128` matched pairs per origin. C03 has 3 alternate policies × 4 transformations × 4 domains, each conservatively bounded by 600 endpoints: 28,800 pairs per origin. Together at most 71,928 matched coordinate-pair occurrences/origin or 18,413,568 at 256. Propose a checked ceiling of 18,500,000 matched pairs. Two source mapping references per pair give 36,827,136 references at 256. The all-16 common support may retain up to `(600+600+599+598)*16 = 38,352` per-configuration mapping references plus 2,397 common keys per origin, or 10,431,744 references at 256. Add fitting/warm-up snapshots (4,192/origin) and full per-cell result mappings (16,592/origin): the combined conservative mapping-reference bound is `36,827,136 + 10,431,744 + 256*(4,192+16,592) = 52,579,584`. Propose a checked ceiling of 54,000,000 references. Recalculate if a result record stores additional mappings or duplicates rows.

C03 point records conservatively total 28,800 per origin ×256 = 7,372,800, each with left value, right value and signed difference (22,118,400 numeric occurrences). Add configuration series values (4,247,552), C02 full-window side values/differences (12 groups ×14 scalar metrics ×3 numeric fields ×256 =129,024), C01 paired metric values (24 groups ×4 metrics ×256 =24,576), up to one scalar per each of 16 configuration metric records/origin (65,536), and up to 536 individual aggregate-origin values per origin (137,216). This conservative sum is 26,722,304 retained numeric occurrences; propose a 28,000,000 total numerical-value ceiling. Also enforce the series-only and C03-point sublimits independently. Aggregate rows retain per-origin values; do not treat the count of aggregate objects as a bound on their contents.

Other initial proposed ceilings, each independently checked:

| Dimension | Proposed ceiling and derivation |
|---|---:|
| Candidate origins | 256 |
| Matrix cells/preflight records | 4,096 (256 × 16) |
| Configuration attempts | 4,096 |
| TensorSpace adapter invocations | 22,000 (5 × 4,096 = 20,480 plus no more than 600 declared scalar-aggregate operations; exact inventory to be frozen) |
| Retained numerical series-value occurrences | 4,300,000 (derived above) |
| All retained numeric occurrences, including C03 sides/deltas and aggregate origin values | 28,000,000 (26,722,304 conservative derivation above) |
| Retained fitting/warm-up support mappings | 1,100,000 |
| Matched endpoint/stencil pair occurrences | 18,500,000 |
| C03 matched endpoint/stencil point records | 7,500,000 (28,800/origin × 256 plus margin) |
| Total mapping-reference occurrences, including all-16 common support | 54,000,000 (52,579,584 conservative derivation above) |
| Metric/comparison/status records | 150,000 (config, 12 C01 pairs × 2 populations, 12 C02 groups, 12 C03 groups and fixed inventories, with margin) |
| Comparison records | 12,500 (48 fixed comparison groups × 256 = 12,288 plus margin) |
| Aggregate records | 600 (536 maximum proposed rows: 224 per-cell scalar, 96 C01, 168 C02, and 48 C03) |
| Retained diagnostic references | 1,500,000 (4096 attempts × 5 operations × 64 maximum diagnostics = 1,310,720 plus margin) |
| Diagnostic warning references | 100,000,000 (1,310,720 × 64 = 83,886,080 maximum warning references plus margin) |

The comparison-support arithmetic is intentionally conservative: for W04 pairwise comparisons the actual shared support may be limited by rolling N, but preflight must not rely on this reduction until support is reconstructed. The proposed 600 aggregate-statistics operations cover the 536-row maximum with margin; 5 adapter calls ×4,096 attempts +600 =21,080, within the proposed 22,000 ceiling. The aggregate inventory and resulting adapter-call cap must be frozen with implementation facts in 2a.1/2a.2. All arithmetic uses checked wide intermediates; a bound overflow is an explicit resource failure.

Revisit before acceptance whether 256 candidates/600 fitting observations permit the intended scientific coverage, and whether 54,000,000 mapping references are safely representable under the chosen result layout. These are count/retention ceilings only; they do **not** guarantee total process memory or bound every temporary allocation. Candidate schedule, transformed arrays, source snapshots, comparison values, metrics, diagnostics, warnings, and future serialized artifact size are separate workload dimensions. Do not parallelize or optimize. Keep TensorSpace `NumericBudget` semantics per operation; do not present it as an experiment-wide budget.

### Required resource checkpoints

1. **Before preflight:** reject unsupported candidate/date traversal, matrix/attempt count, max admitted source history, prepared-observation, expected per-origin support/value, and all-comparison worst-case bounds. Check source/provenance/identity and dependency requirements before materializing large records.
2. **Before numerical execution:** revalidate eligible attempts, per-cell exact fit+warm-up lengths, adapter-call estimate, aggregate inventory, metric/comparison populations, all-16 and pairwise support worst cases, and effective retained-record policy. Do not use only eligible configuration count; use each configuration's actual `N`, rolling warm-up, and expanding length.
3. **During result retention:** checked-increment actual values, source/coordinate references, support snapshots, matched endpoint/stencil pairs, comparison/result/metric/population/aggregate records, diagnostics and warning references. Fail explicitly before exceeding a ceiling; never truncate scientific evidence. Cancellation remains cancellation, not a resource error.
4. **Serialization (future only):** enforce total artifact/input size, per-file size, array count and bounded reader limits in the artifact stage; retained in-memory limits do not imply serialized-byte bounds.

P01–P05 are accepted historical evidence at fixed 126/four configurations and maximum measured 500 origins/2,000 attempts. They do not predict the expanded workload and are not a performance guarantee. No new timing or memory profile is required now.

## Independent validation methodology

Reuse A2.1.2.1d R1 principles without adding a second production numerical engine. The later validation-only reference must:

- independently reconstruct source values, scheduled dates, exceptional closures, source rows, availability/revision metadata, import identity, exact origin cutoff, and eligibility/gap decisions;
- reconstruct each W01/W02/W03 exact rolling support and exact preceding warm-up, plus W04 earliest eligible history and 256-observation experimental gate;
- verify original fitting, local numerical, evaluation, causal-availability and common comparison mappings; keep full outputs and expanding prefixes;
- independently compute Identity/SMA values, residuals, raw first/second difference stencils, all accepted metrics, C01 formulas, C02 full populations/signed deltas, C03 endpoint/stencil intersections and signed differences;
- reconcile every candidate/configuration status, all named populations, pair-specific/all-16 support, attempts, failures, undefined/unavailable metric counts, denominators, coverage and equal-origin aggregates;
- verify exact inventories, deterministic identities and canonical order; reject missing, duplicate, contradictory, nonfinite or falsely matched evidence; and
- include bounded deliberately corrupted evidence tests for wrong support, wrong endpoint key, source-row/date/revision/cutoff mismatch, shifted local coordinate, cropped transformation input, bridged difference, reused population, missing denominator, altered identity, status contradiction and resource overrun.

Use exact rational arithmetic over accepted binary64 inputs where practical. Describe square-root reference precision accurately; fixed decimal precision alone is not a universal correctly-rounded-square-root proof. Validate against accepted numerical contracts, not only production outputs or a proxy collection count. Do not change hypotheses/tolerances after results are observed.

## Open review questions

1. Is the proposed W04 minimum of 256 eligible observations scientifically appropriate for the principal matrix, distinct from its mathematical minimum, and should it be a hard experimental gate or a separately reported subpopulation?
2. Are 256 candidate origins and 600 expanding observations an appropriate initial bound, and does the checked support/reference ceiling match the exact retained-object layout?
3. Should C03 all-16 common support be calculated as an expected preflight population from source mappings, a realized post-execution intersection, or both (this plan recommends both)?
4. Is the single generic signed-difference metric ID per C02/C03 sufficient while preserving typed domain, unit, metric, endpoint, and status fields?
5. Should four-way-within-window eligibility versus pairwise execution retain both primary and supplementary rows for origins present in both, as proposed?
6. Which accepted internal workflow APIs can the new orchestrator compose without adding production seams to the old runner?
7. What canonical new identity vectors and future artifact schema names are accepted, and what exact output/aggregate inventory is frozen?

## Documentation, scope and completion checklist

Current review package:

- [Training-window protocol](A2_1_2_2A_TRAINING_WINDOW_PROTOCOL.md)
- [Comparison and metric specification](A2_1_2_2A_COMPARISON_AND_METRIC_SPEC.md)
- [Architecture and compatibility](A2_1_2_2A_ARCHITECTURE.md)
- This implementation plan

Existing updates: [A2.1.2 implementation plan](A2_1_2_IMPLEMENTATION_PLAN.md), [artifact compatibility gates](A2_1_2_EXPERIMENT_ARTIFACT_SPEC.md), [decision log](A2_DECISION_LOG.md), [roadmap](A2_ROADMAP.md), [migration log](../migration-log.md), and the [A2.1.2.1d integration/validation record](A2_1_2_1D_SCIENTIFIC_INTEGRATION_AND_VALIDATION.md).

Scope exclusions remain: no production C# source, existing runner/adapters/contracts/tests, TensorSpace, A1 schema/fingerprint, numerical algorithms, forecasting, FFT/spectral work, fitting, seasonal/regime research, strategies, optimization, persisted artifacts, production CLI, visualization/UI, or real-market experiments. Do not begin A2.1.2.2a.1 during this milestone.

For the current documentation-only milestone, verify links, matrix and count arithmetic, scope/status wording, and clean diff; run no scientific/performance study. The requested Release regression check is the existing full solution test suite. Final report must provide starting/final commit SHAs, protocol decisions, eligibility rules, comparison definitions/examples, populations/aggregation, fixture design, resource analysis, contract limitations, architecture alternatives, identity compatibility, stages, open questions, regression result, document paths, and deviations. Commit and push only documentation; then stop for review.