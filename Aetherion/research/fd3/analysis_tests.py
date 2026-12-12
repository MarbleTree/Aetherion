#!/usr/bin/env python3
"""Focused FD3 mathematical and evidence-contract tests."""

from __future__ import annotations

import shutil
import tempfile
import unittest
import json
from pathlib import Path

from Aetherion.research.fd3 import analysis


def rebind_table_artifact(package: Path, manifest_name: str, table_name: str,
						  rows: list[dict], header: tuple[str, ...] | None = None) -> None:
	manifest_path = package / manifest_name
	manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
	material = manifest["identityMaterial"]
	artifact_headers = header or (analysis.TABLE_HEADERS.get(table_name)
		or analysis.SUPPLEMENT_TABLE_HEADERS.get(table_name)
		or analysis.CORRECTION_TABLE_HEADERS[table_name])
	record = analysis.write_gzip_csv(package / table_name, artifact_headers, rows)
	records = material["tables"]
	index = next(i for i, current in enumerate(records) if current["path"] == table_name)
	records[index] = record
	manifest["tables"] = records
	manifest["identityMaterial"] = material
	schema = material["analysisIdentitySchema"]
	manifest["analysisIdentity"] = f"{schema}:{analysis.sha256(analysis.canonical_json(material))}"
	manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, sort_keys=True, indent=2) + "\n", encoding="utf-8", newline="\n")


class FD3MathematicsTests(unittest.TestCase):
	def test_exact_frozen_inventory_and_unique_experiment_keys(self) -> None:
		experiments = analysis.experiment_catalog()
		counts = {wp: sum(item["wp"] == wp for item in experiments) for wp in (f"WP{i}" for i in range(1, 8))}
		self.assertEqual(len(experiments), 170)
		self.assertEqual(counts, {"WP1": 32, "WP2": 18, "WP3": 9, "WP4": 12, "WP5": 45, "WP6": 36, "WP7": 18})
		self.assertEqual(len({item["seriesId"] for item in experiments}), 170)
		self.assertEqual(len({(item["wp"], item["label"]) for item in experiments}), 170)

	def test_window_definitions_are_periodic_not_symmetric(self) -> None:
		count = 64
		self.assertEqual(analysis.window_weight("rectangular", 0, count), 1.0)
		self.assertEqual(analysis.window_weight("periodic_hann", 0, count), 0.0)
		self.assertEqual(analysis.window_weight("periodic_hamming", 0, count), 0.08000000000000002)
		self.assertNotEqual(analysis.window_weight("periodic_hann", count - 1, count), 0.0)
		self.assertGreater(analysis.window_weight("periodic_hamming", count - 1, count), 0.08)
		with self.assertRaises(ValueError):
			analysis.window_weight("symmetric_hann", 1, count)

	def test_fixed_physical_frequencies_remain_constant_across_lengths(self) -> None:
		experiments = analysis.experiment_catalog()
		for frequency in (1 / 16, 3 / 32):
			selected = [item for item in experiments if item["wp"] == "WP1" and item["label"].startswith("N")
						and f"fixed-f{frequency:.8f}" in item["label"]]
			self.assertEqual([item["observationCount"] for item in selected], [32, 64, 128, 256])
			self.assertEqual([item["params"]["f"] for item in selected], [frequency] * 4)

	def test_padding_changes_fft_grid_without_changing_observation_support(self) -> None:
		experiments = [item for item in analysis.experiment_catalog() if item["wp"] == "WP4" and item["label"].startswith("offbin")]
		self.assertEqual([(item["observationCount"], item["fftLength"], 1 / item["observationCount"], 1 / item["fftLength"])
						  for item in experiments], [(64, 64, 1 / 64, 1 / 64), (64, 128, 1 / 64, 1 / 128), (64, 256, 1 / 64, 1 / 256)])

	def test_endpoint_disturbance_is_last_middle_and_first_for_the_frozen_origins(self) -> None:
		experiments = [item for item in analysis.experiment_catalog()
					   if item["wp"] == "WP5" and item["kind"] == "impulse"]
		self.assertEqual(sorted({item["start"] for item in experiments}), [0, 32, 63])
		self.assertEqual([63 - start for start in (0, 32, 63)], [63, 31, 0])

	def test_frozen_protocol_is_bound_to_committed_git_object(self) -> None:
		result = analysis.verify_frozen_protocol()
		self.assertEqual(result["revision"], analysis.EXPECTATIONS_REVISION)
		self.assertEqual(result["blob"], analysis.EXPECTATIONS_BLOB)

	def test_direct_dft_bin_and_zero_padding_shared_frequency(self) -> None:
		samples = [analysis.signal_value("tone", n, {"f": 3 / 32}) for n in range(32)]
		original = analysis.direct_dft(samples)
		padded = analysis.direct_dft(samples + [0.0] * 32)
		for k, value in enumerate(original):
			self.assertLessEqual(abs(value - padded[2 * k]), 64 * analysis.EPSILON * 64 * max(1.0, sum(map(abs, samples))))
		self.assertAlmostEqual(abs(original[3]) / 16, 1.0, places=14)

	def test_trailing_ma_warmup_and_taper_order_on_matched_coordinates(self) -> None:
		scope = analysis.accepted_scope()
		experiments, _, _ = analysis.prepare_experiments(analysis.FIXTURE_DIR, scope)
		item = next(x for x in experiments if x["wp"] == "WP6" and x["label"].startswith("offbin-trailing_ma5-periodic_hamming"))
		expected = sum(analysis.signal_value("tone", n, {"f": 5.25 / 64}) for n in range(-4, 1)) / 5
		self.assertEqual(item["observationCount"], 64)
		self.assertEqual(item["start"], 0)
		self.assertAlmostEqual(item["processed"][0], expected, places=14)
		self.assertAlmostEqual(item["weighted"][0], expected * 0.08, places=14)
		self.assertEqual(len(item["processed"]), len(item["raw"]))
		fixture = next(x for x in experiments if x["wp"] == "WP7" and x["fixtureId"] == "L05"
					   and x["observationCount"] == 32 and x["start"] == 400)
		self.assertEqual([point["ordinal"] for point in fixture["warmups"]], [396, 397, 398, 399])


class FD3VerifierNegativeTests(unittest.TestCase):
	@classmethod
	def setUpClass(cls) -> None:
		cls.package = analysis.OUTPUT_DIR
		if not (cls.package / "analysis_manifest.v1.json").is_file():
			raise AssertionError("Build the frozen FD3 package before running verifier tests")

	def copied_package(self, source: Path | None = None) -> tuple[tempfile.TemporaryDirectory, Path]:
		temporary = tempfile.TemporaryDirectory(prefix="fd3-verifier-")
		copied = Path(temporary.name) / "package"
		shutil.copytree(source or self.package, copied)
		return temporary, copied

	def strict_base_package(self) -> tuple[tempfile.TemporaryDirectory, Path]:
		temporary = tempfile.TemporaryDirectory(prefix="fd3-strict-base-")
		package = Path(temporary.name) / "package"
		shutil.copytree(analysis.OUTPUT_DIR, package)
		shutil.copyfile(analysis.CORRECTED_OUTPUT_DIR / "peak_metrics.csv.gz", package / "peak_metrics.csv.gz")
		rows = analysis.read_gzip_rows(package / "peak_metrics.csv.gz")[1]
		rebind_table_artifact(package, "analysis_manifest.v1.json", "peak_metrics.csv.gz", rows)
		return temporary, package

	def test_verifier_rejects_an_extra_artifact(self) -> None:
		temporary, package = self.copied_package()
		self.addCleanup(temporary.cleanup)
		(package / "unregistered.txt").write_text("unexpected", encoding="utf-8")
		with self.assertRaisesRegex(ValueError, "unexpected artifact"):
			analysis.verify_package(package, analysis.REPORT_COPY)

	def test_verifier_rejects_chart_bytes_changed_after_freeze(self) -> None:
		temporary, package = self.copied_package()
		self.addCleanup(temporary.cleanup)
		chart = package / "zero_padding_observation_history.svg"
		chart.write_bytes(chart.read_bytes() + b"<!-- changed -->")
		with self.assertRaisesRegex(ValueError, "chart digest/source binding mismatch"):
			analysis.verify_package(package, analysis.REPORT_COPY)

	def test_verifier_rejects_removed_frozen_table(self) -> None:
		temporary, package = self.copied_package()
		self.addCleanup(temporary.cleanup)
		(package / "numeric_validation.csv.gz").unlink()
		with self.assertRaisesRegex(ValueError, "missing or unexpected artifact"):
			analysis.verify_package(package, analysis.REPORT_COPY)

	def test_digest_rebound_incorrect_component_measurement_is_rejected(self) -> None:
		temporary, package = self.strict_base_package()
		self.addCleanup(temporary.cleanup)
		rows = analysis.read_gzip_rows(package / "component_metrics.csv.gz")[1]
		rows[0]["dominantAmplitude"] = format(float(rows[0]["dominantAmplitude"]) + 0.25, ".17g")
		rebind_table_artifact(package, "analysis_manifest.v1.json", "component_metrics.csv.gz", rows)
		with self.assertRaisesRegex(ValueError, "descriptive measurement mismatch"):
			analysis.verify_package(package, analysis.REPORT_COPY)

	def test_digest_rebound_incorrect_resolution_classification_is_rejected(self) -> None:
		temporary, package = self.strict_base_package()
		self.addCleanup(temporary.cleanup)
		rows = analysis.read_gzip_rows(package / "peak_metrics.csv.gz")[1]
		row = next(row for row in rows if row["seriesId"].startswith("WP1-") and row["resolvedPair"] == "true")
		row["resolvedPair"] = "false"
		rebind_table_artifact(package, "analysis_manifest.v1.json", "peak_metrics.csv.gz", rows)
		with self.assertRaisesRegex(ValueError, "descriptive classification mismatch"):
			analysis.verify_package(package, analysis.REPORT_COPY)

	def test_digest_rebound_malformed_numeric_cell_is_rejected(self) -> None:
		temporary, package = self.strict_base_package()
		self.addCleanup(temporary.cleanup)
		rows = analysis.read_gzip_rows(package / "component_metrics.csv.gz")[1]
		rows[0]["dominantAmplitude"] = "not-a-number"
		rebind_table_artifact(package, "analysis_manifest.v1.json", "component_metrics.csv.gz", rows)
		with self.assertRaisesRegex(ValueError, "malformed numeric field"):
			analysis.verify_package(package, analysis.REPORT_COPY)

	def test_digest_rebound_nonfinite_numeric_cell_is_rejected(self) -> None:
		temporary, package = self.strict_base_package()
		self.addCleanup(temporary.cleanup)
		rows = analysis.read_gzip_rows(package / "spectra.csv.gz")[1]
		rows[0]["oneSidedAmplitude"] = "nan"
		rebind_table_artifact(package, "analysis_manifest.v1.json", "spectra.csv.gz", rows)
		with self.assertRaisesRegex(ValueError, "non-finite numeric field"):
			analysis.verify_package(package, analysis.REPORT_COPY)

	def test_digest_rebound_missing_field_is_rejected(self) -> None:
		temporary, package = self.strict_base_package()
		self.addCleanup(temporary.cleanup)
		rows = analysis.read_gzip_rows(package / "component_metrics.csv.gz")[1]
		header = tuple(field for field in analysis.TABLE_HEADERS["component_metrics.csv.gz"] if field != "phaseRadians")
		rebind_table_artifact(package, "analysis_manifest.v1.json", "component_metrics.csv.gz", rows, header)
		with self.assertRaisesRegex(ValueError, "malformed table artifact record"):
			analysis.verify_package(package, analysis.REPORT_COPY)

	def test_verifier_rejects_duplicate_chart_records_after_identity_rebind(self) -> None:
		temporary, package = self.copied_package(analysis.CORRECTED_OUTPUT_DIR)
		self.addCleanup(temporary.cleanup)
		path = package / "analysis_manifest.v2.json"
		manifest = json.loads(path.read_text(encoding="utf-8"))
		material = manifest["identityMaterial"]
		material["charts"][1] = material["charts"][0]
		manifest["charts"] = material["charts"]
		manifest["analysisIdentity"] = f"{analysis.CORRECTED_IDENTITY_SCHEMA}:{analysis.sha256(analysis.canonical_json(material))}"
		manifest["identityMaterial"] = material
		path.write_text(json.dumps(manifest, sort_keys=True, indent=2) + "\n", encoding="utf-8", newline="\n")
		with self.assertRaisesRegex(ValueError, "corrected chart inventory differs"):
			analysis.verify_corrected_package(package, expected_identity=None, expected_manifest_sha256=None)

	def test_verifier_rejects_overflowed_nested_manifest_number(self) -> None:
		temporary, package = self.copied_package(analysis.CORRECTED_OUTPUT_DIR)
		self.addCleanup(temporary.cleanup)
		path = package / "analysis_manifest.v2.json"
		manifest = json.loads(path.read_text(encoding="utf-8"))
		material = manifest["identityMaterial"]
		material["overflowProbe"] = 10 ** 400
		manifest["overflowProbe"] = material["overflowProbe"]
		manifest["analysisIdentity"] = f"{analysis.CORRECTED_IDENTITY_SCHEMA}:{analysis.sha256(analysis.canonical_json(material))}"
		manifest["identityMaterial"] = material
		path.write_text(json.dumps(manifest, sort_keys=True, indent=2) + "\n", encoding="utf-8", newline="\n")
		with self.assertRaisesRegex(ValueError, "overflowed manifest number"):
			analysis.verify_corrected_package(package, analysis.CORRECTED_REPORT_COPY)

	def test_digest_rebound_incorrect_phase_energy_and_acceptance_status_are_rejected(self) -> None:
		for field in ("phaseRadians", "dcEnergy", "oscillatoryEnergy"):
			with self.subTest(field=field):
				temporary, package = self.strict_base_package()
				self.addCleanup(temporary.cleanup)
				rows = analysis.read_gzip_rows(package / "component_metrics.csv.gz")[1]
				row = next(row for row in rows if row[field] != analysis.NULL)
				row[field] = format(float(row[field]) + 0.125, ".17g")
				rebind_table_artifact(package, "analysis_manifest.v1.json", "component_metrics.csv.gz", rows)
				with self.assertRaisesRegex(ValueError, "descriptive measurement mismatch"):
					analysis.verify_package(package, analysis.REPORT_COPY)
		temporary, package = self.strict_base_package()
		self.addCleanup(temporary.cleanup)
		rows = analysis.read_gzip_rows(package / "numeric_validation.csv.gz")[1]
		rows[0]["passed"] = "false" if rows[0]["passed"] == "true" else "true"
		rebind_table_artifact(package, "analysis_manifest.v1.json", "numeric_validation.csv.gz", rows)
		with self.assertRaisesRegex(ValueError, "status fails independent recomputation"):
			analysis.verify_package(package, analysis.REPORT_COPY)

	def test_digest_rebound_raw_and_corrected_amplitudes_are_rejected(self) -> None:
		for field in ("tensorEstimatorAmplitude", "oneSidedAmplitude"):
			with self.subTest(field=field):
				temporary, package = self.strict_base_package()
				self.addCleanup(temporary.cleanup)
				rows = analysis.read_gzip_rows(package / "spectra.csv.gz")[1]
				rows[1][field] = format(float(rows[1][field]) + 0.125, ".17g")
				rebind_table_artifact(package, "analysis_manifest.v1.json", "spectra.csv.gz", rows)
				with self.assertRaisesRegex(ValueError, "amplitude mismatch"):
					analysis.verify_package(package, analysis.REPORT_COPY)


class FD3CorrectionPackageTests(unittest.TestCase):
	@classmethod
	def setUpClass(cls) -> None:
		for path in (analysis.SUPPLEMENT_OUTPUT_DIR, analysis.CORRECTED_OUTPUT_DIR):
			if not (path / "analysis_manifest.v1.json").is_file() and not (path / "analysis_manifest.v2.json").is_file():
				raise AssertionError(f"Build FD3 correction package before running verifier tests: {path}")

	def copied_package(self, source: Path) -> tuple[tempfile.TemporaryDirectory, Path]:
		temporary = tempfile.TemporaryDirectory(prefix="fd3-correction-negative-")
		copy = Path(temporary.name) / source.name
		shutil.copytree(source, copy)
		return temporary, copy

	def test_corrected_and_supplemental_packages_verify_with_four_fixed_frequencies(self) -> None:
		supplement = analysis.verify_supplement_package()
		self.assertEqual(supplement["seriesCount"], 4)
		self.assertEqual(supplement["resolutionCount"], 4)
		self.assertEqual(supplement["verificationMode"], "package-only; accepted supplement pinned")
		self.assertFalse(supplement["acceptedComplete"])
		corrected = analysis.verify_corrected_package()
		self.assertEqual(corrected["preservedOriginalTables"], 6)
		self.assertEqual(corrected["preservedOriginalCharts"], 8)
		self.assertEqual(corrected["strictScientificDataVerification"], "passed")
		self.assertEqual(corrected["verificationMode"], "package-only; accepted prerequisites validated as recorded evidence, not rerun")
		self.assertFalse(corrected["acceptedComplete"])
		rows = analysis.read_gzip_rows(analysis.CORRECTED_OUTPUT_DIR / "peak_metrics.csv.gz")[1]
		series_id = next(item["seriesId"] for item in analysis.experiment_catalog() if item["kind"] == "two_tone")
		pair_rows = [row for row in rows if row["seriesId"] == series_id]
		self.assertEqual(pair_rows[0]["peakSeparationCycles"], pair_rows[1]["peakSeparationCycles"])
		self.assertEqual(pair_rows[0]["valleyAmplitude"], pair_rows[1]["valleyAmplitude"])
		self.assertEqual(pair_rows[0]["resolvedPair"], pair_rows[1]["resolvedPair"])
		endpoint_rows = analysis.read_gzip_rows(analysis.CORRECTED_OUTPUT_DIR / "endpoint_disturbance_metrics.csv.gz")[1]
		for row in endpoint_rows:
			self.assertAlmostEqual(float(row["weightedIsolatedDisturbanceContribution"]),
				2 * float(row["windowWeight"]), places=15)
		report = analysis.CORRECTED_REPORT_COPY.read_text(encoding="utf-8")
		self.assertTrue(report.startswith("# Aetherion FD3 — Corrected Scientific Report R2"))
		self.assertIn("multiplying a nonzero constant level by a nonconstant window", report)
		self.assertIn("Mean-centered versus raw-level fixture analysis", report)

	def test_accepted_complete_pins_identity_digest_and_exact_report_paths(self) -> None:
		corrected = analysis.verify_corrected_package(accepted_complete=True, report_copy=analysis.CORRECTED_REPORT_COPY)
		self.assertEqual(corrected["verificationMode"], "accepted-complete")
		self.assertTrue(corrected["acceptedComplete"])
		self.assertTrue(corrected["repositoryReportCopyVerified"])
		supplement = analysis.verify_supplement_package(accepted_complete=True, report_copy=analysis.SUPPLEMENT_REPORT_COPY)
		self.assertEqual(supplement["verificationMode"], "accepted-complete")
		self.assertTrue(supplement["repositoryReportCopyVerified"])
		with self.assertRaisesRegex(ValueError, "pinned accepted corrected identity"):
			analysis.verify_corrected_package(expected_identity="wrong")
		with self.assertRaisesRegex(ValueError, "pinned accepted corrected manifest digest"):
			analysis.verify_corrected_package(expected_manifest_sha256="0" * 64)
		with self.assertRaisesRegex(ValueError, "exact repository report path"):
			analysis.verify_corrected_package(accepted_complete=True)
		with self.assertRaisesRegex(ValueError, "exact repository report path"):
			analysis.verify_corrected_package(accepted_complete=True, report_copy=analysis.SUPPLEMENT_REPORT_COPY)
		with self.assertRaisesRegex(ValueError, "pinned accepted supplemental identity"):
			analysis.verify_supplement_package(expected_identity="wrong")
		with self.assertRaisesRegex(ValueError, "pinned accepted supplemental manifest digest"):
			analysis.verify_supplement_package(expected_manifest_sha256="0" * 64)
		with self.assertRaisesRegex(ValueError, "exact repository report path"):
			analysis.verify_supplement_package(accepted_complete=True, report_copy=analysis.CORRECTED_REPORT_COPY)

	def test_corrected_verifier_rejects_digest_rebound_supplemental_association(self) -> None:
		for field, value in (("identity", "tampered-supplement-identity"),
							 ("manifestSha256", "0" * 64), ("reportPath", "Aetherion/docs/wrong-report.md")):
			with self.subTest(field=field):
				temporary, package = self.copied_package(analysis.CORRECTED_OUTPUT_DIR)
				self.addCleanup(temporary.cleanup)
				manifest_path = package / "analysis_manifest.v2.json"
				manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
				material = manifest["identityMaterial"]
				material["supplementalPackage"][field] = value
				manifest["supplementalPackage"] = material["supplementalPackage"]
				manifest["analysisIdentity"] = f"{analysis.CORRECTED_IDENTITY_SCHEMA}:{analysis.sha256(analysis.canonical_json(material))}"
				manifest["identityMaterial"] = material
				manifest_path.write_text(json.dumps(manifest, sort_keys=True, indent=2) + "\n", encoding="utf-8", newline="\n")
				with self.assertRaisesRegex(ValueError, "supplemental evidence association mismatch"):
					analysis.verify_corrected_package(package, expected_identity=None, expected_manifest_sha256=None)

	def test_supplement_verifier_rejects_digest_rebound_resolution_status(self) -> None:
		temporary, package = self.copied_package(analysis.SUPPLEMENT_OUTPUT_DIR)
		self.addCleanup(temporary.cleanup)
		rows = analysis.read_gzip_rows(package / "supplemental_resolution.csv.gz")[1]
		rows[0]["resolvedPair"] = "false" if rows[0]["resolvedPair"] == "true" else "true"
		rebind_table_artifact(package, "analysis_manifest.v1.json", "supplemental_resolution.csv.gz", rows)
		with self.assertRaisesRegex(ValueError, "supplemental resolution metric mismatch"):
			analysis.verify_supplement_package(package, expected_identity=None, expected_manifest_sha256=None)

	def test_corrected_verifier_rejects_digest_rebound_endpoint_component(self) -> None:
		temporary, package = self.copied_package(analysis.CORRECTED_OUTPUT_DIR)
		self.addCleanup(temporary.cleanup)
		rows = analysis.read_gzip_rows(package / "endpoint_disturbance_metrics.csv.gz")[1]
		rows[0]["weightedIsolatedDisturbanceContribution"] = format(
			float(rows[0]["weightedIsolatedDisturbanceContribution"]) + 0.5, ".17g")
		manifest_path = package / "analysis_manifest.v2.json"
		manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
		material = manifest["identityMaterial"]
		record = analysis.write_gzip_csv(package / "endpoint_disturbance_metrics.csv.gz",
			analysis.CORRECTION_TABLE_HEADERS["endpoint_disturbance_metrics.csv.gz"], rows)
		material["tables"][-1] = record
		manifest["tables"] = material["tables"]
		manifest["analysisIdentity"] = f"{analysis.CORRECTED_IDENTITY_SCHEMA}:{analysis.sha256(analysis.canonical_json(material))}"
		manifest["identityMaterial"] = material
		manifest_path.write_text(json.dumps(manifest, sort_keys=True, indent=2) + "\n", encoding="utf-8", newline="\n")
		with self.assertRaisesRegex(ValueError, "endpoint disturbance contribution mismatch"):
			analysis.verify_corrected_package(package, expected_identity=None, expected_manifest_sha256=None)

	def test_corrected_verifier_rejects_duplicate_table_artifact_records(self) -> None:
		temporary, package = self.copied_package(analysis.CORRECTED_OUTPUT_DIR)
		self.addCleanup(temporary.cleanup)
		manifest_path = package / "analysis_manifest.v2.json"
		manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
		material = manifest["identityMaterial"]
		material["tables"][1] = material["tables"][0]
		manifest["tables"] = material["tables"]
		manifest["analysisIdentity"] = f"{analysis.CORRECTED_IDENTITY_SCHEMA}:{analysis.sha256(analysis.canonical_json(material))}"
		manifest["identityMaterial"] = material
		manifest_path.write_text(json.dumps(manifest, sort_keys=True, indent=2) + "\n", encoding="utf-8", newline="\n")
		with self.assertRaisesRegex(ValueError, "table artifact inventory"):
			analysis.verify_corrected_package(package, expected_identity=None, expected_manifest_sha256=None)


if __name__ == "__main__":
	unittest.main()
