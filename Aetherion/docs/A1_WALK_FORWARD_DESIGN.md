# A1 Walk-Forward Evaluation Design

**Status:** Planned design. A1.0 implements versioned specifications/model contracts and A1.1 implements the two deterministic baselines; no walk-forward procedure is executed yet.

## Per-origin sequence

1. Choose the next forecast origin from the configured range and session stride using the configured trading calendar.
2. Resolve the origin adjusted-close observation's actual historical availability timestamp. The initial policy sets the UTC cutoff to that timestamp, inclusive. A session date, retrieval time, snapshot creation time, or fabricated end-of-day time is not evidence of availability.
3. Select only adjusted-price observations whose effective source availability is known and no later than the cutoff. Bar-level provenance takes precedence over snapshot-level provenance, consistent with the A0 snapshot contract. Unknown availability cannot support a leakage-free claim and must not be inferred.
4. Apply the training-window specification. Expanding means all eligible history since the configured start; rolling means the configured maximum number of trading sessions ending at the origin. Minimum history counts actual observations. Missing sessions are rejected or retained as gaps according to the explicit policy; never forward-fill or interpolate. The A1.1 drift baseline additionally requires a caller-supplied expected trading-session sequence, derived from calendar validation and covering the exact training window; the model rejects a sequence/observation mismatch without inferring weekends or holidays.
5. Fit any normalization, feature transformation, or preprocessing using this training window only. Frequency selection, model selection, and tuning must use only training/validation data available before this origin.
6. Map each requested trading-session horizon to a target session using `ITradingCalendar` in the Application workflow. Pass those explicit mappings to the model. The model receives no future observations, actual values, or outcome-availability timestamps.
7. Execute each model under the same request policy and preserve each horizon's success, insufficient-history, no-signal, invalid-input, numerical-failure, or model-failure outcome and diagnostics. Do not silently drop failed origins.
8. Only after predictions are produced, retrieve the observed adjusted close for each target together with its actual availability timestamp. Keep outcomes separate from predictions. Missing or not-yet-available outcomes follow the versioned evaluation policy and remain visible as unscored/missing rather than disappearing.
9. Evaluate completed forecasts, group by the versioned evaluation window and compatible instrument/model/horizon/origin cohorts, then advance to the next origin.

## Fair comparison and holdout

Baseline and TensorSpace-backed models must use identical instruments, eligible snapshots/revisions, origins/cutoffs, training-window policy, horizons, target sessions, outcome availability, and evaluation window. Report any exclusions symmetrically and explicitly. Hyperparameter selection uses historical training/validation periods only; final holdout outcomes are never used to tune or select a model.

The initial cutoff policy is `OriginAdjustedCloseAvailableAtUtc`: the cutoff is exactly the known availability time of the origin adjusted-close observation. The A1.0 request requires this explicit UTC timestamp and validates that all supplied observations are available by it and that the origin observation is included. If a data source does not establish historical adjusted-close/revision availability, the experiment must state that limitation and cannot claim fully point-in-time evaluation.

## Overlapping horizons and inference

A one-, two-, three-, or five-session forecast from one origin can overlap with forecasts issued at subsequent origins. The resulting errors share outcomes and/or training data and are not independent samples. Any future confidence interval or significance method must model the dependence (for example, through an explicitly justified block/resampling or time-series method); a naive independent-error test is not acceptable. A1.0 specifies no significance test and makes no significance claim.

## Cancellation and failures

`IForecastModel.ForecastAsync` accepts a cancellation token. The future coordinator must distinguish cancellation of a run from model-reported per-horizon failures, retain completed negative results, and surface unexpected exceptions rather than converting them into successful default-valued forecasts. There is no walk-forward runner in A1.0.
