# Aetherion FD5.0 — Experimental Protocol Draft

**Status: DRAFT — not frozen.** Prepared under FD5.0 design authorization only. No fixtures are generated, no numerical experiments are run, and no scientific output is created by this document. Freeze only after architectural approval, immutable pre-execution commit, and separate authorization for the relevant FD5.x milestone. This draft authorizes neither FD5.1 nor any later milestone.

**Acceptance update:** FD5.0 is accepted at `952d8074fb242c69c5c96a13695f1846685045a9`. This broad study draft remains unfrozen and grants no authority; FD5.1 mathematical controls are governed exclusively by the separately frozen `FD5_1_FROZEN_PROTOCOL.md`. FD5.2 and later remain unauthorized.

## 1. Research question, exclusions and evidence policy

Determine how deterministic component-selection rules and finite-window reconstructions behave on bounded synthetic controls, under matched signal domains and explicit endpoints. Measure numerical fidelity, dynamic fidelity, endpoint behavior, and preprocessing sensitivity. Do not forecast, infer real-market behavior, analyze investments, optimize a method, or make superiority claims.

Preserve every accepted artifact and identity. In particular, keep the CP2.4 evidence and accepted FD1, FD2, FD3, and FD4 original/corrected packages, frozen expectations, exact reports, manifests, sources, and historical provenance byte-for-byte unchanged. Reuse an existing sample or spectrum only when exact package identity, manifest digest, source table/key, coordinate/support, preprocessing, window, and TensorSpace provenance match. Read-only derivations are not fresh TensorSpace executions and must be reported as such.

## 2. Preregistered coordinate and representation rules

- Numerical coordinate `n` is an integer eligible-observation ordinal with unit spacing; analysis origin is the first declared sample (`n=0`). Report frequency as cycles/observation and phase relative to that origin. Keep dates, scheduled-session ordinal, physical file row, eligible coordinate, availability and source identity in a separate mapping.
- `N` is the count of finite, contiguous samples in the exact analysis support. Gaps are not imputed, bridged, or compressed within that support. A source mapping with a gap is excluded or divided into a separately identified support before selection; no `N` is inferred from dates.
- For trailing MA-m, use exactly `m−1` preceding eligible values as warm-up: actual source observations for accepted observed cohorts, and exact formula evaluations at preceding integer coordinates for analytical synthetic fixtures. Warm-up does not enter `N` or metric denominators. Do not use future values, circular wraparound, or synthetic padding.
- Preserve `P` (original), optional `S` (transformed), `D` (removed level/trend), `R=S−D`, `w`, `W=wR`, full complex `X`, selection and reconstruction arrays independently. Each carries units, support, coordinate map, transform/window/trend identity, warm-up, availability, and source digest.
- Apply preprocessing on the declared matched support: `none: D=0`; `mean: D[n]=mean(S)`; `linear: D[n]=a+b(n−(N−1)/2)` where `a` is centered-coordinate OLS intercept and `b` is slope. Preserve fitted coefficients and `D` samples. No outcome-selected detrending.
- Windows are exact length `N`: rectangular, periodic Hann and periodic Hamming. Window convention is explicit `Periodic`; do not rely on `WindowFunction` defaults. Retain the rectangular control.
- DFT is unnormalized forward, inverse normalization `1/N`; full spectrum reconstructed by real conjugate symmetry. Keep DC and Nyquist treatment explicit. Never use coherent-gain-corrected amplitude as an inverse coefficient.
- Zero padding is prohibited in the primary configuration inventory. Any later visualization-only interpolation must be separately labeled and cannot be used for selection, resolution, or metric denominators.

## 3. Exact proposed fixture inventory

The inventory reuses accepted deterministic mathematical definitions; it does not create source files during FD5.0. Cxx definitions are from accepted FD1 `EXPECTATIONS_V1.md`; Axx definitions from accepted FD4 `EXPECTATIONS_V1.md`. `ε=2⁻⁵²`. All trigonometric formula inputs use binary64 and the exact definitions and parameter values below. The implementation must first verify source protocol blobs and the appropriate accepted evidence associations.

| ID | N | Exact signal/control definition | Research role |
|---|---:|---|---|
| C01 | 16 | `x[n]=0` | Zero-energy and zero-selection handling. |
| C02 | 15 | `x[n]=3` | DC-only, odd length/no Nyquist. |
| C03 | 16 | `x[n]=2 cos(2π·3n/16)` | Bin-centered known single component. |
| C05 | 40 | `x[n]=3 cos(2π·2n/40+0.37)` | Phase/origin and component coefficient control. |
| C06 | 16 | `x[n]=(−1)^n` | Even-N Nyquist endpoint and conjugate handling. |
| C07 | 40 | `x[n]=100+4 sin(2πn/20)+1.5 sin(2πn/4)` | Mixed frequencies, DC, phase and component energy. |
| C08 | 16 | `x[n]=1` at `n=3`, otherwise `0` | Local disturbance and broadband finite-window response. |
| C09 | 32 | `x[n]=cos(2π·2.5n/32)` | Off-bin tone; physical frequency is `2.5/32`, not nearest-bin frequency. |
| A01 | 64 | `L=4`; `P1=1.2 cos(2πn/8+0.20)`; `P2=0.7 cos(2π(5.25/64)n−0.35)`; other components zero | Mixed bin-centered/off-bin components plus level. |
| A04a | 64 | `P1=cos(2π(3.25/64)n+0.25)`; `P2=0.5 cos(2πn/4−0.30)`; impulse `+2` at `n=0` | Beginning endpoint disturbance. |
| A04b | 64 | Same periodic terms as A04a; impulse `−2` at `n=32` | Interior disturbance control. |
| A04c | 64 | Same periodic terms as A04a; impulse `+2` at `n=63` | Latest endpoint disturbance. |
| A05 | 128 | `L=4`; `T=−0.012n`; `P1=0.9 cos(2πn/16+0.15)`; plus deterministic `R[n]` below | Trend, level, periodic and irregular mixture. |
| A07 | 128 | `R[n]` only | Irregular deterministic component without designated periodic target. |
| A08 | 64 | `L=4`; `T=−0.020n`; no periodic component | Level/trend separation and detrending sensitivity. |
| A09 | 64 | `T=+0.020n`; `P1=cos(2πn/96+0.30)` | Partial-cycle long period. |
| A09b | 128 | Same formula and origin as A09 at `N=128` | Same physical frequency/trend at a second window length; first 64 observations exactly match A09. |
| A10 | 64 | `L=4`; all other components zero | Constant-level/taper endpoint control. |

For Axx, `R[n]=0.22 sin(2πn√2/17+0.23)+0.13 cos(2πn√3/11−0.41)+0.09(((5n mod 13)−6)/6)` for all integer `n`. Axx signals are sums of the listed level, trend, individual periodic components, irregular component, and separately declared impulse; absent terms are exactly zero. Axx `T(s)=s·n` follows the accepted FD4 origin `o=0`. Accepted analytical definitions and supporting evidence take precedence over this synopsis if a transcription check finds any discrepancy; that discrepancy blocks freeze rather than editing accepted files.

**Accepted source-fixture cohort:** L10, L11, L12 and L13, baseline eligible source coordinates 400–431 inclusive (`N=32`), exact accepted source rows/dates/availability, accepted fixture and source-manifest digests, CP2.4 source association, and historical warm-up. Include both Identity and trailing MA-5; MA-5 requires the actual four preceding eligible values at 396–399. Use observed combined values only; do not infer component attribution. Preserve the accepted family labels (L10 trend+periodic; L11 periodic+irregular; L12 trend+periodic+irregular+impulses; L13 fixed-level+irregular) as metadata from the accepted source association, not as decompositions reconstructed from rounded observations. These eight source/method configurations are read-only input cohorts; no source fixture changes are allowed.

The accepted FD4 V1 fixture associations to verify are:

| Fixture | Source CSV SHA-256 | Dataset/source identity | Segmented manifest identity | Segmented manifest SHA-256 |
|---|---|---|---|---|
| L10 | `898b8c0b7346ee70b851336f67af0ca428d92a0689e6695fb2c5c36ac32b21c1` | `aetherion.a1.historical-import.v1:d486b370fa8064cdd69a51171149423c235d23100f4448d256316efe67a5ed18` | `aetherion.a2.segmented-manifest.v1:faccfdf8f7a36ec4281323435bb2df0a0dc02c4826c2435e931ccc10d56daa3f` | `e42a87fffeb633867776ad855ffb4c947fe68b72fb4208747d637322291ad301` |
| L11 | `ad3413a6962af02dcf6853237376f268153adaeca706578a309e73c3d0e526be` | `aetherion.a1.historical-import.v1:dcaea9d02e9e14f081ccb16b98143fd08a036ac0f354c44eef243e388cd3ff27` | `aetherion.a2.segmented-manifest.v1:df0d509fb8208bee00bb98d4547ac836b166b06f97bf3401d4bb7104b1301305` | `d6598f494404685a824025f037df84a905eb2dfc890bebd5e2796bcc5974937c` |
| L12 | `0ad97b52fa9cf508883c7a286e3808469e82b28a033cba87c53e1beb7e23583c` | `aetherion.a1.historical-import.v1:ed9fce4569802037515d8065bed0a08f2e8afc427851aa51bc0e563e4f480e5d` | `aetherion.a2.segmented-manifest.v1:fdedf30fae1cc3f6623354c38f5d7b1199104690ed9324959021cb94453733e2` | `597160da503bc84d778760bf95b3c5400b633671ab210988cee11def5d81abaa` |
| L13 | `70613003243a66dfe36ce9edd3dd00368c305e1bde6f7b8311949e6cb8557469` | `aetherion.a1.historical-import.v1:88e8d80edb0ad3b2e5da2776747579020ae72ea95cafd28646e15b726400601a` | `aetherion.a2.segmented-manifest.v1:78a8fb7f1e5d71a60289d811b29ce2a1721641af1f687c5345674e6e925bcf3d` | `ae41281e155d359d2d1852f54fe0786951fbb2d03ffece93c099609fe3c60882` |

These are references to accepted FD4 V1 source associations. FD5 must also verify the accepted corrected FD4 primary/supplement package identities and exact report associations before any later use; the source associations above do not replace that prerequisite gate.

Before any later FD5 execution, verify the following accepted evidence package identities and raw manifest digests, then verify the exact report-copy path/bytes/digest/length in the current A2 decision log and roadmap. Package-only verification is not a fresh prerequisite campaign.

| Accepted evidence | Package identity | Raw manifest SHA-256 | Accepted report copy |
|---|---|---|---|
| CP2.4 R1 | `aetherion.a2.long-history-cp2-4-cross-family-synthesis.v1:bff16e73febd84bab6fdddbe34c5823620b0f48fcd09467cc253fdf0ec8baaad` | `23d1d738a724a1b5de4e156cf8bc97430f5936e9caf5063246164066d84a05c1` | `docs/evidence/A2_1_2_2A_3_3_CP2_4/A2_1_2_2A_3_3_CP2_4_CROSS_FAMILY_SYNTHESIS_R1.md` |
| FD1 accepted R1 | `aetherion.a2.fd1.fft-mathematical-controls.v1:9c128cd6c523beda4ea840477927b5ed33769aa4e3f1bde513544bf4884034f2` | `0222f07ebe490fc9833a26649ec00cdcf03c3a6b87e77777ea61aff8fa7260f2` | `docs/evidence/FD1/FD1_SCIENTIFIC_REPORT_R1.md` |
| FD2 accepted corrected R1 | `aetherion.a2.fd2.smoothing-spectral-preservation.v1:11eb7799fc21c57e18baea25e9886d9c77f49704568df56fdf3fff2e1d038708` | `be580f67d8656acaa182823adc0c8992d8fc69888c88596e66bcad2c3608139b` | `docs/evidence/FD2/FD2_SCIENTIFIC_REPORT_R1_CORRECTED.md` |
| FD3 accepted corrected R2 | `aetherion.a2.fd3.finite-window-spectral-leakage-corrected.v2:0b77a8e4b0ed7a3562f06f4530d0c702a4ef7306dd2bf29d7d7b1ed1dfee8e3c` | `7c0a792f827dcbe65afe37e96bb7ed6061f1087f6ab67153d4591eb4c674a444` | `docs/evidence/FD3/FD3_SCIENTIFIC_REPORT_R2.md` |
| FD3 accepted fixed-frequency supplement | `aetherion.a2.fd3.fixed-frequency-resolution-supplement.v1:bc1f9491be161dc99fcfb31c7537c68292ca4753acfa4f8f32e21b25ddb17025` | `75be083a1a4ceea1a0e44a960f3365473a07500778ab81d43c35a67b495b533d` | `docs/evidence/FD3/SUPPLEMENTAL_FIXED_FREQUENCY_RESOLUTION_R1.md` |
| FD4 accepted corrected primary | `aetherion.a2.fd4.final-review-corrections.v1:fad2367a1b85e1fff3a76ed016b1fe5776524cef64aa7096f29740eef804afa1` | `e8db810cf7142c0e050a8906d1deaa1296d1bcd845bfc2ee65cb78bd4c2f7ab2` | `docs/evidence/FD4/FD4_SCIENTIFIC_REPORT_R2_CORRECTED.md` |
| FD4 accepted long-period supplement | `aetherion.a2.fd4.long-period-supplement.v1:5e8ec4db95494c1c5ed96025369550c0372a6c8badb32372c6b523790547bb97` | `d501422b5ba266645f27516dedaccea3296b5db512ad50cfbe8e18c3c675ee6a` | `docs/evidence/FD4/FD4_LONG_PERIOD_SUPPLEMENT_R1.md` |
| FD4 accepted corrected long-period supplement | `aetherion.a2.fd4.long-period-final-review-corrections.v1:2ba27eb30a2960ae4f3ec86b7745d89d8c8a9240cc9440b3beb914c37950711f` | `85ac91f31193038c1c0eadd05918f6fa17169ac240c228c2a1ce2988578ebb76` | `docs/evidence/FD4/FD4_LONG_PERIOD_SUPPLEMENT_R2_CORRECTED.md` |

FD4's original primary package is also preserved (`aetherion.a2.fd4.mixed-irregular-signal-analysis.v1:a3d8d5cb622612c831e856e5a2ffad3abb558143abaf0fed1d8cb07ac4343d6c`, manifest `885d2a82c8fac226ce6a5d189a4926eed3417a0db943dbf9541d4b1c367ab76c`, report `docs/evidence/FD4/FD4_SCIENTIFIC_REPORT_R1.md`). The FD4 original primary/supplement, correction overlays, and all report copies remain separate immutable evidence; the table above does not supersede their preservation checks.

Total proposed signal cases: **19 analytical definitions** (the 18 G0 reference definitions plus the additional A02 G2 control) and **four accepted source-fixture windows**. No other fixture is authorized by this draft.

## 4. Exact configuration and reconstruction-output inventory

Each canonical analysis configuration key is the ordered tuple `(fixture/source identity, support identity and coordinate origin, transform and warm-up, removed-component method, discovery taper, selector ID and parameters)`. A direct-known frequency list is selector input/provenance, never a reconstruction-method dimension. RM/RT method branches do not create analysis configurations. A forward-spectrum evaluation is keyed only by spectrum input representation, support, detrending and taper plus estimator convention; it is reused across selectors and reconstruction methods. A selector result is keyed by spectrum-evaluation key plus selector ID/parameters (or the explicit direct-known selector input). A method output is keyed by configuration, selector result, RM method and RT target. RT4 is a separately keyed derived comparison; cohort membership is a separate `(cohort, canonical configuration/output key)` relation, so reused rows are not duplicated.

Canonical IDs below are stable short forms for that tuple: `AC/<first-enumerating-group>/<fixture>/<variant>`. The group segment records first enumeration only; it is not a tuple dimension. When a later cohort contains an identical tuple, it references the original canonical ID rather than minting a group-specific alias. The group table gives every tuple field not encoded in `<variant>`: G0 uses native full support, Identity, `D=0`, rectangular, CS0; G1 uses native full support, Identity, `D=0`, stated taper, CS0; G2 uses native full support, Identity, rectangular, CS0, with the named removal; G3 uses native full support, stated MA, `D=0`, rectangular, CS0; G4 uses source coordinates 400–431, stated transform, `D=0`, rectangular, CS0; G5 uses native full support, Identity, `D=0`, rectangular, stated selector; G6 direct-known keys use native full support, Identity, `D=0`, no discovery window, direct-known selector; G7 uses A09 source coordinates 1–64, Identity, `D=0`, stated taper, CS0; G8 uses native full support, Identity, `D=0`, periodic Hann, stated selector, except its direct-known A01 reference, which has no discovery window; G9 uses native full support, stated MA, `D=0`, rectangular, stated CS1. For each fixture the support has the exact N and coordinate mapping defined in §3; these short IDs expand to the full ordered tuple and are the canonical enumeration, not run or method IDs.

| Group | New unique configurations | Exact expansion and reuse |
|---|---:|---|
| G0 — rectangular CS0 reference | 18 | C01, C02, C03, C05, C06, C07, C08, C09, A01, A04a, A04b, A04c, A05, A07, A08, A09, A09b, A10; Identity, `D=0`, rectangular, CS0. Add RM3 intercept-only RT2 on A10. For matched G2 baselines C07/A09/A10, add RM2→RT3 and RM3→RT3; these are method outputs on existing keys, not new configurations. |
| G1 — taper controls | 12 | C03, C08, C09, A04c, A09, A10 × periodic Hann/Hamming; Identity, `D=0`, CS0. Rectangular comparisons reuse G0. |
| G2 — detrending and matched baseline | 9 | Add A02 Identity/`D=0`/rectangular/CS0 baseline (one). For C07, A02, A09 and A10 add mean-removal and linear-OLS configurations (eight), all Identity, rectangular, CS0. A02 is `N=64`, `T=+0.020n`, P1 `(1.2,1/8,0.20)`, P2 `(0.7,5.25/64,−0.35)`. No-removal, mean and linear versions use identical support, selector, full-spectrum RM1/RM2 controls, and RM3 frequency lists. Emit RM1→RT1, RM2→RT2/RT3 and RM3→RT2/RT3 for all three preprocessing states; with `D=0`, RT3 equals the original signal and is retained as a distinct matched output. |
| G3 — causal smoothing controls | 15 | C03, C07, C09, A09, A10 × MA-2/3/5; formula-derived `m−1` warm-up; `D=0`, rectangular, CS0. Identity controls reuse G0. |
| G4 — accepted fixture controls | 8 | L10–L13 at eligible source coordinates 400–431; each Identity and trailing MA-5; actual four-row MA-5 warm-up; `D=0`, rectangular, CS0. |
| G5 — component-selection controls | 35 | C03, C07, C08, C09, A01, A09: CS1 K=1/K=2 (12); CS2 DC-excluded `0<f≤2/N` (6); CS3 interior-energy targets 0.90/0.99 (12); CS4 known-bin requests on C03, C07, A04a, A01, C09 (5). All Identity, `D=0`, rectangular. C09 is the all-off-bin CS4 availability control; its empty selection is not snapped to a bin. |
| G6 — RM3 frequency-source controls | 4 new | Add direct-known selector configurations C03 `{3/16}`, C07 `{1/20,1/4}`, C09 `{2.5/32}`, A09 `{1/96}` with no discovery window or forward spectrum. Their CS1 FFT-bin lists are the existing G5 configurations C03/K1, C07/K2, C09/K1, A09/K1; attach RM3 outputs to those canonical keys rather than creating duplicate configurations. |
| G7 — shifted endpoint control | 2 | A09 coordinates 1–64, Identity, `D=0`, CS0, once rectangular and once periodic Hann; compare coordinates 0–63 under same window, retaining absolute source coordinates and expected phase rotation. |
| G8 — taper-guided RM3 selection (F4) | 7 | Add C09/A01/A09 × periodic Hann × CS1 K=1/K=2 (six); add A01 direct-known RM3 reference (one, no discovery window/spectrum). Rectangular CS1 rows reuse G5; C09/A09 known references and rectangular CS1 K=1 RM3 branches reuse G6. |
| G9 — smoothed Top-K reconstruction (F5) | 12 | A01/A09 × MA-2/3/5 × CS1 K=1/K=2; `D=0`, rectangular, formula-defined causal warm-up, exact common output support. Identity rows reuse G5; corresponding RM2/RM3 outputs reuse G5/G6/G8. |
| **Total unique canonical configurations** | **122** | 18+12+9+15+8+35+4+2+7+12. G6's four CS1 aliases are reused G5 keys, not new configurations. No full Cartesian product or post-outcome additions. |

### Canonical configuration-key enumeration (F6)

The following finite expansions enumerate all and only the 122 canonical IDs; cross-products are limited to the exact sets stated here. Each ID expands to the ordered tuple defined above.

| Group | Exact canonical ID expansion |
|---|---|
| G0 | `AC/G0/{C01,C02,C03,C05,C06,C07,C08,C09,A01,A04a,A04b,A04c,A05,A07,A08,A09,A09b,A10}/CS0` (18) |
| G1 | `AC/G1/{C03,C08,C09,A04c,A09,A10}/{PER-HANN,PER-HAMM}/CS0` (12) |
| G2 | `AC/G2/A02/CS0`; `AC/G2/{C07,A02,A09,A10}/{D-MEAN,D-LINEAR}/CS0` (9 total) |
| G3 | `AC/G3/{C03,C07,C09,A09,A10}/{MA2,MA3,MA5}/CS0` (15) |
| G4 | `AC/G4/{L10,L11,L12,L13}/{IDENTITY,MA5}/CS0` (8) |
| G5 | `AC/G5/{C03,C07,C08,C09,A01,A09}/{CS1-K1,CS1-K2}`; `AC/G5/{C03,C07,C08,C09,A01,A09}/CS2-DCEX-0-2OVER-N`; `AC/G5/{C03,C07,C08,C09,A01,A09}/{CS3-Q90,CS3-Q99}`; `AC/G5/{C03,C07,A04a,A01,C09}/CS4-KNOWN` (35) |
| G6 | New (window `NONE`): `AC/G6/{C03,C07,C09,A09}/DIRECT-KNOWN` (4). Reused keys: `AC/G5/C03/CS1-K1`, `AC/G5/C07/CS1-K2`, `AC/G5/C09/CS1-K1`, `AC/G5/A09/CS1-K1` (zero new keys). |
| G7 | `AC/G7/A09/{RECT,PER-HANN}/CS0` (2; each support is absolute source coordinates 1–64) |
| G8 | `AC/G8/{C09,A01,A09}/{CS1-K1,CS1-K2}` (periodic Hann); `AC/G8/A01/DIRECT-KNOWN` (window `NONE`) (7) |
| G9 | `AC/G9/{A01,A09}/{MA2,MA3,MA5}/{CS1-K1,CS1-K2}` (12) |

For `DIRECT-KNOWN`, the selector parameter is the exact fixture-declared frequency list: C03 `{3/16}`, C07 `{1/20,1/4}`, C09 `{2.5/32}`, A09 `{1/96}`, and A01 `{1/8,5.25/64}`. CS4 uses its explicit requested-component list above. Thus adding RM3 to a G5 CS1 key or adding RM2/RM3 RT3 branches to a G0 key adds method-output keys, not analysis-configuration keys.

### Independent inventory dimensions

| Inventory | Exact count | Deduplication rule |
|---|---:|---|
| Unique analysis configurations | 122 | Canonical IDs above; methods and cohort membership excluded. |
| Unique forward spectrum evaluations | 71 | Unique input representation/support/detrend/taper/estimator key; selectors and RM/RT branches reuse the spectrum. Group increments: G0 18, G1 12, G2 9, G3 15, G4 8, G5 0, G6 0, G7 2, G8 1 (A01 Hann; C09/A09 Hann reuse G1), G9 6. |
| Unique selector results | 122 | One per canonical configuration. G6's four CS1 selector results alias G5; its four direct-known selectors are new. Direct-known is recorded as a selector result, not a forward spectrum. |
| Unique reconstruction method outputs | 262 | Method/target keys in the next matrix; added RM branches do not add configurations. |
| Derived RT4 comparison records | 262 | One explicit available/unavailable/not-applicable record per method output; not reconstruction methods. |
| Cohort memberships | Not a configuration or output count | Separate keyed relations; reused G0/G5/G6 configurations and outputs may belong to multiple matched cohorts without duplicate records. |

Explicit reuse and cohort links: G1 rectangular controls point to the six matching G0 keys; G2's no-removal C07/A09/A10 states point to G0 while A02 no-removal and all mean/linear states use G2 keys; G3 Identity controls point to the five matching G0 keys. G6's CS1 branches alias G5 keys C03/K1, C07/K2, C09/K1 and A09/K1; its direct-known keys remain new. G8's rectangular CS1 cohort uses the six G5 keys for C09/A01/A09 × K1/K2, and four already-counted RM3 outputs from G6 are reused (C09/A09 direct-known and rectangular K1); periodic-Hann C09/A09 spectrum evaluations reuse G1, while A01/Hann is the one new spectrum. G9's Identity cohort uses the four G5 keys for A01/A09 × K1/K2, and its eight Identity method outputs reuse G5/G6/G8. Each link is a separately keyed membership/reference; it does not duplicate its canonical configuration, forward spectrum, selector result, or method output.

### Group-to-method-to-target matrix

Each count is a unique method output, not a configuration count. RM1 outputs target `W` (and only RT1); RM2 outputs target `R` (RT2) and may additionally produce RT3 when `D` is explicit; RM3 outputs target `Rhat` (RT2) and may additionally produce RT3 after the one-time `D` restoration. RT4 is a comparison record, never a new reconstruction method.

| Group | Method / target | Unique method outputs | RT4 handling |
|---|---|---:|---|
| G0 | RM1→RT1 `W` (rectangular means `W=R`); RM2→RT2 `R`; RM3→RT2 `Rhat` for A10 intercept-only; plus RM2→RT3 and RM3→RT3 for C07/A09/A10 (`D=0`). | 43 | 43 available against matched `P`. C07/A09 RM3 RT2 branches are counted in G6, not duplicated here. |
| G1 | RM1→RT1 `W` | 12 | 12 `not_applicable_tapered_domain`; RM2→RT2 is the unchanged `R` result shared from G0, not duplicated. |
| G2 | A02 baseline: RM1→RT1, RM2→RT2/RT3, RM3→RT2/RT3. Eight mean/linear configurations: RM1→RT1; RM2→RT2/RT3; RM3→RT2/RT3. The matched no-removal keys for C07/A09/A10 are G0 cohort members; their RM2/RM3 RT3 branches are counted in G0. | 45 | 21 available for the nine G2 configurations (five A02 baseline, 16 restored mean/linear RT3); 24 mean/linear residual outputs are `unavailable_incompatible_domain` against `P`. G2 cohort comparisons have the same five output targets in all no-removal/mean/linear states. |
| G3 | RM1→RT1 `W=R`; RM2→RT2 `R` | 30 | 30 transformed/original discrepancy records against `P`; never inversion/recovery. |
| G4 | RM1→RT1 `W=R`; RM2→RT2 `R` | 16 | 16 on accepted matched source support; Identity is reconstruction-vs-original, MA-5 is discrepancy only. |
| G5 | RM1→RT1 and RM2→RT2 for each CS1–CS4 result | 70 | 70 available on matched Identity support. C09 CS4 coverage is `unavailable` with zero selected bins, while the empty-set RM1/RM2 reconstructions are well-defined and remain separately status-keyed outputs. |
| G6 | RM3→RT2 for four direct-known and four reused CS1 frequency-list results | 8 | 8 available against `P`. The CS1 selector configurations are reused from G5; RM3 outputs are distinct method branches. RT1/RT3 are not applicable here. |
| G7 | RM1→RT1 on each shifted window; RM2→RT2 once on the rectangular shifted support | 3 | Two available for rectangular outputs; Hann RT1 is `not_applicable_tapered_domain`. Hann RM2 shares the rectangular shifted-support output. |
| G8 (F4) | RM3→RT2, selected from rectangular/Hann spectra then fitted on identical untapered `R`, plus direct-known RM3→RT2 | 11 new | F4 cohort has 15 outputs; four are reused from G6. Eleven new outputs are RT4-compatible. |
| G9 (F5) | RM2→RT2 selected inverse in each `S` domain; RM3→RT2 fit to selected frequencies in that same untapered `S` | 24 new | F5 cohort has 32 outputs; eight Identity outputs are reused from G5/G6/G8. Twenty-four new outputs are RT4 discrepancy comparisons. |
| **Total** | **RT1=99; RT2=139; RT3=24** | **262** | **225 available RT4 comparisons; 37 explicit unavailable/not-applicable statuses.** |

The RT4 status partition is **225 available + 24 `unavailable_incompatible_domain` + 13 `not_applicable_tapered_domain` = 262**. The unavailable G2 outputs are the three un-restored RT1/RT2 outputs for each of the eight mean/linear configurations; the not-applicable outputs are 12 tapered G1 outputs and one Hann G7 RT1 output. The six added G0 RT3 outputs are available because `D=0` and `S=P`. Every method output is represented in the status inventory. No tapered-domain value is relabeled as an original-domain reconstruction.

No-removal/mean-removal/linear-OLS comparisons across C07, A02, A09 and A10 share `N`, exact support, transform, rectangular discovery window, CS0 and the same five target branches: RM1→RT1, RM2→RT2/RT3, RM3→RT2/RT3. The no-removal G0 keys for C07/A09/A10 have explicit RM2/RM3 RT3 outputs; C07/A09 RM3 RT2 use existing G6 outputs, and A10 RM3 RT2 is the existing G0 intercept-only output. A02 no-removal is the G2 baseline. Mean/linear G2 residual RT1/RT2 outputs remain explicitly incompatible for RT4 against `P`; restored RT3 outputs are comparable. The frequency sets are `{1/20,1/4}`, `{1/8,5.25/64}`, `{1/96}`, and empty/intercept-only, respectively; frequencies 0 or 0.5 are not RM3 frequencies and remain covered by RM1/RM2.

**Inventory reconciliation:** unique canonical analysis configurations are `18+12+9+15+8+35+4+2+7+12=122`. Unique forward spectrum evaluations are `18+12+9+15+8+0+0+2+1+6=71`. Unique selector results are 122. Unique method outputs are `43+12+45+30+16+70+8+3+11+24=262`. RT1/RT2/RT3 counts are `99/139/24`; RT4 statuses are `225/24/13` for available/unavailable/not-applicable. G6 CS1 selector configurations and G8/G9 matched cohort configurations are reused as enumerated above; reused results/memberships are not duplicated.

## 5. Selection, frequency provenance and reconstruction procedure

Preserve full complex coefficients before ranking. Candidates are real-signal conjugate-paired groups; DC and even-N Nyquist are singleton real terms. CS0 selects all. CS1 ranks by descending one-sided amplitude, tie by lower positive bin. CS2 applies its closed interval. CS3 chooses the shortest energy-ranked prefix reaching `q`. CS1–CS3 exclude DC/Nyquist by default while full energy accounting retains them. Zero padding is never used for selection or resolution.

### CS4 partial known-bin coverage (F3)

Each CS4 result records (1) `requestedKnownComponents` with fixture-declared component IDs, exact frequency and support; (2) `exactlyRepresentableComponents` whose rational `f` equals a unique eligible FFT bin `k/N`; (3) `selectedComponents` with exact bin/pair key; (4) `unrepresentedOffBinComponents`; and (5) `coverageStatus`=`complete`, `partial`, or `unavailable`. Complete means every nonempty requested component set is exactly representable and selected; partial means at least one component is selected and at least one requested component is unrepresented or numerically ineligible; unavailable means none is selected, including an all-off-bin request or an empty/all-zero eligible spectrum. An empty request is an invalid configuration, not `unavailable`. Off-bin frequencies are never rounded or snapped. Record requested, exactly representable, selected and unrepresented counts/IDs, with explicit numerator and denominator for the selected/requested ratio. C03/C07 exercise complete coverage; A01/A04a exercise partial coverage; C09 is an explicit unavailable all-off-bin control. A partial set is a valid synthetic control but is not described as full known-signal recovery. CS4 remains prohibited for arbitrary observations and forecasts. Direct-known off-bin RM3 fits remain a separate G6/G8 method input, never a CS4 FFT-bin selection.

The requested designated periodic-component sets are C03 `{3/16}`; C07 `{1/20,1/4}` (DC is not a requested periodic component); A01 `{1/8,5.25/64}`; A04a `{3.25/64,1/4}` (the impulse is not a designated periodic component); and C09 `{2.5/32}`. These exact requests produce complete coverage for C03/C07, partial coverage for A01/A04a, and unavailable coverage for C09.

For all selectors store exact rational frequency when available, source type (`fft_bin`, `direct_known`, or `CS1_from_window`), source spectrum/configuration key, candidate ordering, selected and omitted reasons, and support. Candidate magnitude `≤τX=64 ε N max(1,Σ|x[n]|)` is numerically unresolved (not statistically insignificant); phase is unavailable. Invalid parameters, duplicate or unpaired bins, non-finite data, zero eligible energy, empty candidates, and insufficient K receive the explicit status/reason described in the architecture and metric contracts.

### RM1/RM2/RM3 and track application

RM1 and RM2 use the full complex inverse convention `1/N`, positive exponential, conjugate expansion, and single-count DC/Nyquist. Record full input identity, imaginary residual, output representation and exact target. RM1 operates on `W` and only feeds RT1; RM2 operates on untapered `R` and feeds RT2 or RT3. For RT3, add the recorded `D[n]` exactly once after RM2/RM3; never add a fitted intercept twice. No pointwise inverse tapering or endpoint division is allowed.

RM3 is unweighted harmonic least squares on the same untapered residual `R` and exact support, regardless of the window used to discover frequencies. The current TensorSpace fitter's normalized design uses `ε=2⁻⁵²`, numerical-rank threshold `max(N,p)·ε·σmax`, and condition number `κ=σmax/σmin`. Require full rank and use `IllConditioningPolicy.Reject`; reject if `κ>1/√ε=67,108,864` (strict `>`). Record `σmax`, `σmin`, `κ`, rank, parameter count, tolerance and failure code. Do not use `AllowWithWarning`, regularization, or post-outcome threshold adjustment. RM3 has an intercept for DC and accepts distinct interior frequencies only; Nyquist requests are explicitly unsupported, not silently omitted. Fit parameters, selected-frequency provenance and reconstruction metrics are separate output records.

### F4 — taper-guided frequency selection and harmonic refit

For C09, A01 and A09, compare CS1 K=1 and K=2 selection from rectangular and periodic-Hann spectra using identical settings and support. Rectangular choices reuse G5; periodic-Hann selector configurations are G8. For each discovery condition, pass the selected frequency list and provenance to RM3; fit against the identical untapered `R`, never `W`. Preserve three separate stages: spectrum/candidates/selection, RM3 fit input and conditioning, and RT2 reconstruction/evaluation. A Hann-guided frequency is not fit to tapered values.

The direct-known RM3 reference lists are C09 `{2.5/32}`, A01 `{1/8,5.25/64}`, and A09 `{1/96}`. C09/A09 direct-known and their rectangular CS1 K=1 fits are already present in G6; A01 direct-known is the seventh new G8 configuration. Rectangular CS1 K=1/K=2 outputs attach to G5/G6 without duplicate analysis configurations. Off-bin direct frequencies remain direct-frequency fits; never claim nearest-bin recovery. F4 contains 15 total RM3 comparison outputs (four reused from G6 and eleven newly counted in G8) and makes no claim that taper-guided selection improves fit.

### F5 — smoothing with selected components

For A01 and A09, compare Identity, trailing MA-2, MA-3 and MA-5 with same support, CS1 K=1/K=2, `D=0`, rectangular spectrum and metric policies. Reuse four Identity configurations from G5 and add exactly 12 smoothed configurations in G9. Formula-defined causal warm-up is evaluated at the preceding `m−1` integer coordinates; output coordinates remain `0..N−1`. For each transformation evaluate selected RM2/RT2 and RM3/RT2 reconstruction against the corresponding transformed `S` separately from RT4 comparisons against original `P`. Reuse eight Identity method outputs already present under G5/G6/G8; the 12 new configurations contribute 24 new RM2/RM3 outputs. RT4 for smoothed input is transformed/original discrepancy, never an inverse transform or original-domain recovery. Do not infer forecast performance or name a universal winner.

### FD5.0-R1/R2 architectural-review resolutions

- **F1 — output inventory:** The matrix above explicitly assigns methods/targets, counts outputs separately from configurations, identifies RT4 availability, and lists non-emitted/not-applicable combinations. Tapered RT1 values are never presented as original-domain estimates.
- **F2 — A02 baseline:** G2 has the A02 no-removal CS0 baseline and matched mean/linear configurations. RM1→RT1, RM2→RT2/RT3 and RM3→RT2/RT3 share support and frequency lists; `D=0` RT3 outputs are retained for matched comparison.
- **F3 — CS4 coverage:** Requested, exact-bin, selected and unrepresented components and complete/partial/unavailable status are recorded. C03/C07 are complete, A01/A04a partial, and C09 all-off-bin/unavailable; no snapping occurs. Off-bin known references use separate direct-frequency RM3 branches.
- **F4 — taper-guided refit:** Rectangular and periodic-Hann CS1 K=1/K=2 selections are compared on C09/A01/A09, then fit by RM3 to identical untapered residuals. Frequency discovery, fit diagnostics and RT2 evaluation remain separate; exact-known RM3 references are retained.
- **F5 — selected-component smoothing:** A01/A09 compare Identity and trailing MA-2/3/5 with matched support, selector, detrending and taper policies. Transformed-domain output and original-domain discrepancy remain separate; causal warm-up is fixture/formula defined.
- **F6 — canonical configuration identity:** The canonical tuple excludes RM/RT branches and separates configuration, spectrum, selector result, method output, RT4 comparison and cohort-membership keys. Four G6 CS1 configurations are the exact G5 keys; G6 adds only four direct-known configurations. The complete G0–G9 canonical enumeration is above.
- **F7 — matched RT3 baselines:** Added RM2→RT3 and RM3→RT3 for no-removal C07/A09/A10. These are distinct output target records on existing `D=0` keys and align to G2 mean/linear branches.
- **Turning-point objective:** Maximize valid match cardinality, then minimize total absolute displacement, then lexicographically tie-break by earlier target/reconstructed coordinate pairs; the one-observation tolerance remains inclusive.

The R2 reconciliation has **122 unique analysis configurations**, **71 unique forward spectrum evaluations**, **122 unique selector results**, **262 unique method outputs** (`RT1=99`, `RT2=139`, `RT3=24`), and **262 derived RT4 records** (225 available, 24 unavailable, 13 not applicable). These are independent inventories; cohort memberships and reused records are not extra records.

## 6. Required artifacts, schemas and provenance

Proposed manifest schema ID is `aetherion.a2.fd5.reconstruction-study.v1`, version `1`, with candidate package `Aetherion/research/fd5/results-r1/analysis_manifest.v1.json` and report copy `Aetherion/docs/evidence/FD5/FD5_SCIENTIFIC_REPORT_R1.md`. These identifiers and paths require approval and are not frozen. The exact proposed artifact set is `study_configurations.csv.gz` (122 unique configuration rows), `representation_samples.csv.gz`, `spectral_coefficients.csv.gz`, `selection_components.csv.gz`, `reconstruction_samples.csv.gz`, `metric_results.csv.gz`, `fit_diagnostics.csv.gz`, `fixture_provenance.csv.gz`, `numeric_validation.csv.gz`, plus manifest-bound deterministic SVGs. Every table uses stable ordered keys, strict typed fields, finite numbers only, UTF-8/LF decoded text, invariant numeric formatting, and `\N` nulls. Counts for variable-length tables are derived from keyed inventory and pinned in the manifest; missing/extra records or files fail verification. Exact headers and chart inventory require architectural approval before freeze.

The manifest binds: protocol Git blob/hash and explicit freeze revision; all accepted prerequisite identities and raw manifest digests; exact accepted report paths/digests/byte counts; fixture source checksums and row/mapping identities; TensorSpace package and historical source revision; implementation revision; software/dependency versions; configuration and representation inventories; table/chart raw/decoded content hashes and lengths; derived metrics and validation counts; and exact report-copy bytes/path. Operational paths and timestamps do not enter scientific identity. Package-only verification cannot claim fresh historical prerequisite validation; accepted-complete mode separately enforces approved repository report associations.

Do not create a FD5 evidence package, schemas, fixtures, or charts in FD5.0. The artifact outline is a proposal only.

## 7. Mandatory controls, cohorts and comparisons

1. **Mathematical controls:** zero, constant/DC, odd/even lengths, interior bin-centered tone, arbitrary phase, Nyquist, mixed-tone, impulse, and off-bin single tone; full-spectrum reconstruction control for every applicable case.
2. **Selection controls:** known sparse mixtures, equal-amplitude ties, selection at K below/equal/above candidate count, CS3 threshold crossing, zero eligible energy, DC-only, Nyquist-only and all-zero signals, and direct-frequency versus FFT-bin source distinction.
3. **Preprocessing controls:** Identity versus trailing MA-2/3/5 on the exact listed shared signals; no-removal, mean removal and OLS linear detrend for G2; report trend loss separately from periodic retention.
4. **Window controls:** rectangular/Hann/Hamming on the matched taper cohort; preserve raw windowed coefficients and energy; compare RT1 to W, RT2 to R, and never conflate them.
5. **Endpoint controls:** first/middle/latest disturbances A04a/b/c, constant level under tapered weights, and shifted A09 windows with origin-phase correction. Keep time-indexed endpoint values and slopes on original matching support.
6. **Long-period controls:** A09/A09b share exact physical `f=1/96`, trend, phase and first 64 samples; compare N=64 and N=128 as window-length sensitivity, not a resolution theorem.
7. **Accepted fixture cohort:** L10–L13 exact baseline coordinates 400–431 and actual MA-5 warm-up; compare Identity/MA-5 only. Never infer ground-truth component coefficients from these rounded observed values.

Matched comparisons require same fixture definition/source identity, support or explicitly nested support relation, coordinate origin, units, target representation, cohort, and availability. Report unmatched or incompatible comparisons explicitly. No pooling heterogeneous support or unlike units.

## 8. Tolerances, result statuses and acceptance gates

Turning-point matching is one-to-one, order-preserving, polarity-specific, first maximum-cardinality, then minimum-total-displacement, then deterministic lexicographic tie-break, with maximum displacement one observation inclusive. RM3 uses full normalized-design rank at `max(N,p)·ε·σmax`, rejects rank deficiency and rejects `κ>1/√ε=67,108,864` under `IllConditioningPolicy.Reject`. All are approved in principle but remain proposals pending final protocol approval; no threshold is outcome-tuned.

The numerical acceptance gate is independent of scientific outcomes: exact inventory and support; finite values; deterministic repeatability; direct DFT coefficient reconciliation; conjugate symmetry; exact inverse normalization; Parseval/energy; selection status/key and energy accounting; sample representation identities; trend restoration once; RM1/RM2 domain correctness; RM3 coefficient/rank diagnostics; endpoint mapping; and manifest/report verification must all pass. Selected reconstruction errors are measured and reported, not required to meet a universal performance threshold. CS0 full-spectrum controls must pass the reference tolerance. A prettier spectrum, lower selected-domain error, or lower training residual is not a superiority gate.

Every check has `passed`, `failed`, `unavailable`, or `not_applicable` status with reason. Any mandatory failure blocks package acceptance. Undefined denominators and unresolved phase are null plus a reason. Missing or incompatible support is not dropped from denominators without a declared status.

## 9. Adversarial validation cases

Required tests for any later implementation: (a) missing/duplicated conjugate partner; (b) accidentally double-counted DC/Nyquist; (c) odd-N false Nyquist; (d) broken tie ordering; (e) K greater than available, K=0, and all-zero candidates; (f) CS3 target just met/missed and zero-energy eligible set; (g) selection does not mutate coefficients or input; (h) direct frequency accidentally rounded to bin; (i) zero-padding relabeled as resolution; (j) wrong `1/N` or sign convention; (k) phase origin shifted without correction; (l) applying the window twice; (m) dividing by zero/near-zero Hann weights; (n) restoring `D` twice or omitting it; (o) MA warm-up from future/circular sample or wrong source row; (p) mismatched support and smoothing/original comparison mislabeled as recovery; (q) rank-deficient or ill-conditioned harmonic design, duplicate/aliased frequencies and Nyquist; (r) NaN/Infinity and overflow/underflow; (s) coefficient, fit, selection or metric tampering after manifest digest rebound; (t) missing/extra table rows, report bytes, chart source, or accepted prerequisite digest.

## 10. FD5.1 proposed freeze-candidate subset (not frozen)

FD5.1 is limited to the exact 18 G0 canonical keys `AC/G0/{C01,C02,C03,C05,C06,C07,C08,C09,A01,A04a,A04b,A04c,A05,A07,A08,A09,A09b,A10}/CS0`: Identity, `D=0`, rectangular, CS0, native fixture support. Proposed counts are 18 configurations, 18 forward spectrum evaluations, 18 selector results, 36 outputs (RM1→RT1 and RM2→RT2 per fixture), and 36 available RT4 comparisons. No RM3, RT3, taper comparison, alternate selector, detrending, smoothing, L10–L13 observation cohort, or dynamic metric is in this milestone.

The exact FD5.1 evidence artifact inventory and row counts are proposed in `FD5_IMPLEMENTATION_PLAN.md`: 18 configurations, 6,138 representation rows, 1,023 full signed-spectrum rows, 529 CS0 component-group rows, 2,046 reconstruction rows, 108 pointwise metric rows, 18 fixture-provenance rows, keyed numeric-validation checks, and manifest. `fit_diagnostics.csv.gz` is not emitted; the SVG inventory is empty. Mandatory gates are direct-estimator coefficient reconciliation, `1/N` inverse normalization, conjugate/DC/Nyquist handling, real inverse residual, Parseval, representation identities, deterministic repeatability and exact-domain sample agreement. This is a freeze-candidate definition only; final protocol approval, a frozen commit and separate execution authorization are all required before any fixture generation or experiment.

## 11. Stop and authorization sequence

FD5.0 ends with four draft documents, A2 roadmap/decision/migration entries, consistency checks, and a reviewed documentation commit. It does not freeze this protocol. Next proposed milestone is FD5.1 mathematical reconstruction controls; it requires architectural approval, a separately frozen protocol, and explicit authorization. FD5.2 selection, FD5.3 preprocessing/reconstruction, FD5.4 dynamics/endpoints, and FD5.5 synthesis each require independent authorization and cannot be assumed by FD5.1 approval.
