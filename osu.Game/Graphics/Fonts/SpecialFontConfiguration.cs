// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Configuration;

namespace osu.Game.Graphics.Fonts
{
    /// <summary>
    /// Resolves the configured custom font family for each built-in interface font role.
    /// </summary>
    public static class SpecialFontConfiguration
    {
        /// <summary>The value stored when no custom font should override the built-in family.</summary>
        public const string DEFAULT_FONT = "Default";

        /// <summary>
        /// Resolves the family to use for <paramref name="originalFamily"/> based on the user's font settings.
        /// Families which are not one of the built-in interface roles (for example skin or icon fonts)
        /// are returned unchanged.
        /// </summary>
        public static string? Resolve(SpecialConfigManager config, SpecialFontManager? fonts, string? originalFamily)
        {
            if (string.IsNullOrEmpty(originalFamily))
                return originalFamily;

            bool separate = config.Get<bool>(SpecialSetting.FontUseSeparateRoles);

            string? selected = originalFamily switch
            {
                "Torus" => separate ? config.Get<string>(SpecialSetting.FontMain) : config.Get<string>(SpecialSetting.FontCommon),
                "Torus-Alternate" => separate ? config.Get<string>(SpecialSetting.FontAlternate) : config.Get<string>(SpecialSetting.FontCommon),
                "Venera" => separate ? config.Get<string>(SpecialSetting.FontNumeric) : config.Get<string>(SpecialSetting.FontCommon),
                "Inter" => separate ? config.Get<string>(SpecialSetting.FontInter) : config.Get<string>(SpecialSetting.FontCommon),
                _ => null,
            };

            if (string.IsNullOrEmpty(selected) || selected == DEFAULT_FONT)
                return originalFamily;

            // If the selected font disappeared (deleted file / failed to parse), fall back to the built-in family
            // instead of leaving text on an unresolvable family name.
            if (fonts == null || !fonts.IsAvailable(selected))
                return originalFamily;

            return selected;
        }
    }
}
