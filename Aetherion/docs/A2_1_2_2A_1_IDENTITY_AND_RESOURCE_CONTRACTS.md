# Aetherion A2.1.2.2a.1 — Identity and Resource Contracts

**Status: A2.1.2.2a.1 R1 architecturally accepted at `b650a900caacebecbe0cef2b5e3461a4aa61759c`.** This companion records the implemented preflight identities and retention model. It does not define numerical-result, result-content, run, artifact, or realized-execution identities; those belong to 2a.2 or later.

## Canonical identity families

`WindowSensitivityIdentity` owns new versioned schema families:

| Purpose | Schema |
|---|---|
| Window/transformation combined configuration | `aetherion.a2.window-sensitivity-configuration.v1` |
| Resolved experiment specification | `aetherion.a2.window-sensitivity-specification.v1` |
| Fitting support snapshot | `aetherion.a2.window-fitting-support.v1` |
| External warm-up support | `aetherion.a2.window-warmup-support.v1` |
| Expected comparison support | `aetherion.a2.window-common-support.v1` |
| Expected population membership | `aetherion.a2.window-sensitivity-population.v1` |
| Completed preflight evidence | `aetherion.a2.window-sensitivity-preflight.v1` |

Combined configuration identity binds matrix schema/order, window identifier/policy/requested count, transformation identifier, and existing transformation configuration identity. Therefore W01-E03 and W03-E03 differ in combined identity, while the existing effective SMA-3 signal identity remains unchanged across W policies. Fitting identity binds the complete support/source metadata and prospective targets; warm-up identity binds the fitting identity plus the exact ordered external context. Expanding omission is bound as a separate output contract, not mislabeled as external warm-up.

The resolved specification binds verified import/fingerprint/checksum, source/instrument/price basis and adjustment/availability evidence, calendar/version/closures, admission/gap/cutoff rules, inclusive requested range and source-history boundary, stride/terminal policy, resolved candidate order, fixed 16-cell matrix and W04 minimum, metric/comparison/population/support inventories, numeric semantic context, accepted T5 dependency baseline, deterministic order, and effective resource limits. The schedule is resolved by the application against the existing calendar before the resolved identity is finalized. Store paths, run IDs, execution timestamps, cancellation tokens, and diagnostics/presentation text are excluded.

Canonical encoding uses fixed property insertion order and compact UTF-8 JSON, explicit `null`, invariant ISO dates/UTC timestamps, invariant integer and finite binary64 round-trip numeric spellings, decimal source values in normalized decimal form, deterministic array order, and lowercase SHA-256 digests prefixed by schema identifiers. Configuration and support collections are emitted in frozen order; dictionary enumeration does not define identity order. Semantic numeric context is separate from the operation budget, while the execution-policy identity includes bounded operation settings and diagnostic/warning caps. The existing rolling-126 specification, fitting identities, runner, public behavior, and vectors remain unchanged.

## Reference vectors

The expected values below were independently calculated with Python's standard-library `json` and `hashlib`, not by invoking the production encoder to create expected values. The full sixteen combined configuration identities and resolved-specification/support vectors are asserted in `WindowSensitivitySpecificationTests`.

| Vector | Identity |
|---|---|
| W01-E01 | `aetherion.a2.window-sensitivity-configuration.v1:9c1d04d1884137f1023c72f27c1f3e811e96c86f99626399c53986e1003a0338` |
| W03-E03 | `aetherion.a2.window-sensitivity-configuration.v1:45fc1eb6ec6a8272beccf70cec3539054d8d7e2ea8fd98e7df92da404ada1f54` |
| Resolved request fixture | `aetherion.a2.window-sensitivity-specification.v1:0f8e68a91e99466cafc9c3cd09c0c4f1d46b8a8aedf8fe8145acbe59da88db67` |
| Matrix population fixture | `aetherion.a2.window-sensitivity-population.v1:f8f15ab0775d16ac634993a0d3e740344390b76762cc3ed20328c03e39c68005` |
| Completed preflight fixture | `aetherion.a2.window-sensitivity-preflight.v1:cb3ee7bb6cb04f6d06525c02093707635791f1cec63b258b870d4233e4150b58` |
| C01 level, defined-empty | `aetherion.a2.window-common-support.v1:e8cad00f8f6249c2607f78ad36c3ea395c0329ca29bc0a6132be479a92fe0677` |
| C01 level, unavailable | `aetherion.a2.window-common-support.v1:0e6fe3c598677646d1ae047a2016be15bf9aa31bcb3c2269de1e557608348b21` |

`scripts/a2_1_2_2a_1_reference.py` is a standard-library-only reference encoder with frozen known answers and deterministic compact fixtures; run `python scripts/a2_1_2_2a_1_reference.py --self-check`. Its 43 frozen identity values cover all 16 configurations, resolved and terminal-omitted specification, matrix population, four distinct fitting supports, exact warm-up, expanding omitted-prefix support, populated C01, populated pair-specific C03, all four populated all-16 domains, defined-empty/unavailable support, completed preflight, and strict-delayed/compressed-gap variants. The resolved fixture payload was compared field-for-field with the production canonical payload. Additional sensitivity checks cover mapping/source/cutoff, membership, resource, and schedule changes; operational paths and execution time are excluded.

The reference encoder initially omitted the W02 reference component from C02 population keys and emitted zero expanding-omitted-prefix metadata for rolling cells. The fixture inputs were corrected to match the fixed contract. Its resolved specification vector changed from `88c8f58f3ed99a05b041656c599f209f8f1039fb94cd1eef7f46df728f4cf3b6` to `0f8e68a91e99466cafc9c3cd09c0c4f1d46b8a8aedf8fe8145acbe59da88db67`; its terminal-omitted, population, and completed-preflight vectors were updated accordingly. Separately, the production resolved-specification vector changed from `d70cc010a3508019eee8953b82b5b5fe08cd24ae8e7a446c5af1d1b8ffaee4f1` to `0f8e68a91e99466cafc9c3cd09c0c4f1d46b8a8aedf8fe8145acbe59da88db67` when the canonical resource field was renamed from `maximumExpectedSupportKeyEntries` to `maximumExpectedSupportOperandOccurrences`. Neither change affects accepted 1b/1c/1d vectors or the rolling-126 runner.

## Expected and actual retained preflight evidence

Structural maxima and effective request policy are separate. Requests may lower any effective limit but cannot exceed accepted structural maxima. Expected retention is a checked upper-bound inventory derived from candidate count and policy; actual retention is counted as the workflow retains evidence. Temporary preparation entries are counted separately from shared retained fitting snapshots. Decimal imported/fitting values remain decimal occurrences; they are not reported as binary64 values.

| Preflight inventory at structural maxima | Bound | Meaning |
|---|---:|---|
| Candidate origins | 256 | Resolved scheduled candidates; no available-origin substitution |
| Configuration records | 4,096 | 16 per candidate |
| Window fitting snapshot objects | 1,024 | At most four per candidate; shared within W only |
| Shared fitting snapshot objects | 1,024 | `256×4`; one object per eligible window/origin |
| Fitting decimal-value entries | 266,496 | `256×(63+126+252+600)` |
| Fitting source-mapping references | 266,496 | One mapping reference per fitting value |
| Warm-up decimal-value entries | 5,376 | `256×(0+1+2+4)×3`; no W04 external warm-up |
| Warm-up source-mapping references | 5,376 | One mapping reference per warm-up value |
| Snapshot references from cell records | 4,096 | `256×16`; eligible cells only retain the shared per-window snapshot |
| Prospective target mapping references | 5,120 | `256×20`; five targets per snapshot |
| Unique origin/population membership records | 14,592 | `256×57`, with one shared complete-16 key |
| Expected support state records | 22,528 | `256×88` C01/C03/all-16 records |
| Expected support point objects | 12,609,536 | Conservative checked bound; same operand-derived upper bound, not a byte or exact-point claim |
| Expected support key references | 12,609,536 | Conservative checked bound for per-point authoritative-key references; not unique string allocations |
| Expected support operand occurrences | 12,609,536 | Hard structural limit; each occurrence retains one operand object plus source-mapping and configuration-index references |
| Expected support source-mapping references | 12,609,536 | One source mapping reference per operand occurrence |
| Expected support configuration-index references | 12,609,536 | One configuration-index reference per operand occurrence |
| Temporary preparation mapping/value occurrences | 1,071,360 | `256×(4×(63+126+252+600)+21)`; separately counts decimal values and source-mapping references, not bytes |
| Cumulative temporary support-index operand construction occurrences | 12,609,536 | Structural upper bound for input work; actual construction count is separately measured and shares the existing combined effective cap with retained expected-support operand occurrences |
| Diagnostic-reference occurrences | 100,000 | Effective experiment-wide default/structural maximum |
| Warning-reference occurrences | 1,000,000 | Effective experiment-wide default/structural maximum; warning refs also contribute to diagnostic refs |

Expected count fields describe bounded preflight evidence inventories, not allocated bytes. The implementation uses one fitting snapshot per eligible window/origin, per-cell warm-up objects, fixed candidate/cell/population/support records, ordered support key/operand references, and bounded code arrays. Temporary independently prepared fitting arrays are released after reconciliation; eligible cells retain references to the shared snapshot rather than a second fitting array. Snapshot and support identity generation may use temporary serialization buffers, which are not claimed as retained-object counts or total-process memory. The preflight policy field `MaximumExpectedSupportOperandOccurrences` and its v1 identity meaning are unchanged: the workflow checks cumulative temporary index construction and retained expected-support operands together against this one cap. It therefore is not a pure retention cap, a temporary-construction-only cap, or a peak-live-scratch cap. Peak simultaneously live index entries are not separately measured by this preflight implementation. At the maximum structural support inventory, temporary construction and retained support can each approach their independent structural bound, so 256 candidate origins are not guaranteed feasible under the default combined cap. This correction does not raise an effective limit or reinterpret an existing identity.

C02 retains independent per-cell full-window support and lengths; it does not allocate matched/intersection keys. C03 pair support and all-16 primary support are distinct roles. Shared all-16 evidence is referenced where exact evidence matches; primary and supplementary C03 summaries cannot substitute one support role for the other. The 1,872 future aggregate-row inventory remains a later-stage design target and is not materialized here.

Checked arithmetic guards products, sums, and cumulative increments; overflow at the workflow boundary is an explicit `ResourceLimit`, while cancellation propagates unchanged. Structural checks precede candidate/cell materialization where possible. Cumulative fitting, warm-up, temporary preparation, support point/key/operand, diagnostic, warning, population, and state limits fail without publishing candidate records or a successful identity. Actual retention counts are reconstructed from retained evidence and reconciled exactly by completed-result construction. Diagnostic code lists keep bounded per-owner rules and truncation flags; experiment-wide caps do not silently discard scientific evidence. These limits are operational retention caps only: they are not wall-clock, process-memory, or total-allocation guarantees.

For 2a.2, the new execution-policy schema must separately inventory cumulative validation/reconstruction and support-index work, retained realized support references, peak logical temporary-index entries, and comparison/numerical scratch entries. It must also include identity-generation passes and buffers. These execution-stage dimensions are additional policy fields; they do not alter the accepted preflight specification identity or the meaning/default of its v1 combined cap.

## C03 selection contract for later execution

Every C03 pair retains two distinct expected support identities: its pair-specific common support and the corresponding all-16 domain support. For a primary C03 row, the eligible/realized origin membership comes from `P-MATRIX16-REALIZED`; the support selection is `ALL16-{domain}`, and only the designated same-transformation pair operands are selected from that key inventory. For a supplementary C03 row, membership comes from its pair-specific `P-C03-{leftWindow}-W02-{transform}` key and the support selection is `C03-{leftWindow}-W02-{transform}-{domain}`. These two roles have separate aggregate keys even when one support's keys are a subset of the other. The 2a.1 contract performs no pointwise subtraction or per-origin mean; 2a.2 must implement this mapping and reconcile operation/retained-value counts before acceptance.

C01 must compute roughness from actual matched first-difference populations; full-series RMS reuse is permitted only with exact support and numerical-operation equivalence. C02 keeps W02 and alternate-window full supports independent, then performs its designated later signed difference without intersecting/cropping the input series. T5 must supply every required general-purpose operation; Aetherion must not add a replacement numerical algorithm.

## Compatibility and deferred identities

- No accepted 1b/1c/1d vector is changed or regenerated to fit this milestone.
- The rolling-126 runner, public behavior, preflight and comparison identities remain unchanged.
- The fixed window identities are additional schema families; no existing schema is repurposed.
- Realized support membership, operation attempts/results, C01/C02/C03 numerical values, aggregates, numerical-result identity, result-content identity, run identity, persistence, and artifact compatibility are deferred.
- TensorSpace package and assembly approval hashes are not modified. No package is silently rebuilt and approved.

## A2.1.2.2a.1 R1 acceptance and carry-forward

R1 is architecturally accepted at `b650a900caacebecbe0cef2b5e3461a4aa61759c`; no standalone R2 is required. N1 is disposed as documented above without changing the resource-policy v1 identity. N2 is fixed with an independently bounded consumed-element count and a repeated-diagnostic enumerable regression test. The independent Python encoder and all 43 frozen vectors remain; complete independent study-level verification is deferred explicitly to 2a.3.

## Verification record

Full Release regression passed **643/643** (252 Unit, 265 Integration, 126 Research; 0 failed/skipped), five above the reported 638-test refinement baseline. Focused `FullyQualifiedName~WindowSensitivity` passed 9 Research and 16 Integration tests. The accepted T5 verifier passed its 13 Unit, 9 Integration, and 1 focused execution test; its build reported 0 warnings and 0 errors. Its isolated package archives matched the accepted hashes: Core `b6ec08f72388552a85ae23bc85ae2c05e2f86142417ff421ae5927d5760fe74f`, SignalProcessing `a486d219c990be2a7fd2b562dc003b6ac326ce5608558b1782abc059f739e642`; package and Unit/Integration consumer assembly hashes matched `d8aac149904e9634299d1e8a69f982fc65c13f3989cebef225caa506f0620525` and `3923a46537755c9d260e3b6be28d357b697f9f76a719a88891a74b2469e9c3d7`. No approval record, dependency hash, or numerical behavior was changed.
