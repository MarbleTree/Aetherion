# Aetherion A2.1.2.2a.0 — Comparison and Metric Specification

**Status: Architect-approved comparison decisions; R1 documentation refinement.** The C01/C02/C03 families, complete-16 primary cohort, supplementary populations, typed signed-difference identifiers, support domains, and denominator policy are accepted. Exact result and aggregate inventories below are frozen for resource derivation; derived resource ceilings remain provisional until implementation-stage validation. No metric or comparison implementation is authorized. This composes accepted A2.1.2.1 measurements and four paired metrics without changing their meaning or fixed rolling-126 results.

## Comparison coordinate and provenance model

An endpoint is matchable across windows only by its authoritative source observation identity, not by a local fitting coordinate. The identity key must include verified import/source content identity, instrument, currency, price basis/adjustment, session date, source row, `DataAvailableAtUtc`, provider revision, availability-evidence classification, and the declared admission/cutoff policy. Exact relevant availability/revision metadata must agree. Keep the full source mapping and all original coordinates on each side.

For every retained result, preserve independently:

- original fitting-relative coordinate for that configuration;
- local numerical index in that configuration's realized transformed series;
- numerical evaluation coordinate (including half-step/whole-step convention for differences);
- causal availability coordinate;
- authoritative source observation mapping; and
- an optional explicit common-comparison coordinate/key.

In expected preflight support, keep the following fields distinct: **expected result-series local index** identifies the result slot; **transformed-value operand local index** identifies each source value in a level/residual or complete difference stencil; **original fitting-relative coordinate** comes from the authoritative preparation mapping; **expected numerical evaluation coordinate** identifies where the value is evaluated; and **expected causal availability coordinate** identifies the latest required input. For an endpoint at fitting coordinate `e`, levels and endpoint-aligned residuals use evaluation/availability `e/e`; first differences use `e−0.5/e`; second differences use `e−1/e`. Preserve all ordered source mappings in each stencil. Expanding-series result-local indices are adjusted by the exact 0/1/2/4 omitted prefix; the original fitting coordinate is never renumbered. These are expected coordinates only; preflight does not calculate transformed values.

A common coordinate is an additional comparison representation only. It never replaces original values or mappings, nor changes effective signal identity. Two rows can be the same source endpoint while their fitting-relative coordinates and local indices differ.

Keep four independent predicates in evidence and identities: (1) **authoritative endpoint match**—the full verified source/import and availability identity above agrees; (2) **ordered source-stencil match**—all one, two, or three source endpoints in the declared ordered stencil agree; (3) **exact local transformation-context match**—the exact ordered required binary64 input bit patterns, transformation/options, accepted numerical baseline/runtime and applicable numeric context agree; and (4) **numerical agreement**—the measured values satisfy the applicable exact or independent-reference rule. Support membership depends on endpoint/stencil identity, never on numerical equality. Each predicate is recorded independently; none implies the others.

Represent local transformation-context equality by independently reproducible support evidence, not copied per-output input arrays. Reconstruct the exact ordered Identity/SMA-w inputs from the immutable window fitting snapshot, exact rolling warm-up snapshot where applicable, transformation options, and original source coordinates. These snapshots retain all required values, source mappings, and provenance. The context-equality result is not established if the reconstruction or accepted numerical-context comparison is incomplete; do not infer it from endpoint equality alone.

## C01 — Within-window transformation comparison

Compare E01 with E02, E03, and E04 separately inside each W01–W04 policy. The existing four paired metric identifiers remain the only C01 scalar comparison metrics:

1. `aetherion.descriptive.comparison.roughness-ratio.v1`;
2. `aetherion.descriptive.comparison.roughness-reduction.v1`;
3. `aetherion.descriptive.comparison.net-change-difference.v1`; and
4. `aetherion.descriptive.comparison.first-difference-direction-agreement.v1`.

For rolling windows, Identity and every SMA must use exactly the same ordered fitting support; the SMA warm-up is separate and is not included in the fitting support. The realized transformed levels and residuals align to every fitting endpoint; first/second difference support is the appropriate contiguous stencil (N-1/N-2) unless an operation failed. Requested rolling counts are never changed.

For expanding windows, retain full transformation outputs. Match levels and endpoint residuals on their valid authoritative endpoint intersection. Compute first/second differences over each configuration's complete transformed output **before** endpoint matching. Do not truncate before difference calculation, bridge an omitted prefix, or require equal output lengths. Each metric records its exact support and denominator.

Metric support/formula for both policies:

- **Roughness:** RMS of raw first-difference values on the pair's matched first-difference endpoints; ratio is transformed RMS divided by Identity RMS. If Identity RMS is exactly zero, ratio and reduction are mathematically undefined with `undefined.zero-denominator`. Reduction is `1 - ratio`, unclamped.
- **Net-change difference:** use the first and last common level endpoints; calculate each signal's last-minus-first change over this same matched interval, then transformed minus Identity. This prevents unequal expanding output prefixes from changing the comparison interval.
- **Direction agreement:** classify each matched adjacent difference using each signal's own adjacent levels and the accepted deadband. Retain numerator, denominator, and full 3x3 Down/Flat/Up contingency table in fixed order; both Flat counts as agreement.

For a complete expanding source of N points: Identity outputs `0..N-1`, SMA-2 `1..N-1`, SMA-3 `2..N-1`, SMA-5 `4..N-1`. Thus level/residual intersections start at coordinate 1/2/4 for E01 against E02/E03/E04. First differences are matched only after deriving them over each complete series; their earliest common endpoints are 2/3/5 respectively. Second differences have their own, later endpoint intersection (3/4/6). These counts differ by pair and must be retained, not coerced to one common length.

C01 has four primary within-window populations `P-C01-W01-FOURWAY` through `P-C01-W04-FOURWAY` and 12 supplementary pair populations `P-C01-Wxx-E01-E0y` (y=2,3,4). The primary membership requires all four cells in the window to be eligible and successfully realized; a supplementary membership requires only that E01 and the named E0y cell be eligible and successful. Pair and four-way records reference the same immutable C01 pair evidence where both apply; do not duplicate that evidence or substitute one population for the other. The expected-origin denominator for every population is the complete frozen candidate schedule.

## C02 — Full-window descriptive sensitivity

Compare the complete descriptive results for the same transformation across policies, always with rolling W02 (126) as reference: W01 vs W02, W03 vs W02, and W04 vs W02, separately for E01–E04. This makes 12 fixed comparison groups. Preserve each side's full-window results without cropping or treating their underlying populations as equal. Retain all original metric values/statuses, observation counts, support counts, source-history boundaries, fitting/warm-up boundaries, and coverage.

Use the existing descriptive metric IDs for the values themselves. Add one generic signed-difference metric identifier:

`aetherion.descriptive.window-sensitivity.full-window.signed-difference.v1`

Each record is keyed by comparison group and existing descriptive metric ID, and retains reference value/status, comparison value/status, numerical unit, and `comparison - W02 reference` when both sides are defined and units match. It is not defined if either side is mathematically undefined/unavailable; preserve the two original statuses and reason codes. Counts and source boundaries are separate dimensions. Do not add ratios, standardized scores, composite sensitivity scores, or reuse C01's matched-support IDs for these unmatched populations. Report signed differences rather than a menu of ratios.

For each fixed comparison, use a stable pair population `P-C02-Wxx-W02-Exx` (Wxx is W01, W03, or W04) and the separate primary matrix population `P-MATRIX16-REALIZED`. The pair population requires both cells to be eligible and successful; the primary population requires all 16 cells to be eligible and successful. Retain all 12 pair populations even when their supports/cohorts differ. Pair and primary C02 summaries are separate; the primary cohort is never silently replaced by pairwise eligibility.

## C03 — Common-coordinate sensitivity

For each transformation, compare W01, W03, and W04 separately against W02 using genuinely shared endpoints and required stencils. This is 12 fixed window-pair/transformation groups. It is designed to distinguish coverage effects from numerical/boundary effects; it is not the C02 full-population comparison.

Use four distinct support domains:

- **Levels:** intersection of source endpoint identities with realized transformed values.
- **Endpoint-aligned residuals:** intersection of source endpoint identities for which original endpoint and transformed value are both present. Compare accepted residual `original - transformed` values.
- **First differences:** match ordered two-endpoint stencils `(previous source identity, endpoint source identity)` and preserve the original difference mapping/evaluation coordinate. Matching only the final source endpoint is insufficient.
- **Second differences:** match ordered three-endpoint stencils `(two-back identity, previous identity, endpoint identity)`. Matching the final endpoint alone is insufficient.

A missing or nonadjacent numerical coordinate invalidates the relevant stencil; never bridge it. Under compressed eligible-observation policy, two adjacent eligible observations may be nonadjacent calendar dates, but they remain adjacent numerical observations only if their full source mappings and consecutive local numerical coordinates agree on both sides. A calendar gap is not itself a fabricated sample or an automatic numerical discontinuity.

Each C03 coordinate record retains left/right authoritative mapping for every source operand in the support/stencil, each side's fitting-relative coordinate, local numerical index, numerical evaluation and causal availability coordinates, exact support/stencil identities, left/right numeric value, and signed difference `left policy value - W02 value`. The shared pointwise identifier is:

`aetherion.descriptive.window-sensitivity.common-coordinate.signed-difference.v1`

The support-domain enum and metric identity are explicit; no single ambiguous “common length” is allowed. At each origin, report pair-specific intersection size and support digest. Pairwise C03 populations use `P-C03-Wxx-W02-Exx`; complete-16 C03 summaries use `P-MATRIX16-REALIZED`. Separately retain expected and realized all-16 support for levels, endpoint-aligned residuals, first differences, and second differences. The all-16 support identity binds the complete ordered W01-E01 through W04-E04 inventory and the support-domain/stencil schema; it does not bind or assume one shared transformation identity.

Expected support is `UnavailableDueToIneligibleConfiguration` if any required configuration is ineligible. If all required configurations are eligible, calculate the endpoint/stencil intersection from their independently expected outputs; an intersection of zero is `DefinedEmpty`, not unavailable. Realized support is `UnavailableDueToExpectedSupport` when expected support is unavailable, or `UnavailableDueToConfigurationFailure` when any required execution fails. Otherwise compute the realized intersection; it may be `Available` or `DefinedEmpty`. A successful result missing a coordinate required by its expected support is a fatal support-integrity contradiction. Do not treat an unavailable set as an empty set and never substitute pair-specific support for all-16 support. Pointwise differences are emitted only for realized common keys; retain expected-key count, realized-key count, unavailable status/reason, and coverage.

Expected and realized support have separate state/identity records. When every required execution succeeds, realized membership must exactly equal the expected ordered key set; both identities reference the same immutable key array rather than retaining duplicate arrays. If an execution fails, realized state is unavailable and has no realized-key array. This sharing applies only to identical evidence for the same declared pair/domain or all-16/domain; it never merges pair-specific support with all-16 support, nor different domains.

C03 summarizes the per-origin signed differences over matched points using a defined arithmetic mean per support domain, with matched count and denominator. It retains all individual coordinate values. This is a metric over a matched observation set and is distinct from each configuration's full-window metric and from the equal-origin mean of those per-origin summaries. No median, quantiles, confidence intervals, significance tests, or composite score are introduced.

## Worked common-support examples

Use a complete eligible source indexed by authoritative observation keys `q0,q1,…`; this notation does not assert dates are consecutive calendar sessions.

1. **W01-63 vs W02-126, same origin:** W01 fit keys `q(N-63)..q(N-1)`, local fit coordinates `0..62`; W02 `q(N-126)..q(N-1)`, coordinates `0..125`. Shared level/residual endpoints are the last 63 keys. First-difference stencils share the last 62 endpoints (start at `q(N-62)`), and second-difference stencils share the last 61 endpoints (start at `q(N-61)`). The same endpoint q(N-1) is local coordinate 62 in W01 and 125 in W02. For a fixed trailing SMA-w, outputs on shared endpoints agree when each side has the same preceding `w-1` admitted observations; the extra earlier W02 population may change its full-window statistics, not those common local values.
2. **W02-126 vs W03-252:** shared levels/residuals are 126 source identities, first differences 125 endpoint stencils, second differences 124 three-point stencils. The latest endpoint is local coordinate 125 in W02 and 251 in W03. Do not match by those local integers. If all common endpoint contexts agree, local causal SMA values and differences agree under H01/H03; full-window summaries may differ.
3. **Rolling vs expanding:** at a complete-history origin with N observations, expanding coordinates are `0..N-1` while W02 coordinates are `N-126..N-1` (locally `0..125`). Shared levels/residuals have 126 endpoints; first-difference support has 125; second differences have 124. E02/E03/E04 also omit expanding prefixes 1/2/4. The endpoint identities map those different coordinates; local coordinate-number equality is neither required nor sufficient.
4. **Different expanding output lengths:** at N=8, Identity has 8 values at `0..7`, SMA-2 has 7 at `1..7`, SMA-3 has 6 at `2..7`, SMA-5 has 4 at `4..7`. Do not discard Identity's prefix. Pair-specific level intersections with Identity begin at 1, 2, and 4; first- and second-difference supports start later because differences are calculated before matching.
5. **Genuine missing session under compressed eligible-observation policy:** source rows exist for sessions q0/date d0 and q1/date d1, the scheduled session d2 is genuinely absent, and next eligible source row is q2/date d3. Numerical indices are 0,1,2; preserve dates, row IDs, and missing-session diagnostic separately. The q1→q2 first difference is one eligible-observation step across a calendar gap. Match it only to another configuration with the identical ordered `(q1,q2)` stencil; never insert d2 or bridge across a missing numerical coordinate.
6. **Strict delayed observation:** an otherwise valid row has availability 23:00Z but the exact candidate-origin cutoff is 22:00Z. It is excluded from fit and warm-up. Required rolling counts are not reduced; the affected configuration is ineligible if the remaining admitted support cannot meet its exact count. Expanding history starts at the earliest admitted observation and may fail its separate 256-observation study minimum. Its absent endpoint is not a common-coordinate match. A later origin can use the row only when its cutoff admits it.

All examples preserve exact session date, source row, availability/revision evidence and source identity. Equal endpoint identity does not imply equal local coordinate numbering.

## Frozen populations and exact inventories

Let `C` be the complete ordered scheduled-candidate count (at most 256). Every population record has expected-origin denominator `C`; eligibility, attempt, success, failure, undefined/unavailable metric, and realized-membership counts are retained independently. A metric contributes a value only when its named population and metric status permit it. The table fixes the population keys and membership; pairwise evidence never fills an empty primary cohort.

| Stable population ID | Family/key | Membership rule | Expected denominator | Status |
|---|---|---|---:|---|
| `P-IND-Wxx-Exx` | Individual cell Wxx-Exx | That cell's independent eligibility and successful execution | C | Supplementary cell evidence |
| `P-C01-Wxx-FOURWAY` | C01 window Wxx | All four transformations in Wxx eligible and successful | C | Primary within-window C01 |
| `P-C01-Wxx-E01-E0y` | C01 pair | E01 and E0y in Wxx eligible and successful | C | Supplementary pair evidence |
| `P-C02-Wxx-W02-Exx` | C02 same-transformation pair | Both named cells eligible and successful | C | Supplementary full-window sensitivity |
| `P-C03-Wxx-W02-Exx` | C03 common-coordinate pair | Both named cells eligible and successful; support domain then determines points | C | Supplementary pair evidence |
| `P-MATRIX16-REALIZED` | Primary complete matrix | All 16 cells eligible and all 16 executions successful | C | Primary matrix-wide population for configuration, C02 and C03 summaries |

`x`/`y` in the identifiers are replaced with the literal stable IDs; the canonical key order is W01, W02, W03, W04, then E01, E02, E03, E04, with the three C01 pairs ordered E02, E03, E04. C02/C03 comparison groups order alternate windows W01, W03, W04 against reference W02, then E01–E04. Population rows are retained for every candidate, including empty, ineligible, unattempted, failed, undefined, and unavailable outcomes.

The following inventory is exact at the frozen structural maxima `C=256`, `N_W04=600`; it is not an empirically measured study result. “Comparison metric rows” are retained status/value records even when unavailable. C01 support rows represent levels/residual endpoints with one shared endpoint domain, first-difference stencils, and second-difference stencils (three support rows per pair); C03 has four distinct domains.

| Inventory | Per candidate | Maximum retained |
|---|---:|---:|
| Candidate-origin records | 1 | 256 |
| Configuration/preflight records | 16 | 4,096 |
| Configuration metric records | 16 × 16 (14 scalar, 2 series) | 65,536 |
| Origin-population membership records | 58 (16 individual; 4 C01 four-way; 12 C01 pair; 12 C02 pair; 1 C02 complete-16; 12 C03 pair; 1 C03 complete-16) | 14,848 |
| C01 comparison groups / metric rows | 12 / 48 | 3,072 / 12,288 |
| C01 support-domain rows / matched coordinate-pair point records | 36 / up to 9,312 | 9,216 / 2,383,872 |
| C02 comparison groups / metric rows | 12 / 168 | 3,072 / 43,008 |
| C02 side/difference numeric values | 12 × 14 × 3 | 129,024 |
| C03 comparison groups / domain summary rows | 12 / 48 | 3,072 / 12,288 |
| C03 matched point records / left-right-difference numeric values | up to 5,004 / 15,012 | 1,281,024 / 3,843,072 |
| Pair-specific support-domain rows (C01+C03) | 84 | 21,504 |
| All-16 support-domain records / common endpoint-stencil keys | 4 / up to 249 | 1,024 / 63,744 |

The C01 matched-point maximum is 9,312 per candidate: 3,942 rolling points across W01–W03 plus 5,370 expanding points at N=600. Its ordered source-stencil operand slots are 18,600 per candidate. C03 has 5,004 pairwise points per candidate: 4 × (63+63+62+61) for W01, 4 × (126+126+125+124) for W03-vs-W02, and the same maximum for W04-vs-W02. C03 source-stencil operand slots are 8,724 per candidate. The all-16 maximum is 63 levels + 63 residual endpoints + 62 first stencils + 61 second stencils = 249 keys; their complete ordered source operands total 433 keys per candidate. These are separate pairwise and all-16 inventories.

### Frozen aggregate inventory

All aggregate records preserve expected denominator `C`, eligible/attempted/successful/failed counts for their named population, undefined/unavailable counts, defined-value coverage, and individual origin value/status in canonical candidate order. For C02, each of the 14 metric IDs produces three separately keyed aggregate rows (W02 reference value, alternate-window value, signed difference). C03 produces one per-origin mean of pointwise signed differences for each group/domain; aggregate rows summarize those per-origin means equally by origin.

| Aggregate family | Exact key inventory | Rows | Population role |
|---|---|---:|---|
| Individual-cell scalar metrics | 16 configurations × 14 scalar IDs | 224 | Supplementary `P-IND` |
| Within-window complete-four cell metrics | 4 windows × 4 cells × 14 IDs | 224 | Supplementary per-window `P-C01-Wxx-FOURWAY` |
| Complete-16 cell metrics | 16 configurations × 14 IDs | 224 | Primary `P-MATRIX16-REALIZED` |
| C01 scalar comparison metrics | 4 windows × 3 pairs × 4 metric IDs × 2 populations | 96 | Four-way primary plus pair-specific supplementary |
| C02 side values and signed differences | 12 groups × 14 IDs × 3 value roles × 2 populations | 1,008 | Pair-specific plus complete-16 primary |
| C03 domain mean differences | 12 groups × 4 domains × 2 populations | 96 | Pair-specific plus complete-16 primary |
| **Total aggregate records** |  | **1,872** |  |

There are at most 1,872 × 256 = **479,232 individual aggregate-origin value slots** and three final summary values (mean/minimum/maximum) per aggregate row, or **5,616** summary numeric values. A value slot remains retained with its status when undefined/unavailable; it is not silently removed from the denominator. The evidence underlying primary and supplementary summaries is shared by reference when the comparison result is the same; aggregate rows and their population counts remain distinct. The complete-16 scalar metric inventory is exactly the 16×14 configuration metrics, 12×14×3 C02 fields, and 12×4 C03 domain means; C01 is summarized only in its within-window four-way and separately labeled pairwise populations.

## Aggregation and denominator contract

Retain equal-origin weighting and each origin's own metric values. For every aggregate key in the frozen inventory, record expected, eligible, attempted, successful, failed, defined, mathematically undefined, unavailable, and exclusion counts; coverage numerator and denominator; mean, minimum, maximum; and the ordered individual origin values/statuses. Counts must reconcile. Exclusions, failures, undefined measurements, eligible-not-attempted work, and incomplete expected support remain separate. Use the declared expected-origin population as denominator; do not drop failures/undefined origins to improve coverage.

Keep these distinct:

- **Mean of per-origin metrics:** each origin contributes one defined scalar, irrespective of how many observations its fitting window contains.
- **Matched-observation metric:** calculation over a declared pair-specific or fixed common endpoint set; retain matched count/support identity.
- **Full-window metric:** calculation over that configuration's complete admitted output/population; retain its coverage and boundaries.

Do not pool raw observations across windows/origins or give long windows greater origin weight. Do not mix population labels in a single aggregate. Do not introduce median, quantiles, confidence intervals, inferential tests, rankings, or optimization. Overlapping windows/origins are dependent.

## Numerical validation criteria

Independently verify exact support membership, endpoint/stencil source mapping, IDs, units, metric inventories, count reconciliation, statuses, denominator, and direction contingency cells. Numeric values are checked under the frozen tolerance in the protocol, while repeated adapter calls over identical complete inputs under the identical accepted runtime and numerical context must be bitwise invariant. A failed operation, missing support, empty support, or mathematical undefined result is not rounded into a successful number. Refer to [the training-window protocol](A2_1_2_2A_TRAINING_WINDOW_PROTOCOL.md) and [architecture](A2_1_2_2A_ARCHITECTURE.md).

## A2.1.2.2a.1 support and population clarifications

The implementation candidate and exact object representation are documented in [the 2a.1 preflight record](A2_1_2_2A_1_SPECIFICATION_AND_PREFLIGHT.md) and [identity/resource contract](A2_1_2_2A_1_IDENTITY_AND_RESOURCE_CONTRACTS.md). During preflight, C01 expected support is retained for 12 within-window identity-versus-SMA pairs over levels, residuals, and first differences. C03 retains 12 same-transformation cross-window pair supports over all four domains plus a separate complete-16 support over those domains. C02 retains each side's independent full-window cell support and does not intersect or crop the series. No realized support or comparison arithmetic is generated.

**N1 correction:** C01 matched-support roughness later requires the actual matched first-difference population. Reuse of full-series RMS is valid only after exact support and numerical-operation equivalence is demonstrated. The 34,640 invocation estimate elsewhere in the R1 proposal remains provisional, not an accepted execution ceiling; reconcile C01 and C03 operations before 2a.2.

**N2 correction:** primary C03 summaries are complete-16 eligible/realized and select the all-16 domain keys for the designated pair. Supplementary C03 summaries use the pair-specific eligibility and support. Keep both support identities and distinct aggregate roles; a pair-specific superset is not a substitute for matrix-wide support.

**N4 correction:** there are 57 unique membership keys (16 individual, 4 within-window complete-four, 12 C01, 12 C02, 12 C03, one shared matrix key), not 58 unique keys. C02/C03 family associations reference the one shared matrix membership record where applicable. At 256 candidates the unique origin-population maximum is 14,592.

## A2.1.2.2a.1 acceptance reconciliation

A2.1.2.2a.1 R1 is architecturally accepted at `b650a900caacebecbe0cef2b5e3461a4aa61759c`; no standalone R2 is required. The implemented C01 support inventory is three domains (levels, endpoint-aligned residuals, first differences) for 12 pairs, not the older provisional second-difference-inclusive inventory. The unique population count is 57, with the C02/C03 complete-matrix roles sharing one population record. The previously proposed 34,640 numerical-adapter ceiling is provisional only. N1 requires 2a.2 to calculate actual matched-support RMS and to distinguish adapter invocations, underlying TensorSpace operations, cumulative work, retained evidence, peak logical scratch, and per-operation `NumericBudget` semantics. The current preflight's combined cap remains unchanged and is not a pure retention limit. N3 independent study-level verification remains deferred to 2a.3.

## A2.1.2.2a.2 CP2 implementation reconciliation

CP2 is an implementation candidate, not architectural acceptance. Its C01 roughness calculations use both Identity and alternate RMS on exactly the same ordered matched first-difference support. Reuse of a full-series RMS is only valid after exact support/local-index/value/operation/context equivalence is demonstrated independently for that operand. The approved upper is 3,840 matched RMS calls (3,072 identity plus up to 768 additional alternate calls), 50,768 adapter invocations and 71,248 TensorSpace reservations; unused exact-equivalent operations need not be invoked. Exact-zero denominator remains mathematically undefined.

Implementation representation is 12 C01 groups, 12 C02 groups and 24 C03 role-specific groups per candidate; C03 has four domain summaries per group. Corrected C02 evidence is 168 metric records per candidate (43,008 structural) and up to 129,024 scalar-value occurrences. C03 primary selection is derived from all-16 support while each retained primary point stores only its designated operand pair and shared all-16 support provenance. The structural primary bounds are 764,928 points and 2,660,352 pair operands. C01's 9,336-point per-origin N=600 formula yields a 2,390,016 naive product, a 2,096,256 schedule-aware bound and the unchanged 2,383,872 effective cap.

Exactly 57 unique populations and 1,872 aggregate rows are retained. Aggregates use successful defined evidence only, equal-origin weighting and TensorSpace descriptive statistics; there is no supplementary fallback. See [CP2 comparison and aggregation evidence](A2_1_2_2A_2_COMPARISON_AND_AGGREGATION.md) for record/point/operand/value distinctions and failure semantics. Full independent study validation remains deferred to 2a.3.
