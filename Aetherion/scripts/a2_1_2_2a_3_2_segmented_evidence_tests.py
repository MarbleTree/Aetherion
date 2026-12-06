import copy
import gc
import gzip
import hashlib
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
import a2_1_2_2a_3_2_segmented_evidence as segmented

FIXTURE_DIR = SCRIPT_DIR.parent / "docs" / "evidence" / "A2_1_2_2A_3_0_fixtures"
FIXTURES = ("F02", "F03", "F04-late", "F05-delayed")


class SegmentedEvidenceTests(unittest.TestCase):
	def setUp(self):
		self.scratch = Path(tempfile.mkdtemp(prefix="segmented-cf1-tests-", dir=SCRIPT_DIR))

	def tearDown(self):
		shutil.rmtree(self.scratch, ignore_errors=True)

	def bundle(self, fixture="F02", name="bundle"):
		bundle = self.scratch / name
		source = FIXTURE_DIR / (fixture + ".json.gz")
		return bundle, segmented.create_bundle(source, bundle)

	@staticmethod
	def read_manifest(bundle):
		return json.loads((bundle / segmented.MANIFEST_FILE).read_text(encoding="utf-8"))

	@staticmethod
	def write_manifest(bundle, manifest):
		(bundle / segmented.MANIFEST_FILE).write_bytes(
			segmented._canonical_bytes(manifest) + b"\n")

	def reseal(self, bundle, manifest):
		segmented.reseal_manifest(manifest)
		self.write_manifest(bundle, manifest)

	def replace_segment(self, bundle, manifest, segment_index, value):
		descriptor = manifest["segments"][segment_index]
		payload = segmented._canonical_bytes(value)
		compressed = gzip.compress(payload, compresslevel=9, mtime=0)
		(bundle / descriptor["name"]).write_bytes(compressed)
		descriptor["compressedBytes"] = len(compressed)
		descriptor["expandedBytes"] = len(payload)
		descriptor["sha256"] = hashlib.sha256(payload).hexdigest()

	def reseal_aggregate_evidence(self, bundle, manifest, aggregate_data):
		self.replace_segment(bundle, manifest, len(manifest["segments"]) - 1, aggregate_data)
		accepted = cf1.accepted_aggregate_inventory()
		manifest["aggregateInventory"] = {
			"count": len(aggregate_data["aggregates"]),
			"keysSha256": segmented._digest(accepted),
			"recordsSha256": segmented._digest(aggregate_data["aggregates"]),
		}
		manifest["identities"]["aggregate"] = segmented._identity(
			"aetherion.a2.segmented-aggregate-evidence.v1", manifest["aggregateInventory"])
		self.reseal(bundle, manifest)

	def test_round_trip_and_reference_equivalence_for_accepted_fixtures(self):
		for fixture in FIXTURES:
			with self.subTest(fixture=fixture):
				source = FIXTURE_DIR / (fixture + ".json.gz")
				converted_bundle = self.scratch / (fixture + "-converted")
				bundle = self.scratch / (fixture + "-direct")
				converted_manifest = segmented.create_bundle(source, converted_bundle)
				monolithic = cf1.read_evidence(source)
				monolithic_origins = len(monolithic["execution"]["candidates"])
				monolithic_cells = sum(cell["status"] == "Succeeded"
					for candidate in monolithic["execution"]["candidates"]
					for cell in candidate["configurations"])
				expected_identities = {
					"specification": monolithic["preflight"]["specification"]["specificationIdentity"],
					"preflight": monolithic["preflight"]["preflightIdentity"],
					"executionPolicy": monolithic["execution"]["executionPolicyIdentity"],
					"numericalResult": monolithic["execution"]["numericalResultIdentity"],
					"resultContent": monolithic["execution"]["resultContentIdentity"],
				}
				expected_aggregate_inventory = segmented._aggregate_inventory(monolithic)
				expected_identities["aggregate"] = segmented._identity(
					"aetherion.a2.segmented-aggregate-evidence.v1", expected_aggregate_inventory)
				expected_operation_count = len(monolithic["execution"]["numericalOperations"])
				if fixture == "F02":
					self.assertEqual(1, monolithic_origins)
				elif fixture == "F03":
					self.assertGreater(monolithic_origins, 1)
				elif fixture == "F04-late":
					operation_states = [item["status"] for item in monolithic["execution"]["numericalOperations"]]
					self.assertIn("AttemptedFailed", operation_states)
					self.assertIn("NotAttempted", operation_states)
				elif fixture == "F05-delayed":
					delayed_row = next(row for row in monolithic["source"]["observations"]
						if row["availableAtUtc"].startswith("2023-01-03T23:00:00"))
					def mapped_source_rows(candidate):
						return {mapping["sourceRowNumber"] for cell in candidate["configurations"]
							for support in (cell["fittingSupport"], cell["warmupSupport"]) if support
							for mapping in (support.get("fittingMappings", []) + support.get("mappings", []))}
					self.assertNotIn(delayed_row["sourceRowNumber"], mapped_source_rows(monolithic["preflight"]["candidates"][0]))
					self.assertIn(delayed_row["sourceRowNumber"], mapped_source_rows(monolithic["preflight"]["candidates"][1]))
				direct_manifest = segmented.create_bundle_from_parts(
					segmented._common_evidence(monolithic),
					zip(monolithic["preflight"]["candidates"], monolithic["execution"]["candidates"]),
					monolithic["execution"]["aggregates"], bundle)
				self.assertEqual(converted_manifest["identities"], direct_manifest["identities"])
				self.assertEqual(converted_manifest["candidates"], direct_manifest["candidates"])
				self.assertEqual(converted_manifest["aggregateInventory"], direct_manifest["aggregateInventory"])
				self.assertEqual(converted_manifest["segments"], direct_manifest["segments"])
				del monolithic
				gc.collect()
				result = segmented.verify_bundle(bundle)
				self.assertEqual(fixture, result["fixtureId"])
				self.assertEqual(monolithic_origins, result["origins"])
				self.assertEqual(monolithic_cells, result["successfulCells"])
				self.assertEqual(1872, result["aggregateCount"])
				self.assertEqual(direct_manifest["identities"]["experiment"], result["experimentIdentity"])
				self.assertEqual(expected_identities, result["identities"])
				self.assertEqual(expected_aggregate_inventory, direct_manifest["aggregateInventory"])
				self.assertEqual(expected_operation_count, result["numericalOperationCount"])
				self.assertLessEqual(result["diagnostics"]["candidateSegmentLoadsByPhase"].get(
					"aggregateVerification", 0), monolithic_origins if monolithic_origins else 0)

	def test_candidate_views_retain_only_one_origin_pair(self):
		bundle, manifest = self.bundle("F03")
		store = segmented._CandidatePairStore(bundle, manifest["segments"], manifest["candidates"])
		preflight = segmented._CandidateSequence(store, 0)
		execution = segmented._CandidateSequence(store, 1)
		self.assertEqual(len(manifest["candidates"]), len(preflight))
		first_preflight = preflight[0]
		first_execution = execution[0]
		self.assertIs(first_preflight, store.cached_pair[0])
		self.assertIs(first_execution, store.cached_pair[1])
		preflight[1]
		self.assertEqual(1, store.cached_index)
		self.assertIsNot(first_preflight, store.cached_pair[0])

	def test_aggregate_pass_loads_each_origin_once_independent_of_inventory_size(self):
		inventory = cf1.accepted_aggregate_inventory()
		candidate_count = 23
		candidates = [{"origin": {"scheduleOrdinal": index}} for index in range(candidate_count)]
		population_keys = {item["populationKey"] for item in inventory}
		population_model = {index: {key: {"eligible": True, "state": "Succeeded"}
			for key in population_keys} for index in range(candidate_count)}
		one = cf1.binary64_evidence_value(1.0)
		def run_pass(descriptors):
			aggregates = [{
				"aggregateKey": item["aggregateKey"], "originValues": [
					{"candidateOrdinal": index, "state": "Available", "value": copy.deepcopy(one), "reasonCode": None}
					for index in range(candidate_count)],
				"expectedOrigins": candidate_count, "eligibleOrigins": candidate_count,
				"attemptedOrigins": candidate_count, "successfulOrigins": candidate_count,
				"failedOrigins": 0, "excludedOrigins": 0, "notAttemptedOrigins": 0,
				"definedOrigins": candidate_count, "undefinedOrigins": 0, "unavailableOrigins": 0,
				"coverageNumerator": candidate_count, "coverageDenominator": candidate_count,
				"coverage": 1.0, "summaryStatus": "Available", "summaryFailureCode": None,
				"mean": copy.deepcopy(one), "minimum": copy.deepcopy(one), "maximum": copy.deepcopy(one),
			} for item in descriptors]
			class CountingStore:
				def __init__(self):
					self.candidates = candidates
					self.cached_index = None
					self.cached_pair = None
					self.loads = 0
				def get(self, index):
					if index != self.cached_index:
						self.cached_index = index
						self.cached_pair = (candidates[index], candidates[index])
						self.loads += 1
					return self.cached_pair
			store = CountingStore()
			sequence = segmented._CandidateSequence(store, 1)
			evidence = {"execution": {"candidates": sequence, "aggregates": aggregates}}
			with patch.object(cf1, "_aggregate_source_value", return_value=("Available", one, None)):
				cf1.verify_aggregate_operands(evidence, population_model, descriptors)
			return store.loads
		self.assertEqual(candidate_count, run_pass(inventory[:1]))
		self.assertEqual(candidate_count, run_pass(inventory))

	def test_local_context_identity_verification_does_not_rescan_origin_segments(self):
		bundle, manifest = self.bundle("F03")
		diagnostics = segmented.VerificationDiagnostics()
		store = segmented._CandidatePairStore(bundle, manifest["segments"], manifest["candidates"], diagnostics)
		preflight = segmented._CandidateSequence(store, 0)
		execution = segmented._CandidateSequence(store, 1)
		preflight_candidate = preflight[1]
		execution_candidate = execution[1]
		evidence = segmented._read_segment(bundle / manifest["segments"][0]["name"],
			manifest["segments"][0])
		evidence["execution"]["candidates"] = execution
		with diagnostics.phase("localContextIdentityVerification"):
			cf1.verify_local_context_identities(evidence, preflight_candidate, execution_candidate, diagnostics)
		self.assertEqual(1, sum(diagnostics.candidate_loads_by_segment.values()))
		self.assertEqual(0, diagnostics.candidate_loads_by_phase.get("localContextIdentityVerification", 0))

	def test_direct_export_does_not_publish_incomplete_experiment(self):
		evidence = cf1.read_evidence(FIXTURE_DIR / "F03.json.gz")
		bundle = self.scratch / "incomplete-direct"
		origin_pair = next(zip(evidence["preflight"]["candidates"], evidence["execution"]["candidates"]))
		with self.assertRaisesRegex(segmented.TransportError, "origin evidence is incomplete"):
			segmented.create_bundle_from_parts(segmented._common_evidence(evidence), [origin_pair],
				evidence["execution"]["aggregates"], bundle)
		self.assertFalse(bundle.exists())
		self.assertEqual([], list(self.scratch.glob("incomplete-direct.partial-*")))

	def test_rejects_compressed_and_expanded_size_limits(self):
		bundle, manifest = self.bundle()
		descriptor = manifest["segments"][0]
		(bundle / descriptor["name"]).write_bytes(b"x" * (segmented.MAX_COMPRESSED_BYTES + 1))
		with self.assertRaisesRegex(segmented.TransportError, "compressed segment exceeds"):
			segmented.verify_bundle(bundle)

		bundle, manifest = self.bundle(name="expanded-limit")
		descriptor = manifest["segments"][0]
		bomb = gzip.compress(b"x" * (segmented.MAX_EXPANDED_BYTES + 1), compresslevel=9, mtime=0)
		(bundle / descriptor["name"]).write_bytes(bomb)
		descriptor["compressedBytes"] = len(bomb)
		self.reseal(bundle, manifest)
		with self.assertRaisesRegex(segmented.TransportError, "expanded segment exceeds"):
			segmented.verify_bundle(bundle)

	def test_rejects_truncation_missing_duplicate_reordered_and_unexpected_segments(self):
		bundle, manifest = self.bundle()
		descriptor = manifest["segments"][0]
		path = bundle / descriptor["name"]
		path.write_bytes(path.read_bytes()[:-7])
		descriptor["compressedBytes"] = path.stat().st_size
		self.reseal(bundle, manifest)
		with self.assertRaisesRegex(segmented.TransportError, "truncated gzip|invalid or truncated"):
			segmented.verify_bundle(bundle)

		bundle, manifest = self.bundle(name="missing")
		(bundle / manifest["segments"][1]["name"]).unlink()
		with self.assertRaisesRegex(segmented.TransportError, "missing segment"):
			segmented.verify_bundle(bundle)

		bundle, manifest = self.bundle(name="duplicate")
		manifest["segments"].insert(2, copy.deepcopy(manifest["segments"][1]))
		self.reseal(bundle, manifest)
		with self.assertRaisesRegex(segmented.TransportError, "missing, duplicated, unexpected, or reordered"):
			segmented.verify_bundle(bundle)

		bundle, manifest = self.bundle(name="reordered")
		manifest["segments"][1], manifest["segments"][2] = manifest["segments"][2], manifest["segments"][1]
		self.reseal(bundle, manifest)
		with self.assertRaisesRegex(segmented.TransportError, "missing, duplicated, unexpected, or reordered"):
			segmented.verify_bundle(bundle)

		bundle, _ = self.bundle(name="unexpected")
		(bundle / "extra.json.gz").write_bytes(b"unexpected")
		with self.assertRaisesRegex(segmented.TransportError, "unexpected segment file"):
			segmented.verify_bundle(bundle)

	def test_rejects_digest_and_hash_consistent_candidate_association_mutations(self):
		bundle, manifest = self.bundle()
		manifest["segments"][0]["sha256"] = "0" * 64
		self.reseal(bundle, manifest)
		with self.assertRaisesRegex(segmented.TransportError, "segment digest mismatch"):
			segmented.verify_bundle(bundle)

		bundle, manifest = self.bundle(name="wrong-candidate")
		descriptor = manifest["segments"][1]
		with gzip.open(bundle / descriptor["name"], "rt", encoding="utf-8") as stream:
			origin = json.load(stream)
		origin["scheduleOrdinal"] = 999
		self.replace_segment(bundle, manifest, 1, origin)
		self.reseal(bundle, manifest)
		with self.assertRaisesRegex(segmented.TransportError, "wrong candidate|incorrect origin association"):
			segmented.verify_bundle(bundle)

	def test_rejects_altered_aggregate_and_complete_experiment_identities(self):
		bundle, manifest = self.bundle()
		manifest["identities"]["aggregate"] = "aetherion.a2.segmented-aggregate-evidence.v1:" + "0" * 64
		self.reseal(bundle, manifest)
		with self.assertRaisesRegex(segmented.TransportError, "aggregate identity differs"):
			segmented.verify_bundle(bundle)

		bundle, manifest = self.bundle(name="experiment-identity")
		manifest["identities"]["experiment"] = "aetherion.a2.segmented-cf1-experiment.v1:" + "0" * 64
		manifest["manifestIdentity"] = segmented._manifest_identity(manifest)
		self.write_manifest(bundle, manifest)
		with self.assertRaisesRegex(segmented.TransportError, "complete experiment identity mismatch"):
			segmented.verify_bundle(bundle)

	def test_rejects_hash_consistent_semantic_aggregate_mutation(self):
		bundle, manifest = self.bundle()
		descriptor = manifest["segments"][-1]
		with gzip.open(bundle / descriptor["name"], "rt", encoding="utf-8") as stream:
			aggregate_data = json.load(stream)
		operand = aggregate_data["aggregates"][0]["originValues"][0]["value"]
		operand["value"] = "64"
		operand["bits"] = "4050000000000000"
		self.reseal_aggregate_evidence(bundle, manifest, aggregate_data)
		with self.assertRaises((segmented.TransportError, cf1.EvidenceError)):
			segmented.verify_bundle(bundle)

	def test_rejects_hash_consistent_wrong_comparison_association(self):
		bundle, manifest = self.bundle()
		descriptor = manifest["segments"][1]
		with gzip.open(bundle / descriptor["name"], "rt", encoding="utf-8") as stream:
			origin = json.load(stream)
		origin["executionCandidate"]["c01Comparisons"][0]["populationKey"] = "P-C01-W02-FOURWAY"
		self.replace_segment(bundle, manifest, 1, origin)
		self.reseal(bundle, manifest)
		with self.assertRaisesRegex(cf1.EvidenceError, "C01 source comparison is associated with the wrong pair"):
			segmented.verify_bundle(bundle)

	def test_rejects_hash_consistent_aggregate_association_and_summary_mutations(self):
		bundle, manifest = self.bundle()
		descriptor = manifest["segments"][-1]
		with gzip.open(bundle / descriptor["name"], "rt", encoding="utf-8") as stream:
			aggregate_data = json.load(stream)
		aggregate_data["aggregates"][0]["populationKey"] = "P-MATRIX16-REALIZED"
		self.reseal_aggregate_evidence(bundle, manifest, aggregate_data)
		with self.assertRaisesRegex(cf1.EvidenceError, "population association"):
			segmented.verify_bundle(bundle)

		bundle, manifest = self.bundle(name="aggregate-summary")
		descriptor = manifest["segments"][-1]
		with gzip.open(bundle / descriptor["name"], "rt", encoding="utf-8") as stream:
			aggregate_data = json.load(stream)
		aggregate_data["aggregates"][0]["mean"] = 123.0
		self.reseal_aggregate_evidence(bundle, manifest, aggregate_data)
		with self.assertRaises((segmented.TransportError, cf1.EvidenceError)):
			segmented.verify_bundle(bundle)

	def test_rejects_missing_or_duplicated_origin_aggregate_contribution(self):
		for replacement, label in (([], "missing-origin"), ("duplicate", "duplicate-origin")):
			bundle, manifest = self.bundle(name=label)
			descriptor = manifest["segments"][-1]
			with gzip.open(bundle / descriptor["name"], "rt", encoding="utf-8") as stream:
				aggregate_data = json.load(stream)
			origin_values = aggregate_data["aggregates"][0]["originValues"]
			if replacement == "duplicate":
				origin_values.append(copy.deepcopy(origin_values[0]))
			else:
				aggregate_data["aggregates"][0]["originValues"] = replacement
			self.reseal_aggregate_evidence(bundle, manifest, aggregate_data)
			with self.assertRaisesRegex(cf1.EvidenceError, "associations are missing or duplicated"):
				segmented.verify_bundle(bundle)


if __name__ == "__main__":
	unittest.main()
