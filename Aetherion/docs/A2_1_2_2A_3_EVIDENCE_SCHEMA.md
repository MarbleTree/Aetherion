# A2.1.2.2a.3 Semantic Evidence Schema

**Schema:** `aetherion.a2.window-sensitivity-semantic-evidence.v1` (integer `schemaVersion: 1`). JSON is UTF-8 and gzip-compressed for storage. Collections preserve production order. Unknown schema versions, duplicate/missing inventory entries, malformed values, and evidence exceeding bounds are rejected.

## Value encodings

- Binary64 numerical values are objects with exactly `value` (round-trip invariant decimal text) and `bits` (16 uppercase hexadecimal digits representing IEEE-754 binary64, little-endian bit layout expressed as a hex integer). The reader reconstructs from bits and requires the decimal representation to round-trip to the same value. This preserves negative zero and rejects NaN/infinity.
- Decimal source observations and expected decimal coordinates are invariant base-10 strings, not binary floating-point conversions.
- Dates use ISO `yyyy-MM-dd`; UTC timestamps use round-trip ISO timestamps with explicit offset. Canonical identity reference code normalizes timestamps to the exact canonical UTC representation defined by the identity contract.
- Null/missing/undefined/unavailable/failed/zero are not interchangeable. Statuses, reason codes, and nullable values remain separate fields.
- Configuration, support, point, operation, and aggregate arrays retain their authoritative deterministic order; consumers must not sort them before identity or equality checks.

## Main sections

`source` contains import identity/fingerprints, calendar/version/closures, availability policy, scheduled sessions, and exact source rows. `specificationRequest` contains the declared source, schedule, admission/gap rules, resource and numerical settings, and dependency baseline. `preflight` contains resolved specification/configuration identities, per-origin cutoff, configuration eligibility, fitting snapshots and source mappings, warm-up support, populations, expected supports, expected retention counts, and diagnostics. `execution` contains lifecycle and identity observations, dependency evidence, operation reservations/outcomes, per-cell transformation/residual/difference series and all metrics, realized supports/populations, C01/C02/C03 comparisons, retention counts, and all aggregates with origin-level associations and denominators.

Identity strings are observations to compare, not substitutes for the semantic inputs above. Identity reference encoders must be independently constructed from those inputs.

## Resource bounds

- Maximum decompressed fixture: 128 MiB.
- Maximum uncompressed exporter output per fixture: 128 MiB.
- Maximum compressed fixture: 32 MiB.
- Maximum production/reference canonical-payload diagnostic sidecar: 64 KiB per payload; diagnostic tracing is restricted to the F02 W01 fitting-support snapshot.
- Fixtures are synthetic and small in scientific scope; export is bounded and does not add production tracing or persistence APIs.
- Accepted CP2 production logical limits are documented separately in `A2_1_2_2A_3_0_CF1_VALIDATION.md`; these evidence limits do not relax or imply process memory/time guarantees.

## Validation behavior

The Python verifier rejects compressed files larger than 32 MiB before opening them and reads at most 128 MiB plus one byte from the decompressor, rejecting expansion beyond that cap. It enforces schema version, independent NYSE calendar and candidate schedule reconstruction, source admission/fitting/warm-up membership, source mapping/cutoff consistency, exact fixed inventories, typed float consistency, expected/realized support ordering, expected/realized support and population identities, specification, execution-policy and local transformation-context identities, transformation and metric arithmetic, designated C03 operand membership and predicates, C01/C02/C03 comparisons, aggregate arithmetic, and F04 failure/exclusion states. F02 `--self-check` rejects 24 semantic mutations and confirms policy identity sensitivity; F04 `--self-check` rejects two failure-evidence mutations and confirms the same policy sensitivity. R2's byte-level F02 W01 trace diagnosed the fitting-support mismatch: production omits the `metadata` closing brace after `fittingStart` (zero-based UTF-8 offset 1230); production and semantic-reference payloads are 14,907 and 14,908 bytes, and inserting that delimiter yields exact byte equality. This is a demonstrated production contract defect; fitting/warm-up identity reconstruction and all later R2 gates remain blocked for architectural disposition. Expected-support membership is checked against exported semantics rather than independently regenerated; complete preflight identity, populated numerical-result/result-content identities, and some R1 corruption cases remain unverified. See the CF1 validation/evidence report.
