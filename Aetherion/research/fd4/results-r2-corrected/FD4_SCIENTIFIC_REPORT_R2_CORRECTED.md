# Aetherion FD4 — Mixed and Irregular Signal Analysis R2 Final-Review Corrections

**Status:** Corrected evidence candidate for architectural review; not FD4 acceptance.
**Frozen correction definitions:** `6d9d2b9b61b2418fbf3607b5c7a0ab4c048ffd4a` (blob `c5c79954667560cebd3fdef401db205e681b1cef`).
**Preserved primary package:** `aetherion.a2.fd4.mixed-irregular-signal-analysis.v1:a3d8d5cb622612c831e856e5a2ffad3abb558143abaf0fed1d8cb07ac4343d6c`; manifest SHA-256 `885d2a82c8fac226ce6a5d189a4926eed3417a0db943dbf9541d4b1c367ab76c`.
**Inventory:** 168 configurations; 1079 existing TensorSpace evaluations; 1079 independently reconciled spectral rows.

## Spectral reference audit

Every recorded spectral row is independently checked against the weighted sample operands: direct real/imaginary coefficient, recorded coefficient error, window-derived coherent gain, raw and corrected one-sided amplitudes, frequency and resolution, FFT length/bin, DC/Nyquist classification, and raw spectral energy. The direct DFT is a research reference; no additional TensorSpace execution occurred. Original source tables remain byte-identical.

## Detection and availability

V1 `detected` values, assigned-bin amplitudes, local-peak definitions, unmatched-peak counts, and valley-resolution outcomes remain unchanged. V1 detection means only that an assigned positive-frequency bin has amplitude greater than zero; it is not evidence that a local spectral peak qualifies. The added refined records separately identify the assigned bin, qualifying local maximum, numerical resolution of target and combined coefficients, and multi-component resolution classification. Numerical availability uses `64·2⁻⁵²·N·max(1,Σ|z|)` on each corresponding weighted input. No detection outcome is an acceptance requirement.

## A01 smoothing: target preservation vs mixed-signal amplitude

V1 amplitude retention is the combined-signal coherent-gain-corrected assigned-bin amplitude divided by the original designated amplitude; it includes interference and is not target-only preservation. The separate target ratio uses the target component's verified complex coefficient at that same assigned bin. For off-bin controls, assigned-bin amplitude is distinct from the direct-frequency coefficient/amplitude at the exact physical frequency.
No original derived measurement was changed; target-only preservation, threshold-aware availability, and complex non-target contribution are additional fields. Every original source table is copied byte-for-byte.
- `identity`: target-component/original amplitude `1`; combined-signal/original amplitude `0.96615352`; assigned bin `8`, qualifying local peak `8`.
- `trailing_ma2`: target-component/original amplitude `0.92387953`; combined-signal/original amplitude `0.89160188`; assigned bin `8`, qualifying local peak `8`.
- `trailing_ma3`: target-component/original amplitude `0.80473785`; combined-signal/original amplitude `0.77229569`; assigned bin `8`, qualifying local peak `8`.
- `trailing_ma5`: target-component/original amplitude `0.48284271`; combined-signal/original amplitude `0.45441889`; assigned bin `8`, qualifying local peak `8`.

A cleaner spectrum is not necessarily a more faithful reconstruction: target attenuation, non-target complex interference, and peak shape are separate. Target-component assigned-bin amplitude is a finite-window measurement, not exact recovery of the underlying physical amplitude for off-bin or partial-cycle controls.

## Scope and verification

The preserved primary evidence remains 168 configurations, 1,079 historical TensorSpace evaluations, and eight charts. 1079/1079 spectral rows, all descriptive component records, and the complete local-peak inventories were independently reconciled. The corrected A01 chart separates transformed-target and combined-signal amplitude ratios; all unaffected charts and source tables remain byte-identical.

Evidence is limited to the frozen deterministic controls and selected accepted fixture windows. No new experiments, TensorSpace executions, forecasting, real-market analysis, reconstruction pipeline, method ranking, FD4 acceptance, or FD5 implementation are included.
