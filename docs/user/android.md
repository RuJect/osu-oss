# Android

The Android build of osu!oss is an experimental debug APK with limited functionality. See [Installation](getting-started/installation.md#android) for the download and package details, and [Platform support](../../README.md#platform-support) for the supported platform tiers.

## Installation and updates

The APK installs under the package ID `org.ruject.osu`, so it can be installed alongside official osu!lazer. Older osu!oss APKs used the package ID `sh.ppy.osulazer`; Android treats that as a different app and does not move app data automatically. Back up anything you want to keep before uninstalling an older build.

The debug signing key can differ between builds, so Android may require uninstalling an existing copy before installing a newer APK. Back up local data before uninstalling.

## Platform limitations

- The published ARM64 APK does not bundle or use the desktop authentication files and is not a supported login build. See [Authentication](online/authentication.md).
- Third-party plugins are not loaded on Android. Built-in plugins and the system scripting host are available when Integrity Mode is off. See [Plugins](extending/plugins.md).
- JavaScript scripting is off by default, and CLR access is off by default. The desktop and Android settings use separate storage keys, so enabling scripting in one client does not enable it in the other.
- [Integrity Mode](online/integrity-mode.md) disables plugins and scripting just as on desktop.

## Scripting on Android

Open **Settings -> Extras -> Scripting**, turn on **Enable JavaScript scripting**, then tap **Open scripting console**. The console has touch controls:

- **Keyboard** shows or hides the soft keyboard.
- **Save As** saves the current script under a name.
- **Run** runs the current script.
- **Reload** reloads scripts from the scripts folder.

![Scripting console on Android](images/android/scripting-console.png)

<!-- Screenshot: Scripting console on Android with the Keyboard, Save As, Run, and Reload controls visible. -->

You can place existing scripts in `/sdcard/Android/data/org.ruject.osu/files/osu-oss/scripts/` (for example via ADB when your device permits it), then tap **Reload** in the console. Android may kill the game process without a normal shutdown, so do not rely on `on_exit.js` to save data.

The full scripting API and limits are described in [JavaScript scripting](extending/scripting.md). See [Shortcuts and file locations](reference/shortcuts-and-paths.md) for the app data locations.
