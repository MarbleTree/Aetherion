# Aetherion A2.1.2.2a.1 — Identity and Resource Contracts

**Status: Implementation candidate; review and architectural acceptance pending.** This companion records the implemented preflight identities and retention model. It does not define numerical-result, result-content, run, artifact, or realized-execution identities; those belong to 2a.2 or later.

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
| Resolved request fixture | `aetherion.a2.window-sensitivity-specification.v1:d70cc010a3508019eee8953b82b5b5fe08cd24ae8e7a446c5af1d1b8ffaee4f1` |
| C01 level, defined-empty | `aetherion.a2.window-common-support.v1:e8cad00f8f6249c2607f78ad36c3ea395c0329ca29bc0a6132be479a92fe0677` |
| C01 level, unavailable | `aetherion.a2.window-common-support.v1:0e6fe3c598677646d1ae047a2016be15bf9aa31bcb3c2269de1e557608348b21` |

The resolved fixture also demonstrates terminal policy, resolved schedule, matrix order, source identity, resource policy, accepted dependency, and culture-independent canonicalization. Identity-family sensitivity checks vary terminal inclusion, candidate schedule, and effective diagnostic/warning budgets. Distinct fitting identities across W policies and same effective transformation identities are checked with preparation evidence. A broader independent corpus for every strict-delayed/gap mapping and full cohort identity remains a review item; numerical-result and execution-result vectors are explicitly deferred.

## Expected and actual retained preflight evidence

Structural maxima and effective request policy are separate. Requests may lower any effective limit but cannot exceed accepted structural maxima. Expected retention is a checked upper-bound inventory derived from candidate count and policy; actual retention is counted as the workflow retains evidence. Temporary preparation entries are counted separately from shared retained fitting snapshots. Decimal imported/fitting values remain decimal occurrences; they are not reported as binary64 values.

| Preflight inventory at structural maxima | Bound | Meaning |
|---|---:|---|
| Candidate origins | 256 | Resolved scheduled candidates; no available-origin substitution |
| Configuration records | 4,096 | 16 per candidate |
| Window fitting snapshot objects | 1,024 | At most four per candidate; shared within W only |
| Shared fitting mapping/value entries | 266,496 | `256×(63+126+252+600)`; authoritative source values are decimal |
| External rolling warm-up mapping/value entries | 5,376 | `256×(0+1+2+4)×3` rolling W policies; no W04 external warm-up |
| Unique origin/population membership records | 14,592 | `256×57`, with one shared complete-16 key |
| Expected support state records | 22,528 | `256×88` implemented C01/C03/all-16 records |
| Expected-support operand/key references | 12,609,536 | Hard structural cap; checked cumulatively during construction |
| Temporary preparation mapping/value entries | 1,071,360 | `256×(4×(63+126+252+600)+21)` preparation occurrences; not simultaneous-memory bytes |
| Diagnostic references | 100,000 | Provisional effective experiment-wide cap; defaults to this ceiling |
| Warning references | 1,000,000 | Provisional effective experiment-wide cap; warnings also counted among diagnostic references |

Expected count fields describe bounded preflight evidence inventories, not allocated bytes. The implementation uses one fitting snapshot per eligible window/origin, per-cell warm-up objects, fixed candidate/cell/population/support records, ordered support key/operand references, and bounded code arrays. Temporary independently prepared fitting arrays are released after reconciliation; eligible cells retain references to the shared snapshot rather than a second fitting array. Snapshot and support identity generation may use temporary serialization buffers, which are not claimed as retained-object counts or total-process memory.

C02 retains independent per-cell full-window support and lengths; it does not allocate matched/intersection keys. C03 pair support and all-16 primary support are distinct roles. Shared all-16 evidence is referenced where exact evidence matches; primary and supplementary C03 summaries cannot substitute one support role for the other. The 1,872 future aggregate-row inventory remains a later-stage design target and is not materialized here.

Checked arithmetic guards products, sums, and cumulative increments. Structural checks precede candidate/cell materialization where possible. Cumulative fitting, warm-up, temporary preparation, support key, diagnostic, warning, population, and state limits fail with a stable resource result without publishing candidate records or a successful identity. Diagnostic code lists keep bounded per-owner rules and truncation flags; experiment-wide caps do not silently discard scientific or numerical evidence. These limits are operational retention caps only: they are not wall-clock, process-memory, or total allocation guarantees.

## C03 selection contract for later execution

Every C03 pair retains two distinct expected support identities: its pair-specific common support and the corresponding all-16 domain support. For a primary C03 row, the eligible/realized origin membership comes from `P-MATRIX16-REALIZED`; the support selection is `ALL16-{domain}`, and only the designated same-transformation pair operands are selected from that key inventory. For a supplementary C03 row, membership comes from its pair-specific `P-C03-{leftWindow}-W02-{transform}` key and the support selection is `C03-{leftWindow}-W02-{transform}-{domain}`. These two roles have separate aggregate keys even when one support's keys are a subset of the other. The 2a.1 contract performs no pointwise subtraction or per-origin mean; 2a.2 must implement this mapping and reconcile operation/retained-value counts before acceptance.

C01 must compute roughness from actual matched first-difference populations; full-series RMS reuse is permitted only with exact support and numerical-operation equivalence. C02 keeps W02 and alternate-window full supports independent, then performs its designated later signed difference without intersecting/cropping the input series. T5 must supply every required general-purpose operation; Aetherion must not add a replacement numerical algorithm.

## Compatibility and deferred identities

- No accepted 1b/1c/1d vector is changed or regenerated to fit this milestone.
- The rolling-126 runner, public behavior, preflight and comparison identities remain unchanged.
- The fixed window identities are additional schema families; no existing schema is repurposed.
- Realized support membership, operation attempts/results, C01/C02/C03 numerical values, aggregates, numerical-result identity, result-content identity, run identity, persistence, and artifact compatibility are deferred.
- TensorSpace package and assembly approval hashes are not modified. No package is silently rebuilt and approved.

## Verification record

Full Release regression passed **638/638** (252 Unit, 262 Integration, 124 Research; no failures or skips). The accepted T5 verifier passed its 13 Unit, 9 Integration, and 1 focused execution test; its build reported 0 warnings and 0 errors. Its independently restored package archive hashes matched the accepted approvals: Core `b6ec08f72388552a85ae23bc85ae2c05e2f86142417ff421ae5927d5760fe74f`, SignalProcessing `a486d219c990be2a7fd2b562dc003b6ac326ce5608558b1782abc059f739e642`; package assembly hashes matched `d8aac149904e9634299d1e8a69f982fc65c13f3989cebef225caa506f0620525` and `3923a46537755c9d260e3b6be28d357b697f9f76a719a88891a74b2469e9c3d7` in Unit and Integration consumer outputs. No approval record or dependency hash was changed. No numerical experiment was performed.
