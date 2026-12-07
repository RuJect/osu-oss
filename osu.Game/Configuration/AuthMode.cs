// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;
using osu.Game.Localisation;

namespace osu.Game.Configuration
{
    /// <summary>
    /// Selects how requests to the active server are signed.
    /// </summary>
    public enum AuthMode
    {
        /// <summary>
        /// Leaves request signing untouched, matching the stock client behaviour.
        /// </summary>
        [LocalisableDescription(typeof(SpecialSettingsStrings), nameof(SpecialSettingsStrings.AuthModeOff))]
        Off,

        /// <summary>
        /// Loads the proprietary auth module into an isolated context and redirects its
        /// integrity measurements to pristine official files. Requires the official auth files.
        /// </summary>
        [LocalisableDescription(typeof(SpecialSettingsStrings), nameof(SpecialSettingsStrings.AuthModeRedirect))]
        Redirect,

        /// <summary>
        /// Signs requests locally using the canonical Android implementation. Does not require
        /// the proprietary module or any downloaded files.
        /// </summary>
        [LocalisableDescription(typeof(SpecialSettingsStrings), nameof(SpecialSettingsStrings.AuthModeAndroid))]
        Android,
    }
}
