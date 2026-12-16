# Aetherion A2.1.1 — Configurable Signal Transformation

**Status:** A2.1.1 R1 accepted at `6cabab044c8869839e672472f46ee6f7a64ebf12`; findings F1–F3 are resolved. This milestone includes no experiment, forecasting behavior, or new smoothing algorithm. A2.1.2.0 and its later additive 1a/1b/1c work packages preserve the accepted A2.1.1 transformation contracts.

## Baselines and dependency identity

- Accepted Aetherion A2.1.0 R1: `e6abc1e32e45dc21c63a5d676bc15a42cb262b15`.
- Accepted TensorSpace T4 source: `2eef2cf3e4fc28171915c58e4dd97f1a4fb03cdb`; accepted production correction: `17dc22a2a97c8c64bc5a726d143693c757f4fe85`.
- Aetherion continues to consume TensorSpace using its existing package-only `TensorSpace.SignalProcessing` package reference and `TensorSpaceLocalPackageFeed` property. No TensorSpace source, version identifiers, package distribution policy, release tag, or published package was changed.
- Resolved package versions: `TensorSpace.SignalProcessing` 1.0.0, transitive `TensorSpace.Core` 1.0.0, and `MathNet.Numerics` 5.0.0. TensorSpace assembly versions are `1.0.0.0`.

The following are historical SHA-256 values from the original A2.1.1 dependency validation (not a promise that a future independent pack will produce byte-identical `.nupkg` archives):

| Artifact | Version | SHA-256 |
|---|---:|---|
| `TensorSpace.Core.1.0.0.nupkg` | 1.0.0 | `3357513F092B4019825EDD1EE453A09C9E33AB4E03D755461B9F1BC85D961A72` |
| `TensorSpace.Core.dll` | 1.0.0.0 | `AA9CA59200D4314AC90C767F48F7BC474FD1D2E46BA862F6C19153D37C4408C2` |
| `TensorSpace.SignalProcessing.1.0.0.nupkg` | 1.0.0 | `B556723D26718A7DBF87F0110ACD90ECE126D943A1BBCB23E3CCC590613F8365` |
| `TensorSpace.SignalProcessing.dll` | 1.0.0.0 | `38A69380D0809469573BFE4C5ED608CE044775413A54FADED91793E706AA3FAC` |

Each R1 verification records the actual source commit, package archive hashes, resolved package hashes, assembly identities and assembly hashes for that build in the verifier's evidence JSON. A rebuilt archive is compared to the package artifact produced in the same verification run, not to the historical archive hash above. The package and assembly identities remain version 1.0.0/1.0.0.0.

Version `1.0.0` does not distinguish the accepted T4 package from an older package. Rebuild the feed from the exact sibling TensorSpace checkout and restore with a newly created package cache; never rely on a version-only warm global cache. From the Aetherion repository root:

> Historical T4 procedure only. These solution-wide restore/build/test and package-build commands are not valid for the FD5.3 branch. FD5.3-R0 requires isolated T5/T2.6 graphs and forbids rebuilding or substituting the accepted T5 archives; use the current recovery workflow and [R0 report](FD5_3_STAGE_A_RECOVERY.md) instead.

```powershell
$tensorSpace = (Resolve-Path ..\TensorSpace\TensorSpace).Path
$feed = (Resolve-Path .\TensorSpace\artifacts\packages).Path
dotnet pack (Join-Path $tensorSpace 'src\TensorSpace.Core\TensorSpace.Core.csproj') --configuration Release --output $feed
dotnet pack (Join-Path $tensorSpace 'src\TensorSpace.SignalProcessing\TensorSpace.SignalProcessing.csproj') --configuration Release --output $feed
$packageCache = Join-Path $env:TEMP ('Aetherion-NuGet-' + [Guid]::NewGuid().ToString('N'))
dotnet restore .\Aetherion\Aetherion.slnx --packages $packageCache "-p:TensorSpaceLocalPackageFeed=$feed"
dotnet build .\Aetherion\Aetherion.slnx --configuration Release --no-restore "-p:RestorePackagesPath=$packageCache"
dotnet test .\Aetherion\Aetherion.slnx --configuration Release --no-build --no-restore "-p:RestorePackagesPath=$packageCache"
```

The restored `project.assets.json` files resolve the package versions above from this feed. Aetherion Release compilation and focused runtime tests call the accepted `ISignalSmoother`, `IdentitySmoother`, `SimpleMovingAverageSmoother`, `SimpleMovingAverageOptions`, `SmoothingResult`, `SmoothingDiagnostics`, and `SmoothingErrorCodes` APIs. The TensorSpace external-consumer script and scientific sample were inspected; the script was not invoked because local PowerShell script execution is disabled. A separate temporary consumer with only a `TensorSpace.SignalProcessing` package reference restored from the existing local feed using a fresh package cache, compiled with zero warnings/errors, and executed Identity plus SMA-2 known-answer checks. This directly verifies package-only API compatibility without changing the execution policy.

### Repeatable source-to-assembly verification (R1)

[`scripts/Verify-TensorSpaceT4.ps1`](../../scripts/Verify-TensorSpaceT4.ps1) fails closed unless the sibling TensorSpace checkout is exactly the accepted source commit and has a clean working tree. It packs Core and SignalProcessing into the existing local feed, hashes the resulting packages, restores Aetherion into a unique isolated NuGet cache, builds Release, compares `project.assets.json` resolved identities and cached package hashes with the feed artifacts, and compares the TensorSpace assemblies in the Aetherion test consumer output with the assemblies extracted from those resolved packages. It records source/package/assembly identities and actual hashes in a temporary JSON evidence file and runs focused adapter/workflow integration tests. It does not publish packages or add generated binaries to source control. The script retains its isolated package cache and evidence JSON for inspection.

To run it when the machine permits PowerShell scripts:

```powershell
.\scripts\Verify-TensorSpaceT4.ps1
```

> Historical T4 procedure only; do not use this workaround for FD5.3-R0. It predates the accepted T5 archive-only policy and the separate T5/T2.6 dependency graphs.

If execution policy prohibits `.ps1` execution, do not bypass the policy. Paste/run these equivalent commands interactively from the Aetherion repository root; the checks throw on any mismatch and leave the unique cache/evidence available for inspection:

```powershell
$ts = (Resolve-Path ..\TensorSpace\TensorSpace).Path
$expected = '2eef2cf3e4fc28171915c58e4dd97f1a4fb03cdb'
if ((git -C $ts rev-parse HEAD).Trim() -ne $expected) { throw 'TensorSpace source commit mismatch.' }
if (@(git -C $ts status --porcelain).Count -ne 0) { throw 'TensorSpace working tree is not clean.' }
$feed = (Resolve-Path .\TensorSpace\artifacts\packages).Path
dotnet pack (Join-Path $ts 'src\TensorSpace.Core\TensorSpace.Core.csproj') --configuration Release --output $feed
if ($LASTEXITCODE -ne 0) { throw 'TensorSpace.Core pack failed.' }
dotnet pack (Join-Path $ts 'src\TensorSpace.SignalProcessing\TensorSpace.SignalProcessing.csproj') --configuration Release --output $feed
if ($LASTEXITCODE -ne 0) { throw 'TensorSpace.SignalProcessing pack failed.' }
$cache = Join-Path $env:TEMP ('Aetherion-T4-' + [Guid]::NewGuid().ToString('N'))
dotnet restore .\Aetherion\Aetherion.slnx --force --packages $cache "-p:TensorSpaceLocalPackageFeed=$feed" "-p:RestorePackagesPath=$cache"
if ($LASTEXITCODE -ne 0) { throw 'Isolated restore failed.' }
dotnet build .\Aetherion\Aetherion.slnx --configuration Release --no-restore "-p:RestorePackagesPath=$cache"
if ($LASTEXITCODE -ne 0) { throw 'Release build failed.' }
$assets = Get-Content .\Aetherion\src\Aetherion.Analysis\obj\project.assets.json -Raw | ConvertFrom-Json
foreach ($id in @('TensorSpace.Core', 'TensorSpace.SignalProcessing')) {
	$resolved = $assets.libraries.PSObject.Properties | Where-Object { $_.Name -eq ($id + '/1.0.0') }
	if ($null -eq $resolved -or $resolved.Value.type -ne 'package') { throw "Unexpected resolved package: $id" }
	$dir = Join-Path $cache $resolved.Value.path.Replace('/', '\')
	$feedPackage = Join-Path $feed ($id + '.1.0.0.nupkg')
	$cachedPackage = Join-Path $dir ($id + '.1.0.0.nupkg')
	if ((Get-FileHash $feedPackage -Algorithm SHA256).Hash -ne (Get-FileHash $cachedPackage -Algorithm SHA256).Hash) { throw "Resolved package hash mismatch: $id" }
	$packageDll = Join-Path (Join-Path $dir 'lib\net10.0') ($id + '.dll')
	$usedDll = Join-Path '.\Aetherion\tests\Aetherion.UnitTests\bin\Release\net10.0' ($id + '.dll')
	if ((Get-FileHash $packageDll -Algorithm SHA256).Hash -ne (Get-FileHash $usedDll -Algorithm SHA256).Hash) { throw "Resolved assembly hash mismatch: $id" }
	Write-Output "$id package SHA256 $((Get-FileHash $feedPackage -Algorithm SHA256).Hash)"
	Write-Output "$id assembly $([Reflection.AssemblyName]::GetAssemblyName((Resolve-Path $usedDll).Path).FullName) SHA256 $((Get-FileHash $usedDll -Algorithm SHA256).Hash)"
}
dotnet test .\Aetherion\tests\Aetherion.UnitTests\Aetherion.UnitTests.csproj --configuration Release --no-build --no-restore --filter 'FullyQualifiedName~TensorSpaceSignalTransformationAdapterTests'
if ($LASTEXITCODE -ne 0) { throw 'Focused TensorSpace API tests failed.' }
dotnet test .\Aetherion\tests\Aetherion.IntegrationTests\Aetherion.IntegrationTests.csproj --configuration Release --no-build --no-restore --filter 'FullyQualifiedName~TransformationWorkflow'
if ($LASTEXITCODE -ne 0) { throw 'Focused transformation workflow tests failed.' }
```

Record `Get-FileHash` for both feed packages and consumer DLLs with the source commit and run date in the migration log/evidence. Compare the cached package archive to the exact feed archive produced during that run; do not require a separate rebuild's `.nupkg` hash to equal a historical archive. The current R1 run's actual hash results are in the migration log.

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

The stable Aetherion signal-domain family identifiers remain distinct for Identity and trailing SMA; window sizes share the SMA family. Each `TransformedObservationSeries` also exposes immutable `EffectiveSignalIdentity` (schema `aetherion.effective-signal-identity.v1`, version `1.0`), derived from that family and the versioned transformation configuration identity. Thus Identity, SMA-1, SMA-2, SMA-3, SMA-5 and other SMA windows have distinct effective identities even when values coincide. The identity excludes source/dataset, observation count, timestamps, paths, duration and other operational data; source and dataset provenance remain separately available through `OriginalSeries`. The separate residual family has its own effective identity incorporating the originating transform configuration and transformed-signal identity, so SMA-2 residuals are not interchangeable with SMA-5 residuals. Future forecast/evaluation contracts can compare the signal's effective identity alongside unit and coordinate mapping when checking target-domain compatibility; this milestone adds no such compatibility orchestration. Decimal-to-double conversion is representation only, not smoothing. Transformed values are not actual market prices, group delay does not shift causal results, and no inverse transform or raw-price forecast is implied.

## Preparation, alignment, and results

The workflow retains the complete accepted observation-domain series, original decimal fitting/warm-up values, mappings, source rows/dates, instrument/currency, import/source checksum, availability and admission evidence, calendar/closure/missing-session metadata, quality diagnostics, and unchanged scheduled-session prospective targets. Only eligible numerical observations are passed to TensorSpace; genuine missing sessions remain metadata and no sample is fabricated.

For rolling fitting windows of length `N`, SMA window `w` derives `K=w-1` preceding eligible warm-up observations; Identity derives `K=0`. Explicit warm-up must equal the derived requirement. The adapter concatenates context and fit values chronologically, sets sample interval `1` and unit `observation`, and accepts only TensorSpace's verified endpoint alignment. For TensorSpace output index `j` and reported offset `o`, Aetherion maps `j + o - K` to the fitting-relative coordinate. It verifies count, endpoint indices, schema/algorithm descriptor, causality, group delay, units, series axis, finiteness, and residual count before publishing. Warm-up-only outputs are excluded. With sufficient context, Identity and SMA-2/3/5 each return exactly `N` outputs mapped to the same fitting dates.

Expanding history has no external warm-up. For `N` inputs and SMA window `w`, the output count is `N-w+1`, mapped to original coordinates `w-1..N-1`. The omitted prefix coordinates and source mappings remain explicit in the result. A window larger than the available history fails through TensorSpace's stable error code; no prehistory is fabricated. Prospective targets remain those prepared from the original observations, regardless of transformed-prefix omission.

The immutable result retains original input/provenance, transformed finite doubles, residual finite doubles, local numerical indices, fitting-relative coordinates, source mappings, and transformation metadata. Residuals are copied from TensorSpace under its definition `endpoint input - transformed output`; Aetherion does not recalculate them under decimal arithmetic. Identity residuals are zero. Residuals are retained without classifying them as noise.

## Budgets, failures, and reproducibility

Aetherion validates the combined fitting/warm-up preparation cap (100,000 observations) before numerical execution. This is separate from TensorSpace's operation-specific estimated work and additional-memory bounds. The configured `NumericContext` budget, policies, tolerance, seed, and cancellation are forwarded. The application and numeric-context cancellation tokens are combined before preparation or numerical conversion when both are cancellable; the resulting effective token is checked through conversion, execution, result validation, mapping, construction and immediately before successful adapter/workflow publication. Cancellation observed at any checkpoint propagates as `OperationCanceledException`, and no partial result is returned. Configuration/preparation, insufficient history or warm-up, invalid numeric input, unsupported sampling, TensorSpace resource/time-budget failures, cancellation, numerical errors, and inconsistent returned metadata remain explicit. Stable TensorSpace error codes are preserved as diagnostic codes; failures never fall back to another method or successful Identity output.

For identical verified input, origin, effective configuration, TensorSpace implementation, and execution policy, numerical samples and coordinate mappings are deterministic. Operational timing is diagnostic only and is not included in the configuration identity. Dependency checksums above pin the actual accepted package artifacts used for this restore.

## Validation and limitations

Focused tests cover configuration/defaults and invalid combinations; Identity and SMA-1/2/3/5/custom windows; effective signal/residual identities; synthetic analytical signals and endpoint residuals; rolling/expanding mappings; source and target preservation; causality/eligibility; budgets, errors, application/context/linked-token cancellation, output-processing and final-publication cancellation, immutability, and determinism. The full existing regression suite and Release build are run as part of milestone acceptance; this milestone adds no market experiment, forecasting model, spectral orchestration, fitting method, UI, CLI command, profile system, or A2.1.2 work.

**N1 (non-blocking):** Transformation metadata retains the algorithm descriptor, effective options, configuration and effective signal identities, and numerical work/memory budgets/estimates, but does not retain every effective `NumericContext` setting (for example all tolerance and value-policy settings). Complete execution-context identity may be defined with the A2.1.2 experimental artifact design; no comprehensive execution-context serialization is introduced here.

**R1 dispositions:** F1 cancellation is linked before preparation/conversion and checked at all transformation stages and immediately before successful publication; deterministic checkpoint tests cover request/context tokens, distinct linked tokens, output mapping, and publication. F2 effective signal and residual identities are immutable, versioned, configuration-derived and independent of source/operational data, with stable family IDs retained. F3 the source-to-package-to-assembly verifier and policy-respecting manual alternative are documented; actual hashes for this verification are recorded in `migration-log.md`. N1 is documented and deferred.

The A2.1.0 R1 deferred observations remain intentionally unresolved and are not required for this work: **R1-N1**, isolate individual missing-session rejection conditions in future test maintenance; **R1-N2**, bound exceptional-calendar-closure metadata materialization when extending that public contract. Retrospective admission limitations and the full-import revision-metadata boundary documented by A2.1.0 R1 remain in force.

## Accepted TensorSpace T5 package verification (A2.1.2.1a)

The preceding T4 section, identities, and hashes are preserved as historical A2.1.1 evidence and remain unchanged. A2.1.2.1a updates only the exact-source verification baseline to accepted TensorSpace T5 closure `499e2dff34637386bdea82663d0871fe08fe6392`. Aetherion continues to consume TensorSpace through the same package-only path (`TensorSpace.SignalProcessing` with transitive `TensorSpace.Core` and `MathNet.Numerics`). No package IDs or versions changed: package identities remain `1.0.0` and assembly identities remain `1.0.0.0`. Version alone does not distinguish T4 from T5.

[`scripts/Verify-TensorSpaceT5.ps1`](../../scripts/Verify-TensorSpaceT5.ps1) is now read-only. It records the accepted source revision `499e2dff34637386bdea82663d0871fe08fe6392` from the dependency-gate pin, then requires the original T5 archives in `Aetherion/TensorSpace.T5/artifacts/packages` with their approved archive SHA-256 values. It does not require a separate TensorSpace checkout, and refuses to pack, rebuild, or substitute missing packages. After the archive check, it restores only the production Unit and Integration test graphs using `NuGet.T5.config` and an isolated cache, verifies package/asset/consumer assembly identities and hashes, and runs focused production tests. The FD5.3 T2.6 graph uses a separate config, feed, cache, and test process.

The current T5 input feed is `Aetherion/TensorSpace.T5/artifacts/packages`; `Aetherion/TensorSpace/artifacts/packages` is reserved for the FD5.3 T2.6 packages. These feeds contain package IDs and versions with identical names but different accepted binaries, so they must not be shared. Historical T4/T5 validation commands above describe their original runs and do not authorize package rebuilding during FD5.3-R0 recovery.

R1 verification on the accepted source commit `499e2dff34637386bdea82663d0871fe08fe6392` found a clean TensorSpace worktree and matched each feed package SHA-256 to its isolated-cache package. The package-derived assemblies matched the Core and SignalProcessing assemblies in both Aetherion Unit and Integration consumer outputs by full assembly identity and SHA-256:

| Artifact | Identity | Verified SHA-256 |
|---|---|---|
| `TensorSpace.Core.1.0.0.nupkg` | `TensorSpace.Core/1.0.0` | `B6EC08F72388552A85AE23BC85AE2C05E2F86142417FF421AE5927D5760FE74F` |
| `TensorSpace.SignalProcessing.1.0.0.nupkg` | `TensorSpace.SignalProcessing/1.0.0` | `A486D219C990BE2A7FD2B562DC003B6AC326CE5608558B1782ABC059F739E642` |
| `TensorSpace.Core.dll` | `TensorSpace.Core, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null` | `D8AAC149904E9634299D1E8A69F982FC65C13F3989CEBEF225CAA506F0620525` |
| `TensorSpace.SignalProcessing.dll` | `TensorSpace.SignalProcessing, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null` | `3923A46537755C9D260E3B6BE28D357B697F9F76A719A88891A74B2469E9C3D7` |

These hashes were observed in the original T5 verification. The subsequent accepted A2.1.2.2A record designated the archive and assembly hashes in this table as the approved T5 binary baseline. FD5.3-R0 requires exact matches to those approved hashes and does not authorize repacking or adopting different bytes. The latest dependency-evidence JSON path and validation commands are recorded in the A2.1.2.1c migration entry; the 1b R1 evidence remains historical.

### R1 dependency-evidence semantics

The accepted source implementation identity and its clean-worktree verification are build-time facts from the accepted T5 verifier, not observations made by the runtime evidence provider. Aetherion execution evidence carries provenance `aetherion.tensorspace.accepted-build-baseline.inherited.v1` and the accepted build-time clean-source result; runtime consumers do not need a Git checkout. Runtime checks are separately fail-closed for `project.assets.json`, restore SHA-512 provenance, matching local-feed and resolved package archives, and the actual loaded TensorSpace assemblies. The provider hashes the Core and SignalProcessing DLL entries directly inside the matching verified `.nupkg` archives and compares these identities/hashes with the loaded assembly locations and bytes; it does not trust an extracted package-cache DLL as proof of archive contents.

The values above are the currently approved T5 package-archive and package-derived/loaded-assembly SHA-256 identities. The five evidence stages are distinct: accepted source commit; build-time clean-source evidence; approved package archive identity; assembly identity/hash extracted from that archive; and the runtime-loaded assembly identity/hash. The verifier establishes same-run feed/cache/package-derived/consumer correspondence, while the runtime provider independently fails closed against the approved package and assembly hashes. A verifier run that produces different archive bytes is evidence of a newly built package, not approval to use it; any package or assembly rebuilt from the same source commit requires explicit verification and approval before updating the approved runtime baseline. Source commit equality and package version alone do not approve different binaries. Independently generated archives need not be byte-identical, but the currently approved hashes are not relaxed or dynamically admitted. The R1 verifier rerun, actual fresh restore/feed evidence, Aetherion experiment-consumer results, and execution identity vectors are recorded in `migration-log.md`; the earlier T4 and 1b/1c evidence remains historical and is not overwritten.

Run this verifier only when local policy allows PowerShell script execution:

```powershell
.\scripts\Verify-TensorSpaceT5.ps1
```

If script execution is blocked, do not bypass policy and do not pack either package. Restore script execution through the repository's approved policy, or verify existing T5 archives interactively against the accepted package and assembly hashes before restoring with `NuGet.T5.config` and a fresh cache. The FD5.3-R0 recovery report records that the original T5 archives were not available during recovery; no substitute was constructed.
