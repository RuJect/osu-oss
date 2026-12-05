# Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
# See the LICENCE file in the repository root for full licence text.

import re
import subprocess
import sys
import tempfile
from pathlib import Path
from zipfile import ZipFile


linux_dependencies = re.compile(
    r"^(?:ld-linux[^/]*|lib(?:c|m|dl|pthread|rt|resolv|stdc\+\+|gcc_s)\.so\.\d+(?:\.\d+)*)$"
)
required = {f"lib/arm64-v8a/{name}.so" for name in ("libbass", "libbassmix", "libbass_fx")}
errors = []

with ZipFile(sys.argv[1]) as apk, tempfile.TemporaryDirectory() as work:
    libraries = [entry for entry in apk.namelist() if entry.startswith("lib/") and entry.endswith(".so")]
    errors.extend(f"Missing Android audio library: {entry}" for entry in sorted(required.difference(libraries)))

    local_file = Path(work) / "library.so"
    for entry in libraries:
        local_file.write_bytes(apk.read(entry))
        elf = subprocess.run(["readelf", "--dynamic", "--version-info", local_file], capture_output=True, text=True, check=True)
        needed = re.findall(r"\(NEEDED\).*?\[([^\]]+)\]", elf.stdout)
        incompatible = sorted(dependency for dependency in needed if linux_dependencies.fullmatch(dependency))

        if incompatible:
            errors.append(f"{entry}: GNU/Linux dependencies: {', '.join(incompatible)}")
        elif re.search(r"\bGLIBC_", elf.stdout):
            errors.append(f"{entry}: requires GNU libc symbol versions")

if errors:
    sys.exit("\n".join(errors))

print(f"Verified Android audio libraries and ELF dependencies of {len(libraries)} native libraries")
