# A2.1.2 — Experimental Artifact Specification

**Status:** Proposed versioned persistence design. A2.1.2.1c R1 is architecturally accepted; A2.1.2.1d synthetic integration/validation is complete pending review. No storage, artifact serialization, or persistent artifact schema is implemented. Proposed artifact schemas below do not alter A1 persisted schemas or fingerprints.

## Artifact family

Use one immutable descriptive-experiment bundle. Suggested schema IDs (version 1):

| Artifact | Schema identifier | Contents |
|---|---|---|
| `specification.json` | `aetherion.a2.descriptive-experiment-specification` | Canonical semantic study design, verified import reference, fixed E01–E04 configurations, origins/cohort policy, metric versions and effective execution policy. |
| `dependency-verification.json` | `aetherion.a2.dependency-verification-evidence` | Source commit, package/assembly identities and actual hashes, restore/build evidence, runner-loaded assembly evidence and runtime/platform metadata. Separate from numerical results. |
| `cohort.json` | `aetherion.a2.descriptive-cohort` | Ordered candidate origins, preflight outcomes, eligible/excluded membership and stable exclusion reasons; canonical cohort identity. |
| `origin-results.json` | `aetherion.a2.descriptive-origin-results` | Per-origin/configuration terminal status, input references, effective signal/residual identities, mapped numerical signal/residual outputs and deterministic diagnostics. |
| `metrics.json` | `aetherion.a2.descriptive-metrics` | Per-origin full and matched metric rows, paired differences, denominators, explicit undefined statuses, per-configuration coverage and cross-origin descriptive summaries. |
| `comparisons.json` | `aetherion.a2.descriptive-comparisons` | Pairwise and complete four-way comparisons, matched coordinate/cohort digests and support counts; no composite ranking. |
| `manifest.json` | `aetherion.a2.descriptive-run-manifest` | Schema inventory, identities, lifecycle state, references, checksum map, publication metadata and limitations. |
| optional CSV files | `aetherion.a2.descriptive-export` | Deterministic tabular views of already validated JSON content; not authoritative and not a substitute for source/domain IDs. |

Detailed arrays and deterministic diagnostics may be embedded in the origin result; a separate diagnostics artifact is optional only if it avoids duplication without weakening validation. Raw financial input is not copied: preserve the verified A1.7.1 import ID, import fingerprint, source SHA-256 and data-store reference. Readers require the referenced import and fail closed if it is missing, corrupt or does not match. Numerical exports preserve source/date, original fitting coordinate, local numerical index, units, signal family/effective identity and residual identity. Never export only anonymous array positions.

## Immutable experiment specification

The accepted 1b specification schema v1 retains its original meaning and fixed identity vectors; it did not include a direction-classification policy. The 1c runner constructs and validates schema v2, which adds the immutable versioned direction policy and its effective tolerances to canonical identity. Schema v1 is not reinterpreted, and automatic v1 deserialization or upgrade is not implemented. Proposed persisted schema: `aetherion.a2.descriptive-experiment-specification.v2`, with explicit schema version. Required validated fields:

- Experiment family/version, research question `Q1`, purpose `descriptive`, stage scope and declared non-claims.
- Verified import reference: import schema/id, research/content fingerprint, source checksum, source/dataset/version, instrument, currency, declared price basis/adjustment policy and provider adjustment description/limitations.
- Admission mode; strict cutoff policy or explicit retrospective mode; availability evidence declaration; calendar ID/version and canonical exceptional-closure configuration identity; observation-domain and missing-session policy.
- Candidate origin schedule/range/stride, common-cohort policy/version, stable reason taxonomy, rolling eligible-observation window 126, exact transformation order and config identities (Identity, SMA-2, SMA-3, SMA-5), exact derived warm-up requirements `0,1,2,4`, and output alignment convention.
- Ordered metric IDs/versions, formula versions, output domain/unit rules, absolute/relative directional comparison tolerances and aggregation policy.
- TensorSpace algorithm descriptors/options schema/output schema and verified dependency implementation identity; Aetherion adapter/metric implementation identities.
- Effective NumericContext semantic fields and separate execution limits/policy identity; exact input conversion and runtime compatibility declaration.
- Artifact schema versions, required deterministic outputs and output resource limits. Optional presentation/export choices that do not alter numerical/semantic content are run metadata, not experiment identity.

Reject unknown fields/schema versions, noncanonical or duplicate configuration properties, unsupported methods/metrics, mismatched source/calendar/instrument/price basis, nonpositive/out-of-bound windows, inconsistent warm-up, nonpositive 126 fit, incomplete candidate/cohort policy, invalid tolerances/budgets, unsupported numerical policy, and any request that includes forecasting, spectral processing, curve fitting, synthetic substitution for market input, or unapproved transformations. No default can silently replace invalid input.

For the implemented T5 compatibility contract, missing-value policy identifiers map only to TensorSpace `RejectMissing` or `AllowMissing`, and infinite-value policy identifiers map only to `RejectInfinity` or `AllowInfinity`. Nullable Aetherion seed maps exactly to nullable Int32. Absolute tolerance must be finite and nonnegative; relative tolerance must be finite and positive. Positive work units map 1:1 to `NumericBudget.MaxIterations` and must fit Int32. Aetherion memory bytes map by flooring to whole binary MiB (`1,048,576` bytes); at least one MiB must remain and the converted value must fit Int32. The resulting effective byte ceiling is no greater than the declared limit; conversion never rounds upward. Positive whole milliseconds map to `TimeSpan` ticks exactly and must fit `TimeSpan.MaxValue`. These are per-operation TensorSpace budgets, not a future experiment-wide cumulative execution budget. Preflight validates these values but performs no numerical operation.

## Canonical encoding and identity layers

Canonical JSON is UTF-8 without BOM, compact, invariant-culture, fixed top-level/nested property order, explicit nulls, normalized finite numeric representation, ISO dates, UTC timestamps, sorted set-valued closures/identities and declared order for configurations/metrics/origins/coordinates. Reject duplicate JSON keys and unknown fields. Hash exact canonical bytes with SHA-256. Keep a fixed canonical test vector before implementation. Canonical serialization rules are A2-owned and do not alter A0/A1 fingerprints.

Keep identities separate:

1. **Source/dataset identity:** accepted import fingerprint and source checksum, plus source/dataset/instrument metadata. Preserve independently; never fold source row count into transformation-domain identity.
2. **Effective signal/residual identity:** reuse A2.1.1 `EffectiveSignalIdentity` schema/version and stable domain family; cross-check its configuration identity, algorithm descriptor/options and residual origin in the result. Identity, SMA-1 and other SMA windows remain distinct. A residual identity includes its originating transform. This addresses R1-N3 without changing production contracts in this milestone.
3. **Experiment semantic identity:** hash the canonical validated specification. Includes protocol/data content identity, origin/cohort policy, 126 window, transformation/metric configuration, dependency implementation identity, effective numerical semantic settings and declared execution policy. Excludes operational paths, display names, run IDs and timestamps.
4. **Cohort identity:** hash deterministic ordered candidate/preflight membership and reason codes under the cohort schema; execution status is separate.
5. **Numerical result identity:** hash numerical input/output/residual values in canonical binary64 representation with ordered original coordinates/source-date mapping, effective signal/residual IDs, algorithm/package assembly identities, runtime/architecture identity and numerical semantic context. It excludes execution budgets and elapsed times; a different successful execution limit with identical numeric result can retain the same numerical-result identity.
6. **Execution-policy identity:** hash work, memory and wall-clock ceilings and other limits that can turn an operation into a failure/incomplete attempt. These settings are recorded in the experiment specification because they affect reproducibility/coverage, but are not claimed to alter successful values. Wall-clock behavior is not deterministic.
7. **Result-content identity:** hash all canonical deterministic result content, including per-origin statuses/failures, metric statuses/values/denominators, cohort and diagnostics; excludes run IDs, paths, timestamps, elapsed timing and host-specific log text. The bundle manifest carries SHA-256 for each content file; its checksum list is not self-hashed.
8. **Run identity:** unique operational execution ID and start/end UTC times. Excluded from experiment, cohort and numerical-result identities.

## Effective numerical execution context (A2.1.1 R1 N1 disposition)

Capture the complete effective TensorSpace `NumericContext` used by each numeric operation, not the `CancellationToken` object:

| Field | Classification and identity treatment |
|---|---|
| `Seed` (including explicit null) | Numerical semantic context; include in numerical-context and experiment identities, even when current deterministic smoother does not consume it, so no effective setting is silently lost. Record algorithm-specific seed relevance. |
| `AbsoluteTolerance`, `RelativeTolerance` | Numerical semantic context; exact normalized finite values in specification/context identity. Record whether each selected algorithm actually consults them. |
| `MissingValuePolicy`, `InfiniteValuePolicy` | Numerical semantic/admission context; include in experiment identity and result provenance. Invalid/nonfinite inputs still fail under the selected algorithm contract. |
| Algorithm-specific options, including SMA window and TensorSpace algorithm/options/output schema | Numerical semantics; include in transformation/config identity, experiment identity and per-result metadata. |
| `NumericBudget.MaxIterations`, `MaxMemoryMegabytes`, optional `MaxWallClockTime` | Execution policy identity and experiment specification; record exact units/nullable value. These can cause resource/time-budget failure or prevent completion. Do not claim deterministic wall-clock execution. |
| `CancellationToken` | Never serialize/token-hash. Record only terminal cancellation status and safe deterministic diagnostic code; run cancellation time is operational metadata. |
| Elapsed time, start/end time, run ID, process ID, paths/logs | Operational run metadata only; never numerical identity. |

A numerical failure or budget/time failure is a status-bearing attempt with no numerical output for the failed transformation. Preserve stable TensorSpace error codes, estimates, effective budgets and diagnostics. Do not substitute Identity, reduce windows, drop the row or publish a partial result as successful.

## Dependency identity and experiment-runner verification

Use the accepted package-only TensorSpace T5 verification procedure in [`A2_1_1_SIGNAL_TRANSFORMATION.md`](A2_1_1_SIGNAL_TRANSFORMATION.md) and [`scripts/Verify-TensorSpaceT5.ps1`](../../scripts/Verify-TensorSpaceT5.ps1), without changing package distribution. Record accepted TensorSpace source commit and its separately verified clean-tree state; actual per-run package IDs/versions and archive SHA-256; resolved asset identities/hashes; package-derived and actually loaded assembly full identities/hashes/locations; algorithm identifiers/implementation/options/output schema versions; and .NET runtime/framework, OS and process architecture. The 1c Application provider validates the consumer's restore assets, package cache and matching local-feed archives, then hashes the actual loaded assembly files and compares them to the package-derived assemblies. The currently approved package/archive and assembly hashes remain fail-closed runtime requirements; same-run feed/cache correspondence proves provenance but does not approve newly rebuilt bytes. A different archive may be produced from identical source and need not be byte-identical to a historical package, but it requires explicit verification and approval before updating the approved runtime baseline. Package version alone is insufficient. Per-build package/archive and assembly hashes are evidence, not scientific specification identity fields.

For a future experiment runner, verify the assemblies **actually loaded in that process**, not just a test output folder: resolve the loaded TensorSpace `Assembly` references and their exact locations, hash those files, compare identities/hashes to the isolated restore's resolved package assemblies and the intended feed artifacts, and fail before first origin if any source/package/assembly mismatch exists. Store this evidence as a separate dependency-verification artifact, with procedure version, command/result, evidence time and accepted source SHA. This closes A2.1.1 R1-N2/N4 at the design boundary; executing the script in an appropriate environment remains a validation prerequisite for implementation acceptance.

Dependency evidence establishes binary correspondence, not scientific correctness or historical market-data authenticity. It is not folded into result metrics; the verified implementation identity is referenced from experiment and result identities.

## Publication, failures and validation

Proposed lifecycle: `planned -> running -> completed | completed_with_failures | failed | canceled | incomplete`. `completed_with_failures` means all planned attempts reached terminal states and failures are fully retained; `incomplete` means the planned work set was not fully terminal (for example cancellation/runner interruption); `failed` means specification/dependency/integrity validation prevented a valid run. No incomplete/canceled run is advertised as completed.

Build in a unique staging location on the same target filesystem; serialize bounded canonical artifacts, calculate checksums, parse and validate schemas, recompute semantic identities, verify cohort/result/metric/domain mappings, then publish the immutable bundle as one complete unit (final manifest/commit marker last; destination collision is a failure, never overwrite). Cancellation before publication yields `canceled`, best-effort stage cleanup and no successful bundle; preserve a small operational failure record only if separately specified. Crash-left staging folders are not listed as completed runs. The eventual store must document platform rename/atomicity limits and avoid claiming database transactions or cross-process locking unless implemented and tested.

Readers enforce maximum artifact/input sizes and counts; schema and canonical forms; every listed checksum; referenced import integrity/replay; source/calendar/config identity; actual dependency evidence; all candidate/preflight/attempt counts; exact output/coordinate/source-date alignment; effective signal and residual identity consistency against configuration metadata; finite samples; metric-specific denominator/undefined rules; and report summaries rebuilt from per-origin authoritative rows. Checksums prove correspondence, not authenticity. Invalid or unsupported versions fail closed. No A2 persistent store is built in this milestone.

## Relationship to A1 artifact infrastructure

Reuse A1/A1.7.2 **design patterns** where suitable: explicit schema identifiers/versions, canonical JSON, SHA-256, immutable specifications, manifest checksum inventories, terminal lifecycle states, per-origin ledgers, null-plus-status undefined values, source-import references, bounded reads, semantic read validation and deterministic ordering. A1.7.2's source import verification remains reusable through its existing verified import reference.

Do **not** extend or reinterpret `aetherion.a1.*` schemas, its fingerprints, A1 serializers, A1 forecast/evaluation ledgers, A1.4 metric logic or A1 result artifacts for descriptive A2. A2 needs its own additive schemas, identity scope, numerical output and cohort semantic validator. Reuse an existing generic JSON integrity/hash primitive only after confirming its abstraction does not bake in A1 fields or behavior; otherwise implement a small A2 adapter later. No raw-data duplicate, new store or artifact is created now.

## A2.1.2.1c R1 execution evidence and aggregate contract

The R1 in-memory aggregate contract uses accepted TensorSpace T5 descriptive statistics for equal-origin scalar mean/minimum/maximum. Configuration values contribute only when that configuration's overall execution status is `Succeeded`; completed metric operations from a subsequently failed configuration remain inspectable but are omitted from complete-configuration aggregates. Expected-origin denominators are not reduced by failures or undefined metrics. Preflight-excluded, eligible-not-attempted, attempted-failed, successful-defined, successful-undefined, and successful-unavailable counts are separate and reconcile to the expected population. There is no partial-operation aggregate population.

Execution-policy, numerical-result, result-content, and operational run identities are separate domains. R1 adds aggregate values/status/context/diagnostics and aggregation failure outcomes to the appropriate numerical/content identities, and adds explicit dependency provenance plus accepted package/assembly hash evidence. It does not silently reinterpret accepted specification identity schemas v1/v2. Initial execution identity schemas were not accepted; R1's canonical field additions are therefore recorded as pre-acceptance corrections with fixed independently calculated known-answer vectors. Canonical binary64 is finite IEEE-754 binary64, little-endian, negative zero normalized to positive zero; collections and nullable fields carry explicit boundaries. Machine-specific paths, elapsed time, random run IDs and timestamps remain excluded. Runtime/framework and architecture participate in numerical-result identity.

Dependency evidence distinguishes the approved TensorSpace source implementation, inherited accepted build-time source/clean-worktree evidence, runtime package verification, and runtime loaded-assembly verification. Runtime does not claim to observe a source checkout. Package-derived assemblies are hashed from DLL entries inside the verified `.nupkg`; actual loaded assemblies are separately hashed and compared. The pinned accepted T5 package and assembly SHA-256 values are in `A2_1_1_SIGNAL_TRANSFORMATION.md`; any rebuilt binary requires explicit verification and approval even if its source commit is unchanged.

The execution retention ceilings bound specified retained values, coordinate/diagnostic references, result records and summaries with checked arithmetic; they do not guarantee total process memory and do not account for every temporary allocation. Scientific values, support mappings, and comparison records are not silently truncated; bounded diagnostic summaries expose deterministic truncation. No persistent serialization or artifact schema is implemented by these decisions.

A2.1.2.1d adds only deterministic synthetic validation evidence and validation-only generators/oracles. The generated full study and populated identity JSON are temporary files, not instances of the proposed artifact family and not persistent A2 result artifacts. Compact fixture fingerprints, scientific observations, identity vectors, and resource measurements are documented in the A2.1.2.1d evidence package; CSV/Markdown outputs remain nonauthoritative.
