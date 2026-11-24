# A1 Forecasting Architecture

**Status:** A1.0 contracts, A1.1 baselines, A1.2 in-memory walk-forward execution, A1.3 fixed-frequency harmonic forecasting, and A1.4 in-memory outcome evaluation are implemented. Persistence and A1 fingerprinting are not implemented.

## Responsibilities and dependencies

- **Domain** owns immutable financial data, instrument identity, market-data provenance, and `ForecastHorizon`. It has no dependency on providers, storage, hosts, or TensorSpace.
- **Analysis** owns numerical adapters. Its TensorSpace adapters evaluate existing harmonic snapshots and fit/evaluate the A1.3 fixed-frequency regression using public TensorSpace APIs. Analysis does not own financial forecasting policy. TensorSpace remains confined to Analysis.
- **Research** owns `IForecastModel`, the naive, historical-drift, and TensorSpace harmonic financial implementations, model requests/results, status/diagnostic contracts, training-window and walk-forward specifications, evaluation policy, immutable evaluation records, and metric calculations. It does not depend on CLI, persistence, or MarketData implementations.
- **Application** constructs point-in-time training inputs, maps origins and horizons through `ITradingCalendar`, coordinates sequential model execution, validates results, resolves outcomes from explicitly supplied snapshots, and assembles the complete evaluation ledger. It does not invoke models during evaluation or persist A1 results.
- **MarketData** owns trading-calendar and source contracts. Research does not take a dependency on its calendar implementation.
- **CLI** remains an executable host; A1.0 adds no command or forecasting logic to CLI.

The project-reference graph is unchanged: Domain has no project dependencies; MarketData -> Domain; Analysis -> Domain + TensorSpace.SignalProcessing; Research -> Domain + Analysis; Application -> Domain + Research + MarketData; CLI -> Application.

## Model boundary

`IForecastModel` exposes an immutable `ForecastModelRequest` and a `CancellationToken`, and returns a `ForecastModelResult`. The request contains the instrument, origin session, explicit UTC information cutoff, eligible training observations with effective availability times, explicit horizon-to-target-session mappings, canonical model configuration, optional seed, and an optional expected-session sequence. It contains no snapshot, future prices, outcomes, or outcome-availability timestamps.

The request validates that observations are ordered, belong to one instrument, use one known adjusted-price policy, are available by the cutoff, and end at the origin session. The initial cutoff policy is intentionally strict: the cutoff equals the origin adjusted-close observation's known availability timestamp. Each target session must be after the origin and is supplied by the Application workflow using the trading calendar; Research does not infer a market calendar from a date.

`ForecastModelIdentity` is the identity of the implementation actually executed, not a user-facing alias. It carries a model identifier/version and optional canonical implementation metadata. The caller must validate returned identity and all forecast targets against the request using `ForecastModelResult.ValidateFor`.

Each `ForecastHorizonResult` records horizon, target session, explicit status, optional positive predicted adjusted close, and immutable diagnostics. Success requires a positive prediction; every non-success status forbids a numeric prediction. Statuses distinguish success, insufficient history, no signal, invalid input, numerical failure, and model failure. Cancellation is represented by the execution task's cancellation, not a fabricated forecast value.

## A1.1 baseline implementations

`NaiveForecastModel` (`baseline.naive`, `1.0`) repeats the last eligible origin adjusted close for each explicit target. `HistoricalDriftForecastModel` (`baseline.drift`, `1.0`) estimates the arithmetic mean of consecutive one-session simple returns and compounds it by each integer trading-session horizon, using checked decimal arithmetic only. Both reject nonempty model configuration, ignore optional seeds, validate their results against the request, and propagate cancellation.

Drift requires a caller-supplied `TrainingSessionSequence` containing the expected trading-session dates and calendar identifier/version. The Application coordinator derives it using the configured calendar; Research does not depend on MarketData or infer session continuity from calendar-day differences. The sequence can include expected sessions absent from the observations, including a missing rolling-window prefix; request construction permits this representation and drift still returns per-target `InvalidInput` unless observations exactly match the sequence. Fewer than two observations yield per-target `InsufficientHistory`; overflow and nonpositive growth/predictions yield `NumericalFailure` with diagnostics. A compounding failure at one horizon does not discard other successful horizon results.

## Training and evaluation contracts

`TrainingWindowSpecification` is versioned and distinguishes expanding and rolling windows. Its minimum is an observation count; rolling maximum is explicitly a count of trading sessions. The Application training-window builder uses the earliest point-in-time eligible observation as the expanding start because the current specification has no separate training-history start. Missing sessions are rejected or retained without imputation according to policy.

`WalkForwardSpecification` versions the origin range/stride, horizons, cutoff policy, training window, and evaluation policy. The evaluation contract versions the target-session window, selected metric names, missing-outcome policy, directional-accuracy tie behavior, and zero-naive-error denominator behavior. A1.4 implements these metrics in Research and outcome lookup/coordination in Application.

### A1.4 evaluation records and metrics

`ForecastEvaluationCoordinator` accepts only a completed walk-forward result, an explicitly supplied outcome snapshot, and a non-default UTC evaluation-as-of timestamp. It never invokes a forecast model or changes predictions. By default, the outcome snapshot must match the forecast snapshot ID, instrument, adjustment policy, source, dataset ID/version, and adjustment metadata. A changed content fingerprint is allowed only with those compatibility checks and is recorded as a diagnostic; the supplied outcomes are used, but the coordinator cannot reconstruct historical revisions. The A0 snapshot fingerprint is used only for content comparison, never as an A1 experiment identity.

Each in-memory evaluation identity preserves instrument ID, actual model identity/version and implementation metadata, canonical model configuration, origin session/cutoff, target session, and trading-session horizon. It does not fabricate an A1 fingerprint. The walk-forward ledger now preserves the exact positive origin adjusted close used to forecast, so directional accuracy cannot silently substitute a revised origin value from the outcome snapshot.

MAE uses a compensated `double` mean of the original decimal absolute errors; exact zero is detected from those original errors, and an optional decimal view is emitted only when its decimal mean calculation is exact. RMSE converts absolute errors to finite `double` values and uses scaled sum-of-squares accumulation before square root. Non-finite/overflow cases are explicit failures, not successful NaN/infinity values. Directional accuracy compares prediction and outcome to the preserved origin price; all three configured tie policies are honored with an explicit numerator and denominator. Relative MAE is computed from the exact intersection of scoreable forecast cohorts for the model and actual `baseline.naive` forecasts. Empty cohorts remain undefined, never zero error. Missing-outcome and zero-naive-denominator policies can explicitly reject metric calculation/evaluation. Aggregates expose full forecast/outcome/scoreability coverage and matched-cohort counts.

Evaluation is descriptive only. Overlapping forecast horizons produce dependent errors; A1.4 computes no confidence intervals, significance tests, or statistical claims. Persisted forecast/evaluation artifacts and a distinct A1 experiment fingerprint remain future work; the A0 fingerprint is not reused as A1 identity.

## A1.2 implemented workflow

1. Validate trading-session origin endpoints and construct the complete chronological origin/target schedule before model invocation.
2. Resolve each origin cutoff from the exact effective availability timestamp of its adjusted-close observation.
3. Build eligible observations and the calendar-validated training sequence for each origin; no future row or target actual is supplied to a model.
4. Execute models sequentially in stable identity order with equivalent inputs and fixed per-model configuration/seed.
5. Validate every model result and retain all origin/model/horizon outcomes, including unavailable origins, rejected/insufficient windows, returned failures, and model exceptions.
6. Propagate cancellation and return only a complete in-memory, non-persisted ledger.

The walk-forward coordinator does not fit preprocessing, tune/select models, retrieve target outcomes, evaluate metrics, persist results, or compute an A1 fingerprint. The separate A1.4 evaluation coordinator performs outcome lookup only after forecast completion. Baselines continue to require `{}` configuration; the A1.3 harmonic configuration is explicitly parsed and validated without adding a general model registry.

## A1.3 fixed-frequency harmonic model

`TensorSpaceHarmonicForecastModel` (`tensorspace.harmonic`, `1.0`) consumes only request training observations, explicit target mappings, and a complete `TrainingSessionSequence`. It rejects missing or mismatched sessions, requires 60 observations by default, converts validated adjusted closes from `decimal` to finite `double`, and uses dimensionless sample coordinates with unit interval one. A fixed frequency of `0.05` cycles per trading session and linear trend are the default configuration; the complete version-1 JSON schema, conditioning limits, and tolerances are documented in [`A1_HARMONIC_FORECAST_MODEL.md`](A1_HARMONIC_FORECAST_MODEL.md).

The Analysis adapter calls TensorSpace `HarmonicRegressor.Fit`, inspects rank/conditioning diagnostics, creates a model snapshot, and evaluates future coordinates with extrapolation explicitly enabled. For `N` observations and horizon `h`, the coordinate is `(N - 1) + h`; the target date is still supplied by the coordinator. TensorSpace numerical errors, per-horizon evaluation failures, and invalid financial conversions remain explicit results. Cancellation propagates. The model requires no provider, persistence, network service, CLI command, or evaluation metric.

The walk-forward shared training minimum is independent of the model's own minimum of 60; an early harmonic `InsufficientHistory` outcome does not block the baselines. Naive and drift remain unchanged and continue to reject all nonempty configuration. The coordinator supplies equivalent point-in-time observations, origin/cutoff, expected-session evidence, and calendar-derived targets to all models. Future-price mutation, delayed-observation exclusion, holiday mapping, gap rejection, failure isolation, and deterministic execution are covered with synthetic integration tests.

A numerically successful fit does not establish financial predictive value. One fixed frequency may not capture market behavior, prices are nonstationary, fitted components may be unstable across windows, and extrapolation error may grow with horizon. The harmonic model performs no frequency selection or hyperparameter tuning; persistence and A1 fingerprinting remain unimplemented. Forecast evaluation is provided separately by A1.4.

Multi-session forecasts overlap across adjacent origins. Their errors are therefore dependent; future inference must account for that dependence. Hyperparameter selection must not use the final holdout outcomes.

## Out of scope

A1.4 adds no new forecasting algorithm, model selection/tuning, model registry/plugin framework, CLI command, market-data provider, persistence format, or database. No TensorSpace algorithm is copied or reimplemented, and no TensorSpace public contract is changed.
