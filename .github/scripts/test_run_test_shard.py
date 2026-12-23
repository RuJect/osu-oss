"""Tests for desktop test shard command construction."""

import importlib.util
from pathlib import Path
import sys
import unittest
from unittest import mock

SCRIPT = Path(__file__).with_name("run-test-shard.py")
spec = importlib.util.spec_from_file_location("run_test_shard", SCRIPT)
run_test_shard = importlib.util.module_from_spec(spec)
spec.loader.exec_module(run_test_shard)


class RunTestShardTest(unittest.TestCase):
    def invoke(self, argv):
        calls = []

        def fake_call(command, cwd):
            calls.append((command, cwd))
            return 0

        with mock.patch.object(run_test_shard.subprocess, "call", side_effect=fake_call), \
                mock.patch.object(sys, "argv", ["run-test-shard.py", *argv]):
            result = run_test_shard.main()
        self.assertEqual(result, 0)
        self.assertEqual(len(calls), 1)
        return calls[0]

    def test_collect_coverage_uses_repository_runsettings(self):
        command, cwd = self.invoke([
            "game-remaining",
            "--result-suffix", "Linux-SingleThread-game-remaining",
            "--collect-coverage",
        ])

        self.assertEqual(cwd, run_test_shard.ROOT)
        self.assertIn("--logger", command)
        self.assertIn("--collect", command)
        self.assertEqual(command[command.index("--collect") + 1], "XPlat Code Coverage")
        self.assertIn("--settings", command)
        self.assertEqual(command[command.index("--settings") + 1], str(run_test_shard.COVERAGE_SETTINGS))
        self.assertTrue(run_test_shard.COVERAGE_SETTINGS.is_file())
        self.assertIn("--", command)

    def test_list_tests_does_not_collect_coverage(self):
        command, _ = self.invoke([
            "game-heavy-visual",
            "--list-tests",
            "--collect-coverage",
        ])

        self.assertIn("--list-tests", command)
        self.assertNotIn("--collect", command)


if __name__ == "__main__":
    unittest.main()
