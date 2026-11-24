# ADR-A1-003 — Walk-forward evaluation boundary

**Status:** Accepted as the A1 design; execution is deferred.

## Context

A forecast at origin `t` must be generated without future target values. Outcomes are needed later to evaluate it. Adjacent origins with multi-session horizons share outcomes and training history, so forecast errors are not independent.

## Decision

Specify a chronological walk-forward sequence: point-in-time selection, training-window application, train-only preprocessing/model selection, forecast generation for explicit target sessions, then outcome retrieval/evaluation, then advance. Keep model request/result contracts separate from observed outcomes and evaluation metrics. A future evaluation record identifies its forecast by A1 specification fingerprint, model/instrument, origin/cutoff, target, and horizon; it records target adjusted close and its actual UTC availability separately, with explicit status instead of ambiguous missing-value nulls. Aggregate by evaluation-window identity, instrument, model/version, and horizon, and compare only matched origin/target cohorts. Tune only with pre-origin training/validation data and keep final holdout outcomes unused. Retain no-signal, insufficient-history, invalid, and failed outcomes. Any later significance method must account for overlapping/dependent errors.

## Alternatives

- Randomly split rows or tune against final holdout: rejected because it leaks temporal information.
- Let model methods access observed future values for convenience: rejected because it weakens the boundary.
- Treat every origin/horizon error as independent: rejected because horizons overlap.

## Consequences

A1.0 provides versioned scheduling/window/evaluation specifications, not a runner, metric implementation, or significance test. Application will coordinate session mapping and later outcome access. Negative results remain first-class records.

## Deferred questions

Select an inference methodology only after data frequency, sample size, dependence structure, and research question are specified. Decide whether future experiment runs need nested validation and a separate untouched holdout artifact.
