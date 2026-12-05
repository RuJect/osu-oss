"""Exercise the sync logic with local Git repositories and a fake Forgejo API."""

import contextlib
import importlib.util
import io
from pathlib import Path
import tempfile
import unittest

spec = importlib.util.spec_from_file_location("sync_upstream", Path(__file__).with_name("sync-upstream.py"))
sync = importlib.util.module_from_spec(spec)
spec.loader.exec_module(sync)


class FakeForgejo(sync.Forgejo):
    def __init__(self):
        self.pulls = []
        self.fail_publish = False

    def request(self, query="", payload=None):
        if payload is None:
            page = int(query.rsplit("=", 1)[1])
            return self.pulls[page - 1:page]
        if self.fail_publish:
            raise OSError("Temporary API failure")
        pr = {
            "head": {"ref": payload["head"], "repo": {"full_name": sync.REPOSITORY}},
            "base": {"ref": payload["base"]},
            "state": "open",
            "number": 1,
            "html_url": "https://forgejo.invalid/pulls/1",
            "body": payload["body"],
        }
        self.pulls.append(pr)
        return pr

    def git_auth(self, url):
        return {}


class SyncTest(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)
        self.fork = self.repository("fork")
        self.commit(self.fork, "shared.txt", "common")
        self.upstream = self.repository("upstream", self.fork.directory)
        self.forgejo = FakeForgejo()

    def repository(self, name, clone=None):
        path = self.root / name
        path.mkdir()
        git = sync.Git(path)
        if clone is None:
            git.run("init", "--initial-branch=master")
        else:
            git.run("clone", str(clone), ".")
        return git

    def commit(self, git, path, value):
        file = git.directory / path
        file.parent.mkdir(parents=True, exist_ok=True)
        file.write_text(value)
        git.run("add", "--", path)
        git.run("commit", "-m", value)
        return git.output("rev-parse", "HEAD")

    def propose(self, publish=False):
        with tempfile.TemporaryDirectory(dir=self.root) as bare, contextlib.redirect_stdout(io.StringIO()) as out:
            sync.propose(sync.Git(bare), self.forgejo, str(self.fork.directory), str(self.upstream.directory), publish)
        return out.getvalue()

    def branches(self):
        return self.fork.output("for-each-ref", "--format=%(refname)", "refs/heads/sync/")

    def test_preview_and_publish_preserve_history(self):
        self.commit(self.upstream, "upstream.txt", "first")
        upstream = self.commit(self.upstream, ".github/workflows/check.yml", "second")
        base = self.commit(self.fork, "fork.txt", "local")
        self.assertIn("2 upstream commits", self.propose())
        self.assertIn("Dry run", self.propose())
        self.assertEqual(self.branches(), "")
        self.assertEqual(self.forgejo.pulls, [])

        branch = f"refs/heads/{sync.PREFIX}{upstream}"
        self.assertIn("Opened", self.propose(True))
        self.assertEqual(self.branches(), branch)
        self.assertEqual(self.fork.output("show", "-s", "--format=%P", branch), f"{base} {upstream}")
        self.assertEqual(self.fork.output("rev-parse", "master"), base)
        self.assertIn("Review required", self.forgejo.pulls[0]["body"])

    def test_single_pr_and_no_reopening_closed_snapshot(self):
        self.commit(self.upstream, "upstream.txt", "first")
        self.propose(True)
        self.assertIn("is open", self.propose(True))
        self.forgejo.pulls[0]["state"] = "closed"
        self.assertIn("is closed", self.propose(True))
        self.forgejo.pulls[0]["state"] = "open"
        self.commit(self.upstream, "upstream.txt", "second")
        self.assertIn("is open", self.propose(True))
        self.assertEqual(len(self.forgejo.pulls), 1)
        self.assertEqual(len(self.branches().splitlines()), 1)
        self.forgejo.pulls[0]["state"] = "closed"
        self.assertIn("Opened", self.propose(True))
        self.assertEqual(len(self.branches().splitlines()), 2)

    def test_recovers_branch_after_api_failure(self):
        self.commit(self.upstream, "upstream.txt", "first")
        self.forgejo.fail_publish = True
        with self.assertRaises(OSError):
            self.propose(True)
        branch = self.branches()
        before = self.fork.output("rev-parse", branch)
        self.forgejo.fail_publish = False
        self.assertIn("Opened", self.propose(True))
        self.assertEqual(self.fork.output("rev-parse", branch), before)

    def test_conflict_does_not_publish(self):
        self.commit(self.upstream, "shared.txt", "upstream conflict")
        self.commit(self.fork, "shared.txt", "fork conflict")
        with contextlib.redirect_stderr(io.StringIO()) as err, self.assertRaisesRegex(RuntimeError, "No branch or PR"):
            self.propose(True)
        self.assertIn("shared.txt", err.getvalue())
        self.assertEqual(self.branches(), "")
        self.assertEqual(self.forgejo.pulls, [])

    def test_no_changes_when_already_synced(self):
        self.commit(self.fork, "fork.txt", "local")
        self.assertIn("Already up to date", self.propose(True))
        self.assertEqual(self.branches(), "")
        self.assertEqual(self.forgejo.pulls, [])


if __name__ == "__main__":
    unittest.main()
