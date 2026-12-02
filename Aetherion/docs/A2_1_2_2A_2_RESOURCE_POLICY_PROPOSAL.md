# Aetherion A2.1.2.2a.2 - CP1 Resource Policy Proposal

**Status: Draft for architectural review. Not approved. Do not treat A2.1.2.2a.2 as complete.**

This document records the bounded partial implementation, the corrected dependency restore path, the implementation-backed resource inventory, and proposed accounting changes. It does not authorize changes to TensorSpace, accepted A2.1.2.2a.1 preflight semantics, accepted hashes, or execution-policy defaults. Stop here for architectural review before CP2 or A2.1.2.2a.3.

Accepted baselines:

- Aetherion A2.1.2.2a.1 R1: `b650a900caacebecbe0cef2b5e3461a4aa61759c`
- TensorSpace T5: `499e2dff34637386bdea82663d0871fe08fe6392`
- Accepted pre-CP1 regression baseline: 643 passing tests

## 1. Dependency recovery and root cause

### Root cause

The six descriptive-execution failures were caused by a package-source path mismatch, not changed TensorSpace package contents.

`Aetherion/Directory.Build.props` originally resolved `TensorSpaceLocalPackageFeed` using `$(MSBuildThisFileDirectory)..\TensorSpace\artifacts\packages`. From `D:\workspace\Aetherion\Aetherion\Directory.Build.props`, this named the nonexistent sibling `D:\workspace\Aetherion\TensorSpace\artifacts\packages`. The approved Aetherion-local feed is `D:\workspace\Aetherion\Aetherion\TensorSpace\artifacts\packages`.

The runtime verifier's exact `local_feed_package_mismatch` condition is in `DescriptiveExperimentExecutionRequest.VerifyPackageAsync`: after verifying the resolved cache archive's SHA-512 and accepted SHA-256, it enumerates fully-qualified existing directories in `project.assets.json` restore sources and looks for the same package archive with the same SHA-512. It throws when no such local-feed archive is found, or when that archive's SHA-256 differs from the resolved archive. The pre-repair assets listed the nonexistent sibling feed; the actual approved archive therefore was not discoverable as an asset restore source. NuGet had the packages in its global cache, so restore continued using those cached copies.

The correction changes only the default feed path to `$(MSBuildThisFileDirectory)TensorSpace\artifacts\packages`. It does not change archive hashes, package versions, verifier logic, source commit, or numerical contracts.

### Exact package and assembly evidence

| Package | Expected identity | Approved archive SHA-256 | Actual approved feed SHA-256 | Actual global-cache SHA-256 | Expected/actual consumer assembly SHA-256 |
|---|---|---|---|---|---|
| TensorSpace.Core | `TensorSpace.Core/1.0.0` | `B6EC08F72388552A85AE23BC85AE2C05E2F86142417FF421AE5927D5760FE74F` | Same | Same | `D8AAC149904E9634299D1E8A69F982FC65C13F3989CEBEF225CAA506F0620525` |
| TensorSpace.SignalProcessing | `TensorSpace.SignalProcessing/1.0.0` | `A486D219C990BE2A7FD2B562DC003B6AC326CE5608558B1782ABC059F739E642` | Same | Same | `3923A46537755C9D260E3B6BE28D357B697F9F76A719A88891A74B2469E9C3D7` |

Assembly identities in package archives and Unit/Integration consumers were respectively:

- `TensorSpace.Core, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null`
- `TensorSpace.SignalProcessing, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null`

Paths:

- Approved feed: `D:\workspace\Aetherion\Aetherion\TensorSpace\artifacts\packages\TensorSpace.Core.1.0.0.nupkg` and `...\TensorSpace.SignalProcessing.1.0.0.nupkg`
- Global cache: `C:\Users\sylee\.nuget\packages\tensorspace.core\1.0.0\tensorspace.core.1.0.0.nupkg` and `C:\Users\sylee\.nuget\packages\tensorspace.signalprocessing\1.0.0\tensorspace.signalprocessing.1.0.0.nupkg`

The pre-repair `project.assets.json` restore sources named `D:\workspace\Aetherion\TensorSpace\artifacts\packages`; its package folder was `C:\Users\sylee\.nuget\packages\`. Assets do not record a definitive per-package originating feed. After the path fix, assets list the approved feed at `D:\workspace\Aetherion\Aetherion\TensorSpace\artifacts\packages`, and the accepted verifier independently confirmed that the local-feed and isolated resolved-cache archives match.

`project.assets.json` SHA-256 preserved before restore: `3776BD9A8D20C9C1CF3D7FC39C520B83519A57166FE10C0506BDB62774CFCCB1`. Copy retained outside the repository at `%TEMP%\A2-1-2-2a-2-CP1-analysis-project.assets.pre-repair.json`.

### Source and rebuild disposition

- TensorSpace checkout: `D:\workspace\TensorSpace`, HEAD `499e2dff34637386bdea82663d0871fe08fe6392`, clean working tree.
- Both package archives already had the approved SHA-256 before the accepted verifier ran. The pre-CP1 feed timestamps were 2026-12-01 17:24 UTC; global-cache timestamps were 2026-12-01 22:54 UTC.
- The accepted `scripts/Verify-TensorSpaceT5.ps1` then packed both packages from the clean accepted source checkout. Its evidence records the same approved archive SHA-256 values and the same consumer assembly hashes. The archives were rebuilt at CP1, but their contents did not change by hash. No evidence indicates that 2a.2 changed TensorSpace contents or hashes.
- Diagnosis: **incorrect restore-source path, causing unintended resolution from the global cache**. This is not a local-feed/cache byte inconsistency, changed dependency contents, or a rebuilt archive with changed bytes.

### Verification after recovery

- T5 verifier: passed. Release solution build reported **0 warnings, 0 errors**.
- All six previously failing descriptive-execution tests: **6 passed, 0 failed**.
- Full Release regression: Unit **254/254**, Research **129/129**, Integration **266/266**; total **649 passed, 0 failed, 0 skipped**.
- T5 verifier evidence: `%TEMP%\Aetherion-T5-dependency-evidence-44ef453e0d4f43b88c8369513cc10af4.json`.
- Isolated package cache retained by the verifier: `%TEMP%\Aetherion-T5-isolated-nuget-5bd42d0c42a742c7a0465f6d2a8437c3`.

No cache was cleaned. No approved hashes were altered. No TensorSpace source was changed.

## 2. Existing accepted preflight policy and N1 semantics

The accepted `WindowSensitivityResourcePolicy` remains unchanged. Its `MaximumExpectedSupportOperandOccurrences` hard/default limit is `12,609,536`, and its v1 identity meaning must not be changed.

The implementation separately counts:

- `TemporarySupportIndexOperandOccurrences`: cumulative template operand occurrences constructed while building indexes. This count is **not decremented** when a support's temporary dictionaries go out of scope; it controls cumulative construction work.
- `ExpectedSupportOperandOccurrences`: retained operand occurrences in expected support evidence.

At each temporary insertion and retained intersection insertion, the code checks both counters against the same effective maximum. At final reconciliation it enforces:

`TemporarySupportIndexOperandOccurrences + ExpectedSupportOperandOccurrences <= MaximumExpectedSupportOperandOccurrences`.

Therefore this single accepted cap is a combined cumulative-work-plus-retained-evidence budget. It is not a pure retained-evidence limit and not a peak-scratch limit. The simultaneous live temporary dictionary peak is not measured. This correction preserves the existing cap and identity semantics; do not reinterpret it as a new independent field without review.

### Implementation-derived support formulas

For a fully eligible candidate with W04 expanding fitting length `N` (256 <= N <= 600), exact matrix lengths are W01=63, W02=126, W03=252, and W04 outputs `N, N-1, N-2, N-4`.

With all expected supports populated:

- Expected retained support operand occurrences per candidate: `24*N + 34,856` (49,256 at N=600).
  - C01: `24*N + 10,480`.
  - C03 pair-specific: 17,448.
  - All-16 support: 6,928.
- Cumulative temporary support-index operand construction per candidate: `80*N + 41,842` (89,842 at N=600).
  - C01 templates: `24*N + 10,508`.
  - C03 pair templates: `28*N + 19,163`.
  - All-16 templates: `28*N + 12,171`.
- Peak simultaneously live temporary index operand entries for one support: at most 12,375 under N=600, in the all-16 second-difference support (`3 * sum(outputLength - 2)` across 16 cells). This is a per-support peak, not cumulative work, and excludes the separately growing intersection builder.

The structural all-candidates-at-600 product is not reachable for 256 distinct fully eligible origins. With 256 candidates and each W04 candidate required to be eligible, W04 lengths are increasing by at least one and bounded by 600; the maximal sequence is 345..600. Its sum is 120,960. The combined legacy operand budget then would be 32,214,528, above the accepted 12,609,536 cap. For the maximal all-16-eligible suffix, the combined formula is `n * (139,150 - 52*n)`; `n=93` requires 12,491,202 occurrences, while `n=94` requires 12,620,628 and fails the current cap. Thus 256 scheduled candidates can be structurally allowed in some eligibility patterns, but 256 fully eligible candidates are not feasible under the accepted combined support budget.

This is a derivation from the current fixed matrix and code paths, not a proposal to change the accepted preflight contract.

## 3. Proposed N1 accounting fields (not implemented)

Keep the accepted v1 field and its identity meaning unchanged. For a separately versioned future policy, expose these dimensions:

| Proposed field | Type / unit | Meaning | Proposed default / structural ceiling | Enforcement and failure | Identity / compatibility |
|---|---|---|---|---|---|
| `MaximumRetainedExpectedSupportOperandOccurrences` | `long`, operand occurrences | Retained expected-support operands only | 12,609,536; formula `256*(24*600+34,856)` | Count retained intersections; explicit resource failure | New policy schema only; do not alias or rename the accepted preflight field |
| `MaximumCumulativeSupportIndexOperandConstructionOccurrences` | `long`, operand constructions | Every temporary support-index template operand created, even after its dictionary is released | Proposed cap 12,609,536 for no increase in total permitted work; structural upper `256*(80*600+41,842)=22,999,552` | Increment at each template insertion; resource failure before continuing | New policy schema and new execution-policy identity schema required |
| `MaximumPeakTemporarySupportIndexOperandEntries` | `int`, simultaneously live operand entries | Peak logical entries in temporary index dictionaries for one support build; excludes retained expected evidence | 12,375 at N=600 for all-16 second differences; one candidate is processed at a time | Maintain/check a high-water mark while building temporary indexes | New policy schema and identity field; not a byte or process-memory guarantee |
| `MaximumLegacyCombinedSupportWorkAndRetentionOccurrences` | `long`, combined occurrences | Compatibility guard preserving the current sum of cumulative construction plus retained support operands | 12,609,536 (unchanged) | Enforce in addition to the three explicit dimensions until the old contract is retired through review | If the combined guard is ever removed or changed, bump preflight policy/identity version and requalify compatibility |

Keeping the legacy combined guard while exposing separate counters preserves today's allowed total. Setting the two separate limits independently to 12,609,536 without the combined guard would allow up to 25,219,072 and silently raise the effective limit; that is explicitly not proposed.

The accepted preflight policy also already distinguishes fitting snapshot values/mappings, warm-up values/mappings, temporary preparation entries, population records, support states, diagnostic references (100,000), and warning references (1,000,000). Those values and identities are unchanged by this proposal.

## 4. Partial execution policy and proposed additional accounting

The original CP1 partial-runner table below is historical and preserves the provisional values reviewed at that checkpoint. The approved CP2 ceilings that supersede the operation rows are listed in the CP2 disposition section.

| Existing partial field | Type / unit | Current cap | Current meaning / enforcement |
|---|---|---:|---|
| `MaximumConfigurationAttempts` | `int`, attempts | 4,096 | Eligible configuration attempts; checked before each attempt |
| `MaximumAdapterInvocations` | `int`, adapter calls | 50,000 | Prechecked from operation categories and checked at calls |
| `MaximumTensorSpaceOperations` | `int`, TensorSpace calls | 70,480 | Separate precheck/runtime counter; not a NumericBudget or time/memory guarantee |
| `MaximumRetainedSeriesValues` | `long`, retained binary64 values | 4,244,480 | Transformed, residual, d1, d2 principal series values; excludes many other evidence categories |
| `MaximumReconstructedPreparationEntries` | `long`, decimal input-value occurrences | 1,071,360 | Cumulative re-preparation across candidates/cells; checked before numerical execution |
| `MaximumComparisonRecords` | `int`, records | 12,288 | 48 C01/C02/C03 records per candidate |
| `MaximumComparisonPoints` | `long`, point occurrences | 5,000,000 | C01 support points plus C03 pair and primary point records |
| `MaximumC01MatchedPoints` | `long`, point occurrences | 2,383,872 | C01 support-point cap; see derivation review note below |
| `MaximumC03PairSpecificPoints` | `long`, point occurrences | 1,281,024 | 5,004 per candidate times 256 |
| `MaximumC03PrimaryPoints` | `long`, point occurrences | 1,281,024 | Current cap; current fixed support calculation gives a tighter bound (below) |
| `MaximumAggregateRecords` | `int`, rows | 1,872 | Frozen aggregate inventory |
| `MaximumAggregateOriginSlots` | `long`, origin values | 479,232 | 1,872 rows times 256 candidates |
| `MaximumDiagnosticReferences` | `long`, references | 100,000 | Per-cell diagnostic references plus failure references currently counted |
| `MaximumWarningReferences` | `long`, references | 1,000,000 | Per-cell warning references currently counted |

Proposed to add explicit fields in a reviewed schema, not to change these defaults now:

- `MaximumRetainedFittingSnapshotDecimalValues`: 266,496 (256*(63+126+252+600)).
- `MaximumRetainedWarmupDecimalValues`: 5,376 (256*3*(0+1+2+4)).
- `MaximumRetainedPreparedOriginalSeriesDecimalValues`: 1,071,360 conservative structural ceiling (256*(4*(63+126+252+600)+21)); the execution results retain each successful cell's `OriginalSeries`, so these input copies coexist with preflight snapshots and numerical outputs.
- `MaximumCumulativePreparationMaterializationEntries`: 1,071,360, separately naming cumulative re-preparation work. The current `ReconstructedPreparationEntries` is this cumulative count, not a peak scratch count.
- `MaximumRetainedRealizedSupportPointObjects`: proposal ceiling 3,734,784 from 256*(9*600+9,189), a conservative per-candidate bound for 36 C01, 48 C03-pair and four all-16 supports.
- `MaximumRetainedRealizedSupportOperandOccurrences`: 12,609,536, using the accepted preflight conservative bound; actual fully populated candidate formula is `24*N+34,856`.
- `MaximumC03PrimaryOperandReferences`: explicitly count primary point operand copies. The current code passes every all-16 support operand into every primary C03 point. At N=600 this is 83,136 per candidate and 21,282,816 for 256 candidates; selecting only the designated pair would be 10,392 per candidate and 2,660,352 for 256. The current representation does not meet the requested pair-only retention contract and requires a separate fix/review.
- `MaximumLocalTransformationContextIdentityCalculations`: at most six context hashes per C03 point (two selected configurations times three-point stencil); conservative bound from current point caps is `6*(1,281,024+1,281,024)=15,372,288`. The runner currently has cancellation checks but no dedicated count field.
- `MaximumNumericalScratchEntries`: future, explicit logical-entry ceiling. It must separately cover per-cell input conversion, C01 RMS vectors, C03 point/difference arrays, direction lookup maps, aggregate defined-value vectors, and identity-generation buffers. Do not label it bytes or total process memory.

The current per-operation `NumericBudget` remains per adapter/TensorSpace operation as provided by `WindowSensitivitySpecification.NumericSettings`. It is not an experiment-wide budget and is not included in the adapter invocation count.

## 5. Numerical operation inventory and capability matrix

All call maxima below are safe category upper bounds derived from current loops and fixed inventories. They are not claims that 256 fully eligible candidates are jointly possible under the accepted preflight combined support cap.

| Operation | TensorSpace capability / exact API | Aetherion adapter / use | Input domain and max size | Adapter / TensorSpace call ceiling | Owner and failure semantics |
|---|---|---|---:|---:|---|
| Identity transformation | `TensorSpace.SignalProcessing.Smoothing.IdentitySmoother.Smooth` | `TensorSpaceSignalTransformationAdapter.Transform` | Binary64 fitting + warm-up; <=600 for expanding, rolling includes only its bounded warm-up | 4,096 / 4,096 | TensorSpace owns smoothing operation; Aetherion validates/mapping alignment. Adapter failure is per-cell numerical failure; cancellation propagates. |
| Trailing SMA-2/3/5 | `SimpleMovingAverageSmoother.Smooth` with `SimpleMovingAverageOptions` | Same transformer | Same input bounds; rolling warm-up 1/2/4, expanding outputs omit 1/2/4 prefix | Included in 4,096 / 4,096 | TensorSpace owns SMA. No Aetherion smoother replacement. |
| Endpoint-aligned residuals | `SmoothingResult.ResidualSeries` from the smoother | Transformer retains residual series with source endpoint mappings | <=600 values | No extra call beyond transform | TensorSpace produces residuals; Aetherion maps and validates endpoints. |
| Signal scalar metrics | `DescriptiveStatisticsAnalyzer.Analyze` with min/max/mean/population SD/net-change selection | `TensorSpaceDescriptiveMetricAdapter.AnalyzeSignal` | <=600 values | 4,096 / 4,096 | TensorSpace owns statistics; failures stay per configuration. |
| Residual scalar metrics | `ResidualDescriber.Describe`; plus `DescriptiveStatisticsAnalyzer.Analyze` on an absolute-value projection | `AnalyzeResiduals`; Aetherion constructs the pointwise absolute projection, TensorSpace computes statistics | <=600 values | 4,096 / 8,192 | Narrow domain-specific adapter composition; no replacement mean/RMS/statistics algorithm. |
| Raw first differences | `BackwardDifferenceAnalyzer.FirstDifference` plus two `DescriptiveStatisticsAnalyzer.Analyze` calls (RMS and mean of absolute projection) | `AnalyzeFirstDifferences` | <=599 outputs | 4,096 / 12,288 | TensorSpace owns differences, RMS, and mean; Aetherion only maps stencil coordinates and constructs absolute values. |
| Raw second differences | `BackwardDifferenceAnalyzer.SecondDifference` plus two `DescriptiveStatisticsAnalyzer.Analyze` calls | `AnalyzeSecondDifferences` | <=598 outputs | 4,096 / 12,288 | Same ownership/failure contract as d1. |
| C01 matched-support RMS | `DescriptiveStatisticsAnalyzer.Analyze` with RMS selection | `AnalyzeRmsPopulation` | <=598 matched d1 values | 3,072 / 3,072 | New narrow adapter extension delegates RMS to T5. Undefined zero-denominator remains comparison state, not RMS fallback. |
| C01 matched endpoint net change | No general-purpose T5 operation required by this domain-specific comparison | Aetherion endpoint selection and checked finite differences | Two common endpoints per paired signal | 0 / 0 | Aetherion owns coordinate selection/subtraction; non-finite result is calculation failure. |
| C01 direction classification / 3x3 count | Accepted Aetherion `DescriptiveExperimentComparisonEngine.TryClassify` and `DirectionContingencyCellIndex` | C01 comparison workflow | <=598 matched d1 points per pair | 0 / 0 | Domain-specific classification/counting is allowed; uses each signal's own adjacent levels and fixed deadband. |
| C02 signed subtraction | No T5 operation required | `WindowSensitivityC03Point.CheckedSubtract` | 14 metrics x 12 comparisons per candidate | 0 / 0 | Checked alternate-minus-reference; preserve undefined/unavailable status. |
| C03 matched pointwise subtraction | No T5 operation required | `WindowSensitivityC03Point.CheckedSubtract` and coordinate/stencil matching | Pair support <=126 points; primary support <=63 points per domain/group | 0 / 0 | Domain-specific subtraction/matching; non-finite output is failure, not fabricated zero. |
| C03 per-origin mean | `DescriptiveStatisticsAnalyzer.Analyze` with mean selection via `AnalyzeScalarPopulation` | `CreateC03DomainSummary` | Pair <=126, primary <=63 | 24,576 / 24,576 | TensorSpace owns arithmetic mean; pair and primary support are independent. |
| Equal-origin aggregate mean/min/max | `DescriptiveStatisticsAnalyzer.Analyze` with mean/min/max selection | `BuildAggregate` via `AnalyzeScalarPopulation` | <=256 defined origin values per row | 1,872 / 1,872 | TensorSpace owns all aggregate statistics; only successful realized-population defined values enter. |

Invocation derivation:

- Configurations: 4,096 eligible-cell ceiling x 5 adapter calls (transform, signal, residual, d1, d2) = 20,480 adapters. Underlying TensorSpace calls are 10 per cell (1 + 1 + 2 + 3 + 3) = 40,960.
- C01 RMS: 12 first-difference pair supports per candidate x 256 = 3,072 adapter/TensorSpace calls. This corrected count uses the actual matched support for Identity RMS; it is not the former 768 estimate.
- C03 means: 48 pair-specific means plus 48 primary all-16-support means per candidate x 256 = 24,576 adapter/TensorSpace calls. Reuse is not assumed when pair and primary support differ.
- Aggregates: 1,872 potential rows x one statistics call when at least one value is defined = 1,872 adapter/TensorSpace calls.
- Safe upper totals: **50,000 adapter invocations** and **70,480 underlying TensorSpace operations**.
- The first/second-difference metric adapters each invoke one difference analyzer and two statistics analyzer calls. The residual adapter invokes one residual describer and one statistics analyzer. These inner calls explain why adapter and TensorSpace counts differ.
- C01 also performs at most 12 net-change differences and 12 direction contingency scans per candidate; C02 performs 168 signed differences per candidate. C03 performs one checked subtraction per retained point (bounded by the pair and primary point ceilings). These are direct domain arithmetic, not adapter calls or replacements for T5 general-purpose statistics.

## 6. Retained evidence and variable output lengths

For one eligible candidate with W04 fitting length `N`, principal retained numerical value count is:

`W01: 4*(4*63-3) + W02: 4*(4*126-3) + W03: 4*(4*252-3) + W04: sum(4*M-3), M in [N,N-1,N-2,N-4]`.

This equals `7,020 + 16*N - 40` (9,560 at N=600), not a rolling-126 multiplier. A naive all-candidates-at-600 ceiling gives 4,244,480 values. For 256 distinct fully eligible origins with W04 lengths 345..600, the variable-length total is 3,722,240; the accepted preflight support limit means that fully eligible 256-origin fixture is not executable, as shown above.

| Evidence family | Exact fixed/derived inventory | Current accounting disposition |
|---|---:|---|
| Candidates / configurations | 256 / 4,096 | Preflight and execution checks. |
| Unique populations | 57 per candidate: 16 individual, 4 complete-four, 12 C01 pairs, 12 C02 pairs, 12 C03 pairs, 1 shared complete-16 | 14,592 structural records. |
| Expected supports | 88 per candidate: 36 C01, 48 C03 pair, 4 all-16 | 22,528 structural records; expected keys are immutable and shared. |
| Fitting snapshot decimal values | `441+N` per candidate; structural cap 266,496 | Shared per-window snapshots. |
| Warm-up decimal values | 21 per candidate; cap 5,376 | Transformation-specific warm-up evidence. |
| Reconstructed per-configuration fitting/warm-up values | `4*(441+N)+21`; cap 1,071,360 | Cumulative revalidation entries; all candidates' prepared series are held before numerical execution. Successful result cells retain their `OriginalSeries`, so these values become output-retained evidence, not merely discarded scratch. |
| Principal transformed/residual/d1/d2 values | `7,020+16*N-40` per complete candidate | Cap 4,244,480; measured after cell success. |
| C01 support points | `9*N+3,936` per complete candidate (9,336 at N=600) | 2,383,872 hard cap; schedule-aware 256-candidate bound 2,096,256. The current cap is safe but not tight. |
| C03 pair support points | 5,004 per complete candidate | 1,281,024 cap; exact structural product. |
| C03 all-16 primary point records | 2,988 per complete candidate (12 groups x (63+63+62+61)) | Exact 764,928 at 256; current cap 1,281,024 is loose. |
| Comparison records | 12 C01 + 12 C02 + 24 C03 = 48 per candidate | 12,288 cap. |
| C02 metric evidence | 12 groups x 14 metrics = 168 per candidate | 12,096 input comparison metric records at 256; aggregates separately retain reference/alternate/difference roles. |
| C03 primary/supplementary means | Up to 48 each per candidate; independent support sets | 24,576 potential adapter calls total at 256. |
| Aggregates | 1,872 rows, even for empty schedule | 479,232 maximum origin-value occurrences. |
| Diagnostic / warning references | 100,000 / 1,000,000 effective caps | Current execution counts per-cell code arrays and failure references; nested metric diagnostics/warnings are not comprehensively reconciled. |

C03 point-reference issue: for primary C03, `CreateC03DomainSummary` copies all operands from the all-16 support point into each primary comparison point. The contract requires selecting only the designated same-transformation pair operands. With all-16 domain widths, current primary point operand occurrences are 83,136 per candidate (21,282,816 at 256), rather than 10,392 per candidate (2,660,352 at 256) for pair-only operands. This is a known contract mismatch and a major retained-reference gap; it is not silently hidden by the point-count cap.

The runner currently reuses expected support key strings and retains references to the immutable expected support; it does not clone a separate ordered string-key array. It does build realized point/operand/value objects. No resource counter currently gives a complete count of those realized records, source mapping references, C03 operand arrays, C01 scratch arrays, C02 scalar evidence, or nested metric diagnostics.

## 7. Preparation, scratch, identity and lifecycle accounting

- Revalidation reloads and verifies the import, rebuilds admitted dataset/calendar/schedule/specification evidence, then prepares every candidate/configuration and directly compares fitting and warm-up evidence before the first numerical adapter call. `ReconstructedPreparationEntries` is cumulative; `preparedByCandidate` retains prepared cells for all candidates up to that point. The peak retained logical values during this phase can reach the same 1,071,360 structural cap.
- Configuration transforms convert decimal fitting/warm-up inputs to a `SampledSeries`; conversion work is cumulative across configurations, while one call's input length is at most 600. T5's internal workspaces remain governed by the per-call `NumericBudget`; no total process memory guarantee is made.
- Numerical/comparison scratch currently uncounted as a separate dimension includes the <=600-value input conversion, SMA output construction, absolute-value projections, C01 matched RMS vector (<=598), C03 difference vector (pair <=126, primary <=63), C01 direction lookup maps (up to 600 levels per side), and each aggregate's <=256 defined values.
- Identity writing uses an incremental SHA-256 stream and a pooled 4,096-byte buffer; it does not assemble one unbounded JSON/StringBuilder payload. It rejects non-finite doubles and normalizes negative zero. Cancellation is checked during field writing. There is no separate count limit for the number of local transformation-context hashes; a conservative upper from current C03 point caps is 15,372,288.
- Required next policy checkpoints should include before revalidation/materialization, before first numerical operation, before each bounded adapter call, while retaining supports/point evidence, aggregation, identity calculation, and publication. Current runner has corresponding coarse checkpoints and per-loop cancellation, but not all logical-retention high-water counters.
- No elapsed-time, total process memory, or OS allocation guarantee is inferred from logical entry counts.

## 8. Identity and compatibility disposition

New partial execution schemas:

- `aetherion.a2.window-sensitivity-execution-policy.v1`
- `aetherion.a2.window-sensitivity-numerical-result.v1`
- `aetherion.a2.window-sensitivity-result-content.v1`
- `aetherion.a2.window-realized-support.v1`
- `aetherion.a2.window-local-transformation-context.v1`

The policy identity currently binds the resolved specification/preflight identities, dependency evidence, numerical semantic context, resource fields, and deterministic sequential order. Numerical result identity binds retained series, mappings, realized supports, comparisons and aggregate values; content identity binds lifecycle/status/reason evidence. Operational elapsed time and storage paths are excluded.

The partial canonical writer is typed and length-prefixed: UTF-8 string type 1, int32 type 2, int64 type 3, bool type 4, finite binary64 type 5 (little-endian; -0 normalized to +0), enum type 6, DateOnly day number type 7; null uses type 0. SHA-256 is streamed in declared call order. A known-answer test independently freezes an empty result-content identity. A populated 2a.2 independent reference vector is still missing, as is a full field-by-field external oracle for these new schemas.

Do not repurpose rolling-126 identities. If resource fields or semantics change, version the affected new execution policy identity. Do not alter the accepted preflight identity/default in this checkpoint. The feed path fix changes restore configuration only and does not change research identity or package hashes.

## 9. Partial implementation inventory

### Added production files

- `src/Aetherion.Analysis/Contracts/DescriptiveScalarRmsResult.cs`
- `src/Aetherion.Application/Research/Historical/WindowSensitivityExecutionWorkflow.cs`
- `src/Aetherion.Research/Contracts/WindowSensitivityExecutionContracts.cs`
- `src/Aetherion.Research/Fingerprinting/WindowSensitivityExecutionIdentity.cs`

### Modified production files

- `Directory.Build.props` - corrected the default approved local-feed path.
- `src/Aetherion.Analysis/TensorSpace/TensorSpaceDescriptiveMetricAdapter.cs` - added RMS-on-population adapter using T5 `DescriptiveStatisticsAnalyzer`.
- `src/Aetherion.Application/Research/Historical/WindowSensitivityPreflightWorkflow.cs` - exposed authoritative support helpers for the new workflow; existing preparation semantics are reused.
- `src/Aetherion.Research/Contracts/WindowSensitivityPreflightContracts.cs` - bounded diagnostic code input by consumed elements as well as retained unique codes (N2).

### Added/modified tests

- `tests/Aetherion.IntegrationTests/ObservationDomainPreparationIntegrationTests.cs` - repeated-code bound, one-candidate execution, matched RMS, C03 support/predicate evidence, schedule mismatch rejection, empty-schedule aggregation.
- `tests/Aetherion.ResearchTests/WindowSensitivityExecutionContractTests.cs` - policy-bound checks, checked C03 subtraction, independent empty content-identity vector.
- `tests/Aetherion.UnitTests/TensorSpaceDescriptiveMetricAdapterRmsTests.cs` - RMS adapter success and empty-input rejection.

N2 regression uses an enumerable yielding the same diagnostic code indefinitely, asserts constructor rejection after exactly 65 consumed inputs, and passed. The accepted 2a.1 Python reference encoder and its 43 vectors were retained; `python Aetherion\scripts\a2_1_2_2a_1_reference.py --self-check` passed.

### Current workflow and known gaps

The workflow revalidates the historical import and source, checks specification/schedule, reconstructs fitting/warm-up series, executes eligible fixed-matrix cells sequentially, realizes 88 supports, builds C01/C02/C03, realizes populations, builds the 1,872 aggregates, then calculates identities and publishes. TensorSpace source and package version were not modified. Rolling-126 runner code was not changed.

Source review identifies incomplete or unproven requirements:

1. Expected support/population inventories are trusted after constructor/identity checks and cell-level direct fitting/warm-up checks; a complete independent reconstruction/comparison of every expected support key array and all expected memberships from fresh preparation evidence is not demonstrated.
2. A successful numerical cell retains transformation and metric records, but a failed cell discards operation-level partial evidence and records only bounded codes/status. Operation attempt/outcome inventory is incomplete.
3. Execution retention counts omit several nested evidence families: realized support operands/points, metric-record counts, C03 copied operand references, nested numerical diagnostic/warning occurrences, and peak scratch.
4. C03 primary points currently retain all-16 operands rather than only designated pair operands.
5. The schedule-aware derivation of the tightest simultaneous operation/support ceilings is a proposal, not yet covered by exhaustive deterministic boundary tests. Existing conservative caps remain unchanged.
6. The partial scientific tests do not cover the full requested fixtures and edge cases for C01/C02/C03, failures, cancellation, support contradictions, aggregation, empty populations, and identity mutation sensitivity.
7. A populated independent 2a.2 identity known-answer vector and compact validation evidence file remain outstanding.

These are checkpoint review findings, not authorization to proceed to implementation of the remaining scientific work.

## 10. Review decisions requested

1. Accept or reject the feed-path correction as the dependency recovery fix. Evidence indicates a directory-resolution error; package hashes and consumer assembly hashes match the accepted T5 baseline.
2. Decide whether the explicit N1 dimensions should be added in a new preflight policy schema while retaining the legacy combined cap, or whether the accepted cap should remain the only enforcement threshold until another milestone.
3. Review the derived full-eligibility candidate limit (93 under the existing combined budget) and the C01/C03 comparison-point ceilings before any default or identity changes.
4. Decide how to correct C03 primary operand retention and whether all current extra operands are to be excluded from a future schema.
5. Confirm the proposed expanded execution-retention/scratch inventory and the additional context-identity-work counter.
6. Authorize CP2 only after this proposal and source inventory have been reviewed.

## 11. Draft source package disposition

The partial implementation is preserved in the current repository history. CP1 review branch/source location and SHA are to be recorded in the completion report after packaging. Do not merge this checkpoint branch. Do not mark the milestone accepted or complete.

## CP2 architectural disposition and corrections

This addendum preserves the CP1 proposal and its original findings above. CP1 is accepted as an intermediate dependency-recovery/resource-design checkpoint; it does not constitute 2a.2 acceptance. The approved review branch continues the preserved CP1 implementation. TensorSpace remains unchanged, and accepted package versions, archive/assembly hashes, runtime verification and source baseline are not relaxed.

### Accepted decisions

- The `Directory.Build.props` local-feed path correction is approved. The accepted T5 verifier now evaluates `TensorSpaceLocalPackageFeed` through MSBuild and checks it resolves to the Aetherion local package feed before packing or resolving packages.
- Preserve preflight resource-policy v1 schema, identity, default and admission behavior. Continue enforcing `retained expected-support operand occurrences + cumulative temporary support-index operand construction occurrences <= 12,609,536`. Separately expose peak simultaneously retained temporary support-index entries; it is descriptive accounting and grants no additional cumulative capacity.
- Keep the 93/94 maximal-history calculations: 12,491,202 and 12,620,628 combined occurrences for fully eligible origins ending at N=600. Ninety-three is not a universal candidate maximum.
- The C01 matched-RMS resource increase is approved: up to 3,840 matched RMS calls, 50,768 adapter invocations and 71,248 TensorSpace reservations. The additional 768 alternate RMS calls are three per candidate; use exact operand/support/context equivalence before reusing a full-series RMS.
- The partial execution-policy v1 schema was never accepted/frozen. Finalize this draft v1 with the approved resource fields, including the C01 increase; no new v2 is needed solely because this unaccepted draft changed. Existing 2a.1 and earlier identity schemas/vectors remain unchanged.
- Numerical general-purpose operations remain owned by accepted TensorSpace T5. The Aetherion adapter's `AnalyzeRmsPopulation()` delegates to the approved T5 statistics capability. No TensorSpace modification or new dependency approval is authorized.

### Corrected resource inventories

The CP1 inventory above is historical. Apply these implementation-backed F1–F5 corrections for CP2:

1. **F1 principal series:** W01=996, W02=2,004, W03=4,020 and W04=9,560 values at N=600. The complete-origin formula is `7,020 + 16*N - 40` (16,580 at N=600); the 256-origin structural ceiling is 4,244,480. Exact variable output lengths are validated, and structural maximum does not imply admission under every effective policy.
2. **F2 C02:** 12 groups per candidate, 14 metric records per group, 168 records per candidate and 43,008 structural records; up to 129,024 reference/alternate/difference scalar value occurrences.
3. **F3 C03 primary:** select designated pairs from the complete ordered all-16 intersection. Retain only the designated alternate/reference pair operands in each primary point and share immutable all-16 support identity/evidence. Structural primary points: `12 * (63 + 63 + 62 + 61) * 256 = 764,928`. Pair operand occurrences: `12 * 2 * (63 + 63 + 2*62 + 3*61) * 256 = 2,660,352`.
4. **F4 C01:** `9*N + 3,936` points/candidate (9,336 at N=600). The naive 256-origin product is 2,390,016; the schedule-aware bound is 2,096,256. Preserve 2,383,872 as the effective cap, which is an additional conservative guard.
5. **F5 comparison inventory:** 48 comparison groups/candidate are only the grouping representation (12 C01, 12 C02, 24 C03 role-specific); C03 has 96 domain summaries/candidate. Track metric records, point records, operand/scalar occurrences, support evidence, source mappings and population associations separately.

### Approved CP2 operation ceilings

| Resource | Approved hard ceiling | Accounting meaning |
|---|---:|---|
| C01 matched RMS operations | 3,840 | 3,072 Identity RMS operations plus up to 768 additional alternate-operand operations; exact support/operand/context equivalence permits reuse |
| Adapter invocations | 50,768 | Cumulative adapter calls, including the approved additional C01 RMS allowance |
| TensorSpace reservations | 71,248 | Cumulative conservative reserved operations; actual observed T5 attempts remain separately nullable and are not inferred |

These revisions supersede the provisional 3,072 / 50,000 / 70,480 values in the historical CP1 table and in its earlier invocation derivation. They do not change the accepted preflight resource policy or any other CP2 resource limit. The additional 768 RMS operations are a ceiling, not a requirement to recalculate operands whose exact matched support and numerical context prove existing RMS reuse valid.

### Execution accounting and lifecycle

The CP2 execution policy also accounts for original-series decimal values; realized support records, points and operands; source-mapping references; metric records and scalar values; C01 RMS/direction scratch; C02 values/differences; C03 primary/supplementary means and pair-only operands; local transformation-context identity work; nested diagnostics and warnings; peak logical scratch; and cumulative authoritative revalidation/reconstruction/identity-generation work. All formulas use checked wide arithmetic. These limits are evidence/work bounds, not process-memory or elapsed-time guarantees. Adapter calls are reserved before invocation; reserved capacity is distinct from observed T5 attempts, which remain nullable when T5 exposes no reliable attempt counter. Per-call `NumericBudget` semantics remain unchanged.

### Current implementation and review state

The runner reloads source/import evidence, reconstructs the schedule/specification and preflight, validates retained candidate evidence, reconstructs fitting/warm-up preparation and support coordinates, then starts numerical calls. The execution policy is sequential. C01/C02/C03 comparisons preserve typed unavailable/undefined/failure states; failed configurations do not contribute to eligible successful aggregates. Exactly 57 unique population keys and 1,872 aggregate rows are the frozen output inventory; aggregate statistics use T5 and equal-origin weighting without supplementary fallback.

The required CP2 design records are [controlled execution](A2_1_2_2A_2_CONTROLLED_EXECUTION.md), [comparison and aggregation](A2_1_2_2A_2_COMPARISON_AND_AGGREGATION.md), and [identity/resource contracts](A2_1_2_2A_2_IDENTITY_AND_RESOURCE_CONTRACTS.md). A compact, reproducible execution validation evidence file is maintained under `docs/evidence/`. The 43 accepted preflight reference vectors remain intact. Complete independent production-to-reference study-level L01–L15 verification is deferred to 2a.3.

**Disposition:** CP2 remains an implementation candidate pending final review. Do not merge into main, mark architectural acceptance, begin 2a.3, or run a complete L01–L15 scientific study.
