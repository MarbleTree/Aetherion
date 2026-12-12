#!/usr/bin/env python3
"""Frozen FD4 mixed-signal analysis, TensorSpace execution, packaging, and verification."""
from __future__ import annotations

import argparse
import csv
import gzip
import hashlib
import io
import json
import math
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
WORK = Path(__file__).resolve().parent
FIXTURE_DIR = ROOT / "Aetherion" / "docs" / "evidence" / "A2_1_2_2A_3_1_source_fixtures"
CP24_PACKAGE = Path(r"D:\Aetherion-Cp1Artifacts\study\cp2_4-v1-r1")
OUTPUT_DIR = WORK / "results-r1"
REPORT_PATH = ROOT / "Aetherion" / "docs" / "evidence" / "FD4" / "FD4_SCIENTIFIC_REPORT_R1.md"
EXPECTATIONS_PATH = "Aetherion/docs/evidence/FD4/EXPECTATIONS_V1.md"
EXPECTATIONS_REVISION = "d3b1e8bdb8b129a7ab55130b6a1af2efc5325506"
EXPECTATIONS_BLOB = "eda30b1b5a426d77a849ddeb3d1eeef07892eb09"
START_REVISION = "801e3a20a6bcc092c1de6b1e402b08c5587d4b23"
IDENTITY_SCHEMA = "aetherion.a2.fd4.mixed-irregular-signal-analysis.v1"
MANIFEST_SCHEMA = "aetherion.a2.fd4.manifest.v1"
EPS = 2.0 ** -52
NULL = r"\N"
METHODS = {"identity": 1, "trailing_ma2": 2, "trailing_ma3": 3, "trailing_ma5": 5}
TREATMENTS = ("raw", "mean_centered", "ols_linear_detrended")
WINDOWS = ("rectangular", "periodic_hann", "periodic_hamming")
FD3_CORRECTED_ID = "aetherion.a2.fd3.finite-window-spectral-leakage-corrected.v2:0b77a8e4b0ed7a3562f06f4530d0c702a4ef7306dd2bf29d7d7b1ed1dfee8e3c"
FD3_CORRECTED_SHA = "7c0a792f827dcbe65afe37e96bb7ed6061f1087f6ab67153d4591eb4c674a444"
FD3_SUPPLEMENT_ID = "aetherion.a2.fd3.fixed-frequency-resolution-supplement.v1:bc1f9491be161dc99fcfb31c7537c68292ca4753acfa4f8f32e21b25ddb17025"
FD3_SUPPLEMENT_SHA = "75be083a1a4ceea1a0e44a960f3365473a07500778ab81d43c35a67b495b533d"
FD1_ID = "aetherion.a2.fd1.fft-mathematical-controls.v1:9c128cd6c523beda4ea840477927b5ed33769aa4e3f1bde513544bf4884034f2"
FD1_SHA = "0222f07ebe490fc9833a26649ec00cdcf03c3a6b87e77777ea61aff8fa7260f2"
FD2_ID = "aetherion.a2.fd2.smoothing-spectral-preservation.v1:11eb7799fc21c57e18baea25e9886d9c77f49704568df56fdf3fff2e1d038708"
FD2_SHA = "be580f67d8656acaa182823adc0c8992d8fc69888c88596e66bcad2c3608139b"
CP24_ID = "aetherion.a2.long-history-cp2-4-cross-family-synthesis.v1:bff16e73febd84bab6fdddbe34c5823620b0f48fcd09467cc253fdf0ec8baaad"
CP24_SHA = "23d1d738a724a1b5de4e156cf8bc97430f5936e9caf5063246164066d84a05c1"
CP24_REPORT_SHA = "9623008885e40ad659e977ced5e9bd8dd30a82c1a7b66451c88b297769dcaa3b"
CP24_REPORT_BYTES = 10003
FROZEN_MANIFEST_SHA = "707ed89d9c4bf32232cbe62b42bde983ab0be0258a72d4f711a8a8a22f907aaa"
SOURCE_MANIFEST_SHA = "de2cf7ed9319b7a614a9dc9ab8ffcb782683f8030aa09c27698d9ffc7bcaae65"
SOURCE_PINS = {
	"L10": ("L10.csv", "898b8c0b7346ee70b851336f67af0ca428d92a0689e6695fb2c5c36ac32b21c1", "aetherion.a1.historical-import.v1:d486b370fa8064cdd69a51171149423c235d23100f4448d256316efe67a5ed18", "aetherion.a2.segmented-manifest.v1:faccfdf8f7a36ec4281323435bb2df0a0dc02c4826c2435e931ccc10d56daa3f", "e42a87fffeb633867776ad855ffb4c947fe68b72fb4208747d637322291ad301"),
	"L11": ("L11.csv", "ad3413a6962af02dcf6853237376f268153adaeca706578a309e73c3d0e526be", "aetherion.a1.historical-import.v1:dcaea9d02e9e14f081ccb16b98143fd08a036ac0f354c44eef243e388cd3ff27", "aetherion.a2.segmented-manifest.v1:df0d509fb8208bee00bb98d4547ac836b166b06f97bf3401d4bb7104b1301305", "d6598f494404685a824025f037df84a905eb2dfc890bebd5e2796bcc5974937c"),
	"L12": ("L12.csv", "0ad97b52fa9cf508883c7a286e3808469e82b28a033cba87c53e1beb7e23583c", "aetherion.a1.historical-import.v1:ed9fce4569802037515d8065bed0a08f2e8afc427851aa51bc0e563e4f480e5d", "aetherion.a2.segmented-manifest.v1:fdedf30fae1cc3f6623354c38f5d7b1199104690ed9324959021cb94453733e2", "597160da503bc84d778760bf95b3c5400b633671ab210988cee11def5d81abaa"),
	"L13": ("L13.csv", "70613003243a66dfe36ce9edd3dd00368c305e1bde6f7b8311949e6cb8557469", "aetherion.a1.historical-import.v1:88e8d80edb0ad3b2e5da2776747579020ae72ea95cafd28646e15b726400601a", "aetherion.a2.segmented-manifest.v1:78a8fb7f1e5d71a60289d811b29ce2a1721641af1f687c5345674e6e925bcf3d", "ae41281e155d359d2d1852f54fe0786951fbb2d03ffece93c099609fe3c60882"),
}
TABLE_HEADERS = {
	"control_inventory.csv.gz": ("seriesId", "controlId", "observationCount", "startCoordinate", "method", "treatment", "window", "fixtureId", "componentCount", "componentEvaluationCount"),
	"series_samples.csv.gz": ("seriesId", "componentId", "componentKind", "localIndex", "coordinate", "original", "smoothed", "removedComponent", "residual", "windowWeight", "weightedValue", "sourceRow", "availableAtUtc"),
	"spectra.csv.gz": ("seriesId", "componentId", "binIndex", "frequency", "tensorFrequency", "frequencyResolution", "tensorReal", "tensorImaginary", "directReal", "directImaginary", "coefficientError", "oneSidedAmplitude", "coherentGain", "coherentGainCorrectedAmplitude", "spectralEnergy", "isDc", "isNyquist"),
	"component_metrics.csv.gz": ("seriesId", "componentId", "physicalFrequency", "directFrequencyReal", "directFrequencyImaginary", "directFrequencyAmplitude", "detectedBinFrequency", "frequencyEstimationError", "peakAmplitude", "amplitudeError", "coherentGainCorrectedAmplitude", "amplitudeRetention", "detectedPeakSeparation", "wrappedPhaseError", "neighborhoodEnergy", "complexContaminationRatio", "dcAmplitude", "dcEnergy", "nonDcEnergy", "apparentLowFrequencyPeakFrequency", "apparentLowFrequencyPeakAmplitude", "remainingLevelContamination", "detected", "unmatchedPeakCount", "resolutionStatus", "unavailableReason"),
	"fit_metrics.csv.gz": ("seriesId", "componentId", "treatment", "removedMean", "fittedInterceptAtZero", "fittedCenteredIntercept", "fittedSlope", "coordinateOrigin", "fitCount", "residualSum", "centeredFirstMoment", "reconciliationMaxError", "fitStatus"),
	"energy_metrics.csv.gz": ("seriesId", "componentId", "preTaperResidualEnergy", "postTaperWeightedEnergy", "dcEnergy", "oscillatoryEnergy", "parsevalResidual", "crossTermEnergy", "crossTermStatus", "endpointDisturbanceRetention"),
	"peak_metrics.csv.gz": ("seriesId", "peakIndex", "peakFrequency", "peakAmplitude", "matchedComponentId", "unmatched", "peakCount", "resolutionStatus"),
	"fixture_provenance.csv.gz": ("seriesId", "fixtureId", "sourceFile", "sourceSha256", "sourceIdentity", "datasetFingerprint", "fixtureManifestIdentity", "fixtureManifestSha256", "sourceManifestSha256", "acceptedExperimentIdentity", "acceptedExperimentManifestSha256", "coordinate", "physicalSourceRow", "sessionDate", "dataAvailableAtUtc", "providerRevisionId", "warmupOrdinals", "warmupValues", "availabilityBoundaryUtc"),
	"numeric_validation.csv.gz": ("checkId", "seriesId", "checkName", "observedValue", "tolerance", "passed", "detail"),
}
NUMERIC_FIELDS = {
	"control_inventory.csv.gz": {"observationCount","startCoordinate","componentCount","componentEvaluationCount"},
	"series_samples.csv.gz": {"localIndex","coordinate","original","smoothed","removedComponent","residual","windowWeight","weightedValue","sourceRow"},
	"spectra.csv.gz": {"binIndex","frequency","tensorFrequency","frequencyResolution","tensorReal","tensorImaginary","directReal","directImaginary","coefficientError","oneSidedAmplitude","coherentGain","coherentGainCorrectedAmplitude","spectralEnergy"},
	"component_metrics.csv.gz": {"physicalFrequency","directFrequencyReal","directFrequencyImaginary","directFrequencyAmplitude","detectedBinFrequency","frequencyEstimationError","peakAmplitude","amplitudeError","coherentGainCorrectedAmplitude","amplitudeRetention","detectedPeakSeparation","wrappedPhaseError","neighborhoodEnergy","complexContaminationRatio","dcAmplitude","dcEnergy","nonDcEnergy","apparentLowFrequencyPeakFrequency","apparentLowFrequencyPeakAmplitude","remainingLevelContamination","unmatchedPeakCount"},
	"fit_metrics.csv.gz": {"removedMean","fittedInterceptAtZero","fittedCenteredIntercept","fittedSlope","coordinateOrigin","fitCount","residualSum","centeredFirstMoment","reconciliationMaxError"},
	"energy_metrics.csv.gz": {"preTaperResidualEnergy","postTaperWeightedEnergy","dcEnergy","oscillatoryEnergy","parsevalResidual","crossTermEnergy","endpointDisturbanceRetention"},
	"peak_metrics.csv.gz": {"peakIndex","peakFrequency","peakAmplitude","peakCount"},
	"fixture_provenance.csv.gz": {"coordinate","physicalSourceRow"},
	"numeric_validation.csv.gz": {"observedValue","tolerance"},
}
NULLABLE_FIELDS = {
	"control_inventory.csv.gz": {"fixtureId"},
	"series_samples.csv.gz": {"coordinate","sourceRow","availableAtUtc"},
	"spectra.csv.gz": set(),
	"component_metrics.csv.gz": {"physicalFrequency","directFrequencyReal","directFrequencyImaginary","directFrequencyAmplitude","detectedBinFrequency","frequencyEstimationError","peakAmplitude","amplitudeError","coherentGainCorrectedAmplitude","amplitudeRetention","detectedPeakSeparation","wrappedPhaseError","neighborhoodEnergy","complexContaminationRatio","dcAmplitude","dcEnergy","nonDcEnergy","apparentLowFrequencyPeakFrequency","apparentLowFrequencyPeakAmplitude","remainingLevelContamination","detected","unavailableReason"},
	"fit_metrics.csv.gz": {"removedMean","fittedInterceptAtZero","fittedCenteredIntercept","fittedSlope"},
	"energy_metrics.csv.gz": {"crossTermEnergy","endpointDisturbanceRetention"},
	"peak_metrics.csv.gz": {"matchedComponentId"},
	"fixture_provenance.csv.gz": {"warmupOrdinals","warmupValues"},
	"numeric_validation.csv.gz": set(),
}
CHART_SOURCES = {
	"component_decomposition.svg": ("control_inventory.csv.gz", "series_samples.csv.gz"),
	"level_window_dc_spreading.svg": ("spectra.csv.gz", "component_metrics.csv.gz"),
	"trend_detrending.svg": ("fit_metrics.csv.gz", "spectra.csv.gz"),
	"smoothing_mixed_components.svg": ("series_samples.csv.gz", "component_metrics.csv.gz"),
	"complex_component_attribution.svg": ("spectra.csv.gz", "component_metrics.csv.gz"),
	"irregular_peak_distinguishability.svg": ("peak_metrics.csv.gz", "spectra.csv.gz"),
	"disturbance_endpoint_sensitivity.svg": ("series_samples.csv.gz", "component_metrics.csv.gz"),
	"accepted_mixed_fixtures.svg": ("fixture_provenance.csv.gz", "series_samples.csv.gz"),
}


def sha256(data: bytes) -> str:
	return hashlib.sha256(data).hexdigest()


def file_record(path: Path) -> dict:
	raw = path.read_bytes()
	return {"sha256": sha256(raw), "bytes": len(raw)}


def canonical_json(value: object) -> bytes:
	return json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(",", ":"), allow_nan=False).encode("utf-8")


def finite_tree(value: object, path: str = "manifest") -> None:
	if isinstance(value, dict):
		for key, child in value.items():
			finite_tree(child, f"{path}/{key}")
	elif isinstance(value, list):
		for index, child in enumerate(value):
			finite_tree(child, f"{path}/{index}")
	elif isinstance(value, (int, float)) and not isinstance(value, bool) and not math.isfinite(float(value)):
		raise ValueError(f"non-finite numeric value: {path}")


def fmt(value: object) -> str:
	if value is None:
		return NULL
	if isinstance(value, bool):
		return "true" if value else "false"
	if isinstance(value, int):
		return str(value)
	if isinstance(value, float):
		if not math.isfinite(value):
			raise ValueError("non-finite evidence value")
		return format(value, ".17g")
	return str(value)


def write_table(path: Path, header: tuple[str, ...], rows: list[dict]) -> dict:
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


def read_table(path: Path) -> tuple[list[dict], list[str]]:
	raw = path.read_bytes()
	decoded = gzip.decompress(raw)
	text = decoded.decode("utf-8")
	if text.startswith("\ufeff") or "\r" in text or not text.endswith("\n"):
		raise ValueError(f"noncanonical decoded table: {path.name}")
	reader = csv.DictReader(io.StringIO(text, newline=""))
	return list(reader), reader.fieldnames or []


def verify_frozen_protocol() -> dict:
	path = ROOT / Path(*EXPECTATIONS_PATH.split("/"))
	committed = subprocess.run(["git", "show", f"{EXPECTATIONS_REVISION}:{EXPECTATIONS_PATH}"], cwd=ROOT, capture_output=True, check=True).stdout
	blob = subprocess.run(["git", "rev-parse", f"{EXPECTATIONS_REVISION}:{EXPECTATIONS_PATH}"], cwd=ROOT, capture_output=True, text=True, check=True).stdout.strip()
	working = path.read_bytes().replace(b"\r\n", b"\n")
	subprocess.run(["git", "merge-base", "--is-ancestor", START_REVISION, EXPECTATIONS_REVISION], cwd=ROOT, capture_output=True, check=True)
	if blob != EXPECTATIONS_BLOB or working != committed:
		raise ValueError("FD4 expectations differ from the frozen Git blob")
	return {"path": EXPECTATIONS_PATH, "revision": EXPECTATIONS_REVISION, "blob": blob,
			"sha256": sha256(committed), "bytes": len(committed)}


def git_file(revision: str, relative: str) -> bytes:
	return subprocess.run(["git", "show", f"{revision}:{relative}"], cwd=ROOT, capture_output=True, check=True).stdout


def verify_prerequisites() -> dict:
	fd3_script = ROOT / "Aetherion" / "research" / "fd3" / "analysis.py"
	for command in (
		[sys.executable, str(fd3_script), "verify-corrected", "--accepted-complete", "--report-copy", str(ROOT / "Aetherion/docs/evidence/FD3/FD3_SCIENTIFIC_REPORT_R2.md")],
		[sys.executable, str(fd3_script), "verify-supplement", "--accepted-complete", "--report-copy", str(ROOT / "Aetherion/docs/evidence/FD3/SUPPLEMENTAL_FIXED_FREQUENCY_RESOLUTION_R1.md")],
	):
		result = subprocess.run(command, cwd=ROOT, capture_output=True, text=True, check=True)
		verified = json.loads(result.stdout)
		if verified.get("acceptedComplete") is not True or verified.get("packageIntegrity") != "passed" or verified.get("reportAssociated") is not True:
			raise ValueError("FD3 prerequisite did not pass accepted-complete report-associated verification")
	corrected = json.loads((ROOT / "Aetherion/research/fd3/results-r2-corrected/analysis_manifest.v2.json").read_text(encoding="utf-8"))
	supplement = json.loads((ROOT / "Aetherion/research/fd3/supplemental-fixed-r1/analysis_manifest.v1.json").read_text(encoding="utf-8"))
	if corrected.get("analysisIdentity") != FD3_CORRECTED_ID or file_record(ROOT / "Aetherion/research/fd3/results-r2-corrected/analysis_manifest.v2.json")["sha256"] != FD3_CORRECTED_SHA:
		raise ValueError("FD3 corrected accepted identity or manifest digest mismatch")
	if supplement.get("analysisIdentity") != FD3_SUPPLEMENT_ID or file_record(ROOT / "Aetherion/research/fd3/supplemental-fixed-r1/analysis_manifest.v1.json")["sha256"] != FD3_SUPPLEMENT_SHA:
		raise ValueError("FD3 supplemental accepted identity or manifest digest mismatch")
	report_pins = {
		"FD1": ("Aetherion/docs/evidence/FD1/FD1_SCIENTIFIC_REPORT_R1.md", "3c79e123229518fe864d83dfc7db3f4bf330cfbb59e1596cdef3fc13a3644aca", 8172),
		"FD2": ("Aetherion/docs/evidence/FD2/FD2_SCIENTIFIC_REPORT_R1_CORRECTED.md", "8663f1417f75b7cf8f584eb6c9ac78b32e15ed42f22f5d5aa000a1aa185eb7a4", 13065),
		"CP2.4": ("Aetherion/docs/evidence/A2_1_2_2A_3_3_CP2_4/A2_1_2_2A_3_3_CP2_4_CROSS_FAMILY_SYNTHESIS_R1.md", CP24_REPORT_SHA, CP24_REPORT_BYTES),
	}
	for label, (relative, digest, length) in report_pins.items():
		record = file_record(ROOT / Path(*relative.split("/")))
		if (record["sha256"], record["bytes"]) != (digest, length):
			raise ValueError(f"accepted {label} exact report association mismatch")
	accepted_manifests = {
		"FD1": ("Aetherion/research/fd1/results-r1/analysis_manifest.v1.json", FD1_ID, FD1_SHA),
		"FD2": ("Aetherion/research/fd2/results-r1-corrected/analysis_manifest.v1.json", FD2_ID, FD2_SHA),
	}
	for label, (relative, identity, digest) in accepted_manifests.items():
		manifest_path = ROOT / Path(*relative.split("/"))
		manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
		if manifest.get("analysisIdentity") != identity or file_record(manifest_path)["sha256"] != digest:
			raise ValueError(f"accepted {label} package identity or manifest digest mismatch")
	manifest_path = ROOT / "Aetherion/docs/evidence/A2_1_2_2A_3_1_source_fixtures/long_history_source_manifest.v1.json"
	frozen_path = ROOT / "Aetherion/docs/evidence/A2_1_2_2A_3_1_source_fixtures/long_history_frozen_fixture_manifest.v1.json"
	if file_record(manifest_path)["sha256"] != SOURCE_MANIFEST_SHA or file_record(frozen_path)["sha256"] != FROZEN_MANIFEST_SHA:
		raise ValueError("accepted fixture source manifest digest mismatch")
	cp24_manifest_path = ROOT / "Aetherion/research/cp2_4/results-r1/analysis_manifest.v1.json"
	if not cp24_manifest_path.exists():
		cp24_manifest_path = CP24_PACKAGE / "analysis_manifest.v1.json"
	if not cp24_manifest_path.exists():
		raise FileNotFoundError("accepted CP2.4 package manifest is unavailable")
	cp24_manifest = json.loads(cp24_manifest_path.read_text(encoding="utf-8"))
	if cp24_manifest.get("analysisIdentity") != CP24_ID or file_record(cp24_manifest_path)["sha256"] != CP24_SHA:
		raise ValueError("accepted CP2.4 identity or manifest digest mismatch")
	return {"FD1": {"identity": FD1_ID, "manifestSha256": FD1_SHA, "reportAssociated": True, "mode": "accepted-pins-verified-no-rerun"},
			"FD2": {"identity": FD2_ID, "manifestSha256": FD2_SHA, "reportAssociated": True, "mode": "accepted-pins-verified-no-rerun"},
			"FD3Corrected": {"identity": FD3_CORRECTED_ID, "manifestSha256": FD3_CORRECTED_SHA, "reportAssociated": True, "mode": "accepted-complete"},
			"FD3Supplement": {"identity": FD3_SUPPLEMENT_ID, "manifestSha256": FD3_SUPPLEMENT_SHA, "reportAssociated": True, "mode": "accepted-complete"},
			"CP2.4": {"identity": CP24_ID, "manifestSha256": CP24_SHA, "reportAssociated": True, "mode": "accepted-pins-verified-no-rerun"}}


def irregular(n: int) -> float:
	return 0.22 * math.sin(2 * math.pi * n * math.sqrt(2) / 17 + 0.23) + 0.13 * math.cos(2 * math.pi * n * math.sqrt(3) / 11 - 0.41) + 0.09 * (((5 * n) % 13 - 6) / 6)


def component_values(control: dict, n: int) -> dict[str, tuple[str, float]]:
	values = {"level": 0.0, "trend": 0.0, "irregular": 0.0, "disturbance": 0.0}
	if "level" in control:
		values["level"] = float(control["level"])
	if "slope" in control:
		values["trend"] = float(control["slope"]) * n
	if control.get("irregular"):
		values["irregular"] = irregular(n)
	if "disturbance" in control and n == control["disturbance"][1]:
		values["disturbance"] = float(control["disturbance"][0])
	tones = control.get("tones", [])
	values["periodic"] = 0.0 if not tones else sum(a * math.cos(2 * math.pi * f * n + p) for a, f, p in tones)
	parts = {"level": ("level", values["level"]), "trend": ("trend", values["trend"]),
			 "irregular": ("irregular", values["irregular"]), "disturbance": ("disturbance", values["disturbance"])}
	if tones:
		for index, (amplitude, frequency, phase) in enumerate(tones, 1):
			parts[f"periodic_{index}"] = ("periodic", amplitude * math.cos(2 * math.pi * frequency * n + phase))
	else:
		parts["periodic"] = ("periodic", 0.0)
	return parts


def controls() -> list[dict]:
	return [
		{"id":"A01","n":64,"level":4.0,"tones":[(1.2,1/8,0.20),(0.7,5.25/64,-0.35)]},
		{"id":"A02","n":64,"slope":0.020,"tones":[(1.2,1/8,0.20),(0.7,5.25/64,-0.35)]},
		{"id":"A03","n":128,"irregular":True,"tones":[(1.0,1/16,0.10),(0.6,5.25/128,-0.40)]},
		{"id":"A04a","n":64,"disturbance":(2.0,0),"tones":[(1.0,3.25/64,0.25),(0.5,1/4,-0.30)]},
		{"id":"A04b","n":64,"disturbance":(-2.0,32),"tones":[(1.0,3.25/64,0.25),(0.5,1/4,-0.30)]},
		{"id":"A04c","n":64,"disturbance":(2.0,63),"tones":[(1.0,3.25/64,0.25),(0.5,1/4,-0.30)]},
		{"id":"A05","n":128,"level":4.0,"slope":-0.012,"irregular":True,"tones":[(0.9,1/16,0.15)]},
		{"id":"A06","n":128,"level":4.0,"slope":0.012,"irregular":True,"disturbance":(2.0,127),"tones":[(0.9,1/16,0.15)]},
		{"id":"A07","n":128,"irregular":True,"tones":[]},
		{"id":"A08","n":64,"level":4.0,"slope":-0.020,"tones":[]},
		{"id":"A09","n":64,"slope":0.020,"tones":[(1.0,1/96,0.30)]},
		{"id":"A09b","n":128,"slope":0.020,"tones":[(1.0,1/96,0.30)]},
		{"id":"A10","n":64,"level":4.0,"tones":[]},
	]


def config_catalog() -> list[dict]:
	result = []
	for control in controls():
		full = control["id"] in {"A01", "A02", "A03", "A06"}
		if full:
			setups = [(method, treatment, window) for method in METHODS for treatment in TREATMENTS for window in WINDOWS]
		elif control["id"] == "A10":
			setups = [("identity", treatment, window) for treatment, window in (("raw","rectangular"),("raw","periodic_hann"),("raw","periodic_hamming"),("mean_centered","rectangular"),("mean_centered","periodic_hann"),("mean_centered","periodic_hamming"),("ols_linear_detrended","rectangular"),("ols_linear_detrended","periodic_hann"))]
		else:
			setups = [("identity", "raw", "rectangular")]
		for method, treatment, window in setups:
			sid = f"{control['id']}-{method}-{treatment}-{window}"
			result.append({"seriesId":sid,"control":control,"controlId":control["id"],"n":control["n"],"method":method,"treatment":treatment,"window":window,"start":0,"fixtureId":None})
	if len(result) != 160 or len({x["seriesId"] for x in result}) != 160:
		raise ValueError("FD4 analytical configuration inventory differs from frozen 160")
	for fixture_id in SOURCE_PINS:
		for method in ("identity", "trailing_ma5"):
			result.append({"seriesId":f"{fixture_id}-N32-s400-{method}","control":None,"controlId":fixture_id,"n":32,"method":method,"treatment":"raw","window":"rectangular","start":400,"fixtureId":fixture_id})
	if len(result) != 168 or len({x["seriesId"] for x in result}) != 168:
		raise ValueError("FD4 total primary inventory differs from frozen 168")
	return result


def centered_fit(values: list[float], treatment: str) -> tuple[list[float], list[float], dict]:
	n = len(values)
	origin = (n - 1) / 2
	mean = math.fsum(values) / n
	if treatment == "raw":
		return [0.0] * n, list(values), {"mean":None,"a0":None,"centeredIntercept":None,"slope":None,"origin":origin}
	if treatment == "mean_centered":
		return [mean] * n, [value - mean for value in values], {"mean":mean,"a0":mean,"centeredIntercept":mean,"slope":0.0,"origin":origin}
	centered_x = [i - origin for i in range(n)]
	slope = math.fsum(x * (y - mean) for x, y in zip(centered_x, values)) / math.fsum(x * x for x in centered_x)
	centered_intercept = mean
	a0 = centered_intercept - slope * origin
	removed = [centered_intercept + slope * x for x in centered_x]
	return removed, [y - r for y, r in zip(values, removed)], {"mean":mean,"a0":a0,"centeredIntercept":centered_intercept,"slope":slope,"origin":origin}


def window_weight(name: str, i: int, n: int) -> float:
	if name == "rectangular":
		return 1.0
	if name == "periodic_hann":
		return 0.5 - 0.5 * math.cos(2 * math.pi * i / n)
	if name == "periodic_hamming":
		return 0.54 - 0.46 * math.cos(2 * math.pi * i / n)
	raise ValueError(f"unknown window {name}")


def direct_dft(samples: list[float]) -> list[complex]:
	n = len(samples)
	return [sum((x * complex(math.cos(-2 * math.pi * k * i / n), math.sin(-2 * math.pi * k * i / n)) for i, x in enumerate(samples)), 0j) for k in range(n // 2 + 1)]


def direct_frequency(samples: list[float], frequency: float) -> complex:
	return sum((value * complex(math.cos(-2 * math.pi * frequency * i), math.sin(-2 * math.pi * frequency * i)) for i, value in enumerate(samples)), 0j)


def wrapped_phase(value: float) -> float:
	return (value + math.pi) % (2 * math.pi) - math.pi


def local_peaks(amplitudes: list[float]) -> list[int]:
	return [i for i in range(1, len(amplitudes) - 1) if amplitudes[i] > amplitudes[i - 1] and amplitudes[i] >= amplitudes[i + 1]]


def load_cp24_scope() -> dict[str, dict]:
	path = CP24_PACKAGE / "scope_inventory.csv.gz"
	if not path.exists():
		path = ROOT / "Aetherion/research/cp2_4/results-r1/scope_inventory.csv.gz"
	rows, _ = read_table(path)
	result = {}
	for fixture in SOURCE_PINS:
		matches = [r for r in rows if r.get("fixtureId") == fixture and r.get("variantId", "").lower() == "baseline"]
		if len(matches) != 1:
			raise ValueError(f"CP2.4 baseline fixture association is not unique: {fixture}")
		row = matches[0]
		result[fixture] = row
	return result


def load_fixture_rows(scope: dict[str, dict]) -> dict[str, list[dict]]:
	result = {}
	for fixture, (filename, source_sha, source_id, manifest_id, manifest_sha) in SOURCE_PINS.items():
		path = FIXTURE_DIR / filename
		digest = file_record(path)["sha256"]
		if digest != source_sha or digest != scope[fixture].get("sourceChecksumSha256"):
			raise ValueError(f"accepted CP2.4 source checksum association mismatch: {fixture}")
		source_manifest_entry = scope[fixture]
		if (source_manifest_entry.get("manifestIdentity"), source_manifest_entry.get("manifestSha256"),
				source_manifest_entry.get("datasetFingerprint")) != (manifest_id, manifest_sha, source_id):
			raise ValueError(f"accepted CP2.4 source/manifest association mismatch: {fixture}")
		with path.open("r", encoding="utf-8", newline="") as stream:
			rows = list(csv.DictReader(stream))
		if len(rows) != 512:
			raise ValueError(f"fixture eligible-row inventory mismatch: {fixture}")
		parsed = []
		for physical, row in enumerate(rows, start=2):
			ordinal_text = row["ProviderRevisionId"].rsplit(":", 1)[-1]
			ordinal = int(ordinal_text)
			if ordinal != physical - 2:
				raise ValueError(f"fixture source coordinate/row mismatch: {fixture}/{physical}")
			parsed.append({"ordinal":ordinal,"physicalRow":physical,"date":row["Date"],"available":row["DataAvailableAtUtc"],"providerRevisionId":row["ProviderRevisionId"],"close":float(row["Close"])})
		if not source_id.startswith("aetherion.a1.historical-import.v1:"):
			raise ValueError(f"invalid accepted fixture source identity: {fixture}")
		result[fixture] = parsed
	return result


def prepare() -> tuple[list[dict], list[dict], list[dict], dict]:
	inventory = config_catalog()
	cp_scope = load_cp24_scope()
	fixture_data = load_fixture_rows(cp_scope)
	sample_rows, control_rows, provenance_rows = [], [], []
	jobs = []
	analytic_component_evals = 0
	for config in inventory:
		n, width = config["n"], METHODS[config["method"]]
		if config["fixtureId"]:
			source = fixture_data[config["fixtureId"]]
			control_parts = {"combined": ("combined", [source[config["start"] + i]["close"] for i in range(n)])}
			components = {"combined": ("combined", [source[config["start"] + i]["close"] for i in range(n)])}
			if config["method"] == "trailing_ma5":
				values_by_ord = [source[config["start"] + i]["close"] for i in range(-4, n)]
				smooth = [math.fsum(values_by_ord[i:i + 5]) / 5 for i in range(n)]
			else:
				smooth = list(control_parts["combined"][1])
			source_warmups = source[config["start"] - 4:config["start"]] if width == 5 else []
			control_rows.append({"seriesId":config["seriesId"],"controlId":config["controlId"],"observationCount":n,"startCoordinate":config["start"],"method":config["method"],"treatment":"raw","window":"rectangular","fixtureId":config["fixtureId"],"componentCount":1,"componentEvaluationCount":1})
			removed, residual, fit = centered_fit(smooth, "raw")
			weights = [window_weight("rectangular", i, n) for i in range(n)]
			fft_input = [x * w for x, w in zip(residual, weights)]
			evals = {"combined": {"kind":"combined","original":control_parts["combined"][1],"smoothed":smooth,"removed":removed,"residual":residual,"weights":weights,"weighted":fft_input,"fit":fit}}
			jobs.append((config, evals, fft_input))
			for i in range(n):
				point = source[config["start"] + i]
				sample_rows.append({"seriesId":config["seriesId"],"componentId":"combined","componentKind":"combined","localIndex":i,"coordinate":point["ordinal"],"original":point["close"],"smoothed":smooth[i],"removedComponent":removed[i],"residual":residual[i],"windowWeight":weights[i],"weightedValue":fft_input[i],"sourceRow":point["physicalRow"],"availableAtUtc":point["available"]})
				pin = SOURCE_PINS[config["fixtureId"]]
				assoc = cp_scope[config["fixtureId"]]
				provenance_rows.append({"seriesId":config["seriesId"],"fixtureId":config["fixtureId"],"sourceFile":pin[0],"sourceSha256":pin[1],"sourceIdentity":pin[2],"datasetFingerprint":assoc.get("datasetFingerprint"),"fixtureManifestIdentity":pin[3],"fixtureManifestSha256":pin[4],"sourceManifestSha256":SOURCE_MANIFEST_SHA,"acceptedExperimentIdentity":assoc.get("manifestIdentity"),"acceptedExperimentManifestSha256":assoc.get("manifestSha256"),"coordinate":point["ordinal"],"physicalSourceRow":point["physicalRow"],"sessionDate":point["date"],"dataAvailableAtUtc":point["available"],"providerRevisionId":point["providerRevisionId"],"warmupOrdinals":None if not source_warmups else ";".join(str(x["ordinal"]) for x in source_warmups),"warmupValues":None if not source_warmups else ";".join(fmt(x["close"]) for x in source_warmups),"availabilityBoundaryUtc":point["available"]})
			continue
		control = config["control"]
		part_map = component_values(control, 0)
		component_ids = list(part_map)
		original_by_id = {key:[component_values(control, i)[key][1] for i in range(-width + 1, n)] for key in component_ids}
		raw_by_id = {key:vals[width - 1:] if width > 1 else vals[:] for key, vals in original_by_id.items()}
		smooth_by_id = {key:[math.fsum(original_by_id[key][i:i + width]) / width for i in range(n)] for key in component_ids}
		combined_original = [math.fsum(component_values(control, i)[key][1] for key in component_ids) for i in range(n)]
		combined_warm = [math.fsum(component_values(control, i)[key][1] for key in component_ids) for i in range(-width + 1, 0)]
		combined_full = combined_warm + combined_original
		smooth_combined = [math.fsum(combined_full[i:i + width]) / width for i in range(n)]
		parts = {key:(part_map[key][0],smooth_by_id[key]) for key in component_ids}
		parts["combined"] = ("combined",smooth_combined)
		control_rows.append({"seriesId":config["seriesId"],"controlId":control["id"],"observationCount":n,"startCoordinate":0,"method":config["method"],"treatment":config["treatment"],"window":config["window"],"fixtureId":None,"componentCount":len(parts),"componentEvaluationCount":len(parts)})
		evals = {}
		weights = [window_weight(config["window"], i, n) for i in range(n)]
		for component_id, (kind, smooth) in parts.items():
			removed, residual, fit = centered_fit(smooth, config["treatment"])
			weighted = [x * w for x, w in zip(residual, weights)]
			evals[component_id] = {"kind":kind,"original":combined_original if component_id == "combined" else raw_by_id[component_id],"smoothed":smooth,"removed":removed,"residual":residual,"weights":weights,"weighted":weighted,"fit":fit}
			for i in range(n):
				sample_rows.append({"seriesId":config["seriesId"],"componentId":component_id,"componentKind":kind,"localIndex":i,"coordinate":i,"original":evals[component_id]["original"][i],"smoothed":smooth[i],"removedComponent":removed[i],"residual":residual[i],"windowWeight":weights[i],"weightedValue":weighted[i],"sourceRow":None,"availableAtUtc":None})
		analytic_component_evals += len(evals)
		jobs.append((config,evals,None))
	if len(control_rows) != 168 or len(provenance_rows) != 4 * 32 * 2:
		raise ValueError("FD4 exact control or fixture provenance inventory mismatch")
	return jobs, sample_rows, control_rows, {"fixtureRows":provenance_rows,"analyticComponentEvaluations":analytic_component_evals,"fixtureEvaluationCount":8,"primaryConfigurationCount":len(control_rows)}


def invoke_tensor(jobs: list[dict]) -> dict:
	payload = {"series":[{"seriesId":sid,"samples":samples} for sid,samples in jobs]}
	with tempfile.TemporaryDirectory(prefix="aetherion-fd4-") as temporary:
		source = Path(temporary) / "input.json"
		source.write_bytes(canonical_json(payload))
		command = ["dotnet","run","--project",str(WORK / "runner" / "Aetherion.FD4.Runner.csproj"),"--configuration","Release","--verbosity","quiet","--","--input",str(source)]
		completed = subprocess.run(command,cwd=ROOT,capture_output=True,text=True,check=True)
		start = completed.stdout.find('{"implementation"')
		if start < 0:
			raise RuntimeError(f"FD4 TensorSpace runner returned no JSON: {completed.stdout}\n{completed.stderr}")
		return json.loads(completed.stdout[start:].splitlines()[0])


def calc(jobs: list[tuple], runner: dict, sample_rows: list[dict]) -> tuple[dict, list, list, list, list, list]:
	out = {"spectra":[],"components":[],"fits":[],"energies":[],"peaks":[],"validation":[]}
	tensor_by_id = {s["seriesId"]:s for s in runner["series"]}
	if len(tensor_by_id) != runner["evaluationCount"]:
		raise ValueError("TensorSpace evaluation count mismatch")
	for config, evals, _ in jobs:
		sid, n = config["seriesId"], config["n"]
		spectra_by_id, direct_by_id, amp_by_id = {}, {}, {}
		for cid, item in evals.items():
			inp = item["weighted"]
			result = tensor_by_id[f"{sid}::{cid}"]
			direct = direct_dft(inp)
			if result["fftLength"] != n or len(result["bins"]) != n // 2 + 1:
				raise ValueError(f"TensorSpace dimensions mismatch: {sid}/{cid}")
			tensor = [complex(b["dftReal"],b["dftImaginary"]) for b in result["bins"]]
			amps, energies = [], []
			tol = 64 * EPS * n * max(1.0, math.fsum(abs(x) for x in inp))
			coherent_gain = math.fsum(item["weights"]) / n
			for k, (t, d, b) in enumerate(zip(tensor,direct,result["bins"])):
				err = abs(t-d)
				freq_tol = 4 * EPS * max(1.0,k/n)
				freq_error=max(abs(b["frequencyCyclesPerSample"]-k/n),abs(result["frequencyResolution"]-1/n))
				out["validation"].append({"checkId":f"{sid}/{cid}/direct-dft/{k}","seriesId":sid,"checkName":"tensor-direct-dft-coefficient","observedValue":err,"tolerance":tol,"passed":err<=tol,"detail":"TensorSpace raw coefficient vs independent direct DFT"})
				out["validation"].append({"checkId":f"{sid}/{cid}/frequency/{k}","seriesId":sid,"checkName":"frequency-coordinate","observedValue":freq_error,"tolerance":freq_tol,"passed":freq_error<=freq_tol,"detail":"TensorSpace frequency and resolution match k/N and 1/N"})
				factor = 1 if k == 0 or (n % 2 == 0 and k == n//2) else 2
				amp = factor * abs(t) / n
				energy = factor * abs(t)**2 / n
				amps.append(amp); energies.append(energy)
				out["spectra"].append({"seriesId":sid,"componentId":cid,"binIndex":k,"frequency":k/n,"tensorFrequency":b["frequencyCyclesPerSample"],"frequencyResolution":result["frequencyResolution"],"tensorReal":t.real,"tensorImaginary":t.imag,"directReal":d.real,"directImaginary":d.imag,"coefficientError":err,"oneSidedAmplitude":amp,"coherentGain":coherent_gain,"coherentGainCorrectedAmplitude":amp/coherent_gain,"spectralEnergy":energy,"isDc":k==0,"isNyquist":n%2==0 and k==n//2})
			spectra_by_id[cid], direct_by_id[cid], amp_by_id[cid] = tensor, direct, amps
			item["spectralEnergy"] = math.fsum(energies)
			item["dcEnergy"] = energies[0]
			item["oscEnergy"] = math.fsum(energies[1:])
			time_energy = math.fsum(x*x for x in inp)
			parseval = item["spectralEnergy"] - time_energy
			etol = 64 * EPS * n * max(1.0,time_energy)
			out["validation"].append({"checkId":f"{sid}/{cid}/parseval","seriesId":sid,"checkName":"parseval","observedValue":abs(parseval),"tolerance":etol,"passed":abs(parseval)<=etol,"detail":"Actual N-point one-sided Parseval equals weighted-signal energy"})
			rec_err = max(abs(a-r-v) for a,r,v in zip(item["smoothed"],item["removed"],item["residual"]))
			rtol = 64 * EPS * n * max(1.0,math.fsum(abs(x) for x in item["smoothed"]))
			out["validation"].append({"checkId":f"{sid}/{cid}/reconciliation","seriesId":sid,"checkName":"removed-residual-reconciliation","observedValue":rec_err,"tolerance":rtol,"passed":rec_err<=rtol,"detail":"post-smoothing input = removed component + residual"})
			for sample_index, weight in enumerate(item["weights"]):
				werr=abs(weight-window_weight(config["window"],sample_index,n))
				out["validation"].append({"checkId":f"{sid}/{cid}/window/{sample_index}","seriesId":sid,"checkName":"window-weight","observedValue":werr,"tolerance":2e-14,"passed":werr<=2e-14,"detail":"frozen periodic window coefficient"})
			if config["treatment"] == "mean_centered":
				mean_error=abs(math.fsum(item["residual"]))
				mean_tol=1e-12*max(1.0,max(map(abs,item["residual"])))
				out["validation"].append({"checkId":f"{sid}/{cid}/mean","seriesId":sid,"checkName":"mean-centered-residual-sum","observedValue":mean_error,"tolerance":mean_tol,"passed":mean_error<=mean_tol,"detail":"mean-centered residual sum"})
			if config["treatment"] == "ols_linear_detrended":
				centered = [i-(n-1)/2 for i in range(n)]
				first = abs(math.fsum(x*y for x,y in zip(centered,item["residual"])))
				sm = abs(math.fsum(item["residual"]))
				mtol = 1e-12*max(1.0,max(map(abs,item["residual"])))
				out["validation"].append({"checkId":f"{sid}/{cid}/ols-moment","seriesId":sid,"checkName":"ols-residual-moments","observedValue":max(first,sm),"tolerance":mtol,"passed":max(first,sm)<=mtol,"detail":"OLS residual sum and centered first moment"})
			fit = item["fit"]
			out["fits"].append({"seriesId":sid,"componentId":cid,"treatment":config["treatment"],"removedMean":fit["mean"],"fittedInterceptAtZero":fit["a0"],"fittedCenteredIntercept":fit["centeredIntercept"],"fittedSlope":fit["slope"],"coordinateOrigin":fit["origin"],"fitCount":n,"residualSum":math.fsum(item["residual"]),"centeredFirstMoment":math.fsum((i-fit["origin"])*v for i,v in enumerate(item["residual"])),"reconciliationMaxError":rec_err,"fitStatus":"not_fitted" if config["treatment"]=="raw" else "fitted"})
			endpoint=None
			if cid=="disturbance" and config["control"] is not None and config["control"].get("disturbance"):
				q,p=config["control"]["disturbance"]
				endpoint=item["weighted"][p]/q if q else None
			out["energies"].append({"seriesId":sid,"componentId":cid,"preTaperResidualEnergy":math.fsum(x*x for x in item["residual"]),"postTaperWeightedEnergy":time_energy,"dcEnergy":item["dcEnergy"],"oscillatoryEnergy":item["oscEnergy"],"parsevalResidual":parseval,"crossTermEnergy":None,"crossTermStatus":"not_applicable_until_combined" if cid!="combined" else "reconciled","endpointDisturbanceRetention":endpoint})
			if cid=="level" and config["control"] is not None and config["control"].get("level") is not None and config["treatment"]=="raw":
				base_dft=direct_dft(item["weights"])
				level=float(config["control"]["level"])
				for k,(measured,base) in enumerate(zip(direct,base_dft)):
					identity_error=abs(measured-level*base)
					identity_tol=64*EPS*n*max(1.0,math.fsum(abs(x) for x in inp))
					out["validation"].append({"checkId":f"{sid}/constant-window-identity/{k}","seriesId":sid,"checkName":"constant-level-window-dft-identity","observedValue":identity_error,"tolerance":identity_tol,"passed":identity_error<=identity_tol,"detail":"DFT(L*w)=L*DFT(w)"})
		component_ids = [cid for cid in evals if cid != "combined"]
		if component_ids:
			total_coeff = spectra_by_id["combined"]
			for k in range(len(total_coeff)):
				summed = sum((spectra_by_id[cid][k] for cid in component_ids),0j)
				error = abs(total_coeff[k]-summed)
				tol = 64*EPS*n*max(1.0,math.fsum(abs(x) for x in evals["combined"]["weighted"]))
				out["validation"].append({"checkId":f"{sid}/additivity/{k}","seriesId":sid,"checkName":"complex-component-additivity","observedValue":error,"tolerance":tol,"passed":error<=tol,"detail":"combined complex coefficient equals sum of component coefficients"})
			sum_component_energy=math.fsum(evals[cid]["spectralEnergy"] for cid in component_ids)
			cross=evals["combined"]["spectralEnergy"]-sum_component_energy
			cross_identity=math.fsum((2*math.fsum(a*b for a,b in zip(evals[a_id]["weighted"],evals[b_id]["weighted"])) for i,a_id in enumerate(component_ids) for b_id in component_ids[i+1:]))
			etol=64*EPS*n*max(1.0,math.fsum(x*x for x in evals["combined"]["weighted"]))
			passed=abs(cross-cross_identity)<=etol
			out["validation"].append({"checkId":f"{sid}/energy-cross","seriesId":sid,"checkName":"energy-cross-term-reconciliation","observedValue":abs(cross-cross_identity),"tolerance":etol,"passed":passed,"detail":"combined energy minus component energy sum equals time-domain cross terms"})
			row=next(x for x in out["energies"] if x["seriesId"]==sid and x["componentId"]=="combined")
			row["crossTermEnergy"]=cross
			row["crossTermStatus"]="passed" if passed else "failed"
		tones=config["control"].get("tones",[]) if config["control"] else []
		combined_amps=amp_by_id["combined"]
		peaks=local_peaks(combined_amps)
		matched_bins=[]
		for tone_index,(amplitude,frequency,phase) in enumerate(tones,1):
			eligible=[k for k in range(1,len(combined_amps)) if abs(k/n-frequency)<=1/n]
			peak_bin=max(eligible,key=lambda k:combined_amps[k]) if eligible else None
			matched_bins.append(peak_bin)
		assigned_peaks=[]
		for _,frequency,_ in tones:
			eligible_peaks=[k for k in peaks if abs(k/n-frequency)<=1/n]
			assigned_peaks.append(max(eligible_peaks,key=lambda k:combined_amps[k]) if eligible_peaks else None)
		unmatched=[k for k in peaks if all(abs(k/n-tone[1])>1/n for tone in tones)]
		resolution="not_applicable"
		if len(tones)>=2:
			ordered=sorted(k for k in assigned_peaks if k is not None)
			if len(ordered)==len(tones) and len(set(ordered))==len(ordered):
				valley=min(combined_amps[ordered[0]:ordered[-1]+1])
				resolution="resolved" if valley<=0.7071067811865476*min(combined_amps[k] for k in ordered) else "unresolved"
			else:
				resolution="unresolved"
		separation=None
		if len(tones)>=2 and len(assigned_peaks)==len(tones) and all(k is not None for k in assigned_peaks) and len(set(assigned_peaks))==len(assigned_peaks):
			ordered_frequency=sorted(k/n for k in assigned_peaks)
			separation=min(b-a for a,b in zip(ordered_frequency,ordered_frequency[1:]))
		for index,(amplitude,frequency,phase) in enumerate(tones,1):
			cid=f"periodic_{index}" if f"periodic_{index}" in evals else "periodic"
			physical=direct_frequency(evals[cid]["weighted"],frequency)
			physical_reference=sum((value*complex(math.cos(-2*math.pi*frequency*i),math.sin(-2*math.pi*frequency*i)) for i,value in enumerate(evals[cid]["weighted"])),0j)
			physical_error=abs(physical-physical_reference)
			physical_tol=64*EPS*n*max(1.0,math.fsum(abs(x) for x in evals[cid]["weighted"]))
			out["validation"].append({"checkId":f"{sid}/{cid}/direct-frequency","seriesId":sid,"checkName":"direct-physical-frequency-coefficient","observedValue":physical_error,"tolerance":physical_tol,"passed":physical_error<=physical_tol,"detail":"independent direct coefficient at frozen physical frequency"})
			k=matched_bins[index-1]
			target=direct_by_id[cid][k] if k is not None else 0j
			combined=direct_by_id["combined"][k] if k is not None else 0j
			phase_threshold=1e-12*max(1.0,max(map(abs,evals["combined"]["weighted"])))
			phase_error=wrapped_phase(math.atan2(combined.imag,combined.real)-math.atan2(target.imag,target.real)) if k is not None and abs(combined)>phase_threshold and abs(target)>phase_threshold else None
			neighborhood=[b for b in range(1,len(combined_amps)) if abs(b/n-frequency)<=2/n]
			neighborhood_energy=math.fsum(evals["combined"]["spectralEnergy"] for _ in [])
			neighborhood_energy=math.fsum(next(x["spectralEnergy"] for x in out["spectra"] if x["seriesId"]==sid and x["componentId"]=="combined" and int(x["binIndex"])==b) for b in neighborhood)
			contamination=abs(combined-target)/abs(target) if k is not None and abs(target)>0 else None
			gain=math.fsum(evals["combined"]["weights"])/n
			measured=None if k is None else combined_amps[k]
			corrected=None if measured is None else measured/gain
			reasons=[]
			if k is None: reasons.append("no eligible positive-frequency bin")
			if phase_error is None: reasons.append("phase coefficient is below the frozen magnitude threshold")
			if contamination is None: reasons.append("target coefficient magnitude is zero")
			if len(tones)<2: reasons.append("peak separation is not applicable to a single target")
			elif separation is None: reasons.append("targets do not have distinct detected bins")
			out["components"].append({"seriesId":sid,"componentId":cid,"physicalFrequency":frequency,"directFrequencyReal":physical.real,"directFrequencyImaginary":physical.imag,"directFrequencyAmplitude":2*abs(physical)/n,"detectedBinFrequency":None if k is None else k/n,"frequencyEstimationError":None if k is None else k/n-frequency,"peakAmplitude":measured,"amplitudeError":None if corrected is None else corrected-amplitude,"coherentGainCorrectedAmplitude":corrected,"amplitudeRetention":None if k is None or amplitude==0 else corrected/amplitude,"detectedPeakSeparation":separation,"wrappedPhaseError":phase_error,"neighborhoodEnergy":neighborhood_energy,"complexContaminationRatio":contamination,"dcAmplitude":None,"dcEnergy":None,"nonDcEnergy":None,"apparentLowFrequencyPeakFrequency":None,"apparentLowFrequencyPeakAmplitude":None,"remainingLevelContamination":None,"detected":k is not None and combined_amps[k]>0,"unmatchedPeakCount":len(unmatched),"resolutionStatus":resolution,"unavailableReason":"; ".join(reasons) or None})
		for k in peaks:
			nearest=None
			if tones:
				index=min(range(len(tones)),key=lambda i:abs(k/n-tones[i][1]))
				if abs(k/n-tones[index][1])<=1/n:
					nearest=f"periodic_{index+1}"
			out["peaks"].append({"seriesId":sid,"peakIndex":k,"peakFrequency":k/n,"peakAmplitude":combined_amps[k],"matchedComponentId":nearest,"unmatched":nearest is None,"peakCount":len(peaks),"resolutionStatus":resolution})
		if not tones:
			out["components"].append({"seriesId":sid,"componentId":"no_periodic_target","physicalFrequency":None,"directFrequencyReal":None,"directFrequencyImaginary":None,"directFrequencyAmplitude":None,"detectedBinFrequency":None,"frequencyEstimationError":None,"peakAmplitude":None,"amplitudeError":None,"coherentGainCorrectedAmplitude":None,"amplitudeRetention":None,"detectedPeakSeparation":None,"wrappedPhaseError":None,"neighborhoodEnergy":None,"complexContaminationRatio":None,"dcAmplitude":None,"dcEnergy":None,"nonDcEnergy":None,"apparentLowFrequencyPeakFrequency":None,"apparentLowFrequencyPeakAmplitude":None,"remainingLevelContamination":None,"detected":None,"unmatchedPeakCount":len(unmatched),"resolutionStatus":"not_applicable","unavailableReason":"control has no designated periodic component; peak separation not applicable"})
		if "level" in evals:
			level_amps=amp_by_id["level"]
			low_end=max(2,min(len(level_amps),n//8+1))
			low_bin=max(range(1,low_end),key=lambda b:level_amps[b]) if low_end>1 else None
			out["components"].append({"seriesId":sid,"componentId":"level","physicalFrequency":0.0,"directFrequencyReal":direct_by_id["level"][0].real,"directFrequencyImaginary":direct_by_id["level"][0].imag,"directFrequencyAmplitude":level_amps[0],"detectedBinFrequency":None,"frequencyEstimationError":None,"peakAmplitude":None,"amplitudeError":None,"coherentGainCorrectedAmplitude":None,"amplitudeRetention":None,"detectedPeakSeparation":None,"wrappedPhaseError":None,"neighborhoodEnergy":None,"complexContaminationRatio":None,"dcAmplitude":level_amps[0],"dcEnergy":evals["level"]["dcEnergy"],"nonDcEnergy":evals["level"]["oscEnergy"],"apparentLowFrequencyPeakFrequency":None if low_bin is None else low_bin/n,"apparentLowFrequencyPeakAmplitude":None if low_bin is None else level_amps[low_bin],"remainingLevelContamination":evals["level"]["oscEnergy"],"detected":None,"unmatchedPeakCount":len(unmatched),"resolutionStatus":"not_applicable","unavailableReason":"periodic-target amplitude, phase, and separation are not applicable"})
	return out, out["spectra"], out["components"], out["fits"], out["energies"], out["peaks"]


def run_pipeline(output: Path, report_path: Path) -> dict:
	prerequisites = verify_prerequisites()
	frozen = verify_frozen_protocol()
	jobs, samples, controls_rows, metadata = prepare()
	runner_input = []
	evaluation_index = {}
	for config, evals, _ in jobs:
		for cid, item in evals.items():
			evaluation_index[f"{config['seriesId']}::{cid}"] = item["weighted"]
			runner_input.append((f"{config['seriesId']}::{cid}", item["weighted"]))
	if metadata["analyticComponentEvaluations"]!=1071 or len(runner_input)!=1079:
		raise ValueError("FD4 exact component-level TensorSpace evaluation inventory mismatch")
	runner = invoke_tensor(runner_input)
	runner["evaluationCount"] = len(runner_input)
	# The runner emits each result as a single named evaluation; calculation consumes the same frozen sequences.
	nested_jobs=[]
	for config, evals, _ in jobs:
		cloned={}
		for cid,item in evals.items():
			cloned[cid]=dict(item)
			cloned[cid]["spectralEnergy"]=0.0
		nested_jobs.append((config,cloned,None))
	measurements, spectra, component_rows, fit_rows, energy_rows, peak_rows = calc(nested_jobs, runner, samples)
	validations=measurements["validation"]
	if any(row["passed"] is not True for row in validations):
		raise ValueError(f"FD4 mandatory numerical checks failed: {sum(row['passed'] is not True for row in validations)}")
	for config, evals, _ in jobs:
		if config["control"] is not None:
			n=config["n"]
			for cid,item in evals.items():
				for i in range(n):
					if abs(item["smoothed"][i]-item["removed"][i]-item["residual"][i])>1e-11*max(1.0,abs(item["smoothed"][i])):
						raise ValueError(f"FD4 removed/residual sample reconciliation failed: {config['seriesId']}/{cid}/{i}")
	output.mkdir(parents=True,exist_ok=True)
	report_path.parent.mkdir(parents=True,exist_ok=True)
	table_rows={"control_inventory.csv.gz":controls_rows,"series_samples.csv.gz":samples,"spectra.csv.gz":spectra,"component_metrics.csv.gz":component_rows,"fit_metrics.csv.gz":fit_rows,"energy_metrics.csv.gz":energy_rows,"peak_metrics.csv.gz":peak_rows,"fixture_provenance.csv.gz":metadata["fixtureRows"],"numeric_validation.csv.gz":validations}
	tables=[write_table(output/name,TABLE_HEADERS[name],rows) for name,rows in table_rows.items()]
	chart_records=[]
	for chart,sources in CHART_SOURCES.items():
		content=render_chart(chart,table_rows)
		(output/chart).write_bytes(content)
		chart_records.append({"path":chart,"sha256":sha256(content),"bytes":len(content),"sources":list(sources)})
	implementation=implementation_provenance()
	stats={"primaryConfigurationCount":len(controls_rows),"analyticComponentEvaluationCount":metadata["analyticComponentEvaluations"],"fixtureEvaluationCount":metadata["fixtureEvaluationCount"],"tensorSpaceForwardEvaluationCount":len(runner_input),"validationCount":len(validations),"validationPassed":len(validations),"fixtureObservationCount":len(metadata["fixtureRows"])}
	report=make_report(stats,component_rows,validations,chart_records,frozen)
	report_bytes=report.encode("utf-8")
	report_path.write_bytes(report_bytes)
	package_report=output/report_path.name
	package_report.write_bytes(report_bytes)
	material={"schema":MANIFEST_SCHEMA,"analysisIdentitySchema":IDENTITY_SCHEMA,"candidateStatus":"candidate-awaiting-architectural-review","frozenExpectations":frozen,"implementationProvenance":implementation,"acceptedPrerequisites":prerequisites,"inventory":stats,"tables":tables,"charts":chart_records,"report":{"path":str(report_path.relative_to(ROOT)).replace("\\","/"),"sha256":sha256(report_bytes),"bytes":len(report_bytes),"packageCopy":package_report.name}}
	identity=f"{IDENTITY_SCHEMA}:{sha256(canonical_json(material))}"
	manifest={**material,"identityMaterial":material,"analysisIdentity":identity,"verificationMode":"independent FD4 package generation"}
	(output/"analysis_manifest.v1.json").write_text(json.dumps(manifest,ensure_ascii=False,sort_keys=True,indent=2,allow_nan=False)+"\n",encoding="utf-8",newline="\n")
	return verify_package(output,report_path)


def implementation_provenance(revision: str|None=None) -> dict:
	if revision is None:
		revision=subprocess.run(["git","rev-parse","HEAD"],cwd=ROOT,capture_output=True,text=True,check=True).stdout.strip()
	files=("Aetherion/research/fd4/analysis.py","Aetherion/research/fd4/analysis_tests.py","Aetherion/research/fd4/runner/Program.cs","Aetherion/research/fd4/runner/Aetherion.FD4.Runner.csproj","TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectralEstimator.cs","TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumResult.cs","TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumBin.cs")
	records={}
	for rel in files:
		committed=git_file(revision,rel)
		current=(ROOT/Path(*rel.split("/"))).read_bytes().replace(b"\r\n",b"\n")
		if current!=committed.replace(b"\r\n",b"\n"):
			raise ValueError(f"FD4 implementation differs from committed Git object: {rel}")
		records[rel]={"sha256":sha256(committed),"bytes":len(committed)}
	subprocess.run(["git","merge-base","--is-ancestor",EXPECTATIONS_REVISION,revision],cwd=ROOT,capture_output=True,check=True)
	return {"revision":revision,"files":records,"implementation":"TensorSpace.SignalProcessing.Spectral.SpectralEstimator","backend":"MathNet Fourier.Forward / FourierOptions.NoScaling","limitations":["nonnegative output bins only","direct DFT is research reference","no TensorSpace inverse transform"]}


def render_chart(name: str, tables: dict) -> bytes:
	title=name.replace(".svg","").replace("_"," ")
	colors=("#32688e","#e07a5f","#3d9970","#735da5","#d4a72c","#555555","#b56576")
	series=[]
	if name=="component_decomposition.svg":
		selected="A06-identity-raw-rectangular"
		for cid in ("level","trend","periodic_1","periodic_2","periodic","irregular","disturbance","combined"):
			rows=sorted((r for r in tables["series_samples.csv.gz"] if r["seriesId"]==selected and r["componentId"]==cid),key=lambda r:int(r["localIndex"]))
			if rows: series.append((cid,[(float(r["coordinate"]),float(r["original"])) for r in rows]))
		xlabel="Observation coordinate";ylabel="Known component value / combined value"
	elif name=="level_window_dc_spreading.svg":
		for sid,label in (("A10-identity-raw-rectangular","level only: raw, rectangular"),("A10-identity-raw-periodic_hann","level only: raw, Hann"),("A10-identity-raw-periodic_hamming","level only: raw, Hamming"),("A10-identity-mean_centered-rectangular","level only: mean-centered, rectangular"),("A10-identity-mean_centered-periodic_hann","level only: mean-centered, Hann"),("A10-identity-mean_centered-periodic_hamming","level only: mean-centered, Hamming"),("A10-identity-ols_linear_detrended-rectangular","level only: OLS, rectangular"),("A10-identity-ols_linear_detrended-periodic_hann","level only: OLS, Hann")):
			rows=sorted((r for r in tables["spectra.csv.gz"] if r["seriesId"]==sid and r["componentId"]=="combined" and r["binIndex"]!="0"),key=lambda r:int(r["binIndex"]))
			if rows: series.append((label,[(float(r["frequency"]),float(r["oneSidedAmplitude"])) for r in rows]))
		xlabel="Frequency (cycles/observation)";ylabel="Measured one-sided amplitude (DC excluded)"
	elif name=="trend_detrending.svg":
		for treatment in TREATMENTS:
			sid=f"A02-identity-{treatment}-rectangular"
			rows=sorted((r for r in tables["spectra.csv.gz"] if r["seriesId"]==sid and r["componentId"]=="combined" and r["binIndex"]!="0"),key=lambda r:int(r["binIndex"]))
			if rows: series.append((treatment,[(float(r["frequency"]),float(r["oneSidedAmplitude"])) for r in rows]))
		xlabel="Frequency (cycles/observation)";ylabel="Measured amplitude; level/trend/periodic mixture"
	elif name=="smoothing_mixed_components.svg":
		for method in METHODS:
			sid=f"A01-{method}-raw-rectangular"
			row=next((r for r in tables["component_metrics.csv.gz"] if r["seriesId"]==sid and r["componentId"]=="periodic_1"),None)
			if row and row["coherentGainCorrectedAmplitude"]!=NULL:
				series.append((method,[(METHODS[method],float(row["coherentGainCorrectedAmplitude"]))]))
		xlabel="Causal smoothing method width (observations)";ylabel="Coherent-gain-corrected detected amplitude"
	elif name=="complex_component_attribution.svg":
		bin_index=8
		for cid in ("level","trend","periodic_1","periodic_2","irregular","disturbance","combined"):
			row=next((r for r in tables["spectra.csv.gz"] if r["seriesId"]=="A01-identity-raw-rectangular" and r["componentId"]==cid and int(r["binIndex"])==bin_index),None)
			if row: series.append((cid,[(float(row["tensorReal"]),float(row["tensorImaginary"]))]))
		xlabel="Real coefficient at f=1/8";ylabel="Imaginary coefficient at f=1/8"
	elif name=="irregular_peak_distinguishability.svg":
		for sid,label in (("A03-identity-raw-rectangular","mixed periodic + irregular"),("A03-identity-mean_centered-rectangular","mean-centered"),("A03-identity-ols_linear_detrended-rectangular","OLS detrended")):
			rows=sorted((r for r in tables["spectra.csv.gz"] if r["seriesId"]==sid and r["componentId"]=="combined" and r["binIndex"]!="0"),key=lambda r:int(r["binIndex"]))
			if rows: series.append((label,[(float(r["frequency"]),float(r["oneSidedAmplitude"])) for r in rows]))
		xlabel="Frequency (cycles/observation)";ylabel="Measured mixed-signal amplitude"
	elif name=="disturbance_endpoint_sensitivity.svg":
		for cid in ("A04a","A04b","A04c"):
			sid=f"{cid}-identity-raw-rectangular"
			rows=sorted((r for r in tables["series_samples.csv.gz"] if r["seriesId"]==sid and r["componentId"]=="disturbance"),key=lambda r:int(r["localIndex"]))
			if rows: series.append((f"{cid}, {cid[-1]} disturbance",[(float(r["coordinate"]),float(r["weightedValue"])) for r in rows]))
		sid="A06-trailing_ma5-ols_linear_detrended-periodic_hann"
		rows=sorted((r for r in tables["series_samples.csv.gz"] if r["seriesId"]==sid and r["componentId"]=="disturbance"),key=lambda r:int(r["localIndex"]))
		if rows: series.append(("A06 latest disturbance: MA-5, OLS, Hann",[(float(r["coordinate"]),float(r["weightedValue"])) for r in rows]))
		xlabel="Observation coordinate";ylabel="Weighted isolated disturbance contribution"
	else:
		for fixture in SOURCE_PINS:
			sid=f"{fixture}-N32-s400-identity"
			rows=sorted((r for r in tables["series_samples.csv.gz"] if r["seriesId"]==sid and r["componentId"]=="combined"),key=lambda r:int(r["localIndex"]))
			if rows: series.append((f"{fixture} observed",[(float(r["coordinate"]),float(r["original"])) for r in rows]))
			sid=f"{fixture}-N32-s400-trailing_ma5"
			rows=sorted((r for r in tables["series_samples.csv.gz"] if r["seriesId"]==sid and r["componentId"]=="combined"),key=lambda r:int(r["localIndex"]))
			if rows: series.append((f"{fixture} MA-5 output",[(float(r["coordinate"]),float(r["smoothed"])) for r in rows]))
		xlabel="Eligible source observation coordinate";ylabel="Observed Close / trailing MA-5 output"
	if not series:
		raise ValueError(f"FD4 chart has no source values: {name}")
	width,height=1080,620;left,right,top,bottom=100,35,100,95
	allx=[x for _,points in series for x,_ in points];ally=[y for _,points in series for _,y in points]
	xmin,xmax=min(allx),max(allx);ymin,ymax=min(ally),max(ally)
	if xmin==xmax: xmin-=1;xmax+=1
	if ymin==ymax: ymin-=1;ymax+=1
	ypad=(ymax-ymin)*0.08;ymin-=ypad;ymax+=ypad
	def sx(x): return left+(x-xmin)/(xmax-xmin)*(width-left-right)
	def sy(y): return height-bottom-(y-ymin)/(ymax-ymin)*(height-top-bottom)
	def esc(text): return str(text).replace("&","&amp;").replace("<","&lt;").replace(">","&gt;")
	elements=[f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}">',f'<title>{esc(title)}</title>',f'<text x="{left}" y="38" font-size="23">{esc(title)}</text>','<text x="100" y="65" font-size="12">Descriptive outcomes; components and combined signals are overlaid, not stacked.</text>',f'<line x1="{left}" y1="{height-bottom}" x2="{width-right}" y2="{height-bottom}" stroke="#222"/>',f'<line x1="{left}" y1="{top}" x2="{left}" y2="{height-bottom}" stroke="#222"/>']
	for tick in range(5):
		x=xmin+(xmax-xmin)*tick/4;y=ymin+(ymax-ymin)*tick/4
		elements.append(f'<line x1="{sx(x):.2f}" y1="{top}" x2="{sx(x):.2f}" y2="{height-bottom}" stroke="#dddddd"/>')
		elements.append(f'<text x="{sx(x)-18:.2f}" y="{height-bottom+22}" font-size="11">{x:.4g}</text>')
		elements.append(f'<line x1="{left}" y1="{sy(y):.2f}" x2="{width-right}" y2="{sy(y):.2f}" stroke="#dddddd"/>')
		elements.append(f'<text x="{left-65}" y="{sy(y)+4:.2f}" font-size="11">{y:.4g}</text>')
	elements.append(f'<text x="{width/2-160}" y="{height-25}" font-size="14">{esc(xlabel)}</text>')
	elements.append(f'<text x="15" y="{height/2}" font-size="14" transform="rotate(-90 15 {height/2})">{esc(ylabel)}</text>')
	for index,(label,points) in enumerate(series):
		color=colors[index%len(colors)]
		if len(points)>1:
			coords=" ".join(f"{sx(x):.2f},{sy(y):.2f}" for x,y in points)
			elements.append(f'<polyline points="{coords}" fill="none" stroke="{color}" stroke-width="1.7"/>')
		else:
			for x,y in points: elements.append(f'<circle cx="{sx(x):.2f}" cy="{sy(y):.2f}" r="5" fill="{color}"/>')
		legend_y=84+index*17
		elements.extend([f'<line x1="{width-270}" y1="{legend_y}" x2="{width-250}" y2="{legend_y}" stroke="{color}" stroke-width="2"/>',f'<text x="{width-244}" y="{legend_y+4}" font-size="11">{esc(label)}</text>'])
	elements.append('</svg>')
	return ("\n".join(elements)+"\n").encode("utf-8")


def make_report(stats: dict, component_rows: list, validations: list, charts: list, frozen: dict) -> str:
	a01=[r for r in component_rows if r["seriesId"].startswith("A01-") and r["componentId"].startswith("periodic")]
	level_raw=[r for r in component_rows if r["seriesId"]=="A01-identity-raw-rectangular" and r["componentId"]=="periodic_1"]
	level_center=[r for r in component_rows if r["seriesId"]=="A01-identity-mean_centered-rectangular" and r["componentId"]=="periodic_1"]
	result=["# Aetherion FD4 — Mixed and Irregular Signal Analysis R1","",f"**Status:** Bounded candidate for architectural review; not FD4 acceptance.",f"**Frozen expectations:** `{frozen['revision']}` (blob `{frozen['blob']}`).",f"**Primary configurations:** {stats['primaryConfigurationCount']}; component-level TensorSpace evaluations: {stats['analyticComponentEvaluationCount']}; total TensorSpace forward evaluations: {stats['tensorSpaceForwardEvaluationCount']}.","**Scope:** Deterministic analytical controls and selected accepted L10–L13 baseline fixture observations; no forecasting or real-market inputs.","","## Inventory and numerical validation","",f"- {stats['primaryConfigurationCount']} primary configurations: 160 analytical plus 8 accepted-fixture demonstration configurations.",f"- {stats['fixtureObservationCount']} fixture source-coordinate associations, including actual MA-5 historical warm-up.",f"- {stats['validationPassed']}/{stats['validationCount']} independently evaluated mandatory checks passed.","- TensorSpace forward coefficients and their actual frequency coordinates were compared with independent direct references; sample count, FFT length, DC/Nyquist and Parseval conventions are retained.","- Per-component local mean/OLS projections, original and causally smoothed samples, removed components and residuals are independently reconciled; component complex additivity and energy cross terms are recorded separately.","","## Descriptive scientific outcomes","",f"- A01 rectangular/raw periodic measurement sample: {len(level_raw)} target rows; corresponding mean-centered sample: {len(level_center)} rows. Dedicated A10 level-only controls compare raw rectangular/Hann/Hamming, mean-centered equivalents, and selected OLS equivalents. Detailed estimates are in `component_metrics.csv.gz`; no preprocessing ranking is implied.","- The deterministic irregular component has fixed finite spectral structure by construction. It is not treated as white noise or assumed frequency-free.","- Window multiplication spreads a constant level across bins for nonconstant tapers; mean removal reduces the level component but is not assumed to remove trend leakage. The analytic `DFT(Lw)=L·DFT(w)` check is a mandatory numerical identity.","- Local linear detrending may attenuate long-period partial cycles; the fitted trend is only a window-local least-squares description, not a claim about a true underlying process.","- Smoothing and tapering alter mixed component amplitudes, phases, neighborhoods, and impulse contributions. Those changes are descriptive and no method is required to outperform another.","- Resolution and unmatched-peak labels use the frozen operational definitions and are not generalized beyond these finite controls.","","## Charts","",*[f"- `{c['path']}` — sources: {', '.join(c['sources'])}." for c in charts],"","## Limitations","","Findings characterize only frozen deterministic controls and selected eligible rounded fixtures. Ground-truth attribution is experimental validation only. The existing TensorSpace estimator provides nonnegative frequency bins; direct DFT is research reference, not a TensorSpace inverse. No component-selection/reconstruction, forecasting, extrapolation, market/investment, denoising, automatic method choice, or production conclusion is supported. Preserve accepted FD1–FD3 evidence and stop for architectural review before FD4 acceptance or FD5 implementation.",""]
	return "\n".join(result)


def verify_package(package: Path=OUTPUT_DIR, report_copy: Path|None=None) -> dict:
	manifest_path=package/"analysis_manifest.v1.json"
	manifest=json.loads(manifest_path.read_text(encoding="utf-8"))
	finite_tree(manifest)
	material=manifest.get("identityMaterial")
	if not isinstance(material,dict) or manifest.get("analysisIdentity")!=f"{IDENTITY_SCHEMA}:{sha256(canonical_json(material))}" or material!={k:v for k,v in manifest.items() if k not in ("identityMaterial","analysisIdentity","verificationMode")}:
		raise ValueError("FD4 identity material mismatch")
	frozen=verify_frozen_protocol()
	if material.get("frozenExpectations")!=frozen:
		raise ValueError("FD4 frozen expectations association mismatch")
	if material.get("acceptedPrerequisites")!=verify_prerequisites():
		raise ValueError("FD4 accepted prerequisite association mismatch")
	implementation=implementation_provenance(material["implementationProvenance"]["revision"])
	if material.get("implementationProvenance")!=implementation:
		raise ValueError("FD4 exact historical implementation Git-object provenance mismatch")
	if any(p.is_dir() for p in package.iterdir()):
		raise ValueError("FD4 package contains an unregistered nested artifact")
	files={p.name for p in package.iterdir() if p.is_file()}
	expected=set(TABLE_HEADERS)|set(CHART_SOURCES)|{"analysis_manifest.v1.json",manifest["report"]["packageCopy"]}
	if files!=expected:
		raise ValueError(f"FD4 exact artifact inventory mismatch: missing={expected-files}, extra={files-expected}")
	tables={}
	seen_table_paths=set()
	for record in material["tables"]:
		name=record["path"]
		if name not in TABLE_HEADERS or name in tables or Path(name).name!=name:
			raise ValueError("FD4 table inventory mismatch")
		seen_table_paths.add(name)
		raw=(package/name).read_bytes(); decoded=gzip.decompress(raw)
		rows,header=read_table(package/name)
		if sha256(raw)!=record["sha256"] or len(raw)!=record["bytes"] or sha256(decoded)!=record["contentSha256"] or len(decoded)!=record["contentBytes"]:
			raise ValueError(f"FD4 raw/decoded table digest mismatch: {name}")
		if tuple(header)!=TABLE_HEADERS[name] or len(rows)!=record["rowCount"]:
			raise ValueError(f"FD4 table header/row-count mismatch: {name}")
		for row in rows:
			for key,value in row.items():
				if key in NUMERIC_FIELDS[name]:
					if value==NULL:
						if key not in NULLABLE_FIELDS[name]:
							raise ValueError(f"FD4 unexpected unavailable numeric field: {name}/{key}")
						continue
					try: number=float(value)
					except ValueError as error: raise ValueError(f"FD4 numeric contract mismatch: {name}/{key}") from error
					if not math.isfinite(number): raise ValueError(f"FD4 non-finite table number: {name}/{key}")
				elif value==NULL and key not in NULLABLE_FIELDS[name]:
					raise ValueError(f"FD4 unexpected unavailable field: {name}/{key}")
				elif value in ("true","false") and key not in {"isDc","isNyquist","detected","unmatched","passed"}:
					continue
		tables[name]=rows
	if set(tables)!=set(TABLE_HEADERS) or seen_table_paths!=set(TABLE_HEADERS):
		raise ValueError("FD4 table inventory incomplete")
	key_fields={"control_inventory.csv.gz":("seriesId",),"series_samples.csv.gz":("seriesId","componentId","localIndex"),"spectra.csv.gz":("seriesId","componentId","binIndex"),"component_metrics.csv.gz":("seriesId","componentId"),"fit_metrics.csv.gz":("seriesId","componentId"),"energy_metrics.csv.gz":("seriesId","componentId"),"peak_metrics.csv.gz":("seriesId","peakIndex"),"fixture_provenance.csv.gz":("seriesId","coordinate"),"numeric_validation.csv.gz":("checkId",)}
	for name,fields in key_fields.items():
		observed=[tuple(row[field] for field in fields) for row in tables[name]]
		if len(observed)!=len(set(observed)):
			raise ValueError(f"FD4 duplicate primary key: {name}")
	keys=[row["seriesId"] for row in tables["control_inventory.csv.gz"]]
	expected_keys={item["seriesId"] for item in config_catalog()}
	if len(keys)!=168 or len(set(keys))!=168 or set(keys)!=expected_keys or material["inventory"]["primaryConfigurationCount"]!=168:
		raise ValueError("FD4 primary configuration key inventory mismatch")
	control_rows={row["seriesId"]:row for row in tables["control_inventory.csv.gz"]}
	for config in config_catalog():
		control=config["control"]
		component_count=1 if control is None else len(component_values(control,0))+1
		expected=(config["controlId"],config["n"],config["start"],config["method"],config["treatment"],config["window"],config["fixtureId"],component_count,component_count)
		row=control_rows[config["seriesId"]]
		actual=(row["controlId"],int(row["observationCount"]),int(row["startCoordinate"]),row["method"],row["treatment"],row["window"],None if row["fixtureId"]==NULL else row["fixtureId"],int(row["componentCount"]),int(row["componentEvaluationCount"]))
		if actual!=expected:
			raise ValueError(f"FD4 control configuration/component inventory mismatch: {config['seriesId']}")
	if len(tables["fixture_provenance.csv.gz"])!=256:
		raise ValueError("FD4 fixture provenance row inventory mismatch")
	if material["inventory"].get("analyticComponentEvaluationCount")!=1071 or material["inventory"].get("fixtureEvaluationCount")!=8 or material["inventory"].get("tensorSpaceForwardEvaluationCount")!=1079:
		raise ValueError("FD4 exact component-level spectral evaluation count mismatch")
	for chart in material["charts"]:
		if Path(chart["path"]).name!=chart["path"]:
			raise ValueError("FD4 chart path must be a package-local filename")
		path=package/chart["path"]
		data=path.read_bytes()
		if sha256(data)!=chart["sha256"] or len(data)!=chart["bytes"] or tuple(chart["sources"])!=CHART_SOURCES.get(path.name):
			raise ValueError(f"FD4 chart digest/source binding mismatch: {path.name}")
		ET.fromstring(data)
	if len(material["charts"])!=len(CHART_SOURCES) or {r["path"] for r in material["charts"]}!=set(CHART_SOURCES):
		raise ValueError("FD4 exact chart inventory mismatch")
	report_record=material["report"]
	if Path(report_record["packageCopy"]).name!=report_record["packageCopy"]:
		raise ValueError("FD4 report copy path must be a package-local filename")
	report_package=package/report_record["packageCopy"]
	report_data=report_package.read_bytes()
	if sha256(report_data)!=report_record["sha256"] or len(report_data)!=report_record["bytes"]:
		raise ValueError("FD4 package report digest mismatch")
	report_path=report_copy or (ROOT/Path(*report_record["path"].split("/")))
	if report_path.resolve()!= (ROOT/Path(*report_record["path"].split("/"))).resolve() or report_path.read_bytes()!=report_data:
		raise ValueError("FD4 exact report path/bytes association mismatch")
	statuses=[r for r in tables["numeric_validation.csv.gz"]]
	if not statuses or any(r["passed"]!="true" for r in statuses):
		raise ValueError("FD4 independently recomputed failed mandatory acceptance check")
	if material["inventory"].get("validationCount")!=len(statuses) or material["inventory"].get("validationPassed")!=len(statuses):
		raise ValueError("FD4 numeric validation inventory count mismatch")
	verify_numeric_validations(tables)
	independently_reconcile(tables)
	return {"packageIntegrity":"passed","analysisIdentity":manifest["analysisIdentity"],"manifestSha256":sha256(manifest_path.read_bytes()),"primaryConfigurationCount":len(keys),"componentEvaluationCount":material["inventory"]["analyticComponentEvaluationCount"],"tensorSpaceForwardEvaluationCount":material["inventory"]["tensorSpaceForwardEvaluationCount"],"validationCount":len(statuses),"validationPassed":sum(r["passed"]=="true" for r in statuses),"chartCount":len(material["charts"]),"reportAssociated":True}


def verify_numeric_validations(tables: dict) -> None:
	configs={item["seriesId"]:item for item in config_catalog()}
	samples={}
	spectra={}
	energy_rows={}
	for row in tables["series_samples.csv.gz"]: samples.setdefault((row["seriesId"],row["componentId"]),[]).append(row)
	for rows in samples.values(): rows.sort(key=lambda row:int(row["localIndex"]))
	for row in tables["spectra.csv.gz"]: spectra.setdefault((row["seriesId"],row["componentId"]),[]).append(row)
	for rows in spectra.values(): rows.sort(key=lambda row:int(row["binIndex"]))
	for row in tables["energy_metrics.csv.gz"]: energy_rows[(row["seriesId"],row["componentId"])]=row
	expected={}
	def record(check_id: str, observed: float, tolerance: float) -> None:
		expected[check_id]=(observed,tolerance)
	for sid,config in configs.items():
		n=config["n"]
		control=config["control"]
		component_ids=sorted(cid for series_id,cid in samples if series_id==sid)
		for cid in component_ids:
			rows=samples[(sid,cid)]
			values=[float(row["weightedValue"]) for row in rows]
			abs_sum=math.fsum(abs(value) for value in values)
			fft_rows=spectra[(sid,cid)]
			direct=direct_dft(values)
			for k,row in enumerate(fft_rows):
				coefficient=complex(float(row["tensorReal"]),float(row["tensorImaginary"]))
				observed=abs(coefficient-direct[k]);tolerance=64*EPS*n*max(1.0,abs_sum)
				record(f"{sid}/{cid}/direct-dft/{k}",observed,tolerance)
				freq_error=max(abs(float(row["tensorFrequency"])-k/n),abs(float(row["frequencyResolution"])-1/n))
				record(f"{sid}/{cid}/frequency/{k}",freq_error,4*EPS*max(1.0,k/n))
			total_spectral=math.fsum(float(row["spectralEnergy"]) for row in fft_rows)
			time_energy=math.fsum(value*value for value in values)
			parseval=total_spectral-time_energy
			record(f"{sid}/{cid}/parseval",abs(parseval),64*EPS*n*max(1.0,time_energy))
			smoothed=[float(row["smoothed"]) for row in rows]
			removed=[float(row["removedComponent"]) for row in rows]
			residual=[float(row["residual"]) for row in rows]
			reconciliation=max(abs(a-b-c) for a,b,c in zip(smoothed,removed,residual))
			record(f"{sid}/{cid}/reconciliation",reconciliation,64*EPS*n*max(1.0,math.fsum(abs(value) for value in smoothed)))
			for i,row in enumerate(rows):
				error=abs(float(row["windowWeight"])-window_weight(config["window"],i,n))
				record(f"{sid}/{cid}/window/{i}",error,2e-14)
			if config["treatment"]=="mean_centered":
				record(f"{sid}/{cid}/mean",abs(math.fsum(residual)),1e-12*max(1.0,max(map(abs,residual))))
			if config["treatment"]=="ols_linear_detrended":
				origin=(n-1)/2
				first=abs(math.fsum((i-origin)*value for i,value in enumerate(residual)))
				residual_sum=abs(math.fsum(residual))
				record(f"{sid}/{cid}/ols-moment",max(first,residual_sum),1e-12*max(1.0,max(map(abs,residual))))
			if cid=="level" and control is not None and control.get("level") is not None and config["treatment"]=="raw":
				level=float(control["level"]);windowed=direct_dft([float(row["windowWeight"]) for row in rows])
				for k,(measured,base) in enumerate(zip(direct,windowed)):
					record(f"{sid}/constant-window-identity/{k}",abs(measured-level*base),64*EPS*n*max(1.0,abs_sum))
			if cid=="combined":
				parts=[key for key in component_ids if key!="combined"]
				if parts:
					for k,row in enumerate(fft_rows):
						total=complex(float(row["tensorReal"]),float(row["tensorImaginary"]))
						part_sum=sum((complex(float(spectra[(sid,part)][k]["tensorReal"]),float(spectra[(sid,part)][k]["tensorImaginary"])) for part in parts),0j)
						record(f"{sid}/additivity/{k}",abs(total-part_sum),64*EPS*n*max(1.0,abs_sum))
					component_energy=math.fsum(math.fsum(float(row["spectralEnergy"]) for row in spectra[(sid,part)]) for part in parts)
					cross=total_spectral-component_energy
					vectors=[[float(row["weightedValue"]) for row in samples[(sid,part)]] for part in parts]
					cross_identity=math.fsum(2*math.fsum(a*b for a,b in zip(vectors[i],vectors[j])) for i in range(len(vectors)) for j in range(i+1,len(vectors)))
					record(f"{sid}/energy-cross",abs(cross-cross_identity),64*EPS*n*max(1.0,time_energy))
		if control is not None:
			tones=control.get("tones",[])
			for index,(_,frequency,_) in enumerate(tones,1):
				cid=f"periodic_{index}"
				values=[float(row["weightedValue"]) for row in samples[(sid,cid)]]
				physical=direct_frequency(values,frequency)
				reference=sum((value*complex(math.cos(-2*math.pi*frequency*i),math.sin(-2*math.pi*frequency*i)) for i,value in enumerate(values)),0j)
				record(f"{sid}/{cid}/direct-frequency",abs(physical-reference),64*EPS*n*max(1.0,math.fsum(abs(value) for value in values)))
	actual_rows=tables["numeric_validation.csv.gz"]
	actual={row["checkId"]:row for row in actual_rows}
	if len(actual)!=len(actual_rows) or set(actual)!=set(expected):
		missing=set(expected)-set(actual);extra=set(actual)-set(expected)
		raise ValueError(f"FD4 numeric validation primary-key/status inventory mismatch: missing={len(missing)}, extra={len(extra)}")
	for check_id,(observed,tolerance) in expected.items():
		row=actual[check_id]
		passed=observed<=tolerance
		check_name=next((name for suffix,name in (("/direct-dft/","tensor-direct-dft-coefficient"),("/frequency/","frequency-coordinate"),("/parseval","parseval"),("/reconciliation","removed-residual-reconciliation"),("/window/","window-weight"),("/mean","mean-centered-residual-sum"),("/ols-moment","ols-residual-moments"),("/constant-window-identity/","constant-level-window-dft-identity"),("/additivity/","complex-component-additivity"),("/energy-cross","energy-cross-term-reconciliation"),("/direct-frequency","direct-physical-frequency-coefficient")) if suffix in check_id),None)
		if check_name is None or row["seriesId"]!=check_id.split("/",1)[0] or row["checkName"]!=check_name or float(row["observedValue"])!=observed or float(row["tolerance"])!=tolerance or row["passed"]!=str(passed).lower():
			raise ValueError(f"FD4 independently recomputed numerical acceptance status mismatch: {check_id}")


def independently_reconcile(tables: dict) -> None:
	controls_by_id={r["seriesId"]:r for r in tables["control_inventory.csv.gz"]}
	config_by_id={item["seriesId"]:item for item in config_catalog()}
	fixture_scope=load_cp24_scope()
	fixture_sources=load_fixture_rows(fixture_scope)
	sample_groups={}
	for row in tables["series_samples.csv.gz"]: sample_groups.setdefault((row["seriesId"],row["componentId"]),[]).append(row)
	for rows in sample_groups.values(): rows.sort(key=lambda r:int(r["localIndex"]))
	spectra={}
	for r in tables["spectra.csv.gz"]: spectra.setdefault((r["seriesId"],r["componentId"]),[]).append(r)
	for group in spectra.values(): group.sort(key=lambda r:int(r["binIndex"]))
	for sid,config in config_by_id.items():
		control=config["control"]
		component_ids={cid for series_id,cid in sample_groups if series_id==sid}
		expected_ids={"combined"} if config["fixtureId"] else set(component_values(control,0))|{"combined"}
		if component_ids!=expected_ids: raise ValueError(f"FD4 exact component sample inventory mismatch: {sid}")
		if {key for key in spectra if key[0]==sid}!= {(sid,cid) for cid in expected_ids}:
			raise ValueError(f"FD4 exact component spectrum inventory mismatch: {sid}")
		if {(r["seriesId"],r["componentId"]) for r in tables["fit_metrics.csv.gz"] if r["seriesId"]==sid}!={(sid,cid) for cid in expected_ids} or {(r["seriesId"],r["componentId"]) for r in tables["energy_metrics.csv.gz"] if r["seriesId"]==sid}!={(sid,cid) for cid in expected_ids}:
			raise ValueError(f"FD4 fit/energy component inventory mismatch: {sid}")
		for cid in expected_ids:
			rows=sample_groups[(sid,cid)];n=config["n"]
			if len(rows)!=n or [int(r["localIndex"]) for r in rows]!=list(range(n)):
				raise ValueError(f"FD4 sample support mismatch: {sid}/{cid}")
			for i,row in enumerate(rows):
				smoothed=float(row["smoothed"]);removed=float(row["removedComponent"]);residual=float(row["residual"]);weight=float(row["windowWeight"]);weighted=float(row["weightedValue"])
				if abs(smoothed-removed-residual)>2e-12*max(1.0,abs(smoothed)) or abs(weight-window_weight(config["window"],i,n))>2e-14 or abs(weighted-residual*weight)>2e-12*max(1.0,abs(weighted)):
					raise ValueError(f"FD4 sample projection/window reconciliation mismatch: {sid}/{cid}/{i}")
				if control is not None:
					parts=component_values(control,i)
					expected=float(math.fsum(value for key,(kind,value) in parts.items() if key!="combined")) if cid=="combined" else parts[cid][1]
					if abs(float(row["original"])-expected)>2e-14*max(1.0,abs(expected)):
						raise ValueError(f"FD4 analytical component sample mismatch: {sid}/{cid}/{i}")
					width=METHODS[config["method"]]
					series_values=[]
					for offset in range(width):
						coordinate=i-offset
						if cid=="combined":
							value=math.fsum(v for key,(kind,v) in component_values(control,coordinate).items())
						else: value=component_values(control,coordinate)[cid][1]
						series_values.append(value)
					expected_smooth=math.fsum(series_values)/width
					if abs(smoothed-expected_smooth)>2e-12*max(1.0,abs(expected_smooth)):
						raise ValueError(f"FD4 causal historical support mismatch: {sid}/{cid}/{i}")
			fit=next(r for r in tables["fit_metrics.csv.gz"] if r["seriesId"]==sid and r["componentId"]==cid)
			ys=[float(r["smoothed"]) for r in rows];origin=(n-1)/2;mean=math.fsum(ys)/n
			if config["treatment"]=="raw": removed=[0.0]*n;params=(None,None,None,None)
			elif config["treatment"]=="mean_centered": removed=[mean]*n;params=(mean,mean,mean,0.0)
			else:
				slope=math.fsum((i-origin)*(y-mean) for i,y in enumerate(ys))/math.fsum((i-origin)**2 for i in range(n));centered=mean;a0=centered-slope*origin
				removed=[centered+slope*(i-origin) for i in range(n)];params=(mean,a0,centered,slope)
			if params[0] is not None:
				for field,value in zip(("removedMean","fittedInterceptAtZero","fittedCenteredIntercept","fittedSlope"),params):
					if abs(float(fit[field])-value)>1e-12*max(1.0,max(map(abs,ys))): raise ValueError(f"FD4 fitted trend metric mismatch: {sid}/{cid}/{field}")
			else:
				if any(fit[field]!=NULL for field in ("removedMean","fittedInterceptAtZero","fittedCenteredIntercept","fittedSlope")):
					raise ValueError(f"FD4 raw-treatment fit metrics must be unavailable: {sid}/{cid}")
			if int(fit["fitCount"])!=n or abs(float(fit["coordinateOrigin"])-origin)>1e-14 or fit["fitStatus"]!=("not_fitted" if config["treatment"]=="raw" else "fitted"):
				raise ValueError(f"FD4 local-fit support/status mismatch: {sid}/{cid}")
			residual_sum=math.fsum(float(r["residual"]) for r in rows)
			first_moment=math.fsum((i-origin)*float(r["residual"]) for i,r in enumerate(rows))
			if abs(float(fit["residualSum"])-residual_sum)>1e-12*max(1.0,abs(residual_sum)) or abs(float(fit["centeredFirstMoment"])-first_moment)>1e-12*max(1.0,abs(first_moment)):
				raise ValueError(f"FD4 residual fit diagnostics mismatch: {sid}/{cid}")
			for i,(row,expect_removed) in enumerate(zip(rows,removed)):
				if abs(float(row["removedComponent"])-expect_removed)>1e-12*max(1.0,abs(expect_removed)):
					raise ValueError(f"FD4 removed-component value mismatch: {sid}/{cid}/{i}")
			if config["treatment"]=="mean_centered" and abs(math.fsum(float(r["residual"]) for r in rows))>1e-12*max(1.0,max(abs(float(r["residual"])) for r in rows)):
				raise ValueError(f"FD4 mean residual mismatch: {sid}/{cid}")
			if config["treatment"]=="ols_linear_detrended":
				if abs(math.fsum(float(r["residual"]) for r in rows))>1e-12*max(1.0,max(abs(float(r["residual"])) for r in rows)) or abs(math.fsum((i-origin)*float(r["residual"]) for i,r in enumerate(rows)))>1e-12*max(1.0,max(abs(float(r["residual"])) for r in rows)):
					raise ValueError(f"FD4 OLS residual moment mismatch: {sid}/{cid}")
			if config["fixtureId"]:
				provenance=[r for r in tables["fixture_provenance.csv.gz"] if r["seriesId"]==sid]
				if len(provenance)!=n: raise ValueError(f"FD4 historical provenance row count mismatch: {sid}")
				pin=SOURCE_PINS[config["fixtureId"]]
				association=fixture_scope[config["fixtureId"]]
				for i,row in enumerate(rows):
					prov=next((r for r in provenance if int(r["coordinate"])==400+i),None)
					point=fixture_sources[config["fixtureId"]][400+i]
					if prov is None or int(row["coordinate"])!=400+i or int(prov["physicalSourceRow"])!=point["physicalRow"] or prov["dataAvailableAtUtc"]!=point["available"] or prov["sessionDate"]!=point["date"] or prov["providerRevisionId"]!=point["providerRevisionId"] or abs(float(row["original"])-point["close"])>1e-14:
						raise ValueError(f"FD4 historical source-row/availability support mismatch: {sid}/{i}")
					if (prov["sourceFile"],prov["sourceSha256"],prov["sourceIdentity"],prov["datasetFingerprint"],prov["fixtureManifestIdentity"],prov["fixtureManifestSha256"],prov["sourceManifestSha256"],prov["acceptedExperimentIdentity"],prov["acceptedExperimentManifestSha256"])!=(pin[0],pin[1],pin[2],association.get("datasetFingerprint"),pin[3],pin[4],SOURCE_MANIFEST_SHA,association.get("manifestIdentity"),association.get("manifestSha256")):
						raise ValueError(f"FD4 accepted source/manifest association mismatch: {sid}/{i}")
					if prov["availabilityBoundaryUtc"]!=prov["dataAvailableAtUtc"]:
						raise ValueError(f"FD4 availability boundary/provider association mismatch: {sid}/{i}")
					if config["method"]=="trailing_ma5":
						first=prov["warmupOrdinals"].split(";");warm_values=[float(x) for x in prov["warmupValues"].split(";")]
						if first!=["396","397","398","399"] or len(warm_values)!=4:
							raise ValueError(f"FD4 historical MA-5 warmup association mismatch: {sid}")
						expected_warm=[point["close"] for point in fixture_sources[config["fixtureId"]][396:400]]
						if warm_values!=expected_warm:
							raise ValueError(f"FD4 historical MA-5 warmup source-value mismatch: {sid}")
						all_values=warm_values+[float(r["original"]) for r in rows]
						if abs(float(row["smoothed"])-math.fsum(all_values[i:i+5])/5)>2e-12*max(1.0,abs(float(row["smoothed"]))):
							raise ValueError(f"FD4 actual historical warmup calculation mismatch: {sid}/{i}")
					elif prov["warmupOrdinals"]!=NULL or prov["warmupValues"]!=NULL:
						raise ValueError(f"FD4 unexpected historical warmup on identity series: {sid}")
	for (sid,cid),rows in spectra.items():
		samples=sample_groups[(sid,cid)];values=[float(r["weightedValue"]) for r in samples];n=len(values)
		if len(rows)!=n//2+1 or [int(r["binIndex"]) for r in rows]!=list(range(n//2+1)): raise ValueError(f"FD4 spectrum bin inventory mismatch: {sid}/{cid}")
		direct=direct_dft(values)
		for k,row in enumerate(rows):
			coefficient=complex(float(row["tensorReal"]),float(row["tensorImaginary"]))
			freq_error=max(abs(float(row["tensorFrequency"])-k/n),abs(float(row["frequencyResolution"])-1/n))
			if abs(float(row["frequency"])-k/n)>4*EPS*max(1.0,k/n) or freq_error>4*EPS*max(1.0,k/n) or abs(complex(float(row["directReal"]),float(row["directImaginary"]))-direct[k])>64*EPS*n*max(1.0,math.fsum(abs(x) for x in values)) or abs(coefficient-direct[k])>64*EPS*n*max(1.0,math.fsum(abs(x) for x in values)):
				raise ValueError(f"FD4 independent coefficient/frequency reconciliation mismatch: {sid}/{cid}/{k}")
			factor=1 if k==0 or (n%2==0 and k==n//2) else 2
			amp=factor*abs(coefficient)/n;energy=factor*abs(coefficient)**2/n;gain=math.fsum(float(r["windowWeight"]) for r in samples)/n
			if row["isDc"]!=str(k==0).lower() or row["isNyquist"]!=str(n%2==0 and k==n//2).lower() or abs(amp-float(row["oneSidedAmplitude"]))>1e-12*max(1.0,amp) or abs(amp/gain-float(row["coherentGainCorrectedAmplitude"]))>1e-12*max(1.0,amp/gain) or abs(energy-float(row["spectralEnergy"]))>1e-12*max(1.0,energy):
				raise ValueError(f"FD4 amplitude/energy normalization mismatch: {sid}/{cid}/{k}")
		energy=math.fsum(float(r["spectralEnergy"]) for r in rows);time_energy=math.fsum(x*x for x in values)
		if abs(energy-time_energy)>64*EPS*n*max(1.0,time_energy): raise ValueError(f"FD4 actual-N Parseval mismatch: {sid}/{cid}")
		energy_row=next(r for r in tables["energy_metrics.csv.gz"] if r["seriesId"]==sid and r["componentId"]==cid)
		dc=abs(complex(float(rows[0]["tensorReal"]),float(rows[0]["tensorImaginary"])))**2/n
		pre=math.fsum(float(r["residual"])**2 for r in samples);post=time_energy;osc=energy-dc
		for field,value in (("preTaperResidualEnergy",pre),("postTaperWeightedEnergy",post),("dcEnergy",dc),("oscillatoryEnergy",osc),("parsevalResidual",energy-post)):
			reference_energy=pre if field=="preTaperResidualEnergy" else post
			if abs(float(energy_row[field])-value)>64*EPS*n*max(1.0,reference_energy):
				raise ValueError(f"FD4 independent energy metric mismatch: {sid}/{cid}/{field}")
	for sid in controls_by_id:
		component_keys=[key for key in spectra if key[0]==sid and key[1]!="combined"]
		if component_keys:
			combined=spectra[(sid,"combined")]
			for k,row in enumerate(combined):
				total=complex(float(row["tensorReal"]),float(row["tensorImaginary"]))
				parts=sum((complex(float(spectra[key][k]["tensorReal"]),float(spectra[key][k]["tensorImaginary"])) for key in component_keys),0j)
				if abs(total-parts)>64*EPS*int(controls_by_id[sid]["observationCount"])*max(1.0,abs(total)):
					raise ValueError(f"FD4 component additivity violation: {sid}/{k}")
	energy={(r["seriesId"],r["componentId"]):r for r in tables["energy_metrics.csv.gz"]}
	for sid in controls_by_id:
		if (sid,"combined") not in energy: continue
		components=[row for (series_id,cid),row in energy.items() if series_id==sid and cid!="combined"]
		if components:
			combined=energy[(sid,"combined")]
			calculated=float(combined["postTaperWeightedEnergy"])-math.fsum(float(r["postTaperWeightedEnergy"]) for r in components)
			cross=float(combined["crossTermEnergy"])
			if abs(cross-calculated)>64*EPS*int(controls_by_id[sid]["observationCount"])*max(1.0,abs(calculated)):
				raise ValueError(f"FD4 energy cross term mismatch: {sid}")
			config=config_by_id[sid];n=config["n"]
			groups=[sample_groups[(sid,cid)] for cid in sample_groups if cid[0]==sid and cid[1]!="combined"]
			vectors=[[float(row["weightedValue"]) for row in group] for group in groups]
			cross_identity=math.fsum(2*math.fsum(a*b for a,b in zip(vectors[i],vectors[j])) for i in range(len(vectors)) for j in range(i+1,len(vectors)))
			if abs(cross-cross_identity)>64*EPS*n*max(1.0,float(combined["postTaperWeightedEnergy"])) or combined["crossTermStatus"]!="passed":
				raise ValueError(f"FD4 independent time-domain energy cross-term identity mismatch: {sid}")
	verify_descriptive_metrics(config_by_id,sample_groups,spectra,tables)


def verify_descriptive_metrics(configs: dict, sample_groups: dict, spectra: dict, tables: dict) -> None:
	component_rows={(row["seriesId"],row["componentId"]):row for row in tables["component_metrics.csv.gz"]}
	peak_rows={}
	for row in tables["peak_metrics.csv.gz"]: peak_rows.setdefault(row["seriesId"],[]).append(row)
	for sid,config in configs.items():
		tones=config["control"].get("tones",[]) if config["control"] else []
		expected_metric_ids={f"periodic_{i}" for i in range(1,len(tones)+1)} if tones else {"no_periodic_target"}
		if config["control"] is not None and config["control"].get("level") is not None:
			expected_metric_ids.add("level")
		if {cid for series_id,cid in component_rows if series_id==sid}!=expected_metric_ids:
			raise ValueError(f"FD4 exact component-metric inventory mismatch: {sid}")
		combined_rows=spectra[(sid,"combined")]
		amps=[float(row["oneSidedAmplitude"]) for row in combined_rows]
		n=config["n"];peaks=local_peaks(amps)
		matched=[]
		assigned_peaks=[]
		for amplitude,frequency,phase in tones:
			eligible=[k for k in range(1,len(amps)) if abs(k/n-frequency)<=1/n]
			matched.append(max(eligible,key=lambda k:amps[k]) if eligible else None)
			local_eligible=[k for k in local_peaks(amps) if abs(k/n-frequency)<=1/n]
			assigned_peaks.append(max(local_eligible,key=lambda k:amps[k]) if local_eligible else None)
		unmatched=[k for k in peaks if all(abs(k/n-tone[1])>1/n for tone in tones)]
		resolution="not_applicable"
		if len(tones)>=2:
			ordered=sorted(k for k in assigned_peaks if k is not None)
			if len(ordered)==len(tones) and len(set(ordered))==len(ordered):
				valley=min(amps[ordered[0]:ordered[-1]+1])
				resolution="resolved" if valley<=0.7071067811865476*min(amps[k] for k in ordered) else "unresolved"
			else: resolution="unresolved"
		expected_peak_records=[]
		for k in peaks:
			matched_id=None
			if tones:
				index=min(range(len(tones)),key=lambda i:abs(k/n-tones[i][1]))
				if abs(k/n-tones[index][1])<=1/n: matched_id=f"periodic_{index+1}"
			expected_peak_records.append((k,matched_id,matched_id is None))
		actual_peaks=peak_rows.get(sid,[])
		if len(actual_peaks)!=len(expected_peak_records): raise ValueError(f"FD4 peak inventory mismatch: {sid}")
		for actual,(k,matched_id,is_unmatched) in zip(sorted(actual_peaks,key=lambda r:int(r["peakIndex"])),expected_peak_records):
			if int(actual["peakIndex"])!=k or abs(float(actual["peakFrequency"])-k/n)>1e-15 or abs(float(actual["peakAmplitude"])-amps[k])>1e-12*max(1.0,amps[k]) or actual["matchedComponentId"]!=(matched_id or NULL) or actual["unmatched"]!=str(is_unmatched).lower() or int(actual["peakCount"])!=len(peaks) or actual["resolutionStatus"]!=resolution:
				raise ValueError(f"FD4 independently recomputed peak measurement mismatch: {sid}/{k}")
		for index,(amplitude,frequency,phase) in enumerate(tones,1):
			cid=f"periodic_{index}"
			metric=component_rows[(sid,cid)]
			eligible=matched[index-1];target_rows=spectra[(sid,cid)]
			target_samples=[float(r["weightedValue"]) for r in sample_groups[(sid,cid)]]
			direct=direct_frequency(target_samples,frequency)
			if abs(float(metric["physicalFrequency"])-frequency)>1e-15 or abs(float(metric["directFrequencyReal"])-direct.real)>1e-11*max(1.0,abs(direct)) or abs(float(metric["directFrequencyImaginary"])-direct.imag)>1e-11*max(1.0,abs(direct)) or abs(float(metric["directFrequencyAmplitude"])-2*abs(direct)/n)>1e-11*max(1.0,2*abs(direct)/n):
				raise ValueError(f"FD4 direct physical-frequency coefficient mismatch: {sid}/{cid}")
			if eligible is None:
				if metric["detectedBinFrequency"]!=NULL or metric["frequencyEstimationError"]!=NULL or metric["amplitudeError"]!=NULL or metric["detected"]!="false": raise ValueError(f"FD4 unresolved target nullable fields mismatch: {sid}/{cid}")
				continue
			coefficient=complex(float(target_rows[eligible]["tensorReal"]),float(target_rows[eligible]["tensorImaginary"]))
			combined=complex(float(combined_rows[eligible]["tensorReal"]),float(combined_rows[eligible]["tensorImaginary"]))
			measured=amps[eligible];gain=float(combined_rows[eligible]["coherentGain"]);corrected=measured/gain
			phase_threshold=1e-12*max(1.0,max(abs(float(r["weightedValue"])) for r in sample_groups[(sid,"combined")]))
			phase=wrapped_phase(math.atan2(combined.imag,combined.real)-math.atan2(coefficient.imag,coefficient.real)) if abs(combined)>phase_threshold and abs(coefficient)>phase_threshold else None
			contamination=abs(combined-coefficient)/abs(coefficient) if abs(coefficient)>0 else None
			neighbor_bins=[k for k in range(1,len(amps)) if abs(k/n-frequency)<=2/n]
			neighbor_energy=math.fsum(float(combined_rows[k]["spectralEnergy"]) for k in neighbor_bins)
			separation=None
			if len(assigned_peaks)>=2 and all(k is not None for k in assigned_peaks) and len(set(assigned_peaks))==len(assigned_peaks):
				ordered_frequency=sorted(k/n for k in assigned_peaks)
				separation=min(b-a for a,b in zip(ordered_frequency,ordered_frequency[1:]))
			for field,value in (("detectedBinFrequency",eligible/n),("frequencyEstimationError",eligible/n-frequency),("peakAmplitude",measured),("amplitudeError",corrected-amplitude),("coherentGainCorrectedAmplitude",corrected),("amplitudeRetention",corrected/amplitude),("detectedPeakSeparation",separation),("wrappedPhaseError",phase),("complexContaminationRatio",contamination),("neighborhoodEnergy",neighbor_energy)):
				actual=metric[field]
				if value is None:
					if actual!=NULL: raise ValueError(f"FD4 unavailable measurement was serialized as a value: {sid}/{cid}/{field}")
				elif actual==NULL or abs(float(actual)-value)>2e-10*max(1.0,abs(value)):
					raise ValueError(f"FD4 independently recomputed component/contamination measurement mismatch: {sid}/{cid}/{field}")
			if metric["detected"]!=str(measured>0).lower() or int(metric["unmatchedPeakCount"])!=len(unmatched) or metric["resolutionStatus"]!=resolution:
				raise ValueError(f"FD4 component detection/resolution classification mismatch: {sid}/{cid}")
			reasons=[]
			if phase is None: reasons.append("phase coefficient is below the frozen magnitude threshold")
			if contamination is None: reasons.append("target coefficient magnitude is zero")
			if len(tones)<2: reasons.append("peak separation is not applicable to a single target")
			elif separation is None: reasons.append("targets do not have distinct detected bins")
			if metric["unavailableReason"]!=("; ".join(reasons) if reasons else NULL):
				raise ValueError(f"FD4 component unavailable-reason mismatch: {sid}/{cid}")
		if not tones:
			metric=component_rows[(sid,"no_periodic_target")]
			if int(metric["unmatchedPeakCount"])!=len(unmatched) or metric["resolutionStatus"]!="not_applicable" or metric["unavailableReason"]!="control has no designated periodic component; peak separation not applicable":
				raise ValueError(f"FD4 no-target peak semantics mismatch: {sid}")
			if any(metric[field]!=NULL for field in ("physicalFrequency","directFrequencyReal","directFrequencyImaginary","directFrequencyAmplitude","detectedBinFrequency","frequencyEstimationError","peakAmplitude","amplitudeError","coherentGainCorrectedAmplitude","amplitudeRetention","detectedPeakSeparation","wrappedPhaseError","neighborhoodEnergy","complexContaminationRatio","dcAmplitude","dcEnergy","nonDcEnergy","apparentLowFrequencyPeakFrequency","apparentLowFrequencyPeakAmplitude","remainingLevelContamination","detected")):
				raise ValueError(f"FD4 no-target unavailable measurement mismatch: {sid}")
		if (sid,"level") in spectra:
			metric=component_rows[(sid,"level")];level=spectra[(sid,"level")]
			non_dc=math.fsum(float(row["spectralEnergy"]) for row in level[1:]);dc=float(level[0]["spectralEnergy"]);dc_amp=float(level[0]["oneSidedAmplitude"])
			if abs(float(metric["physicalFrequency"]))>0 or abs(float(metric["directFrequencyReal"])-float(level[0]["tensorReal"]))>1e-12 or abs(float(metric["directFrequencyImaginary"])-float(level[0]["tensorImaginary"]))>1e-12 or abs(float(metric["directFrequencyAmplitude"])-dc_amp)>1e-12*max(1.0,dc_amp):
				raise ValueError(f"FD4 level direct-frequency metric mismatch: {sid}")
			low_end=max(2,min(len(level),n//8+1));low_bin=max(range(1,low_end),key=lambda k:float(level[k]["oneSidedAmplitude"])) if low_end>1 else None
			if abs(float(metric["dcAmplitude"])-dc_amp)>1e-12*max(1.0,dc_amp) or abs(float(metric["dcEnergy"])-dc)>1e-12*max(1.0,dc) or abs(float(metric["nonDcEnergy"])-non_dc)>1e-12*max(1.0,non_dc) or abs(float(metric["remainingLevelContamination"])-non_dc)>1e-12*max(1.0,non_dc):
				raise ValueError(f"FD4 level DC-spreading/contamination metric mismatch: {sid}")
			if metric["unavailableReason"]!="periodic-target amplitude, phase, and separation are not applicable":
				raise ValueError(f"FD4 level metric unavailable-reason mismatch: {sid}")
			if int(metric["unmatchedPeakCount"])!=len(unmatched) or metric["resolutionStatus"]!="not_applicable" or any(metric[field]!=NULL for field in ("detectedBinFrequency","frequencyEstimationError","peakAmplitude","amplitudeError","coherentGainCorrectedAmplitude","amplitudeRetention","detectedPeakSeparation","wrappedPhaseError","neighborhoodEnergy","complexContaminationRatio","detected")):
				raise ValueError(f"FD4 level inapplicable measurement mismatch: {sid}")
			if low_bin is None:
				if metric["apparentLowFrequencyPeakFrequency"]!=NULL or metric["apparentLowFrequencyPeakAmplitude"]!=NULL: raise ValueError(f"FD4 low-frequency peak null mismatch: {sid}")
			elif abs(float(metric["apparentLowFrequencyPeakFrequency"])-low_bin/n)>1e-14 or abs(float(metric["apparentLowFrequencyPeakAmplitude"])-float(level[low_bin]["oneSidedAmplitude"]))>1e-12*max(1.0,float(level[low_bin]["oneSidedAmplitude"])):
				raise ValueError(f"FD4 apparent low-frequency peak mismatch: {sid}")


def main(argv: list[str]|None=None) -> int:
	parser=argparse.ArgumentParser(description=__doc__)
	sub=parser.add_subparsers(dest="command",required=True)
	build=sub.add_parser("build");build.add_argument("--output",type=Path,default=OUTPUT_DIR);build.add_argument("--report",type=Path,default=REPORT_PATH)
	verify=sub.add_parser("verify");verify.add_argument("--package",type=Path,default=OUTPUT_DIR);verify.add_argument("--report",type=Path,default=REPORT_PATH)
	sub.add_parser("verify-prerequisites")
	args=parser.parse_args(argv)
	try:
		if args.command=="build": result=run_pipeline(args.output,args.report)
		elif args.command=="verify": result=verify_package(args.package,args.report)
		else: result=verify_prerequisites()
		print(json.dumps(result,ensure_ascii=False,sort_keys=True,indent=2,allow_nan=False));return 0
	except (OSError,ValueError,KeyError,TypeError,IndexError,json.JSONDecodeError,RuntimeError,subprocess.CalledProcessError) as error:
		print(f"FD4 analysis failed: {error}",file=sys.stderr);return 1

if __name__=="__main__":
	raise SystemExit(main())
