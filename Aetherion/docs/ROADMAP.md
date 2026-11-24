# Aetherion — Roadmap

## A0 Data + research CLI (2–3 weeks)
Domain contracts, CSV fixture import, market calendar, data validation, CLI run configuration, deterministic experiment storage to local files. **Gate:** same fixture + config yields identical experiment hash and output.

## A1 Forecast research (4–6 weeks)
TensorSpace W1 adapter, random-walk/drift baselines, rolling training windows, 1/2/3/5-day horizons, walk-forward orchestration, error metrics, leakage tests, reproducible report. **Gate:** honest out-of-sample comparison across several instruments and periods; failure cases included.

## A2 Research program (A2.0–A2.6; conditional)
Research architecture and experimental design, followed by short-term window sensitivity, local signal characterization, annual-seasonality analysis, irregular-dynamics research, new out-of-sample validation, and an evidence-based decision gate. See [`A2_ROADMAP.md`](A2_ROADMAP.md). **Gate:** each hypothesis and holdout is predeclared, results are reproducible and cohort-matched, and limitations/negative findings are preserved. A2.0 is documentation only and remains pending review.

## A2-V Historical forecast replay and visualization (proposed; pending review)
The A2-V.0 design is an offline, CLI-first Yahoo Finance JSON conversion and five-session replay workflow, reusing A1.7.1 import and A1.7.2 research/evaluation contracts. ScottPlot 5.x core is proposed for headless PNG output; no desktop/web UI or network acquisition is in scope. See the [roadmap](A2_V_ROADMAP.md), [architecture](A2_V0_ARCHITECTURE.md), [conversion specification](A2_V_DATA_CONVERSION_SPECIFICATION.md), [replay specification](A2_V_REPLAY_SPECIFICATION.md), [chart specification](A2_V_CHART_SPECIFICATION.md), [CLI specification](A2_V_CLI_SPECIFICATION.md), and [test plan](A2_V_TEST_PLAN.md). **Gate:** architecture review must accept the design and resolve converter/completion policy, ScottPlot runtime/licensing, and the A1.7.2 fixed-trio execution decisions before A2-V.1. No code, package, model, data, research result, or A2 experiment has changed.

## A3 Desktop research host (deferred; conditional)
Broader desktop research surfaces, including spectrum visualization, experiment history, and export, remain deferred. The proposed A2-V replay workstream is a separate narrow design and does not approve the broader A3 host. **Gate:** preserve reviewed CLI/application contracts; storage and UI scope require separate review.

## A4 Advanced research (conditional)
Additional numerical or predictive methods only after A2 evidence, with separate model, benchmark, and untouched-evaluation design. No method is preselected by this roadmap.

## A5 Commercial API (3–5 weeks, conditional)
ASP.NET Core host, async jobs, auth, metering, PostgreSQL and API documentation. **Gate:** API and desktop return equivalent outputs for identical model/data versions.

## A6 Membership site (4–8 weeks, conditional)
Blazor, account management, subscription and billing integration, dashboard and operational monitoring. **Gate:** legal/data licenses and security reviews completed.

**Scheduling note:** Estimates assume focused development with AI assistance, exclude unpredictable research iterations, and do not imply commercial readiness.
