// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Graphics.Cursor;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class GhostingSettingsSubsection : SettingsSubsection
    {
        protected override LocalisableString Header => @"Ghosting";

        [BackgroundDependencyLoader]
        private void load(CursorGhostingSettings settings)
        {
            AddRange(new Drawable[]
            {
                new SettingsCheckbox
                {
                    LabelText = "Enable cursor ghosting",
                    TooltipText = "Blends weighted copies of the cursor behind it, approximating Danser's motion blur. "
                                  + "In menus this also requires the skin cursor.",
                    Current = settings.Enabled,
                },
                new SettingsSlider<int>
                {
                    LabelText = "Oversample",
                    TooltipText = "Multiplier applied to the reference FPS when spacing ghost samples. "
                                  + "60 FPS with an oversample of 16 produces 960 samples per second.",
                    Current = settings.Oversample,
                    KeyboardStep = 1,
                },
                new SettingsSlider<int>
                {
                    LabelText = "Blend frames",
                    TooltipText = "How many ghost copies are blended together.",
                    Current = settings.BlendFrames,
                    KeyboardStep = 1,
                },
                new SettingsSlider<double>
                {
                    LabelText = "Reference FPS",
                    TooltipText = "The frame rate used to calculate the motion blur window.",
                    Current = settings.ReferenceFps,
                    KeyboardStep = 1,
                },
                new SettingsEnumDropdown<MotionBlurBlendFunction>
                {
                    LabelText = "Blend function",
                    TooltipText = "The weight curve applied to the ghost copies.",
                    Current = settings.BlendFunction,
                },
                new SettingsSlider<float>
                {
                    LabelText = "Gauss multiplier",
                    TooltipText = "Controls the falloff of the Gaussian blend functions.",
                    Current = settings.GaussMultiplier,
                    KeyboardStep = 0.1f,
                },
                new SettingsPercentageSlider<float>
                {
                    LabelText = "Opacity",
                    TooltipText = "Overall opacity of the ghost layer.",
                    Current = settings.Opacity,
                    KeyboardStep = 0.01f,
                },
            });

            Add(new TrailMotionBlurSettingsSubsection());
        }

        private partial class TrailMotionBlurSettingsSubsection : SettingsSubsection
        {
            protected override LocalisableString Header => "Trail motion blur";

            [BackgroundDependencyLoader]
            private void load(TrailMotionBlurSettings settings)
            {
                AddRange(new Drawable[]
                {
                    new SettingsCheckbox
                    {
                        LabelText = "Enable trail motion blur",
                        TooltipText = "Blends the cursor trail across recent display frames, approximating Danser's motion blur.",
                        Current = settings.Enabled,
                    },
                    new SettingsSlider<int>
                    {
                        LabelText = "Blend frames",
                        TooltipText = "How many recent display frames of the trail are blended together.",
                        Current = settings.Frames,
                        KeyboardStep = 1,
                    },
                    new SettingsEnumDropdown<MotionBlurBlendFunction>
                    {
                        LabelText = "Blend function",
                        TooltipText = "The weight curve applied to the blended trail frames.",
                        Current = settings.BlendFunction,
                    },
                    new SettingsSlider<float>
                    {
                        LabelText = "Gauss multiplier",
                        TooltipText = "Controls the falloff of the Gaussian blend functions.",
                        Current = settings.GaussMultiplier,
                        KeyboardStep = 0.1f,
                    },
                    new SettingsPercentageSlider<float>
                    {
                        LabelText = "Opacity",
                        TooltipText = "Overall opacity of the blurred trail.",
                        Current = settings.Opacity,
                        KeyboardStep = 0.01f,
                    },
                    new SettingsEnumDropdown<TrailMotionBlurBlendMode>
                    {
                        LabelText = "Blend mode",
                        TooltipText = "How the blended trail frames are combined. Additive produces brighter smears.",
                        Current = settings.BlendMode,
                    },
                });
            }
        }
    }
}
