# SPY Aetherion A1.8 — data conversion provenance

- Original file: `SPY.json`, Yahoo Finance chart response provided by user.
- Original SHA-256: `e3b067ba999dbbcedbccdeff240ce7eac6fb324480321888c3c8f131ebcb74b1`
- Expected local converted file: `SPY_Aetherion_A1_8.csv` (kept outside the repository; see `SPY_Aetherion_A1_8_IMPORT.json` for its configurable input path)
- Converted SHA-256: `ac71a1924d75a63ec97ec8cabd3582b249c480699cfc8a7a31e6c7a6b567efc6`
- Source symbol: `SPY`; instrument type: `ETF`; exchange: `NYSEArca`.
- Original interval: `1d`; source requested range: `2y`.
- Conversion details as recorded by the user: Unix timestamps interpreted in `America/New_York` exchange timezone; `indicators.quote[0].open/high/low/close/volume` and `indicators.adjclose[0].adjclose` aligned by array index. Prices reportedly rounded to six decimal places from Yahoo floating-point JSON; volume reportedly preserved as integer. No adjusted prices were reported as synthesized. The original JSON is unavailable, so these steps and the reported original-file checksum cannot be independently replayed or verified.
- Included observations: 500 (2024-11-25 through 2026-11-23).
- Excluded observations: 1 (2026-11-24) because the final session may be incomplete at extraction time.
- Availability timestamps: NOT provided; do not fabricate. Historical provider revisions: NOT provided.
- AdjustedClose: provider-supplied Yahoo Finance adjusted close. The original JSON does not document corporate-action adjustment methodology or historical revision lineage. Verify against provider documentation before asserting precise semantics.
- Retrieval timestamp: NOT recorded in original JSON; do not infer it from `regularMarketTime` or file creation time.
- Usage: retrospective research only; NOT independently verified historical point-in-time evidence. Verify Yahoo data terms before sharing/redistributing raw or derived data.
- Coverage: ~2 years, not the preferred 3–5 years. For broader A1.8 research, obtain additional history.
- No model run or performance validation performed by this conversion.
- The expected CSV checksum is preserved in `SPY_Aetherion_A1_8_DATASET_RECORD.json`; do not commit the data file. Removing it from the current Git tree does not remove copies from earlier history, which has not been rewritten.
