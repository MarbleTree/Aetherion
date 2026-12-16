# FD5.3-R0 — Stage A Recovery

## Status and boundary

This recovery is limited to resolving the Stage A dependency-isolation and cross-platform blockers. It does not execute the FD5.3 scientific campaign, generate an FD5.3 evidence package or scientific report, change frozen scientific thresholds/protocols, modify TensorSpace source, change accepted historical evidence, begin FD5.4, or merge into `main`.

The original accepted T5 package archives are still missing from the repository's configured T5 archive feed. The recovery workflow is fail-closed: production T5 restore/build/test and full production regression remain blocked until the original archives are supplied. T2.6 diagnostics are kept in distinct jobs and are not represented as production T5 validation.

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

## Hosted validation evidence currently available

Run 49844584283 is the prior baseline run, not the R0 workflow. Both platforms passed the Release solution build and the focused FD5.3 warm-up/prerequisite preflight (1/1). Full regression results were:

| Platform | Unit | Research | FD5 | Integration | Total |
|---|---:|---:|---:|---:|---:|
| Windows | 258/258 | 134/134 | 76/76 | 273/279 | 741/747 (6 failed) |
| Ubuntu | 258/258 | 134/134 | 75/76 | 271/279 | 738/747 (9 failed) |

The six common integration failures were the descriptive-execution cases described above. Ubuntu additionally failed the project-reference and ScottPlot metadata tests. The FD5.2 accepted-evidence test failed on Ubuntu at the exact numeric mismatch above. The later accepted-evidence and T2.6/L10–L13 verification workflow steps were skipped after regression failure. These run totals are not R0 results.

R0 workflow results must be added here after the isolated recovery workflow completes. Local Windows execution of test hosts is subject to Application Control (`0x800711C7`); builds may be run, but no local test pass is claimed where the host cannot start.

## Dependency versioning proposal

The existing accepted T5 and T2.6 artifacts cannot be rebuilt, relabeled or replaced under R0. For future TensorSpace closures, assign distinct package versions to each accepted implementation closure rather than reusing `1.0.0` for different source revisions. Record the source commit in package repository metadata and the dependency gate, lock exact package versions, and verify archive SHA-256, package-derived assembly identity/hash and consumer-loaded assembly hash. Keep source mapping and isolated caches as defense in depth. Do not retroactively alter historical packages or evidence.

## Remaining blockers and stop point

- Original accepted T5 archives are absent. Production T5 dependency verification, complete production builds/tests, and end-to-end T5 compatibility validation cannot pass until those exact archives are recovered.
- The R0 cross-platform diagnostics and FD5 T2.6 checks must complete on hosted Windows and Ubuntu; their results are not present in the baseline run above.
- FD5.2's exact-string versus cross-platform recomputation policy needs architectural disposition. No tolerance change or weaker verifier was implemented.
- The FD4 full verifier and 48-test Python suite remain blocked by the separately accepted external `scope_inventory.csv.gz` being absent from its configured location; no replacement was constructed.

No FD5.3 scientific campaign or evidence generation was run. Stop for architectural review after recording the hosted R0 results and pushing this recovery work. Do not merge to `main` or begin FD5.4.
