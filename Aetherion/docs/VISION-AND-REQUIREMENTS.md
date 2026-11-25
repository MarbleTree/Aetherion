# Aetherion — Product Vision & Requirements

**Reconciled direction:** This legacy requirements summary is subordinate to the owner-endorsed [product vision](AETHERION_PRODUCT_VISION.md). Aetherion is a configurable financial market dynamics analysis and research platform; exact future closing-price prediction is useful but is not its sole or primary purpose.

## Mission
A transparent, scientifically testable financial market dynamics analysis and research platform. The original wave-based short-horizon forecasting question remains a falsifiable research hypothesis, not a mandatory product capability or a claim of superiority. Users must be able to analyze direction, approximate movement magnitude, trends, cycles, acceleration, deceleration and turning points. It is not an automated trading system and does not guarantee returns.

## User journeys (MVP)
Import historical daily data; select instrument and date window; run wave analysis; view detected frequencies and reconstructed signal; generate 1/2/3/5-trading-day forecasts; run walk-forward tests; compare models; export reproducible experiment results.

## Functional requirements
Data provenance and adjustment flags; train-only preprocessing; independently selectable/configurable signal transformations and smoothing, descriptive/spectral analysis, curve fitting, forecasting, interpretation and evaluation; explicit no-smoothing/no-fit/no-forecast modes; compatible configuration comparison; reusable analysis profiles; baseline models; experiment snapshots; CLI execution; and eventual charts and result history. No arbitrary plugin framework is required.

## Nonfunctional requirements
Offline analysis on cached data; deterministic experiments where applicable; transparent failure and uncertainty; no silent future-data use; cancellable bounded jobs; portable engine; versioned contracts; audit trail; reasonable local resource consumption.

## Non-goals for initial research release
Broker connection, trade execution, personalized investment advice, payments, licensing, public web portal, production API, LLM-dependent prediction.

## Success criteria
Not a specific accuracy target. Success is a reproducible research process that can falsify the wave hypothesis, report uncertainty and compare forecasts against benchmarks on untouched data.
