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
import subprocess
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

C03_AGREEMENT_SCHEMA = "aetherion.a2.long-history-c03-agreement-extraction.v1"
C03_AGREEMENT_SCHEMA_VERSION = 1
C03_AGREEMENT_DATASET = "D11_c03_agreement_predicates.csv"
C03_COMMITTED_MANIFEST_SCHEMA = "aetherion.a2.long-history-c03-agreement-committed-manifest.v1"
C03_COMMITTED_REPORT_SCHEMA = "aetherion.a2.long-history-c03-agreement-committed-report.v1"
C03_ACCEPTED_COMPLETE_IDENTITY = (
	"aetherion.a2.long-history-c03-agreement-extraction.v1:"
	"a169de7788e48b020e904ca81ad531a3f3b0347962a9e0097b46e0d16301c94d")
C03_ACCEPTED_ORIGINAL_IDENTITY = (
	"aetherion.a2.long-history-scientific-extraction.v1:"
	"99f80991c0e05bcee80aa8ec816443fd15eb764ef488fc28b17cc5d33b5f0118")
C03_ACCEPTED_MANIFEST_SHA256 = "d0076adcfe862a5b10766b0ed58a5141abce78a0ec67fbc82352287f4061e667"
C03_ACCEPTED_MANIFEST_BYTES = 214055
C03_ACCEPTED_REPORT_SHA256 = "cd935ec866eb905fb78d2ea46269e7f867828796ecc63244f8f9035829b91173"
C03_ACCEPTED_REPORT_BYTES = 2638
C03_ACCEPTED_DERIVATION_SHA256 = "7c784bff27b2893403b39258f082cb79575cc748ba9a3cb046b6acc1a1dac572"
C03_ACCEPTED_SCHEMA_SHA256 = "b533a7ccfe820feea8a37017dcbb854c9c0b537ab6f60b15736fabcb05169959"
C03_ACCEPTED_SELECTED_EXPERIMENTS_SHA256 = "03183a72f49d4f2a29604c65cb5e9f516a0d957a7821abd69a74232e6ed080a6"
C03_ACCEPTED_INPUT_MANIFESTS_SHA256 = "34ffb5c70ce6861927c6c7b44179e639abfa3670a61f55ac5550f29a476fef58"
C03_ACCEPTED_INPUT_SEGMENT_COUNT = 1125
C03_ACCEPTED_DATASET_SHA256 = "97a10a08acc3e78e4da57e0637049de6c23aeb5afd6294f3cc747071ba7a1265"
C03_ACCEPTED_DATASET_BYTES = 73246551
C03_ACCEPTED_ROWS = 99360
C03_AGREEMENT_COLUMNS = (
	"fixtureId", "variantId", "manifestIdentity", "scheduleOrdinal", "sessionDate",
	"sourceSegmentName", "sourceSegmentSha256", "referenceWindow", "alternateWindow",
	"transformationIdentifier", "comparisonDomain", "supportRole", "primary", "populationKey",
	"expectedSupportIdentity", "realizedSupportIdentity", "expectedSupportKey", "expectedSupportRole",
	"expectedSupportState", "expectedSupportReason", "realizedSupportKey", "realizedSupportRole",
	"realizedSupportState", "realizedSupportReason", "metricStatus", "metricReason",
	"expectedSupportCount", "realizedSupportCount", "pointEvidenceCount",
	"endpointTrueCount", "endpointFalseCount", "endpointUnestablishedCount",
	"endpointUnavailableCount", "endpointNotApplicableCount", "endpointFailureCount", "endpointDenominator",
	"stencilTrueCount", "stencilFalseCount", "stencilUnestablishedCount",
	"stencilUnavailableCount", "stencilNotApplicableCount", "stencilFailureCount", "stencilDenominator",
	"contextTrueCount", "contextFalseCount", "contextUnestablishedCount",
	"contextUnavailableCount", "contextNotApplicableCount", "contextFailureCount", "contextDenominator",
	"numericalTrueCount", "numericalFalseCount", "numericalUnestablishedCount",
	"numericalUnavailableCount", "numericalNotApplicableCount", "numericalFailureCount", "numericalDenominator",
)
C03_PREDICATES = {
	"endpoint": "authoritativeEndpointMatch",
	"stencil": "completeOrderedStencilMatch",
	"context": "localTransformationContextMatch",
	"numerical": "numericalAgreement",
}
WINDOW_IDS = ("W01", "W02", "W03", "W04")
TRANSFORMATION_IDS = ("E01", "E02", "E03", "E04")
C03_DOMAINS = ("Levels", "EndpointAlignedResiduals", "FirstDifferences", "SecondDifferences")
HISTORICAL_EXTRACTION_REVISION = "98fdc93b187a489a23415518b2f1ce8c0189bae1"
HISTORICAL_EXTRACTION_PATH = "Aetherion/scripts/a2_1_2_2a_3_3_extraction.py"
HISTORICAL_EXTRACTION_BLOB = "4a86f562adcd97c20c329b9731c55ee0dd3ffef7"
HISTORICAL_SCHEMA_PATH = "Aetherion/docs/evidence/A2_1_2_2A_3_3_CP1/derived_extraction_schema.v1.json"
HISTORICAL_SCHEMA_BLOB = "578385d649733dfb760e482dbaef41224a1590de"
HISTORICAL_SCHEMA_SHA256 = "a35005f56431cc023d350c25f95388647e9bb5a0d0a2dae159ac704efafdb742"
COMMITTED_SCHEMA_SHA256 = "5c23de844c03726b500f1a18540fab7abad6bae8a45947e0d7f7f1129536517d"
C03_SCHEMA_PATH = "Aetherion/docs/evidence/A2_1_2_2A_3_3_CP1/c03_agreement_schema.v1.json"
C03_SCHEMA_BLOB = "002f4cf51e292ebdd289499d09ed69882f3446ea"
C03_COMMITTED_SCHEMA_SHA256 = "eeae182772ffdebebd7a52cb145aad0b0d56d232ff74c6e43a5466d8842d24fc"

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


def _unique_identity_record(records, identity_field, identity, description):
	matches = [item for item in records if item.get(identity_field) == identity]
	if len(matches) != 1:
		raise ExtractionError(description + " identity is missing or duplicated")
	return matches[0]


def _c03_agreement_rows(manifest, preflight, execution, ordinal, segment_descriptor, variant_id):
	rows = []
	for comparison in execution["c03Comparisons"]:
		role = "Complete16Matrix" if comparison["primary"] else "C03Pair"
		for domain in comparison["domains"]:
			metric = domain["metric"]
			expected = _unique_identity_record(preflight["expectedSupports"],
				"expectedSupportIdentity", domain.get("expectedIdentity"), "expected C03 support")
			realized = _unique_identity_record(execution["realizedSupports"],
				"identity", domain.get("realizedIdentity"), "realized C03 support")
			if (expected.get("domain"), expected.get("role")) != (domain["domain"], role):
				raise ExtractionError("C03 expected support is associated with a different domain or role")
			if (realized.get("expectedSupportIdentity"), realized.get("expectedDomain"), realized.get("expectedRole")) != (
					domain.get("expectedIdentity"), domain["domain"], role):
				raise ExtractionError("C03 realized support is associated with a different expected identity, domain, or role")
			points = domain.get("points")
			if not isinstance(points, list) or not isinstance(realized.get("points"), list):
				raise ExtractionError("C03 point evidence is not a list")
			realized_state = realized.get("state")
			domain_keys = [point.get("authoritativeKey") for point in points]
			realized_keys = [point.get("authoritativeKey") for point in realized["points"]]
			expected_keys = [item.get("authoritativeKey") for item in expected.get("orderedKeys", [])]
			if (len(points) != metric.get("realizedCount") or len(points) != len(realized["points"])
					or domain_keys != realized_keys
					or (realized_state == "Available" and domain_keys != expected_keys)):
				raise ExtractionError("C03 point/support keys or realized counts differ from accepted associations")
			expected_count = domain.get("expectedCount")
			if (type(expected_count) is not int or expected_count != metric.get("expectedCount")
					or expected_count != len(expected.get("orderedKeys", []))):
				raise ExtractionError("C03 expected support count differs from accepted support identities")
			metric_state = metric.get("state")
			if realized_state == "Available":
				if metric_state != "Available" or not points:
					raise ExtractionError("available C03 support lacks populated accepted metric evidence")
			elif realized_state == "DefinedEmpty":
				if metric_state != "MathematicallyUndefined" or points or metric.get("reasonCode") != "undefined.empty-common-support":
					raise ExtractionError("defined-empty C03 support lost its accepted undefined status or reason")
			elif realized_state in ("UnavailableDueToExpectedSupport", "UnavailableDueToConfigurationFailure"):
				if metric_state != "Unavailable" or points:
					raise ExtractionError("unavailable C03 support lost its accepted status or empty point inventory")
			elif realized_state not in ("CalculationFailure",):
				raise ExtractionError("C03 realized support state is not recognized")
			if metric_state not in ("Available", "MathematicallyUndefined", "Unavailable", "CalculationFailure"):
				raise ExtractionError("C03 metric state is not recognized")
			predicate_counts = {}
			for prefix, field in C03_PREDICATES.items():
				counts = {"True": 0, "False": 0, "Unestablished": 0,
					"Unavailable": 0, "NotApplicable": 0, "Failure": 0}
				if points:
					for point in points:
						state = point.get(field)
						if state not in ("EstablishedTrue", "EstablishedFalse", "Unestablished"):
							raise ExtractionError("C03 point has an unknown agreement predicate state: " + field)
						counts[state.removeprefix("Established")] += 1
				else:
					if metric_state == "Unavailable" or realized_state in (
							"UnavailableDueToExpectedSupport", "UnavailableDueToConfigurationFailure"):
						counts["Unavailable"] = 1
					elif metric_state == "MathematicallyUndefined" or realized_state == "DefinedEmpty":
						counts["NotApplicable"] = 1
					elif metric_state == "CalculationFailure" or realized_state == "CalculationFailure":
						counts["Failure"] = 1
					else:
						raise ExtractionError("C03 predicate has no points and no accepted unavailable/undefined state")
				predicate_counts[prefix] = counts
			row = {
				"fixtureId": manifest["fixture"]["id"],
				"variantId": variant_id,
				"manifestIdentity": manifest["manifestIdentity"],
				"scheduleOrdinal": ordinal,
				"sessionDate": execution["origin"]["sessionDate"],
				"sourceSegmentName": segment_descriptor["name"],
				"sourceSegmentSha256": segment_descriptor["sha256"],
				"referenceWindow": "W02",
				"alternateWindow": comparison["alternateWindow"],
				"transformationIdentifier": comparison["transformation"],
				"comparisonDomain": domain["domain"],
				"supportRole": "matrix-wide-primary-all-16" if comparison["primary"] else "pair-specific-supplementary",
				"primary": comparison["primary"],
				"populationKey": comparison["populationKey"],
				"expectedSupportIdentity": domain["expectedIdentity"],
				"realizedSupportIdentity": domain["realizedIdentity"],
				"expectedSupportKey": expected["supportKey"],
				"expectedSupportRole": expected["role"],
				"expectedSupportState": expected["expectedState"],
				"expectedSupportReason": expected.get("unavailableReasonCode"),
				"realizedSupportKey": realized["expectedSupportKey"],
				"realizedSupportRole": realized["expectedRole"],
				"realizedSupportState": realized_state,
				"realizedSupportReason": realized.get("unavailableReasonCode"),
				"metricStatus": metric_state,
				"metricReason": metric.get("reasonCode"),
				"expectedSupportCount": expected_count,
				"realizedSupportCount": metric["realizedCount"],
				"pointEvidenceCount": len(points),
			}
			for prefix, counts in predicate_counts.items():
				for name, count in counts.items():
					row[prefix + name + "Count"] = count
				row[prefix + "Denominator"] = len(points)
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


def _historical_provenance_path():
	return Path(__file__).parent.parent / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1" / "historical_extraction_provenance.v1.json"


def _c03_schema_path():
	return Path(__file__).parent.parent / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1" / "c03_agreement_schema.v1.json"


def _c03_committed_manifest_summary_path():
	return Path(__file__).parent.parent / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1" / "c03_agreement_manifest_summary.v1.json"


def _c03_committed_report_summary_path():
	return Path(__file__).parent.parent / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1" / "c03_agreement_report_summary.v1.json"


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
	return _validate_committed_schema_checkout(path, HISTORICAL_SCHEMA_PATH, HISTORICAL_SCHEMA_BLOB,
		COMMITTED_SCHEMA_SHA256, HISTORICAL_SCHEMA_SHA256, "extraction")


def _validate_c03_schema():
	path = _c03_schema_path()
	document = _read_json_object(path)
	if (document.get("schema"), document.get("schemaVersion")) != (
		C03_AGREEMENT_SCHEMA, C03_AGREEMENT_SCHEMA_VERSION):
		raise ExtractionError("C03 agreement schema identifier or version differs from the implementation")
	dataset = document.get("dataset", {})
	if dataset.get("file") != C03_AGREEMENT_DATASET or dataset.get("columns") != list(C03_AGREEMENT_COLUMNS):
		raise ExtractionError("C03 agreement schema columns or dataset filename differ from the implementation")
	return _validate_committed_schema_checkout(path, C03_SCHEMA_PATH, C03_SCHEMA_BLOB,
		C03_COMMITTED_SCHEMA_SHA256, C03_ACCEPTED_SCHEMA_SHA256, "C03 agreement")


def _implementation_digest():
	return file_sha256(Path(__file__))


def _reject_symlink_components(path):
	absolute = Path(os.path.abspath(os.fspath(path)))
	current = Path(absolute.anchor)
	for component in absolute.parts[1:]:
		current = current / component
		is_junction = getattr(current, "is_junction", lambda: False)()
		if current.is_symlink() or is_junction:
			raise ExtractionError("symlink or junction path is not accepted: " + str(current))


def _read_json_object(path):
	def reject_duplicate_keys(pairs):
		result = {}
		for key, value in pairs:
			if key in result:
				raise ExtractionError("JSON object contains a duplicate key: " + key)
			result[key] = value
		return result

	try:
		with Path(path).open("r", encoding="utf-8", newline="") as stream:
			value = json.load(stream, object_pairs_hook=reject_duplicate_keys)
	except (OSError, UnicodeError, json.JSONDecodeError) as error:
		raise ExtractionError("required JSON evidence is missing or invalid: " + str(path)) from error
	if not isinstance(value, dict):
		raise ExtractionError("required JSON evidence must be an object: " + str(path))
	return value


def _git_output(repo_root, *arguments):
	try:
		return subprocess.check_output(["git", "-C", str(repo_root), *arguments], stderr=subprocess.PIPE)
	except (OSError, subprocess.CalledProcessError) as error:
		raise ExtractionError("required schema or historical provenance object cannot be read from Git") from error


def _validate_committed_schema_checkout(path, relative_path, expected_blob_id, expected_committed_sha256,
		expected_historical_sha256, schema_name):
	try:
		working_bytes = Path(path).read_bytes()
	except OSError as error:
		raise ExtractionError(f"current {schema_name} schema bytes are unavailable") from error
	repository_root = artifacts.REPOSITORY_ROOT
	head_object_id = _git_output(repository_root, "rev-parse", f"HEAD:{relative_path}").decode("ascii").strip()
	index_object_id = _git_output(repository_root, "rev-parse", f":{relative_path}").decode("ascii").strip()
	committed_bytes = _git_output(repository_root, "cat-file", "blob", f"HEAD:{relative_path}")
	if head_object_id != expected_blob_id or index_object_id != expected_blob_id:
		raise ExtractionError(f"committed {schema_name} schema Git object identity differs from the accepted schema")
	if sha256_bytes(committed_bytes) != expected_committed_sha256:
		raise ExtractionError(f"committed {schema_name} schema bytes differ from the accepted representation")
	if b"\r" in committed_bytes or sha256_bytes(committed_bytes.replace(b"\n", b"\r\n")) != expected_historical_sha256:
		raise ExtractionError(f"historical {schema_name} schema digest does not match the committed bytes")
	if working_bytes != committed_bytes:
		raise ExtractionError(f"current {schema_name} schema working-tree bytes differ from the committed representation")
	attributes = _git_output(repository_root, "check-attr", "eol", "--", relative_path).decode("utf-8").strip()
	if attributes != f"{relative_path}: eol: lf":
		raise ExtractionError(f"current {schema_name} schema Git checkout policy is not LF")
	eol_inventory = _git_output(repository_root, "ls-files", "--eol", "--", relative_path).decode("utf-8").strip()
	if eol_inventory.split() != ["i/lf", "w/lf", "attr/text", "eol=lf", relative_path]:
		raise ExtractionError(f"current {schema_name} schema index or working-tree line endings are not LF")
	return expected_historical_sha256


def _verify_historical_provenance(provenance, repository_root):
	implementation = provenance.get("historicalImplementationSource")
	schema = provenance.get("schemaSource")
	if not isinstance(implementation, dict) or not isinstance(schema, dict):
		raise ExtractionError("compact manifest lacks historical implementation or schema provenance")
	if (implementation.get("revision"), implementation.get("path"), implementation.get("gitBlobObjectId")) != (
			HISTORICAL_EXTRACTION_REVISION, HISTORICAL_EXTRACTION_PATH, HISTORICAL_EXTRACTION_BLOB):
		raise ExtractionError("historical extractor provenance differs from the accepted committed revision")
	if implementation.get("checkoutLineEndings") != "CRLF":
		raise ExtractionError("historical extractor checkout line-ending provenance is invalid")
	blob = _git_output(repository_root, "cat-file", "blob",
		f"{HISTORICAL_EXTRACTION_REVISION}:{HISTORICAL_EXTRACTION_PATH}")
	object_id = _git_output(repository_root, "rev-parse",
		f"{HISTORICAL_EXTRACTION_REVISION}:{HISTORICAL_EXTRACTION_PATH}").decode("ascii").strip()
	if object_id != HISTORICAL_EXTRACTION_BLOB or b"\r" in blob:
		raise ExtractionError("historical extractor Git blob identity or line endings are invalid")
	checkout = blob.replace(b"\n", b"\r\n")
	checkout_sha = sha256_bytes(checkout)
	if checkout_sha != implementation.get("committedCheckoutSha256"):
		raise ExtractionError("historical extractor committed checkout digest differs")
	delta = implementation.get("historicalWorkingTreeDelta")
	if not isinstance(delta, dict) or delta.get("kind") != "append-one-trailing-horizontal-tab-before-line-ending":
		raise ExtractionError("historical extractor working-tree delta description is invalid")
	anchor = delta.get("uniqueLine")
	if not isinstance(anchor, str):
		raise ExtractionError("historical extractor working-tree delta anchor is invalid")
	anchor_bytes = anchor.encode("utf-8")
	lines = checkout.splitlines(keepends=True)
	matching = [index for index, line in enumerate(lines)
		if line.endswith(b"\r\n") and line[:-2].lstrip(b"\t ") == anchor_bytes]
	if len(matching) != 1:
		raise ExtractionError("historical extractor delta anchor is missing or ambiguous")
	index = matching[0]
	lines[index] = lines[index][:-2] + b"\t\r\n"
	reconstructed_sha = sha256_bytes(b"".join(lines))
	if reconstructed_sha != delta.get("reconstructedSha256") or reconstructed_sha != provenance.get("implementationSha256"):
		raise ExtractionError("historical extractor digest cannot be reconstructed from its committed source")
	if (schema.get("revision"), schema.get("path"), schema.get("gitBlobObjectId")) != (
			HISTORICAL_EXTRACTION_REVISION, HISTORICAL_SCHEMA_PATH, HISTORICAL_SCHEMA_BLOB):
		raise ExtractionError("historical extraction schema provenance differs from the accepted committed revision")
	if schema.get("checkoutLineEndings") != "CRLF":
		raise ExtractionError("historical schema checkout line-ending provenance is invalid")
	schema_blob = _git_output(repository_root, "cat-file", "blob",
		f"{HISTORICAL_EXTRACTION_REVISION}:{HISTORICAL_SCHEMA_PATH}")
	schema_object_id = _git_output(repository_root, "rev-parse",
		f"{HISTORICAL_EXTRACTION_REVISION}:{HISTORICAL_SCHEMA_PATH}").decode("ascii").strip()
	if schema_object_id != HISTORICAL_SCHEMA_BLOB or b"\r" in schema_blob:
		raise ExtractionError("historical schema Git blob identity or line endings are invalid")
	historical_schema_sha256 = sha256_bytes(schema_blob.replace(b"\n", b"\r\n"))
	if historical_schema_sha256 != HISTORICAL_SCHEMA_SHA256 or historical_schema_sha256 != provenance.get("schemaSha256"):
		raise ExtractionError("historical schema checkout digest differs from the compact manifest")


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


def _validate_dataset_directory(root, manifest, report, resources=None):
	expected_files = [DATASET_FILES[dataset] for dataset in DATASET_COLUMNS]
	if not isinstance(manifest.get("outputFiles"), list):
		raise ExtractionError("extraction manifest output inventory is missing")
	entries = manifest["outputFiles"]
	if len(entries) != len(expected_files):
		raise ExtractionError("extraction manifest dataset inventory has missing or duplicate entries")
	if any(not isinstance(item, dict) for item in entries):
		raise ExtractionError("extraction manifest dataset entry is malformed")
	names = [item.get("path") for item in entries]
	if names != expected_files:
		raise ExtractionError("extraction manifest dataset filenames, ordering, or inventory differs")
	expected_directory_entries = set(expected_files) | {"extraction_manifest.v1.json", "extraction_report.v1.json"}
	try:
		actual_directory_entries = {item.name for item in root.iterdir()}
	except OSError as error:
		raise ExtractionError("derived output directory cannot be enumerated") from error
	if actual_directory_entries != expected_directory_entries:
		raise ExtractionError("derived output directory contains missing or unexpected entries")
	report_counts = report.get("datasetRowCounts")
	resource_sizes = report.get("resourceObservations", {}).get("derivedDatasetSizes")
	if not isinstance(report_counts, dict) or not isinstance(resource_sizes, dict):
		raise ExtractionError("extraction report lacks its dataset count or byte-size inventory")
	if set(report_counts) != set(expected_files) or set(resource_sizes) != set(expected_files):
		raise ExtractionError("extraction report dataset inventory differs from the accepted schema")
	verified = []
	for dataset, filename in zip(entries, expected_files):
		if set(dataset) != {"path", "sha256", "bytes", "rowCount"}:
			raise ExtractionError("extraction manifest dataset entry has missing or unexpected fields")
		if (not isinstance(dataset["sha256"], str) or len(dataset["sha256"]) != 64
				or any(character not in "0123456789abcdef" for character in dataset["sha256"])):
			raise ExtractionError("extraction manifest contains an invalid dataset SHA-256")
		if type(dataset["bytes"]) is not int or dataset["bytes"] < 0:
			raise ExtractionError("extraction manifest contains an invalid dataset byte size")
		if type(dataset["rowCount"]) is not int or dataset["rowCount"] < 0:
			raise ExtractionError("extraction manifest contains an invalid logical row count")
		path = root / filename
		_reject_symlink_components(path)
		try:
			resolved = path.resolve(strict=True)
			resolved.relative_to(root.resolve(strict=True))
		except (OSError, ValueError) as error:
			raise ExtractionError("derived dataset path escapes its output directory or is missing") from error
		if not resolved.is_file():
			raise ExtractionError("derived dataset path is not a regular file")
		byte_size = resolved.stat().st_size
		if byte_size != dataset["bytes"] or byte_size != resource_sizes[filename]:
			raise ExtractionError("derived dataset byte size differs from its manifest or report")
		if file_sha256(resolved) != dataset["sha256"]:
			raise ExtractionError("derived dataset SHA-256 differs from its manifest")
		logical_rows = 0
		try:
			with resolved.open("r", encoding="utf-8", newline="") as stream:
				reader = csv.reader(stream, strict=True)
				header = next(reader, None)
				if header != list(DATASET_COLUMNS[next(key for key, value in DATASET_FILES.items() if value == filename)]):
					raise ExtractionError("derived dataset CSV header or column order differs from its schema")
				for row in reader:
					if len(row) != len(header):
						raise ExtractionError("derived dataset contains a CSV record with an invalid column count")
					logical_rows += 1
		except (OSError, UnicodeError, csv.Error) as error:
			raise ExtractionError("derived dataset is not a valid UTF-8 CSV file") from error
		if logical_rows != dataset["rowCount"] or report_counts[filename] != dataset["rowCount"]:
			raise ExtractionError("derived dataset logical CSV record count differs from its manifest or report")
		verified.append({"path": filename, "sha256": dataset["sha256"],
			"bytes": byte_size, "rowCount": logical_rows})
		if resources is not None:
			resources["peakObservedWorkingSetBytes"] = max(filter(None,
				(resources.get("peakObservedWorkingSetBytes"), _memory_bytes())), default=None)
	return verified


def _verify_derived_evidence(output_directory, source_directory, preflight_directory,
		artifact_root, ledger_path, compact_manifest_path=None):
	started = time.perf_counter()
	resources = {"peakObservedWorkingSetBytes": _memory_bytes()}
	root = Path(output_directory).expanduser()
	_reject_symlink_components(root)
	try:
		root = root.resolve(strict=True)
	except OSError as error:
		raise ExtractionError("derived extraction output directory is missing") from error
	if not root.is_dir():
		raise ExtractionError("derived extraction output path is not a directory")
	repository_root = Path(artifacts.REPOSITORY_ROOT).resolve()
	project_root = Path(__file__).parent.parent.resolve()
	compact_path = Path(compact_manifest_path) if compact_manifest_path is not None else (
		project_root / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1" / "derived_extraction_manifest.v1.json")
	_reject_symlink_components(compact_path)
	compact_path = compact_path.resolve(strict=True)
	compact = _read_json_object(compact_path)
	if (compact.get("schema"), compact.get("schemaVersion")) != (
		"aetherion.a2.long-history-scientific-extraction-compact-manifest.v1", 1):
		raise ExtractionError("compact extraction manifest schema or version is not recognized")
	provenance_path = _historical_provenance_path()
	_reject_symlink_components(provenance_path)
	provenance = _read_json_object(provenance_path)
	if (provenance.get("schema"), provenance.get("schemaVersion")) != (
		"aetherion.a2.long-history-extraction-historical-provenance.v1", 1):
		raise ExtractionError("historical extraction provenance schema or version is not recognized")
	if (provenance.get("originalExtractionIdentity"), provenance.get("implementationSha256"),
			provenance.get("schemaSha256")) != (compact.get("extractionIdentity"),
			compact.get("implementationSha256"), compact.get("schemaSha256")):
		raise ExtractionError("historical provenance is not associated with the preserved compact manifest")
	_verify_historical_provenance(provenance, repository_root)
	if _validate_schema() != compact.get("schemaSha256"):
		raise ExtractionError("current read-only extraction schema differs from the accepted historical identity")
	for required_name in ("extraction_manifest.v1.json", "extraction_report.v1.json"):
		_reject_symlink_components(root / required_name)
	manifest = _read_json_object(root / "extraction_manifest.v1.json")
	report = _read_json_object(root / "extraction_report.v1.json")
	if (manifest.get("schema"), manifest.get("schemaVersion")) != (SCHEMA, SCHEMA_VERSION):
		raise ExtractionError("extraction manifest schema or version is not recognized")
	if (manifest.get("implementationSha256"), manifest.get("schemaSha256")) != (
			compact.get("implementationSha256"), compact.get("schemaSha256")):
		raise ExtractionError("extraction implementation or schema provenance differs from the compact manifest")
	identity_basis = {key: value for key, value in manifest.items()
		if key not in ("extractionIdentity", "selectiveAccess")}
	expected_identity = SCHEMA + ":" + sha256_bytes(canonical_json(identity_basis).encode("utf-8"))
	if manifest.get("extractionIdentity") != expected_identity:
		raise ExtractionError("extraction identity does not match the canonical identity basis")
	if manifest.get("extractionIdentity") != compact.get("extractionIdentity"):
		raise ExtractionError("extraction identity differs from the committed compact manifest")
	if (report.get("schema"), report.get("schemaVersion"), report.get("extractionIdentity")) != (
		"aetherion.a2.long-history-scientific-extraction-report.v1", 1, expected_identity):
		raise ExtractionError("extraction report is not associated with the verified extraction manifest")
	ledger_hash = file_sha256(ledger_path)
	if ledger_hash != LEDGER_SHA256 or manifest.get("acceptedLedgerSha256") != ledger_hash:
		raise ExtractionError("accepted study ledger identity differs from the extraction manifest")
	inventory, ledger, validated_ledger_hash = validate_inputs(
		source_directory, preflight_directory, artifact_root, ledger_path)
	resources["peakObservedWorkingSetBytes"] = max(filter(None,
		(resources["peakObservedWorkingSetBytes"], _memory_bytes())), default=None)
	if validated_ledger_hash != ledger_hash:
		raise ExtractionError("validated study ledger digest changed during verification")
	accepted_inventory = _manifest_inventory(inventory, ledger, artifact_root,
		{(item["fixtureId"], item["variantId"]) for item in inventory["experiments"]})
	if manifest.get("inputManifestInventory") != accepted_inventory:
		raise ExtractionError("extraction input manifest inventory differs from accepted artifact manifests")
	inventory_digest = sha256_bytes(canonical_json(accepted_inventory).encode("utf-8"))
	segment_count = sum(len(item["segments"]) for item in accepted_inventory)
	compact_input = compact.get("acceptedInput", {})
	if (manifest.get("acceptedStudyIdentity") != ledger.data.get("studyIdentity")
			or compact_input.get("ledgerSha256") != ledger_hash
			or compact_input.get("studyIdentity") != ledger.data.get("studyIdentity")):
		raise ExtractionError("extraction accepted study identity association differs")
	if (compact_input.get("experimentCount") != len(accepted_inventory)
			or compact_input.get("inputManifestInventorySha256") != inventory_digest
			or compact_input.get("inputSegmentDescriptorCount") != segment_count):
		raise ExtractionError("compact input manifest inventory association differs")
	parameters = manifest.get("extractionParameters", {})
	expected_order = [[item["fixtureId"], item["variantId"]] for item in inventory["experiments"]]
	if parameters.get("experimentOrder") != expected_order:
		raise ExtractionError("extraction experiment order differs from the accepted study inventory")
	if report.get("selectedExperiments") != expected_order or report.get("reconciledCounts") != EXPECTED_TOTALS:
		raise ExtractionError("extraction report inventory or accepted study counts differ")
	if report.get("fullStudyExpectedCounts") != EXPECTED_TOTALS:
		raise ExtractionError("extraction report does not bind the complete accepted study totals")
	full_manifest_path = root / "extraction_manifest.v1.json"
	full_report_path = root / "extraction_report.v1.json"
	if file_sha256(full_manifest_path) != compact_input.get("fullExternalManifestSha256"):
		raise ExtractionError("full external extraction manifest digest differs from the compact manifest")
	if full_manifest_path.stat().st_size != compact_input.get("fullExternalManifestBytes"):
		raise ExtractionError("full external extraction manifest byte size differs from the compact manifest")
	compact_report = compact.get("fullExternalReport", {})
	if (compact_report.get("path"), compact_report.get("sha256"), compact_report.get("bytes")) != (
		"extraction_report.v1.json", file_sha256(full_report_path), full_report_path.stat().st_size):
		raise ExtractionError("full external extraction report differs from the committed compact manifest")
	compact_outputs = compact.get("outputs")
	if manifest.get("outputFiles") != compact_outputs:
		raise ExtractionError("full external dataset inventory differs from the committed compact manifest")
	verified_files = _validate_dataset_directory(root, manifest, report, resources)
	resources["peakObservedWorkingSetBytes"] = max(filter(None,
		(resources["peakObservedWorkingSetBytes"], _memory_bytes())), default=None)
	return {
		"verificationSchema": "aetherion.a2.long-history-scientific-extraction-verification.v1",
		"verificationSchemaVersion": 1,
		"verificationImplementationSha256": _implementation_digest(),
		"verifiedExtractionIdentity": expected_identity,
		"acceptedStudyIdentity": ledger.data["studyIdentity"],
		"acceptedLedgerSha256": ledger_hash,
		"experimentCount": len(accepted_inventory),
		"inputManifestCount": len(accepted_inventory),
		"inputSegmentDescriptorCount": segment_count,
		"datasetCount": len(verified_files),
		"datasetRows": sum(item["rowCount"] for item in verified_files),
		"datasetBytes": sum(item["bytes"] for item in verified_files),
		"datasets": verified_files,
		"peakObservedWorkingSetBytes": resources["peakObservedWorkingSetBytes"],
		"elapsedSeconds": round(time.perf_counter() - started, 6),
		"readOnly": True,
	}


def verify_derived_evidence(output_directory, source_directory, preflight_directory,
		artifact_root, ledger_path, compact_manifest_path=None):
	return _verify_derived_evidence(output_directory, source_directory, preflight_directory,
		artifact_root, ledger_path, compact_manifest_path)


def _c03_output_columns_equal(d06_row, agreement_row):
	fields = (
		("fixtureId", "fixtureId"), ("variantId", "variantId"),
		("scheduleOrdinal", "scheduleOrdinal"), ("sessionDate", "sessionDate"),
		("referenceWindow", "referenceWindow"), ("alternateWindow", "alternateWindow"),
		("transformationIdentifier", "transformationIdentifier"), ("domain", "comparisonDomain"),
		("supportRole", "supportRole"), ("primary", "primary"), ("populationKey", "populationKey"),
		("expectedSupportIdentity", "expectedSupportIdentity"),
		("realizedSupportIdentity", "realizedSupportIdentity"),
		("expectedSupportCount", "expectedSupportCount"),
		("realizedSupportCount", "realizedSupportCount"), ("pointEvidenceCount", "pointEvidenceCount"),
	)
	return all(d06_row[left] == agreement_row[right] for left, right in fields)


def _reconcile_c03_with_d06(original_output, agreement_csv, selected_keys, expected_rows):
	d06_path = Path(original_output) / DATASET_FILES["D06"]
	_reject_symlink_components(d06_path)
	try:
		with d06_path.open("r", encoding="utf-8", newline="") as d06_stream, Path(agreement_csv).open(
				"r", encoding="utf-8", newline="") as agreement_stream:
			d06_reader = csv.DictReader(d06_stream, strict=True)
			agreement_reader = csv.DictReader(agreement_stream, strict=True)
			if d06_reader.fieldnames != list(DATASET_COLUMNS["D06"]):
				raise ExtractionError("accepted D06 CSV header differs from the original extraction schema")
			if agreement_reader.fieldnames != list(C03_AGREEMENT_COLUMNS):
				raise ExtractionError("C03 agreement CSV header differs from its versioned schema")
			matched = 0
			for d06_row in d06_reader:
				if (d06_row["fixtureId"], d06_row["variantId"]) not in selected_keys:
					continue
				agreement_row = next(agreement_reader, None)
				if agreement_row is None or not _c03_output_columns_equal(d06_row, agreement_row):
					raise ExtractionError("C03 agreement row does not reconcile to its accepted D06 support record")
				matched += 1
			extra = next(agreement_reader, None)
	except (OSError, UnicodeError, csv.Error, KeyError) as error:
		raise ExtractionError("C03 agreement or accepted D06 CSV cannot be reconciled") from error
	if matched != expected_rows or extra is not None:
		raise ExtractionError("C03 agreement row count differs from the accepted D06 structural inventory")
	return matched


def _derive_c03_agreement_evidence(output_directory, original_output, source_directory,
		preflight_directory, artifact_root, ledger_path, experiment_filters=None):
	verification = _verify_derived_evidence(original_output, source_directory, preflight_directory,
		artifact_root, ledger_path)
	original_verification_seconds = verification["elapsedSeconds"]
	compact_path = (Path(__file__).parent.parent / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1"
		/ "derived_extraction_manifest.v1.json")
	compact = _read_json_object(compact_path)
	schema_digest = _validate_c03_schema()
	input_inventory, ledger, ledger_sha = validate_inputs(
		source_directory, preflight_directory, artifact_root, ledger_path)
	selected = _selected_experiments(input_inventory, ledger, experiment_filters or [])
	if not selected:
		raise ExtractionError("C03 agreement extraction requires at least one accepted experiment")
	selected_set = set(selected)
	input_manifests = _manifest_inventory(input_inventory, ledger, artifact_root, selected_set)
	manifest_by_key = {(item["fixtureId"], item["variantId"]): item for item in input_inventory["experiments"]}
	ledger_by_key = {(item["fixtureId"], item["variantId"]): item for item in ledger.data["experiments"]}
	expected_rows = sum(manifest_by_key[key]["candidateCount"] * 96 for key in selected)
	resources = {
		"originalIntegrityVerificationSeconds": round(original_verification_seconds, 6),
		"elapsedSeconds": 0.0, "segmentLoads": 0, "candidateSegmentLoads": 0,
		"maximumCandidateTreesRetained": 0, "peakObservedWorkingSetBytes": _memory_bytes(),
		"expectedRows": expected_rows,
	}
	reader_diagnostics = ReadDiagnostics()
	started = time.perf_counter()
	staged_stream = []

	def build(stage):
		agreement_path = stage / C03_AGREEMENT_DATASET
		stream = agreement_path.open("w", encoding="utf-8", newline="")
		staged_stream.append(stream)
		writer = csv.writer(stream, lineterminator="\n", quoting=csv.QUOTE_MINIMAL)
		writer.writerow(C03_AGREEMENT_COLUMNS)
		observed_rows = 0
		candidate_loads = 0
		for key in selected:
			entry = manifest_by_key[key]
			completion = ledger_by_key[key]["completion"]
			bundle = Path(artifact_root) / "bundles" / completion["manifestIdentity"].split(":", 1)[1]
			manifest = segmented._read_manifest(bundle / segmented.MANIFEST_FILE)
			segmented._validate_manifest_shape(manifest)
			segmented._expected_segment_files(bundle, manifest["segments"])
			if (manifest["manifestIdentity"] != completion["manifestIdentity"]
					or manifest["fixture"]["id"] != key[0]):
				raise ExtractionError("C03 agreement input manifest differs from its accepted experiment association")
			common = segmented._read_segment(bundle / manifest["segments"][0]["name"],
				manifest["segments"][0], reader_diagnostics)
			if common["fixture"].get("variant") != key[1]:
				raise ExtractionError("C03 agreement common evidence differs from its frozen variant")
			del common
			resources["peakObservedWorkingSetBytes"] = max(filter(None,
				(resources["peakObservedWorkingSetBytes"], _memory_bytes())), default=None)

			def visit(ordinal, candidate_meta, segment):
				nonlocal observed_rows, candidate_loads
				resources["maximumCandidateTreesRetained"] = max(resources["maximumCandidateTreesRetained"], 1)
				preflight, execution = _check_candidate(manifest, ordinal, segment)
				rows = _c03_agreement_rows(manifest, preflight, execution, ordinal,
					manifest["segments"][ordinal + 1], key[1])
				if len(rows) != 96 or candidate_meta.get("sessionDate") != execution["origin"]["sessionDate"]:
					raise ExtractionError("C03 agreement origin/domain/role inventory differs from the accepted 96-row structure")
				for row in rows:
					_write_row(writer, C03_AGREEMENT_COLUMNS, row)
				observed_rows += len(rows)
				candidate_loads += 1
				resources["peakObservedWorkingSetBytes"] = max(filter(None,
					(resources["peakObservedWorkingSetBytes"], _memory_bytes())), default=None)

			_visit_candidate_segments(bundle, manifest, reader_diagnostics, visit)
		stream.close()
		if observed_rows != expected_rows:
			raise ExtractionError("C03 agreement output rows differ from accepted experiment/origin structural inventory")
		reconciled = _reconcile_c03_with_d06(original_output, agreement_path, selected_set, expected_rows)
		file_record = {"path": C03_AGREEMENT_DATASET, "sha256": file_sha256(agreement_path),
			"bytes": agreement_path.stat().st_size, "rowCount": observed_rows}
		identity_basis = {
			"schema": C03_AGREEMENT_SCHEMA,
			"schemaVersion": C03_AGREEMENT_SCHEMA_VERSION,
			"originalExtractionIdentity": compact["extractionIdentity"],
			"originalExternalManifestSha256": compact["acceptedInput"]["fullExternalManifestSha256"],
			"acceptedLedgerSha256": ledger_sha,
			"acceptedStudyIdentity": ledger.data["studyIdentity"],
			"inputManifestInventory": input_manifests,
			"selectedExperiments": [list(key) for key in selected],
			"derivationImplementationSha256": _implementation_digest(),
			"schemaSha256": schema_digest,
			"extractionParameters": {
				"experimentOrder": "accepted study inventory order",
				"candidateTraversal": "one ordered origin segment at a time",
				"comparisonTraversal": "accepted comparison order then accepted domain order",
				"predicateAggregation": "count accepted point predicate enums without recomputation",
				"roleSeparation": "pair-specific supplementary and all-16 matrix-wide primary remain distinct",
			},
			"outputFiles": [file_record],
		}
		agreement_identity = C03_AGREEMENT_SCHEMA + ":" + sha256_bytes(
			canonical_json(identity_basis).encode("utf-8"))
		resources["elapsedSeconds"] = round(time.perf_counter() - started, 6)
		resources["segmentLoads"] = reader_diagnostics.segment_loads
		resources["candidateSegmentLoads"] = candidate_loads
		resources["compressedSegmentBytesRead"] = reader_diagnostics.compressed_bytes
		resources["expandedSegmentBytesRead"] = reader_diagnostics.expanded_bytes
		resources["decompressionSeconds"] = round(reader_diagnostics.decompression_seconds, 6)
		resources["jsonParseSeconds"] = round(reader_diagnostics.json_seconds, 6)
		resources["maximumCandidateTreesRetained"] = max(resources["maximumCandidateTreesRetained"], 1)
		report = {
			"schema": "aetherion.a2.long-history-c03-agreement-extraction-report.v1",
			"schemaVersion": 1,
			"agreementExtractionIdentity": agreement_identity,
			"selectedExperiments": [list(key) for key in selected],
			"rowCount": observed_rows,
			"acceptedD06RowsReconciled": reconciled,
			"datasetBytes": file_record["bytes"],
			"resources": resources,
			"segmentLoadCountsByName": dict(sorted(reader_diagnostics.names.items())),
			"readOnlyWithRespectToAcceptedEvidence": True,
		}
		_write_json(stage / "c03_agreement_report.v1.json", report)
		manifest_document = {**identity_basis,
			"agreementExtractionIdentity": agreement_identity,
			"report": {"path": "c03_agreement_report.v1.json",
				"sha256": file_sha256(stage / "c03_agreement_report.v1.json"),
				"bytes": (stage / "c03_agreement_report.v1.json").stat().st_size}}
		_write_json(stage / "c03_agreement_manifest.v1.json", manifest_document)
		storage_size_stabilized = False
		for _ in range(10):
			resources["publishedOutputBytes"] = _stage_bytes(stage)
			resources["temporaryStorageBytes"] = resources["publishedOutputBytes"]
			_write_json(stage / "c03_agreement_report.v1.json", report)
			manifest_document["report"] = {"path": "c03_agreement_report.v1.json",
				"sha256": file_sha256(stage / "c03_agreement_report.v1.json"),
				"bytes": (stage / "c03_agreement_report.v1.json").stat().st_size}
			_write_json(stage / "c03_agreement_manifest.v1.json", manifest_document)
			current_size = _stage_bytes(stage)
			if current_size == resources["temporaryStorageBytes"]:
				storage_size_stabilized = True
				break
		if not storage_size_stabilized:
			raise ExtractionError("C03 agreement resource-report storage size did not stabilize")
		return {"agreementExtractionIdentity": agreement_identity,
			"manifest": manifest_document, "report": report}

	def cleanup():
		for stream in staged_stream:
			if not stream.closed:
				stream.close()

	output = Path(output_directory).expanduser()
	_reject_symlink_components(output)
	result = _publish_transaction(output, build, (
		artifacts.REPOSITORY_ROOT, artifact_root, source_directory, preflight_directory, original_output), cleanup)
	return {"agreementExtractionIdentity": result["agreementExtractionIdentity"],
		"publishedOutput": str(output), "rowCount": result["report"]["rowCount"],
		"datasetBytes": result["report"]["datasetBytes"],
		"resources": result["report"]["resources"]}


def _validate_c03_accepted_complete_binding(manifest, report, output_entry,
		compact_summary, report_summary, external_manifest_sha256, external_manifest_bytes,
		external_report_sha256, external_report_bytes, selected, accepted_order,
		schema_digest, input_manifest_inventory_sha256, input_segment_count,
		expected_rows, original_compact):
	if (compact_summary.get("schema"), compact_summary.get("schemaVersion")) != (
		C03_COMMITTED_MANIFEST_SCHEMA, 1):
		raise ExtractionError("committed C03 manifest summary schema or version is not recognized")
	if (report_summary.get("schema"), report_summary.get("schemaVersion")) != (
		C03_COMMITTED_REPORT_SCHEMA, 1):
		raise ExtractionError("committed C03 report summary schema or version is not recognized")
	if compact_summary.get("agreementExtractionIdentity") != C03_ACCEPTED_COMPLETE_IDENTITY:
		raise ExtractionError("committed C03 manifest summary does not name the accepted complete identity")
	if manifest.get("agreementExtractionIdentity") != C03_ACCEPTED_COMPLETE_IDENTITY:
		raise ExtractionError("C03 output identity is not the accepted complete extraction")
	if (manifest.get("originalExtractionIdentity"), manifest.get("originalExternalManifestSha256")) != (
		C03_ACCEPTED_ORIGINAL_IDENTITY,
		original_compact.get("acceptedInput", {}).get("fullExternalManifestSha256")):
		raise ExtractionError("C03 output does not match the accepted original extraction identity")
	if (manifest.get("derivationImplementationSha256"), manifest.get("schemaSha256")) != (
		C03_ACCEPTED_DERIVATION_SHA256, C03_ACCEPTED_SCHEMA_SHA256):
		raise ExtractionError("C03 historical derivation or schema provenance differs from the accepted binding")
	if schema_digest != C03_ACCEPTED_SCHEMA_SHA256:
		raise ExtractionError("current C03 schema digest differs from the accepted binding")
	if (external_manifest_sha256, external_manifest_bytes) != (
		C03_ACCEPTED_MANIFEST_SHA256, C03_ACCEPTED_MANIFEST_BYTES):
		raise ExtractionError("external C03 manifest digest or byte size differs from the accepted binding")
	if compact_summary.get("externalManifest") != {
		"path": "c03_agreement_manifest.v1.json",
		"sha256": C03_ACCEPTED_MANIFEST_SHA256,
		"bytes": C03_ACCEPTED_MANIFEST_BYTES,
	}:
		raise ExtractionError("committed C03 manifest summary external manifest binding differs")
	if (external_report_sha256, external_report_bytes) != (
		C03_ACCEPTED_REPORT_SHA256, C03_ACCEPTED_REPORT_BYTES):
		raise ExtractionError("external C03 report digest or byte size differs from the accepted binding")
	if compact_summary.get("externalReport") != {
		"path": "c03_agreement_report.v1.json",
		"sha256": C03_ACCEPTED_REPORT_SHA256,
		"bytes": C03_ACCEPTED_REPORT_BYTES,
	}:
		raise ExtractionError("committed C03 manifest summary external report binding differs")
	if compact_summary.get("schemaIdentity") != {
		"schema": C03_AGREEMENT_SCHEMA,
		"schemaSha256": C03_ACCEPTED_SCHEMA_SHA256,
		"schemaFile": "c03_agreement_schema.v1.json",
	}:
		raise ExtractionError("committed C03 manifest summary schema digest binding differs")
	if compact_summary.get("originalCp1Extraction") != {
		"identity": C03_ACCEPTED_ORIGINAL_IDENTITY,
		"externalManifestSha256": original_compact.get("acceptedInput", {}).get("fullExternalManifestSha256"),
	}:
		raise ExtractionError("committed C03 manifest summary original extraction binding differs")
	accepted_input = compact_summary.get("acceptedInput", {})
	if not isinstance(accepted_input, dict):
		raise ExtractionError("committed C03 manifest summary accepted input inventory is malformed")
	selected_digest = sha256_bytes(canonical_json([list(item) for item in selected]).encode("utf-8"))
	if (accepted_input.get("ledgerSha256"), accepted_input.get("studyIdentity"),
			accepted_input.get("experimentCount"), accepted_input.get("inputManifestInventorySha256"),
			accepted_input.get("inputSegmentDescriptorCount"),
			accepted_input.get("selectedExperimentInventorySha256")) != (
		LEDGER_SHA256, "66e634c14a1a52f5efe729baf667e12491360d764df4f74b27eb6c4e256673b9",
		45, C03_ACCEPTED_INPUT_MANIFESTS_SHA256, C03_ACCEPTED_INPUT_SEGMENT_COUNT,
		C03_ACCEPTED_SELECTED_EXPERIMENTS_SHA256):
		raise ExtractionError("committed C03 manifest summary accepted input inventory differs")
	if (selected != accepted_order or len(selected) != 45
			or selected_digest != C03_ACCEPTED_SELECTED_EXPERIMENTS_SHA256):
		raise ExtractionError("C03 output does not contain the accepted complete experiment inventory")
	if (input_manifest_inventory_sha256, input_segment_count) != (
		C03_ACCEPTED_INPUT_MANIFESTS_SHA256, C03_ACCEPTED_INPUT_SEGMENT_COUNT):
		raise ExtractionError("C03 output accepted manifest or segment inventory differs")
	if (manifest.get("acceptedLedgerSha256"), manifest.get("acceptedStudyIdentity")) != (
		LEDGER_SHA256, accepted_input["studyIdentity"]):
		raise ExtractionError("C03 output accepted ledger or study identity differs")
	if output_entry != {
		"path": C03_AGREEMENT_DATASET,
		"sha256": C03_ACCEPTED_DATASET_SHA256,
		"bytes": C03_ACCEPTED_DATASET_BYTES,
		"rowCount": C03_ACCEPTED_ROWS,
	}:
		raise ExtractionError("C03 output dataset digest, size, or row count differs from the accepted binding")
	if compact_summary.get("outputFiles") != [output_entry]:
		raise ExtractionError("committed C03 manifest summary dataset association differs")
	if expected_rows != C03_ACCEPTED_ROWS:
		raise ExtractionError("C03 output structural row count differs from the accepted complete inventory")
	if report.get("selectedExperiments") != [list(item) for item in selected]:
		raise ExtractionError("C03 report selected experiment inventory differs from its manifest")
	if (report.get("rowCount"), report.get("datasetBytes"), report.get("acceptedD06RowsReconciled")) != (
		C03_ACCEPTED_ROWS, C03_ACCEPTED_DATASET_BYTES, C03_ACCEPTED_ROWS):
		raise ExtractionError("C03 report counts differ from the accepted complete inventory")
	if report_summary.get("agreementExtractionIdentity") != C03_ACCEPTED_COMPLETE_IDENTITY:
		raise ExtractionError("committed C03 report summary identity differs from the accepted binding")
	if report_summary.get("compactManifest") != "c03_agreement_manifest_summary.v1.json":
		raise ExtractionError("committed C03 report summary compact manifest association differs")
	if report_summary.get("externalManifest") != {
		"sha256": compact_summary["externalManifest"]["sha256"],
		"bytes": compact_summary["externalManifest"]["bytes"],
	}:
		raise ExtractionError("committed C03 report summary manifest digest association differs")
	if report_summary.get("externalReport") != {
		"sha256": compact_summary["externalReport"]["sha256"],
		"bytes": compact_summary["externalReport"]["bytes"],
	}:
		raise ExtractionError("committed C03 report summary report digest association differs")
	if report_summary.get("preservation") != {
		"originalExtractionIdentity": C03_ACCEPTED_ORIGINAL_IDENTITY,
		"originalDerivedCsvBytes": 1509068518,
		"originalDerivedCsvRows": 2617590,
		"originalManifestReverifiedReadOnly": True,
	}:
		raise ExtractionError("committed C03 report summary original extraction preservation binding differs")
	if report_summary.get("reconciledInventory") != {
		"experiments": 45,
		"origins": 1035,
		"rowsPerOrigin": 96,
		"expectedD06Rows": C03_ACCEPTED_ROWS,
		"D06RowsReconciled": C03_ACCEPTED_ROWS,
		"D11Rows": C03_ACCEPTED_ROWS,
		"pairSpecificSupplementaryRows": 49680,
		"matrixWidePrimaryAll16Rows": 49680,
	}:
		raise ExtractionError("committed C03 report summary complete inventory differs")
	verification_summary = report_summary.get("verification", {})
	if not isinstance(verification_summary, dict):
		raise ExtractionError("committed C03 report summary verification inventory is malformed")
	if (verification_summary.get("verificationSchema"), verification_summary.get("readOnly"),
			verification_summary.get("selectedExperiments"), verification_summary.get("datasetCount"),
			verification_summary.get("D06RowsReconciled")) != (
		"aetherion.a2.long-history-c03-agreement-verification.v1", True, 45, 1, C03_ACCEPTED_ROWS):
		raise ExtractionError("committed C03 report summary verification inventory differs")


def _verify_c03_agreement_evidence(output_directory, original_output, source_directory,
		preflight_directory, artifact_root, ledger_path, verification_mode="accepted-complete"):
	if verification_mode not in ("accepted-complete", "internal-consistency"):
		raise ExtractionError("C03 verification mode must be accepted-complete or internal-consistency")
	started = time.perf_counter()
	original = _verify_derived_evidence(original_output, source_directory, preflight_directory,
		artifact_root, ledger_path)
	compact_path = (Path(__file__).parent.parent / "docs" / "evidence" / "A2_1_2_2A_3_3_CP1"
		/ "derived_extraction_manifest.v1.json")
	compact = _read_json_object(compact_path)
	schema_digest = _validate_c03_schema()
	inventory, ledger, ledger_sha = validate_inputs(source_directory, preflight_directory, artifact_root, ledger_path)
	root = Path(output_directory).expanduser()
	_reject_symlink_components(root)
	try:
		root = root.resolve(strict=True)
	except OSError as error:
		raise ExtractionError("C03 agreement output directory is missing") from error
	expected_entries = {C03_AGREEMENT_DATASET, "c03_agreement_manifest.v1.json", "c03_agreement_report.v1.json"}
	if not root.is_dir() or {item.name for item in root.iterdir()} != expected_entries:
		raise ExtractionError("C03 agreement output directory inventory is missing or unexpected")
	for name in expected_entries:
		_reject_symlink_components(root / name)
	manifest = _read_json_object(root / "c03_agreement_manifest.v1.json")
	report = _read_json_object(root / "c03_agreement_report.v1.json")
	if (manifest.get("schema"), manifest.get("schemaVersion")) != (
		C03_AGREEMENT_SCHEMA, C03_AGREEMENT_SCHEMA_VERSION):
		raise ExtractionError("C03 agreement manifest schema or version is not recognized")
	if schema_digest != manifest.get("schemaSha256"):
		raise ExtractionError("C03 agreement schema digest differs from its manifest")
	identity_basis = {key: value for key, value in manifest.items()
		if key not in ("agreementExtractionIdentity", "report")}
	identity = C03_AGREEMENT_SCHEMA + ":" + sha256_bytes(canonical_json(identity_basis).encode("utf-8"))
	if manifest.get("agreementExtractionIdentity") != identity:
		raise ExtractionError("C03 agreement identity does not match its canonical identity basis")
	if (manifest.get("originalExtractionIdentity"), manifest.get("originalExternalManifestSha256")) != (
		compact.get("extractionIdentity"), compact.get("acceptedInput", {}).get("fullExternalManifestSha256")):
		raise ExtractionError("C03 agreement output is not bound to the accepted CP1 extraction")
	if (manifest.get("acceptedLedgerSha256"), manifest.get("acceptedStudyIdentity")) != (
		ledger_sha, ledger.data.get("studyIdentity")):
		raise ExtractionError("C03 agreement output is not bound to the accepted study ledger")
	selected_experiments = manifest.get("selectedExperiments")
	if not isinstance(selected_experiments, list) or not selected_experiments:
		raise ExtractionError("C03 agreement selected experiment inventory is invalid")
	selected = [tuple(item) for item in selected_experiments if isinstance(item, list) and len(item) == 2]
	if len(selected) != len(selected_experiments) or len(set(selected)) != len(selected):
		raise ExtractionError("C03 agreement selected experiment inventory contains invalid or duplicate keys")
	accepted_order = [(item["fixtureId"], item["variantId"]) for item in inventory["experiments"]]
	if selected != [key for key in accepted_order if key in set(selected)]:
		raise ExtractionError("C03 agreement selected experiments are not in accepted inventory order")
	selected_set = set(selected)
	input_manifests = _manifest_inventory(inventory, ledger, artifact_root, selected_set)
	if manifest.get("inputManifestInventory") != input_manifests:
		raise ExtractionError("C03 agreement production manifest or segment inventory differs from accepted evidence")
	if report.get("schema") != "aetherion.a2.long-history-c03-agreement-extraction-report.v1" or (
			report.get("schemaVersion"), report.get("agreementExtractionIdentity")) != (1, identity):
		raise ExtractionError("C03 agreement report is not associated with its manifest")
	if report.get("selectedExperiments") != [list(item) for item in selected]:
		raise ExtractionError("C03 report selected experiment inventory differs from its manifest")
	report_reference = manifest.get("report", {})
	report_path = root / "c03_agreement_report.v1.json"
	external_report_sha256 = file_sha256(report_path)
	external_report_bytes = report_path.stat().st_size
	if (report_reference.get("path"), report_reference.get("sha256"), report_reference.get("bytes")) != (
		"c03_agreement_report.v1.json", external_report_sha256, external_report_bytes):
		raise ExtractionError("C03 agreement report digest or byte size differs from its manifest")
	manifest_path = root / "c03_agreement_manifest.v1.json"
	external_manifest_sha256 = file_sha256(manifest_path)
	external_manifest_bytes = manifest_path.stat().st_size
	outputs = manifest.get("outputFiles")
	if (not isinstance(outputs, list) or len(outputs) != 1 or not isinstance(outputs[0], dict)
			or outputs[0].get("path") != C03_AGREEMENT_DATASET):
		raise ExtractionError("C03 agreement dataset inventory is missing, duplicated, or unexpected")
	output_entry = outputs[0]
	if set(output_entry) != {"path", "sha256", "bytes", "rowCount"}:
		raise ExtractionError("C03 agreement output inventory entry is malformed")
	expected_rows = sum(item["candidateCount"] * 96 for item in inventory["experiments"]
		if (item["fixtureId"], item["variantId"]) in selected_set)
	if verification_mode == "accepted-complete":
		for summary_path in (_c03_committed_manifest_summary_path(), _c03_committed_report_summary_path()):
			_reject_symlink_components(summary_path)
		compact_summary = _read_json_object(_c03_committed_manifest_summary_path())
		report_summary = _read_json_object(_c03_committed_report_summary_path())
		input_inventory_digest = sha256_bytes(canonical_json(input_manifests).encode("utf-8"))
		segment_descriptor_count = sum(len(item["segments"]) for item in input_manifests)
		_validate_c03_accepted_complete_binding(manifest, report, output_entry,
			compact_summary, report_summary, external_manifest_sha256, external_manifest_bytes,
			external_report_sha256, external_report_bytes, selected, accepted_order, schema_digest,
			input_inventory_digest, segment_descriptor_count, expected_rows, compact)
	dataset_path = root / C03_AGREEMENT_DATASET
	resolved = dataset_path.resolve(strict=True)
	try:
		resolved.relative_to(root)
	except ValueError as error:
		raise ExtractionError("C03 agreement dataset path escapes its output directory") from error
	if not resolved.is_file() or resolved.stat().st_size != output_entry.get("bytes"):
		raise ExtractionError("C03 agreement dataset byte size or file type differs")
	if file_sha256(resolved) != output_entry.get("sha256"):
		raise ExtractionError("C03 agreement dataset digest differs from its manifest")
	logical_rows = 0
	try:
		with resolved.open("r", encoding="utf-8", newline="") as stream:
			reader = csv.reader(stream, strict=True)
			header = next(reader, None)
			if header != list(C03_AGREEMENT_COLUMNS):
				raise ExtractionError("C03 agreement CSV header or column order differs from its schema")
			for row in reader:
				if len(row) != len(header):
					raise ExtractionError("C03 agreement CSV record has an invalid column count")
				logical_rows += 1
	except (OSError, UnicodeError, csv.Error) as error:
		raise ExtractionError("C03 agreement dataset is not a valid UTF-8 CSV file") from error
	if logical_rows != output_entry.get("rowCount") or report.get("rowCount") != logical_rows:
		raise ExtractionError("C03 agreement logical row count differs from its manifest or report")
	if logical_rows != expected_rows or report.get("acceptedD06RowsReconciled") != expected_rows:
		raise ExtractionError("C03 agreement row count differs from the accepted 96-row-per-origin inventory")
	if report.get("datasetBytes") != output_entry["bytes"]:
		raise ExtractionError("C03 agreement report dataset byte size differs from its manifest")
	reconciled = _reconcile_c03_with_d06(original_output, resolved, selected_set, expected_rows)
	return {
		"verificationSchema": "aetherion.a2.long-history-c03-agreement-verification.v1",
		"verificationMode": verification_mode,
		"acceptedComplete": verification_mode == "accepted-complete",
		"agreementExtractionIdentity": identity,
		"derivationImplementationSha256": manifest["derivationImplementationSha256"],
		"verificationImplementationSha256": _implementation_digest(),
		"originalExtractionIdentity": original["verifiedExtractionIdentity"],
		"selectedExperimentCount": len(selected),
		"rowCount": logical_rows,
		"datasetBytes": output_entry["bytes"],
		"acceptedD06RowsReconciled": reconciled,
		"elapsedSeconds": round(time.perf_counter() - started, 6),
		"readOnly": True,
	}


def verify_c03_agreement_evidence(output_directory, original_output, source_directory,
		preflight_directory, artifact_root, ledger_path, verification_mode="accepted-complete"):
	return _verify_c03_agreement_evidence(output_directory, original_output, source_directory,
		preflight_directory, artifact_root, ledger_path, verification_mode)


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
		comparison_execution=None, preflight_candidate=None):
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
				result = {"alternateWindow": comparison["alternateWindow"],
					"transformation": comparison["transformation"], "primary": comparison["primary"],
					"populationKey": comparison["populationKey"], **comparison_domain}
				if preflight_candidate is not None:
					expected_support = _unique_identity_record(preflight_candidate["expectedSupports"],
						"expectedSupportIdentity", comparison_domain.get("expectedIdentity"), "expected C03 support")
					realized_support = _unique_identity_record(comparison_source["realizedSupports"],
						"identity", comparison_domain.get("realizedIdentity"), "realized C03 support")
					result["supportEvidence"] = {
						"expected": {"identity": expected_support["expectedSupportIdentity"],
							"key": expected_support["supportKey"], "role": expected_support["role"],
							"state": expected_support["expectedState"],
							"reason": expected_support.get("unavailableReasonCode"),
							"count": len(expected_support.get("orderedKeys", []))},
						"realized": {"identity": realized_support["identity"],
							"key": realized_support["expectedSupportKey"], "role": realized_support["expectedRole"],
							"state": realized_support["state"],
							"reason": realized_support.get("unavailableReasonCode"),
							"count": len(realized_support.get("points", []))},
					}
				comparisons.append(result)
		return comparisons
	raise ExtractionError("unsupported selective evidence mode")


def _validate_query_parameters(mode, origin, manifest, common, window, transformation, domain,
		event_ordinal, relative_start, relative_end):
	series_modes = ("original-fitting", "external-warmup", "transformed-levels", "residuals",
		"first-differences", "second-differences", "source-mappings",
		"common-coordinate-operands", "transformation-context")
	if mode == "event-origins":
		if origin is not None or window is not None or transformation is not None or domain is not None:
			raise ExtractionError("invalid query: event-origin selectors cannot include origin or signal selectors")
		if type(event_ordinal) is not int:
			raise ExtractionError("invalid query: event-origins requires an integer event ordinal")
		annotations = _family_annotations(manifest["fixture"]["id"], common["fixture"]["variant"], common)
		if event_ordinal not in {item["scheduledEventOrdinal"] for item in annotations}:
			raise ExtractionError("invalid query: event ordinal is not a frozen event annotation")
		last_session = len(common["source"]["scheduledSessions"]) - 1
		minimum_offset = -event_ordinal
		maximum_offset = last_session - event_ordinal
		for bound in (relative_start, relative_end):
			if bound is not None and (type(bound) is not int or not minimum_offset <= bound <= maximum_offset):
				raise ExtractionError("invalid query: event-relative bound is outside the frozen schedule")
		if relative_start is not None and relative_end is not None and relative_start > relative_end:
			raise ExtractionError("invalid query: event-relative start exceeds event-relative end")
		return
	if mode not in series_modes:
		raise ExtractionError("invalid query: unsupported evidence mode")
	if event_ordinal is not None or relative_start is not None or relative_end is not None:
		raise ExtractionError("invalid query: event selectors are only valid for event-origins mode")
	if type(origin) is not int or not 0 <= origin < len(manifest["candidates"]):
		raise ExtractionError("invalid query: origin schedule ordinal is outside the accepted manifest")
	if window is not None and window not in WINDOW_IDS:
		raise ExtractionError("invalid query: unknown training-window identifier")
	if transformation is not None and transformation not in TRANSFORMATION_IDS:
		raise ExtractionError("invalid query: unknown transformation identifier")
	if mode == "common-coordinate-operands":
		if window not in ("W01", "W03", "W04"):
			raise ExtractionError("invalid query: C03 alternate window must be W01, W03, or W04; W02 is the reference")
		if transformation not in TRANSFORMATION_IDS:
			raise ExtractionError("invalid query: C03 requires an accepted transformation identifier")
		if domain not in C03_DOMAINS:
			raise ExtractionError("invalid query: unknown C03 comparison domain")
	elif domain is not None:
		raise ExtractionError("invalid query: comparison domain is only valid for common-coordinate evidence")


def query_evidence(artifact_root, ledger_path, fixture_id, variant_id, mode, origin=None,
		window=None, transformation=None, domain=None, event_ordinal=None,
		relative_start=None, relative_end=None):
	entry, bundle, manifest, common, diagnostics = _load_query_input(
		artifact_root, ledger_path, fixture_id, variant_id)
	_validate_query_parameters(mode, origin, manifest, common, window, transformation, domain,
		event_ordinal, relative_start, relative_end)
	if mode == "event-origins":
		selected = _event_relative_origins(manifest["candidates"], common["source"]["scheduledSessions"],
			event_ordinal, relative_start, relative_end)
		return {"fixtureId": fixture_id, "variantId": variant_id,
			"manifestIdentity": manifest["manifestIdentity"], "eventOrdinal": event_ordinal,
			"originSequence": selected}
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
			execution if mode == "common-coordinate-operands" else None,
			preflight if mode == "common-coordinate-operands" else None)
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
	verify_parser = subparsers.add_parser("verify", help="read-only verify a previously published extraction")
	for option in (verify_parser,):
		option.add_argument("--source", type=Path, required=True)
		option.add_argument("--preflight", type=Path, required=True)
		option.add_argument("--artifact-root", type=Path, required=True)
		option.add_argument("--ledger", type=Path, required=True)
		option.add_argument("--output", type=Path, required=True)
		option.add_argument("--compact-manifest", type=Path)
	derive_parser = subparsers.add_parser("derive-c03-agreement",
		help="derive separate C03 predicate summaries from accepted segmented evidence")
	derive_parser.add_argument("--source", type=Path, required=True)
	derive_parser.add_argument("--preflight", type=Path, required=True)
	derive_parser.add_argument("--artifact-root", type=Path, required=True)
	derive_parser.add_argument("--ledger", type=Path, required=True)
	derive_parser.add_argument("--original-output", type=Path, required=True)
	derive_parser.add_argument("--output", type=Path, required=True)
	derive_parser.add_argument("--experiment", action="append", help="optional FixtureId:variant selector; repeatable")
	verify_c03_parser = subparsers.add_parser("verify-c03-agreement",
		help="read-only verify C03 evidence; accepted-complete is the default binding")
	verify_c03_parser.add_argument("--source", type=Path, required=True)
	verify_c03_parser.add_argument("--preflight", type=Path, required=True)
	verify_c03_parser.add_argument("--artifact-root", type=Path, required=True)
	verify_c03_parser.add_argument("--ledger", type=Path, required=True)
	verify_c03_parser.add_argument("--original-output", type=Path, required=True)
	verify_c03_parser.add_argument("--output", type=Path, required=True)
	verify_c03_parser.add_argument("--verification-mode", choices=("accepted-complete", "internal-consistency"),
		default="accepted-complete")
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
			result = {"extractionIdentity": result["extractionIdentity"],
				"publishedOutput": str(args.output), "rowCounts": result["report"]["datasetRowCounts"],
				"resources": result["report"]["resourceObservations"]}
		elif args.command == "verify":
			result = verify_derived_evidence(args.output, args.source, args.preflight,
				args.artifact_root, args.ledger, args.compact_manifest)
		elif args.command == "derive-c03-agreement":
			result = _derive_c03_agreement_evidence(args.output, args.original_output,
				args.source, args.preflight, args.artifact_root, args.ledger, args.experiment)
		elif args.command == "verify-c03-agreement":
			result = verify_c03_agreement_evidence(args.output, args.original_output,
				args.source, args.preflight, args.artifact_root, args.ledger, args.verification_mode)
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