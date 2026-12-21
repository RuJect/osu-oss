// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Scoring;
using osu.Game.Overlays;

namespace osu.Game.Screens.Ranking
{
    /// <summary>A results screen which exposes its currently selected score.</summary>
    public interface IResultsActionSource
    {
        IScoreInfo? CurrentScore { get; }
    }

    public sealed record ResultsActionContext(OsuScreen Screen, IScoreInfo Score);

    public sealed record ResultsActionDefinition(string Id, LocalisableString Text, IconUsage Icon,
                                                Func<ResultsActionContext, bool> IsAvailable, Action<ResultsActionContext> Action,
                                                OverlayColourScheme ColourScheme = OverlayColourScheme.Blue);

    /// <summary>Game-wide registry of additional score actions. Access from the update thread.</summary>
    public sealed class ResultsActionRegistry
    {
        private readonly Dictionary<string, ResultsActionDefinition> actions = new Dictionary<string, ResultsActionDefinition>(StringComparer.Ordinal);

        public event Action? Changed;

        public IReadOnlyList<ResultsActionDefinition> Actions => actions.Values.ToArray();

        public IDisposable Register(ResultsActionDefinition definition)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(definition.Id);
            ArgumentNullException.ThrowIfNull(definition.Action);
            ArgumentNullException.ThrowIfNull(definition.IsAvailable);
            if (!actions.TryAdd(definition.Id, definition))
                throw new ArgumentException("An action with this ID is already registered.", nameof(definition));

            try
            {
                Changed?.Invoke();
            }
            catch
            {
                actions.Remove(definition.Id);
                throw;
            }

            return new Registration(this, definition);
        }

        internal bool IsRegistered(ResultsActionDefinition definition) => actions.TryGetValue(definition.Id, out var current) && ReferenceEquals(current, definition);

        private sealed class Registration : IDisposable
        {
            private readonly ResultsActionRegistry registry;
            private readonly ResultsActionDefinition definition;

            public Registration(ResultsActionRegistry registry, ResultsActionDefinition definition)
            {
                this.registry = registry;
                this.definition = definition;
            }

            public void Dispose()
            {
                if (!registry.IsRegistered(definition))
                    return;

                registry.actions.Remove(definition.Id);
                registry.Changed?.Invoke();
            }
        }
    }
}
