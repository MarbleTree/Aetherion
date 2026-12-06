#!/usr/bin/env python3
"""Freeze and verify A2.1.2.2a.3.1 long-history source fixtures only.

This standard-library utility does not import, invoke, or reproduce production
import, research, or numerical-study code. Run with ``generate --help`` or
``verify --help`` for the two explicit bundle operations.
"""

from __future__ import annotations

import argparse
import csv
import hashlib
import io
import json
import math
import sys
from datetime import date, timedelta
from decimal import Decimal, ROUND_HALF_EVEN
from pathlib import Path
from typing import Any

SCHEMA = "aetherion.a2.long-history-source-evidence.v1"
GENERATOR_VERSION = "aetherion.a2.long-history-fixture-generator.v1"
CALENDAR_ID = "us-equity"
CALENDAR_VERSION = "1.0"
EXCEPTIONAL_CLOSURES = ("2023-04-03",)
DATE_COUNT = 517
HISTORY_COUNT = 512
TARGET_COUNT = 5
CSV_HEADER = (
	"Date", "Open", "High", "Low", "Close", "AdjustedClose", "Volume",
	"DataAvailableAtUtc", "ProviderRevisionId",
)
DATE_FILE = "long_history_session_dates.txt"
MANIFEST_FILE = "long_history_source_manifest.v1.json"
DELAYED_TIMESTAMP = "2023-01-03T23:00:00Z"
ANCHORS = {
	180: "2022-09-21",
	249: "2022-12-29",
	251: "2023-01-03",
	272: "2023-02-02",
	511: "2024-01-18",
	512: "2024-01-19",
	513: "2024-01-22",
	514: "2024-01-23",
	515: "2024-01-24",
	516: "2024-01-25",
}
FIXTURE_IDS = tuple(f"L{number:02d}" for number in range(1, 16))
VARIANTS = ("baseline", "compressed-d180", "delayed-d249")


class FixtureVerificationError(ValueError):
	"""Raised when frozen source evidence differs from its deterministic oracle."""


def _nth_weekday(year: int, month: int, weekday: int, occurrence: int) -> date:
	first = date(year, month, 1)
	offset = (weekday - first.weekday()) % 7
	return first + timedelta(days=offset + (occurrence - 1) * 7)


def _last_weekday(year: int, month: int, weekday: int) -> date:
	last = date(year, month + 1, 1) - timedelta(days=1) if month < 12 else date(year, 12, 31)
	return last - timedelta(days=(last.weekday() - weekday) % 7)


def _easter_sunday(year: int) -> date:
	a = year % 19
	b, c = divmod(year, 100)
	d, e = divmod(b, 4)
	f = (b + 8) // 25
	g = (b - f + 1) // 3
	h = (19 * a + b - d - g + 15) % 30
	i, k = divmod(c, 4)
	l = (32 + 2 * e + 2 * i - h - k) % 7
	m = (a + 11 * h + 22 * l) // 451
	month = (h + l - 7 * m + 114) // 31
	day = (h + l - 7 * m + 114) % 31 + 1
	return date(year, month, day)


def calendar_holidays(year: int) -> set[date]:
	"""Reimplement the documented us-equity/1.0 recurring closure rules."""
	holidays: set[date] = set()
	for holiday_year in range(year - 1, year + 2):
		new_year = date(holiday_year, 1, 1)
		if new_year.weekday() == 6:
			holidays.add(new_year + timedelta(days=1))
		elif new_year.weekday() != 5:
			holidays.add(new_year)
		if holiday_year >= 1998:
			holidays.add(_nth_weekday(holiday_year, 1, 0, 3))
		holidays.add(_nth_weekday(holiday_year, 2, 0, 3))
		holidays.add(_easter_sunday(holiday_year) - timedelta(days=2))
		holidays.add(_last_weekday(holiday_year, 5, 0))
		for month, day_number, enabled in (
			(6, 19, holiday_year >= 2022), (7, 4, True), (12, 25, True),
		):
			if not enabled:
				continue
			actual = date(holiday_year, month, day_number)
			observed = actual + timedelta(days=-1 if actual.weekday() == 5 else 1 if actual.weekday() == 6 else 0)
			holidays.add(observed)
		holidays.add(_nth_weekday(holiday_year, 9, 0, 1))
		holidays.add(_nth_weekday(holiday_year, 11, 3, 4))
	return {holiday for holiday in holidays if holiday.year == year}


def generate_session_dates() -> list[str]:
	start = date(2022, 1, 3)
	exceptional = {date.fromisoformat(item) for item in EXCEPTIONAL_CLOSURES}
	dates: list[str] = []
	current = start
	while len(dates) < DATE_COUNT:
		if current.weekday() < 5 and current not in calendar_holidays(current.year) and current not in exceptional:
			dates.append(current.isoformat())
		current += timedelta(days=1)
	return dates


def canonical_date_bytes(dates: list[str]) -> bytes:
	return ("".join(f"{session_date}\n" for session_date in dates)).encode("ascii")


def _round6(value: float) -> Decimal:
	return Decimal(str(value)).quantize(Decimal("0.000001"), rounding=ROUND_HALF_EVEN)


def xorshift32_values(seed: int, count: int, modulus: int, center: int) -> list[int]:
	state = seed
	output: list[int] = []
	for _ in range(count):
		state ^= (state << 13) & 0xFFFFFFFF
		state &= 0xFFFFFFFF
		state ^= state >> 17
		state &= 0xFFFFFFFF
		state ^= (state << 5) & 0xFFFFFFFF
		state &= 0xFFFFFFFF
		output.append((state % modulus) - center)
	return output


def generate_values(fixture_id: str, count: int = HISTORY_COUNT) -> list[Decimal]:
	if fixture_id not in FIXTURE_IDS:
		raise ValueError(f"Unsupported fixture ID: {fixture_id}")
	streams: dict[str, list[int]] = {
		"L11": xorshift32_values(0xD1D1D1D1, count, 2001, 1000),
		"L12": xorshift32_values(0x1D0A11CE, count, 2001, 1000),
		"L13": xorshift32_values(0xA21D1D1D, count, 601, 300),
	}
	irregular = streams.get(fixture_id, [0] * count)
	values: list[Decimal] = []
	for s in range(count):
		if fixture_id == "L01":
			value = Decimal(100)
		elif fixture_id == "L02":
			value = Decimal(100) + Decimal("0.25") * s
		elif fixture_id == "L03":
			value = Decimal(180) - Decimal("0.25") * s
		elif fixture_id == "L04":
			value = Decimal(120 + (2 if s % 2 == 0 else -2))
		elif fixture_id == "L05":
			value = Decimal(120) + _round6(4 * math.sin(2 * math.pi * s / 20))
		elif fixture_id == "L06":
			trig = 3 * math.sin(2 * math.pi * s / 18) + 2 * math.cos(2 * math.pi * s / 7)
			value = Decimal(130) + _round6(trig)
		elif fixture_id == "L07":
			value = Decimal(130 + (40 if s == 150 else -30 if s == 160 else 25 if s == 320 else 0))
		elif fixture_id == "L08":
			value = Decimal(128 if s >= 150 else 120)
		elif fixture_id == "L09":
			value = Decimal(110) + Decimal("0.25") * min(s, 150) - Decimal("0.25") * max(s - 150, 0)
		elif fixture_id == "L10":
			value = Decimal(120) + Decimal("0.10") * s + _round6(2 * math.sin(2 * math.pi * s / 16))
		elif fixture_id == "L11":
			value = Decimal(125) + _round6(3 * math.sin(2 * math.pi * s / 20)) + Decimal(irregular[s]) / 100
		elif fixture_id == "L12":
			event = Decimal(12 if s == 150 else -8 if s == 163 else 0)
			value = Decimal(110) + Decimal("0.08") * s + _round6(3 * math.sin(2 * math.pi * s / 18)) + Decimal(irregular[s]) / 100 + event
		elif fixture_id == "L13":
			value = Decimal(140) + Decimal(irregular[s]) / 100
		elif fixture_id == "L14":
			value = Decimal(120) + Decimal("0.05") * s + Decimal(6 if s >= 210 else 0)
		else:  # L15
			value = Decimal(130 + (30 if s == 80 else -20 if s == 300 else 0))
		values.append(value.quantize(Decimal("0.000001"), rounding=ROUND_HALF_EVEN))
	return values


def _variant_filename(fixture_id: str, variant: str) -> str:
	suffix = {"baseline": "", "compressed-d180": "-compressed-d180", "delayed-d249": "-delayed-d249"}[variant]
	return f"{fixture_id}{suffix}.csv"


def _physical_row(ordinal: int, variant: str) -> int | None:
	if variant == "compressed-d180":
		if ordinal == 180:
			return None
		return ordinal + (2 if ordinal < 180 else 1)
	return ordinal + 2


def _eligible_coordinate(ordinal: int, variant: str) -> int | None:
	if variant == "compressed-d180":
		if ordinal == 180:
			return None
		return ordinal if ordinal < 180 else ordinal - 1
	return ordinal


def render_csv(fixture_id: str, variant: str, dates: list[str], values: list[Decimal]) -> bytes:
	if variant not in VARIANTS:
		raise ValueError(f"Unsupported variant: {variant}")
	text = io.StringIO(newline="")
	writer = csv.writer(text, lineterminator="\n")
	writer.writerow(CSV_HEADER)
	for s in range(HISTORY_COUNT):
		if _physical_row(s, variant) is None:
			continue
		value = values[s]
		available = DELAYED_TIMESTAMP if variant == "delayed-d249" and s == 249 else f"{dates[s]}T22:00:00Z"
		writer.writerow((
			dates[s], f"{value:.6f}", f"{value + Decimal(1):.6f}", f"{value - Decimal(1):.6f}",
			f"{value:.6f}", f"{value:.6f}", "1000", available,
			f"aetherion.synthetic.long-window.v1:{s:04d}",
		))
	return text.getvalue().encode("utf-8")


def _row_mapping(variant: str, dates: list[str]) -> list[dict[str, Any]]:
	return [
		{
			"scheduledOrdinal": s,
			"sessionDate": dates[s],
			"expectedPhysicalSourceRow": _physical_row(s, variant),
			"eligibleObservationCoordinate": _eligible_coordinate(s, variant),
		}
		for s in range(HISTORY_COUNT)
	]


def _build_bundle() -> tuple[bytes, dict[str, bytes], dict[str, Any]]:
	dates = generate_session_dates()
	date_bytes = canonical_date_bytes(dates)
	files: dict[str, bytes] = {}
	source_entries: list[dict[str, Any]] = []
	values_by_fixture = {fixture_id: generate_values(fixture_id) for fixture_id in FIXTURE_IDS}
	for fixture_id in FIXTURE_IDS:
		for variant in VARIANTS:
			filename = _variant_filename(fixture_id, variant)
			content = render_csv(fixture_id, variant, dates, values_by_fixture[fixture_id])
			files[filename] = content
			source_entries.append({
				"fixtureId": fixture_id,
				"variantId": variant,
				"csvFile": filename,
				"csvSha256": hashlib.sha256(content).hexdigest(),
				"csvBytes": len(content),
				"omittedScheduledOrdinal": 180 if variant == "compressed-d180" else None,
				"availabilityOverride": {
					"scheduledOrdinal": 249,
					"availableAtUtc": DELAYED_TIMESTAMP,
				} if variant == "delayed-d249" else None,
				"expectedSourceRowMapping": _row_mapping(variant, dates),
				"prospectiveTargetDates": dates[HISTORY_COUNT:],
			})
	date_hash = hashlib.sha256(date_bytes).hexdigest()
	manifest: dict[str, Any] = {
		"schema": SCHEMA,
		"schemaVersion": 1,
		"evidenceScope": "deterministic source fixtures only; no numerical study or production code executed",
		"calendar": {
			"identifier": CALENDAR_ID,
			"version": CALENDAR_VERSION,
			"exceptionalClosures": list(EXCEPTIONAL_CLOSURES),
			"startOnOrAfter": "2022-01-03",
			"scheduledSessionCount": DATE_COUNT,
			"sourceHistoryOrdinalRange": [0, HISTORY_COUNT - 1],
			"prospectiveTargetOrdinalRange": [HISTORY_COUNT, DATE_COUNT - 1],
			"dateListFile": DATE_FILE,
			"dateListSha256": date_hash,
			"dateListBytes": len(date_bytes),
			"anchors": {str(ordinal): dates[ordinal] for ordinal in ANCHORS},
		},
		"sourceContract": {
			"csvHeader": list(CSV_HEADER),
			"valuePrecision": "six decimal places",
			"normalAvailability": "22:00:00Z on the session date",
			"revisionIdPattern": "aetherion.synthetic.long-window.v1:{scheduledOrdinal:04d}",
			"baselinePhysicalSourceRow": "scheduledOrdinal + 2 (one header row)",
			"sourceRowsOnlyThroughOrdinal": HISTORY_COUNT - 1,
			"targetsAreMetadataOnly": True,
			"datasetFingerprint": {"status": "pending-production-import", "value": None},
			"importIdentity": {"status": "pending-production-import", "value": None},
			"derivableAuthoritativeSourceFields": [
				"calendar identifier/version, exceptional closure, ordered session dates and canonical date-list SHA-256",
				"CSV header and column order, UTF-8/no-BOM/LF encoding, exact CSV bytes and SHA-256",
				"fixture ID, source variant descriptor, scheduled ordinal, session date, generated value, availability, revision ID",
				"expected physical-source-row mapping and eligible-observation coordinate (including compressed omission)",
				"five prospective target dates; no target price rows",
			],
			"productionIdentityLimitation": "Dataset fingerprint and import identity are not inferred from source bytes; resolving them requires the production import contract/path, which this source-only utility does not run.",
		},
		"fixtureFormula": {
			"generatorVersion": GENERATOR_VERSION,
			"ordinalRange": [0, HISTORY_COUNT - 1],
			"xorshiftGenerator": "aetherion.a2.synthetic.xorshift32.v1",
			"trigRounding": "binary64 sin/cos component rounded to six decimals, midpoint-to-even",
			"trigRuntimeLimitation": "Python math.sin/cos and the accepted .NET Math.Sin/Cos contract are binary64 runtime implementations; source import is independently checked against the .NET reference implementation, but cross-runtime libm results are not asserted bit-identical before six-decimal rounding.",
			"regularValueComponents": "exact decimal arithmetic; no clipping",
		},
		"sources": source_entries,
	}
	return date_bytes, files, manifest


def _canonical_manifest_bytes(manifest: dict[str, Any]) -> bytes:
	return (json.dumps(manifest, ensure_ascii=False, indent=2) + "\n").encode("utf-8")


def generate_bundle(output_dir: Path) -> None:
	date_bytes, source_files, manifest = _build_bundle()
	output_dir.mkdir(parents=True, exist_ok=True)
	(output_dir / DATE_FILE).write_bytes(date_bytes)
	for filename, content in source_files.items():
		(output_dir / filename).write_bytes(content)
	(output_dir / MANIFEST_FILE).write_bytes(_canonical_manifest_bytes(manifest))


def _verify_calendar(dates_bytes: bytes) -> list[str]:
	dates = generate_session_dates()
	if dates_bytes != canonical_date_bytes(dates):
		raise FixtureVerificationError("canonical date list differs (including encoding, order, or LF terminator)")
	if len(dates) != DATE_COUNT or len(set(dates)) != DATE_COUNT:
		raise FixtureVerificationError("calendar does not contain 517 unique scheduled sessions")
	for ordinal, expected_date in ANCHORS.items():
		if dates[ordinal] != expected_date:
			raise FixtureVerificationError(f"calendar anchor D{ordinal} differs: {dates[ordinal]}")
	return dates


def _verify_csv(filename: str, content: bytes, dates: list[str], values: list[Decimal], variant: str) -> None:
	if content.startswith(b"\xef\xbb\xbf") or b"\r" in content:
		raise FixtureVerificationError(f"{filename}: expected UTF-8 without BOM and LF-only line endings")
	try:
		rows = list(csv.reader(io.StringIO(content.decode("utf-8"), newline="")))
	except (UnicodeDecodeError, csv.Error) as error:
		raise FixtureVerificationError(f"{filename}: invalid UTF-8 CSV: {error}") from error
	if not rows or tuple(rows[0]) != CSV_HEADER:
		raise FixtureVerificationError(f"{filename}: unexpected CSV header")
	expected_ordinals = [s for s in range(HISTORY_COUNT) if _physical_row(s, variant) is not None]
	if len(rows) != len(expected_ordinals) + 1:
		raise FixtureVerificationError(f"{filename}: wrong data row count")
	for row, s in zip(rows[1:], expected_ordinals):
		value = values[s]
		availability = DELAYED_TIMESTAMP if variant == "delayed-d249" and s == 249 else f"{dates[s]}T22:00:00Z"
		expected = (
			dates[s], f"{value:.6f}", f"{value + Decimal(1):.6f}", f"{value - Decimal(1):.6f}",
			f"{value:.6f}", f"{value:.6f}", "1000", availability,
			f"aetherion.synthetic.long-window.v1:{s:04d}",
		)
		if tuple(row) != expected:
			raise FixtureVerificationError(f"{filename}: row for scheduled ordinal {s} differs")


def validate_bundle(date_bytes: bytes, manifest_bytes: bytes, source_files: dict[str, bytes]) -> None:
	dates = _verify_calendar(date_bytes)
	try:
		manifest = json.loads(manifest_bytes.decode("utf-8"))
	except (UnicodeDecodeError, json.JSONDecodeError) as error:
		raise FixtureVerificationError(f"manifest is not valid UTF-8 JSON: {error}") from error
	expected_date_bytes, expected_sources, expected_manifest = _build_bundle()
	if date_bytes != expected_date_bytes:
		raise FixtureVerificationError("date list does not match independently generated calendar")
	if manifest != expected_manifest:
		raise FixtureVerificationError("manifest fields, mappings, hashes, targets, anchors, or pending identities differ")
	if manifest_bytes != _canonical_manifest_bytes(manifest):
		raise FixtureVerificationError("manifest is not canonical UTF-8 JSON with LF line endings")
	if set(source_files) != set(expected_sources):
		missing = sorted(set(expected_sources) - set(source_files))
		extra = sorted(set(source_files) - set(expected_sources))
		raise FixtureVerificationError(f"source file inventory differs; missing={missing}, extra={extra}")
	values_by_fixture = {fixture_id: generate_values(fixture_id) for fixture_id in FIXTURE_IDS}
	for entry in expected_manifest["sources"]:
		filename = entry["csvFile"]
		content = source_files[filename]
		if len(content) != entry["csvBytes"] or hashlib.sha256(content).hexdigest() != entry["csvSha256"]:
			raise FixtureVerificationError(f"{filename}: CSV byte count or SHA-256 differs")
		if content != expected_sources[filename]:
			raise FixtureVerificationError(f"{filename}: CSV bytes differ from canonical serialization")
		_verify_csv(filename, content, dates, values_by_fixture[entry["fixtureId"]], entry["variantId"])


def verify_bundle(input_dir: Path) -> None:
	date_bytes = (input_dir / DATE_FILE).read_bytes()
	manifest_bytes = (input_dir / MANIFEST_FILE).read_bytes()
	_, expected_sources, _ = _build_bundle()
	actual_csv_names = {path.name for path in input_dir.glob("*.csv")}
	if actual_csv_names != set(expected_sources):
		missing = sorted(set(expected_sources) - actual_csv_names)
		extra = sorted(actual_csv_names - set(expected_sources))
		raise FixtureVerificationError(f"source CSV inventory differs; missing={missing}, extra={extra}")
	source_files = {filename: (input_dir / filename).read_bytes() for filename in expected_sources}
	validate_bundle(date_bytes, manifest_bytes, source_files)


def _main(argv: list[str] | None = None) -> int:
	parser = argparse.ArgumentParser(description="Freeze or independently verify A2.1.2.2a.3.1 source fixtures (no study execution).")
	subparsers = parser.add_subparsers(dest="command", required=True)
	generate_parser = subparsers.add_parser("generate", help="write the deterministic date list, CSVs, and JSON manifest")
	generate_parser.add_argument("output_dir", type=Path, help="directory to create or update with frozen source artifacts")
	verify_parser = subparsers.add_parser("verify", help="recompute and verify all frozen source evidence")
	verify_parser.add_argument("input_dir", type=Path, help="directory containing the date list, manifest, and 45 CSVs")
	args = parser.parse_args(argv)
	if args.command == "generate":
		generate_bundle(args.output_dir)
		print(f"Generated 45 source CSVs and calendar/manifest evidence in {args.output_dir}")
	else:
		verify_bundle(args.input_dir)
		print("Verified 45 source CSVs, 517 calendar dates, all formulas, variants, mappings, hashes, anchors, and pending production identities.")
	return 0


if __name__ == "__main__":
	try:
		raise SystemExit(_main())
	except (OSError, FixtureVerificationError, ValueError) as error:
		print(f"A2.1.2.2a.3.1 fixture-source failure: {error}", file=sys.stderr)
		raise SystemExit(1)
