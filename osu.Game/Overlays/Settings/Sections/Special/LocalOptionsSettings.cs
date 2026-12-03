// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class LocalOptionsSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Local Options";

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager config)
        {
            AddRange(new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Show developer build banner",
                    Current = config.GetBindable<bool>(SpecialSetting.ShowDevBuildBanner),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Unlock local supporter features",
                    HintText = "Unlocks client-side cosmetic features normally requiring osu!supporter. Server-side supporter features remain unavailable.",
                    Current = config.GetBindable<bool>(SpecialSetting.UnlockLocalSupporterFeatures),
                }),
            });
        }
    }
}
