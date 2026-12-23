"""Smoke tests for the Cobertura subsystem summary script."""

import importlib.util
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

SCRIPT = Path(__file__).with_name("summarize-coverage.py")
spec = importlib.util.spec_from_file_location("summarize_coverage", SCRIPT)
summarize_coverage = importlib.util.module_from_spec(spec)
spec.loader.exec_module(summarize_coverage)


def coverage_xml(classes):
    """Build a minimal Cobertura document from (filename, [(line, hits)])."""
    class_xml = []
    for filename, lines in classes:
        line_xml = "".join(
            f'<line number="{number}" hits="{hits}"/>' for number, hits in lines
        )
        class_xml.append(
            f'<class name="{filename}" filename="{filename}"><lines>{line_xml}</lines></class>'
        )
    return (
        '<?xml version="1.0" encoding="utf-8"?>'
        '<coverage line-rate="0" branch-rate="0" version="1.9">'
        f'<packages><package name="pkg"><classes>{"".join(class_xml)}</classes></package></packages>'
        "</coverage>"
    )


class SummarizeCoverageTest(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)

    def write_report(self, name, classes):
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(coverage_xml(classes), encoding="utf-8")
        return path

    def test_aggregates_lines_per_subsystem_and_deduplicates_classes(self):
        report = self.write_report("coverage.cobertura.xml", [
            ("osu.Game.API/Plugins/A.cs", [(1, 3), (2, 0)]),
            ("osu.Game.API/Plugins/A.cs", [(1, 1), (3, 0)]),
            ("osu.Game.API.UI/Overlay.cs", [(1, 1)]),
            ("osu.Game.Auth/Signer.cs", [(1, 0), (2, 0), (3, 0), (4, 1)]),
            ("osu.Game/Theming/ThemeManager.cs", [(1, 1), (2, 1), (3, 0)]),
            ("osu.Game/Screens/Upstream.cs", [(1, 1), (2, 1)]),
            ("osu.Game.Rulesets.Osu/OsuRuleset.cs", [(1, 1)]),
        ])
        subsystems = summarize_coverage.load_subsystems(summarize_coverage.DEFAULT_CONFIG)
        files = summarize_coverage.aggregate_files([report])
        summary = summarize_coverage.summarize(files, subsystems)

        self.assertEqual(summary["osu.Game.API"], {
            "covered_lines": 1, "valid_lines": 3, "line_coverage": 33.33,
        })
        self.assertEqual(summary["osu.Game.API.UI"], {
            "covered_lines": 1, "valid_lines": 1, "line_coverage": 100.0,
        })
        self.assertEqual(summary["osu.Game.Auth"], {
            "covered_lines": 1, "valid_lines": 4, "line_coverage": 25.0,
        })
        self.assertEqual(summary["osu.Game (fork)"], {
            "covered_lines": 2, "valid_lines": 3, "line_coverage": 66.67,
        })

    def test_non_configured_files_ignored_and_baseline_delta(self):
        report = self.write_report("coverage.cobertura.xml", [
            ("osu.Game.API/Plugin.cs", [(1, 1), (2, 1)]),
            ("osu.Game/Unrelated.cs", [(1, 0)]),
        ])
        baseline = self.root / "baseline.json"
        baseline.write_text(json.dumps({
            "subsystems": {
                "osu.Game.API": {"line_coverage": 50.0},
                "osu.Game.API.UI": {"line_coverage": 10.0},
            },
            "total": {"line_coverage": 75.0},
        }), encoding="utf-8")
        output = self.root / "summary.md"
        json_output = self.root / "summary.json"
        completed = subprocess.run(
            [
                sys.executable, str(SCRIPT),
                "--input", str(self.root),
                "--baseline", str(baseline),
                "--output", str(output),
                "--json", str(json_output),
            ],
            check=False,
            capture_output=True,
            text=True,
        )

        self.assertEqual(completed.returncode, 0, completed.stderr)
        markdown = output.read_text(encoding="utf-8")
        self.assertIn("| osu.Game.API | 2 | 2 | 100.00% | +50.00 pp |", markdown)
        self.assertIn("| osu.Game.API.UI | 0 | 0 | n/a | n/a |", markdown)
        self.assertIn("| **Total (configured subsystems)** | 2 | 2 | 100.00% | +25.00 pp |", markdown)
        data = json.loads(json_output.read_text(encoding="utf-8"))
        self.assertEqual(data["reports"], 1)
        self.assertEqual(data["total"]["valid_lines"], 2)

    def test_missing_reports_fails_with_clear_error(self):
        completed = subprocess.run(
            [sys.executable, str(SCRIPT), "--input", str(self.root)],
            check=False,
            capture_output=True,
            text=True,
        )
        self.assertEqual(completed.returncode, 1)
        self.assertIn("No *.cobertura.xml coverage reports", completed.stderr)


if __name__ == "__main__":
    unittest.main()
