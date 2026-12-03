# Aetherion A2.1.2.2a.3.0 — CF1 Validation

**Status: Draft for architectural review; not architecturally accepted.** This implementation is restricted to synthetic fixtures and validation infrastructure. It does not execute L01–L15, use real-market data, or change production numerical definitions.

## Architecture

The validation runner at `tools/Aetherion.ScientificValidation` exercises the production import, application-controlled preflight, and sequential `WindowSensitivityExecutionWorkflow`. It emits bounded semantic JSON evidence compressed with gzip. `scripts/a2_1_2_2a_3_0_populated_reference.py` is an independent standard-library Python verifier. It reads semantic input values and exact binary64 bit patterns; it does not call production numerical or identity encoders, nor does it use production canonical bytes as expected values. The previous CP2 and 43-vector references remain separate and unchanged.

## Fixtures

| Fixture | Production candidates | Eligible/successful cells | Coverage |
|---|---:|---:|---|
| F01 | 1 | 1/1 | Early partial eligibility; single-cell execution with incomplete 16-cell matrix and 57 population/1,872 aggregate inventories |
| F02 | 1 | 16/16 | Complete matrix at 256 observations; all windows/transforms, comparison families and aggregate inventory |
| F03 | 2 | 32/32 | Distinct supports at two scheduled origins; ordered and equal-origin aggregation |
| F04 | 1 | 15/16 | Recoverable transformation failure after successful earlier numerical operations; one failed eligible cell, continued execution, partial operation evidence and aggregate exclusion |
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
- Twenty-four F02 semantic corruption mutations and two F04 failure-evidence mutations are rejected, including changed values, missing/duplicate configurations, fitting/warm-up/source mappings, cutoff, support order, local context identity/predicate, C03 primary operand membership, stencil indexes, population membership, missing comparisons/aggregates, metric and operation states, denominators, dependency evidence, nonfinite values, and invalid numeric types.

The comparator keeps numerical tolerance separate from exact identity, support ordering, source mapping, and index equality. Specification, local context, expected/realized support and population, and execution-policy identities are independently reconstructed from semantic fields. The Python verifier also independently reconstructs the NYSE schedule and source admission/fitting/warm-up membership for all six fixtures. Expected-support digests are currently re-encoded from exported semantic operands; independent derivation of expected-support membership and complete preflight identity reconstruction remain incomplete. The F02 fitting-support mismatch is diagnosed below as a production canonical-JSON defect. The production digest and schema are unchanged. Warm-up, populated numerical-result/result-content identity reconstruction and subsequent R2 gates were not attempted after the authorized stop condition.

R1 corrected the confirmed production defect by removing MaximumWorkUnits, MaximumMemoryMegabytes, MaximumWallClockTime.HasValue, and MaximumWallClockTime.Value.Ticks from the existing draft v1 local transformation-context identity. Transformation options, dependency evidence, exact ordered input bits, seed, tolerances, and missing/infinite policies remain bound. The C03 contexts remain in the numerical-result encoder; budgets remain in execution-policy and result-content evidence. The positive integration regression varies work, memory, and wall-clock budgets independently: specification/preflight/policy identities change, local contexts and complete scientific outputs remain bit-identical, numerical-result identity remains unchanged, and result-content identity changes. Changing the seed or exact input still changes context identities. The original defect and pre-correction observed digests are retained in the evidence report.

The F02 specification discrepancy was caused by the Python reference formatting binary64 tolerances as fixed decimals instead of the accepted `a2-json-v1` round-trip representation (`1E-10`, `1E-08`). The previous probe's first differing byte was offset 9709 (zero-based UTF-8), in `numericContext.absoluteTolerance`; canonical lengths were 11,121 bytes before correction and 11,109 after. The corrected independent F02 specification hash matches the observed production value `aetherion.a2.window-sensitivity-specification.v1:1e2c85f37fb6b617fc20ec6b289dfd571147653f2a33f4fc3a29b8f66d01f5a7`. The earlier `4081...` value is retained as a historical probe result, not a known answer. Complete preflight identity reconstruction is still not established.

## R2 F02 fitting-support diagnostic and stop

The validation runner now emits a one-fixture, bounded diagnostic sidecar from the same production payload builder: `docs/evidence/diagnostics/A2_1_2_2A_3_0_F02_W01_fitting_support_production.raw` (14,907 bytes; maximum 65,536). The independent canonical payload, rebuilt from F02 semantic evidence rather than production bytes, is preserved beside it as `A2_1_2_2A_3_0_F02_W01_fitting_support_reference.json` (14,908 bytes). `--compare-fitting-canonical` independently compares these payloads.

All ordered fields and bytes match except one missing delimiter. At zero-based UTF-8 byte offset **1230**, the reference has `}` closing the `metadata` object immediately after `metadata.fittingStart`; production has `,` beginning the `fitting` property instead. Inserting that one `}` into the diagnostic production bytes makes the complete 14,908-byte payload byte-for-byte identical to the semantic reference. The production payload is malformed JSON and is still hashed as raw bytes. This explains the observed production digest `e1715bcbf87f8a203e95acda81f162fffb440fc5e3be33d797148119b652fede`; the valid independently reconstructed payload hashes to `9a6fe407447d471ea51b24f05b2f38d23dc62b40643271b2d2ef0c1ea67b9348`. The divergence is in `WindowSensitivityIdentity.CalculateFittingSupportIdentity()` after the `fittingStart` field and before `fitting`, not in a field value.

For this F02 snapshot, decimal values, nulls, field ordering, UTC timestamps, string content, mappings and target order all match once the missing object terminator is inserted. Source timestamps have zero seventh fractional digits and these fixture strings contain no control characters, so this trace does not validate nonzero 100-ns timestamp ticks or all Unicode/control escaping cases. No accepted fitting schema or expected hash was changed. This is a demonstrated production contract defect; under the R2 disposition, work stops here for architectural review. Warm-up and later identity families, F04-late, and remaining mutations are intentionally not claimed or attempted pending disposition.

## Bounds and resources

The validation exporter caps each uncompressed fixture at 128 MiB and each gzip output at 32 MiB. Measured evidence ranges from F01 at 2,171,025 expanded / 87,590 compressed bytes to F03 at 125,425,818 expanded / 10,048,131 compressed bytes; all six fixtures are below both limits. The evidence schema separately caps decompressed input at 128 MiB. These fixture limits do not alter the accepted CP2 logical resource ceilings (256 candidates, 4,096 attempts, 50,768 adapter invocations, 71,248 TensorSpace reservations, 3,840 C01 RMS calls, 4,244,480 principal series values, 1,872 aggregates, and 12,609,536 combined preflight support work). Logical limits are not process-memory or runtime guarantees.

## Validation status and stop condition

R1's six-fixture structural/numerical checks, 24 F02 and two F04 corruption tests, accepted 43-vector/CP2/T5 references, budget invariance test, and 667/667 Release suite remain passing historical R1 evidence. R2's production diagnostic exporter builds with 0 warnings/errors and reran all six production fixture exports within their bounds; it preserved the six committed fixture files. The R2 task stops at the demonstrated malformed fitting-support payload. CF1 is not complete or accepted. Do not begin 2a.3.1 or execute L01–L15 pending architectural disposition.

See [evidence schema](A2_1_2_2A_3_EVIDENCE_SCHEMA.md) and [fixture evidence report](evidence/A2_1_2_2A_3_0_CF1_EVIDENCE.md).