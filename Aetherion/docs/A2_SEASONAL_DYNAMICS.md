# A2 Annual and Calendar Seasonality

**Status: Hypotheses and validation requirements only.** A2.0 does not fit an annual component or execute a seasonal experiment.

Seasonal analysis remains calendar-domain research in the reconciled design sequence. Preserve actual dates, calendar years, exchange sessions and declared closures; never use compressed short-term observation-index frequency as a substitute for annual calendar periods. Seasonal work is proposed after the short-term configurable transformation, fit and validation foundation; A2.3 retains its original identity.

## Research question

Do calendar-aligned seasonal effects provide reproducible information beyond short-term price history and the existing naive/drift baselines?

Possible hypotheses are: (1) predeclared month-of-year returns differ consistently across years; (2) predeclared year-end/beginning-of-year windows exhibit repeatable return behavior; (3) a calendar-seasonal feature improves later forecasts beyond short-term history; and (4) the effect is stable across independent instruments. Each can be falsified: signs may vary across years, later-year performance may disappear, a seasonal feature may add no matched-cohort error improvement, or instruments may disagree.

| Hypothesis | Predeclared test | Possible negative result |
|---|---|---|
| Month-of-year return effects recur. | Compare the chosen per-month return summary year by year across complete development years; hold out whole later years. | Monthly direction/magnitude changes across years or does not recur in held-out years. |
| A year-end/beginning-of-year window differs from other periods. | Compare a calendar-frozen event window with the rest of the year in each independent year, using the same return definition. | Effects are concentrated in one year, reverse direction, or disappear in later years. |
| Seasonal information adds forecasting value beyond short-term history. | Freeze the seasonal estimate on development years and compare it with the short-term baseline on the same origin/target matched cohort in later years. | No matched-cohort MAE/RMSE improvement, lower coverage, or no repeat across instruments. |
| A seasonal pattern generalizes across instruments. | Repeat the same calendar definition and locked protocol on independently selected instruments, reporting each instrument and the common cohort separately. | Signs differ materially or pooled appearance is driven by one instrument. |

## Definitions before looking at outcomes

- Prefer adjusted-price returns or changes for seasonal comparisons, not only trending price levels. State whether simple or log return is used and how gaps and adjustment revisions are handled.
- Define month/year windows by the actual instrument calendar and session dates. Treat calendar-year boundaries, leap years, holidays, and exceptional closures explicitly. Trading sessions per year vary; do not map every year to an assumed identical 252 observations.
- Predeclare any event window (for example, a set of sessions around year-end), its calendar anchoring, and the number of sessions on each side. Do not search many windows and report only a favorable one.
- Report year-by-year distributions and direction, not only an aggregate seasonal mean. Distinguish a recurrent calendar effect from a single unusual year or a long-term price trend.

## Data requirements

One year supplies one annual realization and cannot establish recurrence. Two years provide only two annual repetitions and are inadequate for a strong seasonal conclusion. For exploratory recurrence work, require at least five complete development years per instrument and reserve at least two subsequent complete years untouched for confirmation; prefer ten or more development years and multiple independently selected instruments. These are design floors, not guarantees of statistical power. Missing source years, incomplete calendar coverage, unverified data vintages, and instrument selection must be reported.

Separate years are useful replication and holdout units, but must not be assumed statistically independent: adjacent years can share market regimes, serial dependence, and common shocks. Report year-level variation and use any later inferential method only after its dependence assumptions and resampling unit are predeclared.

The A1.8 SPY series covers approximately two years and its holdout has already been inspected. It is suitable only for limited exploration, not confirmation of annual recurrence or fresh selection of a seasonal model. Do not commit the raw series or use it absent authorized local access.

## Analysis and validation sequence

1. Freeze the instrument universe, source/adjustment policy, calendar, annual definition, transforms, benchmark, development years, and final later-year holdout.
2. Describe the data and returns by year; inspect whether effects persist across years, not merely across many daily observations within one year.
3. Build any seasonal estimate using development years only. Consider leave-one-year-out diagnostics and show sensitivity when one year is removed.
4. Freeze the seasonal estimate and compare against a short-term-only baseline on identical forecast origins/targets and the A1.4 matched cohort. Report per-model and seasonal-model coverage, failures, undefined metrics, MAE/RMSE, directional accuracy, and relative MAE versus actual naive.
5. Evaluate once on whole untouched later years. If the model or seasonal definition changes after seeing those outcomes, a new later holdout is required.
6. Replicate on independent instruments. Do not pool daily observations as if annual repetitions were independent.

## Why a 252-session sine wave is insufficient

A fitted sine wave with a period near 252 trading sessions assumes a stable annual oscillation, constant phase/amplitude, and a suitable stationary representation. It ignores that calendar years contain varying numbers of exchange sessions and that annual patterns may be localized to specific months or events. Two years cannot establish persistence, and one sinusoid can fit trend or incidental variation. Annual-seasonality claims must therefore use calendar-aware repeated-year evidence and a future holdout, not a single fitted frequency.

## Integrity and interpretation

Seasonality is a hypothesis, not a known property of markets. Report negative or sign-changing results. A statistically or descriptively recurring return pattern would still not demonstrate tradability: execution, turnover, costs, liquidity, taxes, and portfolio construction are outside this track. Historical adjusted-price files may contain later corporate-action revisions; retrospective calendar alignment does not prove what was available at the time. Strict/retrospective provenance rules remain as defined by A1.