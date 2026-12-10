# Aetherion A2.1.2.2a.3.3 CP2.4 — Predeclared Expectations V1

- **Version:** 1
- **Status:** Frozen and committed before CP2.4 table derivation or cross-family outcome inspection.
- **Starting accepted-main revision:** `07a812136370944cb8c8718bc579c607665dc151`.
- **Branch:** `draft/A2.1.2.2a.3.3-CP2.4`.
- **D01–D10 identity:** `aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118`.
- **D11 identity:** `aetherion.a2.long-history-c03-agreement-extraction.v1:a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d`.
- **CP2.1 identity:** `aetherion.a2.long-history-cp2-1-analysis.v1:0af4b0e013bbde31874d991dd4f9bce946305237d22c6bc98eb19ad045835c98`.
- **CP2.1 R1 identity:** `aetherion.a2.long-history-cp2-1-refinement.v1:1b5de3c934c663904521445609d9308206979f6400e63398a02e1a365002991e`.
- **CP2.2 identity:** `aetherion.a2.long-history-cp2-2-local-dynamics.v1:251c584b7d514a948a2e56cdabf406d6f3215d37c345dd871c29fec590100364`.
- **CP2.2 R1 identity:** `aetherion.a2.long-history-cp2-2-refinement.v1:39b4b2b13da8852c8a2a12faecf9850ffebc2f7795be9e27093a7c8ca9a9d195`.
- **CP2.3 identity:** `aetherion.a2.long-history-cp2-3-mixed-irregular.v1:d5468b79589d70571e23d56bf85b145a95f9b52a0cf8cbcc60f3993d628b870b`.
- **CP2.3 manifest SHA-256:** `b5d856577d2f50183a5c2b307547860a7fde9b2a2175de2ca2cd7058dd8c535e`.

## 1. Purpose, scientific questions, and limits

CP2.4 is a **descriptive synthesis of previously investigated synthetic fixtures and accepted evidence**, not an independent confirmatory, blinded, or stochastic experiment. Earlier accepted reports may inform this protocol. No new production numerical experiment, synthetic fixture, D09 experiment, FFT experiment, or forecast is authorized. The purpose is to consolidate the accepted time-domain characterization for all frozen families and state what a later frequency-domain study would need to decide.

The frozen questions are:

1. What known mathematical components and time-domain properties distinguish L01–L15, and what accepted finite-window evidence describes their observed levels, residuals, derivatives, periodic behavior, transients, and persistent dynamics?
2. How do Identity, SMA2, SMA3, and SMA5 behave across those known components, while retaining distinctions among constant/linear, periodic/phase, alternating, impulse, level-shift, turning-point, mixed, and deterministic irregular behavior?
3. What do accepted C02 full-window comparisons against W02 show across families, without treating them as common-coordinate values or pooling unlike units?
4. What do C01, C03, D07, D08A, and D11 establish about matched support, matrix-wide support, agreement predicates, denominators, status, and scheduled/realized coverage?
5. How do baseline, compressed-D180, and delayed-D249 source variants alter coordinate mappings, eligible observations, fit inputs, availability, and the descriptive evidence?
6. What is the ideal analytical frequency response of Identity and trailing SMA widths 2, 3, and 5, and how does it relate to already accepted rounded finite-window controls?
7. Which coordinate, preprocessing, normalization, boundary, leakage, resolution, component-selection, and forecasting decisions must be settled before a separate frequency-domain experiment is proposed?

No result may be framed as statistical significance, superiority, a preferred transform/window, signal improvement, prediction, market inference, or universal property beyond the stated mathematical conditions and frozen fixtures. Deterministic irregular components are not random noise.

## 2. Frozen inventory and input gates

Include all frozen families L01–L15 and all three source variants: `baseline`, `compressed-d180`, and `delayed-d249` (45 experiments). Preserve all 23 scheduled origins per experiment, all 16 W01–W04/E01–E04 slots per origin, every lifecycle state, all accepted records and four-window/four-transformation coverage.

The independently reconciled inventory is fixed at:

| Quantity | Expected |
|---|---:|
| Experiments | 45 |
| Scheduled origins | 1,035 |
| Configuration slots | 16,560 |
| Successful configurations | 12,165 |
| Ineligible configurations | 4,395 |
| Failed configurations | 0 |
| D08 aggregate records | 84,240 |
| D08A aggregate-origin associations | 1,937,520 |

Before CP2.4 derivation, freshly verify read-only D01–D10 and accepted-complete D11; verify CP2.1, CP2.1 R1, historical CP2.2, accepted-complete CP2.2 R1/F5, and pinned accepted-complete CP2.3 including its exact repository report copy. Retain the exact identities and CP2.3 package/manifest pins above. Verify CP2.1 R1 and CP2.2 R1 report-copy associations. Do not regenerate, rewrite, migrate, or normalize accepted evidence. Distinguish the fresh prerequisite verification performed during package construction from recorded prerequisite-verification evidence checked by a later package-only verifier run.

Retain windows W01/W02/W03/W04 as 63/126/252 eligible-observation rolling windows and expanding history, respectively. Retain E01 Identity and E02/E03/E04 trailing simple moving averages of widths 2/3/5. These are observation counts, not calendar durations. Use accepted source and fitting coordinates; never infer continuity from output adjacency.

The fixed family components are those already defined in the accepted source protocols; these compact labels/formulas are references, not outcome-derived classifications:

| Family | Frozen mathematical components |
|---|---|
| L01 | `x[s]=100` (constant). |
| L02 | `x[s]=100+0.25s` (increasing linear ramp). |
| L03 | `x[s]=180-0.25s` (decreasing linear ramp). |
| L04 | `x[s]=120+2(-1)^s` (alternating component). |
| L05 | `x[s]=120+round6(4 sin(2πs/20))` (rounded period-20 sinusoid). |
| L06 | `x[s]=130+round6(3 sin(2πs/18)+2 cos(2πs/7))` (rounded mixed period-18/period-7 control). |
| L07 | `x[s]=130+40I(s=150)-30I(s=160)+25I(s=320)` (three isolated impulses). |
| L08 | `x[s]=120+8I(s≥150)` (persistent level shift). |
| L09 | `x[s]=110+0.25 min(s,150)-0.25 max(s-150,0)` (slope reversal). |
| L10 | `x[s]=120+0.10s+round6(2 sin(2πs/16))` (trend plus period-16 sinusoid). |
| L11 | `x[s]=125+round6(3 sin(2πs/20))+u11[s]` (period-20 sinusoid plus frozen bounded deterministic irregular component). |
| L12 | `x[s]=110+0.08s+round6(3 sin(2πs/18))+u12[s]+12I(s=150)-8I(s=163)` (trend, period-18 sinusoid, deterministic irregular component, two impulses). |
| L13 | `x[s]=140+u13[s]` (frozen bounded deterministic irregular component). |
| L14 | `x[s]=120+0.05s+6I(s≥210)` (trend plus persistent level shift). |
| L15 | `x[s]=130+30I(s=80)-20I(s=300)` (two isolated impulses). |

`round6` and the exact `u11/u12/u13` recurrence, source rounding, dates, and variant mappings retain the accepted frozen definitions in the CP2.1 and CP2.3 expectation records. Do not regenerate those sequences or relabel them based on measured outcomes.

Metric selection is exhaustive, not discretionary: include every accepted D03 row with scalar metric kind and no series-valued payload (`metricKind`/`hasSeries` as defined in the extraction schema), retaining each stable metric identifier, unit, value, status/reason, numerator/denominator, support counts, and source row. Summaries group only by family, variant, window, transformation, metric identifier, and unit. Report defined counts over the fixed 23 scheduled origins and preserve all other status counts; do not emit a value summary for a series-valued metric. Include every accepted D04/C01 metric and both support roles, every accepted D05/C02 metric and all W02-relative alternates, every accepted D06/D11 domain/support role/predicate, all D07/D07C populations, all D08 rows and D08A association counts. No metric, comparison, domain, or predicate is selected or discarded after outcome inspection.

## 3. Population, measures, and aggregation rules

### WP1 — Unified family characterization

Use the family table above plus frozen labels and event annotations from the accepted reports and schemas. Summarize known component structure without assigning any new family label from outcome values. Include applicable levels, roughness, direction, endpoint-aligned residuals, first/second differences, periodic response, transient response, and persistent response.

For observed quantities, report only the exhaustive accepted measures frozen above, with identifiers, units, statuses, support, origin denominator, and source association. Use accepted scalar D03 rows and preserve their origin-level status counts; do not flatten series-valued metrics. Use D08 as the authority for production aggregates and do not recompute or relabel them. Any research summary is explicitly descriptive across overlapping, dependent origins, not an interval or inferential estimate.

### WP2 — Transformation behavior profiles

Characterize E01–E04 separately using applicable accepted mathematical properties and accepted D03/D04/D09 evidence. Preserve:

- constants and zero differences; linear SMA displacement and endpoint residual versus slope preservation;
- periodic amplitude attenuation and phase, including signed/complex response where magnitude alone conceals reversals;
- alternating-component cancellation/attenuation;
- isolated impulse spreading and recovery;
- persistent level-shift transition and continuing post-transition level;
- turning-coordinate/plateau support and availability;
- mixed-component interaction and deterministic irregular residual/difference behavior.

Distinguish ideal mathematical properties on complete regular support from rounded finite-window evidence and mapped/noncontiguous support. Never combine heterogeneous metric units or support into an overall score, rank, preferred transformation, or quality claim.

### WP3 — Training-window sensitivity

Summarize accepted D05/C02 comparisons against W02. Preserve reference and alternate window identifiers, both accepted full-window operands, signed difference, metric identifier, unit, status/reason, support/count denominator, and accepted boundaries. Keep W01/W03/W04 comparisons separate. Do not substitute pointwise D09 values or reinterpret C02 as a common-coordinate comparison. Aggregate only within identical metric, unit, status, and comparison keys; do not pool across families or unlike units.

### WP4 — Support, agreement, and coverage

Consolidate accepted C01/D04, C03/D06, D07/D07C, D08/D08A, and D11 without changing their roles:

- C01 complete-fourway primary and pair-specific supplementary populations remain distinct; do not infer primary values from pair-specific rows.
- C03 all-16 matrix-wide primary and pair-specific supplementary populations remain distinct.
- Endpoint, complete ordered-stencil, exact local transformation-context, and numerical agreement predicates remain independent.
- For each predicate retain true/false/unestablished counts and its point denominator; preserve unavailable, defined-empty, undefined, ineligible, and failed states as row-level statuses rather than predicate outcomes.
- Retain scheduled and realized origins/configurations, eligible and successful counts, exclusions, expected/realized support, and D08A association coverage. No unavailable or undefined value is imputed or called false.

### WP5 — Source-variant sensitivity

Summarize the three accepted variants using actual D01/D02 mappings and source identities. Keep scheduled-session ordinals/dates, physical row, eligible-observation coordinate, fit and warm-up membership, cutoff, availability, transform operands, and derivative stencil separately named. Report actual last-excluding/first-admitting origins where represented by accepted evidence; do not synthesize missing observations or infer continuity across D180 or D249. Compare outcomes only for explicitly matched quantities with the same units, statuses, and support definitions; do not pool variant populations.

### WP6 — Analytical frequency-response reference

For trailing SMA width `m ∈ {1,2,3,5}` and observation-index angular frequency `ω` radians/observation (equivalently `f=ω/(2π)` cycles/observation), use the exact ideal response:

`H_m(ω) = (1/m) Σ[k=0..m−1] exp(−iωk) = exp(−iω(m−1)/2) sin(mω/2)/(m sin(ω/2))`.

Define `H_1(ω)=1`. At DC use the continuous limit `H_m(0)=1`, phase 0, and no undefined phase. Report real and imaginary parts, amplitude `|H|`, phase where amplitude is nonzero, and phase delay only where the response's phase branch supports an interpretable delay; label the signed real response so a negative gain is not hidden by magnitude. At exact zero-amplitude frequencies, retain zero amplitude and an unavailable/not-defined phase and delay, not zero phase. Include roots in `[0, 0.5]` cycles/observation satisfying `f=j/m` for nonzero integer `j` below Nyquist; explicitly mark Nyquist behavior. Plot a fixed analytical grid `f=j/512`, `j=0..256`, plus exact roots and controls.

Include controls at the frozen periodic frequencies from L05/L06 and L10/L11/L12 (use their previously accepted periods/formulas), and the frozen alternating family L04 at Nyquist. Compute ideal values from known formulas only. Separately show the accepted rounded finite-window response evidence available in historical CP2.1/CP2.3 packages, retaining source association and qualification; do not infer an ideal property from rounded evidence. No FFT, spectral estimation, new D09 query, regression fit, or forecasting algorithm is permitted.

### WP7 — Synthesis and next-stage readiness

The synthesis report will state established descriptive results, caveats, and unresolved questions with traceable table references. A separate proposal will define a future, not-yet-authorized frequency-domain investigation, covering observation-coordinate semantics; raw versus smoothed input; trend/DC handling; FFT normalization; finite-window/boundary effects; leakage and resolution; component selection/reconstruction; causal fitting and the boundary between retrospective analysis and future forecasting. The proposal is not an implementation plan or execution authorization.

## 4. Frozen output and visualization inventory

The package will contain these deterministic gzip-CSV tables with explicit UTF-8/LF, invariant numeric serialization, and `\N` nulls:

1. `scope_inventory.csv.gz` — 45 experiment identities and exact input associations.
2. `family_profiles.csv.gz` — one frozen family profile per L01–L15, component definitions and evidence references.
3. `transformation_profiles.csv.gz` — family/variant/window/transformation/metric/status-aware descriptive profile rows.
4. `C02_training_window_sensitivity.csv.gz` — accepted D05 comparisons and full-window operands.
5. `C01_population_summary.csv.gz` — distinct primary/supplementary roles and coverage.
6. `C03_agreement_summary.csv.gz` — D06/D11 support role, predicate, status, denominator, and counts.
7. `coverage_summary.csv.gz` — scheduled/realized D02/D07/D07C/D08/D08A states and denominators.
8. `source_variant_sensitivity.csv.gz` — actual source-coordinate, cutoff, availability, and mapping evidence.
9. `ideal_frequency_response.csv.gz` — exact analytic grid, real/imaginary response, magnitude, phase/delay status, and roots.
10. `frozen_control_response.csv.gz` — frozen periodic/alternating analytic controls and separately identified accepted rounded evidence.

The report will be `A2_1_2_2A_3_3_CP2_4_CROSS_FAMILY_SYNTHESIS.md`; a byte-identical repository copy is required. The separate proposal will be `A2_1_2_2A_3_3_CP2_4_FREQUENCY_DOMAIN_PROPOSAL.md`.

Exactly five charts are required, with these exact table-source associations:

- `cross_family_transformation_profiles.png` ← `family_profiles.csv.gz`, `transformation_profiles.csv.gz`.
- `ideal_frequency_response.png` ← `ideal_frequency_response.csv.gz`, `frozen_control_response.csv.gz`.
- `training_window_sensitivity.png` ← `C02_training_window_sensitivity.csv.gz`.
- `source_variant_availability.png` ← `source_variant_sensitivity.csv.gz`.
- `population_coverage_and_support.png` ← `coverage_summary.csv.gz`, `C01_population_summary.csv.gz`, `C03_agreement_summary.csv.gz`.

Charts will show status-preserving gaps and keep incompatible units/roles separated. None may produce a composite score, preferred transformation, or misleading cross-unit aggregation. Every chart's exact source table association is verified against the manifest.

## 5. Analytical validation, schema, verifier, and acceptance criteria

Analytical checks will independently validate (a) all 45×23×16 accepted inventory rows reconcile to D01/D02 and the totals in §2; (b) aggregation keys, units, statuses, operands, source identities, and denominators are preserved; (c) C01/C03/D11 role and predicate denominator rules are not conflated; (d) source-variant mapping and cutoff transitions match actual accepted origins; and (e) ideal response values satisfy the closed form, DC limit, exact roots, conjugate/sign behavior, Nyquist alternating control, and trailing phase delay where applicable. Verify selected finite rounded controls against their existing accepted package records within the unchanged previously accepted tolerance where the table contains directly comparable observations; report qualification and rounding bounds separately. Unexpected comparisons block the affected interpretation and are not repaired by widening tolerances.

Version schemas for every output table and the manifest. The verifier must, from its first implementation:

- reconcile exact duplicated identity material and reject unexpected/missing identity keys;
- enforce exact unique table/chart inventories and safe relative artifact paths;
- validate schemas, headers, row structure/counts, and table raw-byte plus decoded-content SHA-256/byte totals;
- validate exact chart-source associations, inventory/reconciliation totals, analytical check summaries, and package/report identity;
- verify the manifest-bound report path, raw byte length, and SHA-256 in report-associated mode;
- distinguish package-only integrity verification, complete report-associated verification, recorded prerequisite evidence validation, and an actually fresh prerequisite verification;
- label CP2.4 as a candidate with architectural acceptance **not claimed**; internal consistency or report association is not architectural acceptance and does not pin an accepted CP2.4 identity.

Focused negative tests must cover identity-material tampering, duplicate/missing/extra artifacts, raw and decoded table digest mismatch, schema/row-count mismatch, chart association mismatch, reconciliation/status/denominator mismatch, unsafe artifact paths, report-copy path/bytes mismatch, and misreported fresh-versus-recorded prerequisite verification. Preserve all accepted inputs and historical report/package artifacts byte-for-byte.

The package is ready for architectural review only if all gates, frozen totals, analytical checks, schemas, verifier tests, chart bindings, and report-copy checks pass with no unexpected scientific inconsistency. Limitations and any blocked interpretation must be explicit. Passing these criteria does not mean accepted, merged, or authorized for frequency-domain implementation.
