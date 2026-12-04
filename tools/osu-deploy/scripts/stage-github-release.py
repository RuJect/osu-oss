# Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
# See the LICENCE file in the repository root for full licence text.

import json
import shutil
import sys
from pathlib import Path


builds, output = map(Path, sys.argv[1:])
output.mkdir()

platforms = (
    ("win-x64", "win", "-win-Setup.exe", "osuoss-setup.exe"),
    ("linux-x64", "linux-x64", "-linux-x64.AppImage", "osuoss.AppImage"),
    ("osx-x64", "osx-x64", "-osx-x64-Portable.zip", "osuoss.app.Intel.zip"),
    ("osx-arm64", "osx-arm64", "-osx-arm64-Portable.zip", "osuoss.app.Apple.Silicon.zip"),
)

for rid, channel, installer_suffix, installer_name in platforms:
    directory = builds / f"osuoss-{rid}"
    manifest = json.loads((directory / f"assets.{channel}.json").read_text(encoding="utf-8-sig"))
    filenames = {asset["RelativeFileName"] for asset in manifest}
    installers = [name for name in filenames if name.endswith(installer_suffix)]
    if len(installers) != 1:
        raise ValueError(f"{rid}: expected one installer, got {installers}")

    # Packing may restore an older full package to build deltas. Only publish
    # the assets listed by this build, and restrict the update feed to match.
    feed_name = f"releases.{channel}.json"
    feed = json.loads((directory / feed_name).read_text(encoding="utf-8-sig"))
    feed["Assets"] = [asset for asset in feed["Assets"] if asset["FileName"] in filenames]
    packages = {name for name in filenames if name.endswith(".nupkg")}
    if {asset["FileName"] for asset in feed["Assets"]} != packages:
        raise ValueError(f"{rid}: update feed does not match the built packages")
    full_packages = [asset for asset in feed["Assets"] if asset["FileName"].endswith("-full.nupkg")]
    if len(full_packages) != 1:
        raise ValueError(f"{rid}: expected one full update package")

    for name in sorted(filenames):
        destination = output / (installer_name if name == installers[0] else name)
        if destination.exists():
            raise ValueError(f"{rid}: duplicate release asset {destination.name}")
        shutil.move(directory / name, destination)

    (output / feed_name).write_text(json.dumps(feed) + "\n", encoding="utf-8")
    if channel == "win":
        # Match the Windows migration feed produced by Velopack's GitHub uploader.
        package = full_packages[0]
        (output / "RELEASES").write_text(
            "{SHA1} {FileName} {Size}".format(**package), encoding="utf-8-sig"
        )

# Android is a standalone APK, not a Velopack package with an update feed.
apk_name = "osuoss-android-arm64-debug.apk"
shutil.move(builds / "osuoss-android-arm64" / apk_name, output / apk_name)
