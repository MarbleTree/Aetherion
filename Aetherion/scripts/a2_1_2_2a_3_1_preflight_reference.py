#!/usr/bin/env python3
"""Independently verify bounded long-history preflight evidence segments.

This reference uses the accepted CF1 semantic/identity functions and the separate
long-history source oracle. It retains one origin payload at a time; it does not
join expanded origin payloads into a complete JSON document. The common imported
source and compact verifier counters remain resident. This is a logical evidence
bound, not a total-process-memory guarantee.
"""

from __future__ import annotations

import argparse
import gzip
import hashlib
import json
import re
import sys
from datetime import date, datetime, time, timedelta, timezone
from decimal import Decimal
from functools import lru_cache
from pathlib import Path
from typing import Any

import a2_1_2_2a_3_0_populated_reference as cf1
import a2_1_2_2a_3_1_fixture_source as source_oracle

SCHEMA = "aetherion.a2.long-history-preflight-manifest.v1"
SEGMENT_SCHEMA = "aetherion.a2.long-history-preflight-origin-segment.v1"
MAX_COMPRESSED_BYTES = 32 * 1024 * 1024
MAX_EXPANDED_BYTES = 128 * 1024 * 1024
WINDOWS = (("W01", 63), ("W02", 126), ("W03", 252), ("W04", None))
TRANSFORMATIONS = (("E01", "Identity", None, 0), ("E02", "TrailingSimpleMovingAverage", 2, 1),
	("E03", "TrailingSimpleMovingAverage", 3, 2), ("E04", "TrailingSimpleMovingAverage", 5, 4))
RETENTION_FIELDS = (
	"candidateRecords", "configurationRecords", "fittingSnapshots", "fittingMappingValueEntries",
	"warmupMappingValueEntries", "originPopulationRecords", "expectedSupportStates",
	"fittingSnapshotReferences", "fittingDecimalValueEntries", "fittingSourceMappingReferences",
	"warmupDecimalValueEntries", "warmupSourceMappingReferences", "prospectiveTargetMappingReferences",
	"expectedSupportPointObjects", "expectedSupportKeyReferences", "expectedSupportOperandOccurrences",
	"expectedSupportSourceMappingReferences", "expectedSupportConfigurationIndexReferences",
	"diagnosticReferenceOccurrences", "warningReferenceOccurrences", "temporaryPreparationMappingValueEntries",
	"temporaryPreparationDecimalValueEntries", "temporaryPreparationSourceMappingReferences",
	"temporarySupportIndexOperandOccurrences", "peakTemporarySupportIndexOperandEntries",
)


class PreflightEvidenceError(ValueError):
	"""Raised when a preflight manifest or origin segment is inconsistent."""


def fail(message: str) -> None:
	raise PreflightEvidenceError(message)


def _reject_duplicate_keys(pairs):
	result = {}
	for key, value in pairs:
		if key in result:
			fail("duplicate JSON object key")
		result[key] = value
	return result


def _reject_constant(value: str):
	fail("non-standard JSON constant: " + value)


def _read_json(path: Path, maximum: int) -> dict[str, Any]:
	if path.stat().st_size > maximum:
		fail("JSON evidence exceeds its byte limit")
	try:
		value = json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=_reject_duplicate_keys,
			parse_constant=_reject_constant)
	except (UnicodeError, json.JSONDecodeError) as error:
		raise PreflightEvidenceError("evidence is not strict UTF-8 JSON") from error
	if not isinstance(value, dict):
		fail("evidence root must be an object")
	return value


def _read_segment(path: Path, descriptor: dict[str, Any]) -> dict[str, Any]:
	compressed_size = path.stat().st_size
	if compressed_size > MAX_COMPRESSED_BYTES:
		fail("compressed origin segment exceeds 32 MiB")
	if compressed_size != descriptor["compressedBytes"]:
		fail("compressed segment byte count differs from manifest")
	chunks = []
	expanded_size = 0
	try:
		with path.open("rb") as raw, gzip.GzipFile(fileobj=raw, mode="rb") as stream:
			while True:
				chunk = stream.read(64 * 1024)
				if not chunk:
					break
				expanded_size += len(chunk)
				if expanded_size > MAX_EXPANDED_BYTES:
					fail("expanded origin segment exceeds 128 MiB")
				chunks.append(chunk)
	except (EOFError, OSError, gzip.BadGzipFile) as error:
		raise PreflightEvidenceError("truncated or invalid gzip origin segment") from error
	payload = b"".join(chunks)
	if len(payload) != descriptor["expandedBytes"]:
		fail("expanded segment byte count differs from manifest")
	if hashlib.sha256(raw_payload := payload).hexdigest() != descriptor["sha256"]:
		fail("origin segment digest mismatch")
	try:
		value = json.loads(raw_payload.decode("utf-8", errors="strict"),
			object_pairs_hook=_reject_duplicate_keys, parse_constant=_reject_constant)
	except (UnicodeError, json.JSONDecodeError) as error:
		raise PreflightEvidenceError("origin segment is not strict UTF-8 JSON") from error
	if not isinstance(value, dict):
		fail("origin segment root must be an object")
	return value


def _utc(value: str | None) -> datetime | None:
	if value is None:
		return None
	parsed = datetime.fromisoformat(value.replace("Z", "+00:00"))
	if parsed.tzinfo is None:
		fail("availability timestamp must include a timezone")
	return parsed.astimezone(timezone.utc)


def _expected_candidates() -> list[int]:
	return [62 + 21 * index for index in range(22)] + [511]


@lru_cache(maxsize=15)
def _expected_fixture_values(fixture_id: str) -> tuple[Decimal, ...]:
	return tuple(source_oracle.generate_values(fixture_id))


def _expected_retention(candidate_count: int, resources: dict[str, Any]) -> dict[str, int]:
	expanding_max = resources["maximumExpandingFittingObservations"]
	fit = candidate_count * (63 + 126 + 252 + expanding_max)
	warm = candidate_count * 21
	support = candidate_count * (34_856 + 24 * expanding_max)
	prep = candidate_count * (4 * (63 + 126 + 252 + expanding_max) + 21)
	return {
		"candidateRecords": candidate_count,
		"configurationRecords": candidate_count * 16,
		"fittingSnapshots": candidate_count * 4,
		"fittingMappingValueEntries": fit,
		"warmupMappingValueEntries": warm,
		"originPopulationRecords": candidate_count * 57,
		"expectedSupportStates": candidate_count * 88,
		"fittingSnapshotReferences": candidate_count * 16,
		"fittingDecimalValueEntries": fit,
		"fittingSourceMappingReferences": fit,
		"warmupDecimalValueEntries": warm,
		"warmupSourceMappingReferences": warm,
		"prospectiveTargetMappingReferences": candidate_count * 20,
		"expectedSupportPointObjects": support,
		"expectedSupportKeyReferences": support,
		"expectedSupportOperandOccurrences": support,
		"expectedSupportSourceMappingReferences": support,
		"expectedSupportConfigurationIndexReferences": support,
		"diagnosticReferenceOccurrences": resources["maximumDiagnosticReferenceOccurrences"],
		"warningReferenceOccurrences": resources["maximumWarningReferenceOccurrences"],
		"temporaryPreparationMappingValueEntries": prep,
		"temporaryPreparationDecimalValueEntries": prep,
		"temporaryPreparationSourceMappingReferences": prep,
		"temporarySupportIndexOperandOccurrences": resources["maximumExpectedSupportOperandOccurrences"],
		"peakTemporarySupportIndexOperandEntries": 0,
	}


def _candidate_identity_document(candidate: dict[str, Any]) -> dict[str, Any]:
	generated_supports = cf1.generate_expected_support_membership(candidate)
	if len(generated_supports) != len(candidate["expectedSupports"]):
		fail("expected support count differs during independent preflight identity reconstruction")
	cells = []
	for cell in candidate["configurations"]:
		fitting = cell["fittingSupport"]
		warmup = cell["warmupSupport"]
		diagnostics = cell["diagnosticCodes"]
		warnings = cell["warningCodes"]
		if len(diagnostics) >= 64 or len(warnings) >= 64:
			fail("preflight diagnostic truncation cannot be independently inferred")
		cells.append({
			"configuration": cell["configuration"]["combinedConfigurationIdentity"],
			"status": cell["eligibilityStatus"],
			"preparationStatus": cell["preparationStatusCode"],
			"exclusion": cell["exclusionReasonCode"],
			"admittedCount": cell["admittedFittingObservationCount"],
			"fittingSupportIdentity": fitting["fittingSupportIdentity"] if fitting is not None else None,
			"warmupSupportIdentity": warmup["warmupSupportIdentity"] if warmup is not None else None,
			"expectedOutputLength": cell["expectedOutputLength"],
			"omittedPrefix": cell["expectedOmittedPrefix"],
			"diagnosticsTruncated": cell["diagnosticCodesTruncated"],
			"warningsTruncated": cell["warningCodesTruncated"],
			"diagnostics": diagnostics,
			"warnings": warnings,
		})
	return {
		"ordinal": candidate["origin"]["scheduleOrdinal"],
		"date": candidate["origin"]["sessionDate"],
		"cutoffUtc": cf1.canonical_utc(candidate["informationCutoffUtc"]),
		"cells": cells,
		"populations": [{"key": item["populationKey"], "eligible": item["eligible"]}
			for item in candidate["populations"]],
		"expectedSupports": [
			{"key": actual["supportKey"], "identity": cf1.reference_expected_support_identity(generated)}
			for actual, generated in zip(candidate["expectedSupports"], generated_supports)
		],
	}


def _streamed_preflight_identity(specification_identity: str, candidate_docs, expected: dict[str, Any], actual: dict[str, Any]) -> str:
	schema = "aetherion.a2.window-sensitivity-preflight.v1"
	encoded = lambda value: cf1.canonical_json(value).encode("utf-8", errors="strict")
	digest = hashlib.sha256()
	digest.update(b'{"schema":')
	digest.update(encoded(schema))
	digest.update(b',"specificationIdentity":')
	digest.update(encoded(specification_identity))
	digest.update(b',"candidates":[')
	first = True
	for candidate_doc in candidate_docs:
		if not first:
			digest.update(b",")
		first = False
		digest.update(encoded(candidate_doc))
	digest.update(b'],"expectedRetention":')
	digest.update(encoded({field: expected[field] for field in RETENTION_FIELDS if field != "peakTemporarySupportIndexOperandEntries"}))
	digest.update(b',"actualRetention":')
	digest.update(encoded({field: actual[field] for field in RETENTION_FIELDS if field != "peakTemporarySupportIndexOperandEntries"}))
	digest.update(b"}")
	return schema + ":" + digest.hexdigest()


def _row_matches_mapping(row: dict[str, Any], mapping: dict[str, Any], coordinate: int) -> bool:
	return (
		mapping["numericalCoordinate"] == coordinate
		and mapping["sourceRowNumber"] == row["sourceRowNumber"]
		and mapping["sessionDate"] == row["sessionDate"]
		and _utc(mapping["availableAtUtc"]) == _utc(row["availableAtUtc"])
		and mapping["providerRevisionIdentifier"] == row["providerRevisionId"]
		and mapping["availabilityEvidence"] == "AvailableByCutoff"
	)


def _verify_candidate_source(candidate: dict[str, Any], source: dict[str, Any], sessions: list[str], source_ordinal: int) -> None:
	origin = candidate["origin"]
	if origin["sessionDate"] != sessions[source_ordinal]:
		fail("candidate date does not map to the frozen scheduled ordinal")
	cutoff = _utc(candidate["informationCutoffUtc"])
	if cutoff != datetime.combine(date.fromisoformat(origin["sessionDate"]), time(22), tzinfo=timezone.utc):
		fail("strict candidate cutoff differs from 22:00:00Z on its source session")
	admitted = []
	for row in source["observations"]:
		if row["sessionDate"] <= origin["sessionDate"] and _utc(row["availableAtUtc"]) <= cutoff:
			admitted.append(row)
	if not admitted or admitted[-1]["sessionDate"] != origin["sessionDate"]:
		fail("candidate origin is absent from strict-cutoff source admission")
	if len(candidate["configurations"]) != 16:
		fail("candidate does not contain all 16 ordered configurations")
	for config_index, cell in enumerate(candidate["configurations"]):
		window_index, transform_index = divmod(config_index, 4)
		window_id, rolling_count = WINDOWS[window_index]
		transform_id, transform_method, transform_window, warmup_count = TRANSFORMATIONS[transform_index]
		configuration = cell["configuration"]
		window = configuration["window"]
		transformation = configuration["transformation"]
		if (window["identifier"] != window_id
				or window["policy"] != ("ExpandingHistory" if rolling_count is None else "RollingObservationCount")
				or window["fittingCount"] != rolling_count
				or configuration["experimentIdentifier"] != transform_id
				or transformation["method"] != transform_method
				or transformation["windowSize"] != transform_window):
			fail("configuration order or fixed matrix differs from the accepted 4x4 inventory")
		if rolling_count is None:
			eligible = len(admitted) >= 256
			fitting_rows = admitted if eligible else []
			warmup_rows = []
			omitted_prefix = warmup_count
		else:
			eligible = len(admitted) >= rolling_count + warmup_count
			fitting_rows = admitted[-rolling_count:] if eligible else []
			warmup_rows = admitted[-(rolling_count + warmup_count):-rolling_count] if eligible and warmup_count else []
			omitted_prefix = 0
		if (cell["eligibilityStatus"] == "Eligible") != eligible:
			fail("configuration eligibility differs from independently admitted source count")
		if cell["admittedFittingObservationCount"] != (len(admitted) if rolling_count is None or not eligible else rolling_count):
			fail("admitted fitting observation count differs from independently reconstructed count")
		if not eligible:
			if cell["fittingSupport"] is not None or cell["warmupSupport"] is not None:
				fail("ineligible configuration retained fitting or warm-up support")
			continue
		support = cell["fittingSupport"]
		warmup = cell["warmupSupport"]
		if support is None or warmup is None:
			fail("eligible configuration omitted fitting or warm-up evidence")
		if len(support["fittingValues"]) != len(fitting_rows) or cell["expectedOutputLength"] != len(fitting_rows) - omitted_prefix or cell["expectedOmittedPrefix"] != omitted_prefix:
			fail("fitting length or expanding omitted-prefix metadata differs")
		for index, (row, value, mapping) in enumerate(zip(fitting_rows, support["fittingValues"], support["fittingMappings"])):
			if Decimal(value) != Decimal(row["adjustedClose"]):
				fail("fitting source decimal differs from imported authoritative value")
			if not _row_matches_mapping(row, mapping, index):
				fail("fitting source mapping differs from imported authoritative row")
		if len(warmup["values"]) != len(warmup_rows):
			fail("warm-up length differs from the exact required preceding support")
		for index, (row, value, mapping) in enumerate(zip(warmup_rows, warmup["values"], warmup["mappings"])):
			if Decimal(value) != Decimal(row["adjustedClose"]) or not _row_matches_mapping(row, mapping, index - len(warmup_rows)):
				fail("warm-up values or mapping differ from exact preceding source rows")
		if cf1.reference_fitting_support_identity(cell) != support["fittingSupportIdentity"]:
			fail("fitting-support identity differs from independent CF1 reconstruction")
		if warmup["fittingSupportIdentity"] != support["fittingSupportIdentity"] or cf1.reference_warmup_support_identity(
			support["fittingSupportIdentity"], warmup) != warmup["warmupSupportIdentity"]:
			fail("warm-up identity differs from independent CF1 reconstruction")
		targets = support["targets"]
		if len(targets) != 5 or [item["targetSession"] for item in targets] != sessions[source_ordinal + 1:source_ordinal + 6]:
			fail("prospective targets differ from the five scheduled sessions after the origin")

def _validate_candidate_populations(candidate: dict[str, Any], specification_identity: str) -> None:
	definitions = cf1.accepted_population_definitions()
	eligibility = [cell["eligibilityStatus"] == "Eligible" for cell in candidate["configurations"]]
	populations = candidate["populations"]
	if len(populations) != len(definitions):
		fail("candidate population inventory differs from the accepted 57-key population set")
	for (key, required_indexes), population in zip(definitions, populations):
		eligible = all(eligibility[index] for index in required_indexes)
		if population["populationKey"] != key or population["eligible"] != eligible:
			fail("candidate population eligibility differs from its required configuration membership")
		identity = cf1.reference_population_identity(specification_identity,
			candidate["origin"]["scheduleOrdinal"], candidate["origin"]["sessionDate"], key, eligible)
		if population["populationIdentity"] != identity or population["realizedState"] != "NotEvaluated":
			fail("candidate population identity or pre-execution state differs from independent reference")


def _verify_source_manifest(source_dir: Path) -> tuple[dict[str, Any], list[str]]:
	source_oracle.verify_bundle(source_dir)
	manifest = json.loads((source_dir / source_oracle.MANIFEST_FILE).read_text(encoding="utf-8"))
	calendar = manifest["calendar"]
	first_date = date.fromisoformat(calendar["startOnOrAfter"])
	exceptional_closures = {date.fromisoformat(value) for value in calendar["exceptionalClosures"]}
	market_holidays = cf1.nyse_holidays(first_date.year, first_date.year + 2)
	reconstructed_dates = []
	current_date = first_date
	while len(reconstructed_dates) < calendar["scheduledSessionCount"]:
		if current_date.weekday() < 5 and current_date not in market_holidays and current_date not in exceptional_closures:
			reconstructed_dates.append(current_date.isoformat())
		current_date += timedelta(days=1)
	dates = source_oracle.generate_session_dates()
	date_list_bytes = (source_dir / calendar["dateListFile"]).read_bytes()
	canonical_date_list = ("\n".join(reconstructed_dates) + "\n").encode("ascii")
	if (reconstructed_dates != dates or date_list_bytes != canonical_date_list
			or hashlib.sha256(date_list_bytes).hexdigest() != calendar["dateListSha256"]):
		fail("accepted CF1 calendar reconstruction differs from the frozen canonical date list")
	if len(dates) != 517 or dates[180] != "2022-09-21" or dates[249] != "2022-12-29" or dates[251] != "2023-01-03" or dates[272] != "2023-02-02" or dates[511:] != ["2024-01-18", "2024-01-19", "2024-01-22", "2024-01-23", "2024-01-24", "2024-01-25"]:
		fail("independent calendar reconstruction or frozen session anchors differ")
	return manifest, dates


def _verify_one_variant(directory: Path, source_dir: Path, source_manifest: dict[str, Any], sessions: list[str]) -> dict[str, Any]:
	manifest = _read_json(directory / "manifest.json", MAX_EXPANDED_BYTES)
	if manifest.get("schema") != SCHEMA or manifest.get("schemaVersion") != 1:
		fail("unsupported long-history preflight manifest")
	fixture = manifest["fixture"]
	fixture_id, variant = fixture["id"], fixture["variant"]
	entry = next((item for item in source_manifest["sources"]
		if item["fixtureId"] == fixture_id and item["variantId"] == variant), None)
	if entry is None or fixture["csvSha256"] != entry["csvSha256"] or manifest["source"]["sourceChecksumSha256"] != entry["csvSha256"]:
		fail("production import source checksum differs from frozen source manifest")
	expected_observation_count = 511 if variant == "compressed-d180" else 512
	if manifest["source"]["observationCount"] != expected_observation_count:
		fail("production imported observation count differs from frozen variant")
	expected_source_rows = {item["scheduledOrdinal"]: item for item in entry["expectedSourceRowMapping"]}
	date_to_ordinal = {session_date: ordinal for ordinal, session_date in enumerate(sessions)}
	observed_source = manifest["source"]["observations"]
	if len(observed_source) != manifest["source"]["observationCount"]:
		fail("imported observation array count differs from source metadata")
	for row in observed_source:
		ordinal = date_to_ordinal.get(row["sessionDate"])
		if ordinal is None:
			fail("imported source observation date is not a frozen scheduled session")
		mapping = expected_source_rows[ordinal]
		if (mapping["expectedPhysicalSourceRow"] != row["sourceRowNumber"]
				or mapping["sessionDate"] != row["sessionDate"]
				or row["providerRevisionId"] != f"aetherion.synthetic.long-window.v1:{ordinal:04d}"):
			fail("authoritative imported row/date/revision mapping differs from the frozen source contract")
		expected_availability = ("2023-01-03T23:00:00Z" if variant == "delayed-d249" and ordinal == 249
			else row["sessionDate"] + "T22:00:00Z")
		if _utc(row["availableAtUtc"]) != _utc(expected_availability):
			fail("authoritative imported availability differs from the frozen source contract")
		expected_value = _expected_fixture_values(fixture_id)[ordinal]
		if Decimal(row["adjustedClose"]) != expected_value or Decimal(row["close"]) != expected_value:
			fail("production imported decimal value differs from independent fixture formula reconstruction")
	import_digest = hashlib.sha256(fixture_id.encode("ascii") + b":" + variant.encode("ascii")).digest()[:16].hex()
	if manifest["source"]["importId"] != "import-" + import_digest:
		fail("production import identity differs from deterministic preparation identifier")
	if not re.fullmatch(r"aetherion\.a1\.historical-import\.v1:[0-9a-f]{64}", manifest["source"]["sourceFingerprint"]):
		fail("authoritative imported dataset fingerprint is malformed")
	if manifest["source"]["calendarIdentifier"] != "us-equity" or manifest["source"]["calendarVersion"] != "1.0" or manifest["source"]["exceptionalClosures"] != ["2023-04-03"]:
		fail("production import calendar differs from accepted frozen calendar")
	if manifest["fixture"]["scheduledOrdinals"] != _expected_candidates():
		fail("frozen candidate schedule does not contain the accepted 23 ordered source ordinals")
	if manifest["segmentOrder"] != [f"origin-{index:02d}.json.gz" for index in range(23)]:
		fail("origin segments are missing, duplicated, reordered, or unexpected")
	if len(manifest["segmentInventory"]) != 23:
		fail("origin segment inventory does not contain exactly 23 entries")
	segment_files = sorted(path.name for path in directory.glob("origin-*.json.gz"))
	if segment_files != manifest["segmentOrder"]:
		fail("on-disk origin segment set differs from ordered manifest inventory")
	manifest_digest = hashlib.sha256((directory / "manifest.json").read_bytes()).hexdigest()
	if (directory / "manifest.sha256").read_text(encoding="ascii").strip() != manifest_digest:
		fail("manifest sidecar SHA-256 differs")

	preflight = manifest["preflight"]
	if preflight["status"] != "Completed" or preflight["diagnosticCodes"]:
		fail("authoritative preflight did not complete successfully")
	if preflight["specificationIdentity"] != preflight["specification"]["specificationIdentity"]:
		fail("manifest specification identity does not match resolved specification")
	if len(manifest["source"]["scheduledSessions"]) != 517 or [item["sessionDate"] for item in manifest["source"]["scheduledSessions"]] != sessions:
		fail("production imported calendar session list differs from independent calendar")
	request = manifest["specificationRequest"]
	schedule = request["originSchedule"]
	if (schedule["startDateInclusive"] != sessions[62] or schedule["endDateInclusive"] != sessions[511]
			or schedule["sourceHistoryEndInclusive"] != sessions[511]
			or schedule["scheduledSessionStride"] != 21 or not schedule["includeTerminalScheduledOrigin"]):
		fail("resolved request does not bind the frozen start/end/stride/terminal schedule")
	resources = preflight["specification"]["resourcePolicy"]
	if resources != request["resourcePolicy"]:
		fail("effective resource policy differs from the resolved specification request")
	accepted_resource_ceilings = {
		"maximumCandidateOrigins": 256,
		"maximumExpandingFittingObservations": 600,
		"maximumConfigurationRecords": 4_096,
		"maximumFittingSnapshots": 1_024,
		"maximumFittingMappingValueEntries": 266_496,
		"maximumWarmupMappingValueEntries": 5_376,
		"maximumOriginPopulationRecords": 14_592,
		"maximumExpectedSupportStates": 22_528,
		"maximumExpectedSupportOperandOccurrences": 12_609_536,
		"maximumDiagnosticReferenceOccurrences": 100_000,
		"maximumWarningReferenceOccurrences": 1_000_000,
		"maximumTemporaryPreparationMappingValueEntries": 1_071_360,
		"maximumScheduledSessions": 25_000,
		"maximumCalendarDateTraversal": 36_600,
		"maximumPreparedObservations": 100_000,
	}
	if resources != accepted_resource_ceilings:
		fail("effective resource policy differs from the accepted production ceilings")
	if manifest["expectedExperimentInventory"] != {
		"candidateCount": 23, "configurationsPerCandidate": 16, "expectedSupportsPerCandidate": 88,
		"populationsPerCandidate": 57, "experimentWideAggregateCount": 1_872,
	}:
		fail("preflight manifest inventory differs from the accepted scientific inventory")

	first_segment = _read_segment(directory / manifest["segmentInventory"][0]["file"], manifest["segmentInventory"][0])
	if first_segment.get("schema") != SEGMENT_SCHEMA or first_segment.get("schemaVersion") != 1:
		fail("unsupported origin segment schema")
	first_candidate = first_segment["candidate"]
	population_keys = [item["populationKey"] for item in first_candidate["populations"]]
	light_candidates = [{"origin": {"scheduleOrdinal": item["candidateScheduleOrdinal"], "sessionDate": item["sessionDate"]},
		"populations": first_candidate["populations"]} for item in manifest["segmentInventory"]]
	specification_evidence = {
		"fixture": manifest["fixture"],
		"specificationRequest": request,
		"preflight": {"specification": preflight["specification"], "candidates": light_candidates},
	}
	if cf1.reference_specification_identity(specification_evidence) != preflight["specificationIdentity"]:
		fail("specification identity differs from independent CF1 semantic reconstruction")
	if population_keys != [key for key, _ in cf1.accepted_population_definitions()]:
		fail("population inventory order differs from accepted CF1 reference")
	del first_segment, first_candidate

	expected_retention = _expected_retention(23, resources)
	if preflight["expectedRetentionCounts"] != expected_retention:
		fail("expected preflight resource-count ceilings differ from independent formula")
	counts = {field: 0 for field in RETENTION_FIELDS}
	counts["candidateRecords"] = 23
	counts["configurationRecords"] = 23 * 16
	preflight_hash = hashlib.sha256()
	preflight_hash.update(b'{"schema":')
	preflight_hash.update(cf1.canonical_json("aetherion.a2.window-sensitivity-preflight.v1").encode("utf-8"))
	preflight_hash.update(b',"specificationIdentity":')
	preflight_hash.update(cf1.canonical_json(preflight["specificationIdentity"]).encode("utf-8"))
	preflight_hash.update(b',"candidates":[')
	candidate_report = []
	segment_report = []
	max_expanded_segment = 0
	max_compressed_segment = 0
	max_expanding_observations = 0
	for index, descriptor in enumerate(manifest["segmentInventory"]):
		if descriptor["segmentIndex"] != index or descriptor["sourceScheduledOrdinal"] != _expected_candidates()[index] or descriptor["candidateScheduleOrdinal"] != index:
			fail("candidate order or source ordinal differs from the frozen schedule")
		segment = _read_segment(directory / descriptor["file"], descriptor)
		segment_report.append({
			"segmentIndex": descriptor["segmentIndex"],
			"sourceScheduledOrdinal": descriptor["sourceScheduledOrdinal"],
			"candidateScheduleOrdinal": descriptor["candidateScheduleOrdinal"],
			"sessionDate": descriptor["sessionDate"],
			"file": descriptor["file"],
			"expandedBytes": descriptor["expandedBytes"],
			"compressedBytes": descriptor["compressedBytes"],
			"expandedSha256": descriptor["sha256"],
		})
		max_expanded_segment = max(max_expanded_segment, descriptor["expandedBytes"])
		max_compressed_segment = max(max_compressed_segment, descriptor["compressedBytes"])
		candidate = segment["candidate"]
		if segment.get("segmentIndex") != index or segment.get("sourceScheduledOrdinal") != descriptor["sourceScheduledOrdinal"]:
			fail("segment header is associated with the wrong candidate")
		if candidate["origin"]["scheduleOrdinal"] != index or candidate["origin"]["sessionDate"] != sessions[descriptor["sourceScheduledOrdinal"]]:
			fail("candidate association differs from its authoritative scheduled origin")
		_verify_candidate_source(candidate, manifest["source"], sessions, descriptor["sourceScheduledOrdinal"])
		max_expanding_observations = max(max_expanding_observations, max([
			len(cell["fittingSupport"]["fittingValues"])
			for cell in candidate["configurations"]
			if cell["configuration"]["window"]["policy"] == "ExpandingHistory"
			and cell["fittingSupport"] is not None
		], default=0))
		_validate_candidate_populations(candidate, preflight["specificationIdentity"])
		generated_supports = cf1.verify_expected_support_membership(candidate)
		for actual_support, generated_support in zip(candidate["expectedSupports"], generated_supports):
			if cf1.reference_expected_support_identity(generated_support) != actual_support["expectedSupportIdentity"]:
				fail("expected support identity differs from independent CF1 semantic reconstruction")
		candidate_doc = _candidate_identity_document(candidate)
		if index:
			preflight_hash.update(b",")
		preflight_hash.update(cf1.canonical_json(candidate_doc).encode("utf-8", errors="strict"))
		candidate_report.append({
			"scheduledOrdinal": descriptor["sourceScheduledOrdinal"],
			"candidateScheduleOrdinal": index,
			"sessionDate": candidate["origin"]["sessionDate"],
			"informationCutoffUtc": cf1.canonical_utc(candidate["informationCutoffUtc"]),
			"eligibleConfigurations": [cell["configuration"]["windowIdentifier"] + "-" + cell["configuration"]["experimentIdentifier"]
				for cell in candidate["configurations"] if cell["eligibilityStatus"] == "Eligible"],
		})
		_candidate_resource_counts(candidate, descriptor["sourceScheduledOrdinal"], sessions, manifest["source"], counts)
	preflight_hash.update(b'],"expectedRetention":')
	preflight_hash.update(cf1.canonical_json({field: expected_retention[field] for field in RETENTION_FIELDS if field != "peakTemporarySupportIndexOperandEntries"}).encode("utf-8"))
	preflight_hash.update(b',"actualRetention":')
	preflight_hash.update(cf1.canonical_json({field: counts[field] for field in RETENTION_FIELDS if field != "peakTemporarySupportIndexOperandEntries"}).encode("utf-8"))
	preflight_hash.update(b"}")
	independent_preflight_identity = "aetherion.a2.window-sensitivity-preflight.v1:" + preflight_hash.hexdigest()
	if independent_preflight_identity != preflight["preflightIdentity"]:
		fail("complete preflight identity differs from incremental independent CF1 reconstruction")
	for field in RETENTION_FIELDS:
		if counts[field] != preflight["actualRetentionCounts"][field]:
			fail(f"actual resource count {field} differs from independent candidate/support reconstruction")
	if counts["expectedSupportOperandOccurrences"] + counts["temporarySupportIndexOperandOccurrences"] > resources["maximumExpectedSupportOperandOccurrences"]:
		fail("effective combined retained-plus-temporary support operand policy is exceeded")
	for count_key, limit_key in (
		("candidateRecords", "maximumCandidateOrigins"), ("configurationRecords", "maximumConfigurationRecords"),
		("fittingSnapshots", "maximumFittingSnapshots"), ("fittingMappingValueEntries", "maximumFittingMappingValueEntries"),
		("warmupMappingValueEntries", "maximumWarmupMappingValueEntries"), ("originPopulationRecords", "maximumOriginPopulationRecords"),
		("expectedSupportStates", "maximumExpectedSupportStates"),
		("temporaryPreparationMappingValueEntries", "maximumTemporaryPreparationMappingValueEntries"),
		("diagnosticReferenceOccurrences", "maximumDiagnosticReferenceOccurrences"),
		("warningReferenceOccurrences", "maximumWarningReferenceOccurrences"),
	):
		if counts[count_key] > resources[limit_key]:
			fail(f"effective resource policy admits {count_key} above {limit_key}")
	if len(manifest["source"]["observations"]) > resources["maximumPreparedObservations"]:
		fail("source observation count exceeds the effective prepared-observation limit")
	if max_expanding_observations > resources["maximumExpandingFittingObservations"]:
		fail("expanding support exceeds effective fitting-history ceiling")
	return {
		"fixtureId": fixture_id,
		"variantId": variant,
		"sourceCsvSha256": entry["csvSha256"],
		"sourceCsvBytes": entry["csvBytes"],
		"importId": manifest["source"]["importId"],
		"datasetFingerprint": manifest["source"]["sourceFingerprint"],
		"observationCount": manifest["source"]["observationCount"],
		"specificationIdentity": preflight["specificationIdentity"],
		"preflightIdentity": independent_preflight_identity,
		"candidateCount": len(candidate_report),
		"eligibleCellCount": sum(len(candidate["eligibleConfigurations"]) for candidate in candidate_report),
		"earlyCandidateCount": sum(candidate["scheduledOrdinal"] < 256 for candidate in candidate_report),
		"nominalCompleteMatrixCandidateCount": sum(candidate["scheduledOrdinal"] >= 256 for candidate in candidate_report),
		"maximumExpandedOriginSegmentBytes": max_expanded_segment,
		"maximumCompressedOriginSegmentBytes": max_compressed_segment,
		"actualRetentionCounts": counts,
		"candidates": candidate_report,
		"segments": segment_report,
	}


def _candidate_resource_counts(candidate, source_ordinal, sessions, source, counts):
	cells = candidate["configurations"]
	by_window = {}
	for index, cell in enumerate(cells):
		counts["diagnosticReferenceOccurrences"] += len(cell["diagnosticCodes"]) + len(cell["warningCodes"])
		counts["warningReferenceOccurrences"] += len(cell["warningCodes"])
		if cell["fittingSupport"] is None:
			continue
		window_index = index // 4
		support = cell["fittingSupport"]
		if window_index in by_window and by_window[window_index]["fittingSupportIdentity"] != support["fittingSupportIdentity"]:
			fail("same-window eligible cells do not share the accepted fitting support")
		by_window[window_index] = support
		counts["fittingSnapshotReferences"] += 1
		warmup_count = len(cell["warmupSupport"]["values"])
		counts["warmupMappingValueEntries"] += warmup_count
		counts["warmupDecimalValueEntries"] += warmup_count
		counts["warmupSourceMappingReferences"] += len(cell["warmupSupport"]["mappings"])
		if window_index < 3:
			prepared_count = len(support["fittingValues"]) + warmup_count
			counts["temporaryPreparationMappingValueEntries"] += prepared_count
			counts["temporaryPreparationDecimalValueEntries"] += prepared_count
			counts["temporaryPreparationSourceMappingReferences"] += len(support["fittingMappings"]) + len(cell["warmupSupport"]["mappings"])
	for window_index, (_, fitting_count) in enumerate(WINDOWS):
		if fitting_count is None:
			cutoff = datetime.combine(date.fromisoformat(sessions[source_ordinal]), time(22), tzinfo=timezone.utc)
			admitted_count = sum(1 for row in source["observations"]
				if row["sessionDate"] <= sessions[source_ordinal] and _utc(row["availableAtUtc"]) <= cutoff)
			counts["temporaryPreparationMappingValueEntries"] += 4 * admitted_count
			counts["temporaryPreparationDecimalValueEntries"] += 4 * admitted_count
			counts["temporaryPreparationSourceMappingReferences"] += 4 * admitted_count
	counts["fittingSnapshots"] += len(by_window)
	for support in by_window.values():
		count = len(support["fittingValues"])
		counts["fittingMappingValueEntries"] += count
		counts["fittingDecimalValueEntries"] += count
		counts["fittingSourceMappingReferences"] += len(support["fittingMappings"])
		counts["prospectiveTargetMappingReferences"] += len(support["targets"])
	counts["originPopulationRecords"] += len(candidate["populations"])
	counts["expectedSupportStates"] += len(candidate["expectedSupports"])
	counts["diagnosticReferenceOccurrences"] += len(candidate["exclusionReasonCodes"])
	for support in candidate["expectedSupports"]:
		keys = support["orderedKeys"]
		point_count = len(keys)
		operand_count = sum(len(key["orderedOperands"]) for key in keys)
		counts["expectedSupportPointObjects"] += point_count
		counts["expectedSupportKeyReferences"] += point_count
		counts["expectedSupportOperandOccurrences"] += operand_count
		counts["expectedSupportSourceMappingReferences"] += operand_count
		counts["expectedSupportConfigurationIndexReferences"] += operand_count
		width = 1 if support["domain"] in ("Levels", "EndpointAlignedResiduals") else 2 if support["domain"] == "FirstDifferences" else 3
		if all(cells[index]["eligibilityStatus"] == "Eligible" for index in support["configurationIndexes"]):
			retained_index_entries = 0
			for index in support["configurationIndexes"]:
				created_points = max(0, cells[index]["expectedOutputLength"] - width + 1)
				counts["temporarySupportIndexOperandOccurrences"] += created_points * width
				retained_index_entries += created_points * width
				counts["peakTemporarySupportIndexOperandEntries"] = max(
					counts["peakTemporarySupportIndexOperandEntries"], retained_index_entries)


def verify_preflight_directory(source_dir: Path, preflight_root: Path) -> dict[str, Any]:
	source_manifest, sessions = _verify_source_manifest(source_dir)
	expected_dirs = {f"L{fixture:02d}-{variant}" for fixture in range(1, 16)
		for variant in source_oracle.VARIANTS}
	actual_dirs = {path.name for path in preflight_root.iterdir() if path.is_dir()}
	if actual_dirs != expected_dirs:
		fail(f"preflight fixture directory inventory differs; missing={sorted(expected_dirs - actual_dirs)}, extra={sorted(actual_dirs - expected_dirs)}")
	results = []
	for name in sorted(expected_dirs):
		results.append(_verify_one_variant(preflight_root / name, source_dir, source_manifest, sessions))
	return {
		"schema": "aetherion.a2.long-history-preparation-validation-report.v1",
		"sourceManifestSchema": source_manifest["schema"],
		"calendarSha256": source_manifest["calendar"]["dateListSha256"],
		"frozenCalendarDateCount": source_manifest["calendar"]["scheduledSessionCount"],
		"calendarIndependentlyVerified": True,
		"calendarVerificationReference": "accepted CF1 nyse_holidays plus weekday and exceptional-closure rules",
		"variantCount": len(results),
		"fixtureCount": 15,
		"candidateCountPerVariant": 23,
		"numericalStudyExecuted": False,
		"results": results,
	}


def build_frozen_fixture_manifest(source_dir: Path, report: dict[str, Any]) -> dict[str, Any]:
	source_manifest_path = source_dir / source_oracle.MANIFEST_FILE
	source_manifest_bytes = source_manifest_path.read_bytes()
	source_manifest = json.loads(source_manifest_bytes.decode("utf-8"))
	entries = {(entry["fixtureId"], entry["variantId"]): entry for entry in source_manifest["sources"]}
	frozen_sources = []
	for result in report["results"]:
		entry = entries[(result["fixtureId"], result["variantId"])]
		frozen_sources.append({
			"fixtureId": result["fixtureId"],
			"variantId": result["variantId"],
			"csvFile": entry["csvFile"],
			"csvBytes": result["sourceCsvBytes"],
			"sourceCsvSha256": result["sourceCsvSha256"],
			"importId": result["importId"],
			"datasetFingerprint": result["datasetFingerprint"],
			"observationCount": result["observationCount"],
			"sourceHistoryOrdinalRange": [0, source_oracle.HISTORY_COUNT - 1],
			"calendar": source_manifest["calendar"],
			"sourceContract": source_manifest["sourceContract"],
			"fixtureFormula": source_manifest["fixtureFormula"],
			"omittedScheduledOrdinal": entry["omittedScheduledOrdinal"],
			"availabilityOverride": entry["availabilityOverride"],
			"expectedSourceRowMapping": entry["expectedSourceRowMapping"],
			"prospectiveTargetDates": entry["prospectiveTargetDates"],
			"specificationIdentity": result["specificationIdentity"],
			"preflightIdentity": result["preflightIdentity"],
			"actualRetentionCounts": result["actualRetentionCounts"],
			"candidates": result["candidates"],
			"originSegments": result["segments"],
		})
	return {
		"schema": "aetherion.a2.long-history-frozen-fixture-manifest.v1",
		"schemaVersion": 1,
		"generatorVersion": source_manifest["fixtureFormula"]["generatorVersion"],
		"sourceManifestSha256": hashlib.sha256(source_manifest_bytes).hexdigest(),
		"calendarDateListSha256": source_manifest["calendar"]["dateListSha256"],
		"sourceManifestFile": source_oracle.MANIFEST_FILE,
		"sourceEvidenceManifest": source_manifest,
		"numericalStudyExecuted": False,
		"sources": frozen_sources,
	}


def main(argv: list[str] | None = None) -> int:
	parser = argparse.ArgumentParser(description=__doc__)
	parser.add_argument("source_bundle", type=Path)
	parser.add_argument("preflight_directory", type=Path)
	parser.add_argument("--report", type=Path, help="write deterministic JSON verification report")
	parser.add_argument("--frozen-manifest", type=Path, help="write the versioned source/import/preflight fixture manifest")
	args = parser.parse_args(argv)
	report = verify_preflight_directory(args.source_bundle, args.preflight_directory)
	if args.report:
		args.report.parent.mkdir(parents=True, exist_ok=True)
		args.report.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
	if args.frozen_manifest:
		frozen = build_frozen_fixture_manifest(args.source_bundle, report)
		args.frozen_manifest.parent.mkdir(parents=True, exist_ok=True)
		args.frozen_manifest.write_text(json.dumps(frozen, ensure_ascii=False, indent=2, sort_keys=True) + "\n",
			encoding="utf-8", newline="\n")
	for result in report["results"]:
		print(f"{result['fixtureId']}/{result['variantId']}: candidates=23 eligibleCells={result['eligibleCellCount']} "
			f"specification={result['specificationIdentity']} preflight={result['preflightIdentity']} "
			f"supportOperands={result['actualRetentionCounts']['expectedSupportOperandOccurrences']} "
			f"temporarySupportOperands={result['actualRetentionCounts']['temporarySupportIndexOperandOccurrences']}")
	print(f"Independent preflight verification passed for {len(report['results'])} source variants; no numerical study executed.")
	return 0


if __name__ == "__main__":
	try:
		raise SystemExit(main())
	except (OSError, KeyError, TypeError, IndexError, PreflightEvidenceError, cf1.EvidenceError) as error:
		print(f"A2.1.2.2a.3.1 preflight verification failed: {error}", file=sys.stderr)
		raise SystemExit(1)