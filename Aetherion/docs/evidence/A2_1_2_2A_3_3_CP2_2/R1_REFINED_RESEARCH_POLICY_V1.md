# CP2.2 R1 Refined Research Policy (v1)

This policy is committed before examining outcomes from newly selected event-response origins. It refines research selection and measurement only; it does not change frozen fixture expectations, accepted evidence, production metric contracts, or the original CP2.2 package.

## Transient event response selection

The principal inventory is the Cartesian product of the five frozen L07/L15 transient events, three source variants, and four transformations (60 event/variant/transformation cells). Each cell receives an explicit evaluated, qualified, unavailable, or not-applicable disposition. No cell is omitted because a source row, eligible configuration, selected waveform, or response point is absent.

For each cell, consider only actual scheduled origins in ascending schedule order. Select the earliest origin for which the corresponding W02 configuration is eligible and successful, the event is admitted at the origin cutoff, and accepted D09 evidence contains the complete applicable event-response support. The required event-centered output coordinates span relative positions -1 through `m+1`, with all four domains (levels, endpoint-aligned residuals, first differences, and second differences); each difference additionally requires its complete predecessor stencil and each transformed value its complete applicable transformation operands. Support and operand continuity are judged from accepted evidence, not inferred from coordinate extrema. If no origin satisfies the rule, retain an explicit unavailable/qualified disposition and reason. No additional origin is created. A W01 early-origin view may be included only as a separately labeled supplementary perspective and never substitutes for the W02 principal cell.

The response profile is event-local and preserves fixture, variant, event, actual scheduled origin, window, transformation, coordinate, support, and accepted evidence association. It reports source amplitude, transformed event contribution, endpoint residual, both differences, and recovery where applicable. Ideal isolated-impulse formulae are compared only when their contiguous-operand assumptions hold; otherwise the cell is qualified rather than treated as a direct formula check.

## C02 unit summaries

For each C02 summary group, derive the displayed unit from authoritative metric/difference metadata and defined observations. Defined signed differences in one summary must have one consistent dimension matching the metric contract; inconsistent defined units are an error, not a first-row choice. Unavailable rows retain their original metadata and do not determine the summary unit. Groups without defined observations are stated explicitly as having no defined values, with their status counts and denominator retained.

Audit all CP2.2 research summaries that choose a unit from the first row; apply the same defined-observation rule wherever relevant.

## L09 turning-point support and dimensions

Retain the predeclared turning rule: exact maximum, earliest coordinate wins, full exact-maximum plateau is recorded, and no interpolation is used. Because the frozen fixture is a known unimodal piecewise-linear reversal after trailing averaging, evaluate the local turning measurement on the explicit contiguous scheduled-coordinate bracket from one coordinate before the analytically expected plateau through one coordinate after it. Require every coordinate in that bracket, the full plateau, its source operands, and all applicable transformation context. Missing internal coordinates or incomplete context make the measurement unavailable or qualified; coordinate extrema alone are insufficient. Unrelated fitting-window coordinates are not required to be contiguous. Do not report a turning estimate outside complete support.

Turning coordinate and its displacement use `scheduled-session-coordinate`; peak level and peak-level displacement use the accepted signal-value unit. Preserve separate metric identifiers and unit fields for these measurements.

## Origin-cutoff eligible-coordinate mapping

For every event-centered source row, determine admission by the authoritative source availability timestamp against the selected origin cutoff. Assign an eligible-observation coordinate only to admitted observations, by their zero-based position in the complete, ordered sequence of source observations admitted at that cutoff. Keep scheduled-session coordinate and physical source row independent. A missing scheduled observation remains missing; a present but not-yet-admitted delayed observation remains delayed-unavailable and has no realized eligible coordinate. Validate mapping for baseline, compressed-D180, and delayed-D249 before and after the delayed observation's admission.

This is a research-table correction only. It does not expand the separate CP2.4 missing/delayed-observation investigation.

## Verification and publication boundary

Use the already accepted D01-D10 and D11 evidence and selective D09 retrieval only as needed. Preserve the original CP2.2 analysis identity, report, manifest, 25 tables, 12 charts, and 2,893,122 historical waveform checks unchanged. Publish corrections as separately versioned R1 evidence, bound to the original analysis identity, accepted extraction identities, CP2.1/R1 dependencies, frozen expectation revision, and a clean committed R1 implementation. No production numerical change, extraction/D11 regeneration, or numerical experiment rerun is authorized.