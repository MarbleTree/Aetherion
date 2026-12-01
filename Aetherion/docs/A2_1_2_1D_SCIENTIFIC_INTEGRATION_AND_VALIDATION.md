# Aetherion A2.1.2.1d — Scientific Integration and Validation

**Status:** Synthetic integration and validation complete; stop for architectural and source-code review. This is validation evidence, not a production research/experiment subsystem. No market-result, predictive, trading, or transformation-superiority claim is made.

## Accepted baselines and scope

- Aetherion A2.1.2.1c R1: `36dcf423f6e9ce558917830f5d7f2de2857f45a9`.
- TensorSpace T5: `499e2dff34637386bdea82663d0871fe08fe6392`; source checkout verified clean. No TensorSpace source was changed.
- Frozen E01–E04 matrix, 126 fitting observations, 0/1/2/4 warm-up, eligibility/cutoff, direction deadband, primary/supplementary population rules, and equal-origin aggregates are unchanged.
- The accepted import, verified artifact reload, authoritative strict preflight, and sequential controlled runner were invoked for all 13 fixtures. The scientific study did not bypass financial admission by calling numerical adapters over stand-alone arrays.
- New code is confined to `tools/Aetherion.ScientificValidation` and standard-library Python validation tooling under `scripts`. No production numerical algorithm, import schema, fingerprint, CLI, persistent result/artifact format, or dependency version was changed.

## Specification/implementation reconciliation

The accepted transformation and numerical contracts match the implemented run: endpoint residual is `input endpoint - transformed output`; SMA outputs remain causal/right-endpoint aligned; first and second changes are raw observation-step differences with 125/124 values; expected support is 126/125/124; second differences use the raw three-point stencil in the independent oracle. No unit is represented as a time derivative.

One validation-draft defect was found before the full study: an initial smoke oracle used the opposite residual sign. The smoke result was discarded, the oracle was corrected to the accepted `input - output` contract, and the complete 13-fixture study was run only after correction. Fixture definitions, origins, tolerances, and transformation controls did not change. The final reference comparison reported no discrepancy outside the frozen tolerances.

The T5 package and assembly identities match the currently approved baseline. The acceptance/approval distinction and historical T4 evidence are retained in [the signal-transformation dependency record](A2_1_1_SIGNAL_TRANSFORMATION.md). A new build's archive-byte differences would require explicit review and approval; this run does not weaken the fail-closed runtime verifier.

## Validation tooling and reproducible commands

The runner is intentionally validation-only. Run the build and study commands from the **solution directory** (`D:\workspace\Aetherion\Aetherion`), after running the accepted T5 verifier from the **repository root** (`D:\workspace\Aetherion`) so that it creates the local package feed:

```powershell
$feed = '.\TensorSpace\artifacts\packages'
dotnet build .\tools\Aetherion.ScientificValidation\Aetherion.ScientificValidation.csproj `
  --configuration Release --no-restore -m:1 `
  "-p:TensorSpaceLocalPackageFeed=$feed"
$runner = '.\tools\Aetherion.ScientificValidation\bin\Release\net10.0\Aetherion.ScientificValidation.dll'
$studyRoot = Join-Path $env:TEMP ('Aetherion-1d-study-' + [Guid]::NewGuid().ToString('N'))
$studyJson = Join-Path $env:TEMP ('Aetherion-1d-study-' + [Guid]::NewGuid().ToString('N') + '.json')
dotnet $runner study $studyRoot $studyJson
python .\scripts\a2_1_2_1d_reference.py $studyJson .\docs\evidence\A2_1_2_1D_VALIDATION_EVIDENCE.md
```

Generate and independently verify the populated identity known-answer input. Its full point-level JSON is about 27 MB and is intentionally kept in the temporary directory rather than committed; the compact fixture protocol, frozen runtime/provenance, independent encoder, and fixed vectors are committed:

```powershell
$identityRoot = Join-Path $env:TEMP ('Aetherion-1d-identity-' + [Guid]::NewGuid().ToString('N'))
$identityJson = Join-Path $env:TEMP ('Aetherion-1d-identity-' + [Guid]::NewGuid().ToString('N') + '.json')
dotnet $runner identity $identityRoot $identityJson
python .\scripts\a2_1_2_1d_identity_reference.py $identityJson
```

The identity generator fixes the synthetic import ID and imported-at timestamp. The reference tool checks the accepted T5 commit, clean-source evidence, approved package/assembly hashes, and the recorded `.NET 10.0.15` / X64 runtime inputs before comparing all three identities. A different runtime or architecture is expected to produce different numerical-result and result-content identities and is not silently treated as the same known answer.

Run the T5 verifier and complete Release regression from the **repository root** (`D:\workspace\Aetherion`):

```powershell
.\scripts\Verify-TensorSpaceT5.ps1 `
  -AetherionRoot .\Aetherion `
  -TensorSpaceRoot ..\TensorSpace\TensorSpace

dotnet test .\Aetherion\Aetherion.slnx --configuration Release --no-restore -m:1
```

The verification used the locally permitted PowerShell execution policy (`LocalMachine: Unrestricted`); no policy bypass was used. If a local execution policy blocks script execution, use the interactive, policy-respecting alternative documented in the signal-transformation record.

## Results and verification record

- **Synthetic study:** 13/13 frozen fixture families completed through import, verified reload, strict preflight, and execution. Each had 7 scheduled / 7 common-cohort-eligible origins, 28 attempted and successful configurations, 7 primary realized origins, 21 primary comparisons, 21 supplementary comparisons, and 80 aggregate records.
- **Independent numerical reference:** Python standard-library oracle verified source formula/fingerprint, source dates and row mappings, transformed and residual levels, all requested scalar metrics, population standard deviation, raw first/second differences, exact endpoint mapping, all four paired metrics, direction contingency counts, matched support units, both comparison populations, and aggregate counts/coverage. It checked 546 comparisons total (273 primary + 273 supplementary) and the separate retrospective/null-cutoff path. Counts, dates, status, support, and identity checks are exact; finite numeric values use the predeclared `1e-10 + 1e-11*max(abs(actual),abs(reference))` tolerance.
- **Populated canonical identities:** the independent Python `struct`/SHA-256 implementation matched all production identity layers on two independently generated runs with fixed source/runtime/provenance inputs. It also checked UTF-8 bytes, explicit string boundaries, little-endian binary64, negative-zero normalization, nonfinite rejection, value/mapping/outcome/coverage/runtime sensitivity, and exclusion of operational run IDs and machine paths. Vectors and inputs are in the scientific-results record.
- **Resource profiles:** all P01–P05 profiles completed in Release, each in a fresh process with one unmeasured warm-up and three measured repetitions. Final corrected retained-reference counts are reported separately in [resource characterization](A2_1_2_1D_RESOURCE_CHARACTERIZATION.md). They are observational measures, not total-process-memory guarantees.
- **Dependency verification:** accepted source commit and clean tree confirmed; isolated NuGet cache restored the intended local feed; feed, resolved-cache, package-derived, and Unit/Integration consumer assemblies matched by package hash, assembly identity, and assembly hash. Focused verifier tests passed 13/13, 9/9, and 1/1.
- **Regression:** `dotnet test .\Aetherion\Aetherion.slnx --configuration Release --no-restore -m:1 -p:RestorePackagesPath=<isolated-cache>` passed **618/618** (252 Unit, 249 Integration, 117 Research; 0 failed, 0 skipped). The Release solution build and validation-tool build reported 0 warnings and 0 errors.

Exact package/assembly hashes, scientific fingerprints, selected observations, identity vectors, and known limitations are in the linked dependency, evidence, results, and resource documents. Generated package archives, isolated caches, full study JSON, full identity JSON, and machine-specific dependency evidence are temporary/local only; no generated binary or large result dump is committed.
