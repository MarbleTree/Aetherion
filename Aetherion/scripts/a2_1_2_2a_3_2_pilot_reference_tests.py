#!/usr/bin/env python3
"""Focused mismatch tests for the CP1 frozen-input and reused CF1 verifier path."""

import json
from pathlib import Path
import shutil
import sys
import tempfile
import unittest
from unittest.mock import patch

SCRIPT_DIR = Path(__file__).resolve().parent
sys.path.insert(0, str(SCRIPT_DIR))
import a2_1_2_2a_3_0_populated_reference as cf1
import a2_1_2_2a_3_2_pilot_reference as pilot
import a2_1_2_2a_3_2_segmented_evidence as segmented

FIXTURE_F01 = SCRIPT_DIR.parent / "docs" / "evidence" / "A2_1_2_2A_3_0_fixtures" / "F01.json.gz"


class PilotReferenceTests(unittest.TestCase):
	def setUp(self):
		self.scratch = Path(tempfile.mkdtemp(prefix="long-history-pilot-reference-tests-"))

	def tearDown(self):
		shutil.rmtree(self.scratch, ignore_errors=True)

	def _frozen_preflight_inputs(self):
		source = self.scratch / "source"
		preflight = self.scratch / "preflight"
		source.mkdir(exist_ok=True)
		(preflight / "L01-baseline").mkdir(parents=True, exist_ok=True)
		entry = {
			"fixtureId": "L01",
			"variantId": "baseline",
			"sourceCsvSha256": "a" * 64,
			"importId": "import-frozen",
			"datasetFingerprint": "aetherion.a1.historical-import.v1:" + "b" * 64,
			"observationCount": 512,
			"specificationIdentity": "specification-frozen",
			"preflightIdentity": "preflight-frozen",
		}
		(source / "long_history_frozen_fixture_manifest.v1.json").write_text(
			json.dumps({"sources": [entry]}), encoding="utf-8")
		result = dict(entry)
		result["eligibleCellCount"] = 271
		result["candidateCount"] = 23
		return source, preflight, entry, result

	def test_source_and_preflight_identity_mismatches_are_rejected(self):
		for field in ("sourceCsvSha256", "preflightIdentity"):
			with self.subTest(field=field):
				source, preflight_root, entry, result = self._frozen_preflight_inputs()
				result[field] = "mismatched"
				with patch.object(pilot.preflight_reference, "_verify_source_manifest", return_value=({}, [])), \
						patch.object(pilot.preflight_reference, "_verify_one_variant", return_value=result):
					with self.assertRaisesRegex(ValueError, "differs from the frozen identity inventory"):
						pilot.verify_frozen_preflight(source, preflight_root, "L01", "baseline")

	def test_long_history_candidate_association_must_match_the_frozen_schedule(self):
		common = {"fixture": {"scheduledOrdinals": pilot.EXPECTED_SCHEDULE}}
		candidates = [{"origin": {"scheduleOrdinal": index}} for index in range(23)]
		pilot._verify_candidate_schedule(common, candidates)
		candidates[11], candidates[12] = candidates[12], candidates[11]
		with self.assertRaisesRegex(ValueError, "frozen ordered schedule"):
			pilot._verify_candidate_schedule(common, candidates)

	def test_reused_cf1_aggregate_verifier_rejects_a_hash_independent_wrong_operand(self):
		inventory = cf1.accepted_aggregate_inventory()
		population_keys = {item["populationKey"] for item in inventory}
		population_model = {
			ordinal: {key: {"eligible": True, "state": "Succeeded"} for key in population_keys}
			for ordinal in range(23)
		}
		one = cf1.binary64_evidence_value(1.0)
		aggregates = [{
			"aggregateKey": item["aggregateKey"],
			"populationKey": item["populationKey"],
			"originValues": [
				{"candidateOrdinal": ordinal, "state": "Available", "value": dict(one), "reasonCode": None}
				for ordinal in range(23)],
			"expectedOrigins": 23,
			"eligibleOrigins": 23,
			"attemptedOrigins": 23,
			"successfulOrigins": 23,
			"failedOrigins": 0,
			"excludedOrigins": 0,
			"notAttemptedOrigins": 0,
			"definedOrigins": 23,
			"undefinedOrigins": 0,
			"unavailableOrigins": 0,
			"coverageNumerator": 23,
			"coverageDenominator": 23,
			"coverage": 1.0,
			"summaryStatus": "Available",
			"summaryFailureCode": None,
			"mean": dict(one),
			"minimum": dict(one),
			"maximum": dict(one),
		} for item in inventory]
		aggregates[0]["originValues"][11]["value"] = cf1.binary64_evidence_value(2.0)
		evidence = {"execution": {
			"candidates": [{"origin": {"scheduleOrdinal": index}} for index in range(23)],
			"aggregates": aggregates,
		}}
		with patch.object(cf1, "_aggregate_source_value", return_value=("Available", one, None)):
			with self.assertRaisesRegex(cf1.EvidenceError, "aggregate origin value provenance"):
				cf1.verify_aggregate_operands(evidence, population_model, inventory)

	def test_reused_cf1_verifier_rejects_an_incorrect_complete_experiment_identity(self):
		bundle = self.scratch / "bundle"
		manifest = segmented.create_bundle(FIXTURE_F01, bundle)
		manifest["identities"]["experiment"] = "aetherion.a2.segmented-cf1-experiment.v1:" + "0" * 64
		manifest["manifestIdentity"] = segmented._manifest_identity(manifest)
		(bundle / segmented.MANIFEST_FILE).write_bytes(segmented._canonical_bytes(manifest) + b"\n")
		with self.assertRaisesRegex(segmented.TransportError, "complete experiment identity mismatch"):
			segmented.verify_bundle(bundle)


if __name__ == "__main__":
	unittest.main()
