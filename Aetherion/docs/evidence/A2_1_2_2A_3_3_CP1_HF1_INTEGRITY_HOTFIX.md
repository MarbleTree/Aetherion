# Aetherion A2.1.2.2a.3.3 CP1 HF1 — Schema Checkout Integrity

**Version:** 1  
**Disposition:** Read-only integrity hotfix; stop for architectural review. No scientific analysis or CP2.1 work is authorized.

## Baseline and root cause

HF1 started from clean `main` revision `d726f57b441da50565a43b31f0642af78f572f44` on `draft/A2.1.2.2a.3.3-CP1-HF1`. The CP2.1 branch was left unchanged.

The accepted schema digests represent historical CRLF checkout bytes. The committed schemas and current working tree are intentionally LF under `.gitattributes` (`text eol=lf`). The D01–D10 verifier correctly reconstructed and checked the historical CRLF digest, then incorrectly compared the current LF file's SHA-256 directly to that historical digest. D11 had the analogous current-file comparison with its accepted historical schema digest. The discrepancy is exclusively line endings: for both schemas, replacing every LF in the exact current committed bytes with CRLF reproduces the accepted historical digest; no other byte differs.

Before the fix, the D01–D10 command stopped with `current read-only extraction schema differs from the historically accepted schema`. The equivalent D11 failure was confirmed by inspection of its accepted-complete verification path; D11 was not run before the hotfix.

| Schema | Historical accepted SHA-256 | Historical source revision / Git blob | Current Git blob | Committed and working SHA-256 | Historical CRLF reconstruction | Byte counts (committed → reconstructed) |
|---|---|---|---|---|---|---|
| D01–D10 | `a35005f56431cc023d350c25f95388647e9bb5a0d0a2dae159ac704efafdb742` | `98fdc93b187a489a23415518b2f1ce8c0189bae1` / `578385d649733dfb760e482dbaef41224a1590de` | `578385d649733dfb760e482dbaef41224a1590de` | `5c23de844c03726b500f1a18540fab7abad6bae8a45947e0d7f7f1129536517d` | `a35005f56431cc023d350c25f95388647e9bb5a0d0a2dae159ac704efafdb742` | 7,648 (33 LF) → 7,681 (33 CRLF) |
| D11 | `b533a7ccfe820feea8a37017dcbb854c9c0b537ab6f60b15736fabcb05169959` | `e146c1071efe402ad375e0f6baa08c9aac92f33d` / `002f4cf51e292ebdd289499d09ed69882f3446ea` | `002f4cf51e292ebdd289499d09ed69882f3446ea` | `eeae182772ffdebebd7a52cb145aad0b0d56d232ff74c6e43a5466d8842d24fc` | `b533a7ccfe820feea8a37017dcbb854c9c0b537ab6f60b15736fabcb05169959` | 3,953 (60 LF) → 4,013 (60 CRLF) |

For each schema, the current commit blob bytes, index blob, and working-tree bytes were independently read and matched. `git check-attr` reports `eol: lf`; `git ls-files --eol` reports `i/lf w/lf attr/text eol=lf`. The historical D01 blob ID is also the current blob ID. The D11 accepted-closure blob ID is also the current blob ID. Binary-safe SHA-256 and length calculations used raw Git blob and filesystem bytes.

## Correction and integrity boundaries

Historical D01 provenance reconstruction remains unchanged in purpose and continues to require the accepted revision, Git blob identity, CRLF reconstruction, and exact historical SHA-256. It now also pins that digest to the accepted value. Current schema verification is separate: it pins the expected current Git `HEAD` and index blob IDs, hashes the exact committed LF bytes, verifies the historical CRLF digest from those exact bytes, requires byte-for-byte equality with the working tree, and enforces the repository's LF checkout attributes and index/working-tree line-ending inventory. D11 uses the same representation separation and its existing accepted schema digest.

The accepted D01–D10 and D11 manifest schema associations remain bound to their original historical schema digests. Modified content, wrong historical digest/provenance, wrong committed object identity, different working-tree bytes (including an otherwise equivalent CRLF file), and invalid checkout policy are rejected. D11 continues to default to `accepted-complete`; no fallback was added. A review of other current-versus-historical digest checks found no further checkout-dependent defect: historical extractor and D11 derivation provenance remain separately pinned, and external dataset/manifest/report checks remain exact-byte digest checks.

## Validation and preserved evidence

- Focused extraction suite: **39/39 passed**; all 34 pre-existing focused tests remain, with five additional schema-integrity tests. Fresh checkout tests invoked both schema validators from fresh local checkouts with `core.autocrlf=true` and `core.autocrlf=false`; both retained LF bytes and passed.
- Original D01–D10 read-only verification: passed, 45 experiments, 11 CSVs, 2,617,590 logical rows, 1,509,068,518 dataset bytes, 27.503610 s, 56,557,568-byte observed peak working set. Identity remains `aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118`.
- D11 `accepted-complete` read-only verification: **`acceptedComplete=true`**, 45 experiments, 99,360 rows, 73,246,551 bytes, 99,360 D06 associations reconciled, 48.625998 s. Identity remains `aetherion.a2.long-history-c03-agreement-extraction.v1:a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d`.

The complete original CSV digest inventory was rechecked without rewriting:

| Dataset | Rows | Bytes | SHA-256 |
|---|---:|---:|---|
| D01 experiment inventory | 45 | 51,254 | `d1452c6abc68aef45dcd7a0ff6c14fc9a9a039db8caf74f716df1a1be58eeeee` |
| D02 origin/configuration inventory | 16,560 | 5,479,067 | `1b89f075a8f6620d129cc4929ed0b5dfd55c3b3524099afb3e95a9402dacf46a` |
| D03 descriptive observations | 194,640 | 508,078,984 | `bfd2334b154f5185a935d9b54553b45f561f5d953f774c2dda75b7348cef5eb6` |
| D04 transformation comparisons | 49,680 | 139,612,955 | `bc80eb58519df450a0b81c7b88b04f8ea386331e1e22da86ed5eaead615077d0` |
| D05 training-window comparisons | 173,880 | 147,352,081 | `7db575647c2320c939adbe8f0312fcf2d0bb131384510fec92c79a2376a0a870` |
| D06 common-coordinate comparisons | 99,360 | 132,205,682 | `808aab437557efa34df0643f4db41a7f9413647afc141e8ca2fc506e03187a9a` |
| D07 population membership | 58,995 | 20,857,006 | `8309af8d693ed4f7c464efca862722c28435ccd9de409aa93f9fd1378ed55461` |
| D07 population coverage | 2,565 | 184,984 | `765cedbd546650bfcea87f4b7d5e3a2512fffd14ece1e6b7b5532ccf98ebb190` |
| D08 aggregate evidence | 84,240 | 198,464,358 | `45047a81bf9d90213a5f202695c7e793780bb22a7253ee03ac4f0bec6b5e35ed` |
| D08 aggregate-origin associations | 1,937,520 | 356,763,307 | `f9a3aa534f007cb8c0a2e02d3914b2cd68ca77e61aeb93a4e91788e9f35caa3e` |
| D10 frozen annotations | 105 | 18,840 | `4d497852b3bb197fd367108285aec45544070dbdd29ae8650948c3a4109c8651` |

The original external manifest and report remain 215,092 bytes / SHA-256 `47f74a01c524b078885971bc5ba08bafca926a97024bc39b5d3b8e217deaa13b` and 4,379 bytes / `f206c720aa57987c8f91b463469844691cbf9b57987f6a3c4d78cad0f0409454`. The D11 external manifest and report remain 214,055 bytes / `d0076adcfe862a5b10766b0ed58a5141abce78a0ec67fbc82352287f4061e667` and 2,638 bytes / `cd935ec866eb905fb78d2ea46269e7f867828796ecc63244f8f9035829b91173`; its CSV remains SHA-256 `97a10a08acc3e78e4da57e0637049de6c23aeb5afd6294f3cc747071ba7a1265`.

No extraction, D11 derivation, evidence publication, production numerical execution, C# rebuild, or TensorSpace verification was performed. The accepted 667-test C# regression and TensorSpace T5 verification remain inherited evidence. No global Git configuration was changed. CP2.1 remains blocked pending separate authorization and architectural review of this hotfix.