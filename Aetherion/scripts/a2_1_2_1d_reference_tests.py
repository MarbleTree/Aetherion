#!/usr/bin/env python3
"""Negative tests for the independent A2.1.2.1d scientific oracle."""

from __future__ import annotations

import copy
import json
import sys
import unittest
from pathlib import Path

import a2_1_2_1d_reference as reference


class ReferenceOracleNegativeTests(unittest.TestCase):
	@classmethod
	def setUpClass(cls) -> None:
		if len(sys.argv) != 2:
			raise RuntimeError("Usage: python scripts/a2_1_2_1d_reference_tests.py <generated-study.json>")
		cls.study = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8"))
		cls.fixture = cls.study["fixtures"][0]

	def reject_fixture_mutation(self, mutate) -> None:
		fixture = copy.deepcopy(self.fixture)
		mutate(fixture)
		with self.assertRaises(AssertionError):
			reference.validate_fixture(fixture, self.study["calendarIdentifier"], self.study["calendarVersion"])

	def reject_study_mutation(self, mutate) -> None:
		study = copy.deepcopy(self.study)
		mutate(study)
		with self.assertRaises(AssertionError):
			reference.validate_study(study)

	@staticmethod
	def first_configuration(fixture: dict) -> dict:
		return fixture["candidates"][0]["configurations"][0]

	def test_missing_required_scalar_metric_is_rejected(self) -> None:
		self.reject_fixture_mutation(lambda fixture: self.first_configuration(fixture)["metrics"].pop(1))

	def test_missing_observation_count_metric_is_rejected(self) -> None:
		self.reject_fixture_mutation(lambda fixture: self.first_configuration(fixture)["metrics"].pop(0))

	def test_duplicate_metric_identifier_is_rejected(self) -> None:
		def mutate(fixture: dict) -> None:
			metrics = self.first_configuration(fixture)["metrics"]
			metrics.append(copy.deepcopy(metrics[0]))
		self.reject_fixture_mutation(mutate)

	def test_incorrect_metric_status_is_rejected(self) -> None:
		def mutate(fixture: dict) -> None:
			self.first_configuration(fixture)["metrics"][0]["status"] = "MathematicallyUndefined"
		self.reject_fixture_mutation(mutate)

	def test_incorrect_source_row_is_rejected(self) -> None:
		def mutate(fixture: dict) -> None:
			fixture["candidates"][0]["fittingMappings"][0]["sourceRowNumber"] += 1
		self.reject_fixture_mutation(mutate)

	def test_shared_incorrect_transformed_mapping_is_rejected(self) -> None:
		def mutate(fixture: dict) -> None:
			for configuration in fixture["candidates"][0]["configurations"]:
				configuration["transformedMappings"][0]["sourceRowNumber"] += 1
		self.reject_fixture_mutation(mutate)

	def test_incorrect_residual_mapping_is_rejected(self) -> None:
		def mutate(fixture: dict) -> None:
			self.first_configuration(fixture)["residualMappings"][0]["sessionDate"] = "2023-01-03"
		self.reject_fixture_mutation(mutate)

	def test_incorrect_difference_evaluation_coordinate_is_rejected(self) -> None:
		def mutate(fixture: dict) -> None:
			configuration = self.first_configuration(fixture)
			operation = next(item for item in configuration["operations"] if item["operation"] == "AnalyzeFirstDifferences")
			operation["series"][0]["numericalEvaluationCoordinate"] = 1.0
		self.reject_fixture_mutation(mutate)

	def test_incorrect_causal_availability_coordinate_is_rejected(self) -> None:
		def mutate(fixture: dict) -> None:
			configuration = self.first_configuration(fixture)
			operation = next(item for item in configuration["operations"] if item["operation"] == "AnalyzeSecondDifferences")
			operation["series"][0]["causalAvailabilityCoordinate"] = 1
		self.reject_fixture_mutation(mutate)

	def test_incorrect_strict_cutoff_is_rejected(self) -> None:
		def mutate(fixture: dict) -> None:
			fixture["candidates"][0]["cutoff"] = "2023-07-12T21:59:59.0000000+00:00"
		self.reject_fixture_mutation(mutate)

	def test_incorrect_warmup_evidence_is_rejected(self) -> None:
		def mutate(fixture: dict) -> None:
			configuration = fixture["candidates"][0]["configurations"][1]
			configuration["warmupMappings"][0]["availabilityEvidence"] = "RetrospectiveAvailabilityUnknown"
		self.reject_fixture_mutation(mutate)

	def test_missing_fixture_is_rejected(self) -> None:
		self.reject_study_mutation(lambda study: study["fixtures"].pop())

	def test_duplicate_fixture_is_rejected(self) -> None:
		self.reject_study_mutation(lambda study: study["fixtures"].append(copy.deepcopy(study["fixtures"][0])))

	def test_missing_comparison_is_rejected(self) -> None:
		self.reject_fixture_mutation(lambda fixture: fixture["comparisons"].pop())

	def test_duplicate_comparison_is_rejected(self) -> None:
		def mutate(fixture: dict) -> None:
			fixture["comparisons"].append(copy.deepcopy(fixture["comparisons"][0]))
		self.reject_fixture_mutation(mutate)

	def test_missing_aggregate_is_rejected(self) -> None:
		self.reject_fixture_mutation(lambda fixture: fixture["aggregates"].pop())

	def test_duplicate_aggregate_is_rejected(self) -> None:
		def mutate(fixture: dict) -> None:
			fixture["aggregates"].append(copy.deepcopy(fixture["aggregates"][0]))
		self.reject_fixture_mutation(mutate)

	def test_internally_consistent_but_incorrect_aggregate_counts_are_rejected(self) -> None:
		def mutate(fixture: dict) -> None:
			aggregate = fixture["aggregates"][0]
			for field in (
				"expectedOriginCount", "eligibleOriginCount", "attemptedOriginCount", "successfulOriginCount",
				"definedMetricCount", "coverageNumerator", "coverageDenominator",
			):
				aggregate[field] = 6
			for field in ("preflightExcludedOriginCount", "eligibleNotAttemptedOriginCount", "attemptedFailedOriginCount", "undefinedMetricCount", "successfulUnavailableMetricCount"):
				aggregate[field] = 0
		self.reject_fixture_mutation(mutate)

	def test_incorrect_aggregate_coverage_denominator_is_rejected(self) -> None:
		def mutate(fixture: dict) -> None:
			fixture["aggregates"][0]["coverageDenominator"] = 6
		self.reject_fixture_mutation(mutate)

	def test_nonfinite_metric_value_is_rejected(self) -> None:
		def mutate(fixture: dict) -> None:
			self.first_configuration(fixture)["metrics"][0]["value"] = float("inf")
		self.reject_fixture_mutation(mutate)


if __name__ == "__main__":
	unittest.main(argv=[sys.argv[0]])