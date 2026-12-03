# Aetherion A2.1.2.2a.2 — Identity and Resource Contracts

**Status: CP2 engineering acceptance and its mandatory CF1 condition are satisfied; CF1 R3.1 is architecturally accepted and closed.** The 2a.2 execution identity schemas were subject to correction through populated independent validation; R3 corrected the fitting-support canonical JSON delimiter without changing its v1 schema or scientific definition. Accepted A2.1.2.2a.1 preflight schemas/vectors, accepted 1b/1c/1d and A1 identities, and rolling-126 behavior remain unchanged.

| State | Scope |
|---|---|
| Implemented and tested | Typed canonical encoding, execution-policy and numerical-result identities, realized-support/population identities, execution ordering, and result-content operation evidence. |
| Independently verified | Primitive contract; corrected raw semantic fixture; execution-policy identity; empty numerical-result identity; four realized-support state vectors; realized-population identity; accepted 43 preflight vectors. |
| Accepted engineering checkpoint | CP2 controlled numerical execution; its mandatory CF1 carry-forward condition is satisfied. |
| Architecturally accepted and closed | CF1 R3.1: independent populated scientific execution identity verification across seven bounded synthetic fixtures. This does not accept L01–L15 study results. |

## Identity families and semantics

`WindowSensitivityExecutionIdentity` defines five identity purposes:

| Identity | Schema | Binds |
|---|---|---|
| Execution policy | `aetherion.a2.window-sensitivity-execution-policy.v1` | Specification/preflight identity, numeric settings, accepted dependency evidence, every effective execution resource field and the sequential execution order identifier |
| Numerical result | `aetherion.a2.window-sensitivity-numerical-result.v1` | Semantic numeric settings and dependency evidence; per-cell successful transformations, metric series/scalars and semantic algorithm descriptors; realized support; C01/C02/C03 values, support predicates, operands and provenance; all aggregate content and origin associations |
| Result content | `aetherion.a2.window-sensitivity-result-content.v1` | Numerical result identity, lifecycle, candidate support/population/cell states, aggregate outcome/diagnostics, failure codes and operation attempt/outcome/reservation evidence |
| Realized support | `aetherion.a2.window-realized-support.v1` | Expected support identity, realized support state/reason and ordered authoritative keys, operands, local coordinates and evaluated values |
| Realized population | `aetherion.a2.window-sensitivity-realized-population.v1` | Expected population identity, population key, expected eligibility, realized execution state and realized-member boolean |

Encoder inputs use the established typed, length-prefixed canonical format, explicit nulls, invariant numeric/date serialization and streaming SHA-256. Identity work checks cancellation and has a bounded logical encoding-buffer ceiling. Identities exclude machine-specific paths and elapsed time. The execution policy binds all approved resource ceilings, including the CP2 C01 RMS increase and the C01 peak scratch limits; changing a bound changes the execution-policy identity. The unaccepted draft v1 is not represented as a new accepted preflight schema.

The numerical-result identity binds semantic numerical settings (seed, tolerances and missing/infinite policies), dependency evidence, transformations, metric results, realized support, comparisons and aggregates. It deliberately does not hash the opaque specification/preflight identities, maximum work/memory/wall-clock budgets, per-operation estimates, error messages, or cell lifecycle failures. Candidate support/provenance and outputs are encoded from their semantic evidence. Operational budgets are bound by execution-policy identity; lifecycle, failure, operation, and diagnostic detail are bound by result-content identity. Effective comparison contexts retain semantic settings in numerical identity and append their budgets only in result-content identity. Algorithm descriptor/version/options remain numerical semantics; estimate/error/warning fields remain content evidence.

**CF1 R1 schema correction (draft v1, not a new accepted schema; status at the R1 checkpoint):** populated validation found that `CalculateLocalTransformationContextIdentity()` incorrectly appended MaximumWorkUnits, MaximumMemoryMegabytes, MaximumWallClockTime.HasValue, and MaximumWallClockTime.Value.Ticks. Those four operational fields are removed from the local transformation-context v1 payload. All scientifically relevant context, including transformation configuration/options, dependency provenance, exact ordered binary64 input bits, seed, absolute/relative tolerances, and missing/infinite policies, remains bound. C03 local-context identities remain in the numerical-result identity. Consequently, corrected local-context and dependent numerical-result digests can differ from historical pre-correction observations; execution-policy and result-content retain the corresponding operational-budget evidence. The old observations are preserved in the CF1 evidence report. This correction was authorized for R1 and was awaiting review at that historical checkpoint; the later R3.1 acceptance is recorded below. It does not revise accepted 2a.1 or earlier schemas.

R1 and R2 status paragraphs below are historical. R3 resolved the fitting-support mismatch with the authorized metadata-object terminator, verified fitting and warm-up identities, independently generated expected-support membership, and reconstructed complete preflight, numerical-result, and result-content identities. The downstream changes and unaffected identity families are detailed in the R3 impact table at the end of this contract. The R3 checkpoint reported seven fixture verifiers and required regression/dependency checks passing; its pending-review status was superseded by R3.1 acceptance recorded at the end of this contract.

Each population execution computes a separate versioned realized-population identity from its validated expected population identity, fixed population key, expected eligibility, execution state, and `RealizedMember` (`Succeeded` only). `WindowSensitivityExecutionResult` result-content identity embeds that identity as well as the explicit state fields. No membership rule was changed: the existing fixed-key selector still determines which cells must succeed.

The R1 positive regression changes maximum work, memory, and wall-clock budgets independently. Each change alters specification, preflight, and execution-policy identities while preserving local context identities, support/population membership, complete scientific outputs, and numerical-result identity; result-content changes because it binds execution evidence. Changing the seed or exact input bits still changes local context identities. R3's complete independent semantic corruption inventory and identity mutation results are recorded in the evidence report.

### CF1 R2 fitting-support defect — historical diagnosis (superseded by R3)

The F02 W01 production canonical payload is 14,907 bytes; its independently reconstructed semantic payload is 14,908 bytes. At zero-based UTF-8 byte 1230 production emits `,` where the reference requires `}` to close `metadata` after `metadata.fittingStart` and before `fitting`. Inserting this single brace yields complete byte equality. The observed production and independent-reference digests are respectively `e1715bcbf87f8a203e95acda81f162fffb440fc5e3be33d797148119b652fede` and `9a6fe407447d471ea51b24f05b2f38d23dc62b40643271b2d2ef0c1ea67b9348`; production hashes malformed JSON. The bounded `.raw` and `.json` diagnostic payloads are preserved in `docs/evidence/diagnostics/`. R2 stopped here as required; R3 subsequently applied the authorized correction and completed the remaining identity gates. See the [CF1 evidence report](evidence/A2_1_2_2A_3_0_CF1_EVIDENCE.md).

## Independent identity evidence

The accepted A2.1.2.2a.1 independent reference encoder and its 43 frozen vectors are retained unchanged. `scripts/a2_1_2_2a_2_identity_reference.py` is a standard-library reference for primitive encoding, empty policy/numerical identities, a realized-population identity, and both existing result-content vectors. The operation-evidence-populated result-content vector remains a focused test with zero candidates/aggregates; it is not represented as a populated scientific execution. Frozen semantic inputs are in `scripts/a2_1_2_2a_2_identity_diagnostic_inputs.json`, not as production canonical payloads.

### Resolved diagnostic mismatch and trace evidence

The original production digests were not evidence of an encoder defect. The earlier Python input for `preflightIdentity` contained an accidental extra `da1` sequence: the production/reference semantic value is 109 UTF-8 bytes, while the erroneous input was 112 bytes. The field begins at byte offset 174; the first differing byte is the Int32 payload-length byte at absolute offset 175. Correcting that raw fixture value made the reference reproduce the originally observed identities. The earlier execution-policy string was `sequential-window-major-candidate-major-v1`, which did not describe the actual loop. The workflow is candidate-major, then configuration index (window-major, transformation-major); the corrected identifier is `sequential-candidate-major-window-major-transformation-major-v1`.

Bounded production and independent traces matched exactly by field path, declared type, discriminator, offset, payload length, encoded record bytes and canonical semantic value:

| Family/fixture | Fields | Encoded bytes | Independent known answer |
|---|---:|---:|---|
| Execution policy, corrected order | 69 | 1,839 | `aetherion.a2.window-sensitivity-execution-policy.v1:8b9598f0c551ef09671c2ae32b2e332fae9c1919681ce21faf0e5f1e1643d5f3` |
| Empty semantic numerical result | 24 | 1,037 | `aetherion.a2.window-sensitivity-numerical-result.v1:9a2d9ca09b64fadc78a66a2ba4e7a2fad47b053ae744d3e8aa5b188565b7b741` |
| Canonical primitive fixture | 16 | — | `aetherion.test.canonical-primitives.v1:5dee94b2d3a4934c31da23fc2cb4b9e5c7c1a2626dae24eca1f92798815bb594` |
| Realized population (synthetic semantic fixture) | 6 | — | `aetherion.a2.window-sensitivity-realized-population.v1:b72bf9e954b8876d71a3fb70343d3d1ee607a4b0560c95fee7712661dcec187e` |
| Realized support — available | 14 | 263 | `aetherion.a2.window-realized-support.v1:99055d89a8536407af4d1f5ea0f66fce3d74555789a6967534190367c0d9afef` |
| Realized support — defined empty | 5 | 174 | `aetherion.a2.window-realized-support.v1:80e79763f95f5b723ae116f6bebedaeef2374de2237a57e027d8d3841ba7cd8b` |
| Realized support — unavailable expected | 5 | 207 | `aetherion.a2.window-realized-support.v1:154cdf4c6096326172f8dbaaf26a276426158a000658a0889864b3efced09b3f` |
| Realized support — unavailable configuration failure | 5 | 213 | `aetherion.a2.window-realized-support.v1:263758ff696f0baa37f07770179d4a8f8066fb53d7aafeca11597807d1bbb365` |

The policy trace contains all 16 dependency fields in declared order: every field is `System.String` except `BuildTimeSourceWorkingTreeClean` (`System.Boolean`); process and OS architecture are strings. The exact declared types/nullability for the policy fixture, including `MaximumWorkUnits`, memory/time values, and every resource count, are frozen in the typed semantic JSON input. The empty numerical inventory is schema, seed (`Nullable<Int32>`), tolerances (`Double`), missing/infinite policy strings, the same 16 dependency fields, candidate count (`Int32`), and aggregate count (`Int32`). The 43 accepted preflight vectors and the two result-content vectors are unchanged.

Primitive checks cover Null versus empty string/zero, nullable Int32 and Double, Int32 versus Int64, Boolean versus integer, Enum versus integer, strict UTF-8/non-ASCII and invalid-surrogate rejection, DateOnly min/max, normalized positive/negative zero, and nonfinite binary64 rejection. Local transformation-context identity remains the deliberate exception: it appends exact input `DoubleToInt64Bits` as Int64 and does not normalize input bits.

All four realized-support traces match the independent typed encoder field-for-field, including expected-support identities, ordered operand/configuration indexes, local indexes and evaluated values. The empty/policy/population/support and primitive vectors do not constitute a complete populated scientific execution reference spanning candidates, transformed levels, residuals, differences, comparisons, all aggregates and operation evidence. The architect conditionally accepts CP2 engineering and transfers this outstanding verification as CF1 to the first mandatory gate of A2.1.2.2a.3. CF1 must pass before the complete L01–L15 study; this sequencing decision does not waive scientific validation. Do not claim focused vectors or 43 preflight vectors prove a populated execution.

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

Historical CP2 carry-forward contract (before CF1 acceptance): CP1 dependency recovery is approved and preserved; the verifier uses accepted T5 package and assembly hashes without bypasses or new approvals. The C01 matched-RMS resource increase is approved: 3,840 RMS operations, 50,768 adapter calls and 71,248 reservations. No accepted preflight resource identity changes. CP2 was conditionally accepted as an engineering checkpoint. CF1 was required to begin 2a.3 with a bounded semantic evidence exporter and independent reference for populated candidate/configuration evidence, preparation identities, transformed/residual/difference series, metrics, expected/realized supports and populations, C01/C02/C03 comparisons, complete aggregates, operation attempts/outcomes, numerical-result identity, result-content identity, and populated successful-result budget invariance; it had to pass before L01–L15 execution. The architect's detailed assignment and subsequent R3.1 acceptance now satisfy this historical gate.

## CF1 R3 fitting-support correction and identity impact

The R2 diagnosis above is historical. R3 authorized and implemented only the missing metadata-object close in `WindowSensitivityIdentity.CalculateFittingSupportIdentity()` before the root-level `fitting` array. The fitting-support schema remains `aetherion.a2.window-fitting-support.v1`: the corrected payload follows the documented valid canonical JSON contract; no scientific definition, field inventory, package hash, resource ceiling, or rolling-126 behavior changed.

The F02 W01 canonical payload is 14,908 UTF-8 bytes in both production and independent reference; they match byte-for-byte and hash to `9a6fe407447d471ea51b24f05b2f38d23dc62b40643271b2d2ef0c1ea67b9348`. The old malformed production payload (14,907 bytes, divergence at byte 1230) and old digest `e1715bcbf87f8a203e95acda81f162fffb440fc5e3be33d797148119b652fede` remain historical evidence. No repository release tag, persisted cache/database artifact, or in-repository external consumer of the malformed digest was found. The public v1 API/schema describes canonical JSON; no release or compatibility obligation for malformed bytes was found, so no v2 or legacy encoder is introduced. External consumers outside the repository cannot be exhaustively inventoried.

| Identity family (F02 representative) | Fitting-support dependency | Canonical identity bytes / digest impact | Historical observed | Corrected independent reference = production |
|---|---|---|---|---|
| Specification | None | Unchanged | `1e2c85f37fb6b617fc20ec6b289dfd571147653f2a33f4fc3a29b8f66d01f5a7` | Same |
| Fitting support | Direct semantic snapshot | Corrected valid JSON delimiter | `e1715bcbf87f8a203e95acda81f162fffb440fc5e3be33d797148119b652fede` | `9a6fe407447d471ea51b24f05b2f38d23dc62b40643271b2d2ef0c1ea67b9348` |
| Warm-up support | Nested fitting-support identity | Changed because the nested identity changed | `6383bf7fc61c5704b0339af37c29d95497c8eae82375e744ca3f2b886c0029ac` | `0237b033ab910c533bee11fc5a1cd79a9d2309403c313d652aeeabbb56bfd49d` |
| Expected support | Source mappings, operands, domain and configuration roles; no fitting digest | Unchanged | `01d6e2d2fa2c39c71d152b098dbdf466edcf198b078dd4a1958b528301da7259` | Same |
| Expected population | Specification/schedule/population eligibility; no fitting digest | Unchanged | `d10f5a8be87fd2c733ddcb37164748471ea03d40c3b7d7c471c27658459c26eb` | Same |
| Preflight | Direct fitting and warm-up references | Changed transitively | `bd7c2e6849036987434b6cdf4a2ee79d6fbec3b16298a249ffda749727592850` | `b3848a23957e9c01efe241300accc1bd927ec28efccc1bccc2f8572e817cc687` |
| Execution policy | Nested preflight identity | Changed transitively | `c3029113ac1f716f1cf3f56aae1177b082f3bc9d6d8683d28a468ee7562636ef` | `1438da7c4f2821a762c0d3e4fac8aa050b66590fdb4cae170c6ce684c2460c0f` |
| Local transformation context | Exact transformation inputs/settings and dependency; no fitting digest | Unchanged | `61704961196be43727d6e21f2a6b1a8939be3c024fb1708898618cd7254931a9` | Same |
| Realized support | Expected-support identity and realized operands; no fitting digest | Unchanged | `d249884f9ee6fd95208f4296097f55234fc7ab02be434560bebabb8834040477` | Same |
| Realized population | Expected-population identity and realized state; no fitting digest | Unchanged | `998adcabb31aa808a9fd7aa02bc9fbaea90d9d0d27902d05bcd6bc72681a7c04` | Same |
| Numerical result | Direct fitting/warm-up identities in populated cells | Changed transitively; exact numeric operands and mappings are unchanged | `3a0ded40d22a06cb9d5ccf806324e2707011642fadd9f8903e896e9867701f06` | `6dc720d338a04af45cc3f40b329e3ccf86a243624c4feacf50fad00f5df87913` |
| Result content | Nested numerical-result identity | Changed transitively | `002020bb097d2d8e7352481c858d5e687ea506528b74241309fdc8053ca28a4c` | `e740cf85033379454ea30b2e5ca1e01c8c1c430a7bf9bc1dca51e2b4e686a632` |

All independently reconstructed corrected values match production. Numerical semantics, mappings, support/population membership, comparisons, and aggregates remain equal for otherwise identical executions. The 43 accepted preflight vectors and CP2 vectors remain unchanged. The seven-fixture CF1 verifier, R3/R3.1 corruption tests, operational-budget invariance regression, accepted T5 verifier, and 667-test Release suite passed; see the linked CF1 evidence. R3.1 acceptance closes the mandatory CP2 CF1 condition. R3's regression and dependency results are historical; they were not rerun for the R3.1 verifier-only changes.

CF1 acceptance is limited to bounded synthetic evidence: seven fixtures, all required populated identity families, 513 candidate-population associations, 13,104 experiment-wide aggregate records, 16,848 aggregate origin-operand associations, and 42 passing corruption checks. The lifecycle reference covers completed fixtures, including recoverable configuration failures; it does not claim exhaustive coverage of every scientific input. External consumers outside this repository remain unbounded. F03 occupies 125,427,898 expanded bytes under the existing 128 MiB limit; long-history validation requires bounded segmented evidence and incremental independent verification. No L01–L15 scientific results or predictive performance claim are accepted. Historical malformed payloads and prior observed identities remain preserved.
