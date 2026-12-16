# Aetherion FD5.3 — TensorSpace T2.6 Dependency Gate

**Status: integrated and compatibility-verified; FD5.3 scientific execution remains subject to its separately frozen protocol.** This record binds the FD5.3 dependency to the authorized TensorSpace T2.6 closure revision and must not be used to identify historical FD1–FD4 campaigns or accepted FD5.1/FD5.2 outputs with this implementation.

## Authorized source and package identity

The authorized TensorSpace source revision is `d8e3257a8a99138058b7a21653c8655884f2f078`. Core and SignalProcessing packages were built from that exact clean source worktree; the source itself was not modified. The package archive hashes identify the committed package bytes, while the assembly hashes identify the executable binaries. Package versions alone are not sufficient dependency identity.

| Package | Version | Package SHA-256 | Assembly identity | Assembly SHA-256 |
|---|---:|---|---|---|
| TensorSpace.Core | 1.0.0 | `667c54343d748b71a2d6bdd229dbd6602118e2470446f6eb9cd88c8be794b86d` | `TensorSpace.Core, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null` | `ffd9c5b59f1d53007bd5ee085c55786b6cda0d52a317624a448716ae1504a184` |
| TensorSpace.SignalProcessing | 1.0.0 | `b1fb6d23fb93fed75708f1cd7ee604d54ece192cc374deebbce9e278e39d1451` | `TensorSpace.SignalProcessing, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null` | `b88eee4fc747ba7363d2b412d41a47e324c513e4ffd76e9f9eb3bca2a999cff2` |
| MathNet.Numerics | 5.0.0 | `44724254ce8ec6ab8917b9f931b7bfa0d6ee7016e481ee942dc6c07333a0995a` | `MathNet.Numerics, Version=5.0.0.0, Culture=neutral, PublicKeyToken=null` | `83b41a608e438409d6520d01124f52f57409e229791c0e074e315ace7d9f4134` |

The two TensorSpace `.nupkg` files are retained in the Aetherion local package feed at `Aetherion/TensorSpace/artifacts/packages/`. `Directory.Packages.props` centrally pins Core and SignalProcessing to 1.0.0. FD5's runner and the T2.6 compatibility tests reference those packages directly; they no longer compile against the mutable sibling TensorSpace project tree. Locked package metadata is checked in for the runner, `Aetherion.Analysis`, and UnitTests with NuGet locked mode enabled. The lock files bind Core, SignalProcessing and MathNet to their package content hashes; a cache entry with different bytes cannot satisfy the lock.

## API contract and compatibility gate

FD5.3 calls `HarmonicRegressor.Attempt` once per attempted fit. It uses the exact authorized frequency list, `IncludeLinearTrend=false`, `IllConditioningPolicy.Reject`, `HarmonicSingularValueRetention.FullArray`, and `RetainSourceSeries=true`. Successful attempts must include solver diagnostics and are reconciled to their fitted support and normalized design. The returned singular-value order is preserved. `FitQualityAnalyzer` is exercised only with `FitQualitySelection.None` and reference-identity source verification; no additional scientific metric is introduced by this gate.

Rejected fits retain the `Attempt` failure stage and code. Diagnostics are required only when that failure stage provides them; cancellation, deadline and resource failures are not followed by a second fit and do not receive fabricated solver diagnostics. Intercept-only fitting and strict rejection of `κ > 67,108,864` are covered by the focused compatibility tests.

The compatibility tests verify FullArray retention, design/sample/parameter identities, finite nonnegative singular values, extrema/rank/condition reconciliation, exact source-object identity, intercept-only fitting, ill-conditioned rejection, and cancellation/resource failure classification. The source-series identity check is verified by reference rather than equal content.

The build used .NET SDK `11.0.101` and target/runtime `Microsoft.NETCore.App 10.0.16`. The fresh-cache restore used `--force --no-cache` and an isolated `NUGET_PACKAGES` directory. Package archive hashes in that cache matched the local feed; the Core, SignalProcessing, and MathNet assemblies copied to both FD5 and UnitTests outputs matched the SHA-256 values above. The locked Release solution build succeeded with zero warnings and errors, and the focused compatibility tests passed 4/4.

Repacking the same source produces identical package payload files and assembly hashes; NuGet ZIP entry timestamps vary, so a newly packed archive can have a different archive hash. The checked-in package archive hash and lock-file content hash, together with the assembly hashes, are the identity pins for this integration.

## Historical evidence preservation

Accepted FD5.1 and FD5.2 packages remain bound to their original implementation and dependency identities. Their accepted-complete verifications passed 469/469 and 1,445/1,445 checks in the LF-preserving historical verification worktree; no historical campaign was regenerated. The FD4 accepted corrected-primary manifest/report pins and all 256 L10–L13 provenance rows were independently checked against the committed source CSV bytes, source and segmented-manifest identities, coordinates 400–431, physical source rows, dates, availability/revision IDs, and the four actual MA-5 warm-up observations. All four source CSV SHA-256 values matched the accepted pins.

The full FD4 accepted-complete verifier could not be rerun in this checkout because its separately accepted CP2.4 `scope_inventory.csv.gz` input is external at `D:\Aetherion-Cp1Artifacts\study\cp2_4-v1-r1\` and is not present. No CP2.4 artifact was reconstructed or substituted. This environmental limitation does not alter the accepted FD4 package or the direct L10–L13 association checks above; the original external CP2.4 package remains required for a full historical verifier rerun.