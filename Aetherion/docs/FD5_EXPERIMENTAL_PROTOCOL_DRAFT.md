# Aetherion FD5.0 — Experimental Protocol Draft

**Status: DRAFT — not frozen.** Prepared under FD5.0 design authorization only. No fixtures are generated, no numerical experiments are run, and no scientific output is created by this document. Freeze only after architectural approval, immutable pre-execution commit, and separate authorization for the relevant FD5.x milestone. This draft authorizes neither FD5.1 nor any later milestone.

## 1. Research question, exclusions and evidence policy

Determine how deterministic component-selection rules and finite-window reconstructions behave on bounded synthetic controls, under matched signal domains and explicit endpoints. Measure numerical fidelity, dynamic fidelity, endpoint behavior, and preprocessing sensitivity. Do not forecast, infer real-market behavior, analyze investments, optimize a method, or make superiority claims.

Preserve every accepted artifact and identity. In particular, keep the CP2.4 evidence and accepted FD1, FD2, FD3, and FD4 original/corrected packages, frozen expectations, exact reports, manifests, sources, and historical provenance byte-for-byte unchanged. Reuse an existing sample or spectrum only when exact package identity, manifest digest, source table/key, coordinate/support, preprocessing, window, and TensorSpace provenance match. Read-only derivations are not fresh TensorSpace executions and must be reported as such.

## 2. Preregistered coordinate and representation rules

- Numerical coordinate `n` is an integer eligible-observation ordinal with unit spacing; analysis origin is the first declared sample (`n=0`). Report frequency as cycles/observation and phase relative to that origin. Keep dates, scheduled-session ordinal, physical file row, eligible coordinate, availability and source identity in a separate mapping.
- `N` is the count of finite, contiguous samples in the exact analysis support. Gaps are not imputed, bridged, or compressed within that support. A source mapping with a gap is excluded or divided into a separately identified support before selection; no `N` is inferred from dates.
- For trailing MA-m, read exactly `m−1` actual eligible preceding observations as warm-up. Warm-up does not enter `N` or metric denominators. Do not use future values, circular wraparound, or synthetic padding.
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

## 4. Exact configuration inventory (bounded, not a Cartesian product)

Configuration rows are uniquely keyed by fixture/window support, transformation, removed-component method, taper, selector and any method-specific parameter. Each group below expands exactly as stated; configurations are not crossed with unlisted factors. The exact proposed analysis-configuration count is **105**. RT/RM output rows are distinct method outputs associated with an analysis configuration and do not inflate this configuration count.

| Group | Count | Exact expansion |
|---|---:|---|
| G0 — rectangular CS0 references | 18 | Each C01, C02, C03, C05, C06, C07, C08, C09, A01, A04a, A04b, A04c, A05, A07, A08, A09, A09b, A10; Identity; no removed component (`D=0`); rectangular; CS0. |
| G1 — taper contrasts | 12 | For C03, C08, C09, A04c, A09 and A10, add one periodic-Hann and one periodic-Hamming configuration; Identity; `D=0`; CS0. The rectangular G0 case is the matched reference. |
| G2 — level/trend-removal contrasts | 8 | For C07, A02 from accepted FD4 (`N=64`, `T=+0.020n`, P1/P2 as FD4), A09 and A10, add mean-removal and linear-OLS configurations; Identity; rectangular; CS0. A02 is the additional named analytical definition for these contrasts and is not included in G0. |
| G3 — causal smoothing contrasts | 15 | For C03, C07, C09, A09 and A10, add MA-2, MA-3 and MA-5 separately; each is Identity input transformed with exactly `m−1` formula-derived warm-up samples; `D=0`; rectangular; CS0. The matched Identity controls are in G0. |
| G4 — accepted fixture controls | 8 | L10, L11, L12, L13 at baseline coordinates 400–431, each with Identity and trailing MA-5; `D=0`; rectangular; CS0. |
| G5 — selection rules | 34 | On C03, C07, C08, C09, A01 and A09, each with Identity, `D=0`, rectangular: CS1 with `K=1` and `K=2` (12); CS2 with DC excluded and inclusive `0<f≤2/N` (6); CS3 with eligible set excluding DC/Nyquist and target fractions `q=0.90` and `q=0.99` (12); CS4 exact **bin-centered** synthetic components on C03, C07, A04a and A01 (4). A04a's off-bin known tones are not snapped to a bin or passed to RM1/RM2 as exact components. |
| G6 — RM3 frequency-source comparisons | 8 | Four fixed known-frequency sets, each under RM3: C03 `{3/16}`; C07 `{1/20,1/4}`; C09 `{2.5/32}` direct-frequency (not rounded to a bin); A09 `{1/96}`. Run each once using its predeclared synthetic known set and once using CS1 `K=1` FFT-bin set, with the C07 CS1 run specified as `K=2` to retain its two declared components. This yields 8 method configurations. |
| G7 — same-length endpoint shift | 2 | A09 formula on coordinates 1–64 as a 64-sample shifted window, Identity, `D=0`, once rectangular and once periodic Hann; compare against A09 coordinates 0–63 under the same window. Origin is reset to the first sample of each local window only for the local DFT phase; retain absolute source coordinates to compute and verify the expected origin rotation. |
| **Total** | **105** | No other combination or post-outcome configuration is permitted without a protocol amendment and new freeze. |

A02 is defined exactly as accepted FD4: `T=+0.020n`, P1 `(A=1.2,f=1/8,φ=0.20)`, P2 `(A=0.7,f=5.25/64,φ=−0.35)`, and no other components. For G6, the CS1 set on C07 is `K=2`; on other signals it is `K=1`. All known-component frequency lists are bound to their exact accepted source definitions and the declared coordinate origin. Frequencies at 0 or 0.5 are not submitted to RM3; they are still covered by RM1/RM2 endpoint controls.

### Methods applied to the inventory

- RM1/RT1: every G0 and G1 spectrum, plus G5 selection outputs; selected inverse is compared only with `W`.
- RM2/RT2: every G0 configuration and selected G5 configuration; selected inverse is compared only with `R`. For rectangular/no-removal controls RM1 and RM2 provide an equivalence control, not separate evidence or an extra configuration.
- RM3/RT2 and RT3: fit against `R` for the eight G6 frequency-source configurations and as a separate output branch for the eight G2 configurations. G2 RM3 uses the predeclared frequency sets `{1/20,1/4}` for C07, `{1/8,5.25/64}` for A02, `{1/96}` for A09, and an empty set (intercept-only) for A10. Its intercept is retained as a residual diagnostic; RT3 adds the stored mean/linear `D` exactly once. G6 declares `D=0`; its RT3 therefore adds zero. RM3 frequency lists are method-specific and do not alter the CS0 spectrum selector or inflate the 105 analysis-configuration count.
- RT4: evaluate on G0/G1/G2/G3 only when an original `P` exists on identical support. Identity RT4 is a reconstruction-versus-original comparison. Smoothed-signal RT4 is labeled transformed-versus-original discrepancy, never inversion or recovery. The accepted source-fixture cohort is reported separately by exact accepted mapped source support.

**Protocol arithmetic note:** the count is the number of unique analysis configurations as enumerated above; model/track-specific output rows are reported in their tables. G0 includes 18 definitions; G1 12; G2 8; G3 15; G4 8; G5 34; G6 8; G7 2. A02 occurs only in G2, not G0; G6 uses C03, C07, C09 and A09. This count and the specified selector variants must be independently checked before freezing. If the count is not exactly 105, freeze is blocked; do not adjust after observing outcomes.

## 5. Proposed deterministic selection and reconstruction procedure

For each configuration, preserve the unmodified full complex forward coefficients before any component ranking. Candidate groups are conjugate-paired real-signal components. CS0 includes every component; CS1 ranks by one-sided amplitude descending, tie to lower positive bin; CS2 applies its declared closed frequency interval; CS3 selects the shortest energy-ranked prefix meeting `q`; CS4 uses only exact synthetic declarations. DC and Nyquist are self-conjugate singleton groups. The default CS1/2/3 eligibility excludes DC and Nyquist, and energy totals still include their energy. A fixed scale-aware numerical threshold marks coefficients unresolved; this is not a statistical detection threshold. Insufficient counts, zero-energy denominators, empty selection, and unsupported endpoints are explicit statuses.

Direct frequency (`f` cycles/observation, arbitrary real value) and FFT bin (`k/N`) are different frequency source types. Store the source type and exact numerator/denominator where rational. Do not snap direct frequencies to bins. Zero padding is not used to increase resolution or bypass finite-window limitations.

RM1 and RM2 use full complex inverse convention `1/N`, positive exponent, real conjugate expansion, single-count DC/Nyquist, and a recorded imaginary reconstruction residual. RM3 uses the selected frequencies and untapered residual on exactly matched support. It is an independent least-squares fit, not a DFT inverse. It must expose rank/condition failure and never silently drop frequencies. RM3's DC is its single intercept; it cannot represent Nyquist and marks such requests unsupported. For RT3, add the recorded `D[n]` exactly once after RM2/RM3. There is no pointwise inverse tapering.

## 6. Required artifacts, schemas and provenance

Proposed table families: `study_configurations`, `representation_samples`, `spectral_coefficients`, `component_candidates`, `selected_components`, `reconstruction_samples`, `metric_results`, `fixture_provenance`, `validation_checks`, and `provenance_manifest`. Every table uses stable ordered keys, strict typed fields, finite numbers only, UTF-8/LF, invariant numeric text, explicit null plus reason, and raw/decoded hashes and lengths. Exact headers, keys, row counts, status vocabularies, compression, and chart-source mapping are not frozen until architectural review.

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

Before outcomes, freeze the direct-DFT/IDFT/Parseval tolerances using the inherited FD1/FD4 form `64 ε N max(1,Σ|x[n]|)` for coefficient/sample absolute errors, and `64 ε N max(1,Σx[n]²)` for energy residuals, applying each to the exact operand being checked. Derive and freeze scale-aware phase/zero status from the selected input and output scales. Existing TensorSpace spectrum tolerance must not be widened. No threshold may be outcome-tuned.

The numerical acceptance gate is independent of scientific outcomes: exact inventory and support; finite values; deterministic repeatability; direct DFT coefficient reconciliation; conjugate symmetry; exact inverse normalization; Parseval/energy; selection status/key and energy accounting; sample representation identities; trend restoration once; RM1/RM2 domain correctness; RM3 coefficient/rank diagnostics; endpoint mapping; and manifest/report verification must all pass. Selected reconstruction errors are measured and reported, not required to meet a universal performance threshold. CS0 full-spectrum controls must pass the reference tolerance. A prettier spectrum, lower selected-domain error, or lower training residual is not a superiority gate.

Every check has `passed`, `failed`, `unavailable`, or `not_applicable` status with reason. Any mandatory failure blocks package acceptance. Undefined denominators and unresolved phase are null plus a reason. Missing or incompatible support is not dropped from denominators without a declared status.

## 9. Adversarial validation cases

Required tests for any later implementation: (a) missing/duplicated conjugate partner; (b) accidentally double-counted DC/Nyquist; (c) odd-N false Nyquist; (d) broken tie ordering; (e) K greater than available, K=0, and all-zero candidates; (f) CS3 target just met/missed and zero-energy eligible set; (g) selection does not mutate coefficients or input; (h) direct frequency accidentally rounded to bin; (i) zero-padding relabeled as resolution; (j) wrong `1/N` or sign convention; (k) phase origin shifted without correction; (l) applying the window twice; (m) dividing by zero/near-zero Hann weights; (n) restoring `D` twice or omitting it; (o) MA warm-up from future/circular sample or wrong source row; (p) mismatched support and smoothing/original comparison mislabeled as recovery; (q) rank-deficient or ill-conditioned harmonic design, duplicate/aliased frequencies and Nyquist; (r) NaN/Infinity and overflow/underflow; (s) coefficient, fit, selection or metric tampering after manifest digest rebound; (t) missing/extra table rows, report bytes, chart source, or accepted prerequisite digest.

## 10. Stop and authorization sequence

FD5.0 ends with four draft documents, A2 roadmap/decision/migration entries, consistency checks, and a reviewed documentation commit. It does not freeze this protocol. Next proposed milestone is FD5.1 mathematical reconstruction controls; it requires architectural approval, a separately frozen protocol, and explicit authorization. FD5.2 selection, FD5.3 preprocessing/reconstruction, FD5.4 dynamics/endpoints, and FD5.5 synthesis each require independent authorization and cannot be assumed by FD5.1 approval.
