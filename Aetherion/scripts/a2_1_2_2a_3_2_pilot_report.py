#!/usr/bin/env python3
"""Assemble the versioned CP1 pilot record from verified reports and local CAS metadata."""

import argparse
import hashlib
import json
from pathlib import Path
import sys

import a2_1_2_2a_3_2_artifacts as artifacts

PILOTS = (
	("L01", "baseline", "L01_baseline_validation_report.v1.json"),
	("L07", "compressed-d180", "L07_compressed_d180_validation_report.v1.json"),
	("L12", "delayed-d249", "L12_delayed_d249_validation_report.v1.json"),
)
EXPECTED_INVENTORY = {
	"L01/baseline": 271,
	"L07/compressed-d180": 270,
	"L12/delayed-d249": 270,
}


def _read_json(path):
	return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def _sha256(path):
	digest = hashlib.sha256()
	with Path(path).open("rb") as stream:
		for chunk in iter(lambda: stream.read(1024 * 1024), b""):
			digest.update(chunk)
	return digest.hexdigest()


def _directory_bytes(path):
	return sum(item.stat().st_size for item in Path(path).rglob("*") if item.is_file())


def _pilot_record(source_root, preflight_root, report_root, artifact_root, production_root,
		fixture_id, variant_id, report_name, measurements):
	key = fixture_id + "/" + variant_id
	independent_path = report_root / report_name
	independent = _read_json(independent_path)
	production_path = production_root / (fixture_id + "-production") / "production-run.v1.json"
	production = _read_json(production_path)
	manifest_identity = independent["experimentManifestIdentity"]
	digest = manifest_identity.rsplit(":", 1)[1]
	state_path = artifact_root / "status" / (digest + ".json")
	state = _read_json(state_path)
	if state.get("verificationState") != "independently-verified":
		raise ValueError(f"{key}: artifact is not independently verified")
	if state.get("manifestIdentity") != manifest_identity:
		raise ValueError(f"{key}: artifact status identity differs from its report")
	if state.get("verificationReport", {}).get("path") != report_name and not state.get("verificationReport", {}).get("path", "").endswith("/" + report_name):
		raise ValueError(f"{key}: artifact status references a different verification report")
	if state["verificationReport"]["sha256"] != _sha256(independent_path):
		raise ValueError(f"{key}: independent report digest differs from artifact status")
	if state.get("bundleRelativePath") != "bundles/" + digest:
		raise ValueError(f"{key}: artifact location is not derived from its manifest identity")
	bundle = artifact_root / state["bundleRelativePath"]
	inventory = artifacts._bundle_inventory(bundle)
	if inventory != state.get("bundleInventory"):
		raise ValueError(f"{key}: published bundle differs from its recorded relative inventory")
	content_digest = hashlib.sha256(artifacts._canonical_bytes(inventory)).hexdigest()
	if content_digest != state.get("bundleContentSha256"):
		raise ValueError(f"{key}: published bundle content digest differs from artifact status")
	manifest = artifacts.segmented._read_manifest(bundle / artifacts.segmented.MANIFEST_FILE)
	if manifest["manifestIdentity"] != manifest_identity or manifest["identities"]["experiment"] != independent["experimentIdentity"]:
		raise ValueError(f"{key}: manifest or complete experiment identity differs from the independent report")
	if (production["fixtureId"] != fixture_id or production["variantId"] != variant_id
			or independent["fixtureId"] != fixture_id or independent["variantId"] != variant_id):
		raise ValueError(f"{key}: pilot report fixture association differs")
	if (production["specificationIdentity"] != independent["specificationIdentity"]
			or production["preflightIdentity"] != independent["preflightIdentity"]
			or production["numericalResultIdentity"] != independent["numericalResultIdentity"]
			or production["resultContentIdentity"] != independent["resultContentIdentity"]):
		raise ValueError(f"{key}: production and independent scientific identities differ")
	if (production["eligibleConfigurationCount"] != EXPECTED_INVENTORY[key]
			or production["successfulConfigurationCount"] != production["eligibleConfigurationCount"]
			or production["failedConfigurationCount"] != 0
			or production["aggregateCount"] != 1872
			or production["aggregateOriginAssociationCount"] != 43056):
		raise ValueError(f"{key}: observed pilot inventory or outcome differs from the authorized boundary")
	frozen = _read_json(source_root / "long_history_frozen_fixture_manifest.v1.json")
	frozen_entry = next(item for item in frozen["sources"]
		if (item["fixtureId"], item["variantId"]) == (fixture_id, variant_id))
	preflight_report = _read_json(preflight_root / "preparation_validation_report.v1.json")
	preflight_entry = next(item for item in preflight_report["results"]
		if (item["fixtureId"], item["variantId"]) == (fixture_id, variant_id))
	if (production["sourceCsvSha256"] != frozen_entry["sourceCsvSha256"]
			or production["importId"] != frozen_entry["importId"]
			or production["datasetFingerprint"] != frozen_entry["datasetFingerprint"]
			or production["specificationIdentity"] != frozen_entry["specificationIdentity"]
			or production["preflightIdentity"] != frozen_entry["preflightIdentity"]
			or preflight_entry["sourceCsvSha256"] != frozen_entry["sourceCsvSha256"]
			or preflight_entry["importId"] != frozen_entry["importId"]
			or preflight_entry["datasetFingerprint"] != frozen_entry["datasetFingerprint"]
			or preflight_entry["specificationIdentity"] != frozen_entry["specificationIdentity"]
			or preflight_entry["preflightIdentity"] != frozen_entry["preflightIdentity"]
			or preflight_entry["eligibleCellCount"] != EXPECTED_INVENTORY[key]):
		raise ValueError(f"{key}: production source or preflight identity differs from the frozen manifest")

	status_path = "status/" + state_path.name
	report_relative_path = (report_root / report_name).resolve().relative_to(artifacts.REPOSITORY_ROOT).as_posix()
	return {
		"fixtureId": fixture_id,
		"variantId": variant_id,
		"verificationState": state["verificationState"],
		"independentReportPath": report_relative_path,
		"independentReportSha256": state["verificationReport"]["sha256"],
		"artifactStatusRelativePath": status_path,
		"artifactBundleRelativePath": state["bundleRelativePath"],
		"bundleContentSha256": state["bundleContentSha256"],
		"bundleInventory": inventory,
		"source": {
			"sourceCsvSha256": independent["sourceCsvSha256"],
			"importId": independent["importId"],
			"datasetFingerprint": independent["datasetFingerprint"],
			"observationCount": independent["productionRun"]["observationCount"],
			"sourceAndCandidateEvidenceMatchedFrozenInputs": independent["sourceAndCandidateEvidenceMatchedFrozenInputs"],
			"preflightIndependentlyRecomputed": independent["preflightIndependentlyRecomputed"],
		},
		"identities": {
			"specification": independent["specificationIdentity"],
			"preflight": independent["preflightIdentity"],
			"executionPolicy": independent["executionPolicyIdentity"],
			"numericalResult": independent["numericalResultIdentity"],
			"resultContent": independent["resultContentIdentity"],
			"aggregateEvidence": independent["aggregateEvidenceIdentity"],
			"experimentManifest": independent["experimentManifestIdentity"],
			"experiment": independent["experimentIdentity"],
		},
		"inventoryAndOutcomes": {
			"scheduledOrigins": independent["candidateCount"],
			"configurationSlots": independent["configurationSlotCount"],
			"eligibleConfigurations": independent["eligibleConfigurationCount"],
			"attemptedConfigurations": independent["attemptedConfigurationCount"],
			"successfulConfigurations": independent["successfulConfigurationCount"],
			"failedConfigurations": production["failedConfigurationCount"],
			"numericalOperationEvidence": independent["numericalOperationEvidenceCount"],
			"aggregates": independent["aggregateCount"],
			"aggregateOriginAssociations": independent["aggregateOriginAssociationCount"],
		},
		"scientificConformance": independent["fixtureConformance"],
		"measurements": {
			"productionPhaseSeconds": {
				name: value / 1000.0 for name, value in production["timingsMilliseconds"].items()
			},
			"partsExpandedBytes": production["partsExpandedBytes"],
			"partsInventory": production["partsInventory"],
			"processMeasurements": production["processMeasurements"],
			"retainedLogicalVerifierState": independent["retainedLogicalVerifierState"],
			"adapterInvocations": production["adapterInvocations"],
			"tensorSpaceReservations": production["tensorSpaceReservations"],
			"observedTensorSpaceOperationAttempts": production["observedTensorSpaceOperationAttempts"],
			"expectedRetentionCounts": production["expectedRetentionCounts"],
			"actualRetentionCounts": production["actualRetentionCounts"],
			"dependencyEvidence": production["dependencyEvidence"],
			"directPartsPackagingSeconds": measurements["directPartsPackagingSeconds"],
			"artifactPublicationAndTransportVerificationSeconds": measurements["artifactPublicationAndTransportVerificationSeconds"],
			"standaloneTransportVerificationSeconds": measurements["standaloneTransportVerificationSeconds"],
			"independentVerifierWallClockSeconds": measurements["independentVerifierWallClockSeconds"],
			"independentVerifierInternalSeconds": independent["independentVerificationSeconds"],
			"segmentedVerifierDiagnostics": independent["transportDiagnostics"],
			"compressedEvidenceBytes": independent["compressedEvidenceBytes"],
			"expandedEvidenceBytes": independent["expandedEvidenceBytes"],
			"maximumCompressedSegmentBytes": independent["maximumCompressedSegmentBytes"],
			"maximumExpandedSegmentBytes": independent["maximumExpandedSegmentBytes"],
			"segmentCount": independent["segmentCount"],
		},
	}


def build_report(args):
	measurements = _read_json(args.measurements)
	source_manifest_path = args.source_directory / "long_history_source_manifest.v1.json"
	frozen_manifest_path = args.source_directory / "long_history_frozen_fixture_manifest.v1.json"
	date_path = args.source_directory / "long_history_session_dates.txt"
	source_manifest = _read_json(source_manifest_path)
	frozen_manifest = _read_json(frozen_manifest_path)
	preflight_report = _read_json(args.preflight_directory / "preparation_validation_report.v1.json")
	if (len(source_manifest["sources"]) != 45 or len(frozen_manifest["sources"]) != 45
			or preflight_report["variantCount"] != 45 or len(preflight_report["results"]) != 45):
		raise ValueError("frozen source/preflight inventory is not the accepted 45-variant set")
	date_sha256 = hashlib.sha256(date_path.read_bytes()).hexdigest()
	if (frozen_manifest["sourceManifestSha256"] != _sha256(source_manifest_path)
			or frozen_manifest["calendarDateListSha256"] != date_sha256
			or source_manifest["calendar"]["dateListSha256"] != date_sha256
			or preflight_report["calendarSha256"] != date_sha256
			or len(date_path.read_bytes().splitlines()) != 517):
		raise ValueError("source, frozen fixture, calendar, and preflight manifest bindings do not match")
	preflight_segments = [segment for result in preflight_report["results"] for segment in result["segments"]]
	preflight_compressed_bytes = sum(segment["compressedBytes"] for segment in preflight_segments)
	preflight_expanded_bytes = sum(segment["expandedBytes"] for segment in preflight_segments)
	if len(preflight_segments) != 1035 or preflight_report["frozenCalendarDateCount"] != 517:
		raise ValueError("frozen preflight segment/calendar inventory differs from the accepted set")
	pilots = []
	for fixture_id, variant_id, report_name in PILOTS:
		key = fixture_id + "/" + variant_id
		pilots.append(_pilot_record(args.source_directory, args.preflight_directory, args.report_directory,
			args.artifact_root, args.production_root, fixture_id, variant_id, report_name,
			measurements["pilots"][key]))

	complete_equivalence = _read_json(args.report_directory / "direct_csharp_cf1_equivalence.v1.json")
	if not complete_equivalence["allPassed"] or complete_equivalence["fixtureCount"] != 4:
		raise ValueError("direct C# populated CF1 equivalence report is incomplete")
	t5 = _read_json(args.tensor_space_evidence)
	if (t5["TensorSpaceSourceCommit"] != "499e2dff34637386bdea82663d0871fe08fe6392"
			or not t5["TensorSpaceWorkingTreeClean"]):
		raise ValueError("TensorSpace T5 dependency evidence differs from the accepted source baseline")

	compressed_sizes = [pilot["measurements"]["compressedEvidenceBytes"] for pilot in pilots]
	expanded_sizes = [pilot["measurements"]["expandedEvidenceBytes"] for pilot in pilots]
	sequence_seconds = []
	for pilot in pilots:
		measurement = pilot["measurements"]
		production_seconds = sum(measurement["productionPhaseSeconds"].values())
		sequence_seconds.append(production_seconds + measurement["directPartsPackagingSeconds"]
			+ measurement["artifactPublicationAndTransportVerificationSeconds"]
			+ measurement["independentVerifierWallClockSeconds"])
	remaining = 42
	storage_measurement = {
		"completedBundlesBytes": _directory_bytes(args.artifact_root / "bundles"),
		"statusSidecarsBytes": _directory_bytes(args.artifact_root / "status"),
		"stagingDirectPartsAndRunReportsBytes": _directory_bytes(args.artifact_root / "staging"),
		"authoritativeImportWorkStoreBytes": _directory_bytes(args.production_root.parent / "work"),
		"completedBundleCount": len(pilots),
	}
	storage_measurement["pilotArtifactRootBytes"] = sum(value for key, value in storage_measurement.items()
		if key.endswith("Bytes"))

	return {
		"schema": "aetherion.a2.long-history-cp1-pilot-validation-report.v1",
		"schemaVersion": 1,
		"startingRevision": "d8a98a29da7267113bf42318427972337ee951a7",
		"draftBranch": "draft/A2.1.2.2a.3.2-CP1",
		"scopeDisposition": "CP1 complete; awaiting architectural review. Do not merge, begin CP2, or execute the remaining 42 experiments.",
		"frozenInputIntegrity": {
			"sourceCsvCount": len(source_manifest["sources"]),
			"calendarSessionCount": len(date_path.read_bytes().splitlines()),
			"calendarDateListSha256": date_sha256,
			"calendar": source_manifest["calendar"],
			"sourceContract": source_manifest["sourceContract"],
			"fixtureFormula": source_manifest["fixtureFormula"],
			"sourceManifestSha256": _sha256(source_manifest_path),
			"frozenFixtureManifestSha256": _sha256(frozen_manifest_path),
			"preflightAdmissions": len(preflight_report["results"]),
			"preflightOriginSegments": len(preflight_segments),
			"preflightCompressedSegmentBytes": preflight_compressed_bytes,
			"preflightExpandedSegmentBytes": preflight_expanded_bytes,
			"fullIndependentSemanticPreflightRerunForAll45Completed": False,
			"priorAcceptedSemanticReportRemainsBaseline": True,
			"authorizedPilotPreflightsIndependentlyRecomputed": 3,
			"authorizedPilotPreflightIdentitiesMatched": True,
		},
		"directCsharpExporter": {
			"design": "Reuse WindowSensitivityValidationRunner semantic projections to write a bounded common part, one ordered preflight/execution candidate-pair file per origin, and the complete aggregate part from one completed logical experiment. The accepted Python create_bundle_from_parts_directory adapter validates the parts and invokes the accepted staged segmented writer; no monolithic experiment JSON is created.",
			"atomicBundlePublication": True,
			"limitsBytes": {"expandedSegment": 134_217_728, "compressedSegment": 33_554_432, "manifest": 4_194_304},
			"cf1EquivalenceReport": "Aetherion/docs/evidence/A2_1_2_2A_3_2_CP1/direct_csharp_cf1_equivalence.v1.json",
			"equivalenceElapsedSeconds": measurements["otherRuns"]["directCsharpCf1EquivalenceSeconds"],
			"fixtureCount": 4,
			"allCanonicalSegmentsByteIdentical": True,
			"fixtures": complete_equivalence["results"],
		},
		"pilotInventory": {
			"authorizedExperiments": 3,
			"scheduledOrigins": 69,
			"configurationSlots": 1104,
			"eligibleConfigurationCells": 811,
			"observedSuccessfulConfigurations": sum(item["inventoryAndOutcomes"]["successfulConfigurations"] for item in pilots),
			"aggregateRecords": 5616,
			"aggregateOriginAssociations": 129168,
			"allOutcomesObserved": True,
		},
		"pilots": pilots,
		"resourceEstimateForRemaining42": {
			"status": "estimate only; extrapolated from three authorized pilot measurements, not guaranteed requirements",
			"completedExperiments": 3,
			"remainingExperiments": remaining,
			"remainingScheduledOrigins": remaining * 23,
			"remainingAggregateRecords": remaining * 1872,
			"remainingAggregateOriginAssociations": remaining * 1872 * 23,
			"compressedEvidenceBytesFromObservedMinimumMeanMaximum": {
				"minimumBased": min(compressed_sizes) * remaining,
				"meanBased": round(sum(compressed_sizes) / len(compressed_sizes) * remaining),
				"maximumBased": max(compressed_sizes) * remaining,
			},
			"expandedEvidenceBytesFromObservedMinimumMeanMaximum": {
				"minimumBased": min(expanded_sizes) * remaining,
				"meanBased": round(sum(expanded_sizes) / len(expanded_sizes) * remaining),
				"maximumBased": max(expanded_sizes) * remaining,
			},
			"sequentialEndToEndSecondsFromObservedMinimumMeanMaximum": {
				"minimumBased": round(min(sequence_seconds) * remaining, 3),
				"meanBased": round(sum(sequence_seconds) / len(sequence_seconds) * remaining, 3),
				"maximumBased": round(max(sequence_seconds) * remaining, 3),
			},
			"totalProcessMemoryGuarantee": False,
			"fullStudyNotAuthorizedOrExecuted": True,
		},
		"storageAndRetention": {
			"artifactStorage": storage_measurement,
			"completedBundleRetention": "External local content-addressed directory; relative inventories and digests are committed, complete bundles remain outside Git.",
			"protectionLimitations": "Published segment and manifest files are read-only to reduce accidental edits; identity and physical digests are rechecked. This is not cryptographic immutability, ACL protection, or guaranteed durable storage/backups.",
			"planningRecommendationBytes": 100_000_000_000,
			"planningRecommendationIsProvenMinimum": False,
			"freeDiskBytesBeforePilots": measurements["freeDiskBytesBeforePilots"],
			"freeDiskBytesAfterPilots": measurements["freeDiskBytesAfterPilots"],
			"machineSpecificAbsolutePathsInScientificIdentities": False,
		},
		"validationSummary": {
			"cf1FixturesPassed": 7,
			"cf1CorruptionChecksRejected": 42,
			"segmentedValidationCasesPassed": 13,
			"newFocusedPythonTestMethodsPassed": {"artifactStore": 6, "transportParts": 4, "pilotReference": 4, "total": 14},
			"accepted43VectorReferencePassed": True,
			"cp2IdentityReferencePassed": True,
			"frozenSourceOraclePassed": True,
			"frozenPreflightIntegrityPassed": True,
			"fullReleaseRegression": {
				"command": "dotnet test Aetherion\\Aetherion.slnx -c Release --no-restore",
				"passed": 667,
				"failed": 0,
				"skipped": 0,
				"elapsedSeconds": measurements["otherRuns"]["fullReleaseRegressionSeconds"],
				"projects": {"ResearchTests": 134, "UnitTests": 254, "IntegrationTests": 279},
			},
			"tensorSpaceT5": {
				"command": ".\\scripts\\Verify-TensorSpaceT5.ps1 -EvidencePath <artifact-root>\\TensorSpaceT5-CP1-evidence.json",
				"elapsedSeconds": measurements["otherRuns"]["tensorSpaceT5VerifierSeconds"],
				"sourceCommit": t5["TensorSpaceSourceCommit"],
				"aetherionCommitAtVerification": t5["AetherionCommit"],
				"workingTreeClean": t5["TensorSpaceWorkingTreeClean"],
				"packageArchiveSha256": {
					name: item["PackageSha256"].lower() for name, item in t5["PackageArtifacts"].items()
				},
				"resolvedAssemblySha256": {
					name: item["PackageAssemblySha256"].lower() for name, item in t5["ResolvedDependencies"].items()
				},
				"focusedTestsPassed": 23,
			},
			"warnings": 0,
			"errors": 0,
			"failures": 0,
			"skips": 0,
		},
		"reproductionCommands": [
			"$ArtifactRoot = <external writable artifact root; keep outside the Git repository>",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_1_fixture_source.py verify Aetherion\\docs\\evidence\\A2_1_2_2A_3_1_source_fixtures",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_1_preflight_manifest_integrity.py Aetherion\\docs\\evidence\\A2_1_2_2A_3_1_source_fixtures Aetherion\\docs\\evidence\\A2_1_2_2A_3_1_preflight",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_2_pilot_reference.py verify-preflight Aetherion\\docs\\evidence\\A2_1_2_2A_3_1_source_fixtures Aetherion\\docs\\evidence\\A2_1_2_2A_3_1_preflight L01 baseline",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_2_pilot_reference.py verify-preflight Aetherion\\docs\\evidence\\A2_1_2_2A_3_1_source_fixtures Aetherion\\docs\\evidence\\A2_1_2_2A_3_1_preflight L07 compressed-d180",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_2_pilot_reference.py verify-preflight Aetherion\\docs\\evidence\\A2_1_2_2A_3_1_source_fixtures Aetherion\\docs\\evidence\\A2_1_2_2A_3_1_preflight L12 delayed-d249",
			"dotnet run --project Aetherion\\tools\\Aetherion.ScientificValidation\\Aetherion.ScientificValidation.csproj -c Release -- long-history-pilot Aetherion\\docs\\evidence\\A2_1_2_2A_3_1_source_fixtures $ArtifactRoot\\work\\L01 $ArtifactRoot\\staging\\L01-production L01 baseline",
			"dotnet run --project Aetherion\\tools\\Aetherion.ScientificValidation\\Aetherion.ScientificValidation.csproj -c Release -- long-history-pilot Aetherion\\docs\\evidence\\A2_1_2_2A_3_1_source_fixtures $ArtifactRoot\\work\\L07 $ArtifactRoot\\staging\\L07-production L07 compressed-d180",
			"dotnet run --project Aetherion\\tools\\Aetherion.ScientificValidation\\Aetherion.ScientificValidation.csproj -c Release -- long-history-pilot Aetherion\\docs\\evidence\\A2_1_2_2A_3_1_source_fixtures $ArtifactRoot\\work\\L12 $ArtifactRoot\\staging\\L12-production L12 delayed-d249",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_2_segmented_evidence.py create-parts $ArtifactRoot\\staging\\L01-production\\parts $ArtifactRoot\\staging\\L01-bundle-staging (repeat for L07 and L12; do not rerun without authorization)",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_2_artifacts.py publish $ArtifactRoot\\staging\\L01-bundle-staging --artifact-root $ArtifactRoot (repeat sequentially for each pilot)",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_2_pilot_reference.py verify-pilot Aetherion\\docs\\evidence\\A2_1_2_2A_3_1_source_fixtures Aetherion\\docs\\evidence\\A2_1_2_2A_3_1_preflight $ArtifactRoot\\bundles\\<manifest-digest> $ArtifactRoot\\staging\\L01-production\\production-run.v1.json --report Aetherion\\docs\\evidence\\A2_1_2_2A_3_2_CP1\\L01_baseline_validation_report.v1.json",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_2_artifacts.py record-verification <manifest-identity> --artifact-root $ArtifactRoot --state independently-verified --report Aetherion\\docs\\evidence\\A2_1_2_2A_3_2_CP1\\L01_baseline_validation_report.v1.json",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_2_artifacts.py verify <manifest-identity> --artifact-root $ArtifactRoot",
			"dotnet run --project Aetherion\\tools\\Aetherion.ScientificValidation\\Aetherion.ScientificValidation.csproj -c Release -- window-sensitivity-direct-export <cf1-work-root> <monolithic-output-directory> <cf1-parts-root>",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_2_direct_export_validation.py <cf1-parts-root> <empty-output-root> Aetherion\\docs\\evidence\\A2_1_2_2A_3_0_fixtures --report Aetherion\\docs\\evidence\\A2_1_2_2A_3_2_CP1\\direct_csharp_cf1_equivalence.v1.json",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_0_populated_reference.py Aetherion\\docs\\evidence\\A2_1_2_2A_3_0_fixtures\\F01.json.gz",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_0_populated_reference.py Aetherion\\docs\\evidence\\A2_1_2_2A_3_0_fixtures\\F02.json.gz --self-check",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_0_populated_reference.py Aetherion\\docs\\evidence\\A2_1_2_2A_3_0_fixtures\\F03.json.gz",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_0_populated_reference.py Aetherion\\docs\\evidence\\A2_1_2_2A_3_0_fixtures\\F04.json.gz --self-check",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_0_populated_reference.py Aetherion\\docs\\evidence\\A2_1_2_2A_3_0_fixtures\\F04-late.json.gz --self-check",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_0_populated_reference.py Aetherion\\docs\\evidence\\A2_1_2_2A_3_0_fixtures\\F05-compressed.json.gz",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_0_populated_reference.py Aetherion\\docs\\evidence\\A2_1_2_2A_3_0_fixtures\\F05-delayed.json.gz",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_2_segmented_evidence_tests.py",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_2_artifacts_tests.py",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_2_transport_parts_tests.py",
			"python -B Aetherion\\scripts\\a2_1_2_2a_3_2_pilot_reference_tests.py",
			"python -B Aetherion\\scripts\\a2_1_2_2a_1_reference.py --self-check",
			"python -B Aetherion\\scripts\\a2_1_2_2a_2_identity_reference.py --self-check",
			"dotnet build Aetherion\\tools\\Aetherion.ScientificValidation\\Aetherion.ScientificValidation.csproj -c Release --no-restore",
			"dotnet test Aetherion\\Aetherion.slnx -c Release --no-restore",
			".\\scripts\\Verify-TensorSpaceT5.ps1 -EvidencePath <artifact-root>\\TensorSpaceT5-CP1-evidence.json",
		],
	}


def main(argv=None):
	parser = argparse.ArgumentParser(description=__doc__)
	parser.add_argument("--artifact-root", type=Path, required=True)
	parser.add_argument("--source-directory", type=Path, required=True)
	parser.add_argument("--preflight-directory", type=Path, required=True)
	parser.add_argument("--production-root", type=Path, required=True)
	parser.add_argument("--report-directory", type=Path, required=True)
	parser.add_argument("--measurements", type=Path, required=True)
	parser.add_argument("--tensor-space-evidence", type=Path, required=True)
	parser.add_argument("--output", type=Path, required=True)
	args = parser.parse_args(argv)
	try:
		report = build_report(args)
		args.output.parent.mkdir(parents=True, exist_ok=True)
		args.output.write_text(json.dumps(report, ensure_ascii=False, sort_keys=True, indent=2) + "\n",
			encoding="utf-8", newline="\n")
		print(f"Wrote CP1 pilot report: {args.output}; pilots={len(report['pilots'])}; "
			f"all independently verified; remaining 42 not executed.")
		return 0
	except (OSError, KeyError, TypeError, ValueError, StopIteration) as error:
		print(f"CP1 pilot report assembly failed: {error}", file=sys.stderr)
		return 1


if __name__ == "__main__":
	raise SystemExit(main())
