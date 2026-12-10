# Aetherion A2.1.2.2a.3.3 CP2.4 — Cross-Family Scientific Synthesis

- **Candidate identity:** `aetherion.a2.long-history-cp2-4-cross-family-synthesis.v1:bff16e73febd84bab6fdddbe34c5823620b0f48fcd09467cc253fdf0ec8baaad`
- **Status:** candidate for architectural review; architectural acceptance is **not claimed**.
- **Expectations:** V1 committed at `307e945007944c561d54a70b0113350f8a1af899` before new CP2.4 outcome derivation.
- **Prerequisite verification:** freshly executed and recorded during construction; this package's later package-only verification does not rerun historical gates.
- **Scope:** descriptive synthesis of previously investigated synthetic fixtures, not a blinded or independent confirmatory experiment.
- **Accepted input identities:** D01–D10 `aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118`; D11 `aetherion.a2.long-history-c03-agreement-extraction.v1:a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d`; CP2.1 `aetherion.a2.long-history-cp2-1-analysis.v1:0af4b0e013bbde31874d991dd4f9bce946305237d22c6bc98eb19ad045835c98`; CP2.1 R1 `aetherion.a2.long-history-cp2-1-refinement.v1:1b5de3c934c663904521445609d9308206979f6400e63398a02e1a365002991e`; CP2.2 `aetherion.a2.long-history-cp2-2-local-dynamics.v1:251c584b7d514a948a2e56cdabf406d6f3215d37c345dd871c29fec590100364`; CP2.2 R1 `aetherion.a2.long-history-cp2-2-refinement.v1:39b4b2b13da8852c8a2a12faecf9850ffebc2f7795be9e27093a7c8ca9a9d195`; CP2.3 `aetherion.a2.long-history-cp2-3-mixed-irregular.v1:d5468b79589d70571e23d56bf85b145a95f9b52a0cf8cbcc60f3993d628b870b`.

## Inventory and method

All frozen families L01–L15 are included across baseline, compressed-D180 and delayed-D249. The accepted inventory reconciles to **45 experiments**, **1,035 scheduled origins**, **16,560 configuration slots**, **12,165 successful**, **4,395 ineligible**, **0 failed**, **84,240 D08 aggregate records**, and **1,937,520 D08A associations**. Four windows and four transformations are retained. The complete row-level scalar D03 metric inventory, every C02 row, every accepted D02 mapping, the C01 support-role views, the D06/D11 support and predicate summaries, and D01/D07C/D08/D08A coverage records are in the bound tables.

This work does not regenerate historical evidence, query D09, create fixtures, execute production numerical calculations, run an FFT, or forecast. D08 remains the authority for production aggregates; CP2.4 only summarizes accepted evidence. Overlapping origins and windows are dependent descriptive records; no inferential intervals, p-values, significance, superiority, preferred transform/window, or composite score are asserted.

## Unified family and transformation characterization

`family_profiles.csv.gz` preserves each predeclared mathematical definition. Constants and linear ramps have the expected ideal difference structure; alternating and periodic controls distinguish amplitude cancellation/attenuation and phase; impulses and level shifts produce transient versus persistent responses; the turning-point family has a piecewise-linear slope change; mixed and irregular families retain their deterministic components. These are mathematical descriptions of the frozen definitions, not labels inferred from outcomes. `transformation_profiles.csv.gz` preserves all scalar D03 origin-level rows with status, unit, numerator/denominator and source row. `cross_family_transformation_profiles.png` displays only the same-unit baseline/W02 first-difference RMS metric by family and transformation; absent defined values remain gaps. It is not a quality ranking.

Identity leaves constant levels unchanged and has zero phase delay. A trailing width-m moving average has a centered ideal response phase corresponding to `(m−1)/2` observations on its positive-sinc branch; it preserves a linear slope while shifting the level by the trailing-window centroid, and spreads isolated impulses across its support. Alternating/Nyquist behavior, periodic attenuation, and reversals are frequency dependent; persistent level changes and turning points also depend on boundary/support placement. Rounded finite support, warm-up, mapped coordinates, and unavailable states qualify the historical observations; none is silently filled.

## Training-window sensitivity

The full accepted D05/C02 rows are retained in `C02_training_window_sensitivity.csv.gz`, including W02 and alternate full-window operands, signed difference, units, statuses, support and fitting boundaries. The chart shows baseline Identity population-standard-deviation signed differences against W02, separately for W01, W03 and W04 and by family. C02 is a comparison of accepted full-window operands, **not** a common-coordinate comparison. Other metrics and units remain in the table rather than being pooled.

## Support, agreement, and realized coverage

`C01_population_summary.csv.gz` contains two explicit views per accepted pair row: complete-fourway primary values are available only when the joined D07 primary membership is eligible, realized and successful; pair-specific supplementary values remain separate. C03 table output distinguishes D06 matrix-wide and pair-specific roles and retains D11 endpoint, stencil, context and numerical predicate counts and point denominators independently. Unavailable, defined-empty, undefined, ineligible and failed states remain statuses, not false predicates. Coverage retains D01 scheduled totals, D02 execution states, D07C expected/realized population counts, all D08 aggregate rows, and D08A state/reason association counts. The support chart's panels do not combine these unlike denominators.

## Source-variant sensitivity

The 16,560 accepted D02 configuration mappings are retained individually. Scheduled-session ordinal/date, physical source row, eligible-observation coordinate, origin cutoff, fitting and warm-up boundaries, support identities and lifecycle statuses remain separately named. The coordinate chart plots only actual W01/E01 origin mappings from D02 for each family and variant; missing values are gaps, not interpolated continuity. The compressed-D180 and delayed-D249 variants change the mapping and support/availability populations; a scheduled coordinate is not a physical row or eligible coordinate. No unobserved values or continuity are inferred.

## Analytical frequency-response reference

For observation-index frequency `f` cycles/observation, `H_m(f)=exp(−iπf(m−1)) sin(πmf)/(m sin(πf))`, with the continuous DC limit. This geometric-series closed form is independently compared with direct finite summation for complex response and magnitude, conjugate symmetry, Nyquist, and both signed-sinc branches; the frozen tolerance remains `1e-12`. Exact roots are selected from rational grid coordinates, validated against both floating calculations, and serialized as exact zero complex gain/amplitude. The separate `numericalVerificationResidual` records the floating residual from that exact value at roots (or direct-sum versus closed-form error elsewhere); it is not the ideal gain. Phase and delay are unavailable at exact roots. The chart is ideal analytical response, not an FFT result.

`frozen_control_response.csv.gz` separates exact ideal component controls from already accepted finite-window checks. CP2.1 checks for L04–L06 and CP2.3 component-decomposition checks for L10–L12 are rounded/mapped finite-support evidence; CP2.3 decomposition checks concern component-sum reconstruction, not an isolated spectral estimate. The ideal response must not be conflated with those finite-window records. All **375,708** selected historical finite-control operand/decomposition checks reconcile within their unchanged accepted tolerances. Analytical checks evaluated **1052** response cells, **4** DC limits, and **4** exact-zero cells; unexpected checks: **0**.

## Next-stage readiness and unresolved questions

The separate proposal, `A2_1_2_2A_3_3_CP2_4_FREQUENCY_DOMAIN_PROPOSAL.md`, is non-authorizing. Before any future experiment it requires explicit decisions on observation-coordinate semantics, raw versus smoothed input, trend/DC treatment, FFT normalization, finite-window and boundary behavior, leakage/resolution, component selection/reconstruction, and causal fitting versus future forecasting. No future frequency experiment or forecasting is authorized here.

## Limitations and verification

Fixtures are synthetic, deterministic and previously investigated; rounded components, finite support, overlapping origins, heterogeneous units, and variant-dependent mappings limit generalization. The synthesis establishes no real-market property, causal effect, statistical significance, superiority, or forecast skill. See the table inventory for exact source bindings and the manifest for raw/decoded table digests, chart bindings, implementation provenance and report bytes.

- C01 view rows: 99,360; complete-fourway primary view rows: 49,680; pair-specific supplementary view rows: 49,680.
- C03 D06 source rows summarized: 99,360; D11 source rows summarized: 99,360; four independent predicate families retained.
- Output table rows: `{"C01_population_summary.csv.gz": 99360, "C02_training_window_sensitivity.csv.gz": 173880, "C03_agreement_summary.csv.gz": 325200, "coverage_summary.csv.gz": 271617, "family_profiles.csv.gz": 15, "frozen_control_response.csv.gz": 892, "ideal_frequency_response.csv.gz": 1052, "scope_inventory.csv.gz": 45, "source_variant_sensitivity.csv.gz": 16560, "transformation_profiles.csv.gz": 170310}`.
- Resource observations: analysis 63.665s; prerequisite verification 221.053s; tables 52,668,331 compressed bytes / 1,480,754,574 decoded bytes; charts 962,253 bytes. These are environment-specific observations, not guarantees.

**Acceptance boundary:** Package integrity and report association do not establish architectural acceptance. CP2.4 remains a candidate and stops for architectural review.
