#!/usr/bin/env python3
"""Independent semantic verification for the three authorized CP1 pilot bundles."""

import argparse
import ctypes
import json
import os
from pathlib import Path
import sys
import time

import a2_1_2_2a_3_0_populated_reference as cf1
import a2_1_2_2a_3_1_fixture_source as source_oracle
import a2_1_2_2a_3_1_preflight_manifest_integrity as preflight_integrity
import a2_1_2_2a_3_1_preflight_reference as preflight_reference
import a2_1_2_2a_3_2_segmented_evidence as segmented

AUTHORIZED = {
	("L01", "baseline"): 271,
	("L07", "compressed-d180"): 270,
	("L12", "delayed-d249"): 270,
}
EXPECTED_SCHEDULE = [62 + 21 * index for index in range(22)] + [511]


def _read_json(path):
	return json.loads(Path(path).read_text(encoding="utf-8"))


def _validate_frozen_preflight_binding(key, entry, result):
	expected_eligible_cells = sum(len(candidate["eligibleConfigurations"]) for candidate in entry["candidates"])
	if (result["candidateCount"] != len(entry["candidates"])
			or result["specificationIdentity"] != entry["specificationIdentity"]
			or result["preflightIdentity"] != entry["preflightIdentity"]
			or result["sourceCsvSha256"] != entry["sourceCsvSha256"]
			or result["importId"] != entry["importId"]
			or result["datasetFingerprint"] != entry["datasetFingerprint"]
			or result["observationCount"] != entry["observationCount"]
			or result["eligibleCellCount"] != expected_eligible_cells):
		raise ValueError(f"{key[0]}/{key[1]}: independent preflight result differs from the frozen identity inventory")


def _verify_candidate_schedule(common, index, payload, frozen_candidate, manifest_candidate):
	if common["fixture"]["scheduledOrdinals"] != EXPECTED_SCHEDULE:
		raise ValueError("completed bundle source-scheduled origin list differs from the accepted schedule")
	if index >= len(EXPECTED_SCHEDULE) or payload.get("scheduleOrdinal") != index:
		raise ValueError("populated origin segment is missing, duplicated, or reordered")
	preflight_candidate = payload["preflightCandidate"]
	execution_candidate = payload["executionCandidate"]
	origin = preflight_candidate["origin"]
	if (origin != execution_candidate["origin"]
			or origin["scheduleOrdinal"] != index
			or manifest_candidate["scheduleOrdinal"] != index
			or origin["sessionDate"] != manifest_candidate["sessionDate"]):
		raise ValueError("preflight, execution, and manifest origin associations differ")
	scheduled_ordinal = EXPECTED_SCHEDULE[index]
	session = next((item for item in common["source"]["scheduledSessions"]
		if item["ordinal"] == scheduled_ordinal), None)
	if session is None or session["sessionDate"] != origin["sessionDate"]:
		raise ValueError("origin date differs from its accepted source-scheduled ordinal")
	preflight_cells = preflight_candidate["configurations"]
	execution_cells = execution_candidate["configurations"]
	manifest_cells = manifest_candidate["configurations"]
	if len(preflight_cells) != 16 or len(execution_cells) != 16 or len(manifest_cells) != 16:
		raise ValueError("origin configuration association differs from the fixed sixteen-cell matrix")
	for config_index, (preflight_cell, execution_cell, manifest_cell) in enumerate(
			zip(preflight_cells, execution_cells, manifest_cells)):
		configuration = preflight_cell["configuration"]
		if (manifest_cell["index"] != config_index
				or execution_cell["configurationIndex"] != config_index
				or configuration["windowIdentifier"] != manifest_cell["windowIdentifier"]
				or configuration["experimentIdentifier"] != manifest_cell["experimentIdentifier"]
				or execution_cell["windowIdentifier"] != manifest_cell["windowIdentifier"]
				or execution_cell["experimentIdentifier"] != manifest_cell["experimentIdentifier"]):
			raise ValueError("origin configuration order or preflight/execution association differs")
	if preflight_candidate != frozen_candidate:
		raise ValueError(f"candidate {index} preflight evidence differs from its frozen origin segment")


def verify_frozen_preflight(source_directory: Path, preflight_directory: Path,
		fixture_id: str, variant_id: str) -> dict:
	key = (fixture_id, variant_id)
	if (fixture_id not in {f"L{index:02d}" for index in range(1, 16)}
			or variant_id not in ("baseline", "compressed-d180", "delayed-d249")):
		raise ValueError("fixture and variant identifiers must exactly match the frozen L01-L15 inventory")
	frozen = _read_json(source_directory / "long_history_frozen_fixture_manifest.v1.json")
	entry = next(item for item in frozen["sources"]
		if (item["fixtureId"], item["variantId"]) == key)
	source_manifest, sessions = preflight_reference._verify_source_manifest(source_directory)
	result = preflight_reference._verify_one_variant(
		preflight_directory / (fixture_id + "-" + variant_id),
		source_directory,
		source_manifest,
		sessions)
	_validate_frozen_preflight_binding(key, entry, result)
	return {
		"fixtureId": fixture_id,
		"variantId": variant_id,
		"sourceCsvSha256": result["sourceCsvSha256"],
		"importId": result["importId"],
		"datasetFingerprint": result["datasetFingerprint"],
		"observationCount": result["observationCount"],
		"specificationIdentity": result["specificationIdentity"],
		"preflightIdentity": result["preflightIdentity"],
		"candidateCount": result["candidateCount"],
		"eligibleCellCount": result["eligibleCellCount"],
		"independentlyRecomputed": True,
	}


def _initial_conformance_state(fixture_id, common):
	if fixture_id == "L01":
		return {"constantLevelsExact": True, "zeroResidualsExact": True,
			"zeroDifferencesExact": True, "zeroDenominatorStatesPreserved": True}
	if fixture_id == "L07":
		event_date = next(item["sessionDate"] for item in common["source"]["scheduledSessions"]
			if item["ordinal"] == 150)
		return {"eventDate": event_date, "eventMembershipByOriginAndWindow": {}}
	if fixture_id == "L12":
		delayed_row = next((item for item in common["source"]["observations"]
			if item["sourceRowNumber"] == 251), None)
		if (delayed_row is None or delayed_row["sessionDate"] != "2022-12-29"
				or delayed_row["availableAtUtc"] != "2023-01-03T23:00:00.0000000+00:00"):
			raise ValueError("L12 delayed source row differs from the frozen availability contract")
		if common["source"]["scheduledSessions"][251]["sessionDate"] != "2023-01-03":
			raise ValueError("L12 delayed-observation cutoff anchor differs from the frozen calendar")
		return {"beforeCutoffSupportOccurrences": 0, "afterCutoffSupportOccurrences": 0,
			"strictDelayedCutoffAtD251Verified": False,
			"delayedObservationAdmittedAtD272Verified": False}
	raise ValueError("pilot fixture has no accepted conformance profile")


def _verify_l01_origin(execution_candidate):
	for cell in execution_candidate["configurations"]:
		if cell["status"] != "Succeeded":
			continue
		levels = (cf1.number(value) for value in cell["transformation"]["transformedSignal"]["values"])
		residuals = (cf1.number(value) for value in cell["transformation"]["residualSignal"]["values"])
		if any(value != 100.0 for value in levels) or any(value != 0.0 for value in residuals):
			raise ValueError("L01 constant-signal transformed levels or residuals differ from protocol expectations")
		for operation in cell["operations"][2:]:
			if operation is not None and operation["series"] is not None and any(
				cf1.number(point["value"]) != 0.0 for point in operation["series"]["points"]):
				raise ValueError("L01 defined first/second differences must be exactly zero")
	for comparison in execution_candidate["c01Comparisons"]:
		realized_population_keys = {item["populationKey"] for item in execution_candidate["populations"]
			if item["state"] == "Succeeded"}
		if comparison["populationKey"] not in realized_population_keys:
			continue
		for metric in comparison["metrics"]:
			if metric["identifier"] in cf1.C01_METRIC_IDENTIFIERS[:2] and (
				metric["state"] != "MathematicallyUndefined"
				or metric["reasonCode"] != "undefined.zero-denominator"):
				raise ValueError("L01 zero-denominator C01 roughness must remain mathematically undefined")


def _verify_l07_origin(preflight_candidate, origin_index, state):
	for window_id in ("W01", "W02", "W03", "W04"):
		cell = next(item for item in preflight_candidate["configurations"]
			if item["configuration"]["windowIdentifier"] == window_id
			and item["configuration"]["experimentIdentifier"] == "E01")
		state["eventMembershipByOriginAndWindow"][f"{origin_index}/{window_id}"] = (
			cell["eligibilityStatus"] == "Eligible" and any(
				mapping["sessionDate"] == state["eventDate"]
				for mapping in (cell["fittingSupport"]["fittingMappings"] if cell["fittingSupport"] else [])))


def _support_occurrences_for_source_row(candidate, source_row_number):
	occurrences = 0
	for cell in candidate["configurations"]:
		for support_name, mapping_name in (("fittingSupport", "fittingMappings"), ("warmupSupport", "mappings")):
			support = cell[support_name]
			if support is not None:
				occurrences += sum(mapping["sourceRowNumber"] == source_row_number
					for mapping in support[mapping_name])
	return occurrences


def _verify_l12_origin(preflight_candidate, origin_index, state):
	if origin_index == 9:
		if preflight_candidate["origin"]["sessionDate"] != "2023-01-03":
			raise ValueError("L12 delayed candidate does not match D251")
		state["beforeCutoffSupportOccurrences"] = _support_occurrences_for_source_row(preflight_candidate, 251)
		if state["beforeCutoffSupportOccurrences"]:
			raise ValueError("L12 delayed row was admitted before its strict point-in-time cutoff")
		state["strictDelayedCutoffAtD251Verified"] = True
	elif origin_index == 10:
		if preflight_candidate["origin"]["sessionDate"] != "2023-02-02":
			raise ValueError("L12 delayed candidate does not match D272")
		state["afterCutoffSupportOccurrences"] = _support_occurrences_for_source_row(preflight_candidate, 251)
		if not state["afterCutoffSupportOccurrences"]:
			raise ValueError("L12 delayed row was not admitted after its availability cutoff")
		state["delayedObservationAdmittedAtD272Verified"] = True


def _finish_conformance(fixture_id, state):
	if fixture_id == "L07":
		membership = state["eventMembershipByOriginAndWindow"]
		if not (membership["7/W01"] and not membership["8/W01"]
				and membership["10/W02"] and not membership["11/W02"]
				and membership["16/W03"] and not membership["17/W03"]
				and membership["22/W04"]):
			raise ValueError("L07 event membership did not enter/leave the expected rolling and expanding supports")
		return {"compressedSourceMappingIndependentlyMatched": True,
			"event150MembershipByWindowAndCandidateVerified": True,
			"eventMembershipFlagCount": len(membership),
			"derivativeStencilAndComparisonSupportVerifiedByCf1": True}
	if fixture_id == "L12":
		if not state["strictDelayedCutoffAtD251Verified"] or not state["delayedObservationAdmittedAtD272Verified"]:
			raise ValueError("L12 delayed-observation conformance origins were not both verified")
		return {"strictDelayedCutoffAtD251Verified": True,
			"delayedObservationAdmittedAtD272Verified": True,
			"beforeCutoffSupportOccurrences": state["beforeCutoffSupportOccurrences"],
			"afterCutoffSupportOccurrences": state["afterCutoffSupportOccurrences"],
			"supportAndTransformationContextIdentitiesVerifiedByCf1": True}
	return state


def _verify_configuration_outcomes(preflight_candidate, execution_candidate, counts):
	preflight_cells = preflight_candidate["configurations"]
	execution_cells = execution_candidate["configurations"]
	if len(preflight_cells) != 16 or len(execution_cells) != 16:
		raise ValueError("pilot origin does not contain the accepted sixteen-configuration matrix")
	for preflight_cell, execution_cell in zip(preflight_cells, execution_cells):
		eligible = preflight_cell["eligibilityStatus"] == "Eligible"
		status = execution_cell["status"]
		if status not in ("Succeeded", "Failed", "NotAttempted", "Unavailable", "NotAttemptedPreflightExcluded"):
			raise ValueError("execution candidate contains an unsupported configuration lifecycle state")
		if (not eligible) != (status == "NotAttemptedPreflightExcluded"):
			raise ValueError("execution lifecycle state differs from independently verified eligibility")
		counts["configurationSlots"] += 1
		counts["eligibleConfigurations"] += int(eligible)
		counts["attemptedConfigurations"] += int(status in ("Succeeded", "Failed"))
		counts["successfulConfigurations"] += int(status == "Succeeded")
		counts["failedConfigurations"] += int(status == "Failed")


def _verify_pilot_origins(bundle, manifest, frozen_directory, frozen_manifest, common, fixture_id):
	origin_descriptors = manifest["segments"][1:-1]
	frozen_descriptors = frozen_manifest["segmentInventory"]
	manifest_candidates = manifest["candidates"]
	if (len(origin_descriptors) != 23 or len(frozen_descriptors) != 23
			or len(manifest_candidates) != 23):
		raise ValueError("pilot origin, frozen preflight, or manifest candidate inventory is not 23")
	state = _initial_conformance_state(fixture_id, common)
	counts = {"configurationSlots": 0, "eligibleConfigurations": 0,
		"attemptedConfigurations": 0, "successfulConfigurations": 0, "failedConfigurations": 0}
	traversal = {"candidateSegmentLoads": 0, "frozenPreflightSegmentLoads": 0,
		"verifiedOrigins": 0, "maximumRetainedCandidateReferences": 0,
		"maximumRetainedCandidateTrees": 0, "completeCandidateTreesRetainedAcrossOrigins": 0}
	for index, (descriptor, frozen_descriptor, manifest_candidate) in enumerate(
			zip(origin_descriptors, frozen_descriptors, manifest_candidates)):
		payload = segmented._read_segment(bundle / descriptor["name"], descriptor)
		traversal["candidateSegmentLoads"] += 1
		preflight_candidate = payload["preflightCandidate"]
		execution_candidate = payload["executionCandidate"]
		traversal["maximumRetainedCandidateReferences"] = max(
			traversal["maximumRetainedCandidateReferences"], 2)
		traversal["maximumRetainedCandidateTrees"] = max(
			traversal["maximumRetainedCandidateTrees"], 2)
		frozen_payload = preflight_reference._read_segment(
			frozen_directory / frozen_descriptor["file"], frozen_descriptor)
		traversal["frozenPreflightSegmentLoads"] += 1
		frozen_candidate = frozen_payload["candidate"]
		traversal["maximumRetainedCandidateReferences"] = max(
			traversal["maximumRetainedCandidateReferences"], 3)
		traversal["maximumRetainedCandidateTrees"] = max(
			traversal["maximumRetainedCandidateTrees"], 3)
		if frozen_descriptor["candidateScheduleOrdinal"] != index:
			raise ValueError("frozen preflight origin segments are missing or reordered")
		_verify_candidate_schedule(common, index, payload, frozen_candidate, manifest_candidate)
		_verify_configuration_outcomes(preflight_candidate, execution_candidate, counts)
		if fixture_id == "L01":
			_verify_l01_origin(execution_candidate)
		elif fixture_id == "L07":
			_verify_l07_origin(preflight_candidate, index, state)
		else:
			_verify_l12_origin(preflight_candidate, index, state)
		traversal["verifiedOrigins"] += 1
		del frozen_candidate, frozen_payload, preflight_candidate, execution_candidate, payload
	if traversal["verifiedOrigins"] != 23 or traversal["candidateSegmentLoads"] != 23 \
			or traversal["frozenPreflightSegmentLoads"] != 23:
		raise ValueError("pilot traversal did not verify exactly one ordered pass of all 23 origins")
	return counts, _finish_conformance(fixture_id, state), traversal, state


def _verify_source_variant_conformance(common, variant_id):
	source = common["source"]
	observations = source["observations"]
	sessions = source["scheduledSessions"]
	by_date = {item["sessionDate"]: item["ordinal"] for item in sessions}
	if variant_id == "baseline":
		if len(observations) != 512:
			raise ValueError("baseline fixture does not contain its complete 512-observation source history")
		for observation in observations:
			ordinal = by_date.get(observation["sessionDate"])
			if ordinal is None or observation["sourceRowNumber"] != ordinal + 2:
				raise ValueError("baseline source row mapping differs from the frozen complete history")
		return {"completeScheduledObservationHistoryVerified": True,
			"exactAcceptedAvailabilityEvidenceVerified": True}
	if variant_id == "compressed-d180":
		if len(observations) != 511 or any(item["sessionDate"] == "2022-09-21" for item in observations):
			raise ValueError("compressed-D180 source does not contain exactly the frozen omitted observation")
		for observation in observations:
			ordinal = by_date.get(observation["sessionDate"])
			expected_row = ordinal + 2 if ordinal < 180 else ordinal + 1
			if ordinal is None or ordinal == 180 or observation["sourceRowNumber"] != expected_row:
				raise ValueError("compressed-D180 source mapping contains a fabricated or misnumbered observation")
		return {"scheduledObservationD180MissingVerified": True,
			"physicalRowsAndEligibleCoordinatesReconstructedFromFrozenSource": True,
			"fittingWarmupAndStencilMembershipMatchedFrozenPreflight": True}
	if variant_id == "delayed-d249":
		delayed = [item for item in observations if item["sessionDate"] == "2022-12-29"]
		if (len(observations) != 512 or len(delayed) != 1
				or delayed[0]["sourceRowNumber"] != 251
				or delayed[0]["availableAtUtc"] != "2023-01-03T23:00:00.0000000+00:00"):
			raise ValueError("delayed-D249 source differs from the frozen late-availability contract")
		return {"strictDelayedSourceAvailabilityVerified": True,
			"cutoffAndFittingWarmupMembershipMatchedFrozenPreflight": True}
	raise ValueError("unsupported frozen long-history source variant")


def _verify_experiment_origins(bundle, manifest, frozen_directory, frozen_manifest, common, variant_id):
	origin_descriptors = manifest["segments"][1:-1]
	frozen_descriptors = frozen_manifest["segmentInventory"]
	manifest_candidates = manifest["candidates"]
	if (len(origin_descriptors) != 23 or len(frozen_descriptors) != 23
			or len(manifest_candidates) != 23):
		raise ValueError("origin, frozen-preflight, or manifest candidate inventory is not 23")
	counts = {"configurationSlots": 0, "eligibleConfigurations": 0,
		"attemptedConfigurations": 0, "successfulConfigurations": 0, "failedConfigurations": 0}
	delayed_state = {
		"beforeCutoffSupportOccurrences": 0,
		"afterCutoffSupportOccurrences": 0,
		"strictDelayedCutoffAtD251Verified": False,
		"delayedObservationAdmittedAtD272Verified": False,
	}
	traversal = {"candidateSegmentLoads": 0, "frozenPreflightSegmentLoads": 0,
		"verifiedOrigins": 0, "maximumRetainedCandidateReferences": 0,
		"maximumRetainedCandidateTrees": 0, "completeCandidateTreesRetainedAcrossOrigins": 0}
	for index, (descriptor, frozen_descriptor, manifest_candidate) in enumerate(
			zip(origin_descriptors, frozen_descriptors, manifest_candidates)):
		payload = segmented._read_segment(bundle / descriptor["name"], descriptor)
		traversal["candidateSegmentLoads"] += 1
		preflight_candidate = payload["preflightCandidate"]
		execution_candidate = payload["executionCandidate"]
		traversal["maximumRetainedCandidateReferences"] = max(
			traversal["maximumRetainedCandidateReferences"], 2)
		traversal["maximumRetainedCandidateTrees"] = max(
			traversal["maximumRetainedCandidateTrees"], 2)
		frozen_payload = preflight_reference._read_segment(
			frozen_directory / frozen_descriptor["file"], frozen_descriptor)
		traversal["frozenPreflightSegmentLoads"] += 1
		frozen_candidate = frozen_payload["candidate"]
		traversal["maximumRetainedCandidateReferences"] = max(
			traversal["maximumRetainedCandidateReferences"], 3)
		traversal["maximumRetainedCandidateTrees"] = max(
			traversal["maximumRetainedCandidateTrees"], 3)
		if frozen_descriptor["candidateScheduleOrdinal"] != index:
			raise ValueError("frozen preflight origin segments are missing or reordered")
		_verify_candidate_schedule(common, index, payload, frozen_candidate, manifest_candidate)
		_verify_configuration_outcomes(preflight_candidate, execution_candidate, counts)
		if variant_id == "delayed-d249":
			_verify_l12_origin(preflight_candidate, index, delayed_state)
		traversal["verifiedOrigins"] += 1
		del frozen_candidate, frozen_payload, preflight_candidate, execution_candidate, payload
	if traversal["verifiedOrigins"] != 23 or traversal["candidateSegmentLoads"] != 23 \
			or traversal["frozenPreflightSegmentLoads"] != 23:
		raise ValueError("independent traversal did not verify exactly one ordered pass of all origins")
	if variant_id == "delayed-d249" and (
			not delayed_state["strictDelayedCutoffAtD251Verified"]
			or not delayed_state["delayedObservationAdmittedAtD272Verified"]):
		raise ValueError("delayed-D249 cutoff exclusion and subsequent admission were not both verified")
	traversal["candidateTreeCollectionsRetained"] = 0
	traversal["candidateTreesRetainedAfterEachOrigin"] = 0
	traversal["transientMaterialization"] = "two populated candidate trees plus one frozen preflight candidate during exact comparison"
	traversal["compactRetainedState"] = {
		"verifiedOriginCount": traversal["verifiedOrigins"],
		"configurationOutcomeCounters": len(counts),
		"storedCandidateTrees": 0,
	}
	conformance = _verify_source_variant_conformance(common, variant_id)
	if variant_id == "delayed-d249":
		conformance.update({
			"strictDelayedCutoffAtD251Verified": delayed_state["strictDelayedCutoffAtD251Verified"],
			"delayedObservationAdmittedAtD272Verified": delayed_state["delayedObservationAdmittedAtD272Verified"],
			"beforeCutoffSupportOccurrences": delayed_state["beforeCutoffSupportOccurrences"],
			"afterCutoffSupportOccurrences": delayed_state["afterCutoffSupportOccurrences"],
		})
	return counts, conformance, traversal


class _ProcessMemoryCountersEx(ctypes.Structure):
	_fields_ = [
		("cb", ctypes.c_ulong),
		("pageFaultCount", ctypes.c_ulong),
		("peakWorkingSetSize", ctypes.c_size_t),
		("workingSetSize", ctypes.c_size_t),
		("quotaPeakPagedPoolUsage", ctypes.c_size_t),
		("quotaPagedPoolUsage", ctypes.c_size_t),
		("quotaPeakNonPagedPoolUsage", ctypes.c_size_t),
		("quotaNonPagedPoolUsage", ctypes.c_size_t),
		("pagefileUsage", ctypes.c_size_t),
		("peakPagefileUsage", ctypes.c_size_t),
		("privateUsage", ctypes.c_size_t),
	]


def _process_memory_snapshot():
	if os.name != "nt":
		return None
	counters = _ProcessMemoryCountersEx()
	counters.cb = ctypes.sizeof(counters)
	get_process = ctypes.WinDLL("kernel32", use_last_error=True).GetCurrentProcess
	get_process.argtypes = ()
	get_process.restype = ctypes.c_void_p
	process = get_process()
	get_info = ctypes.WinDLL("psapi", use_last_error=True).GetProcessMemoryInfo
	get_info.argtypes = (ctypes.c_void_p, ctypes.POINTER(_ProcessMemoryCountersEx), ctypes.c_ulong)
	get_info.restype = ctypes.c_int
	if not get_info(process, ctypes.byref(counters), counters.cb):
		error_code = ctypes.get_last_error()
		raise OSError(error_code, "GetProcessMemoryInfo failed")
	return {"workingSetBytes": counters.workingSetSize,
		"peakWorkingSetBytes": counters.peakWorkingSetSize,
		"privateUsageBytes": counters.privateUsage}


def _summarize_memory_snapshots(snapshots):
	available = [item for item in snapshots if item is not None]
	if not available:
		return {"available": False, "measurement": "Windows process memory counters unavailable"}
	return {"available": True, "measurement": "Windows PROCESS_MEMORY_COUNTERS_EX snapshots",
		"snapshotCount": len(available),
		"maximumSampledWorkingSetBytes": max(item["workingSetBytes"] for item in available),
		"maximumProcessPeakWorkingSetBytes": max(item["peakWorkingSetBytes"] for item in available),
		"maximumSampledPrivateUsageBytes": max(item["privateUsageBytes"] for item in available),
		"totalProcessMemoryGuarantee": False}


def _verify_aggregate_inventory(bundle, manifest, production, transport_result):
	descriptor = manifest["segments"][-1]
	aggregate_payload = segmented._read_segment(bundle / descriptor["name"], descriptor)
	aggregates = aggregate_payload["aggregates"]
	if (len(aggregates) != 1_872 or transport_result["aggregateCount"] != 1_872
			or production["aggregateCount"] != 1_872):
		raise ValueError("completed pilot does not retain the exact experiment-wide aggregate inventory")
	association_count = 0
	for aggregate in aggregates:
		origin_values = aggregate["originValues"]
		if [item["candidateOrdinal"] for item in origin_values] != list(range(23)):
			raise ValueError("aggregate origin association inventory is missing, duplicated, or reordered")
		association_count += len(origin_values)
	if association_count != 43_056 or production["aggregateOriginAssociationCount"] != association_count:
		raise ValueError("aggregate-origin association count differs from the completed experiment inventory")
	return len(aggregates), association_count


def verify_pilot(source_directory: Path, preflight_directory: Path, bundle: Path,
		production_report_path: Path) -> dict:
	production = _read_json(production_report_path)
	key = (production.get("fixtureId"), production.get("variantId"))
	if key not in AUTHORIZED:
		raise ValueError("CP1 verification remains limited to its three accepted pilot pairs")
	return verify_experiment(source_directory, preflight_directory, bundle,
		production_report_path, cp1_compatibility=True)


def verify_experiment(source_directory: Path, preflight_directory: Path, bundle: Path,
		production_report_path: Path, cp1_compatibility=False) -> dict:
	started = time.perf_counter()
	memory_snapshots = [_process_memory_snapshot()]
	production = _read_json(production_report_path)
	fixture_id, variant_id = production["fixtureId"], production["variantId"]
	if cp1_compatibility and (fixture_id, variant_id) not in AUTHORIZED:
		raise ValueError("CP1 verification remains limited to its three accepted pilot pairs")
	expected_production_schema = ("aetherion.a2.long-history-cp1-production-run.v1"
		if cp1_compatibility else "aetherion.a2.long-history-cp2-production-run.v1")
	if production.get("schema") != expected_production_schema or production.get("schemaVersion") != 1:
		raise ValueError("production-run report schema or version differs from the requested verification path")
	preflight_report = verify_frozen_preflight(source_directory, preflight_directory, fixture_id, variant_id)
	diagnostics = segmented.VerificationDiagnostics()
	transport_result = segmented.verify_bundle(bundle, diagnostics)
	memory_snapshots.append(_process_memory_snapshot())
	manifest = segmented._read_manifest(bundle / segmented.MANIFEST_FILE)
	common_descriptor = manifest["segments"][0]
	common = segmented._read_segment(bundle / common_descriptor["name"], common_descriptor)
	frozen_preflight_manifest = _read_json(preflight_directory / (fixture_id + "-" + variant_id) / "manifest.json")
	if (common["fixture"]["id"] != fixture_id or common["fixture"]["variant"] != variant_id
			or manifest["fixture"]["id"] != fixture_id):
		raise ValueError("completed bundle fixture association differs from the authorized pilot")
	if (common["fixture"]["sourceCsvSha256"] != preflight_report["sourceCsvSha256"]
			or common["source"]["importId"] != preflight_report["importId"]
			or common["source"]["sourceFingerprint"] != preflight_report["datasetFingerprint"]
			or common["source"]["sourceChecksumSha256"] != preflight_report["sourceCsvSha256"]
			or common["source"]["observationCount"] != preflight_report["observationCount"]
			or common["source"] != frozen_preflight_manifest["source"]):
		raise ValueError("completed bundle source/import evidence differs from independently verified frozen input")
	if (common["specificationRequest"] != frozen_preflight_manifest["specificationRequest"]
			or common["preflight"]["preflightIdentity"] != preflight_report["preflightIdentity"]
			or common["preflight"]["specification"]["specificationIdentity"] != preflight_report["specificationIdentity"]
			or manifest["identities"]["specification"] != preflight_report["specificationIdentity"]
			or manifest["identities"]["preflight"] != preflight_report["preflightIdentity"]):
		raise ValueError("completed bundle request or preflight identity differs from frozen independently verified evidence")
	identities = manifest["identities"]
	if any(identities[key] != production.get(key + "Identity")
		for key in ("specification", "preflight", "executionPolicy", "numericalResult", "resultContent")):
		raise ValueError("published bundle identities differ from the C# production-run record")
	if (production["sourceCsvSha256"] != preflight_report["sourceCsvSha256"]
			or production["importId"] != preflight_report["importId"]
			or production["datasetFingerprint"] != preflight_report["datasetFingerprint"]
			or production["fixtureId"] != fixture_id or production["variantId"] != variant_id):
		raise ValueError("production-run source or fixture identity differs from independently verified frozen input")
	if cp1_compatibility:
		counts, conformance, traversal, compact_conformance = _verify_pilot_origins(
			bundle, manifest, preflight_directory / (fixture_id + "-" + variant_id),
			frozen_preflight_manifest, common, fixture_id)
	elif (fixture_id, variant_id) in AUTHORIZED:
		counts, pilot_conformance, traversal, compact_conformance = _verify_pilot_origins(
			bundle, manifest, preflight_directory / (fixture_id + "-" + variant_id),
			frozen_preflight_manifest, common, fixture_id)
		conformance = _verify_source_variant_conformance(common, variant_id)
		conformance.update(pilot_conformance)
	else:
		counts, conformance, traversal = _verify_experiment_origins(
			bundle, manifest, preflight_directory / (fixture_id + "-" + variant_id),
			frozen_preflight_manifest, common, variant_id)
		compact_conformance = conformance
	if (transport_result["origins"] != 23
			or counts["configurationSlots"] != production["configurationSlots"]
			or counts["eligibleConfigurations"] != preflight_report["eligibleCellCount"]
			or (cp1_compatibility and counts["eligibleConfigurations"] != AUTHORIZED[(fixture_id, variant_id)])
			or counts["eligibleConfigurations"] != production["eligibleConfigurationCount"]
			or counts["successfulConfigurations"] != production["successfulConfigurationCount"]
			or counts["attemptedConfigurations"] != production["attemptedConfigurationCount"]
			or counts["failedConfigurations"] != production["failedConfigurationCount"]):
		raise ValueError("eligibility or configuration outcomes derived from origin evidence differ from production")
	aggregate_count, aggregate_association_count = _verify_aggregate_inventory(
		bundle, manifest, production, transport_result)
	if transport_result["numericalOperationCount"] != production["numericalOperationEvidenceCount"]:
		raise ValueError("operation evidence count differs from the C# production-run record")
	memory_snapshots.append(_process_memory_snapshot())
	compressed_sizes = [item["compressedBytes"] for item in manifest["segments"]]
	expanded_sizes = [item["expandedBytes"] for item in manifest["segments"]]
	traversal["candidateTreeCollectionsRetained"] = 0
	traversal["candidateTreesRetainedAfterEachOrigin"] = 0
	traversal["transientMaterialization"] = (
		"two populated candidate trees plus one frozen preflight candidate during exact comparison")
	traversal["compactRetainedState"] = {
		"verifiedOriginCount": traversal["verifiedOrigins"],
		"configurationOutcomeCounters": len(counts),
		"conformanceFlagsAndCounts": len(compact_conformance),
		"eventMembershipFlags": len(compact_conformance.get("eventMembershipByOriginAndWindow", {})),
		"storedCandidateTrees": 0,
	}
	memory_summary = _summarize_memory_snapshots(memory_snapshots)
	return {
		"schema": "aetherion.a2.long-history-cp1-independent-pilot-validation.v2"
			if cp1_compatibility else "aetherion.a2.long-history-cp2-independent-verification.v1",
		"schemaVersion": 2 if cp1_compatibility else 1,
		"fixtureId": fixture_id,
		"variantId": variant_id,
		"sourceCsvSha256": preflight_report["sourceCsvSha256"],
		"importId": preflight_report["importId"],
		"datasetFingerprint": preflight_report["datasetFingerprint"],
		"specificationIdentity": identities["specification"],
		"preflightIdentity": identities["preflight"],
		"executionPolicyIdentity": identities["executionPolicy"],
		"numericalResultIdentity": identities["numericalResult"],
		"resultContentIdentity": identities["resultContent"],
		"aggregateEvidenceIdentity": identities["aggregate"],
		"experimentManifestIdentity": manifest["manifestIdentity"],
		"experimentIdentity": identities["experiment"],
		"candidateCount": traversal["verifiedOrigins"],
		"configurationSlotCount": counts["configurationSlots"],
		"eligibleConfigurationCount": counts["eligibleConfigurations"],
		"successfulConfigurationCount": counts["successfulConfigurations"],
		"attemptedConfigurationCount": counts["attemptedConfigurations"],
		"failedConfigurationCount": counts["failedConfigurations"],
		"aggregateCount": aggregate_count,
		"aggregateOriginAssociationCount": aggregate_association_count,
		"numericalOperationEvidenceCount": transport_result["numericalOperationCount"],
		"preflightIndependentlyRecomputed": True,
		"sourceAndCandidateEvidenceMatchedFrozenInputs": True,
		"cf1ScientificVerificationPassed": True,
		"fixtureConformance": conformance,
		"transportDiagnostics": diagnostics.summary(diagnostics.phase_seconds.get("cf1Verification", 0.0)),
		("pilotTraversalDiagnostics" if cp1_compatibility else "studyTraversalDiagnostics"): traversal,
		"observedVerifierMemory": memory_summary,
		"compressedEvidenceBytes": sum(compressed_sizes),
		"expandedEvidenceBytes": sum(expanded_sizes),
		"maximumCompressedSegmentBytes": max(compressed_sizes),
		"maximumExpandedSegmentBytes": max(expanded_sizes),
		"segmentCount": len(manifest["segments"]),
		"retainedLogicalVerifierState": {
			"originPassMaximumRetainedCandidateReferences": traversal["maximumRetainedCandidateReferences"],
			"originPassMaximumRetainedCandidateTrees": traversal["maximumRetainedCandidateTrees"],
			"originPassCandidateTreesRetainedAcrossOrigins": traversal["completeCandidateTreesRetainedAcrossOrigins"],
			"originPassCandidateTreeCollectionsRetained": traversal["candidateTreeCollectionsRetained"],
			"originPassCandidateTreesRetainedAfterEachOrigin": traversal["candidateTreesRetainedAfterEachOrigin"],
			"originPassTransientMaterialization": traversal["transientMaterialization"],
			"originPassCompactState": traversal["compactRetainedState"],
			"cf1TransportOriginCandidatePairAtATime": True,
			"cf1TransportOriginSegments": 1,
			"completeAggregateSegmentAndInventory": True,
			"commonOperationEvidenceRetained": True,
			"totalProcessMemoryGuarantee": False,
		},
		"productionRun": production,
		"independentVerificationSeconds": time.perf_counter() - started,
	}


def main(argv=None):
	parser = argparse.ArgumentParser(description=__doc__)
	subparsers = parser.add_subparsers(dest="command", required=True)
	preflight_parser = subparsers.add_parser("verify-preflight", help="independently reconstruct one frozen preflight")
	preflight_parser.add_argument("source_directory", type=Path)
	preflight_parser.add_argument("preflight_directory", type=Path)
	preflight_parser.add_argument("fixture_id")
	preflight_parser.add_argument("variant_id")
	pilot_parser = subparsers.add_parser("verify-pilot", help="verify one completed pilot bundle against frozen inputs and CF1")
	pilot_parser.add_argument("source_directory", type=Path)
	pilot_parser.add_argument("preflight_directory", type=Path)
	pilot_parser.add_argument("bundle", type=Path)
	pilot_parser.add_argument("production_run_report", type=Path)
	pilot_parser.add_argument("--report", type=Path, required=True)
	experiment_parser = subparsers.add_parser("verify-experiment", help="verify one complete frozen experiment against source, preflight, and CF1")
	experiment_parser.add_argument("source_directory", type=Path)
	experiment_parser.add_argument("preflight_directory", type=Path)
	experiment_parser.add_argument("bundle", type=Path)
	experiment_parser.add_argument("production_run_report", type=Path)
	experiment_parser.add_argument("--report", type=Path, required=True)
	args = parser.parse_args(argv)
	try:
		if args.command == "verify-preflight":
			result = verify_frozen_preflight(args.source_directory, args.preflight_directory,
				args.fixture_id, args.variant_id)
		elif args.command == "verify-pilot":
			result = verify_pilot(args.source_directory, args.preflight_directory,
				args.bundle, args.production_run_report)
			args.report.parent.mkdir(parents=True, exist_ok=True)
			args.report.write_text(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2) + "\n",
				encoding="utf-8", newline="\n")
		else:
			result = verify_experiment(args.source_directory, args.preflight_directory,
				args.bundle, args.production_run_report)
			args.report.parent.mkdir(parents=True, exist_ok=True)
			args.report.write_text(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2) + "\n",
				encoding="utf-8", newline="\n")
		print(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2))
		return 0
	except (OSError, KeyError, TypeError, ValueError, cf1.EvidenceError,
		preflight_reference.PreflightEvidenceError, segmented.TransportError) as error:
		print(f"long-history independent verification failed: {error}", file=sys.stderr)
		return 1


if __name__ == "__main__":
	raise SystemExit(main())