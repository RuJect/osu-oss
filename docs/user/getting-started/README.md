# Getting started

Download a build for your operating system from [GitHub Releases](https://github.com/RuJect/osu-oss/releases). Nightlies have `-nightly.` in the version and are marked **Pre-release**.

| Platform | File to look for |
| --- | --- |
| Windows x64 | `osuoss-setup.exe` |
| Linux x64 | `osuoss.AppImage` |
| macOS | The `.app` ZIP for Apple Silicon or Intel |
| Android ARM64 | `osuoss-android-arm64-debug.apk` |

Release assets can vary between builds. If your platform is missing, check an earlier release or [build from source](../../dev/building.md).

Run the Windows installer, or extract the macOS archive and open the app. On Linux, mark the AppImage executable before launching it.

```sh
chmod +x osuoss.AppImage
./osuoss.AppImage
```

For offline play, choose **Keep Disabled** on the first-launch setup screen. You don't need to sign in, download authentication files, or restart the client.

**Bancho (osu!'s production server):** Use the official osu! client to play on Bancho. Connecting to Bancho with a modified client can lead to account restrictions.

## Updating and finding your files

On Android, osu!oss uses the package ID `org.ruject.osu`. It can be installed alongside official osu!lazer. It installs as a separate app from older osu!oss APKs that used `sh.ppy.osulazer`; their app data does not move automatically. Back up any data you want to keep before uninstalling an older build.

Windows and Linux builds use Velopack for updates. On macOS, download the newer archive and replace the application. The `osu-oss` folder inside the osu! data directory holds fork settings, themes, scripts, plugins, and cached authentication files.

## If something goes wrong

- If the client cannot launch, check that you downloaded the file for your OS and architecture. On Linux, also check executable permissions.
- If a build or update fails, include the exact version, OS, and error in your report. Follow the [contribution guide](../../../CONTRIBUTING.md) and report issues on [Forgejo](https://git.ruject.fun/RuJect/osu-oss/issues).
