#!/usr/bin/env python3
"""Tests for the bounded C# parts-to-segment transport path."""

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

FIXTURE = SCRIPT_DIR.parent / "docs" / "evidence" / "A2_1_2_2A_3_0_fixtures" / "F03.json.gz"


class TransportPartsTests(unittest.TestCase):
	def setUp(self):
		self.scratch = Path(tempfile.mkdtemp(prefix="segmented-parts-tests-"))
		self.evidence = cf1.read_evidence(FIXTURE)

	def tearDown(self):
		shutil.rmtree(self.scratch, ignore_errors=True)

	def write_parts(self, name, origin_count=None):
		root = self.scratch / name
		(root / "origin-pairs").mkdir(parents=True)
		(root / "common.json").write_bytes(segmented._canonical_bytes(segmented._common_evidence(self.evidence)))
		preflight = self.evidence["preflight"]["candidates"]
		execution = self.evidence["execution"]["candidates"]
		count = len(preflight) if origin_count is None else origin_count
		for index in range(count):
			pair = {
				"scheduleOrdinal": index,
				"preflightCandidate": preflight[index],
				"executionCandidate": execution[index],
			}
			(root / "origin-pairs" / f"{index:04d}.json").write_bytes(segmented._canonical_bytes(pair))
		(root / "aggregates.json").write_bytes(segmented._canonical_bytes(
			{"aggregates": self.evidence["execution"]["aggregates"]}))
		return root

	def test_parts_directory_round_trip_matches_accepted_monolithic_conversion(self):
		parts = self.write_parts("parts")
		direct_path = self.scratch / "direct-bundle"
		converted_path = self.scratch / "converted-bundle"
		direct = segmented.create_bundle_from_parts_directory(parts, direct_path)
		converted = segmented.create_bundle(FIXTURE, converted_path)
		self.assertEqual(converted["identities"], direct["identities"])
		self.assertEqual(converted["segments"], direct["segments"])
		self.assertEqual(2, segmented.verify_bundle(direct_path)["origins"])

	def test_incomplete_or_reordered_parts_do_not_publish_a_bundle(self):
		incomplete = self.write_parts("incomplete", origin_count=1)
		destination = self.scratch / "incomplete-bundle"
		with self.assertRaisesRegex(segmented.TransportError, "origin-pair files are missing"):
			segmented.create_bundle_from_parts_directory(incomplete, destination)
		self.assertFalse(destination.exists())
		self.assertEqual([], list(self.scratch.glob("incomplete-bundle.partial-*")))

		reordered = self.write_parts("reordered")
		first = reordered / "origin-pairs" / "0000.json"
		second = reordered / "origin-pairs" / "0001.json"
		first_value = json.loads(first.read_text(encoding="utf-8"))
		second_value = json.loads(second.read_text(encoding="utf-8"))
		first.write_bytes(segmented._canonical_bytes(second_value))
		second.write_bytes(segmented._canonical_bytes(first_value))
		with self.assertRaisesRegex(segmented.TransportError, "incorrect candidate association"):
			segmented.create_bundle_from_parts_directory(reordered, self.scratch / "reordered-bundle")

	def test_oversized_direct_part_is_rejected_before_bundle_publication(self):
		parts = self.write_parts("oversized")
		with (parts / "common.json").open("wb") as stream:
			stream.truncate(segmented.MAX_EXPANDED_BYTES + 1)
		destination = self.scratch / "oversized-bundle"
		with self.assertRaisesRegex(segmented.TransportError, "exceeds 128 MiB"):
			segmented.create_bundle_from_parts_directory(parts, destination)
		self.assertFalse(destination.exists())

	def test_wrong_top_level_pair_ordinal_is_rejected(self):
		parts = self.write_parts("wrong-ordinal")
		path = parts / "origin-pairs" / "0001.json"
		pair = json.loads(path.read_text(encoding="utf-8"))
		pair["scheduleOrdinal"] = 0
		path.write_bytes(segmented._canonical_bytes(pair))
		with self.assertRaisesRegex(segmented.TransportError, "incorrect candidate association"):
			segmented.create_bundle_from_parts_directory(parts, self.scratch / "wrong-ordinal-bundle")


if __name__ == "__main__":
	unittest.main()
