# FD5.3 Verification Hardening — R1 Implementation

**Status:** recovery run 26 passed; campaign run 27 exposed a shared-reference resolution defect; local correction verified, hosted retry pending
**Branch:** `draft/FD5.3`
**Starting revision:** `0f55992be044a4e24d34d73b15317d351e09727b`

## Boundary

This work addresses verifier findings F1–F3 only. It does not execute the FD5.3 scientific campaign, generate an FD5.3 evidence package or scientific report, modify historical evidence, change the frozen protocol or thresholds, alter TensorSpace source, or begin FD5.4. No accepted FD5.3 anchor is created.

## F1 — Numeric validation reconciliation

`Fd5HarmonicDiagnosticsPackageVerifier` now reconstructs the complete 2,519-record validation inventory from the frozen table inventory, independently verified fixture representations, spectrum and selector evidence, fit diagnostics, output reconstructions, metrics, and RT4 records. The verifier derives expected values, observed values, absolute errors, tolerances, units, details, and statuses; it does not use recorded validation rows as tolerance inputs or call the runner's record generator. It compares all ten fields in exact canonical order and rejects missing, extra, duplicate-by-order, or inconsistent rows. The expected check counts and all-pass requirements are fixed independently of the artifact.

The deterministic-reproduction entry is retained as a historical execution record. Package verification checks its exact row, but does not execute a second scientific campaign as part of this verification-only task.

Synthetic adversarial tests mutate each record field, row order, and row count. A hash-rebinding case updates the synthetic numeric-artifact digest in a synthetic manifest and confirms that the independently reconstructed row comparison still rejects altered values. These tests exercise the verifier's numeric comparison seam; they do not construct a complete hash-rebound 12-artifact FD5.3 package.

## F2 — Scientific report reconciliation

The verifier independently constructs the complete canonical report from verified table inventories and compares exact UTF-8 bytes after checking the manifest's report path, digest, and length. It reconstructs inventory counts and report text, including the status, method, dependency/source identity, interpretation, limitations, and review-only conclusion. The production report generator is not used as the independent implementation.

Synthetic tests accept exact canonical bytes and reject changed counts/numerical claims, removed limitations, and unsupported acceptance statements even when the report digest and manifest binding are recomputed.

## F3 — Fixture, preprocessing, and fit verification

A verifier-owned fixture path now reconstructs all 13 frozen fixture sources and verifies their exact support, coordinate origins, provenance, source-definition Git blobs, and source identities. For L10–L13 it checks pinned CSV digests, actual provider-revision coordinates, the 32 authorized observations, and the four actual preceding warm-up observations. Synthetic fixtures are evaluated directly from their accepted formulas, including formula-defined causal warm-up.

For each configuration, the verifier independently reconstructs P/S/D/R/w/W, checks exact canonical sample/coordinate ordering and units, and verifies sample values within its operation-specific floating-point bound. The independent operations cover identity and trailing MA2/MA3/MA5, mean removal, centered OLS detrending, rectangular weights, and periodic Hann/Hamming weights. No future samples, circular warm-up, or padding are introduced.

Fit diagnostics are checked against the exact ordered frequency tokens, source representation and binary64 residual digest. A separate normalized harmonic design is formed using the frozen intercept-plus-sine/cosine convention; an independent one-sided Jacobi SVD reference reconciles the FullArray vector, parameter count, extrema, rank tolerance, numerical rank, condition number, and fit/rejection requirements. This reference does not execute another production harmonic fit or modify recorded diagnostics.

Synthetic tests cover causal warm-up boundaries, altered fixture/preprocessing samples, and a tampered but internally reconciled singular-value vector, in addition to the existing runner/fit diagnostics tests.

## Historical prerequisite exception

The accepted external CP2.4 `scope_inventory.csv.gz` remains unavailable. Existing FD4 acceptance records and identities are unchanged. The new verifier directly verifies the available L10–L13 source CSV pins and their source/support/warm-up mappings, and does not depend on the missing scope inventory. A fresh full FD4 accepted-complete verification and its 48-test suite therefore remain blocked. No replacement historical artifact is fabricated; this exception remains explicit in the report and requires architectural disposition.

## Validation status

- The FD5 test project Release build succeeded after the verifier and synthetic test changes.
- Before the latest synthetic-test expansion, 18 focused hardening tests passed in a direct Release `dotnet test` run. The expanded focused class now contains 20 tests and compiles, but its latest local execution was blocked when Windows Application Control rejected the test assembly (`0x800711C7`).
- The complete FD5 suite was attempted locally: 105 passed and 16 failed out of 121. Failures include Application Control rejection of the isolated TensorSpace assembly and accepted historical manifest line-ending checks in this local checkout. These results are not a hosted validation result and do not establish full-suite success.
- Recovery-only hosted workflow run [16](https://github.com/MarbleTree/Aetherion/actions/runs/49886142622) completed successfully against revision `d8e72bcfbb5dff3892edd05b579a9386d3f7e13c`. The run used .NET SDK `11.0.101` / host `11.0.1` with .NET runtime `10.0.16` on Windows `10.0.26100` (`win-x64`) and Ubuntu `26.04` (`linux-x64`).
- The isolated FD5/T2.6 regression suite passed 123/123 on each platform (zero skipped), including the 20 expanded verification-hardening test cases. The separate project-path/visualization portability tests passed 2/2 per platform.
- The complete production T5 regression inventory passed on each platform: Unit 254/254, Integration 279/279 and Research 134/134 (667 total per platform; zero skipped). The separate T5-focused checks passed 13 descriptive unit, 9 transformation integration and 1 descriptive experiment integration test per platform; those focused invocations may overlap the full-suite inventory and are not added to its total.
- Accepted prerequisites passed on both platforms: FD5.1 469/469; FD5.2 1,445/1,445 in canonical `AcceptedComplete` mode on Windows and explicitly named `Portable` mode on Ubuntu. Ubuntu reported 136 bounded non-exact numerical reconciliations (4 direct-DFT, 128 direct-IDFT, 4 omitted-energy); the maximum difference/bound ratio was `0.0012418846625537653`. Windows reported no non-exact reconciliations. Read-only FD5.3 warm-up/L10-L13 preflight passed on both platforms and continued to report the unavailable CP2.4 scope artifact.
- Dependency identity gates passed on both platforms. Authorized TensorSpace T2.6 closure: `d8e3257a8a99138058b7a21653c8655884f2f078`. T5 Core archive/assembly SHA-256: `B6EC08F72388552A85AE23BC85AE2C05E2F86142417FF421AE5927D5760FE74F` / `D8AAC149904E9634299D1E8A69F982FC65C13F3989CEBEF225CAA506F0620525`; T5 SignalProcessing: `A486D219C990BE2A7FD2B562DC003B6AC326CE5608558B1782ABC059F739E642` / `3923A46537755C9D260E3B6BE28D357B697F9F76A719A88891A74B2469E9C3D7`. T2.6 Core package/assembly: `667c54343d748b71a2d6bdd229dbd6602118e2470446f6eb9cd88c8be794b86d` / `ffd9c5b59f1d53007bd5ee085c55786b6cda0d52a317624a448716ae1504a184`; SignalProcessing: `b1fb6d23fb93fed75708f1cd7ee604d54ece192cc374deebbce9e278e39d1451` / `b88eee4fc747ba7363d2b412d41a47e324c513e4ffd76e9f9eb3bca2a999cff2`; Math.NET Numerics 5.0.0 package/assembly: `44724254ce8ec6ab8917b9f931b7bfa0d6ee7016e481ee942dc6c07333a0995a` / `83b41a608e438409d6520d01124f52f57409e229791c0e074e315ace7d9f4134`.
- Intermediate run 15 (`49885752270`) failed only because the periodic Hamming test expected `0.92` at index 2 for N=4, while the formula gives `1.0`. The test expectation was corrected in the tested revision; run 16 passed on both operating systems.
- **Adversarial-test scope limitation:** The hash-rebinding numeric test exercises the independently reconstructed row-comparison seam; it does not build a complete 12-artifact FD5.3 package and call the public package-only verifier on that rebound package. Fixture/preprocessing and fit-diagnostic adversaries are also synthetic seam-level tests, not a complete hash-rebound package with internally consistent downstream artifacts derived from a corrupted fixture. The public verifier calls these independent checks, and the hosted read-only preflight passed, but these specific end-to-end adversaries remain unverified and must be considered during architectural review before any campaign authorization.
- No FD5.3 campaign, evidence package, or scientific report generation occurred. The workflow is recovery-only and contains no campaign execution step.

Run 16 uploaded these retained recovery artifacts:

| Artifact | ID | SHA-256 |
|---|---:|---|
| `fd5-3-r0-production-windows` | `17041865601` | `26e52fdf13d0e567eb4b3356b9d14b4fd90784c64dd82afcd8b232cd4041fba5` |
| `fd5-3-r0-production-ubuntu` | `17040838354` | `f092de008b497cf1faefabd8537dcc3348829fb04526f825bd75e0d15f58e145` |
| `fd5-3-r0-prerequisites-ubuntu` | `17040732839` | `f0cfd787c92a9bb3467cba04fdf3dcbd9839bca8533508a55a02bbae815a682c` |
| `fd5-3-r0-t26-ubuntu` | `17040697928` | `e62436fb73593ab3c2cf82b4b967b9d8ae9c7094045a19a9e8105599f76db873` |
| `fd5-3-r0-t26-windows` | `17040518347` | `9954f0bb90edb42349a292425ee04aa2e6516cc9f8647fd413adec0c5d70ace0` |
| `fd5-3-r0-diagnostics-windows` | `17040443403` | `e4f106a858bba3cb1cd64928dda46352050003f20fd145e025a4586fe59bda42` |
| `fd5-3-r0-prerequisites-windows` | `17040383265` | `78f1b0bc79535bd5d9e25fb5b2c8351ddb8c8afaee09a813a24b501e0673eea3` |
| `fd5-3-r0-diagnostics-ubuntu` | `17039803241` | `3e5ebf992b11fe409d88daa580115e47b2d85a08691cf1950f35b18c7941b76b` |

The remaining historical limitation is the unavailable external CP2.4 scope artifact: full FD4 accepted-complete verification and its 48-test suite remain blocked. FD5.3 directly verifies available L10-L13 source associations and does not directly depend on that inventory. The D authorization approves this exception for FD5.3 only.

## FD5.3-D execution preparation

The D authorization permits controlled campaign execution but keeps F1-F3 open until public package-only end-to-end adversarial validation succeeds. The existing run-16 seam-level tests do not close those findings. During preparation, the independent report reconstructor was found to state the historical FD5.0 revision where the runner reports the authorized T2.6 revision; the verifier now reconciles the T2.6 source commit `d8e3257a8a99138058b7a21653c8655884f2f078`. The canonical report also now includes descriptive, evidence-derived RT_TARGET MAE ranges for smoothing, detrending, tapering, component selection and harmonic refitting, explicitly disclaimed as new thresholds, cross-domain rankings, forecasts or predictive superiority.

The registered workflow is `.github/workflows/fd5-3-validation.yml` (workflow ID `456760640`). Its `draft/FD5.3` definition has an explicit `recovery` default and a separate `campaign` mode; campaign dispatch must be manual, target `draft/FD5.3`, explicitly authorize execution, and supply the exact checked-out commit. The validation workflow checks its workflow ref/SHA and delegates to `.github/workflows/fd5-3-campaign.yml` as a reusable workflow. Campaign gates and execution remain Windows-only; recovery pushes cannot enter the campaign job. The reusable workflow rechecks the caller event, branch, authorization, expected revision, and checked-out revision. It retains T5/T2.6/prerequisite gates and two separate clean Git worktrees for canonical reproduction and byte comparison.

Hosted run 18 (`49892977478`) passed production T5, accepted-prerequisite and cross-platform diagnostic jobs, but both FD5 jobs failed on stale synthetic-report count mutations (`2` vs `7` configurations and `12` vs `3` outputs). Those test expectations were corrected. Recovery run 20 (`49902804401`) then passed on commit `655d38f4680f0964e0e6ea4a9a962c8429ecb81e`: production Unit/Integration/Research suites passed 254/254, 279/279 and 134/134 per platform (667 each); FD5 T2.6 passed 123/123 per platform; cross-platform diagnostics passed 2/2 per platform; FD5.1 passed 469/469 and FD5.2 passed 1,445/1,445 on both platforms. Windows used canonical FD5.2 AcceptedComplete; Ubuntu explicitly used Portable. The FD5.3 read-only preflight passed on both platforms with the CP2.4 inventory still unavailable. On this ordinary push, the campaign-authorization, dispatch-validation and campaign jobs were skipped, confirming the push path did not execute campaign code.

Added `scripts/Test-Fd5HarmonicAdversarialPackage.py` to mutate disposable copies of a generated package, rebind artifact/report hashes and manifest lengths, and exercise the public package-only verifier for F1-F3, including a mean-level shift with residual-derived spectra and restored RT3 outputs kept consistent. The campaign workflow runs this harness before creating a `review_candidate` anchor and independently invokes review-candidate verification.

## FD5.3-D — first hosted campaign attempt

- Recovery run 21 (`49903975435`) passed on `b97fc87b70b0081056c6c3e27e037e1ecc694d3d`: production T5, FD5 T2.6, cross-platform diagnostics, accepted FD5.1/FD5.2 prerequisites, dependency identities, and read-only FD5.3 preflight all succeeded on their required platforms.
- Registered workflow 456760640 was dispatched manually at `draft/FD5.3` with campaign mode, explicit authorization, and expected implementation SHA `b97fc87b70b0081056c6c3e27e037e1ecc694d3d`. Run 22 (`49905169002`) confirmed the workflow ref/SHA and dispatch authorization, then passed its Windows T5, T2.6, prerequisite and F1-F3 focused gates.
- The canonical campaign job then failed during initial representation generation: `RemoveComponent` rejected frozen transform `MA2`. MA2/MA3/MA5 first create the smoothed signal S and do not request an additional removed level/trend; their frozen removed component is D0, so R must equal S. The runner now explicitly treats these smoothing IDs like identity in the removal stage, retaining the existing D-MEAN/D-LINEAR operations. A focused regression test covers identity and all three smoothing IDs.
- The local Release test project build succeeds. Local test execution/discovery remains blocked by Windows Application Control (`0x800711C7`); hosted recovery validation must run the new regression test before another dispatch. Run 22 did not reach independent package verification, end-to-end adversaries, or candidate-anchor creation. Its uploaded artifact (ID `17048044681`) is a failed-run workspace/log artifact, not a verified campaign package. No complete scientific package, report, or review-candidate anchor is accepted or available.
- The new adversarial harness and candidate-anchor steps remain untested against a real generated package. The corrected implementation must be pushed, recovery-gated, and manually dispatched again at its exact commit SHA. Do not treat this failed attempt as R1 completion or acceptance.

## FD5.3-D — second hosted campaign attempt and spectrum reuse correction

- Recovery run 24 (`49907500714`) passed on `2a763ca9a684553f00632423879b10bedee98f4f`: FD5 T2.6 passed 127/127 on Windows and Ubuntu, including the smoothing/removal regression cases; production T5 passed 667/667 per platform, and the prerequisite, dependency identity, diagnostics, and read-only preflight gates passed.
- Manual campaign run 25 (`49908739077`) used the exact authorized SHA. Dispatch validation, Windows pre-execution gates, and campaign setup passed, but representation generation stopped before package verification because the fresh estimator/reference inventory did not reconcile to 51. The failure diagnostic did not report the actual counters.
- The cache key had omitted cohort provenance. That caused G9's MA2/MA3/MA5 spectra to be reused from G3 despite G9's separate frozen evaluation inventory. The cache key now keeps G9 separate, reuses only the overlapping G8 C09/A09 representations from G1, and leaves G8 A01 distinct. A focused regression test checks these reuse relationships and reconciles the filtered configuration inventory to exactly 51 distinct fresh-spectrum keys. The runner failure diagnostic now reports configuration, estimator-call, and distinct-reference counts.
- Local Release build succeeded. The focused cache-policy test passed 1/1; the runner test class passed 13/14, with its unrelated historical-preflight test blocked by the known local FD5.1 manifest digest/byte-count mismatch. No accepted evidence was modified.
- Run 25 did not produce a complete evidence package or report and did not reach independent package-only verification, end-to-end F1-F3 adversaries, deterministic reproduction comparison, or review-candidate-anchor creation. The next revision must pass recovery validation and be manually dispatched once at its exact SHA. No candidate or accepted anchor exists; do not merge to `main` or begin FD5.4.

## FD5.3-D — third hosted campaign attempt and shared-reference correction

- Recovery run 26 (`49911166535`) passed at `9b4d9d2baf91a7ffdb4ffaa00dcd2a61f00b43ca`. Production T5 passed 667/667 per platform (Unit 254, Integration 279, Research 134); FD5 T2.6 passed 128/128 on Windows and Ubuntu; cross-platform diagnostics passed 2/2 per platform. Accepted FD5.1 passed 469/469 and FD5.2 passed 1,445/1,445 with canonical Windows and explicit Portable Ubuntu modes. Dependency identities and read-only preflight passed. The push run skipped manual authorization and campaign execution as required.
- Workflow 456760640 was manually dispatched once at the exact revision with campaign mode and explicit authorization. Campaign run 27 (`49912205588`) passed dispatch authorization, both Windows regression/pre-execution gate jobs, dependency checks, and read-only preflight. It then failed while independently reconstructing outputs: `GetSpectrum` used `Single` on representation rows for a fresh spectrum reference, but valid G1/G8 cache reuse gives that one reference to multiple configurations.
- `GetSpectrum` now resolves all rows for the shared reference and accepts them only when they point to the same cached `Complex[]` instance; missing references or divergent arrays fail explicitly. A focused test checks valid shared-instance reuse, inconsistent duplicate references, and missing references. Local Release build succeeded and both focused spectrum-cache/reference tests passed.
- Run 27 did not complete deterministic reproduction, package-only verification, public hash-rebound F1-F3 adversaries, or review-candidate-anchor creation. Its uploaded artifact `fd5-3-canonical-campaign-9b4d9d2baf91a7ffdb4ffaa00dcd2a61f00b43ca` (ID `17053152560`, SHA-256 `9438cb11a5653d94a03a01806715a095b7e5e43bbb8242ba3ffe0135a92534bb`) is a failed-run workspace/log artifact, not verified scientific evidence. No complete campaign package/report or review-candidate anchor exists. Recovery validation and a new exact-SHA dispatch are required after this correction.
