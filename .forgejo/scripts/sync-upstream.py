"""Propose a history-preserving merge from ppy/osu to osu-oss."""

import argparse
import base64
import json
import os
import subprocess
import sys
import tempfile
import urllib.request

BASE = "master"
UPSTREAM = "https://github.com/ppy/osu"
PREFIX = "sync/upstream-"
REPOSITORY = "RuJect/osu-oss"


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        # Do not forward the Forgejo token to a redirected URL.
        return None


class Forgejo:
    def __init__(self, server, token):
        if not server.startswith("https://"):
            raise ValueError("Forgejo requires an HTTPS URL.")
        self.url = f"{server.rstrip('/')}/{REPOSITORY}"
        self.api = f"{server.rstrip('/')}/api/v1/repos/{REPOSITORY}/pulls"
        self.token = token
        self.opener = urllib.request.build_opener(NoRedirect)

    def request(self, query="", payload=None):
        headers = {"Accept": "application/json"}
        if self.token:
            headers["Authorization"] = f"token {self.token}"
        data = None
        if payload is not None:
            headers["Content-Type"] = "application/json"
            data = json.dumps(payload).encode()
        with self.opener.open(urllib.request.Request(self.api + query, data, headers), timeout=30) as response:
            return json.load(response)

    def existing_pr(self, branch):
        page = 1
        while True:
            batch = self.request(f"?state=all&limit=50&page={page}")
            if not batch:
                return None
            for pr in batch:
                head = pr["head"]
                if pr["base"]["ref"] != BASE or not head["ref"].startswith(PREFIX):
                    continue
                if (head.get("repo") or {}).get("full_name", "").lower() != REPOSITORY.lower():
                    continue
                if head["ref"] == branch or pr["state"] == "open":
                    return pr
            page += 1

    def git_auth(self, url):
        encoded = base64.b64encode(f"x-access-token:{self.token}".encode()).decode()
        return {
            "GIT_CONFIG_COUNT": "2",
            "GIT_CONFIG_KEY_0": f"http.{url}.extraHeader",
            "GIT_CONFIG_VALUE_0": f"Authorization: Basic {encoded}",
            "GIT_CONFIG_KEY_1": "http.followRedirects",
            "GIT_CONFIG_VALUE_1": "false",
        }


class Git:
    def __init__(self, directory):
        self.directory = directory

    def run(self, *args, check=True, auth=None):
        env = os.environ.copy()
        for key in ("FORGEJO_TOKEN", "GITHUB_TOKEN", "GITEA_TOKEN"):
            env.pop(key, None)
        env.update({
            "GIT_TERMINAL_PROMPT": "0",
            "GIT_AUTHOR_NAME": "osu!oss upstream sync",
            "GIT_AUTHOR_EMAIL": "upstream-sync@ruject.fun",
            "GIT_COMMITTER_NAME": "osu!oss upstream sync",
            "GIT_COMMITTER_EMAIL": "upstream-sync@ruject.fun",
        })
        env.update(auth or {})
        result = subprocess.run(
            ["git", "-c", "core.hooksPath=/dev/null", *args],
            cwd=self.directory, env=env, text=True, errors="backslashreplace", capture_output=True,
        )
        if check and result.returncode:
            raise RuntimeError(f"git {args[0]} failed ({result.returncode}): {result.stderr.strip()}")
        return result

    def output(self, *args, **kwargs):
        return self.run(*args, **kwargs).stdout.strip()


def propose(git, forgejo, fork_url, upstream_url, publish):
    git.run("init", "--bare", "--quiet")
    git.run("fetch", "--no-tags", fork_url, f"refs/heads/{BASE}:refs/sync/base")
    git.run("fetch", "--no-tags", upstream_url, f"refs/heads/{BASE}:refs/sync/upstream")
    base = git.output("rev-parse", "refs/sync/base")
    upstream = git.output("rev-parse", "refs/sync/upstream")
    common = git.output("merge-base", base, upstream)
    if common == upstream:
        print(f"Already up to date at upstream {upstream}.")
        return

    branch = f"{PREFIX}{upstream}"
    existing = forgejo.existing_pr(branch)
    if existing is not None:
        print(f"Skipping: upstream PR #{existing['number']} is {existing['state']}: {existing['html_url']}")
        return

    # Compute the merge without checking out or running code from upstream.
    result = git.run("merge-tree", "--write-tree", "--name-only", "-z", base, upstream, check=False)
    tree, *details = result.stdout.split("\0")
    if result.returncode == 1:
        paths = details[:details.index("")] if "" in details else details
        print(f"Merge conflict: base {base}, upstream {upstream}.", file=sys.stderr)
        for path in paths:
            print(f"  {path!r}", file=sys.stderr)
        raise RuntimeError("Resolve the conflicts manually. No branch or PR was published.")
    if result.returncode:
        raise RuntimeError(f"git merge-tree failed ({result.returncode}): {result.stderr.strip()}")

    count = git.output("rev-list", "--count", f"{base}..{upstream}")
    compare = f"{UPSTREAM}/compare/{common}...{upstream}"
    print(f"{count} upstream commits for {branch}: {compare}")
    if not publish:
        print("Dry run: no branch or PR published.")
        return

    title = f"Sync ppy/osu to {upstream[:12]}"
    ref = f"refs/heads/{branch}"
    auth = forgejo.git_auth(fork_url)
    remote = git.output("ls-remote", "--refs", fork_url, ref, auth=auth)
    if remote:
        # A previous run may have pushed successfully but failed to open the PR.
        git.run("fetch", "--no-tags", fork_url, ref, auth=auth)
        if git.output("show", "-s", "--format=%T %P", "FETCH_HEAD") != f"{tree} {base} {upstream}":
            raise RuntimeError(f"{branch} already exists with different content. Leaving it untouched.")
    else:
        candidate = git.output("commit-tree", tree, "-p", base, "-p", upstream, "-m", title)
        # An empty lease requires the ref to not exist; it can never overwrite a branch.
        git.run("push", f"--force-with-lease={ref}:", fork_url, f"{candidate}:{ref}", auth=auth)

    workflow_changes = git.output("diff", "--name-only", base, tree, "--", ".forgejo/", ".github/workflows/", ".gitea/")
    body = (
        f"Merge [upstream {BASE}]({compare}) ({count} incoming commits).\n\n"
        f"- osu!oss base: `{base}`\n"
        f"- Upstream snapshot: `{upstream}`\n\n"
        "Use a merge commit (not squash or rebase) to preserve upstream ancestry."
    )
    if workflow_changes:
        body += "\n\n**Review required:** this sync touches CI or automation files."
    pr = forgejo.request(payload={"head": branch, "base": BASE, "title": title, "body": body})
    print(f"Opened {pr['html_url']}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--publish", action="store_true", help="push branch and open a Forgejo pull request")
    args = parser.parse_args()
    token = os.environ.get("FORGEJO_TOKEN") or os.environ.get("GITHUB_TOKEN")
    if args.publish and (os.environ.get("GITHUB_REF") != f"refs/heads/{BASE}" or not token):
        parser.error("Publishing requires the master workflow ref and the built-in Forgejo token.")
    forgejo = Forgejo(os.environ["GITHUB_SERVER_URL"], token)
    with tempfile.TemporaryDirectory(prefix="osu-oss-upstream-") as directory:
        propose(Git(directory), forgejo, f"{forgejo.url}.git", f"{UPSTREAM}.git", args.publish)


if __name__ == "__main__":
    try:
        main()
    except (RuntimeError, ValueError, OSError) as exc:
        sys.exit(str(exc))
