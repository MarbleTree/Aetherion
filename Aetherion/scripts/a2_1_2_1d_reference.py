#!/usr/bin/env python3
"""Independent standard-library oracle for A2.1.2.1d synthetic runs."""

from __future__ import annotations

import argparse
import csv
import hashlib
import json
import math
import locale
import sys
from datetime import date
from decimal import Decimal, ROUND_HALF_EVEN, localcontext
from fractions import Fraction
from pathlib import Path

FIXTURE_COUNT = 190
CANDIDATE_INDICES = [129, 139, 149, 159, 169, 179, 189]
ABS_TOL = 1e-10
REL_TOL = 1e-11
DIRECTION_REL_TOL = 1e-10
LEVEL_UNIT = "USD/normalized-adjusted-close"
OBSERVATION_UNIT = "observation"
RATIO_UNIT = "ratio"
AGREEMENT_UNIT = "agreement"
EXPERIMENTS = ("E01", "E02", "E03", "E04")
WINDOWS = {"E01": 1, "E02": 2, "E03": 3, "E04": 5}
WARMUP = {"E01": 0, "E02": 1, "E03": 2, "E04": 4}
POPULATIONS = ("PrimaryRealizedCohort", "SupplementaryPairwise")
TRANSFORMATIONS = ("E02", "E03", "E04")

METRIC_ORDER = (
	"aetherion.descriptive.signal.observation-count.v1",
	"aetherion.descriptive.signal.minimum.v1",
	"aetherion.descriptive.signal.maximum.v1",
	"aetherion.descriptive.signal.mean.v1",
	"aetherion.descriptive.signal.standard-deviation.population.v1",
	"aetherion.descriptive.signal.net-change.v1",
	"aetherion.descriptive.signal.first-difference.v1",
	"aetherion.descriptive.signal.mean-absolute-first-difference.v1",
	"aetherion.descriptive.signal.rms-first-difference.v1",
	"aetherion.descriptive.signal.second-difference.v1",
	"aetherion.descriptive.signal.mean-absolute-second-difference.v1",
	"aetherion.descriptive.signal.rms-second-difference.v1",
	"aetherion.descriptive.residual.mean.v1",
	"aetherion.descriptive.residual.mean-absolute.v1",
	"aetherion.descriptive.residual.rms.v1",
	"aetherion.descriptive.residual.maximum-absolute.v1",
)
SCALAR_METRICS = {
	"aetherion.descriptive.signal.observation-count.v1": ("observation_count", 126, OBSERVATION_UNIT, None),
	"aetherion.descriptive.signal.minimum.v1": ("minimum", 126, LEVEL_UNIT, None),
	"aetherion.descriptive.signal.maximum.v1": ("maximum", 126, LEVEL_UNIT, None),
	"aetherion.descriptive.signal.mean.v1": ("mean", 126, LEVEL_UNIT, 126),
	"aetherion.descriptive.signal.standard-deviation.population.v1": ("population_sd", 126, LEVEL_UNIT, 126),
	"aetherion.descriptive.signal.net-change.v1": ("net_change", 126, LEVEL_UNIT, None),
	"aetherion.descriptive.signal.mean-absolute-first-difference.v1": ("mean_abs_first", 125, LEVEL_UNIT, 125),
	"aetherion.descriptive.signal.rms-first-difference.v1": ("rms_first", 125, LEVEL_UNIT, 125),
	"aetherion.descriptive.signal.mean-absolute-second-difference.v1": ("mean_abs_second", 124, LEVEL_UNIT, 124),
	"aetherion.descriptive.signal.rms-second-difference.v1": ("rms_second", 124, LEVEL_UNIT, 124),
	"aetherion.descriptive.residual.mean.v1": ("residual_mean", 126, LEVEL_UNIT, 126),
	"aetherion.descriptive.residual.mean-absolute.v1": ("residual_mean_abs", 126, LEVEL_UNIT, 126),
	"aetherion.descriptive.residual.rms.v1": ("residual_rms", 126, LEVEL_UNIT, 126),
	"aetherion.descriptive.residual.maximum-absolute.v1": ("residual_max_abs", 126, LEVEL_UNIT, None),
}
SERIES_METRICS = {
	"aetherion.descriptive.signal.first-difference.v1": (125, 1, "first"),
	"aetherion.descriptive.signal.second-difference.v1": (124, 2, "second"),
}
COMPARISON_METRICS = (
	"aetherion.descriptive.comparison.roughness-ratio.v1",
	"aetherion.descriptive.comparison.roughness-reduction.v1",
	"aetherion.descriptive.comparison.net-change-difference.v1",
	"aetherion.descriptive.comparison.first-difference-direction-agreement.v1",
)
AGGREGATE_SCALAR_METRICS = tuple(identifier for identifier in METRIC_ORDER if identifier in SCALAR_METRICS)
EXPECTED_SESSION_DATES = tuple(
	line for line in Path(__file__).with_name("a2_1_2_1d_expected_sessions.txt").read_text(encoding="ascii").splitlines()
	if line
)
EXPECTED_FIXTURES = tuple(f"S{index:02d}" for index in range(1, 14))
EXPECTED_SOURCE_COMMIT = "36dcf423f6e9ce558917830f5d7f2de2857f45a9"
EXPECTED_TENSORSPACE_COMMIT = "499e2dff34637386bdea82663d0871fe08fe6392"
EXPECTED_EXCEPTIONAL_CLOSURE = "2023-04-03"
EXPECTED_SESSION_FIXTURE_SHA256 = "cc6df2d31cfaf33ca5bf942f68555d492db4d6e5173ad6125b0805b43390aae6"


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


def exact_sma(source: list[Decimal], endpoint: int, window: int) -> float:
	values = [Fraction.from_float(to_double(source[index])) for index in range(endpoint - window + 1, endpoint + 1)]
	return float(sum(values, Fraction()) / window)


def rms(values: list[float]) -> float | None:
	if not values:
		return None
	total = sum((Fraction.from_float(value) ** 2 for value in values), Fraction()) / len(values)
	return correctly_rounded_sqrt(total)


def correctly_rounded_sqrt(value: Fraction) -> float:
	with localcontext() as context:
		context.prec = 120
		decimal_value = Decimal(value.numerator) / Decimal(value.denominator)
		return float(decimal_value.sqrt())


def exact_mean(values: list[float]) -> float | None:
	if not values:
		return None
	return float(sum((Fraction.from_float(value) for value in values), Fraction()) / len(values))


def exact_mean_absolute(values: list[float]) -> float | None:
	if not values:
		return None
	return float(sum((abs(Fraction.from_float(value)) for value in values), Fraction()) / len(values))


def calculate_metrics(values: list[float], residuals: list[float]) -> dict[str, float | None]:
	first = [float(Fraction.from_float(values[i]) - Fraction.from_float(values[i - 1])) for i in range(1, len(values))]
	second = [
		float(Fraction.from_float(values[i]) - 2 * Fraction.from_float(values[i - 1]) + Fraction.from_float(values[i - 2]))
		for i in range(2, len(values))
	]
	mean = exact_mean(values)
	mean_fraction = sum((Fraction.from_float(value) for value in values), Fraction()) / len(values)
	variance = sum(((Fraction.from_float(value) - mean_fraction) ** 2 for value in values), Fraction()) / len(values)
	return {
		"observation_count": float(len(values)),
		"minimum": min(values),
		"maximum": max(values),
		"mean": mean,
		"population_sd": correctly_rounded_sqrt(variance),
		"net_change": float(Fraction.from_float(values[-1]) - Fraction.from_float(values[0])),
		"mean_abs_first": exact_mean_absolute(first),
		"mean_abs_second": exact_mean_absolute(second),
		"rms_first": rms(first),
		"rms_second": rms(second),
		"residual_mean": exact_mean(residuals),
		"residual_mean_abs": exact_mean_absolute(residuals),
		"residual_rms": rms(residuals),
		"residual_max_abs": max((abs(value) for value in residuals), default=None),
		"first": first,
		"second": second,
	}


def require(condition: bool, message: str) -> None:
	if not condition:
		raise AssertionError(message)


def exact_identifier_map(items: list[dict], expected: tuple[str, ...], key: str, where: str) -> dict[str, dict]:
	identifiers = [item[key] for item in items]
	if len(identifiers) != len(set(identifiers)):
		raise AssertionError(f"{where}: duplicate {key}")
	if set(identifiers) != set(expected):
		missing = sorted(set(expected) - set(identifiers))
		unexpected = sorted(set(identifiers) - set(expected))
		raise AssertionError(f"{where}: {key} inventory mismatch; missing={missing}, unexpected={unexpected}")
	return {identifier: item for identifier, item in zip(identifiers, items, strict=True)}


def metric_map(configuration: dict, where: str = "configuration") -> dict[str, dict]:
	identifiers = [item["identifier"] for item in configuration["metrics"]]
	if len(identifiers) != len(set(identifiers)):
		raise AssertionError(f"{where}: duplicate metric identifier")
	if identifiers != list(METRIC_ORDER):
		missing = sorted(set(METRIC_ORDER) - set(identifiers))
		unexpected = sorted(set(identifiers) - set(METRIC_ORDER))
		raise AssertionError(f"{where}: exact 16-metric inventory/order mismatch; missing={missing}, unexpected={unexpected}")
	return {item["identifier"]: item for item in configuration["metrics"]}


def expected_mapping(source_index: int, numerical_coordinate: int, retrospective: bool = False) -> dict:
	date = EXPECTED_SESSION_DATES[source_index]
	return {
		"numericalCoordinate": numerical_coordinate,
		"sourceRowNumber": source_index + 2,
		"sessionDate": date,
		"availableAtUtc": None if retrospective else f"{date}T22:00:00.0000000+00:00",
		"providerRevisionIdentifier": None if retrospective else f"synthetic-rev-v1-{source_index}",
		"availabilityEvidence": "RetrospectiveAvailabilityUnknown" if retrospective else "AvailableByCutoff",
	}


def canonical_timestamp(value: str | None) -> str | None:
	if value is None:
		return None
	if value.endswith("+00:00"):
		return value[:-6] + "Z"
	raise AssertionError(f"expected UTC timestamp with +00:00 offset, got {value!r}")


def normalized_decimal(value: Decimal) -> str:
	if value == 0:
		return "0"
	return format(value.normalize(), "f")


def canonical_json_bytes(value: dict) -> bytes:
	def encode(item: object) -> str:
		if item is None:
			return "null"
		if isinstance(item, bool):
			return "true" if item else "false"
		if isinstance(item, RawNumber):
			return str(item)
		if isinstance(item, int):
			return str(item)
		if isinstance(item, str):
			return json.dumps(item, ensure_ascii=False, separators=(",", ":"))
		if isinstance(item, list):
			return "[" + ",".join(encode(element) for element in item) + "]"
		if isinstance(item, dict):
			return "{" + ",".join(
				encode(key) + ":" + encode(element) for key, element in item.items()) + "}"
		raise TypeError(f"unsupported canonical JSON value: {type(item).__name__}")

	return encode(value).encode("utf-8")


class RawNumber(str):
	pass


def independently_calculate_fitting_support_identity(
	metadata: dict,
	fit_values: list[Decimal],
	fit_mappings: list[dict],
	prospective_targets: list[dict],
) -> str:
	fit = []
	for value, mapping in zip(fit_values, fit_mappings, strict=True):
		fit.append({
			"coordinate": mapping["numericalCoordinate"],
			"sourceRow": mapping["sourceRowNumber"],
			"date": mapping["sessionDate"],
			"value": RawNumber(normalized_decimal(value)),
			"availableAtUtc": canonical_timestamp(mapping["availableAtUtc"]),
			"providerRevision": mapping["providerRevisionIdentifier"],
			"availabilityEvidence": mapping["availabilityEvidence"],
		})
	payload = {
		"canonicalization": "a2-json-v1",
		"schema": "aetherion.a2.fitting-support.v1",
		"schemaVersion": 1,
		"importId": metadata["importId"],
		"importFingerprint": metadata["importFingerprint"],
		"sourceChecksum": metadata["sourceSha256"],
		"instrumentId": metadata["instrumentId"],
		"symbol": metadata["symbol"],
		"exchange": metadata["exchange"],
		"currency": metadata["currency"],
		"assetType": metadata["assetType"],
		"priceBasis": metadata["priceBasis"],
		"sourceIdentifier": metadata["sourceIdentifier"],
		"datasetIdentifier": metadata["datasetIdentifier"],
		"providerRevisionIdentifier": metadata["providerRevisionIdentifier"],
		"sourceRetrievedAtUtc": canonical_timestamp(metadata["sourceRetrievedAtUtc"]),
		"availabilityPolicy": metadata["availabilityPolicyIdentifier"],
		"priceAdjustmentPolicy": metadata["priceAdjustmentPolicy"],
		"providerAdjustmentMethodology": metadata["providerAdjustmentMethodology"],
		"historicalEvidenceIndependentlyVerified": metadata["historicalEvidenceIndependentlyVerified"],
		"admissionMode": metadata["admissionMode"],
		"gapPolicy": metadata["gapPolicy"],
		"calendarIdentifier": metadata["calendarIdentifier"],
		"calendarVersion": metadata["calendarVersion"],
		"exceptionalClosures": metadata["exceptionalCalendarClosures"],
		"origin": metadata["originSession"],
		"cutoffUtc": canonical_timestamp(metadata["informationCutoffUtc"]),
		"fitting": fit,
		"prospectiveTargets": [
			{"horizon": target["horizon"], "coordinate": target["numericalCoordinate"], "date": target["targetSession"]}
			for target in prospective_targets
		],
	}
	return "aetherion.a2.fitting-support.v1:" + hashlib.sha256(canonical_json_bytes(payload)).hexdigest()


def independently_calculate_warmup_support_identity(fitting_identity: str, values: list[Decimal], mappings: list[dict]) -> str:
	warmup = []
	for value, mapping in zip(values, mappings, strict=True):
		warmup.append({
			"coordinate": mapping["numericalCoordinate"],
			"sourceRow": mapping["sourceRowNumber"],
			"date": mapping["sessionDate"],
			"value": RawNumber(normalized_decimal(value)),
			"availableAtUtc": canonical_timestamp(mapping["availableAtUtc"]),
			"providerRevision": mapping["providerRevisionIdentifier"],
			"availabilityEvidence": mapping["availabilityEvidence"],
		})
	payload = {
		"canonicalization": "a2-json-v1",
		"schema": "aetherion.a2.warmup-support.v1",
		"schemaVersion": 1,
		"fittingSupportIdentity": fitting_identity,
		"warmup": warmup,
	}
	return "aetherion.a2.warmup-support.v1:" + hashlib.sha256(canonical_json_bytes(payload)).hexdigest()


def expected_source_sha256(fixture_id: str, values: list[Decimal], dates: list[str], include_availability: bool = True) -> str:
	lines = [
		"Date,Open,High,Low,Close,AdjustedClose,Volume,DataAvailableAtUtc,ProviderRevisionId\n"
		if include_availability
		else "Date,Open,High,Low,Close,AdjustedClose,Volume\n"
	]
	for index, (value, date) in enumerate(zip(values, dates, strict=True)):
		price = f"{value:.6f}"
		row = f"{date},{price},{value + Decimal(1):.6f},{value - Decimal(1):.6f},{price},{price},1000"
		if include_availability:
			row += f",{date}T22:00:00Z,synthetic-rev-v1-{index}"
		lines.append(row + "\n")
	return hashlib.sha256("".join(lines).encode("utf-8")).hexdigest()


def exact_series(configuration: dict, operation: str) -> list[float]:
	entry = next(item for item in configuration["operations"] if item["operation"] == operation)
	return [point["value"] for point in (entry["series"] or [])]


def validate_metric_inventory(configuration: dict, reference_metrics: dict, where: str) -> dict[str, dict]:
	observed = metric_map(configuration, where)
	for identifier, (key, support_count, unit, denominator) in SCALAR_METRICS.items():
		metric = observed[identifier]
		require(metric["status"] == "Available", f"{where} {identifier}: expected Available status")
		require(metric["reasonCode"] is None, f"{where} {identifier}: available scalar has a reason code")
		require(metric["numericalUnit"] == unit, f"{where} {identifier}: numerical unit mismatch")
		require(metric["expectedSampleCount"] == support_count, f"{where} {identifier}: expected support count mismatch")
		require(metric["sampleCount"] == support_count and metric["realizedSampleCount"] == support_count,
			f"{where} {identifier}: realized support count mismatch")
		require(metric["denominator"] == denominator, f"{where} {identifier}: denominator mismatch")
		require(metric["expectedCoordinateSupportComplete"] is True, f"{where} {identifier}: expected support is incomplete")
		order = 1 if "first-difference" in identifier else 2 if "second-difference" in identifier else 0
		expected_coordinates = list(range(order, order + support_count))
		require(metric["expectedSupportCoordinates"] == expected_coordinates, f"{where} {identifier}: expected support coordinates differ")
		require(metric["realizedSupportCoordinates"] == expected_coordinates, f"{where} {identifier}: realized support coordinates differ")
		require(metric["seriesResult"] is None, f"{where} {identifier}: scalar metric unexpectedly retained a series result")
		check_close(metric["value"], reference_metrics[key], f"{where} {identifier}")

	for identifier, (support_count, order, key) in SERIES_METRICS.items():
		metric = observed[identifier]
		require(metric["status"] == "Available" and metric["reasonCode"] is None,
			f"{where} {identifier}: expected defined available series")
		require(metric["value"] is None and metric["denominator"] is None,
			f"{where} {identifier}: series metric must not contain a scalar value or denominator")
		require(metric["numericalUnit"] == LEVEL_UNIT, f"{where} {identifier}: numerical unit mismatch")
		require(metric["expectedSampleCount"] == support_count
			and metric["sampleCount"] == support_count
			and metric["realizedSampleCount"] == support_count,
			f"{where} {identifier}: expected/realized series support mismatch")
		expected_coordinates = list(range(order, 126))
		require(metric["expectedCoordinateSupportComplete"] is True
			and metric["expectedSupportCoordinates"] == expected_coordinates
			and metric["realizedSupportCoordinates"] == expected_coordinates,
			f"{where} {identifier}: metric series support mappings differ")
		series_result = metric["seriesResult"]
		require(series_result is not None
			and series_result["status"] == "Available"
			and series_result["reasonCode"] is None
			and series_result["inputObservationCount"] == 126
			and series_result["differenceOrder"] == order
			and series_result["expectedOutputCount"] == support_count
			and series_result["realizedOutputCount"] == support_count
			and series_result["expectedSupportCoordinates"] == expected_coordinates
			and series_result["realizedSupportCoordinates"] == expected_coordinates,
			f"{where} {identifier}: retained series result status/support mismatch")
	return observed


def validate_fixture(fixture: dict, calendar_identifier: str, calendar_version: str) -> dict:
	fixture_id = fixture["id"]
	require(fixture_id in EXPECTED_FIXTURES, f"unexpected fixture {fixture_id}")
	source = [Decimal(text) for text in fixture["values"]]
	dates = fixture["sourceDates"]
	require(len(source) == FIXTURE_COUNT and len(dates) == FIXTURE_COUNT, f"{fixture_id}: source count/date count mismatch")
	require(dates == list(EXPECTED_SESSION_DATES[:FIXTURE_COUNT]), f"{fixture_id}: frozen NYSE session-date fixture mismatch")
	require(fixture["sourceRows"] == list(range(2, FIXTURE_COUNT + 2)), f"{fixture_id}: source-row inventory mismatch")
	require(all(value > 0 for value in source), f"{fixture_id}: nonpositive source price")
	expected_source = expected_fixture_values(fixture_id, FIXTURE_COUNT)
	require(source == expected_source, f"{fixture_id}: frozen formula mismatch")

	canonical = "aetherion.a2.synthetic-fixture.v1\n" + "".join(
		f"{fixture_id}|{i}|{dates[i]}|{source[i]:.6f}\n" for i in range(len(source))
	)
	fingerprint = hashlib.sha256(canonical.encode("utf-8")).hexdigest()
	metadata_expected_source_sha256 = expected_source_sha256(fixture_id, source, dates)
	require(len(EXPECTED_SESSION_DATES) == FIXTURE_COUNT + 5, "frozen calendar fixture must include five prospective targets")

	require(len(fixture["candidates"]) == len(CANDIDATE_INDICES), f"{fixture_id}: expected seven scheduled candidates")
	require([candidate["candidateOrdinal"] for candidate in fixture["candidates"]] == list(range(7)),
		f"{fixture_id}: candidate ordinals must be ordered zero-based 0-6")
	require(len(fixture["comparisons"]) == 42, f"{fixture_id}: expected 21 primary and 21 supplementary comparison records")
	require(len(fixture["aggregates"]) == 80, f"{fixture_id}: expected 80 aggregate records")
	comparisons_checked = 0
	origin_summaries = []
	candidate_configs: dict[int, dict[str, dict]] = {}
	comparison_by_key: dict[tuple[str, int, str, str], dict] = {}
	for comparison in fixture["comparisons"]:
		key = (comparison["population"], comparison["candidateOrdinal"], comparison["originExperimentIdentifier"], comparison["transformedExperimentIdentifier"])
		require(key not in comparison_by_key, f"{fixture_id}: duplicate comparison key {key}")
		comparison_by_key[key] = comparison

	for ordinal, source_index in enumerate(CANDIDATE_INDICES):
		candidate = fixture["candidates"][ordinal]
		origin = EXPECTED_SESSION_DATES[source_index]
		fit_start = source_index - 125
		fit_source = source[fit_start:source_index + 1]
		cutoff = f"{origin}T22:00:00.0000000+00:00"
		require(candidate["origin"] == origin and candidate["cutoff"] == cutoff,
			f"{fixture_id}: strict candidate {ordinal} origin/cutoff mismatch")
		require(candidate["commonCohortMember"] is True, f"{fixture_id}: candidate {ordinal} is outside the complete cohort")
		require(len(candidate["fittingValues"]) == 126 and len(candidate["fittingMappings"]) == 126,
			f"{fixture_id}: candidate {ordinal} fitting support length mismatch")
		fitting_decimal_values = [Decimal(value) for value in candidate["fittingDecimalValues"]]
		require(fitting_decimal_values == fit_source,
			f"{fixture_id}: candidate {ordinal} retained decimal fitting values differ from authoritative source rows")
		for index, (actual, expected) in enumerate(zip(candidate["fittingValues"], fit_source, strict=True)):
			check_close(actual, to_double(expected), f"{fixture_id} candidate {ordinal} fitting value[{index}]")
		expected_fit_mappings = [expected_mapping(fit_start + index, index) for index in range(126)]
		require(candidate["fittingMappings"] == expected_fit_mappings,
			f"{fixture_id}: candidate {ordinal} original fitting mappings differ from source/date/admission fixture")

		metadata = candidate["fittingSupportMetadata"]
		require(metadata["sourceSha256"] == metadata_expected_source_sha256,
			f"{fixture_id}: verified import source checksum differs from independently reconstructed CSV")
		require(metadata["admissionMode"] == "StrictPointInTime"
			and metadata["originSession"] == origin
			and metadata["informationCutoffUtc"] == cutoff,
			f"{fixture_id}: strict admission metadata/cutoff mismatch")
		require(metadata["windowPolicy"] == "RollingObservationCount"
			and metadata["requestedFittingObservationCount"] == 126
			and metadata["effectiveFittingObservationCount"] == 126
			and metadata["fittingStartSession"] == EXPECTED_SESSION_DATES[fit_start]
			and metadata["fittingEndSession"] == origin,
			f"{fixture_id}: fitting-window metadata mismatch")
		require(metadata["instrumentId"] == f"US:NYSE:SYNTH-{fixture_id}"
			and metadata["symbol"] == f"SYNTH-{fixture_id}"
			and metadata["exchange"] == "NYSE"
			and metadata["currency"] == "USD"
			and metadata["assetType"] == "Equity"
			and metadata["priceBasis"] == "NormalizedAdjustedClose"
			and metadata["sourceIdentifier"] == f"synthetic-only:a2.1.2.1d:{fixture_id}:v1"
			and metadata["datasetIdentifier"] == f"a2-1.2.1d-{fixture_id.lower()}-v1"
			and metadata["providerRevisionIdentifier"] is None
			and metadata["sourceRetrievedAtUtc"] == "2026-01-01T00:00:00.0000000+00:00"
			and metadata["availabilityPolicyIdentifier"] == "ExplicitPerObservation"
			and metadata["declaredMarket"] == "NYSE"
			and metadata["declaredTimeZoneId"] == "America/New_York"
			and metadata["priceAdjustmentPolicy"] == "SplitAdjusted"
			and metadata["providerAdjustmentMethodology"] is None
			and metadata["calendarIdentifier"] == calendar_identifier
			and metadata["calendarVersion"] == calendar_version
			and metadata["exceptionalCalendarClosures"] == [EXPECTED_EXCEPTIONAL_CLOSURE]
			and metadata["gapPolicy"] == "CompressEligibleObservations",
			f"{fixture_id}: synthetic financial provenance metadata mismatch")
		require(isinstance(metadata["historicalEvidenceIndependentlyVerified"], bool),
			f"{fixture_id}: historical-evidence classification is missing")
		require(metadata["importId"].startswith("import-") and len(metadata["importFingerprint"]) >= 64,
			f"{fixture_id}: verified import identity metadata is incomplete")
		fitting_identity = independently_calculate_fitting_support_identity(
			metadata, fitting_decimal_values, candidate["fittingMappings"], candidate["prospectiveTargets"])
		require(candidate["fittingSupportIdentity"] == fitting_identity,
			f"{fixture_id}: fitting-support identity does not independently reconstruct")
		expected_targets = [
			{"horizon": horizon, "numericalCoordinate": 125 + horizon, "targetSession": EXPECTED_SESSION_DATES[source_index + horizon]}
			for horizon in range(1, 6)
		]
		require(candidate["prospectiveTargets"] == expected_targets,
			f"{fixture_id}: prospective target mappings differ from frozen calendar fixture")

		configs = exact_identifier_map(candidate["configurations"], EXPERIMENTS, "experimentIdentifier", f"{fixture_id} candidate {ordinal} configuration")
		require([configuration["experimentIdentifier"] for configuration in candidate["configurations"]] == list(EXPERIMENTS),
			f"{fixture_id}: E01-E04 configuration order differs")
		reference_metrics_by_exp: dict[str, dict] = {}
		reference_levels_by_exp: dict[str, list[float]] = {}
		candidate_configs[ordinal] = configs
		for exp_id in EXPERIMENTS:
			config = configs[exp_id]
			where = f"{fixture_id} candidate {ordinal} {exp_id}"
			require(config["status"] == "Succeeded" and config["eligibilityStatus"] == "Eligible",
				f"{where}: expected successful eligible configuration")
			require(config["requiredFittingObservationCount"] == 126
				and config["requiredWarmupObservationCount"] == WARMUP[exp_id],
				f"{where}: expected fitting/warm-up requirements differ")
			warmup_count = WARMUP[exp_id]
			warmup_source_start = fit_start - warmup_count
			warmup_source = source[warmup_source_start:fit_start]
			warmup_values = [Decimal(value) for value in config["warmupValues"]]
			require(warmup_values == warmup_source and len(warmup_values) == warmup_count,
				f"{where}: actual preparation warm-up values differ from frozen source support")
			expected_warmup_mappings = [
				expected_mapping(warmup_source_start + index, index - warmup_count)
				for index in range(warmup_count)
			]
			require(config["warmupMappings"] == expected_warmup_mappings,
				f"{where}: actual preparation warm-up mappings differ")
			warmup_metadata = config["warmupMetadata"]
			require(warmup_metadata["admissionMode"] == "StrictPointInTime"
				and warmup_metadata["originSession"] == origin
				and warmup_metadata["informationCutoffUtc"] == cutoff
				and warmup_metadata["requestedWarmupObservationCount"] == warmup_count
				and warmup_metadata["warmupStartSession"] == (EXPECTED_SESSION_DATES[warmup_source_start] if warmup_count else None)
				and warmup_metadata["warmupEndSession"] == (EXPECTED_SESSION_DATES[fit_start - 1] if warmup_count else None),
				f"{where}: exact warm-up metadata mismatch")
			require(warmup_metadata["sourceSha256"] == metadata_expected_source_sha256,
				f"{where}: preparation evidence source checksum differs")
			expected_warmup_identity = independently_calculate_warmup_support_identity(
				fitting_identity, warmup_source, expected_warmup_mappings)
			require(config["warmupSupportIdentity"] == expected_warmup_identity,
				f"{where}: warm-up support identity does not independently reconstruct")

			transformed_expected = [exact_sma(source, endpoint, WINDOWS[exp_id]) for endpoint in range(fit_start, source_index + 1)]
			residual_expected = [
				float(Fraction.from_float(to_double(source[fit_start + index])) - Fraction.from_float(transformed_expected[index]))
				for index in range(126)
			]
			require(config["transformed"] is not None and len(config["transformed"]) == 126
				and config["residuals"] is not None and len(config["residuals"]) == 126,
				f"{where}: transformed/residual output count mismatch")
			for index, (actual, expected) in enumerate(zip(config["transformed"], transformed_expected, strict=True)):
				check_close(actual, expected, f"{where} transformed[{index}]")
			for index, (actual, expected) in enumerate(zip(config["residuals"], residual_expected, strict=True)):
				check_close(actual, expected, f"{where} residual[{index}]")
			require(config["transformedMappings"] == expected_fit_mappings,
				f"{where}: transformed mapping does not preserve each authoritative source observation")
			require(config["residualMappings"] == expected_fit_mappings,
				f"{where}: residual mapping does not preserve each authoritative source observation")

			metrics_reference = calculate_metrics(transformed_expected, residual_expected)
			validate_metric_inventory(config, metrics_reference, where)
			reference_metrics_by_exp[exp_id] = metrics_reference
			reference_levels_by_exp[exp_id] = transformed_expected
			operations = exact_identifier_map(
				config["operations"],
				("AnalyzeSignal", "AnalyzeFirstDifferences", "AnalyzeSecondDifferences", "AnalyzeResiduals"),
				"operation", f"{where} operation")
			first_points = operations["AnalyzeFirstDifferences"]["series"]
			second_points = operations["AnalyzeSecondDifferences"]["series"]
			require(first_points is not None and len(first_points) == 125,
				f"{where}: first-difference operation output count mismatch")
			require(second_points is not None and len(second_points) == 124,
				f"{where}: second-difference operation output count mismatch")
			for series_points, difference_order, values_key in ((first_points, 1, "first"), (second_points, 2, "second")):
				start_endpoint = difference_order
				for local_index, point in enumerate(series_points):
					endpoint = start_endpoint + local_index
					expected_evaluation = endpoint - (0.5 if difference_order == 1 else 1.0)
					require(point["localNumericalIndex"] == local_index
						and point["originalFittingEndpointCoordinate"] == endpoint
						and point["numericalEvaluationCoordinate"] == expected_evaluation
						and point["causalAvailabilityCoordinate"] == endpoint,
						f"{where}: order-{difference_order} endpoint/evaluation/availability coordinate mismatch")
					require(point["mapping"] == expected_fit_mappings[endpoint],
						f"{where}: order-{difference_order} difference mapping differs from endpoint source mapping")
					check_close(point["value"], metrics_reference[values_key][local_index],
						f"{where} order-{difference_order} difference[{local_index}]")

		current_keys = {key for key in comparison_by_key if key[1] == ordinal}
		require(current_keys == {(population, ordinal, "E01", transformed) for population in POPULATIONS for transformed in TRANSFORMATIONS},
			f"{fixture_id} candidate {ordinal}: exact primary/supplementary comparison inventory mismatch")
		for population in POPULATIONS:
			for exp_id in TRANSFORMATIONS:
				pair = comparison_by_key[(population, ordinal, "E01", exp_id)]
				where = f"{fixture_id} candidate {ordinal} {population} E01-{exp_id}"
				require(pair["origin"] == origin and pair["cutoff"] == cutoff
					and pair["fittingSupportIdentity"] == fitting_identity,
					f"{where}: comparison origin/cutoff/support identity mismatch")
				expected_domains = (
					("Levels", 126, 0),
					("FirstDifferences", 125, 1),
					("SecondDifferences", 124, 2),
				)
				require([support["domain"] for support in pair["supports"]] == [item[0] for item in expected_domains],
					f"{where}: matched support domain inventory/order mismatch")
				for support, (domain, support_count, order) in zip(pair["supports"], expected_domains, strict=True):
					require(support["expectedCount"] == support_count and support["realizedCount"] == support_count,
						f"{where} {domain}: expected/realized matched support count mismatch")
					require(support["numericalUnit"] == LEVEL_UNIT, f"{where} {domain}: matched-support unit mismatch")
					for local_index, coordinate in enumerate(support["coordinates"]):
						endpoint = order + local_index
						expected_source_mapping = expected_fit_mappings[endpoint]
						expected_evaluation = endpoint - (0.5 if order == 1 else 1.0 if order == 2 else 0.0)
						require(coordinate["originalEndpointCoordinate"] == endpoint
							and coordinate["referenceLocalNumericalIndex"] == local_index
							and coordinate["transformedLocalNumericalIndex"] == local_index
							and coordinate["referenceEvaluationCoordinate"] == expected_evaluation
							and coordinate["transformedEvaluationCoordinate"] == expected_evaluation
							and coordinate["referenceCausalAvailabilityCoordinate"] == endpoint
							and coordinate["transformedCausalAvailabilityCoordinate"] == endpoint,
							f"{where} {domain}: retained matched evaluation/availability coordinates mismatch")
						require(coordinate["reference"] == expected_source_mapping and coordinate["transformed"] == expected_source_mapping,
							f"{where} {domain}: actual retained comparison-support mapping mismatch")
				pair_metrics = exact_identifier_map(pair["metrics"], COMPARISON_METRICS, "identifier", f"{where} metric")
				identity_rms = reference_metrics_by_exp["E01"]["rms_first"]
				transformed_rms = reference_metrics_by_exp[exp_id]["rms_first"]
				ratio = None if identity_rms == 0 else transformed_rms / identity_rms
				for identifier in COMPARISON_METRICS[:2]:
					metric = pair_metrics[identifier]
					if ratio is None:
						require(metric["status"] == "MathematicallyUndefined" and metric["reasonCode"] == "undefined.zero-denominator" and metric["value"] is None,
							f"{where} {identifier}: zero-denominator undefined status/reason mismatch")
					else:
						require(metric["status"] == "Defined" and metric["reasonCode"] is None,
							f"{where} {identifier}: positive-denominator comparison should be defined")
					require(metric["numericalUnit"] == RATIO_UNIT and metric["expectedSupport"] == 125 and metric["realizedSupport"] == 125,
						f"{where} {identifier}: roughness support/unit mismatch")
				check_close(pair_metrics[COMPARISON_METRICS[0]]["value"], ratio, f"{where} roughness ratio")
				check_close(pair_metrics[COMPARISON_METRICS[1]]["value"], None if ratio is None else 1.0 - ratio, f"{where} roughness reduction")
				expected_delta = float(Fraction.from_float(reference_metrics_by_exp[exp_id]["net_change"])
								- Fraction.from_float(reference_metrics_by_exp["E01"]["net_change"]))
				net_change_metric = pair_metrics[COMPARISON_METRICS[2]]
				require(net_change_metric["status"] == "Defined" and net_change_metric["reasonCode"] is None
					and net_change_metric["numericalUnit"] == LEVEL_UNIT
					and net_change_metric["expectedSupport"] == 126 and net_change_metric["realizedSupport"] == 126,
					f"{where}: net-change comparison status/support/unit mismatch")
				check_close(net_change_metric["value"], expected_delta, f"{where} net-change difference")
				direction_counts = [0] * 9
				agreement = 0
				for index in range(1, 126):
					identity_values = reference_levels_by_exp["E01"]
					transformed_values = reference_levels_by_exp[exp_id]
					left = classify(identity_values[index] - identity_values[index - 1], identity_values[index], identity_values[index - 1])
					right = classify(transformed_values[index] - transformed_values[index - 1], transformed_values[index], transformed_values[index - 1])
					direction_counts[left * 3 + right] += 1
					agreement += left == right
				direction = pair_metrics[COMPARISON_METRICS[3]]
				require(direction["status"] == "Defined" and direction["reasonCode"] is None
					and direction["numericalUnit"] == AGREEMENT_UNIT
					and direction["expectedSupport"] == 125 and direction["realizedSupport"] == 125
					and direction["denominator"] == 125 and direction["numerator"] == agreement
					and direction["directionPolicy"] == "aetherion.a2.direction-classification.numeric-deadband.v1"
					and direction["directionContingencyCounts"] == direction_counts
					and sum(direction["directionContingencyCounts"]) == 125,
					f"{where}: direction status/policy/contingency accounting mismatch")
				check_close(direction["value"], agreement / 125, f"{where} direction agreement")
				comparisons_checked += 1

		primary_by_transform = {
			experiment: comparison_by_key[("PrimaryRealizedCohort", ordinal, "E01", experiment)]
			for experiment in TRANSFORMATIONS
		}
		origin_summaries.append({
			"origin": origin,
			"E01_rms1": candidate_configs[ordinal]["E01"]["metrics"][8]["value"],
			"E02_rms1": candidate_configs[ordinal]["E02"]["metrics"][8]["value"],
			"E03_rms1": candidate_configs[ordinal]["E03"]["metrics"][8]["value"],
			"E04_rms1": candidate_configs[ordinal]["E04"]["metrics"][8]["value"],
			"E02_direction": primary_by_transform["E02"]["metrics"][3]["value"],
		})

	require(len(comparison_by_key) == 42, f"{fixture_id}: comparison key count mismatch")
	coverage = fixture["coverage"]
	computed_common = sum(candidate["commonCohortMember"] is True for candidate in fixture["candidates"])
	computed_primary_realized = sum(
		candidate["commonCohortMember"] is True
		and all(configuration["status"] == "Succeeded" for configuration in candidate["configurations"])
		for candidate in fixture["candidates"]
	)
	computed_attempts = sum(
		configuration["status"] in ("Succeeded", "Failed")
		for candidate in fixture["candidates"] for configuration in candidate["configurations"]
	)
	computed_primary_comparisons = sum(key[0] == "PrimaryRealizedCohort" for key in comparison_by_key)
	computed_supplementary_comparisons = sum(key[0] == "SupplementaryPairwise" for key in comparison_by_key)
	require(coverage["scheduledCandidateCount"] == 7
		and coverage["commonCohortEligibleCount"] == computed_common == 7
		and coverage["primaryRealizedOriginCount"] == computed_primary_realized == 7
		and coverage["attemptedConfigurationCount"] == computed_attempts == 28
		and coverage["primaryComparisonCount"] == computed_primary_comparisons == 21
		and coverage["supplementaryComparisonCount"] == computed_supplementary_comparisons == 21,
		f"{fixture_id}: top-level population counts do not reconstruct from individual records")
	coverage_configs = exact_identifier_map(coverage["configurations"], EXPERIMENTS, "experimentIdentifier", f"{fixture_id} coverage configuration")
	require([item["experimentIdentifier"] for item in coverage["configurations"]] == list(EXPERIMENTS),
		f"{fixture_id}: configuration coverage order mismatch")
	for experiment in EXPERIMENTS:
		eligible = sum(candidate_configs[ordinal][experiment]["eligibilityStatus"] == "Eligible" for ordinal in range(7))
		attempted = sum(candidate_configs[ordinal][experiment]["status"] in ("Succeeded", "Failed") for ordinal in range(7))
		successful = sum(candidate_configs[ordinal][experiment]["status"] == "Succeeded" for ordinal in range(7))
		failed = sum(candidate_configs[ordinal][experiment]["status"] == "Failed" for ordinal in range(7))
		item = coverage_configs[experiment]
		require(item == {
			"experimentIdentifier": experiment,
			"expectedOriginCount": 7,
			"eligibleOriginCount": eligible,
			"attemptedOriginCount": attempted,
			"successfulOriginCount": successful,
			"failedOriginCount": failed,
			"preflightExcludedOriginCount": 7 - eligible,
		}, f"{fixture_id} {experiment}: configuration coverage does not reconstruct from individual records")
		require((eligible, attempted, successful, failed) == (7, 7, 7, 0),
			f"{fixture_id} {experiment}: expected 7 eligible/attempted/successful configurations")

	validate_aggregate_inventory_and_values(fixture, candidate_configs, comparison_by_key)
	return {"id": fixture_id, "fingerprint": fingerprint, "origins": origin_summaries, "pairedComparisonsChecked": comparisons_checked}


def aggregate_inventory() -> tuple[tuple[str, str], ...]:
	configuration_keys = tuple(
		(f"configuration.{experiment}", metric)
		for experiment in EXPERIMENTS
		for metric in AGGREGATE_SCALAR_METRICS
	)
	comparison_keys = tuple(
		(f"{population}.E01-{experiment}", metric)
		for population in POPULATIONS
		for experiment in TRANSFORMATIONS
		for metric in COMPARISON_METRICS
	)
	return configuration_keys + comparison_keys


def validate_aggregate_inventory_and_values(
	fixture: dict,
	candidate_configs: dict,
	comparison_by_key: dict,
	candidate_ordinals: tuple[int, ...] = tuple(range(7)),
) -> None:
	fixture_id = fixture["id"]
	expected_count = len(candidate_ordinals)
	aggregates = fixture["aggregates"]
	keys = [(item["populationIdentifier"], item["metricIdentifier"]) for item in aggregates]
	require(len(keys) == len(set(keys)), f"{fixture_id}: duplicate aggregate record")
	require(set(keys) == set(aggregate_inventory()), f"{fixture_id}: aggregate inventory is missing, duplicated, or unexpected")
	aggregate_by_key = {key: item for key, item in zip(keys, aggregates, strict=True)}
	comparison_metric_units = {
		COMPARISON_METRICS[0]: RATIO_UNIT,
		COMPARISON_METRICS[1]: RATIO_UNIT,
		COMPARISON_METRICS[2]: LEVEL_UNIT,
		COMPARISON_METRICS[3]: AGREEMENT_UNIT,
	}

	for population_identifier, metric_identifier in aggregate_inventory():
		aggregate = aggregate_by_key[(population_identifier, metric_identifier)]
		if population_identifier.startswith("configuration."):
			experiment = population_identifier.removeprefix("configuration.")
			eligible_records = [candidate_configs[ordinal][experiment] for ordinal in candidate_ordinals]
			eligible = sum(config["eligibilityStatus"] == "Eligible" for config in eligible_records)
			attempted = sum(config["status"] in ("Succeeded", "Failed") for config in eligible_records)
			successful_records = [config for config in eligible_records if config["status"] == "Succeeded"]
			successful = len(successful_records)
			unit = SCALAR_METRICS[metric_identifier][2]
			defined_values: list[float] = []
			undefined = 0
			unavailable = 0
			for config in successful_records:
				metric = metric_map(config, f"{fixture_id} {experiment} aggregate source")[metric_identifier]
				if metric["status"] == "Available":
					require(metric["value"] is not None, f"{fixture_id}: Available aggregate source metric lacks value")
					defined_values.append(metric["value"])
				elif metric["status"] == "MathematicallyUndefined":
					require(metric["reasonCode"] is not None, f"{fixture_id}: undefined aggregate source metric lacks reason")
					undefined += 1
				else:
					unavailable += 1
		else:
			population, pair = population_identifier.split(".", 1)
			experiment = pair.split("-")[1]
			if population == "PrimaryRealizedCohort":
				eligible = sum(
					all(candidate_configs[ordinal][name]["eligibilityStatus"] == "Eligible" for name in EXPERIMENTS)
					for ordinal in candidate_ordinals
				)
			else:
				eligible = sum(
					candidate_configs[ordinal]["E01"]["eligibilityStatus"] == "Eligible"
					and candidate_configs[ordinal][experiment]["eligibilityStatus"] == "Eligible"
					for ordinal in candidate_ordinals
				)
			group = [
				comparison
				for key, comparison in comparison_by_key.items()
				if key[0] == population and key[1] in candidate_ordinals and key[2] == "E01" and key[3] == experiment
			]
			attempted = len(group)
			unit = comparison_metric_units[metric_identifier]
			defined_values = []
			undefined = 0
			successful = 0
			for comparison in group:
				metric = exact_identifier_map(comparison["metrics"], COMPARISON_METRICS, "identifier", "comparison aggregate source")[metric_identifier]
				if metric["status"] == "Defined":
					require(metric["value"] is not None, f"{fixture_id}: Defined comparison aggregate source lacks value")
					defined_values.append(metric["value"])
					successful += 1
				elif metric["status"] == "MathematicallyUndefined":
					require(metric["value"] is None and metric["reasonCode"] is not None,
						f"{fixture_id}: undefined comparison aggregate source is inconsistent")
					undefined += 1
					successful += 1
			unavailable = 0

		defined_count = len(defined_values)
		expected_fields = {
			"expectedOriginCount": expected_count,
			"eligibleOriginCount": eligible,
			"attemptedOriginCount": attempted,
			"successfulOriginCount": successful,
			"preflightExcludedOriginCount": expected_count - eligible,
			"eligibleNotAttemptedOriginCount": eligible - attempted,
			"attemptedFailedOriginCount": attempted - successful,
			"definedMetricCount": defined_count,
			"undefinedMetricCount": undefined,
			"successfulUnavailableMetricCount": unavailable,
			"coverageNumerator": defined_count,
			"coverageDenominator": expected_count,
			"numericalUnit": unit,
		}
		for field, expected in expected_fields.items():
			require(aggregate[field] == expected,
				f"{fixture_id}: aggregate {population_identifier} {metric_identifier} {field}={aggregate[field]!r}, expected {expected!r} reconstructed from records")
		if defined_count == 0:
			require(aggregate["summaryStatus"] == "NoDefinedValues" and aggregate["summaryFailureCode"] is None,
				f"{fixture_id}: empty aggregate population summary status mismatch")
			check_close(aggregate["mean"], None, f"{fixture_id} aggregate mean {population_identifier} {metric_identifier}")
			check_close(aggregate["minimum"], None, f"{fixture_id} aggregate min {population_identifier} {metric_identifier}")
			check_close(aggregate["maximum"], None, f"{fixture_id} aggregate max {population_identifier} {metric_identifier}")
		else:
			require(aggregate["summaryStatus"] == "Available" and aggregate["summaryFailureCode"] is None,
				f"{fixture_id}: defined aggregate summary status mismatch")
			check_close(aggregate["mean"], exact_mean(defined_values), f"{fixture_id} aggregate mean {population_identifier} {metric_identifier}")
			check_close(aggregate["minimum"], min(defined_values), f"{fixture_id} aggregate min {population_identifier} {metric_identifier}")
			check_close(aggregate["maximum"], max(defined_values), f"{fixture_id} aggregate max {population_identifier} {metric_identifier}")


def validate_retrospective(execution: dict) -> None:
	fixture_id = "S02"
	source = expected_fixture_values(fixture_id, FIXTURE_COUNT)
	dates = list(EXPECTED_SESSION_DATES[:FIXTURE_COUNT])
	require(execution["id"] == fixture_id and execution["status"] == "Completed",
		"retrospective execution fixture identity/lifecycle differs")
	require(execution["sourceDates"] == dates and execution["sourceRows"] == list(range(2, FIXTURE_COUNT + 2)),
		"retrospective original source dates/rows differ from the frozen fixture")
	require(execution["values"] == [f"{value:.6f}" for value in source],
		"retrospective source values differ from the frozen fixture")
	require(len(execution["candidates"]) == 1, "retrospective execution must retain exactly one candidate")
	candidate = execution["candidates"][0]
	ordinal = 0
	source_index = 189
	fit_start = source_index - 125
	origin = dates[source_index]
	fit_source = source[fit_start:source_index + 1]
	require(candidate["candidateOrdinal"] == ordinal and candidate["origin"] == origin and candidate["cutoff"] is None,
		"retrospective candidate ordinal/origin/null cutoff mismatch")
	require(candidate["commonCohortMember"] is True, "retrospective candidate is not in the expected complete population")
	expected_fit_mappings = [expected_mapping(fit_start + index, index, retrospective=True) for index in range(126)]
	require(candidate["fittingMappings"] == expected_fit_mappings,
		"retrospective fitting source mappings do not preserve unknown availability evidence")
	fitting_values = [Decimal(value) for value in candidate["fittingDecimalValues"]]
	require(fitting_values == fit_source, "retrospective fitting decimal values differ from authoritative source rows")
	for index, (actual, expected) in enumerate(zip(candidate["fittingValues"], fit_source, strict=True)):
		check_close(actual, to_double(expected), f"retrospective fitting value[{index}]")
	metadata = candidate["fittingSupportMetadata"]
	require(metadata["sourceSha256"] == expected_source_sha256(fixture_id, source, dates, include_availability=False)
		and metadata["admissionMode"] == "Retrospective"
		and metadata["originSession"] == origin
		and metadata["informationCutoffUtc"] is None
		and metadata["availabilityPolicyIdentifier"] == "UnknownHistoricalAvailability"
		and metadata["historicalEvidenceIndependentlyVerified"] is False
		and metadata["windowPolicy"] == "RollingObservationCount"
		and metadata["requestedFittingObservationCount"] == 126
		and metadata["effectiveFittingObservationCount"] == 126
		and metadata["fittingStartSession"] == dates[fit_start]
		and metadata["fittingEndSession"] == origin,
		"retrospective import/admission/fitting metadata mismatch")
	require(metadata["importId"].startswith("import-") and len(metadata["importFingerprint"]) >= 64,
		"retrospective verified-import identities are missing")
	targets = [
		{"horizon": horizon, "numericalCoordinate": 125 + horizon, "targetSession": EXPECTED_SESSION_DATES[source_index + horizon]}
		for horizon in range(1, 6)
	]
	require(candidate["prospectiveTargets"] == targets, "retrospective prospective target mappings differ")
	fitting_identity = independently_calculate_fitting_support_identity(
		metadata, fitting_values, expected_fit_mappings, candidate["prospectiveTargets"])
	require(candidate["fittingSupportIdentity"] == fitting_identity,
		"retrospective fitting-support identity does not independently reconstruct")

	configs = exact_identifier_map(candidate["configurations"], EXPERIMENTS, "experimentIdentifier", "retrospective configuration")
	require([config["experimentIdentifier"] for config in candidate["configurations"]] == list(EXPERIMENTS),
		"retrospective E01-E04 configuration order differs")
	candidate_configs = {ordinal: configs}
	reference_metrics_by_exp = {}
	reference_levels_by_exp = {}
	for experiment in EXPERIMENTS:
		config = configs[experiment]
		where = f"retrospective candidate {ordinal} {experiment}"
		warmup_count = WARMUP[experiment]
		warmup_start = fit_start - warmup_count
		warmup_source = source[warmup_start:fit_start]
		warmup_values = [Decimal(value) for value in config["warmupValues"]]
		expected_warmup_mappings = [
			expected_mapping(warmup_start + index, index - warmup_count, retrospective=True)
			for index in range(warmup_count)
		]
		require(config["status"] == "Succeeded" and config["eligibilityStatus"] == "Eligible"
			and config["requiredFittingObservationCount"] == 126
			and config["requiredWarmupObservationCount"] == warmup_count
			and warmup_values == warmup_source
			and config["warmupMappings"] == expected_warmup_mappings,
			f"{where}: successful eligibility or exact warm-up evidence mismatch")
		warmup_metadata = config["warmupMetadata"]
		require(warmup_metadata["admissionMode"] == "Retrospective"
			and warmup_metadata["originSession"] == origin
			and warmup_metadata["informationCutoffUtc"] is None
			and warmup_metadata["requestedWarmupObservationCount"] == warmup_count
			and warmup_metadata["warmupStartSession"] == (dates[warmup_start] if warmup_count else None)
			and warmup_metadata["warmupEndSession"] == (dates[fit_start - 1] if warmup_count else None),
			f"{where}: retrospective warm-up metadata mismatch")
		require(warmup_metadata["sourceSha256"] == metadata["sourceSha256"],
			f"{where}: retrospective warm-up source checksum mismatch")
		warmup_identity = independently_calculate_warmup_support_identity(
			fitting_identity, warmup_source, expected_warmup_mappings)
		require(config["warmupSupportIdentity"] == warmup_identity,
			f"{where}: retrospective warm-up support identity mismatch")
		transformed = [exact_sma(source, endpoint, WINDOWS[experiment]) for endpoint in range(fit_start, source_index + 1)]
		residuals = [
			float(Fraction.from_float(to_double(source[fit_start + index])) - Fraction.from_float(transformed[index]))
			for index in range(126)
		]
		require(config["transformedMappings"] == expected_fit_mappings and config["residualMappings"] == expected_fit_mappings,
			f"{where}: transformed/residual source mappings differ")
		for index, (actual, expected) in enumerate(zip(config["transformed"], transformed, strict=True)):
			check_close(actual, expected, f"{where} transformed[{index}]")
		for index, (actual, expected) in enumerate(zip(config["residuals"], residuals, strict=True)):
			check_close(actual, expected, f"{where} residual[{index}]")
		metrics_reference = calculate_metrics(transformed, residuals)
		validate_metric_inventory(config, metrics_reference, where)
		reference_metrics_by_exp[experiment] = metrics_reference
		reference_levels_by_exp[experiment] = transformed
		operations = exact_identifier_map(
			config["operations"],
			("AnalyzeSignal", "AnalyzeFirstDifferences", "AnalyzeSecondDifferences", "AnalyzeResiduals"),
			"operation", f"{where} operation")
		require(operations["AnalyzeSignal"]["series"] is None and operations["AnalyzeResiduals"]["series"] is None,
			f"{where}: level operations unexpectedly retained a point series")
		for series_points, order, values_key in (
			(operations["AnalyzeFirstDifferences"]["series"], 1, "first"),
			(operations["AnalyzeSecondDifferences"]["series"], 2, "second"),
		):
			require(series_points is not None and len(series_points) == 126 - order,
				f"{where}: difference operation output count mismatch")
			for local_index, point in enumerate(series_points):
				endpoint = order + local_index
				require(point["originalFittingEndpointCoordinate"] == endpoint
					and point["numericalEvaluationCoordinate"] == endpoint - (0.5 if order == 1 else 1.0)
					and point["causalAvailabilityCoordinate"] == endpoint
					and point["mapping"] == expected_fit_mappings[endpoint],
					f"{where}: retrospective difference endpoint/evaluation/availability mapping mismatch")
				check_close(point["value"], metrics_reference[values_key][local_index],
					f"{where} order-{order} difference[{local_index}]")

		coverage = execution["coverage"]
	require(coverage["scheduledCandidateCount"] == 1
		and coverage["commonCohortEligibleCount"] == 1
		and coverage["primaryRealizedOriginCount"] == 1
		and coverage["attemptedConfigurationCount"] == 4
		and coverage["primaryComparisonCount"] == 3
		and coverage["supplementaryComparisonCount"] == 3,
		"retrospective population counts differ from the single complete four-way candidate")
	coverage_configs = exact_identifier_map(coverage["configurations"], EXPERIMENTS, "experimentIdentifier", "retrospective coverage")
	for experiment in EXPERIMENTS:
		require(coverage_configs[experiment] == {
			"experimentIdentifier": experiment,
			"expectedOriginCount": 1,
			"eligibleOriginCount": 1,
			"attemptedOriginCount": 1,
			"successfulOriginCount": 1,
			"failedOriginCount": 0,
			"preflightExcludedOriginCount": 0,
		}, f"retrospective {experiment} coverage does not reconstruct")

	comparison_by_key = {}
	for comparison in execution["comparisons"]:
		key = (comparison["population"], comparison["candidateOrdinal"], comparison["originExperimentIdentifier"], comparison["transformedExperimentIdentifier"])
		require(key not in comparison_by_key, f"retrospective: duplicate comparison key {key}")
		comparison_by_key[key] = comparison
	expected_keys = {
		(population, ordinal, "E01", experiment)
		for population in POPULATIONS
		for experiment in TRANSFORMATIONS
	}
	require(set(comparison_by_key) == expected_keys, "retrospective primary/supplementary comparison inventory differs")
	for (population, _, _, experiment), comparison in comparison_by_key.items():
		where = f"retrospective {population} E01-{experiment}"
		require(comparison["origin"] == origin and comparison["cutoff"] is None
			and comparison["fittingSupportIdentity"] == fitting_identity,
			f"{where}: retrospective origin/cutoff/support identity mismatch")
		expected_domains = (("Levels", 126, 0), ("FirstDifferences", 125, 1), ("SecondDifferences", 124, 2))
		require([support["domain"] for support in comparison["supports"]] == [item[0] for item in expected_domains],
			f"{where}: support domain inventory differs")
		for support, (domain, count, order) in zip(comparison["supports"], expected_domains, strict=True):
			require(support["expectedCount"] == count and support["realizedCount"] == count
				and support["numericalUnit"] == LEVEL_UNIT,
				f"{where} {domain}: matched-support count/unit mismatch")
			for local_index, coordinate in enumerate(support["coordinates"]):
				endpoint = order + local_index
				expected_source_mapping = expected_fit_mappings[endpoint]
				expected_evaluation = endpoint - (0.5 if order == 1 else 1.0 if order == 2 else 0.0)
				require(coordinate["originalEndpointCoordinate"] == endpoint
					and coordinate["referenceLocalNumericalIndex"] == local_index
					and coordinate["transformedLocalNumericalIndex"] == local_index
					and coordinate["referenceEvaluationCoordinate"] == expected_evaluation
					and coordinate["transformedEvaluationCoordinate"] == expected_evaluation
					and coordinate["referenceCausalAvailabilityCoordinate"] == endpoint
					and coordinate["transformedCausalAvailabilityCoordinate"] == endpoint
					and coordinate["reference"] == expected_source_mapping
					and coordinate["transformed"] == expected_source_mapping,
					f"{where} {domain}: actual retrospective comparison mapping/coordinates differ")
		pair_metrics = exact_identifier_map(comparison["metrics"], COMPARISON_METRICS, "identifier", f"{where} metric")
		identity_rms = reference_metrics_by_exp["E01"]["rms_first"]
		transformed_rms = reference_metrics_by_exp[experiment]["rms_first"]
		ratio = None if identity_rms == 0 else transformed_rms / identity_rms
		check_close(pair_metrics[COMPARISON_METRICS[0]]["value"], ratio, f"{where} roughness ratio")
		check_close(pair_metrics[COMPARISON_METRICS[1]]["value"], None if ratio is None else 1.0 - ratio,
			f"{where} roughness reduction")
		for identifier in COMPARISON_METRICS[:2]:
			metric = pair_metrics[identifier]
			if ratio is None:
				require(metric["status"] == "MathematicallyUndefined" and metric["reasonCode"] == "undefined.zero-denominator",
					f"{where} {identifier}: zero-denominator reason mismatch")
			else:
				require(metric["status"] == "Defined" and metric["reasonCode"] is None,
					f"{where} {identifier}: defined roughness status mismatch")
		expected_delta = float(Fraction.from_float(reference_metrics_by_exp[experiment]["net_change"])
			- Fraction.from_float(reference_metrics_by_exp["E01"]["net_change"]))
		check_close(pair_metrics[COMPARISON_METRICS[2]]["value"], expected_delta, f"{where} net-change difference")
		direction = pair_metrics[COMPARISON_METRICS[3]]
		agreement = sum(
			classify(reference_levels_by_exp["E01"][index] - reference_levels_by_exp["E01"][index - 1],
				reference_levels_by_exp["E01"][index], reference_levels_by_exp["E01"][index - 1])
			== classify(reference_levels_by_exp[experiment][index] - reference_levels_by_exp[experiment][index - 1],
				reference_levels_by_exp[experiment][index], reference_levels_by_exp[experiment][index - 1])
			for index in range(1, 126)
		)
		check_close(direction["value"], agreement / 125, f"{where} direction agreement")

	require(len(execution["aggregates"]) == 80, "retrospective aggregate inventory count differs")
	validate_aggregate_inventory_and_values(execution, candidate_configs, comparison_by_key, (ordinal,))


def validate_study(result: dict) -> list[dict]:
	require(result["protocol"] == "aetherion.a2.synthetic-experiment.v1", "unexpected study protocol")
	require(result["sourceCommit"] == EXPECTED_SOURCE_COMMIT, "study source baseline mismatch")
	require(result["tensorSpaceSourceCommit"] == EXPECTED_TENSORSPACE_COMMIT, "study TensorSpace baseline mismatch")
	require(result["calendarIdentifier"] == "us-equity" and result["calendarVersion"] == "1.0",
		"study calendar identity differs from frozen NYSE fixture")
	require(result["exceptionalClosure"] == EXPECTED_EXCEPTIONAL_CLOSURE,
		"study exceptional closure differs from frozen calendar fixture")
	require(len(EXPECTED_SESSION_DATES) == 195
		and len(set(EXPECTED_SESSION_DATES)) == 195
		and list(EXPECTED_SESSION_DATES) == sorted(EXPECTED_SESSION_DATES)
		and EXPECTED_SESSION_DATES[0] == "2023-01-03"
		and EXPECTED_EXCEPTIONAL_CLOSURE not in EXPECTED_SESSION_DATES,
		"checked-in expected session fixture is malformed")
	session_fixture_path = Path(__file__).with_name("a2_1_2_1d_expected_sessions.txt")
	require(hashlib.sha256(session_fixture_path.read_bytes()).hexdigest() == EXPECTED_SESSION_FIXTURE_SHA256
		and all(date.fromisoformat(session).isoformat() == session and date.fromisoformat(session).weekday() < 5
			for session in EXPECTED_SESSION_DATES),
		"frozen expected session calendar fixture checksum or date structure differs")
	fixture_ids = [fixture["id"] for fixture in result["fixtures"]]
	require(fixture_ids == list(EXPECTED_FIXTURES),
		f"study fixture inventory/order mismatch; got={fixture_ids}")
	summaries = [validate_fixture(fixture, result["calendarIdentifier"], result["calendarVersion"]) for fixture in result["fixtures"]]
	require(sum(len(fixture["candidates"]) * len(EXPERIMENTS) for fixture in result["fixtures"]) == 364,
		"study did not contain exactly 364 configuration records")
	require(sum(summary["pairedComparisonsChecked"] for summary in summaries) == 546,
		"study did not independently verify exactly 546 comparisons")
	require(sum(len(fixture["aggregates"]) for fixture in result["fixtures"]) == 1040,
		"study did not contain exactly 1,040 aggregate records")
	retrospective = result["retrospective"]
	require(retrospective["status"] == "Completed"
		and retrospective["candidateCount"] == 1
		and retrospective["primaryOrigins"] == 1
		and retrospective["attemptedConfigurations"] == 4
		and retrospective["cutoff"] is None
		and retrospective["sourceAvailabilityPolicy"] == "UnknownHistoricalAvailability"
		and retrospective["primaryComparisonCount"] == 3
		and retrospective["supplementaryComparisonCount"] == 3
		and retrospective["aggregateCount"] == 80,
		"retrospective compatibility status, null cutoff, or population differs")
	require(retrospective["configurationStatuses"] == [
		{"experimentIdentifier": experiment, "status": "Succeeded"} for experiment in EXPERIMENTS
	], "retrospective configuration inventory/status differs")
	validate_retrospective(retrospective["execution"])
	return summaries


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
	summaries = validate_study(result)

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
		"Each fixture had seven strictly admitted complete four-way origins and 42 paired comparisons (21 primary and 21 supplementary). Each successful configuration had the exact 16-metric inventory, including observation count and both raw difference series. The oracle independently checked fitting/transformed/residual/warm-up mappings, strict cutoffs, comparison-support mappings, all 80 aggregate records per fixture, and the retrospective null-cutoff population.",
		"The numerical reference represents binary64 inputs exactly as rational values for SMA sums, raw second-difference stencils, means, RMS, population standard deviation and absolute magnitudes, rounding at the documented final binary64 boundary. The predeclared numeric tolerance was unchanged.",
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
