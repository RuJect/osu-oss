// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class FontSettingsSubsection : SettingsSubsection
    {
        protected override LocalisableString Header => @"Fonts";

        [Resolved]
        private SpecialConfigManager config { get; set; } = null!;

        private readonly List<SettingsItemV2> roleItems = new List<SettingsItemV2>();

        private SettingsItemV2 commonItem = null!;

        [BackgroundDependencyLoader]
        private void load()
        {
            var separateRoles = config.GetBindable<bool>(SpecialSetting.FontUseSeparateRoles);

            var separateItem = new SettingsItemV2(new FormCheckBox
            {
                Caption = "Use separate fonts for each interface role",
                HintText = "Assign a different custom font to main text, headings, numbers and secondary text.",
                Current = separateRoles,
            })
            {
                Note =
                {
                    Value = new SettingsNote.Data(
                        "Custom fonts use the BMFont format: a .fnt file plus its PNG texture pages. Drop them onto the game window to import them, or place them in osu-oss/fonts and restart.",
                        SettingsNote.Type.Informational)
                }
            };

            commonItem = createFontItem("Common font", "Used for all interface text.", SpecialSetting.FontCommon);

            roleItems.Add(createFontItem("Main font", "Used for regular interface text.", SpecialSetting.FontMain));
            roleItems.Add(createFontItem("Alternate font", "Used for headings and accent text.", SpecialSetting.FontAlternate));
            roleItems.Add(createFontItem("Numeric font", "Used for numbers and timing displays.", SpecialSetting.FontNumeric));
            roleItems.Add(createFontItem("Inter font", "Used for body and secondary text.", SpecialSetting.FontInter));

            AddRange(new Drawable[] { separateItem, commonItem }.Concat(roleItems));

            updateVisibility();
            separateRoles.BindValueChanged(_ => updateVisibility());
        }

        private SettingsItemV2 createFontItem(string caption, string hint, SpecialSetting setting)
        {
            return new SettingsItemV2(new SpecialFontDropdown
            {
                Caption = caption,
                HintText = hint,
                Current = config.GetBindable<string>(setting),
            });
        }

        private void updateVisibility()
        {
            bool separate = config.Get<bool>(SpecialSetting.FontUseSeparateRoles);

            setShown(commonItem, !separate);

            foreach (SettingsItemV2 item in roleItems)
                setShown(item, separate);
        }

        private static void setShown(SettingsItemV2 item, bool shown)
        {
            item.CanBeShown.Value = shown;

            if (!item.IsLoaded)
            {
                // Avoid a flash of role settings while the subsection is still loading.
                item.Alpha = shown ? 1 : 0;
                return;
            }

            if (shown)
                item.Show();
            else
                item.Hide();
        }
    }
}
