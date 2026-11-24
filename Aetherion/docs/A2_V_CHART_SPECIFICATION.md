# Aetherion A2-V — ScottPlot Headless Chart Specification

**Status: Architecture accepted; proposed for future A2-V.3 and not implemented.** This is a specification for `Aetherion.Visualization`, not a desktop/web UI. It consumes a completed, verified replay view and does not forecast, evaluate, repair, impute, or choose model parameters. See [architecture](A2_V0_ARCHITECTURE.md) and [replay contract](A2_V_REPLAY_SPECIFICATION.md). Accepted V0-R5 sets the default chart range to 90 historical sessions plus five evaluation sessions.

## Rendering technology and defaults

Use the ScottPlot 5.x **core** package for headless PNG generation. Proposed initial central pin: `ScottPlot 5.1.59`, subject to package/license/native asset validation before implementation. Use `ScottPlot.Plot` and save a PNG without creating a WPF/WinForms/Avalonia control, display server, or window. Do not add UI packages or references outside `Aetherion.Visualization`.

| Setting | Initial default |
|---|---:|
| Output | PNG |
| Dimensions | 1600 × 900 pixels |
| Visible historical range | Most recent 90 admitted trading sessions, independently of training history |
| Forecast horizon | Five trading sessions (horizons 1–5) |
| Moving averages | SMA-10 and SMA-20 |
| Model lines | All existing models produced by the verified A1.7.2 fixed-trio run, unless an explicit visibility list is supplied |

Make chart title, output path, width/height, display window, visible models, series visibility, MA periods, and colors/styles configurable. Chart options are presentation state: they cannot change training input, origin, indicators' underlying values, evaluation, or research fingerprint. Reject invalid dimensions/windows rather than silently defaulting.

## Required visual content

Title/subtitle or adjacent report information includes instrument symbol and stable identity, selected model identity/version/configuration, training-window policy and count, origin, exact price basis/currency/adjustment policy, research mode, and provenance warning. Legend distinguishes:

| Series/overlay | Default appearance | Semantics |
|---|---|---|
| Actual adjusted close | Blue solid line with actual markers | Verified imported normalized adjusted close on the model's exact basis; never label simply “close” when adjusted. |
| MA-10 | Orange solid pre-origin; lighter/dotted after origin | Trailing actual-data SMA. Post-origin segment uses held-out actuals and is clearly marked retrospective/display-only. |
| MA-20 | Green solid pre-origin; lighter/dotted after origin | Same trailing-only and post-origin retrospective semantics. |
| Forecast price | Purple dashed line and distinct markers; one distinguishable palette/style per visible model | Horizons 1–5 from the same origin. May connect to the actual origin price as a visual anchor, but h=0 is not a prediction, result row, or score. |
| Forecast origin | Vertical dashed marker | Divides origin-available history and evaluation interval; include origin date/history count. |
| Evaluation period | Light shaded region from target 1 through target 5 | Marks the evaluation interval; not a claim that data was known at origin. Missing target outcomes remain visibly missing. |

Use color and line/marker/annotation style together. Do not rely on hue alone; preserve readability in monochrome/high contrast and use accessible contrast/line weight. With multiple forecasts, ensure all three models remain distinguishable while actual, indicators, origin and targets remain legible.

## Session coordinates, display range, and indicator values

Use trading-session-based horizontal coordinates, not elapsed calendar-day spacing: an integer/ordinal session coordinate with human-readable date ticks is the initial design. Weekends/holidays consume no positions. Use the same calendar identity/version that mapped research targets. A genuinely absent expected session is a visible gap; never interpolate, carry forward, or compress it to look observed. Forecast target coordinates come from the expected calendar sessions even when actual outcomes are missing.

Display range defaults to the last 90 admitted sessions and may include the forecast period. It affects only visible x-range and labels. Compute/obtain SMA values from the full required admitted series before clipping to the display window; do not restart an MA at the left edge. SMA-k at session i is the mean of current and previous k−1 consecutive valid adjusted-close observations, with k=10 or 20. Require a complete valid window; return unavailable where there is not one. Never center, fill, or use future values for a historical point. Mark every post-origin moving-average point as retrospective because it consumes held-out actuals. Indicators are not model inputs.

ScottPlot coordinates are floating point. Convert validated decimal financial values to `double` only at the rendering boundary; preserve canonical decimals for all computation, CSV/JSON, labels, and evaluation. Do not derive a metric, source value, or precision-sensitive tooltip from chart coordinates. Rendering may be visually approximate at sub-pixel scale; numerical outputs may not be.

## Labels, provenance, and outputs

Trading dates appear on the x-axis and in point details. Price axis labels include currency when known and exact basis/adjustment policy. A comparison table/CSV holds exact decimal prediction, actual, errors, horizon, session date, model/version, and outcome status; a plotted visual point is not a replacement for that table. Missing outcome is explicit, never zero. Summary reports use existing A1.7.2 per-model/per-horizon MAE, RMSE, directional accuracy, relative MAE, coverage, failures, and undefined reasons; do not pool horizons or imply superiority from one origin.

Retrospective mode displays a prominent persistent warning: historical availability/retrieval may be unknown; this replay is not point-in-time verified. Strict mode may state that existing cutoff enforcement passed but must not claim external authentication of timestamps. Show A1 import/run identifiers and fingerprints or include them in the adjacent report/manifest. Never display conversion/import/run time as source retrieval time.

The renderer writes PNG only. Numerical outputs are produced by application/export components, not reconstructed from chart values. The output bundle, no-overwrite publication, and manifest are defined in the [CLI specification](A2_V_CLI_SPECIFICATION.md).

## Headless/runtime and determinism requirements

No desktop, windowing, web, or interactive control dependency is required. ScottPlot's core package uses SkiaSharp/HarfBuzz/native assets. Verify native runtime dependencies and fonts for every published RID/container before release; the package's Linux no-dependencies variant still depends on standard system runtime libraries. Record ScottPlot and relevant native-package versions, OS/RID, runtime, font/render configuration, dimensions and chart settings in the manifest.

Equivalent inputs/configuration must produce equivalent chart series/data mapping and deterministic numerical artifacts. Do not require byte-identical PNGs across OSes, native versions, fonts, or renderer versions. Tests assert chart data/configuration/semantic annotations; use a limited image smoke test rather than brittle pixel-perfect golden baselines unless the environment is fully pinned.

## Verification criteria and future work

Synthetic deterministic fixture should verify: correct 90-session display default; correct exact calendar target coordinates; five forecast points and no scored origin anchor; three-model style distinction; origin marker and five-session shading; adjusted-price/currency labels; gaps/no interpolation; SMA periods, start-up gaps, and visibly distinct retrospective tails; missing outcomes; persistent retrospective warning; and output dimensions/path. No restricted real Yahoo dataset in fixtures.

Candlesticks, FFT/local spectra, harmonic decomposition, seasonality, residuals, rolling accuracy, regime/irregularity plots, interactive controls, desktop, and web output are future work and are not implemented or specified as acceptance gates here.
