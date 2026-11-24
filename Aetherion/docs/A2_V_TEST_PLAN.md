# Aetherion A2-V — Future Regression Test Plan

**Status: Test design only; no A2-V production code or tests are implemented.** Use current xUnit projects/fixtures and synthetic data; never make the A1.8 SPY CSV, original provider JSON, or full export a test dependency. Tests prove data-flow isolation and contract equivalence, not predictive superiority.

## Required replay regressions

| # | Behavior | Test and measurable assertion |
|---:|---|---|
| 1 | Correct default five-session holdout | For 500 admitted contiguous sessions, assert one-based origin observation 495; eligible prefix ends at 495; evaluation sessions are 496–500; targets map to horizons 1–5. Also test the minimum `N <= 5` failure. |
| 2 | Forecast isolation from future observations | Instrument a fake/recording model request. Assert no training observation, feature, normalization input, or training-window decision has a date after the origin and exactly one origin is used. |
| 3 | Same forecasts after holdout mutation | Clone a synthetic import, keep rows 1–495/configuration identical, alter only rows 496–500, and assert each model/horizon prediction status/value is identical. Do not assert import/research fingerprints stay equal; source-content fingerprints should reflect changed input. |
| 4 | Evaluation changes after holdout mutation | With the same pair of fixtures, assert actual values and applicable signed/absolute/percentage errors change for altered target rows, while forecast values do not. Missing outcomes remain missing. |
| 5 | Exchange-calendar correctness | Use the configured calendar with a weekend, scheduled holiday, and an explicit exceptional closure. Assert target dates skip non-sessions and no target shifts when an expected session is absent. |
| 6 | Insufficient training history | Use short history and a training minimum/model minimum larger than the allowed prefix. Assert the existing explicit insufficient-history status/diagnostic; no shortened or synthetic history is accepted silently. |
| 7 | Missing evaluation observation | Omit an expected target session. Assert the exact calendar target remains in the output with missing/unscored status, absent actual/error fields, and correct coverage; no next observed row is substituted. |
| 8 | Correct SMA-10/SMA-20 | On deterministic adjusted-close values, compare each defined point against the hand-calculated mean of the current plus previous 9/19 observations. Assert no output before a full window exists. |
| 9 | Trailing-only indicator | Change only a later price and assert all earlier SMA points are unchanged. Assert a gap blocks windows crossing it until a complete contiguous calendar window is available; no centered/forward value is used. |
| 10 | Consistent price basis | Use bars where raw close differs from adjusted close. Assert chart history, SMA inputs, forecast origin and evaluation outcomes all use normalized adjusted close and the recorded adjustment policy. Assert unsupported/mismatched basis is rejected. |
| 11 | Deterministic replay | Execute twice with the same imported artifact, mode, origin, policy, training window, model versions/configurations and calendar. Compare forecast/evaluation/report/replay-view research content; operational run IDs/timestamps may differ. |
| 12 | Provenance and warning behavior | Retrospective fixture with null retrieval/availability preserves null and shows a persistent warning. Strict fixture with missing required evidence is rejected by existing admission/cutoff rules and never auto-falls back. Strict warning distinguishes cutoff enforcement from independent source authentication. |
| 13 | Equivalent existing research forecasts | For equivalent import, origin, model versions/configurations, training policy, calendar, and horizons, compare replay forecast rows with `HistoricalResearchExecutor`/A1.7.2 ledger outputs exactly on status, target date, and predicted value. |
| 14 | No A1/A2 regression | Run existing targeted historical provenance, workflow, artifact replay, evaluation, and A2 research tests plus the full suite. Assert stored A1 fingerprints/metric fixtures and A2 experiment contracts remain unchanged; no run artifact is rewritten. |

## Additional application/host tests

- Forecast generation completes for all five horizons at the same origin before the replay view exposes actuals; no model receives an actual outcome or post-origin moving-average point.
- Result identity includes import/run/fingerprint, instrument/calendar, model/configuration, training interval, basis/adjustment, mode, and warnings; chart range/series visibility do not change prediction or fingerprint content.
- Origin and evaluation dates use the import's declared calendar/version; unknown/unsupported calendar ranges fail rather than substituting a default.
- Missing adjusted close, invalid source/instrument identity, malformed run artifacts, and model failures surface explicit errors/statuses; no success-shaped empty chart or broad catch.
- Percentage error is null with a reason when actual is missing or nonpositive; signed error is consistently `predicted − actual`; directional accuracy uses the existing evaluator's origin-relative and tie-policy rules.
- Fixed A1.7.2 model constraint is honored: the display selection filters a verified output of the fixed trio and does not alter v1's required configuration. Unsupported single-model/configuration requests are rejected.
- SMA points after the forecast origin are visibly marked as retrospective and changing them never alters forecast requests/results.

## Test layers

1. **Unit tests:** origin planner, exact calendar target matching, trailing SMA window/gap rules, error projection, basis validation, and presentation range invariance.
2. **Research/Application integration tests:** generated synthetic import, recording forecast model where applicable, actual A1.7.2 coordinator/artifact path, strict/retrospective admission, null outcome retention, artifact verification, and deterministic replay equivalence.
3. **Host/UI tests:** view-model binding and provenance-warning visibility; a small deterministic render/manual verification for dashed forecast, origin/evaluation overlay, date/price tooltips, keyboard/high-contrast behavior, and no color-only distinction. Avoid brittle pixel-perfect screenshots unless rendering is version-pinned and stable.
4. **Regression suite:** run existing A0/A1/A2 tests without changing baselines or fixtures. Do not use live services, network market data, or unauthorized historical data.

A passing five-row replay is a correctness demonstration only. It must not be reported as a validation of general model quality, independence across horizons, investment performance, or historical point-in-time validity.
