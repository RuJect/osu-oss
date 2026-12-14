# Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
# See the LICENCE file in the repository root for full licence text.

import re
import subprocess
import sys

FIELD = "\x1f"
FORMAT = FIELD.join(
    (
        "%h",
        "%H",
        "%an",
        "%ae",
        "%s",
        "%(trailers:key=Co-authored-by,valueonly,unfold,separator=%x1f)",
    )
)
AUTHOR = re.compile(r"^(?P<name>.*) <(?P<email>[^<>]+)>$")

# Subject prefix of merge commits created by `.forgejo/scripts/sync-upstream.py`.
# Upstream history is merged in to preserve ancestry, but upstream commits are not this repository's changelog entries.
UPSTREAM_SYNC_SUBJECT = "Sync ppy/osu to "


def format_author(name, email):
    return f"[{name}](mailto:{email})"


def parse_coauthor(trailer):
    trailer = trailer.strip()
    match = AUTHOR.match(trailer)
    if not match:
        return format_author(trailer, "")
    return format_author(match["name"], match["email"])


def excluded_upstream_revisions(range_spec):
    merges = subprocess.run(
        ("git", "log", "--merges", "--fixed-strings", f"--grep={UPSTREAM_SYNC_SUBJECT}", "--format=%H", range_spec, "--"),
        check=True,
        capture_output=True,
        text=True,
    ).stdout.split()

    revisions = []

    for merge in merges:
        upstream = subprocess.run(
            ("git", "rev-parse", "--verify", f"{merge}^2"),
            check=True,
            capture_output=True,
            text=True,
        ).stdout.strip()
        revisions.append(f"^{upstream}")

    return revisions


def main():
    range_spec, server_url, repository = sys.argv[1:4]

    log = subprocess.run(
        ("git", "log", "--no-merges", f"--format={FORMAT}", range_spec, *excluded_upstream_revisions(range_spec), "--"),
        check=True,
        capture_output=True,
        text=True,
    ).stdout

    print("## Changes")
    print()

    for record in log.splitlines():
        fields = record.split(FIELD)
        short, commit, name, email, subject = fields[:5]
        coauthors = [parse_coauthor(value) for value in fields[5:] if value.strip()]
        authors = ", ".join([format_author(name, email), *coauthors])
        print(f"- [`{short}`]({server_url}/{repository}/commit/{commit}) {subject} (by {authors})")


if __name__ == "__main__":
    main()
