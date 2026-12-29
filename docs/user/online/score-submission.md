# Score submission

osu!oss adds local score submission controls under **Settings -> Online -> Score Submission**. They decide whether the client attempts to submit a score after play. They do not change how the server judges a score, and they do not make a modified client acceptable to the official osu! servers.

> [!WARNING]
> osu!oss connects to the official osu! servers by bypassing integrity checks, which violates the osu! terms of service and can result in account restrictions, including a permanent ban. Blocking score submission locally reduces exposure but does not make online play with a modified client safe. See [Authentication](authentication.md).

![Score submission settings](../images/online/score-submission.png)

<!-- Screenshot: Settings -> Online -> Score Submission with all four options visible. -->

## Options

**Disable score submission** prevents any score from being submitted to the online store. Scores remain in local storage. This is the strongest local off switch and is off by default.

**Block incompatible mod score submission** prevents submission when the score uses mods that are mutually incompatible. Official servers reject such scores, and submitting them can look like custom client behavior. This option is on by default.

**Block out-of-range mod score submission** prevents submission when a mod setting is outside its normal range. Out-of-range settings require **Allow out-of-range mod settings** under **Settings -> Gameplay -> Mods** and are treated as unusual by servers. This option is on by default.

**Block unsuccessful score submission** prevents submission of failed or incomplete scores, for example scores from quitting or failing mid-play. This option is off by default.

Scores played with plugin mods or osu!blender are local-only regardless of these options. Server-side rules can reject a score for other reasons, and these options cannot detect every reason a server might reject or flag a score.

## Related settings

Score submission works alongside the active server and authentication mode. If authentication is disabled, signed requests do not work and online submission will fail. See [Servers](servers.md) and [Authentication](authentication.md). For local-only play, consider also turning on [Integrity Mode](integrity-mode.md).
