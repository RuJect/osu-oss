// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Beatmaps;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Scoring;

namespace osu.Game.Rulesets.Mods
{
    public static class ModExtensions
    {
        public static Score CreateScoreFromReplayData(this ICreateReplayData mod, IBeatmap beatmap, IReadOnlyList<Mod> mods)
        {
            var replayData = mod is PluginMod pluginMod
                ? PluginModRegistry.InvokeOrDefault<ModReplayData?>(pluginMod, () => mod.CreateReplayData(beatmap, mods), null)
                : mod.CreateReplayData(beatmap, mods);

            if (replayData == null)
                throw new InvalidOperationException("The mod could not generate replay data.");

            return new Score
            {
                Replay = replayData.Replay,
                ScoreInfo =
                {
                    Date = DateTimeOffset.Now,
                    User = new APIUser
                    {
                        Id = replayData.User.OnlineID,
                        Username = replayData.User.Username,
                        IsBot = replayData.User.IsBot,
                    }
                }
            };
        }

        public static IEnumerable<Mod> AsOrdered(this IEnumerable<Mod> mods) => mods
                                                                                .OrderBy(m => m.Type)
                                                                                .ThenBy(m => m.Acronym);
    }
}
