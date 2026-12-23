// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Bindables;
using osu.Game.Configuration;
using osu.Framework.Graphics;
using osu.Game.Graphics.Cursor;
using osu.Game.Rulesets.Configuration;
using osu.Game.Rulesets.UI;

namespace osu.Game.Rulesets.Osu.Configuration
{
    public class OsuRulesetConfigManager : RulesetConfigManager<OsuRulesetSetting>, ICursorTrailConfig,
                                           ICursorEffectsConfig
    {
        private readonly bool forkDefaultsEnabled;

        public OsuRulesetConfigManager(SettingsStore? settings, RulesetInfo ruleset, int? variant = null, bool forkDefaultsEnabled = true)
            : base(settings, ruleset, variant, initialiseDefaults: false)
        {
            this.forkDefaultsEnabled = forkDefaultsEnabled;
            InitialiseDefaults();
        }

        protected override void InitialiseDefaults()
        {
            base.InitialiseDefaults();
            SetDefault(OsuRulesetSetting.SnakingInSliders, true);
            SetDefault(OsuRulesetSetting.SnakingOutSliders, true);
            SetDefault(OsuRulesetSetting.HitAnimations, true);
            SetDefault(OsuRulesetSetting.ShowCursorTrail, true);
            SetDefault(OsuRulesetSetting.ShowCursorRipples, forkDefaultsEnabled);
            SetDefault(OsuRulesetSetting.PlayfieldBorderStyle, PlayfieldBorderStyle.None);

            SetDefault(OsuRulesetSetting.ReplayClickMarkersEnabled, false);
            SetDefault(OsuRulesetSetting.ReplayFrameMarkersEnabled, false);
            SetDefault(OsuRulesetSetting.ReplayCursorPathEnabled, false);
            SetDefault(OsuRulesetSetting.ReplayCursorHideEnabled, false);
            SetDefault(OsuRulesetSetting.ReplayAnalysisDisplayLength, 800);
        }

        public Bindable<bool> ShowCursorRipples => GetOriginalBindable<bool>(OsuRulesetSetting.ShowCursorRipples);

        public Drawable CreateCursorRipple() =>
            new SkinnableCursorRipple(new OsuSkinComponentLookup(OsuSkinComponents.CursorRipple));

        IBindable<bool> ICursorTrailConfig.ShowCursorTrail =>
            GetOriginalBindable<bool>(OsuRulesetSetting.ShowCursorTrail);
    }

    public enum OsuRulesetSetting
    {
        SnakingInSliders,
        SnakingOutSliders,
        HitAnimations,
        ShowCursorTrail,
        ShowCursorRipples,
        PlayfieldBorderStyle,

        // Replay
        ReplayClickMarkersEnabled,
        ReplayFrameMarkersEnabled,
        ReplayCursorPathEnabled,
        ReplayCursorHideEnabled,
        ReplayAnalysisDisplayLength,
    }
}
