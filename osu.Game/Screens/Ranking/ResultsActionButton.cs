// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Screens;
using osu.Game.Graphics.UserInterface;

namespace osu.Game.Screens.Ranking
{
    internal partial class ResultsActionButton : ShearedButtonWithIcon
    {
        private readonly ResultsActionRegistry registry;
        private readonly ResultsActionDefinition definition;
        private readonly OsuScreen screen;
        private readonly IResultsActionSource source;
        private ResultsActionContext? currentContext;

        public ResultsActionButton(ResultsActionRegistry registry, ResultsActionDefinition definition, OsuScreen screen, IResultsActionSource source)
        {
            this.registry = registry;
            this.definition = definition;
            this.screen = screen;
            this.source = source;

            AllowDefaultAction = false;
            Width = 130;
            Text = definition.Text;
            Icon = definition.Icon;
            Enabled.Value = false;
            Action = invoke;
        }

        protected override void Update()
        {
            base.Update();
            Enabled.Value = tryGetContext(out _);
        }

        private bool tryGetContext(out ResultsActionContext context)
        {
            context = null!;
            if (!IsFooterButtonPresented || !registry.IsRegistered(definition) || !screen.IsCurrentScreen() || source.CurrentScore is not { } score)
                return false;

            if (!ReferenceEquals(currentContext?.Score, score))
                currentContext = new ResultsActionContext(screen, score);

            context = currentContext!;
            return definition.IsAvailable(context);
        }

        private void invoke()
        {
            if (tryGetContext(out var context))
                definition.Action(context);
        }
    }
}
