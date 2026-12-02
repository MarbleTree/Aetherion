# Aetherion A2.1.2.2a.0 — Comparison and Metric Specification

**Status: Proposed comparison contract for review; no metric or comparison implementation is authorized.** It composes accepted A2.1.2.1 descriptive measurements and four paired metrics without changing their meaning or fixed rolling-126 results. Proposed identifiers below require review and versioned implementation.

## Comparison coordinate and provenance model

An endpoint is matchable across windows only by its authoritative source observation identity, not by a local fitting coordinate. The identity key must include verified import/source content identity, instrument, currency, price basis/adjustment, session date, source row, `DataAvailableAtUtc`, provider revision, availability-evidence classification, and the declared admission/cutoff policy. Exact relevant availability/revision metadata must agree. Keep the full source mapping and all original coordinates on each side.

For every retained result, preserve independently:

- original fitting-relative coordinate for that configuration;
- local numerical index in that configuration's realized transformed series;
- numerical evaluation coordinate (including half-step/whole-step convention for differences);
- causal availability coordinate;
- authoritative source observation mapping; and
- an optional explicit common-comparison coordinate/key.

A common coordinate is an additional comparison representation only. It never replaces original values or mappings, nor changes effective signal identity. Two rows can be the same source endpoint while their fitting-relative coordinates and local indices differ.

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

C01 populations are separately labeled: within-window four-way eligible and realized origins for each Wxx are the primary within-window evidence; supplementary pairwise origins are eligible and successfully realized for the specific E01/E0x pair. A pairwise result never replaces a four-way summary.

## C02 — Full-window descriptive sensitivity

Compare the complete descriptive results for the same transformation across policies, always with rolling W02 (126) as reference: W01 vs W02, W03 vs W02, and W04 vs W02, separately for E01–E04. This makes 12 fixed comparison groups. Preserve each side's full-window results without cropping or treating their underlying populations as equal. Retain all original metric values/statuses, observation counts, support counts, source-history boundaries, fitting/warm-up boundaries, and coverage.

Use the existing descriptive metric IDs for the values themselves. Add one generic signed-difference metric identifier, proposed:

`aetherion.descriptive.window-sensitivity.full-window.signed-difference.v1`

Each record is keyed by comparison group and existing descriptive metric ID, and retains reference value/status, comparison value/status, numerical unit, and `comparison - W02 reference` when both sides are defined and units match. It is not defined if either side is mathematically undefined/unavailable; preserve the two original statuses and reason codes. Counts and source boundaries are separate dimensions. Do not add ratios, standardized scores, composite sensitivity scores, or reuse C01's matched-support IDs for these unmatched populations. Report signed differences rather than a menu of ratios.

The full-window comparison population consists of same-transformation configurations individually eligible at each origin; report pair-specific eligibility and successful execution. A separately labeled complete-16 population may be used for directly comparable matrix-wide summaries; do not mix it silently with the pairwise population.

## C03 — Common-coordinate sensitivity

For each transformation, compare W01, W03, and W04 separately against W02 using genuinely shared endpoints and required stencils. This is 12 fixed window-pair/transformation groups. It is designed to distinguish coverage effects from numerical/boundary effects; it is not the C02 full-population comparison.

Use four distinct support domains:

- **Levels:** intersection of source endpoint identities with realized transformed values.
- **Endpoint-aligned residuals:** intersection of source endpoint identities for which original endpoint and transformed value are both present. Compare accepted residual `original - transformed` values.
- **First differences:** match ordered two-endpoint stencils `(previous source identity, endpoint source identity)` and preserve the original difference mapping/evaluation coordinate. Matching only the final source endpoint is insufficient.
- **Second differences:** match ordered three-endpoint stencils `(two-back identity, previous identity, endpoint identity)`. Matching the final endpoint alone is insufficient.

A missing or nonadjacent numerical coordinate invalidates the relevant stencil; never bridge it. Under compressed eligible-observation policy, two adjacent eligible observations may be nonadjacent calendar dates, but they remain adjacent numerical observations only if their full source mappings and consecutive local numerical coordinates agree on both sides. A calendar gap is not itself a fabricated sample or an automatic numerical discontinuity.

Each C03 coordinate record retains left/right authoritative mapping, each side's fitting-relative coordinate, local numerical index, numerical evaluation and causal availability coordinates, exact support/stencil identities, left/right numeric value, and signed difference `left policy value - W02 value`. A proposed shared pointwise identifier is:

`aetherion.descriptive.window-sensitivity.common-coordinate.signed-difference.v1`

The support-domain enum and metric identity are explicit; no single ambiguous “common length” is allowed. At each origin, report pair-specific intersection size and support digest. Separately compute a fixed all-16 common population per domain for matrix-wide scientific summaries: its endpoints/stencils must be in the expected admitted support of all 16 configurations at that origin and realized by all 16 successful executions. Report expected common support, realized common support, and unavailable points when a configuration fails. Do not replace pair-specific C03 support with the all-16 population or vice versa. If no all-16 common support exists, retain a valid empty support with explicit reason; never substitute a pair support.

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

## Aggregation and denominator contract

Retain equal-origin weighting and each origin's own metric values. For every declared population and scalar measurement, record expected, eligible, attempted, successful, defined, mathematically undefined, unavailable, failure, and exclusion counts; coverage numerator and denominator; mean, minimum, maximum; and the ordered individual origin values/statuses. Counts must reconcile. Exclusions, failures, undefined measurements, and eligible-not-attempted work remain separate. Use the declared expected-origin population as denominator; do not drop failures/undefined origins to improve coverage.

Keep these distinct:

- **Mean of per-origin metrics:** each origin contributes one defined scalar, irrespective of how many observations its fitting window contains.
- **Matched-observation metric:** calculation over a declared pair-specific or fixed common endpoint set; retain matched count/support identity.
- **Full-window metric:** calculation over that configuration's complete admitted output/population; retain its coverage and boundaries.

Do not pool raw observations across windows/origins or give long windows greater origin weight. Do not mix population labels in a single aggregate. Do not introduce median, quantiles, confidence intervals, inferential tests, rankings, or optimization. Overlapping windows/origins are dependent.

## Numerical validation criteria

Independently verify exact support membership, endpoint/stencil source mapping, IDs, units, metric inventories, count reconciliation, statuses, denominator, and direction contingency cells. Numeric values are checked under the frozen tolerance in the protocol, while repeated adapter calls over identical complete inputs under the identical accepted runtime and numerical context must be bitwise invariant. A failed operation, missing support, empty support, or mathematical undefined result is not rounded into a successful number. Refer to [the training-window protocol](A2_1_2_2A_TRAINING_WINDOW_PROTOCOL.md) and [architecture](A2_1_2_2A_ARCHITECTURE.md).