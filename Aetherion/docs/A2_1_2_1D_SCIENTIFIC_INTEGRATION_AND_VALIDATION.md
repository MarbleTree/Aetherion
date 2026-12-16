# Aetherion A2.1.2.1d — Scientific Integration and Validation

**Status:** A2.1.2.1d R1 scientific validation hardening is complete and architecturally accepted at `ce76067c049796a0b31863e3fa9dd55a952f236c`; no standalone R2 is required. This is validation evidence, not a production research/experiment subsystem. No market-result, predictive, trading, or transformation-superiority claim is made.

## Accepted baselines and scope

- Aetherion A2.1.2.1c R1: `36dcf423f6e9ce558917830f5d7f2de2857f45a9`.
- A2.1.2.1d R0 implementation refined here: `ca5e688456b98ebbec45681d953668969406ace0`.
- TensorSpace T5: `499e2dff34637386bdea82663d0871fe08fe6392`; source checkout verified clean. No TensorSpace source was changed.
- Frozen E01–E04 matrix, 126 fitting observations, 0/1/2/4 warm-up, eligibility/cutoff, direction deadband, primary/supplementary population rules, and equal-origin aggregates are unchanged.
- The accepted import, verified artifact reload, authoritative strict preflight, and sequential controlled runner were invoked for all 13 fixtures. The scientific study did not bypass financial admission by calling numerical adapters over stand-alone arrays.
- New code is confined to `tools/Aetherion.ScientificValidation` and standard-library Python validation tooling under `scripts`. No production numerical algorithm, import schema, fingerprint, CLI, persistent result/artifact format, or dependency version was changed.

## Specification/implementation reconciliation

The accepted transformation and numerical contracts match the implemented run: endpoint residual is `input endpoint - transformed output`; SMA outputs remain causal/right-endpoint aligned; first and second changes are raw observation-step differences with 125/124 values; expected support is 126/125/124; second differences use the raw three-point stencil in the independent oracle. No unit is represented as a time derivative.

## R1 dispositions (F1–F5)

- **F1 — Exact inventory:** Every successful E01–E04 configuration is checked against the exact ordered 16 identifiers (14 scalar measurements, including observation count, plus first- and second-difference series). The oracle rejects missing, duplicate, or unexpected identifiers and validates status/reason, finite value, unit, expected and realized support, denominator, and complete support coordinates. The observation-count metric is compared to the independently expected count, not inferred from transformed-array length. The four paired identifiers and zero-denominator undefined reasons are checked exactly.
- **F2 — Mapping/admission:** The validation projection now retains actual preparation workflow values/mappings and metadata for each warm-up, actual fitting/transformed/residual mappings, difference coordinates, prospective targets, and all retained comparison-support mappings. The oracle independently matches source row/date/availability/revision/evidence, exact strict cutoff, fitting and warm-up support identities, and endpoint/evaluation/causal-availability coordinates. The separate retrospective execution now retains equivalent mapping evidence and is checked for unknown availability, null cutoff, and exact population.
- **F3 — Population/aggregates:** The oracle checks S01–S13 and zero-based candidate ordinals 0–6, exact E01–E04 ordering, exact primary/supplementary comparison keys, and all 80 aggregate keys per fixture. It rebuilds counts and summaries from candidate/configuration/comparison records, including eligibility, attempts, failures, defined/undefined/unavailable metrics, coverage numerator/denominator, status, mean, minimum, and maximum. Whole-study totals are 364 configuration attempts, 546 paired comparisons, and 1,040 aggregate records.
- **F4 — Reference precision:** Decimal source values cross the accepted decimal-to-binary64 boundary first. Validation-only `Fraction.from_float` arithmetic then sums/divides the exact binary64 SMA inputs, evaluates second differences from the raw three-point stencil, and reconstructs first differences, means, RMS, population standard deviation, and absolute magnitudes; conversion to binary64 occurs at the declared final result boundary. The residual sign and fixed tolerance are unchanged. No production numerical discrepancy was found.
- **F5 — Documentation:** Candidate ordinals are explicitly zero-based; the 2,000-origin/8,000-attempt production hard ceiling is distinguished from P05's largest measured profile of 500 origins/2,000 attempts; and S04's net-change differences are attributed to transformed values at identical matched fitting endpoints, not different fitting support.

The independent oracle negative suite contains 20 bounded mutations covering all requested metric, mapping, admission, fixture, comparison, aggregate, coverage, and nonfinite-value failures. Its commands and the distinction between reference-encoder self-mutations and production-generated identity known answers are recorded below and in the evidence document.

One validation-draft defect was found before the full study: an initial smoke oracle used the opposite residual sign. The smoke result was discarded, the oracle was corrected to the accepted `input - output` contract, and the complete 13-fixture study was run only after correction. Fixture definitions, origins, tolerances, and transformation controls did not change. The final reference comparison reported no discrepancy outside the frozen tolerances.

The T5 package and assembly identities match the currently approved baseline. The acceptance/approval distinction and historical T4 evidence are retained in [the signal-transformation dependency record](A2_1_1_SIGNAL_TRANSFORMATION.md). A new build's archive-byte differences would require explicit review and approval; this run does not weaken the fail-closed runtime verifier.

## Validation tooling and reproducible commands

The runner is intentionally validation-only. The commands below are historical A2.1.2.1D procedures. FD5.3-R0 later introduced a separate T2.6 package graph; do not run the solution-wide restore/test commands on the FD5.3 branch. Use the recovery workflow and its isolated T5/T2.6 jobs instead.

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
python -B .\scripts\a2_1_2_1d_reference_tests.py $studyJson
```

Generate and independently verify the populated identity known-answer input. Its full point-level JSON is about 27 MB and is intentionally kept in the temporary directory rather than committed; the compact fixture protocol, frozen runtime/provenance, independent encoder, and fixed vectors are committed:

```powershell
$identityRoot = Join-Path $env:TEMP ('Aetherion-1d-identity-' + [Guid]::NewGuid().ToString('N'))
$identityJson = Join-Path $env:TEMP ('Aetherion-1d-identity-' + [Guid]::NewGuid().ToString('N') + '.json')
dotnet $runner identity $identityRoot $identityJson
python .\scripts\a2_1_2_1d_identity_reference.py $identityJson
```

The identity generator fixes the synthetic import ID and imported-at timestamp. The reference tool checks the accepted T5 commit, clean-source evidence, approved package/assembly hashes, and the recorded `.NET 10.0.15` / X64 runtime inputs before comparing all three production-generated identities. Separate mutations of the independent reference encoder check operational elapsed-time/timestamp and machine-path exclusion, culture-independent encoding, numeric-setting and resource-policy sensitivity, and NaN/+infinity/-infinity rejection. Those mutations do not independently mutate production code. A different runtime or architecture is expected to produce different numerical-result and result-content identities and is not silently treated as the same known answer.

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
- **Independent numerical reference:** 20/20 standalone Python mutation tests rejected deliberately invalid study evidence. The complete oracle verified all 16 metrics per successful configuration, exact source/preparation/transformation/residual/warm-up and comparison mappings, exact admission/cutoff/calendar evidence, 546 paired comparisons (273 primary + 273 supplementary), 1,040 aggregate records, and the separate retrospective/null-cutoff population. Calendar dates are bound to the checked-in 195-date fixture SHA-256 `cc6df2d31cfaf33ca5bf942f68555d492db4d6e5173ad6125b0805b43390aae6`. Counts, dates, status, support, and identities are exact; finite numeric values retain the predeclared `1e-10 + 1e-11*max(abs(actual),abs(reference))` tolerance.
- **Populated canonical identities:** the independent Python `struct`/SHA-256 reference matched the production-generated fixed known-answer identities: execution policy `aetherion.a2.execution-policy.v1:32c56a0a19a7024b11b9c9deb726792bfbdd75136503a5390158b22e3546c437`, numerical result `aetherion.a2.numerical-result.v1:c3f28a9ac1a9a64f17f612c5e7aee3519ee120288c4000683c399f6245c0ffcf`, and result content `aetherion.a2.result-content.v1:221275ed72a4e677b0e4710c83c8a3db5444b0f9c5275bd4b251016e6d1bbdd0`. Separate reference-encoder mutations checked operational time/timestamp and path exclusion, locale independence, numeric/resource sensitivity, negative zero, and all three nonfinite classes; they are not production identity mutation tests.
- **Resource profiles:** accepted P01–P05 measurements remain unchanged. The production hard ceiling is 2,000 candidate origins/8,000 configuration attempts; the largest requested and measured profile was P05 at 500/2,000. R1 changed only validation evidence projection, not the measured production runner or retained-result accounting, so a profiling rerun was not required. These observations are not total-process-memory guarantees.
- **Dependency verification:** the accepted T5 verifier passed again under `LocalMachine: Unrestricted` with no execution-policy bypass. It confirmed the clean source commit and isolated restoration from the local feed; package, resolved-cache, package-derived assembly, and Unit/Integration consumer assembly identities and hashes matched. Focused verifier tests passed 13/13, 9/9, and 1/1. Exact SHA-256 values remain in [the dependency record](A2_1_1_SIGNAL_TRANSFORMATION.md); machine-specific verifier evidence remains temporary.
- **Regression:** `dotnet test .\Aetherion\Aetherion.slnx --configuration Release --no-restore -m:1` passed **618/618** (252 Unit, 249 Integration, 117 Research; 0 failed, 0 skipped). The T5 verifier separately performed the isolated dependency restoration. The Release solution build and validation-tool build reported 0 warnings and 0 errors.

Exact package/assembly hashes, scientific fingerprints, selected observations, identity vectors, and known limitations are in the linked dependency, evidence, results, and resource documents. Generated package archives, isolated caches, full study JSON, full identity JSON, and machine-specific dependency evidence are temporary/local only; no generated binary or large result dump is committed.

The later A2.1.2.2a.1 specification/preflight candidate treats this record as the accepted regression and dependency baseline, without changing its vectors, frozen S01–S13 evidence, or TensorSpace approval policy. The 2a.1 candidate is separately reviewed and is not an extension or reinterpretation of the rolling-126 runner.
