# A2.1.2.2a.3.0 CF1 — Reproducible Draft Evidence

**Disposition: R3.1 architecturally accepted and closed.** Historical R1/R2/R3 checkpoint dispositions below are retained as they were recorded at the time. Evidence is synthetic-only; L01–L15 has not been run or accepted.

## Production fixture runs (pre-R3 historical observations)

Exporter output directory: `docs/evidence/A2_1_2_2A_3_0_fixtures/` (`.json.gz` files). These are produced by actual historical import, production preflight, and production execution.

| Fixture | Candidate origins (source-calendar ordinal) | Eligible/successful cells | Experiment-wide aggregates | Numerical-result identity (observed) |
|---|---|---:|---:|---|
| F01 | 62 | 1/1 | 1,872 | `aetherion.a2.window-sensitivity-numerical-result.v1:2d2df2de42d745307f6f9f07e6f8b5c1810f8fe9993daf13447c800d67b615a0` |
| F02 | 255 | 16/16 | 1,872 | `aetherion.a2.window-sensitivity-numerical-result.v1:3a0ded40d22a06cb9d5ccf806324e2707011642fadd9f8903e896e9867701f06` |
| F03 | 255, 276 | 32/32 | 1,872 | `aetherion.a2.window-sensitivity-numerical-result.v1:eb314c6dd82b7ee888a11bc8c0ba4c1ce6068d513296d2a29cecd26728ca57e8` |
| F04 | 255 | 15/16 | 1,872 | `aetherion.a2.window-sensitivity-numerical-result.v1:6282febe93f588a907a4a3069f4eeb70970cc81b23c4dbb16078228db6f5e8df` |
| F05-compressed | 276 (scheduled ordinal 180 omitted) | 16/16 | 1,872 | `aetherion.a2.window-sensitivity-numerical-result.v1:fd6238d2e63febecde24ad3bcbd7205daef35f0e9f8e1706afc521ecd922e96d` |
| F05-delayed | 251, 272 (ordinal 249 delayed) | 24/24 | 1,872 | `aetherion.a2.window-sensitivity-numerical-result.v1:d9b84cc3de115012bdf698fa3148a86c07530a3c40d7720913954c0627f154b0` |

The 1,872 aggregates are the complete experiment-wide inventory for each fixture execution, not 1,872 per origin. Each candidate has 57 population definitions. F01 deliberately exercises partial eligibility rather than a populated complete 16-cell primary population. This table records the pre-R3 fixture revision and production observations; the regenerated R3 fixtures, corrected identities, and independent reference results are in the final R3 section below.

## Reference and mutation results (pre-R3 historical status)

The following paragraphs and mutation inventory preserve R1's historical verification state; they are superseded by R3's completed gates below. At that stage, the independent reference reconstructed only selected populated identity families, the fitting-support discrepancy was not yet diagnosed, expected-support membership was re-encoded from exported operands, and full preflight/numerical-result/result-content identity reconstruction was unverified.

F02 mutation run after R1 changes: **24/24 corrupted evidence samples rejected** (historical R1 count; superseded by R3's 31/31 run):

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

## R2 F02 fitting-support diagnosis (historical; corrected in R3)

The R2 diagnostic code path is reproducible with:

```powershell
python .\Aetherion\scripts\a2_1_2_2a_3_0_populated_reference.py .\Aetherion\docs\evidence\A2_1_2_2A_3_0_fixtures\F02.json.gz --compare-fitting-canonical .\Aetherion\docs\evidence\diagnostics\A2_1_2_2A_3_0_F02_W01_fitting_support_production.raw
```

The production trace is bounded to 65,536 bytes and writes only the F02 W01 fitting-support canonical payload. Its raw bytes are diagnostic/observed data; they are not used to construct the independent hash. The independently generated payload uses exported semantic F02 values. The sidecars are `A2_1_2_2A_3_0_F02_W01_fitting_support_production.raw` (14,907 bytes) and `A2_1_2_2A_3_0_F02_W01_fitting_support_reference.json` (14,908 bytes), both under `docs/evidence/diagnostics/`.

Comparison output establishes the root cause: at zero-based UTF-8 byte **1230**, production has `,` where the independent payload has `}` closing the `metadata` object immediately after `metadata.fittingStart` and before the `fitting` array. The sole difference is this missing delimiter; inserting one `}` makes the entire payload byte-for-byte identical. The payloads differ in length by one byte. Production's observed digest is `e1715bcbf87f8a203e95acda81f162fffb440fc5e3be33d797148119b652fede`; the independent semantic payload digest is `9a6fe407447d471ea51b24f05b2f38d23dc62b40643271b2d2ef0c1ea67b9348`. Production is hashing malformed JSON produced by `WindowSensitivityIdentity.CalculateFittingSupportIdentity()`.

This establishes that the F02 metadata values, ordered fields, null handling, decimal text, UTC timestamp text, strings, mappings, and target order match after the delimiter is inserted. The original trace's F02 timestamps have zero-valued seventh fractional digits and no strings requiring control-character escaping; R3 added focused canonicalization tests for nonzero 100-ns ticks and Unicode/control escaping. The original R2 stop condition and unverified state are historical, superseded by the authorized correction and final verification below.

## Preserved R1/R2 baselines (historical)

R1 passed the accepted 43-vector and CP2 references; the TensorSpace T5 verifier passed against accepted source commit `499e2dff34637386bdea82663d0871fe08fe6392`, including 13 Unit, 9 Integration, and 1 focused execution test, with its Release build reporting 0 warnings/errors. The focused operational-budget invariance integration test passed. The validation runner Release build reported 0 warnings/errors. The full Release regression passed **667/667**: 254 Unit, 279 Integration, 134 Research, 0 failed, 0 skipped. The independent Python verifier compiled and all six fixture references passed; F02 `--self-check` rejected 24/24 mutations and F04 rejected 2/2 failure-evidence mutations. R2 rebuilt the diagnostic runner with 0 warnings/errors, reran production fixture exports within limits without changing the six committed fixtures, and reproduced the byte-level diagnosis above. R1's full regression and dependency results are historical; they were not rerun after R2 diagnostic changes.

R1 F04 is an actual production execution with one deterministic adapter failure at W01-E02 after W01-E01 completed. It ended `CompletedWithFailures`; 15/16 eligible cells succeeded; the failed configuration has one attempted/failed transformation, four not-attempted follow-up operations, no success-shaped transformation/metric evidence, and a preserved diagnostic. The independent F04 verifier checks expected versus realized support and population state, unavailable C01/C02/C03 comparisons, failed-operation evidence, and aggregate exclusion. Its two F04-specific corruption cases—missing partial operation evidence and failed-configuration inclusion in an aggregate—are both rejected. All 1,872 aggregate records are experiment-wide.

R2 stopped before warm-up identity verification and all subsequent gates. Those statements describe the R2 checkpoint and are superseded by the R3 results below. The original R2 historical diagnostic remains reproducible from its preserved sidecars; the final R3 checks use corrected persisted fixtures.

## R3 corrected fixtures and independent verification

The compatibility inventory found no repository release tags, persisted identity/cache/database records, or in-repository consumer of the malformed fitting-support digest. The public v1 schema/API describes canonical JSON. The architect authorized the one-character production correction; schema `aetherion.a2.window-fitting-support.v1` is retained. The corrected F02 W01 production and independently generated semantic payloads are valid, byte-identical at 14,908 UTF-8 bytes, and hash to `9a6fe407447d471ea51b24f05b2f38d23dc62b40643271b2d2ef0c1ea67b9348`. Historical production evidence remains 14,907 bytes, divergent at byte 1230, with digest `e1715bcbf87f8a203e95acda81f162fffb440fc5e3be33d797148119b652fede`.

| Fixture | Eligible/successful cells | Preflight identity | Execution-policy identity | Numerical-result identity | Result-content identity |
|---|---:|---|---|---|---|
| F01 | 1/1 | `04d7e502eea8a75af340442c179b7fa89e81b22bbc7a61a10c3890817eb4c3cc` | `2fe2cd6b69d342e65da125a6b9b4329013c03ee83185f44556f5bac61c81d23d` | `c383597415acc9849c608337fdc36a0a2a1ccec9e034d73a205df3db239cbf7a` | `3015cc3e8839883071f6f2226910002fe8ed79f9f74909405f581205598767a1` |
| F02 | 16/16 | `b3848a23957e9c01efe241300accc1bd927ec28efccc1bccc2f8572e817cc687` | `1438da7c4f2821a762c0d3e4fac8aa050b66590fdb4cae170c6ce684c2460c0f` | `6dc720d338a04af45cc3f40b329e3ccf86a243624c4feacf50fad00f5df87913` | `e740cf85033379454ea30b2e5ca1e01c8c1c430a7bf9bc1dca51e2b4e686a632` |
| F03 | 32/32 | `c7c0a17d4997d423997cbbf8f91fcec939ff40b3f8095e75777fdad28bc3a45d` | `21b58e8e29b13cc06bc214a546ec66d3ab696b944dcff4165fb28ff2794b13bf` | `51ffe88c18e907d005cac2f6d03dae13b5b431e14473c4d965e28248342a982e` | `13000e458bff88246142edddc438b89979f7c3865b57be033cb397ad94cd5f36` |
| F04 | 15/16 | `92969dba1532129782e6a88b3680df7ac71efd79b7a75a60613cb4e1119ec460` | `a0e42cb19d863971f7656b550d09c419f199d15001b68a68c7762df60ec65a58` | `441dd451a86b3a52b0196c96dcd2a38119df338546918e76ae3ca27613e473b9` | `dcc24ccad51b945ddb5167698b2230ef023bd302ddccf9e79c7ca0e14cbb74c5` |
| F04-late | 15/16 | `cc37a9853091861f5835fa6d2df72def1905dcfd3d670cdacba59aba86d3d40c` | `8e3d1e686f5f1ca60a6be0d02a5c33b67d9c60e7c8433be9fba20b5a1a12f2c3` | `115561cbb9353bed822fae0fcbfc8b154623a7fedc354903fc82be220a0f1f59` | `b548bc8e6c03be369c3cccca79d0997f783b413fcfe6dcba8e7a360926afb40a` |
| F05-compressed | 16/16 | `5954938691e65d0c181f0bff02443fd679a249deab6f6a142984ffd7dd73636f` | `6723e14f2a2ae8a91bc4691294f51804e36006c7dea59c1cb0b89e0183134717` | `749c21bee297fbbc4bee848119c4add194bc43524c04157daaeebdec6dff3e81` | `80b58bb2f4d9c565bd0e2777363e155a228efe23fd747cf860ae83e3b41b5d05` |
| F05-delayed | 24/24 | `cae56ef9a4ebfcbac4269baffd9ea21acf290da82c8fc121ea6555c2f3849d0d` | `3ef9cc083a21b0e19498f01741b42852829786a9c29fecc44363539a5510069c` | `f479a2f5b45218b803f2c10246f7b586bc417f328f9da291e1465f20c646b48e` | `37b2f648de16eeb0171d878d32c932049078a99b8f16c98dc049bea6d2947b16` |

The independent reference reconstructs every applicable fitting identity and warm-up identity using the independently derived fitting digest; it covers empty and nonempty warm-up, negative coordinates, ordered mappings, exact decimal inputs, and availability evidence. It independently generates C01 pair-specific, C03 pair-specific, and C03 all-16 primary support from source admission, fitting/warm-up membership, endpoint mappings, ordered derivative stencils, local/transformed operand indices, evaluation/availability coordinates, and canonical source keys. Complete preflight identity uses independently verified specification, schedule, admission, configuration eligibility, fitting/warm-up, expected-support/population, resource, diagnostic, and exclusion evidence.

Populated numerical-result identities independently encode every configured candidate/cell, original/transformed/residual/difference series, metrics, scientific mappings, realized support/population, C01/C02/C03 comparisons and local contexts, agreement predicates, and all aggregate records/statistics using exact exported production binary64 operands. Independent scientific arithmetic is checked separately at the accepted tolerance; tolerance-equivalent floats are not substituted into identity encoding. Result-content identities include the reconstructed numerical identity plus execution policy, lifecycle, operations, reservations/observations, failures, diagnostics/warnings, realized population, and aggregate content. All corrected independently reconstructed identity digests match production for all seven fixtures.

F04-late injects a recoverable residual-metrics failure after transformation and signal-metrics operations succeeded in the same cell. The operation sequence is two `AttemptedSucceeded`, one `AttemptedFailed`, then two `NotAttempted`; successful partial evidence is retained, the failed cell contributes to no successful comparisons or aggregates, and all expected/realized support/population states, denominators, numerical-result and result-content identities pass. Other eligible configurations continue.

F02 `--self-check` rejects 31 corruption mutations. This includes incorrect fitting/warm-up digests, nested identity references, preflight/numerical-result/result-content digests, missing partial operation evidence, and hash-consistent fabricated expected-support membership (the altered membership's supplied dependent digest is recomputed; independent semantic reconstruction rejects it). F04 and F04-late each reject two failure-evidence corruptions. Structural tests validate specification, fitting, warm-up, expected-support, population and preflight JSON ordering/nesting; canonicalization tests cover exact Decimal normalization, binary64 round trips, uppercase exponent behavior, null/empty distinction, Unicode/control escaping, and UTC timestamps preserving the seventh 100-ns digit.

The unchanged 43-vector preflight and CP2 references pass. Focused work/memory/wall-clock invariance tests pass: numerical-result identity remains invariant while execution-policy/result-content identities reflect operational changes; exact local-context input-bit semantics remain bound. TensorSpace T5 verification passes with the accepted package/assembly baseline and focused test counts of 13 Unit, 9 Integration, and 1 execution test. The validation runner/T5 Release builds report 0 warnings and 0 errors. Full Release regression: **667 passed** (254 Unit, 279 Integration, 134 Research), 0 failed, 0 skipped.

Bounds remain 128 MiB expanded/32 MiB compressed; the largest R3 fixture, F03, is 125,427,898 expanded and 10,048,550 compressed bytes. No production tracing/persistence surface was added. The corrected identity impact (including unchanged specification, expected support/population, local context, and realized support/population identities) is recorded in [identity/resource contracts](../A2_1_2_2A_2_IDENTITY_AND_RESOURCE_CONTRACTS.md). Numerical semantics, mappings, comparison/support/population membership, aggregate statistics, approved resource ceilings, TensorSpace hashes, and rolling-126 behavior remain unchanged. No L01–L15, real-market experiment, 2a.3.1, or merge to main occurred.

**Disposition:** All assigned R3 validation gates are complete. CF1 is ready for architectural review only; it is not architecturally accepted. Remaining limitations are the absence of an exhaustive inventory of external consumers outside this repository and scientific/canonical input combinations not represented by the bounded synthetic fixtures. Historical R1/R2 results and the malformed payloads remain preserved above and in repository history.

## R3.1 population and aggregate verifier closure

R3.1 changed only `scripts/a2_1_2_2a_3_0_populated_reference.py` and the validation/evidence documentation. It adds no production changes and preserves the 43-vector, CP2, TensorSpace, resource, and R3 regression baselines.

The independent reference now generates all 57 accepted ordered population definitions and derives expected eligibility from the verified configuration eligibility and required configuration membership. It derives realized population state and membership from the required configuration outcomes, then independently verifies expected and realized population identities. All 513 candidate-population associations across the seven fixtures passed.

The independent protocol model generates all 1,872 ordered aggregate keys, and checks uniqueness, key order, population association, metric identifier, value role, comparison group, and C03 domain. For each of the nine candidate occurrences across all fixtures, it derives every aggregate origin value from the correct candidate-level cell metric or comparison operand. It validates values and state/reason semantics before independently calculating denominators, coverage, and equal-origin summary statistics. The verified operand provenance comprises 16,848 candidate-origin aggregate checks. The paths cover individual, complete-four, and complete-16 cell metrics; C01; all three C02 roles; and C03 primary and supplementary populations/domains.

All seven persisted fixtures passed complete independent verification: F01 (1 origin/1 successful cell), F02 (1/16), F03 (2/32), F04 (1/15), F04-late (1/15), F05-compressed (1/16), and F05-delayed (2/24). Each contains and passes its exact 1,872-row aggregate inventory. The F03 expanded evidence is 125,427,898 bytes, below the unchanged 128 MiB limit.

F02's 38 corruption checks include the preserved 31 checks and seven new focused negative cases. All are rejected as follows:

| Fabrication | Semantic rejection |
|---|---|
| Aggregate origin value changed while summary statistics are updated consistently | Origin value differs from independently selected candidate-level metric/comparison evidence |
| Aggregate value copied from a different configuration | Origin value provenance mismatch |
| Aggregate value copied from a different C02 comparison role | Origin value provenance mismatch |
| Duplicate aggregate replaces a missing key with 1,872 rows retained | Duplicate key in independently generated inventory |
| Incorrect expected population eligibility | Eligibility differs from the required configuration set |
| Incorrect realized population membership | Lifecycle/membership differs from required configuration outcomes |
| Incorrect aggregate population association | Population association differs from the accepted ordered inventory |

The altered aggregates/populations and their dependent supplied identities were recomputed where applicable, so these checks exercise semantic reconstruction rather than relying solely on stale digests. Both existing F04 and both F04-late failure-evidence corruptions also passed.

R3.1 reruns passed the seven fixtures, all 38 F02 corruption checks, F04/F04-late corruption checks, accepted 43-vector reference, and preserved CP2 identity reference. No R3.1 .NET build, full regression, or T5 verifier was run: the changes were confined to Python verification and documentation, and R3's 667/667 Release regression and accepted T5 results are retained explicitly as historical evidence rather than claimed as new results. No L01–L15 execution, 2a.3.1 work, or limit increase occurred. Future long-history work should consider bounded segmented evidence and incremental verification without relaxing current exporter/decompression bounds.

**R3.1 pre-acceptance checkpoint:** The assigned verifier gaps were closed and awaiting final architectural review. The later acceptance section below records the superseding architectural disposition.

## R3.1 architectural acceptance and closure — 2026-12-02

The architect accepted CF1 R3.1 at verifier commit `982c0cf6c43e70bef9fbbdb1823facf327d25f62`. This closes the mandatory CF1 condition attached to CP2 engineering acceptance. The acceptance baseline is seven populated synthetic fixtures, all required populated identity families, 513 candidate-population associations, 13,104 experiment-wide aggregate records (1,872 per fixture), 16,848 aggregate origin-operand associations, and 42 passing corruption checks. The accepted 43-vector preflight and CP2 identity references passed; work/memory/wall-clock invariance remains preserved; F04 and F04-late failure evidence is verified.

The 667-passed, zero-failed, zero-skipped Release regression and accepted TensorSpace T5 verification are R3 historical results. They were not rerun for R3.1, which changed only the Python verifier and documentation. No production source, schema, numerical algorithm, fixture content, known answer, dependency, or resource ceiling changed during acceptance closure.

Acceptance limitations are non-blocking: validation covers bounded synthetic fixtures, not every possible scientific input; population lifecycle verification is scoped to completed fixture executions, including recoverable configuration failures; external consumers outside the repository cannot be exhaustively inventoried; F03 occupies 125,427,898 expanded bytes under the existing 128 MiB limit; long-history validation requires bounded segmented evidence and incremental independent verification. These limitations do not accept L01–L15 or any predictive performance claim. Preserve all historical defect evidence and prior observed identities. No 2a.3.1 work has begun.
