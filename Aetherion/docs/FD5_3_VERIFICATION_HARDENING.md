# FD5.3 Verification Hardening — R1 Implementation

**Status:** implementation in progress; hosted validation and architectural review pending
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
- Hosted Windows and Ubuntu validation using the recovery-only workflow is pending. No local or hosted campaign/evidence generation has occurred.

Exact final hosted run, job, test inventory, dependency identities, and artifact results will be added to this record after recovery validation completes. The remaining known evidence limitation is the external CP2.4 scope artifact; architectural review is required before any later campaign authorization.
