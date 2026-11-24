# A1.6 Synthetic Validation Scenarios

All scenarios are version `1.0`, positive-price synthetic adjusted-close sequences on sessions produced by the configured US equity trading calendar. The standard suite has 180 sessions, origins every five trading sessions, horizons 1/5/10, expanding history with a 60-observation minimum, and an evaluation-as-of of `2025-01-01T00:00:00Z`. Unless stated otherwise, origins span session indices 70 through 120 (11 origins). No scenario tunes a model on its evaluation period.

## V1 — `constant-price`

- **Generator:** adjusted close is exactly 100 for every session.
- **Purpose/acceptance:** naive forecasts equal every future value; naive MAE/RMSE are exactly zero. Drift behavior is checked against its implementation contract. Harmonic output is measured and must remain finite or be represented by an explicit forecast failure. Relative MAE uses the existing zero-naive-denominator policy.
- **Analytical baseline check:** passed. Harmonic results are not assumed to be exactly 100.

## V2 — `linear-trend`

- **Generator:** `price[i] = 100 + 0.1 * i`.
- **Purpose/acceptance:** compare all three models at each horizon on the same eligible origins; independently verify the naive error of `0.1 * horizon`. Drift is independently checked using its documented compounded return contract. Longer horizons remain separate observations.
- **Analytical baseline check:** passed.

## V3 — `harmonic-signal`

- **Generator:** `100 + 0.02 * i + 3 * cycle[i mod 20]`, with a fixed 20-sample cycle table representing frequency `0.05` cycles/session.
- **Purpose/acceptance:** measure the fixed-frequency TensorSpace model on a positive signal with known trend and harmonic component. All forecasts are generated before outcomes are evaluated; no evaluation-period tuning is performed.
- **Analytical baseline check:** not applicable; this scenario measures model behavior without asserting superiority.

## V4 — `regime-change`

- **Generator:** pre-change path `100 + 0.08 * i` through index 89; beginning at index 90, the path reverses with slope `-0.1` from the continuous level 107.2.
- **Purpose/acceptance:** the change session is explicit in the report, and forecast errors across the pre/post-change observations are measured without exposing the future regime label to fitting.

## V5 — `deterministic-noise`

- **Generator:** positive recursive price path starting at 100, adding drift `0.02` and an integer noise sample from `-0.1` through `0.1`. Samples use the specified `xorshift64star-v1` integer transition and multiplier; default seed is `20240617`.
- **Purpose/acceptance:** repeated seeds reproduce identical snapshot fingerprints; a changed seed changes the data. Comparisons use matched eligible observations and do not assume any model wins.
- **Seed override:** permitted only for this scenario and must be nonzero.

## V6 — `missing-availability`

- **Generator/policies:** origins start at index 15 (22 origins); rolling 80-session window, minimum 60, and `AllowGapsWithoutImputation`. Market sessions 35/36 are absent; training observation 85 is available only at the close of session 95; observation 100 has unknown availability. Outcome 95 is absent; outcome 90 is delayed until `2025-01-02T22:00:00Z`; outcome 91 has unknown availability. Evaluation-as-of remains `2025-01-01T00:00:00Z`.
- **Purpose/acceptance:** missing sessions are not imputed; delayed and unknown training bars are excluded at affected cutoffs; insufficient-history/model failures remain visible; unavailable outcomes remain unscored. Empty common cohorts remain unavailable, not zero-error results.

## Shared acceptance behavior

The fixed suite uses the same three models, calendar, forecast origins, horizons, and evaluation rules within each scenario. Scenario-specific windows are explicit and included in the report. Tests check positive prices, trading-session dates, fixed generator outputs and seed sensitivity, analytical baseline expectations, future-price mutation invariance at every origin with a usable cutoff, delayed and unknown historical-price mutation at each applicable origin, training cutoff eligibility, target calendar mapping, evaluation-as-of isolation, artifact validation, and common-cohort accounting.

For a selected origin, future mutation affects only sessions strictly after it; only that origin's outputs are compared. Delayed/unknown candidates must be historical and inside the configured training-window date range. Each category is mutated separately, availability provenance is retained, and the evaluation outcome snapshot is not changed. If no post-origin adjusted-close exists for an eligible origin, that origin is skipped with a reason and the required point-in-time check is Inconclusive. In the missing-availability scenario, a delayed bar or unknown-availability bar must be found at at least one eligible origin; otherwise the required category makes the check Inconclusive. Non-applicable categories are marked as such only for scenarios that do not declare that data condition.

The check detail reports eligible origins, future/delayed/unknown mutation origin counts and sessions, distinct skipped origins and skip reasons, model/horizon forecast comparisons, and mismatches. Integration tests inject only test-scoped forecast behavior to prove that a future-reading regression fails and that an earlier-origin comparison does not fail merely because later-origin training can legitimately change.
