// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Screens;
using osu.Game.Graphics;
using osu.Game.Graphics.UserInterface;
using osu.Game.Overlays;

namespace osu.Game.Screens.Ranking
{
    internal partial class ResultsActionButton : ShearedButtonWithIcon
    {
        private readonly ResultsActionTarget target;

        public ResultsActionButton(ResultsActionRegistry registry, ResultsActionDefinition definition, OsuScreen screen, IResultsActionSource source)
        {
            target = new ResultsActionTarget(registry, definition, screen, source);
            AllowDefaultAction = false;
            Width = 150;
            var colours = new OverlayColourProvider(definition.ColourScheme);
            DarkerColour = colours.Colour3;
            LighterColour = colours.Colour4;
            Text = definition.Text;
            Icon = definition.Icon;
            Enabled.Value = false;
            Action = () =>
            {
                if (IsFooterButtonPresented)
                    target.Invoke();
            };
        }

        protected override void Update()
        {
            base.Update();
            Enabled.Value = IsFooterButtonPresented && target.IsAvailable;
        }
    }

    internal partial class ClassicResultsActionButton : GrayButton
    {
        private readonly ResultsActionTarget target;
        private readonly OverlayColourProvider colours;

        public ClassicResultsActionButton(ResultsActionRegistry registry, ResultsActionDefinition definition, OsuScreen screen, IResultsActionSource source)
            : base(definition.Icon)
        {
            target = new ResultsActionTarget(registry, definition, screen, source);
            colours = new OverlayColourProvider(definition.ColourScheme);
            Width = 300;
            Height = 30;
            TooltipText = definition.Text;
            Enabled.Value = false;
            Action = target.Invoke;
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour legacyColours)
        {
            Background.Colour = colours.Hue == OverlayColourScheme.Lime.GetHue() ? legacyColours.Green : colours.Colour3;
        }

        protected override void Update()
        {
            base.Update();
            Enabled.Value = target.IsAvailable;
        }
    }

    /// <summary>Resolves the current selection and prevents invocation after a registration or screen has expired.</summary>
    internal sealed class ResultsActionTarget
    {
        private readonly ResultsActionRegistry registry;
        private readonly ResultsActionDefinition definition;
        private readonly OsuScreen screen;
        private readonly IResultsActionSource source;
        private ResultsActionContext? currentContext;

        public ResultsActionTarget(ResultsActionRegistry registry, ResultsActionDefinition definition, OsuScreen screen, IResultsActionSource source)
        {
            this.registry = registry;
            this.definition = definition;
            this.screen = screen;
            this.source = source;
        }

        public bool IsAvailable => tryGetContext(out _);

        private bool tryGetContext(out ResultsActionContext context)
        {
            context = null!;
            if (!registry.IsRegistered(definition) || !screen.IsCurrentScreen() || source.CurrentScore is not { } score)
                return false;

            if (!ReferenceEquals(currentContext?.Score, score))
                currentContext = new ResultsActionContext(screen, score);

            context = currentContext!;
            return definition.IsAvailable(context);
        }

        public void Invoke()
        {
            if (tryGetContext(out var context))
                definition.Action(context);
        }
    }
}
