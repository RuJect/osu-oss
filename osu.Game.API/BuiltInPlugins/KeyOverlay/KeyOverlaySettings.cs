// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics;
using osu.Game.API.Plugins;

namespace osu.Game.API.BuiltInPlugins.KeyOverlay
{
    internal enum KeyOverlayPosition
    {
        LeftTop,
        LeftBottom,
        RightTop,
        RightBottom,
    }

    internal enum KeyOverlaySetting
    {
        Position,
        Scale,
        UseCustomColours,
        KeyColour,
        TextColour,
        BorderColour,
        TextSize,
        BorderThickness,
        Opacity,
        VisibleDuration,
        FadeDuration,
        MaxEntries,
        DeduplicateFastPairs,
        DeduplicationWindow,
        LogPress,
        LogRelease,
        ShowMouse,
        ShowSpecial,
    }

    internal static class KeyOverlaySettings
    {
        public static void SetDefaults(PluginConfigManager<KeyOverlaySetting> config)
        {
            config.SetDefault(KeyOverlaySetting.Position, KeyOverlayPosition.RightTop);
            config.SetDefault(KeyOverlaySetting.Scale, 0.6f, 0.25f, 1.5f, 0.05f);
            config.SetDefault(KeyOverlaySetting.UseCustomColours, false);
            config.SetDefault(KeyOverlaySetting.KeyColour, defaultColour(KeyOverlaySetting.KeyColour));
            config.SetDefault(KeyOverlaySetting.TextColour, defaultColour(KeyOverlaySetting.TextColour));
            config.SetDefault(KeyOverlaySetting.BorderColour, defaultColour(KeyOverlaySetting.BorderColour));
            config.SetDefault(KeyOverlaySetting.TextSize, 22f, 10, 48, 1);
            config.SetDefault(KeyOverlaySetting.BorderThickness, 2f, 0, 6, 0.5f);
            config.SetDefault(KeyOverlaySetting.Opacity, 0.85f, 0, 1, 0.01f);
            config.SetDefault(KeyOverlaySetting.VisibleDuration, 1500, 0, 10000);
            config.SetDefault(KeyOverlaySetting.FadeDuration, 400, 0, 5000);
            config.SetDefault(KeyOverlaySetting.MaxEntries, 12, 1, 40);
            config.SetDefault(KeyOverlaySetting.DeduplicateFastPairs, true);
            config.SetDefault(KeyOverlaySetting.DeduplicationWindow, 80, 10, 250);
            config.SetDefault(KeyOverlaySetting.LogPress, true);
            config.SetDefault(KeyOverlaySetting.LogRelease, true);
            config.SetDefault(KeyOverlaySetting.ShowMouse, true);
            config.SetDefault(KeyOverlaySetting.ShowSpecial, true);
        }

        public static Colour4 GetColour(PluginConfigManager<KeyOverlaySetting> config, KeyOverlaySetting setting)
        {
            return Colour4.TryParseHex(config.Get<string>(setting), out Colour4 colour) ? colour : Colour4.FromHex(defaultColour(setting));
        }

        private static string defaultColour(KeyOverlaySetting setting) => setting switch
        {
            KeyOverlaySetting.KeyColour => "20262E",
            KeyOverlaySetting.BorderColour => "89909B",
            _ => "FFFFFF",
        };
    }
}
