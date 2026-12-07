# A2.1.2.2a.3.1 segmented evidence transport v1

**Status:** R1 validation-only transport and the subsequent CP1 R1 execution/verification refinement are architecturally accepted and closed; no standalone R2 is required. The accepted CF1 semantic evidence schema remains `aetherion.a2.window-sensitivity-semantic-evidence.v1` version 1. CP1 demonstrated direct populated C# export and three independently verified long-history pilots. This transport changes physical layout only; it does not change scientific result definitions, identity schemas, execution semantics, or evidence ceilings. CP2 and the complete L01-L15 study remain unauthorized.

## Bundle inventory

A bundle contains one strict UTF-8 `manifest.json` and the exact ordered gzip segment inventory listed by that manifest. The manifest binds the evidence schema/version, fixture/source identity, specification identity, ordered candidate/configuration inventory, all required accepted identity values, the 1,872-record experiment-wide aggregate inventory, and each segment's name, compressed/expanded byte counts, and SHA-256 of expanded canonical JSON bytes. The manifest's complete experiment identity covers the fixture/source/specification/candidates/aggregate inventory/identity references and ordered segment descriptors. Segment digests are transport integrity checks only; they are never substituted for the accepted numerical-result or result-content identity inputs.

The v1 CF1 layout has three deterministic segment classes:

1. `0000-common.json.gz`: shared source, request, specification, dependency, execution operation inventory, and other experiment-level evidence, excluding the origin candidate arrays and aggregate array.
2. One origin segment per candidate, in accepted candidate schedule order. The segment binds the schedule ordinal and contains its full preflight and execution candidate evidence. The manifest inventory repeats only the ordered candidate date and configuration association needed for early binding checks.
3. `9999-aggregates.json.gz`: all 1,872 aggregate records, including their complete ordered origin-value associations and denominator/statistic evidence.

Names and candidate ordering are canonical; missing, extra, duplicate, or reordered segments are rejected. The bundle is one logical experiment. Origin segments are not independent executions and their summaries must not be combined as if they were separate experiments.

`create_bundle_from_parts()` is the validation-only direct populated writer for a completed logical experiment. It accepts common evidence with candidate/aggregate arrays absent, an ordered iterator of preflight/execution origin pairs, the complete ordered aggregate list, and a new destination. It materializes and writes only the current origin pair, retains compact candidate descriptors, checks declared candidate count and every aggregate's full ordered candidate-ordinal associations, and rejects incomplete evidence. It checks expanded size before compression and preserves all common operation evidence and complete experiment identity inputs. Segments are written in a sibling staging directory; the manifest is written only after all segments pass their size/completeness checks, then the directory is atomically renamed to publish the bundle. Failure leaves no destination bundle/manifest. `create_bundle()` remains the monolithic-fixture conversion path used for equivalence; the two paths produced identical descriptors and identities for F02, F03, F04-late, and F05-delayed.

## Canonical bytes and bounds

The transport writer serializes each logical segment as UTF-8 JSON with sorted object keys, compact separators, no NaN/infinity, and deterministic gzip metadata (`mtime=0`, compression level 9). Segment SHA-256 is over the expanded canonical JSON bytes. Readers reject duplicate JSON keys, non-standard numeric constants, invalid UTF-8, trailing/concatenated gzip members, truncation, and descriptor/digest mismatch.

The existing bounds are unchanged and enforced independently for every segment: at most 32 MiB compressed and at most 128 MiB expanded. The manifest reader additionally caps the manifest at 4 MiB. Oversized segments fail; evidence is not omitted or truncated to meet a limit. No process-wide memory/time guarantee is implied.

## Incremental semantic verification

The verifier reuses the accepted CF1 semantic and identity functions. Origin candidates are exposed through a lazy ordered sequence backed by a one-origin-pair cache. It never concatenates expanded segment payloads or retains a reconstructed full candidate tree. It retains the common segment, the complete aggregate segment, source and operation evidence contained in the common segment, the current origin pair, and compact identity/population/aggregate-verification state. The logical transport bound is one origin segment plus common/aggregate logical sections and reference-verifier state; the accepted 32/128 MiB limits apply per segment and are not a total-process-memory claim.

The aggregate verifier traverses candidates outside the 1,872-row inventory, so its candidate-segment load count is at most one per origin for that pass. A deterministic 23-origin test confirms exactly 23 origin loads for both a one-row diagnostic inventory and the full 1,872 rows.

### R1 traversal diagnosis and instrumentation

The inspected reference already used candidate-major aggregate traversal; the aggregate-major/cache interaction proposed during review did not match the implementation. A bounded F03 diagnostic instead located a repeated scan in local transformation-context identity verification: for each C03 operand it rescanned the execution-candidate sequence to find the candidate already being verified. On F03 origin index 1, a one-entry counting store observed 55,680 candidate segment loads (27,840 for each origin) in 1.777 seconds of in-memory identity work. With measured F03 segment sizes, that implies 274,169,879,040 compressed bytes and 3,341,250,451,200 expanded bytes would have been re-read/re-expanded if those counted accesses had performed physical I/O; those byte totals are calculated, not physically processed in the bounded diagnostic. The prior 23-hour incomplete run was preserved and not repeated.

The reference now passes the current execution candidate directly into local-context identity verification. Numerical-result identity construction retains only the per-origin/per-cell fitting and warm-up identity pairs rather than complete candidate trees. Result-content identity construction pairs each preflight/execution origin and looks up support point counts locally instead of rescanning all preflight origins for every support. These changes preserve canonical field order and independent provenance checks. Other identity and semantic passes remain sequential and constant in count with respect to aggregate inventory size.

Each segmented verification may collect bounded diagnostics: segment loads by phase, candidate-cache hits/misses, compressed/expanded bytes processed, decompression and JSON parse time, and semantic, identity, population and aggregate timings. `verify <bundle> --diagnostics` prints these counters. Per-fixture observed timings/load counts and evidence-size accounting are in the [R1 closure report](evidence/A2_1_2_2A_3_1_preflight/segmented_evidence_closure_report.v1.json). Timings are machine-specific measurements, not guarantees.

## Corruption validation

The validation suite exercises missing, duplicate, reordered, unexpected, digest-invalid, truncated, and compressed/expanded-oversized segments; incorrect candidate and comparison association; hash-consistent fabricated candidate evidence; altered aggregate operands and summaries; missing/duplicated origin contributions; incomplete direct-export attempts; and incorrect aggregate/complete-experiment identity values. Accepted monolithic CF1 fixtures remain unchanged. Temporary segmented bundles are created from F02, F03, F04-late, and F05-delayed solely to demonstrate monolithic/direct/segmented equivalence and corruption rejection. All 42 accepted CF1 corruption checks remain separate and were rerun.

## Long-history preflight evidence

The separate L01-L15 preparation export uses one bounded origin segment per scheduled candidate and a source/preflight manifest. It contains preflight evidence only; it is not a completed scientific execution bundle and does not manufacture result identities, operations, or aggregate outputs. It performs no transformations or numerical study. The future complete experiment must retain the full operation inventory and all 1,872 experiment-wide aggregates and their origin associations under this logical experiment contract.

## R1 architectural acceptance and CP1 carry-forward (historical condition)

Architectural acceptance covers the Python `create_bundle_from_parts()` writer and its CF1 equivalence/corruption validation. It does not demonstrate direct populated export from the completed C# logical experiment: the four populated equivalence fixtures are accepted CF1 fixtures, not long-history numerical executions. Before a complete L01-L15 numerical study is authorized, mandatory CP1 must demonstrate:

- direct export of the completed C# logical experiment without first creating an oversized monolithic evidence document;
- reuse of accepted production semantic export mappings and complete common, origin, aggregate, and operation evidence;
- atomic publication of only a complete bundle, with existing per-segment limits;
- exact accepted scientific identity reconstruction and independent-verifier compatibility with frozen long-history fixture definitions; and
- a bounded populated long-history pilot, separately authorized by architecture.

The direct-export and bounded-pilot checkpoint described above was mandatory at R1 acceptance and was subsequently completed in the separately assigned CP1 draft. The independent semantic preflight rerun for all 45 requests remains incomplete: its `--frozen-manifest` option writes the supplied path. The frozen manifest was preserved, and the read-only integrity verifier checked all 45 source/preflight identity bindings and all 1,035 origin-segment sizes/digests. This integrity check is not a fresh semantic preflight recomputation. CP1 freshly recomputed and independently verified only the three authorized pilot preflights.

## CP1 populated C# export and artifact publication

The validation-only C# runner now projects complete common evidence, ordered origin pairs, and the full aggregate inventory directly from the completed logical experiment. The existing Python parts adapter packages these bounded parts without a monolithic JSON intermediate. F02, F03, F04-late, and F05-delayed direct exports matched the accepted conversions, including canonical segment bytes and identities. L01, L07, and L12 completed as one logical experiment each and passed transport plus independent scientific verification. Segment limits and the manifest bound were unchanged; any oversize or incomplete evidence is rejected.

Completed bundles are staged and atomically published outside the repository in a caller-configurable local content-addressed store keyed by the accepted manifest identity. Publication verifies transport, rejects conflicting identity reuse, records relative file inventory and digests, and distinguishes generated, independently verified, and failed verification states. Filesystem read-only attributes and hashes reduce accidental replacement but are not cryptographic immutability or guaranteed durable storage. The full identities, pilot outcomes, resource measurements, storage consumption, estimates, and reproduction commands are in the [versioned CP1 pilot report](evidence/A2_1_2_2A_3_2_CP1/cp1_pilot_validation_report.v1.json) and [CP1 execution record](A2_1_2_2A_3_2_CP1_EXECUTION_INFRASTRUCTURE_AND_PILOT.md). Complete pilot bundles remain outside Git; only relative inventories and digests are committed.

## Evidence retention decision

Preserve all currently committed evidence. Retain frozen sources, specifications, known-answer vectors, representative validation fixtures, experiment manifests, validation reports, digests, and reproduction commands in Git. Validation-only local content-addressed storage is now implemented for completed pilot bundles; complete future study bundles likewise belong outside the ordinary Git source tree, with their manifests/digests and relative inventories committed. Local filesystem protection is not cryptographic immutability or guaranteed backup. Do not introduce Git LFS, cloud storage, external services, production persistence, or Git history rewriting.

## CP1 R1 bounded pilot-verification correction

The pilot-specific conformance pass now reads one populated origin segment and its corresponding frozen preflight segment at a time, verifies their ordering and association, derives configuration outcomes, performs fixture checks, and releases both trees before advancing. Exact candidate and frozen-preflight evidence comparisons remain in place. The pass loads 23 populated and 23 frozen-preflight origin segments; at most three candidate trees are transiently materialized for comparison, and no complete candidate tree is retained across origins. Compact retained state consists of outcome counters and fixture-specific flags (92 event-membership flags for L07). The weak-reference regression covers the full 23-origin traversal. This bound applies to the pilot-specific pass; it is not a total-process-memory guarantee.

Artifact verification status is now bound to a recognized successful independent pilot report whose schema/version, fixture/variant, manifest, specification, preflight, execution-policy, numerical-result, result-content, aggregate and experiment identities match the completed bundle. Report paths are repository-relative and reject traversal and symlink components; report hashes and artifact inventory digests are rechecked on verification. New successful revalidation is appended as a content-addressed record and never replaces the historical verification report. See the [R1 bounded-verification report](evidence/A2_1_2_2A_3_2_CP1/cp1_bounded_verification_R1_report.v1.json) and CP1 execution record.

CP1 R1 is architecturally accepted and closed. Original v1 reports, corrected R1 v2 reports, populated bundle contents, and manifest/scientific identities are preserved. Append-only application records and local filesystem protections are not tamper-proof audit storage or guaranteed durable backup. CP2 tooling generalization and the remaining 42 experiments are not authorized.
