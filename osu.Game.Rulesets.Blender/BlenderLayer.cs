// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Rulesets.Blender
{
    /// <summary>
    /// A single ruleset layer in a <see cref="BlenderConfiguration"/>.
    /// </summary>
    public sealed record BlenderLayer(RulesetInfo Ruleset, IReadOnlyList<Mod> Mods, float PlayfieldOpacity = 1);
}
