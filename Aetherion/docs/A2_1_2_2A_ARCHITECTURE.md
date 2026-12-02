# Aetherion A2.1.2.2a.0 — Architecture and Compatibility

**Status: Separate fixed-purpose architecture approved; R1 documentation refinement.** The new specification/orchestrator boundary, ordered fixed matrix, sequential execution, snapshot-sharing invariant, and 256-origin/600-observation structural limits are accepted. Exact derived resource ceilings remain provisional. The accepted 1b/1c specification, runner, tests, identities, and TensorSpace dependency remain unchanged. No production implementation is part of A2.1.2.2a.0.

## Actual contracts reviewed

The accepted implementation establishes constraints beyond the earlier design prose:

- `DescriptiveExperimentSpecification` fixes fitting count 126, four configurations, and resource policy cardinalities (2,000 candidate origins, 8,000 configuration preflight records, 100,000 prepared observations). `DescriptiveExperimentConfiguration.FixedMatrix` is ordered E01–E04 and derives 0/1/2/4 rolling warm-up.
- `ObservationDomainPreparationRequest` and `ObservationDomainPreparationWorkflow` already support `RollingObservationCount` and `ExpandingHistory`, exact warm-up, and preparation failure statuses. The accepted 100,000 combined-preparation limit and source/admission/calendar path remain authoritative; expanding history has no requested rolling count.
- `SignalTransformationWorkflow` validates the transformation's required external warm-up and composes preparation with the accepted TensorSpace transformation boundary. Transform output contracts require contiguous local indices and increasing original fitting coordinates; expanding SMA outputs begin at 1/2/4 while full fitting support remains intact.
- Existing preflight iterates the four fixed configurations, uses the single 126-length specification value and one support snapshot per origin, and treats equal fitting-support identities among eligible configurations as common-cohort support.
- Existing comparison construction enforces E01-to-E02/E03/E04, fixed 126/125/124 support, the four accepted comparison metrics, and one shared fitting-support identity. The comparison matcher currently expects equal output support and aligned local fitting-relative coordinates.
- Existing execution/result constructors validate the fixed configuration inventory, primary and supplementary populations, 16 descriptive metric inventory, 4 paired metric inventory, and fixed aggregate inventory. Aggregation has four configuration lanes, the two established population categories, and at most 80 aggregate records.
- Existing resource calculations count 5 adapter invocations, 501 series values, 2,508 coordinate references per configuration, 126 fitting mappings per candidate, six pair comparisons, 375 pair coordinates, 16 metric records per configuration, and fixed diagnostic/aggregate formulas. These are not multiplied by four without recalculation.
- Existing support fingerprint v1 binds the full fitting values/mappings/provenance and prospective targets; warm-up support v1 binds the fitting identity plus exact warm-up. Effective signal identity is transformation/domain identity and does not include fit length. Execution, numerical-result, content, and run identity boundaries are separate.

These hard-coded invariants make reusing the present experiment specification or runner with an expanded caller-provided matrix unsafe. A2.1.2.1c R1 public behavior and its known-answer vectors must remain byte-for-byte/semantically stable.

## Recommended smallest extension

Introduce a **separate fixed-purpose window-sensitivity specification and orchestration contract**, versioned independently from `DescriptiveExperimentSpecification`. It composes, rather than replaces or generalizes, these reusable components:

1. existing verified-import resolution and authoritative admission/calendar/candidate schedule;
2. existing `ObservationDomainPreparationWorkflow` for exact per-window rolling or expanding support;
3. existing `SignalTransformationWorkflow` / accepted TensorSpace transformation adapter for the four fixed E01–E04 transformations;
4. existing `TensorSpaceDescriptiveMetricAdapter` for accepted measurements and TensorSpace operations; and
5. new bounded A2.1.2.2a-specific preflight/population, result, comparison, and aggregate contracts that preserve multiple supports and coordinate mappings.

A new window-sensitivity orchestrator owns the fixed 16 configurations, per-cell eligibility and execution, population construction, pairwise/common support, cancellation, lifecycle, deterministic identities, and checked resource accounting. It remains sequential. It is not an arbitrary experiment framework, plugin mechanism, or generalized study builder. Reuse of public/internal components must be decided after implementation-level access and validation; do not change accepted classes simply to make the new runner fit.

### Alternative: version existing descriptive contracts

Versioning the existing specification/execution/result and expanding its matrix can appear to reduce types. It would, however, require compatibility branches through the fixed 126-only matrix, comparison support assertion, one snapshot assumption, primary/supplementary population model, aggregate inventory, identity fields, and all resource formulas. It risks silently reinterpreting accepted v1/v2 identities or changing rolling-126 result validation. If selected, every identity/schema/version and behavior requires explicit versioning and the old path must remain frozen. This is not the recommended approach.

**Trade-off:** a separate contract adds a bounded parallel set of types and some orchestration, but keeps accepted invariants isolated, supports policy-specific preparation/snapshots and independent populations, and leaves 1c regression vectors untouched. The migration cost is explicit data/result adaptation and targeted reuse tests. Do not copy numerical algorithms into Aetherion or fork TensorSpace logic.

## Proposed identity/version boundaries

No identity generator is implemented now. Use explicit canonical schemas and fixed ordering in the later implementation, without silently upgrading or reusing a schema whose fields/meaning differ.

| Identity domain | Proposed identity treatment |
|---|---|
| Window-sensitivity specification | New `aetherion.a2.window-sensitivity-specification.v1`; includes source/import controls, candidate policy including the explicit optional terminal-origin inclusion rule and inclusive history-end ordinal, resulting ordered candidate schedule, 16-cell ordered matrix, window IDs/policy/requested count, 256 expanding experiment minimum, metrics, semantic numerical/dependency baseline, and deterministic execution policy. Excludes operational paths/IDs/timestamps. |
| Combined configuration | New stable Wxx-Exx config identity binds window policy, requested fitting count or explicit variable marker, transformation configuration identity, matrix version, and schema. Window policy is not folded into effective signal identity. |
| Effective signal/residual | Reuse accepted A2.1.1 effective signal/residual identity semantics. Same transformation/options retain the same effective identity across windows; residual remains tied to its source transformation, not fit length. |
| Window fitting support | New `aetherion.a2.window-fitting-support.v1`; binds source/import identity, origin, cutoff/admission, window ID/policy/requested count, ordered full fitting source values/mappings, targets, and support schema. W01/W02/W03/W04 supports naturally differ. |
| Warm-up support | New `aetherion.a2.window-warmup-support.v1`; binds fitting-support identity plus exact external rolling warm-up mappings/values. Expanding support records no external warm-up and does not manufacture one. |
| Origin populations | New `aetherion.a2.window-sensitivity-population.v1`; binds schedule, population type/pair/matrix membership, per-cell eligibility and stable exclusions. Execution outcomes remain separate from preflight membership. |
| Cross-window common support | New `aetherion.a2.window-common-support.v1`; binds comparison family/pair or the complete ordered 16-configuration inventory, domain/stencil, expected/realized state, ordered authoritative endpoint identities and source mappings. For all-16 support, domain and full matrix inventory are bound; no single shared transformation identity is assumed. Never hashes only local coordinates or numerical values. |
| Execution policy | Separate `aetherion.a2.window-sensitivity-execution-policy.v1`; bounds, sequential order, cancellation and retention policy. Preserve the accepted NumericBudget meaning: per TensorSpace operation, not a cumulative process limit. |
| Numerical result | Separate `aetherion.a2.window-sensitivity-numerical-result.v1`; binds ordered cell results, effective signal/residual IDs, exact source and coordinate mappings, numeric context/runtime and operation evidence. Reuse accepted binary64 encoding rules only where exactly compatible. |
| Result content | Separate `aetherion.a2.window-sensitivity-result-content.v1`; covers complete canonical cell statuses, metrics, comparison records, population counts, failures, exclusions and diagnostics. |
| Run identity | Operational identifier/timestamps remain outside semantic and numerical result identities as in the accepted design. |

The accepted fitting-support v1 can remain reusable only for its existing exact schema/meaning; do not claim that cross-window supports are equal because they share endpoints. Different support identities across W policies are expected. Source endpoint keys may be equal even though support identity and local coordinates differ.

### Canonical known-answer fixtures required later

Before implementation acceptance, independently calculate and freeze vectors for: (a) fixed spec/config ordering and every Wxx-Exx identity; (b) same effective E02 signal identity under W01/W02 but distinct fitting support identity; (c) same endpoint and required context producing identical SMA output on two windows; (d) distinct warm-up support identities when context differs; (e) expanding omitted prefixes and their separate output mapping; (f) pair-specific vs all-16 common support for all four domains; (g) strict delayed and compressed-gap exclusions; (h) empty primary population without substitution; and (i) execution/resource/numeric/result-content identity field sensitivity and operational timestamp/path exclusion. Retain accepted 1b/1c vectors unchanged.

Deterministic order: windows W01,W02,W03,W04; transformations E01,E02,E03,E04 within each; origins by scheduled date then scheduled ordinal/candidate ordinal; comparison families C01,C02,C03; populations by the stable IDs in the comparison specification; domain order levels, residuals, first differences, second differences; metric IDs by frozen inventory; aggregate rows by population, comparison/configuration, value role/domain, then metric ID. No culture or unordered dictionary iteration may influence identities.

## Preparation, mapping, and compatibility gates

Use exact accepted transformation meanings and options. For rolling Wxx-Eyy prepare exactly N fit observations plus that transform's required preceding context. For expanding W04 prepare earliest eligible support with no external context, preserve original fitting support and complete output. Retain one immutable fitting snapshot per eligible window/origin, shared only across eligible transformations after both support identity and complete ordered mapping/value/provenance checks agree. A subset of eligible cells is valid: compare every eligible cell against the first eligible E cell in canonical order; a disagreement is fatal, and a window with no eligible cells has no snapshot. Each cell retains its own eligibility, transformation/configuration identity, warm-up support identity, snapshot reference, expected output length and omitted-prefix metadata. Never merge snapshots across windows. Apply operations to complete admitted supports first, then select comparison endpoints. Retain original fitting coordinate, local numerical index, numerical evaluation coordinate, causal availability coordinate, source mappings, and explicit common key throughout.

Before preflight, verify the source/import, calendar and imported physical source-row mapping, configuration set/order, terminal-origin inclusion policy and resulting schedule, maximum admitted history, cutoff/gap policy, requested limits, and 16-cell resource bound. During preflight, independently prepare each cell and compute its own fitting/warm-up support identities; compare identity and direct mapping only within a declared identical-support invariant, never across different W policies. Before execution, revalidate the exact source/support snapshot and verified TensorSpace dependency as 1c does. During retention, enforce checked-value/reference/record bounds without truncation. Preserve deterministic execution and the accepted cancellation behavior: observed cancellation returns no completed result.

Compatibility gates for any later persistent artifact work: new specification, support, population, comparison, numerical-result and content identities require new A2 schema identifiers/versions. `aetherion.a2.descriptive-experiment-specification.v1/v2`, existing `fitting-support.v1`, accepted result identities and empty/populated known-answer vectors retain their old interpretation. The existing artifact proposal must reject unknown matrix families and identify that window sensitivity requires a distinct artifact family/version; no deserialization default or automatic upgrade is allowed. No A1 schemas, fingerprints, artifacts, or regression evidence change.

## Failure and cancellation semantics

Keep these terminal/evidence states separate:

- **Ordinary per-cell ineligibility:** insufficient rolling history/context, expanding study minimum not met, strict delayed observation, ordinary missing origin, or policy-rejected gap; exclude that cell with stable reason and preserve candidate.
- **Source/integrity failure:** corrupt/unavailable import, unsupported/incompatible source/calendar, contradictory source mapping, or mismatch within a declared identical-support comparison; fatal at the scope required to protect integrity, and no completed result.
- **Numerical failure:** adapter/resource/time-budget failure for one configuration; mark that attempted configuration failed, do not synthesize success or remove it from denominators. Other individually eligible configurations may execute under existing lifecycle semantics unless integrity/resource failure is experiment-fatal.
- **Common-support state:** distinguish unavailable expected support (one or more required configurations ineligible), defined-but-empty expected support, unavailable realized support (a required operation failed), and available/defined-empty realized support after all required operations succeeded. Never substitute pair support for all-16 support. A successful result that contradicts its expected support is fatal integrity failure.
- **Mathematical undefined:** preserve null value, metric status, reason, and expected/realized counts separately from failure.
- **Resource-limit failure:** fail before enumeration/preflight, before numerical execution, or during bounded retention at the appropriate checkpoint; never truncate, shrink a window, or silently default.
- **Cancellation:** propagate accepted cancellation semantics and do not publish a completed result. Retain partial operation evidence only where existing failure semantics permit; never advertise it as a complete study.

Different support identities across different window policies are expected. Contradictory identity/value/date/row/availability evidence inside a support declared identical is fatal.

## Scope boundary

This accepted architecture adds no production code and makes no execution claim. Implementation requires the separate staged gates in the plan. No arbitrary framework, parallel execution, persistence, CLI, market data experiment, numerical algorithm, forecast, FFT, fit, seasonal/regime analysis, strategy, optimization, visualization, or UI is introduced.

## A2.1.2.2a.1 implementation status and ownership

The preceding scope paragraph is the historical 2a.0 architecture decision. A2.1.2.2a.1 R1 is architecturally accepted at `b650a900caacebecbe0cef2b5e3461a4aa61759c`; the implementation is recorded in [the preflight specification](A2_1_2_2A_1_SPECIFICATION_AND_PREFLIGHT.md). Research owns the new fixed-purpose specification, resource, identity, and immutable preflight/support/population contracts. Application owns verified-import orchestration, calendar-resolved scheduling, per-cell preparation composition, integrity reconciliation, expected support, resource enforcement, cancellation, and publication. Analysis reuses transformation configuration/effective-signal identities; TensorSpace and the accepted rolling-126 runner are unchanged.

No numerical adapter is invoked by 2a.1. C02 uses independent complete cell support; C03 pair-specific and all-16 support remain distinct; 57 unique population records are retained per candidate. The 2a.1 acceptance does not accept or implement 2a.2 numerical operations, aggregate rows, result identities, persistence, or scientific execution. N1/N2 dispositions are recorded in the accepted preflight and resource contracts; N3 independent study-level verification remains a 2a.3 requirement.
