# Aetherion A2.1.2.1c — Controlled Descriptive Experiment Execution

**Status:** Implemented pending source review and milestone acceptance. This milestone adds bounded in-memory execution over the accepted A2.1.2.1b R1 preflight. It does not persist artifacts, run predictive experiments, or produce visualization.

## Accepted baselines and scope

- Aetherion A2.1.2.1b R1: `5912eb85029f913aec376d5784db1652bd49c5e3`; regression baseline 587 passing tests (250 Unit, 224 Integration, 113 Research).
- TensorSpace T5 source closure: `499e2dff34637386bdea82663d0871fe08fe6392`; source is separately verified at this exact commit with a clean worktree. TensorSpace source is unchanged.
- E01–E04 remain Identity, trailing SMA-2, SMA-3, and SMA-5, with a 126-observation fit and exact warm-up 0/1/2/4.
- The existing verified import, authoritative calendar admission and preparation workflow, signal transformation adapter, and descriptive metric adapter are reused. Numerical work remains behind the existing Aetherion Analysis boundary; calendar and financial eligibility remain Aetherion-owned.
- The runner executes synthetic and imported historical inputs only when explicitly supplied. No market experiment, forecast, optimizer, persistent artifact store, or new general-purpose workflow engine is introduced.

## Specification version compatibility

A2.1.2.1b accepted specification schema v1 without a direction-classification policy. That schema and its previously computed identity retain their original meaning. A2.1.2.1c introduces specification schema v2 and includes the versioned policy `aetherion.a2.direction-classification.numeric-deadband.v1`, version 1, with absolute tolerance `0` and relative tolerance `1e-10` in the canonical specification identity. Schema v1 is not silently reinterpreted, and this in-memory runner does not deserialize or upgrade v1 specifications; callers must explicitly construct a schema-v2 specification.

The fixed tolerance is evaluated per signal from its own adjacent levels. For accepted first-difference value `delta = b - a`, `tau = absoluteTolerance + relativeTolerance * max(abs(a), abs(b))`. `delta > tau` is Up, `delta < -tau` is Down, and either boundary or the interval between them is Flat. Nonfinite intermediates are explicit calculation failures. TensorSpace solver tolerances and economic/profitability thresholds are not substituted.

## Authoritative preflight and input reconstruction

Execution accepts only a successful application-controlled preflight result retaining its verified import and admitted dataset. Before numerical work, the application re-admits the source, re-enumerates the complete ordered schedule using the existing calendar implementation, reconstructs the specification-aware cohort, and validates all candidate/configuration eligibility, cutoff, source provenance, support identities, and retained fitting snapshots. Research does not duplicate calendar logic.

For every individually eligible configuration the workflow reconstructs the exact 126 fitting observations, exact required warm-up, original decimal adjusted-close values, original coordinate/source mappings, cutoff, prospective targets, and financial provenance. It recalculates fitting and warm-up identities and compares values and mappings to the frozen support snapshot. Any mismatch is a fatal integrity failure before publication. No future observation enters the fit. The existing limitation remains: full-import admission can reject an otherwise earlier-origin input because of a malformed record elsewhere in the verified import.

Every scheduled candidate and its original preflight disposition remains in the execution result. Preflight-excluded configurations are never run. Individually eligible configurations are run even outside the all-four common cohort. Execution order is ascending candidate date, then E01–E04, sequentially. A completed result does not mutate or replace the frozen cohort.

## Execution, matching, and aggregation

Each eligible configuration runs its accepted transformation, then `AnalyzeSignal`, `AnalyzeFirstDifferences`, `AnalyzeSecondDifferences`, and `AnalyzeResiduals` in order. A successful rolling configuration must retain 126 transformed levels, 126 residuals, 125 first differences, and 124 second differences. Failed configurations retain completed transformation/operation evidence and stable diagnostic context but are not treated as complete observations in matched analysis. Undefined individual metrics remain distinct from operation failure.

Primary E02/E03/E04 comparisons use only origins in the frozen four-way cohort where all four configurations succeeded; all three primary comparisons share that realized origin set. Supplementary pairwise comparisons use origins where E01 and the corresponding transformed configuration were individually eligible and succeeded. Supplementary output is explicitly labeled and never substitutes for primary output.

Matching uses original endpoint coordinates, source mappings, units, fitting-support identity, instrument, source/import, price basis, origin, cutoff, and admission policy. Level, first-difference, and second-difference support are retained separately; fixed rolling expected support is 126/125/124. No interpolation, coordinate shifting, bridging, or array-position-only matching is permitted.

The paired metrics retain their v1 identifiers: roughness ratio, roughness reduction, net-change difference, and first-difference direction agreement. A zero Identity roughness denominator makes ratio and reduction undefined; reduction is not clamped. Direction agreement retains numerator/denominator and the full 3-by-3 contingency table in fixed Down, Flat, Up order, with rows for Identity and columns for the transformed signal. Both-flat pairs agree.

Per-origin descriptive measurements remain authoritative. Cross-origin aggregates report expected, eligible, attempted, successful, defined, undefined, and failed/unavailable counts; coverage numerator is defined metric count and denominator is the declared expected-origin population. Configuration populations use all scheduled candidates as expected origins; primary comparisons use the frozen common-cohort count; supplementary comparisons use all scheduled candidates. Undefined and unavailable origins remain in denominators. Mean/minimum/maximum use equal origin weight over defined values only; an empty defined population has undefined summaries, and a singleton is not evidence of stability. Overlapping origin windows are not pooled as independent samples. Median/quantiles, confidence intervals, significance tests, rankings, and optimization remain deferred.

## Dependency evidence at execution time

The default Application evidence provider fails closed unless it can locate the executing consumer's `project.assets.json`, both exact TensorSpace package identities, the restored package archives and NuGet SHA-512 restore records, and matching local-feed archives listed by that restore. It checks the archive sidecar and restore SHA-512, computes actual SHA-256 values for the local-feed and resolved archives, and verifies that the package-derived Core and SignalProcessing assemblies match the actual loaded assembly identities, locations, and SHA-256 values. The package source commit and clean-tree state come from the separately accepted T5 verification evidence; per-build archive hashes are recorded as run evidence and are not required to equal an earlier independent pack. Runtime/framework and process/OS architecture are retained. The loaded assembly paths are evidence only and are excluded from deterministic scientific identities.

Current verified package/assembly hashes are recorded in the migration log and the dependency-verification procedure in [A2.1.1 signal transformation](A2_1_1_SIGNAL_TRANSFORMATION.md). A successful restore or package version string alone is not sufficient. A runtime without verifiable restore/package/assembly files returns an explicit dependency-verification failure; it must not fabricate evidence.

## Bounded retention and identities

The default execution caps are 8,000 eligible configuration attempts, 40,000 transformation/descriptive adapter calls, 4,008,000 principal numerical values, 12,000 comparison records, 4,500,000 matched coordinate pairs, 176,000 metric records, 29,316,000 retained coordinate-mapping references, 2,560,000 numerical diagnostic records, and 80 aggregate records. These ceilings are derived from the fixed matrix and implementation: 501 principal series values and 2,508 coordinate references per configuration; up to six primary/supplementary comparisons per candidate, each retaining 375 matched pairs and 750 mapping references; 126 fitting snapshot mappings per candidate; and 16 descriptive plus four comparison metrics per record group. Checked arithmetic rejects calculable request overruns before numerical execution. Diagnostic collections are bounded to 64 records per configuration or operation and carry an explicit truncation marker; numerical values and comparison records are never silently truncated. These are retained-record ceilings, not a measured memory requirement or a total process-memory guarantee.

Execution-policy, numerical-result, result-content, and operational run identities remain separate. Scientific identities exclude timestamps, elapsed time, random run IDs, cancellation-token instances, and machine-specific paths. Canonical binary64 v1 writes finite IEEE-754 binary64 bit patterns in little-endian order, normalizes negative zero to positive zero, and rejects NaN and infinities. Strings are UTF-8 with explicit little-endian length prefixes; arrays carry explicit counts; nullable values carry presence markers. Identities use explicit versioned field order and SHA-256, not default JSON property ordering or culture-sensitive formatting.

Cancellation is checked before dependency verification and source admission, during cohort revalidation and input reconstruction, between candidates/configurations/operations, during comparison and aggregation, throughout result identity mapping, and immediately before publication. Observed cancellation propagates according to the existing `OperationCanceledException` convention; no partial result is returned as completed. Lifecycle results distinguish Completed, CompletedWithFailures, and Failed; interrupted/canceled runs do not publish successful completed results.

## Verification boundaries

The 1c regression and source/package checks are recorded in `migration-log.md`. The implementation reuses the accepted T5 APIs and preserves T4 smoothing, T1 FFT, and T2 harmonic compatibility. No TensorSpace source, package version, release tag, or published package is changed; generated package archives, assemblies, caches, and machine-specific evidence remain uncommitted. No persistent serialization contract is claimed by this in-memory milestone.
