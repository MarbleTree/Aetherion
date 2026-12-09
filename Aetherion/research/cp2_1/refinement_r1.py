#!/usr/bin/env python3
"""Versioned CP2.1 R1 analytical verification over accepted evidence only."""

from __future__ import annotations

import argparse
import csv
import gzip
import hashlib
import json
import math
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import time
from collections import defaultdict

import analysis

REPO_ROOT = analysis.REPO_ROOT
R1_SCHEMA = "aetherion.a2.long-history-cp2-1-refinement-manifest.v1"
R1_IDENTITY_SCHEMA = "aetherion.a2.long-history-cp2-1-refinement.v1"
EXPECTATIONS_REVISION = "94416d7a7553eb8722f7d4618ba59904045f47c4"
ORIGINAL_ANALYSIS_IDENTITY = (
	"aetherion.a2.long-history-cp2-1-analysis.v1:"
	"0af4b0e013bbde31874d991dd4f9bce946305237d22c6bc98eb19ad045835c98")
ORIGINAL_IDENTITY = analysis.EXPECTED_ORIGINAL_IDENTITY
D11_IDENTITY = analysis.EXPECTED_D11_IDENTITY
ABSOLUTE_TOLERANCE = 1e-10
RELATIVE_TOLERANCE = 1e-11
SOURCE_ROUNDING_UNIT = 0.5e-6
BINARY64_GUARD = 1e-12
CHECK_COLUMNS = (
	"fixtureId", "variantId", "scheduledOriginIndex", "windowIdentifier", "transformationIdentifier",
	"domain", "localPointIndex", "quantity", "endpointSessionOrdinal", "endpointSourceRowNumber",
	"expectedValue", "sourceRoundedExpectedValue", "idealValue", "closedFormValue", "observedValue",
	"signedDifference", "acceptedTolerance", "sourceRepresentationDeviation", "sourceRepresentationBound",
	"supportQualification", "formulaApplicability", "checkStatus", "seriesStatus",
	"expectedSourceRowNumbersJson", "expectedScheduledSessionOrdinalsJson", "derivativeStencilSourceRowsJson",
	"expectedSourceMappingsJson", "derivativeStencilMappingsJson", "manifestIdentity",
	"sourceExtractionIdentity", "sourceEvidence")


def _read_csv_gz(path: Path) -> list[dict]:
	with gzip.open(path, "rt", encoding="utf-8", newline="") as stream:
		return list(csv.DictReader(stream))


def _json(value: object) -> str:
	return json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(",", ":"), allow_nan=False)


def _number(value: str | None) -> float | None:
	if value in (None, "", analysis.NULL):
		return None
	result = float(value)
	if not math.isfinite(result):
		raise ValueError("accepted D09 waveform contains a non-finite value")
	return result


def _source_formula(fixture: str, ordinal: int) -> float:
	if fixture == "L01":
		return 100.0
	if fixture == "L02":
		return 100.0 + 0.25 * ordinal
	if fixture == "L03":
		return 180.0 - 0.25 * ordinal
	if fixture == "L04":
		return 120.0 + 2.0 * ((-1.0) ** ordinal)
	if fixture == "L05":
		return 120.0 + 4.0 * math.sin(2.0 * math.pi * ordinal / 20.0)
	if fixture == "L06":
		return (130.0 + 3.0 * math.sin(2.0 * math.pi * ordinal / 18.0)
				+ 2.0 * math.cos(2.0 * math.pi * ordinal / 7.0))
	raise ValueError(f"unknown frozen control fixture: {fixture}")


def _source_representation_bound(domain: str) -> float:
	coefficient_norm = {"Levels": 1.0, "EndpointAlignedResiduals": 2.0,
		"FirstDifferences": 2.0, "SecondDifferences": 4.0}[domain]
	return coefficient_norm * (SOURCE_ROUNDING_UNIT + BINARY64_GUARD)


def _accepted_tolerance(expected: float, observed: float) -> float:
	return ABSOLUTE_TOLERANCE + RELATIVE_TOLERANCE * max(abs(expected), abs(observed))


def _source_row_number(row: dict) -> int:
	try:
		return int(row["sourceRowNumber"])
	except (KeyError, TypeError, ValueError) as error:
		raise ValueError("D09 waveform point lacks a physical source-row mapping") from error


def _verify_source_mapping(row: dict, source_rows: dict[tuple[str, str, int], dict],
						   date_to_ordinal: dict[str, int]) -> dict:
	fixture, variant = row["fixtureId"], row["variantId"]
	physical_row = _source_row_number(row)
	source = source_rows.get((fixture, variant, physical_row))
	if source is None:
		raise ValueError(f"D09 physical source row is absent from the frozen source: {fixture}/{variant}/{physical_row}")
	if row["sessionDate"] != source["Date"] or row["providerRevisionIdentifier"] != source["ProviderRevisionId"]:
		raise ValueError("D09 date/provider mapping differs from the frozen source row")
	ordinal = date_to_ordinal.get(source["Date"])
	if ordinal is None or int(row["scheduledSessionOrdinal"]) != ordinal:
		raise ValueError("D09 scheduled-session mapping differs from the frozen session calendar")
	value = _number(row["value"])
	if value is None or value != float(source["AdjustedClose"]):
		raise ValueError("D09 raw value differs from the mapped frozen source value")
	return source


def _load_frozen_sources(source_fixtures: Path, inventory: list[dict], date_to_ordinal: dict[str, int]) -> tuple[dict, list[dict]]:
	source_rows = {}
	rounding_checks = []
	for item in inventory:
		fixture, variant = item["fixtureId"], item["variantId"]
		path = source_fixtures / analysis._source_filename(fixture, variant)
		digest, _ = analysis.sha256_file(path)
		if digest != item["sourceChecksumSha256"]:
			raise ValueError(f"frozen source checksum differs from accepted D01 for {fixture}/{variant}")
		with path.open("r", encoding="utf-8-sig", newline="") as stream:
			reader = csv.DictReader(stream)
			for physical_row, source in enumerate(reader, start=2):
				date = source.get("Date")
				if date not in date_to_ordinal:
					raise ValueError(f"frozen source date is absent from the accepted calendar: {date}")
				key = (fixture, variant, physical_row)
				if key in source_rows:
					raise ValueError(f"duplicate physical source row: {key}")
				source_rows[key] = source
				ordinal = date_to_ordinal[date]
				actual = float(source["AdjustedClose"])
				ideal = _source_formula(fixture, ordinal)
				if fixture in ("L05", "L06"):
					bound = SOURCE_ROUNDING_UNIT + BINARY64_GUARD
					deviation = actual - ideal
					status = "Consistent" if abs(deviation) <= bound else "Unexpected"
					rounding_checks.append({
						"fixtureId": fixture, "variantId": variant, "scheduledSessionOrdinal": str(ordinal),
						"sessionDate": date, "sourceRowNumber": str(physical_row),
						"sourceChecksumSha256": item["sourceChecksumSha256"],
						"actualRoundedSourceValue": repr(actual), "idealMathematicalSourceValue": repr(ideal),
						"signedRepresentationDeviation": repr(deviation), "sourceRoundingBound": repr(bound),
						"checkStatus": status, "sourceExtractionIdentity": ORIGINAL_IDENTITY,
					})
				elif abs(actual - ideal) > _accepted_tolerance(actual, ideal):
					raise ValueError(f"frozen source differs from its predeclared control formula at {fixture}/{variant}/{ordinal}")
	if any(row["checkStatus"] != "Consistent" for row in rounding_checks):
		raise ValueError("periodic frozen-source representation exceeded the predeclared quantization bound")
	return source_rows, rounding_checks


def _unique_rows(rows: list[dict], context: str) -> dict[int, dict]:
	result = {}
	for row in rows:
		physical = _source_row_number(row)
		if physical in result:
			prior = result[physical]
			if (prior["sessionDate"], prior["scheduledSessionOrdinal"], prior["value"],
				prior["providerRevisionIdentifier"]) != (row["sessionDate"], row["scheduledSessionOrdinal"],
				row["value"], row["providerRevisionIdentifier"]):
				raise ValueError(f"conflicting duplicate D09 {context} mapping for physical row {physical}")
		else:
			result[physical] = row
	return result


def _make_check(fixture: str, variant: str, window: str, transform: str, domain: str,
				row: dict, expected: float, source_expected: float, ideal: float | None,
					closed_form: float | None, stencil_rows: list[dict], operand_rows: list[dict],
					qualification: str, formula_applicability: str, series_status: str) -> dict:
	observed = _number(row.get("value"))
	status = "NotApplicable" if not math.isfinite(expected) else "Unavailable" if observed is None else "Consistent"
	tolerance = analysis.NULL
	delta = analysis.NULL
	if observed is not None:
		tolerance_value = _accepted_tolerance(expected, observed)
		delta_value = observed - expected
		tolerance = repr(tolerance_value)
		delta = repr(delta_value)
		if abs(delta_value) > tolerance_value:
			status = "Unexpected"
	representation_deviation: object = analysis.NULL
	representation_bound: object = analysis.NULL
	if ideal is not None:
		bound = _source_representation_bound(domain)
		deviation = source_expected - ideal
		representation_deviation = repr(deviation)
		representation_bound = repr(bound)
		if abs(deviation) > bound:
			status = "Unexpected"
		if status == "Consistent":
			qualification = f"{qualification}; rounded frozen source compared separately from ideal waveform"
	def mapping_record(value: dict) -> dict:
		return {name: value.get(name, analysis.NULL) for name in (
			"sourceRowNumber", "scheduledSessionOrdinal", "sessionDate", "providerRevisionIdentifier",
			"availabilityEvidence", "availableAtUtc", "fittingRelativeCoordinate", "localNumericalIndex",
			"fittingSupportIdentity", "warmupSupportIdentity")}
	return {
		"fixtureId": fixture, "variantId": variant, "scheduledOriginIndex": row.get("scheduledOriginIndex", "22"),
		"windowIdentifier": window, "transformationIdentifier": transform, "domain": domain,
		"localPointIndex": row.get("localPointIndex", analysis.NULL), "quantity": row.get("quantity", domain),
		"endpointSessionOrdinal": row.get("scheduledSessionOrdinal", analysis.NULL),
		"endpointSourceRowNumber": row.get("sourceRowNumber", analysis.NULL),
		"expectedValue": repr(expected), "sourceRoundedExpectedValue": repr(source_expected),
		"idealValue": analysis.NULL if ideal is None else repr(ideal),
		"closedFormValue": analysis.NULL if closed_form is None else repr(closed_form),
		"observedValue": analysis.NULL if observed is None else repr(observed),
		"signedDifference": delta, "acceptedTolerance": tolerance,
		"sourceRepresentationDeviation": representation_deviation,
		"sourceRepresentationBound": representation_bound,
		"supportQualification": qualification, "formulaApplicability": formula_applicability,
		"checkStatus": status, "seriesStatus": series_status,
		"expectedSourceRowNumbersJson": _json([_source_row_number(value) for value in operand_rows]),
		"expectedScheduledSessionOrdinalsJson": _json([int(value["scheduledSessionOrdinal"]) for value in operand_rows]),
		"derivativeStencilSourceRowsJson": _json([_source_row_number(value) for value in stencil_rows]),
		"expectedSourceMappingsJson": _json([mapping_record(value) for value in operand_rows]),
		"derivativeStencilMappingsJson": _json([mapping_record(value) for value in stencil_rows]),
		"manifestIdentity": row.get("manifestIdentity", analysis.NULL),
		"sourceExtractionIdentity": ORIGINAL_IDENTITY, "sourceEvidence": "accepted D09 waveform tables and frozen source mapping",
	}


def build_waveform_checks(levels: list[dict], residuals: list[dict], differences: list[dict],
						  source_rows: dict, date_to_ordinal: dict[str, int],
						  selected_keys: set[tuple[str, str, str, str]] | None = None) -> list[dict]:
	fitting = defaultdict(list)
	warmup = defaultdict(list)
	transformed = defaultdict(list)
	residual_by_key = defaultdict(list)
	difference_by_key = defaultdict(list)
	for row in levels:
		key = (row["fixtureId"], row["variantId"], row["windowIdentifier"], row["transformationIdentifier"])
		if row["seriesRole"] == "original-fitting":
			if row["transformationIdentifier"] != "E01":
				raise ValueError("D09 original-fitting evidence is not the accepted identity input")
			fitting[key[:3]].append(row)
		elif row["seriesRole"] == "external-warmup":
			warmup[key].append(row)
		elif row["seriesRole"] == "transformed-level":
			transformed[key].append(row)
	for row in residuals:
		key = (row["fixtureId"], row["variantId"], row["windowIdentifier"], row["transformationIdentifier"])
		if row["seriesRole"] != "endpoint-aligned-residual":
			raise ValueError("D09 residual series role is unexpected")
		residual_by_key[key].append(row)
	for row in differences:
		key = (row["fixtureId"], row["variantId"], row["windowIdentifier"], row["transformationIdentifier"])
		difference_by_key[(key, row["domain"])].append(row)

	checks = []
	for fixture in analysis.FIXTURES:
		for variant in analysis.VARIANTS:
			for window in analysis.WINDOWS:
				for transform in analysis.TRANSFORMS:
					key = (fixture, variant, window, transform)
					if selected_keys is not None and key not in selected_keys:
						continue
					fitting_rows = sorted(fitting[(fixture, variant, window)],
						key=lambda r: int(r["scheduledSessionOrdinal"]))
					warmup_rows = warmup[key]
					raw_by_source = _unique_rows(fitting_rows + warmup_rows, f"{key}")
					raw_rows = sorted(raw_by_source.values(), key=lambda r: int(r["scheduledSessionOrdinal"]))
					if not raw_rows:
						raise ValueError(f"D09 raw source context is missing for {key}")
					for raw in raw_rows:
						_verify_source_mapping(raw, source_rows, date_to_ordinal)
					ordinals = [int(r["scheduledSessionOrdinal"]) for r in raw_rows]
					source_numbers = [_source_row_number(r) for r in raw_rows]
					if any(a >= b for a, b in zip(ordinals, ordinals[1:])) or any(
							a >= b for a, b in zip(source_numbers, source_numbers[1:])):
						raise ValueError(f"D09 raw source context is not ordered for {key}")
					raw_index = {number: index for index, number in enumerate(source_numbers)}
					output_rows = sorted(transformed[key], key=lambda r: int(r["localPointIndex"]))
					residual_rows = sorted(residual_by_key[key], key=lambda r: int(r["localPointIndex"]))
					if not output_rows or not residual_rows or len(output_rows) != len(residual_rows):
						raise ValueError(f"D09 transformed/residual waveform is incomplete for {key}")
					residual_by_source = {_source_row_number(row): row for row in residual_rows}
					width = analysis.TRANSFORM_WIDTHS[transform]
					expected_levels = []
					source_rounded_levels = []
					ideal_levels = []
					kernels = []
					all_operands = []
					for local_index, output_row in enumerate(output_rows):
						if int(output_row["localPointIndex"]) != local_index:
							raise ValueError(f"D09 transformed local point index is discontinuous for {key}")
						source_no = _source_row_number(output_row)
						end_index = raw_index.get(source_no)
						if end_index is None or end_index < width - 1:
							raise ValueError(f"D09 transformation context lacks the complete SMA operand stencil for {key}")
						operands = raw_rows[end_index - width + 1:end_index + 1]
						if _source_row_number(operands[-1]) != source_no:
							raise ValueError(f"D09 transformation endpoint does not match its physical source row for {key}")
						if (output_row["scheduledSessionOrdinal"] != operands[-1]["scheduledSessionOrdinal"] or
							output_row["sessionDate"] != operands[-1]["sessionDate"]):
							raise ValueError(f"D09 transformation endpoint mapping differs from its raw operand for {key}")
						values = [_number(item["value"]) for item in operands]
						if any(value is None for value in values):
							raise ValueError(f"D09 SMA operand is unavailable for a realized transformed point in {key}")
						source_mean = math.fsum(values) / width
						endpoint = int(output_row["scheduledSessionOrdinal"])
						contiguous = all(int(a["scheduledSessionOrdinal"]) + 1 == int(b["scheduledSessionOrdinal"])
							for a, b in zip(operands, operands[1:]))
						closed = None
						if fixture == "L01":
							closed = 100.0
						elif fixture in ("L02", "L03") and contiguous:
							a, slope = (100.0, 0.25) if fixture == "L02" else (180.0, -0.25)
							closed = analysis.linear_sma_level(a, slope, endpoint, width)
						elif fixture == "L04" and contiguous:
							closed = analysis.alternating_sma_level(120.0, 2.0, endpoint, width)
						if closed is not None and abs(closed - source_mean) > _accepted_tolerance(closed, source_mean):
							raise ValueError(f"frozen control formula disagrees with mapped operands for {key}/{endpoint}")
						expected = closed if closed is not None else source_mean
						if fixture in ("L05", "L06"):
							ideal = math.fsum(_source_formula(fixture, int(item["scheduledSessionOrdinal"]))
											 for item in operands) / width
						else:
							ideal = None
						expected_levels.append(expected)
						source_rounded_levels.append(source_mean)
						ideal_levels.append(ideal)
						kernels.append(contiguous)
						all_operands.append(operands)
						qualification = "contiguous scheduled-session transformation operands" if contiguous else (
							"support-qualified: actual mapped operands contain a scheduled-session gap")
						formula = "frozen constant level" if fixture == "L01" else (
							"closed-form contiguous SMA" if closed is not None else "actual mapped frozen-source SMA operands")
						check_row = {**output_row, "quantity": "transformed level"}
						checks.append(_make_check(fixture, variant, window, transform, "Levels", check_row,
							expected, source_mean, ideal, closed, [output_row], operands, qualification,
			formula, "Available"))

						residual = residual_by_source.get(source_no)
						if residual is None or int(residual["localPointIndex"]) != local_index:
							raise ValueError(f"D09 residual endpoint alignment differs from transformed output for {key}")
						raw_endpoint = _number(operands[-1]["value"])
						residual_expected = raw_endpoint - expected
						residual_source = raw_endpoint - source_mean
						residual_ideal = None if ideal is None else _source_formula(fixture, endpoint) - ideal
						residual_closed = None if closed is None else raw_endpoint - closed
						residual_row = {**residual, "quantity": "endpoint-aligned residual"}
						checks.append(_make_check(fixture, variant, window, transform, "EndpointAlignedResiduals",
							residual_row, residual_expected, residual_source, residual_ideal, residual_closed,
			[residual], operands, qualification, formula, "Available"))
					for domain, order in (("FirstDifferences", 1), ("SecondDifferences", 2)):
						series = sorted(difference_by_key[(key, domain)], key=lambda r: int(r["localPointIndex"]))
						for point_index, point in enumerate(series):
							local_index = int(point["localPointIndex"])
							if local_index != point_index or int(point["localNumericalIndex"]) != point_index:
								raise ValueError(f"D09 derivative local index is discontinuous for {key}/{domain}")
							stencil = output_rows[point_index:point_index + order + 1]
							if len(stencil) != order + 1:
								raise ValueError(f"D09 derivative lacks its complete transformed-point stencil for {key}/{domain}")
							endpoint_row = stencil[-1]
							if (_source_row_number(point) != _source_row_number(endpoint_row) or
								point["scheduledSessionOrdinal"] != endpoint_row["scheduledSessionOrdinal"] or
								point["sessionDate"] != endpoint_row["sessionDate"]):
								raise ValueError(f"D09 derivative endpoint is not aligned with its output stencil for {key}/{domain}")
							coefficients = ([-1.0, 1.0] if order == 1 else [1.0, -2.0, 1.0])
							expected = math.fsum(c * expected_levels[point_index + j]
												 for j, c in enumerate(coefficients))
							source_expected = math.fsum(c * source_rounded_levels[point_index + j]
												for j, c in enumerate(coefficients))
							ideal = None if fixture not in ("L05", "L06") else math.fsum(
								c * ideal_levels[point_index + j] for j, c in enumerate(coefficients))
							stencil_contiguous = all(int(a["scheduledSessionOrdinal"]) + 1 ==
								int(b["scheduledSessionOrdinal"]) for a, b in zip(stencil, stencil[1:]))
							context_contiguous = all(kernels[point_index:point_index + order + 1])
							if context_contiguous and stencil_contiguous and fixture in ("L02", "L03"):
								closed = (0.25 if fixture == "L02" else -0.25) if order == 1 else 0.0
								if abs(expected - closed) > _accepted_tolerance(expected, closed):
									raise ValueError(f"linear derivative formula disagrees with mapped stencils for {key}/{domain}")
							else:
								closed = None
							operands = [item for context in all_operands[point_index:point_index + order + 1]
									for item in context]
							qualification = "contiguous scheduled-session transformation and derivative stencils" if (
								context_contiguous and stencil_contiguous) else (
								"support-qualified: source operand context or derivative stencil crosses a scheduled-session gap")
							formula = "frozen constant derivative" if fixture == "L01" else (
								"closed-form contiguous linear derivative" if closed is not None else
								"difference of mapped transformed waveform points")
							if fixture == "L01":
								expected = 0.0
								closed = 0.0
							checks.append(_make_check(fixture, variant, window, transform, domain,
								{**point, "quantity": "first difference" if order == 1 else "second difference"},
								expected, source_expected, ideal, closed, stencil, operands, qualification,
				formula, point["seriesStatus"]))
	return checks


def _summary_rows(checks: list[dict]) -> list[dict]:
	groups = defaultdict(list)
	for row in checks:
		groups[(row["fixtureId"], row["variantId"], row["domain"])].append(row)
	result = []
	for key, rows in sorted(groups.items()):
		result.append({"fixtureId": key[0], "variantId": key[1], "domain": key[2],
			"expectedCheckCount": str(len(rows)),
			"evaluatedCheckCount": str(sum(row["checkStatus"] in ("Consistent", "Unexpected") for row in rows)),
			"consistentCheckCount": str(sum(row["checkStatus"] == "Consistent" for row in rows)),
			"qualifiedCheckCount": str(sum(row["checkStatus"] == "Consistent" and
				("support-qualified:" in row["supportQualification"] or "rounded frozen source" in row["supportQualification"])
				for row in rows)),
			"notApplicableCheckCount": str(sum(row["checkStatus"] == "NotApplicable" for row in rows)),
			"unavailableCheckCount": str(sum(row["checkStatus"] == "Unavailable" for row in rows)),
			"unexpectedCheckCount": str(sum(row["checkStatus"] == "Unexpected" for row in rows)),
			"sourceExtractionIdentity": ORIGINAL_IDENTITY})
	return result


def _c01_association_rows(d04: list[dict], d07: list[dict]) -> tuple[list[dict], list[dict]]:
	projected = []
	for role in ("complete-fourway-primary", "pair-specific-supplementary"):
		projected.extend(analysis._c01_population_view(d04, d07, role))
	projected.sort(key=lambda r: (analysis.FIXTURES.index(r["fixtureId"]),
		analysis.VARIANTS.index(r["variantId"]), int(r["scheduleOrdinal"]),
		analysis.WINDOWS.index(r["windowIdentifier"]),
		analysis.TRANSFORMS.index(r["transformationIdentifier"]), r["metricIdentifier"], r["populationRole"]))
	if len(projected) != 39744:
		raise ValueError("D04-to-D07 C01 role projection inventory differs from the accepted selected table")
	terminal = [row for row in projected if row["variantId"] == "baseline" and
		row["scheduleOrdinal"] == str(analysis.TERMINAL_CANDIDATE) and row["windowIdentifier"] == "W02" and
		row["transformationIdentifier"] in analysis.TRANSFORMS[1:]]
	if len(terminal) != 6 * 3 * 4 * 2:
		raise ValueError("terminal baseline W02 C01 role association inventory is incomplete")
	return projected, terminal


def _c01_membership_rows(d07: list[dict], d07c: list[dict]) -> list[dict]:
	coverage = {}
	for row in d07c:
		key = (row["fixtureId"], row["variantId"], row["populationKey"])
		if key in coverage:
			raise ValueError(f"duplicate D07C C01 primary coverage record: {key}")
		coverage[key] = row
	rows = []
	for fixture in analysis.FIXTURES:
		key = "P-C01-W02-FOURWAY"
		matches = [r for r in d07 if r["fixtureId"] == fixture and r["variantId"] == "baseline" and
			r["scheduleOrdinal"] == str(analysis.TERMINAL_CANDIDATE) and r["populationKey"] == key]
		if len(matches) != 1:
			raise ValueError(f"terminal D07 C01 primary membership is missing/duplicated for {fixture}")
		membership = matches[0]
		coverage_row = coverage.get((fixture, "baseline", key))
		if coverage_row is None:
			raise ValueError(f"D07C C01 primary coverage is missing for {fixture}")
		rows.append({
			"fixtureId": fixture, "variantId": "baseline", "scheduledOriginIndex": str(analysis.TERMINAL_CANDIDATE),
			"populationKey": key, "supportRole": membership["supportRole"],
			"expectedEligible": membership["expectedEligible"], "realizedMember": membership["realizedMember"],
			"realizedState": membership["realizedState"],
			"expectedPopulationIdentity": membership["expectedPopulationIdentity"],
			"realizedPopulationIdentity": membership["realizedPopulationIdentity"],
			"expectedOrigins": coverage_row["expectedOrigins"],
			"expectedEligibleOrigins": coverage_row["expectedEligibleOrigins"],
			"realizedMemberOrigins": coverage_row["realizedMemberOrigins"],
			"excludedOrigins": coverage_row["excludedOrigins"],
			"D07SourceRow": membership["_sourceRowNumber"], "D07CSourceRow": coverage_row["_sourceRowNumber"],
			"sourceExtractionIdentity": ORIGINAL_IDENTITY})
	if any(row["expectedEligible"] != "true" or row["realizedMember"] != "true" or
		row["realizedState"] != "Succeeded" for row in rows):
		raise ValueError("terminal baseline C01 primary population membership is not successful for all six fixtures")
	if any((row["expectedOrigins"], row["expectedEligibleOrigins"], row["realizedMemberOrigins"],
			row["excludedOrigins"]) != ("23", "19", "19", "4") for row in rows):
		raise ValueError("terminal baseline C01 primary D07C coverage differs from the accepted inventory")
	return rows


def _render_c01_charts(rows: list[dict], output: Path) -> list[dict]:
	import matplotlib
	matplotlib.use("Agg")
	import matplotlib.pyplot as plt
	from matplotlib.lines import Line2D

	charts = []
	for metric, filename, ylabel in ((analysis.METRIC_C01_RATIO, "r1_c01_roughness_ratios.png", "Roughness ratio"),
		(analysis.METRIC_C01_DIRECTION, "r1_c01_direction_agreement.png", "Direction agreement fraction")):
		fig, axes = plt.subplots(6, 2, figsize=(14, 19), sharex=True, sharey="row")
		for i, fixture in enumerate(analysis.FIXTURES):
			for j, role in enumerate(("complete-fourway-primary", "pair-specific-supplementary")):
				ax = axes[i, j]
				for window in analysis.WINDOWS:
					for transform in analysis.TRANSFORMS[1:]:
						series = [r for r in rows if r["fixtureId"] == fixture and r["variantId"] == "baseline" and
							r["windowIdentifier"] == window and r["transformationIdentifier"] == transform and
							r["populationRole"] == role and r["metricIdentifier"] == metric]
						series.sort(key=lambda r: int(r["scheduleOrdinal"]))
						if series:
							ax.plot([int(r["scheduleOrdinal"]) for r in series],
								[_value_for_view(r) for r in series], color=analysis.WINDOW_COLORS[window],
								linestyle=analysis.TRANSFORM_STYLES[transform], linewidth=0.8)
				ax.set_title(f"{fixture} / {role}", fontsize=8)
				ax.grid(True, alpha=0.2)
				if j == 0:
					ax.set_ylabel(ylabel)
				if i == 5:
					ax.set_xlabel("Scheduled candidate index")
		fig.legend(handles=[Line2D([0], [0], color=analysis.WINDOW_COLORS[w], label=w) for w in analysis.WINDOWS] +
			[Line2D([0], [0], color="black", linestyle=analysis.TRANSFORM_STYLES[e], label=e)
				for e in analysis.TRANSFORMS[1:]], loc="upper center", ncol=8)
		fig.suptitle(f"C01 {metric}; D07-associated complete-fourway primary and pair-specific supports", y=1.005)
		fig.tight_layout(rect=(0, 0, 1, 0.985))
		path = output / filename
		fig.savefig(path, dpi=140, bbox_inches="tight")
		plt.close(fig)
		digest, size = analysis.sha256_file(path)
		charts.append({"path": filename, "sha256": digest, "bytes": size,
			"sourceTables": ["r1_C01_population_associations.csv.gz"], "environmentDependent": True})
	return charts


def _value_for_view(row: dict) -> float | None:
	return analysis.accepted_float(row["viewValueJson"], row["viewStatus"])


def _gzip_content_digest(path: Path) -> tuple[str, int]:
	digest = hashlib.sha256()
	size = 0
	with gzip.open(path, "rb") as stream:
		while block := stream.read(1024 * 1024):
			digest.update(block)
			size += len(block)
	return digest.hexdigest(), size


def _write_tables(output: Path, tables: dict[str, tuple[list[dict], list[str] | None]]) -> list[dict]:
	artifacts = []
	for name, (rows, columns) in tables.items():
		path = output / name
		if columns is None:
			if not rows:
				raise ValueError(f"cannot write an untyped empty R1 table: {name}")
			columns = list(rows[0])
		analysis._write_csv(path, rows, columns)
		content_digest, content_bytes = _gzip_content_digest(path)
		digest, size = analysis.sha256_file(path)
		artifacts.append({"path": name, "sha256": digest, "bytes": size,
			"contentSha256": content_digest, "contentBytes": content_bytes, "rowCount": len(rows)})
	return artifacts


def _render_report(path: Path, identity: str, verification: dict, checks: list[dict],
				   summaries: list[dict], rounding_checks: list[dict], c01_rows: list[dict],
				   memberships: list[dict], source_revision: dict, resources: dict) -> None:
	counts = {
		"expected": len(checks),
		"evaluated": sum(r["checkStatus"] in ("Consistent", "Unexpected") for r in checks),
		"consistent": sum(r["checkStatus"] == "Consistent" for r in checks),
		"qualified": sum(r["checkStatus"] == "Consistent" and
			("support-qualified:" in r["supportQualification"] or "rounded frozen source" in r["supportQualification"])
			for r in checks),
		"notApplicable": sum(r["checkStatus"] == "NotApplicable" for r in checks),
		"unavailable": sum(r["checkStatus"] == "Unavailable" for r in checks),
		"unexpected": sum(r["checkStatus"] == "Unexpected" for r in checks),
	}
	if counts["unexpected"]:
		raise ValueError(f"R1 analytical verification found {counts['unexpected']} unexpected checks; publication stopped")
	if counts["expected"] != 273000 or counts["evaluated"] != counts["expected"] or counts["consistent"] != counts["expected"]:
		raise ValueError(f"R1 waveform check inventory/status counts differ from the accepted D09 point inventory: {counts}")
	lines = [
		"# Aetherion A2.1.2.2a.3.3 CP2.1 R1 — Mathematical Control Investigation Refinement", "",
		f"**R1 refinement identity:** `{identity}`<br>",
		f"**Original CP2.1 analysis identity (preserved):** `{ORIGINAL_ANALYSIS_IDENTITY}`<br>",
		f"**Starting CP2.1 implementation revision:** `{source_revision['revision']}`<br>",
		f"**Predeclared expectations revision:** `{EXPECTATIONS_REVISION}`<br>",
		f"**Accepted D01–D10 identity:** `{ORIGINAL_IDENTITY}`<br>",
		f"**Accepted D11 identity:** `{D11_IDENTITY}`", "",
		"This is a separately versioned descriptive refinement over the accepted CP1 evidence. It does not replace the original CP2.1 report, manifest, tables, charts, or inputs. No production numerical execution, evidence regeneration, forecasting, or selection was performed.", "",
		"## Input integrity and scope", "",
		f"Fresh read-only D01–D10 verification passed: {verification['d01']['experimentCount']} experiments, {verification['d01']['datasetCount']} datasets, {verification['d01']['datasetRows']:,} rows, {verification['d01']['datasetBytes']:,} bytes; identity `{verification['d01']['verifiedExtractionIdentity']}`.",
		f"Accepted-complete D11 verification passed: `acceptedComplete={str(verification['d11']['acceptedComplete']).lower()}`, {verification['d11']['rowCount']:,} rows, {verification['d11']['acceptedD06RowsReconciled']:,} D06 associations reconciled; identity `{verification['d11']['agreementExtractionIdentity']}`.",
		"The unchanged accepted inventories contain 45 experiments, 2,617,590 D01–D10 records, 99,360 D11 records, and 2,716,950 combined derived records. The selected CP2.1 scope remains 18 experiments / 414 origins / 6,624 configuration slots / 4,866 eligible, attempted, and successful configurations / 1,758 ineligible / 33,696 aggregate records / 775,008 aggregate-origin associations.", "",
		"## F1 — Terminal D09 analytical waveform checks", "",
		"All applicable terminal-origin 22 points were checked across L01–L06, baseline/compressed-D180/delayed-D249, W01–W04, E01–E04, and the accepted transformed-level, endpoint-aligned-residual, first-difference, and second-difference domains. Each point retains mapped physical source rows, scheduled-session ordinals, complete SMA operands, derivative stencils, explicit status, and the unchanged accepted tolerance `1e-10 + 1e-11·max(|actual|,|expected|)`. The per-point D09 check is not an all-origin coverage claim.", "",
		f"Counts (qualified is a subset of consistent): expected **{counts['expected']:,}**, evaluated **{counts['evaluated']:,}**, consistent **{counts['consistent']:,}**, qualified **{counts['qualified']:,}**, not applicable **{counts['notApplicable']:,}**, unavailable **{counts['unavailable']:,}**, unexpected **{counts['unexpected']:,}**.",
		"A contiguous SMA formula is used only when every source operand's authoritative scheduled-session ordinal is consecutive. Derivative closed forms additionally require every transformation operand context and the full derivative stencil to be contiguous. Compressed-D180 gaps are therefore qualified from mapped source operands, not inferred from output-coordinate adjacency. Alternating parity is based on scheduled-session ordinals.", "",
		"For L05/L06, the ideal mathematical waveform, the expected response of the actual six-decimal frozen source values, and accepted D09 numerical output are separate columns in the machine table. Nearest-six-decimal quantization contributes at most 0.5×10⁻⁶ per source value; a separate 10⁻¹² binary64 arithmetic guard is included. This yields bounds scaled by the absolute coefficient norm (levels 0.500001×10⁻⁶, residuals/first differences 1.000002×10⁻⁶, second differences 2.000004×10⁻⁶). These source-representation bounds are not additions to or reinterpretations of the accepted numerical tolerance. All periodic raw source points and all derived periodic waveform checks remained within their respective bounds.", "",
		"The ideal sinusoidal response table from the original analysis remains the predeclared frequency-response reference; no FFT, spectral estimation, or curve fitting was used. Periodic ideal values here are evaluated only at the frozen scheduled ordinals and actual mapped operand sets. All 3,070 periodic raw source-point comparisons were consistent with the separate source-rounding bound.", "",
		"### Analytical check counts by fixture, variant, and domain", "",
		"| Fixture | Variant | Domain | Expected | Evaluated | Consistent | Qualified | N/A | Unavailable | Unexpected |", "|---|---|---|---:|---:|---:|---:|---:|---:|---:|"]
	for row in summaries:
		lines.append("| {fixtureId} | {variantId} | {domain} | {expectedCheckCount} | {evaluatedCheckCount} | {consistentCheckCount} | {qualifiedCheckCount} | {notApplicableCheckCount} | {unavailableCheckCount} | {unexpectedCheckCount} |".format(**row))
	lines.extend(["", "## F2 — C01 primary population selection", "",
		"The original report and chart searched D04 for a duplicated `complete-fourway-primary` row. Accepted D04 intentionally stores one matched-support record per C01 pair, labels its stored `populationRole` `pair-specific-supplementary`, and associates the shared primary population through `sharedPrimaryPopulationKey`. D07 is the authoritative per-origin membership and lifecycle record for that primary key. The selector defect therefore made the primary display appear unavailable; accepted production evidence is internally consistent.",
		"The R1 view joins the D04 shared primary key to the same experiment/origin's D07 `complete-fourway-primary` membership. It displays the D04 metric only when primary membership is expected and realized with state `Succeeded`; otherwise the primary view is an explicit unavailable gap. Pair-specific supplementary values remain separate and are never substituted. The D04 support identities/counts and D07 expected/realized population identities/source rows are preserved in `r1_C01_population_associations.csv.gz` and `r1_C01_terminal_population_reconciliation.csv.gz`.", "",
		"At terminal baseline W02, all six fixtures have expected and realized primary membership (`Succeeded`). Each D07C population has 23 expected origins, 19 expected-eligible, 19 realized members, and 4 excluded origins. The 18 comparisons are six fixtures × E02/E03/E04; each comparison retains the accepted metric status and its actual matched-support point counts. In particular, L01 roughness ratio/reduction remain `MathematicallyUndefined` at 125/125 support; direction agreement is `Available` at 125/125; net-change difference is `Available` at 126/126. Undefined values are not imputed.", "",
		"### D07 complete-fourway primary population membership at terminal baseline W02", "",
		"| Fixture | Population key | Expected | Realized | State | Expected origins | Eligible | Realized | Excluded | D07 source row | D07C source row |", "|---|---|---|---|---|---:|---:|---:|---:|---:|---:|"])
	for row in memberships:
		lines.append("| {fixtureId} | {populationKey} | {expectedEligible} | {realizedMember} | {realizedState} | {expectedOrigins} | {expectedEligibleOrigins} | {realizedMemberOrigins} | {excludedOrigins} | {D07SourceRow} | {D07CSourceRow} |".format(**row))
	lines.extend(["", "### Corrected terminal baseline W02 C01 primary comparisons", "",
		"| Fixture | SMA | Roughness ratio (status; realized/expected points) | Reduction (status) | Direction agreement (status; matching/total pairs) | Net-change difference (status; realized/expected points) |",
		"|---|---|---|---|---|---|"])
	primary_rows = [r for r in c01_rows if r["populationRole"] == "complete-fourway-primary"]
	def find_c01(fixture: str, transform: str, metric: str) -> dict | None:
		return next((r for r in primary_rows if r["fixtureId"] == fixture and r["variantId"] == "baseline" and
			r["scheduleOrdinal"] == str(analysis.TERMINAL_CANDIDATE) and r["windowIdentifier"] == "W02" and
			r["transformationIdentifier"] == transform and r["metricIdentifier"] == metric), None)
	def display_c01(row: dict | None, support: bool = True) -> str:
		if row is None:
			return "NA [Unavailable]"
		value = analysis.accepted_float(row["viewValueJson"], row["viewStatus"])
		label = "NA" if value is None else f"{value:.9g}"
		if support and row["viewRealizedCount"] != analysis.NULL:
			label += f"; {row['viewRealizedCount']}/{row['viewExpectedCount']}"
		return f"{label} [{row['viewStatus']}]"
	for fixture in analysis.FIXTURES:
		for transform in analysis.TRANSFORMS[1:]:
			ratio = find_c01(fixture, transform, analysis.METRIC_C01_RATIO)
			reduction = find_c01(fixture, transform, analysis.METRIC_C01_REDUCTION)
			direction = find_c01(fixture, transform, analysis.METRIC_C01_DIRECTION)
			net_change = find_c01(fixture, transform, analysis.METRIC_C01_NET_CHANGE)
			lines.append(f"| {fixture} | {transform} | {display_c01(ratio)} | {display_c01(reduction, False)} | "
				f"{display_c01(direction)}; {analysis._direction_contingency_count_label(direction)} | "
				f"{display_c01(net_change)} |")
	lines.extend(["", "The corrected baseline C01 charts are `r1_c01_roughness_ratios.png` and `r1_c01_direction_agreement.png`; both are source-associated to `r1_C01_population_associations.csv.gz` in the R1 manifest. Their primary panels use the D07 association; undefined, unavailable, and nonmember cases remain gaps. The original CP2.1 charts are preserved as historical evidence.", "",
		"## F3 — Inventory wording correction", "",
		"There are six baseline fixtures (L01–L06), each with 271 successful eligible configurations. Each of the six compressed-D180 and six delayed-D249 fixtures has 270. The accepted total is `6 × (271 + 270 + 270) = 4,866` successful configurations. The earlier phrase ‘three baseline fixtures’ was incorrect and is not carried forward here; the original report copy remains unchanged and is retained historically.", "",
		"## Provenance and evidence preservation", "",
		f"R1 binds the original CP2.1 identity `{ORIGINAL_ANALYSIS_IDENTITY}`, accepted D01–D10 identity `{ORIGINAL_IDENTITY}`, accepted D11 identity `{D11_IDENTITY}`, and predeclared expectations revision `{EXPECTATIONS_REVISION}`. It uses only the already verified terminal D09 tables and accepted D04/D07/D07C records. The R1 manifest binds every deterministic output table and chart source association. The original analysis package is unchanged.",
		f"R1 accepted-input verification and analytical preparation took {resources['analysisElapsedSeconds']:.3f} seconds; peak observed working set was {resources['peakMemory']['peakObservedWorkingSetBytes']:,} bytes. Chart rendering/output publication is not separately timed. These are measurements, not guarantees.",
		"No C# rebuild, TensorSpace test, numerical experiment rerun, evidence regeneration, or production code change occurred. The inherited 667-test C# regression and TensorSpace T5 verification remain inherited evidence and were not rerun.", "",
		"## Limitations", "",
		"Terminal waveform checks do not constitute point-level verification at every historical origin. Compressed-source gaps are explicitly qualified and comprehensive cross-family availability characterization remains CP2.4. The periodic ideal comparison is limited by frozen six-decimal source representation and binary64 arithmetic. Results remain descriptive synthetic-control observations only; no inferential, predictive, real-market, or preferred-window/transformation claims are made.", ""])
	path.write_text("\n".join(lines), encoding="utf-8", newline="\n")


def _implementation_inventory() -> list[dict]:
	paths = (Path(__file__).resolve(), Path(analysis.__file__).resolve(),
		Path(__file__).with_name("refinement_r1_tests.py"), Path(__file__).with_name("refinement_r1_schema.v1.json"))
	return [{"path": p.relative_to(REPO_ROOT).as_posix(), "sha256": analysis.sha256_file(p)[0], "bytes": p.stat().st_size}
		for p in paths]


def _analysis_identity(manifest: dict) -> str:
	payload = json.loads(_json(manifest))
	for key in ("charts", "report", "resources", "analysisIdentity", "refinementIdentity"):
		payload.pop(key, None)
	return R1_IDENTITY_SCHEMA + ":" + hashlib.sha256(_json(payload).encode("utf-8")).hexdigest()


def _git_provenance() -> dict:
	revision = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=REPO_ROOT, text=True).strip()
	branch = subprocess.check_output(["git", "branch", "--show-current"], cwd=REPO_ROOT, text=True).strip()
	status = subprocess.check_output(["git", "status", "--porcelain", "--untracked-files=all"], cwd=REPO_ROOT, text=True)
	if branch != "draft/A2.1.2.2a.3.3-CP2.1" or status:
		raise ValueError("R1 publication requires a clean committed implementation on the CP2.1 draft branch")
	return {"revision": revision, "branch": branch, "workingTree": "clean"}


def _verify_accepted_inputs(original_output: Path, d11_output: Path, artifact_root: Path,
							ledger: Path, source_fixtures: Path) -> dict:
	preflight = REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_1_preflight"
	compact = REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1" / "derived_extraction_manifest.v1.json"
	original = analysis.extraction.verify_derived_evidence(original_output, source_fixtures, preflight,
		artifact_root, ledger, compact)
	d11 = analysis.extraction.verify_c03_agreement_evidence(d11_output, original_output, source_fixtures,
		preflight, artifact_root, ledger, "accepted-complete")
	if original.get("verifiedExtractionIdentity") != ORIGINAL_IDENTITY:
		raise ValueError("accepted D01-D10 verification returned an unexpected extraction identity")
	if d11.get("agreementExtractionIdentity") != D11_IDENTITY or d11.get("acceptedComplete") is not True:
		raise ValueError("D11 verification did not return the accepted-complete identity")
	if d11.get("acceptedD06RowsReconciled") != 99360 or d11.get("rowCount") != 99360:
		raise ValueError("accepted-complete D11 row/association inventory differs")
	return {"d01": original, "d11": d11}


def _write_manifest(path: Path, manifest: dict) -> None:
	path.write_text(json.dumps(manifest, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False) + "\n",
		encoding="utf-8", newline="\n")


def verify_r1_output(directory: Path, report_copy_path: Path | None = None) -> dict:
	manifest = analysis._read_json(directory / "r1_manifest.v1.json")
	if manifest.get("schema") != R1_SCHEMA or manifest.get("schemaVersion") != 1:
		raise ValueError("R1 refinement manifest schema/version is unsupported")
	if manifest.get("originalAnalysisIdentity") != ORIGINAL_ANALYSIS_IDENTITY:
		raise ValueError("R1 original CP2.1 analysis identity mismatch")
	if manifest.get("acceptedInputs", {}).get("originalExtractionIdentity") != ORIGINAL_IDENTITY or \
		manifest.get("acceptedInputs", {}).get("d11ExtractionIdentity") != D11_IDENTITY:
		raise ValueError("R1 accepted extraction identity mismatch")
	verification = manifest.get("verification", {})
	if (verification.get("d11AcceptedComplete") is not True or verification.get("d01ExperimentCount") != 45 or
		verification.get("d11RowCount") != 99360 or verification.get("acceptedD06RowsReconciled") != 99360):
		raise ValueError("R1 manifest does not bind complete accepted D01-D11 verification")
	checks = manifest.get("scientificChecks", {})
	if (checks.get("expected") != 273000 or checks.get("evaluated") != 273000 or
		checks.get("consistent") != 273000 or checks.get("notApplicable") != 0 or
		checks.get("unavailable") != 0 or checks.get("unexpected") != 0 or
		checks.get("periodicSourcePointChecks") != 3070 or checks.get("periodicSourcePointConsistent") != 3070):
		raise ValueError("R1 manifest analytical check counts differ from the expected complete terminal inventory")
	schema_path = Path(__file__).with_name("refinement_r1_schema.v1.json")
	if manifest.get("r1Schema") != {"path": schema_path.name, "sha256": analysis.sha256_file(schema_path)[0],
		"bytes": schema_path.stat().st_size}:
		raise ValueError("R1 output schema association differs from committed bytes")
	for item in manifest.get("tables", []):
		path = directory / item["path"]
		analysis._assert_digest(path, item["sha256"], item["bytes"])
		if _gzip_content_digest(path) != (item["contentSha256"], item["contentBytes"]):
			raise ValueError(f"R1 decoded table digest/size mismatch: {path.name}")
		with gzip.open(path, "rt", encoding="utf-8", newline="") as stream:
			if sum(1 for _ in csv.DictReader(stream)) != item.get("rowCount"):
				raise ValueError(f"R1 deterministic table row count mismatch: {path.name}")
	expected_tables = {"r1_analytical_verification.csv.gz", "r1_analytical_summary.csv.gz",
		"r1_periodic_source_rounding.csv.gz", "r1_C01_population_associations.csv.gz",
		"r1_C01_terminal_population_reconciliation.csv.gz", "r1_C01_terminal_primary_membership.csv.gz"}
	if {item["path"] for item in manifest.get("tables", [])} != expected_tables:
		raise ValueError("R1 deterministic table inventory is incomplete or unexpected")
	table_names = {item["path"] for item in manifest.get("tables", [])}
	for chart in manifest.get("charts", []):
		analysis._assert_digest(directory / chart["path"], chart["sha256"], chart["bytes"])
		if not chart.get("sourceTables") or not set(chart["sourceTables"]).issubset(table_names):
			raise ValueError(f"R1 chart source-table association is invalid: {chart['path']}")
	if {chart["path"] for chart in manifest.get("charts", [])} != {
		"r1_c01_roughness_ratios.png", "r1_c01_direction_agreement.png"}:
		raise ValueError("R1 chart inventory is incomplete or unexpected")
	report = manifest.get("report", {})
	analysis._assert_digest(directory / report.get("path", "r1_report.md"), report.get("sha256", ""), report.get("bytes"))
	if report_copy_path is not None:
		analysis._assert_digest(report_copy_path, report.get("copySha256", ""), report.get("copyBytes"))
	identity = _analysis_identity(manifest)
	if identity != manifest.get("refinementIdentity"):
		raise ValueError("R1 refinement identity does not match deterministic provenance")
	return {"refinementIdentity": identity, "tableCount": len(manifest.get("tables", [])),
		"chartCount": len(manifest.get("charts", [])), "acceptedComplete": verification["d11AcceptedComplete"]}


def run_r1(original_analysis_package: Path, source_fixtures: Path, original_output: Path, d11_output: Path,
		   artifact_root: Path, ledger: Path, output: Path, report_copy_path: Path) -> dict:
	if output.exists() or report_copy_path.exists():
		raise ValueError("R1 output and report-copy destinations must not already exist")
	implementation = _git_provenance()
	started = time.perf_counter()
	verification = _verify_accepted_inputs(original_output, d11_output, artifact_root, ledger, source_fixtures)
	original_analysis = analysis.verify_analysis_output(original_analysis_package)
	if original_analysis["analysisIdentity"] != ORIGINAL_ANALYSIS_IDENTITY:
		raise ValueError("verified original CP2.1 analysis package has an unexpected identity")
	input_verification = analysis.verify_inputs(original_output, d11_output,
		REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1" / "derived_extraction_manifest.v1.json",
		REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1" / "c03_agreement_manifest_summary.v1.json",
		REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1" / "derived_extraction_schema.v1.json",
		REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1" / "c03_agreement_schema.v1.json")
	manifest_original = analysis._read_json(original_analysis_package / "analysis_manifest.v1.json")
	if manifest_original["analysisIdentity"] != ORIGINAL_ANALYSIS_IDENTITY:
		raise ValueError("original CP2.1 analysis manifest identity changed")
	levels = _read_csv_gz(original_analysis_package / "waveform_levels.csv.gz")
	residuals = _read_csv_gz(original_analysis_package / "waveform_residuals.csv.gz")
	differences = _read_csv_gz(original_analysis_package / "waveform_differences.csv.gz")
	d04 = _read_csv_gz(original_analysis_package / "D04_C01_transformations.csv.gz")
	d07 = _read_csv_gz(original_analysis_package / "D07_selected_membership.csv.gz")
	d07c = _read_csv_gz(original_analysis_package / "D07C_selected_coverage.csv.gz")
	inventory = _read_csv_gz(original_analysis_package / "scope_inventory.csv.gz")
	if (len(levels), len(residuals), len(differences), len(d04)) != (85992, 68466, 136068, 19872):
		raise ValueError("verified original D09 or C01 table inventory differs from the accepted selection")
	calendar_path = source_fixtures / "long_history_session_dates.txt"
	calendar_bytes = calendar_path.read_bytes()
	if hashlib.sha256(calendar_bytes).hexdigest() != analysis.EXPECTED_DATE_LIST_SHA256 or len(calendar_bytes) != 5687:
		raise ValueError("frozen session calendar digest/size differs from accepted evidence")
	date_to_ordinal = {date: ordinal for ordinal, date in enumerate(calendar_bytes.decode("ascii").splitlines())}
	source_rows, rounding_checks = _load_frozen_sources(source_fixtures, inventory, date_to_ordinal)
	checks = build_waveform_checks(levels, residuals, differences, source_rows, date_to_ordinal)
	if len(checks) != 273000:
		raise ValueError(f"R1 check point inventory differs from D09: {len(checks)}")
	unexpected = [row for row in checks if row["checkStatus"] == "Unexpected"]
	if unexpected:
		raise ValueError(f"R1 analytical verification found {len(unexpected)} unexpected results; first={unexpected[0]}")
	summaries = _summary_rows(checks)
	c01_rows, terminal_c01 = _c01_association_rows(d04, d07)
	memberships = _c01_membership_rows(d07, d07c)
	if len(rounding_checks) != 3070:
		raise ValueError(f"periodic frozen-source rounding inventory differs: {len(rounding_checks)}")
	analysis_elapsed = time.perf_counter() - started
	output.parent.mkdir(parents=True, exist_ok=True)
	staging = Path(tempfile.mkdtemp(prefix=f".{output.name}.staging-", dir=output.parent))
	try:
		table_records = _write_tables(staging, {
			"r1_analytical_verification.csv.gz": (checks, list(CHECK_COLUMNS)),
			"r1_analytical_summary.csv.gz": (summaries, None),
			"r1_periodic_source_rounding.csv.gz": (rounding_checks, None),
			"r1_C01_population_associations.csv.gz": (c01_rows, None),
			"r1_C01_terminal_population_reconciliation.csv.gz": (terminal_c01, None),
			"r1_C01_terminal_primary_membership.csv.gz": (memberships, None),
		})
		charts = _render_c01_charts(c01_rows, staging)
		schema_path = Path(__file__).with_name("refinement_r1_schema.v1.json")
		schema_digest, schema_bytes = analysis.sha256_file(schema_path)
		provenance = {
			"schema": R1_SCHEMA, "schemaVersion": 1, "originalAnalysisIdentity": ORIGINAL_ANALYSIS_IDENTITY,
			"implementation": {**implementation, "inventory": _implementation_inventory()},
			"r1Schema": {"path": schema_path.name, "sha256": schema_digest, "bytes": schema_bytes},
			"acceptedInputs": {"originalExtractionIdentity": ORIGINAL_IDENTITY,
				"d11ExtractionIdentity": D11_IDENTITY,
				"originalAnalysisPackageIdentity": original_analysis["analysisIdentity"],
				"predeclaredExpectationsRevision": EXPECTATIONS_REVISION,
				"sourceCalendarSha256": hashlib.sha256(calendar_bytes).hexdigest(),
				"sourceCalendarBytes": len(calendar_bytes)},
			"verification": {"d01Identity": verification["d01"]["verifiedExtractionIdentity"],
				"d01VerificationImplementationSha256": verification["d01"]["verificationImplementationSha256"],
				"d01ExperimentCount": verification["d01"]["experimentCount"],
				"d01DatasetCount": verification["d01"]["datasetCount"],
				"d01DatasetRows": verification["d01"]["datasetRows"],
				"d01DatasetBytes": verification["d01"]["datasetBytes"],
				"d11Identity": verification["d11"]["agreementExtractionIdentity"],
				"d11VerificationImplementationSha256": verification["d11"]["verificationImplementationSha256"],
				"d11AcceptedComplete": verification["d11"]["acceptedComplete"],
				"d11RowCount": verification["d11"]["rowCount"],
				"acceptedD06RowsReconciled": verification["d11"]["acceptedD06RowsReconciled"],
				"selectedDerivedRecordCount": 2716950},
			"tables": table_records,
			"charts": charts,
			"report": {"path": "r1_report.md"},
			"scientificChecks": {"pointCheckCount": len(checks),
				"expected": len(checks), "evaluated": sum(r["checkStatus"] in ("Consistent", "Unexpected") for r in checks),
				"consistent": sum(r["checkStatus"] == "Consistent" for r in checks),
				"qualified": sum(r["checkStatus"] == "Consistent" and ("support-qualified:" in r["supportQualification"] or
					"rounded frozen source" in r["supportQualification"]) for r in checks),
				"notApplicable": sum(r["checkStatus"] == "NotApplicable" for r in checks),
				"unavailable": sum(r["checkStatus"] == "Unavailable" for r in checks),
				"unexpected": sum(r["checkStatus"] == "Unexpected" for r in checks),
				"periodicSourcePointChecks": len(rounding_checks),
				"periodicSourcePointConsistent": sum(r["checkStatus"] == "Consistent" for r in rounding_checks)},
			"resources": {"analysisElapsedSeconds": analysis_elapsed,
				"peakMemory": analysis._memory_observation()},
		}
		identity = _analysis_identity(provenance)
		provenance["refinementIdentity"] = identity
		_render_report(staging / "r1_report.md", identity, verification, checks, summaries,
			rounding_checks, terminal_c01, memberships, implementation, provenance["resources"])
		report_digest, report_bytes = analysis.sha256_file(staging / "r1_report.md")
		provenance["report"].update({"sha256": report_digest, "bytes": report_bytes,
			"copyRelativePath": report_copy_path.relative_to(REPO_ROOT).as_posix(),
			"copySha256": report_digest, "copyBytes": report_bytes})
		_write_manifest(staging / "r1_manifest.v1.json", provenance)
		verify_r1_output(staging)
		os.replace(staging, output)
		try:
			analysis._atomic_write_bytes(report_copy_path, (output / "r1_report.md").read_bytes())
			verify_r1_output(output, report_copy_path)
		except Exception:
			if report_copy_path.exists():
				report_copy_path.unlink()
			shutil.rmtree(output)
			raise
		return {"refinementIdentity": identity, "output": str(output), "reportCopy": str(report_copy_path),
			"tableCount": len(table_records), "chartCount": len(charts), "pointCheckCount": len(checks),
			"analysisElapsedSeconds": analysis_elapsed}
	except Exception:
		if staging.exists():
			shutil.rmtree(staging)
		raise


def main(argv: list[str] | None = None) -> int:
	parser = argparse.ArgumentParser(description=__doc__)
	subparsers = parser.add_subparsers(dest="command", required=True)
	build = subparsers.add_parser("build")
	for name in ("analysis-package", "source-fixtures", "original-output", "d11-output", "artifact-root", "ledger", "output", "report-copy"):
		build.add_argument(f"--{name}", type=Path, required=True)
	verify = subparsers.add_parser("verify")
	verify.add_argument("--output", type=Path, required=True)
	verify.add_argument("--report-copy", type=Path)
	args = parser.parse_args(argv)
	try:
		if args.command == "verify":
			result = verify_r1_output(args.output, args.report_copy)
		else:
			result = run_r1(args.analysis_package, args.source_fixtures, args.original_output, args.d11_output,
				args.artifact_root, args.ledger, args.output, args.report_copy)
		print(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False))
		return 0
	except (OSError, ValueError, KeyError, TypeError, IndexError, json.JSONDecodeError,
			analysis.extraction.ExtractionError, RuntimeError) as error:
		print(f"CP2.1 R1 refinement failed: {error}", file=sys.stderr)
		return 1


if __name__ == "__main__":
	raise SystemExit(main())