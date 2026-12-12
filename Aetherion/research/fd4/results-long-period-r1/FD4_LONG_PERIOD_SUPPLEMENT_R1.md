# Aetherion FD4 — Long-Period Detrending Supplement R1

**Status:** Bounded supplemental candidate for architectural review; not FD4 acceptance.
**Frozen supplement expectations:** `4208ae86e9367d3649a7dd28fe1f570492f0fb33` (blob `88b8c286af4e85383f77ce8ca46e4d2830ca9405`).
**Base FD4 V1 package:** `aetherion.a2.fd4.mixed-irregular-signal-analysis.v1:a3d8d5cb622612c831e856e5a2ffad3abb558143abaf0fed1d8cb07ac4343d6c`; manifest SHA-256 `885d2a82c8fac226ce6a5d189a4926eed3417a0db943dbf9541d4b1c367ab76c`.
**Configurations:** 8; component-level and TensorSpace forward evaluations: 48; mandatory checks: 9852/9852.

## Measured partial-cycle outcomes

### A09
- `identity/raw/rectangular`: amplitude retention `0.55272148`, assigned-bin frequency error `0.0052083333`, wrapped phase-interference error `0.42468701`, complex contamination `0.48427941`, OLS trend slope `unfitted`, resolution `not_applicable`.
- `identity/ols_linear_detrended/rectangular`: amplitude retention `0.48338592`, assigned-bin frequency error `0.0052083333`, wrapped phase-interference error `0`, complex contamination `5.7419082e-17`, OLS trend slope `0.02`, resolution `not_applicable`.
- `trailing_ma5/ols_linear_detrended/rectangular`: amplitude retention `0.42273482`, assigned-bin frequency error `0.0052083333`, wrapped phase-interference error `0`, complex contamination `1.6414295e-16`, OLS trend slope `0.02`, resolution `not_applicable`.
- `identity/ols_linear_detrended/periodic_hann`: amplitude retention `0.46093723`, assigned-bin frequency error `0.0052083333`, wrapped phase-interference error `0`, complex contamination `6.0215521e-17`, OLS trend slope `0.02`, resolution `not_applicable`.
### A09b
- `identity/raw/rectangular`: amplitude retention `1.5196074`, assigned-bin frequency error `-0.0026041667`, wrapped phase-interference error `0.17787864`, complex contamination `1.1220495`, OLS trend slope `unfitted`, resolution `not_applicable`.
- `identity/ols_linear_detrended/rectangular`: amplitude retention `0.60564834`, assigned-bin frequency error `-0.0026041667`, wrapped phase-interference error `0`, complex contamination `0`, OLS trend slope `0.02`, resolution `not_applicable`.
- `trailing_ma5/ols_linear_detrended/rectangular`: amplitude retention `0.63826247`, assigned-bin frequency error `-0.0026041667`, wrapped phase-interference error `0`, complex contamination `0`, OLS trend slope `0.02`, resolution `not_applicable`.
- `identity/ols_linear_detrended/periodic_hann`: amplitude retention `0.87392866`, assigned-bin frequency error `-0.0026041667`, wrapped phase-interference error `0`, complex contamination `6.3519087e-17`, OLS trend slope `0.02`, resolution `not_applicable`.

Outcomes describe only these finite analytic windows. The local OLS fit is not asserted to be the true underlying trend; the partial-cycle cosine remains a distinct known component. No preprocessing method is required to outperform another.

## Chart

- `long_period_detrending.svg` — sources: component_metrics.csv.gz, fit_metrics.csv.gz.

## Numerical validation and limitations

The exact eight-configuration/six-component inventory, causal MA-5 support, local OLS fit parameters and moments, sample reconciliation, actual TensorSpace coordinates/coefficients, independent direct-DFT coefficients, additivity, Parseval and energy cross terms, component measurements, and every mandatory validation status are independently recomputed. The base FD4 V1 package remains a separate preserved artifact. This supplement does not authorize forecasting, extrapolation, market/investment conclusions, FD5 implementation, or FD4 acceptance.
