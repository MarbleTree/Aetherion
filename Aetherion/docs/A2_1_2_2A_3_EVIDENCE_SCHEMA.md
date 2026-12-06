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
- Maximum production/reference fitting-support canonical-payload diagnostic sidecar: 64 KiB; the bounded test-only JSON structural audit materializes at most 128 KiB per specification payload and writes no production sidecar.
- Typed identity diagnostic traces are restricted to F02 and bounded to 2,048 fields and 256 KiB of encoded field payload per trace; trace truncation does not affect the identity hash.
- Fixtures are synthetic and small in scientific scope; export is bounded and does not add production tracing or persistence APIs.
- Accepted CP2 production logical limits are documented separately in `A2_1_2_2A_3_0_CF1_VALIDATION.md`; these evidence limits do not relax or imply process memory/time guarantees.

## Validation behavior

The Python verifier rejects compressed files larger than 32 MiB before opening them and reads at most 128 MiB plus one byte from the decompressor, rejecting expansion beyond that cap. It enforces schema version, independent NYSE calendar and candidate schedule reconstruction, source admission/fitting/warm-up membership, source mapping/cutoff consistency, exact fixed inventories, typed float consistency, independently generated expected/realized support membership, expected/realized population identities, specification, fitting/warm-up, complete preflight, execution-policy, local transformation-context, numerical-result and result-content identities, transformation and metric arithmetic, designated C03 operand membership and predicates, C01/C02/C03 comparisons, aggregate arithmetic, and F04/F04-late failure/exclusion states. F02 `--self-check` rejects 31 corruption mutations, including a fabricated support membership with its supplied digest recomputed; F04 and F04-late each reject two failure-evidence mutations. R2's byte-level F02 W01 trace diagnosed the fitting-support mismatch at UTF-8 offset 1230; R3's authorized correction yields matching 14,908-byte production/reference payloads while retaining schema v1 and preserving the historical malformed payload/digest as evidence. See the CF1 validation/evidence report for final gates and disposition.

## R3 verification addendum (historical checkpoint before R3.1 acceptance)

The preceding R2 status is historical and is superseded by the authorized one-character delimiter correction. The schema remains v1. The corrected production payload is valid canonical JSON with root-level `schema`, `window`, `metadata`, `fitting`, and `targets` in that order. The independent F02 W01 semantic payload is reconstructed from exported values and compares byte-for-byte to production at 14,908 bytes; both SHA-256 digests are `9a6fe407447d471ea51b24f05b2f38d23dc62b40643271b2d2ef0c1ea67b9348`.

The persisted `docs/evidence/A2_1_2_2A_3_0_fixtures/` set now contains corrected F01–F05 fixtures plus F04-late. All seven pass complete fitting/warm-up, independently generated expected-support membership, preflight, numerical-result, result-content, and focused scientific verification. F02 self-check rejects 31 corruptions, including incorrect fitting/warm-up digests, nested identity references, preflight/numerical/result-content digests, and hash-consistent fabricated support membership. F04 and F04-late each reject two failure-evidence corruptions. The corrected canonicalization self-check covers exact Decimal handling under a constrained context, zero/trailing-zero/exponent normalization, binary64 round trips, null/empty distinction, Unicode/control escaping, and UTC timestamps preserving the seventh 100-ns digit.

The final maximum expanded fixture is F03 at 125,427,898 bytes (<128 MiB); the maximum compressed fixture is F03 at 10,048,550 bytes (<32 MiB). F04-late adds no unbounded tracing or production persistence. The verifier retains deterministic collection order and distinguishes null, undefined, unavailable, failed, and zero. See the updated CF1 validation and evidence report for compatibility, identity-impact, and full test results. CF1 is ready for architectural review, not accepted; L01–L15 and 2a.3.1 remain out of scope.

## R3.1 aggregate/population semantic verification

The reference derives the fixed 57 population definitions, eligibility, realized lifecycle, and membership independently from configuration eligibility and outcomes. It generates the exact 1,872-key ordered aggregate inventory and independently selects every candidate-level origin operand for cell metrics and C01/C02/C03 roles before computing aggregate counts, coverage, and summary statistics. It rejects duplicate/missing/unexpected keys, invalid population associations, wrong metric/role/domain, fabricated source values, and incorrect population eligibility or membership. F02 `--self-check` rejects 38 mutations, including seven targeted semantic corruptions; F04 and F04-late continue to reject two failure-evidence corruptions each. All seven fixtures, the 43-vector preflight reference, and CP2 reference passed in the R3.1 verifier-only rerun.

F03 remains at 125,427,898 expanded bytes under the unchanged 128 MiB cap. Future long-history verification should evaluate bounded segmented evidence and incremental verification; this checkpoint does not raise limits or implement those features. R3's 667-test Release regression and TensorSpace T5 result are historical baselines and were not rerun for R3.1's Python/documentation-only changes.

## Architectural acceptance and closure

CF1 R3.1 is architecturally accepted; the mandatory CP2 CF1 condition is satisfied. The accepted baseline is seven populated synthetic fixtures, all required populated identity families, 513 candidate-population associations, 13,104 aggregate records across the fixtures, and 16,848 aggregate origin-operand associations. All 42 corruption checks passed, as did the accepted 43-vector and CP2 references. Work/memory/wall-clock invariance is preserved. The 667-test Release regression and TensorSpace T5 verification are R3 historical results, not R3.1 reruns. This acceptance does not represent every possible scientific input and does not accept L01–L15 or a predictive performance claim. The population lifecycle verifier is scoped to completed fixtures including recoverable configuration failures; external consumers cannot be exhaustively inventoried. F03 is 125,427,898 expanded bytes under 128 MiB; future long-history validation needs bounded segmented evidence and incremental verification. Historical defect evidence and prior observed identities are retained.

## A2.1.2.2a.3.1 segmented transport extension

The accepted monolithic CF1 evidence schema remains v1 and its 128 MiB expanded/32 MiB compressed limits are unchanged. The validation-only segmented transport is specified in [A2.1.2.2a.3.1 segmented evidence transport](A2_1_2_2A_3_1_SEGMENTED_EVIDENCE_TRANSPORT.md). It stores common evidence, a deterministic one-origin candidate segment per ordered origin, and one complete aggregate segment. The manifest binds source/specification identities, candidate/configuration inventory, all 1,872 aggregate records and origin associations, segment digests, and required accepted identity values. SHA-256 segment digests cover expanded canonical JSON bytes and are not substitutes for numerical-result or result-content identity inputs.

Its incremental CF1 verifier decodes one origin segment at a time through a single-pair cache and reuses the accepted semantic/identity reference. It does not construct a monolithic JSON evidence document or retain all origin candidate trees. It does retain the common evidence section, aggregate records and compact CF1 verification state; per-segment limits are not total-process-memory guarantees. Long-history preparation exports only authoritative preflight evidence and is not a completed scientific execution bundle.
