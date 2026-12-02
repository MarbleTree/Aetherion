# Aetherion A2.1.2.2a.0 — Training-Window Sensitivity Protocol

**Status: Proposed protocol for architectural and scientific review.** This document authorizes no implementation, runner change, numerical execution, market experiment, or window selection. It preserves the accepted A2.1.2.1d R1 evidence and existing rolling-126 behavior. The proposed decisions below are not accepted until reviewed.

## Accepted baselines and scientific boundary

- Aetherion A2.1.2.1d R1: `ce76067c049796a0b31863e3fa9dd55a952f236c`.
- TensorSpace T5: `499e2dff34637386bdea82663d0871fe08fe6392`.
- Accepted regression baseline: 252 Unit, 249 Integration, 117 Research; 618 total, 0 failed, 0 skipped.
- The rolling-126 E01–E04 protocol, accepted scientific results, fixture fingerprints, identity vectors, and P01–P05 resource measurements remain historical evidence and are not rewritten.

The study asks how descriptive measurements depend on fitting-window policy and how those effects vary across transformations and origins. It does not measure predictive performance, identify an optimal window, or imply that more or less history is preferable. Overlapping origins are dependent observations. No real-market data, forecasting, optimization, or numerical study is authorized here.

## Fixed controls and matrix

The only intentional factors are fitting-window policy and signal transformation. Hold verified source/import, instrument/currency, price basis and adjustment, calendar/exceptional closures, admission and information cutoff, gap policy, candidate schedule, T5 dependency, numerical semantic settings, direction policy, metric definitions, and deterministic sequential execution constant.

The accepted direction policy remains absolute tolerance `0`, relative tolerance `1e-10`, with Down, Flat, Up classes. At a local pair `a,b`, `tau = 0 + 1e-10 * max(abs(a), abs(b))`; classify `b-a > tau` as Up, `< -tau` as Down, otherwise Flat.

| Window ID | Policy | Requested fitting count |
|---|---|---:|
| W01 | RollingObservationCount | 63 |
| W02 | RollingObservationCount | 126 |
| W03 | RollingObservationCount | 252 |
| W04 | ExpandingHistory | Variable |

| Transformation ID | Existing meaning |
|---|---|
| E01 | Identity |
| E02 | Causal trailing SMA-2 |
| E03 | Causal trailing SMA-3 |
| E04 | Causal trailing SMA-5 |

The fixed ordered matrix is exactly W01-E01 through W01-E04, W02-E01 through W02-E04, W03-E01 through W03-E04, and W04-E01 through W04-E04 (16 configurations). Transformation identities and E01–E04 effective signal-domain meanings are unchanged. Window policy is a separate factor, not a transformation or new signal algorithm. No custom entries, other fit lengths, smoothing methods, or tuning are permitted.

## Rolling preparation and eligibility

The accepted A2.1.0/A2.1.1 rules remain authoritative: fit counts count eligible observations, warm-up is context rather than fit, context is exact, outputs are causal/right-endpoint aligned, and raw values/source mappings remain attached. Do not shrink a requested rolling fit, synthesize observations, or move an origin.

| Rolling fit count | Identity minimum | SMA-2 minimum | SMA-3 minimum | SMA-5 minimum |
|---:|---:|---:|---:|---:|
| 63 | 63 | 64 | 65 | 67 |
| 126 | 126 | 127 | 128 | 130 |
| 252 | 252 | 253 | 254 | 256 |

These are necessary eligible-observation counts at the origin: `N + w - 1` for trailing SMA width `w`; Identity needs `N`. They do not waive calendar, source-integrity, strict-cutoff, quality, gap, or admission rules. Warm-up counts are 0/1/2/4 respectively. Insufficient context/history excludes only the affected configuration unless a source/support integrity failure is detected.

## Expanding preparation and principal eligibility

Use the accepted expanding preparation contract: start at the earliest eligible observation within the declared source-history boundary, with no external or invented warm-up. For `N` expanding fitting observations, retain all `N` original fitting observations and each transformation's complete output:

| Transformation | Realized output count | First original fitting coordinate |
|---|---:|---:|
| Identity | N | 0 |
| SMA-2 | N-1 | 1 |
| SMA-3 | N-2 | 2 |
| SMA-5 | N-4 | 4 |

Do not trim Identity, force equal output lengths, or call omitted transform prefixes missing market sessions. Mathematical eligibility is distinct from experimental admission: Identity is mathematically defined for `N >= 1`, SMA-w for `N >= w`; source admission and gap/cutoff rules still apply.

**Proposed principal-study minimum:** W04 is experiment-eligible only when at least 256 eligible fitting observations are present at the origin (after the declared source-history boundary and all admission/cutoff/gap rules). This is an experimental gate, not a change to expanding preparation. It aligns the minimum with the largest rolling requirement, W03-E04's 252 fitting observations plus four preceding warm-up observations, and prevents a shorter expanding population from masquerading as a comparison with the full longest rolling matrix. It is not an assertion that 256 observations suffice for all science; show actual counts and coverage. Record a distinct `expanding_minimum_history` exclusion. The proposal is subject to review.

## Candidate origins and configuration populations

Generate one authoritative ordered scheduled candidate-origin sequence before outcomes. Keep every scheduled candidate, including missing origin observations, per-configuration exclusions, eligible-but-unattempted configurations, failures, cancellations, undefined values, and empty comparisons. Use the existing calendar and exact origin cutoff; never shift an origin. Preflight every configuration independently. Execute every individually eligible configuration sequentially, even if a longer window or another matrix cell is ineligible.

Keep these distinct populations, each with a stable population identity and explicit denominator:

1. Individual-configuration eligible and realized populations (each Wxx-Exx).
2. Within-window complete four-configuration eligibility and complete four-way realized execution (separate W01–W04 populations).
3. Cross-window same-transformation eligibility and realized execution (per E01–E04, with W02 reference).
4. Complete 16-configuration eligibility and complete 16-configuration realized execution.
5. Supplementary pairwise eligibility and successful execution, separately labeled by pair.

The complete 16-configuration realized cohort is the primary population for direct whole-matrix comparisons. It is not replaced when empty; within-window and pairwise populations are supplementary evidence, never pooled under a single label. Eligibility and execution success are different ledgers. Mathematically undefined metrics are not failures.

**Accounting examples before/after the longest rolling threshold:** with a complete uncompressed source history and candidate at eligible observation count 63, W01-E01 is eligible; W01-E02/E03/E04 are not yet all eligible, and W02–W04 are ineligible under their respective rules. At count 67, all W01 configurations are eligible. At 255 observations, W01/W02 are eligible, W03-E01/E02/E03 are eligible but W03-E04 needs 256, and W04 remains experimentally excluded. At 256, all 16 cells meet their count gates. As a schedule example, 22 origins at counts 63, 84, …, 503 yield 10 origins before the 256 threshold and 12 at/after it under complete uncompressed history; the proposed long-history fixture schedule below adds a final terminal origin, giving 23 scheduled origins and 13 nominal origins at/after the threshold. Missing/delayed rows and source policies can move actual eligibility, so the runner must calculate rather than infer those totals. Complete 16-way execution can be smaller still because of independent failures.

## Frozen hypotheses and applicability

Freeze H01–H05 before implementation; do not revise them after seeing later results without explicit protocol revision.

- **H01 Local transformation invariance:** with the same authoritative endpoint value and the same exact preceding eligible-observation context required by Identity/SMA-w, changing only total fit length must not change the causal endpoint value. Applies only to admitted, finite, identical ordered source inputs, transformation/options, TensorSpace baseline, and numerical settings. Compare binary64 values exactly when the same adapter receives byte-identical inputs; independently reconstructed numeric references use the frozen validation tolerance below.
- **H02 Residual invariance:** endpoint residuals agree when the original endpoint value and transformed endpoint value agree, with the same accepted `source endpoint - transformed output` convention and numeric context.
- **H03 Difference invariance:** first and second differences agree only when the entire required two-point or three-point transformed stencil, in authoritative source order, agrees. Matching the final endpoint alone is insufficient. No difference may bridge an omitted/nonadjacent numerical coordinate.
- **H04 Full-window sensitivity:** means, population SD, net change, first/second-difference summaries, residual summaries, and observation counts may differ when historical populations differ; this is not by itself a numerical defect.
- **H05 Boundary sensitivity:** isolate omitted expanding prefixes, external rolling warm-up, insufficient local context, different admitted source support, and numerical inconsistency as distinct causes. Prefix/support differences are expected where the policies define them; contradictory results on identical complete inputs under the same numerical contract are defects.

For independent finite-value checks use the accepted 1d tolerance `abs(actual-reference) <= 1e-10 + 1e-11 * max(abs(actual),abs(reference))`. Counts, IDs, source mappings, coordinates, statuses, support membership, and identity fields are exact. For repeated same-operation binary64 input under the same verified runtime/baseline, require bitwise equality; the tolerance is not permission to hide a different operation or support. Exact rational arithmetic over accepted binary64 operands is preferred; square-root references must disclose finite-precision limitations and must not claim universal correctly rounded proof from a fixed decimal precision.

## Proposed extended synthetic fixture suite

Keep accepted S01–S13 exactly as the 190-observation study with existing fingerprints and results. The later study should create a distinct long-history fixture family (proposed L01–L15, versioned separately) using formulas below for scheduled ordinal `s=0..511`; no real-market data. Preserve S01–S13 formulas and xorshift definitions where appropriate, extending their index range. L07 adds the explicitly specified later event, so it has its own new identity/fingerprint and does not rewrite S07.

| ID | Deterministic value formula | Purpose/event coordinates |
|---|---|---|
| L01 | 100 | Constant |
| L02 | 100 + 0.25s | Increasing ramp |
| L03 | 180 - 0.25s | Decreasing ramp; remains positive through 511 |
| L04 | 120 + (s even ? 2 : -2) | Alternating |
| L05 | 120 + round6(4 sin(2 pi s / 20)) | Periodic |
| L06 | 130 + round6(3 sin(2 pi s / 18) + 2 cos(2 pi s / 7)) | Multiple frequencies |
| L07 | 130 + 40·1[s=150] - 30·1[s=160] + 25·1[s=320] | Signed isolated events; event leave-window checks |
| L08 | 120 + 8·1[s>=150] | Persistent shift remains in expanding history |
| L09 | 110 + 0.25 min(s,150) - 0.25 max(s-150,0) | Reversal at 150 |
| L10 | 120 + 0.10s + round6(2 sin(2 pi s / 16)) | Mixed trend/periodic |
| L11 | 125 + round6(3 sin(2 pi s / 20)) + irregularCents(s) | Periodic plus fixed irregular stream |
| L12 | 110 + 0.08s + round6(3 sin(2 pi s / 18)) + irregularCents(s) + event(s) | Mixed; +12 at 150, -8 at 163 |
| L13 | 140 + irregularCents(s) | Deterministic irregular |
| L14 | 120 + 0.05s + 6·1[s>=210] | Persistent level change after early origins |
| L15 | 130 + 30·1[s=80] - 20·1[s=300] | Earlier and later irregular events |

For L11/L12 use the accepted xorshift32 generator `aetherion.a2.synthetic.xorshift32.v1`, seeds `0xD1D1D1D1` and `0x1D0A11CE`; update `x ^= x<<13; x ^= x>>17; x ^= x<<5`, masking to unsigned 32-bit after each update. Map each word to `(x mod 2001)-1000` cents. L13 uses seed `0xA21D1D1D` and `(x mod 601)-300` cents. `round6` means midpoint-to-even to six decimal places, applied only to the whole trigonometric component; binary64 `Math.Sin/Cos` and runtime `pi` behavior follow accepted S01–S13 generation. Use exact decimal arithmetic for integer/ramp/event components. Do not clip values.

**Source/calendar/schedule proposal:** use the accepted `us-equity/1.0` calendar, starting at the first scheduled session on/after 2022-01-03, with exceptional closure 2023-04-03 as in the accepted fixture protocol. Freeze 517 ordered scheduled-session dates generated by the accepted calendar implementation: source-history ordinals 0–511, followed by five prospective scheduled targets 512–516. Source row number is `s+2` for a single-header deterministic CSV. Source values are generated by the formulas at their scheduled ordinal. Availability is exactly 22:00:00Z on source session date; revision ID is `aetherion.synthetic.long-window.v1:{s:D4}`. The first 512 dates define the declared source-history boundary; target dates are metadata only and never fitting observations. Freeze the exact date list and its SHA-256 before the later run.

Lock candidate dates to scheduled-session ordinals `s = 62 + 21k`, `k=0..21`, followed by the terminal source-history origin `s=511` (23 candidates total). This gives ten early origins before the nominal 256-observation gate, 12 stride-scheduled full-matrix origins at indices 272–503, and one terminal full-history origin whose five prospective targets are exactly calendar ordinals 512–516. This schedule is based on calendar ordinals, not observed outcomes; actual eligible counts are recomputed. Five prospective targets are generated from every origin with unchanged session mapping.

L07's event at 150 exits W01's 63-observation support once the origin advances past 212, W02's 126 support past 275, and W03's 252 support past 401; its later event at 320 yields a second entry/exit sequence. L08's persistent shift remains part of W04's full support after it would lie outside any sufficiently late rolling window. These are fixture facts, not event-detection tasks. The frozen candidate sequence contains origins on both sides of those transitions.

Add two explicit admission variants without mutating baseline fixtures: (a) a compressed eligible-observation variant omits the source row at scheduled ordinal 180; later source rows keep their scheduled dates/ordinals and values, while eligible numerical coordinates remain contiguous; (b) a strict delayed-observation variant makes source ordinal 249 available at 23:00:00Z rather than 22:00:00Z. At candidate ordinal 251's 22:00Z cutoff it is excluded from fitting and warm-up; fixed rolling counts are not shrunk. Later origins may admit it only after its declared availability. Both variants retain a complete source/provenance record and distinct fingerprints. The synthetic source is not market evidence.

Final fixture IDs, bytes/fingerprints, numerical tolerances, import metadata, and target/calendar list must be frozen before A2.1.2.2a.3 executes. No new fixture is generated or studied in this protocol milestone.

## Accepted implementation facts reviewed

The existing immutable preparation API already supports `ExpandingHistory` and `RollingObservationCount`, has a 100,000 prepared-observation ceiling, and distinguishes insufficient fitting history/warm-up. The transformation configuration already derives exact 0/1/2/4 rolling context and preserves expanding omitted prefixes. However, the accepted descriptive experiment specification fixes `FittingObservationCount=126`, four E01–E04 configurations, and a 2,000-origin/8,000-preflight-record bound; the runner assumes one fitting-support snapshot per origin. These are implementation facts, not a reason to reinterpret accepted contracts. The architecture and compatibility recommendation is in [A2.1.2.2a architecture](A2_1_2_2A_ARCHITECTURE.md).

## Scope and next gate

A2.1.2.2a.0 is documentation-only. Do not change production C#, adapters, existing contracts/tests, TensorSpace, A1 identities, artifacts, CLI, or runner; do not execute the synthetic fixture proposal or measure its performance. Stop for architectural and scientific protocol review. Later stages are separate acceptance gates in [the implementation plan](A2_1_2_2A_IMPLEMENTATION_PLAN.md).