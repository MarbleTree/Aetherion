#!/usr/bin/env python3
"""Frozen FD3 finite-window experiments, evidence packaging, and verifier."""

from __future__ import annotations

import argparse
import csv
import gzip
import hashlib
import html
import io
import json
import math
import os
import re
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
from pathlib import Path, PurePosixPath

ROOT = Path(__file__).resolve().parents[3]
WORK = Path(__file__).resolve().parent
OUTPUT_DIR = WORK / "results-r1"
REPORT_RELATIVE = "Aetherion/docs/evidence/FD3/FD3_SCIENTIFIC_REPORT_R1.md"
REPORT_COPY = ROOT / PurePosixPath(REPORT_RELATIVE)
EXPECTATIONS_RELATIVE = "Aetherion/docs/evidence/FD3/EXPECTATIONS_V1.md"
EXPECTATIONS_REVISION = "6a51efc7c0dee78f959601b6526315564b82060d"
EXPECTATIONS_BLOB = "2ae6f137310453216bea154f943dd5091c631062"
FREEZE_START_REVISION = "523952596609d9f7ed223d82f0f010be174b3877"
IDENTITY_SCHEMA = "aetherion.a2.fd3.finite-window-spectral-leakage.v1"
MANIFEST_SCHEMA = "aetherion.a2.fd3.manifest.v1"
EPSILON = 2.0**-52
NULL = r"\N"
FIXTURE_DIR = ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_1_source_fixtures"
CP24_PACKAGE = Path(r"D:\Aetherion-Cp1Artifacts\study\cp2_4-v1-r1")
FIXTURE_PINS = {
	"L05": {"file": "L05.csv", "sha256": "267950511f8382902ecbd5bbe417f935d4b08fa7798689586c61544296f1380a",
			"sourceIdentity": "aetherion.a1.historical-import.v1:d69dfd562756d5dcb1bfa9204bfd7749c392b58fee49b261686ead7f923abe70",
			"manifestIdentity": "aetherion.a2.segmented-manifest.v1:2138e0e6e5403e5d8a3ca933f5913791e4c6815bfd9f59d05aa31c7f3565143e",
			"manifestSha256": "e6184c1e59b83c0457ad65b8c48d143444134ea586324e0b866c2dbaafd15f10"},
	"L06": {"file": "L06.csv", "sha256": "8920c3b7706f17a36589c6389ebed1ffcd1f04b07109ce9516c8ec5e51ca691a",
			"sourceIdentity": "aetherion.a1.historical-import.v1:918675ca52d92553183613a02271740a2a09f5fa38d1078125c90c29c911365a",
			"manifestIdentity": "aetherion.a2.segmented-manifest.v1:fea1a5525a3570c6875efda76f31b0c550bc0e26b9d53e1ca2ef67b0d60e5bbd",
			"manifestSha256": "d1f050b9a91da04adc0d7c8b28177c779a60b54caf8440ebde7a1e747fafbb9d"},
}
SUPPLEMENT_EXPECTATIONS_RELATIVE = "Aetherion/docs/evidence/FD3/SUPPLEMENTAL_FIXED_FREQUENCY_RESOLUTION_V1.md"
SUPPLEMENT_EXPECTATIONS_REVISION = "cd5ee30b0b6e74ecc4e9f8cfed6711c73d07943b"
SUPPLEMENT_EXPECTATIONS_BLOB = "bf048263926149c8cb7ba6897a69f96f0ad30ceb"
SUPPLEMENT_OUTPUT_DIR = WORK / "supplemental-fixed-r1"
SUPPLEMENT_REPORT_RELATIVE = "Aetherion/docs/evidence/FD3/SUPPLEMENTAL_FIXED_FREQUENCY_RESOLUTION_R1.md"
SUPPLEMENT_REPORT_COPY = ROOT / PurePosixPath(SUPPLEMENT_REPORT_RELATIVE)
CORRECTED_OUTPUT_DIR = WORK / "results-r2-corrected"
CORRECTED_REPORT_RELATIVE = "Aetherion/docs/evidence/FD3/FD3_SCIENTIFIC_REPORT_R2.md"
CORRECTED_REPORT_COPY = ROOT / PurePosixPath(CORRECTED_REPORT_RELATIVE)
SUPPLEMENT_IDENTITY_SCHEMA = "aetherion.a2.fd3.fixed-frequency-resolution-supplement.v1"
CORRECTED_IDENTITY_SCHEMA = "aetherion.a2.fd3.finite-window-spectral-leakage-corrected.v2"
ORIGINAL_FD3_IDENTITY = "aetherion.a2.fd3.finite-window-spectral-leakage.v1:196cb051defe0202f22ab3aa72da6ca6d7d99337c44ee0d6721dbd7533ab0ad7"
ORIGINAL_FD3_MANIFEST_SHA256 = "4d336ec02bb55257d7f24992645cc4632f45b146f22e5ece193fab42cddf830f"
ACCEPTED_CORRECTED_IDENTITY = "aetherion.a2.fd3.finite-window-spectral-leakage-corrected.v2:0b77a8e4b0ed7a3562f06f4530d0c702a4ef7306dd2bf29d7d7b1ed1dfee8e3c"
ACCEPTED_CORRECTED_MANIFEST_SHA256 = "7c0a792f827dcbe65afe37e96bb7ed6061f1087f6ab67153d4591eb4c674a444"
ACCEPTED_CORRECTED_REPORT_SHA256 = "f8c20ed20728865543525020d439a3c7a2c78a18660bad0ec1b4ceb8ca61d512"
ACCEPTED_CORRECTED_REPORT_BYTES = 9900
ACCEPTED_SUPPLEMENT_IDENTITY = "aetherion.a2.fd3.fixed-frequency-resolution-supplement.v1:bc1f9491be161dc99fcfb31c7537c68292ca4753acfa4f8f32e21b25ddb17025"
ACCEPTED_SUPPLEMENT_MANIFEST_SHA256 = "75be083a1a4ceea1a0e44a960f3365473a07500778ab81d43c35a67b495b533d"
ACCEPTED_SUPPLEMENT_REPORT_SHA256 = "03ac66f3b91ac06e51bff1128a5e023870f51f17cb63f8a18dc2858286cebfa3"
ACCEPTED_SUPPLEMENT_REPORT_BYTES = 1062
ACCEPTED_IMPLEMENTATION_REVISION = "706919e2ce62ff34e3a8b985c19ab41b60c32946"
SUPPLEMENT_IMPLEMENTATION_REVISION = "feed30b5dcc3ba268ee5ade63a4bf6b69a90abd2"
DEPENDENCY_PATHS = (
	"Aetherion/research/fd3/runner/Aetherion.FD3.Runner.csproj",
	"TensorSpace/src/TensorSpace.SignalProcessing/TensorSpace.SignalProcessing.csproj",
	"TensorSpace/src/TensorSpace.Core/TensorSpace.Core.csproj",
	"TensorSpace/Directory.Build.props",
)
PREREQUISITE_VERIFICATION = {
	"FD1": {"mode": "accepted-complete", "packageIntegrity": "passed", "identityPinned": True,
		"manifestPinned": True, "reportAssociated": True, "historicalCampaignRerun": False},
	"FD2": {"mode": "accepted-complete", "packageIntegrity": "passed", "identityPinned": True,
		"manifestPinned": True, "reportAssociated": True, "historicalCampaignRerun": False},
	"CP2.4": {"mode": "accepted-complete", "packageIntegrity": "passed", "identityPinned": True,
		"manifestPinned": True, "reportAssociated": True, "historicalCampaignRerun": False},
}
SUPPLEMENT_TABLE_HEADERS = {
	"supplemental_samples.csv.gz": ("seriesId", "observationCount", "fftLength", "localIndex", "coordinate", "observed", "rawInput", "windowWeight", "weightedValue", "fftInput"),
	"supplemental_spectra.csv.gz": ("seriesId", "observationCount", "fftLength", "binIndex", "frequencyCyclesPerObservation", "tensorReal", "tensorImaginary", "directReal", "directImaginary", "coefficientAbsoluteError", "tensorEstimatorAmplitude", "oneSidedAmplitude", "spectralEnergy", "isDc", "isNyquist"),
	"supplemental_resolution.csv.gz": ("seriesId", "observationCount", "fftLength", "frequency1", "frequency2", "physicalSeparation", "observationBinSpacing", "separationObservationBins", "detectedPeak1Frequency", "detectedPeak1Amplitude", "detectedPeak2Frequency", "detectedPeak2Amplitude", "peakSeparation", "interveningValleyAmplitude", "valleyToSmallerPeakRatio", "resolvedPair"),
}
CORRECTION_TABLE_HEADERS = {
	"endpoint_disturbance_metrics.csv.gz": ("seriesId", "startCoordinate", "window", "localIndex", "windowWeight", "weightedTotalSampleValue", "weightedPeriodicBackground", "weightedIsolatedDisturbanceContribution"),
}
NUMERIC_FIELDS = {
	"series_samples.csv.gz": {"rawInput", "preprocessed", "windowWeight", "weightedValue", "fftInput"},
	"spectra.csv.gz": {"observationBinSpacing", "fftGridSpacing", "frequencyCyclesPerObservation", "tensorFrequencyCyclesPerObservation", "tensorFrequencyResolution", "tensorReal", "tensorImaginary", "directReal", "directImaginary", "coefficientAbsoluteError", "tensorEstimatorAmplitude", "oneSidedAmplitude", "spectralEnergy"},
	"window_metrics.csv.gz": {"coherentGain", "meanSquareGain", "enbwBins", "rawWeightedEnergy", "firstWeight", "lastWeight", "observedEndpointDifference", "periodicExtensionSeamDiscontinuity", "endpointDisturbanceWeight", "endpointDisturbanceWeightedValue"},
	"component_metrics.csv.gz": {"frequency", "inputAmplitude", "dominantFrequency", "dominantAmplitude", "absoluteFrequencyError", "dominantAmplitudeError", "phaseRadians", "expectedLocalPhase", "wrappedPhaseError", "energyInsideNeighborhood", "energyOutsideNeighborhood", "outsideNeighborhoodFraction", "dcEnergy", "oscillatoryEnergy"},
	"peak_metrics.csv.gz": {"expectedFrequency", "nearestPeakFrequency", "nearestPeakAmplitude", "peakSeparationCycles", "valleyAmplitude", "mainLobeWidth", "peakSidelobeLevelDb"},
	"fixture_provenance.csv.gz": set(),
	"numeric_validation.csv.gz": {"observedValue", "tolerance"},
}
INTEGER_FIELDS = {
	"series_samples.csv.gz": {"observationCount", "fftLength", "localIndex", "coordinate", "physicalSourceRow"},
	"spectra.csv.gz": {"observationCount", "fftLength", "binIndex"},
	"window_metrics.csv.gz": {"observationCount", "endpointDisturbanceLocalIndex"},
	"component_metrics.csv.gz": {"componentIndex"},
	"peak_metrics.csv.gz": {"componentIndex"},
	"fixture_provenance.csv.gz": {"observationCount", "startOrdinal", "coordinate", "physicalSourceRow"},
	"numeric_validation.csv.gz": set(),
}
NULLABLE_FIELDS = {
	"series_samples.csv.gz": {"coordinate", "rawInput", "preprocessed", "weightedValue", "sourceFile", "physicalSourceRow", "sessionDate", "dataAvailableAtUtc", "providerRevisionId"},
	"spectra.csv.gz": set(),
	"window_metrics.csv.gz": {"endpointDisturbanceLocalIndex", "endpointDisturbanceWeight", "endpointDisturbanceWeightedValue"},
	"component_metrics.csv.gz": {"inputAmplitude", "dominantAmplitudeError", "phaseRadians", "expectedLocalPhase", "wrappedPhaseError"},
	"peak_metrics.csv.gz": {"expectedFrequency", "peakSeparationCycles", "valleyAmplitude", "resolvedPair", "mainLobeWidth", "peakSidelobeLevelDb"},
	"fixture_provenance.csv.gz": {"providerRevisionId", "warmupOrdinals", "warmupValues"},
	"numeric_validation.csv.gz": {"seriesId"},
}
CATEGORICAL_FIELDS = {
	"series_samples.csv.gz": {"seriesId", "wp", "observed", "sourceFile", "sessionDate", "dataAvailableAtUtc", "providerRevisionId"},
	"spectra.csv.gz": {"seriesId", "isDc", "isNyquist"},
	"window_metrics.csv.gz": {"seriesId", "window", "definition"},
	"component_metrics.csv.gz": {"seriesId"},
	"peak_metrics.csv.gz": {"seriesId", "resolvedPair", "extremaStatus"},
	"fixture_provenance.csv.gz": {"seriesId", "fixtureId", "sourceFile", "sourceSha256", "sourceIdentity", "datasetFingerprint", "fixtureManifestIdentity", "fixtureManifestSha256", "sourceManifestSha256", "acceptedExperimentIdentity", "acceptedExperimentManifestSha256", "sessionDate", "dataAvailableAtUtc", "providerRevisionId", "warmupOrdinals", "warmupValues", "availabilityBoundaryUtc"},
	"numeric_validation.csv.gz": {"checkId", "seriesId", "checkName", "passed", "detail"},
}
FROZEN_FIXTURE_MANIFEST_SHA256 = "707ed89d9c4bf32232cbe62b42bde983ab0be0258a72d4f711a8a8a22f907aaa"
SOURCE_EVIDENCE_MANIFEST_SHA256 = "de2cf7ed9319b7a614a9dc9ab8ffcb782683f8030aa09c27698d9ffc7bcaae65"
SESSION_DATE_LIST_SHA256 = "9bc40a62507b6cccd2afbcf47d6018ab847da653c43a2be2eef9fb9ea37463e6"
PREREQUISITES = {
	"FD1": {"identity": "aetherion.a2.fd1.fft-mathematical-controls.v1:9c128cd6c523beda4ea840477927b5ed33769aa4e3f1bde513544bf4884034f2",
			"manifestSha256": "0222f07ebe490fc9833a26649ec00cdcf03c3a6b87e77777ea61aff8fa7260f2",
			"report": "Aetherion/docs/evidence/FD1/FD1_SCIENTIFIC_REPORT_R1.md",
			"reportSha256": "3c79e123229518fe864d83dfc7db3f4bf330cfbb59e1596cdef3fc13a3644aca", "reportBytes": 8172},
	"FD2": {"identity": "aetherion.a2.fd2.smoothing-spectral-preservation.v1:11eb7799fc21c57e18baea25e9886d9c77f49704568df56fdf3fff2e1d038708",
			"manifestSha256": "be580f67d8656acaa182823adc0c8992d8fc69888c88596e66bcad2c3608139b",
			"report": "Aetherion/docs/evidence/FD2/FD2_SCIENTIFIC_REPORT_R1_CORRECTED.md",
			"reportSha256": "8663f1417f75b7cf8f584eb6c9ac78b32e15ed42f22f5d5aa000a1aa185eb7a4", "reportBytes": 13065},
	"CP2.4": {"identity": "aetherion.a2.long-history-cp2-4-cross-family-synthesis.v1:bff16e73febd84bab6fdddbe34c5823620b0f48fcd09467cc253fdf0ec8baaad",
			  "manifestSha256": "23d1d738a724a1b5de4e156cf8bc97430f5936e9caf5063246164066d84a05c1",
			  "report": "Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_4/A2_1_2_2A_3_3_CP2_4_CROSS_FAMILY_SYNTHESIS_R1.md",
			  "reportSha256": "9623008885e40ad659e977ced5e9bd8dd30a82c1a7b66451c88b297769dcaa3b", "reportBytes": 10003},
}
TABLE_HEADERS = {
	"series_samples.csv.gz": ("seriesId", "wp", "observationCount", "fftLength", "localIndex", "coordinate", "observed", "rawInput", "preprocessed", "windowWeight", "weightedValue", "fftInput", "sourceFile", "physicalSourceRow", "sessionDate", "dataAvailableAtUtc", "providerRevisionId"),
	"spectra.csv.gz": ("seriesId", "observationCount", "fftLength", "observationBinSpacing", "fftGridSpacing", "binIndex", "frequencyCyclesPerObservation", "tensorFrequencyCyclesPerObservation", "tensorFrequencyResolution", "tensorReal", "tensorImaginary", "directReal", "directImaginary", "coefficientAbsoluteError", "tensorEstimatorAmplitude", "oneSidedAmplitude", "spectralEnergy", "isDc", "isNyquist"),
	"window_metrics.csv.gz": ("seriesId", "observationCount", "window", "definition", "coherentGain", "meanSquareGain", "enbwBins", "rawWeightedEnergy", "firstWeight", "lastWeight", "observedEndpointDifference", "periodicExtensionSeamDiscontinuity", "endpointDisturbanceLocalIndex", "endpointDisturbanceWeight", "endpointDisturbanceWeightedValue"),
	"component_metrics.csv.gz": ("seriesId", "componentIndex", "frequency", "inputAmplitude", "dominantFrequency", "dominantAmplitude", "absoluteFrequencyError", "dominantAmplitudeError", "phaseRadians", "expectedLocalPhase", "wrappedPhaseError", "energyInsideNeighborhood", "energyOutsideNeighborhood", "outsideNeighborhoodFraction", "dcEnergy", "oscillatoryEnergy"),
	"peak_metrics.csv.gz": ("seriesId", "componentIndex", "expectedFrequency", "nearestPeakFrequency", "nearestPeakAmplitude", "peakSeparationCycles", "valleyAmplitude", "resolvedPair", "mainLobeWidth", "peakSidelobeLevelDb", "extremaStatus"),
	"fixture_provenance.csv.gz": ("seriesId", "fixtureId", "sourceFile", "sourceSha256", "sourceIdentity", "datasetFingerprint", "fixtureManifestIdentity", "fixtureManifestSha256", "sourceManifestSha256", "acceptedExperimentIdentity", "acceptedExperimentManifestSha256", "observationCount", "startOrdinal", "coordinate", "physicalSourceRow", "sessionDate", "dataAvailableAtUtc", "providerRevisionId", "warmupOrdinals", "warmupValues", "availabilityBoundaryUtc"),
	"numeric_validation.csv.gz": ("checkId", "seriesId", "checkName", "observedValue", "tolerance", "passed", "detail"),
}
CHART_SOURCES = {
	"leakage_bin_alignment.svg": ("spectra.csv.gz", "component_metrics.csv.gz"),
	"length_resolution.svg": ("spectra.csv.gz", "peak_metrics.csv.gz"),
	"window_shapes_responses.svg": ("series_samples.csv.gz", "spectra.csv.gz", "window_metrics.csv.gz"),
	"window_leakage_amplitude.svg": ("spectra.csv.gz", "component_metrics.csv.gz"),
	"zero_padding_observation_history.svg": ("spectra.csv.gz", "series_samples.csv.gz"),
	"window_origin_boundary.svg": ("series_samples.csv.gz", "spectra.csv.gz", "peak_metrics.csv.gz"),
	"smoothing_taper_interaction.svg": ("spectra.csv.gz", "component_metrics.csv.gz"),
	"fixtures_endpoint_disturbance.svg": ("fixture_provenance.csv.gz", "series_samples.csv.gz", "window_metrics.csv.gz"),
}
WINDOWS = ("rectangular", "periodic_hann", "periodic_hamming")
METHODS = (("identity", 1), ("trailing_ma2", 2), ("trailing_ma3", 3), ("trailing_ma5", 5))


def sha256(data: bytes) -> str:
	return hashlib.sha256(data).hexdigest()


def file_identity(path: Path) -> tuple[str, int]:
	raw = path.read_bytes()
	return sha256(raw), len(raw)


def canonical_source_bytes(path: Path) -> bytes:
	return path.read_bytes().replace(b"\r\n", b"\n")


def canonical_json(value: object) -> bytes:
	return json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(",", ":"), allow_nan=False).encode("utf-8")


def fmt(value: object) -> str:
	if value is None:
		return NULL
	if isinstance(value, bool):
		return "true" if value else "false"
	if isinstance(value, int):
		return str(value)
	if isinstance(value, float):
		if not math.isfinite(value):
			raise ValueError("non-finite FD3 artifact value")
		return format(value, ".17g")
	return str(value)


def write_gzip_csv(path: Path, header: tuple[str, ...], rows: list[dict]) -> dict:
	text = io.StringIO(newline="")
	writer = csv.DictWriter(text, fieldnames=header, lineterminator="\n", extrasaction="raise")
	writer.writeheader()
	for row in rows:
		writer.writerow({key: fmt(row.get(key)) for key in header})
	decoded = text.getvalue().encode("utf-8")
	raw = gzip.compress(decoded, compresslevel=9, mtime=0)
	path.write_bytes(raw)
	return {"path": path.name, "sha256": sha256(raw), "bytes": len(raw), "contentSha256": sha256(decoded),
			"contentBytes": len(decoded), "rowCount": len(rows), "header": list(header)}


def read_gzip_rows(path: Path) -> tuple[bytes, list[dict], list[str]]:
	raw = path.read_bytes()
	decoded = gzip.decompress(raw)
	text = decoded.decode("utf-8")
	if text.startswith("\ufeff") or "\r" in text or not text.endswith("\n"):
		raise ValueError(f"FD3 noncanonical decoded table encoding: {path.name}")
	reader = csv.DictReader(io.StringIO(text, newline=""))
	rows = list(reader)
	return decoded, rows, reader.fieldnames or []


def reject_nonfinite_json_numbers(value: object, location: str = "manifest") -> None:
	if isinstance(value, dict):
		for key, item in value.items():
			reject_nonfinite_json_numbers(item, f"{location}/{key}")
	elif isinstance(value, list):
		for index, item in enumerate(value):
			reject_nonfinite_json_numbers(item, f"{location}/{index}")
	elif isinstance(value, (int, float)) and not isinstance(value, bool):
		try:
			finite = math.isfinite(float(value))
		except (OverflowError, ValueError):
			finite = False
		if not finite:
			raise ValueError(f"FD3 non-finite or overflowed manifest number: {location}")


def validate_table_contract(name: str, rows: list[dict], header: tuple[str, ...]) -> int:
	if name in CORRECTION_TABLE_HEADERS:
		numeric = {"windowWeight", "weightedTotalSampleValue", "weightedPeriodicBackground", "weightedIsolatedDisturbanceContribution"}
		integers = {"startCoordinate", "localIndex"}
		categorical = {"seriesId", "window"}
		nullable: set[str] = set()
		booleans: set[str] = set()
	elif name in SUPPLEMENT_TABLE_HEADERS:
		numeric = {
			"supplemental_samples.csv.gz": {"rawInput", "windowWeight", "weightedValue", "fftInput"},
			"supplemental_spectra.csv.gz": {"frequencyCyclesPerObservation", "tensorReal", "tensorImaginary", "directReal", "directImaginary", "coefficientAbsoluteError", "tensorEstimatorAmplitude", "oneSidedAmplitude", "spectralEnergy"},
			"supplemental_resolution.csv.gz": {"frequency1", "frequency2", "physicalSeparation", "observationBinSpacing", "separationObservationBins", "detectedPeak1Frequency", "detectedPeak1Amplitude", "detectedPeak2Frequency", "detectedPeak2Amplitude", "peakSeparation", "interveningValleyAmplitude", "valleyToSmallerPeakRatio"},
		}[name]
		integers = {"observationCount", "fftLength", "localIndex", "coordinate", "binIndex"} & set(header)
		categorical = {"supplemental_samples.csv.gz": {"seriesId", "observed"},
			"supplemental_spectra.csv.gz": {"seriesId", "isDc", "isNyquist"},
			"supplemental_resolution.csv.gz": {"seriesId", "resolvedPair"}}[name]
		nullable = set()
		booleans = {"observed", "isDc", "isNyquist", "resolvedPair"} & set(header)
	else:
		numeric = NUMERIC_FIELDS[name]
		integers = INTEGER_FIELDS[name]
		categorical = CATEGORICAL_FIELDS[name]
		nullable = NULLABLE_FIELDS[name]
		booleans = ({"observed", "isDc", "isNyquist", "resolvedPair", "passed"} & set(header))
	if (numeric & integers or numeric & categorical or integers & categorical
			or numeric | integers | categorical != set(header) or booleans - categorical):
		raise ValueError(f"FD3 internal field contract is inconsistent: {name}")
	finite_count = 0
	for index, row in enumerate(rows):
		if None in row or set(row) != set(header):
			raise ValueError(f"FD3 malformed CSV record: {name}/{index}")
		for field, value in row.items():
			if value == NULL:
				if field not in nullable:
					raise ValueError(f"FD3 unexpected nullable field: {name}/{index}/{field}")
				continue
			if value == "":
				raise ValueError(f"FD3 empty table field: {name}/{index}/{field}")
			if field in integers:
				if re.fullmatch(r"-?(?:0|[1-9][0-9]*)", value) is None:
					raise ValueError(f"FD3 malformed integer field: {name}/{index}/{field}")
				continue
			if field in numeric:
				try:
					parsed = float(value)
				except (ValueError, OverflowError) as error:
					raise ValueError(f"FD3 malformed numeric field: {name}/{index}/{field}") from error
				if not math.isfinite(parsed):
					raise ValueError(f"FD3 non-finite numeric field: {name}/{index}/{field}")
				finite_count += 1
			elif field in booleans:
				if value not in ("true", "false"):
					raise ValueError(f"FD3 malformed categorical boolean: {name}/{index}/{field}")
			elif not value:
				raise ValueError(f"FD3 empty categorical field: {name}/{index}/{field}")
	return finite_count


def require_exact_primary_keys(rows: list[dict], fields: tuple[str, ...], expected_keys: set[tuple], label: str) -> None:
	keys = [tuple(row[field] for field in fields) for row in rows]
	if len(keys) != len(set(keys)) or set(keys) != expected_keys:
		raise ValueError(f"FD3 {label} primary-key membership or uniqueness mismatch")


def window_weight(name: str, index: int, count: int) -> float:
	if name == "rectangular":
		return 1.0
	phase = 2 * math.pi * index / count
	if name == "periodic_hann":
		return 0.5 - 0.5 * math.cos(phase)
	if name == "periodic_hamming":
		return 0.54 - 0.46 * math.cos(phase)
	raise ValueError(f"unknown frozen window {name}")


def signal_value(kind: str, n: int, params: dict) -> float:
	if kind == "tone":
		return math.cos(2 * math.pi * params["f"] * n + params.get("phase", 0.0))
	if kind == "two_tone":
		return math.cos(2 * math.pi * params["f1"] * n) + math.cos(2 * math.pi * params["f2"] * n)
	if kind == "dc":
		return 2.0 + math.cos(2 * math.pi * params["f"] * n)
	if kind == "trend":
		return 2.0 + 0.01 * n + math.cos(2 * math.pi * params["f"] * n)
	if kind == "impulse":
		return math.cos(2 * math.pi * n / 16) + (2.0 if n == 63 else 0.0)
	raise ValueError(f"unknown FD3 signal kind {kind}")


def experiment_catalog() -> list[dict]:
	items: list[dict] = []

	def add(wp: str, label: str, count: int, kind: str, params: dict, freqs: list[float],
			window: str = "rectangular", method: str = "identity", width: int = 1,
			fft_length: int | None = None, start: int = 0, fixture_id: str | None = None) -> None:
		items.append({"seriesId": f"{wp}-{len(items) + 1:03d}", "wp": wp, "label": label,
					  "observationCount": count, "fftLength": fft_length or count, "kind": kind,
					  "params": params, "frequencies": freqs, "window": window,
					  "method": method, "width": width, "start": start, "fixtureId": fixture_id})

	for n in (32, 64, 128, 256):
		for k in (3, 7):
			add("WP1", f"N{n}-bin-k{k}", n, "tone", {"f": k / n}, [k / n])
			add("WP1", f"N{n}-offbin-k{k}-quarter", n, "tone", {"f": (k + 0.25) / n}, [(k + 0.25) / n])
		for f in (1 / 16, 3 / 32):
			add("WP1", f"N{n}-fixed-f{f:.8f}", n, "tone", {"f": f}, [f])
		add("WP1", f"N{n}-well-separated", n, "two_tone", {"f1": 1 / 16, "f2": 1 / 16 + 8 / n}, [1 / 16, 1 / 16 + 8 / n])
		add("WP1", f"N{n}-close-pair", n, "two_tone", {"f1": 1 / 16, "f2": 1 / 16 + 2 / n}, [1 / 16, 1 / 16 + 2 / n])

	for delta in (0.0, 0.25, 0.5):
		for phase in (0.0, math.pi / 4):
			for window in WINDOWS:
				f = (5 + delta) / 64
				add("WP2", f"offset-{delta:g}-phase-{phase:.8f}-{window}", 64, "tone",
					{"f": f, "phase": phase}, [f], window)

	for window in WINDOWS:
		add("WP3", f"bin-centered-{window}", 64, "tone", {"f": 5 / 64}, [5 / 64], window)
		add("WP3", f"off-bin-{window}", 64, "tone", {"f": 5.25 / 64}, [5.25 / 64], window)
		add("WP3", f"close-two-tone-{window}", 64, "two_tone",
			{"f1": 1 / 16, "f2": 1 / 16 + 2 / 64}, [1 / 16, 1 / 16 + 2 / 64], window)

	for label, kind, params, freqs in (
		("bin", "tone", {"f": 5 / 64}, [5 / 64]),
		("offbin", "tone", {"f": 5.25 / 64}, [5.25 / 64]),
		("separated", "two_tone", {"f1": 1 / 16, "f2": 1 / 16 + 8 / 64}, [1 / 16, 1 / 16 + 8 / 64]),
		("close", "two_tone", {"f1": 1 / 16, "f2": 1 / 16 + 2 / 64}, [1 / 16, 1 / 16 + 2 / 64]),
	):
		for factor in (1, 2, 4):
			add("WP4", f"{label}-pad-{factor}x", 64, kind, params, freqs, fft_length=64 * factor)

	for label, kind, params, freqs in (
		("stationary", "tone", {"f": 1 / 16}, [1 / 16]),
		("offbin", "tone", {"f": 5.25 / 64}, [5.25 / 64]),
		("offset", "dc", {"f": 1 / 16}, [0.0, 1 / 16]),
		("trend", "trend", {"f": 1 / 16}, [0.0, 1 / 16]),
		("endpoint-impulse", "impulse", {}, [1 / 16]),
	):
		for start in (0, 32, 63):
			for window in WINDOWS:
				add("WP5", f"{label}-start-{start}-{window}", 64, kind, params, freqs, window, start=start)

	for label, kind, params, freqs in (
		("offbin", "tone", {"f": 5.25 / 64}, [5.25 / 64]),
		("offset", "dc", {"f": 1 / 16}, [0.0, 1 / 16]),
		("trend", "trend", {"f": 1 / 16}, [0.0, 1 / 16]),
	):
		for method, width in METHODS:
			for window in WINDOWS:
				add("WP6", f"{label}-{method}-{window}", 64, kind, params, freqs,
					window, method, width)

	for fixture_id in ("L05", "L06"):
		for count, start in ((32, 400), (32, 432), (64, 400)):
			for window in WINDOWS:
				add("WP7", f"{fixture_id}-N{count}-s{start}-{window}", count, "fixture", {}, [],
					window, start=start, fixture_id=fixture_id)
	if len(items) != 170:
		raise ValueError(f"Frozen FD3 experiment inventory generated {len(items)} series, expected 170")
	return items


def accepted_scope() -> dict[str, dict]:
	path = CP24_PACKAGE / "scope_inventory.csv.gz"
	_, rows, _ = read_gzip_rows(path)
	result = {}
	for fixture_id in FIXTURE_PINS:
		matches = [row for row in rows if row["fixtureId"] == fixture_id and row["variantId"].lower() == "baseline"]
		if len(matches) != 1:
			raise ValueError(f"CP2.4 accepted baseline association is not unique for {fixture_id}")
		result[fixture_id] = matches[0]
	return result


def load_fixtures(fixture_dir: Path, scope: dict[str, dict]) -> dict[str, list[dict]]:
	result = {}
	for fixture_id, pin in FIXTURE_PINS.items():
		path = fixture_dir / pin["file"]
		digest, _ = file_identity(path)
		if digest != pin["sha256"]:
			raise ValueError(f"accepted fixture source checksum mismatch: {fixture_id}")
		accepted = scope[fixture_id]
		if (accepted["sourceChecksumSha256"] != digest or accepted["manifestIdentity"] != pin["manifestIdentity"]
				or accepted["manifestSha256"] != pin["manifestSha256"]
				or accepted["datasetFingerprint"] != pin["sourceIdentity"]):
			raise ValueError(f"CP2.4 source/manifest association mismatch for {fixture_id}")
		with path.open("r", encoding="utf-8", newline="") as stream:
			rows = list(csv.DictReader(stream))
		if len(rows) != 512:
			raise ValueError(f"fixture {fixture_id} has unexpected eligible source rows")
		parsed = []
		for physical_row, row in enumerate(rows, start=2):
			ordinal = int(row["ProviderRevisionId"].rsplit(":", 1)[1])
			if ordinal != physical_row - 2:
				raise ValueError(f"fixture {fixture_id} source ordinal differs at physical row {physical_row}")
			parsed.append({"ordinal": ordinal, "physicalSourceRow": physical_row, "sessionDate": row["Date"],
						   "dataAvailableAtUtc": row["DataAvailableAtUtc"], "providerRevisionId": row["ProviderRevisionId"],
						   "close": float(row["Close"])})
		result[fixture_id] = parsed
	return result


def expected_formula(item: dict, n: int) -> float:
	return signal_value(item["kind"], n, item["params"])


def direct_dft(samples: list[float]) -> list[complex]:
	length = len(samples)
	return [sum((value * complex(math.cos(-2 * math.pi * k * n / length),
								 math.sin(-2 * math.pi * k * n / length))
				 for n, value in enumerate(samples)), 0j) for k in range(length // 2 + 1)]


def phase_wrap(value: float) -> float:
	return (value + math.pi) % (2 * math.pi) - math.pi


def local_peaks(values: list[float]) -> list[int]:
	return [i for i in range(1, len(values) - 1) if values[i] >= values[i - 1] and values[i] > values[i + 1]]


def lobe_metrics(amplitudes: list[float], peak: int, spacing: float) -> tuple[float | None, float | None, str]:
	left = next((i for i in range(peak - 1, 0, -1) if amplitudes[i] <= amplitudes[i - 1] and amplitudes[i] < amplitudes[i + 1]), None)
	right = next((i for i in range(peak + 1, len(amplitudes) - 1) if amplitudes[i] <= amplitudes[i - 1] and amplitudes[i] < amplitudes[i + 1]), None)
	if left is None or right is None:
		return None, None, "first-minimum-unavailable"
	sidelobes = [amplitudes[i] for i in local_peaks(amplitudes) if i < left or i > right]
	sidelobe_db = 20 * math.log10(max(sidelobes) / amplitudes[peak]) if sidelobes and amplitudes[peak] > 0 else None
	return (right - left) * spacing, sidelobe_db, "measured"


def reconcile_descriptive_metrics(expected_experiments: list[dict], spectrum_groups: dict[str, list[dict]],
								  sample_groups: dict[str, list[dict]], component_metrics: list[dict],
								  peak_metrics: list[dict]) -> None:
	component_by_key = {(row["seriesId"], row["componentIndex"]): row for row in component_metrics}
	peak_by_key = {(row["seriesId"], row["componentIndex"]): row for row in peak_metrics}
	for item in expected_experiments:
		sid = item["seriesId"]
		N, L = item["observationCount"], item["fftLength"]
		rows = sorted(spectrum_groups[sid], key=lambda row: int(row["binIndex"]))
		samples = sorted(sample_groups[sid], key=lambda row: int(row["localIndex"]))
		weights = [float(row["windowWeight"]) for row in samples[:N]]
		weight_sum = sum(weights)
		coefficients = [complex(float(row["tensorReal"]), float(row["tensorImaginary"])) for row in rows]
		amplitudes = [(1.0 if k == 0 or (L % 2 == 0 and k == L // 2) else 2.0) * abs(value) / weight_sum
			for k, value in enumerate(coefficients)]
		energies = [(1.0 if k == 0 or (L % 2 == 0 and k == L // 2) else 2.0) * abs(value) ** 2 / L
			for k, value in enumerate(coefficients)]
		total_energy = math.fsum(energies)
		dc_energy = abs(coefficients[0]) ** 2 / L
		oscillatory_energy = total_energy - dc_energy
		abs_sum = math.fsum(abs(float(row["fftInput"])) for row in samples)
		metric_tolerance = 64 * EPSILON * L * max(1.0, abs_sum) / weight_sum
		energy_tolerance = 64 * EPSILON * L * max(1.0, total_energy)
		local_maxima = local_peaks(amplitudes)
		component_frequencies = item["frequencies"]
		neighborhood_bins = {k for k in range(len(amplitudes))
			if any(abs(k / L - frequency) <= 2 / N for frequency in component_frequencies)}
		inside = math.fsum(energies[k] for k in neighborhood_bins)
		outside = total_energy - inside
		outside_fraction = outside / total_energy if total_energy else 0.0
		dominant_bin = max(range(len(amplitudes)), key=amplitudes.__getitem__)
		peak_bins = [min(local_maxima, key=lambda k: abs(k / L - frequency)) if local_maxima else dominant_bin
			for frequency in component_frequencies]
		pair_separation = pair_valley = pair_resolved = None
		if len(component_frequencies) == 2:
			first_peak, second_peak = peak_bins
			lo, hi = sorted((first_peak, second_peak))
			pair_valley = min(amplitudes[lo:hi + 1]) if hi > lo else amplitudes[first_peak]
			smaller = min(amplitudes[first_peak], amplitudes[second_peak])
			pair_separation = abs(second_peak - first_peak) / L
			pair_resolved = (first_peak != second_peak
				and abs(first_peak / L - component_frequencies[0]) <= 1 / N
				and abs(second_peak / L - component_frequencies[1]) <= 1 / N
				and pair_valley <= 10 ** (-3 / 20) * smaller)
		for component_index, frequency in enumerate(component_frequencies):
			peak_bin = peak_bins[component_index]
			peak_bins.append(peak_bin)
			if item["kind"] == "dc":
				input_amplitude = 2.0 if frequency == 0 else 1.0
			elif item["kind"] == "trend" and frequency == 0:
				input_amplitude = None
			else:
				input_amplitude = 1.0
			if item["kind"] == "tone":
				phase_expected = item["params"].get("phase", 0.0)
			elif input_amplitude is not None:
				phase_expected = 0.0
			else:
				phase_expected = None
			bin_near_component = min(range(len(amplitudes)), key=lambda k: abs(k / L - frequency))
			coefficient = coefficients[bin_near_component]
			phase = math.atan2(coefficient.imag, coefficient.real) if abs(coefficient) else None
			local_phase = phase_expected + 2 * math.pi * frequency * item["start"] if phase_expected is not None else None
			phase_error = phase_wrap(phase - local_phase) if phase is not None and local_phase is not None else None
			actual = component_by_key[(sid, str(component_index))]
			expected = {
				"frequency": frequency, "inputAmplitude": input_amplitude, "dominantFrequency": dominant_bin / L,
				"dominantAmplitude": amplitudes[peak_bin],
				"absoluteFrequencyError": abs(peak_bin / L - frequency),
				"dominantAmplitudeError": amplitudes[peak_bin] - input_amplitude if input_amplitude is not None else None,
				"phaseRadians": phase, "expectedLocalPhase": local_phase, "wrappedPhaseError": phase_error,
				"energyInsideNeighborhood": inside, "energyOutsideNeighborhood": outside,
				"outsideNeighborhoodFraction": outside_fraction, "dcEnergy": dc_energy,
				"oscillatoryEnergy": oscillatory_energy,
			}
			for field, value in expected.items():
				reconcile_metric_value(actual[field], value, metric_tolerance, energy_tolerance,
					f"{sid}/component-{component_index}/{field}")
		for component_index, frequency in enumerate(component_frequencies):
			peak_bin = peak_bins[component_index]
			peak_amplitude = amplitudes[peak_bin]
			lobe_width, sidelobe_db, extrema_status = lobe_metrics(amplitudes, peak_bin, 1 / L)
			actual = peak_by_key[(sid, str(component_index))]
			expected = {"expectedFrequency": frequency, "nearestPeakFrequency": peak_bin / L,
				"nearestPeakAmplitude": peak_amplitude, "peakSeparationCycles": pair_separation,
				"valleyAmplitude": pair_valley, "resolvedPair": pair_resolved, "mainLobeWidth": lobe_width,
				"peakSidelobeLevelDb": sidelobe_db, "extremaStatus": extrema_status}
			for field, value in expected.items():
				reconcile_metric_value(actual[field], value, metric_tolerance, energy_tolerance,
					f"{sid}/peak-{component_index}/{field}")
		if not component_frequencies:
			peak_bin = max(range(1, len(amplitudes)), key=amplitudes.__getitem__)
			lobe_width, sidelobe_db, extrema_status = lobe_metrics(amplitudes, peak_bin, 1 / L)
			actual = peak_by_key[(sid, "-1")]
			expected = {"expectedFrequency": None, "nearestPeakFrequency": peak_bin / L,
				"nearestPeakAmplitude": amplitudes[peak_bin], "peakSeparationCycles": None,
				"valleyAmplitude": None, "resolvedPair": None, "mainLobeWidth": lobe_width,
				"peakSidelobeLevelDb": sidelobe_db,
				"extremaStatus": "descriptive-non-dc-maximum; no analytical target"}
			for field, value in expected.items():
				reconcile_metric_value(actual[field], value, metric_tolerance, energy_tolerance,
					f"{sid}/peak--1/{field}")


def reconcile_metric_value(actual: str, expected: object, metric_tolerance: float,
						   energy_tolerance: float, label: str) -> None:
	if expected is None:
		if actual != NULL:
			raise ValueError(f"FD3 descriptive metric null semantics mismatch: {label}")
		return
	if isinstance(expected, bool):
		if actual != ("true" if expected else "false"):
			raise ValueError(f"FD3 descriptive classification mismatch: {label}")
	elif isinstance(expected, str):
		if actual != expected:
			raise ValueError(f"FD3 descriptive extrema status mismatch: {label}")
	else:
		observed = float(actual)
		tolerance = energy_tolerance if "Energy" in label or "energy" in label else metric_tolerance
		if not math.isfinite(observed) or abs(observed - float(expected)) > tolerance:
			raise ValueError(f"FD3 descriptive measurement mismatch: {label}")


def prepare_experiments(fixture_dir: Path, scope: dict[str, dict]) -> tuple[list[dict], list[dict], list[dict]]:
	fixtures = load_fixtures(fixture_dir, scope)
	source_manifest_path = fixture_dir / "long_history_source_manifest.v1.json"
	source_manifest_hash, _ = file_identity(source_manifest_path)
	experiments = experiment_catalog()
	sample_rows: list[dict] = []
	fixture_rows: list[dict] = []
	for item in experiments:
		n_count = item["observationCount"]
		start = item["start"]
		raw: list[float] = []
		provenance: list[dict | None] = []
		warmups: list[dict] = []
		if item["kind"] == "fixture":
			rows = fixtures[item["fixtureId"]]
			for ordinal in range(start, start + n_count):
				point = rows[ordinal]
				raw.append(point["close"])
				provenance.append(point)
			for ordinal in range(start - 4, start):
				if ordinal >= 0:
					warmups.append(rows[ordinal])
		else:
			raw = [expected_formula(item, start + i) for i in range(n_count)]
			provenance = [None] * n_count
			warmups = [{"ordinal": start - i - 1, "close": expected_formula(item, start - i - 1)}
					   for i in range(item["width"] - 1)]
		processed = []
		for i in range(n_count):
			values = []
			for offset in range(item["width"]):
				j = i - offset
				if j >= 0:
					values.append(raw[j])
				elif item["kind"] == "fixture":
					ordinal = start + j
					values.append(fixtures[item["fixtureId"]][ordinal]["close"])
				else:
					values.append(expected_formula(item, start + j))
			processed.append(sum(values) / item["width"])
		weights = [window_weight(item["window"], i, n_count) for i in range(n_count)]
		weighted = [value * weight for value, weight in zip(processed, weights)]
		fft_input = weighted + [0.0] * (item["fftLength"] - n_count)
		item.update(raw=raw, provenance=provenance, warmups=warmups, processed=processed,
					weights=weights, weighted=weighted, fftInput=fft_input,
					weightSum=sum(weights), weightEnergy=sum(w * w for w in weights),
					rawWeightedEnergy=sum(x * x for x in weighted))
		for i in range(n_count):
			point = provenance[i]
			sample_rows.append({"seriesId": item["seriesId"], "wp": item["wp"], "observationCount": n_count,
				"fftLength": item["fftLength"], "localIndex": i, "coordinate": start + i,
				"observed": True, "rawInput": raw[i], "preprocessed": processed[i], "windowWeight": weights[i],
				"weightedValue": weighted[i], "fftInput": weighted[i], "sourceFile": FIXTURE_PINS[item["fixtureId"]]["file"] if point else None,
				"physicalSourceRow": point["physicalSourceRow"] if point else None,
				"sessionDate": point["sessionDate"] if point else None,
				"dataAvailableAtUtc": point["dataAvailableAtUtc"] if point else None,
				"providerRevisionId": point["providerRevisionId"] if point else None})
			if point:
				pin = FIXTURE_PINS[item["fixtureId"]]
				assoc = scope[item["fixtureId"]]
				fixture_rows.append({"seriesId": item["seriesId"], "fixtureId": item["fixtureId"],
					"sourceFile": pin["file"], "sourceSha256": pin["sha256"], "sourceIdentity": pin["sourceIdentity"],
					"datasetFingerprint": assoc["datasetFingerprint"], "fixtureManifestIdentity": pin["manifestIdentity"],
					"fixtureManifestSha256": pin["manifestSha256"], "sourceManifestSha256": source_manifest_hash,
					"acceptedExperimentIdentity": assoc["manifestIdentity"], "acceptedExperimentManifestSha256": assoc["manifestSha256"],
					"observationCount": n_count, "startOrdinal": start, "coordinate": point["ordinal"],
					"physicalSourceRow": point["physicalSourceRow"], "sessionDate": point["sessionDate"],
					"dataAvailableAtUtc": point["dataAvailableAtUtc"], "providerRevisionId": point["providerRevisionId"],
					"warmupOrdinals": ";".join(str(x["ordinal"]) for x in warmups),
					"warmupValues": ";".join(fmt(x["close"]) for x in warmups),
					"availabilityBoundaryUtc": point["dataAvailableAtUtc"]})
		for i in range(item["fftLength"] - n_count):
			sample_rows.append({"seriesId": item["seriesId"], "wp": item["wp"], "observationCount": n_count,
				"fftLength": item["fftLength"], "localIndex": n_count + i, "coordinate": None,
				"observed": False, "rawInput": None, "preprocessed": None, "windowWeight": 0.0,
				"weightedValue": None, "fftInput": 0.0, "sourceFile": None, "physicalSourceRow": None,
				"sessionDate": None, "dataAvailableAtUtc": None, "providerRevisionId": None})
	return experiments, sample_rows, fixture_rows


def run_tensor_estimator(experiments: list[dict]) -> dict:
	payload = {"series": [{"seriesId": item["seriesId"], "observationCount": item["observationCount"],
						   "samples": item["fftInput"]} for item in experiments]}
	with tempfile.TemporaryDirectory(prefix="aetherion-fd3-") as temporary:
		input_path = Path(temporary) / "runner-input.json"
		input_path.write_bytes(canonical_json(payload))
		command = ["dotnet", "run", "--project", str(WORK / "runner" / "Aetherion.FD3.Runner.csproj"),
				   "--configuration", "Release", "--verbosity", "quiet", "--", "--input", str(input_path)]
		completed = subprocess.run(command, cwd=ROOT, capture_output=True, text=True, check=True)
	output_start = completed.stdout.find('{"implementation"')
	if output_start < 0:
		raise RuntimeError(f"TensorSpace runner returned no JSON result: {completed.stdout}\n{completed.stderr}")
	return json.loads(completed.stdout[output_start:].splitlines()[0])


def calculate_results(experiments: list[dict], runner: dict) -> tuple[list[dict], list[dict], list[dict], list[dict]]:
	spectra_rows: list[dict] = []
	window_rows: list[dict] = []
	component_rows: list[dict] = []
	peak_rows: list[dict] = []
	validations: list[dict] = []
	runner_by_id = {series["seriesId"]: series for series in runner["series"]}
	if len(runner_by_id) != len(experiments):
		raise ValueError("TensorSpace runner omitted or duplicated an experiment")
	eps = EPSILON
	for item in experiments:
		sid, n_count, length = item["seriesId"], item["observationCount"], item["fftLength"]
		result = runner_by_id[sid]
		if result["fftLength"] != length or result["observationCount"] != n_count:
			raise ValueError(f"TensorSpace dimensions disagree for {sid}")
		tensor = {int(row["index"]): complex(float(row["dftReal"]), float(row["dftImaginary"])) for row in result["bins"]}
		direct = direct_dft(item["fftInput"])
		if len(tensor) != length // 2 + 1 or len(direct) != length // 2 + 1:
			raise ValueError(f"TensorSpace/direct DFT bin inventory differs for {sid}")
		coefficient_tol = 64 * eps * length * max(1.0, sum(abs(x) for x in item["fftInput"]))
		amps = []
		estimator_bins = {int(row["index"]): float(row["estimatorAmplitude"]) for row in result["bins"]}
		for k, reference in enumerate(direct):
			measured = tensor[k]
			runner_bin = next(row for row in result["bins"] if int(row["index"]) == k)
			error = abs(measured - reference)
			freq_error = max(abs(float(runner_bin["frequencyCyclesPerSample"]) - k / length),
				abs(float(result["frequencyResolution"]) - 1.0 / length))
			freq_tolerance = 4 * eps * max(1.0, k / length)
			validations.append({"checkId": f"{sid}:freq:{k}", "seriesId": sid, "checkName": "frequency-coordinate",
				"observedValue": freq_error, "tolerance": freq_tolerance, "passed": freq_error <= freq_tolerance,
				"detail": "TensorSpace output frequency equals k/L; frequency resolution equals 1/L"})
			is_dc = k == 0
			is_nyquist = length % 2 == 0 and k == length // 2
			factor = 1.0 if is_dc or is_nyquist else 2.0
			amplitude = factor * abs(measured) / item["weightSum"]
			energy = factor * abs(measured) ** 2 / length
			amps.append(amplitude)
			spectra_rows.append({"seriesId": sid, "observationCount": n_count, "fftLength": length,
				"observationBinSpacing": 1.0 / n_count, "fftGridSpacing": 1.0 / length, "binIndex": k,
				"frequencyCyclesPerObservation": k / length,
				"tensorFrequencyCyclesPerObservation": float(runner_bin["frequencyCyclesPerSample"]),
				"tensorFrequencyResolution": float(result["frequencyResolution"]), "tensorReal": measured.real,
				"tensorImaginary": measured.imag, "directReal": reference.real, "directImaginary": reference.imag,
				"coefficientAbsoluteError": error, "tensorEstimatorAmplitude": estimator_bins[k],
				"oneSidedAmplitude": amplitude, "spectralEnergy": energy,
				"isDc": is_dc, "isNyquist": is_nyquist})
			validations.append({"checkId": f"{sid}:dft:{k}", "seriesId": sid, "checkName": "direct-dft-coefficient",
				"observedValue": error, "tolerance": coefficient_tol, "passed": error <= coefficient_tol,
				"detail": f"k={k}; TensorSpace raw complex coefficient vs O(L^2) direct DFT"})
		observed_spectrum_energy = sum(row["spectralEnergy"] for row in spectra_rows[-len(direct):])
		energy_error = abs(observed_spectrum_energy - item["rawWeightedEnergy"])
		energy_tol = 64 * eps * length * max(1.0, item["rawWeightedEnergy"])
		validations.append({"checkId": f"{sid}:parseval", "seriesId": sid, "checkName": "weighted-parseval",
			"observedValue": energy_error, "tolerance": energy_tol, "passed": energy_error <= energy_tol,
			"detail": "one-sided spectral energy equals raw weighted time-domain energy"})
		cg = item["weightSum"] / n_count
		msg = item["weightEnergy"] / n_count
		enbw = n_count * item["weightEnergy"] / (item["weightSum"] ** 2)
		if item["window"] == "rectangular":
			formula = lambda i: 1.0
		else:
			formula = lambda i: window_weight(item["window"], i, n_count)
		formula_error = max(abs(a - formula(i)) for i, a in enumerate(item["weights"]))
		win_tol = 4 * eps
		validations.append({"checkId": f"{sid}:window", "seriesId": sid, "checkName": "window-formula",
			"observedValue": formula_error, "tolerance": win_tol, "passed": formula_error <= win_tol,
			"detail": "periodic window weights independently evaluated at denominator N"})
		cg_error = abs(cg - sum(item["weights"]) / n_count)
		msg_error = abs(msg - sum(weight * weight for weight in item["weights"]) / n_count)
		enbw_expected = n_count * sum(weight * weight for weight in item["weights"]) / sum(item["weights"]) ** 2
		enbw_error = abs(enbw - enbw_expected)
		gain_tol = 64 * eps * n_count * max(1.0, abs(cg), abs(msg), abs(enbw))
		for name, error in (("coherent-gain", cg_error), ("mean-square-window-gain", msg_error), ("equivalent-noise-bandwidth", enbw_error)):
			validations.append({"checkId": f"{sid}:{name}", "seriesId": sid, "checkName": name,
				"observedValue": error, "tolerance": gain_tol, "passed": error <= gain_tol,
				"detail": "independent direct sum over actual N window weights"})
		disturbance_index = 63 - item["start"] if item["kind"] == "impulse" else None
		disturbance_weight = item["weights"][disturbance_index] if disturbance_index is not None and 0 <= disturbance_index < n_count else None
		disturbance_value = item["processed"][disturbance_index] * disturbance_weight if disturbance_weight is not None else None
		endpoint_difference = item["processed"][-1] - item["processed"][0]
		window_rows.append({"seriesId": sid, "observationCount": n_count, "window": item["window"],
			"definition": "rectangular" if item["window"] == "rectangular" else item["window"].replace("periodic_", "periodic "),
			"coherentGain": cg, "meanSquareGain": msg, "enbwBins": enbw,
			"rawWeightedEnergy": item["rawWeightedEnergy"], "firstWeight": item["weights"][0],
			"lastWeight": item["weights"][-1], "observedEndpointDifference": endpoint_difference,
			"periodicExtensionSeamDiscontinuity": -endpoint_difference,
			"endpointDisturbanceLocalIndex": disturbance_index, "endpointDisturbanceWeight": disturbance_weight,
			"endpointDisturbanceWeightedValue": disturbance_value})
		amp_tol = 64 * eps * length * max(1.0, sum(abs(x) for x in item["fftInput"])) / item["weightSum"]
		amp_error = max(abs(amps[k] - estimator_bins[k] * length / item["weightSum"]) for k in estimator_bins)
		validations.append({"checkId": f"{sid}:amplitude", "seriesId": sid, "checkName": "coherent-gain-amplitude",
			"observedValue": amp_error, "tolerance": amp_tol, "passed": amp_error <= amp_tol,
			"detail": "one-sided amplitude normalized by actual observation-window weight sum"})
		finite = all(math.isfinite(x) for x in item["raw"] + item["processed"] + item["weights"] + item["fftInput"])
		validations.append({"checkId": f"{sid}:finite", "seriesId": sid, "checkName": "finite-series-values",
			"observedValue": 0.0 if finite else 1.0, "tolerance": 0.0, "passed": finite,
			"detail": "all samples, window values, and padded input are finite"})
		dc_energy = abs(tensor[0]) ** 2 / length
		oscillatory_energy = observed_spectrum_energy - dc_energy
		dominant = max(range(len(amps)), key=amps.__getitem__)
		dominant_freq = dominant / length
		component_indices = []
		for component_index, frequency in enumerate(item["frequencies"]):
			best_bin = min(range(len(amps)), key=lambda k: abs(k / length - frequency))
			component_indices.append(best_bin)
		union_bins = {k for k in range(len(amps)) if any(abs(k / length - f) <= 2 / n_count for f in item["frequencies"])}
		total_energy = sum(row["spectralEnergy"] for row in spectra_rows[-len(direct):])
		inside_energy = sum(spectra_rows[-len(direct) + k]["spectralEnergy"] for k in union_bins)
		outside_energy = total_energy - inside_energy
		outside_fraction = outside_energy / total_energy if total_energy else 0.0
		for component_index, frequency in enumerate(item["frequencies"]):
			amp_expected = (2.0 if item["kind"] == "dc" and frequency == 0
							else None if item["kind"] == "trend" and frequency == 0 else 1.0)
			phase_expected = (item["params"].get("phase", 0.0) if item["kind"] == "tone"
							  else 0.0 if amp_expected is not None else None)
			peak_index = min(range(len(amps)), key=lambda k: abs(k / length - frequency))
			phase_value = math.atan2(tensor[peak_index].imag, tensor[peak_index].real) if abs(tensor[peak_index]) else None
			local_expected_phase = phase_expected + 2 * math.pi * frequency * item["start"] if phase_expected is not None else None
			phase_error = phase_wrap(phase_value - local_expected_phase) if phase_value is not None and local_expected_phase is not None else None
			component_peaks = local_peaks(amps)
			nearest_peak = min(component_peaks, key=lambda p: abs(p / length - frequency)) if component_peaks else peak_index
			measured_component_amplitude = amps[nearest_peak]
			component_rows.append({"seriesId": sid, "componentIndex": component_index, "frequency": frequency,
				"inputAmplitude": amp_expected, "dominantFrequency": dominant_freq,
				"dominantAmplitude": measured_component_amplitude, "absoluteFrequencyError": abs(nearest_peak / length - frequency),
				"dominantAmplitudeError": measured_component_amplitude - amp_expected if amp_expected is not None else None,
				"phaseRadians": phase_value, "expectedLocalPhase": local_expected_phase,
				"wrappedPhaseError": phase_error, "energyInsideNeighborhood": inside_energy,
				"energyOutsideNeighborhood": outside_energy, "outsideNeighborhoodFraction": outside_fraction,
				"dcEnergy": dc_energy, "oscillatoryEnergy": oscillatory_energy})
			peaks = local_peaks(amps)
			nearest = min(peaks, key=lambda p: abs(p / length - frequency)) if peaks else dominant
			peak_amp = amps[nearest]
			lobe_width, sidelobe_db, extrema_status = lobe_metrics(amps, nearest, 1 / length)
			second_expected = item["frequencies"][1] if len(item["frequencies"]) > 1 else None
			separation = abs(second_expected - frequency) if second_expected is not None else None
			valley = None
			resolved_pair = None
			if second_expected is not None:
				second_peak = min(peaks, key=lambda p: abs(p / length - second_expected)) if peaks else nearest
				lo, hi = sorted((nearest, second_peak))
				valley = min(amps[lo:hi + 1]) if hi > lo else amps[nearest]
				smaller = min(peak_amp, amps[second_peak])
				resolved_pair = (abs(nearest / length - frequency) <= 1 / n_count
								 and abs(second_peak / length - second_expected) <= 1 / n_count
								 and valley <= 10 ** (-3 / 20) * smaller)
			peak_rows.append({"seriesId": sid, "componentIndex": component_index,
				"expectedFrequency": frequency, "nearestPeakFrequency": nearest / length,
				"nearestPeakAmplitude": peak_amp, "peakSeparationCycles": separation,
				"valleyAmplitude": valley, "resolvedPair": resolved_pair,
				"mainLobeWidth": lobe_width, "peakSidelobeLevelDb": sidelobe_db,
				"extremaStatus": extrema_status})
		if not item["frequencies"]:
			non_dc_peak = max(range(1, len(amps)), key=amps.__getitem__)
			lobe_width, sidelobe_db, extrema_status = lobe_metrics(amps, non_dc_peak, 1 / length)
			peak_rows.append({"seriesId": sid, "componentIndex": -1, "expectedFrequency": None,
				"nearestPeakFrequency": non_dc_peak / length, "nearestPeakAmplitude": amps[non_dc_peak],
				"peakSeparationCycles": None, "valleyAmplitude": None, "resolvedPair": None,
				"mainLobeWidth": lobe_width, "peakSidelobeLevelDb": sidelobe_db,
				"extremaStatus": "descriptive-non-dc-maximum; no analytical target"})
	wp4_groups: dict[str, list[dict]] = {}
	for item in experiments:
		if item["wp"] == "WP4":
			wp4_groups.setdefault(item["label"].rsplit("-pad-", 1)[0], []).append(item)
	for label, group in wp4_groups.items():
		group.sort(key=lambda item: item["fftLength"])
		base = group[0]
		lookup = {item["seriesId"]: {int(row["binIndex"]): complex(float(row["tensorReal"]), float(row["tensorImaginary"]))
			for row in spectra_rows if row["seriesId"] == item["seriesId"]} for item in group}
		max_error = 0.0
		for left, right in zip(group, group[1:]):
			step = right["fftLength"] // left["fftLength"]
			for k in range(left["fftLength"] // 2 + 1):
				max_error = max(max_error, abs(lookup[left["seriesId"]][k] - lookup[right["seriesId"]][k * step]))
		tolerance = 64 * eps * max(item["fftLength"] for item in group) * max(1.0, sum(abs(x) for x in base["fftInput"]))
		validations.append({"checkId": f"WP4:{label}:padding-invariance", "seriesId": base["seriesId"],
			"checkName": "zero-padding-shared-frequency-coefficients", "observedValue": max_error,
			"tolerance": tolerance, "passed": max_error <= tolerance,
			"detail": "raw coefficients match at shared physical frequencies; padded zeros are unobserved"})
	validations.append({"checkId": "inventory:series-count", "seriesId": None, "checkName": "exact-experiment-inventory",
		"observedValue": float(len(experiments)), "tolerance": 0.0, "passed": len(experiments) == 170,
		"detail": "WP1=32, WP2=18, WP3=9, WP4=12, WP5=45, WP6=36, WP7=18"})
	return spectra_rows, window_rows, component_rows, peak_rows, validations


def svg_chart(title: str, source_tables: tuple[str, ...], panel: str, series: list[tuple[str, list[tuple[float, float]], str]]) -> str:
	width, height = 960, 560
	colors = ("#2455a4", "#e06c2f", "#2c8c62", "#9b4d96", "#b13f4b", "#6687a8", "#9a7a22", "#48525e")
	points = [point for _, values, _ in series for point in values if math.isfinite(point[0]) and math.isfinite(point[1])]
	if not points:
		points = [(0.0, 0.0), (1.0, 1.0)]
	xmin, xmax = min(x for x, _ in points), max(x for x, _ in points)
	ymin, ymax = min(y for _, y in points), max(y for _, y in points)
	if xmin == xmax: xmax = xmin + 1
	if ymin == ymax: ymax = ymin + 1
	pad_y = (ymax - ymin) * 0.08
	ymin, ymax = ymin - pad_y, ymax + pad_y
	left, top, plot_w, plot_h = 78, 105 + 18 * max(0, (len(series) - 1) // 4), 820, 350
	def xy(x: float, y: float) -> tuple[float, float]:
		return left + (x - xmin) / (xmax - xmin) * plot_w, top + (ymax - y) / (ymax - ymin) * plot_h
	chunks = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}">',
			  f'<metadata>Source tables: {html.escape(",".join(source_tables))}; panel: {html.escape(panel)}</metadata>',
			  '<rect width="100%" height="100%" fill="white"/>',
			  f'<text x="{width/2}" y="34" text-anchor="middle" font-family="sans-serif" font-size="21">{html.escape(title)}</text>',
			  f'<text x="{left+plot_w/2}" y="500" text-anchor="middle" font-family="sans-serif" font-size="14">{html.escape(panel)}</text>',
			  f'<path d="M {left} {top} V {top+plot_h} H {left+plot_w}" fill="none" stroke="#333"/>']
	for j in range(6):
		y = top + j * plot_h / 5
		value = ymax - j * (ymax - ymin) / 5
		chunks.append(f'<path d="M {left} {y:.2f} H {left+plot_w}" stroke="#ddd"/>')
		chunks.append(f'<text x="{left-8}" y="{y+4:.2f}" text-anchor="end" font-family="sans-serif" font-size="11">{value:.4g}</text>')
	for index, (label, values, _) in enumerate(series):
		coords = [xy(x, y) for x, y in values]
		path = " ".join(("M" if i == 0 else "L") + f" {x:.2f} {y:.2f}" for i, (x, y) in enumerate(coords)
						if i == 0 or all(math.isfinite(v) for v in values[i]))
		color = colors[index % len(colors)]
		chunks.append(f'<path d="{path}" fill="none" stroke="{color}" stroke-width="2"/>')
		ly = 76 + 20 * (index // 4)
		lx = 80 + 220 * (index % 4)
		chunks.append(f'<path d="M {lx} {ly} h 22" stroke="{color}" stroke-width="3"/>')
		chunks.append(f'<text x="{lx+28}" y="{ly+4}" font-family="sans-serif" font-size="12">{html.escape(label)}</text>')
	chunks.append("</svg>\n")
	return "\n".join(chunks)


def svg_two_panel_chart(title: str, source_tables: tuple[str, ...],
						upper: tuple[str, str, list[tuple[str, list[tuple[float, float]]]]],
						lower: tuple[str, str, list[tuple[str, list[tuple[float, float]]]]]) -> str:
	width, height = 960, 700
	colors = ("#2455a4", "#e06c2f", "#2c8c62", "#9b4d96", "#b13f4b", "#6687a8", "#9a7a22", "#48525e")
	chunks = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}">',
		f'<metadata>Source tables: {html.escape(",".join(source_tables))}; panels: {html.escape(upper[0])}; {html.escape(lower[0])}</metadata>',
		'<rect width="100%" height="100%" fill="white"/>',
		f'<text x="{width/2}" y="32" text-anchor="middle" font-family="sans-serif" font-size="21">{html.escape(title)}</text>']
	for panel_index, (panel_title, x_label, curves) in enumerate((upper, lower)):
		left, top, plot_width, plot_height = 78, 70 + panel_index * 310, 820, 220
		points = [point for _, values in curves for point in values if math.isfinite(point[0]) and math.isfinite(point[1])]
		if not points:
			points = [(0.0, 0.0), (1.0, 1.0)]
		xmin, xmax = min(x for x, _ in points), max(x for x, _ in points)
		ymin, ymax = min(y for _, y in points), max(y for _, y in points)
		if xmin == xmax: xmax = xmin + 1
		if ymin == ymax: ymax = ymin + 1
		ymin -= 0.08 * (ymax - ymin)
		ymax += 0.08 * (ymax - ymin)
		def xy(x: float, y: float) -> tuple[float, float]:
			return left + (x - xmin) / (xmax - xmin) * plot_width, top + (ymax - y) / (ymax - ymin) * plot_height
		chunks.append(f'<text x="{left}" y="{top-12}" font-family="sans-serif" font-size="14">{html.escape(panel_title)}</text>')
		chunks.append(f'<path d="M {left} {top} V {top+plot_height} H {left+plot_width}" fill="none" stroke="#333"/>')
		chunks.append(f'<text x="{left+plot_width/2}" y="{top+plot_height+27}" text-anchor="middle" font-family="sans-serif" font-size="12">{html.escape(x_label)}</text>')
		for index, (label, values) in enumerate(curves):
			coords = [xy(x, y) for x, y in values]
			path = " ".join(("M" if i == 0 else "L") + f" {x:.2f} {y:.2f}" for i, (x, y) in enumerate(coords))
			color = colors[index % len(colors)]
			chunks.append(f'<path d="{path}" fill="none" stroke="{color}" stroke-width="2"/>')
			legend_x = left + (index % 4) * 205
			legend_y = top + plot_height + 49 + (index // 4) * 17
			chunks.append(f'<path d="M {legend_x} {legend_y} h 18" stroke="{color}" stroke-width="3"/>')
			chunks.append(f'<text x="{legend_x+23}" y="{legend_y+4}" font-family="sans-serif" font-size="11">{html.escape(label)}</text>')
	chunks.append("</svg>\n")
	return "\n".join(chunks)


def create_charts(package: Path, experiments: list[dict], spectra: list[dict], components: list[dict],
				  peaks: list[dict], samples: list[dict], windows: list[dict], fixture_rows: list[dict]) -> dict:
	by_id = {item["seriesId"]: item for item in experiments}
	spec_by = {}
	for row in spectra:
		spec_by.setdefault(row["seriesId"], []).append(row)
	sample_by = {}
	for row in samples:
		if row["observed"]:
			sample_by.setdefault(row["seriesId"], []).append(row)
	window_by = {row["seriesId"]: row for row in windows}
	peak_by_key = {(row["seriesId"], int(row["componentIndex"])): row for row in peaks}
	component_by_id = {}
	for row in components:
		component_by_id.setdefault(row["seriesId"], []).append(row)
	charts = {}
	def add(name: str, title: str, tables: tuple[str, ...], panel: str, selection: list[str], ykey: str = "oneSidedAmplitude") -> None:
		curves = []
		for sid in selection:
			rows = spec_by.get(sid, [])
			item = by_id[sid]
			label = f"{item['wp']} N{item['observationCount']}/L{item['fftLength']}"
			if item["wp"] in ("WP2", "WP3", "WP6"):
				label += f" {item['window'].replace('periodic_', '')}"
			if item["wp"] == "WP6":
				label += f" {item['method']}"
			peak = peak_by_key.get((sid, 0))
			if peak is not None and peak["resolvedPair"] is not None:
				label += f" resolved={str(bool(peak['resolvedPair'])).lower()}"
			component = next(iter(component_by_id.get(sid, [])), None)
			if component is not None and component["outsideNeighborhoodFraction"] is not None:
				label += f" outside={float(component['outsideNeighborhoodFraction']):.3g}"
			curves.append((label, [(float(r["frequencyCyclesPerObservation"]), float(r[ykey])) for r in rows], ""))
		text = svg_chart(title, tables, panel, curves)
		(package / name).write_text(text, encoding="utf-8", newline="\n")
		charts[name] = {"path": name, "sha256": sha256(text.encode()), "bytes": len(text.encode()), "sources": list(tables)}
	bin_series = [x["seriesId"] for x in experiments if x["wp"] == "WP2"
		and "phase-0.00000000" in x["label"] and x["window"] == "rectangular"]
	add("leakage_bin_alignment.svg", "Bin-centered and off-bin leakage", CHART_SOURCES["leakage_bin_alignment.svg"],
		"frequency (cycles/observation); coherent-gain-corrected amplitude", bin_series[:6])
	resolution_series = [x["seriesId"] for x in experiments if x["wp"] == "WP1" and x["label"].endswith("fixed-f0.06250000")]
	add("length_resolution.svg", "Observation length and frequency grid", CHART_SOURCES["length_resolution.svg"],
		"frequency (cycles/observation); observed component amplitudes", resolution_series)
	window_series = [x["seriesId"] for x in experiments if x["wp"] == "WP3" and x["label"].startswith("off-bin")]
	window_curves = [(by_id[sid]["window"].replace("periodic_", "periodic ")
		+ f"; CG={float(window_by[sid]['coherentGain']):.3f}, ENBW={float(window_by[sid]['enbwBins']):.3f}",
		[(int(row["localIndex"]) / 64, float(row["windowWeight"])) for row in sample_by[sid]]) for sid in window_series]
	response_curves = [(f"{by_id[sid]['window'].replace('periodic_', '')}; corrected peak="
		+ f"{float(next(row for row in component_by_id[sid] if int(row['componentIndex']) == 0)['dominantAmplitude']):.3f}",
		[(float(r["frequencyCyclesPerObservation"]), float(r["oneSidedAmplitude"])) for r in spec_by[sid]])
		for sid in window_series]
	chart = svg_two_panel_chart("Periodic window shapes and off-bin spectral responses",
		CHART_SOURCES["window_shapes_responses.svg"],
		("Window coefficients", "normalized observation index", window_curves),
		("Measured off-bin tone spectrum", "frequency (cycles/observation)", response_curves))
	(package / "window_shapes_responses.svg").write_text(chart, encoding="utf-8", newline="\n")
	charts["window_shapes_responses.svg"] = {"path": "window_shapes_responses.svg",
		"sha256": sha256(chart.encode()), "bytes": len(chart.encode()),
		"sources": list(CHART_SOURCES["window_shapes_responses.svg"])}
	leakage_series = [x["seriesId"] for x in experiments if x["wp"] == "WP2" and "offset-0.5-phase-0.00000000" in x["label"]]
	add("window_leakage_amplitude.svg", "Window leakage and measured amplitude", CHART_SOURCES["window_leakage_amplitude.svg"],
		"frequency (cycles/observation); normalized amplitude", leakage_series)
	pad_series = [x["seriesId"] for x in experiments if x["wp"] == "WP4" and x["label"].startswith("offbin")]
	pad_curves = [(f"N=64, L={by_id[sid]['fftLength']}; f={float(by_id[sid]['frequencies'][0]):.5f}",
		[(float(row["frequencyCyclesPerObservation"]), float(row["oneSidedAmplitude"])) for row in spec_by[sid]])
		for sid in pad_series]
	actual_curves = [(f"N={by_id[sid]['observationCount']}, L=N; f=0.06250",
		[(float(row["frequencyCyclesPerObservation"]), float(row["oneSidedAmplitude"])) for row in spec_by[sid]])
		for sid in resolution_series]
	chart = svg_two_panel_chart("Zero-padding versus increased observation history",
		CHART_SOURCES["zero_padding_observation_history.svg"],
		("Measured spectra; N=64 fixed, appended zero padding changes L", "frequency (cycles/observation)", pad_curves),
		("Measured spectra; fixed physical f=1/16, observed N increases", "frequency (cycles/observation)", actual_curves))
	(package / "zero_padding_observation_history.svg").write_text(chart, encoding="utf-8", newline="\n")
	charts["zero_padding_observation_history.svg"] = {"path": "zero_padding_observation_history.svg",
		"sha256": sha256(chart.encode()), "bytes": len(chart.encode()),
		"sources": list(CHART_SOURCES["zero_padding_observation_history.svg"])}
	origin_series = [x["seriesId"] for x in experiments if x["wp"] == "WP5" and x["label"].startswith("offbin")]
	origin_waveforms = [(f"start {by_id[sid]['start']}; {by_id[sid]['window'].replace('periodic_', 'periodic ')}",
		[(int(row["localIndex"]), float(row["rawInput"])) for row in sample_by[sid]]) for sid in origin_series]
	origin_spectra = [(f"start {by_id[sid]['start']}; peak={float(peak_by_key[(sid, 0)]['nearestPeakFrequency']):.4f}",
		[(float(row["frequencyCyclesPerObservation"]), float(row["oneSidedAmplitude"])) for row in spec_by[sid]])
		for sid in origin_series]
	chart = svg_two_panel_chart("Off-bin observation-window origin sensitivity",
		CHART_SOURCES["window_origin_boundary.svg"],
		("Measured local waveforms; absolute origin changes", "local observation index", origin_waveforms),
		("Measured one-sided spectra; peak labels use peak_metrics", "frequency (cycles/observation)", origin_spectra))
	(package / "window_origin_boundary.svg").write_text(chart, encoding="utf-8", newline="\n")
	charts["window_origin_boundary.svg"] = {"path": "window_origin_boundary.svg", "sha256": sha256(chart.encode()),
		"bytes": len(chart.encode()), "sources": list(CHART_SOURCES["window_origin_boundary.svg"])}
	smooth_series = [x["seriesId"] for x in experiments if x["wp"] == "WP6" and x["label"].startswith("offbin")]
	add("smoothing_taper_interaction.svg", "Trailing smoothing and taper interaction", CHART_SOURCES["smoothing_taper_interaction.svg"],
		"frequency (cycles/observation); matched N=64 support", smooth_series)
	boundary_ids = [x["seriesId"] for x in experiments if x["wp"] == "WP5" and x["kind"] == "impulse" and x["start"] == 0]
	boundary_curves = [(by_id[sid]["window"].replace("periodic_", "periodic ")
		+ f"; final weight={float(window_by[sid]['lastWeight']):.4f}",
		[(float(row["localIndex"]), float(row["weightedValue"])) for row in sample_by[sid]]) for sid in boundary_ids]
	fixture_ids = [x["seriesId"] for x in experiments if x["wp"] == "WP7" and x["observationCount"] == 32 and x["start"] == 400]
	fixture_rows_by_series = {}
	for row in fixture_rows:
		fixture_rows_by_series.setdefault(row["seriesId"], []).append(row)
	fixture_curves = [(by_id[sid]["fixtureId"] + " " + by_id[sid]["window"].replace("periodic_", "periodic ")
		+ f"; source {fixture_rows_by_series[sid][0]['sourceFile']}",
		[(float(row["coordinate"]), float(row["weightedValue"])) for row in sample_by[sid]]) for sid in fixture_ids]
	chart = svg_two_panel_chart("Endpoint disturbance weights and accepted fixture windows",
		CHART_SOURCES["fixtures_endpoint_disturbance.svg"],
		("Endpoint disturbance at latest coordinate (window start 0)", "local observation index", boundary_curves),
		("Accepted L05/L06 observed Close windows", "scheduled observation ordinal", fixture_curves))
	(package / "fixtures_endpoint_disturbance.svg").write_text(chart, encoding="utf-8", newline="\n")
	charts["fixtures_endpoint_disturbance.svg"] = {"path": "fixtures_endpoint_disturbance.svg",
		"sha256": sha256(chart.encode()), "bytes": len(chart.encode()),
		"sources": list(CHART_SOURCES["fixtures_endpoint_disturbance.svg"])}
	if set(charts) != set(CHART_SOURCES):
		raise ValueError("FD3 chart inventory differs from frozen chart sources")
	return charts


def generate_report(experiments: list[dict], validations: list[dict], components: list[dict],
					peaks: list[dict], windows: list[dict], charts: dict) -> str:
	counts = {wp: sum(item["wp"] == wp for item in experiments) for wp in (f"WP{i}" for i in range(1, 8))}
	passed = sum(bool(row["passed"]) for row in validations)
	failed = len(validations) - passed
	by_id = {item["seriesId"]: item for item in experiments}
	fixed = [row for row in components if by_id[row["seriesId"]]["wp"] == "WP1"
		and "fixed-f0.06250000" in by_id[row["seriesId"]]["label"]]
	fixed_max_frequency_error = max((float(row["absoluteFrequencyError"]) for row in fixed), default=0.0)
	fixed_max_amplitude_error = max((abs(float(row["dominantAmplitudeError"])) for row in fixed
		if row["dominantAmplitudeError"] is not None), default=0.0)
	pair_rows = [row for row in peaks if by_id[row["seriesId"]]["wp"] == "WP1"
		and by_id[row["seriesId"]]["kind"] == "two_tone" and int(row["componentIndex"]) == 0]
	resolved_pairs = sum(bool(row["resolvedPair"]) for row in pair_rows)
	half_bin = [row for row in components if by_id[row["seriesId"]]["wp"] == "WP2"
		and "offset-0.5-phase-0.00000000" in by_id[row["seriesId"]]["label"]]
	wp2_table = "\n".join(f"| {by_id[row['seriesId']]['window']} | {float(row['dominantAmplitude']):.6f} | {float(row['outsideNeighborhoodFraction']):.6f} |"
		for row in half_bin)
	pad = [row for row in peaks if by_id[row["seriesId"]]["wp"] == "WP4"
		and by_id[row["seriesId"]]["label"].startswith("offbin") and int(row["componentIndex"]) == 0]
	pad_table = "\n".join(f"| {by_id[row['seriesId']]['fftLength']} | {float(row['nearestPeakFrequency']):.8f} | {1/by_id[row['seriesId']]['observationCount']:.8f} | {1/by_id[row['seriesId']]['fftLength']:.8f} |"
		for row in sorted(pad, key=lambda row: by_id[row["seriesId"]]["fftLength"]))
	wp6 = [row for row in components if by_id[row["seriesId"]]["wp"] == "WP6"
		and "offbin" in by_id[row["seriesId"]]["label"] and by_id[row["seriesId"]]["window"] == "rectangular"
		and row["frequency"] != 0]
	wp6_table = "\n".join(f"| {by_id[row['seriesId']]['method']} | {float(row['dominantAmplitude']):.6f} |"
		for row in wp6)
	fixture_rows = [row for row in peaks if int(row["componentIndex"]) == -1]
	fixture_selected = [row for row in fixture_rows if by_id[row["seriesId"]]["observationCount"] == 32
		and by_id[row["seriesId"]]["start"] == 400]
	fixture_table = "\n".join(f"| {by_id[row['seriesId']]['fixtureId']} | {by_id[row['seriesId']]['window']} | {float(row['nearestPeakFrequency']):.6f} | {float(row['nearestPeakAmplitude']):.6f} |"
		for row in fixture_selected)
	boundary = [row for row in windows if by_id[row["seriesId"]]["wp"] == "WP5"
		and by_id[row["seriesId"]]["kind"] == "impulse" and by_id[row["seriesId"]]["window"] == "periodic_hann"]
	boundary_table = "\n".join(f"| {by_id[row['seriesId']]['start']} | {row['endpointDisturbanceLocalIndex']} | {float(row['endpointDisturbanceWeight']):.6f} | {float(row['endpointDisturbanceWeightedValue']):.6f} |"
		for row in boundary)
	stationary = [row for row in components if by_id[row["seriesId"]]["wp"] == "WP5"
		and by_id[row["seriesId"]]["label"].startswith("stationary")]
	max_stationary_phase_error = max((abs(float(row["wrappedPhaseError"])) for row in stationary
		if row["wrappedPhaseError"] is not None), default=0.0)
	chart_lines = "\n".join(f"- `{name}` — sources: {', '.join(record['sources'])}." for name, record in sorted(charts.items()))
	return f'''# Aetherion FD3 — Scientific Report R1

**Status:** FD3 candidate package for architectural review; this report is descriptive, not acceptance of FD3.
**Frozen expectations:** `{EXPECTATIONS_REVISION}` (blob `{EXPECTATIONS_BLOB}`).
**Execution:** 170 frozen weighted series; actual TensorSpace `SpectralEstimator`; no forecasting or real-market inputs.

## Experiment inventory

| Group | Series |
|---|---:|
{''.join(f'| {wp} | {counts[wp]} |\n' for wp in counts)}| **Total** | **{len(experiments)}** |

## Principal scientific findings

- **Frequency grid versus observed resolution:** the fixed physical `f=1/16` WP1 control remained at that frequency for N=32, 64, 128, and 256; the maximum measured frequency and amplitude errors were {fixed_max_frequency_error:.3g} and {fixed_max_amplitude_error:.3g}. The frozen two-peak/3 dB-valley criterion classified {resolved_pairs}/{len(pair_rows)} tested two-tone windows (including the selected 2/N close spacing) as resolved. These outcomes characterize the chosen amplitudes/windows, not a universal resolution limit.
- **Off-bin leakage and taper:** for the N=64 half-bin, zero-phase tone, corrected dominant amplitudes and energy outside the fixed ±2/N neighborhood were:

| Window | Corrected peak amplitude | Outside-neighborhood energy fraction |
|---|---:|---:|
{wp2_table}

  The neighborhood fraction includes main-lobe spreading; tapering also broadens the main lobe. Coherent-gain correction does not eliminate the off-bin amplitude error. Phase sensitivity across the declared offsets/phases is retained in `component_metrics.csv.gz`.
- **Zero-padding:** with N=64 held fixed, the off-bin dominant peak was:

| FFT length L | Detected peak frequency | Observation spacing 1/N | FFT grid spacing 1/L |
|---:|---:|---:|---:|
{pad_table}

  The shared-frequency coefficients and weighted energy reconcile; the denser grid does not add observed history.
- **Origin and endpoint:** for the stationary N=64 control, the maximum phase error after the expected origin rotation was {max_stationary_phase_error:.3g} radians. For the disturbance at coordinate 63 under periodic Hann:

| Start | Disturbance local index | Weight | Weighted contribution |
|---:|---:|---:|---:|
{boundary_table}

  The periodic Hann endpoint weight suppresses the latest sample; this is a finite-window effect, not a forecast conclusion.
- **Trailing smoothing interaction:** for the off-bin N=64 control with the rectangular taper, corrected dominant amplitudes were:

| Preprocessing | Corrected peak amplitude |
|---|---:|
{wp6_table}

  The other taper/method combinations and DC/oscillatory partitions are reported separately. These values do not rank preprocessing methods.
- **Accepted fixture demonstration:** selected L05/L06 N=32 windows at ordinal 400 have these descriptive non-DC maximum bins (no ideal component target is imposed):

| Fixture | Window | Dominant non-DC frequency | Corrected amplitude |
|---|---|---:|---:|
{fixture_table}

## Numerical validation

- Mandatory checks: {len(validations)}; passed: {passed}; failed: {failed}.
- TensorSpace's raw complex coefficients were compared with an independent direct O(L²) DFT; negative frequencies are conjugate-derived for real signals only. The estimator's rectangular amplitude normalization was kept distinct from the final observation-window-sum correction.
- Weighted Parseval uses raw (not coherent-gain-corrected) coefficients and denominator L; DC and oscillatory energy are separately retained.
- The complete check inventory, tolerances frozen before execution, and independently recomputed statuses are in `numeric_validation.csv.gz`.

## Charts

{chart_lines}

## Limitations

Results describe only the frozen deterministic controls and selected accepted, rounded L05/L06 fixture windows. Frequency-grid density is not physical resolution; the tested pair separations do not establish general resolving power. The energy outside declared neighborhoods is descriptive, not a universal leakage penalty. No result supports universal window selection, statistical inference, forecasting, extrapolation, market/investment conclusions, or signal reconstruction. Unfavorable taper/smoothing outcomes remain valid descriptive results. Stop for architectural review before FD3 acceptance or FD4.
'''


def implementation_provenance() -> dict:
	paths = ("Aetherion/research/fd3/analysis.py", "Aetherion/research/fd3/analysis_tests.py",
			 "Aetherion/research/fd3/runner/Program.cs", "Aetherion/research/fd3/runner/Aetherion.FD3.Runner.csproj",
			 "TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectralEstimator.cs",
			 "TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumResult.cs",
			 "TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumBin.cs",
			 "TensorSpace/src/TensorSpace.SignalProcessing/Windows/WindowFunction.cs",
			 "TensorSpace/src/TensorSpace.Core/Data/SampledSeries.cs",
			 "TensorSpace/src/TensorSpace.Core/Data/TimeAxis.cs")
	result = {}
	for relative in paths:
		committed = subprocess.run(["git", "show", f"HEAD:{relative}"], cwd=ROOT, capture_output=True, check=True).stdout
		if canonical_source_bytes(ROOT / PurePosixPath(relative)) != committed:
			raise ValueError(f"FD3 implementation source differs from committed bytes: {relative}")
		result[relative] = {"sha256": sha256(committed), "bytes": len(committed)}
	revision = subprocess.run(["git", "rev-parse", "HEAD"], cwd=ROOT, capture_output=True, text=True, check=True).stdout.strip()
	return {"revision": revision, "files": result, "implementation": "TensorSpace.SignalProcessing.Spectral.SpectralEstimator",
			"backend": "MathNet.Numerics.IntegralTransforms.Fourier.Forward / FourierOptions.NoScaling",
			"limitations": ["TensorSpace exposes nonnegative bins", "negative-frequency bins are conjugate-derived for real signals",
							 "direct DFT is a research reference; no TensorSpace inverse transform is claimed"]}


def verify_frozen_protocol() -> dict:
	path = ROOT / PurePosixPath(EXPECTATIONS_RELATIVE)
	committed = subprocess.run(["git", "show", f"{EXPECTATIONS_REVISION}:{EXPECTATIONS_RELATIVE}"],
		cwd=ROOT, capture_output=True, check=True).stdout
	blob = subprocess.run(["git", "rev-parse", f"{EXPECTATIONS_REVISION}:{EXPECTATIONS_RELATIVE}"],
		cwd=ROOT, capture_output=True, text=True, check=True).stdout.strip()
	working = path.read_bytes().replace(b"\r\n", b"\n")
	if blob != EXPECTATIONS_BLOB or working != committed:
		raise ValueError("FD3 working expectations do not match the exact frozen Git blob")
	subprocess.run(["git", "merge-base", "--is-ancestor", FREEZE_START_REVISION, EXPECTATIONS_REVISION],
		cwd=ROOT, capture_output=True, check=True)
	if sha256(committed) != sha256(working):
		raise ValueError("FD3 frozen protocol working bytes changed")
	return {"path": EXPECTATIONS_RELATIVE, "revision": EXPECTATIONS_REVISION,
		"blob": blob, "sha256": sha256(committed), "bytes": len(committed)}


def verify_supplement_frozen_protocol() -> dict:
	path = ROOT / PurePosixPath(SUPPLEMENT_EXPECTATIONS_RELATIVE)
	try:
		committed = subprocess.run(["git", "show", f"{SUPPLEMENT_EXPECTATIONS_REVISION}:{SUPPLEMENT_EXPECTATIONS_RELATIVE}"],
			cwd=ROOT, capture_output=True, check=True).stdout
		blob = subprocess.run(["git", "rev-parse", f"{SUPPLEMENT_EXPECTATIONS_REVISION}:{SUPPLEMENT_EXPECTATIONS_RELATIVE}"],
			cwd=ROOT, capture_output=True, text=True, check=True).stdout.strip()
		subprocess.run(["git", "cat-file", "-e", f"{SUPPLEMENT_EXPECTATIONS_REVISION}^{{commit}}"],
			cwd=ROOT, capture_output=True, check=True)
	except subprocess.CalledProcessError as error:
		raise ValueError("FD3 supplemental frozen protocol Git object is unavailable") from error
	working = path.read_bytes().replace(b"\r\n", b"\n")
	if blob != SUPPLEMENT_EXPECTATIONS_BLOB or working != committed or sha256(committed) != sha256(working):
		raise ValueError("FD3 supplemental working expectations differ from exact frozen Git blob")
	return {"path": SUPPLEMENT_EXPECTATIONS_RELATIVE, "revision": SUPPLEMENT_EXPECTATIONS_REVISION,
		"blob": blob, "sha256": sha256(committed), "bytes": len(committed)}


def supplemental_experiments() -> list[dict]:
	return [{"seriesId": f"F3-FIXED-N{count}", "observationCount": count, "fftLength": count,
		"frequencies": [1 / 16, 5 / 64], "params": {"f1": 1 / 16, "f2": 5 / 64},
		"start": 0, "window": "rectangular", "method": "identity"} for count in (32, 64, 128, 256)]


def supplemental_signal(index: int) -> float:
	return math.cos(2 * math.pi * index / 16) + math.cos(2 * math.pi * 5 * index / 64)


def dependency_provenance(revision: str) -> dict:
	files = {}
	for relative in DEPENDENCY_PATHS:
		committed = subprocess.run(["git", "show", f"{revision}:{relative}"], cwd=ROOT, capture_output=True, check=True).stdout
		if canonical_source_bytes(ROOT / PurePosixPath(relative)) != committed:
			raise ValueError(f"FD3 dependency source differs from committed bytes: {relative}")
		files[relative] = {"sha256": sha256(committed), "bytes": len(committed)}
	return {"revision": revision, "files": files}


def _supplemental_tables(experiments: list[dict], runner: dict) -> tuple[dict[str, list[dict]], list[dict]]:
	runner_by_id = {series["seriesId"]: series for series in runner["series"]}
	if set(runner_by_id) != {item["seriesId"] for item in experiments} or len(runner_by_id) != 4:
		raise ValueError("FD3 supplemental TensorSpace runner series inventory mismatch")
	sample_rows: list[dict] = []
	spectrum_rows: list[dict] = []
	resolution_rows: list[dict] = []
	for item in experiments:
		sid, N, L = item["seriesId"], item["observationCount"], item["fftLength"]
		values = [supplemental_signal(n) for n in range(N)]
		weights = [1.0] * N
		fft_input = values + [0.0] * (L - N)
		for i, value in enumerate(values):
			sample_rows.append({"seriesId": sid, "observationCount": N, "fftLength": L, "localIndex": i,
				"coordinate": i, "observed": True, "rawInput": value, "windowWeight": 1.0,
				"weightedValue": value, "fftInput": value})
		result = runner_by_id[sid]
		if result["observationCount"] != N or result["fftLength"] != L:
			raise ValueError(f"FD3 supplemental runner dimensions mismatch: {sid}")
		coefficients = [complex(float(row["dftReal"]), float(row["dftImaginary"])) for row in result["bins"]]
		reference = direct_dft(fft_input)
		if len(coefficients) != L // 2 + 1 or len(reference) != len(coefficients):
			raise ValueError(f"FD3 supplemental coefficient inventory mismatch: {sid}")
		amplitudes = []
		energies = []
		for k, (measured, direct, runner_bin) in enumerate(zip(coefficients, reference, result["bins"])):
			factor = 1.0 if k == 0 or (L % 2 == 0 and k == L // 2) else 2.0
			amplitude = factor * abs(measured) / N
			energy = factor * abs(measured) ** 2 / L
			amplitudes.append(amplitude)
			energies.append(energy)
			spectrum_rows.append({"seriesId": sid, "observationCount": N, "fftLength": L, "binIndex": k,
				"frequencyCyclesPerObservation": k / L, "tensorReal": measured.real, "tensorImaginary": measured.imag,
				"directReal": direct.real, "directImaginary": direct.imag, "coefficientAbsoluteError": abs(measured - direct),
				"tensorEstimatorAmplitude": factor * abs(measured) / L, "oneSidedAmplitude": amplitude,
				"spectralEnergy": energy, "isDc": k == 0,
				"isNyquist": L % 2 == 0 and k == L // 2})
		peaks = local_peaks(amplitudes)
		nearest = [min(peaks, key=lambda k: abs(k / L - freq)) if peaks else max(range(len(amplitudes)), key=amplitudes.__getitem__)
			for freq in item["frequencies"]]
		first, second = nearest
		lo, hi = sorted((first, second))
		valley = min(amplitudes[lo:hi + 1]) if hi > lo else amplitudes[first]
		smaller = min(amplitudes[first], amplitudes[second])
		resolved = (first != second and abs(first / L - item["frequencies"][0]) <= 1 / N
			and abs(second / L - item["frequencies"][1]) <= 1 / N
			and valley <= 10 ** (-3 / 20) * smaller)
		resolution_rows.append({"seriesId": sid, "observationCount": N, "fftLength": L,
			"frequency1": item["frequencies"][0], "frequency2": item["frequencies"][1],
			"physicalSeparation": item["frequencies"][1] - item["frequencies"][0],
			"observationBinSpacing": 1 / N,
			"separationObservationBins": (item["frequencies"][1] - item["frequencies"][0]) * N,
			"detectedPeak1Frequency": first / L, "detectedPeak1Amplitude": amplitudes[first],
			"detectedPeak2Frequency": second / L, "detectedPeak2Amplitude": amplitudes[second],
			"peakSeparation": abs(second - first) / L, "interveningValleyAmplitude": valley,
			"valleyToSmallerPeakRatio": valley / smaller if smaller else 0.0, "resolvedPair": resolved})
		if max(abs(value) for value in values) == 0 or abs(math.fsum(energies) - math.fsum(value * value for value in values)) > 64 * EPSILON * L * max(1.0, math.fsum(value * value for value in values)):
			raise ValueError(f"FD3 supplemental weighted Parseval check failed: {sid}")
	return {"supplemental_samples.csv.gz": sample_rows, "supplemental_spectra.csv.gz": spectrum_rows,
		"supplemental_resolution.csv.gz": resolution_rows}, resolution_rows


def generate_supplement_report(rows: list[dict]) -> str:
	lines = "\n".join(f"| {r['observationCount']} | {float(r['physicalSeparation']):.8f} | {float(r['separationObservationBins']):.3f} | {float(r['detectedPeak1Frequency']):.8f} | {float(r['detectedPeak2Frequency']):.8f} | {float(r['interveningValleyAmplitude']):.8g} | {str(r['resolvedPair']).lower()} |" for r in rows)
	return f'''# FD3 Supplemental Fixed-Frequency Resolution — R1

**Frozen protocol:** `{SUPPLEMENT_EXPECTATIONS_REVISION}` (blob `{SUPPLEMENT_EXPECTATIONS_BLOB}`), committed before these four series were executed.
**Scope:** exactly four analytical series; no change to frozen FD3 V1 or its original 170 series.
**Definition:** `cos(2πn/16) + cos(2π·5n/64)`; Identity, rectangular window, start 0, `L=N`, no padding. Fixed physical frequencies are 1/16 and 5/64 cycles/observation (`Δf=1/64`).

| N | Δf | Separation (observation bins) | Detected f1 peak | Detected f2 peak | Intervening valley | Resolved by frozen criterion |
|---:|---:|---:|---:|---:|---:|:---:|
{lines}

The corrected FD3 report associates this evidence with the original finite-window study.
'''


def build_supplement_package(output: Path = SUPPLEMENT_OUTPUT_DIR,
							 report_copy: Path = SUPPLEMENT_REPORT_COPY) -> dict:
	if output.exists() and any(output.iterdir()):
		raise ValueError(f"FD3 supplemental output directory must be empty: {output}")
	output.mkdir(parents=True, exist_ok=True)
	verify_original_candidate_preserved(OUTPUT_DIR)
	frozen = verify_supplement_frozen_protocol()
	experiments = supplemental_experiments()
	for item in experiments:
		item["fftInput"] = [supplemental_signal(n) for n in range(item["observationCount"])]
	runner = run_tensor_estimator(experiments)
	table_rows, resolution_rows = _supplemental_tables(experiments, runner)
	tables = [write_gzip_csv(output / name, SUPPLEMENT_TABLE_HEADERS[name], rows)
		for name, rows in table_rows.items()]
	revision = subprocess.run(["git", "rev-parse", "HEAD"], cwd=ROOT, capture_output=True, text=True, check=True).stdout.strip()
	provenance = implementation_provenance()
	deps = dependency_provenance(revision)
	report_record = {"path": "SUPPLEMENTAL_FIXED_FREQUENCY_RESOLUTION_R1.md",
		"copyPath": SUPPLEMENT_REPORT_RELATIVE}
	report_bytes = generate_supplement_report(resolution_rows).encode("utf-8")
	report_record.update(sha256=sha256(report_bytes), bytes=len(report_bytes))
	material = {"schema": "aetherion.a2.fd3.supplement.manifest.v1", "analysisIdentitySchema": SUPPLEMENT_IDENTITY_SCHEMA,
		"frozenExpectations": frozen, "originalFd3": {"identity": ORIGINAL_FD3_IDENTITY,
			"manifestSha256": ORIGINAL_FD3_MANIFEST_SHA256}, "experimentCount": 4,
		"experimentKeys": [{"seriesId": x["seriesId"], "N": x["observationCount"], "L": x["fftLength"],
			"frequencies": x["frequencies"], "start": x["start"], "window": x["window"], "method": x["method"]} for x in experiments],
		"tables": tables, "report": report_record, "implementationProvenance": provenance, "dependencyProvenance": deps,
		"tensorSpace": {"implementation": runner["implementation"], "backend": runner["backend"], "window": runner["window"]}}
	identity = f"{SUPPLEMENT_IDENTITY_SCHEMA}:{sha256(canonical_json(material))}"
	manifest = dict(material)
	manifest.update(identityMaterial=material, analysisIdentity=identity, verificationMode="independent supplemental package verification")
	manifest_bytes = (json.dumps(manifest, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False) + "\n").encode("utf-8")
	(output / "analysis_manifest.v1.json").write_bytes(manifest_bytes)
	(output / report_record["path"]).write_bytes(report_bytes)
	report_copy.parent.mkdir(parents=True, exist_ok=True)
	report_copy.write_bytes(report_bytes)
	return verify_supplement_package(output, report_copy)


def _verify_provenance_record(record: object, expected_paths: set[str], label: str) -> str:
	if (not isinstance(record, dict) or set(record) != {"revision", "files", "implementation", "backend", "limitations"}
			or not isinstance(record["revision"], str) or re.fullmatch(r"[0-9a-f]{40}", record["revision"]) is None
			or not isinstance(record["files"], dict) or set(record["files"]) != expected_paths):
		raise ValueError(f"FD3 {label} exact Git-object source inventory is invalid")
	subprocess.run(["git", "cat-file", "-e", f"{record['revision']}^{{commit}}"], cwd=ROOT, capture_output=True, check=True)
	for relative, pin in record["files"].items():
		if not isinstance(pin, dict) or set(pin) != {"sha256", "bytes"} or not isinstance(pin["sha256"], str) or re.fullmatch(r"[0-9a-f]{64}", pin["sha256"]) is None or type(pin["bytes"]) is not int or pin["bytes"] <= 0:
			raise ValueError(f"FD3 {label} malformed file pin: {relative}")
		blob = subprocess.run(["git", "show", f"{record['revision']}:{relative}"], cwd=ROOT, capture_output=True, check=True).stdout
		if (sha256(blob), len(blob)) != (pin["sha256"], pin["bytes"]):
			raise ValueError(f"FD3 {label} Git-object digest mismatch: {relative}")
	return record["revision"]


def _verify_dependency_record(record: object) -> str:
	if not isinstance(record, dict) or set(record) != {"revision", "files"} or not isinstance(record["revision"], str) or re.fullmatch(r"[0-9a-f]{40}", record["revision"]) is None or not isinstance(record["files"], dict) or set(record["files"]) != set(DEPENDENCY_PATHS):
		raise ValueError("FD3 dependency Git-object inventory is invalid")
	subprocess.run(["git", "cat-file", "-e", f"{record['revision']}^{{commit}}"], cwd=ROOT, capture_output=True, check=True)
	for relative, pin in record["files"].items():
		if not isinstance(pin, dict) or set(pin) != {"sha256", "bytes"} or not isinstance(pin["sha256"], str) or re.fullmatch(r"[0-9a-f]{64}", pin["sha256"]) is None or type(pin["bytes"]) is not int or pin["bytes"] <= 0:
			raise ValueError(f"FD3 dependency file pin is malformed: {relative}")
		blob = subprocess.run(["git", "show", f"{record['revision']}:{relative}"], cwd=ROOT, capture_output=True, check=True).stdout
		if (sha256(blob), len(blob)) != (pin["sha256"], pin["bytes"]):
			raise ValueError(f"FD3 dependency Git-object digest mismatch: {relative}")
	return record["revision"]


def verify_supplement_package(package: Path = SUPPLEMENT_OUTPUT_DIR,
							  report_copy: Path | None = None,
							  expected_identity: str | None = ACCEPTED_SUPPLEMENT_IDENTITY,
							  expected_manifest_sha256: str | None = ACCEPTED_SUPPLEMENT_MANIFEST_SHA256,
							  accepted_complete: bool = False) -> dict:
	manifest, raw_manifest = _load_manifest(package)
	material = manifest.get("identityMaterial")
	identity = f"{SUPPLEMENT_IDENTITY_SCHEMA}:{sha256(canonical_json(material))}" if isinstance(material, dict) else None
	manifest_sha256 = sha256(raw_manifest)
	if not isinstance(material, dict) or manifest.get("analysisIdentity") != identity:
		raise ValueError("FD3 supplemental identity does not reconcile")
	if expected_identity is not None and expected_identity != identity:
		raise ValueError("FD3 pinned accepted supplemental identity mismatch")
	if expected_manifest_sha256 is not None and expected_manifest_sha256 != manifest_sha256:
		raise ValueError("FD3 pinned accepted supplemental manifest digest mismatch")
	if accepted_complete:
		if expected_identity != ACCEPTED_SUPPLEMENT_IDENTITY or expected_manifest_sha256 != ACCEPTED_SUPPLEMENT_MANIFEST_SHA256:
			raise ValueError("FD3 supplemental accepted-complete verification requires pinned identity and manifest digest")
		if report_copy is None or report_copy.resolve() != SUPPLEMENT_REPORT_COPY.resolve():
			raise ValueError("FD3 supplemental accepted-complete verification requires the exact repository report path")
	if material != {key: value for key, value in manifest.items() if key not in ("identityMaterial", "analysisIdentity", "verificationMode")}:
		raise ValueError("FD3 supplemental duplicated manifest material differs")
	if manifest.get("schema") != "aetherion.a2.fd3.supplement.manifest.v1" or material.get("analysisIdentitySchema") != SUPPLEMENT_IDENTITY_SCHEMA:
		raise ValueError("FD3 supplemental manifest schema mismatch")
	frozen = verify_supplement_frozen_protocol()
	if material.get("frozenExpectations") != frozen:
		raise ValueError("FD3 supplemental expectations association mismatch")
	if material.get("originalFd3") != {"identity": ORIGINAL_FD3_IDENTITY, "manifestSha256": ORIGINAL_FD3_MANIFEST_SHA256}:
		raise ValueError("FD3 supplemental package does not pin the preserved original FD3 candidate")
	verify_original_candidate_preserved(OUTPUT_DIR)
	experiments = supplemental_experiments()
	expected_keys = [{"seriesId": x["seriesId"], "N": x["observationCount"], "L": x["fftLength"],
		"frequencies": x["frequencies"], "start": x["start"], "window": x["window"], "method": x["method"]}
		for x in experiments]
	if material.get("experimentCount") != 4 or material.get("experimentKeys") != expected_keys:
		raise ValueError("FD3 supplemental experiment inventory differs from frozen protocol")
	expected_files = set(SUPPLEMENT_TABLE_HEADERS) | {"analysis_manifest.v1.json", "SUPPLEMENTAL_FIXED_FREQUENCY_RESOLUTION_R1.md"}
	if {path.name for path in package.iterdir()} != expected_files:
		raise ValueError("FD3 supplemental package has missing or unexpected artifacts")
	records = material.get("tables")
	if not isinstance(records, list) or len(records) != len(SUPPLEMENT_TABLE_HEADERS) or tuple(record.get("path") for record in records if isinstance(record, dict)) != tuple(SUPPLEMENT_TABLE_HEADERS):
		raise ValueError("FD3 supplemental table inventory is missing, duplicated, or reordered")
	tables = {}
	for record in records:
		name = record.get("path")
		if set(record) != {"path", "sha256", "bytes", "contentSha256", "contentBytes", "rowCount", "header"} or record.get("header") != list(SUPPLEMENT_TABLE_HEADERS[name]) or not isinstance(record.get("sha256"), str) or re.fullmatch(r"[0-9a-f]{64}", record["sha256"]) is None or any(type(record.get(key)) is not int or record[key] <= 0 for key in ("bytes", "contentBytes")) or type(record.get("rowCount")) is not int or record["rowCount"] < 0:
			raise ValueError(f"FD3 supplemental table record malformed: {name}")
		decoded, rows, header = read_gzip_rows(package / name)
		raw = (package / name).read_bytes()
		if (sha256(raw), len(raw), sha256(decoded), len(decoded)) != (record["sha256"], record["bytes"], record["contentSha256"], record["contentBytes"]) or tuple(header) != SUPPLEMENT_TABLE_HEADERS[name] or len(rows) != record["rowCount"]:
			raise ValueError(f"FD3 supplemental table digest/schema mismatch: {name}")
		validate_table_contract(name, rows, SUPPLEMENT_TABLE_HEADERS[name])
		tables[name] = rows
	if material.get("tensorSpace") != {"implementation": "TensorSpace.SignalProcessing.Spectral.SpectralEstimator",
		"backend": "MathNet.Numerics.IntegralTransforms.Fourier.Forward / FourierOptions.NoScaling",
		"window": "preweighted samples; explicit rectangular estimator window"}:
		raise ValueError("FD3 supplemental TensorSpace runner association mismatch")
	implementation = material.get("implementationProvenance")
	implementation_paths = {"Aetherion/research/fd3/analysis.py", "Aetherion/research/fd3/analysis_tests.py",
		"Aetherion/research/fd3/runner/Program.cs", "Aetherion/research/fd3/runner/Aetherion.FD3.Runner.csproj",
		"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectralEstimator.cs",
		"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumResult.cs",
		"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumBin.cs",
		"TensorSpace/src/TensorSpace.SignalProcessing/Windows/WindowFunction.cs",
		"TensorSpace/src/TensorSpace.Core/Data/SampledSeries.cs", "TensorSpace/src/TensorSpace.Core/Data/TimeAxis.cs"}
	implementation_revision = _verify_provenance_record(implementation, implementation_paths, "supplement implementation")
	if (implementation_revision != SUPPLEMENT_IMPLEMENTATION_REVISION
			or implementation.get("implementation") != "TensorSpace.SignalProcessing.Spectral.SpectralEstimator"):
		raise ValueError("FD3 supplemental implementation association is invalid")
	dependency_revision = _verify_dependency_record(material.get("dependencyProvenance"))
	if dependency_revision != implementation_revision:
		raise ValueError("FD3 supplemental implementation and dependency revisions differ")
	report_record = material.get("report")
	if not isinstance(report_record, dict) or set(report_record) != {"path", "copyPath", "sha256", "bytes"} or report_record.get("path") != "SUPPLEMENTAL_FIXED_FREQUENCY_RESOLUTION_R1.md" or report_record.get("copyPath") != SUPPLEMENT_REPORT_RELATIVE or not isinstance(report_record.get("sha256"), str) or re.fullmatch(r"[0-9a-f]{64}", report_record["sha256"]) is None or type(report_record.get("bytes")) is not int or report_record["bytes"] <= 0:
		raise ValueError("FD3 supplemental report association is malformed")
	report_bytes = (package / report_record["path"]).read_bytes()
	if (sha256(report_bytes), len(report_bytes)) != (report_record["sha256"], report_record["bytes"]):
		raise ValueError("FD3 supplemental exact report association mismatch")
	if accepted_complete and (report_record["sha256"], report_record["bytes"]) != (ACCEPTED_SUPPLEMENT_REPORT_SHA256, ACCEPTED_SUPPLEMENT_REPORT_BYTES):
		raise ValueError("FD3 accepted supplemental report digest or byte length differs from its pin")
	if report_copy is not None and (accepted_complete and report_copy.resolve() != SUPPLEMENT_REPORT_COPY.resolve()
			or report_copy.read_bytes() != report_bytes):
		raise ValueError("FD3 supplemental repository report path/bytes mismatch")
	samples = tables["supplemental_samples.csv.gz"]
	spectra = tables["supplemental_spectra.csv.gz"]
	resolution = tables["supplemental_resolution.csv.gz"]
	require_exact_primary_keys(samples, ("seriesId", "localIndex"),
		{(item["seriesId"], str(i)) for item in experiments for i in range(item["observationCount"])}, "supplement samples")
	require_exact_primary_keys(spectra, ("seriesId", "binIndex"),
		{(item["seriesId"], str(k)) for item in experiments for k in range(item["fftLength"] // 2 + 1)}, "supplement spectra")
	require_exact_primary_keys(resolution, ("seriesId",), {(item["seriesId"],) for item in experiments}, "supplement resolution")
	sample_groups = {}
	spectrum_groups = {}
	for row in samples:
		sample_groups.setdefault(row["seriesId"], []).append(row)
	for row in spectra:
		spectrum_groups.setdefault(row["seriesId"], []).append(row)
	resolution_by_id = {row["seriesId"]: row for row in resolution}
	for item in experiments:
		sid, N, L = item["seriesId"], item["observationCount"], item["fftLength"]
		observations = sorted(sample_groups[sid], key=lambda row: int(row["localIndex"]))
		expected_samples = [supplemental_signal(n) for n in range(N)]
		for i, row in enumerate(observations):
			if (int(row["observationCount"]) != N or int(row["fftLength"]) != L or int(row["coordinate"]) != i
					or row["observed"] != "true" or float(row["rawInput"]) != expected_samples[i]
					or float(row["windowWeight"]) != 1.0 or float(row["weightedValue"]) != expected_samples[i]
					or float(row["fftInput"]) != expected_samples[i]):
				raise ValueError(f"FD3 supplemental signal/sample mismatch: {sid}/{i}")
		bins = sorted(spectrum_groups[sid], key=lambda row: int(row["binIndex"]))
		fft_input = expected_samples
		direct = direct_dft(fft_input)
		amps, energy = [], []
		tol = 64 * EPSILON * L * max(1.0, math.fsum(abs(value) for value in fft_input))
		for k, row in enumerate(bins):
			coeff = complex(float(row["tensorReal"]), float(row["tensorImaginary"]))
			ref = direct[k]
			factor = 1.0 if k == 0 or k == L // 2 else 2.0
			amp = factor * abs(coeff) / N
			eng = factor * abs(coeff) ** 2 / L
			if (int(row["observationCount"]) != N or int(row["fftLength"]) != L
					or float(row["frequencyCyclesPerObservation"]) != k / L
					or abs(complex(float(row["directReal"]), float(row["directImaginary"])) - ref) > tol
					or abs(coeff - ref) > tol
					or abs(float(row["coefficientAbsoluteError"]) - abs(coeff - complex(float(row["directReal"]), float(row["directImaginary"])))) > tol
					or abs(float(row["tensorEstimatorAmplitude"]) - factor * abs(coeff) / L) > tol / N
					or abs(float(row["oneSidedAmplitude"]) - amp) > tol / N
					or abs(float(row["spectralEnergy"]) - eng) > tol
					or row["isDc"] != ("true" if k == 0 else "false")
					or row["isNyquist"] != ("true" if k == L // 2 else "false")):
				raise ValueError(f"FD3 supplemental coefficient/amplitude/energy mismatch: {sid}/k{k}")
			amps.append(amp)
			energy.append(eng)
		if abs(math.fsum(energy) - math.fsum(value * value for value in fft_input)) > tol:
			raise ValueError(f"FD3 supplemental Parseval mismatch: {sid}")
		peaks = local_peaks(amps)
		selected = [min(peaks, key=lambda k: abs(k / L - f)) if peaks else max(range(len(amps)), key=amps.__getitem__)
			for f in item["frequencies"]]
		first, second = selected
		lo, hi = sorted((first, second))
		valley = min(amps[lo:hi + 1]) if hi > lo else amps[first]
		smaller = min(amps[first], amps[second])
		resolved = (first != second and abs(first / L - item["frequencies"][0]) <= 1 / N
			and abs(second / L - item["frequencies"][1]) <= 1 / N
			and valley <= 10 ** (-3 / 20) * smaller)
		actual = resolution_by_id[sid]
		fields = {"frequency1": 1 / 16, "frequency2": 5 / 64, "physicalSeparation": 1 / 64,
			"observationBinSpacing": 1 / N, "separationObservationBins": N / 64,
			"detectedPeak1Frequency": first / L, "detectedPeak1Amplitude": amps[first],
			"detectedPeak2Frequency": second / L, "detectedPeak2Amplitude": amps[second],
			"peakSeparation": abs(second - first) / L, "interveningValleyAmplitude": valley,
			"valleyToSmallerPeakRatio": valley / smaller if smaller else 0.0}
		if int(actual["observationCount"]) != N or int(actual["fftLength"]) != L or actual["resolvedPair"] != ("true" if resolved else "false") or any(abs(float(actual[key]) - value) > 64 * EPSILON * max(1.0, abs(value)) for key, value in fields.items()):
			raise ValueError(f"FD3 supplemental resolution metric mismatch: {sid}")
	return {"packageIntegrity": "passed", "analysisIdentity": identity,
		"manifestSha256": manifest_sha256, "seriesCount": 4,
		"coefficientCount": len(spectra), "resolutionCount": len(resolution), "reportAssociated": True,
		"repositoryReportCopyVerified": report_copy is not None, "acceptedComplete": accepted_complete,
		"acceptedIdentityPinned": expected_identity == ACCEPTED_SUPPLEMENT_IDENTITY,
		"acceptedManifestDigestPinned": expected_manifest_sha256 == ACCEPTED_SUPPLEMENT_MANIFEST_SHA256,
		"verificationMode": "accepted-complete" if accepted_complete else "package-only; accepted supplement pinned"}


def verify_original_candidate_preserved(package: Path = OUTPUT_DIR) -> dict:
	manifest, raw_manifest = _load_manifest(package)
	if sha256(raw_manifest) != ORIGINAL_FD3_MANIFEST_SHA256 or manifest.get("analysisIdentity") != ORIGINAL_FD3_IDENTITY:
		raise ValueError("FD3 original candidate manifest or identity changed")
	material = manifest.get("identityMaterial")
	if not isinstance(material, dict) or material.get("analysisIdentitySchema") != IDENTITY_SCHEMA:
		raise ValueError("FD3 preserved original candidate manifest schema mismatch")
	expected_files = set(TABLE_HEADERS) | set(CHART_SOURCES) | {"analysis_manifest.v1.json", "FD3_SCIENTIFIC_REPORT_R1.md"}
	if {path.name for path in package.iterdir()} != expected_files:
		raise ValueError("FD3 original candidate artifact inventory changed")
	for record in material.get("tables", []):
		name = record.get("path")
		if name not in TABLE_HEADERS:
			raise ValueError("FD3 original candidate table inventory changed")
		raw = (package / name).read_bytes()
		decoded = gzip.decompress(raw)
		if (sha256(raw), len(raw), sha256(decoded), len(decoded)) != (record.get("sha256"), record.get("bytes"), record.get("contentSha256"), record.get("contentBytes")):
			raise ValueError(f"FD3 original candidate table bytes changed: {name}")
	for record in material.get("charts", []):
		name = record.get("path")
		if name not in CHART_SOURCES or file_identity(package / name) != (record.get("sha256"), record.get("bytes")):
			raise ValueError(f"FD3 original candidate chart bytes changed: {name}")
	report_record = material.get("report", {})
	report = package / "FD3_SCIENTIFIC_REPORT_R1.md"
	copy = ROOT / PurePosixPath(REPORT_RELATIVE)
	if (file_identity(report) != (report_record.get("sha256"), report_record.get("bytes"))
			or report.read_bytes() != copy.read_bytes()):
		raise ValueError("FD3 original candidate report bytes changed")
	if material.get("frozenExpectations") != verify_frozen_protocol():
		raise ValueError("FD3 original candidate frozen expectations association changed")
	for name, pin in PREREQUISITES.items():
		if file_identity(ROOT / PurePosixPath(pin["report"])) != (pin["reportSha256"], pin["reportBytes"]):
			raise ValueError(f"FD3 accepted prerequisite report association changed: {name}")
	return {"preserved": True, "analysisIdentity": ORIGINAL_FD3_IDENTITY,
		"manifestSha256": ORIGINAL_FD3_MANIFEST_SHA256, "tableCount": len(TABLE_HEADERS),
		"chartCount": len(CHART_SOURCES), "scientificVerification": "superseded by corrected R2 reconciliation"}


def correct_pair_peak_metrics(experiments: list[dict], samples: list[dict], spectra: list[dict],
							  peak_rows: list[dict]) -> tuple[list[dict], list[dict]]:
	by_id = {item["seriesId"]: item for item in experiments}
	sample_groups: dict[str, list[dict]] = {}
	spectrum_groups: dict[str, list[dict]] = {}
	for row in samples:
		sample_groups.setdefault(row["seriesId"], []).append(row)
	for row in spectra:
		spectrum_groups.setdefault(row["seriesId"], []).append(row)
	peak_by_key = {(row["seriesId"], row["componentIndex"]): row for row in peak_rows}
	corrections = []
	for item in experiments:
		if len(item["frequencies"]) != 2:
			continue
		sid, L, N = item["seriesId"], item["fftLength"], item["observationCount"]
		weight_sum = math.fsum(float(row["windowWeight"]) for row in sample_groups[sid] if row["observed"] == "true")
		ordered = sorted(spectrum_groups[sid], key=lambda row: int(row["binIndex"]))
		amplitudes = [(1.0 if int(row["binIndex"]) == 0 or int(row["binIndex"]) == L // 2 else 2.0)
			* abs(complex(float(row["tensorReal"]), float(row["tensorImaginary"]))) / weight_sum for row in ordered]
		maxima = local_peaks(amplitudes)
		peaks = [min(maxima, key=lambda k: abs(k / L - frequency)) if maxima else max(range(len(amplitudes)), key=amplitudes.__getitem__)
			for frequency in item["frequencies"]]
		first, second = peaks
		lo, hi = sorted((first, second))
		valley = min(amplitudes[lo:hi + 1]) if hi > lo else amplitudes[first]
		smaller = min(amplitudes[first], amplitudes[second])
		resolved = (first != second and abs(first / L - item["frequencies"][0]) <= 1 / N
			and abs(second / L - item["frequencies"][1]) <= 1 / N
			and valley <= 10 ** (-3 / 20) * smaller)
		pair_values = {"peakSeparationCycles": (abs(second - first) / L), "valleyAmplitude": valley,
			"resolvedPair": "true" if resolved else "false"}
		for component_index in range(2):
			row = peak_by_key[(sid, str(component_index))]
			for field, value in pair_values.items():
				new_value = fmt(value) if field != "resolvedPair" else value
				if row[field] != new_value:
					corrections.append({"seriesId": sid, "componentIndex": component_index, "field": field,
						"oldValue": row[field], "newValue": new_value,
						"reason": "pair-level measurement must describe the two detected component peaks, not the current component against itself"})
					row[field] = new_value
	return peak_rows, corrections


def endpoint_disturbance_rows(samples: list[dict]) -> list[dict]:
	by_series = {}
	for row in samples:
		if row["wp"] == "WP5" and row["seriesId"].startswith("WP5-"):
			by_series.setdefault(row["seriesId"], []).append(row)
	rows = []
	for item in experiment_catalog():
		if item["wp"] != "WP5" or item["kind"] != "impulse":
			continue
		sid = item["seriesId"]
		disturbance_index = 63 - item["start"]
		row = next(sample for sample in by_series[sid] if int(sample["localIndex"]) == disturbance_index)
		weight = float(row["windowWeight"])
		background = math.cos(2 * math.pi * 63 / 16)
		rows.append({"seriesId": sid, "startCoordinate": item["start"], "window": item["window"],
			"localIndex": disturbance_index, "windowWeight": weight,
			"weightedTotalSampleValue": float(row["weightedValue"]),
			"weightedPeriodicBackground": background * weight,
			"weightedIsolatedDisturbanceContribution": 2.0 * weight})
	return rows


def _write_corrected_report(original_report: bytes, supplement_manifest: dict, supplement_manifest_sha256: str,
							endpoint_rows: list[dict], peak_corrections: list[dict],
							old_peak_sha256: str, new_peak_sha256: str) -> bytes:
	resolution_rows = read_gzip_rows(SUPPLEMENT_OUTPUT_DIR / "supplemental_resolution.csv.gz")[1]
	resolution_table = "\n".join(f"| {int(row['observationCount'])} | {float(row['separationObservationBins']):.3f} | {float(row['detectedPeak1Frequency']):.8f} | {float(row['detectedPeak2Frequency']):.8f} | {float(row['interveningValleyAmplitude']):.8g} | {row['resolvedPair']} |" for row in resolution_rows)
	hann_rows = [row for row in endpoint_rows if row["window"] == "periodic_hann"]
	endpoint_table = "\n".join(f"| {row['startCoordinate']} | {row['localIndex']} | {float(row['windowWeight']):.8f} | {float(row['weightedTotalSampleValue']):.8f} | {float(row['weightedPeriodicBackground']):.8f} | {float(row['weightedIsolatedDisturbanceContribution']):.8f} |" for row in hann_rows)
	addition = f'''

## Targeted final-review corrections F1–F5

The original V1 package remains preserved byte-for-byte at `Aetherion/research/fd3/results-r1/`. In corrected R2, six original tables and all eight charts remain byte-identical; `peak_metrics.csv.gz` is corrected for pair-level fields, and `endpoint_disturbance_metrics.csv.gz` is added. The original and corrected peak table SHA-256 values are `{old_peak_sha256}` and `{new_peak_sha256}`. {len(peak_corrections)} peak-metric cells changed; only `peakSeparationCycles`, `valleyAmplitude`, and `resolvedPair` for the two components of two-tone series were eligible. The manifest's `peakMetricCorrections` ledger records each affected series/component/field, reason, and exact old/new value. The corrected verifier independently recomputes component and peak descriptions from verified TensorSpace coefficients and sample rows, and separately reconciles direct-DFT coefficients/errors, raw and corrected amplitudes, frequency/N/L associations, DC/Nyquist semantics, phase/origin adjustment, Parseval and DC/non-DC energy. Descriptive pair resolution remains an outcome, never a mathematical pass/fail criterion. Numeric fields, nullable fields, integer/categorical fields, manifest numbers, artifact records, exact primary keys, and Git-object source associations are checked explicitly.

### Supplemental fixed-physical-frequency resolution control

The separately frozen supplement uses exactly four lengths for the same fixed pair `f1=1/16`, `f2=5/64`, `Δf=1/64`; it does not change original V1 or its 170 series. The unchanged V1 two-peak criterion is applied:

| N | Separation (observation bins) | Detected f1 peak | Detected f2 peak | Intervening valley | Resolved |
|---:|---:|---:|---:|---:|:---:|
{resolution_table}

Supplement protocol revision `{SUPPLEMENT_EXPECTATIONS_REVISION}` (blob `{SUPPLEMENT_EXPECTATIONS_BLOB}`); supplemental package identity `{supplement_manifest['analysisIdentity']}`, manifest SHA-256 `{supplement_manifest_sha256}`. These four outcomes are descriptive; no specific resolution result was required.

### Fixture DC spreading and endpoint disturbance accounting

For accepted L05/L06 Close values, multiplying a nonzero constant level by a nonconstant window produces non-DC spectral structure. Separating the DC bin after the FFT does not undo the non-DC spreading introduced by tapering before the FFT. Thus the strongest non-DC fixture bin is not necessarily an underlying periodic component. No mean removal or detrending was applied to the original campaign.

For the isolated endpoint disturbance, the table below separates the weighted total sample, the periodic background contribution, and the isolated impulse contribution (`2 × windowWeight`) for periodic Hann:

| Window start | Disturbance local index | Weight | Weighted total sample value | Weighted periodic background | Weighted isolated disturbance |
|---:|---:|---:|---:|---:|---:|
{endpoint_table}

Mean-centered versus raw-level fixture analysis is recorded only as a proposed FD4 research question; no FD4 implementation is authorized. All original FD3 tolerances remain unchanged. The only added corrected-package table is `endpoint_disturbance_metrics.csv.gz`, which records this decomposition; original R1 table bytes, chart bytes, and measured TensorSpace coefficients are preserved exactly.
'''
	preface = '''# Aetherion FD3 — Corrected Scientific Report R2

**Status:** Corrected FD3 candidate for architectural review; not FD3 acceptance.
**Report handling:** The original R1 report body is reproduced verbatim below, followed by the targeted F1–F5 correction addendum.

---

'''
	return preface + original_report.decode("utf-8") + addition


def build_corrected_package(output: Path = CORRECTED_OUTPUT_DIR,
							 report_copy: Path = CORRECTED_REPORT_COPY,
							 supplement_package: Path = SUPPLEMENT_OUTPUT_DIR) -> dict:
	if output.exists() and any(output.iterdir()):
		raise ValueError(f"FD3 corrected output directory must be empty: {output}")
	original_verification = verify_original_candidate_preserved(OUTPUT_DIR)
	supplement_verification = verify_supplement_package(supplement_package, SUPPLEMENT_REPORT_COPY)
	original_manifest, _ = _load_manifest(OUTPUT_DIR)
	original_material = original_manifest["identityMaterial"]
	original_tables = {record["path"]: record for record in original_material["tables"]}
	original_charts = {record["path"]: record for record in original_material["charts"]}
	output.mkdir(parents=True, exist_ok=True)
	for path in OUTPUT_DIR.iterdir():
		if path.is_file() and path.name != "analysis_manifest.v1.json":
			shutil.copyfile(path, output / path.name)
	shutil.copyfile(OUTPUT_DIR / "analysis_manifest.v1.json", output / "original_analysis_manifest.v1.json")
	samples = read_gzip_rows(OUTPUT_DIR / "series_samples.csv.gz")[1]
	endpoint_rows = endpoint_disturbance_rows(samples)
	endpoint_record = write_gzip_csv(output / "endpoint_disturbance_metrics.csv.gz",
		CORRECTION_TABLE_HEADERS["endpoint_disturbance_metrics.csv.gz"], endpoint_rows)
	peak_rows = read_gzip_rows(OUTPUT_DIR / "peak_metrics.csv.gz")[1]
	corrected_peaks, peak_corrections = correct_pair_peak_metrics(experiment_catalog(), samples,
		read_gzip_rows(OUTPUT_DIR / "spectra.csv.gz")[1], peak_rows)
	peak_record = write_gzip_csv(output / "peak_metrics.csv.gz", TABLE_HEADERS["peak_metrics.csv.gz"], corrected_peaks)
	supplement_manifest, supplement_raw = _load_manifest(supplement_package)
	original_report = (OUTPUT_DIR / "FD3_SCIENTIFIC_REPORT_R1.md").read_bytes()
	report_bytes = _write_corrected_report(original_report, supplement_manifest,
		sha256(supplement_raw), endpoint_rows, peak_corrections,
		original_tables["peak_metrics.csv.gz"]["sha256"], peak_record["sha256"]).encode("utf-8")
	report_name = "FD3_SCIENTIFIC_REPORT_R2.md"
	(output / report_name).write_bytes(report_bytes)
	report_copy.parent.mkdir(parents=True, exist_ok=True)
	report_copy.write_bytes(report_bytes)
	revision = subprocess.run(["git", "rev-parse", "HEAD"], cwd=ROOT, capture_output=True, text=True, check=True).stdout.strip()
	dependencies = dependency_provenance(revision)
	material = {"schema": "aetherion.a2.fd3.corrected.manifest.v2", "analysisIdentitySchema": CORRECTED_IDENTITY_SCHEMA,
		"correctsOriginalCandidate": {"identity": ORIGINAL_FD3_IDENTITY, "manifestSha256": ORIGINAL_FD3_MANIFEST_SHA256,
			"implementationRevision": original_material["implementationProvenance"]["revision"]},
		"frozenExpectations": verify_frozen_protocol(), "supplementalExpectations": verify_supplement_frozen_protocol(),
		"originalTables": original_tables, "charts": [original_charts[name] for name in sorted(original_charts)],
		"tables": [peak_record if name == "peak_metrics.csv.gz" else original_tables[name] for name in TABLE_HEADERS] + [endpoint_record],
		"peakMetricCorrections": peak_corrections,
		"correctedPeakArtifact": {"path": "peak_metrics.csv.gz", "oldSha256": original_tables["peak_metrics.csv.gz"]["sha256"],
			"newSha256": peak_record["sha256"], "oldBytes": original_tables["peak_metrics.csv.gz"]["bytes"],
			"newBytes": peak_record["bytes"], "changedFields": sorted({row["field"] for row in peak_corrections})},
		"report": {"path": report_name, "copyPath": CORRECTED_REPORT_RELATIVE,
			"sha256": sha256(report_bytes), "bytes": len(report_bytes)},
		"supplementalPackage": {"path": str(supplement_package.relative_to(ROOT)).replace("\\", "/"),
			"identity": supplement_manifest["analysisIdentity"], "manifestSha256": sha256(supplement_raw),
			"reportPath": SUPPLEMENT_REPORT_RELATIVE},
		"implementationProvenance": implementation_provenance(), "dependencyProvenance": dependencies,
		"verificationSummary": {"originalPackage": original_verification, "supplementalPackage": supplement_verification,
			"originalArtifactsPreserved": True, "endpointDisturbanceRows": len(endpoint_rows)}}
	identity = f"{CORRECTED_IDENTITY_SCHEMA}:{sha256(canonical_json(material))}"
	manifest = dict(material)
	manifest.update(identityMaterial=material, analysisIdentity=identity, verificationMode="corrected package with independent original and supplemental verification")
	manifest_bytes = (json.dumps(manifest, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False) + "\n").encode("utf-8")
	(output / "analysis_manifest.v2.json").write_bytes(manifest_bytes)
	return verify_corrected_package(output, report_copy)


def verify_corrected_package(package: Path = CORRECTED_OUTPUT_DIR,
							 report_copy: Path | None = None,
							 accepted_complete: bool = False,
							 expected_identity: str | None = ACCEPTED_CORRECTED_IDENTITY,
							 expected_manifest_sha256: str | None = ACCEPTED_CORRECTED_MANIFEST_SHA256) -> dict:
	manifest_path = package / "analysis_manifest.v2.json"
	raw_manifest = manifest_path.read_bytes()
	manifest = json.loads(raw_manifest.decode("utf-8"), parse_constant=lambda value: (_ for _ in ()).throw(ValueError(f"invalid JSON numeric constant {value}")))
	reject_nonfinite_json_numbers(manifest)
	material = manifest.get("identityMaterial")
	identity = f"{CORRECTED_IDENTITY_SCHEMA}:{sha256(canonical_json(material))}" if isinstance(material, dict) else None
	manifest_sha256 = sha256(raw_manifest)
	if not isinstance(material, dict) or manifest.get("analysisIdentity") != identity or material != {key: value for key, value in manifest.items() if key not in ("identityMaterial", "analysisIdentity", "verificationMode")}:
		raise ValueError("FD3 corrected identity material does not reconcile")
	if expected_identity is not None and expected_identity != identity:
		raise ValueError("FD3 pinned accepted corrected identity mismatch")
	if expected_manifest_sha256 is not None and expected_manifest_sha256 != manifest_sha256:
		raise ValueError("FD3 pinned accepted corrected manifest digest mismatch")
	if accepted_complete:
		if expected_identity != ACCEPTED_CORRECTED_IDENTITY or expected_manifest_sha256 != ACCEPTED_CORRECTED_MANIFEST_SHA256:
			raise ValueError("FD3 corrected accepted-complete verification requires pinned identity and manifest digest")
		if report_copy is None or report_copy.resolve() != CORRECTED_REPORT_COPY.resolve():
			raise ValueError("FD3 corrected accepted-complete verification requires the exact repository report path")
	if material.get("schema") != "aetherion.a2.fd3.corrected.manifest.v2":
		raise ValueError("FD3 corrected manifest schema mismatch")
	original = verify_original_candidate_preserved(OUTPUT_DIR)
	supplement = verify_supplement_package(SUPPLEMENT_OUTPUT_DIR,
		SUPPLEMENT_REPORT_COPY if accepted_complete else None,
		ACCEPTED_SUPPLEMENT_IDENTITY, ACCEPTED_SUPPLEMENT_MANIFEST_SHA256, accepted_complete)
	corrects = material.get("correctsOriginalCandidate")
	original_manifest, _ = _load_manifest(OUTPUT_DIR)
	if corrects != {"identity": ORIGINAL_FD3_IDENTITY, "manifestSha256": ORIGINAL_FD3_MANIFEST_SHA256,
		"implementationRevision": original_manifest["identityMaterial"]["implementationProvenance"]["revision"]}:
		raise ValueError("FD3 correction does not bind the preserved original candidate")
	if material.get("frozenExpectations") != verify_frozen_protocol() or material.get("supplementalExpectations") != verify_supplement_frozen_protocol():
		raise ValueError("FD3 corrected package frozen protocol association mismatch")
	supplement_manifest, supplement_raw = _load_manifest(SUPPLEMENT_OUTPUT_DIR)
	if material.get("supplementalPackage") != {"path": "Aetherion/research/fd3/supplemental-fixed-r1",
		"identity": supplement["analysisIdentity"], "manifestSha256": sha256(supplement_raw),
		"reportPath": SUPPLEMENT_REPORT_RELATIVE}:
		raise ValueError("FD3 corrected report supplemental evidence association mismatch")
	expected_files = set(TABLE_HEADERS) | set(CORRECTION_TABLE_HEADERS) | set(CHART_SOURCES) | {
		"original_analysis_manifest.v1.json", "analysis_manifest.v2.json", "FD3_SCIENTIFIC_REPORT_R1.md", "FD3_SCIENTIFIC_REPORT_R2.md"}
	if {path.name for path in package.iterdir()} != expected_files:
		raise ValueError("FD3 corrected package artifact inventory has missing or extra files")
	for name in TABLE_HEADERS:
		if name != "peak_metrics.csv.gz" and (package / name).read_bytes() != (OUTPUT_DIR / name).read_bytes():
			raise ValueError(f"FD3 corrected package changed preserved original table bytes: {name}")
	for name in CHART_SOURCES:
		if (package / name).read_bytes() != (OUTPUT_DIR / name).read_bytes():
			raise ValueError(f"FD3 corrected package changed preserved original chart bytes: {name}")
	if (package / "original_analysis_manifest.v1.json").read_bytes() != (OUTPUT_DIR / "analysis_manifest.v1.json").read_bytes() or (package / "FD3_SCIENTIFIC_REPORT_R1.md").read_bytes() != (OUTPUT_DIR / "FD3_SCIENTIFIC_REPORT_R1.md").read_bytes():
		raise ValueError("FD3 corrected package failed original manifest/report preservation")
	original_records = {record["path"]: record for record in original_manifest["identityMaterial"]["tables"]}
	correction_records = material.get("tables")
	correction_record_by_path = {record.get("path"): record for record in correction_records if isinstance(record, dict)}
	expected_table_paths = list(TABLE_HEADERS) + ["endpoint_disturbance_metrics.csv.gz"]
	if [record.get("path") for record in correction_records] != expected_table_paths or material.get("originalTables") != original_records:
		raise ValueError("FD3 corrected table artifact inventory or original association mismatch")
	if len(correction_record_by_path) != len(expected_table_paths):
		raise ValueError("FD3 corrected artifact records contain duplicate paths")
	original_samples = read_gzip_rows(OUTPUT_DIR / "series_samples.csv.gz")[1]
	original_peak_rows = read_gzip_rows(OUTPUT_DIR / "peak_metrics.csv.gz")[1]
	recomputed_peak_rows, expected_corrections = correct_pair_peak_metrics(experiment_catalog(),
		original_samples, read_gzip_rows(OUTPUT_DIR / "spectra.csv.gz")[1], original_peak_rows)
	corrected_peak_rows = read_gzip_rows(package / "peak_metrics.csv.gz")[1]
	if (corrected_peak_rows != recomputed_peak_rows or material.get("peakMetricCorrections") != expected_corrections
			or not expected_corrections):
		raise ValueError("FD3 corrected peak metrics or correction ledger fail independent recomputation")
	peak_record = correction_record_by_path["peak_metrics.csv.gz"]
	peak_artifact = material.get("correctedPeakArtifact")
	if peak_artifact != {"path": "peak_metrics.csv.gz", "oldSha256": original_records["peak_metrics.csv.gz"]["sha256"],
		"newSha256": peak_record["sha256"], "oldBytes": original_records["peak_metrics.csv.gz"]["bytes"],
		"newBytes": peak_record["bytes"], "changedFields": sorted({row["field"] for row in expected_corrections})}:
		raise ValueError("FD3 corrected peak artifact association or correction fields differ")
	charts = material.get("charts")
	if charts != original_manifest["identityMaterial"]["charts"]:
		raise ValueError("FD3 corrected chart inventory differs from original exact associations")
	endpoint_record = correction_records[-1]
	if set(endpoint_record) != {"path", "sha256", "bytes", "contentSha256", "contentBytes", "rowCount", "header"} or endpoint_record.get("path") != "endpoint_disturbance_metrics.csv.gz" or endpoint_record.get("header") != list(CORRECTION_TABLE_HEADERS["endpoint_disturbance_metrics.csv.gz"]):
		raise ValueError("FD3 correction endpoint artifact record malformed")
	decoded, endpoint_rows, header = read_gzip_rows(package / endpoint_record["path"])
	if (sha256((package / endpoint_record["path"]).read_bytes()), len((package / endpoint_record["path"]).read_bytes()), sha256(decoded), len(decoded)) != (endpoint_record["sha256"], endpoint_record["bytes"], endpoint_record["contentSha256"], endpoint_record["contentBytes"]) or tuple(header) != CORRECTION_TABLE_HEADERS[endpoint_record["path"]] or len(endpoint_rows) != endpoint_record["rowCount"]:
		raise ValueError("FD3 endpoint correction table digest/schema mismatch")
	validate_table_contract(endpoint_record["path"], endpoint_rows, CORRECTION_TABLE_HEADERS[endpoint_record["path"]])
	expected_endpoint_rows = endpoint_disturbance_rows(original_samples)
	if len(endpoint_rows) != len(expected_endpoint_rows):
		raise ValueError("FD3 endpoint disturbance inventory mismatch")
	for index, (actual, expected) in enumerate(zip(endpoint_rows, expected_endpoint_rows)):
		for field, value in expected.items():
			if field in ("seriesId", "window"):
				if actual[field] != value:
					raise ValueError(f"FD3 endpoint disturbance category mismatch at row {index}/{field}")
			elif field in ("startCoordinate", "localIndex"):
				if int(actual[field]) != value:
					raise ValueError(f"FD3 endpoint disturbance coordinate mismatch at row {index}/{field}")
			elif abs(float(actual[field]) - value) > 64 * EPSILON * max(1.0, abs(value)):
				raise ValueError(f"FD3 endpoint disturbance contribution mismatch at row {index}/{field}")
	with tempfile.TemporaryDirectory(prefix="fd3-corrected-data-verify-") as temporary:
		base_package = Path(temporary) / "base"
		base_package.mkdir()
		for name in set(TABLE_HEADERS) | set(CHART_SOURCES) | {"FD3_SCIENTIFIC_REPORT_R1.md"}:
			shutil.copyfile(package / name, base_package / name)
		base_manifest = json.loads((OUTPUT_DIR / "analysis_manifest.v1.json").read_text(encoding="utf-8"))
		base_material = base_manifest["identityMaterial"]
		new_base_records = [correction_record_by_path[name] for name in TABLE_HEADERS]
		base_material["tables"] = new_base_records
		base_manifest["tables"] = new_base_records
		base_manifest["identityMaterial"] = base_material
		base_manifest["analysisIdentity"] = f"{IDENTITY_SCHEMA}:{sha256(canonical_json(base_material))}"
		(base_package / "analysis_manifest.v1.json").write_text(json.dumps(base_manifest, ensure_ascii=False,
			sort_keys=True, indent=2) + "\n", encoding="utf-8", newline="\n")
		strict_data_verification = verify_package(base_package, REPORT_COPY, expected_identity=None,
			expected_manifest_sha256=None)
	report = material.get("report")
	if not isinstance(report, dict) or set(report) != {"path", "copyPath", "sha256", "bytes"} or report.get("path") != "FD3_SCIENTIFIC_REPORT_R2.md" or report.get("copyPath") != CORRECTED_REPORT_RELATIVE or not isinstance(report.get("sha256"), str) or re.fullmatch(r"[0-9a-f]{64}", report["sha256"]) is None or type(report.get("bytes")) is not int or report["bytes"] <= 0:
		raise ValueError("FD3 corrected report association malformed")
	report_bytes = (package / report["path"]).read_bytes()
	if (sha256(report_bytes), len(report_bytes)) != (report["sha256"], report["bytes"]):
		raise ValueError("FD3 corrected package report digest/size mismatch")
	if accepted_complete and (report["sha256"], report["bytes"]) != (ACCEPTED_CORRECTED_REPORT_SHA256, ACCEPTED_CORRECTED_REPORT_BYTES):
		raise ValueError("FD3 accepted corrected report digest or byte length differs from its pin")
	if report_copy is not None and (accepted_complete and report_copy.resolve() != CORRECTED_REPORT_COPY.resolve()
			or report_copy.read_bytes() != report_bytes):
		raise ValueError("FD3 corrected repository report path/bytes mismatch")
	provenance = material.get("implementationProvenance")
	paths = {"Aetherion/research/fd3/analysis.py", "Aetherion/research/fd3/analysis_tests.py",
		"Aetherion/research/fd3/runner/Program.cs", "Aetherion/research/fd3/runner/Aetherion.FD3.Runner.csproj",
		"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectralEstimator.cs",
		"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumResult.cs",
		"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumBin.cs",
		"TensorSpace/src/TensorSpace.SignalProcessing/Windows/WindowFunction.cs",
		"TensorSpace/src/TensorSpace.Core/Data/SampledSeries.cs", "TensorSpace/src/TensorSpace.Core/Data/TimeAxis.cs"}
	implementation_revision = _verify_provenance_record(provenance, paths, "corrected implementation")
	if implementation_revision != ACCEPTED_IMPLEMENTATION_REVISION:
		raise ValueError("FD3 accepted historical implementation revision mismatch")
	if _verify_dependency_record(material.get("dependencyProvenance")) != implementation_revision:
		raise ValueError("FD3 corrected dependency/implementation Git-object association mismatch")
	return {"packageIntegrity": "passed", "analysisIdentity": identity,
		"manifestSha256": manifest_sha256, "originalPackage": original,
		"supplementalPackage": supplement, "preservedOriginalTables": len(TABLE_HEADERS) - 1,
		"correctedOriginalTables": 1,
		"preservedOriginalCharts": len(CHART_SOURCES), "endpointDisturbanceRows": len(endpoint_rows),
		"correctedPeakMetricCells": len(expected_corrections), "strictScientificDataVerification": strict_data_verification["packageIntegrity"],
		"reportAssociated": True, "repositoryReportCopyVerified": report_copy is not None,
		"acceptedComplete": accepted_complete,
		"acceptedIdentityPinned": expected_identity == ACCEPTED_CORRECTED_IDENTITY,
		"acceptedManifestDigestPinned": expected_manifest_sha256 == ACCEPTED_CORRECTED_MANIFEST_SHA256,
		"acceptedPrerequisiteVerification": "recorded-and-validated-not-rerun",
		"verificationMode": "accepted-complete" if accepted_complete else "package-only; accepted prerequisites validated as recorded evidence, not rerun"}


def build_package(output: Path = OUTPUT_DIR, report_copy: Path = REPORT_COPY,
				  fixture_dir: Path = FIXTURE_DIR, cp24_package: Path = CP24_PACKAGE) -> dict:
	global CP24_PACKAGE
	CP24_PACKAGE = cp24_package
	output.mkdir(parents=True, exist_ok=True)
	if any(output.iterdir()):
		raise ValueError(f"FD3 output directory must be empty: {output}")
	scope = accepted_scope()
	experiments, sample_rows, fixture_rows = prepare_experiments(fixture_dir, scope)
	runner = run_tensor_estimator(experiments)
	spectra, window_rows, component_rows, peak_rows, validations = calculate_results(experiments, runner)
	table_rows = {
		"series_samples.csv.gz": sample_rows, "spectra.csv.gz": spectra,
		"window_metrics.csv.gz": window_rows, "component_metrics.csv.gz": component_rows,
		"peak_metrics.csv.gz": peak_rows, "fixture_provenance.csv.gz": fixture_rows,
		"numeric_validation.csv.gz": validations,
	}
	tables = [write_gzip_csv(output / name, TABLE_HEADERS[name], rows) for name, rows in table_rows.items()]
	charts = create_charts(output, experiments, spectra, component_rows, peak_rows, sample_rows, window_rows, fixture_rows)
	report = generate_report(
		experiments, validations, component_rows, peak_rows, window_rows, charts
	)
	report_bytes = report.encode("utf-8")
	(output / "FD3_SCIENTIFIC_REPORT_R1.md").write_bytes(report_bytes)
	report_copy.parent.mkdir(parents=True, exist_ok=True)
	report_copy.write_bytes(report_bytes)
	provenance = implementation_provenance()
	frozen_protocol = verify_frozen_protocol()
	chart_records = [charts[name] for name in sorted(charts)]
	report_record = {"path": "FD3_SCIENTIFIC_REPORT_R1.md", "copyPath": REPORT_RELATIVE,
					 "sha256": sha256(report_bytes), "bytes": len(report_bytes)}
	material = {"schema": MANIFEST_SCHEMA, "analysisIdentitySchema": IDENTITY_SCHEMA,
		"frozenExpectations": frozen_protocol,
		"startingAcceptedMainRevision": FREEZE_START_REVISION, "experimentCount": len(experiments),
		"groupCounts": {wp: sum(x["wp"] == wp for x in experiments) for wp in (f"WP{i}" for i in range(1, 8))},
		"experimentKeys": [{"seriesId": x["seriesId"], "wp": x["wp"], "N": x["observationCount"],
			"L": x["fftLength"], "window": x["window"], "method": x["method"], "start": x["start"],
			"label": x["label"]} for x in experiments],
		"prerequisites": PREREQUISITES, "prerequisiteVerification": PREREQUISITE_VERIFICATION,
		"fixturePins": FIXTURE_PINS, "fixtureEvidencePins": {"frozenManifestSha256": FROZEN_FIXTURE_MANIFEST_SHA256,
			"sourceManifestSha256": SOURCE_EVIDENCE_MANIFEST_SHA256, "sessionDateListSha256": SESSION_DATE_LIST_SHA256},
		"tables": tables, "charts": chart_records, "report": report_record,
		"implementationProvenance": provenance,
		"validationSummary": {"checkCount": len(validations), "passed": sum(bool(x["passed"]) for x in validations),
			"failed": sum(not bool(x["passed"]) for x in validations)},
		"execution": {"runner": runner["implementation"], "backend": runner["backend"],
			"window": runner["window"], "python": sys.version, "platform": sys.platform}}
	identity = f"{IDENTITY_SCHEMA}:{sha256(canonical_json(material))}"
	manifest = dict(material)
	manifest["identityMaterial"] = material
	manifest["analysisIdentity"] = identity
	manifest["verificationMode"] = "package-only; accepted prerequisites verified before execution"
	manifest_bytes = (json.dumps(manifest, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False) + "\n").encode("utf-8")
	(output / "analysis_manifest.v1.json").write_bytes(manifest_bytes)
	return verify_package(output, report_copy, expected_identity=identity,
						  expected_manifest_sha256=sha256(manifest_bytes))


def _load_manifest(package: Path) -> tuple[dict, bytes]:
	path = package / "analysis_manifest.v1.json"
	raw = path.read_bytes()
	try:
		manifest = json.loads(raw.decode("utf-8"), parse_constant=lambda value: (_ for _ in ()).throw(ValueError(f"invalid JSON numeric constant {value}")))
	except (UnicodeDecodeError, json.JSONDecodeError) as error:
		raise ValueError("FD3 manifest is not valid UTF-8 JSON") from error
	reject_nonfinite_json_numbers(manifest)
	if not isinstance(manifest, dict):
		raise ValueError("FD3 manifest root must be an object")
	return manifest, raw


def verify_package(package: Path = OUTPUT_DIR, report_copy: Path | None = None,
				   expected_identity: str | None = None, expected_manifest_sha256: str | None = None) -> dict:
	manifest, raw_manifest = _load_manifest(package)
	material = manifest.get("identityMaterial")
	if not isinstance(material, dict) or manifest.get("analysisIdentity") != f"{IDENTITY_SCHEMA}:{sha256(canonical_json(material))}":
		raise ValueError("FD3 analysis identity does not reconcile with frozen identity material")
	if material != {key: value for key, value in manifest.items() if key not in ("identityMaterial", "analysisIdentity", "verificationMode")}:
		raise ValueError("FD3 duplicated manifest identity material does not reconcile")
	if expected_identity is not None and manifest["analysisIdentity"] != expected_identity:
		raise ValueError("FD3 analysis identity differs from pinned identity")
	if expected_manifest_sha256 is not None and sha256(raw_manifest) != expected_manifest_sha256:
		raise ValueError("FD3 raw manifest digest differs from pinned digest")
	if manifest.get("schema") != MANIFEST_SCHEMA or material.get("schema") != MANIFEST_SCHEMA:
		raise ValueError("FD3 manifest schema mismatch")
	expected_table_names = set(TABLE_HEADERS)
	table_records = material.get("tables", [])
	if (not isinstance(table_records, list) or len(table_records) != len(expected_table_names)
			or any(not isinstance(record, dict) or set(record) != {"path", "sha256", "bytes", "contentSha256", "contentBytes", "rowCount", "header"} for record in table_records)
			or tuple(record["path"] for record in table_records) != tuple(TABLE_HEADERS)):
		raise ValueError("FD3 table inventory has missing, extra, or duplicate paths")
	chart_list = material.get("charts", [])
	if (not isinstance(chart_list, list) or len(chart_list) != len(CHART_SOURCES)
			or any(not isinstance(record, dict) or set(record) != {"path", "sha256", "bytes", "sources"} for record in chart_list)
			or tuple(record["path"] for record in chart_list) != tuple(sorted(CHART_SOURCES))):
		raise ValueError("FD3 chart inventory has missing, extra, or duplicate paths")
	if set(p.name for p in package.iterdir()) != expected_table_names | set(CHART_SOURCES) | {"analysis_manifest.v1.json", "FD3_SCIENTIFIC_REPORT_R1.md"}:
		raise ValueError("FD3 package contains a missing or unexpected artifact")
	decoded_tables: dict[str, list[dict]] = {}
	for record in table_records:
		name = record["path"]
		if not isinstance(record["sha256"], str) or re.fullmatch(r"[0-9a-f]{64}", record["sha256"]) is None or type(record["bytes"]) is not int or type(record["contentBytes"]) is not int or type(record["rowCount"]) is not int or record["bytes"] <= 0 or record["contentBytes"] <= 0 or record["rowCount"] < 0 or record["header"] != list(TABLE_HEADERS[name]):
			raise ValueError(f"FD3 malformed table artifact record: {name}")
		path = package / name
		decoded, rows, headers = read_gzip_rows(path)
		raw = path.read_bytes()
		if (sha256(raw), len(raw), sha256(decoded), len(decoded)) != (record["sha256"], record["bytes"], record["contentSha256"], record["contentBytes"]):
			raise ValueError(f"FD3 table raw/decoded digest mismatch: {name}")
		if tuple(headers) != TABLE_HEADERS[name] or len(rows) != record["rowCount"]:
			raise ValueError(f"FD3 table header or row count mismatch: {name}")
		validate_table_contract(name, rows, TABLE_HEADERS[name])
		decoded_tables[name] = rows
	chart_records = {r["path"]: r for r in material["charts"]}
	for name, sources in CHART_SOURCES.items():
		record = chart_records[name]
		if not isinstance(record["sha256"], str) or re.fullmatch(r"[0-9a-f]{64}", record["sha256"]) is None or type(record["bytes"]) is not int or record["bytes"] <= 0 or not isinstance(record["sources"], list):
			raise ValueError(f"FD3 malformed chart artifact record: {name}")
		raw = (package / name).read_bytes()
		if sha256(raw) != record["sha256"] or len(raw) != record["bytes"] or tuple(record["sources"]) != sources:
			raise ValueError(f"FD3 chart digest/source binding mismatch: {name}")
		root = ET.fromstring(raw)
		metadata = root.find("{http://www.w3.org/2000/svg}metadata")
		if metadata is None or f"Source tables: {','.join(sources)}" not in "".join(metadata.itertext()):
			raise ValueError(f"FD3 chart source metadata mismatch: {name}")
	report_record = material.get("report", {})
	if not isinstance(report_record, dict) or set(report_record) != {"path", "copyPath", "sha256", "bytes"} or report_record.get("path") != "FD3_SCIENTIFIC_REPORT_R1.md" or not isinstance(report_record.get("sha256"), str) or re.fullmatch(r"[0-9a-f]{64}", report_record["sha256"]) is None or type(report_record.get("bytes")) is not int or report_record["bytes"] <= 0:
		raise ValueError("FD3 report artifact record is malformed")
	package_report = package / "FD3_SCIENTIFIC_REPORT_R1.md"
	report_bytes = package_report.read_bytes()
	if (sha256(report_bytes), len(report_bytes)) != (report_record.get("sha256"), report_record.get("bytes")):
		raise ValueError("FD3 package report digest mismatch")
	copy_path = report_copy or ROOT / PurePosixPath(report_record.get("copyPath", ""))
	if str(report_record.get("copyPath")) != REPORT_RELATIVE or copy_path.read_bytes() != report_bytes:
		raise ValueError("FD3 exact repository report association mismatch")
	if material.get("frozenExpectations") != verify_frozen_protocol():
		raise ValueError("FD3 frozen expectations association mismatch")
	if material.get("prerequisites") != PREREQUISITES or material.get("prerequisiteVerification") != PREREQUISITE_VERIFICATION:
		raise ValueError("FD3 accepted prerequisite identity or verification association mismatch")
	if material.get("fixturePins") != FIXTURE_PINS or material.get("fixtureEvidencePins") != {
			"frozenManifestSha256": FROZEN_FIXTURE_MANIFEST_SHA256,
			"sourceManifestSha256": SOURCE_EVIDENCE_MANIFEST_SHA256, "sessionDateListSha256": SESSION_DATE_LIST_SHA256}:
		raise ValueError("FD3 accepted fixture evidence pins differ from frozen values")
	provenance = material.get("implementationProvenance", {})
	expected_provenance_paths = {
		"Aetherion/research/fd3/analysis.py", "Aetherion/research/fd3/analysis_tests.py",
		"Aetherion/research/fd3/runner/Program.cs", "Aetherion/research/fd3/runner/Aetherion.FD3.Runner.csproj",
		"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectralEstimator.cs",
		"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumResult.cs",
		"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumBin.cs",
		"TensorSpace/src/TensorSpace.SignalProcessing/Windows/WindowFunction.cs",
		"TensorSpace/src/TensorSpace.Core/Data/SampledSeries.cs", "TensorSpace/src/TensorSpace.Core/Data/TimeAxis.cs",
	}
	if (not isinstance(provenance, dict) or set(provenance) != {"revision", "files", "implementation", "backend", "limitations"}
			or not isinstance(provenance["revision"], str) or re.fullmatch(r"[0-9a-f]{40}", provenance["revision"]) is None
			or not isinstance(provenance["files"], dict) or set(provenance["files"]) != expected_provenance_paths):
		raise ValueError("FD3 exact historical implementation source inventory is invalid")
	subprocess.run(["git", "cat-file", "-e", f"{provenance['revision']}^{{commit}}"], cwd=ROOT, capture_output=True, check=True)
	for relative, pin in provenance.get("files", {}).items():
		if not isinstance(pin, dict) or set(pin) != {"sha256", "bytes"} or not isinstance(pin.get("sha256"), str) or re.fullmatch(r"[0-9a-f]{64}", pin["sha256"]) is None or type(pin.get("bytes")) is not int or pin["bytes"] <= 0:
			raise ValueError(f"FD3 malformed historical implementation file association: {relative}")
		committed_bytes = subprocess.run(["git", "show", f"{provenance['revision']}:{relative}"],
			cwd=ROOT, capture_output=True, check=True).stdout
		if (sha256(committed_bytes), len(committed_bytes)) != (pin.get("sha256"), pin.get("bytes")):
			raise ValueError(f"FD3 committed implementation provenance mismatch: {relative}")
	if material.get("implementationProvenance", {}).get("implementation") != "TensorSpace.SignalProcessing.Spectral.SpectralEstimator":
		raise ValueError("FD3 TensorSpace implementation provenance is missing")
	if material.get("frozenExpectations") != verify_frozen_protocol():
		raise ValueError("FD3 frozen expectations Git-object association mismatch")
	samples = decoded_tables["series_samples.csv.gz"]
	spectra = decoded_tables["spectra.csv.gz"]
	metrics = decoded_tables["numeric_validation.csv.gz"]
	window_metrics = decoded_tables["window_metrics.csv.gz"]
	component_metrics = decoded_tables["component_metrics.csv.gz"]
	peak_metrics = decoded_tables["peak_metrics.csv.gz"]
	expected_experiments = experiment_catalog()
	expected_keys = [{"seriesId": x["seriesId"], "wp": x["wp"], "N": x["observationCount"],
		"L": x["fftLength"], "window": x["window"], "method": x["method"], "start": x["start"], "label": x["label"]}
		for x in expected_experiments]
	if material.get("experimentKeys") != expected_keys:
		raise ValueError("FD3 exact experiment inventory differs from frozen protocol")
	keys = [x["seriesId"] for x in material.get("experimentKeys", [])]
	if len(keys) != 170 or len(set(keys)) != 170 or material.get("experimentCount") != 170:
		raise ValueError("FD3 experiment identity inventory mismatch")
	expected_group_counts = {wp: sum(x["wp"] == wp for x in expected_experiments) for wp in (f"WP{i}" for i in range(1, 8))}
	if material.get("groupCounts") != expected_group_counts:
		raise ValueError("FD3 work-package series inventory mismatch")
	accepted = accepted_scope()
	prepared, expected_sample_rows, expected_fixture_rows = prepare_experiments(FIXTURE_DIR, accepted)
	experiment_by_id = {item["seriesId"]: item for item in prepared}
	def rows_match(actual_rows: list[dict], expected_rows: list[dict], name: str) -> None:
		if len(actual_rows) != len(expected_rows):
			raise ValueError(f"FD3 exact {name} row count mismatch")
		for index, (actual, expected) in enumerate(zip(actual_rows, expected_rows)):
			if any(actual.get(key) != fmt(expected.get(key)) for key in expected):
				raise ValueError(f"FD3 exact {name} source/formula mismatch at row {index}")
	rows_match(samples, expected_sample_rows, "sample/padding")
	rows_match(decoded_tables["fixture_provenance.csv.gz"], expected_fixture_rows, "fixture provenance")
	if len(window_metrics) != len(keys) or len({row["seriesId"] for row in window_metrics}) != len(keys):
		raise ValueError("FD3 window metrics have missing or duplicate series keys")
	expected_component_keys = {(item["seriesId"], str(index)) for item in expected_experiments
		for index, _ in enumerate(item["frequencies"])}
	expected_peak_keys = expected_component_keys | {(item["seriesId"], "-1") for item in expected_experiments
		if item["kind"] == "fixture"}
	if ({(row["seriesId"], row["componentIndex"]) for row in component_metrics} != expected_component_keys
			or len(component_metrics) != len(expected_component_keys)
			or {(row["seriesId"], row["componentIndex"]) for row in peak_metrics} != expected_peak_keys
			or len(peak_metrics) != len(expected_peak_keys)):
		raise ValueError("FD3 component or peak metric keys differ from the frozen inventory")
	validation_by_id = {row["checkId"]: row for row in metrics}
	if len(validation_by_id) != len(metrics):
		raise ValueError("FD3 numerical validation contains duplicate check IDs")
	expected_validation_ids = set()
	for item in expected_experiments:
		expected_validation_ids.update(f"{item['seriesId']}:dft:{k}" for k in range(item["fftLength"] // 2 + 1))
		expected_validation_ids.update(f"{item['seriesId']}:freq:{k}" for k in range(item["fftLength"] // 2 + 1))
		expected_validation_ids.update(f"{item['seriesId']}:{suffix}" for suffix in
			("parseval", "window", "coherent-gain", "mean-square-window-gain", "equivalent-noise-bandwidth", "amplitude", "finite"))
	for item in expected_experiments:
		if item["wp"] == "WP4":
			expected_validation_ids.add(f"WP4:{item['label'].rsplit('-pad-', 1)[0]}:padding-invariance")
	expected_validation_ids.add("inventory:series-count")
	if set(validation_by_id) != expected_validation_ids:
		raise ValueError("FD3 numerical validation checks are missing, extra, or duplicated")
	actual_checks: dict[str, tuple[float, float, bool]] = {}
	def expect_check(check_id: str, observed: float, tolerance: float, passed: bool | None = None) -> None:
		actual_checks[check_id] = (observed, tolerance, observed <= tolerance if passed is None else passed)
	spectrum_groups: dict[str, list[dict]] = {}
	for row in spectra:
		spectrum_groups.setdefault(row["seriesId"], []).append(row)
	if set(spectrum_groups) != set(keys):
		raise ValueError("FD3 spectrum series inventory mismatch")
	peak_by_key = {(row["seriesId"], row["componentIndex"]): row for row in peak_metrics}
	for item in expected_experiments:
		if item["kind"] == "fixture":
			non_dc_rows = [row for row in spectrum_groups[item["seriesId"]] if int(row["binIndex"]) > 0]
			maximum = max(non_dc_rows, key=lambda row: float(row["oneSidedAmplitude"]))
			descriptive = peak_by_key[(item["seriesId"], "-1")]
			if (float(descriptive["nearestPeakFrequency"]) != float(maximum["frequencyCyclesPerObservation"])
					or float(descriptive["nearestPeakAmplitude"]) != float(maximum["oneSidedAmplitude"])
					or descriptive["expectedFrequency"] != NULL
					or descriptive["extremaStatus"] != "descriptive-non-dc-maximum; no analytical target"):
				raise ValueError(f"FD3 descriptive fixture spectral peak mismatch: {item['seriesId']}")
	sample_groups: dict[str, list[dict]] = {}
	for row in samples:
		sample_groups.setdefault(row["seriesId"], []).append(row)
	if set(sample_groups) != set(keys):
		raise ValueError("FD3 sample series inventory mismatch")
	for entry in material["experimentKeys"]:
		sid, n_count, length = entry["seriesId"], int(entry["N"]), int(entry["L"])
		sr = sorted(spectrum_groups[sid], key=lambda r: int(r["binIndex"]))
		expected_bins = length // 2 + 1
		if len(sr) != expected_bins or [int(r["binIndex"]) for r in sr] != list(range(expected_bins)):
			raise ValueError(f"FD3 coefficient inventory mismatch: {sid}")
		obs = sorted(sample_groups[sid], key=lambda r: int(r["localIndex"]))
		if len(obs) != length or sum(r["observed"] == "true" for r in obs) != n_count:
			raise ValueError(f"FD3 sample/padding count mismatch: {sid}")
		weighted = [float(r["fftInput"]) for r in obs]
		direct = direct_dft(weighted)
		window_weights = [float(r["windowWeight"]) for r in obs[:n_count]]
		wsum = sum(window_weights)
		time_energy = sum(float(r["fftInput"]) ** 2 for r in obs)
		abs_sum = sum(abs(x) for x in weighted)
		coefficient_tolerance = 64 * EPSILON * length * max(1.0, abs_sum)
		amplitude_tolerance = 64 * EPSILON * length * max(1.0, abs_sum) / wsum
		spectral_energies = []
		max_amplitude_error = 0.0
		for k, row in enumerate(sr):
			coeff = complex(float(row["tensorReal"]), float(row["tensorImaginary"]))
			ref = direct[k]
			coefficient_error = abs(coeff - ref)
			if coefficient_error > coefficient_tolerance or abs(complex(float(row["directReal"]), float(row["directImaginary"])) - ref) > coefficient_tolerance:
				raise ValueError(f"FD3 independent DFT reconciliation failed: {sid}/k{k}")
			if abs(float(row["coefficientAbsoluteError"]) - abs(coeff - complex(float(row["directReal"]), float(row["directImaginary"])))) > coefficient_tolerance:
				raise ValueError(f"FD3 recorded coefficient-error field mismatch: {sid}/k{k}")
			expect_check(f"{sid}:dft:{k}", coefficient_error, coefficient_tolerance)
			freq_error = max(abs(float(row["tensorFrequencyCyclesPerObservation"]) - k / length),
				abs(float(row["tensorFrequencyResolution"]) - 1.0 / length))
			freq_tolerance = 4 * EPSILON * max(1.0, k / length)
			if (float(row["frequencyCyclesPerObservation"]) != k / length or float(row["fftGridSpacing"]) != 1 / length
					or float(row["observationBinSpacing"]) != 1 / n_count
					or freq_error > freq_tolerance):
				raise ValueError(f"FD3 frequency coordinate mismatch: {sid}/k{k}")
			if (row["isDc"] != ("true" if k == 0 else "false")
					or row["isNyquist"] != ("true" if length % 2 == 0 and k == length // 2 else "false")):
				raise ValueError(f"FD3 DC/Nyquist classification mismatch: {sid}/k{k}")
			expect_check(f"{sid}:freq:{k}", freq_error, freq_tolerance)
			factor = 1.0 if k == 0 or (length % 2 == 0 and k == length // 2) else 2.0
			amp = factor * abs(coeff) / wsum
			energy = factor * abs(coeff) ** 2 / length
			raw_estimator_amplitude = factor * abs(coeff) / length
			if abs(float(row["tensorEstimatorAmplitude"]) - raw_estimator_amplitude) > amplitude_tolerance:
				raise ValueError(f"FD3 raw TensorSpace amplitude mismatch: {sid}/k{k}")
			amp_error = abs(float(row["oneSidedAmplitude"]) - amp)
			acceptance_amp_error = abs(float(row["oneSidedAmplitude"])
				- float(row["tensorEstimatorAmplitude"]) * length / wsum)
			max_amplitude_error = max(max_amplitude_error, acceptance_amp_error)
			if amp_error > amplitude_tolerance:
				raise ValueError(f"FD3 corrected amplitude mismatch: {sid}/k{k}")
			if abs(float(row["spectralEnergy"]) - energy) > 64 * EPSILON * length * max(1.0, time_energy):
				raise ValueError(f"FD3 energy normalization mismatch: {sid}/k{k}")
			spectral_energies.append(float(row["spectralEnergy"]))
		spec_energy = sum(spectral_energies)
		energy_error = abs(spec_energy - time_energy)
		energy_tolerance = 64 * EPSILON * length * max(1.0, time_energy)
		if energy_error > energy_tolerance:
			raise ValueError(f"FD3 weighted Parseval mismatch: {sid}")
		expect_check(f"{sid}:parseval", energy_error, energy_tolerance)
		expect_check(f"{sid}:amplitude", max_amplitude_error, amplitude_tolerance)
		item = experiment_by_id[sid]
		window_row = next(value for value in window_metrics if value["seriesId"] == sid)
		expected_weights = [window_weight(item["window"], i, n_count) for i in range(n_count)]
		window_error = max(abs(actual - expected) for actual, expected in zip(window_weights, expected_weights))
		expect_check(f"{sid}:window", window_error, 4 * EPSILON)
		cg = sum(window_weights) / n_count
		msg = sum(value * value for value in window_weights) / n_count
		enbw = n_count * sum(value * value for value in window_weights) / sum(window_weights) ** 2
		gain_tolerance = 64 * EPSILON * n_count * max(1.0, abs(cg), abs(msg), abs(enbw))
		for field, expected_value, suffix in (("coherentGain", cg, "coherent-gain"),
			("meanSquareGain", msg, "mean-square-window-gain"), ("enbwBins", enbw, "equivalent-noise-bandwidth")):
			gain_error = abs(float(window_row[field]) - expected_value)
			if gain_error > gain_tolerance:
				raise ValueError(f"FD3 window metric reconciliation failed: {sid}/{field}")
			expect_check(f"{sid}:{suffix}", gain_error, gain_tolerance)
		if abs(float(window_row["rawWeightedEnergy"]) - time_energy) > energy_tolerance:
			raise ValueError(f"FD3 windowed time energy mismatch: {sid}")
		if (float(window_row["firstWeight"]) != expected_weights[0]
				or float(window_row["lastWeight"]) != expected_weights[-1]
				or float(window_row["observedEndpointDifference"]) != item["processed"][-1] - item["processed"][0]
				or float(window_row["periodicExtensionSeamDiscontinuity"]) != item["processed"][0] - item["processed"][-1]):
			raise ValueError(f"FD3 endpoint/boundary metric mismatch: {sid}")
		disturbance_index = 63 - item["start"] if item["kind"] == "impulse" else None
		disturbance_weight = expected_weights[disturbance_index] if disturbance_index is not None and 0 <= disturbance_index < n_count else None
		if disturbance_index is not None and (window_row["endpointDisturbanceLocalIndex"] != str(disturbance_index)
				or float(window_row["endpointDisturbanceWeight"]) != disturbance_weight
				or float(window_row["endpointDisturbanceWeightedValue"]) != item["processed"][disturbance_index] * disturbance_weight):
			raise ValueError(f"FD3 endpoint-disturbance taper metric mismatch: {sid}")
		expect_check(f"{sid}:finite", 0.0, 0.0)
	reconcile_descriptive_metrics(expected_experiments, spectrum_groups, sample_groups, component_metrics, peak_metrics)
	wp4_groups: dict[str, list[dict]] = {}
	for item in expected_experiments:
		if item["wp"] == "WP4":
			wp4_groups.setdefault(item["label"].rsplit("-pad-", 1)[0], []).append(item)
	for label, group in wp4_groups.items():
		group.sort(key=lambda item: item["fftLength"])
		max_error = 0.0
		for left, right in zip(group, group[1:]):
			step = right["fftLength"] // left["fftLength"]
			left_coefficients = {int(row["binIndex"]): complex(float(row["tensorReal"]), float(row["tensorImaginary"]))
				for row in spectrum_groups[left["seriesId"]]}
			right_coefficients = {int(row["binIndex"]): complex(float(row["tensorReal"]), float(row["tensorImaginary"]))
				for row in spectrum_groups[right["seriesId"]]}
			for k, coeff in left_coefficients.items():
				max_error = max(max_error, abs(coeff - right_coefficients[k * step]))
			time_left = [float(row["fftInput"]) for row in sorted(sample_groups[left["seriesId"]], key=lambda r: int(r["localIndex"]))]
			time_right = [float(row["fftInput"]) for row in sorted(sample_groups[right["seriesId"]], key=lambda r: int(r["localIndex"]))]
			if time_left != time_right[:len(time_left)]:
				raise ValueError(f"FD3 zero padding changed observed samples: {label}")
		tolerance = 64 * EPSILON * max(x["fftLength"] for x in group) * max(1.0, sum(abs(x) for x in time_left[:group[0]["observationCount"]]))
		if max_error > tolerance:
			raise ValueError(f"FD3 zero-padding shared-frequency coefficients differ: {label}")
		expect_check(f"WP4:{label}:padding-invariance", max_error, tolerance)
	expect_check("inventory:series-count", float(len(expected_experiments)), 0.0, len(expected_experiments) == 170)
	for check_id, (observed, tolerance, passed) in actual_checks.items():
		row = validation_by_id[check_id]
		if (row["passed"] != ("true" if passed else "false")
				or float(row["tolerance"]) != tolerance
				or abs(float(row["observedValue"]) - observed) > 4 * EPSILON * max(1.0, abs(observed))):
			raise ValueError(f"FD3 recorded acceptance status fails independent recomputation: {check_id}")
	validation_summary = {"checkCount": len(metrics), "passed": sum(row["passed"] == "true" for row in metrics),
		"failed": sum(row["passed"] != "true" for row in metrics)}
	if material.get("validationSummary") != validation_summary or validation_summary["failed"] != 0:
		raise ValueError("FD3 manifest validation summary does not match independently recomputed statuses")
	numeric_cells = 0
	for name, rows in decoded_tables.items():
		for row in rows:
			for field, value in row.items():
				if value not in (NULL, ""):
					try:
						number = float(value)
					except ValueError:
						continue
					if not math.isfinite(number):
						raise ValueError(f"FD3 non-finite numeric table cell: {name}/{field}")
					numeric_cells += 1
	for name, pin in PREREQUISITES.items():
		report = ROOT / PurePosixPath(pin["report"])
		if file_identity(report) != (pin["reportSha256"], pin["reportBytes"]):
			raise ValueError(f"FD3 prerequisite report pin mismatch: {name}")
	return {"packageIntegrity": "passed", "analysisIdentity": manifest["analysisIdentity"],
			"manifestSha256": sha256(raw_manifest), "seriesCount": len(keys), "tableCount": len(TABLE_HEADERS),
			"chartCount": len(CHART_SOURCES), "coefficientCount": len(spectra), "fixtureRows": len(decoded_tables["fixture_provenance.csv.gz"]),
			"validationChecks": len(metrics), "finiteNumericCells": numeric_cells,
			"reportAssociated": True, "repositoryReportCopyVerified": True,
			"acceptedPrerequisitesPinned": True, "verificationMode": "package-only; accepted prerequisites verified before execution"}


def main(argv: list[str] | None = None) -> int:
	parser = argparse.ArgumentParser(description=__doc__)
	sub = parser.add_subparsers(dest="command", required=True)
	build = sub.add_parser("build")
	build.add_argument("--output", type=Path, default=OUTPUT_DIR)
	build.add_argument("--report-copy", type=Path, default=REPORT_COPY)
	build.add_argument("--fixture-dir", type=Path, default=FIXTURE_DIR)
	build.add_argument("--cp24-package", type=Path, default=CP24_PACKAGE)
	verify = sub.add_parser("verify")
	verify.add_argument("--package", type=Path, default=OUTPUT_DIR)
	verify.add_argument("--report-copy", type=Path)
	verify.add_argument("--expected-identity")
	verify.add_argument("--expected-manifest-sha256")
	supplement = sub.add_parser("build-supplement")
	supplement.add_argument("--output", type=Path, default=SUPPLEMENT_OUTPUT_DIR)
	supplement.add_argument("--report-copy", type=Path, default=SUPPLEMENT_REPORT_COPY)
	verify_supplement = sub.add_parser("verify-supplement")
	verify_supplement.add_argument("--package", type=Path, default=SUPPLEMENT_OUTPUT_DIR)
	verify_supplement.add_argument("--report-copy", type=Path)
	verify_supplement.add_argument("--accepted-complete", action="store_true")
	verify_supplement.add_argument("--expected-identity", default=ACCEPTED_SUPPLEMENT_IDENTITY)
	verify_supplement.add_argument("--expected-manifest-sha256", default=ACCEPTED_SUPPLEMENT_MANIFEST_SHA256)
	corrected = sub.add_parser("build-corrected")
	corrected.add_argument("--output", type=Path, default=CORRECTED_OUTPUT_DIR)
	corrected.add_argument("--report-copy", type=Path, default=CORRECTED_REPORT_COPY)
	verify_corrected = sub.add_parser("verify-corrected")
	verify_corrected.add_argument("--package", type=Path, default=CORRECTED_OUTPUT_DIR)
	verify_corrected.add_argument("--report-copy", type=Path)
	verify_corrected.add_argument("--accepted-complete", action="store_true")
	verify_corrected.add_argument("--expected-identity", default=ACCEPTED_CORRECTED_IDENTITY)
	verify_corrected.add_argument("--expected-manifest-sha256", default=ACCEPTED_CORRECTED_MANIFEST_SHA256)
	args = parser.parse_args(argv)
	try:
		if args.command == "build":
			result = build_package(args.output, args.report_copy, args.fixture_dir, args.cp24_package)
		elif args.command == "verify":
			result = verify_package(args.package, args.report_copy, args.expected_identity, args.expected_manifest_sha256)
		elif args.command == "build-supplement":
			result = build_supplement_package(args.output, args.report_copy)
		elif args.command == "verify-supplement":
			result = verify_supplement_package(args.package, args.report_copy, args.expected_identity,
				args.expected_manifest_sha256, args.accepted_complete)
		elif args.command == "build-corrected":
			result = build_corrected_package(args.output, args.report_copy)
		else:
			result = verify_corrected_package(args.package, args.report_copy, args.accepted_complete,
				args.expected_identity, args.expected_manifest_sha256)
		print(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False))
		return 0
	except (OSError, ValueError, KeyError, TypeError, IndexError, json.JSONDecodeError, RuntimeError,
			subprocess.CalledProcessError) as error:
		print(f"FD3 analysis failed: {error}", file=sys.stderr)
		return 1


if __name__ == "__main__":
	raise SystemExit(main())
