# Aetherion A2.1.2.2a.3.3 CP2.1 — Predeclared Analysis Protocol

**Version:** 1  
**Status:** Frozen before inspecting the selected experiments' numerical outcomes.  
**CP2.1 starting revision:** `5edc9e9950b2aa2d32ecf7923a719a88915defe1` (clean branch after HF1 fast-forward from `main`).

## Scope and accepted contracts

This checkpoint is descriptive synthetic-control research, not model development. It uses only accepted D01–D11 evidence and selective D09 reads. The verified source data, numerical experiment, production metrics, and identities are not regenerated or modified. The 18 selected fixture/variant experiments are:

| Fixture | Source variants |
|---|---|
| L01 | baseline; compressed-D180; delayed-D249 |
| L02 | baseline; compressed-D180; delayed-D249 |
| L03 | baseline; compressed-D180; delayed-D249 |
| L04 | baseline; compressed-D180; delayed-D249 |
| L05 | baseline; compressed-D180; delayed-D249 |
| L06 | baseline; compressed-D180; delayed-D249 |

Expected structural scope is 18 experiments, 414 scheduled origins, 6,624 configuration slots, 33,696 aggregate records, and 775,008 aggregate-origin associations. Counts for eligible, attempted, successful, ineligible, undefined, unavailable, and failed states will be read and reconciled to accepted inventory; none will be inferred from these structural totals.

The fixed window matrix is W01=rolling 63 observations, W02=rolling 126, W03=rolling 252, W04=expanding history. E01 is Identity; E02/E03/E04 are causal trailing SMA widths 2/3/5. These are eligible-observation counts, never calendar-day spans. Rolling warm-up is 0/1/2/4 preceding eligible observations and is outside the fitting support. W04 has no external warm-up, preserves each transform's output prefix, and is experiment-eligible only at 256 or more eligible fitting observations. Use exact accepted schedule/source mapping, point-in-time availability cutoff, fitting and comparison contracts, statuses, units, and tolerance.

The baseline variants are the principal mathematical controls. Compressed-D180 omits scheduled ordinal 180 and shifts later physical/eligible mappings per the frozen mapping. Delayed-D249 excludes scheduled ordinal 249 until its availability timestamp is admitted by an origin cutoff. Neither variant is treated as contiguous equally spaced input at the omitted/delayed boundary. A formula requiring a complete consecutive source sequence applies only where the accepted mapping proves that sequence.

All summaries retain experiment/variant, scheduled-origin population, window/transformation, metric/comparison ID, support role, unit, status, denominator, coverage, and accepted source association. Scheduled origin, physical row, eligible coordinate, fitting-relative coordinate, evaluation coordinate, and availability are distinct. Do not pool incompatible populations. Complete-four-way C01, pair-specific C01, pair-specific C02/C03, and all-16 primary support remain separate. C02 is a full-window comparison, not a common-coordinate comparison. C03 uses common endpoints/stencils. D11 endpoint, ordered-stencil, exact-local-context, and numerical predicates remain independent, each with its exact point denominator; unestablished and zero-point categories are not false points.

## Mathematical expectations, frozen before outcome inspection

Let `x[n] = a + b n` be an equally spaced sequence, and let a complete trailing SMA of width `m` include the current endpoint. The accepted transform is

`SMA_m[n] = (1/m) sum(k=0..m-1) x[n-k] = x[n] - b(m-1)/2`, for `n >= m-1`.

This relation predicts level displacement, not level preservation. The endpoint-aligned residual `x[n] - SMA_m[n]` is `b(m-1)/2`; first differences preserve slope `b`, and second differences are zero in exact arithmetic. Binary64 representation/tolerance and finite source encoding qualify numerical comparisons. Do not extend the equation over missing/delayed source observations or different stencils.

| Family | Frozen control | Predeclared expectation and applicability |
|---|---|---|
| L01 | `x[s]=100` | Identity and every fully populated SMA preserve 100; residuals and first/second differences are zero; population SD is zero. Roughness is zero and its ratio/reduction with zero Identity denominator are undefined under the accepted contract, not 0 or 1. Directions are Flat. On shared baseline coordinates, levels/residuals and same-transform local contexts agree; differences agree only when the ordered stencil agrees. |
| L02 | `x[s]=100+0.25s`, `b=+0.25` | SMA2/3/5 endpoint levels are displaced below raw by 0.125/0.25/0.5; endpoint residuals are +0.125/+0.25/+0.5. First differences remain +0.25 and second differences are zero subject to numerical representation. The decreasing ramp L03 is the sign-reversed symmetry control. |
| L03 | `x[s]=180-0.25s`, `b=-0.25` | SMA2/3/5 levels are displaced above raw by 0.125/0.25/0.5; endpoint residuals are -0.125/-0.25/-0.5. First differences remain -0.25 and second differences are zero subject to numerical representation. Increasing/decreasing results should be symmetric after reflection, except for finite representation and fixture boundaries. |
| L02/L03 full windows | Same contiguous control | For a full SMA output over a complete `N`-point linear fitting sequence, the output mean equals the raw `N`-point mean: the shifted output range's center offset cancels the SMA displacement. First-difference means preserve `b`; full-window net change can differ because SMA outputs omit the first `m-1` endpoints. Population SD depends on output population length and is not presumed equal to Identity SD. These are full-window statistics, not C03 comparisons. |
| L04 | `x[s]=120+2(-1)^s` | E01 has alternating amplitude 2 around 120. For a complete contiguous source sequence, SMA2 cancels the alternating component (level 120); odd SMA3/SMA5 retain amplitudes `2/3` and `2/5` with the original endpoint phase. Residual amplitudes are 2, `4/3`, and `8/5` for SMA2/3/5. First-difference roughness RMS is 4 for Identity, 0 for SMA2, `4/3` for SMA3, and `4/5` for SMA5. Relative to Identity roughness, ratios are 0, 1/3, and 1/5; reductions are 1, 2/3, and 4/5. Direction agreement with Identity is expected to be 0 for canceled SMA2 and 1 for odd SMA widths on matched adjacent support; contingency cells and support counts must be reported, not inferred from that fraction. Cancellation/attenuation is descriptive, not inherently beneficial. |
| L05 | `x[s]=120+round6(4 sin(2 pi s/20))` | For the ideal unrounded period-20 sinusoid, `ω=2π/20`; causal SMA response is `H_m(ω)=(1/m)Σ(k=0..m-1) exp(-iωk)`, with amplitude `|sin(mω/2)/(m sin(ω/2))|` and phase delay `(m-1)/2` observations. Widths 2/3/5 attenuate and delay the oscillation according to this response; DC level 120 is preserved. The frozen source rounds the component to six decimals before storage, so this is a theoretical control, not an exact source-output claim. Compare with accepted decimal/binary64 source representation. |
| L06 | `x[s]=130+round6(3 sin(2 pi s/18)+2 cos(2 pi s/7))` | In the unrounded linear superposition, each component responds independently with the same `H_m` at its own frequency: period 18/amplitude 3 and period 7/amplitude 2; DC 130 is preserved. The combined rounded waveform is the average of its actual rounded source values, not an exact sum of two ideal filtered waves. Report each component's theoretical attenuation/phase only as a control, then describe combined levels, residuals, differences and window statistics. Do not perform FFT, peak detection, or fitting. |

For L05, the number of source cycles in the rolling lengths is 3.15, 6.3, and 12.6 for W01–W03. For L06, W01–W03 span 3.5/7/14 cycles of period 18 and 9/18/36 cycles of period 7. These unequal cycle counts can affect finite-window descriptive statistics and are not independent replications.

For L04–L06 and the ramps, the above equations apply to a complete adjacent observation sequence. The compressed omission changes scheduled phase/spacing around D180; the delayed row changes admitted support at origins governed by its availability. Near those boundaries, expectation classification is “consistent after accounting for accepted support/source representation” or “not applicable,” not an unconditional formula check. All comparisons retain warm-up/fitting boundary effects.

## Comparison and inference rules

- **C01:** Matched-support roughness and ratio/reduction, net-change difference, direction agreement, numerator/denominator and full 3×3 contingency counts. Preserve each within-window complete-four-way primary population separately from pair-specific supplementary populations. Exact-zero roughness denominator stays undefined.
- **C02:** Signed W02-reference differences for each alternate window, transformation, full-window metric; retain both values/statuses, units, counts and boundaries. Never describe these as common-coordinate effects.
- **C03:** Levels, endpoint-aligned residuals, first differences and second differences on exact common identities/stencils. Separate all-16 primary summaries from each pair-specific supplementary summary. Report D11 true/false/unestablished/row-status categories and exact denominators separately for endpoint, ordered stencil, local context, and numerical agreement. Numerical agreement never establishes identical local context.
- Quantitative summaries use all applicable scheduled origins and accepted production aggregate values. Overlapping origins/windows are dependent; no p-values, confidence intervals, significance, composite score, ranking, preferred window/transformation, prediction, market inference, or investment recommendation.

Every finding will be labeled **consistent with analytical expectation**, **consistent after accounting for support/source representation**, **not applicable under observed support**, or **unexpected and requiring investigation**. An unexpected result is not repaired by changing this frozen protocol or tolerance. A suspected production numerical defect blocks that affected analysis for architectural disposition; production code will not be changed.