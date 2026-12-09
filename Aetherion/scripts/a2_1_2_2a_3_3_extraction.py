#!/usr/bin/env python3
"""Read-only extraction and selective access for the accepted long-history study."""

from __future__ import annotations

import argparse
import csv
import ctypes
import hashlib
import json
import os
import shutil
import struct
import sys
import tempfile
import time
from datetime import datetime
from pathlib import Path

import a2_1_2_2a_3_0_populated_reference as cf1
import a2_1_2_2a_3_2_artifacts as artifacts
import a2_1_2_2a_3_2_segmented_evidence as segmented
import a2_1_2_2a_3_2_study as study


SCHEMA = "aetherion.a2.long-history-scientific-extraction.v1"
SCHEMA_VERSION = 1
LEDGER_SHA256 = "611874c814793b7181b23648441c90d03c57d95a03bceb4b5e639ae40febab04"
NULL = r"\N"
EXPECTED_TOTALS = {
	"experiments": 45,
	"scheduledOrigins": 1035,
	"configurationSlots": 16560,
	"eligibleConfigurations": 12165,
	"attemptedConfigurations": 12165,
	"successfulConfigurations": 12165,
	"ineligibleConfigurations": 4395,
	"failedConfigurations": 0,
	"aggregateRecords": 84240,
	"aggregateOriginAssociations": 1937520,
}

DATASET_COLUMNS = {
	"D01": ("fixtureId", "variantId", "sourceChecksumSha256", "datasetFingerprint",
		"specificationIdentity", "preflightIdentity", "numericalResultIdentity",
		"resultContentIdentity", "aggregateEvidenceIdentity", "manifestIdentity",
		"manifestSha256", "independentReportPath", "independentReportSha256",
		"scheduledOrigins", "configurationSlots", "eligibleConfigurations",
		"attemptedConfigurations", "successfulConfigurations", "ineligibleConfigurations",
		"failedConfigurations", "aggregateRecords", "aggregateOriginAssociations"),
	"D02": ("fixtureId", "variantId", "scheduleOrdinal", "scheduledSessionOrdinal",
		"sessionDate", "physicalSourceRow", "eligibleObservationCoordinate", "originCutoffUtc",
		"windowIdentifier", "transformationIdentifier", "configurationIndex", "eligibilityStatus",
		"executionStatus", "exclusionReason", "failureCode", "fittingStartSession",
		"fittingEndSession", "warmupStartSession", "warmupEndSession", "expectedFittingCount",
		"realizedFittingCount", "expectedWarmupCount", "realizedWarmupCount",
		"expectedOutputCount", "realizedOutputCount", "fittingSupportIdentity",
		"warmupSupportIdentity", "expectedSupportCount", "realizedSupportCount"),
	"D03": ("fixtureId", "variantId", "scheduleOrdinal", "sessionDate", "windowIdentifier",
		"transformationIdentifier", "configurationIndex", "operationIndex", "metricIdentifier",
		"metricKind", "hasSeries", "valueJson", "valueBinary64Bits", "unit", "status",
		"reason", "expectedCount", "realizedCount", "denominatorJson", "numeratorJson",
		"effectiveSignalIdentityJson", "seriesEvidenceAvailable", "metricEvidenceJson"),
	"D04": ("fixtureId", "variantId", "scheduleOrdinal", "sessionDate", "comparisonFamily",
		"windowIdentifier", "referenceTransformation", "transformationIdentifier", "metricIdentifier",
		"populationKey", "populationRole", "sharedPrimaryPopulationKey", "valueJson", "unit",
		"status", "reason", "expectedCount", "realizedCount", "numeratorJson", "denominatorJson",
		"directionContingencyJson", "supportEvidenceJson", "metricEvidenceJson"),
	"D05": ("fixtureId", "variantId", "scheduleOrdinal", "sessionDate", "referenceWindow",
		"alternateWindow", "transformationIdentifier", "metricIdentifier", "populationKey",
		"referenceValueJson", "referenceStatus", "referenceReason", "alternateValueJson",
		"alternateStatus", "alternateReason", "signedDifferenceJson", "differenceStatus",
		"differenceReason", "unit", "referenceFittingStart", "alternateFittingStart",
		"referenceOutputCount", "alternateOutputCount", "metricEvidenceJson"),
	"D06": ("fixtureId", "variantId", "scheduleOrdinal", "sessionDate", "referenceWindow",
		"alternateWindow", "transformationIdentifier", "domain", "supportRole", "primary",
		"populationKey", "expectedSupportIdentity", "realizedSupportIdentity", "expectedSupportCount",
		"realizedSupportCount", "signedDifferenceSummaryJson", "unit", "status", "reason",
		"pointEvidenceCount"),
	"D07": ("fixtureId", "variantId", "scheduleOrdinal", "sessionDate", "populationKey",
		"supportRole", "expectedEligible", "realizedMember", "realizedState", "exclusionReasonCodes",
		"expectedPopulationIdentity", "realizedPopulationIdentity", "expectedOrigins"),
	"D07C": ("fixtureId", "variantId", "populationKey", "supportRole", "expectedOrigins",
		"expectedEligibleOrigins", "realizedMemberOrigins", "excludedOrigins"),
	"D08": ("fixtureId", "variantId", "aggregateKey", "populationKey", "metricIdentifier",
		"valueRole", "unit", "summaryStatus", "summaryFailureCode", "meanJson", "minimumJson",
		"maximumJson", "expectedOrigins", "eligibleOrigins", "attemptedOrigins", "successfulOrigins",
		"definedOrigins", "undefinedOrigins", "unavailableOrigins", "excludedOrigins", "failedOrigins",
		"coverageNumerator", "coverageDenominator", "coverageJson", "aggregateEvidenceJson"),
	"D08A": ("fixtureId", "variantId", "aggregateKey", "populationKey", "candidateOrdinal",
		"state", "reason", "valueJson", "valueBinary64Bits"),
	"D10": ("fixtureId", "variantId", "signalFamily", "signalFamilyDescription",
		"familyDefinitionVersion", "eventType",
		"scheduledEventOrdinal", "eventDate", "eventMagnitude", "eventMagnitudeUnit",
		"persistentBoundary", "availableAtUtc", "annotationSource"),
}

DATASET_FILES = {
	"D01": "D01_experiment_inventory.csv",
	"D02": "D02_origin_configuration_inventory.csv",
	"D03": "D03_descriptive_metric_observations.csv",
	"D04": "D04_transformation_comparisons.csv",
	"D05": "D05_training_window_comparisons.csv",
	"D06": "D06_common_coordinate_comparisons.csv",
	"D07": "D07_population_membership.csv",
	"D07C": "D07_population_coverage.csv",
	"D08": "D08_aggregate_evidence.csv",
	"D08A": "D08_aggregate_origin_associations.csv",
	"D10": "D10_frozen_event_annotations.csv",
}

FAMILY_DEFINITIONS = {
	"L01": "constant",
	"L02": "ascending exact ramp",
	"L03": "descending exact ramp",
	"L04": "alternating",
	"L05": "periodic",
	"L06": "mixed periodic",
	"L07": "transient shocks",
	"L08": "persistent level shift",
	"L09": "slope reversal",
	"L10": "trend and periodic",
	"L11": "periodic and irregular",
	"L12": "trend, periodic, irregular, and shocks",
	"L13": "deterministic irregular",
	"L14": "drift and persistent shift",
	"L15": "sparse shocks",
}

FROZEN_EVENTS = {
	"L07": ((150, "transient-shock", "40", "source-value"),
			 (160, "transient-shock", "-30", "source-value"),
			 (320, "transient-shock", "25", "source-value")),
	"L08": ((150, "persistent-level-shift", "8", "source-value"),),
	"L09": ((150, "slope-reversal", "-0.50", "source-value-per-scheduled-ordinal"),),
	"L12": ((150, "additive-shock", "12", "source-value"),
			 (163, "additive-shock", "-8", "source-value")),
	"L14": ((210, "persistent-level-shift", "6", "source-value"),),
	"L15": ((80, "transient-shock", "30", "source-value"),
			 (300, "transient-shock", "-20", "source-value")),
}


class ExtractionError(ValueError):
	"""Invalid accepted input, extraction record, or publication state."""


class ReadDiagnostics:
	"""Small counters collected by the accepted segmented reader callback."""

	def __init__(self):
		self.segment_loads = 0
		self.compressed_bytes = 0
		self.expanded_bytes = 0
		self.decompression_seconds = 0.0
		self.json_seconds = 0.0
		self.names = {}

	def segment_read(self, name, compressed_bytes, expanded_bytes, decompression_seconds, json_seconds):
		self.segment_loads += 1
		self.compressed_bytes += compressed_bytes
		self.expanded_bytes += expanded_bytes
		self.decompression_seconds += decompression_seconds
		self.json_seconds += json_seconds
		self.names[name] = self.names.get(name, 0) + 1


def canonical_json(value):
	return json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(",", ":"), allow_nan=False)


def sha256_bytes(value):
	return hashlib.sha256(value).hexdigest()


def file_sha256(path):
	digest = hashlib.sha256()
	with Path(path).open("rb") as stream:
		for chunk in iter(lambda: stream.read(1024 * 1024), b""):
			digest.update(chunk)
	return digest.hexdigest()


def _csv_value(value):
	if value is None:
		return NULL
	if isinstance(value, bool):
		return "true" if value else "false"
	if isinstance(value, float):
		if not (value == value and abs(value) != float("inf")):
			raise ExtractionError("non-finite numeric value in accepted evidence")
		return repr(value)
	if isinstance(value, (dict, list, tuple)):
		return canonical_json(value)
	return str(value)


def _number_bits(value):
	if isinstance(value, dict):
		return value.get("bits")
	if isinstance(value, float):
		return struct.pack(">d", value).hex().upper()
	return None


def _value_json(value):
	return None if value is None else canonical_json(value)


def _write_row(writer, fields, row):
	writer.writerow([_csv_value(row.get(field)) for field in fields])


def _writer(stage, dataset):
	path = stage / DATASET_FILES[dataset]
	stream = path.open("w", encoding="utf-8", newline="")
	writer = csv.writer(stream, lineterminator="\n", quoting=csv.QUOTE_MINIMAL)
	writer.writerow(DATASET_COLUMNS[dataset])
	return stream, writer


def _population_role(population_key):
	if population_key.startswith("P-C01-") and population_key.endswith("-FOURWAY"):
		return "complete-fourway-primary"
	if population_key == "P-MATRIX16-REALIZED":
		return "matrix-wide-primary-all-16"
	if population_key.startswith("P-C01-") or population_key.startswith("P-C02-") or population_key.startswith("P-C03-"):
		return "pair-specific-supplementary"
	if population_key.startswith("P-IND-"):
		return "individual-configuration"
	return "accepted-shared-population"


def _accepted_population_keys():
	return {key for key, _ in cf1.accepted_population_definitions()}


def _accepted_support_keys():
	keys = set()
	for window in cf1.WINDOW_IDS:
		for transform in cf1.TRANSFORM_IDS[1:]:
			for domain in ("levels", "residuals", "first-differences"):
				keys.add(f"C01-{window}-E01-{transform}-{domain}")
	for alternate in ("W01", "W03", "W04"):
		for transform in cf1.TRANSFORM_IDS:
			for domain in ("levels", "residuals", "first-differences", "second-differences"):
				keys.add(f"C03-{alternate}-W02-{transform}-{domain}")
	for domain in ("levels", "residuals", "first-differences", "second-differences"):
		keys.add(f"ALL16-{domain}")
	return keys


def _required_configuration_indexes(population_key):
	import re

	def indexes(window, transformations):
		window_index = int(window[1:]) - 1
		return [window_index * 4 + int(item[1:]) - 1 for item in transformations]

	match = re.fullmatch(r"P-IND-(W\d{2})-(E\d{2})", population_key)
	if match:
		return indexes(match.group(1), (match.group(2),))
	match = re.fullmatch(r"P-C01-(W\d{2})-FOURWAY", population_key)
	if match:
		return indexes(match.group(1), ("E01", "E02", "E03", "E04"))
	match = re.fullmatch(r"P-C01-(W\d{2})-E01-(E0[234])", population_key)
	if match:
		return indexes(match.group(1), ("E01", match.group(2)))
	match = re.fullmatch(r"P-C0[23]-(W\d{2})-(W\d{2})-(E0[1-4])", population_key)
	if match:
		return indexes(match.group(1), (match.group(3),)) + indexes(match.group(2), (match.group(3),))
	if population_key == "P-MATRIX16-REALIZED":
		return list(range(16))
	raise ExtractionError("unknown accepted population key: " + population_key)


def _check_exact_indexes(items, field, expected, description):
	observed = [item.get(field) for item in items]
	if observed != list(expected):
		raise ExtractionError(description + " are missing, duplicated, reordered, or unexpected")


def _check_candidate(manifest, ordinal, segment):
	if not isinstance(segment, dict) or set(segment) != {
			"scheduleOrdinal", "preflightCandidate", "executionCandidate"}:
		raise ExtractionError("origin segment has missing or unexpected fields")
	if segment["scheduleOrdinal"] != ordinal:
		raise ExtractionError("origin segment is associated with the wrong schedule ordinal")
	meta = manifest["candidates"][ordinal]
	preflight = segment["preflightCandidate"]
	execution = segment["executionCandidate"]
	for candidate in (preflight, execution):
		origin = candidate.get("origin", {})
		if origin.get("scheduleOrdinal") != ordinal or origin.get("sessionDate") != meta["sessionDate"]:
			raise ExtractionError("candidate origin association differs from its manifest")
	if len(preflight.get("configurations", [])) != 16 or len(execution.get("configurations", [])) != 16:
		raise ExtractionError("candidate does not retain all 16 configuration slots")
	manifest_configs = meta.get("configurations", [])
	if [item.get("index") for item in manifest_configs] != list(range(16)):
		raise ExtractionError("manifest configuration inventory is incomplete")
	preflight_configs = [{"index": index,
		"windowIdentifier": item["configuration"]["windowIdentifier"],
		"experimentIdentifier": item["configuration"]["experimentIdentifier"]}
		for index, item in enumerate(preflight["configurations"])]
	execution_configs = [{"index": item["configurationIndex"],
		"windowIdentifier": item["windowIdentifier"],
		"experimentIdentifier": item["experimentIdentifier"]}
		for item in execution["configurations"]]
	if preflight_configs != manifest_configs or execution_configs != manifest_configs:
		raise ExtractionError("candidate configuration association differs from its manifest")
	if len(preflight.get("expectedSupports", [])) != 88 or len(execution.get("realizedSupports", [])) != 88:
		raise ExtractionError("candidate support inventory differs from the accepted 88-record structure")
	if len(preflight.get("populations", [])) != 57 or len(execution.get("populations", [])) != 57:
		raise ExtractionError("candidate population inventory differs from the accepted 57-record structure")
	for name, records in (("expected supports", preflight["expectedSupports"]),
			("realized supports", execution["realizedSupports"]),
			("preflight populations", preflight["populations"]),
			("execution populations", execution["populations"])):
		key_name = ("expectedSupportKey" if name == "realized supports" else
			"supportKey" if "support" in name else "populationKey")
		keys = [item.get(key_name) for item in records]
		if None in keys or len(keys) != len(set(keys)):
			raise ExtractionError(name + " contain missing or duplicate identifiers")
		if "support" in name and set(keys) != _accepted_support_keys():
			raise ExtractionError(name + " differ from the accepted support-key inventory")
		if "population" in name and set(keys) != _accepted_population_keys():
			raise ExtractionError(name + " differ from the accepted population-key inventory")
	for expected_config, execution_config in zip(preflight["configurations"], execution["configurations"]):
		eligible = expected_config.get("eligibilityStatus") == "Eligible"
		status = execution_config.get("status")
		if status == "Failed" or (eligible and status != "Succeeded") or (not eligible and status == "Succeeded"):
			raise ExtractionError("configuration eligibility and execution lifecycle are inconsistent")
	if len(execution.get("c01Comparisons", [])) != 12:
		raise ExtractionError("C01 comparison inventory differs from the accepted 12 groups")
	if len(execution.get("c02Comparisons", [])) != 12:
		raise ExtractionError("C02 comparison inventory differs from the accepted 12 groups")
	if len(execution.get("c03Comparisons", [])) != 24:
		raise ExtractionError("C03 comparison inventory differs from the accepted 24 pair/role records")
	c01_keys = {(item.get("windowIdentifier"), item.get("transformedIdentifier"), item.get("populationKey"))
		for item in execution["c01Comparisons"]}
	expected_c01 = {(window, transform, f"P-C01-{window}-E01-{transform}")
		for window in cf1.WINDOW_IDS for transform in cf1.TRANSFORM_IDS[1:]}
	if c01_keys != expected_c01:
		raise ExtractionError("C01 comparison keys differ from the accepted pair inventory")
	c02_keys = {(item.get("alternateWindow"), item.get("transformation"), item.get("populationKey"))
		for item in execution["c02Comparisons"]}
	expected_c02 = {(window, transform, f"P-C02-{window}-W02-{transform}")
		for window in ("W01", "W03", "W04") for transform in cf1.TRANSFORM_IDS}
	if c02_keys != expected_c02:
		raise ExtractionError("C02 comparison keys differ from the accepted W02 reference inventory")
	c03_keys = {(item.get("alternateWindow"), item.get("transformation"), item.get("primary"))
		for item in execution["c03Comparisons"]}
	expected_c03 = {(window, transform, primary) for window in ("W01", "W03", "W04")
		for transform in cf1.TRANSFORM_IDS for primary in (False, True)}
	if len(c03_keys) != 24 or c03_keys != expected_c03:
		raise ExtractionError("C03 pair-specific and matrix-wide comparison roles differ from the accepted inventory")
	for comparison in execution["c01Comparisons"]:
		metric_ids = [item.get("identifier") for item in comparison.get("metrics", [])]
		if len(metric_ids) != 4 or set(metric_ids) != set(cf1.C01_METRIC_IDENTIFIERS):
			raise ExtractionError("C01 metric inventory differs from the accepted four scalar metrics")
	for comparison in execution["c02Comparisons"]:
		metric_ids = [item.get("metricIdentifier") for item in comparison.get("metrics", [])]
		if len(metric_ids) != 14 or set(metric_ids) != set(cf1.SCALAR_METRIC_IDENTIFIERS):
			raise ExtractionError("C02 metric inventory differs from the accepted 14 descriptive metrics")
	for comparison in execution["c03Comparisons"]:
		domains = [item.get("domain") for item in comparison.get("domains", [])]
		if len(domains) != 4 or domains != list(cf1.AGGREGATE_DOMAINS):
			raise ExtractionError("C03 domain inventory differs from the accepted four domains")
		if any(domain.get("metric", {}).get("identifier") != cf1.C03_METRIC_IDENTIFIER
				for domain in comparison["domains"]):
			raise ExtractionError("C03 metric identifier differs from the accepted common-coordinate metric")
	for config in execution["configurations"]:
		if config.get("status") != "Succeeded":
			continue
		operations = config.get("operations", [])
		if len(operations) != 4 or any(not isinstance(item, dict) for item in operations):
			raise ExtractionError("successful configuration does not contain all four descriptive operations")
		expected_metric_sets = (
			set(cf1.SCALAR_METRIC_IDENTIFIERS[:6]),
			set(cf1.SCALAR_METRIC_IDENTIFIERS[10:14]),
			{cf1.SCALAR_METRIC_IDENTIFIERS[6], cf1.SCALAR_METRIC_IDENTIFIERS[8], "aetherion.descriptive.signal.first-difference.v1"},
			{cf1.SCALAR_METRIC_IDENTIFIERS[7], cf1.SCALAR_METRIC_IDENTIFIERS[9], "aetherion.descriptive.signal.second-difference.v1"},
		)
		for operation, expected_metrics in zip(operations, expected_metric_sets):
			metric_ids = [item.get("identifier") for item in operation.get("metrics", [])]
			if len(metric_ids) != len(expected_metrics) or set(metric_ids) != expected_metrics:
				raise ExtractionError("successful configuration metric inventory differs from the accepted scalar/series schema")
	return preflight, execution


def _source_coordinates(common):
	observations = common["source"]["observations"]
	by_date = {}
	for coordinate, observation in enumerate(observations):
		date = observation["sessionDate"]
		if date in by_date:
			raise ExtractionError("source observation dates are duplicated")
		by_date[date] = (observation["sourceRowNumber"], coordinate, observation)
	sessions = common["source"]["scheduledSessions"]
	if len(sessions) != 517 or [item.get("ordinal") for item in sessions] != list(range(517)):
		raise ExtractionError("source calendar differs from the accepted 517-session schedule")
	return by_date, {item["sessionDate"]: item["ordinal"] for item in sessions}


def _validate_manifest_binding(manifest, entry, completion):
	if (manifest["manifestIdentity"] != completion["manifestIdentity"]
			or manifest["fixture"]["id"] != entry["fixtureId"]
			or manifest["fixture"]["sourceCsvSha256"] != entry["sourceCsvSha256"]
			or manifest["source"]["sourceChecksumSha256"] != entry["sourceCsvSha256"]
			or manifest["source"]["sourceFingerprint"] != entry["datasetFingerprint"]
			or manifest["specificationIdentity"] != entry["specificationIdentity"]
			or manifest["identities"]["preflight"] != entry["preflightIdentity"]
			or manifest["identities"]["executionPolicy"] != completion["executionPolicyIdentity"]
			or manifest["identities"]["numericalResult"] != completion["numericalResultIdentity"]
			or manifest["identities"]["resultContent"] != completion["resultContentIdentity"]
			or manifest["identities"]["aggregate"] != completion["aggregateEvidenceIdentity"]):
		raise ExtractionError("bundle manifest identity differs from frozen inventory or ledger")


def _validate_common_binding(common, entry, completion):
	if common.get("fixture", {}).get("id") != entry["fixtureId"]:
		raise ExtractionError("common evidence fixture association differs from accepted ledger")
	if common["fixture"].get("variant") != entry["variantId"]:
		raise ExtractionError("common evidence variant association differs from accepted ledger")
	if (common["source"].get("sourceChecksumSha256") != entry["sourceCsvSha256"]
			or common["preflight"].get("preflightIdentity") != entry["preflightIdentity"]
			or common["execution"].get("executionPolicyIdentity") != completion["executionPolicyIdentity"]
			or common["execution"].get("numericalResultIdentity") != completion["numericalResultIdentity"]
			or common["execution"].get("resultContentIdentity") != completion["resultContentIdentity"]):
		raise ExtractionError("common evidence identities differ from the accepted completion record")


def _eligible_coordinates_by_cutoff(coordinates, cutoff):
	observations = sorted((value[2] for value in coordinates.values()), key=lambda item: item["sourceRowNumber"])
	return {observation["sessionDate"]: coordinate
		for coordinate, observation in enumerate(item for item in observations
			if _available_by_cutoff(item["availableAtUtc"], cutoff))}


def _available_by_cutoff(available_at, cutoff):
	def parse(value):
		return datetime.fromisoformat(value.replace("Z", "+00:00"))
	return parse(available_at) <= parse(cutoff)


def _d02_rows(fixture_id, variant_id, ordinal, session_date, cutoff, preflight, execution,
		coordinates, source_ordinals):
	rows = []
	eligible_observation_coordinates = _eligible_coordinates_by_cutoff(coordinates, cutoff)
	for index, (expected, actual) in enumerate(zip(preflight["configurations"], execution["configurations"])):
		config = expected["configuration"]
		fit = expected.get("fittingSupport") or {}
		warm = expected.get("warmupSupport") or {}
		fit_meta = fit.get("metadata") or {}
		transformation = actual.get("transformation") or {}
		transformed = transformation.get("transformedSignal") or {}
		row = {
			"fixtureId": fixture_id, "variantId": variant_id,
			"scheduleOrdinal": ordinal,
			"scheduledSessionOrdinal": source_ordinals.get(session_date),
			"sessionDate": session_date,
			"physicalSourceRow": coordinates.get(session_date, (None, None, None))[0],
		"eligibleObservationCoordinate": eligible_observation_coordinates.get(session_date),
			"originCutoffUtc": cutoff,
			"windowIdentifier": config["windowIdentifier"],
			"transformationIdentifier": config["experimentIdentifier"],
			"configurationIndex": index,
			"eligibilityStatus": expected.get("eligibilityStatus"),
			"executionStatus": actual.get("status"),
			"exclusionReason": expected.get("exclusionReasonCode"),
			"failureCode": actual.get("failureCode"),
			"fittingStartSession": fit_meta.get("fittingStartSession"),
			"fittingEndSession": fit_meta.get("fittingEndSession"),
		"warmupStartSession": fit_meta.get("warmupStartSession") or (warm.get("mappings", [{}])[0].get("sessionDate") if warm.get("mappings") else None),
		"warmupEndSession": fit_meta.get("warmupEndSession") or (warm.get("mappings", [{}])[-1].get("sessionDate") if warm.get("mappings") else None),
			"expectedFittingCount": fit.get("requestedFittingCount"),
			"realizedFittingCount": len(fit.get("fittingValues", [])),
			"expectedWarmupCount": config.get("requiredRollingWarmup"),
			"realizedWarmupCount": len(warm.get("values", [])),
			"expectedOutputCount": expected.get("expectedOutputLength"),
			"realizedOutputCount": len(transformed.get("values", [])),
			"fittingSupportIdentity": fit.get("fittingSupportIdentity"),
			"warmupSupportIdentity": warm.get("warmupSupportIdentity"),
		"expectedSupportCount": (fit.get("requestedFittingCount") or 0) + (config.get("requiredRollingWarmup") or 0),
		"realizedSupportCount": len(fit.get("fittingMappings", [])) + len(warm.get("mappings", [])),
		}
		rows.append(row)
	return rows


def _metric_row(fixture_id, variant_id, ordinal, session_date, window, transformation,
		configuration_index, operation_index, metric, series_available):
	value = metric.get("value")
	kind = "series" if metric.get("hasSeries") is True else "scalar"
	return {
		"fixtureId": fixture_id, "variantId": variant_id, "scheduleOrdinal": ordinal,
		"sessionDate": session_date, "windowIdentifier": window,
		"transformationIdentifier": transformation, "configurationIndex": configuration_index,
		"operationIndex": operation_index, "metricIdentifier": metric.get("identifier"),
		"metricKind": kind, "hasSeries": metric.get("hasSeries"),
		"valueJson": _value_json(value), "valueBinary64Bits": _number_bits(value),
		"unit": metric.get("numericalUnit"), "status": metric.get("status"),
		"reason": metric.get("reasonCode"),
		"expectedCount": metric.get("expectedSampleCount"),
		"realizedCount": metric.get("sampleCount"),
		"denominatorJson": _value_json(metric.get("denominator")),
		"numeratorJson": _value_json(metric.get("numerator")),
		"effectiveSignalIdentityJson": _value_json(metric.get("effectiveSignalIdentity")),
		"seriesEvidenceAvailable": bool(metric.get("hasSeries") and series_available),
		"metricEvidenceJson": canonical_json(metric),
	}


def _d03_rows(fixture_id, variant_id, ordinal, session_date, preflight, execution):
	rows = []
	for index, (expected, actual) in enumerate(zip(preflight["configurations"], execution["configurations"])):
		if actual.get("configurationIndex") != index:
			raise ExtractionError("D03 configuration pair mismatch")
		operations = [operation for operation in actual.get("operations", []) if isinstance(operation, dict)]
		series_metrics = {operation.get("series", {}).get("metricIdentifier")
			for operation in operations if operation.get("series") is not None}
		seen = set()
		for operation_index, operation in enumerate(actual.get("operations", [])):
			if not isinstance(operation, dict):
				continue
			for metric in operation.get("metrics", []):
				metric_key = (operation_index, metric.get("identifier"))
				if metric_key in seen:
					raise ExtractionError("duplicate descriptive metric in a configuration")
				seen.add(metric_key)
				if metric.get("hasSeries") is True and metric.get("identifier") not in series_metrics:
					raise ExtractionError("series-valued metric has no accepted series operand")
				rows.append(_metric_row(fixture_id, variant_id, ordinal,
					session_date, expected["configuration"]["windowIdentifier"],
					expected["configuration"]["experimentIdentifier"], index,
					operation_index, metric, metric.get("identifier") in series_metrics))
	return rows


def _d04_rows(fixture_id, variant_id, ordinal, execution):
	rows = []
	for comparison in execution["c01Comparisons"]:
		window = comparison["windowIdentifier"]
		for metric in comparison.get("metrics", []):
			population = comparison["populationKey"]
			shared_primary = "P-C01-" + window + "-FOURWAY"
			row = {
				"fixtureId": fixture_id, "variantId": variant_id, "scheduleOrdinal": ordinal,
				"sessionDate": execution["origin"]["sessionDate"], "comparisonFamily": "C01",
				"windowIdentifier": window, "referenceTransformation": "E01",
				"transformationIdentifier": comparison["transformedIdentifier"],
				"metricIdentifier": metric.get("identifier"), "populationKey": population,
				"populationRole": _population_role(population), "sharedPrimaryPopulationKey": shared_primary,
				"valueJson": _value_json(metric.get("value")), "unit": metric.get("unit"),
				"status": metric.get("state"), "reason": metric.get("reasonCode"),
				"expectedCount": metric.get("expectedCount"), "realizedCount": metric.get("realizedCount"),
				"numeratorJson": _value_json(metric.get("numerator")),
				"denominatorJson": _value_json(metric.get("denominator")),
				"directionContingencyJson": _value_json(metric.get("directionContingencyCounts")),
				"supportEvidenceJson": canonical_json(comparison.get("supports", [])),
				"metricEvidenceJson": canonical_json(metric),
			}
			rows.append(row)
	return rows


def _comparison_windows(population_key, prefix):
	parts = population_key.split("-")
	if len(parts) != 5 or parts[1] != prefix:
		raise ExtractionError("comparison population key is malformed: " + population_key)
	return parts[3], parts[2]


def _d05_rows(fixture_id, variant_id, ordinal, execution):
	rows = []
	for comparison in execution["c02Comparisons"]:
		alternate = comparison["alternateWindow"]
		if alternate not in ("W01", "W03", "W04"):
			raise ExtractionError("C02 comparison has an unexpected alternate window")
		reference, population_alternate = _comparison_windows(comparison["populationKey"], "C02")
		if reference != "W02" or population_alternate != alternate:
			raise ExtractionError("C02 comparison is not an accepted full-window comparison against W02")
		for metric in comparison["metrics"]:
			rows.append({
				"fixtureId": fixture_id, "variantId": variant_id, "scheduleOrdinal": ordinal,
				"sessionDate": execution["origin"]["sessionDate"], "referenceWindow": "W02",
				"alternateWindow": alternate, "transformationIdentifier": comparison["transformation"],
				"metricIdentifier": metric["metricIdentifier"], "populationKey": comparison["populationKey"],
				"referenceValueJson": _value_json(metric.get("referenceValue")),
				"referenceStatus": metric.get("referenceState"), "referenceReason": metric.get("referenceReason"),
				"alternateValueJson": _value_json(metric.get("comparisonValue")),
				"alternateStatus": metric.get("comparisonState"), "alternateReason": metric.get("comparisonReason"),
				"signedDifferenceJson": _value_json(metric.get("signedDifference")),
				"differenceStatus": metric.get("differenceState"), "differenceReason": metric.get("differenceReason"),
				"unit": metric.get("unit"),
				"referenceFittingStart": comparison.get("referenceFittingStart"),
				"alternateFittingStart": comparison.get("comparisonFittingStart"),
				"referenceOutputCount": comparison.get("referenceOutputLength"),
				"alternateOutputCount": comparison.get("comparisonOutputLength"),
				"metricEvidenceJson": canonical_json(metric),
			})
	return rows


def _d06_rows(fixture_id, variant_id, ordinal, execution):
	rows = []
	for comparison in execution["c03Comparisons"]:
		alternate = comparison["alternateWindow"]
		for domain in comparison["domains"]:
			metric = domain["metric"]
			points = domain.get("points", [])
			realized = metric.get("realizedCount", 0)
			if len(points) != realized:
				raise ExtractionError("C03 point evidence count differs from its accepted metric count")
			if metric.get("state") == "Available" and len(points) != domain.get("expectedCount"):
				raise ExtractionError("available C03 evidence does not cover its expected support")
			reference, population_alternate = _comparison_windows(comparison["populationKey"], "C03") if not comparison["primary"] else ("W02", "W02")
			if not comparison["primary"] and (reference != "W02" or population_alternate != alternate):
				raise ExtractionError("C03 supplementary comparison is not an accepted pair against W02")
			rows.append({
				"fixtureId": fixture_id, "variantId": variant_id, "scheduleOrdinal": ordinal,
				"sessionDate": execution["origin"]["sessionDate"], "referenceWindow": "W02",
				"alternateWindow": alternate, "transformationIdentifier": comparison["transformation"],
				"domain": domain["domain"],
				"supportRole": "matrix-wide-primary-all-16" if comparison["primary"] else "pair-specific-supplementary",
				"primary": comparison["primary"], "populationKey": comparison["populationKey"],
				"expectedSupportIdentity": domain.get("expectedIdentity"),
				"realizedSupportIdentity": domain.get("realizedIdentity"),
				"expectedSupportCount": domain.get("expectedCount"), "realizedSupportCount": realized,
				"signedDifferenceSummaryJson": canonical_json(metric), "unit": metric.get("unit"),
				"status": metric.get("state"), "reason": metric.get("reasonCode"),
				"pointEvidenceCount": len(points),
			})
	return rows


def _d07_rows(fixture_id, variant_id, ordinal, preflight, execution, coverage):
	expected = {row["populationKey"]: row for row in preflight["populations"]}
	actual = {row["populationKey"]: row for row in execution["populations"]}
	if set(expected) != set(actual) or len(expected) != 57:
		raise ExtractionError("expected and realized population inventories differ")
	if not coverage:
		coverage.update({key: {"expectedEligibleOrigins": 0, "realizedMemberOrigins": 0}
			for key in expected})
	configurations = {index: row for index, row in enumerate(preflight["configurations"])}
	rows = []
	for key in sorted(expected):
		wanted, observed = expected[key], actual[key]
		required = _required_configuration_indexes(key)
		reasons = sorted({configurations[index].get("exclusionReasonCode") for index in required
			if configurations[index].get("eligibilityStatus") != "Eligible" and configurations[index].get("exclusionReasonCode")})
		role = _population_role(key)
		coverage[key]["expectedEligibleOrigins"] += int(wanted.get("eligible") is True)
		coverage[key]["realizedMemberOrigins"] += int(observed.get("realizedMember") is True)
		rows.append({
			"fixtureId": fixture_id, "variantId": variant_id, "scheduleOrdinal": ordinal,
			"sessionDate": execution["origin"]["sessionDate"], "populationKey": key,
			"supportRole": role, "expectedEligible": wanted.get("eligible"),
			"realizedMember": observed.get("realizedMember"), "realizedState": observed.get("state"),
			"exclusionReasonCodes": reasons,
			"expectedPopulationIdentity": wanted.get("populationIdentity"),
			"realizedPopulationIdentity": observed.get("realizedPopulationIdentity"),
			"expectedOrigins": 23,
		})
	return rows


def _validate_aggregate(aggregate, ordinals, population_keys):
	if aggregate.get("populationKey") not in population_keys:
		raise ExtractionError("aggregate references an unknown population")
	values = aggregate.get("originValues")
	if not isinstance(values, list) or [item.get("candidateOrdinal") for item in values] != list(ordinals):
		raise ExtractionError("aggregate origin associations are missing, duplicated, or reordered")
	if aggregate.get("expectedOrigins") != len(ordinals):
		raise ExtractionError("aggregate expected-origin count differs from the frozen schedule")


def _d08_rows(fixture_id, variant_id, aggregates, ordinals, population_keys, writers):
	seen = set()
	accepted_inventory = cf1.accepted_aggregate_inventory()
	accepted_keys = [row["aggregateKey"] for row in accepted_inventory]
	if len(aggregates) != len(accepted_keys) or len(set(accepted_keys)) != len(accepted_keys):
		raise ExtractionError("accepted aggregate inventory is not unique or has the wrong count")
	if [row.get("aggregateKey") for row in aggregates] != accepted_keys:
		raise ExtractionError("aggregate records differ from the accepted ordered key inventory")
	aggregate_writer, association_writer = writers
	for aggregate, expected in zip(aggregates, accepted_inventory):
		key = aggregate.get("aggregateKey")
		if key in seen:
			raise ExtractionError("duplicate aggregate record")
		seen.add(key)
		identity_fields = ("aggregateKey", "populationKey", "metricIdentifier", "valueRole")
		if any(aggregate.get(field) != expected.get(field) for field in identity_fields):
			raise ExtractionError("aggregate configuration, comparison, metric, or population association differs from accepted inventory")
		if any(field in aggregate and aggregate[field] != value for field, value in expected.items()):
			raise ExtractionError("aggregate record contains a conflicting accepted inventory association")
		_validate_aggregate(aggregate, ordinals, population_keys)
		row = {name: aggregate.get(name) for name in DATASET_COLUMNS["D08"]}
		row.update({"fixtureId": fixture_id, "variantId": variant_id,
			"meanJson": _value_json(aggregate.get("mean")),
			"minimumJson": _value_json(aggregate.get("minimum")),
			"maximumJson": _value_json(aggregate.get("maximum")),
			"coverageJson": _value_json(aggregate.get("coverage")),
			"aggregateEvidenceJson": canonical_json({k: v for k, v in aggregate.items() if k != "originValues"})})
		_write_row(aggregate_writer, DATASET_COLUMNS["D08"], row)
		for item in aggregate["originValues"]:
			value = item.get("value")
			_write_row(association_writer, DATASET_COLUMNS["D08A"], {
				"fixtureId": fixture_id, "variantId": variant_id, "aggregateKey": key,
				"populationKey": aggregate["populationKey"], "candidateOrdinal": item["candidateOrdinal"],
				"state": item.get("state"), "reason": item.get("reasonCode"),
				"valueJson": _value_json(value), "valueBinary64Bits": _number_bits(value),
			})
	return len(seen), sum(len(row["originValues"]) for row in aggregates)


def _family_annotations(fixture_id, variant_id, common):
	sessions = common["source"]["scheduledSessions"]
	observations = {item["sessionDate"]: item for item in common["source"]["observations"]}
	def date_at(ordinal):
		if type(ordinal) is not int or ordinal < 0 or ordinal >= len(sessions):
			raise ExtractionError("frozen event ordinal is outside the accepted session calendar")
		return sessions[ordinal]["sessionDate"]
	rows = [{
		"fixtureId": fixture_id, "variantId": variant_id, "signalFamily": fixture_id,
		"signalFamilyDescription": FAMILY_DEFINITIONS[fixture_id],
		"familyDefinitionVersion": "aetherion.a2.long-history-fixture-generator.v1",
		"eventType": "signal-family", "scheduledEventOrdinal": None, "eventDate": None,
		"eventMagnitude": None, "eventMagnitudeUnit": None, "persistentBoundary": False,
		"availableAtUtc": None, "annotationSource": "frozen fixture formula",
	}]
	for ordinal, event_type, magnitude, unit in FROZEN_EVENTS.get(fixture_id, ()):
		rows.append({
			"fixtureId": fixture_id, "variantId": variant_id, "signalFamily": fixture_id,
			"signalFamilyDescription": FAMILY_DEFINITIONS[fixture_id],
			"familyDefinitionVersion": "aetherion.a2.long-history-fixture-generator.v1",
			"eventType": event_type, "scheduledEventOrdinal": ordinal, "eventDate": date_at(ordinal),
			"eventMagnitude": magnitude, "eventMagnitudeUnit": unit,
			"persistentBoundary": event_type == "persistent-level-shift",
			"availableAtUtc": observations.get(date_at(ordinal), {}).get("availableAtUtc"),
			"annotationSource": "frozen fixture formula",
		})
	if variant_id == "compressed-d180":
		rows.append({
			"fixtureId": fixture_id, "variantId": variant_id, "signalFamily": fixture_id,
			"signalFamilyDescription": FAMILY_DEFINITIONS[fixture_id],
			"familyDefinitionVersion": "aetherion.a2.long-history-fixture-generator.v1",
			"eventType": "missing-scheduled-observation", "scheduledEventOrdinal": 180,
			"eventDate": date_at(180), "eventMagnitude": None, "eventMagnitudeUnit": None,
			"persistentBoundary": False, "availableAtUtc": None,
			"annotationSource": "frozen compressed-d180 variant definition",
		})
	if variant_id == "delayed-d249":
		date = date_at(249)
		observation = observations.get(date)
		if observation is None:
			raise ExtractionError("frozen delayed-D249 observation is absent from accepted source evidence")
		rows.append({
			"fixtureId": fixture_id, "variantId": variant_id, "signalFamily": fixture_id,
			"signalFamilyDescription": FAMILY_DEFINITIONS[fixture_id],
			"familyDefinitionVersion": "aetherion.a2.long-history-fixture-generator.v1",
			"eventType": "delayed-availability", "scheduledEventOrdinal": 249,
			"eventDate": date, "eventMagnitude": None, "eventMagnitudeUnit": None,
			"persistentBoundary": False, "availableAtUtc": observation["availableAtUtc"],
			"annotationSource": "frozen delayed-d249 source definition",
		})
	return rows


def _origin_inventory_summary(experiment, ledger_entry):
	completion = ledger_entry["completion"]
	observed = completion["observedOutcome"]
	return {
		"fixtureId": experiment["fixtureId"], "variantId": experiment["variantId"],
		"sourceChecksumSha256": experiment["sourceCsvSha256"],
		"datasetFingerprint": experiment["datasetFingerprint"],
		"specificationIdentity": experiment["specificationIdentity"],
		"preflightIdentity": experiment["preflightIdentity"],
		"numericalResultIdentity": completion["numericalResultIdentity"],
		"resultContentIdentity": completion["resultContentIdentity"],
		"aggregateEvidenceIdentity": completion["aggregateEvidenceIdentity"],
		"manifestIdentity": completion["manifestIdentity"],
		"independentReportPath": completion["verificationReport"]["path"],
		"independentReportSha256": completion["verificationReport"]["sha256"],
		"scheduledOrigins": experiment["candidateCount"],
		"configurationSlots": experiment["configurationSlots"],
		"eligibleConfigurations": experiment["eligibleConfigurationCount"],
		"attemptedConfigurations": observed["attemptedConfigurationCount"],
		"successfulConfigurations": observed["successfulConfigurationCount"],
		"ineligibleConfigurations": experiment["configurationSlots"] - experiment["eligibleConfigurationCount"],
		"failedConfigurations": observed["failedConfigurationCount"],
		"aggregateRecords": experiment["aggregateCount"],
		"aggregateOriginAssociations": experiment["aggregateOriginAssociationCount"],
	}


def validate_inputs(source_directory, preflight_directory, artifact_root, ledger_path):
	ledger_path = Path(ledger_path)
	observed_ledger_sha = file_sha256(ledger_path)
	if observed_ledger_sha != LEDGER_SHA256:
		raise ExtractionError("study ledger SHA-256 differs from the accepted CP2 ledger")
	inventory = study.build_inventory(Path(source_directory), Path(preflight_directory))
	if len(inventory["experiments"]) != EXPECTED_TOTALS["experiments"]:
		raise ExtractionError("accepted frozen input inventory does not contain 45 experiments")
	ledger = study.StudyLedger(ledger_path, inventory)
	if ledger.data.get("studyIdentity") != ledger.inventory_digest:
		raise ExtractionError("study ledger identity differs from the accepted frozen inventory")
	if any(item["state"] != "independently-verified" for item in ledger.data["experiments"]):
		raise ExtractionError("study ledger contains an incomplete or non-verified experiment")
	if len(ledger.data["experiments"]) != 45:
		raise ExtractionError("study ledger experiment inventory is incomplete")
	actual_bundle_dirs = {item.name for item in (Path(artifact_root) / "bundles").iterdir() if item.is_dir()}
	expected_bundle_dirs = {item["completion"]["manifestIdentity"].split(":", 1)[1]
		for item in ledger.data["experiments"]}
	if actual_bundle_dirs != expected_bundle_dirs:
		raise ExtractionError("external artifact bundle directory inventory differs from the accepted ledger")
	verified_count = ledger.verify_completed(artifact_root, full_transport=False)
	if verified_count != 45:
		raise ExtractionError("accepted artifact and independent report bindings did not verify for all 45 entries")
	ledger_by_key = {(item["fixtureId"], item["variantId"]): item for item in ledger.data["experiments"]}
	inventory_by_key = {(item["fixtureId"], item["variantId"]): item for item in inventory["experiments"]}
	for item in ledger.data["experiments"]:
		completion = item["completion"]
		key = (item["fixtureId"], item["variantId"])
		if key in study.CP1_COMPLETED and completion["manifestIdentity"] != study.CP1_COMPLETED[key]["manifest"]:
			raise ExtractionError("preserved CP1 pilot manifest identity differs from its accepted binding")
		if key in study.CP1_COMPLETED:
			binding = study.CP1_COMPLETED[key]
			bundle = Path(artifact_root) / "bundles" / binding["manifest"].split(":", 1)[1]
			manifest = segmented._read_manifest(bundle / segmented.MANIFEST_FILE)
			common = segmented._read_segment(bundle / manifest["segments"][0]["name"],
				manifest["segments"][0], ReadDiagnostics())
			artifact_state = artifacts.verify_artifact_bindings(artifact_root, completion["manifestIdentity"])
			for report_path in (binding["report"], binding["revalidation"]):
				report_reference = artifacts._validate_independent_report(report_path, manifest, common)
				report_data = json.loads(artifacts._resolve_report_path(report_path)[1].read_text(encoding="utf-8"))
				expected_entry = inventory_by_key[key]
				if any(report_data.get(field) != value for field, value in {
					"sourceCsvSha256": expected_entry["sourceCsvSha256"],
					"specificationIdentity": expected_entry["specificationIdentity"],
					"preflightIdentity": expected_entry["preflightIdentity"],
				}.items()):
					raise ExtractionError("historical CP1 report differs from the frozen source/preflight identity")
				if report_path == binding["report"] and completion["verificationReport"] != report_reference:
					raise ExtractionError("original CP1 report differs from the accepted completion report binding")
				if report_path == binding["revalidation"] and report_reference not in artifact_state.get("revalidationReports", []):
					raise ExtractionError("CP1 revalidation report differs from the accepted append-only report inventory")
			del common
	return inventory, ledger, observed_ledger_sha


def _manifest_inventory(inventory, ledger, artifact_root, selected_keys):
	entries = []
	by_key = {(item["fixtureId"], item["variantId"]): item for item in ledger.data["experiments"]}
	for entry in inventory["experiments"]:
		key = (entry["fixtureId"], entry["variantId"])
		if key not in selected_keys:
			continue
		ledger_entry = by_key[key]
		completion = ledger_entry["completion"]
		bundle = Path(artifact_root) / "bundles" / completion["manifestIdentity"].split(":", 1)[1]
		manifest = segmented._read_manifest(bundle / segmented.MANIFEST_FILE)
		segmented._validate_manifest_shape(manifest)
		segmented._expected_segment_files(bundle, manifest["segments"])
		if (manifest["manifestIdentity"] != completion["manifestIdentity"]
				or manifest["fixture"]["id"] != entry["fixtureId"]
				or manifest["source"]["sourceChecksumSha256"] != entry["sourceCsvSha256"]
				or manifest["source"]["sourceFingerprint"] != entry["datasetFingerprint"]
				or manifest["specificationIdentity"] != entry["specificationIdentity"]
				or manifest["identities"]["preflight"] != entry["preflightIdentity"]
				or manifest["identities"]["executionPolicy"] != completion["executionPolicyIdentity"]
				or manifest["identities"]["numericalResult"] != completion["numericalResultIdentity"]
				or manifest["identities"]["resultContent"] != completion["resultContentIdentity"]
				or manifest["identities"]["aggregate"] != completion["aggregateEvidenceIdentity"]):
			raise ExtractionError("bundle manifest identity differs from frozen inventory or ledger")
		entry_inventory = {
			"fixtureId": entry["fixtureId"], "variantId": entry["variantId"],
			"manifestIdentity": manifest["manifestIdentity"],
			"manifestSha256": file_sha256(bundle / segmented.MANIFEST_FILE),
			"bundleContentSha256": completion["bundleContentSha256"],
			"verificationReport": completion["verificationReport"],
			"segments": [{key: descriptor[key] for key in ("name", "compressedBytes", "expandedBytes", "sha256")}
				for descriptor in manifest["segments"]],
		}
		if key in study.CP1_COMPLETED:
			entry_inventory["historicalPilotReports"] = [
				{"path": relative_path, "sha256": file_sha256(artifacts._resolve_report_path(relative_path)[1])}
				for relative_path in (study.CP1_COMPLETED[key]["report"], study.CP1_COMPLETED[key]["revalidation"])]
		entries.append(entry_inventory)
	return entries


def _check_global_counts(inventory, ledger, selected_keys, observed):
	selected = [item for item in inventory["experiments"] if (item["fixtureId"], item["variantId"]) in selected_keys]
	counts = {
		"experiments": len(selected),
		"scheduledOrigins": sum(item["candidateCount"] for item in selected),
		"configurationSlots": sum(item["configurationSlots"] for item in selected),
		"eligibleConfigurations": sum(item["eligibleConfigurationCount"] for item in selected),
		"attemptedConfigurations": sum(ledger_entry["completion"]["observedOutcome"]["attemptedConfigurationCount"]
			for ledger_entry in ledger.data["experiments"] if (ledger_entry["fixtureId"], ledger_entry["variantId"]) in selected_keys),
		"successfulConfigurations": sum(ledger_entry["completion"]["observedOutcome"]["successfulConfigurationCount"]
			for ledger_entry in ledger.data["experiments"] if (ledger_entry["fixtureId"], ledger_entry["variantId"]) in selected_keys),
		"ineligibleConfigurations": sum(item["configurationSlots"] - item["eligibleConfigurationCount"] for item in selected),
		"failedConfigurations": sum(ledger_entry["completion"]["observedOutcome"]["failedConfigurationCount"]
			for ledger_entry in ledger.data["experiments"] if (ledger_entry["fixtureId"], ledger_entry["variantId"]) in selected_keys),
		"aggregateRecords": sum(item["aggregateCount"] for item in selected),
		"aggregateOriginAssociations": sum(item["aggregateOriginAssociationCount"] for item in selected),
	}
	for key, value in counts.items():
		if observed.get(key) != value:
			raise ExtractionError(f"reconciled {key} count {observed.get(key)} differs from accepted ledger {value}")
	if len(selected) == 45 and counts != EXPECTED_TOTALS:
		raise ExtractionError("complete extraction totals differ from the accepted CP2 study inventory")
	return counts


def _expected_dataset_row_counts(inventory, ledger, selected_keys):
	selected = [item for item in inventory["experiments"] if (item["fixtureId"], item["variantId"]) in selected_keys]
	ledger_by_key = {(item["fixtureId"], item["variantId"]): item for item in ledger.data["experiments"]}
	origins = sum(item["candidateCount"] for item in selected)
	successes = sum(ledger_by_key[(item["fixtureId"], item["variantId"])]["completion"]["observedOutcome"]["successfulConfigurationCount"]
		for item in selected)
	return {
		"D01": len(selected), "D02": origins * 16, "D03": successes * 16,
		"D04": origins * 48, "D05": origins * 168, "D06": origins * 96,
		"D07": origins * 57, "D07C": len(selected) * 57,
		"D08": sum(item["aggregateCount"] for item in selected),
		"D08A": sum(item["aggregateOriginAssociationCount"] for item in selected),
		"D10": sum(1 + len(FROZEN_EVENTS.get(item["fixtureId"], ()))
			+ int(item["variantId"] == "compressed-d180")
			+ int(item["variantId"] == "delayed-d249") for item in selected),
	}


def _counted_writer(stage, dataset, resources):
	stream, writer = _writer(stage, dataset)
	resources["rowCounts"][DATASET_FILES[dataset]] = 0
	class Counted:
		def writerow(self, row):
			writer.writerow(row)
			resources["rowCounts"][DATASET_FILES[dataset]] += 1
		def close(self):
			stream.close()
	return Counted()


def _visit_candidate_segments(bundle, manifest, diagnostics, visitor, selected_ordinals=None):
	for ordinal, candidate_meta in enumerate(manifest["candidates"]):
		if candidate_meta.get("scheduleOrdinal") != ordinal:
			raise ExtractionError("manifest origin ordinals are missing, duplicated, reordered, or unexpected")
		if selected_ordinals is not None and ordinal not in selected_ordinals:
			continue
		descriptor = manifest["segments"][ordinal + 1]
		segment = segmented._read_segment(bundle / descriptor["name"], descriptor, diagnostics)
		try:
			visitor(ordinal, candidate_meta, segment)
		finally:
			del segment


def _process_experiment(entry, ledger_entry, bundle, stage, writers, coverage_by_experiment,
		resources, selected_origin_ordinals=None):
	completion = ledger_entry["completion"]
	manifest = segmented._read_manifest(bundle / segmented.MANIFEST_FILE)
	segmented._validate_manifest_shape(manifest)
	segmented._expected_segment_files(bundle, manifest["segments"])
	diagnostics = resources["reader"]
	common = segmented._read_segment(bundle / manifest["segments"][0]["name"], manifest["segments"][0], diagnostics)
	_validate_common_binding(common, entry, completion)
	coordinates, source_ordinals = _source_coordinates(common)
	fixture_id, variant_id = entry["fixtureId"], entry["variantId"]
	outcomes = {"eligible": 0, "attempted": 0, "successful": 0, "failed": 0}
	for row in _family_annotations(fixture_id, variant_id, common):
		_write_row(writers["D10"], DATASET_COLUMNS["D10"], row)
	pop_coverage = coverage_by_experiment
	def process_candidate(ordinal, candidate_meta, segment):
		preflight, execution = _check_candidate(manifest, ordinal, segment)
		for expected, actual in zip(preflight["configurations"], execution["configurations"]):
			outcomes["eligible"] += int(expected.get("eligibilityStatus") == "Eligible")
			outcomes["attempted"] += int(actual.get("status") in ("Succeeded", "Failed"))
			outcomes["successful"] += int(actual.get("status") == "Succeeded")
			outcomes["failed"] += int(actual.get("status") == "Failed")
		resources["candidateTreesRetained"] = 1
		resources["maximumCandidateTreesRetained"] = max(resources["maximumCandidateTreesRetained"], 1)
		resources["peakObservedWorkingSetBytes"] = max(filter(None,
			(resources["peakObservedWorkingSetBytes"], _memory_bytes())), default=None)
		session_date = execution["origin"]["sessionDate"]
		for row in _d02_rows(fixture_id, variant_id, ordinal, session_date,
				execution["informationCutoffUtc"], preflight, execution, coordinates, source_ordinals):
			_write_row(writers["D02"], DATASET_COLUMNS["D02"], row)
		for row in _d03_rows(fixture_id, variant_id, ordinal, session_date, preflight, execution):
			_write_row(writers["D03"], DATASET_COLUMNS["D03"], row)
		for row in _d04_rows(fixture_id, variant_id, ordinal, execution):
			_write_row(writers["D04"], DATASET_COLUMNS["D04"], row)
		for row in _d05_rows(fixture_id, variant_id, ordinal, execution):
			_write_row(writers["D05"], DATASET_COLUMNS["D05"], row)
		for row in _d06_rows(fixture_id, variant_id, ordinal, execution):
			_write_row(writers["D06"], DATASET_COLUMNS["D06"], row)
		for row in _d07_rows(fixture_id, variant_id, ordinal, preflight, execution, pop_coverage):
			_write_row(writers["D07"], DATASET_COLUMNS["D07"], row)
		resources["candidateTreesRetained"] = 0
		resources["candidateOriginsProcessed"] += 1
		del preflight, execution
	_visit_candidate_segments(bundle, manifest, diagnostics, process_candidate, selected_origin_ordinals)
	if selected_origin_ordinals is None and len(manifest["candidates"]) != entry["candidateCount"]:
		raise ExtractionError("manifest origin count differs from accepted inventory")
	accepted_outcomes = completion["observedOutcome"]
	if (outcomes["eligible"] != entry["eligibleConfigurationCount"]
			or outcomes["attempted"] != accepted_outcomes["attemptedConfigurationCount"]
			or outcomes["successful"] != accepted_outcomes["successfulConfigurationCount"]
			or outcomes["failed"] != accepted_outcomes["failedConfigurationCount"]
			or outcomes["failed"] != 0):
		raise ExtractionError("extracted configuration outcomes differ from the accepted ledger")
	resources["maximumCandidateTreesRetained"] = max(resources["maximumCandidateTreesRetained"], resources["candidateTreesRetained"])
	aggregate_descriptor = manifest["segments"][-1]
	aggregate_segment = segmented._read_segment(bundle / aggregate_descriptor["name"], aggregate_descriptor, diagnostics)
	if not isinstance(aggregate_segment, dict) or set(aggregate_segment) != {"aggregates"}:
		raise ExtractionError("aggregate segment has missing or unexpected fields")
	aggregates = aggregate_segment["aggregates"]
	if len(aggregates) != entry["aggregateCount"]:
		raise ExtractionError("aggregate record count differs from the accepted inventory")
	population_keys = {row["populationKey"] for row in cf1.accepted_aggregate_inventory()}
	aggregate_count, association_count = _d08_rows(fixture_id, variant_id, aggregates,
		range(entry["candidateCount"]), population_keys, (writers["D08"], writers["D08A"]))
	if aggregate_count != entry["aggregateCount"] or association_count != entry["aggregateOriginAssociationCount"]:
		raise ExtractionError("aggregate records or origin associations differ from accepted experiment inventory")
	resources["aggregateRecordsProcessed"] += aggregate_count
	resources["aggregateOriginAssociationsProcessed"] += association_count
	resources["maximumCandidateTreesRetained"] = max(resources["maximumCandidateTreesRetained"], 0)
	del aggregate_segment, aggregates, common


def _memory_bytes():
	if os.name == "nt":
		class Counters(ctypes.Structure):
			_fields_ = [("cb", ctypes.c_ulong), ("PageFaultCount", ctypes.c_ulong),
				("PeakWorkingSetSize", ctypes.c_size_t), ("WorkingSetSize", ctypes.c_size_t),
				("QuotaPeakPagedPoolUsage", ctypes.c_size_t), ("QuotaPagedPoolUsage", ctypes.c_size_t),
				("QuotaPeakNonPagedPoolUsage", ctypes.c_size_t), ("QuotaNonPagedPoolUsage", ctypes.c_size_t),
				("PagefileUsage", ctypes.c_size_t), ("PeakPagefileUsage", ctypes.c_size_t),
				("PrivateUsage", ctypes.c_size_t)]
		try:
			counters = Counters()
			counters.cb = ctypes.sizeof(counters)
			kernel = ctypes.windll.kernel32
			psapi = ctypes.windll.psapi
			kernel.GetCurrentProcess.restype = ctypes.c_void_p
			psapi.GetProcessMemoryInfo.argtypes = [ctypes.c_void_p, ctypes.POINTER(Counters), ctypes.c_ulong]
			psapi.GetProcessMemoryInfo.restype = ctypes.c_int
			if psapi.GetProcessMemoryInfo(kernel.GetCurrentProcess(), ctypes.byref(counters), counters.cb):
				return int(counters.WorkingSetSize)
		except (AttributeError, OSError):
			return None
		return None
	try:
		import resource
		value = resource.getrusage(resource.RUSAGE_SELF).ru_maxrss
		return int(value if sys.platform == "darwin" else value * 1024)
	except (ImportError, OSError, ValueError):
		return None


def _stage_bytes(stage):
	return sum(path.stat().st_size for path in stage.rglob("*") if path.is_file())


def _publish_transaction(output_directory, build, forbidden_roots, cleanup=None):
	output = Path(output_directory).expanduser().resolve()
	for forbidden in forbidden_roots:
		try:
			output.relative_to(Path(forbidden).expanduser().resolve())
		except ValueError:
			continue
		raise ExtractionError("derived output must remain outside the repository and authoritative evidence root")
	if output.exists():
		raise ExtractionError("output directory already exists; refusing to replace prior derived evidence")
	output.parent.mkdir(parents=True, exist_ok=True)
	stage = Path(tempfile.mkdtemp(prefix="." + output.name + ".staging-", dir=output.parent))
	try:
		result = build(stage)
		_rename_staged_output(stage, output)
		return result
	except BaseException as extraction_error:
		cleanup_error = None
		if cleanup is not None:
			try:
				cleanup()
			except BaseException as error:
				cleanup_error = error
		if stage.exists():
			try:
				shutil.rmtree(stage)
			except OSError as error:
				cleanup_error = cleanup_error or error
		if cleanup_error is not None:
			raise extraction_error from cleanup_error
		raise


def _write_json(path, value):
	Path(path).write_text(canonical_json(value) + "\n", encoding="utf-8", newline="\n")


def _rename_staged_output(stage, output):
	delays = (0.05, 0.2, 0.5, 1.0, 2.0)
	for attempt, delay in enumerate(delays):
		if output.exists():
			raise ExtractionError("output directory appeared during extraction; no publication performed")
		try:
			stage.rename(output)
			return
		except OSError as error:
			if os.name != "nt" or getattr(error, "winerror", None) not in (32, 33) or attempt == len(delays) - 1:
				raise
			time.sleep(delay)


def _schema_path():
	return Path(__file__).parent.parent / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1" / "derived_extraction_schema.v1.json"


def _validate_schema():
	path = _schema_path()
	try:
		document = json.loads(path.read_text(encoding="utf-8"))
	except (OSError, UnicodeError, json.JSONDecodeError) as error:
		raise ExtractionError("versioned extraction schema is missing or invalid") from error
	if (document.get("schema"), document.get("schemaVersion")) != (SCHEMA, SCHEMA_VERSION):
		raise ExtractionError("extraction schema identifier or version differs from the implementation")
	datasets = {item.get("id"): item for item in document.get("datasets", [])}
	if set(datasets) != set(DATASET_COLUMNS) | {"D09"}:
		raise ExtractionError("versioned schema dataset inventory differs from the implementation")
	for dataset, columns in DATASET_COLUMNS.items():
		if datasets[dataset].get("columns") != list(columns) or datasets[dataset].get("file") != DATASET_FILES[dataset]:
			raise ExtractionError(f"versioned schema columns differ for {dataset}")
	if document.get("format", {}).get("csvNull") != NULL:
		raise ExtractionError("versioned schema null representation differs from the implementation")
	return file_sha256(path)


def _implementation_digest():
	return file_sha256(Path(__file__))


def _selected_experiments(inventory, ledger, filters):
	all_keys = [(item["fixtureId"], item["variantId"]) for item in inventory["experiments"]]
	if filters:
		requested = set()
		for filter_value in filters:
			parts = filter_value.split(":", 1)
			if len(parts) != 2 or tuple(parts) not in all_keys or tuple(parts) in requested:
				raise ExtractionError("invalid or duplicate experiment selector: " + filter_value)
			requested.add(tuple(parts))
		return [key for key in all_keys if key in requested]
	return all_keys


def extract_study(source_directory, preflight_directory, artifact_root, ledger_path, output_directory,
		experiment_filters=None):
	schema_digest = _validate_schema()
	started = time.perf_counter()
	inventory, ledger, ledger_sha = validate_inputs(source_directory, preflight_directory, artifact_root, ledger_path)
	input_validation_seconds = time.perf_counter() - started
	extraction_started = time.perf_counter()
	selected = _selected_experiments(inventory, ledger, experiment_filters or [])
	selected_set = set(selected)
	input_manifests = _manifest_inventory(inventory, ledger, artifact_root, selected_set)
	input_manifest_by_key = {(item["fixtureId"], item["variantId"]): item for item in input_manifests}
	ledger_by_key = {(item["fixtureId"], item["variantId"]): item for item in ledger.data["experiments"]}
	selected_inventory = {(item["fixtureId"], item["variantId"]): item for item in inventory["experiments"]}
	staged_writers = []

	def build(stage):
		resources = {"reader": ReadDiagnostics(), "rowCounts": {}, "candidateTreesRetained": 0,
			"maximumCandidateTreesRetained": 0, "candidateOriginsProcessed": 0,
			"aggregateRecordsProcessed": 0, "aggregateOriginAssociationsProcessed": 0,
			"peakObservedWorkingSetBytes": _memory_bytes()}
		writers = {dataset: _counted_writer(stage, dataset, resources) for dataset in DATASET_COLUMNS}
		staged_writers.extend(writers.values())
		observed = {"experiments": 0, "scheduledOrigins": 0, "configurationSlots": 0,
			"eligibleConfigurations": 0, "attemptedConfigurations": 0, "successfulConfigurations": 0,
			"ineligibleConfigurations": 0, "failedConfigurations": 0, "aggregateRecords": 0,
			"aggregateOriginAssociations": 0}
		inventory_rows = 0
		population_coverage = {}
		for key in selected:
			entry = selected_inventory[key]
			ledger_entry = ledger_by_key[key]
			completion = ledger_entry["completion"]
			bundle = Path(artifact_root) / "bundles" / completion["manifestIdentity"].split(":", 1)[1]
			manifest_path = bundle / segmented.MANIFEST_FILE
			manifest = segmented._read_manifest(manifest_path)
			resources["peakObservedWorkingSetBytes"] = max(filter(None, (resources["peakObservedWorkingSetBytes"], _memory_bytes())), default=None)
			for field in ("experiments", "scheduledOrigins", "configurationSlots", "eligibleConfigurations",
					"attemptedConfigurations", "successfulConfigurations", "ineligibleConfigurations",
					"failedConfigurations", "aggregateRecords", "aggregateOriginAssociations"):
				if field == "experiments":
					observed[field] += 1
				elif field == "scheduledOrigins":
					observed[field] += entry["candidateCount"]
				elif field == "configurationSlots":
					observed[field] += entry["configurationSlots"]
				elif field == "eligibleConfigurations":
					observed[field] += entry["eligibleConfigurationCount"]
				elif field == "ineligibleConfigurations":
					observed[field] += entry["configurationSlots"] - entry["eligibleConfigurationCount"]
				elif field == "aggregateRecords":
					observed[field] += entry["aggregateCount"]
				elif field == "aggregateOriginAssociations":
					observed[field] += entry["aggregateOriginAssociationCount"]
				else:
					observed[field] += completion["observedOutcome"][{
						"attemptedConfigurations": "attemptedConfigurationCount",
						"successfulConfigurations": "successfulConfigurationCount",
						"failedConfigurations": "failedConfigurationCount",
					}[field]]
			row = _origin_inventory_summary(entry, ledger_entry)
			row["manifestSha256"] = input_manifest_by_key[key]["manifestSha256"]
			_write_row(writers["D01"], DATASET_COLUMNS["D01"], row)
			inventory_rows += 1
			population_coverage[key] = {}
			_process_experiment(entry, ledger_entry, bundle, stage, writers, population_coverage[key],
				resources)
			for population_key, counts in sorted(population_coverage[key].items()):
				role = _population_role(population_key)
				eligible = counts["expectedEligibleOrigins"]
				realized = counts["realizedMemberOrigins"]
				_write_row(writers["D07C"], DATASET_COLUMNS["D07C"], {
					"fixtureId": key[0], "variantId": key[1], "populationKey": population_key,
					"supportRole": role, "expectedOrigins": 23,
					"expectedEligibleOrigins": eligible, "realizedMemberOrigins": realized,
					"excludedOrigins": 23 - eligible,
				})
		for writer in writers.values():
			writer.close()
		if inventory_rows != len(selected):
			raise ExtractionError("D01 experiment inventory row count differs from selected input inventory")
		_check_global_counts(inventory, ledger, selected_set, observed)
		expected_rows = _expected_dataset_row_counts(inventory, ledger, selected_set)
		for dataset, expected_count in expected_rows.items():
			observed_count = resources["rowCounts"][DATASET_FILES[dataset]]
			if observed_count != expected_count:
				raise ExtractionError(f"{dataset} has {observed_count} rows; accepted structural inventory requires {expected_count}")
		resources["elapsedSeconds"] = round(time.perf_counter() - extraction_started, 6)
		resources["inputValidationElapsedSeconds"] = round(input_validation_seconds, 6)
		resources["maximumCandidateTreesRetained"] = max(resources["maximumCandidateTreesRetained"], 1)
		resources["segmentLoads"] = resources["reader"].segment_loads
		resources["compressedSegmentBytesRead"] = resources["reader"].compressed_bytes
		resources["expandedSegmentBytesRead"] = resources["reader"].expanded_bytes
		resources["decompressionSeconds"] = round(resources["reader"].decompression_seconds, 6)
		resources["jsonParseSeconds"] = round(resources["reader"].json_seconds, 6)
		resources["peakObservedWorkingSetBytes"] = max(filter(None, (resources["peakObservedWorkingSetBytes"], _memory_bytes())), default=None)
		resources["derivedDatasetSizes"] = {name: (stage / name).stat().st_size for name in DATASET_FILES.values()}
		resources["temporaryStorageBytes"] = sum(resources["derivedDatasetSizes"].values())
		resources["totalOutputRows"] = sum(resources["rowCounts"].values())
		resource_reader = resources.pop("reader")
		row_counts = resources["rowCounts"]
		resources.pop("rowCounts")
		implementation_digest = _implementation_digest()
		identity_basis = {
			"schema": SCHEMA, "schemaVersion": SCHEMA_VERSION,
			"implementationSha256": implementation_digest,
			"schemaSha256": schema_digest,
			"acceptedLedgerSha256": ledger_sha,
			"acceptedStudyIdentity": ledger.data["studyIdentity"],
			"inputManifestInventory": input_manifests,
			"extractionParameters": {"experimentOrder": [list(item) for item in selected],
				"candidateTraversal": "one ordered origin segment at a time", "nullRepresentation": NULL,
				"numericFormatting": "binary64 round-trip; source decimal strings retained"},
			"outputFiles": [{"path": DATASET_FILES[dataset], "sha256": file_sha256(stage / DATASET_FILES[dataset]),
				"bytes": (stage / DATASET_FILES[dataset]).stat().st_size,
				"rowCount": row_counts[DATASET_FILES[dataset]]} for dataset in DATASET_COLUMNS],
		}
		extraction_identity = SCHEMA + ":" + sha256_bytes(canonical_json(identity_basis).encode("utf-8"))
		manifest_document = {**identity_basis, "extractionIdentity": extraction_identity,
			"selectiveAccess": {"command": "query", "detailEvidence": "accepted segmented bundle",
				"candidateTreesRetained": 1}}
		_write_json(stage / "extraction_manifest.v1.json", manifest_document)
		report = {"schema": "aetherion.a2.long-history-scientific-extraction-report.v1",
			"schemaVersion": 1, "extractionIdentity": extraction_identity,
			"selectedExperiments": [list(item) for item in selected],
			"reconciledCounts": observed, "datasetRowCounts": row_counts,
			"resourceObservations": resources,
			"backupStatus": "No independently verified backup evidence was available; the authoritative local artifact root is not represented as a backup.",
			"segmentLoadCountsByName": dict(sorted(resource_reader.names.items())),
			"fullStudyExpectedCounts": EXPECTED_TOTALS if len(selected) == 45 else None}
		_write_json(stage / "extraction_report.v1.json", report)
		return {"extractionIdentity": extraction_identity, "manifest": manifest_document,
			"report": report}

	def cleanup_writers():
		for writer in staged_writers:
			writer.close()

	return _publish_transaction(output_directory, build,
		(artifacts.REPOSITORY_ROOT, artifact_root), cleanup_writers)


def _load_query_input(artifact_root, ledger_path, fixture_id, variant_id):
	if file_sha256(ledger_path) != LEDGER_SHA256:
		raise ExtractionError("study ledger SHA-256 differs from the accepted CP2 ledger")
	ledger_data = json.loads(Path(ledger_path).read_text(encoding="utf-8"))
	if ledger_data.get("schema") != study.SCHEMA or len(ledger_data.get("experiments", [])) != 45:
		raise ExtractionError("study ledger schema or experiment inventory is invalid")
	matches = [entry for entry in ledger_data["experiments"]
		if (entry["fixtureId"], entry["variantId"]) == (fixture_id, variant_id)]
	if len(matches) != 1 or matches[0].get("state") != "independently-verified":
		raise ExtractionError("requested experiment is missing, duplicated, or not independently verified")
	entry = matches[0]
	completion = entry["completion"]
	state = artifacts.verify_artifact_bindings(artifact_root, completion["manifestIdentity"])
	if state.get("verificationState") != "independently-verified":
		raise ExtractionError("requested experiment artifact/report binding is not independently verified")
	bundle = Path(artifact_root) / state["bundleRelativePath"]
	manifest = segmented._read_manifest(bundle / segmented.MANIFEST_FILE)
	segmented._validate_manifest_shape(manifest)
	segmented._expected_segment_files(bundle, manifest["segments"])
	if manifest["manifestIdentity"] != completion["manifestIdentity"] or manifest["fixture"]["id"] != fixture_id:
		raise ExtractionError("requested manifest identity or fixture differs from the ledger")
	diagnostics = ReadDiagnostics()
	common = segmented._read_segment(bundle / manifest["segments"][0]["name"], manifest["segments"][0], diagnostics)
	if common["fixture"].get("variant") != variant_id:
		raise ExtractionError("requested variant differs from the accepted common evidence")
	return entry, bundle, manifest, common, diagnostics


def _event_relative_origins(candidates, scheduled_sessions, event_ordinal, relative_start=None, relative_end=None):
	if type(event_ordinal) is not int or not 0 <= event_ordinal < len(scheduled_sessions):
		raise ExtractionError("event ordinal is outside the frozen scheduled-session calendar")
	source_ordinals = {item["sessionDate"]: item["ordinal"] for item in scheduled_sessions}
	selected = []
	for ordinal, candidate in enumerate(candidates):
		session_ordinal = source_ordinals[candidate["sessionDate"]]
		offset = session_ordinal - event_ordinal
		if relative_start is not None and offset < relative_start:
			continue
		if relative_end is not None and offset > relative_end:
			continue
		selected.append({"scheduleOrdinal": ordinal, "sessionDate": candidate["sessionDate"],
			"scheduledSessionOrdinal": session_ordinal, "eventRelativeOffset": offset})
	return selected


def _select_signal_evidence(mode, config, expected, actual, window, transformation, domain,
		comparison_execution=None):
	fitting = expected.get("fittingSupport") or {}
	warmup = expected.get("warmupSupport") or {}
	transform = actual.get("transformation") or {}
	if mode == "original-fitting":
		return {"values": fitting.get("fittingValues", []), "mappings": fitting.get("fittingMappings", []),
			"supportIdentity": fitting.get("fittingSupportIdentity"), "metadata": fitting.get("metadata")}
	if mode == "external-warmup":
		return {"values": warmup.get("values", []), "mappings": warmup.get("mappings", []),
			"supportIdentity": warmup.get("warmupSupportIdentity"),
			"fittingSupportIdentity": warmup.get("fittingSupportIdentity")}
	if mode == "transformed-levels":
		return transform.get("transformedSignal")
	if mode == "residuals":
		return transform.get("residualSignal")
	if mode in ("first-differences", "second-differences"):
		index = 2 if mode == "first-differences" else 3
		operations = actual.get("operations", [])
		return operations[index].get("series") if len(operations) > index and isinstance(operations[index], dict) else {
			"status": actual.get("status"), "series": None}
	if mode == "source-mappings":
		return {"fitting": fitting.get("fittingMappings", []),
			"warmup": warmup.get("mappings", []),
			"transformed": (transform.get("transformedSignal") or {}).get("sourceMappings", []),
			"residual": (transform.get("residualSignal") or {}).get("sourceMappings", [])}
	if mode == "transformation-context":
		return {"configuration": config, "transformation": transform,
			"operations": [None if not isinstance(operation, dict) else {
				"numericContext": operation.get("numericContext"), "series": operation.get("series")}
				for operation in actual.get("operations", [])]}
	if mode == "common-coordinate-operands":
		comparisons = []
		comparison_source = comparison_execution if comparison_execution is not None else actual
		for comparison in comparison_source.get("c03Comparisons", []):
			if comparison.get("transformation") != config["experimentIdentifier"]:
				continue
			if window is not None and comparison.get("alternateWindow") != window:
				continue
			for comparison_domain in comparison.get("domains", []):
				if domain is not None and comparison_domain.get("domain") != domain:
					continue
				comparisons.append({"alternateWindow": comparison["alternateWindow"],
					"transformation": comparison["transformation"], "primary": comparison["primary"],
					"populationKey": comparison["populationKey"], **comparison_domain})
		return comparisons
	raise ExtractionError("unsupported selective evidence mode")


def query_evidence(artifact_root, ledger_path, fixture_id, variant_id, mode, origin=None,
		window=None, transformation=None, domain=None, event_ordinal=None,
		relative_start=None, relative_end=None):
	entry, bundle, manifest, common, diagnostics = _load_query_input(
		artifact_root, ledger_path, fixture_id, variant_id)
	if mode == "event-origins":
		if event_ordinal is None:
			raise ExtractionError("event-origins requires --event-ordinal")
		selected = _event_relative_origins(manifest["candidates"], common["source"]["scheduledSessions"],
			event_ordinal, relative_start, relative_end)
		return {"fixtureId": fixture_id, "variantId": variant_id,
			"manifestIdentity": manifest["manifestIdentity"], "eventOrdinal": event_ordinal,
			"originSequence": selected}
	if origin is None or not 0 <= origin < len(manifest["candidates"]):
		raise ExtractionError("query requires an in-range origin schedule ordinal")
	if mode not in ("original-fitting", "external-warmup", "transformed-levels", "residuals",
			"first-differences", "second-differences", "source-mappings",
			"common-coordinate-operands", "transformation-context"):
		raise ExtractionError("unsupported selective evidence mode")
	if mode == "common-coordinate-operands" and (window is None or transformation is None or domain is None):
		raise ExtractionError("common-coordinate queries require one alternate window, transformation, and domain")
	descriptor = manifest["segments"][origin + 1]
	segment = segmented._read_segment(bundle / descriptor["name"], descriptor, diagnostics)
	preflight, execution = _check_candidate(manifest, origin, segment)
	configurations = []
	for config_index, (expected, actual) in enumerate(zip(preflight["configurations"], execution["configurations"])):
		config = expected["configuration"]
		if window is not None and config["windowIdentifier"] != window:
			continue
		if transformation is not None and config["experimentIdentifier"] != transformation:
			continue
		value = _select_signal_evidence(mode, config, expected, actual, window, transformation, domain,
			execution if mode == "common-coordinate-operands" else None)
		configurations.append({"configurationIndex": config_index,
			"windowIdentifier": config["windowIdentifier"],
			"transformationIdentifier": config["experimentIdentifier"], "evidence": value})
	if not configurations:
		raise ExtractionError("selective query matched no evidence")
	return {"fixtureId": fixture_id, "variantId": variant_id,
		"manifestIdentity": manifest["manifestIdentity"], "scheduleOrdinal": origin,
		"sessionDate": manifest["candidates"][origin]["sessionDate"], "mode": mode,
		"domain": domain, "configurations": configurations}


def main(argv=None):
	parser = argparse.ArgumentParser(description=__doc__)
	subparsers = parser.add_subparsers(dest="command", required=True)
	extract_parser = subparsers.add_parser("extract", help="validate accepted inputs and atomically extract datasets")
	extract_parser.add_argument("--source", type=Path, required=True)
	extract_parser.add_argument("--preflight", type=Path, required=True)
	extract_parser.add_argument("--artifact-root", type=Path, required=True)
	extract_parser.add_argument("--ledger", type=Path, required=True)
	extract_parser.add_argument("--output", type=Path, required=True)
	extract_parser.add_argument("--experiment", action="append", help="optional FixtureId:variant selector; repeatable")
	query_parser = subparsers.add_parser("query", help="select bounded evidence directly from accepted segments")
	query_parser.add_argument("--artifact-root", type=Path, required=True)
	query_parser.add_argument("--ledger", type=Path, required=True)
	query_parser.add_argument("--fixture", required=True)
	query_parser.add_argument("--variant", required=True)
	query_parser.add_argument("--mode", required=True, choices=("original-fitting", "external-warmup",
		"transformed-levels", "residuals", "first-differences", "second-differences",
		"source-mappings", "common-coordinate-operands", "transformation-context", "event-origins"))
	query_parser.add_argument("--origin", type=int)
	query_parser.add_argument("--window")
	query_parser.add_argument("--transformation")
	query_parser.add_argument("--domain")
	query_parser.add_argument("--event-ordinal", type=int)
	query_parser.add_argument("--relative-start", type=int)
	query_parser.add_argument("--relative-end", type=int)
	args = parser.parse_args(argv)
	try:
		if args.command == "extract":
			result = extract_study(args.source, args.preflight, args.artifact_root, args.ledger,
				args.output, args.experiment)
			print(json.dumps({"extractionIdentity": result["extractionIdentity"],
				"publishedOutput": str(args.output), "rowCounts": result["report"]["datasetRowCounts"],
				"resources": result["report"]["resourceObservations"]}, ensure_ascii=False,
				sort_keys=True, indent=2))
		else:
			result = query_evidence(args.artifact_root, args.ledger, args.fixture, args.variant,
				args.mode, args.origin, args.window, args.transformation, args.domain,
				args.event_ordinal, args.relative_start, args.relative_end)
		print(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False))
		return 0
	except (ExtractionError, study.StudyError, artifacts.ArtifactError,
			segmented.TransportError, cf1.EvidenceError, OSError, KeyError, TypeError,
			IndexError, ValueError) as error:
		print(f"scientific evidence extraction failed: {error}", file=sys.stderr)
		return 1


if __name__ == "__main__":
	raise SystemExit(main())