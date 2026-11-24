# Aetherion — Roadmap

## A0 Data + research CLI (2–3 weeks)
Domain contracts, CSV fixture import, market calendar, data validation, CLI run configuration, deterministic experiment storage to local files. **Gate:** same fixture + config yields identical experiment hash and output.

## A1 Forecast research (4–6 weeks)
TensorSpace W1 adapter, random-walk/drift baselines, rolling training windows, 1/2/3/5-day horizons, walk-forward orchestration, error metrics, leakage tests, reproducible report. **Gate:** honest out-of-sample comparison across several instruments and periods; failure cases included.

## A2 Research program (A2.0–A2.6; conditional)
Research architecture and experimental design, followed by short-term window sensitivity, local signal characterization, annual-seasonality analysis, irregular-dynamics research, new out-of-sample validation, and an evidence-based decision gate. See [`A2_ROADMAP.md`](A2_ROADMAP.md). **Gate:** each hypothesis and holdout is predeclared, results are reproducible and cohort-matched, and limitations/negative findings are preserved. A2.0 is documentation only and remains pending review.

## A3 Desktop research host (deferred; conditional)
WPF/MVVM host, chart and spectrum visualization, experiment history and export. **Gate:** an end-to-end local research workflow preserves the reviewed CLI contracts; storage and UI scope require a separate design.

## A4 Advanced research (conditional)
Additional numerical or predictive methods only after A2 evidence, with separate model, benchmark, and untouched-evaluation design. No method is preselected by this roadmap.

## A5 Commercial API (3–5 weeks, conditional)
ASP.NET Core host, async jobs, auth, metering, PostgreSQL and API documentation. **Gate:** API and desktop return equivalent outputs for identical model/data versions.

## A6 Membership site (4–8 weeks, conditional)
Blazor, account management, subscription and billing integration, dashboard and operational monitoring. **Gate:** legal/data licenses and security reviews completed.

**Scheduling note:** Estimates assume focused development with AI assistance, exclude unpredictable research iterations, and do not imply commercial readiness.
