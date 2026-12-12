#!/usr/bin/env python3
"""Derive and verify FD4 final-review evidence from preserved measured packages."""
from __future__ import annotations

import argparse
import gzip
import json
import math
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[3]))

from Aetherion.research.fd4 import analysis

ROOT = analysis.ROOT
WORK = analysis.WORK
PROTOCOL_PATH = "Aetherion/docs/evidence/FD4/FINAL_REVIEW_CORRECTION_EXPECTATIONS_V1.md"
PROTOCOL_REVISION = "6d9d2b9b61b2418fbf3607b5c7a0ab4c048ffd4a"
PROTOCOL_BLOB = "c5c79954667560cebd3fdef401db205e681b1cef"
PRIMARY_SOURCE = analysis.OUTPUT_DIR
SUPPLEMENT_SOURCE = analysis.SUPPLEMENT_OUTPUT_DIR
PRIMARY_OUTPUT = WORK / "results-r2-corrected"
SUPPLEMENT_OUTPUT = WORK / "results-long-period-r2-corrected"
PRIMARY_REPORT = ROOT / "Aetherion/docs/evidence/FD4/FD4_SCIENTIFIC_REPORT_R2_CORRECTED.md"
SUPPLEMENT_REPORT = ROOT / "Aetherion/docs/evidence/FD4/FD4_LONG_PERIOD_SUPPLEMENT_R2_CORRECTED.md"
PRIMARY_SCHEMA = "aetherion.a2.fd4.final-review-corrections.v1"
SUPPLEMENT_SCHEMA = "aetherion.a2.fd4.long-period-final-review-corrections.v1"
MANIFEST_NAME = "correction_manifest.v1.json"
ACCEPTED_PRIMARY_IDENTITY = "aetherion.a2.fd4.final-review-corrections.v1:fad2367a1b85e1fff3a76ed016b1fe5776524cef64aa7096f29740eef804afa1"
ACCEPTED_PRIMARY_MANIFEST_SHA256 = "e8db810cf7142c0e050a8906d1deaa1296d1bcd845bfc2ee65cb78bd4c2f7ab2"
ACCEPTED_SUPPLEMENT_IDENTITY = "aetherion.a2.fd4.long-period-final-review-corrections.v1:2ba27eb30a2960ae4f3ec86b7745d89d8c8a9240cc9440b3beb914c37950711f"
ACCEPTED_SUPPLEMENT_MANIFEST_SHA256 = "85ac91f31193038c1c0eadd05918f6fa17169ac240c228c2a1ce2988578ebb76"
ACCEPTED_PRIMARY_REPORT_PATH = "Aetherion/docs/evidence/FD4/FD4_SCIENTIFIC_REPORT_R2_CORRECTED.md"
ACCEPTED_PRIMARY_REPORT_SHA256 = "28a8c2bede4f0e8d4b476883ade0d7816fe87f271a2acf81f8681114fa5a866f"
ACCEPTED_PRIMARY_REPORT_BYTES = 4194
ACCEPTED_SUPPLEMENT_REPORT_PATH = "Aetherion/docs/evidence/FD4/FD4_LONG_PERIOD_SUPPLEMENT_R2_CORRECTED.md"
ACCEPTED_SUPPLEMENT_REPORT_SHA256 = "07c0f4e17ac83433baf6e4bdba02e05eb083071a562b9a1bff970f5c8c82fad9"
ACCEPTED_SUPPLEMENT_REPORT_BYTES = 5212
ORIGINAL_PRIMARY_IDENTITY = "aetherion.a2.fd4.mixed-irregular-signal-analysis.v1:a3d8d5cb622612c831e856e5a2ffad3abb558143abaf0fed1d8cb07ac4343d6c"
ORIGINAL_PRIMARY_MANIFEST_SHA256 = "885d2a82c8fac226ce6a5d189a4926eed3417a0db943dbf9541d4b1c367ab76c"
ORIGINAL_SUPPLEMENT_IDENTITY = "aetherion.a2.fd4.long-period-supplement.v1:5e8ec4db95494c1c5ed96025369550c0372a6c8badb32372c6b523790547bb97"
ORIGINAL_SUPPLEMENT_MANIFEST_SHA256 = "d501422b5ba266645f27516dedaccea3296b5db512ad50cfbe8e18c3c675ee6a"
ORIGINAL_PRIMARY_REPORT_PATH = "Aetherion/docs/evidence/FD4/FD4_SCIENTIFIC_REPORT_R1.md"
ORIGINAL_PRIMARY_REPORT_SHA256 = "e120f3c755c0d9b4e23b7da999c552d181ab6f33913d03184c67dac5bf5e35b7"
ORIGINAL_PRIMARY_REPORT_BYTES = 5420
ORIGINAL_SUPPLEMENT_REPORT_PATH = "Aetherion/docs/evidence/FD4/FD4_LONG_PERIOD_SUPPLEMENT_R1.md"
ORIGINAL_SUPPLEMENT_REPORT_SHA256 = "de2c1de70d3a64ee3e1ca00502ad891297a7cd2ab39e765137219501d145c836"
ORIGINAL_SUPPLEMENT_REPORT_BYTES = 3631
HISTORICAL_PRIMARY_IMPLEMENTATION_REVISION = "1124ab1ae8defb2122c932de8160844f741a275d"
HISTORICAL_CORRECTION_IMPLEMENTATION_REVISION = "9bcc5cc0948ad69ded16a7ac5a295924a720befc"

SPECTRAL_AUDIT_HEADER = (
	"seriesId", "componentId", "fftLength", "binIndex", "frequencyReference", "recordedFrequency",
	"recordedTensorFrequency", "frequencyResolutionReference", "recordedFrequencyResolution",
	"directRealReference", "directImaginaryReference", "recordedDirectReal", "recordedDirectImaginary",
	"coefficientErrorReference", "recordedCoefficientError", "coefficientTolerance",
	"coherentGainReference", "recordedCoherentGain", "oneSidedAmplitudeReference", "recordedOneSidedAmplitude",
	"correctedAmplitudeReference", "recordedCorrectedAmplitude", "spectralEnergyReference", "recordedSpectralEnergy",
	"isDcReference", "recordedIsDc", "isNyquistReference", "recordedIsNyquist", "passed",
)
REFINED_COMPONENT_HEADER = analysis.TABLE_HEADERS["component_metrics.csv.gz"] + (
	"assignedBinIndex", "qualifyingLocalPeakBinIndex", "targetCoefficientMagnitude", "combinedCoefficientMagnitude",
	"targetNumericalThreshold", "combinedNumericalThreshold", "targetCoefficientNumericallyResolved",
	"combinedCoefficientNumericallyResolved", "detectionStatus", "multiComponentResolutionClassification",
	"targetAssignedBinAmplitude", "targetAmplitudeRelativeToOriginal", "combinedAmplitudeRelativeToOriginal",
	"nonTargetContributionReal", "nonTargetContributionImaginary", "nonTargetContributionMagnitude",
	"targetPhaseRadians", "combinedPhaseRadians", "phaseInterferenceRadians", "refinedContaminationRatio",
	"assignedBinAvailability", "qualifyingPeakAvailability", "targetAmplitudeAvailability",
	"combinedAmplitudeAvailability", "nonTargetContributionAvailability", "phaseMeasurementAvailability",
	"contaminationRatioAvailability", "refinedUnavailableReason",
)
REFINED_PEAK_HEADER = analysis.TABLE_HEADERS["peak_metrics.csv.gz"] + ("peakRule", "peakAssignmentStatus")

SPECTRAL_AUDIT_NUMERIC = {field for field in SPECTRAL_AUDIT_HEADER if field not in {"seriesId", "componentId", "isDcReference", "recordedIsDc", "isNyquistReference", "recordedIsNyquist", "passed"}}
SPECTRAL_AUDIT_INTEGER = {"fftLength", "binIndex"}
REFINED_NUMERIC = analysis.NUMERIC_FIELDS["component_metrics.csv.gz"] | {
	"assignedBinIndex", "qualifyingLocalPeakBinIndex", "targetCoefficientMagnitude", "combinedCoefficientMagnitude",
	"targetNumericalThreshold", "combinedNumericalThreshold", "targetAssignedBinAmplitude",
	"targetAmplitudeRelativeToOriginal", "combinedAmplitudeRelativeToOriginal", "nonTargetContributionReal",
	"nonTargetContributionImaginary", "nonTargetContributionMagnitude", "targetPhaseRadians", "combinedPhaseRadians",
	"phaseInterferenceRadians", "refinedContaminationRatio",
}
REFINED_NULLABLE = analysis.NULLABLE_FIELDS["component_metrics.csv.gz"] | {
	"assignedBinIndex", "qualifyingLocalPeakBinIndex", "targetCoefficientMagnitude", "combinedCoefficientMagnitude",
	"targetNumericalThreshold", "combinedNumericalThreshold", "targetCoefficientNumericallyResolved",
	"combinedCoefficientNumericallyResolved", "targetAssignedBinAmplitude", "targetAmplitudeRelativeToOriginal",
	"combinedAmplitudeRelativeToOriginal", "nonTargetContributionReal", "nonTargetContributionImaginary",
	"nonTargetContributionMagnitude", "targetPhaseRadians", "combinedPhaseRadians", "phaseInterferenceRadians",
	"refinedContaminationRatio", "refinedUnavailableReason",
}
REFINED_INTEGER = {"unmatchedPeakCount", "assignedBinIndex", "qualifyingLocalPeakBinIndex"}
REFINED_BOOLEAN = {"detected", "targetCoefficientNumericallyResolved", "combinedCoefficientNumericallyResolved"}
REFINED_CATEGORIES = {
	"resolutionStatus": {"not_applicable", "resolved", "unresolved"},
	"multiComponentResolutionClassification": {"not_applicable", "resolved", "unresolved"},
	"detectionStatus": {"qualifying_local_peak", "assigned_bin_without_qualifying_peak", "no_assigned_bin", "no_periodic_target", "not_applicable"},
	"assignedBinAvailability": {"available", "unavailable", "not_applicable"},
	"qualifyingPeakAvailability": {"available", "unavailable", "not_applicable"},
	"targetAmplitudeAvailability": {"available", "no_assigned_bin", "target_coefficient_unresolved", "not_applicable"},
	"combinedAmplitudeAvailability": {"available", "no_assigned_bin", "combined_coefficient_unresolved", "not_applicable"},
	"nonTargetContributionAvailability": {"available", "no_assigned_bin", "target_or_combined_coefficient_unresolved", "not_applicable"},
	"phaseMeasurementAvailability": {"available", "no_assigned_bin", "target_coefficient_unresolved", "combined_coefficient_unresolved", "target_and_combined_coefficients_unresolved", "not_applicable"},
	"contaminationRatioAvailability": {"available", "no_assigned_bin", "target_coefficient_unresolved", "combined_coefficient_unresolved", "target_and_combined_coefficients_unresolved", "not_applicable"},
}


def _git(*args: str, text: bool = True) -> str | bytes:
	result = subprocess.run(["git", *args], cwd=ROOT, capture_output=True, check=True)
	return result.stdout.decode("utf-8") if text else result.stdout


def verify_protocol() -> dict:
	content = _git("show", f"{PROTOCOL_REVISION}:{PROTOCOL_PATH}", text=False)
	blob = _git("rev-parse", f"{PROTOCOL_REVISION}:{PROTOCOL_PATH}").strip()
	working = (ROOT / Path(*PROTOCOL_PATH.split("/"))).read_bytes().replace(b"\r\n", b"\n")
	if blob != PROTOCOL_BLOB or working != content.replace(b"\r\n", b"\n"):
		raise ValueError("FD4 final-review definitions differ from their frozen Git blob")
	subprocess.run(["git", "merge-base", "--is-ancestor", analysis.EXPECTATIONS_REVISION, PROTOCOL_REVISION], cwd=ROOT, capture_output=True, check=True)
	return {"path": PROTOCOL_PATH, "revision": PROTOCOL_REVISION, "blob": blob, "sha256": analysis.sha256(content), "bytes": len(content)}


def implementation_provenance(revision: str | None = None, verify_working_tree: bool = True) -> dict:
	if revision is None:
		revision = str(_git("rev-parse", "HEAD")).strip()
	files = (
		"Aetherion/research/fd4/analysis.py", "Aetherion/research/fd4/final_review.py",
		"Aetherion/research/fd4/analysis_tests.py", "Aetherion/research/fd4/runner/Program.cs",
		"Aetherion/research/fd4/runner/Aetherion.FD4.Runner.csproj",
		"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectralEstimator.cs",
		"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumResult.cs",
		"TensorSpace/src/TensorSpace.SignalProcessing/Spectral/SpectrumBin.cs",
	)
	records = {}
	for relative in files:
		committed = _git("show", f"{revision}:{relative}", text=False)
		if verify_working_tree:
			current = (ROOT / Path(*relative.split("/"))).read_bytes().replace(b"\r\n", b"\n")
			if current != committed.replace(b"\r\n", b"\n"):
				raise ValueError(f"FD4 final-review implementation differs from its historical Git object: {relative}")
		records[relative] = {"sha256": analysis.sha256(committed), "bytes": len(committed)}
	subprocess.run(["git", "merge-base", "--is-ancestor", PROTOCOL_REVISION, revision], cwd=ROOT, capture_output=True, check=True)
	return {"revision": revision, "files": records, "mode": "read-only derivation from recorded FD4 samples and spectra; no TensorSpace execution"}


def _read_tables(package: Path) -> dict[str, list[dict]]:
	return {name: analysis.read_table(package / name)[0] for name in analysis.TABLE_HEADERS}


def _indexed(rows: list[dict], *keys: str) -> dict[tuple[str, ...], dict]:
	result = {}
	for row in rows:
		key = tuple(row[name] for name in keys)
		if key in result:
			raise ValueError(f"duplicate source record key {key}")
		result[key] = row
	return result


def _sorted_numeric(rows: list[dict], field: str) -> list[dict]:
	return sorted(rows, key=lambda row: int(row[field]))


def _reference_audit(configs: list[dict], tables: dict[str, list[dict]]) -> list[dict]:
	samples: dict[tuple[str, str], list[dict]] = {}
	spectra: dict[tuple[str, str], list[dict]] = {}
	for row in tables["series_samples.csv.gz"]:
		samples.setdefault((row["seriesId"], row["componentId"]), []).append(row)
	for rows in samples.values(): rows.sort(key=lambda row: int(row["localIndex"]))
	for row in tables["spectra.csv.gz"]:
		spectra.setdefault((row["seriesId"], row["componentId"]), []).append(row)
	for rows in spectra.values(): rows.sort(key=lambda row: int(row["binIndex"]))
	result = []
	for config in configs:
		sid, n = config["seriesId"], config["n"]
		component_ids = {component_id for series_id, component_id in samples if series_id == sid}
		for cid in sorted(component_ids):
			input_rows = samples[(sid, cid)]
			values = [float(row["weightedValue"]) for row in input_rows]
			weights = [float(row["windowWeight"]) for row in input_rows]
			gain = math.fsum(weights) / n
			if len(values) != n or len(spectra[(sid, cid)]) != n // 2 + 1 or gain <= 0:
				raise ValueError(f"FD4 review source support mismatch: {sid}/{cid}")
			direct = analysis.direct_dft(values)
			abs_sum = math.fsum(abs(value) for value in values)
			coefficient_tolerance = 64 * analysis.EPS * n * max(1.0, abs_sum)
			for k, recorded in enumerate(spectra[(sid, cid)]):
				tensor = complex(float(recorded["tensorReal"]), float(recorded["tensorImaginary"]))
				factor = 1 if k == 0 or (n % 2 == 0 and k == n // 2) else 2
				amplitude = factor * abs(tensor) / n
				corrected = amplitude / gain
				energy = factor * abs(tensor) ** 2 / n
				frequency_tolerance = 4 * analysis.EPS * max(1.0, k / n)
				passed = (
					abs(float(recorded["directReal"]) - direct[k].real) <= coefficient_tolerance
					and abs(float(recorded["directImaginary"]) - direct[k].imag) <= coefficient_tolerance
					and abs(float(recorded["coefficientError"]) - abs(tensor - direct[k])) <= coefficient_tolerance
					and abs(float(recorded["coherentGain"]) - gain) <= 2e-14
					and abs(float(recorded["oneSidedAmplitude"]) - amplitude) <= 1e-12 * max(1.0, amplitude)
					and abs(float(recorded["coherentGainCorrectedAmplitude"]) - corrected) <= 1e-12 * max(1.0, corrected)
					and abs(float(recorded["spectralEnergy"]) - energy) <= 1e-12 * max(1.0, energy)
					and abs(float(recorded["frequency"]) - k / n) <= frequency_tolerance
					and abs(float(recorded["tensorFrequency"]) - k / n) <= frequency_tolerance
					and abs(float(recorded["frequencyResolution"]) - 1 / n) <= frequency_tolerance
					and int(recorded["binIndex"]) == k
					and recorded["isDc"] == str(k == 0).lower()
					and recorded["isNyquist"] == str(n % 2 == 0 and k == n // 2).lower()
				)
			result.append({
				"seriesId": sid, "componentId": cid, "fftLength": n, "binIndex": k,
				"frequencyReference": k / n, "recordedFrequency": float(recorded["frequency"]),
				"recordedTensorFrequency": float(recorded["tensorFrequency"]), "frequencyResolutionReference": 1 / n,
				"recordedFrequencyResolution": float(recorded["frequencyResolution"]),
				"directRealReference": direct[k].real, "directImaginaryReference": direct[k].imag,
				"recordedDirectReal": float(recorded["directReal"]), "recordedDirectImaginary": float(recorded["directImaginary"]),
				"coefficientErrorReference": abs(tensor - direct[k]), "recordedCoefficientError": float(recorded["coefficientError"]),
				"coefficientTolerance": coefficient_tolerance, "coherentGainReference": gain,
				"recordedCoherentGain": float(recorded["coherentGain"]), "oneSidedAmplitudeReference": amplitude,
				"recordedOneSidedAmplitude": float(recorded["oneSidedAmplitude"]),
				"correctedAmplitudeReference": corrected,
				"recordedCorrectedAmplitude": float(recorded["coherentGainCorrectedAmplitude"]),
				"spectralEnergyReference": energy, "recordedSpectralEnergy": float(recorded["spectralEnergy"]),
				"isDcReference": k == 0, "recordedIsDc": recorded["isDc"],
				"isNyquistReference": n % 2 == 0 and k == n // 2, "recordedIsNyquist": recorded["isNyquist"],
				"passed": passed,
			})
	return result


def _component_threshold(values: list[float], n: int) -> float:
	return 64 * analysis.EPS * n * max(1.0, math.fsum(abs(value) for value in values))


def _amplitude_at(coefficient: complex, k: int, n: int, gain: float) -> float:
	factor = 1 if k == 0 or (n % 2 == 0 and k == n // 2) else 2
	return factor * abs(coefficient) / n / gain


def _refined_components(configs: list[dict], tables: dict[str, list[dict]]) -> list[dict]:
	samples: dict[tuple[str, str], list[dict]] = {}
	spectra: dict[tuple[str, str], list[dict]] = {}
	for row in tables["series_samples.csv.gz"]:
		samples.setdefault((row["seriesId"], row["componentId"]), []).append(row)
	for rows in samples.values(): rows.sort(key=lambda row: int(row["localIndex"]))
	for row in tables["spectra.csv.gz"]:
		spectra.setdefault((row["seriesId"], row["componentId"]), []).append(row)
	for rows in spectra.values(): rows.sort(key=lambda row: int(row["binIndex"]))
	config_by_id = {config["seriesId"]: config for config in configs}
	result = []
	for original in tables["component_metrics.csv.gz"]:
		sid, cid = original["seriesId"], original["componentId"]
		config = config_by_id[sid]; n = config["n"]
		tones = config["control"].get("tones", []) if config["control"] else []
		if not tones or not cid.startswith("periodic_"):
			applicable = bool(tones) and cid.startswith("periodic_")
			unavailable = {field: None for field in (
				"assignedBinIndex", "qualifyingLocalPeakBinIndex", "targetCoefficientMagnitude", "combinedCoefficientMagnitude",
				"targetNumericalThreshold", "combinedNumericalThreshold", "targetCoefficientNumericallyResolved",
				"combinedCoefficientNumericallyResolved", "targetAssignedBinAmplitude", "targetAmplitudeRelativeToOriginal",
				"combinedAmplitudeRelativeToOriginal", "nonTargetContributionReal", "nonTargetContributionImaginary",
				"nonTargetContributionMagnitude", "targetPhaseRadians", "combinedPhaseRadians", "phaseInterferenceRadians",
				"refinedContaminationRatio",
			)}
			unavailable.update({
				"detectionStatus": "no_periodic_target" if not tones and cid == "no_periodic_target" else "not_applicable",
				"multiComponentResolutionClassification": "not_applicable",
				"assignedBinAvailability": "not_applicable", "qualifyingPeakAvailability": "not_applicable",
				"targetAmplitudeAvailability": "not_applicable", "combinedAmplitudeAvailability": "not_applicable",
				"nonTargetContributionAvailability": "not_applicable", "phaseMeasurementAvailability": "not_applicable",
				"contaminationRatioAvailability": "not_applicable",
				"refinedUnavailableReason": "control has no periodic target" if not tones and cid == "no_periodic_target" else "measurement is not applicable to this component record",
			})
			result.append({**original, **unavailable})
			continue
		index = int(cid.removeprefix("periodic_")) - 1
		if index < 0 or index >= len(tones): raise ValueError(f"unexpected target component record: {sid}/{cid}")
		original_amplitude, frequency, _ = tones[index]
		combined_rows = spectra[(sid, "combined")]
		combined_amps = [float(row["oneSidedAmplitude"]) for row in combined_rows]
		eligible = [k for k in range(1, len(combined_amps)) if abs(k / n - frequency) <= 1 / n]
		assigned = max(eligible, key=lambda k: combined_amps[k]) if eligible else None
		peaks = analysis.local_peaks(combined_amps)
		local_eligible = [k for k in peaks if abs(k / n - frequency) <= 1 / n]
		local_peak = max(local_eligible, key=lambda k: combined_amps[k]) if local_eligible else None
		local_assignments = []
		for _, target_frequency, _ in tones:
			candidates = [k for k in peaks if abs(k / n - target_frequency) <= 1 / n]
			local_assignments.append(max(candidates, key=lambda k: combined_amps[k]) if candidates else None)
		resolution = "not_applicable"
		if len(tones) >= 2:
			ordered = sorted(k for k in local_assignments if k is not None)
			resolution = "unresolved"
			if len(ordered) == len(tones) and len(set(ordered)) == len(ordered):
				valley = min(combined_amps[ordered[0]:ordered[-1] + 1])
				resolution = "resolved" if valley <= 0.7071067811865476 * min(combined_amps[k] for k in ordered) else "unresolved"
		if assigned is None:
			result.append({**original, "assignedBinIndex": None, "qualifyingLocalPeakBinIndex": local_peak,
				"targetCoefficientMagnitude": None, "combinedCoefficientMagnitude": None, "targetNumericalThreshold": None,
				"combinedNumericalThreshold": None, "targetCoefficientNumericallyResolved": None,
				"combinedCoefficientNumericallyResolved": None, "detectionStatus": "no_assigned_bin",
				"multiComponentResolutionClassification": resolution, "targetAssignedBinAmplitude": None,
				"targetAmplitudeRelativeToOriginal": None, "combinedAmplitudeRelativeToOriginal": None,
				"nonTargetContributionReal": None, "nonTargetContributionImaginary": None,
				"nonTargetContributionMagnitude": None, "targetPhaseRadians": None, "combinedPhaseRadians": None,
				"phaseInterferenceRadians": None, "refinedContaminationRatio": None,
				"assignedBinAvailability": "unavailable", "qualifyingPeakAvailability": "available" if local_peak is not None else "unavailable",
				"targetAmplitudeAvailability": "no_assigned_bin", "combinedAmplitudeAvailability": "no_assigned_bin",
				"nonTargetContributionAvailability": "no_assigned_bin", "phaseMeasurementAvailability": "no_assigned_bin",
				"contaminationRatioAvailability": "no_assigned_bin", "refinedUnavailableReason": "no eligible positive-frequency assigned bin"})
			continue
		target_rows = spectra[(sid, cid)]
		target_coefficient = complex(float(target_rows[assigned]["tensorReal"]), float(target_rows[assigned]["tensorImaginary"]))
		combined_coefficient = complex(float(combined_rows[assigned]["tensorReal"]), float(combined_rows[assigned]["tensorImaginary"]))
		target_values = [float(row["weightedValue"]) for row in samples[(sid, cid)]]
		combined_values = [float(row["weightedValue"]) for row in samples[(sid, "combined")]]
		target_threshold = _component_threshold(target_values, n)
		combined_threshold = _component_threshold(combined_values, n)
		target_resolved = abs(target_coefficient) > target_threshold
		combined_resolved = abs(combined_coefficient) > combined_threshold
		gain = math.fsum(float(row["windowWeight"]) for row in samples[(sid, "combined")]) / n
		target_amp = _amplitude_at(target_coefficient, assigned, n, gain) if target_resolved else None
		combined_amp = _amplitude_at(combined_coefficient, assigned, n, gain) if combined_resolved else None
		non_target = combined_coefficient - target_coefficient
		both_resolved = target_resolved and combined_resolved
		target_phase = math.atan2(target_coefficient.imag, target_coefficient.real) if target_resolved else None
		combined_phase = math.atan2(combined_coefficient.imag, combined_coefficient.real) if combined_resolved else None
		phase_difference = analysis.wrapped_phase(combined_phase - target_phase) if both_resolved else None
		contamination = abs(non_target) / abs(target_coefficient) if both_resolved else None
		detection_status = "qualifying_local_peak" if local_peak is not None else "assigned_bin_without_qualifying_peak"
		unavailable_reasons = []
		if not target_resolved: unavailable_reasons.append("target coefficient is numerically unresolved")
		if not combined_resolved: unavailable_reasons.append("combined coefficient is numerically unresolved")
		result.append({
			**original, "assignedBinIndex": assigned, "qualifyingLocalPeakBinIndex": local_peak,
			"targetCoefficientMagnitude": abs(target_coefficient), "combinedCoefficientMagnitude": abs(combined_coefficient),
			"targetNumericalThreshold": target_threshold, "combinedNumericalThreshold": combined_threshold,
			"targetCoefficientNumericallyResolved": target_resolved, "combinedCoefficientNumericallyResolved": combined_resolved,
			"detectionStatus": detection_status, "multiComponentResolutionClassification": resolution,
			"targetAssignedBinAmplitude": target_amp,
			"targetAmplitudeRelativeToOriginal": None if target_amp is None else target_amp / original_amplitude,
			"combinedAmplitudeRelativeToOriginal": None if combined_amp is None else combined_amp / original_amplitude,
			"nonTargetContributionReal": non_target.real if both_resolved else None,
			"nonTargetContributionImaginary": non_target.imag if both_resolved else None,
			"nonTargetContributionMagnitude": abs(non_target) if both_resolved else None,
			"targetPhaseRadians": target_phase, "combinedPhaseRadians": combined_phase,
			"phaseInterferenceRadians": phase_difference, "refinedContaminationRatio": contamination,
			"assignedBinAvailability": "available", "qualifyingPeakAvailability": "available" if local_peak is not None else "unavailable",
			"targetAmplitudeAvailability": "available" if target_resolved else "target_coefficient_unresolved",
			"combinedAmplitudeAvailability": "available" if combined_resolved else "combined_coefficient_unresolved",
			"nonTargetContributionAvailability": "available" if both_resolved else "target_or_combined_coefficient_unresolved",
			"phaseMeasurementAvailability": "available" if both_resolved else "target_and_combined_coefficients_unresolved" if not target_resolved and not combined_resolved else "target_coefficient_unresolved" if not target_resolved else "combined_coefficient_unresolved",
			"contaminationRatioAvailability": "available" if both_resolved else "target_and_combined_coefficients_unresolved" if not target_resolved and not combined_resolved else "target_coefficient_unresolved" if not target_resolved else "combined_coefficient_unresolved",
			"refinedUnavailableReason": "; ".join(unavailable_reasons) or None,
		})
	return result


def _refined_peaks(configs: list[dict], tables: dict[str, list[dict]]) -> list[dict]:
	config_by_id = {config["seriesId"]: config for config in configs}
	by_series: dict[str, list[dict]] = {}
	for row in tables["peak_metrics.csv.gz"]: by_series.setdefault(row["seriesId"], []).append(row)
	result = []
	for sid, config in config_by_id.items():
		n = config["n"]; tones = config["control"].get("tones", []) if config["control"] else []
		combined = sorted((row for row in tables["spectra.csv.gz"] if row["seriesId"] == sid and row["componentId"] == "combined"), key=lambda row: int(row["binIndex"]))
		amplitudes = [float(row["oneSidedAmplitude"]) for row in combined]
		peaks = analysis.local_peaks(amplitudes)
		old_rows = {int(row["peakIndex"]): row for row in by_series.get(sid, [])}
		if set(old_rows) != set(peaks): raise ValueError(f"FD4 source peak inventory mismatch: {sid}")
		for peak in peaks:
			row = old_rows[peak]
			nearest = None
			if tones:
				index = min(range(len(tones)), key=lambda i: abs(peak / n - tones[i][1]))
				if abs(peak / n - tones[index][1]) <= 1 / n: nearest = f"periodic_{index + 1}"
			result.append({**row, "peakRule": "positive_frequency_strict_left_nonstrict_right", "peakAssignmentStatus": "unmatched" if nearest is None else "matched_target"})
	return result


def _expected_derived(configs: list[dict], source_tables: dict[str, list[dict]]) -> dict[str, list[dict]]:
	return {
		"spectral_reference_audit.csv.gz": _reference_audit(configs, source_tables),
		"refined_component_metrics.csv.gz": _refined_components(configs, source_tables),
		"refined_peak_metrics.csv.gz": _refined_peaks(configs, source_tables),
	}


def _validate_review_table(name: str, rows: list[dict], header: tuple[str, ...]) -> None:
	if any(set(row) != set(header) for row in rows): raise ValueError(f"FD4 corrected table row schema mismatch: {name}")
	for row_index, row in enumerate(rows):
		if any(value is None for value in row.values()): raise ValueError(f"FD4 malformed corrected table row: {name}/{row_index}")
		for field, value in row.items():
			if value == analysis.NULL:
				nullable = (field in REFINED_NULLABLE) if name == "refined_component_metrics.csv.gz" else field in analysis.NULLABLE_FIELDS["peak_metrics.csv.gz"] if name == "refined_peak_metrics.csv.gz" else False
				if not nullable: raise ValueError(f"FD4 unexpected unavailable corrected field: {name}/{field}")
				continue
			if name == "spectral_reference_audit.csv.gz" and field in SPECTRAL_AUDIT_INTEGER or name == "refined_component_metrics.csv.gz" and field in REFINED_INTEGER:
				try: parsed = int(value)
				except ValueError as error: raise ValueError(f"FD4 corrected integer contract mismatch: {name}/{field}") from error
				if str(parsed) != value: raise ValueError(f"FD4 corrected noncanonical integer: {name}/{field}")
			elif name == "spectral_reference_audit.csv.gz" and field in SPECTRAL_AUDIT_NUMERIC or name == "refined_component_metrics.csv.gz" and field in REFINED_NUMERIC:
				try: parsed = float(value)
				except ValueError as error: raise ValueError(f"FD4 corrected numeric contract mismatch: {name}/{field}") from error
				if not math.isfinite(parsed): raise ValueError(f"FD4 non-finite corrected numeric field: {name}/{field}")
			if name == "spectral_reference_audit.csv.gz" and field in {"isDcReference", "recordedIsDc", "isNyquistReference", "recordedIsNyquist", "passed"} and value not in ("true", "false"):
				raise ValueError(f"FD4 corrected boolean contract mismatch: {name}/{field}")
			if name == "refined_component_metrics.csv.gz":
				if field in REFINED_BOOLEAN and value not in ("true", "false"):
					raise ValueError(f"FD4 corrected boolean contract mismatch: {name}/{field}")
				if field in REFINED_CATEGORIES and value not in REFINED_CATEGORIES[field]:
					raise ValueError(f"FD4 corrected categorical contract mismatch: {name}/{field}")
			if name == "refined_peak_metrics.csv.gz":
				if field in analysis.INTEGER_FIELDS["peak_metrics.csv.gz"]:
					try: parsed = int(value)
					except ValueError as error: raise ValueError(f"FD4 corrected peak integer contract mismatch: {field}") from error
					if str(parsed) != value: raise ValueError(f"FD4 corrected noncanonical peak integer: {field}")
				elif field in analysis.NUMERIC_FIELDS["peak_metrics.csv.gz"]:
					try: parsed = float(value)
					except ValueError as error: raise ValueError(f"FD4 corrected peak numeric contract mismatch: {field}") from error
					if not math.isfinite(parsed): raise ValueError(f"FD4 non-finite corrected peak numeric field: {field}")
				if field == "unmatched" and value not in ("true", "false"): raise ValueError(f"FD4 peak boolean contract mismatch: {field}")
				if field == "peakRule" and value != "positive_frequency_strict_left_nonstrict_right": raise ValueError("FD4 peak-rule contract mismatch")
				if field == "peakAssignmentStatus" and value not in {"matched_target", "unmatched"}: raise ValueError("FD4 peak-assignment category mismatch")
			if not value: raise ValueError(f"FD4 empty corrected field: {name}/{field}")


def _format_rows(header: tuple[str, ...], rows: list[dict]) -> list[dict]:
	return [{field: analysis.fmt(row.get(field)) for field in header} for row in rows]


def _source_record(source: Path, manifest_name: str, verify_result: dict) -> dict:
	manifest = json.loads((source / manifest_name).read_text(encoding="utf-8"))
	report = manifest["identityMaterial"]["report"]
	return {
		"packagePath": str(source.relative_to(ROOT)).replace("\\", "/"),
		"analysisIdentity": verify_result["analysisIdentity"],
		"manifestSha256": verify_result["manifestSha256"],
		"report": report,
		"primaryConfigurationCount": verify_result["primaryConfigurationCount"],
		"componentEvaluationCount": verify_result["componentEvaluationCount"],
		"tensorSpaceForwardEvaluationCount": verify_result["tensorSpaceForwardEvaluationCount"],
	}


def verify_sources() -> dict:
	primary = analysis.verify_package(PRIMARY_SOURCE)
	supplement = analysis.verify_long_period_supplement(SUPPLEMENT_SOURCE)
	if (primary["analysisIdentity"], primary["manifestSha256"]) != (ORIGINAL_PRIMARY_IDENTITY, ORIGINAL_PRIMARY_MANIFEST_SHA256):
		raise ValueError("FD4 preserved primary source package pin mismatch")
	if (supplement["analysisIdentity"], supplement["manifestSha256"]) != (ORIGINAL_SUPPLEMENT_IDENTITY, ORIGINAL_SUPPLEMENT_MANIFEST_SHA256):
		raise ValueError("FD4 preserved supplemental source package pin mismatch")
	return {"primary": primary, "supplement": supplement}


def _assert_manifest_pin(manifest: dict, raw_manifest: bytes, identity: str, manifest_sha256: str, label: str) -> None:
	if manifest.get("analysisIdentity") != identity:
		raise ValueError(f"FD4 accepted {label} identity mismatch")
	if analysis.sha256(raw_manifest) != manifest_sha256:
		raise ValueError(f"FD4 accepted {label} manifest digest mismatch")


def _accepted_manifest(package: Path, identity: str, manifest_sha256: str, label: str) -> dict:
	path = package / MANIFEST_NAME
	raw = path.read_bytes()
	manifest = json.loads(raw.decode("utf-8"), parse_constant=lambda value: (_ for _ in ()).throw(ValueError(f"invalid JSON numeric constant {value}")))
	if not isinstance(manifest, dict):
		raise ValueError(f"FD4 accepted {label} manifest must be an object")
	analysis.finite_tree(manifest)
	_assert_manifest_pin(manifest, raw, identity, manifest_sha256, label)
	return manifest


def _require_exact_path(actual: Path | str | None, expected: Path, label: str) -> None:
	if actual is None or Path(actual).resolve() != expected.resolve():
		raise ValueError(f"FD4 accepted {label} requires the exact repository report path")


def _verify_report_record(manifest: dict, package: Path, path: str, sha256: str, byte_count: int, label: str) -> bytes:
	material = manifest.get("identityMaterial")
	if not isinstance(material, dict):
		raise ValueError(f"FD4 accepted {label} identity material is missing")
	report = material.get("report")
	expected = {"path": path, "sha256": sha256, "bytes": byte_count, "packageCopy": Path(path).name}
	if report != expected:
		raise ValueError(f"FD4 accepted {label} report record mismatch")
	report_bytes = (package / report["packageCopy"]).read_bytes()
	if (analysis.sha256(report_bytes), len(report_bytes)) != (sha256, byte_count):
		raise ValueError(f"FD4 accepted {label} report digest or byte count mismatch")
	return report_bytes


def _require_accepted_pair(primary_identity: str, supplement_identity: str,
						   primary_source_identity: str, primary_source_sha256: str,
						   supplement_source_identity: str, supplement_source_sha256: str,
						   supplement_base_identity: str, supplement_base_sha256: str) -> None:
	actual = (primary_identity, supplement_identity, primary_source_identity, primary_source_sha256,
			  supplement_source_identity, supplement_source_sha256, supplement_base_identity, supplement_base_sha256)
	expected = (ACCEPTED_PRIMARY_IDENTITY, ACCEPTED_SUPPLEMENT_IDENTITY, ORIGINAL_PRIMARY_IDENTITY,
			   ORIGINAL_PRIMARY_MANIFEST_SHA256, ORIGINAL_SUPPLEMENT_IDENTITY, ORIGINAL_SUPPLEMENT_MANIFEST_SHA256,
			   ORIGINAL_PRIMARY_IDENTITY, ORIGINAL_PRIMARY_MANIFEST_SHA256)
	if actual != expected:
		raise ValueError("FD4 accepted primary/supplemental package pairing mismatch")


def _verify_original_source_history(package: Path, identity: str, manifest_sha256: str, report_path: str,
								report_sha256: str, report_bytes: int, label: str) -> dict:
	manifest_path = package / ("analysis_manifest.v1.json" if package == PRIMARY_SOURCE else "supplement_manifest.v1.json")
	raw = manifest_path.read_bytes()
	manifest = json.loads(raw.decode("utf-8"), parse_constant=lambda value: (_ for _ in ()).throw(ValueError(f"invalid JSON numeric constant {value}")))
	analysis.finite_tree(manifest)
	_assert_manifest_pin(manifest, raw, identity, manifest_sha256, label)
	material = manifest.get("identityMaterial")
	if not isinstance(material, dict) or material.get("implementationProvenance", {}).get("revision") != HISTORICAL_PRIMARY_IMPLEMENTATION_REVISION:
		raise ValueError(f"FD4 historical {label} implementation revision mismatch")
	report_data = _verify_report_record(manifest, package, report_path, report_sha256, report_bytes, label)
	repository_report = ROOT / Path(*report_path.split("/"))
	if repository_report.read_bytes() != report_data:
		raise ValueError(f"FD4 historical {label} repository report association mismatch")
	return {"analysisIdentity": identity, "manifestSha256": manifest_sha256,
			"implementationRevision": HISTORICAL_PRIMARY_IMPLEMENTATION_REVISION,
			"reportPath": report_path, "reportSha256": report_sha256, "reportBytes": report_bytes,
			"packageIntegrity": "passed", "reportAssociated": True}


def _validate_corrected_pair(primary_manifest: dict, supplement_manifest: dict) -> None:
	primary_material = primary_manifest.get("identityMaterial")
	supplement_material = supplement_manifest.get("identityMaterial")
	if not isinstance(primary_material, dict) or not isinstance(supplement_material, dict):
		raise ValueError("FD4 accepted primary/supplemental package pairing mismatch")
	primary_source = primary_material.get("sourcePackage")
	supplement_source = supplement_material.get("sourcePackage")
	if not isinstance(primary_source, dict) or not isinstance(supplement_source, dict):
		raise ValueError("FD4 accepted primary/supplemental package pairing mismatch")
	_require_accepted_pair(
		primary_manifest.get("analysisIdentity"), supplement_manifest.get("analysisIdentity"),
		primary_source.get("analysisIdentity"), primary_source.get("manifestSha256"),
		supplement_source.get("analysisIdentity"), supplement_source.get("manifestSha256"),
		supplement_source.get("baseIdentity"), supplement_source.get("baseManifestSha256"),
	)


def verify_accepted(primary_package: Path = PRIMARY_OUTPUT, supplement_package: Path = SUPPLEMENT_OUTPUT,
					accepted_complete: bool = False, primary_report_copy: Path | None = None,
					supplement_report_copy: Path | None = None) -> dict:
	primary_manifest = _accepted_manifest(primary_package, ACCEPTED_PRIMARY_IDENTITY, ACCEPTED_PRIMARY_MANIFEST_SHA256, "primary")
	supplement_manifest = _accepted_manifest(supplement_package, ACCEPTED_SUPPLEMENT_IDENTITY, ACCEPTED_SUPPLEMENT_MANIFEST_SHA256, "supplement")
	_validate_corrected_pair(primary_manifest, supplement_manifest)
	primary_report_bytes = _verify_report_record(primary_manifest, primary_package, ACCEPTED_PRIMARY_REPORT_PATH,
													 ACCEPTED_PRIMARY_REPORT_SHA256, ACCEPTED_PRIMARY_REPORT_BYTES, "primary")
	supplement_report_bytes = _verify_report_record(supplement_manifest, supplement_package, ACCEPTED_SUPPLEMENT_REPORT_PATH,
														 ACCEPTED_SUPPLEMENT_REPORT_SHA256, ACCEPTED_SUPPLEMENT_REPORT_BYTES, "supplement")
	for manifest in (primary_manifest, supplement_manifest):
		provenance = manifest.get("identityMaterial", {}).get("implementationProvenance")
		if not isinstance(provenance, dict) or provenance.get("revision") != HISTORICAL_CORRECTION_IMPLEMENTATION_REVISION:
			raise ValueError("FD4 accepted correction implementation revision mismatch")
		expected_provenance = implementation_provenance(HISTORICAL_CORRECTION_IMPLEMENTATION_REVISION, verify_working_tree=False)
		if provenance != expected_provenance:
			raise ValueError("FD4 accepted correction historical Git-object provenance mismatch")
	if accepted_complete:
		primary_report_copy = primary_report_copy or PRIMARY_REPORT
		supplement_report_copy = supplement_report_copy or SUPPLEMENT_REPORT
		_require_exact_path(primary_report_copy, PRIMARY_REPORT, "primary")
		_require_exact_path(supplement_report_copy, SUPPLEMENT_REPORT, "supplement")
		if primary_report_copy.read_bytes() != primary_report_bytes or supplement_report_copy.read_bytes() != supplement_report_bytes:
			raise ValueError("FD4 accepted-complete exact repository report bytes mismatch")
	elif primary_report_copy is not None or supplement_report_copy is not None:
		raise ValueError("FD4 package-only verification does not take repository report copies")

	sources = verify_sources()
	original_primary = _verify_original_source_history(
		PRIMARY_SOURCE, ORIGINAL_PRIMARY_IDENTITY, ORIGINAL_PRIMARY_MANIFEST_SHA256,
		ORIGINAL_PRIMARY_REPORT_PATH, ORIGINAL_PRIMARY_REPORT_SHA256, ORIGINAL_PRIMARY_REPORT_BYTES, "primary source",
	)
	original_supplement = _verify_original_source_history(
		SUPPLEMENT_SOURCE, ORIGINAL_SUPPLEMENT_IDENTITY, ORIGINAL_SUPPLEMENT_MANIFEST_SHA256,
		ORIGINAL_SUPPLEMENT_REPORT_PATH, ORIGINAL_SUPPLEMENT_REPORT_SHA256, ORIGINAL_SUPPLEMENT_REPORT_BYTES, "supplement source",
	)
	primary = verify_overlay(primary_package, report_copy=primary_report_copy,
							 verify_repository_report=accepted_complete, verified_sources=sources)
	supplement = verify_overlay(supplement_package, True, report_copy=supplement_report_copy,
								 verify_repository_report=accepted_complete, verified_sources=sources)
	if (primary["analysisIdentity"], primary["manifestSha256"]) != (ACCEPTED_PRIMARY_IDENTITY, ACCEPTED_PRIMARY_MANIFEST_SHA256):
		raise ValueError("FD4 accepted primary verification result pin mismatch")
	if (supplement["analysisIdentity"], supplement["manifestSha256"]) != (ACCEPTED_SUPPLEMENT_IDENTITY, ACCEPTED_SUPPLEMENT_MANIFEST_SHA256):
		raise ValueError("FD4 accepted supplement verification result pin mismatch")
	return {
		"accepted": True,
		"acceptedComplete": accepted_complete,
		"verificationMode": "accepted-complete" if accepted_complete else "package-only",
		"candidateStatusFieldsPreserved": True,
		"primary": primary,
		"supplement": supplement,
		"originalPrimary": original_primary,
		"originalSupplement": original_supplement,
		"originalEvidencePreserved": True,
		"historicalPrimaryImplementationRevision": HISTORICAL_PRIMARY_IMPLEMENTATION_REVISION,
		"historicalCorrectionImplementationRevision": HISTORICAL_CORRECTION_IMPLEMENTATION_REVISION,
		"prerequisiteVerification": "FD1/FD2/CP2.4 accepted pins verified as recorded evidence without rerunning; accepted FD3 packages freshly verified as prerequisites",
	}


def _svg_target_comparison(title: str, groups: list[tuple[str, list[tuple[str, float | None]]]]) -> bytes:
	colors = ("#32688e", "#e07a5f", "#3d9970", "#735da5")
	values = [value for _, points in groups for _, value in points if value is not None]
	if not values: raise ValueError(f"FD4 target comparison has no available values: {title}")
	ymin, ymax = min(0.0, min(values)), max(values)
	if ymin == ymax: ymax = ymin + 1
	padding = (ymax - ymin) * .08; ymin -= padding; ymax += padding
	width, height = 1160, 620; left, right, top, bottom = 105, 50, 105, 100
	def sx(index: int, count_local: int) -> float:
		return left + (index + .5) / max(1, count_local) * (width - left - right)
	def sy(value: float) -> float:
		return height - bottom - (value - ymin) / (ymax - ymin) * (height - top - bottom)
	def esc(text: str) -> str:
		return text.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")
	items = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}">', f"<title>{esc(title)}</title>", f'<text x="{left}" y="38" font-size="23">{esc(title)}</text>', '<text x="105" y="66" font-size="12">Coherent-gain-corrected assigned-bin amplitude relative to designated input amplitude; target and combined are separate.</text>']
	items.extend([f'<line x1="{left}" y1="{height-bottom}" x2="{width-right}" y2="{height-bottom}" stroke="#222"/>', f'<line x1="{left}" y1="{top}" x2="{left}" y2="{height-bottom}" stroke="#222"/>'])
	for tick in range(5):
		y = ymin + (ymax - ymin) * tick / 4
		items.extend([f'<line x1="{left}" y1="{sy(y):.2f}" x2="{width-right}" y2="{sy(y):.2f}" stroke="#ddd"/>', f'<text x="{left-65}" y="{sy(y)+4:.2f}" font-size="11">{y:.4g}</text>'])
	legend = []
	for index, (name, series) in enumerate(groups):
		color = colors[index % len(colors)]
		pts = [(sx(j, len(series)), sy(value)) for j, (_, value) in enumerate(series) if value is not None]
		if len(pts) > 1:
			items.append(f'<polyline points="{" ".join(f"{x:.2f},{y:.2f}" for x,y in pts)}" fill="none" stroke="{color}" stroke-width="2"/>')
		for x, y in pts: items.append(f'<circle cx="{x:.2f}" cy="{y:.2f}" r="4" fill="{color}"/>')
		legend.append((name, color))
		for j, (label, value) in enumerate(series):
			items.append(f'<text x="{sx(j,len(series))-30:.2f}" y="{height-bottom+24}" font-size="10">{esc(label)}</text>')
	for index, (label, color) in enumerate(legend):
		y = 84 + index * 17
		items.extend([f'<line x1="{width-300}" y1="{y}" x2="{width-280}" y2="{y}" stroke="{color}" stroke-width="2"/>', f'<text x="{width-274}" y="{y+4}" font-size="11">{esc(label)}</text>'])
	items.extend([f'<text x="{width/2-120}" y="{height-25}" font-size="14">Frozen configuration order</text>', f'<text x="18" y="{height/2}" font-size="14" transform="rotate(-90 18 {height/2})">Amplitude ratio</text>', "</svg>"])
	return ("\n".join(items) + "\n").encode("utf-8")


def _primary_chart(refined: list[dict]) -> bytes:
	methods = ("identity", "trailing_ma2", "trailing_ma3", "trailing_ma5")
	target_points = []; combined_points = []
	for method in methods:
		sid = f"A01-{method}-raw-rectangular"
		row = next(item for item in refined if item["seriesId"] == sid and item["componentId"] == "periodic_1")
		target_points.append((method, row["targetAmplitudeRelativeToOriginal"]))
		combined_points.append((method, row["combinedAmplitudeRelativeToOriginal"]))
	return _svg_target_comparison("A01 smoothing: target preservation vs combined signal", [("target component", target_points), ("combined signal", combined_points)])


def _supplement_chart(refined: list[dict]) -> bytes:
	configs = analysis.long_period_supplement_catalog()
	series = []
	labels = ("raw", "OLS", "MA-5 + OLS", "OLS + Hann")
	for control_id in ("A09", "A09b"):
		control_configs = [item for item in configs if item["controlId"] == control_id]
		for metric_name, field in (("target component", "targetAmplitudeRelativeToOriginal"), ("combined signal", "combinedAmplitudeRelativeToOriginal")):
			points = []
			for index, config in enumerate(control_configs):
				row = next(item for item in refined if item["seriesId"] == config["seriesId"] and item["componentId"] == "periodic_1")
				points.append((labels[index], row[field]))
			series.append((f"{control_id} {metric_name}", points))
	return _svg_target_comparison("A09/A09b partial-cycle: target component vs combined signal", series)


def _write_report(path: Path, source: dict, stats: dict, refined: list[dict], supplement: bool) -> bytes:
	if supplement:
		result = [
			"# Aetherion FD4 — Long-Period Final-Review Corrections R2", "",
			"**Status:** Corrected evidence candidate for architectural review; not FD4 acceptance.",
			f"**Frozen correction definitions:** `{PROTOCOL_REVISION}` (blob `{PROTOCOL_BLOB}`).",
			f"**Preserved supplement:** `{source['analysisIdentity']}`; manifest SHA-256 `{source['manifestSha256']}`.",
			f"**Base FD4 package:** `{source['baseIdentity']}`; manifest SHA-256 `{source['baseManifestSha256']}`.",
			f"**Inventory:** {stats['configurationCount']} configurations; {stats['tensorSpaceEvaluationCount']} existing TensorSpace evaluations; {stats['spectralAuditRowCount']} independently reconciled spectral rows.",
			"", "## A09/A09b: target preservation and combined-signal interference", "",
			"The retained V1 amplitude-retention value is the coherent-gain-corrected combined-signal amplitude at the assigned bin divided by the original designated amplitude. It is not target-only retention. The additional target-component ratio is computed from that component's verified complex coefficient at the same assigned bin. The non-target complex contribution is `Xcombined − Xtarget`; its magnitude and ratio are available only when target and combined coefficients exceed their scale-aware numerical thresholds. Assigned-bin values differ from direct-frequency values at the exact physical frequency.",
			"No original derived measurement was changed; the refined target/interference fields are additive. All original sample, spectrum, fit, measurement, and provenance tables are copied byte-for-byte from the preserved supplement.",
			"",
		]
		configs = analysis.long_period_supplement_catalog()
		for control_id in ("A09", "A09b"):
			result.append(f"### {control_id}")
			for config in (item for item in configs if item["controlId"] == control_id):
				row = next(item for item in refined if item["seriesId"] == config["seriesId"] and item["componentId"] == "periodic_1")
				def show(field: str) -> str:
					value = row[field]
					return "unavailable" if value is None else format(float(value), ".8g")
				result.append(f"- `{config['method']}/{config['treatment']}/{config['window']}`: target-component/original amplitude `{show('targetAmplitudeRelativeToOriginal')}`; combined-signal/original amplitude `{show('combinedAmplitudeRelativeToOriginal')}`; assigned-bin `{row['assignedBinIndex']}`; qualifying local peak `{row['qualifyingLocalPeakBinIndex']}`; target/combined status `{row['targetAmplitudeAvailability']}` / `{row['combinedAmplitudeAvailability']}`; non-target contamination ratio `{show('refinedContaminationRatio')}`; phase interference `{show('phaseInterferenceRadians')}`.")
		result.extend([
			"", "The A09/A09b comparisons are finite partial-cycle observations, not exact recovery of the original physical amplitude. A lower contamination ratio or cleaner spectrum is not necessarily a more faithful reconstruction: target attenuation and interference are distinct effects. Local OLS remains a window-fitted description, not a claim that the true underlying trend is linear.",
			"", "## Verification and limits", "",
			f"The preserved eight-configuration, 48-evaluation supplement is copied byte-for-byte for original tables. {stats['spectralAuditPassedCount']}/{stats['spectralAuditRowCount']} recorded spectral rows passed independent reconciliation from the source samples; no TensorSpace calls or new FFT measurements were made. Source protocol, package, report, and historical implementation objects are pinned. The corrected chart plots target-component and combined-signal ratios separately.",
			"", "The results remain synthetic and descriptive. They do not authorize frequency selection, reconstruction, forecasting, market conclusions, FD4 acceptance, or FD5 implementation.", "",
		])
	else:
		result = [
			"# Aetherion FD4 — Mixed and Irregular Signal Analysis R2 Final-Review Corrections", "",
			"**Status:** Corrected evidence candidate for architectural review; not FD4 acceptance.",
			f"**Frozen correction definitions:** `{PROTOCOL_REVISION}` (blob `{PROTOCOL_BLOB}`).",
			f"**Preserved primary package:** `{source['analysisIdentity']}`; manifest SHA-256 `{source['manifestSha256']}`.",
			f"**Inventory:** {stats['configurationCount']} configurations; {stats['tensorSpaceEvaluationCount']} existing TensorSpace evaluations; {stats['spectralAuditRowCount']} independently reconciled spectral rows.",
			"", "## Spectral reference audit", "",
			"Every recorded spectral row is independently checked against the weighted sample operands: direct real/imaginary coefficient, recorded coefficient error, window-derived coherent gain, raw and corrected one-sided amplitudes, frequency and resolution, FFT length/bin, DC/Nyquist classification, and raw spectral energy. The direct DFT is a research reference; no additional TensorSpace execution occurred. Original source tables remain byte-identical.",
			"", "## Detection and availability", "",
			"V1 `detected` values, assigned-bin amplitudes, local-peak definitions, unmatched-peak counts, and valley-resolution outcomes remain unchanged. V1 detection means only that an assigned positive-frequency bin has amplitude greater than zero; it is not evidence that a local spectral peak qualifies. The added refined records separately identify the assigned bin, qualifying local maximum, numerical resolution of target and combined coefficients, and multi-component resolution classification. Numerical availability uses `64·2⁻⁵²·N·max(1,Σ|z|)` on each corresponding weighted input. No detection outcome is an acceptance requirement.",
			"", "## A01 smoothing: target preservation vs mixed-signal amplitude", "",
			"V1 amplitude retention is the combined-signal coherent-gain-corrected assigned-bin amplitude divided by the original designated amplitude; it includes interference and is not target-only preservation. The separate target ratio uses the target component's verified complex coefficient at that same assigned bin. For off-bin controls, assigned-bin amplitude is distinct from the direct-frequency coefficient/amplitude at the exact physical frequency.",
			"No original derived measurement was changed; target-only preservation, threshold-aware availability, and complex non-target contribution are additional fields. Every original source table is copied byte-for-byte.",
		]
		methods = ("identity", "trailing_ma2", "trailing_ma3", "trailing_ma5")
		for method in methods:
			row = next(item for item in refined if item["seriesId"] == f"A01-{method}-raw-rectangular" and item["componentId"] == "periodic_1")
			def show(field: str) -> str:
				value = row[field]
				return "unavailable" if value is None else format(float(value), ".8g")
			result.append(f"- `{method}`: target-component/original amplitude `{show('targetAmplitudeRelativeToOriginal')}`; combined-signal/original amplitude `{show('combinedAmplitudeRelativeToOriginal')}`; assigned bin `{row['assignedBinIndex']}`, qualifying local peak `{row['qualifyingLocalPeakBinIndex']}`.")
		result.extend([
			"", "A cleaner spectrum is not necessarily a more faithful reconstruction: target attenuation, non-target complex interference, and peak shape are separate. Target-component assigned-bin amplitude is a finite-window measurement, not exact recovery of the underlying physical amplitude for off-bin or partial-cycle controls.",
			"", "## Scope and verification", "",
			f"The preserved primary evidence remains {stats['configurationCount']} configurations, 1,079 historical TensorSpace evaluations, and eight charts. {stats['spectralAuditPassedCount']}/{stats['spectralAuditRowCount']} spectral rows, all descriptive component records, and the complete local-peak inventories were independently reconciled. The corrected A01 chart separates transformed-target and combined-signal amplitude ratios; all unaffected charts and source tables remain byte-identical.",
			"", "Evidence is limited to the frozen deterministic controls and selected accepted fixture windows. No new experiments, TensorSpace executions, forecasting, real-market analysis, reconstruction pipeline, method ranking, FD4 acceptance, or FD5 implementation are included.", "",
		])
	return "\n".join(result).encode("utf-8")


def _package_contract(supplement: bool) -> tuple[Path, Path, Path, str, str, dict, list[dict], str]:
	if supplement:
		return SUPPLEMENT_SOURCE, SUPPLEMENT_OUTPUT, SUPPLEMENT_REPORT, SUPPLEMENT_SCHEMA, "supplement_manifest.v1.json", analysis.verify_long_period_supplement, analysis.long_period_supplement_catalog(), "long_period_detrending.svg"
	return PRIMARY_SOURCE, PRIMARY_OUTPUT, PRIMARY_REPORT, PRIMARY_SCHEMA, "analysis_manifest.v1.json", analysis.verify_package, analysis.config_catalog(), "smoothing_mixed_components.svg"


def _make_overlay(supplement: bool) -> dict:
	source_dir, output, report_path, schema, source_manifest_name, _, configs, changed_chart = _package_contract(supplement)
	if output.exists(): raise ValueError(f"refusing to overwrite existing corrected evidence package: {output}")
	verified = verify_sources()
	source_result = verified["supplement" if supplement else "primary"]
	source = _source_record(source_dir, source_manifest_name, source_result)
	if supplement:
		primary_source = _source_record(PRIMARY_SOURCE, "analysis_manifest.v1.json", verified["primary"])
		source["baseIdentity"] = primary_source["analysisIdentity"]
		source["baseManifestSha256"] = primary_source["manifestSha256"]
	source_tables = _read_tables(source_dir)
	derived = _expected_derived(configs, source_tables)
	if any(not row["passed"] for row in derived["spectral_reference_audit.csv.gz"]): raise ValueError("FD4 source spectral reference audit failed before package publication")
	output.mkdir(parents=True)
	for name in analysis.TABLE_HEADERS:
		(output / name).write_bytes((source_dir / name).read_bytes())
	for name in derived:
		header = {"spectral_reference_audit.csv.gz": SPECTRAL_AUDIT_HEADER, "refined_component_metrics.csv.gz": REFINED_COMPONENT_HEADER, "refined_peak_metrics.csv.gz": REFINED_PEAK_HEADER}[name]
		analysis.write_table(output / name, header, derived[name])
	for name in (analysis.SUPPLEMENT_CHART_SOURCES if supplement else analysis.CHART_SOURCES):
		if name == changed_chart:
			content = _supplement_chart(derived["refined_component_metrics.csv.gz"]) if supplement else _primary_chart(derived["refined_component_metrics.csv.gz"])
			(output / name).write_bytes(content)
		else:
			(output / name).write_bytes((source_dir / name).read_bytes())
	stats = {
		"configurationCount": len(configs),
		"tensorSpaceEvaluationCount": source_result["tensorSpaceForwardEvaluationCount"],
		"spectralAuditRowCount": len(derived["spectral_reference_audit.csv.gz"]),
		"spectralAuditPassedCount": sum(row["passed"] for row in derived["spectral_reference_audit.csv.gz"]),
		"componentRecordCount": len(derived["refined_component_metrics.csv.gz"]),
		"peakRecordCount": len(derived["refined_peak_metrics.csv.gz"]),
	}
	report_source = dict(source)
	if supplement:
		report_source["baseIdentity"] = source["baseIdentity"]
		report_source["baseManifestSha256"] = source["baseManifestSha256"]
	report_bytes = _write_report(report_path, report_source, stats, derived["refined_component_metrics.csv.gz"], supplement)
	report_path.parent.mkdir(parents=True, exist_ok=True)
	report_path.write_bytes(report_bytes)
	(output / report_path.name).write_bytes(report_bytes)
	implementation = implementation_provenance()
	base_manifest = json.loads((source_dir / source_manifest_name).read_text(encoding="utf-8"))
	table_records = []
	for name in analysis.TABLE_HEADERS:
		record = dict(next(item for item in base_manifest["identityMaterial"]["tables"] if item["path"] == name))
		table_records.append(record)
	for name in derived:
		rows, header = analysis.read_table(output / name)
		table_records.append(analysis.file_record(output / name) | {"path": name, "contentSha256": analysis.sha256(__import__("gzip").decompress((output / name).read_bytes())), "contentBytes": len(__import__("gzip").decompress((output / name).read_bytes())), "rowCount": len(rows), "header": header})
	chart_records = []
	old_charts = {record["path"]: record for record in base_manifest["identityMaterial"]["charts"]}
	for chart_name in (analysis.SUPPLEMENT_CHART_SOURCES if supplement else analysis.CHART_SOURCES):
		data = (output / chart_name).read_bytes()
		sources = ["refined_component_metrics.csv.gz"] if chart_name == changed_chart else old_charts[chart_name]["sources"]
		chart_records.append({"path": chart_name, "sha256": analysis.sha256(data), "bytes": len(data), "sources": sources})
	material = {
		"schema": "aetherion.a2.fd4.final-review-correction-manifest.v1",
		"analysisIdentitySchema": schema,
		"candidateStatus": "corrected-candidate-awaiting-architectural-review",
		"frozenCorrectionExpectations": verify_protocol(),
		"sourcePackage": source,
		"frozenSourceExpectations": {"primary": {"revision": analysis.EXPECTATIONS_REVISION, "blob": analysis.EXPECTATIONS_BLOB}, "supplement": {"revision": analysis.SUPPLEMENT_EXPECTATIONS_REVISION, "blob": analysis.SUPPLEMENT_EXPECTATIONS_BLOB}},
		"implementationProvenance": implementation,
		"inventory": stats,
		"tables": table_records,
		"charts": chart_records,
		"report": {"path": str(report_path.relative_to(ROOT)).replace("\\", "/"), "sha256": analysis.sha256(report_bytes), "bytes": len(report_bytes), "packageCopy": report_path.name},
	}
	identity = f"{schema}:{analysis.sha256(analysis.canonical_json(material))}"
	manifest = {**material, "identityMaterial": material, "analysisIdentity": identity, "verificationMode": "independent derivation and read-only reconciliation of preserved FD4 measurements"}
	(output / MANIFEST_NAME).write_text(json.dumps(manifest, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False) + "\n", encoding="utf-8", newline="\n")
	return verify_overlay(output, supplement)


def build() -> dict:
	return {"primary": _make_overlay(False), "supplement": _make_overlay(True)}


def _verify_overlay_artifacts(package: Path, supplement: bool, material: dict) -> dict:
	source_dir = SUPPLEMENT_SOURCE if supplement else PRIMARY_SOURCE
	source_manifest_name = "supplement_manifest.v1.json" if supplement else "analysis_manifest.v1.json"
	configs = analysis.long_period_supplement_catalog() if supplement else analysis.config_catalog()
	source_tables = _read_tables(source_dir)
	expected_derived = _expected_derived(configs, source_tables)
	base_table_names = set(analysis.TABLE_HEADERS)
	new_table_names = set(expected_derived)
	table_records = material.get("tables")
	if not isinstance(table_records, list):
		raise ValueError("FD4 corrected table record inventory mismatch")
	required_record_fields = {"path", "sha256", "bytes", "contentSha256", "contentBytes", "rowCount", "header"}
	if any(not isinstance(record, dict) or set(record) != required_record_fields for record in table_records):
		raise ValueError("FD4 corrected malformed table artifact record")
	if len({record["path"] for record in table_records}) != len(table_records):
		raise ValueError("FD4 corrected duplicate table artifact record")
	if len(table_records) != len(base_table_names | new_table_names) or {record["path"] for record in table_records} != base_table_names | new_table_names:
		raise ValueError("FD4 corrected unexpected table artifact")
	table_map = {record["path"]: record for record in table_records}
	source_manifest_name = "supplement_manifest.v1.json" if supplement else "analysis_manifest.v1.json"
	source_manifest = json.loads((source_dir / source_manifest_name).read_text(encoding="utf-8"))
	source_table_records = {record["path"]: record for record in source_manifest["identityMaterial"]["tables"]}
	for name in analysis.TABLE_HEADERS:
		if table_map[name] != source_table_records[name]:
			raise ValueError(f"FD4 corrected source table record differs from preserved manifest: {name}")
		if (package / name).read_bytes() != (source_dir / name).read_bytes():
			raise ValueError(f"FD4 corrected source table is not byte-identical: {name}")
	for name, rows_expected in expected_derived.items():
		path = package / name; rows, header = analysis.read_table(path); record = table_map[name]
		header_expected = {"spectral_reference_audit.csv.gz": SPECTRAL_AUDIT_HEADER, "refined_component_metrics.csv.gz": REFINED_COMPONENT_HEADER, "refined_peak_metrics.csv.gz": REFINED_PEAK_HEADER}[name]
		if tuple(header) != header_expected or len(rows) != len(rows_expected) or len(rows) != record["rowCount"]:
			raise ValueError(f"FD4 corrected derived-table schema/inventory mismatch: {name}")
		_validate_review_table(name, rows, header_expected)
		if rows != _format_rows(header_expected, rows_expected):
			raise ValueError(f"FD4 corrected derived measurement mismatch: {name}")
		raw = path.read_bytes(); decoded = gzip.decompress(raw)
		if (analysis.sha256(raw), len(raw), analysis.sha256(decoded), len(decoded), header) != (record["sha256"], record["bytes"], record["contentSha256"], record["contentBytes"], record["header"]):
			raise ValueError(f"FD4 corrected raw/decoded table digest mismatch: {name}")
		keys = {"spectral_reference_audit.csv.gz": ("seriesId", "componentId", "binIndex"), "refined_component_metrics.csv.gz": ("seriesId", "componentId"), "refined_peak_metrics.csv.gz": ("seriesId", "peakIndex")}[name]
		observed = [tuple(row[key] for key in keys) for row in rows]
		if len(observed) != len(set(observed)): raise ValueError(f"FD4 corrected duplicate primary key: {name}")
		if name == "spectral_reference_audit.csv.gz" and any(row["passed"] != "true" for row in rows): raise ValueError("FD4 corrected spectral audit contains a failed reference")
	return {"expectedDerived": expected_derived, "tableMap": table_map}


def verify_overlay(package: Path, supplement: bool = False, report_copy: Path | None = None,
				   verify_repository_report: bool = True, verified_sources: dict | None = None) -> dict:
	verified = verified_sources or verify_sources()
	source_result = verified["supplement" if supplement else "primary"]
	source_dir, _, default_report, schema, source_manifest_name, _, configs, changed_chart = _package_contract(supplement)
	manifest_path = package / MANIFEST_NAME
	manifest = json.loads(manifest_path.read_text(encoding="utf-8")); analysis.finite_tree(manifest)
	material = manifest.get("identityMaterial")
	if not isinstance(material, dict) or manifest.get("analysisIdentity") != f"{schema}:{analysis.sha256(analysis.canonical_json(material))}" or material != {key: value for key, value in manifest.items() if key not in ("identityMaterial", "analysisIdentity", "verificationMode")}:
		raise ValueError("FD4 corrected identity material mismatch")
	if material.get("analysisIdentitySchema") != schema or material.get("candidateStatus") != "corrected-candidate-awaiting-architectural-review":
		raise ValueError("FD4 corrected candidate/schema association mismatch")
	if material.get("frozenCorrectionExpectations") != verify_protocol(): raise ValueError("FD4 corrected frozen protocol association mismatch")
	if material.get("implementationProvenance", {}).get("revision") != HISTORICAL_CORRECTION_IMPLEMENTATION_REVISION:
		raise ValueError("FD4 corrected historical implementation revision mismatch")
	if material.get("implementationProvenance") != implementation_provenance(material["implementationProvenance"]["revision"], verify_working_tree=False):
		raise ValueError("FD4 corrected historical implementation association mismatch")
	source = _source_record(source_dir, source_manifest_name, source_result)
	if supplement:
		primary_source = _source_record(PRIMARY_SOURCE, "analysis_manifest.v1.json", verified["primary"])
		source["baseIdentity"] = primary_source["analysisIdentity"]; source["baseManifestSha256"] = primary_source["manifestSha256"]
	if material.get("sourcePackage") != source: raise ValueError("FD4 corrected exact source-package association mismatch")
	if material.get("frozenSourceExpectations") != {"primary": {"revision": analysis.EXPECTATIONS_REVISION, "blob": analysis.EXPECTATIONS_BLOB}, "supplement": {"revision": analysis.SUPPLEMENT_EXPECTATIONS_REVISION, "blob": analysis.SUPPLEMENT_EXPECTATIONS_BLOB}}:
		raise ValueError("FD4 corrected frozen source protocol association mismatch")
	artifacts = _verify_overlay_artifacts(package, supplement, material)
	chart_sources = analysis.SUPPLEMENT_CHART_SOURCES if supplement else analysis.CHART_SOURCES
	chart_records = material.get("charts")
	if not isinstance(chart_records, list) or any(not isinstance(record, dict) or set(record) != {"path", "sha256", "bytes", "sources"} for record in chart_records):
		raise ValueError("FD4 corrected chart artifact inventory malformed")
	if len({record["path"] for record in chart_records}) != len(chart_records):
		raise ValueError("FD4 corrected duplicate chart artifact record")
	if len(chart_records) != len(chart_sources) or {record["path"] for record in chart_records} != set(chart_sources):
		raise ValueError("FD4 corrected unexpected chart artifact")
	chart_map = {record["path"]: record for record in chart_records}
	base_manifest = json.loads((source_dir / source_manifest_name).read_text(encoding="utf-8"))	
	base_charts = {record["path"]: record for record in base_manifest["identityMaterial"]["charts"]}
	for name, sources in chart_sources.items():
		path = package / name; data = path.read_bytes(); record = chart_map[name]
		if name == changed_chart:
			refined = artifacts["expectedDerived"]["refined_component_metrics.csv.gz"]
			expected_chart = _supplement_chart(refined) if supplement else _primary_chart(refined)
			expected_sources = ["refined_component_metrics.csv.gz"]
		else:
			expected_chart = (source_dir / name).read_bytes(); expected_sources = base_charts[name]["sources"]
		if data != expected_chart or record["sources"] != expected_sources or analysis.sha256(data) != record["sha256"] or len(data) != record["bytes"]:
			raise ValueError(f"FD4 corrected chart bytes/source association mismatch: {name}")
		ET.fromstring(data)
	report = material.get("report")
	if not isinstance(report, dict) or set(report) != {"path", "sha256", "bytes", "packageCopy"} or Path(report["packageCopy"]).name != report["packageCopy"]:
		raise ValueError("FD4 corrected report record malformed")
	expected_report_path = str(default_report.relative_to(ROOT)).replace("\\", "/")
	if report["path"] != expected_report_path:
		raise ValueError("FD4 corrected report path differs from its fixed package association")
	report_bytes = (package / report["packageCopy"]).read_bytes()
	if analysis.sha256(report_bytes) != report["sha256"] or len(report_bytes) != report["bytes"]:
		raise ValueError("FD4 corrected exact report association mismatch")
	if verify_repository_report:
		associated = report_copy or default_report
		if associated.resolve() != default_report.resolve() or associated.read_bytes() != report_bytes:
			raise ValueError("FD4 corrected exact report association mismatch")
	elif report_copy is not None:
		raise ValueError("FD4 package-only verification must not accept a repository report copy")
	expected_files = set(analysis.TABLE_HEADERS) | {"spectral_reference_audit.csv.gz", "refined_component_metrics.csv.gz", "refined_peak_metrics.csv.gz"} | set(chart_sources) | {MANIFEST_NAME, report["packageCopy"]}
	actual_files = {path.name for path in package.iterdir() if path.is_file()}
	if any(path.is_dir() for path in package.iterdir()) or actual_files != expected_files:
		raise ValueError(f"FD4 corrected exact artifact inventory mismatch: missing={expected_files-actual_files}, extra={actual_files-expected_files}")
	stats = material["inventory"]
	if stats != {"configurationCount": len(configs), "tensorSpaceEvaluationCount": source_result["tensorSpaceForwardEvaluationCount"], "spectralAuditRowCount": len(artifacts["expectedDerived"]["spectral_reference_audit.csv.gz"]), "spectralAuditPassedCount": sum(row["passed"] for row in artifacts["expectedDerived"]["spectral_reference_audit.csv.gz"]), "componentRecordCount": len(artifacts["expectedDerived"]["refined_component_metrics.csv.gz"]), "peakRecordCount": len(artifacts["expectedDerived"]["refined_peak_metrics.csv.gz"])}:
		raise ValueError("FD4 corrected exact inventory mismatch")
	return {"packageIntegrity": "passed", "analysisIdentity": manifest["analysisIdentity"], "manifestSha256": analysis.sha256(manifest_path.read_bytes()), "configurationCount": stats["configurationCount"], "tensorSpaceEvaluationCount": stats["tensorSpaceEvaluationCount"], "spectralAuditRowCount": stats["spectralAuditRowCount"], "spectralAuditPassedCount": stats["spectralAuditPassedCount"], "componentRecordCount": stats["componentRecordCount"], "peakRecordCount": stats["peakRecordCount"], "chartCount": len(chart_records), "reportAssociated": verify_repository_report}


def verify() -> dict:
	return {"primary": verify_overlay(PRIMARY_OUTPUT), "supplement": verify_overlay(SUPPLEMENT_OUTPUT, True)}


def main(argv: list[str] | None = None) -> int:
	parser = argparse.ArgumentParser(description=__doc__); sub = parser.add_subparsers(dest="command", required=True)
	sub.add_parser("build"); check = sub.add_parser("verify")
	check.add_argument("--primary", type=Path, default=PRIMARY_OUTPUT); check.add_argument("--supplement", type=Path, default=SUPPLEMENT_OUTPUT)
	accepted = sub.add_parser("verify-accepted")
	accepted.add_argument("--primary-package", type=Path, default=PRIMARY_OUTPUT)
	accepted.add_argument("--supplement-package", type=Path, default=SUPPLEMENT_OUTPUT)
	accepted.add_argument("--accepted-complete", action="store_true")
	accepted.add_argument("--primary-report-copy", type=Path)
	accepted.add_argument("--supplement-report-copy", type=Path)
	args = parser.parse_args(argv)
	try:
		if args.command == "build":
			result = build()
		elif args.command == "verify":
			result = {"primary": verify_overlay(args.primary), "supplement": verify_overlay(args.supplement, True)}
		else:
			result = verify_accepted(args.primary_package, args.supplement_package, args.accepted_complete,
									 args.primary_report_copy, args.supplement_report_copy)
		print(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False)); return 0
	except (OSError, ValueError, KeyError, TypeError, IndexError, json.JSONDecodeError, subprocess.CalledProcessError) as error:
		print(f"FD4 final-review correction failed: {error}", file=sys.stderr); return 1


if __name__ == "__main__":
	raise SystemExit(main())