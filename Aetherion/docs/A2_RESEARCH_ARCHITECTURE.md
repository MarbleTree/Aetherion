# Aetherion A2 Research Architecture

**Status: A2.0 design proposal, pending review.** This document proposes no implemented contracts or code changes.

## Architectural boundary

A2 extends the existing Aetherion offline research flow; it does not create a second forecasting or persistence architecture.

```text
Authorized local source
  -> A1.7.1 importer + immutable verified import
  -> A1.7.2 adapter, calendar, and declared strict/retrospective admission
  -> Application builds origin/window inputs
  -> existing Research models and Analysis/TensorSpace public APIs
  -> existing A1.4 evaluation on held-out outcomes
  -> A1.7.2 forecast/evaluation ledgers and reports
  -> optional A2 study-level comparison/description referencing immutable A1 runs
```

- **Domain** continues to own instrument, bar, calendar-independent financial values, and provenance contracts. It gains no TensorSpace, provider, storage, or host dependency.
- **MarketData** remains responsible for importer contracts, quality checks, calendars, and source provenance. It does not repair or impute observations.
- **Research** continues to own the current forecast-model, training-window, evaluation, and metric contracts. Existing models remain unchanged in A2.1.
- **Analysis** is the only Aetherion project that calls TensorSpace. It may adapt public signal-processing contracts for a later descriptive study; it does not turn a spectrum into financial policy or select a forecast model.
- **Application** coordinates verified imports, predeclared windows/origins, existing model execution, and A1.4 evaluation. Any future A2 report builder consumes verified A1 run artifacts; it does not bypass the A1.7.2 artifact reader.
- **CLI** remains an offline host. No provider, network retrieval, desktop UI, or database is proposed in A2.0.

TensorSpace remains general-purpose: numerical algorithms only, no finance, market calendars, source provenance, trading decisions, or Aetherion dependency. Aetherion consumes its published package contracts and does not copy or substitute numerical algorithms.

## Proposed modular analysis boundary

The product requirement is not a single mandatory pipeline. Aetherion must configure observation preparation/mapping, optional smoothing, optional descriptive/spectral analysis, optional curve fitting, optional forecasting/extrapolation, interpretation, historical evaluation, and visualization/artifacts independently. Descriptive-only and no-fit/no-forecast runs are valid. A small explicit capability catalog and compatibility check is preferred over dynamic plugin discovery. Profiles carry stage IDs/versions, configuration schema/parameters, signal domain/units, coordinate map, warm-up, causality/endpoint/extrapolation policy, compatibility, diagnostics, and reproducibility identity.

The short-term numerical input is a contiguous eligible-observation array on `t=0..N-1`, with immutable parallel mapping to original dates/source identity/calendar/availability/provenance. Calendar dates and missing expected sessions remain separate metadata; calendar schedules continue to define forecast target dates and exact outcome joins. A genuine missing session is not synthesized. This proposal applies to a separately versioned A2 analysis path only: A1.7.2 training windows, harmonic v1.0 complete-session continuity and scheduled-session forecast target semantics are unchanged. Existing A1 v1 models must not be silently fed a new signal domain.

Initial transformation hypotheses are E01 raw adjusted close, E02 trailing SMA-2, E03 SMA-3 and E04 SMA-5. A causal trailing value is right-edge aligned and has `k-1` unavailable warm-up values; preserve raw values and residuals. Use only origin-eligible values. Any warm-up observations preceding a nominal fit window are separately counted, fingerprinted and fixed by protocol. The transformed forecast target must remain explicit and cannot be scored as raw-price accuracy without a separate interpretation/mapping. Detailed capability and diagnostic contracts are in [A2 modular analysis design](A2_MODULAR_ANALYSIS_DESIGN.md).

## TensorSpace API fit

The inspected `TensorSpace.SignalProcessing` public surface includes sampled series/time axes, mean removal and linear detrending, rectangular/Hann/Hamming/Blackman windows, a Math.NET FFT-based one-sided spectral estimator, peak detection and a spectrum pipeline, plus fixed-frequency harmonic fitting/evaluation. This is sufficient to prototype descriptive FFT work subject to sampling, normalization, resources and validation; it does not determine whether a peak is persistent or predictive. No causal moving-average API, generic polynomial/local fitting API, or general statistics package was found. See the [TensorSpace capability-gap inventory](A2_TENSORSPACE_CAPABILITY_GAPS.md).

A2.1 needs no new TensorSpace API: it reruns the existing Aetherion naive, drift, and harmonic v1.0 models with different existing training-window specifications. Keep the 0.05 cycles/trading-session harmonic frequency and all other model settings fixed.

E01–E04 transformation comparisons are a separate one-factor comparison from the existing window-length factor. They require a versioned transform/input-domain path; they must not alter A1.7.2 v1 or relabel its raw-price forecasts. Keep the A2.1 window experiment's original A1 controls, then compare transformations at one locked window before adding a window-by-transformation interaction study.

The inspected APIs do not establish Aetherion-specific calendar alignment, annual seasonality policy, historical availability, or change-point/recession semantics. Do not propose TensorSpace changes for these needs in A2.0. If later research proves a reusable numerical gap, write a separate TensorSpace proposal with a generic use case, public-contract/version impact, and tests before implementation. Do not implement finance-specific substitutes in Aetherion.

## A2.1 execution and comparison flow

The existing A1.7.2 run specification already carries a training-window mode, minimum observation count, optional maximum lookback in trading sessions, and a missing-session behavior. A2.1 can therefore express one run per window without changing the A1 v1 schema:

1. Freeze one authorized import, instrument/calendar, origin schedule, evaluation period, horizons `[1,2,3,4,5]`, model versions/configurations, outcome policy, and training history.
2. Create four otherwise identical A1.7.2 configurations: rolling maximums 63, 126, and 252 scheduled trading sessions, plus the existing expanding-window baseline.
3. Execute using the existing workflow; preserve every run and failure row. Do not tune frequency or other model parameters.
4. Read each run through checksum and semantic replay validation against its historical import.
5. Produce a comparison that retains each run's A1 fingerprint and coverage, computes within-window three-model cohorts using A1.4, then compares each model across windows only on a common `(instrument, origin session, target session, horizon)` intersection. Report if the cross-window cohort is empty or too small; do not fill missing entries.

Use the calendar's scheduled sessions to define rolling lookback. Weekends, ordinary holidays, and declared exceptional closures are not session slots. A missing expected trading observation remains a gap. For A2.1, freeze `AllowGapsWithoutImputation` for every configuration; never forward-fill, interpolate, or silently stretch a window. Set `minimumObservationCount` to 60 in all conditions to match the current harmonic minimum. With a 63-session window, even a small number of gaps can produce explicit insufficient-history/invalid-continuity outcomes; keep those in coverage.

## Artifact and compatibility proposal

Do not change A0 fingerprints, A1 fingerprint algorithms/vectors, A1 import or research schemas, existing result artifacts, or their compatibility rules. A1.7.2 v1 fingerprints already include the training-window policy, so the four configurations naturally have distinct research identities while retaining their unchanged per-run schema.

A1 has no single-run artifact that expresses a cross-run four-window comparison. A2.1 therefore proposes one immutable, deterministic JSON summary envelope with schema identifier `aetherion.a2.window-sensitivity.v1` and schema version 1, written as a local derived artifact that references the four verified A1 run packages. It includes ordered run IDs for traceability and their A1 research fingerprints; import/fingerprint/source/calendar identities; each window policy; the frozen origin/evaluation/horizon/model definitions; each matched cohort's count and hash of canonical ordered `(instrument, origin, target, horizon)` keys; per-model/per-horizon metrics and coverage; failures/undefined reasons; methodology version; and content checksums. The A2 study fingerprint uses a new, separately versioned canonical namespace and includes the ordered A1 research fingerprints and every comparison-relevant input/policy, but excludes operational run IDs, paths, and timestamps. The A2 artifact never rewrites or embeds modified A1 run artifacts. This schema is proposed only; A2.0 does not implement it and A2.1 review must approve it before coding.

For A2.2–A2.4, use separate versioned descriptive study outputs if persistence is justified. Do not add speculative fields to `aetherion.a1.historical-research.v1`, overload forecast rows, or relabel descriptive diagnostics as forecasts. Any proposed contracts and compatibility implications remain proposals until reviewed.

## Information-availability modes

- **StrictPointInTime** continues to require a known source retrieval time, complete explicit per-observation availability, and all current strict admission rules. A timestamp or revision ID remains an unauthenticated source claim unless independently verified. Strict mode is not automatically “verified point-in-time.”
- **Retrospective** uses only session-date ordering and keeps unknown source retrieval/availability null. The A1.8.2 unknown-retrieval exception is restricted to explicit retrospective admission when all other required checks pass. Never replace unknown values with import time, file time, or guessed exchange-close time.

Both modes preserve import fingerprints, calendar closures, adjustment declarations, and failed/undefined results. Historical adjusted prices can contain later corporate-action or provider revisions; A2 must retain this limitation in every report.

## Dependencies and non-goals

A2.1 depends only on current A1 model, window, calendar, and artifact paths plus the separately approved comparison envelope. A2.2 depends on TensorSpace public signal-processing APIs and a predeclared descriptive protocol. A2.3 requires longer authorized history than the current SPY sample. A2.4 can begin with descriptions and validated observations but must not claim predictive regimes without held-out tests. No production provider, model registry, general-purpose plugin framework, transaction simulator, UI, persistence database, or TensorSpace change is authorized by A2.0.