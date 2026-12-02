# Aetherion A2.1.2.2a.1 — Specification and Multi-Window Preflight

**Status: A2.1.2.2a.1 R1 architecturally accepted at `b650a900caacebecbe0cef2b5e3461a4aa61759c`.** This milestone adds specification, scheduling, verified-import preflight, eligibility and expected-support evidence only. It does not execute transformations, metrics, comparisons, aggregates, or the L01–L15 study. It does not modify TensorSpace or the accepted rolling-126 runner.

## Baselines and disposition

- A2.1.2.2a.0 R1 protocol/architecture baseline accepted at `ee2a4c8611484a49361e4f9d910febf836a98656`.
- A2.1.2.1d R1 accepted at `ce76067c049796a0b31863e3fa9dd55a952f236c`.
- TensorSpace T5 accepted source baseline: `499e2dff34637386bdea82663d0871fe08fe6392`.
- Earlier accepted regression baseline: 618 tests (252 Unit, 249 Integration, 117 Research). The R1-under-refinement baseline was 638 tests (252 Unit, 262 Integration, 124 Research); the final Release result is recorded below.
- A2.1.2.2a.0 and A2.1.2.2a.1 R1 are architecturally accepted; 2a.1 R1 is accepted at `b650a900caacebecbe0cef2b5e3461a4aa61759c`, and no standalone R2 is required.

## Ownership and workflow

| Layer | Implemented contracts / responsibility |
|---|---|
| `Aetherion.Research` | `WindowSensitivitySpecificationRequest`, resolved `WindowSensitivitySpecification`, fixed `WindowSensitivityConfiguration` matrix, `WindowSensitivityResourcePolicy`, preflight candidate/cell/snapshot/warm-up/support/population/result contracts, and `WindowSensitivityIdentity`. |
| `Aetherion.Application` | `WindowSensitivityCandidateScheduler` resolves against the verified dataset calendar; `WindowSensitivityPreflightWorkflow` loads the verified import, reuses `ObservationDomainPreparationWorkflow`, evaluates cells, reconciles shared supports, constructs expected support/population evidence, enforces resource limits, observes cancellation, and publishes only completed results. |
| `Aetherion.Analysis` | Reuses the existing `SignalTransformationConfiguration` and effective signal identity behavior. No adapter is invoked by preflight. |
| TensorSpace | Unchanged; package approval and assembly hashes are unchanged. |

Operational store path belongs only to `WindowSensitivityPreflightRequest`. It is excluded from specification and preflight identities. The request names policy; only the workflow resolves its schedule through the calendar boundary and constructs the immutable resolved specification. Caller-provided schedules cannot be treated as authoritative.

## Fixed matrix and output contracts

The matrix is immutable and window-major, then transformation-major:

| Window | Policy | Fitting count | Transformation order |
|---|---|---:|---|
| W01 | Rolling observation count | 63 | E01 Identity, E02 trailing SMA-2, E03 trailing SMA-3, E04 trailing SMA-5 |
| W02 | Rolling observation count | 126 | E01–E04 as above |
| W03 | Rolling observation count | 252 | E01–E04 as above |
| W04 | Expanding history | All admitted history | E01–E04 as above; at least 256 observations required |

Rolling cells require exactly N fitting observations and exactly 0/1/2/4 preceding external warm-up observations. Their expected output length is N. W04 has no external warm-up; its expected output lengths are N, N−1, N−2, and N−4. The omitted expanding prefix and original fitting coordinates are preserved. The 600-observation maximum is a structural/resource limit: W04 is not cropped, and an eligible support above the effective limit is an experiment-level resource rejection.

## Scheduling and admission

Candidate dates are resolved from the inclusive request range, its inclusive source-history boundary, the calendar, and the scheduled-session stride. If requested, the final scheduled session in that bounded range is appended exactly once. A scheduled candidate remains in the schedule even when its observation is missing; no earlier available date substitutes for it. Empty scheduled ranges resolve to an empty schedule. The ordered resolved schedule and terminal policy are part of the specification identity. The existing rolling-126 scheduler is unchanged.

Each preflight loads/verifies the historical artifact once and reuses the established admission/preparation implementation. The workflow retains original decimal values, source-row/session mappings, availability/revision evidence, instrument/price-basis metadata, exact origin cutoff, and five prospective target mappings through the existing contracts. Authoritative admitted-history counts and gap decisions come from that preparation result; no parallel quality-report scan determines final eligibility. Strict point-in-time admission excludes unknown availability, while retrospective mode preserves known/unknown evidence without relabeling it as authenticated point-in-time history. Existing full-import admission validation remains in force.

Every scheduled candidate has 16 ordered cell records, including excluded cells. Eligibility is calculated independently using admitted observations, not scheduled ordinal. Stable exclusions include missing candidate observation, unavailable origin cutoff, insufficient fitting history, insufficient rolling warm-up, W04 minimum not met, rejected gap, and accepted preparation exclusion. Source/support contradiction, structural/effective resource rejection, and cancellation are not ordinary cell exclusions. Eligible cells alone retain exact support references.

## Shared supports and expected comparison support

For each candidate, the first eligible E cell in a window supplies one fitting snapshot. Other eligible cells in the same W policy must agree in both fitting-support identity and the direct ordered decimal values, mappings, availability/revision, instrument/basis, admission/cutoff, coordinates, targets, and other relevant metadata. A contradiction is fatal. Cells in one W share the snapshot object; different W policies never share snapshots. No snapshot is retained for a window with no eligible cell. Per-cell warm-up is independent and identity-bound to that window snapshot.

Expected support is built from preparation mappings and transformation output/omission contracts, without transformed values. The implemented candidate support inventory is 88 records: 36 C01 records (12 within-window identity-versus-SMA pairs × levels/residuals/first differences), 48 C03 records (12 same-transformation cross-window pairs × four domains), and four all-16 records (four domains). Expected operands separately retain result-series local index, transformed-value operand local index, original fitting-relative coordinate, numerical evaluation coordinate, causal availability coordinate, and every ordered source mapping in the stencil. For a stencil ending at fitting coordinate `e`, levels/residuals evaluate and become available at `e`; first differences evaluate at `e−0.5` and become available at `e`; second differences evaluate at `e−1` and become available at `e`. Expanding local indices account for the exact omitted prefix. C01/C03/all-16 matches use authoritative source identity and full ordered difference stencils, not local index equality. Missing expected numerical coordinates are not bridged. Compressed calendar gaps remain visible in source mappings. Expected states distinguish available nonempty, defined-empty, and unavailable; realized support is always `NotEvaluated`.

C02 does not create matched/intersection keys: it retains the independent full-window cell support and expected output length for each side, with the fixed C02 population association. No intersection or numerical operation is implied. C03 pair-specific support and all-16 common support remain distinct. Later primary C03 summaries require complete-16 realization and use the all-16 support; supplementary C03 pair summaries use their own pair-specific support. The exact mapping is fixed in the identity/resource contract document and no numerical difference or per-origin mean is computed here.

At a complete origin with 256 or more observations, the expected W01/W02 level, residual, first-difference, and second-difference intersections are 63/63/62/61; W03/W02 and W04/W02 intersections are 126/126/125/124 when supports permit. All-16 support is 63/63/62/61. These are expected support counts, not realized operation results.

## Population evidence

Each candidate has exactly 57 unique stable population keys: 16 individual-cell, four within-window complete-four, 12 C01, 12 C02, 12 C03, and one shared `P-MATRIX16-REALIZED`. C02 and C03 associations may reference the same matrix membership record; duplicate population keys are prohibited. Preflight records expected eligibility only; realized membership, attempts, success/failure, and metrics remain unevaluated. Empty primary membership is valid and is not substituted.

## Resource and lifecycle behavior

Structural maxima remain 256 origins, 600 expanding observations, 4,096 cell records, 1,024 fitting snapshots, 266,496 shared fitting mapping/value entries, 5,376 external warm-up mapping/value entries, and 14,592 unique candidate-population records. Effective policies may lower but not raise these maxima. Provisional experiment-wide defaults are 100,000 diagnostic-reference occurrences and 1,000,000 warning-reference occurrences; they are retention caps, not memory/time guarantees. Checked wide arithmetic and checked cumulative retention reject rather than truncate.

The immutable successful result includes the resolved specification/identity, ordered schedule, cells, shared snapshots, warm-ups, expected supports, population eligibility, expected/actual retention counts, bounded diagnostics, preflight identity, and `Completed` lifecycle. Fatal integrity/resource failure or observed cancellation cannot publish a successful cohort. Cancellation is propagated at import, candidate/cell traversal, reconciliation, common-support, identity, and pre-publication checkpoints.

## Decisions and carry-forward clarifications

- **N1:** C01 matched-support roughness later needs measurements on actual matched first-difference populations. Full-series RMS is reusable only with exact support and operation equivalence. No such adapter call is made here; the later conservative call estimate must reconcile C01 and C03 and must be revised if T5 lacks an exact capability.
- **N2:** Primary C03 uses complete-16 eligibility and all-16 support; supplementary C03 uses pair eligibility and pair-specific support. Both support identities are retained; all-16 keys may be referenced, not duplicated, where exact evidence is shared.
- **N3:** Effective experiment-wide diagnostic/warning budgets are distinct from per-owner bounded diagnostics. Exceeding either is explicit resource failure; scientific evidence is never silently dropped.
- **N4:** Exactly 57 unique membership keys, including one shared matrix population record; the 58th family-associated slot is not a second key.

## Independent identity evidence

The committed standard-library Python reference encoder is `scripts/a2_1_2_2a_1_reference.py`; run `python scripts/a2_1_2_2a_1_reference.py --self-check` to regenerate and check its 43 frozen known-answer vectors. It imports no production code and invokes no production encoder. The vectors cover all 16 combined configurations; resolved and terminal-omitted specifications; population and complete-preflight identities; four distinct fitting snapshots; exact warm-up and expanding omitted-prefix evidence; strict-delayed and compressed-gap variants; populated C01, pair-specific C03, all four all-16 domains, defined-empty and unavailable support. The independently generated resolved specification fixture was compared field-for-field with the production canonical payload.

- W01-E01 combined identity: `aetherion.a2.window-sensitivity-configuration.v1:9c1d04d1884137f1023c72f27c1f3e811e96c86f99626399c53986e1003a0338`.
- Resolved specification fixture: `aetherion.a2.window-sensitivity-specification.v1:0f8e68a91e99466cafc9c3cd09c0c4f1d46b8a8aedf8fe8145acbe59da88db67`.
- Population fixture: `aetherion.a2.window-sensitivity-population.v1:f8f15ab0775d16ac634993a0d3e740344390b76762cc3ed20328c03e39c68005`.
- Completed preflight fixture: `aetherion.a2.window-sensitivity-preflight.v1:cb3ee7bb6cb04f6d06525c02093707635791f1cec63b258b870d4233e4150b58`.
- Defined-empty C01-level support: `aetherion.a2.window-common-support.v1:e8cad00f8f6249c2607f78ad36c3ea395c0329ca29bc0a6132be479a92fe0677`.
- Unavailable C01-level support: `aetherion.a2.window-common-support.v1:0e6fe3c598677646d1ae047a2016be15bf9aa31bcb3c2269de1e557608348b21`.

The resolved specification vector changed from `d70cc010a3508019eee8953b82b5b5fe08cd24ae8e7a446c5af1d1b8ffaee4f1` to `0f8e68a91e99466cafc9c3cd09c0c4f1d46b8a8aedf8fe8145acbe59da88db67` when the canonical resource field was corrected from `maximumExpectedSupportKeyEntries` to `maximumExpectedSupportOperandOccurrences`. During independent verification, the reference fixture was also corrected to retain transformation omission metadata in every matrix cell and to use the exact `P-C02-Wxx-W02-Exx` population keys; its old and corrected specification vectors were `88c8f58f3ed99a05b041656c599f209f8f1039fb94cd1eef7f46df728f4cf3b6` and `0f8e68a91e99466cafc9c3cd09c0c4f1d46b8a8aedf8fe8145acbe59da88db67`. This corrected only validation-fixture inputs and did not alter production identity semantics. Source endpoint identity now uses typed canonical JSON with explicit null values, and source-stencil identity is typed/canonical; a negative check distinguishes null revision from literal `<null>`. Tests additionally verify culture independence, terminal-policy/schedule sensitivity, and resource-budget sensitivity. Operational paths and wall-clock execution times are excluded. Existing accepted 1b/1c/1d vectors are unchanged.

## R1 integrity and validation dispositions

| Area | Disposition and trusted boundary |
|---|---|
| F1 semantic integrity | Candidate construction validates the resolved candidate/cutoff, exact 16-cell inventory, derived eligibility and exclusion reasons, shared snapshots, all 57 population keys/eligibility identities, all 88 support keys/roles/domains/configuration indexes, expected state, ordered points/stencils, mappings, and coordinates. Completed-result construction rechecks schedule, actual retention counts, and preflight identity. Hash-consistent contradictory populations/supports and inconsistent result counts are rejected. |
| F2 admission | The Application workflow uses `TryCreateAdmittedDataset` and `PrepareAdmittedDatasetForPreflight` as the authoritative source of admitted counts, gap decisions, mappings, and eligible support. The exact preparation count—not an approximate quality-report scan—gates W04 and resource accounting. Strict unknown availability is not admitted; retrospective known/unknown evidence remains distinct. Existing import validation and admission rules are not duplicated or changed. |
| F3 effective resources | Effective limits are applied to the support actually required. The prepared-observation budget covers fitting plus external warm-up. Ordinary ineligibility remains an exclusion; otherwise-eligible support beyond a valid effective limit is a `ResourceLimit`. W04's 256 gate is independent. Rolling counts are not reduced and expanding history is not cropped. Empty schedules remain valid under reduced candidate/prepared limits. |
| F4 coordinates | Immutable expected operands distinguish result-series index, transformed operand index, original fitting coordinate, evaluation coordinate, causal availability coordinate, and complete source stencil. Levels/residuals use `e/e`; first differences use `e−0.5/e`; second differences use `e−1/e`. Expanding operand indices preserve exact omitted-prefix alignment. No transformed values are calculated. |
| F5 independent identities | The standard-library encoder contains bounded deterministic fixtures, reference inputs, and frozen known answers for the requested populated/unavailable/empty and sensitivity variants. It is field-for-field checked against the production resolved-specification payload; known-answer unit vectors also cover matrix/configuration and support identities. |
| F6 accounting | Expected and actual counts separately record candidate/cell/population/support-state/support-point/key-reference/operand/source-mapping/configuration-index/snapshot/value/warm-up/target/diagnostic/warning/preparation/support-index occurrences. `ExpectedSupportOperandOccurrences` is explicitly an operand-occurrence bound, not a count of all retained support objects or unique strings. Checked bounds and exact actual-count reconciliation reject overflow/overrun as `ResourceLimit`; cancellation remains cancellation. Public enumerables are bounded during materialization. |

Contract constructors enforce local types, fixed collection ceilings, canonical order, and identity/content agreement. The validated candidate factory enforces cross-record semantics; the authoritative Application workflow resolves source/calendar/admission evidence and constructs candidates. Any later numerical runner must independently reload/revalidate authoritative import and preparation evidence before executing adapters; this milestone adds no runner.

## Tests, compatibility, and limits

Focused Release results: 9 Research tests and 16 Integration tests passed (0 failed/skipped) for `FullyQualifiedName~WindowSensitivity`. They cover all 16 independent configuration vectors, resolved-specification and populated population vectors, culture/resource/schedule sensitivity, fixed matrix/population inventories, shared and distinct snapshots, strict delayed and unknown availability behavior, retrospective unknown evidence, compressed and rejected gaps/source rows, exact 255/256 and 600/601 boundaries, candidate/configuration/preparation/fitting/warm-up resource limits, expected support coordinates and identities, hash-consistent semantic contradictions, bounded enumerables, contradictory retention counts, and cancellation before identity/publication.

Full Release regression: `dotnet test .\Aetherion.slnx --configuration Release --no-restore -m:1 --verbosity minimal` passed **643/643** (252 Unit, 265 Integration, 126 Research; 0 failed, 0 skipped), an increase of five over the reported 638-test R1 baseline. The accepted T5 verifier passed its 13 Unit, 9 Integration, and 1 focused execution test; its build reported 0 warnings and 0 errors. Core/SignalProcessing package archives matched `b6ec08f72388552a85ae23bc85ae2c05e2f86142417ff421ae5927d5760fe74f` and `a486d219c990be2a7fd2b562dc003b6ac326ce5608558b1782abc059f739e642`; package and Unit/Integration consumer assembly hashes matched `d8aac149904e9634299d1e8a69f982fc65c13f3989cebef225caa506f0620525` and `3923a46537755c9d260e3b6be28d357b697f9f76a719a88891a74b2469e9c3d7`. No new numerical adapter invocation, numerical experiment, or performance study was run.

Known limits of 2a.1: it is not numerical execution; no adapter invocation, realized support, C02 arithmetic, C03 pointwise difference/mean, aggregate, scientific study, market-data claim, performance measurement, total-process-memory guarantee, persistence, CLI, or artifact family is introduced. C02 retains independent cell support rather than duplicated matched-key arrays. T5 dependency verification and full baseline compatibility remain required at 2a.2 execution review.
