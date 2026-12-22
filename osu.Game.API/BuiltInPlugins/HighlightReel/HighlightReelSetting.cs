// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.API.Plugins;

namespace osu.Game.API.BuiltInPlugins.HighlightReel
{
    internal static class HighlightReelConstants
    {
        public const int MIN_CLIP_SECONDS = 5;
        public const int MAX_CLIP_SECONDS = 20;
        public const string PLUGIN_ID = "highlight_reel";
    }

    internal enum HighlightReelSetting
    {
        [PluginConfigSection("Selection")]
        AutoShow,

        [PluginConfigSection("Selection")]
        MaxClips,

        [PluginConfigSection("Selection")]
        MinClipDuration,

        [PluginConfigSection("Selection")]
        MaxClipDuration,

        [PluginConfigSection("Selection")]
        ClipPadding,

        [PluginConfigSection("Playback")]
        TransitionDuration,

        [PluginConfigSection("Visuals")]
        ShowFrame,

        [PluginConfigSection("Visuals")]
        ShowMomentLabels,

        [PluginConfigSection("Audio")]
        MapVolume,

        [PluginConfigSection("Audio")]
        AmbientVolume,

        [PluginConfigSection("Audio")]
        AmbientFadeDuration,
    }

    internal readonly record struct HighlightReelRuntimeSettings(
        int MaxClips,
        int MinClipDuration,
        int MaxClipDuration,
        int ClipPadding,
        int TransitionDuration,
        bool ShowFrame,
        bool ShowMomentLabels,
        float MapVolume,
        float AmbientVolume,
        int AmbientFadeDuration);

    internal static class HighlightReelSettings
    {
        public static void SetDefaults(PluginConfigManager<HighlightReelSetting> config)
        {
            config.SetDefault(HighlightReelSetting.AutoShow, false);
            config.SetDefault(HighlightReelSetting.MaxClips, 4, 1, 8);
            config.SetDefault(HighlightReelSetting.MinClipDuration, 6, HighlightReelConstants.MIN_CLIP_SECONDS, HighlightReelConstants.MAX_CLIP_SECONDS);
            config.SetDefault(HighlightReelSetting.MaxClipDuration, 16, HighlightReelConstants.MIN_CLIP_SECONDS, HighlightReelConstants.MAX_CLIP_SECONDS);
            config.SetDefault(HighlightReelSetting.ClipPadding, 1500, 0, 5000);
            config.SetDefault(HighlightReelSetting.TransitionDuration, 400, 0, 1500);
            config.SetDefault(HighlightReelSetting.ShowFrame, false);
            config.SetDefault(HighlightReelSetting.ShowMomentLabels, true);
            config.SetDefault(HighlightReelSetting.MapVolume, 1f, 0f, 1f, 0.01f);
            config.SetDefault(HighlightReelSetting.AmbientVolume, 0f, 0f, 1f, 0.01f);
            config.SetDefault(HighlightReelSetting.AmbientFadeDuration, 600, 100, 3000);
        }
    }
}
