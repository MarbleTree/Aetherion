# Aetherion A2.1.2.2a.2 — Controlled Execution

**Status: CP2 is conditionally accepted as the controlled numerical execution engineering checkpoint.** Implementation and regression evidence do not establish independent validation of a populated scientific execution. That requirement is carried as CF1, the mandatory first validation gate of A2.1.2.2a.3. This is descriptive research, not forecasting or investment-strategy development. Do not begin 2a.3 implementation before the architect's detailed assignment.

## Scope and accepted dependencies

This runner builds on accepted A2.1.2.2a.1 R1 preflight commit `b650a900caacebecbe0cef2b5e3461a4aa61759c` and accepted TensorSpace T5 `499e2dff34637386bdea82663d0871fe08fe6392`. It leaves TensorSpace, its approved package/assembly hashes, the accepted preflight resource-policy schema and identities, and the rolling-126 execution path unchanged. The CP1 local-feed path repair is retained and the T5 verifier now checks the evaluated MSBuild property before package verification.

## Authoritative preflight gate

No numerical adapter is invoked until the execution workflow has:

1. Verified the pinned numerical dependency evidence and reloaded the stored import/source evidence.
2. Reapplied the established admission and cutoff workflow, resolved the calendar schedule, and reconstructed the specification from the authoritative request.
3. Re-run the accepted preflight workflow against the source, then compared specification/preflight identities, candidate count and support-retention counts with the submitted evidence.
4. Reconstructed each candidate/configuration's preparation from the admitted dataset, checking eligibility, fitting support, warm-up support, mapping coordinates, output lengths and omitted prefixes against fresh evidence.
5. Recomputed all expected population membership and all 88 expected support records per candidate through the accepted preflight semantic/identity validation. Fabricated evidence is not trusted because its local hash is internally consistent.
6. Checked the resulting work and evidence bounds and cancellation before entering numerical execution.

A revalidation discrepancy returns a failed result before numerical work. Cancellation propagates as cancellation; it is not converted into a successful or partial publication. The accepted existing admission implementation remains the source of truth; this runner does not add a second financial-admission implementation.

## Numerical capability matrix

The production adapter in `WindowSensitivityExecutionNumericalAdapter.cs` delegates general-purpose numerical work to existing TensorSpace T5 APIs. The application layer selects coordinates/supports and performs only domain-specific comparison arithmetic, direction classification/counting and evidence assembly.

| Operation | TensorSpace capability / Aetherion adapter | Input domain and unit | Context/budget and output/failure behavior | Maximum invocation inventory |
|---|---|---|---|---:|
| Identity transformation | `TensorSpaceSignalTransformationAdapter.Transform` | Prepared fitting observations; price unit | Specification numeric context; transformation result or explicit failure | Included in 20,480 configuration calls |
| Trailing SMA | Same transformation adapter; T5 signal transformation | Prepared fitting observations; price unit; warm-up follows accepted policy | Same per-operation context; no independent smoothing code | Included in 20,480 configuration calls |
| Endpoint-aligned residuals | `TensorSpaceDescriptiveMetricAdapter.AnalyzeResiduals` | Accepted transformed/residual series; price unit | T5 descriptive metric result, diagnostics and failure state | Included in 12,288 configuration metric calls |
| Raw first differences | `AnalyzeFirstDifferences` | Transformed level signal; price unit per adjacent difference | T5 descriptive metric result; coordinate selection remains in Aetherion | Included in 12,288 configuration metric calls |
| Raw second differences | `AnalyzeSecondDifferences` | First-difference series; price unit per second difference | T5 descriptive metric result; coordinate selection remains in Aetherion | Included in 12,288 configuration metric calls |
| Accepted signal scalar metrics | `AnalyzeSignal` | Transformed signal; price unit | T5 metric operation; explicit succeeded/failed result and nested diagnostics | Included in 12,288 configuration metric calls |
| Accepted residual scalar metrics | `AnalyzeResiduals` | Endpoint-aligned residual series; price unit | T5 metric operation; explicit succeeded/failed result | Included in 12,288 configuration metric calls |
| Difference RMS | T5 `AnalyzeRmsPopulation` through the Aetherion adapter | Exact ordered C01 matched first-difference population; price-unit difference | Per-operation `NumericContext`; finite RMS result or explicit failure | At most 3,840, split identity/alternate as required |
| Matched-support RMS | Same T5 RMS capability | Each C01 operand independently selected on the same authoritative matched first-difference support | No padding/cropping; exact zero denominator is undefined | Included in the 3,840 RMS ceiling |
| Matched endpoint net change | No general numerical primitive needed; Aetherion selects authoritative endpoints and performs checked signed arithmetic | First/last matched levels; price unit | Checked finite subtraction; mathematical undefined if fewer than two endpoints | Domain comparison arithmetic; no T5 reservation |
| Direction classification and contingency counting | No TensorSpace classification API required; Aetherion classifies accepted matched first differences and counts the 3x3 cells | Own-series matched first differences; price-unit differences | Tolerance-aware classification; zero/unknown remains its own class | Domain comparison arithmetic; no T5 reservation |
| Checked signed subtraction | Aetherion `WindowSensitivityC03Point.CheckedSubtract` | Matched right minus left value; compatible price-unit operands | Checked finite result; overflow/non-finite is a comparison failure | Per retained C03 point; not a TensorSpace operation |
| Mean of matched pointwise differences | T5 `AnalyzeScalarPopulation` through the Aetherion adapter | Ordered matched signed differences; compatible unit | Per-operation context; explicit outcome and diagnostics | 12,288 supplementary plus 12,288 primary maximum |
| Equal-origin mean/minimum/maximum | T5 `AnalyzeScalarPopulation` through the adapter | One defined scalar per eligible, successfully executed origin; same metric/unit key | One equal-weight value per origin; failed or undefined evidence excluded, never replaced by supplementary values | 1,872 aggregate rows/operations maximum |

No independent production RMS, statistical-mean, variance, smoothing or finite-difference algorithm was introduced. The internal execution adapter preserves these TensorSpace ownership boundaries and provides a controlled failure seam; its production implementation delegates directly to the approved APIs.

### Operation reservations and evidence

The approved hard ceilings are 4,096 configuration attempts, 50,768 adapter invocations, and 71,248 TensorSpace operation reservations. The inventory is 20,480 configuration adapter calls / 40,960 reservations; up to 3,840 C01 matched RMS calls; 12,288 supplementary and 12,288 primary C03 means; and 1,872 aggregate statistics calls. The C01 allowance is 3,072 identity RMS calls plus up to 768 additional alternate RMS calls (three per candidate). These are upper bounds, not a requirement to recalculate an exactly reusable RMS.

Before each call, the runner reserves adapter and TensorSpace capacity. It records `NotAttempted`, `AttemptedSucceeded`, or `AttemptedFailed`; the reservation count is distinct from observed underlying TensorSpace attempts. T5 does not expose a reliable per-call attempt counter here, so observed attempts remain null rather than being inferred from returned diagnostics. A failed operation does not imply that later operations succeeded. Per-operation numeric budgets remain those of the accepted numeric context.

## C01 RMS correctness and approved allowance

Both operands in a roughness ratio use the same complete, ordered, authoritative matched first-difference support. Each operand is selected from its own validated realized support coordinates, sorted by local numerical index, and passed to T5 RMS. A full-series alternate RMS is reused only when ordered local-index coverage is complete and unique, operand values are bitwise identical on that complete support, and the numerical operation/context are identical. Output-length inequality alone does not force recalculation; approximate support, unrelated RMS values, padding and cropping are prohibited.

The 300-fitting-observation expanding fixture produces Identity/SMA-2/SMA-3/SMA-5 output lengths 300/299/298/296 and pair-specific matched first-difference support lengths 298/297/295. Tests check matched RMS against independently selected operands, full-series versus matched RMS population sensitivity, exact-equivalence reuse, roughness ratio/reduction and the exact-zero denominator. RMS scratch accounts for two arrays (indexes and values): up to 598 values / 1,196 logical entries per invocation. RMS limits are checked before the adapter call and cancellation is checked during selection.

## Execution lifecycle and evidence

Every cell is either excluded before execution, not attempted after a stop, attempted and succeeded, or attempted and failed. A failed cell can retain bounded diagnostic/operation evidence but is not eligible for C01/C02/C03 or aggregates that require successful execution. Mathematical undefinedness, unavailable support, numerical failure, dependency failure, resource failure, cancellation and fatal integrity failure remain distinct states. Aggregate operations have their own attempt evidence and failure code; a numerical result is never synthesized when an operation fails.

Execution ordering is deterministic and sequential: scheduled candidate order, then configuration index with the fixed matrix's window-major/transformation-major sequence. The execution-policy identity uses `sequential-candidate-major-window-major-transformation-major-v1`. A two-candidate production test asserts all 32 transformation operations appear in that exact order. Population execution retains the accepted eligible-and-required-cells-succeeded rule, with an independent versioned identity for each realized membership state.

Cancellation checkpoints cover source/preflight revalidation, candidate and cell reconstruction, before numerical execution, each cell, support iteration, comparisons, aggregation and identity generation. Nested numerical diagnostics and warnings are counted across cell and comparison/aggregate owners. Explicit caps retain failure/warning references; no evidence is silently discarded to fit a cap.

## Execution resource ceilings

These are logical evidence/work bounds, not process-memory or elapsed-time guarantees. Limits below are effective hard ceilings; a lower caller policy is enforced before work.

| Dimension | Ceiling | Meaning |
|---|---:|---|
| Configuration attempts / adapter calls / TensorSpace reservations | 4,096 / 50,768 / 71,248 | Cumulative operations; reservation is not observed-attempt evidence |
| Principal series values | 4,244,480 | Cumulative expected transformed/difference principal values |
| Fitting snapshot / warm-up decimal values | 266,496 / 5,376 | Retained input evidence |
| Reconstructed preparation entries | 1,071,360 | Cumulative authoritative revalidation/reconstruction work |
| Retained original-series values | 1,071,360 | Retained original input values |
| Comparison groups / all comparison points | 12,288 / 5,000,000 | Retained structural evidence; additional family-specific point caps also apply |
| C01 matched points | 2,383,872 | Retained C01 support points; not the naive 256-origin product |
| C03 pair-specific / primary points | 1,281,024 / 764,928 | Retained supplementary and all-16 primary points |
| C03 primary pair operands | 2,660,352 | Pair-only operands retained in primary point records |
| Aggregate rows / origin slots | 1,872 / 479,232 | Frozen inventory and association slots |
| Realized support records / points / operand occurrences | 22,528 / 3,734,784 / 12,609,536 | Retained support evidence |
| Source-mapping references | 173,523,200 | Retained coordinate provenance occurrences |
| Metric records / comparison metric records | 147,280 / 79,872 | Retained descriptive/comparison records |
| C02 metric records / scalar values | 43,008 / 129,024 | Retained reference/alternate/difference scalar evidence |
| All scalar values / C03 comparison operands | 708,080 / 7,127,040 | Retained scalar and pair operand occurrences |
| C03 means; local context identities | 24,576; 7,127,040 | Cumulative numerical/identity work ceilings |
| C01 RMS input values / peak RMS scratch | 2,383,872; 598 values / 1,196 entries | Cumulative selected values and peak simultaneous logical scratch |
| Peak direction / C03 mean / aggregate scratch | 1,209 / 126 / 512 entries | Peak logical scratch, not retained result evidence |
| Identity encoding buffer | 4,096 bytes | Peak logical encoder buffer |
| Diagnostic / warning references | 100,000 / 1,000,000 | Retained nested references across all evidence owners |

Preflight policy v1 is unchanged. Its existing `RetainedExpectedSupportOperands + CumulativeTemporarySupportIndexOperands <= 12,609,536` remains the combined admission rule; the separately reported peak temporary support-index entries (ceiling 12,375) do not authorize more cumulative work. For a fully eligible maximal history ending at N=600, 93 origins require 12,491,202 combined occurrences and 94 require 12,620,628, above the accepted limit. Ninety-three is not a universal maximum candidate count.

The corrected F1–F5 formulas and detailed evidence accounting are recorded in [the CP2 identity and resource contracts](A2_1_2_2A_2_IDENTITY_AND_RESOURCE_CONTRACTS.md) and the historical [CP1 proposal reconciliation](A2_1_2_2A_2_RESOURCE_POLICY_PROPOSAL.md#cp2-architectural-disposition-and-corrections).

## Known-answer and regression gates

The accepted A2.1.2.2a.1 Python reference encoder and all 43 vectors remain unchanged. Bounded CP2 production traces match the independent policy/numerical encoders, and all four realized-support availability-state vectors have independent known answers; details are in the [identity/resource contract](A2_1_2_2A_2_IDENTITY_AND_RESOURCE_CONTRACTS.md). Numerical-result identity binds successful numerical semantics, while resource limits, diagnostic estimates/messages and lifecycle evidence are separated into execution-policy/result-content identities. CP2 is conditionally accepted as an engineering checkpoint, not as independent scientific validation. CF1 requires a semantic evidence exporter and independent populated execution reference, and must pass before the complete L01–L15 study. Do not claim that study independently validated or begin 2a.3 before the detailed assignment.
