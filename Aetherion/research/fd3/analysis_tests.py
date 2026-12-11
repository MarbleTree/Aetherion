#!/usr/bin/env python3
"""Focused FD3 mathematical and evidence-contract tests."""

from __future__ import annotations

import shutil
import tempfile
import unittest
from pathlib import Path

from Aetherion.research.fd3 import analysis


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

	def copied_package(self) -> tuple[tempfile.TemporaryDirectory, Path]:
		temporary = tempfile.TemporaryDirectory(prefix="fd3-verifier-")
		copied = Path(temporary.name) / "package"
		shutil.copytree(self.package, copied)
		return temporary, copied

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


if __name__ == "__main__":
	unittest.main()
