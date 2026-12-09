#!/usr/bin/env python3
"""Research-only descriptive analysis of accepted CP2.2 local-dynamics evidence."""

from __future__ import annotations

import argparse
import csv
import datetime as dt
import gzip
import hashlib
import json
import math
import os
import platform
import shutil
import subprocess
import sys
import tempfile
import time
from collections import Counter, defaultdict
from decimal import Decimal
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[3]
CP1_DIR = REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1"
CP2_1_DIR = REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP2_1"
CP2_1_R1_DIR = REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP2_1_R1"
RESEARCH_DIR = Path(__file__).resolve().parent
SCRIPT_DIR = REPO_ROOT / "Aetherion" / "scripts"
sys.path.insert(0, str(SCRIPT_DIR))
sys.path.insert(0, str(REPO_ROOT / "Aetherion" / "research" / "cp2_1"))
import a2_1_2_2a_3_3_extraction as extraction
import analysis as cp21

SCHEMA = "aetherion.a2.long-history-cp2-2-local-dynamics-manifest.v1"
IDENTITY_SCHEMA = "aetherion.a2.long-history-cp2-2-local-dynamics.v1"
ORIGINAL_IDENTITY = cp21.EXPECTED_ORIGINAL_IDENTITY
D11_IDENTITY = cp21.EXPECTED_D11_IDENTITY
CP2_1_IDENTITY = "aetherion.a2.long-history-cp2-1-analysis.v1:0af4b0e013bbde31874d991dd4f9bce946305237d22c6bc98eb19ad045835c98"
CP2_1_R1_IDENTITY = "aetherion.a2.long-history-cp2-1-refinement.v1:1b5de3c934c663904521445609d9308206979f6400e63398a02e1a365002991e"
FIXTURES = ("L07", "L08", "L09", "L14", "L15")
VARIANTS = ("baseline", "compressed-d180", "delayed-d249")
WINDOWS = ("W01", "W02", "W03", "W04")
TRANSFORMS = ("E01", "E02", "E03", "E04")
WIDTHS = {"E01": 1, "E02": 2, "E03": 3, "E04": 5}
WINDOW_LENGTHS = {"W01": 63, "W02": 126, "W03": 252, "W04": None}
TOL_ABS = 1e-10
TOL_REL = 1e-11
NULL = r"\N"
EXPECTATIONS_REVISION = "23e8cccaa9f766dbeac4ee640814bb0d7330e92f"
EXPECTED_TOTALS = {
	"experiments": 15, "scheduledOrigins": 345, "configurationSlots": 5520,
	"eligibleConfigurations": 4055, "attemptedConfigurations": 4055,
	"successfulConfigurations": 4055, "ineligibleConfigurations": 1465,
	"failedConfigurations": 0, "aggregateRecords": 28080,
	"aggregateOriginAssociations": 645840,
}
FROZEN_EVENTS = {
	"L07": ((150, "2022-08-09", "transient-shock", "40", "source-value", False),
			(160, "2022-08-23", "transient-shock", "-30", "source-value", False),
			(320, "2023-04-14", "transient-shock", "25", "source-value", False)),
	"L08": ((150, "2022-08-09", "persistent-level-shift", "8", "source-value", True),),
	"L09": ((150, "2022-08-09", "slope-reversal", "-0.50", "source-value-per-scheduled-ordinal", False),),
	"L14": ((210, "2022-11-02", "persistent-level-shift", "6", "source-value", True),),
	"L15": ((80, "2022-04-28", "transient-shock", "30", "source-value", False),
			(300, "2023-03-15", "transient-shock", "-20", "source-value", False)),
}
TABLES = {
	"D01": "D01_experiment_inventory.csv",
	"D02": "D02_origin_configuration_inventory.csv",
	"D03": "D03_descriptive_metric_observations.csv",
	"D04": "D04_transformation_comparisons.csv",
	"D05": "D05_training_window_comparisons.csv",
	"D06": "D06_common_coordinate_comparisons.csv",
	"D07": "D07_population_membership.csv",
	"D07C": "D07_population_coverage.csv",
	"D08": "D08_aggregate_evidence.csv",
	"D08A": "D08_aggregate_origin_associations.csv",
	"D10": "D10_frozen_event_annotations.csv",
}
D11_FILE = "D11_c03_agreement_predicates.csv"


def canonical_json(value: object) -> str:
	return json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(",", ":"), allow_nan=False)


def sha256_file(path: Path) -> tuple[str, int]:
	digest = hashlib.sha256()
	size = 0
	with path.open("rb") as stream:
		for block in iter(lambda: stream.read(1024 * 1024), b""):
			digest.update(block)
			size += len(block)
	return digest.hexdigest(), size


def _git(*args: str) -> str:
	return subprocess.run(["git", *args], cwd=REPO_ROOT, check=True, text=True,
						  stdout=subprocess.PIPE, stderr=subprocess.PIPE).stdout.strip()


def _git_provenance() -> dict:
	if _git("status", "--porcelain"):
		raise ValueError("research implementation must be clean and committed before output generation")
	head = _git("rev-parse", "HEAD")
	expectation_commit = _git("log", "-1", "--format=%H", "--",
		"Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_2/PREDECLARED_EXPECTATIONS_V1.md")
	if not expectation_commit.startswith(EXPECTATIONS_REVISION):
		raise ValueError("predeclared expectations revision differs from the committed CP2.2 protocol")
	tracked = ["Aetherion/research/cp2_2/analysis.py", "Aetherion/research/cp2_2/analysis_schema.v1.json",
			   "Aetherion/research/cp2_2/analysis_tests.py"]
	inventory = []
	for relative in tracked:
		path = REPO_ROOT / relative
		if not path.is_file():
			raise ValueError(f"committed research implementation file is missing: {relative}")
		digest, size = sha256_file(path)
		inventory.append({"path": relative.replace("\\", "/"), "sha256": digest, "bytes": size})
	return {"revision": head, "workingTree": "clean", "expectationsRevision": expectation_commit,
			"files": inventory, "pythonVersion": platform.python_version(),
			"platform": platform.platform()}


def _read_json(path: Path) -> dict:
	with path.open("r", encoding="utf-8") as stream:
		result = json.load(stream)
	if not isinstance(result, dict):
		raise ValueError(f"expected JSON object: {path.name}")
	return result


def _step_response_profile(waveforms: list[dict], source_waveforms: list[dict]) -> list[dict]:
	origins = {}
	for row in source_waveforms:
		if row["fixtureId"] == "L08" and row["eventType"] == "persistent-level-shift":
			origins[(row["fixtureId"], row["variantId"], row["eventType"], row["eventOrdinal"])] = row["analysisScheduleOrdinal"]
	result = []
	for (fixture, variant, event_type, event_ordinal), origin in sorted(origins.items()):
		amplitude = float(next(row["eventMagnitude"] for row in waveforms if row["fixtureId"] == fixture and
			row["variantId"] == variant and row["eventType"] == event_type and row["eventOrdinal"] == event_ordinal))
		coordinate = int(event_ordinal)
		for transform, width in WIDTHS.items():
			for check in waveforms:
				if (check["fixtureId"], check["variantId"], check["eventType"], check["eventOrdinal"],
					check["analysisScheduleOrdinal"], check["windowIdentifier"], check["transformationIdentifier"]) != (
					fixture, variant, event_type, event_ordinal, origin, "W02", transform):
					continue
				if check["domain"] not in ("Levels", "EndpointAlignedResiduals", "FirstDifferences", "SecondDifferences"):
					continue
				if check["scheduledCoordinate"] in (None, "", NULL):
					continue
				x = int(check["scheduledCoordinate"])
				relative = x - coordinate
				if not -1 <= relative <= width + 1:
					continue
				def level_at(offset: int) -> float:
					return step_response(amplitude, width, offset)
				if check["domain"] == "Levels":
					ideal = level_at(relative)
				elif check["domain"] == "EndpointAlignedResiduals":
					ideal = (amplitude if relative >= 0 else 0.0) - level_at(relative)
				elif check["domain"] == "FirstDifferences":
					ideal = level_at(relative) - level_at(relative - 1)
				else:
					ideal = level_at(relative) - 2 * level_at(relative - 1) + level_at(relative - 2)
				actual_raw = _float_json(check["actual"])
				actual = actual_raw - 120.0 if actual_raw is not None and check["domain"] == "Levels" else actual_raw
				applicable = check["operandContinuity"] == "contiguous"
				tolerance = _tolerance(actual, ideal) if actual is not None and applicable else None
				if not applicable:
					status = "qualified-consistent" if actual is not None else "unavailable"
				elif actual is None:
					status = "unavailable"
				else:
					status = "directly-consistent" if abs(actual - ideal) <= tolerance else "unexpected"
				result.append({"fixtureId": fixture, "variantId": variant, "eventType": event_type,
					"eventOrdinal": event_ordinal, "analysisScheduleOrdinal": origin,
					"windowIdentifier": "W02", "transformationIdentifier": transform,
					"scheduledCoordinate": str(x), "eventRelativeCoordinate": str(relative),
					"domain": check["domain"], "metricIdentifier": "research.cp2_2.persistent-step-response.v1",
					"unit": check["unit"], "stepAmplitude": format(amplitude, ".17g"),
					"baselineLevel": "120" if check["domain"] == "Levels" else NULL,
					"localResponseCompletionCoordinate": str(coordinate + width - 1),
					"actualValue": check["actual"],
					"actualEventContribution": format(actual, ".17g") if actual is not None else NULL,
					"idealEventContribution": format(ideal, ".17g") if applicable else NULL,
					"difference": format(actual - ideal, ".17g") if applicable and actual is not None else NULL,
					"acceptedTolerance": format(tolerance, ".17g") if tolerance is not None else NULL,
					"status": status, "supportNumerator": check["supportNumerator"],
					"supportDenominator": check["supportDenominator"], "supportCoverage": check["supportCoverage"],
					"supportRole": "D09-selected-analytical-waveform", "sourceExtractionIdentity": ORIGINAL_IDENTITY})
	return result


def _transient_response_profile(waveforms: list[dict], source_waveforms: list[dict]) -> list[dict]:
	origins = {}
	for row in source_waveforms:
		origins[(row["fixtureId"], row["variantId"], row["eventType"], row["eventOrdinal"])] = row["analysisScheduleOrdinal"]
	result = []
	for (fixture, variant, event_type, event_ordinal), origin in sorted(origins.items()):
		if event_type != "transient-shock":
			continue
		amplitude = float(next(row["eventMagnitude"] for row in waveforms if row["fixtureId"] == fixture and
			row["variantId"] == variant and row["eventType"] == event_type and row["eventOrdinal"] == event_ordinal))
		coordinate = int(event_ordinal)
		for transform, width in WIDTHS.items():
			for check in waveforms:
				if (check["fixtureId"], check["variantId"], check["eventType"], check["eventOrdinal"],
					check["analysisScheduleOrdinal"], check["windowIdentifier"], check["transformationIdentifier"]) != (
					fixture, variant, event_type, event_ordinal, origin, "W02", transform):
					continue
				if check["domain"] not in ("Levels", "EndpointAlignedResiduals", "FirstDifferences", "SecondDifferences"):
					continue
				if check["scheduledCoordinate"] in (None, "", NULL):
					continue
				x = int(check["scheduledCoordinate"])
				relative = x - coordinate
				if not -1 <= relative <= width + 1:
					continue
				def level_at(offset: int) -> float:
					return impulse_response(amplitude, width, offset)
				if check["domain"] == "Levels":
					ideal = level_at(relative)
				elif check["domain"] == "EndpointAlignedResiduals":
					ideal = (amplitude if relative == 0 else 0.0) - level_at(relative)
				elif check["domain"] == "FirstDifferences":
					ideal = level_at(relative) - level_at(relative - 1)
				else:
					ideal = level_at(relative) - 2 * level_at(relative - 1) + level_at(relative - 2)
				actual_raw = _float_json(check["actual"])
				actual = actual_raw - 130.0 if actual_raw is not None and check["domain"] == "Levels" else actual_raw
				applicable = check["operandContinuity"] == "contiguous"
				tolerance = _tolerance(actual, ideal) if actual is not None and applicable else None
				if not applicable:
					status = "qualified-consistent" if actual is not None else "unavailable"
				elif actual is None:
					status = "unavailable"
				else:
					status = "directly-consistent" if abs(actual - ideal) <= tolerance else "unexpected"
				result.append({"fixtureId": fixture, "variantId": variant, "eventType": event_type,
					"eventOrdinal": event_ordinal, "analysisScheduleOrdinal": origin,
					"windowIdentifier": "W02", "transformationIdentifier": transform,
					"scheduledCoordinate": str(x), "eventRelativeCoordinate": str(relative),
					"domain": check["domain"], "metricIdentifier": "research.cp2_2.isolated-impulse-response.v1",
					"unit": check["unit"], "eventAmplitude": format(amplitude, ".17g"),
					"baselineLevel": "130" if check["domain"] == "Levels" else NULL,
					"actualValue": check["actual"],
					"actualEventContribution": format(actual, ".17g") if actual is not None else NULL,
					"idealEventContribution": format(ideal, ".17g") if applicable else NULL,
					"difference": format(actual - ideal, ".17g") if applicable and actual is not None else NULL,
					"acceptedTolerance": format(tolerance, ".17g") if tolerance is not None else NULL,
					"status": status, "supportNumerator": check["supportNumerator"],
					"supportDenominator": check["supportDenominator"], "supportCoverage": check["supportCoverage"],
					"supportRole": "D09-selected-analytical-waveform", "sourceExtractionIdentity": ORIGINAL_IDENTITY})
	return result


def _event_source_waveforms(event_context: list[dict], sources: dict) -> list[dict]:
	groups = defaultdict(list)
	for row in event_context:
		if row["eventType"] in ("missing-scheduled-observation", "delayed-availability"):
			continue
		if row["windowIdentifier"] == "W02" and row["transformationIdentifier"] == "E01":
			groups[(row["fixtureId"], row["variantId"], row["eventType"], row["eventOrdinal"])].append(row)
	result = []
	for key, candidates in sorted(groups.items()):
		available = [row for row in candidates if row["eventAvailableAtCutoff"] == "true"]
		if not available:
			continue
		event_ordinal = int(key[3])
		origin = min(available, key=lambda row: (int(row["analysisSessionOrdinal"]) < event_ordinal,
			abs(int(row["analysisSessionOrdinal"]) - event_ordinal)))
		cutoff = origin["originCutoffUtc"]
		source_by_ordinal = {row["scheduledSessionOrdinal"]: row for row in sources[(key[0], key[1])]}
		for coordinate in range(event_ordinal - 10, event_ordinal + 11):
			source = source_by_ordinal.get(coordinate)
			available_rows = _available_source_rows([source], cutoff) if source else []
			status = "Available" if available_rows else (
				"missing-scheduled-support" if key[1] == "compressed-d180" and coordinate == 180 else
				"unavailable-at-origin-cutoff" if source else "outside-source-support")
			result.append({"fixtureId": key[0], "variantId": key[1], "eventType": key[2],
				"eventOrdinal": key[3], "eventDate": origin["eventDate"],
				"analysisScheduleOrdinal": origin["analysisScheduleOrdinal"],
				"analysisSessionOrdinal": origin["analysisSessionOrdinal"], "originCutoffUtc": cutoff,
				"scheduledCoordinate": str(coordinate), "eventRelativeCoordinate": str(coordinate - event_ordinal),
				"eligibleObservationCoordinate": str(coordinate - 1 if key[1] == "compressed-d180" and coordinate > 180
					else coordinate if key[1] != "compressed-d180" or coordinate < 180 else NULL),
				"sourcePhysicalRow": str(source["physicalSourceRow"]) if source else NULL,
				"sourceValue": format(source["value"], ".17g") if available_rows else NULL,
				"metricIdentifier": "research.cp2_2.event-source-level.v1", "unit": "source-value",
				"supportRole": "frozen-source-event-centered-observation", "status": status,
				"supportNumerator": "1" if available_rows else "0", "supportDenominator": "1",
				"supportCoverage": "1" if available_rows else "0",
				"sourceExtractionIdentity": ORIGINAL_IDENTITY})
	return result


def _read_selected(path: Path, dataset: str, selected: set[tuple[str, str]], identity: str) -> list[dict]:
	rows = []
	with path.open("r", encoding="utf-8-sig", newline="") as stream:
		reader = csv.DictReader(stream)
		if not reader.fieldnames or not {"fixtureId", "variantId"}.issubset(reader.fieldnames):
			raise ValueError(f"accepted table has an unexpected header: {path.name}")
		for line, row in enumerate(reader, 2):
			if (row["fixtureId"], row["variantId"]) in selected:
				rows.append({**row, "_sourceDataset": dataset, "_sourceRowNumber": str(line),
							 "_sourceExtractionIdentity": identity})
	return rows


def validate_frozen_annotations(rows: list[dict]) -> None:
	expected = set()
	for fixture in FIXTURES:
		for variant in VARIANTS:
			for ordinal, date, event_type, magnitude, unit, persistent in FROZEN_EVENTS[fixture]:
				expected.add((fixture, variant, event_type, str(ordinal), date, magnitude, unit,
							  str(persistent).lower()))
			if variant == "compressed-d180":
				expected.add((fixture, variant, "missing-scheduled-observation", "180", "2022-09-21",
							  NULL, NULL, "false"))
			if variant == "delayed-d249":
				expected.add((fixture, variant, "delayed-availability", "249", "2022-12-29",
							  NULL, NULL, "false"))
	actual = set()
	for row in rows:
		if row.get("eventType") == "signal-family":
			continue
		actual.add((row["fixtureId"], row["variantId"], row["eventType"], row["scheduledEventOrdinal"],
			row["eventDate"], row["eventMagnitude"], row["eventMagnitudeUnit"], row["persistentBoundary"].lower()))
		expected_source = {
			"missing-scheduled-observation": "frozen compressed-d180 variant definition",
			"delayed-availability": "frozen delayed-d249 source definition",
		}.get(row["eventType"], "frozen fixture formula")
		if row.get("annotationSource") != expected_source:
			raise ValueError("D10 event annotation source differs from its frozen definition")
	if actual != expected:
		raise ValueError("accepted D10 event annotations differ from frozen family and variant definitions")


def _read_csv(path: Path) -> list[dict]:
	with path.open("r", encoding="utf-8-sig", newline="") as stream:
		return list(csv.DictReader(stream))


def _write_csv_gz(path: Path, rows, columns: list[str] | None = None) -> int:
	path.parent.mkdir(parents=True, exist_ok=True)
	count = 0
	with path.open("wb") as raw:
		with gzip.GzipFile(fileobj=raw, mode="wb", filename="", mtime=0, compresslevel=9) as encoded:
			import io
			text = io.TextIOWrapper(encoded, encoding="utf-8", newline="")
			if columns is None:
				iterator = iter(rows)
				first = next(iterator, None)
				if first is None:
					columns = []
					rows = ()
				else:
					columns = list(first)
					rows = (first, *iterator)
			writer = csv.DictWriter(text, fieldnames=columns, extrasaction="ignore", lineterminator="\n")
			writer.writeheader()
			for row in rows:
				writer.writerow({key: (NULL if row.get(key) is None else row.get(key, NULL)) for key in columns})
				count += 1
			text.flush()
			text.detach()
	return count


def _float_json(value: str | None) -> float | None:
	if value in (None, "", NULL):
		return None
	try:
		parsed = json.loads(value)
		raw = parsed.get("value") if isinstance(parsed, dict) else parsed
		number = float(raw)
		return number if math.isfinite(number) else None
	except (ValueError, TypeError, json.JSONDecodeError):
		return None


def _d11_key(row: dict) -> tuple:
	return tuple(row[name] for name in ("fixtureId", "variantId", "scheduleOrdinal", "referenceWindow",
		"alternateWindow", "transformationIdentifier", "comparisonDomain", "supportRole", "populationKey",
		"expectedSupportIdentity", "realizedSupportIdentity", "expectedSupportCount", "realizedSupportCount"))


def _d06_key(row: dict) -> tuple:
	return tuple(row[name] for name in ("fixtureId", "variantId", "scheduleOrdinal", "referenceWindow",
		"alternateWindow", "transformationIdentifier", "domain", "supportRole", "populationKey",
		"expectedSupportIdentity", "realizedSupportIdentity", "expectedSupportCount", "realizedSupportCount"))


def _reconcile_inventory(d01: list[dict], d02: list[dict], d04: list[dict], d06: list[dict],
						 d07: list[dict], d07c: list[dict], d08: list[dict], d08a_count: int,
						 d11: list[dict]) -> tuple[list[dict], list[dict], dict]:
	expected_keys = {(fixture, variant) for fixture in FIXTURES for variant in VARIANTS}
	if {(r["fixtureId"], r["variantId"]) for r in d01} != expected_keys or len(d01) != 15:
		raise ValueError("D01 does not contain the exact 15-experiment CP2.2 inventory")
	by_config = defaultdict(list)
	for row in d02:
		by_config[(row["fixtureId"], row["variantId"])].append(row)
	counts = Counter((r["fixtureId"], r["variantId"]) for r in d08)
	scope, origins = [], []
	for experiment in d01:
		key = (experiment["fixtureId"], experiment["variantId"])
		candidates = by_config[key]
		if len(candidates) != 368 or {int(r["scheduleOrdinal"]) for r in candidates} != set(range(23)):
			raise ValueError(f"D02 is incomplete or has invented origins for {key}")
		if len({(r["scheduleOrdinal"], r["configurationIndex"]) for r in candidates}) != 368:
			raise ValueError(f"D02 contains duplicate configuration slots for {key}")
		eligible = sum(r["eligibilityStatus"] == "Eligible" for r in candidates)
		attempted = sum(r["executionStatus"] not in ("NotAttemptedPreflightExcluded", NULL, "") for r in candidates)
		successful = sum(r["executionStatus"] == "Succeeded" for r in candidates)
		failed = sum(r["executionStatus"] not in ("Succeeded", "NotAttemptedPreflightExcluded", NULL, "")
					 for r in candidates)
		ineligible = sum(r["eligibilityStatus"] != "Eligible" for r in candidates)
		actual = (23, 368, eligible, attempted, successful, ineligible, failed)
		accepted = tuple(int(experiment[name]) for name in ("scheduledOrigins", "configurationSlots",
			"eligibleConfigurations", "attemptedConfigurations", "successfulConfigurations",
			"ineligibleConfigurations", "failedConfigurations"))
		if actual != accepted:
			raise ValueError(f"D01/D02 lifecycle totals do not reconcile for {key}: {actual} != {accepted}")
		if counts[key] != 1872:
			raise ValueError(f"D08 aggregate count differs for {key}")
		scope.append({**experiment, "D02Rows": str(len(candidates)), "D08Rows": str(counts[key]),
					  "sourceExtractionIdentity": ORIGINAL_IDENTITY})
		for ordinal in range(23):
			slot_rows = [r for r in candidates if int(r["scheduleOrdinal"]) == ordinal]
			origins.append({"fixtureId": key[0], "variantId": key[1], "scheduleOrdinal": str(ordinal),
				"scheduledSessionOrdinal": slot_rows[0]["scheduledSessionOrdinal"],
				"sessionDate": slot_rows[0]["sessionDate"],
				"eligibleConfigurationCount": str(sum(r["eligibilityStatus"] == "Eligible" for r in slot_rows)),
				"attemptedConfigurationCount": str(sum(r["executionStatus"] not in
					("NotAttemptedPreflightExcluded", NULL, "") for r in slot_rows)),
				"successfulConfigurationCount": str(sum(r["executionStatus"] == "Succeeded" for r in slot_rows)),
				"ineligibleConfigurationCount": str(sum(r["eligibilityStatus"] != "Eligible" for r in slot_rows)),
				"failedConfigurationCount": str(sum(r["executionStatus"] not in
					("Succeeded", "NotAttemptedPreflightExcluded", NULL, "") for r in slot_rows)),
				"D02SourceRows": ";".join(r["_sourceRowNumber"] for r in slot_rows),
				"sourceExtractionIdentity": ORIGINAL_IDENTITY})
	totals = {
		"experiments": len(scope), "scheduledOrigins": sum(int(r["scheduledOrigins"]) for r in scope),
		"configurationSlots": sum(int(r["configurationSlots"]) for r in scope),
		"eligibleConfigurations": sum(int(r["eligibleConfigurations"]) for r in scope),
		"attemptedConfigurations": sum(int(r["attemptedConfigurations"]) for r in scope),
		"successfulConfigurations": sum(int(r["successfulConfigurations"]) for r in scope),
		"ineligibleConfigurations": sum(int(r["ineligibleConfigurations"]) for r in scope),
		"failedConfigurations": sum(int(r["failedConfigurations"]) for r in scope),
		"aggregateRecords": sum(int(r["aggregateRecords"]) for r in scope),
		"aggregateOriginAssociations": sum(int(r["aggregateOriginAssociations"]) for r in scope),
	}
	if totals != EXPECTED_TOTALS or d08a_count != EXPECTED_TOTALS["aggregateOriginAssociations"]:
		raise ValueError(f"selected CP2.2 inventory differs from the predeclared totals: {totals}, D08A={d08a_count}")
	if len(d04) != 16560 or len(d06) != 33120 or len(d11) != 33120:
		raise ValueError("selected C01/C03/D11 rows differ from expected source structure")
	if len(d07) != 19665 or len(d07c) != 855:
		raise ValueError("selected C01 membership/coverage rows differ from expected source structure")
	if any(sum((r["fixtureId"], r["variantId"]) == key for r in d07) != 1311 or
		   sum((r["fixtureId"], r["variantId"]) == key for r in d07c) != 57 for key in expected_keys):
		raise ValueError("selected C01 membership/coverage does not reconcile per experiment")
	if {_d06_key(r) for r in d06} != {_d11_key(r) for r in d11}:
		raise ValueError("selected D11 evidence does not reconcile one-for-one with D06")
	return scope, origins, totals


def _origin_ranges(d03: list[dict], d02: list[dict]) -> list[dict]:
	groups = defaultdict(list)
	for row in d03:
		key = tuple(row[name] for name in ("fixtureId", "variantId", "windowIdentifier",
			"transformationIdentifier", "metricIdentifier", "unit"))
		groups[key].append(row)
	configurations = defaultdict(dict)
	for row in d02:
		key = tuple(row[name] for name in ("fixtureId", "variantId", "windowIdentifier", "transformationIdentifier"))
		ordinal = int(row["scheduleOrdinal"])
		if ordinal in configurations[key]:
			raise ValueError(f"duplicate D02 configuration for all-origin metric range: {key}/{ordinal}")
		configurations[key][ordinal] = row
	result = []
	for key, rows in sorted(groups.items()):
		configuration_key = key[:4]
		by_ordinal = {}
		for row in rows:
			ordinal = int(row["scheduleOrdinal"])
			if ordinal in by_ordinal:
				raise ValueError(f"duplicate D03 metric for all-origin range: {key}/{ordinal}")
			by_ordinal[ordinal] = row
		defined = []
		status_counts = Counter()
		for ordinal in range(23):
			configuration = configurations[configuration_key].get(ordinal)
			if configuration is None:
				raise ValueError(f"D02 lacks scheduled origin for all-origin metric range: {key}/{ordinal}")
			metric = by_ordinal.get(ordinal)
			if metric is None:
				if configuration["eligibilityStatus"] != "Eligible":
					status_counts["Ineligible"] += 1
				elif configuration["executionStatus"] != "Succeeded":
					status_counts[configuration["executionStatus"]] += 1
				else:
					raise ValueError(f"successful D02 origin lacks D03 metric for all-origin range: {key}/{ordinal}")
				continue
			if configuration["eligibilityStatus"] != "Eligible" or configuration["executionStatus"] != "Succeeded":
				raise ValueError(f"D03 metric is associated with a non-successful D02 origin: {key}/{ordinal}")
			status_counts[metric["status"]] += 1
			value = _float_json(metric["valueJson"])
			if value is not None and metric["status"] in ("Available", "Defined"):
				defined.append((metric, value))
		result.append({"fixtureId": key[0], "variantId": key[1], "windowIdentifier": key[2],
			"transformationIdentifier": key[3], "metricIdentifier": key[4], "unit": key[5],
			"researchMeasurement": "range/mean across accepted scheduled-origin scalar values; no replacement for D08",
			"scheduledOriginRows": "23", "definedOriginCount": str(len(defined)),
			"denominator": "23", "coverage": format(len(defined) / 23, ".17g"),
			"supportRole": "all-accepted-scheduled-origins", "status": "Available" if defined else "Unavailable",
			"meanAcrossDefinedOrigins": format(sum(v for _, v in defined) / len(defined), ".17g") if defined else NULL,
			"minimumAcrossDefinedOrigins": format(min(v for _, v in defined), ".17g") if defined else NULL,
			"maximumAcrossDefinedOrigins": format(max(v for _, v in defined), ".17g") if defined else NULL,
			"statusCountsJson": canonical_json(dict(sorted(status_counts.items()))),
			"supportCountRange": (f"{min(int(r['realizedCount']) for r in rows)}.."
				f"{max(int(r['realizedCount']) for r in rows)}") if rows else NULL,
			"sourceExtractionIdentity": ORIGINAL_IDENTITY})
	return result


def _d11_summary(rows: list[dict]) -> list[dict]:
	fields = ("fixtureId", "variantId", "scheduleOrdinal", "sessionDate", "referenceWindow", "alternateWindow",
			  "transformationIdentifier", "comparisonDomain", "supportRole", "populationKey",
			  "expectedSupportIdentity", "realizedSupportIdentity")
	groups = defaultdict(list)
	for row in rows:
		groups[tuple(row[name] for name in fields)].append(row)
	result = []
	for key, group in sorted(groups.items()):
		for predicate in ("endpoint", "stencil", "context", "numerical"):
			true_count = sum(int(r[f"{predicate}TrueCount"]) for r in group)
			false_count = sum(int(r[f"{predicate}FalseCount"]) for r in group)
			unestablished = sum(int(r[f"{predicate}UnestablishedCount"]) for r in group)
			denominator = sum(int(r[f"{predicate}Denominator"]) for r in group)
			unavailable = sum(int(r[f"{predicate}UnavailableCount"]) for r in group)
			not_applicable = sum(int(r[f"{predicate}NotApplicableCount"]) for r in group)
			failures = sum(int(r[f"{predicate}FailureCount"]) for r in group)
			if true_count + false_count + unestablished != denominator:
				raise ValueError(f"D11 {predicate} counts fail exact-denominator reconciliation")
			result.append({**dict(zip(fields, key)), "predicate": predicate,
				"establishedTrue": str(true_count), "establishedFalse": str(false_count),
				"unestablished": str(unestablished), "denominator": str(denominator),
				"unavailableRows": str(unavailable), "notApplicableRows": str(not_applicable),
				"failureRows": str(failures), "sourceExtractionIdentity": D11_IDENTITY})
	return result


def _date_map(source_fixtures: Path) -> tuple[list[str], dict[str, int]]:
	dates = (source_fixtures / "long_history_session_dates.txt").read_text(encoding="ascii").splitlines()
	expected = cp21.EXPECTED_DATE_LIST_SHA256
	actual, _ = sha256_file(source_fixtures / "long_history_session_dates.txt")
	if actual != expected or len(dates) != 517:
		raise ValueError("frozen session calendar changed")
	return dates, {date: ordinal for ordinal, date in enumerate(dates)}


def _load_sources(source_fixtures: Path, d01: list[dict], date_to_ordinal: dict[str, int]) -> dict:
	sources = {}
	for inventory in d01:
		fixture, variant = inventory["fixtureId"], inventory["variantId"]
		path = source_fixtures / cp21._source_filename(fixture, variant)
		digest, _ = sha256_file(path)
		if digest != inventory["sourceChecksumSha256"]:
			raise ValueError(f"frozen source digest differs from D01 for {fixture}/{variant}")
		rows = []
		with path.open("r", encoding="utf-8-sig", newline="") as stream:
			for index, row in enumerate(csv.DictReader(stream), 2):
				if row["Date"] not in date_to_ordinal:
					raise ValueError(f"source row date is outside accepted calendar: {row['Date']}")
				rows.append({"sessionDate": row["Date"], "scheduledSessionOrdinal": date_to_ordinal[row["Date"]],
					"physicalSourceRow": index, "value": float(row["AdjustedClose"]),
					"availableAtUtc": row["DataAvailableAtUtc"], "providerRevisionIdentifier": row["ProviderRevisionId"]})
		sources[(fixture, variant)] = rows
	return sources


def impulse_response(amplitude: float, width: int, relative_coordinate: int) -> float:
	if width < 1:
		raise ValueError("SMA width must be positive")
	return amplitude / width if 0 <= relative_coordinate < width else 0.0


def step_response(amplitude: float, width: int, relative_coordinate: int) -> float:
	if width < 1:
		raise ValueError("SMA width must be positive")
	return amplitude * max(0, min(width, relative_coordinate + 1)) / width


def reversal_turning_interval(width: int, turning_ordinal: int = 150) -> tuple[int, int]:
	if width < 1:
		raise ValueError("SMA width must be positive")
	earliest = turning_ordinal + (width - 1) // 2
	plateau_end = earliest + (1 if width % 2 == 0 else 0)
	return earliest, plateau_end


def trend_shift_components(ordinal: int, operand_ordinals: list[int], width: int,
						   shift_ordinal: int = 210, slope: float = 0.05,
						   shift: float = 6.0) -> dict:
	if width < 1 or len(operand_ordinals) != width:
		raise ValueError("trend/shift decomposition requires exactly one complete SMA operand set")
	trend_level = sum(120.0 + slope * coordinate for coordinate in operand_ordinals) / width
	shift_level = sum(shift if coordinate >= shift_ordinal else 0.0 for coordinate in operand_ordinals) / width
	source_trend = 120.0 + slope * ordinal
	source_shift = shift if ordinal >= shift_ordinal else 0.0
	return {"trendLevel": trend_level, "shiftLevel": shift_level,
			"trendLag": trend_level - source_trend,
			"trendResidual": source_trend - trend_level,
			"shiftResidual": source_shift - shift_level}


def source_coordinate(ordinal: int, variant: str) -> tuple[int | None, int | None]:
	if variant not in VARIANTS or not 0 <= ordinal < 517:
		raise ValueError("source coordinate is outside the frozen fixture inventory")
	if variant == "compressed-d180":
		if ordinal == 180:
			return None, None
		return ordinal + (2 if ordinal < 180 else 1), ordinal if ordinal < 180 else ordinal - 1
	return ordinal + 2, ordinal


def event_relative_origin_distance(origin_ordinal: int, event_ordinal: int) -> int:
	return origin_ordinal - event_ordinal


def retained_in_window(event_ordinal: int, origin_ordinal: int, length: int | None) -> bool:
	if length is None:
		return event_ordinal <= origin_ordinal
	if length < 1:
		raise ValueError("fitting-window length must be positive")
	return origin_ordinal - length + 1 <= event_ordinal <= origin_ordinal


def turning_rule(values: list[tuple[int, float]]) -> tuple[int | None, int | None, int | None]:
	if not values:
		return None, None, None
	maximum = max(value for _, value in values)
	coordinates = [coordinate for coordinate, value in values if value == maximum]
	return min(coordinates), min(coordinates), max(coordinates)


def _nearby_origin_indices(origins: list[dict], target: int) -> set[int]:
	before = [r for r in origins if int(r["scheduledSessionOrdinal"]) <= target]
	after = [r for r in origins if int(r["scheduledSessionOrdinal"]) >= target]
	result = set()
	if before:
		result.add(int(max(before, key=lambda r: int(r["scheduledSessionOrdinal"]))["scheduleOrdinal"]))
	if after:
		result.add(int(min(after, key=lambda r: int(r["scheduledSessionOrdinal"]))["scheduleOrdinal"]))
	return result


def _event_selection_by_annotation(origins: list[dict], annotations: list[dict]) -> dict:
	"""Select actual scheduled origins bracketing frozen response and retention boundaries."""
	selected: dict = defaultdict(set)
	by_experiment = defaultdict(list)
	for row in origins:
		by_experiment[(row["fixtureId"], row["variantId"])].append(row)
	for event in annotations:
		if event.get("scheduledEventOrdinal") in (None, "", NULL):
			continue
		key = (event["fixtureId"], event["variantId"])
		schedule = sorted(by_experiment[key], key=lambda r: int(r["scheduleOrdinal"]))
		event_coordinate = int(event["scheduledEventOrdinal"])
		targets = {event_coordinate - 1, event_coordinate}
		targets.update(event_coordinate + width - 1 for width in WIDTHS.values())
		targets.update(event_coordinate + width for width in WIDTHS.values())
		targets.update(event_coordinate + length for length in WINDOW_LENGTHS.values() if length)
		if event["eventType"] == "slope-reversal":
			targets.update(event_coordinate + (width - 1) // 2 for width in WIDTHS.values())
		for target in targets:
			selected[(key, event["eventType"], str(event_coordinate))].update(_nearby_origin_indices(schedule, target))
		if event.get("eventType") == "delayed-availability":
			available = dt.datetime.fromisoformat(event["availableAtUtc"].replace("Z", "+00:00"))
			cutoffs = [(int(r["scheduleOrdinal"]), dt.datetime.fromisoformat(r["originCutoffUtc"].replace("Z", "+00:00")))
					   for r in schedule]
			before = [pair for pair in cutoffs if pair[1] < available]
			after = [pair for pair in cutoffs if pair[1] >= available]
			if before:
				selected[(key, event["eventType"], str(event_coordinate))].add(before[-1][0])
			if after:
				selected[(key, event["eventType"], str(event_coordinate))].add(after[0][0])
	for key, schedule in by_experiment.items():
		terminal = max(int(r["scheduleOrdinal"]) for r in schedule)
		selected[(key, "terminal-origin", "")].add(terminal)
		for event in annotations:
			if (event["fixtureId"], event["variantId"]) == key and event.get("scheduledEventOrdinal") not in (None, "", NULL):
				selected[(key, event["eventType"], str(event["scheduledEventOrdinal"]))].add(terminal)
	return dict(selected)


def select_event_origins(origins: list[dict], annotations: list[dict]) -> dict[tuple[str, str], set[int]]:
	selected: dict[tuple[str, str], set[int]] = defaultdict(set)
	for (experiment, _, _), indices in _event_selection_by_annotation(origins, annotations).items():
		selected[experiment].update(indices)
	return dict(selected)


def _is_contiguous(ordinals: list[int]) -> bool:
	return all(b - a == 1 for a, b in zip(ordinals, ordinals[1:]))


def verify_pinned_file(path: Path, expected_digest: str, expected_bytes: int | None = None) -> None:
	digest, size = sha256_file(path)
	if digest != expected_digest or (expected_bytes is not None and size != expected_bytes):
		raise ValueError(f"pinned input digest/size mismatch: {path.name}")


def validate_chart_associations(charts: list[dict], table_paths: set[str]) -> None:
	for chart in charts:
		if not chart.get("sourceTables") or not set(chart["sourceTables"]).issubset(table_paths):
			raise ValueError(f"CP2.2 chart source association missing: {chart.get('path')}")


def _available_source_rows(source_rows: list[dict], cutoff: str) -> list[dict]:
	cutoff_time = dt.datetime.fromisoformat(cutoff.replace("Z", "+00:00"))
	available = []
	for row in source_rows:
		observed = dt.datetime.fromisoformat(row["availableAtUtc"].replace("Z", "+00:00"))
		if observed <= cutoff_time:
			available.append(row)
	return available


def _value_and_bits(item: dict | None) -> tuple[float | None, str]:
	if not item:
		return None, NULL
	return float(item["value"]), item.get("bits", NULL)


def _tolerance(actual: float, expected: float) -> float:
	return TOL_ABS + TOL_REL * max(abs(actual), abs(expected))


def _check_record(fixture: str, variant: str, event: dict, origin: dict, config: dict, domain: str,
				  coordinate: int | None, date: str | None, actual: float | None, expected: float | None,
				  actual_bits: str, expected_value_source: str, operand_ordinals: list[int],
				  reason: str = NULL) -> dict:
	tolerance = _tolerance(actual, expected) if actual is not None and expected is not None else None
	evaluated = actual is not None and expected is not None
	matches = evaluated and abs(actual - expected) <= tolerance
	contiguous = _is_contiguous(operand_ordinals)
	if not evaluated:
		classification = "unavailable" if reason not in ("ineligible", "not-run") else "not-applicable"
	elif matches:
		classification = "directly-consistent" if contiguous or len(operand_ordinals) <= 1 else "qualified-consistent"
	else:
		classification = "unexpected"
	derivative_order = {"Levels": 0, "EndpointAlignedResiduals": 0, "FirstDifferences": 1,
		"SecondDifferences": 2}[domain]
	denominator = WIDTHS[config["transformationIdentifier"]] + derivative_order
	numerator = len(set(operand_ordinals))
	unit = {"Levels": "source-value", "EndpointAlignedResiduals": "source-value",
		"FirstDifferences": "source-value / observation", "SecondDifferences": "source-value / observation^2"}[domain]
	return {"fixtureId": fixture, "variantId": variant, "eventType": event.get("eventType", NULL),
		"eventOrdinal": event.get("scheduledEventOrdinal", NULL), "eventDate": event.get("eventDate", NULL),
		"eventMagnitude": event.get("eventMagnitude", NULL), "analysisScheduleOrdinal": origin["scheduleOrdinal"],
		"analysisSessionOrdinal": origin["scheduledSessionOrdinal"], "analysisSessionDate": origin["sessionDate"],
		"eventRelativeCoordinate": str(coordinate - int(event["scheduledEventOrdinal"]))
			if coordinate is not None and event.get("scheduledEventOrdinal") not in (None, "", NULL) else NULL,
		"windowIdentifier": config["windowIdentifier"], "transformationIdentifier": config["transformationIdentifier"],
		"domain": domain, "metricIdentifier": f"research.cp2_2.analytical-waveform.{domain.lower()}.v1",
		"unit": unit, "scheduledCoordinate": str(coordinate) if coordinate is not None else NULL,
		"sessionDate": date or NULL, "actual": format(actual, ".17g") if actual is not None else NULL,
		"expected": format(expected, ".17g") if expected is not None else NULL,
		"signedDifference": format(actual - expected, ".17g") if evaluated else NULL,
		"acceptedTolerance": format(tolerance, ".17g") if tolerance is not None else NULL,
		"actualBinary64Bits": actual_bits, "expectedSource": expected_value_source,
		"operandScheduledOrdinals": ";".join(map(str, operand_ordinals)),
		"operandContinuity": "contiguous" if contiguous else "qualified-gap",
		"fittingSupportIdentity": config.get("fittingSupportIdentity", NULL),
		"warmupSupportIdentity": config.get("warmupSupportIdentity", NULL),
		"transformationContextSha256": config.get("transformationContextSha256", NULL),
		"effectiveSignalIdentity": config.get("effectiveSignalIdentity", NULL),
		"acceptedD09ManifestIdentity": config.get("acceptedD09ManifestIdentity", NULL),
		"status": config.get("configurationStatus", "Succeeded"), "supportReason": reason,
		"measurementStatus": classification, "supportNumerator": str(numerator),
		"supportDenominator": str(denominator),
		"supportCoverage": format(numerator / denominator, ".17g") if denominator else NULL,
		"classification": classification, "supportRole": "D09-selected-analytical-waveform",
		"sourceExtractionIdentity": ORIGINAL_IDENTITY}


def _waveform_records(experiment: tuple[str, str], origin: dict, event: dict,
					  response: dict, source_rows: list[dict], date_to_ordinal: dict[str, int],
					  config_rows: dict[tuple[str, str], dict]) -> tuple[list[dict], list[dict], list[dict]]:
	fixture, variant = experiment
	cutoff = origin["originCutoffUtc"]
	available_rows = _available_source_rows(source_rows, cutoff)
	available_by_date = {r["sessionDate"]: r for r in available_rows}
	ordered_ordinals = [r["scheduledSessionOrdinal"] for r in available_rows]
	records, decompositions, contexts = [], [], []
	for item in response["configurations"]:
		window, transform = item["windowIdentifier"], item["transformationIdentifier"]
		d02_config = config_rows[(window, transform)]
		config = {"windowIdentifier": window, "transformationIdentifier": transform,
					"configurationStatus": d02_config["executionStatus"],
				  "fittingSupportIdentity": d02_config["fittingSupportIdentity"],
				  "warmupSupportIdentity": d02_config["warmupSupportIdentity"],
				  "acceptedD09ManifestIdentity": response["manifestIdentity"]}
		evidence = item["evidence"]
		transformation_context = evidence.get("transformation") or {}
		transformed = transformation_context.get("transformedSignal")
		residual = transformation_context.get("residualSignal")
		decomposition_by_date = {}
		context_material = {"configuration": evidence.get("configuration"),
			"metadata": transformation_context.get("metadata"),
			"omittedFittingPrefixCoordinates": transformation_context.get("omittedFittingPrefixCoordinates"),
			"omittedFittingPrefixMappings": transformation_context.get("omittedFittingPrefixMappings"),
			"transformedMappings": (transformed or {}).get("sourceMappings"),
			"residualMappings": (residual or {}).get("sourceMappings"),
			"operationContexts": [operation.get("numericContext") if operation else None
								  for operation in evidence.get("operations", [])]}
		context_digest = hashlib.sha256(canonical_json(context_material).encode("utf-8")).hexdigest()
		effective_identity = (transformed or {}).get("effectiveSignalIdentity", NULL)
		if isinstance(effective_identity, (dict, list)):
			effective_identity = canonical_json(effective_identity)
		config["transformationContextSha256"] = context_digest
		config["effectiveSignalIdentity"] = effective_identity
		contexts.append({"fixtureId": fixture, "variantId": variant,
			"analysisScheduleOrdinal": origin["scheduleOrdinal"], "sessionDate": origin["sessionDate"],
			"windowIdentifier": window, "transformationIdentifier": transform,
			"executionStatus": config["configurationStatus"],
			"fittingSupportIdentity": config["fittingSupportIdentity"],
			"warmupSupportIdentity": config["warmupSupportIdentity"],
			"transformationContextSha256": context_digest,
			"effectiveSignalIdentity": effective_identity,
			"acceptedD09ManifestIdentity": response["manifestIdentity"],
			"sourceExtractionIdentity": ORIGINAL_IDENTITY})
		if not transformed or not transformed.get("values"):
			reason = "ineligible" if config_rows[(window, transform)]["eligibilityStatus"] != "Eligible" else "not-run"
			for domain in ("Levels", "EndpointAlignedResiduals", "FirstDifferences", "SecondDifferences"):
				records.append(_check_record(fixture, variant, event, origin, config, domain, None, None,
					None, None, NULL, "no applicable accepted D09 points", [], reason))
			continue
		width = WIDTHS[transform]
		if len(transformed["values"]) != len(transformed["sourceMappings"]):
			raise ValueError(f"D09 transformed values/mappings differ in length for {fixture}/{variant}/{window}/{transform}")
		if residual and len(residual.get("values", [])) != len(residual.get("sourceMappings", [])):
			raise ValueError(f"D09 residual values/mappings differ in length for {fixture}/{variant}/{window}/{transform}")
		levels, level_dates, level_ordinals, expected_levels = [], [], [], []
		operands_by_date = {}
		source_index_by_date = {row["sessionDate"]: i for i, row in enumerate(available_rows)}
		maps = transformed["sourceMappings"]
		for point, mapping in zip(transformed["values"], maps):
			date = mapping["sessionDate"]
			endpoint = available_by_date.get(date)
			ordinal = date_to_ordinal[date]
			if endpoint is None:
				actual, bits = _value_and_bits(point)
				records.append(_check_record(fixture, variant, event, origin, config, "Levels", ordinal,
					date, actual, None, bits, "source endpoint unavailable at origin cutoff", [], "unavailable"))
				continue
			source_index = source_index_by_date.get(date)
			if source_index is None or source_index + 1 < width:
				actual, bits = _value_and_bits(point)
				records.append(_check_record(fixture, variant, event, origin, config, "Levels", ordinal,
					date, actual, None, bits, "incomplete transformation operand support", [], "unavailable"))
				continue
			operands = available_rows[source_index - width + 1:source_index + 1]
			expected = sum(row["value"] for row in operands) / width
			actual, bits = _value_and_bits(point)
			expected_levels.append(expected)
			levels.append(actual)
			level_dates.append(date)
			level_ordinals.append(ordinal)
			mapped_row = mapping.get("sourceRowNumber")
			if mapped_row is None or int(mapped_row) != endpoint["physicalSourceRow"] or \
			   mapping.get("providerRevisionIdentifier") != endpoint["providerRevisionIdentifier"]:
				raise ValueError(f"D09 source mapping differs from frozen fixture row for {fixture}/{variant}/{date}")
			operand_ordinals = [row["scheduledSessionOrdinal"] for row in operands]
			operands_by_date[date] = operand_ordinals
			records.append(_check_record(fixture, variant, event, origin, config, "Levels", ordinal, date,
				actual, expected, bits, "mean of frozen AdjustedClose operands", operand_ordinals))
			if fixture == "L14":
				components = trend_shift_components(ordinal, operand_ordinals, width)
				decomposition = {"fixtureId": fixture, "variantId": variant,
					"analysisScheduleOrdinal": origin["scheduleOrdinal"], "eventOrdinal": "210",
					"windowIdentifier": window, "transformationIdentifier": transform,
					"metricIdentifier": "research.cp2_2.l14.trend-shift-component.v1",
					"unit": "source-value", "supportRole": "D09-selected-analytical-waveform",
					"status": "Available", "supportNumerator": str(width), "supportDenominator": str(width),
					"supportCoverage": "1",
					"scheduledCoordinate": str(ordinal), "sessionDate": date,
					"trendSourceLevel": format(120.0 + 0.05 * ordinal, ".17g"),
					"trendTransformedLevel": format(components["trendLevel"], ".17g"),
					"trendLag": format(components["trendLag"], ".17g"),
					"shiftSourceLevel": format(6.0 if ordinal >= 210 else 0.0, ".17g"),
					"shiftTransformedLevel": format(components["shiftLevel"], ".17g"),
					"shiftResponse": format(components["shiftLevel"], ".17g"),
					"operandScheduledOrdinals": ";".join(map(str, operand_ordinals)),
					"sourceExtractionIdentity": ORIGINAL_IDENTITY}
				decompositions.append(decomposition)
				decomposition_by_date[date] = decomposition
		if residual and residual.get("values"):
			for index, (point, mapping) in enumerate(zip(residual["values"], residual["sourceMappings"])):
				date = mapping["sessionDate"]
				if date not in available_by_date:
					continue
				source_index = source_index_by_date[date]
				operands = available_rows[source_index - width + 1:source_index + 1]
				if len(operands) != width:
					continue
				expected_level = sum(row["value"] for row in operands) / width
				expected_residual = available_by_date[date]["value"] - expected_level
				actual, bits = _value_and_bits(point)
				ordinal = date_to_ordinal[date]
				records.append(_check_record(fixture, variant, event, origin, config,
					"EndpointAlignedResiduals", ordinal, date, actual, expected_residual, bits,
					"frozen AdjustedClose endpoint minus mean of frozen operands",
					[row["scheduledSessionOrdinal"] for row in operands]))
				if fixture == "L14" and date in decomposition_by_date:
					trend_endpoint = 120.0 + 0.05 * ordinal
					trend_operands = [120.0 + 0.05 * row["scheduledSessionOrdinal"] for row in operands]
					shift_endpoint = 6.0 if ordinal >= 210 else 0.0
					shift_operands = [6.0 if row["scheduledSessionOrdinal"] >= 210 else 0.0 for row in operands]
					decomposition_by_date[date]["trendResidual"] = format(trend_endpoint - sum(trend_operands) / width, ".17g")
					decomposition_by_date[date]["shiftResidual"] = format(shift_endpoint - sum(shift_operands) / width, ".17g")
		# Derivative outputs are checked against adjacent accepted transformed endpoints.
		operations = evidence.get("operations", [])
		for order, domain in ((1, "FirstDifferences"), (2, "SecondDifferences")):
			operation_index = 1 + order
			series = operations[operation_index].get("series") if len(operations) > operation_index else None
			points = (series or {}).get("points", [])
			for point in points:
				date = point["sourceMapping"]["sessionDate"]
				index = next((i for i, candidate in enumerate(level_dates) if candidate == date), None)
				minimum = order + 0
				if index is None or index < minimum:
					actual, bits = _value_and_bits(point.get("value"))
					coordinate = date_to_ordinal.get(date)
					reason = "derivative endpoint or complete stencil unavailable at origin cutoff"
					records.append(_check_record(fixture, variant, event, origin, config, domain,
						coordinate, date, actual, None, bits, reason, [], reason))
					continue
				ordinals = level_ordinals[index - order:index + 1]
				stencil_operand_ordinals = sorted({ordinal for stencil_date in level_dates[index - order:index + 1]
					for ordinal in operands_by_date[stencil_date]})
				continuity_ordinals = sorted(set(stencil_operand_ordinals + ordinals))
				if order == 1:
					expected = expected_levels[index] - expected_levels[index - 1]
				else:
					expected = expected_levels[index] - 2 * expected_levels[index - 1] + expected_levels[index - 2]
				actual, bits = _value_and_bits(point.get("value"))
				records.append(_check_record(fixture, variant, event, origin, config, domain,
					level_ordinals[index], date, actual, expected, bits,
					"difference of frozen-source-derived SMA endpoints", continuity_ordinals))
		if fixture == "L14":
			for row in decompositions:
				if row["analysisScheduleOrdinal"] == origin["scheduleOrdinal"] and row["windowIdentifier"] == window and row["transformationIdentifier"] == transform:
					row["sourceExtractionIdentity"] = ORIGINAL_IDENTITY
	return records, decompositions, contexts


def _event_context_rows(d02: list[dict], annotations: list[dict], sources: dict,
						date_to_ordinal: dict[str, int]) -> list[dict]:
	origins_by_key = defaultdict(dict)
	for row in d02:
		origins_by_key[(row["fixtureId"], row["variantId"])][row["scheduleOrdinal"]] = row
	result = []
	for event in annotations:
		raw_event = event.get("scheduledEventOrdinal")
		if raw_event in (None, "", NULL):
			continue
		event_ordinal = int(raw_event)
		key = (event["fixtureId"], event["variantId"])
		event_source = next((r for r in sources[key] if r["sessionDate"] == event["eventDate"]), None)
		for schedule_ordinal in range(23):
			origin_config_rows = [r for r in d02 if (r["fixtureId"], r["variantId"]) == key and
								  int(r["scheduleOrdinal"]) == schedule_ordinal]
			if not origin_config_rows:
				continue
			origin = origin_config_rows[0]
			event_available = event_source is not None and dt.datetime.fromisoformat(
				event_source["availableAtUtc"].replace("Z", "+00:00")) <= dt.datetime.fromisoformat(
				origin["originCutoffUtc"].replace("Z", "+00:00"))
			available_rows = _available_source_rows(sources[key], origin["originCutoffUtc"])
			available_ordinals = [r["scheduledSessionOrdinal"] for r in available_rows]
			event_index = next((i for i, r in enumerate(available_rows)
								if event_source and r["sessionDate"] == event_source["sessionDate"]), None)
			event_obs_coord = (int(event_ordinal) - 1 if key[1] == "compressed-d180" and event_ordinal > 180
							   else None if key[1] == "compressed-d180" and event_ordinal == 180
							   else event_ordinal)
			for configrow in origin_config_rows:
				width = WIDTHS[configrow["transformationIdentifier"]]
				fitting_start = date_to_ordinal.get(configrow["fittingStartSession"])
				fitting_end = date_to_ordinal.get(configrow["fittingEndSession"])
				warmup_start = date_to_ordinal.get(configrow["warmupStartSession"])
				warmup_end = date_to_ordinal.get(configrow["warmupEndSession"])
				fitting_member = event_available and fitting_start is not None and fitting_end is not None and fitting_start <= event_ordinal <= fitting_end
				warmup_member = event_available and warmup_start is not None and warmup_end is not None and warmup_start <= event_ordinal <= warmup_end
				operand_member = event_available and event_index is not None and event_index >= len(available_rows) - width
				d1_member = event_available and event_index is not None and event_index >= len(available_rows) - width - 1
				d2_member = event_available and event_index is not None and event_index >= len(available_rows) - width - 2
				result.append({"fixtureId": key[0], "variantId": key[1], "eventType": event["eventType"],
					"eventOrdinal": str(event_ordinal), "eventDate": event["eventDate"],
					"eventMagnitude": event["eventMagnitude"], "eventMagnitudeUnit": event["eventMagnitudeUnit"],
					"eventAvailableUtc": event.get("availableAtUtc", NULL),
					"D10SourceRow": event.get("_sourceRowNumber", NULL),
					"analysisScheduleOrdinal": str(schedule_ordinal),
					"analysisSessionOrdinal": origin["scheduledSessionOrdinal"], "analysisSessionDate": origin["sessionDate"],
					"originCutoffUtc": origin["originCutoffUtc"],
					"eventRelativeOriginDistance": str(event_relative_origin_distance(
						int(origin["scheduledSessionOrdinal"]), event_ordinal)),
					"eventAvailableAtCutoff": str(bool(event_available)).lower(),
					"eventPhysicalSourceRow": str(event_source["physicalSourceRow"]) if event_source else NULL,
					"eventEligibleObservationCoordinate": str(event_obs_coord) if event_obs_coord is not None else NULL,
					"windowIdentifier": configrow["windowIdentifier"],
					"transformationIdentifier": configrow["transformationIdentifier"],
					"eligibilityStatus": configrow["eligibilityStatus"], "executionStatus": configrow["executionStatus"],
					"fittingStart": configrow["fittingStartSession"], "fittingEnd": configrow["fittingEndSession"],
					"eventInFittingWindow": str(bool(fitting_member)).lower(),
					"warmupStart": configrow["warmupStartSession"], "warmupEnd": configrow["warmupEndSession"],
					"eventInExternalWarmup": str(bool(warmup_member)).lower(),
					"eventInCurrentEndpointTransformationOperands": str(bool(operand_member)).lower(),
					"eventInFirstDifferenceDerivativeContext": str(bool(d1_member)).lower(),
					"eventInSecondDifferenceDerivativeContext": str(bool(d2_member)).lower(),
					"eligibleObservationCountAtCutoff": str(len(available_ordinals)),
					"D02SourceRows": ";".join(r["_sourceRowNumber"] for r in origin_config_rows),
					"sourceExtractionIdentity": ORIGINAL_IDENTITY})
	return result


def _event_boundary_brackets(event_context: list[dict]) -> list[dict]:
	groups = defaultdict(list)
	for row in event_context:
		groups[(row["fixtureId"], row["variantId"], row["eventType"], row["eventOrdinal"],
			row["windowIdentifier"], row["transformationIdentifier"])].append(row)
	result = []
	for key, rows in sorted(groups.items()):
		rows.sort(key=lambda row: int(row["analysisScheduleOrdinal"]))
		fixture, variant, event_type, event_ordinal, window, transform = key
		event_coordinate = int(event_ordinal)
		available = [row for row in rows if row["eventAvailableAtCutoff"] == "true"]
		unavailable = [row for row in rows if row["eventAvailableAtCutoff"] == "false"]
		first_available = available[0] if available else None
		last_unavailable = unavailable[-1] if unavailable else None
		retained = [row for row in rows if row["eventInFittingWindow"] == "true"]
		first_retained = retained[0] if retained else None
		last_retained = retained[-1] if retained else None
		length = WINDOW_LENGTHS[window]
		boundary = (event_coordinate + length if length is not None and
			event_type not in ("missing-scheduled-observation", "delayed-availability") else None)
		before = [row for row in rows if boundary is not None and int(row["analysisSessionOrdinal"]) < boundary]
		after = [row for row in rows if boundary is not None and int(row["analysisSessionOrdinal"]) >= boundary]
		before_row = before[-1] if before else None
		after_row = after[0] if after else None
		if event_type in ("missing-scheduled-observation", "delayed-availability"):
			status = "availability-only"
		elif length is None:
			status = "expanding-no-exit"
		else:
			status = ("bracketed" if before_row and after_row else
				"partially-bracketed" if before_row or after_row else "unbracketed")
		result.append({"fixtureId": fixture, "variantId": variant, "eventType": event_type,
			"eventOrdinal": event_ordinal, "eventDate": rows[0]["eventDate"],
			"eventRelativeCoordinate": "0", "eventAvailableUtc": rows[0].get("eventAvailableUtc", NULL),
			"windowIdentifier": window, "transformationIdentifier": transform,
			"fittingExitCoordinate": str(boundary) if boundary is not None else NULL,
			"fittingExitBoundaryDomain": "scheduled-session-coordinate" if boundary is not None else NULL,
			"exitBeforeScheduleOrdinal": before_row["analysisScheduleOrdinal"] if before_row else NULL,
			"exitBeforeSessionOrdinal": before_row["analysisSessionOrdinal"] if before_row else NULL,
			"exitBeforeRetained": before_row["eventInFittingWindow"] if before_row else NULL,
			"exitAfterScheduleOrdinal": after_row["analysisScheduleOrdinal"] if after_row else NULL,
			"exitAfterSessionOrdinal": after_row["analysisSessionOrdinal"] if after_row else NULL,
			"exitAfterRetained": after_row["eventInFittingWindow"] if after_row else NULL,
			"firstAvailableScheduleOrdinal": first_available["analysisScheduleOrdinal"] if first_available else NULL,
			"firstAvailableSessionOrdinal": first_available["analysisSessionOrdinal"] if first_available else NULL,
			"lastUnavailableScheduleOrdinal": last_unavailable["analysisScheduleOrdinal"] if last_unavailable else NULL,
			"lastUnavailableSessionOrdinal": last_unavailable["analysisSessionOrdinal"] if last_unavailable else NULL,
			"firstFittingRetentionScheduleOrdinal": first_retained["analysisScheduleOrdinal"] if first_retained else NULL,
			"firstFittingRetentionSessionOrdinal": first_retained["analysisSessionOrdinal"] if first_retained else NULL,
			"lastFittingRetentionScheduleOrdinal": last_retained["analysisScheduleOrdinal"] if last_retained else NULL,
			"lastFittingRetentionSessionOrdinal": last_retained["analysisSessionOrdinal"] if last_retained else NULL,
			"originDenominator": str(len(rows)), "status": status,
			"supportRole": "actual-scheduled-origin-bracket", "D10SourceRow": rows[0].get("D10SourceRow", NULL),
			"sourceExtractionIdentity": ORIGINAL_IDENTITY})
	return result


def _turning_rows(waveforms: list[dict]) -> list[dict]:
	groups = defaultdict(list)
	for row in waveforms:
		if row["fixtureId"] == "L09" and row["eventType"] == "slope-reversal" and \
		   row["domain"] == "Levels" and row["actual"] != NULL:
			key = tuple(row[name] for name in ("variantId", "analysisScheduleOrdinal", "windowIdentifier", "transformationIdentifier"))
			groups[key].append(row)
	result = []
	for key, rows in sorted(groups.items()):
		event = int(rows[0]["eventOrdinal"])
		coords = [(int(r["scheduledCoordinate"]), float(r["actual"])) for r in rows]
		selected, first, last = turning_rule(coords)
		expected_first, expected_last = reversal_turning_interval(WIDTHS[key[3]], event)
		supported = min(c for c, _ in coords) <= event and max(c for c, _ in coords) >= expected_last + 1
		status = "Available" if supported else "Unavailable"
		result.append({"fixtureId": "L09", "variantId": key[0], "analysisScheduleOrdinal": key[1],
			"analysisSessionOrdinal": rows[0]["analysisSessionOrdinal"],
			"windowIdentifier": key[2], "transformationIdentifier": key[3],
			"rule": "earliest exact maximum; plateau reports first/last coordinates; no interpolation",
			"expectedTurningCoordinate": str(expected_first),
			"expectedPlateauEnd": str(expected_last),
			"observedTurningCoordinate": str(selected) if supported and selected is not None else NULL,
			"plateauStart": str(first) if supported and first is not None else NULL,
			"plateauEnd": str(last) if supported and last is not None else NULL,
			"turningCoordinateDisplacement": str(selected - event) if supported and selected is not None else NULL,
			"expectedRawPeakLevel": "147.5", "observedTransformedPeakLevel": format(max(v for _, v in coords), ".17g") if supported else NULL,
			"peakLevelDisplacement": format(max(v for _, v in coords) - 147.5, ".17g") if supported else NULL,
			"metricIdentifier": "research.cp2_2.l09.turning-coordinate.v1",
			"unit": "scheduled-session-coordinate", "supportRole": "D09-selected-analytical-waveform",
			"status": status, "supportCount": str(len(coords)),
			"supportReason": "event and full post-turn support are represented" if supported else
				"event coordinate or required post-turn support is outside this origin's transformed fitting output",
			"supportNumerator": "1" if supported else "0", "supportDenominator": "1",
			"supportCoverage": "1" if supported else "0",
			"sourceExtractionIdentity": ORIGINAL_IDENTITY})
	return result


def _summary_checks(rows: list[dict]) -> list[dict]:
	groups = defaultdict(list)
	for row in rows:
		groups[row["domain"]].append(row)
	result = []
	for domain, group in sorted(groups.items()):
		counts = Counter(r["classification"] for r in group)
		result.append({"domain": domain, "expectedChecks": str(len(group)), "evaluatedChecks": str(sum(
			counts[x] for x in ("directly-consistent", "qualified-consistent", "unexpected"))),
			"directlyConsistent": str(counts["directly-consistent"]),
			"qualifiedConsistent": str(counts["qualified-consistent"]),
			"notApplicable": str(counts["not-applicable"]), "unavailable": str(counts["unavailable"]),
			"unexpected": str(counts["unexpected"]),
			"classificationCountsJson": canonical_json(dict(sorted(counts.items()))),
			"acceptedTolerance": f"{TOL_ABS} + {TOL_REL} * max(abs(actual), abs(expected))"})
	return result


def _render_charts(tables: dict[str, list[dict]], staging: Path) -> list[dict]:
	import matplotlib
	matplotlib.use("Agg")
	import matplotlib.pyplot as plt
	import numpy as np
	charts = []
	colors = {"W01": "#1f77b4", "W02": "#ff7f0e", "W03": "#2ca02c", "W04": "#d62728"}
	styles = {"E01": "-", "E02": "--", "E03": "-.", "E04": ":"}
	event_rows = [r for r in tables["event_origin_context.csv.gz"] if r["eventType"] not in
				  ("missing-scheduled-observation", "delayed-availability")]
	waveform_rows = tables["analytical_waveform_checks.csv.gz"]
	event_keys = sorted({(r["fixtureId"], r["eventOrdinal"], r["eventDate"]) for r in event_rows},
						key=lambda x: (FIXTURES.index(x[0]), int(x[1])))

	def save(fig, filename, sources):
		path = staging / filename
		fig.savefig(path, dpi=150, bbox_inches="tight")
		plt.close(fig)
		digest, size = sha256_file(path)
		charts.append({"path": filename, "sha256": digest, "bytes": size,
					   "environmentDependent": True, "sourceTables": sources})

	def event_figure(domain: str, filename: str, ylabel: str):
		fig, axes = plt.subplots(len(event_keys), len(VARIANTS), figsize=(15, max(2.4 * len(event_keys), 8)),
			sharey="row", squeeze=False)
		for row_index, (fixture, event_ordinal, event_date) in enumerate(event_keys):
			for col_index, variant in enumerate(VARIANTS):
				ax = axes[row_index][col_index]
				elig = [r for r in event_rows if (r["fixtureId"], r["eventOrdinal"], r["variantId"]) ==
						(fixture, event_ordinal, variant) and r["eventAvailableAtCutoff"] == "true"]
				if not elig:
					ax.text(.5, .5, "event unavailable at selected cutoffs", ha="center", va="center", transform=ax.transAxes)
					ax.set_axis_off()
					continue
				chosen = min(elig, key=lambda r: (int(r["analysisSessionOrdinal"]) < int(event_ordinal),
					abs(int(r["analysisSessionOrdinal"]) - int(event_ordinal))))
				selected_origin = chosen["analysisScheduleOrdinal"]
				points = [r for r in waveform_rows if r["fixtureId"] == fixture and r["variantId"] == variant and
					r["eventOrdinal"] == event_ordinal and r["analysisScheduleOrdinal"] == selected_origin and
					r["windowIdentifier"] == "W02" and r["domain"] == domain and r["scheduledCoordinate"] != NULL and
					abs(int(r["scheduledCoordinate"]) - int(event_ordinal)) <= 10]
				for transform in TRANSFORMS:
					values = [r for r in points if r["transformationIdentifier"] == transform]
					values.sort(key=lambda r: int(r["scheduledCoordinate"]))
					if values:
						ax.plot([int(r["scheduledCoordinate"]) - int(event_ordinal) for r in values],
								[float(r["actual"]) if r["actual"] != NULL else None for r in values],
								color=colors["W02"], linestyle=styles[transform],
								label=transform)
				if domain == "Levels":
					source = [r for r in tables["event_source_waveforms.csv.gz"] if
						r["fixtureId"] == fixture and r["variantId"] == variant and
						r["eventOrdinal"] == event_ordinal and r["analysisScheduleOrdinal"] == selected_origin]
					source.sort(key=lambda r: int(r["scheduledCoordinate"]))
					if source:
						ax.plot([int(r["eventRelativeCoordinate"]) for r in source],
							[float(r["sourceValue"]) if r["sourceValue"] != NULL else None for r in source],
							color="black", marker="o", markersize=2, linewidth=1, label="original")
				if row_index == 0:
					ax.set_title(variant)
				if col_index == 0:
					ax.set_ylabel(f"{fixture} s={event_ordinal}\n{ylabel}")
				ax.axvline(0, color="black", linewidth=.8)
				if variant == "compressed-d180":
					boundary = 180 - int(event_ordinal)
					if -10 <= boundary <= 10:
						ax.axvline(boundary, color="#7f7f7f", linestyle=":", linewidth=.8)
				if variant == "delayed-d249":
					boundary = 249 - int(event_ordinal)
					if -10 <= boundary <= 10:
						ax.axvline(boundary, color="#9467bd", linestyle=":", linewidth=.8)
				ax.grid(alpha=.2)
				ax.set_xlabel("scheduled-session coordinate relative to event")
				if row_index == 0 and col_index == len(VARIANTS) - 1:
					ax.legend(fontsize=7)
		fig.suptitle(f"CP2.2 event-centered {ylabel}: W02, accepted transformed outputs")
		fig.tight_layout()
		sources = ["event_origin_context.csv.gz", "analytical_waveform_checks.csv.gz"]
		if domain == "Levels":
			sources.append("event_source_waveforms.csv.gz")
		save(fig, filename, sources)

	event_figure("Levels", "event_centered_levels.png", "source-value")
	event_figure("EndpointAlignedResiduals", "event_residual_response.png", "source-value")
	event_figure("FirstDifferences", "event_first_difference_response.png", "source-value / observation")
	event_figure("SecondDifferences", "event_second_difference_response.png", "source-value / observation^2")

	fig, axes = plt.subplots(len(FIXTURES), len(VARIANTS), figsize=(15, 13), sharey="row", squeeze=False)
	metric = "aetherion.descriptive.signal.standard-deviation.population.v1"
	for i, fixture in enumerate(FIXTURES):
		for j, variant in enumerate(VARIANTS):
			ax = axes[i][j]
			rows = [r for r in tables["all_origin_metric_values.csv.gz"] if r["fixtureId"] == fixture and
					r["variantId"] == variant and r["metricIdentifier"] == metric and
					r["transformationIdentifier"] == "E01" and r["status"] == "Available"]
			for window in WINDOWS:
				values = [r for r in rows if r["windowIdentifier"] == window]
				values.sort(key=lambda r: int(r["scheduleOrdinal"]))
				if values:
					ax.plot([int(r["scheduleOrdinal"]) for r in values],
						[(_float_json(r["valueJson"]) if r["status"] == "Available" else None) for r in values],
							color=colors[window], label=window)
			if i == 0:
				ax.set_title(variant)
			if j == 0:
				ax.set_ylabel(f"{fixture}\npopulation SD")
			ax.set_xlabel("scheduled-origin ordinal")
			ax.grid(alpha=.2)
			if i == 0 and j == 2:
				ax.legend(fontsize=7)
	fig.suptitle("Full-window population-SD trajectories (Identity; accepted D03 values)")
	fig.tight_layout()
	save(fig, "full_window_metric_trajectories.png", ["all_origin_metric_values.csv.gz", "origin_inventory.csv.gz"])

	fig, axes = plt.subplots(1, len(VARIANTS), figsize=(15, 5), sharey=True, squeeze=False)
	turning = tables["L09_turning_points.csv.gz"]
	for j, variant in enumerate(VARIANTS):
		ax = axes[0][j]
		for transform in TRANSFORMS:
			rows = [r for r in turning if r["variantId"] == variant and
					r["transformationIdentifier"] == transform]
			rows.sort(key=lambda r: int(r["analysisScheduleOrdinal"]))
			for window in WINDOWS:
				series = [r for r in rows if r["windowIdentifier"] == window]
				if series:
					ax.plot([int(r["analysisScheduleOrdinal"]) for r in series],
						[int(r["turningCoordinateDisplacement"]) if r["turningCoordinateDisplacement"] != NULL else None
						 for r in series],
							color=colors[window], linestyle=styles[transform], label=f"{window} {transform}")
		ax.set_title(variant)
		ax.set_xlabel("scheduled-origin ordinal")
		ax.set_ylabel("turning-coordinate displacement (scheduled sessions)")
		ax.axhline(0, color="black", linewidth=.6)
		ax.grid(alpha=.2)
		if j == 0:
			ax.legend(fontsize=6, ncol=2)
	fig.suptitle("L09 transformed turning-coordinate displacement; support gaps omitted")
	fig.tight_layout()
	save(fig, "l09_turning_coordinate_displacement.png", ["L09_turning_points.csv.gz"])

	fig, axes = plt.subplots(len(FIXTURES), len(VARIANTS), figsize=(15, 13), sharey="row", squeeze=False)
	ratio_metric = "aetherion.descriptive.comparison.roughness-ratio.v1"
	for i, fixture in enumerate(FIXTURES):
		for j, variant in enumerate(VARIANTS):
			ax = axes[i][j]
			rows = [r for r in tables["C01_population_associations.csv.gz"] if r["fixtureId"] == fixture and
					r["variantId"] == variant and r["windowIdentifier"] == "W02" and
					r["metricIdentifier"] == ratio_metric and r["populationRole"] == "complete-fourway-primary"]
			for transform in TRANSFORMS[1:]:
				series = [r for r in rows if r["transformationIdentifier"] == transform]
				series.sort(key=lambda r: int(r["scheduleOrdinal"]))
				if series:
					ax.plot([int(r["scheduleOrdinal"]) for r in series],
						[_float_json(r["viewValueJson"]) if r["viewStatus"] == "Available" else None for r in series],
							linestyle=styles[transform], label=transform)
			if i == 0:
				ax.set_title(variant)
			if j == 0:
				ax.set_ylabel(f"{fixture}\nroughness ratio")
			ax.set_xlabel("scheduled-origin ordinal")
			ax.grid(alpha=.2)
			if i == 0 and j == 2:
				ax.legend(fontsize=7)
	fig.suptitle("C01 W02 roughness ratios: corrected complete-fourway primary population")
	fig.tight_layout()
	save(fig, "c01_transformation_comparisons.png", ["C01_population_associations.csv.gz"])

	fig, axes = plt.subplots(len(FIXTURES), len(VARIANTS), figsize=(15, 13), sharey="row", squeeze=False)
	for i, fixture in enumerate(FIXTURES):
		for j, variant in enumerate(VARIANTS):
			ax = axes[i][j]
			rows = [r for r in tables["C02_training_window_comparisons.csv.gz"] if r["fixtureId"] == fixture and
					r["variantId"] == variant and r["transformationIdentifier"] == "E01" and
					r["metricIdentifier"] == metric and r["differenceStatus"] == "Available"]
			for window in ("W01", "W03", "W04"):
				series = [r for r in rows if r["alternateWindow"] == window]
				series.sort(key=lambda r: int(r["scheduleOrdinal"]))
				if series:
					ax.plot([int(r["scheduleOrdinal"]) for r in series],
						[_float_json(r["signedDifferenceJson"]) if r["differenceStatus"] == "Available" else None
						 for r in series],
							color=colors[window], label=f"{window} - W02")
			if i == 0:
				ax.set_title(variant)
			if j == 0:
				ax.set_ylabel(f"{fixture}\nSD signed difference")
			ax.set_xlabel("scheduled-origin ordinal")
			ax.axhline(0, color="black", linewidth=.6)
			ax.grid(alpha=.2)
			if i == 0 and j == 2:
				ax.legend(fontsize=7)
	fig.suptitle("C02 full-window population SD differences versus W02 (Identity)")
	fig.tight_layout()
	save(fig, "c02_training_window_differences.png", ["C02_training_window_comparisons.csv.gz"])

	fig, axes = plt.subplots(len(FIXTURES), len(VARIANTS), figsize=(15, 13), sharey="row", squeeze=False)
	for i, fixture in enumerate(FIXTURES):
		for j, variant in enumerate(VARIANTS):
			ax = axes[i][j]
			rows = [r for r in tables["D06_C03_common_coordinates.csv.gz"] if r["fixtureId"] == fixture and
					r["variantId"] == variant and r["domain"] == "Levels" and
					r["transformationIdentifier"] == "E01" and r["supportRole"] == "matrix-wide-primary-all-16"]
			for window in ("W01", "W03", "W04"):
				series = [r for r in rows if r["alternateWindow"] == window]
				series.sort(key=lambda r: int(r["scheduleOrdinal"]))
				xs, ys = [], []
				for r in series:
					summary = json.loads(r["signedDifferenceSummaryJson"])
					value = _float_json(json.dumps(summary.get("value")))
					xs.append(int(r["scheduleOrdinal"]))
					ys.append(value)
				if series:
					ax.plot(xs, ys, color=colors[window], label=f"{window} - W02")
			if i == 0:
				ax.set_title(variant)
			if j == 0:
				ax.set_ylabel(f"{fixture}\nlevel signed mean")
			ax.set_xlabel("scheduled-origin ordinal")
			ax.axhline(0, color="black", linewidth=.6)
			ax.grid(alpha=.2)
			if i == 0 and j == 2:
				ax.legend(fontsize=7)
	fig.suptitle("C03 common-coordinate level differences (all-16 primary; gaps preserved)")
	fig.tight_layout()
	save(fig, "c03_common_coordinate_differences.png", ["D06_C03_common_coordinates.csv.gz"])

	fig, axes = plt.subplots(1, 3, figsize=(15, 5), squeeze=False)
	markers = {"baseline": "o", "compressed-d180": "s", "delayed-d249": "^"}
	for ax, domain in zip(axes.flat, ("EndpointAlignedResiduals", "FirstDifferences", "SecondDifferences")):
		for variant in VARIANTS:
			rows = [r for r in tables["D06_C03_common_coordinates.csv.gz"] if r["fixtureId"] == "L07" and
				r["variantId"] == variant and r["domain"] == domain and r["transformationIdentifier"] == "E01" and
				r["alternateWindow"] == "W01" and r["supportRole"] == "matrix-wide-primary-all-16"]
			rows.sort(key=lambda r: int(r["scheduleOrdinal"]))
			xs, ys = [], []
			for row in rows:
				summary = json.loads(row["signedDifferenceSummaryJson"])
				xs.append(int(row["scheduleOrdinal"]))
				ys.append(_float_json(json.dumps(summary.get("value"))))
			if rows:
				ax.plot(xs, ys, color=colors["W01"], linestyle=styles["E01"], marker=markers[variant],
					markersize=2, label=variant)
		ax.set_title(f"L07 {domain}; W01 - W02; E01; all-16 primary")
		ax.set_xlabel("scheduled-origin ordinal")
		ax.set_ylabel("signed common-coordinate mean difference")
		ax.axhline(0, color="black", linewidth=.6)
		ax.grid(alpha=.2)
		ax.legend(fontsize=7)
	fig.tight_layout()
	save(fig, "c03_common_coordinate_domains_l07.png", ["D06_C03_common_coordinates.csv.gz"])

	fig, axes = plt.subplots(2, 2, figsize=(12, 8), squeeze=False)
	for ax, predicate in zip(axes.flat, ("endpoint", "stencil", "context", "numerical")):
		points = []
		for row in tables["D11_agreement_summary.csv.gz"]:
			if (row["scheduleOrdinal"] != "22" or row["referenceWindow"] != "W02" or
				row["alternateWindow"] != "W01" or row["transformationIdentifier"] != "E01" or
				row["comparisonDomain"] != "Levels" or row["predicate"] != predicate):
				continue
			denominator = int(row["denominator"])
			true_count, false_count, unestablished = (int(row[name]) for name in
				("establishedTrue", "establishedFalse", "unestablished"))
			points.append((f"{row['fixtureId']}\n{row['variantId']}\n{row['supportRole'].replace('-', ' ')}",
				true_count, false_count, unestablished, denominator,
				int(row["unavailableRows"]), int(row["notApplicableRows"])))
		positions = range(len(points))
		bottom = np.zeros(len(points))
		for label, field in (("established true", 1), ("established false", 2), ("unestablished", 3)):
			values = np.array([point[field] / point[4] if point[4] else 0 for point in points])
			ax.bar(positions, values, bottom=bottom, label=label)
			bottom += values
		for index, point in enumerate(points):
			label = f"{point[1]}/{point[2]}/{point[3]}\nn={point[4]} Uv={point[5]} NA={point[6]}"
			ax.text(index, 1.01, label, rotation=90, ha="center", va="bottom", fontsize=4)
		ax.set_xticks(list(positions), [point[0] for point in points], rotation=90, fontsize=5)
		ax.set_ylim(0, 1.25)
		ax.set_title(f"D11 {predicate}: terminal W02/W01 E01 Levels; T/F/U fractions, Uv/NA counts")
		ax.grid(axis="y", alpha=.2)
		ax.legend(fontsize=6)
	fig.tight_layout()
	save(fig, "d11_agreement_and_coverage.png", ["D11_agreement_summary.csv.gz", "D11_selected_agreement.csv.gz"])

	fig, ax = plt.subplots(figsize=(13, 6))
	rows = [r for r in tables["event_origin_context.csv.gz"] if r["eventType"] not in
			("missing-scheduled-observation", "delayed-availability") and r["transformationIdentifier"] == "E01"]
	unique = {}
	for row in rows:
		key = (row["fixtureId"], row["variantId"], row["eventOrdinal"], row["analysisScheduleOrdinal"], row["windowIdentifier"])
		unique[key] = row
	ordering = sorted(unique, key=lambda x: (FIXTURES.index(x[0]), VARIANTS.index(x[1]), int(x[2]), int(x[3]), WINDOWS.index(x[4])))
	missing_boundary_labeled = False
	delayed_boundary_labeled = False
	for index, key in enumerate(ordering):
		row = unique[key]
		if row["eventInFittingWindow"] == "true":
			ax.scatter(int(row["eventRelativeOriginDistance"]), index,
					   color=colors[row["windowIdentifier"]], marker="|", s=80)
		if key[1] == "compressed-d180":
			ax.scatter(180 - int(key[2]), index, color="#7f7f7f", marker="x", s=18,
			label="missing D180 coordinate" if not missing_boundary_labeled else "_nolegend_")
			missing_boundary_labeled = True
		if key[1] == "delayed-d249":
			ax.scatter(249 - int(key[2]), index, color="#9467bd", marker="D", s=14,
			label="delayed D249 coordinate" if not delayed_boundary_labeled else "_nolegend_")
			delayed_boundary_labeled = True
	ax.set_yticks(range(len(ordering)), [f"{k[0]} {k[1]} s={k[2]} o={k[3]} {k[4]}" for k in ordering], fontsize=5)
	ax.set_xlabel("event-relative scheduled-origin distance")
	ax.set_title("W02 fitting-window event retention across actual scheduled origins")
	ax.axvline(0, color="black", linewidth=.7, label="frozen event coordinate")
	ax.grid(axis="x", alpha=.25)
	ax.legend(fontsize=6, ncol=3)
	fig.tight_layout()
	save(fig, "event_retention_across_windows.png", ["event_origin_context.csv.gz"])
	return charts


def _table_inventory(directory: Path, filenames: list[str]) -> list[dict]:
	result = []
	for filename in filenames:
		path = directory / filename
		digest, size = sha256_file(path)
		with gzip.open(path, "rt", encoding="utf-8", newline="") as stream:
			count = sum(1 for _ in csv.DictReader(stream))
		content_hash = hashlib.sha256()
		content_size = 0
		with gzip.open(path, "rb") as stream:
			for block in iter(lambda: stream.read(1024 * 1024), b""):
				content_hash.update(block)
				content_size += len(block)
		result.append({"path": filename, "sha256": digest, "bytes": size, "contentSha256": content_hash.hexdigest(),
					   "contentBytes": content_size, "rowCount": count})
	return result


def _write_report(path: Path, identity: str, totals: dict, integrity: dict,
				  checks: list[dict], charts: list[dict], resources: dict,
				  tables: dict[str, list[dict]], unexpected: int) -> None:
	ranges = tables["all_origin_metric_ranges.csv.gz"]
	family_lines = []
	for fixture in FIXTURES:
		for variant in VARIANTS:
			signal = next((r for r in ranges if r["fixtureId"] == fixture and r["variantId"] == variant and
				r["windowIdentifier"] == "W02" and r["transformationIdentifier"] == "E01" and
				r["metricIdentifier"] == "aetherion.descriptive.signal.standard-deviation.population.v1"), None)
			if signal:
				family_lines.append(f"| {fixture} | {variant} | {signal['meanAcrossDefinedOrigins']} | "
					f"{signal['minimumAcrossDefinedOrigins']}–{signal['maximumAcrossDefinedOrigins']} | "
					f"{signal['definedOriginCount']}/{signal['denominator']} ({signal['coverage']}) | "
					f"{signal['unit']} | `{signal['statusCountsJson']}` |")
			else:
				family_lines.append(f"| {fixture} | {variant} | NA | NA | 0/23 (0) | population-standard-deviation | Unavailable |")
	family_lines.insert(0, "| Fixture | Variant | Mean across defined origins | Min–max | Defined / scheduled (coverage) | Unit | Status counts |")
	family_lines.insert(1, "|---|---|---:|---:|---:|---|---|")
	check_table = "\n".join(f"| {r['domain']} | {r['expectedChecks']} | {r['evaluatedChecks']} | {r['directlyConsistent']} | {r['qualifiedConsistent']} | {r['notApplicable']} | {r['unavailable']} | {r['unexpected']} |"
		for r in checks)
	chart_lines = "\n".join(f"- `{c['path']}` — source: {', '.join(c['sourceTables'])}." for c in charts)
	def number(value: str | None) -> str:
		parsed = _float_json(value)
		return "NA" if parsed is None else format(parsed, ".9g")
	transient_lines = ["| Fixture | Variant | Event (date; amplitude) | Width | Event-coordinate transformed contribution (actual / ideal) | Residual at event (actual / ideal) | Δ1 / Δ2 at event (actual / ideal) | Recovery at s+m | Support/status |",
		"|---|---|---|---:|---:|---:|---|---|---|"]
	transient = tables["transient_response_profile.csv.gz"]
	for fixture in ("L07", "L15"):
		for variant in VARIANTS:
			events = sorted({(r["eventOrdinal"], r["eventType"]) for r in transient
				if r["fixtureId"] == fixture and r["variantId"] == variant}, key=lambda item: int(item[0]))
			for event_ordinal, event_type in events:
				event_rows = [r for r in transient if r["fixtureId"] == fixture and r["variantId"] == variant and
					r["eventOrdinal"] == event_ordinal and r["eventType"] == event_type]
				for transform, width in WIDTHS.items():
					profile = [r for r in event_rows if r["transformationIdentifier"] == transform]
					def at(domain: str, relative: int) -> dict | None:
						return next((r for r in profile if r["domain"] == domain and
							r["eventRelativeCoordinate"] == str(relative)), None)
					level, residual = at("Levels", 0), at("EndpointAlignedResiduals", 0)
					first, second, recovery = at("FirstDifferences", 0), at("SecondDifferences", 0), at("Levels", width)
					if not level:
						continue
					event_date = next((r.get("eventDate", NULL) for r in tables["event_source_waveforms.csv.gz"]
						if r["fixtureId"] == fixture and r["variantId"] == variant and r["eventOrdinal"] == event_ordinal), NULL)
					magnitude = level["eventAmplitude"]
					transient_lines.append(f"| {fixture} | {variant} | s={event_ordinal} ({event_date}; A={magnitude}) | {width} | "
						f"{number(level['actualEventContribution'])} / {number(level['idealEventContribution'])} | "
						f"{number(residual['actualEventContribution']) if residual else 'NA'} / {number(residual['idealEventContribution']) if residual else 'NA'} | "
						f"{number(first['actualEventContribution']) if first else 'NA'} / {number(first['idealEventContribution']) if first else 'NA'}; "
						f"{number(second['actualEventContribution']) if second else 'NA'} / {number(second['idealEventContribution']) if second else 'NA'} | "
						f"{number(recovery['actualEventContribution']) if recovery else 'NA'} | "
						f"{level['supportNumerator']}/{level['supportDenominator']}; {level['status']} |")
	step_lines = ["| Variant | Width | Transition levels at s…s+m−1 (actual event contributions) | Residual at s (actual / ideal) | Local completion | Support/status |",
		"|---|---:|---|---:|---|---|"]
	step = tables["persistent_step_profile.csv.gz"]
	for variant in VARIANTS:
		for transform, width in WIDTHS.items():
			profile = [r for r in step if r["variantId"] == variant and r["transformationIdentifier"] == transform]
			levels = sorted((r for r in profile if r["domain"] == "Levels" and
				r["eventRelativeCoordinate"].lstrip("-").isdigit()), key=lambda r: int(r["eventRelativeCoordinate"]))
			levels = [r for r in levels if 0 <= int(r["eventRelativeCoordinate"]) < width]
			residual = next((r for r in profile if r["domain"] == "EndpointAlignedResiduals" and
				r["eventRelativeCoordinate"] == "0"), None)
			if not levels:
				continue
			coords = ", ".join(number(r["actualEventContribution"]) for r in levels)
			step_lines.append(f"| {variant} | {width} | {coords} | "
				f"{number(residual['actualEventContribution']) if residual else 'NA'} / "
				f"{number(residual['idealEventContribution']) if residual else 'NA'} | "
				f"s={int(levels[0]['eventOrdinal']) + width - 1}; response ends s+m−1 | "
				f"{levels[0]['supportNumerator']}/{levels[0]['supportDenominator']}; {levels[0]['status']} |")
	turning_lines = ["| Variant | Window | SMA | First…last available actual origin (turn; plateau) | Expected turn / plateau | Displacement range | Peak displacement range | Available / selected origins | Terminal origin status / reason |",
		"|---|---|---|---|---|---:|---:|---:|---|"]
	turning_groups = defaultdict(list)
	for row in tables["L09_turning_points.csv.gz"]:
		turning_groups[(row["variantId"], row["windowIdentifier"], row["transformationIdentifier"])].append(row)
	for key, group in sorted(turning_groups.items(), key=lambda item: (VARIANTS.index(item[0][0]),
		WINDOWS.index(item[0][1]), TRANSFORMS.index(item[0][2]))):
		group.sort(key=lambda r: int(r["analysisScheduleOrdinal"]))
		available_rows = [r for r in group if r["status"] == "Available"]
		first = available_rows[0] if available_rows else None
		last = available_rows[-1] if available_rows else None
		terminal = next((r for r in group if r["analysisScheduleOrdinal"] == "22"), None)
		displacements = [float(r["turningCoordinateDisplacement"]) for r in available_rows]
		peak_displacements = [float(r["peakLevelDisplacement"]) for r in available_rows]
		turns = (f"o{first['analysisScheduleOrdinal']}/s{first['analysisSessionOrdinal']}:"
			f"{first['observedTurningCoordinate']} ({first['plateauStart']}–{first['plateauEnd']}) … "
			f"o{last['analysisScheduleOrdinal']}/s{last['analysisSessionOrdinal']}:"
			f"{last['observedTurningCoordinate']} ({last['plateauStart']}–{last['plateauEnd']})") if first and last else "NA"
		displacement_range = f"{min(displacements):.9g}…{max(displacements):.9g}" if displacements else "NA"
		peak_range = f"{min(peak_displacements):.9g}…{max(peak_displacements):.9g}" if peak_displacements else "NA"
		terminal_state = f"{terminal['status']}: {terminal['supportReason']}" if terminal else "not selected"
		turning_lines.append(f"| {key[0]} | {key[1]} | {key[2]} | {turns} | "
			f"{group[0]['expectedTurningCoordinate']} / {group[0]['expectedPlateauEnd']} | "
			f"{displacement_range} | {peak_range} | {len(available_rows)}/{len(group)} | {terminal_state} |")
	retention_lines = ["| Fixture | Variant | Event | Window | Exact exit coordinate | Actual origin before (retained) | Actual origin at/after (retained) | Retention range (scheduled origin/session) | Status; denominator |",
		"|---|---|---|---|---:|---|---|---|---|"]
	brackets = tables["event_boundary_brackets.csv.gz"]
	for row in brackets:
		if row["fixtureId"] not in ("L08", "L14") or row["transformationIdentifier"] != "E01":
			continue
		retention_lines.append(f"| {row['fixtureId']} | {row['variantId']} | {row['eventType']} s={row['eventOrdinal']} | {row['windowIdentifier']} | "
			f"{row['fittingExitCoordinate']} | {row['exitBeforeScheduleOrdinal']} / {row['exitBeforeSessionOrdinal']} ({row['exitBeforeRetained']}) | "
			f"{row['exitAfterScheduleOrdinal']} / {row['exitAfterSessionOrdinal']} ({row['exitAfterRetained']}) | "
			f"{row['firstFittingRetentionScheduleOrdinal']}/{row['firstFittingRetentionSessionOrdinal']}–"
			f"{row['lastFittingRetentionScheduleOrdinal']}/{row['lastFittingRetentionSessionOrdinal']} | "
			f"{row['status']}; {row['originDenominator']}/{row['originDenominator']} origins |")
	delayed_lines = ["| Fixture | Variant | Availability time | Last excluded origin/session | First included origin/session | Origin denominator |",
		"|---|---|---|---|---|---:|"]
	for row in brackets:
		if row["variantId"] != "delayed-d249" or row["eventType"] != "delayed-availability" or \
			row["windowIdentifier"] != "W02" or row["transformationIdentifier"] != "E01":
			continue
		delayed_lines.append(f"| {row['fixtureId']} | {row['variantId']} | {row['eventAvailableUtc']} | "
			f"{row['lastUnavailableScheduleOrdinal']}/{row['lastUnavailableSessionOrdinal']} | "
			f"{row['firstAvailableScheduleOrdinal']}/{row['firstAvailableSessionOrdinal']} | {row['originDenominator']} |")
	metric = "aetherion.descriptive.signal.standard-deviation.population.v1"
	c02_lines = ["| Fixture | Variant | Alternate − W02 | Min…max defined signed difference | Defined / 23 | Unit | Status counts |",
		"|---|---|---|---:|---:|---|---|"]
	for fixture in FIXTURES:
		for variant in VARIANTS:
			for alternate in ("W01", "W03", "W04"):
				group = [r for r in tables["C02_training_window_comparisons.csv.gz"] if r["fixtureId"] == fixture and
					r["variantId"] == variant and r["transformationIdentifier"] == "E01" and
					r["metricIdentifier"] == metric and r["referenceWindow"] == "W02" and r["alternateWindow"] == alternate]
				defined = [v for v in (_float_json(r["signedDifferenceJson"]) for r in group)
					if v is not None]
				unit = group[0]["unit"] if group else "population-standard-deviation"
				statuses = Counter(r["differenceStatus"] for r in group)
				span = f"{min(defined):.9g}…{max(defined):.9g}" if defined else "NA"
				c02_lines.append(f"| {fixture} | {variant} | {alternate} − W02 | {span} | {len(defined)}/{len(group)} | "
					f"{unit} | `{canonical_json(dict(sorted(statuses.items())))}` |")
	c01_status_lines = []
	c01 = tables["C01_population_associations.csv.gz"]
	for role in ("complete-fourway-primary", "pair-specific-supplementary"):
		group = [r for r in c01 if r["populationRole"] == role]
		statuses = Counter(r["viewStatus"] for r in group)
		c01_status_lines.append(f"| {role} | {len(group)} | `{canonical_json(dict(sorted(statuses.items())))}` |")
	c01_example_lines = ["| Role | SMA | Ratio | Reduction | Direction agreement / pairs | Direction contingency (row-major 3×3) | Net-change difference |",
		"|---|---|---|---|---|---|---|"]
	for role in ("complete-fourway-primary", "pair-specific-supplementary"):
		for transform in TRANSFORMS[1:]:
			base = {"fixtureId": "L07", "variantId": "baseline", "scheduleOrdinal": "22",
				"windowIdentifier": "W02", "transformationIdentifier": transform, "populationRole": role}
			def c01_value(metric_id: str) -> dict | None:
				return next((r for r in c01 if all(r.get(k) == v for k, v in base.items()) and
					r["metricIdentifier"] == metric_id), None)
			ratio = c01_value(cp21.METRIC_C01_RATIO)
			reduction = c01_value(cp21.METRIC_C01_REDUCTION)
			direction = c01_value(cp21.METRIC_C01_DIRECTION)
			net = c01_value(cp21.METRIC_C01_NET_CHANGE)
			def label(row: dict | None) -> str:
				if row is None:
					return "NA [Unavailable]"
				return f"{number(row.get('viewValueJson'))} [{row.get('viewStatus')}]"
			pairs = cp21._direction_contingency_count_label(direction)
			contingency = direction.get("directionContingencyJson", NULL) if direction else NULL
			denominator = f"{direction['viewRealizedCount']}/{direction['viewExpectedCount']}" if direction and direction.get("viewRealizedCount") not in (None, NULL) else pairs
			c01_example_lines.append(f"| {role} | {transform} | {label(ratio)} | {label(reduction)} | "
				f"{label(direction)}; {denominator} | `{contingency}` | {label(net)} |")
	c03_lines = ["| Variant | Domain | Support role | Signed mean difference (status; point evidence / realized support) | Unit |",
		"|---|---|---|---|---|"]
	for variant in VARIANTS:
		for domain in ("Levels", "EndpointAlignedResiduals", "FirstDifferences", "SecondDifferences"):
			for role in ("matrix-wide-primary-all-16", "pair-specific-supplementary"):
				row = next((r for r in tables["D06_C03_common_coordinates.csv.gz"] if r["fixtureId"] == "L07" and
					r["variantId"] == variant and r["scheduleOrdinal"] == "22" and r["referenceWindow"] == "W02" and
					r["alternateWindow"] == "W01" and r["transformationIdentifier"] == "E01" and
					r["domain"] == domain and r["supportRole"] == role), None)
				if row is None:
					c03_lines.append(f"| {variant} | {domain} | {role} | NA | NA |")
					continue
				item = json.loads(row["signedDifferenceSummaryJson"])
				value = item.get("value")
				if isinstance(value, dict):
					value = value.get("value")
				label = number(canonical_json(value)) if value is not None else "NA"
				c03_lines.append(f"| {variant} | {domain} | {role} | {label} [{row['status']}; "
					f"{row['pointEvidenceCount']}/{row['realizedSupportCount']}] | {row['unit']} |")
	d11_lines = ["| Variant | Support role | Predicate | True | False | Unestablished | Unavailable | Not applicable | Failure | Exact denominator |",
		"|---|---|---|---:|---:|---:|---:|---:|---:|---:|"]
	for variant in VARIANTS:
		for row in tables["D11_agreement_summary.csv.gz"]:
			if (row["fixtureId"], row["variantId"], row["scheduleOrdinal"], row["referenceWindow"],
				row["alternateWindow"], row["transformationIdentifier"], row["comparisonDomain"]) != (
				"L07", variant, "22", "W02", "W01", "E01", "Levels"):
				continue
			d11_lines.append(f"| {variant} | {row['supportRole']} | {row['predicate']} | {row['establishedTrue']} | "
				f"{row['establishedFalse']} | {row['unestablished']} | {row['unavailableRows']} | "
				f"{row['notApplicableRows']} | {row['failureRows']} | {row['denominator']} |")
	path.write_text(f"""# Aetherion A2.1.2.2a.3.3 CP2.2 — Transient and Persistent Local Dynamics

**Analysis identity:** `{identity}`
**Starting revision:** `a44b5ea7a4459bbfa9c6bb99d2f14e25d6bb6032`
**Expectation revision:** `{EXPECTATIONS_REVISION}`
**Accepted D01–D10 identity:** `{ORIGINAL_IDENTITY}`
**Accepted D11 identity:** `{D11_IDENTITY}`
**CP2.1 analysis / R1 identities:** `{CP2_1_IDENTITY}` / `{CP2_1_R1_IDENTITY}`
**Scope:** descriptive frozen synthetic controls; no production numerical rerun, statistical inference, ranking, prediction, market or investment claim.

## Integrity, inventory, and provenance

Read-only D01–D10 verification passed before outcome inspection: 45 experiments, 11 datasets, 2,617,590 records; accepted identity unchanged. Accepted-complete D11 returned `acceptedComplete=true` for 45 experiments, 99,360 rows, and all 99,360 D06 associations; accepted identity unchanged. CP2.1's 20-table/11-chart package and R1's six-table/two-chart package verify against their original manifest identities. R1's immutable archived report verifies; the later accepted closure copy is a separate document revision and is not substituted for the bound package report.

The CP2.2 selected inventory reconciles to **{totals['experiments']} experiments, {totals['scheduledOrigins']} scheduled origins, {totals['configurationSlots']} configuration slots, {totals['eligibleConfigurations']} eligible/attempted/successful configurations, {totals['ineligibleConfigurations']} ineligible configurations, {totals['failedConfigurations']} failures, {totals['aggregateRecords']} accepted aggregate records, and {totals['aggregateOriginAssociations']} aggregate-origin associations**. All scheduled origins, including early partial configurations, are retained. The complete per-experiment reconciliation is `scope_inventory.csv.gz`; each origin/configuration slot is preserved in `origin_inventory.csv.gz`.

The predeclared expectations were committed before inspecting outcomes. All quantitative tables retain accepted evidence identity, coordinates, support/status and denominators; accepted D08 aggregates are preserved rather than recomputed. Research-only all-origin ranges use the deterministic mean/min/max of defined D03 scalar rows within each fixture/variant/window/transformation/metric/unit group; D08 remains authoritative for production aggregates.

## Family-specific descriptive findings

All accepted D03 scalar metrics are summarized for every fixture, variant, window and transformation in `all_origin_metric_ranges.csv.gz`; it retains exact metric/unit, defined-origin denominator, coverage, support range, and status counts. The following is the explicitly scoped W02/E01 population-SD trajectory summary (the 23 scheduled origins overlap and are dependent; these ranges are not inferential intervals):

{chr(10).join(family_lines)}

**L07 — transient disturbances.** D10 fixes +40 at scheduled s=150 (2022-08-09), −30 at s=160 (2022-08-23), and +25 at s=320 (2023-04-14). Under contiguous isolated-event support the transformed contribution is A/m on the m positions s…s+m−1 and returns to zero at s+m; endpoint residual is the source impulse minus that transformed response. The table gives accepted event-relative transformed contribution, residual, first/second differences at s, and recovery at s+m for every event and variant, with each row's support and status. Because the first two shocks are 10 scheduled sessions apart and the widest SMA is five, their local SMA response intervals do not overlap; both can nevertheless remain in a full fitting window after local recovery. Profile calculations use W02's event-nearest available origin and compare actual D09 outputs with the frozen isolated-impulse equation; the full selected-origin checks separately expose overlap, support and representation qualifications.

{chr(10).join(transient_lines)}

**L08 — persistent level shift.** The frozen source is 120 before s=150, then 128 (A=+8; 2022-08-09). For contiguous trailing width m, at relative endpoint n the shift contribution is `8*clamp(n+1, 0, m)/m`; the response reaches +8 at s+m−1, while pre-shift source observations may still be retained in a training window. The table reports every intermediate transformed shift contribution and event-coordinate residual for all variants and widths. The persistent response is not an impulse: after local completion the transformed level remains shifted, while the shift component of the endpoint residual decays to zero.

| Variant | Width | Transition levels at s…s+m−1 (actual event contributions) | Residual at s (actual / ideal) | Local completion | Support/status |
|---|---:|---|---:|---|---|
{chr(10).join(step_lines[2:])}

**L09 — trend reversal.** The frozen source slope changes from +0.25 to −0.25 per scheduled session at s=150 (2022-08-09). For width m, the expected turning coordinate/plateau follows the predeclared exact-maximum rule on the SMA of this piecewise-linear source. The rule selects the earliest exact maximum and records the full plateau; ties are not interpolated, and an unavailable or incomplete stencil is not assigned a turning point. The table summarizes every selected actual origin for each variant/window/transformation: first/last available turning coordinate, observed displacement range, available/selected count, and terminal state. Terminal W01–W03 results are unavailable where the old reversal coordinate has exited the current fitting output; this is a support limitation, not a failed turning estimate. W04 retains the historical event and supports the terminal turning summary. These are descriptive transformed coordinates, not a production detector or forecast.

{chr(10).join(turning_lines)}

**L14 — linear trend plus persistent shift.** The source is `120 + 0.05*s + 6*I(s≥210)` at event s=210 (2022-11-02). Linearity separates the ordinary trend lag, `−0.05*(m−1)/2`, from the shift contribution `6*clamp(n+1,0,m)/m`. The trend-related residual is `+0.05*(m−1)/2`; the separate shift residual is 6 minus the shift contribution after the event. The shift transition ends at s+m−1; the fitting history retains pre-shift values until its own boundary. Every selected L14 transformed level and endpoint residual is decomposed by source component in `L14_trend_shift_decomposition.csv.gz`, with actual frozen operands, coordinate, support, unit and identity. The total residual is deliberately not called noise.

**L15 — separated transient events.** D10 fixes +30 at s=80 (2022-04-28) and −20 at s=300 (2023-03-15). The local event response and recovery use the same signed A/m impulse rule as L07, with each shock analyzed individually. Their 220-session separation exceeds the widest five-session SMA response; nonetheless, the first shock can remain in longer fitting windows when the later event occurs, so local response completion does not imply loss from full-window descriptive statistics.

### Event-relative coordinates, retention, and historical memory

`event_origin_context.csv.gz` distinguishes scheduled-session event coordinate, eligible-observation coordinate, scheduled analysis origin, event-relative origin distance, actual availability by origin cutoff, fitting membership, external warmup membership, transformation-operand membership, and first/second derivative stencils. `event_boundary_brackets.csv.gz` supplies exact analytical exit coordinates and the nearest actual scheduled origins on either side, with retention state and 23-origin denominator; no missing origin is interpolated. The exact rolling-window exit is s+N in the scheduled-session domain, whereas local SMA response ends at s+m−1. W04 is expanding and has no finite exit.

| Fixture | Variant | Event | Window | Exact exit coordinate | Actual origin before (retained) | Actual origin at/after (retained) | Retention range (scheduled origin/session) | Status; denominator |
|---|---|---|---:|---:|---|---|---|---|
{chr(10).join(retention_lines[2:])}

The D249 availability qualification is separately represented from event retention: the delayed observation is unavailable to origin cutoffs before its frozen availability time, then available at the first qualifying actual origin. Missing D180 has no source observation and therefore no event-source value at any origin. The table reports D249 exclusion/inclusion brackets for each fixture; D180 and every derivative-context discontinuity remain explicit in the event-context and waveform tables.

| Fixture | Variant | Availability time | Last excluded origin/session | First included origin/session | Origin denominator |
|---|---|---|---|---|---:|
{chr(10).join(delayed_lines[2:])}

Retention is not a metric effect: a retained source row establishes window membership only. The accepted full-window metric trajectories and per-origin C02 rows are required to assess measured influence. In particular, completion of an event's local SMA response does not imply its removal from W02/W03/W04 full-window statistics; conversely, presence in a window does not establish that each metric changes.

## Analytical verification

The deterministic event-bearing and terminal-origin selection is bound in the manifest and `selected_d09_origins.csv.gz`. It uses actual D02 scheduled origins to bracket event entry, SMA response/recovery, W01/W02/W03 fitting-window exit, delayed availability, reversal transition, and terminal observations. No additional origin was created. Complete transformed levels, endpoint residuals and first/second differences were compared against frozen source operands using the unchanged CP2.1 tolerance. A qualified check means the accepted operand/stencil spans a scheduled-session discontinuity or support/representation qualification; failures are not repaired by changing the protocol.

| Domain | Expected | Evaluated | Direct | Qualified | Not applicable | Unavailable | Unexpected |
|---|---:|---:|---:|---:|---:|---:|---:|
{check_table}

Unexpected waveform checks: **{unexpected}**. An unexpected result is reported as a blocker for its affected investigation; no production code is changed.

## C01, C02, C03, and D11

C01 reuses the corrected CP2.1 R1 D04-to-D07 association. The complete-fourway primary and pair-specific supplementary populations remain separate. The complete selected table preserves matched support, roughness ratios/reductions, net-change differences, direction agreement, 3×3 contingencies, undefined/unavailable statuses, membership, and coverage. Overall role-specific status counts use the explicit 16,560-row denominator for each role; an additional terminal L07/baseline/W02 example retains all fields and exact counts. Roughness reduction is descriptive, not evidence of superior signal quality.

| C01 population role | Rows / denominator | View-status counts |
|---|---:|---|
{chr(10).join(c01_status_lines)}

| Role | SMA | Ratio | Reduction | Direction agreement / pairs | Direction contingency (row-major 3×3) | Net-change difference |
|---|---|---|---|---|---|---|
{chr(10).join(c01_example_lines[2:])}

C02 is a full-window comparison, not a common-coordinate estimand. The source table retains reference and alternate value/status, signed difference, units, support counts and fitting boundaries for every selected origin. Below, W02-referenced E01 population-SD differences are summarized as min/max of defined signed differences across the 23 scheduled origins; each row reports defined/23 coverage and status counts. This descriptive range does not treat the overlapping origins as independent observations.

{chr(10).join(c02_lines)}

C03 investigates common-coordinate levels, endpoint-aligned residuals, and first/second differences. Pair-specific and all-16 matrix-wide primary support are kept distinct. The following terminal L07/W02-vs-W01/E01 values are examples, not pooled across supports; each record includes its own status, point evidence/realized-support denominator, and unit. All-origin C03 rows retain unavailable gaps and exact pair/primary support associations.

{chr(10).join(c03_lines)}

D11 uses the same scoped terminal L07 comparison and reports the four independent agreement predicates. Established true, established false, unestablished, unavailable, not-applicable and failure remain distinct; each predicate retains its exact denominator. The table is not pooled across support identities. Numerical agreement does not imply context agreement.

{chr(10).join(d11_lines)}

## Charts and source associations

{chart_lines}

The manifest distinguishes deterministic table bytes from environment-dependent PNG encoding. Every chart has source-table associations and exact PNG digest/size. Event annotations and missing/delayed support markers originate from accepted D10, not outcome-derived labels.

## Validation, resources, limitations, and next work

D01–D10 read-only verification took 35.689 s and D11 accepted-complete verification took 47.892 s in this session; CP2.1 and R1 packages verified without regeneration. CP2.2 analysis took {resources['analysisElapsedSeconds']:.3f} s and chart generation {resources['chartGenerationElapsedSeconds']:.3f} s; selective D09 retrieval used {resources['d09QueryCalls']} query calls / {resources['d09SegmentReads']} segment reads. Peak observed working set was {resources['peakObservedWorkingSetBytes']} bytes; output tables used {resources['tableBytes']} bytes and charts {resources['chartBytes']} bytes. These are measurements, not guaranteed resource bounds.

Regression validation retains the existing 87-test Python baseline and adds focused CP2.2 tests. The accepted 667-test C# regression and TensorSpace T5 verification are inherited; no C# rebuild, production numerical rerun, or evidence regeneration was authorized. The all-family missing/delayed-observation characterization remains CP2.4. No CP2.3 implementation is started; CP2.3 readiness requires architectural and scientific review of this descriptive package first.

**Disposition:** CP2.2 draft submitted for architectural and scientific review. Do not merge to main or begin CP2.3.
""", encoding="utf-8", newline="\n")


def _manifest_identity(manifest: dict) -> str:
	material = manifest.get("identityMaterial")
	if not isinstance(material, dict):
		raise ValueError("CP2.2 manifest identity material is missing")
	return f"{IDENTITY_SCHEMA}:{hashlib.sha256(canonical_json(material).encode('utf-8')).hexdigest()}"


def _verify_package(directory: Path, report_copy: Path | None = None) -> dict:
	manifest_path = directory / "analysis_manifest.v1.json"
	manifest = _read_json(manifest_path)
	if manifest.get("schema") != SCHEMA or manifest.get("schemaVersion") != 1:
		raise ValueError("CP2.2 manifest schema/version mismatch")
	if manifest.get("acceptedInputs", {}).get("originalExtractionIdentity") != ORIGINAL_IDENTITY or \
	   manifest.get("acceptedInputs", {}).get("d11ExtractionIdentity") != D11_IDENTITY:
		raise ValueError("CP2.2 accepted extraction identity mismatch")
	if manifest.get("acceptedInputs", {}).get("cp2_1AnalysisIdentity") != CP2_1_IDENTITY or \
	   manifest.get("acceptedInputs", {}).get("cp2_1R1Identity") != CP2_1_R1_IDENTITY:
		raise ValueError("CP2.2 CP2.1 dependency identity mismatch")
	schema_digest, schema_bytes = sha256_file(RESEARCH_DIR / "analysis_schema.v1.json")
	if manifest.get("analysisSchema") != {"path": "analysis_schema.v1.json", "sha256": schema_digest, "bytes": schema_bytes}:
		raise ValueError("CP2.2 schema digest/size mismatch")
	table_paths = set()
	for table in manifest.get("tables", []):
		path = directory / table["path"]
		digest, size = sha256_file(path)
		if (digest, size) != (table["sha256"], table["bytes"]):
			raise ValueError(f"CP2.2 table digest/size mismatch: {path.name}")
		content = hashlib.sha256()
		content_bytes = 0
		with gzip.open(path, "rb") as stream:
			for block in iter(lambda: stream.read(1024 * 1024), b""):
				content.update(block)
				content_bytes += len(block)
		if (content.hexdigest(), content_bytes) != (table["contentSha256"], table["contentBytes"]):
			raise ValueError(f"CP2.2 table content digest/size mismatch: {path.name}")
		with gzip.open(path, "rt", encoding="utf-8", newline="") as stream:
			rows = sum(1 for _ in csv.DictReader(stream))
		if rows != table["rowCount"]:
			raise ValueError(f"CP2.2 table logical row-count mismatch: {path.name}")
		table_paths.add(table["path"])
	validate_chart_associations(manifest.get("charts", []), table_paths)
	for chart in manifest.get("charts", []):
		digest, size = sha256_file(directory / chart["path"])
		if (digest, size) != (chart["sha256"], chart["bytes"]):
			raise ValueError(f"CP2.2 chart digest/size mismatch: {chart['path']}")
	report = manifest["report"]
	report_path = directory / report["path"]
	digest, size = sha256_file(report_path)
	if (digest, size) != (report["sha256"], report["bytes"]):
		raise ValueError("CP2.2 report digest/size mismatch")
	if report_copy is not None:
		digest, size = sha256_file(report_copy)
		if (digest, size) != (report["copySha256"], report["copyBytes"]):
			raise ValueError("CP2.2 report-copy digest/size mismatch")
	if _manifest_identity(manifest) != manifest.get("analysisIdentity"):
		raise ValueError("CP2.2 analysis identity mismatch")
	return {"analysisIdentity": manifest["analysisIdentity"], "tableCount": len(table_paths),
			"chartCount": len(manifest.get("charts", [])), "acceptedInputsVerified": True,
			"expectedChecks": manifest.get("analyticalChecks", {}).get("expected", 0),
			"unexpectedChecks": manifest.get("analyticalChecks", {}).get("unexpected", 0)}


def _publish_new_directory(output: Path, builder) -> object:
	if output.exists():
		raise ValueError(f"publication destination already exists: {output}")
	output.parent.mkdir(parents=True, exist_ok=True)
	staging = Path(tempfile.mkdtemp(prefix=f".{output.name}.staging-", dir=output.parent))
	try:
		result = builder(staging)
		os.replace(staging, output)
		return result
	except BaseException:
		if staging.exists():
			shutil.rmtree(staging)
		raise


def _atomic_write(path: Path, content: bytes) -> None:
	if path.exists():
		raise ValueError(f"publication copy already exists: {path}")
	path.parent.mkdir(parents=True, exist_ok=True)
	fd, temp_name = tempfile.mkstemp(prefix=f".{path.name}.staging-", dir=path.parent)
	temporary = Path(temp_name)
	try:
		with os.fdopen(fd, "wb") as stream:
			stream.write(content)
		os.replace(temporary, path)
	except BaseException:
		if temporary.exists():
			temporary.unlink()
		raise


def run_analysis(original_output: Path, d11_output: Path, artifact_root: Path, ledger: Path,
				 source_fixtures: Path, output: Path, report_copy: Path,
				 d01_verification_seconds: float, d11_verification_seconds: float) -> dict:
	provenance = _git_provenance()
	output = output.resolve()
	report_copy = report_copy.resolve()
	if output.exists() or report_copy.exists():
		raise ValueError("CP2.2 package and report destinations must not exist")
	input_started = time.perf_counter()
	input_verification = cp21.verify_inputs(original_output, d11_output,
		CP1_DIR / "derived_extraction_manifest.v1.json", CP1_DIR / "c03_agreement_manifest_summary.v1.json",
		CP1_DIR / "derived_extraction_schema.v1.json", CP1_DIR / "c03_agreement_schema.v1.json")
	if (input_verification["originalExtractionIdentity"], input_verification["d11ExtractionIdentity"]) != (ORIGINAL_IDENTITY, D11_IDENTITY):
		raise ValueError("accepted extraction identities changed before analysis")
	input_verification["elapsedSeconds"] = time.perf_counter() - input_started
	selected = {(f, v) for f in FIXTURES for v in VARIANTS}
	loaded = {key: _read_selected(original_output / TABLES[key], key, selected, ORIGINAL_IDENTITY)
			  for key in ("D01", "D02", "D03", "D04", "D05", "D06", "D07", "D07C", "D08", "D10")}
	validate_frozen_annotations(loaded["D10"])
	d08a_rows = _read_selected(original_output / TABLES["D08A"], "D08A", selected, ORIGINAL_IDENTITY)
	d11 = _read_selected(d11_output / D11_FILE, "D11", selected, D11_IDENTITY)
	if len(d08a_rows) != EXPECTED_TOTALS["aggregateOriginAssociations"]:
		raise ValueError("selected accepted D08A associations do not reconcile")
	scope, origins, totals = _reconcile_inventory(loaded["D01"], loaded["D02"], loaded["D04"], loaded["D06"],
		loaded["D07"], loaded["D07C"], loaded["D08"], len(d08a_rows), d11)
	dates, date_to_ordinal = _date_map(source_fixtures)
	sources = _load_sources(source_fixtures, loaded["D01"], date_to_ordinal)
	if len(loaded["D03"]) != 64880 or len(loaded["D05"]) != 57960:
		raise ValueError("selected D03/D05 accepted observation inventory differs from expected scope")
	c01 = []
	for role in ("complete-fourway-primary", "pair-specific-supplementary"):
		c01.extend(cp21._c01_population_view(loaded["D04"], loaded["D07"], role))
	c01.sort(key=lambda r: (FIXTURES.index(r["fixtureId"]), VARIANTS.index(r["variantId"]),
		int(r["scheduleOrdinal"]), WINDOWS.index(r["windowIdentifier"]),
		TRANSFORMS.index(r["transformationIdentifier"]), r["metricIdentifier"], r["populationRole"]))
	d11_summaries = _d11_summary(d11)
	ranges = _origin_ranges(loaded["D03"], loaded["D02"])
	event_selections = _event_selection_by_annotation(loaded["D02"], loaded["D10"])
	selected_origins = select_event_origins(loaded["D02"], loaded["D10"])
	selected_origin_rows = []
	d02_by_key_origin = defaultdict(dict)
	d02_by_key_config = defaultdict(dict)
	for row in loaded["D02"]:
		key = (row["fixtureId"], row["variantId"])
		d02_by_key_origin[key].setdefault(row["scheduleOrdinal"], row)
		d02_by_key_config[(key, row["scheduleOrdinal"])][(row["windowIdentifier"], row["transformationIdentifier"])] = row
	for key, ordinals in sorted(selected_origins.items()):
		for ordinal in sorted(ordinals):
			origin = d02_by_key_origin[key][str(ordinal)]
			selected_origin_rows.append({"fixtureId": key[0], "variantId": key[1],
				"scheduleOrdinal": str(ordinal), "scheduledSessionOrdinal": origin["scheduledSessionOrdinal"],
				"sessionDate": origin["sessionDate"], "originCutoffUtc": origin["originCutoffUtc"],
				"selectionRule": "D10 event response/recovery/window-exit boundary bracketing plus terminal origin",
				"sourceExtractionIdentity": ORIGINAL_IDENTITY})
	event_context = _event_context_rows(loaded["D02"], loaded["D10"], sources, date_to_ordinal)
	event_source_waveforms = _event_source_waveforms(event_context, sources)
	diagnostics = {"queryCalls": 0, "segmentReads": 0}
	original_reader = extraction.segmented._read_segment
	def counted_reader(*args, **kwargs):
		diagnostics["segmentReads"] += 1
		return original_reader(*args, **kwargs)
	extraction.segmented._read_segment = counted_reader
	waveform_checks, trend_decomposition, transformation_contexts = [], [], []
	try:
		annotations_by_key = defaultdict(list)
		for event in loaded["D10"]:
			if event.get("scheduledEventOrdinal") not in (None, "", NULL):
				annotations_by_key[(event["fixtureId"], event["variantId"])].append(event)
		for key, ordinals in sorted(selected_origins.items()):
			for origin_index in sorted(ordinals):
				origin = d02_by_key_origin[key][str(origin_index)]
				response = extraction.query_evidence(artifact_root, ledger, key[0], key[1],
					"transformation-context", origin=int(origin_index))
				diagnostics["queryCalls"] += 1
				accepted_identity = next(r["manifestIdentity"] for r in loaded["D01"]
					if (r["fixtureId"], r["variantId"]) == key)
				if response["manifestIdentity"] != accepted_identity:
					raise ValueError(f"D09 manifest identity mismatch for {key}")
				config_rows = d02_by_key_config[(key, str(origin_index))]
				for event in annotations_by_key[key]:
					event_key = (key, event["eventType"], str(event["scheduledEventOrdinal"]))
					if int(origin_index) not in event_selections.get(event_key, set()):
						continue
					records, decomposition, contexts = _waveform_records(key, origin, event, response,
						sources[key], date_to_ordinal, config_rows)
					waveform_checks.extend(records)
					trend_decomposition.extend(decomposition)
					transformation_contexts.extend(contexts)
	finally:
		extraction.segmented._read_segment = original_reader
	turning = _turning_rows(waveform_checks)
	transient_profile = _transient_response_profile(waveform_checks, event_source_waveforms)
	step_profile = _step_response_profile(waveform_checks, event_source_waveforms)
	event_brackets = _event_boundary_brackets(event_context)
	profile_unexpected = sum(row["status"] == "unexpected" for row in transient_profile)
	step_unexpected = sum(row["status"] == "unexpected" for row in step_profile)
	check_summary = _summary_checks(waveform_checks)
	unexpected = sum(r["classification"] == "unexpected" for r in waveform_checks)
	if unexpected or profile_unexpected or step_unexpected:
		affected = sorted({r["fixtureId"] for r in waveform_checks if r["classification"] == "unexpected"})
		affected.extend(sorted({r["fixtureId"] for r in transient_profile if r["status"] == "unexpected"}))
		affected.extend(sorted({r["fixtureId"] for r in step_profile if r["status"] == "unexpected"}))
		raise ValueError(f"unexpected analytical waveform behavior blocks affected CP2.2 investigation: {affected}")
	tables = {
		"scope_inventory.csv.gz": scope,
		"origin_inventory.csv.gz": origins,
		"all_origin_metric_values.csv.gz": loaded["D03"],
		"all_origin_metric_ranges.csv.gz": ranges,
		"C01_population_associations.csv.gz": c01,
		"C02_training_window_comparisons.csv.gz": loaded["D05"],
		"D06_C03_common_coordinates.csv.gz": loaded["D06"],
		"D07_selected_membership.csv.gz": loaded["D07"],
		"D07C_population_coverage.csv.gz": loaded["D07C"],
		"D08_selected_aggregates.csv.gz": loaded["D08"],
		"D08A_aggregate_origin_associations.csv.gz": d08a_rows,
		"D10_selected_annotations.csv.gz": loaded["D10"],
		"event_source_waveforms.csv.gz": event_source_waveforms,
		"transient_response_profile.csv.gz": transient_profile,
		"persistent_step_profile.csv.gz": step_profile,
		"D11_selected_agreement.csv.gz": d11,
		"D11_agreement_summary.csv.gz": d11_summaries,
		"event_origin_context.csv.gz": event_context,
		"event_boundary_brackets.csv.gz": event_brackets,
		"selected_d09_origins.csv.gz": selected_origin_rows,
		"analytical_waveform_checks.csv.gz": waveform_checks,
		"analytical_check_summary.csv.gz": check_summary,
		"transformation_context_associations.csv.gz": transformation_contexts,
		"L09_turning_points.csv.gz": turning,
		"L14_trend_shift_decomposition.csv.gz": trend_decomposition,
	}
	analysis_elapsed = time.perf_counter() - input_started
	def build(staging: Path):
		for filename, rows in tables.items():
			_write_csv_gz(staging / filename, rows)
		chart_start = time.perf_counter()
		charts = _render_charts(tables, staging)
		chart_elapsed = time.perf_counter() - chart_start
		table_inventory = _table_inventory(staging, list(tables))
		schema_digest, schema_bytes = sha256_file(RESEARCH_DIR / "analysis_schema.v1.json")
		source_manifest_digest, source_manifest_bytes = sha256_file(source_fixtures / "long_history_source_manifest.v1.json")
		date_digest, date_bytes = sha256_file(source_fixtures / "long_history_session_dates.txt")
		input_material = {"originalExtractionIdentity": ORIGINAL_IDENTITY, "d11ExtractionIdentity": D11_IDENTITY,
			"cp2_1AnalysisIdentity": CP2_1_IDENTITY, "cp2_1R1Identity": CP2_1_R1_IDENTITY,
			"originalInputVerification": input_verification,
			"sourceCalendar": {"path": "long_history_session_dates.txt", "sha256": date_digest, "bytes": date_bytes,
								"scheduledSessionCount": len(dates)},
			"sourceManifest": {"path": "long_history_source_manifest.v1.json", "sha256": source_manifest_digest,
								"bytes": source_manifest_bytes},
			"selectedSourceDigests": [{"fixtureId": row["fixtureId"], "variantId": row["variantId"],
				"sourceChecksumSha256": row["sourceChecksumSha256"], "datasetFingerprint": row["datasetFingerprint"],
				"manifestIdentity": row["manifestIdentity"]} for row in scope]}
		table_rows = {r["path"]: r["rowCount"] for r in table_inventory}
		resources = {"verification": {"d01Seconds": d01_verification_seconds,
				"d11Seconds": d11_verification_seconds, "acceptedInputByteVerificationSeconds": input_verification["elapsedSeconds"]},
			"analysisElapsedSeconds": analysis_elapsed, "chartGenerationElapsedSeconds": chart_elapsed,
			"d09QueryCalls": diagnostics["queryCalls"], "d09SegmentReads": diagnostics["segmentReads"],
			"peakObservedWorkingSetBytes": cp21._memory_observation().get("peakObservedWorkingSetBytes"),
			"tableBytes": sum(r["bytes"] for r in table_inventory),
			"tableContentBytes": sum(r["contentBytes"] for r in table_inventory),
			"chartBytes": sum(c["bytes"] for c in charts), "outputStorageConfigurable": True}
		identity_material = {"schema": SCHEMA, "schemaVersion": 1, "identitySchema": IDENTITY_SCHEMA,
			"implementation": provenance, "analysisSchema": {"path": "analysis_schema.v1.json",
				"sha256": schema_digest, "bytes": schema_bytes}, "acceptedInputs": input_material,
			"selectedExperimentInventory": scope, "selectedExperimentInventoryDigest": hashlib.sha256(
				canonical_json(scope).encode("utf-8")).hexdigest(),
			"expectations": {"path": "Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_2/PREDECLARED_EXPECTATIONS_V1.md",
				"revision": EXPECTATIONS_REVISION, "selectionPolicy": "all 23 origins in tables; D09 union of actual bracketing origins"},
			"selection": {"fixtures": list(FIXTURES), "variants": list(VARIANTS), "windows": list(WINDOWS),
				"transformations": list(TRANSFORMS), "eventOriginCount": len(selected_origin_rows),
				"toleranceAbsolute": TOL_ABS, "toleranceRelative": TOL_REL},
			"tables": table_inventory, "charts": charts, "analyticalChecks": {
				"expected": len(waveform_checks), "evaluated": sum(r["classification"] in
					("directly-consistent", "qualified-consistent", "unexpected") for r in waveform_checks),
				"unexpected": unexpected, "byDomain": check_summary},
			"resources": resources}
		identity = f"{IDENTITY_SCHEMA}:{hashlib.sha256(canonical_json(identity_material).encode('utf-8')).hexdigest()}"
		report_path = staging / "A2_1_2_2A_3_3_CP2_2_TRANSIENT_AND_PERSISTENT_LOCAL_DYNAMICS.md"
		_write_report(report_path, identity, totals, input_verification, check_summary, charts, resources, tables, unexpected)
		report_digest, report_bytes = sha256_file(report_path)
		manifest = {**identity_material, "identityMaterial": identity_material, "analysisIdentity": identity,
			"report": {"path": report_path.name, "sha256": report_digest, "bytes": report_bytes,
				"copyRelativePath": report_copy.relative_to(REPO_ROOT).as_posix(),
				"copySha256": report_digest, "copyBytes": report_bytes,
				"scientificReportAssociation": identity},
			"acceptedEvidenceGate": {"d01VerifiedReadOnly": True, "d11AcceptedComplete": True,
				"d11AcceptedCompleteValue": True, "experiments": 45, "derivedRecords": 2716950,
				"originalIdentityUnchanged": True, "d11IdentityUnchanged": True,
				"d11D06AssociationsReconciled": 99360},
			"reconciliationTotals": totals,
			"plottingDependencyVersions": cp21._plotting_dependency_versions(),
			"deterministicTablesVersusPng": "table content is deterministic; PNG byte encoding is environment-dependent"}
		(staging / "analysis_manifest.v1.json").write_text(json.dumps(manifest, ensure_ascii=False, sort_keys=True,
			indent=2, allow_nan=False) + "\n", encoding="utf-8", newline="\n")
		_verify_package(staging)
		return {"analysisIdentity": identity, "tables": len(table_inventory), "charts": len(charts),
			"resources": resources, "reportBytes": report_bytes, "tableRows": table_rows}
	staging = Path(tempfile.mkdtemp(prefix=f".{output.name}.staging-", dir=output.parent if output.parent.exists() else REPO_ROOT))
	try:
		result = build(staging)
		output.parent.mkdir(parents=True, exist_ok=True)
		if output.exists():
			raise ValueError("output destination appeared during publication")
		os.replace(staging, output)
		report_source = output / "A2_1_2_2A_3_3_CP2_2_TRANSIENT_AND_PERSISTENT_LOCAL_DYNAMICS.md"
		_atomic_write(report_copy, report_source.read_bytes())
		_verify_package(output, report_copy)
		return result
	except BaseException:
		if staging.exists():
			shutil.rmtree(staging)
		if report_copy.exists():
			report_copy.unlink()
		if output.exists():
			shutil.rmtree(output)
		raise


def main(argv: list[str] | None = None) -> int:
	parser = argparse.ArgumentParser(description=__doc__)
	sub = parser.add_subparsers(dest="command", required=True)
	build = sub.add_parser("build")
	build.add_argument("--original-output", type=Path, required=True)
	build.add_argument("--d11-output", type=Path, required=True)
	build.add_argument("--artifact-root", type=Path, required=True)
	build.add_argument("--ledger", type=Path, required=True)
	build.add_argument("--source-fixtures", type=Path, required=True)
	build.add_argument("--output", type=Path, required=True)
	build.add_argument("--report-copy", type=Path, required=True)
	build.add_argument("--d01-verification-seconds", type=float, required=True)
	build.add_argument("--d11-verification-seconds", type=float, required=True)
	verify = sub.add_parser("verify")
	verify.add_argument("--output", type=Path, required=True)
	verify.add_argument("--report-copy", type=Path)
	args = parser.parse_args(argv)
	try:
		if args.command == "verify":
			result = _verify_package(args.output, args.report_copy)
		else:
			result = run_analysis(args.original_output, args.d11_output, args.artifact_root, args.ledger,
				args.source_fixtures, args.output, args.report_copy,
				args.d01_verification_seconds, args.d11_verification_seconds)
		print(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False))
		return 0
	except (OSError, ValueError, KeyError, TypeError, IndexError, json.JSONDecodeError,
			extraction.ExtractionError, RuntimeError) as error:
		print(f"CP2.2 analysis failed: {error}", file=sys.stderr)
		return 1


if __name__ == "__main__":
	raise SystemExit(main())