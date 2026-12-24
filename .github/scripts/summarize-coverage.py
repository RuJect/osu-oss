"""Summarize Cobertura line coverage for osu!oss subsystems.

The script intentionally reports line coverage only and never enforces a
threshold. Baseline comparison is informational so coverage can be tracked
without blocking existing work.
"""

import argparse
import hashlib
import json
from pathlib import Path
import sys
import xml.etree.ElementTree as ET

DEFAULT_CONFIG = Path(__file__).with_name("coverage-subsystems.json")


def load_subsystems(path):
    with open(path, encoding="utf-8") as file:
        data = json.load(file)
    subsystems = data.get("subsystems")
    if not isinstance(subsystems, dict) or not subsystems:
        raise ValueError(f"{path}: expected a non-empty 'subsystems' object")
    for name, prefixes in subsystems.items():
        if not isinstance(name, str) or not name:
            raise ValueError(f"{path}: subsystem names must be non-empty strings")
        if not isinstance(prefixes, list) or not prefixes or not all(isinstance(prefix, str) and prefix for prefix in prefixes):
            raise ValueError(f"{path}: subsystem '{name}' must list non-empty path prefixes")
    return subsystems


def discover_coverage_files(inputs):
    files = []
    for value in inputs:
        path = Path(value)
        if path.is_file():
            files.append(path)
        elif path.is_dir():
            files.extend(sorted(path.rglob("*.cobertura.xml")))
        else:
            raise FileNotFoundError(f"Coverage input does not exist: {path}")
    unique = []
    seen_paths = set()
    seen_digests = set()
    for path in files:
        resolved = path.resolve()
        if resolved in seen_paths:
            continue
        seen_paths.add(resolved)
        digest = hashlib.sha256()
        with open(resolved, "rb") as file:
            for chunk in iter(lambda: file.read(1024 * 1024), b""):
                digest.update(chunk)
        digest_value = digest.hexdigest()
        if digest_value in seen_digests:
            continue
        seen_digests.add(digest_value)
        unique.append(path)
    return unique


def normalize_filename(filename):
    normalized = filename.replace("\\", "/")
    while normalized.startswith("./"):
        normalized = normalized[2:]
    return normalized


def aggregate_files(coverage_files):
    """Return {filename: {line_number: hit_count}} across all reports."""
    result = {}
    for path in coverage_files:
        try:
            root = ET.parse(path).getroot()
        except ET.ParseError as error:
            raise ValueError(f"Could not parse Cobertura report {path}: {error}") from error
        for cls in root.findall(".//class"):
            filename = cls.get("filename")
            if not filename:
                continue
            filename = normalize_filename(filename)
            lines = result.setdefault(filename, {})
            for line in cls.findall("./lines/line"):
                number = line.get("number")
                if number is None:
                    continue
                try:
                    line_number = int(number)
                    hits = int(line.get("hits", "0"))
                except ValueError:
                    continue
                lines[line_number] = max(lines.get(line_number, 0), hits)
    return result


def summarize(files_by_line, subsystems):
    summary = {}
    for name, prefixes in subsystems.items():
        covered = 0
        valid = 0
        for filename, lines in files_by_line.items():
            if not any(filename == prefix or filename.startswith(prefix) for prefix in prefixes):
                continue
            valid += len(lines)
            covered += sum(1 for hits in lines.values() if hits > 0)
        summary[name] = {
            "covered_lines": covered,
            "valid_lines": valid,
            "line_coverage": round(covered / valid * 100, 2) if valid else None,
        }
    return summary


def summarize_totals(summary):
    covered = sum(item["covered_lines"] for item in summary.values())
    valid = sum(item["valid_lines"] for item in summary.values())
    return {
        "covered_lines": covered,
        "valid_lines": valid,
        "line_coverage": round(covered / valid * 100, 2) if valid else None,
    }


def format_coverage(value):
    return "n/a" if value is None else f"{value:.2f}%"


def format_delta(current, baseline):
    if current is None or baseline is None:
        return "n/a"
    delta = current - baseline
    if abs(delta) < 0.005:
        return "0.00 pp"
    return f"{delta:+.2f} pp"


def load_baseline(path):
    if path is None:
        return None
    with open(path, encoding="utf-8") as file:
        data = json.load(file)
    if not isinstance(data.get("subsystems", {}), dict):
        raise ValueError(f"{path}: expected a 'subsystems' object")
    return data


def render_markdown(summary, baseline, report_count):
    lines = [
        "## Coverage by subsystem",
        "",
        f"Line coverage from **{report_count}** Cobertura report(s). No hard threshold is enforced.",
        "",
    ]
    if baseline is None:
        lines.append("| Subsystem | Covered | Valid | Line coverage |")
        lines.append("| --- | ---: | ---: | ---: |")
    else:
        lines.append("| Subsystem | Covered | Valid | Line coverage | vs baseline |")
        lines.append("| --- | ---: | ---: | ---: | ---: |")
    for name, item in summary.items():
        row = (
            f"| {name} | {item['covered_lines']} | {item['valid_lines']} | "
            f"{format_coverage(item['line_coverage'])} |"
        )
        if baseline is not None:
            baseline_item = baseline.get("subsystems", {}).get(name, {})
            row += f" {format_delta(item['line_coverage'], baseline_item.get('line_coverage'))} |"
        lines.append(row)
    totals = summarize_totals(summary)
    total_row = (
        f"| **Total (configured subsystems)** | {totals['covered_lines']} | "
        f"{totals['valid_lines']} | {format_coverage(totals['line_coverage'])} |"
    )
    if baseline is not None:
        baseline_total = baseline.get("total", {})
        total_row += f" {format_delta(totals['line_coverage'], baseline_total.get('line_coverage'))} |"
    lines.append(total_row)
    lines.append("")
    lines.append("Excluded/known gaps are documented in `docs/dev/coverage.md`.")
    return "\n".join(lines) + "\n"


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--input",
        action="append",
        required=True,
        help="Cobertura XML file or directory containing *.cobertura.xml (repeatable).",
    )
    parser.add_argument("--config", default=str(DEFAULT_CONFIG), help="Subsystem path configuration JSON.")
    parser.add_argument("--baseline", help="Optional previous coverage-summary JSON for informational deltas.")
    parser.add_argument("--output", help="Write Markdown summary to this file.")
    parser.add_argument("--json", dest="json_output", help="Write machine-readable summary JSON to this file.")
    args = parser.parse_args(argv)

    try:
        subsystems = load_subsystems(Path(args.config))
        coverage_files = discover_coverage_files(args.input)
        if not coverage_files:
            raise FileNotFoundError("No *.cobertura.xml coverage reports were found in the provided inputs.")
        files_by_line = aggregate_files(coverage_files)
        summary = summarize(files_by_line, subsystems)
        baseline = load_baseline(Path(args.baseline)) if args.baseline else None
        markdown = render_markdown(summary, baseline, len(coverage_files))
        result = {
            "reports": len(coverage_files),
            "subsystems": summary,
            "total": summarize_totals(summary),
        }
        if args.output:
            Path(args.output).write_text(markdown, encoding="utf-8")
        if args.json_output:
            Path(args.json_output).write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
        sys.stdout.write(markdown)
        return 0
    except (OSError, ValueError, json.JSONDecodeError, ET.ParseError) as error:
        print(f"error: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
