# Aetherion A2.1.2.2a.2 CP2 — Validation Evidence

**Status:** This report preserves the CP2 implementation-candidate validation evidence for commit `462c9484410af8926ae94d8ed4d1c3b0cf061d76`. The architect has since conditionally accepted CP2 as an engineering checkpoint and transferred populated independent scientific identity verification to CF1, the mandatory first gate of 2a.3. See the disposition addendum below; the historical limitation and test evidence remain unchanged.

## Baselines

- Review branch: `draft/A2.1.2.2a.2-CP1-resource-review`
- Continuation starting commit: `8faf601a9fcb0aa937f733675709b64965c84f93`
- Accepted Aetherion preflight baseline: `b650a900caacebecbe0cef2b5e3461a4aa61759c`
- Accepted TensorSpace T5: `499e2dff34637386bdea82663d0871fe08fe6392`
- No accepted preflight schema/identity, TensorSpace capability, package version/hash, or assembly hash changed.

## Identity discrepancy diagnosis

The earlier empty-fixture production observations were `db382426256590217d7cd3a2ebd810fc94f3097523906bbcc1535b2fc454ea83` (execution policy) and `1e79375bf5c0a20074243efe0ff93c055b2c094b12b78cbbc8ad273ea4d96775` (numerical result); these were diagnostic, not independently verified known answers.

The exact cause was malformed raw Python semantic input: `preflightIdentity` contained an accidental extra `da1`. The correct UTF-8 value is 109 bytes; the erroneous value was 112 bytes. The field begins at absolute byte offset 174 and the length payload first differed at offset 175. Correcting the raw input made the original policy and numerical encodings match; the production primitive encoder was not defective. The policy known answer then changed when its ordering identifier was corrected to describe the actual candidate-major workflow.

`scripts/a2_1_2_2a_2_identity_diagnostic_inputs.json` retains the typed semantic fixture, 16-field dependency evidence, settings/resource values, collection counts, original observations, corrected execution order, and corrected production observations. The independent inputs are semantic values, not production canonical payloads.

## Independent known answers

| Identity family / fixture | Typed fields | Encoded bytes | Independent known answer |
|---|---:|---:|---|
| Execution policy, corrected ordering | 69 | 1,839 | `aetherion.a2.window-sensitivity-execution-policy.v1:8b9598f0c551ef09671c2ae32b2e332fae9c1919681ce21faf0e5f1e1643d5f3` |
| Empty semantic numerical result | 24 | 1,037 | `aetherion.a2.window-sensitivity-numerical-result.v1:9a2d9ca09b64fadc78a66a2ba4e7a2fad47b053ae744d3e8aa5b188565b7b741` |
| Canonical primitive fixture | 16 | — | `aetherion.test.canonical-primitives.v1:5dee94b2d3a4934c31da23fc2cb4b9e5c7c1a2626dae24eca1f92798815bb594` |
| Realized population fixture | 6 | — | `aetherion.a2.window-sensitivity-realized-population.v1:b72bf9e954b8876d71a3fb70343d3d1ee607a4b0560c95fee7712661dcec187e` |
| Realized support — available | 14 | 263 | `aetherion.a2.window-realized-support.v1:99055d89a8536407af4d1f5ea0f66fce3d74555789a6967534190367c0d9afef` |
| Realized support — defined empty | 5 | 174 | `aetherion.a2.window-realized-support.v1:80e79763f95f5b723ae116f6bebedaeef2374de2237a57e027d8d3841ba7cd8b` |
| Realized support — unavailable expected | 5 | 207 | `aetherion.a2.window-realized-support.v1:154cdf4c6096326172f8dbaaf26a276426158a000658a0889864b3efced09b3f` |
| Realized support — unavailable configuration failure | 5 | 213 | `aetherion.a2.window-realized-support.v1:263758ff696f0baa37f07770179d4a8f8066fb53d7aafeca11597807d1bbb365` |

Bounded production/reference traces matched on field order, declared type, discriminator, byte offset, payload length, encoded record bytes, and canonical semantic value for policy, empty numerical result, and all four support states. The policy trace includes all dependency fields in declared order; `BuildTimeSourceWorkingTreeClean` is Boolean and architecture fields are strings. The fixture records declared numeric types: work/memory/time and long resource counts are Int64, nullable seed is Nullable<Int32>, and remaining counts use their declared Int32/Int64 types.

Primitive checks cover Null versus empty string/zero; nullable Int32 and binary64; Int32/Int64; Boolean/integer; Enum/integer; strict UTF-8, non-ASCII and invalid Unicode; DateOnly min/max; signed-zero normalization; and rejection of nonfinite doubles. Local transformation-context identity deliberately preserves exact input bits, so `+0` and `-0` differ there. The accepted 43 preflight vectors and both prior result-content vectors remain unchanged; the operation-populated result-content vector has zero candidates and aggregates and is not a populated execution.

## Ordering, semantics, and mutation sensitivity

- Corrected order identifier: `sequential-candidate-major-window-major-transformation-major-v1`. A two-candidate production test verifies all 32 transformations in candidate-major/configuration-index order.
- Execution policy binds specification/preflight identity, dependency evidence, resource policy and ordering. Approved ceilings: 3,840 C01 matched RMS operations, 50,768 adapter invocations, 71,248 TensorSpace reservations.
- Numerical identity binds semantic numerical settings, dependency provenance and realized successful results. It excludes opaque spec/preflight digests, operational work/memory/time budgets, estimates, error messages and cell lifecycle failures. Execution policy binds budgets; result content retains lifecycle/diagnostic/operation evidence.
- Mutation checks cover tolerances, C01 value/status, aggregate expected-origin denominator, dependency evidence, source mapping, support order, operand index/value, population key/membership, execution resource policy, order identifier, and operation outcome/reservation. Assembly paths are excluded while dependency hashes/provenance remain bound; elapsed time is not an identity input.
- Separate realized-population v1 binds expected population identity, key, eligibility, execution state and realized membership. The established eligible-and-required-cells-succeeded rule is unchanged.

## Resource and numerical validation

The accepted preflight policy remains unchanged. Its combined retained expected-support operand plus cumulative temporary support-index construction cap remains 12,609,536; CP2 accounting separately reports retained occurrences, cumulative temporary construction, peak temporary-index entries, realized references, numerical scratch, revalidation/reconstruction and identity-generation passes.

The approved C01 allowance is a maximum, not a recalculation requirement. RMS reuse requires exact support/operand/context equivalence. The expanding-history fixture retains lengths 300/299/298/296 and checks pair-specific support, nonconstant population sensitivity, exact-equivalence reuse, ratio/reduction and exact-zero denominator behavior. Reservations remain distinct from observed T5 attempts; the latter are nullable when T5 exposes no reliable count. Cancellation and numerical failure propagation have focused coverage.

## Verification

| Check | Result |
|---|---|
| `python .\Aetherion\scripts\a2_1_2_2a_1_reference.py --self-check` | Passed 43 frozen identities and sensitivity checks. |
| `python .\Aetherion\scripts\a2_1_2_2a_2_identity_reference.py --self-check` | Passed primitive, execution-policy, empty numerical, result-content, population, and four support known answers. |
| Focused identity/RMS/order/outcome tests | Passed, including empty identity and budget/dependency/path mutations; populated C01 value/status/denominator mutations; support states; two-candidate order; operation outcome. |
| `scripts\Verify-TensorSpaceT5.ps1` | Passed. Release build 0 warnings/errors; focused verifier tests Unit 13/13, Integration 9/9, execution 1/1; accepted hashes matched. |
| `dotnet test .\Aetherion\Aetherion.slnx --configuration Release --no-restore -m:1` | Passed 666/666: Unit 254, Integration 278, Research 134; 0 failures/skips. |

## Historical limitation at validation time

A complete independently reconstructed populated scientific execution fixture/reference had not been completed when this validation report was produced. No Python reference reconstructed one production fixture spanning candidate/configuration evidence, transformed levels, residuals, first/second differences, all metric states, realized supports/populations, C01/C02/C03 comparisons, complete aggregate records, and operation attempt/outcome evidence. Empty policy/numerical traces, support/population vectors, and focused result-content vectors do not satisfy that requirement. This remains outstanding; it must not be reported as completed populated-identity verification.

## 2026-12-02 — Conditional CP2 architectural disposition

The architect conditionally accepted CP2 as the controlled numerical execution engineering checkpoint. The reported Release baseline is 254/254 Unit, 278/278 Integration, and 134/134 Research (666/666 total; zero failures or skips). The accepted TensorSpace T5 dependency, package and assembly hashes remain unchanged.

| State | Evidence / disposition |
|---|---|
| Implemented | Controlled numerical execution, resource/cancellation enforcement, comparison and aggregate production, identity families, and bounded diagnostics are present in the CP2 implementation. |
| Tested | The focused tests and full 666-test Release suite listed above passed. |
| Independently verified | Primitive canonical encoding; corrected semantic fixture; execution-policy identity; empty numerical-result identity; four realized-support states; separate realized-population identity; accepted 43 preflight vectors. |
| Conditionally accepted | CP2 as an engineering checkpoint only; no production numerical behavior or accepted dependency baseline is changed by this documentation disposition. |
| Outstanding scientific validation | CF1: independent populated scientific execution identity verification. This sequencing decision is not a waiver and is not a claim that the complete experiment has been independently validated. |

CF1 is the mandatory first validation gate of A2.1.2.2a.3. It must build a bounded semantic evidence exporter and independent reference that reconstruct candidate/configuration evidence; fitting and warm-up identities; transformed levels, residuals, first/second differences and scalar metrics; expected/realized supports and populations; C01/C02/C03 comparisons; complete aggregate records; operation attempt/outcome evidence; numerical-result and result-content identities; and nested identity dependencies, including operational-budget invariance for otherwise identical populated successful results. CF1 must pass before the complete L01–L15 study. Do not defer it beyond 2a.3, claim the populated experiment independently validated, or begin 2a.3 implementation before the architect's detailed assignment.

At the time this historical validation report was prepared, preserve the source and bounded diagnostic evidence for final review on the existing draft branch; CP2 acceptance was still pending. That earlier status is superseded by the conditional engineering acceptance above. Do not merge into `main`, change accepted dependency baselines, or begin 2a.3 before the architect's detailed assignment and CF1 gate.
