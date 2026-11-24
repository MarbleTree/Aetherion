# A1.7.2 Historical Research Evaluation

## Forecast origins and targets

The fixed horizons are 1, 2, 3, 4, and 5 imported-calendar trading sessions. Origin and target dates use the calendar identity and exceptional closures recorded in the verified import; no default calendar substitution is allowed. Unsupported calendar dates or gaps remain explicit. No future target value is admitted to a training window, and no missing session is interpolated.

Strict mode delegates cutoff and window selection to the accepted A1.2 walk-forward engine. Retrospective mode is isolated and filters training by session date `<= origin`, retaining null availability without synthesizing timestamps. It remains vulnerable to later revisions or corporate-action adjustments embedded in a historical adjusted-price series.

## Model-specific coverage

Each model/horizon result reports eligible origins, forecast attempts, successes, scoreable forecasts, missing outcomes, model failures, other forecast failures, and metric statuses. Failures are retained; they are not silently dropped from coverage. Model-specific metrics use that model's own scoreable rows and are descriptive only.

The requested metrics reuse A1.4 semantics:

- MAE and RMSE on positive adjusted-close values, retaining A1.4 precision and numeric protections.
- Directional accuracy relative to the origin adjusted close, with the declared tie policy.
- Relative MAE versus the naive baseline using only pairwise matched scoreable observations and the declared zero-denominator policy.

No epsilon denominator is introduced. Empty cohorts, a zero naive MAE denominator, unavailable baseline, rejected policy, or numeric failure remain explicitly undefined/unavailable with a reason; none is replaced by zero.

## Common three-model cohort

For each horizon, the common cohort is the intersection of scoreable `(origin session, target session)` pairs for `baseline.naive`, `baseline.drift`, and `tensorspace.harmonic`. All three matched results are recomputed by the existing A1.4 evaluator from exactly those rows. This addresses unequal model-specific failures/coverage; each model's independent coverage remains visible alongside the common-cohort count.

When the intersection is empty, all matched metrics are undefined and no model ranking is produced. Otherwise, differences describe forecast error on a shared sample only. No model is assumed superior, and unfavorable results must be reported as measured.

## Interpretation limits

The report distinguishes strict cutoff enforcement from proof of the supplied historical availability claims. Imported CSV timestamps/revision IDs are not independently authenticated. Retrospective mode makes no historically executable information-set claim. Historical adjusted prices can contain later corporate-action or vendor revisions; survivorship/selection bias, calendar/source limitations, small samples, transaction costs, slippage, liquidity, and execution are not resolved here.

No portfolio or trading strategy is evaluated. Forecast accuracy is not profitability evidence, a buy/sell signal, or investment advice. The current authorized-data status is pending: the repository's end-to-end fixtures are generated synthetic test data, not genuine market observations.
