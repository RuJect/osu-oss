// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class SongSelectSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Song Select";

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager config)
        {
            AddRange(new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Show favourites collection",
                    HintText = "Add a virtual Favourites entry to the collection filter. Updates immediately.",
                    Current = config.GetBindable<bool>(SpecialSetting.ShowFavouritesCollection),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Re-sort difficulties by adjusted star rating",
                    HintText = "Orders difficulties within an expanded beatmap set using star rating for the current ruleset and mods. Useful for converted beatmaps and difficulty-changing mods.",
                    Current = config.GetBindable<bool>(SpecialSetting.UseAdjustedStarRatingForSorting),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Highlight favourite beatmapsets",
                    HintText = "Show a pink border and particles around beatmapsets you have favourited.",
                    Current = config.GetBindable<bool>(SpecialSetting.HighlightFavouriteBeatmapSets),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Show \"Download all favourites\" button",
                    Current = config.GetBindable<bool>(SpecialSetting.ShowFavouriteBeatmapsDownloadButton),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Storyboard and video background",
                    HintText = "Show the selected beatmap's storyboard and video behind song select.",
                    Current = config.GetBindable<bool>(SpecialSetting.SongSelectStoryboardBackground),
                }),
            });
        }
    }
}
