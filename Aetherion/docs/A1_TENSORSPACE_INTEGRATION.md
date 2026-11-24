# A1 TensorSpace Integration Assessment

**Inspected dependency:** `TensorSpace.SignalProcessing` 1.0.0 public package, with `TensorSpace.Core` 1.0.0 and Math.NET Numerics 5.0.0 resolved transitively. Aetherion's package remains pinned and referenced only by `Aetherion.Analysis`. TensorSpace does not reference Aetherion.

**Status:** The APIs below are available public library contracts. A1.3 adds a narrow fixed-frequency fitting/evaluation adapter in `Aetherion.Analysis` and the financial forecast model in `Aetherion.Research`. The existing `TensorSpaceHarmonicSignalEvaluator` remains a separate evaluator adapter.

## Public API building blocks

### Input and numerical representation

`TensorSpace.Core.Data.SampledSeries` is immutable and contains `double` samples plus a `TimeAxis`; for `N` observations, the axis also contains `N` coordinates. Value count must equal axis count. Harmonic fitting and spectral analysis require uniform sampling with an explicit positive sample interval and unit. Default missing/infinite policies reject NaN/infinity; the algorithms do not silently impute them. Financial `decimal` adjusted closes therefore require an explicitly documented decimal-to-double conversion and tolerance policy before use.

### Preprocessing and candidate frequencies

`SignalPreprocessor` supplies mean removal and linear detrending. `SignalProcessingPipeline` composes optional preprocessing, a selected window, `SpectralEstimator`, and `SpectralPeakDetector`; `SignalProcessingPipelineOptions` exposes the preprocessing, window type/convention, and peak-detection options. For `N` input samples, the real-valued spectrum returns the one-sided `N / 2 + 1` bins through Nyquist; peak detection returns up to its configured candidate count. `PeakDetectionResult` also exposes the effective options and sampling/window metadata. Peak search bounds, minimum separation, maximum candidate count, inclusion of DC/Nyquist, and ranking metric are configurable. A successful peak-detection result may contain no peaks, which is an explicit no-candidate/no-signal condition rather than a prediction.

### Harmonic fitting

`HarmonicRegressor.Fit(SampledSeries, HarmonicFitOptions, NumericContext)` fits only the explicitly supplied frequencies in cycles/sample, strictly between zero and Nyquist (0.5). Options control linear trend and the ill-conditioning policy. It does not select frequencies. For `K` supplied frequencies, the fit returns `K` fitted harmonic components plus intercept and optional trend; reconstructed and residual series each have `N` values. `HarmonicFitResult` also exposes residual RMS/degrees of freedom and diagnostics including rank, condition estimate, solver, and warnings. `HarmonicFitResultExtensions.ToModelSnapshot` converts that fit to an immutable in-memory model snapshot.

### Evaluation and extrapolation

`HarmonicModelEvaluator.Evaluate` returns one value and `EvaluateMany` returns one value per requested sample index. They evaluate a fitted snapshot at sample indices. Extrapolation is rejected by default; `HarmonicEvaluationOptions.AllowExtrapolation` must explicitly enable coordinates outside the training interval. The A1.3 adapter sets this option only for its model evaluation path and evaluates each requested coordinate independently so one failed horizon does not discard other results. Extrapolation is a numerical evaluation of the fitted function, not evidence that the values forecast financial prices accurately.

## Precision, configuration, and execution behavior

TensorSpace's numerical input/output is `double`; its harmonic solver uses Math.NET Numerics Householder QR and singular-value-only SVD (resolved Math.NET version 5.0.0). Harmonic fit requires at least as many observations as model parameters: intercept, optional trend, and two coefficients per frequency. Rank-deficient, ill-conditioned, insufficient-sample, non-finite, resource-budget, time-budget, cancellation, and numerical failures have explicit `NumericResult<T>` error codes; warnings are retained in successful results.

`NumericContext` carries seed, relative/absolute tolerances, resource budget, missing/infinite policies, and a cancellation token. Operations are synchronous and poll cancellation/resource limits at implementation-defined checkpoints. Cancellation cannot be assumed to interrupt every underlying Math.NET factorization immediately. `NumericResult<T>` represents expected numerical failures explicitly; invalid API arguments may still throw. A1.3 configures `IllConditioningPolicy.Reject`, then applies its stricter maximum-condition-number check to successful fit diagnostics.

The harmonic and signal-processing descriptors expose algorithm and options/output schema versions. A1.3 records the TensorSpace algorithm/package/schema versions and fixed execution profile through model identity and forecast diagnostics, including frequency, trend policy, tolerances, conditioning policy, and fixed resource limits. A future persisted experiment specification/manifest remains out of scope.

## A1.3 implemented forecast path

Keep these distinct and independently validated:

1. The coordinator passes only eligible adjusted-close observations, the origin cutoff, calendar-derived target sessions, and a complete expected-session sequence. The harmonic model rejects any missing or mismatched session and does not impute.
2. The model converts positive decimal prices to finite `double` values and uses coordinates `0..N-1` with uniform interval one in the dimensionless `sample` unit. It performs no preprocessing or price transformation.
3. Version 1 uses one explicitly configured frequency (default `0.05` cycles per trading session); it does not search for or select candidates.
4. The Analysis adapter calls `HarmonicRegressor.Fit`, inspects the TensorSpace numerical result and diagnostics, snapshots the fit, and uses `HarmonicModelEvaluator` with extrapolation enabled for the explicit future coordinates.
5. Horizon `h` maps to `(N - 1) + h`; the coordinator-supplied target date remains authoritative.
6. Finite, positive model outputs are converted to `decimal` without display rounding. Out-of-range, underflowed, nonpositive, or non-finite outputs become explicit per-horizon numerical failures.
7. Model identity and forecast diagnostics retain implementation/configuration and fit details. Forecasts remain in-memory and separate from any later actual outcomes or evaluation metrics.

The forecast pipeline does not establish frequency suitability, financial predictive value, or source-level historical point-in-time truth. A successful numerical fit is not evidence of out-of-sample accuracy.

## Gaps and deferred TensorSpace work

Aetherion intentionally has no adapter for automatic spectral candidate selection in this milestone; TensorSpace does not provide an application-specific adjusted-price forecaster or a financial model-selection policy. Aetherion must not copy or substitute TensorSpace numerical algorithms. If a future experiment demonstrates a missing reusable numerical capability, propose and version it as a separate TensorSpace milestone, then consume its public package contract from Analysis. No TensorSpace public contract was changed for A1.3.
