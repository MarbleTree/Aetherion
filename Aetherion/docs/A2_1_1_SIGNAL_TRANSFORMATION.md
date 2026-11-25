# Aetherion A2.1.1 — Configurable Signal Transformation

**Status:** Implemented for architectural and source review. No experiment, forecasting behavior, new smoothing algorithm, or A2.1.2 work is included.

## Baselines and dependency identity

- Accepted Aetherion A2.1.0 R1: `e6abc1e32e45dc21c63a5d676bc15a42cb262b15`.
- Accepted TensorSpace T4 source: `2eef2cf3e4fc28171915c58e4dd97f1a4fb03cdb`; accepted production correction: `17dc22a2a97c8c64bc5a726d143693c757f4fe85`.
- Aetherion continues to consume TensorSpace using its existing package-only `TensorSpace.SignalProcessing` package reference and `TensorSpaceLocalPackageFeed` property. No TensorSpace source, version identifiers, package distribution policy, release tag, or published package was changed.
- Resolved package versions: `TensorSpace.SignalProcessing` 1.0.0, transitive `TensorSpace.Core` 1.0.0, and `MathNet.Numerics` 5.0.0. TensorSpace assembly versions are `1.0.0.0`.

The accepted TensorSpace package and assembly SHA-256 values used for the verified restore are:

| Artifact | Version | SHA-256 |
|---|---:|---|
| `TensorSpace.Core.1.0.0.nupkg` | 1.0.0 | `3357513F092B4019825EDD1EE453A09C9E33AB4E03D755461B9F1BC85D961A72` |
| `TensorSpace.Core.dll` | 1.0.0.0 | `AA9CA59200D4314AC90C767F48F7BC474FD1D2E46BA862F6C19153D37C4408C2` |
| `TensorSpace.SignalProcessing.1.0.0.nupkg` | 1.0.0 | `B556723D26718A7DBF87F0110ACD90ECE126D943A1BBCB23E3CCC590613F8365` |
| `TensorSpace.SignalProcessing.dll` | 1.0.0.0 | `38A69380D0809469573BFE4C5ED608CE044775413A54FADED91793E706AA3FAC` |

Version `1.0.0` does not distinguish the accepted T4 package from an older package. Rebuild the feed from the exact sibling TensorSpace checkout and restore with a newly created package cache; never rely on a version-only warm global cache. From the Aetherion repository root:

```powershell
$tensorSpace = (Resolve-Path ..\TensorSpace\TensorSpace).Path
$feed = (Resolve-Path .\TensorSpace\artifacts\packages).Path
dotnet pack (Join-Path $tensorSpace 'src\TensorSpace.Core\TensorSpace.Core.csproj') --configuration Release --output $feed
dotnet pack (Join-Path $tensorSpace 'src\TensorSpace.SignalProcessing\TensorSpace.SignalProcessing.csproj') --configuration Release --output $feed
$packageCache = Join-Path $env:TEMP ('Aetherion-NuGet-' + [Guid]::NewGuid().ToString('N'))
dotnet restore .\Aetherion\Aetherion.slnx --packages $packageCache "-p:TensorSpaceLocalPackageFeed=$feed"
dotnet build .\Aetherion\Aetherion.slnx --configuration Release --no-restore
dotnet test .\Aetherion\Aetherion.slnx --configuration Release --no-build --no-restore
```

The restored `project.assets.json` files resolve the package versions above from this feed. Aetherion Release compilation and focused runtime tests call the accepted `ISignalSmoother`, `IdentitySmoother`, `SimpleMovingAverageSmoother`, `SimpleMovingAverageOptions`, `SmoothingResult`, `SmoothingDiagnostics`, and `SmoothingErrorCodes` APIs. The TensorSpace external-consumer script and scientific sample were inspected; the script was not invoked because local PowerShell script execution is disabled. A separate temporary consumer with only a `TensorSpace.SignalProcessing` package reference restored from the existing local feed using a fresh package cache, compiled with zero warnings/errors, and executed Identity plus SMA-2 known-answer checks. This directly verifies package-only API compatibility without changing the execution policy.

## Ownership and callable surface

- `Aetherion.Analysis.Contracts` owns `SignalTransformationConfiguration`, `SignalTransformationResult`, mapped signal data, and transformation metadata. It owns financial identity/configuration and never reimplements SMA arithmetic.
- `Aetherion.Analysis.TensorSpace.TensorSpaceSignalTransformationAdapter` owns the explicit decimal-to-double boundary, invokes TensorSpace, validates its result contract, and maps numerical outputs back to fitting coordinates/source observations.
- `Aetherion.Application.Research.Historical.SignalTransformationWorkflow` composes the accepted A2.1.0 preparation workflow with the adapter, derives/validates warm-up requirements, applies application cancellation, and exposes the callable `SignalTransformationRequest`/`SignalTransformationWorkflowResult` API.
- TensorSpace owns numerical execution, algorithm diagnostics, residual calculation, and operation-specific estimates/budgets. It receives no financial dates, provenance, admission rules, calendar, or targets.

An application request can omit configuration to select Identity, or specify an immutable configuration:

```csharp
SignalTransformationConfiguration.Identity
SignalTransformationConfiguration.TrailingSimpleMovingAverage(2)
SignalTransformationConfiguration.TrailingSimpleMovingAverage(3)
SignalTransformationConfiguration.TrailingSimpleMovingAverage(5)
```

Any positive SMA window is valid, including SMA-1; unsupported enum values, an Identity window, missing/nonpositive SMA windows, and contradictory explicit warm-up are rejected. The configuration has schema `aetherion.signal-transformation-configuration.v1` version `1.0` and a deterministic identity derived from its schema, method, and effective window. It does not modify A1 fingerprints or create a persistent artifact store.

TensorSpace IDs are `tensorspace.signal.identity` and `tensorspace.signal.smoothing.simple-moving-average.trailing`. Both use implementation version `1.0.0`, options schema `1.0`, and output schema `1.0`. Identity and SMA have distinct Aetherion signal-domain identifiers; the residual signal has a separate endpoint-aligned residual domain. Decimal-to-double conversion is representation only, not smoothing. Transformed values are not actual market prices, group delay does not shift causal results, and no inverse transform or raw-price forecast is implied.

## Preparation, alignment, and results

The workflow retains the complete accepted observation-domain series, original decimal fitting/warm-up values, mappings, source rows/dates, instrument/currency, import/source checksum, availability and admission evidence, calendar/closure/missing-session metadata, quality diagnostics, and unchanged scheduled-session prospective targets. Only eligible numerical observations are passed to TensorSpace; genuine missing sessions remain metadata and no sample is fabricated.

For rolling fitting windows of length `N`, SMA window `w` derives `K=w-1` preceding eligible warm-up observations; Identity derives `K=0`. Explicit warm-up must equal the derived requirement. The adapter concatenates context and fit values chronologically, sets sample interval `1` and unit `observation`, and accepts only TensorSpace's verified endpoint alignment. For TensorSpace output index `j` and reported offset `o`, Aetherion maps `j + o - K` to the fitting-relative coordinate. It verifies count, endpoint indices, schema/algorithm descriptor, causality, group delay, units, series axis, finiteness, and residual count before publishing. Warm-up-only outputs are excluded. With sufficient context, Identity and SMA-2/3/5 each return exactly `N` outputs mapped to the same fitting dates.

Expanding history has no external warm-up. For `N` inputs and SMA window `w`, the output count is `N-w+1`, mapped to original coordinates `w-1..N-1`. The omitted prefix coordinates and source mappings remain explicit in the result. A window larger than the available history fails through TensorSpace's stable error code; no prehistory is fabricated. Prospective targets remain those prepared from the original observations, regardless of transformed-prefix omission.

The immutable result retains original input/provenance, transformed finite doubles, residual finite doubles, local numerical indices, fitting-relative coordinates, source mappings, and transformation metadata. Residuals are copied from TensorSpace under its definition `endpoint input - transformed output`; Aetherion does not recalculate them under decimal arithmetic. Identity residuals are zero. Residuals are retained without classifying them as noise.

## Budgets, failures, and reproducibility

Aetherion validates the combined fitting/warm-up preparation cap (100,000 observations) before numerical execution. This is separate from TensorSpace's operation-specific estimated work and additional-memory bounds. The configured `NumericContext` budget, policies, tolerance, seed, and cancellation are forwarded. Request cancellation and context cancellation are linked at the application boundary and propagate; no partial result is returned. Configuration/preparation, insufficient history or warm-up, invalid numeric input, unsupported sampling, TensorSpace resource/time-budget failures, cancellation, numerical errors, and inconsistent returned metadata remain explicit. Stable TensorSpace error codes are preserved as diagnostic codes; failures never fall back to another method or successful Identity output.

For identical verified input, origin, effective configuration, TensorSpace implementation, and execution policy, numerical samples and coordinate mappings are deterministic. Operational timing is diagnostic only and is not included in the configuration identity. Dependency checksums above pin the actual accepted package artifacts used for this restore.

## Validation and limitations

Focused tests cover configuration/defaults and invalid combinations; Identity and SMA-1/2/3/5/custom windows; synthetic analytical signals and endpoint residuals; rolling/expanding mappings; source and target preservation; causality/eligibility; budgets, errors, cancellation, immutability, and determinism. The full existing regression suite and Release build are run as part of milestone acceptance; this milestone adds no market experiment, forecasting model, spectral orchestration, fitting method, UI, CLI command, profile system, or A2.1.2 work.

The A2.1.0 R1 deferred observations remain intentionally unresolved and are not required for this work: **R1-N1**, isolate individual missing-session rejection conditions in future test maintenance; **R1-N2**, bound exceptional-calendar-closure metadata materialization when extending that public contract. Retrospective admission limitations and the full-import revision-metadata boundary documented by A2.1.0 R1 remain in force.