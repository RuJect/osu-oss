# Authentication

osu!oss connects to the official osu! servers by modifying the official client and bypassing its integrity checks. Custom osu!lazer builds cannot officially submit scores to the official Bancho server. The authentication options in osu!oss are unofficial and disabled by default.

> [!WARNING]
> The authentication options violate the osu! terms of service and may result in your account being restricted, including a permanent ban. Use them at your own risk.

## Authentication mode

Open **Settings -> Extras -> Bancho Authorization** and choose an **Authentication mode**. The selected mode takes effect after restarting the client. The mode is also chosen during [first launch](../getting-started/first-launch.md).

![Bancho Authorization settings](../images/online/authentication.png)

<!-- Screenshot: Settings -> Extras -> Bancho Authorization with the authentication mode dropdown, informational note, and clear files button visible. -->

The modes are:

- **Disabled** keeps the stock signing behavior. You can still install beatmaps and play locally, but online features that require signed requests will not work. This is the default.
- **Redirect (official auth module)** downloads the official proprietary game files and uses the official authentication module to sign requests. The files are cached in the `auth-blobs` folder inside the `osu-oss` storage folder and must match the running client version. The official files can update at any time and may start detecting osu!oss. This mode is available on desktop only.
- **Android (canonical signing)** signs requests locally using the canonical Android token generation. It needs no downloaded files and does not load the official module. It is not fully known how servers react to desktop scores signed with Android tokens, especially without the touch-device mod.

You can change the mode while the client is running, but the signer is installed before the game starts, so the new mode applies only on the next launch. The settings panel shows a restart note when the selection differs from the active mode.

## Proprietary authentication files

**Clear authentication files and re-download** deletes the cached official files and starts downloading them again for the current version. The button is available only when the official authentication module is in use. The new files are used after a restart. Confirm the dialog to start the download; it cannot be undone.

Downloaded files are stored in the `auth-blobs` folder inside the osu!oss storage folder (`%LOCALAPPDATA%\osu-oss\auth-blobs` on Windows or `~/.local/share/osu-oss/auth-blobs` on Linux and macOS). A version marker records the expected release and file hashes; incomplete or corrupt downloads are not considered ready and are downloaded again when needed.

## Server requirements

Only the official Bancho profile requires the proprietary authentication module. Development, g0v0, and custom servers can work with standard OAuth and never load the proprietary module. See [Servers](servers.md) for the server profiles and their authentication requirements.

## Offline use

Choose **Disabled** to use osu!oss without request signing. You do not need to download authentication files or sign in. Beatmap downloads and other features that do not require signed requests may still work depending on the server. For setup details, see [First launch](../getting-started/first-launch.md).

## Android

The published Android debug APK does not bundle or use the proprietary authentication files and is not a supported login build. See [Android](../android.md).
