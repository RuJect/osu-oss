// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

namespace osu.Game.Overlays.OsuOssFirstSetup
{
    /// <summary>
    /// Decides when the osu!oss first-run setup should be displayed.
    /// </summary>
    public static class OsuOssFirstSetupPolicy
    {
        public static bool ShouldShow(bool lazerFirstRunPending, bool osuOssFirstSetupCompleted)
            => !lazerFirstRunPending && !osuOssFirstSetupCompleted;
    }
}
