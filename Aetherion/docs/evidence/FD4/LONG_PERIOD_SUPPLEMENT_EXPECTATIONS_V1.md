# Aetherion FD4 — Long-Period Detrending Supplement

- **Version:** 1.
- **Status:** Frozen before supplemental experimental execution.
- **Purpose:** Complete the bounded FD4 comparison of local linear detrending and causal smoothing for long-period partial-cycle components. This supplement does not edit or replace the accepted-before-execution FD4 V1 protocol or its 168-configuration package; it is a separate, explicitly linked evidence package.
- **Base protocol:** `Aetherion/docs/evidence/FD4/EXPECTATIONS_V1.md`, frozen at revision `d3b1e8bdb8b129a7ab55130b6a1af2efc5325506`, blob `eda30b1b5a426d77a849ddeb3d1eeef07892eb09`.
- **Scope:** Deterministic analytical controls only. No forecasting, market data, reconstruction pipeline, production change, or preprocessing superiority claim.

## Exact controls and configurations

Use the already frozen A09 and A09b signals, unchanged:

`x[n] = 0.020 n + cos(2π n / 96 + 0.30)`

with A09 at `N=64`, A09b at `N=128`, coordinates `0..N−1`, and the linear trend kept distinct from the partial-cycle periodic component P1. Use four configurations for each control, exactly:

1. `(identity, raw, rectangular)` — frozen V1 reference.
2. `(identity, ols_linear_detrended, rectangular)`.
3. `(trailing_ma5, ols_linear_detrended, rectangular)`.
4. `(identity, ols_linear_detrended, periodic_hann)`.

The supplement therefore adds eight primary configurations. It uses no alternative smoothing order, future observations, circular warm-up, interpolation, or extrapolation. For trailing MA-5, calculate values from the four analytic historical coordinates immediately preceding each analysis coordinate, then extract the matched N-observation window. Fit OLS only on the current smoothed N-observation window at centered coordinates `(N−1)/2`. Apply the identical linear treatment, weights, and N-point unnormalized TensorSpace forward transform to each component and the combined signal.

Retain all five component categories, including zero-valued level, irregular, and disturbance sequences; use exactly one periodic sequence `periodic_1`, plus `combined`. Each configuration therefore has six component-level evaluations: **48 supplemental TensorSpace evaluations** total. Use the V1 component formulas, periodic-window definitions, normalization, direct-DFT reference, nullable semantics, and frozen tolerances without modification. Do not change tolerances after observing results.

## Required measurements and interpretation

For each N, compare raw identity with OLS identity for the same physical partial-cycle frequency. Report the exact trend removed, OLS residual moments, periodic component amplitude retention/error, assigned FFT-bin frequency/error, wrapped phase-interference error, complex contamination, neighborhood energy, detected-peak separation/resolution semantics, and pre-/post-taper energy. Compare OLS identity with OLS MA-5 and OLS Hann to describe smoothing and taper interaction. Preserve the actual trend and partial-cycle components independently; do not describe the local fitted slope as the true underlying trend. No method is required to outperform another.

## Independent verification and artifacts

Execute actual TensorSpace forward estimation. Independently validate the exact eight-configuration/six-component inventory, causal historical support, local OLS parameters and projection moments, sample reconciliation, taper values, actual TensorSpace frequency/resolution, complex coefficients against direct DFT, component additivity, Parseval and energy cross terms, component amplitude/frequency/phase/contamination/peak measurements, and all numerical-validation statuses. Reject any digest-rebound incorrect fit, removed-component sample, historical support, spectral coefficient, or scientific measurement.

Create a separate deterministic evidence package `Aetherion/research/fd4/results-long-period-r1/` with the V1 table schemas, raw and decoded table digests, exact primary keys, finite-number and nullable-field checks, one chart `long_period_detrending.svg` with explicit table-source associations, a byte-identical report copy, and a manifest binding this supplement's frozen Git object, exact implementation Git-object provenance, the independently verified main FD4 V1 package identity/digest/report, accepted prerequisites, exact inventory, chart sources, and independently recomputed validation statuses. The supplement report is `Aetherion/docs/evidence/FD4/FD4_LONG_PERIOD_SUPPLEMENT_R1.md`. Keep the main FD4 V1 package unchanged by the supplemental result.
