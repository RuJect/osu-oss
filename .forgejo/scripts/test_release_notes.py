"""Exercise release note generation with upstream sync merges."""

import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

SCRIPT = Path(__file__).parents[2] / "tools" / "osu-deploy" / "scripts" / "generate-release-notes.py"


class ReleaseNotesTest(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)
        self.env = os.environ.copy()
        self.env.update({
            "GIT_AUTHOR_NAME": "Tester",
            "GIT_AUTHOR_EMAIL": "tester@example.com",
            "GIT_COMMITTER_NAME": "Tester",
            "GIT_COMMITTER_EMAIL": "tester@example.com",
            "GIT_CONFIG_NOSYSTEM": "1",
        })
        self.git("init", "--initial-branch=master")
        self.git("config", "user.name", "Tester")
        self.git("config", "user.email", "tester@example.com")

    def git(self, *args):
        return subprocess.run(
            ("git", "-c", "commit.gpgSign=false", "-c", "tag.gpgSign=false", *args),
            cwd=self.root,
            env=self.env,
            check=True,
            capture_output=True,
            text=True,
        ).stdout.strip()

    def commit(self, name, message):
        (self.root / name).write_text(message)
        self.git("add", "--", name)
        self.git("commit", "-m", message)
        return self.git("rev-parse", "HEAD")

    def notes(self, revision_range):
        return subprocess.run(
            (sys.executable, str(SCRIPT), revision_range, "https://git.invalid", "fork/repo"),
            cwd=self.root,
            env=self.env,
            check=True,
            capture_output=True,
            text=True,
        ).stdout

    def test_upstream_sync_merge_is_not_in_changelog(self):
        base = self.commit("base.txt", "initial")
        self.git("switch", "-c", "upstream")
        self.commit("upstream-1.txt", "upstream one")
        self.commit("upstream-2.txt", "upstream two")
        self.git("switch", "master")
        self.commit("local.txt", "local change")
        self.git("merge", "--no-ff", "-m", "Sync ppy/osu to 0123456789ab", "upstream")
        self.commit("after.txt", "local after sync")

        notes = self.notes(f"{base}..HEAD")

        self.assertIn("local change", notes)
        self.assertIn("local after sync", notes)
        self.assertNotIn("upstream one", notes)
        self.assertNotIn("upstream two", notes)

    def test_regular_merges_remain_in_changelog(self):
        base = self.commit("base.txt", "initial")
        self.git("switch", "-c", "feature")
        self.commit("feature.txt", "feature change")
        self.git("switch", "master")
        self.commit("local.txt", "local change")
        self.git("merge", "--no-ff", "-m", "Merge branch 'feature'", "feature")

        notes = self.notes(f"{base}..HEAD")

        self.assertIn("feature change", notes)
        self.assertIn("local change", notes)


if __name__ == "__main__":
    unittest.main()
