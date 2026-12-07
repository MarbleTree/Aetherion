#!/usr/bin/env python3
"""Independent semantic verification for the three authorized CP1 pilot bundles."""

import argparse
import json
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
	if (result["specificationIdentity"] != entry["specificationIdentity"]
			or result["preflightIdentity"] != entry["preflightIdentity"]
			or result["sourceCsvSha256"] != entry["sourceCsvSha256"]
			or result["importId"] != entry["importId"]
			or result["datasetFingerprint"] != entry["datasetFingerprint"]
			or result["observationCount"] != entry["observationCount"]
			or result["eligibleCellCount"] != AUTHORIZED[key]):
		raise ValueError(f"{key[0]}/{key[1]}: independent preflight result differs from the frozen identity inventory")


def _verify_candidate_schedule(common, preflight_candidates):
	if (len(preflight_candidates) != 23
			or [item["origin"]["scheduleOrdinal"] for item in preflight_candidates] != list(range(23))):
		raise ValueError("completed bundle candidate inventory differs from the frozen ordered schedule")
	if common["fixture"]["scheduledOrdinals"] != EXPECTED_SCHEDULE:
		raise ValueError("completed bundle source-scheduled origin list differs from the accepted schedule")


def verify_frozen_preflight(source_directory: Path, preflight_directory: Path,
		fixture_id: str, variant_id: str) -> dict:
	key = (fixture_id, variant_id)
	if key not in AUTHORIZED:
		raise ValueError("only L01/baseline, L07/compressed-d180, and L12/delayed-d249 are authorized")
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


def _verify_pilot_conformance(fixture_id, common, preflight_candidates, execution_candidates):
	if fixture_id == "L01":
		for candidate in execution_candidates:
			for cell in candidate["configurations"]:
				if cell["status"] != "Succeeded":
					continue
				levels = [cf1.number(value) for value in cell["transformation"]["transformedSignal"]["values"]]
				residuals = [cf1.number(value) for value in cell["transformation"]["residualSignal"]["values"]]
				if any(value != 100.0 for value in levels) or any(value != 0.0 for value in residuals):
					raise ValueError("L01 constant-signal transformed levels or residuals differ from protocol expectations")
				for operation in cell["operations"][2:]:
					if operation is not None and operation["series"] is not None and any(
						cf1.number(point["value"]) != 0.0 for point in operation["series"]["points"]):
						raise ValueError("L01 defined first/second differences must be exactly zero")
			for comparison in candidate["c01Comparisons"]:
				realized_population_keys = {item["populationKey"] for item in candidate["populations"]
					if item["state"] == "Succeeded"}
				if comparison["populationKey"] not in realized_population_keys:
					continue
				for metric in comparison["metrics"]:
					if metric["identifier"] in cf1.C01_METRIC_IDENTIFIERS[:2] and (
						metric["state"] != "MathematicallyUndefined"
						or metric["reasonCode"] != "undefined.zero-denominator"):
						raise ValueError("L01 zero-denominator C01 roughness must remain mathematically undefined")
		return {"constantLevelsExact": True, "zeroResidualsExact": True,
			"zeroDifferencesExact": True, "zeroDenominatorStatesPreserved": True}

	if fixture_id == "L07":
		date_to_ordinal = {item["sessionDate"]: item["ordinal"] for item in common["source"]["scheduledSessions"]}
		membership = {}
		for candidate in preflight_candidates:
			origin = candidate["origin"]["scheduleOrdinal"]
			for window_id in ("W01", "W02", "W03", "W04"):
				cell = next(item for item in candidate["configurations"]
					if item["configuration"]["windowIdentifier"] == window_id
					and item["configuration"]["experimentIdentifier"] == "E01")
				membership[(origin, window_id)] = cell["eligibilityStatus"] == "Eligible" and any(
					date_to_ordinal[mapping["sessionDate"]] == 150
					for mapping in (cell["fittingSupport"]["fittingMappings"] if cell["fittingSupport"] else []))
		if not (membership[(7, "W01")] and not membership[(8, "W01")]
				and membership[(10, "W02")] and not membership[(11, "W02")]
				and membership[(16, "W03")] and not membership[(17, "W03")]
				and membership[(22, "W04")]):
			raise ValueError("L07 event membership did not enter/leave the expected rolling and expanding supports")
		return {"compressedSourceMappingIndependentlyMatched": True,
			"event150MembershipByWindowAndCandidateVerified": True,
			"derivativeStencilAndComparisonSupportVerifiedByCf1": True}

	if fixture_id == "L12":
		by_source_ordinal = {item["sourceRowNumber"]: item for item in common["source"]["observations"]}
		delayed_row = by_source_ordinal[251]
		if delayed_row["sessionDate"] != "2022-12-29" or delayed_row["availableAtUtc"] != "2023-01-03T23:00:00.0000000+00:00":
			raise ValueError("L12 delayed source row differs from the frozen availability contract")
		if common["source"]["scheduledSessions"][251]["sessionDate"] != "2023-01-03":
			raise ValueError("L12 delayed-observation cutoff anchor differs from the frozen calendar")
		before = preflight_candidates[9]
		after = preflight_candidates[10]
		if before["origin"]["sessionDate"] != "2023-01-03" or after["origin"]["sessionDate"] != "2023-02-02":
			raise ValueError("L12 delayed candidates do not match D251 and D272")
		for cell in before["configurations"]:
			for support_name, mapping_name in (("fittingSupport", "fittingMappings"), ("warmupSupport", "mappings")):
				support = cell[support_name]
				if support is not None and any(mapping["sourceRowNumber"] == 251 for mapping in support[mapping_name]):
					raise ValueError("L12 delayed row was admitted before its strict point-in-time cutoff")
		if not any(mapping["sourceRowNumber"] == 251
			for cell in after["configurations"]
			for support_name, mapping_name in (("fittingSupport", "fittingMappings"), ("warmupSupport", "mappings"))
			for mapping in (cell[support_name][mapping_name] if cell[support_name] is not None else [])):
			raise ValueError("L12 delayed row was not admitted after its availability cutoff")
		return {"strictDelayedCutoffAtD251Verified": True,
			"delayedObservationAdmittedAtD272Verified": True,
			"supportAndTransformationContextIdentitiesVerifiedByCf1": True}

	raise ValueError("pilot fixture has no accepted conformance profile")


def verify_pilot(source_directory: Path, preflight_directory: Path, bundle: Path,
		production_report_path: Path) -> dict:
	started = time.perf_counter()
	production = _read_json(production_report_path)
	fixture_id, variant_id = production["fixtureId"], production["variantId"]
	preflight_report = verify_frozen_preflight(source_directory, preflight_directory, fixture_id, variant_id)
	diagnostics = segmented.VerificationDiagnostics()
	transport_result = segmented.verify_bundle(bundle, diagnostics)
	manifest = segmented._read_manifest(bundle / segmented.MANIFEST_FILE)
	common_descriptor = manifest["segments"][0]
	common = segmented._read_segment(bundle / common_descriptor["name"], common_descriptor)
	frozen_preflight_manifest = _read_json(preflight_directory / (fixture_id + "-" + variant_id) / "manifest.json")
	if common["fixture"]["id"] != fixture_id or common["fixture"]["variant"] != variant_id:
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

	preflight_candidates = []
	execution_candidates = []
	for index, descriptor in enumerate(manifest["segments"][1:-1]):
		payload = segmented._read_segment(bundle / descriptor["name"], descriptor)
		frozen_descriptor = frozen_preflight_manifest["segmentInventory"][index]
		frozen_payload = preflight_reference._read_segment(
			preflight_directory / (fixture_id + "-" + variant_id) / frozen_descriptor["file"],
			frozen_descriptor)
		if payload["preflightCandidate"] != frozen_payload["candidate"]:
			raise ValueError(f"{fixture_id}/{variant_id}: candidate {index} preflight evidence differs from frozen origin segment")
		preflight_candidates.append(payload["preflightCandidate"])
		execution_candidates.append(payload["executionCandidate"])
	_verify_candidate_schedule(common, preflight_candidates)
	conformance = _verify_pilot_conformance(fixture_id, common, preflight_candidates, execution_candidates)
	identities = manifest["identities"]
	if any(identities[key] != production.get(key + "Identity")
		for key in ("specification", "preflight", "executionPolicy", "numericalResult", "resultContent")):
		raise ValueError("published bundle identities differ from the C# production-run record")
	if production["aggregateCount"] != 1_872 or transport_result["aggregateCount"] != 1_872:
		raise ValueError("completed pilot does not retain the exact experiment-wide aggregate inventory")
	eligible = sum(cell["eligibilityStatus"] == "Eligible"
		for candidate in preflight_candidates for cell in candidate["configurations"])
	if eligible != AUTHORIZED[(fixture_id, variant_id)] or production["eligibleConfigurationCount"] != eligible:
		raise ValueError("completed pilot eligibility differs from the frozen authorized inventory")
	compressed_sizes = [item["compressedBytes"] for item in manifest["segments"]]
	expanded_sizes = [item["expandedBytes"] for item in manifest["segments"]]
	return {
		"schema": "aetherion.a2.long-history-cp1-independent-pilot-validation.v1",
		"schemaVersion": 1,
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
		"candidateCount": transport_result["origins"],
		"configurationSlotCount": production["configurationSlots"],
		"eligibleConfigurationCount": eligible,
		"successfulConfigurationCount": production["successfulConfigurationCount"],
		"attemptedConfigurationCount": production["attemptedConfigurationCount"],
		"aggregateCount": transport_result["aggregateCount"],
		"aggregateOriginAssociationCount": production["aggregateOriginAssociationCount"],
		"numericalOperationEvidenceCount": transport_result["numericalOperationCount"],
		"preflightIndependentlyRecomputed": True,
		"sourceAndCandidateEvidenceMatchedFrozenInputs": True,
		"cf1ScientificVerificationPassed": True,
		"fixtureConformance": conformance,
		"transportDiagnostics": diagnostics.summary(diagnostics.phase_seconds.get("cf1Verification", 0.0)),
		"compressedEvidenceBytes": sum(compressed_sizes),
		"expandedEvidenceBytes": sum(expanded_sizes),
		"maximumCompressedSegmentBytes": max(compressed_sizes),
		"maximumExpandedSegmentBytes": max(expanded_sizes),
		"segmentCount": len(manifest["segments"]),
		"retainedLogicalVerifierState": {
			"originCandidatePairAtATime": True,
			"originSegments": 1,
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
	preflight_parser = subparsers.add_parser("verify-preflight", help="independently reconstruct one authorized frozen preflight")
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
	args = parser.parse_args(argv)
	try:
		if args.command == "verify-preflight":
			result = verify_frozen_preflight(args.source_directory, args.preflight_directory,
				args.fixture_id, args.variant_id)
		else:
			result = verify_pilot(args.source_directory, args.preflight_directory,
				args.bundle, args.production_run_report)
			args.report.parent.mkdir(parents=True, exist_ok=True)
			args.report.write_text(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2) + "\n",
				encoding="utf-8", newline="\n")
		print(json.dumps(result, ensure_ascii=False, sort_keys=True, indent=2))
		return 0
	except (OSError, KeyError, TypeError, ValueError, cf1.EvidenceError,
		preflight_reference.PreflightEvidenceError, segmented.TransportError) as error:
		print(f"long-history pilot verification failed: {error}", file=sys.stderr)
		return 1


if __name__ == "__main__":
	raise SystemExit(main())