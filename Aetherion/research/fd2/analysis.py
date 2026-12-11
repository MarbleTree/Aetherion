#!/usr/bin/env python3
"""Bounded FD2 experiment runner, evidence packager, and independent verifier."""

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
import platform
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path, PurePosixPath, PureWindowsPath

ROOT = Path(__file__).resolve().parents[3]
WORK = Path(__file__).resolve().parent
FIXTURE_DIR = ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_1_source_fixtures"
CP24_DIR = Path(r"D:\Aetherion-Cp1Artifacts\study\cp2_4-v1-r1")
OUTPUT_DIR = WORK / "results-r1"
REPORT_RELATIVE = "Aetherion/docs/evidence/FD2/FD2_SCIENTIFIC_REPORT_R1.md"
REPORT_COPY = ROOT / PurePosixPath(REPORT_RELATIVE)
EXPECTATIONS_RELATIVE = "Aetherion/docs/evidence/FD2/EXPECTATIONS_V1.md"
EXPECTATIONS_REVISION = "878a225f34c192186d222c9c8c5ad2428cf2562b"
START_REVISION = "f8a163f88b4139e47aead06c05e3386289a53e0c"
IDENTITY_SCHEMA = "aetherion.a2.fd2.smoothing-spectral-preservation.v1"
MANIFEST_SCHEMA = "aetherion.a2.fd2.manifest.v1"
NULL = r"\N"
EPSILON = 2.0**-52
MA_WIDTHS = {"identity": 1, "trailing_ma2": 2, "trailing_ma3": 3, "trailing_ma5": 5}
METHODS = tuple(MA_WIDTHS)
CP24_IDENTITY = "aetherion.a2.long-history-cp2-4-cross-family-synthesis.v1:bff16e73febd84bab6fdddbe34c5823620b0f48fcd09467cc253fdf0ec8baaad"
CP24_MANIFEST_SHA256 = "23d1d738a724a1b5de4e156cf8bc97430f5936e9caf5063246164066d84a05c1"
CP24_REPORT_SHA256 = "9623008885e40ad659e977ced5e9bd8dd30a82c1a7b66451c88b297769dcaa3b"
CP24_REPORT_BYTES = 10003
FD1_IDENTITY = "aetherion.a2.fd1.fft-mathematical-controls.v1:9c128cd6c523beda4ea840477927b5ed33769aa4e3f1bde513544bf4884034f2"
FD1_MANIFEST_SHA256 = "0222f07ebe490fc9833a26649ec00cdcf03c3a6b87e77777ea61aff8fa7260f2"
FD1_REPORT_SHA256 = "3c79e123229518fe864d83dfc7db3f4bf330cfbb59e1596cdef3fc13a3644aca"
FD1_REPORT_BYTES = 8172
FROZEN_MANIFEST_SHA256 = "707ed89d9c4bf32232cbe62b42bde983ab0be0258a72d4f711a8a8a22f907aaa"
SOURCE_MANIFEST_SHA256 = "de2cf7ed9319b7a614a9dc9ab8ffcb782683f8030aa09c27698d9ffc7bcaae65"
DATE_LIST_SHA256 = "9bc40a62507b6cccd2afbcf47d6018ab847da653c43a2be2eef9fb9ea37463e6"
FIXTURE_PINS = {
	"L04": {"file": "L04.csv", "sha256": "060ad968f29b4127f71742ab205da2e4e90cf76eb6431f102ce8c042ad90387f", "sourceIdentity": "aetherion.a1.historical-import.v1:266f88fdc4baa754a4861a68322f0e64d3e4932738863bbeef752df27224247c", "manifestIdentity": "aetherion.a2.segmented-manifest.v1:942bcb31de3b8b8e0f888b80dd534cc0eac13acfedab181d375b0694b5e2fd3c", "manifestSha256": "ae534ee58ce17111520cbaafe28ef1c484066ad75d40091afe6a4a93cc064cdc"},
	"L05": {"file": "L05.csv", "sha256": "267950511f8382902ecbd5bbe417f935d4b08fa7798689586c61544296f1380a", "sourceIdentity": "aetherion.a1.historical-import.v1:d69dfd562756d5dcb1bfa9204bfd7749c392b58fee49b261686ead7f923abe70", "manifestIdentity": "aetherion.a2.segmented-manifest.v1:2138e0e6e5403e5d8a3ca933f5913791e4c6815bfd9f59d05aa31c7f3565143e", "manifestSha256": "e6184c1e59b83c0457ad65b8c48d143444134ea586324e0b866c2dbaafd15f10"},
	"L06": {"file": "L06.csv", "sha256": "8920c3b7706f17a36589c6389ebed1ffcd1f04b07109ce9516c8ec5e51ca691a", "sourceIdentity": "aetherion.a1.historical-import.v1:918675ca52d92553183613a02271740a2a09f5fa38d1078125c90c29c911365a", "manifestIdentity": "aetherion.a2.segmented-manifest.v1:fea1a5525a3570c6875efda76f31b0c550bc0e26b9d53e1ca2ef67b0d60e5bbd", "manifestSha256": "d1f050b9a91da04adc0d7c8b28177c779a60b54caf8440ebde7a1e747fafbb9d"},
}
TABLE_HEADERS = {
	"input_inventory.csv.gz": ("signalId", "sourceKind", "formula", "sampleCount", "componentsJson", "coordinateConvention", "warmupMethod", "sourceFile", "sourceSha256", "sourceIdentity", "datasetFingerprint", "fixtureManifestIdentity", "fixtureManifestSha256", "sourceManifestSha256", "acceptedExperimentIdentity", "acceptedExperimentManifestSha256"),
	"series_samples.csv.gz": ("signalId", "sourceKind", "method", "analysisIndex", "coordinate", "inputValue", "outputValue", "sourceFile", "sourceCsvRow", "sessionDate", "dataAvailableAtUtc", "providerRevisionId", "warmupCoordinates", "warmupValues", "warmupPhysicalSourceRows", "warmupAvailabilityTimestamps"),
	"complex_spectra.csv.gz": ("signalId", "method", "sampleCount", "binIndex", "signedCyclesPerObservation", "angularFrequencyRadiansPerObservation", "tensorReal", "tensorImaginary", "directReal", "directImaginary", "coefficientAbsoluteError", "oneSidedAmplitude", "phaseRadians", "phaseStatus", "spectralEnergyPerBin", "isDc", "isNyquist"),
	"series_metrics.csv.gz": ("signalId", "method", "sampleCount", "maxCoefficientError", "coefficientTolerance", "maxReconstructionError", "meanReconstructionError", "reconstructionRmse", "relativeL2Error", "maxImaginaryResidual", "timeEnergy", "spectralEnergy", "dcEnergy", "oscillatoryEnergy", "centeredTimeEnergy", "meanSquarePower", "oscillatoryMeanSquarePower", "totalEnergyResidual", "energyPartitionResidual", "centeredOscillatoryResidual", "energyTolerance", "outputInputTotalEnergyRatio", "outputInputDcEnergyRatio", "outputInputOscillatoryEnergyRatio", "reconstructionStatus", "energyStatus", "acceptanceStatus"),
	"response_metrics.csv.gz": ("signalId", "component", "method", "frequencyCyclesPerObservation", "angularFrequencyRadiansPerObservation", "binIndex", "inputCoefficientResolved", "inputCoefficientReal", "inputCoefficientImaginary", "outputCoefficientReal", "outputCoefficientImaginary", "measuredGainReal", "measuredGainImaginary", "measuredGainAmplitude", "amplitudeRetention", "measuredSignedRealGain", "measuredGainPhaseRadians", "inputAmplitude", "outputAmplitude", "inputPhaseRadians", "outputPhaseRadians", "wrappedPhaseDisplacementRadians", "idealGainReal", "idealGainImaginary", "idealSignedRealGain", "signedResponseBranch", "idealAmplitude", "idealPhaseRadians", "idealGroupDelaySamples", "groupDelayInterpretation", "frequencyBinStatus", "rootResidualAmplitude", "responseAbsoluteError", "cp24Reference", "cp24ReferenceAbsoluteError", "responseStatus", "phaseStatus", "rootStatus"),
	"fixture_coordinates.csv.gz": ("fixtureId", "sourceFile", "sourceSha256", "sourceIdentity", "datasetFingerprint", "fixtureManifestIdentity", "fixtureManifestSha256", "sourceManifestSha256", "acceptedExperimentIdentity", "acceptedExperimentManifestSha256", "scheduledSessionOrdinal", "eligibleObservationCoordinate", "physicalSourceRow", "sessionDate", "dataAvailableAtUtc", "providerRevisionId", "warmupOrdinals", "warmupPhysicalSourceRows", "warmupValues", "warmupAvailabilityTimestamps", "transformation", "supportCount", "inputClose", "outputClose", "availabilityBoundaryUtc"),
}
CHART_SOURCES = {
	"matched_waveforms.svg": ("series_samples.csv.gz",),
	"oscillatory_amplitude_spectra.svg": ("complex_spectra.csv.gz",),
	"measured_analytical_amplitude.svg": ("response_metrics.csv.gz",),
	"measured_analytical_phase.svg": ("response_metrics.csv.gz",),
	"energy_partition.svg": ("series_metrics.csv.gz",),
	"exact_roots_signed_response.svg": ("response_metrics.csv.gz",),
	"accepted_fixture_comparison.svg": ("fixture_coordinates.csv.gz",),
}
CHART_COLORS = ("#2455a4", "#e06c2f", "#2c8c62", "#9b4d96", "#b13f4b", "#6687a8", "#9a7a22", "#48525e", "#08a5ad", "#7b8490", "#ad6871", "#738436")


def sha256(data: bytes) -> str:
	return hashlib.sha256(data).hexdigest()


def file_identity(path: Path) -> tuple[str, int]:
	raw = path.read_bytes()
	return sha256(raw), len(raw)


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
			raise ValueError("non-finite numeric artifact value")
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
	return {"path": path.name, "sha256": sha256(raw), "bytes": len(raw), "contentSha256": sha256(decoded), "contentBytes": len(decoded), "rowCount": len(rows), "header": list(header)}


def direct_dft(samples: list[float]) -> list[complex]:
	count = len(samples)
	return [sum((value * complex(math.cos(-2 * math.pi * k * n / count), math.sin(-2 * math.pi * k * n / count)) for n, value in enumerate(samples)), 0j) for k in range(count)]


def full_tensor_spectrum(series: dict) -> list[complex]:
	bins = {int(row["index"]): complex(float(row["dftReal"]), float(row["dftImaginary"])) for row in series["bins"]}
	count = int(series["sampleCount"])
	full = []
	for k in range(count):
		if k <= count // 2:
			if k not in bins:
				raise ValueError(f"TensorSpace output omits bin {k} for {series['signalId']}/{series['method']}")
			full.append(bins[k])
		else:
			full.append(bins[count - k].conjugate())
	return full


def signed_frequency(k: int, n: int) -> float:
	return k / n if k <= n // 2 else (k - n) / n


def wrapped_phase(value: float) -> float:
	return (value + math.pi) % (2 * math.pi) - math.pi


def phase_for(coefficient: complex, n: int, k: int, samples: list[float]) -> tuple[float, float | None, str]:
	endpoint = k == 0 or (n % 2 == 0 and k == n // 2)
	amplitude = abs(coefficient) / n * (1.0 if endpoint else 2.0)
	threshold = 1e-12 * max(1.0, max(map(abs, samples)))
	return amplitude, (math.atan2(coefficient.imag, coefficient.real) if amplitude > threshold else None), ("resolved" if amplitude > threshold else "unresolved")


def controls() -> list[dict]:
	def build(signal_id: str, formula: str, count: int, sample, components: list[dict]) -> dict:
		values = [float(sample(n)) for n in range(count)]
		return {"signalId": signal_id, "sourceKind": "analytical-control", "formula": formula, "samples": values,
				"coordinates": [str(n) for n in range(count)], "components": components, "warmup": [], "source": {}}

	return [
		build("C01", "x[n]=2", 60, lambda n: 2.0, [{"name": "constant DC", "frequency": 0.0, "bin": 0, "amplitude": 2.0, "phase": 0.0}]),
		build("C02", "x[n]=(-1)^n", 60, lambda n: (-1.0) ** n, [{"name": "alternating period-2", "frequency": 0.5, "bin": 30, "amplitude": 1.0, "phase": 0.0}]),
		build("C03", "x[n]=2 sin(2π·5n/60)", 60, lambda n: 2 * math.sin(2 * math.pi * 5 * n / 60), [{"name": "period-12 tone", "frequency": 5 / 60, "bin": 5, "amplitude": 2.0, "phase": -math.pi / 2}]),
		build("C04", "x[n]=cos(2π·20n/60)", 60, lambda n: math.cos(2 * math.pi * 20 * n / 60), [{"name": "MA-3 root tone", "frequency": 20 / 60, "bin": 20, "amplitude": 1.0, "phase": 0.0}]),
		build("C05", "x[n]=cos(2π·12n/60)", 60, lambda n: math.cos(2 * math.pi * 12 * n / 60), [{"name": "MA-5 root tone", "frequency": 12 / 60, "bin": 12, "amplitude": 1.0, "phase": 0.0}]),
		build("C06", "x[n]=cos(2π·24n/60)", 60, lambda n: math.cos(2 * math.pi * 24 * n / 60), [{"name": "negative MA-3 branch and MA-5 root", "frequency": 24 / 60, "bin": 24, "amplitude": 1.0, "phase": 0.0}]),
		build("C07", "x[n]=cos(2π·18n/60)", 60, lambda n: math.cos(2 * math.pi * 18 * n / 60), [{"name": "negative MA-5 branch", "frequency": 18 / 60, "bin": 18, "amplitude": 1.0, "phase": 0.0}]),
		build("C08", "x[n]=cos(2π·6n/60)", 60, lambda n: math.cos(2 * math.pi * 6 * n / 60), [{"name": "positive response branch", "frequency": 6 / 60, "bin": 6, "amplitude": 1.0, "phase": 0.0}]),
		build("C09", "x[n]=cos(2π·27n/60)", 60, lambda n: math.cos(2 * math.pi * 27 * n / 60), [{"name": "positive MA-5 post-root branch", "frequency": 27 / 60, "bin": 27, "amplitude": 1.0, "phase": 0.0}]),
		build("C10", "x[n]=100+4 sin(2πn/20)+1.5 sin(2πn/4)", 40,
			  lambda n: 100 + 4 * math.sin(2 * math.pi * n / 20) + 1.5 * math.sin(2 * math.pi * n / 4),
			  [{"name": "DC component", "frequency": 0.0, "bin": 0, "amplitude": 100.0, "phase": 0.0},
			   {"name": "period-20 component", "frequency": 1 / 20, "bin": 2, "amplitude": 4.0, "phase": -math.pi / 2},
			   {"name": "period-4 component", "frequency": 1 / 4, "bin": 10, "amplitude": 1.5, "phase": -math.pi / 2}]),
	]


def load_fixture_series(fixture_dir: Path, accepted_scope: dict[tuple[str, str], dict]) -> list[dict]:
	results = []
	frozen_digest = file_identity(fixture_dir / "long_history_frozen_fixture_manifest.v1.json")[0]
	source_digest = file_identity(fixture_dir / "long_history_source_manifest.v1.json")[0]
	date_digest = file_identity(fixture_dir / "long_history_session_dates.txt")[0]
	if (frozen_digest, source_digest, date_digest) != (FROZEN_MANIFEST_SHA256, SOURCE_MANIFEST_SHA256, DATE_LIST_SHA256):
		raise ValueError("accepted frozen fixture/source/date-list pin mismatch")
	for fixture_id, pin in FIXTURE_PINS.items():
		path = fixture_dir / pin["file"]
		digest, _ = file_identity(path)
		if digest != pin["sha256"]:
			raise ValueError(f"accepted fixture source checksum mismatch: {fixture_id}")
		association = accepted_scope.get((fixture_id, "baseline"))
		if association is None or association["sourceChecksumSha256"] != digest or association["manifestIdentity"] != pin["manifestIdentity"] or association["manifestSha256"] != pin["manifestSha256"]:
			raise ValueError(f"accepted CP2.4 fixture/source association mismatch: {fixture_id}")
		with path.open("r", encoding="utf-8", newline="") as stream:
			records = list(csv.DictReader(stream))
		if len(records) != 512:
			raise ValueError(f"fixture {fixture_id} has unexpected source record count")
		parsed = []
		for row_number, row in enumerate(records, start=2):
			ordinal = int(row["ProviderRevisionId"].rsplit(":", 1)[1])
			if ordinal != row_number - 2:
				raise ValueError(f"fixture {fixture_id} source ordinal mapping mismatch at physical row {row_number}")
			parsed.append({"ordinal": ordinal, "physicalSourceRow": row_number, "sessionDate": row["Date"],
						   "dataAvailableAtUtc": row["DataAvailableAtUtc"], "providerRevisionId": row["ProviderRevisionId"],
						   "close": float(row["Close"])})
		points = parsed[396:440]
		if len(points) != 44 or points[0]["ordinal"] != 396 or points[-1]["ordinal"] != 439:
			raise ValueError(f"fixture {fixture_id} warm-up/support boundaries differ")
		item = {"signalId": fixture_id, "sourceKind": "accepted-baseline-fixture", "formula": "rounded accepted source Close; no periodicity assumed",
				"samples": [point["close"] for point in points[4:]], "coordinates": [str(point["ordinal"]) for point in points[4:]],
				"components": [], "warmup": [{"coordinate": str(point["ordinal"]), "value": point["close"],
				"physicalSourceRow": point["physicalSourceRow"], "sessionDate": point["sessionDate"],
				"dataAvailableAtUtc": point["dataAvailableAtUtc"], "providerRevisionId": point["providerRevisionId"]} for point in reversed(points[:4])],
				"points": points[4:], "source": {"file": pin["file"], "sha256": digest, "sourceIdentity": pin["sourceIdentity"],
				"datasetFingerprint": association["datasetFingerprint"], "fixtureManifestIdentity": pin["manifestIdentity"],
				"fixtureManifestSha256": pin["manifestSha256"], "sourceManifestSha256": source_digest,
				"acceptedExperimentIdentity": association["manifestIdentity"],
				"acceptedExperimentManifestSha256": association["manifestSha256"]}}
		results.append(item)
	return results


def trailing(samples: list[float], warmup_nearest_first: list[dict], width: int) -> list[float]:
	if width == 1:
		return list(samples)
	output = []
	for index in range(len(samples)):
		total = 0.0
		for offset in range(width):
			sample_index = index - offset
			value = samples[sample_index] if sample_index >= 0 else float(warmup_nearest_first[-sample_index - 1]["value"])
			total += value
		output.append(total / width)
	return output


def make_runner_input(inputs: list[dict]) -> tuple[list[dict], list[dict], list[dict]]:
	prepared = []
	sample_rows = []
	inventory_rows = []
	for signal in inputs:
		source = signal["source"]
		inventory_rows.append({"signalId": signal["signalId"], "sourceKind": signal["sourceKind"], "formula": signal["formula"],
			"sampleCount": len(signal["samples"]), "componentsJson": json.dumps(signal["components"], sort_keys=True, separators=(",", ":")),
			"coordinateConvention": "scheduled-observation ordinal; unit spacing", "warmupMethod": "four preceding observations; formula for analytic controls, actual eligible rows for fixtures",
			"sourceFile": source.get("file"), "sourceSha256": source.get("sha256"), "sourceIdentity": source.get("sourceIdentity"),
			"datasetFingerprint": source.get("datasetFingerprint"), "fixtureManifestIdentity": source.get("fixtureManifestIdentity"),
			"fixtureManifestSha256": source.get("fixtureManifestSha256"), "sourceManifestSha256": source.get("sourceManifestSha256"),
			"acceptedExperimentIdentity": source.get("acceptedExperimentIdentity"), "acceptedExperimentManifestSha256": source.get("acceptedExperimentManifestSha256")})
		if signal["sourceKind"] == "analytical-control":
			warmups = [{"coordinate": str(-i), "value": float(signal["formulaFunction"](-i)) if "formulaFunction" in signal else analytic_sample(signal["signalId"], -i),
						"physicalSourceRow": None, "sessionDate": None, "dataAvailableAtUtc": None, "providerRevisionId": None} for i in range(1, 5)]
			signal["warmup"] = warmups
		else:
			warmups = signal["warmup"]
		for method, width in MA_WIDTHS.items():
			transformed = trailing(signal["samples"], warmups, width)
			coordinates = signal["coordinates"]
			prepared.append({"signalId": signal["signalId"], "method": method, "samples": transformed,
							 "coordinates": coordinates, "warmup": warmups[:max(0, width - 1)]})
			for i, input_value in enumerate(signal["samples"]):
				point = signal.get("points", [None] * len(signal["samples"]))[i] if signal.get("points") else None
				consumed = []
				for offset in range(width - 1):
					if i - offset - 1 >= 0:
						prior = signal.get("points", [None] * len(signal["samples"]))[i - offset - 1] if signal.get("points") else None
						if prior is None:
							consumed.append({"coordinate": str(i - offset - 1), "value": signal["samples"][i - offset - 1], "physicalSourceRow": None, "dataAvailableAtUtc": None})
						else:
							consumed.append({"coordinate": str(prior["ordinal"]), "value": prior["close"], "physicalSourceRow": prior["physicalSourceRow"], "dataAvailableAtUtc": prior["dataAvailableAtUtc"]})
					else:
						consumed.append(warmups[-(i - offset - 1) - 1])
				sample_rows.append({"signalId": signal["signalId"], "sourceKind": signal["sourceKind"], "method": method,
					"analysisIndex": i, "coordinate": coordinates[i], "inputValue": input_value, "outputValue": transformed[i],
					"sourceFile": source.get("file"), "sourceCsvRow": point["physicalSourceRow"] if point else None,
					"sessionDate": point["sessionDate"] if point else None, "dataAvailableAtUtc": point["dataAvailableAtUtc"] if point else None,
					"providerRevisionId": point["providerRevisionId"] if point else None,
					"warmupCoordinates": ";".join(record["coordinate"] for record in consumed),
					"warmupValues": ";".join(fmt(record["value"]) for record in consumed),
					"warmupPhysicalSourceRows": ";".join(fmt(record.get("physicalSourceRow")) for record in consumed),
					"warmupAvailabilityTimestamps": ";".join(fmt(record.get("dataAvailableAtUtc")) for record in consumed)})
	return prepared, sample_rows, inventory_rows


def analytic_sample(signal_id: str, n: int) -> float:
	if signal_id == "C01": return 2.0
	if signal_id == "C02": return (-1.0) ** n
	if signal_id == "C03": return 2 * math.sin(2 * math.pi * 5 * n / 60)
	if signal_id == "C04": return math.cos(2 * math.pi * 20 * n / 60)
	if signal_id == "C05": return math.cos(2 * math.pi * 12 * n / 60)
	if signal_id == "C06": return math.cos(2 * math.pi * 24 * n / 60)
	if signal_id == "C07": return math.cos(2 * math.pi * 18 * n / 60)
	if signal_id == "C08": return math.cos(2 * math.pi * 6 * n / 60)
	if signal_id == "C09": return math.cos(2 * math.pi * 27 * n / 60)
	if signal_id == "C10": return 100 + 4 * math.sin(2 * math.pi * n / 20) + 1.5 * math.sin(2 * math.pi * n / 4)
	raise ValueError(f"unknown frozen signal {signal_id}")


def energy(values: list[float]) -> float:
	return sum(value * value for value in values)


def compute_science(runner: dict, input_signals: list[dict], sample_rows: list[dict], inventory_rows: list[dict], cp24_refs: dict) -> dict:
	original = {item["signalId"]: item for item in input_signals}
	output_by_key = {(item["signalId"], item["method"]): item for item in runner["series"]}
	spectra_rows = []
	metric_rows = []
	spectra_lookup = {}
	metrics_lookup = {}
	per_series_response = {}
	for signal in input_signals:
		signal_id = signal["signalId"]
		for method in METHODS:
			measured = output_by_key[(signal_id, method)]
			values = list(map(float, measured["samples"]))
			count = len(values)
			tensor = full_tensor_spectrum(measured)
			direct = direct_dft(values)
			coefficient_tolerance = 64 * EPSILON * count * max(1.0, sum(map(abs, values)))
			coefficient_errors = [abs(a - b) for a, b in zip(tensor, direct)]
			phase_data = {}
			for k, (measured_coefficient, reference) in enumerate(zip(tensor, direct)):
				amplitude, phase, phase_status = phase_for(measured_coefficient, count, k, values)
				spectra_rows.append({"signalId": signal_id, "method": method, "sampleCount": count, "binIndex": k,
					"signedCyclesPerObservation": signed_frequency(k, count), "angularFrequencyRadiansPerObservation": 2 * math.pi * signed_frequency(k, count),
					"tensorReal": measured_coefficient.real, "tensorImaginary": measured_coefficient.imag,
					"directReal": reference.real, "directImaginary": reference.imag, "coefficientAbsoluteError": abs(measured_coefficient - reference),
					"oneSidedAmplitude": amplitude, "phaseRadians": phase, "phaseStatus": phase_status,
					"spectralEnergyPerBin": abs(measured_coefficient) ** 2 / count, "isDc": k == 0, "isNyquist": count % 2 == 0 and k == count // 2})
				phase_data[k] = (measured_coefficient, amplitude, phase, phase_status)
			reconstructed = []
			for n in range(count):
				reconstructed.append(sum((tensor[k] * complex(math.cos(2 * math.pi * k * n / count), math.sin(2 * math.pi * k * n / count)) for k in range(count)), 0j) / count)
			residuals = [abs(a.real - b) for a, b in zip(reconstructed, values)]
			imaginary_residual = max(abs(a.imag) for a in reconstructed)
			time_energy = energy(values)
			spectral_energy = sum(abs(value) ** 2 / count for value in tensor)
			dc_energy = abs(tensor[0]) ** 2 / count
			oscillatory_energy = sum(abs(tensor[k]) ** 2 / count for k in range(1, count))
			mean = sum(values) / count
			centered_energy = energy([value - mean for value in values])
			total_energy_residual = time_energy - spectral_energy
			partition_residual = time_energy - dc_energy - oscillatory_energy
			centered_residual = centered_energy - oscillatory_energy
			energy_tolerance = 64 * EPSILON * count * max(1.0, time_energy)
			max_reconstruction = max(residuals, default=0.0)
			mean_reconstruction = sum(residuals) / count
			reconstruction_rmse = math.sqrt(sum(value * value for value in residuals) / count)
			relative_l2 = math.sqrt(sum(value * value for value in residuals) / time_energy) if time_energy else None
			record = {"signalId": signal_id, "method": method, "sampleCount": count,
				"maxCoefficientError": max(coefficient_errors, default=0.0), "coefficientTolerance": coefficient_tolerance,
				"maxReconstructionError": max_reconstruction, "meanReconstructionError": mean_reconstruction,
				"reconstructionRmse": reconstruction_rmse, "relativeL2Error": relative_l2, "maxImaginaryResidual": imaginary_residual,
				"timeEnergy": time_energy, "spectralEnergy": spectral_energy, "dcEnergy": dc_energy, "oscillatoryEnergy": oscillatory_energy,
				"centeredTimeEnergy": centered_energy, "meanSquarePower": time_energy / count, "oscillatoryMeanSquarePower": centered_energy / count,
				"totalEnergyResidual": total_energy_residual, "energyPartitionResidual": partition_residual,
				"centeredOscillatoryResidual": centered_residual, "energyTolerance": energy_tolerance,
				"reconstructionStatus": "passed" if max(coefficient_errors, default=0.0) <= coefficient_tolerance and max_reconstruction <= coefficient_tolerance and imaginary_residual <= coefficient_tolerance else "failed",
				"energyStatus": "passed" if max(abs(total_energy_residual), abs(partition_residual), abs(centered_residual)) <= energy_tolerance else "failed"}
			metrics_lookup[(signal_id, method)] = record
			spectra_lookup[(signal_id, method)] = phase_data
	for signal in input_signals:
		signal_id = signal["signalId"]
		identity = metrics_lookup[(signal_id, "identity")]
		for method in METHODS:
			metric = metrics_lookup[(signal_id, method)]
			metric["outputInputTotalEnergyRatio"] = metric["timeEnergy"] / identity["timeEnergy"] if identity["timeEnergy"] != 0 else None
			metric["outputInputDcEnergyRatio"] = metric["dcEnergy"] / identity["dcEnergy"] if identity["dcEnergy"] != 0 else None
			metric["outputInputOscillatoryEnergyRatio"] = metric["oscillatoryEnergy"] / identity["oscillatoryEnergy"] if identity["oscillatoryEnergy"] != 0 else None
			metric["acceptanceStatus"] = "passed" if metric["reconstructionStatus"] == "passed" and metric["energyStatus"] == "passed" else "failed"
			metric_rows.append(metric)

	response_rows = []
	root_count = 0
	response_errors = []
	for signal in input_signals:
		if signal["sourceKind"] != "analytical-control":
			continue
		for component in signal["components"]:
			f = float(component["frequency"])
			k = int(component["bin"])
			for method in METHODS:
				width = MA_WIDTHS[method]
				input_coeff, input_amp, input_phase, input_status = spectra_lookup[(signal["signalId"], "identity")][k]
				output_coeff, output_amp, output_phase, output_status = spectra_lookup[(signal["signalId"], method)][k]
				resolved_input = input_status == "resolved"
				gain = output_coeff / input_coeff if resolved_input else None
				ideal = ideal_response(width, f)
				ideal_amp = abs(ideal)
				signed = 1.0 if width == 1 else (1.0 if f == 0 else math.sin(math.pi * width * f) / (width * math.sin(math.pi * f)))
				root = width > 1 and abs(ideal) <= 1e-13
				cp_ref, cp_error = lookup_cp24(cp24_refs, width, f, signal["signalId"], component["name"])
				phase_displacement = wrapped_phase(output_phase - input_phase) if output_phase is not None and input_phase is not None else None
				response_error = abs(gain - ideal) if gain is not None else None
				if response_error is not None:
					response_errors.append(response_error)
				if root:
					root_count += 1
				row = {"signalId": signal["signalId"], "component": component["name"], "method": method,
					"frequencyCyclesPerObservation": f, "angularFrequencyRadiansPerObservation": 2 * math.pi * f, "binIndex": k,
					"inputCoefficientResolved": resolved_input, "inputCoefficientReal": input_coeff.real, "inputCoefficientImaginary": input_coeff.imag,
					"outputCoefficientReal": output_coeff.real, "outputCoefficientImaginary": output_coeff.imag,
					"measuredGainReal": gain.real if gain is not None else None, "measuredGainImaginary": gain.imag if gain is not None else None,
					"measuredGainAmplitude": abs(gain) if gain is not None else None,
					"amplitudeRetention": output_amp / input_amp if input_amp > 0 else None,
					"measuredSignedRealGain": (gain * complex(math.cos(math.pi * f * (width - 1)), math.sin(math.pi * f * (width - 1)))).real if gain is not None else None,
					"measuredGainPhaseRadians": math.atan2(gain.imag, gain.real) if gain is not None and output_status == "resolved" else None,
					"inputAmplitude": input_amp, "outputAmplitude": output_amp, "inputPhaseRadians": input_phase, "outputPhaseRadians": output_phase,
					"wrappedPhaseDisplacementRadians": phase_displacement, "idealGainReal": ideal.real, "idealGainImaginary": ideal.imag,
					"idealSignedRealGain": signed, "signedResponseBranch": "zero" if root else ("positive" if signed > 0 else "negative"),
					"idealAmplitude": ideal_amp, "idealPhaseRadians": math.atan2(ideal.imag, ideal.real) if ideal_amp > 1e-13 else None,
					"idealGroupDelaySamples": None if root else (0.0 if width == 1 else (width - 1) / 2),
					"groupDelayInterpretation": "unavailable-at-response-root" if root else ("zero-for-identity" if width == 1 else ("linear-phase slope after signed-branch offset; not wrapped-phase/frequency" if signed < 0 else "linear-phase slope on positive branch")),
					"frequencyBinStatus": "annihilated-at-analytic-root" if root else ("preserved-at-declared-bin" if output_status == "resolved" else "unresolved-output"),
					"rootResidualAmplitude": output_amp if root else None, "responseAbsoluteError": response_error,
					"cp24Reference": cp_ref, "cp24ReferenceAbsoluteError": cp_error,
					"responseStatus": "passed" if response_error is not None and response_error <= 1e-11 else "unresolved-input" if gain is None else "failed",
					"phaseStatus": "unavailable-output-unresolved" if output_phase is None else "resolved",
					"rootStatus": "passed" if root and (output_amp <= 1e-11 * max(1.0, max(map(abs, output_by_key[(signal["signalId"], method)]["samples"]))) and response_error is not None and response_error <= 1e-11) else ("not-applicable" if not root else "failed")}
				response_rows.append(row)
	fixture_rows = []
	for signal in input_signals:
		if signal["sourceKind"] != "accepted-baseline-fixture":
			continue
		source = signal["source"]
		for method in METHODS:
			measured = output_by_key[(signal["signalId"], method)]
			width = MA_WIDTHS[method]
			for index, point in enumerate(signal["points"]):
				warmup_used = []
				for offset in range(width - 1):
					previous_index = index - offset - 1
					if previous_index >= 0:
						previous = signal["points"][previous_index]
						warmup_used.append({"coordinate": str(previous["ordinal"]), "value": previous["close"],
							"physicalSourceRow": previous["physicalSourceRow"], "dataAvailableAtUtc": previous["dataAvailableAtUtc"]})
					else:
						warmup_used.append(signal["warmup"][-previous_index - 1])
				output_value = float(measured["samples"][index])
				fixture_rows.append({"fixtureId": signal["signalId"], "sourceFile": source["file"], "sourceSha256": source["sha256"],
					"sourceIdentity": source["sourceIdentity"], "datasetFingerprint": source["datasetFingerprint"],
					"fixtureManifestIdentity": source["fixtureManifestIdentity"], "fixtureManifestSha256": source["fixtureManifestSha256"],
					"sourceManifestSha256": source["sourceManifestSha256"], "acceptedExperimentIdentity": source["acceptedExperimentIdentity"],
					"acceptedExperimentManifestSha256": source["acceptedExperimentManifestSha256"],
					"scheduledSessionOrdinal": point["ordinal"], "eligibleObservationCoordinate": point["ordinal"],
					"physicalSourceRow": point["physicalSourceRow"], "sessionDate": point["sessionDate"],
					"dataAvailableAtUtc": point["dataAvailableAtUtc"], "providerRevisionId": point["providerRevisionId"],
					"warmupOrdinals": ";".join(row["coordinate"] for row in warmup_used),
					"warmupPhysicalSourceRows": ";".join(fmt(row.get("physicalSourceRow")) for row in warmup_used),
					"warmupValues": ";".join(fmt(row["value"]) for row in warmup_used),
					"warmupAvailabilityTimestamps": ";".join(fmt(row.get("dataAvailableAtUtc")) for row in warmup_used),
					"transformation": method, "supportCount": width, "inputClose": signal["samples"][index],
					"outputClose": output_value, "availabilityBoundaryUtc": point["dataAvailableAtUtc"]})
	return {"inputRows": inventory_rows, "sampleRows": sample_rows, "spectrumRows": spectra_rows, "metricRows": metric_rows,
			"responseRows": response_rows, "fixtureRows": fixture_rows, "metricsLookup": metrics_lookup,
			"spectraLookup": spectra_lookup, "rootCount": root_count, "responseErrors": response_errors}


def ideal_response(width: int, frequency: float) -> complex:
	if width == 1:
		return 1 + 0j
	if abs(frequency) <= 1e-15:
		return 1 + 0j
	return sum((complex(math.cos(-2 * math.pi * frequency * j), math.sin(-2 * math.pi * frequency * j)) for j in range(width)), 0j) / width


def lookup_cp24(references: dict, width: int, frequency: float, signal_id: str, component: str) -> tuple[str | None, float | None]:
	matches = []
	for row in references["controlRows"]:
		if row["recordType"] != "ideal-control" or int(row["widthObservations"]) != width:
			continue
		if abs(float(row["cyclesPerObservation"]) - frequency) <= 1e-14:
			matches.append(("frozen_control_response.csv.gz", row))
	for row in references["gridRows"]:
		if int(row["widthObservations"]) == width and abs(float(row["cyclesPerObservation"]) - frequency) <= 1e-14:
			matches.append(("ideal_frequency_response.csv.gz", row))
	if not matches:
		return None, None
	path, row = matches[0]
	real, imag = float(row.get("idealRealGain", row.get("realGain"))), float(row.get("idealImaginaryGain", row.get("imaginaryGain")))
	error = abs(ideal_response(width, frequency) - complex(real, imag))
	if error > 1e-12:
		raise ValueError(f"CP2.4 analytical response mismatch at {signal_id}/{component}/MA-{width}")
	return f"{path}; accepted CP2.4 width={width}, f={frequency:.17g}", error


def read_accepted_tables(package: Path) -> tuple[dict, dict, dict]:
	manifest_path = package / "analysis_manifest.v1.json"
	raw_manifest = manifest_path.read_bytes()
	if sha256(raw_manifest) != CP24_MANIFEST_SHA256:
		raise ValueError("accepted CP2.4 manifest pin mismatch")
	manifest = json.loads(raw_manifest.decode("utf-8"))
	if manifest.get("analysisIdentity") != CP24_IDENTITY:
		raise ValueError("accepted CP2.4 identity pin mismatch")
	report_path = package / "A2_1_2_2A_3_3_CP2_4_CROSS_FAMILY_SYNTHESIS.md"
	report_copy = ROOT / "Aetherion" / "docs/evidence/A2_1_2_2A_3_3_CP2_4/A2_1_2_2A_3_3_CP2_4_CROSS_FAMILY_SYNTHESIS_R1.md"
	if file_identity(report_path) != (CP24_REPORT_SHA256, CP24_REPORT_BYTES) or file_identity(report_copy) != (CP24_REPORT_SHA256, CP24_REPORT_BYTES) or report_path.read_bytes() != report_copy.read_bytes():
		raise ValueError("accepted CP2.4 exact report association mismatch")
	table_records = {item["path"]: item for item in manifest["tables"]}
	tables = {}
	for name in ("scope_inventory.csv.gz", "ideal_frequency_response.csv.gz", "frozen_control_response.csv.gz"):
		path = package / name
		raw = path.read_bytes()
		record = table_records[name]
		decoded = gzip.decompress(raw)
		if sha256(raw) != record["sha256"] or len(raw) != record["bytes"] or sha256(decoded) != record["contentSha256"] or len(decoded) != record["contentBytes"]:
			raise ValueError(f"accepted CP2.4 table association mismatch: {name}")
		tables[name] = list(csv.DictReader(io.StringIO(decoded.decode("utf-8"), newline="")))
	scope = {(row["fixtureId"], row["variantId"]): row for row in tables["scope_inventory.csv.gz"]}
	references = {"gridRows": tables["ideal_frequency_response.csv.gz"], "controlRows": tables["frozen_control_response.csv.gz"]}
	fixture_associations = {}
	for fixture_id, pin in FIXTURE_PINS.items():
		row = scope.get((fixture_id, "baseline"))
		if row is None or row["sourceChecksumSha256"] != pin["sha256"] or row["manifestIdentity"] != pin["manifestIdentity"] or row["manifestSha256"] != pin["manifestSha256"]:
			raise ValueError(f"accepted CP2.4 fixture/source association mismatch: {fixture_id}")
		fixture_associations[fixture_id] = {"sourceFile": pin["file"], "sourceSha256": pin["sha256"],
			"sourceIdentity": pin["sourceIdentity"], "datasetFingerprint": row["datasetFingerprint"],
			"fixtureManifestIdentity": pin["manifestIdentity"], "fixtureManifestSha256": pin["manifestSha256"],
			"acceptedExperimentIdentity": row["manifestIdentity"], "acceptedExperimentManifestSha256": row["manifestSha256"]}
	prereq = {"fd1": {"identity": FD1_IDENTITY, "manifestSha256": FD1_MANIFEST_SHA256, "reportSha256": FD1_REPORT_SHA256, "reportBytes": FD1_REPORT_BYTES},
			  "cp2_4": {"identity": CP24_IDENTITY, "manifestSha256": CP24_MANIFEST_SHA256, "reportSha256": CP24_REPORT_SHA256, "reportBytes": CP24_REPORT_BYTES,
						"tables": {name: table_records[name] for name in ("ideal_frequency_response.csv.gz", "frozen_control_response.csv.gz")}},
				"fixtureAssociations": fixture_associations,
			  "fixtureManifestSha256": FROZEN_MANIFEST_SHA256, "sourceManifestSha256": SOURCE_MANIFEST_SHA256,
			  "sessionDateListSha256": DATE_LIST_SHA256,
			  "verification": {"fd1": "accepted-complete-exact-report-copy-verified", "cp2_4": "accepted-complete-exact-report-copy-verified",
							   "historicalPrerequisitePipelinesRerun": False, "cp2_4HistoricalGates": "recorded-evidence-validated-not-rerun"}}
	return scope, references, prereq


def verify_prerequisites() -> dict:
	env = os.environ.copy()
	env["PYTHONDONTWRITEBYTECODE"] = "1"
	commands = [
		[sys.executable, "-m", "Aetherion.research.fd1.analysis", "verify", "--package", "Aetherion/research/fd1/results-r1", "--accepted-complete", "--report-copy", "Aetherion/docs/evidence/FD1/FD1_SCIENTIFIC_REPORT_R1.md"],
		[sys.executable, "-m", "Aetherion.research.cp2_4.analysis", "verify", "--output", str(CP24_DIR), "--report-associated", "--report-copy", "Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_4/A2_1_2_2A_3_3_CP2_4_CROSS_FAMILY_SYNTHESIS_R1.md", "--accepted-complete"],
	]
	results = []
	for command in commands:
		completed = subprocess.run(command, cwd=ROOT, env=env, capture_output=True, text=True, encoding="utf-8")
		if completed.returncode != 0:
			raise RuntimeError(f"accepted prerequisite verification failed: {completed.stderr.strip()}")
		result = json.loads(completed.stdout)
		if result.get("packageIntegrity") != "passed" or result.get("acceptedComplete") is False or result.get("reportAssociated") is not True or result.get("repositoryReportCopyVerified") is not True:
			raise ValueError("accepted prerequisite verifier did not report complete exact report association")
		results.append(result)
	return {"fd1": results[0], "cp2_4": results[1]}


def read_git_file(revision: str, path: str) -> dict:
	completed = subprocess.run(["git", "show", f"{revision}:{path}"], cwd=ROOT, check=True, capture_output=True)
	return {"path": path, "revision": revision, "sha256": sha256(completed.stdout), "bytes": len(completed.stdout)}


def implementation_provenance(revision: str) -> dict:
	code_paths = ("Aetherion/research/fd2/analysis.py", "Aetherion/research/fd2/analysis_tests.py",
				  "Aetherion/research/fd2/runner/Program.cs", "Aetherion/research/fd2/runner/Aetherion.FD2.Runner.csproj")
	ts_paths = ("TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectralEstimator.cs",
				"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumResult.cs",
				"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumBin.cs",
				"TensorSpace/src/TensorSpace.SignalProcessing/Windows/WindowFunction.cs",
				"TensorSpace/src/TensorSpace.Core/Data/SampledSeries.cs",
				"TensorSpace/src/TensorSpace.Core/Data/TimeAxis.cs",
				"TensorSpace/src/TensorSpace.SignalProcessing/TensorSpace.SignalProcessing.csproj")
	dotnet = subprocess.run(["dotnet", "--version"], cwd=ROOT, check=True, capture_output=True, text=True).stdout.strip()
	return {"revision": revision, "branch": "draft/FD2", "workingTreeAtExecution": "clean-before-execution",
			"pythonVersion": platform.python_version(), "dotnetVersion": dotnet,
			"codeFiles": [read_git_file(revision, path) for path in code_paths],
			"tensorSpaceSourceRevision": START_REVISION, "tensorSpaceFiles": [read_git_file(START_REVISION, path) for path in ts_paths],
			"tensorSpaceApi": "TensorSpace.SignalProcessing.Spectral.SpectralEstimator",
			"fftBackend": "MathNet.Numerics.IntegralTransforms.Fourier.Forward / FourierOptions.NoScaling"}


def make_svg(path: Path, title: str, x_label: str, y_label: str, lines: list[tuple[str, list[float], list[float]]], notes: list[str] | None = None) -> None:
	width, height = 1000, 620
	left, right, top, bottom = 90, 280, 70, 90
	plot_w, plot_h = width - left - right, height - top - bottom
	xs = [x for _, xx, yy in lines for x, y in zip(xx, yy) if math.isfinite(x) and math.isfinite(y)]
	ys = [y for _, xx, yy in lines for x, y in zip(xx, yy) if math.isfinite(x) and math.isfinite(y)]
	if not xs or not ys:
		xs, ys = [0.0, 1.0], [0.0, 1.0]
	xmin, xmax = min(xs), max(xs)
	ymin, ymax = min(ys), max(ys)
	if xmin == xmax: xmax = xmin + 1
	if ymin == ymax: ymin, ymax = ymin - 1, ymax + 1
	pad = (ymax - ymin) * .06
	ymin -= pad; ymax += pad
	def px(x): return left + (x - xmin) / (xmax - xmin) * plot_w
	def py(y): return top + (ymax - y) / (ymax - ymin) * plot_h
	out = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}">',
		   '<rect width="100%" height="100%" fill="white"/>', f'<text x="{width/2}" y="34" text-anchor="middle" font-family="Arial" font-size="21">{html.escape(title)}</text>']
	for i in range(6):
		yy = top + i * plot_h / 5
		val = ymax - i * (ymax - ymin) / 5
		out.extend([f'<line x1="{left}" y1="{yy:.2f}" x2="{left+plot_w}" y2="{yy:.2f}" stroke="#d8dde3"/>',
					f'<text x="{left-12}" y="{yy+4:.2f}" text-anchor="end" font-family="Arial" font-size="11">{val:.5g}</text>'])
	out.extend([f'<line x1="{left}" y1="{top}" x2="{left}" y2="{top+plot_h}" stroke="#333"/>',
				f'<line x1="{left}" y1="{top+plot_h}" x2="{left+plot_w}" y2="{top+plot_h}" stroke="#333"/>',
				f'<text x="{left+plot_w/2}" y="{height-30}" text-anchor="middle" font-family="Arial" font-size="14">{html.escape(x_label)}</text>',
				f'<text transform="translate(24 {top+plot_h/2}) rotate(-90)" text-anchor="middle" font-family="Arial" font-size="14">{html.escape(y_label)}</text>'])
	for i, (label, xx, yy) in enumerate(lines):
		color = CHART_COLORS[i % len(CHART_COLORS)]
		pairs = [(px(x), py(y)) for x, y in zip(xx, yy) if math.isfinite(x) and math.isfinite(y)]
		if len(pairs) > 1:
			points = " ".join(f"{x:.2f},{y:.2f}" for x, y in pairs)
			out.append(f'<polyline points="{points}" fill="none" stroke="{color}" stroke-width="2"/>')
		for x, y in pairs[::max(1, len(pairs)//80)]:
			out.append(f'<circle cx="{x:.2f}" cy="{y:.2f}" r="2.3" fill="{color}"/>')
		legend_y = top + 18 * (i % 26)
		if i >= 26:
			legend_y = top + 18 * (i % 26)
		out.append(f'<line x1="{left+plot_w+18}" y1="{legend_y-4}" x2="{left+plot_w+36}" y2="{legend_y-4}" stroke="{color}" stroke-width="3"/>')
		out.append(f'<text x="{left+plot_w+42}" y="{legend_y}" font-family="Arial" font-size="10">{html.escape(label[:38])}</text>')
	for i, note in enumerate(notes or []):
		out.append(f'<text x="{left}" y="{height-58+i*15}" font-family="Arial" font-size="10">{html.escape(note)}</text>')
	out.append("</svg>\n")
	path.write_text("\n".join(out), encoding="utf-8", newline="\n")


def make_charts(directory: Path, data: dict) -> list[dict]:
	samples = data["sampleRows"]
	spectra = data["spectrumRows"]
	responses = data["responseRows"]
	metrics = data["metricRows"]
	fixtures = data["fixtureRows"]
	chart_specs = {}
	for signal_id in ("C10", "L04"):
		for method in METHODS:
			rows = [r for r in samples if r["signalId"] == signal_id and r["method"] == method]
			chart_specs.setdefault("matched_waveforms.svg", []).append((f"{signal_id} {method}", [float(r["coordinate"]) for r in rows], [r["outputValue"] for r in rows]))
	chart_specs["oscillatory_amplitude_spectra.svg"] = []
	for signal_id in ("C08", "C10"):
		for method in METHODS:
			rows = [r for r in spectra if r["signalId"] == signal_id and r["method"] == method and 0 < float(r["signedCyclesPerObservation"]) <= .5]
			chart_specs["oscillatory_amplitude_spectra.svg"].append((f"{signal_id} {method}", [float(r["signedCyclesPerObservation"]) for r in rows], [r["oneSidedAmplitude"] for r in rows]))
	chart_specs["measured_analytical_amplitude.svg"] = []
	for method in METHODS:
		rows = [r for r in responses if r["method"] == method and r["measuredGainAmplitude"] is not None]
		rows.sort(key=lambda r: r["frequencyCyclesPerObservation"])
		chart_specs["measured_analytical_amplitude.svg"].append((f"{method} measured", [r["frequencyCyclesPerObservation"] for r in rows], [r["measuredGainAmplitude"] for r in rows]))
		chart_specs["measured_analytical_amplitude.svg"].append((f"{method} analytical", [r["frequencyCyclesPerObservation"] for r in rows], [r["idealAmplitude"] for r in rows]))
	chart_specs["measured_analytical_phase.svg"] = []
	for method in METHODS[1:]:
		rows = [r for r in responses if r["method"] == method and r["wrappedPhaseDisplacementRadians"] is not None]
		rows.sort(key=lambda r: r["frequencyCyclesPerObservation"])
		chart_specs["measured_analytical_phase.svg"].append((f"{method} measured wrapped phase", [r["frequencyCyclesPerObservation"] for r in rows], [r["wrappedPhaseDisplacementRadians"] for r in rows]))
		chart_specs["measured_analytical_phase.svg"].append((f"{method} analytical phase", [r["frequencyCyclesPerObservation"] for r in rows if r["idealPhaseRadians"] is not None], [r["idealPhaseRadians"] for r in rows if r["idealPhaseRadians"] is not None]))
	chart_specs["energy_partition.svg"] = []
	for method in METHODS:
		rows = [r for r in metrics if r["signalId"] == "C10" and r["method"] == method]
		chart_specs["energy_partition.svg"].append((f"{method} total energy ratio", [0], [rows[0]["outputInputTotalEnergyRatio"]]))
		chart_specs["energy_partition.svg"].append((f"{method} DC energy ratio", [1], [rows[0]["outputInputDcEnergyRatio"]]))
		chart_specs["energy_partition.svg"].append((f"{method} oscillatory energy ratio", [2], [rows[0]["outputInputOscillatoryEnergyRatio"]]))
	chart_specs["exact_roots_signed_response.svg"] = []
	for method in METHODS[1:]:
		rows = [r for r in responses if r["method"] == method and r["signalId"] in ("C02", "C04", "C05", "C06", "C07", "C09")]
		rows.sort(key=lambda r: r["frequencyCyclesPerObservation"])
		chart_specs["exact_roots_signed_response.svg"].append((f"{method} measured gain amplitude", [r["frequencyCyclesPerObservation"] for r in rows], [r["measuredGainAmplitude"] or 0.0 for r in rows]))
		chart_specs["exact_roots_signed_response.svg"].append((f"{method} ideal amplitude", [r["frequencyCyclesPerObservation"] for r in rows], [r["idealAmplitude"] for r in rows]))
		chart_specs["exact_roots_signed_response.svg"].append((f"{method} measured signed factor", [r["frequencyCyclesPerObservation"] for r in rows], [r["measuredSignedRealGain"] for r in rows]))
		chart_specs["exact_roots_signed_response.svg"].append((f"{method} ideal signed factor", [r["frequencyCyclesPerObservation"] for r in rows], [r["idealSignedRealGain"] for r in rows]))
	chart_specs["accepted_fixture_comparison.svg"] = []
	for fixture in FIXTURE_PINS:
		for method in METHODS:
			rows = [r for r in fixtures if r["fixtureId"] == fixture and r["transformation"] == method]
			chart_specs["accepted_fixture_comparison.svg"].append((f"{fixture} {method}", [r["scheduledSessionOrdinal"] for r in rows], [r["outputClose"] for r in rows]))
	chart_titles = {
		"matched_waveforms.svg": ("Matched waveform comparison", "Observation coordinate", "Signal value"),
		"oscillatory_amplitude_spectra.svg": ("Oscillatory one-sided amplitude spectra (DC excluded from display)", "Frequency (cycles/observation)", "One-sided amplitude"),
		"measured_analytical_amplitude.svg": ("Measured versus analytical amplitude response", "Frequency (cycles/observation)", "Amplitude retention"),
		"measured_analytical_phase.svg": ("Measured versus analytical phase displacement", "Frequency (cycles/observation)", "Wrapped phase (radians)"),
		"energy_partition.svg": ("C10 finite-window output/input energy ratios", "Energy partition: total (0), DC (1), oscillatory (2)", "Output / input energy"),
		"exact_roots_signed_response.svg": ("Exact roots and signed-response branches", "Frequency (cycles/observation)", "Response amplitude"),
		"accepted_fixture_comparison.svg": ("Accepted baseline fixture windows", "Scheduled-session ordinal", "Close value"),
	}
	records = []
	for name, lines in chart_specs.items():
		title, xlabel, ylabel = chart_titles[name]
		notes = ["Phase is unavailable at exact response roots and unresolved output amplitudes."] if "phase" in name or "root" in name else []
		if name == "energy_partition.svg": notes = ["These are finite-window ratios; values above one are possible.", "The actual FFT inputs retain DC."]
		if name == "oscillatory_amplitude_spectra.svg": notes = ["DC is retained in all numerical evidence and FFT inputs; display omits k=0 only."]
		make_svg(directory / name, title, xlabel, ylabel, lines, notes)
		digest, size = file_identity(directory / name)
		records.append({"path": name, "sha256": digest, "bytes": size, "sources": list(CHART_SOURCES[name])})
	return records


def report_text(identity: str, data: dict, prerequisites: dict, table_records: list[dict], chart_records: list[dict]) -> str:
	metrics = data["metricRows"]
	max_reconstruction = max(row["maxReconstructionError"] for row in metrics)
	max_energy_error = max(abs(row["totalEnergyResidual"]) for row in metrics)
	max_response_error = max((row["responseAbsoluteError"] or 0.0 for row in data["responseRows"]), default=0.0)
	root_rows = [row for row in data["responseRows"] if row["rootStatus"] != "not-applicable"]
	fixture_summary = []
	for fixture in FIXTURE_PINS:
		rows = [row for row in data["fixtureRows"] if row["fixtureId"] == fixture]
		identity_energy = next(row["timeEnergy"] for row in metrics if row["signalId"] == fixture and row["method"] == "identity")
		for method in METHODS[1:]:
			output_energy = next(row["timeEnergy"] for row in metrics if row["signalId"] == fixture and row["method"] == method)
			ratio = output_energy / identity_energy
			fixture_summary.append(f"| {fixture} | {method} | {len(rows)//4} | {identity_energy:.12g} | {output_energy:.12g} | {ratio:.12g} |")
	response_summary = []
	for signal_id in ("C02", "C04", "C05", "C06", "C07", "C08", "C09", "C10"):
		for row in data["responseRows"]:
			if row["signalId"] == signal_id and (row["method"] != "identity"):
				response_summary.append(f"| {signal_id} | {row['component']} | {row['method']} | {row['frequencyCyclesPerObservation']:.8g} | {row['idealAmplitude']:.12g} | {row['measuredGainAmplitude'] if row['measuredGainAmplitude'] is not None else 'unavailable'} | {row['wrappedPhaseDisplacementRadians'] if row['wrappedPhaseDisplacementRadians'] is not None else 'unavailable'} | {row['signedResponseBranch']} | {row['frequencyBinStatus']} |")
	sections = [
		"# Aetherion FD2 — Smoothing and Spectral Preservation (R1)", "",
		f"- **Candidate identity:** `{identity}`", "- **Status:** candidate for architectural review; acceptance is not claimed.",
		f"- **Frozen expectations:** `{EXPECTATIONS_RELATIVE}` at `{EXPECTATIONS_REVISION}`; committed before numerical execution.",
		f"- **Starting accepted-main revision:** `{START_REVISION}`.",
		f"- **Accepted FD1 R1:** `{FD1_IDENTITY}`; manifest `{FD1_MANIFEST_SHA256}`; exact report copy verified.",
		f"- **Accepted CP2.4 R1:** `{CP24_IDENTITY}`; manifest `{CP24_MANIFEST_SHA256}`; exact report copy and analytical/fixture table associations verified.",
		"- **FFT:** existing TensorSpace `SpectralEstimator`; unnormalized MathNet forward transform. Full-spectrum comparison uses conjugate symmetry and the independent O(N²) direct DFT; inverse reconstruction is a reference-only direct IDFT.",
		"- **Scope:** Identity and trailing MA-2/MA-3/MA-5; ten exact synthetic controls and three accepted synthetic baseline fixture windows; no ranking or forecast-quality claim.", "",
		"## Protocol and support", "",
		"Each signal and all four methods use exactly matched observation coordinates and sample length. Analytic warm-up uses formula-evaluated preceding samples; fixture warm-up uses the actual eligible four source rows at ordinals 396–399. Fixture output coordinates are the accepted rows at ordinals 400–439. No circular wrap, future sample, interpolation, centered average, padding, taper, detrending, or DC removal is used.",
		"The ten controls cover constant DC, alternating period 2, single tones, exact response roots at f=0.5/0.333…/0.2/0.4, positive and negative signed response branches, and the FD1 N=40 period-20 plus period-4 signal. Exact response roots have zero ideal gain; their phase is unavailable. The analytic response is `H_m(f)=(1/m)Σ[j=0..m−1]exp(−i2πfj)`, and its nonroot ideal group delay is `(m−1)/2` observations. Negative signed response adds a π phase-branch offset; wrapped phase displacement is not group delay.", "",
		"## Numerical summary", "",
		f"The TensorSpace forward estimator succeeded for **{len(metrics)} transformed series** (40 analytic and 12 fixture-method series); there are **{len(data['spectrumRows'])} full-spectrum bins**, **120 unique fixture coordinates across {len(data['fixtureRows'])} fixture/method rows**, **{len(data['responseRows'])} analytical component/method response rows**, and **{len(root_rows)} root checks**.",
		f"Maximum reconstruction absolute residual: `{max_reconstruction:.6g}`. Maximum time-versus-spectral total-energy residual: `{max_energy_error:.6g}`. Maximum measured-versus-closed-form complex response error: `{max_response_error:.6g}`. All configured tolerances are unchanged; status is independently recomputed by the verifier.", "",
		"### Complex gain, amplitude, phase, and roots", "",
		"| Control | Component | Method | f (cycles/observation) | Ideal amplitude | Measured gain amplitude | Wrapped phase displacement (rad) | Signed branch | Bin status |", "|---|---|---|---:|---:|---:|---:|---|---|", *response_summary, "",
		"At roots, the input coefficient is resolved and the complex gain retains the measured numerical residual; output phase and phase displacement are unavailable when output amplitude is unresolved. Frequency preservation is reported only for resolved nonroot outputs at the declared bin. The CP2.4 accepted analytic tables are attached where they contain the exact same frequency/width; all response cells are independently evaluated against the frozen closed-form reference.", "",
		"### DC and oscillatory energy", "",
		"For each output the verifier separately reconciles time-domain total energy, full spectral energy, DC energy, non-DC energy, centered time energy, mean-square power, and oscillatory mean-square power. Total, DC, and oscillatory output/input ratios are not pooled. Zero denominators are unavailable; finite-window ratios can exceed one.", "",
		"### Accepted fixture comparisons", "",
		"| Fixture | Method | Matched coordinates | Identity energy | Output energy | Total-energy ratio |", "|---|---|---:|---:|---:|---:|", *fixture_summary, "",
		"The fixtures are rounded finite-window synthetic records, not bin-centered periodic controls. Their source identity, accepted CP2.4 experiment/source association, availability, rows, dates, source values, and all four actual warm-up observations are retained. Historical evidence is read-only.", "",
		"## Charts", "",
		*[f"![{Path(chart['path']).stem}]({PurePosixPath('../../research/fd2/results-r1') / chart['path']})" for chart in chart_records], "",
		"## Evidence and verification", "",
		f"The package manifest binds `{len(table_records)}` deterministic gzip tables, `{len(chart_records)}` SVG charts, exact chart-source mappings, raw/decoded table hashes and lengths, accepted prerequisite pins, TensorSpace and research implementation provenance, frozen expectations, and the report-copy bytes/path. Historical prerequisite evidence was validated in accepted-complete mode; historical numerical pipelines were not rerun.",
		"## Limitations and stop boundary", "",
		"TensorSpace still exposes only nonnegative-frequency bins and no public inverse FFT. Negative-frequency coefficients use real-input conjugate symmetry checked against the direct O(N²) DFT; reconstruction is therefore a reference-only direct IDFT, not validation of a TensorSpace inverse transform. Exact-bin analytic controls establish the frozen periodic response; rounded fixture spectra remain finite-window descriptive evidence. Group delay is the closed-form branch slope, not an estimate from one measured frequency. No full historical experiment matrix, real-market data, statistical inference, or forecasting is included.",
		"All accepted evidence and fixture inputs remain unchanged. Findings are descriptive for these exact finite synthetic signals only; they do not establish noise removal, signal superiority, statistical significance, prediction, market behavior, or investment conclusions. **Stop for architectural review before FD2 acceptance or FD3 implementation.**", ""]
	return "\n".join(sections)


def require_clean_execution_state() -> tuple[str, str]:
	revision = subprocess.run(["git", "rev-parse", "HEAD"], cwd=ROOT, check=True, capture_output=True, text=True).stdout.strip()
	branch = subprocess.run(["git", "branch", "--show-current"], cwd=ROOT, check=True, capture_output=True, text=True).stdout.strip()
	status = subprocess.run(["git", "status", "--porcelain"], cwd=ROOT, check=True, capture_output=True, text=True).stdout.strip()
	if branch != "draft/FD2" or status:
		raise ValueError("FD2 numerical execution requires committed code on a clean draft/FD2 worktree")
	frozen = subprocess.run(["git", "show", f"{EXPECTATIONS_REVISION}:{EXPECTATIONS_RELATIVE}"], cwd=ROOT, check=True, capture_output=True).stdout
	working_expectations = (ROOT / PurePosixPath(EXPECTATIONS_RELATIVE)).read_bytes().replace(b"\r\n", b"\n")
	if frozen != working_expectations:
		raise ValueError("FD2 V1 frozen expectations do not match their committed Git blob")
	return revision, branch


def build_package(output: Path, report_copy: Path, fixture_dir: Path, accepted_package: Path) -> dict:
	revision, _ = require_clean_execution_state()
	if output.exists() or output.with_name(output.name + ".staging").exists() or report_copy.exists():
		raise ValueError("FD2 output, staging directory, or report copy already exists")
	if report_copy.resolve() != REPORT_COPY.resolve():
		raise ValueError("FD2 report copy must use its exact frozen repository path")
	implementation = implementation_provenance(revision)
	prereq_results = verify_prerequisites()
	scope, cp24_refs, prereq_material = read_accepted_tables(accepted_package)
	if prereq_results["fd1"].get("analysisIdentity") != FD1_IDENTITY or prereq_results["fd1"].get("acceptedManifestDigestPinned") is not True:
		raise ValueError("FD1 accepted R1 verification result is not pinned")
	if prereq_results["cp2_4"].get("analysisIdentity") != CP24_IDENTITY or prereq_results["cp2_4"].get("acceptedManifestDigestPinned") is not True:
		raise ValueError("CP2.4 accepted R1 verification result is not pinned")
	input_signals = controls() + load_fixture_series(fixture_dir, scope)
	prepared, sample_rows, inventory_rows = make_runner_input(input_signals)
	runner_project = WORK / "runner" / "Aetherion.FD2.Runner.csproj"
	subprocess.run(["dotnet", "build", str(runner_project), "--configuration", "Release"], cwd=ROOT, check=True)
	with tempfile.TemporaryDirectory(prefix="fd2-runner-") as temporary:
		input_path = Path(temporary) / "input.json"
		input_path.write_text(json.dumps({"series": prepared}, separators=(",", ":"), allow_nan=False), encoding="utf-8", newline="\n")
		completed = subprocess.run(["dotnet", "run", "--no-build", "--configuration", "Release", "--project", str(runner_project), "--", "--input", str(input_path)], cwd=ROOT, capture_output=True, text=True, encoding="utf-8")
		if completed.returncode != 0:
			raise RuntimeError(f"TensorSpace FD2 runner failed ({completed.returncode}): {completed.stderr.strip()}")
		runner = json.loads(completed.stdout)
	if runner.get("implementation") != implementation["tensorSpaceApi"] or runner.get("backend") != implementation["fftBackend"] or runner.get("window") != "Rectangular" or len(runner.get("series", [])) != 52:
		raise ValueError("TensorSpace FD2 runner identity or fixed series inventory differs")
	data = compute_science(runner, input_signals, sample_rows, inventory_rows, cp24_refs)
	if len(data["metricRows"]) != 52 or len(data["fixtureRows"]) != 480 or len(data["responseRows"]) != 48:
		raise ValueError("FD2 frozen experiment inventory count mismatch")
	failed_series = [f"{row['signalId']}/{row['method']}" for row in data["metricRows"] if row["acceptanceStatus"] != "passed"]
	failed_responses = [f"{row['signalId']}/{row['method']}" for row in data["responseRows"] if row["responseStatus"] != "passed" or row["rootStatus"] == "failed"]
	if failed_series or failed_responses:
		raise ValueError(f"FD2 frozen numerical acceptance failed: series={failed_series}; responses={failed_responses}")
	staging = output.with_name(output.name + ".staging")
	staging.mkdir(parents=True)
	report_created = False
	try:
		table_records = []
		collections = (("input_inventory.csv.gz", data["inputRows"]), ("series_samples.csv.gz", data["sampleRows"]),
					   ("complex_spectra.csv.gz", data["spectrumRows"]), ("series_metrics.csv.gz", data["metricRows"]),
					   ("response_metrics.csv.gz", data["responseRows"]), ("fixture_coordinates.csv.gz", data["fixtureRows"]))
		for name, rows in collections:
			table_records.append(write_gzip_csv(staging / name, TABLE_HEADERS[name], rows))
		chart_records = make_charts(staging, data)
		expectation = subprocess.run(["git", "show", f"{EXPECTATIONS_REVISION}:{EXPECTATIONS_RELATIVE}"], cwd=ROOT, check=True, capture_output=True).stdout
		artifact_material = [{"kind": "table", "path": item["path"], "sha256": item["sha256"], "bytes": item["bytes"], "contentSha256": item["contentSha256"], "contentBytes": item["contentBytes"], "rowCount": item["rowCount"]} for item in table_records]
		artifact_material += [{"kind": "chart", **item} for item in chart_records]
		material = {"schema": MANIFEST_SCHEMA, "schemaVersion": 1, "candidateStatus": "candidate-awaiting-architectural-review",
			"startingAcceptedMainRevision": START_REVISION, "expectations": {"path": EXPECTATIONS_RELATIVE, "revision": EXPECTATIONS_REVISION, "sha256": sha256(expectation), "bytes": len(expectation)},
			"acceptedPrerequisites": prereq_material, "implementation": implementation,
			"selection": {"controls": [f"C{i:02d}" for i in range(1, 11)], "fixtures": ["L04", "L05", "L06"], "methods": list(METHODS),
				"seriesCount": 52, "fixtureCoordinateCount": 120, "fixtureCoordinateMethodRows": 480, "responseRowCount": 48, "rootFrequencies": {"MA2": [0.5], "MA3": [1/3], "MA5": [0.2, 0.4]},
				"frequencyUnit": "cycles per observation", "window": "rectangular", "retainDc": True, "zeroPadding": False, "detrending": False,
				"fixtureOrdinals": {"warmup": [396,397,398,399], "first": 400, "last": 439},
				"forwardDft": "unnormalized; exp(-i2πkn/N)", "inverseReference": "direct O(N²) IDFT; 1/N", "phaseThreshold": "1e-12*max(1,max(abs(x)))",
				"tolerances": {"coefficientAndReconstruction": "64*2^-52*N*max(1,sum(abs(x)))", "energy": "64*2^-52*N*max(1,sum(x^2))", "complexResponse": 1e-11, "cp24Response": 1e-12, "rootAmplitude": "1e-11*max(1,max(abs(x)))"}},
			"inventory": {"tables": table_records, "charts": chart_records, "chartSources": {key: list(value) for key, value in CHART_SOURCES.items()}},
			"analysisSummary": {"seriesCount": 52, "analyticSeriesCount": 40, "fixtureSeriesCount": 12, "fullSpectrumBins": len(data["spectrumRows"]),
				"fixtureCoordinateCount": 120, "fixtureCoordinateRows": len(data["fixtureRows"]), "responseRows": len(data["responseRows"]), "rootChecks": data["rootCount"],
				"allSeriesPassed": all(row["acceptanceStatus"] == "passed" for row in data["metricRows"]),
				"allResponsesPassed": all(row["responseStatus"] == "passed" for row in data["responseRows"]),
				"allRootsPassed": all(row["rootStatus"] != "failed" for row in data["responseRows"]),
				"maximumResponseError": max(data["responseErrors"], default=0.0)}}
		identity = f"{IDENTITY_SCHEMA}:{sha256(canonical_json(material))}"
		report = report_text(identity, data, prereq_material, table_records, chart_records).encode("utf-8")
		(staging / "FD2_SCIENTIFIC_REPORT_R1.md").write_bytes(report)
		report_copy.parent.mkdir(parents=True, exist_ok=True)
		report_copy.write_bytes(report)
		report_created = True
		manifest = {**material, "analysisIdentity": identity, "identityMaterial": material,
					"report": {"path": "FD2_SCIENTIFIC_REPORT_R1.md", "copyRelativePath": REPORT_RELATIVE, "sha256": sha256(report), "bytes": len(report)}}
		(staging / "analysis_manifest.v1.json").write_bytes(json.dumps(manifest, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False).encode("utf-8") + b"\n")
		os.replace(staging, output)
		verified = verify_package(output, report_copy)
		return {"analysisIdentity": identity, "manifestSha256": file_identity(output / "analysis_manifest.v1.json")[0],
				"seriesCount": 52, "fixtureCoordinateCount": 120, "fixtureCoordinateRows": 480, "fullSpectrumBins": len(data["spectrumRows"]),
				"responseRows": len(data["responseRows"]), "rootChecks": data["rootCount"], "verification": verified}
	except Exception:
		if staging.exists():
			shutil.rmtree(staging)
		if report_created and report_copy.exists():
			report_copy.unlink()
		raise


def safe_artifact_path(value: str) -> Path:
	candidate = PurePosixPath(value)
	windows_candidate = PureWindowsPath(value)
	if candidate.is_absolute() or windows_candidate.is_absolute() or windows_candidate.drive or ".." in candidate.parts or "\\" in value or not candidate.parts or candidate.as_posix() != value:
		raise ValueError(f"unsafe FD2 artifact path: {value}")
	return Path(*candidate.parts)


def read_table(path: Path, record: dict, expected_header: tuple[str, ...]) -> list[dict]:
	raw = path.read_bytes()
	if sha256(raw) != record["sha256"] or len(raw) != record["bytes"]:
		raise ValueError(f"raw table digest/length mismatch: {path.name}")
	decoded = gzip.decompress(raw)
	if sha256(decoded) != record["contentSha256"] or len(decoded) != record["contentBytes"]:
		raise ValueError(f"decoded table digest/length mismatch: {path.name}")
	text = decoded.decode("utf-8")
	if text.startswith("\ufeff") or "\r" in text or not text.endswith("\n"):
		raise ValueError(f"noncanonical decoded table encoding: {path.name}")
	reader = csv.DictReader(io.StringIO(text, newline=""))
	if tuple(reader.fieldnames or ()) != expected_header:
		raise ValueError(f"table schema/header mismatch: {path.name}")
	rows = list(reader)
	if len(rows) != record["rowCount"]:
		raise ValueError(f"table row-count mismatch: {path.name}")
	for row in rows:
		if None in row or set(row) != set(expected_header):
			raise ValueError(f"malformed CSV record: {path.name}")
		for key, value in row.items():
			if value == NULL:
				continue
			if key in NUMERIC_COLUMNS.get(path.name, set()):
				number = float(value)
				if not math.isfinite(number):
					raise ValueError(f"non-finite numeric value: {path.name}/{key}")
	return rows


NUMERIC_COLUMNS = {
	"input_inventory.csv.gz": {"sampleCount"},
	"series_samples.csv.gz": {"analysisIndex", "coordinate", "inputValue", "outputValue"},
	"complex_spectra.csv.gz": {"sampleCount", "binIndex", "signedCyclesPerObservation", "angularFrequencyRadiansPerObservation", "tensorReal", "tensorImaginary", "directReal", "directImaginary", "coefficientAbsoluteError", "oneSidedAmplitude", "phaseRadians", "spectralEnergyPerBin"},
	"series_metrics.csv.gz": {"sampleCount", "maxCoefficientError", "coefficientTolerance", "maxReconstructionError", "meanReconstructionError", "reconstructionRmse", "relativeL2Error", "maxImaginaryResidual", "timeEnergy", "spectralEnergy", "dcEnergy", "oscillatoryEnergy", "centeredTimeEnergy", "meanSquarePower", "oscillatoryMeanSquarePower", "totalEnergyResidual", "energyPartitionResidual", "centeredOscillatoryResidual", "energyTolerance", "outputInputTotalEnergyRatio", "outputInputDcEnergyRatio", "outputInputOscillatoryEnergyRatio"},
	"response_metrics.csv.gz": {"frequencyCyclesPerObservation", "angularFrequencyRadiansPerObservation", "binIndex", "inputCoefficientReal", "inputCoefficientImaginary", "outputCoefficientReal", "outputCoefficientImaginary", "measuredGainReal", "measuredGainImaginary", "measuredGainAmplitude", "amplitudeRetention", "measuredSignedRealGain", "measuredGainPhaseRadians", "inputAmplitude", "outputAmplitude", "inputPhaseRadians", "outputPhaseRadians", "wrappedPhaseDisplacementRadians", "idealGainReal", "idealGainImaginary", "idealSignedRealGain", "idealAmplitude", "idealPhaseRadians", "idealGroupDelaySamples", "rootResidualAmplitude", "responseAbsoluteError", "cp24ReferenceAbsoluteError"},
	"fixture_coordinates.csv.gz": {"scheduledSessionOrdinal", "eligibleObservationCoordinate", "physicalSourceRow", "supportCount", "inputClose", "outputClose"},
}


def recompute_package_science(input_rows: list[dict], sample_rows: list[dict], spectrum_rows: list[dict], metric_rows: list[dict], response_rows: list[dict], fixture_rows: list[dict], accepted_prerequisites: dict) -> None:
	sample_groups = {}
	for row in sample_rows:
		sample_groups.setdefault((row["signalId"], row["method"]), []).append(row)
	spectra = {}
	spectrum_records = {}
	for row in spectrum_rows:
		spectra.setdefault((row["signalId"], row["method"]), {})[int(row["binIndex"])] = complex(float(row["tensorReal"]), float(row["tensorImaginary"]))
		spectrum_records[(row["signalId"], row["method"], int(row["binIndex"]))] = row
	metric_index = {(row["signalId"], row["method"]): row for row in metric_rows}
	if len(sample_groups) != 52 or len(metric_rows) != 52 or len(fixture_rows) != 480:
		raise ValueError("FD2 series or fixture inventory reconciliation failed")
	frozen_controls = {row["signalId"]: row for row in controls()}
	inventory_index = {row["signalId"]: row for row in input_rows}
	if len(input_rows) != 13 or set(inventory_index) != set(frozen_controls) | set(FIXTURE_PINS):
		raise ValueError("FD2 input inventory is incomplete or duplicated")
	for signal_id, expected in frozen_controls.items():
		record = inventory_index[signal_id]
		if int(record["sampleCount"]) != len(expected["samples"]) or record["componentsJson"] != json.dumps(expected["components"], sort_keys=True, separators=(",", ":")):
			raise ValueError(f"FD2 analytical control inventory differs from frozen definitions: {signal_id}")
		identity_rows = sample_groups[(signal_id, "identity")]
		for sample in identity_rows:
			coordinate = int(sample["coordinate"])
			expected_value = analytic_sample(signal_id, coordinate)
			if abs(float(sample["inputValue"]) - expected_value) > 1e-14 * max(1.0, abs(expected_value)):
				raise ValueError(f"FD2 analytical input differs from frozen formula: {signal_id}/{coordinate}")
	for signal_id in inventory_index:
		groups = [sample_groups[(signal_id, method)] for method in METHODS]
		reference_coordinates = [row["coordinate"] for row in groups[0]]
		reference_inputs = [row["inputValue"] for row in groups[0]]
		for rows in groups[1:]:
			if [row["coordinate"] for row in rows] != reference_coordinates or [row["inputValue"] for row in rows] != reference_inputs:
				raise ValueError(f"FD2 methods do not share identical support/input coordinates: {signal_id}")
	for fixture_id, pin in FIXTURE_PINS.items():
		association = accepted_prerequisites.get("fixtureAssociations", {}).get(fixture_id)
		if not association or association["sourceSha256"] != pin["sha256"] or association["sourceIdentity"] != pin["sourceIdentity"] or association["fixtureManifestSha256"] != pin["manifestSha256"]:
			raise ValueError(f"FD2 accepted fixture association pin mismatch: {fixture_id}")
		inventory = inventory_index[fixture_id]
		if inventory["sourceFile"] != association["sourceFile"] or inventory["sourceSha256"] != association["sourceSha256"] or inventory["sourceIdentity"] != association["sourceIdentity"] or inventory["datasetFingerprint"] != association["datasetFingerprint"] or inventory["acceptedExperimentIdentity"] != association["acceptedExperimentIdentity"] or inventory["acceptedExperimentManifestSha256"] != association["acceptedExperimentManifestSha256"]:
			raise ValueError(f"FD2 input-inventory fixture association mismatch: {fixture_id}")
	metric_float_fields = ("timeEnergy", "spectralEnergy", "dcEnergy", "oscillatoryEnergy", "centeredTimeEnergy", "meanSquarePower", "oscillatoryMeanSquarePower")
	for key, rows in sample_groups.items():
		rows.sort(key=lambda row: int(row["analysisIndex"]))
		if [int(row["analysisIndex"]) for row in rows] != list(range(len(rows))):
			raise ValueError(f"sample coordinate sequence is incomplete: {key}")
		values = [float(row["outputValue"]) for row in rows]
		input_values = [float(row["inputValue"]) for row in rows]
		count = len(values)
		transform_width = MA_WIDTHS[key[1]]
		warmup = [float(value) for value in (rows[0]["warmupValues"].split(";") if rows[0]["warmupValues"] != NULL and rows[0]["warmupValues"] else [])]
		if any(not math.isfinite(value) for value in warmup):
			raise ValueError(f"FD2 warm-up contains a non-finite value: {key}")
		if transform_width > 1 and len(warmup) != transform_width - 1:
			raise ValueError(f"FD2 warm-up count mismatch: {key}")
		for index, row in enumerate(rows):
			expected_output = input_values[index] if transform_width == 1 else sum(
				input_values[index - offset] if index - offset >= 0 else warmup[-(index - offset) - 1]
				for offset in range(transform_width)) / transform_width
			if abs(float(row["outputValue"]) - expected_output) > 1e-12 * max(1.0, abs(expected_output)):
				raise ValueError(f"FD2 trailing support/transformation mismatch: {key}/{index}")
		reconstructed_samples = []
		coefficients = spectra[key]
		if len(coefficients) != count or sorted(coefficients) != list(range(count)):
			raise ValueError(f"full spectral bin inventory mismatch: {key}")
		computed_direct = direct_dft(values)
		coefficient_error = max(abs(coefficients[k] - computed_direct[k]) for k in range(count))
		coefficient_tolerance = 64 * EPSILON * count * max(1.0, sum(map(abs, values)))
		for k, reference in enumerate(computed_direct):
			record = spectrum_records[(key[0], key[1], k)]
			error = abs(coefficients[k] - reference)
			if abs(complex(float(record["directReal"]), float(record["directImaginary"])) - reference) > coefficient_tolerance or abs(float(record["coefficientAbsoluteError"]) - error) > max(1e-12, error * 1e-10):
				raise ValueError(f"FD2 direct-spectrum evidence mismatch: {key}/{k}")
			amplitude, phase, phase_status = phase_for(coefficients[k], count, k, values)
			if abs(float(record["oneSidedAmplitude"]) - amplitude) > 1e-12 or record["phaseStatus"] != phase_status or (phase is None and record["phaseRadians"] != NULL) or (phase is not None and abs(float(record["phaseRadians"]) - phase) > 1e-12):
				raise ValueError(f"FD2 one-sided amplitude/phase evidence mismatch: {key}/{k}")
		sample_error = []
		for n in range(count):
			x = sum(coefficients[k] * complex(math.cos(2 * math.pi * k * n / count), math.sin(2 * math.pi * k * n / count)) for k in range(count)) / count
			reconstructed_samples.append(x)
			sample_error.append(abs(x.real - values[n]))
		max_imag = max(abs(value.imag) for value in reconstructed_samples)
		total = energy(values)
		spectral = sum(abs(coefficients[k]) ** 2 / count for k in range(count))
		dc = abs(coefficients[0]) ** 2 / count
		osc = sum(abs(coefficients[k]) ** 2 / count for k in range(1, count))
		mean = sum(values) / count
		centered = energy([value - mean for value in values])
		energy_tolerance = 64 * EPSILON * count * max(1.0, total)
		recorded = metric_index[key]
		mean_error = sum(sample_error) / count
		rmse = math.sqrt(sum(value * value for value in sample_error) / count)
		relative_l2 = math.sqrt(sum(value * value for value in sample_error) / total) if total else None
		partition_residual = total - dc - osc
		centered_residual = centered - osc
		check_values = {"timeEnergy": total, "spectralEnergy": spectral, "dcEnergy": dc, "oscillatoryEnergy": osc, "centeredTimeEnergy": centered,
						"meanSquarePower": total / count, "oscillatoryMeanSquarePower": centered / count,
						"totalEnergyResidual": total - spectral, "energyPartitionResidual": partition_residual, "centeredOscillatoryResidual": centered_residual,
						"maxCoefficientError": coefficient_error, "maxReconstructionError": max(sample_error), "meanReconstructionError": mean_error,
						"reconstructionRmse": rmse, "maxImaginaryResidual": max_imag}
		for name, number in check_values.items():
			if abs(float(recorded[name]) - number) > max(1e-11, abs(number) * 1e-12):
				raise ValueError(f"FD2 independently recomputed metric mismatch: {key}/{name}")
		if abs(total - spectral) > energy_tolerance or abs(total - dc - osc) > energy_tolerance or abs(centered - osc) > energy_tolerance:
			raise ValueError(f"FD2 energy reconciliation failed: {key}")
		expected_reconstruction = "passed" if coefficient_error <= coefficient_tolerance and max(sample_error) <= coefficient_tolerance and max_imag <= coefficient_tolerance else "failed"
		expected_energy = "passed" if max(abs(total - spectral), abs(partition_residual), abs(centered_residual)) <= energy_tolerance else "failed"
		if recorded["reconstructionStatus"] != expected_reconstruction or recorded["energyStatus"] != expected_energy or recorded["acceptanceStatus"] != ("passed" if expected_reconstruction == expected_energy == "passed" else "failed"):
			raise ValueError(f"FD2 recorded validation status is not independently derived: {key}")
		if abs(float(recorded["energyTolerance"]) - energy_tolerance) > energy_tolerance * 1e-12:
			raise ValueError(f"FD2 energy tolerance changed: {key}")
		if abs(float(recorded["coefficientTolerance"]) - coefficient_tolerance) > coefficient_tolerance * 1e-12:
			raise ValueError(f"FD2 coefficient tolerance changed: {key}")
		if (relative_l2 is None and recorded["relativeL2Error"] != NULL) or (relative_l2 is not None and abs(float(recorded["relativeL2Error"]) - relative_l2) > max(1e-12, abs(relative_l2) * 1e-12)):
			raise ValueError(f"FD2 relative reconstruction denominator/status mismatch: {key}")
		for row in rows:
			if row["sourceKind"] == "accepted-baseline-fixture":
				expected_association = accepted_prerequisites["fixtureAssociations"][row["signalId"]]
				if row["sourceFile"] != expected_association["sourceFile"]:
					raise ValueError(f"FD2 fixture source file mismatch: {key}")
			elif row["sourceKind"] != "analytical-control":
				raise ValueError(f"FD2 unexpected source category: {key}")
		original_rows = sample_groups[(key[0], "identity")]
		input_total = energy([float(row["outputValue"]) for row in original_rows])
		input_coeff = spectra[(key[0], "identity")]
		input_dc = abs(input_coeff[0]) ** 2 / count
		input_osc = sum(abs(input_coeff[k]) ** 2 / count for k in range(1, count))
		expected_ratios = (total / input_total if input_total else None, dc / input_dc if input_dc else None, osc / input_osc if input_osc else None)
		for name, expected in zip(("outputInputTotalEnergyRatio", "outputInputDcEnergyRatio", "outputInputOscillatoryEnergyRatio"), expected_ratios):
			actual = recorded[name]
			if (expected is None and actual != NULL) or (expected is not None and abs(float(actual) - expected) > max(1e-12, abs(expected) * 1e-12)):
				raise ValueError(f"FD2 zero-denominator or energy ratio mismatch: {key}/{name}")
	if len(response_rows) != 48 or len({(r["signalId"], r["component"], r["method"]) for r in response_rows}) != 48:
		raise ValueError("FD2 analytical response row inventory mismatch")
	for row in response_rows:
		if row["inputCoefficientResolved"] != "true":
			raise ValueError("FD2 response ratio uses an unresolved input coefficient")
		if row["inputCoefficientResolved"] == "true":
			input_coefficient = complex(float(row["inputCoefficientReal"]), float(row["inputCoefficientImaginary"]))
			output_coefficient = complex(float(row["outputCoefficientReal"]), float(row["outputCoefficientImaginary"]))
			gain = output_coefficient / input_coefficient
			ideal = ideal_response(MA_WIDTHS[row["method"]], float(row["frequencyCyclesPerObservation"]))
			tolerance = 1e-11
			if abs(gain - ideal) > tolerance:
				raise ValueError(f"measured complex response fails closed-form reference: {row['signalId']}/{row['method']}")
			if abs(float(row["responseAbsoluteError"]) - abs(gain - ideal)) > 1e-12 or abs(float(row["idealGainReal"]) - ideal.real) > 1e-12 or abs(float(row["idealGainImaginary"]) - ideal.imag) > 1e-12:
				raise ValueError("FD2 response error/reference fields do not reconcile")
			gain_fields = (float(row["measuredGainReal"]), float(row["measuredGainImaginary"]))
			if abs(complex(*gain_fields) - gain) > 1e-12 or abs(float(row["measuredGainAmplitude"]) - abs(gain)) > 1e-12 or abs(float(row["amplitudeRetention"]) - abs(gain)) > 1e-12:
				raise ValueError("FD2 recorded complex response ratio mismatch")
			width = MA_WIDTHS[row["method"]]
			f = float(row["frequencyCyclesPerObservation"])
			root = width > 1 and abs(ideal) <= 1e-13
			signed = 1.0 if width == 1 else (1.0 if f == 0 else math.sin(math.pi * width * f) / (width * math.sin(math.pi * f)))
			measured_signed = (gain * complex(math.cos(math.pi * f * (width - 1)), math.sin(math.pi * f * (width - 1)))).real
			if abs(float(row["measuredSignedRealGain"]) - measured_signed) > 1e-12 or abs(float(row["idealSignedRealGain"]) - signed) > 1e-12:
				raise ValueError("FD2 signed response branch mismatch")
			expected_branch = "zero" if root else ("positive" if signed > 0 else "negative")
			if row["signedResponseBranch"] != expected_branch:
				raise ValueError("FD2 signed response branch label mismatch")
			input_record = spectrum_records[(row["signalId"], "identity", int(row["binIndex"]))]
			output_record = spectrum_records[(row["signalId"], row["method"], int(row["binIndex"]))]
			if abs(complex(float(input_record["tensorReal"]), float(input_record["tensorImaginary"])) - input_coefficient) > 1e-12 or abs(complex(float(output_record["tensorReal"]), float(output_record["tensorImaginary"])) - output_coefficient) > 1e-12:
				raise ValueError("FD2 response operands do not match measured spectrum coefficients")
			if abs(float(row["inputAmplitude"]) - float(input_record["oneSidedAmplitude"])) > 1e-12 or abs(float(row["outputAmplitude"]) - float(output_record["oneSidedAmplitude"])) > 1e-12:
				raise ValueError("FD2 response amplitude operands do not match measured spectrum")
			if row["cp24Reference"] != NULL and float(row["cp24ReferenceAbsoluteError"]) > 1e-12:
				raise ValueError("FD2 accepted CP2.4 analytical response comparison failed")
			if row["responseStatus"] != "passed":
				raise ValueError("FD2 response status differs from recomputed acceptance")
			if root != (row["rootStatus"] == "passed") and row["rootStatus"] != "not-applicable":
				raise ValueError("FD2 exact-root status mismatch")
			output_samples = [float(sample["outputValue"]) for sample in sample_groups[(row["signalId"], row["method"])]]
			output_amplitude, output_phase, status = phase_for(output_coefficient, int(metric_index[(row["signalId"], row["method"])]["sampleCount"]), int(row["binIndex"]), output_samples)
			if status == "unresolved" and row["phaseStatus"] != "unavailable-output-unresolved":
				raise ValueError("unresolved output phase was reported as available")
			if status == "resolved" and row["phaseStatus"] != "resolved":
				raise ValueError("resolved output phase was not reported")
			if (output_phase is None and row["outputPhaseRadians"] != NULL) or (output_phase is not None and abs(float(row["outputPhaseRadians"]) - output_phase) > 1e-12):
				raise ValueError("FD2 output phase value/status mismatch")
			input_samples = [float(sample["outputValue"]) for sample in sample_groups[(row["signalId"], "identity")]]
			input_amplitude, input_phase, input_status = phase_for(input_coefficient, int(metric_index[(row["signalId"], "identity")]["sampleCount"]), int(row["binIndex"]), input_samples)
			expected_displacement = wrapped_phase(output_phase - input_phase) if output_phase is not None and input_phase is not None else None
			if expected_displacement is None and row["wrappedPhaseDisplacementRadians"] != NULL or expected_displacement is not None and abs(float(row["wrappedPhaseDisplacementRadians"]) - expected_displacement) > 1e-12:
				raise ValueError("FD2 wrapped phase displacement mismatch")
			expected_frequency_status = "annihilated-at-analytic-root" if root else ("preserved-at-declared-bin" if status == "resolved" else "unresolved-output")
			if row["frequencyBinStatus"] != expected_frequency_status:
				raise ValueError("FD2 frequency-bin preservation status mismatch")
			expected_delay = None if root else (0.0 if width == 1 else (width - 1) / 2)
			if expected_delay is None and row["idealGroupDelaySamples"] != NULL or expected_delay is not None and abs(float(row["idealGroupDelaySamples"]) - expected_delay) > 1e-12:
				raise ValueError("FD2 group-delay interpretation mismatch")
			root_threshold = 1e-11 * max(1.0, max(map(abs, output_samples)))
			expected_root_status = "passed" if root and output_amplitude <= root_threshold and abs(gain - ideal) <= tolerance else "not-applicable" if not root else "failed"
			if row["rootStatus"] != expected_root_status:
				raise ValueError("FD2 exact-root numerical residual status mismatch")
	for fixture in FIXTURE_PINS:
		rows = [row for row in fixture_rows if row["fixtureId"] == fixture]
		if len(rows) != 160 or {row["transformation"] for row in rows} != set(METHODS) or {int(row["scheduledSessionOrdinal"]) for row in rows} != set(range(400, 440)):
			raise ValueError(f"FD2 accepted fixture support/inventory mismatch: {fixture}")
		for row in rows:
			expected_association = accepted_prerequisites["fixtureAssociations"][fixture]
			if row["fixtureManifestSha256"] != FIXTURE_PINS[fixture]["manifestSha256"] or row["sourceSha256"] != FIXTURE_PINS[fixture]["sha256"] or row["sourceIdentity"] != expected_association["sourceIdentity"] or row["datasetFingerprint"] != expected_association["datasetFingerprint"] or row["acceptedExperimentIdentity"] != expected_association["acceptedExperimentIdentity"]:
				raise ValueError(f"FD2 accepted fixture identity mismatch: {fixture}")
			ordinal = int(row["scheduledSessionOrdinal"])
			if int(row["physicalSourceRow"]) != ordinal + 2 or int(row["eligibleObservationCoordinate"]) != ordinal:
				raise ValueError(f"FD2 fixture source row/coordinate mapping mismatch: {fixture}/{ordinal}")
			width = MA_WIDTHS[row["transformation"]]
			source_sample = next(sample for sample in sample_groups[(fixture, row["transformation"])] if int(sample["coordinate"]) == ordinal)
			if abs(float(source_sample["outputValue"]) - float(row["outputClose"])) > 1e-12 or abs(float(source_sample["inputValue"]) - float(row["inputClose"])) > 1e-12 or source_sample["sourceCsvRow"] != row["physicalSourceRow"] or source_sample["sessionDate"] != row["sessionDate"] or source_sample["dataAvailableAtUtc"] != row["dataAvailableAtUtc"]:
				raise ValueError(f"FD2 fixture-coordinate and series sample tables disagree: {fixture}/{ordinal}/{row['transformation']}")
			expected_warmup = [str(ordinal - offset) for offset in range(1, width)]
			actual_warmup = row["warmupOrdinals"].split(";") if row["warmupOrdinals"] else []
			if actual_warmup != expected_warmup:
				raise ValueError(f"FD2 fixture warm-up provenance mismatch: {fixture}/{ordinal}")
			if source_sample["warmupCoordinates"] != row["warmupOrdinals"] or source_sample["warmupValues"] != row["warmupValues"] or source_sample["warmupPhysicalSourceRows"] != row["warmupPhysicalSourceRows"] or source_sample["warmupAvailabilityTimestamps"] != row["warmupAvailabilityTimestamps"]:
				raise ValueError(f"FD2 fixture warm-up tables disagree: {fixture}/{ordinal}/{row['transformation']}")
		source_path = FIXTURE_DIR / FIXTURE_PINS[fixture]["file"]
		if file_identity(source_path)[0] != FIXTURE_PINS[fixture]["sha256"]:
			raise ValueError(f"FD2 accepted source fixture digest mismatch: {fixture}")
		with source_path.open("r", encoding="utf-8", newline="") as stream:
			source_records = list(csv.DictReader(stream))
		source_by_ordinal = {int(source["ProviderRevisionId"].rsplit(":", 1)[1]): source for source in source_records}
		if len(source_by_ordinal) != 512:
			raise ValueError(f"FD2 accepted source fixture mapping is incomplete: {fixture}")
		for row in rows:
			ordinal = int(row["scheduledSessionOrdinal"])
			source = source_by_ordinal[ordinal]
			if int(row["physicalSourceRow"]) != ordinal + 2 or row["sessionDate"] != source["Date"] or row["dataAvailableAtUtc"] != source["DataAvailableAtUtc"] or row["providerRevisionId"] != source["ProviderRevisionId"] or abs(float(row["inputClose"]) - float(source["Close"])) > 1e-12:
				raise ValueError(f"FD2 fixture source row values/availability differ: {fixture}/{ordinal}")
			width = MA_WIDTHS[row["transformation"]]
			expected_output = sum(float(source_by_ordinal[ordinal - offset]["Close"]) for offset in range(width)) / width
			if abs(float(row["outputClose"]) - expected_output) > 1e-12 * max(1.0, abs(expected_output)):
				raise ValueError(f"FD2 fixture trailing output differs from accepted source support: {fixture}/{ordinal}/{row['transformation']}")


def verify_package(package: Path, report_copy: Path | None = None, expected_identity: str | None = None, expected_manifest_sha256: str | None = None) -> dict:
	manifest_path = package / "analysis_manifest.v1.json"
	raw_manifest = manifest_path.read_bytes()
	manifest = json.loads(raw_manifest.decode("utf-8"), parse_constant=lambda value: (_ for _ in ()).throw(ValueError(f"invalid JSON numeric constant {value}")))
	material = manifest.get("identityMaterial")
	if not isinstance(material, dict) or manifest.get("schema") != MANIFEST_SCHEMA or manifest.get("schemaVersion") != 1:
		raise ValueError("FD2 manifest schema or identity material is invalid")
	identity = f"{IDENTITY_SCHEMA}:{sha256(canonical_json(material))}"
	if identity != manifest.get("analysisIdentity") or material != {key: value for key, value in manifest.items() if key not in ("analysisIdentity", "identityMaterial", "report")}:
		raise ValueError("FD2 duplicated manifest identity material does not reconcile")
	if expected_identity is not None and expected_identity != identity:
		raise ValueError("FD2 expected analysis identity mismatch")
	if expected_manifest_sha256 is not None and expected_manifest_sha256 != sha256(raw_manifest):
		raise ValueError("FD2 expected manifest digest mismatch")
	expected_paths = set(TABLE_HEADERS) | set(CHART_SOURCES) | {"analysis_manifest.v1.json", "FD2_SCIENTIFIC_REPORT_R1.md"}
	observed_paths = {path.name for path in package.iterdir()}
	if observed_paths != expected_paths:
		raise ValueError("FD2 package artifact inventory has missing or extra files")
	inventory = material.get("inventory", {})
	tables_by_path = {row["path"]: row for row in inventory.get("tables", [])}
	charts_by_path = {row["path"]: row for row in inventory.get("charts", [])}
	if set(tables_by_path) != set(TABLE_HEADERS) or set(charts_by_path) != set(CHART_SOURCES):
		raise ValueError("FD2 table/chart inventory is not exact or unique")
	if material.get("acceptedPrerequisites", {}).get("fd1", {}).get("identity") != FD1_IDENTITY or material.get("acceptedPrerequisites", {}).get("cp2_4", {}).get("identity") != CP24_IDENTITY:
		raise ValueError("FD2 accepted prerequisite identity mismatch")
	if material["acceptedPrerequisites"]["fd1"]["manifestSha256"] != FD1_MANIFEST_SHA256 or material["acceptedPrerequisites"]["cp2_4"]["manifestSha256"] != CP24_MANIFEST_SHA256:
		raise ValueError("FD2 accepted prerequisite manifest digest mismatch")
	verification_evidence = material["acceptedPrerequisites"].get("verification", {})
	if verification_evidence.get("historicalPrerequisitePipelinesRerun") is not False or verification_evidence.get("cp2_4HistoricalGates") != "recorded-evidence-validated-not-rerun":
		raise ValueError("FD2 prerequisite verification mode misrepresents historical research")
	table_data = {}
	for name, header in TABLE_HEADERS.items():
		path = package / safe_artifact_path(name)
		table_data[name] = read_table(path, tables_by_path[name], header)
	for name, record in charts_by_path.items():
		safe_artifact_path(name)
		if tuple(record.get("sources", [])) != CHART_SOURCES[name]:
			raise ValueError(f"FD2 exact chart-source association mismatch: {name}")
		if file_identity(package / name) != (record["sha256"], record["bytes"]):
			raise ValueError(f"FD2 chart digest/size mismatch: {name}")
	if material["inventory"].get("chartSources") != {key: list(value) for key, value in CHART_SOURCES.items()}:
		raise ValueError("FD2 chart-source inventory mismatch")
	recompute_package_science(table_data["input_inventory.csv.gz"], table_data["series_samples.csv.gz"], table_data["complex_spectra.csv.gz"], table_data["series_metrics.csv.gz"], table_data["response_metrics.csv.gz"], table_data["fixture_coordinates.csv.gz"], material["acceptedPrerequisites"])
	expected_rows = {"input_inventory.csv.gz": 13, "series_samples.csv.gz": 2800, "complex_spectra.csv.gz": 2800,
					 "series_metrics.csv.gz": 52, "response_metrics.csv.gz": 48, "fixture_coordinates.csv.gz": 480}
	if any(len(table_data[name]) != expected for name, expected in expected_rows.items()):
		raise ValueError("FD2 exact experiment table row inventory mismatch")
	report_record = manifest.get("report", {})
	if report_record.get("copyRelativePath") != REPORT_RELATIVE:
		raise ValueError("FD2 report-copy path association mismatch")
	report_rel = safe_artifact_path(report_record.get("path", ""))
	report = package / report_rel
	report_bytes = report.read_bytes()
	if sha256(report_bytes) != report_record.get("sha256") or len(report_bytes) != report_record.get("bytes"):
		raise ValueError("FD2 package report copy digest/size mismatch")
	if report_copy is not None:
		if report_copy.resolve() != (ROOT / PurePosixPath(REPORT_RELATIVE)).resolve() or report_copy.read_bytes() != report_bytes:
			raise ValueError("FD2 exact repository report-copy path/bytes mismatch")
	text = report_bytes.decode("utf-8")
	if identity not in text or "acceptance is not claimed" not in text:
		raise ValueError("FD2 scientific report identity association or candidate status is missing")
	summary = material.get("analysisSummary", {})
	if summary.get("seriesCount") != 52 or summary.get("analyticSeriesCount") != 40 or summary.get("fixtureSeriesCount") != 12 or summary.get("fixtureCoordinateCount") != 120 or summary.get("fixtureCoordinateRows") != 480 or summary.get("responseRows") != 48 or summary.get("allSeriesPassed") is not all(row["acceptanceStatus"] == "passed" for row in table_data["series_metrics.csv.gz"]):
		raise ValueError("FD2 manifest analysis summary does not independently reconcile")
	if summary.get("allResponsesPassed") is not all(row["responseStatus"] == "passed" for row in table_data["response_metrics.csv.gz"]):
		raise ValueError("FD2 response acceptance summary mismatch")
	if summary.get("allSeriesPassed") is not True or summary.get("allResponsesPassed") is not True:
		raise ValueError("FD2 candidate package contains a failed frozen acceptance criterion")
	if summary.get("allRootsPassed") is not all(row["rootStatus"] != "failed" for row in table_data["response_metrics.csv.gz"]) or summary.get("rootChecks") != sum(row["rootStatus"] != "not-applicable" for row in table_data["response_metrics.csv.gz"]):
		raise ValueError("FD2 root acceptance summary mismatch")
	if summary.get("allRootsPassed") is not True:
		raise ValueError("FD2 exact-root check failed")
	if summary.get("fullSpectrumBins") != len(table_data["complex_spectra.csv.gz"]) or summary.get("responseRows") != len(table_data["response_metrics.csv.gz"]):
		raise ValueError("FD2 manifest row summary mismatch")
	observed_max_response = max(float(row["responseAbsoluteError"]) for row in table_data["response_metrics.csv.gz"])
	if abs(float(summary["maximumResponseError"]) - observed_max_response) > max(1e-12, observed_max_response * 1e-12):
		raise ValueError("FD2 maximum response error summary mismatch")
	return {"packageIntegrity": "passed", "analysisIdentity": identity, "manifestSha256": sha256(raw_manifest),
			"seriesCount": summary["seriesCount"], "fullSpectrumBins": len(table_data["complex_spectra.csv.gz"]),
			"fixtureCoordinateCount": summary["fixtureCoordinateCount"], "fixtureCoordinateRows": len(table_data["fixture_coordinates.csv.gz"]), "responseRows": len(table_data["response_metrics.csv.gz"]),
			"rootChecks": summary["rootChecks"], "reportAssociated": report_copy is not None,
			"repositoryReportCopyVerified": report_copy is not None, "verificationMode": "package-only; accepted prerequisites validated as recorded evidence, not rerun"}


def main(argv: list[str] | None = None) -> int:
	parser = argparse.ArgumentParser(description=__doc__)
	sub = parser.add_subparsers(dest="command", required=True)
	build = sub.add_parser("build")
	build.add_argument("--output", type=Path, default=OUTPUT_DIR)
	build.add_argument("--report-copy", type=Path, default=REPORT_COPY)
	build.add_argument("--fixture-dir", type=Path, default=FIXTURE_DIR)
	build.add_argument("--accepted-package", type=Path, default=CP24_DIR)
	verify = sub.add_parser("verify")
	verify.add_argument("--package", type=Path, default=OUTPUT_DIR)
	verify.add_argument("--report-copy", type=Path)
	verify.add_argument("--expected-identity")
	verify.add_argument("--expected-manifest-sha256")
	args = parser.parse_args(argv)
	try:
		if args.command == "build":
			result = build_package(args.output, args.report_copy, args.fixture_dir, args.accepted_package)
		else:
			result = verify_package(args.package, args.report_copy, args.expected_identity, args.expected_manifest_sha256)
		print(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False))
		return 0
	except (OSError, ValueError, KeyError, TypeError, IndexError, json.JSONDecodeError, RuntimeError, subprocess.CalledProcessError) as error:
		print(f"FD2 analysis failed: {error}", file=sys.stderr)
		return 1


if __name__ == "__main__":
	raise SystemExit(main())
