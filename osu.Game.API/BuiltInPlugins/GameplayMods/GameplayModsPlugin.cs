// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.API.Plugins;
using osu.Game.Rulesets.Osu;

namespace osu.Game.API.BuiltInPlugins.GameplayMods
{
    internal sealed class GameplayModsPlugin : PluginBase
    {
        public override void Load(PluginContext context)
        {
            context.Mods.Register<BpmLimiterMod>(modId: "bpm_limiter", ruleset: OsuRuleset.SHORT_NAME, replayVersion: 1);
        }
    }
}
