# Aetherion — Roadmap

## A0 Data + research CLI (2–3 weeks)
Domain contracts, CSV fixture import, market calendar, data validation, CLI run configuration, deterministic experiment storage to local files. **Gate:** same fixture + config yields identical experiment hash and output.

## A1 Forecast research (4–6 weeks)
TensorSpace W1 adapter, random-walk/drift baselines, rolling training windows, 1/2/3/5-day horizons, walk-forward orchestration, error metrics, leakage tests, reproducible report. **Gate:** honest out-of-sample comparison across several instruments and periods; failure cases included.

## A2 Research program (A2.0–A2.6; conditional)
Reconcile product vision and analysis architecture; then version observation-domain preparation, independent transformations/fitting/forecasting, controlled raw/SMA and training-window comparisons, fit-continuation diagnostics, FFT characterization, additional fitting research, comparative visualization, and broader evaluation. Preserve A2.3 seasonal and A2.4 irregular-dynamics objectives, and retain every accepted A2.0–A2.6 identity. The ordered proposal and original-to-reconciled mapping are in [`A2_ROADMAP.md`](A2_ROADMAP.md); modular contracts are in [`A2_MODULAR_ANALYSIS_DESIGN.md`](A2_MODULAR_ANALYSIS_DESIGN.md). A2 design reconciliation is documentation-only and awaits architectural review. No experiment or implementation is authorized by the roadmap.

## A2-V Historical forecast replay and visualization (A2-V.0–A2-V.4 R1 accepted)
A2-V is an offline, CLI-first workstream reusing A1.7.1 import and A1.7.2 research/evaluation contracts. A2-V.1 implements Yahoo Finance daily Chart JSON conversion; A2-V.2 adds single-origin replay; A2-V.3 adds chart preparation and ScottPlot PNGs; A2-V.4 integrates the CLI pipeline and checksummed package. The 2025-01-09 exceptional closure is explicit per-import configuration; no built-in calendar version or A1 semantics changed. See the [roadmap](A2_V_ROADMAP.md), [architecture](A2_V0_ARCHITECTURE.md), [conversion specification](A2_V_DATA_CONVERSION_SPECIFICATION.md), [replay specification](A2_V_REPLAY_SPECIFICATION.md), [chart specification](A2_V_CHART_SPECIFICATION.md), [CLI specification](A2_V_CLI_SPECIFICATION.md), and [test plan](A2_V_TEST_PLAN.md). A2-V.5 is proposed comparative visualization and remains gated on architect approval; do not start implementation in this design reconciliation.

## FD5.5 Practical Scientific Integration and Visualization
FD5.5 is divided into FD5.5-A (Integrated Scientific Analysis Engine), FD5.5-B (Scientific Visualization), and FD5.5-C (Practical Market Data Exploration). Only FD5.5-A implementation is authorized on `draft/FD5.5`; stop for architectural review after focused local validation. FD5.5-B/C and the original formal scientific acceptance milestone remain deferred. Historical scientific protocols, acceptance requirements and evidence are preserved; FD5.5-A does not establish scientific acceptance. See [FD5 implementation plan](FD5_IMPLEMENTATION_PLAN.md) and [FD5.5 implementation plan](FD5_5_IMPLEMENTATION_PLAN.md).

## A3 Desktop research host (deferred; conditional)
Broader desktop research surfaces, including spectrum visualization, experiment history, and export, remain deferred. The proposed A2-V replay workstream is a separate narrow design and does not approve the broader A3 host. **Gate:** preserve reviewed CLI/application contracts; storage and UI scope require separate review.

## A4 Advanced research (conditional)
Additional numerical or predictive methods only after A2 evidence, with separate model, benchmark, and untouched-evaluation design. No method is preselected by this roadmap.

## A5 Commercial API (3–5 weeks, conditional)
ASP.NET Core host, async jobs, auth, metering, PostgreSQL and API documentation. **Gate:** API and desktop return equivalent outputs for identical model/data versions.

## A6 Membership site (4–8 weeks, conditional)
Blazor, account management, subscription and billing integration, dashboard and operational monitoring. **Gate:** legal/data licenses and security reviews completed.

**Scheduling note:** Estimates assume focused development with AI assistance, exclude unpredictable research iterations, and do not imply commercial readiness.
