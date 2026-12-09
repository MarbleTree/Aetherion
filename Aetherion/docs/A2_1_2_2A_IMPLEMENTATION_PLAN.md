# Aetherion A2.1.2.2a.0 — Implementation Plan and Resource Inventory

**Status: Architect-approved protocol and architecture; R1 implementation plan.** The fixed 16-cell matrix, W04 minimum 256, complete-16 primary realized population, separate specification/orchestrator, sequential execution, and structural limits of 256 candidates/600 expanding observations are accepted. Exact derived resource ceilings below are frozen inventory bounds proposed for implementation and remain provisional until measured implementation accounting confirms the layouts. This documentation-only refinement makes no production-code change, performs no numerical execution, reports no new scientific result, and makes no new performance measurement.

## Recommended staged subdivision

| Stage | Scope | Deliverable and gate |
|---|---|---|
| **A2.1.2.2a.0 — Protocol and architecture** | Current milestone: record the approved matrix, eligibility, comparison/population definitions, hypotheses/tolerance policy, synthetic proposal, architecture/identity boundaries, resource inventory, compatibility and implementation sequence. | R1 documentation-only refinement; stop for architectural review. 2a.1 is not authorized. |
| **A2.1.2.2a.1 — Specification and multi-window preflight** | Accepted R1 at `b650a900caacebecbe0cef2b5e3461a4aa61759c`: separate versioned window-sensitivity specification, fixed 16-cell matrix, verified import/calendar/preparation reuse, independent rolling/expanding eligibility, shared snapshots, expected support/population evidence, and resource/cancellation controls. No numerical transformations or descriptive metrics. | 643-test Release regression and accepted T5 verification pass. No standalone R2 is required. N1/N2 corrections are carried forward explicitly. |
| **A2.1.2.2a.2 — Controlled execution and sensitivity comparisons** | Sequential execution of all eligible cells using accepted transformation and metric components; retain complete outputs; construct C01/C02/C03 pair-specific and all-16 supports; preserve operation failures/undefined metrics; calculate deterministic aggregates under explicit population labels. | Accepted 2a.1 preflight, verified T5 package/loaded assemblies, measured no new study; extensive fake-boundary and known-answer tests. Separate review/acceptance before any scientific study. |
| **A2.1.2.2a.3 — Scientific integration and validation** | Execute only frozen synthetic fixtures through verified import/preflight/runner; independent source/calendar/preparation/transformation/metric/comparison/population/identity oracle; deliberate evidence corruption; characterize actual resources and amend protocol only through explicit revision. | Frozen fixture bytes, session dates, fingerprints, formulas, tolerances, identity vectors, authorized environment. Independent validation and resource evidence; separate scientific/architectural acceptance. Stop before any real-market study unless separately authorized. |

A2.1.2.2a.1 R1 was subsequently architecturally accepted at `b650a900caacebecbe0cef2b5e3461a4aa61759c`; the earlier pending-review wording in this historical plan is superseded. CP2 is accepted as the controlled execution engineering checkpoint after architectural acceptance of CF1 R3.1 closed its mandatory carry-forward condition. A2.1.2.2a.3.1 R1 is now architecturally accepted as preparation/validation only; the complete L01–L15 study remains gated on mandatory CP1 and separate authorization. Every stage must retain the existing rolling-126 public behavior and tests. The predictive study remains distinct and out of scope; A2.1.2.2a.3.2 awaits a separate architect assignment.

## Frozen inventory and derived resource bounds

The architect has accepted the structural maxima of **256 candidate origins** and **600 eligible expanding fitting observations**. Requests may lower, never raise, either maximum; no candidate or configuration is silently truncated. All other numbers below are exact maxima under the frozen inventory and canonical shared-evidence representation—not arbitrary margins. Use checked wide arithmetic for every product/sum; overflow is an explicit resource failure. The later implementation must compare actual object/reference layouts with this accounting before acceptance.

### Principal series values and preparation support

For a realized series of length `L`, retained principal values are transformed levels, endpoint residuals, first differences, and second differences: `L + L + (L-1) + (L-2) = 4L-3` (all study outputs have `L>=4`). For expanding fitting length `N`, output lengths are `N,N-1,N-2,N-4`; therefore the total is `4N-3 + 4(N-1)-3 + 4(N-2)-3 + 4(N-4)-3 = 16N-40`.

| Window | Maximum series-value occurrences per complete origin | At 256 origins |
|---|---:|---:|
| W01, N=63 | `4(4×63-3) = 996` | 254,976 |
| W02, N=126 | `4(4×126-3) = 2,004` | 513,024 |
| W03, N=252 | `4(4×252-3) = 4,020` | 1,029,120 |
| W04, N=600 | `16×600-40 = 9,560` | 2,447,360 |
| **All 16 configurations** | **16,580** | **4,244,480** |

One authoritative immutable fitting snapshot is retained per eligible window/origin, shared across eligible transformations only after both support identity and ordered mapping/value/provenance checks agree. At a complete origin: `63+126+252+600=1,041` mapping/value entries; at 256 origins, **266,496**. Maximum rolling warm-up mapping references are `3×(0+1+2+4)=21` per complete origin, or **5,376**; W04 has no external warm-up. Retain at most four window snapshot objects per origin (**1,024** total) and 16 cell-to-window snapshot references per origin (**4,096** total). If only a subset is eligible, retain one snapshot for the window when at least one cell is eligible and compare all eligible cells; retain none when no cell is eligible. A mismatch within that declared group is fatal.

Temporary support preparation is distinct from retained snapshots: independently constructing each of the four transformation preparations in each window can request up to `4×(63+126+252+600)+21=4,185` fitting/warm-up mapping-value entries per complete origin, or **1,071,360** across the structural candidate cap. This counts preparation construction occurrences, not simultaneous live bytes. Transformation and comparison scratch buffers must be separately inventoried against actual implementation before the later stage; no total-process-memory guarantee follows from these counts.

### Frozen comparison, population, and aggregate inventories

The exact stable population IDs, membership rules, domain rules, and canonical ordering are in [the comparison and metric specification](A2_1_2_2A_COMPARISON_AND_METRIC_SPEC.md). The complete-16 realized cohort is primary. C01 within-window four-way, individual-cell, same-transformation pairwise, and specific-pair populations remain separately labeled supplementary evidence. An empty primary population is not replaced.

| Family/retained object | Exact maximum derivation | Maximum |
|---|---|---:|
| Candidate records | `256×1` | 256 |
| Cell/preflight records and attempts | `256×16` | 4,096 |
| Configuration metric records | `256×16×16` (14 scalar and 2 series slots) | 65,536 |
| Origin-population records | `256×58` (16 individual, 4 C01 four-way, 12 C01 pair, 12 C02 pair, 1 C02 complete-16, 12 C03 pair, 1 C03 complete-16) | 14,848 |
| C01 comparison groups / metric rows | `256×12` / `256×12×4` | 3,072 / 12,288 |
| C01 support rows / matched coordinate-pair points | `256×12×3` / `256×9,312` | 9,216 / 2,383,872 |
| C02 comparison groups / metric rows | `256×12` / `256×12×14` | 3,072 / 43,008 |
| C02 reference/alternate/signed-difference values | `256×12×14×3` | 129,024 |
| C03 comparison groups / domain summary rows | `256×12` / `256×12×4` | 3,072 / 12,288 |
| C03 matched point records / left-right-difference values | `256×5,004` / `256×5,004×3` | 1,281,024 / 3,843,072 |
| Pair-specific support-domain rows, C01+C03 | `9,216+12,288` | 21,504 |
| All-16 support-domain records / common support keys | `256×4` / `256×249` | 1,024 / 63,744 |

C01 has up to 9,312 matched support points per origin: rolling `3×[(63+62+61)+(126+125+124)+(252+251+250)]=3,942`; expanding at N=600 `(3N-6)+(3N-9)+(3N-15)=5,370`. Its complete ordered source-stencil operand slots total 18,600 per origin. C03 has 5,004 points per origin: four transformations each over W01's `63+63+62+61=249` support points and W03/W04 comparisons' `126+126+125+124=501` each. C03 source-stencil operand slots total 8,724 per origin. The all-16 maximum is 63 level + 63 residual + 62 first-difference + 61 second-difference keys = 249; complete source-stencil operands total 433 per origin. Pair-specific and all-16 supports are distinct records; there is no fallback or silent deduplication.

The exact aggregate inventory is **1,872 records**:

| Aggregate family | Rows |
|---|---:|
| Individual-cell metrics: `16×14` | 224 |
| Within-window four-way cell metrics: `4×4×14` | 224 |
| Complete-16 cell metrics: `16×14` | 224 |
| C01: `4 windows×3 pairs×4 metrics×2 populations` | 96 |
| C02: `12 groups×14 metrics×3 value roles×2 populations` | 1,008 |
| C03: `12 groups×4 domains×2 populations` | 96 |
| **Total** | **1,872** |

The maximum individual aggregate-origin value slots are `1,872×256=479,232`; aggregate output has three numeric summary values (mean/minimum/maximum) per row, or 5,616. C02 retains the W02 value, alternate-window value, and signed difference per metric/population. C03 retains the equal-origin input as one per-origin mean of pointwise signed differences for each group/domain. Expected denominator, eligibility, attempts, success/failure, undefined/unavailable counts and coverage are separate fields; values/status slots remain present when undefined or unavailable.

### Numeric values, mappings, calls, and diagnostics

| Resource dimension | Exact maximum and derivation |
|---|---:|
| Principal series numeric values | 4,244,480 |
| Fitting-support source numeric values | 266,496 |
| Configuration scalar metric values | `256×16×14 = 57,344` |
| C01 scalar comparison values | 12,288 |
| C02 reference/alternate/difference values | 129,024 |
| C03 point left/right/difference values | 3,843,072 |
| C03 per-origin domain means | 12,288 |
| Individual aggregate-origin values | 479,232 |
| Final aggregate mean/minimum/maximum values | 5,616 |
| **Total retained binary64 value occurrences** | **9,049,840** |

Discrete counts, status/reason enums, and the C01 direction-agreement numerator/denominator and 3×3 contingency table are fixed fields in the metric-record inventory, not binary64 value occurrences. C01 has up to `3,072×9=27,648` contingency-table integer cells (plus numerator/denominator fields). All numeric counts remain checked integer fields.

The exact maximum principal-series mapping count includes every ordered source operand: for one output of length `L`, levels and residuals retain `2L` endpoint mappings, first differences retain `2(L-1)` stencil mappings, and second differences retain `3(L-2)`, totaling `7L-8`. The exact maximum mapping-reference inventory is therefore **23,572,480 occurrences**:

| Mapping-reference category | Occurrences |
|---|---:|
| Principal series endpoint/stencil mappings: `256×[4×(7×63-8+7×126-8+7×252-8)+(28×600-81)]` | 7,416,576 |
| Shared fitting snapshot mappings | 266,496 |
| Rolling warm-up references | 5,376 |
| Cell-to-window-snapshot references | 4,096 |
| Candidate-origin source mappings | 256 |
| Prospective target mappings | 1,280 |
| Cell-to-common-target-set references | 4,096 |
| C01 left/right complete-stencil mappings: `2×18,600×256` | 9,523,200 |
| C03 left/right complete-stencil mappings: `2×8,724×256` | 4,466,688 |
| All-16 common source keys and 16-cell stencil mappings: `(433+433×16)×256` | 1,884,416 |
| **Total** | **23,572,480** |

The adapter-call ceiling includes every defined numerical-operation category, not just per-cell execution: five accepted adapter calls per attempted cell (`5×4,096=20,480`), one C03 per-origin mean operation per pair/domain (`12×4×256=12,288`), and one cross-origin aggregate-statistics operation per frozen aggregate row (1,872). Thus the exact maximum is **34,640 TensorSpace adapter invocations**. C01's paired metrics reuse retained configuration measurements; C02 signed subtraction and C03 pointwise subtraction are checked comparison arithmetic, not additional adapter invocations. There are at most 1,348,608 comparison arithmetic/evaluation slots: 12,288 C01 metric rows, 43,008 C02 signed differences, 1,281,024 C03 point differences, and 12,288 C03 means. Preserve the accepted `NumericBudget` semantics per individual TensorSpace operation; it is not an experiment-wide budget.

Diagnostics are retained only on candidate, cell/preflight, operation, population, comparison/support, and aggregate owners; metric statuses/reason codes and point/key records do not create duplicate diagnostic objects. The exact maximum diagnostic-owner count is `256+4,096+34,640+14,848+87,040+1,872=142,752`, where comparison/support owners comprise C01 groups/metrics/supports (24,576), C02 groups/metrics (46,080), C03 groups/domain rows (15,360), and all-16 domain records (1,024). With at most 64 diagnostic references per owner, the ceiling is **9,136,128 diagnostic references**. With at most 64 warning references per diagnostic, the ceiling is **584,712,192 warning references**. If implementation requires per-point diagnostic ownership or changes either cap, revise and reapprove the inventory before implementation acceptance; do not silently omit evidence.

These are retained-object/reference and operation-count bounds only, not a total-process-memory guarantee. Input/import storage, framework overhead, temporary transformation/comparison scratch buffers, allocator overhead, and future serialized bytes are not converted into a memory promise. The structural limit, every bound and every runtime increment use checked wide arithmetic; a limit failure is explicit and never truncates scientific evidence.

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

1. Which accepted internal workflow APIs can the new orchestrator compose without changing the existing runner or adding production seams to it?
2. Do concrete immutable snapshot/reference layouts and checked arithmetic reproduce every exact inventory and derived bound in this document before implementation acceptance?
3. What implementation-backed bounds are required for temporary transformation/comparison scratch buffers and allocator/materialization peaks (without claiming total-process-memory bounds)?
4. Which canonical known-answer vectors and future artifact-family/schema identifiers are required before their separately authorized implementation stages?
5. Does the implementation preserve the stated diagnostic-owner and warning-reference caps, or does it require a reviewed inventory revision before execution work?

## Documentation, scope and completion checklist

Current review package:

- [Training-window protocol](A2_1_2_2A_TRAINING_WINDOW_PROTOCOL.md)
- [Comparison and metric specification](A2_1_2_2A_COMPARISON_AND_METRIC_SPEC.md)
- [Architecture and compatibility](A2_1_2_2A_ARCHITECTURE.md)
- This implementation plan
- [2a.1 specification and multi-window preflight](A2_1_2_2A_1_SPECIFICATION_AND_PREFLIGHT.md)
- [2a.1 identity and resource contracts](A2_1_2_2A_1_IDENTITY_AND_RESOURCE_CONTRACTS.md)

Existing updates: [A2.1.2 implementation plan](A2_1_2_IMPLEMENTATION_PLAN.md), [artifact compatibility gates](A2_1_2_EXPERIMENT_ARTIFACT_SPEC.md), [decision log](A2_DECISION_LOG.md), [roadmap](A2_ROADMAP.md), [migration log](../migration-log.md), and the [A2.1.2.1d integration/validation record](A2_1_2_1D_SCIENTIFIC_INTEGRATION_AND_VALIDATION.md).

Scope exclusions remain: no production C# source, existing runner/adapters/contracts/tests, TensorSpace, A1 schema/fingerprint, numerical algorithms, forecasting, FFT/spectral work, fitting, seasonal/regime research, strategies, optimization, persisted artifacts, production CLI, visualization/UI, or real-market experiments. Do not begin A2.1.2.2a.1 during this milestone.

For 2a.1, verify the focused specification/scheduling/support/resource/cancellation tests, existing rolling-126 compatibility, full Release solution suite, and accepted T5 dependency procedure. Report exact commands and counts, preserve approved dependency hashes, do not claim a numerical study or performance profile, and stop after commit/push for architectural review. A2.2 remains separately gated.

### A2.1.2.2a.1 implementation-backed corrections

The original R1 inventory's **58 distinct population keys** is withdrawn: one `P-MATRIX16-REALIZED` record is shared, so the unique count is 57 and the 256-candidate bound is 14,592. The provisional 584,712,192 warning-reference ceiling is not an operational default; implementation policy caps effective references at 100,000 diagnostics and 1,000,000 warnings, subject to explicit reviewed revision. No total-memory or wall-clock guarantee follows. C03 primary versus supplementary support roles and N1 C01 matched-support operations are specified in the companion identity/resource contract. The 34,640 TensorSpace calls remain provisional until the exact C01/C03 operation inventories are reconciled for 2a.2.

**N1 accounting clarification:** preflight schema v1 and its effective resource-policy identity are unchanged. The existing expected-support operand limit is a combined bound on cumulative temporary expected-support index operand construction and retained expected-support operand occurrences. It does not mean “retained operands only” and does not measure peak simultaneous scratch entries. Structural origin maxima do not guarantee that 256 origins fit under every effective policy. The 2a.2 execution-policy schema must add separate checked dimensions for revalidation/reconstruction work, retained realized references, temporary-index cumulative work and peak logical scratch, comparison/numerical scratch, and identity-generation passes. Do not silently raise the existing cap.

**N2/N3 dispositions:** duplicate diagnostic codes do not bypass the candidate diagnostic input bound: `MaterializeBoundedCodes()` now rejects after the bounded consumed-element limit, with a repeated-code enumerable regression. The existing independent Python reference methodology and 43 known answers are retained; end-to-end study-level independent verification remains a 2a.3 gate.

## A2.1.2.2a.1 R1 implementation disposition

The 2a.1 R1 candidate is accepted at `b650a900caacebecbe0cef2b5e3461a4aa61759c`; this acceptance authorizes the separately specified 2a.2 milestone but does not pre-accept its implementation. Ownership is as follows: `Aetherion.Research` owns the immutable request/resolved specification, fixed matrix, preflight/support/population contracts, resource policy, and canonical identities; `Aetherion.Application` owns verified import orchestration, calendar-resolved scheduling, preparation/admission composition, candidate construction, support reconciliation, resource enforcement, cancellation, and completed-result publication; `Aetherion.Analysis` is reused for transformation configuration/effective signal identity only. TensorSpace and the accepted rolling-126 runner are unchanged.

F1–F6 are dispositioned in [the 2a.1 specification](A2_1_2_2A_1_SPECIFICATION_AND_PREFLIGHT.md) and [identity/resource contract](A2_1_2_2A_1_IDENTITY_AND_RESOURCE_CONTRACTS.md). In brief: contracts enforce local schema, fixed inventories, canonical ordering, bounded materialization, and content/identity consistency; validated candidate construction checks derived eligibility, population membership, support membership/stencils/mappings/coordinates, and cutoff consistency; completed-result construction rechecks schedule, actual retention counts, and preflight identity. The Application workflow remains authoritative for import/calendar resolution and uses the existing preparation workflow for exact admission counts and gap decisions. A future numerical runner must independently reload and revalidate source and preparation evidence before numerical execution.

Effective limits apply to actual required support: prepared observations are fitting plus external warm-up; W04's 256 admission minimum is distinct from a resource ceiling; otherwise-eligible configurations exceeding any effective limit cause explicit `ResourceLimit`; ordinary scientific exclusions remain cell exclusions. No rolling count is shrunk and no expanding history is cropped. Expected support stores separate local/result/operand/fitting/evaluation/availability coordinates and complete ordered source stencils; no numerical transformation or adapter invocation occurs.

The retention model distinguishes support states, point objects, key references, operand occurrences, source-mapping/configuration-index references, snapshot/value/warm-up/target references, population records, diagnostic/warning occurrences, and temporary preparation/support-index occurrences. `ExpectedSupportOperandOccurrences` is not a count of every retained object or unique string; checked expected bounds and actual-evidence reconciliation are explicit. Overflow is a resource result; cancellation is not.

Independent vector inputs and 43 frozen standard-library Python known answers are committed in `scripts/a2_1_2_2a_1_reference.py` (`python scripts/a2_1_2_2a_1_reference.py --self-check`). The resolved-specification payload is field-for-field matched to production. The old production specification value `d70cc010a3508019eee8953b82b5b5fe08cd24ae8e7a446c5af1d1b8ffaee4f1` changed to `0f8e68a91e99466cafc9c3cd09c0c4f1d46b8a8aedf8fe8145acbe59da88db67` when the resource identity field was corrected to `maximumExpectedSupportOperandOccurrences`. The reference fixture's earlier `88c8f58f3ed99a05b041656c599f209f8f1039fb94cd1eef7f46df728f4cf3b6` result was corrected for omitted-prefix and C02 population-key inputs; the corrected reference now independently yields the same `0f8e...` specification identity.

Focused Release: 9 Research and 16 Integration window-sensitivity tests passed. Full Release regression: 643/643 passed (252 Unit, 265 Integration, 126 Research; zero failed/skipped), five above the 638-test reported baseline. TensorSpace T5 verifier passed 13 Unit, 9 Integration, and 1 focused execution test with zero build warnings/errors; accepted package and assembly hashes matched. Negative tests cover fabricated hash-consistent population/support evidence, wrong population identity/role/domain/configuration inventory, incorrect stencil shape/order/source mapping/coordinates, inconsistent result retention, and bounded enumerable rejection. These are historical 2a.1 results and limitations; 2a.1 is accepted at `b650a900caacebecbe0cef2b5e3461a4aa61759c`, so 2a.2 was then authorized as a separate implementation candidate. The later CP2 disposition conditionally accepts 2a.2 as an engineering checkpoint and carries independent populated identity verification into CF1 at the start of 2a.3.

## A2.1.2.2a.2 CP2 — Conditional engineering acceptance (historical before CF1 closure)

CP1 dependency recovery and resource design are accepted. At this historical checkpoint, CP2 was conditionally accepted as the controlled numerical execution engineering checkpoint: the preserved branch implements sequential execution after authoritative source/schedule/preflight/preparation revalidation, explicit operation attempt/reservation evidence, realized support and population membership, C01/C02/C03 comparisons, 1,872 equal-origin aggregate rows, and cancellation/resource enforcement. The approved C01 matched-RMS adjustment is bound in the draft execution-policy v1 identity: 3,840 RMS calls, 50,768 adapter invocations and 71,248 TensorSpace reservations. Accepted preflight policy v1, accepted package/assembly hashes, and TensorSpace are unchanged. At the time, the populated scientific execution had not yet been independently validated; CF1 R3.1 later satisfied that carry-forward condition.

Apply the CP2 corrected inventory, not the historical provisional totals: principal-series lengths at N=600 are 996/2,004/4,020/9,560, with `7,020 + 16*N - 40` per complete origin; C02 is 168 metric records/candidate; C03 primary points retain only designated pair operands (764,928 points and 2,660,352 operand occurrences structurally); C01 distinguishes the 2,390,016 naive product, 2,096,256 schedule-aware bound and preserved 2,383,872 effective cap. Group counts are not evidence counts. See the [CP2 execution record](A2_1_2_2A_2_CONTROLLED_EXECUTION.md), [comparison/aggregation record](A2_1_2_2A_2_COMPARISON_AND_AGGREGATION.md), [identity/resource contract](A2_1_2_2A_2_IDENTITY_AND_RESOURCE_CONTRACTS.md), and appended [CP1 proposal disposition](A2_1_2_2A_2_RESOURCE_POLICY_PROPOSAL.md#cp2-architectural-disposition-and-corrections).

### R1/R2 validation checkpoints (historical; superseded by R3)

R1 corrected the authorized local transformation-context identity dependency, integrated the corrected specification reference (F02 first divergence: zero-based byte 9709, `numericContext.absoluteTolerance`), added positive three-budget invariance checks, and exported F04. R2's bounded F02 W01 payload comparison diagnosed a separate production fitting-support defect: `WindowSensitivityIdentity.CalculateFittingSupportIdentity()` omitted the closing brace for `metadata` after `fittingStart`. At zero-based UTF-8 byte 1230 production had `,`, while the semantic reference had `}`; payload sizes were 14,907 versus 14,908 bytes, and inserting that one brace yielded exact byte equality. Observed historical production/reference hashes were `e1715bcb...` and `9a6fe407...`. R2 stopped for architectural disposition with later identity and corruption gates unverified. R3's authorized correction and completion are documented immediately below. See [CF1 validation](A2_1_2_2A_3_0_CF1_VALIDATION.md), [evidence schema](A2_1_2_2A_3_EVIDENCE_SCHEMA.md), and [draft evidence](evidence/A2_1_2_2A_3_0_CF1_EVIDENCE.md). Do not run L01–L15 or begin 2a.3.1 before architectural acceptance. Do not claim process-memory/time guarantees.

## A2.1.2.2a.3.0 R3 — CF1 independent verification draft

R3 authorizes the targeted fitting-support JSON correction and requires the v1 schema to remain if no compatibility obligation exists. Repository inspection found no release tags, persisted identity/cache/database artifact, or in-repository consumer of the malformed digest; the public v1 contract describes canonical JSON. The missing metadata-object delimiter was inserted, retaining `aetherion.a2.window-fitting-support.v1`. The corrected F02 W01 production and semantic payloads are byte-identical at 14,908 bytes and hash to `9a6fe407447d471ea51b24f05b2f38d23dc62b40643271b2d2ef0c1ea67b9348`; the malformed payload and `e1715bcb...` digest remain in historical evidence.

The Python reference now independently verifies all fixture fitting/warm-up identities; generates C01 pair, C03 pair, and all-16 support membership from source admission and exact ordered mappings/stencils; reconstructs complete preflight identity; and verifies populated numerical-result/result-content identities from semantic evidence and exact production binary64 operands. Independent arithmetic checks are separately tolerance-based. F04-late covers successful early operations followed by a recoverable residual-metrics failure, preserving later not-attempted operation records and excluding the failed cell from comparisons/aggregates. F02 rejects 31 corruption cases, including recomputed-digest fabricated support membership; F04 and F04-late each reject two failure corruptions.

R3 verification passed the accepted 43-vector and CP2 references, focused canonical JSON and operational-budget invariance tests, seven-fixture independent verification, TensorSpace T5 verification, and the full Release regression (667/667; 254 Unit, 279 Integration, 134 Research; zero failures/skips). The runner and T5 Release builds reported zero warnings/errors. Export/decompression bounds remain 128 MiB expanded and 32 MiB compressed; the largest fixture is F03 at 125,427,898 expanded and 10,048,550 compressed bytes. The exact downstream hash impact is recorded in [identity/resource contracts](A2_1_2_2A_2_IDENTITY_AND_RESOURCE_CONTRACTS.md) and the [CF1 evidence report](evidence/A2_1_2_2A_3_0_CF1_EVIDENCE.md).

**Historical R3 status:** All assigned R3 validation gates were complete and CF1 awaited architectural review at that checkpoint. The R3.1 acceptance below supersedes that pending disposition without rewriting the R2/R3 diagnostic and validation history.

## A2.1.2.2a.3.0 CF1 R3.1 — Architectural acceptance and closure

CF1 R3.1 is architecturally accepted and closed; the mandatory CF1 condition attached to CP2 engineering acceptance is satisfied. Seven populated synthetic fixtures independently verified all required populated identity families, 513 candidate-population associations, 13,104 experiment-wide aggregate records, 16,848 aggregate origin-operand associations, and 42 corruption checks. The 43-vector preflight and CP2 references passed. Work/memory/wall-clock invariance remains preserved; F04/F04-late failure evidence passed. R3's 667/667 Release regression and accepted TensorSpace T5 result are historical R3 results, not R3.1 reruns.

Acceptance limitations remain: bounded synthetic inputs do not represent every scientific input; population lifecycle verification is scoped to completed fixtures, including recoverable configuration failures; external repository consumers cannot be exhaustively inventoried; F03 is 125,427,898 expanded bytes under the unchanged 128 MiB limit. Long-history work needs bounded segmented evidence and incremental independent verification. No L01–L15 study or predictive performance claim is accepted. Preserve all earlier defect diagnostics and observed identities.

## A2.1.2.2a.3.1 — Long-history study preparation (R1 architecturally accepted)

This separately assigned draft begins from the architecturally accepted CF1 R3.1 baseline `06fcd2fd272921fb5ee0fb3c0cab0224e5039230`. It freezes L01-L15 sources and the 517-date calendar, runs authoritative import/preflight only, independently verifies candidate/support/population/resource evidence, and adds validation-only segmented CF1 transport. The exact frozen artifacts and verification commands are recorded in [the preparation report](A2_1_2_2A_3_1_LONG_HISTORY_STUDY_PREPARATION.md), [the versioned fixture manifest](evidence/A2_1_2_2A_3_1_source_fixtures/long_history_frozen_fixture_manifest.v1.json), and [the segmented transport specification](A2_1_2_2A_3_1_SEGMENTED_EVIDENCE_TRANSPORT.md).

Preparation stopped before any L01-L15 transformation, metric, comparison, or aggregate execution. It did not change S01-S13, public identity schemas, resource ceilings, TensorSpace, or accepted scientific metric/tolerance definitions. No real-market experiment or scientific conclusion is included. R1 is architecturally accepted; no standalone R2 is required. The accepted documentation closure is merged to `main`. At the R1 handoff, 2a.3.2 required a separate assignment; CP1 was subsequently assigned and is recorded below.

### A2.1.2.2a.3.1 R1 — Segmented evidence performance and transport closure

R1 preserves the 517-date calendar, all 45 source fixtures and their identities, the 23-origin schedule, all 45 authoritative preflight admissions, accepted CF1 evidence, and production resource ceilings. These planned experiments contain 12,165 eligible configuration cells. A bounded F03 diagnostic found repeated segment rescans in per-operand local-context identity verification and repeated preflight candidate lookup in result-content identity generation; the accepted aggregate verifier was already origin-major. The reference now reuses the current origin and compact support-identity/count state, while retaining canonical identity field order and independent provenance checks. The validation-only direct segmented writer accepts common evidence, ordered origin pairs and the complete aggregate inventory without requiring an oversized monolithic evidence file, and publishes only a complete bounded bundle.

R1 passed four of four segmented/monolithic equivalence fixtures and all 13 segmented validation cases. It also reran the accepted 43-vector and CP2 references, all seven CF1 fixture verifiers, and all 42 CF1 corruption checks. A read-only integrity verifier matched all 45 frozen preflight identity bindings and all 1,035 origin-segment sizes/digests. The separate full semantic preflight rerun did not complete: it was stopped before output because `--frozen-manifest` writes the supplied path; the accepted prior semantic report remains the baseline. The 667-test Release regression and accepted TensorSpace T5 verification are preserved historical baselines, not R1 reruns. No complete L01-L15 numerical study was run. The prior 23-hour 12-minute incomplete F03 attempt remains historical, not a pass; R1's complete F03 equivalence took 87.217 seconds, and no exact end-to-end speedup is claimed.

The mandatory CP1 condition for any complete numerical study has since been completed and architecturally accepted: direct populated C# export without an oversized monolithic intermediate; accepted semantic mappings; complete common, origin, aggregate and operation evidence; atomic publication; unchanged segment bounds; exact identity reconstruction; independent-verifier compatibility; and three separately authorized bounded pilots. This closure does not authorize the complete study. Preserve committed evidence; future complete bundles belong in a configurable local content-addressed artifact directory with immutable completed bundles and committed manifests/digests, not in the ordinary Git source tree. No Git LFS, cloud storage, external service, or history rewrite is authorized.

## A2.1.2.2a.3.2 CP1 — Execution infrastructure and bounded pilot (architecturally accepted and closed)

The separately assigned CP1 draft implements direct populated evidence export from the completed C# logical experiment using the accepted `WindowSensitivityValidationRunner` semantic mappings and the bounded Python parts transport writer. Publication is staged and atomic, content-addressed by the accepted manifest identity, verified before reuse, and remains within the existing segment/manifest limits. The four required CF1 direct-export equivalence fixtures passed with identical canonical segment bytes and identities. The local artifact store is validation-only and outside the Git source tree; complete populated bundles are not committed.

Only the authorized L01 baseline, L07 compressed-D180 and L12 delayed-D249 pilots ran. They completed sequentially as 3 logical experiments, 69 scheduled origins, 1,104 configuration slots, and 811 observed eligible/successful configuration cells; each passed full independent verification. Their complete identity inventory, resource/timing/storage measurements, reproduction commands and remaining-42 estimate are recorded in [the CP1 execution report](A2_1_2_2A_3_2_CP1_EXECUTION_INFRASTRUCTURE_AND_PILOT.md) and [versioned pilot report](evidence/A2_1_2_2A_3_2_CP1/cp1_pilot_validation_report.v1.json).

The 45-source/calendar oracle and frozen preflight identity/digest integrity checks passed; only the three authorized preflights were freshly recomputed. The independent semantic recomputation for all 45 remains incomplete and the accepted prior semantic report remains authoritative. CP1 passed the seven CF1 verifiers, 42 corruption checks, 13 segmented cases, 43-vector and CP2 identity references, the 667-test Release regression, and TensorSpace T5 verification. No other 2a.3.2 experiment ran. CP1 R1 is architecturally accepted and closed; the accepted documentation closure merges it to `main`. The complete semantic preflight limitation and historical status of the 667-test Release and TensorSpace T5 results are retained. Preserve accepted production identity schemas, scientific semantics, resource ceilings, rolling-126 behavior and dependency baseline.

### A2.1.2.2a.3.2 CP1 R1 — bounded verification and artifact integrity

R1 corrected the pilot-specific independent verifier to traverse the 23-origin schedule sequentially. It compares each populated origin pair to its frozen preflight segment, derives configuration outcome counts from verified evidence, performs the fixture conformance checks, and releases candidate trees before moving on. The transient maximum is three candidate trees; none are retained across origins. A weak-reference regression verifies release behavior over the full traversal. The three existing pilot bundles were revalidated without rerunning numerical execution; source, preflight, manifest, scientific result, and transport identities remain unchanged.

Artifact lifecycle promotion now requires a recognized successful independent pilot report with matching manifest, fixture/variant, specification, preflight, execution-policy, numerical-result, result-content, aggregate, and experiment identities. Repository-relative report paths reject traversal and symlink escape. Status schema/version/state, bundle-relative inventory and inventory digest are validated; original and revalidation reports are checked by SHA-256. New reports are appended as content-addressed revalidation records; the original CP1 v1 reports and status bindings are preserved.

R1 passed 13 segmented cases, 4 transport-parts tests, 18 artifact tests, 5 pilot-reference tests, all 7 accepted CF1 fixture verifiers and all 42 corruption checks. Frozen source/calendar and all frozen preflight identity/segment integrity checks passed. The accepted 43-vector and CP2 identity references passed. The 667-test Release and TensorSpace T5 results are preserved historical CP1 results, not R1 reruns. Measured identities, outcomes, memory observations, report/ledger digests, and reproduction commands are in [the R1 validation report](evidence/A2_1_2_2A_3_2_CP1/cp1_bounded_verification_R1_report.v1.json).

CP1 R1 is accepted and closed. Its accepted inventory is 3 logical experiments, 69 origins, 1,104 configuration slots, 811 eligible/successful configurations, 5,616 aggregate records and 129,168 aggregate-origin associations; all three bundles were independently revalidated and direct populated C# export equivalence passed 4/4 fixtures. R1 passed artifact storage 18/18, pilot reference 5/5, segmented validation 13/13, transport-parts 4/4, CF1 fixtures 7/7, corruption checks 42/42, source verification 45/45, calendar verification 517/517, frozen preflight integrity for 45 admissions/1,035 segments, and both accepted identity references. The 667-test Release regression and TensorSpace T5 verification are preserved historical CP1 baselines, not R1 reruns. The all-45-request semantic preflight rerun remains incomplete. The original CP1 v1 reports and corrected R1 v2 reports remain preserved; revalidation records are application-level append-only evidence, not tamper-proof audit storage or guaranteed durable backup.

Future CP2 requirements are a deterministic remaining-42 inventory with exact frozen source/preflight associations; sequential execution and independent verification; durable per-experiment completion records; validation of existing artifact/report bindings before skipping; restart at the first incomplete experiment; stop on unexpected scientific, identity, admission or resource failure; preservation of failed/interrupted evidence without silent replacement; complete numerical evidence outside Git; bounded segmented verification; and unchanged scientific identity schemas and resource ceilings. Generalizing the pilot-specific tooling belongs to CP2. None of these requirements implements or authorizes CP2 or the remaining experiments.

### A2.1.2.2a.3.2 CP2 Gate A R1 — internal verification complete (historical pre-acceptance snapshot)

R1 corrected Windows exact-byte checkout for checksum-bound evidence with scoped Git attributes and a binary-safe restoration of twelve LF-to-CRLF-only working-copy differences. The original CP1 v1 reports, corrected v2 reports, report digests, revalidation ledgers, bundles, and scientific identities are preserved. The three CP1 bundle/report associations were verified sequentially; no CP1 numerical execution was repeated.

The study orchestrator now enforces a process-held exclusive writer lock, durable versioned lifecycle records, unified outcome/identity/provenance reconciliation, and recovery of a promoted artifact without repeating numerical execution. A successful completion still requires complete independent scientific verification and exact report/artifact binding. The Gate A report is bound to the tested CP2 implementation revision, 25 validation tooling digests, a fresh clean Release build and assembly hash, plus accepted TensorSpace T5 evidence. Documentation-only commits after the tested revision are allowed; stale or mismatched implementation/build evidence is rejected.

The deterministic manifest contains all 45 experiments, recognizes only the three verified CP1 pilots as complete, and binds the remaining 42 to 966 origins, 15,456 slots, 11,354 eligible configurations, 78,624 aggregates, and 1,808,352 aggregate-origin associations. Fresh study, artifact, pilot-reference, segmented, transport, fixture-source, CF1, corruption, identity, source/preflight, inventory and CP1 artifact-binding checks passed; the fresh Release build had zero warnings/errors. The 667-test Release regression and accepted TensorSpace T5 verification are preserved historical evidence, not R1 reruns. The all-45 semantic preflight rerun remains incomplete.

See the [versioned Gate A R1 report](evidence/A2_1_2_2A_3_2_CP2/gate_a_r1_verification.v1.json) and [45-experiment inventory](evidence/A2_1_2_2A_3_2_CP2/complete_experiment_inventory.v1.json). At this pre-acceptance snapshot, internal Gate A verification was complete and architectural acceptance was pending. The architect subsequently accepted R1 and authorized Gate B, as recorded below. Do not repeat CP1 numerical execution, alter accepted scientific/resource contracts, or begin 2a.3.3 before its separate authorization.

### A2.1.2.2a.3.2 CP2 Gate A R1 acceptance and Gate B authorization

The architect accepted Gate A R1 on 2026-12-07 at 08:08:12 -08:00, accepting F1–F4 with no separate R2. Gate B is authorized for the frozen remaining 42 experiments. The tested implementation remains revision `035fc8309c517236053e8880a2fdf21c0a8fc154`; the successful R1 report, complete tooling digest inventory, Release executable digest, dependency evidence, CP1 bindings, and 45-entry inventory are preserved unchanged.

The first execution checkpoint is L01/compressed-d180 with `--stop-after-experiment 1`. After verifying and committing its compact evidence, restart using the same artifact root and authoritative ledger; prove the first completion is not rerun and the next pending entry is L01/delayed-d249. If that checkpoint passes, continue the remaining 41 sequentially without an additional architectural gate. Do not merge to `main` or begin 2a.3.3.

### A2.1.2.2a.3.2 CP2 — Gate B complete and architecturally accepted

Gate B completed and was architecturally accepted on 2026-12-08. All 45 frozen experiments are independently verified: 3 preserved CP1 experiments and 42 new CP2 experiments, with 1,035 origins, 16,560 slots, 12,165 eligible/attempted/successful configurations, zero failed configurations, 84,240 aggregate records and 1,937,520 aggregate-origin associations. Ineligible slots remain distinct from execution failures. The checkpoint/restart, complete identity inventory, resource observations, final verification matrix, retention location, and limitations are documented in [the CP2 complete scientific study](A2_1_2_2A_3_2_CP2_COMPLETE_SCIENTIFIC_STUDY.md) and [versioned completion evidence](evidence/A2_1_2_2A_3_2_CP2/gate_b_completion.v1.json).

Gate A R1 remains bound to tested implementation `035fc8309c517236053e8880a2fdf21c0a8fc154`; no non-documentation implementation changes followed it. CP1 numerical artifacts and reports remain preserved. The final 667/667 Release regression and fresh TensorSpace T5 verification passed. CP2 is closed; 2a.3.3 is the next milestone only after separate architectural authorization. No 2a.3.3 interpretation, real-market analysis, or preferred-window selection is included.

## A2.1.2.2a.3.3 CP1 — Scientific evidence extraction (draft; review pending)

CP1 started from clean `main` revision `2f52db6fb046a7274a68dd4938ca7ac69b5743d6` on `draft/A2.1.2.2a.3.3-CP1`. It adds a research-only Python extraction/query layer and versioned D01–D10 schema; it does not change Aetherion production code, C# tooling, TensorSpace, production identities, numerical ceilings, or accepted evidence. Existing segmented readers and artifact integrity bindings are reused. The extractor reads all accepted segments once in deterministic experiment/origin order, validates exact digests, preserves statuses and support roles, and stages output until reconciliation succeeds.

Representative extraction passed for L01/baseline, L07/compressed-D180, and L12/delayed-D249 before complete extraction. All 45 experiments reconcile to 1,035 origins, 16,560 slots, 12,165 successful configurations, 4,395 ineligible slots, zero failures, 84,240 aggregates, and 1,937,520 ordered aggregate-origin associations. The complete derived identity is `aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118`; full datasets remain outside Git. The 11 focused extraction tests passed. The accepted 667-test Release and TensorSpace results are inherited, not rerun; no numerical workflow or complete independent science-verification campaign was repeated.

Extraction observed 495.067531 s elapsed, 1,125 segment loads, at most one retained candidate tree, 228,671,488-byte peak working set, and 1,509,068,518 output bytes. These measurements are not guarantees. No independently verified backup was available, no backup was created, and no accepted evidence was modified. CP1 records this as a product-owner retention limitation. Submit the draft, schema, compact provenance/report, and interpretation plan for architectural review. Do not merge or begin CP2.

## A2.1.2.2a.3.3 CP1 R1 — Derived evidence integrity and scientific accessibility

R1 continues from clean `98fdc93b187a489a23415518b2f1ce8c0189bae1` on the existing CP1 draft branch. It preserves the original 45-experiment D01–D10 extraction identity and files. A read-only `verify` command streams hashes and logical CSV records, validates the canonical identity, original report/compact-manifest bindings, accepted study/ledger and exact input manifest inventory, and checks historical extractor provenance at its committed source revision. Current verification provenance is separate.

A separate D11 schema and staged C03 agreement extension summarize the accepted endpoint, ordered stencil, exact local transformation context, and numerical predicates without inferring one from another. Each row preserves expected/realized identities, states/reasons, exact point denominator, and separate pair-specific versus all-16 primary role. The extension binds its original CP1 extraction, accepted production manifests and segment descriptors, derivation digest, schema and output digest. D09 validates exact selectors and preserves valid unavailable/defined-empty evidence.

R1 uses research Python only: no production/C# or TensorSpace changes, numerical reruns, original output replacement, full independent semantic science-verification campaign, or CP2 interpretation. Focused extraction tests and R1 verification observations are reported in the CP1 extraction document. No independently verified backup is still available; no backup was created. Stop for architectural review; do not merge or begin CP2.

R1 verification passed against the preserved complete extraction (11 files, 2,617,590 logical rows), and complete D11 identity `aetherion.a2.long-history-c03-agreement-extraction.v1:a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d` reconciled 99,360 rows to D06 after the three-experiment representative stage. The 25 extraction tests and 13 segmented-reader, 19 artifact, and 26 study-ledger tests passed. No accepted original dataset or manifest was rewritten.

### Final integrity closure

Continued from clean `e146c1071efe402ad375e0f6baa08c9aac92f33d` on the same draft branch after architectural acceptance of R1. The accepted-complete D11 path now verifies its exact committed compact manifest/report summary bindings, including the accepted identity, original CP1 identity, external manifest/report hashes and sizes, historical derivation/schema digests, complete 45-experiment order, CSV digest/bytes/logical rows, and D06 association. Accepted-complete is the default; representative outputs pass only with explicit internal-consistency mode and are reported as not accepted. The focused extraction suite passes 34/34, including all 25 R1 tests. Original D01–D10 and accepted-complete D11 verification both pass. No D01–D10 or D11 regeneration, production change, numerical execution, or interpretation occurred. The historical D11 source revision is not independently attested; future campaigns require a clean committed implementation revision. The backup limitation remains unresolved. CP1 is complete; CP2 is not authorized.

## A2.1.2.2a.3.3 CP2.1 — Mathematical control-signal interpretation (accepted and merged)

After HF1 merged to `main` at `5edc9e9950b2aa2d32ecf7923a719a88915defe1`, CP2.1 fast-forwarded from that revision and froze its analytical expectations at `94416d7a7553eb8722f7d4618ba59904045f47c4` before examining selected outcomes. The final clean research implementation is `49ce78b278c63d602121db4ff8390a925a32f70b`; it adds isolated Python-only analysis, deterministic gzip tables, plotting conventions, D10-sourced event markers, consistent direct-comparison scales, provenance validation/publication and focused tests. No production, C#, TensorSpace, scientific identity, accepted evidence, or numerical execution changes were made.

Fresh read-only D01–D10 verification passed unchanged: 45 experiments, 11 datasets, 2,617,590 rows, 1,509,068,518 bytes, identity `aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118`. Accepted-complete D11 passed with `acceptedComplete=true`, 99,360 rows/associations, identity `aetherion.a2.long-history-c03-agreement-extraction.v1:a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d`. Together the accepted D01–D11 inventories preserve 2,716,950 derived records associated with all 45 experiments. The 18-experiment scope reconciles to 414 origins, 6,624 slots, 4,866 successful eligible configurations, 1,758 ineligible, zero failures, 33,696 aggregates and 775,008 aggregate-origin associations.

The final analysis identity is `aetherion.a2.long-history-cp2-1-analysis.v1:0af4b0e013bbde31874d991dd4f9bce946305237d22c6bc98eb19ad045835c98`. It binds 20 deterministic gzip CSV tables (28,167,766 compressed / 686,087,163 decoded bytes), 11 PNG charts (12,310,633 bytes), report and accepted inputs. Baseline controls behave consistently with predeclared expectations across L01–L06; all 768 checks are consistent with expectation or accepted support/source representation, with no unexpected or not-applicable checks. Compressed-D180 and delayed-D249 qualify contiguous-signal expectations around their distinct missing/delayed mappings. C01 preserves undefined zero-denominator roughness ratios and support distinctions; C02 remains full-window, not common-coordinate; C03 and D11 retain exact support/predicate populations and denominators. No ranking or configuration preference is derived.

Resource observations: analysis 84.731 s, charting 27.445 s, 54 D09 calls/162 segment reads, and 2,205,913,088 bytes observed peak working set; no memory/time bound is claimed. Focused CP2.1 tests passed 26/26, accepted extraction tests 39/39, and segmented-reader tests 13/13. The accepted 667-test C# regression and TensorSpace T5 verification are inherited, not rerun. Full methods, quantitative tables, chart inventory, limitations and provenance are in the [CP2.1 scientific report](A2_1_2_2A_3_3_CP2_1_MATHEMATICAL_CONTROL_SIGNALS.md) and [analysis manifest](evidence/A2_1_2_2A_3_3_CP2_1/analysis_manifest.v1.json). CP2.1 including R1 and final integrity closure was accepted and merged to `main` at `a44b5ea7a4459bbfa9c6bb99d2f14e25d6bb6032`; its artifacts remain historical and unchanged.

## A2.1.2.2a.3.3 CP2.2 — Transient and persistent local dynamics (accepted and merged)

CP2.2 starts from clean `main` revision `a44b5ea7a4459bbfa9c6bb99d2f14e25d6bb6032` on `draft/A2.1.2.2a.3.3-CP2.2`. Expectations were frozen at `23e8cccaa9f766dbeac4ee640814bb0d7330e92f` before outcome inspection. The clean Python-only research implementation is `19fb9a3b1df9f26b2e29ffed0882ad0426081e4a`; report identity is `aetherion.a2.long-history-cp2-2-local-dynamics.v1:251c584b7d514a948a2e56cdabf406d6f3215d37c345dd871c29fec590100364`. The output manifest binds both accepted CP1 identities, CP2.1/R1 dependencies, selected inventory, frozen source digests, expectation revision, implementation/schema digests, deterministic table inventory, chart/source associations, and report. It distinguishes deterministic table content from environment-dependent PNG encoding.

Scope reconciles 15 experiments, 345 scheduled origins, 5,520 slots, 4,055 eligible/attempted/successful, 1,465 ineligible, zero failures, 28,080 aggregates, and 645,840 associations. The analysis emits 25 machine-readable tables and 12 charts. Event selection includes actual event/response/recovery/window-exit boundary origins plus terminal origins; all 23 scheduled origins remain in accepted summary populations. All-origin metric coverage is reconciled to D02, including ineligible rows in its 23-origin denominators.

Analytical verification covered 2,893,122 expected waveform checks: 2,889,546 evaluated, 3,576 not applicable, zero unavailable or unexpected. Of evaluated checks, 2,882,096 were directly consistent and 7,450 qualified consistent under the unchanged CP2.1 tolerance. Selective retrieval used 212 D09 queries / 636 segment reads. The detailed findings and every chart/source association are in the [CP2.2 report](A2_1_2_2A_3_3_CP2_2_TRANSIENT_AND_PERSISTENT_LOCAL_DYNAMICS.md) and [manifest](evidence/A2_1_2_2A_3_3_CP2_2/analysis_v1/analysis_manifest.v1.json).

Analysis took 358.231 s; chart generation took 77.691 s; peak observed working set was 6,428,872,704 bytes; compressed tables were 97,145,382 bytes, decoded table content 4,789,499,859 bytes, and PNGs 4,486,530 bytes. D01–D10/D11 integrity verification took 35.689/47.892 s and accepted-input byte verification 1.316 s. These are measurements, not guaranteed resource bounds. The 87-test Python baseline and 22 CP2.2 tests passed together (109/109); accepted C# and TensorSpace results remain inherited. No C# rebuild, production numerical run, evidence regeneration, or preference claim occurred. CP2.2 was accepted and merged to `main` at `433a8f7f3818901084bc52607ff192fc4674865f`; the former review-only stop is superseded.

## A2.1.2.2a.3.3 CP2.2 R1 — Scientific selection and metadata refinement (accepted and merged)

R1 continues from clean branch starting revision `81bd501d9b5b33d8888dc78538c8585a078743ba`; refined selection policy `642376d99fbd70aba4c0504b1ac02e49bb18ea8d` preceded new outcomes. Clean implementation revision `dc01d8254a1d8dc4c46889c4556ceb2cb51dcc84` produced R1 identity `aetherion.a2.long-history-cp2-2-refinement.v1:39b4b2b13da8852c8a2a12faecf9850ffebc2f7795be9e27093a7c8ca9a9d195`. The original CP2.2 identity and all historical outputs remain unchanged.

F1 resolves transient profile selection by requiring an actual W02-eligible successful origin and complete response support; all 60 cells are evaluated, with 1,380 directly consistent principal rows. F2 derives all 45 C02 unit summaries from defined D05 observations and preserves unavailable metadata. F3 verifies explicit local coordinate/source/context support and reports 228 evaluated, 120 not applicable and 244 unavailable rows with separate coordinate and level dimensions. F4 derives eligible coordinates from the complete ordered observations admitted at each cutoff; delayed D249 is unavailable at s=251 and admitted at the first later qualifying actual origin s=272. The report and external manifest bind seven tables and five charts; manifest verification returned `acceptedComplete=true`.

The inherited 109-test Python baseline plus 22 focused R1 tests passed 131/131. Verification/analysis/chart generation was 118.043/40.807/3.342 seconds; 58 selective D09 queries read 174 segments; peak observed working set was 1,134,555,136 bytes. Tables were 77,650 compressed / 2,332,840 decoded bytes and PNGs were 1,706,385 bytes. The accepted 667-test C# regression and TensorSpace T5 are inherited. No production, TensorSpace, extraction, D11 or numerical experiment changes; no C# rebuild. CP2.2 R1/F1–F5 were accepted and merged to `main` at `433a8f7f3818901084bc52607ff192fc4674865f`; CP2.3 is authorized after the prerequisite integrity correction and fresh verification recorded in the research protocol.

## A2.1.2.2a.3.3 CP2.3 — Mixed and irregular signal characterization (authorized, in progress)

CP2.3 starts from clean accepted `main` revision `d8091778e24f42a79f8f2ec290ea4ff6088655e9` on `draft/A2.1.2.2a.3.3-CP2.3`. Prerequisite manifest-bound byte-preservation correction `515bb685702527b5550d58f6fcbdfbd6a5776027` is committed separately; the fresh D01–D11, CP2.1/R1, CP2.2 and CP2.2 R1 accepted-package/report-copy gates pass. Follow the [scientific interpretation plan](A2_1_2_2A_3_3_SCIENTIFIC_INTERPRETATION_PLAN.md): freeze and commit versioned expectations before inspecting CP2.3 outcomes, then implement research-only analysis and verification. Do not change production, C#, TensorSpace, accepted evidence, fixture definitions, thresholds, or acceptance criteria.
