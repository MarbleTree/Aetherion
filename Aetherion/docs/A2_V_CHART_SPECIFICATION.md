# Aetherion A2-V — ScottPlot Headless Chart Specification

**Status: A2-V.3 R3 and A2-V.4 R1 are accepted; the architect reviewed and accepted the corrected SPY charts.** `Aetherion.Visualization` consumes a verified `HistoricalForecastReplayResult`; it does not forecast, evaluate, repair, impute, or choose model parameters. Its numerical observation sequence is continuous and independent of the calendar map. It has no desktop/web UI. See [observation-domain design](A2_OBSERVATION_DOMAIN_DESIGN.md), [modular analysis design](A2_MODULAR_ANALYSIS_DESIGN.md), [architecture](A2_V0_ARCHITECTURE.md), [replay contract](A2_V_REPLAY_SPECIFICATION.md), and [test plan](A2_V_TEST_PLAN.md).

## Package and runtime validation

The centrally managed dependency is ScottPlot `5.1.59`. NuGet metadata provides a `net10.0` asset and MIT licensing. The restored package graph is ScottPlot `5.1.59`, SkiaSharp `3.119.0`, SkiaSharp.HarfBuzz `3.119.0`, HarfBuzzSharp `8.3.1.1`, SkiaSharp.NativeAssets.Linux.NoDependencies/macOS/Win32 `3.119.0`, and HarfBuzzSharp.NativeAssets.Linux/macOS/Win32 `8.3.1.1`. NuGet metadata for the selected managed and native packages declares MIT; the inspected ScottPlot package notices include third-party attribution. Distributed binaries must preserve applicable license and notice files. ScottPlot and its dependencies are referenced only by `Aetherion.Visualization`.

Headless rendering was restored, built, and smoke-tested on Windows x64 under .NET 10 using ScottPlot `Plot.SavePng`; no window, display server, or UI package is required. Linux, macOS, other RIDs, and published/container deployments have **not** been runtime-verified. In particular, SkiaSharp's Linux no-dependencies asset still requires platform C runtime/loader libraries, and system fonts are not pinned. Do not claim compatibility outside the verified Windows environment until a RID-specific smoke test is added.

## Defaults and supported options

| Setting | Default | Validation |
|---|---:|---|
| Output | PNG | `.png` extension; existing paths are rejected |
| Dimensions | 1600 × 900 | Width 640–4096; height 480–2160; at most 8,000,000 pixels |
| Historical overview | 90 eligible observations through origin | Observation-index coordinates; uses all available history for shorter datasets |
| Forecast detail | 10 eligible observations through origin | Five scheduled target dates always remain fixed |
| Evaluation interval | Exactly five scheduled sessions | Coordinates remain fixed even when outcomes are missing |
| Moving averages | SMA-10 and SMA-20 | Fixed supported periods; visibility is configurable |
| Forecasts | Naive, historical drift, TensorSpace harmonic | Fixed A1.7.2 trio; visibility is configurable without re-running research |

Options validate dimensions and total pixel allocation, concise title text (at most 80 characters), model identifiers, colors (`#RRGGBB`), line patterns, markers, and sizes. The `HistoricalOverview` and `ForecastDetail` views are generated from the same replay result; detail defaults to ten history observations and hides moving averages. At least one visible series must contain a numerical point. Only visible forecast models need pairwise distinction, and they must remain distinguishable without color. A single available forecast point gets a visible fallback marker even if its configured marker is disabled. The legend is a compact horizontal, tightly wrapped panel below (outside) the plotting area. Its labels are `Historical price`, `Actual (held-out)`, `MA-10`, `MA-10 (held-out)`, `MA-20`, `MA-20 (held-out)`, `Naive v1.0`, `Drift v1.0`, and `Harmonic v1.0` as applicable. Full model IDs/configuration remain in structured metadata. Visible historical/post-origin moving averages use distinct line patterns and lighter post-origin colors. Unsupported periods are rejected; the renderer never expands beyond replay-supplied history. Options only change presentation and never alter replay forecasts, outcomes, evaluation, A1 artifacts, or A1 research fingerprints.

The rendered image uses a concise title and responsive multiline subtitle for symbol/exchange, exact origin date, price basis/adjustment/currency, requested training policy, and actual invoked observation count. The retrospective/strict provenance warning remains prominent. The origin is a dashed vertical line without a text annotation; its date remains in the subtitle. Compact responsive font sizes are used for title, axes, ticks, and legend at 640×480. Detailed source metadata, training eligibility/execution details, all model versions/configurations, provenance limitations, coordinate semantics, and fingerprints remain in structured chart/render metadata.

## Session coordinates and gaps

Numerical horizontal coordinates are contiguous integer ordinals over eligible source observations, not scheduled sessions. Every ordinal maps to the observation's exact original date and source identity. The renderer never allocates numerical slots for weekends, holidays, exceptional closures, or missing expected observations. The replay read model separately retains the ordered schedule and missing-session reasons so calendar quality information is not lost or inferred by the chart. Replay schema v4 is additive to A2-V and does not change A0/A1 schemas or fingerprints.

Historical overview defaults to the 90 most recent eligible observations through origin; forecast detail defaults to ten. Both views append the same five scheduled forecast targets at fixed horizon positions after the origin and use the exact calendar target dates. Up to 19 preceding eligible observations are supplied for MA-20 warm-up. Display boundary, warm-up start, first eligible observation, expected schedule, and missing-session reasons remain distinct metadata. Historical observations with missing intervening dates remain consecutive and connected; missing targets/outcomes remain absent rather than fabricated. Date labels show original ISO `yyyy-MM-dd` values, with density adjusted to dimensions/session count; omitted ticks do not alter date mappings.

Axis-label density is selected from image width and visible observation/target count with conservative minimum pixel separation. The origin is not repeated as an axis annotation; its exact date appears in the subtitle. Omitted labels never alter the exact target-date/coordinate mapping in chart data. Forecast detail displays all five target dates as ISO dates, split across two lines on compact images to avoid overlap.

## Trailing moving averages

MA-10 and MA-20 are calculated with checked decimal arithmetic over contiguous eligible observations before clipping to the visible range. A complete window consists of the current observation and the preceding k−1 valid observations, even if their dates span a missing scheduled session. Insufficient windows remain undefined, decimal overflow remains a diagnostic, and no partial window or imputation is used. Calculated values map back to each original observation date. Up to 19 preceding eligible observations are supplied for MA-20 warm-up.

Post-origin MAs may consume actual held-out outcomes only in the display-only continuation. Missing outcomes are not numerical samples and remain explicit gaps at target display coordinates. A valid origin MA may visually anchor the first post-origin segment when the subsequent target observation and MA are available; missing targets never receive fabricated values. Mutating held-out prices cannot change any pre-origin/origin MA. Indicators are not model inputs.

Decimal financial values remain decimal through data preparation. Conversion to `double` occurs only when ScottPlot series are submitted. Rendered coordinates are never used to derive numerical results.

## Chart content and research integrity

- Actual normalized adjusted close: blue solid line with markers; consecutive valid historical observations connect across calendar gaps. Held-out actual outcomes use a separately styled, display-only series.
- MA-10: orange; MA-20: green. Post-origin segments are lighter/dotted and separately labeled.
- Forecasts: exactly five target coordinates per model; distinct model colors, patterns, and marker shapes. Failed or unavailable forecasts remain gaps; no zero is substituted. No horizon-zero forecast point/score is added.
- Origin: dashed vertical line with exact origin date in the subtitle and no annotation on the line. The held-out actual line connects to the historical origin price only when the first target actual exists. Forecast trajectories receive a presentation-only connector from the historical origin price only when their first forecast exists. These connectors do not add horizon-zero forecasts, alter series data/metrics, or bridge missing targets or failures. MA origin-anchor behavior remains unchanged.
- Evaluation interval: a vertical light-shaded band over the five scheduled target coordinates, independent of outcome availability.
- When actual outcomes or forecasts are unavailable, a compact header summary reports available counts from existing outcome/forecast statuses. It gives no invented failure reason/value; detailed statuses and diagnostics remain in structured replay/chart outputs.
- Title/labels: symbol, stable instrument ID, exchange, currency, normalized adjusted-close basis, adjustment policy, origin date, research mode, training policy, actual invoked training interval/count when available, source retrieval/availability/calendar metadata, and the limitations below.
- Retrospective charts prominently state that historical availability is not point-in-time verified. Strict charts state that cutoff enforcement does not independently authenticate provider timestamps. All charts state that a single-origin replay is descriptive and is not evidence of forecast superiority or profitability.

The renderer-independent chart data and render result expose replay-request, historical-import, and historical-research fingerprints; model names/versions/configurations; authoritative training metadata including eligibility and execution statuses; provenance limitations; and a deterministic chart-data fingerprint. Render metadata separately records path, PNG SHA-256, dimensions/effective display configuration, ScottPlot/native package versions, OS, runtime/RID, font configuration, and diagnostics. PNG byte equality is not required across operating systems, fonts, native libraries, or renderer versions.

## Proposed future comparative-analysis layers (A2-V.5; not implemented)

The accepted A2-V.4 charts remain the raw adjusted-close/replay views above. A future comparative view must expose independently selected series, with explicit domain, units, coordinates, configuration identity and status, for:

| Optional layer | Display contract |
|---|---|
| Original observations | Preserve the exact eligible source values, dates and provenance; never replace with transformed points. |
| Smoothed/transformed signal | Identify algorithm/version and window/warm-up; align at the declared source observation; show unavailable warm-up as gaps and retain raw data. |
| Historical fitted curve | Label as in-sample fit, distinguish it from original observations, and expose fit window and fit diagnostics. Do not bend/anchor the curve visually to the origin unless the actual fitted values support it. |
| Forecast continuation | Distinguish forecast domain, algorithm/version, continuation policy and target schedule; use a different visual style from historical fit and actual outcomes. Keep direct and endpoint-anchored variants explicitly separate. |
| Held-out actual / transformed outcome | Use exact scheduled target-date joins and separate raw actual from transformed actual. No interpolation or connector may conceal a missing target or endpoint discrepancy. |
| Residuals | Show `observed - fitted` or another explicitly defined residual in a labeled pane/axis with matching units and source-index/date map. |
| Comparative configurations | Preserve independent colors/styles and legend entries per configuration; show their settings, target domains and cohort/coverage metadata in accompanying CSV/JSON. |

Series visibility is presentation-only; it cannot change the run's source, configuration, forecasts, evaluation or fingerprints. The future CLI configuration and PNG/CSV/JSON artifacts remain the initial delivery mechanism. A2-V.5 design must avoid dual-axis/domain ambiguity and must not imply probability from agreement. Desktop UI, web, and public APIs remain deferred. Architect review of the modular analysis and artifact contracts is required before implementation.

Dependency metadata distinguishes managed assembly versions, resolved NuGet package versions, active-OS native asset package versions, and native runtime versions. Resolved package versions come from the application's `.deps.json` graph. Missing package-resolution metadata and native runtime versions not exposed by the managed API are explicitly recorded as `unavailable`; managed/package versions are never inferred as native runtime versions.

## Publication behavior and example

The destination directory must already exist. Rendering stages to a unique temporary PNG in that directory, validates the PNG signature and dimensions, hashes the staged bytes, then uses a no-overwrite move. Cancellation before publication and render/validation errors leave no destination PNG; staged files are cleaned. The renderer does not modify existing A1 imports or research artifacts. The A2-V.4 CLI composes both views from the same verified replay result, checks their forecast tuples match, and only publishes the package after both PNGs and all other artifacts verify.

```csharp
HistoricalForecastReplayResult replay = await replayWorkflow.ReplayAsync(request, cancellationToken);
ForecastReplayChartData chartData = new ForecastReplayChartDataBuilder().Build(replay);
ForecastReplayChartRenderResult rendered = new ScottPlotForecastReplayRenderer()
    .Render(chartData, outputPngPath, cancellationToken);
Console.WriteLine($"{rendered.OutputPath} {rendered.PngSha256}");
```

The generated demonstration uses only synthetic CSV fixtures; no Yahoo market data is used. It is an implementation smoke test, not evidence of model quality or profitability.

R3 manual-inspection preparation produces five synthetic PNGs outside Git: complete historical overview and forecast detail at 1600×900, missing-observation overview at 1600×900, missing-outcome/failed-forecast detail at 1600×900, and the 640×480 minimum-size view. Exact local paths, dimensions, and SHA-256 values are in the [test plan](A2_V_TEST_PLAN.md). Automated PNG signature/dimension checks cannot establish whether labels clip or overlap; final human visual acceptance is still required. The 640×480 minimum is retained as a proposal based on responsive layout and automated checks, not claimed human readability.
