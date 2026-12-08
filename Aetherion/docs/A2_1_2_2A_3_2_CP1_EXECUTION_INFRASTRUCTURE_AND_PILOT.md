# A2.1.2.2a.3.2 CP1 — Execution Infrastructure and Long-History Pilot

**Status:** CP1 R1 is architecturally accepted and closed. Accepted R1 commit: `1f3a1db0ef7a884f4bcaf858db922ae3f3697131`. At the CP1 closure checkpoint, CP2 had not yet been authorized. CP2 was subsequently authorized and is now architecturally accepted and closed; see the [CP2 complete study](A2_1_2_2A_3_2_CP2_COMPLETE_SCIENTIFIC_STUDY.md).

## Baseline, authorization, and scope

CP1 starts from the architecturally accepted A2.1.2.2a.3.1 R1 baseline `d8a98a29da7267113bf42318427972337ee951a7`. The worktree was clean when the draft branch was created. Accepted production identity contracts, scientific definitions, resource ceilings, rolling-126 behavior, the TensorSpace T5 dependency, 45 frozen sources, 517-date calendar, 23-origin schedule, 45 authoritative preflight admissions, CF1 fixtures, and reference vectors were preserved.

Only the separately authorized pilot inventory ran, sequentially and with independent verification completed before the next pilot:

| Fixture | Variant | Scheduled origins | Configuration slots | Eligible and successful cells |
|---|---|---:|---:|---:|
| L01 | baseline | 23 | 368 | 271 / 271 |
| L07 | compressed-D180 | 23 | 368 | 270 / 270 |
| L12 | delayed-D249 | 23 | 368 | 270 / 270 |
| **Total** | | **69** | **1,104** | **811 / 811** |

Each logical experiment retained 1,872 aggregate records and 43,056 aggregate-origin associations. Together the pilots retained 5,616 aggregates and 129,168 associations. The other 42 fixtures were not executed. No preferred window or transformation is recommended; the fixture-specific checks below are protocol-conformance checks only.

## Direct populated C# export and publication

`LongHistoryPilotExecutionRunner` executes one complete logical experiment and reuses the accepted semantic projections in `WindowSensitivityValidationRunner`. It writes a bounded common evidence part, one ordered preflight/execution candidate-pair part for each origin, and the complete experiment-wide aggregate part. The complete numerical experiment is not split into per-origin executions and no monolithic experiment JSON is materialized. The accepted Python `create_bundle_from_parts_directory()` adapter validates those parts and invokes the segmented transport writer.

The writer stages all outputs and publishes only after all segment and manifest checks succeed. It preserves complete common, operation, origin, aggregate, scientific metric, comparison operand, support, population, and identity evidence. It rejects missing/reordered inventory and oversized content instead of truncating or summarizing it. Limits remain 128 MiB expanded per segment, 32 MiB compressed per segment, and 4 MiB for the manifest. The content-addressed directory is derived from the accepted segmented-manifest identity; it does not replace any scientific identity.

### CF1 direct-export equivalence

The direct C# populated export matched the accepted monolithic-to-segmented conversions for all required fixtures. All seven accepted CF1 fixtures and all 42 accepted corruption checks also passed.

| Fixture | Origins | Successful cells | Aggregates | Direct/converted segment bytes |
|---|---:|---:|---:|---|
| F02 | 1 | 16 | 1,872 | identical |
| F03 | 2 | 32 | 1,872 | identical |
| F04-late | 1 | 15 | 1,872 | identical |
| F05-delayed | 2 | 24 | 1,872 | identical |

Specification, preflight, execution-policy, numerical-result, result-content, aggregate and experiment identities, scientific metrics/support, population membership, aggregate operands/statistics and recoverable failure evidence were equivalent. The versioned per-fixture record is [`direct_csharp_cf1_equivalence.v1.json`](evidence/A2_1_2_2A_3_2_CP1/direct_csharp_cf1_equivalence.v1.json); the four total elapsed times were 40.592, 127.895, 36.392, and 69.417 seconds, respectively.

## Frozen inputs and independent verification

The source oracle verified all 45 frozen CSVs. The frozen calendar has 517 dates and digest `9bc40a62507b6cccd2afbcf47d6018ab847da653c43a2be2eef9fb9ea37463e6`. The preserved frozen preflight inventory has 45 admissions and 1,035 origin segments (1,013,285,516 compressed bytes; 15,508,785,665 expanded bytes). Its read-only integrity bindings were checked without rewriting any accepted artifact.

The 45-request independent semantic preflight rerun from R1 remains incomplete and is **not** reported as a completed semantic recomputation. For CP1, authoritative preflight was freshly run and independently recomputed for the three authorized pilots only; source/import, specification, preflight and candidate evidence matched the frozen manifest. All complete populated bundles passed transport verification and the independent scientific verifier, which reuses the accepted CF1 scientific checks and long-history frozen-input reference. Exact identity reconstruction is checked separately from the accepted numerical tolerance `1e-10 + 1e-11 * max(abs(actual), abs(reference))`.

### Pilot protocol checks

- **L01 baseline:** constant levels, exact zero residuals and differences, preserved undefined zero-denominator states, fitting/warm-up boundaries and early-origin population exclusions passed.
- **L07 compressed-D180:** compressed source-row mapping, scheduled-versus-physical coordinates, D180 event membership in rolling and expanding supports, derivative stencils and C01/C02/C03 support/comparison semantics passed.
- **L12 delayed-D249:** delayed observation exclusion before availability and later admission, D251/D272 support and warm-up membership changes, mixed trend/periodic/irregular characterization, and source/transformation context identities passed.

## Complete pilot identity inventory

All identities below were independently reconstructed and matched against the frozen request, completed logical result, and published manifest. The complete source/mapping evidence, per-origin evidence, aggregate operands, measured diagnostics, and verifier outcomes are retained in the external bundles; only reports and relative digests are committed.

| Identity | L01 baseline | L07 compressed-D180 | L12 delayed-D249 |
|---|---|---|---|
| Specification | `aetherion.a2.window-sensitivity-specification.v1:0d7899511abb588b8c6e76edf3c32030915e3d1b0948789d59f6fefaf37ca48c` | `aetherion.a2.window-sensitivity-specification.v1:e6f2c34b97eb0a5ebf589f4ce643fa3186654bc2afec20651576713130a0960b` | `aetherion.a2.window-sensitivity-specification.v1:d95fc44b94dac0878b2ed0aa033f454b3c1cc31e15e4b2843ce7966e7d5c3607` |
| Preflight | `aetherion.a2.window-sensitivity-preflight.v1:1536af50aafc42f788604bb80ecae7f06f658b66e0b9ede7de19f6560325c0f3` | `aetherion.a2.window-sensitivity-preflight.v1:db1c4bc6b48a54020ce8167ede75bf52ee2073af61374546770049c149ba549e` | `aetherion.a2.window-sensitivity-preflight.v1:104977fd4abdfad5ad6f0967ece3d4be29f23af695a3ccf2a37d13f1de4f9123` |
| Execution policy | `aetherion.a2.window-sensitivity-execution-policy.v1:0b13671c6e7fa10fb48798e69163afe5ea64a46867f7b0da8436d407ecc31d6f` | `aetherion.a2.window-sensitivity-execution-policy.v1:841e4e838dd1eed152353d5ad4646a6cf65478673869d8bb37445d8ff8d4573c` | `aetherion.a2.window-sensitivity-execution-policy.v1:88b31fda9e8844bf06de91dc3b86995863a65c343d27e4aa0f33c3491715cd38` |
| Numerical result | `aetherion.a2.window-sensitivity-numerical-result.v1:335d509aa33f3b8b927aa5c57fb3db21277ae197a1714dd393e77e91de4cb115` | `aetherion.a2.window-sensitivity-numerical-result.v1:154dbb037db35f7c41b576a56861d56bc476a73508382d04fb6235fb90aff8f2` | `aetherion.a2.window-sensitivity-numerical-result.v1:a495de57fc086331c80bb82dea7d40d3db2dfb8fb2b69d2ddb4782d9a847e8e1` |
| Result content | `aetherion.a2.window-sensitivity-result-content.v1:ffe023f66f315faba7a5f40f7983f55326648dac1fa80124c654cf05ef4adc07` | `aetherion.a2.window-sensitivity-result-content.v1:edbbc9cfdc0acc5caaddf79dcb98d31dfecb7811d3eb703cc58d0c9cf7ea767a` | `aetherion.a2.window-sensitivity-result-content.v1:764029fb9bc37128249b9ed0fed97d75cb00dcaf72b8ccd6bc41a765825171f8` |
| Aggregate evidence | `aetherion.a2.segmented-aggregate-evidence.v1:8a8cec1a0eb8f153a43188f5579515e82df457bd983d4b5516994879f6307778` | `aetherion.a2.segmented-aggregate-evidence.v1:2ed7eef9b12ae7993002468784c740e1287d79398ca3c66950b357dcbb8206f5` | `aetherion.a2.segmented-aggregate-evidence.v1:b34187bc90adde1619b91b581806960d8d346f863ec74fea097471b93a86ab4d` |
| Manifest | `aetherion.a2.segmented-manifest.v1:1725be8e5086da3c92e5eca536c9cd9d6edc512fd49c918b40c88ef127be7f38` | `aetherion.a2.segmented-manifest.v1:dfe1c003765f6836b6d6c4361129564090af75cff2586db59ee9ff1d37088dd6` | `aetherion.a2.segmented-manifest.v1:6e14cb8f8c2c762c7e9aaafeee67cade487d935bf22ee2d44c6d89efbfb38395` |
| Experiment | `aetherion.a2.segmented-cf1-experiment.v1:bc606e57bfe4a1d44e512db914ebc9e2e69bbc2bcd70a44eaca2ad6769b99d8e` | `aetherion.a2.segmented-cf1-experiment.v1:59b16f60b8c51e00b72ffd676e8fd52605889e6721fc837cda7a991c42193c01` | `aetherion.a2.segmented-cf1-experiment.v1:bc580744d19ed0e71f07f0007667b520ff9763dde302b46c0e3425db9d82e945` |

The corresponding full per-pilot validation records are [`L01`](evidence/A2_1_2_2A_3_2_CP1/L01_baseline_validation_report.v1.json), [`L07`](evidence/A2_1_2_2A_3_2_CP1/L07_compressed_d180_validation_report.v1.json), and [`L12`](evidence/A2_1_2_2A_3_2_CP1/L12_delayed_d249_validation_report.v1.json). The consolidated machine-readable report is [`cp1_pilot_validation_report.v1.json`](evidence/A2_1_2_2A_3_2_CP1/cp1_pilot_validation_report.v1.json); it includes the complete identity inventory, physical relative bundle inventories/digests, support/population and fixture conformance, and resource diagnostics.

## Resource and timing observations

All values are workstation observations, not guarantees. Millisecond production timings are shown as seconds. The independent-verifier column is end-to-end wall time; the bundle publication column includes transport verification. A separate standalone transport pass was also measured for L01 (450.239 s); it is not added twice to the full-study estimate.

| Pilot | Source import | Preflight | Numerical execution | Direct export | Parts packaging | Publication + transport verify | Independent verifier wall | Compressed evidence | Expanded evidence | Max segment compressed / expanded |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| L01 | 0.132 s | 8.892 s | 13.864 s | 2.845 s | 23.357 s | 461.443 s | 698.513 s | 57,989,941 B | 902,360,867 B | 4,269,253 / 65,723,059 B |
| L07 | 0.134 s | 9.253 s | 14.156 s | 2.888 s | 23.408 s | 464.382 s | 702.885 s | 58,211,095 B | 900,056,760 B | 4,263,690 / 65,739,005 B |
| L12 | 0.130 s | 9.029 s | 14.137 s | 3.052 s | 25.281 s | 501.198 s | 734.855 s | 85,266,710 B | 921,200,286 B | 6,292,147 / 67,302,131 B |

Each bundle has 25 segments. The largest populated segment remained below the accepted 32 MiB compressed / 128 MiB expanded limits. The verifier retained common operation evidence and the complete aggregate segment/inventory while processing one origin pair at a time. Candidate segment loads were bounded by the fixed verification phases and did not grow with aggregate-row count: 23 aggregate, 23 candidate-manifest, 139 identity, 23 population, and 91 semantic-phase loads. Per-phase cache hits/misses, compressed/expanded bytes processed, decompression/JSON parsing times, and phase timings are recorded in the machine-readable report.

Observed adapter invocations were 4,732 (L01), 4,771 (L07), and 4,771 (L12); corresponding TensorSpace reservations were 6,087, 6,121, and 6,121. TensorSpace operation-attempt counters were unavailable (`null`), not zero. Working-set snapshots before execution/after execution/after export were 257,695,744 / 665,559,040 / 1,492,733,952 bytes (L01), 268,849,152 / 672,108,544 / 1,738,141,696 bytes (L07), and 293,269,504 / 663,879,680 / 1,719,316,480 bytes (L12). Managed allocation deltas through export were 29,849,702,816, 35,484,281,232, and 30,097,907,960 bytes. These are measurements of selected counters; they do not prove a total-process-memory bound.

The three published bundles contain 201,467,746 compressed segment bytes and 2,723,617,913 expanded segment bytes. Actual measured artifact-root occupancy was 2,948,955,355 bytes: completed bundle files (including manifests) 201,563,892 bytes, status sidecars 11,995 bytes, staged C# parts/run reports 2,742,602,779 bytes, and authoritative import work store 4,776,689 bytes. Available disk space was 352,820,129,792 bytes before and 349,873,061,888 bytes after the pilots. The 100 GB planning recommendation is not a proven minimum. Local read-only file protection and digest checks are not cryptographic immutability, ACL protection, or guaranteed durable storage/backup.

### Estimate for the remaining 42 experiments

This is a simple min/mean/max extrapolation from the three observed pilot measurements, not a forecast guarantee or authorization to execute the remaining inventory:

| Measure for 42 experiments | Minimum-based | Mean-based | Maximum-based |
|---|---:|---:|---:|
| Compressed evidence | 2,435,577,522 B | 2,820,548,444 B | 3,581,201,820 B |
| Expanded evidence | 37,802,383,920 B | 38,130,650,782 B | 38,690,412,012 B |
| Sequential execution + export + packaging + publication/transport verification + independent verification | 50,779.954 s | 51,993.684 s | 54,082.681 s |

The estimate does not guarantee storage headroom, elapsed time, memory, or resource admission. No full-study process-memory guarantee is made.

## Validation inventory

- Direct C# populated CF1 export equivalence: 4/4 passed; all compared canonical segment bytes and identities matched.
- Accepted CF1 verifier fixtures: 7/7 passed; accepted corruption checks: 42/42 rejected.
- Segmented validation cases: 13/13 passed.
- New focused tests: artifact storage 6/6, transport-parts 4/4, pilot reference 4/4.
- Frozen source oracle: 45/45 sources and 517/517 calendar dates verified; frozen preflight integrity: 45 admissions and 1,035 segments verified.
- Authorized pilot preflight: 3/3 independently recomputed and matched to frozen identities; populated scientific verification: 3/3 independently verified.
- Accepted 43-vector and CP2 identity references passed.
- Release regression: `dotnet test Aetherion\Aetherion.slnx -c Release --no-restore` — 667 passed, 0 failed, 0 skipped (45.556 s): Research 134, Unit 254, Integration 279.
- TensorSpace T5 dependency verifier passed (26.408 s); focused tests 13 + 9 + 1 passed, 0 warnings/errors. The accepted TensorSpace source commit is `499e2dff34637386bdea82663d0871fe08fe6392`; its working tree was clean. The unavailable attempt counters remain null.

## Reproduction and artifact verification

Run from the Aetherion repository root. Set `$ArtifactRoot` to the external caller-configured artifact directory used for this run. Pilot numerical execution is **not** part of routine reproduction; rerunning a pilot requires separate authorization. These commands verify committed records and external bundles:

```powershell
$ArtifactRoot = 'D:\Aetherion-Cp1Artifacts' # replace with the configured external artifact root
python -B Aetherion\scripts\a2_1_2_2a_3_2_artifacts.py verify aetherion.a2.segmented-manifest.v1:1725be8e5086da3c92e5eca536c9cd9d6edc512fd49c918b40c88ef127be7f38 --artifact-root $ArtifactRoot
python -B Aetherion\scripts\a2_1_2_2a_3_2_artifacts.py verify aetherion.a2.segmented-manifest.v1:dfe1c003765f6836b6d6c4361129564090af75cff2586db59ee9ff1d37088dd6 --artifact-root $ArtifactRoot
python -B Aetherion\scripts\a2_1_2_2a_3_2_artifacts.py verify aetherion.a2.segmented-manifest.v1:6e14cb8f8c2c762c7e9aaafeee67cade487d935bf22ee2d44c6d89efbfb38395 --artifact-root $ArtifactRoot
python -B Aetherion\scripts\a2_1_2_2a_3_2_pilot_report.py --artifact-root $ArtifactRoot --source-directory Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures --preflight-directory Aetherion\docs\evidence\A2_1_2_2A_3_1_preflight --production-root $ArtifactRoot\staging --report-directory Aetherion\docs\evidence\A2_1_2_2A_3_2_CP1 --measurements $ArtifactRoot\cp1_measured_timings.v1.json --tensor-space-evidence $ArtifactRoot\TensorSpaceT5-CP1-evidence.json --output Aetherion\docs\evidence\A2_1_2_2A_3_2_CP1\cp1_pilot_validation_report.v1.json
python -B Aetherion\scripts\a2_1_2_2a_3_2_segmented_evidence_tests.py
python -B Aetherion\scripts\a2_1_2_2a_3_2_artifacts_tests.py
python -B Aetherion\scripts\a2_1_2_2a_3_2_transport_parts_tests.py
python -B Aetherion\scripts\a2_1_2_2a_3_2_pilot_reference_tests.py
dotnet test Aetherion\Aetherion.slnx -c Release --no-restore
```

The TensorSpace T5 verifier runs from the separate accepted TensorSpace checkout with its evidence path configured outside Git:

```powershell
.\scripts\Verify-TensorSpaceT5.ps1 -EvidencePath <artifact-root>\TensorSpaceT5-CP1-evidence.json
```

For traceability, the historical authorized pilot-run command shape was:

```powershell
dotnet run --project Aetherion\tools\Aetherion.ScientificValidation\Aetherion.ScientificValidation.csproj -c Release -- long-history-pilot Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures $ArtifactRoot\work\L01 $ArtifactRoot\staging\L01-production L01 baseline
python -B Aetherion\scripts\a2_1_2_2a_3_2_segmented_evidence.py create-parts $ArtifactRoot\staging\L01-production\parts $ArtifactRoot\staging\L01-bundle-staging
python -B Aetherion\scripts\a2_1_2_2a_3_2_artifacts.py publish $ArtifactRoot\staging\L01-bundle-staging --artifact-root $ArtifactRoot
python -B Aetherion\scripts\a2_1_2_2a_3_2_pilot_reference.py verify-pilot Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures Aetherion\docs\evidence\A2_1_2_2A_3_1_preflight $ArtifactRoot\bundles\<manifest-digest> $ArtifactRoot\staging\L01-production\production-run.v1.json --report Aetherion\docs\evidence\A2_1_2_2A_3_2_CP1\L01_baseline_validation_report.v1.json
python -B Aetherion\scripts\a2_1_2_2a_3_2_artifacts.py record-verification <manifest-identity> --artifact-root $ArtifactRoot --state independently-verified --report Aetherion\docs\evidence\A2_1_2_2A_3_2_CP1\L01_baseline_validation_report.v1.json
python -B Aetherion\scripts\a2_1_2_2a_3_2_artifacts.py verify <manifest-identity> --artifact-root $ArtifactRoot
```

The analogous L07 and L12 commands use their exact fixture/variant IDs, work/output directories, manifest identities, and reports listed above. These are execution traceability commands, not authorization to rerun: a future authorized pilot must finish the full publication and independent-verification gate before starting the next one.

The full semantic rerun for all 45 preflight requests remains an explicit limitation; do not treat source/preflight digest integrity as a completed semantic recomputation. Full populated bundles and the TensorSpace evidence remain outside Git. Only source fixtures, validation tooling, reports, digests and relative artifact inventories are retained in the repository.

## Disposition

CP1 closes the mandatory direct populated C# export and bounded-pilot condition. The subsequent R1 refinement is architecturally accepted and closed; the documentation-only closure merges this accepted draft into `main`. This acceptance does not authorize CP2 or execution of the remaining 42 experiments.

## CP1 R1 — Bounded verification and artifact-integrity closure

R1 started from `62ecec6c3b694d770c90885267c14db5121ca596` on the existing CP1 draft branch. It changes only Python validation tooling, tests, and documentation. No numerical pilot was rerun, and no published bundle, manifest, frozen source, frozen preflight, or scientific identity was changed.

The pilot-specific verifier now traverses origins sequentially. For each of 23 origins it reads one populated segment and one frozen preflight segment, checks candidate ordering and association, derives eligibility and attempted/successful/failed configuration counts, applies the fixture-specific checks, and releases the candidate trees. The largest transient state is three candidate trees (two populated plus the frozen preflight candidate during exact comparison); zero candidate trees are collected across origins or held after an origin. The regression uses weak references over all 23 origins. L07 retains 92 event-membership flags; L01 and L12 retain only compact outcome/conformance state. Exact source, frozen preflight, candidate, aggregate inventory, and aggregate-origin evidence checks remain enabled.

All three existing bundles were independently revalidated with the corrected verifier, then their report-bound artifact states were checked. Each corrected report has schema v2 and preserves the exact original experiment identities. Original v1 reports were not overwritten: the external status sidecars continue to bind each v1 report by SHA-256, while the new v2 report is added to an append-only, content-addressed revalidation ledger. The ledger records the report path/digest, manifest identity, and bundle-inventory digest. Revalidation requires the artifact to verify in its existing independently-verified state. Report JSON schema/success markers and all scientific identities are checked; report paths must resolve inside the repository and may not traverse symlinks. `verify` rechecks the bundle inventory and both the original and appended report bindings.

| Pilot | Manifest identity | Corrected verification seconds | Max transient candidate trees | Max sampled working set | Max process peak working set |
|---|---|---:|---:|---:|---:|
| L01/baseline | `aetherion.a2.segmented-manifest.v1:1725be8e5086da3c92e5eca536c9cd9d6edc512fd49c918b40c88ef127be7f38` | 710.809 | 3 | 281,378,816 B | 762,347,520 B |
| L07/compressed-D180 | `aetherion.a2.segmented-manifest.v1:dfe1c003765f6836b6d6c4361129564090af75cff2586db59ee9ff1d37088dd6` | 703.184 | 3 | 269,398,016 B | 763,985,920 B |
| L12/delayed-D249 | `aetherion.a2.segmented-manifest.v1:6e14cb8f8c2c762c7e9aaafeee67cade487d935bf22ee2d44c6d89efbfb38395` | 724.461 | 3 | 284,286,976 B | 779,194,368 B |

These are Windows sampled process-memory observations, not total-process-memory guarantees. The new [versioned R1 validation report](evidence/A2_1_2_2A_3_2_CP1/cp1_bounded_verification_R1_report.v1.json) contains the full three-experiment identity inventory, outcomes, segment sizes, memory samples, v1/v2 report hashes, and external revalidation-record hashes. The v1 reports and their original SHA-256 values remain historical evidence. No completed populated bundle was copied into Git.

The Python-only R1 test results are segmented validation 13/13 (187.289 s), transport-parts 4/4 (84.709 s), artifact storage 18/18 (6.274 s), and pilot reference 5/5 (0.331 s). The frozen source oracle passed for all 45 sources and 517 calendar dates; the frozen preflight integrity check passed all 45 identity bindings and 1,035 origin segments. All seven accepted CF1 fixture verifiers and all 42 corruption checks passed; the accepted 43-vector and CP2 identity references passed. The 667-test Release regression and TensorSpace T5 result above are preserved CP1 historical baselines and were not rerun because R1 changed only Python validation and documentation.

### R1 reproduction and append-only revalidation

Run the four Python suites, fixture checks, and frozen-input integrity checks from the repository root:

```powershell
python -B Aetherion\scripts\a2_1_2_2a_3_2_segmented_evidence_tests.py
python -B Aetherion\scripts\a2_1_2_2a_3_2_transport_parts_tests.py
python -B Aetherion\scripts\a2_1_2_2a_3_2_artifacts_tests.py
python -B Aetherion\scripts\a2_1_2_2a_3_2_pilot_reference_tests.py
python -B Aetherion\scripts\a2_1_2_2a_3_1_fixture_source.py verify Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures
python -B Aetherion\scripts\a2_1_2_2a_3_1_preflight_manifest_integrity.py Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures Aetherion\docs\evidence\A2_1_2_2A_3_1_preflight
python -B Aetherion\scripts\a2_1_2_2a_1_reference.py --self-check
python -B Aetherion\scripts\a2_1_2_2a_2_identity_reference.py --self-check
python -B Aetherion\scripts\a2_1_2_2a_3_0_populated_reference.py Aetherion\docs\evidence\A2_1_2_2A_3_0_fixtures\F01.json.gz
python -B Aetherion\scripts\a2_1_2_2a_3_0_populated_reference.py Aetherion\docs\evidence\A2_1_2_2A_3_0_fixtures\F02.json.gz --self-check
python -B Aetherion\scripts\a2_1_2_2a_3_0_populated_reference.py Aetherion\docs\evidence\A2_1_2_2A_3_0_fixtures\F03.json.gz
python -B Aetherion\scripts\a2_1_2_2a_3_0_populated_reference.py Aetherion\docs\evidence\A2_1_2_2A_3_0_fixtures\F04.json.gz --self-check
python -B Aetherion\scripts\a2_1_2_2a_3_0_populated_reference.py Aetherion\docs\evidence\A2_1_2_2A_3_0_fixtures\F04-late.json.gz --self-check
python -B Aetherion\scripts\a2_1_2_2a_3_0_populated_reference.py Aetherion\docs\evidence\A2_1_2_2A_3_0_fixtures\F05-compressed.json.gz
python -B Aetherion\scripts\a2_1_2_2a_3_0_populated_reference.py Aetherion\docs\evidence\A2_1_2_2A_3_0_fixtures\F05-delayed.json.gz
```

The seven CF1 fixtures plus 38 F02 and two each F04/F04-late corruption checks are run by those commands. To independently revalidate an existing pilot without rerunning numerical execution, run the following against the existing bundle and production-run report. These output files are temporary and do not replace the committed historical reports:

```powershell
$TempRoot = Join-Path $env:TEMP 'Aetherion-CP1-R1-revalidation'
New-Item -ItemType Directory -Force $TempRoot | Out-Null
python -B Aetherion\scripts\a2_1_2_2a_3_2_pilot_reference.py verify-pilot Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures Aetherion\docs\evidence\A2_1_2_2A_3_1_preflight $ArtifactRoot\bundles\1725be8e5086da3c92e5eca536c9cd9d6edc512fd49c918b40c88ef127be7f38 $ArtifactRoot\staging\L01-production\production-run.v1.json --report (Join-Path $TempRoot 'L01.json')
python -B Aetherion\scripts\a2_1_2_2a_3_2_pilot_reference.py verify-pilot Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures Aetherion\docs\evidence\A2_1_2_2A_3_1_preflight $ArtifactRoot\bundles\dfe1c003765f6836b6d6c4361129564090af75cff2586db59ee9ff1d37088dd6 $ArtifactRoot\staging\L07-production\production-run.v1.json --report (Join-Path $TempRoot 'L07.json')
python -B Aetherion\scripts\a2_1_2_2a_3_2_pilot_reference.py verify-pilot Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures Aetherion\docs\evidence\A2_1_2_2A_3_1_preflight $ArtifactRoot\bundles\6e14cb8f8c2c762c7e9aaafeee67cade487d935bf22ee2d44c6d89efbfb38395 $ArtifactRoot\staging\L12-production\production-run.v1.json --report (Join-Path $TempRoot 'L12.json')
```

To append a successful report for an already verified artifact, copy it into a new repository-relative report path, then run `a2_1_2_2a_3_2_artifacts.py record-revalidation <manifest-identity> --artifact-root $ArtifactRoot --report <repository-relative-report-path>` and run `artifacts.py verify` again. The three CP1 R1 revalidation records already exist; do not repeat those exact report digests. Never overwrite the historical v1 report or an existing revalidation record. The original bundle/status association and v1 report digest are preserved; generated or failed-verification artifacts cannot be promoted by revalidation.

## CP1 R1 — Architectural acceptance and closure

The architect accepted CP1 R1 with no further refinement. The accepted inventory is three completed logical experiments, 69 scheduled origins, 1,104 configuration slots, 811 eligible and successful configurations, 5,616 aggregate records, and 129,168 aggregate-origin associations. All three populated bundles were independently revalidated; direct populated C# exporter equivalence passed all four required fixtures. No pilot was numerically rerun during R1.

F1 closure is the sequential origin-major verifier: each of the 23 populated and 23 frozen-preflight origin segments is loaded once per pilot-specific pass; at most three complete candidate trees are transiently materialized, and zero complete candidate trees are retained across origins. Fixture checks retain only compact state, independently reconstruct eligibility and attempted/successful counts, and verify exact aggregate and aggregate-origin inventories. The 23-origin weak-reference regression passed. The measured memory and elapsed-time observations above are observations, not total-process-memory guarantees.

F2 closure requires recognized successful independent reports bound to the bundle's identities, report digests and repository-contained paths; it validates lifecycle state and bundle inventory digests and retains append-only content-addressed revalidation records. The original CP1 v1 reports and corrected R1 v2 reports are preserved. Published bundles, manifest identities, source and preflight evidence, and scientific result identities were not changed. Application-level append-only records and local filesystem protections are not tamper-proof audit storage or guaranteed durable backup.

Fresh R1 verification passed: 3/3 existing pilot bundles; artifact storage 18/18; pilot reference 5/5; segmented validation 13/13; transport-parts 4/4; CF1 fixtures 7/7; CF1 corruption checks 42/42; frozen source verification 45/45; frozen calendar verification 517/517; frozen preflight integrity for 45 admissions and 1,035 origin segments; the accepted 43-vector reference; and the CP2 identity reference. The 667-test Release regression (667 passed, zero failed or skipped) and accepted TensorSpace T5 verification are preserved historical CP1 baselines, not fresh R1 runs. The all-45-request semantic preflight rerun remains incomplete and is an explicit limitation.

### CP2 restart requirements recorded at CP1 closure

At CP1 closure, future CP2 was required to create a deterministic inventory of the remaining 42 experiments with exact frozen source and preflight associations; execute and independently verify experiments sequentially; and write durable per-experiment completion records. Before skipping a completed experiment, verify its existing artifact and verification-report bindings. Restart at the first incomplete inventory item. Stop on any unexpected scientific, identity, admission, or resource failure, preserving failed and interrupted evidence; do not silently retry over or replace historical evidence. Keep complete numerical evidence outside Git, use bounded segmented verification, and preserve accepted scientific identity schemas and resource ceilings. Generalizing pilot-specific execution and verification tooling belonged to CP2. These were requirements only at that time; CP2 was subsequently authorized and completed as documented below.

## CP2 Gate A R1 — byte compatibility and artifact revalidation (historical pre-acceptance snapshot)

CP2 R1 preserved the three CP1 numerical bundles and verified all three sequentially against their original v1 report, corrected R1 v2 report, revalidation ledger, manifest, content inventory, scientific identities, and frozen source/preflight associations. Each existing bundle remains independently verified; no CP1 numerical execution was repeated. See the [versioned CP2 Gate A R1 report](evidence/A2_1_2_2A_3_2_CP2/gate_a_r1_verification.v1.json) and [complete experiment inventory](evidence/A2_1_2_2A_3_2_CP2/complete_experiment_inventory.v1.json).

The R1 exact-byte audit attributed twelve prior working-copy mismatches solely to Windows `core.autocrlf=true` LF-to-CRLF conversion. Scoped repository attributes now preserve canonical bytes, and all affected files were restored from committed Git blobs without altering report or artifact digests. Current working bytes match the original CP1 report bindings. The original failed CP2 Gate A report remains historical and unchanged. At this report snapshot, R1 internal verification had passed, architectural acceptance was pending, and Gate B was blocked. The architect subsequently accepted R1 and authorized Gate B; the all-45 preparation semantic-preflight batch rerun remains a separate historical limitation.

### Subsequent CP2 disposition

The later Gate A R1 acceptance authorized CP2 Gate B. Gate B completed all 42 remaining frozen experiments sequentially and independently verified the full 45-entry study while preserving these three CP1 numerical results and their original/corrected reports and revalidation records. The complete CP2 inventory, final evidence matrix, resource observations, and current retention requirements are in the [CP2 architectural closure](A2_1_2_2A_3_2_CP2_COMPLETE_SCIENTIFIC_STUDY.md). This addendum does not alter any CP1 numerical or historical evidence. CP2 is now architecturally accepted and closed; 2a.3.3 awaits separate authorization.
