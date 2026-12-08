#!/usr/bin/env python3
"""Focused mismatch tests for the CP1 frozen-input and reused CF1 verifier path."""

import json
import gc
from pathlib import Path
import shutil
import sys
import tempfile
import unittest
from unittest.mock import patch
import weakref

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
			"candidates": [{"eligibleConfigurations": ["W01-E01"]} for _ in range(23)],
		}
		entry["candidates"][0]["eligibleConfigurations"] = ["W01-E01"] * 271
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
		index = 11
		date = "2023-02-02"
		configuration = [{"windowIdentifier": f"W{config_index // 4 + 1:02d}",
			"experimentIdentifier": f"E{config_index % 4 + 1:02d}"} for config_index in range(16)]
		preflight_candidate = {"origin": {"scheduleOrdinal": index, "sessionDate": date},
			"configurations": [{"configuration": item} for item in configuration]}
		execution_candidate = {"origin": {"scheduleOrdinal": index, "sessionDate": date},
			"configurations": [{"configurationIndex": config_index,
				"windowIdentifier": item["windowIdentifier"],
				"experimentIdentifier": item["experimentIdentifier"]}
				for config_index, item in enumerate(configuration)]}
		manifest_candidate = {"scheduleOrdinal": index, "sessionDate": date,
			"configurations": [{"index": config_index, **item}
				for config_index, item in enumerate(configuration)]}
		common = {"fixture": {"scheduledOrdinals": pilot.EXPECTED_SCHEDULE},
			"source": {"scheduledSessions": [{"ordinal": pilot.EXPECTED_SCHEDULE[index], "sessionDate": date}]}}
		payload = {"scheduleOrdinal": index, "preflightCandidate": preflight_candidate,
			"executionCandidate": execution_candidate}
		pilot._verify_candidate_schedule(common, index, payload, preflight_candidate, manifest_candidate)
		preflight_candidate["origin"]["scheduleOrdinal"] = index + 1
		with self.assertRaisesRegex(ValueError, "origin associations differ"):
			pilot._verify_candidate_schedule(common, index, payload, preflight_candidate, manifest_candidate)

	def test_pilot_specific_traversal_releases_candidate_trees_between_origins(self):
		class TrackedCandidate(dict):
			pass

		bundle = self.scratch / "bundle"
		frozen_directory = self.scratch / "frozen"
		bundle.mkdir()
		frozen_directory.mkdir()
		dates = [f"2022-01-{index + 1:02d}" for index in range(23)]
		common = {"fixture": {"scheduledOrdinals": pilot.EXPECTED_SCHEDULE},
			"source": {"scheduledSessions": [
				{"ordinal": ordinal, "sessionDate": dates[index]}
				for index, ordinal in enumerate(pilot.EXPECTED_SCHEDULE)]}}
		manifest_candidates = []
		frozen_descriptors = []
		origin_descriptors = []
		for index, date in enumerate(dates):
			manifest_candidates.append({"scheduleOrdinal": index, "sessionDate": date,
				"configurations": [{"index": config_index, "windowIdentifier": f"W{config_index // 4 + 1:02d}",
					"experimentIdentifier": f"E{config_index % 4 + 1:02d}"}
					for config_index in range(16)]})
			frozen_descriptors.append({"candidateScheduleOrdinal": index, "file": f"frozen-{index}.json"})
			origin_descriptors.append({"name": f"origin-{index}.json"})
		manifest = {"segments": [{"name": "common.json"}, *origin_descriptors, {"name": "aggregates.json"}],
			"candidates": manifest_candidates}
		weak_candidates = []
		live_candidate_counts_at_origin_load = []
		live_candidate_counts_at_frozen_load = []
		origin_loads = 0
		frozen_loads = 0

		def make_preflight_candidate(index, date):
			return TrackedCandidate({
				"origin": {"scheduleOrdinal": index, "sessionDate": date},
				"configurations": [{
					"configuration": {"windowIdentifier": f"W{config_index // 4 + 1:02d}",
						"experimentIdentifier": f"E{config_index % 4 + 1:02d}"},
					"eligibilityStatus": "Ineligible", "fittingSupport": None, "warmupSupport": None,
				} for config_index in range(16)],
			})

		def make_execution_candidate(index, date):
			return TrackedCandidate({
				"origin": {"scheduleOrdinal": index, "sessionDate": date},
				"configurations": [{
					"configurationIndex": config_index,
					"windowIdentifier": f"W{config_index // 4 + 1:02d}",
					"experimentIdentifier": f"E{config_index % 4 + 1:02d}",
					"status": "NotAttemptedPreflightExcluded",
				} for config_index in range(16)],
				"c01Comparisons": [], "populations": [],
			})

		def read_populated_segment(path, descriptor):
			nonlocal origin_loads, frozen_loads
			gc.collect()
			if Path(path).parent == bundle:
				index = origin_loads
				origin_loads += 1
				live_candidate_counts_at_origin_load.append(sum(reference() is not None
					for reference in weak_candidates))
				preflight_candidate = make_preflight_candidate(index, dates[index])
				execution_candidate = make_execution_candidate(index, dates[index])
				weak_candidates.extend((weakref.ref(preflight_candidate), weakref.ref(execution_candidate)))
				return {"scheduleOrdinal": index, "preflightCandidate": preflight_candidate,
					"executionCandidate": execution_candidate}
			index = frozen_loads
			frozen_loads += 1
			live_candidate_counts_at_frozen_load.append(sum(reference() is not None
				for reference in weak_candidates))
			candidate = make_preflight_candidate(index, dates[index])
			weak_candidates.append(weakref.ref(candidate))
			return {"candidate": candidate}

		weak_candidates = []
		with patch.object(segmented, "_read_segment", side_effect=read_populated_segment), \
				patch.object(pilot.preflight_reference, "_read_segment", side_effect=read_populated_segment):
			counts, _, traversal, _ = pilot._verify_pilot_origins(
				bundle, manifest, frozen_directory,
				{"segmentInventory": frozen_descriptors}, common, "L01")
		gc.collect()
		self.assertEqual(23, origin_loads)
		self.assertEqual(23, frozen_loads)
		self.assertEqual([0] * 23, live_candidate_counts_at_origin_load)
		self.assertEqual([2] * 23, live_candidate_counts_at_frozen_load)
		self.assertEqual(3, traversal["maximumRetainedCandidateTrees"])
		self.assertEqual(3, traversal["maximumRetainedCandidateReferences"])
		self.assertEqual(0, traversal["completeCandidateTreesRetainedAcrossOrigins"])
		self.assertEqual(0, sum(reference() is not None for reference in weak_candidates))
		self.assertEqual(368, counts["configurationSlots"])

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
