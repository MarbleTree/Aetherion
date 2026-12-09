import hashlib
import json
import math
from pathlib import Path
import tempfile
import unittest

import analysis
import refinement_r1 as r1


class WaveformRefinementTests(unittest.TestCase):
	def _linear_fixture(self, fixture="L02"):
		ordinals = (0, 1, 3, 4)
		dates = {ordinal: f"2024-01-{ordinal + 1:02d}" for ordinal in ordinals}
		date_to_ordinal = {date: ordinal for ordinal, date in dates.items()}
		source_rows = {}
		fitting = []
		for physical_row, ordinal in enumerate(ordinals, start=2):
			value = r1._source_formula(fixture, ordinal)
			provider = f"test-source:{ordinal}"
			source_rows[(fixture, "baseline", physical_row)] = {
				"Date": dates[ordinal], "ProviderRevisionId": provider, "AdjustedClose": repr(value)}
			fitting.append({"fixtureId": fixture, "variantId": "baseline", "windowIdentifier": "W04",
				"transformationIdentifier": "E01", "seriesRole": "original-fitting",
				"scheduledSessionOrdinal": str(ordinal), "sessionDate": dates[ordinal], "value": repr(value),
				"sourceRowNumber": str(physical_row), "providerRevisionIdentifier": provider})
		outputs = []
		residuals = []
		means = []
		for local_index, end in enumerate(ordinals[1:]):
			end_index = ordinals.index(end)
			operands = [fitting[end_index - 1], fitting[end_index]]
			mean = math.fsum(float(row["value"]) for row in operands) / 2
			means.append(mean)
			base = {"fixtureId": fixture, "variantId": "baseline", "scheduledOriginIndex": "22",
				"windowIdentifier": "W04", "transformationIdentifier": "E02", "localPointIndex": str(local_index),
				"scheduledSessionOrdinal": str(end), "sessionDate": dates[end],
				"sourceRowNumber": operands[-1]["sourceRowNumber"],
				"providerRevisionIdentifier": operands[-1]["providerRevisionIdentifier"]}
			outputs.append({**base, "seriesRole": "transformed-level", "value": repr(mean)})
			endpoint = float(operands[-1]["value"])
			residuals.append({**base, "seriesRole": "endpoint-aligned-residual", "value": repr(endpoint - mean)})
		differences = []
		for domain, order in (("FirstDifferences", 1), ("SecondDifferences", 2)):
			for index in range(len(means) - order):
				stencil = outputs[index:index + order + 1]
				if order == 1:
					value = means[index + 1] - means[index]
				else:
					value = means[index + 2] - 2 * means[index + 1] + means[index]
				point = stencil[-1]
				differences.append({"fixtureId": fixture, "variantId": "baseline", "windowIdentifier": "W04",
					"transformationIdentifier": "E02", "domain": domain, "seriesStatus": "Available",
					"localPointIndex": str(index), "localNumericalIndex": str(index),
					"scheduledSessionOrdinal": point["scheduledSessionOrdinal"],
					"sessionDate": point["sessionDate"], "sourceRowNumber": point["sourceRowNumber"],
					"providerRevisionIdentifier": point["providerRevisionIdentifier"], "value": repr(value)})
		return fitting + outputs, residuals, differences, source_rows, date_to_ordinal

	def test_checks_every_available_waveform_point_and_derivative_stencil(self):
		levels, residuals, differences, sources, dates = self._linear_fixture()
		key = {("L02", "baseline", "W04", "E02")}
		checks = r1.build_waveform_checks(levels, residuals, differences, sources, dates, key)
		self.assertEqual(9, len(checks))
		self.assertEqual({"Levels": 3, "EndpointAlignedResiduals": 3,
			"FirstDifferences": 2, "SecondDifferences": 1},
			{domain: sum(row["domain"] == domain for row in checks) for domain in
				("Levels", "EndpointAlignedResiduals", "FirstDifferences", "SecondDifferences")})
		self.assertTrue(all(row["checkStatus"] == "Consistent" for row in checks))
		self.assertEqual(["100.125", "100.5", "100.875"],
			[row["expectedValue"] for row in checks if row["domain"] == "Levels"])

	def test_contiguity_uses_full_sma_operands_and_scheduled_ordinals(self):
		levels, residuals, differences, sources, dates = self._linear_fixture()
		checks = r1.build_waveform_checks(levels, residuals, differences, sources, dates,
			{("L02", "baseline", "W04", "E02")})
		gap_level = next(row for row in checks if row["domain"] == "Levels" and
			row["endpointSessionOrdinal"] == "3")
		self.assertEqual("support-qualified: actual mapped operands contain a scheduled-session gap",
			gap_level["supportQualification"])
		self.assertEqual("actual mapped frozen-source SMA operands", gap_level["formulaApplicability"])
		self.assertEqual("[1,3]", gap_level["expectedScheduledSessionOrdinalsJson"])
		first_difference = next(row for row in checks if row["domain"] == "FirstDifferences" and
			row["localPointIndex"] == "0")
		self.assertEqual("0.375", first_difference["expectedValue"])
		self.assertEqual(analysis.NULL, first_difference["closedFormValue"])
		self.assertIn("support-qualified:", first_difference["supportQualification"])
		self.assertEqual("[3,4]", first_difference["derivativeStencilSourceRowsJson"])
		self.assertEqual(["1", "3"], [row["scheduledSessionOrdinal"] for row in
			json.loads(gap_level["expectedSourceMappingsJson"])])
		self.assertEqual(["2024-01-02", "2024-01-04"], [row["sessionDate"] for row in
			json.loads(gap_level["expectedSourceMappingsJson"])])

	def test_alternating_parity_uses_scheduled_session_not_compacted_index(self):
		levels, residuals, differences, sources, dates = self._linear_fixture("L04")
		checks = r1.build_waveform_checks(levels, residuals, differences, sources, dates,
			{("L04", "baseline", "W04", "E02")})
		at_odd_gap_endpoint = next(row for row in checks if row["domain"] == "Levels" and
			row["endpointSessionOrdinal"] == "3")
		self.assertEqual("118.0", at_odd_gap_endpoint["expectedValue"])
		self.assertEqual(analysis.NULL, at_odd_gap_endpoint["closedFormValue"])
		self.assertEqual("[1,3]", at_odd_gap_endpoint["expectedScheduledSessionOrdinalsJson"])

	def test_periodic_source_representation_bound_is_separate_from_accepted_tolerance(self):
		bound = r1._source_representation_bound("SecondDifferences")
		self.assertAlmostEqual(2.000004e-6, bound)
		row = {"fixtureId": "L06", "variantId": "baseline", "scheduledOriginIndex": "22",
			"localPointIndex": "0", "scheduledSessionOrdinal": "10", "sourceRowNumber": "11", "value": "1.25"}
		check = r1._make_check("L06", "baseline", "W02", "E03", "SecondDifferences", row,
			1.25, 1.25 + 0.4e-6, 1.25, None, [row], [row], "contiguous scheduled-session support",
			"mapped periodic components", "Available")
		self.assertEqual("Consistent", check["checkStatus"])
		self.assertLess(float(check["acceptedTolerance"]), float(check["sourceRepresentationBound"]))
		outside = r1._make_check("L06", "baseline", "W02", "E03", "SecondDifferences", row,
			1.25, 1.25 + 2.1e-6, 1.25, None, [row], [row], "contiguous scheduled-session support",
			"mapped periodic components", "Available")
		self.assertEqual("Unexpected", outside["checkStatus"])


class C01PopulationProjectionTests(unittest.TestCase):
	def setUp(self):
		self.d04 = [{"fixtureId": "L01", "variantId": "baseline", "scheduleOrdinal": "22",
			"windowIdentifier": "W02", "transformationIdentifier": "E02",
			"metricIdentifier": analysis.METRIC_C01_RATIO, "populationKey": "P-C01-W02-E01-E02",
			"populationRole": "pair-specific-supplementary", "sharedPrimaryPopulationKey": "P-C01-W02-FOURWAY",
			"valueJson": analysis.NULL, "status": "MathematicallyUndefined", "expectedCount": "125",
			"realizedCount": "125", "directionContingencyJson": analysis.NULL,
			"supportEvidenceJson": '[{"expectedSupportIdentity":"expected","identity":"realized","role":"C01Pair"}]',
			"_sourceDataset": "D04", "_sourceRowNumber": "17"}]
		self.d07 = [{"fixtureId": "L01", "variantId": "baseline", "scheduleOrdinal": "22",
			"populationKey": "P-C01-W02-FOURWAY", "supportRole": "complete-fourway-primary",
			"expectedEligible": "true", "realizedMember": "true", "realizedState": "Succeeded",
			"expectedPopulationIdentity": "expected-primary", "realizedPopulationIdentity": "realized-primary",
			"_sourceRowNumber": "29"}]

	def test_primary_projection_joins_d07_without_overwriting_d04_source_association(self):
		primary = analysis._c01_population_view(self.d04, self.d07, "complete-fourway-primary")[0]
		pair = analysis._c01_population_view(self.d04, self.d07, "pair-specific-supplementary")[0]
		self.assertEqual("complete-fourway-primary", primary["populationRole"])
		self.assertEqual("P-C01-W02-FOURWAY", primary["viewPopulationKey"])
		self.assertEqual("P-C01-W02-E01-E02", primary["populationKey"])
		self.assertEqual("17", primary["_sourceRowNumber"])
		self.assertEqual("29", primary["primaryD07SourceRow"])
		self.assertEqual("expected-primary", primary["primaryExpectedPopulationIdentity"])
		self.assertEqual("MathematicallyUndefined", primary["viewStatus"])
		self.assertEqual(analysis.NULL, primary["viewValueJson"])
		self.assertEqual("pair-specific-supplementary", pair["populationRole"])
		self.assertEqual("MathematicallyUndefined", pair["viewStatus"])
		self.assertEqual("125", pair["viewExpectedCount"])

	def test_primary_nonmember_is_explicit_unavailable_and_never_uses_supplementary_value(self):
		self.d07[0]["realizedMember"] = "false"
		self.d07[0]["realizedState"] = "Excluded"
		primary = analysis._c01_population_view(self.d04, self.d07, "complete-fourway-primary")[0]
		pair = analysis._c01_population_view(self.d04, self.d07, "pair-specific-supplementary")[0]
		self.assertEqual("Unavailable", primary["viewStatus"])
		self.assertEqual(analysis.NULL, primary["viewValueJson"])
		self.assertEqual(analysis.NULL, primary["viewExpectedCount"])
		self.assertEqual("MathematicallyUndefined", pair["viewStatus"])

	def test_primary_chart_value_is_a_gap_without_supplementary_backfill(self):
		self.d04[0].update(valueJson=json.dumps({"value": 0.25}), status="Available")
		self.d07[0]["realizedMember"] = "false"
		self.d07[0]["realizedState"] = "Excluded"
		primary = analysis._c01_population_view(self.d04, self.d07, "complete-fourway-primary")[0]
		pair = analysis._c01_population_view(self.d04, self.d07, "pair-specific-supplementary")[0]
		self.assertIsNone(r1._value_for_view(primary))
		self.assertEqual(0.25, r1._value_for_view(pair))

	def test_primary_projection_rejects_missing_or_incorrect_d07_association(self):
		with self.assertRaisesRegex(ValueError, "no accepted D07 membership"):
			analysis._c01_population_view(self.d04, [], "complete-fourway-primary")
		self.d07[0]["supportRole"] = "pair-specific-supplementary"
		with self.assertRaisesRegex(ValueError, "unexpected D07 support role"):
			analysis._c01_population_view(self.d04, self.d07, "complete-fourway-primary")


class R1ProvenanceTests(unittest.TestCase):
	def test_r1_tables_and_manifest_are_deterministic_and_integrity_checked(self):
		rows = [{"fixtureId": "L01", "value": "0"}, {"fixtureId": "L02", "value": analysis.NULL}]
		with tempfile.TemporaryDirectory() as temp:
			root = Path(temp)
			first = root / "first"
			second = root / "second"
			first.mkdir()
			second.mkdir()
			names = ("r1_analytical_verification.csv.gz", "r1_analytical_summary.csv.gz",
				"r1_periodic_source_rounding.csv.gz", "r1_C01_population_associations.csv.gz",
				"r1_C01_terminal_population_reconciliation.csv.gz", "r1_C01_terminal_primary_membership.csv.gz")
			tables = {name: (rows, None) for name in names}
			first_artifacts = r1._write_tables(first, tables)
			second_artifacts = r1._write_tables(second, tables)
			self.assertEqual((first / names[0]).read_bytes(), (second / names[0]).read_bytes())
			self.assertEqual(first_artifacts, second_artifacts)
			(first / "report.md").write_bytes(b"R1 report\n")
			charts = []
			for name in ("r1_c01_roughness_ratios.png", "r1_c01_direction_agreement.png"):
				path = first / name
				path.write_bytes(b"chart")
				charts.append({"path": name, "sha256": analysis.sha256_file(path)[0], "bytes": path.stat().st_size,
					"sourceTables": ["r1_C01_population_associations.csv.gz"]})
			schema = Path(r1.__file__).with_name("refinement_r1_schema.v1.json")
			manifest = {"schema": r1.R1_SCHEMA, "schemaVersion": 1,
				"originalAnalysisIdentity": r1.ORIGINAL_ANALYSIS_IDENTITY,
				"acceptedInputs": {"originalExtractionIdentity": r1.ORIGINAL_IDENTITY,
					"d11ExtractionIdentity": r1.D11_IDENTITY},
				"r1Schema": {"path": schema.name, "sha256": analysis.sha256_file(schema)[0],
					"bytes": schema.stat().st_size}, "tables": first_artifacts, "charts": charts,
				"verification": {"d11AcceptedComplete": True, "d01ExperimentCount": 45,
					"d11RowCount": 99360, "acceptedD06RowsReconciled": 99360},
				"scientificChecks": {"expected": 273000, "evaluated": 273000, "consistent": 273000,
					"notApplicable": 0, "unavailable": 0, "unexpected": 0,
					"periodicSourcePointChecks": 3070, "periodicSourcePointConsistent": 3070},
				"report": {"path": "report.md", "sha256": analysis.sha256_file(first / "report.md")[0],
					"bytes": (first / "report.md").stat().st_size}}
			manifest["refinementIdentity"] = r1._analysis_identity(manifest)
			r1._write_manifest(first / "r1_manifest.v1.json", manifest)
			verified = r1.verify_r1_output(first)
			self.assertTrue(verified["acceptedComplete"])
			self.assertEqual(manifest["refinementIdentity"], verified["refinementIdentity"])
			(first / names[0]).write_bytes(b"tampered")
			with self.assertRaisesRegex(ValueError, "digest/size mismatch"):
				r1.verify_r1_output(first)


if __name__ == "__main__":
	unittest.main()