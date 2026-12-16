import argparse
import csv
import gzip
import hashlib
import io
import json
import shutil
import subprocess
import tempfile
from pathlib import Path
from typing import Callable


MANIFEST_NAME = "analysis_manifest.v1.json"
NUMERIC_TABLE = "numeric_validation.csv.gz"
REPORT_RELATIVE_PATH = Path("Aetherion/docs/evidence/FD5/FD5_3_SCIENTIFIC_REPORT_R1.md")


def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def read_table(path: Path) -> tuple[list[str], list[dict[str, str]]]:
    decoded = gzip.decompress(path.read_bytes()).decode("utf-8")
    reader = csv.DictReader(io.StringIO(decoded, newline=""))
    if reader.fieldnames is None:
        raise ValueError(f"CSV header missing from {path.name}.")
    return list(reader.fieldnames), list(reader)


def write_table(path: Path, fields: list[str], rows: list[dict[str, str]]) -> tuple[bytes, bytes]:
    output = io.StringIO(newline="")
    writer = csv.DictWriter(output, fieldnames=fields, lineterminator="\n", extrasaction="raise")
    writer.writeheader()
    writer.writerows(rows)
    decoded = output.getvalue().encode("utf-8")
    raw = gzip.compress(decoded, mtime=0)
    path.write_bytes(raw)
    return raw, decoded


def write_manifest(path: Path, manifest: dict) -> None:
    content = (json.dumps(manifest, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    path.write_bytes(content)


def rebind_artifact(manifest: dict, name: str, raw: bytes, decoded: bytes, row_count: int) -> None:
    record = next(item for item in manifest["artifacts"] if item["path"] == name)
    record["raw_sha256"] = sha256(raw)
    record["raw_bytes"] = len(raw)
    record["decoded_sha256"] = sha256(decoded)
    record["decoded_bytes"] = len(decoded)
    record["row_count"] = row_count


def mutate_numeric_field(field: str, value: str) -> Callable[[list[str], list[dict[str, str]], dict], None]:
    def apply(fields: list[str], rows: list[dict[str, str]], manifest: dict) -> None:
        if field not in fields or not rows:
            raise ValueError(f"Numeric field {field!r} is unavailable.")
        rows[0][field] = value

    return apply


def mutate_numeric_inventory(kind: str) -> Callable[[list[str], list[dict[str, str]], dict], None]:
    def apply(fields: list[str], rows: list[dict[str, str]], manifest: dict) -> None:
        counts = manifest["counts"]
        if kind == "reordered":
            rows[0], rows[1] = rows[1], rows[0]
        elif kind == "unexpected":
            rows[0]["check_id"] = "UNAUTHORIZED_CHECK"
        elif kind == "missing":
            rows.pop()
            counts["numeric_validation_rows"] = len(rows)
        elif kind == "extra":
            extra = dict(rows[-1])
            extra["subject_id"] = "UNAUTHORIZED_SUBJECT"
            rows.append(extra)
            counts["numeric_validation_rows"] = len(rows)
        else:
            raise ValueError(f"Unknown numeric inventory mutation {kind}.")

    return apply


def mutate_fixture_definition(fields: list[str], rows: list[dict[str, str]], manifest: dict) -> None:
    fixture = rows[0]
    fixture["formula_reference"] = "unauthorized-adversarial-fixture-definition"
    manifest_fixture = next(item for item in manifest["fixture_inventory"] if item["fixture_id"] == fixture["fixture_id"])
    manifest_fixture["formula_reference"] = fixture["formula_reference"]


def mutate_warmup(fields: list[str], rows: list[dict[str, str]], manifest: dict) -> None:
    row = next(item for item in rows if item["fixture_id"] == "L10" and item["representation_id"] == "P" and item["sample_index"] == "0")
    row["value"] = format(float(row["value"]) + 0.125, ".17g")


def mutate_preprocessing(fields: list[str], rows: list[dict[str, str]], manifest: dict) -> None:
    row = next(item for item in rows if "/D-MEAN/" in item["configuration_id"] and item["representation_id"] == "D")
    row["value"] = format(float(row["value"]) + 0.125, ".17g")


def mutate_fit_diagnostics(fields: list[str], rows: list[dict[str, str]], manifest: dict) -> None:
    rows[0]["condition_number"] = "999999999"


def mutate_consistent_level_shift(package: Path, manifest: dict) -> None:
    representation_name = "representation_samples.csv.gz"
    reconstruction_name = "reconstruction_samples.csv.gz"
    numeric_name = NUMERIC_TABLE

    representation_fields, representations = read_table(package / representation_name)
    configuration = next(row for row in read_table(package / "study_configurations.csv.gz")[1]
                         if row["removed_component_id"] == "D-MEAN")
    configuration_id = configuration["configuration_id"]
    delta = 0.125
    for row in representations:
        if row["configuration_id"] == configuration_id and row["representation_id"] in {"P", "S", "D"}:
            row["value"] = format(float(row["value"]) + delta, ".17g")
    raw, decoded = write_table(package / representation_name, representation_fields, representations)
    rebind_artifact(manifest, representation_name, raw, decoded, len(representations))

    reconstruction_fields, reconstructions = read_table(package / reconstruction_name)
    affected_outputs = set()
    for row in reconstructions:
        if row["configuration_id"] == configuration_id and row["output_id"].endswith("/RT3"):
            row["value_real"] = format(float(row["value_real"]) + delta, ".17g")
            affected_outputs.add(row["output_id"])
    if not affected_outputs:
        raise ValueError(f"No restored RT3 outputs found for {configuration_id}.")
    raw, decoded = write_table(package / reconstruction_name, reconstruction_fields, reconstructions)
    rebind_artifact(manifest, reconstruction_name, raw, decoded, len(reconstructions))

    numeric_fields, numeric_rows = read_table(package / numeric_name)
    representation_check = next(row for row in numeric_rows
                                if row["check_id"] == "REPRESENTATION_IDENTITY" and row["subject_id"] == configuration_id)
    representation_check["observed_value"] = "0"
    representation_check["absolute_error"] = "0"
    raw, decoded = write_table(package / numeric_name, numeric_fields, numeric_rows)
    rebind_artifact(manifest, numeric_name, raw, decoded, len(numeric_rows))


def mutate_report(name: str, report: bytes) -> bytes:
    text = report.decode("utf-8")
    if name == "changed-count":
        import re
        text, count = re.subn(r"(\| New configurations \| )(\d+)( \|)", lambda match: f"{match.group(1)}{int(match.group(2)) + 1}{match.group(3)}", text, count=1)
        if count != 1:
            raise ValueError("Could not locate the canonical configuration count.")
    elif name == "changed-numeric-claim":
        lines = text.splitlines()
        index = next((i for i, line in enumerate(lines) if line.startswith("| Smoothing |")), None)
        if index is None:
            raise ValueError("Could not locate the canonical smoothing comparison.")
        cells = lines[index].split("|")
        cells[-2] = " forged-range "
        lines[index] = "|".join(cells)
        text = "\n".join(lines) + "\n"
    elif name == "changed-interpretation":
        original = "These finite reconstruction results do not establish forecasting capability or predictive superiority."
        changed = "These finite reconstruction results establish forecasting capability and predictive superiority."
        if original not in text:
            raise ValueError("Could not locate the canonical interpretation statement.")
        text = text.replace(original, changed, 1)
    elif name == "omitted-limitation":
        original = "The package is eligible only for architectural review. Do not create an accepted-complete anchor, merge to main, or begin FD5.4.\n"
        if original not in text:
            raise ValueError("Could not locate the canonical limitation statement.")
        text = text.replace(original, "", 1)
    elif name == "unsupported-conclusion":
        text += "\nThe results prove predictive superiority of RM3 for future forecasts.\n"
    else:
        raise ValueError(f"Unknown report mutation {name}.")
    return text.encode("utf-8")


def run_verifier(verifier: Path, package: Path, report: Path, repo_root: Path) -> subprocess.CompletedProcess[str]:
    return subprocess.run(
        ["dotnet", str(verifier), "--study", "fd5.3", "--package", str(package), "--report", str(report),
         "--repo-root", str(repo_root), "--mode", "package-only"],
        cwd=repo_root,
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
        check=False,
    )


def validate_rejection(name: str, expected_reason: str, expected_terms: tuple[str, ...], result: subprocess.CompletedProcess[str]) -> dict:
    output = (result.stdout + "\n" + result.stderr).strip()
    lowered = output.lower()
    passed = result.returncode != 0
    actual = "rejected" if passed else "accepted"
    if passed and expected_terms and not any(term in lowered for term in expected_terms):
        passed = False
        actual = "rejected-for-unexpected-reason"
    if "raw artifact binding mismatch" in lowered or "decoded artifact binding mismatch" in lowered:
        passed = False
        actual = "rejected-on-stale-artifact-hash"
    return {
        "name": name,
        "expected_rejection_reason": expected_reason,
        "actual_verifier_result": actual,
        "expectation_met": passed,
        "exit_code": result.returncode,
        "diagnostic": output[-6000:],
    }


def main() -> None:
    parser = argparse.ArgumentParser(description="Exercise public FD5.3 package-only verification against hash-rebound adversarial packages.")
    parser.add_argument("--verifier", required=True, type=Path)
    parser.add_argument("--package", required=True, type=Path)
    parser.add_argument("--report", required=True, type=Path)
    parser.add_argument("--repo-root", required=True, type=Path)
    parser.add_argument("--results", required=True, type=Path)
    args = parser.parse_args()

    verifier = args.verifier.resolve()
    package = args.package.resolve()
    report = args.report.resolve()
    repo_root = args.repo_root.resolve()
    results_path = args.results.resolve()
    if report != (repo_root / REPORT_RELATIVE_PATH).resolve():
        raise ValueError("Report path must be the frozen FD5.3 repository report path.")

    results: list[dict] = []

    def persist_results() -> None:
        results_path.parent.mkdir(parents=True, exist_ok=True)
        results_path.write_text(json.dumps({"verification_mode": "package-only", "cases": results}, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    original_report = report.read_bytes()
    baseline = run_verifier(verifier, package, report, repo_root)
    if baseline.returncode != 0:
        raise RuntimeError(f"Unmodified campaign package failed package-only verification: {(baseline.stdout + baseline.stderr)[-6000:]}")
    results.append({"name": "unmodified-package-before", "actual_verifier_result": "passed", "exit_code": 0})
    persist_results()

    artifact_cases: list[tuple[str, str, Callable[[list[str], list[dict[str, str]], dict], None], tuple[str, ...]]] = []
    for field, value in [
        ("expected_value", "123.456"),
        ("observed_value", "123.456"),
        ("absolute_error", "123.456"),
        ("tolerance", "1"),
        ("unit", "forged-unit"),
        ("status", "fail"),
        ("detail", "unauthorized validation detail"),
        ("observed_value", "\\N"),
        ("observed_value", "NaN"),
    ]:
        label = "nullability" if value == "\\N" else "invalid-numeric" if value == "NaN" else f"changed-{field}"
        artifact_cases.append((f"F1-{label}", f"independent numeric reconciliation rejects changed {field}", mutate_numeric_field(field, value), ("numeric",)))
    for kind in ("reordered", "unexpected"):
        artifact_cases.append((f"F1-{kind}-inventory", "frozen numeric record identity and canonical order reject the rebound inventory",
                               mutate_numeric_inventory(kind), ("numeric",)))
    for kind in ("missing", "extra"):
        artifact_cases.append((f"F1-{kind}-inventory", "frozen manifest and numeric record inventory reject the rebound row count",
                               mutate_numeric_inventory(kind), ("manifest",)))

    for name, reason, mutation, terms in artifact_cases:
        with tempfile.TemporaryDirectory(prefix="fd53-adversary-") as temporary:
            case_package = Path(temporary) / "package"
            shutil.copytree(package, case_package)
            manifest_path = case_package / MANIFEST_NAME
            manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
            fields, rows = read_table(case_package / NUMERIC_TABLE)
            mutation(fields, rows, manifest)
            raw, decoded = write_table(case_package / NUMERIC_TABLE, fields, rows)
            rebind_artifact(manifest, NUMERIC_TABLE, raw, decoded, len(rows))
            write_manifest(manifest_path, manifest)
            result = run_verifier(verifier, case_package, report, repo_root)
            results.append(validate_rejection(name, reason, terms, result))
            persist_results()

    report_cases = [
        ("F2-changed-count", "independent canonical report reconstruction rejects changed inventory claims", ("report",)),
        ("F2-changed-numeric-claim", "independent canonical report reconstruction rejects changed numerical summaries", ("report",)),
        ("F2-changed-interpretation", "independent canonical report reconstruction rejects altered scientific interpretation", ("report",)),
        ("F2-omitted-limitation", "independent canonical report reconstruction rejects omitted limitations", ("report",)),
        ("F2-unsupported-conclusion", "independent canonical report reconstruction rejects unsupported conclusions", ("report",)),
    ]
    for name, reason, terms in report_cases:
        with tempfile.TemporaryDirectory(prefix="fd53-adversary-") as temporary:
            case_package = Path(temporary) / "package"
            shutil.copytree(package, case_package)
            manifest_path = case_package / MANIFEST_NAME
            manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
            changed_report = mutate_report(name.removeprefix("F2-"), original_report)
            manifest["report_copy"]["raw_sha256"] = sha256(changed_report)
            manifest["report_copy"]["byte_length"] = len(changed_report)
            write_manifest(manifest_path, manifest)
            try:
                report.write_bytes(changed_report)
                result = run_verifier(verifier, case_package, report, repo_root)
            finally:
                report.write_bytes(original_report)
            results.append(validate_rejection(name, reason, terms, result))
            persist_results()

    fixture_cases = [
        ("F3-fixture-definition", "independent fixture contract rejects a hash-rebound unauthorized formula", mutate_fixture_definition, ("fixture",)),
        ("F3-causal-warmup", "independent source and support reconstruction rejects altered observed-series input", mutate_warmup, ("fixture", "representation")),
        ("F3-preprocessing", "independent preprocessing reconstruction rejects a changed removed component", mutate_preprocessing, ("fixture", "representation")),
        ("F3-fit-diagnostics", "independent normalized-design reconciliation rejects altered fit diagnostics", mutate_fit_diagnostics, ("fit",)),
    ]
    for name, reason, mutation, terms in fixture_cases:
        with tempfile.TemporaryDirectory(prefix="fd53-adversary-") as temporary:
            case_package = Path(temporary) / "package"
            shutil.copytree(package, case_package)
            manifest_path = case_package / MANIFEST_NAME
            manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
            artifact_name = "fixture_provenance.csv.gz" if name == "F3-fixture-definition" else "fit_diagnostics.csv.gz" if name == "F3-fit-diagnostics" else "representation_samples.csv.gz"
            fields, rows = read_table(case_package / artifact_name)
            mutation(fields, rows, manifest)
            if name == "F3-fixture-definition":
                manifest_fixture = next(item for item in manifest["fixture_inventory"] if item["fixture_id"] == rows[0]["fixture_id"])
                manifest_fixture["formula_reference"] = rows[0]["formula_reference"]
            raw, decoded = write_table(case_package / artifact_name, fields, rows)
            rebind_artifact(manifest, artifact_name, raw, decoded, len(rows))
            write_manifest(manifest_path, manifest)
            result = run_verifier(verifier, case_package, report, repo_root)
            results.append(validate_rejection(name, reason, terms, result))
            persist_results()

    with tempfile.TemporaryDirectory(prefix="fd53-adversary-") as temporary:
        case_package = Path(temporary) / "package"
        shutil.copytree(package, case_package)
        manifest_path = case_package / MANIFEST_NAME
        manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
        mutate_consistent_level_shift(case_package, manifest)
        write_manifest(manifest_path, manifest)
        result = run_verifier(verifier, case_package, report, repo_root)
        results.append(validate_rejection(
            "F3-consistent-downstream-unauthorized-level-shift",
            "independent fixture reconstruction rejects an unauthorized input even though its P/S/D relation, residual-derived spectra, and correspondingly restored RT3 outputs remain internally consistent",
            ("fixture", "representation"),
            result,
        ))
        persist_results()

    if report.read_bytes() != original_report:
        report.write_bytes(original_report)
        raise RuntimeError("The canonical campaign report was not restored after report adversaries.")
    final_baseline = run_verifier(verifier, package, report, repo_root)
    if final_baseline.returncode != 0:
        raise RuntimeError(f"Unmodified campaign package failed final package-only verification: {(final_baseline.stdout + final_baseline.stderr)[-6000:]}")
    results.append({"name": "unmodified-package-after", "actual_verifier_result": "passed", "exit_code": 0})

    persist_results()
    rejected = sum(result.get("actual_verifier_result") == "rejected" for result in results)
    failed = [result["name"] for result in results if result.get("expectation_met") is False]
    print(json.dumps({"cases": len(results), "adversaries_rejected": rejected, "unmodified_package_passed": True, "results": str(results_path), "failed_expectations": failed}, indent=2))
    if failed:
        raise RuntimeError(f"Public package-only adversarial validation failed: {', '.join(failed)}")


if __name__ == "__main__":
    main()
