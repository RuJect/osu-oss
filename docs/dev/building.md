# Building osu!oss

Install the .NET SDK specified in [global.json](../../global.json), Git, and the desktop runtime dependencies for osu!lazer, including SDL3, graphics, and audio support. Use a C compiler appropriate for your platform.

- On **Linux**, install GCC or Clang and the libseccomp runtime and development headers. On Debian or Ubuntu, install `build-essential` and `libseccomp-dev`.
- On **Windows**, open a Developer PowerShell with MSVC available. For MinGW-w64, pass `-p:AuthRedirectShimWindowsToolchain=mingw` to the build command.
- On **macOS**, install the Xcode Command Line Tools for Clang.

These commands clone the source from Forgejo and run the desktop client.

```sh
git clone https://git.ruject.fun/RuJect/osu-oss.git
cd osu-oss
dotnet restore
dotnet run --project osu.Desktop -c Release
```

For local development, use `-c Debug`. On Linux with Nix, `nix develop` provides the SDK, compiler, and runtime libraries. The shell also includes `run-osu` to start a Release build.

On first launch, wait for the authentication files to finish downloading, then restart the client. Project-specific configuration, themes, scripts, and cached authentication files live in the `osu-oss` folder inside the osu! data directory.

See the [deployment tool documentation](../../tools/osu-deploy/README.md) for packaging.

## Local checks

Use the desktop solution filter for the same build and test targets as CI.

```sh
dotnet restore osu.Desktop.slnf
dotnet build -c Debug -warnaserror osu.Desktop.slnf -p:EnforceCodeStyleInBuild=true
dotnet test osu.Desktop.slnf --no-build -m:1
```

For a smaller run, target the relevant test project and pass a `--filter` expression to `dotnet test`. For Android and iOS, install the matching .NET workload and use `osu.Android.slnf` or `osu.iOS.slnf`.

CI runs three test shards on separate runners for each OS and threading mode.
To reproduce one shard after building, run
`python .github/scripts/run-test-shard.py game-heavy-visual` (or
`game-remaining` / `other-projects`). Add `--list-tests` to see which tests it
selects. The unfiltered local command above still runs the full desktop suite.

## Android debug APK

With the .NET 10 SDK, a JDK, and the Android SDK installed, run:

```sh
dotnet workload install android
dotnet build osu.Android/osu.Android.csproj -c Debug -t:SignAndroidPackage -p:AndroidPackageFormats=apk
```

The debug-signed APK is under `osu.Android/bin/Debug/`. CI makes it available as the `osuoss-android-arm64-debug` artifact. GitHub releases and nightly prereleases also include `osuoss-android-arm64-debug.apk` alongside the desktop downloads. The ARM64 APK does not use or bundle auth blobs and is not a supported login build.

The APK is for manual installation. A debug signing key can differ between builds, so Android may require uninstalling an existing build before installing a newer APK. Back up any local data before uninstalling.

See [CONTRIBUTING.md](../../CONTRIBUTING.md) for where to send changes.
