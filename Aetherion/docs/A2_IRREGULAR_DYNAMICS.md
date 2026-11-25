# A2 Irregular Dynamics

**Status: Research principles and candidate diagnostics only.** No irregular-event detector, regime classifier, recession model, or forecast is implemented in A2.0.

Irregular-dynamics studies remain a separate date/provenance-aware research track in the reconciled sequence; they must not be used to silently smooth, delete, or relabel valid extremes in the short-term numerical input. A2.4 retains its identity and remains conditional on predeclared methods, authorized data and validation.

## Core principle

Do not automatically treat irregular market behavior as disposable noise. Retain every structurally valid observation in the primary data, including large one-session price changes, gap-up/down moves, and volatility spikes. A missing expected session is not an observation and must not be filled. Exclude an observation only through a documented source/data-quality rule (for example, invalid OHLC relationships, a duplicate under the selected policy, a nontrading date, or an invalid price). Large magnitude alone is not an exclusion rule.

## Distinctions to preserve

| Category | Evidence and handling |
|---|---|
| Genuine extreme movement | A large but valid market observation. Retain it and report its influence; do not clip or winsorize the primary series. A declared robustness transform is secondary and must show both outputs. |
| Data error | Violates a predeclared source or structural contract, such as malformed data, impossible OHLC, duplicate session, or invalid adjusted close. Use importer diagnostics/policy; never silently repair. |
| Volatility change | A measurable change in dispersion of a predeclared return series/window. Describe with origin-time trailing inputs and keep the window/threshold fixed. |
| Structural break | A possible change in data-generating behavior, not a known fact merely because a detector flags a point. Report method, uncertainty, candidate date range, and sensitivity. |
| Regime transition | A descriptive label under a fixed rule using information available through the origin. It is not a forecast target or causal explanation. |
| Unexplained stochastic variation | Residual behavior not explained under the selected descriptive model; retain it and report lack of explanation rather than relabeling it noise. |

These categories can overlap; do not force each observation into one exclusive explanation without evidence.

## Candidate investigations and falsifiable tests

- **Trailing realized volatility:** freeze the return definition, window length, annualization convention (if any), and threshold using development data. Test whether labels are stable under nearby windows and whether they describe different observed error distributions. A negative result is unstable labels or no repeatable conditional difference.
- **Change-point detection:** later research may evaluate candidate methods on training-only sequences, with predeclared false-alarm controls and sensitivity analysis. A flag can be a false positive; no method is selected in A2.0. A negative result is no reproducible break or no useful improvement over a no-break description.
- **Recurrence analysis:** candidate methods may test whether patterns recur across independent periods without assuming a fixed period. Freeze recurrence definition and null assumptions. A negative result is no recurrence or nonpersistent recurrence on later segments.
- **Regime characterization:** define labels entirely from information available at the origin and test them on subsequent outcomes without future-conditioned grouping. A negative result is no stable regime separation or no improvement over unconditional baselines.

No recession prediction, macroeconomic-cycle forecast, or causal macro explanation is in scope. No trading use follows from regime descriptions.

## Leakage and data safeguards

Use the declared calendar/session index and preserve exceptional closures. Missing sessions remain missing; do not smooth or fill them. Compute trailing volatility, thresholds, candidate breaks, and state labels using only pre-origin data for any forecast-facing test. An offline descriptive report can use a fixed development interval, but must be labeled in-sample/exploratory. Retrospective dates do not authenticate historical availability or prevent later corporate-action revisions from entering the input series.

If a robustness treatment changes valid extremes (winsorizing, clipping, filtering, or robust transform), specify it before seeing the final holdout, keep the original-series analysis primary, label the transformation, and report how many/which rows change. Never delete or conceal rows because they hurt model metrics.

## Reporting

For each candidate analysis, report data source/provenance, transform, calendar, window, thresholds, origin-time availability rule, all flagged rows/ranges, uncertainty and sensitivity, coverage, and negative results. Keep descriptive diagnostics separate from A1.4 forecast scores and from any strategy claim. Overlapping horizons and clustered events are dependent; no naive independent-observation significance is acceptable.