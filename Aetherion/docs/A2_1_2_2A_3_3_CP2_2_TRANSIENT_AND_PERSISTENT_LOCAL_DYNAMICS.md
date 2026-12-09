# Aetherion A2.1.2.2a.3.3 CP2.2 — Transient and Persistent Local Dynamics

**Analysis identity:** `aetherion.a2.long-history-cp2-2-local-dynamics.v1:251c584b7d514a948a2e56cdabf406d6f3215d37c345dd871c29fec590100364`
**Starting revision:** `a44b5ea7a4459bbfa9c6bb99d2f14e25d6bb6032`
**Expectation revision:** `23e8cccaa9f766dbeac4ee640814bb0d7330e92f`
**Accepted D01–D10 identity:** `aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118`
**Accepted D11 identity:** `aetherion.a2.long-history-c03-agreement-extraction.v1:a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d`
**CP2.1 analysis / R1 identities:** `aetherion.a2.long-history-cp2-1-analysis.v1:0af4b0e013bbde31874d991dd4f9bce946305237d22c6bc98eb19ad045835c98` / `aetherion.a2.long-history-cp2-1-refinement.v1:1b5de3c934c663904521445609d9308206979f6400e63398a02e1a365002991e`
**Scope:** descriptive frozen synthetic controls; no production numerical rerun, statistical inference, ranking, prediction, market or investment claim.

## Integrity, inventory, and provenance

Read-only D01–D10 verification passed before outcome inspection: 45 experiments, 11 datasets, 2,617,590 records; accepted identity unchanged. Accepted-complete D11 returned `acceptedComplete=true` for 45 experiments, 99,360 rows, and all 99,360 D06 associations; accepted identity unchanged. CP2.1's 20-table/11-chart package and R1's six-table/two-chart package verify against their original manifest identities. R1's immutable archived report verifies; the later accepted closure copy is a separate document revision and is not substituted for the bound package report.

The CP2.2 selected inventory reconciles to **15 experiments, 345 scheduled origins, 5520 configuration slots, 4055 eligible/attempted/successful configurations, 1465 ineligible configurations, 0 failures, 28080 accepted aggregate records, and 645840 aggregate-origin associations**. All scheduled origins, including early partial configurations, are retained. The complete per-experiment reconciliation is `scope_inventory.csv.gz`; each origin/configuration slot is preserved in `origin_inventory.csv.gz`.

The predeclared expectations were committed before inspecting outcomes. All quantitative tables retain accepted evidence identity, coordinates, support/status and denominators; accepted D08 aggregates are preserved rather than recomputed. Research-only all-origin ranges use the deterministic mean/min/max of defined D03 scalar rows within each fixture/variant/window/transformation/metric/unit group; D08 remains authoritative for production aggregates.

## Family-specific descriptive findings

All accepted D03 scalar metrics are summarized for every fixture, variant, window and transformation in `all_origin_metric_ranges.csv.gz`; it retains exact metric/unit, defined-origin denominator, coverage, support range, and status counts. The following is the explicitly scoped W02/E01 population-SD trajectory summary (the 23 scheduled origins overlap and are dependent; these ranges are not inferential intervals):

| Fixture | Variant | Mean across defined origins | Min–max | Defined / scheduled (coverage) | Unit | Status counts |
|---|---|---:|---:|---:|---|---|
| L07 | baseline | 2.0015905025033378 | 0–4.4536469354279999 | 20/23 (0.86956521739130432) | USD/normalized-adjusted-close | `{"Available":20,"Ineligible":3}` |
| L07 | compressed-d180 | 2.0015905025033378 | 0–4.4536469354279999 | 20/23 (0.86956521739130432) | USD/normalized-adjusted-close | `{"Available":20,"Ineligible":3}` |
| L07 | delayed-d249 | 2.0015905025033378 | 0–4.4536469354279999 | 20/23 (0.86956521739130432) | USD/normalized-adjusted-close | `{"Available":20,"Ineligible":3}` |
| L08 | baseline | 0.93437868377572664 | 0–3.9954622787434344 | 20/23 (0.86956521739130432) | USD/normalized-adjusted-close | `{"Available":20,"Ineligible":3}` |
| L08 | compressed-d180 | 0.945378209143381 | 0–3.991929373871276 | 20/23 (0.86956521739130432) | USD/normalized-adjusted-close | `{"Available":20,"Ineligible":3}` |
| L08 | delayed-d249 | 0.93682982853189345 | 0–3.9954622787434344 | 20/23 (0.86956521739130432) | USD/normalized-adjusted-close | `{"Available":20,"Ineligible":3}` |
| L09 | baseline | 8.4245550803241986 | 4.5887607012397833–9.0929803511646643 | 20/23 (0.86956521739130432) | USD/normalized-adjusted-close | `{"Available":20,"Ineligible":3}` |
| L09 | compressed-d180 | 8.4386669633106681 | 4.6553031526078703–9.1332768162289071 | 20/23 (0.86956521739130432) | USD/normalized-adjusted-close | `{"Available":20,"Ineligible":3}` |
| L09 | delayed-d249 | 8.4199546455396401 | 4.5887607012397833–9.0929803511646643 | 20/23 (0.86956521739130432) | USD/normalized-adjusted-close | `{"Available":20,"Ineligible":3}` |
| L14 | baseline | 2.4093018445240193 | 1.8185960702329327–4.6644712097585792 | 20/23 (0.86956521739130432) | USD/normalized-adjusted-close | `{"Available":20,"Ineligible":3}` |
| L14 | compressed-d180 | 2.4133491863090324 | 1.8185960702329327–4.6798290681476677 | 20/23 (0.86956521739130432) | USD/normalized-adjusted-close | `{"Available":20,"Ineligible":3}` |
| L14 | delayed-d249 | 2.4082377380453246 | 1.8185960702329327–4.6644712097585792 | 20/23 (0.86956521739130432) | USD/normalized-adjusted-close | `{"Available":20,"Ineligible":3}` |
| L15 | baseline | 1.0647942749998998 | 0–2.6619856874997496 | 20/23 (0.86956521739130432) | USD/normalized-adjusted-close | `{"Available":20,"Ineligible":3}` |
| L15 | compressed-d180 | 1.0647942749998998 | 0–2.6619856874997496 | 20/23 (0.86956521739130432) | USD/normalized-adjusted-close | `{"Available":20,"Ineligible":3}` |
| L15 | delayed-d249 | 1.0647942749998998 | 0–2.6619856874997496 | 20/23 (0.86956521739130432) | USD/normalized-adjusted-close | `{"Available":20,"Ineligible":3}` |

**L07 — transient disturbances.** D10 fixes +40 at scheduled s=150 (2022-08-09), −30 at s=160 (2022-08-23), and +25 at s=320 (2023-04-14). Under contiguous isolated-event support the transformed contribution is A/m on the m positions s…s+m−1 and returns to zero at s+m; endpoint residual is the source impulse minus that transformed response. The table gives accepted event-relative transformed contribution, residual, first/second differences at s, and recovery at s+m for every event and variant, with each row's support and status. Because the first two shocks are 10 scheduled sessions apart and the widest SMA is five, their local SMA response intervals do not overlap; both can nevertheless remain in a full fitting window after local recovery. Profile calculations use W02's event-nearest available origin and compare actual D09 outputs with the frozen isolated-impulse equation; the full selected-origin checks separately expose overlap, support and representation qualifications.

| Fixture | Variant | Event (date; amplitude) | Width | Event-coordinate transformed contribution (actual / ideal) | Residual at event (actual / ideal) | Δ1 / Δ2 at event (actual / ideal) | Recovery at s+m | Support/status |
|---|---|---|---:|---:|---:|---|---|---|
| L07 | baseline | s=150 (2022-08-09; A=40) | 1 | 40 / 40 | 0 / 0 | 40 / 40; 40 / 40 | 0 | 1/1; directly-consistent |
| L07 | baseline | s=150 (2022-08-09; A=40) | 2 | 20 / 20 | 20 / 20 | 20 / 20; 20 / 20 | 0 | 2/2; directly-consistent |
| L07 | baseline | s=150 (2022-08-09; A=40) | 3 | 13.3333333 / 13.3333333 | 26.6666667 / 26.6666667 | 13.3333333 / 13.3333333; 13.3333333 / 13.3333333 | 0 | 3/3; directly-consistent |
| L07 | baseline | s=150 (2022-08-09; A=40) | 5 | 8 / 8 | 32 / 32 | 8 / 8; 8 / 8 | 0 | 5/5; directly-consistent |
| L07 | baseline | s=160 (2022-08-23; A=-30) | 1 | -30 / -30 | 0 / 0 | -30 / -30; -30 / -30 | 0 | 1/1; directly-consistent |
| L07 | baseline | s=160 (2022-08-23; A=-30) | 2 | -15 / -15 | -15 / -15 | -15 / -15; -15 / -15 | 0 | 2/2; directly-consistent |
| L07 | baseline | s=160 (2022-08-23; A=-30) | 3 | -10 / -10 | -20 / -20 | -10 / -10; -10 / -10 | 0 | 3/3; directly-consistent |
| L07 | baseline | s=160 (2022-08-23; A=-30) | 5 | -6 / -6 | -24 / -24 | -6 / -6; -6 / -6 | 0 | 5/5; directly-consistent |
| L07 | baseline | s=320 (2023-04-14; A=25) | 1 | 25 / 25 | 0 / 0 | 25 / 25; 25 / 25 | 0 | 1/1; directly-consistent |
| L07 | baseline | s=320 (2023-04-14; A=25) | 2 | 12.5 / 12.5 | 12.5 / 12.5 | 12.5 / 12.5; 12.5 / 12.5 | 0 | 2/2; directly-consistent |
| L07 | baseline | s=320 (2023-04-14; A=25) | 3 | 8.33333333 / 8.33333333 | 16.6666667 / 16.6666667 | 8.33333333 / 8.33333333; 8.33333333 / 8.33333333 | 0 | 3/3; directly-consistent |
| L07 | baseline | s=320 (2023-04-14; A=25) | 5 | 5 / 5 | 20 / 20 | 5 / 5; 5 / 5 | 0 | 5/5; directly-consistent |
| L07 | compressed-d180 | s=150 (2022-08-09; A=40) | 1 | 40 / 40 | 0 / 0 | 40 / 40; 40 / 40 | 0 | 1/1; directly-consistent |
| L07 | compressed-d180 | s=150 (2022-08-09; A=40) | 2 | 20 / 20 | 20 / 20 | 20 / 20; 20 / 20 | 0 | 2/2; directly-consistent |
| L07 | compressed-d180 | s=150 (2022-08-09; A=40) | 3 | 13.3333333 / 13.3333333 | 26.6666667 / 26.6666667 | 13.3333333 / 13.3333333; 13.3333333 / 13.3333333 | 0 | 3/3; directly-consistent |
| L07 | compressed-d180 | s=150 (2022-08-09; A=40) | 5 | 8 / 8 | 32 / 32 | 8 / 8; 8 / 8 | 0 | 5/5; directly-consistent |
| L07 | compressed-d180 | s=160 (2022-08-23; A=-30) | 1 | -30 / -30 | 0 / 0 | -30 / -30; -30 / -30 | 0 | 1/1; directly-consistent |
| L07 | compressed-d180 | s=160 (2022-08-23; A=-30) | 2 | -15 / -15 | -15 / -15 | -15 / -15; -15 / -15 | 0 | 2/2; directly-consistent |
| L07 | compressed-d180 | s=160 (2022-08-23; A=-30) | 3 | -10 / -10 | -20 / -20 | -10 / -10; -10 / -10 | 0 | 3/3; directly-consistent |
| L07 | compressed-d180 | s=160 (2022-08-23; A=-30) | 5 | -6 / -6 | -24 / -24 | -6 / -6; -6 / -6 | 0 | 5/5; directly-consistent |
| L07 | compressed-d180 | s=320 (2023-04-14; A=25) | 1 | 25 / 25 | 0 / 0 | 25 / 25; 25 / 25 | 0 | 1/1; directly-consistent |
| L07 | compressed-d180 | s=320 (2023-04-14; A=25) | 2 | 12.5 / 12.5 | 12.5 / 12.5 | 12.5 / 12.5; 12.5 / 12.5 | 0 | 2/2; directly-consistent |
| L07 | compressed-d180 | s=320 (2023-04-14; A=25) | 3 | 8.33333333 / 8.33333333 | 16.6666667 / 16.6666667 | 8.33333333 / 8.33333333; 8.33333333 / 8.33333333 | 0 | 3/3; directly-consistent |
| L07 | compressed-d180 | s=320 (2023-04-14; A=25) | 5 | 5 / 5 | 20 / 20 | 5 / 5; 5 / 5 | 0 | 5/5; directly-consistent |
| L07 | delayed-d249 | s=150 (2022-08-09; A=40) | 1 | 40 / 40 | 0 / 0 | 40 / 40; 40 / 40 | 0 | 1/1; directly-consistent |
| L07 | delayed-d249 | s=150 (2022-08-09; A=40) | 2 | 20 / 20 | 20 / 20 | 20 / 20; 20 / 20 | 0 | 2/2; directly-consistent |
| L07 | delayed-d249 | s=150 (2022-08-09; A=40) | 3 | 13.3333333 / 13.3333333 | 26.6666667 / 26.6666667 | 13.3333333 / 13.3333333; 13.3333333 / 13.3333333 | 0 | 3/3; directly-consistent |
| L07 | delayed-d249 | s=150 (2022-08-09; A=40) | 5 | 8 / 8 | 32 / 32 | 8 / 8; 8 / 8 | 0 | 5/5; directly-consistent |
| L07 | delayed-d249 | s=160 (2022-08-23; A=-30) | 1 | -30 / -30 | 0 / 0 | -30 / -30; -30 / -30 | 0 | 1/1; directly-consistent |
| L07 | delayed-d249 | s=160 (2022-08-23; A=-30) | 2 | -15 / -15 | -15 / -15 | -15 / -15; -15 / -15 | 0 | 2/2; directly-consistent |
| L07 | delayed-d249 | s=160 (2022-08-23; A=-30) | 3 | -10 / -10 | -20 / -20 | -10 / -10; -10 / -10 | 0 | 3/3; directly-consistent |
| L07 | delayed-d249 | s=160 (2022-08-23; A=-30) | 5 | -6 / -6 | -24 / -24 | -6 / -6; -6 / -6 | 0 | 5/5; directly-consistent |
| L07 | delayed-d249 | s=320 (2023-04-14; A=25) | 1 | 25 / 25 | 0 / 0 | 25 / 25; 25 / 25 | 0 | 1/1; directly-consistent |
| L07 | delayed-d249 | s=320 (2023-04-14; A=25) | 2 | 12.5 / 12.5 | 12.5 / 12.5 | 12.5 / 12.5; 12.5 / 12.5 | 0 | 2/2; directly-consistent |
| L07 | delayed-d249 | s=320 (2023-04-14; A=25) | 3 | 8.33333333 / 8.33333333 | 16.6666667 / 16.6666667 | 8.33333333 / 8.33333333; 8.33333333 / 8.33333333 | 0 | 3/3; directly-consistent |
| L07 | delayed-d249 | s=320 (2023-04-14; A=25) | 5 | 5 / 5 | 20 / 20 | 5 / 5; 5 / 5 | 0 | 5/5; directly-consistent |
| L15 | baseline | s=300 (2023-03-15; A=-20) | 1 | -20 / -20 | 0 / 0 | -20 / -20; -20 / -20 | 0 | 1/1; directly-consistent |
| L15 | baseline | s=300 (2023-03-15; A=-20) | 2 | -10 / -10 | -10 / -10 | -10 / -10; -10 / -10 | 0 | 2/2; directly-consistent |
| L15 | baseline | s=300 (2023-03-15; A=-20) | 3 | -6.66666667 / -6.66666667 | -13.3333333 / -13.3333333 | -6.66666667 / -6.66666667; -6.66666667 / -6.66666667 | 0 | 3/3; directly-consistent |
| L15 | baseline | s=300 (2023-03-15; A=-20) | 5 | -4 / -4 | -16 / -16 | -4 / -4; -4 / -4 | 0 | 5/5; directly-consistent |
| L15 | compressed-d180 | s=300 (2023-03-15; A=-20) | 1 | -20 / -20 | 0 / 0 | -20 / -20; -20 / -20 | 0 | 1/1; directly-consistent |
| L15 | compressed-d180 | s=300 (2023-03-15; A=-20) | 2 | -10 / -10 | -10 / -10 | -10 / -10; -10 / -10 | 0 | 2/2; directly-consistent |
| L15 | compressed-d180 | s=300 (2023-03-15; A=-20) | 3 | -6.66666667 / -6.66666667 | -13.3333333 / -13.3333333 | -6.66666667 / -6.66666667; -6.66666667 / -6.66666667 | 0 | 3/3; directly-consistent |
| L15 | compressed-d180 | s=300 (2023-03-15; A=-20) | 5 | -4 / -4 | -16 / -16 | -4 / -4; -4 / -4 | 0 | 5/5; directly-consistent |
| L15 | delayed-d249 | s=300 (2023-03-15; A=-20) | 1 | -20 / -20 | 0 / 0 | -20 / -20; -20 / -20 | 0 | 1/1; directly-consistent |
| L15 | delayed-d249 | s=300 (2023-03-15; A=-20) | 2 | -10 / -10 | -10 / -10 | -10 / -10; -10 / -10 | 0 | 2/2; directly-consistent |
| L15 | delayed-d249 | s=300 (2023-03-15; A=-20) | 3 | -6.66666667 / -6.66666667 | -13.3333333 / -13.3333333 | -6.66666667 / -6.66666667; -6.66666667 / -6.66666667 | 0 | 3/3; directly-consistent |
| L15 | delayed-d249 | s=300 (2023-03-15; A=-20) | 5 | -4 / -4 | -16 / -16 | -4 / -4; -4 / -4 | 0 | 5/5; directly-consistent |

**L08 — persistent level shift.** The frozen source is 120 before s=150, then 128 (A=+8; 2022-08-09). For contiguous trailing width m, at relative endpoint n the shift contribution is `8*clamp(n+1, 0, m)/m`; the response reaches +8 at s+m−1, while pre-shift source observations may still be retained in a training window. The table reports every intermediate transformed shift contribution and event-coordinate residual for all variants and widths. The persistent response is not an impulse: after local completion the transformed level remains shifted, while the shift component of the endpoint residual decays to zero.

| Variant | Width | Transition levels at s…s+m−1 (actual event contributions) | Residual at s (actual / ideal) | Local completion | Support/status |
|---|---:|---|---:|---|---|
| baseline | 1 | 8 | 0 / 0 | s=150; response ends s+m−1 | 1/1; directly-consistent |
| baseline | 2 | 4, 8 | 4 / 4 | s=151; response ends s+m−1 | 2/2; directly-consistent |
| baseline | 3 | 2.66666667, 5.33333333, 8 | 5.33333333 / 5.33333333 | s=152; response ends s+m−1 | 3/3; directly-consistent |
| baseline | 5 | 1.6, 3.2, 4.8, 6.4, 8 | 6.4 / 6.4 | s=154; response ends s+m−1 | 5/5; directly-consistent |
| compressed-d180 | 1 | 8 | 0 / 0 | s=150; response ends s+m−1 | 1/1; directly-consistent |
| compressed-d180 | 2 | 4, 8 | 4 / 4 | s=151; response ends s+m−1 | 2/2; directly-consistent |
| compressed-d180 | 3 | 2.66666667, 5.33333333, 8 | 5.33333333 / 5.33333333 | s=152; response ends s+m−1 | 3/3; directly-consistent |
| compressed-d180 | 5 | 1.6, 3.2, 4.8, 6.4, 8 | 6.4 / 6.4 | s=154; response ends s+m−1 | 5/5; directly-consistent |
| delayed-d249 | 1 | 8 | 0 / 0 | s=150; response ends s+m−1 | 1/1; directly-consistent |
| delayed-d249 | 2 | 4, 8 | 4 / 4 | s=151; response ends s+m−1 | 2/2; directly-consistent |
| delayed-d249 | 3 | 2.66666667, 5.33333333, 8 | 5.33333333 / 5.33333333 | s=152; response ends s+m−1 | 3/3; directly-consistent |
| delayed-d249 | 5 | 1.6, 3.2, 4.8, 6.4, 8 | 6.4 / 6.4 | s=154; response ends s+m−1 | 5/5; directly-consistent |

**L09 — trend reversal.** The frozen source slope changes from +0.25 to −0.25 per scheduled session at s=150 (2022-08-09). For width m, the expected turning coordinate/plateau follows the predeclared exact-maximum rule on the SMA of this piecewise-linear source. The rule selects the earliest exact maximum and records the full plateau; ties are not interpolated, and an unavailable or incomplete stencil is not assigned a turning point. The table summarizes every selected actual origin for each variant/window/transformation: first/last available turning coordinate, observed displacement range, available/selected count, and terminal state. Terminal W01–W03 results are unavailable where the old reversal coordinate has exited the current fitting output; this is a support limitation, not a failed turning estimate. W04 retains the historical event and supports the terminal turning summary. These are descriptive transformed coordinates, not a production detector or forecast.

| Variant | Window | SMA | First…last available actual origin (turn; plateau) | Expected turn / plateau | Displacement range | Peak displacement range | Available / selected origins | Terminal origin status / reason |
|---|---|---|---|---|---:|---:|---:|---|
| baseline | W01 | E01 | o5/s167:150 (150–150) … o7/s209:150 (150–150) | 150 / 150 | 0…0 | 0…0 | 2/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| baseline | W01 | E02 | o5/s167:150 (150–151) … o7/s209:150 (150–151) | 150 / 151 | 0…0 | -0.125…-0.125 | 2/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| baseline | W01 | E03 | o5/s167:151 (151–151) … o7/s209:151 (151–151) | 151 / 151 | 1…1 | -0.166666667…-0.166666667 | 2/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| baseline | W01 | E04 | o5/s167:152 (152–152) … o7/s209:152 (152–152) | 152 / 152 | 2…2 | -0.3…-0.3 | 2/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| baseline | W02 | E01 | o5/s167:150 (150–150) … o10/s272:150 (150–150) | 150 / 150 | 0…0 | 0…0 | 4/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| baseline | W02 | E02 | o5/s167:150 (150–151) … o10/s272:150 (150–151) | 150 / 151 | 0…0 | -0.125…-0.125 | 4/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| baseline | W02 | E03 | o5/s167:151 (151–151) … o10/s272:151 (151–151) | 151 / 151 | 1…1 | -0.166666667…-0.166666667 | 4/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| baseline | W02 | E04 | o5/s167:152 (152–152) … o10/s272:152 (152–152) | 152 / 152 | 2…2 | -0.3…-0.3 | 4/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| baseline | W03 | E01 | o10/s272:150 (150–150) … o16/s398:150 (150–150) | 150 / 150 | 0…0 | 0…0 | 3/5 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| baseline | W03 | E02 | o10/s272:150 (150–151) … o16/s398:150 (150–151) | 150 / 151 | 0…0 | -0.125…-0.125 | 3/5 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| baseline | W03 | E03 | o10/s272:151 (151–151) … o16/s398:151 (151–151) | 151 / 151 | 1…1 | -0.166666667…-0.166666667 | 3/5 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| baseline | W03 | E04 | o10/s272:152 (152–152) … o16/s398:152 (152–152) | 152 / 152 | 2…2 | -0.3…-0.3 | 3/5 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| baseline | W04 | E01 | o10/s272:150 (150–150) … o22/s511:150 (150–150) | 150 / 150 | 0…0 | 0…0 | 5/5 | Available: event and full post-turn support are represented |
| baseline | W04 | E02 | o10/s272:150 (150–151) … o22/s511:150 (150–151) | 150 / 151 | 0…0 | -0.125…-0.125 | 5/5 | Available: event and full post-turn support are represented |
| baseline | W04 | E03 | o10/s272:151 (151–151) … o22/s511:151 (151–151) | 151 / 151 | 1…1 | -0.166666667…-0.166666667 | 5/5 | Available: event and full post-turn support are represented |
| baseline | W04 | E04 | o10/s272:152 (152–152) … o22/s511:152 (152–152) | 152 / 152 | 2…2 | -0.3…-0.3 | 5/5 | Available: event and full post-turn support are represented |
| compressed-d180 | W01 | E01 | o5/s167:150 (150–150) … o7/s209:150 (150–150) | 150 / 150 | 0…0 | 0…0 | 2/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| compressed-d180 | W01 | E02 | o5/s167:150 (150–151) … o7/s209:150 (150–151) | 150 / 151 | 0…0 | -0.125…-0.125 | 2/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| compressed-d180 | W01 | E03 | o5/s167:151 (151–151) … o7/s209:151 (151–151) | 151 / 151 | 1…1 | -0.166666667…-0.166666667 | 2/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| compressed-d180 | W01 | E04 | o5/s167:152 (152–152) … o7/s209:152 (152–152) | 152 / 152 | 2…2 | -0.3…-0.3 | 2/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| compressed-d180 | W02 | E01 | o5/s167:150 (150–150) … o10/s272:150 (150–150) | 150 / 150 | 0…0 | 0…0 | 4/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| compressed-d180 | W02 | E02 | o5/s167:150 (150–151) … o10/s272:150 (150–151) | 150 / 151 | 0…0 | -0.125…-0.125 | 4/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| compressed-d180 | W02 | E03 | o5/s167:151 (151–151) … o10/s272:151 (151–151) | 151 / 151 | 1…1 | -0.166666667…-0.166666667 | 4/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| compressed-d180 | W02 | E04 | o5/s167:152 (152–152) … o10/s272:152 (152–152) | 152 / 152 | 2…2 | -0.3…-0.3 | 4/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| compressed-d180 | W03 | E01 | o10/s272:150 (150–150) … o16/s398:150 (150–150) | 150 / 150 | 0…0 | 0…0 | 3/5 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| compressed-d180 | W03 | E02 | o10/s272:150 (150–151) … o16/s398:150 (150–151) | 150 / 151 | 0…0 | -0.125…-0.125 | 3/5 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| compressed-d180 | W03 | E03 | o10/s272:151 (151–151) … o16/s398:151 (151–151) | 151 / 151 | 1…1 | -0.166666667…-0.166666667 | 3/5 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| compressed-d180 | W03 | E04 | o10/s272:152 (152–152) … o16/s398:152 (152–152) | 152 / 152 | 2…2 | -0.3…-0.3 | 3/5 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| compressed-d180 | W04 | E01 | o10/s272:150 (150–150) … o22/s511:150 (150–150) | 150 / 150 | 0…0 | 0…0 | 5/5 | Available: event and full post-turn support are represented |
| compressed-d180 | W04 | E02 | o10/s272:150 (150–151) … o22/s511:150 (150–151) | 150 / 151 | 0…0 | -0.125…-0.125 | 5/5 | Available: event and full post-turn support are represented |
| compressed-d180 | W04 | E03 | o10/s272:151 (151–151) … o22/s511:151 (151–151) | 151 / 151 | 1…1 | -0.166666667…-0.166666667 | 5/5 | Available: event and full post-turn support are represented |
| compressed-d180 | W04 | E04 | o10/s272:152 (152–152) … o22/s511:152 (152–152) | 152 / 152 | 2…2 | -0.3…-0.3 | 5/5 | Available: event and full post-turn support are represented |
| delayed-d249 | W01 | E01 | o5/s167:150 (150–150) … o7/s209:150 (150–150) | 150 / 150 | 0…0 | 0…0 | 2/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| delayed-d249 | W01 | E02 | o5/s167:150 (150–151) … o7/s209:150 (150–151) | 150 / 151 | 0…0 | -0.125…-0.125 | 2/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| delayed-d249 | W01 | E03 | o5/s167:151 (151–151) … o7/s209:151 (151–151) | 151 / 151 | 1…1 | -0.166666667…-0.166666667 | 2/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| delayed-d249 | W01 | E04 | o5/s167:152 (152–152) … o7/s209:152 (152–152) | 152 / 152 | 2…2 | -0.3…-0.3 | 2/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| delayed-d249 | W02 | E01 | o5/s167:150 (150–150) … o10/s272:150 (150–150) | 150 / 150 | 0…0 | 0…0 | 4/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| delayed-d249 | W02 | E02 | o5/s167:150 (150–151) … o10/s272:150 (150–151) | 150 / 151 | 0…0 | -0.125…-0.125 | 4/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| delayed-d249 | W02 | E03 | o5/s167:151 (151–151) … o10/s272:151 (151–151) | 151 / 151 | 1…1 | -0.166666667…-0.166666667 | 4/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| delayed-d249 | W02 | E04 | o5/s167:152 (152–152) … o10/s272:152 (152–152) | 152 / 152 | 2…2 | -0.3…-0.3 | 4/9 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| delayed-d249 | W03 | E01 | o10/s272:150 (150–150) … o16/s398:150 (150–150) | 150 / 150 | 0…0 | 0…0 | 3/5 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| delayed-d249 | W03 | E02 | o10/s272:150 (150–151) … o16/s398:150 (150–151) | 150 / 151 | 0…0 | -0.125…-0.125 | 3/5 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| delayed-d249 | W03 | E03 | o10/s272:151 (151–151) … o16/s398:151 (151–151) | 151 / 151 | 1…1 | -0.166666667…-0.166666667 | 3/5 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| delayed-d249 | W03 | E04 | o10/s272:152 (152–152) … o16/s398:152 (152–152) | 152 / 152 | 2…2 | -0.3…-0.3 | 3/5 | Unavailable: event coordinate or required post-turn support is outside this origin's transformed fitting output |
| delayed-d249 | W04 | E01 | o10/s272:150 (150–150) … o22/s511:150 (150–150) | 150 / 150 | 0…0 | 0…0 | 5/5 | Available: event and full post-turn support are represented |
| delayed-d249 | W04 | E02 | o10/s272:150 (150–151) … o22/s511:150 (150–151) | 150 / 151 | 0…0 | -0.125…-0.125 | 5/5 | Available: event and full post-turn support are represented |
| delayed-d249 | W04 | E03 | o10/s272:151 (151–151) … o22/s511:151 (151–151) | 151 / 151 | 1…1 | -0.166666667…-0.166666667 | 5/5 | Available: event and full post-turn support are represented |
| delayed-d249 | W04 | E04 | o10/s272:152 (152–152) … o22/s511:152 (152–152) | 152 / 152 | 2…2 | -0.3…-0.3 | 5/5 | Available: event and full post-turn support are represented |

**L14 — linear trend plus persistent shift.** The source is `120 + 0.05*s + 6*I(s≥210)` at event s=210 (2022-11-02). Linearity separates the ordinary trend lag, `−0.05*(m−1)/2`, from the shift contribution `6*clamp(n+1,0,m)/m`. The trend-related residual is `+0.05*(m−1)/2`; the separate shift residual is 6 minus the shift contribution after the event. The shift transition ends at s+m−1; the fitting history retains pre-shift values until its own boundary. Every selected L14 transformed level and endpoint residual is decomposed by source component in `L14_trend_shift_decomposition.csv.gz`, with actual frozen operands, coordinate, support, unit and identity. The total residual is deliberately not called noise.

**L15 — separated transient events.** D10 fixes +30 at s=80 (2022-04-28) and −20 at s=300 (2023-03-15). The local event response and recovery use the same signed A/m impulse rule as L07, with each shock analyzed individually. Their 220-session separation exceeds the widest five-session SMA response; nonetheless, the first shock can remain in longer fitting windows when the later event occurs, so local response completion does not imply loss from full-window descriptive statistics.

### Event-relative coordinates, retention, and historical memory

`event_origin_context.csv.gz` distinguishes scheduled-session event coordinate, eligible-observation coordinate, scheduled analysis origin, event-relative origin distance, actual availability by origin cutoff, fitting membership, external warmup membership, transformation-operand membership, and first/second derivative stencils. `event_boundary_brackets.csv.gz` supplies exact analytical exit coordinates and the nearest actual scheduled origins on either side, with retention state and 23-origin denominator; no missing origin is interpolated. The exact rolling-window exit is s+N in the scheduled-session domain, whereas local SMA response ends at s+m−1. W04 is expanding and has no finite exit.

| Fixture | Variant | Event | Window | Exact exit coordinate | Actual origin before (retained) | Actual origin at/after (retained) | Retention range (scheduled origin/session) | Status; denominator |
|---|---|---|---:|---:|---|---|---|---|
| L08 | baseline | persistent-level-shift s=150 | W01 | 213 | 7 / 209 (true) | 8 / 230 (false) | 5/167–7/209 | bracketed; 23/23 origins |
| L08 | baseline | persistent-level-shift s=150 | W02 | 276 | 10 / 272 (true) | 11 / 293 (false) | 5/167–10/272 | bracketed; 23/23 origins |
| L08 | baseline | persistent-level-shift s=150 | W03 | 402 | 16 / 398 (true) | 17 / 419 (false) | 9/251–16/398 | bracketed; 23/23 origins |
| L08 | baseline | persistent-level-shift s=150 | W04 | \N | \N / \N (\N) | \N / \N (\N) | 10/272–22/511 | expanding-no-exit; 23/23 origins |
| L08 | compressed-d180 | missing-scheduled-observation s=180 | W01 | \N | \N / \N (\N) | \N / \N (\N) | \N/\N–\N/\N | availability-only; 23/23 origins |
| L08 | compressed-d180 | missing-scheduled-observation s=180 | W02 | \N | \N / \N (\N) | \N / \N (\N) | \N/\N–\N/\N | availability-only; 23/23 origins |
| L08 | compressed-d180 | missing-scheduled-observation s=180 | W03 | \N | \N / \N (\N) | \N / \N (\N) | \N/\N–\N/\N | availability-only; 23/23 origins |
| L08 | compressed-d180 | missing-scheduled-observation s=180 | W04 | \N | \N / \N (\N) | \N / \N (\N) | \N/\N–\N/\N | availability-only; 23/23 origins |
| L08 | compressed-d180 | persistent-level-shift s=150 | W01 | 213 | 7 / 209 (true) | 8 / 230 (false) | 5/167–7/209 | bracketed; 23/23 origins |
| L08 | compressed-d180 | persistent-level-shift s=150 | W02 | 276 | 10 / 272 (true) | 11 / 293 (false) | 5/167–10/272 | bracketed; 23/23 origins |
| L08 | compressed-d180 | persistent-level-shift s=150 | W03 | 402 | 16 / 398 (true) | 17 / 419 (false) | 10/272–16/398 | bracketed; 23/23 origins |
| L08 | compressed-d180 | persistent-level-shift s=150 | W04 | \N | \N / \N (\N) | \N / \N (\N) | 10/272–22/511 | expanding-no-exit; 23/23 origins |
| L08 | delayed-d249 | delayed-availability s=249 | W01 | \N | \N / \N (\N) | \N / \N (\N) | 10/272–11/293 | availability-only; 23/23 origins |
| L08 | delayed-d249 | delayed-availability s=249 | W02 | \N | \N / \N (\N) | \N / \N (\N) | 10/272–14/356 | availability-only; 23/23 origins |
| L08 | delayed-d249 | delayed-availability s=249 | W03 | \N | \N / \N (\N) | \N / \N (\N) | 10/272–20/482 | availability-only; 23/23 origins |
| L08 | delayed-d249 | delayed-availability s=249 | W04 | \N | \N / \N (\N) | \N / \N (\N) | 10/272–22/511 | availability-only; 23/23 origins |
| L08 | delayed-d249 | persistent-level-shift s=150 | W01 | 213 | 7 / 209 (true) | 8 / 230 (false) | 5/167–7/209 | bracketed; 23/23 origins |
| L08 | delayed-d249 | persistent-level-shift s=150 | W02 | 276 | 10 / 272 (true) | 11 / 293 (false) | 5/167–10/272 | bracketed; 23/23 origins |
| L08 | delayed-d249 | persistent-level-shift s=150 | W03 | 402 | 16 / 398 (true) | 17 / 419 (false) | 10/272–16/398 | bracketed; 23/23 origins |
| L08 | delayed-d249 | persistent-level-shift s=150 | W04 | \N | \N / \N (\N) | \N / \N (\N) | 10/272–22/511 | expanding-no-exit; 23/23 origins |
| L14 | baseline | persistent-level-shift s=210 | W01 | 273 | 10 / 272 (true) | 11 / 293 (false) | 8/230–10/272 | bracketed; 23/23 origins |
| L14 | baseline | persistent-level-shift s=210 | W02 | 336 | 13 / 335 (true) | 14 / 356 (false) | 8/230–13/335 | bracketed; 23/23 origins |
| L14 | baseline | persistent-level-shift s=210 | W03 | 462 | 19 / 461 (true) | 20 / 482 (false) | 9/251–19/461 | bracketed; 23/23 origins |
| L14 | baseline | persistent-level-shift s=210 | W04 | \N | \N / \N (\N) | \N / \N (\N) | 10/272–22/511 | expanding-no-exit; 23/23 origins |
| L14 | compressed-d180 | missing-scheduled-observation s=180 | W01 | \N | \N / \N (\N) | \N / \N (\N) | \N/\N–\N/\N | availability-only; 23/23 origins |
| L14 | compressed-d180 | missing-scheduled-observation s=180 | W02 | \N | \N / \N (\N) | \N / \N (\N) | \N/\N–\N/\N | availability-only; 23/23 origins |
| L14 | compressed-d180 | missing-scheduled-observation s=180 | W03 | \N | \N / \N (\N) | \N / \N (\N) | \N/\N–\N/\N | availability-only; 23/23 origins |
| L14 | compressed-d180 | missing-scheduled-observation s=180 | W04 | \N | \N / \N (\N) | \N / \N (\N) | \N/\N–\N/\N | availability-only; 23/23 origins |
| L14 | compressed-d180 | persistent-level-shift s=210 | W01 | 273 | 10 / 272 (true) | 11 / 293 (false) | 8/230–10/272 | bracketed; 23/23 origins |
| L14 | compressed-d180 | persistent-level-shift s=210 | W02 | 336 | 13 / 335 (true) | 14 / 356 (false) | 8/230–13/335 | bracketed; 23/23 origins |
| L14 | compressed-d180 | persistent-level-shift s=210 | W03 | 462 | 19 / 461 (true) | 20 / 482 (false) | 10/272–19/461 | bracketed; 23/23 origins |
| L14 | compressed-d180 | persistent-level-shift s=210 | W04 | \N | \N / \N (\N) | \N / \N (\N) | 10/272–22/511 | expanding-no-exit; 23/23 origins |
| L14 | delayed-d249 | delayed-availability s=249 | W01 | \N | \N / \N (\N) | \N / \N (\N) | 10/272–11/293 | availability-only; 23/23 origins |
| L14 | delayed-d249 | delayed-availability s=249 | W02 | \N | \N / \N (\N) | \N / \N (\N) | 10/272–14/356 | availability-only; 23/23 origins |
| L14 | delayed-d249 | delayed-availability s=249 | W03 | \N | \N / \N (\N) | \N / \N (\N) | 10/272–20/482 | availability-only; 23/23 origins |
| L14 | delayed-d249 | delayed-availability s=249 | W04 | \N | \N / \N (\N) | \N / \N (\N) | 10/272–22/511 | availability-only; 23/23 origins |
| L14 | delayed-d249 | persistent-level-shift s=210 | W01 | 273 | 10 / 272 (true) | 11 / 293 (false) | 8/230–10/272 | bracketed; 23/23 origins |
| L14 | delayed-d249 | persistent-level-shift s=210 | W02 | 336 | 13 / 335 (true) | 14 / 356 (false) | 8/230–13/335 | bracketed; 23/23 origins |
| L14 | delayed-d249 | persistent-level-shift s=210 | W03 | 462 | 19 / 461 (true) | 20 / 482 (false) | 10/272–19/461 | bracketed; 23/23 origins |
| L14 | delayed-d249 | persistent-level-shift s=210 | W04 | \N | \N / \N (\N) | \N / \N (\N) | 10/272–22/511 | expanding-no-exit; 23/23 origins |

The D249 availability qualification is separately represented from event retention: the delayed observation is unavailable to origin cutoffs before its frozen availability time, then available at the first qualifying actual origin. Missing D180 has no source observation and therefore no event-source value at any origin. The table reports D249 exclusion/inclusion brackets for each fixture; D180 and every derivative-context discontinuity remain explicit in the event-context and waveform tables.

| Fixture | Variant | Availability time | Last excluded origin/session | First included origin/session | Origin denominator |
|---|---|---|---|---|---:|
| L07 | delayed-d249 | 2023-01-03T23:00:00.0000000+00:00 | 9/251 | 10/272 | 23 |
| L08 | delayed-d249 | 2023-01-03T23:00:00.0000000+00:00 | 9/251 | 10/272 | 23 |
| L09 | delayed-d249 | 2023-01-03T23:00:00.0000000+00:00 | 9/251 | 10/272 | 23 |
| L14 | delayed-d249 | 2023-01-03T23:00:00.0000000+00:00 | 9/251 | 10/272 | 23 |
| L15 | delayed-d249 | 2023-01-03T23:00:00.0000000+00:00 | 9/251 | 10/272 | 23 |

Retention is not a metric effect: a retained source row establishes window membership only. The accepted full-window metric trajectories and per-origin C02 rows are required to assess measured influence. In particular, completion of an event's local SMA response does not imply its removal from W02/W03/W04 full-window statistics; conversely, presence in a window does not establish that each metric changes.

## Analytical verification

The deterministic event-bearing and terminal-origin selection is bound in the manifest and `selected_d09_origins.csv.gz`. It uses actual D02 scheduled origins to bracket event entry, SMA response/recovery, W01/W02/W03 fitting-window exit, delayed availability, reversal transition, and terminal observations. No additional origin was created. Complete transformed levels, endpoint residuals and first/second differences were compared against frozen source operands using the unchanged CP2.1 tolerance. A qualified check means the accepted operand/stencil spans a scheduled-session discontinuity or support/representation qualification; failures are not repaired by changing the protocol.

| Domain | Expected | Evaluated | Direct | Qualified | Not applicable | Unavailable | Unexpected |
|---|---:|---:|---:|---:|---:|---:|---:|
| EndpointAlignedResiduals | 726234 | 725340 | 724030 | 1310 | 894 | 0 | 0 |
| FirstDifferences | 722296 | 721402 | 719352 | 2050 | 894 | 0 | 0 |
| Levels | 726234 | 725340 | 724030 | 1310 | 894 | 0 | 0 |
| SecondDifferences | 718358 | 717464 | 714684 | 2780 | 894 | 0 | 0 |

Unexpected waveform checks: **0**. An unexpected result is reported as a blocker for its affected investigation; no production code is changed.

## C01, C02, C03, and D11

C01 reuses the corrected CP2.1 R1 D04-to-D07 association. The complete-fourway primary and pair-specific supplementary populations remain separate. The complete selected table preserves matched support, roughness ratios/reductions, net-change differences, direction agreement, 3×3 contingencies, undefined/unavailable statuses, membership, and coverage. Overall role-specific status counts use the explicit 16,560-row denominator for each role; an additional terminal L07/baseline/W02 example retains all fields and exact counts. Roughness reduction is descriptive, not evidence of superior signal quality.

| C01 population role | Rows / denominator | View-status counts |
|---|---:|---|
| complete-fourway-primary | 16560 | `{"Available":10494,"MathematicallyUndefined":1566,"Unavailable":4500}` |
| pair-specific-supplementary | 16560 | `{"Available":10494,"MathematicallyUndefined":1566,"Unavailable":4500}` |

| Role | SMA | Ratio | Reduction | Direction agreement / pairs | Direction contingency (row-major 3×3) | Net-change difference |
|---|---|---|---|---|---|---|
| complete-fourway-primary | E02 | NA [MathematicallyUndefined] | NA [MathematicallyUndefined] | 1 [Available]; 125/125 | `[0,0,0,0,125,0,0,0,0]` | 0 [Available] |
| complete-fourway-primary | E03 | NA [MathematicallyUndefined] | NA [MathematicallyUndefined] | 1 [Available]; 125/125 | `[0,0,0,0,125,0,0,0,0]` | 0 [Available] |
| complete-fourway-primary | E04 | NA [MathematicallyUndefined] | NA [MathematicallyUndefined] | 1 [Available]; 125/125 | `[0,0,0,0,125,0,0,0,0]` | 0 [Available] |
| pair-specific-supplementary | E02 | NA [MathematicallyUndefined] | NA [MathematicallyUndefined] | 1 [Available]; 125/125 | `[0,0,0,0,125,0,0,0,0]` | 0 [Available] |
| pair-specific-supplementary | E03 | NA [MathematicallyUndefined] | NA [MathematicallyUndefined] | 1 [Available]; 125/125 | `[0,0,0,0,125,0,0,0,0]` | 0 [Available] |
| pair-specific-supplementary | E04 | NA [MathematicallyUndefined] | NA [MathematicallyUndefined] | 1 [Available]; 125/125 | `[0,0,0,0,125,0,0,0,0]` | 0 [Available] |

C02 is a full-window comparison, not a common-coordinate estimand. The source table retains reference and alternate value/status, signed difference, units, support counts and fitting boundaries for every selected origin. Below, W02-referenced E01 population-SD differences are summarized as min/max of defined signed differences across the 23 scheduled origins; each row reports defined/23 coverage and status counts. This descriptive range does not treat the overlapping origins as independent observations.

| Fixture | Variant | Alternate − W02 | Min…max defined signed difference | Defined / 23 | Unit | Status counts |
|---|---|---|---:|---:|---|---|
| L07 | baseline | W01 − W02 | -4.45364694…1.84376082 | 20/23 | USD/normalized-adjusted-close | `{"Available":20,"Unavailable":3}` |
| L07 | baseline | W03 − W02 | -1.30419298…3.14945396 | 14/23 | unitless | `{"Available":14,"Unavailable":9}` |
| L07 | baseline | W04 − W02 | -1.42773098…2.91586084 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L07 | compressed-d180 | W01 − W02 | -4.45364694…1.84376082 | 20/23 | USD/normalized-adjusted-close | `{"Available":20,"Unavailable":3}` |
| L07 | compressed-d180 | W03 − W02 | -1.30419298…3.14945396 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L07 | compressed-d180 | W04 − W02 | -1.42217455…2.92083179 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L07 | delayed-d249 | W01 − W02 | -4.45364694…1.84376082 | 20/23 | USD/normalized-adjusted-close | `{"Available":20,"Unavailable":3}` |
| L07 | delayed-d249 | W03 − W02 | -1.30419298…3.14945396 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L07 | delayed-d249 | W04 − W02 | -1.42773098…2.91586084 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L08 | baseline | W01 − W02 | -3.83325939…0.814614763 | 20/23 | USD/normalized-adjusted-close | `{"Available":20,"Unavailable":3}` |
| L08 | baseline | W03 − W02 | 0…3.95897327 | 14/23 | unitless | `{"Available":14,"Unavailable":9}` |
| L08 | baseline | W04 − W02 | 2.76074636…3.99916693 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L08 | compressed-d180 | W01 − W02 | -3.85161927…0.814614763 | 20/23 | USD/normalized-adjusted-close | `{"Available":20,"Unavailable":3}` |
| L08 | compressed-d180 | W03 − W02 | 0…3.96342563 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L08 | compressed-d180 | W04 − W02 | 2.57616426…3.9988583 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L08 | delayed-d249 | W01 − W02 | -3.83325939…0.814614763 | 20/23 | USD/normalized-adjusted-close | `{"Available":20,"Unavailable":3}` |
| L08 | delayed-d249 | W03 − W02 | 0…3.95897327 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L08 | delayed-d249 | W04 − W02 | 2.76074636…3.99916693 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L09 | baseline | W01 − W02 | -5.00665389…-0.116878276 | 20/23 | USD/normalized-adjusted-close | `{"Available":20,"Unavailable":3}` |
| L09 | baseline | W03 − W02 | 0.0605109409…9.09340994 | 14/23 | unitless | `{"Available":14,"Unavailable":9}` |
| L09 | baseline | W04 − W02 | 1.10179389…16.590121 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L09 | compressed-d180 | W01 − W02 | -5.00665389…-0.120507248 | 20/23 | USD/normalized-adjusted-close | `{"Available":20,"Unavailable":3}` |
| L09 | compressed-d180 | W03 − W02 | 0.0456605789…9.11466735 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L09 | compressed-d180 | W04 − W02 | 1.04289478…16.5810441 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L09 | delayed-d249 | W01 − W02 | -5.00665389…-0.116878276 | 20/23 | USD/normalized-adjusted-close | `{"Available":20,"Unavailable":3}` |
| L09 | delayed-d249 | W03 − W02 | 0.0605109409…9.09340994 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L09 | delayed-d249 | W04 − W02 | 1.10179389…16.590121 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L14 | baseline | W01 − W02 | -3.7552591…-0.072775386 | 20/23 | USD/normalized-adjusted-close | `{"Available":20,"Unavailable":3}` |
| L14 | baseline | W03 − W02 | 0.920728334…4.59465519 | 14/23 | unitless | `{"Available":14,"Unavailable":9}` |
| L14 | baseline | W04 − W02 | 1.37338112…8.20550952 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L14 | compressed-d180 | W01 − W02 | -3.77061696…-0.0819045033 | 20/23 | USD/normalized-adjusted-close | `{"Available":20,"Unavailable":3}` |
| L14 | compressed-d180 | W03 − W02 | 1.18503589…4.61529983 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L14 | compressed-d180 | W04 − W02 | 1.36890928…8.21008477 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L14 | delayed-d249 | W01 − W02 | -3.7552591…-0.072775386 | 20/23 | USD/normalized-adjusted-close | `{"Available":20,"Unavailable":3}` |
| L14 | delayed-d249 | W03 − W02 | 1.17973889…4.59465519 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L14 | delayed-d249 | W04 − W02 | 1.37338112…8.20550952 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L15 | baseline | W01 − W02 | -2.66198569…1.08754187 | 20/23 | USD/normalized-adjusted-close | `{"Available":20,"Unavailable":3}` |
| L15 | baseline | W03 − W02 | -0.517277798…1.88606899 | 14/23 | unitless | `{"Available":14,"Unavailable":9}` |
| L15 | baseline | W04 − W02 | -0.0154893667…1.81235412 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L15 | compressed-d180 | W01 − W02 | -2.66198569…1.08754187 | 20/23 | USD/normalized-adjusted-close | `{"Available":20,"Unavailable":3}` |
| L15 | compressed-d180 | W03 − W02 | -0.517277798…1.88606899 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L15 | compressed-d180 | W04 − W02 | -0.0133917572…1.81567033 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L15 | delayed-d249 | W01 − W02 | -2.66198569…1.08754187 | 20/23 | USD/normalized-adjusted-close | `{"Available":20,"Unavailable":3}` |
| L15 | delayed-d249 | W03 − W02 | -0.517277798…1.88606899 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |
| L15 | delayed-d249 | W04 − W02 | -0.0154893667…1.81235412 | 13/23 | unitless | `{"Available":13,"Unavailable":10}` |

C03 investigates common-coordinate levels, endpoint-aligned residuals, and first/second differences. Pair-specific and all-16 matrix-wide primary support are kept distinct. The following terminal L07/W02-vs-W01/E01 values are examples, not pooled across supports; each record includes its own status, point evidence/realized-support denominator, and unit. All-origin C03 rows retain unavailable gaps and exact pair/primary support associations.

| Variant | Domain | Support role | Signed mean difference (status; point evidence / realized support) | Unit |
|---|---|---|---|---|
| baseline | Levels | matrix-wide-primary-all-16 | 0 [Available; 63/63] | USD/normalized-adjusted-close |
| baseline | Levels | pair-specific-supplementary | 0 [Available; 63/63] | USD/normalized-adjusted-close |
| baseline | EndpointAlignedResiduals | matrix-wide-primary-all-16 | 0 [Available; 63/63] | USD/normalized-adjusted-close |
| baseline | EndpointAlignedResiduals | pair-specific-supplementary | 0 [Available; 63/63] | USD/normalized-adjusted-close |
| baseline | FirstDifferences | matrix-wide-primary-all-16 | 0 [Available; 62/62] | USD/normalized-adjusted-close |
| baseline | FirstDifferences | pair-specific-supplementary | 0 [Available; 62/62] | USD/normalized-adjusted-close |
| baseline | SecondDifferences | matrix-wide-primary-all-16 | 0 [Available; 61/61] | USD/normalized-adjusted-close |
| baseline | SecondDifferences | pair-specific-supplementary | 0 [Available; 61/61] | USD/normalized-adjusted-close |
| compressed-d180 | Levels | matrix-wide-primary-all-16 | 0 [Available; 63/63] | USD/normalized-adjusted-close |
| compressed-d180 | Levels | pair-specific-supplementary | 0 [Available; 63/63] | USD/normalized-adjusted-close |
| compressed-d180 | EndpointAlignedResiduals | matrix-wide-primary-all-16 | 0 [Available; 63/63] | USD/normalized-adjusted-close |
| compressed-d180 | EndpointAlignedResiduals | pair-specific-supplementary | 0 [Available; 63/63] | USD/normalized-adjusted-close |
| compressed-d180 | FirstDifferences | matrix-wide-primary-all-16 | 0 [Available; 62/62] | USD/normalized-adjusted-close |
| compressed-d180 | FirstDifferences | pair-specific-supplementary | 0 [Available; 62/62] | USD/normalized-adjusted-close |
| compressed-d180 | SecondDifferences | matrix-wide-primary-all-16 | 0 [Available; 61/61] | USD/normalized-adjusted-close |
| compressed-d180 | SecondDifferences | pair-specific-supplementary | 0 [Available; 61/61] | USD/normalized-adjusted-close |
| delayed-d249 | Levels | matrix-wide-primary-all-16 | 0 [Available; 63/63] | USD/normalized-adjusted-close |
| delayed-d249 | Levels | pair-specific-supplementary | 0 [Available; 63/63] | USD/normalized-adjusted-close |
| delayed-d249 | EndpointAlignedResiduals | matrix-wide-primary-all-16 | 0 [Available; 63/63] | USD/normalized-adjusted-close |
| delayed-d249 | EndpointAlignedResiduals | pair-specific-supplementary | 0 [Available; 63/63] | USD/normalized-adjusted-close |
| delayed-d249 | FirstDifferences | matrix-wide-primary-all-16 | 0 [Available; 62/62] | USD/normalized-adjusted-close |
| delayed-d249 | FirstDifferences | pair-specific-supplementary | 0 [Available; 62/62] | USD/normalized-adjusted-close |
| delayed-d249 | SecondDifferences | matrix-wide-primary-all-16 | 0 [Available; 61/61] | USD/normalized-adjusted-close |
| delayed-d249 | SecondDifferences | pair-specific-supplementary | 0 [Available; 61/61] | USD/normalized-adjusted-close |

D11 uses the same scoped terminal L07 comparison and reports the four independent agreement predicates. Established true, established false, unestablished, unavailable, not-applicable and failure remain distinct; each predicate retains its exact denominator. The table is not pooled across support identities. Numerical agreement does not imply context agreement.

| Variant | Support role | Predicate | True | False | Unestablished | Unavailable | Not applicable | Failure | Exact denominator |
|---|---|---|---:|---:|---:|---:|---:|---:|---:|
| baseline | matrix-wide-primary-all-16 | endpoint | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| baseline | matrix-wide-primary-all-16 | stencil | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| baseline | matrix-wide-primary-all-16 | context | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| baseline | matrix-wide-primary-all-16 | numerical | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| baseline | pair-specific-supplementary | endpoint | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| baseline | pair-specific-supplementary | stencil | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| baseline | pair-specific-supplementary | context | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| baseline | pair-specific-supplementary | numerical | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| compressed-d180 | matrix-wide-primary-all-16 | endpoint | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| compressed-d180 | matrix-wide-primary-all-16 | stencil | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| compressed-d180 | matrix-wide-primary-all-16 | context | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| compressed-d180 | matrix-wide-primary-all-16 | numerical | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| compressed-d180 | pair-specific-supplementary | endpoint | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| compressed-d180 | pair-specific-supplementary | stencil | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| compressed-d180 | pair-specific-supplementary | context | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| compressed-d180 | pair-specific-supplementary | numerical | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| delayed-d249 | matrix-wide-primary-all-16 | endpoint | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| delayed-d249 | matrix-wide-primary-all-16 | stencil | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| delayed-d249 | matrix-wide-primary-all-16 | context | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| delayed-d249 | matrix-wide-primary-all-16 | numerical | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| delayed-d249 | pair-specific-supplementary | endpoint | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| delayed-d249 | pair-specific-supplementary | stencil | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| delayed-d249 | pair-specific-supplementary | context | 63 | 0 | 0 | 0 | 0 | 0 | 63 |
| delayed-d249 | pair-specific-supplementary | numerical | 63 | 0 | 0 | 0 | 0 | 0 | 63 |

## Charts and source associations

- `event_centered_levels.png` — source: event_origin_context.csv.gz, analytical_waveform_checks.csv.gz, event_source_waveforms.csv.gz.
- `event_residual_response.png` — source: event_origin_context.csv.gz, analytical_waveform_checks.csv.gz.
- `event_first_difference_response.png` — source: event_origin_context.csv.gz, analytical_waveform_checks.csv.gz.
- `event_second_difference_response.png` — source: event_origin_context.csv.gz, analytical_waveform_checks.csv.gz.
- `full_window_metric_trajectories.png` — source: all_origin_metric_values.csv.gz, origin_inventory.csv.gz.
- `l09_turning_coordinate_displacement.png` — source: L09_turning_points.csv.gz.
- `c01_transformation_comparisons.png` — source: C01_population_associations.csv.gz.
- `c02_training_window_differences.png` — source: C02_training_window_comparisons.csv.gz.
- `c03_common_coordinate_differences.png` — source: D06_C03_common_coordinates.csv.gz.
- `c03_common_coordinate_domains_l07.png` — source: D06_C03_common_coordinates.csv.gz.
- `d11_agreement_and_coverage.png` — source: D11_agreement_summary.csv.gz, D11_selected_agreement.csv.gz.
- `event_retention_across_windows.png` — source: event_origin_context.csv.gz.

The manifest distinguishes deterministic table bytes from environment-dependent PNG encoding. Every chart has source-table associations and exact PNG digest/size. Event annotations and missing/delayed support markers originate from accepted D10, not outcome-derived labels.

## Validation, resources, limitations, and next work

D01–D10 read-only verification took 35.689 s and D11 accepted-complete verification took 47.892 s in this session; CP2.1 and R1 packages verified without regeneration. CP2.2 analysis took 358.231 s and chart generation 77.691 s; selective D09 retrieval used 212 query calls / 636 segment reads. Peak observed working set was 6428872704 bytes; output tables used 97145382 bytes and charts 4486530 bytes. These are measurements, not guaranteed resource bounds.

Regression validation retains the existing 87-test Python baseline and adds focused CP2.2 tests. The accepted 667-test C# regression and TensorSpace T5 verification are inherited; no C# rebuild, production numerical rerun, or evidence regeneration was authorized. The all-family missing/delayed-observation characterization remains CP2.4. No CP2.3 implementation is started; CP2.3 readiness requires architectural and scientific review of this descriptive package first.

**Disposition:** CP2.2 draft submitted for architectural and scientific review. Do not merge to main or begin CP2.3.
