// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class AudioOffsetSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Audio";

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config, IDialogOverlay? dialogOverlay)
        {
            Add(new SettingsButtonV2
            {
                Text = "Audio offset calibration",
                TooltipText = "Measure your audio and input latency by tapping along to a metronome.",
                Action = () => dialogOverlay?.Push(new AudioOffsetCalibrationDialog(config.GetBindable<double>(OsuSetting.AudioOffset))),
            });
        }
    }
}
