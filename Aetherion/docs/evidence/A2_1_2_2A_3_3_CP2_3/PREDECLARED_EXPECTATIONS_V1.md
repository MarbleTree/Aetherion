# Aetherion A2.1.2.2a.3.3 CP2.3 — Predeclared Expectations

- **Version:** 1
- **Status:** Frozen and committed before inspecting CP2.3 numerical outcomes.
- **Branch:** `draft/A2.1.2.2a.3.3-CP2.3`
- **CP2.3 accepted-main starting revision:** `d8091778e24f42a79f8f2ec290ea4ff6088655e9` (clean `main`, equal to `origin/main`).
- **Clean pre-expectation branch revision:** `ad4b9e6661065761f418340e24fad80313ba2ef4`.
- **Accepted D01–D10 identity:** `aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118`.
- **Accepted-complete D11 identity:** `aetherion.a2.long-history-c03-agreement-extraction.v1:a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d`.
- **Accepted CP2.1 identity:** `aetherion.a2.long-history-cp2-1-analysis.v1:0af4b0e013bbde31874d991dd4f9bce946305237d22c6bc98eb19ad045835c98`.
- **Accepted CP2.1 R1 identity:** `aetherion.a2.long-history-cp2-1-refinement.v1:1b5de3c934c663904521445609d9308206979f6400e63398a02e1a365002991e`.
- **Accepted CP2.2 identity:** `aetherion.a2.long-history-cp2-2-local-dynamics.v1:251c584b7d514a948a2e56cdabf406d6f3215d37c345dd871c29fec590100364`.
- **Accepted CP2.2 R1 identity:** `aetherion.a2.long-history-cp2-2-refinement.v1:39b4b2b13da8852c8a2a12faecf9850ffebc2f7795be9e27093a7c8ca9a9d195`.
- **Frozen source manifest:** `long_history_frozen_fixture_manifest.v1.json`, 10,037,842 bytes, SHA-256 `707ed89d9c4bf32232cbe62b42bde983ab0be0258a72d4f711a8a8a22f907aaa`; bound source-manifest SHA-256 `de2cf7ed9319b7a614a9dc9ab8ffcb782683f8030aa09c27698d9ffc7bcaae65`.
- **Scope:** descriptive characterization of known synthetic fixtures and accepted evidence. This is not an independent confirmatory experiment, stochastic-noise study, production algorithm specification, or predictive test. No CP2.3 result had been generated or inspected when this version was frozen.

## 1. Frozen inventory and contracts

Investigate L10, L11, L12 and L13 under baseline, compressed-D180 and delayed-D249 (12 experiments). Preserve the full W01/W02/W03 rolling windows of 63/126/252 eligible observations, W04 expanding history, and E01 Identity plus E02/E03/E04 trailing SMA widths 2/3/5. These are observation counts, not calendar durations. Use the accepted D01–D11 evidence, exact source mappings, cutoff admission, metric definitions, units and status semantics; do not regenerate accepted experiment results.

Reconcile independently against accepted D01/D02/D08/D08A evidence. Expected structural inventory is 12 experiments, 276 scheduled origins, 4,416 configuration slots, 3,244 eligible/attempted/successful configurations, 1,172 ineligible configurations, zero failed configurations, 22,464 aggregate records and 516,672 aggregate-origin associations. Retain all 23 scheduled origins per experiment and every applicable configuration row, including early ineligible rows. These totals do not predetermine metric status, defined-value counts, or support.

The accepted source-coordinate contract is:

- Baseline and delayed-D249 have physical source row `s+2` and scheduled eligible coordinate `s`.
- Compressed-D180 omits scheduled ordinal 180. Before 180, physical row is `s+2` and eligible coordinate is `s`; after 180, physical row is `s+1` and eligible coordinate is `s-1`.
- Delayed-D249 retains scheduled ordinal 249 but its availability is `2023-01-03T23:00:00Z`; it has no admitted eligible coordinate until the origin cutoff admits it. Select the last excluding and first admitting actual origins from D02; do not infer admission from the session date.
- Keep scheduled ordinal/date, physical row, eligible coordinate, fitting and warm-up membership, origin cutoff, transformation operands and derivative stencils distinct. A formula requiring adjacent scheduled observations applies only when accepted source mappings prove the complete required sequence.

The 12 frozen source files and their accepted raw identities are:

| Fixture | Variant | Bytes | SHA-256 |
|---|---|---:|---|
| L10 | baseline | 67668 | `898b8c0b7346ee70b851336f67af0ca428d92a0689e6695fb2c5c36ac32b21c1` |
| L10 | compressed-D180 | 67536 | `aa862d834de69eac9d112810c0356b3a01f653afbe58c2c65965dd43c948cfb5` |
| L10 | delayed-D249 | 67668 | `437efdd8468a41cda3be2fcdc288f021bda8d4218d5267c5663daa4e4c5c41a5` |
| L11 | baseline | 67668 | `ad3413a6962af02dcf6853237376f268153adaeca706578a309e73c3d0e526be` |
| L11 | compressed-D180 | 67536 | `f8655a9507288461caa1f2fa1896ee0c2f5a8a10ee9029a6d94f30b285a0c76c` |
| L11 | delayed-D249 | 67668 | `c3740d5effe2244e7ec1ca723e7039421b342d89605d7cc16b33396b283037d8` |
| L12 | baseline | 67668 | `0ad97b52fa9cf508883c7a286e3808469e82b28a033cba87c53e1beb7e23583c` |
| L12 | compressed-D180 | 67536 | `9f0fff4fb1b7f93cbe2d86df217a0ad99459400a60c33dd5c1f22e36e5977b71` |
| L12 | delayed-D249 | 67668 | `764525ea0a5628cf3bf2e7a37bedbfd4291e302f4a1f811eeefea24ad33a8144` |
| L13 | baseline | 67668 | `70613003243a66dfe36ce9edd3dd00368c305e1bde6f7b8311949e6cb8557469` |
| L13 | compressed-D180 | 67536 | `78aa1c344344cb9faea6fcdb1f10ff026d747d4d1e9a9831d29951a5fb506dc9` |
| L13 | delayed-D249 | 67668 | `85a83772c3067e5300c29654c83c5e4ac24d6ad6b9a8c61b4a86fabb7950d38a` |

## 2. Mathematical source definitions and rounding

Let scheduled source ordinal `s` range over the frozen 512-observation history. The frozen generator rounds each stored source value to six decimal places using decimal `ROUND_HALF_EVEN`. For periodic components, `round6(z)` is `Decimal(str(z)).quantize(Decimal("0.000001"), rounding=ROUND_HALF_EVEN)`, with `z` evaluated by the frozen Python trigonometric formula. The irregular terms are deterministic integer-cent sequences, not random samples.

For seed `q`, define the unsigned 32-bit recurrence `state_0=q`; at each ordinal, apply in order `state ^= (state << 13) & 0xffffffff`, mask to 32 bits, `state ^= state >> 17`, mask, `state ^= (state << 5) & 0xffffffff`, and mask again. The resulting state is reduced modulo `M`, then centered by `C`. The exact irregular component is `u[s]=((state_{s+1} mod M)-C)/100`:

- L11: seed `0xD1D1D1D1`, `M=2001`, `C=1000` (bounded deterministic cents from -10.00 to +10.00).
- L12: seed `0x1D0A11CE`, `M=2001`, `C=1000` (same bounds).
- L13: seed `0xA21D1D1D`, `M=601`, `C=300` (bounded deterministic cents from -3.00 to +3.00).

The frozen component definitions are:

| Fixture | Exact frozen composition |
|---|---|
| L10 | `120 + 0.10*s + round6(2*sin(2*pi*s/16))` |
| L11 | `125 + round6(3*sin(2*pi*s/20)) + u[s]` |
| L12 | `110 + 0.08*s + round6(3*sin(2*pi*s/18)) + u[s] + 12*I(s=150) - 8*I(s=163)` |
| L13 | `140 + u[s]` |

Use these known components only to characterize the accepted synthetic source. Do not fit, estimate a spectrum, infer components from outcomes, or add a general-purpose signal-decomposition method.

## 3. Transformation and analytical references

For transformation width `m` and actual admitted ordered source operands, use the accepted trailing mean `SMA_m(x)[n] = sum(x[n-k], k=0..m-1)/m`. Define endpoint-aligned residual `r[n]=x[n]-SMA_m(x)[n]`, first difference `Delta y[n]=y[n]-y[n-1]`, and second difference `Delta2 y[n]=y[n]-2*y[n-1]+y[n-2]`, only where the complete accepted endpoint and ordered stencils exist. Identity is `y=x` with zero residual and differences of the accepted source sequence.

For a complete contiguous linear component `a+b*s`, the expected SMA level displacement is `-b*(m-1)/2`, the endpoint residual is `+b*(m-1)/2`, first differences preserve `b`, and second differences are zero apart from finite representation. Thus L10 trend displacement/residual magnitudes for widths 2/3/5 are 0.05/0.10/0.20; L12 values are 0.04/0.08/0.16. These closed forms do not apply across a missing or cutoff-unavailable scheduled observation; there, calculate the independent component reference from the exact admitted operands.

For an ideal periodic component at angular frequency `w=2*pi/P`, use only the accepted analytical response `H_m(w)=(1/m)*sum(exp(-i*w*k), k=0..m-1)`. For the frozen periods P=16 (L10), P=20 (L11), and P=18 (L12), report theoretical amplitude multiplier `abs(H_m(w))` and phase delay `-arg(H_m(w))/w` for E02/E03/E04; for these periods and widths the ideal response has the usual trailing-mean delay `(m-1)/2`. Do not infer frequency or phase from sampled outcomes. The accepted expected response of the actual rounded frozen periodic component is instead the exact mean of its rounded component operands; it is separate from the ideal sinusoid.

Construct independent references for the known trend, rounded periodic component, deterministic irregular component, and (for L12) each transient indicator, then sum those references. Transform each component using the exact same admitted operand coordinates. By linearity, transformed levels, endpoint residuals and differences decompose additively when all component operands/stencils are shared. Report the component terms separately; do not treat a decomposition as a substitute for accepted production metrics.

For an isolated impulse `A` at scheduled coordinate `s` on contiguous support, its SMA contribution is `A/m` at endpoints `s..s+m-1`, zero afterward, and its event-component residual is `A*I(n=s)-y_event[n]`. First and second event-component differences are the corresponding differences of this finite response. L12 has +12 at `s=150` and -8 at `s=163`; the event coordinates are separated by 13 sessions, so their local SMA response supports do not overlap for widths at most 5 on contiguous operands. Both events can nevertheless coexist in a rolling or expanding fitting history. Do not assume their effects cancel in any full-window statistic. The impulse formula describes the event component, not the total mixed background or a claim that the whole signal recovers to baseline.

### Numerical tolerance and source representation

Use the accepted numerical comparison tolerance unchanged:

`1e-10 + 1e-11 * max(abs(actual), abs(expected))`

Keep source-rounding bounds separate from that tolerance. For comparison of a six-decimal rounded sinusoid with its ideal unrounded component, use at most `0.5e-6` source quantization per value plus the accepted `1e-12` arithmetic guard, scaled by absolute coefficient norm: `0.500001e-6` for transformed levels, `1.000002e-6` for endpoint residuals and first differences, and `2.000004e-6` for second differences. These bounds qualify ideal-vs-rounded representation only; they do not relax numerical agreement between accepted output and an exact reference built from the frozen rounded source operands.

Classify each analytical row as directly consistent with an exact frozen-operand reference, qualified consistent only under a stated support or source-representation condition, not applicable under the accepted support contract, unavailable because required evidence is absent, or unexpected and requiring investigation. A qualified row must retain its reason and exact operands; qualification is not an allowance to widen the numerical tolerance. Do not convert unsupported or undefined comparisons into numeric results.

## 4. Predeclared questions and measurements

1. **Trend/periodic interaction (L10; also report L12 components separately).** For adjacent scheduled source coordinates with full support, compare the exact periodic-component first difference with the frozen trend slope (`+0.10` for L10; `+0.08` for L12). Label component increments as reinforcing, opposing or neutral relative to that slope, and separately report the total transformed direction. If mappings are noncontiguous, retain the actual ordinal gap and do not compare a multi-session change to a one-session slope. Local direction changes are not evidence of persistent trend reversal.
2. **Attenuation and displacement.** Report the linear-component lag, the ideal periodic `H_m` amplitude/phase reference, and the exact filtered rounded-periodic contribution on actual operands. Show total and component transformed levels and residuals. Attenuation or smoother appearance is not signal improvement.
3. **Irregular fluctuation behavior (L11–L13).** Characterize the deterministic source contribution and its exact trailing means, residuals, first differences and second differences. Distinguish the bounded deterministic sequence from periodic and trend terms. Do not label it noise, infer stochasticity, stationarity or independence, or attach inferential statistics.
4. **Residual composition.** Preserve total endpoint residual and its exact trend, periodic, irregular and transient component terms where present. Verify additivity under common support and disclose any support qualification.
5. **Local derivatives.** Retain accepted levels, endpoint-aligned residuals, first differences and second differences with complete ordered mapping/stencil evidence. Explain event-edge and periodic contributions separately from background changes.
6. **L12 transient/background interaction.** Evaluate both frozen impulses within the mixed trend/periodic/irregular background. Separate event-component response and recovery from total-signal behavior and from retention in each historical fitting window.
7. **Historical-window sensitivity.** Use accepted full-window D03/D05 metrics for W01/W02/W03/W04 and compare alternate full windows against W02 under C02. Retain full operands, differences, units, support and status. This is not a matched-coordinate comparison; report window length, source composition and coverage without claiming a preferred window.
8. **Common-coordinate agreement.** Use accepted D06/D11 source evidence. Keep pair-specific supplementary comparisons separate from all-16 matrix-wide primary support and preserve endpoint, ordered-stencil, local-context and numerical predicates with independent exact denominators. Numerical equality does not establish support or context identity.
9. **Transformation sensitivity.** Use accepted C01 D04/D07 associations for matched-support roughness and direction behavior, retaining complete-fourway primary and pair-specific supplementary populations, exact contingencies, supports, undefined ratios and coverage. Roughness reduction is descriptive and is not signal quality.

## 5. Origin selection and population rules

All-origin summaries use all 23 actual scheduled origins per experiment (276 total) and preserve D02 eligibility/execution states. Do not omit an origin because it is early, ineligible, unavailable, undefined or inconvenient. Production D08 aggregates remain authoritative; any additional all-origin mean/minimum/maximum of defined D03 scalar observations is explicitly research-only and includes defined/scheduled denominator, coverage, units, support range and status counts.

Select D09 waveform evidence deterministically from actual sorted D02 origins and frozen D10/source coordinates, never from numerical outcomes:

- Include the terminal actual origin for each family/variant/window/transformation configuration; preserve its actual status if not eligible/successful.
- For each of L12's two events, variant and transformation (24 principal event/variant/transformation cells), select the earliest actual W02 origin whose cutoff admits the event, whose W02 configuration is eligible and successful, and whose D09 evidence has complete applicable support from relative coordinate `-1` through `m+1` in levels, endpoint residuals, first differences and second differences. Require complete transformation operands and predecessor stencils. Give every cell an explicit evaluated, qualified, unavailable or not-applicable disposition; do not invent origins. A supplementary window may not replace the W02 principal cell.
- Include actual predecessor/successor origins bracketing each L12 event entry, SMA event-response completion/recovery and each W01/W02/W03 fitting-window exit, using the expected local boundary `s+m-1`, recovery `s+m`, and retention boundary `q=s+N` only when the corresponding source support is contiguous. Report analytical boundaries separately if no scheduled origin coincides.
- For compressed-D180, include actual predecessor/successor origins around the omitted scheduled ordinal and retain physical/eligible mapping discontinuities. For delayed-D249, include the last actual cutoff excluding and first actual cutoff admitting the row, with the D249 mapping validated on both sides. Apply these boundary selections across applicable windows and transformations.
- At every selected origin, verify all applicable component and total levels, residuals and derivatives against exact frozen operands. Preserve expected/evaluated, consistent, qualified, not-applicable, unavailable and unexpected counts. No arbitrary minimum check count is imposed; no missing or unsupported check is silently dropped.

For event profiles, event availability does not imply fitting-window membership, transform-operand membership or derivative support. Local response completion does not imply removal from historical-window statistics. Scheduled, physical, eligible and fitting coordinates remain separate in tables and charts.

## 6. Metric, comparison and denominator inventory

- **D01/D02:** reconcile the experiment and complete origin/configuration inventory and all lifecycle states.
- **D03:** retain every accepted scalar metric, status, unit, expected/realized support and denominator. No production metric is replaced or recomputed.
- **D04/C01:** preserve accepted matched-support transformation measurements, complete-fourway primary and pair-specific supplementary roles, ratio/reduction and direction contingencies.
- **D05/C02:** preserve full-window alternate/reference values, statuses, units and fitting boundaries against W02; never describe these as common-coordinate effects.
- **D06/C03 and D11:** preserve exact pair-specific and all-16 primary support identities/counts and the four accepted predicates separately. Keep unavailable, unestablished, not-applicable, failure, zero and undefined states distinct.
- **D07/D07C:** retain expected and realized population membership, exclusions, support roles and coverage; do not equate eligibility with execution success.
- **D08/D08A:** retain accepted production aggregate values, contributors, status and denominators unchanged. Do not substitute newly calculated aggregates.
- **D09/D10:** use bounded selective reads for point-level operands, component checks, mappings and event definitions; D10 annotations remain frozen definitions, not measured outcomes.

No p-values, confidence intervals, significance tests, composite scores, ranking, preferred configuration, prediction, market/investment inference or causal claim will be produced. Overlapping origins and windows are dependent descriptive records, not independent replications.

## 7. Visualization and validation rules

Produce deterministic source-associated tables for scope reconciliation, all-origin metric coverage/ranges, component references and decomposition, selected waveform checks, L12 event responses, C01, C02, C03/D11, and source-variant mappings. Charts must separate fixture and source variant, label units and coordinate type, distinguish source components from accepted outputs, use consistent transformation/window encodings, mark L12 events and D180/D249 availability/mapping boundaries, retain undefined/unavailable gaps, and state the source table(s). Do not use plots to imply quality, continuity across gaps, forecast relevance or stochastic behavior. PNG byte encoding is environment-dependent; manifests must bind chart/source associations and preserve the accepted deterministic table identity contract.

Validation must:

1. Re-run only the accepted read-only D01–D10 and accepted-complete D11 checks and accepted CP2.1/R1, CP2.2/R1 package checks; use accepted-package verification for CP2.2 R1 with its report-copy argument and explicitly verify the CP2.1 R1 report copy; do not regenerate evidence.
2. Reconcile all stated structural counts independently to D01/D02/D08/D08A and retain all scheduled origins.
3. Validate frozen source identities, variant mappings, event annotations, component formulas, actual SMA operands, residuals, derivative stencils and source-rounding classifications.
4. Reconcile every output table row, status, population, denominator, unit, source identity and chart-source association to its declared schema and inventory. Unexpected numerical results block the affected interpretation; they are not fixed by changing this protocol or tolerance.
5. Preserve original accepted reports, manifests, packages, metrics, and scientific identities. Bind this expectations revision and clean committed implementation provenance into the separate CP2.3 research package.

## 8. Expected limitations and interpretation boundary

These four source families are deliberately designed and mathematically known. The irregular terms are deterministic bounded sequences and provide no sample of an external stochastic process. Rounded periodic components are not exact ideal sinusoids. Variant omissions and delayed availability alter operand and population support; formulas are conditional on mapped contiguous support. The finite set of windows and transformations does not establish general filter quality. Smoothing is not signal improvement; irregularity is not noise; descriptive common-coordinate agreement is not predictive accuracy; local direction changes are not persistent trend reversals. Results remain synthetic, descriptive and fixture-specific.
