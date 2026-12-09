# Aetherion A2.1.2.2a.3.3 CP1 — Scientific Evidence Extraction

**Disposition:** implementation and extraction are complete on `draft/A2.1.2.2a.3.3-CP1`; stop for architectural review. This draft is not merged and does not begin CP2. It prepares reusable scientific evidence and makes no scientific conclusions.

## Baseline, scope, and preservation

The draft started from clean `main` revision `2f52db6fb046a7274a68dd4938ca7ac69b5743d6`. The accepted CP2 study remains the sole production evidence input. Its authoritative ledger is `D:\Aetherion-Cp1Artifacts\study\cp2_study_ledger.v1.json`, SHA-256 `611874c814793b7181b23648441c90d03c57d95a03bceb4b5e639ae40febab04`; accepted study identity is `66e634c14a1a52f5efe729baf667e12491360d764df4f74b27eb6c4e256673b9`. The accepted complete inventory is SHA-256 `b359f5fda3c78f8ab23e128f55710ecc643613c60490cfa6d104ca4198e0a0e7`; the CP2 completion report is SHA-256 `4f0c303dc7d595b444e55850c01f7990b937e880a447075a8ed5da6770b4f20d`.

All 45 completion records and their manifest/report bindings were checked read-only through the accepted ledger/artifact verification path. The full extraction then read the accepted common, origin, and aggregate segments using the existing segmented readers, checking each exact segment digest. This is artifact/identity validation, not a rerun of the full independent semantic science-verification campaign. The previous all-45 semantic preflight rerun limitation remains explicit in the accepted CP2 record and is not represented as completed here.

The inventory preserves all 15 frozen signal families and three variants per family: 3 CP1 pilots (L01/baseline, L07/compressed-d180, L12/delayed-d249) and 42 CP2 experiments. No accepted evidence was deleted, migrated, rewritten, or copied. The authoritative artifact root is external to Git. No independently verified backup was available; local D: storage is not a backup. The derived output is also not a backup. No copy to another device was made; product-owner approval is required before doing so. This limitation must be resolved before artifact migration or cleanup.

## Architecture and publication

The research-only Python CLI is `Aetherion/scripts/a2_1_2_2a_3_3_extraction.py`. It reuses the accepted fixture/preflight, ledger/artifact, and segmented transport readers; it does not call the production numerical workflow. It validates source, ledger, experiment, manifest, report, and segment associations, then traverses experiments and origin segments in deterministic ledger/schedule order. Candidate segments are loaded sequentially; the maximum simultaneously retained candidate trees observed was one. Each experiment is reconciled once for all output datasets rather than reread for each metric or comparison.

Outputs are written to a staging directory and published only after selected experiments and expected inventories reconcile. Publication requires a destination that does not already exist. On failure, staged writers/directories are cleaned and no successful destination is published. Accepted bundles remain read-only. CSV uses UTF-8, LF, invariant serialization, explicit `\N` nulls, and JSON-encoded values for exact decimal/binary64 evidence. Undefined, unavailable, zero, and null remain distinct. Binary64 values retain accepted hexadecimal bit patterns and round-trip decimal strings.

The full derived tables and full extraction manifest/report remain outside Git at the configured derived-output root (observed run: `D:\Aetherion-Cp1Derived\complete`). The committed [compact manifest](evidence/A2_1_2_2A_3_3_CP1/derived_extraction_manifest.v1.json) binds the full external manifest by SHA-256 and records every committed dataset's digest, size, and row count. The compact [extraction report summary](evidence/A2_1_2_2A_3_3_CP1/extraction_report_summary.v1.json) binds the external report; the bounded [representative sample](evidence/A2_1_2_2A_3_3_CP1/representative_sample.v1.json) contains selected pilot evidence only. These derived identities are separate from accepted production identities and exclude machine-specific paths and volatile timestamps.

## Dataset schemas

The authoritative versioned column definitions and status/role rules are in [derived_extraction_schema.v1.json](evidence/A2_1_2_2A_3_3_CP1/derived_extraction_schema.v1.json). CSV tables are compact and row-oriented; detailed series/operand evidence remains in the accepted segmented bundles and is retrieved selectively through D09.

| Dataset | File / interface | Evidence retained |
|---|---|---|
| D01 | `D01_experiment_inventory.csv` | Fixture/variant; frozen source checksum and dataset fingerprint; specification, preflight, numerical-result, content, aggregate, manifest and independent-report identities; per-experiment outcome counts. |
| D02 | `D02_origin_configuration_inventory.csv` | Every scheduled-origin/configuration slot, including ineligible slots; scheduled session, physical source row, eligible-observation coordinate, cutoff, window/transform, execution/eligibility, exclusion, fitting/warm-up boundaries and identities, and expected/realized counts. |
| D03 | `D03_descriptive_metric_observations.csv` | Accepted scalar metric values and descriptors by experiment/origin/window/transform; metric kind and series flag, units, statuses/reasons, numerator/denominator and counts. Series-valued metrics remain distinguishable and their points are not flattened. |
| D04 | `D04_transformation_comparisons.csv` | C01 matched-support roughness, ratio/reduction, net-change and direction evidence, contingency counts, support identity/counts, and pair-specific versus complete-four-way population roles. |
| D05 | `D05_training_window_comparisons.csv` | C02 full-window reference/alternate values and signed differences, statuses, units, boundaries and counts. These operands are not reinterpreted as common-coordinate values. |
| D06 | `D06_common_coordinate_comparisons.csv` | C03 per-origin common-coordinate summaries with expected/realized support identity/counts, signed-difference summary, domain, and separate pair-specific supplementary versus all-16 matrix-wide primary roles. Point operands are retrieved through D09. |
| D07 | `D07_population_membership.csv`; `D07_population_coverage.csv` | Expected and realized membership, lifecycle/eligibility, exclusions, support role, and reconciled population coverage. |
| D08 | `D08_aggregate_evidence.csv`; `D08_aggregate_origin_associations.csv` | Accepted production aggregate values and statuses, mean/min/max where defined, coverage/denominator and lifecycle counts, plus ordered aggregate-to-origin evidence. Aggregate statistics are preserved, not recomputed. |
| D09 | selective `query` interface | Bounded access to original fitting, external warm-up, transformed levels, residuals, first/second differences, source mappings, evaluation/availability coordinates, derivative stencils, C03 operands, and transformation context. |
| D10 | `D10_frozen_event_annotations.csv` | Deterministic annotations from frozen fixture formulas/variant definitions, kept separate from numerical results; no outcome-derived labels. |

## Provenance and derived identities

The derived identity schema is `aetherion.a2.long-history-scientific-extraction.v1`; complete extraction identity is `aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118`. The full external manifest is 215,092 bytes, SHA-256 `47f74a01c524b078885971bc5ba08bafca926a97024bc39b5d3b8e217deaa13b`. It binds implementation and schema digests, the accepted ledger/study identities, exact 45-entry input-manifest inventory digest `34ffb5c70ce6861927c6c7b44179e639abfa3670a61f55ac5550f29a476fef58`, all 1,125 segment descriptors, extraction selection/parameters, deterministic output order, output digests/sizes, and row counts. The complete input manifest inventory is separately available from the accepted committed CP2 inventory and per-experiment artifact/report bindings; no workstation path is required to resolve those identities.

The full external report is SHA-256 `f206c720aa57987c8f91b463469844691cbf9b57987f6a3c4d78cad0f0409454`, 4,379 bytes. Full output CSVs total 1,509,068,518 bytes. The compact manifest lists each of the 11 output CSVs with its SHA-256, byte size, and rows. Committed schema/sample/report files are intentionally compact; the 1.5 GB data are not committed.

## Reproduction and selective retrieval

Run from the repository root. Set all locations explicitly; the artifact/output values below show the observed deployment only and are configurable. The output destination must not exist. The representative command is shown first; after it passes, the complete command uses the same accepted input set without experiment selectors.

```powershell
$Source = 'Aetherion\docs\evidence\A2_1_2_2A_3_1_source_fixtures'
$Preflight = 'Aetherion\docs\evidence\A2_1_2_2A_3_1_preflight'
$ArtifactRoot = 'D:\Aetherion-Cp1Artifacts' # replace with the configured immutable evidence root
$Ledger = Join-Path $ArtifactRoot 'study\cp2_study_ledger.v1.json'
$RepresentativeOutput = 'D:\Aetherion-Cp1Derived\representative-reproduction' # new destination
$CompleteOutput = 'D:\Aetherion-Cp1Derived\complete-reproduction' # new destination

python -B Aetherion\scripts\a2_1_2_2a_3_3_extraction.py extract `
  --source $Source --preflight $Preflight --artifact-root $ArtifactRoot --ledger $Ledger `
  --output $RepresentativeOutput --experiment L01:baseline `
  --experiment L07:compressed-d180 --experiment L12:delayed-d249

# Only after representative reconciliation passes:
python -B Aetherion\scripts\a2_1_2_2a_3_3_extraction.py extract `
  --source $Source --preflight $Preflight --artifact-root $ArtifactRoot --ledger $Ledger `
  --output $CompleteOutput

python -B Aetherion\scripts\a2_1_2_2a_3_3_extraction_tests.py
```

No numerical run/recovery command is invoked by these commands. Representative extraction passed for baseline, compressed-D180 and delayed-D249 before the 45-experiment extraction started. The recorded representative identity is `aetherion.a2.long-history-scientific-extraction.v1:1871c5061761387ad11eeb830773f36d4cafc2b67bee42cb6aaaa4f559744da3`.

The following queries operate on the completed CSVs with standard PowerShell `Import-Csv`; they do not call production execution. `$CompleteOutput` is the output path selected above.

```powershell
# 1. One scalar metric across all 4 windows × 4 transformations.
$mean = Import-Csv "$CompleteOutput\D03_descriptive_metric_observations.csv" |
  Where-Object metricIdentifier -eq 'aetherion.descriptive.signal.mean.v1'
$mean | Group-Object windowIdentifier, transformationIdentifier
# Reconciled: 12,165 observations, 16 distinct window/transformation pairs.

# 2. One fixture/variant across its scheduled origins; 3. same fixture across all variants.
Import-Csv "$CompleteOutput\D02_origin_configuration_inventory.csv" |
  Where-Object { $_.fixtureId -eq 'L01' -and $_.variantId -eq 'baseline' } |
  Select-Object -ExpandProperty scheduleOrdinal -Unique
Import-Csv "$CompleteOutput\D01_experiment_inventory.csv" |
  Where-Object fixtureId -eq 'L01' | Select-Object fixtureId, variantId, scheduledOrigins

# 4. C01; 5. C02 full-window signed differences; 6. C03 primary/supplementary.
Import-Csv "$CompleteOutput\D04_transformation_comparisons.csv" | Where-Object fixtureId -eq 'L01'
Import-Csv "$CompleteOutput\D05_training_window_comparisons.csv" | Where-Object fixtureId -eq 'L01'
Import-Csv "$CompleteOutput\D06_common_coordinate_comparisons.csv" |
  Where-Object { $_.fixtureId -eq 'L01' -and $_.supportRole -eq 'matrix-wide-primary-all-16' }
Import-Csv "$CompleteOutput\D06_common_coordinate_comparisons.csv" |
  Where-Object { $_.fixtureId -eq 'L01' -and $_.supportRole -eq 'pair-specific-supplementary' }

# 8. Population membership/coverage; 9. aggregates and one ordered association list.
Import-Csv "$CompleteOutput\D07_population_coverage.csv" | Where-Object fixtureId -eq 'L01'
$a = Import-Csv "$CompleteOutput\D08_aggregate_evidence.csv" | Select-Object -First 1
Import-Csv "$CompleteOutput\D08_aggregate_origin_associations.csv" |
	Where-Object { $_.fixtureId -eq $a.fixtureId -and $_.variantId -eq $a.variantId -and $_.aggregateKey -eq $a.aggregateKey } |
  Sort-Object { [int]$_.candidateOrdinal }
```

The complete study contains 23 origins for L01/baseline and 69 scheduled origins across the three L01 variants. Filtering all L01 variants yields 3,312 C01, 11,592 C02 and 6,624 C03 rows. Complete-study C01/C02/C03 totals are 49,680 / 173,880 / 99,360; population membership/coverage totals are 58,995 / 2,565; accepted aggregates/ordered aggregate-origin associations total 84,240 / 1,937,520. Aggregate keys are associated with their fixture and variant; C03 queries must keep the `matrix-wide-primary-all-16` and `pair-specific-supplementary` roles separate.

Event-relative schedule selection and D09 point evidence are read directly from the accepted bundle. The CLI writes the selected bounded result as JSON. Choose an origin ordinal and, where needed, a window/transformation/domain from D02/D06; never treat a physical source row as an eligible coordinate.

```powershell
$Query = 'Aetherion\scripts\a2_1_2_2a_3_3_extraction.py'
$Common = @('--artifact-root', $ArtifactRoot, '--ledger', $Ledger)

# 7. Event-relative scheduled-origin sequence around the frozen L07 missing D180.
python -B $Query query @Common --fixture L07 --variant compressed-d180 `
  --mode event-origins --event-ordinal 180 --relative-start -25 --relative-end 25
python -B $Query query @Common --fixture L07 --variant compressed-d180 `
  --mode event-origins --event-ordinal 150 --relative-start -25 --relative-end 25

# 10. Bounded original fitting, transformed, residual, derivative and mapping evidence.
python -B $Query query @Common --fixture L01 --variant baseline --mode original-fitting `
  --origin 22 --window W01 --transformation E01
python -B $Query query @Common --fixture L01 --variant baseline --mode external-warmup `
  --origin 22 --window W01 --transformation E01
python -B $Query query @Common --fixture L01 --variant baseline --mode transformed-levels `
  --origin 22 --window W01 --transformation E01
python -B $Query query @Common --fixture L01 --variant baseline --mode residuals `
  --origin 22 --window W01 --transformation E01
python -B $Query query @Common --fixture L01 --variant baseline --mode first-differences `
  --origin 22 --window W01 --transformation E01
python -B $Query query @Common --fixture L01 --variant baseline --mode second-differences `
  --origin 22 --window W01 --transformation E01
python -B $Query query @Common --fixture L01 --variant baseline --mode source-mappings `
  --origin 22 --window W01 --transformation E01
python -B $Query query @Common --fixture L01 --variant baseline --mode transformation-context `
  --origin 22 --window W01 --transformation E01
python -B $Query query @Common --fixture L07 --variant compressed-d180 `
  --mode common-coordinate-operands --origin 22 --window W01 --transformation E01 --domain Levels
```

Event-relative retrieval returned L07/D150 offsets −25/−4/+17, L07/missing-D180 offsets −13/+8, and L12/D249 offsets −19/+2/+23. The frozen annotation records the L07 missing scheduled observation at 2022-09-21 and L12 delayed observation at 2022-12-29 with accepted availability `2023-01-03T23:00:00.0000000+00:00`. These are fixture annotations, not outcome classifications.

## Validation and independent reconciliation

The focused extraction suite passed 11/11 tests. Coverage includes deterministic output, exact inventory shape, missing/duplicate/unexpected records, wrong manifest/segment digest and fixture/variant bindings, undefined/unavailable/zero distinctions, binary64 and decimal preservation, C01/C02/C03 role separation, population/aggregate associations, sequential segment release, selective evidence retrieval, event annotations, and interrupted extraction without partial successful publication. Existing accepted Python, C# Release, and TensorSpace results are inherited evidence; this research-Python-only change did not alter C# or TensorSpace and did not trigger a new full Release or science-verification campaign.

The independent reconciliation oracle was the accepted frozen complete inventory and ledger—not counts generated by this extractor. `ledger.verify_completed(..., full_transport=False)` bound all 45 completed entries/reports before extraction. Extraction validated each of the 1,125 source segment descriptors as it read each segment. Output and report counts independently match the frozen study totals:

| Measure | Accepted and extracted |
|---|---:|
| Frozen families / variants / experiments | 15 / 3 / 45 |
| CP1 preserved / CP2 verified | 3 / 42 |
| Scheduled origins / configuration slots | 1,035 / 16,560 |
| Eligible / attempted / successful | 12,165 / 12,165 / 12,165 |
| Ineligible / failed | 4,395 / 0 |
| Accepted aggregate records / associations | 84,240 / 1,937,520 |
| Total derived rows across D01–D10 tables | 2,617,590 |

The [committed report summary](evidence/A2_1_2_2A_3_3_CP1/extraction_report_summary.v1.json) and full-manifest-bound compact inventory provide the per-file output SHA-256, bytes and row counts. The full 45-experiment extraction did not rerun numerical execution or independent semantic science verification.

## Resource observations

| Measure | Extraction observation |
|---|---:|
| Elapsed time, including input validation | 495.067531 s |
| Input validation | 17.568462 s |
| Segment loads | 1,125 |
| Compressed / expanded input bytes | 3,137,739,015 / 41,022,458,517 |
| JSON parse / decompression | 349.628486 / 56.990844 s |
| Maximum simultaneously retained candidate trees | 1 |
| Observed peak working set | 228,671,488 bytes |
| Staged/published derived datasets | 1,509,068,518 bytes |
| Total dataset rows | 2,617,590 |

For context, accepted CP2 reports 662.61 seconds for 42 numerical runs and 30,496.91 seconds for independent verification. These are different workloads and populations: extraction read all 45 existing bundles, including pilots, while CP2's values describe new-run and verification stages. No speed or cost superiority is inferred. The extraction's staged data size is the observed output byte total; a separate filesystem peak scratch measurement is unavailable. Working set and elapsed observations are measurements, not guaranteed memory/time bounds. Existing transport/production ceilings were unchanged.

## CP2 readiness and limits

This evidence layer makes subsequent analysis/visualization queries possible without reopening production execution. Potential CP2 question categories are listed in the [scientific interpretation plan](A2_1_2_2A_3_3_SCIENTIFIC_INTERPRETATION_PLAN.md). They remain proposals, not a frozen analysis protocol or conclusions. No significance testing, preferred window/transform, predictive claim, real-market analysis, UI, database, production contract change, or CP2 interpretation implementation is included. Stop here for architectural review; do not merge and do not begin CP2 before separate authorization.