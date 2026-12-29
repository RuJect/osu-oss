# First launch

The first launch shows the usual osu!lazer setup screens. After those are complete, osu!oss shows its own setup overlay and asks how the client should authenticate with the game server.

![osu!oss setup overlay](../images/getting-started/setup-overlay.png)

<!-- Screenshot: osu!oss setup overlay with the warning and authentication choices. -->

> [!WARNING]
> Custom osu!lazer builds cannot officially submit scores to the official Bancho server. osu!oss adds unofficial authentication mechanisms that let you play online, but they violate the osu! terms of service and may lead to your account being restricted, including a permanent ban. The authentication options are disabled by default. Use them at your own risk.

## Authentication choices

The overlay offers up to three choices. You can change the choice later under **Settings -> Extras -> Bancho Authorization**.

**Use proprietary blobs** downloads the official proprietary game files and uses them to sign requests. The official files can update at any time and may start detecting osu!oss. This option requires a restart before it takes effect.

**Use Android spoofing** signs requests locally using the canonical Android token generation. It needs no downloaded files and does not use the proprietary module. It is not fully known how servers react to desktop scores signed with Android tokens. This option requires a restart before it takes effect.

**Keep authentication disabled** leaves request signing at the stock behavior. You can still install beatmaps and play locally, but online features that need signed requests will not work. No restart is required.

![Keep authentication disabled](../images/getting-started/offline-choice.png)

<!-- Screenshot: setup overlay with the Keep authentication disabled footer button visible. -->

## Playing offline

For offline play, choose **Keep authentication disabled**. You do not need to sign in, download authentication files, or restart the client.

If you enable an authentication mode, the client may need to download authentication files before it can sign in. The setup overlay shows a notification telling you to restart. After restarting, sign in from the usual account overlay.

## After setup

The osu!oss setup overlay is shown once. If you need to change the authentication mode later, open **Settings -> Extras -> Bancho Authorization**. See [Authentication](../online/authentication.md) for the available modes and the option to clear downloaded files.
