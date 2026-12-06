# A2.1.2.2a.3.1 segmented evidence transport v1

**Status:** validation-only transport extension; accepted CF1 semantic evidence schema remains `aetherion.a2.window-sensitivity-semantic-evidence.v1` version 1. This transport changes physical layout only. It does not change scientific result definitions, identity schemas, execution semantics, or accepted evidence ceilings.

## Bundle inventory

A bundle contains one strict UTF-8 `manifest.json` and the exact ordered gzip segment inventory listed by that manifest. The manifest binds the evidence schema/version, fixture/source identity, specification identity, ordered candidate/configuration inventory, all required accepted identity values, the 1,872-record experiment-wide aggregate inventory, and each segment's name, compressed/expanded byte counts, and SHA-256 of expanded canonical JSON bytes. The manifest's complete experiment identity covers the fixture/source/specification/candidates/aggregate inventory/identity references and ordered segment descriptors. Segment digests are transport integrity checks only; they are never substituted for the accepted numerical-result or result-content identity inputs.

The v1 CF1 layout has three deterministic segment classes:

1. `0000-common.json.gz`: shared source, request, specification, dependency, execution operation inventory, and other experiment-level evidence, excluding the origin candidate arrays and aggregate array.
2. One origin segment per candidate, in accepted candidate schedule order. The segment binds the schedule ordinal and contains its full preflight and execution candidate evidence. The manifest inventory repeats only the ordered candidate date and configuration association needed for early binding checks.
3. `9999-aggregates.json.gz`: all 1,872 aggregate records, including their complete ordered origin-value associations and denominator/statistic evidence.

Names and candidate ordering are canonical; missing, extra, duplicate, or reordered segments are rejected. The bundle is one logical experiment. Origin segments are not independent executions and their summaries must not be combined as if they were separate experiments.

## Canonical bytes and bounds

The transport writer serializes each logical segment as UTF-8 JSON with sorted object keys, compact separators, no NaN/infinity, and deterministic gzip metadata (`mtime=0`, compression level 9). Segment SHA-256 is over the expanded canonical JSON bytes. Readers reject duplicate JSON keys, non-standard numeric constants, invalid UTF-8, trailing/concatenated gzip members, truncation, and descriptor/digest mismatch.

The existing bounds are unchanged and enforced independently for every segment: at most 32 MiB compressed and at most 128 MiB expanded. The manifest reader additionally caps the manifest at 4 MiB. Oversized segments fail; evidence is not omitted or truncated to meet a limit. No process-wide memory/time guarantee is implied.

## Incremental semantic verification

The verifier reuses the accepted CF1 semantic and identity functions. Origin candidates are exposed through a lazy ordered sequence backed by a one-origin-pair cache. It never concatenates expanded segment payloads or retains a reconstructed full candidate tree. It retains the common segment, the complete aggregate segment, source and operation evidence contained in the common segment, the current origin pair, and compact identity/population/aggregate-verification state. The logical transport bound is one origin segment plus common/aggregate logical sections and reference-verifier state; the accepted 32/128 MiB limits apply per segment and are not a total-process-memory claim.

Before acceptance, the verifier checks manifest shape and identity, exact segment membership/order/digests, candidate/configuration association, source admission and support mappings, population and expected-support evidence, operation evidence, all aggregate operands and origin associations, experiment-wide denominators/equal-origin statistics, and independently reconstructed specification, preflight, execution-policy, numerical-result, and result-content identities. Identity values are reconstructed from the accepted ordered semantic inputs; transport segment hashes do not replace any input.

## Corruption validation

The validation suite exercises missing, duplicate, reordered, unexpected, digest-invalid, truncated, and compressed/expanded-oversized segments; incorrect candidate association; hash-consistent fabricated candidate evidence; altered aggregate origin operands; and incorrect aggregate/complete-experiment identity values. Accepted monolithic CF1 fixtures remain unchanged. Temporary segmented bundles are created from F02, F03, F04-late, and F05-delayed solely to demonstrate monolithic/segmented equivalence and corruption rejection.

## Long-history preflight evidence

The separate L01-L15 preparation export uses one bounded origin segment per scheduled candidate and a source/preflight manifest. It contains preflight evidence only; it is not a completed scientific execution bundle and does not manufacture result identities, operations, or aggregate outputs. It performs no transformations or numerical study. The future complete experiment must retain the full operation inventory and all 1,872 experiment-wide aggregates and their origin associations under this logical experiment contract.
