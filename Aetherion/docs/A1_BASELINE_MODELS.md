# A1 Baseline Model Specifications

**Status:** Planned specifications only. Neither baseline is calculated in A1.0.

Both baselines use the same point-in-time adjusted-close training observations, origin cutoff, forecast origins, target sessions, horizons, and evaluation outcomes as any TensorSpace-backed model. They are deterministic and require no provider or network service.

## Naive / random walk

Let `P(t)` be the last eligible adjusted close at the forecast origin. For each requested trading-session horizon `h`:

```text
P_hat(t+h) = P(t)
```

The origin close must be known available at the explicit cutoff. A missing adjusted close, unknown adjustment policy, or unavailable origin observation is invalid input; never substitute raw close or silently use an earlier session as though it were the origin.

## Historical drift

Use positive adjusted-close values from a complete, contiguous training window. For `n >= 2` observations, calculate each one-session simple return using decimal arithmetic:

```text
r_i = P_i / P_(i-1) - 1
mu = (sum of the n-1 one-session returns) / (n-1)
P_hat(t+h) = P(t) * (1 + mu)^h
```

The policy requires at least two adjusted-close observations (one return). The initial implementation must reject a window containing missing trading sessions; it must not treat a multi-session gap as a one-session return or fill it. The A1 training-window policy may support gaps for other future models, but the drift baseline's contiguous-history requirement must be explicit in its model configuration/specification.

Use decimal arithmetic and preserve the resulting decimal value without display rounding. Arithmetic overflow or a nonpositive/non-finite result is a numerical failure, not a success with a default value. Invalid/missing adjusted closes or inconsistent adjustment policy are invalid input. If the required contiguous history is unavailable, return `InsufficientHistory`. No data-driven fallback or parameter tuning is applied.

## Metric interpretation

Mean absolute error and root mean squared error compare predicted and observed adjusted-close prices. Directional accuracy compares the sign of the predicted change from the origin adjusted close with the sign of the observed change from that same origin value; the configured tie policy controls flat cases. Relative MAE versus naive is `MAE(model) / MAE(naive)` and is undefined or rejects evaluation when naive MAE is zero according to the explicit evaluation policy. A1.0 defines these policies but calculates no metric.
