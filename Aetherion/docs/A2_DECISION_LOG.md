# Aetherion A2 Decision Log

**Status:** A2.0 design reconciliation is accepted at `713fdf9dda7a862720c4529231228100a315a700`; A2.1.1 R1 is accepted at `6cabab044c8869839e672472f46ee6f7a64ebf12`; A2.1.2.1a and A2.1.2.1b experiment-preflight source/contracts are implemented pending review and acceptance. No numerical experiment has been executed.

## Reconciliation decision classification

| Classification | Recorded position |
|---|---|
| **Accepted product requirement** | Smoothing/transformation, descriptive/spectral analysis, curve fitting, forecasting, interpretation and evaluation must be independently selectable/configurable. Descriptive-only and explicit no-stage modes, compatible comparisons and reusable analysis profiles are required. |
| **Existing accepted contract** | A1.7.1/A1.7.2 validation, models, target alignment, evaluation semantics, artifacts/fingerprints, TensorSpace APIs, A2-V.0–A2-V.4 R1. These remain unchanged. |
| **Proposed design** | Modular stage descriptors, observation-domain A2 path, SMA warm-up behavior, fit continuation variants, domain-aware metrics and reconciled work-package sequence. Requires architect review. |
| **Experimental hypothesis** | E02 trailing SMA-2 may improve useful signal characteristics or forecast performance; no superiority or default is implied. |
| **Deferred capability** | New smoothing beyond initial SMA, frequency-selected forecasting, multi-harmonic/other curve fits, probability/calibration, and UI/API. No code change is authorized. |

## Proposed decisions

| ID | Decision for A2 | Reason | Alternative considered / disposition |
|---|---|---|---|
| D-A2-01 | A2.1 uses only the existing naive, drift, and TensorSpace harmonic v1.0 models. Keep harmonic frequency at 0.05 cycles/session and all other parameters fixed. | Isolates training-window sensitivity from model-parameter selection. | Tune frequency/window jointly: deferred; would confound A2.1 and require a separately locked holdout. |
| D-A2-02 | Compare 63/126/252 scheduled-session rolling windows with the expanding baseline at identical origins and targets. | Answers the primary short-term-history question and permits paired comparisons. | Compare unrelated run averages: rejected because differing cohorts can reverse apparent performance. |
| D-A2-03 | Use A1.4 semantics and report per-model coverage, failures, undefined metrics, within-run three-model cohorts, and an across-window cohort common to all conditions. | Preserves A1 evaluation consistency and prevents coverage selection. | Build a new metric engine: rejected unless A1.4 demonstrably lacks a required, specified metric. |
| D-A2-04 | Keep A0/A1 fingerprints, schemas, and vectors unchanged. A2.1 produces a separate immutable `aetherion.a2.window-sensitivity.v1` summary referencing the four verified A1 runs; its A2 fingerprint is separate and excludes operational run IDs/paths. | A1 has no cross-run cohort artifact; the additive envelope preserves existing evidence while making matched comparisons reproducible. | Add window-comparison fields to A1 v1: rejected; that would alter an existing contract. |
| D-A2-05 | Treat A1.8 SPY's inspected final period as exposed; use later unseen outcomes for confirmatory A2 evaluation. | Prevents reusing a holdout after seeing it. | Re-label the old period as untouched: rejected. |
| D-A2-06 | Preserve the strict/retrospective distinction and all unknown provenance. Retrospective admission is not point-in-time verification. | Consistent with A1.8.2 provenance safeguards. | Substitute import time, file time, or guessed exchange-close timestamps: rejected. |
| D-A2-07 | Treat spectral results as descriptive until independently forecast-tested. Use calendar-aware repeated-year analysis for annual effects; do not infer recurrence from a single 252-session sinusoid. | Separates signal detection, recurrence, prediction, and calendar semantics. | Treat a fitted peak as a forecast or annual proof: rejected. |
| D-A2-08 | Retain structurally valid extremes and irregular observations; only documented quality rules can reject data. | Avoids outcome-driven cleanup and preserves genuine events. | Clip/remove large errors by magnitude: rejected for primary analysis; any robust transform must be secondary and fully reported. |
| D-A2-09 | Use TensorSpace public APIs for appropriate generic numerical work; no copied algorithms or finance-specific TensorSpace feature. | Preserves library boundary and current sufficient public spectral/harmonic primitives. | Implement a duplicate FFT/change-point engine in Aetherion: rejected. A demonstrated generic library gap needs a separate TensorSpace proposal. |
| D-A2-10 | No new providers, network access, trading behavior, UI, or database in the A2 research phase. | Keeps the milestone scientific and offline. | Productization: deferred until independent evidence and separate approval. |
| D-A2-11 | Make smoothing, fitting, descriptive/spectral analysis and forecasting independently selectable; allow descriptive-only analysis. | Explicit owner-confirmed product requirement; avoids a fixed numerical engine requiring redesign as capabilities grow. | One mandatory end-to-end forecast pipeline: rejected as a product constraint. The implementation contract remains proposed. |
| D-A2-12 | Keep raw and transformed signals as distinct target domains; evaluate each only against a matching target or explicit separately validated interpretation. | Prevents smoothed-price predictions from being mislabeled as raw close/movement accuracy. | Silently score a transformed prediction against raw close: rejected. |
| D-A2-13 | Preserve existing harmonic v1.0 and compare direct versus endpoint-anchored continuation only as distinct future research variants. | Corrected SPY replay suggests an endpoint mismatch may explain a first-step jump; the exact contribution and any predictive benefit are unverified. | Modify v1 or assume anchoring improves performance: rejected. |
| D-A2-14 | Sequence observation-domain and configurable-transform prerequisites before controlled smoothing/window experiments; keep seasonal and irregular tracks in the roadmap. | Makes coordinate, warm-up, and target-domain semantics explicit before new algorithms. | Renumber/drop A2.1–A2.6 or A2-V.5/A2-V.6: rejected. Exact A2.5/2.6 order relative to seasonal/irregular work remains open. |

## A2.0 acceptance and A2.1.0 approved decisions

The architect accepted the A2.0 design reconciliation at `713fdf9dda7a862720c4529231228100a315a700`. A2.1.0 implements only immutable financial-observation preparation and its existing TensorSpace sampled-series adapter. It does not authorize smoothing, FFT/spectral analysis, new curve fitting, forecast generation, or a generalized pipeline.

| ID | Approved decision | Implementation consequence |
|---|---|---|
| D1 — Observation-count windows | New A2 numerical windows count eligible observations; support rolling observation-count and expanding-history policies. Existing A1 windows remain scheduled-session based. | A2.1.0 uses an independent observation-domain window policy and does not alter A1 training selection. |
| D2 — Warm-up context | Eligible observations immediately before the declared fitting window may be supplied separately; they satisfy the same cutoff rules and do not increase fitting count. | Fitting coordinates are local `0..N-1`; warm-up coordinates are `-K..-1`; insufficient context fails explicitly. |
| D3 — Coordinates and targets | Use contiguous eligible-observation coordinates. Initially retain the next five scheduled targets; each future scheduled session is one prospective observation step. Missing held-out outcomes do not shift dates or coordinates. | Target horizon `h` maps to coordinate `N - 1 + h` under `scheduled-session-as-prospective-observation-step-v1`. This is an assumption, not a future-availability claim. |
| D4 — Signal domains | Raw observations and transformed signals are distinct domains; future transforms preserve the raw values and source map. | No implicit conversion between transformed and raw-price predictions is introduced. |
| D5 — Configuration | Contracts remain minimal and separately versioned; do not introduce a plugin system, workflow engine, profile database, or speculative abstraction. | A2.1.0 adds only series, mapping, preparation request/result, target, diagnostic, and adapter contracts. |
| D6 — Compatibility | Preserve A1 models, scheduled-session training behavior, schemas, fingerprints, metrics, and artifacts. | New eligible-observation behavior is identifiable by `observation-domain-v1`; no A1 artifact changes. |

The review findings are resolved as follows: **A2-DR-F1** distinguishes the existing A1-model scheduled-session window sensitivity study from the separately controlled E01–E04 smoothing comparison; **A2-DR-F2** records the prospective scheduled-session-as-observation-step assumption; **A2-DR-F3** limits A2.1.0 to the minimal contracts and adapter needed for preparation.

**Approved sequencing:** A2-V.6 infrastructure validation may precede seasonal and irregular research. Final scientific A2.5 validation and A2.6 synthesis require completion of the relevant research tracks or an explicit documented deferral. A2.1.1 R1 is accepted; A2.1.2.0 design may proceed for review, but A2.1.2.1 implementation/experiments remain gated on architectural review and scope/data approval.

### A2.1.0 R1 contract-integrity dispositions

- **F1:** Public `ObservationDomainSeries` construction caps fitting plus warm-up at 100,000 and bounds materialization of caller-provided collections. Oversized values/mappings fail without retaining an unbounded tail.
- **F2:** Availability evidence and timestamp presence must agree. Strict series additionally require `AvailableByCutoff`, timestamps no later than cutoff, and exact equality between cutoff and origin availability. Retrospective known/unknown evidence remains distinct; independent historical verification remains a separate metadata flag.
- **F3:** Missing-session duplicates are rejected. Dates must be within context, not overlap prepared observations or exceptional closures, and require the compression policy. Calendar-specific validation remains in the Aetherion workflow.
- **F4:** Full-import provider-revision validation is retained because the existing A1 admission adapter creates provenance for the entire verified import and those contracts reject control characters. Malformed future revision metadata can therefore reject an A2 request even though valid future prices/availability do not affect prepared values or targets; this boundary is tested and documented.
- **F5:** Exact origin-availability cutoff equality is the deliberate initial strict research policy. A later user-facing analysis-time cutoff requires a separate versioned policy and remains deferred.

## A2.1.1 configurable transformation decisions

| ID | Decision | Implementation boundary |
|---|---|---|
| A2.1.1-D1 | Identity is the no-smoothing default; trailing SMA accepts any positive integer window. SMA-2/3/5 are configurations of one algorithm. | Versioned immutable Aetherion configuration; no plugin catalog, analysis-profile engine, CLI/UI, or persistent profile store. |
| A2.1.1-D2 | Use accepted TensorSpace T4 Identity and trailing-SMA APIs through the existing package-only dependency mechanism. | Source baseline `2eef2cf3e4fc28171915c58e4dd97f1a4fb03cdb`, correction `17dc22a2a97c8c64bc5a726d143693c757f4fe85`; package identity/checksums are in [A2.1.1 specification](A2_1_1_SIGNAL_TRANSFORMATION.md). No TensorSpace source or version change. |
| A2.1.1-D3 | Rolling SMA derives `w-1` preceding eligible warm-up samples; expanding history uses none and keeps its omitted prefix explicit. | TensorSpace's diagnostic alignment offset is authoritative; only output endpoints mapping to original fitting coordinates are retained. The original source/date and prospective-target mappings remain unchanged. |
| A2.1.1-D4 | Preserve TensorSpace endpoint-aligned residuals, descriptors, diagnostics, options, causal/group-delay information and resource estimates. | No Aetherion residual recalculation, implicit inverse transform, future transformed target values, or forecast model. |
| A2.1.1-D5 | Aetherion preparation limits and TensorSpace operation-specific budgets are separate controls. | Preparation cap is checked before numerical execution; TensorSpace NumericContext budget/cancellation is forwarded; failures expose stable diagnostics and never publish partial results or fall back. |

The A2.1.0 R1 deferred observations remain open and are not expanded in this milestone: **R1-N1**, isolate individual missing-session rejection conditions in future test maintenance; **R1-N2**, bound exceptional-calendar-closure metadata materialization when extending that public contract. See [A2.1.1 Signal Transformation](A2_1_1_SIGNAL_TRANSFORMATION.md) for numerical semantics and dependency evidence.

### A2.1.1 R1 integrity dispositions

- **F1 — Cancellation integrity:** the application request token and `NumericContext.CancellationToken` are combined before preparation or numerical input conversion. The effective token flows through decimal conversion, TensorSpace execution, returned-result validation, output mapping, result construction and a final check after successful adapter/workflow result objects are constructed. Cancellation checkpoints are deterministic test seams; request/context and distinct linked-token cases, cancellation during mapping, and cancellation immediately before publication all throw `OperationCanceledException`, never success with partial output.
- **F2 — Effective signal identity:** retain stable signal-domain family identifiers and add immutable `EffectiveSignalIdentity` schema `aetherion.effective-signal-identity.v1` version `1.0`. Identity derives only from family and transformation configuration identity. Residual identity uses the separate residual family and incorporates the originating effective signal identity/configuration. It excludes data/source identity, sample count and operational data; source/dataset provenance remains on the original series. Future consumers can compare effective domain identity with units/mapping for compatibility; no forecast/evaluation orchestration is added.
- **F3 — Dependency verification:** add `scripts/Verify-TensorSpaceT4.ps1` to verify the exact accepted source commit and clean tree, pack into the existing feed, create an isolated restore cache, compare the actual feed/cache package hashes, and compare resolved package assembly identities/hashes with assemblies copied into Aetherion's focused test consumer. It records per-run JSON evidence and runs the focused API tests. A manual policy-respecting PowerShell sequence is documented; package version alone and historical archive hashes are not treated as sufficient evidence.
- **N1 — Execution context:** transformation metadata retains configuration/algorithm identities, options and numerical budgets/estimates, but not every effective `NumericContext` setting. Complete execution-context identity is deferred to A2.1.2 experimental artifact design; no general serialization framework is introduced.

No A1 fingerprints or persisted schemas change. No TensorSpace source/package distribution change, experiment, forecasting, or A2.1.2 work is included.

## A2.1.2.0 experimental protocol and artifact design decisions

The protocol/artifact designs remain applicable as future orchestration constraints; they do not authorize persistence or experiment execution.

| ID | Proposed disposition | Rationale / boundary |
|---|---|---|
| A2.1.2.0-D1 | Separate Q1 descriptive characteristics, Q2 out-of-sample predictive usefulness, and Q3 temporal stability. | A smoother or smaller residual is not evidence of predictive improvement; preserve negative results and irregularities. |
| A2.1.2.0-D2 | Fix the initial E01 Identity/E02 SMA-2/E03 SMA-3/E04 SMA-5 matrix at a rolling 126 eligible-observation fit and vary only the transform. | 126 is a study control, not a universal or tuned default. Use exact warm-up 0/1/2/4, one verified import/policy/calendar and dependency implementation. No forecast, FFT or fit in this matrix. |
| A2.1.2.0-D3 | Preflight every candidate origin for every configuration; retain exclusions and per-configuration failures. Primary paired comparison uses all-four-success origins; report pairwise cohorts and all coverage separately. | Prevent outcome-dependent cohort choice and concealment of partial failures. Cohort identity hashes preflight membership, not execution outcomes. |
| A2.1.2.0-D4 | For future expanding comparisons retain full results, then restrict paired levels/differences to their own common original endpoint coordinates; calculate differences before restriction. | Avoid fabricated prehistory, coordinate shifts or differences across omitted coordinates. |
| A2.1.2.0-D5 | Reuse A2.1.1 effective signal/residual identities and cross-check each against configuration, descriptor/options, mappings, units and residual origin. | Domain family and effective domain identity are distinct; identical domain ID alone is insufficient forecast/evaluation compatibility. |
| A2.1.2.0-D6 | Capture all effective NumericContext semantics and limits; separate numerical-context, execution-policy, numerical-result, content and run identities. Do not serialize cancellation tokens or claim deterministic wall-clock execution. | Resolves A2.1.1 R1 N1 without a generalized context framework. Exact categories are in the artifact specification. |
| A2.1.2.0-D7 | Keep A2 artifacts additive and versioned; reuse A1/A1.7.2 integrity/canonicalization patterns and verified import references, not A1 schema/fingerprint/forecast artifacts. | A2 descriptive ledgers have distinct domains, metric semantics and cohort validation. |
| A2.1.2.0-D8 | Require actual future-runner TensorSpace assembly verification against isolated resolved package artifacts, in addition to source/package identity and hashes. | Addresses R1 N4; package version alone is inadequate. No distribution strategy changes. |
| A2.1.2.0-D9 | Use accepted TensorSpace T5 descriptive-statistics/difference APIs through the existing package-only dependency. | T5 supplies the narrow general numerical capability; do not copy numerical algorithms into Aetherion or add a broad framework. |

Earlier A2 experimental text proposed spectral characteristics under a broad E01–E04 description and discussed transformation prediction. This protocol narrows initial E01–E04 to frozen descriptive metrics; spectral work remains in A2.2 and predictive transformation work remains a later capability-gated study. This clarifies sequence without changing accepted A1-window sensitivity, A2.1.1 alignment/identity contracts, or A2.0 decisions. See [A2.1.2 protocol](A2_1_2_0_EXPERIMENTAL_PROTOCOL.md), [metrics](A2_1_2_DESCRIPTIVE_METRIC_SPEC.md), [artifact design](A2_1_2_EXPERIMENT_ARTIFACT_SPEC.md), and [implementation plan](A2_1_2_IMPLEMENTATION_PLAN.md).

## A2.1.2.1a descriptive metric foundation decisions

| ID | Accepted implementation decision | Consequence |
|---|---|---|
| A2.1.2.1a-D1 | Defer cross-origin median and quantiles because accepted TensorSpace T5 explicitly defers them. Initial later summaries are mean, minimum, maximum, defined count and coverage; preserve per-origin values. | No Aetherion median algorithm or cross-origin aggregation is implemented. |
| A2.1.2.1a-D2 | Mean absolute magnitude is `mean(abs(x))`, not TensorSpace `MeanAbsoluteDeviation` (`mean(abs(x-mean(x)))`). | Use bounded pointwise absolute projection followed by selected TensorSpace Mean; maximum absolute magnitude uses the same projection and TensorSpace Maximum. |
| A2.1.2.1a-D3 | Use TensorSpace's exact raw backward second-difference stencil `x[t]-2*x[t-1]+x[t-2]`, with one final rounding. | Do not subtract rounded first differences to obtain second differences. |
| A2.1.2.1a-D4 | Use raw differences in the declared input value unit; separately expose observation-step order, endpoint, evaluation, and causal availability coordinates. | Never describe these values as physical derivatives or shift them to an evaluation/group-delay coordinate. |
| A2.1.2.1a-D5 | Preserve Aetherion minimum counts, including two observations for net change despite TensorSpace's singleton definition. | Unmet minimums are explicit undefined results; numerical failure remains distinct and never yields a successful partial result. |
| A2.1.2.1a-D6 | Select only required TensorSpace statistics; use `ResidualDescriber` for selected signed residual mean/RMS and compose absolute projection for mean/max absolute magnitude. | Unrequested statistics cannot fail requested work; supplied transformation residual values are consumed without recalculation. |
| A2.1.2.1a-D7 | Apply the effective NumericContext to each numerical call, link application/context cancellation, and enforce the 100,000 Aetherion bound before adapter allocation. | NumericBudget applies per TensorSpace operation in a composition, not cumulatively across a future experiment. |
| A2.1.2.1a-D8 | Revalidate the effective signal/residual identities against configuration, descriptor/options, origin signal and source-coordinate/unit mappings at the consuming boundary. | Addresses deferred A2.1.1 R1-N3 without redesigning accepted transformation contracts. |
| A2.1.2.1a-D9 | Keep each metric operation independently callable in the existing Analysis adapter boundary and retain the complete source transformation result in immutable outputs. | No mandatory analysis pipeline, generalized analytics framework, orchestration, serializer or persistent schema is introduced. |
| A2.1.2.1a-R1-F1 | Operation diagnostics are a deterministic execution trace: include each attempted computation in order, identify failed attempts, and omit unexecuted steps. | Successful differences record backward difference, RMS, absolute projection, then projected Mean; metric-local diagnostics contain only their dependencies. |
| A2.1.2.1a-R1-F2 | Preserve actual versioned TensorSpace work/memory estimates; represent unavailable failed-operation estimates as null. Define Aetherion projection estimate v1 as N work units and 16N estimated bytes. | The projection estimate covers its two explicit double buffers only; it is not measured peak memory and does not change TensorSpace formulas. |
| A2.1.2.1a-R1-F3 | Link application and NumericContext cancellation before validation; cancellation observed at a checkpoint precedes validation failure and propagates. | Check bounded scans/copies/projections/mappings, between calls, and before publication; no successful partial result. |
| A2.1.2.1a-R1-F4 | Keep input, expected output, and realized intermediate output counts/support distinct; failed metric values/points stay unpublished. | Expected endpoint support survives numerical failures; output computed before a later summary failure is recorded as count/support only. Metric units and denominators remain status-stable, including observation-count unit `observation`. |
| A2.1.2.1a-R1-F5 | Validate recorded effective transformation options against reconstructed canonical options. | Identity requires `{}`; SMA requires canonical options for its actual positive window. Existing identity, descriptor/schema, residual-origin, unit, warm-up, alignment, and source-map checks remain. |

Actual public API/signature reconciliation, R1 dispositions, integration coverage, and the accepted T5 source/package evidence are recorded in [A2.1.2.1a foundation](A2_1_2_1A_DESCRIPTIVE_METRIC_FOUNDATION.md).

## A2.1.2.1b experiment specification and preflight decisions

| ID | Accepted implementation decision | Consequence |
|---|---|---|
| A2.1.2.1b-D1 | Keep contracts and ownership within the existing dependency graph: immutable specification/cohort/identity records in `Aetherion.Research`; verified import resolution, scheduling and preflight orchestration in `Aetherion.Application.Research`. | No circular reference, generalized experiment framework, plugin/pipeline engine, new database, or TensorSpace source change. |
| A2.1.2.1b-D2 | Fix the initial matrix at E01 Identity, E02 trailing SMA-2, E03 trailing SMA-3 and E04 trailing SMA-5, with a rolling fit of 126 and exact API-derived warm-up counts 0/1/2/4. | Reject missing, duplicate, reordered, contradictory or alternate matrices. No alternative fit length or expanding-history mode. |
| A2.1.2.1b-D3 | Enumerate chronologically over inclusive scheduled-session dates; anchor stride to the first scheduled session on/after start, including sessions with absent source observations. | Missing candidate observations remain explicit exclusions; no shifting to a later source row and no use of future outcomes or numerical outputs. A valid no-session range yields an empty completed cohort. |
| A2.1.2.1b-D4 | Reuse A2.1.0 strict/retrospective admission semantics and the authoritative preparation path. Resolve and admit the immutable verified import once, then prepare each exact configuration request from the admitted dataset. | Strict cutoff is the candidate observation's exact UTC availability timestamp; missing evidence excludes that candidate. Retrospective cutoff stays null. No fabricated close times, alternate importer, or extra warm-up. |
| A2.1.2.1b-D5 | Evaluate eligibility independently for all four configurations; common membership requires all four eligible and fitting values, mappings, source/availability evidence and prospective targets identical. | A longer SMA context failure does not invalidate shorter configurations. Ordinary configuration failures remain exclusions; any identity/direct-support mismatch is a fatal integrity failure with no cohort publication. No intersection/reindex/interpolation repair. Only a single immutable fitting snapshot is retained per candidate where support is available. |
| A2.1.2.1b-D6 | Bound work before materialization with hard ceilings of 2,000 candidates, 8,000 configuration records, 1,024 closure dates, 25,000 scheduled sessions, 36,600 calendar days, and 100,000 prepared observations. | Request policy may lower, never raise, the specification limits. Over-limit schedules fail rather than truncate. These are Aetherion orchestration bounds, not cumulative TensorSpace budgets. |
| A2.1.2.1b-D7 | Use versioned SHA-256 identities over canonical, explicitly ordered representations for specification, fitting support, warm-up support and cohort. | Scientific identity excludes storage paths, run IDs and operational timing. Specification includes source fingerprint/checksum and T5 baseline; effective preflight limits and ordered outcomes participate in cohort identity. Future-data changes may legitimately change source-dependent identities while leaving an origin's selected input unchanged. |
| A2.1.2.1b-D8 | Keep preflight and numerical execution separate. | A completed, including empty, cohort is not an experiment success; no transformation, metric, paired comparison, execution-result row, artifact persistence, forecasting or visualization is created here. |
| A2.1.2.1b-R1-N1/N2/N3 | Repair singleton net-change realized semantics and defensive metric constructor invariants; extend append invariance to second differences at matched endpoint coordinates. | Undefined singleton has expected count/support 1 but realized count/support 0; failed operations publish no successful partial metric values while retaining allowed intermediate difference counts/support. Whole-series summaries may change as input grows. |
| A2.1.2.1b-ID1 | Recompute frozen specification and cohort vectors independently from their canonical JSON representations and correct missing field separators in both identity encoders. | Initial accepted-before-freeze vectors: `aetherion.a2.descriptive-experiment-specification.v1:06203e77f8d64b498cba17c84538bdba7d77dfa61761a896768a6a1fd9123c9e` and `aetherion.a2.descriptive-preflight-cohort.v1:d28d6e27518fc2dec534b7dbcda78d5e739e31f192fd1e9d817334f5a65d2725`. |
| A2.1.2.1b-R1-F1 | Keep generated packages in the existing local feed, narrowly ignore `Aetherion/TensorSpace/artifacts/packages/`, and remove the accidentally tracked archives without changing package-only restore. | Verify exact clean T5 source, per-run feed/cache package hashes, resolved identities and consumer assemblies; do not identify implementation solely by archive bytes or version. Preserve historical T4 evidence. |
| A2.1.2.1b-R1-F2 | Treat any disagreement between fitting-support identities and direct support comparison as fatal `FittingSupportIntegrityFailure`. | Return stable diagnostic `aetherion.a2.preflight.fitting_support_mismatch`; never publish a partial cohort. Legitimate preparation/eligibility failures remain ordinary configuration exclusions. |
| A2.1.2.1b-R1-F3 | Build completed cohorts through a specification-aware construction boundary using the application's authoritative scheduled dates. | Validate source/import/checksum, financial instrument/currency/price basis, admission/cutoff, calendar/closures, gap policy, origin range, resource limits, candidate support metadata, state consistency and versioned lowercase SHA-256 formats without duplicating calendar logic. |
| A2.1.2.1b-R1-F4 | Bound externally supplied enumerables by consumed elements, including values later deduplicated; diagnostic summaries retain at most 64 unique codes and inspect at most 65 inputs. | The 65th diagnostic sets a truncation flag (no omitted count); the flag and retained codes participate in cohort identity. Candidate/configuration enumeration still rejects over-limit input rather than truncating. |
| A2.1.2.1b-R1-F5 | Validate numeric settings against accepted T5 policy enums and representable `NumericContext`/`NumericBudget` ranges before acceptance. | Map memory bytes down to whole binary MiB, reject sub-MiB/unrepresentable budgets, map work units to positive Int32 iterations, and convert positive milliseconds exactly to bounded `TimeSpan`; these remain per-operation numerical budgets and are not run during preflight. |
| A2.1.2.1b-R1-ID1 | Before accepting the 1b schema, include accepted T5 policy identifiers and diagnostic truncation state in canonical identities; exclude per-build package archive hashes from scientific implementation identity. | Fixed vectors updated in the preflight specification. Archive and assembly hashes remain independently verified evidence; no otherwise identical scientific design is changed after schema acceptance. |

Detailed contracts, exclusion semantics, resource retention and remaining execution gates are recorded in [A2.1.2.1b preflight](A2_1_2_1B_EXPERIMENT_PREFLIGHT.md).

## Alternatives deferred

- Automatic spectral peak selection and frequency tuning: defer until local stability is characterized, a development/selection procedure is approved, and an untouched later holdout is available.
- Change-point, recurrence, and regime algorithms: candidate research only; select none until methods, false-alarm behavior, and validation are specified.
- Return-target forecast models, uncertainty intervals, statistical inference, and strategy simulation: not required for A2.1; any addition needs a separate measurable question and contract review.
- A broader historical universe, calendar expansion, and authenticated data-vintage service: no implementation in A2.0; current calendar and source authentication limitations remain.

## Open questions requiring review

1. Which authorized instruments and data provider/export routes are available, what are their redistribution/storage terms, and can complete adjustment/revision semantics be documented?
2. Will strict independently supported availability data be available for confirmatory tests, or must the initial A2 runs be explicitly retrospective?
3. What later observation period will be untouched after A2.1's window-selection/development stage? How many independent instruments and full annual cycles can be obtained?
4. Approve the proposed A2.1 summary's exact canonical property order, cohort-key digest encoding, and local publication path before implementation; the separate, immutable A2 envelope is the proposed output, not an A1 schema change.
5. What missing-session policy best balances equal model inputs with continuity requirements? A2.1 should select one policy before run and quantify any failures, especially for 63 sessions.
6. Which return definition and seasonal buckets are scientifically justified for A2.3, and what sample size is available for year-level replication?
7. If inferential statistics are later requested, which block/dependence method and multiple-testing controls will be predeclared?
8. What calendar version and exceptional closures are supported for the proposed instruments and periods, and how will incomplete leading/trailing history be represented?

## Change control

A2.0 and A2.1.1 R1 are accepted. A2.1.2.1a and the A2.1.2.1b specification/preflight are implemented pending review. Do not execute numerical experiments until architectural/source review, dependency verification, data authorization and scope gates are complete.

## A2-V.3 R2 observation-domain decision

The project owner established that numerical analysis uses a continuous array of valid eligible observations while calendar dates, expected-session gaps, and provenance remain separate metadata. This applies to the A2-V replay visualization contract: source observations preserve their original values and dates; missing dates do not become null/zero/imputed numerical entries. Historical MA windows and chart coordinates use contiguous observation indices, while forecast targets and outcome evaluation remain bound to the exact five scheduled dates.

Replay schema v4 is an additive A2-V read-model change needed to retain source observation identity, availability/cutoff eligibility, and missing-session reasons. It does not modify A1 import or research contracts, A1 schemas/fingerprints, v1 model semantics, TensorSpace, or historical results. Any observation-domain forecasting/FFT change remains a separately versioned proposal; current A1 training windows, harmonic coordinates, and their frequency interpretation are unchanged. See [A2_OBSERVATION_DOMAIN_DESIGN.md](A2_OBSERVATION_DOMAIN_DESIGN.md).

## A2-V.4 integrated pipeline decisions

The project architect accepted the A2-V.3 R3 baseline (`82e205ef7a0953ac33cf8fb5950099fae8ed7967`) after source review and visual inspection of all five demonstration images. A2-V.4 composes the accepted components at the existing CLI boundary; the Application layer remains independent of Visualization/ScottPlot.

| Decision | Implementation | Compatibility boundary |
|---|---|---|
| Preserve one command hierarchy | Add `aetherion a1 data convert` and `aetherion a1 historical replay` to the existing A1 CLI hierarchy. | Existing A0/A1 commands and schemas are unchanged. |
| Support exactly three inputs | Reuse an existing verified import, import a local canonical CSV, or convert a local Yahoo Chart JSON file through the explicit provider registry and then import it. | No parallel importer, implicit mode selection, or additional provider. |
| Enforce bounded local reads | Check file size before allocation and perform bounded reads for provider, CSV, and config files; reject growth beyond limits. | No network, downloads, credentials, or acquisition layer. Future CLI input must remain bounded. |
| Keep retrospective and strict admission distinct | Let the existing replay admission workflow evaluate mode-specific readiness; unknown Yahoo availability/revision remains unknown, and strict mode does not downgrade. | No change to A1 readiness or research validation rules. |
| Verify conversion/import identity | Compare request/report and exact source/CSV checksums with effective import instrument, exchange, calendar, timezone, currency, adjustment, availability, retrieval evidence, and revision semantics before import. | A1 import fingerprints and artifacts remain authoritative and unchanged. |
| Publish atomically by staging | Build artifacts in a same-filesystem staging directory, verify artifact inventory, then publish to a unique run directory without overwrite. | Valid immutable A1 imports/runs remain if a later render/package stage fails. |
| Use the accepted renderer twice | Build historical-overview and forecast-detail views from the same verified replay and verify matching forecast points. | No duplicate forecasting, algorithm changes, or chart-dependent research results. |
| Manifest outputs additively | Emit `aetherion.a2v.output-manifest.v1` with relative artifact inventory and checksums; operational identifiers/timestamps and renderer environment remain distinct from deterministic numerical content. | No A1 schema/fingerprint change; PNG byte equality is not cross-platform required. |

The A2-V.4 R1 integrated pipeline is accepted at baseline `74b213d0c109775503c6a1259e584c82e3e2af2b`. This does not approve A2-V.5 or any change to the main A2 research workstream; those remain gated on the A2 architecture review.

## A2-V.4 R1 refinement decisions

- Integration assertions derive source/admitted observation counts from verified conversion/import artifacts and forecast/outcome availability from replay results; fixture constants are not used as pipeline outputs.
- Yahoo conversion/import consistency rejects caller declarations that assert unsupported provider facts, while canonical CSV input retains the existing A1 metadata contract. The verified import source checksum must equal the exact canonical CSV bytes used by the pipeline.
- Replay display context requests the maximum independently configured overview/detail history count. Insufficient history is an explicit configuration failure rather than a silent chart truncation.
- Canonical CSV source-row counts come from the verified import quality report; provider counts come from the converter's source timestamp count. Metrics export uses existing model-horizon undefined reasons and leaves absent reasons blank.
- Integration tests cover failure staging/publication, immutable artifacts, corrupted imports, incomplete outcomes/model failures, and held-out mutation isolation. Minimal internal seams permit deterministic render/publication failure injection; no orchestration framework is added.
- Invalid JSON value types and Windows-reserved output filename components fail with the established configuration diagnostic. Future CLI file input must enforce bounded reads before allocating the entire file.

These are additive CLI composition/test corrections only. They do not alter accepted A1 provenance definitions, A1 schemas/fingerprints, replay admission, model parameters, forecast/evaluation semantics, research results, or TensorSpace. A2-V.4 R1 is accepted; stop before A2-V.5 until the modular A2 design receives architectural review.
