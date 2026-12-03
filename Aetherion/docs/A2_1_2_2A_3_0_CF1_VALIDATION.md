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
| F05-compressed | 1 | 16/16 | One omitted scheduled session; compressed source mapping and local transformation context evidence |
| F05-delayed | 2 | 24/24 | Delayed observation with strict availability cutoffs and distinct candidate supports |

The data are deterministic synthetic observations generated with a nonconstant nonlinear decimal schedule. The fixture source uses an exceptional NYSE closure and explicit UTC availability and revision identifiers. F01–F05 are actual production runs; F04 injected failure remains covered by the existing focused integration failure-injection test seam and is not represented as a successful exporter run.

## Independent checks implemented

- Exact binary64 round-trip and bit consistency, with nonfinite values rejected.
- Source row/date/revision/availability mapping consistency, candidate ordering and cutoff checks.
- Independent identity reconstruction for expected/realized supports, expected/realized populations, and execution policy in populated fixtures.
- Independent identity/causal trailing-SMA reconstruction from fitting and warm-up snapshots; residual, backward first-difference and backward second-difference checks.
- Exact-rational reference arithmetic over binary64 operands for scalar metrics and equal-origin aggregate summaries, compared with `1e-10 + 1e-11 * max(abs(actual), abs(reference))`.
- Full fixed inventories (57 populations, 88 expected/realized support records per candidate, 1,872 aggregate records), deterministic configuration order, all 16 metric records per successful configuration, and independent C01/C02/C03 comparison arithmetic checks.
- Twenty semantic corruption mutations are rejected, including changed values, missing/duplicate configurations, fitting/warm-up/source mappings, cutoff, support order, operand and stencil indexes, population membership, missing comparisons/aggregates, metric and operation states, denominators, dependency evidence, nonfinite values, and invalid numeric types.

The comparator keeps numerical tolerance separate from exact identity, support ordering, source mapping, and index equality. Expected/realized support and population identities and the execution-policy identity are independently reconstructed from semantic fields using the accepted typed canonical primitive encoder. The Python verifier also independently recomputes C01 matched-support roughness/net-change/direction values, C02 signed scalar differences, C03 point differences and per-origin means, and equal-origin aggregate statistics. Specification/preflight identity reconstruction, numerical-result/result-content identity reconstruction, full local context evidence verification, and F04 exported failing execution remain incomplete.

An operational-budget invariance probe found a production identity-contract defect. Two successful otherwise-identical executions differing only in `MaximumWorkUnits` (10,000,000 vs. 9,999,999) produced identical transformed series and the expected changed specification, preflight, and execution-policy identities, but also different numerical-result identities. The observed dependency flows through budget-bound local transformation-context identities embedded in C03 comparison evidence and then into the numerical-result identity. The focused integration test preserves this finding; production identity semantics were not changed. This violates the required populated operational-budget invariance and blocks CF1 readiness.

The draft Python specification-identity probe is deliberately not invoked by the verifier because it disagrees with the F02 production observation (`4081dd6aa3c2a3ba416071ff6e229795f2d75c14a56fcec9cddb1165d783207d` vs. `1e2c85f37fb6b617fc20ec6b289dfd571147653f2a33f4fc3a29b8f66d01f5a7`). The divergent field/byte has not been traced, so specification and dependent preflight identities are not claimed as independently reconstructed.

## Bounds and resources

The validation exporter caps each uncompressed fixture at 128 MiB and each gzip output at 32 MiB. The observed raw/compressed sizes are recorded in the exporter output; the largest fixture is below both bounds. The evidence schema separately caps decompressed input at 128 MiB. These fixture limits do not alter the accepted CP2 logical resource ceilings (256 candidates, 4,096 attempts, 50,768 adapter invocations, 71,248 TensorSpace reservations, 3,840 C01 RMS calls, 4,244,480 principal series values, 1,872 aggregates, and 12,609,536 combined preflight support work). Logical limits are not process-memory or runtime guarantees.

## Validation status and stop condition

The accepted 43-vector preflight reference, CP2 identity reference, accepted T5 verifier, validation-tool Release build, and full Release regression passed. All five exported fixtures passed structural/numerical verification; F02 rejected all 20 corruption mutations. Full Release regression passed 667/667 (254 Unit, 279 Integration, 134 Research; zero failures/skips), including the new regression that documents the budget dependency defect. T5 verification used TensorSpace commit `499e2dff34637386bdea82663d0871fe08fe6392` and passed 13 Unit, 9 Integration, and 1 focused execution test; build had zero warnings/errors. CF1 is nevertheless incomplete: the identity families and populated budget invariance above remain unresolved, as do an exported F04 failure fixture and complete result/content identity reconstruction. Do not start 2a.3.1 or execute L01–L15 until architectural acceptance.

See [evidence schema](A2_1_2_2A_3_EVIDENCE_SCHEMA.md) and [fixture evidence report](evidence/A2_1_2_2A_3_0_CF1_EVIDENCE.md).