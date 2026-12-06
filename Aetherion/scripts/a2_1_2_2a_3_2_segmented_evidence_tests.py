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

	def test_round_trip_and_reference_equivalence_for_accepted_fixtures(self):
		for fixture in FIXTURES:
			with self.subTest(fixture=fixture):
				source = FIXTURE_DIR / (fixture + ".json.gz")
				bundle = self.scratch / (fixture + "-bundle")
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
				del monolithic
				gc.collect()
				manifest = segmented.create_bundle(source, bundle)
				result = segmented.verify_bundle(bundle)
				self.assertEqual(fixture, result["fixtureId"])
				self.assertEqual(monolithic_origins, result["origins"])
				self.assertEqual(monolithic_cells, result["successfulCells"])
				self.assertEqual(1872, result["aggregateCount"])
				self.assertEqual(manifest["identities"]["experiment"], result["experimentIdentity"])
				self.assertEqual(expected_identities, result["identities"])
				self.assertEqual(expected_aggregate_inventory, manifest["aggregateInventory"])
				self.assertEqual(expected_operation_count, result["numericalOperationCount"])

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
		with self.assertRaises((segmented.TransportError, cf1.EvidenceError)):
			segmented.verify_bundle(bundle)


if __name__ == "__main__":
	unittest.main()
