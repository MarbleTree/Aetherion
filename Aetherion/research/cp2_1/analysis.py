#!/usr/bin/env python3
"""Research-only descriptive analysis of accepted CP2.1 evidence."""

from __future__ import annotations

import argparse
import csv
import ctypes
import gzip
import hashlib
import importlib.metadata
import io
import json
import math
import os
import platform
import shutil
import struct
import subprocess
import sys
import tempfile
import time
from collections import Counter, defaultdict
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[3]
SCRIPT_DIR = REPO_ROOT / "Aetherion" / "scripts"
sys.path.insert(0, str(SCRIPT_DIR))
import a2_1_2_2a_3_3_extraction as extraction

ANALYSIS_SCHEMA = "aetherion.a2.long-history-cp2-1-analysis-manifest.v1"
ANALYSIS_IDENTITY_SCHEMA = "aetherion.a2.long-history-cp2-1-analysis.v1"
EXPECTED_ORIGINAL_IDENTITY = (
	"aetherion.a2.long-history-scientific-extraction.v1:"
	"99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118")
EXPECTED_D11_IDENTITY = (
	"aetherion.a2.long-history-c03-agreement-extraction.v1:"
	"a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d")
EXPECTED_DATE_LIST_SHA256 = "9bc40a62507b6cccd2afbcf47d6018ab847da653c43a2be2eef9fb9ea37463e6"
FIXTURES = tuple(f"L{i:02}" for i in range(1, 7))
VARIANTS = ("baseline", "compressed-d180", "delayed-d249")
WINDOWS = ("W01", "W02", "W03", "W04")
TRANSFORMS = ("E01", "E02", "E03", "E04")
TRANSFORM_WIDTHS = {"E01": 1, "E02": 2, "E03": 3, "E04": 5}
TERMINAL_CANDIDATE = 22
NULL = r"\N"
METRIC_MEAN = "aetherion.descriptive.signal.mean.v1"
METRIC_SD = "aetherion.descriptive.signal.standard-deviation.population.v1"
METRIC_RMS_D1 = "aetherion.descriptive.signal.rms-first-difference.v1"
METRIC_RMS_D2 = "aetherion.descriptive.signal.rms-second-difference.v1"
METRIC_RESIDUAL_RMS = "aetherion.descriptive.residual.rms.v1"
METRIC_NET_CHANGE = "aetherion.descriptive.signal.net-change.v1"
METRIC_C01_RATIO = "aetherion.descriptive.comparison.roughness-ratio.v1"
METRIC_C01_REDUCTION = "aetherion.descriptive.comparison.roughness-reduction.v1"
METRIC_C01_DIRECTION = "aetherion.descriptive.comparison.first-difference-direction-agreement.v1"
METRIC_C01_NET_CHANGE = "aetherion.descriptive.comparison.net-change-difference.v1"
METRIC_C02_SD = METRIC_SD
METRIC_C03_MEAN_DIFFERENCE = "aetherion.descriptive.window-sensitivity.common-coordinate.mean-signed-difference.v1"
DOMAIN_ORDER = ("Levels", "EndpointAlignedResiduals", "FirstDifferences", "SecondDifferences")
ROLE_ORDER = ("matrix-wide-primary-all-16", "pair-specific-supplementary")
WINDOW_COLORS = {"W01": "#1f77b4", "W02": "#ff7f0e", "W03": "#2ca02c", "W04": "#d62728"}
TRANSFORM_STYLES = {"E01": "-", "E02": "--", "E03": "-.", "E04": ":"}
VARIANT_STYLES = {"baseline": "-", "compressed-d180": "--", "delayed-d249": ":"}


def canonical_json(value: object) -> str:
	return json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(",", ":"), allow_nan=False)


def sha256_file(path: Path) -> tuple[str, int]:
	digest = hashlib.sha256()
	size = 0
	with path.open("rb") as stream:
		while True:
			block = stream.read(1024 * 1024)
			if not block:
				break
			digest.update(block)
			size += len(block)
	return digest.hexdigest(), size


def accepted_float(value_json: str, status: str) -> float | None:
	"""Return a drawable finite scalar only for accepted available/defined values."""
	if status not in ("Available", "Defined") or value_json in (NULL, "", None):
		return None
	item = json.loads(value_json)
	if not isinstance(item, dict) or item.get("value") in (None, NULL):
		return None
	value = float(item["value"])
	if not math.isfinite(value):
		raise ValueError("accepted evidence contains a non-finite value")
	return value


def json_scalar(value_json: str) -> float | None:
	if value_json in (NULL, "", None):
		return None
	item = json.loads(value_json)
	if not isinstance(item, dict) or item.get("value") in (None, NULL):
		return None
	value = float(item["value"])
	if not math.isfinite(value):
		raise ValueError("accepted evidence contains a non-finite value")
	return value


def sma_value(values: list[float], width: int) -> float:
	if width < 1 or len(values) < width:
		raise ValueError("SMA control requires a positive width and complete support")
	return math.fsum(values[-width:]) / width


def linear_sma_level(a: float, slope: float, endpoint: float, width: int) -> float:
	if width < 1:
		raise ValueError("SMA width must be positive")
	return a + slope * endpoint - slope * (width - 1) / 2.0


def alternating_sma_level(center: float, amplitude: float, endpoint_ordinal: int, width: int) -> float:
	if width < 1:
		raise ValueError("SMA width must be positive")
	coefficient = (1.0 if width % 2 else 0.0) / width
	return center + amplitude * ((-1.0) ** endpoint_ordinal) * coefficient


def frequency_response(period: float, width: int) -> tuple[float, float]:
	"""Return ideal trailing-SMA amplitude gain and phase delay (radians)."""
	if period <= 0 or width < 1:
		raise ValueError("period and width must be positive")
	omega = 2.0 * math.pi / period
	denominator = width * math.sin(omega / 2.0)
	if abs(denominator) < 1e-15:
		gain = 1.0
	else:
		gain = abs(math.sin(width * omega / 2.0) / denominator)
	phase = -omega * (width - 1) / 2.0
	return gain, phase


def _read_json(path: Path) -> dict:
	with path.open("r", encoding="utf-8") as stream:
		value = json.load(stream)
	if not isinstance(value, dict):
		raise ValueError(f"expected JSON object: {path.name}")
	return value


def _assert_digest(path: Path, expected_digest: str, expected_bytes: int | None = None) -> dict:
	if not path.is_file() or path.is_symlink():
		raise ValueError(f"accepted evidence file is missing or unsafe: {path.name}")
	digest, size = sha256_file(path)
	if digest != expected_digest or (expected_bytes is not None and size != expected_bytes):
		raise ValueError(f"accepted evidence digest/size mismatch: {path.name}")
	return {"path": path.name, "sha256": digest, "bytes": size}


def _verify_schema_associations(compact: dict, d11_summary: dict,
								committed_schema_path: Path, d11_schema_path: Path) -> tuple[str, str]:
	original_schema_digest, _ = sha256_file(committed_schema_path)
	d11_schema_digest, _ = sha256_file(d11_schema_path)
	if original_schema_digest != extraction.COMMITTED_SCHEMA_SHA256:
		raise ValueError("committed D01-D10 schema digest mismatch")
	if d11_schema_digest != extraction.C03_COMMITTED_SCHEMA_SHA256:
		raise ValueError("committed D11 schema digest mismatch")
	if extraction._validate_schema() != compact.get("schemaSha256"):
		raise ValueError("D01-D10 compact manifest historical schema association mismatch")
	if compact.get("schemaSha256") != extraction.HISTORICAL_SCHEMA_SHA256:
		raise ValueError("D01-D10 compact manifest schema provenance mismatch")
	if extraction._validate_c03_schema() != d11_summary.get("schemaIdentity", {}).get("schemaSha256"):
		raise ValueError("D11 compact manifest historical schema association mismatch")
	if d11_summary.get("schemaIdentity", {}).get("schemaSha256") != extraction.C03_ACCEPTED_SCHEMA_SHA256:
		raise ValueError("D11 compact manifest schema provenance mismatch")
	return original_schema_digest, d11_schema_digest


def verify_inputs(original_output: Path, d11_output: Path, compact_manifest_path: Path,
				  d11_summary_path: Path, committed_schema_path: Path,
				  d11_schema_path: Path) -> dict:
	"""Verify every original and D11 dataset byte against accepted committed summaries."""
	started = time.perf_counter()
	compact = _read_json(compact_manifest_path)
	d11_summary = _read_json(d11_summary_path)
	if compact.get("extractionIdentity") != EXPECTED_ORIGINAL_IDENTITY:
		raise ValueError("committed D01-D10 extraction identity is not the accepted identity")
	if d11_summary.get("agreementExtractionIdentity") != EXPECTED_D11_IDENTITY:
		raise ValueError("committed D11 identity is not the accepted-complete identity")
	original_schema_digest, d11_schema_digest = _verify_schema_associations(
		compact, d11_summary, committed_schema_path, d11_schema_path)
	if d11_summary.get("originalCp1Extraction", {}).get("identity") != EXPECTED_ORIGINAL_IDENTITY:
		raise ValueError("D11 does not bind the accepted original extraction")

	original_manifest = original_output / "extraction_manifest.v1.json"
	original_report = original_output / "extraction_report.v1.json"
	external_manifest = compact["acceptedInput"]["fullExternalManifestSha256"]
	external_manifest_bytes = compact["acceptedInput"]["fullExternalManifestBytes"]
	bound_files = [
		_assert_digest(original_manifest, external_manifest, external_manifest_bytes),
		_assert_digest(original_report, compact["fullExternalReport"]["sha256"],
					   compact["fullExternalReport"]["bytes"]),
	]
	dataset_inputs = []
	for item in compact.get("outputs", []):
		dataset_inputs.append(_assert_digest(original_output / item["path"], item["sha256"], item["bytes"]))
	if len(dataset_inputs) != 11:
		raise ValueError("accepted D01-D10 inventory does not contain 11 datasets")

	d11_manifest = d11_output / "c03_agreement_manifest.v1.json"
	d11_report = d11_output / "c03_agreement_report.v1.json"
	external_d11_manifest = d11_summary["externalManifest"]
	external_d11_report = d11_summary["externalReport"]
	bound_files.extend([
		_assert_digest(d11_manifest, external_d11_manifest["sha256"], external_d11_manifest["bytes"]),
		_assert_digest(d11_report, external_d11_report["sha256"], external_d11_report["bytes"]),
	])
	d11_files = []
	for item in d11_summary.get("outputFiles", []):
		d11_files.append(_assert_digest(d11_output / item["path"], item["sha256"], item["bytes"]))
	if len(d11_files) != 1 or d11_files[0]["path"] != "D11_c03_agreement_predicates.csv":
		raise ValueError("accepted D11 dataset inventory is malformed")
	return {
		"elapsedSeconds": time.perf_counter() - started,
		"originalExtractionIdentity": EXPECTED_ORIGINAL_IDENTITY,
		"d11ExtractionIdentity": EXPECTED_D11_IDENTITY,
		"originalManifestSha256": external_manifest,
		"originalReportSha256": compact["fullExternalReport"]["sha256"],
		"d11ExternalManifestSha256": external_d11_manifest["sha256"],
		"d11ExternalReportSha256": external_d11_report["sha256"],
		"originalSchemaSha256": original_schema_digest,
		"d11SchemaSha256": d11_schema_digest,
		"originalDatasets": dataset_inputs,
		"d11Datasets": d11_files,
		"boundReportsAndManifests": bound_files,
	}


def _selected_keys() -> set[tuple[str, str]]:
	return {(fixture, variant) for fixture in FIXTURES for variant in VARIANTS}


def _read_selected_csv(path: Path, dataset_id: str, selected: set[tuple[str, str]], identity: str) -> list[dict]:
	rows = []
	with path.open("r", encoding="utf-8-sig", newline="") as stream:
		reader = csv.DictReader(stream)
		if not reader.fieldnames or "fixtureId" not in reader.fieldnames or "variantId" not in reader.fieldnames:
			raise ValueError(f"unexpected selected dataset header: {path.name}")
		for line_number, row in enumerate(reader, start=2):
			if (row["fixtureId"], row["variantId"]) in selected:
				rows.append({**row, "_sourceDataset": dataset_id,
							 "_sourceRowNumber": str(line_number),
							 "_sourceExtractionIdentity": identity})
	return rows


def _write_csv(path: Path, rows: list[dict], columns: list[str] | None = None) -> None:
	if columns is None:
		columns = list(rows[0]) if rows else []
	if path.name.endswith(".csv.gz"):
		with path.open("wb") as raw_stream:
			with gzip.GzipFile(fileobj=raw_stream, mode="wb", filename="", mtime=0, compresslevel=9) as encoded:
				stream = io.TextIOWrapper(encoded, encoding="utf-8", newline="")
				_write_csv_stream(stream, rows, columns)
				stream.flush()
				stream.detach()
	else:
		with path.open("w", encoding="utf-8", newline="") as stream:
			_write_csv_stream(stream, rows, columns)


def _write_csv_stream(stream, rows: list[dict], columns: list[str]) -> None:
	writer = csv.DictWriter(stream, fieldnames=columns, extrasaction="ignore", lineterminator="\n")
	writer.writeheader()
	for row in rows:
		writer.writerow({key: row.get(key, NULL) if row.get(key) is not None else NULL for key in columns})


def _as_int(value: str) -> int:
	if value in (None, "", NULL):
		raise ValueError("required accepted count is unavailable")
	return int(value)


def _validate_scope_totals(scope_rows: list[dict]) -> dict:
	totals = {
		"experiments": len(scope_rows),
		"scheduledOrigins": sum(int(x["scheduledOrigins"]) for x in scope_rows),
		"configurationSlots": sum(int(x["configurationSlots"]) for x in scope_rows),
		"eligibleConfigurations": sum(int(x["eligibleConfigurations"]) for x in scope_rows),
		"attemptedConfigurations": sum(int(x["attemptedConfigurations"]) for x in scope_rows),
		"successfulConfigurations": sum(int(x["successfulConfigurations"]) for x in scope_rows),
		"ineligibleConfigurations": sum(int(x["ineligibleConfigurations"]) for x in scope_rows),
		"failedConfigurations": sum(int(x["failedConfigurations"]) for x in scope_rows),
		"aggregateRecords": sum(int(x["aggregateRecords"]) for x in scope_rows),
		"aggregateOriginAssociations": sum(int(x["aggregateOriginAssociations"]) for x in scope_rows),
	}
	expected = {"experiments": 18, "scheduledOrigins": 414, "configurationSlots": 6624,
		"eligibleConfigurations": 4866, "attemptedConfigurations": 4866,
		"successfulConfigurations": 4866, "ineligibleConfigurations": 1758,
		"failedConfigurations": 0, "aggregateRecords": 33696,
		"aggregateOriginAssociations": 775008}
	if totals != expected:
		raise ValueError(f"selected inventory totals differ from accepted scope: {totals}")
	return totals


def _validate_origin_configuration_inventory(candidates: list[dict], key: tuple[str, str]) -> None:
	if len(candidates) != 23 * 16 or {int(x["scheduleOrdinal"]) for x in candidates} != set(range(23)):
		raise ValueError(f"D02 origin/configuration inventory is incomplete for {key}")


def _verify_selected_inventory(d01: list[dict], d02: list[dict], d06: list[dict], d07: list[dict],
							   d08: list[dict], d11: list[dict]) -> tuple[list[dict], list[dict], str]:
	expected_keys = _selected_keys()
	if {(row["fixtureId"], row["variantId"]) for row in d01} != expected_keys or len(d01) != 18:
		raise ValueError("selected D01 inventory differs from the exact 18-experiment scope")
	by_experiment = defaultdict(list)
	for row in d02:
		by_experiment[(row["fixtureId"], row["variantId"])].append(row)
	d07_matrix = defaultdict(list)
	for row in d07:
		if row["supportRole"] == "matrix-wide-primary-all-16":
			d07_matrix[(row["fixtureId"], row["variantId"], row["scheduleOrdinal"])].append(row)
	d06_counts = Counter((row["fixtureId"], row["variantId"]) for row in d06)
	d11_counts = Counter((row["fixtureId"], row["variantId"]) for row in d11)
	d06_keys = {(r["fixtureId"], r["variantId"], r["scheduleOrdinal"], r["referenceWindow"],
				 r["alternateWindow"], r["transformationIdentifier"], r["domain"], r["supportRole"],
				 r["populationKey"], r["expectedSupportIdentity"], r["realizedSupportIdentity"],
				 r["expectedSupportCount"], r["realizedSupportCount"]) for r in d06}
	d11_keys = {(r["fixtureId"], r["variantId"], r["scheduleOrdinal"], r["referenceWindow"],
				 r["alternateWindow"], r["transformationIdentifier"], r["comparisonDomain"], r["supportRole"],
				 r["populationKey"], r["expectedSupportIdentity"], r["realizedSupportIdentity"],
				 r["expectedSupportCount"], r["realizedSupportCount"]) for r in d11}
	if d06_keys != d11_keys:
		raise ValueError("selected D11 rows do not reconcile one-for-one with selected D06 records")
	d08_counts = Counter((row["fixtureId"], row["variantId"]) for row in d08)
	scope_rows = []
	origin_rows = []
	inventory_material = []
	for inventory in sorted(d01, key=lambda x: (FIXTURES.index(x["fixtureId"]), VARIANTS.index(x["variantId"]))):
		key = (inventory["fixtureId"], inventory["variantId"])
		candidates = by_experiment[key]
		_validate_origin_configuration_inventory(candidates, key)
		eligible = sum(row["eligibilityStatus"] == "Eligible" for row in candidates)
		attempted = sum(row["executionStatus"] not in ("NotAttemptedPreflightExcluded", NULL, "") for row in candidates)
		successful = sum(row["executionStatus"] == "Succeeded" for row in candidates)
		failed = sum(row["executionStatus"] not in ("Succeeded", "NotAttemptedPreflightExcluded", NULL, "")
					 for row in candidates)
		ineligible = sum(row["eligibilityStatus"] != "Eligible" for row in candidates)
		actual = (23, 23 * 16, eligible, attempted, successful, ineligible, failed)
		accepted = tuple(_as_int(inventory[name]) for name in (
			"scheduledOrigins", "configurationSlots", "eligibleConfigurations", "attemptedConfigurations",
			"successfulConfigurations", "ineligibleConfigurations", "failedConfigurations"))
		if actual != accepted:
			raise ValueError(f"D01 and D02 configuration counts do not reconcile for {key}: {actual} != {accepted}")
		expected_d06 = 23 * 96
		if d06_counts[key] != expected_d06 or d11_counts[key] != expected_d06:
			raise ValueError(f"selected C03/D11 rows do not reconcile for {key}")
		if d08_counts[key] != 1872:
			raise ValueError(f"selected D08 aggregate count does not reconcile for {key}")
		matrix_eligible = 0
		matrix_members = 0
		for ordinal in range(23):
			origin = [row for row in candidates if int(row["scheduleOrdinal"]) == ordinal]
			eligible_count = sum(row["eligibilityStatus"] == "Eligible" for row in origin)
			attempted_count = sum(row["executionStatus"] not in ("NotAttemptedPreflightExcluded", NULL, "") for row in origin)
			succeeded_count = sum(row["executionStatus"] == "Succeeded" for row in origin)
			excluded_count = sum(row["eligibilityStatus"] != "Eligible" for row in origin)
			failed_count = sum(row["executionStatus"] not in ("Succeeded", "NotAttemptedPreflightExcluded", NULL, "")
							   for row in origin)
			membership = d07_matrix[(key[0], key[1], str(ordinal))]
			if len(membership) != 1:
				raise ValueError(f"D07 must have exactly one matrix-wide membership row for {key}/{ordinal}")
			member = membership[0]
			if (member["expectedEligible"] == "true") != (member["realizedMember"] == "true"):
				raise ValueError(f"D07 expected/realized matrix-wide membership differs for {key}/{ordinal}")
			matrix_eligible += member["expectedEligible"] == "true"
			matrix_members += member["realizedMember"] == "true"
			origin_rows.append({
				"fixtureId": key[0], "variantId": key[1], "scheduleOrdinal": str(ordinal),
				"scheduledSessionOrdinal": origin[0]["scheduledSessionOrdinal"],
				"sessionDate": origin[0]["sessionDate"], "eligibleConfigurationCount": str(eligible_count),
				"attemptedConfigurationCount": str(attempted_count),
				"successfulConfigurationCount": str(succeeded_count),
				"ineligibleConfigurationCount": str(excluded_count), "failedConfigurationCount": str(failed_count),
				"complete16Expected": member["expectedEligible"], "complete16Realized": member["realizedMember"],
				"complete16RealizedState": member["realizedState"],
				"complete16ExpectedPopulationIdentity": member["expectedPopulationIdentity"],
				"complete16RealizedPopulationIdentity": member["realizedPopulationIdentity"],
				"D02SourceRows": ";".join(row["_sourceRowNumber"] for row in origin),
				"D07SourceRow": member["_sourceRowNumber"],
				"supportRole": member["supportRole"],
			})
		scope_rows.append({
			"fixtureId": key[0], "variantId": key[1],
			"scheduledOrigins": inventory["scheduledOrigins"], "configurationSlots": inventory["configurationSlots"],
			"eligibleConfigurations": inventory["eligibleConfigurations"],
			"attemptedConfigurations": inventory["attemptedConfigurations"],
			"successfulConfigurations": inventory["successfulConfigurations"],
			"ineligibleConfigurations": inventory["ineligibleConfigurations"],
			"failedConfigurations": inventory["failedConfigurations"],
			"aggregateRecords": inventory["aggregateRecords"],
			"aggregateOriginAssociations": inventory["aggregateOriginAssociations"],
			"D02Rows": str(len(candidates)), "D06Rows": str(d06_counts[key]),
			"D08Rows": str(d08_counts[key]), "D11Rows": str(d11_counts[key]),
			"complete16ExpectedOrigins": str(matrix_eligible), "complete16RealizedOrigins": str(matrix_members),
			"sourceChecksumSha256": inventory["sourceChecksumSha256"],
			"datasetFingerprint": inventory["datasetFingerprint"],
			"manifestIdentity": inventory["manifestIdentity"],
			"_sourceDataset": "D01", "_sourceRowNumber": inventory["_sourceRowNumber"],
			"_sourceExtractionIdentity": EXPECTED_ORIGINAL_IDENTITY,
		})
		inventory_material.append({key_name: inventory[key_name] for key_name in extraction.DATASET_COLUMNS["D01"]})
	_validate_scope_totals(scope_rows)
	inventory_digest = hashlib.sha256(canonical_json(inventory_material).encode("utf-8")).hexdigest()
	return scope_rows, origin_rows, inventory_digest


def _source_filename(fixture: str, variant: str) -> str:
	if variant == "baseline":
		return f"{fixture}.csv"
	if variant not in VARIANTS[1:]:
		raise ValueError(f"unsupported accepted source variant: {variant}")
	return f"{fixture}-{variant}.csv"


def _manifest_identity_map(d01: list[dict]) -> dict[tuple[str, str], str]:
	identities = {(row["fixtureId"], row["variantId"]): row["manifestIdentity"] for row in d01}
	if len(identities) != len(d01) or any(not identity for identity in identities.values()):
		raise ValueError("D01 manifest identities are missing or duplicated")
	return identities


def _memory_observation() -> dict:
	if os.name == "nt":
		class Counters(ctypes.Structure):
			_fields_ = [("cb", ctypes.c_ulong), ("PageFaultCount", ctypes.c_ulong),
						("PeakWorkingSetSize", ctypes.c_size_t), ("WorkingSetSize", ctypes.c_size_t),
						("QuotaPeakPagedPoolUsage", ctypes.c_size_t), ("QuotaPagedPoolUsage", ctypes.c_size_t),
						("QuotaPeakNonPagedPoolUsage", ctypes.c_size_t), ("QuotaNonPagedPoolUsage", ctypes.c_size_t),
						("PagefileUsage", ctypes.c_size_t), ("PeakPagefileUsage", ctypes.c_size_t)]
		counters = Counters()
		counters.cb = ctypes.sizeof(counters)
		psapi = ctypes.WinDLL("psapi", use_last_error=True)
		kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
		kernel32.GetCurrentProcess.restype = ctypes.c_void_p
		psapi.GetProcessMemoryInfo.argtypes = [ctypes.c_void_p, ctypes.POINTER(Counters), ctypes.c_ulong]
		psapi.GetProcessMemoryInfo.restype = ctypes.c_int
		if not psapi.GetProcessMemoryInfo(kernel32.GetCurrentProcess(), ctypes.byref(counters), counters.cb):
			raise OSError(ctypes.get_last_error(), "GetProcessMemoryInfo failed")
		return {"observedWorkingSetBytes": int(counters.WorkingSetSize),
				"peakObservedWorkingSetBytes": int(counters.PeakWorkingSetSize), "measurement": "Windows PSAPI"}
	try:
		import resource
		usage = resource.getrusage(resource.RUSAGE_SELF)
		return {"peakObservedWorkingSetBytes": int(usage.ru_maxrss * 1024), "measurement": "getrusage peak"}
	except ImportError:
		return {"measurement": "unavailable"}


def _value_and_bits(item: object) -> tuple[str, str]:
	if isinstance(item, dict):
		return str(item.get("value", NULL)), str(item.get("bits", NULL))
	return str(item), NULL


def _query_d09(artifact_root: Path, ledger: Path, d01: list[dict], d02: list[dict],
			   date_to_ordinal: dict[str, int]) -> tuple[dict, dict]:
	diagnostics = {"queryCalls": 0, "segmentReads": 0, "queriesByMode": Counter()}
	manifest_identities = _manifest_identity_map(d01)
	saved_reader = extraction.segmented._read_segment
	def counted_reader(*args, **kwargs):
		diagnostics["segmentReads"] += 1
		return saved_reader(*args, **kwargs)
	extraction.segmented._read_segment = counted_reader
	level_rows = []
	residual_rows = []
	difference_rows = []
	try:
		for fixture in FIXTURES:
			for variant in VARIANTS:
				origin_rows = [r for r in d02 if r["fixtureId"] == fixture and r["variantId"] == variant
							   and int(r["scheduleOrdinal"]) == TERMINAL_CANDIDATE]
				manifest_identity = manifest_identities[(fixture, variant)]
				by_config = {(r["windowIdentifier"], r["transformationIdentifier"]): r for r in origin_rows}
				queries = {}
				for mode in ("original-fitting", "external-warmup", "transformation-context"):
					response = extraction.query_evidence(artifact_root, ledger, fixture, variant,
														  mode, TERMINAL_CANDIDATE)
					diagnostics["queryCalls"] += 1
					diagnostics["queriesByMode"][mode] += 1
					queries[mode] = {(item["windowIdentifier"], item["transformationIdentifier"]): item["evidence"]
									 for item in response["configurations"]}
					if response["manifestIdentity"] != manifest_identity:
						raise ValueError(f"D09 manifest association differs for {fixture}/{variant}")
				for window in WINDOWS:
					raw_key = (window, "E01")
					raw = queries["original-fitting"][raw_key]
					raw_values = raw["values"]
					raw_maps = raw["mappings"]
					if len(raw_values) != len(raw_maps):
						raise ValueError("D09 original-fitting values/mappings differ in length")
					for transform in TRANSFORMS:
						d02_row = by_config[(window, transform)]
						warmup = queries["external-warmup"][(window, transform)]
						mapping = warmup["mappings"]
						if len(mapping) != len(warmup["values"]):
							raise ValueError("D09 external warm-up values/mappings differ in length")
						for index, (value, point) in enumerate(zip(warmup["values"], mapping)):
							ordinal = date_to_ordinal[point["sessionDate"]]
							level_rows.append(_level_record(fixture, variant, window, transform, "external-warmup",
								index, ordinal, point, value, d02_row, TERMINAL_CANDIDATE, manifest_identity))
						context = queries["transformation-context"][(window, transform)]
						transformed = context["transformation"]["transformedSignal"]
						residual = context["transformation"]["residualSignal"]
						for signal, role, target in ((transformed, "transformed-level", level_rows),
													 (residual, "endpoint-aligned-residual", residual_rows)):
							if signal is None:
								continue
							vals = signal["values"]
							maps = signal["sourceMappings"]
							fit_coords = signal.get("originalFittingRelativeCoordinates", [])
							local_indices = signal.get("localNumericalIndices", [])
							if not (len(vals) == len(maps) == len(fit_coords) == len(local_indices)):
								raise ValueError("D09 signal values and coordinate mappings are not aligned")
							for index, (value, point, fit_coord, local_index) in enumerate(
									zip(vals, maps, fit_coords, local_indices)):
								ordinal = date_to_ordinal[point["sessionDate"]]
								target.append(_level_record(fixture, variant, window, transform, role,
									index, ordinal, point, value, d02_row, TERMINAL_CANDIDATE,
									manifest_identity, fit_coord, local_index))
						for operation in context["operations"]:
							if not operation or not operation.get("series"):
								continue
							series = operation["series"]
							domain = "FirstDifferences" if series.get("differenceOrder") == 1 else "SecondDifferences"
							for point in series.get("points", []):
								source_map = point["sourceMapping"]
								ordinal = date_to_ordinal[source_map["sessionDate"]]
								value, bits = _value_and_bits(point.get("value"))
								difference_rows.append({
									"fixtureId": fixture, "variantId": variant,
									"scheduledOriginIndex": str(TERMINAL_CANDIDATE),
									"scheduledOriginSessionOrdinal": d02_row["scheduledSessionOrdinal"],
									"windowIdentifier": window, "transformationIdentifier": transform,
									"domain": domain, "metricIdentifier": series["metricIdentifier"],
									"seriesStatus": series["status"], "unit": series["numericalUnit"],
									"localPointIndex": str(point["localNumericalIndex"]),
									"scheduledSessionOrdinal": str(ordinal), "sessionDate": source_map["sessionDate"],
									"localNumericalIndex": str(point["localNumericalIndex"]),
									"originalFittingEndpointCoordinate": str(point["originalFittingEndpointCoordinate"]),
									"causalAvailabilityCoordinate": str(point["causalAvailabilityCoordinate"]),
									"numericalEvaluationCoordinateJson": canonical_json(point["numericalEvaluationCoordinate"]),
									"value": value, "valueBinary64Bits": bits,
									"sourceRowNumber": str(source_map.get("sourceRowNumber", NULL)),
									"providerRevisionIdentifier": source_map.get("providerRevisionIdentifier", NULL),
									"availabilityEvidence": source_map.get("availabilityEvidence", NULL),
									"availableAtUtc": source_map.get("availableAtUtc", NULL),
									"manifestIdentity": manifest_identity,
									"sourceEvidence": "D09 selective transformation-context",
								})
				# Preserve raw fitting series once per window; each transformed configuration remains separate.
				for window in WINDOWS:
					d02_row = by_config[(window, "E01")]
					raw = queries["original-fitting"][(window, "E01")]
					for index, (value, point) in enumerate(zip(raw["values"], raw["mappings"])):
						ordinal = date_to_ordinal[point["sessionDate"]]
						level_rows.append(_level_record(fixture, variant, window, "E01", "original-fitting",
							index, ordinal, point, value, d02_row, TERMINAL_CANDIDATE, manifest_identity))
	finally:
		extraction.segmented._read_segment = saved_reader
	diagnostics["queriesByMode"] = dict(sorted(diagnostics["queriesByMode"].items()))
	return {"waveform_levels.csv": level_rows, "waveform_residuals.csv": residual_rows,
			"waveform_differences.csv": difference_rows}, diagnostics


def _level_record(fixture: str, variant: str, window: str, transform: str, role: str,
				  index: int, ordinal: int, mapping: dict, value_item: object, d02: dict,
				  candidate: int, manifest_identity: str, fit_coordinate: object = NULL,
				  local_index: object = NULL) -> dict:
	value, bits = _value_and_bits(value_item)
	return {
		"fixtureId": fixture, "variantId": variant, "scheduledOriginIndex": str(candidate),
		"scheduledOriginSessionOrdinal": d02["scheduledSessionOrdinal"],
		"windowIdentifier": window, "transformationIdentifier": transform, "seriesRole": role,
		"localPointIndex": str(index), "localNumericalIndex": str(local_index),
		"fittingRelativeCoordinate": str(fit_coordinate), "scheduledSessionOrdinal": str(ordinal),
		"sessionDate": mapping["sessionDate"], "value": value, "valueBinary64Bits": bits,
		"unit": "USD/normalized-adjusted-close", "sourceRowNumber": str(mapping.get("sourceRowNumber", NULL)),
		"providerRevisionIdentifier": mapping.get("providerRevisionIdentifier", NULL),
		"availabilityEvidence": mapping.get("availabilityEvidence", NULL),
		"availableAtUtc": mapping.get("availableAtUtc", NULL),
		"fittingStartSession": d02["fittingStartSession"], "fittingEndSession": d02["fittingEndSession"],
		"warmupStartSession": d02["warmupStartSession"], "warmupEndSession": d02["warmupEndSession"],
		"fittingSupportIdentity": d02["fittingSupportIdentity"],
		"warmupSupportIdentity": d02["warmupSupportIdentity"],
		"manifestIdentity": manifest_identity,
		"sourceEvidence": "D09 selective accepted-segment query",
	}


def _aggregate_d11(rows: list[dict]) -> list[dict]:
	groups = defaultdict(Counter)
	predicates = ("endpoint", "stencil", "context", "numerical")
	for row in rows:
		key = (row["fixtureId"], row["variantId"], row["referenceWindow"], row["alternateWindow"],
			   row["transformationIdentifier"], row["comparisonDomain"], row["supportRole"], row["populationKey"])
		target = groups[key]
		for predicate in predicates:
			denominator = _as_int(row[f"{predicate}Denominator"])
			true_count = _as_int(row[f"{predicate}TrueCount"])
			false_count = _as_int(row[f"{predicate}FalseCount"])
			unknown = _as_int(row[f"{predicate}UnestablishedCount"])
			if true_count + false_count + unknown != denominator:
				raise ValueError(f"D11 {predicate} counts do not reconcile to denominator")
			for state in ("True", "False", "Unestablished", "Unavailable", "NotApplicable", "Failure"):
				target[f"{predicate}{state}Count"] += _as_int(row[f"{predicate}{state}Count"])
			target[f"{predicate}Denominator"] += denominator
		target["scheduledOrigins"] += 1
		target[f"rowStatus:{row['metricStatus']}"] += 1
	output = []
	for key in sorted(groups):
		record = {name: value for name, value in zip(
			("fixtureId", "variantId", "referenceWindow", "alternateWindow", "transformationIdentifier",
			 "comparisonDomain", "supportRole", "populationKey"), key)}
		record["scheduledOrigins"] = str(groups[key]["scheduledOrigins"])
		for predicate in predicates:
			for state in ("True", "False", "Unestablished", "Unavailable", "NotApplicable", "Failure"):
				record[f"{predicate}{state}Count"] = str(groups[key][f"{predicate}{state}Count"])
			record[f"{predicate}Denominator"] = str(groups[key][f"{predicate}Denominator"])
		row_statuses = {k.split(":", 1)[1]: value for k, value in groups[key].items()
						if k.startswith("rowStatus:")}
		record["rowStatusCountsJson"] = canonical_json(row_statuses)
		record["unit"] = "predicate points"
		record["sourceDataset"] = "D11_c03_agreement_predicates.csv"
		record["sourceExtractionIdentity"] = EXPECTED_D11_IDENTITY
		output.append(record)
	return output


def _d11_predicate_counts(rows: list[dict]) -> list[dict]:
	summary = _aggregate_d11(rows)
	selected = []
	for row in summary:
		selected.append(row)
	return selected


def _make_control_table(d03: list[dict]) -> list[dict]:
	selected_metrics = {METRIC_MEAN, METRIC_SD, METRIC_RMS_D1, METRIC_RMS_D2, METRIC_RESIDUAL_RMS,
						METRIC_NET_CHANGE}
	rows = [r for r in d03 if r["variantId"] == "baseline" and int(r["scheduleOrdinal"]) == TERMINAL_CANDIDATE
			and r["windowIdentifier"] == "W02" and r["metricIdentifier"] in selected_metrics]
	return sorted(rows, key=lambda r: (FIXTURES.index(r["fixtureId"]), TRANSFORMS.index(r["transformationIdentifier"]),
									   r["metricIdentifier"]))


def _make_origin_range_table(d03: list[dict], d02: list[dict]) -> list[dict]:
	metrics = (METRIC_MEAN, METRIC_SD, METRIC_RMS_D1, METRIC_RMS_D2, METRIC_NET_CHANGE)
	d02_index = {}
	for row in d02:
		if row["windowIdentifier"] == "W02" and row["transformationIdentifier"] == "E01":
			key = (row["fixtureId"], row["variantId"], int(row["scheduleOrdinal"]))
			if key in d02_index:
				raise ValueError(f"D02 all-origin configuration is duplicated for {key}")
			d02_index[key] = row
	d03_index = defaultdict(list)
	for row in d03:
		if row["windowIdentifier"] == "W02" and row["transformationIdentifier"] == "E01" \
				and row["metricIdentifier"] in metrics:
			d03_index[(row["fixtureId"], row["variantId"], int(row["scheduleOrdinal"]),
				row["metricIdentifier"])].append(row)
	rows = []
	for fixture in FIXTURES:
		for variant in VARIANTS:
			if any((fixture, variant, ordinal) not in d02_index for ordinal in range(23)):
				raise ValueError(f"D02 all-origin configuration inventory is incomplete for {fixture}/{variant}")
			for metric in metrics:
				value_rows = []
				associations = []
				statuses = Counter()
				for ordinal in range(23):
					origin = d02_index[(fixture, variant, ordinal)]
					matches = d03_index[(fixture, variant, ordinal, metric)]
					if len(matches) > 1:
						raise ValueError(f"D03 all-origin metric is duplicated for {fixture}/{variant}/{ordinal}/{metric}")
					metric_row = matches[0] if matches else None
					if metric_row is None:
						if origin["eligibilityStatus"] == "Eligible" and origin["executionStatus"] == "Succeeded":
							raise ValueError(f"successful D02 configuration lacks D03 metric for {fixture}/{variant}/{ordinal}/{metric}")
						state = "Ineligible" if origin["eligibilityStatus"] != "Eligible" else origin["executionStatus"]
						statuses[state] += 1
					else:
						if origin["eligibilityStatus"] != "Eligible" or origin["executionStatus"] != "Succeeded":
							raise ValueError(f"D03 metric is associated with a non-successful D02 origin for {fixture}/{variant}/{ordinal}")
						state = metric_row["status"]
						statuses[state] += 1
						value_rows.append(metric_row)
					associations.append({"scheduleOrdinal": str(ordinal), "D02SourceRow": origin["_sourceRowNumber"],
						"D02EligibilityStatus": origin["eligibilityStatus"], "D02ExecutionStatus": origin["executionStatus"],
						"D03SourceRow": metric_row["_sourceRowNumber"] if metric_row else NULL, "state": state})
				values = [value for row in value_rows
					if (value := accepted_float(row["valueJson"], row["status"])) is not None]
				rows.append({"fixtureId": fixture, "variantId": variant, "windowIdentifier": "W02",
					"transformationIdentifier": "E01", "metricIdentifier": metric,
					"minimumValue": repr(min(values)) if values else NULL,
					"maximumValue": repr(max(values)) if values else NULL,
					"unit": next((row["unit"] for row in value_rows), NULL),
					"validOriginCount": str(len(values)), "scheduledOriginCount": "23",
					"statusCountsJson": canonical_json(dict(sorted(statuses.items()))),
					"sourceRowsJson": canonical_json(associations), "sourceDataset": "D02,D03",
					"sourceExtractionIdentity": EXPECTED_ORIGINAL_IDENTITY})
	return rows


def _theoretical_control_table() -> list[dict]:
	rows = []
	for fixture, component, period, amplitude in (
		("L05", "single period-20 component", 20, 4.0),
		("L06", "period-18 component", 18, 3.0),
		("L06", "period-7 component", 7, 2.0),
	):
		for width in (2, 3, 5):
			gain, phase = frequency_response(period, width)
			rows.append({"fixtureId": fixture, "component": component, "periodObservations": str(period),
				"inputAmplitude": repr(amplitude), "smaWidthObservations": str(width),
				"idealAmplitudeGain": repr(gain), "idealOutputAmplitude": repr(amplitude * gain),
				"phaseRadians": repr(phase), "phaseDelayObservations": repr((width - 1) / 2.0),
				"classification": "Ideal unrounded sinusoid control only; frozen source is rounded to six decimals",
				"formula": "H_m(omega)=(1/m)sum(exp(-i*omega*k)); omega=2*pi/period"})
	for width in (1, 2, 3, 5):
		gain = (1.0 if width == 1 else (1.0 if width % 2 else 0.0) / width)
		rows.append({"fixtureId": "L04", "component": "alternating period-2 component", "periodObservations": "2",
			"inputAmplitude": "2", "smaWidthObservations": str(width),
			"idealAmplitudeGain": repr(gain), "idealOutputAmplitude": repr(2.0 * gain),
			"phaseRadians": "0", "phaseDelayObservations": repr((width - 1) / 2.0),
			"classification": "Exact contiguous alternating-sequence control; cancellation is not a benefit claim",
			"formula": "SMA response to x[s]=120+2*(-1)^s"})
	return rows


def _make_expectation_checks(levels: list[dict], residuals: list[dict], differences: list[dict],
							 date_to_ordinal: dict[str, int]) -> list[dict]:
	level_index = defaultdict(list)
	residual_index = defaultdict(list)
	difference_index = defaultdict(list)
	for row in levels:
		level_index[(row["fixtureId"], row["variantId"], row["windowIdentifier"],
					 row["transformationIdentifier"], row["seriesRole"])].append(row)
	for row in residuals:
		residual_index[(row["fixtureId"], row["variantId"], row["windowIdentifier"],
						row["transformationIdentifier"])].append(row)
	for row in differences:
		difference_index[(row["fixtureId"], row["variantId"], row["windowIdentifier"],
						  row["transformationIdentifier"], row["domain"])].append(row)
	checks = []
	absolute_tolerance, relative_tolerance = 1e-10, 1e-11
	for fixture in FIXTURES:
		for variant in VARIANTS:
			for window in WINDOWS:
				for transform in TRANSFORMS:
					key = (fixture, variant, window, transform)
					raw_rows = _raw_fitting_series(level_index, fixture, variant, window)
					transformed_rows = level_index[(*key, "transformed-level")]
					residual_series = residual_index[key]
					if not raw_rows or not transformed_rows or not residual_series:
						raise ValueError(f"terminal D09 control series missing for {key}")
					ordered_raw = sorted(raw_rows, key=lambda row: int(row["localPointIndex"]))
					raw = [float(row["value"]) for row in ordered_raw]
					output = [float(row["value"]) for row in sorted(transformed_rows,
						key=lambda row: int(row["localPointIndex"]))]
					residual = [float(row["value"]) for row in sorted(residual_series,
						key=lambda row: int(row["localPointIndex"]))]
					end_ordinal = int(transformed_rows[-1]["scheduledSessionOrdinal"])
					width = TRANSFORM_WIDTHS[transform]
					complete = _contiguous_tail(ordered_raw, width)
					if transform == "E01":
						expected = raw[-1]
						expectation_name = "identity endpoint preservation"
					elif fixture in ("L02", "L03") and complete:
						a, slope = (100.0, 0.25) if fixture == "L02" else (180.0, -0.25)
						expected = linear_sma_level(a, slope, end_ordinal, width)
						expectation_name = "contiguous linear SMA endpoint"
					elif fixture == "L04" and complete:
						expected = alternating_sma_level(120.0, 2.0, end_ordinal, width)
						expectation_name = "contiguous alternating SMA endpoint"
					elif fixture in ("L05", "L06") and complete:
						expected = sma_value(raw, width)
						expectation_name = "trailing mean of exact frozen decimal source values"
					elif fixture == "L01" and complete:
						expected = 100.0
						expectation_name = "constant-level preservation"
					else:
						checks.append(_check_row(fixture, window, transform, "endpoint level", NULL,
							output[-1], "Not applicable under observed support", "D09", variant=variant))
						continue
					observed = output[-1]
					difference = observed - expected
					tolerance = absolute_tolerance + relative_tolerance * max(abs(observed), abs(expected))
					category = "Consistent with analytical expectation" if abs(difference) <= tolerance else "Unexpected and requiring investigation"
					if (fixture in ("L05", "L06") or variant != "baseline") and abs(difference) <= tolerance:
						category = "Consistent after accounting for support or source representation"
					checks.append(_check_row(fixture, window, transform, expectation_name, expected,
						observed, category, "D09", difference, tolerance, variant=variant))
					expected_residual = raw[-1] - expected
					observed_residual = residual[-1]
					residual_diff = observed_residual - expected_residual
					residual_tol = absolute_tolerance + relative_tolerance * max(abs(observed_residual), abs(expected_residual))
					residual_category = ("Consistent with analytical expectation" if abs(residual_diff) <= residual_tol
						else "Unexpected and requiring investigation")
					if (fixture in ("L05", "L06") or variant != "baseline") and abs(residual_diff) <= residual_tol:
						residual_category = "Consistent after accounting for support or source representation"
					checks.append(_check_row(fixture, window, transform, "endpoint-aligned residual", expected_residual,
						observed_residual, residual_category, "D09", residual_diff, residual_tol, variant=variant))
					if fixture in ("L02", "L03"):
						first = difference_index[(*key, "FirstDifferences")]
						second = difference_index[(*key, "SecondDifferences")]
						slope = 0.25 if fixture == "L02" else -0.25
						if first and second:
							first_value = float(sorted(first, key=lambda r: int(r["localPointIndex"]))[-1]["value"])
							second_value = float(sorted(second, key=lambda r: int(r["localPointIndex"]))[-1]["value"])
							for label, target, actual in (("linear first difference", slope, first_value),
								("linear second difference", 0.0, second_value)):
								delta = actual - target
								tol = absolute_tolerance + relative_tolerance * max(abs(actual), abs(target))
								cat = "Consistent with analytical expectation" if abs(delta) <= tol else "Unexpected and requiring investigation"
								if variant != "baseline" and abs(delta) <= tol:
									cat = "Consistent after accounting for support or source representation"
								checks.append(_check_row(fixture, window, transform, label, target, actual, cat,
									"D09", delta, tol, variant=variant))
	return checks


def _contiguous_tail(ordered_rows: list[dict], width: int) -> bool:
	if width < 1 or len(ordered_rows) < width:
		return False
	tail = ordered_rows[-width:]
	return all(int(tail[index]["scheduledSessionOrdinal"]) + 1 ==
		int(tail[index + 1]["scheduledSessionOrdinal"]) for index in range(len(tail) - 1))


def _raw_fitting_series(level_index: dict, fixture: str, variant: str, window: str) -> list[dict]:
	return level_index[(fixture, variant, window, "E01", "original-fitting")]


def _direction_contingency_count_label(row: dict | None) -> str:
	if row is None or row.get("viewStatus") == "Unavailable" or row.get("directionContingencyJson") in (None, "", NULL):
		return "NA"
	counts = json.loads(row["directionContingencyJson"])
	if not counts:
		return "NA"
	if len(counts) != 9 or any(not isinstance(value, int) or value < 0 for value in counts):
		raise ValueError("C01 direction contingency is not a nonnegative 3-by-3 count matrix")
	return f"{counts[0] + counts[4] + counts[8]}/{sum(counts)}"


def _c01_population_view(d04_rows: list[dict], d07_rows: list[dict], role: str) -> list[dict]:
	if role not in ("complete-fourway-primary", "pair-specific-supplementary"):
		raise ValueError(f"unsupported C01 population role: {role}")
	membership = {}
	for row in d07_rows:
		key = (row["fixtureId"], row["variantId"], row["scheduleOrdinal"], row["populationKey"])
		if key in membership:
			raise ValueError(f"duplicate D07 population membership for C01 association: {key}")
		membership[key] = row
	selected = []
	for row in d04_rows:
		if row.get("populationRole") != "pair-specific-supplementary":
			raise ValueError("accepted D04 C01 pair record has an unexpected source population role")
		primary_key = row.get("sharedPrimaryPopulationKey")
		primary = membership.get((row["fixtureId"], row["variantId"], row["scheduleOrdinal"], primary_key))
		if primary is None:
			raise ValueError("D04 shared C01 primary key has no accepted D07 membership")
		if primary.get("supportRole") != "complete-fourway-primary":
			raise ValueError("D04 shared C01 key is associated with an unexpected D07 support role")
		view = dict(row)
		view["sourcePopulationRole"] = row["populationRole"]
		view["populationRole"] = role
		view["viewPopulationKey"] = primary_key if role == "complete-fourway-primary" else row["populationKey"]
		view["primaryMembershipExpected"] = primary["expectedEligible"]
		view["primaryMembershipRealized"] = primary["realizedMember"]
		view["primaryMembershipState"] = primary["realizedState"]
		view["primaryExpectedPopulationIdentity"] = primary["expectedPopulationIdentity"]
		view["primaryRealizedPopulationIdentity"] = primary["realizedPopulationIdentity"]
		view["primaryD07SourceRow"] = primary.get("_sourceRowNumber", NULL)
		primary_member = (primary.get("expectedEligible") == "true" and
			primary.get("realizedMember") == "true" and primary.get("realizedState") == "Succeeded")
		view["viewValueJson"] = row["valueJson"] if role != "complete-fourway-primary" or primary_member else NULL
		view["viewStatus"] = row["status"] if role != "complete-fourway-primary" or primary_member else "Unavailable"
		view["viewExpectedCount"] = row["expectedCount"] if role != "complete-fourway-primary" or primary_member else NULL
		view["viewRealizedCount"] = row["realizedCount"] if role != "complete-fourway-primary" or primary_member else NULL
		selected.append(view)
	return selected


def _check_row(fixture: str, window: str, transform: str, quantity: str, expected: object,
			   observed: object, classification: str, evidence: str, difference: object = NULL,
				   tolerance: object = NULL, variant: str = "baseline") -> dict:
	return {"fixtureId": fixture, "variantId": variant, "scheduledOriginIndex": str(TERMINAL_CANDIDATE),
			"windowIdentifier": window, "transformationIdentifier": transform, "quantity": quantity,
			"expected": repr(expected) if isinstance(expected, float) else str(expected),
			"observed": repr(observed) if isinstance(observed, float) else str(observed),
			"signedDifference": repr(difference) if isinstance(difference, float) else str(difference),
			"acceptedTolerance": repr(tolerance) if isinstance(tolerance, float) else str(tolerance),
			"classification": classification, "evidence": evidence,
			"sourceExtractionIdentity": EXPECTED_ORIGINAL_IDENTITY,
	}


def _write_plot_tables(tables: dict[str, list[dict]], staging: Path) -> None:
	for filename, rows in tables.items():
		_write_csv(staging / f"{filename}.gz", rows)


def _gzip_content_digest(path: Path) -> tuple[str, int]:
	digest = hashlib.sha256()
	size = 0
	with gzip.open(path, "rb") as stream:
		while True:
			block = stream.read(1024 * 1024)
			if not block:
				break
			digest.update(block)
			size += len(block)
	return digest.hexdigest(), size


def _series_value(row: dict, key: str = "valueJson", status_key: str = "status") -> float | None:
	return accepted_float(row.get(key, NULL), row.get(status_key, "Unavailable"))


def _scheduled_series(rows: list[dict], key_fields: tuple[str, ...], x_key: str,
					   y_getter, full_x: list[int]) -> list[float]:
	indexed = {int(row[x_key]): y_getter(row) for row in rows}
	return [indexed.get(x) for x in full_x]


def _variant_event_markers(fixture: str, variant: str, annotations: list[dict],
						   date_to_ordinal: dict[str, int]) -> list[tuple[int, str, str]]:
	styles = {
		"missing-scheduled-observation": ("D180 missing scheduled observation", "--"),
		"delayed-availability": ("D249 delayed availability", "-."),
	}
	markers = []
	for row in annotations:
		if (row["fixtureId"], row["variantId"]) != (fixture, variant) or row["eventType"] not in styles:
			continue
		ordinal = int(row["scheduledEventOrdinal"])
		if date_to_ordinal.get(row["eventDate"]) != ordinal:
			raise ValueError(f"D10 event date/ordinal mismatch for {fixture}/{variant} at {ordinal}")
		label, linestyle = styles[row["eventType"]]
		markers.append((ordinal, label, linestyle))
	return sorted(markers)


def _render_charts(tables: dict[str, list[dict]], output_dir: Path, date_to_ordinal: dict[str, int]) -> list[dict]:
	import matplotlib
	matplotlib.use("Agg")
	import matplotlib.pyplot as plt
	from matplotlib.lines import Line2D

	charts = []
	event_annotations = tables["D10_selected_annotations.csv"]
	event_handles = [Line2D([0], [0], color="#444444", linestyle="--", linewidth=0.8,
							label="D180 missing scheduled observation"),
				 Line2D([0], [0], color="#444444", linestyle="-.", linewidth=0.8,
							label="D249 delayed availability")]
	def draw_variant_events(ax, fixture: str, variant: str) -> None:
		for ordinal, _, linestyle in _variant_event_markers(fixture, variant, event_annotations, date_to_ordinal):
			ax.axvline(ordinal, color="#444444", linestyle=linestyle, linewidth=0.8, alpha=0.75)

	def record(filename: str, source_tables: list[str], figure) -> None:
		path = output_dir / filename
		figure.savefig(path, dpi=150, bbox_inches="tight", metadata={"Software": "CP2.1 research-only"})
		plt.close(figure)
		charts.append({"path": filename, "sha256": sha256_file(path)[0], "bytes": path.stat().st_size,
					   "sourceTables": [f"{name}.gz" for name in source_tables],
					   "pngEncoding": "Matplotlib PNG; environment-dependent"})

	levels = tables["waveform_levels.csv"]
	residuals = tables["waveform_residuals.csv"]
	differences = tables["waveform_differences.csv"]
	fig, axes = plt.subplots(6, 3, figsize=(18, 22), sharex=True, sharey="row")
	for i, fixture in enumerate(FIXTURES):
		for j, variant in enumerate(VARIANTS):
			ax = axes[i, j]
			selected = [r for r in levels if r["fixtureId"] == fixture and r["variantId"] == variant]
			for window in WINDOWS:
				for transform in TRANSFORMS:
					series = [r for r in selected if r["windowIdentifier"] == window and
							  r["transformationIdentifier"] == transform and r["seriesRole"] == "transformed-level"]
					if series:
						series.sort(key=lambda r: int(r["scheduledSessionOrdinal"]))
						ax.plot([int(r["scheduledSessionOrdinal"]) for r in series],
								[float(r["value"]) for r in series], color=WINDOW_COLORS[window],
								linestyle=TRANSFORM_STYLES[transform], linewidth=0.8, alpha=0.9)
				raw = [r for r in selected if r["windowIdentifier"] == window and
					   r["seriesRole"] == "original-fitting"]
				if raw:
					raw.sort(key=lambda r: int(r["scheduledSessionOrdinal"]))
					ax.plot([int(r["scheduledSessionOrdinal"]) for r in raw], [float(r["value"]) for r in raw],
							color=WINDOW_COLORS[window], linestyle="-", linewidth=0.55, alpha=0.35)
			boundary_rows = [r for r in selected if r["transformationIdentifier"] == "E01"
							 and r["seriesRole"] == "original-fitting"]
			for row in boundary_rows:
				if row["fittingStartSession"] not in (NULL, ""):
					ax.axvline(date_to_ordinal[row["fittingStartSession"]], color=WINDOW_COLORS[row["windowIdentifier"]],
							   linewidth=0.6, alpha=0.45)
			warmups = {(r["windowIdentifier"], r["transformationIdentifier"]): r["warmupStartSession"]
					   for r in selected if r["seriesRole"] == "transformed-level"}
			for (window, transform), date in warmups.items():
				if date not in (NULL, ""):
					ax.axvline(date_to_ordinal[date], color=WINDOW_COLORS[window], linestyle=":", linewidth=0.45, alpha=0.25)
			draw_variant_events(ax, fixture, variant)
			ax.set_title(f"{fixture} / {variant}", fontsize=9)
			ax.grid(True, alpha=0.2)
			if j == 0:
				ax.set_ylabel("USD/normalized-adjusted-close")
			if i == 5:
				ax.set_xlabel("Scheduled-session ordinal")
	window_handles = [Line2D([0], [0], color=WINDOW_COLORS[w], label=w) for w in WINDOWS]
	transform_handles = [Line2D([0], [0], color="black", linestyle=TRANSFORM_STYLES[e], label=e) for e in TRANSFORMS]
	fig.legend(handles=window_handles + transform_handles, loc="upper center", ncol=8, title="Window color / transformation line style")
	boundary_handles = [Line2D([0], [0], color="black", linewidth=0.8, label="Fitting start"),
						Line2D([0], [0], color="black", linestyle=":", linewidth=0.8, label="External warm-up start"),
						*event_handles]
	fig.legend(handles=boundary_handles, loc="upper right", ncol=1, title="Vertical boundaries")
	fig.suptitle("Terminal-origin fitting inputs and transformed levels; solid vertical=fit start, dotted vertical=external warm-up start", y=1.01)
	fig.tight_layout(rect=(0, 0, 1, 0.985))
	record("waveform_levels.png", ["waveform_levels.csv", "D10_selected_annotations.csv"], fig)

	fig, axes = plt.subplots(6, 3, figsize=(18, 22), sharex=True, sharey="row")
	for i, fixture in enumerate(FIXTURES):
		for j, variant in enumerate(VARIANTS):
			ax = axes[i, j]
			selected = [r for r in residuals if r["fixtureId"] == fixture and r["variantId"] == variant]
			for window in WINDOWS:
				for transform in TRANSFORMS:
					series = [r for r in selected if r["windowIdentifier"] == window and
							  r["transformationIdentifier"] == transform]
					if series:
						series.sort(key=lambda r: int(r["scheduledSessionOrdinal"]))
						ax.plot([int(r["scheduledSessionOrdinal"]) for r in series], [float(r["value"]) for r in series],
								color=WINDOW_COLORS[window], linestyle=TRANSFORM_STYLES[transform], linewidth=0.7)
			ax.axhline(0, color="black", linewidth=0.5)
			draw_variant_events(ax, fixture, variant)
			ax.set_title(f"{fixture} / {variant}", fontsize=9)
			ax.grid(True, alpha=0.2)
			if j == 0: ax.set_ylabel("Residual (USD/normalized-adjusted-close)")
			if i == 5: ax.set_xlabel("Scheduled-session ordinal")
	fig.suptitle("Endpoint-aligned residuals (D09); gaps remain unavailable", y=1.005)
	fig.legend(handles=window_handles + transform_handles + event_handles, loc="upper center", ncol=10,
			   title="Window color / transformation line style")
	fig.tight_layout(rect=(0, 0, 1, 0.985))
	record("waveform_residuals.png", ["waveform_residuals.csv", "D10_selected_annotations.csv"], fig)

	for domain, filename in (("FirstDifferences", "first_differences.png"),
							 ("SecondDifferences", "second_differences.png")):
		fig, axes = plt.subplots(6, 3, figsize=(18, 22), sharex=True, sharey="row")
		for i, fixture in enumerate(FIXTURES):
			for j, variant in enumerate(VARIANTS):
				ax = axes[i, j]
				selected = [r for r in differences if r["fixtureId"] == fixture and r["variantId"] == variant
							and r["domain"] == domain]
				for window in WINDOWS:
					for transform in TRANSFORMS:
						series = [r for r in selected if r["windowIdentifier"] == window and
								  r["transformationIdentifier"] == transform]
						if series:
							series.sort(key=lambda r: int(r["scheduledSessionOrdinal"]))
							ax.plot([int(r["scheduledSessionOrdinal"]) for r in series],
									[float(r["value"]) for r in series], color=WINDOW_COLORS[window],
									linestyle=TRANSFORM_STYLES[transform], linewidth=0.65)
				ax.axhline(0, color="black", linewidth=0.5)
				draw_variant_events(ax, fixture, variant)
				ax.set_title(f"{fixture} / {variant}", fontsize=9)
				ax.grid(True, alpha=0.2)
				if j == 0: ax.set_ylabel("Difference (USD/normalized-adjusted-close)")
				if i == 5: ax.set_xlabel("Scheduled-session ordinal")
		fig.suptitle(f"{domain} (D09 selective evidence); gaps remain unavailable", y=1.005)
		fig.legend(handles=window_handles + transform_handles + event_handles, loc="upper center", ncol=10,
				   title="Window color / transformation line style")
		fig.tight_layout(rect=(0, 0, 1, 0.985))
		record(filename, ["waveform_differences.csv", "D10_selected_annotations.csv"], fig)

	d03 = tables["D03_selected_metrics.csv"]
	metric_axes = ((METRIC_MEAN, "Mean (USD/normalized-adjusted-close)"),
				   (METRIC_SD, "Population SD (USD/normalized-adjusted-close)"))
	fig, axes = plt.subplots(6, 2, figsize=(15, 20), sharex=True, sharey="col")
	for i, fixture in enumerate(FIXTURES):
		for j, (metric, label) in enumerate(metric_axes):
			ax = axes[i, j]
			for window in WINDOWS:
				for transform in TRANSFORMS:
					series = [r for r in d03 if r["fixtureId"] == fixture and r["variantId"] == "baseline"
							  and r["windowIdentifier"] == window and r["transformationIdentifier"] == transform
							  and r["metricIdentifier"] == metric]
					series.sort(key=lambda r: int(r["scheduleOrdinal"]))
					if series:
						xs = [int(r["scheduleOrdinal"]) for r in series]
						ys = [_series_value(r) for r in series]
						ax.plot(xs, ys, color=WINDOW_COLORS[window], linestyle=TRANSFORM_STYLES[transform], linewidth=0.8)
			ax.set_title(f"{fixture}: {label}", fontsize=9)
			ax.grid(True, alpha=0.2)
			if j == 0: ax.set_ylabel("Metric value")
			if i == 5: ax.set_xlabel("Scheduled candidate index")
	fig.legend(handles=window_handles + transform_handles, loc="upper center", ncol=8, title="Window color / transformation line style")
	fig.suptitle("Accepted D03 metric trajectories: baseline controls; 23 scheduled candidate origins", y=1.005)
	fig.tight_layout(rect=(0, 0, 1, 0.985))
	record("metric_trajectories.png", ["D03_selected_metrics.csv"], fig)

	d04 = tables["D04_C01_transformations.csv"]
	d07 = tables["D07_selected_membership.csv"]
	d04_by_role = {role: _c01_population_view(d04, d07, role)
		for role in ("complete-fourway-primary", "pair-specific-supplementary")}
	for metric, filename, ylabel in ((METRIC_C01_RATIO, "c01_roughness_ratios.png", "Roughness ratio"),
									 (METRIC_C01_DIRECTION, "c01_direction_agreement.png", "Direction agreement fraction")):
		fig, axes = plt.subplots(6, 2, figsize=(14, 19), sharex=True, sharey="row")
		for i, fixture in enumerate(FIXTURES):
			for j, role in enumerate(("complete-fourway-primary", "pair-specific-supplementary")):
				ax = axes[i, j]
				role_rows = d04_by_role[role]
				for window in WINDOWS:
					for transform in TRANSFORMS[1:]:
						series = [r for r in role_rows if r["fixtureId"] == fixture and r["variantId"] == "baseline"
								  and r["windowIdentifier"] == window and r["transformationIdentifier"] == transform
								  and r["populationRole"] == role and r["metricIdentifier"] == metric]
						series.sort(key=lambda r: int(r["scheduleOrdinal"]))
						if series:
							ax.plot([int(r["scheduleOrdinal"]) for r in series],
									[_series_value(r, "viewValueJson", "viewStatus") for r in series],
									color=WINDOW_COLORS[window], linestyle=TRANSFORM_STYLES[transform], linewidth=0.8)
				ax.set_title(f"{fixture} / {role}", fontsize=8)
				ax.grid(True, alpha=0.2)
				if j == 0: ax.set_ylabel(ylabel)
				if i == 5: ax.set_xlabel("Scheduled candidate index")
		fig.legend(handles=window_handles + [Line2D([0], [0], color="black", linestyle=TRANSFORM_STYLES[e], label=e)
											for e in TRANSFORMS[1:]], loc="upper center", ncol=7)
		fig.suptitle(f"C01 {metric}; baseline; primary complete-four-way and pair-specific supports are separate", y=1.005)
		fig.tight_layout(rect=(0, 0, 1, 0.985))
		record(filename, ["D04_C01_transformations.csv"], fig)

	d05 = tables["D05_C02_windows.csv"]
	fig, axes = plt.subplots(6, 1, figsize=(14, 18), sharex=True)
	alternate_colors = {"W01": WINDOW_COLORS["W01"], "W03": WINDOW_COLORS["W03"], "W04": WINDOW_COLORS["W04"]}
	for i, fixture in enumerate(FIXTURES):
		ax = axes[i]
		for alternate in ("W01", "W03", "W04"):
			for transform in TRANSFORMS:
				series = [r for r in d05 if r["fixtureId"] == fixture and r["variantId"] == "baseline"
						  and r["alternateWindow"] == alternate and r["transformationIdentifier"] == transform
						  and r["metricIdentifier"] == METRIC_C02_SD]
				series.sort(key=lambda r: int(r["scheduleOrdinal"]))
				if series:
					ax.plot([int(r["scheduleOrdinal"]) for r in series],
							[accepted_float(r["signedDifferenceJson"], r["differenceStatus"]) for r in series],
							color=alternate_colors[alternate], linestyle=TRANSFORM_STYLES[transform], linewidth=0.8)
		ax.axhline(0, color="black", linewidth=0.5)
		ax.set_title(f"{fixture} / baseline / population SD", fontsize=9)
		ax.grid(True, alpha=0.2)
		ax.set_ylabel("W-alt minus W02 (USD/normalized-adjusted-close)")
		if i == 5: ax.set_xlabel("Scheduled candidate index")
	window_handles_c02 = [Line2D([0], [0], color=alternate_colors[w], label=f"alternate {w}; ref W02")
						  for w in ("W01", "W03", "W04")]
	fig.legend(handles=window_handles_c02 + transform_handles, loc="upper center", ncol=7)
	fig.suptitle("C02 full-window population-SD signed differences; not common-coordinate comparisons", y=1.005)
	fig.tight_layout(rect=(0, 0, 1, 0.985))
	record("c02_population_sd_differences.png", ["D05_C02_windows.csv"], fig)

	d06 = tables["D06_C03_common_coordinates.csv"]
	fig, axes = plt.subplots(6, 2, figsize=(15, 20), sharex=True, sharey="row")
	domain_styles = {"Levels": "-", "EndpointAlignedResiduals": "--", "FirstDifferences": "-.", "SecondDifferences": ":"}
	for i, fixture in enumerate(FIXTURES):
		for j, role in enumerate(ROLE_ORDER):
			ax = axes[i, j]
			for alternate in ("W01", "W03", "W04"):
				for domain in DOMAIN_ORDER:
					series = [r for r in d06 if r["fixtureId"] == fixture and r["variantId"] == "baseline"
							  and r["alternateWindow"] == alternate and r["transformationIdentifier"] == "E01"
							  and r["supportRole"] == role and r["domain"] == domain]
					series.sort(key=lambda r: int(r["scheduleOrdinal"]))
					if series:
						ys = []
						for row in series:
							item = json.loads(row["signedDifferenceSummaryJson"])
							ys.append(json_scalar(canonical_json(item.get("value"))) if item.get("value") else None)
						ax.plot([int(r["scheduleOrdinal"]) for r in series], ys,
								color=alternate_colors[alternate], linestyle=domain_styles[domain], linewidth=0.75)
			ax.axhline(0, color="black", linewidth=0.5)
			ax.set_title(f"{fixture} / {role}; E01", fontsize=8)
			ax.grid(True, alpha=0.2)
			if j == 0: ax.set_ylabel("Mean signed common-coordinate difference (USD/normalized-adjusted-close)")
			if i == 5: ax.set_xlabel("Scheduled candidate index")
	fig.legend(handles=window_handles_c02 + [Line2D([0], [0], color="black", linestyle=domain_styles[d], label=d)
											for d in DOMAIN_ORDER], loc="upper center", ncol=7)
	fig.suptitle("C03 common-coordinate signed differences; all-16 primary and pair-specific support separated (E01 display)", y=1.005)
	fig.tight_layout(rect=(0, 0, 1, 0.985))
	record("c03_common_coordinate_differences.png", ["D06_C03_common_coordinates.csv"], fig)

	d11 = tables["D11_agreement_summary.csv"]
	target = [r for r in d11 if r["fixtureId"] == "L04" and r["variantId"] == "baseline"
			  and r["referenceWindow"] == "W02" and r["alternateWindow"] == "W01"
			  and r["transformationIdentifier"] == "E01" and r["comparisonDomain"] == "Levels"]
	fig, axes = plt.subplots(1, 2, figsize=(13, 5), sharey=True)
	states = ("True", "False", "Unestablished", "Unavailable", "NotApplicable", "Failure")
	predicates = ("endpoint", "stencil", "context", "numerical")
	for ax, role in zip(axes, ROLE_ORDER):
		row = next((r for r in target if r["supportRole"] == role), None)
		if row is None:
			raise ValueError("selected D11 chart population is missing")
		x = list(range(len(predicates)))
		width = 0.13
		for k, state in enumerate(states):
			values = [int(row[f"{predicate}{state}Count"]) for predicate in predicates]
			ax.bar([z + (k - (len(states) - 1) / 2) * width for z in x], values, width=width, label=state)
		for z, predicate in enumerate(predicates):
			ax.text(z, max(int(row[f"{predicate}{state}Count"]) for state in states[:3]),
					f"n={row[f'{predicate}Denominator']}", ha="center", va="bottom", fontsize=8)
		ax.set_xticks(x, predicates, rotation=20)
		ax.set_title(role)
		ax.set_ylabel("Predicate point count")
		ax.grid(axis="y", alpha=0.2)
	axes[0].legend()
	fig.suptitle("D11 L04 baseline, W02 vs W01, E01 Levels; totals across all 23 scheduled origins\nCounts are descriptive, not independent samples")
	fig.tight_layout()
	record("d11_agreement_predicates.png", ["D11_agreement_summary.csv", "D11_selected_agreement.csv"], fig)

	coverage = tables["eligibility_coverage.csv"]
	fig, axes = plt.subplots(6, 3, figsize=(16, 20), sharex=True, sharey=True)
	variant_colors = {"baseline": "#1f77b4", "compressed-d180": "#ff7f0e", "delayed-d249": "#2ca02c"}
	for i, fixture in enumerate(FIXTURES):
		for j, variant in enumerate(VARIANTS):
			ax = axes[i, j]
			series = sorted([r for r in coverage if r["fixtureId"] == fixture and r["variantId"] == variant],
							key=lambda r: int(r["scheduleOrdinal"]))
			xs = [int(r["scheduleOrdinal"]) for r in series]
			ax.plot(xs, [int(r["eligibleConfigurationCount"]) for r in series], color=variant_colors[variant],
					marker="o", markersize=2, linewidth=0.8, label="eligible configurations (0–16)")
			matrix = [int(r["complete16Realized"] == "true") for r in series]
			secondary = ax.twinx()
			secondary.plot(xs, matrix, color="#555555", linestyle="--", linewidth=0.75, label="complete-16 realized")
			secondary.set_ylim(-0.1, 1.1)
			secondary.set_yticks([0, 1])
			ax.set_ylim(0, 17)
			ax.set_title(f"{fixture} / {variant}", fontsize=8)
			ax.grid(True, alpha=0.2)
			if j == 0: ax.set_ylabel("Eligible configurations")
			if i == 5: ax.set_xlabel("Scheduled candidate index")
	fig.suptitle("Eligibility and complete-16 realization are distinct; axes are scheduled candidate indices", y=1.005)
	coverage_handles = [Line2D([0], [0], color=variant_colors[v], linestyle=VARIANT_STYLES[v], label=v)
						for v in VARIANTS]
	coverage_handles.append(Line2D([0], [0], color="#555555", linestyle="--", label="complete-16 realized (secondary axis)"))
	fig.legend(handles=coverage_handles, loc="upper center", ncol=4, title="Variant line / complete-16 marker")
	fig.tight_layout(rect=(0, 0, 1, 0.985))
	record("eligibility_coverage.png", ["eligibility_coverage.csv", "D07_selected_membership.csv"], fig)
	return charts


def _output_file_inventory(directory: Path, skip: set[str] = frozenset()) -> list[dict]:
	results = []
	for path in sorted(directory.iterdir(), key=lambda p: p.name):
		if path.is_file() and path.name not in skip:
			digest, size = sha256_file(path)
			results.append({"path": path.name, "sha256": digest, "bytes": size})
	return results


def _clean_git_provenance() -> dict:
	revision = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=REPO_ROOT, text=True).strip()
	branch = subprocess.check_output(["git", "branch", "--show-current"], cwd=REPO_ROOT, text=True).strip()
	status = subprocess.check_output(["git", "status", "--porcelain", "--untracked-files=all"],
									 cwd=REPO_ROOT, text=True)
	if status:
		raise ValueError("analysis publication requires a clean committed research implementation")
	if branch != "draft/A2.1.2.2a.3.3-CP2.1":
		raise ValueError("analysis must run on draft/A2.1.2.2a.3.3-CP2.1")
	return {"revision": revision, "branch": branch, "workingTree": "clean"}


def _implementation_inventory() -> list[dict]:
	root = Path(__file__).resolve().parent
	paths = (root / "analysis.py", root / "analysis_tests.py", root / "requirements.txt",
			 root / "analysis_schema.v1.json", REPO_ROOT / ".gitattributes")
	output = []
	for path in paths:
		digest, size = sha256_file(path)
		output.append({"path": path.relative_to(REPO_ROOT).as_posix(), "sha256": digest, "bytes": size})
	return output


def _render_report(path: Path, summary: dict, tables: dict[str, list[dict]], charts: list[dict],
				   checks: list[dict], expected_controls: dict) -> None:
	control = [r for r in tables["baseline_terminal_controls.csv"]]
	values = {}
	for row in control:
		values[(row["fixtureId"], row["transformationIdentifier"], row["metricIdentifier"])] = row
	def find_row(rows: list[dict], **criteria) -> dict | None:
		return next((row for row in rows if all(row.get(key) == value for key, value in criteria.items())), None)
	def displayed(row: dict | None, value_key: str, status_key: str) -> str:
		if row is None:
			return "NA [Unavailable]"
		value = accepted_float(row.get(value_key, NULL), row.get(status_key, "Unavailable"))
		text = "NA" if value is None else f"{value:.9g}"
		return f"{text} [{row.get(status_key, 'Unavailable')}]"
	d04 = tables["D04_C01_transformations.csv"]
	d07 = tables["D07_selected_membership.csv"]
	d04_by_role = {role: _c01_population_view(d04, d07, role)
		for role in ("complete-fourway-primary", "pair-specific-supplementary")}
	c01_lines = []
	for role in ("complete-fourway-primary", "pair-specific-supplementary"):
		role_rows = d04_by_role[role]
		c01_lines.extend([f"### Baseline W02 — {role}", "",
			"| Fixture | SMA | Roughness ratio (status; realized/expected support) | Roughness reduction (status) | Direction agreement (status; matching/total pairs) | Direction contingency (row-major 3×3) | Net-change difference (status) |",
			"|---|---|---|---|---|---|---|"])
		for fixture in FIXTURES:
			for transform in TRANSFORMS[1:]:
				common = {"fixtureId": fixture, "variantId": "baseline", "scheduleOrdinal": str(TERMINAL_CANDIDATE),
					"windowIdentifier": "W02", "transformationIdentifier": transform, "populationRole": role}
				ratio = find_row(role_rows, **common, metricIdentifier=METRIC_C01_RATIO)
				reduction = find_row(role_rows, **common, metricIdentifier=METRIC_C01_REDUCTION)
				direction = find_row(role_rows, **common, metricIdentifier=METRIC_C01_DIRECTION)
				net_change = find_row(role_rows, **common, metricIdentifier=METRIC_C01_NET_CHANGE)
				ratio_nd = f"{ratio['viewRealizedCount']}/{ratio['viewExpectedCount']}" if ratio and ratio["viewRealizedCount"] != NULL else "NA"
				direction_nd = _direction_contingency_count_label(direction)
				contingency = direction["directionContingencyJson"] if direction and direction["viewStatus"] != "Unavailable" else NULL
				c01_lines.append(f"| {fixture} | {transform} | {displayed(ratio, 'viewValueJson', 'viewStatus')}; {ratio_nd} | "
					f"{displayed(reduction, 'viewValueJson', 'viewStatus')} | {displayed(direction, 'viewValueJson', 'viewStatus')}; {direction_nd} | "
					f"`{contingency}` | {displayed(net_change, 'viewValueJson', 'viewStatus')} |")
		c01_lines.append("")
	d05 = tables["D05_C02_windows.csv"]
	c02_lines = ["| Fixture | Alternate | W02 reference (value/status; n; start) | Alternate (value/status; n; start) | Signed alternate−W02 (value/status; unit) |",
		"|---|---|---|---|---|"]
	for fixture in FIXTURES:
		for alternate in ("W01", "W03", "W04"):
			row = find_row(d05, fixtureId=fixture, variantId="baseline", scheduleOrdinal=str(TERMINAL_CANDIDATE),
				referenceWindow="W02", alternateWindow=alternate, transformationIdentifier="E01", metricIdentifier=METRIC_C02_SD)
			if row is None:
				c02_lines.append(f"| {fixture} | {alternate} | NA | NA | NA |")
				continue
			ref = f"{displayed(row, 'referenceValueJson', 'referenceStatus')}; n={row['referenceOutputCount']}; {row['referenceFittingStart']}"
			alt = f"{displayed(row, 'alternateValueJson', 'alternateStatus')}; n={row['alternateOutputCount']}; {row['alternateFittingStart']}"
			diff = displayed(row, "signedDifferenceJson", "differenceStatus")
			c02_lines.append(f"| {fixture} | {alternate} | {ref} | {alt} | {diff}; {row['unit']} |")
	d06 = tables["D06_C03_common_coordinates.csv"]
	c03_lines = ["| Fixture | Domain | Support role | Signed mean difference (status; points/realized) | Unit |",
		"|---|---|---|---|---|"]
	for fixture in FIXTURES:
		for domain in DOMAIN_ORDER:
			for role in ROLE_ORDER:
				row = find_row(d06, fixtureId=fixture, variantId="baseline", scheduleOrdinal=str(TERMINAL_CANDIDATE),
					referenceWindow="W02", alternateWindow="W01", transformationIdentifier="E01",
					domain=domain, supportRole=role)
				if row is None:
					c03_lines.append(f"| {fixture} | {domain} | {role} | NA | NA |")
					continue
				item = json.loads(row["signedDifferenceSummaryJson"])
				value_json = canonical_json(item["value"]) if item.get("value") else NULL
				value = accepted_float(value_json, row["status"])
				label = "NA" if value is None else f"{value:.9g}"
				c03_lines.append(f"| {fixture} | {domain} | {role} | {label} [{row['status']}]; "
					f"{row['pointEvidenceCount']}/{row['realizedSupportCount']} | {row['unit']} |")
	d11_rows = tables["D11_agreement_summary.csv"]
	d11_lines = ["| Support role | Predicate | True | False | Unestablished | Unavailable | Not applicable | Failure | Exact denominator | Row statuses |",
		"|---|---|---:|---:|---:|---:|---:|---:|---:|---|"]
	selected_d11 = find_row(d11_rows, fixtureId="L04", variantId="baseline", referenceWindow="W02",
		alternateWindow="W01", transformationIdentifier="E01", comparisonDomain="Levels")
	if selected_d11 is not None:
		for role in ROLE_ORDER:
			row = find_row(d11_rows, fixtureId="L04", variantId="baseline", referenceWindow="W02",
				alternateWindow="W01", transformationIdentifier="E01", comparisonDomain="Levels", supportRole=role)
			for predicate in ("endpoint", "stencil", "context", "numerical"):
				d11_lines.append(f"| {role} | {predicate} | {row[f'{predicate}TrueCount']} | {row[f'{predicate}FalseCount']} | "
					f"{row[f'{predicate}UnestablishedCount']} | {row[f'{predicate}UnavailableCount']} | "
					f"{row[f'{predicate}NotApplicableCount']} | {row[f'{predicate}FailureCount']} | "
					f"{row[f'{predicate}Denominator']} | `{row['rowStatusCountsJson']}` |")
	theoretical_lines = ["| Fixture/component | Period | Width | Gain | Output amplitude | Phase (radians) | Delay (observations) |",
		"|---|---:|---:|---:|---:|---:|---:|"]
	for row in tables["analytical_theoretical_controls.csv"]:
		theoretical_lines.append(f"| {row['fixtureId']} {row['component']} | {row['periodObservations']} | "
			f"{row['smaWidthObservations']} | {float(row['idealAmplitudeGain']):.9g} | "
			f"{float(row['idealOutputAmplitude']):.9g} | {row['phaseRadians']} | {row['phaseDelayObservations']} |")
	origin_range_lines = ["| Fixture | Variant | W02/E01 metric | Minimum–maximum | Valid origins/scheduled | Status counts |",
		"|---|---|---|---|---:|---|"]
	metric_labels = {METRIC_MEAN: "Mean", METRIC_SD: "Population SD", METRIC_RMS_D1: "RMS first difference",
		METRIC_RMS_D2: "RMS second difference", METRIC_NET_CHANGE: "Net change"}
	for row in tables["D03_all_origin_ranges.csv"]:
		valid_values = row["minimumValue"] != NULL and row["maximumValue"] != NULL
		range_text = (f"{float(row['minimumValue']):.9g}–{float(row['maximumValue']):.9g} {row['unit']}"
			if valid_values else f"NA [{row['unit']}]")
		origin_range_lines.append(f"| {row['fixtureId']} | {row['variantId']} | {metric_labels[row['metricIdentifier']]} | "
			f"{range_text} | {row['validOriginCount']}/{row['scheduledOriginCount']} | `{row['statusCountsJson']}` |")
	lines = [
		"# Aetherion A2.1.2.2a.3.3 CP2.1 — Mathematical Control Signals",
		"",
		f"**Analysis identity:** `{summary.get('analysisIdentity', 'computed-in-manifest')}`<br>",
		f"**Research implementation revision:** `{summary['implementation']['revision']}`<br>",
		"**HF1 merge / CP2.1 synchronized starting revision:** `5edc9e9950b2aa2d32ecf7923a719a88915defe1`<br>",
		"**Predeclared expectations revision:** `94416d7a7553eb8722f7d4618ba59904045f47c4`<br>",
		f"**Accepted D01–D10 identity:** `{EXPECTED_ORIGINAL_IDENTITY}`<br>",
		f"**Accepted D11 identity:** `{EXPECTED_D11_IDENTITY}`<br>",
		"**Scope:** descriptive synthetic-control research only; no production numerical execution, evidence regeneration, predictive modeling, or configuration selection.",
		"",
		"## Scientific questions and method",
		"",
		"The investigation describes how rolling-63/126/252-observation windows and expanding history interact with Identity, SMA2, SMA3, and SMA5 for L01–L06. Baseline is the mathematical control; compressed-D180 and delayed-D249 are qualifications. Candidate indices are scheduled origins, not calendar-day windows. All quantitative tables retain accepted source row associations, status, support, counts, units, and source identities. D09 displays use the deterministic terminal scheduled candidate index 22 for every experiment, selected before viewing plots; this gives the common longest accepted history rather than a favorable waveform.",
		"",
		"The frozen, pre-outcome expectations are recorded in `Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_1_PREDECLARED_EXPECTATIONS.md`. They include constant preservation and zero derivatives; linear SMA displacement `b(m−1)/2` with first-difference slope preservation; alternating SMA2 cancellation and odd-width attenuation; the ideal trailing-SMA frequency response for L05/L06, qualified for six-decimal source rounding and binary64 arithmetic. Independent finite-value checks use the accepted `1e−10 + 1e−11·max(|actual|,|reference|)` tolerance. No tolerance was adjusted after outcome inspection.",
		"",
		"## Accepted evidence and scope reconciliation",
		"",
		f"Read-only full verification completed before analysis: D01–D10 identity `{EXPECTED_ORIGINAL_IDENTITY}`, 11 datasets, 2,617,590 rows, 1,509,068,518 bytes, {summary['verification']['originalVerificationElapsedSeconds']:.3f}s; accepted-complete D11 identity `{EXPECTED_D11_IDENTITY}`, 99,360 rows / 73,246,551 bytes, `acceptedComplete=true`, all 99,360 D06 associations reconciled, {summary['verification']['d11VerificationElapsedSeconds']:.3f}s. Analysis-time byte verification covered every accepted dataset and external manifest/report; it took {summary['inputVerification']['elapsedSeconds']:.3f}s.",
		"",
		"Selected inventory reconciles to 18 experiments, 414 scheduled origins, 6,624 configuration slots, 4,866 eligible/attempted/successful configurations, 1,758 ineligible configurations, zero failures, 33,696 aggregate records, and 775,008 aggregate-origin associations. The three baseline fixtures each contain 271 successful eligible cells; each compressed and delayed variant contains 270. Eligible is not interchangeable with complete-16 membership; `eligibility_coverage.csv` reports both per scheduled candidate.",
		"",
		"## Quantitative observations: baseline terminal W02 controls",
		"",
		"The following table is read from accepted D03 scalar metrics at scheduled candidate index 22; values are not recomputed. `NA` indicates the accepted status/value was not drawable, not zero.",
		"",
		"| Fixture | Transform | Mean | Population SD | RMS first difference | RMS second difference | Residual RMS | Net change |",
		"|---|---:|---:|---:|---:|---:|---:|---:|",
	]
	metric_cols = ((METRIC_MEAN, "mean"), (METRIC_SD, "sd"), (METRIC_RMS_D1, "rms1"),
				   (METRIC_RMS_D2, "rms2"), (METRIC_RESIDUAL_RMS, "residualRms"), (METRIC_NET_CHANGE, "netChange"))
	for fixture in FIXTURES:
		for transform in TRANSFORMS:
			cells = []
			for metric, _label in metric_cols:
				row = values.get((fixture, transform, metric))
				cells.append("NA" if not row or accepted_float(row["valueJson"], row["status"]) is None
							 else f"{accepted_float(row['valueJson'], row['status']):.9g}")
			lines.append(f"| {fixture} | {transform} | " + " | ".join(cells) + " |")
	lines.extend(["", "### Family interpretations and expectation classifications", ""])
	for fixture in FIXTURES:
		rows = [row for row in checks if row["fixtureId"] == fixture]
		classes = Counter(row["classification"] for row in rows)
		unexpected = sum(classes[k] for k in classes if k.startswith("Unexpected"))
		consistent = classes.get("Consistent with analytical expectation", 0) + classes.get(
			"Consistent after accounting for support or source representation", 0)
		lines.append(f"- **{fixture}:** {consistent} endpoint/residual/derivative checks were consistent with the frozen control or its declared support/source representation; {classes.get('Not applicable under observed support', 0)} not applicable; {unexpected} unexpected. See `analytical_expectation_checks.csv` for every expected/observed value and tolerance.")
	lines.extend([
		"",
		"L01 is interpreted against exact constant preservation; zero roughness ratios/reductions with zero Identity denominator remain undefined in D04, not zero or one. L02/L03 are sign-reflection controls; endpoint level displacement is distinct from slope preservation. L04 cancellation/attenuation is descriptive and is not labeled beneficial. L05/L06 are compared both with the ideal response and with the trailing mean of the frozen rounded source representation; no exact ideal sinusoidal claim is made for rounded source values. Full-window descriptive SD changes with finite support/cycle count and does not imply a common-coordinate effect.",
		"",
		"The `analytical_expectation_checks.csv` classifications use: consistent with analytical expectation; consistent after accounting for support/source representation; not applicable under support; or unexpected and requiring investigation. A discrepancy outside the accepted independent numerical tolerance would block the affected interpretation; production code was not modified.",
		"",
		"## C01 transformation sensitivity",
		"",
		"`D04_C01_transformations.csv` preserves complete-four-way primary and pair-specific supplementary populations separately, including exact expected/realized counts, direction contingency arrays, ratios, reductions, net-change differences, statuses, and source rows. `c01_roughness_ratios.png` and `c01_direction_agreement.png` show baseline-origin trajectories with support role faceted. Undefined ratios/reductions are gaps. Compressed and delayed data remain available in the source table and are not pooled with baseline.",
		"",
		"For L04 the alternating fixture directly exposes even-width cancellation and odd-width attenuation. Interpret direction agreement together with the 3×3 contingency counts and denominators; an agreement fraction alone conceals direction-class occupancy. Complete-four-way and pair-specific counts are not interchangeable.",
		"",
		"## C02 full-window sensitivity",
		"",
		"`D05_C02_windows.csv` preserves W02 and alternate W01/W03/W04 full-window values/statuses, signed differences, units, fitting boundaries, and output counts. The population-SD display is a full-window example only; it is not a common-coordinate comparison. Other accepted full-window metrics remain in the table. `c02_population_sd_differences.png` plots baseline SD differences by scheduled origin; gaps preserve unavailable/undefined statuses.",
		"",
		"## C03 common-coordinate sensitivity and D11 agreement",
		"",
		"`D06_C03_common_coordinates.csv` retains Levels, endpoint-aligned residuals, first differences, and second differences with expected/realized support identities/counts and point-evidence counts. `matrix-wide-primary-all-16` remains separate from `pair-specific-supplementary`. The plotted E01 view is a deterministic subset for legibility; all four domains, windows, transformations, roles, and variants are in the source table. These values are common-coordinate summaries, unlike C02.",
		"",
		"`D11_agreement_summary.csv` sums the accepted true/false/unestablished/unavailable/not-applicable/failure counts and exact denominators across the explicitly identified 23 scheduled origins within each population. The D11 chart uses L04 baseline, W02 vs W01, E01 Levels for a deterministic alternating-control view. Endpoint, ordered-stencil, exact-local-context, and numerical predicates are independent: numerical equality does not imply matching context. Zero-point and unavailable statuses are not false observations.",
		"",
		"## Charts, tables, and provenance",
		"",
		"Every PNG is linked to one or more machine-readable source tables in `analysis_manifest.v1.json`. The chart inventory is:",
		"",
	])
	for chart in charts:
		lines.append(f"- `{chart['path']}` — source: {', '.join(f'`{name}`' for name in chart['sourceTables'])}; {chart['bytes']} bytes; PNG encoding is environment-dependent.")
	lines.extend([
		"", "All CSVs are UTF-8, LF-terminated, deterministic, and preserve accepted source values/status fields; only explicitly labeled derived summaries are calculated by this research implementation. The manifest binds both accepted extraction identities, the full accepted input digest inventory, selected experiment inventory, implementation/schema digests, deterministic table digests, chart digests/source associations, and this report. PNG hashes are provenance records but excluded from the deterministic analysis identity.",
		f"The isolated plotting stack is pinned in `Aetherion/research/cp2_1/requirements.txt`; recorded versions: `{canonical_json(summary['plottingDependencies'])}`. It is not a production dependency.",
		"", "## Resource observations", "",
		f"Analysis elapsed time (selected table streaming, D09 selective retrieval, and derived summaries): {summary['resources']['analysisElapsedSeconds']:.3f}s. Chart generation: {summary['resources']['chartGenerationElapsedSeconds']:.3f}s. Selective D09 query calls: {summary['resources']['d09QueryCalls']} ({summary['resources']['d09QueriesByMode']}); accepted segment reads observed: {summary['resources']['d09SegmentReads']}. Peak process working set observed: {summary['resources']['memory'].get('peakObservedWorkingSetBytes', 'unavailable')} bytes. Gzip CSV artifacts: {summary['resources']['tableBytes']} bytes; decoded deterministic CSV content: {summary['resources']['tableContentBytes']} bytes; PNGs: {summary['resources']['chartBytes']} bytes. These are measurements, not guaranteed memory/time bounds.",
		"", "## Limitations and CP2.2 readiness", "",
		"The study contains six deterministic synthetic fixtures and three accepted source variants, not a population sample. Scheduled origins and overlapping windows are dependent; no p-values, confidence intervals, significance, or independent-replication claims are made. L05/L06 source rounding and binary64 trigonometry limit ideal-waveform exactness. Detailed D09 charts use the common terminal candidate index only; comprehensive availability characterization remains CP2.4. C03 chart display uses E01 for legibility while the accepted table is complete. There is no FFT, spectral peak detection, curve fitting, forecasting, real-market evidence, or preferred window/transformation selection.",
		"No independently verified backup of the external accepted artifact root is available; local results are not a durable archive. The inherited 667-test C# regression and TensorSpace T5 verification remain accepted prior evidence and were not rerun for CP2.1.",
		"", "CP2.1 delivers descriptive evidence and reusable conventions; it does not begin CP2.2. Subsequent investigation may use these accepted source tables, schemas, chart conventions, and deterministic provenance pattern after scientific review. No production changes, TensorSpace changes, evidence regeneration, or numerical experiment reruns occurred.",
		"",
	])
	idx = lines.index("### Family interpretations and expectation classifications")
	lines[idx:idx] = ["### Ideal periodic and alternating controls", "",
		"The next table is the predeclared ideal response, not an observed production result. L05 uses a rounded period-20 component; L06 combines rounded period-18 and period-7 components. The accepted full-window lengths span 3.15/6.3/12.6 period-20 cycles and 3.5/7/14 period-18 plus 9/18/36 period-7 cycles for W01/W02/W03.",
		"", *theoretical_lines, ""]
	idx = lines.index("## Quantitative observations: baseline terminal W02 controls")
	lines[idx:idx] = ["## All-origin source-variant ranges", "",
		"The following W02/E01 ranges use each of the 23 scheduled origins separately for every fixture and source variant. Each range is descriptive across overlapping, dependent origins—not a sampling interval or inferential estimate. Undefined, unavailable, and ineligible statuses remain distinct; variants are not pooled. The accepted scalar values are in `D03_selected_metrics.csv.gz`, while `D03_all_origin_ranges.csv.gz` binds every origin to its D02 eligibility row and, where a metric exists, its D03 source row.",
		"", *origin_range_lines, ""]
	idx = lines.index("## C02 full-window sensitivity")
	lines[idx:idx] = ["", *c01_lines]
	idx = lines.index("## C03 common-coordinate sensitivity and D11 agreement")
	lines[idx:idx] = ["", "| Fixture | Alternate | W02 reference (value/status; n; start) | Alternate (value/status; n; start) | Signed alternate−W02 (value/status; unit) |",
		"|---|---|---|---|---|", *c02_lines[2:], ""]
	idx = lines.index("## Charts, tables, and provenance")
	lines[idx:idx] = ["### Terminal-origin C03 level/residual/derivative differences", "",
		"For each baseline fixture, the table is W02 versus W01, E01, scheduled candidate 22; the two accepted support roles remain separate.",
		"", *c03_lines, "", "### D11 predicate counts across 23 scheduled origins", "",
		"The exact denominators below sum only within each identified fixture/variant/window pair/transformation/domain/support-role population. They do not represent independent origins.",
		"", *d11_lines, ""]
	report_text = "\n".join(lines)
	for table_name in tables:
		report_text = report_text.replace(f"`{table_name}`", f"`{table_name}.gz`")
	report_text = report_text.replace("All CSVs are UTF-8, LF-terminated, deterministic",
		"All `.csv.gz` tables contain deterministic UTF-8, LF-terminated CSV content")
	path.write_text(report_text, encoding="utf-8", newline="\n")


def _analysis_identity(provenance: dict) -> str:
	payload = json.loads(canonical_json(provenance))
	for key in ("charts", "report", "resourceObservations", "analysisIdentity", "inputVerification"):
		payload.pop(key, None)
	verification = payload.get("verification", {})
	verification.pop("originalVerificationElapsedSeconds", None)
	verification.pop("d11VerificationElapsedSeconds", None)
	implementation = payload.get("implementation", {})
	implementation.pop("platform", None)
	implementation.pop("matplotlibVersion", None)
	implementation.pop("plottingDependencyVersions", None)
	return ANALYSIS_IDENTITY_SCHEMA + ":" + hashlib.sha256(canonical_json(payload).encode("utf-8")).hexdigest()


def _publish_staging_directory(staging: Path, output: Path) -> None:
	if output.exists():
		raise ValueError(f"publication destination already exists: {output}")
	try:
		os.replace(staging, output)
	except Exception:
		if staging.exists():
			shutil.rmtree(staging)
		raise


def run_analysis(original_output: Path, d11_output: Path, artifact_root: Path, ledger: Path,
				 source_fixtures: Path, output: Path, compact_manifest_path: Path,
				 d11_summary_path: Path, committed_schema_path: Path, d11_schema_path: Path,
				 original_verification_seconds: float, d11_verification_seconds: float,
				 report_copy_path: Path) -> dict:
	if output.exists():
		raise ValueError(f"analysis output destination already exists: {output}")
	if report_copy_path.exists():
		raise ValueError(f"scientific report destination already exists: {report_copy_path}")
	implementation = _clean_git_provenance()
	tooling = _implementation_inventory()
	input_started = time.perf_counter()
	input_verification = verify_inputs(original_output, d11_output, compact_manifest_path, d11_summary_path,
									   committed_schema_path, d11_schema_path)
	input_verification["elapsedSeconds"] = time.perf_counter() - input_started
	compact = _read_json(compact_manifest_path)
	d11_summary = _read_json(d11_summary_path)
	analysis_started = time.perf_counter()
	selected = _selected_keys()
	original_tables = {}
	for dataset_id in ("D01", "D02", "D03", "D04", "D05", "D06", "D07", "D07C", "D08", "D10"):
		path = original_output / extraction.DATASET_FILES[dataset_id]
		original_tables[dataset_id] = _read_selected_csv(path, dataset_id, selected, EXPECTED_ORIGINAL_IDENTITY)
	d11_rows = _read_selected_csv(d11_output / "D11_c03_agreement_predicates.csv", "D11",
								  selected, EXPECTED_D11_IDENTITY)
	inventory, coverage, selected_inventory_digest = _verify_selected_inventory(
		original_tables["D01"], original_tables["D02"], original_tables["D06"],
		original_tables["D07"], original_tables["D08"], d11_rows)
	if len(original_tables["D04"]) != 19872 or len(original_tables["D05"]) != 69552 or len(d11_rows) != 39744:
		raise ValueError("selected comparison row counts differ from the accepted scope")

	session_dates = (source_fixtures / "long_history_session_dates.txt").read_bytes()
	if hashlib.sha256(session_dates).hexdigest() != EXPECTED_DATE_LIST_SHA256 or len(session_dates) != 5687:
		raise ValueError("frozen session-date list digest/size differs from accepted source calendar")
	dates = session_dates.decode("ascii").splitlines()
	date_to_ordinal = {date: ordinal for ordinal, date in enumerate(dates)}
	for row in inventory:
		source_path = source_fixtures / _source_filename(row["fixtureId"], row["variantId"])
		source_digest, _ = sha256_file(source_path)
		if source_digest != row["sourceChecksumSha256"]:
			raise ValueError(f"selected frozen fixture source digest differs from D01 for {row['fixtureId']}/{row['variantId']}")
	query_tables, d09_diagnostics = _query_d09(artifact_root, ledger, original_tables["D01"],
		original_tables["D02"], date_to_ordinal)
	d11_summary_rows = _aggregate_d11(d11_rows)
	theoretical_control_rows = _theoretical_control_table()
	control_rows = _make_control_table(original_tables["D03"])
	origin_range_rows = _make_origin_range_table(original_tables["D03"], original_tables["D02"])
	checks = _make_expectation_checks(query_tables["waveform_levels.csv"],
		query_tables["waveform_residuals.csv"], query_tables["waveform_differences.csv"], date_to_ordinal)
	analysis_elapsed = time.perf_counter() - analysis_started

	tables = {
		"scope_inventory.csv": inventory,
		"eligibility_coverage.csv": coverage,
		"D03_selected_metrics.csv": original_tables["D03"],
		"D04_C01_transformations.csv": original_tables["D04"],
		"D05_C02_windows.csv": original_tables["D05"],
		"D06_C03_common_coordinates.csv": original_tables["D06"],
		"D07_selected_membership.csv": original_tables["D07"],
		"D07C_selected_coverage.csv": original_tables["D07C"],
		"D08_selected_aggregates.csv": original_tables["D08"],
		"D10_selected_annotations.csv": original_tables["D10"],
		"D11_selected_agreement.csv": d11_rows,
		"D11_agreement_summary.csv": d11_summary_rows,
		"C03_D11_agreement_predicate_counts.csv": d11_summary_rows,

		"baseline_terminal_controls.csv": control_rows,
		"D03_all_origin_ranges.csv": origin_range_rows,
		"analytical_theoretical_controls.csv": theoretical_control_rows,
		"analytical_expectation_checks.csv": checks,
		**query_tables,
	}
	destination_parent = output.parent
	destination_parent.mkdir(parents=True, exist_ok=True)
	staging = Path(tempfile.mkdtemp(prefix=f".{output.name}.staging-", dir=destination_parent))
	try:
		_write_plot_tables(tables, staging)
		chart_started = time.perf_counter()
		charts = _render_charts(tables, staging, date_to_ordinal)
		chart_elapsed = time.perf_counter() - chart_started
		table_files = [item for item in _output_file_inventory(staging) if item["path"].endswith(".csv.gz")]
		table_digest_material = []
		for item in table_files:
			content_sha256, content_bytes = _gzip_content_digest(staging / item["path"])
			table_digest_material.append({**item, "contentSha256": content_sha256, "contentBytes": content_bytes})
		schema_digest, schema_bytes = sha256_file(Path(__file__).resolve().parent / "analysis_schema.v1.json")
		source_manifest_digest, source_manifest_bytes = sha256_file(source_fixtures / "long_history_source_manifest.v1.json")
		source_calendar = {"path": "long_history_session_dates.txt", "sha256": EXPECTED_DATE_LIST_SHA256,
						   "bytes": len(session_dates), "scheduledSessionCount": len(dates)}
		evidence_inputs = {
			"originalExtractionIdentity": EXPECTED_ORIGINAL_IDENTITY,
			"d11ExtractionIdentity": EXPECTED_D11_IDENTITY,
			"originalDatasets": input_verification["originalDatasets"],
			"d11Datasets": input_verification["d11Datasets"],
			"externalManifestsAndReports": input_verification["boundReportsAndManifests"],
			"sourceManifest": {"path": "long_history_source_manifest.v1.json", "sha256": source_manifest_digest,
							   "bytes": source_manifest_bytes},
			"sourceCalendar": source_calendar,
		}
		provenance = {
			"schema": ANALYSIS_SCHEMA, "schemaVersion": 1,
			"implementation": {**implementation, "tooling": tooling,
								"pythonVersion": platform.python_version(),
								"platform": platform.platform(), "matplotlibVersion": _matplotlib_version(),
								"plottingDependencyVersions": _plotting_dependency_versions()},
			"analysisSchema": {"path": "analysis_schema.v1.json", "sha256": schema_digest, "bytes": schema_bytes},
			"acceptedInputs": evidence_inputs,
			"selectedExperimentInventorySha256": selected_inventory_digest,
			"selectedExperimentInventory": [{k: row[k] for k in ("fixtureId", "variantId", "scheduledOrigins",
				"configurationSlots", "eligibleConfigurations", "attemptedConfigurations", "successfulConfigurations",
				"ineligibleConfigurations", "failedConfigurations", "aggregateRecords", "aggregateOriginAssociations")}
				for row in inventory],
			"deterministicTables": table_digest_material,
			"scientificExpectations": {"protocol": "Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_1_PREDECLARED_EXPECTATIONS.md",
				"independentAbsoluteTolerance": 1e-10, "independentRelativeTolerance": 1e-11,
				"terminalScheduledCandidateIndex": TERMINAL_CANDIDATE,
				"representativeSelectionRule": "same terminal scheduled candidate index 22 for all selected experiments; fixed before chart inspection"},
			"chartConventions": {"windowColors": WINDOW_COLORS, "transformationLineStyles": TRANSFORM_STYLES,
				"variantLineStyles": VARIANT_STYLES, "scheduledAxes": "candidate indices for trajectory charts; scheduled-session ordinals for D09 waveforms",
				"missingValues": "status-preserving gaps", "supportRoles": "separate roles/facets"},
			"charts": charts,
			"report": {"path": "A2_1_2_2A_3_3_CP2_1_MATHEMATICAL_CONTROL_SIGNALS.md"},
			"verification": {"originalVerificationElapsedSeconds": original_verification_seconds,
				"d11VerificationElapsedSeconds": d11_verification_seconds,
				"acceptedComplete": True, "acceptedD06RowsReconciled": 99360},
			"inputVerification": input_verification,
			"resourceObservations": {"analysisElapsedSeconds": analysis_elapsed,
				"chartGenerationElapsedSeconds": chart_elapsed,
				"d09QueryCalls": d09_diagnostics["queryCalls"], "d09QueriesByMode": d09_diagnostics["queriesByMode"],
				"d09SegmentReads": d09_diagnostics["segmentReads"], "memory": _memory_observation(),
				"tableBytes": sum(item["bytes"] for item in table_files),
			"tableContentBytes": sum(item["contentBytes"] for item in table_digest_material),
				"chartBytes": sum(item["bytes"] for item in charts),
				"outputStorageConfigurable": True},
		}
		analysis_identity = _analysis_identity(provenance)
		provenance["analysisIdentity"] = analysis_identity
		report_summary = {"analysisIdentity": analysis_identity, "implementation": implementation,
			"plottingDependencies": provenance["implementation"]["plottingDependencyVersions"],
			"verification": provenance["verification"], "inputVerification": input_verification,
			"resources": provenance["resourceObservations"]}
		_render_report(staging / "A2_1_2_2A_3_3_CP2_1_MATHEMATICAL_CONTROL_SIGNALS.md",
					   report_summary, tables, charts, checks, {})
		report_digest, report_bytes = sha256_file(staging / "A2_1_2_2A_3_3_CP2_1_MATHEMATICAL_CONTROL_SIGNALS.md")
		provenance["report"].update({"sha256": report_digest, "bytes": report_bytes,
									 "scientificReportAssociation": analysis_identity,
									 "copyRelativePath": report_copy_path.relative_to(REPO_ROOT).as_posix(),
									 "copySha256": report_digest, "copyBytes": report_bytes})
		manifest_path = staging / "analysis_manifest.v1.json"
		manifest_path.write_text(json.dumps(provenance, ensure_ascii=False, sort_keys=True,
											indent=2, allow_nan=False) + "\n", encoding="utf-8", newline="\n")
		# Re-read all staged output bindings before the atomic directory publication.
		verify_analysis_output(staging, verify_external_report=False)
		_publish_analysis_and_report(staging, output, report_copy_path,
			(staging / provenance["report"]["path"]).read_bytes())
		return {"analysisIdentity": analysis_identity, "publishedOutput": str(output),
				"tableCount": len(table_files), "chartCount": len(charts),
				"tableBytes": provenance["resourceObservations"]["tableBytes"],
				"chartBytes": provenance["resourceObservations"]["chartBytes"],
				"manifestBytes": (output / "analysis_manifest.v1.json").stat().st_size,
				"reportSha256": report_digest, "scientificReportCopy": str(report_copy_path),
				"d09QueryCalls": d09_diagnostics["queryCalls"],
				"analysisElapsedSeconds": analysis_elapsed, "chartGenerationElapsedSeconds": chart_elapsed}
	except Exception:
		if staging.exists():
			shutil.rmtree(staging)
		raise


def _matplotlib_version() -> str:
	try:
		import matplotlib
		return matplotlib.__version__
	except ImportError as error:
		raise RuntimeError("install the pinned research-only plotting dependency from requirements.txt") from error


def _plotting_dependency_versions() -> dict:
	packages = ("contourpy", "cycler", "fonttools", "kiwisolver", "matplotlib", "numpy",
		"packaging", "pillow", "pyparsing", "python-dateutil", "tzdata")
	return {name: importlib.metadata.version(name) for name in packages}


def verify_analysis_output(directory: Path, verify_external_report: bool = True) -> dict:
	manifest_path = directory / "analysis_manifest.v1.json"
	manifest = _read_json(manifest_path)
	if manifest.get("schema") != ANALYSIS_SCHEMA or manifest.get("schemaVersion") != 1:
		raise ValueError("analysis manifest schema is unsupported")
	if manifest.get("acceptedInputs", {}).get("originalExtractionIdentity") != EXPECTED_ORIGINAL_IDENTITY:
		raise ValueError("analysis manifest original extraction identity mismatch")
	if manifest.get("acceptedInputs", {}).get("d11ExtractionIdentity") != EXPECTED_D11_IDENTITY:
		raise ValueError("analysis manifest D11 identity mismatch")
	schema_path = Path(__file__).resolve().parent / "analysis_schema.v1.json"
	schema_digest, schema_bytes = sha256_file(schema_path)
	if manifest.get("analysisSchema") != {"path": "analysis_schema.v1.json", "sha256": schema_digest,
										  "bytes": schema_bytes}:
		raise ValueError("analysis schema association differs from committed schema bytes")
	table_paths = {item["path"] for item in manifest.get("deterministicTables", [])}
	for item in manifest.get("deterministicTables", []):
		table_path = directory / item["path"]
		_assert_digest(table_path, item["sha256"], item["bytes"])
		if item["path"].endswith(".csv.gz"):
			content_sha256, content_bytes = _gzip_content_digest(table_path)
			if (content_sha256, content_bytes) != (item.get("contentSha256"), item.get("contentBytes")):
				raise ValueError(f"deterministic CSV content digest/size mismatch: {item['path']}")
	for chart in manifest.get("charts", []):
		_assert_digest(directory / chart["path"], chart["sha256"], chart["bytes"])
		if not chart.get("sourceTables") or not set(chart["sourceTables"]).issubset(table_paths):
			raise ValueError(f"chart source-table association is missing: {chart['path']}")
	report = manifest.get("report", {})
	_assert_digest(directory / report["path"], report["sha256"], report["bytes"])
	if report.get("scientificReportAssociation") != manifest.get("analysisIdentity"):
		raise ValueError("analysis report association does not match analysis identity")
	if verify_external_report and report.get("copyRelativePath"):
		copy_path = REPO_ROOT / Path(report["copyRelativePath"])
		_assert_digest(copy_path, report["copySha256"], report["copyBytes"])
	identity = _analysis_identity(manifest)
	if identity != manifest.get("analysisIdentity"):
		raise ValueError("analysis identity does not match its deterministic provenance")
	return {"analysisIdentity": identity, "tableCount": len(manifest.get("deterministicTables", [])),
			"chartCount": len(manifest.get("charts", [])), "acceptedInputsVerified": True}


def run_atomic_publication(output: Path, build) -> object:
	"""Build to a sibling staging directory and publish only after successful completion."""
	if output.exists():
		raise ValueError(f"publication destination already exists: {output}")
	output.parent.mkdir(parents=True, exist_ok=True)
	staging = Path(tempfile.mkdtemp(prefix=f".{output.name}.staging-", dir=output.parent))
	try:
		result = build(staging)
		_publish_staging_directory(staging, output)
		return result
	except Exception:
		if staging.exists():
			shutil.rmtree(staging)
		raise


def _publish_analysis_and_report(staging: Path, output: Path, report_copy_path: Path,
								 report_content: bytes) -> None:
	_publish_staging_directory(staging, output)
	report_published = False
	try:
		_atomic_write_bytes(report_copy_path, report_content)
		report_published = True
		verify_analysis_output(output)
	except Exception:
		if report_published and report_copy_path.exists():
			report_copy_path.unlink()
		if output.exists():
			shutil.rmtree(output)
		raise


def _atomic_write_bytes(path: Path, content: bytes) -> None:
	if path.exists():
		raise ValueError(f"atomic file destination already exists: {path.name}")
	path.parent.mkdir(parents=True, exist_ok=True)
	fd, temporary_name = tempfile.mkstemp(prefix=f".{path.name}.staging-", dir=path.parent)
	temporary = Path(temporary_name)
	try:
		with os.fdopen(fd, "wb") as stream:
			stream.write(content)
		os.replace(temporary, path)
	except Exception:
		if temporary.exists():
			temporary.unlink()
		raise


def main(argv: list[str] | None = None) -> int:
	parser = argparse.ArgumentParser(description=__doc__)
	sub = parser.add_subparsers(dest="command", required=True)
	analyze = sub.add_parser("analyze")
	analyze.add_argument("--original-output", type=Path, required=True)
	analyze.add_argument("--d11-output", type=Path, required=True)
	analyze.add_argument("--artifact-root", type=Path, required=True)
	analyze.add_argument("--ledger", type=Path, required=True)
	analyze.add_argument("--source-fixtures", type=Path, required=True)
	analyze.add_argument("--output", type=Path, required=True)
	analyze.add_argument("--original-verification-seconds", type=float, required=True)
	analyze.add_argument("--d11-verification-seconds", type=float, required=True)
	analyze.add_argument("--report-copy", type=Path, required=True)
	verify = sub.add_parser("verify")
	verify.add_argument("--output", type=Path, required=True)
	args = parser.parse_args(argv)
	root = Path(__file__).resolve().parent
	try:
		if args.command == "verify":
			result = verify_analysis_output(args.output)
		else:
			result = run_analysis(args.original_output, args.d11_output, args.artifact_root, args.ledger,
				args.source_fixtures, args.output,
				REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1" / "derived_extraction_manifest.v1.json",
				REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1" / "c03_agreement_manifest_summary.v1.json",
				REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1" / "derived_extraction_schema.v1.json",
				REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1" / "c03_agreement_schema.v1.json",
				args.original_verification_seconds, args.d11_verification_seconds, args.report_copy)
		print(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False))
		return 0
	except (OSError, ValueError, KeyError, TypeError, IndexError, json.JSONDecodeError,
			extraction.ExtractionError, RuntimeError) as error:
		print(f"CP2.1 scientific analysis failed: {error}", file=sys.stderr)
		return 1


if __name__ == "__main__":
	raise SystemExit(main())
