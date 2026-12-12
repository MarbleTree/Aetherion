# FD3 Supplemental Fixed-Frequency Resolution — R1

**Frozen protocol:** `cd5ee30b0b6e74ecc4e9f8cfed6711c73d07943b` (blob `bf048263926149c8cb7ba6897a69f96f0ad30ceb`), committed before these four series were executed.
**Scope:** exactly four analytical series; no change to frozen FD3 V1 or its original 170 series.
**Definition:** `cos(2πn/16) + cos(2π·5n/64)`; Identity, rectangular window, start 0, `L=N`, no padding. Fixed physical frequencies are 1/16 and 5/64 cycles/observation (`Δf=1/64`).

| N | Δf | Separation (observation bins) | Detected f1 peak | Detected f2 peak | Intervening valley | Resolved by frozen criterion |
|---:|---:|---:|---:|---:|---:|:---:|
| 32 | 0.01562500 | 0.500 | 0.06250000 | 0.06250000 | 1.2057558 | false |
| 64 | 0.01562500 | 1.000 | 0.07812500 | 0.07812500 | 1 | false |
| 128 | 0.01562500 | 2.000 | 0.06250000 | 0.07812500 | 2.0277942e-16 | true |
| 256 | 0.01562500 | 4.000 | 0.06250000 | 0.07812500 | 2.8220303e-16 | true |

The corrected FD3 report associates this evidence with the original finite-window study.
