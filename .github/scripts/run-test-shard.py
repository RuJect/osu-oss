"""Run one desktop CI test shard against an existing Debug build."""

import argparse
import json
from pathlib import Path
import subprocess
from tempfile import NamedTemporaryFile

ROOT = Path(__file__).resolve().parents[2]
SOLUTION = ROOT / "osu.Desktop.slnf"
COVERAGE_SETTINGS = ROOT / ".github" / "coverage.runsettings"
GAME_PROJECT = "osu.Game.Tests/osu.Game.Tests.csproj"

# Summed fixture durations from Windows MultiThreaded run #39: about 787 s
# for these namespaces versus 764 s for the rest of osu.Game.Tests.
# https://github.com/RuJect/osu-oss/actions/runs/47298553333
HEAVY_NAMESPACES = (
    "osu.Game.Tests.Visual.Gameplay.",
    "osu.Game.Tests.Visual.Multiplayer.",
    "osu.Game.Tests.Visual.Navigation.",
    "osu.Game.Tests.Visual.SongSelect.",
)


def run_tests(project, args, test_filter=None):
    command = ["dotnet", "test", str(project), "--no-build", "-m:1"]
    settings = ["NUnit.ConsoleOut=0"]
    if args.list_tests:
        command.append("--list-tests")
        settings.append("NUnit.DisplayName=FullName")
    else:
        command.extend(["--logger", f"trx;LogFileName=TestResults-{args.result_suffix}.trx"])
    if test_filter:
        command.extend(["--filter", test_filter])
        settings.append("RunConfiguration.TreatNoTestsAsError=true")
    if args.collect_coverage and not args.list_tests:
        command.extend(["--collect", "XPlat Code Coverage", "--settings", str(COVERAGE_SETTINGS)])
    return subprocess.call([*command, "--", *settings], cwd=ROOT)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("shard", choices=("game-heavy-visual", "game-remaining", "other-projects"))
    parser.add_argument("--result-suffix", default="local")
    parser.add_argument("--list-tests", action="store_true")
    parser.add_argument("--collect-coverage", action="store_true", help="Collect Cobertura line coverage alongside TRX results.")
    args = parser.parse_args()

    if args.shard != "other-projects":
        # Exact complements: any new fixture goes in one shard automatically.
        include = args.shard == "game-heavy-visual"
        operator, joiner = ("~", "|") if include else ("!~", "&")
        test_filter = joiner.join(f"FullyQualifiedName{operator}{name}" for name in HEAVY_NAMESPACES)
        return run_tests(ROOT / GAME_PROJECT, args, test_filter)

    # Reuse the desktop project list, omitting only the already-sharded test
    # project. Write beside the original so relative solution paths still work.
    solution = json.loads(SOLUTION.read_text(encoding="utf-8-sig"))
    projects = solution["solution"]["projects"]
    remaining = [p for p in projects if p.replace("\\", "/") != GAME_PROJECT]
    if len(remaining) != len(projects) - 1:
        raise SystemExit(f"Expected exactly one {GAME_PROJECT} in {SOLUTION.name}")
    solution["solution"]["projects"] = remaining
    with NamedTemporaryFile(mode="w", encoding="utf-8", suffix=".slnf", dir=ROOT, delete=False) as file:
        json.dump(solution, file)
        filters = Path(file.name)
    try:
        return run_tests(filters, args)
    finally:
        filters.unlink()


if __name__ == "__main__":
    raise SystemExit(main())
