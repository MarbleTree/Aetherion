# Aetherion A2.1.2.2a.0 — Training-Window Sensitivity Protocol

**Status: Architect-approved protocol decisions; R1 documentation refinement.** The fixed matrix, experimental populations, W04 minimum, separate specification/orchestration contracts, sequential execution, and structural limits below are accepted protocol decisions. Derived record inventories and resource ceilings remain provisional until implementation-stage validation. This document authorizes no implementation, runner change, numerical execution, market experiment, or window selection. It preserves accepted A2.1.2.1d R1 evidence and existing rolling-126 behavior.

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

**Accepted principal-study minimum:** W04 is experiment-eligible only when at least 256 eligible fitting observations are present at the origin (after the declared source-history boundary and all admission/cutoff/gap rules). This is an experimental gate, not a change to expanding preparation. It aligns the minimum with the largest rolling requirement, W03-E04's 252 fitting observations plus four preceding warm-up observations, and prevents a shorter expanding population from masquerading as a comparison with the full longest rolling matrix. It is not an assertion that 256 observations suffice for all science; show actual counts and coverage. Record a distinct `expanding_minimum_history` exclusion.

## Candidate origins and configuration populations

Generate one authoritative ordered scheduled candidate-origin sequence before outcomes. Keep every scheduled candidate, including missing origin observations, per-configuration exclusions, eligible-but-unattempted configurations, failures, cancellations, undefined values, and empty comparisons. Use the existing calendar and exact origin cutoff; never shift an origin. Preflight every configuration independently. Execute every individually eligible configuration sequentially, even if a longer window or another matrix cell is ineligible.

Keep these distinct populations, each with a stable population identity and explicit denominator:

1. Individual-configuration eligible and realized populations (each Wxx-Exx).
2. Within-window complete four-configuration eligibility and complete four-way realized execution (separate W01–W04 populations).
3. Cross-window same-transformation eligibility and realized execution (per E01–E04, with W02 reference).
4. Complete 16-configuration eligibility and complete 16-configuration realized execution.
5. Supplementary pairwise eligibility and successful execution, separately labeled by pair.

The complete 16-configuration realized cohort is the primary population for matrix-wide comparisons. It is not replaced when empty; within-window and pairwise populations are supplementary evidence, never pooled under a single label. Eligibility and execution success are different ledgers. Mathematically undefined metrics are not failures. Expected and realized all-16 common support is separately retained for levels, endpoint-aligned residuals, first differences, and second differences; pair-specific support is never substituted for it.

**Accounting examples before/after the longest rolling threshold:** with a complete uncompressed source history and candidate at eligible observation count 63, W01-E01 is eligible; W01-E02/E03/E04 are not yet all eligible, and W02–W04 are ineligible under their respective rules. At count 67, all W01 configurations are eligible. At 255 observations, W01/W02 are eligible, W03-E01/E02/E03 are eligible but W03-E04 needs 256, and W04 remains experimentally excluded. At 256, all 16 cells meet their count gates. The frozen long-history schedule has 23 candidates: ten nominal origins before the 256 threshold and 13 nominal origins at/after it. Missing/delayed rows and source policies can change actual eligibility, so the orchestrator must calculate rather than infer those totals. Complete 16-way execution can be smaller still because of independent failures.

## Frozen hypotheses and applicability

Freeze H01–H05 before implementation; do not revise them after seeing later results without explicit protocol revision.

- **H01 Local transformation invariance:** changing only total fit length must not change a causal endpoint value when authoritative endpoint identity, the exact ordered required binary64 input bit patterns, transformation/options, accepted numerical baseline/runtime and all applicable numeric context agree. The relevant input stencil is the endpoint for Identity and the endpoint plus the required preceding eligible observations for SMA-w. Require exact bitwise output equality for repeated same-operation execution; independently reconstructed references use the frozen validation tolerance below. Endpoint match alone is insufficient.
- **H02 Residual invariance:** require matching authoritative original endpoint and bitwise-identical transformed endpoint value under the same accepted numeric context; then the accepted `source endpoint - transformed output` residual must agree. Endpoint identity by itself is insufficient.
- **H03 Difference invariance:** first- and second-difference values agree only when the complete ordered two-point or three-point transformed-value stencil and its authoritative source mappings agree. Matching the final endpoint alone is insufficient. No difference may bridge an omitted/nonadjacent numerical coordinate. Numerical agreement is tested only after support/context equality is established.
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

**Source/calendar/schedule:** use the accepted `us-equity/1.0` calendar, starting at the first scheduled session on/after 2022-01-03, with exceptional closure 2023-04-03 as in the accepted fixture protocol. The 517 ordered scheduled-session dates comprise source-history ordinals 0–511 and prospective scheduled targets 512–516. For the uncompressed single-header CSV, physical source row is `s+2`; the authoritative imported mapping, not a reconstructed formula, is always the physical-row authority. Source values are generated from scheduled ordinal `s`; normal availability is exactly 22:00:00Z on the source session date; revision ID is `aetherion.synthetic.long-window.v1:{s:D4}`. The first 512 dates define the source-history boundary; targets are metadata only and never fitting observations. Calendar-derived anchors are D180=2022-09-21, D249=2022-12-29, D251=2023-01-03, D272=2023-02-02, and D511=2024-01-18. D512–D516 are 2024-01-19 and 2024-01-22 through 2024-01-25. Freeze the exact date list and its SHA-256 before the later run.

Lock regular candidates to scheduled-session ordinals `s = 62 + 21k`, `k=0..21`, and enable the specification's explicit `IncludeTerminalScheduledOrigin` policy for terminal ordinal 511 (23 candidates total). The terminal rule selects the last scheduled session on or before the inclusive source-history end ordinal, adds it only if its scheduled date is not already present, and sorts by scheduled date then scheduled ordinal. A terminal date with no source observation remains a candidate and is recorded as missing; never move it backward to find a row. A range with no scheduled session has no terminal candidate. The policy value, end ordinal, and resulting ordered schedule participate in the new specification identity; the existing rolling-126 scheduler is unchanged. This gives ten nominal early candidates before 256 eligible observations and 13 nominal candidates at/after the gate (12 stride candidates at 272–503 plus terminal 511). Actual eligibility is recomputed from admitted source observations. Five prospective targets are generated from each retained candidate using unchanged session mapping.

L07's event at 150 exits W01's 63-observation support once the origin advances past 212, W02's 126 support past 275, and W03's 252 support past 401; its later event at 320 yields a second entry/exit sequence. L08's persistent shift remains part of W04's full support after it would lie outside any sufficiently late rolling window. These are fixture facts, not event-detection tasks. The frozen candidate sequence contains origins on both sides of those transitions.

Add two explicit admission variants without mutating baseline fixtures:

- **Compressed missing-session variant:** omit the source row at scheduled ordinal 180 (D180=2022-09-21). Scheduled ordinal and deterministic fixture-generation index remain `s`; the physical CSV row is `s+2` for `s<180`, absent at `s=180`, and `s+1` for `s>180` (one header, one omitted data row). The eligible-observation coordinate is `s` before the omission and `s-1` after it. Fitting-relative coordinates are assigned independently within each realized fitting support. Do not fabricate the missing row number or preserve the baseline `s+2` formula after omission; the verified import mapping is authoritative. Freeze an independent expected date/physical-row/eligible-coordinate mapping for this variant before scientific execution and reconcile it to the imported mapping.
- **Strict delayed-observation variant:** source observation ordinal 249 (D249=2022-12-29; physical CSV row 251 with one header) is available at `2023-01-03T23:00:00Z`. Candidate ordinal 251 (D251=2023-01-03; physical CSV row 253) retains its own 22:00:00Z availability and uses the exact 22:00:00Z information cutoff. The ordinal-249 row is therefore excluded from both fitting and warm-up at candidate 251, then admitted at a later eligible origin, including candidate 272 (D272=2023-02-02). At candidate 251, 251 observations are admitted from ordinals 0–251. W01's exact 63-observation fit is ordinals 188–248, 250, 251; W02's exact 126-observation fit is ordinals 125–248, 250, 251. Their separate SMA warm-ups precede those starts: W01 SMA-2 uses 187, SMA-3 uses 186–187, SMA-5 uses 184–187; W02 SMA-2 uses 124, SMA-3 uses 123–124, SMA-5 uses 121–124. W03 cannot meet 252 fitting observations, so no W03 fit or warm-up is created; W04 is below its 256-observation experiment minimum. At candidate 272, the delayed row is admitted and the 273-observation history meets W03 and W04 gates; W03 SMA-5 uses its exact four observations preceding the 252-observation fit, while W04 still has no external warm-up. No requested rolling count is shrunk and no origin is moved.

Each fixture variant has a distinct source fingerprint. For deterministic fixture files, compute the imported source SHA-256 over the exact UTF-8 bytes (no BOM, LF line endings, fixed header, invariant values and UTC timestamps, deterministic row order); the delayed timestamp changes those bytes. The compressed fixture also has a different byte stream and imported physical row mappings. Retain the canonical fixture descriptor (variant ID, omitted ordinal if any, availability override if any) with the source identity. These synthetic sources are not market evidence.

For every candidate and configuration, retain the original scheduled-session ordinal, fixture-generation index, physical source-row number when present, global eligible-observation coordinate, and fitting-relative coordinate as distinct fields. Never derive one from another after import.

Final fixture IDs, bytes/fingerprints, numerical tolerances, import metadata, and target/calendar list must be frozen before A2.1.2.2a.3 executes. No new fixture is generated or studied in this protocol milestone.

## Shared fitting-support and preparation evidence

Within each window policy, retain one authoritative immutable fitting-support snapshot per origin whenever at least one configuration is eligible. The first eligible E configuration in canonical order supplies the snapshot after independent integrity validation; every other eligible configuration in that same declared identical-support group must match both the support identity and the complete ordered mapping/value/provenance sequence. A contradiction is fatal. Ineligible cells do not contribute partial support and do not invalidate otherwise consistent eligible cells. If no cell in a window is eligible, retain no fitting snapshot for that window. Never share snapshots across W policies.

Each configuration separately retains its eligibility/exclusion, combined configuration identity, transformation identity, exact warm-up identity, reference to the window snapshot when eligible, expected output length, and expanding omitted-prefix metadata. Warm-up support remains separate from fitting support. At the structural maximum, the four snapshots contain `63+126+252+600=1,041` fitting mappings per complete origin, or 266,496 mapping entries across 256 origins. Rolling warm-up reference occurrences are `3*(0+1+2+4)=21` per complete origin, or 5,376 across 256; W04 has no external warm-up. These are retained snapshot objects/references, not all temporary preparation allocations. A maximum of four window snapshot objects is retained per origin (1,024 total); configuration references to those snapshots are separately counted.

Preparation may transiently construct independent per-transformation support arrays before identity/direct-support reconciliation. At most `4*(63+126+252+600)+21=4,185` fitting/warm-up mapping-value entries are requested per complete origin by that preparation pattern, or 1,071,360 across 256 origins. Temporary transformation/comparison buffers are a separate future implementation bound and must not be hidden in retained-object counts or represented as a total-process-memory guarantee.

## Accepted implementation facts reviewed

The existing immutable preparation API already supports `ExpandingHistory` and `RollingObservationCount`, has a 100,000 prepared-observation ceiling, and distinguishes insufficient fitting history/warm-up. The transformation configuration already derives exact 0/1/2/4 rolling context and preserves expanding omitted prefixes. The accepted descriptive experiment specification fixes `FittingObservationCount=126`, four E01–E04 configurations, and a 2,000-origin/8,000-preflight-record bound. The new design does not reinterpret or change those contracts or the existing runner's snapshot behavior. The separate fixed-purpose orchestrator and compatibility recommendation is in [A2.1.2.2a architecture](A2_1_2_2A_ARCHITECTURE.md).

## Scope and next gate

A2.1.2.2a.0 is documentation-only. Do not change production C#, adapters, existing contracts/tests, TensorSpace, A1 identities, artifacts, CLI, or runner; do not execute the synthetic fixture proposal or measure its performance. Stop for architectural and scientific protocol review. Later stages are separate acceptance gates in [the implementation plan](A2_1_2_2A_IMPLEMENTATION_PLAN.md).

## A2.1.2.2a.1 implementation clarifications

The preceding status and scope paragraphs describe the accepted 2a.0 protocol-only stage. They are superseded for the separately authorized 2a.1 implementation by [the specification and preflight record](A2_1_2_2A_1_SPECIFICATION_AND_PREFLIGHT.md). The resolved request now binds the calendar-resolved ordered schedule and explicit terminal policy. The fixed matrix and resource policies are immutable; candidate and cell order is deterministic; ordinary per-cell exclusions do not invalidate independently eligible cells; fatal source/support mismatch, effective resource rejection, and cancellation do not publish a completed result.

Clarifications adopted for this implementation: W04 has zero external warm-up and uses a separate 0/1/2/4 expanding omitted-prefix contract; expected support domains are levels, endpoint-aligned residuals, first differences, and second differences; C03 primary and supplementary support roles are distinct; the matrix population is one shared unique key, yielding 57 rather than 58 distinct population keys; and effective experiment-wide diagnostic/warning limits are 100,000/1,000,000 references. Detailed canonical schemas, actual ownership, independently calculated known answers, tests, and limitations are in [the identity and resource contract](A2_1_2_2A_1_IDENTITY_AND_RESOURCE_CONTRACTS.md). No numerical or scientific experiment has been executed.

## A2.1.2.2a.3.1 frozen preparation addendum

The separate preparation draft starts from CF1 R3.1 baseline `06fcd2fd272921fb5ee0fb3c0cab0224e5039230` and freezes the existing L01-L15 formulas, 517-date calendar, and `s = 62 + 21k` schedule without changing S01-S13 or the accepted 1d scientific metric/tolerance definitions. The exact ordered date-list bytes are ASCII ISO dates with one LF after each date; their SHA-256 is `9bc40a62507b6cccd2afbcf47d6018ab847da653c43a2be2eef9fb9ea37463e6`. The Python source generator records its version and runtime-sensitive binary64 trigonometric limitation; production import values are independently checked against the .NET `Math.Sin/Cos` and decimal-rounding contract before preflight. Cross-runtime `sin/cos` results are not claimed bit-identical; any difference after the accepted six-decimal rounding is a verification failure, not a permitted formula change.

The 45 frozen source files comprise 15 fixtures and the separately identified baseline, compressed-D180, and delayed-D249 variants. Each has 512 source-history rows except compressed-D180 (511); the source history ends at scheduled ordinal 511, and D512-D516 remain metadata-only prospective targets. Exact CSV bytes, source hashes, import IDs, dataset fingerprints, physical-row mappings, variant metadata, and candidate-level preflight identities are recorded in the versioned frozen fixture manifest under `docs/evidence/A2_1_2_2A_3_1_source_fixtures/`. The source-only manifest deliberately remains an independent source-generator oracle; its production-import fields are completed only in the separate frozen manifest after authoritative import.

All 45 authoritative preflight requests completed without numerical execution. Each has 23 ordered candidates; the baseline sources have 271 eligible cells and compressed/delayed sources have 270. The schedule retains ten nominal early origins and thirteen nominal complete-matrix origins; actual cell admission is computed from strictly available imported observations, including the terminal origin with missing prospective observations where applicable. Independent candidate evidence records exact fitting/warm-up membership, target dates, configuration/population/support identities, and retained/temporary resource counts. No candidate schedule, support, or effective limit is altered to obtain admission.

## Frozen qualitative expectations (not result criteria)

- L01 is constant and L02/L03 are exact opposing ramps; these are baseline checks for window-size, omitted-prefix, and transformation-boundary behavior, not a rule for choosing a window.
- L04 alternates and L05/L06 provide periodic or mixed-periodic inputs; L10-L12 combine trend/periodic/irregular components under the frozen formulas.
- L07's event at 150 leaves W01/W02/W03 supports after origins pass 212/275/401, respectively; the event at 320 creates a later entry/exit sequence. L08's shift remains in expanding history even when it leaves rolling supports.
- L09 reverses slope at 150. L14 introduces a persistent shift at 210, and L15 separates event sensitivity at 80 and 300.
- L13 is a deterministic irregular-cent stream. These signals support protocol-conformance comparisons only; no event detector, prediction, trading, optimization, or post-result window selection is defined.

The preparation boundary ends at frozen inputs, authoritative import/preflight evidence, independent verification, and bounded validation-only evidence transport. It does not execute transformations or metrics for L01-L15, and it yields no scientific conclusion. Full scientific execution requires its own authorization and frozen execution/acceptance gate.
