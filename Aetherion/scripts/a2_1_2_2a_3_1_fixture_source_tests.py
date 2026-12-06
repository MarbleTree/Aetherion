#!/usr/bin/env python3
"""Focused tests for the standalone A2.1.2.2a.3.1 fixture-source utility."""

from __future__ import annotations

import copy
import hashlib
import unittest

import a2_1_2_2a_3_1_fixture_source as source


class LongHistoryFixtureSourceTests(unittest.TestCase):
	@classmethod
	def setUpClass(cls) -> None:
		cls.date_bytes, cls.files, cls.manifest = source._build_bundle()
		cls.manifest_bytes = source._canonical_manifest_bytes(cls.manifest)

	def test_calendar_has_exact_length_closure_and_protocol_anchors(self) -> None:
		dates = source.generate_session_dates()
		self.assertEqual(517, len(dates))
		self.assertEqual(517, len(set(dates)))
		for ordinal, expected_date in source.ANCHORS.items():
			self.assertEqual(expected_date, dates[ordinal])
		self.assertNotIn("2023-04-03", dates)
		self.assertEqual(dates, self.date_bytes.decode("ascii").splitlines())
		self.assertTrue(self.date_bytes.endswith(b"\n"))
		self.assertNotIn(b"\r", self.date_bytes)
		self.assertEqual(hashlib.sha256(self.date_bytes).hexdigest(), self.manifest["calendar"]["dateListSha256"])

	def test_formulas_and_xorshift_outputs_are_frozen_at_expected_coordinates(self) -> None:
		l02 = source.generate_values("L02")
		l03 = source.generate_values("L03")
		l07 = source.generate_values("L07")
		l08 = source.generate_values("L08")
		l09 = source.generate_values("L09")
		l14 = source.generate_values("L14")
		self.assertEqual(227.75, float(l02[511]))
		self.assertEqual(52.25, float(l03[511]))
		self.assertEqual([170, 100, 155], [int(l07[index]) for index in (150, 160, 320)])
		self.assertEqual([120, 128], [int(l08[index]) for index in (149, 150)])
		self.assertEqual([147.25, 147.50, 110.00], [float(l09[index]) for index in (149, 150, 300)])
		self.assertEqual([130.45, 136.50], [float(l14[index]) for index in (209, 210)])
		word = source.xorshift32_values(0xD1D1D1D1, 1, 2001, 1000)[0]
		state = 0xD1D1D1D1
		state ^= (state << 13) & 0xFFFFFFFF
		state &= 0xFFFFFFFF
		state ^= state >> 17
		state &= 0xFFFFFFFF
		state ^= (state << 5) & 0xFFFFFFFF
		state &= 0xFFFFFFFF
		self.assertEqual((state % 2001) - 1000, word)
		self.assertEqual(source.generate_values("L11"), source.generate_values("L11"))

	def test_variants_have_independent_physical_and_eligible_mappings(self) -> None:
		by_key = {(item["fixtureId"], item["variantId"]): item for item in self.manifest["sources"]}
		baseline = by_key[("L01", "baseline")]["expectedSourceRowMapping"]
		compressed = by_key[("L01", "compressed-d180")]["expectedSourceRowMapping"]
		delayed = by_key[("L01", "delayed-d249")]["expectedSourceRowMapping"]
		self.assertEqual((182, 180), (baseline[180]["expectedPhysicalSourceRow"], baseline[180]["eligibleObservationCoordinate"]))
		self.assertEqual((None, None), (compressed[180]["expectedPhysicalSourceRow"], compressed[180]["eligibleObservationCoordinate"]))
		self.assertEqual((182, 180), (compressed[181]["expectedPhysicalSourceRow"], compressed[181]["eligibleObservationCoordinate"]))
		self.assertEqual((251, 249), (delayed[249]["expectedPhysicalSourceRow"], delayed[249]["eligibleObservationCoordinate"]))
		self.assertEqual(511, len([row for row in compressed if row["expectedPhysicalSourceRow"] is not None]))
		self.assertEqual(512, len([row for row in baseline if row["expectedPhysicalSourceRow"] is not None]))

	def test_every_source_and_manifest_recompute_and_verify(self) -> None:
		self.assertEqual(45, len(self.files))
		source.validate_bundle(self.date_bytes, self.manifest_bytes, self.files)
		self.assertEqual("pending-production-import", self.manifest["sourceContract"]["datasetFingerprint"]["status"])
		self.assertIsNone(self.manifest["sourceContract"]["datasetFingerprint"]["value"])
		self.assertEqual("pending-production-import", self.manifest["sourceContract"]["importIdentity"]["status"])
		self.assertIsNone(self.manifest["sourceContract"]["importIdentity"]["value"])
		self.assertTrue(self.manifest["sourceContract"]["targetsAreMetadataOnly"])

	def test_verifier_rejects_source_or_mapping_tampering(self) -> None:
		filename = "L01.csv"
		corrupted = dict(self.files)
		corrupted[filename] = corrupted[filename].replace(b",1000,", b",1001,", 1)
		with self.assertRaises(source.FixtureVerificationError):
			source.validate_bundle(self.date_bytes, self.manifest_bytes, corrupted)

		changed_manifest = copy.deepcopy(self.manifest)
		changed_manifest["sources"][0]["expectedSourceRowMapping"][0]["expectedPhysicalSourceRow"] += 1
		with self.assertRaises(source.FixtureVerificationError):
			source.validate_bundle(self.date_bytes, source._canonical_manifest_bytes(changed_manifest), self.files)

	def test_delayed_timestamp_only_changes_the_declared_observation(self) -> None:
		normal = self.files["L01.csv"].decode("utf-8")
		delayed = self.files["L01-delayed-d249.csv"].decode("utf-8")
		self.assertEqual(1, normal.count("2022-12-29T22:00:00Z"))
		self.assertEqual(1, delayed.count("2023-01-03T23:00:00Z"))
		normal_other_rows = [line for line in normal.splitlines() if not line.startswith("2022-12-29,")]
		delayed_other_rows = [line for line in delayed.splitlines() if not line.startswith("2022-12-29,")]
		self.assertEqual(normal_other_rows, delayed_other_rows)


if __name__ == "__main__":
	unittest.main()
