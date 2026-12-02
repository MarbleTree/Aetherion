# Aetherion A2.1.2.2a.1 — Specification and Multi-Window Preflight

**Status: Implementation candidate; review and architectural acceptance pending.** This milestone adds specification, scheduling, verified-import preflight, eligibility and expected-support evidence only. It does not execute transformations, metrics, comparisons, aggregates, or the L01–L15 study. It does not modify TensorSpace or the accepted rolling-126 runner.

## Baselines and disposition

- A2.1.2.2a.0 R1 protocol/architecture baseline accepted at `ee2a4c8611484a49361e4f9d910febf836a98656`.
- A2.1.2.1d R1 accepted at `ce76067c049796a0b31863e3fa9dd55a952f236c`.
- TensorSpace T5 accepted source baseline: `499e2dff34637386bdea82663d0871fe08fe6392`.
- Existing regression baseline: 618 tests (252 Unit, 249 Integration, 117 Research). The final Release result is recorded below after the complete regression run.
- A2.1.2.2a.0 is architecturally accepted; no standalone R2 is required. This 2a.1 implementation is not marked accepted until review.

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

Each preflight loads/verifies the historical artifact once and reuses the established admission/preparation implementation. The workflow retains original decimal values, source-row/session mappings, availability/revision evidence, instrument/price-basis metadata, exact origin cutoff, and five prospective target mappings through the existing contracts. Strict point-in-time and retrospective semantics remain separate; retrospective source evidence is never relabeled as authenticated point-in-time history. Existing full-import admission limitations remain in force.

Every scheduled candidate has 16 ordered cell records, including excluded cells. Eligibility is calculated independently using admitted observations, not scheduled ordinal. Stable exclusions include missing candidate observation, unavailable origin cutoff, insufficient fitting history, insufficient rolling warm-up, W04 minimum not met, rejected gap, and accepted preparation exclusion. Source/support contradiction, structural/effective resource rejection, and cancellation are not ordinary cell exclusions. Eligible cells alone retain exact support references.

## Shared supports and expected comparison support

For each candidate, the first eligible E cell in a window supplies one fitting snapshot. Other eligible cells in the same W policy must agree in both fitting-support identity and the direct ordered decimal values, mappings, availability/revision, instrument/basis, admission/cutoff, coordinates, targets, and other relevant metadata. A contradiction is fatal. Cells in one W share the snapshot object; different W policies never share snapshots. No snapshot is retained for a window with no eligible cell. Per-cell warm-up is independent and identity-bound to that window snapshot.

Expected support is built from preparation mappings and transformation output/omission contracts, without transformed values. The implemented candidate support inventory is 88 records: 36 C01 records (12 within-window identity-versus-SMA pairs × levels/residuals/first differences), 48 C03 records (12 same-transformation cross-window pairs × four domains), and four all-16 records (four domains). C01/C03/all-16 matches use authoritative source identity and full ordered difference stencils, not local index equality. Missing expected numerical coordinates are not bridged. Compressed calendar gaps remain visible in source mappings. Expected states distinguish available nonempty, defined-empty, and unavailable; realized support is always `NotEvaluated`.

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

The fixed matrix identities and resolved specification identity have standard-library Python reference vectors, independent of production identity generation. Test vectors include:

- W01-E01 combined identity: `aetherion.a2.window-sensitivity-configuration.v1:9c1d04d1884137f1023c72f27c1f3e811e96c86f99626399c53986e1003a0338`.
- Resolved specification fixture: `aetherion.a2.window-sensitivity-specification.v1:d70cc010a3508019eee8953b82b5b5fe08cd24ae8e7a446c5af1d1b8ffaee4f1`.
- Defined-empty C01-level support: `aetherion.a2.window-common-support.v1:e8cad00f8f6249c2607f78ad36c3ea395c0329ca29bc0a6132be479a92fe0677`.
- Unavailable C01-level support: `aetherion.a2.window-common-support.v1:0e6fe3c598677646d1ae047a2016be15bf9aa31bcb3c2269de1e557608348b21`.

The tests additionally verify culture independence, terminal-policy/schedule sensitivity, and effective resource-budget sensitivity. Operational paths and wall-clock execution times are not specification fields. Existing accepted 1b/1c/1d vectors are not modified.

## Tests, compatibility, and limits

Focused Release results: 7 Research tests and 13 Integration tests passed (0 failed/skipped) for `FullyQualifiedName~WindowSensitivity`. They cover all 16 independently calculated configuration vectors, fixed matrix/population inventories, terminal scheduling/23-origin protocol, shared and distinct snapshots, strict cutoff and warm-up, compressed versus rejected gaps/source rows, each individual cell at the 62–67, 125–130, 251–256, and 599–600 count boundaries, both the 600/601 structural ceiling and a lower effective prepared-observation limit, expected support counts and identity/content consistency, and deterministic cancellation before publication.

Full Release regression: `dotnet test .\Aetherion\Aetherion.slnx --configuration Release --no-restore -m:1` passed **638/638** (252 Unit, 262 Integration, 124 Research; 0 failed, 0 skipped). The T5 verifier build reported 0 warnings and 0 errors. The accepted T5 verification procedure passed; package archives, extracted assemblies, and Unit/Integration consumer assemblies matched the approved hashes listed in the identity/resource record. No new numerical experiment or performance study was run.

Known limits: this is not numerical execution; no adapter invocation, realized support, C02 arithmetic, C03 pointwise difference/mean, aggregate, scientific study, market-data claim, performance measurement, total-process-memory guarantee, persistence, CLI, or artifact family is introduced. C02 retains independent cell support rather than duplicated matched-key arrays. T5 dependency verification and full baseline compatibility are required before review/acceptance.
