// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using osu.Framework.Configuration;
using osu.Framework.Graphics;
using osu.Framework.Platform;
using osu.Game.Graphics.Cursor;
using osu.Game.Graphics.Fonts;
using osu.Game.IO;
using osu.Game.Theming;

namespace osu.Game.Configuration
{
    /// <summary>
    /// Config manager for osu!oss-specific settings, persisted to <c>osu-oss/config.ini</c>.
    /// The manager should be constructed with a storage scoped to <see cref="SpecialStorage.GetRoot"/>.
    /// </summary>
    public class SpecialConfigManager : IniConfigManager<SpecialSetting>
    {
        /// <summary>
        /// Environment variable used by tests to restore upstream-compatible defaults for fork features.
        /// </summary>
        public const string DISABLE_FORK_DEFAULTS_ENV = "OSU_OSS_DISABLE_FORK_DEFAULTS";

        /// <summary>
        /// Whether fork-specific defaults should be applied instead of upstream-compatible ones.
        /// </summary>
        public static bool ForkDefaultsEnabled => !isTruthy(Environment.GetEnvironmentVariable(DISABLE_FORK_DEFAULTS_ENV));

        // Older Android APKs wrote the desktop defaults even though the runtime was not available.
        // Do not interpret previously saved values as consent to run scripts or allow CLR access.
        public static SpecialSetting ScriptingEnabledSetting => OperatingSystem.IsAndroid() ? SpecialSetting.AndroidScriptingEnabled : SpecialSetting.ScriptingEnabled;
        public static SpecialSetting AllowClrAccessSetting => OperatingSystem.IsAndroid() ? SpecialSetting.AndroidAllowClrAccess : SpecialSetting.AllowClrAccess;

        protected override string Filename => SpecialStorage.CONFIG_FILENAME;

        public SpecialConfigManager(Storage storage)
            : base(storage)
        {
        }

        protected override void InitialiseDefaults()
        {
            base.InitialiseDefaults();

            bool forkDefaults = ForkDefaultsEnabled;

            SetDefault(SpecialSetting.ShowDevBuildBanner, false);
            SetDefault(SpecialSetting.AllowIncompatibleMods, false);
            SetDefault(SpecialSetting.AllowOutOfRangeModSettings, false);
            SetDefault(SpecialSetting.BlockOutOfRangeModSubmission, true);
            SetDefault(SpecialSetting.ShowSystemMods, false);
            SetDefault(SpecialSetting.EnableBlender, true);
            SetDefault(SpecialSetting.DefaultModPresets, "{}");
            SetDefault(SpecialSetting.RulesetSkins, "{}");
            SetDefault(SpecialSetting.ShowFavouriteBeatmapsDownloadButton, false);
            SetDefault(SpecialSetting.ShowFavouritesCollection, false);
            SetDefault(SpecialSetting.FavouritesCollectionSelected, false);
            SetDefault(SpecialSetting.AllowBreakSkip, false);
            SetDefault(SpecialSetting.AutoSkip, AutoSkipMode.None);
            SetDefault(SpecialSetting.GameplayParallax, true);
            SetDefault(SpecialSetting.SongSelectStoryboardBackground, true);
            SetDefault(SpecialSetting.BackgroundFlashEnabled, true);
            SetDefault(SpecialSetting.BackgroundFlashIntensity, 0.22f, 0f, 1f, 0.01f);
            SetDefault(SpecialSetting.BackgroundFlashDuration, 300.0, 80, 1000, 10);
            SetDefault(SpecialSetting.BackgroundFlashSharpness, 0.65f, 0f, 1f, 0.01f);
            SetDefault(SpecialSetting.BackgroundFlashTrigger, BackgroundFlashTrigger.EverySecondBeat);
            SetDefault(SpecialSetting.CursorDeformationEnabled, forkDefaults);
            SetDefault(SpecialSetting.CursorDeformationStrength, 0.35f, 0f, 2f, 0.01f);
            SetDefault(SpecialSetting.CursorDeformationLimit, 1.35f, 1f, 3f, 0.01f);
            SetDefault(SpecialSetting.CursorDeformationSmoothing, 45.0, 0, 500, 1);
            SetDefault(SpecialSetting.CameraFisheyeEnabled, forkDefaults);
            SetDefault(SpecialSetting.CameraFisheyeStrength, 0.08f, 0f, 0.5f, 0.01f);
            SetDefault(SpecialSetting.CameraTiltEnabled, forkDefaults);
            SetDefault(SpecialSetting.CameraTiltLimit, 5f, 0f, 15f, 0.5f);
            SetDefault(SpecialSetting.CameraFollowEnabled, false);
            SetDefault(SpecialSetting.CameraSpringEnabled, forkDefaults);
            SetDefault(SpecialSetting.CameraFollowStrength, 0.08f, 0f, 0.25f, 0.01f);
            SetDefault(SpecialSetting.CameraSpringFrequency, 3.0, 0.1, 15, 0.1);
            SetDefault(SpecialSetting.CameraSpringDamping, 0.75, 0.05, 0.99, 0.01);
            SetDefault(SpecialSetting.CursorRotationMode, forkDefaults ? CursorRotationMode.Movement : CursorRotationMode.Skin);
            SetDefault(SpecialSetting.CursorRotationSmoothing, 60.0, 0, 500, 1);
            SetDefault(SpecialSetting.CursorScalingMode, forkDefaults ? CursorScalingMode.Elastic : CursorScalingMode.Skin);
            SetDefault(SpecialSetting.CursorPressedScale, 1.3f, 1f, 2f, 0.01f);
            SetDefault(SpecialSetting.CursorSpringFrequency, 8.0, 0.1, 30, 0.1);
            SetDefault(SpecialSetting.CursorSpringDamping, 0.55, 0.05, 0.99, 0.01);
            SetDefault(SpecialSetting.CursorRippleDuration, 700.0, 100, 2000, 10);
            SetDefault(SpecialSetting.CursorRippleSize, 1f, 0.1f, 5f, 0.05f);
            SetDefault(SpecialSetting.CursorRippleThickness, 3f, 0.5f, 20f, 0.5f);
            SetDefault(SpecialSetting.CursorRippleOpacity, 0.3f, 0f, 1f, 0.01f);
            SetDefault(SpecialSetting.UseSkinCursor, forkDefaults);
            SetDefault(SpecialSetting.ToolbarPosition, ToolbarPosition.Top);
            SetDefault(SpecialSetting.InvertToolbar, false);
            SetDefault(SpecialSetting.ToolbarWidgetLayout, "[]");
            SetDefault(SpecialSetting.NotificationPanelPosition, NotificationPanelPosition.Right);
            SetDefault(SpecialSetting.NotificationDisplayPosition, NotificationDisplayPosition.TopRight);
            SetDefault(SpecialSetting.SettingsPanelPosition, SettingsPanelPosition.Left);
            SetDefault(SpecialSetting.IconOnlySettingsSidebar, false);
            SetDefault(SpecialSetting.NotificationTransparency, false);
            SetDefault(SpecialSetting.MuteToastNotifications, false);
            SetDefault(SpecialSetting.Theme, ThemeManager.DEFAULT_THEME);
            SetDefault(SpecialSetting.ThemeGlassEffects, forkDefaults);
            SetDefault(SpecialSetting.AggressiveTinting, forkDefaults);
            SetDefault(SpecialSetting.ScriptingEnabled, forkDefaults);
            SetDefault(SpecialSetting.AllowClrAccess, forkDefaults);
            SetDefault(SpecialSetting.AndroidScriptingEnabled, false);
            SetDefault(SpecialSetting.AndroidAllowClrAccess, false);
            SetDefault(SpecialSetting.IntegrityMode, false);
            SetDefault(SpecialSetting.UseSkinModIcons, forkDefaults);
            SetDefault(SpecialSetting.ShowBeatmapSkinDownloadButton, forkDefaults);
            SetDefault(SpecialSetting.HideHitCircleNumbers, false);
            SetDefault(SpecialSetting.UseAdjustedStarRatingForSorting, forkDefaults);
            SetDefault(SpecialSetting.HighlightFavouriteBeatmapSets, forkDefaults);
            SetDefault(SpecialSetting.UnlockLocalSupporterFeatures, false);
            SetDefault(SpecialSetting.DisableScoreSubmission, false);
            SetDefault(SpecialSetting.BlockIncompatibleModsSubmission, forkDefaults);
            SetDefault(SpecialSetting.BlockUnsuccessfulScoreSubmission, false);

            SetDefault(SpecialSetting.SelectedServerId, "bancho");

            SetDefault(SpecialSetting.AuthMode, AuthMode.Off);
            SetDefault(SpecialSetting.OsuOssFirstSetupCompleted, false);

            SetDefault(SpecialSetting.LegacyFooterUseSkin, false);
            SetDefault(SpecialSetting.LegacySongSelectFooter, false);
            SetDefault(SpecialSetting.LegacyFont, false);

            SetDefault(SpecialSetting.FontUseSeparateRoles, false);
            SetDefault(SpecialSetting.FontCommon, SpecialFontConfiguration.DEFAULT_FONT);
            SetDefault(SpecialSetting.FontMain, SpecialFontConfiguration.DEFAULT_FONT);
            SetDefault(SpecialSetting.FontAlternate, SpecialFontConfiguration.DEFAULT_FONT);
            SetDefault(SpecialSetting.FontNumeric, SpecialFontConfiguration.DEFAULT_FONT);
            SetDefault(SpecialSetting.FontInter, SpecialFontConfiguration.DEFAULT_FONT);
            SetDefault(SpecialSetting.LegacyModSelect, false);
            SetDefault(SpecialSetting.LegacySongSelectAspectRatio, LegacySongSelectAspectRatio.FollowWindow);

            SetDefault(SpecialSetting.CursorTrailEnabled, true);
            SetDefault(SpecialSetting.CursorTrailEffect, CursorTrailEffectRegistry.SKIN);
            SetDefault(SpecialSetting.CursorTrailColourMode, CursorTrailColourMode.Skin);
            SetDefault(SpecialSetting.CursorTrailPrimaryColour, Colour4.White);
            SetDefault(SpecialSetting.CursorTrailSecondaryColour, Colour4.White);
            SetDefault(SpecialSetting.CursorTrailGradientMode, CursorTrailGradientMode.PerPart);
            SetDefault(SpecialSetting.CursorTrailGradientDirection, CursorTrailGradientDirection.Horizontal);
            SetDefault(SpecialSetting.CursorTrailOpacity, 1f, 0, 1, 0.01f);
            SetDefault(SpecialSetting.CursorTrailLength, 1f, 0.1f, 5, 0.05f);
            SetDefault(SpecialSetting.CursorTrailDensity, 1f, 0.1f, 5, 0.05f);
            SetDefault(SpecialSetting.CursorTrailPartScale, 1f, 0.1f, 5, 0.05f);
            SetDefault(SpecialSetting.CursorTrailFadeExponent, 1f, 0.1f, 5, 0.05f);
            SetDefault(SpecialSetting.CursorTrailBlendMode, CursorTrailBlendMode.Skin);
            SetDefault(SpecialSetting.CursorTrailRotationMode, CursorTrailOverrideMode.Skin);
            SetDefault(SpecialSetting.CursorTrailOrigin, CursorTrailOriginMode.Skin);
            SetDefault(SpecialSetting.CursorTrailInterpolateMovements, CursorTrailOverrideMode.Skin);
            SetDefault(SpecialSetting.CursorTrailAvoidNearCursor, CursorTrailOverrideMode.Skin);

            SetDefault(SpecialSetting.CursorGhostingEnabled, false);
            SetDefault(SpecialSetting.CursorGhostingOversample, MotionBlurWeights.DANSER_OVERSAMPLE, 1, 512);
            SetDefault(SpecialSetting.CursorGhostingBlendFrames, MotionBlurWeights.DANSER_BLEND_FRAMES, 2, 512);
            SetDefault(SpecialSetting.CursorGhostingBlendFunction, MotionBlurBlendFunction.GaussSymmetric);
            SetDefault(SpecialSetting.CursorGhostingGaussMultiplier, MotionBlurWeights.DANSER_GAUSS_MULTIPLIER, 0f, 10f, 0.01f);
            SetDefault(SpecialSetting.CursorGhostingOpacity, 1f, 0f, 1f, 0.01f);
            SetDefault(SpecialSetting.CursorGhostingReferenceFps, MotionBlurWeights.DANSER_REFERENCE_FPS, 1, 1000, 1);

            SetDefault(SpecialSetting.CursorTrailMotionBlurEnabled, false);
            SetDefault(SpecialSetting.CursorTrailMotionBlurFrames, MotionBlurWeights.DANSER_BLEND_FRAMES, 2, TrailMotionBlurSettings.MAX_FRAMES);
            SetDefault(SpecialSetting.CursorTrailMotionBlurBlendFunction, MotionBlurBlendFunction.GaussSymmetric);
            SetDefault(SpecialSetting.CursorTrailMotionBlurGaussMultiplier, MotionBlurWeights.DANSER_GAUSS_MULTIPLIER, 0f, 10f, 0.01f);
            SetDefault(SpecialSetting.CursorTrailMotionBlurOpacity, 1f, 0f, 1f, 0.01f);
            SetDefault(SpecialSetting.CursorTrailMotionBlurBlendMode, TrailMotionBlurBlendMode.Additive);

            if (!forkDefaults)
            {
                GetBindable<bool>(SpecialSetting.UseSkinCursor).Value = false;
                GetBindable<bool>(SpecialSetting.ThemeGlassEffects).Value = false;
                GetBindable<bool>(SpecialSetting.AggressiveTinting).Value = false;
                GetBindable<bool>(ScriptingEnabledSetting).Value = false;
                GetBindable<bool>(AllowClrAccessSetting).Value = false;
                GetBindable<bool>(SpecialSetting.UseSkinModIcons).Value = false;
                GetBindable<bool>(SpecialSetting.ShowBeatmapSkinDownloadButton).Value = false;
                GetBindable<bool>(SpecialSetting.UseAdjustedStarRatingForSorting).Value = false;
                GetBindable<bool>(SpecialSetting.HighlightFavouriteBeatmapSets).Value = false;
                GetBindable<bool>(SpecialSetting.BlockIncompatibleModsSubmission).Value = false;
            }
        }

        public string GetRulesetDefault(SpecialSetting setting, string ruleset)
            => readRulesetDefaults(setting).GetValueOrDefault(ruleset) ?? string.Empty;

        public void SetRulesetDefault(SpecialSetting setting, string ruleset, string value)
        {
            var defaults = readRulesetDefaults(setting);
            if (string.IsNullOrEmpty(value))
                defaults.Remove(ruleset);
            else
                defaults[ruleset] = value;

            SetValue(setting, JsonConvert.SerializeObject(defaults));
        }

        private Dictionary<string, string> readRulesetDefaults(SpecialSetting setting)
        {
            try
            {
                return JsonConvert.DeserializeObject<Dictionary<string, string>>(Get<string>(setting)) ?? new Dictionary<string, string>();
            }
            catch (JsonException)
            {
                return new Dictionary<string, string>();
            }
        }

        private static bool isTruthy(string? value)
            => value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }

    public enum SpecialSetting
    {
        /// <summary>Whether the "DEVELOPER BUILD" banner should be displayed on the intro/main menu.</summary>
        ShowDevBuildBanner,

        /// <summary>Whether incompatible mods can be selected in user mod select overlays without being automatically deselected or highlighted.</summary>
        AllowIncompatibleMods,
        AllowOutOfRangeModSettings,
        BlockOutOfRangeModSubmission,

        /// <summary>Whether system mods are displayed as a selectable column in mod select overlays.</summary>
        ShowSystemMods,

        /// <summary>Whether osu!blender is available for local play.</summary>
        EnableBlender,

        /// <summary>Default mod preset IDs keyed by ruleset short name.</summary>
        DefaultModPresets,

        /// <summary>Preferred skin IDs keyed by ruleset short name.</summary>
        RulesetSkins,

        /// <summary>Whether the "Download all favourites" button is displayed in the favourite beatmaps section of user profiles.</summary>
        ShowFavouriteBeatmapsDownloadButton,

        /// <summary>Whether to offer a virtual favourites collection in song select.</summary>
        ShowFavouritesCollection,

        /// <summary>Whether the virtual favourites collection is selected.</summary>
        FavouritesCollectionSelected,

        /// <summary>Whether break times can be skipped during gameplay (via the skip button or skip hotkey).</summary>
        AllowBreakSkip,

        /// <summary>Which parts of a beatmap's dead time are automatically skipped during gameplay.</summary>
        AutoSkip,

        /// <summary>Whether the beatmap background should move with the cursor during gameplay.</summary>
        GameplayParallax,

        /// <summary>Whether the selected beatmap's storyboard and video should be shown behind song select.</summary>
        SongSelectStoryboardBackground,

        /// <summary>Whether rhythm-synced background flashes are enabled in song select and gameplay.</summary>
        BackgroundFlashEnabled,

        /// <summary>The peak opacity of a background flash (0..1).</summary>
        BackgroundFlashIntensity,

        /// <summary>How long a background flash takes to fade out, in milliseconds.</summary>
        BackgroundFlashDuration,

        /// <summary>How sharp a background flash is (0..1). Higher values mean a faster attack and narrower edge bloom.</summary>
        BackgroundFlashSharpness,

        /// <summary>Which beats trigger a background flash.</summary>
        BackgroundFlashTrigger,

        /// <summary>Whether the menu cursor should use the active skin's cursor instead of the default menu cursor.</summary>
        UseSkinCursor,

        CursorDeformationEnabled,
        CursorDeformationStrength,
        CursorDeformationLimit,
        CursorDeformationSmoothing,
        CameraFisheyeEnabled,
        CameraFisheyeStrength,
        CameraTiltEnabled,
        CameraTiltLimit,
        CameraFollowEnabled,
        CameraSpringEnabled,
        CameraFollowStrength,
        CameraSpringFrequency,
        CameraSpringDamping,
        CursorRotationMode,
        CursorRotationSmoothing,
        CursorScalingMode,
        CursorPressedScale,
        CursorSpringFrequency,
        CursorSpringDamping,
        CursorRippleDuration,
        CursorRippleSize,
        CursorRippleThickness,
        CursorRippleOpacity,

        /// <summary>The screen edge the toolbar is docked to.</summary>
        ToolbarPosition,

        /// <summary>Whether the toolbar is mirrored along its main axis (groups swapped, contents and ruleset list reversed).</summary>
        InvertToolbar,
        ToolbarWidgetLayout,

        /// <summary>The screen edge the notification history panel is docked to.</summary>
        NotificationPanelPosition,

        /// <summary>The screen corner in which temporary notifications are displayed.</summary>
        NotificationDisplayPosition,

        /// <summary>The screen edge the settings panel is docked to.</summary>
        SettingsPanelPosition,

        /// <summary>Whether the settings sidebar should display only section icons, without labels.</summary>
        IconOnlySettingsSidebar,

        /// <summary>Whether notifications gradually become transparent while disappearing.</summary>
        NotificationTransparency,

        /// <summary>Whether pop-up (toast) notifications should be suppressed and only shown in the notification panel.</summary>
        MuteToastNotifications,

        /// <summary>The identifier of the active UI theme. Changing this requires a restart.</summary>
        Theme,

        /// <summary>Whether themes which request glass surfaces are allowed to use backdrop blur effects.</summary>
        ThemeGlassEffects,

        /// <summary>Whether all theme colours should have their hue replaced by the theme's main hue.</summary>
        AggressiveTinting,

        /// <summary>Whether JavaScript scripts are allowed to run.</summary>
        ScriptingEnabled,

        /// <summary>Whether scripts may access arbitrary .NET types via the CLR bridge.</summary>
        AllowClrAccess,
        AndroidScriptingEnabled,
        AndroidAllowClrAccess,

        /// <summary>
        /// Whether the game should start in Integrity Mode, which disables plugins and the
        /// JavaScript runtime for the whole session. Requires a restart.
        /// </summary>
        IntegrityMode,

        /// <summary>Whether any score submission to the online store should be disabled entirely.</summary>
        DisableScoreSubmission,

        /// <summary>Whether scores played with mutually incompatible mods should not be submitted.</summary>
        BlockIncompatibleModsSubmission,

        /// <summary>Whether failed or incomplete scores should not be submitted.</summary>
        BlockUnsuccessfulScoreSubmission,

        /// <summary>Whether mod icons should be resolved from the current skin.</summary>
        UseSkinModIcons,

        /// <summary>Whether beatmaps with custom skins should display a button to install the skin.</summary>
        ShowBeatmapSkinDownloadButton,

        /// <summary>Whether the combo numbers displayed on hit circles should be hidden.</summary>
        HideHitCircleNumbers,

        /// <summary>
        /// Whether difficulties within an expanded beatmap set should be ordered using the star rating
        /// for the current ruleset and mods rather than the beatmap's stored star rating.
        /// </summary>
        UseAdjustedStarRatingForSorting,

        /// <summary>Whether favourited beatmap sets should be highlighted in song select.</summary>
        HighlightFavouriteBeatmapSets,

        /// <summary>
        /// Whether client-side cosmetic features normally requiring osu!supporter should be unlocked.
        /// Server-side supporter features are unaffected.
        /// </summary>
        UnlockLocalSupporterFeatures,

        /// <summary>
        /// The ID of the server that the user has selected to connect to.
        /// Only the ID is persisted; the server itself is registered at runtime
        /// (via plugins, scripts, or the application entry point) and is never
        /// serialised directly into the configuration.
        /// </summary>
        SelectedServerId,

        /// <summary>
        /// Selects how requests to the active server are signed. Requires a restart.
        /// </summary>
        AuthMode,

        /// <summary>
        /// Whether the osu!oss first-run setup has been completed. Hidden from the settings UI.
        /// </summary>
        OsuOssFirstSetupCompleted,

        /// <summary>Whether the legacy stable-style footer should be used in song select.</summary>
        LegacyFooterUseSkin,

        /// <summary>Whether the standalone legacy footer should be mounted.</summary>
        LegacySongSelectFooter,

        /// <summary>Whether the Inter font should be used instead of the legacy font.</summary>
        LegacyFont,

        /// <summary>Whether separate custom fonts should be used for each interface font role.</summary>
        FontUseSeparateRoles,

        /// <summary>The custom font used for all interface text when separate roles are disabled.</summary>
        FontCommon,

        /// <summary>The custom font used for regular interface text.</summary>
        FontMain,

        /// <summary>The custom font used for headings and accent text.</summary>
        FontAlternate,

        /// <summary>The custom font used for numbers and timing displays.</summary>
        FontNumeric,

        /// <summary>The custom font used for secondary/body text.</summary>
        FontInter,

        /// <summary>Whether the legacy mod select dialog should be used.</summary>
        LegacyModSelect,

        /// <summary>Which aspect ratio should be used for the legacy song select interface.</summary>
        LegacySongSelectAspectRatio,

        /// <summary>Whether the custom cursor trail is enabled.</summary>
        CursorTrailEnabled,

        /// <summary>The identifier of the cursor trail effect to use.</summary>
        CursorTrailEffect,

        /// <summary>How the cursor trail is coloured.</summary>
        CursorTrailColourMode,

        /// <summary>The primary cursor trail colour.</summary>
        CursorTrailPrimaryColour,

        /// <summary>The secondary cursor trail colour.</summary>
        CursorTrailSecondaryColour,

        /// <summary>How gradients are applied to the cursor trail.</summary>
        CursorTrailGradientMode,

        /// <summary>The direction of the cursor trail gradient.</summary>
        CursorTrailGradientDirection,

        /// <summary>The opacity of the cursor trail.</summary>
        CursorTrailOpacity,

        /// <summary>The length of the cursor trail.</summary>
        CursorTrailLength,

        /// <summary>The density of the cursor trail.</summary>
        CursorTrailDensity,

        /// <summary>The scale of the cursor trail parts.</summary>
        CursorTrailPartScale,

        /// <summary>The fade exponent of the cursor trail.</summary>
        CursorTrailFadeExponent,

        /// <summary>How the cursor trail is blended.</summary>
        CursorTrailBlendMode,

        /// <summary>How the cursor trail rotation is overridden.</summary>
        CursorTrailRotationMode,

        /// <summary>How the cursor trail origin is overridden.</summary>
        CursorTrailOrigin,

        /// <summary>How cursor movement interpolation is overridden.</summary>
        CursorTrailInterpolateMovements,

        /// <summary>How avoidance of the near cursor is overridden.</summary>
        CursorTrailAvoidNearCursor,

        /// <summary>Whether cursor ghosting is enabled.</summary>
        CursorGhostingEnabled,

        /// <summary>The oversample factor used for cursor ghosting.</summary>
        CursorGhostingOversample,

        /// <summary>The number of frames blended for cursor ghosting.</summary>
        CursorGhostingBlendFrames,

        /// <summary>The blend function used for cursor ghosting.</summary>
        CursorGhostingBlendFunction,

        /// <summary>The Gauss multiplier used for cursor ghosting.</summary>
        CursorGhostingGaussMultiplier,

        /// <summary>The opacity of the cursor ghosting.</summary>
        CursorGhostingOpacity,

        /// <summary>The reference FPS used for cursor ghosting.</summary>
        CursorGhostingReferenceFps,

        /// <summary>Whether trail motion blur is enabled.</summary>
        CursorTrailMotionBlurEnabled,

        /// <summary>The number of frames blended for trail motion blur.</summary>
        CursorTrailMotionBlurFrames,

        /// <summary>The blend function used for trail motion blur.</summary>
        CursorTrailMotionBlurBlendFunction,

        /// <summary>The Gauss multiplier used for trail motion blur.</summary>
        CursorTrailMotionBlurGaussMultiplier,

        /// <summary>The opacity of the trail motion blur.</summary>
        CursorTrailMotionBlurOpacity,

        /// <summary>The blend mode used for trail motion blur.</summary>
        CursorTrailMotionBlurBlendMode,
    }
}
