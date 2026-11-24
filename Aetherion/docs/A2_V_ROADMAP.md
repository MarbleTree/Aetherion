# Aetherion A2-V — Historical Forecast Replay and Visualization Roadmap

**Status: A2-V.0 design prepared for architecture review; not accepted.** This proposed visualization workstream is separate from A2.0–A2.6. It changes no A2 experiment, A1 result, model, or TensorSpace contract. Do not begin implementation until the design is reviewed and accepted.

## Workstream

A2-V turns existing historical-research outputs into a presentation-neutral replay result and a desktop chart. The first replay uses one forecast origin at the fifth-last admitted observation, produces horizons 1–5 from the same origin, and joins the five actual outcomes only after forecasting. A single five-session replay is a case study, not evidence of general forecasting superiority.

| Milestone | Proposed scope | Dependencies | Acceptance gate |
|---|---|---|---|
| **A2-V.0 — Replay and visualization design** | This roadmap plus architecture, replay, chart, and test-plan specifications. Compare desktop/chart alternatives; no implementation or new dependency. | Existing A1 contracts and architecture review. | All five documents agree on holdout, provenance, price basis, dependencies, and tests; architecture review accepts the boundaries and resolves open decisions. |
| **A2-V.1 — Replay application service and desktop MVP** | Add a presentation-neutral replay request/result and application service over verified A1.7.2 imports/runs; compute trailing SMA-10/SMA-20 outside the host; add a desktop host and first chart; implement replay regression tests. | Accepted A2-V.0; authorized local dataset; chosen desktop and chart stack; approved handling of A1.7.2's fixed three-model run. | N−5 origin and 1–5 targets are exact; future-value mutation leaves predictions identical but changes scoreable outcomes; strict and retrospective modes remain distinct; deterministic result; all targeted and existing suites pass; no A1/A2 output changes. |
| **A2-V.2 — Interactive replay controls** | Origin navigation, latest eligible origin, training-window selection, model display selection, chart range, series visibility, zoom/pan, and error inspection. | Accepted A2-V.1; no new model or parameter tuning. | Every changed origin is validated against calendar and available targets; chart range never changes training inputs; controls show data/provenance warnings and model identity. |
| **A2-V.3 — Export and alternate hosts** | Versioned replay-view export and adapters for future web/API consumers, reusing the application service and the same result DTO. | Accepted replay DTO/export contract, licensing and deployment review, host-specific architecture review. | Identical request/data/model inputs produce equivalent research content across hosts; no chart/UI types or market-data providers leak into Application/Research contracts. |

Milestone boundaries are proposals only. No dates or completion claims are implied.

## Existing solution and candidate technology evaluation

The solution currently targets `net10.0` for its six source projects and has no desktop project, chart package, or SMA implementation. WPF is mentioned as a later in-process host in the existing architecture, but no framework or chart library has been selected for A2-V.

The following is a package/documentation review as of **2026-11-24**, not a dependency approval or performance benchmark. Package versions below identify the pages inspected; they are not recommended pins. Recheck versions, licenses, and transitive dependencies before any implementation.

| UI / chart option | .NET 10 and interaction | License / redistribution | Fit and trade-offs |
|---|---|---|---|
| **WPF + ScottPlot 5** | WPF is Windows-specific and uses a Windows TFM plus `UseWPF`. NuGet's inspected ScottPlot.WPF 5.1.59 listing includes a `net10.0-windows`-compatible target. ScottPlot documents WPF and other front ends, tooltips, and interactive plotting. | ScottPlot repository declares MIT; retain notices and review SkiaSharp/OpenTK/native transitive terms. | Closest to the repository's existing WPF direction; direct plotting API and a small chart-focused surface. Windows-only host. Validate dashed overlays, shaded intervals, date axes, and input gestures in a prototype. |
| **WPF + LiveCharts2** | The inspected WPF package 2.2.0 targets .NET 8 Windows assets and NuGet reports .NET 10 Windows compatibility. Official docs describe tooltips and configurable pan/zoom. | LiveCharts2 repository declares MIT; separately review SkiaSharp and other transitive licenses/notices. | Rich declarative series/axis and interactive features; the same chart engine has multiple front ends. More binding/series configuration than needed for a static first view. |
| **Avalonia 12 + ScottPlot or LiveCharts2** | Avalonia 12 supports .NET 8+ and recommends .NET 10. A cross-platform UI is possible, but verify the chosen chart's Avalonia package and exact target frameworks during implementation. | Avalonia framework is MIT and free to ship with notices. Optional Avalonia Pro components/tools are separately licensed; do not assume they are required or included. Chart and rendering dependencies have their own terms. | Cross-platform desktop potential and stronger future host reuse; larger platform, packaging, and test matrix than the initial Windows desktop use case. |
| **WPF + OxyPlot 2** | Inspected OxyPlot.Wpf 2.2.0 package targets .NET 6/8 Windows assets and NuGet reports .NET 10 compatibility. Verify maintenance, required styling, interaction, and rendering behavior before selection. | OxyPlot project declares MIT; review the full dependency/license inventory. | Lightweight familiar plotting option; compare its exact tooltip, dashed-series, shaded-region, and navigation behavior against the specification. |

**Official references:** [Microsoft .NET Desktop SDK/WPF project properties](https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props-desktop); [Avalonia 12 .NET support](https://docs.avaloniaui.net/docs/avalonia12-breaking-changes) and [Avalonia licensing](https://avaloniaui.net/avalonia); [ScottPlot.WPF on NuGet](https://www.nuget.org/packages/ScottPlot.WPF/5.1.59), [ScottPlot license](https://github.com/ScottPlot/ScottPlot/blob/main/LICENSE), [ScottPlot tooltip documentation](https://scottplot.net/cookbook/5/Tooltip/); [LiveCharts2 WPF on NuGet](https://www.nuget.org/packages/LiveChartsCore.SkiaSharpView.WPF/2.2.0), [LiveCharts2 license](https://github.com/Live-Charts/LiveCharts2/blob/master/LICENSE), [LiveCharts2 zoom/pan documentation](https://livecharts.dev/docs/WPF/2.0.4/samples.lines.zoom); [OxyPlot.Wpf on NuGet](https://www.nuget.org/packages/OxyPlot.Wpf/2.2.0), [OxyPlot project site](https://oxyplot.github.io/).

No local benchmark was performed. For 500 observations, expected chart data volume is modest; correctness, interaction, licensing, accessibility, and maintainability should drive a small prototype before a final choice. API/web hosts should consume the same presentation-neutral replay result and choose their own renderer; they must not reference the desktop chart package.

## A2-V.1 implementation proposal

After review, add an application-level replay use case and DTO, use the existing A1.7.2 import admission, forecast, evaluation, and artifact verification paths, and add a host project that depends only on Application. Keep forecast models and evaluators unchanged. A narrow trailing-SMA calculation belongs outside the UI and receives only the declared price series; first verify no existing public TensorSpace or Aetherion SMA contract is available. The first implementation may add a direct Application-to-Analysis reference for this indicator only if the dependency review accepts it.

The A1.7.2 v1 historical configuration/specification currently mandates all three fixed models. Therefore A2-V.1's request may select which existing model is displayed, while the verified run still executes the required trio. Do not weaken or rewrite A1.7.2 v1 to make a one-model run. Whether a future additive replay-specific orchestration can execute exactly one model is an architecture-review question.

## Data, results, and non-goals

- Use only a locally supplied, authorized historical import. The former A1.8 SPY CSV is outside Git and its redistribution rights remain unconfirmed; it is not a committed fixture or an automatic test input. Do not download or reconstruct it.
- Default price basis is the existing normalized adjusted-close value used by A1 models, with its recorded adjustment policy. Do not mix raw close, adjusted close, and forecasts on one axis.
- Preserve strict point-in-time and retrospective provenance as separate modes. Unknown timestamps stay unknown; unsupported strict requests fail rather than falling back to retrospective mode.
- Do not change forecast algorithms/parameters, A1/A2 experiments, A0/A1 schemas or fingerprints, TensorSpace, provider integrations, persistence, or trading functionality.
- A1.8 SPY metrics, fingerprints, artifacts, known holdout exposure, and limitations remain unchanged. The replay is not a new experiment or a reanalysis of those results.

## Review questions

1. Approve WPF as the first host or require a cross-platform desktop target now?
2. Which chart candidate should be prototyped, and what exact package/native-license inventory is required before pinning it?
3. Is selecting a charted model while executing the fixed A1.7.2 trio acceptable for the first release, or should A2-V.1 be deferred until an additive, isolated single-model replay path is designed?
4. Approve `NormalizedAdjustedClose` as the only initial price basis?
5. Should a future replay-view export be a separate versioned sidecar, keeping all A1.7.2 artifacts immutable?

**Stop gate:** A2-V.0 is design-only and awaits architecture review. No A2-V.1 work is authorized here.
