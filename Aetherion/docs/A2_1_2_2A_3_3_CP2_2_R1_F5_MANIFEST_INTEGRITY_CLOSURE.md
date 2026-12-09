# CP2.2 R1 F5 — Final Manifest Integrity Closure

**Status:** F5 verifier correction complete; stop for architectural merge authorization. No CP2.3 work is authorized.

## Starting point and root cause

Work continued on `draft/A2.1.2.2a.3.3-CP2.2` from starting revision `1d37da31b58306cba7f5a1e70212b1e15affd152`. F5 verifier and test edits were already in progress at handoff; the unrelated untracked zero-byte `Aetherion/research/cp2_2/research/cp2_2/analysis.py` was left untouched. The accepted R1 derivation's clean implementation provenance remains `dc01d8254a1d8dc4c46889c4556ceb2cb51dcc84`.

The root cause was that `_manifest_identity()` hashed stored `identityMaterial`, while `verify_r1_output()` validated actual tables using independently mutable top-level records. An altered table with updated top-level digests could therefore pass the file checks while leaving the calculated identity unchanged. This was a verifier consistency defect, not evidence that the accepted package had been modified.

## Correction and evidence preservation

Verifier/test commit `71fbc14ea28378e47c2bfce1d718aea809a3a064` reconciles identity-bearing metadata with the verified manifest before hashing. It rejects missing, duplicated, reordered, or divergent records and binds the expected accepted identity by default. Checks cover schema association; accepted extraction/dependency identities and manifest associations; expectations and refined selection policy; original-package association; implementation provenance and file inventory; selection and disposition counts; ordered table records and their compressed/decoded digests, byte lengths, and logical row counts; and chart paths/source-table associations. The actual table, chart, schema, and report files are also checked by the verifier.

PNG encoding digests and resource timings remain outside deterministic identity material. PNG files are still checked against their manifest integrity records. Internal-consistency verification for staging/tests is explicitly distinct from accepted-package verification against the committed R1 identity.

The original accepted R1 identity remains `aetherion.a2.long-history-cp2-2-refinement.v1:39b4b2b13da8852c8a2a12faecf9850ffebc2f7795be9e27093a7c8ca9a9d195`. The external package at `D:\Aetherion-Cp1Artifacts\study\cp2_2-r1-v1` passed strengthened accepted-package verification with `acceptedComplete=true`, seven tables, five charts, and 60 transient cells. Its manifest SHA-256 remains `2c05faa09d812946deb26c231be2b860b04e75f9963e3d9a6f9e6f0e027b3138`; its historical report SHA-256 remains `bbe3936f43105b04e9f02122e78fe6bab043272585c3ca0031f8a1c8dcb93c98`. The output manifest, tables, charts, report, and scientific identity were not regenerated or changed.

## Regression and boundary

The accepted 131-test Python baseline plus six focused F5 negative-test methods passed **137/137**: CP2.1 suites 35/35, and the CP2.2 analysis/refinement plus segmented-evidence/extraction suites 102/102. The focused CP2.2 suites passed 50/50. The F5 tests cover updated table content with unchanged identity material, divergent table metadata, chart associations, selection/provenance/schema/dependency/evidence-gate metadata, duplicate/missing inventories, and an unexpected accepted identity. An initial aggregate invocation used an incorrect CP2.1 import context; the CP2.1 suites were rerun from their expected directory and passed.

The only new runtime work was verification and regression testing; no numerical experiment rerun, evidence regeneration, C# rebuild, TensorSpace change, production numerical change, CP2.3 implementation, or resource optimization occurred. No new resource-generation measurements apply. Historical Python/C# and TensorSpace results remain inherited evidence. F5 closes the manifest-integrity finding; submit the existing draft branch for architectural merge authorization and do not merge or begin CP2.3.
