# Aetherion A2.1.2.2a.2 — Identity and Resource Contracts

**Status: CP2 implementation candidate; review pending.** New 2a.2 execution identity schema v1 is a draft finalized for this candidate, not an accepted identity contract. Accepted A2.1.2.2a.1 preflight schemas/vectors, accepted 1b/1c/1d and A1 identities, and rolling-126 behavior remain unchanged.

## Identity families and semantics

`WindowSensitivityExecutionIdentity` defines four identity purposes:

| Identity | Schema | Binds |
|---|---|---|
| Execution policy | `aetherion.a2.window-sensitivity-execution-policy.v1` | Specification/preflight identity, numeric settings, accepted dependency evidence, every effective execution resource field and the sequential execution order identifier |
| Numerical result | `aetherion.a2.window-sensitivity-numerical-result.v1` | Specification/preflight/dependency identity; per-cell transformations, metric series/scalars/diagnostics; realized support and population evidence; C01/C02/C03 values, support predicates, operands and provenance; all aggregate content and origin associations |
| Result content | `aetherion.a2.window-sensitivity-result-content.v1` | Numerical result identity, lifecycle, candidate support/population/cell states, aggregate outcome/diagnostics, failure codes and operation attempt/outcome/reservation evidence |
| Realized support | `aetherion.a2.window-realized-support.v1` | Expected support identity, realized support state/reason and ordered authoritative keys, operands, local coordinates and evaluated values |

Encoder inputs use the established typed, length-prefixed canonical format, explicit nulls, invariant numeric/date serialization and streaming SHA-256. Identity work checks cancellation and has a bounded logical encoding-buffer ceiling. Identities exclude machine-specific paths and elapsed time. The execution policy binds all approved resource ceilings, including the CP2 C01 RMS increase and the C01 peak scratch limits; changing a bound changes the execution-policy identity. The unaccepted draft v1 is not represented as a new accepted preflight schema.

Mutation-sensitivity checks must show that changing any identity-bound resource, status, operation outcome/reservation, support/population membership, numerical result, aggregate denominator, or lifecycle changes the appropriate identity. A failure result and successful result with equal numerical payloads are not identity-equivalent.

## Independent identity evidence

The accepted A2.1.2.2a.1 independent reference encoder and its 43 frozen vectors are retained unchanged. `scripts/a2_1_2_2a_2_identity_reference.py` is a standard-library Python canonical-encoding reference for empty and populated result-content vectors. The populated fixture binds an attempted aggregate operation with explicit adapter invocation, TensorSpace reservation and nullable observed-attempt evidence; it does not depend on production encoder output.

**CP2 identity gate remains open:** the attempted empty execution-policy and empty numerical-result encoders did not match the production-generated identities. For the deterministic empty-schedule fixture, production returned execution-policy `aetherion.a2.window-sensitivity-execution-policy.v1:db382426256590217d7cd3a2ebd810fc94f3097523906bbcc1535b2fc454ea83` and empty candidate/aggregate numerical-result `aetherion.a2.window-sensitivity-numerical-result.v1:1e79375bf5c0a20074243efe0ff93c055b2c094b12b78cbbc8ad273ea4d96775`; the independent reference inputs currently produce different digests. Those unverified vectors were removed rather than weakening checks or asserting production-derived answers as independent. Consequently CP2's required independent execution-policy, numerical-result, and realized-support known-answer verification is not complete and this candidate must not be accepted. Full field-level L01–L15 study verification remains an explicit A2.1.2.2a.3 requirement; do not claim the 43 preflight vectors prove execution identities.

## Preflight resource compatibility (N1–N3)

The accepted preflight resource-policy schema, defaults, identity and admission behavior are unchanged. The accepted combined work/evidence rule remains:

`RetainedExpectedSupportOperandOccurrences + CumulativeTemporarySupportIndexConstructionOccurrences <= 12,609,536`

This is not a pure retained-evidence cap. CP2 reports the three distinct measurements: retained expected-support operand occurrences, cumulative temporary support-index construction occurrences, and peak simultaneously retained temporary support-index entries. The peak metric describes logical simultaneous scratch and does not authorize extra cumulative work. For fully eligible origins ending at N=600, formula tests establish 12,491,202 combined occurrences for 93 origins and 12,620,628 for 94; the latter is over the unchanged cap. These are maximal-history examples, not a universal maximum candidate count.

N2's diagnostic-code enumeration bounds both unique retained values and consumed input elements. A repeated-code enumerable test verifies rejection after 65 consumed inputs. N3 preserves the existing Python encoder and 43 vectors; the complete study-level independent validation remains deferred to 2a.3.

## Corrected structural formulas (F1–F5)

### F1 — Principal-series values

The fixed-window output lengths at N=600 are W01=996, W02=2,004, W03=4,020 and W04=9,560. The complete per-origin matrix formula is `7,020 + 16*N - 40`, yielding 16,580 at N=600. The structural total at 256 candidates is 4,244,480. The exact variable output lengths, including the W04 SMA omitted prefixes, are used by execution estimates and verified against transformation output; this is a structural ceiling, not a guarantee every effective policy can admit 256 candidates.

### F2 — C02 metric evidence

C02 contains 12 groups per candidate, 14 metric records per group, 168 metric records per candidate and 43,008 records at 256 candidates. Reference, alternate and signed-difference values contribute up to 129,024 scalar-value occurrences. Actual retention counts sum realized records and scalar values.

### F3 — C03 primary operands

Primary support selection is derived from the full all-16 ordered intersection. A primary point retains exactly the designated alternate/reference pair operands and a shared immutable all-16 support identity/evidence reference; it does not copy all 16 operands into each point. Primary point count is `12 * (63 + 63 + 62 + 61) * 256 = 764,928`. Pair operand occurrences are `12 * 2 * (63 + 63 + 2*62 + 3*61) * 256 = 2,660,352`. Tests verify each domain, pair configuration indices, ordered stencil widths and all-16 provenance.

### F4 — C01 point inventory

The per-candidate upper formula is `9*N + 3,936`, giving 9,336 at N=600. Its naive 256-origin product is 2,390,016, above the existing 2,383,872 effective cap. The schedule-aware bound for 256 candidates is 2,096,256 because rolling-window eligibility and overlap constrain which maximum-length supports can coincide. Keep the 2,383,872 effective limit as the additional conservative guard; do not silently raise it. Runtime uses actual validated support domains and candidate schedule evidence.

### F5 — Comparison records

The 48 groups per candidate (12 C01, 12 C02, 24 C03 role-specific) are an implementation grouping, not the complete evidence inventory. C03 adds 96 domain summaries per candidate. Metric records, point records, operand occurrences, scalar values, population associations and source-mapping references are accounted separately. Refer to the comparison-and-aggregation document for the detailed table.

## Approved execution resource policy

The effective hard ceilings are bounded below. Constructor-supplied policy may lower the configurable dimensions; fixed evidence/scratch maxima remain hard ceilings. Arithmetic for estimates and retained counts is checked wide arithmetic, and each required operation reserves capacity before invocation.

| Resource dimension | Ceiling | Resource meaning |
|---|---:|---|
| Configuration attempts | 4,096 | Cumulative execution attempts |
| Adapter invocations | 50,768 | Cumulative calls, including the approved additional C01 RMS allowance |
| TensorSpace reservations | 71,248 | Cumulative conservative reserved operations; actual observed count is separately nullable |
| C01 matched RMS calls | 3,840 | 3,072 identity plus up to 768 alternate RMS operations |
| Principal series values | 4,244,480 | Cumulative principal series output inventory |
| Fitting snapshot / warm-up decimal values | 266,496 / 5,376 | Retained input values |
| Reconstructed preparation entries | 1,071,360 | Cumulative revalidation/reconstruction work |
| Retained original-series values | 1,071,360 | Retained original decimal values |
| Comparison groups / combined point cap | 12,288 / 5,000,000 | Retained comparison evidence |
| C01 matched points | 2,383,872 | Retained C01 support points |
| C03 supplementary / primary points | 1,281,024 / 764,928 | Retained C03 points by role |
| C03 primary pair operands | 2,660,352 | Retained designated pair operands only |
| Aggregates / aggregate-origin slots | 1,872 / 479,232 | Retained aggregate rows and candidate associations |
| Realized support records / points / operand occurrences | 22,528 / 3,734,784 / 12,609,536 | Retained support inventory |
| Source-mapping references | 173,523,200 | Retained provenance occurrences |
| Metric / comparison-metric records | 147,280 / 79,872 | Retained metric evidence |
| C02 metric records / scalar values | 43,008 / 129,024 | Retained C02 evidence |
| All scalar values / C03 operand occurrences | 708,080 / 7,127,040 | Retained numerical evidence |
| C03 primary/supplementary means | 12,288 / 12,288 | Cumulative T5 scalar-statistics operations |
| Local transformation-context identities | 7,127,040 | Cumulative identity calculations |
| C01 RMS scratch selected values / peak entries | 2,383,872 / 1,196 | Cumulative inputs and peak simultaneous two-array entries |
| Peak temporary support index | 12,375 entries | Peak logical scratch; existing combined preflight work cap remains controlling |
| Peak direction / C03 mean / aggregate scratch | 1,209 / 126 / 512 entries | Peak logical scratch |
| Identity encoding buffer | 4,096 bytes | Peak logical encoder scratch |
| Diagnostic / warning references | 100,000 / 1,000,000 | Retained nested references across all owners |

These are logical limits, not process-memory or elapsed-time guarantees. They include ceilings for retained original series, realized support and operands, source mappings, metric/value evidence, C01 scratch, C02 differences, C03 means, context-identity passes, nested diagnostics/warnings, and identity-generation buffers. Candidate-specific limits and exact preflight arithmetic can lower achievable cardinality.

## Review and deferred work

CP1 dependency recovery is approved and preserved; the verifier uses accepted T5 package and assembly hashes without bypasses or new approvals. The C01 matched-RMS resource increase is approved: 3,840 RMS operations, 50,768 adapter calls and 71,248 reservations. No accepted preflight resource identity changes. CP2 remains pending architectural review. Do not start A2.1.2.2a.3; its independent full study-level oracle, complete L01–L15 production/reference exercise and scientific study remain deferred.
