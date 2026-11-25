# Aetherion A2-V — ScottPlot Headless Chart Specification

**Status: A2-V.3 implemented; review requested.** `Aetherion.Visualization` consumes a verified `HistoricalForecastReplayResult`; it does not forecast, evaluate, repair, impute, or choose model parameters. It has no desktop/web UI. See [architecture](A2_V0_ARCHITECTURE.md), [replay contract](A2_V_REPLAY_SPECIFICATION.md), and [test plan](A2_V_TEST_PLAN.md).

## Package and runtime validation

The centrally managed dependency is ScottPlot `5.1.59`. NuGet metadata provides a `net10.0` asset and MIT licensing. The restored package graph is ScottPlot `5.1.59`, SkiaSharp `3.119.0`, SkiaSharp.HarfBuzz `3.119.0`, HarfBuzzSharp `8.3.1.1`, SkiaSharp.NativeAssets.Linux.NoDependencies/macOS/Win32 `3.119.0`, and HarfBuzzSharp.NativeAssets.Linux/macOS/Win32 `8.3.1.1`. NuGet metadata for the selected managed and native packages declares MIT; the inspected ScottPlot package notices include third-party attribution. Distributed binaries must preserve applicable license and notice files. ScottPlot and its dependencies are referenced only by `Aetherion.Visualization`.

Headless rendering was restored, built, and smoke-tested on Windows x64 under .NET 10 using ScottPlot `Plot.SavePng`; no window, display server, or UI package is required. Linux, macOS, other RIDs, and published/container deployments have **not** been runtime-verified. In particular, SkiaSharp's Linux no-dependencies asset still requires platform C runtime/loader libraries, and system fonts are not pinned. Do not claim compatibility outside the verified Windows environment until a RID-specific smoke test is added.

## Defaults and supported options

| Setting | Default | Validation |
|---|---:|---|
| Output | PNG | `.png` extension; existing paths are rejected |
| Dimensions | 1600 × 900 | Width 640–4096; height 480–2160; at most 8,000,000 pixels |
| Visible historical interval | 90 scheduled sessions through origin | May be shortened; cannot extend beyond replay's requested display interval |
| Evaluation interval | Exactly five scheduled sessions | Coordinates remain fixed even when outcomes are missing |
| Moving averages | SMA-10 and SMA-20 | Fixed supported periods; visibility is configurable |
| Forecasts | Naive, historical drift, TensorSpace harmonic | Fixed A1.7.2 trio; visibility is configurable without re-running research |

Options validate dimensions and total pixel allocation, concise title text (at most 80 characters), model identifiers, colors (`#RRGGBB`), line patterns, markers, and sizes. At least one visible series must contain a numerical point. Only visible forecast models need pairwise distinction, and they must remain distinguishable without color: line patterns distinguish them when markers are disabled; marker differences count only when markers are enabled. A single available forecast point gets a visible fallback marker even if its configured marker is disabled. Visible historical/post-origin SMA segments use different line patterns, in addition to the lighter post-origin color. Unsupported/custom MA periods are rejected; there is no silent expansion past history supplied for display. Options only change presentation and never alter replay forecasts, outcomes, evaluation, A1 artifacts, or A1 research fingerprints.

The rendered image uses a concise title and compact subtitle for symbol/exchange, exact origin, price basis/adjustment/currency, requested training policy, and actual invoked observation count. The retrospective/strict provenance warning remains prominent. Detailed source metadata, training eligibility/execution details, all model versions/configurations, provenance limitations, and fingerprints remain in structured chart/render metadata. The legend is inside the chart area to preserve plotting space.

## Session coordinates and gaps

Horizontal coordinates are integer ordinals over the exact ordered scheduled sessions in the replay's declared calendar identity/version. The renderer does not derive a calendar or allocate coordinates to weekends, holidays, or exceptional closures. Replay schema v3 adds the ordered `ScheduledHistoricalSessions` list because the previous v2 counts and observations alone could not reproduce missing-session coordinates or exceptional closures without guessing; this is additive to the A2-V replay contract and does not change A0/A1 schemas or fingerprints.

The default view is 90 scheduled historical sessions through origin plus the five target sessions. Replay supplies 19 scheduled pre-display warm-up sessions for SMA-20 when available. The renderer separately retains the requested display start, requested warm-up start, and first eligible observation; a requested boundary is not evidence that a price exists there. Missing expected history and target outcomes remain `null` at their scheduled coordinates. No interpolation, carry-forward, or compression occurs. Axis tick labels use exact session dates (ISO `yyyy-MM-dd`); unscheduled days have no coordinate.

Axis-label density is selected from image width and visible session count with conservative minimum pixel separation. Dense labels near the origin/evaluation interval are omitted; the origin remains identified by its exact-date vertical-line annotation. Omitted labels never alter the exact target-date/ordinal mapping in chart data. Evaluation tick labels are added only when they have sufficient pixel spacing.

## Trailing moving averages

SMA-10 and SMA-20 are calculated with checked decimal arithmetic on the ordered actual adjusted-close series before clipping to the visible range. A post-origin SMA segment may include the valid origin SMA as a display-only visual anchor only when both the origin and immediately following scheduled-session values are available. The anchor is an existing historical indicator value, not an evaluation observation or forecast; missing sessions are never bridged. A missing first post-origin SMA suppresses the anchor. Mutating held-out prices cannot change pre-origin/origin SMA values. Indicators are not model inputs.

Decimal financial values remain decimal through data preparation. Conversion to `double` occurs only when ScottPlot series are submitted. Rendered coordinates are never used to derive numerical results.

## Chart content and research integrity

- Actual normalized adjusted close: blue solid line with markers; held-out actual outcomes are display-only.
- SMA-10: orange; SMA-20: green. Post-origin segments are lighter/dotted and separately labeled.
- Forecasts: exactly five target coordinates per model; distinct model colors, patterns, and marker shapes. Failed or unavailable forecasts remain gaps; no zero is substituted. No horizon-zero forecast point/score is added.
- Origin: dashed vertical line with exact origin date. Evaluation interval: light shade across target session cells, independent of outcome availability.
- Title/labels: symbol, stable instrument ID, exchange, currency, normalized adjusted-close basis, adjustment policy, origin date, research mode, training policy, actual invoked training interval/count when available, source retrieval/availability/calendar metadata, and the limitations below.
- Retrospective charts prominently state that historical availability is not point-in-time verified. Strict charts state that cutoff enforcement does not independently authenticate provider timestamps. All charts state that a single-origin replay is descriptive and is not evidence of forecast superiority or profitability.

The renderer-independent chart data and render result expose replay-request, historical-import, and historical-research fingerprints; model names/versions/configurations; authoritative training metadata including eligibility and execution statuses; provenance limitations; and a deterministic chart-data fingerprint. Render metadata separately records path, PNG SHA-256, dimensions/effective display configuration, ScottPlot/native package versions, OS, runtime/RID, font configuration, and diagnostics. PNG byte equality is not required across operating systems, fonts, native libraries, or renderer versions.

Dependency metadata distinguishes managed assembly versions, resolved NuGet package versions, active-OS native asset package versions, and native runtime versions. Resolved package versions come from the application's `.deps.json` graph. Missing package-resolution metadata and native runtime versions not exposed by the managed API are explicitly recorded as `unavailable`; managed/package versions are never inferred as native runtime versions.

## Publication behavior and example

The destination directory must already exist. Rendering stages to a unique temporary PNG in that directory, validates the PNG signature and dimensions, hashes the staged bytes, then uses a no-overwrite move. Cancellation before publication and render/validation errors leave no destination PNG; staged files are cleaned. The renderer does not modify existing A1 imports or research artifacts. The full A2-V output bundle, manifest, and CLI publication workflow remain A2-V.4 scope.

```csharp
HistoricalForecastReplayResult replay = await replayWorkflow.ReplayAsync(request, cancellationToken);
ForecastReplayChartData chartData = new ForecastReplayChartDataBuilder().Build(replay);
ForecastReplayChartRenderResult rendered = new ScottPlotForecastReplayRenderer()
    .Render(chartData, outputPngPath, cancellationToken);
Console.WriteLine($"{rendered.OutputPath} {rendered.PngSha256}");
```

The generated demonstration uses only synthetic CSV fixtures; no Yahoo market data is used. It is an implementation smoke test, not evidence of model quality or profitability.
