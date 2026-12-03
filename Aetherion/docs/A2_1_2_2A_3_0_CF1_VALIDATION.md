# Aetherion A2.1.2.2a.3.0 — CF1 Validation

**Status: CF1 R3.1 architecturally accepted and closed.** This acceptance satisfies the mandatory CF1 condition attached to CP2 engineering acceptance. The validation remains limited to bounded synthetic fixtures and infrastructure; it does not execute L01–L15, use real-market data, or make predictive performance claims.

R3 and R3.1 checkpoint dispositions below are preserved as contemporaneous history. The acceptance and closure record is appended at the end of this document.

## Architecture

The validation runner at `tools/Aetherion.ScientificValidation` exercises the production import, application-controlled preflight, and sequential `WindowSensitivityExecutionWorkflow`. It emits bounded semantic JSON evidence compressed with gzip. `scripts/a2_1_2_2a_3_0_populated_reference.py` is an independent standard-library Python verifier. It reads semantic input values and exact binary64 bit patterns; it does not call production numerical or identity encoders, nor does it use production canonical bytes as expected values. The previous CP2 and 43-vector references remain separate and unchanged.

## Fixtures

| Fixture | Production candidates | Eligible/successful cells | Coverage |
|---|---:|---:|---|
| F01 | 1 | 1/1 | Early partial eligibility; single-cell execution with incomplete 16-cell matrix and 57 population/1,872 aggregate inventories |
| F02 | 1 | 16/16 | Complete matrix at 256 observations; all windows/transforms, comparison families and aggregate inventory |
| F03 | 2 | 32/32 | Distinct supports at two scheduled origins; ordered and equal-origin aggregation |
| F04 | 1 | 15/16 | Recoverable transformation failure after successful earlier numerical operations; one failed eligible cell, continued execution, partial operation evidence and aggregate exclusion |
| F04-late | 1 | 15/16 | Recoverable residual-metrics failure after successful transformation and signal-metrics operations in the same cell; preserves partial outcomes and not-attempted follow-up operations |
| F05-compressed | 1 | 16/16 | One omitted scheduled session; compressed source mapping and local transformation context evidence |
| F05-delayed | 2 | 24/24 | Delayed observation with strict availability cutoffs and distinct candidate supports |

The data are deterministic synthetic observations generated with a nonconstant nonlinear decimal schedule. The fixture source uses an exceptional NYSE closure and explicit UTC availability and revision identifiers. F01–F05 are actual production runs, including F04's one recoverable failure injected through the existing bounded numerical adapter seam. The 1,872 aggregate records are experiment-wide per fixture, not per candidate origin.

## Independent checks implemented

- Exact binary64 round-trip and bit consistency, with nonfinite values rejected.
- Independent NYSE scheduled-session/exceptional-closure reconstruction, candidate stride/order selection, source admission, availability-cutoff, fitting/warm-up membership, exact decimal values and source-mapping checks.
- Independent identity reconstruction for specification, expected/realized supports, expected/realized populations, and execution policy in populated fixtures.
- Independent identity/causal trailing-SMA reconstruction from fitting and warm-up snapshots; local transformation-context identity reconstruction from exact decimal inputs and dependency evidence; residual, backward first-difference and backward second-difference checks.
- Exact-rational reference arithmetic over binary64 operands for scalar metrics and equal-origin aggregate summaries, compared with `1e-10 + 1e-11 * max(abs(actual), abs(reference))`.
- Full fixed inventories (57 populations, 88 expected/realized support records per candidate, 1,872 aggregate records), deterministic configuration order, all 16 metric records per successful configuration, and independent C01/C02/C03 comparison arithmetic checks.
- Thirty-one F02 semantic corruption mutations and two failure-evidence mutations each for F04 and F04-late are rejected, including hash-consistent fabricated expected-support membership, incorrect nested identities, all populated digest families, partial operations, aggregate exclusions, and the previously covered source, mapping, numerical, comparison, and lifecycle corruptions.

The comparator keeps numerical tolerance separate from exact identity, support ordering, source mapping, and index equality. The statements about outstanding fitting/warm-up and populated identity families in the preceding R1/R2 account are historical and superseded by the R3 completion checkpoint below. The Python verifier now independently reconstructs all applicable fitting/warm-up identities, expected-support membership, complete preflight, numerical-result and result-content identities for all seven fixtures.

R1 corrected the confirmed production defect by removing MaximumWorkUnits, MaximumMemoryMegabytes, MaximumWallClockTime.HasValue, and MaximumWallClockTime.Value.Ticks from the existing draft v1 local transformation-context identity. Transformation options, dependency evidence, exact ordered input bits, seed, tolerances, and missing/infinite policies remain bound. The C03 contexts remain in the numerical-result encoder; budgets remain in execution-policy and result-content evidence. The positive integration regression varies work, memory, and wall-clock budgets independently: specification/preflight/policy identities change, local contexts and complete scientific outputs remain bit-identical, numerical-result identity remains unchanged, and result-content identity changes. Changing the seed or exact input still changes context identities. The original defect and pre-correction observed digests are retained in the evidence report.

The F02 specification discrepancy was caused by the Python reference formatting binary64 tolerances as fixed decimals instead of the accepted `a2-json-v1` round-trip representation (`1E-10`, `1E-08`). The previous probe's first differing byte was offset 9709 (zero-based UTF-8), in `numericContext.absoluteTolerance`; canonical lengths were 11,121 bytes before correction and 11,109 after. The corrected independent F02 specification hash matches the observed production value `aetherion.a2.window-sensitivity-specification.v1:1e2c85f37fb6b617fc20ec6b289dfd571147653f2a33f4fc3a29b8f66d01f5a7`. The earlier `4081...` value is retained as a historical probe result, not a known answer. Complete preflight identity reconstruction is still not established.

## R2 F02 fitting-support diagnostic (historical; R3 correction follows)

The validation runner now emits a one-fixture, bounded diagnostic sidecar from the same production payload builder: `docs/evidence/diagnostics/A2_1_2_2A_3_0_F02_W01_fitting_support_production.raw` (14,907 bytes; maximum 65,536). The independent canonical payload, rebuilt from F02 semantic evidence rather than production bytes, is preserved beside it as `A2_1_2_2A_3_0_F02_W01_fitting_support_reference.json` (14,908 bytes). `--compare-fitting-canonical` independently compares these payloads.

All ordered fields and bytes match except one missing delimiter. At zero-based UTF-8 byte offset **1230**, the reference has `}` closing the `metadata` object immediately after `metadata.fittingStart`; production has `,` beginning the `fitting` property instead. Inserting that one `}` into the diagnostic production bytes makes the complete 14,908-byte payload byte-for-byte identical to the semantic reference. The production payload is malformed JSON and is still hashed as raw bytes. This explains the observed production digest `e1715bcbf87f8a203e95acda81f162fffb440fc5e3be33d797148119b652fede`; the valid independently reconstructed payload hashes to `9a6fe407447d471ea51b24f05b2f38d23dc62b40643271b2d2ef0c1ea67b9348`. The divergence is in `WindowSensitivityIdentity.CalculateFittingSupportIdentity()` after the `fittingStart` field and before `fitting`, not in a field value.

For this F02 snapshot, decimal values, nulls, field ordering, UTC timestamps, string content, mappings and target order all match once the missing object terminator is inserted. Source timestamps have zero seventh fractional digits and these fixture strings contain no control characters, so the historical production trace alone did not validate nonzero 100-ns timestamp ticks or all Unicode/control escaping cases. R3's independent canonicalization tests cover those serialization cases. The original R2 stop was superseded by the architect-authorized R3 delimiter correction documented below.

## Bounds and resources

The validation exporter caps each uncompressed fixture at 128 MiB and each gzip output at 32 MiB. The final R3 maximum is F03 at 125,427,898 expanded / 10,048,550 compressed bytes; all seven fixtures are below both limits. The evidence schema separately caps decompressed input at 128 MiB. These fixture limits do not alter the accepted CP2 logical resource ceilings (256 candidates, 4,096 attempts, 50,768 adapter invocations, 71,248 TensorSpace reservations, 3,840 C01 RMS calls, 4,244,480 principal series values, 1,872 aggregates, and 12,609,536 combined preflight support work). Logical limits are not process-memory or runtime guarantees.

## Validation status and stop condition (historical R2 checkpoint)

R1's six-fixture structural/numerical checks, 24 F02 and two F04 corruption tests, accepted 43-vector/CP2/T5 references, budget invariance test, and 667/667 Release suite remain passing historical R1 evidence. R2's production diagnostic exporter builds with 0 warnings/errors and reran all six production fixture exports within their bounds; it preserved the six committed fixture files. The R2 task stops at the demonstrated malformed fitting-support payload. CF1 is not complete or accepted. Do not begin 2a.3.1 or execute L01–L15 pending architectural disposition.

See [evidence schema](A2_1_2_2A_3_EVIDENCE_SCHEMA.md) and [fixture evidence report](evidence/A2_1_2_2A_3_0_CF1_EVIDENCE.md).

## R3 authorized correction and completion checkpoint

The R2 diagnosis above is historical. R3 authorized the single production correction in `WindowSensitivityIdentity.CalculateFittingSupportIdentity()`: the metadata object is now closed before the root-level `fitting` array (`json.Append("},\"fitting\":[")`). The v1 schema remains unchanged. The corrected F02 W01 production and semantic-reference payloads are both 14,908 UTF-8 bytes and byte-identical; each hashes to `aetherion.a2.window-fitting-support.v1:9a6fe407447d471ea51b24f05b2f38d23dc62b40643271b2d2ef0c1ea67b9348`. The historical malformed 14,907-byte payload and digest remain preserved in the prior diagnostic evidence.

Compatibility inventory found no repository release tags, persisted identity/cache/database artifact, or in-repository external consumer of the malformed digest. The public v1 schema/API is documented as canonical JSON; no release or compatibility obligation for malformed JSON was found. Retain `aetherion.a2.window-fitting-support.v1`; do not add a legacy encoder. The external-consumer inventory is limited to repository-visible code and refs.

The independent Python verifier now reconstructs fitting and warm-up identities for every applicable cell, generates expected support membership from source admission, fitting snapshots, endpoint/stencil mappings and coordinates, rebuilds complete preflight identities, and independently encodes populated numerical-result and result-content identities from semantic evidence and exact exported binary64 operands. Independent arithmetic checks remain separate and use the accepted tolerance. All seven synthetic fixtures pass: F01, F02, F03, F04, F04-late, F05-compressed, and F05-delayed. The F04-late cell records successful transformation and signal metrics, failed residual metrics, and not-attempted first/second differences; failed-cell comparisons, supports, populations, and aggregate denominators are independently checked.

The R3 validation run passed the 43-vector reference, preserved CP2 vectors, accepted TensorSpace T5 verifier, focused canonical-structure and work/memory/wall-clock invariance tests, seven-fixture identity/scientific verifier, 31 F02 corruptions, two F04 and two F04-late failure corruptions, and the full Release regression (667/667; 254 Unit, 279 Integration, 134 Research; zero failures/skips). The validation runner Release build and T5 Release build reported zero warnings and errors. The evidence exporter remains bounded to 128 MiB expanded and 32 MiB compressed; the largest final fixture is F03 at 125,427,898 expanded and 10,048,550 compressed bytes.

The correction changes fitting identities and their warm-up, preflight, execution-policy, numerical-result, and result-content dependents. Specification, expected-support/population, local transformation-context, realized-support, and realized-population identities remain unchanged for the F02 representative because their semantic inputs do not bind the corrected fitting digest. Numerical values, mappings, comparison membership, population membership, aggregation, resource ceilings, and rolling-126 behavior are unchanged. Per-family old/corrected hashes and all fixture identity digests are recorded in the [evidence report](evidence/A2_1_2_2A_3_0_CF1_EVIDENCE.md).

**Disposition:** CF1 is ready for architectural review only. It remains a draft and is not accepted. No L01–L15 study, real-market experiment, merge to `main`, or 2a.3.1 work has begun. Canonicalization edge cases outside the synthetic payloads and external consumers outside the repository remain limitations; no accepted scientific definition or dependency baseline was changed.

## R3.1 independent population and aggregate verification

R3.1 closes the remaining F1/F2 verifier coverage gaps using only the Python reference and documentation; no production numerical/identity code, test project, dependency configuration, fixture, or resource limit changed. The accepted 57 ordered population definitions are now generated from the protocol's fixed membership rules. For every candidate, expected eligibility is derived from the independently verified 16 configuration eligibilities and each population's required configuration set; realized lifecycle/membership is derived from actual required-cell outcomes. Expected and realized population identities are reconstructed and checked. This covers 513 candidate-population associations across the seven fixtures.

The verifier independently generates and checks the exact ordered inventory of 1,872 aggregate keys per fixture, including uniqueness, metric identifiers, value roles, comparison groups/domains, and population associations. For each of the nine scheduled candidate occurrences across the fixtures, it independently selects each origin value from its candidate-level source: cell metrics; C01 metrics; C02 reference, comparison, or signed-difference operands; and C03 primary or supplementary domain metrics. State, numerical value, and undefined/unavailable/failure reason are checked before aggregate counts, coverage, equal-origin mean, minimum, and maximum are calculated from the verified operands. This yields 16,848 candidate-origin aggregate operand checks. No aggregate's exported origin value is used as its own expected source.

| Fixture | Origins | Successful cells | Result |
|---|---:|---:|---|
| F01 | 1 | 1 | Passed; partial eligibility and all inventories |
| F02 | 1 | 16 | Passed; complete matrix and all aggregate roles |
| F03 | 2 | 32 | Passed; distinct supports and equal-origin aggregation |
| F04 | 1 | 15 | Passed; failed-cell exclusion and aggregate evidence |
| F04-late | 1 | 15 | Passed; partial numerical failure and aggregate evidence |
| F05-compressed | 1 | 16 | Passed; compressed source support |
| F05-delayed | 2 | 24 | Passed; delayed availability and distinct supports |

F02 `--self-check` now rejects 38 corruptions: all 31 established checks plus seven targeted semantic cases. The new cases reject an aggregate value changed with internally consistent summary statistics, a value copied from the wrong configuration, a value copied from the wrong C02 comparison role, a duplicate replacing a missing key while retaining 1,872 rows, incorrect population eligibility, fabricated realized membership, and an incorrect aggregate/population association. Relevant aggregate, population, preflight, execution-policy, numerical-result, or result-content identities are recomputed where applicable; the semantic checks reject each mutation for the expected source/inventory/membership reason. F04 and F04-late each continue to reject both existing failure-evidence corruptions.

New verifier-only reruns passed all seven fixtures, all 38 F02 corruptions, both F04 and both F04-late corruptions, the accepted 43-vector reference, and the preserved CP2 identity reference. The 667/667 Release suite, TensorSpace T5 verification, focused .NET tests, and operational-budget regressions remain R3 historical evidence; they were not rerun because R3.1 changed only Python verification and documentation. No production build or dependency-verifier run was required or represented as a new R3.1 result.

The expanded F03 evidence remains 125,427,898 bytes under the existing 128 MiB limit. No limits were increased. The next milestone should consider bounded segmented evidence and incremental verification for long-history work; neither is implemented here. CF1 remains ready for final architectural review only. L01–L15, 2a.3.1, real-market experiments, and merging to `main` remain out of scope.

## Architectural acceptance and closure — 2026-12-02

Architectural acceptance of R3.1 is recorded at accepted verifier commit `982c0cf6c43e70bef9fbbdb1823facf327d25f62`. CF1 is closed and the mandatory CF1 condition on CP2 is satisfied. This acceptance confirms validation of the controlled execution and identity contracts; it does not accept or execute the L01–L15 scientific study or any predictive performance claim.

Accepted evidence comprises seven independently verified populated synthetic fixtures, all required populated identity families, 513 candidate-population associations, 13,104 experiment-wide aggregate records (1,872 per fixture), and 16,848 aggregate origin-operand associations. F02's 38 corruption mutations and the two failure-evidence mutations each for F04 and F04-late all passed. The accepted 43-vector preflight reference and CP2 identity reference passed. Work/memory/wall-clock budget invariance remains preserved. R3 verified F04 and F04-late failure evidence and recorded a 667-passed, 0-failed, 0-skipped Release regression and accepted TensorSpace T5 verification. Those production regression and dependency results are R3 historical results; R3.1 was verifier/documentation-only and did not rerun them.

Remaining, non-blocking limitations are bounded synthetic coverage rather than every possible scientific input; population lifecycle verification scoped to completed fixture executions, including recoverable configuration failures; inability to exhaustively inventory external consumers outside the repository; and F03's 125,427,898 expanded bytes against the unchanged 128 MiB limit. Long-history validation requires a bounded segmented evidence strategy and incremental independent verification. No L01–L15 study or predictive performance claim is accepted. Historical R2/R3 diagnostic payloads, defect observations, and prior identity values remain unchanged and preserved.
