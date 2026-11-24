# A1 Baseline Model Specifications

**Status:** Implemented in A1.1 as deterministic `IForecastModel` implementations. Walk-forward execution and evaluation metrics remain unimplemented.

## Model identities and shared input rules

- Naive / random walk: `baseline.naive`, version `1.0` (`Aetherion.Research.Models.NaiveForecastModel`).
- Historical drift: `baseline.drift`, version `1.0` (`Aetherion.Research.Models.HistoricalDriftForecastModel`).

Both models require the canonical empty object configuration (`{}`); unsupported parameters are rejected instead of ignored. Both use only the immutable request's eligible adjusted-close observations and explicit target-session mappings, return one validated result per requested horizon, and honor cancellation by propagating cancellation rather than recording a failed forecast. Optional random seeds are ignored because the algorithms are deterministic. No rounding is applied to successful predictions.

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

The policy requires at least two adjusted-close observations (one return). The model does not infer trading-session continuity from calendar-day differences. Its request must include a `TrainingSessionSequence` containing the expected trading-session dates and calendar identifier/version. The caller must obtain this sequence from calendar-based validation; the model verifies that the supplied observations exactly match it. A mismatch is an `InvalidInput` result, not a one-session return across a gap. The Research layer deliberately does not reference the MarketData calendar implementation. The calendar identity/version and sequence must be included in the future A1 experiment identity.

Use checked decimal arithmetic throughout, including integer-horizon repeated multiplication; do not convert to `double` or use `Math.Pow`. Preserve the resulting decimal value without display rounding. Arithmetic overflow, an underflowed/nonpositive growth factor, or a nonpositive prediction is `NumericalFailure`, not a success with a default value. A return-estimation failure affects every horizon; a compounding failure affects only the horizon that overflows, and other horizons retain their independent result. Stable diagnostic codes identify each failure. Invalid/missing adjusted closes or inconsistent adjustment policy are rejected by the request contract. Fewer than two observations return one `InsufficientHistory` outcome per target with no prediction; missing/unverified session continuity returns per-target `InvalidInput`. No data-driven fallback or parameter tuning is applied.

The continuity contract records a caller-supplied calendar identifier/version and an ordered expected-session list covering the training observations. It validates date ordering and request-window bounds, while the drift model checks exact sequence equality. This is an explicit input attestation, not proof that the caller's calendar data is complete or historically correct; the A1.0 US calendar's documented historical limitations still apply.

## Determinism and limitations

The implementations use no clock, filesystem, network, process directory, random generator, dictionary iteration, or locale-dependent parsing/formatting. Identical request values and model versions produce the same decimal predictions/statuses. Tests cover repeated calls, seed independence, current-culture changes, execution order, and explicit target preservation.

The baselines establish transparent references only; no accuracy or practical value is claimed. They do not execute walk-forward experiments, calculate metrics, select models, persist artifacts, provide a new CLI command, or prove historical source availability. Drift continuity depends on the caller supplying a correct calendar-derived session sequence.

## Metric interpretation

Mean absolute error and root mean squared error compare predicted and observed adjusted-close prices. Directional accuracy compares the sign of the predicted change from the origin adjusted close with the sign of the observed change from that same origin value; the configured tie policy controls flat cases. Relative MAE versus naive is `MAE(model) / MAE(naive)` and is undefined or rejects evaluation when naive MAE is zero according to the explicit evaluation policy. A1.0 defines these policies but calculates no metric.
