# Aetherion A2.1.2.2a.3.2 CP2 — Complete Scientific Study

**Disposition:** Gate A R1 and Gate B are architecturally accepted; CP2 is complete and closed as of 2026-12-08. The next milestone is 2a.3.3, which requires separate architectural authorization. No 2a.3.3 interpretation is included here.

## Scope and accepted baseline

CP2 continued on `draft/A2.1.2.2a.3.2-CP2`. Its accepted starting baseline was `5ac3d3c4a9782aa350ac8cf377c7bb7c7dba4a47`; the accepted tested implementation revision is `035fc8309c517236053e8880a2fdf21c0a8fc154`. The Gate B evidence commits were `484eab6f4ad2a8ad68f88bc599b4bc065b4b08be` and `307808fd1ee74534673e3db08b6ece462af13bda`. The closure documentation started from the clean `307808f` branch HEAD.

Gate A R1 closed findings F1-F4: exact-byte evidence checkout compatibility; process-held single-writer locking; unified completion and recovery reconciliation; and tested implementation/build provenance. The architect accepted Gate A R1 on 2026-12-07 at 08:08:12 -08:00 (acceptance commit `3fe9c0bc4db3d36de50eec7dc5c6e876c3aa003b`) and authorized Gate B. The accepted R1 report is bound by SHA-256 `30b738bede64eb46d7a37b393d5057f45c131d89732e706df3c3b85f15d75a3f`; the original failed Gate A report remains unchanged with SHA-256 `da75153f8b6ce4dda18df554cb4700d25ea95926bccb15355a9e0941f06bc2d1`. The 25-tooling-digest inventory and CP1 bindings are in the R1 and Gate B reports. The accepted implementation, scientific identities, resource ceilings, rolling-126 behavior, and TensorSpace T5 dependency baseline were preserved. A diff from the tested implementation revision to the CP2 closure starting HEAD contains documentation/evidence changes only; it contains no implementation changes.

This document is a documentation-only closure. No source, validation tooling, tests, TensorSpace code, scientific identity, historical report, or populated numerical segment was changed. No numerical experiment was repeated during closure.

## Frozen inventory and execution history

The authoritative deterministic inventory is [`complete_experiment_inventory.v1.json`](evidence/A2_1_2_2A_3_2_CP2/complete_experiment_inventory.v1.json), SHA-256 `b359f5fda3c78f8ab23e128f55710ecc643613c60490cfa6d104ca4198e0a0e7`. It binds 15 frozen families, 45 exact fixture/variant requests, the 517-session calendar, 45 preflight admissions, and 1,035 frozen preflight origin segments.

| Family | `baseline` | `compressed-d180` | `delayed-d249` |
|---|---|---|---|
| L01 | CP1 preserved | CP2 new | CP2 new |
| L02 | CP2 new | CP2 new | CP2 new |
| L03 | CP2 new | CP2 new | CP2 new |
| L04 | CP2 new | CP2 new | CP2 new |
| L05 | CP2 new | CP2 new | CP2 new |
| L06 | CP2 new | CP2 new | CP2 new |
| L07 | CP2 new | CP1 preserved | CP2 new |
| L08 | CP2 new | CP2 new | CP2 new |
| L09 | CP2 new | CP2 new | CP2 new |
| L10 | CP2 new | CP2 new | CP2 new |
| L11 | CP2 new | CP2 new | CP2 new |
| L12 | CP2 new | CP2 new | CP1 preserved |
| L13 | CP2 new | CP2 new | CP2 new |
| L14 | CP2 new | CP2 new | CP2 new |
| L15 | CP2 new | CP2 new | CP2 new |

The first remaining experiment, L01/compressed-d180, passed the controlled `--stop-after-experiment 1` checkpoint. Before restart, the same ledger recognized all three CP1 experiments and that checkpoint as complete, with L01/delayed-d249 next. The real `run --resume --stop-after-experiment 1` invocation processed that next experiment exactly once; the next incomplete entry afterward was L02/baseline. The first checkpoint was not repeated. The full sequential invocation completed the remaining 40 entries, with one logical experiment at a time.

The complete per-experiment scientific identity, source/preflight association, outcome, artifact digest, independent report, and evidence-file inventory is referenced in [`gate_b_completion.v1.json`](evidence/A2_1_2_2A_3_2_CP2/gate_b_completion.v1.json). Its `experimentResults` array and the 42 committed independent reports are the detailed result record; this document does not duplicate those identity inventories.

## Outcome reconciliation

| Inventory | Experiments | Origins | Configuration slots | Eligible / attempted / successful | Ineligible | Failed configurations | Aggregate records | Aggregate-origin associations |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Preserved CP1 | 3 | 69 | 1,104 | 811 / 811 / 811 | 293 | 0 | 5,616 | 129,168 |
| New CP2 | 42 | 966 | 15,456 | 11,354 / 11,354 / 11,354 | 4,102 | 0 | 78,624 | 1,808,352 |
| **Complete study** | **45** | **1,035** | **16,560** | **12,165 / 12,165 / 12,165** | **4,395** | **0** | **84,240** | **1,937,520** |

Each experiment had 23 scheduled origins, 368 configuration slots, 1,872 aggregate records, and 43,056 aggregate-origin associations. There were 42 new CP2 attempts, all completed and independently verified; there were zero failed or interrupted experiment attempts. Ineligible configurations are expected excluded slots, not execution failures. The 41 attempts marked as belonging to a resumed study invocation reflect the explicit study-resume mode, not interrupted attempts.

The complete study verification returned `complete: true`, 45 verified experiments, the exact structural totals above, 12,165 attempted and successful configurations, zero failed configurations, and ledger SHA-256 `611874c814793b7181b23648441c90d03c57d95a03bceb4b5e639ae40febab04`.

## Independent scientific verification and CP1 preservation

All 42 new runs have committed independent reports. The accepted bounded verifier independently checked frozen source values/mappings, calendar and availability, origin schedule, point-in-time admission, fitting and warm-up supports, prospective targets, eligibility/outcomes, transformed levels/residuals/differences, scalar and series metrics, C01/C02/C03 comparisons, endpoint/stencil support, transformation context identities, populations, aggregate operands/statistics, and scientific identity reconstruction. The numerical tolerance remained `1e-10 + 1e-11 * max(abs(actual), abs(reference))`; identity, provenance, support and status checks remain exact and separate.

Baseline, compressed-D180 and delayed-D249 conformance were checked against their frozen definitions. Baseline retained the complete scheduled history and accepted availability evidence. Compressed-D180 retained the missing scheduled observation and verified physical-row/eligible-coordinate mapping, fitting and warm-up membership, and derivative/comparison stencils without a fabricated replacement. Delayed-D249 verified exclusion before the accepted availability cutoff, subsequent admission, changed fitting/warm-up membership, and source/transformation context associations. No preferred window or transformation was selected. Each new experiment had zero unexpected configuration failures. The final complete verifier rechecked all 45 completion records, artifact inventories, and report bindings.

The three accepted CP1 experiments remain unchanged: L01/baseline, L07/compressed-d180, and L12/delayed-d249. Their original v1 reports, corrected R1 v2 reports, append-only revalidation records, manifests and artifact associations are preserved. No CP1 numerical rerun occurred. CP1 bundles and historical reports are referenced in the [CP1 record](A2_1_2_2A_3_2_CP1_EXECUTION_INFRASTRUCTURE_AND_PILOT.md) and its versioned evidence directory.

## Final verification matrix

| Requirement | Evidence and provenance | Disposition |
|---|---|---|
| Gate A R1 Python validation | [`gate_a_r1_verification.v1.json`](evidence/A2_1_2_2A_3_2_CP2/gate_a_r1_verification.v1.json): 73 tests passed (study 26, artifacts 19, pilot reference 5, segmented evidence 13, transport parts 4, fixture source 6). Fresh for Gate A R1; not rerun for this documentation-only closure. | Inherited; valid because implementation did not change. |
| CF1 fixture and corruption verification | Gate A R1 evidence records all 7 fixture verifiers and all 42 corruption checks passing. | Inherited; not represented as a fresh closure run. |
| Accepted references and frozen inputs | Gate A R1 records the 43-vector reference, CP2 identity reference, 45/45 frozen sources, 517/517 calendar dates, and 45 admissions/1,035 preflight segments. The final study verifier revalidated the complete frozen associations. | Gate A results inherited; frozen integrity also exercised by fresh complete-study verification. |
| CP1 report/artifact bindings | Three of three CP1 bundles, original and revalidation report bindings passed sequential checks; final study verification recognizes their preserved completions. | Fresh binding verification; no CP1 numerical rerun. |
| Gate B execution and science | 42 new sequential experiments, 42 passing independent reports; same-ledger checkpoint/restart proof and 45-entry reconciliation are in the versioned CP2 evidence. | Fresh; complete. |
| Full-study artifact/report reconciliation | `a2_1_2_2a_3_2_study.py verify` passed: all 45 entries and exact totals, including zero failures. | Fresh after Gate B evidence was committed. |
| Final Release regression | 254 Unit, 279 Integration, and 134 Research tests passed; total 667, zero failures/skips. | Fresh after the scientific study. |
| TensorSpace T5 dependency verification | Accepted source `499e2dff34637386bdea82663d0871fe08fe6392`; evidence at `D:\Aetherion-Cp1Artifacts\status\cp2_gate_b_tensor_space_t5.v1.json`, SHA-256 `40eb9ebf026613999ef4315cccccf52af246ff162e2decda9b9eea207b6df305`. | Fresh after the final Release regression. |

Gate A R1's 667-test regression and TensorSpace T5 evidence remain their own historical results; the final post-study regression and T5 verification above are separate fresh runs. The final regression used a shared custom TRX filename; VSTest warned it was overwritten across solution projects. The per-project console summaries are authoritative. The last TRX is not complete solution-wide evidence. Future runs must use distinct project-specific or automatically generated TRX filenames. Test tooling was not changed.

## Resource and timing observations

Planning values below are estimates, not requirements or guarantees. Actual evidence totals are measured from the 42 independent reports and production records.

| Measure for the 42 new experiments | Planning estimate | Observed | Difference |
|---|---:|---:|---:|
| Compressed evidence | 2,820,548,444 B | 2,936,271,269 B | +115,722,825 B |
| Expanded evidence | 38,130,650,782 B | 38,298,840,604 B | +168,189,822 B |
| Production parts (expanded) | 38,396,438,906 B | 38,564,252,238 B | +167,813,332 B |

The maximum compressed segment was 6,307,367 bytes; the maximum expanded segment was 67,344,794 bytes. The accepted ceilings remain 32 MiB compressed, 128 MiB expanded, and 4 MiB manifest. No resource ceiling was increased.

| Cumulative measured stage | Observed |
|---|---:|
| Authoritative preflight | 405.94 s |
| Numerical execution | 662.61 s |
| Direct segmented export | 138.72 s |
| Source import | 6.00 s |
| Independent verification | 30,496.91 s |

These are sums of recorded per-experiment stages, not end-to-end orchestration elapsed time. Total orchestration wall time was not separately measured. A single study-wide peak process-memory measurement, a guaranteed process-memory bound, peak temporary staging consumption attributable solely to Gate B, and maximum manifest size across the study are unavailable; they are not estimated retrospectively. Per-experiment process snapshots remain in their reports. Production records leave the observed TensorSpace operation-attempt count unavailable/null; it is not assumed to be zero. No total-process-memory guarantee is claimed.

The resource monitor sampled 2,616 times from 2026-12-07T16:36:10.8347926Z to 2026-12-08T14:24:58.8745708Z. D: free space moved from 349,804,564,480 B to 308,266,450,944 B (a 41,538,113,536 B observed reduction). C: free space moved from 166,492,286,976 B at start to 163,603,116,032 B at end, with a recorded minimum of 161,385,861,120 B. These are volume observations over the monitor interval, not a precise attribution of every byte to CP2. The sample CSV remains at `D:\Aetherion-Cp1Artifacts\status\cp2_gate_b_disk_samples.v1.csv`, SHA-256 `af20e55ad339b4bf01e01a2cd99615d8bbeebe4eb7451eb385965474940bce5f`.

At closure, the artifact-root directory measurements were 3,139,181,173 B under `bundles`, 38,592,136,984 B under `study/attempts`, 2,742,602,779 B under `staging`, and 4,776,689 B under `work`. The staging and work directories include pre-existing CP1/validation evidence; these totals are not all newly consumed CP2 space. No production parts, staging evidence, or historical records were deleted.

The final Release build did not change the scientific-validation assembly: its SHA-256 remained `a1edf81817e5c51a90516b67d1d89fc77ed55419aa56e823580871b0cc6a3bc1`. TensorSpace runtime assemblies remained at accepted hashes `d8aac149904e9634299d1e8a69f982fc65c13f3989cebef225caa506f0620525` and `3923a46537755c9d260e3b6be28d357b697f9f76a719a88891a74b2469e9c3d7`. Final verification rebuilt test assemblies; their digests are recorded separately from the unchanged scientific-validation executable:

| Test assembly | Before final verification | After final verification |
|---|---|---|
| UnitTests | `59b885deeddfd4a23b01da008388a6ad5c806ca610a61987c1b5bd2c78e1dd56` | `5db945ed52b3ba702cc15f58bfafdcfca4f3f9b409bf9edea0027ea7b10b9eb4` |
| IntegrationTests | `f63ac5f28bcd8d0459c81b69e6c1be0b5035843c723810bcce94638b028d152a` | `5c843fac5c6efa6944bd026e6496bbbb4d3bd468ce9bb025d7850bc20b191b89` |
| ResearchTests | `dfc27dd4c441a6e69ce7c7c3fffe8410c757e15e8f49f5b5b6163419990193ff` | `34792f35dcdeb08597a8f0e6c242cd09178464c675c751f67e131d83e5ec8e47` |

The versioned Gate B report binds these test-assembly digests to the regression/T5 verification, separate from the study executable.

## Evidence retention and reproduction

The authoritative external artifact root is `D:\Aetherion-Cp1Artifacts`; the single durable ledger is `D:\Aetherion-Cp1Artifacts\study\cp2_study_ledger.v1.json` with the digest above. Retain all 45 populated bundles, all 42 production attempt records, the three original CP1 artifacts and reports, their revalidation records, and existing production parts/staging data. Compact manifests, relative artifact inventories, production-run records and independent reports are committed under `evidence/A2_1_2_2A_3_2_CP2/`; populated segments remain outside Git.

From the repository root, the accepted commands are:

```powershell
$Source = 'Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures'
$Preflight = 'Aetherion\docs\evidence\A2_1_2_2A_3_1_preflight'
$ArtifactRoot = 'D:\Aetherion-Cp1Artifacts'
$Ledger = 'D:\Aetherion-Cp1Artifacts\study\cp2_study_ledger.v1.json'
$GateAReport = 'Aetherion\docs\evidence\A2_1_2_2A_3_2_CP2\gate_a_r1_verification.v1.json'
$ReportDirectory = 'Aetherion\docs\evidence\A2_1_2_2A_3_2_CP2\independent_reports'

# Read-only whole-study reconciliation; may take several hours.
python -B Aetherion\scripts\a2_1_2_2a_3_2_study.py verify $Source $Preflight $ArtifactRoot $Ledger

# Historical first-experiment checkpoint and actual same-ledger restart forms.
# These are recorded commands, not authorization to repeat a completed study.
python -B Aetherion\scripts\a2_1_2_2a_3_2_study.py run $Source $Preflight $ArtifactRoot $Ledger $GateAReport $ReportDirectory --stop-after-experiment 1
python -B Aetherion\scripts\a2_1_2_2a_3_2_study.py run $Source $Preflight $ArtifactRoot $Ledger $GateAReport $ReportDirectory --resume --stop-after-experiment 1

# Full sequential continuation/resume form; use only for authorized recovery.
python -B Aetherion\scripts\a2_1_2_2a_3_2_study.py run $Source $Preflight $ArtifactRoot $Ledger $GateAReport $ReportDirectory --resume

# Recorded final regression and TensorSpace verification commands.
dotnet test Aetherion\Aetherion.slnx --configuration Release --no-restore -m:1 --verbosity minimal --logger 'trx;LogFileName=cp2_gate_b_release_regression.trx' --results-directory D:\Aetherion-Cp1Artifacts\status\cp2_gate_b_release_regression
.\scripts\Verify-TensorSpaceT5.ps1 -EvidencePath D:\Aetherion-Cp1Artifacts\status\cp2_gate_b_tensor_space_t5.v1.json
```

The final regression TRX caveat above applies to the recorded custom filename. Future runs must avoid collisions. The external artifact root is local filesystem storage, not a backup or tamper-proof archive. Create and verify an independent backup before cleanup, migration, or other lifecycle changes. No backup or cleanup was performed in CP2 closure.

## Limitations and transition to 2a.3.3

- The separate all-45 preparation semantic-preflight batch rerun remains an incomplete historical item. The complete experiment execution used fresh authoritative preflight and identity reconciliation for its experiments; the historical batch report is not rewritten or represented as a fresh batch result.
- Total orchestration wall time, a study-wide peak process-memory bound, and Gate-B-only peak staging consumption were not separately measured.
- Local artifact storage and append-only application records are not a tamper-proof archive or guaranteed backup.
- No preferred training window or transformation, real-market conclusion, predictive model, or 2a.3.3 scientific interpretation is produced here.

2a.3.3 is the next milestone, pending separate architectural authorization. Before that work, verify and back up the external artifact root and ledger. Any interpretation must use the accepted 45-experiment evidence and identities, preserve historical reports, and remain within its separately authorized scientific scope. CP2 is closed; do not merge this draft into `main` before final architectural closure review.