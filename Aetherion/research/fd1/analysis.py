#!/usr/bin/env python3
"""Bounded FD1 FFT controls, MA-2 comparison, deterministic evidence and verification."""

from __future__ import annotations

import argparse
import csv
import datetime
import gzip
import hashlib
import io
import json
import math
import os
import platform
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path, PurePosixPath

REPO_ROOT = Path(__file__).resolve().parents[3]
RESEARCH_DIR = Path(__file__).resolve().parent
RESULTS_DIR = RESEARCH_DIR / "results"
CORRECTED_RESULTS_DIR = RESEARCH_DIR / "results-r1"
FIXTURE_DIR = REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_1_source_fixtures"
CP24_DIR = Path(r"D:\Aetherion-Cp1Artifacts\study\cp2_4-v1-r1")
ORIGINAL_REPORT_COPY = "Aetherion/docs/evidence/FD1/FD1_SCIENTIFIC_REPORT.md"
ORIGINAL_REPORT_PATH = REPO_ROOT / PurePosixPath(ORIGINAL_REPORT_COPY)
REPORT_COPY = "Aetherion/docs/evidence/FD1/FD1_SCIENTIFIC_REPORT_R1.md"
REPORT_PATH = REPO_ROOT / PurePosixPath(REPORT_COPY)
REPORT_COPIES = {ORIGINAL_REPORT_COPY, REPORT_COPY}
ORIGINAL_ANALYSIS_IDENTITY = "aetherion.a2.fd1.fft-mathematical-controls.v1:8573e9f7ddc778ea0fb42ee3af40f61f66e6efcf8da5148f91a6f6a34073c29a"
ORIGINAL_MANIFEST_SHA256 = "4e52cd4c9c38765f2b95d676d03fa2fc27428bcdfefcc62231949352b4969f78"
ACCEPTED_ANALYSIS_IDENTITY = "aetherion.a2.fd1.fft-mathematical-controls.v1:9c128cd6c523beda4ea840477927b5ed33769aa4e3f1bde513544bf4884034f2"
ACCEPTED_MANIFEST_SHA256 = "0222f07ebe490fc9833a26649ec00cdcf03c3a6b87e77777ea61aff8fa7260f2"
ACCEPTED_REPORT_SHA256 = "3c79e123229518fe864d83dfc7db3f4bf330cfbb59e1596cdef3fc13a3644aca"
ACCEPTED_REPORT_BYTES = 8172
EXPECTATIONS_PATH = "Aetherion/docs/evidence/FD1/EXPECTATIONS_V1.md"
START_REVISION = "d503c9e3a6e4819e21dd6957ba1f95481b91f293"
EXPECTATIONS_REVISION = "fe6d91664d25201514ac9b1bb06bbfc49001cd1a"
CP24_IDENTITY = "aetherion.a2.long-history-cp2-4-cross-family-synthesis.v1:bff16e73febd84bab6fdddbe34c5823620b0f48fcd09467cc253fdf0ec8baaad"
CP24_MANIFEST_SHA256 = "23d1d738a724a1b5de4e156cf8bc97430f5936e9caf5063246164066d84a05c1"
CP24_REPORT_SHA256 = "9623008885e40ad659e977ced5e9bd8dd30a82c1a7b66451c88b297769dcaa3b"
CP24_REPORT_BYTES = 10003
FROZEN_MANIFEST_SHA256 = "707ed89d9c4bf32232cbe62b42bde983ab0be0258a72d4f711a8a8a22f907aaa"
SOURCE_MANIFEST_SHA256 = "de2cf7ed9319b7a614a9dc9ab8ffcb782683f8030aa09c27698d9ffc7bcaae65"
DATE_LIST_SHA256 = "9bc40a62507b6cccd2afbcf47d6018ab847da653c43a2be2eef9fb9ea37463e6"
CP24_REFERENCE_TABLES = {
	"ideal_frequency_response.csv.gz": {"sha256": "d7b3f91b50440b5d0e27d535e9ba602d48577a8ff24d850045a484a69ddb3536", "bytes": 47617,
		"contentSha256": "9f4d691f712b027ce2d052146f00aae020ec0cfd95d03c71c3163f1908b1e5c1", "contentBytes": 216559, "rowCount": 1052},
	"frozen_control_response.csv.gz": {"sha256": "09b839daf9e1994c8923a63cdacd26ecc14a1393569f70ccb3fb837d7651c1e9", "bytes": 11156,
		"contentSha256": "36c6d11a5ff6b1f22b32ae5c288c3f77b14124670e32945fb64a26308f9686dd", "contentBytes": 546468, "rowCount": 892},
}
IDENTITY_SCHEMA = "aetherion.a2.fd1.fft-mathematical-controls.v1"
SCHEMA = "aetherion.a2.fd1.manifest.v1"
NULL = r"\N"
EPSILON = 2.0**-52
FIXTURE_PINS = {
	"L04": {"file": "L04.csv", "sha256": "060ad968f29b4127f71742ab205da2e4e90cf76eb6431f102ce8c042ad90387f",
			"sourceIdentity": "aetherion.a1.historical-import.v1:266f88fdc4baa754a4861a68322f0e64d3e4932738863bbeef752df27224247c",
			"manifestIdentity": "aetherion.a2.segmented-manifest.v1:942bcb31de3b8b8e0f888b80dd534cc0eac13acfedab181d375b0694b5e2fd3c", "manifestSha256": "ae534ee58ce17111520cbaafe28ef1c484066ad75d40091afe6a4a93cc064cdc"},
	"L05": {"file": "L05.csv", "sha256": "267950511f8382902ecbd5bbe417f935d4b08fa7798689586c61544296f1380a",
			"sourceIdentity": "aetherion.a1.historical-import.v1:d69dfd562756d5dcb1bfa9204bfd7749c392b58fee49b261686ead7f923abe70",
			"manifestIdentity": "aetherion.a2.segmented-manifest.v1:2138e0e6e5403e5d8a3ca933f5913791e4c6815bfd9f59d05aa31c7f3565143e", "manifestSha256": "e6184c1e59b83c0457ad65b8c48d143444134ea586324e0b866c2dbaafd15f10"},
	"L06": {"file": "L06.csv", "sha256": "8920c3b7706f17a36589c6389ebed1ffcd1f04b07109ce9516c8ec5e51ca691a",
			"sourceIdentity": "aetherion.a1.historical-import.v1:918675ca52d92553183613a02271740a2a09f5fa38d1078125c90c29c911365a",
			"manifestIdentity": "aetherion.a2.segmented-manifest.v1:fea1a5525a3570c6875efda76f31b0c550bc0e26b9d53e1ca2ef67b0d60e5bbd", "manifestSha256": "d1f050b9a91da04adc0d7c8b28177c779a60b54caf8440ebde7a1e747fafbb9d"},
}
TABLE_HEADERS = {
	"control_inputs.csv.gz": ("seriesId", "signalKind", "formula", "sampleCount", "sampleIndex", "observationCoordinate", "sourceFile", "sourceSha256", "sourceIdentity", "fixtureManifestIdentity", "fixtureManifestSha256", "physicalSourceRow", "sessionDate", "dataAvailableAtUtc", "providerRevisionId", "inputValue"),
	"complex_spectra.csv.gz": ("seriesId", "seriesKind", "sampleCount", "binIndex", "signedCyclesPerObservation", "angularFrequencyRadiansPerObservation", "real", "imaginary", "magnitude", "phaseRadians", "phaseStatus", "spectralEnergyPerBin", "directReferenceReal", "directReferenceImaginary", "directDftAbsoluteError", "coefficientTolerance", "isDc", "isNyquist"),
	"one_sided_spectra.csv.gz": ("seriesId", "sampleCount", "binIndex", "cyclesPerObservation", "angularFrequencyRadiansPerObservation", "complexReal", "complexImaginary", "magnitude", "oneSidedAmplitude", "amplitudePhaseRadians", "phaseStatus", "meanSquarePowerPerBin", "tensorSpaceAmplitude", "tensorSpacePsd", "tensorSpacePowerPerBin", "isDc", "isNyquist"),
	"mathematical_validation.csv.gz": ("seriesId", "sampleCount", "coefficientTolerance", "directDftMaxAbsoluteError", "conjugateSymmetryMaxError", "parsevalTimeEnergy", "parsevalFrequencyEnergy", "parsevalAbsoluteError", "parsevalTolerance", "oneSidedAmplitudeMaxError", "tensorSpacePowerMaxError", "knownCoefficientMaxError", "knownCoefficientStatus", "nonBinInputFrequency", "nonBinLargestBinFrequency", "nonBinLeakagePowerFraction", "status"),
	"reconstruction_metrics.csv.gz": ("seriesId", "sampleCount", "timeEnergy", "spectralEnergy", "energyAbsoluteError", "maxAbsoluteError", "meanAbsoluteError", "rootMeanSquaredError", "relativeL2Error", "maxImaginaryResidual", "status"),
	"ma2_comparison.csv.gz": ("rowKind", "scenarioId", "inputSeriesId", "outputSeriesId", "component", "frequencyCyclesPerObservation", "binIndex", "inputAmplitude", "outputAmplitude", "amplitudeRetention", "inputPhaseRadians", "outputPhaseRadians", "phaseDisplacementRadians", "measuredGainReal", "measuredGainImaginary", "idealGainReal", "idealGainImaginary", "idealAmplitude", "idealPhaseRadians", "phaseStatus", "complexResponseError", "acceptedReferenceTable", "acceptedReferenceIdentity", "inputEnergy", "outputEnergy", "energyRatio", "status"),
	"fixture_demo.csv.gz": ("fixtureId", "sourceFile", "sourceSha256", "sourceIdentity", "datasetFingerprint", "fixtureManifestIdentity", "fixtureManifestSha256", "scheduledSessionOrdinal", "eligibleObservationCoordinate", "physicalSourceRow", "sessionDate", "dataAvailableAtUtc", "providerRevisionId", "warmupOrdinal", "warmupPhysicalSourceRow", "warmupSessionDate", "warmupDataAvailableAtUtc", "warmupProviderRevisionId", "warmupClose", "identityValue", "ma2Value", "transformation", "supportCount", "availabilityBoundaryUtc"),
}
CHART_SOURCES = {
	"control_waveform_spectrum.svg": ("control_inputs.csv.gz", "one_sided_spectra.csv.gz"),
	"single_dual_frequency_controls.svg": ("one_sided_spectra.csv.gz",),
	"bin_centered_vs_leakage.svg": ("one_sided_spectra.csv.gz",),
	"identity_vs_ma2_waveform.svg": ("control_inputs.csv.gz", "complex_spectra.csv.gz", "fixture_demo.csv.gz"),
	"identity_vs_ma2_amplitude.svg": ("one_sided_spectra.csv.gz", "fixture_demo.csv.gz"),
	"ma2_phase_response.svg": ("ma2_comparison.csv.gz",),
	"reconstruction_residuals.svg": ("reconstruction_metrics.csv.gz",),
}
LEGACY_CHART_SOURCES = {
	"control_waveform_spectrum.svg": ("control_inputs.csv.gz",),
	"single_dual_frequency_controls.svg": ("one_sided_spectra.csv.gz",),
	"bin_centered_vs_leakage.svg": ("one_sided_spectra.csv.gz",),
	"identity_vs_ma2_waveform.svg": ("fixture_demo.csv.gz",),
	"identity_vs_ma2_amplitude.svg": ("one_sided_spectra.csv.gz", "fixture_demo.csv.gz"),
	"ma2_phase_response.svg": ("ma2_comparison.csv.gz",),
	"reconstruction_residuals.svg": ("reconstruction_metrics.csv.gz",),
}
FD1_CODE_PATHS = (
	"Aetherion/research/fd1/analysis.py", "Aetherion/research/fd1/analysis_tests.py",
	"Aetherion/research/fd1/runner/Program.cs", "Aetherion/research/fd1/runner/Aetherion.FD1.Runner.csproj",
)
TENSORSPACE_SOURCE_PATHS = (
	"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectralEstimator.cs",
	"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumResult.cs",
	"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumBin.cs",
	"TensorSpace/src/TensorSpace.SignalProcessing/Windows/WindowFunction.cs",
	"TensorSpace/src/TensorSpace.Core/Data/SampledSeries.cs",
	"TensorSpace/src/TensorSpace.Core/Data/TimeAxis.cs",
	"TensorSpace/src/TensorSpace.SignalProcessing/TensorSpace.SignalProcessing.csproj",
)
NUMERIC_COLUMNS = {
	"control_inputs.csv.gz": {"sampleCount", "sampleIndex", "observationCoordinate", "physicalSourceRow", "inputValue"},
	"complex_spectra.csv.gz": {"sampleCount", "binIndex", "signedCyclesPerObservation", "angularFrequencyRadiansPerObservation", "real", "imaginary", "magnitude", "phaseRadians", "spectralEnergyPerBin", "directReferenceReal", "directReferenceImaginary", "directDftAbsoluteError", "coefficientTolerance"},
	"one_sided_spectra.csv.gz": {"sampleCount", "binIndex", "cyclesPerObservation", "angularFrequencyRadiansPerObservation", "complexReal", "complexImaginary", "magnitude", "oneSidedAmplitude", "amplitudePhaseRadians", "meanSquarePowerPerBin", "tensorSpaceAmplitude", "tensorSpacePsd", "tensorSpacePowerPerBin"},
	"mathematical_validation.csv.gz": {"sampleCount", "coefficientTolerance", "directDftMaxAbsoluteError", "conjugateSymmetryMaxError", "parsevalTimeEnergy", "parsevalFrequencyEnergy", "parsevalAbsoluteError", "parsevalTolerance", "oneSidedAmplitudeMaxError", "tensorSpacePowerMaxError", "knownCoefficientMaxError", "nonBinInputFrequency", "nonBinLargestBinFrequency", "nonBinLeakagePowerFraction"},
	"reconstruction_metrics.csv.gz": {"sampleCount", "timeEnergy", "spectralEnergy", "energyAbsoluteError", "maxAbsoluteError", "meanAbsoluteError", "rootMeanSquaredError", "relativeL2Error", "maxImaginaryResidual"},
	"ma2_comparison.csv.gz": {"frequencyCyclesPerObservation", "binIndex", "inputAmplitude", "outputAmplitude", "amplitudeRetention", "inputPhaseRadians", "outputPhaseRadians", "phaseDisplacementRadians", "measuredGainReal", "measuredGainImaginary", "idealGainReal", "idealGainImaginary", "idealAmplitude", "idealPhaseRadians", "complexResponseError", "inputEnergy", "outputEnergy", "energyRatio"},
	"fixture_demo.csv.gz": {"scheduledSessionOrdinal", "eligibleObservationCoordinate", "physicalSourceRow", "warmupOrdinal", "warmupPhysicalSourceRow", "warmupClose", "identityValue", "ma2Value", "supportCount"},
}
NULLABLE_NUMERIC_COLUMNS = {
	"control_inputs.csv.gz": {"physicalSourceRow"},
	"complex_spectra.csv.gz": {"phaseRadians"},
	"one_sided_spectra.csv.gz": {"amplitudePhaseRadians"},
	"mathematical_validation.csv.gz": {"knownCoefficientMaxError", "nonBinInputFrequency", "nonBinLargestBinFrequency", "nonBinLeakagePowerFraction"},
	"reconstruction_metrics.csv.gz": {"relativeL2Error"},
	"ma2_comparison.csv.gz": {"frequencyCyclesPerObservation", "binIndex", "inputAmplitude", "outputAmplitude", "amplitudeRetention", "inputPhaseRadians", "outputPhaseRadians", "phaseDisplacementRadians", "measuredGainReal", "measuredGainImaginary", "idealGainReal", "idealGainImaginary", "idealAmplitude", "idealPhaseRadians", "complexResponseError", "inputEnergy", "outputEnergy", "energyRatio"},
	"fixture_demo.csv.gz": set(),
}
EXPECTED_ROWS = {"control_inputs.csv.gz": 501, "complex_spectra.csv.gz": 781, "one_sided_spectra.csv.gz": 413,
				 "mathematical_validation.csv.gz": 24, "reconstruction_metrics.csv.gz": 24,
				 "ma2_comparison.csv.gz": 13, "fixture_demo.csv.gz": 120}


def sha256(data: bytes) -> str:
	return hashlib.sha256(data).hexdigest()


def file_identity(path: Path) -> tuple[str, int]:
	raw = path.read_bytes()
	return sha256(raw), len(raw)


def canonical_json(value: object) -> bytes:
	return json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(",", ":"), allow_nan=False).encode("utf-8")


def _reject_json_constant(value: str):
	raise ValueError(f"non-standard numeric constant in FD1 manifest: {value}")


def _validate_finite_manifest(value: object, location: str = "manifest") -> None:
	if isinstance(value, bool) or value is None or isinstance(value, str):
		return
	if isinstance(value, (int, float)):
		try:
			finite = math.isfinite(float(value))
		except (OverflowError, ValueError):
			finite = False
		if not finite:
			raise ValueError(f"non-finite FD1 numerical manifest field: {location}")
		return
	if isinstance(value, list):
		for index, item in enumerate(value):
			_validate_finite_manifest(item, f"{location}[{index}]")
	elif isinstance(value, dict):
		for key, item in value.items():
			_validate_finite_manifest(item, f"{location}.{key}")


def _validate_finite_tables(table_rows: dict[str, list[dict]]) -> None:
	for name, rows in table_rows.items():
		nullable = NULLABLE_NUMERIC_COLUMNS[name]
		for row_index, row in enumerate(rows):
			for column in NUMERIC_COLUMNS[name]:
				value = row[column]
				if value == NULL:
					if column in nullable:
						continue
					raise ValueError(f"unavailable FD1 numerical evidence is not permitted: {name}/{row_index}/{column}")
				try:
					finite = math.isfinite(float(value))
				except (OverflowError, ValueError):
					finite = False
				if not finite:
					raise ValueError(f"non-finite FD1 numerical evidence: {name}/{row_index}/{column}")


def fmt(value: object) -> str:
	if value is None:
		return NULL
	if isinstance(value, bool):
		return "true" if value else "false"
	if isinstance(value, float):
		if not math.isfinite(value):
			raise ValueError("non-finite output value")
		return format(value, ".17g")
	return str(value)


def write_gzip_csv(path: Path, header: tuple[str, ...], rows: list[dict]) -> dict:
	decoded = io.StringIO(newline="")
	writer = csv.DictWriter(decoded, fieldnames=header, extrasaction="raise", lineterminator="\n")
	writer.writeheader()
	for row in rows:
		writer.writerow({name: fmt(row.get(name)) for name in header})
	decoded_bytes = decoded.getvalue().encode("utf-8")
	with path.open("wb") as raw:
		with gzip.GzipFile(filename="", mode="wb", fileobj=raw, mtime=0, compresslevel=9) as stream:
			stream.write(decoded_bytes)
	raw_bytes = path.read_bytes()
	return {"path": path.name, "sha256": sha256(raw_bytes), "bytes": len(raw_bytes),
			"contentSha256": sha256(decoded_bytes), "contentBytes": len(decoded_bytes),
			"rowCount": len(rows), "headers": list(header)}


def direct_dft(samples: list[float]) -> list[complex]:
	n = len(samples)
	return [sum((value * complex(math.cos(-2 * math.pi * k * j / n), math.sin(-2 * math.pi * k * j / n))
				 for j, value in enumerate(samples)), 0j) for k in range(n)]


def direct_idft(coefficients: list[complex]) -> list[complex]:
	n = len(coefficients)
	return [sum((value * complex(math.cos(2 * math.pi * k * j / n), math.sin(2 * math.pi * k * j / n))
				 for k, value in enumerate(coefficients)), 0j) / n for j in range(n)]


def reconstruction_measurements(samples: list[float], coefficients: list[complex]) -> dict:
	n = len(samples)
	inverse = direct_idft(coefficients)
	residuals = [inverse[index] - samples[index] for index in range(n)]
	time_energy = sum(value * value for value in samples)
	spectral_energy = sum(abs(value) ** 2 / n for value in coefficients)
	energy_error = abs(time_energy - spectral_energy)
	max_absolute = max(abs(value.real) for value in residuals)
	mean_absolute = sum(abs(value.real) for value in residuals) / n
	rmse = math.sqrt(sum(value.real**2 for value in residuals) / n)
	error_l2 = math.sqrt(sum(abs(value) ** 2 for value in residuals))
	relative_l2 = None if time_energy == 0 else error_l2 / math.sqrt(time_energy)
	max_imaginary = max(abs(value.imag) for value in inverse)
	inverse_tolerance = 64 * EPSILON * n * max(1.0, sum(abs(value) for value in samples))
	energy_tolerance = 64 * EPSILON * n * max(1.0, time_energy)
	status = "passed" if max_absolute <= inverse_tolerance and mean_absolute <= inverse_tolerance and rmse <= inverse_tolerance and max_imaginary <= inverse_tolerance and energy_error <= energy_tolerance else "failed"
	return {"timeEnergy": time_energy, "spectralEnergy": spectral_energy, "energyAbsoluteError": energy_error,
		"maxAbsoluteError": max_absolute, "meanAbsoluteError": mean_absolute, "rootMeanSquaredError": rmse,
		"relativeL2Error": relative_l2, "maxImaginaryResidual": max_imaginary,
		"inverseTolerance": inverse_tolerance, "energyTolerance": energy_tolerance, "status": status}


def wrapped_phase(value: float) -> float:
	return (value + math.pi) % (2 * math.pi) - math.pi


def amplitude_phase(coefficient: complex, n: int, k: int, threshold: float) -> tuple[float, float | None, str]:
	endpoint = k == 0 or (n % 2 == 0 and k == n // 2)
	amplitude = abs(coefficient) / n * (1 if endpoint else 2)
	if amplitude <= threshold:
		return amplitude, None, "unresolved"
	return amplitude, math.atan2(coefficient.imag, coefficient.real), "resolved"


def signed_frequency(k: int, n: int) -> float:
	return k / n if k <= n // 2 else (k - n) / n


def run_probe(fixture_dir: Path) -> dict:
	project = RESEARCH_DIR / "runner" / "Aetherion.FD1.Runner.csproj"
	command = ["dotnet", "run", "--configuration", "Release", "--project", str(project), "--", "--fixture-root", str(fixture_dir)]
	completed = subprocess.run(command, cwd=REPO_ROOT, capture_output=True, text=True, encoding="utf-8")
	if completed.returncode != 0:
		raise RuntimeError(f"TensorSpace runner failed ({completed.returncode}): {completed.stderr.strip()}")
	try:
		return json.loads(completed.stdout)
	except json.JSONDecodeError as error:
		raise ValueError("TensorSpace runner did not return valid JSON") from error


def accepted_reference_inputs(package: Path, report_copy: Path, fixture_dir: Path) -> tuple[dict, dict, dict]:
	manifest_path = package / "analysis_manifest.v1.json"
	manifest_digest, manifest_bytes = file_identity(manifest_path)
	if manifest_digest != CP24_MANIFEST_SHA256:
		raise ValueError("accepted CP2.4 manifest SHA-256 pin mismatch")
	manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
	if manifest.get("analysisIdentity") != CP24_IDENTITY:
		raise ValueError("accepted CP2.4 analysis identity pin mismatch")
	report = manifest["report"]
	report_file = package / report["path"]
	if file_identity(report_file) != (CP24_REPORT_SHA256, CP24_REPORT_BYTES):
		raise ValueError("accepted CP2.4 report bytes do not match the accepted pin")
	if report_copy.resolve() != (REPO_ROOT / report["copyRelativePath"]).resolve():
		raise ValueError("accepted CP2.4 repository report path mismatch")
	if file_identity(report_copy) != (CP24_REPORT_SHA256, CP24_REPORT_BYTES) or report_copy.read_bytes() != report_file.read_bytes():
		raise ValueError("accepted CP2.4 repository report copy mismatch")

	records = {record["path"]: record for record in manifest["tables"]}
	selected_tables = {}
	for name in ("scope_inventory.csv.gz", "ideal_frequency_response.csv.gz", "frozen_control_response.csv.gz"):
		path = package / name
		record = records[name]
		if name in CP24_REFERENCE_TABLES and any(record.get(key) != value for key, value in CP24_REFERENCE_TABLES[name].items()):
			raise ValueError(f"accepted CP2.4 reference table pin mismatch: {name}")
		raw = path.read_bytes()
		decoded = gzip.decompress(raw)
		if sha256(raw) != record["sha256"] or len(raw) != record["bytes"]:
			raise ValueError(f"accepted CP2.4 table raw digest mismatch: {name}")
		if sha256(decoded) != record["contentSha256"] or len(decoded) != record["contentBytes"]:
			raise ValueError(f"accepted CP2.4 table decoded digest mismatch: {name}")
		selected_tables[name] = list(csv.DictReader(io.StringIO(decoded.decode("utf-8"), newline="")))

	scope = {(row["fixtureId"], row["variantId"]): row for row in selected_tables["scope_inventory.csv.gz"]}
	fixture_inputs = {}
	for fixture_id, pin in FIXTURE_PINS.items():
		source = fixture_dir / pin["file"]
		if file_identity(source)[0] != pin["sha256"]:
			raise ValueError(f"accepted source fixture digest mismatch: {fixture_id}")
		row = scope.get((fixture_id, "baseline"))
		if row is None or row["sourceChecksumSha256"] != pin["sha256"] or row["manifestIdentity"] != pin["manifestIdentity"] or row["manifestSha256"] != pin["manifestSha256"]:
			raise ValueError(f"accepted CP2.4 fixture/source association mismatch: {fixture_id}")
		fixture_inputs[fixture_id] = {**pin, "datasetFingerprint": row["datasetFingerprint"],
									  "acceptedExperimentManifestIdentity": row["manifestIdentity"],
									  "acceptedExperimentManifestSha256": row["manifestSha256"]}

	frozen_manifest = fixture_dir / "long_history_frozen_fixture_manifest.v1.json"
	source_manifest = fixture_dir / "long_history_source_manifest.v1.json"
	date_list = fixture_dir / "long_history_session_dates.txt"
	if file_identity(frozen_manifest)[0] != FROZEN_MANIFEST_SHA256 or file_identity(source_manifest)[0] != SOURCE_MANIFEST_SHA256 or file_identity(date_list)[0] != DATE_LIST_SHA256:
		raise ValueError("accepted frozen fixture/source/date manifest digest mismatch")
	analytical = {}
	for row in selected_tables["frozen_control_response.csv.gz"]:
		if row["recordType"] == "ideal-control" and row["transformationIdentifier"] == "E02" and row["widthObservations"] == "2":
			if row["periodObservations"] in ("20", "2"):
				analytical[row["periodObservations"]] = ("frozen_control_response.csv.gz", row)
	for row in selected_tables["ideal_frequency_response.csv.gz"]:
		if row["widthObservations"] == "2" and row["gridKind"] == "grid" and abs(float(row["cyclesPerObservation"]) - 0.25) < 1e-15:
			analytical["4"] = ("ideal_frequency_response.csv.gz", row)
	if set(analytical) != {"20", "4", "2"}:
		raise ValueError("accepted CP2.4 MA-2 analytical response controls are incomplete")
	input_material = {"analysisIdentity": CP24_IDENTITY, "manifestSha256": manifest_digest, "manifestBytes": manifest_bytes,
					  "reportSha256": CP24_REPORT_SHA256, "reportBytes": CP24_REPORT_BYTES,
					  "reportCopy": report["copyRelativePath"], "fixtureManifestSha256": FROZEN_MANIFEST_SHA256,
					  "sourceManifestSha256": SOURCE_MANIFEST_SHA256, "dateListSha256": DATE_LIST_SHA256,
						"historicalPrerequisiteVerification": {"verificationMode": "recorded-evidence-validated-not-rerun",
						  "freshPrerequisiteVerificationPerformed": False, "acceptedCompleteReportAssociated": True},
					  "fixtureInputs": fixture_inputs,
					  "referenceTables": {name: records[name] for name in ("ideal_frequency_response.csv.gz", "frozen_control_response.csv.gz")}}
	return input_material, fixture_inputs, analytical


def expected_coefficients(series_id: str, n: int) -> dict[int, complex] | None:
	if series_id == "C01":
		return {k: 0j for k in range(n)}
	if series_id == "C02":
		return {0: 3 * n + 0j}
	if series_id == "C03":
		return {3: n + 0j, n - 3: n + 0j}
	if series_id == "C04":
		return {2: -1j * 1.25 * n / 2, n - 2: 1j * 1.25 * n / 2}
	if series_id == "C05":
		return {2: 1.5 * n * complex(math.cos(0.37), math.sin(0.37)), n - 2: 1.5 * n * complex(math.cos(-0.37), math.sin(-0.37))}
	if series_id == "C06":
		return {n // 2: complex(n, 0)}
	if series_id in ("C07", "M03"):
		return {0: complex(100 * n, 0), 2: -1j * 2 * n, n - 2: 1j * 2 * n,
				10: -1j * 0.75 * n, n - 10: 1j * 0.75 * n}
	if series_id == "C08":
		return {k: complex(math.cos(-2 * math.pi * k * 3 / n), math.sin(-2 * math.pi * k * 3 / n)) for k in range(n)}
	if series_id == "C10":
		return {0: complex(n, 0), 3: 0.75 * n / 2 * complex(math.cos(0.2), math.sin(0.2)),
				n - 3: 0.75 * n / 2 * complex(math.cos(-0.2), math.sin(-0.2))}
	if series_id == "M01":
		return {2: -1j * 2 * n, n - 2: 1j * 2 * n}
	if series_id == "M02":
		return {10: -1j * 0.75 * n, n - 10: 1j * 0.75 * n}
	if series_id == "M04":
		return {n // 2: complex(n, 0)}
	return None


def analyze_runner_result(runner: dict, fixture_inputs: dict, analytical: dict) -> dict:
	series = {item["id"]: item for item in runner["series"]}
	if len(series) != 24:
		raise ValueError(f"unexpected TensorSpace series inventory: {len(series)}")
	control_rows, complex_rows, one_sided_rows, validation_rows, reconstruction_rows = [], [], [], [], []
	spectra = {}
	for item in runner["series"]:
		name, samples = item["id"], [float(value) for value in item["samples"]]
		n = len(samples)
		if n not in (15, 16, 32, 40) or item["sampleCount"] != n or len(item["positiveBins"]) != n // 2 + 1:
			raise ValueError(f"TensorSpace support/result shape mismatch for {name}")
		backend = {int(row["index"]): complex(float(row["dftReal"]), float(row["dftImaginary"])) for row in item["positiveBins"]}
		full = [0j] * n
		for k, value in backend.items():
			full[k] = value
			if k > 0 and not (n % 2 == 0 and k == n // 2):
				full[n - k] = value.conjugate()
		reference = direct_dft(samples)
		errors = [abs(full[k] - reference[k]) for k in range(n)]
		l1 = sum(abs(value) for value in samples)
		coefficient_tolerance = 64 * EPSILON * n * max(1.0, l1)
		amplitude_threshold = 1e-12 * max(1.0, max(abs(value) for value in samples))
		symmetry_error = max((abs(full[(n - k) % n] - full[k].conjugate()) for k in range(n)), default=0.0)
		time_energy = sum(value * value for value in samples)
		frequency_energy = sum(abs(value) ** 2 / n for value in full)
		energy_error = abs(time_energy - frequency_energy)
		energy_tolerance = 64 * EPSILON * n * max(1.0, time_energy)
		max_amplitude_error, max_native_power_error = 0.0, 0.0
		backend_by_k = {int(row["index"]): row for row in item["positiveBins"]}
		for k in range(n // 2 + 1):
			coeff = full[k]
			amp, phase, phase_status = amplitude_phase(coeff, n, k, amplitude_threshold)
			row = backend_by_k[k]
			native_amplitude = float(row["oneSidedAmplitude"])
			native_psd = float(row["tensorSpaceOneSidedPowerSpectralDensity"])
			endpoint = k == 0 or (n % 2 == 0 and k == n // 2)
			mean_square_bin = abs(coeff) ** 2 / (n * n) * (1 if endpoint else 2)
			native_power_bin = native_psd * (1 / n)
			max_amplitude_error = max(max_amplitude_error, abs(native_amplitude - amp))
			max_native_power_error = max(max_native_power_error, abs(native_power_bin - mean_square_bin))
			one_sided_rows.append({"seriesId": name, "sampleCount": n, "binIndex": k,
				"cyclesPerObservation": k / n, "angularFrequencyRadiansPerObservation": 2 * math.pi * k / n,
				"complexReal": coeff.real, "complexImaginary": coeff.imag, "magnitude": abs(coeff),
				"oneSidedAmplitude": amp, "amplitudePhaseRadians": phase, "phaseStatus": phase_status,
				"meanSquarePowerPerBin": mean_square_bin, "tensorSpaceAmplitude": native_amplitude,
				"tensorSpacePsd": native_psd, "tensorSpacePowerPerBin": native_power_bin,
				"isDc": k == 0, "isNyquist": n % 2 == 0 and k == n // 2})
		expected = expected_coefficients(name, n)
		known_error = None if expected is None else max(abs(full[k] - value) for k, value in expected.items())
		if expected is not None:
			for k in range(n):
				if k not in expected and abs(full[k]) > coefficient_tolerance:
					known_error = max(known_error, abs(full[k]))
		known_status = "not-applicable" if expected is None else ("passed" if known_error <= coefficient_tolerance else "failed")
		inverse = direct_idft(full)
		residuals = [inverse[index] - samples[index] for index in range(n)]
		maximum_absolute = max((abs(value.real) for value in residuals), default=0.0)
		mean_absolute = sum(abs(value.real) for value in residuals) / n
		rmse = math.sqrt(sum(value.real * value.real for value in residuals) / n)
		input_l2 = math.sqrt(time_energy)
		error_l2 = math.sqrt(sum(abs(value) ** 2 for value in residuals))
		relative_l2 = None if input_l2 == 0 else error_l2 / input_l2
		max_imaginary = max((abs(value.imag) for value in inverse), default=0.0)
		reconstruction_tolerance = 64 * EPSILON * n * max(1.0, l1)
		status = "passed" if max(errors) <= coefficient_tolerance and symmetry_error <= coefficient_tolerance and energy_error <= energy_tolerance and max(maximum_absolute, max_imaginary) <= reconstruction_tolerance and max_amplitude_error <= 2 * coefficient_tolerance / n and max_native_power_error <= energy_tolerance / (n * n) and known_status != "failed" else "failed"
		spectra[name] = {"series": item, "full": full, "reference": reference, "backend": backend_by_k,
						 "threshold": amplitude_threshold, "coefficientTolerance": coefficient_tolerance,
						 "timeEnergy": time_energy, "frequencyEnergy": frequency_energy}
		for k, coeff in enumerate(full):
			amplitude, phase, phase_status = amplitude_phase(coeff, n, k, amplitude_threshold)
			complex_rows.append({"seriesId": name, "seriesKind": item["category"], "sampleCount": n, "binIndex": k,
				"signedCyclesPerObservation": signed_frequency(k, n), "angularFrequencyRadiansPerObservation": 2 * math.pi * signed_frequency(k, n),
				"real": coeff.real, "imaginary": coeff.imag, "magnitude": abs(coeff), "phaseRadians": phase,
				"phaseStatus": phase_status, "spectralEnergyPerBin": abs(coeff) ** 2 / n,
				"directReferenceReal": reference[k].real, "directReferenceImaginary": reference[k].imag,
				"directDftAbsoluteError": errors[k], "coefficientTolerance": coefficient_tolerance,
				"isDc": k == 0, "isNyquist": n % 2 == 0 and k == n // 2})
		validation_rows.append({"seriesId": name, "sampleCount": n, "coefficientTolerance": coefficient_tolerance,
			"directDftMaxAbsoluteError": max(errors), "conjugateSymmetryMaxError": symmetry_error,
			"parsevalTimeEnergy": time_energy, "parsevalFrequencyEnergy": frequency_energy,
			"parsevalAbsoluteError": energy_error, "parsevalTolerance": energy_tolerance,
			"oneSidedAmplitudeMaxError": max_amplitude_error, "tensorSpacePowerMaxError": max_native_power_error,
			"knownCoefficientMaxError": known_error, "knownCoefficientStatus": known_status,
			"nonBinInputFrequency": 2.5 / 32 if name == "C09" else None,
			"nonBinLargestBinFrequency": (max(range(n // 2 + 1), key=lambda k: abs(full[k])) / n) if name == "C09" else None,
			"nonBinLeakagePowerFraction": (1 - sum(abs(full[k]) ** 2 for k in {2, 3, n - 2, n - 3}) / (n * time_energy)) if name == "C09" and time_energy else None,
			"status": status})
		reconstruction_rows.append({"seriesId": name, "sampleCount": n, "timeEnergy": time_energy,
			"spectralEnergy": frequency_energy, "energyAbsoluteError": energy_error,
			"maxAbsoluteError": maximum_absolute, "meanAbsoluteError": mean_absolute,
			"rootMeanSquaredError": rmse, "relativeL2Error": relative_l2,
			"maxImaginaryResidual": max_imaginary, "status": "passed" if status == "passed" else "failed"})
		if item["category"] in ("mathematical-input", "accepted-fixture-identity"):
			fixture = fixture_inputs.get(item["kind"])
			for index, value in enumerate(samples):
				point = item.get("fixturePoints")
				source = None if point is None else point[index]
				control_rows.append({"seriesId": name, "signalKind": item["kind"], "formula": item["formula"],
					"sampleCount": n, "sampleIndex": index, "observationCoordinate": index if source is None else source["ordinal"],
					"sourceFile": None if fixture is None else fixture["file"], "sourceSha256": None if fixture is None else fixture["sha256"],
					"sourceIdentity": None if fixture is None else fixture["sourceIdentity"],
					"fixtureManifestIdentity": None if fixture is None else fixture["manifestIdentity"],
					"fixtureManifestSha256": None if fixture is None else fixture["manifestSha256"],
					"physicalSourceRow": None if source is None else source["physicalSourceRow"],
					"sessionDate": None if source is None else source["sessionDate"],
					"dataAvailableAtUtc": None if source is None else source["dataAvailableAtUtc"],
					"providerRevisionId": None if source is None else source["providerRevisionId"], "inputValue": value})
	if any(row["status"] != "passed" for row in validation_rows):
		failed = [row["seriesId"] for row in validation_rows if row["status"] != "passed"]
		raise ValueError(f"Frozen mathematical checks failed for {failed}")
	fixture_rows = build_fixture_rows(series, fixture_inputs)
	ma2_rows = build_ma2_rows(spectra, analytical)
	return {"series": series, "spectra": spectra, "controlRows": control_rows, "complexRows": complex_rows,
			"oneSidedRows": one_sided_rows, "validationRows": validation_rows, "reconstructionRows": reconstruction_rows,
			"fixtureRows": fixture_rows, "ma2Rows": ma2_rows}


def build_fixture_rows(series: dict, fixture_inputs: dict) -> list[dict]:
	output = []
	for fixture_id, pin in FIXTURE_PINS.items():
		input_series = series[f"F-{fixture_id}-I"]
		transformed = series[f"F-{fixture_id}-I-MA2"]
		points = input_series["fixturePoints"]
		if len(points) != 40 or [row["ordinal"] for row in points] != list(range(400, 440)):
			raise ValueError(f"Fixture coordinate mapping mismatch: {fixture_id}")
		warmup = float(points[0]["warmupClose"])
		warmup_ordinal = points[0]["warmupPhysicalSourceRow"] - 2
		warmup_available = datetime.datetime.fromisoformat(points[0]["warmupDataAvailableAtUtc"].replace("Z", "+00:00"))
		first_available = datetime.datetime.fromisoformat(points[0]["dataAvailableAtUtc"].replace("Z", "+00:00"))
		if warmup_ordinal != 399 or points[0]["warmupPhysicalSourceRow"] != 401 or warmup_available > first_available:
			raise ValueError(f"Fixture warm-up is not historical and available for {fixture_id}")
		for index, point in enumerate(points):
			if index and (point["ordinal"] != points[index - 1]["ordinal"] + 1 or point["sessionDate"] <= points[index - 1]["sessionDate"]):
				raise ValueError(f"Nonconsecutive fixture coordinates: {fixture_id}")
			if index and point["dataAvailableAtUtc"] < points[index - 1]["dataAvailableAtUtc"]:
				raise ValueError(f"Fixture availability moved backward: {fixture_id}")
			available_at = datetime.datetime.fromisoformat(point["dataAvailableAtUtc"].replace("Z", "+00:00"))
			if point["physicalSourceRow"] != point["ordinal"] + 2 or available_at < warmup_available:
				raise ValueError(f"Fixture source row or MA-2 availability boundary mismatch: {fixture_id}")
			output.append({"fixtureId": fixture_id, "sourceFile": pin["file"], "sourceSha256": pin["sha256"],
				"sourceIdentity": pin["sourceIdentity"], "datasetFingerprint": fixture_inputs[fixture_id]["datasetFingerprint"],
				"fixtureManifestIdentity": pin["manifestIdentity"], "fixtureManifestSha256": pin["manifestSha256"],
				"scheduledSessionOrdinal": point["ordinal"], "eligibleObservationCoordinate": point["ordinal"],
				"physicalSourceRow": point["physicalSourceRow"], "sessionDate": point["sessionDate"],
				"dataAvailableAtUtc": point["dataAvailableAtUtc"], "providerRevisionId": point["providerRevisionId"],
				"warmupOrdinal": point["warmupPhysicalSourceRow"] - 2, "warmupPhysicalSourceRow": point["warmupPhysicalSourceRow"],
				"warmupSessionDate": point["warmupSessionDate"], "warmupDataAvailableAtUtc": point["warmupDataAvailableAtUtc"],
				"warmupProviderRevisionId": point["warmupProviderRevisionId"], "warmupClose": warmup,
				"identityValue": float(input_series["samples"][index]), "ma2Value": float(transformed["samples"][index]),
				"transformation": "trailing-MA-2", "supportCount": 2, "availabilityBoundaryUtc": point["dataAvailableAtUtc"]})
	return output


def accepted_response_for_period(period: str, analytical: dict) -> tuple[str, dict]:
	name, row = analytical[period]
	return name, row


def build_ma2_rows(spectra: dict, analytical: dict) -> list[dict]:
	scenarios = {"M01": [("period-20", 0.05, 2, "20")],
				 "M02": [("period-4", 0.25, 10, "4")],
				 "M03": [("dc", 0.0, 0, None), ("period-20", 0.05, 2, "20"), ("period-4", 0.25, 10, "4")],
				 "M04": [("alternating-nyquist", 0.5, 20, "2")]}
	rows = []
	for fixture_id in FIXTURE_PINS:
		scenarios[f"F-{fixture_id}-I"] = []
	for scenario_id, components in scenarios.items():
		input_id = scenario_id if scenario_id.startswith("F-") else scenario_id
		output_id = input_id + "-MA2"
		inp, out = spectra[input_id], spectra[output_id]
		signal_input, signal_output = inp["series"]["samples"], out["series"]["samples"]
		energy_in, energy_out = sum(x * x for x in signal_input), sum(x * x for x in signal_output)
		rows.append({"rowKind": "signal", "scenarioId": scenario_id, "inputSeriesId": input_id,
			"outputSeriesId": output_id, "inputEnergy": energy_in, "outputEnergy": energy_out,
			"energyRatio": None if energy_in == 0 else energy_out / energy_in,
			"status": "measured; descriptive; matched support"})
		n = len(signal_input)
		for component, frequency, bin_index, period in components:
			input_coefficient = inp["full"][bin_index]
			output_coefficient = out["full"][bin_index]
			input_amplitude, input_phase, input_status = amplitude_phase(input_coefficient, n, bin_index, inp["threshold"])
			output_amplitude, output_phase, output_status = amplitude_phase(output_coefficient, n, bin_index, out["threshold"])
			measured = output_coefficient / input_coefficient if abs(input_coefficient) > inp["threshold"] * n else None
			ideal = 0j if frequency == 0.5 else (1 + complex(math.cos(-2 * math.pi * frequency), math.sin(-2 * math.pi * frequency))) / 2
			ref_table, ref_row = (None, None) if period is None else accepted_response_for_period(period, analytical)
			if ref_row is not None:
				real_key = "idealRealGain" if "idealRealGain" in ref_row else "realGain"
				imaginary_key = "idealImaginaryGain" if "idealImaginaryGain" in ref_row else "imaginaryGain"
				accepted_gain = complex(float(ref_row[real_key]), float(ref_row[imaginary_key]))
				if abs(accepted_gain - ideal) > 1e-12:
					raise ValueError(f"Accepted CP2.4 analytical response conflicts at period {period}")
			response_error = None if measured is None else abs(measured - ideal)
			phase_delta = None if input_phase is None or output_phase is None else wrapped_phase(output_phase - input_phase)
			rows.append({"rowKind": "component", "scenarioId": scenario_id, "inputSeriesId": input_id,
				"outputSeriesId": output_id, "component": component, "frequencyCyclesPerObservation": frequency,
				"binIndex": bin_index, "inputAmplitude": input_amplitude, "outputAmplitude": output_amplitude,
				"amplitudeRetention": None if input_amplitude == 0 else output_amplitude / input_amplitude,
				"inputPhaseRadians": input_phase, "outputPhaseRadians": output_phase,
				"phaseDisplacementRadians": phase_delta, "measuredGainReal": None if measured is None else measured.real,
				"measuredGainImaginary": None if measured is None else measured.imag,
				"idealGainReal": ideal.real, "idealGainImaginary": ideal.imag, "idealAmplitude": abs(ideal),
				"idealPhaseRadians": None if abs(ideal) <= inp["threshold"] else math.atan2(ideal.imag, ideal.real),
				"phaseStatus": "unresolved-output" if output_status != "resolved" else ("resolved" if input_status == "resolved" else "unresolved-input"),
				"complexResponseError": response_error, "acceptedReferenceTable": ref_table,
				"acceptedReferenceIdentity": None if ref_table is None else CP24_IDENTITY,
				"status": "passed" if response_error is not None and response_error <= 1e-11 else ("not-applicable" if response_error is None else "failed")})
			if response_error is not None and response_error > 1e-11:
				raise ValueError(f"Measured MA-2 response failed the frozen tolerance for {scenario_id}/{component}")
	if len(rows) != EXPECTED_ROWS["ma2_comparison.csv.gz"]:
		raise ValueError(f"Unexpected MA-2 comparison inventory: {len(rows)}")
	return rows


def artifact_source_file(path: str, revision: str) -> dict:
	result = subprocess.run(["git", "show", f"{revision}:{path}"], cwd=REPO_ROOT, check=True, capture_output=True)
	return {"path": path, "sha256": sha256(result.stdout), "bytes": len(result.stdout)}


def make_svg(path: Path, title: str, x_label: str, y_label: str, lines: list[tuple[str, list[float], list[float]]], notes: tuple[str, ...] = (), point_labels: bool = False) -> None:
	_write_svg(path, title, [{"title": "", "xLabel": x_label, "yLabel": y_label, "lines": lines, "notes": notes, "pointLabels": point_labels}], 680)


def make_svg_panels(path: Path, title: str, panels: list[dict]) -> None:
	_write_svg(path, title, panels, 940)


def _write_svg(path: Path, title: str, panels: list[dict], height: int) -> None:
	width, left, right, top, bottom = 1000, 90, 45, 70, 38
	colors = ("#165D8F", "#D06B2C", "#27864A", "#804F9F", "#B23A48", "#4E7779", "#AD8B00")
	panel_height = (height - top - bottom) / len(panels)
	out = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}">',
		   '<rect width="100%" height="100%" fill="white"/>',
		   f'<text x="{width / 2:g}" y="34" text-anchor="middle" font-family="Arial" font-size="22">{xml_escape(title)}</text>']
	for panel_index, panel in enumerate(panels):
		panel_top = top + panel_index * panel_height
		plot_top = panel_top + (28 if panel.get("title") else 10)
		plot_bottom = panel_top + panel_height - 72 - len(panel.get("notes", ())) * 16
		plot_w, plot_h = width - left - right, plot_bottom - plot_top
		lines = panel["lines"]
		points = [(x, y) for _, xs, ys in lines for x, y in zip(xs, ys) if math.isfinite(x) and math.isfinite(y)]
		if not points or plot_h <= 0:
			raise ValueError(f"Chart {path.name} panel has no finite plotted points or usable height")
		xmin, xmax = min(x for x, _ in points), max(x for x, _ in points)
		ymin, ymax = min(y for _, y in points), max(y for _, y in points)
		if xmin == xmax:
			xmin, xmax = xmin - 0.5, xmax + 0.5
		if ymin == ymax:
			ymin, ymax = ymin - 1, ymax + 1
		pad = (ymax - ymin) * 0.06
		ymin, ymax = ymin - pad, ymax + pad
		if panel.get("title"):
			out.append(f'<text x="{left}" y="{panel_top + 15:.2f}" font-family="Arial" font-size="15" font-weight="bold">{xml_escape(panel["title"])}</text>')
		for tick in range(6):
			xvalue = xmin + (xmax - xmin) * tick / 5
			yvalue = ymin + (ymax - ymin) * tick / 5
			px = left + plot_w * tick / 5
			py = plot_top + plot_h * (1 - tick / 5)
			out.append(f'<path d="M {px:.2f} {plot_top:.2f} V {plot_bottom:.2f}" stroke="#E4E8EB"/>')
			out.append(f'<path d="M {left} {py:.2f} H {left + plot_w}" stroke="#E4E8EB"/>')
			out.append(f'<text x="{px:.2f}" y="{plot_bottom + 18:.2f}" text-anchor="middle" font-family="Arial" font-size="12">{xvalue:.4g}</text>')
			out.append(f'<text x="{left - 10}" y="{py + 4:.2f}" text-anchor="end" font-family="Arial" font-size="12">{yvalue:.4g}</text>')
		out.append(f'<path d="M {left} {plot_top:.2f} V {plot_bottom:.2f} H {left + plot_w}" fill="none" stroke="#30383D" stroke-width="1.5"/>')
		out.append(f'<text x="{left + plot_w / 2}" y="{plot_bottom + 42:.2f}" text-anchor="middle" font-family="Arial" font-size="13">{xml_escape(panel["xLabel"])}</text>')
		out.append(f'<text x="22" y="{plot_top + plot_h / 2:.2f}" transform="rotate(-90 22 {plot_top + plot_h / 2:.2f})" text-anchor="middle" font-family="Arial" font-size="13">{xml_escape(panel["yLabel"])}</text>')
		point_label_counts: dict[float, int] = {}
		for index, (label, xs, ys) in enumerate(lines):
			color = colors[index % len(colors)]
			coords = [(left + (x - xmin) / (xmax - xmin) * plot_w, plot_top + (1 - (y - ymin) / (ymax - ymin)) * plot_h) for x, y in zip(xs, ys) if math.isfinite(x) and math.isfinite(y)]
			if coords:
				if len(coords) > 1:
					points_text = " ".join(f"{x:.2f},{y:.2f}" for x, y in coords)
					out.append(f'<polyline points="{points_text}" fill="none" stroke="{color}" stroke-width="2"/>')
				for px, py in coords:
					out.append(f'<circle cx="{px:.2f}" cy="{py:.2f}" r="3.5" fill="white" stroke="{color}" stroke-width="2"/>')
				if panel.get("pointLabels") and len(coords) == 1:
					frequency = round(xs[0], 12)
					label_index = point_label_counts.get(frequency, 0)
					point_label_counts[frequency] = label_index + 1
					label_y = coords[0][1] + 13 + label_index * 11
					out.append(f'<path d="M {coords[0][0] + 4:.2f} {coords[0][1]:.2f} L {coords[0][0] + 10:.2f} {label_y - 3:.2f}" stroke="{color}" stroke-width="1"/>')
					out.append(f'<text x="{coords[0][0] + 12:.2f}" y="{label_y:.2f}" font-family="Arial" font-size="10" fill="{color}">{xml_escape(label)}</text>')
				if panel.get("showLegend", True):
					legend_x = left + plot_w - 285
					legend_y = plot_top + 16 + index * 18
					out.append(f'<path d="M {legend_x} {legend_y} h 20" stroke="{color}" stroke-width="3"/>')
					out.append(f'<text x="{legend_x + 25}" y="{legend_y + 4}" font-family="Arial" font-size="11">{xml_escape(label)}</text>')
		for note_index, note in enumerate(panel.get("notes", ())):
			out.append(f'<text x="{left}" y="{panel_top + panel_height - 8 - (len(panel.get("notes", ())) - note_index - 1) * 16:.2f}" font-family="Arial" font-size="11">{xml_escape(note)}</text>')
	out.append('</svg>')
	path.write_text("\n".join(out) + "\n", encoding="utf-8", newline="\n")


def xml_escape(value: str) -> str:
	return value.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;").replace('"', "&quot;")


def make_charts(directory: Path, data: dict) -> list[dict]:
	spectra, series = data["spectra"], data["series"]
	by_series: dict[str, list[dict]] = {}
	for row in data["oneSidedRows"]:
		by_series.setdefault(row["seriesId"], []).append(row)
	for rows in by_series.values():
		rows.sort(key=lambda row: row["binIndex"])
	paths = []
	def chart(name: str, title: str, x: str, y: str, plotted: list[tuple[str, list[float], list[float]]], notes: tuple[str, ...] = ()) -> None:
		target = directory / name
		make_svg(target, title, x, y, plotted, notes)
		paths.append({"path": name, "sha256": file_identity(target)[0], "bytes": target.stat().st_size,
					  "sourceTables": list(CHART_SOURCES[name])})
	control_spectrum = by_series["C03"]
	make_svg_panels(directory / "control_waveform_spectrum.svg", "Original bin-centered cosine control: waveform and spectrum", [
		{"title": "Time-domain control", "xLabel": "Observation index n", "yLabel": "Signal value x[n]", "lines": [("C03 samples", list(range(16)), [float(x) for x in series["C03"]["samples"]])]},
		{"title": "One-sided amplitude spectrum", "xLabel": "Frequency (cycles/observation)", "yLabel": "Amplitude", "lines": [("C03 one-sided amplitude", [r["cyclesPerObservation"] for r in control_spectrum], [r["oneSidedAmplitude"] for r in control_spectrum])], "notes": ("DC and Nyquist bins are retained and displayed.",)}])
	paths.append({"path": "control_waveform_spectrum.svg", "sha256": file_identity(directory / "control_waveform_spectrum.svg")[0],
		"bytes": (directory / "control_waveform_spectrum.svg").stat().st_size, "sourceTables": list(CHART_SOURCES["control_waveform_spectrum.svg"])})
	dc_lines = [(f"{name} DC", [0.0], [rows[0]["oneSidedAmplitude"]]) for name, rows in (("M01", by_series["M01"]), ("M02", by_series["M02"]), ("M03", by_series["M03"]))]
	oscillatory_lines = [(name, [r["cyclesPerObservation"] for r in by_series[name] if r["binIndex"] > 0], [r["oneSidedAmplitude"] for r in by_series[name] if r["binIndex"] > 0]) for name in ("M01", "M02", "M03")]
	make_svg_panels(directory / "single_dual_frequency_controls.svg", "Single- and two-component known periodic controls", [
		{"title": "DC component (shown separately)", "xLabel": "Frequency (cycles/observation)", "yLabel": "DC amplitude", "lines": dc_lines},
		{"title": "Oscillatory components (DC omitted here only)", "xLabel": "Frequency (cycles/observation)", "yLabel": "One-sided amplitude", "lines": oscillatory_lines,
		 "notes": ("DC remains present in the numerical evidence and is shown in the panel above.",)}])
	paths.append({"path": "single_dual_frequency_controls.svg", "sha256": file_identity(directory / "single_dual_frequency_controls.svg")[0],
		"bytes": (directory / "single_dual_frequency_controls.svg").stat().st_size, "sourceTables": list(CHART_SOURCES["single_dual_frequency_controls.svg"])})
	chart("bin_centered_vs_leakage.svg", "Bin-centered versus non-bin-centered spectral leakage", "Cycles per observation", "One-sided amplitude",
		  [("bin-centered f=3/16", [r["cyclesPerObservation"] for r in by_series["C03"]], [r["oneSidedAmplitude"] for r in by_series["C03"]]),
		   ("non-bin-centered f=2.5/32", [r["cyclesPerObservation"] for r in by_series["C09"]], [r["oneSidedAmplitude"] for r in by_series["C09"]])])
	fixture_l04 = [row for row in data["fixtureRows"] if row["fixtureId"] == "L04"]
	control_ma2 = [row for row in data["ma2Rows"] if row["rowKind"] == "signal" and row["scenarioId"] == "M03"][0]
	make_svg_panels(directory / "identity_vs_ma2_waveform.svg", "Identity versus trailing MA-2: illustrative control and accepted fixture", [
		{"title": "Illustrative two-component control M03 (N=40)", "xLabel": "Observation index n", "yLabel": "Signal value", "lines": [
			("Identity", list(range(40)), [float(x) for x in series[control_ma2["inputSeriesId"]]["samples"]]),
			("Trailing MA-2", list(range(40)), [float(x) for x in series[control_ma2["outputSeriesId"]]["samples"]])]},
		{"title": "Accepted L04 baseline fixture (matched coordinates)", "xLabel": "Eligible observation coordinate", "yLabel": "Close value", "lines": [
			("Identity", [row["eligibleObservationCoordinate"] for row in fixture_l04], [row["identityValue"] for row in fixture_l04]),
			("Trailing MA-2", [row["eligibleObservationCoordinate"] for row in fixture_l04], [row["ma2Value"] for row in fixture_l04])],
		 "notes": ("Fixture window: ordinals 400-439; MA-2 uses the valid ordinal-399 warm-up.",)}])
	paths.append({"path": "identity_vs_ma2_waveform.svg", "sha256": file_identity(directory / "identity_vs_ma2_waveform.svg")[0],
		"bytes": (directory / "identity_vs_ma2_waveform.svg").stat().st_size, "sourceTables": list(CHART_SOURCES["identity_vs_ma2_waveform.svg"])})
	dc_amplitude_lines = [(name, [0.0], [rows[0]["oneSidedAmplitude"]]) for name, rows in (
		("M03 Identity", by_series["M03"]), ("M03 MA-2", by_series["M03-MA2"]),
		("L04 Identity", by_series["F-L04-I"]), ("L04 MA-2", by_series["F-L04-I-MA2"]))]
	oscillatory_amplitude_lines = [(name, [r["cyclesPerObservation"] for r in by_series[series_id] if r["binIndex"] > 0],
		[r["oneSidedAmplitude"] for r in by_series[series_id] if r["binIndex"] > 0]) for name, series_id in (
		("M03 Identity", "M03"), ("M03 MA-2", "M03-MA2"), ("L04 Identity", "F-L04-I"), ("L04 MA-2", "F-L04-I-MA2"))]
	make_svg_panels(directory / "identity_vs_ma2_amplitude.svg", "Identity versus trailing MA-2 one-sided amplitudes", [
		{"title": "DC amplitude", "xLabel": "Frequency (cycles/observation)", "yLabel": "Amplitude", "lines": dc_amplitude_lines},
		{"title": "Oscillatory amplitudes (DC omitted here only)", "xLabel": "Frequency (cycles/observation)", "yLabel": "One-sided amplitude", "lines": oscillatory_amplitude_lines,
		 "notes": ("DC is retained and displayed above; fixture spectrum reflects a finite window.",)}])
	paths.append({"path": "identity_vs_ma2_amplitude.svg", "sha256": file_identity(directory / "identity_vs_ma2_amplitude.svg")[0],
		"bytes": (directory / "identity_vs_ma2_amplitude.svg").stat().st_size, "sourceTables": list(CHART_SOURCES["identity_vs_ma2_amplitude.svg"])})
	phase = [row for row in data["ma2Rows"] if row["rowKind"] == "component" and row["scenarioId"] in ("M01", "M02", "M03", "M04")]
	phase.sort(key=lambda row: (row["frequencyCyclesPerObservation"], row["scenarioId"], row["component"]))
	measured_lines = [(f"{row['scenarioId']} {row['component']}", [row["frequencyCyclesPerObservation"]], [row["phaseDisplacementRadians"]])
		for row in phase if row["phaseDisplacementRadians"] is not None]
	ideal_frequencies = [index / 1000 for index in range(500)]
	ideal_line = ("ideal MA-2 response", ideal_frequencies, [-math.pi * frequency for frequency in ideal_frequencies])
	make_svg(directory / "ma2_phase_response.svg", "Trailing MA-2 phase displacement: measured and ideal", "Frequency (cycles/observation)", "Wrapped phase displacement (radians)",
		  [ideal_line, *measured_lines], notes=("Repeated measurements at identical frequencies are individually labeled; labels are offset for legibility.",
		  "Phase is unavailable at Nyquist (f=0.5) because ideal MA-2 gain is zero."), point_labels=True)
	paths.append({"path": "ma2_phase_response.svg", "sha256": file_identity(directory / "ma2_phase_response.svg")[0],
		"bytes": (directory / "ma2_phase_response.svg").stat().st_size, "sourceTables": list(CHART_SOURCES["ma2_phase_response.svg"])})
	recon = data["reconstructionRows"]
	chart("reconstruction_residuals.svg", "Full-component direct-IDFT maximum absolute residual", "Series index", "Maximum absolute error",
		  [("reconstruction residual", list(range(len(recon))), [r["maxAbsoluteError"] for r in recon])])
	return paths


def make_report(identity: str, data: dict, prerequisites: dict, table_records: list[dict], charts: list[dict]) -> str:
	package_directory = "results-r1" if REPORT_COPY == "Aetherion/docs/evidence/FD1/FD1_SCIENTIFIC_REPORT_R1.md" else "results"
	controls = data["validationRows"]
	recon = data["reconstructionRows"]
	max_dft = max(row["directDftMaxAbsoluteError"] for row in controls)
	max_recon = max(row["maxAbsoluteError"] for row in recon)
	max_imaginary = max(row["maxImaginaryResidual"] for row in recon)
	max_parseval = max(row["parsevalAbsoluteError"] for row in controls)
	max_mean_absolute = max(row["meanAbsoluteError"] for row in recon)
	max_rmse = max(row["rootMeanSquaredError"] for row in recon)
	max_relative_l2 = max(row["relativeL2Error"] for row in recon if row["relativeL2Error"] is not None)
	comparison = [row for row in data["ma2Rows"] if row["rowKind"] == "component"]
	by_id = {(row["scenarioId"], row["component"]): row for row in comparison}
	signal_rows = {row["scenarioId"]: row for row in data["ma2Rows"] if row["rowKind"] == "signal"}
	fixture_rows = {fixture_id: [row for row in data["fixtureRows"] if row["fixtureId"] == fixture_id] for fixture_id in FIXTURE_PINS}
	def show(scenario: str, component: str, key: str) -> str:
		value = by_id[(scenario, component)].get(key)
		return "unavailable" if value is None else f"{value:.12g}"
	def energy_show(scenario: str, key: str) -> str:
		return f"{signal_rows[scenario][key]:.12g}"
	def fixture_window(fixture_id: str) -> dict:
		rows = fixture_rows[fixture_id]
		return {"first": rows[0], "last": rows[-1],
			"energy": signal_rows[f"F-{fixture_id}-I"]["inputEnergy"],
			"outputEnergy": signal_rows[f"F-{fixture_id}-I"]["outputEnergy"],
			"energyRatio": signal_rows[f"F-{fixture_id}-I"]["energyRatio"]}
	report = [
		"# Aetherion FD1 — FFT Mathematical Controls and Initial MA-2 Comparison", "",
		f"- **Candidate identity:** `{identity}`", "- **Status:** candidate for architectural review; acceptance is not claimed.",
		f"- **Frozen protocol:** `{EXPECTATIONS_PATH}`; committed before FD1 experiments.",
		f"- **Accepted CP2.4 prerequisite:** `{prerequisites['analysisIdentity']}`; pinned manifest `{prerequisites['manifestSha256']}` and exact report association verified before outcome derivation.",
		f"- **TensorSpace implementation:** `{data['runner']['implementation']}` using `{data['runner']['backend']}`; unnormalized forward coefficients.",
		"- **Reconstruction limitation:** TensorSpace exposes no public inverse FFT or full-complex-spectrum API. Positive TensorSpace bins were extended by real-input conjugate symmetry; every bin was checked against direct DFT. Reconstruction is explicitly reference-only direct IDFT.",
		"- **Scope:** deterministic synthetic controls and three accepted synthetic baseline fixture windows; no forecasting or real-market analysis.", "",
		"## Protocol and implementation", "",
		"Observation-index coordinates, unit spacing, cycles/observation, radians/observation, unnormalized forward DFT, inverse normalization `1/N`, full complex spectrum, rectangular window, no padding/detrending, and retained DC followed the frozen V1 conventions. The TensorSpace estimator returned a successful result for all 24 series at N=15, 16, 32, and 40, including odd and non-power-of-two lengths. DC/interior/Nyquist one-sided amplitudes are `|X[0]|/N`, `2|X[k]|/N`, and `|X[N/2]|/N`; Parseval spectral energy is `Σ|X[k]|²/N`. Native one-sided amplitudes and PSD integrated over bin spacing reconciled to the declared mean-square power.", "",
		"The independent O(N²) direct DFT validated all coefficients, including the negative-frequency bins derived from TensorSpace's positive bins. The direct inverse sum used all N coefficients. No independent Python FFT was substituted for TensorSpace.", "",
		"## Mathematical controls and numerical results", "",
		"The ten frozen WP1 controls cover zero, constant, bin-centered cosine/sine, phase-shifted sinusoid, Nyquist alternation, two periodic components, impulse, non-bin-centered leakage, and odd length. Direct complex coefficients, bin indexing, phase, conjugate symmetry, DC/Nyquist, one-sided amplitudes, mean-square power, Parseval and reconstruction were checked.", "",
		f"- Series transformed: **{len(controls)}** (10 mathematical controls, 4 MA-2 control inputs and outputs, and 3 accepted fixtures with matched Identity/MA-2 outputs).",
		f"- Maximum direct-DFT coefficient difference: `{max_dft:.6g}`; maximum Parseval energy residual: `{max_parseval:.6g}`.",
		f"- Full-spectrum reconstruction (24 inputs): maximum absolute error `{max_recon:.6g}`, mean absolute error `{max_mean_absolute:.6g}`, maximum RMSE `{max_rmse:.6g}`, maximum defined relative L2 error `{max_relative_l2:.6g}`, maximum imaginary residual `{max_imaginary:.6g}`, and maximum energy reconciliation residual `{max_parseval:.6g}`.",
		"- Relative L2 error is not defined for the zero-energy input and is reported as unavailable; zero-series absolute reconstruction remains explicitly measured.",
		f"- The non-bin-centered input has true frequency `2.5/32` cycles/observation; the largest bin is `{next(row for row in controls if row['seriesId'] == 'C09')['nonBinLargestBinFrequency']:.6g}` and `{next(row for row in controls if row['seriesId'] == 'C09')['nonBinLeakagePowerFraction']:.6g}` of spectral energy lies outside the four nearest positive/negative bins. This largest bin is not an exact frequency estimate.", "",
		"## Identity versus trailing MA-2", "",
		"All four mathematical comparisons used the same N=40 coordinates and analytical `n=-1` warm-up. MA-2 retained the DC component and changed nonzero periodic components according to its complex response; each measured response is compared with the accepted CP2.4 analytical reference when available, and with the frozen formula. Non-annihilated tones remain at their declared bins; the alternating Nyquist component is annihilated and has no output peak or phase.", "",
		"| Component | Frequency | Amplitude retention | Phase displacement (rad) | Ideal amplitude | Ideal phase (rad) |",
		"|---|---:|---:|---:|---:|---:|",
		f"| period 20 | 0.05 | {show('M01','period-20','amplitudeRetention')} | {show('M01','period-20','phaseDisplacementRadians')} | {show('M01','period-20','idealAmplitude')} | {show('M01','period-20','idealPhaseRadians')} |",
		f"| period 4 | 0.25 | {show('M02','period-4','amplitudeRetention')} | {show('M02','period-4','phaseDisplacementRadians')} | {show('M02','period-4','idealAmplitude')} | {show('M02','period-4','idealPhaseRadians')} |",
		f"| Nyquist alternating | 0.5 | {show('M04','alternating-nyquist','amplitudeRetention')} | {show('M04','alternating-nyquist','phaseDisplacementRadians')} | {show('M04','alternating-nyquist','idealAmplitude')} | unavailable (zero response) |", "",
		f"Maximum measured-versus-ideal complex response error across the frozen known components: `{max(row['complexResponseError'] for row in comparison if row['complexResponseError'] is not None):.6g}`; the period-20, period-4 and Nyquist references bind to accepted CP2.4 response tables.", "",
		"| Matched N=40 signal | Input energy | MA-2 energy | Output/input energy |",
		"|---|---:|---:|---:|",
		f"| long period 20 | {energy_show('M01','inputEnergy')} | {energy_show('M01','outputEnergy')} | {energy_show('M01','energyRatio')} |",
		f"| short period 4 | {energy_show('M02','inputEnergy')} | {energy_show('M02','outputEnergy')} | {energy_show('M02','energyRatio')} |",
		f"| illustrative two-component | {energy_show('M03','inputEnergy')} | {energy_show('M03','outputEnergy')} | {energy_show('M03','energyRatio')} |",
		f"| alternating Nyquist | {energy_show('M04','inputEnergy')} | {energy_show('M04','outputEnergy')} | {energy_show('M04','energyRatio')} |", "",
		"The illustrative `100 + 4 sin(2πn/20) + 1.5 sin(2πn/4)` control uses N=40, an integer multiple of periods 20 and 4. MA-2 uses the preceding analytic sample, not a circular first sample. The alternating component's ideal response is exactly zero and its phase is unavailable. Energy changes are descriptive filter response, not evidence of denoising or forecast improvement.", "",
		"## Accepted fixture demonstration", "",
		"L04, L05 and L06 baseline `Close` values use the exact shared ordinals 400–439 and source rows 402–441; MA-2 warm-up is ordinal 399/source row 401. The source rows and warm-up availability/revision fields are retained per output coordinate. All matched inputs and outputs use the same observation coordinates. The date/availability range is 2023-08-09 through 2023-10-04; source values remain rounded finite-window evidence.", "",
		"| Fixture | Source SHA-256 | Source identity | Date range | Warm-up date / availability | Identity energy | MA-2 energy | Ratio |",
		"|---|---|---|---|---|---:|---:|---:|",
		*[f"| {fixture_id} | `{FIXTURE_PINS[fixture_id]['sha256']}` | `{FIXTURE_PINS[fixture_id]['sourceIdentity']}` | {fixture_window(fixture_id)['first']['sessionDate']}–{fixture_window(fixture_id)['last']['sessionDate']} | {fixture_window(fixture_id)['first']['warmupSessionDate']} / {fixture_window(fixture_id)['first']['warmupDataAvailableAtUtc']} | {fixture_window(fixture_id)['energy']:.12g} | {fixture_window(fixture_id)['outputEnergy']:.12g} | {fixture_window(fixture_id)['energyRatio']:.12g} |" for fixture_id in FIXTURE_PINS], "",
		"## Charts", "",
	]
	for chart in charts:
		report.append(f"![{chart['path']}](../../research/fd1/{package_directory}/{chart['path']})")
		report.append("")
	report.extend(["## Evidence and verification", "",
		"The manifest binds every artifact, table raw/decoded digest, exact chart-source association, frozen expectation, accepted prerequisite pins, selected fixture identities, historical TensorSpace implementation source, FD1 implementation revision, and this report-copy byte association. Package verification is package-only and does not claim to rerun CP2.4 prerequisite gates.",
		"", "No unexpected numerical deviation was hidden. This report is descriptive and limited to the frozen synthetic inputs. FD1 stops for architectural review; FD1 acceptance and FD2 remain out of scope.", ""])
	return "\n".join(report)


def build_package(output: Path, report_copy: Path, fixture_dir: Path, accepted_package: Path) -> dict:
	staging = output.with_name(output.name + ".staging")
	if output.exists() or staging.exists():
		raise ValueError(f"FD1 output or staging path already exists: {output}")
	if report_copy.resolve() != REPORT_PATH.resolve() or report_copy.exists():
		raise ValueError("FD1 report copy must use its exact, not-yet-created repository path")
	revision = subprocess.run(["git", "rev-parse", "HEAD"], cwd=REPO_ROOT, check=True, capture_output=True, text=True).stdout.strip()
	branch = subprocess.run(["git", "branch", "--show-current"], cwd=REPO_ROOT, check=True, capture_output=True, text=True).stdout.strip()
	status = subprocess.run(["git", "status", "--porcelain"], cwd=REPO_ROOT, check=True, capture_output=True, text=True).stdout.strip()
	if status:
		raise ValueError("FD1 implementation must be committed with a clean worktree before experiment execution")
	if branch != "draft/FD1":
		raise ValueError("FD1 experiment execution is restricted to draft/FD1")
	code_paths = ("Aetherion/research/fd1/analysis.py", "Aetherion/research/fd1/analysis_tests.py",
				  "Aetherion/research/fd1/runner/Program.cs", "Aetherion/research/fd1/runner/Aetherion.FD1.Runner.csproj")
	tensor_paths = ("TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectralEstimator.cs",
					"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumResult.cs",
					"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumBin.cs",
					"TensorSpace/src/TensorSpace.SignalProcessing/Windows/WindowFunction.cs",
					"TensorSpace/src/TensorSpace.Core/Data/SampledSeries.cs",
					"TensorSpace/src/TensorSpace.Core/Data/TimeAxis.cs",
					"TensorSpace/src/TensorSpace.SignalProcessing/TensorSpace.SignalProcessing.csproj")
	implementation = {"revision": revision, "branch": branch, "workingTree": "clean",
		"pythonVersion": platform.python_version(), "dotnetVersion": subprocess.run(["dotnet", "--version"], check=True, capture_output=True, text=True).stdout.strip(),
		"codeFiles": [artifact_source_file(path, revision) for path in code_paths],
		"tensorSpaceSourceRevision": START_REVISION,
		"tensorSpaceFiles": [artifact_source_file(path, START_REVISION) for path in tensor_paths],
		"fftBackend": "MathNet.Numerics.IntegralTransforms.Fourier.Forward / FourierOptions.NoScaling",
		"tensorSpaceApi": "TensorSpace.SignalProcessing.Spectral.SpectralEstimator", "mathNetVersion": "5.0.0"}
	expectation_git = subprocess.run(["git", "show", f"{EXPECTATIONS_REVISION}:{EXPECTATIONS_PATH}"], cwd=REPO_ROOT, check=True, capture_output=True).stdout
	staging.mkdir(parents=True)
	report_created = False
	completed = False
	try:
		prerequisites, fixture_inputs, analytical = accepted_reference_inputs(accepted_package,
			REPO_ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_3_CP2_4" / "A2_1_2_2A_3_3_CP2_4_CROSS_FAMILY_SYNTHESIS_R1.md", fixture_dir)
		runner = run_probe(fixture_dir)
		if runner.get("backend") != implementation["fftBackend"] or runner.get("implementation") != implementation["tensorSpaceApi"] or runner.get("window") != "Rectangular":
			raise ValueError("TensorSpace FFT implementation or window differs from the frozen protocol")
		data = analyze_runner_result(runner, fixture_inputs, analytical)
		data["runner"] = runner
		tables = []
		collections = (("control_inputs.csv.gz", data["controlRows"]), ("complex_spectra.csv.gz", data["complexRows"]),
					   ("one_sided_spectra.csv.gz", data["oneSidedRows"]), ("mathematical_validation.csv.gz", data["validationRows"]),
					   ("reconstruction_metrics.csv.gz", data["reconstructionRows"]), ("ma2_comparison.csv.gz", data["ma2Rows"]),
					   ("fixture_demo.csv.gz", data["fixtureRows"]))
		for name, rows in collections:
			if len(rows) != EXPECTED_ROWS[name]:
				raise ValueError(f"Frozen row count mismatch for {name}: {len(rows)}")
			tables.append(write_gzip_csv(staging / name, TABLE_HEADERS[name], rows))
		charts = make_charts(staging, data)
		material = {"schema": SCHEMA, "schemaVersion": 1, "candidateStatus": "candidate-awaiting-architectural-review",
		"expectations": {"path": EXPECTATIONS_PATH, "revision": EXPECTATIONS_REVISION,
						 "sha256": sha256(expectation_git), "bytes": len(expectation_git)},
		"acceptedPrerequisites": prerequisites, "fixtureInputs": fixture_inputs,
		"selection": {"sampleConvention": "observation-index; unit spacing", "forwardDft": "unnormalized; exp(-i2πkn/N)",
			"inverseConvention": "1/N; exp(+i2πkn/N)", "frequencyUnit": "cycles per observation", "angularFrequencyUnit": "radians per observation",
			"window": "rectangular", "zeroPadding": False, "detrending": False, "retainDc": True,
			"controls": ["C01", "C02", "C03", "C04", "C05", "C06", "C07", "C08", "C09", "C10"],
			"comparisonInputs": ["M01", "M02", "M03", "M04"], "fixtureWindow": {"fixtures": list(FIXTURE_PINS), "variant": "baseline", "firstOrdinal": 400, "lastOrdinal": 439, "warmupOrdinal": 399},
			"sampleLengths": [15, 16, 32, 40], "phaseAmplitudeThreshold": "1e-12*max(1,max(abs(x)))",
			"tolerances": {"coefficientAndInverseAbs": "64*2^-52*N*max(1,sum(abs(x)))", "energyAbs": "64*2^-52*N*max(1,sum(x^2))", "ma2ComplexResponseAbs": "1e-11"}},
		"implementation": implementation, "tables": tables, "charts": charts,
		"checks": {"seriesCount": len(data["validationRows"]), "complexCoefficientRows": len(data["complexRows"]),
			"oneSidedRows": len(data["oneSidedRows"]), "reconstructionRows": len(data["reconstructionRows"]),
			"passedMathematicalSeries": sum(row["status"] == "passed" for row in data["validationRows"]),
			"maxDirectDftError": max(row["directDftMaxAbsoluteError"] for row in data["validationRows"]),
			"maxParsevalError": max(row["parsevalAbsoluteError"] for row in data["validationRows"]),
			"maxReconstructionError": max(row["maxAbsoluteError"] for row in data["reconstructionRows"]),
			"acceptedFixtureCount": len(fixture_inputs), "matchedFixtureCoordinates": len(data["fixtureRows"]),
			"ma2ResponsesCompared": sum(row["rowKind"] == "component" for row in data["ma2Rows"]), "unexpected": 0}}
		identity = f"{IDENTITY_SCHEMA}:{sha256(canonical_json(material))}"
		report_text = make_report(identity, data, prerequisites, tables, charts)
		report_bytes = report_text.encode("utf-8")
		report_copy.parent.mkdir(parents=True, exist_ok=True)
		report_copy.write_bytes(report_bytes)
		report_created = True
		report = {"path": REPORT_COPY, "sha256": sha256(report_bytes), "bytes": len(report_bytes),
			  "copyPath": REPORT_COPY, "copySha256": sha256(report_bytes), "copyBytes": len(report_bytes), "scientificReportAssociation": identity}
		manifest = {**material, "identityMaterial": material, "analysisIdentity": identity, "report": report}
		manifest_bytes = (json.dumps(manifest, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False) + "\n").encode("utf-8")
		(staging / "analysis_manifest.v1.json").write_bytes(manifest_bytes)
		result = verify_package(staging, repo_root=REPO_ROOT, git_root=REPO_ROOT,
			expected_identity=identity, expected_manifest_sha256=sha256(manifest_bytes))
		output.parent.mkdir(parents=True, exist_ok=True)
		os.replace(staging, output)
		completed = True
		return result
	finally:
		if not completed:
			if staging.exists():
				shutil.rmtree(staging)
			if report_created and report_copy.exists():
				report_copy.unlink()


def _safe_name(value: object, allowed: set[str], label: str) -> str:
	if not isinstance(value, str) or "\\" in value:
		raise ValueError(f"invalid {label} path")
	path = PurePosixPath(value)
	if path.is_absolute() or len(path.parts) != 1 or any(part in ("", ".", "..") for part in path.parts) or value not in allowed:
		raise ValueError(f"unsafe or unexpected {label} path: {value}")
	return value


def _validate_repository_relative_path(value: object, allowed: tuple[str, ...], label: str) -> str:
	if not isinstance(value, str) or "\\" in value:
		raise ValueError(f"unsafe FD1 provenance path: {label}")
	path = PurePosixPath(value)
	if path.is_absolute() or path.as_posix() != value or any(part in ("", ".", "..") for part in path.parts) or value not in allowed:
		raise ValueError(f"unsafe or unexpected FD1 provenance path: {label}")
	return value


def _verify_historical_file_inventory(implementation: dict, group: str, revision: str, expected_paths: tuple[str, ...], git_root: Path) -> None:
	items = implementation.get(group)
	if not isinstance(items, list) or not items or any(not isinstance(item, dict) for item in items) or len(items) != len(expected_paths):
		raise ValueError(f"FD1 historical provenance inventory is empty, malformed, or incomplete: {group}")
	paths = [_validate_repository_relative_path(item.get("path"), expected_paths, group) for item in items]
	if tuple(paths) != expected_paths or len(set(paths)) != len(paths):
		raise ValueError(f"FD1 historical provenance inventory has missing, duplicate, or unexpected paths: {group}")
	for item, path in zip(items, paths):
		if set(item) != {"path", "sha256", "bytes"} or not isinstance(item["sha256"], str) or re.fullmatch(r"[0-9a-f]{64}", item["sha256"]) is None or isinstance(item["bytes"], bool) or not isinstance(item["bytes"], int) or item["bytes"] <= 0:
			raise ValueError(f"FD1 historical provenance association is malformed: {group}/{path}")
		try:
			output = subprocess.run(["git", "show", f"{revision}:{path}"], cwd=git_root, check=True, capture_output=True).stdout
		except subprocess.CalledProcessError as error:
			raise ValueError(f"FD1 historical provenance object/path is unavailable: {group}/{path}") from error
		if (item["sha256"], item["bytes"]) != (sha256(output), len(output)):
			raise ValueError(f"FD1 historical source provenance mismatch: {path}")


def _verify_implementation_provenance(implementation: object, git_root: Path) -> None:
	keys = {"revision", "branch", "workingTree", "pythonVersion", "dotnetVersion", "codeFiles", "tensorSpaceSourceRevision", "tensorSpaceFiles", "fftBackend", "tensorSpaceApi", "mathNetVersion"}
	if not isinstance(implementation, dict) or set(implementation) != keys:
		raise ValueError("FD1 implementation provenance fields are incomplete or unexpected")
	for field in ("revision", "tensorSpaceSourceRevision"):
		revision = implementation[field]
		if not isinstance(revision, str) or re.fullmatch(r"[0-9a-f]{40}", revision) is None:
			raise ValueError(f"FD1 historical provenance commit identity is invalid: {field}")
		try:
			subprocess.run(["git", "cat-file", "-e", f"{revision}^{{commit}}"], cwd=git_root, check=True, capture_output=True)
		except subprocess.CalledProcessError as error:
			raise ValueError(f"FD1 historical provenance commit is unavailable: {field}") from error
	if implementation["branch"] != "draft/FD1" or implementation["workingTree"] != "clean" or implementation["tensorSpaceSourceRevision"] != START_REVISION:
		raise ValueError("FD1 implementation/dependency provenance association mismatch")
	if implementation["fftBackend"] != "MathNet.Numerics.IntegralTransforms.Fourier.Forward / FourierOptions.NoScaling" or implementation["tensorSpaceApi"] != "TensorSpace.SignalProcessing.Spectral.SpectralEstimator" or implementation["mathNetVersion"] != "5.0.0":
		raise ValueError("FD1 implementation/dependency provenance association mismatch")
	for field in ("pythonVersion", "dotnetVersion"):
		if not isinstance(implementation[field], str) or re.fullmatch(r"\d+\.\d+\.\d+(?:[-+][A-Za-z0-9.-]+)?", implementation[field]) is None:
			raise ValueError(f"FD1 implementation runtime provenance is missing: {field}")
	_verify_historical_file_inventory(implementation, "codeFiles", implementation["revision"], FD1_CODE_PATHS, git_root)
	_verify_historical_file_inventory(implementation, "tensorSpaceFiles", implementation["tensorSpaceSourceRevision"], TENSORSPACE_SOURCE_PATHS, git_root)


def _verify_original_candidate_preserved(table_records: list[dict], corrected: bool) -> None:
	manifest_path = RESULTS_DIR / "analysis_manifest.v1.json"
	if file_identity(manifest_path)[0] != ORIGINAL_MANIFEST_SHA256:
		raise ValueError("original FD1 candidate manifest was modified")
	original = json.loads(manifest_path.read_text(encoding="utf-8"), parse_constant=_reject_json_constant)
	if original.get("analysisIdentity") != ORIGINAL_ANALYSIS_IDENTITY:
		raise ValueError("original FD1 candidate identity was modified")
	material = original["identityMaterial"]
	old_tables = {record["path"]: record for record in material["tables"]}
	old_charts = {record["path"]: record for record in material["charts"]}
	if set(old_tables) != set(TABLE_HEADERS) or set(old_charts) != set(LEGACY_CHART_SOURCES):
		raise ValueError("original FD1 candidate artifact inventory changed")
	expected_files = {"analysis_manifest.v1.json", *old_tables, *old_charts}
	if {path.name for path in RESULTS_DIR.iterdir()} != expected_files:
		raise ValueError("original FD1 candidate package inventory changed")
	for name, record in {**old_tables, **old_charts}.items():
		if file_identity(RESULTS_DIR / name) != (record["sha256"], record["bytes"]):
			raise ValueError(f"original FD1 candidate artifact changed: {name}")
	report = original["report"]
	if report.get("path") != ORIGINAL_REPORT_COPY or report.get("copyPath") != ORIGINAL_REPORT_COPY or file_identity(ORIGINAL_REPORT_PATH) != (report.get("sha256"), report.get("bytes")):
		raise ValueError("original FD1 candidate report copy changed")
	if corrected:
		current_tables = {record["path"]: record for record in table_records}
		for name, old in old_tables.items():
			current = current_tables.get(name)
			if current is None or any(current.get(key) != old.get(key) for key in ("sha256", "bytes", "contentSha256", "contentBytes", "rowCount", "headers")):
				raise ValueError(f"corrected FD1 scientific table differs from the original candidate: {name}")


def _verify_corrected_chart_content(name: str, target: Path, table_rows: dict[str, list[dict]]) -> None:
	raw = target.read_bytes()
	if raw.startswith(b"\xef\xbb\xbf") or b"\r" in raw:
		raise ValueError(f"FD1 chart must use deterministic UTF-8/LF SVG: {name}")
	svg = raw.decode("utf-8")
	if not svg.startswith('<svg xmlns="http://www.w3.org/2000/svg"') or not svg.rstrip().endswith("</svg>"):
		raise ValueError(f"FD1 chart is not a complete SVG: {name}")
	required = {
		"control_waveform_spectrum.svg": ("Time-domain control", "One-sided amplitude spectrum", "Observation index n", "Frequency (cycles/observation)", "C03 one-sided amplitude"),
		"single_dual_frequency_controls.svg": ("DC component (shown separately)", "Oscillatory components (DC omitted here only)", "DC remains present in the numerical evidence"),
		"bin_centered_vs_leakage.svg": ("bin-centered f=3/16", "non-bin-centered f=2.5/32", "One-sided amplitude"),
		"identity_vs_ma2_waveform.svg": ("Illustrative two-component control M03 (N=40)", "Accepted L04 baseline fixture", "Trailing MA-2"),
		"identity_vs_ma2_amplitude.svg": ("DC amplitude", "Oscillatory amplitudes (DC omitted here only)", "DC is retained and displayed above"),
		"ma2_phase_response.svg": ("Repeated measurements at identical frequencies", "Phase is unavailable at Nyquist (f=0.5)"),
		"reconstruction_residuals.svg": ("direct-IDFT maximum absolute residual", "Maximum absolute error"),
	}
	if name not in required or any(xml_escape(text) not in svg for text in required[name]):
		raise ValueError(f"FD1 corrected chart content is incomplete: {name}")
	if name == "ma2_phase_response.svg":
		phase_rows = [row for row in table_rows["ma2_comparison.csv.gz"] if row["rowKind"] == "component" and row["scenarioId"] in ("M01", "M02", "M03", "M04") and row["phaseDisplacementRadians"] != NULL]
		phase_rows.sort(key=lambda row: (float(row["frequencyCyclesPerObservation"]), row["scenarioId"], row["component"]))
		last_position = -1
		for row in phase_rows:
			label = xml_escape(f"{row['scenarioId']} {row['component']}")
			position = svg.find(label, last_position + 1)
			if position < 0:
				raise ValueError("FD1 phase chart omits a resolved measured phase label")
			last_position = position


def _control_sample(series_id: str, n: int) -> float:
	if series_id == "C01":
		return 0.0
	if series_id == "C02":
		return 3.0
	if series_id == "C03":
		return 2 * math.cos(2 * math.pi * 3 * n / 16)
	if series_id == "C04":
		return 1.25 * math.sin(2 * math.pi * 2 * n / 15)
	if series_id == "C05":
		return 3 * math.cos(2 * math.pi * 2 * n / 40 + 0.37)
	if series_id in ("C06", "M04"):
		return 1.0 if n % 2 == 0 else -1.0
	if series_id in ("C07", "M03"):
		return 100 + (4 * math.sin(2 * math.pi * n / 20)) + (1.5 * math.sin(2 * math.pi * n / 4))
	if series_id == "C08":
		return 1.0 if n == 3 else 0.0
	if series_id == "C09":
		return math.cos(2 * math.pi * 2.5 * n / 32)
	if series_id == "C10":
		return 1 + (0.75 * math.cos(2 * math.pi * 3 * n / 15 + 0.2))
	if series_id == "M01":
		return 4 * math.sin(2 * math.pi * n / 20)
	if series_id == "M02":
		return 1.5 * math.sin(2 * math.pi * n / 4)
	raise ValueError(f"Unknown frozen FD1 input: {series_id}")


def _fixture_source_rows(fixture_id: str, repo_root: Path) -> list[dict]:
	pin = FIXTURE_PINS[fixture_id]
	path = repo_root / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_1_source_fixtures" / pin["file"]
	if file_identity(path)[0] != pin["sha256"]:
		raise ValueError(f"FD1 accepted fixture digest mismatch: {fixture_id}")
	with path.open("r", encoding="utf-8", newline="") as stream:
		rows = list(csv.DictReader(stream))
	if len(rows) != 512:
		raise ValueError(f"FD1 accepted source-history row count mismatch: {fixture_id}")
	return rows


def _series_samples(series_id: str, repo_root: Path, cache: dict[str, list[float]]) -> list[float]:
	if series_id in cache:
		return cache[series_id]
	if series_id.endswith("-MA2"):
		input_id = series_id[:-4]
		values = _series_samples(input_id, repo_root, cache)
		if input_id.startswith("F-"):
			fixture_id = input_id.split("-")[1]
			warmup = float(_fixture_source_rows(fixture_id, repo_root)[399]["Close"])
		else:
			warmup = _control_sample(input_id, -1)
		result = []
		for index, value in enumerate(values):
			previous = warmup if index == 0 else values[index - 1]
			result.append((value + previous) / 2)
		cache[series_id] = result
		return result
	if series_id.startswith("F-"):
		fixture_id = series_id.split("-")[1]
		rows = _fixture_source_rows(fixture_id, repo_root)
		values = [float(row["Close"]) for row in rows[400:440]]
		cache[series_id] = values
		return values
	if series_id.startswith("C") or series_id.startswith("M"):
		values = [_control_sample(series_id, n) for n in range(16 if series_id in ("C01", "C03", "C06", "C08") else 15 if series_id in ("C02", "C04", "C10") else 32 if series_id == "C09" else 40)]
		cache[series_id] = values
		return values
	raise ValueError(f"Unknown FD1 spectrum series: {series_id}")


def _verify_result_tables(table_rows: dict[str, list[dict]], repo_root: Path) -> None:
	_validate_finite_tables(table_rows)
	validation = {row["seriesId"]: row for row in table_rows["mathematical_validation.csv.gz"]}
	reconstruction = {row["seriesId"]: row for row in table_rows["reconstruction_metrics.csv.gz"]}
	complex_by_series: dict[str, dict[int, dict]] = {}
	for row in table_rows["complex_spectra.csv.gz"]:
		complex_by_series.setdefault(row["seriesId"], {})[int(row["binIndex"])] = row
	one_sided = {(row["seriesId"], int(row["binIndex"])): row for row in table_rows["one_sided_spectra.csv.gz"]}
	if set(validation) != set(complex_by_series) or set(reconstruction) != set(validation) or len(one_sided) != EXPECTED_ROWS["one_sided_spectra.csv.gz"]:
		raise ValueError("FD1 spectrum, validation, and reconstruction series identities differ")
	cache: dict[str, list[float]] = {}
	control_rows = table_rows["control_inputs.csv.gz"]
	control_by_series: dict[str, list[dict]] = {}
	for row in control_rows:
		control_by_series.setdefault(row["seriesId"], []).append(row)
	if set(control_by_series) != {series_id for series_id in validation if not series_id.endswith("-MA2")}:
		raise ValueError("FD1 control input series inventory mismatch")
	for series_id, rows in control_by_series.items():
		samples = _series_samples(series_id, repo_root, cache)
		if len(rows) != len(samples) or [int(row["sampleIndex"]) for row in rows] != list(range(len(samples))):
			raise ValueError(f"FD1 control input coordinate mismatch: {series_id}")
		for index, (row, value) in enumerate(zip(rows, samples)):
			if int(row["sampleCount"]) != len(samples) or abs(float(row["inputValue"]) - value) > 1e-12:
				raise ValueError(f"FD1 control input value mismatch: {series_id}/{index}")
		if series_id.startswith("F-"):
			fixture_id = series_id.split("-")[1]
			source_rows = _fixture_source_rows(fixture_id, repo_root)
			pin = FIXTURE_PINS[fixture_id]
			for index, row in enumerate(rows):
				ordinal = index + 400
				source = source_rows[ordinal]
				if (int(row["observationCoordinate"]), int(row["physicalSourceRow"]), row["sessionDate"], row["dataAvailableAtUtc"], row["providerRevisionId"], row["sourceFile"], row["sourceSha256"], row["sourceIdentity"], row["fixtureManifestIdentity"], row["fixtureManifestSha256"]) != (ordinal, ordinal + 2, source["Date"], source["DataAvailableAtUtc"], source["ProviderRevisionId"], pin["file"], pin["sha256"], pin["sourceIdentity"], pin["manifestIdentity"], pin["manifestSha256"]):
					raise ValueError(f"FD1 control input fixture provenance mismatch: {fixture_id}/{ordinal}")
		else:
			for index, row in enumerate(rows):
				if int(row["observationCoordinate"]) != index or any(row[key] != NULL for key in ("sourceFile", "sourceSha256", "sourceIdentity", "fixtureManifestIdentity", "fixtureManifestSha256", "physicalSourceRow", "sessionDate", "dataAvailableAtUtc", "providerRevisionId")):
					raise ValueError(f"FD1 mathematical control contains fixture provenance: {series_id}/{index}")
	for series_id, validation_row in validation.items():
		samples = _series_samples(series_id, repo_root, cache)
		n = len(samples)
		if int(validation_row["sampleCount"]) != n:
			raise ValueError(f"FD1 mathematical summary sample count mismatch: {series_id}")
		full_rows = complex_by_series[series_id]
		if len(full_rows) != n or set(full_rows) != set(range(n)):
			raise ValueError(f"FD1 full-spectrum bin inventory mismatch: {series_id}")
		coefficients = [complex(float(full_rows[k]["real"]), float(full_rows[k]["imaginary"])) for k in range(n)]
		reference = direct_dft(samples)
		l1 = sum(abs(value) for value in samples)
		coefficient_tolerance = 64 * EPSILON * n * max(1.0, l1)
		if not math.isclose(float(validation_row["coefficientTolerance"]), coefficient_tolerance, rel_tol=1e-12, abs_tol=1e-24):
			raise ValueError(f"FD1 coefficient tolerance differs from frozen rule: {series_id}")
		symmetry_error = 0.0
		for k, coefficient in enumerate(coefficients):
			row = full_rows[k]
			frequency = signed_frequency(k, n)
			if abs(frequency - float(row["signedCyclesPerObservation"])) > 1e-15 or abs(2 * math.pi * frequency - float(row["angularFrequencyRadiansPerObservation"])) > 1e-14:
				raise ValueError(f"FD1 signed frequency indexing mismatch: {series_id}/{k}")
			full_amplitude = abs(coefficient)
			_, full_phase, full_phase_status = amplitude_phase(coefficient, n, k, 1e-12 * max(1.0, max(abs(value) for value in samples)))
			stored_full_phase = None if row["phaseRadians"] == NULL else float(row["phaseRadians"])
			if abs(float(row["magnitude"]) - full_amplitude) > 1e-12 or abs(float(row["spectralEnergyPerBin"]) - abs(coefficient) ** 2 / n) > 1e-12 or row["phaseStatus"] != full_phase_status or (full_phase is None) != (stored_full_phase is None) or (full_phase is not None and abs(wrapped_phase(full_phase - stored_full_phase)) > 1e-12):
				raise ValueError(f"FD1 full-spectrum magnitude, energy, or phase mismatch: {series_id}/{k}")
			error = abs(coefficient - reference[k])
			stored_reference = complex(float(row["directReferenceReal"]), float(row["directReferenceImaginary"]))
			if error > coefficient_tolerance or abs(stored_reference - reference[k]) > 1e-12 or abs(float(row["directDftAbsoluteError"]) - error) > 1e-12:
				raise ValueError(f"FD1 direct DFT coefficient reconciliation failed: {series_id}/{k}")
			symmetry_error = max(symmetry_error, abs(coefficients[(n - k) % n] - coefficient.conjugate()))
			if (row["isDc"] == "true") != (k == 0) or (row["isNyquist"] == "true") != (n % 2 == 0 and k == n // 2):
				raise ValueError(f"FD1 DC/Nyquist flag mismatch: {series_id}/{k}")
		time_energy = sum(value * value for value in samples)
		frequency_energy = sum(abs(value) ** 2 / n for value in coefficients)
		energy_error = abs(time_energy - frequency_energy)
		energy_tolerance = 64 * EPSILON * n * max(1.0, time_energy)
		max_amplitude_error = 0.0
		max_power_error = 0.0
		threshold = 1e-12 * max(1.0, max(abs(value) for value in samples))
		for k in range(n // 2 + 1):
			coefficient = coefficients[k]
			amplitude, phase, phase_status = amplitude_phase(coefficient, n, k, threshold)
			row = one_sided.get((series_id, k))
			if row is None:
				raise ValueError(f"FD1 one-sided bin missing: {series_id}/{k}")
			power = abs(coefficient) ** 2 / n**2 * (1 if k == 0 or (n % 2 == 0 and k == n // 2) else 2)
			if abs(k / n - float(row["cyclesPerObservation"])) > 1e-15 or abs(2 * math.pi * k / n - float(row["angularFrequencyRadiansPerObservation"])) > 1e-14:
				raise ValueError(f"FD1 one-sided frequency indexing mismatch: {series_id}/{k}")
			if abs(complex(float(row["complexReal"]), float(row["complexImaginary"])) - coefficient) > 1e-12 or abs(float(row["magnitude"]) - abs(coefficient)) > 1e-12 or abs(amplitude - float(row["oneSidedAmplitude"])) > 1e-12 or abs(power - float(row["meanSquarePowerPerBin"])) > 1e-12 or row["phaseStatus"] != phase_status:
				raise ValueError(f"FD1 one-sided scale or phase status mismatch: {series_id}/{k}")
			stored_phase = None if row["amplitudePhaseRadians"] == NULL else float(row["amplitudePhaseRadians"])
			if (phase is None) != (stored_phase is None) or (phase is not None and abs(wrapped_phase(phase - stored_phase)) > 1e-12):
				raise ValueError(f"FD1 one-sided phase convention mismatch: {series_id}/{k}")
			if (row["isDc"] == "true") != (k == 0) or (row["isNyquist"] == "true") != (n % 2 == 0 and k == n // 2):
				raise ValueError(f"FD1 one-sided DC/Nyquist flag mismatch: {series_id}/{k}")
			max_amplitude_error = max(max_amplitude_error, abs(amplitude - float(row["tensorSpaceAmplitude"])))
			max_power_error = max(max_power_error, abs(power - float(row["tensorSpacePowerPerBin"])))
		known = expected_coefficients(series_id, n)
		known_error = None if known is None else max(abs(coefficients[k] - value) for k, value in known.items())
		if known is not None:
			for k in range(n):
				if k not in known and abs(coefficients[k]) > coefficient_tolerance:
					known_error = max(known_error, abs(coefficients[k]))
		parseval_time = float(validation_row["parsevalTimeEnergy"])
		parseval_frequency = float(validation_row["parsevalFrequencyEnergy"])
		parseval_tolerance = 64 * EPSILON * n * max(1.0, time_energy)
		if energy_error > energy_tolerance or abs(parseval_time - time_energy) > 1e-12 * max(1.0, time_energy) or abs(parseval_frequency - frequency_energy) > 1e-12 * max(1.0, time_energy) or abs(float(validation_row["parsevalAbsoluteError"]) - energy_error) > 1e-12 * max(1.0, time_energy) or abs(float(validation_row["parsevalTolerance"]) - parseval_tolerance) > 1e-24:
			raise ValueError(f"FD1 Parseval reconciliation failed: {series_id}")
		if abs(float(validation_row["directDftMaxAbsoluteError"]) - max(abs(coefficients[k] - reference[k]) for k in range(n))) > 1e-12 or abs(float(validation_row["conjugateSymmetryMaxError"]) - symmetry_error) > 1e-12 or abs(float(validation_row["oneSidedAmplitudeMaxError"]) - max_amplitude_error) > 1e-12 or abs(float(validation_row["tensorSpacePowerMaxError"]) - max_power_error) > 1e-12:
			raise ValueError(f"FD1 recorded mathematical validation metrics mismatch: {series_id}")
		if validation_row["status"] != "passed" or max(abs(coefficients[k] - reference[k]) for k in range(n)) > coefficient_tolerance or symmetry_error > coefficient_tolerance or energy_error > energy_tolerance or max_amplitude_error > 2 * coefficient_tolerance / n or max_power_error > energy_tolerance / n**2:
			raise ValueError(f"FD1 mathematical validation status or tolerance failed: {series_id}")
		if validation_row["knownCoefficientStatus"] != ("not-applicable" if known is None else "passed") or (known is None) != (validation_row["knownCoefficientMaxError"] == NULL):
			raise ValueError(f"FD1 analytical control coefficient status mismatch: {series_id}")
		if known is not None and (abs(float(validation_row["knownCoefficientMaxError"]) - known_error) > 1e-12 or known_error > coefficient_tolerance):
			raise ValueError(f"FD1 analytical control coefficient mismatch: {series_id}")
		if series_id == "C09":
			largest_bin = max(range(n // 2 + 1), key=lambda k: abs(coefficients[k]))
			leakage = 1 - sum(abs(coefficients[k]) ** 2 for k in {2, 3, n - 2, n - 3}) / (n * time_energy)
			if abs(float(validation_row["nonBinInputFrequency"]) - 2.5 / n) > 1e-15 or abs(float(validation_row["nonBinLargestBinFrequency"]) - largest_bin / n) > 1e-15 or abs(float(validation_row["nonBinLeakagePowerFraction"]) - leakage) > 1e-12:
				raise ValueError("FD1 non-bin-centered leakage record mismatch")
		elif any(validation_row[key] != NULL for key in ("nonBinInputFrequency", "nonBinLargestBinFrequency", "nonBinLeakagePowerFraction")):
			raise ValueError(f"Unexpected non-bin leakage values: {series_id}")
		metrics = reconstruction[series_id]
		if int(metrics["sampleCount"]) != n:
			raise ValueError(f"FD1 reconstruction sample count mismatch: {series_id}")
		computed_metrics = reconstruction_measurements(samples, coefficients)
		for key in ("timeEnergy", "spectralEnergy", "energyAbsoluteError", "maxAbsoluteError", "meanAbsoluteError", "rootMeanSquaredError", "maxImaginaryResidual"):
			value = computed_metrics[key]
			if not math.isclose(float(metrics[key]), value, rel_tol=1e-12, abs_tol=1e-24):
				raise ValueError(f"FD1 reconstruction metric mismatch: {series_id}/{key}")
		stored_relative = None if metrics["relativeL2Error"] == NULL else float(metrics["relativeL2Error"])
		relative = computed_metrics["relativeL2Error"]
		if (relative is None) != (stored_relative is None) or (relative is not None and not math.isclose(relative, stored_relative, rel_tol=1e-12, abs_tol=1e-24)):
			raise ValueError(f"FD1 reconstruction relative error mismatch: {series_id}")
		if computed_metrics["status"] != "passed" or metrics["status"] != computed_metrics["status"]:
			raise ValueError(f"FD1 independently recomputed reconstruction acceptance failed: {series_id}")
	fixture_rows = table_rows["fixture_demo.csv.gz"]
	if len(fixture_rows) != 120:
		raise ValueError("FD1 fixture demonstration row count mismatch")
	for fixture_id, pin in FIXTURE_PINS.items():
		source_rows = _fixture_source_rows(fixture_id, repo_root)
		rows = [row for row in fixture_rows if row["fixtureId"] == fixture_id]
		if len(rows) != 40:
			raise ValueError(f"FD1 fixture demonstration coordinates missing: {fixture_id}")
		warmup = source_rows[399]
		for index, row in enumerate(rows):
			ordinal = index + 400
			source = source_rows[ordinal]
			value = float(source["Close"])
			previous = float(warmup["Close"]) if index == 0 else float(source_rows[ordinal - 1]["Close"])
			expected = (value + previous) / 2
			if (int(row["scheduledSessionOrdinal"]), int(row["eligibleObservationCoordinate"]), int(row["physicalSourceRow"]), row["sessionDate"], row["dataAvailableAtUtc"], row["providerRevisionId"], int(row["warmupOrdinal"]), int(row["warmupPhysicalSourceRow"]), row["warmupSessionDate"], row["warmupDataAvailableAtUtc"], row["warmupProviderRevisionId"], row["sourceFile"], row["sourceSha256"], row["sourceIdentity"], row["datasetFingerprint"], row["fixtureManifestIdentity"], row["fixtureManifestSha256"], row["transformation"], int(row["supportCount"]), row["availabilityBoundaryUtc"]) != (ordinal, ordinal, ordinal + 2, source["Date"], source["DataAvailableAtUtc"], source["ProviderRevisionId"], 399, 401, warmup["Date"], warmup["DataAvailableAtUtc"], warmup["ProviderRevisionId"], pin["file"], pin["sha256"], pin["sourceIdentity"], pin["sourceIdentity"], pin["manifestIdentity"], pin["manifestSha256"], "trailing-MA-2", 2, source["DataAvailableAtUtc"]):
				raise ValueError(f"FD1 fixture coordinate or provenance mismatch: {fixture_id}/{ordinal}")
			if abs(float(row["warmupClose"]) - float(warmup["Close"])) > 1e-12 or abs(float(row["identityValue"]) - value) > 1e-12 or abs(float(row["ma2Value"]) - expected) > 1e-12:
				raise ValueError(f"FD1 fixture value/warm-up mismatch: {fixture_id}/{ordinal}")
			warmup_available = datetime.datetime.fromisoformat(warmup["DataAvailableAtUtc"].replace("Z", "+00:00"))
			current_available = datetime.datetime.fromisoformat(source["DataAvailableAtUtc"].replace("Z", "+00:00"))
			if warmup_available > current_available:
				raise ValueError(f"FD1 fixture MA-2 warm-up is future information: {fixture_id}/{ordinal}")
	ma2 = table_rows["ma2_comparison.csv.gz"]
	if sum(row["rowKind"] == "signal" for row in ma2) != 7 or sum(row["rowKind"] == "component" for row in ma2) != 6:
		raise ValueError("FD1 MA-2 comparison row inventory mismatch")
	for row in ma2:
		input_id = row["inputSeriesId"]
		output_id = row["outputSeriesId"]
		if output_id != input_id + "-MA2":
			raise ValueError(f"FD1 MA-2 output association mismatch: {input_id}")
		if row["rowKind"] == "signal":
			input_values = _series_samples(input_id, repo_root, cache)
			output_values = _series_samples(output_id, repo_root, cache)
			input_energy = sum(value * value for value in input_values)
			output_energy = sum(value * value for value in output_values)
			if row["status"] != "measured; descriptive; matched support" or abs(float(row["inputEnergy"]) - input_energy) > 1e-10 or abs(float(row["outputEnergy"]) - output_energy) > 1e-10:
				raise ValueError(f"FD1 MA-2 signal energy mismatch: {input_id}")
			if input_energy and abs(float(row["energyRatio"]) - output_energy / input_energy) > 1e-12:
				raise ValueError(f"FD1 MA-2 signal energy ratio mismatch: {input_id}")
			continue
		component_spec = {
			("M01", "period-20"): (0.05, 2),
			("M02", "period-4"): (0.25, 10),
			("M03", "dc"): (0.0, 0),
			("M03", "period-20"): (0.05, 2),
			("M03", "period-4"): (0.25, 10),
			("M04", "alternating-nyquist"): (0.5, 20),
		}.get((input_id, row["component"]))
		if component_spec is None:
			raise ValueError(f"FD1 unexpected MA-2 component: {input_id}/{row['component']}")
		frequency, bin_index = component_spec
		if int(row["binIndex"]) != bin_index or abs(float(row["frequencyCyclesPerObservation"]) - frequency) > 1e-15:
			raise ValueError(f"FD1 MA-2 component coordinate mismatch: {input_id}/{row['component']}")
		input_coefficient = complex(float(complex_by_series[input_id][bin_index]["real"]), float(complex_by_series[input_id][bin_index]["imaginary"]))
		output_coefficient = complex(float(complex_by_series[output_id][bin_index]["real"]), float(complex_by_series[output_id][bin_index]["imaginary"]))
		input_values = _series_samples(input_id, repo_root, cache)
		output_values = _series_samples(output_id, repo_root, cache)
		input_amplitude, input_phase, input_phase_status = amplitude_phase(input_coefficient, len(input_values), bin_index, 1e-12 * max(1.0, max(abs(value) for value in input_values)))
		output_amplitude, output_phase, output_phase_status = amplitude_phase(output_coefficient, len(output_values), bin_index, 1e-12 * max(1.0, max(abs(value) for value in output_values)))
		measured = output_coefficient / input_coefficient if abs(input_coefficient) else None
		frequency = float(row["frequencyCyclesPerObservation"])
		ideal = 0j if frequency == 0.5 else (1 + complex(math.cos(-2 * math.pi * frequency), math.sin(-2 * math.pi * frequency))) / 2
		stored_measured = complex(float(row["measuredGainReal"]), float(row["measuredGainImaginary"]))
		stored_ideal = complex(float(row["idealGainReal"]), float(row["idealGainImaginary"]))
		if abs(stored_ideal - ideal) > 1e-12 or measured is None or abs(stored_measured - measured) > 1e-12 or abs(float(row["complexResponseError"]) - abs(measured - ideal)) > 1e-12 or abs(measured - ideal) > 1e-11 or row["status"] != "passed":
			raise ValueError(f"FD1 MA-2 analytical response tolerance failed: {row['scenarioId']}/{row['component']}")
		if abs(float(row["inputAmplitude"]) - input_amplitude) > 1e-12 or abs(float(row["outputAmplitude"]) - output_amplitude) > 1e-12 or abs(float(row["amplitudeRetention"]) - output_amplitude / input_amplitude) > 1e-12 or abs(float(row["idealAmplitude"]) - abs(ideal)) > 1e-12:
			raise ValueError(f"FD1 MA-2 amplitude retention mismatch: {input_id}/{row['component']}")
		phase_displacement = None if input_phase is None or output_phase is None else wrapped_phase(output_phase - input_phase)
		stored_displacement = None if row["phaseDisplacementRadians"] == NULL else float(row["phaseDisplacementRadians"])
		stored_input_phase = None if row["inputPhaseRadians"] == NULL else float(row["inputPhaseRadians"])
		stored_output_phase = None if row["outputPhaseRadians"] == NULL else float(row["outputPhaseRadians"])
		stored_ideal_phase = None if row["idealPhaseRadians"] == NULL else float(row["idealPhaseRadians"])
		ideal_phase = None if abs(ideal) <= 1e-12 else math.atan2(ideal.imag, ideal.real)
		if row["phaseStatus"] != ("unresolved-output" if output_phase_status != "resolved" else ("resolved" if input_phase_status == "resolved" else "unresolved-input")) or (input_phase is None) != (stored_input_phase is None) or (input_phase is not None and abs(wrapped_phase(input_phase - stored_input_phase)) > 1e-12) or (output_phase is None) != (stored_output_phase is None) or (output_phase is not None and abs(wrapped_phase(output_phase - stored_output_phase)) > 1e-12) or (phase_displacement is None) != (stored_displacement is None) or (phase_displacement is not None and abs(wrapped_phase(phase_displacement - stored_displacement)) > 1e-12) or (ideal_phase is None) != (stored_ideal_phase is None) or (ideal_phase is not None and abs(wrapped_phase(ideal_phase - stored_ideal_phase)) > 1e-12):
			raise ValueError(f"FD1 MA-2 phase displacement mismatch: {input_id}/{row['component']}")
		expected_reference = None if row["component"] == "dc" else CP24_IDENTITY
		if row["acceptedReferenceIdentity"] != (NULL if expected_reference is None else expected_reference) or (row["acceptedReferenceTable"] == NULL) != (expected_reference is None):
			raise ValueError(f"FD1 MA-2 accepted-reference association mismatch: {input_id}/{row['component']}")


def verify_package(package: Path, repo_root: Path = REPO_ROOT, git_root: Path = REPO_ROOT,
			   accepted_complete: bool = False, report_copy: Path | None = None,
			   expected_identity: str | None = ACCEPTED_ANALYSIS_IDENTITY,
			   expected_manifest_sha256: str | None = ACCEPTED_MANIFEST_SHA256) -> dict:
	package = package.resolve()
	manifest_path = package / "analysis_manifest.v1.json"
	if not manifest_path.is_file():
		raise ValueError("FD1 manifest is missing")
	manifest_sha256 = file_identity(manifest_path)[0]
	if expected_manifest_sha256 is not None:
		if not isinstance(expected_manifest_sha256, str) or re.fullmatch(r"[0-9a-f]{64}", expected_manifest_sha256) is None:
			raise ValueError("FD1 expected accepted-package manifest SHA-256 is malformed")
		if manifest_sha256 != expected_manifest_sha256:
			raise ValueError("FD1 accepted-package manifest SHA-256 mismatch")
	if expected_identity is not None:
		if not isinstance(expected_identity, str):
			raise ValueError("FD1 expected accepted-package identity is malformed")
		prefix, separator, identity_digest = expected_identity.rpartition(":")
		if separator != ":" or prefix != IDENTITY_SCHEMA or re.fullmatch(r"[0-9a-f]{64}", identity_digest) is None:
			raise ValueError("FD1 expected accepted-package identity is malformed")
	if accepted_complete:
		if expected_identity != ACCEPTED_ANALYSIS_IDENTITY or expected_manifest_sha256 != ACCEPTED_MANIFEST_SHA256:
			raise ValueError("FD1 accepted-complete verification requires the pinned accepted identity and manifest digest")
		if report_copy is None or report_copy.resolve() != REPORT_PATH.resolve():
			raise ValueError("FD1 accepted-complete verification requires the exact accepted R1 report copy")
	manifest = json.loads(manifest_path.read_text(encoding="utf-8"), parse_constant=_reject_json_constant)
	_validate_finite_manifest(manifest)
	material_keys = {"schema", "schemaVersion", "candidateStatus", "expectations", "acceptedPrerequisites", "fixtureInputs", "selection", "implementation", "tables", "charts", "checks"}
	if set(manifest) != material_keys | {"identityMaterial", "analysisIdentity", "report"}:
		raise ValueError("FD1 manifest has missing or unexpected fields")
	report = manifest["report"]
	if not isinstance(report, dict) or report.get("path") not in REPORT_COPIES or report.get("copyPath") != report.get("path"):
		raise ValueError("FD1 report-copy association path/identity mismatch")
	corrected = report["path"] == REPORT_COPY
	chart_sources = CHART_SOURCES if corrected else LEGACY_CHART_SOURCES
	material = manifest["identityMaterial"]
	if not isinstance(material, dict) or set(material) != material_keys or any(manifest.get(key) != material[key] for key in material_keys):
		raise ValueError("FD1 duplicated identity material mismatch")
	identity = f"{IDENTITY_SCHEMA}:{sha256(canonical_json(material))}"
	if manifest["analysisIdentity"] != identity or material["schema"] != SCHEMA or material["schemaVersion"] != 1 or material["candidateStatus"] != "candidate-awaiting-architectural-review":
		raise ValueError("FD1 analysis identity/schema/status mismatch")
	if expected_identity is not None and identity != expected_identity:
		raise ValueError("FD1 accepted-package identity mismatch")
	if material["acceptedPrerequisites"].get("analysisIdentity") != CP24_IDENTITY or material["acceptedPrerequisites"].get("manifestSha256") != CP24_MANIFEST_SHA256 or material["acceptedPrerequisites"].get("reportSha256") != CP24_REPORT_SHA256:
		raise ValueError("FD1 accepted CP2.4 prerequisite pins mismatch")
	if material["acceptedPrerequisites"].get("historicalPrerequisiteVerification") != {
		"verificationMode": "recorded-evidence-validated-not-rerun", "freshPrerequisiteVerificationPerformed": False,
		"acceptedCompleteReportAssociated": True,
	}:
		raise ValueError("FD1 historical prerequisite verification mode is misreported")
	if material["acceptedPrerequisites"].get("reportCopy") != "Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_4/A2_1_2_2A_3_3_CP2_4_CROSS_FAMILY_SYNTHESIS_R1.md":
		raise ValueError("FD1 accepted CP2.4 report association path mismatch")
	reference_tables = material["acceptedPrerequisites"].get("referenceTables")
	if not isinstance(reference_tables, dict) or set(reference_tables) != set(CP24_REFERENCE_TABLES) or any(
		any(reference_tables[name].get(key) != value for key, value in pin.items()) for name, pin in CP24_REFERENCE_TABLES.items()
	):
		raise ValueError("FD1 accepted CP2.4 analytical reference table pins mismatch")
	expectation = material["expectations"]
	if expectation.get("path") != EXPECTATIONS_PATH or expectation.get("revision") != EXPECTATIONS_REVISION:
		raise ValueError("FD1 frozen expectations association mismatch")
	expected_bytes = subprocess.run(["git", "show", f"{expectation['revision']}:{EXPECTATIONS_PATH}"], cwd=git_root, check=True, capture_output=True).stdout
	if expectation["path"] != EXPECTATIONS_PATH or expectation["revision"] != EXPECTATIONS_REVISION or (expectation["sha256"], expectation["bytes"]) != (sha256(expected_bytes), len(expected_bytes)):
		raise ValueError("FD1 frozen expectations association mismatch")
	if material["selection"].get("sampleLengths") != [15, 16, 32, 40] or material["selection"].get("fixtureWindow") != {"fixtures": list(FIXTURE_PINS), "variant": "baseline", "firstOrdinal": 400, "lastOrdinal": 439, "warmupOrdinal": 399}:
		raise ValueError("FD1 protocol selection mismatch")
	if material["selection"].get("tolerances") != {"coefficientAndInverseAbs": "64*2^-52*N*max(1,sum(abs(x)))", "energyAbs": "64*2^-52*N*max(1,sum(x^2))", "ma2ComplexResponseAbs": "1e-11"}:
		raise ValueError("FD1 frozen numerical tolerance declaration mismatch")
	implementation = material["implementation"]
	_verify_implementation_provenance(implementation, git_root)
	table_records = material["tables"]
	if [row.get("path") for row in table_records] != list(TABLE_HEADERS):
		raise ValueError("FD1 table inventory mismatch")
	expected_artifacts = {"analysis_manifest.v1.json", *TABLE_HEADERS, *chart_sources}
	actual = {entry.name for entry in package.iterdir() if entry.is_file()}
	if actual != expected_artifacts or any(entry.is_dir() for entry in package.iterdir()):
		raise ValueError("FD1 package has missing, extra, or nested artifacts")
	table_rows = {}
	for record in table_records:
		name = _safe_name(record.get("path"), set(TABLE_HEADERS), "table")
		raw = (package / name).read_bytes()
		if (sha256(raw), len(raw)) != (record.get("sha256"), record.get("bytes")):
			raise ValueError(f"FD1 raw table digest mismatch: {name}")
		decoded = gzip.decompress(raw)
		if (sha256(decoded), len(decoded)) != (record.get("contentSha256"), record.get("contentBytes")):
			raise ValueError(f"FD1 decoded table digest mismatch: {name}")
		reader = csv.reader(io.StringIO(decoded.decode("utf-8"), newline=""))
		rows = list(reader)
		if not rows or rows[0] != list(TABLE_HEADERS[name]) or len(rows[0]) != len(set(rows[0])):
			raise ValueError(f"FD1 table schema/header mismatch: {name}")
		if len(rows) - 1 != EXPECTED_ROWS[name] or record.get("rowCount") != EXPECTED_ROWS[name] or record.get("headers") != list(TABLE_HEADERS[name]):
			raise ValueError(f"FD1 table row-count/schema mismatch: {name}")
		if any(len(row) != len(TABLE_HEADERS[name]) for row in rows[1:]):
			raise ValueError(f"FD1 malformed CSV row: {name}")
		table_rows[name] = [dict(zip(rows[0], row)) for row in rows[1:]]
	_verify_result_tables(table_rows, repo_root)
	chart_records = material["charts"]
	if [row.get("path") for row in chart_records] != list(chart_sources):
		raise ValueError("FD1 chart inventory mismatch")
	for record in chart_records:
		name = _safe_name(record.get("path"), set(chart_sources), "chart")
		target = package / name
		if file_identity(target) != (record.get("sha256"), record.get("bytes")):
			raise ValueError(f"FD1 chart digest mismatch: {name}")
		if record.get("sourceTables") != list(chart_sources[name]):
			raise ValueError(f"FD1 chart-source association mismatch: {name}")
		if corrected:
			_verify_corrected_chart_content(name, target, table_rows)
	fixture_inputs = material["fixtureInputs"]
	if set(fixture_inputs) != set(FIXTURE_PINS):
		raise ValueError("FD1 fixture input inventory mismatch")
	for fixture_id, pin in FIXTURE_PINS.items():
		item = fixture_inputs[fixture_id]
		for key in ("file", "sha256", "sourceIdentity", "manifestIdentity", "manifestSha256"):
			if item.get(key) != pin[key]:
				raise ValueError(f"FD1 frozen fixture identity mismatch: {fixture_id}/{key}")
		if item.get("datasetFingerprint") != pin["sourceIdentity"] or item.get("acceptedExperimentManifestIdentity") != pin["manifestIdentity"] or item.get("acceptedExperimentManifestSha256") != pin["manifestSha256"]:
			raise ValueError(f"FD1 accepted fixture source association mismatch: {fixture_id}")
		if file_identity(repo_root / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_1_source_fixtures" / pin["file"])[0] != pin["sha256"]:
			raise ValueError(f"FD1 repository fixture digest mismatch: {fixture_id}")
	fixture_evidence = repo_root / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_1_source_fixtures"
	for path, digest in (("long_history_frozen_fixture_manifest.v1.json", FROZEN_MANIFEST_SHA256),
						 ("long_history_source_manifest.v1.json", SOURCE_MANIFEST_SHA256),
						 ("long_history_session_dates.txt", DATE_LIST_SHA256)):
		if file_identity(fixture_evidence / path)[0] != digest:
			raise ValueError(f"FD1 accepted fixture evidence digest mismatch: {path}")
	if report.get("scientificReportAssociation") != identity:
		raise ValueError("FD1 report-copy association path/identity mismatch")
	if accepted_complete and (report.get("path") != REPORT_COPY or report.get("copyPath") != REPORT_COPY or
		report.get("sha256") != ACCEPTED_REPORT_SHA256 or report.get("bytes") != ACCEPTED_REPORT_BYTES or
		report.get("copySha256") != ACCEPTED_REPORT_SHA256 or report.get("copyBytes") != ACCEPTED_REPORT_BYTES):
		raise ValueError("FD1 accepted report identity, path, or byte size differs from the accepted pin")
	report_path = repo_root / PurePosixPath(report["path"])
	if file_identity(report_path) != (report.get("sha256"), report.get("bytes")) or (report.get("copySha256"), report.get("copyBytes")) != (report.get("sha256"), report.get("bytes")):
		raise ValueError("FD1 manifest-bound report-copy bytes mismatch")
	if report_path.read_bytes().startswith(b"\xef\xbb\xbf") or b"\r" in report_path.read_bytes():
		raise ValueError("FD1 report must use UTF-8 without BOM and LF")
	if accepted_complete:
		if report_path.resolve() != REPORT_PATH.resolve():
			raise ValueError("FD1 accepted-complete verification requires the exact accepted R1 report path")
	if report_copy is not None:
		if report_copy.resolve() != report_path.resolve() or file_identity(report_copy) != (report.get("copySha256"), report.get("copyBytes")) or report_copy.read_bytes() != report_path.read_bytes():
			raise ValueError("FD1 repository report copy raw bytes differ")
	checks = material["checks"]
	required_check_fields = {"seriesCount", "complexCoefficientRows", "oneSidedRows", "reconstructionRows", "passedMathematicalSeries", "maxDirectDftError", "maxParsevalError", "maxReconstructionError", "acceptedFixtureCount", "matchedFixtureCoordinates", "ma2ResponsesCompared", "unexpected"}
	if not isinstance(checks, dict) or set(checks) != required_check_fields:
		raise ValueError("FD1 mathematical/reconstruction summary fields are incomplete")
	recon_rows = table_rows["reconstruction_metrics.csv.gz"]
	validation_rows = table_rows["mathematical_validation.csv.gz"]
	for key, actual_value in (("maxDirectDftError", max(float(row["directDftMaxAbsoluteError"]) for row in validation_rows)),
							  ("maxParsevalError", max(float(row["parsevalAbsoluteError"]) for row in validation_rows)),
							  ("maxReconstructionError", max(float(row["maxAbsoluteError"]) for row in recon_rows))):
		if isinstance(checks[key], bool) or not isinstance(checks[key], (int, float)) or not math.isclose(checks[key], actual_value, rel_tol=1e-12, abs_tol=1e-24):
			raise ValueError(f"FD1 recorded numerical summary mismatch: {key}")
	if checks.get("seriesCount") != 24 or checks.get("passedMathematicalSeries") != sum(row["status"] == "passed" for row in validation_rows) or checks.get("passedMathematicalSeries") != 24 or checks.get("complexCoefficientRows") != len(table_rows["complex_spectra.csv.gz"]) or checks.get("complexCoefficientRows") != 781 or checks.get("oneSidedRows") != len(table_rows["one_sided_spectra.csv.gz"]) or checks.get("oneSidedRows") != 413 or checks.get("reconstructionRows") != len(recon_rows) or checks.get("reconstructionRows") != 24 or checks.get("acceptedFixtureCount") != len(FIXTURE_PINS) or checks.get("matchedFixtureCoordinates") != len(table_rows["fixture_demo.csv.gz"]) or checks.get("matchedFixtureCoordinates") != 120 or checks.get("ma2ResponsesCompared") != sum(row["rowKind"] == "component" for row in table_rows["ma2_comparison.csv.gz"]) or checks.get("ma2ResponsesCompared") != 6 or checks.get("unexpected") != 0:
		raise ValueError("FD1 verification/reconciliation counts mismatch")
	_verify_original_candidate_preserved(table_records, corrected)
	return {"analysisIdentity": identity, "packageIntegrity": "passed", "reportAssociated": True,
			"verificationMode": "accepted-complete" if accepted_complete else "package-only-with-manifest-bound-report-copy",
			"acceptedComplete": accepted_complete,
			"identityVerification": "accepted-package" if expected_identity == ACCEPTED_ANALYSIS_IDENTITY else ("pinned-package" if expected_identity is not None else "internal-consistency"),
			"acceptedPackageIdentityPinned": expected_identity == ACCEPTED_ANALYSIS_IDENTITY,
			"acceptedManifestDigestPinned": expected_manifest_sha256 == ACCEPTED_MANIFEST_SHA256,
			"repositoryReportCopyVerified": True, "acceptedPrerequisiteVerification": "recorded-and-validated-not-rerun",
			"seriesCount": checks["seriesCount"], "mathematicalControlsPassed": checks["passedMathematicalSeries"],
			"tableCount": len(TABLE_HEADERS), "chartCount": len(chart_sources), "fixtureRows": checks["matchedFixtureCoordinates"]}


def main(argv: list[str] | None = None) -> int:
	parser = argparse.ArgumentParser(description=__doc__)
	sub = parser.add_subparsers(dest="command", required=True)
	build = sub.add_parser("build")
	build.add_argument("--output", type=Path, default=CORRECTED_RESULTS_DIR)
	build.add_argument("--report-copy", type=Path, default=REPORT_PATH)
	build.add_argument("--fixture-dir", type=Path, default=FIXTURE_DIR)
	build.add_argument("--accepted-package", type=Path, default=CP24_DIR)
	verify = sub.add_parser("verify")
	verify.add_argument("--package", type=Path, default=CORRECTED_RESULTS_DIR)
	verify.add_argument("--accepted-complete", action="store_true")
	verify.add_argument("--report-copy", type=Path)
	verify.add_argument("--expected-identity", default=ACCEPTED_ANALYSIS_IDENTITY)
	verify.add_argument("--expected-manifest-sha256", default=ACCEPTED_MANIFEST_SHA256)
	args = parser.parse_args(argv)
	if args.command == "build":
		result = build_package(args.output, args.report_copy, args.fixture_dir, args.accepted_package)
	else:
		result = verify_package(args.package, accepted_complete=args.accepted_complete, report_copy=args.report_copy,
			expected_identity=args.expected_identity, expected_manifest_sha256=args.expected_manifest_sha256)
	print(json.dumps(result, sort_keys=True, indent=2))
	return 0


if __name__ == "__main__":
	raise SystemExit(main())
