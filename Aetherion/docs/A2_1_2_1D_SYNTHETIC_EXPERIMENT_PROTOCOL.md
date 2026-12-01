# Aetherion A2.1.2.1d — Frozen Synthetic Experiment Protocol

**Protocol status:** Frozen before execution. The measured result record is separate in [scientific results](A2_1_2_1D_SCIENTIFIC_RESULTS.md). This is validation-only synthetic research; it makes no real-market, forecast, trading, or transformation-ranking claim.

## Fixed controls and admission

All scientific fixtures contain 190 positive normalized adjusted-close observations for a synthetic-only NYSE instrument, use the accepted `us-equity/1.0` calendar, and declare the exceptional closure 2023-04-03. Dates start 2023-01-03 and advance through `UsEquityTradingCalendar.NextTradingSession`; holidays and the declared closure are not observations. Each imported row carries deterministic availability `22:00:00Z` on its session date and a versioned synthetic revision ID. Those timestamps are controlled fixture metadata, not authenticated historical market availability.

The principal study uses the actual historical import workflow and verified artifact store, then strict point-in-time preflight and the controlled E01-E04 runner. For each fixture, scheduled origin indices are exactly `129, 139, 149, 159, 169, 179, 189` (zero-based candidate ordinals 0-6), with the rolling fitting support `originIndex-125..originIndex` (126 observations) and exact E01/E02/E03/E04 warm-up 0/1/2/4. The primary realized cohort is the complete four-way successful subset; pairwise cohorts stay supplementary. A separate retrospective run uses the same fixed source without availability evidence to validate the null-cutoff compatibility path. The exact 195-session fixture, including five prospective target dates, is frozen in `scripts/a2_1_2_1d_expected_sessions.txt` (SHA-256 `cc6df2d31cfaf33ca5bf942f68555d492db4d6e5173ad6125b0805b43390aae6`) and independently compared with actual preparation mappings. No controls or schedules will be changed after observing results.

## Frozen fixture definitions (v1)

For index `i=0..189`, formulas below produce normalized adjusted-close decimal values. Every result is rounded to six decimal places, midpoint-to-even, only where `round6` is written. Exact decimal arithmetic is used for integer/ramp/event terms. Trigonometric terms are evaluated as `Math.sin`/`Math.cos` in binary64, then the complete stated trigonometric component is rounded once using midpoint-to-even to six decimal places; the resulting decimal source CSV values are authoritative. `pi` is the binary64 constant supplied by the generating runtime. No generated value may be clipped or made nonpositive.

| ID | Frozen family and formula | Parameters / event coordinates |
|---|---|---|
| S01 | Constant: `100` | Base 100 |
| S02 | Increasing ramp: `100 + 0.25*i` | Increment +0.25/observation |
| S03 | Decreasing ramp: `180 - 0.25*i` | Increment -0.25/observation |
| S04 | Alternating: `120 + (i even ? 2 : -2)` | Levels 122/118 |
| S05 | Single periodic: `120 + round6(4*sin(2*pi*i/20))` | Period 20 observations, amplitude 4 |
| S06 | Multiple periodic: `130 + round6(3*sin(2*pi*i/18) + 2*cos(2*pi*i/7))` | Periods 18/7; amplitudes 3/2 |
| S07 | Isolated signed spikes: `130 + (i=150 ? 40 : i=160 ? -30 : 0)` | Positive event at 150, negative event at 160 |
| S08 | Persistent level shift: `120 + (i>=150 ? 8 : 0)` | +8 from index 150 onward |
| S09 | Reversal: `110 + 0.25*min(i,150) - 0.25*max(i-150,0)` | Slope +0.25 through 150, then -0.25 |
| S10 | Trend plus periodic: `120 + 0.10*i + round6(2*sin(2*pi*i/16))` | Trend +0.10; period 16; amplitude 2 |
| S11 | Periodic plus irregular: `125 + round6(3*sin(2*pi*i/20)) + irregularCents(i)` | Period 20; xorshift seed `0xD1D1D1D1`; irregular cents in [-10.00,+10.00] |
| S12 | Mixed trend/periodic/irregular/events: `110 + 0.08*i + round6(3*sin(2*pi*i/18)) + irregularCents(i) + event(i)` | Seed `0x1D0A11CE`; signed event +12 at 150, -8 at 163 |
| S13 | Fixed-seed irregular: `140 + irregularCents(i)` | Seed `0xA21D1D1D`; irregular cents in [-3.00,+3.00] |

`irregularCents` is a fully specified xorshift32 stream: starting at the listed nonzero unsigned 32-bit seed, update `x ^= x << 13; x ^= x >> 17; x ^= x << 5`, masking to 32 bits after each update; map each resulting unsigned word to `(x mod 2001)-1000` cents for S11/S12 or `(x mod 601)-300` cents for S13. It is not a framework RNG and does not reset within a fixture. Stable generator identifier: `aetherion.a2.synthetic.xorshift32.v1`.

The content fingerprint is lowercase SHA-256 over UTF-8 bytes of `aetherion.a2.synthetic-fixture.v1\n`, then one LF-terminated row per source observation: `fixtureId|index|yyyy-MM-dd|price formatted 0.000000 invariant\n`. It binds fixture identity, order, date map and exact source decimal value.

## Independent reference and comparisons

The reference implementation is validation-only Python standard library code. It first converts authoritative source decimals to binary64 at the accepted numerical boundary. For SMA it represents those binary64 inputs exactly with `Fraction.from_float`, sums and divides the exact rationals, and rounds the mean once to binary64. It independently computes endpoint residual `source endpoint - transformed output`; first differences from exact binary64 operands; second differences from the exact raw three-point stencil `x[t]-2*x[t-1]+x[t-2]`, with only the final stencil result rounded; exact-rational means, RMS and population standard deviation (`n`, not `n-1`); and mean absolute magnitudes. RMS and standard-deviation square roots are converted only at the declared final binary64 boundary. This precision is validation-only and is not a production numerical algorithm. The oracle does not import or call Aetherion/TensorSpace numerical code, and second differences are never calculated from rounded first differences.

Paired references match exact original endpoint indices/source rows/dates. Roughness is `RMS(first differences)`; roughness ratio is transformed/Identity RMS, with an exactly-zero Identity denominator undefined; reduction is `1-ratio` and remains unclamped. Net-change difference is transformed minus Identity. Direction classes independently use each signal's adjacent levels and the accepted policy `absTol=0`, `relTol=1e-10`, `tau=relTol*max(abs(a),abs(b))`: delta greater than tau is Up, less than negative tau is Down, otherwise Flat. The full row-reference/column-transformed 3x3 contingency matrix is counted.

The predeclared numeric check is `abs(actual-reference) <= 1e-10 + 1e-11*max(abs(actual),abs(reference))`; this applies only to finite floating-point values. Counts, statuses, configuration order, source rows, dates, support coordinates, eligibility, event indices, undefined denominators, and identities are exact. No tolerance is widened after execution. Mathematical equivalence is distinguished from TensorSpace's finite-precision operation order and single-rounding second-difference convention.

**Validation draft correction:** An initial smoke-reference draft had reversed the residual sign. The accepted transformation contract is input endpoint minus transformed output. That smoke result was discarded, the oracle was corrected before the full study, and all frozen fixtures/controls remained unchanged. The final independent run reports no numerical discrepancies within the predeclared tolerances.

Cross-origin mean/min/max are independently rebuilt with equal origin weight over only defined values, while expected coverage denominators retain excluded, failed, and undefined origins. Complete-configuration summaries admit values only when the whole configuration execution succeeded. The primary four-way cohort and each supplementary pair remain distinct. No p-values, confidence intervals, independence assumptions, ranking, or optimization are calculated.

## D01-D05 origin interpretation plan

- **D01 (S01-S03):** verify constant preservation/zero residual/zero changes and undefined zero-denominator roughness; verify ramp slope preservation, zero second changes, equal endpoint net change, and SMA residual offset `m*(w-1)/2` (positive and negative `m`).
- **D02 (S04-S06):** compare local movement, paired direction, residual, and net-change behavior. The period/window relationship is known from fixture formulas, not discovered by Aetherion. Even SMA-2 and odd SMA-3/SMA-5 behavior is interpreted at the causal right endpoint.
- **D03 (S07-S09):** inspect the known spike/shift/reversal coordinates and the trailing-window response without shifting outputs or adding event metrics/detectors.
- **D04 (S10-S13):** retain separate movement, direction, net-change, residual magnitude/sign and origin variation; explicitly note where these measures disagree.
- **D05 (all fixtures):** summarize the seven frozen origins per fixture, the primary realized cohort and supplementary pairs. Origins overlap and are dependent; no inferential statistics are valid here.

## Resource profile protocol

Use one fixed 630-observation deterministic synthetic source and the same controls/calendar/admission. Profile candidate indices are consecutive from 129, so P01/P02/P03/P04/P05 have respectively 10/50/100/250/500 candidates, all four configurations eligible, and maximum attempts 40/200/400/1,000/2,000. The production hard ceiling is 2,000 candidate origins and 8,000 configuration attempts; P05 is the largest requested measured profile, not a measurement of that ceiling. Scientific controls, fit/warm-up and strict admission are unchanged. Run Release without debugger; one unmeasured warm-up followed by three measured repetitions per profile. Prefer a fresh process for each profile. Record stage Stopwatch durations and `GC.GetTotalAllocatedBytes` deltas, full-GC managed heap observations, sampled process working set, retained result heap delta estimate, actual retained series-value/mapping/diagnostic/warning/aggregate counts, and candidate/eligible/attempted counts. The retained-heap delta is an estimate, not exact object-graph size. A sampled/lifetime peak is not total process-memory accounting. Stop before a profile if the previous measurement indicates practical memory or runtime risk; do not jump to the 8,000-attempt hard ceiling.

Fixture generation, focused scientific runner and independent oracle commands are recorded in [the integration record](A2_1_2_1D_SCIENTIFIC_INTEGRATION_AND_VALIDATION.md). Compact actual evidence, fingerprints, discrepancies and limitations belong in [scientific results](A2_1_2_1D_SCIENTIFIC_RESULTS.md); resource measurements belong in [resource characterization](A2_1_2_1D_RESOURCE_CHARACTERIZATION.md).