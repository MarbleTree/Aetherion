# Aetherion FD5.2 — Frequency Component Selection R1

**Status:** FD5.2 R1 review candidate. The selector protocol is frozen in `Aetherion/docs/FD5_2_FROZEN_PROTOCOL.md`. All outputs are research-only and use accepted FD5.1 TensorSpace-derived spectra; no forward FFT was executed for this campaign.

## Scope and method

The campaign reused seven accepted full signed spectra on native support with Identity, D=0 and rectangular preprocessing. The exact FD5.0 G5 inventory contains 35 configurations: CS1 top-K amplitudes, CS2 the closed low-frequency band, CS3 minimum cumulative eligible-energy prefixes, and CS4 fixture-declared exact-bin components. Each selector result has separate RM1→RT1 and RM2→RT2 outputs, plus an explicit RT4 comparison to P. No smoothing, detrending, alternative taper, harmonic refit, market data or forecast was used.

## Inventory

- 35 new configurations and selector results; seven reused source spectrum references; zero fresh TensorSpace FFT evaluations.
- 70 reconstruction outputs (35 RM1→RT1, 35 RM2→RT2); 70 RT4 records, all available on exact Identity support.
- 296 signed source coefficient rows, 723 candidate-group decision rows, 2,752 reconstruction samples, 420 metric rows, eight CS4 component-coverage rows and 1,445 mandatory numeric checks.

## Selector results

| Selector | Fixture | Requested | Selected | Status | Eligible-energy retention | Total-spectrum energy retention |
|---|---|---:|---:|---|---:|---:|
| CS1-K1 | C03 | K=1 | 1 | available | 1 | 0.9999999999999998 |
| CS1-K1 | C07 | K=1 | 1 | available | 0.8767123287671271 | 0.000799270665517718 |
| CS1-K1 | C08 | K=1 | 1 | available | 0.14285714285714285 | 0.125 |
| CS1-K1 | C09 | K=1 | 1 | available | 0.4794614805595213 | 0.47758858415108574 |
| CS1-K1 | A01 | K=1 | 1 | available | 0.7286049231545159 | 0.039160680700432625 |
| CS1-K1 | A09 | K=1 | 1 | available | 0.9772797741416154 | 0.5674783699440594 |
| CS1-K2 | C03 | K=2 | 1 | insufficient_components | 1 | 0.9999999999999998 |
| CS1-K2 | C07 | K=2 | 2 | available | 1 | 0.0009116681028561432 |
| CS1-K2 | C08 | K=2 | 2 | available | 0.2857142857142857 | 0.25 |
| CS1-K2 | C09 | K=2 | 2 | available | 0.8095981282730469 | 0.8064356355844804 |
| CS1-K2 | A01 | K=2 | 2 | available | 0.9543190875742429 | 0.05129224890908081 |
| CS1-K2 | A09 | K=2 | 2 | available | 0.995168643175935 | 0.5778659237524405 |
| CS2-DCEX-0-2OVER-N | C03 | 0<f<=2/N | 0 | no_eligible_components | \N | 0 |
| CS2-DCEX-0-2OVER-N | C07 | 0<f<=2/N | 1 | available | 1 | 0.000799270665517718 |
| CS2-DCEX-0-2OVER-N | C08 | 0<f<=2/N | 2 | available | 1 | 0.25 |
| CS2-DCEX-0-2OVER-N | C09 | 0<f<=2/N | 2 | available | 1 | 0.34796420416012364 |
| CS2-DCEX-0-2OVER-N | A01 | 0<f<=2/N | 2 | available | 1 | 0.0002544109121626008 |
| CS2-DCEX-0-2OVER-N | A09 | 0<f<=2/N | 2 | available | 1 | 0.5778659237524405 |
| CS3-Q90 | C03 | q=0.90 | 1 | available | 1 | 0.9999999999999998 |
| CS3-Q90 | C07 | q=0.90 | 2 | available | 1 | 0.0009116681028561432 |
| CS3-Q90 | C08 | q=0.90 | 7 | available | 1 | 0.875 |
| CS3-Q90 | C09 | q=0.90 | 4 | available | 0.9070583955253081 | 0.9035151986677875 |
| CS3-Q90 | A01 | q=0.90 | 2 | available | 0.9543190875742429 | 0.05129224890908081 |
| CS3-Q90 | A09 | q=0.90 | 1 | available | 0.9772797741416154 | 0.5674783699440594 |
| CS3-Q99 | C03 | q=0.99 | 1 | available | 1 | 0.9999999999999998 |
| CS3-Q99 | C07 | q=0.99 | 2 | available | 1 | 0.0009116681028561432 |
| CS3-Q99 | C08 | q=0.99 | 7 | available | 1 | 0.875 |
| CS3-Q99 | C09 | q=0.99 | 13 | available | 0.9919377292578552 | 0.9880629725029418 |
| CS3-Q99 | A01 | q=0.99 | 5 | available | 0.990549048931234 | 0.05323951814018544 |
| CS3-Q99 | A09 | q=0.99 | 2 | available | 0.995168643175935 | 0.5778659237524405 |
| CS4-KNOWN | C03 | fixture-declared-known | 1 | complete | 1 | 0.9999999999999998 |
| CS4-KNOWN | C07 | fixture-declared-known | 2 | complete | 1 | 0.0009116681028561432 |
| CS4-KNOWN | A04a | fixture-declared-known | 1 | partial | 1 | 0.2148002985403003 |
| CS4-KNOWN | A01 | fixture-declared-known | 1 | partial | 1 | 0.039160680700432625 |
| CS4-KNOWN | C09 | fixture-declared-known | 0 | unavailable | \N | 0 |

## Descriptive reconstruction metrics

The summaries below average RT-target MAE/RMSE over each selector's reconstruction outputs and report the largest per-output MaxAbsError. Each selector output has six underlying metric records (RT target and RT4/P); target and RT4 values are identical here because accepted P, R and W are identical under Identity/rectangular preprocessing. These metrics describe this finite fixture set and are not selector rankings.

| Selector | Outputs | Mean MAE | Mean RMSE | Largest MaxAbsError |
|---|---:|---:|---:|---:|
| CS1 | 24 | 17.470331566381912 | 17.50436370108151 | 101.50000000000003 |
| CS2 | 12 | 17.707280668076084 | 17.781103427637095 | 101.50000000000003 |
| CS3 | 24 | 17.421992044873026 | 17.434834349733258 | 100.00000000000009 |
| CS4 | 10 | 21.067412486393817 | 21.11047183806762 | 100.00000000000009 |

## Reconstruction error and known-component coverage

MAE, RMSE and maximum absolute error are computed over exact full support against each RT target and separately against original P for RT4. These descriptive reconstruction errors are not a universal selector score. CS4 reports analytical component coverage independently: C03/C07 complete, A01/A04a partial, and C09 unavailable. The empty C09 selected spectrum is a valid zero-valued mathematical reconstruction; its unavailable component coverage is not converted into a successful scientific coverage claim.

Exact-bin frequencies are selected only by rational equality to k/N. Off-bin A01/A04a/C09 components are not snapped, interpolated, or fit; coefficient amplitude/phase diagnostics are unavailable for those requests. At exact bins, amplitude and origin-referenced phase are coefficient diagnostics and may include finite-window interference from other components.

## Boundary behavior and limitations

CS1 and CS3 exclude DC and Nyquist; CS2 uses 0<f≤2/N with an inclusive upper boundary while also excluding DC/Nyquist. Energy denominators therefore distinguish eligible interior energy from total spectrum energy, which retains endpoint energy. C03 CS1-K2 was insufficient and C03 CS2 had no eligible component; no CS3 configuration had zero eligible energy (zero-denominator behavior is covered by deterministic unit controls). CS4 had complete, partial and unavailable outcomes. These are finite synthetic-control outcomes only and do not establish forecasting performance, market behavior, or a universally superior selector.

## Numerical correctness

All 1445 frozen mandatory numeric checks passed. Full signed source spectra were independently checked against the accepted FD5.1 artifact and direct DFT reference; selection decisions, selected coefficient preservation, omitted-bin zeroing, inverse results, imaginary residuals, Parseval and omitted-energy reconciliation were independently recomputed. Rectangular RM1/RM2 outputs were bit-identical. All metrics and availability records were recomputed on the frozen support.

No selected-component result is interpreted as a general signal-quality, forecasting, extrapolation or investment claim. No protocol deviation or fresh TensorSpace FFT evaluation was permitted. The evidence manifest and review-anchor digest are reported separately to avoid hash cycles.
