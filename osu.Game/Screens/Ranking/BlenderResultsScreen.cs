// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Game.Scoring;

namespace osu.Game.Screens.Ranking
{
    internal partial class BlenderResultsScreen : ResultsScreen
    {
        private readonly IReadOnlyList<(ScoreInfo Score, double? Stars)> layers;
        private readonly double? averageStars;
        private readonly Action restart;

        public override LocalisableString Title => "osu!blender";

        public BlenderResultsScreen(ScoreInfo summary, double? averageStars, IReadOnlyList<(ScoreInfo Score, double? Stars)> layers, Action restart)
            : base(summary)
        {
            this.averageStars = averageStars;
            this.layers = layers;
            this.restart = restart;
            AllowWatchingReplay = false;
        }

        public double? GetStars(ScoreInfo score) => ReferenceEquals(score, Score)
            ? averageStars
            : layers.FirstOrDefault(layer => ReferenceEquals(layer.Score, score)).Stars;

        protected override Task<ScoreInfo[]> FetchScores() => Task.FromResult(layers.Select(layer => layer.Score).ToArray());

        protected override RetryButton CreateRetryButton() => new RetryButton { Width = 300, Action = () => Retry() };

        protected override void Retry(bool quickRestart = false)
        {
            this.Exit();
            restart();
        }
    }
}
