#!/usr/bin/env python3
"""Focused FD4 analytical and digest-rebound evidence-contract tests."""
from __future__ import annotations

import csv
import gzip
import io
import json
import shutil
import tempfile
import unittest
from pathlib import Path

from Aetherion.research.fd4 import analysis


class FD4MathematicsTests(unittest.TestCase):
	def test_exact_frozen_configuration_and_component_evaluation_counts(self) -> None:
		inventory = analysis.config_catalog()
		self.assertEqual(len(inventory), 168)
		self.assertEqual(sum(item["fixtureId"] is None for item in inventory), 160)
		self.assertEqual(len({item["seriesId"] for item in inventory}), 168)
		self.assertEqual(len(analysis.controls()), 13)
		self.assertEqual(sum(6 + max(0, len(item["control"].get("tones", [])) - 1) for item in inventory if item["fixtureId"] is None), 1071)
		self.assertEqual(sum(item["controlId"] == "A10" for item in inventory), 8)

	def test_bin_centered_and_off_bin_physical_frequencies_are_both_present(self) -> None:
		controls = {item["id"]: item for item in analysis.controls()}
		self.assertEqual(controls["A01"]["tones"][0][1] * 64, 8)
		self.assertNotEqual(controls["A01"]["tones"][1][1] * 64, round(controls["A01"]["tones"][1][1] * 64))
		self.assertNotEqual(controls["A03"]["tones"][1][1] * 128, round(controls["A03"]["tones"][1][1] * 128))

	def test_centered_coordinate_ols_reconciles_offset_trend(self) -> None:
		values = [18.0 + 0.25 * i for i in range(64)]
		removed, residual, fit = analysis.centered_fit(values, "ols_linear_detrended")
		self.assertAlmostEqual(fit["slope"], 0.25, places=14)
		self.assertAlmostEqual(fit["a0"], 18.0, places=13)
		self.assertLess(max(abs(x) for x in residual), 1e-12)
		self.assertTrue(all(abs(a - b - c) < 1e-12 for a, b, c in zip(values, removed, residual)))

	def test_mean_centered_residual_has_near_zero_sum(self) -> None:
		removed, residual, _ = analysis.centered_fit([2.0, 3.0, 8.0, -1.0], "mean_centered")
		self.assertAlmostEqual(sum(residual), 0.0, places=14)
		self.assertEqual(removed, [3.0] * 4)

	def test_irregular_component_is_deterministic_for_negative_and_positive_coordinates(self) -> None:
		for n in (-5, -1, 0, 17, 128):
			self.assertEqual(analysis.irregular(n), analysis.irregular(n))
		self.assertNotEqual(analysis.irregular(2), analysis.irregular(3))

	def test_taper_weights_and_direct_frequency_reference(self) -> None:
		self.assertEqual(analysis.window_weight("rectangular", 0, 64), 1.0)
		self.assertEqual(analysis.window_weight("periodic_hann", 0, 64), 0.0)
		samples = [2.0 * __import__("math").cos(2 * __import__("math").pi * 5 * n / 64 + 0.3) for n in range(64)]
		expected = 64.0 * complex(__import__("math").cos(0.3), __import__("math").sin(0.3))
		self.assertLess(abs(analysis.direct_dft(samples)[5] - expected), 1e-11)
		self.assertLess(abs(analysis.direct_frequency(samples, 5 / 64) - expected), 1e-11)

	def test_frozen_protocol_is_bound_to_committed_git_object(self) -> None:
		result = analysis.verify_frozen_protocol()
		self.assertEqual(result["revision"], analysis.EXPECTATIONS_REVISION)
		self.assertEqual(result["blob"], analysis.EXPECTATIONS_BLOB)

	def test_long_period_supplement_has_exact_frozen_inventory(self) -> None:
		configs=analysis.long_period_supplement_catalog()
		self.assertEqual(len(configs),8)
		self.assertEqual(sum(6+max(0,len(config["control"].get("tones",[]))-1) for config in configs),48)
		self.assertEqual({config["controlId"] for config in configs},{"A09","A09b"})
		frozen=analysis.verify_supplement_protocol()
		self.assertEqual(frozen["revision"],analysis.SUPPLEMENT_EXPECTATIONS_REVISION)
		self.assertEqual(frozen["blob"],analysis.SUPPLEMENT_EXPECTATIONS_BLOB)


class FD4VerifierNegativeTests(unittest.TestCase):
	@classmethod
	def setUpClass(cls) -> None:
		cls.package = analysis.OUTPUT_DIR
		if not (cls.package / "analysis_manifest.v1.json").is_file():
			raise AssertionError("Build the frozen FD4 package before running verifier tests")

	def copied_package(self):
		temporary = tempfile.TemporaryDirectory(prefix="fd4-verifier-")
		package = Path(temporary.name) / "package"
		shutil.copytree(self.package, package)
		return temporary, package

	def rebind_table(self, package: Path, table_name: str, mutation) -> None:
		path = package / table_name
		decoded = gzip.decompress(path.read_bytes()).decode("utf-8")
		reader = csv.DictReader(io.StringIO(decoded, newline=""))
		rows = list(reader)
		mutation(rows)
		output = io.StringIO(newline="")
		writer = csv.DictWriter(output, fieldnames=reader.fieldnames, lineterminator="\n", extrasaction="raise")
		writer.writeheader()
		writer.writerows(rows)
		content = output.getvalue().encode("utf-8")
		raw = gzip.compress(content, compresslevel=9, mtime=0)
		path.write_bytes(raw)
		manifest_path = package / "analysis_manifest.v1.json"
		manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
		record = next(item for item in manifest["identityMaterial"]["tables"] if item["path"] == table_name)
		record.update(sha256=analysis.sha256(raw), bytes=len(raw), contentSha256=analysis.sha256(content), contentBytes=len(content))
		manifest["tables"] = manifest["identityMaterial"]["tables"]
		material = manifest["identityMaterial"]
		manifest["analysisIdentity"] = f"{analysis.IDENTITY_SCHEMA}:{analysis.sha256(analysis.canonical_json(material))}"
		manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, sort_keys=True, indent=2) + "\n", encoding="utf-8", newline="\n")

	def assert_rejected(self, table_name: str, mutation, message: str) -> None:
		temporary, package = self.copied_package()
		self.addCleanup(temporary.cleanup)
		self.rebind_table(package, table_name, mutation)
		with self.assertRaisesRegex((ValueError, KeyError, OSError), message):
			analysis.verify_package(package)

	def test_current_package_passes_full_independent_verification(self) -> None:
		result = analysis.verify_package(self.package)
		self.assertEqual(result["packageIntegrity"], "passed")
		self.assertTrue(result["reportAssociated"])
		self.assertEqual(result["primaryConfigurationCount"], 168)
		self.assertEqual(result["componentEvaluationCount"], 1071)
		self.assertEqual(result["tensorSpaceForwardEvaluationCount"], 1079)

	def test_digest_rebound_incorrect_fitted_trend_is_rejected(self) -> None:
		def mutate(rows):
			row = next(item for item in rows if item["treatment"] == "ols_linear_detrended")
			row["fittedSlope"] = str(float(row["fittedSlope"]) + 0.25)
		self.assert_rejected("fit_metrics.csv.gz", mutate, "fitted trend metric mismatch")

	def test_digest_rebound_removed_component_value_is_rejected(self) -> None:
		def mutate(rows):
			row = next(item for item in rows if item["seriesId"].startswith("A01-") and item["componentId"] == "periodic_1")
			row["removedComponent"] = str(float(row["removedComponent"]) + 0.1)
		self.assert_rejected("series_samples.csv.gz", mutate, "independently recomputed numerical acceptance status mismatch|sample projection/window reconciliation mismatch|removed-component value mismatch")

	def test_digest_rebound_component_additivity_violation_is_rejected(self) -> None:
		def mutate(rows):
			row = next(item for item in rows if item["seriesId"] == "A01-identity-raw-rectangular" and item["componentId"] == "periodic_1" and item["binIndex"] == "4")
			row["tensorReal"] = str(float(row["tensorReal"]) + 0.25)
		self.assert_rejected("spectra.csv.gz", mutate, "independently recomputed numerical acceptance status mismatch|independent coefficient/frequency reconciliation mismatch|component additivity violation")

	def test_digest_rebound_energy_cross_term_is_rejected(self) -> None:
		def mutate(rows):
			row = next(item for item in rows if item["componentId"] == "combined" and item["crossTermEnergy"] != analysis.NULL)
			row["crossTermEnergy"] = str(float(row["crossTermEnergy"]) + 1.0)
		self.assert_rejected("energy_metrics.csv.gz", mutate, "energy cross term mismatch")

	def test_digest_rebound_peak_or_contamination_measurement_is_rejected(self) -> None:
		def mutate(rows):
			row = next(item for item in rows if item["componentId"].startswith("periodic") and item["complexContaminationRatio"] != analysis.NULL)
			row["complexContaminationRatio"] = str(float(row["complexContaminationRatio"]) + 0.5)
		self.assert_rejected("component_metrics.csv.gz", mutate, "component/contamination measurement mismatch")

	def test_digest_rebound_historical_support_is_rejected(self) -> None:
		def mutate(rows):
			row = next(item for item in rows if item["seriesId"].endswith("trailing_ma5"))
			row["warmupOrdinals"] = "395;396;397;398"
		self.assert_rejected("fixture_provenance.csv.gz", mutate, "historical MA-5 warmup association mismatch")

	def test_digest_rebound_false_validation_status_is_rejected(self) -> None:
		def mutate(rows):
			row = next(item for item in rows if item["checkName"] == "parseval")
			row["observedValue"] = str(float(row["tolerance"]) * 2)
			row["passed"] = "true"
		self.assert_rejected("numeric_validation.csv.gz", mutate, "independently recomputed numerical acceptance status mismatch")

	def test_digest_rebound_tensor_frequency_coordinate_is_rejected(self) -> None:
		def mutate(rows):
			row = next(item for item in rows if item["componentId"] == "combined" and item["binIndex"] == "3")
			row["tensorFrequency"] = str(float(row["tensorFrequency"]) + 0.01)
		self.assert_rejected("spectra.csv.gz", mutate, "independently recomputed numerical acceptance status mismatch|independent coefficient/frequency reconciliation mismatch")


class FD4SupplementVerifierTests(unittest.TestCase):
	@classmethod
	def setUpClass(cls) -> None:
		cls.package=analysis.SUPPLEMENT_OUTPUT_DIR
		if not (cls.package/"supplement_manifest.v1.json").is_file():
			raise AssertionError("Build the frozen FD4 long-period supplement before verifier tests")

	def test_long_period_supplement_passes_full_independent_verification(self) -> None:
		result=analysis.verify_long_period_supplement(self.package)
		self.assertEqual(result["packageIntegrity"],"passed")
		self.assertEqual(result["primaryConfigurationCount"],8)
		self.assertEqual(result["componentEvaluationCount"],48)
		self.assertEqual(result["reportAssociated"],True)


if __name__ == "__main__":
	unittest.main()
