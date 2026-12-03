# A2.1.2.2a.3.0 CF1 — Reproducible Draft Evidence

**Disposition: Draft; architectural review pending.** No acceptance claim is made. Evidence is synthetic-only; L01–L15 has not been run.

## Production fixture runs

Exporter output directory: `docs/evidence/A2_1_2_2A_3_0_fixtures/` (`.json.gz` files). These are produced by actual historical import, production preflight, and production execution.

| Fixture | Candidate origins (source-calendar ordinal) | Eligible/successful cells | Experiment-wide aggregates | Numerical-result identity (observed) |
|---|---|---:|---:|---|
| F01 | 62 | 1/1 | 1,872 | `aetherion.a2.window-sensitivity-numerical-result.v1:2d2df2de42d745307f6f9f07e6f8b5c1810f8fe9993daf13447c800d67b615a0` |
| F02 | 255 | 16/16 | 1,872 | `aetherion.a2.window-sensitivity-numerical-result.v1:3a0ded40d22a06cb9d5ccf806324e2707011642fadd9f8903e896e9867701f06` |
| F03 | 255, 276 | 32/32 | 1,872 | `aetherion.a2.window-sensitivity-numerical-result.v1:eb314c6dd82b7ee888a11bc8c0ba4c1ce6068d513296d2a29cecd26728ca57e8` |
| F04 | 255 | 15/16 | 1,872 | `aetherion.a2.window-sensitivity-numerical-result.v1:6282febe93f588a907a4a3069f4eeb70970cc81b23c4dbb16078228db6f5e8df` |
| F05-compressed | 276 (scheduled ordinal 180 omitted) | 16/16 | 1,872 | `aetherion.a2.window-sensitivity-numerical-result.v1:fd6238d2e63febecde24ad3bcbd7205daef35f0e9f8e1706afc521ecd922e96d` |
| F05-delayed | 251, 272 (ordinal 249 delayed) | 24/24 | 1,872 | `aetherion.a2.window-sensitivity-numerical-result.v1:d9b84cc3de115012bdf698fa3148a86c07530a3c40d7720913954c0627f154b0` |

The 1,872 aggregates are the complete experiment-wide inventory for each fixture execution, not 1,872 per origin. Each candidate has 57 population definitions. F01 deliberately exercises partial eligibility rather than a populated complete 16-cell primary population. These numerical-result digests are production observations; populated numerical-result identities have not yet been independently reconstructed.

## Reference and mutation results

The independent reference currently reconstructs specification, local transformation-context, expected/realized support, expected/realized population, and execution-policy identities from semantic evidence. It independently checks NYSE calendar and candidate schedule selection, source admission, availability cutoffs, and fitting/warm-up membership for all six fixtures. It also checks identity/causal trailing SMA outputs, residuals, raw backward first/second differences, all 16 scalar/series metric records per successful configuration, C01 matched-support roughness/net-change/direction, C02 signed scalar differences, C03 designated pair operands/endpoints/ordered stencils/context and numerical-agreement predicates/point differences/per-origin means, and equal-origin aggregate statistics. Floating results use the accepted tolerance `1e-10 + 1e-11 * max(abs(actual), abs(reference))`; mappings, support order, source row/session, configuration index and canonical identities use exact comparison. Fitting/warm-up identity reconstruction remains blocked by a F02 mismatch: the current Python fitting identity is `aetherion.a2.window-fitting-support.v1:9a6fe407447d471ea51b24f05b2f38d23dc62b40643271b2d2ef0c1ea67b9348` versus the observed production `aetherion.a2.window-fitting-support.v1:e1715bcbf87f8a203e95acda81f162fffb440fc5e3be33d797148119b652fede`; derived warm-up identities also differ (`0237b033...` vs `6383bf7f...`). The root cause remains undiagnosed; no schema or known answer was changed. Expected-support digests are re-encoded from exported operands, but the expected support membership is not yet independently generated from source semantics. Complete preflight, numerical-result, and result-content identity reconstruction are not claimed.

F02 mutation run after R1 changes: **24/24 corrupted evidence samples rejected** (the prior 20 are preserved, with four identity-specific corruptions added):

1. changed numerical value;
2. missing configuration;
3. duplicate configuration;
4. incorrect fitting mapping;
5. incorrect warm-up mapping;
6. wrong source row;
7. wrong session date;
8. incorrect availability cutoff;
9. changed support order;
10. incorrect operand index;
11. wrong derivative stencil;
12. incorrect population membership;
13. missing comparison;
14. changed metric status;
15. incorrect aggregate denominator;
16. missing aggregate;
17. changed operation outcome;
18. changed dependency evidence;
19. incorrect local transformation-context identity;
20. incorrect context-match predicate;
21. incorrect C03 primary operand membership;
22. nonfinite numerical value;
23. invalid canonical numeric type;
24. corrupted specification identity input.

## R1 operational-budget correction and invariance

The original defect-characterization test and observed hashes are preserved in the preceding draft commit `e40f3fe979e7eb8b95d2989422f9338a1eb68e52`. The authorized production correction removes only MaximumWorkUnits, MaximumMemoryMegabytes, MaximumWallClockTime.HasValue, and MaximumWallClockTime.Value.Ticks from the local transformation-context v1 payload. C03 local context identity references remain in the numerical-result encoder; operation/resource evidence remains bound by execution-policy/result-content identities.

The positive integration regression independently varies work, memory, and wall-clock budgets using successful executions. For each variation, specification/preflight/execution-policy identities differ, context identities and full scientific evidence (transformations, residuals, metrics, differences, supports, populations, C01/C02/C03 values and predicates, aggregates, and numerical operation evidence) remain equal, numerical-result identity remains equal, and result-content identity differs. Changing the seed and changing exact transformation input bits alter context identities. The original work-budget reproducer is retained in history; no accepted scientific definition was changed.

### Observed numerical-result identity history

| Fixture | Pre-correction observed digest | Regenerated after correction |
|---|---|---|
| F01 | `2d2df2de42d745307f6f9f07e6f8b5c1810f8fe9993daf13447c800d67b615a0` | `2d2df2de42d745307f6f9f07e6f8b5c1810f8fe9993daf13447c800d67b615a0` |
| F02 | `2c0c826060a604f492ac3106b927dc936dc1a91538841703a868d7b895f93232` | `3a0ded40d22a06cb9d5ccf806324e2707011642fadd9f8903e896e9867701f06` |
| F03 | `2d9e8a575f4c56cf75c0b3e517ce4d6c280f61fc978b99bc63bad50010805366` | `eb314c6dd82b7ee888a11bc8c0ba4c1ce6068d513296d2a29cecd26728ca57e8` |
| F05-compressed | `fa0d6b5fea719514933c717a5f6b56f7dcee5c3a14f508d3428c975277b7bbce` | `fd6238d2e63febecde24ad3bcbd7205daef35f0e9f8e1706afc521ecd922e96d` |
| F05-delayed | `9720085dd75f1391f7e04c3b2ca6bfc61928ade6a1078d1f81bad20c3fcd3446` | `d9b84cc3de115012bdf698fa3148a86c07530a3c40d7720913954c0627f154b0` |

These are observed production digests, not independently accepted known answers. F04 was newly exported after the correction.

## F02 specification identity correction

The previous Python probe emitted `aetherion.a2.window-sensitivity-specification.v1:4081dd6aa3c2a3ba416071ff6e229795f2d75c14a56fcec9cddb1165d783207d`; production observed `aetherion.a2.window-sensitivity-specification.v1:1e2c85f37fb6b617fc20ec6b289dfd571147653f2a33f4fc3a29b8f66d01f5a7`. The root cause was Python formatting tolerances as fixed decimals rather than the accepted `a2-json-v1` round-trip numbers `1E-10` and `1E-08`. The first divergent zero-based UTF-8 byte is 9709, in `numericContext.absoluteTolerance`; canonical byte lengths were 11,121 before and 11,109 after correction. The corrected encoder is integrated into the verifier and matches the F02 observed specification digest. The old probe digest is retained as historical evidence, not a known answer.

## R2 F02 fitting-support diagnosis

The R2 diagnostic code path is reproducible with:

```powershell
python .\Aetherion\scripts\a2_1_2_2a_3_0_populated_reference.py .\Aetherion\docs\evidence\A2_1_2_2A_3_0_fixtures\F02.json.gz --compare-fitting-canonical .\Aetherion\docs\evidence\diagnostics\A2_1_2_2A_3_0_F02_W01_fitting_support_production.raw
```

The production trace is bounded to 65,536 bytes and writes only the F02 W01 fitting-support canonical payload. Its raw bytes are diagnostic/observed data; they are not used to construct the independent hash. The independently generated payload uses exported semantic F02 values. The sidecars are `A2_1_2_2A_3_0_F02_W01_fitting_support_production.raw` (14,907 bytes) and `A2_1_2_2A_3_0_F02_W01_fitting_support_reference.json` (14,908 bytes), both under `docs/evidence/diagnostics/`.

Comparison output establishes the root cause: at zero-based UTF-8 byte **1230**, production has `,` where the independent payload has `}` closing the `metadata` object immediately after `metadata.fittingStart` and before the `fitting` array. The sole difference is this missing delimiter; inserting one `}` makes the entire payload byte-for-byte identical. The payloads differ in length by one byte. Production's observed digest is `e1715bcbf87f8a203e95acda81f162fffb440fc5e3be33d797148119b652fede`; the independent semantic payload digest is `9a6fe407447d471ea51b24f05b2f38d23dc62b40643271b2d2ef0c1ea67b9348`. Production is hashing malformed JSON produced by `WindowSensitivityIdentity.CalculateFittingSupportIdentity()`.

This establishes that the F02 metadata values, ordered fields, null handling, decimal text, UTC timestamp text, strings, mappings, and target order match after the delimiter is inserted. F02 has zero-valued seventh timestamp fractional digits and no strings requiring control-character escaping; nonzero 100-ns ticks and the full Unicode/control escaping domain remain untested. No accepted fitting schema, production delimiter, or known answer was changed. The confirmed production contract defect is the R2 stop condition; the fitting-support and dependent warm-up identity families are not marked verified.

## Preserved R1 baselines and remaining gates

R1 passed the accepted 43-vector and CP2 references; the TensorSpace T5 verifier passed against accepted source commit `499e2dff34637386bdea82663d0871fe08fe6392`, including 13 Unit, 9 Integration, and 1 focused execution test, with its Release build reporting 0 warnings/errors. The focused operational-budget invariance integration test passed. The validation runner Release build reported 0 warnings/errors. The full Release regression passed **667/667**: 254 Unit, 279 Integration, 134 Research, 0 failed, 0 skipped. The independent Python verifier compiled and all six fixture references passed; F02 `--self-check` rejected 24/24 mutations and F04 rejected 2/2 failure-evidence mutations. R2 rebuilt the diagnostic runner with 0 warnings/errors, reran production fixture exports within limits without changing the six committed fixtures, and reproduced the byte-level diagnosis above. R1's full regression and dependency results are historical; they were not rerun after R2 diagnostic changes.

R1 F04 is an actual production execution with one deterministic adapter failure at W01-E02 after W01-E01 completed. It ended `CompletedWithFailures`; 15/16 eligible cells succeeded; the failed configuration has one attempted/failed transformation, four not-attempted follow-up operations, no success-shaped transformation/metric evidence, and a preserved diagnostic. The independent F04 verifier checks expected versus realized support and population state, unavailable C01/C02/C03 comparisons, failed-operation evidence, and aggregate exclusion. Its two F04-specific corruption cases—missing partial operation evidence and failed-configuration inclusion in an aggregate—are both rejected. All 1,872 aggregate records are experiment-wide.

R2 stops before warm-up identity verification and all subsequent ordered gates: all-fixture fitting/warm-up identities, independently generated expected-support membership, complete preflight identity, populated numerical-result/result-content identities, F04-late, remaining corruption cases, and complete R2 dependency/full regression checks. Calendar/schedule and source admission/fitting/warm-up membership checks, local transformation-context identity reconstruction, and budget invariance are R1 evidence, not proof of those outstanding identity families. CF1 remains incomplete and unaccepted pending architectural disposition. Do not change expected hashes to match production, merge, begin 2a.3.1, or execute L01–L15.
