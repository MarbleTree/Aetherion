#!/usr/bin/env python3
"""Versioned CP2.2 R1 research refinements over accepted evidence only."""

from __future__ import annotations

import argparse
import csv
import datetime as dt
import gzip
import hashlib
import json
import math
import os
from pathlib import Path
import platform
import shutil
import subprocess
import sys
import tempfile
import time
from collections import Counter, defaultdict

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.lines import Line2D

REPO_ROOT = Path(__file__).resolve().parents[3]
CP2_RESEARCH_DIR = Path(__file__).resolve().parent
CP21_RESEARCH_DIR = REPO_ROOT / "Aetherion" / "research" / "cp2_1"
if str(CP21_RESEARCH_DIR) not in sys.path:
	sys.path.insert(0, str(CP21_RESEARCH_DIR))
import analysis as cp21
import refinement_r1 as cp21r1
from Aetherion.research.cp2_2 import analysis as cp2

R1_SCHEMA = "aetherion.a2.long-history-cp2-2-refinement-manifest.v1"
R1_IDENTITY_SCHEMA = "aetherion.a2.long-history-cp2-2-refinement.v1"
R1_EXPECTATIONS_PATH = "Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_2/R1_REFINED_RESEARCH_POLICY_V1.md"
R1_EXPECTATIONS_REVISION = "642376d99fbd70aba4c0504b1ac02e49bb18ea8d"
R1_STARTING_REVISION = "81bd501d9b5b33d8888dc78538c8585a078743ba"
ACCEPTED_R1_IDENTITY = (
	"aetherion.a2.long-history-cp2-2-refinement.v1:"
	"39b4b2b13da8852c8a2a12faecf9850ffebc2f7795be9e27093a7c8ca9a9d195")
ORIGINAL_ANALYSIS_IDENTITY = (
	"aetherion.a2.long-history-cp2-2-local-dynamics.v1:"
	"251c584b7d514a948a2e56cdabf406d6f3215d37c345dd871c29fec590100364")
CP2_1_ANALYSIS_IDENTITY = cp2.CP2_1_IDENTITY
CP2_1_R1_IDENTITY = cp2.CP2_1_R1_IDENTITY
NULL = cp2.NULL
DOMAINS = ("Levels", "EndpointAlignedResiduals", "FirstDifferences", "SecondDifferences")
DOMAIN_UNITS = {
	"Levels": "source-value",
	"EndpointAlignedResiduals": "source-value",
	"FirstDifferences": "source-value / observation",
	"SecondDifferences": "source-value / observation^2",
}
REPORT_FILENAME = "A2_1_2_2A_3_3_CP2_2_R1_REFINEMENT.md"
EXPECTED_REPORT_COPY_PATH = "Aetherion/docs/" + REPORT_FILENAME
INHERITED_PYTHON_TEST_COUNT = 109
R1_FOCUSED_TEST_COUNT = 22
TABLE_NAMES = (
	"r1_transient_event_response.csv.gz",
	"r1_transient_response_waveforms.csv.gz",
	"r1_transient_selection_candidates.csv.gz",
	"r1_l15_s80_w01_perspective.csv.gz",
	"r1_event_source_waveforms.csv.gz",
	"r1_c02_unit_summaries.csv.gz",
	"r1_l09_turning_points.csv.gz",
)
CHART_SOURCE_ASSOCIATIONS = (
	("r1_transient_baseline.png", ("r1_transient_event_response.csv.gz", "r1_transient_response_waveforms.csv.gz")),
	("r1_transient_compressed-d180.png", ("r1_transient_event_response.csv.gz", "r1_transient_response_waveforms.csv.gz")),
	("r1_transient_delayed-d249.png", ("r1_transient_event_response.csv.gz", "r1_transient_response_waveforms.csv.gz")),
	("r1_event_coordinate_mappings.png", ("r1_event_source_waveforms.csv.gz",)),
	("r1_c02_unit_corrected.png", ("r1_c02_unit_summaries.csv.gz", "acceptedInput:D05_training_window_comparisons.csv")),
)
IMPLEMENTATION_PATHS = (
	"Aetherion/research/cp2_2/refinement_r1.py",
	"Aetherion/research/cp2_2/refinement_r1_schema.v1.json",
	"Aetherion/research/cp2_2/refinement_r1_tests.py",
)
IDENTITY_MATERIAL_KEYS = frozenset((
	"schema", "schemaVersion", "startingRevision", "startingWorkingTree", "r1Schema",
	"originalCP2_2AnalysisIdentity", "acceptedInputs", "frozenExpectationsRevision",
	"refinedSelectionPolicy", "implementation", "selection", "tables", "chartAssociations",
	"plottingDependencyVersions", "deterministicTablesVersusPng"))
TABLE_RECORD_KEYS = frozenset(("path", "sha256", "bytes", "contentSha256", "contentBytes", "rowCount"))
EXPECTED_FROZEN_EXPECTATIONS_PATH = "Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_2/PREDECLARED_EXPECTATIONS_V1.md"


def _json(value: object) -> str:
	return json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(",", ":"), allow_nan=False)


def _read_gzip(path: Path) -> list[dict]:
	with gzip.open(path, "rt", encoding="utf-8", newline="") as stream:
		return list(csv.DictReader(stream))


def _read_json(path: Path) -> dict:
	return cp2._read_json(path)


def _git(*args: str) -> str:
	return subprocess.run(["git", *args], cwd=REPO_ROOT, check=True, text=True,
		stdout=subprocess.PIPE, stderr=subprocess.PIPE).stdout.strip()


def _git_provenance() -> dict:
	branch = _git("branch", "--show-current")
	status = _git("status", "--porcelain", "--untracked-files=all")
	if branch != "draft/A2.1.2.2a.3.3-CP2.2" or status:
		raise ValueError("CP2.2 R1 publication requires a clean committed implementation on the draft branch")
	policy_commit = _git("log", "-1", "--format=%H", "--", R1_EXPECTATIONS_PATH)
	if not policy_commit.startswith(R1_EXPECTATIONS_REVISION):
		raise ValueError("committed R1 refinement policy differs from the predeclared policy revision")
	tracked = ("Aetherion/research/cp2_2/refinement_r1.py",
		"Aetherion/research/cp2_2/refinement_r1_schema.v1.json",
		"Aetherion/research/cp2_2/refinement_r1_tests.py")
	files = []
	for relative in tracked:
		path = REPO_ROOT / relative
		if not path.is_file():
			raise ValueError(f"committed R1 implementation file is missing: {relative}")
		digest, size = cp2.sha256_file(path)
		files.append({"path": relative.replace("\\", "/"), "sha256": digest, "bytes": size})
	return {"branch": branch, "revision": _git("rev-parse", "HEAD"), "workingTree": "clean",
		"predeclaredPolicyRevision": policy_commit, "files": files,
		"pythonVersion": platform.python_version(), "platform": platform.platform()}


def _verify_preconditions(original_cp2_1: Path, original_cp2_1_r1: Path, original_cp2_2: Path,
					  original_output: Path, d11_output: Path, artifact_root: Path, ledger: Path,
					  source_fixtures: Path, report_copy: Path) -> dict:
	started = time.perf_counter()
	accepted = cp21r1._verify_accepted_inputs(original_output, d11_output, artifact_root, ledger, source_fixtures)
	if accepted["d01"]["experimentCount"] != 45 or accepted["d01"]["datasetRows"] != 2617590:
		raise ValueError("accepted read-only D01-D10 evidence inventory differs")
	if accepted["d11"]["acceptedComplete"] is not True or accepted["d11"]["rowCount"] != 99360:
		raise ValueError("accepted-complete D11 evidence inventory differs")
	if (accepted["d01"]["verifiedExtractionIdentity"], accepted["d11"]["agreementExtractionIdentity"]) != (
		cp2.ORIGINAL_IDENTITY, cp2.D11_IDENTITY):
		raise ValueError("accepted CP1 extraction identities changed")
	cp21_result = cp21.verify_analysis_output(original_cp2_1)
	if cp21_result["analysisIdentity"] != CP2_1_ANALYSIS_IDENTITY:
		raise ValueError("accepted CP2.1 package identity changed")
	cp21r1_result = cp21r1.verify_r1_output(original_cp2_1_r1)
	if cp21r1_result["refinementIdentity"] != CP2_1_R1_IDENTITY or cp21r1_result["acceptedComplete"] is not True:
		raise ValueError("accepted CP2.1 R1 package identity changed")
	cp2_result = cp2._verify_package(original_cp2_2, report_copy)
	if cp2_result["analysisIdentity"] != ORIGINAL_ANALYSIS_IDENTITY or cp2_result["unexpectedChecks"] != 0:
		raise ValueError("historical CP2.2 package identity or waveform results changed")
	return {"d01": accepted["d01"], "d11": accepted["d11"],
		"cp2_1": cp21_result, "cp2_1_r1": cp21r1_result, "cp2_2": cp2_result,
		"verificationSeconds": time.perf_counter() - started}


def _load_selected_inputs(original_output: Path, source_fixtures: Path) -> dict:
	selected = {(fixture, variant) for fixture in cp2.FIXTURES for variant in cp2.VARIANTS}
	data = {name: cp2._read_selected(original_output / cp2.TABLES[name], name, selected, cp2.ORIGINAL_IDENTITY)
		for name in ("D01", "D02", "D05", "D10")}
	cp2.validate_frozen_annotations(data["D10"])
	if len(data["D01"]) != 15 or len(data["D02"]) != 5520 or len(data["D05"]) != 57960:
		raise ValueError("selected accepted D01/D02/D05 inventory differs from the original CP2.2 scope")
	dates, date_to_ordinal = cp2._date_map(source_fixtures)
	sources = cp2._load_sources(source_fixtures, data["D01"], date_to_ordinal)
	return {**data, "dates": dates, "dateToOrdinal": date_to_ordinal, "sources": sources}


def _origin_maps(d02: list[dict]) -> tuple[dict, dict, dict]:
	origins = defaultdict(dict)
	configs = defaultdict(dict)
	for row in d02:
		key = (row["fixtureId"], row["variantId"])
		origin_key = (key, row["scheduleOrdinal"])
		prior = origins[key].get(row["scheduleOrdinal"])
		if prior is None:
			origins[key][row["scheduleOrdinal"]] = row
		elif any(prior[field] != row[field] for field in ("scheduledSessionOrdinal", "sessionDate", "originCutoffUtc")):
			raise ValueError("accepted D02 origin metadata conflicts across configuration slots")
		config_key = (row["windowIdentifier"], row["transformationIdentifier"])
		if config_key in configs[origin_key]:
			raise ValueError("accepted D02 contains a duplicate origin configuration")
		configs[origin_key][config_key] = row
	return origins, configs, {key: sorted(rows.values(), key=lambda row: int(row["scheduleOrdinal"]))
		for key, rows in origins.items()}


def _query_accepted_context(artifact_root: Path, ledger: Path, d01: dict,
						  fixture: str, variant: str, schedule_ordinal: str,
						  cache: dict, diagnostics: dict) -> dict:
	key = (fixture, variant, schedule_ordinal)
	if key not in cache:
		response = cp2.extraction.query_evidence(artifact_root, ledger, fixture, variant,
			"transformation-context", origin=int(schedule_ordinal))
		diagnostics["queryCalls"] += 1
		if response.get("manifestIdentity") != d01[(fixture, variant)]:
			raise ValueError(f"accepted D09 manifest identity mismatch for {fixture}/{variant}")
		cache[key] = response
	return cache[key]


def _response_rows(checks: list[dict], fixture: str, variant: str, event: dict,
				  expected_manifest_identity: str, window: str, transform: str) -> tuple[bool, str, list[dict], bool]:
	width = cp2.WIDTHS[transform]
	event_coordinate = int(event["scheduledEventOrdinal"])
	expected_coordinates = list(range(event_coordinate - 1, event_coordinate + width + 2))
	by_key = {}
	for row in checks:
		if row["windowIdentifier"] != window or row["transformationIdentifier"] != transform:
			continue
		if row["domain"] not in DOMAINS or row["scheduledCoordinate"] in (None, "", NULL):
			continue
		key = (row["domain"], int(row["scheduledCoordinate"]))
		if key in by_key:
			raise ValueError(f"duplicate D09 event-response coordinate: {fixture}/{variant}/{window}/{transform}/{key}")
		by_key[key] = row
	selected = []
	qualified = False
	for domain in DOMAINS:
		for coordinate in expected_coordinates:
			row = by_key.get((domain, coordinate))
			if row is None:
				return False, f"missing-{domain}-coordinate-{coordinate}", selected, qualified
			if row["actual"] == NULL or row["measurementStatus"] not in ("directly-consistent", "qualified-consistent"):
				if row["measurementStatus"] == "unexpected":
					raise ValueError(f"unexpected accepted D09 waveform blocks event selection: {fixture}/{variant}/{window}/{transform}/{domain}/{coordinate}")
				return False, f"unavailable-{domain}-coordinate-{coordinate}", selected, qualified
			if int(row["supportNumerator"]) != int(row["supportDenominator"]):
				return False, f"incomplete-{domain}-support-{coordinate}", selected, qualified
			if len([v for v in row["operandScheduledOrdinals"].split(";") if v]) != int(row["supportDenominator"]):
				return False, f"incomplete-{domain}-operand-context-{coordinate}", selected, qualified
			if row["transformationContextSha256"] in (None, "", NULL) or \
			   row["acceptedD09ManifestIdentity"] != expected_manifest_identity:
				return False, f"incomplete-{domain}-transformation-context-{coordinate}", selected, qualified
			if row["measurementStatus"] == "qualified-consistent" or row["operandContinuity"] != "contiguous":
				qualified = True
			selected.append(row)
	return True, "complete-applicable-event-response-support", selected, qualified


def _ideal_impulse_contribution(amplitude: float, width: int, relative: int, domain: str) -> float:
	level = lambda offset: cp2.impulse_response(amplitude, width, offset)
	if domain == "Levels":
		return level(relative)
	if domain == "EndpointAlignedResiduals":
		return (amplitude if relative == 0 else 0.0) - level(relative)
	if domain == "FirstDifferences":
		return level(relative) - level(relative - 1)
	return level(relative) - 2.0 * level(relative - 1) + level(relative - 2)


def _profile_rows(fixture: str, variant: str, event: dict, origin: dict, window: str,
				  transform: str, checks: list[dict], source_at_event: dict | None,
				  disposition: str) -> list[dict]:
	width = cp2.WIDTHS[transform]
	amplitude = float(event["eventMagnitude"])
	event_coordinate = int(event["scheduledEventOrdinal"])
	baseline = float(source_at_event["value"]) - amplitude if source_at_event is not None else None
	by_key = {(row["domain"], int(row["scheduledCoordinate"])): row for row in checks
		if row["windowIdentifier"] == window and row["transformationIdentifier"] == transform and
		row["domain"] in DOMAINS and row["scheduledCoordinate"] not in (None, "", NULL)}
	result = []
	for domain in DOMAINS:
		for coordinate in range(event_coordinate - 1, event_coordinate + width + 2):
			check = by_key.get((domain, coordinate))
			relative = coordinate - event_coordinate
			actual_value = _float_or_none(check["actual"]) if check else None
			actual_contribution = (actual_value - baseline if domain == "Levels" and actual_value is not None and baseline is not None
				else actual_value if domain != "Levels" and source_at_event is not None else None)
			applicable = check is not None and check["operandContinuity"] == "contiguous"
			ideal = _ideal_impulse_contribution(amplitude, width, relative, domain) if applicable else None
			difference = actual_contribution - ideal if actual_contribution is not None and ideal is not None else None
			tolerance = cp2._tolerance(actual_contribution, ideal) if difference is not None else None
			status = "unavailable"
			reason = disposition
			if check:
				if actual_contribution is None:
					status, reason = "unavailable", check["supportReason"]
				elif not applicable or check["measurementStatus"] == "qualified-consistent":
					status, reason = "qualified-consistent", "non-contiguous actual operands; ideal isolated-impulse formula not applied"
				elif abs(difference) > tolerance:
					status, reason = "unexpected", "accepted D09 value differs from applicable impulse response"
				else:
					status, reason = "directly-consistent", "accepted D09 waveform agrees with isolated-impulse response"
			row_identity = check["acceptedD09ManifestIdentity"] if check else NULL
			result.append({"fixtureId": fixture, "variantId": variant, "eventType": event["eventType"],
				"eventOrdinal": str(event_coordinate), "eventDate": event["eventDate"],
				"eventAmplitude": event["eventMagnitude"], "eventAmplitudeUnit": event["eventMagnitudeUnit"],
				"analysisScheduleOrdinal": origin["scheduleOrdinal"],
				"analysisSessionOrdinal": origin["scheduledSessionOrdinal"], "originCutoffUtc": origin["originCutoffUtc"],
				"windowIdentifier": window, "transformationIdentifier": transform,
				"scheduledCoordinate": str(coordinate), "eventRelativeCoordinate": str(relative),
				"domain": domain, "metricIdentifier": f"research.cp2_2.r1.transient-response.{domain.lower()}.v1",
				"unit": check["unit"] if check else DOMAIN_UNITS[domain],
				"baselineLevel": format(baseline, ".17g") if domain == "Levels" and baseline is not None else NULL,
				"actualValue": check["actual"] if check else NULL,
				"actualEventContribution": format(actual_contribution, ".17g") if actual_contribution is not None else NULL,
				"expectedEventContribution": format(ideal, ".17g") if ideal is not None else NULL,
				"signedDifference": format(difference, ".17g") if difference is not None else NULL,
				"acceptedTolerance": format(tolerance, ".17g") if tolerance is not None else NULL,
				"recoveryCoordinate": str(event_coordinate + width),
				"isRecoveryCoordinate": str(coordinate == event_coordinate + width).lower(),
				"supportNumerator": check["supportNumerator"] if check else "0",
				"supportDenominator": check["supportDenominator"] if check else str(width + (0 if domain in ("Levels", "EndpointAlignedResiduals") else 1 if domain == "FirstDifferences" else 2)),
				"operandScheduledOrdinals": check["operandScheduledOrdinals"] if check else NULL,
				"operandContinuity": check["operandContinuity"] if check else NULL,
				"transformationContextSha256": check["transformationContextSha256"] if check else NULL,
				"acceptedD09ManifestIdentity": row_identity,
				"status": status, "statusReason": reason,
				"supportRole": "R1-eligible-W02-complete-event-response" if window == "W02" else "supplementary-W01-early-origin-perspective",
				"sourceExtractionIdentity": cp2.ORIGINAL_IDENTITY})
	return result


def _float_or_none(value: str | None) -> float | None:
	if value in (None, "", NULL):
		return None
	result = float(value)
	if not math.isfinite(result):
		raise ValueError("accepted evidence contains a non-finite numeric value")
	return result


def _select_transient_profiles(events: list[dict], data: dict, origins_by_key: dict,
							configs_by_origin: dict, artifact_root: Path, ledger: Path,
							cache: dict, diagnostics: dict, window: str,
							selection_role: str) -> tuple[list[dict], list[dict], list[dict]]:
	source_rows, d01_by_key = data["sources"], {(r["fixtureId"], r["variantId"]): r["manifestIdentity"] for r in data["D01"]}
	selected, summaries, candidates = [], [], []
	transient_events = [r for r in events if r["eventType"] == "transient-shock"]
	for event in sorted(transient_events, key=lambda row: (row["fixtureId"], row["variantId"],
		int(row["scheduledEventOrdinal"]))):
		fixture, variant, event_coordinate = event["fixtureId"], event["variantId"], int(event["scheduledEventOrdinal"])
		key = (fixture, variant)
		source_event = next((r for r in source_rows[key] if r["sessionDate"] == event["eventDate"]), None)
		pending = set(cp2.TRANSFORMS)
		selected_for_event = {}
		for origin in origins_by_key[key]:
			schedule = origin["scheduleOrdinal"]
			config_rows = configs_by_origin[((fixture, variant), schedule)]
			if source_event is None:
				for transform in cp2.TRANSFORMS:
					if transform in pending:
						candidates.append({"fixtureId": fixture, "variantId": variant,
							"eventType": event["eventType"], "eventOrdinal": str(event_coordinate),
							"windowIdentifier": window, "transformationIdentifier": transform,
							"analysisScheduleOrdinal": schedule, "analysisSessionOrdinal": origin["scheduledSessionOrdinal"],
							"eligible": str(config_rows[(window, transform)]["eligibilityStatus"] == "Eligible").lower(),
							"eventAvailableAtCutoff": "false", "queriedD09": "false",
							"candidateDisposition": "unavailable-event-source",
							"reason": "frozen event source row is unavailable in the selected source fixture",
							"sourceExtractionIdentity": cp2.ORIGINAL_IDENTITY})
				continue
			available_event = bool(cp2._available_source_rows([source_event], origin["originCutoffUtc"]))
			eligible = [transform for transform in cp2.TRANSFORMS if transform in pending and
				config_rows[(window, transform)]["eligibilityStatus"] == "Eligible" and
				config_rows[(window, transform)]["executionStatus"] == "Succeeded"]
			if not available_event or not eligible:
				for transform in cp2.TRANSFORMS:
					if transform in pending:
						candidates.append({"fixtureId": fixture, "variantId": variant,
							"eventType": event["eventType"], "eventOrdinal": str(event_coordinate),
							"windowIdentifier": window, "transformationIdentifier": transform,
							"analysisScheduleOrdinal": schedule, "analysisSessionOrdinal": origin["scheduledSessionOrdinal"],
							"eligible": str(config_rows[(window, transform)]["eligibilityStatus"] == "Eligible").lower(),
							"eventAvailableAtCutoff": str(available_event).lower(), "queriedD09": "false",
							"candidateDisposition": "skipped-event-unavailable" if not available_event else "skipped-ineligible-origin",
							"reason": "event source not admitted at cutoff" if not available_event else "W02 configuration not eligible and successful",
							"sourceExtractionIdentity": cp2.ORIGINAL_IDENTITY})
				continue
			response = _query_accepted_context(artifact_root, ledger, d01_by_key, fixture, variant, schedule, cache, diagnostics)
			checks, _, _ = cp2._waveform_records(key, origin, event, response, source_rows[key],
				data["dateToOrdinal"], config_rows)
			for transform in eligible:
				complete, reason, response_rows, qualified = _response_rows(checks, fixture, variant,
					event, d01_by_key[key], window, transform)
				candidates.append({"fixtureId": fixture, "variantId": variant,
					"eventType": event["eventType"], "eventOrdinal": str(event_coordinate),
					"windowIdentifier": window, "transformationIdentifier": transform,
					"analysisScheduleOrdinal": schedule, "analysisSessionOrdinal": origin["scheduledSessionOrdinal"],
					"eligible": "true", "eventAvailableAtCutoff": "true", "queriedD09": "true",
					"candidateDisposition": "selected" if complete else "incomplete-response-support",
					"reason": reason, "sourceExtractionIdentity": cp2.ORIGINAL_IDENTITY})
				if not complete:
					continue
				selected_for_event[transform] = (origin, response_rows, qualified)
				pending.remove(transform)
			if not pending:
				break
		for transform in cp2.TRANSFORMS:
			choice = selected_for_event.get(transform)
			if choice is None:
				status = "unavailable"
				origin = {"scheduleOrdinal": NULL, "scheduledSessionOrdinal": NULL, "originCutoffUtc": NULL}
				response_rows = []
				qualified = False
				reason = "no eligible actual origin with complete applicable event-response support"
			else:
				origin, response_rows, qualified = choice
				status = "qualified" if qualified else "evaluated"
				reason = "complete accepted D09 response support" if not qualified else "complete support with non-contiguous operand qualification"
			profile = _profile_rows(fixture, variant, event, origin, window, transform,
				response_rows, source_event, reason)
			if any(row["status"] == "unexpected" for row in profile):
				raise ValueError(f"unexpected selected transient response blocks {fixture}/{variant}/{event_coordinate}/{transform}")
			selected.extend(profile)
			cell_rows = [r for r in profile if r["status"] != "unavailable"]
			summaries.append({"fixtureId": fixture, "variantId": variant,
				"eventType": event["eventType"], "eventOrdinal": str(event_coordinate), "eventDate": event["eventDate"],
				"eventAmplitude": event["eventMagnitude"], "eventAmplitudeUnit": event["eventMagnitudeUnit"],
				"windowIdentifier": window, "transformationIdentifier": transform,
				"analysisScheduleOrdinal": origin["scheduleOrdinal"], "analysisSessionOrdinal": origin["scheduledSessionOrdinal"],
				"originCutoffUtc": origin["originCutoffUtc"], "responseStartCoordinate": str(event_coordinate - 1),
				"responseEndCoordinate": str(event_coordinate + cp2.WIDTHS[transform] + 1),
				"recoveryCoordinate": str(event_coordinate + cp2.WIDTHS[transform]),
				"profileRowCount": str(len(profile)), "definedRowCount": str(len(cell_rows)),
				"directlyConsistentCount": str(sum(r["status"] == "directly-consistent" for r in profile)),
				"qualifiedCount": str(sum(r["status"] == "qualified-consistent" for r in profile)),
				"unavailableCount": str(sum(r["status"] == "unavailable" for r in profile)),
				"disposition": status, "reason": reason,
				"supportRole": "R1-W02-principal" if window == "W02" else "supplementary-W01-early-origin-perspective",
				"sourceExtractionIdentity": cp2.ORIGINAL_IDENTITY})
	return selected, summaries, candidates


def _validate_transient_inventory(summaries: list[dict], waveforms: list[dict]) -> dict:
	expected = {(fixture, variant, str(ordinal), transform)
		for fixture in ("L07", "L15")
		for ordinal, _, event_type, _, _, _ in cp2.FROZEN_EVENTS[fixture]
		if event_type == "transient-shock"
		for variant in cp2.VARIANTS for transform in cp2.TRANSFORMS}
	summary_by_key = {}
	for row in summaries:
		key = (row["fixtureId"], row["variantId"], row["eventOrdinal"], row["transformationIdentifier"])
		if key in summary_by_key:
			raise ValueError(f"duplicate R1 transient event cell: {key}")
		summary_by_key[key] = row
	if set(summary_by_key) != expected:
		raise ValueError(f"R1 transient event inventory differs from the frozen 60-cell set: {len(summary_by_key)}")
	waveforms_by_key = defaultdict(list)
	for row in waveforms:
		key = (row["fixtureId"], row["variantId"], row["eventOrdinal"], row["transformationIdentifier"])
		waveforms_by_key[key].append(row)
	allowed = {"evaluated", "qualified", "unavailable", "not-applicable"}
	for key, summary in summary_by_key.items():
		if summary["disposition"] not in allowed:
			raise ValueError(f"R1 transient cell lacks an explicit disposition: {key}")
		event_coordinate, width = int(key[2]), cp2.WIDTHS[key[3]]
		expected_points = {(domain, coordinate) for domain in DOMAINS
			for coordinate in range(event_coordinate - 1, event_coordinate + width + 2)}
		rows = waveforms_by_key.get(key, [])
		points = [(row["domain"], int(row["scheduledCoordinate"])) for row in rows]
		if len(rows) != len(expected_points) or set(points) != expected_points or len(points) != len(set(points)):
			raise ValueError(f"R1 transient profile support inventory differs for {key}")
		if summary["profileRowCount"] != str(len(rows)):
			raise ValueError(f"R1 transient profile row count differs from its summary for {key}")
		if any(row["windowIdentifier"] != "W02" or row["supportRole"] != "R1-eligible-W02-complete-event-response"
			for row in rows):
			raise ValueError(f"R1 principal transient profile has an incorrect window/support role: {key}")
		if any(row["status"] == "unexpected" for row in rows):
			raise ValueError(f"unexpected selected transient response blocks {key}")
		if summary["disposition"] == "unavailable" and any(row["status"] != "unavailable" for row in rows):
			raise ValueError(f"unavailable transient cell contains defined profile values: {key}")
	return {"cellCount": len(expected), "dispositionCounts": dict(sorted(Counter(
		row["disposition"] for row in summaries).items()))}


def _admitted_coordinate_map(source_rows: list[dict], cutoff: str) -> dict[int, int]:
	ordered = sorted(cp2._available_source_rows(source_rows, cutoff), key=lambda row: int(row["scheduledSessionOrdinal"]))
	ordinals = [int(row["scheduledSessionOrdinal"]) for row in ordered]
	if len(ordinals) != len(set(ordinals)):
		raise ValueError("accepted source observations contain duplicate admitted scheduled coordinates")
	return {int(row["scheduledSessionOrdinal"]): index for index, row in enumerate(ordered)}


def _source_row_disposition(source: dict | None, coordinate: int, variant: str,
							cutoff: str, eligible_map: dict[int, int]) -> tuple[str, str, str]:
	if source is None:
		if variant == "compressed-d180" and coordinate == 180:
			return "missing-scheduled-support", NULL, NULL
		return "outside-source-support", NULL, NULL
	ordinal = int(source["scheduledSessionOrdinal"])
	if ordinal not in eligible_map:
		if variant == "delayed-d249" and coordinate == 249:
			return "delayed-unavailable-at-origin-cutoff", NULL, NULL
		return "unavailable-at-origin-cutoff", NULL, NULL
	return "Available", str(eligible_map[ordinal]), format(source["value"], ".17g")


def _event_source_waveforms(data: dict, history: list[dict], origins_by_key: dict,
						   ordered_origins_by_key: dict) -> list[dict]:
	annotations = [r for r in data["D10"] if r.get("scheduledEventOrdinal") not in (None, "", NULL)]
	sources, result = data["sources"], []
	history_groups = defaultdict(list)
	for row in history:
		history_groups[(row["fixtureId"], row["variantId"], row["eventType"], row["eventOrdinal"])].append(row)
	for event in annotations:
		fixture, variant = event["fixtureId"], event["variantId"]
		kind, event_coordinate = event["eventType"], int(event["scheduledEventOrdinal"])
		key = (fixture, variant)
		selected_origins = []
		if kind not in ("missing-scheduled-observation", "delayed-availability"):
			prior = history_groups.get((fixture, variant, kind, str(event_coordinate)), [])
			for row in prior:
				origin_key = row["analysisScheduleOrdinal"]
				if origin_key not in {r["scheduleOrdinal"] for r in selected_origins}:
					selected_origins.append(origins_by_key[key][origin_key])
		else:
			all_origins = ordered_origins_by_key[key]
			terminal = all_origins[-1]
			selected_origins.append(terminal)
			if kind == "missing-scheduled-observation":
				before = [r for r in all_origins if int(r["scheduledSessionOrdinal"]) < event_coordinate]
				after = [r for r in all_origins if int(r["scheduledSessionOrdinal"]) > event_coordinate]
				if before:
					selected_origins.append(before[-1])
				if after:
					selected_origins.append(after[0])
			else:
				available_time = dt.datetime.fromisoformat(event["availableAtUtc"].replace("Z", "+00:00"))
				cutoffs = [(r, dt.datetime.fromisoformat(r["originCutoffUtc"].replace("Z", "+00:00"))) for r in all_origins]
				before = [pair for pair in cutoffs if pair[1] < available_time]
				after = [pair for pair in cutoffs if pair[1] >= available_time]
				at_251 = [r for r in all_origins if int(r["scheduledSessionOrdinal"]) == 251]
				if before:
					selected_origins.append(before[-1][0])
				selected_origins.extend(at_251)
				if after:
					selected_origins.extend((after[0][0], after[-1][0]))
		seen = set()
		for origin in sorted(selected_origins, key=lambda row: int(row["scheduleOrdinal"])):
			schedule = origin["scheduleOrdinal"]
			if schedule in seen:
				continue
			seen.add(schedule)
			cutoff = origin["originCutoffUtc"]
			eligible_map = _admitted_coordinate_map(sources[key], cutoff)
			source_by_ordinal = {int(row["scheduledSessionOrdinal"]): row for row in sources[key]}
			for coordinate in range(max(0, event_coordinate - 10), min(len(data["dates"]) - 1, event_coordinate + 10) + 1):
				source = source_by_ordinal.get(coordinate)
				status, eligible_coordinate, source_value = _source_row_disposition(source, coordinate, variant,
					cutoff, eligible_map)
				result.append({"fixtureId": fixture, "variantId": variant, "eventType": kind,
					"eventOrdinal": str(event_coordinate), "eventDate": event["eventDate"],
					"eventMagnitude": event["eventMagnitude"], "eventMagnitudeUnit": event["eventMagnitudeUnit"],
					"eventAvailableUtc": event.get("availableAtUtc", NULL),
					"analysisScheduleOrdinal": schedule, "analysisSessionOrdinal": origin["scheduledSessionOrdinal"],
					"originCutoffUtc": cutoff, "eventRelativeOriginDistance": str(int(origin["scheduledSessionOrdinal"]) - event_coordinate),
					"scheduledCoordinate": str(coordinate), "eventRelativeCoordinate": str(coordinate - event_coordinate),
					"eligibleObservationCoordinate": eligible_coordinate,
					"sourcePhysicalRow": str(source["physicalSourceRow"]) if source else NULL,
					"sourceValue": source_value, "metricIdentifier": "research.cp2_2.r1.event-source-level.v1",
					"unit": "source-value", "supportRole": "frozen-source-event-centered-observation",
					"status": status, "availabilityAtOriginCutoff": str(status == "Available").lower(),
					"sourceExtractionIdentity": cp2.ORIGINAL_IDENTITY})
	return sorted(result, key=lambda row: (row["fixtureId"], row["variantId"], row["eventType"],
		int(row["eventOrdinal"]), int(row["analysisScheduleOrdinal"]), int(row["scheduledCoordinate"])))


def _validate_event_source_mappings(rows: list[dict]) -> dict:
	for row in rows:
		if row["status"] != "Available" and row["eligibleObservationCoordinate"] != NULL:
			raise ValueError("unavailable event-source observation has a realized eligible coordinate")
		if row["status"] == "Available":
			coordinate = int(row["scheduledCoordinate"])
			eligible = int(row["eligibleObservationCoordinate"])
			if row["variantId"] == "baseline" and eligible != coordinate:
				raise ValueError(f"baseline eligible-coordinate identity mapping differs at {coordinate}")
			if row["variantId"] == "compressed-d180" and eligible != coordinate - int(coordinate > 180):
				raise ValueError(f"compressed-D180 eligible-coordinate mapping differs at {coordinate}")
	delayed = [row for row in rows if row["variantId"] == "delayed-d249" and
		row["eventType"] == "delayed-availability" and row["eventOrdinal"] == "249"]
	for row in delayed:
		coordinate = int(row["scheduledCoordinate"])
		available_at = dt.datetime.fromisoformat(row["eventAvailableUtc"].replace("Z", "+00:00"))
		cutoff = dt.datetime.fromisoformat(row["originCutoffUtc"].replace("Z", "+00:00"))
		if row["status"] == "Available":
			expected = coordinate if cutoff >= available_at or coordinate < 249 else coordinate - 1
			if row["eligibleObservationCoordinate"] != str(expected):
				raise ValueError(f"delayed-D249 cutoff mapping differs at origin {row['analysisSessionOrdinal']}, coordinate {coordinate}")
		elif coordinate == 249 and cutoff < available_at and row["status"] != "delayed-unavailable-at-origin-cutoff":
			raise ValueError("delayed-D249 unavailable status differs from its admission timestamp")
	before = [row for row in delayed if row["analysisSessionOrdinal"] == "251"]
	if not before:
		raise ValueError("event-source table lacks the required delayed-D249 s=251 origin")
	by_coordinate = {int(row["scheduledCoordinate"]): row for row in before}
	if (by_coordinate.get(249, {}).get("status") != "delayed-unavailable-at-origin-cutoff" or
		by_coordinate.get(249, {}).get("eligibleObservationCoordinate") != NULL or
		by_coordinate.get(250, {}).get("eligibleObservationCoordinate") != "249" or
		by_coordinate.get(251, {}).get("eligibleObservationCoordinate") != "250"):
		raise ValueError("delayed-D249 s=251 cutoff mapping differs from the frozen admission contract")
	later = [row for row in delayed if int(row["analysisSessionOrdinal"]) > 251 and
		row["status"] == "Available" and row["scheduledCoordinate"] == "249"]
	if not later:
		raise ValueError("event-source table lacks a later origin admitting D249")
	first_later_session = min(int(row["analysisSessionOrdinal"]) for row in later)
	first_later = {int(row["scheduledCoordinate"]): row for row in delayed
		if int(row["analysisSessionOrdinal"]) == first_later_session}
	if tuple(first_later.get(coordinate, {}).get("eligibleObservationCoordinate")
		for coordinate in (249, 250, 251)) != ("249", "250", "251"):
		raise ValueError("delayed-D249 post-admission eligible-coordinate mapping differs")
	return {"baselineIdentityRows": sum(row["variantId"] == "baseline" and row["status"] == "Available" for row in rows),
		"compressedMappedRows": sum(row["variantId"] == "compressed-d180" and row["status"] == "Available" for row in rows),
		"delayedPreAdmissionOrigin": "251", "delayedPostAdmissionOrigin": str(first_later_session)}


def _json_scalar(value: str | None) -> float | None:
	if value in (None, "", NULL):
		return None
	try:
		item = json.loads(value)
	except json.JSONDecodeError as error:
		raise ValueError("accepted D05 metric value is not valid JSON") from error
	if not isinstance(item, dict) or item.get("value") in (None, NULL):
		return None
	result = float(item["value"])
	if not math.isfinite(result):
		raise ValueError("accepted D05 metric value is non-finite")
	return result


def _metric_evidence_scalar(evidence: dict, key: str) -> float | None:
	item = evidence.get(key)
	if not isinstance(item, dict) or item.get("value") in (None, NULL):
		return None
	result = float(item["value"])
	if not math.isfinite(result):
		raise ValueError(f"accepted D05 {key} value is non-finite")
	return result


def _c02_unit_summaries(d05: list[dict]) -> list[dict]:
	metric = "aetherion.descriptive.signal.standard-deviation.population.v1"
	groups = defaultdict(list)
	for row in d05:
		if row["metricIdentifier"] != metric or row["transformationIdentifier"] != "E01" or \
		   row["referenceWindow"] != "W02" or row["alternateWindow"] not in ("W01", "W03", "W04"):
			continue
		key = (row["fixtureId"], row["variantId"], row["alternateWindow"])
		groups[key].append(row)
	result = []
	for key, rows in sorted(groups.items()):
		defined, unavailable_units, statuses = [], Counter(), Counter()
		for row in rows:
			statuses[row["differenceStatus"]] += 1
			value = _json_scalar(row["signedDifferenceJson"])
			if row["differenceStatus"] == "Available":
				reference_value = _json_scalar(row["referenceValueJson"])
				alternate_value = _json_scalar(row["alternateValueJson"])
				if value is None or row["referenceStatus"] != "Available" or row["alternateStatus"] != "Available" or \
				   reference_value is None or alternate_value is None:
					raise ValueError("accepted D05 marks a C02 difference available without both defined operands")
				try:
					metric_evidence = json.loads(row["metricEvidenceJson"])
				except json.JSONDecodeError as error:
					raise ValueError("accepted D05 metric evidence is not valid JSON") from error
				if metric_evidence.get("metricIdentifier") != metric or metric_evidence.get("unit") != row["unit"] or \
				   metric_evidence.get("referenceState") != row["referenceStatus"] or \
				   metric_evidence.get("comparisonState") != row["alternateStatus"] or \
				   metric_evidence.get("differenceState") != row["differenceStatus"]:
					raise ValueError("accepted D05 defined metadata differs from authoritative metric evidence")
				if (_metric_evidence_scalar(metric_evidence, "referenceValue") != reference_value or
					_metric_evidence_scalar(metric_evidence, "comparisonValue") != alternate_value or
					_metric_evidence_scalar(metric_evidence, "signedDifference") != value or
					value != alternate_value - reference_value):
					raise ValueError("accepted D05 defined values or signed difference disagree with metric evidence")
				defined.append((row, value, metric_evidence["unit"]))
			else:
				unavailable_units[row["unit"]] += 1
		if defined:
			units = {item[2] for item in defined}
			if len(units) != 1:
				raise ValueError(f"inconsistent defined C02 units for {key}: {sorted(units)}")
			unit = next(iter(units))
			min_difference = min(item[1] for item in defined)
			max_difference = max(item[1] for item in defined)
			status = "defined-observations"
		else:
			unit = NULL
			min_difference = max_difference = None
			status = "no-defined-observations"
		result.append({"fixtureId": key[0], "variantId": key[1], "metricIdentifier": metric,
			"transformationIdentifier": "E01", "referenceWindow": "W02", "alternateWindow": key[2],
			"metricUnit": unit, "differenceUnit": unit,
			"minimumDefinedSignedDifference": format(min_difference, ".17g") if min_difference is not None else NULL,
			"maximumDefinedSignedDifference": format(max_difference, ".17g") if max_difference is not None else NULL,
			"definedCount": str(len(defined)), "scheduledOriginDenominator": str(len(rows)),
			"coverage": format(len(defined) / len(rows), ".17g") if rows else "0",
			"differenceStatusCountsJson": _json(dict(sorted(statuses.items()))),
			"originalUnavailableUnitCountsJson": _json(dict(sorted(unavailable_units.items()))),
			"summaryStatus": status, "sourceD05RowsJson": _json([row["_sourceRowNumber"] for row in rows]),
			"sourceExtractionIdentity": cp2.ORIGINAL_IDENTITY})
	return result


def _turning_measurement(level_checks: list[dict], expected_first: int, expected_last: int,
						 width: int, context_complete: bool) -> dict:
	coordinates = list(range(expected_first - 1, expected_last + 2))
	by_coordinate = {}
	for row in level_checks:
		if row["scheduledCoordinate"] in (None, "", NULL):
			continue
		coordinate = int(row["scheduledCoordinate"])
		if coordinate in by_coordinate:
			raise ValueError(f"duplicate L09 turning coordinate: {coordinate}")
		by_coordinate[coordinate] = row
	missing = [coordinate for coordinate in coordinates if coordinate not in by_coordinate]
	if missing:
		return {"status": "unavailable", "reason": f"missing internal turning coordinate(s): {missing}",
			"coordinates": coordinates, "presentCoordinates": sorted(by_coordinate), "operandRecords": []}
	local_checks = [by_coordinate[coordinate] for coordinate in coordinates]
	operand_records, qualified = [], False
	for coordinate, check in zip(coordinates, local_checks):
		operands = [int(value) for value in check["operandScheduledOrdinals"].split(";") if value]
		expected_operands = list(range(coordinate - width + 1, coordinate + 1))
		if check["actual"] == NULL or int(check["supportNumerator"]) != width or \
		   int(check["supportDenominator"]) != width or len(operands) != width:
			context_complete = False
		if operands != expected_operands or check["operandContinuity"] != "contiguous":
			qualified = True
		if check["measurementStatus"] == "unexpected":
			raise ValueError("unexpected L09 D09 level check blocks turning measurement")
		operand_records.append({"scheduledCoordinate": coordinate, "operandScheduledOrdinals": operands,
			"operandContinuity": check["operandContinuity"], "supportNumerator": check["supportNumerator"],
			"supportDenominator": check["supportDenominator"]})
	if not context_complete:
		return {"status": "unavailable", "reason": "incomplete operand or accepted transformation context",
			"coordinates": coordinates, "presentCoordinates": sorted(by_coordinate), "operandRecords": operand_records}
	values = [(coordinate, float(check["actual"])) for coordinate, check in zip(coordinates, local_checks)]
	selected, first, last = cp2.turning_rule(values)
	if (selected, first, last) != (expected_first, expected_first, expected_last):
		raise ValueError(f"unexpected L09 turning coordinate/plateau under complete support: {(selected, first, last)}")
	peak = max(value for _, value in values)
	return {"status": "qualified" if qualified else "evaluated", "reason": "complete local turning bracket, source operands, and transformation context",
		"selected": selected, "plateauStart": first, "plateauEnd": last, "peak": peak,
		"coordinates": coordinates, "presentCoordinates": sorted(by_coordinate), "operandRecords": operand_records}


def _turning_unit_metadata(signal_unit: str) -> dict:
	if signal_unit in (None, "", NULL):
		raise ValueError("L09 peak-level measurements require an accepted signal-value unit")
	return {"turningCoordinateMetricIdentifier": "research.cp2_2.r1.l09.turning-coordinate.v1",
		"turningCoordinateUnit": "scheduled-session-coordinate",
		"turningCoordinateDisplacementMetricIdentifier": "research.cp2_2.r1.l09.turning-coordinate-displacement.v1",
		"turningCoordinateDisplacementUnit": "scheduled-session-coordinate",
		"peakLevelMetricIdentifier": "research.cp2_2.r1.l09.transformed-peak-level.v1",
		"peakLevelUnit": signal_unit,
		"peakLevelDisplacementMetricIdentifier": "research.cp2_2.r1.l09.peak-level-displacement.v1",
		"peakLevelDisplacementUnit": signal_unit}


def _l09_turning_rows(data: dict, origins_by_key: dict, configs_by_origin: dict,
					 selected_origins: list[dict], artifact_root: Path, ledger: Path,
					 cache: dict, diagnostics: dict) -> list[dict]:
	d01_by_key = {(row["fixtureId"], row["variantId"]): row["manifestIdentity"] for row in data["D01"]}
	event_by_key = {(row["fixtureId"], row["variantId"]): row for row in data["D10"]
		if row["fixtureId"] == "L09" and row["eventType"] == "slope-reversal"}
	selected_by_key = defaultdict(set)
	for row in selected_origins:
		if row["fixtureId"] == "L09":
			selected_by_key[(row["fixtureId"], row["variantId"])].add(row["scheduleOrdinal"])
	result = []
	for key, schedules in sorted(selected_by_key.items()):
		event = event_by_key[key]
		event_coordinate = int(event["scheduledEventOrdinal"])
		raw_peak = next(float(row["value"]) for row in data["sources"][key]
			if int(row["scheduledSessionOrdinal"]) == event_coordinate)
		for schedule in sorted(schedules, key=int):
			origin = origins_by_key[key][schedule]
			configs = configs_by_origin[(key, schedule)]
			response = _query_accepted_context(artifact_root, ledger, d01_by_key,
				key[0], key[1], schedule, cache, diagnostics)
			checks, _, contexts = cp2._waveform_records(key, origin, event, response,
				data["sources"][key], data["dateToOrdinal"], configs)
			contexts_by_transform = {(row["windowIdentifier"], row["transformationIdentifier"]): row for row in contexts}
			for window in cp2.WINDOWS:
				for transform in cp2.TRANSFORMS:
					config = configs[(window, transform)]
					width = cp2.WIDTHS[transform]
					expected_first, expected_last = cp2.reversal_turning_interval(width, event_coordinate)
					coordinates = list(range(expected_first - 1, expected_last + 2))
					metric_context = contexts_by_transform.get((window, transform), {})
					local_levels = [row for row in checks if row["windowIdentifier"] == window and
						row["transformationIdentifier"] == transform and row["domain"] == "Levels" and
						row["scheduledCoordinate"] not in (None, "", NULL) and
						int(row["scheduledCoordinate"]) in coordinates]
					level_units = {row["unit"] for row in local_levels if row.get("unit") not in (None, "", NULL)}
					if len(level_units) > 1:
						raise ValueError(f"inconsistent accepted L09 level units: {key}/{schedule}/{window}/{transform}")
					signal_unit = next(iter(level_units), "source-value")
					unit_complete = bool(local_levels) and len(level_units) == 1 and all(
						row.get("unit") not in (None, "", NULL) for row in local_levels)
					row_base = {"fixtureId": key[0], "variantId": key[1],
						"analysisScheduleOrdinal": schedule, "analysisSessionOrdinal": origin["scheduledSessionOrdinal"],
						"windowIdentifier": window, "transformationIdentifier": transform,
						"rule": "earliest exact maximum on complete local turning bracket; full plateau; no interpolation",
						"expectedTurningCoordinate": str(expected_first), "expectedPlateauEnd": str(expected_last),
						"requiredBracketStart": str(coordinates[0]), "requiredBracketEnd": str(coordinates[-1]),
					**_turning_unit_metadata(signal_unit),
						"transformationContextSha256": metric_context.get("transformationContextSha256", NULL),
						"acceptedD09ManifestIdentity": metric_context.get("acceptedD09ManifestIdentity", NULL),
						"sourceExtractionIdentity": cp2.ORIGINAL_IDENTITY}
					if config["eligibilityStatus"] != "Eligible" or config["executionStatus"] != "Succeeded":
						result.append({**row_base, "observedTurningCoordinate": NULL, "plateauStart": NULL,
							"plateauEnd": NULL, "turningCoordinateDisplacement": NULL,
							"observedTransformedPeakLevel": NULL, "rawSourcePeakLevel": format(raw_peak, ".17g"),
							"peakLevelDisplacement": NULL, "supportCount": "0", "supportCoordinatesJson": "[]",
							"sourceOperandsJson": "[]", "status": "not-applicable",
							"supportReason": "configuration is not eligible and successful at this actual origin"})
						continue
					context_complete = metric_context.get("transformationContextSha256") not in (None, "", NULL) and \
						metric_context.get("acceptedD09ManifestIdentity") == d01_by_key[key] and unit_complete and all(
							row.get("transformationContextSha256") == metric_context.get("transformationContextSha256") and
							row.get("acceptedD09ManifestIdentity") == d01_by_key[key] for row in local_levels)
					measurement = _turning_measurement(local_levels, expected_first, expected_last, width, context_complete)
					if measurement["status"] in ("unavailable",):
						result.append({**row_base, "observedTurningCoordinate": NULL, "plateauStart": NULL,
							"plateauEnd": NULL, "turningCoordinateDisplacement": NULL,
							"observedTransformedPeakLevel": NULL, "rawSourcePeakLevel": format(raw_peak, ".17g"),
							"peakLevelDisplacement": NULL, "supportCount": str(len(local_levels)),
							"supportCoordinatesJson": _json(measurement["presentCoordinates"]),
							"sourceOperandsJson": _json(measurement["operandRecords"]),
							"status": measurement["status"], "supportReason": measurement["reason"]})
						continue
					result.append({**row_base, "observedTurningCoordinate": str(measurement["selected"]),
						"plateauStart": str(measurement["plateauStart"]), "plateauEnd": str(measurement["plateauEnd"]),
						"turningCoordinateDisplacement": str(measurement["selected"] - event_coordinate),
						"observedTransformedPeakLevel": format(measurement["peak"], ".17g"),
						"rawSourcePeakLevel": format(raw_peak, ".17g"),
						"peakLevelDisplacement": format(measurement["peak"] - raw_peak, ".17g"),
						"supportCount": str(len(measurement["coordinates"])),
						"supportCoordinatesJson": _json(measurement["presentCoordinates"]),
						"sourceOperandsJson": _json(measurement["operandRecords"]),
						"status": measurement["status"], "supportReason": measurement["reason"]})
	return result


def _render_transient_chart(rows: list[dict], variant: str, path: Path) -> dict:
	colors = {"E01": "#1f77b4", "E02": "#ff7f0e", "E03": "#2ca02c", "E04": "#d62728"}
	events = sorted({(row["fixtureId"], row["eventOrdinal"], row["eventDate"], row["eventAmplitude"])
		for row in rows if row["variantId"] == variant and row["supportRole"] == "R1-eligible-W02-complete-event-response"},
		key=lambda key: (key[0], int(key[1])))
	if len(events) != 5:
		raise ValueError(f"transient chart event inventory is incomplete for {variant}: {len(events)}")
	fig, axes = plt.subplots(4, 5, figsize=(18, 12), sharex="col", sharey="row")
	for column, (fixture, event_ordinal, event_date, amplitude) in enumerate(events):
		for row_index, domain in enumerate(DOMAINS):
			ax = axes[row_index][column]
			for transform in cp2.TRANSFORMS:
				series = [r for r in rows if r["variantId"] == variant and r["fixtureId"] == fixture and
					r["eventOrdinal"] == event_ordinal and r["domain"] == domain and
				r["transformationIdentifier"] == transform and r["supportRole"] == "R1-eligible-W02-complete-event-response"]
				series.sort(key=lambda r: int(r["eventRelativeCoordinate"]))
				actual = [_float_or_none(r["actualEventContribution"]) for r in series]
				ideal = [_float_or_none(r["expectedEventContribution"]) for r in series]
				x = [int(r["eventRelativeCoordinate"]) for r in series]
				ax.plot(x, actual, color=colors[transform], marker="o", markersize=2, linewidth=0.9)
				ax.plot(x, ideal, color=colors[transform], linestyle=":", linewidth=0.7, alpha=0.65)
			ax.axvline(0, color="black", linewidth=0.5, alpha=0.5)
			if row_index == 0:
				ax.set_title(f"{fixture} s={event_ordinal}\n{event_date}, A={amplitude}", fontsize=8)
			if column == 0:
				ax.set_ylabel(f"{domain}\n{DOMAIN_UNITS[domain]}", fontsize=8)
			if row_index == 3:
				ax.set_xlabel("event-relative scheduled coordinate", fontsize=7)
			ax.grid(True, alpha=0.2)
	handles = [Line2D([0], [0], color=colors[t], marker="o", label=f"{t} observed") for t in cp2.TRANSFORMS]
	handles += [Line2D([0], [0], color="black", linestyle=":", label="isolated-event formula")]
	fig.legend(handles=handles, loc="upper center", ncol=5, fontsize=8)
	fig.suptitle(f"CP2.2 R1 transient event response — {variant}; W02 principal origins", y=1.02)
	fig.tight_layout(rect=(0, 0, 1, 0.98))
	fig.savefig(path, format="png", dpi=140)
	plt.close(fig)
	digest, size = cp2.sha256_file(path)
	return {"path": path.name, "sha256": digest, "bytes": size,
		"sourceTables": ["r1_transient_event_response.csv.gz", "r1_transient_response_waveforms.csv.gz"]}


def _render_mapping_chart(rows: list[dict], path: Path) -> dict:
	fig, axes = plt.subplots(1, 3, figsize=(15, 5))
	compressed = [r for r in rows if r["variantId"] == "compressed-d180" and
		r["eventType"] == "missing-scheduled-observation" and r["eventOrdinal"] == "180" and
		r["analysisSessionOrdinal"] not in (None, "", NULL)]
	compressed_groups = defaultdict(list)
	for row in compressed:
		compressed_groups[row["analysisScheduleOrdinal"]].append(row)
	for schedule, series in compressed_groups.items():
		series.sort(key=lambda r: int(r["scheduledCoordinate"]))
		axes[0].plot([int(r["scheduledCoordinate"]) for r in series],
			[_float_or_none(r["eligibleObservationCoordinate"]) for r in series], marker=".", label=f"origin s={series[0]['analysisSessionOrdinal']}")
	axes[0].set_title("Compressed-D180: missing 180")
	axes[0].set_ylabel("eligible-observation coordinate")
	axes[0].axvline(180, color="black", linestyle=":", linewidth=0.8)
	delayed = [r for r in rows if r["variantId"] == "delayed-d249" and
		r["eventType"] == "delayed-availability" and r["eventOrdinal"] == "249"]
	delayed_groups = defaultdict(list)
	for row in delayed:
		delayed_groups[row["analysisScheduleOrdinal"]].append(row)
	for schedule, series in sorted(delayed_groups.items(), key=lambda item: int(item[1][0]["analysisSessionOrdinal"])):
		series.sort(key=lambda r: int(r["scheduledCoordinate"]))
		axes[1].plot([int(r["scheduledCoordinate"]) for r in series],
			[_float_or_none(r["eligibleObservationCoordinate"]) for r in series], marker=".",
			label=f"origin s={series[0]['analysisSessionOrdinal']}")
	axes[1].set_title("Delayed-D249: pre/post admission")
	axes[1].axvline(249, color="black", linestyle=":", linewidth=0.8)
	baseline = [r for r in rows if r["variantId"] == "baseline" and r["eventType"] == "transient-shock" and
		r["fixtureId"] == "L07" and r["eventOrdinal"] == "150"]
	if baseline:
		selected = defaultdict(list)
		for row in baseline:
			selected[row["analysisScheduleOrdinal"]].append(row)
		for schedule, series in selected.items():
			series.sort(key=lambda r: int(r["scheduledCoordinate"]))
			axes[2].plot([int(r["scheduledCoordinate"]) for r in series],
				[_float_or_none(r["eligibleObservationCoordinate"]) for r in series], marker=".", label=f"origin s={series[0]['analysisSessionOrdinal']}")
	axes[2].set_title("Baseline: identity mapping")
	for ax in axes:
		ax.set_xlabel("scheduled-session coordinate")
		ax.grid(True, alpha=0.2)
		if ax.lines:
			ax.legend(fontsize=7)
	fig.suptitle("Cutoff-aware eligible-coordinate mapping; unavailable observations remain gaps")
	fig.tight_layout()
	fig.savefig(path, format="png", dpi=140)
	plt.close(fig)
	digest, size = cp2.sha256_file(path)
	return {"path": path.name, "sha256": digest, "bytes": size,
		"sourceTables": ["r1_event_source_waveforms.csv.gz"]}


def _render_c02_chart(d05: list[dict], summaries: list[dict], path: Path) -> dict:
	colors = {"W01": "#1f77b4", "W03": "#2ca02c", "W04": "#d62728"}
	units = {row["metricUnit"] for row in summaries if row["metricUnit"] not in (None, "", NULL)}
	if len(units) > 1:
		raise ValueError(f"C02 summary chart cannot share one unit across defined observations: {sorted(units)}")
	unit = next(iter(units), "no defined observations")
	fig, axes = plt.subplots(5, 1, figsize=(12, 14), sharex=True, sharey=True)
	for index, fixture in enumerate(cp2.FIXTURES):
		ax = axes[index]
		for alternate in ("W01", "W03", "W04"):
			for transform in cp2.TRANSFORMS:
				series = [r for r in d05 if r["fixtureId"] == fixture and r["variantId"] == "baseline" and
					r["alternateWindow"] == alternate and r["transformationIdentifier"] == transform and
					r["metricIdentifier"] == "aetherion.descriptive.signal.standard-deviation.population.v1"]
				series.sort(key=lambda row: int(row["scheduleOrdinal"]))
				if series:
					ax.plot([int(r["scheduleOrdinal"]) for r in series],
						[_json_scalar(r["signedDifferenceJson"]) if r["differenceStatus"] == "Available" else None for r in series],
						color=colors[alternate], linestyle=cp21.TRANSFORM_STYLES[transform], linewidth=0.8)
		ax.axhline(0, color="black", linewidth=0.5)
		ax.set_title(f"{fixture} / baseline / population SD", fontsize=9)
		ax.set_ylabel(unit)
		ax.grid(True, alpha=0.2)
		if index == 4:
			ax.set_xlabel("scheduled origin index")
	fig.legend(handles=[Line2D([0], [0], color=colors[w], label=f"{w} − W02") for w in colors] +
		[Line2D([0], [0], color="black", linestyle=cp21.TRANSFORM_STYLES[t], label=t) for t in cp2.TRANSFORMS],
		loc="upper center", ncol=7)
	fig.suptitle("C02 full-window population-SD signed differences; defined values use the metric signal unit", y=1.005)
	fig.tight_layout(rect=(0, 0, 1, 0.985))
	fig.savefig(path, format="png", dpi=140)
	plt.close(fig)
	digest, size = cp2.sha256_file(path)
	return {"path": path.name, "sha256": digest, "bytes": size,
		"sourceTables": ["r1_c02_unit_summaries.csv.gz", "acceptedInput:D05_training_window_comparisons.csv"]}


def _table_inventory(directory: Path, tables: dict[str, list[dict]]) -> list[dict]:
	result = []
	for name, rows in sorted(tables.items()):
		path = directory / name
		cp2._write_csv_gz(path, rows)
		digest, size = cp2.sha256_file(path)
		content_digest = hashlib.sha256()
		content_bytes = 0
		with gzip.open(path, "rb") as stream:
			for block in iter(lambda: stream.read(1024 * 1024), b""):
				content_digest.update(block)
				content_bytes += len(block)
		result.append({"path": name, "sha256": digest, "bytes": size,
			"contentSha256": content_digest.hexdigest(), "contentBytes": content_bytes,
			"rowCount": len(rows)})
	return result


def _implementation_inventory() -> list[dict]:
	return [dict(item) for item in _git_provenance()["files"]]


def _is_sha256(value: object) -> bool:
	return isinstance(value, str) and len(value) == 64 and all(char in "0123456789abcdef" for char in value)


def _require_keys(record: object, expected: set[str] | frozenset[str], label: str) -> dict:
	if not isinstance(record, dict) or set(record) != set(expected):
		raise ValueError(f"CP2.2 R1 {label} fields are missing, duplicated, or unexpected")
	return record


def _manifest_identity(manifest: dict) -> str:
	if not isinstance(manifest, dict):
		raise ValueError("CP2.2 R1 manifest must be a JSON object")
	material = _require_keys(manifest.get("identityMaterial"), IDENTITY_MATERIAL_KEYS, "identity material")
	if material["schema"] != manifest.get("schema") or material["schemaVersion"] != manifest.get("schemaVersion"):
		raise ValueError("CP2.2 R1 schema metadata differs from identity material")
	if material["r1Schema"] != manifest.get("r1Schema"):
		raise ValueError("CP2.2 R1 schema association differs from identity material")
	schema_record = _require_keys(material["r1Schema"], {"path", "sha256", "bytes"}, "schema association")
	if schema_record["path"] != "refinement_r1_schema.v1.json" or not _is_sha256(schema_record["sha256"]) or \
	   type(schema_record["bytes"]) is not int or schema_record["bytes"] <= 0:
		raise ValueError("CP2.2 R1 schema association is invalid")
	if material["originalCP2_2AnalysisIdentity"] != manifest.get("originalAnalysisIdentity"):
		raise ValueError("CP2.2 R1 original analysis identity differs from identity material")
	accepted_inputs = _require_keys(material["acceptedInputs"], {
		"originalExtractionIdentity", "d11ExtractionIdentity", "cp2_1AnalysisIdentity", "cp2_1R1Identity",
		"cp2_1PackageManifestSha256", "cp2_1R1ManifestSha256", "originalCP2_2ManifestSha256",
		"acceptedEvidenceGate"}, "accepted-input identity")
	if manifest.get("acceptedInputs") != accepted_inputs:
		raise ValueError("CP2.2 R1 accepted dependencies differ from identity material")
	if (accepted_inputs["originalExtractionIdentity"], accepted_inputs["d11ExtractionIdentity"],
		accepted_inputs["cp2_1AnalysisIdentity"], accepted_inputs["cp2_1R1Identity"]) != (
		cp2.ORIGINAL_IDENTITY, cp2.D11_IDENTITY, CP2_1_ANALYSIS_IDENTITY, CP2_1_R1_IDENTITY):
		raise ValueError("CP2.2 R1 accepted dependency identities differ")
	for key in ("cp2_1PackageManifestSha256", "cp2_1R1ManifestSha256", "originalCP2_2ManifestSha256"):
		if not _is_sha256(accepted_inputs[key]):
			raise ValueError(f"CP2.2 R1 accepted dependency manifest digest is invalid: {key}")
	accepted_gate = _require_keys(accepted_inputs["acceptedEvidenceGate"], {
		"d01ExperimentCount", "d01DerivedRecordCount", "d11AcceptedComplete", "d11RowCount",
		"d11D06AssociationsReconciled", "d01Identity", "d11Identity"}, "accepted evidence identity")
	accepted_verification = manifest.get("acceptedEvidenceVerification")
	if not isinstance(accepted_verification, dict):
		raise ValueError("CP2.2 R1 accepted-evidence verification is missing")
	d01, d11 = accepted_verification.get("d01"), accepted_verification.get("d11")
	if not isinstance(d01, dict) or not isinstance(d11, dict):
		raise ValueError("CP2.2 R1 accepted-evidence verification records are incomplete")
	observed_gate = {
		"d01ExperimentCount": d01.get("experimentCount"), "d01DerivedRecordCount": d01.get("datasetRows"),
		"d11AcceptedComplete": d11.get("acceptedComplete"), "d11RowCount": d11.get("rowCount"),
		"d11D06AssociationsReconciled": d11.get("acceptedD06RowsReconciled"),
		"d01Identity": d01.get("verifiedExtractionIdentity"),
		"d11Identity": d11.get("agreementExtractionIdentity")}
	if accepted_gate != observed_gate:
		raise ValueError("CP2.2 R1 accepted-evidence records differ from identity material")
	if manifest.get("cp2_1AnalysisIdentity") != accepted_inputs["cp2_1AnalysisIdentity"] or \
	   manifest.get("cp2_1R1Identity") != accepted_inputs["cp2_1R1Identity"]:
		raise ValueError("CP2.2 R1 CP2.1 dependency associations differ from identity material")
	original_package = _require_keys(manifest.get("originalCP2_2AnalysisPackage"), {
		"identity", "manifestSha256", "preserved", "historicalWaveformCheckCount"}, "original CP2.2 package")
	if (original_package["identity"], original_package["manifestSha256"], original_package["preserved"],
		original_package["historicalWaveformCheckCount"]) != (
		material["originalCP2_2AnalysisIdentity"], accepted_inputs["originalCP2_2ManifestSha256"], True, 2893122):
		raise ValueError("CP2.2 R1 historical package association differs from identity material")
	report = _require_keys(manifest.get("report"), {
		"path", "sha256", "bytes", "copyRelativePath", "copySha256", "copyBytes"}, "report association")
	if report["path"] != REPORT_FILENAME or report["copyRelativePath"] != EXPECTED_REPORT_COPY_PATH or \
	   report["sha256"] != report["copySha256"] or report["bytes"] != report["copyBytes"] or \
	   not _is_sha256(report["sha256"]) or type(report["bytes"]) is not int or report["bytes"] <= 0:
		raise ValueError("CP2.2 R1 report association is inconsistent")
	if material["startingRevision"] != R1_STARTING_REVISION or material["startingWorkingTree"] != "clean":
		raise ValueError("CP2.2 R1 starting provenance differs from identity material")
	if material["frozenExpectationsRevision"] != cp2.EXPECTATIONS_REVISION or \
	   manifest.get("expectations") != {"path": EXPECTED_FROZEN_EXPECTATIONS_PATH,
		"revision": cp2.EXPECTATIONS_REVISION}:
		raise ValueError("CP2.2 R1 frozen-expectations association differs from identity material")
	policy = _require_keys(material["refinedSelectionPolicy"], {
		"path", "revision", "window", "originOrder", "requiredRelativeCoordinates", "requiredDomains",
		"supplementaryView"}, "refined selection policy")
	if policy["path"] != R1_EXPECTATIONS_PATH or policy["revision"] != R1_EXPECTATIONS_REVISION or \
	   manifest.get("refinedSelectionPolicy") != policy:
		raise ValueError("CP2.2 R1 refined selection policy differs from identity material")
	implementation = _require_keys(material["implementation"], {
		"branch", "revision", "workingTree", "predeclaredPolicyRevision", "files", "pythonVersion", "platform"},
		"implementation provenance")
	if manifest.get("implementation") != implementation or implementation["branch"] != "draft/A2.1.2.2a.3.3-CP2.2" or \
	   implementation["workingTree"] != "clean" or implementation["predeclaredPolicyRevision"] != R1_EXPECTATIONS_REVISION or \
	   not isinstance(implementation["revision"], str) or len(implementation["revision"]) != 40 or \
	   any(char not in "0123456789abcdef" for char in implementation["revision"]):
		raise ValueError("CP2.2 R1 implementation provenance differs from identity material")
	implementation_files = implementation["files"]
	if not isinstance(implementation_files, list) or [item.get("path") for item in implementation_files
		if isinstance(item, dict)] != list(IMPLEMENTATION_PATHS) or len(implementation_files) != len(IMPLEMENTATION_PATHS):
		raise ValueError("CP2.2 R1 implementation file inventory is missing, duplicated, or out of order")
	for item in implementation_files:
		item = _require_keys(item, {"path", "sha256", "bytes"}, "implementation file")
		if not _is_sha256(item["sha256"]) or type(item["bytes"]) is not int or item["bytes"] <= 0:
			raise ValueError("CP2.2 R1 implementation file digest or length is invalid")
	selection = _require_keys(material["selection"], {
		"transientEventTransformationCellCount", "transientDispositionCounts", "selectedD09OriginCount",
		"l09SelectedOriginCount", "coordinateMappingPolicy", "coordinateMappingVerification"}, "selection inventory")
	if manifest.get("selection") != selection:
		raise ValueError("CP2.2 R1 selection inventory differs from identity material")
	coordinate_verification = _require_keys(selection["coordinateMappingVerification"], {
		"baselineIdentityRows", "compressedMappedRows", "delayedPreAdmissionOrigin", "delayedPostAdmissionOrigin"},
		"coordinate mapping verification")
	if (selection["transientEventTransformationCellCount"] != 60 or
		type(selection["selectedD09OriginCount"]) is not int or type(selection["l09SelectedOriginCount"]) is not int or
		type(coordinate_verification["baselineIdentityRows"]) is not int or
		type(coordinate_verification["compressedMappedRows"]) is not int or
		coordinate_verification["delayedPreAdmissionOrigin"] != "251" or
		not isinstance(coordinate_verification["delayedPostAdmissionOrigin"], str)):
		raise ValueError("CP2.2 R1 selection inventory values are invalid")
	dispositions = selection["transientDispositionCounts"]
	if not isinstance(dispositions, dict) or not dispositions or any(
		status not in {"evaluated", "qualified", "unavailable", "not-applicable"} or type(count) is not int or count < 0
		for status, count in dispositions.items()) or sum(dispositions.values()) != 60:
		raise ValueError("CP2.2 R1 transient disposition inventory is invalid")
	table_records = material["tables"]
	if not isinstance(table_records, list) or manifest.get("tables") != table_records or \
	   [record.get("path") for record in table_records if isinstance(record, dict)] != sorted(TABLE_NAMES) or \
	   len(table_records) != len(TABLE_NAMES):
		raise ValueError("CP2.2 R1 ordered table records differ from identity material or schema")
	for record in table_records:
		record = _require_keys(record, TABLE_RECORD_KEYS, "table record")
		if not _is_sha256(record["sha256"]) or not _is_sha256(record["contentSha256"]) or any(
			type(record[field]) is not int or record[field] < 0 for field in ("bytes", "contentBytes", "rowCount")):
			raise ValueError(f"CP2.2 R1 table record metadata is invalid: {record['path']}")
	chart_records = manifest.get("charts")
	if not isinstance(chart_records, list) or len(chart_records) != len(CHART_SOURCE_ASSOCIATIONS):
		raise ValueError("CP2.2 R1 chart inventory is missing or duplicated")
	chart_associations = []
	for chart, (expected_path, expected_sources) in zip(chart_records, CHART_SOURCE_ASSOCIATIONS):
		chart = _require_keys(chart, {"path", "sha256", "bytes", "sourceTables"}, "chart record")
		if chart["path"] != expected_path or chart["sourceTables"] != list(expected_sources) or \
		   not _is_sha256(chart["sha256"]) or type(chart["bytes"]) is not int or chart["bytes"] <= 0:
			raise ValueError("CP2.2 R1 chart path, digest, or source association is inconsistent")
		chart_associations.append({"path": chart["path"], "sourceTables": chart["sourceTables"]})
	if material["chartAssociations"] != chart_associations:
		raise ValueError("CP2.2 R1 chart source associations differ from identity material")
	if not isinstance(material["plottingDependencyVersions"], dict) or not material["plottingDependencyVersions"] or \
	   material["deterministicTablesVersusPng"] != "table content is deterministic; PNG byte encoding is environment-dependent":
		raise ValueError("CP2.2 R1 deterministic-table/PNG identity boundary is invalid")
	return R1_IDENTITY_SCHEMA + ":" + hashlib.sha256(_json(material).encode("utf-8")).hexdigest()


def _write_report(path: Path, identity: str, gate: dict, transient: list[dict], l09: list[dict],
				  transient_waveforms: list[dict], transient_w01: list[dict],
				  c02: list[dict], source_rows: list[dict],
				  coordinate_mapping_verification: dict, tables: list[dict], charts: list[dict],
				  resources: dict) -> None:
	count = Counter(row["disposition"] for row in transient)
	transient_lines = ["| Fixture | Variant | Event s | Amplitude | SMA | W02 origin (schedule/session) | Disposition | Waveform rows |",
		"|---|---|---:|---:|---|---|---|---:|"]
	for row in transient:
		transient_lines.append(f"| {row['fixtureId']} | {row['variantId']} | {row['eventOrdinal']} | {row['eventAmplitude']} {row['eventAmplitudeUnit']} | "
			f"{row['transformationIdentifier']} | {row['analysisScheduleOrdinal']} / {row['analysisSessionOrdinal']} | {row['disposition']} | {row['profileRowCount']} |")
	first_event = [row for row in transient if row["fixtureId"] == "L15" and row["eventOrdinal"] == "80"]
	l15_lines = ["| Variant | SMA | Origin schedule/session | Observed event level contribution | Endpoint residual | First difference at event | Second difference at event | Recovery coordinate |",
		"|---|---|---|---:|---:|---:|---:|---:|"]
	for row in first_event:
		profile = [item for item in transient_waveforms if item["fixtureId"] == "L15" and
			item["variantId"] == row["variantId"] and item["eventOrdinal"] == "80" and
			item["transformationIdentifier"] == row["transformationIdentifier"] and
			item["supportRole"] == "R1-eligible-W02-complete-event-response" and
			item["scheduledCoordinate"] == "80"]
		value_for = lambda domain: next((item["actualEventContribution"] for item in profile
			if item["domain"] == domain), NULL)
		l15_lines.append(f"| {row['variantId']} | {row['transformationIdentifier']} | {row['analysisScheduleOrdinal']} / {row['analysisSessionOrdinal']} | "
			f"{value_for('Levels')} | {value_for('EndpointAlignedResiduals')} | {value_for('FirstDifferences')} | "
			f"{value_for('SecondDifferences')} | {row['recoveryCoordinate']} |")
	w01_lines = ["| Variant | SMA | Origin schedule/session | Event level contribution | Endpoint residual | First difference | Second difference | Recovery coordinate |",
		"|---|---|---|---:|---:|---:|---:|---:|"]
	for variant in cp2.VARIANTS:
		for transform in cp2.TRANSFORMS:
			profile = [item for item in transient_w01 if item["fixtureId"] == "L15" and item["variantId"] == variant and
				item["eventOrdinal"] == "80" and item["transformationIdentifier"] == transform and
				item["supportRole"] == "supplementary-W01-early-origin-perspective" and
				item["scheduledCoordinate"] == "80"]
			origin = profile[0] if profile else {}
			value_for = lambda domain: next((item["actualEventContribution"] for item in profile
				if item["domain"] == domain), NULL)
			w01_lines.append(f"| {variant} | {transform} | {origin.get('analysisScheduleOrdinal', NULL)} / {origin.get('analysisSessionOrdinal', NULL)} | "
				f"{value_for('Levels')} | {value_for('EndpointAlignedResiduals')} | {value_for('FirstDifferences')} | "
				f"{value_for('SecondDifferences')} | {int(80 + cp2.WIDTHS[transform])} |")
	c02_lines = ["| Fixture | Variant | Alternate − W02 | Defined / scheduled | Metric and difference unit | Unavailable source-row unit metadata |",
		"|---|---|---:|---:|---|---|"]
	for row in c02:
		c02_lines.append(f"| {row['fixtureId']} | {row['variantId']} | {row['alternateWindow']} − W02 | "
			f"{row['definedCount']}/{row['scheduledOriginDenominator']} | {row['metricUnit']} | "
			f"`{row['originalUnavailableUnitCountsJson']}` |")
	turning_counts = Counter(row["status"] for row in l09)
	turning_available = [row for row in l09 if row["status"] in ("evaluated", "qualified")]
	turning_displacement = [int(row["turningCoordinateDisplacement"]) for row in turning_available]
	peak_displacement = [float(row["peakLevelDisplacement"]) for row in turning_available]
	turning_range = (f"{min(turning_displacement)}…{max(turning_displacement)}"
		if turning_displacement else "no complete local support")
	peak_range = (f"{min(peak_displacement):.9g}…{max(peak_displacement):.9g} source-value"
		if peak_displacement else "no complete local support")
	turning_results = []
	for transform in cp2.TRANSFORMS:
		observations = sorted({(int(row["observedTurningCoordinate"]), int(row["plateauStart"]),
			int(row["plateauEnd"]), int(row["turningCoordinateDisplacement"]), float(row["peakLevelDisplacement"]))
			for row in turning_available if row["transformationIdentifier"] == transform})
		for coordinate, plateau_start, plateau_end, displacement, peak_delta in observations:
			turning_results.append(f"{transform}: s={coordinate}, plateau {plateau_start}–{plateau_end}, "
				f"Δs={displacement}, Δpeak={peak_delta:.9g} source-value")
	chart_lines = [f"- `{row['path']}` — source tables: {', '.join('`'+name+'`' for name in row['sourceTables'])}." for row in charts]
	lines = [
		"# Aetherion A2.1.2.2a.3.3 CP2.2 R1 — Scientific Selection and Metadata Refinement", "",
		f"R1 analysis identity: `{identity}`.", "",
		f"R1 started from clean revision `{R1_STARTING_REVISION}` on `draft/A2.1.2.2a.3.3-CP2.2`; the predeclared refinement policy is committed at `{R1_EXPECTATIONS_REVISION}`.", "",
		"This separately versioned research refinement preserves the original CP2.2 report, manifest, 25 tables, 12 charts, accepted inputs, and 2,893,122 historical waveform checks. It does not replace or rewrite historical evidence.", "",
		"## Accepted evidence gate", "",
		f"Read-only D01–D10 verification accepted {gate['d01']['experimentCount']} experiments and {gate['d01']['datasetRows']:,} records under `{gate['d01']['verifiedExtractionIdentity']}`. Accepted-complete D11 verified {gate['d11']['rowCount']:,} rows and {gate['d11']['acceptedD06RowsReconciled']:,} D06 associations under `{gate['d11']['agreementExtractionIdentity']}`. The CP2.1, CP2.1 R1, and historical CP2.2 packages were independently verified before R1 analysis. No extraction regeneration or numerical experiment rerun occurred.", "",
		"## F1 — Complete transient-event response coverage", "",
		"Root cause: the historical event-source selector chose the event-available origin nearest the event before checking W02 eligibility or complete response support. For L15 s=80, this selected an early W02-ineligible origin; the response-profile writer then found no W02 waveform rows and emitted no profile. R1 considers only actual scheduled origins in ascending order, requires event admission, an eligible successful W02 configuration, and complete D09 output coordinates from s−1 through s+m+1 in all four waveform domains with complete transformation and derivative support. Each event/variant/transformation cell now has an explicit disposition; no origin is invented.", "",
		"The five frozen transient events across Baseline, Compressed-D180, and Delayed-D249 produce 60 principal combinations. Directly applicable isolated-impulse results use the unchanged accepted tolerance and the formula `A/m` across the m response outputs; non-contiguous operands are qualified rather than forced into that formula. Event-specific recovery is reported at s+m; window statistics retain their distinct historical-memory interpretation.", "",
		"### Principal selection inventory", "", *transient_lines, "",
		"### L15 first event (s=80; A=+30)", "",
		"The earliest eligible W02 origin with full response support is selected independently per transformation. At s=80 the expected transformed event contributions for widths 1, 2, 3, and 5 are +30, +15, +10, and +6; event-centered residual/difference values and all coordinates are retained in the source-associated waveform table. The W01 early-origin view is separately labeled and never substitutes for the W02 principal result.", "",
		*l15_lines, "",
		"The transient response chart includes all five events for each source variant and preserves event-relative coordinate gaps. Solid traces are accepted D09 values; dotted traces are the applicable isolated-event formula.", "",
		"## F2 — C02 dimensional metadata", "",
		"Root cause: the report used the first row's `unit`, and the first row was unavailable for W03/W04 groups where the accepted workflow emitted the `unitless` fallback because neither comparison metric had a numerical unit. D05 available rows and metric evidence preserve the signal unit; unavailable metadata is left unchanged. This is a research-reporting selection defect, not an accepted production evidence inconsistency: when both operands are defined, the production workflow rejects mismatched metric units, and the population-SD metric contract states the same unit as levels.", "",
		"R1 selects a summary unit only from defined D05 comparisons, validates it against the authoritative metric evidence and all other defined rows, and rejects inconsistent defined units. Groups with no defined values use a null summary unit and an explicit no-defined status. Original unavailable-row unit metadata and exact status denominators remain in the accepted D05 table; R1 reports their counts separately.", "",
		"| Fixture | Variant | Alternate − W02 | Defined / scheduled | Metric and difference unit | Unavailable source-row unit metadata |", "|---|---|---:|---:|---|---|", *c02_lines[2:], "",
		"The corrected C02 chart is bound to the C02 source table and uses signal-value units for defined signed differences; unavailable values remain gaps.", "",
		"## F3 — L09 turning-point support and dimensions", "",
		"R1 requires every scheduled coordinate in the predeclared local bracket (one coordinate before the analytical plateau through one after), the entire exact-maximum plateau, complete source operands, and accepted transformation context. It selects the earliest exact maximum, records the complete plateau, and never interpolates. Internal holes or incomplete operand/context support produce explicit unavailable rows; unrelated fitting-window coordinates need not be contiguous. Complete supported measurements are checked against the frozen piecewise-linear reversal; an unexpected turning coordinate or plateau blocks publication.", "",
		"Turning coordinate and displacement are reported in scheduled-session-coordinate units. Transformed peak level and peak-level displacement are separately identified in source-value units. The corrected table retains support coordinates, operand mappings, origin, window, transformation, and explicit status.", "",
		f"Corrected L09 status counts over selected actual origins/configurations: `{_json(dict(sorted(turning_counts.items())))}`.", "",
		f"With complete local support, turning-coordinate displacement spans {turning_range} scheduled-session coordinates and peak-level displacement spans {peak_range}; unavailable and not-applicable rows are excluded.", "",
		f"Supported turning/plateau/level-displacement values: {'; '.join(turning_results) if turning_results else 'none'}.", "",
		"## F4 — Cutoff-aware eligible-observation coordinates", "",
		"Root cause: the historical event-source table assigned eligible coordinates from a compressed-D180 ordinal shortcut regardless of the observation's actual admission at the chosen cutoff. R1 builds the eligible coordinate from the zero-based position in the complete ordered source-observation sequence admitted at each origin cutoff. Scheduled coordinate, physical source row, availability, and realized eligible coordinate remain separate; unavailable observations receive no eligible coordinate. Missing D180 and delayed-unavailable D249 are distinct statuses.", "",
		f"At delayed origin s=251, scheduled coordinate 250 maps to eligible coordinate 249, coordinate 251 maps to 250, and D249 remains unavailable. At the first qualifying later actual origin s={coordinate_mapping_verification['delayedPostAdmissionOrigin']}, admitted D249 maps to eligible 249 and following observations map to 250/251. Baseline identity and compressed-D180 removal are also verified. This is targeted coordinate mapping only; comprehensive missing/delayed characterization remains CP2.4.", "",
		"## Regression and provenance", "",
		"The R1 tables use accepted D05 and selective accepted D09 evidence only. The original expectations were not changed; the refined selection policy was committed before newly selected outcome review. Manifest inputs bind original CP2.2, accepted CP1 identities, CP2.1/CP2.1 R1 dependencies, frozen expectation revision, policy revision, committed implementation digests, selected origins, table digests/row counts, chart digests/source associations, and this report. PNG byte encoding is environment-dependent; deterministic table content is separately hashed.", "",
		"### Charts", "", *chart_lines, "",
		f"Verification time: {resources['verificationSeconds']:.3f}s; R1 analysis time: {resources['analysisSeconds']:.3f}s; chart-generation time: {resources['chartGenerationSeconds']:.3f}s. Selective D09 queries: {resources['d09QueryCalls']}; accepted segment reads observed: {resources['d09SegmentReads']}. Peak observed working set: {resources['peakObservedWorkingSetBytes']} bytes; compressed tables: {resources['tableBytes']} bytes; decoded table content: {resources['tableContentBytes']} bytes; charts: {resources['chartBytes']} bytes. These are measurements, not guaranteed resource bounds.", "",
		f"Python regressions passed: {INHERITED_PYTHON_TEST_COUNT} inherited baseline tests plus {R1_FOCUSED_TEST_COUNT} focused R1 tests ({INHERITED_PYTHON_TEST_COUNT + R1_FOCUSED_TEST_COUNT} total). The inherited 667-test C# regression and TensorSpace T5 verification remain accepted evidence; no C# rebuild, production numerical change, CP2.3 work, or CP2.4 implementation occurred.", "",
	]
	path.write_text("\n".join(lines), encoding="utf-8", newline="\n")


def _publish_r1_output(staging: Path, output: Path, report_copy: Path) -> dict:
	os.replace(staging, output)
	try:
		cp2._atomic_write(report_copy, (output / REPORT_FILENAME).read_bytes())
		return verify_r1_output(output, report_copy, expected_identity=None)
	except BaseException:
		if report_copy.exists():
			report_copy.unlink()
		shutil.rmtree(output)
		raise


def _build_r1(original_cp2_1: Path, original_cp2_1_r1: Path, original_cp2_2: Path,
			  original_output: Path, d11_output: Path, artifact_root: Path, ledger: Path,
			  source_fixtures: Path, output: Path, report_copy: Path) -> dict:
	if output.exists() or report_copy.exists():
		raise ValueError("R1 output and report-copy destinations must not already exist")
	implementation = _git_provenance()
	gate = _verify_preconditions(original_cp2_1, original_cp2_1_r1, original_cp2_2,
		original_output, d11_output, artifact_root, ledger, source_fixtures,
		REPO_ROOT / "Aetherion" / "docs" / "A2_1_2_2A_3_3_CP2_2_TRANSIENT_AND_PERSISTENT_LOCAL_DYNAMICS.md")
	analysis_started = time.perf_counter()
	data = _load_selected_inputs(original_output, source_fixtures)
	origin_rows_by_key, configs_by_origin, ordered_origins_by_key = _origin_maps(data["D02"])
	d01_by_key = {(row["fixtureId"], row["variantId"]): row["manifestIdentity"] for row in data["D01"]}
	history = _read_gzip(original_cp2_2 / "event_source_waveforms.csv.gz")
	cache, diagnostics = {}, {"queryCalls": 0, "segmentReads": 0}
	original_reader = cp2.extraction.segmented._read_segment
	def counted_reader(*args, **kwargs):
		diagnostics["segmentReads"] += 1
		return original_reader(*args, **kwargs)
	cp2.extraction.segmented._read_segment = counted_reader
	try:
		transient_w02, transient_summary, transient_candidates = _select_transient_profiles(
			data["D10"], data, ordered_origins_by_key, configs_by_origin, artifact_root, ledger, cache, diagnostics, "W02", "principal")
		w01_events = [row for row in data["D10"] if row["fixtureId"] == "L15" and row["eventType"] == "transient-shock" and
			row["scheduledEventOrdinal"] == "80"]
		transient_w01, w01_summary, w01_candidates = _select_transient_profiles(
			w01_events, data, ordered_origins_by_key, configs_by_origin, artifact_root, ledger, cache, diagnostics, "W01", "supplementary")
		selected_old_origins = _read_gzip(original_cp2_2 / "selected_d09_origins.csv.gz")
		turning = _l09_turning_rows(data, origin_rows_by_key, configs_by_origin, selected_old_origins,
			artifact_root, ledger, cache, diagnostics)
	finally:
		cp2.extraction.segmented._read_segment = original_reader
	event_sources = _event_source_waveforms(data, history, origin_rows_by_key, ordered_origins_by_key)
	transient_inventory = _validate_transient_inventory(transient_summary, transient_w02)
	coordinate_mapping_verification = _validate_event_source_mappings(event_sources)
	c02_summaries = _c02_unit_summaries(data["D05"])
	if len(c02_summaries) != 45:
		raise ValueError(f"C02 summary inventory differs from 45: {len(c02_summaries)}")
	resources = {"verificationSeconds": gate["verificationSeconds"],
		"analysisSeconds": time.perf_counter() - analysis_started, "d09QueryCalls": diagnostics["queryCalls"],
		"d09SegmentReads": diagnostics["segmentReads"], "peakObservedWorkingSetBytes": cp21._memory_observation().get("peakObservedWorkingSetBytes")}
	analysis_package_manifest = _read_json(original_cp2_2 / "analysis_manifest.v1.json")
	cp2_1_manifest = _read_json(original_cp2_1 / "analysis_manifest.v1.json")
	cp2_1_r1_manifest = _read_json(original_cp2_1_r1 / "r1_manifest.v1.json")
	tables = {
		"r1_transient_event_response.csv.gz": transient_summary,
		"r1_transient_response_waveforms.csv.gz": transient_w02,
		"r1_transient_selection_candidates.csv.gz": transient_candidates,
		"r1_l15_s80_w01_perspective.csv.gz": transient_w01,
		"r1_event_source_waveforms.csv.gz": event_sources,
		"r1_c02_unit_summaries.csv.gz": c02_summaries,
		"r1_l09_turning_points.csv.gz": turning,
	}
	if set(tables) != set(TABLE_NAMES):
		raise ValueError("R1 table inventory does not match the versioned schema")
	output.parent.mkdir(parents=True, exist_ok=True)
	staging = Path(tempfile.mkdtemp(prefix=f".{output.name}.staging-", dir=output.parent))
	try:
		table_records = _table_inventory(staging, tables)
		chart_started = time.perf_counter()
		charts = [_render_transient_chart(transient_w02, variant, staging / f"r1_transient_{variant}.png")
			for variant in cp2.VARIANTS]
		charts.extend((_render_mapping_chart(event_sources, staging / "r1_event_coordinate_mappings.png"),
			_render_c02_chart(data["D05"], c02_summaries, staging / "r1_c02_unit_corrected.png")))
		resources["chartGenerationSeconds"] = time.perf_counter() - chart_started
		resources["tableBytes"] = sum(row["bytes"] for row in table_records)
		resources["tableContentBytes"] = sum(row["contentBytes"] for row in table_records)
		resources["chartBytes"] = sum(row["bytes"] for row in charts)
		schema_path = CP2_RESEARCH_DIR / "refinement_r1_schema.v1.json"
		schema_digest, schema_bytes = cp2.sha256_file(schema_path)
		identity_material = {
			"schema": R1_SCHEMA, "schemaVersion": 1,
			"startingRevision": R1_STARTING_REVISION, "startingWorkingTree": "clean",
			"r1Schema": {"path": schema_path.name, "sha256": schema_digest, "bytes": schema_bytes},
			"originalCP2_2AnalysisIdentity": ORIGINAL_ANALYSIS_IDENTITY,
			"acceptedInputs": {"originalExtractionIdentity": cp2.ORIGINAL_IDENTITY,
				"d11ExtractionIdentity": cp2.D11_IDENTITY,
				"cp2_1AnalysisIdentity": CP2_1_ANALYSIS_IDENTITY,
				"cp2_1R1Identity": CP2_1_R1_IDENTITY,
				"cp2_1PackageManifestSha256": cp2.sha256_file(original_cp2_1 / "analysis_manifest.v1.json")[0],
				"cp2_1R1ManifestSha256": cp2.sha256_file(original_cp2_1_r1 / "r1_manifest.v1.json")[0],
				"originalCP2_2ManifestSha256": cp2.sha256_file(original_cp2_2 / "analysis_manifest.v1.json")[0],
				"acceptedEvidenceGate": {"d01ExperimentCount": gate["d01"]["experimentCount"],
					"d01DerivedRecordCount": gate["d01"]["datasetRows"], "d11AcceptedComplete": gate["d11"]["acceptedComplete"],
					"d11RowCount": gate["d11"]["rowCount"], "d11D06AssociationsReconciled": gate["d11"]["acceptedD06RowsReconciled"],
					"d01Identity": gate["d01"]["verifiedExtractionIdentity"],
					"d11Identity": gate["d11"]["agreementExtractionIdentity"]}},
			"frozenExpectationsRevision": cp2.EXPECTATIONS_REVISION,
			"refinedSelectionPolicy": {"path": R1_EXPECTATIONS_PATH, "revision": implementation["predeclaredPolicyRevision"],
				"window": "W02", "originOrder": "earliest actual scheduled origin per event/variant/transformation",
				"requiredRelativeCoordinates": "-1 through m+1 inclusive", "requiredDomains": list(DOMAINS),
				"supplementaryView": "L15 s=80 W01 separately labeled"},
			"implementation": implementation,
			"selection": {"transientEventTransformationCellCount": len(transient_summary),
				"transientDispositionCounts": transient_inventory["dispositionCounts"],
				"selectedD09OriginCount": len(cache), "l09SelectedOriginCount": len({(r["fixtureId"], r["variantId"], r["analysisScheduleOrdinal"]) for r in turning}),
				"coordinateMappingPolicy": "cutoff-admitted complete ordered source observations indexed from zero",
				"coordinateMappingVerification": coordinate_mapping_verification},
			"tables": table_records,
			"chartAssociations": [{"path": chart["path"], "sourceTables": chart["sourceTables"]} for chart in charts],
			"plottingDependencyVersions": cp21._plotting_dependency_versions(),
			"deterministicTablesVersusPng": "table content is deterministic; PNG byte encoding is environment-dependent"}
		identity = R1_IDENTITY_SCHEMA + ":" + hashlib.sha256(_json(identity_material).encode("utf-8")).hexdigest()
		report = staging / REPORT_FILENAME
		_write_report(report, identity, gate, transient_summary, turning, transient_w02, transient_w01, c02_summaries, event_sources,
			coordinate_mapping_verification, table_records, charts, resources)
		report_digest, report_bytes = cp2.sha256_file(report)
		manifest = {"schema": R1_SCHEMA, "schemaVersion": 1, "refinementIdentity": identity,
			"identityMaterial": identity_material, "originalAnalysisIdentity": ORIGINAL_ANALYSIS_IDENTITY,
			"r1Schema": identity_material["r1Schema"],
			"acceptedInputs": identity_material["acceptedInputs"],
			"acceptedEvidenceVerification": {"d01": gate["d01"], "d11": gate["d11"]},
			"cp2_1AnalysisIdentity": CP2_1_ANALYSIS_IDENTITY, "cp2_1R1Identity": CP2_1_R1_IDENTITY,
			"expectations": {"path": "Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_2/PREDECLARED_EXPECTATIONS_V1.md",
				"revision": cp2.EXPECTATIONS_REVISION},
			"refinedSelectionPolicy": identity_material["refinedSelectionPolicy"],
			"originalCP2_2AnalysisPackage": {"identity": ORIGINAL_ANALYSIS_IDENTITY,
				"manifestSha256": identity_material["acceptedInputs"]["originalCP2_2ManifestSha256"],
				"preserved": True, "historicalWaveformCheckCount": 2893122},
			"implementation": implementation, "selection": identity_material["selection"],
			"tables": table_records, "charts": charts,
			"report": {"path": report.name, "sha256": report_digest, "bytes": report_bytes,
				"copyRelativePath": report_copy.relative_to(REPO_ROOT).as_posix(),
				"copySha256": report_digest, "copyBytes": report_bytes},
			"resources": resources}
		(staging / "r1_manifest.v1.json").write_text(json.dumps(manifest, ensure_ascii=False, sort_keys=True,
			indent=2, allow_nan=False) + "\n", encoding="utf-8", newline="\n")
		verify_r1_output(staging, expected_identity=None)
		if output.exists():
			raise ValueError("R1 output destination appeared during staging")
		_publish_r1_output(staging, output, report_copy)
		return {"refinementIdentity": identity, "output": str(output), "reportCopy": str(report_copy),
			"tableCount": len(table_records), "chartCount": len(charts), "transientCombinations": len(transient_summary),
			"d09QueryCalls": diagnostics["queryCalls"], "d09SegmentReads": diagnostics["segmentReads"],
			"resources": resources}
	except BaseException:
		if staging.exists():
			shutil.rmtree(staging)
		raise


def verify_r1_output(directory: Path, report_copy: Path | None = None,
				 expected_identity: str | None = ACCEPTED_R1_IDENTITY) -> dict:
	manifest = _read_json(directory / "r1_manifest.v1.json")
	if manifest.get("schema") != R1_SCHEMA or manifest.get("schemaVersion") != 1:
		raise ValueError("CP2.2 R1 manifest schema/version mismatch")
	identity = _manifest_identity(manifest)
	if manifest.get("refinementIdentity") != identity:
		raise ValueError("CP2.2 R1 refinement identity does not match reconciled manifest content")
	if expected_identity is not None and identity != expected_identity:
		raise ValueError("CP2.2 R1 accepted-package identity mismatch")
	material = manifest.get("identityMaterial", {})
	if material.get("startingRevision") != R1_STARTING_REVISION or material.get("startingWorkingTree") != "clean":
		raise ValueError("CP2.2 R1 starting revision/working-tree provenance differs")
	if manifest.get("originalAnalysisIdentity") != ORIGINAL_ANALYSIS_IDENTITY or \
	   manifest.get("originalCP2_2AnalysisPackage", {}).get("preserved") is not True:
		raise ValueError("CP2.2 R1 does not bind the preserved historical analysis identity")
	inputs = material.get("acceptedInputs", {})
	if manifest.get("acceptedInputs") != inputs or \
	   inputs.get("originalExtractionIdentity") != cp2.ORIGINAL_IDENTITY or \
	   inputs.get("d11ExtractionIdentity") != cp2.D11_IDENTITY or \
	   inputs.get("cp2_1AnalysisIdentity") != CP2_1_ANALYSIS_IDENTITY or \
	   inputs.get("cp2_1R1Identity") != CP2_1_R1_IDENTITY or \
	   inputs.get("originalCP2_2ManifestSha256") in (None, ""):
		raise ValueError("CP2.2 R1 accepted-input dependency bindings differ")
	if manifest.get("cp2_1AnalysisIdentity") != CP2_1_ANALYSIS_IDENTITY or \
	   manifest.get("cp2_1R1Identity") != CP2_1_R1_IDENTITY:
		raise ValueError("CP2.2 R1 CP2.1 dependency identity differs")
	if material.get("frozenExpectationsRevision") != cp2.EXPECTATIONS_REVISION or \
	   manifest.get("expectations", {}).get("revision") != cp2.EXPECTATIONS_REVISION or \
	   manifest.get("refinedSelectionPolicy", {}).get("revision") != R1_EXPECTATIONS_REVISION:
		raise ValueError("CP2.2 R1 expectation or refined selection-policy binding differs")
	accepted = manifest.get("acceptedEvidenceVerification", {})
	if accepted.get("d01", {}).get("experimentCount") != 45 or accepted.get("d01", {}).get("datasetRows") != 2617590 or \
	   accepted.get("d11", {}).get("acceptedComplete") is not True or accepted.get("d11", {}).get("rowCount") != 99360:
		raise ValueError("CP2.2 R1 accepted-evidence verification inventory differs")
	if (accepted.get("d01", {}).get("verifiedExtractionIdentity"), accepted.get("d11", {}).get("agreementExtractionIdentity")) != (
		cp2.ORIGINAL_IDENTITY, cp2.D11_IDENTITY):
		raise ValueError("CP2.2 R1 accepted extraction identities differ")
	schema_path = CP2_RESEARCH_DIR / "refinement_r1_schema.v1.json"
	if manifest.get("r1Schema") != {"path": schema_path.name, "sha256": cp2.sha256_file(schema_path)[0],
		"bytes": schema_path.stat().st_size}:
		raise ValueError("CP2.2 R1 output schema digest mismatch")
	table_names, table_rows = set(), {}
	for item in manifest.get("tables", []):
		path = directory / item["path"]
		if not path.is_file():
			raise ValueError(f"CP2.2 R1 table is missing: {item['path']}")
		if cp2.sha256_file(path) != (item["sha256"], item["bytes"]):
			raise ValueError(f"CP2.2 R1 table digest mismatch: {item['path']}")
		with gzip.open(path, "rt", encoding="utf-8", newline="") as stream:
			rows = list(csv.DictReader(stream))
		if len(rows) != item.get("rowCount"):
			raise ValueError(f"CP2.2 R1 table row count mismatch: {item['path']}")
		content_digest, content_bytes = hashlib.sha256(), 0
		with gzip.open(path, "rb") as stream:
			for block in iter(lambda: stream.read(1024 * 1024), b""):
				content_digest.update(block)
				content_bytes += len(block)
		if (content_digest.hexdigest(), content_bytes) != (item.get("contentSha256"), item.get("contentBytes")):
			raise ValueError(f"CP2.2 R1 deterministic table content digest mismatch: {item['path']}")
		table_rows[item["path"]] = rows
		table_names.add(item["path"])
	if table_names != set(TABLE_NAMES):
		raise ValueError("CP2.2 R1 table inventory differs from its schema")
	transient_inventory = _validate_transient_inventory(table_rows["r1_transient_event_response.csv.gz"],
		table_rows["r1_transient_response_waveforms.csv.gz"])
	_validate_event_source_mappings(table_rows["r1_event_source_waveforms.csv.gz"])
	selection = manifest.get("selection", {})
	if selection.get("transientEventTransformationCellCount") != transient_inventory["cellCount"] or \
	   selection.get("transientDispositionCounts") != transient_inventory["dispositionCounts"]:
		raise ValueError("CP2.2 R1 transient disposition counts differ from the committed table inventory")
	for chart in manifest.get("charts", []):
		path = directory / chart["path"]
		if cp2.sha256_file(path) != (chart["sha256"], chart["bytes"]):
			raise ValueError(f"CP2.2 R1 chart digest mismatch: {chart['path']}")
		allowed_sources = table_names | {"acceptedInput:D05_training_window_comparisons.csv"}
		if not chart.get("sourceTables") or not set(chart["sourceTables"]).issubset(allowed_sources):
			raise ValueError(f"CP2.2 R1 chart source association is invalid: {chart['path']}")
	if len(manifest.get("charts", [])) != 5:
		raise ValueError("CP2.2 R1 chart inventory is incomplete")
	report = manifest.get("report", {})
	if cp2.sha256_file(directory / report.get("path", REPORT_FILENAME)) != (report.get("sha256"), report.get("bytes")):
		raise ValueError("CP2.2 R1 report digest mismatch")
	if report_copy is not None and cp2.sha256_file(report_copy) != (report.get("copySha256"), report.get("copyBytes")):
		raise ValueError("CP2.2 R1 report-copy digest mismatch")
	return {"refinementIdentity": manifest["refinementIdentity"], "tableCount": len(table_names),
		"chartCount": len(manifest["charts"]), "acceptedComplete": accepted["d11"]["acceptedComplete"],
		"transientCellCount": manifest.get("selection", {}).get("transientEventTransformationCellCount"),
		"identityVerification": "accepted-package" if expected_identity is not None else "internal-consistency"}


def main(argv: list[str] | None = None) -> int:
	parser = argparse.ArgumentParser(description=__doc__)
	subparsers = parser.add_subparsers(dest="command", required=True)
	build = subparsers.add_parser("build")
	for name in ("cp2-1-package", "cp2-1-r1-package", "cp2-2-package", "original-output", "d11-output",
		"artifact-root", "ledger", "source-fixtures", "output", "report-copy"):
		build.add_argument(f"--{name}", type=Path, required=True)
	verify = subparsers.add_parser("verify")
	verify.add_argument("--output", type=Path, required=True)
	verify.add_argument("--report-copy", type=Path)
	args = parser.parse_args(argv)
	try:
		if args.command == "verify":
			result = verify_r1_output(args.output, args.report_copy)
		else:
			result = _build_r1(args.cp2_1_package, args.cp2_1_r1_package, args.cp2_2_package,
				args.original_output, args.d11_output, args.artifact_root, args.ledger,
				args.source_fixtures, args.output, args.report_copy)
		print(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False))
		return 0
	except (OSError, ValueError, KeyError, TypeError, IndexError, json.JSONDecodeError,
		cp2.extraction.ExtractionError, RuntimeError) as error:
		print(f"CP2.2 R1 refinement failed: {error}", file=sys.stderr)
		return 1


if __name__ == "__main__":
	raise SystemExit(main())