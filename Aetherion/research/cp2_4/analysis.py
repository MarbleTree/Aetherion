#!/usr/bin/env python3
"""Research-only descriptive synthesis of accepted CP2 evidence."""

from __future__ import annotations

import argparse
import csv
import gzip
import hashlib
import io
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
from pathlib import Path, PurePosixPath

REPO_ROOT = Path(__file__).resolve().parents[3]
RESEARCH_DIR = Path(__file__).resolve().parent
CP1_DIR = REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1"
EXPECTATIONS_PATH = "Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_4/PREDECLARED_EXPECTATIONS_V1.md"
EXPECTATIONS_REVISION = "307e945007944c561d54a70b0113350f8a1af899"
SCHEMA = "aetherion.a2.long-history-cp2-4-cross-family-synthesis-manifest.v1"
IDENTITY_SCHEMA = "aetherion.a2.long-history-cp2-4-cross-family-synthesis.v1"
ORIGINAL_IDENTITY = "aetherion.a2.long-history-scientific-extraction.v1:99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118"
D11_IDENTITY = "aetherion.a2.long-history-c03-agreement-extraction.v1:a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d"
CP2_1_IDENTITY = "aetherion.a2.long-history-cp2-1-analysis.v1:0af4b0e013bbde31874d991dd4f9bce946305237d22c6bc98eb19ad045835c98"
CP2_1_R1_IDENTITY = "aetherion.a2.long-history-cp2-1-refinement.v1:1b5de3c934c663904521445609d9308206979f6400e63398a02e1a365002991e"
CP2_2_IDENTITY = "aetherion.a2.long-history-cp2-2-local-dynamics.v1:251c584b7d514a948a2e56cdabf406d6f3215d37c345dd871c29fec590100364"
CP2_2_R1_IDENTITY = "aetherion.a2.long-history-cp2-2-refinement.v1:39b4b2b13da8852c8a2a12faecf9850ffebc2f7795be9e27093a7c8ca9a9d195"
CP2_3_IDENTITY = "aetherion.a2.long-history-cp2-3-mixed-irregular.v1:d5468b79589d70571e23d56bf85b145a95f9b52a0cf8cbcc60f3993d628b870b"
CP2_3_MANIFEST_SHA256 = "b5d856577d2f50183a5c2b307547860a7fde9b2a2175de2ca2cd7058dd8c535e"
ACCEPTED_INPUT_IDENTITIES = {
	"originalExtractionIdentity": ORIGINAL_IDENTITY, "d11ExtractionIdentity": D11_IDENTITY,
	"cp2_1AnalysisIdentity": CP2_1_IDENTITY, "cp2_1R1Identity": CP2_1_R1_IDENTITY,
	"cp2_2AnalysisIdentity": CP2_2_IDENTITY, "cp2_2R1Identity": CP2_2_R1_IDENTITY,
	"cp2_3AnalysisIdentity": CP2_3_IDENTITY, "cp2_3ManifestSha256": CP2_3_MANIFEST_SHA256,
}
FIXTURES = tuple(f"L{i:02}" for i in range(1, 16))
VARIANTS = ("baseline", "compressed-d180", "delayed-d249")
WINDOWS = ("W01", "W02", "W03", "W04")
TRANSFORMS = ("E01", "E02", "E03", "E04")
WIDTHS = {"E01": 1, "E02": 2, "E03": 3, "E04": 5}
NULL = r"\N"
REPORT_FILENAME = "A2_1_2_2A_3_3_CP2_4_CROSS_FAMILY_SYNTHESIS.md"
REPORT_COPY = "Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_4/" + REPORT_FILENAME
TABLES = {
	"D01": "D01_experiment_inventory.csv", "D02": "D02_origin_configuration_inventory.csv",
	"D03": "D03_descriptive_metric_observations.csv", "D04": "D04_transformation_comparisons.csv",
	"D05": "D05_training_window_comparisons.csv", "D06": "D06_common_coordinate_comparisons.csv",
	"D07": "D07_population_membership.csv", "D07C": "D07_population_coverage.csv",
	"D08": "D08_aggregate_evidence.csv", "D08A": "D08_aggregate_origin_associations.csv",
	"D10": "D10_frozen_event_annotations.csv",
}
D11_FILE = "D11_c03_agreement_predicates.csv"
EXPECTED_TOTALS = {
	"experiments": 45, "scheduledOrigins": 1035, "configurationSlots": 16560,
	"successfulConfigurations": 12165, "ineligibleConfigurations": 4395,
	"failedConfigurations": 0, "aggregateRecords": 84240,
	"aggregateOriginAssociations": 1937520,
}
FAMILY_FORMULAS = {
	"L01": "x[s]=100 (constant)", "L02": "x[s]=100+0.25s (increasing linear ramp)",
	"L03": "x[s]=180-0.25s (decreasing linear ramp)", "L04": "x[s]=120+2(-1)^s (alternating)",
	"L05": "x[s]=120+round6(4 sin(2πs/20)) (rounded period-20 sinusoid)",
	"L06": "x[s]=130+round6(3 sin(2πs/18)+2 cos(2πs/7)) (rounded mixed periodic control)",
	"L07": "x[s]=130+40I(s=150)-30I(s=160)+25I(s=320) (three isolated impulses)",
	"L08": "x[s]=120+8I(s≥150) (persistent level shift)",
	"L09": "x[s]=110+0.25 min(s,150)-0.25 max(s-150,0) (slope reversal)",
	"L10": "x[s]=120+0.10s+round6(2 sin(2πs/16)) (trend plus period-16 sinusoid)",
	"L11": "x[s]=125+round6(3 sin(2πs/20))+u11[s] (periodic plus frozen deterministic irregular component)",
	"L12": "x[s]=110+0.08s+round6(3 sin(2πs/18))+u12[s]+12I(s=150)-8I(s=163) (mixed, irregular, and impulses)",
	"L13": "x[s]=140+u13[s] (frozen bounded deterministic irregular component)",
	"L14": "x[s]=120+0.05s+6I(s≥210) (trend plus persistent level shift)",
	"L15": "x[s]=130+30I(s=80)-20I(s=300) (two isolated impulses)",
}
TABLE_HEADERS = {
	"scope_inventory.csv.gz": tuple("fixtureId variantId sourceChecksumSha256 datasetFingerprint specificationIdentity preflightIdentity numericalResultIdentity resultContentIdentity aggregateEvidenceIdentity manifestIdentity manifestSha256 scheduledOrigins configurationSlots eligibleConfigurations attemptedConfigurations successfulConfigurations ineligibleConfigurations failedConfigurations aggregateRecords aggregateOriginAssociations sourceExtractionIdentity sourceRowNumber".split()),
	"family_profiles.csv.gz": ("fixtureId", "frozenFormula", "characterization", "acceptedEvidenceRefs", "sourceExtractionIdentity"),
	"transformation_profiles.csv.gz": tuple("fixtureId variantId scheduleOrdinal sessionDate windowIdentifier transformationIdentifier configurationIndex operationIndex metricIdentifier metricKind hasSeries valueJson valueBinary64Bits unit status reason expectedCount realizedCount denominatorJson numeratorJson effectiveSignalIdentityJson seriesEvidenceAvailable metricEvidenceJson sourceRowNumber sourceExtractionIdentity".split()),
	"C02_training_window_sensitivity.csv.gz": tuple("fixtureId variantId scheduleOrdinal sessionDate referenceWindow alternateWindow transformationIdentifier metricIdentifier populationKey referenceValueJson referenceStatus referenceReason alternateValueJson alternateStatus alternateReason signedDifferenceJson differenceStatus differenceReason unit referenceFittingStart alternateFittingStart referenceOutputCount alternateOutputCount metricEvidenceJson sourceRowNumber sourceExtractionIdentity".split()),
	"C01_population_summary.csv.gz": tuple("fixtureId variantId scheduleOrdinal windowIdentifier referenceTransformation transformationIdentifier metricIdentifier unit populationRole populationKey sourcePopulationKey sourceStatus viewStatus viewValueJson viewExpectedCount viewRealizedCount numeratorJson denominatorJson directionContingencyJson supportEvidenceJson metricEvidenceJson primaryMembershipExpected primaryMembershipRealized primaryMembershipState sourceRowNumber primaryD07SourceRow sourceExtractionIdentity".split()),
	"C03_agreement_summary.csv.gz": tuple("evidenceKind fixtureId variantId referenceWindow alternateWindow transformationIdentifier domain supportRole primary populationKey expectedSupportIdentity realizedSupportIdentity expectedSupportCount realizedSupportCount pointEvidenceCount predicate status expectedSupportState realizedSupportState metricReason rowCount trueCount falseCount unestablishedCount unavailableCount notApplicableCount failureCount denominatorSum expectedSupportCountSum realizedSupportCountSum pointEvidenceCountSum sourceExtractionIdentity".split()),
	"coverage_summary.csv.gz": tuple("evidenceKind fixtureId variantId windowIdentifier transformationIdentifier populationKey supportRole status reason expectedCount realizedCount numerator denominator rowCount evidenceJson sourceRowNumber sourceExtractionIdentity".split()),
	"source_variant_sensitivity.csv.gz": tuple("fixtureId variantId scheduleOrdinal scheduledSessionOrdinal sessionDate physicalSourceRow eligibleObservationCoordinate originCutoffUtc windowIdentifier transformationIdentifier configurationIndex eligibilityStatus executionStatus exclusionReason failureCode fittingStartSession fittingEndSession warmupStartSession warmupEndSession expectedFittingCount realizedFittingCount expectedWarmupCount realizedWarmupCount expectedOutputCount realizedOutputCount fittingSupportIdentity warmupSupportIdentity expectedSupportCount realizedSupportCount sourceRowNumber sourceExtractionIdentity".split()),
	"ideal_frequency_response.csv.gz": tuple("widthObservations angularFrequencyRadiansPerObservation cyclesPerObservation gridKind realGain imaginaryGain amplitude signedRealGain phaseRadians phaseStatus phaseDelayObservations phaseDelayStatus zeroResponse nyquist sourceExtractionIdentity".split()),
	"frozen_control_response.csv.gz": tuple("recordType fixtureId component periodObservations cyclesPerObservation angularFrequencyRadiansPerObservation inputAmplitude transformationIdentifier widthObservations variantId windowIdentifier evidenceDomain idealRealGain idealImaginaryGain idealAmplitude idealPhaseRadians idealPhaseDelayObservations idealPhaseStatus phaseDelayStatus acceptedFiniteSourceTable acceptedFiniteSourceIdentity acceptedFiniteRowCount acceptedFiniteStatusCountsJson acceptedFiniteDifferenceRange acceptedFiniteEvidenceQualification".split()),
}
TABLE_NAMES = tuple(TABLE_HEADERS)
CHART_SOURCES = {
	"cross_family_transformation_profiles.png": ("family_profiles.csv.gz", "transformation_profiles.csv.gz"),
	"ideal_frequency_response.png": ("ideal_frequency_response.csv.gz", "frozen_control_response.csv.gz"),
	"training_window_sensitivity.png": ("C02_training_window_sensitivity.csv.gz",),
	"source_variant_availability.png": ("source_variant_sensitivity.csv.gz",),
	"population_coverage_and_support.png": ("coverage_summary.csv.gz", "C01_population_summary.csv.gz", "C03_agreement_summary.csv.gz"),
}
CHART_NAMES = tuple(CHART_SOURCES)
IDENTITY_MATERIAL_KEYS = frozenset({
	"schema", "schemaVersion", "candidateStatus", "implementation", "analysisSchema", "expectations",
	"acceptedInputs", "selectedExperimentInventory", "selectedExperimentInventorySha256", "sourceEvidence",
	"selectedSourceIdentities", "selection", "reconciliationTotals", "tables", "charts", "analyticalChecks", "resources",
})
METRIC_RMS_D1 = "aetherion.descriptive.signal.rms-first-difference.v1"
METRIC_SD = "aetherion.descriptive.signal.standard-deviation.population.v1"


def canonical_json(value: object) -> str:
	return json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(",", ":"), allow_nan=False)


def sha256_file(path: Path) -> tuple[str, int]:
	digest, size = hashlib.sha256(), 0
	with path.open("rb") as stream:
		for block in iter(lambda: stream.read(1024 * 1024), b""):
			digest.update(block)
			size += len(block)
	return digest.hexdigest(), size


def _identity(material: dict) -> str:
	return f"{IDENTITY_SCHEMA}:{hashlib.sha256(canonical_json(material).encode('utf-8')).hexdigest()}"


def _is_sha256(value: object) -> bool:
	return isinstance(value, str) and len(value) == 64 and all(char in "0123456789abcdef" for char in value)


def _require_keys(record: object, expected: set[str] | frozenset[str], label: str) -> dict:
	if not isinstance(record, dict) or set(record) != set(expected):
		raise ValueError(f"CP2.4 {label} fields are missing, malformed, or unexpected")
	return record


def _safe_package_file(directory: Path, value: object, label: str) -> Path:
	if not isinstance(value, str) or "\\" in value:
		raise ValueError(f"CP2.4 {label} path is invalid")
	relative = PurePosixPath(value)
	if relative.is_absolute() or len(relative.parts) != 1 or any(part in ("", ".", "..") for part in relative.parts):
		raise ValueError(f"CP2.4 {label} path is invalid: {value}")
	root, path = directory.resolve(), (directory.resolve() / relative.name).resolve()
	if path.parent != root:
		raise ValueError(f"CP2.4 {label} path escapes the package: {value}")
	return path


def _read_csv(path: Path) -> tuple[list[str], object]:
	stream = path.open("r", encoding="utf-8-sig", newline="")
	reader = csv.DictReader(stream)
	if not reader.fieldnames or len(reader.fieldnames) != len(set(reader.fieldnames)):
		stream.close()
		raise ValueError(f"invalid CSV header: {path}")
	return reader.fieldnames, _closing_rows(stream, reader)


def _closing_rows(stream, reader):
	try:
		yield from reader
	finally:
		stream.close()


def _parse_scalar(raw: str) -> float | None:
	if raw in (None, "", NULL):
		return None
	item = json.loads(raw)
	if isinstance(item, dict):
		item = item.get("value")
	if item in (None, NULL):
		return None
	value = float(item)
	if not math.isfinite(value):
		raise ValueError("accepted evidence contains a non-finite scalar")
	return value


def _number(value: float | None) -> str:
	return NULL if value is None else format(value, ".17g")


def _source_row(row: dict, number: int) -> dict:
	return {**row, "sourceRowNumber": str(number), "sourceExtractionIdentity": ORIGINAL_IDENTITY}


def _write_rows(path: Path, header: tuple[str, ...], rows) -> int:
	count = 0
	compressed = gzip.GzipFile(filename=str(path), mode="wb", mtime=0)
	with io.TextIOWrapper(compressed, encoding="utf-8", newline="") as stream:
		writer = csv.DictWriter(stream, fieldnames=header, extrasaction="raise", lineterminator="\n")
		writer.writeheader()
		for row in rows:
			writer.writerow({key: row.get(key, NULL) for key in header})
			count += 1
	return count


def _write_csv_stream(path: Path, header: tuple[str, ...]):
	compressed = gzip.GzipFile(filename=str(path), mode="wb", mtime=0)
	stream = io.TextIOWrapper(compressed, encoding="utf-8", newline="")
	writer = csv.DictWriter(stream, fieldnames=header, extrasaction="raise", lineterminator="\n")
	writer.writeheader()
	return stream, writer


def _table_inventory(directory: Path) -> list[dict]:
	result = []
	for name in TABLE_NAMES:
		path = directory / name
		raw_digest, raw_size = sha256_file(path)
		decoded, decoded_size, first, last = hashlib.sha256(), 0, b"", b""
		with gzip.open(path, "rb") as stream:
			for block in iter(lambda: stream.read(1024 * 1024), b""):
				if not first:
					first = block[:3]
				if b"\r" in block:
					raise ValueError(f"CP2.4 decoded table contains CR line endings: {name}")
				decoded.update(block)
				decoded_size += len(block)
				last = block[-1:]
		if first.startswith(b"\xef\xbb\xbf") or last != b"\n":
			raise ValueError(f"CP2.4 decoded table is not canonical UTF-8/LF: {name}")
		with gzip.open(path, "rt", encoding="utf-8", newline="") as stream:
			reader = csv.DictReader(stream)
			if tuple(reader.fieldnames or ()) != TABLE_HEADERS[name]:
				raise ValueError(f"CP2.4 table schema/header mismatch: {name}")
			row_count = sum(1 for _ in reader)
		result.append({"path": name, "sha256": raw_digest, "bytes": raw_size,
			"contentSha256": decoded.hexdigest(), "contentBytes": decoded_size, "rowCount": row_count})
	return result


def _load_family_profiles() -> list[dict]:
	return [{"fixtureId": family, "frozenFormula": formula,
		"characterization": _family_characterization(family),
		"acceptedEvidenceRefs": "D03;D04;D05;D06;D07;D08;D08A;D10;D11;CP2.1;CP2.1-R1;CP2.2;CP2.2-R1;CP2.3",
		"sourceExtractionIdentity": ORIGINAL_IDENTITY} for family, formula in FAMILY_FORMULAS.items()]


def _family_characterization(family: str) -> str:
	return {
		"L01": "constant level; zero ideal first and higher differences",
		"L02": "increasing linear direction; constant first difference; zero second difference",
		"L03": "decreasing linear direction; constant first difference; zero second difference",
		"L04": "period-2 alternating component at Nyquist",
		"L05": "rounded period-20 periodic component",
		"L06": "rounded mixed period-18 and period-7 components",
		"L07": "three isolated impulses at frozen coordinates",
		"L08": "persistent level step beginning at coordinate 150",
		"L09": "piecewise-linear turning point at coordinate 150",
		"L10": "linear trend plus rounded period-16 component",
		"L11": "rounded period-20 component plus bounded deterministic irregular component",
		"L12": "trend, rounded period-18, bounded deterministic irregular term, and two impulses",
		"L13": "bounded deterministic irregular component around a fixed level",
		"L14": "linear trend plus persistent level step beginning at coordinate 210",
		"L15": "two isolated impulses at frozen coordinates",
	}[family]


def _counter_rows(counter: Counter, fields: tuple[str, ...], kind: str) -> list[dict]:
	rows = []
	for key, count in sorted(counter.items(), key=lambda item: tuple(str(x) for x in item[0])):
		row = dict(zip(fields, key))
		row["rowCount"] = str(count)
		row["evidenceKind"] = kind
		row["sourceExtractionIdentity"] = ORIGINAL_IDENTITY
		rows.append(row)
	return rows


def _frequency_response(width: int, frequency: float) -> tuple[complex, str, str, float | None, str]:
	omega = 2 * math.pi * frequency
	if abs(frequency) < 1e-15:
		response = complex(1.0, 0.0)
		return response, "defined-dc-limit", "defined-dc-limit", (width - 1) / 2, "continuous-limit"
	response = sum(complex(math.cos(-omega * k), math.sin(-omega * k)) for k in range(width)) / width
	amplitude = abs(response)
	if amplitude <= 1e-12:
		return response, "zero-amplitude-phase-unavailable", "zero-amplitude-delay-unavailable", None, "exact-zero"
	phase = math.atan2(response.imag, response.real)
	phase_factor = math.sin(width * omega / 2) / math.sin(omega / 2)
	if phase_factor > 0:
		return response, "principal-phase", "linear-phase-branch", (width - 1) / 2, "positive-sinc-branch"
	return response, "principal-phase", "phase-branch-reversal", None, "negative-sinc-branch"


def _frequency_rows() -> tuple[list[dict], dict]:
	grid = {j / 512 for j in range(257)}
	roots = {j / m for m in (2, 3, 5) for j in range(1, (m // 2) + 1) if j / m <= 0.5}
	controls = {1 / 20, 1 / 18, 1 / 7, 1 / 16, 1 / 2}
	frequencies = sorted(grid | roots | controls)
	rows, check_errors = [], []
	for width in (1, 2, 3, 5):
		for frequency in frequencies:
			response, phase_status, delay_status, delay, branch = _frequency_response(width, frequency)
			amplitude = abs(response)
			root = width > 1 and frequency > 0 and abs(math.sin(width * math.pi * frequency)) <= 1e-12
			rows.append({"widthObservations": str(width), "angularFrequencyRadiansPerObservation": _number(2 * math.pi * frequency),
				"cyclesPerObservation": _number(frequency),
				"gridKind": "grid+exact-root+control" if frequency in grid and (frequency in roots or frequency in controls) else
					("grid" if frequency in grid else ("exact-root" if frequency in roots else "frozen-control")),
				"realGain": _number(response.real), "imaginaryGain": _number(response.imag),
				"amplitude": _number(amplitude), "signedRealGain": _number(response.real),
				"phaseRadians": NULL if amplitude <= 1e-12 else _number(math.atan2(response.imag, response.real)),
				"phaseStatus": phase_status, "phaseDelayObservations": NULL if delay is None else _number(delay),
				"phaseDelayStatus": delay_status, "zeroResponse": str(root).lower(),
				"nyquist": str(abs(frequency - 0.5) <= 1e-15).lower(), "sourceExtractionIdentity": "analytic-known-formula"})
			closed = complex(sum(math.cos(-2 * math.pi * frequency * k) for k in range(width)) / width,
					sum(math.sin(-2 * math.pi * frequency * k) for k in range(width)) / width)
			if abs(closed - response) > 1e-12 or not math.isfinite(amplitude):
				check_errors.append(f"closed-form mismatch m={width} f={frequency}")
			if frequency == 0 and (abs(response - 1) > 1e-12 or delay != (width - 1) / 2):
				check_errors.append(f"DC limit mismatch m={width}")
			if root and amplitude > 1e-12:
				check_errors.append(f"zero-frequency response not zero m={width} f={frequency}")
			if width == 1 and (abs(response - 1) > 1e-12):
				check_errors.append("Identity response is not unity")
	return rows, {"frequencyRows": len(rows), "closedFormChecks": len(rows), "dcChecks": 4,
		"exactRootChecks": sum(1 for row in rows if row["zeroResponse"] == "true"),
		"identityChecks": sum(1 for row in rows if row["widthObservations"] == "1"), "unexpected": check_errors}


def _control_rows(cp2_1_package: Path, cp2_3_package: Path) -> tuple[list[dict], dict]:
	controls = [
		("L04", "alternating period-2 component", 2, 2.0),
		("L05", "single period-20 component", 20, 4.0),
		("L06", "period-18 component", 18, 3.0), ("L06", "period-7 component", 7, 2.0),
		("L10", "period-16 component", 16, 2.0), ("L11", "period-20 component", 20, 3.0),
		("L12", "period-18 component", 18, 3.0),
	]
	finite: dict[tuple[str, str, str, str, str], Counter] = defaultdict(Counter)
	finite_sources = {}
	finite_source_rows = finite_evaluated = 0
	for filename, base, field, accepted_identity in (
		("analytical_expectation_checks.csv.gz", cp2_1_package, "CP2.1 accepted rounded expectation checks", CP2_1_IDENTITY),
		("component_decomposition.csv.gz", cp2_3_package, "CP2.3 accepted rounded component decomposition", CP2_3_IDENTITY),
	):
		path = base / filename
		with gzip.open(path, "rt", encoding="utf-8", newline="") as stream:
			for row in csv.DictReader(stream):
				family = row.get("fixtureId")
				if family not in {item[0] for item in controls}:
					continue
				variant = row.get("variantId", "baseline")
				transform = row.get("transformationIdentifier", "E01")
				if filename.startswith("analytical_expectation") and family not in {"L04", "L05", "L06"}:
					continue
				if filename == "component_decomposition.csv.gz" and family not in {"L10", "L11", "L12"}:
					continue
				finite_source_rows += 1
				window = row.get("windowIdentifier", NULL)
				domain = row.get("quantity", row.get("domain", "unspecified"))
				key = (family, variant, window, transform, domain)
				status = row.get("classification", row.get("status", "unavailable"))
				if filename == "analytical_expectation_checks.csv.gz":
					if status not in {"Consistent with analytical expectation", "Consistent after accounting for support or source representation"}:
						raise ValueError(f"CP2.4 accepted CP2.1 finite control has an unexpected status: {status}")
					expected, observed = float(row["expected"]), float(row["observed"])
					difference, tolerance = float(row["signedDifference"]), float(row["acceptedTolerance"])
					if abs((observed - expected) - difference) > max(1e-12, 1e-12 * max(abs(expected), abs(observed), 1.0)) or abs(difference) > tolerance:
						raise ValueError("CP2.4 CP2.1 finite control differs from its accepted tolerance or operands")
				else:
					if status != "directly-consistent":
						raise ValueError(f"CP2.4 accepted CP2.3 finite decomposition has an unexpected status: {status}")
					actual, component_sum = float(row["actualTotal"]), float(row["componentSum"])
					difference, tolerance = float(row["signedDifference"]), float(row["acceptedTolerance"])
					if abs((component_sum - actual) - difference) > max(1e-12, 1e-12 * max(abs(actual), abs(component_sum), 1.0)) or abs(difference) > tolerance:
						raise ValueError("CP2.4 CP2.3 finite component check differs from its accepted tolerance or operands")
				finite_evaluated += 1
				finite[key]["rows"] += 1
				finite[key]["status:" + status] += 1
				finite_sources[key] = (("CP2.1:" if filename == "analytical_expectation_checks.csv.gz" else "CP2.3:") + filename,
					accepted_identity)
				value = _parse_scalar(row.get("signedDifference", row.get("signedDifferenceJson", NULL)))
				if value is not None:
					finite[key]["differenceCount"] += 1
					finite[key]["differenceMin"] = min(finite[key].get("differenceMin", value), value)
					finite[key]["differenceMax"] = max(finite[key].get("differenceMax", value), value)
	rows = []
	for family, component, period, amplitude in controls:
		frequency = 1 / period
		for transform, width in WIDTHS.items():
			response, phase_status, delay_status, delay, _ = _frequency_response(width, frequency)
			rows.append({"recordType": "ideal-control", "fixtureId": family, "component": component,
				"periodObservations": str(period), "cyclesPerObservation": _number(frequency),
				"angularFrequencyRadiansPerObservation": _number(2 * math.pi * frequency),
				"inputAmplitude": _number(amplitude), "transformationIdentifier": transform,
				"widthObservations": str(width), "idealRealGain": _number(response.real),
				"idealImaginaryGain": _number(response.imag), "idealAmplitude": _number(abs(response) * amplitude),
				"idealPhaseRadians": NULL if abs(response) <= 1e-12 else _number(math.atan2(response.imag, response.real)),
				"idealPhaseDelayObservations": NULL if delay is None else _number(delay),
				"idealPhaseStatus": phase_status, "phaseDelayStatus": delay_status,
				"acceptedFiniteSourceTable": "CP2.1 or CP2.3 finite control tables",
				"acceptedFiniteSourceIdentity": "multiple accepted sources",
				"acceptedFiniteEvidenceQualification": "Ideal component reference only; accepted finite-window records are separate rows."})
	for key, summary in sorted(finite.items()):
		family, variant, window, transform, domain = key
		source_table, source_identity = finite_sources[key]
		component_names = "; ".join(item[1] for item in controls if item[0] == family)
		rows.append({"recordType": "accepted-finite-window-summary", "fixtureId": family,
			"component": "family-level evidence for " + component_names,
			"transformationIdentifier": transform, "widthObservations": str(WIDTHS[transform]),
			"variantId": variant, "windowIdentifier": window, "evidenceDomain": domain,
			"acceptedFiniteSourceTable": source_table, "acceptedFiniteSourceIdentity": source_identity,
			"acceptedFiniteRowCount": str(summary["rows"]),
			"acceptedFiniteStatusCountsJson": canonical_json({name[7:]: count for name, count in summary.items() if name.startswith("status:")}),
			"acceptedFiniteDifferenceRange": canonical_json({name: _number(value) for name, value in summary.items() if name in ("differenceMin", "differenceMax")}),
			"acceptedFiniteEvidenceQualification": "Previously accepted rounded/mapped finite-window checks; not an FFT or an isolated component spectral estimate. CP2.3 decomposition rows test component-sum reconstruction."})
	return rows, {"finiteControlSourceRows": finite_source_rows,
		"finiteControlEvaluated": finite_evaluated, "unexpectedFiniteControl": 0}


def _load_primary_membership(path: Path) -> dict[tuple[str, str, str, str], dict]:
	result = {}
	with path.open("r", encoding="utf-8-sig", newline="") as stream:
		for number, row in enumerate(csv.DictReader(stream), 1):
			if row["supportRole"] == "complete-fourway-primary":
				key = (row["fixtureId"], row["variantId"], row["scheduleOrdinal"], row["populationKey"])
				if key in result:
					raise ValueError(f"duplicate D07 primary membership {key}")
				row["_sourceRowNumber"] = str(number)
				result[key] = row
	return result


def _build_tables(inputs: dict[str, Path], d11_path: Path, cp2_1_package: Path,
				  cp2_3_package: Path, staging: Path) -> tuple[dict, dict, dict, dict]:
	started = time.perf_counter()
	counts = Counter()
	plot_rms: dict[tuple[str, str], list[float]] = defaultdict(list)
	plot_rms_units = set()
	plot_c02: dict[tuple[str, str, str], list[float]] = defaultdict(list)
	plot_c02_units = set()
	# D01 is the frozen experiment inventory and carries source identities and accepted counts.
	_, rows = _read_csv(inputs["D01"])
	scope_rows = []
	for number, row in enumerate(rows, 1):
		scope_rows.append(_source_row(row, number))
		counts["experiments"] += 1
		for col, total in (("scheduledOrigins", "scheduledOrigins"), ("configurationSlots", "configurationSlots"),
			("successfulConfigurations", "successfulConfigurations"), ("ineligibleConfigurations", "ineligibleConfigurations"),
			("failedConfigurations", "failedConfigurations"), ("aggregateRecords", "aggregateRecords"),
			("aggregateOriginAssociations", "aggregateOriginAssociations")):
			counts[total] += int(row[col])
	_write_rows(staging / "scope_inventory.csv.gz", TABLE_HEADERS["scope_inventory.csv.gz"], scope_rows)
	# Frozen family structure is independent of observed outcomes.
	_write_rows(staging / "family_profiles.csv.gz", TABLE_HEADERS["family_profiles.csv.gz"], _load_family_profiles())
	# D03 scalar rows are retained individually; series-valued payloads are intentionally not flattened.
	stream, writer = _write_csv_stream(staging / "transformation_profiles.csv.gz", TABLE_HEADERS["transformation_profiles.csv.gz"])
	try:
		_, source_rows = _read_csv(inputs["D03"])
		for number, row in enumerate(source_rows, 1):
			if row["metricKind"] != "scalar" or row["hasSeries"] != "false":
				continue
			writer.writerow(_source_row(row, number))
			counts["scalarMetricRows"] += 1
			if row["fixtureId"] in FIXTURES and row["variantId"] == "baseline" and row["windowIdentifier"] == "W02" and row["metricIdentifier"] == METRIC_RMS_D1 and row["transformationIdentifier"] in TRANSFORMS and row["status"] in ("Available", "Defined"):
				value = _parse_scalar(row["valueJson"])
				if value is not None:
					plot_rms[(row["fixtureId"], row["transformationIdentifier"])].append(value)
					plot_rms_units.add(row["unit"])
	finally:
		stream.close()
	# C02 keeps every accepted full-window operand, status and comparison row.
	stream, writer = _write_csv_stream(staging / "C02_training_window_sensitivity.csv.gz", TABLE_HEADERS["C02_training_window_sensitivity.csv.gz"])
	try:
		_, source_rows = _read_csv(inputs["D05"])
		for number, row in enumerate(source_rows, 1):
			writer.writerow(_source_row(row, number))
			counts["C02Rows"] += 1
			if row["metricIdentifier"] == METRIC_SD and row["variantId"] == "baseline" and row["transformationIdentifier"] == "E01" and row["referenceWindow"] == "W02":
				plot_c02_units.add(row["unit"])
				if row["differenceStatus"] in ("Available", "Defined"):
					value = _parse_scalar(row["signedDifferenceJson"])
					if value is not None:
						plot_c02[(row["fixtureId"], row["alternateWindow"], row["unit"])].append(value)
	finally:
		stream.close()
	# C01 primary membership is projected from the accepted D07 primary row; pair-specific rows stay supplementary.
	primary = _load_primary_membership(inputs["D07"])
	stream, writer = _write_csv_stream(staging / "C01_population_summary.csv.gz", TABLE_HEADERS["C01_population_summary.csv.gz"])
	try:
		_, source_rows = _read_csv(inputs["D04"])
		for number, row in enumerate(source_rows, 1):
			if row["comparisonFamily"] != "C01":
				continue
			if row["populationRole"] != "pair-specific-supplementary":
				raise ValueError("accepted C01 row has an unexpected source support role")
			member = primary.get((row["fixtureId"], row["variantId"], row["scheduleOrdinal"], row["sharedPrimaryPopulationKey"]))
			if member is None:
				raise ValueError("C01 primary population is not represented in D07")
			for role in ("complete-fourway-primary", "pair-specific-supplementary"):
				primary_member = member["expectedEligible"] == "true" and member["realizedMember"] == "true" and member["realizedState"] == "Succeeded"
				is_primary = role == "complete-fourway-primary"
				writer.writerow({"fixtureId": row["fixtureId"], "variantId": row["variantId"], "scheduleOrdinal": row["scheduleOrdinal"],
					"windowIdentifier": row["windowIdentifier"], "referenceTransformation": row["referenceTransformation"],
					"transformationIdentifier": row["transformationIdentifier"], "metricIdentifier": row["metricIdentifier"], "unit": row["unit"],
					"populationRole": role, "populationKey": row["sharedPrimaryPopulationKey"] if is_primary else row["populationKey"],
					"sourcePopulationKey": row["populationKey"], "sourceStatus": row["status"],
					"viewStatus": row["status"] if not is_primary or primary_member else "Unavailable",
					"viewValueJson": row["valueJson"] if not is_primary or primary_member else NULL,
					"viewExpectedCount": row["expectedCount"] if not is_primary or primary_member else NULL,
					"viewRealizedCount": row["realizedCount"] if not is_primary or primary_member else NULL,
					"numeratorJson": row["numeratorJson"], "denominatorJson": row["denominatorJson"],
					"directionContingencyJson": row["directionContingencyJson"],
					"supportEvidenceJson": row["supportEvidenceJson"], "metricEvidenceJson": row["metricEvidenceJson"],
					"primaryMembershipExpected": member["expectedEligible"], "primaryMembershipRealized": member["realizedMember"],
					"primaryMembershipState": member["realizedState"], "sourceRowNumber": str(number),
					"primaryD07SourceRow": member["_sourceRowNumber"], "sourceExtractionIdentity": ORIGINAL_IDENTITY})
				counts["C01Rows"] += 1
	finally:
		stream.close()
	# D06 is summarized by its exact role/domain/status; D11 predicates are emitted independently.
	c03_d06 = Counter()
	with inputs["D06"].open("r", encoding="utf-8-sig", newline="") as source:
		for row in csv.DictReader(source):
			key = (row["fixtureId"], row["variantId"], row["referenceWindow"], row["alternateWindow"], row["transformationIdentifier"],
				row["domain"], row["supportRole"], row["primary"], row["populationKey"], row["expectedSupportIdentity"],
				row["realizedSupportIdentity"], row["status"], row["reason"], row["expectedSupportCount"],
				row["realizedSupportCount"], row["pointEvidenceCount"])
			c03_d06[key] += 1
			counts["D06Rows"] += 1
	def c03_rows():
		for key, count in sorted(c03_d06.items()):
			fixture, variant, ref, alt, transform, domain, role, primary_flag, population, expected_id, realized_id, status, reason, expected, realized, point_count = key
			yield {"evidenceKind": "D06-C03", "fixtureId": fixture, "variantId": variant, "referenceWindow": ref,
				"alternateWindow": alt, "transformationIdentifier": transform, "domain": domain, "supportRole": role,
				"primary": primary_flag, "populationKey": population, "expectedSupportIdentity": expected_id,
				"realizedSupportIdentity": realized_id, "expectedSupportCount": expected, "realizedSupportCount": realized,
				"pointEvidenceCount": point_count, "status": status, "metricReason": reason, "rowCount": str(count),
				"expectedSupportCountSum": str(int(expected) * count), "realizedSupportCountSum": str(int(realized) * count),
				"pointEvidenceCountSum": str(int(point_count) * count),
				"sourceExtractionIdentity": ORIGINAL_IDENTITY}
		predicates = ("endpoint", "stencil", "context", "numerical")
		groups: dict[tuple, Counter] = defaultdict(Counter)
		with d11_path.open("r", encoding="utf-8-sig", newline="") as source:
			for row in csv.DictReader(source):
				base = (row["fixtureId"], row["variantId"], row["referenceWindow"], row["alternateWindow"], row["transformationIdentifier"],
					row["comparisonDomain"], row["supportRole"], row["primary"], row["populationKey"],
					row["expectedSupportIdentity"], row["realizedSupportIdentity"], row["metricStatus"],
					row["expectedSupportState"], row["realizedSupportState"], row["metricReason"],
					row["expectedSupportCount"], row["realizedSupportCount"], row["pointEvidenceCount"])
				for pred in predicates:
					key = base + (pred,)
					acc = groups[key]
					for suffix in ("TrueCount", "FalseCount", "UnestablishedCount", "UnavailableCount", "NotApplicableCount", "FailureCount", "Denominator"):
						acc[suffix] += int(row[pred + suffix])
					acc["rows"] += 1
					acc["expectedSupportCount"] += int(row["expectedSupportCount"])
					acc["realizedSupportCount"] += int(row["realizedSupportCount"])
					acc["pointEvidenceCount"] += int(row["pointEvidenceCount"])
				counts["D11Rows"] += 1
		for key, acc in sorted(groups.items()):
			fixture, variant, ref, alt, transform, domain, role, primary_flag, population, expected_id, realized_id, status, expected_state, realized_state, reason, expected_count, realized_count, point_count, pred = key
			yield {"evidenceKind": "D11-predicate", "fixtureId": fixture, "variantId": variant, "referenceWindow": ref,
				"alternateWindow": alt, "transformationIdentifier": transform, "domain": domain, "supportRole": role,
				"primary": primary_flag, "populationKey": population, "expectedSupportIdentity": expected_id,
				"realizedSupportIdentity": realized_id, "expectedSupportCount": expected_count,
				"realizedSupportCount": realized_count, "pointEvidenceCount": point_count,
				"predicate": pred, "status": status, "expectedSupportState": expected_state,
				"realizedSupportState": realized_state, "metricReason": reason, "rowCount": str(acc["rows"]),
				"trueCount": str(acc["TrueCount"]), "falseCount": str(acc["FalseCount"]),
				"unestablishedCount": str(acc["UnestablishedCount"]), "unavailableCount": str(acc["UnavailableCount"]),
				"notApplicableCount": str(acc["NotApplicableCount"]), "failureCount": str(acc["FailureCount"]),
				"denominatorSum": str(acc["Denominator"]), "expectedSupportCountSum": str(acc["expectedSupportCount"]),
				"realizedSupportCountSum": str(acc["realizedSupportCount"]), "pointEvidenceCountSum": str(acc["pointEvidenceCount"]),
				"sourceExtractionIdentity": D11_IDENTITY}
	_write_rows(staging / "C03_agreement_summary.csv.gz", TABLE_HEADERS["C03_agreement_summary.csv.gz"], c03_rows())
	# Coverage rows stream to disk to avoid retaining the large association inventory in memory.
	coverage_stream, coverage_writer = _write_csv_stream(staging / "coverage_summary.csv.gz", TABLE_HEADERS["coverage_summary.csv.gz"])
	try:
		with inputs["D01"].open("r", encoding="utf-8-sig", newline="") as source:
			for number, row in enumerate(csv.DictReader(source), 1):
				coverage_writer.writerow({"evidenceKind": "D01-experiment", "fixtureId": row["fixtureId"], "variantId": row["variantId"],
					"status": "scheduled-inventory", "expectedCount": row["scheduledOrigins"], "realizedCount": row["successfulConfigurations"],
					"numerator": row["successfulConfigurations"], "denominator": row["configurationSlots"],
					"evidenceJson": canonical_json(row), "sourceRowNumber": str(number), "sourceExtractionIdentity": ORIGINAL_IDENTITY})
		with inputs["D02"].open("r", encoding="utf-8-sig", newline="") as source:
			for number, row in enumerate(csv.DictReader(source), 1):
				state = "Ineligible" if row["eligibilityStatus"] != "Eligible" else row["executionStatus"]
				coverage_writer.writerow({"evidenceKind": "D02-configuration", "fixtureId": row["fixtureId"], "variantId": row["variantId"],
					"windowIdentifier": row["windowIdentifier"], "transformationIdentifier": row["transformationIdentifier"],
					"status": state, "reason": row["exclusionReason"], "expectedCount": row["expectedSupportCount"],
					"realizedCount": row["realizedSupportCount"], "rowCount": "1", "evidenceJson": canonical_json(row),
					"sourceRowNumber": str(number), "sourceExtractionIdentity": ORIGINAL_IDENTITY})
				counts["D02Rows"] += 1
		with inputs["D07C"].open("r", encoding="utf-8-sig", newline="") as source:
			for number, row in enumerate(csv.DictReader(source), 1):
				coverage_writer.writerow({"evidenceKind": "D07C-population", "fixtureId": row["fixtureId"], "variantId": row["variantId"],
					"populationKey": row["populationKey"], "supportRole": row["supportRole"], "status": "population-coverage",
					"expectedCount": row["expectedOrigins"], "realizedCount": row["realizedMemberOrigins"],
					"numerator": row["realizedMemberOrigins"], "denominator": row["expectedOrigins"], "rowCount": "1",
					"evidenceJson": canonical_json(row), "sourceRowNumber": str(number), "sourceExtractionIdentity": ORIGINAL_IDENTITY})
				counts["D07CRows"] += 1
		with inputs["D08"].open("r", encoding="utf-8-sig", newline="") as source:
			for number, row in enumerate(csv.DictReader(source), 1):
				coverage_writer.writerow({"evidenceKind": "D08-aggregate", "fixtureId": row["fixtureId"], "variantId": row["variantId"],
					"populationKey": row["populationKey"], "supportRole": row.get("valueRole", NULL), "status": row["summaryStatus"],
					"reason": row["summaryFailureCode"], "expectedCount": row["expectedOrigins"], "realizedCount": row["successfulOrigins"],
					"numerator": row["coverageNumerator"], "denominator": row["coverageDenominator"], "rowCount": "1",
					"evidenceJson": canonical_json(row), "sourceRowNumber": str(number), "sourceExtractionIdentity": ORIGINAL_IDENTITY})
				counts["D08Rows"] += 1
		with inputs["D10"].open("r", encoding="utf-8-sig", newline="") as source:
			for number, row in enumerate(csv.DictReader(source), 1):
				coverage_writer.writerow({"evidenceKind": "D10-frozen-event-annotation", "fixtureId": row["fixtureId"],
					"variantId": row.get("variantId", NULL), "status": row.get("annotationType", "frozen-annotation"),
					"evidenceJson": canonical_json(row), "sourceRowNumber": str(number),
					"sourceExtractionIdentity": ORIGINAL_IDENTITY})
				counts["D10Rows"] += 1
		d08a = Counter()
		with inputs["D08A"].open("r", encoding="utf-8-sig", newline="") as source:
			for row in csv.DictReader(source):
				key = (row["fixtureId"], row["variantId"], row["aggregateKey"], row["populationKey"], row["state"], row["reason"])
				d08a[key] += 1
				counts["D08ARows"] += 1
		for key, count in sorted(d08a.items()):
			fixture, variant, aggregate, population, state, reason = key
			coverage_writer.writerow({"evidenceKind": "D08A-origin-association", "fixtureId": fixture, "variantId": variant,
				"populationKey": population, "status": state, "reason": reason, "rowCount": str(count),
				"evidenceJson": canonical_json({"aggregateKey": aggregate, "associationState": state, "reason": reason}),
				"sourceExtractionIdentity": ORIGINAL_IDENTITY})
	finally:
		coverage_stream.close()
	# Source mapping rows retain each accepted configuration's separate coordinate and fitting domains.
	stream, writer = _write_csv_stream(staging / "source_variant_sensitivity.csv.gz", TABLE_HEADERS["source_variant_sensitivity.csv.gz"])
	try:
		_, source_rows = _read_csv(inputs["D02"])
		for number, row in enumerate(source_rows, 1):
			writer.writerow(_source_row(row, number))
			counts["sourceMappingRows"] += 1
	finally:
		stream.close()
	# Frequency table is analytic only; no FFT, D09 query, or newly generated fixture is performed.
	frequency_rows, frequency_checks = _frequency_rows()
	_write_rows(staging / "ideal_frequency_response.csv.gz", TABLE_HEADERS["ideal_frequency_response.csv.gz"], frequency_rows)
	control_rows, finite_checks = _control_rows(cp2_1_package, cp2_3_package)
	frequency_checks.update(finite_checks)
	_write_rows(staging / "frozen_control_response.csv.gz", TABLE_HEADERS["frozen_control_response.csv.gz"], control_rows)
	# Cross-check the full accepted inventory directly from emitted source associations.
	observed = {key: counts[key] for key in EXPECTED_TOTALS}
	if observed != EXPECTED_TOTALS:
		raise ValueError(f"CP2.4 accepted inventory totals differ: {observed}")
	if counts["D02Rows"] != EXPECTED_TOTALS["configurationSlots"] or counts["D08Rows"] != EXPECTED_TOTALS["aggregateRecords"] or counts["D08ARows"] != EXPECTED_TOTALS["aggregateOriginAssociations"]:
		raise ValueError("CP2.4 D02/D08/D08A row counts do not reconcile to the frozen inventory")
	if plot_rms_units != {"USD/normalized-adjusted-close"}:
		raise ValueError(f"CP2.4 cross-family transformation chart metric has heterogeneous units: {sorted(plot_rms_units)}")
	if not plot_c02_units.issubset({"USD/normalized-adjusted-close", "unitless"}):
		raise ValueError(f"CP2.4 C02 chart metric has an unplanned unit: {sorted(plot_c02_units)}")
	if frequency_checks["unexpected"]:
		raise ValueError("CP2.4 analytical frequency checks failed: " + "; ".join(frequency_checks["unexpected"]))
	plots = {"rms": {f"{f}|{t}": values for (f, t), values in plot_rms.items()},
		"rmsUnit": next(iter(plot_rms_units)),
		"c02": {f"{f}|{w}|{u}": values for (f, w, u), values in plot_c02.items()}}
	return counts, frequency_checks, plots, {"analysisElapsedSeconds": time.perf_counter() - started,
		"D02ConfigurationRows": counts["D02Rows"], "D08AggregateRows": counts["D08Rows"],
		"D08AAssociationRows": counts["D08ARows"]}


def _reconciliation_from_scope(path: Path) -> tuple[list[dict], dict]:
	rows = []
	with gzip.open(path, "rt", encoding="utf-8", newline="") as stream:
		rows = list(csv.DictReader(stream))
	if len(rows) != EXPECTED_TOTALS["experiments"] or len({(r["fixtureId"], r["variantId"]) for r in rows}) != len(rows):
		raise ValueError("CP2.4 scope inventory has missing or duplicate experiment identities")
	if {(r["fixtureId"], r["variantId"]) for r in rows} != {(f, v) for f in FIXTURES for v in VARIANTS}:
		raise ValueError("CP2.4 scope inventory differs from the frozen family/variant matrix")
	totals = {"experiments": len(rows)}
	for key in ("scheduledOrigins", "configurationSlots", "successfulConfigurations", "ineligibleConfigurations", "failedConfigurations", "aggregateRecords", "aggregateOriginAssociations"):
		totals[key] = sum(int(row[key]) for row in rows)
	if totals != EXPECTED_TOTALS:
		raise ValueError("CP2.4 selected experiment inventory does not reconcile with frozen totals")
	return rows, totals


def _chart_bytes(directory: Path, plots: dict, frequency_table: Path) -> list[dict]:
	try:
		import matplotlib
		matplotlib.use("Agg")
		import matplotlib.pyplot as plt
		import numpy as np
	except ImportError as error:
		raise RuntimeError("CP2.4 chart generation requires the existing matplotlib/numpy research dependencies") from error
	charts = []
	# Display a single same-unit metric; family-specific lines are descriptive and not ranked.
	fig, ax = plt.subplots(figsize=(13, 6))
	x = np.arange(len(FIXTURES))
	for transform in TRANSFORMS:
		means = []
		for family in FIXTURES:
			values = plots["rms"].get(f"{family}|{transform}", [])
			means.append(sum(values) / len(values) if values else np.nan)
		ax.plot(x, means, marker="o", linewidth=1.1, label=transform)
	ax.set_xticks(x, FIXTURES, rotation=45)
	ax.set_ylabel(f"Mean accepted W02 RMS first difference ({plots['rmsUnit']}; baseline, defined origins)")
	ax.set_title("Descriptive transformation profiles; units and support are retained in tables")
	ax.grid(True, alpha=.25)
	ax.legend(title="Transformation")
	fig.tight_layout()
	fig.savefig(directory / CHART_NAMES[0], dpi=150)
	plt.close(fig)
	# Ideal signed and complex response, never a new spectrum estimate.
	frequency_groups = defaultdict(list)
	with gzip.open(frequency_table, "rt", encoding="utf-8", newline="") as stream:
		for row in csv.DictReader(stream):
			frequency_groups[int(row["widthObservations"])].append(row)
	fig, axes = plt.subplots(2, 1, figsize=(10, 8), sharex=True)
	for width, rows in sorted(frequency_groups.items()):
		freq = [float(r["cyclesPerObservation"]) for r in rows]
		axes[0].plot(freq, [float(r["amplitude"]) for r in rows], label=f"SMA{width}" if width > 1 else "Identity")
		axes[1].plot(freq, [float(r["signedRealGain"]) for r in rows], label=f"SMA{width}" if width > 1 else "Identity")
	axes[0].set_ylabel("Ideal amplitude |H|")
	axes[1].set_ylabel("Signed real gain Re(H)")
	axes[1].set_xlabel("Cycles per observation")
	for ax in axes:
		ax.grid(True, alpha=.25)
		ax.legend()
	fig.suptitle("Analytical trailing-SMA response (ideal regular support)")
	fig.tight_layout()
	fig.savefig(directory / CHART_NAMES[1], dpi=150)
	plt.close(fig)
	# Keep W02 comparisons separate by alternate window, family and identical metric/unit.
	fig, axes = plt.subplots(2, 1, figsize=(12, 9), sharex=True)
	colors = {"W01": "#1f77b4", "W03": "#2ca02c", "W04": "#d62728"}
	for ax, unit in zip(axes, ("USD/normalized-adjusted-close", "unitless")):
		for window in ("W01", "W03", "W04"):
			means = []
			for family in FIXTURES:
				values = plots["c02"].get(f"{family}|{window}|{unit}", [])
				means.append(sum(values) / len(values) if values else np.nan)
			ax.plot(x, means, marker="o", color=colors[window], label=f"{window} minus W02")
		ax.axhline(0, color="black", linewidth=.8)
		ax.set_ylabel(f"Mean full-window SD difference ({unit})")
		ax.set_title(f"C02 Identity sensitivity, baseline; {unit}; not common-coordinate")
		ax.grid(True, alpha=.25)
		ax.legend()
	axes[1].set_xticks(x, FIXTURES, rotation=45)
	fig.tight_layout()
	fig.savefig(directory / CHART_NAMES[2], dpi=150)
	plt.close(fig)
	# Coordinate mapping chart uses actual D02 accepted coordinates, with gaps preserved.
	fig, axes = plt.subplots(5, 3, figsize=(15, 15), sharex=True, sharey=True)
	with gzip.open(directory / "source_variant_sensitivity.csv.gz", "rt", encoding="utf-8", newline="") as stream:
		mapping = defaultdict(dict)
		for row in csv.DictReader(stream):
			if row["windowIdentifier"] == "W01" and row["transformationIdentifier"] == "E01":
				key = (row["fixtureId"], row["variantId"])
				mapping[key][int(row["scheduleOrdinal"])] = (row["scheduledSessionOrdinal"], row["eligibleObservationCoordinate"])
	for fi, family in enumerate(FIXTURES):
		ax = axes.flat[fi]
		for variant, style in zip(VARIANTS, ("-", "--", ":")):
			points = [mapping[(family, variant)][i] for i in sorted(mapping.get((family, variant), {}))]
			xs = [int(p[0]) for p in points]
			ys = [float(p[1]) if p[1] not in (NULL, "") else np.nan for p in points]
			ax.plot(xs, ys, linestyle=style, label=variant)
		ax.set_title(family)
		ax.grid(True, alpha=.2)
		if fi // 3 == 4:
			ax.set_xlabel("Scheduled-session ordinal")
		if fi % 3 == 0:
			ax.set_ylabel("Eligible-observation coordinate")
	axes.flat[0].legend(fontsize=7)
	fig.suptitle("Accepted source coordinate mappings (actual origins; gaps are not interpolated)")
	fig.tight_layout()
	fig.savefig(directory / CHART_NAMES[3], dpi=130)
	plt.close(fig)
	# Distinct coverage/support roles use separate panels and denominators.
	coverage_counts, role_counts = Counter(), Counter()
	with gzip.open(directory / "coverage_summary.csv.gz", "rt", encoding="utf-8", newline="") as stream:
		for row in csv.DictReader(stream):
			if row["evidenceKind"] == "D02-configuration":
				coverage_counts[(row["fixtureId"], row["variantId"], row["status"])] += 1
			elif row["evidenceKind"] == "D07C-population":
				role_counts[(row["supportRole"], row["fixtureId"])] += 1
	fig, axes = plt.subplots(4, 1, figsize=(13, 13))
	for status in ("Succeeded", "Ineligible", "Failed"):
		vals = [sum(coverage_counts[(f, v, status)] for v in VARIANTS) for f in FIXTURES]
		axes[0].plot(x, vals, marker=".", label=status)
	axes[0].set_ylabel("Configuration slots (all variants)")
	axes[0].set_title("D02 lifecycle states: successful, ineligible and failed slots")
	axes[0].legend()
	roles = sorted({key[0] for key in role_counts})
	for role in roles:
		axes[1].plot(x, [role_counts[(role, f)] for f in FIXTURES], marker=".", label=role)
	axes[1].set_ylabel("D07C population rows")
	axes[1].set_title("Population coverage records by distinct support role")
	axes[1].legend(fontsize=7)
	c01_counts = Counter()
	with gzip.open(directory / "C01_population_summary.csv.gz", "rt", encoding="utf-8", newline="") as stream:
		for row in csv.DictReader(stream):
			c01_counts[(row["populationRole"], row["fixtureId"])] += 1
	for role in ("complete-fourway-primary", "pair-specific-supplementary"):
		axes[2].plot(x, [c01_counts[(role, f)] for f in FIXTURES], marker=".", label=role)
	axes[2].set_ylabel("C01 view rows")
	axes[2].set_title("Complete-fourway primary and pair-specific supplementary C01 views")
	axes[2].legend(fontsize=7)
	denom_roles = Counter()
	with gzip.open(directory / "C03_agreement_summary.csv.gz", "rt", encoding="utf-8", newline="") as stream:
		for row in csv.DictReader(stream):
			if row["evidenceKind"] == "D11-predicate":
				denom_roles[(row["supportRole"], row["predicate"])] += int(row["denominatorSum"] or 0)
	predicates = ("endpoint", "stencil", "context", "numerical")
	positions = np.arange(len(predicates))
	bar_width = .36
	for i, role in enumerate(sorted({key[0] for key in denom_roles})):
		axes[3].bar(positions + (i - .5) * bar_width,
			[denom_roles[(role, pred)] for pred in predicates], bar_width, label=role)
	axes[3].set_xticks(positions, predicates)
	axes[3].set_ylabel("D11 point denominators (summed within role)")
	axes[3].set_title("Independent predicate denominators; primary and supplementary roles remain separate")
	axes[3].legend(fontsize=7)
	for ax in axes[:3]:
		ax.set_xticks(x, FIXTURES, rotation=45)
	for ax in axes:
		ax.grid(True, axis="y", alpha=.2)
	fig.tight_layout()
	fig.savefig(directory / CHART_NAMES[4], dpi=140)
	plt.close(fig)
	for name, sources in CHART_SOURCES.items():
		digest, size = sha256_file(directory / name)
		charts.append({"path": name, "sha256": digest, "bytes": size, "environmentDependent": True,
			"sourceTables": list(sources)})
	return charts


def _git(command: list[str]) -> str:
	result = subprocess.run(["git", *command], cwd=REPO_ROOT, check=True, capture_output=True, text=True)
	return result.stdout.strip()


def _implementation_provenance() -> dict:
	paths = ("Aetherion/research/cp2_4/analysis.py", "Aetherion/research/cp2_4/analysis_schema.v1.json",
		"Aetherion/research/cp2_4/analysis_tests.py")
	status = _git(["status", "--porcelain", "--untracked-files=all"])
	if status:
		raise ValueError("CP2.4 implementation provenance requires a clean committed worktree")
	branch = _git(["branch", "--show-current"])
	if branch != "draft/A2.1.2.2a.3.3-CP2.4":
		raise ValueError("CP2.4 must be built from the authorized candidate branch")
	files = []
	for rel in paths:
		digest, size = sha256_file(REPO_ROOT / PurePosixPath(rel))
		files.append({"path": rel, "sha256": digest, "bytes": size})
	return {"revision": _git(["rev-parse", "HEAD"]), "branch": branch, "workingTree": "clean",
		"expectationsRevision": EXPECTATIONS_REVISION, "files": files,
		"pythonVersion": platform.python_version(), "platform": platform.platform()}


def _expectations_identity() -> dict:
	path = REPO_ROOT / PurePosixPath(EXPECTATIONS_PATH)
	revision = _git(["log", "-1", "--format=%H", "--", EXPECTATIONS_PATH])
	if revision != EXPECTATIONS_REVISION:
		raise ValueError("CP2.4 frozen expectations revision differs from the pre-outcome commit")
	digest, size = sha256_file(path)
	return {"path": EXPECTATIONS_PATH, "revision": revision, "sha256": digest, "bytes": size}


def _verify_recorded_gate(gates: dict) -> None:
	if not isinstance(gates, dict) or gates.get("freshPrerequisiteVerificationPerformed") is not True or gates.get("prerequisiteVerificationMode") != "freshly-executed-and-recorded":
		raise ValueError("CP2.4 manifest does not record freshly executed prerequisite verification")
	if gates.get("d01D10Identity") != ORIGINAL_IDENTITY or gates.get("d11Identity") != D11_IDENTITY:
		raise ValueError("CP2.4 recorded extraction identities differ")
	if gates.get("cp2_1Identity") != CP2_1_IDENTITY or gates.get("cp2_1R1Identity") != CP2_1_R1_IDENTITY or gates.get("cp2_2Identity") != CP2_2_IDENTITY or gates.get("cp2_2R1Identity") != CP2_2_R1_IDENTITY or gates.get("cp2_3Identity") != CP2_3_IDENTITY:
		raise ValueError("CP2.4 recorded historical package identities differ")
	if gates.get("cp2_3ManifestSha256") != CP2_3_MANIFEST_SHA256 or gates.get("gatesPassed") is not True:
		raise ValueError("CP2.4 recorded pinned CP2.3 prerequisite gate is incomplete")
	for key, expected in EXPECTED_TOTALS.items():
		if gates.get("inventoryTotals", {}).get(key) != expected:
			raise ValueError("CP2.4 recorded prerequisite inventory reconciliation differs")
	from Aetherion.research.cp2_3 import analysis as cp23
	cp23._validate_recorded_prerequisite_verification({"verification": gates.get("prerequisiteVerifierResult")})
	cp2_3 = gates.get("cp2_3Verification")
	if not isinstance(cp2_3, dict) or cp2_3.get("analysisIdentity") != CP2_3_IDENTITY or \
	   cp2_3.get("manifestSha256") != CP2_3_MANIFEST_SHA256 or \
	   cp2_3.get("verificationMode") != "accepted-complete" or \
	   cp2_3.get("acceptedComplete") is not True or \
	   cp2_3.get("repositoryReportCopyVerified") is not True:
		raise ValueError("CP2.4 recorded pinned CP2.3 report-associated verification is incomplete")


def _report_text(identity: str, totals: dict, gate: dict, checks: dict, table_rows: dict,
				resource: dict, c03_counts: dict, c01_counts: dict) -> str:
	return f"""# Aetherion A2.1.2.2a.3.3 CP2.4 — Cross-Family Scientific Synthesis

- **Candidate identity:** `{identity}`
- **Status:** candidate for architectural review; architectural acceptance is **not claimed**.
- **Expectations:** V1 committed at `{EXPECTATIONS_REVISION}` before new CP2.4 outcome derivation.
- **Prerequisite verification:** freshly executed and recorded during construction; this package's later package-only verification does not rerun historical gates.
- **Scope:** descriptive synthesis of previously investigated synthetic fixtures, not a blinded or independent confirmatory experiment.
- **Accepted input identities:** D01–D10 `{ORIGINAL_IDENTITY}`; D11 `{D11_IDENTITY}`; CP2.1 `{CP2_1_IDENTITY}`; CP2.1 R1 `{CP2_1_R1_IDENTITY}`; CP2.2 `{CP2_2_IDENTITY}`; CP2.2 R1 `{CP2_2_R1_IDENTITY}`; CP2.3 `{CP2_3_IDENTITY}`.

## Inventory and method

All frozen families L01–L15 are included across baseline, compressed-D180 and delayed-D249. The accepted inventory reconciles to **{totals['experiments']:,} experiments**, **{totals['scheduledOrigins']:,} scheduled origins**, **{totals['configurationSlots']:,} configuration slots**, **{totals['successfulConfigurations']:,} successful**, **{totals['ineligibleConfigurations']:,} ineligible**, **{totals['failedConfigurations']:,} failed**, **{totals['aggregateRecords']:,} D08 aggregate records**, and **{totals['aggregateOriginAssociations']:,} D08A associations**. Four windows and four transformations are retained. The complete row-level scalar D03 metric inventory, every C02 row, every accepted D02 mapping, the C01 support-role views, the D06/D11 support and predicate summaries, and D01/D07C/D08/D08A coverage records are in the bound tables.

This work does not regenerate historical evidence, query D09, create fixtures, execute production numerical calculations, run an FFT, or forecast. D08 remains the authority for production aggregates; CP2.4 only summarizes accepted evidence. Overlapping origins and windows are dependent descriptive records; no inferential intervals, p-values, significance, superiority, preferred transform/window, or composite score are asserted.

## Unified family and transformation characterization

`family_profiles.csv.gz` preserves each predeclared mathematical definition. Constants and linear ramps have the expected ideal difference structure; alternating and periodic controls distinguish amplitude cancellation/attenuation and phase; impulses and level shifts produce transient versus persistent responses; the turning-point family has a piecewise-linear slope change; mixed and irregular families retain their deterministic components. These are mathematical descriptions of the frozen definitions, not labels inferred from outcomes. `transformation_profiles.csv.gz` preserves all scalar D03 origin-level rows with status, unit, numerator/denominator and source row. `cross_family_transformation_profiles.png` displays only the same-unit baseline/W02 first-difference RMS metric by family and transformation; absent defined values remain gaps. It is not a quality ranking.

Identity leaves constant levels unchanged and has zero phase delay. A trailing width-m moving average has a centered ideal response phase corresponding to `(m−1)/2` observations on its positive-sinc branch; it preserves a linear slope while shifting the level by the trailing-window centroid, and spreads isolated impulses across its support. Alternating/Nyquist behavior, periodic attenuation, and reversals are frequency dependent; persistent level changes and turning points also depend on boundary/support placement. Rounded finite support, warm-up, mapped coordinates, and unavailable states qualify the historical observations; none is silently filled.

## Training-window sensitivity

The full accepted D05/C02 rows are retained in `C02_training_window_sensitivity.csv.gz`, including W02 and alternate full-window operands, signed difference, units, statuses, support and fitting boundaries. The chart shows baseline Identity population-standard-deviation signed differences against W02, separately for W01, W03 and W04 and by family. C02 is a comparison of accepted full-window operands, **not** a common-coordinate comparison. Other metrics and units remain in the table rather than being pooled.

## Support, agreement, and realized coverage

`C01_population_summary.csv.gz` contains two explicit views per accepted pair row: complete-fourway primary values are available only when the joined D07 primary membership is eligible, realized and successful; pair-specific supplementary values remain separate. C03 table output distinguishes D06 matrix-wide and pair-specific roles and retains D11 endpoint, stencil, context and numerical predicate counts and point denominators independently. Unavailable, defined-empty, undefined, ineligible and failed states remain statuses, not false predicates. Coverage retains D01 scheduled totals, D02 execution states, D07C expected/realized population counts, all D08 aggregate rows, and D08A state/reason association counts. The support chart's panels do not combine these unlike denominators.

## Source-variant sensitivity

The 16,560 accepted D02 configuration mappings are retained individually. Scheduled-session ordinal/date, physical source row, eligible-observation coordinate, origin cutoff, fitting and warm-up boundaries, support identities and lifecycle statuses remain separately named. The coordinate chart plots only actual W01/E01 origin mappings from D02 for each family and variant; missing values are gaps, not interpolated continuity. The compressed-D180 and delayed-D249 variants change the mapping and support/availability populations; a scheduled coordinate is not a physical row or eligible coordinate. No unobserved values or continuity are inferred.

## Analytical frequency-response reference

For observation-index frequency `f` cycles/observation, `H_m(f)=(1/m)Σ[k=0..m−1]exp(−i2πfk)`. The table evaluates Identity and trailing SMA widths 2, 3 and 5 on the predeclared `j/512` grid, exact roots, Nyquist, and frozen periodic control frequencies. It records real/imaginary response, magnitude, phase and phase-delay status. DC is the continuous unit-gain limit; phase is unavailable at exact response zeros. Signed real gain prevents a magnitude-only display from hiding sign reversals. The chart is ideal analytical response, not an FFT result.

`frozen_control_response.csv.gz` separates exact ideal component controls from already accepted finite-window checks. CP2.1 checks for L04–L06 and CP2.3 component-decomposition checks for L10–L12 are rounded/mapped finite-support evidence; CP2.3 decomposition checks concern component-sum reconstruction, not an isolated spectral estimate. The ideal response must not be conflated with those finite-window records. All **{checks['finiteControlEvaluated']:,}** selected historical finite-control operand/decomposition checks reconcile within their unchanged accepted tolerances. Analytical checks evaluated **{checks['closedFormChecks']}** response cells, **{checks['dcChecks']}** DC limits, and **{checks['exactRootChecks']}** exact-zero cells; unexpected checks: **{len(checks['unexpected']) + checks['unexpectedFiniteControl']}**.

## Next-stage readiness and unresolved questions

The separate proposal, `A2_1_2_2A_3_3_CP2_4_FREQUENCY_DOMAIN_PROPOSAL.md`, is non-authorizing. Before any future experiment it requires explicit decisions on observation-coordinate semantics, raw versus smoothed input, trend/DC treatment, FFT normalization, finite-window and boundary behavior, leakage/resolution, component selection/reconstruction, and causal fitting versus future forecasting. No future frequency experiment or forecasting is authorized here.

## Limitations and verification

Fixtures are synthetic, deterministic and previously investigated; rounded components, finite support, overlapping origins, heterogeneous units, and variant-dependent mappings limit generalization. The synthesis establishes no real-market property, causal effect, statistical significance, superiority, or forecast skill. See the table inventory for exact source bindings and the manifest for raw/decoded table digests, chart bindings, implementation provenance and report bytes.

- C01 view rows: {c01_counts['rows']:,}; complete-fourway primary view rows: {c01_counts['primary']:,}; pair-specific supplementary view rows: {c01_counts['supplementary']:,}.
- C03 D06 source rows summarized: {c03_counts['D06Rows']:,}; D11 source rows summarized: {c03_counts['D11Rows']:,}; four independent predicate families retained.
- Output table rows: `{json.dumps(table_rows, sort_keys=True)}`.
- Resource observations: analysis {resource['analysisElapsedSeconds']:.3f}s; prerequisite verification {gate.get('verificationSeconds', 0):.3f}s; tables {resource['tableBytes']:,} compressed bytes / {resource['tableContentBytes']:,} decoded bytes; charts {resource['chartBytes']:,} bytes. These are environment-specific observations, not guarantees.

**Acceptance boundary:** Package integrity and report association do not establish architectural acceptance. CP2.4 remains a candidate and stops for architectural review.
"""


def _write_report(path: Path, text: str) -> None:
	data = text.encode("utf-8")
	if data.startswith(b"\xef\xbb\xbf") or b"\r" in data or not data.endswith(b"\n"):
		raise ValueError("CP2.4 report must be canonical UTF-8 without BOM and LF")
	path.write_bytes(data)


def _manifest_source(inputs: dict[str, Path], d11_path: Path, cp2_3_package: Path) -> dict:
	result = {}
	for label, path in (("d01D10Manifest", inputs["D01"].parent / "extraction_manifest.v1.json"),
		("d11Manifest", d11_path.parent / "c03_agreement_manifest.v1.json"),
		("cp2_3Manifest", cp2_3_package / "analysis_manifest.v1.json")):
		digest, size = sha256_file(path)
		result[label] = {"path": path.name, "sha256": digest, "bytes": size}
	return result


def _build_prerequisites(args) -> dict:
	from Aetherion.research.cp2_3 import analysis as cp23
	cp2_3 = cp23._verify_package(args.cp2_3_package, args.cp2_3_report_copy, accepted_complete=True,
		expected_identity=CP2_3_IDENTITY, expected_manifest_sha256=CP2_3_MANIFEST_SHA256)
	result = cp23._verify_prerequisites(args.original_output, args.d11_output, args.artifact_root, args.ledger,
		args.source_fixtures, args.cp2_1_package, args.cp2_1_r1_package, args.cp2_2_package,
		args.cp2_2_r1_package, args.cp2_1_r1_report_copy, args.cp2_2_report_copy, args.cp2_2_r1_report_copy)
	result["cp2_3Verification"] = cp2_3
	return result


def run_analysis(args) -> dict:
	output, report_copy = args.output.resolve(), args.report_copy.resolve()
	if output.exists() or report_copy.exists():
		raise ValueError("CP2.4 package and report-copy destinations must not exist")
	implementation = _implementation_provenance()
	expectations = _expectations_identity()
	gate_start = time.perf_counter()
	gates = _build_prerequisites(args)
	gate_seconds = time.perf_counter() - gate_start
	gate_record = {"freshPrerequisiteVerificationPerformed": True,
		"prerequisiteVerificationMode": "freshly-executed-and-recorded", "gatesPassed": True,
		"d01D10Identity": ORIGINAL_IDENTITY, "d11Identity": D11_IDENTITY,
		"cp2_1Identity": CP2_1_IDENTITY, "cp2_1R1Identity": CP2_1_R1_IDENTITY,
		"cp2_2Identity": CP2_2_IDENTITY, "cp2_2R1Identity": CP2_2_R1_IDENTITY,
		"cp2_3Identity": CP2_3_IDENTITY, "cp2_3ManifestSha256": CP2_3_MANIFEST_SHA256,
		"cp2_3Verification": gates["cp2_3Verification"],
		"verificationSeconds": gate_seconds, "inventoryTotals": dict(EXPECTED_TOTALS),
		"prerequisiteVerifierResult": {key: value for key, value in gates.items() if key != "cp2_3Verification"}}
	_verify_recorded_gate(gate_record)
	inputs = {key: args.original_output / filename for key, filename in TABLES.items()}
	d11_path = args.d11_output / D11_FILE
	for path in (*inputs.values(), d11_path):
		if not path.is_file():
			raise FileNotFoundError(f"CP2.4 accepted input is missing: {path}")
	staging = Path(tempfile.mkdtemp(prefix=f".{output.name}.staging-", dir=output.parent))
	try:
		counts, checks, plots, resources = _build_tables(inputs, d11_path, args.cp2_1_package, args.cp2_3_package, staging)
		scope_rows, totals = _reconciliation_from_scope(staging / "scope_inventory.csv.gz")
		charts_started = time.perf_counter()
		charts = _chart_bytes(staging, plots, staging / "ideal_frequency_response.csv.gz")
		resources["chartGenerationElapsedSeconds"] = time.perf_counter() - charts_started
		inventory = _table_inventory(staging)
		rows_by_name = {item["path"]: item["rowCount"] for item in inventory}
		c01_counts = {"rows": rows_by_name["C01_population_summary.csv.gz"],
			"primary": rows_by_name["C01_population_summary.csv.gz"] // 2,
			"supplementary": rows_by_name["C01_population_summary.csv.gz"] // 2}
		c03_counts = {"D06Rows": counts["D06Rows"], "D11Rows": counts["D11Rows"]}
		resource_values = {**resources, "tableBytes": sum(row["bytes"] for row in inventory),
			"tableContentBytes": sum(row["contentBytes"] for row in inventory), "chartBytes": sum(chart["bytes"] for chart in charts)}
		schema_path = RESEARCH_DIR / "analysis_schema.v1.json"
		schema_digest, schema_bytes = sha256_file(schema_path)
		schema_identity = {"path": schema_path.name, "sha256": schema_digest, "bytes": schema_bytes}
		selected_sources = [{"fixtureId": row["fixtureId"], "variantId": row["variantId"],
			"sourceChecksumSha256": row["sourceChecksumSha256"], "datasetFingerprint": row["datasetFingerprint"],
			"manifestIdentity": row["manifestIdentity"]} for row in scope_rows]
		material = {"schema": SCHEMA, "schemaVersion": 1,
			"candidateStatus": "candidate-not-architecturally-accepted",
			"implementation": implementation, "analysisSchema": schema_identity, "expectations": expectations,
			"acceptedInputs": {**ACCEPTED_INPUT_IDENTITIES, "verification": gate_record},
			"selectedExperimentInventory": scope_rows,
			"selectedExperimentInventorySha256": hashlib.sha256(canonical_json(scope_rows).encode("utf-8")).hexdigest(),
			"sourceEvidence": _manifest_source(inputs, d11_path, args.cp2_3_package),
			"selectedSourceIdentities": selected_sources,
			"selection": {"fixtures": list(FIXTURES), "variants": list(VARIANTS), "windows": list(WINDOWS),
				"transformations": list(TRANSFORMS), "originRule": "all accepted rows for all 23 scheduled origins; no new numerical production execution",
				"expectationsRevision": EXPECTATIONS_REVISION, "frequencyGrid": "j/512, j=0..256 plus frozen controls and exact roots",
				"frequencyUnits": "cycles per observation; angular frequency radians per observation"},
			"reconciliationTotals": totals, "tables": inventory, "charts": charts,
			"analyticalChecks": {**checks, "unexpected": len(checks["unexpected"]),
				"D02ConfigurationRows": counts["D02Rows"], "D08AggregateRows": counts["D08Rows"],
				"D08AAssociationRows": counts["D08ARows"], "D03ScalarRows": counts["scalarMetricRows"],
				"C02Rows": counts["C02Rows"], "C01ViewRows": rows_by_name["C01_population_summary.csv.gz"],
				"D06RowsSummarized": counts["D06Rows"], "D11RowsSummarized": counts["D11Rows"]},
			"resources": resource_values}
		identity = _identity(material)
		text = _report_text(identity, totals, {**gate_record, "verificationSeconds": gate_seconds}, checks,
			rows_by_name, resource_values, c03_counts, c01_counts)
		_write_report(staging / REPORT_FILENAME, text)
		report_digest, report_size = sha256_file(staging / REPORT_FILENAME)
		manifest = {**material, "identityMaterial": material, "analysisIdentity": identity,
			"report": {"path": REPORT_FILENAME, "sha256": report_digest, "bytes": report_size,
				"copyRelativePath": REPORT_COPY, "copySha256": report_digest, "copyBytes": report_size,
				"scientificReportAssociation": identity},
			"deterministicTablesVersusPng": "table bytes and decoded contents are deterministic; PNG byte encoding is environment-dependent"}
		manifest_bytes = (json.dumps(manifest, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False) + "\n").encode("utf-8")
		(staging / "analysis_manifest.v1.json").write_bytes(manifest_bytes)
		_verify_package(staging, report_copy=None, report_associated=False)
		output.parent.mkdir(parents=True, exist_ok=True)
		if output.exists():
			raise ValueError("CP2.4 package destination appeared during staging")
		os.replace(staging, output)
		report_copy.parent.mkdir(parents=True, exist_ok=True)
		if report_copy.exists():
			raise ValueError("CP2.4 repository report-copy destination appeared during publication")
		_copy_report_atomic(output / REPORT_FILENAME, report_copy)
		verification = _verify_package(output, report_copy=report_copy, report_associated=True)
		return {**verification, "freshPrerequisiteVerificationPerformed": True,
			"prerequisiteVerificationMode": "freshly-executed-and-recorded", "resourceObservations": resource_values}
	except BaseException:
		if staging.exists():
			shutil.rmtree(staging)
		raise


def _verify_package(directory: Path, report_copy: Path | None = None, report_associated: bool = False) -> dict:
	manifest_path = directory / "analysis_manifest.v1.json"
	if not manifest_path.is_file():
		raise ValueError("CP2.4 manifest is missing")
	manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
	if not isinstance(manifest, dict) or manifest.get("schema") != SCHEMA or type(manifest.get("schemaVersion")) is not int or manifest["schemaVersion"] != 1:
		raise ValueError("CP2.4 manifest schema/version mismatch")
	if set(manifest) != set(IDENTITY_MATERIAL_KEYS) | {"identityMaterial", "analysisIdentity", "report", "deterministicTablesVersusPng"}:
		raise ValueError("CP2.4 manifest contains missing or unexpected fields")
	material = _require_keys(manifest.get("identityMaterial"), IDENTITY_MATERIAL_KEYS, "identity material")
	for key in IDENTITY_MATERIAL_KEYS:
		if manifest.get(key) != material[key]:
			raise ValueError(f"CP2.4 top-level identity material differs: {key}")
	if material["schema"] != SCHEMA or material["schemaVersion"] != 1 or material["candidateStatus"] != "candidate-not-architecturally-accepted":
		raise ValueError("CP2.4 identity material status/schema is invalid")
	identity = manifest.get("analysisIdentity")
	if identity != _identity(material):
		raise ValueError("CP2.4 identity does not reconcile to exact identity material")
	accepted = _require_keys(material["acceptedInputs"], set(ACCEPTED_INPUT_IDENTITIES) | {"verification"}, "accepted inputs")
	for key, expected in ACCEPTED_INPUT_IDENTITIES.items():
		if accepted[key] != expected:
			raise ValueError(f"CP2.4 accepted input identity differs: {key}")
	_verify_recorded_gate(accepted["verification"])
	implementation = _require_keys(material["implementation"], {"revision", "branch", "workingTree", "expectationsRevision", "files", "pythonVersion", "platform"}, "implementation provenance")
	if not isinstance(implementation["revision"], str) or len(implementation["revision"]) != 40 or any(c not in "0123456789abcdef" for c in implementation["revision"]) or implementation["branch"] != "draft/A2.1.2.2a.3.3-CP2.4" or implementation["workingTree"] != "clean" or implementation["expectationsRevision"] != EXPECTATIONS_REVISION or not implementation["pythonVersion"] or not implementation["platform"]:
		raise ValueError("CP2.4 implementation provenance is malformed")
	expected_files = {"Aetherion/research/cp2_4/analysis.py", "Aetherion/research/cp2_4/analysis_schema.v1.json", "Aetherion/research/cp2_4/analysis_tests.py"}
	seen_files = set()
	for item in implementation["files"]:
		item = _require_keys(item, {"path", "sha256", "bytes"}, "implementation file")
		if item["path"] not in expected_files or item["path"] in seen_files or not _is_sha256(item["sha256"]):
			raise ValueError("CP2.4 implementation file provenance inventory is invalid")
		seen_files.add(item["path"])
		path = REPO_ROOT / PurePosixPath(item["path"])
		if not path.is_file() or sha256_file(path) != (item["sha256"], item["bytes"]):
			raise ValueError("CP2.4 implementation source digest/size mismatch")
	if seen_files != expected_files:
		raise ValueError("CP2.4 implementation file inventory is incomplete")
	schema_path = RESEARCH_DIR / "analysis_schema.v1.json"
	if material["analysisSchema"] != {"path": schema_path.name, "sha256": sha256_file(schema_path)[0], "bytes": schema_path.stat().st_size}:
		raise ValueError("CP2.4 analysis schema digest/size mismatch")
	schema = json.loads(schema_path.read_text(encoding="utf-8"))
	if schema.get("schema") != "aetherion.a2.long-history-cp2-4-cross-family-analysis.v1" or schema.get("identitySchema") != IDENTITY_SCHEMA or schema.get("acceptedInputs") != ACCEPTED_INPUT_IDENTITIES:
		raise ValueError("CP2.4 analysis schema identity or inputs differ")
	if set(schema) != {"schema", "identitySchema", "schemaVersion", "acceptedInputs", "tables", "charts"} or schema.get("schemaVersion") != 1:
		raise ValueError("CP2.4 analysis schema has unexpected fields or version")
	if schema.get("tables") != [{"path": name, "columns": list(TABLE_HEADERS[name])} for name in TABLE_NAMES] or schema.get("charts") != [{"path": name, "sourceTables": list(sources)} for name, sources in CHART_SOURCES.items()]:
		raise ValueError("CP2.4 analysis schema table/chart inventory differs")
	expectations = _require_keys(material["expectations"], {"path", "revision", "sha256", "bytes"}, "expectations")
	if expectations["path"] != EXPECTATIONS_PATH or expectations["revision"] != EXPECTATIONS_REVISION or not _is_sha256(expectations["sha256"]):
		raise ValueError("CP2.4 frozen expectations association is invalid")
	if sha256_file(REPO_ROOT / PurePosixPath(EXPECTATIONS_PATH)) != (expectations["sha256"], expectations["bytes"]):
		raise ValueError("CP2.4 frozen expectations raw-byte identity mismatch")
	selection = material["selection"]
	if selection != {"fixtures": list(FIXTURES), "variants": list(VARIANTS), "windows": list(WINDOWS),
		"transformations": list(TRANSFORMS), "originRule": "all accepted rows for all 23 scheduled origins; no new numerical production execution",
		"expectationsRevision": EXPECTATIONS_REVISION, "frequencyGrid": "j/512, j=0..256 plus frozen controls and exact roots",
		"frequencyUnits": "cycles per observation; angular frequency radians per observation"}:
		raise ValueError("CP2.4 selection contract differs from frozen expectations")
	source_evidence = _require_keys(material["sourceEvidence"], {"d01D10Manifest", "d11Manifest", "cp2_3Manifest"}, "source evidence")
	for key, expected_path in (("d01D10Manifest", "extraction_manifest.v1.json"),
		("d11Manifest", "c03_agreement_manifest.v1.json"), ("cp2_3Manifest", "analysis_manifest.v1.json")):
		item = _require_keys(source_evidence[key], {"path", "sha256", "bytes"}, f"{key} source evidence")
		if item["path"] != expected_path or not _is_sha256(item["sha256"]) or type(item["bytes"]) is not int or item["bytes"] <= 0:
			raise ValueError(f"CP2.4 {key} source identity is invalid")
	table_records = material["tables"]
	if not isinstance(table_records, list) or any(not isinstance(item, dict) for item in table_records) or [item.get("path") for item in table_records] != list(TABLE_NAMES):
		raise ValueError("CP2.4 table inventory is missing, duplicated, or out of schema order")
	table_counts, bytes_raw, bytes_content = {}, 0, 0
	for item in table_records:
		item = _require_keys(item, {"path", "sha256", "bytes", "contentSha256", "contentBytes", "rowCount"}, "table record")
		name = item["path"]
		if not _is_sha256(item["sha256"]) or not _is_sha256(item["contentSha256"]):
			raise ValueError(f"CP2.4 table digest is malformed: {name}")
		path = _safe_package_file(directory, name, "table")
		if not path.is_file() or sha256_file(path) != (item["sha256"], item["bytes"]):
			raise ValueError(f"CP2.4 raw table digest/size mismatch: {name}")
		decoded, decoded_size, first, last, row_count = hashlib.sha256(), 0, b"", b"", 0
		with gzip.open(path, "rb") as stream:
			for block in iter(lambda: stream.read(1024 * 1024), b""):
				if not first:
					first = block[:3]
				if b"\r" in block:
					raise ValueError(f"CP2.4 table contains CR line endings: {name}")
				decoded.update(block)
				decoded_size += len(block)
				last = block[-1:]
		if first.startswith(b"\xef\xbb\xbf") or last != b"\n" or (decoded.hexdigest(), decoded_size) != (item["contentSha256"], item["contentBytes"]):
			raise ValueError(f"CP2.4 decoded table digest/size/encoding mismatch: {name}")
		with gzip.open(path, "rt", encoding="utf-8", newline="") as stream:
			reader = csv.DictReader(stream)
			if tuple(reader.fieldnames or ()) != TABLE_HEADERS[name]:
				raise ValueError(f"CP2.4 schema/header mismatch: {name}")
			for row in reader:
				row_count += 1
				if name == "ideal_frequency_response.csv.gz":
					for field in ("realGain", "imaginaryGain", "amplitude", "signedRealGain"):
						if not math.isfinite(float(row[field])):
							raise ValueError("CP2.4 frequency response has a non-finite value")
		if row_count != item["rowCount"]:
			raise ValueError(f"CP2.4 table row count mismatch: {name}")
		table_counts[name] = row_count
		bytes_raw += item["bytes"]
		bytes_content += item["contentBytes"]
	if table_counts.get("family_profiles.csv.gz") != 15:
		raise ValueError("CP2.4 frozen family profile count differs")
	if table_counts.get("source_variant_sensitivity.csv.gz") != EXPECTED_TOTALS["configurationSlots"]:
		raise ValueError("CP2.4 source-variant mapping rows differ from accepted D02 slots")
	_structure_checks = _verify_structural_tables(directory)
	if _structure_checks["D02Rows"] != EXPECTED_TOTALS["configurationSlots"] or \
	   _structure_checks["D02Succeeded"] != EXPECTED_TOTALS["successfulConfigurations"] or \
	   _structure_checks["D02Ineligible"] != EXPECTED_TOTALS["ineligibleConfigurations"] or \
	   _structure_checks["D02Failed"] != EXPECTED_TOTALS["failedConfigurations"] or \
	   _structure_checks["D01Rows"] != EXPECTED_TOTALS["experiments"] or \
	   _structure_checks["D08Rows"] != EXPECTED_TOTALS["aggregateRecords"] or \
	   _structure_checks["D08AAssociations"] != EXPECTED_TOTALS["aggregateOriginAssociations"]:
		raise ValueError("CP2.4 emitted status/denominator rows do not reconcile to accepted inventory")
	# Exact package file inventory rejects unbound additions and missing artifacts.
	expected_package_files = {"analysis_manifest.v1.json", REPORT_FILENAME, *TABLE_NAMES, *CHART_NAMES}
	actual_package_files = {entry.name for entry in directory.iterdir() if entry.is_file()}
	if actual_package_files != expected_package_files or any(entry.is_dir() for entry in directory.iterdir()):
		raise ValueError("CP2.4 package artifact inventory contains missing, duplicate, or extra artifacts")
	chart_records = material["charts"]
	if not isinstance(chart_records, list) or any(not isinstance(item, dict) for item in chart_records) or [item.get("path") for item in chart_records] != list(CHART_NAMES):
		raise ValueError("CP2.4 chart inventory is missing, duplicated, or out of schema order")
	chart_bytes = 0
	for item in chart_records:
		item = _require_keys(item, {"path", "sha256", "bytes", "environmentDependent", "sourceTables"}, "chart record")
		name = item["path"]
		if item["sourceTables"] != list(CHART_SOURCES[name]) or item["environmentDependent"] is not True or not _is_sha256(item["sha256"]):
			raise ValueError(f"CP2.4 chart source binding differs: {name}")
		chart_path = _safe_package_file(directory, name, "chart")
		if not chart_path.is_file() or sha256_file(chart_path) != (item["sha256"], item["bytes"]):
			raise ValueError(f"CP2.4 chart digest/size mismatch: {name}")
		chart_bytes += item["bytes"]
	if material["selectedExperimentInventory"] != _scope_rows_from_file(directory / "scope_inventory.csv.gz") or hashlib.sha256(canonical_json(material["selectedExperimentInventory"]).encode("utf-8")).hexdigest() != material["selectedExperimentInventorySha256"]:
		raise ValueError("CP2.4 scope inventory identity differs from its verified table")
	expected_sources = [{"fixtureId": row["fixtureId"], "variantId": row["variantId"],
		"sourceChecksumSha256": row["sourceChecksumSha256"], "datasetFingerprint": row["datasetFingerprint"],
		"manifestIdentity": row["manifestIdentity"]} for row in material["selectedExperimentInventory"]]
	if material["selectedSourceIdentities"] != expected_sources or any(not _is_sha256(row["sourceChecksumSha256"]) or not row["datasetFingerprint"] or not row["manifestIdentity"] for row in expected_sources):
		raise ValueError("CP2.4 source identities differ from the selected experiment inventory")
	_, totals = _reconciliation_from_scope(directory / "scope_inventory.csv.gz")
	if material["reconciliationTotals"] != totals or manifest.get("reconciliationTotals") not in (None, totals):
		raise ValueError("CP2.4 reconciliation totals do not match emitted scope rows")
	checks = material["analyticalChecks"]
	if not isinstance(checks, dict) or checks.get("unexpected") != 0 or checks.get("unexpectedFiniteControl") != 0 or checks.get("finiteControlEvaluated") != checks.get("finiteControlSourceRows") or checks.get("finiteControlEvaluated", 0) <= 0 or checks.get("closedFormChecks") != checks.get("frequencyRows") or checks.get("dcChecks") != 4 or checks.get("D02ConfigurationRows") != EXPECTED_TOTALS["configurationSlots"] or checks.get("D08AggregateRows") != EXPECTED_TOTALS["aggregateRecords"] or checks.get("D08AAssociationRows") != EXPECTED_TOTALS["aggregateOriginAssociations"]:
		raise ValueError("CP2.4 analytical checks or source reconciliation are invalid")
	if checks.get("frequencyRows") != table_counts.get("ideal_frequency_response.csv.gz") or \
	   checks.get("exactRootChecks") != _structure_checks["FrequencyZeroRows"] or \
	   checks.get("identityChecks") != _structure_checks["IdentityFrequencyRows"] or \
	   checks.get("D03ScalarRows") != table_counts.get("transformation_profiles.csv.gz") or \
	   checks.get("C02Rows") != table_counts.get("C02_training_window_sensitivity.csv.gz") or \
	   checks.get("C01ViewRows") != table_counts.get("C01_population_summary.csv.gz") or \
	   checks.get("D06RowsSummarized") != _structure_checks["D06SourceRows"] or \
	   checks.get("D11RowsSummarized") != _structure_checks["D11SourceRows"]:
		raise ValueError("CP2.4 analytical check row counts differ from tables")
	report = _require_keys(manifest.get("report"), {"path", "sha256", "bytes", "copyRelativePath", "copySha256", "copyBytes", "scientificReportAssociation"}, "report association")
	if report["path"] != REPORT_FILENAME or report["copyRelativePath"] != REPORT_COPY or report["scientificReportAssociation"] != identity or not _is_sha256(report["sha256"]):
		raise ValueError("CP2.4 report path or identity association is invalid")
	report_path = _safe_package_file(directory, report["path"], "report")
	if not report_path.is_file() or sha256_file(report_path) != (report["sha256"], report["bytes"]):
		raise ValueError("CP2.4 package report raw-byte digest/size mismatch")
	report_bytes = report_path.read_bytes()
	try:
		report_text = report_bytes.decode("utf-8", errors="strict")
	except UnicodeDecodeError as error:
		raise ValueError("CP2.4 report is not UTF-8") from error
	if report_bytes.startswith(b"\xef\xbb\xbf") or b"\r" in report_bytes or identity not in report_text or "architectural acceptance is **not claimed**" not in report_text:
		raise ValueError("CP2.4 report encoding or acceptance boundary is invalid")
	if report_associated:
		if report_copy is None or report_copy.resolve() != (REPO_ROOT / PurePosixPath(REPORT_COPY)).resolve():
			raise ValueError("CP2.4 report-associated mode requires the exact manifest-bound repository path")
		if sha256_file(report_copy) != (report["copySha256"], report["copyBytes"]) or report_copy.read_bytes() != report_path.read_bytes():
			raise ValueError("CP2.4 repository report copy raw bytes differ")
	elif report_copy is not None:
		raise ValueError("CP2.4 package-only verification must not accept an unchecked report copy")
	return {"analysisIdentity": identity, "candidateStatus": material["candidateStatus"],
		"packageIntegrity": "passed", "reportAssociated": report_associated,
		"freshPrerequisiteVerificationPerformed": False,
		"prerequisiteVerificationMode": "recorded-evidence-validated-not-rerun",
		"tableCount": len(TABLE_NAMES), "chartCount": len(CHART_NAMES), "tableRows": table_counts,
		"tableBytes": bytes_raw, "tableContentBytes": bytes_content, "chartBytes": chart_bytes}


def _scope_rows_from_file(path: Path) -> list[dict]:
	with gzip.open(path, "rt", encoding="utf-8", newline="") as stream:
		return list(csv.DictReader(stream))


def _verify_structural_tables(directory: Path) -> dict:
	counts = Counter()
	counts.update({"D02Rows": 0, "D02Succeeded": 0, "D02Ineligible": 0, "D02Failed": 0})
	expected_frequency, frequency_checks = _frequency_rows()
	with gzip.open(directory / "ideal_frequency_response.csv.gz", "rt", encoding="utf-8", newline="") as stream:
		observed_frequency = list(csv.DictReader(stream))
	if observed_frequency != expected_frequency or frequency_checks["unexpected"]:
		raise ValueError("CP2.4 ideal frequency-response values do not match the analytical formula")
	counts["FrequencyRows"] = len(observed_frequency)
	counts["FrequencyZeroRows"] = sum(row["zeroResponse"] == "true" for row in observed_frequency)
	counts["IdentityFrequencyRows"] = sum(row["widthObservations"] == "1" for row in observed_frequency)
	control_keys = set()
	finite_coverage = set()
	with gzip.open(directory / "frozen_control_response.csv.gz", "rt", encoding="utf-8", newline="") as stream:
		for row in csv.DictReader(stream):
			if row["recordType"] == "ideal-control":
				key = (row["fixtureId"], row["component"], row["transformationIdentifier"])
				if key in control_keys:
					raise ValueError("CP2.4 ideal control is duplicated")
				control_keys.add(key)
				if row["fixtureId"] not in {"L04", "L05", "L06", "L10", "L11", "L12"} or row["transformationIdentifier"] not in WIDTHS:
					raise ValueError("CP2.4 ideal control is outside the frozen periodic/alternating set")
				periods = {("L04", "alternating period-2 component"): 2, ("L05", "single period-20 component"): 20,
					("L06", "period-18 component"): 18, ("L06", "period-7 component"): 7,
					("L10", "period-16 component"): 16, ("L11", "period-20 component"): 20,
					("L12", "period-18 component"): 18}
				amplitudes = {("L04", "alternating period-2 component"): 2.0, ("L05", "single period-20 component"): 4.0,
					("L06", "period-18 component"): 3.0, ("L06", "period-7 component"): 2.0,
					("L10", "period-16 component"): 2.0, ("L11", "period-20 component"): 3.0,
					("L12", "period-18 component"): 3.0}
				period = int(row["periodObservations"])
				if period != periods[(row["fixtureId"], row["component"])] or abs(float(row["inputAmplitude"]) - amplitudes[(row["fixtureId"], row["component"])]) > 1e-12:
					raise ValueError("CP2.4 ideal control period or amplitude differs from its frozen component")
				response, phase_status, delay_status, delay, _ = _frequency_response(WIDTHS[row["transformationIdentifier"]], 1 / period)
				if abs(float(row["idealRealGain"]) - response.real) > 1e-12 or abs(float(row["idealImaginaryGain"]) - response.imag) > 1e-12 or abs(float(row["idealAmplitude"]) - abs(response) * float(row["inputAmplitude"])) > 1e-12:
					raise ValueError("CP2.4 ideal control response does not reconcile to the frozen component")
				if abs(response) <= 1e-12:
					if row["idealPhaseRadians"] != NULL or row["idealPhaseDelayObservations"] != NULL:
						raise ValueError("CP2.4 zero-response control has a defined phase or delay")
				elif abs(float(row["idealPhaseRadians"]) - math.atan2(response.imag, response.real)) > 1e-12:
					raise ValueError("CP2.4 ideal control phase differs from its complex response")
				if row["idealPhaseStatus"] != phase_status or row["phaseDelayStatus"] != delay_status or (delay is not None and abs(float(row["idealPhaseDelayObservations"]) - delay) > 1e-12):
					raise ValueError("CP2.4 ideal control phase-delay status differs from the analytical response")
			elif row["recordType"] == "accepted-finite-window-summary":
				if row["variantId"] not in VARIANTS or row["windowIdentifier"] not in WINDOWS or row["transformationIdentifier"] not in WIDTHS or int(row["acceptedFiniteRowCount"]) <= 0:
					raise ValueError("CP2.4 finite-window control summary is incomplete")
				if row["acceptedFiniteSourceIdentity"] == CP2_1_IDENTITY:
					if not row["acceptedFiniteSourceTable"].startswith("CP2.1:") or row["fixtureId"] not in {"L04", "L05", "L06"}:
						raise ValueError("CP2.4 CP2.1 finite-control source association is invalid")
				elif row["acceptedFiniteSourceIdentity"] == CP2_3_IDENTITY:
					if not row["acceptedFiniteSourceTable"].startswith("CP2.3:") or row["fixtureId"] not in {"L10", "L11", "L12"}:
						raise ValueError("CP2.4 CP2.3 finite-control source association is invalid")
				finite_coverage.add((row["fixtureId"], row["variantId"], row["windowIdentifier"], row["transformationIdentifier"]))
			else:
				raise ValueError("CP2.4 frozen-control record type is invalid")
	expected_controls = {(family, component, transform) for family, component, _period, _amplitude in (
		("L04", "alternating period-2 component", 2, 2.0), ("L05", "single period-20 component", 20, 4.0),
		("L06", "period-18 component", 18, 3.0), ("L06", "period-7 component", 7, 2.0),
		("L10", "period-16 component", 16, 2.0), ("L11", "period-20 component", 20, 3.0),
		("L12", "period-18 component", 18, 3.0)) for transform in TRANSFORMS}
	expected_finite_coverage = {(family, variant, window, transform)
		for family in ("L04", "L05", "L06", "L10", "L11", "L12")
		for variant in VARIANTS for window in WINDOWS for transform in TRANSFORMS}
	if control_keys != expected_controls or finite_coverage != expected_finite_coverage:
		raise ValueError("CP2.4 frozen analytical controls or accepted finite-window sources are incomplete")
	configuration_keys = set()
	for table_name in ("source_variant_sensitivity.csv.gz",):
		with gzip.open(directory / table_name, "rt", encoding="utf-8", newline="") as stream:
			for row in csv.DictReader(stream):
				key = (row["fixtureId"], row["variantId"], row["scheduleOrdinal"], row["windowIdentifier"], row["transformationIdentifier"])
				if key in configuration_keys:
					raise ValueError("CP2.4 D02 source-variant configuration key is duplicated")
				configuration_keys.add(key)
				if row["fixtureId"] not in FIXTURES or row["variantId"] not in VARIANTS or row["windowIdentifier"] not in WINDOWS or row["transformationIdentifier"] not in TRANSFORMS:
					raise ValueError("CP2.4 D02 configuration is outside the frozen matrix")
				if row["eligibilityStatus"] == "Eligible" and row["executionStatus"] == "Succeeded":
					counts["D02Succeeded"] += 1
				elif row["eligibilityStatus"] == "Excluded" and row["executionStatus"] == "NotAttemptedPreflightExcluded":
					counts["D02Ineligible"] += 1
				elif row["executionStatus"] == "Failed":
					counts["D02Failed"] += 1
				else:
					raise ValueError("CP2.4 D02 eligibility/execution state is inconsistent")
				counts["D02Rows"] += 1
	if counts["D02Rows"] != EXPECTED_TOTALS["configurationSlots"]:
		raise ValueError("CP2.4 D02 configurations are missing or duplicated")
	coverage_counts = Counter()
	association_count = 0
	with gzip.open(directory / "coverage_summary.csv.gz", "rt", encoding="utf-8", newline="") as stream:
		for row in csv.DictReader(stream):
			kind = row["evidenceKind"]
			coverage_counts[kind] += 1
			if kind == "D02-configuration":
				if row["status"] not in {"Succeeded", "Ineligible", "Failed"}:
					raise ValueError("CP2.4 coverage summary lost a D02 lifecycle state")
				if row["status"] == "Ineligible" and json.loads(row["evidenceJson"])["eligibilityStatus"] != "Excluded":
					raise ValueError("CP2.4 ineligible configuration state does not match accepted D02")
			elif kind == "D08-aggregate":
				original = json.loads(row["evidenceJson"])
				if row["status"] != original["summaryStatus"] or row["denominator"] != original["coverageDenominator"] or row["numerator"] != original["coverageNumerator"]:
					raise ValueError("CP2.4 D08 status or coverage denominator differs from accepted evidence")
			elif kind == "D07C-population":
				original = json.loads(row["evidenceJson"])
				if row["expectedCount"] != original["expectedOrigins"] or row["realizedCount"] != original["realizedMemberOrigins"]:
					raise ValueError("CP2.4 D07C expected/realized population counts differ")
			elif kind == "D08A-origin-association":
				value = int(row["rowCount"])
				if value <= 0:
					raise ValueError("CP2.4 D08A association group has a nonpositive count")
				association_count += value
		counts["D01Rows"] = coverage_counts["D01-experiment"]
		counts["D02CoverageRows"] = coverage_counts["D02-configuration"]
		counts["D07CRows"] = coverage_counts["D07C-population"]
		counts["D08Rows"] = coverage_counts["D08-aggregate"]
		counts["D08AAssociations"] = association_count
		if counts["D02CoverageRows"] != counts["D02Rows"]:
			raise ValueError("CP2.4 D02 coverage table does not reconcile to source mappings")
	# C01 roles are emitted as separate per-pair views, never collapsed into one population.
	role_counts = Counter()
	role_keys = Counter()
	with gzip.open(directory / "C01_population_summary.csv.gz", "rt", encoding="utf-8", newline="") as stream:
		for row in csv.DictReader(stream):
			role = row["populationRole"]
			if role not in {"complete-fourway-primary", "pair-specific-supplementary"}:
				raise ValueError("CP2.4 C01 support role is invalid")
			primary_member = row["primaryMembershipExpected"] == "true" and row["primaryMembershipRealized"] == "true" and row["primaryMembershipState"] == "Succeeded"
			if role == "complete-fourway-primary" and not primary_member and (row["viewStatus"] != "Unavailable" or row["viewValueJson"] != NULL):
				raise ValueError("CP2.4 C01 primary value is available outside realized primary membership")
			pair = (row["fixtureId"], row["variantId"], row["scheduleOrdinal"], row["windowIdentifier"],
				row["referenceTransformation"], row["transformationIdentifier"], row["metricIdentifier"], role)
			role_keys[pair] += 1
			role_counts[role] += 1
		for key, count in role_keys.items():
			if count != 1:
				raise ValueError("CP2.4 C01 population view has a duplicate association")
	if role_counts["complete-fourway-primary"] != role_counts["pair-specific-supplementary"]:
		raise ValueError("CP2.4 C01 primary and supplementary views do not pair")
	counts["C01Rows"] = sum(role_counts.values())
	# D06 support and D11 predicates are kept separate; denominators are never used as truth counts.
	d06_rows = d11_rows = 0
	allowed_roles = {"matrix-wide-primary-all-16", "pair-specific-supplementary", "complete-fourway-primary"}
	with gzip.open(directory / "C03_agreement_summary.csv.gz", "rt", encoding="utf-8", newline="") as stream:
		for row in csv.DictReader(stream):
			if row["supportRole"] not in allowed_roles:
				raise ValueError("CP2.4 C03 support role is invalid")
			row_count = int(row["rowCount"])
			if row_count <= 0:
				raise ValueError("CP2.4 C03 summary has a nonpositive source-row count")
			if row["evidenceKind"] == "D06-C03":
				d06_rows += row_count
			elif row["evidenceKind"] == "D11-predicate":
				if row["predicate"] not in {"endpoint", "stencil", "context", "numerical"}:
					raise ValueError("CP2.4 D11 predicate category is invalid")
				denominator = int(row["denominatorSum"])
				points = int(row["pointEvidenceCountSum"])
				if denominator < 0 or points < denominator or denominator != int(row["trueCount"]) + int(row["falseCount"]):
					raise ValueError("CP2.4 D11 predicate denominator does not reconcile with established true/false counts")
				for name in ("trueCount", "falseCount", "unestablishedCount", "unavailableCount", "notApplicableCount", "failureCount"):
					if int(row[name]) < 0:
						raise ValueError("CP2.4 D11 predicate count is negative")
				d11_rows += row_count
			else:
				raise ValueError("CP2.4 C03 evidence kind is invalid")
	counts["D06SourceRows"] = d06_rows
	counts["D11SourceRows"] = d11_rows // 4
	if d11_rows % 4:
		raise ValueError("CP2.4 D11 predicate summaries do not retain all four independent predicates")
	return dict(counts)


def _copy_report_atomic(source: Path, destination: Path) -> None:
	if destination.exists():
		raise ValueError(f"CP2.4 report copy already exists: {destination}")
	destination.parent.mkdir(parents=True, exist_ok=True)
	fd, temp_name = tempfile.mkstemp(prefix=f".{destination.name}.staging-", dir=destination.parent)
	try:
		with os.fdopen(fd, "wb") as stream:
			stream.write(source.read_bytes())
		os.replace(temp_name, destination)
	except BaseException:
		if os.path.exists(temp_name):
			os.unlink(temp_name)
		raise


def _default_args(parser: argparse.ArgumentParser) -> None:
	root = Path(r"D:\Aetherion-Cp1Artifacts")
	derived = Path(r"D:\Aetherion-Cp1Derived")
	parser.add_argument("--original-output", type=Path, default=derived / "complete")
	parser.add_argument("--d11-output", type=Path, default=derived / "c03-agreement-complete")
	parser.add_argument("--artifact-root", type=Path, default=root)
	parser.add_argument("--ledger", type=Path, default=root / "study" / "cp2_study_ledger.v1.json")
	parser.add_argument("--source-fixtures", type=Path, default=REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_1_source_fixtures")
	parser.add_argument("--cp2-1-package", type=Path, default=REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP2_1")
	parser.add_argument("--cp2-1-r1-package", type=Path, default=REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP2_1_R1")
	parser.add_argument("--cp2-2-package", type=Path, default=REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP2_2" / "analysis_v1")
	parser.add_argument("--cp2-2-r1-package", type=Path, default=root / "study" / "cp2_2-r1-v1")
	parser.add_argument("--cp2-3-package", type=Path, default=root / "study" / "cp2_3-v1")
	parser.add_argument("--cp2-1-r1-report-copy", type=Path, default=REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP2_1_R1" / "r1_report.md")
	parser.add_argument("--cp2-2-report-copy", type=Path, default=REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP2_2" / "analysis_v1" / "A2_1_2_2A_3_3_CP2_2_TRANSIENT_AND_PERSISTENT_LOCAL_DYNAMICS.md")
	parser.add_argument("--cp2-2-r1-report-copy", type=Path, default=root / "study" / "cp2_2-r1-v1" / "A2_1_2_2A_3_3_CP2_2_R1_REFINEMENT.md")
	parser.add_argument("--cp2-3-manifest-sha256", default=CP2_3_MANIFEST_SHA256)
	parser.add_argument("--cp2-3-report-copy", type=Path, default=REPO_ROOT / "Aetherion" / "docs" / "A2_1_2_2A_3_3_CP2_3_MIXED_AND_IRREGULAR_SIGNALS.md")


def main(argv: list[str] | None = None) -> int:
	parser = argparse.ArgumentParser(description=__doc__)
	sub = parser.add_subparsers(dest="command", required=True)
	build = sub.add_parser("build")
	_default_args(build)
	build.add_argument("--output", type=Path, required=True)
	build.add_argument("--report-copy", type=Path, default=REPO_ROOT / PurePosixPath(REPORT_COPY))
	verify = sub.add_parser("verify")
	verify.add_argument("--output", type=Path, required=True)
	verify.add_argument("--report-associated", action="store_true")
	verify.add_argument("--report-copy", type=Path)
	args = parser.parse_args(argv)
	try:
		if args.command == "verify":
			result = _verify_package(args.output, args.report_copy, args.report_associated)
		else:
			if args.cp2_3_manifest_sha256 != CP2_3_MANIFEST_SHA256:
				raise ValueError("CP2.3 manifest pin differs from CP2.4 expectations")
			result = run_analysis(args)
		print(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False))
		return 0
	except (OSError, ValueError, KeyError, TypeError, IndexError, json.JSONDecodeError, RuntimeError) as error:
		print(f"CP2.4 analysis failed: {error}", file=sys.stderr)
		return 1


if __name__ == "__main__":
	raise SystemExit(main())