// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    public static class OsuOssFirstSetupStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.OsuOssFirstSetup";

        /// <summary>
        /// "osu!oss setup"
        /// </summary>
        public static LocalisableString Header => new TranslatableString(getKey(@"header"), @"osu!oss setup");

        /// <summary>
        /// "Choose how osu!oss authenticates with the game server."
        /// </summary>
        public static LocalisableString Description => new TranslatableString(getKey(@"description"), @"Choose how osu!oss authenticates with the game server.");

        /// <summary>
        /// "Custom osu!lazer builds cannot officially submit scores to the official Bancho server."
        /// </summary>
        public static LocalisableString WarningIntro => new TranslatableString(getKey(@"warning_intro"), @"Custom osu!lazer builds cannot officially submit scores to the official Bancho server.");

        /// <summary>
        /// "osu!oss adds UNOFFICIAL authentication mechanisms that let you play the game fully."
        /// </summary>
        public static LocalisableString WarningUnofficial => new TranslatableString(getKey(@"warning_unofficial"), @"osu!oss adds UNOFFICIAL authentication mechanisms that let you play the game fully.");

        /// <summary>
        /// "However, they violate the osu! Terms of Service and may lead to your account being restricted, so they are disabled by default."
        /// </summary>
        public static LocalisableString WarningTos => new TranslatableString(getKey(@"warning_tos"), @"However, they violate the osu! Terms of Service and may lead to your account being restricted, so they are disabled by default.");

        /// <summary>
        /// "Do you want to enable authentication, or leave it disabled?"
        /// </summary>
        public static LocalisableString WarningQuestion => new TranslatableString(getKey(@"warning_question"), @"Do you want to enable authentication, or leave it disabled?");

        /// <summary>
        /// "Proprietary blobs"
        /// </summary>
        public static LocalisableString ProprietaryBlobsTitle => new TranslatableString(getKey(@"proprietary_blobs_title"), @"Proprietary blobs");

        /// <summary>
        /// "The official proprietary game files will be downloaded and used to sign packets. At any moment these files may update and start detecting osu!oss."
        /// </summary>
        public static LocalisableString ProprietaryBlobsDescription => new TranslatableString(getKey(@"proprietary_blobs_description"), @"The official proprietary game files will be downloaded and used to sign packets. At any moment these files may update and start detecting osu!oss.");

        /// <summary>
        /// "Use proprietary blobs"
        /// </summary>
        public static LocalisableString ProprietaryBlobsButton => new TranslatableString(getKey(@"proprietary_blobs_button"), @"Use proprietary blobs");

        /// <summary>
        /// "Android spoofing"
        /// </summary>
        public static LocalisableString AndroidSpoofingTitle => new TranslatableString(getKey(@"android_spoofing_title"), @"Android spoofing");

        /// <summary>
        /// "osu!oss will replicate the canonical Android token generation, with no additional dependencies. It is not fully known how the servers react to desktop scores (without the touch device mod) signed with Android tokens."
        /// </summary>
        public static LocalisableString AndroidSpoofingDescription => new TranslatableString(getKey(@"android_spoofing_description"), @"osu!oss will replicate the canonical Android token generation, with no additional dependencies. It is not fully known how the servers react to desktop scores (without the touch device mod) signed with Android tokens.");

        /// <summary>
        /// "Use Android spoofing"
        /// </summary>
        public static LocalisableString AndroidSpoofingButton => new TranslatableString(getKey(@"android_spoofing_button"), @"Use Android spoofing");

        /// <summary>
        /// "Keep authentication disabled"
        /// </summary>
        public static LocalisableString KeepDisabled => new TranslatableString(getKey(@"keep_disabled"), @"Keep authentication disabled");

        /// <summary>
        /// "Authentication will be enabled after restarting osu!oss."
        /// </summary>
        public static LocalisableString RestartRequired => new TranslatableString(getKey(@"restart_required"), @"Authentication will be enabled after restarting osu!oss.");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
