# Aetherion A2.1.2.2a.3.3 CP2.2 R1 — Scientific Selection and Metadata Refinement

R1 analysis identity: `aetherion.a2.long-history-cp2-2-refinement.v1:39b4b2b13da8852c8a2a12faecf9850ffebc2f7795be9e27093a7c8ca9a9d195`.

R1 started from clean revision `81bd501d9b5b33d8888dc78538c8585a078743ba` on `draft/A2.1.2.2a.3.3-CP2.2`; the predeclared refinement policy is committed at `642376d99fbd70aba4c0504b1ac02e49bb18ea8d`.

This separately versioned research refinement preserves the original CP2.2 report, manifest, 25 tables, 12 charts, accepted inputs, and 2,893,122 historical waveform checks. It does not replace or rewrite historical evidence.

## Accepted evidence gate

Read-only D01–D10 verification accepted 45 experiments and 2,617,590 records under `aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118`. Accepted-complete D11 verified 99,360 rows and 99,360 D06 associations under `aetherion.a2.long-history-c03-agreement-extraction.v1:a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d`. The CP2.1, CP2.1 R1, and historical CP2.2 packages were independently verified before R1 analysis. No extraction regeneration or numerical experiment rerun occurred.

## F1 — Complete transient-event response coverage

Root cause: the historical event-source selector chose the event-available origin nearest the event before checking W02 eligibility or complete response support. For L15 s=80, this selected an early W02-ineligible origin; the response-profile writer then found no W02 waveform rows and emitted no profile. R1 considers only actual scheduled origins in ascending order, requires event admission, an eligible successful W02 configuration, and complete D09 output coordinates from s−1 through s+m+1 in all four waveform domains with complete transformation and derivative support. Each event/variant/transformation cell now has an explicit disposition; no origin is invented.

The five frozen transient events across Baseline, Compressed-D180, and Delayed-D249 produce 60 principal combinations. Directly applicable isolated-impulse results use the unchanged accepted tolerance and the formula `A/m` across the m response outputs; non-contiguous operands are qualified rather than forced into that formula. Event-specific recovery is reported at s+m; window statistics retain their distinct historical-memory interpretation.

### Principal selection inventory

| Fixture | Variant | Event s | Amplitude | SMA | W02 origin (schedule/session) | Disposition | Waveform rows |
|---|---|---:|---:|---|---|---|---:|
| L07 | baseline | 150 | 40 source-value | E01 | 5 / 167 | evaluated | 16 |
| L07 | baseline | 150 | 40 source-value | E02 | 5 / 167 | evaluated | 20 |
| L07 | baseline | 150 | 40 source-value | E03 | 5 / 167 | evaluated | 24 |
| L07 | baseline | 150 | 40 source-value | E04 | 5 / 167 | evaluated | 32 |
| L07 | baseline | 160 | -30 source-value | E01 | 5 / 167 | evaluated | 16 |
| L07 | baseline | 160 | -30 source-value | E02 | 5 / 167 | evaluated | 20 |
| L07 | baseline | 160 | -30 source-value | E03 | 5 / 167 | evaluated | 24 |
| L07 | baseline | 160 | -30 source-value | E04 | 5 / 167 | evaluated | 32 |
| L07 | baseline | 320 | 25 source-value | E01 | 13 / 335 | evaluated | 16 |
| L07 | baseline | 320 | 25 source-value | E02 | 13 / 335 | evaluated | 20 |
| L07 | baseline | 320 | 25 source-value | E03 | 13 / 335 | evaluated | 24 |
| L07 | baseline | 320 | 25 source-value | E04 | 13 / 335 | evaluated | 32 |
| L07 | compressed-d180 | 150 | 40 source-value | E01 | 5 / 167 | evaluated | 16 |
| L07 | compressed-d180 | 150 | 40 source-value | E02 | 5 / 167 | evaluated | 20 |
| L07 | compressed-d180 | 150 | 40 source-value | E03 | 5 / 167 | evaluated | 24 |
| L07 | compressed-d180 | 150 | 40 source-value | E04 | 5 / 167 | evaluated | 32 |
| L07 | compressed-d180 | 160 | -30 source-value | E01 | 5 / 167 | evaluated | 16 |
| L07 | compressed-d180 | 160 | -30 source-value | E02 | 5 / 167 | evaluated | 20 |
| L07 | compressed-d180 | 160 | -30 source-value | E03 | 5 / 167 | evaluated | 24 |
| L07 | compressed-d180 | 160 | -30 source-value | E04 | 5 / 167 | evaluated | 32 |
| L07 | compressed-d180 | 320 | 25 source-value | E01 | 13 / 335 | evaluated | 16 |
| L07 | compressed-d180 | 320 | 25 source-value | E02 | 13 / 335 | evaluated | 20 |
| L07 | compressed-d180 | 320 | 25 source-value | E03 | 13 / 335 | evaluated | 24 |
| L07 | compressed-d180 | 320 | 25 source-value | E04 | 13 / 335 | evaluated | 32 |
| L07 | delayed-d249 | 150 | 40 source-value | E01 | 5 / 167 | evaluated | 16 |
| L07 | delayed-d249 | 150 | 40 source-value | E02 | 5 / 167 | evaluated | 20 |
| L07 | delayed-d249 | 150 | 40 source-value | E03 | 5 / 167 | evaluated | 24 |
| L07 | delayed-d249 | 150 | 40 source-value | E04 | 5 / 167 | evaluated | 32 |
| L07 | delayed-d249 | 160 | -30 source-value | E01 | 5 / 167 | evaluated | 16 |
| L07 | delayed-d249 | 160 | -30 source-value | E02 | 5 / 167 | evaluated | 20 |
| L07 | delayed-d249 | 160 | -30 source-value | E03 | 5 / 167 | evaluated | 24 |
| L07 | delayed-d249 | 160 | -30 source-value | E04 | 5 / 167 | evaluated | 32 |
| L07 | delayed-d249 | 320 | 25 source-value | E01 | 13 / 335 | evaluated | 16 |
| L07 | delayed-d249 | 320 | 25 source-value | E02 | 13 / 335 | evaluated | 20 |
| L07 | delayed-d249 | 320 | 25 source-value | E03 | 13 / 335 | evaluated | 24 |
| L07 | delayed-d249 | 320 | 25 source-value | E04 | 13 / 335 | evaluated | 32 |
| L15 | baseline | 80 | 30 source-value | E01 | 3 / 125 | evaluated | 16 |
| L15 | baseline | 80 | 30 source-value | E02 | 4 / 146 | evaluated | 20 |
| L15 | baseline | 80 | 30 source-value | E03 | 4 / 146 | evaluated | 24 |
| L15 | baseline | 80 | 30 source-value | E04 | 4 / 146 | evaluated | 32 |
| L15 | baseline | 300 | -20 source-value | E01 | 12 / 314 | evaluated | 16 |
| L15 | baseline | 300 | -20 source-value | E02 | 12 / 314 | evaluated | 20 |
| L15 | baseline | 300 | -20 source-value | E03 | 12 / 314 | evaluated | 24 |
| L15 | baseline | 300 | -20 source-value | E04 | 12 / 314 | evaluated | 32 |
| L15 | compressed-d180 | 80 | 30 source-value | E01 | 3 / 125 | evaluated | 16 |
| L15 | compressed-d180 | 80 | 30 source-value | E02 | 4 / 146 | evaluated | 20 |
| L15 | compressed-d180 | 80 | 30 source-value | E03 | 4 / 146 | evaluated | 24 |
| L15 | compressed-d180 | 80 | 30 source-value | E04 | 4 / 146 | evaluated | 32 |
| L15 | compressed-d180 | 300 | -20 source-value | E01 | 12 / 314 | evaluated | 16 |
| L15 | compressed-d180 | 300 | -20 source-value | E02 | 12 / 314 | evaluated | 20 |
| L15 | compressed-d180 | 300 | -20 source-value | E03 | 12 / 314 | evaluated | 24 |
| L15 | compressed-d180 | 300 | -20 source-value | E04 | 12 / 314 | evaluated | 32 |
| L15 | delayed-d249 | 80 | 30 source-value | E01 | 3 / 125 | evaluated | 16 |
| L15 | delayed-d249 | 80 | 30 source-value | E02 | 4 / 146 | evaluated | 20 |
| L15 | delayed-d249 | 80 | 30 source-value | E03 | 4 / 146 | evaluated | 24 |
| L15 | delayed-d249 | 80 | 30 source-value | E04 | 4 / 146 | evaluated | 32 |
| L15 | delayed-d249 | 300 | -20 source-value | E01 | 12 / 314 | evaluated | 16 |
| L15 | delayed-d249 | 300 | -20 source-value | E02 | 12 / 314 | evaluated | 20 |
| L15 | delayed-d249 | 300 | -20 source-value | E03 | 12 / 314 | evaluated | 24 |
| L15 | delayed-d249 | 300 | -20 source-value | E04 | 12 / 314 | evaluated | 32 |

### L15 first event (s=80; A=+30)

The earliest eligible W02 origin with full response support is selected independently per transformation. At s=80 the expected transformed event contributions for widths 1, 2, 3, and 5 are +30, +15, +10, and +6; event-centered residual/difference values and all coordinates are retained in the source-associated waveform table. The W01 early-origin view is separately labeled and never substitutes for the W02 principal result.

| Variant | SMA | Origin schedule/session | Observed event level contribution | Endpoint residual | First difference at event | Second difference at event | Recovery coordinate |
|---|---|---|---:|---:|---:|---:|---:|
| baseline | E01 | 3 / 125 | 30 | 0 | 30 | 30 | 81 |
| baseline | E02 | 4 / 146 | 15 | 15 | 15 | 15 | 82 |
| baseline | E03 | 4 / 146 | 10 | 20 | 10 | 10 | 83 |
| baseline | E04 | 4 / 146 | 6 | 24 | 6 | 6 | 85 |
| compressed-d180 | E01 | 3 / 125 | 30 | 0 | 30 | 30 | 81 |
| compressed-d180 | E02 | 4 / 146 | 15 | 15 | 15 | 15 | 82 |
| compressed-d180 | E03 | 4 / 146 | 10 | 20 | 10 | 10 | 83 |
| compressed-d180 | E04 | 4 / 146 | 6 | 24 | 6 | 6 | 85 |
| delayed-d249 | E01 | 3 / 125 | 30 | 0 | 30 | 30 | 81 |
| delayed-d249 | E02 | 4 / 146 | 15 | 15 | 15 | 15 | 82 |
| delayed-d249 | E03 | 4 / 146 | 10 | 20 | 10 | 10 | 83 |
| delayed-d249 | E04 | 4 / 146 | 6 | 24 | 6 | 6 | 85 |

The transient response chart includes all five events for each source variant and preserves event-relative coordinate gaps. Solid traces are accepted D09 values; dotted traces are the applicable isolated-event formula.

## F2 — C02 dimensional metadata

Root cause: the report used the first row's `unit`, and the first row was unavailable for W03/W04 groups where the accepted workflow emitted the `unitless` fallback because neither comparison metric had a numerical unit. D05 available rows and metric evidence preserve the signal unit; unavailable metadata is left unchanged. This is a research-reporting selection defect, not an accepted production evidence inconsistency: when both operands are defined, the production workflow rejects mismatched metric units, and the population-SD metric contract states the same unit as levels.

R1 selects a summary unit only from defined D05 comparisons, validates it against the authoritative metric evidence and all other defined rows, and rejects inconsistent defined units. Groups with no defined values use a null summary unit and an explicit no-defined status. Original unavailable-row unit metadata and exact status denominators remain in the accepted D05 table; R1 reports their counts separately.

| Fixture | Variant | Alternate − W02 | Defined / scheduled | Metric and difference unit | Unavailable source-row unit metadata |
|---|---|---:|---:|---|---|
| L07 | baseline | W01 − W02 | 20/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":3}` |
| L07 | baseline | W03 − W02 | 14/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":6,"unitless":3}` |
| L07 | baseline | W04 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L07 | compressed-d180 | W01 − W02 | 20/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":3}` |
| L07 | compressed-d180 | W03 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L07 | compressed-d180 | W04 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L07 | delayed-d249 | W01 − W02 | 20/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":3}` |
| L07 | delayed-d249 | W03 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L07 | delayed-d249 | W04 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L08 | baseline | W01 − W02 | 20/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":3}` |
| L08 | baseline | W03 − W02 | 14/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":6,"unitless":3}` |
| L08 | baseline | W04 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L08 | compressed-d180 | W01 − W02 | 20/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":3}` |
| L08 | compressed-d180 | W03 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L08 | compressed-d180 | W04 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L08 | delayed-d249 | W01 − W02 | 20/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":3}` |
| L08 | delayed-d249 | W03 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L08 | delayed-d249 | W04 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L09 | baseline | W01 − W02 | 20/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":3}` |
| L09 | baseline | W03 − W02 | 14/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":6,"unitless":3}` |
| L09 | baseline | W04 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L09 | compressed-d180 | W01 − W02 | 20/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":3}` |
| L09 | compressed-d180 | W03 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L09 | compressed-d180 | W04 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L09 | delayed-d249 | W01 − W02 | 20/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":3}` |
| L09 | delayed-d249 | W03 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L09 | delayed-d249 | W04 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L14 | baseline | W01 − W02 | 20/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":3}` |
| L14 | baseline | W03 − W02 | 14/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":6,"unitless":3}` |
| L14 | baseline | W04 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L14 | compressed-d180 | W01 − W02 | 20/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":3}` |
| L14 | compressed-d180 | W03 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L14 | compressed-d180 | W04 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L14 | delayed-d249 | W01 − W02 | 20/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":3}` |
| L14 | delayed-d249 | W03 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L14 | delayed-d249 | W04 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L15 | baseline | W01 − W02 | 20/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":3}` |
| L15 | baseline | W03 − W02 | 14/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":6,"unitless":3}` |
| L15 | baseline | W04 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L15 | compressed-d180 | W01 − W02 | 20/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":3}` |
| L15 | compressed-d180 | W03 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L15 | compressed-d180 | W04 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L15 | delayed-d249 | W01 − W02 | 20/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":3}` |
| L15 | delayed-d249 | W03 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |
| L15 | delayed-d249 | W04 − W02 | 13/23 | USD/normalized-adjusted-close | `{"USD/normalized-adjusted-close":7,"unitless":3}` |

The corrected C02 chart is bound to the C02 source table and uses signal-value units for defined signed differences; unavailable values remain gaps.

## F3 — L09 turning-point support and dimensions

R1 requires every scheduled coordinate in the predeclared local bracket (one coordinate before the analytical plateau through one after), the entire exact-maximum plateau, complete source operands, and accepted transformation context. It selects the earliest exact maximum, records the complete plateau, and never interpolates. Internal holes or incomplete operand/context support produce explicit unavailable rows; unrelated fitting-window coordinates need not be contiguous. Complete supported measurements are checked against the frozen piecewise-linear reversal; an unexpected turning coordinate or plateau blocks publication.

Turning coordinate and displacement are reported in scheduled-session-coordinate units. Transformed peak level and peak-level displacement are separately identified in source-value units. The corrected table retains support coordinates, operand mappings, origin, window, transformation, and explicit status.

Corrected L09 status counts over selected actual origins/configurations: `{"evaluated":228,"not-applicable":120,"unavailable":244}`.

With complete local support, turning-coordinate displacement spans 0…2 scheduled-session coordinates and peak-level displacement spans -0.3…0 source-value; unavailable and not-applicable rows are excluded.

Supported turning/plateau/level-displacement values: E01: s=150, plateau 150–150, Δs=0, Δpeak=0 source-value; E02: s=150, plateau 150–151, Δs=0, Δpeak=-0.125 source-value; E03: s=151, plateau 151–151, Δs=1, Δpeak=-0.166666667 source-value; E04: s=152, plateau 152–152, Δs=2, Δpeak=-0.3 source-value.

## F4 — Cutoff-aware eligible-observation coordinates

Root cause: the historical event-source table assigned eligible coordinates from a compressed-D180 ordinal shortcut regardless of the observation's actual admission at the chosen cutoff. R1 builds the eligible coordinate from the zero-based position in the complete ordered source-observation sequence admitted at each origin cutoff. Scheduled coordinate, physical source row, availability, and realized eligible coordinate remain separate; unavailable observations receive no eligible coordinate. Missing D180 and delayed-unavailable D249 are distinct statuses.

At delayed origin s=251, scheduled coordinate 250 maps to eligible coordinate 249, coordinate 251 maps to 250, and D249 remains unavailable. At the first qualifying later actual origin s=272, admitted D249 maps to eligible 249 and following observations map to 250/251. Baseline identity and compressed-D180 removal are also verified. This is targeted coordinate mapping only; comprehensive missing/delayed characterization remains CP2.4.

## Regression and provenance

The R1 tables use accepted D05 and selective accepted D09 evidence only. The original expectations were not changed; the refined selection policy was committed before newly selected outcome review. Manifest inputs bind original CP2.2, accepted CP1 identities, CP2.1/CP2.1 R1 dependencies, frozen expectation revision, policy revision, committed implementation digests, selected origins, table digests/row counts, chart digests/source associations, and this report. PNG byte encoding is environment-dependent; deterministic table content is separately hashed.

### Charts

- `r1_transient_baseline.png` — source tables: `r1_transient_event_response.csv.gz`, `r1_transient_response_waveforms.csv.gz`.
- `r1_transient_compressed-d180.png` — source tables: `r1_transient_event_response.csv.gz`, `r1_transient_response_waveforms.csv.gz`.
- `r1_transient_delayed-d249.png` — source tables: `r1_transient_event_response.csv.gz`, `r1_transient_response_waveforms.csv.gz`.
- `r1_event_coordinate_mappings.png` — source tables: `r1_event_source_waveforms.csv.gz`.
- `r1_c02_unit_corrected.png` — source tables: `r1_c02_unit_summaries.csv.gz`, `acceptedInput:D05_training_window_comparisons.csv`.

Verification time: 118.043s; R1 analysis time: 40.807s; chart-generation time: 3.342s. Selective D09 queries: 58; accepted segment reads observed: 174. Peak observed working set: 1134555136 bytes; compressed tables: 77650 bytes; decoded table content: 2332840 bytes; charts: 1706385 bytes. These are measurements, not guaranteed resource bounds.

Python regressions passed: 109 inherited baseline tests plus 22 focused R1 tests (131 total). The inherited 667-test C# regression and TensorSpace T5 verification remain accepted evidence; no C# rebuild, production numerical change, CP2.3 work, or CP2.4 implementation occurred.
