# A2.1.2.2a.3.1 — Long-History Study Preparation

**Status:** inputs, authoritative preflight and independent source/preflight verification are complete. Segmented transport corruption checks passed, but the full monolithic/segmented equivalence test is unresolved because the F03 reference verification exceeded 23 CPU hours. This is not a full validation acceptance. The milestone does not execute the L01–L15 numerical study and reports no scientific conclusions.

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

## Segmented CF1 evidence validation

The versioned validation-only transport specification is `A2_1_2_2A_3_1_SEGMENTED_EVIDENCE_TRANSPORT.md`. It preserves the accepted CF1 semantic evidence schema and scientific experiment as one logical experiment, while using a common segment, one bounded segment per ordered origin, and a complete experiment-wide aggregate segment. The full operation inventory, all 1,872 aggregate records and origin-value associations, and accepted numerical-result/result-content identity inputs remain required. Segment digests provide transport integrity only and are never substituted into accepted identities.

Each segment remains subject to the existing 32 MiB compressed and 128 MiB expanded limits; the manifest is capped at 4 MiB. Oversized or incomplete evidence is rejected, never truncated. Verification reuses accepted CF1 semantic functions, streams one origin pair through a lazy cache, reconstructs the complete experiment identities and aggregate denominators/statistics across boundaries, and does not concatenate all expanded origin segments into a monolithic JSON document. The verifier retains shared and aggregate evidence plus the current origin pair and compact reconstruction state. These are logical evidence bounds, not a total-process-memory guarantee.

The equivalence/corruption suite uses accepted, unchanged fixtures F02, F03, F04-late and F05-delayed, and checks specification, preflight, execution-policy, numerical-result, result-content, support/population and aggregate equivalence. Corruptions cover missing, duplicate, reordered, unexpected, digest-invalid, truncated and oversized segments; incorrect candidate association; hash-consistent semantic changes to aggregate operands; and incorrect aggregate/complete-experiment identities. Six of seven test methods completed and passed, including the targeted corruption and one-pair-cache checks. The seventh method performs monolithic/segmented equivalence across all four fixtures; it reached F03 after the F02 subtest but did not complete. Its Python process was stopped after 23 hours 12 minutes elapsed (about 23 hours of CPU) without an assertion result. F03 did not produce a pass, and F04-late/F05-delayed equivalence was not reached. Therefore the segmented equivalence requirement remains an explicit validation blocker; no full segmented-suite pass is claimed.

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

The source generator suite passed 6 tests. The scientific validation tool built with 0 warnings and 0 errors; the full Release regression passed 667 tests (254 Unit, 279 Integration, 134 Research; 0 failed, 0 skipped). The accepted TensorSpace T5 verifier passed; its focused checks passed 13 Unit, 9 Integration and 1 execution test. The accepted 43-vector reference, CP2 identity reference, all seven accepted CF1 fixture verifiers and all 42 accepted CF1 corruption checks passed. These checks are recorded as passed in the prior validation output for this draft. The segmented suite invocation and its incomplete status are recorded above; its exit code was `-1` when the long-running F03 check was stopped. Do not interpret that as a pass.

## Handoff boundary and limitations

This milestone ends after immutable source/calendar/schedule/preflight inputs and validation-only segmented transport have been verified and committed to the draft branch. It does not execute L01–L15; it makes no scientific claim or recommendation. Do not merge this branch or begin A2.1.2.2a.3.2 before separate architectural review and authorization. No total-process-memory guarantee is made, and cross-runtime trigonometric behavior remains bounded by the documented binary64 generation contract.
