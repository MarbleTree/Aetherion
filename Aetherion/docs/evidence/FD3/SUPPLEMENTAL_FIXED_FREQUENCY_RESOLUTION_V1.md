# Aetherion FD3 — Supplemental Fixed-Frequency Resolution V1

- **Version:** 1
- **Status:** Frozen before execution of these four series.
- **Scope:** Supplemental to, and not a modification of, FD3 Expectations V1. Preserve all original 170 FD3 series, coefficients, artifacts, and tolerances.

## Experimental definition

For each observation length `N ∈ {32, 64, 128, 256}`, evaluate exactly one analytical series on local indices `n=0,...,N−1`:

`x[n] = cos(2πn/16) + cos(2π·5n/64)`

Use Identity preprocessing, a rectangular window, start coordinate zero, FFT length `L=N`, no padding, and the existing TensorSpace `SpectralEstimator`. The two fixed physical frequencies are `f1=1/16` and `f2=5/64` cycles per observation, with fixed separation `Δf=1/64`; do not rescale either frequency with N. The exact four unique keys are `F3-FIXED-N32`, `F3-FIXED-N64`, `F3-FIXED-N128`, and `F3-FIXED-N256`.

## Frozen measurements and interpretation

For each series record `N`, `L`, both frequencies, `Δf`, observation-based bin spacing `1/N`, `Δf/(1/N)` separation in observation bins, detected local-maximum frequencies and amplitudes nearest each expected component, peak separation, intervening valley amplitude and valley depth relative to the smaller selected peak, and descriptive resolution status.

Use the FD3 V1 operational criterion without alteration: both selected local maxima must lie within `1/N` of their expected frequencies and the intervening valley must satisfy `valleyAmplitude ≤ 10^(−3/20) × smallerPeakAmplitude`. Resolution is a descriptive result and is not an acceptance threshold. No outcome is presumed.

## Evidence and validation

Preserve raw TensorSpace complex coefficients and independently calculate direct-DFT coefficients, corrected one-sided amplitudes (rectangular weight sum `N`), spectral energy (denominator `L`), and the fixed component/peak measurements. Apply the original FD3 V1 binary64 tolerances without widening. Require exactly four series with the keys and parameters above, exact coefficient/bin inventories, finite values, and independently recomputed descriptive metrics. Publish this supplemental evidence separately from the original FD3 package and associate it with the corrected FD3 report. No other factors or experiment combinations are authorized by this supplement.
