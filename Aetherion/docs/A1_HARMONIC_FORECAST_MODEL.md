# A1.3 TensorSpace Harmonic Forecast Model

**Status:** Implemented as a deterministic, fixed-frequency model and executed through the existing A1.2 walk-forward coordinator. A successful numerical fit does not establish financial predictive value.

## Identity and configuration

- Model identifier/version: `tensorspace.harmonic` / `1.0`.
- Numerical dependency: `TensorSpace.SignalProcessing` 1.0.0, referenced only by `Aetherion.Analysis`.
- TensorSpace harmonic algorithm: `tensorspace.signal-processing.fixed-frequency-harmonic-fit`, version 1.0.0; options/output schema versions come from the public algorithm descriptor.
- Version 1 accepts one complete, explicitly supplied configuration object. Defaults are:

```json
{
  "absoluteTolerance": 1e-10,
  "frequencyCyclesPerSession": 0.05,
  "includeLinearTrend": true,
  "maximumConditionNumber": 10000000,
  "minimumObservations": 60,
  "relativeTolerance": 1e-8,
  "schemaVersion": 1
}
```

Property names and JSON types are strict. Unknown, duplicate, missing, non-finite, or out-of-range values are rejected. The frequency must be finite and strictly between 0 and 0.5 cycles per trading session. Minimum observations must be at least the fitted parameter count and no greater than the fixed adapter limit. Baseline models continue to accept only `{}`. `WalkForwardRequest` validates this one model's schema explicitly; no general registry was introduced.

The default frequency is one cycle per 20 trading sessions. It is an initial research configuration, not an empirically validated financial hyperparameter.

## Model and sample construction

The model fits one fixed-frequency harmonic component, with optional linear trend, to adjusted-close levels. TensorSpace owns the regression and evaluation mathematics. The adapter supplies the selected frequency and trend option to `HarmonicRegressor.Fit`; TensorSpace's centered basis/coefficient convention and fitted snapshot are used directly rather than reproducing the solver.

Only `ForecastModelRequest.TrainingObservations` supply prices. The request's `TrainingSessionSequence` must match every observation exactly, in order. Missing, extra, or mismatched sessions produce `InvalidInput`; no interpolation, imputation, or use of calendar-day gaps is allowed. The coordinator's point-in-time cutoff and target mapping remain authoritative. No market-data snapshot, future target price, external provider, evaluation outcome, or current time is read by the model.

For `N` observations, the adapter constructs a uniformly sampled `SampledSeries` with sample coordinates `0..N-1`, interval one, and the dimensionless unit `sample`. For horizon `h`, evaluation uses coordinate `(N - 1) + h`. The model does not calculate the target date.

The current model fits direct adjusted-close price levels. It does not remove a mean, normalize, use log prices, or fit returns. A near-zero harmonic amplitude is not classified as `NoSignal`; a valid numerical fit remains a valid forecast even if the fitted harmonic component is small.

## TensorSpace fitting and extrapolation

`TensorSpaceHarmonicRegressionAdapter` is the narrow Analysis boundary. It:

1. Creates a `SampledSeries` and `TimeAxis` using the `sample` unit.
2. Calls `HarmonicRegressor.Fit` with a single frequency, the configured trend option, TensorSpace `IllConditioningPolicy.Reject`, and a `NumericContext` carrying tolerances, fixed budgets, and cancellation.
3. Inspects `NumericResult<HarmonicFitResult>`, preserves warnings and fit diagnostics, applies the configured maximum condition-number threshold, and converts successful fits with `HarmonicFitResult.ToModelSnapshot()`.
4. Calls `HarmonicModelEvaluator.EvaluateMany` with `HarmonicEvaluationOptions(allowExtrapolation: true)`. Each requested coordinate is evaluated independently so a single horizon failure does not invalidate other horizons.

The adapter explicitly enables extrapolation only on its intended forecast evaluation path. TensorSpace's default remains to reject extrapolation. Training fit failures result in a failure for every requested horizon; evaluation or financial conversion failures remain per horizon.

## Numeric precision, conditioning, and resource limits

Adjusted closes are validated as positive `decimal` values before conversion. `decimal.ToDouble` is used with invariant, locale-independent behavior; input prices are not rounded to display precision. Conversion is rejected if the result is non-finite or not positive. Decimal-to-double conversion loses precision because TensorSpace uses IEEE-754 `double`; identical runtime/package inputs are expected to be repeatable, not bitwise portable across all runtimes or numerical-library versions.

Forecast outputs must be finite and positive before conversion. The model uses checked `double`-to-`decimal` conversion, does not round to cents or clamp values, and rejects overflow or a positive value that converts to zero. The CLR conversion can round to the precision representable by `decimal`; this is distinct from display rounding. Tests cover a very small positive value, fractional precision beyond cents, a large representable value, underflow, overflow, and nonpositive outputs.

Version-1 numerical policy:

- Relative tolerance: `1e-8`; absolute tolerance: `1e-10`.
- TensorSpace ill-conditioning policy: `Reject`.
- Aetherion maximum accepted condition number: `10,000,000`.
- Maximum 100,000 training observations and 256 evaluation coordinates.
- NumericContext budget: 6,000,000 iterations and 256 MB; no wall-clock limit.
- No frequency scan, repeated fit loop, or unbounded search.

Rank deficiency, unusable conditioning, exceeded condition threshold, invalid numerical output, and resource-limit outcomes are explicit failures. Cancellation is checked during input conversion and around fitting/evaluation and is passed through `NumericContext`; it propagates as cancellation, not as `ModelFailure`. As TensorSpace operations are synchronous, cancellation cannot be assumed to interrupt every underlying factorization immediately.

## Statuses, diagnostics, and reproducibility

The model uses existing `ForecastStatus` values:

| Condition | Result |
|---|---|
| Complete, valid positive prediction | `Success` with a decimal prediction |
| Fewer than the configured minimum observations | `InsufficientHistory` for each horizon |
| Missing/mismatched sequence or invalid input price | `InvalidInput` for each horizon |
| TensorSpace fit failure, ill-conditioning, resource limit, invalid output, or conversion failure | `NumericalFailure` |
| One evaluation fails while others succeed | `NumericalFailure` only for the affected horizon |
| Cancellation | Propagated `OperationCanceledException` |
| Unexpected implementation exception | Retained by the existing coordinator as `ModelFailure` |

Diagnostic codes use the `tensorspace.harmonic.*` prefix. TensorSpace warning codes/messages are retained with a stable Aetherion warning prefix. Fit diagnostics include the TensorSpace algorithm/package versions, sample count, parameter count, numerical rank, condition estimate, tolerance, solver, and sample interval. The execution profile records canonical configuration, sample count, frequency, trend policy, conditioning choice, extrapolation policy, and fixed resource limits. No volatile clock value or random selection is embedded in identity.

Equivalent input/configuration executions are tested for equal predictions, statuses, and stable diagnostics in the supported runtime and package configuration. This is not a universal bitwise-reproducibility guarantee across different floating-point platforms or dependency versions.

## Walk-forward integration and evidence

The model is registered only as a `WalkForwardModelDefinition` and runs through the existing coordinator. Naive, drift, and harmonic models receive the same point-in-time eligible training observations, origin, information cutoff, expected-session evidence, target sessions, and horizons. The coordinator's shared training-window minimum remains independent from the harmonic model's default 60-observation fit minimum; an insufficient harmonic outcome does not prevent baseline execution.

Synthetic tests verify:

- Fixed-frequency harmonic recovery at multiple future indices and recovery with a linear trend, using combined tolerance `absolute error <= 1e-7 + 1e-10 * abs(expected)`.
- Constant-series predictions remain positive and approximately constant.
- Default TensorSpace evaluation rejects extrapolation while the adapter's configured path evaluates it successfully.
- Rank-deficient/ill-conditioned fitting and invalid frequencies fail explicitly.
- One-horizon failures preserve valid predictions at other horizons.
- Model cancellation, deterministic reruns, exact session continuity, decimal conversion boundaries, and unsupported configuration rejection.
- All three models execute through the same coordinator, map Friday/MLK-weekend targets to the same calendar sessions, share cutoff/training inputs, exclude delayed history, preserve gap failures, remain unchanged under future-price mutation, and continue when harmonic history is insufficient or harmonic fitting fails.

All market data in these tests is synthetic; no provider or live service is used. No accuracy metric is calculated.

## Known limitations

- One fixed frequency may not capture market behavior; the initial implementation does not select frequencies from data or optimize hyperparameters.
- Market prices are nonstationary, and fitted harmonic components can be unstable across training windows.
- Extrapolation error may increase with horizon. An accurate in-sample fit does not imply out-of-sample accuracy or financial value.
- The model requires contiguous trading-session observations and rejects gaps rather than imputing them.
- Historical point-in-time correctness remains constrained by source provenance, revision history, and corporate-action availability; timestamps alone do not prove historical knowledge.
- Decimal-to-double conversion introduces finite precision limitations; double-to-decimal conversion is bounded by decimal representation.
- No frequency tuning, training-window optimization, metrics, trading signals, persisted artifacts, A1 fingerprint, CLI command, or TensorSpace modification is part of A1.3.
