// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    public static class SpecialSettingsStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.SpecialSettings";

        /// <summary>
        /// "Nothing"
        /// </summary>
        public static LocalisableString AutoSkipNothing => new TranslatableString(getKey(@"auto_skip_nothing"), @"Nothing");

        /// <summary>
        /// "Break times only"
        /// </summary>
        public static LocalisableString AutoSkipBreaksOnly => new TranslatableString(getKey(@"auto_skip_breaks_only"), @"Break times only");

        /// <summary>
        /// "Intro/outro only"
        /// </summary>
        public static LocalisableString AutoSkipIntroOutroOnly => new TranslatableString(getKey(@"auto_skip_intro_outro_only"), @"Intro/outro only");

        /// <summary>
        /// "Break times and intro/outro"
        /// </summary>
        public static LocalisableString AutoSkipBreaksAndIntroOutro => new TranslatableString(getKey(@"auto_skip_breaks_and_intro_outro"), @"Break times and intro/outro");

        /// <summary>
        /// "Disabled"
        /// </summary>
        public static LocalisableString AuthModeOff => new TranslatableString(getKey(@"auth_mode_off"), @"Disabled");

        /// <summary>
        /// "Redirect (official auth module)"
        /// </summary>
        public static LocalisableString AuthModeRedirect => new TranslatableString(getKey(@"auth_mode_redirect"), @"Redirect (official auth module)");

        /// <summary>
        /// "Android (canonical signing)"
        /// </summary>
        public static LocalisableString AuthModeAndroid => new TranslatableString(getKey(@"auth_mode_android"), @"Android (canonical signing)");

        /// <summary>
        /// "Disabled keeps the stock signing behaviour. Redirect uses the official auth module and requires downloaded files. Android signs requests locally and needs no downloads."
        /// </summary>
        public static LocalisableString BanchoAuthorizationInfo => new TranslatableString(getKey(@"bancho_authorization_info"), @"Disabled keeps the stock signing behaviour. Redirect uses the official auth module and requires downloaded files. Android signs requests locally and needs no downloads.");

        /// <summary>
        /// "Bancho Authorization"
        /// </summary>
        public static LocalisableString BanchoAuthorizationHeader => new TranslatableString(getKey(@"bancho_authorization_header"), @"Bancho Authorization");

        /// <summary>
        /// "Authentication mode"
        /// </summary>
        public static LocalisableString AuthModeLabel => new TranslatableString(getKey(@"auth_mode_label"), @"Authentication mode");

        /// <summary>
        /// "Selects how authentication tokens are signed. Requires a restart."
        /// </summary>
        public static LocalisableString AuthModeTooltip => new TranslatableString(getKey(@"auth_mode_tooltip"), @"Selects how authentication tokens are signed. Requires a restart.");

        /// <summary>
        /// "Clear authentication files and re-download"
        /// </summary>
        public static LocalisableString ClearAuthFiles => new TranslatableString(getKey(@"clear_auth_files"), @"Clear authentication files and re-download");

        /// <summary>
        /// "Deletes the cached official files and downloads them again. The new files are used after a restart."
        /// </summary>
        public static LocalisableString ClearAuthFilesTooltip => new TranslatableString(getKey(@"clear_auth_files_tooltip"), @"Deletes the cached official files and downloads them again. The new files are used after a restart.");

        /// <summary>
        /// "This will delete the cached official authentication files and start downloading them again. This cannot be undone. Are you sure?"
        /// </summary>
        public static LocalisableString ClearAuthFilesConfirmation => new TranslatableString(getKey(@"clear_auth_files_confirmation"), @"This will delete the cached official authentication files and start downloading them again. This cannot be undone. Are you sure?");

        /// <summary>
        /// "Only available when the official auth module is in use."
        /// </summary>
        public static LocalisableString ClearAuthFilesUnavailable => new TranslatableString(getKey(@"clear_auth_files_unavailable"), @"Only available when the official auth module is in use.");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
