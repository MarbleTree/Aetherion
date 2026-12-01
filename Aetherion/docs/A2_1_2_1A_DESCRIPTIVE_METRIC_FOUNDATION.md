# Aetherion A2.1.2.1a — TensorSpace T5 Descriptive Metric Foundation

**Status:** A2.1.2.1a R1 integrity refinements and integration coverage are implemented and verified; architectural/source review is pending. This milestone adds independently callable descriptive operations over accepted A2.1.1 transformation results. It does not implement experiment orchestration, cross-origin aggregation, persistence, forecasting, or visualization.

## Accepted baselines and source reconciliation

- Starting Aetherion baseline: `b6cb987c2d1322d0729d907b42c848b35becc576` (accepted A2.1.2.0).
- Accepted TensorSpace source closure: `499e2dff34637386bdea82663d0871fe08fe6392` (T5). The checkout was clean when verified; no TensorSpace source was changed.
- The accepted public source, not earlier proposed signatures, was used to bind the integration. T5 exposes `DescriptiveStatisticsAnalyzer` with `DescriptiveStatisticSelection`, `BackwardDifferenceAnalyzer.FirstDifference` / `SecondDifference`, and `ResidualDescriber` with selected mean/RMS residual statistics. Existing T4 smoothing, T1 FFT and T2 harmonic package APIs remain available.
- Accepted A2.1.2 specification and T5 differ in two relevant areas: TensorSpace T5 explicitly defers median/general quantiles, and it does not supply a direct mean-absolute-magnitude or maximum-absolute-magnitude statistic. The cross-origin median is deferred; no Aetherion median substitute is implemented. Mean absolute magnitude is composed as bounded `abs(x)` projection followed by TensorSpace Mean, and maximum absolute magnitude uses TensorSpace Maximum over that same projection. It is not `MeanAbsoluteDeviation`, which centers each value on the mean.
- T5's second-difference operation evaluates the exact raw stencil `x[t] - 2*x[t-1] + x[t-2]` under its single-rounding convention. It is not calculated by subtracting previously rounded first differences.

## API mapping and metric inventory

All entry points are independently callable on `TensorSpaceDescriptiveMetricAdapter`; none invokes a mandatory analysis pipeline. Only required statistics are selected, and unrequested variance or other statistics are not requested.

| Operation | Requested numerical capability | Aetherion metrics |
|---|---|---|
| `AnalyzeSignal` | TensorSpace `DescriptiveStatisticsAnalyzer`: minimum, maximum, mean, population standard deviation; add net change only when Aetherion's minimum is met | Observation count; minimum; maximum; mean; population standard deviation; net change |
| `AnalyzeFirstDifferences` | TensorSpace `BackwardDifferenceAnalyzer.FirstDifference`; TensorSpace RMS; bounded pointwise absolute projection followed by TensorSpace Mean | Explicit first-difference series; mean absolute first difference; RMS first difference |
| `AnalyzeSecondDifferences` | TensorSpace `BackwardDifferenceAnalyzer.SecondDifference`; TensorSpace RMS; bounded pointwise absolute projection followed by TensorSpace Mean | Explicit second-difference series; mean absolute second difference; RMS second difference |
| `AnalyzeResiduals` | Accepted transformation residual values passed to `ResidualDescriber` for selected signed Mean and RMS; bounded absolute projection followed by TensorSpace Mean and Maximum | Mean residual; mean absolute residual; RMS residual; maximum absolute residual |

Stable identifiers and version `1` are defined in the adapter and the [descriptive metric specification](A2_1_2_DESCRIPTIVE_METRIC_SPEC.md). Minimums remain Aetherion-owned: level and residual metrics need one observation; net change needs two even though TensorSpace defines singleton net change; first and second differences need two and three input values, respectively; each difference summary needs at least one difference. An unmet minimum is mathematically undefined, not a numerical execution failure.

The adapter explicitly maps TensorSpace `AnalysisMetric` states and reads guarded metric values only when available. It propagates descriptors, effective options, warnings, error codes, estimates and failure diagnostics. Numerical failures are never converted to undefined metrics or successful partial results. A series metric carries an explicit immutable series result and no placeholder scalar.

## Result, identity, and coordinate contracts

The immutable operation result keeps the accepted `SignalTransformationResult`, effective non-token numeric settings, operation status, metrics, series (where applicable), and diagnostics. Each metric records its stable identifier/version, status, nullable scalar or explicit series, count/denominator, numerical unit, signal-domain family, effective signal/residual identity, original coordinate support, numerical implementation descriptors/options, warnings, resource estimates, and applicable reason/error. Undefined values are not represented as zero, NaN, infinity, or a successful failure-shaped fallback. No persistent schema or serializer was introduced.

R1 makes operation diagnostics complete and deterministic: successful first/second difference diagnostics list backward difference, RMS statistics, pointwise absolute projection, and projected Mean in execution order. Failed operations include only computations actually attempted, identify the failed step, and omit later unexecuted steps. Each metric points only to its own required computations. TensorSpace estimate versions and values are retained when available; failed calls without estimate metadata preserve `null`, not invented version-zero or zero estimates. The Aetherion projection estimate is version 1 (`N` work units, `16*N` estimated additional bytes), accounting for the absolute-value array and the subsequent sampled-series copy. This is not measured peak memory and excludes runtime/object overhead and TensorSpace's separate estimate.

Counts/support distinguish the input observations, expected difference outputs/endpoints, and realized intermediate numerical outputs/endpoints. A failed operation publishes no partial point values. If a later summary fails after difference calculation succeeded, the failed series records the computed output count and endpoint support without publishing those values; failed metrics retain empty realized metric support and the full expected support. For `Available`, sample count is the actual metric sample count; undefined/not-requested/failed metrics have no scalar or series value. Failure metrics use zero realized metric count, preserve expected counts/support, and keep formula denominators explicit. Observation count's unit remains `observation` in every state.

The consumer boundary checks the effective signal and residual identities against the actual transformation configuration, algorithm descriptor/options, source signal identity, units, source mappings, and residual origin. This implements the deferred A2.1.1 R1-N3 defensive validation without redesigning accepted transformation contracts. Residual analysis consumes the exact residual values supplied by the accepted transformation; it neither recomputes them nor labels them noise. Original financial decimals, dates, source rows, provenance and transformation result remain available and unchanged.

Difference values are raw backward differences. Their declared value unit is preserved and observation-step/order is separate metadata; they are not physical derivatives. For TensorSpace-validated output offset `k`, a first-difference local index `j` maps to original fitting endpoint `k+j+1`; a second-difference index maps to `k+j+2`. The result separately retains local numerical index, original endpoint/source mapping, numerical evaluation coordinate, and causal availability coordinate. Evaluation offsets are `0.5` for first differences and `1` for second differences; causal availability is the right endpoint. Values are not shifted to evaluation centers or theoretical group delay. Warm-up-only outputs are excluded; expanding-history omissions remain omitted and mapped values are never presented as original fitting coordinates without validation.

## Numeric context, cancellation, and resource boundaries

Each TensorSpace numerical call receives an effective `NumericContext` with the supplied seed, tolerances, missing/infinite policies, budget, algorithm options and linked application/context cancellation token. The linked token is established before resource and identity validation; an already-observed cancellation takes precedence over subsequent validation errors. Result metadata captures the effective non-token settings. Cancellation is checked before input construction, during bounded input copying, projection, validation and coordinate mapping, between numerical operations, during result support validation/materialization, and immediately before successful publication. An observed cancellation propagates as `OperationCanceledException`; no partially constructed result is published as successful.

The accepted Aetherion 100,000 combined fitting/warm-up observation limit is checked before identity scans and result/projection allocations where practical. Absolute-value projections, mapped arrays and materialized results are bounded by that cap. The projection's version-1 `16*N` estimate covers exactly two explicit `double[]` buffers: one for `abs(x)` and one copied into TensorSpace's `SampledSeries`; it is not measured peak memory and excludes framework/runtime/object overhead, builder/materialization overhead, and the separately reported TensorSpace estimate. TensorSpace budgets apply per numerical operation. Budgets for the constituent operations are not cumulative and do not claim an experiment-wide limit. No value is clamped, imputed, silently replaced, or presentation-rounded.

Transformation validation compares recorded effective options byte-for-byte with the reconstructed configuration's canonical options: Identity requires `{}`; SMA requires canonical JSON containing exactly its actual positive window size. This complements the retained configuration/schema, algorithm/version, signal/residual identity, units, warm-up, alignment, and source-mapping validation.

## Verification evidence

The package-only integration remains unchanged. On 2026-12-01, `scripts/Verify-TensorSpaceT5.ps1` verified the exact clean source commit, packed the two packages, restored with a newly isolated NuGet cache, checked the intended local feed in `project.assets.json`, compared feed package hashes to isolated-cache hashes, and verified package assembly identities/hashes against both Aetherion test-consumer outputs. Restore sources included the local feed and ordinary NuGet sources; the resolved package archives and their hashes matched the generated local-feed artifacts.

| Package / assembly | Package identity / assembly identity | SHA-256 |
|---|---|---|
| TensorSpace.Core package | `TensorSpace.Core/1.0.0` | `B6EC08F72388552A85AE23BC85AE2C05E2F86142417FF421AE5927D5760FE74F` |
| TensorSpace.Core assembly | `TensorSpace.Core, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null` | `D8AAC149904E9634299D1E8A69F982FC65C13F3989CEBEF225CAA506F0620525` |
| TensorSpace.SignalProcessing package | `TensorSpace.SignalProcessing/1.0.0` | `A486D219C990BE2A7FD2B562DC003B6AC326CE5608558B1782ABC059F739E642` |
| TensorSpace.SignalProcessing assembly | `TensorSpace.SignalProcessing, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null` | `3923A46537755C9D260E3B6BE28D357B697F9F76A719A88891A74B2469E9C3D7` |

The Core and SignalProcessing consumer assemblies in both UnitTests and IntegrationTests matched their package-derived identity and hash exactly. This build did not infer T5 from version strings: package identities remain 1.0.0 and assembly identities 1.0.0.0 across the T4-to-T5 source change. Archive hashes are compared only within this verification run, not against historical package archives. PowerShell execution policy was `Unrestricted`; the documented verifier ran without bypassing policy. The isolated cache was retained for inspection.

The original T5 acceptance run's clean Release solution build succeeded with zero warnings and zero errors; its focused descriptive unit tests passed 9/9 and transformation-workflow integration tests passed 9/9. R1's isolated T5 dependency verifier again confirmed the accepted clean source commit, local-feed restore, package/assembly identity and hashes, and a clean Release solution build (0 warnings/errors); focused tests passed 13/13 descriptive unit and 9/9 transformation-workflow integration. The verifier does not run the full suite. Separately, `dotnet test .\Aetherion.slnx --configuration Release --no-build --no-restore` passed 560/560: 249 Unit, 208 Integration, and 103 Research; zero failures or skips. This preserves the accepted 547-test baseline and adds four unit tests. PowerShell execution policy was `Unrestricted`; no policy bypass was used. R1 verifier evidence for code commit `d83729c`: `%TEMP%\Aetherion-T5-dependency-evidence-c624fc593b544aaaa6efb7312f45c1e3.json`.

## Deferred scope and known limitations

Roughness ratio/reduction, paired net-change difference, matched direction agreement, and cross-origin aggregation remain specified but unimplemented until later matched-comparison/experiment contracts. Cross-origin mean/minimum/maximum/defined-count/coverage are future summaries only; individual per-origin values must remain preserved. Median/quantiles, orchestration, common-cohort selection, persistence, canonical serialization, CLI, visualization, trend/turning-point/frequency analysis, forecasting and real-market experiments remain out of scope. Numerical budgets are per operation, not cumulative. No TensorSpace source, release tag, published package, or generated binary commit was created.

## Changed surfaces

- `src/Aetherion.Analysis/Contracts/DescriptiveMetricContracts.cs`
- `src/Aetherion.Analysis/TensorSpace/TensorSpaceDescriptiveMetricAdapter.cs`
- `tests/Aetherion.UnitTests/TensorSpaceSignalTransformationAdapterTests.cs`
- `tests/Aetherion.IntegrationTests/ObservationDomainPreparationIntegrationTests.cs`
- `scripts/Verify-TensorSpaceT5.ps1`
- `docs/A2_1_2_1A_DESCRIPTIVE_METRIC_FOUNDATION.md`
- `docs/A2_1_2_DESCRIPTIVE_METRIC_SPEC.md`
- `docs/A2_1_2_IMPLEMENTATION_PLAN.md`
- `docs/A2_TENSORSPACE_CAPABILITY_GAPS.md`
- `docs/A2_DECISION_LOG.md`
- `docs/A2_ROADMAP.md`
- `docs/A2_1_1_SIGNAL_TRANSFORMATION.md`
- `migration-log.md`

The accepted 1a scope and recorded T5 package evidence remain historical and unchanged. A2.1.2.1c now consumes these adapters for controlled in-memory execution and extends dependency evidence to the actual restore assets and loaded assemblies; see [A2.1.2.1c controlled execution](A2_1_2_1C_CONTROLLED_EXECUTION.md).
