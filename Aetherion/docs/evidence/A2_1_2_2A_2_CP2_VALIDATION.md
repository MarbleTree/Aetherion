# A2.1.2.2a.2 CP2 — Validation Evidence (Incomplete Candidate)

**Status:** CP2 remains incomplete and is not submitted for architectural acceptance. The independent execution identity gate is unresolved. No commit or push was made, and A2.1.2.2a.3 was not started.

## Baselines

- Review branch: `draft/A2.1.2.2a.2-CP1-resource-review`
- Accepted Aetherion preflight: `b650a900caacebecbe0cef2b5e3461a4aa61759c`
- Accepted TensorSpace T5: `499e2dff34637386bdea82663d0871fe08fe6392`

## Verification run

| Command | Result |
|---|---|
| `python Aetherion\scripts\a2_1_2_2a_1_reference.py --self-check` | Passed 43 frozen preflight identity vectors and all requested sensitivity checks. |
| `python Aetherion\scripts\a2_1_2_2a_2_identity_reference.py --self-check` | Passed 2 independently encoded result-content identity vectors. This does not verify execution-policy, numerical-result, or realized-support identities. |
| `& 'D:\workspace\Aetherion\scripts\Verify-TensorSpaceT5.ps1'` | Passed. Local feed property resolved correctly; accepted package and assembly hashes matched. Release build: 0 warnings, 0 errors. Focused verifier tests: Unit 13/13, Integration 9/9, execution 1/1; no failures or skips. |
| `dotnet test .\Aetherion\Aetherion.slnx --configuration Release --no-restore -m:1` | Passed 664/664: Unit 254, Integration 276, Research 134; 0 failures, 0 skips. No build warnings or errors were reported. |

## Outstanding identity discrepancy

For the deterministic empty-schedule fixture, the production execution-policy identity was:

`aetherion.a2.window-sensitivity-execution-policy.v1:db382426256590217d7cd3a2ebd810fc94f3097523906bbcc1535b2fc454ea83`

The independent policy encoder produced a different digest. For empty candidate and aggregate arrays, production returned:

`aetherion.a2.window-sensitivity-numerical-result.v1:1e79375bf5c0a20074243efe0ff93c055b2c094b12b78cbbc8ad273ea4d96775`

The independent numerical-result encoder also produced a different digest. Fixture specification/preflight identities, numeric settings, resource values, and dependency-evidence values were checked against production inputs, but the encoding mismatch was not resolved. No unverified known-answer assertions were retained.

Independent realized-support/population vectors, mutation-sensitivity coverage for the new identity families, and the complete 2a.2 identity verification remain outstanding. This report is evidence of the validation performed, not a completion or acceptance claim.
