# Aetherion A2-V — Chart and Replay Display Specification

**Status: Proposed design only; pending architecture review.** Colors are defaults, not a final library or accessibility policy. The chart renders an already generated and verified replay view; it never forecasts or evaluates.

## Default screen

Show the instrument, model identifier and version, model configuration, research mode, price basis/adjustment policy, forecast origin, selected display range, and a visible provenance warning when retrospective availability is unknown or not independently verified. For the currently specified run, the default range is the full imported history; users may narrow the visible range without changing the model's training window.

| Series / overlay | Default treatment | Meaning |
|---|---|---|
| Actual adjusted close | Blue solid line | Verified imported normalized adjusted-close observations on the model's basis. Label the exact adjustment policy; never label as generic raw closing price. |
| SMA-10 | Orange solid line through the origin; lighter/dotted orange after origin | Trailing actual-data indicator. The post-origin segment uses held-out actuals and is retrospective display-only. |
| SMA-20 | Green solid line through the origin; lighter/dotted green after origin | Same rule as SMA-10. No centered values. |
| Forecast adjusted close | Purple dashed line, forecast points at horizons 1–5 | Predictions from the one fixed forecast origin. The line may connect to the actual origin price, but that h=0 anchor is not a forecast observation or metric row. |
| Forecast origin | Vertical dashed marker | Separates origin-available history from target/evaluation period. Tooltip shows date, actual origin value, and history count. |
| Evaluation period | Light shaded region from the next expected session through horizon 5 | Identifies the five target sessions; shading is not evidence that values were available at forecast time. |

Use both color and line/marker/annotation style so forecast/history and pre-/post-origin indicators remain distinguishable without color perception. Ensure dashed forecast and line weights remain legible on light/dark/high-contrast backgrounds. Do not rely on hue alone.

## Trading-session axis and range

Use a trading-session index derived from the admitted exchange calendar, with date labels/tooltips. Weekends and holidays do not consume session positions. Preserve exceptional closures from the import/calendar identity. If the source lacks a scheduled session, leave an explicit visual gap; never interpolate, carry forward, or compress it so it appears observed. Forecast target points occupy the calendar-derived future session positions even if their actual outcome is missing.

The display range is a view-only inclusive date/session interval. It may affect viewport, axes, and rendering only. It must not recalculate the forecast origin, eligible training observations, moving-average definition, model configuration, result, evaluation cohort, or research fingerprint. Training-window controls, if introduced in a later milestone, are a separate model-input setting and should be displayed separately.

## Trailing moving averages

Calculate SMA-k at session i as the arithmetic mean of the current and preceding `k−1` eligible normalized adjusted-close observations, for k=10 and k=20. Require all k values to be present, positive, and consecutive according to the imported calendar; when the history is short or an expected session is absent, return null until a complete contiguous window is again available. No value is fabricated, forward-filled, centered, or computed using a later observation.

For positions at or before the forecast origin, the moving averages may be shown as origin-available context. For positions after the origin, the values necessarily use evaluation-period actual prices; preserve them only as clearly marked retrospective indicators. Do not pass either series to the forecast model. If the user hides or displays an indicator, forecast content is invariant.

## Tooltips and labels

Hover/selection tooltips should include the calendar session date, series name, exact price basis, value/units, and (where applicable) horizon, forecast origin, model/version, forecast status, and whether an indicator point is retrospective. Forecast tooltips show predicted price and actual/error only after replay completion; they do not imply the actual was known at origin. Missing outcomes show `Not available in imported dataset` (or the precise existing status), never a fabricated value.

The legend and an adjacent comparison table should identify actual, forecast, SMA-10, SMA-20, origin, and held-out range. Make provenance warning text available outside the chart so it is not hidden in a tooltip. The report summary shows per-horizon MAE, RMSE, directional accuracy, coverage, and undefined reasons from the existing evaluation report; do not pool across horizons or infer superiority from one origin.

## Price basis and provenance

Initial supported chart basis is the imported normalized adjusted close (`MarketBar.AdjustedClose` in the historical research boundary) and its explicit `PriceAdjustmentPolicy`. The actual line, SMA inputs, origin anchor, forecasts, and outcome prices all use this exact basis. The chart must not combine raw close with adjusted-close forecasts or re-label unknown adjustment semantics. If the requested model/basis combination is unsupported, fail explicitly.

When `HistoricalResearchMode.Retrospective` is used, display a persistent banner that the evaluation is retrospective, historical availability/retrieval may be unknown, and the replay is not point-in-time verified. Strict mode indicates that existing cutoff enforcement ran while avoiding any claim that source timestamps were independently authenticated. Show import/run fingerprints or links/details in a provenance panel. Unknown remains unknown; operational import time is not rendered as source retrieval time.

## Layout and future interactions

The first screen contains a chart, visible model/dataset identity, a result table, per-horizon summary, and provenance/warnings. Keep line visibility controls, pan/zoom, origin navigation, previous/next session, latest eligible origin, export, and seasonal/irregular overlays as future capabilities only. If implemented later, every origin change revalidates that all target sessions are within the imported dataset and regenerates a separate replay; panning/zooming never initiates model fitting.

The host may use WPF/MVVM or another reviewed UI framework, but view models only bind to the application replay DTO and manage presentation state. The chart library is not referenced from Domain, Analysis, Research, or Application. Do not select a library in A2-V.0; use the [roadmap evaluation](A2_V_ROADMAP.md) as a shortlist and prototype the exact overlay and accessibility requirements before acceptance.

## Visual verification criteria

A future implementation is acceptable when a synthetic deterministic fixture can show: origin at the expected session, exactly five forecast markers, matching actual markers/target dates, no h=0 forecast score, visibly shaded five-session evaluation span, correct adjusted-close unit/label, trailing-only SMA gaps, visibly distinct retrospective SMA tails, no unexplained interpolation, readable tooltips/table values, and a persistent provenance warning in retrospective mode. Rendering tests must not use restricted real-market data.
