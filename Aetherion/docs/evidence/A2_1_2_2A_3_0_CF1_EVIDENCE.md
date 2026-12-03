# A2.1.2.2a.3.0 CF1 — Reproducible Draft Evidence

**Disposition: Draft; architectural review pending.** No acceptance claim is made. Evidence is synthetic-only; L01–L15 has not been run.

## Production fixture runs

Exporter output directory: `docs/evidence/A2_1_2_2A_3_0_fixtures/` (`.json.gz` files). These are produced by actual historical import, production preflight, and production execution.

| Fixture | Candidate origins (scheduled ordinal) | Eligible/successful cells | Aggregates | Numerical-result identity (observed) |
|---|---|---:|---:|---|
| F01 | 62 | 1/1 | 1,872 | `aetherion.a2.window-sensitivity-numerical-result.v1:2d2df2de42d745307f6f9f07e6f8b5c1810f8fe9993daf13447c800d67b615a0` |
| F02 | 255 | 16/16 | 1,872 | `aetherion.a2.window-sensitivity-numerical-result.v1:2c0c826060a604f492ac3106b927dc936dc1a91538841703a868d7b895f93232` |
| F03 | 255, 276 | 32/32 | 1,872 | `aetherion.a2.window-sensitivity-numerical-result.v1:2d9e8a575f4c56cf75c0b3e517ce4d6c280f61fc978b99bc63bad50010805366` |
| F05-compressed | 276 (scheduled ordinal 180 omitted) | 16/16 | 1,872 | `aetherion.a2.window-sensitivity-numerical-result.v1:fa0d6b5fea719514933c717a5f6b56f7dcee5c3a14f508d3428c975277b7bbce` |
| F05-delayed | 251, 272 (ordinal 249 delayed) | 24/24 | 1,872 | `aetherion.a2.window-sensitivity-numerical-result.v1:9720085dd75f1391f7e04c3b2ca6bfc61928ade6a1078d1f81bad20c3fcd3446` |

Observed identities above are production values only; they are not asserted as independently reconstructed execution identity answers. Each run has 57 population definitions and 1,872 aggregate records per origin result. F01 deliberately exercises partial eligibility rather than a populated complete 16-cell primary population.

## Reference and mutation results

The independent reference currently reconstructs expected/realized support identities, expected/realized population identities, and execution-policy identities from semantic evidence. It independently checks identity/causal trailing SMA outputs, residuals, raw backward first/second differences, all 16 scalar/series metric records per successful configuration, C01 matched-support roughness/net-change/direction, C02 signed scalar differences, C03 point differences and per-origin means, and equal-origin aggregate statistics. Floating results use the accepted tolerance `1e-10 + 1e-11 * max(abs(actual), abs(reference))`; mappings, support order, source row/session, configuration index and canonical support/population identities use exact comparison.

F02 mutation run: **20/20 corrupted evidence samples rejected**:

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
19. nonfinite numerical value;
20. invalid canonical numeric type.

## Populated operational-budget invariance defect

The focused integration regression `WindowSensitivityExecution_ExposesBudgetDependencyThroughNestedNumericalIdentity` executes the same synthetic source and origin under valid work budgets of 10,000,000 and 9,999,999. Both executions succeed, transformed series are exactly equal, and specification, preflight, and execution-policy identities change as expected. The numerical-result identity also changes, which is contrary to the intended operational-budget invariance. The nested dependency is through local transformation-context identity values included in C03 points and consumed by numerical-result identity. Result-content identity changes as expected. No production contract or expected digest was edited to mask the finding. This is a production identity-contract defect and a CF1 blocker.

## Unresolved specification identity probe

The Python file contains an unaccepted semantic specification-identity probe, but the verifier does not call it. On F02 it produces `aetherion.a2.window-sensitivity-specification.v1:4081dd6aa3c2a3ba416071ff6e229795f2d75c14a56fcec9cddb1165d783207d`, while the production observation is `aetherion.a2.window-sensitivity-specification.v1:1e2c85f37fb6b617fc20ec6b289dfd571147653f2a33f4fc3a29b8f66d01f5a7`. This is an unresolved mismatch, not an accepted known answer; its first divergent semantic field and byte offset have not yet been traced. The production digest is not used to tune the reference. Specification and dependent preflight identity reconstruction therefore remain incomplete.

## Preserved baselines and remaining gates

`a2_1_2_2a_1_reference.py --self-check` passed all 43 accepted vectors; `a2_1_2_2a_2_identity_reference.py --self-check` passed the preserved CP2 primitive/policy/empty/support/population/content known answers. The accepted TensorSpace T5 verifier passed against source commit `499e2dff34637386bdea82663d0871fe08fe6392`, including 13 Unit, 9 Integration, and 1 focused execution test and a zero-warning/error Release build. The complete Release suite passed 667/667 (254 Unit, 279 Integration, 134 Research; no failures or skips). All five fixture verifications passed; F02 rejected 20/20 listed corruptions.

Not yet established by this draft: independent reconstruction of specification, preflight, execution-policy, numerical-result and result-content identities from semantic evidence; complete independent recomputation of C01/C02/C03 numerical results and exact endpoint/context evidence; populated operational-budget invariance; F04 exported failing execution; accepted T5 verifier; full 666-test Release regression. These are blockers to CF1 readiness, not waived criteria. Do not update expected hashes to production output. Keep the fixture evidence and this report as reproducible draft artifacts pending completion and architectural review.