# Aetherion A2.1.2.1d — Synthetic Scientific Results

**Scope:** Deterministic synthetic financial values only. These observations validate behavior of the frozen descriptive workflow; they do not establish market effectiveness, predictive performance, profitability, or that any transformation is preferable.

## Study completion and independent checks

All 13 frozen signal families S01–S13 were generated, imported as positive adjusted-close values for synthetic-only NYSE instruments, reloaded from verified immutable import artifacts, strictly admitted, and executed through authoritative preflight and the controlled runner. Each fixture produced 7/7 common-cohort origins, 28/28 successful configuration attempts, 7 primary realized origins, 21 primary comparisons, 21 supplementary comparisons, and 80 aggregate records. Over the whole study: 364 configuration attempts, 91 realized origins, 273 primary plus 273 supplementary comparisons, and 1,040 aggregate records.

The independently implemented Python oracle reconstructed source formulas and fingerprints, original dates/rows, trailing transformations, residuals, scalar measurements, raw first/second differences, per-origin direction classification, each pair metric and all nine contingency cells, exact endpoint support, support units/mappings, primary and supplementary populations, and aggregate summaries/coverage. All 546 comparisons and 1,040 aggregates reconciled. The finite-value tolerance stayed at the predeclared `1e-10 + 1e-11*max(abs(actual),abs(reference))`; counts, dates, source mappings, statuses, support, cohorts, and identities were exact. The separate retrospective compatibility execution completed with a null cutoff. Fixture fingerprints are listed in [compact validation evidence](evidence/A2_1_2_1D_VALIDATION_EVIDENCE.md); the frozen formulas and schedule are in the [synthetic protocol](A2_1_2_1D_SYNTHETIC_EXPERIMENT_PROTOCOL.md).

### R1 independent validation hardening

- F1 checks the exact 16-metric inventory for every successful configuration and the exact four paired metrics, including observation-count values, status/reason, finiteness, unit, denominator, expected/realized support, and zero-denominator propagation.
- F2 validates actual fitting, transformed, residual, warm-up, difference-point, prospective-target and retained comparison-support mappings against source rows/dates/availability/revisions/evidence. Strict cutoffs equal each synthetic origin availability timestamp. The retrospective projection retains actual unknown-availability mappings and is independently checked for null cutoff and its one-origin, four-configuration population.
- F3 reconstructs seven scheduled/common-eligible origins, 28 eligible/attempted/successful configurations, seven primary origins, 21 primary and 21 supplementary comparisons, and 80 aggregate records per fixture. Across S01–S13, that is 364 configuration attempts, 546 paired comparisons and 1,040 aggregates. All aggregate counts, coverage, summary states, means, minima and maxima are rebuilt from individual records.
- F4 uses exact rational representations of the accepted binary64 operands for trailing SMA sums/means, raw second differences, first differences, means, RMS, population standard deviation and absolute magnitudes, with the declared final binary64 rounding. The fixed tolerance and source fixture controls did not change; no numerical discrepancy or production change resulted.
- F5 corrections are recorded in the protocol: candidate ordinals 0–6 are zero-based; the production cap is 2,000 origins/8,000 attempts while P05 measured 500/2,000; S04 net-change differences arise from transformed values at identical matched fitting endpoints, not different fitting support.

The standard-library negative suite passed 20/20 deliberately mutated-evidence tests (missing/duplicate metrics, fixtures, comparisons and aggregates; status, mapping, cutoff, warm-up, count, coverage, and nonfinite-value mutations). See the integration record for the reproducible command. Identity self-mutations test only the independent Python encoder; production behavior is verified separately by matching the fixed known-answer vectors emitted by the actual workflow.

An initial smoke-reference draft had reversed the residual sign. It was discarded before the full study; final residuals use the accepted `input endpoint - transformed output` convention. No fixture, schedule, tolerance, or transformation control was changed to obtain results. Final reference validation found no unresolved numerical discrepancy.

## D01 — Constant and linear behavior (S01–S03)

**Expected mathematics and reference:** Identity and each trailing SMA preserve a constant exactly. For linear input with increment `m` and window `w`, the causal right-endpoint SMA has endpoint residual `m*(w-1)/2`, preserves slope, and has equal net change over the same support. The independent Decimal/binary64 oracle checked these outcomes and the raw second-difference stencil.

| Fixture / transformation | Observed RMS first change | Observed mean residual (`input - output`) | Net change | Direction agreement to Identity | Interpretation |
|---|---:|---:|---:|---:|---|
| S01 constant; E01–E04 | 0 | 0 | 0 | 1.000 | All levels remain 100; residuals and first/second changes are zero. Roughness ratio and reduction are mathematically undefined because the Identity denominator is exactly zero; flat directions agree. |
| S02 +0.25 ramp; E02 | 0.25 | +0.125 | +31.25 | 1.000 | Slope and net change are preserved; residual matches +0.25*(2-1)/2. |
| S02 +0.25 ramp; E03 | 0.25 | +0.25 | +31.25 | 1.000 | Residual matches +0.25*(3-1)/2; second changes are zero. |
| S02 +0.25 ramp; E04 | 0.25 | +0.50 | +31.25 | 1.000 | Residual matches +0.25*(5-1)/2; second changes are zero. |
| S03 -0.25 ramp; E02/E03/E04 | 0.25 | -0.125 / -0.25 / -0.50 | -31.25 | 1.000 | Signed offsets follow the negative slope; change magnitudes and net change are preserved. |

Observed values agree with the independent reference within the predeclared tolerance. Differences are per observation step, not physical derivatives.

## D02 — Alternating and periodic behavior (S04–S06)

| Fixture / transformation at final origin | Roughness ratio | Roughness reduction | Direction agreement | Net-change difference | Interpretation |
|---|---:|---:|---:|---:|---|
| S04 alternating; E02 SMA-2 | 0.000 | 1.000 | 0.000 | +4.000 | Even-window SMA-2 produces a constant right-endpoint output from the alternating pair; it removes all local movement and all directional agreement. |
| S04 alternating; E03 SMA-3 | 0.333 | 0.667 | 1.000 | +2.667 | Odd-window output retains the alternating direction while reducing movement. |
| S04 alternating; E04 SMA-5 | 0.200 | 0.800 | 1.000 | +3.200 | Movement is lower but directions remain; net-change differs because SMA-5 produces different transformed values at the same matched fitting endpoints. |
| S05 period-20 sine; E04 SMA-5 | 0.900 | 0.100 | 0.792 | +3.368 | The known fixture period attenuates only modestly at this window; movement, direction, and endpoint net-change tell different stories. |
| S06 periods 18 and 7; E04 SMA-5 | 0.553 | 0.447 | 0.520 | -1.593 | The two known components respond differently; the lower roughness coexists with only 52% direction agreement. |

These periods are specified fixture inputs, not frequencies discovered by Aetherion. No FFT, spectral estimation, or curve fitting was performed. The observed S04 case is a direct example where lower local movement does not mean preserved direction.

## D03 — Local events, shifts, and reversal (S07–S09)

Values below are actual endpoint-aligned results near frozen event coordinates; residual remains input minus transformed output. Indices are zero-based source positions.

| Fixture / event | SMA | At event endpoint | Subsequent trailing response | Interpretation |
|---|---|---|---|---|
| S07 +40 spike at 150 (source 170) | SMA-2 | Output 150; residual +20 | At 151, source 130/output 150/residual -20; baseline resumes at 152. | A one-step positive event creates a two-endpoint residual response and no coordinate shift. |
| S07 +40 spike at 150 | SMA-5 | Output 138; residual +32 | Output remains 138 through 154, with residual -8 at endpoints 151–154; baseline resumes at 155. | The known trailing window carries the level perturbation through four later endpoints. |
| S07 -30 spike at 160 (source 100) | SMA-2 | Output 115; residual -15 | At 161 residual +15; baseline resumes at 162. | The signed residual reverses after the isolated negative event. |
| S07 -30 spike at 160 | SMA-5 | Output 124; residual -24 | Residual +6 at endpoints 161–164; baseline resumes at 165. | The same five-endpoint response is visible with reversed signs. |
| S08 persistent +8 level shift at 150 | SMA-5 | Output 121.6; residual +6.4 | Output rises by 1.6 per endpoint and reaches 128 at 154; residual reaches zero then. | A persistent structural change is absorbed gradually over the trailing window; residual sign/magnitude distinguish transition from the new level. |
| S09 reversal at 150 | SMA-5 | Residual +0.5 at 150 | Residual is +0.1 at 151, then -0.2, -0.4, and -0.5 at 152–154 as the output responds to the new slope. | The output remains causal and right-endpoint aligned; no group-delay correction or turning-point detector is applied. |

The independent oracle verifies each transformed value, signed residual, source row/date, and difference at the event-adjacent coordinates. The events are known from the protocol; no event or change-point detector is part of production.

## D04 — Mixed behavior (S10–S13)

| Fixture / E04 at final origin | Roughness reduction | Direction agreement | Mean absolute residual | Net-change difference | Different dimensions imply |
|---|---:|---:|---:|---:|---|
| S10 trend + period-16 component | 0.129 | 0.752 | 0.928 | +1.478 | Moderate local attenuation with mostly preserved direction, but an endpoint net-change offset remains. |
| S11 period-20 + deterministic irregular sequence | 0.801 | 0.648 | 4.695 | -0.180 | Strong movement attenuation does not eliminate direction changes or the structured residual; a small net-change difference does not imply a small pointwise residual. |
| S12 trend + periodic + irregular + two signed events | 0.790 | 0.632 | 4.123 | -15.614 | Large net-change difference and strong local attenuation coexist with materially incomplete directional agreement. |
| S13 fixed deterministic irregular sequence | 0.795 | 0.704 | 1.232 | -1.436 | Movement attenuation is high, while the residual retains irregular structure; direction is better preserved than in S11/S12 but is not identical. |

These are per-origin descriptive readings. None is collapsed to a composite score or used to select a winner. Residual magnitude is not interpreted automatically as noise.

## D05 — Successive-origin stability

The frozen dates were 2023-07-12, 2023-07-26, 2023-08-09, 2023-08-23, 2023-09-07, 2023-09-21, and 2023-10-05. Each origin retained 126 fitting values. The identical full cohort produced 3 primary and 3 supplementary comparisons at every origin; aggregate coverage denominators remain the declared populations.

- S02/E04 was invariant across the seven origins: RMS first change 0.25, mean absolute residual 0.50, and direction agreement 1.00.
- S11/E04 varied across origins: RMS first change ranged approximately 1.7251–1.7793; direction agreement ranged 0.648–0.688. Residual magnitude also varied; this describes response to changing overlapping windows, not independent samples.
- S12/E04 also showed origin variation: RMS first change approximately 1.6625–1.7143; direction agreement 0.632–0.656.

No p-values, confidence intervals, significance tests, or independence assumptions were used. Origins share observations and are not independent experimental replicates.

## Populated canonical identity fixture

The validation runner's `identity` mode uses the actual verified import/preflight/execution path and emits a full temporary JSON input (about 27 MB; not committed). Fixed inputs include S02's 190 exact decimal values, deterministic source rows/dates, import ID `import-00000000000000000000000000000000`, one eligible origin on 2023-10-05 with cutoff `2023-10-05T22:00:00Z`, a 126-value fit, all four successful configurations, 3 primary and 3 supplementary comparisons, and 80 aggregates. Specification identity is `aetherion.a2.descriptive-experiment-specification.v2:bf7ccbcc20a4fc32ccedf24302657166499178877f1c17db472292d8d243fe01`; cohort identity is `aetherion.a2.descriptive-preflight-cohort.v1:bc7dd7906a16753ebbbaf75d92f78f158b4dc962c394c28e3244ca008329f37f`; fitting support identity is `aetherion.a2.fitting-support.v1:6a7fb5041f4352d87dd2c29f8378c2e255c43e88a775e2c8096cb6a14c94417f`.

The independent Python reference encodes canonical UTF-8 strings with little-endian Int32 byte lengths, bools as one byte, Int32/Int64 little-endian, and finite binary64 little-endian. Nullable fields carry presence/sentinel rules as used by the accepted identity schema; collection boundaries/counts are explicit; negative zero is normalized; NaN/infinity are rejected. DateOnly day numbers and UTC ticks are independently converted. The calculation does not call production identity code or depend on JSON field-order hashing.

| Identity layer | Populated known-answer vector |
|---|---|
| Execution policy | `aetherion.a2.execution-policy.v1:32c56a0a19a7024b11b9c9deb726792bfbdd75136503a5390158b22e3546c437` |
| Numerical result | `aetherion.a2.numerical-result.v1:c3f28a9ac1a9a64f17f612c5e7aee3519ee120288c4000683c399f6245c0ffcf` |
| Result content | `aetherion.a2.result-content.v1:221275ed72a4e677b0e4710c83c8a3db5444b0f9c5275bd4b251016e6d1bbdd0` |

The fixture fixes accepted TensorSpace source/provenance, approved package archive and assembly hashes, runtime `.NET 10.0.15`, process X64, and OS X64. The production-generated vectors match exactly. Independent-reference mutations check negative-zero normalization, NaN and both infinity rejections, UTF-8 and length-boundary behavior, culture-independent encoding, numerical-setting/resource-policy sensitivity, and invariance to operational run IDs, elapsed time, timestamps, and both assembly machine paths. These mutations exercise the reference encoder only; they do not prove production mutation behavior. The accepted empty-cohort vectors are preserved unchanged.

## Limitations

Results are deterministic synthetic experiments under one calendar/source model and one fixed 126-observation fit. Synthetic availability timestamps are controlled metadata, not authenticated historical market availability. Known sine frequencies are not discovered; no forecasting, real-market data, predictive accuracy, trading, profitability, statistical inference, or winning-transformation claim is supported. Full point-level JSON is local reproducibility output, not a persistent experiment artifact contract. Resource observations and package evidence are documented separately.
