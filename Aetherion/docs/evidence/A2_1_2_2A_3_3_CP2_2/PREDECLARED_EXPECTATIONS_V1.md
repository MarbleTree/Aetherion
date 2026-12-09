# Aetherion A2.1.2.2a.3.3 CP2.2 — Predeclared Expectations

**Version:** 1  
**Status:** Frozen before inspecting CP2.2 numerical outcomes.  
**Starting revision:** `a44b5ea7a4459bbfa9c6bb99d2f14e25d6bb6032` (`main`, clean).  
**Accepted D01–D10 identity:** `aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118`  
**Accepted D11 identity:** `aetherion.a2.long-history-c03-agreement-extraction.v1:a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d`  
**Scope:** descriptive interpretation of frozen synthetic fixtures and accepted evidence only. These expectations are not confirmatory hypotheses, predictions, or a production algorithm specification.

## Frozen inventory and coordinate contract

Investigate L07, L08, L09, L14, and L15 under baseline, compressed-D180, and delayed-D249 (15 fixture/variant experiments). Reconcile against D01/D02/D08/D08A: 345 scheduled origins, 5,520 origin/configuration slots, 4,055 eligible/attempted/successful configurations, 1,465 ineligible slots, zero expected failures, 28,080 aggregate records, and 645,840 aggregate-origin associations. Retain every scheduled origin, including early partial configurations and ineligible rows; the structural totals do not predetermine lifecycle or metric status.

Use the accepted window matrix W01=63, W02=126, W03=252 eligible observations (rolling), W04=expanding history; transformations E01=Identity and E02/E03/E04=causal trailing SMA widths 2/3/5. These are observation counts, not session-day durations. Preserve the accepted `1e-10 + 1e-11 * max(abs(actual), abs(expected))` numerical tolerance unchanged. A formula requiring contiguous scheduled-session inputs applies only when authoritative source mappings prove all operand and derivative-stencil coordinates are consecutive.

Keep these coordinates distinct in every event association: scheduled-session event ordinal/date; physical source row; eligible-observation coordinate; scheduled analysis origin and its cutoff; event-relative origin distance; actual event availability; fitting-window membership; external transformation warmup membership; transformation operand membership; derivative-stencil membership. For compressed-D180, ordinal 180 is absent, physical rows after it use `ordinal + 1`, and eligible coordinates after it use `ordinal - 1`. Otherwise physical rows are `ordinal + 2` and eligible coordinates are the scheduled ordinal. For delayed-D249, scheduled ordinal 249 is present but its source availability is `2023-01-03T23:00:00Z`; event use is cutoff-dependent. Event presence in history is not proof of fitting-window, SMA-operand, or derivative-stencil membership, and retention is not proof that a particular metric changes.

For an N-observation rolling fitting window ending at scheduled coordinate q on a contiguous source, fitting membership is `[q-N+1, q]`; event s exits at q=s+N. W04 retains available pre-event history from its expanding start. An SMA of width m needs m source operands; its external warmup is separate from the fitting window, and the transformed response may finish while older event observations remain in a wider fitting window. A first difference requires two consecutive transformed endpoints; a second difference requires the complete three-endpoint stencil. Missing/delayed coordinates qualify these boundaries from actual mappings, not index adjacency.

## Frozen D10 event register and source behavior

D10 annotations are the event authority. Event dates below are scheduled-session dates, and magnitudes are source-value changes unless otherwise stated. The same fixture event definitions apply in all three variants; variant-specific availability and row/eligible mappings remain distinct.

| Family | Event coordinate/date | Frozen source behavior | Magnitude |
|---|---|---|---:|
| L07 | s=150, 2022-08-09 | constant 130 plus isolated impulse | +40 |
| L07 | s=160, 2022-08-23 | constant 130 plus isolated impulse | -30 |
| L07 | s=320, 2023-04-14 | constant 130 plus isolated impulse | +25 |
| L08 | s=150, 2022-08-09 | step from 120 to 128, persistent | +8 |
| L09 | s=150, 2022-08-09 | slope changes from +0.25 to -0.25 per scheduled ordinal; source peak at s=150 | -0.50 slope change |
| L14 | s=210, 2022-11-02 | 120 + 0.05s trend plus persistent +6 step | +6 |
| L15 | s=80, 2022-04-28 | constant 130 plus isolated impulse | +30 |
| L15 | s=300, 2023-03-15 | constant 130 plus isolated impulse | -20 |

All these event rows have frozen-formula availability at the event date's 22:00 UTC observation time. D10 separately marks missing scheduled ordinal 180 in compressed-D180 and delayed availability at ordinal 249 in delayed-D249. Neither is to be relabeled as a fixture event or numerical result.

## Analytical response expectations

For a fully supported contiguous trailing SMA of width m, derive expectations from the exact frozen source sequence and operands. Use `y[n]=(1/m) sum(x[n-k], k=0..m-1)`, endpoint residual `r[n]=x[n]-y[n]`, and the accepted first/second-difference definitions. Do not compare to an ideal formula across an actual missing observation or incomplete support.

### L07 and L15 — isolated and separated transients

For an isolated impulse `A` at s on a constant baseline, the ideal SMA increment is `A/m` at n=s through s+m-1 and zero otherwise. The endpoint-aligned residual is `A(1-1/m)` at s, `-A/m` at s+1 through s+m-1, then zero. The transformed first difference has `+A/m` at s and `-A/m` at s+m; its second difference is the difference of that sparse first-difference sequence (nonzero only at its edges). Identity retains the single source impulse. Residual and derivative checks use the exact accepted endpoint/stencil mappings.

L07 event separations are 10 and 160 scheduled sessions; L15 separation is 220. Since the largest SMA width is 5, the ideal local responses do not overlap. Their full-window statistics can nonetheless reflect an event while its source observation remains in the fitting window, even after the event has left the current transformed endpoint or the local SMA response has returned to baseline. For event s, the rolling-window retention boundary is s+N; the local ideal SMA response ends at s+m-1 and recovers at s+m. Describe C02/full-window metric influence empirically with accepted metrics and support/status counts; do not infer that retention necessarily changes each metric. For L07's two early impulses, evaluate any aggregate/full-window statistic only with both event contributions and actual membership, never by assuming their effects cancel. L15 is an isolated-event pair at the declared coordinates, not a pooled event sample.

### L08 — persistent step

For `x[n]=120+8 I(n>=150)`, a contiguous SMA has `y[n]=120+8k/m` during transition, where `k=n-150+1` for n=150..149+m, clipped to `[0,m]`; before the step k=0 and once all m operands are post-step k=m. Thus the transformed level rises in increments 8/m, reaches 128 at n=150+m-1, and its local transition response is complete there. The residual is `8(1-k/m)` while transition operands straddle the step and zero once all are post-step. First differences add 8/m for m successive endpoints beginning at s; the second difference consists of the corresponding entry/exit edge changes. Identity changes immediately by +8 and remains at 128. For each window, separately report event retention of pre-shift observations through q=s+N-1 (first absent at q=s+N), full-window metrics before/during/after transition, and common-coordinate agreement. Completion of the local response does not imply removal of pre-shift observations from W01/W02/W03/W04 history.

### L09 — piecewise-linear reversal

The frozen source is `x[s]=110+0.25*min(s,150)-0.25*max(s-150,0)`. Its raw maximum is 147.5 at s=150. Predeclare the descriptive turning-coordinate rule: on the fully supported local scheduled-coordinate series, find the maximum level; report the earliest scheduled coordinate attaining it, and also the full tied plateau endpoints. Do not interpolate a missing coordinate. If the required local level support is incomplete, report unavailable/not-applicable with the accepted support reason rather than selecting a different rule. For identity the turning coordinate is 150. For a contiguous trailing SMA of width m, `y[n]-y[n-1]=(x[n]-x[n-m])/m`; the positive-to-negative slope transition therefore shifts the earliest maximum by `floor((m-1)/2)` scheduled coordinates (SMA2 has a two-coordinate tied top with earliest coordinate 150; SMA3 first maximum 151; SMA5 first maximum 152). The SMA peak level is below 147.5 because the window averages both sides of the raw peak. Compute exact expected peak-level displacement from frozen source operands, not a fitted curve. Before the turn, first differences are +0.25; after transition they are -0.25, with the transition determined by the complete SMA stencil. Residuals include the ordinary trend-lag term as well as local reversal response; second differences describe the directional transition, not noise. Report continued pre-reversal history separately from transformed turning response and preserve exact ties/support.

### L14 — trend plus persistent shift

The frozen source is `x[s]=120+0.05s+6 I(s>=210)`. On complete contiguous support, linearity gives an SMA baseline trend displacement `-0.05(m-1)/2` from raw and trend-related residual `+0.05(m-1)/2`. Add the L08 step response with A=6 at s=210: the transformed shift term is `6k/m` during its m-output transition and 6 thereafter; the event-related residual is `6(1-k/m)` during transition and zero afterward. Total endpoint residual is trend lag plus the event-related term. First differences preserve ordinary trend slope +0.05 and add +6/m over the transition endpoints; second differences are the entry/exit changes in that added slope. Identity shows the full +6 level break. Keep ordinary trend lag distinct from the event response and pre-shift history retained by each fitting window.

## Origin selection and analytical check policy

Use all 23 accepted scheduled origins per experiment for origin-level summaries and retain every origin/configuration row in the structural reconciliation. Before reading outcomes, declare the D09 analytical waveform selection as the deterministic union, for each event/variant and applicable window/transformation, of: (1) the first scheduled origin whose cutoff admits the event; (2) predecessor/successor scheduled origins bracketing event response start/end and recovery; (3) predecessor/successor origins bracketing each W01/W02/W03 fitting-window exit boundary; (4) the last cutoff excluding and first cutoff admitting delayed-D249 where relevant; (5) origins bracketing the predeclared L09 transformed-turning interval; and (6) the terminal scheduled origin. Select using the actual sorted D02 origins and D10 coordinates only. If a boundary falls between scheduled origins, report its analytical coordinate separately and retain both observed bracketing origins. Do not create or interpolate experiment origins. At each selected origin, verify all applicable complete transformed levels, endpoint-aligned residuals, first differences, second differences, and exact mappings/stencils; preserve expected/evaluated counts and classify direct consistency, support/representation-qualified consistency, not applicable, unavailable, or unexpected. No arbitrary minimum check count is imposed. An unexpected result suggesting a production numerical defect blocks that affected family pending review.

## Comparison and reporting commitments

- **C01:** Use the corrected CP2.1 R1 D04-to-D07 complete-fourway primary association. Keep complete-fourway primary and pair-specific supplementary results separate. Preserve matched support, roughness ratios/reductions, net-change differences, direction agreement/contingencies, undefined/unavailable statuses, memberships, and coverage. Roughness reduction is not signal quality.
- **C02:** Compare full-window values against W02 and retain both operands, signed difference, units, support counts/boundaries, and status. This is not a common-coordinate comparison. Describe event retention and observed metric changes without asserting every retained event affects every statistic.
- **C03/D11:** Preserve each pair-specific population and all-16 primary support separately. Report levels, endpoint residuals, first and second differences with support identities/counts. Use D11's four separate predicates (endpoint, ordered stencil, exact local context, numerical agreement) and exact denominators; preserve established true/false/unestablished and unavailable/not-applicable/failure row categories. Numerical equality does not imply context equality.
- All-origin quantitative tables retain fixture/variant/origin or population, window, transformation, metric or explicitly defined research-only measurement, unit, support role, status, denominator/coverage, and accepted source identity. Research-only measures have deterministic definitions and do not alter production metric contracts. Do not add p-values, confidence intervals, composite scores, rankings, prediction, or preference claims.
- Charts must retain source tables and D10 provenance, distinguish scheduled and eligible coordinates, use consistent window colors/transformation styles, mark frozen event coordinates and support/missing/delayed boundaries, preserve unavailable gaps and undefined states, and use comparable scales for direct comparisons. PNG byte encoding is environment-dependent; deterministic source tables and chart associations are identity-bound.

No expectation, tolerance, selection boundary, or event label may be changed after viewing numerical outcomes. Any necessary protocol correction must be separately versioned and explicitly explain why it is not outcome-driven; do not silently revise this frozen document.