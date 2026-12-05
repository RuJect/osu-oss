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


def format_author(name, email):
    return f"[{name}](mailto:{email})"


def parse_coauthor(trailer):
    trailer = trailer.strip()
    match = AUTHOR.match(trailer)
    if not match:
        return format_author(trailer, "")
    return format_author(match["name"], match["email"])


def main():
    range_spec, server_url, repository = sys.argv[1:4]

    log = subprocess.run(
        ("git", "log", "--no-merges", f"--format={FORMAT}", range_spec, "--"),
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
