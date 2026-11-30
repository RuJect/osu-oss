// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.ComponentModel;

namespace osu.Game.Configuration
{
    /// <summary>
    /// Controls which beats trigger a background flash.
    /// </summary>
    public enum BackgroundFlashTrigger
    {
        /// <summary>
        /// Flash on every beat.
        /// </summary>
        [Description("Every beat")]
        EveryBeat,

        /// <summary>
        /// Flash on every second beat.
        /// </summary>
        [Description("Every 2 beats")]
        EverySecondBeat,

        /// <summary>
        /// Flash on the first beat of every bar.
        /// </summary>
        [Description("Every bar")]
        EveryBar,

        /// <summary>
        /// Flash on every beat, but only during kiai sections.
        /// </summary>
        [Description("Kiai only")]
        KiaiOnly,
    }
}
