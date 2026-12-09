# Aetherion A2.1.2.2a.3.3 CP2.1 — Mathematical Control Signals

**Analysis identity:** `aetherion.a2.long-history-cp2-1-analysis.v1:0af4b0e013bbde31874d991dd4f9bce946305237d22c6bc98eb19ad045835c98`<br>
**Research implementation revision:** `49ce78b278c63d602121db4ff8390a925a32f70b`<br>
**HF1 merge / CP2.1 synchronized starting revision:** `5edc9e9950b2aa2d32ecf7923a719a88915defe1`<br>
**Predeclared expectations revision:** `94416d7a7553eb8722f7d4618ba59904045f47c4`<br>
**Accepted D01–D10 identity:** `aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118`<br>
**Accepted D11 identity:** `aetherion.a2.long-history-c03-agreement-extraction.v1:a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d`<br>
**Scope:** descriptive synthetic-control research only; no production numerical execution, evidence regeneration, predictive modeling, or configuration selection.

## Scientific questions and method

The investigation describes how rolling-63/126/252-observation windows and expanding history interact with Identity, SMA2, SMA3, and SMA5 for L01–L06. Baseline is the mathematical control; compressed-D180 and delayed-D249 are qualifications. Candidate indices are scheduled origins, not calendar-day windows. All quantitative tables retain accepted source row associations, status, support, counts, units, and source identities. D09 displays use the deterministic terminal scheduled candidate index 22 for every experiment, selected before viewing plots; this gives the common longest accepted history rather than a favorable waveform.

The frozen, pre-outcome expectations are recorded in `Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_1_PREDECLARED_EXPECTATIONS.md`. They include constant preservation and zero derivatives; linear SMA displacement `b(m−1)/2` with first-difference slope preservation; alternating SMA2 cancellation and odd-width attenuation; the ideal trailing-SMA frequency response for L05/L06, qualified for six-decimal source rounding and binary64 arithmetic. Independent finite-value checks use the accepted `1e−10 + 1e−11·max(|actual|,|reference|)` tolerance. No tolerance was adjusted after outcome inspection.

## Accepted evidence and scope reconciliation

Read-only full verification completed before analysis: D01–D10 identity `aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118`, 11 datasets, 2,617,590 rows, 1,509,068,518 bytes, 27.050s; accepted-complete D11 identity `aetherion.a2.long-history-c03-agreement-extraction.v1:a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d`, 99,360 rows / 73,246,551 bytes, `acceptedComplete=true`, all 99,360 D06 associations reconciled, 46.575s. Analysis-time byte verification covered every accepted dataset and external manifest/report; it took 1.316s.

Selected inventory reconciles to 18 experiments, 414 scheduled origins, 6,624 configuration slots, 4,866 eligible/attempted/successful configurations, 1,758 ineligible configurations, zero failures, 33,696 aggregate records, and 775,008 aggregate-origin associations. The three baseline fixtures each contain 271 successful eligible cells; each compressed and delayed variant contains 270. Eligible is not interchangeable with complete-16 membership; `eligibility_coverage.csv.gz` reports both per scheduled candidate.

## All-origin source-variant ranges

The following W02/E01 ranges use each of the 23 scheduled origins separately for every fixture and source variant. Each range is descriptive across overlapping, dependent origins—not a sampling interval or inferential estimate. Undefined, unavailable, and ineligible statuses remain distinct; variants are not pooled. The accepted scalar values are in `D03_selected_metrics.csv.gz`, while `D03_all_origin_ranges.csv.gz` binds every origin to its D02 eligibility row and, where a metric exists, its D03 source row.

| Fixture | Variant | W02/E01 metric | Minimum–maximum | Valid origins/scheduled | Status counts |
|---|---|---|---|---:|---|
| L01 | baseline | Mean | 100–100 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L01 | baseline | Population SD | 0–0 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L01 | baseline | RMS first difference | 0–0 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L01 | baseline | RMS second difference | 0–0 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L01 | baseline | Net change | 0–0 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L01 | compressed-d180 | Mean | 100–100 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L01 | compressed-d180 | Population SD | 0–0 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L01 | compressed-d180 | RMS first difference | 0–0 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L01 | compressed-d180 | RMS second difference | 0–0 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L01 | compressed-d180 | Net change | 0–0 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L01 | delayed-d249 | Mean | 100–100 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L01 | delayed-d249 | Population SD | 0–0 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L01 | delayed-d249 | RMS first difference | 0–0 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L01 | delayed-d249 | RMS second difference | 0–0 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L01 | delayed-d249 | Net change | 0–0 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L02 | baseline | Mean | 115.625–212.125 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L02 | baseline | Population SD | 9.09298035–9.09298035 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L02 | baseline | RMS first difference | 0.25–0.25 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L02 | baseline | RMS second difference | 0–0 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L02 | baseline | Net change | 31.25–31.25 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L02 | compressed-d180 | Mean | 115.625–212.125 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L02 | compressed-d180 | Population SD | 9.09298035–9.19971025 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L02 | compressed-d180 | RMS first difference | 0.25–0.252982213 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L02 | compressed-d180 | RMS second difference | 0–0.0317500318 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L02 | compressed-d180 | Net change | 31.25–31.5 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L02 | delayed-d249 | Mean | 115.625–212.125 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L02 | delayed-d249 | Population SD | 9.09298035–9.09979581 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L02 | delayed-d249 | RMS first difference | 0.25–0.252982213 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L02 | delayed-d249 | RMS second difference | 0–0.0317500318 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L02 | delayed-d249 | Net change | 31.25–31.5 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L03 | baseline | Mean | 67.875–164.375 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L03 | baseline | Population SD | 9.09298035–9.09298035 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L03 | baseline | RMS first difference | 0.25–0.25 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L03 | baseline | RMS second difference | 0–0 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L03 | baseline | Net change | -31.25–-31.25 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L03 | compressed-d180 | Mean | 67.875–164.375 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L03 | compressed-d180 | Population SD | 9.09298035–9.19971025 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L03 | compressed-d180 | RMS first difference | 0.25–0.252982213 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L03 | compressed-d180 | RMS second difference | 0–0.0317500318 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L03 | compressed-d180 | Net change | -31.5–-31.25 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L03 | delayed-d249 | Mean | 67.875–164.375 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L03 | delayed-d249 | Population SD | 9.09298035–9.09979581 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L03 | delayed-d249 | RMS first difference | 0.25–0.252982213 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L03 | delayed-d249 | RMS second difference | 0–0.0317500318 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L03 | delayed-d249 | Net change | -31.5–-31.25 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L04 | baseline | Mean | 120–120 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L04 | baseline | Population SD | 2–2 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L04 | baseline | RMS first difference | 4–4 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L04 | baseline | RMS second difference | 8–8 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L04 | baseline | Net change | -4–4 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L04 | compressed-d180 | Mean | 119.968254–120 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L04 | compressed-d180 | Population SD | 1.99974803–2 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L04 | compressed-d180 | RMS first difference | 3.98396787–4 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L04 | compressed-d180 | RMS second difference | 7.95146568–8 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L04 | compressed-d180 | Net change | -4–4 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L04 | delayed-d249 | Mean | 120–120 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L04 | delayed-d249 | Population SD | 2–2 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L04 | delayed-d249 | RMS first difference | 3.98396787–4 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L04 | delayed-d249 | RMS second difference | 7.95146568–8 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L04 | delayed-d249 | Net change | -4–4 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L05 | baseline | Mean | 119.837843–120.162157 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L05 | baseline | Population SD | 2.7952631–2.85649255 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L05 | baseline | RMS first difference | 0.873964968–0.895754821 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L05 | baseline | RMS second difference | 0.27357889–0.28011484 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L05 | baseline | Net change | -5.587209–5.587209 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L05 | compressed-d180 | Mean | 119.837843–120.180816 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L05 | compressed-d180 | Population SD | 2.7952631–2.86304415 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L05 | compressed-d180 | RMS first difference | 0.873964968–0.912736157 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L05 | compressed-d180 | RMS second difference | 0.27357889–0.329758943 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L05 | compressed-d180 | Net change | -6.472136–5.587209 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L05 | delayed-d249 | Mean | 119.837843–120.162157 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L05 | delayed-d249 | Population SD | 2.7952631–2.85649255 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L05 | delayed-d249 | RMS first difference | 0.873964968–0.904086026 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L05 | delayed-d249 | RMS second difference | 0.27357889–0.321673644 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L05 | delayed-d249 | Net change | -5.587209–5.587209 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L06 | baseline | Mean | 130–130 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L06 | baseline | Population SD | 2.54950976–2.54950976 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L06 | baseline | RMS first difference | 1.4282425–1.43706025 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L06 | baseline | RMS second difference | 1.08566358–1.09758063 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L06 | baseline | Net change | -1.779081–1.655323 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L06 | compressed-d180 | Mean | 129.989981–130.036877 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L06 | compressed-d180 | Population SD | 2.54927195–2.57626896 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L06 | compressed-d180 | RMS first difference | 1.4282425–1.47269508 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L06 | compressed-d180 | RMS second difference | 1.08566358–1.19431254 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L06 | compressed-d180 | Net change | -1.779081–1.655323 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L06 | delayed-d249 | Mean | 130–130.036674 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L06 | delayed-d249 | Population SD | 2.51900587–2.54950976 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L06 | delayed-d249 | RMS first difference | 1.4282425–1.4410942 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L06 | delayed-d249 | RMS second difference | 1.08566358–1.13045078 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |
| L06 | delayed-d249 | Net change | -1.779081–1.655323 USD/normalized-adjusted-close | 20/23 | `{"Available":20,"Ineligible":3}` |

## Quantitative observations: baseline terminal W02 controls

The following table is read from accepted D03 scalar metrics at scheduled candidate index 22; values are not recomputed. `NA` indicates the accepted status/value was not drawable, not zero.

| Fixture | Transform | Mean | Population SD | RMS first difference | RMS second difference | Residual RMS | Net change |
|---|---:|---:|---:|---:|---:|---:|---:|
| L01 | E01 | 100 | 0 | 0 | 0 | 0 | 0 |
| L01 | E02 | 100 | 0 | 0 | 0 | 0 | 0 |
| L01 | E03 | 100 | 0 | 0 | 0 | 0 | 0 |
| L01 | E04 | 100 | 0 | 0 | 0 | 0 | 0 |
| L02 | E01 | 212.125 | 9.09298035 | 0.25 | 0 | 0 | 31.25 |
| L02 | E02 | 212 | 9.09298035 | 0.25 | 0 | 0.125 | 31.25 |
| L02 | E03 | 211.875 | 9.09298035 | 0.25 | 0 | 0.25 | 31.25 |
| L02 | E04 | 211.625 | 9.09298035 | 0.25 | 0 | 0.5 | 31.25 |
| L03 | E01 | 67.875 | 9.09298035 | 0.25 | 0 | 0 | -31.25 |
| L03 | E02 | 68 | 9.09298035 | 0.25 | 0 | 0.125 | -31.25 |
| L03 | E03 | 68.125 | 9.09298035 | 0.25 | 0 | 0.25 | -31.25 |
| L03 | E04 | 68.375 | 9.09298035 | 0.25 | 0 | 0.5 | -31.25 |
| L04 | E01 | 120 | 2 | 4 | 8 | 0 | -4 |
| L04 | E02 | 120 | 0 | 0 | 0 | 2 | 0 |
| L04 | E03 | 120 | 0.666666667 | 1.33333333 | 2.66666667 | 1.33333333 | -1.33333333 |
| L04 | E04 | 120 | 0.4 | 0.8 | 1.6 | 1.6 | -0.8 |
| L05 | E01 | 120.074535 | 2.80706007 | 0.891634469 | 0.274839155 | 0 | -5.040294 |
| L05 | E02 | 120.095313 | 2.78140874 | 0.877521209 | 0.272406769 | 0.444130215 | -4.520147 |
| L05 | E03 | 120.112303 | 2.73383271 | 0.856052692 | 0.26783229 | 0.876374124 | -3.869484 |
| L05 | E04 | 120.132245 | 2.57187377 | 0.793889902 | 0.252114291 | 1.67784467 | -2.3216904 |
| L06 | E01 | 130 | 2.54950976 | 1.42943238 | 1.08876369 | 0 | 1.655323 |
| L06 | E02 | 130 | 2.44699779 | 1.32588455 | 0.982897971 | 0.715682753 | 0.786008 |
| L06 | E03 | 130 | 2.29508416 | 1.16429567 | 0.827583501 | 1.33500623 | 0.0787803333 |
| L06 | E04 | 130 | 1.93978274 | 0.788900266 | 0.44508526 | 2.12147089 | -0.2953804 |

### Ideal periodic and alternating controls

The next table is the predeclared ideal response, not an observed production result. L05 uses a rounded period-20 component; L06 combines rounded period-18 and period-7 components. The accepted full-window lengths span 3.15/6.3/12.6 period-20 cycles and 3.5/7/14 period-18 plus 9/18/36 period-7 cycles for W01/W02/W03.

| Fixture/component | Period | Width | Gain | Output amplitude | Phase (radians) | Delay (observations) |
|---|---:|---:|---:|---:|---:|---:|
| L05 single period-20 component | 20 | 2 | 0.987688341 | 3.95075336 | -0.15707963267948966 | 0.5 |
| L05 single period-20 component | 20 | 3 | 0.967371011 | 3.86948404 | -0.3141592653589793 | 1.0 |
| L05 single period-20 component | 20 | 5 | 0.904029404 | 3.61611762 | -0.6283185307179586 | 2.0 |
| L06 period-18 component | 18 | 2 | 0.984807753 | 2.95442326 | -0.17453292519943295 | 0.5 |
| L06 period-18 component | 18 | 3 | 0.959795081 | 2.87938524 | -0.3490658503988659 | 1.0 |
| L06 period-18 component | 18 | 5 | 0.882294826 | 2.64688448 | -0.6981317007977318 | 2.0 |
| L06 period-7 component | 7 | 2 | 0.900968868 | 1.80193774 | -0.4487989505128276 | 0.5 |
| L06 period-7 component | 7 | 3 | 0.748993201 | 1.4979864 | -0.8975979010256552 | 1.0 |
| L06 period-7 component | 7 | 5 | 0.360387547 | 0.720775094 | -1.7951958020513104 | 2.0 |
| L04 alternating period-2 component | 2 | 1 | 1 | 2 | 0 | 0.0 |
| L04 alternating period-2 component | 2 | 2 | 0 | 0 | 0 | 0.5 |
| L04 alternating period-2 component | 2 | 3 | 0.333333333 | 0.666666667 | 0 | 1.0 |
| L04 alternating period-2 component | 2 | 5 | 0.2 | 0.4 | 0 | 2.0 |

### Family interpretations and expectation classifications

- **L01:** 96 endpoint/residual/derivative checks were consistent with the frozen control or its declared support/source representation; 0 not applicable; 0 unexpected. See `analytical_expectation_checks.csv.gz` for every expected/observed value and tolerance.
- **L02:** 192 endpoint/residual/derivative checks were consistent with the frozen control or its declared support/source representation; 0 not applicable; 0 unexpected. See `analytical_expectation_checks.csv.gz` for every expected/observed value and tolerance.
- **L03:** 192 endpoint/residual/derivative checks were consistent with the frozen control or its declared support/source representation; 0 not applicable; 0 unexpected. See `analytical_expectation_checks.csv.gz` for every expected/observed value and tolerance.
- **L04:** 96 endpoint/residual/derivative checks were consistent with the frozen control or its declared support/source representation; 0 not applicable; 0 unexpected. See `analytical_expectation_checks.csv.gz` for every expected/observed value and tolerance.
- **L05:** 96 endpoint/residual/derivative checks were consistent with the frozen control or its declared support/source representation; 0 not applicable; 0 unexpected. See `analytical_expectation_checks.csv.gz` for every expected/observed value and tolerance.
- **L06:** 96 endpoint/residual/derivative checks were consistent with the frozen control or its declared support/source representation; 0 not applicable; 0 unexpected. See `analytical_expectation_checks.csv.gz` for every expected/observed value and tolerance.

L01 is interpreted against exact constant preservation; zero roughness ratios/reductions with zero Identity denominator remain undefined in D04, not zero or one. L02/L03 are sign-reflection controls; endpoint level displacement is distinct from slope preservation. L04 cancellation/attenuation is descriptive and is not labeled beneficial. L05/L06 are compared both with the ideal response and with the trailing mean of the frozen rounded source representation; no exact ideal sinusoidal claim is made for rounded source values. Full-window descriptive SD changes with finite support/cycle count and does not imply a common-coordinate effect.

The `analytical_expectation_checks.csv.gz` classifications use: consistent with analytical expectation; consistent after accounting for support/source representation; not applicable under support; or unexpected and requiring investigation. A discrepancy outside the accepted independent numerical tolerance would block the affected interpretation; production code was not modified.

## C01 transformation sensitivity

`D04_C01_transformations.csv.gz` preserves complete-four-way primary and pair-specific supplementary populations separately, including exact expected/realized counts, direction contingency arrays, ratios, reductions, net-change differences, statuses, and source rows. `c01_roughness_ratios.png` and `c01_direction_agreement.png` show baseline-origin trajectories with support role faceted. Undefined ratios/reductions are gaps. Compressed and delayed data remain available in the source table and are not pooled with baseline.

For L04 the alternating fixture directly exposes even-width cancellation and odd-width attenuation. Interpret direction agreement together with the 3×3 contingency counts and denominators; an agreement fraction alone conceals direction-class occupancy. Complete-four-way and pair-specific counts are not interchangeable.


### Baseline W02 — complete-fourway-primary

| Fixture | SMA | Roughness ratio (status; realized/expected support) | Roughness reduction (status) | Direction agreement (status; matching/total pairs) | Direction contingency (row-major 3×3) | Net-change difference (status) |
|---|---|---|---|---|---|---|
| L01 | E02 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |
| L01 | E03 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |
| L01 | E04 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |
| L02 | E02 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |
| L02 | E03 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |
| L02 | E04 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |
| L03 | E02 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |
| L03 | E03 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |
| L03 | E04 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |
| L04 | E02 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |
| L04 | E03 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |
| L04 | E04 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |
| L05 | E02 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |
| L05 | E03 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |
| L05 | E04 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |
| L06 | E02 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |
| L06 | E03 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |
| L06 | E04 | NA [Unavailable]; NA | NA [Unavailable] | NA [Unavailable]; NA | `\N` | NA [Unavailable] |

### Baseline W02 — pair-specific-supplementary

| Fixture | SMA | Roughness ratio (status; realized/expected support) | Roughness reduction (status) | Direction agreement (status; matching/total pairs) | Direction contingency (row-major 3×3) | Net-change difference (status) |
|---|---|---|---|---|---|---|
| L01 | E02 | NA [MathematicallyUndefined]; 125/125 | NA [MathematicallyUndefined] | 1 [Available]; 125/125 | `[0,0,0,0,125,0,0,0,0]` | 0 [Available] |
| L01 | E03 | NA [MathematicallyUndefined]; 125/125 | NA [MathematicallyUndefined] | 1 [Available]; 125/125 | `[0,0,0,0,125,0,0,0,0]` | 0 [Available] |
| L01 | E04 | NA [MathematicallyUndefined]; 125/125 | NA [MathematicallyUndefined] | 1 [Available]; 125/125 | `[0,0,0,0,125,0,0,0,0]` | 0 [Available] |
| L02 | E02 | 1 [Available]; 125/125 | 0 [Available] | 1 [Available]; 125/125 | `[0,0,0,0,0,0,0,0,125]` | 0 [Available] |
| L02 | E03 | 1 [Available]; 125/125 | 0 [Available] | 1 [Available]; 125/125 | `[0,0,0,0,0,0,0,0,125]` | 0 [Available] |
| L02 | E04 | 1 [Available]; 125/125 | 0 [Available] | 1 [Available]; 125/125 | `[0,0,0,0,0,0,0,0,125]` | 0 [Available] |
| L03 | E02 | 1 [Available]; 125/125 | 0 [Available] | 1 [Available]; 125/125 | `[125,0,0,0,0,0,0,0,0]` | 0 [Available] |
| L03 | E03 | 1 [Available]; 125/125 | 0 [Available] | 1 [Available]; 125/125 | `[125,0,0,0,0,0,0,0,0]` | 0 [Available] |
| L03 | E04 | 1 [Available]; 125/125 | 0 [Available] | 1 [Available]; 125/125 | `[125,0,0,0,0,0,0,0,0]` | 0 [Available] |
| L04 | E02 | 0 [Available]; 125/125 | 1 [Available] | 0 [Available]; 0/125 | `[0,63,0,0,0,0,0,62,0]` | 4 [Available] |
| L04 | E03 | 0.333333333 [Available]; 125/125 | 0.666666667 [Available] | 1 [Available]; 125/125 | `[63,0,0,0,0,0,0,0,62]` | 2.66666667 [Available] |
| L04 | E04 | 0.2 [Available]; 125/125 | 0.8 [Available] | 1 [Available]; 125/125 | `[63,0,0,0,0,0,0,0,62]` | 3.2 [Available] |
| L05 | E02 | 0.984171474 [Available]; 125/125 | 0.0158285263 [Available] | 0.904 [Available]; 113/125 | `[59,6,0,0,0,0,0,6,54]` | 0.520147 [Available] |
| L05 | E03 | 0.960093763 [Available]; 125/125 | 0.039906237 [Available] | 0.904 [Available]; 113/125 | `[59,0,6,0,0,0,6,0,54]` | 1.17081 [Available] |
| L05 | E04 | 0.890375966 [Available]; 125/125 | 0.109624034 [Available] | 0.8 [Available]; 100/125 | `[52,0,13,0,0,0,12,0,48]` | 2.7186036 [Available] |
| L06 | E02 | 0.927560179 [Available]; 125/125 | 0.0724398208 [Available] | 0.848 [Available]; 106/125 | `[52,0,9,2,0,0,8,0,54]` | -0.869315 [Available] |
| L06 | E03 | 0.81451609 [Available]; 125/125 | 0.18548391 [Available] | 0.696 [Available]; 87/125 | `[43,0,18,2,0,0,16,2,44]` | -1.57654267 [Available] |
| L06 | E04 | 0.551897578 [Available]; 125/125 | 0.448102422 [Available] | 0.528 [Available]; 66/125 | `[33,0,28,2,0,0,27,2,33]` | -1.9507034 [Available] |

## C02 full-window sensitivity

`D05_C02_windows.csv.gz` preserves W02 and alternate W01/W03/W04 full-window values/statuses, signed differences, units, fitting boundaries, and output counts. The population-SD display is a full-window example only; it is not a common-coordinate comparison. Other accepted full-window metrics remain in the table. `c02_population_sd_differences.png` plots baseline SD differences by scheduled origin; gaps preserve unavailable/undefined statuses.


| Fixture | Alternate | W02 reference (value/status; n; start) | Alternate (value/status; n; start) | Signed alternate−W02 (value/status; unit) |
|---|---|---|---|---|
| L01 | W01 | 0 [Available]; n=126; 2023-07-20 | 0 [Available]; n=63; 2023-10-18 | 0 [Available]; USD/normalized-adjusted-close |
| L01 | W03 | 0 [Available]; n=126; 2023-07-20 | 0 [Available]; n=252; 2023-01-17 | 0 [Available]; USD/normalized-adjusted-close |
| L01 | W04 | 0 [Available]; n=126; 2023-07-20 | 0 [Available]; n=512; 2022-01-03 | 0 [Available]; USD/normalized-adjusted-close |
| L02 | W01 | 9.09298035 [Available]; n=126; 2023-07-20 | 4.54606057 [Available]; n=63; 2023-10-18 | -4.54691979 [Available]; USD/normalized-adjusted-close |
| L02 | W03 | 9.09298035 [Available]; n=126; 2023-07-20 | 18.1863903 [Available]; n=252; 2023-01-17 | 9.09340994 [Available]; USD/normalized-adjusted-close |
| L02 | W04 | 9.09298035 [Available]; n=126; 2023-07-20 | 36.9503468 [Available]; n=512; 2022-01-03 | 27.8573664 [Available]; USD/normalized-adjusted-close |
| L03 | W01 | 9.09298035 [Available]; n=126; 2023-07-20 | 4.54606057 [Available]; n=63; 2023-10-18 | -4.54691979 [Available]; USD/normalized-adjusted-close |
| L03 | W03 | 9.09298035 [Available]; n=126; 2023-07-20 | 18.1863903 [Available]; n=252; 2023-01-17 | 9.09340994 [Available]; USD/normalized-adjusted-close |
| L03 | W04 | 9.09298035 [Available]; n=126; 2023-07-20 | 36.9503468 [Available]; n=512; 2022-01-03 | 27.8573664 [Available]; USD/normalized-adjusted-close |
| L04 | W01 | 2 [Available]; n=126; 2023-07-20 | 1.99974803 [Available]; n=63; 2023-10-18 | -0.000251968505 [Available]; USD/normalized-adjusted-close |
| L04 | W03 | 2 [Available]; n=126; 2023-07-20 | 2 [Available]; n=252; 2023-01-17 | 0 [Available]; USD/normalized-adjusted-close |
| L04 | W04 | 2 [Available]; n=126; 2023-07-20 | 2 [Available]; n=512; 2022-01-03 | 0 [Available]; USD/normalized-adjusted-close |
| L05 | W01 | 2.80706007 [Available]; n=126; 2023-07-20 | 2.76903434 [Available]; n=63; 2023-10-18 | -0.0380257261 [Available]; USD/normalized-adjusted-close |
| L05 | W03 | 2.80706007 [Available]; n=126; 2023-07-20 | 2.81664449 [Available]; n=252; 2023-01-17 | 0.00958442803 [Available]; USD/normalized-adjusted-close |
| L05 | W04 | 2.80706007 [Available]; n=126; 2023-07-20 | 2.82303619 [Available]; n=512; 2022-01-03 | 0.0159761197 [Available]; USD/normalized-adjusted-close |
| L06 | W01 | 2.54950976 [Available]; n=126; 2023-07-20 | 2.53144396 [Available]; n=63; 2023-10-18 | -0.0180657988 [Available]; USD/normalized-adjusted-close |
| L06 | W03 | 2.54950976 [Available]; n=126; 2023-07-20 | 2.54950976 [Available]; n=252; 2023-01-17 | 0 [Available]; USD/normalized-adjusted-close |
| L06 | W04 | 2.54950976 [Available]; n=126; 2023-07-20 | 2.54844106 [Available]; n=512; 2022-01-03 | -0.00106869553 [Available]; USD/normalized-adjusted-close |

## C03 common-coordinate sensitivity and D11 agreement

`D06_C03_common_coordinates.csv.gz` retains Levels, endpoint-aligned residuals, first differences, and second differences with expected/realized support identities/counts and point-evidence counts. `matrix-wide-primary-all-16` remains separate from `pair-specific-supplementary`. The plotted E01 view is a deterministic subset for legibility; all four domains, windows, transformations, roles, and variants are in the source table. These values are common-coordinate summaries, unlike C02.

`D11_agreement_summary.csv.gz` sums the accepted true/false/unestablished/unavailable/not-applicable/failure counts and exact denominators across the explicitly identified 23 scheduled origins within each population. The D11 chart uses L04 baseline, W02 vs W01, E01 Levels for a deterministic alternating-control view. Endpoint, ordered-stencil, exact-local-context, and numerical predicates are independent: numerical equality does not imply matching context. Zero-point and unavailable statuses are not false observations.

### Terminal-origin C03 level/residual/derivative differences

For each baseline fixture, the table is W02 versus W01, E01, scheduled candidate 22; the two accepted support roles remain separate.

| Fixture | Domain | Support role | Signed mean difference (status; points/realized) | Unit |
|---|---|---|---|---|
| L01 | Levels | matrix-wide-primary-all-16 | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L01 | Levels | pair-specific-supplementary | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L01 | EndpointAlignedResiduals | matrix-wide-primary-all-16 | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L01 | EndpointAlignedResiduals | pair-specific-supplementary | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L01 | FirstDifferences | matrix-wide-primary-all-16 | 0 [Available]; 62/62 | USD/normalized-adjusted-close |
| L01 | FirstDifferences | pair-specific-supplementary | 0 [Available]; 62/62 | USD/normalized-adjusted-close |
| L01 | SecondDifferences | matrix-wide-primary-all-16 | 0 [Available]; 61/61 | USD/normalized-adjusted-close |
| L01 | SecondDifferences | pair-specific-supplementary | 0 [Available]; 61/61 | USD/normalized-adjusted-close |
| L02 | Levels | matrix-wide-primary-all-16 | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L02 | Levels | pair-specific-supplementary | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L02 | EndpointAlignedResiduals | matrix-wide-primary-all-16 | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L02 | EndpointAlignedResiduals | pair-specific-supplementary | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L02 | FirstDifferences | matrix-wide-primary-all-16 | 0 [Available]; 62/62 | USD/normalized-adjusted-close |
| L02 | FirstDifferences | pair-specific-supplementary | 0 [Available]; 62/62 | USD/normalized-adjusted-close |
| L02 | SecondDifferences | matrix-wide-primary-all-16 | 0 [Available]; 61/61 | USD/normalized-adjusted-close |
| L02 | SecondDifferences | pair-specific-supplementary | 0 [Available]; 61/61 | USD/normalized-adjusted-close |
| L03 | Levels | matrix-wide-primary-all-16 | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L03 | Levels | pair-specific-supplementary | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L03 | EndpointAlignedResiduals | matrix-wide-primary-all-16 | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L03 | EndpointAlignedResiduals | pair-specific-supplementary | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L03 | FirstDifferences | matrix-wide-primary-all-16 | 0 [Available]; 62/62 | USD/normalized-adjusted-close |
| L03 | FirstDifferences | pair-specific-supplementary | 0 [Available]; 62/62 | USD/normalized-adjusted-close |
| L03 | SecondDifferences | matrix-wide-primary-all-16 | 0 [Available]; 61/61 | USD/normalized-adjusted-close |
| L03 | SecondDifferences | pair-specific-supplementary | 0 [Available]; 61/61 | USD/normalized-adjusted-close |
| L04 | Levels | matrix-wide-primary-all-16 | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L04 | Levels | pair-specific-supplementary | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L04 | EndpointAlignedResiduals | matrix-wide-primary-all-16 | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L04 | EndpointAlignedResiduals | pair-specific-supplementary | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L04 | FirstDifferences | matrix-wide-primary-all-16 | 0 [Available]; 62/62 | USD/normalized-adjusted-close |
| L04 | FirstDifferences | pair-specific-supplementary | 0 [Available]; 62/62 | USD/normalized-adjusted-close |
| L04 | SecondDifferences | matrix-wide-primary-all-16 | 0 [Available]; 61/61 | USD/normalized-adjusted-close |
| L04 | SecondDifferences | pair-specific-supplementary | 0 [Available]; 61/61 | USD/normalized-adjusted-close |
| L05 | Levels | matrix-wide-primary-all-16 | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L05 | Levels | pair-specific-supplementary | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L05 | EndpointAlignedResiduals | matrix-wide-primary-all-16 | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L05 | EndpointAlignedResiduals | pair-specific-supplementary | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L05 | FirstDifferences | matrix-wide-primary-all-16 | 0 [Available]; 62/62 | USD/normalized-adjusted-close |
| L05 | FirstDifferences | pair-specific-supplementary | 0 [Available]; 62/62 | USD/normalized-adjusted-close |
| L05 | SecondDifferences | matrix-wide-primary-all-16 | 0 [Available]; 61/61 | USD/normalized-adjusted-close |
| L05 | SecondDifferences | pair-specific-supplementary | 0 [Available]; 61/61 | USD/normalized-adjusted-close |
| L06 | Levels | matrix-wide-primary-all-16 | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L06 | Levels | pair-specific-supplementary | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L06 | EndpointAlignedResiduals | matrix-wide-primary-all-16 | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L06 | EndpointAlignedResiduals | pair-specific-supplementary | 0 [Available]; 63/63 | USD/normalized-adjusted-close |
| L06 | FirstDifferences | matrix-wide-primary-all-16 | 0 [Available]; 62/62 | USD/normalized-adjusted-close |
| L06 | FirstDifferences | pair-specific-supplementary | 0 [Available]; 62/62 | USD/normalized-adjusted-close |
| L06 | SecondDifferences | matrix-wide-primary-all-16 | 0 [Available]; 61/61 | USD/normalized-adjusted-close |
| L06 | SecondDifferences | pair-specific-supplementary | 0 [Available]; 61/61 | USD/normalized-adjusted-close |

### D11 predicate counts across 23 scheduled origins

The exact denominators below sum only within each identified fixture/variant/window pair/transformation/domain/support-role population. They do not represent independent origins.

| Support role | Predicate | True | False | Unestablished | Unavailable | Not applicable | Failure | Exact denominator | Row statuses |
|---|---|---:|---:|---:|---:|---:|---:|---:|---|
| matrix-wide-primary-all-16 | endpoint | 819 | 0 | 0 | 10 | 0 | 0 | 819 | `{"Available":13,"Unavailable":10}` |
| matrix-wide-primary-all-16 | stencil | 819 | 0 | 0 | 10 | 0 | 0 | 819 | `{"Available":13,"Unavailable":10}` |
| matrix-wide-primary-all-16 | context | 819 | 0 | 0 | 10 | 0 | 0 | 819 | `{"Available":13,"Unavailable":10}` |
| matrix-wide-primary-all-16 | numerical | 819 | 0 | 0 | 10 | 0 | 0 | 819 | `{"Available":13,"Unavailable":10}` |
| pair-specific-supplementary | endpoint | 1260 | 0 | 0 | 3 | 0 | 0 | 1260 | `{"Available":20,"Unavailable":3}` |
| pair-specific-supplementary | stencil | 1260 | 0 | 0 | 3 | 0 | 0 | 1260 | `{"Available":20,"Unavailable":3}` |
| pair-specific-supplementary | context | 1260 | 0 | 0 | 3 | 0 | 0 | 1260 | `{"Available":20,"Unavailable":3}` |
| pair-specific-supplementary | numerical | 1260 | 0 | 0 | 3 | 0 | 0 | 1260 | `{"Available":20,"Unavailable":3}` |

## Charts, tables, and provenance

Every PNG is linked to one or more machine-readable source tables in `analysis_manifest.v1.json`. The chart inventory is:

- `waveform_levels.png` — source: `waveform_levels.csv.gz`, `D10_selected_annotations.csv.gz`; 2857501 bytes; PNG encoding is environment-dependent.
- `waveform_residuals.png` — source: `waveform_residuals.csv.gz`, `D10_selected_annotations.csv.gz`; 3328995 bytes; PNG encoding is environment-dependent.
- `first_differences.png` — source: `waveform_differences.csv.gz`, `D10_selected_annotations.csv.gz`; 2186539 bytes; PNG encoding is environment-dependent.
- `second_differences.png` — source: `waveform_differences.csv.gz`, `D10_selected_annotations.csv.gz`; 1717758 bytes; PNG encoding is environment-dependent.
- `metric_trajectories.png` — source: `D03_selected_metrics.csv.gz`; 379701 bytes; PNG encoding is environment-dependent.
- `c01_roughness_ratios.png` — source: `D04_C01_transformations.csv.gz`; 290358 bytes; PNG encoding is environment-dependent.
- `c01_direction_agreement.png` — source: `D04_C01_transformations.csv.gz`; 278848 bytes; PNG encoding is environment-dependent.
- `c02_population_sd_differences.png` — source: `D05_C02_windows.csv.gz`; 539494 bytes; PNG encoding is environment-dependent.
- `c03_common_coordinate_differences.png` — source: `D06_C03_common_coordinates.csv.gz`; 280252 bytes; PNG encoding is environment-dependent.
- `d11_agreement_predicates.png` — source: `D11_agreement_summary.csv.gz`, `D11_selected_agreement.csv.gz`; 82441 bytes; PNG encoding is environment-dependent.
- `eligibility_coverage.png` — source: `eligibility_coverage.csv.gz`, `D07_selected_membership.csv.gz`; 368746 bytes; PNG encoding is environment-dependent.

All `.csv.gz` tables contain deterministic UTF-8, LF-terminated CSV content, and preserve accepted source values/status fields; only explicitly labeled derived summaries are calculated by this research implementation. The manifest binds both accepted extraction identities, the full accepted input digest inventory, selected experiment inventory, implementation/schema digests, deterministic table digests, chart digests/source associations, and this report. PNG hashes are provenance records but excluded from the deterministic analysis identity.
The isolated plotting stack is pinned in `Aetherion/research/cp2_1/requirements.txt`; recorded versions: `{"contourpy":"1.4.0","cycler":"0.12.1","fonttools":"4.69.1","kiwisolver":"1.5.1","matplotlib":"3.11.2","numpy":"2.5.5","packaging":"26.4","pillow":"13.0.0","pyparsing":"3.3.3","python-dateutil":"4.0.0","tzdata":"2026.6"}`. It is not a production dependency.

## Resource observations

Analysis elapsed time (selected table streaming, D09 selective retrieval, and derived summaries): 84.731s. Chart generation: 27.445s. Selective D09 query calls: 54 ({'external-warmup': 18, 'original-fitting': 18, 'transformation-context': 18}); accepted segment reads observed: 162. Peak process working set observed: 2205913088 bytes. Gzip CSV artifacts: 28167766 bytes; decoded deterministic CSV content: 686087163 bytes; PNGs: 12310633 bytes. These are measurements, not guaranteed memory/time bounds.

## Limitations and CP2.2 readiness

The study contains six deterministic synthetic fixtures and three accepted source variants, not a population sample. Scheduled origins and overlapping windows are dependent; no p-values, confidence intervals, significance, or independent-replication claims are made. L05/L06 source rounding and binary64 trigonometry limit ideal-waveform exactness. Detailed D09 charts use the common terminal candidate index only; comprehensive availability characterization remains CP2.4. C03 chart display uses E01 for legibility while the accepted table is complete. There is no FFT, spectral peak detection, curve fitting, forecasting, real-market evidence, or preferred window/transformation selection.
No independently verified backup of the external accepted artifact root is available; local results are not a durable archive. The inherited 667-test C# regression and TensorSpace T5 verification remain accepted prior evidence and were not rerun for CP2.1.

CP2.1 delivers descriptive evidence and reusable conventions; it does not begin CP2.2. Subsequent investigation may use these accepted source tables, schemas, chart conventions, and deterministic provenance pattern after scientific review. No production changes, TensorSpace changes, evidence regeneration, or numerical experiment reruns occurred.
