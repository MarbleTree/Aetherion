# Aetherion A2.1.2.2a.3.3 CP2.1 R1 — Mathematical Control Investigation Refinement

**R1 refinement identity:** `aetherion.a2.long-history-cp2-1-refinement.v1:1b5de3c934c663904521445609d9308206979f6400e63398a02e1a365002991e`<br>
**Original CP2.1 analysis identity (preserved):** `aetherion.a2.long-history-cp2-1-analysis.v1:0af4b0e013bbde31874d991dd4f9bce946305237d22c6bc98eb19ad045835c98`<br>
**Starting CP2.1 implementation revision:** `f882b1a3d0bf30324900fc911884bb202ad2b3c9`<br>
**Predeclared expectations revision:** `94416d7a7553eb8722f7d4618ba59904045f47c4`<br>
**Accepted D01–D10 identity:** `aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118`<br>
**Accepted D11 identity:** `aetherion.a2.long-history-c03-agreement-extraction.v1:a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d`

This is a separately versioned descriptive refinement over the accepted CP1 evidence. It does not replace the original CP2.1 report, manifest, tables, charts, or inputs. No production numerical execution, evidence regeneration, forecasting, or selection was performed.

## Input integrity and scope

Fresh read-only D01–D10 verification passed: 45 experiments, 11 datasets, 2,617,590 rows, 1,509,068,518 bytes; identity `aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118`.
Accepted-complete D11 verification passed: `acceptedComplete=true`, 99,360 rows, 99,360 D06 associations reconciled; identity `aetherion.a2.long-history-c03-agreement-extraction.v1:a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d`.
The unchanged accepted inventories contain 45 experiments, 2,617,590 D01–D10 records, 99,360 D11 records, and 2,716,950 combined derived records. The selected CP2.1 scope remains 18 experiments / 414 origins / 6,624 configuration slots / 4,866 eligible, attempted, and successful configurations / 1,758 ineligible / 33,696 aggregate records / 775,008 aggregate-origin associations.

## F1 — Terminal D09 analytical waveform checks

All applicable terminal-origin 22 points were checked across L01–L06, baseline/compressed-D180/delayed-D249, W01–W04, E01–E04, and the accepted transformed-level, endpoint-aligned-residual, first-difference, and second-difference domains. Each point retains mapped physical source rows, scheduled-session ordinals, complete SMA operands, derivative stencils, explicit status, and the unchanged accepted tolerance `1e-10 + 1e-11·max(|actual|,|expected|)`. The per-point D09 check is not an all-origin coverage claim.

Counts (qualified is a subset of consistent): expected **273,000**, evaluated **273,000**, consistent **273,000**, qualified **91,160**, not applicable **0**, unavailable **0**, unexpected **0**.
A contiguous SMA formula is used only when every source operand's authoritative scheduled-session ordinal is consecutive. Derivative closed forms additionally require every transformation operand context and the full derivative stencil to be contiguous. Compressed-D180 gaps are therefore qualified from mapped source operands, not inferred from output-coordinate adjacency. Alternating parity is based on scheduled-session ordinals.

For L05/L06, the ideal mathematical waveform, the expected response of the actual six-decimal frozen source values, and accepted D09 numerical output are separate columns in the machine table. Nearest-six-decimal quantization contributes at most 0.5×10⁻⁶ per source value; a separate 10⁻¹² binary64 arithmetic guard is included. This yields bounds scaled by the absolute coefficient norm (levels 0.500001×10⁻⁶, residuals/first differences 1.000002×10⁻⁶, second differences 2.000004×10⁻⁶). These source-representation bounds are not additions to or reinterpretations of the accepted numerical tolerance. All periodic raw source points and all derived periodic waveform checks remained within their respective bounds.

The ideal sinusoidal response table from the original analysis remains the predeclared frequency-response reference; no FFT, spectral estimation, or curve fitting was used. Periodic ideal values here are evaluated only at the frozen scheduled ordinals and actual mapped operand sets. All 3,070 periodic raw source-point comparisons were consistent with the separate source-rounding bound.

### Analytical check counts by fixture, variant, and domain

| Fixture | Variant | Domain | Expected | Evaluated | Consistent | Qualified | N/A | Unavailable | Unexpected |
|---|---|---|---:|---:|---:|---:|---:|---:|---:|
| L01 | baseline | EndpointAlignedResiduals | 3805 | 3805 | 3805 | 0 | 0 | 0 | 0 |
| L01 | baseline | FirstDifferences | 3789 | 3789 | 3789 | 0 | 0 | 0 | 0 |
| L01 | baseline | Levels | 3805 | 3805 | 3805 | 0 | 0 | 0 | 0 |
| L01 | baseline | SecondDifferences | 3773 | 3773 | 3773 | 0 | 0 | 0 | 0 |
| L01 | compressed-d180 | EndpointAlignedResiduals | 3801 | 3801 | 3801 | 7 | 0 | 0 | 0 |
| L01 | compressed-d180 | FirstDifferences | 3785 | 3785 | 3785 | 11 | 0 | 0 | 0 |
| L01 | compressed-d180 | Levels | 3801 | 3801 | 3801 | 7 | 0 | 0 | 0 |
| L01 | compressed-d180 | SecondDifferences | 3769 | 3769 | 3769 | 15 | 0 | 0 | 0 |
| L01 | delayed-d249 | EndpointAlignedResiduals | 3805 | 3805 | 3805 | 0 | 0 | 0 | 0 |
| L01 | delayed-d249 | FirstDifferences | 3789 | 3789 | 3789 | 0 | 0 | 0 | 0 |
| L01 | delayed-d249 | Levels | 3805 | 3805 | 3805 | 0 | 0 | 0 | 0 |
| L01 | delayed-d249 | SecondDifferences | 3773 | 3773 | 3773 | 0 | 0 | 0 | 0 |
| L02 | baseline | EndpointAlignedResiduals | 3805 | 3805 | 3805 | 0 | 0 | 0 | 0 |
| L02 | baseline | FirstDifferences | 3789 | 3789 | 3789 | 0 | 0 | 0 | 0 |
| L02 | baseline | Levels | 3805 | 3805 | 3805 | 0 | 0 | 0 | 0 |
| L02 | baseline | SecondDifferences | 3773 | 3773 | 3773 | 0 | 0 | 0 | 0 |
| L02 | compressed-d180 | EndpointAlignedResiduals | 3801 | 3801 | 3801 | 7 | 0 | 0 | 0 |
| L02 | compressed-d180 | FirstDifferences | 3785 | 3785 | 3785 | 11 | 0 | 0 | 0 |
| L02 | compressed-d180 | Levels | 3801 | 3801 | 3801 | 7 | 0 | 0 | 0 |
| L02 | compressed-d180 | SecondDifferences | 3769 | 3769 | 3769 | 15 | 0 | 0 | 0 |
| L02 | delayed-d249 | EndpointAlignedResiduals | 3805 | 3805 | 3805 | 0 | 0 | 0 | 0 |
| L02 | delayed-d249 | FirstDifferences | 3789 | 3789 | 3789 | 0 | 0 | 0 | 0 |
| L02 | delayed-d249 | Levels | 3805 | 3805 | 3805 | 0 | 0 | 0 | 0 |
| L02 | delayed-d249 | SecondDifferences | 3773 | 3773 | 3773 | 0 | 0 | 0 | 0 |
| L03 | baseline | EndpointAlignedResiduals | 3805 | 3805 | 3805 | 0 | 0 | 0 | 0 |
| L03 | baseline | FirstDifferences | 3789 | 3789 | 3789 | 0 | 0 | 0 | 0 |
| L03 | baseline | Levels | 3805 | 3805 | 3805 | 0 | 0 | 0 | 0 |
| L03 | baseline | SecondDifferences | 3773 | 3773 | 3773 | 0 | 0 | 0 | 0 |
| L03 | compressed-d180 | EndpointAlignedResiduals | 3801 | 3801 | 3801 | 7 | 0 | 0 | 0 |
| L03 | compressed-d180 | FirstDifferences | 3785 | 3785 | 3785 | 11 | 0 | 0 | 0 |
| L03 | compressed-d180 | Levels | 3801 | 3801 | 3801 | 7 | 0 | 0 | 0 |
| L03 | compressed-d180 | SecondDifferences | 3769 | 3769 | 3769 | 15 | 0 | 0 | 0 |
| L03 | delayed-d249 | EndpointAlignedResiduals | 3805 | 3805 | 3805 | 0 | 0 | 0 | 0 |
| L03 | delayed-d249 | FirstDifferences | 3789 | 3789 | 3789 | 0 | 0 | 0 | 0 |
| L03 | delayed-d249 | Levels | 3805 | 3805 | 3805 | 0 | 0 | 0 | 0 |
| L03 | delayed-d249 | SecondDifferences | 3773 | 3773 | 3773 | 0 | 0 | 0 | 0 |
| L04 | baseline | EndpointAlignedResiduals | 3805 | 3805 | 3805 | 0 | 0 | 0 | 0 |
| L04 | baseline | FirstDifferences | 3789 | 3789 | 3789 | 0 | 0 | 0 | 0 |
| L04 | baseline | Levels | 3805 | 3805 | 3805 | 0 | 0 | 0 | 0 |
| L04 | baseline | SecondDifferences | 3773 | 3773 | 3773 | 0 | 0 | 0 | 0 |
| L04 | compressed-d180 | EndpointAlignedResiduals | 3801 | 3801 | 3801 | 7 | 0 | 0 | 0 |
| L04 | compressed-d180 | FirstDifferences | 3785 | 3785 | 3785 | 11 | 0 | 0 | 0 |
| L04 | compressed-d180 | Levels | 3801 | 3801 | 3801 | 7 | 0 | 0 | 0 |
| L04 | compressed-d180 | SecondDifferences | 3769 | 3769 | 3769 | 15 | 0 | 0 | 0 |
| L04 | delayed-d249 | EndpointAlignedResiduals | 3805 | 3805 | 3805 | 0 | 0 | 0 | 0 |
| L04 | delayed-d249 | FirstDifferences | 3789 | 3789 | 3789 | 0 | 0 | 0 | 0 |
| L04 | delayed-d249 | Levels | 3805 | 3805 | 3805 | 0 | 0 | 0 | 0 |
| L04 | delayed-d249 | SecondDifferences | 3773 | 3773 | 3773 | 0 | 0 | 0 | 0 |
| L05 | baseline | EndpointAlignedResiduals | 3805 | 3805 | 3805 | 3805 | 0 | 0 | 0 |
| L05 | baseline | FirstDifferences | 3789 | 3789 | 3789 | 3789 | 0 | 0 | 0 |
| L05 | baseline | Levels | 3805 | 3805 | 3805 | 3805 | 0 | 0 | 0 |
| L05 | baseline | SecondDifferences | 3773 | 3773 | 3773 | 3773 | 0 | 0 | 0 |
| L05 | compressed-d180 | EndpointAlignedResiduals | 3801 | 3801 | 3801 | 3801 | 0 | 0 | 0 |
| L05 | compressed-d180 | FirstDifferences | 3785 | 3785 | 3785 | 3785 | 0 | 0 | 0 |
| L05 | compressed-d180 | Levels | 3801 | 3801 | 3801 | 3801 | 0 | 0 | 0 |
| L05 | compressed-d180 | SecondDifferences | 3769 | 3769 | 3769 | 3769 | 0 | 0 | 0 |
| L05 | delayed-d249 | EndpointAlignedResiduals | 3805 | 3805 | 3805 | 3805 | 0 | 0 | 0 |
| L05 | delayed-d249 | FirstDifferences | 3789 | 3789 | 3789 | 3789 | 0 | 0 | 0 |
| L05 | delayed-d249 | Levels | 3805 | 3805 | 3805 | 3805 | 0 | 0 | 0 |
| L05 | delayed-d249 | SecondDifferences | 3773 | 3773 | 3773 | 3773 | 0 | 0 | 0 |
| L06 | baseline | EndpointAlignedResiduals | 3805 | 3805 | 3805 | 3805 | 0 | 0 | 0 |
| L06 | baseline | FirstDifferences | 3789 | 3789 | 3789 | 3789 | 0 | 0 | 0 |
| L06 | baseline | Levels | 3805 | 3805 | 3805 | 3805 | 0 | 0 | 0 |
| L06 | baseline | SecondDifferences | 3773 | 3773 | 3773 | 3773 | 0 | 0 | 0 |
| L06 | compressed-d180 | EndpointAlignedResiduals | 3801 | 3801 | 3801 | 3801 | 0 | 0 | 0 |
| L06 | compressed-d180 | FirstDifferences | 3785 | 3785 | 3785 | 3785 | 0 | 0 | 0 |
| L06 | compressed-d180 | Levels | 3801 | 3801 | 3801 | 3801 | 0 | 0 | 0 |
| L06 | compressed-d180 | SecondDifferences | 3769 | 3769 | 3769 | 3769 | 0 | 0 | 0 |
| L06 | delayed-d249 | EndpointAlignedResiduals | 3805 | 3805 | 3805 | 3805 | 0 | 0 | 0 |
| L06 | delayed-d249 | FirstDifferences | 3789 | 3789 | 3789 | 3789 | 0 | 0 | 0 |
| L06 | delayed-d249 | Levels | 3805 | 3805 | 3805 | 3805 | 0 | 0 | 0 |
| L06 | delayed-d249 | SecondDifferences | 3773 | 3773 | 3773 | 3773 | 0 | 0 | 0 |

## F2 — C01 primary population selection

The original report and chart searched D04 for a duplicated `complete-fourway-primary` row. Accepted D04 intentionally stores one matched-support record per C01 pair, labels its stored `populationRole` `pair-specific-supplementary`, and associates the shared primary population through `sharedPrimaryPopulationKey`. D07 is the authoritative per-origin membership and lifecycle record for that primary key. The selector defect therefore made the primary display appear unavailable; accepted production evidence is internally consistent.
The R1 view joins the D04 shared primary key to the same experiment/origin's D07 `complete-fourway-primary` membership. It displays the D04 metric only when primary membership is expected and realized with state `Succeeded`; otherwise the primary view is an explicit unavailable gap. Pair-specific supplementary values remain separate and are never substituted. The D04 support identities/counts and D07 expected/realized population identities/source rows are preserved in `r1_C01_population_associations.csv.gz` and `r1_C01_terminal_population_reconciliation.csv.gz`.

At terminal baseline W02, all six fixtures have expected and realized primary membership (`Succeeded`). Each D07C population has 23 expected origins, 19 expected-eligible, 19 realized members, and 4 excluded origins. The 18 comparisons are six fixtures × E02/E03/E04; each comparison retains the accepted metric status and its actual matched-support point counts. In particular, L01 roughness ratio/reduction remain `MathematicallyUndefined` at 125/125 support; direction agreement is `Available` at 125/125; net-change difference is `Available` at 126/126. Undefined values are not imputed.

### D07 complete-fourway primary population membership at terminal baseline W02

| Fixture | Population key | Expected | Realized | State | Expected origins | Eligible | Realized | Excluded | D07 source row | D07C source row |
|---|---|---|---|---|---:|---:|---:|---:|---:|---:|
| L01 | P-C01-W02-FOURWAY | true | true | Succeeded | 23 | 19 | 19 | 4 | 1263 | 9 |
| L02 | P-C01-W02-FOURWAY | true | true | Succeeded | 23 | 19 | 19 | 4 | 5196 | 180 |
| L03 | P-C01-W02-FOURWAY | true | true | Succeeded | 23 | 19 | 19 | 4 | 9129 | 351 |
| L04 | P-C01-W02-FOURWAY | true | true | Succeeded | 23 | 19 | 19 | 4 | 13062 | 522 |
| L05 | P-C01-W02-FOURWAY | true | true | Succeeded | 23 | 19 | 19 | 4 | 16995 | 693 |
| L06 | P-C01-W02-FOURWAY | true | true | Succeeded | 23 | 19 | 19 | 4 | 20928 | 864 |

### Corrected terminal baseline W02 C01 primary comparisons

| Fixture | SMA | Roughness ratio (status; realized/expected points) | Reduction (status) | Direction agreement (status; matching/total pairs) | Net-change difference (status; realized/expected points) |
|---|---|---|---|---|---|
| L01 | E02 | NA; 125/125 [MathematicallyUndefined] | NA [MathematicallyUndefined] | 1; 125/125 [Available]; 125/125 | 0; 126/126 [Available] |
| L01 | E03 | NA; 125/125 [MathematicallyUndefined] | NA [MathematicallyUndefined] | 1; 125/125 [Available]; 125/125 | 0; 126/126 [Available] |
| L01 | E04 | NA; 125/125 [MathematicallyUndefined] | NA [MathematicallyUndefined] | 1; 125/125 [Available]; 125/125 | 0; 126/126 [Available] |
| L02 | E02 | 1; 125/125 [Available] | 0 [Available] | 1; 125/125 [Available]; 125/125 | 0; 126/126 [Available] |
| L02 | E03 | 1; 125/125 [Available] | 0 [Available] | 1; 125/125 [Available]; 125/125 | 0; 126/126 [Available] |
| L02 | E04 | 1; 125/125 [Available] | 0 [Available] | 1; 125/125 [Available]; 125/125 | 0; 126/126 [Available] |
| L03 | E02 | 1; 125/125 [Available] | 0 [Available] | 1; 125/125 [Available]; 125/125 | 0; 126/126 [Available] |
| L03 | E03 | 1; 125/125 [Available] | 0 [Available] | 1; 125/125 [Available]; 125/125 | 0; 126/126 [Available] |
| L03 | E04 | 1; 125/125 [Available] | 0 [Available] | 1; 125/125 [Available]; 125/125 | 0; 126/126 [Available] |
| L04 | E02 | 0; 125/125 [Available] | 1 [Available] | 0; 125/125 [Available]; 0/125 | 4; 126/126 [Available] |
| L04 | E03 | 0.333333333; 125/125 [Available] | 0.666666667 [Available] | 1; 125/125 [Available]; 125/125 | 2.66666667; 126/126 [Available] |
| L04 | E04 | 0.2; 125/125 [Available] | 0.8 [Available] | 1; 125/125 [Available]; 125/125 | 3.2; 126/126 [Available] |
| L05 | E02 | 0.984171474; 125/125 [Available] | 0.0158285263 [Available] | 0.904; 125/125 [Available]; 113/125 | 0.520147; 126/126 [Available] |
| L05 | E03 | 0.960093763; 125/125 [Available] | 0.039906237 [Available] | 0.904; 125/125 [Available]; 113/125 | 1.17081; 126/126 [Available] |
| L05 | E04 | 0.890375966; 125/125 [Available] | 0.109624034 [Available] | 0.8; 125/125 [Available]; 100/125 | 2.7186036; 126/126 [Available] |
| L06 | E02 | 0.927560179; 125/125 [Available] | 0.0724398208 [Available] | 0.848; 125/125 [Available]; 106/125 | -0.869315; 126/126 [Available] |
| L06 | E03 | 0.81451609; 125/125 [Available] | 0.18548391 [Available] | 0.696; 125/125 [Available]; 87/125 | -1.57654267; 126/126 [Available] |
| L06 | E04 | 0.551897578; 125/125 [Available] | 0.448102422 [Available] | 0.528; 125/125 [Available]; 66/125 | -1.9507034; 126/126 [Available] |

The corrected baseline C01 charts are `r1_c01_roughness_ratios.png` and `r1_c01_direction_agreement.png`; both are source-associated to `r1_C01_population_associations.csv.gz` in the R1 manifest. Their primary panels use the D07 association; undefined, unavailable, and nonmember cases remain gaps. The original CP2.1 charts are preserved as historical evidence.

## F3 — Inventory wording correction

There are six baseline fixtures (L01–L06), each with 271 successful eligible configurations. Each of the six compressed-D180 and six delayed-D249 fixtures has 270. The accepted total is `6 × (271 + 270 + 270) = 4,866` successful configurations. The earlier phrase ‘three baseline fixtures’ was incorrect and is not carried forward here; the original report copy remains unchanged and is retained historically.

## Provenance and evidence preservation

R1 binds the original CP2.1 identity `aetherion.a2.long-history-cp2-1-analysis.v1:0af4b0e013bbde31874d991dd4f9bce946305237d22c6bc98eb19ad045835c98`, accepted D01–D10 identity `aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118`, accepted D11 identity `aetherion.a2.long-history-c03-agreement-extraction.v1:a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d`, and predeclared expectations revision `94416d7a7553eb8722f7d4618ba59904045f47c4`. It uses only the already verified terminal D09 tables and accepted D04/D07/D07C records. The R1 manifest binds every deterministic output table and chart source association. The original analysis package is unchanged.
R1 accepted-input verification and analytical preparation took 90.429 seconds; peak observed working set was 2,580,115,456 bytes. Chart rendering/output publication is not separately timed. These are measurements, not guarantees.
No C# rebuild, TensorSpace test, numerical experiment rerun, evidence regeneration, or production code change occurred. The inherited 667-test C# regression and TensorSpace T5 verification remain inherited evidence and were not rerun.

## Limitations

Terminal waveform checks do not constitute point-level verification at every historical origin. Compressed-source gaps are explicitly qualified and comprehensive cross-family availability characterization remains CP2.4. The periodic ideal comparison is limited by frozen six-decimal source representation and binary64 arithmetic. Results remain descriptive synthetic-control observations only; no inferential, predictive, real-market, or preferred-window/transformation claims are made.
