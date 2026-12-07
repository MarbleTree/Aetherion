# A2.1.2.2a.3.1 — Long-History Study Preparation

**Status:** A2.1.2.2a.3.1 R1 is architecturally accepted; no standalone R2 is required. The direct C# populated export and bounded pilot condition was completed on the separately assigned A2.1.2.2a.3.2 CP1 draft, which is awaiting architectural review. The complete L01–L15 study remains unexecuted and is not authorized by CP1.

## Baseline and boundary

- Draft branch: `draft/A2.1.2.2a.3.1`.
- Accepted starting revision: `06fcd2fd272921fb5ee0fb3c0cab0224e5039230` (CF1 R3.1); the starting worktree was clean.
- The accepted TensorSpace T5 dependency, existing rolling-126 behavior, identity and evidence schemas, scientific comparison/metric definitions, and production resource ceilings are preserved. No TensorSpace or production numerical implementation was changed.
- The L01–L15 source/calendar/schedule and authoritative preflight are prepared only. Full numerical execution remains a separate authorization gate; no real-market, predictive, trading, event-detection, optimization, or window-selection work is included.

## Frozen calendar and source evidence

Calendar `us-equity/1.0` begins with the first scheduled session on or after 2022-01-03, excludes the exceptional closure 2023-04-03, and contains exactly 517 sessions. The canonical ASCII date-list representation has one LF after each ISO date and SHA-256 `9bc40a62507b6cccd2afbcf47d6018ab847da653c43a2be2eef9fb9ea37463e6` (5,687 bytes). The accepted CF1 calendar reconstruction independently verified the dates and anchors: D180 2022-09-21, D249 2022-12-29, D251 2023-01-03, D272 2023-02-02, D511 2024-01-18, and D512–D516 2024-01-19, 2024-01-22, 2024-01-23, 2024-01-24, 2024-01-25.

Source history is scheduled ordinals 0–511 (512 observations, except 511 for the compressed-D180 variants). Ordinals 512–516 are prospective targets only; they are not source fitting observations. The accepted formulas, xorshift32 seeds and unsigned masking, exact decimal components, six-place midpoint-to-even trigonometric rounding, fixed CSV header, UTF-8/no-BOM/LF serialization, 22:00:00Z normal availability, and revision IDs are specified in the training-window protocol and source manifest. No values are clipped or formulas modified.

The 45 deterministic CSVs are 15 fixtures × three distinct source variants: baseline, compressed-D180, and delayed-D249. Each CSV's exact byte length and SHA-256 is listed in `docs/evidence/A2_1_2_2A_3_1_source_fixtures/long_history_source_manifest.v1.json`. The final versioned `long_history_frozen_fixture_manifest.v1.json` additionally binds each CSV to the authoritative production import ID and dataset fingerprint, observation count, expected physical-row map, calendar/availability metadata, candidate schedule, specification/preflight identities, and origin-segment digests. It is the authoritative exhaustive hash/fingerprint inventory for all 45 sources. The independent Python source oracle and the production .NET verifier independently checked all formulas, values, dates, source mappings, availability and revisions. The Python binary64 trigonometric generation is runtime-sensitive; it is not asserted bit-identical to .NET `Math.Sin/Cos` before accepted six-decimal rounding. The production-import comparison is exact under the accepted .NET generation contract; a mismatch is a failure, not a permitted tolerance or formula change.

## Candidate schedule and preflight

The frozen regular schedule is `s = 62 + 21k`, `k=0..21`, plus the explicit terminal scheduled origin 511, for 23 ordered candidates:

`62, 83, 104, 125, 146, 167, 188, 209, 230, 251, 272, 293, 314, 335, 356, 377, 398, 419, 440, 461, 482, 503, 511`.

For every candidate, the authoritative preflight evidence and independent CF1 reference retain the exact strict 22:00:00Z cutoff, source-history boundary, prospective target dates, configuration eligibility/exclusion, exact rolling/expanding support, warm-up, support and population memberships/identities, and resource counts. The ten nominal early candidates and thirteen nominal complete-matrix candidates are not treated as an eligibility assertion: eligibility is derived from admitted source observations. The compressed and delayed variants remain distinct sources with their separately frozen mappings and availability policies; no additional variants are introduced. A missing terminal source observation remains missing and does not move the candidate.

`docs/evidence/A2_1_2_2A_3_1_preflight/preparation_validation_report.v1.json` is the independent verification report for the 45 requests. It contains each variant's independent specification and preflight identity, eligible-cell inventory by candidate, retained and temporary resource counts, and segment inventory. The corresponding 45 preflight manifests and 1,035 one-origin evidence segments are stored alongside it. All baseline sources have 271 eligible cells; compressed-D180 and delayed-D249 have 270 each. At scheduled origins 62, 83, 104, 125, 146, 167, 188, 209, and 230, the baseline eligible-cell counts are respectively 1, 4, 4, 5, 8, 8, 8, 8, and 8. At origin 251 the baseline has 9 while both variants have 8; from 272 through terminal 511 all 16 configurations are eligible. The report records the full per-candidate configuration membership for every fixture and variant.

Every request completed preflight and fit its effective policy. Retained expected-support operands were 632,274 (baseline), 630,214 (compressed), and 630,526 (delayed); temporary support-index operands were 1,024,743, 1,021,073, and 1,022,113 respectively. The maximum combined retained-plus-temporary count was 1,657,017, below the unchanged 12,609,536 ceiling. Across all origin segments the largest expanded segment was 25,768,296 bytes (L06 delayed-D249) and largest compressed segment was 1,700,126 bytes (L12 compressed-D180), below the existing 128 MiB / 32 MiB bounds. The report confirms independent specification, preflight, candidate, support, population, source and resource reconstruction. The preflight evidence contains no transformation execution, numerical metrics, operations, or scientific outcomes.

## Historical segmented CF1 first attempt (pre-R1)

The versioned validation-only transport specification is `A2_1_2_2A_3_1_SEGMENTED_EVIDENCE_TRANSPORT.md`. It preserves the accepted CF1 semantic evidence schema and scientific experiment as one logical experiment, while using a common segment, one bounded segment per ordered origin, and a complete experiment-wide aggregate segment. The full operation inventory, all 1,872 aggregate records and origin-value associations, and accepted numerical-result/result-content identity inputs remain required. Segment digests provide transport integrity only and are never substituted into accepted identities.

Each segment remains subject to the existing 32 MiB compressed and 128 MiB expanded limits; the manifest is capped at 4 MiB. Oversized or incomplete evidence is rejected, never truncated. Verification reuses accepted CF1 semantic functions, streams one origin pair through a lazy cache, reconstructs the complete experiment identities and aggregate denominators/statistics across boundaries, and does not concatenate all expanded origin segments into a monolithic JSON document. The verifier retains shared and aggregate evidence plus the current origin pair and compact reconstruction state. These are logical evidence bounds, not a total-process-memory guarantee.

The first equivalence/corruption run is historical. Six of seven test methods passed. The multi-fixture equivalence method verified F02, reached F03, and was stopped after 23 hours 12 minutes without an assertion result; F03 did not pass and F04-late/F05-delayed were not reached. That incomplete run is not represented as a pass and is superseded only by the R1 closure evidence below.

## R1 segmented evidence performance and transport closure

### Performance root cause and correction

Instrumentation confirmed that the architect's proposed aggregate-major traversal was not present in the accepted Python reference: `verify_aggregate_operands()` already visits candidates outside the 1,872 aggregate rows. The aggregate verification pass is therefore origin-major and now has a deterministic regression proving exactly one candidate load per origin for both a one-row diagnostic inventory and all 1,872 rows: 23 candidate loads in each 23-origin case.

The actual repeated-load root cause was in identity verification. For every C03 local-context operand, `reference_local_transformation_context_identity()` rescanned the execution-candidate sequence from ordinal zero to find the already-current candidate. A bounded F03 diagnostic for the second origin counted **55,680 candidate-segment cache misses in 1.777 seconds** in an in-memory one-entry-store harness (27,840 loads from each of the two origin indexes). Using the measured F03 segment sizes, that access pattern would reread about 274 GB compressed and re-expand about 3.34 TB; these are calculated byte volumes, not bytes physically processed by the bounded baseline diagnostic. The previously stopped 23-hour run was not repeated.

The local-context verifier now receives the current candidate directly. The numerical-result identity pass retains only per-origin/per-configuration fitting and warm-up identity pairs instead of a dictionary of complete preflight candidate trees. The result-content identity pass pairs the current preflight and execution origins and retains only a compact support-key-to-point-count lookup for that origin, eliminating repeated prefix scans. Canonical field order, identity schemas, operand selection, status/reason semantics, tolerance, and aggregate definitions are unchanged. Other candidate passes are sequential and bounded independently of aggregate inventory size.

### Direct export, verification bounds, and equivalence

The validation-only `create_bundle_from_parts()` writer accepts common evidence, an ordered iterator of paired origin evidence, the complete ordered aggregate list, and a destination. It writes one candidate pair at a time into a staging directory; checks expanded bytes before compression and enforces 128 MiB expanded, 32 MiB compressed, and 4 MiB manifest bounds; validates the declared candidate count and every aggregate's full ordered origin associations; writes the manifest only after every segment succeeds; and atomically renames the completed staging directory into place. A failure leaves no destination manifest or partial bundle. The existing monolithic `create_bundle()` remains for conversion/equivalence tests. Direct and converted exports had identical manifest identities, candidate inventories, aggregate inventory, segment descriptors, and expanded segment digests for F02, F03, F04-late, and F05-delayed.

Verification keeps the shared/common evidence and complete aggregate evidence, one cached origin pair, compact population state (at most 23 × 57 associations), compact per-configuration identity references (at most 23 × 16 pairs), and 1,872 aggregate accumulators. The required complete aggregate segment contains 43,056 origin associations at 23 origins, below the accepted 479,232 structural ceiling. Identity reconstruction makes a fixed number of sequential origin passes; it does not retain complete candidate trees or substitute segment digests for numerical-result/result-content operands. The one-pair cache does not guarantee only one live candidate object across all Python consumers. These are logical state bounds, not total-process-memory guarantees.

Complete monolithic/segmented verification passed for all four required fixtures:

| Fixture | Origins | Successful cells | Aggregate rows | End-to-end elapsed | Candidate loads by phase (origins per pass) |
|---|---:|---:|---:|---:|---|
| F02 | 1 | 16 | 1,872 | 26.883 s | identity 1 |
| F03 | 2 | 32 | 1,872 | 87.217 s | semantic 7; identity 13; population 2; aggregate 2; candidate-manifest check 2 |
| F04-late | 1 | 15 | 1,872 | 26.052 s | identity 1 |
| F05-delayed | 2 | 24 | 1,872 | 47.520 s | semantic 7; identity 13; population 2; aggregate 2; candidate-manifest check 2 |

The timings include conversion and verification on the local Windows workstation while the independent preflight reference was also running; they are observations, not isolated performance guarantees. The versioned [segmented closure report](evidence/A2_1_2_2A_3_1_preflight/segmented_evidence_closure_report.v1.json) records per-fixture semantic/identity/aggregate timings, compressed and expanded bytes, decompression and JSON parsing times, cache hits/misses, complete accepted identity values, source/preflight evidence sizes, and the measured-versus-estimated boundary. The 13-case segmented suite passed, including the deterministic 23-origin/1,872-aggregate load-count regression; direct populated export equivalence; missing, duplicate, reordered, unexpected, digest-invalid, truncated and oversized segment rejection; hash-consistent aggregate operand, population/comparison association and summary rejection; missing/duplicated origin contribution rejection; incomplete direct-export rejection; and complete-experiment identity rejection.

### Frozen preflight evidence integrity

The full independent semantic preflight reference rerun was started but safely stopped before report publication: its `--frozen-manifest` option writes the supplied path rather than comparing against it, so using the accepted frozen manifest there would have rewritten an input. The manifest's Git blob still matches the starting revision. A separate read-only streaming verifier, `a2_1_2_2a_3_1_preflight_manifest_integrity.py`, passed for all 45 variants and 1,035 origin segments (1,013,285,516 compressed bytes; 15,508,785,665 expanded bytes), matching source/import, specification, preflight, report, size and digest bindings. This confirms frozen evidence integrity; it is not claimed as a fresh semantic recomputation of the accepted preflight. The accepted 45 admissions and prior independent semantic report remain the baseline.

### R1 architectural acceptance and evidence

The architect accepted the frozen scientific preparation and segmented validation closure with the CP1 carry-forward below. R1 reruns passed for all 45 source fixtures and 517 calendar dates, the read-only frozen source/preflight integrity check for 45 authoritative admissions and 1,035 origin segments, four of four segmented/monolithic equivalence fixtures, all 13 segmented validation cases, seven accepted CF1 fixtures, 42 CF1 corruption checks, the accepted 43-vector reference, and the CP2 identity reference. The frozen preflight reports contain 12,165 eligible configuration cells across the planned experiments. The stopped semantic-preflight rerun is explicitly not counted as a completed recomputation; the accepted prior independent semantic report remains authoritative.

Historical baselines are distinguished from R1 reruns: the 667-test Release regression and accepted TensorSpace T5 verification remain preserved and unchanged, but were not rerun because R1 and this closure changed no C# or dependency configuration. No new study execution or scientific result is claimed.

### A2.1.2.2a.3.2 CP1 carry-forward (subsequently completed)

This was a mandatory checkpoint at R1 acceptance. The separately authorized CP1 implementation and bounded L01/L07/L12 pilot subsequently demonstrated these conditions; see [the CP1 execution and pilot report](A2_1_2_2A_3_2_CP1_EXECUTION_INFRASTRUCTURE_AND_PILOT.md). Completion of CP1 does not authorize the remaining 42 experiments or the full study.

### Evidence inventory and retention

Measured frozen evidence sizes are: 45 source CSVs, 3,036,100 bytes; two source manifests, 14,335,341 bytes; 45 preflight manifests, 7,388,431 bytes; the existing preparation report, 1,034,968 bytes; 1,035 compressed preflight origin segments, 1,013,285,516 bytes; and 15,508,785,665 expanded preflight-segment bytes. The source and preflight trees plus the 18,106-byte R1 closure report total 1,039,107,074 bytes (about 991.0 MiB). No frozen source, manifest, preflight segment, accepted fixture, or Git history was deleted or rewritten.

Using the two measured populated F03 origin segments (59,735,559–60,280,621 expanded bytes and 4,893,238–4,954,818 compressed bytes each) as a per-origin proxy for 45 × 23 future origins, plus the measured F03 common segment and an aggregate segment scaled linearly from two origins to 23, gives a **rough estimate** of 63.74–64.30 GB expanded and 5.13–5.19 GB compressed for the complete 45-experiment numerical evidence. This estimate is not a measurement and does not execute or assert any long-history numerical result. Committing it all would take the current ~1.039 GB tracked evidence to roughly 6.17–6.23 GB. Preserve all currently committed evidence. Retain frozen sources, specifications, known-answer vectors, representative validation fixtures, experiment manifests, validation reports, digests and reproduction commands in Git; retain future complete-study bundles outside the ordinary Git tree in a configurable local content-addressed artifact directory with immutable completed bundles. Commit the corresponding manifests/digests. No artifact directory or persistence feature is implemented here; do not introduce Git LFS, cloud storage, external services or Git history rewriting.

## Scientific expectations frozen before execution

The qualitative expectations are protocol-conformance context, not result-selection criteria:

- L01 constant and L02/L03 opposing ramps are baselines for window-size, omitted-prefix and transformation-boundary behavior.
- L04 alternating and L05/L06 periodic/mixed-periodic inputs probe alternating and periodic behavior; L10–L12 combine trend, periodicity and deterministic irregularity.
- L07 events at 150 and 320 enter and leave rolling supports at the previously specified window-specific origins; L08's persistent shift remains in expanding history after it exits rolling supports.
- L09 reverses at ordinal 150; L13 is deterministic irregular cents; L14 has a persistent shift at 210; L15 has events at 80 and 300.

Accepted metrics and tolerances remain unchanged. No preferred window or transformation may be selected after numerical results are observed.

## Reproduction commands

Run from the repository root (`D:\workspace\Aetherion`). These commands generate/verify inputs and preflight only; the `study` command is intentionally not invoked.

```powershell
python Aetherion\scripts\a2_1_2_2a_3_1_fixture_source.py generate Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures
python Aetherion\scripts\a2_1_2_2a_3_1_fixture_source.py verify Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures
python Aetherion\scripts\a2_1_2_2a_3_1_fixture_source_tests.py

dotnet run --project Aetherion\tools\Aetherion.ScientificValidation\Aetherion.ScientificValidation.csproj -c Release -- long-history-source-verify Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures <source-work-root>
dotnet run --project Aetherion\tools\Aetherion.ScientificValidation\Aetherion.ScientificValidation.csproj -c Release -- long-history-preflight Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures <preflight-work-root> Aetherion\docs\evidence\A2_1_2_2A_3_1_preflight
python Aetherion\scripts\a2_1_2_2a_3_1_preflight_reference.py Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures Aetherion\docs\evidence\A2_1_2_2A_3_1_preflight --report Aetherion\docs\evidence\A2_1_2_2A_3_1_preflight\preparation_validation_report.v1.json --frozen-manifest Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures\long_history_frozen_fixture_manifest.v1.json
python Aetherion\scripts\a2_1_2_2a_3_2_segmented_evidence_tests.py
```

The angle-bracketed work roots are disposable caller-selected paths. The exact independent reference invocation that produced the committed report was:

```powershell
python Aetherion\scripts\a2_1_2_2a_3_1_preflight_reference.py Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures Aetherion\docs\evidence\A2_1_2_2A_3_1_preflight --report Aetherion\docs\evidence\A2_1_2_2A_3_1_preflight\preparation_validation_report.v1.json --frozen-manifest Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures\long_history_frozen_fixture_manifest.v1.json
```

R1 verification commands. The full semantic preflight rerun was not completed; the read-only integrity command below passed. The Release regression and TensorSpace T5 verification are historical baselines, not R1 reruns:

```powershell
python Aetherion\scripts\a2_1_2_2a_1_reference.py --self-check
python Aetherion\scripts\a2_1_2_2a_2_identity_reference.py --self-check
python Aetherion\scripts\a2_1_2_2a_3_0_populated_reference.py Aetherion\docs\evidence\A2_1_2_2A_3_0_fixtures\F01.json.gz
python Aetherion\scripts\a2_1_2_2a_3_0_populated_reference.py Aetherion\docs\evidence\A2_1_2_2A_3_0_fixtures\F02.json.gz --self-check
python Aetherion\scripts\a2_1_2_2a_3_0_populated_reference.py Aetherion\docs\evidence\A2_1_2_2A_3_0_fixtures\F03.json.gz
python Aetherion\scripts\a2_1_2_2a_3_0_populated_reference.py Aetherion\docs\evidence\A2_1_2_2A_3_0_fixtures\F04.json.gz --self-check
python Aetherion\scripts\a2_1_2_2a_3_0_populated_reference.py Aetherion\docs\evidence\A2_1_2_2A_3_0_fixtures\F04-late.json.gz --self-check
python Aetherion\scripts\a2_1_2_2a_3_0_populated_reference.py Aetherion\docs\evidence\A2_1_2_2A_3_0_fixtures\F05-compressed.json.gz
python Aetherion\scripts\a2_1_2_2a_3_0_populated_reference.py Aetherion\docs\evidence\A2_1_2_2A_3_0_fixtures\F05-delayed.json.gz
python Aetherion\scripts\a2_1_2_2a_3_1_fixture_source.py verify Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures
python Aetherion\scripts\a2_1_2_2a_3_1_preflight_manifest_integrity.py Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures Aetherion\docs\evidence\A2_1_2_2A_3_1_preflight
python Aetherion\scripts\a2_1_2_2a_3_2_segmented_evidence_tests.py
```

The seven CF1 fixtures all verified; F02 rejected 38 corruptions and F04/F04-late rejected two failure-evidence corruptions each (42 total). The accepted 43-vector and CP2 identity references passed. The source verifier checked all 45 CSVs, all 517 calendar dates and the frozen mappings/hashes. The semantic preflight rerun did not complete; the read-only manifest/segment integrity command passed and the prior accepted semantic report remains the baseline. The initial preparation's 667/667 Release regression and accepted TensorSpace T5 run remain preserved historical baselines, not R1 reruns. The historical 23-hour 12-minute incomplete F03 segmented attempt is not a pass and was not repeated. The R1 F03 equivalence completed in 87.217 seconds; this does not support an exact end-to-end speedup claim against the incomplete historical run.

## R1 handoff boundary and limitations (historical)

The R1 documentation closure ended on `main` and did not execute L01–L15. CP1 was assigned separately and is now complete on its draft branch pending architectural review. No total-process-memory guarantee is made, and cross-runtime trigonometric behavior remains bounded by the documented binary64 generation contract.

## A2.1.2.2a.3.2 CP1 execution and pilot closure

CP1 implemented direct populated evidence export from one completed C# logical experiment, a staged Python transport adapter, external content-addressed artifact publication, and independent verification against the frozen long-history definitions. Direct export equivalence passed for F02, F03, F04-late, and F05-delayed. The only long-history numerical executions were the authorized L01 baseline, L07 compressed-D180, and L12 delayed-D249 pilots; all three passed independent verification with 811 of 811 eligible configurations successful. Their complete identities, bundle digests, relative inventories, scientific checks, verification phases, and measured resource results are in [`cp1_pilot_validation_report.v1.json`](evidence/A2_1_2_2A_3_2_CP1/cp1_pilot_validation_report.v1.json). Complete populated bundles remain outside Git.

The 45-source/calendar integrity verification and all 45 frozen preflight identity/digest bindings passed. Only the three authorized pilot preflights were freshly recomputed. The independent semantic recomputation of all 45 preflight requests remains incomplete; the accepted prior semantic report remains authoritative. The full Release regression passed 667/667, the TensorSpace T5 verifier passed, all seven accepted CF1 fixtures and 42 corruption checks passed, and all 13 segmented validation cases passed. The measured-data estimate for the remaining 42 is explicitly an estimate, not a guarantee or authorization. Stop for architectural review; do not merge CP1, begin CP2, or execute the remaining 42 experiments.
