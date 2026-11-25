# Aetherion Observation-Domain Design

**Status: A2-V.3 R2 visualization contract implemented; observation-domain forecasting proposal only.** This document records the project owner's decision to separate numerical observation sequences from calendar information. It does not authorize or implement new A1 forecasting behavior.

## Decision and domain boundary

Numerical analysis operates on an ordered, continuous array of valid eligible observations. Calendar dates and missing-session facts are separate indexed metadata; a missing expected session is not a numerical sample. Do not insert nulls, zeros, interpolated values, or carried-forward prices into numerical arrays to represent calendar gaps. Preserve every structurally valid original observation, including irregularities and extreme movements; apply only declared quality/admission rules.

This design does not introduce a second canonical market-data store. A1's imported `MarketBar` and verified import artifacts remain canonical. A2-V's `ForecastReplayObservationSequence` is an immutable analysis/presentation adapter over the replay result, not a financial-data persistence model. Its contiguous `ObservationIndex` maps to the exact original `SessionDate`, normalized adjusted-close decimal, deterministic source-observation identity, data-availability/retrieval/revision provenance, price basis, research cutoff, and eligibility status. Missing expected dates and their reason codes are a separate collection.

The declared exchange calendar remains authoritative for scheduled target dates, exceptional closures, exact outcome joins, and reporting missing expected sessions. It does not supply numerical samples. TensorSpace remains a generic numerical library and has no financial-calendar dependency.

## Implemented A2-V.3 R2 changes

- Replay contract v4 is an additive A2-V DTO adjustment. It carries source and availability metadata for eligible historical price points, strict-cutoff missing-session reasons, an observation-count display range, and up to nineteen preceding eligible observations for MA-20 warm-up. The display schedule expands backward when gaps require it to obtain up to the requested 90 observations; short history uses the available observations.
- `Aetherion.Visualization` adapts eligible values to contiguous indices and preserves the date/provenance mapping. Historical plotted points contain only valid observations; chart quality metadata retains every missing expected session. Targets remain five scheduled dates, each with a separate forecast/outcome status and exact date.
- MA-10/20 use checked decimal arithmetic over complete consecutive eligible-observation windows. Missing calendar dates do not interrupt a window; insufficient observation counts and overflow remain explicit. Held-out actuals are used only for a separately marked display-only continuation; they cannot change pre-origin/origin indicator values.
- Historical overview and forecast detail are two presentations of the same replay and forecasts. The detail view defaults to ten history observations and labels all five target dates. No forecast execution or evaluation is repeated.
- ScottPlot 5.1.59 orientation was checked from its installed XML documentation. `HorizontalSpan` uses horizontal-axis values and shades a vertical region across target x coordinates; `VerticalSpan` shades a y-value range. The legend uses the documented right-edge figure panel outside the data area.
- This refinement does not change A1.7.1 validation, A1.7.2 scheduled-session training windows, A1 artifact schemas/fingerprints, models, model parameters, TensorSpace, historical results, or evaluation definitions.

## Current A1/A2 numerical assumptions

### Training-window and missing-session policy

`PointInTimeTrainingWindowBuilder` enumerates expected calendar sessions from the requested start through origin. With `RejectWindow`, any missing or cutoff-ineligible session rejects the window. With `AllowGapsWithoutImputation`, eligible observations are preserved but current models still validate their required `TrainingSessionSequence`.

`NaiveForecastModel` consumes the last adjusted-close training value. `HistoricalDriftForecastModel` computes one-step returns between consecutive observations but requires the observation dates to match every scheduled session in `TrainingSessionSequence`. `TensorSpaceHarmonicForecastModel` likewise requires the complete calendar session sequence and rejects any history that omits an expected trading session. These are existing v1 semantics and remain unchanged.

### Harmonic coordinates and frequency

The current harmonic adapter constructs a uniform TensorSpace axis with interval one and unit `trading-session`. It converts eligible adjusted closes to doubles at that adapter boundary, fits the configured single frequency, and evaluates at `lastSampleIndex + horizon.TradingDays`. The current default `0.05` therefore means cycles per trading-session index under the current complete-session admission contract. It is not a calendar-time frequency and is not changed by this visualization refinement.

### FFT and annual seasonality

TensorSpace sampled-series and spectrum APIs require a uniform sample interval. When future observation-domain sampling supplies valid observations only, FFT frequencies must be described as **cycles per observation**, with sample interval one observation. Missing sessions compress elapsed calendar time between adjacent numeric samples; therefore a peak at `f` cycles/observation is not automatically `f` cycles/trading-session or a calendar-period effect. Report the date gaps and do not infer annual recurrence from an observation-index spectrum.

Calendar-domain seasonal research must retain actual dates and derive predeclared calendar features (for example month or year boundary) from those dates. A calendar-year effect, a 252-session harmonic, and a frequency in cycles per observation are distinct estimands. A calendar seasonal claim requires repeated calendar-year evidence and an untouched later period; the current short A1.8 series cannot establish recurrence.

## Proposed separately versioned observation-domain forecasting policy

Any future forecasting change needs an explicit new policy and model/configuration identity. Recommended policy identifier: `observation-domain-v1`. It must define, before implementation:

1. Whether expanding/rolling windows count eligible observations or scheduled sessions; minimum sample counts; how the lookback start date is reported; and how missing expected dates are retained as quality metadata.
2. Per-observation strict-cutoff eligibility, including rejection of unknown availability under strict mode. Filtering must not weaken current admission or authenticate provider timestamps.
3. A contiguous sample index `0..N-1` with an immutable index-to-session-date mapping and source provenance. Every model's numerical input is values only; dates are passed only through an explicit separate mapping/forecast-target contract.
4. Model semantics for the origin and horizons. Keep five scheduled exchange-calendar targets and exact date-based actual joins. Define explicitly whether a forecast horizon advances by observation count, scheduled sessions, or both, and preserve the mapping if an expected target observation is absent.
5. For harmonic/FFT procedures, state the sample unit (`observation`), interval, frequency convention, Nyquist bound, missing-date interpretation, and how evaluation coordinates map to scheduled target dates. Keep calendar seasonality separate.
6. A new model version/configuration schema and fingerprints that include the observation policy, data-date mapping, model configuration, and implementation metadata. Do not rewrite or reinterpret existing v1 artifacts.

## Recommended implementation sequence

1. Review and approve the policy and estimand; keep current A1.7.2 v1 runs byte-for-byte and semantically unchanged.
2. Add only a versioned A2 read-model/contract for contiguous eligible observations, date mapping, source identity, cutoff/eligibility, and missing-session metadata. Add synthetic contract and leakage tests.
3. Define observation-count training-window policy and per-model requests in a separate versioned path. Keep calendar target generation and exact-date evaluation unchanged.
4. Implement a new observation-domain baseline/harmonic model identity or model version. Adapt TensorSpace through its existing public APIs; do not copy numerical algorithms into Aetherion or add financial calendars to TensorSpace.
5. Add synthetic regular-versus-irregular fixtures proving valid samples are unchanged, missing dates do not become values, frequencies are labeled cycles/observation, cutoff mutations cannot leak, and five targets map to exact dates.
6. Compare the new policy with existing A1 models on identical origins/targets and matched cohorts, with coverage/failures and provenance limitations reported. Use an untouched later holdout for confirmatory claims.
7. Consider calendar-seasonal analysis as a separate date-based procedure with repeated-year validation; do not reinterpret an observation-index FFT peak as annual seasonality.

## Scope and limitations

Implemented changes are limited to replay read-model v4, visualization preparation/rendering, synthetic regressions, and documentation. No A1 training-window behavior, A1 fingerprint/artifact, forecast model, TensorSpace code, frequency, target schedule, or historical result changed. Chart/renderer compatibility remains Windows x64/.NET 10 only. Rendered PNGs require human visual inspection; automated signature/dimension checks do not establish visual acceptance. A2-V.4 remains out of scope and gated on review.
