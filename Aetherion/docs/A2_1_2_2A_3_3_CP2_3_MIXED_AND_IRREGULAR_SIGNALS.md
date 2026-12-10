# Aetherion A2.1.2.2a.3.3 CP2.3 — Mixed and Irregular Signal Characterization

**Analysis identity:** `aetherion.a2.long-history-cp2-3-mixed-irregular.v1:d5468b79589d70571e23d56bf85b145a95f9b52a0cf8cbcc60f3993d628b870b`  
**Starting accepted-main revision:** `d8091778e24f42a79f8f2ec290ea4ff6088655e9`  
**Clean implementation revision:** `5796d6129e976097e590377a6685cd65a476818a`  
**Frozen expectations revision:** `cff0aa55bf0f86c650c5b86aad8031987c25abc8`  
**Accepted D01–D10 / D11 identities:** `aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118` / `aetherion.a2.long-history-c03-agreement-extraction.v1:a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d`  
**Scope:** descriptive characterization of known synthetic fixtures and accepted evidence; not an independent confirmatory experiment, stochastic-noise study, production algorithm specification, predictive test, or configuration ranking.

## Integrity, inventory, and provenance

Fresh read-only prerequisite verification passed before CP2.3 outcome inspection. D01–D10, accepted-complete D11 including all D06 associations, accepted CP2.1 and CP2.1 R1, historical CP2.2, and accepted-complete CP2.2 R1 F5 were verified. The CP2.1 R1 and CP2.2 R1 report-copy associations were explicitly checked. Accepted identities remain unchanged. Detailed gate results and source/implementation identities are bound in the package manifest.

The selected accepted evidence reconciles to **12 experiments, 276 scheduled origins, 4416 configuration slots, 3244 eligible/attempted/successful configurations, 1172 ineligible configurations, 0 failures, 22464 D08 aggregates, and 516672 D08A associations**. All 23 origins per experiment and all 16 configuration slots per origin are retained. The separate configuration inventory records every accepted D02 state.

The accepted production metrics and aggregates are preserved, not recomputed: D03, D04/C01, D05/C02, D06/C03, D07/D07C, D08/D08A, D10, and D11 are copied into deterministic package tables with their accepted source identities. Additional source-component references and waveform comparisons are research-only.

## Frozen components and transformation references

L10 is `120 + 0.10*s + round6(2*sin(2*pi*s/16))`; L11 is `125 + round6(3*sin(2*pi*s/20)) + u[s]`; L12 is `110 + 0.08*s + round6(3*sin(2*pi*s/18)) + u[s] + 12*I(s=150) - 8*I(s=163)`; L13 is `140 + u[s]`. The integer-cent sequences are bounded deterministic xorshift-derived fixture components, not random samples. Each source row was checked against an independently implemented frozen-component sum and exact accepted CSV identity.

The exact admitted operand mean is used for each transformed component. Linear-component displacement is `-b*(m-1)/2`, with endpoint residual `+b*(m-1)/2` on complete contiguous support; the rounded periodic component uses its exact frozen operands. The ideal sinusoid response table reports the analytical `H_m(w)` amplitude multiplier and phase delay separately. Accepted numerical checks retain `1e-10 + 1e-11*max(abs(actual),abs(expected))`; the separately stated source-rounding bounds apply only to ideal-versus-rounded sinusoid representation.

L10/L12 component increments are labeled reinforcing/opposing/neutral relative to the positive trend only where scheduled support is contiguous. Total transformed direction is recorded separately. A local sign change does not establish a persistent trend reversal. Smoothing or roughness reduction is not signal improvement.

| Fixture | Component increments | Reinforcing | Opposing | Neutral | Noncontiguous; not compared |
|---|---:|---:|---:|---:|---:|
| L10 | 16440 | 7866 | 8012 | 515 | 47 |
| L12 | 60839 | 27871 | 27696 | 5071 | 201 |

For the listed component-increment records, the trend slopes are +0.10 (L10) and +0.08 (L12) per scheduled observation. The periodic term is compared to that direction only when mapped support is contiguous; the table retains each total transformed first difference separately.

| Periodic fixture | Transform | Ideal amplitude multiplier | Ideal phase delay (observations) |
|---|---|---:|---:|
| L10 | E01 | 1 | 0 |
| L10 | E02 | 0.98078528040323043 | 0.50000000000000011 |
| L10 | E03 | 0.94925302167419123 | 1 |
| L10 | E04 | 0.85239452547913375 | 2 |
| L11 | E01 | 1 | 0 |
| L11 | E02 | 0.98768834059513777 | 0.5 |
| L11 | E03 | 0.9673710108634358 | 1 |
| L11 | E04 | 0.90402940426804035 | 2 |
| L12 | E01 | 1 | 0 |
| L12 | E02 | 0.98480775301220802 | 0.5 |
| L12 | E03 | 0.95979508052393891 | 0.99999999999999989 |
| L12 | E04 | 0.8822948255619546 | 2 |

The W04/E01 and W04/E04 all-origin descriptive snapshots below report mean [minimum, maximum] over defined scheduled-origin D03 values and each metric's defined/23 coverage. These are descriptive summaries of overlapping origins, not independent samples; all metrics, statuses, units, support ranges, and origin-level values remain in `all_origin_metric_values.csv.gz` and `all_origin_metric_ranges.csv.gz`.

| Fixture | Variant | Transform | Mean | Population SD | RMS first difference | RMS second difference |
|---|---|---|---|---|---|---|
| L10 | baseline | E01 | 139.86 [133.6, 145.55] (13/23) | 11.555 [7.9434, 14.814] (13/23) | 0.56076 [0.55926, 0.56217] (13/23) | 0.21549 [0.21506, 0.21585] (13/23) |
| L10 | baseline | E04 | 139.86 [133.6, 145.55] (13/23) | 11.422 [7.8122, 14.694] (13/23) | 0.47927 [0.47673, 0.48086] (13/23) | 0.18384 [0.18352, 0.18435] (13/23) |
| L10 | compressed-d180 | E01 | 139.86 [133.58, 145.56] (13/23) | 11.567 [7.9485, 14.826] (13/23) | 0.56143 [0.5599, 0.56279] (13/23) | 0.21665 [0.21607, 0.21734] (13/23) |
| L10 | compressed-d180 | E04 | 139.86 [133.58, 145.56] (13/23) | 11.434 [7.817, 14.706] (13/23) | 0.47935 [0.47684, 0.48095] (13/23) | 0.18438 [0.18396, 0.1851] (13/23) |
| L10 | delayed-d249 | E01 | 139.86 [133.6, 145.55] (13/23) | 11.555 [7.9434, 14.814] (13/23) | 0.56076 [0.55926, 0.56217] (13/23) | 0.21549 [0.21506, 0.21585] (13/23) |
| L10 | delayed-d249 | E04 | 139.86 [133.6, 145.55] (13/23) | 11.422 [7.8122, 14.694] (13/23) | 0.47927 [0.47673, 0.48086] (13/23) | 0.18384 [0.18352, 0.18435] (13/23) |
| L11 | baseline | E01 | 125.3 [125.19, 125.44] (13/23) | 6.3765 [6.3183, 6.431] (13/23) | 8.526 [8.423, 8.5928] (13/23) | 14.632 [14.419, 14.783] (13/23) |
| L11 | baseline | E04 | 125.29 [125.18, 125.42] (13/23) | 3.2582 [3.173, 3.3531] (13/23) | 1.7824 [1.7555, 1.8185] (13/23) | 2.4072 [2.3508, 2.4616] (13/23) |
| L11 | compressed-d180 | E01 | 125.31 [125.2, 125.46] (13/23) | 6.3771 [6.3188, 6.4317] (13/23) | 8.5221 [8.4194, 8.5883] (13/23) | 14.639 [14.424, 14.791] (13/23) |
| L11 | compressed-d180 | E04 | 125.31 [125.19, 125.44] (13/23) | 3.2654 [3.1799, 3.3621] (13/23) | 1.7885 [1.7619, 1.823] (13/23) | 2.4237 [2.3727, 2.4737] (13/23) |
| L11 | delayed-d249 | E01 | 125.3 [125.19, 125.44] (13/23) | 6.3765 [6.3183, 6.431] (13/23) | 8.526 [8.423, 8.5928] (13/23) | 14.632 [14.419, 14.783] (13/23) |
| L11 | delayed-d249 | E04 | 125.29 [125.18, 125.42] (13/23) | 3.2582 [3.173, 3.3531] (13/23) | 1.7824 [1.7555, 1.8185] (13/23) | 2.4072 [2.3508, 2.4616] (13/23) |
| L12 | baseline | E01 | 125.73 [120.87, 130.31] (13/23) | 10.938 [8.7698, 13.268] (13/23) | 8.2947 [8.2249, 8.3752] (13/23) | 14.3 [14.148, 14.482] (13/23) |
| L12 | baseline | E04 | 125.7 [120.84, 130.28] (13/23) | 9.4911 [6.9772, 12.111] (13/23) | 1.7686 [1.739, 1.7884] (13/23) | 2.3885 [2.312, 2.4413] (13/23) |
| L12 | compressed-d180 | E01 | 125.73 [120.86, 130.32] (13/23) | 10.95 [8.7844, 13.278] (13/23) | 8.3003 [8.2316, 8.3811] (13/23) | 14.283 [14.133, 14.465] (13/23) |
| L12 | compressed-d180 | E04 | 125.71 [120.83, 130.29] (13/23) | 9.4997 [6.9846, 12.118] (13/23) | 1.7745 [1.7474, 1.7937] (13/23) | 2.3922 [2.3161, 2.4447] (13/23) |
| L12 | delayed-d249 | E01 | 125.73 [120.87, 130.31] (13/23) | 10.938 [8.7698, 13.268] (13/23) | 8.2947 [8.2249, 8.3752] (13/23) | 14.3 [14.148, 14.482] (13/23) |
| L12 | delayed-d249 | E04 | 125.7 [120.84, 130.28] (13/23) | 9.4911 [6.9772, 12.111] (13/23) | 1.7686 [1.739, 1.7884] (13/23) | 2.3885 [2.312, 2.4413] (13/23) |
| L13 | baseline | E01 | 139.96 [139.91, 140] (13/23) | 1.7486 [1.7324, 1.7706] (13/23) | 2.6256 [2.5725, 2.7138] (13/23) | 4.6557 [4.5368, 4.8401] (13/23) |
| L13 | baseline | E04 | 139.97 [139.92, 140.01] (13/23) | 0.70032 [0.678, 0.74068] (13/23) | 0.50474 [0.49591, 0.51754] (13/23) | 0.7655 [0.74554, 0.80277] (13/23) |
| L13 | compressed-d180 | E01 | 139.96 [139.9, 139.99] (13/23) | 1.7456 [1.7296, 1.7668] (13/23) | 2.6136 [2.5605, 2.6988] (13/23) | 4.6263 [4.5074, 4.8037] (13/23) |
| L13 | compressed-d180 | E04 | 139.97 [139.91, 140] (13/23) | 0.70015 [0.67745, 0.74087] (13/23) | 0.49829 [0.48991, 0.50933] (13/23) | 0.7523 [0.73246, 0.78635] (13/23) |
| L13 | delayed-d249 | E01 | 139.96 [139.91, 140] (13/23) | 1.7486 [1.7324, 1.7706] (13/23) | 2.6256 [2.5725, 2.7138] (13/23) | 4.6557 [4.5368, 4.8401] (13/23) |
| L13 | delayed-d249 | E04 | 139.97 [139.92, 140.01] (13/23) | 0.70032 [0.678, 0.74068] (13/23) | 0.50474 [0.49591, 0.51754] (13/23) | 0.7655 [0.74554, 0.80277] (13/23) |

## Irregularity, residual composition, and local differences

The L11–L13 irregular contribution and its exact operand SMA, endpoint residual, first difference, and second difference are carried in `component_decomposition.csv.gz`, alongside baseline, trend, periodic, and L12 event terms. Additive decomposition is verified against accepted D09 outputs within the unchanged tolerance. Differences across a mapped scheduled gap retain their operand ordinals and are not compared to a one-session slope. Residuals are endpoint-aligned source-minus-transformed values; they are not labeled noise.

Selected D09 checks: **442068 expected**, 441268 evaluated, 440028 directly consistent, 1240 qualified, 800 not applicable, 0 unavailable, **0 unexpected**. Component additivity had 0 unexpected comparisons. An unexpected result blocks its affected interpretation; it is not repaired by widening tolerances.

## L12 transient events in the mixed background

The frozen +12 event at scheduled coordinate 150 and −8 event at 163 are each analyzed under all three source variants and four transformations. The W02 principal cell selection requires the earliest actual eligible/successful origin admitting the event and complete D09 support at relative coordinates −1 through m+1 in all four domains. Cell dispositions: `{"evaluated": 24}`. Local event-component response and recovery are separated from the total mixed signal and from training-window retention; no full-window statistic is assumed to cancel or recover merely because the local SMA response ends.

`L12_event_response_waveforms.csv.gz` retains each event component, exact support, the ideal impulse comparison where contiguous, total signal, and disposition. Unexpected ideal-response comparisons: 0. Event availability, fitting membership, transform operands, derivative stencils, and scheduled/physical/eligible coordinates remain distinct.

| Event coordinate | Variant | Transform | Selected W02 origin | Disposition |
|---:|---|---|---:|---|
| 150 | baseline | E01 | 5 | evaluated |
| 150 | baseline | E02 | 5 | evaluated |
| 150 | baseline | E03 | 5 | evaluated |
| 150 | baseline | E04 | 5 | evaluated |
| 163 | baseline | E01 | 5 | evaluated |
| 163 | baseline | E02 | 5 | evaluated |
| 163 | baseline | E03 | 5 | evaluated |
| 163 | baseline | E04 | 6 | evaluated |
| 150 | compressed-d180 | E01 | 5 | evaluated |
| 150 | compressed-d180 | E02 | 5 | evaluated |
| 150 | compressed-d180 | E03 | 5 | evaluated |
| 150 | compressed-d180 | E04 | 5 | evaluated |
| 163 | compressed-d180 | E01 | 5 | evaluated |
| 163 | compressed-d180 | E02 | 5 | evaluated |
| 163 | compressed-d180 | E03 | 5 | evaluated |
| 163 | compressed-d180 | E04 | 6 | evaluated |
| 150 | delayed-d249 | E01 | 5 | evaluated |
| 150 | delayed-d249 | E02 | 5 | evaluated |
| 150 | delayed-d249 | E03 | 5 | evaluated |
| 150 | delayed-d249 | E04 | 5 | evaluated |
| 163 | delayed-d249 | E01 | 5 | evaluated |
| 163 | delayed-d249 | E02 | 5 | evaluated |
| 163 | delayed-d249 | E03 | 5 | evaluated |
| 163 | delayed-d249 | E04 | 6 | evaluated |

## Historical-window and transformation sensitivity

C01 contains both complete-fourway-primary and pair-specific-supplementary D04-to-D07 associations, with accepted matched-support quantities, status, and denominator. Ratios and direction behavior are descriptive, not quality rankings.

| C01 population role | Rows | View-status counts |
|---|---:|---|
| complete-fourway-primary | 13248 | `{"Available": 9648, "Unavailable": 3600}` |
| pair-specific-supplementary | 13248 | `{"Available": 9648, "Unavailable": 3600}` |

| C01 population role | Transform | Roughness ratio defined / scheduled; mean; range | Direction-agreement rows available / scheduled |
|---|---|---|---:|
| complete-fourway-primary | E01 | not applicable (0/0) | not applicable (0/0) |
| complete-fourway-primary | E02 | 804/1104; mean 0.62153; range 0.40868..0.98795 | 804/1104 |
| complete-fourway-primary | E03 | 804/1104; mean 0.48473; range 0.24797..0.96291 | 804/1104 |
| complete-fourway-primary | E04 | 804/1104; mean 0.36937; range 0.16364..0.87859 | 804/1104 |
| pair-specific-supplementary | E01 | not applicable (0/0) | not applicable (0/0) |
| pair-specific-supplementary | E02 | 804/1104; mean 0.62153; range 0.40868..0.98795 | 804/1104 |
| pair-specific-supplementary | E03 | 804/1104; mean 0.48473; range 0.24797..0.96291 | 804/1104 |
| pair-specific-supplementary | E04 | 804/1104; mean 0.36937; range 0.16364..0.87859 | 804/1104 |

C02 compares accepted full-window values against W02 and is not a matched-coordinate estimand. All alternate/reference values, statuses, supports, fitting boundaries, units, and 23-origin coverage remain in `C02_training_window_comparisons.csv.gz`.

Each cell below is defined/23; mean alternate-minus-W02 difference; min..max difference for E01 population SD. Undefined values remain in D05 with their accepted state and reason.

| Fixture | Variant | W01 vs W02 | W03 vs W02 | W04 vs W02 |
|---|---|---|---|---|
| L10 | baseline | 20/23; -1.6091; -1.7058..-1.5005 | 14/23; 3.5137; 3.4276..3.5866 | 13/23; 7.6593; 4.1435..11.031 |
| L10 | compressed-d180 | 20/23; -1.6142; -1.73..-1.5005 | 13/23; 3.5317; 3.4276..3.6175 | 13/23; 7.6682; 4.1244..11.043 |
| L10 | delayed-d249 | 20/23; -1.6073; -1.7058..-1.5005 | 13/23; 3.5142; 3.4276..3.5866 | 13/23; 7.6593; 4.1435..11.031 |
| L11 | baseline | 20/23; 0.012717; -0.4613..0.4098 | 14/23; 0.0097361; -0.27016..0.20639 | 13/23; 0.03079; -0.23459..0.24116 |
| L11 | compressed-d180 | 20/23; 0.010278; -0.4613..0.4098 | 13/23; 0.012622; -0.27016..0.20163 | 13/23; 0.030624; -0.23382..0.24188 |
| L11 | delayed-d249 | 20/23; 0.015123; -0.4613..0.4098 | 13/23; 0.013151; -0.27016..0.20639 | 13/23; 0.03079; -0.23459..0.24116 |
| L12 | baseline | 20/23; -0.56648; -1.2056..0.075177 | 14/23; 1.6206; 1.172..2.1203 | 13/23; 4.1775; 1.5214..6.3065 |
| L12 | compressed-d180 | 20/23; -0.56561; -1.1959..0.075177 | 13/23; 1.6496; 1.176..2.1384 | 13/23; 4.1913; 1.5405..6.3161 |
| L12 | delayed-d249 | 20/23; -0.57069; -1.2056..0.075177 | 13/23; 1.6358; 1.172..2.1203 | 13/23; 4.1775; 1.5214..6.3065 |
| L13 | baseline | 20/23; 0.0011748; -0.090299..0.13646 | 14/23; 0.00063639; -0.10499..0.10877 | 13/23; 0.0029516; -0.088507..0.086893 |
| L13 | compressed-d180 | 20/23; 0.00073661; -0.090299..0.13646 | 13/23; -0.00075834; -0.11017..0.10891 | 13/23; 0.001365; -0.090975..0.084275 |
| L13 | delayed-d249 | 20/23; -7.9525e-05; -0.090299..0.13646 | 13/23; 0.00018901; -0.10499..0.10877 | 13/23; 0.0029516; -0.088507..0.086893 |

C03 and D11 preserve exact support identities and independent endpoint, ordered-stencil, local-context, and numerical predicates. Numerical equality does not establish support or context identity. The following is a single terminal L10/baseline/W02-vs-W01/E01 level comparison, kept separate by support role; its exact support identities and point evidence remain in D06/D11.

| Support role | D11 predicate | True | False | Unestablished | Denominator |
|---|---|---:|---:|---:|---:|
| matrix-wide-primary-all-16 | endpoint | 63 | 0 | 0 | 63 |
| matrix-wide-primary-all-16 | stencil | 63 | 0 | 0 | 63 |
| matrix-wide-primary-all-16 | context | 63 | 0 | 0 | 63 |
| matrix-wide-primary-all-16 | numerical | 63 | 0 | 0 | 63 |
| pair-specific-supplementary | endpoint | 63 | 0 | 0 | 63 |
| pair-specific-supplementary | stencil | 63 | 0 | 0 | 63 |
| pair-specific-supplementary | context | 63 | 0 | 0 | 63 |
| pair-specific-supplementary | numerical | 63 | 0 | 0 | 63 |

## Source variants, charts, and limitations

Compressed-D180 retains the scheduled omission and physical/eligible mapping discontinuity. Delayed-D249 retains the frozen row and its availability time; the last excluding and first admitting origins are selected by actual D02 cutoff values. No source point or origin is synthesized. Each chart declares its source table associations in the manifest.

- `source_components_by_fixture_variant.png` — source tables: source_component_references.csv.gz.
- `terminal_transformed_levels_and_residuals.png` — source tables: analytical_waveform_checks.csv.gz.
- `L12_event_component_levels.png` — source tables: L12_event_response_selection.csv.gz, L12_event_response_waveforms.csv.gz.
- `L12_event_component_differences.png` — source tables: L12_event_response_selection.csv.gz, L12_event_response_waveforms.csv.gz.
- `C01_roughness_and_direction.png` — source tables: C01_population_associations.csv.gz.
- `C02_window_sensitivity.png` — source tables: C02_training_window_comparisons.csv.gz.
- `C03_common_coordinate_differences.png` — source tables: D06_C03_common_coordinates.csv.gz, D11_selected_agreement.csv.gz.
- `source_variant_mapping_boundaries.png` — source tables: source_variant_mappings.csv.gz, selected_d09_origins.csv.gz.

These four source families are deliberately designed and mathematically known. Irregular terms do not represent an external stochastic process; rounded periodic components are not ideal sinusoids; compressed and delayed variants change support and population membership. The finite windows and transformations do not establish general filter quality. Overlapping origins/windows are dependent descriptive records. No p-values, confidence intervals, significance tests, prediction, causal, market/investment, or preferred-configuration claims are made.

Observed resources: 55 selective D09 queries / 138 segment reads; analysis 77.335s; chart generation 11.551s; compressed deterministic tables 66306817 bytes; PNGs 1413913 bytes. These measurements are not resource guarantees.
