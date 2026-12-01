#!/usr/bin/env python3
"""Independent standard-library oracle for A2.1.2.1d synthetic runs."""

from __future__ import annotations

import argparse
import csv
import hashlib
import json
import math
import statistics
import sys
from decimal import Decimal, ROUND_HALF_EVEN, localcontext
from pathlib import Path

FIXTURE_COUNT = 190
CANDIDATE_INDICES = [129, 139, 149, 159, 169, 179, 189]
ABS_TOL = 1e-10
REL_TOL = 1e-11
DIRECTION_REL_TOL = 1e-10
METRICS = {
	"aetherion.descriptive.signal.minimum.v1": "minimum",
	"aetherion.descriptive.signal.maximum.v1": "maximum",
	"aetherion.descriptive.signal.mean.v1": "mean",
	"aetherion.descriptive.signal.standard-deviation.population.v1": "population_sd",
	"aetherion.descriptive.signal.net-change.v1": "net_change",
	"aetherion.descriptive.signal.mean-absolute-first-difference.v1": "mean_abs_first",
	"aetherion.descriptive.signal.mean-absolute-second-difference.v1": "mean_abs_second",
	"aetherion.descriptive.signal.rms-first-difference.v1": "rms_first",
	"aetherion.descriptive.signal.rms-second-difference.v1": "rms_second",
	"aetherion.descriptive.residual.mean.v1": "residual_mean",
	"aetherion.descriptive.residual.mean-absolute.v1": "residual_mean_abs",
	"aetherion.descriptive.residual.rms.v1": "residual_rms",
	"aetherion.descriptive.residual.maximum-absolute.v1": "residual_max_abs",
}


def xorshift32(seed: int, count: int, modulus: int, center: int) -> list[int]:
	state = seed
	output = []
	for _ in range(count):
		state ^= (state << 13) & 0xFFFFFFFF
		state &= 0xFFFFFFFF
		state ^= state >> 17
		state &= 0xFFFFFFFF
		state ^= (state << 5) & 0xFFFFFFFF
		state &= 0xFFFFFFFF
		output.append((state % modulus) - center)
	return output


def round6(value: float) -> Decimal:
	return Decimal(str(value)).quantize(Decimal("0.000001"), rounding=ROUND_HALF_EVEN)


def expected_fixture_values(fixture_id: str, count: int) -> list[Decimal]:
	if fixture_id == "S11":
		irregular = xorshift32(0xD1D1D1D1, count, 2001, 1000)
	elif fixture_id == "S12":
		irregular = xorshift32(0x1D0A11CE, count, 2001, 1000)
	elif fixture_id == "S13":
		irregular = xorshift32(0xA21D1D1D, count, 601, 300)
	else:
		irregular = [0] * count

	values: list[Decimal] = []
	for i in range(count):
		if fixture_id == "S01":
			value = Decimal(100)
		elif fixture_id == "S02":
			value = Decimal(100) + Decimal("0.25") * i
		elif fixture_id == "S03":
			value = Decimal(180) - Decimal("0.25") * i
		elif fixture_id == "S04":
			value = Decimal(120 + (2 if i % 2 == 0 else -2))
		elif fixture_id == "S05":
			value = Decimal(120) + round6(4 * math.sin(2 * math.pi * i / 20))
		elif fixture_id == "S06":
			value = Decimal(130) + round6(3 * math.sin(2 * math.pi * i / 18) + 2 * math.cos(2 * math.pi * i / 7))
		elif fixture_id == "S07":
			value = Decimal(130 + (40 if i == 150 else -30 if i == 160 else 0))
		elif fixture_id == "S08":
			value = Decimal(128 if i >= 150 else 120)
		elif fixture_id == "S09":
			value = Decimal(110) + Decimal("0.25") * min(i, 150) - Decimal("0.25") * max(i - 150, 0)
		elif fixture_id == "S10":
			value = Decimal(120) + Decimal("0.10") * i + round6(2 * math.sin(2 * math.pi * i / 16))
		elif fixture_id == "S11":
			value = Decimal(125) + round6(3 * math.sin(2 * math.pi * i / 20)) + Decimal(irregular[i]) / 100
		elif fixture_id == "S12":
			event = Decimal(12 if i == 150 else -8 if i == 163 else 0)
			value = Decimal(110) + Decimal("0.08") * i + round6(3 * math.sin(2 * math.pi * i / 18)) + Decimal(irregular[i]) / 100 + event
		elif fixture_id == "S13":
			value = Decimal(140) + Decimal(irregular[i]) / 100
		else:
			raise ValueError(f"Unsupported fixture {fixture_id}")
		values.append(value.quantize(Decimal("0.000001"), rounding=ROUND_HALF_EVEN))
	return values


def check_close(actual: float | None, expected: float | None, where: str) -> None:
	if actual is None or expected is None:
		if actual is not expected:
			raise AssertionError(f"{where}: actual={actual} expected={expected}")
		return
	tolerance = ABS_TOL + REL_TOL * max(abs(actual), abs(expected))
	if not math.isfinite(actual) or abs(actual - expected) > tolerance:
		raise AssertionError(f"{where}: actual={actual:.17g} expected={expected:.17g} tolerance={tolerance:.3g}")


def to_double(value: Decimal) -> float:
	return float(value)


def rms(values: list[float]) -> float | None:
	if not values:
		return None
	with localcontext() as context:
		context.prec = 60
		total = sum((Decimal.from_float(value) ** 2 for value in values), Decimal(0))
		return math.sqrt(float(total / Decimal(len(values))))


def calculate_metrics(values: list[float], residuals: list[float]) -> dict[str, float | None]:
	first = [values[i] - values[i - 1] for i in range(1, len(values))]
	second = [values[i] - 2 * values[i - 1] + values[i - 2] for i in range(2, len(values))]
	return {
		"minimum": min(values),
		"maximum": max(values),
		"mean": math.fsum(values) / len(values),
		"population_sd": math.sqrt(math.fsum((value - math.fsum(values) / len(values)) ** 2 for value in values) / len(values)),
		"net_change": values[-1] - values[0],
		"mean_abs_first": math.fsum(abs(value) for value in first) / len(first) if first else None,
		"mean_abs_second": math.fsum(abs(value) for value in second) / len(second) if second else None,
		"rms_first": rms(first),
		"rms_second": rms(second),
		"residual_mean": math.fsum(residuals) / len(residuals) if residuals else None,
		"residual_mean_abs": math.fsum(abs(value) for value in residuals) / len(residuals) if residuals else None,
		"residual_rms": rms(residuals),
		"residual_max_abs": max((abs(value) for value in residuals), default=None),
		"first": first,
		"second": second,
	}


def metric_map(configuration: dict) -> dict[str, dict]:
	return {item["identifier"]: item for item in configuration["metrics"]}


def exact_series(configuration: dict, operation: str) -> list[float]:
	entry = next(item for item in configuration["operations"] if item["operation"] == operation)
	return [point["value"] for point in (entry["series"] or [])]


def validate_fixture(fixture: dict) -> dict:
	fixture_id = fixture["id"]
	source = [Decimal(text) for text in fixture["values"]]
	dates = fixture["sourceDates"]
	if len(source) != FIXTURE_COUNT or len(dates) != FIXTURE_COUNT:
		raise AssertionError(f"{fixture_id}: source count/date count mismatch")
	if any(value <= 0 for value in source):
		raise AssertionError(f"{fixture_id}: nonpositive source price")
	expected_source = expected_fixture_values(fixture_id, FIXTURE_COUNT)
	if source != expected_source:
		first = next(i for i, pair in enumerate(zip(source, expected_source)) if pair[0] != pair[1])
		raise AssertionError(f"{fixture_id}: frozen formula mismatch at {first}: {source[first]} != {expected_source[first]}")

	canonical = "aetherion.a2.synthetic-fixture.v1\n" + "".join(
		f"{fixture_id}|{i}|{dates[i]}|{source[i]:.6f}\n" for i in range(len(source))
	)
	fingerprint = hashlib.sha256(canonical.encode("utf-8")).hexdigest()
	if dates[0] != "2023-01-03" or any(dates[i] >= dates[i + 1] for i in range(len(dates) - 1)):
		raise AssertionError(f"{fixture_id}: invalid session date ordering")

	candidate_by_index = {item["candidateOrdinal"]: item for item in fixture["candidates"]}
	if len(candidate_by_index) != 7:
		raise AssertionError(f"{fixture_id}: expected seven candidates")
	comparisons_checked = 0
	origin_summaries = []
	for ordinal, source_index in enumerate(CANDIDATE_INDICES):
		candidate = candidate_by_index[ordinal]
		if candidate["origin"] != dates[source_index] or not candidate["commonCohortMember"]:
			raise AssertionError(f"{fixture_id}: origin/cohort mismatch at candidate {ordinal}")
		fit_start = source_index - 125
		fit_source = source[fit_start : source_index + 1]
		if len(fit_source) != 126:
			raise AssertionError(f"{fixture_id}: incorrect rolling support")
		if len(candidate["fittingValues"]) != 126 or len(candidate["fittingMappings"]) != 126:
			raise AssertionError(f"{fixture_id}: fitting support length mismatch")
		for i, (actual, expected) in enumerate(zip(candidate["fittingValues"], fit_source)):
			check_close(actual, to_double(expected), f"{fixture_id} {candidate['origin']} fit[{i}]")
		mapping = candidate["fittingMappings"]
		if [item["sessionDate"] for item in mapping] != dates[fit_start : source_index + 1]:
			raise AssertionError(f"{fixture_id}: source dates do not align with fitting values")
		if [item["sourceRowNumber"] for item in mapping] != list(range(fit_start + 2, source_index + 3)):
			raise AssertionError(f"{fixture_id}: CSV source rows do not reconcile")
		if [item["numericalCoordinate"] for item in mapping] != list(range(126)):
			raise AssertionError(f"{fixture_id}: fitting coordinates do not reconcile")

		configs = {item["experimentIdentifier"]: item for item in candidate["configurations"]}
		if list(configs) != ["E01", "E02", "E03", "E04"]:
			raise AssertionError(f"{fixture_id}: fixed matrix order mismatch")
		reference_metrics_by_exp = {}
		reference_levels_by_exp = {}
		for exp_id, window in (("E01", 1), ("E02", 2), ("E03", 3), ("E04", 5)):
			config = configs[exp_id]
			if config["status"] != "Succeeded":
				raise AssertionError(f"{fixture_id} {candidate['origin']} {exp_id}: not successful")
			fit_double = [to_double(value) for value in fit_source]
			transformed_expected = [
				math.fsum(to_double(source[index]) for index in range(endpoint - window + 1, endpoint + 1)) / window
				for endpoint in range(fit_start, source_index + 1)
			]
			residual_expected = [
				to_double(source[fit_start + index]) - transformed_expected[index]
				for index in range(len(transformed_expected))
			]
			transformed = config["transformed"]
			residuals = config["residuals"]
			if transformed is None or residuals is None or len(transformed) != 126 or len(residuals) != 126:
				raise AssertionError(f"{fixture_id} {candidate['origin']} {exp_id}: expected 126 mapped values")
			for i, (actual, expected) in enumerate(zip(transformed, transformed_expected[-126:])):
				check_close(actual, expected, f"{fixture_id} {candidate['origin']} {exp_id} signal[{i}]")
			for i, (actual, expected) in enumerate(zip(residuals, residual_expected[-126:])):
				check_close(actual, expected, f"{fixture_id} {candidate['origin']} {exp_id} residual[{i}]")
			if [m["numericalCoordinate"] for m in config["transformedMappings"]] != list(range(126)):
				raise AssertionError(f"{fixture_id} {candidate['origin']} {exp_id}: transformed mapping mismatch")

			metrics = calculate_metrics(transformed_expected, residual_expected)
			reference_metrics_by_exp[exp_id] = metrics
			reference_levels_by_exp[exp_id] = transformed_expected
			observed = metric_map(config)
			for identifier, key in METRICS.items():
				if identifier not in observed:
					continue
				check_close(observed[identifier]["value"], metrics[key], f"{fixture_id} {candidate['origin']} {exp_id} {key}")
			first_actual = exact_series(config, "AnalyzeFirstDifferences")
			second_actual = exact_series(config, "AnalyzeSecondDifferences")
			if len(first_actual) != 125 or len(second_actual) != 124:
				raise AssertionError(f"{fixture_id} {candidate['origin']} {exp_id}: difference support count mismatch")
			first_points = next(item["series"] for item in config["operations"] if item["operation"] == "AnalyzeFirstDifferences")
			second_points = next(item["series"] for item in config["operations"] if item["operation"] == "AnalyzeSecondDifferences")
			if [point["originalFittingEndpointCoordinate"] for point in first_points] != list(range(1, 126)):
				raise AssertionError(f"{fixture_id} {candidate['origin']} {exp_id}: first-difference endpoints differ")
			if [point["originalFittingEndpointCoordinate"] for point in second_points] != list(range(2, 126)):
				raise AssertionError(f"{fixture_id} {candidate['origin']} {exp_id}: second-difference endpoints differ")
			for point in first_points + second_points:
				endpoint = point["originalFittingEndpointCoordinate"]
				if point["mapping"]["sessionDate"] != dates[fit_start + endpoint] or point["mapping"]["sourceRowNumber"] != fit_start + endpoint + 2:
					raise AssertionError(f"{fixture_id} {candidate['origin']} {exp_id}: difference date/source-row mapping differs")
			for i, (actual, expected) in enumerate(zip(first_actual, metrics["first"])):
				check_close(actual, expected, f"{fixture_id} {candidate['origin']} {exp_id} first[{i}]")
			for i, (actual, expected) in enumerate(zip(second_actual, metrics["second"])):
				check_close(actual, expected, f"{fixture_id} {candidate['origin']} {exp_id} second[{i}]")

		origin_comparisons = [item for item in fixture["comparisons"] if item["candidateOrdinal"] == ordinal]
		if len(origin_comparisons) != 6:
			raise AssertionError(f"{fixture_id} {candidate['origin']}: expected three primary and three supplementary comparisons")
		by_population = {
			population: {item["transformedExperimentIdentifier"]: item for item in origin_comparisons if item["population"] == population}
			for population in ("PrimaryRealizedCohort", "SupplementaryPairwise")
		}
		if any(set(pairs) != {"E02", "E03", "E04"} for pairs in by_population.values()):
			raise AssertionError(f"{fixture_id} {candidate['origin']}: paired configuration matrix mismatch")
		mapping_by_exp = {exp_id: configs[exp_id]["transformedMappings"] for exp_id in configs}
		expected_units = {
			"Levels": metric_map(configs["E01"])["aetherion.descriptive.signal.mean.v1"]["numericalUnit"],
			"FirstDifferences": metric_map(configs["E01"])["aetherion.descriptive.signal.rms-first-difference.v1"]["numericalUnit"],
			"SecondDifferences": metric_map(configs["E01"])["aetherion.descriptive.signal.rms-second-difference.v1"]["numericalUnit"],
		}
		for population, by_transform in by_population.items():
			for exp_id in ("E02", "E03", "E04"):
				pair = by_transform[exp_id]
				if pair["origin"] != candidate["origin"]:
					raise AssertionError(f"{fixture_id} {candidate['origin']} {exp_id}: paired origin mismatch")
				if [support["domain"] for support in pair["supports"]] != ["Levels", "FirstDifferences", "SecondDifferences"]:
					raise AssertionError(f"{fixture_id} {candidate['origin']} {exp_id}: matched domain order mismatch")
				for support, (domain, expected_count, start) in zip(pair["supports"], (("Levels", 126, 0), ("FirstDifferences", 125, 1), ("SecondDifferences", 124, 2)), strict=True):
					expected_coordinates = list(range(start, 126))
					if support["expectedCount"] != expected_count or support["realizedCount"] != expected_count or support["coordinates"] != expected_coordinates:
						raise AssertionError(f"{fixture_id} {candidate['origin']} {exp_id}: {domain} matched coordinates/support differ")
					if support["numericalUnit"] != expected_units[domain]:
						raise AssertionError(f"{fixture_id} {candidate['origin']} {exp_id}: {domain} numerical unit differs")
					endpoint_mappings = [mapping_by_exp["E01"][endpoint] for endpoint in expected_coordinates]
					if [mapping_by_exp[exp_id][endpoint] for endpoint in expected_coordinates] != endpoint_mappings:
						raise AssertionError(f"{fixture_id} {candidate['origin']} {exp_id}: paired source mappings differ")
				paired_metrics = {item["identifier"]: item for item in pair["metrics"]}
				identity_rms = reference_metrics_by_exp["E01"]["rms_first"]
				transformed_rms = reference_metrics_by_exp[exp_id]["rms_first"]
				ratio = None if identity_rms == 0 else transformed_rms / identity_rms
				ratio_metric = paired_metrics["aetherion.descriptive.comparison.roughness-ratio.v1"]
				reduction_metric = paired_metrics["aetherion.descriptive.comparison.roughness-reduction.v1"]
				if (ratio is None) != (ratio_metric["status"] == "MathematicallyUndefined"):
					raise AssertionError(f"{fixture_id} {candidate['origin']} {exp_id}: zero-denominator status differs")
				check_close(ratio_metric["value"], ratio, f"{fixture_id} {candidate['origin']} {exp_id} ratio")
				check_close(reduction_metric["value"], None if ratio is None else 1 - ratio, f"{fixture_id} {candidate['origin']} {exp_id} reduction")
				expected_delta = reference_metrics_by_exp[exp_id]["net_change"] - reference_metrics_by_exp["E01"]["net_change"]
				check_close(paired_metrics["aetherion.descriptive.comparison.net-change-difference.v1"]["value"], expected_delta, f"{fixture_id} {candidate['origin']} {exp_id} net change")
				direction_counts = [0] * 9
				identity_values = reference_levels_by_exp["E01"]
				transformed_values = reference_levels_by_exp[exp_id]
				agreement = 0
				for i in range(1, 126):
					left = classify(identity_values[i] - identity_values[i - 1], identity_values[i], identity_values[i - 1])
					right = classify(transformed_values[i] - transformed_values[i - 1], transformed_values[i], transformed_values[i - 1])
					direction_counts[left * 3 + right] += 1
					agreement += left == right
				direction = paired_metrics["aetherion.descriptive.comparison.first-difference-direction-agreement.v1"]
				if direction["directionContingencyCounts"] != direction_counts or direction["numerator"] != agreement or direction["denominator"] != 125:
					raise AssertionError(f"{fixture_id} {candidate['origin']} {exp_id}: direction counts disagree")
				check_close(direction["value"], agreement / 125, f"{fixture_id} {candidate['origin']} {exp_id} direction")
				comparisons_checked += 1
		by_transform = by_population["PrimaryRealizedCohort"]
		origin_summaries.append({
			"origin": candidate["origin"],
			"E01_rms1": metric_map(configs["E01"])["aetherion.descriptive.signal.rms-first-difference.v1"]["value"],
			"E02_rms1": metric_map(configs["E02"])["aetherion.descriptive.signal.rms-first-difference.v1"]["value"],
			"E03_rms1": metric_map(configs["E03"])["aetherion.descriptive.signal.rms-first-difference.v1"]["value"],
			"E04_rms1": metric_map(configs["E04"])["aetherion.descriptive.signal.rms-first-difference.v1"]["value"],
			"E02_direction": next(item["value"] for item in by_transform["E02"]["metrics"] if item["identifier"].endswith("first-difference-direction-agreement.v1")),
		})

	if fixture["coverage"]["scheduledCandidateCount"] != 7 or fixture["coverage"]["primaryRealizedOriginCount"] != 7:
		raise AssertionError(f"{fixture_id}: coverage does not reconcile")
	if len(fixture["aggregates"]) != 80:
		raise AssertionError(f"{fixture_id}: expected 80 aggregate records")
	comparison_metric_aliases = {
		"aetherion.descriptive.comparison.roughness-ratio.v1",
		"aetherion.descriptive.comparison.roughness-reduction.v1",
		"aetherion.descriptive.comparison.net-change-difference.v1",
		"aetherion.descriptive.comparison.first-difference-direction-agreement.v1",
	}
	for aggregate in fixture["aggregates"]:
		if aggregate["expectedOriginCount"] != aggregate["coverageDenominator"]:
			raise AssertionError(f"{fixture_id}: aggregate denominator mismatch")
		if aggregate["definedMetricCount"] + aggregate["undefinedMetricCount"] + aggregate["successfulUnavailableMetricCount"] != aggregate["successfulOriginCount"]:
			raise AssertionError(f"{fixture_id}: aggregate counts do not reconcile")
		values = []
		if aggregate["populationIdentifier"].startswith("configuration."):
			exp_id = aggregate["populationIdentifier"].split(".", 1)[1]
			for candidate in fixture["candidates"]:
				configuration = next(item for item in candidate["configurations"] if item["experimentIdentifier"] == exp_id)
				if configuration["status"] == "Succeeded":
					metric = metric_map(configuration).get(aggregate["metricIdentifier"])
					if metric is not None and metric["status"] == "Available":
						values.append(metric["value"])
		else:
			population, pair = aggregate["populationIdentifier"].split(".", 1)
			experiment_id = pair.split("-")[-1]
			comparison_group = [
				comparison for comparison in fixture["comparisons"]
				if comparison["population"] == population and comparison["transformedExperimentIdentifier"] == experiment_id
			]
			for comparison in comparison_group:
				metric = next(item for item in comparison["metrics"] if item["identifier"] == aggregate["metricIdentifier"])
				if metric["status"] == "Defined":
					values.append(metric["value"])
		if len(values) != aggregate["definedMetricCount"]:
			raise AssertionError(f"{fixture_id}: aggregate defined-value count is not reconstructed from records")
		check_close(aggregate["mean"], math.fsum(values) / len(values) if values else None, f"{fixture_id} aggregate mean {aggregate['populationIdentifier']} {aggregate['metricIdentifier']}")
		check_close(aggregate["minimum"], min(values) if values else None, f"{fixture_id} aggregate minimum {aggregate['populationIdentifier']} {aggregate['metricIdentifier']}")
		check_close(aggregate["maximum"], max(values) if values else None, f"{fixture_id} aggregate maximum {aggregate['populationIdentifier']} {aggregate['metricIdentifier']}")
	return {"id": fixture_id, "fingerprint": fingerprint, "origins": origin_summaries, "pairedComparisonsChecked": comparisons_checked}


def classify(delta: float, current: float, previous: float) -> int:
	tau = DIRECTION_REL_TOL * max(abs(current), abs(previous))
	if delta > tau:
		return 2
	if delta < -tau:
		return 0
	return 1


def main() -> int:
	parser = argparse.ArgumentParser()
	parser.add_argument("result_json", type=Path)
	parser.add_argument("report_md", type=Path)
	args = parser.parse_args()
	result = json.loads(args.result_json.read_text(encoding="utf-8"))
	summaries = [validate_fixture(fixture) for fixture in result["fixtures"]]
	if len(summaries) != 13:
		raise AssertionError("Expected all thirteen frozen signal families")
	if result["retrospective"]["status"] != "Completed" or result["retrospective"]["cutoff"] is not None:
		raise AssertionError("Retrospective compatibility path did not preserve the null cutoff")

	lines = [
		"# A2.1.2.1d compact validation evidence",
		"",
		"Generated by `scripts/a2_1_2_1d_reference.py` after the actual verified-import/preflight/execution runner. Values are synthetic only.",
		"",
		"| Fixture | Source SHA-256 | Origins | Paired comparisons checked (primary + supplementary) |",
		"|---|---|---:|---:|",
	]
	for item in summaries:
		lines.append(f"| {item['id']} | `{item['fingerprint']}` | 7 | {item['pairedComparisonsChecked']} |")
	lines.extend([
		"",
		"Each fixture had seven strictly admitted complete four-way origins and 42 paired comparisons (21 primary and 21 supplementary). All 13 fixtures passed independent source-formula, transformed/residual, metric, raw difference-stencil, matched-support/unit/mapping, direction-contingency, and aggregate-reconciliation checks.",
		"",
		"Per-origin local-movement and direction evidence (E01/E02) is retained in the runner JSON; selected examples are summarized in the scientific-results document. No p-values or independence claims are made.",
		"",
	])
	args.report_md.parent.mkdir(parents=True, exist_ok=True)
	args.report_md.write_text("\n".join(lines), encoding="utf-8", newline="\n")
	checked = sum(item["pairedComparisonsChecked"] for item in summaries)
	print(f"Validated {len(summaries)} fixtures; {checked} paired comparisons ({checked // 2} primary and {checked // 2} supplementary); retrospective compatibility passed.")
	for item in summaries:
		print(f"{item['id']} {item['fingerprint']}")
	return 0


if __name__ == "__main__":
	try:
		raise SystemExit(main())
	except Exception as error:
		print(f"A2.1.2.1d reference failure: {error}", file=sys.stderr)
		raise
