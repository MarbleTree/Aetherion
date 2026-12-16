# FD5.3-R0 — Stage A Recovery

## Status and boundary

This document records the original R0 findings and the R0-R1 recovery refinement below. The latest status is in the final section. This recovery does not execute the FD5.3 scientific campaign, generate an FD5.3 evidence package or scientific report, change frozen scientific thresholds/protocols, modify TensorSpace source, change accepted historical evidence, begin FD5.4, or merge into `main`.

At the original R0 baseline, the accepted T5 package archives were missing from the configured feed. Their later recovery and verification status is recorded below. The recovery workflow remains fail-closed; T2.6 diagnostics are kept in distinct jobs and are not represented as production T5 validation.

## Confirmed dependency root cause

Hosted run [49844584283](https://github.com/MarbleTree/Aetherion/actions/runs/49844584283) built the solution successfully on Windows and Ubuntu, but its production consumers resolved TensorSpace T2.6 packages. The diagnostic evidence available from `project.assets.json`, package caches and consumer outputs showed:

| Package | T2.6 archive SHA-256 | T2.6 assembly SHA-256 |
|---|---|---|
| `TensorSpace.Core/1.0.0` | `667c54343d748b71a2d6bdd229dbd6602118e2470446f6eb9cd88c8be794b86d` | `ffd9c5b59f1d53007bd5ee085c55786b6cda0d52a317624a448716ae1504a184` |
| `TensorSpace.SignalProcessing/1.0.0` | `b1fb6d23fb93fed75708f1cd7ee604d54ece192cc374deebbce9e278e39d1451` | `b88eee4fc747ba7363d2b412d41a47e324c513e4ffd76e9f9eb3bca2a999cff2` |

These matched the authorized T2.6 binaries, not the accepted T5 baseline. The accepted T5 hashes are Core package `B6EC08F72388552A85AE23BC85AE2C05E2F86142417FF421AE5927D5760FE74F` / assembly `D8AAC149904E9634299D1E8A69F982FC65C13F3989CEBEF225CAA506F0620525`, and SignalProcessing package `A486D219C990BE2A7FD2B562DC003B6AC326CE5608558B1782ABC059F739E642` / assembly `3923A46537755C9D260E3B6BE28D357B697F9F76A719A88891A74B2469E9C3D7`.

T5 and T2.6 retain the same package IDs, package versions, and assembly identities. The earlier shared local source and package cache therefore allowed T2.6 bytes to satisfy production package references. In run 49844584283, all six failures common to both OSes were `DescriptiveExperimentExecution` integration cases; they executed against the wrong T2.6 production dependency graph. This establishes the dependency-selection defect as the common environmental cause. The captured assertions report failed execution status but do not expose a distinct TensorSpace exception for each test, so individual scientific causes are not inferred. They have not been shown to pass against T5 because the accepted archives are unavailable.

The same hosted run also had two Ubuntu-only compatibility failures: project-reference names retained `..\\` path segments, and ScottPlot dependency metadata reported `unavailable`. These were code/metadata discovery issues separate from the common dependency mismatch. The native package assertion also named Windows packages unconditionally and was not portable.

## Dependency isolation architecture

- `NuGet.T5.config` maps `TensorSpace.*` only to `Aetherion/TensorSpace.T5/artifacts/packages`; `NuGet.T26.config` maps them only to `Aetherion/TensorSpace/artifacts/packages`.
- The default global TensorSpace feed was removed. Use explicit config files, separate package caches, separate restore assets/build outputs, and separate test processes/jobs. Do not perform solution-wide restore/build/test.
- T5 packages must be the original archives with the accepted SHA-256 identities above. The accepted source revision is `499e2dff34637386bdea82663d0871fe08fe6392`, pinned by the accepted dependency-gate record. `scripts/Verify-TensorSpaceT5.ps1` records that governance pin and verifies the archive, package/cache identity and package-derived/consumer assembly identity directly; it does not depend on checking out a separate TensorSpace repository. It refuses to pack, rebuild, relabel or substitute a package.
- FD5 tests retain the T2.6 package pins and are verified by `research/fd5/scripts/Verify-Fd5HostedDependencies.ps1`, including lock hashes, T2.6-only source/cache selection and runner/test output assembly hashes.
- The four T2.6 API compatibility tests now live under the FD5 research test project, not the production UnitTests project. No process loads T5 and T2.6 assemblies together.
- A separate T2.6-only cross-platform diagnostic job exercises the project-reference and visualization fixes. It is diagnostic evidence only and does not replace production tests against T5.

The T5 archives were sought in the workspace, NuGet caches, temporary/session locations and the documented external artifact directory. They were not recovered. The sibling TensorSpace checkout available during recovery is not a substitute for the accepted archives; no package was rebuilt or relabeled.

## Cross-platform corrections

1. The project-reference architecture test converts both slash styles to `/` before extracting the project filename, so Windows-style XML paths are interpreted consistently on Ubuntu.
2. ScottPlot dependency metadata discovery now also checks bounded `*.deps.json` files in `AppContext.BaseDirectory`; existing entry-assembly and assembly-location discovery remains. Missing metadata is still surfaced as unavailable rather than replaced by an assumed version.
3. Visualization integration assertions select the expected SkiaSharp and HarfBuzz native package IDs for Windows, macOS or Linux, and explicitly reject unsupported operating systems.

These changes retain the original architecture, visualization, dependency and native-package assertions; no test was skipped or weakened.

## Historical FD5.2 verification finding and proposal

The Ubuntu verifier failure in run 49844584283 is distinct from the TensorSpace dependency mix-up. Historical package/artifact identity and recorded fields remain exact. The verifier's independently recomputed `observed_value` for `SPECTRUM_COEFFICIENT_REUSE/SREF/X/AC/G0/A01/CS0` was `5.472053679068403E-13`, while the unchanged recorded value is `5.487895748995711E-13`. Their absolute difference is `1.5842069927308277E-15`, about `6.75e-06` of the frozen tolerance `2.3456916250726848E-10`. The exact-string comparison in `VerifyNumericInventory` fails before a tolerance comparison can be applied. No historical artifact, recorded value, threshold or verifier policy was changed during R0.

If a portable policy is needed, the proposal for architectural review is to keep four checks distinct:

1. **Artifact identity:** continue requiring exact historical package, manifest, report and anchor bytes/digests.
2. **Recorded-value reconciliation:** continue requiring exact agreement between the recorded value strings and their authoritative historical evidence fields; do not normalize or rewrite evidence.
3. **Independent mathematical recomputation:** compare the recomputed finite value with the recorded numeric value using only the already-frozen check's declared absolute/relative tolerance and formula. Do not widen tolerances or select a tolerance from observed platform differences.
4. **Platform variance:** report the recomputed value, recorded value, absolute/relative error and applicable frozen bound separately. Preserve the exact historic bytes even when another platform's final binary64 rounding differs.

Required adversarial tests for any future implementation include: byte/digest tampering with and without rebound package/manifest hashes; values just inside, exactly on and just outside the frozen bound; alternate numeric formatting and negative zero; NaN/infinity/null rejection; wrong record key/order/unit/tolerance; cross-platform recomputation on accepted inputs; and assurance that external anchor verification still rejects a changed historical package. Compatibility impact: the historical verifier could accept mathematically equivalent recomputations that differ in final floating-point bits, but exact artifact identity and exact recorded-field reconciliation would remain mandatory. This is a proposal only; implementation requires architectural approval.

## Prior baseline and hosted R0 validation

Run 49844584283 is the prior baseline run, not the R0 workflow. Both platforms passed the Release solution build and the focused FD5.3 warm-up/prerequisite preflight (1/1). Full regression results were:

| Platform | Unit | Research | FD5 | Integration | Total |
|---|---:|---:|---:|---:|---:|
| Windows | 258/258 | 134/134 | 76/76 | 273/279 | 741/747 (6 failed) |
| Ubuntu | 258/258 | 134/134 | 75/76 | 271/279 | 738/747 (9 failed) |

The six common integration failures were the descriptive-execution cases described above. Ubuntu additionally failed the project-reference and ScottPlot metadata tests. The FD5.2 accepted-evidence test failed on Ubuntu at the exact numeric mismatch above. The later accepted-evidence and T2.6/L10–L13 verification workflow steps were skipped after regression failure. These run totals are not R0 results.

## Hosted R0 validation — run 49863581867

Run [49863581867](https://github.com/MarbleTree/Aetherion/actions/runs/49863581867) tested workflow revision `4a7e0467e52ff070cc7421a3d6dc2e7643bd4bcd` on `windows-latest` and `ubuntu-latest`. The workflow conclusion is **failure**, because it correctly stopped production T5 validation on the missing original archives and the Ubuntu FD5.2 accepted-evidence verifier retains its exact-value failure. The path correction was exercised: both T5 jobs reached `Verify-TensorSpaceT5.ps1`, which refused the absent accepted archives. Production restore/build/regression tests were consequently skipped; no production test pass is claimed.

| Job | Job ID | Result |
|---|---:|---|
| Production T5 (Windows) | `153654980310` | Failed closed: accepted T5 archive missing; production restore/build/tests skipped |
| Production T5 (Ubuntu) | `153654980071` | Failed closed: accepted T5 archive missing; production restore/build/tests skipped |
| Cross-platform diagnostics (Windows) | `153654979600` | Release build passed; 2/2 targeted portability tests passed |
| Cross-platform diagnostics (Ubuntu) | `153654980468` | Release build passed; 2/2 targeted portability tests passed |
| FD5 T2.6 (Windows) | `153654979194` | Dependency verification and read-only preflight passed; 80/80 FD5 tests passed |
| FD5 T2.6 (Ubuntu) | `153654979737` | Dependency verification and read-only preflight passed; 79/80 FD5 tests passed; the one failure is the existing FD5.2 exact-value mismatch |
| Accepted prerequisites (Windows) | `153654981958` | Read-only warm-up/L10–L13 preflight passed; FD5.1 469/469 and FD5.2 1,445/1,445 accepted-complete checks passed |
| Accepted prerequisites (Ubuntu) | `153654980230` | Read-only warm-up/L10–L13 preflight and FD5.1 469/469 passed; FD5.2 accepted-complete check failed on the exact-value mismatch |

Both preflight jobs reported the frozen protocol commit `013a1c233692860064ea3e83752c091880833e15`, L10–L13 source hashes and dataset identities, 32 samples and coordinate origin 400 per fixture, and four causal warm-up samples. The external CP2.4 scope artifact was unavailable; the complete FD4 verifier and its 48-test Python suite were not run. No campaign or evidence generation step ran.

**Hosted environment:** SDK `11.0.101`; target framework `net10.0`; selected .NET runtime `10.0.16`; runner RIDs `win-x64` and `linux-x64`. `dotnet --info` reported Windows OS `10.0.26100` and Ubuntu `26.04`. The installed `Microsoft.NETCore.App` runtime set on each runner was `8.0.6`, `8.0.22`, `8.0.34`, `9.0.6`, `9.0.23`, `10.0.8`, `10.0.11`, `10.0.15`, `10.0.16`, `11.0.0`, and `11.0.1`.

**Verified T2.6 dependencies:** The isolated runner and test outputs matched the accepted package and assembly identities on both platforms. Core `1.0.0`: package SHA-256 `667c54343d748b71a2d6bdd229dbd6602118e2470446f6eb9cd88c8be794b86d`, assembly `TensorSpace.Core, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null`, SHA-256 `ffd9c5b59f1d53007bd5ee085c55786b6cda0d52a317624a448716ae1504a184`. SignalProcessing `1.0.0`: package SHA-256 `b1fb6d23fb93fed75708f1cd7ee604d54ece192cc374deebbce9e278e39d1451`, assembly `TensorSpace.SignalProcessing, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null`, SHA-256 `b88eee4fc747ba7363d2b412d41a47e324c513e4ffd76e9f9eb3bca2a999cff2`. Math.NET Numerics `5.0.0`: package SHA-256 `44724254ce8ec6ab8917b9f931b7bfa0d6ee7016e481ee942dc6c07333a0995a`, assembly `MathNet.Numerics, Version=5.0.0.0, Culture=neutral, PublicKeyToken=null`, SHA-256 `83b41a608e438409d6520d01124f52f57409e229791c0e074e315ace7d9f4134`. Authorized TensorSpace T2.6 closure: `d8e3257a8a99138058b7a21653c8655884f2f078`.

**Uploaded run artifacts** (SHA-256 is the GitHub artifact ZIP digest; artifacts expire 2027-01-15):

| Artifact | ID | SHA-256 |
|---|---:|---|
| `fd5-3-r0-production-windows` | `17031480081` | `acd4f23d0da79d211166369ac8fdf80be7bf976dc01db482a75055ba798cbe50` |
| `fd5-3-r0-production-ubuntu` | `17030019527` | `d73e2739f9a4d4432d5d162310dd7106a08ac37e3ba38bceecc2c3897be24490` |
| `fd5-3-r0-t26-windows` | `17030731024` | `fdde04898c7e200c182734f0e3a8df62219e059ec071b46a347bda90f66befaa` |
| `fd5-3-r0-t26-ubuntu` | `17031285193` | `55dca08c25c8ae5db85a1cb334ac42f06b25552ce1dc6ffcfb5891a94ba878fc` |
| `fd5-3-r0-diagnostics-windows` | `17031080714` | `0f957c43efa2de61779c2fd996abdb39260155619e02c1454fc5ebc3ea3dd9f8` |
| `fd5-3-r0-diagnostics-ubuntu` | `17028709201` | `38ad85bafb764f6c576c0e64bfeb64354ca4e90629a5753ead4afab5cf4a27ec` |
| `fd5-3-r0-prerequisites-windows` | `17030584211` | `193457720e4ca924b2df573f613fd1625f407f3fbda3df8b39fe7d7fca269ee8` |
| `fd5-3-r0-prerequisites-ubuntu` | `17030359786` | `3adfa557bb139fd2f2152938788b66585d31536659c1f564545104607997b07e` |

These are validation logs, dependency identities and test results only; no generated scientific evidence was committed. Local Windows execution remains blocked by Application Control (`0x800711C7`); no local test pass is claimed.

## Dependency versioning proposal

The existing accepted T5 and T2.6 artifacts cannot be rebuilt, relabeled or replaced under R0. For future TensorSpace closures, assign distinct package versions to each accepted implementation closure rather than reusing `1.0.0` for different source revisions. Record the source commit in package repository metadata and the dependency gate, lock exact package versions, and verify archive SHA-256, package-derived assembly identity/hash and consumer-loaded assembly hash. Keep source mapping and isolated caches as defense in depth. Do not retroactively alter historical packages or evidence.

## Remaining blockers at the end of initial R0

- Original accepted T5 archives are absent, so production T5 dependency verification and complete production builds/tests remain blocked. Hosted cross-platform diagnostic tests passed 2/2 per OS; FD5 T2.6 tests passed 80/80 on Windows and 79/80 on Ubuntu.
- FD5.2's exact-string versus cross-platform recomputation policy needs architectural disposition. No tolerance change or weaker verifier was implemented.
- The FD4 full verifier and 48-test Python suite remain blocked by the separately accepted external `scope_inventory.csv.gz` being absent from its configured location; no replacement was constructed.

No FD5.3 scientific campaign or evidence generation was run. Hosted R0 results are recorded, but the missing T5 archives and Ubuntu FD5.2 verifier discrepancy remain open for architectural review. Do not merge to `main` or begin FD5.4.

## FD5.3-R0-R1 — Recovery refinement

### Accepted T5 archive recovery

Both original accepted T5 `.nupkg` files were recovered without modification from `Aetherion/TensorSpace/artifacts/packages/` in Aetherion commit `4f335277b840161557fd9bd27a6c79ebd866beb4` and restored to the isolated feed `Aetherion/TensorSpace.T5/artifacts/packages/`. Local SHA-256 verification matches the required archive pins:

| Package | Archive SHA-256 | Assembly identity | Assembly SHA-256 |
|---|---|---|---|
| `TensorSpace.Core/1.0.0` | `B6EC08F72388552A85AE23BC85AE2C05E2F86142417FF421AE5927D5760FE74F` | `TensorSpace.Core, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null` | `d8aac149904e9634299d1e8a69f982fc65c13f3989cebef225caa506f0620525` |
| `TensorSpace.SignalProcessing/1.0.0` | `A486D219C990BE2A7FD2B562DC003B6AC326CE5608558B1782ABC059F739E642` | `TensorSpace.SignalProcessing, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null` | `3923a46537755c9d260e3b6be28d357b697f9f76a719a88891a74b2469e9c3d7` |

The archive nuspecs confirm the package IDs and versions. No package was rebuilt, relabeled, or substituted; the existing production dependency baseline and accepted pins are unchanged. Hosted Windows and Ubuntu verification confirmed the exact archive, cache and consumer-loaded assembly identities before running the production regression suites.

### FD5.2 canonical and portable verification

The existing canonical mode remains exact and unchanged in behavior. A separately named `Portable` mode is available only through the FD5.2 `--study fd5.2` verifier route; FD5.1 and FD5.3 verifiers reject it. Portable mode still verifies exact package artifact digests, manifest/report bytes and identities, the independently SHA-256-pinned accepted external anchor, and every record's keys, order, units, status, nullability, tolerance, detail and other fields. It permits only operation-bounded numeric differences: `observed_value` and derived `absolute_error` in `SPECTRUM_COEFFICIENT_REUSE` (direct-DFT max coefficient error) and `INDEPENDENT_INVERSE_RECONSTRUCTION` (direct-IDFT max complex error), plus `expected_value`, `observed_value` and derived `absolute_error` in `OMITTED_ENERGY_ERROR_RECONCILIATION` (time-domain omitted-spectrum energy). No frozen scientific tolerance is reused as a portable comparison bound.

For `N` samples, binary64 unit roundoff `u = 2^-53`, `gamma_k = ku/(1-ku)`, `theta_max = 2*pi*(N-1)^2/N`, and `epsilon = 2^-52`, the direct-DFT bound is `2*sqrt(2)*(gamma_4*theta_max + gamma_(N+2) + 4*epsilon)*sum(abs(samples))`. The direct-IDFT bound uses `2*sqrt(2)*(gamma_4*theta_max + gamma_(8N+2) + 4*epsilon)*(sum(abs(selected coefficients))/N)`. The terms bound the angle expression, arithmetic/summation and trigonometric-library allowance, then cover the difference between two platform results. Omitted-energy reconciliation uses `2*gamma_(16N+8,u)*operandSum`; the operand is derived separately for expected energy, observed sample-error energy, or their sum for `absolute_error`. The accepted historical `tolerance` remains exact record metadata and is used only to independently reconcile each recorded and recomputed pass/fail outcome. All non-exact numeric fields and their applied bounds are included in the verifier summary; unsupported categories/fields and non-finite/out-of-bound differences fail closed.

Adversarial tests cover portable acceptance/reporting, corrupted artifact bytes, inclusive/exceeded numeric boundaries, unsupported operations, invalid numbers, missing/wrong external pins, and rebound record tampering for keys, ordering, values, units, nulls, tolerance, status and detail. The prior exact canonical tests remain. Windows continues to run `accepted-complete`; Ubuntu explicitly runs `portable` with the same accepted anchor SHA-256 `d98e1da044adcd0e316d075ac6ea9d353c6182c35e1c0ac7ab4a78de1d350c33`. Run 13 reports 1,445 checks on each platform; Windows had zero non-exact numerical reconciliations, while Ubuntu reported 136 (4 direct-DFT, 128 direct-IDFT, 4 omitted-energy), all within their operation-specific bounds. The largest observed difference-to-bound ratio was approximately `0.00124188466`.

### CP2.4 external artifact search

The historical `draft/A2.1.2.2a.3.3-CP2.4` branch tip (`9f3df6c0bbedb1997285406a4d1ee951dacb7fb9`) contains the CP2.4 research source, schema, tests and reports, but not the expected `Aetherion/research/cp2_4/results-r1/scope_inventory.csv.gz`; querying that path's branch history returned no commits. The CP2.4 evidence directory on that branch has no `analysis_v1` package. Exact-filename GitHub code search returned no copy. The currently accessible Actions workflow inventory contains the FD5.3 recovery workflow; its available runs/artifacts are FD5.3 recovery outputs, not the CP2.4 artifact. The releases API endpoint returned 404 and exposed no downloadable asset. The documented external path `D:\Aetherion-Cp1Artifacts\study\cp2_4-v1-r1\scope_inventory.csv.gz` is also absent locally. Existing local history/object checks likewise found no accepted artifact. No replacement was fabricated. FD4 full verification and the associated 48-test Python suite remain blocked on the original external artifact.

### F1-F3 and validation status

The specific FD5.3 verifier findings F1-F3 were not present in the accessible repository review notes, issue search or pull-request search. They remain open and must be explicitly specified and resolved before scientific campaign authorization; this recovery does not claim their closure.

The focused `Aetherion.FD5.Tests.csproj` build succeeded locally. Visual Studio test discovery could not load the test assembly because Windows Application Control returned `0x800711C7`; no local test pass is claimed. Hosted run 13 (`49871119301`) completed successfully on revision `230aa35caccaa4e0a82db12da4322dacde31f3b4`, using .NET SDK `11.0.101` and runtime `10.0.16` on Windows `10.0.26100` (`win-x64`) and Ubuntu `26.04` (`linux-x64`). The complete production T5 suites passed on each platform: Unit 254/254, Integration 279/279, Research 134/134 (667 total per platform; zero skipped). The separate T5-focused verification passed 13 descriptive unit tests, 9 transformation integration tests, and 1 descriptive experiment integration test on each platform; these focused invocations may overlap the full-suite inventory and are not added to its total. Exact T5 package and assembly identities are listed above; authorized T2.6 identity verification also passed on both platforms (Core package/assembly SHA-256 `667c54343d748b71a2d6bdd229dbd6602118e2470446f6eb9cd88c8be794b86d` / `ffd9c5b59f1d53007bd5ee085c55786b6cda0d52a317624a448716ae1504a184`; SignalProcessing `b1fb6d23fb93fed75708f1cd7ee604d54ece192cc374deebbce9e278e39d1451` / `b88eee4fc747ba7363d2b412d41a47e324c513e4ffd76e9f9eb3bca2a999cff2`; Math.NET Numerics 5.0.0 `44724254ce8ec6ab8917b9f931b7bfa0d6ee7016e481ee942dc6c07333a0995a` / `83b41a608e438409d6520d01124f52f57409e229791c0e074e315ace7d9f4134`).

FD5 tests passed 103/103 and cross-platform diagnostic tests passed 2/2 on each platform. Accepted FD5.1 prerequisites passed 469/469 on both; FD5.2 accepted-complete passed 1,445/1,445 on Windows, and explicitly named Portable mode passed 1,445/1,445 on Ubuntu. Read-only preflight confirmed the frozen protocol, L10-L13 source/dataset identities, 32 samples and origin 400 per fixture, and four causal warm-up samples. It also correctly reported `ExternalCp24ScopeArtifactAvailable=false`; no CP2.4 replacement was supplied. The recovery-only workflow contains no campaign or evidence-generation step, and none was run.

Run 13 uploaded all eight recovery artifact groups; each is retained on the [workflow run](https://github.com/MarbleTree/Aetherion/actions/runs/49871119301):

| Artifact | ID | SHA-256 |
|---|---:|---|
| `fd5-3-r0-production-windows` | `17035475343` | `3a8630220c507f5d4f38cbdfec24ebfd92c3399b2dfffb95746f18e8ea59e9be` |
| `fd5-3-r0-t26-windows` | `17034387843` | `235bd19dc0902743c550b6b37ac08294247d84e6d489ff35d33782445863b571` |
| `fd5-3-r0-diagnostics-ubuntu` | `17034172192` | `475871b6acfa1699c95190687cd6247ffcaff82efa58ae03b67c77d9aa7883f9` |
| `fd5-3-r0-prerequisites-ubuntu` | `17034043003` | `0ee8d3b7cbc6a013b64210fdda47b65097fc02274c3a8f773b2ae1c348569a44` |
| `fd5-3-r0-diagnostics-windows` | `17033507574` | `26e2e18114f9dff18aefbbbf9eb0886f7da7c832ec145d993ae63e6c5c4b1e82` |
| `fd5-3-r0-production-ubuntu` | `17033353357` | `4c432406d4b487e5f72bd047c61efa5a6a3f1305f420d322c00dd16efc42e2db` |
| `fd5-3-r0-t26-ubuntu` | `17033103903` | `70af4be1dea148d453bc85815447d0f7f031d154a4cdb386bd131d3b7d1c9c29` |
| `fd5-3-r0-prerequisites-windows` | `17032824550` | `a2f57433260e768e09a6bd572c939176e72e311e54a77d3db23acfe6232ff6db` |

### Remaining blockers and stop point

- The accepted external CP2.4 `scope_inventory.csv.gz` remains unavailable; FD4 full verification and its 48-test Python suite are still blocked. No replacement historical evidence was fabricated.
- FD5.3 verifier findings F1-F3 remain open because their exact descriptions were not located. They must be specified and resolved before scientific campaign authorization.
- Local test execution remains blocked by Windows Application Control (`0x800711C7`); hosted results above are the executed test evidence.

Recovery validation and documentation are complete for R0-R1. Stop for architectural review. Do not run the FD5.3 scientific campaign or generate FD5.3 evidence, modify accepted historical evidence, create an acceptance anchor, merge to `main`, or begin FD5.4.

## Current status after FD5.3 pre-R1 verification hardening

The statements above that F1-F3 remained open describe the R0-R1 handoff at that time. The later verification-hardening implementation is recorded in [`FD5_3_VERIFICATION_HARDENING.md`](FD5_3_VERIFICATION_HARDENING.md); it independently addresses numeric validation, canonical report bytes, fixtures/preprocessing, and fit diagnostics. The implementation and the Hamming-window test correction are pushed on `draft/FD5.3` through `d8e72bcfbb5dff3892edd05b579a9386d3f7e13c`.

Recovery-only hosted run [16](https://github.com/MarbleTree/Aetherion/actions/runs/49886142622) completed successfully against that revision. Windows `10.0.26100` and Ubuntu `26.04`, using .NET SDK `11.0.101` / runtime `10.0.16`, passed the FD5 T2.6 suite 123/123 each, production T5 suite 667/667 each, cross-platform diagnostics 2/2 each, FD5.1 prerequisites 469/469 each, and FD5.2 verification 1,445/1,445 each (Windows canonical; Ubuntu explicit Portable). Dependency identities and all eight hosted artifact IDs/digests are recorded in the hardening report. The read-only FD5.3 preflight passed on both platforms.

The external CP2.4 `scope_inventory.csv.gz` remains unavailable; FD4 full accepted-complete verification and its 48-test suite remain blocked. FD5.3 does not directly depend on that inventory, but its exception remains subject to architectural review. No FD5.3 campaign, evidence package, scientific report, or acceptance anchor was generated. Stop for architectural review; do not merge to `main` or begin FD5.4.
