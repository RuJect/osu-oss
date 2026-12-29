# Installation

Desktop builds are published on [GitHub Releases](https://github.com/RuJect/osu-oss/releases). Builds marked **Pre-release** are nightlies and contain `-nightly.` in the version.

| Platform | Support tier | File to look for |
| --- | --- | --- |
| Windows x64 | Primary | `osuoss-setup.exe` |
| Linux x64 | Primary | `osuoss.AppImage` |
| macOS (Apple Silicon or Intel) | Secondary | The `.app` ZIP for your architecture |
| Android arm64 | Experimental | `osuoss-android-arm64-debug.apk` |

Release assets can vary between builds. If your platform is missing, check an earlier release or [build from source](../../dev/building.md). iOS and other architectures are not supported.

## Windows

Run `osuoss-setup.exe` and follow the installer. Windows and Linux builds use Velopack, so future updates can be installed from inside the client.

## Linux

Mark the AppImage as executable before launching it:

```sh
chmod +x osuoss.AppImage
./osuoss.AppImage
```

The AppImage includes the runtime it needs. If the client does not start, check that the file is executable and that you downloaded the x64 build.

## macOS

Extract the archive and open the `.app`. macOS builds are distributed as archives, so updates are installed by downloading a newer archive and replacing the application.

## Android

The Android build is an experimental debug APK. It installs under the package ID `org.ruject.osu`, so it can be installed alongside official osu!lazer.

Older osu!oss APKs used the package ID `sh.ppy.osulazer`. Android treats that package as a different app, and its app data does not move automatically. Back up anything you want to keep before uninstalling an older build.

See [Android](../android.md) for platform limitations and scripting details.
