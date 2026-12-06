// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class ScoreSubmissionSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Score Submission";

        [BackgroundDependencyLoader]
        private void load(SpecialConfigManager config)
        {
            AddRange(new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Disable score submission",
                    HintText = "Prevents any score from being submitted to the online store.",
                    Current = config.GetBindable<bool>(SpecialSetting.DisableScoreSubmission),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Block incompatible mod score submission",
                    HintText = "Submitting scores with incompatible mods on official servers is useless (servers reject them) and dangerous (potential custom client detection).",
                    Current = config.GetBindable<bool>(SpecialSetting.BlockIncompatibleModsSubmission),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Block out-of-range mod score submission",
                    Current = config.GetBindable<bool>(SpecialSetting.BlockOutOfRangeModSubmission),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = "Block unsuccessful score submission",
                    HintText = "Prevents submission of failed or incomplete scores (e.g. from quitting or failing mid-play).",
                    Current = config.GetBindable<bool>(SpecialSetting.BlockUnsuccessfulScoreSubmission),
                }),
            });
        }
    }
}
