// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable disable

using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Game.Graphics.Cursor;
using osu.Game.Rulesets.Osu.Configuration;
using osu.Game.Rulesets.UI;
using osu.Game.Skinning;
using osuTK;

namespace osu.Game.Rulesets.Osu.UI.Cursor
{
    public partial class OsuCursorContainer : GameplayCursorContainer, IKeyBindingHandler<OsuAction>
    {
        public new OsuCursor ActiveCursor => (OsuCursor)base.ActiveCursor;

        protected override Drawable CreateCursor() => new OsuCursor();
        protected override Container<Drawable> Content => fadeContainer;

        private readonly Container<Drawable> fadeContainer;

        private readonly Bindable<bool> showTrail = new Bindable<bool>(true);

        private readonly CursorTrailContainer cursorTrail;

        private readonly CursorGhosting cursorGhosting;

        private readonly CursorRippleVisualiser rippleVisualiser;

        public OsuCursorContainer()
        {
            InternalChild = fadeContainer = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    cursorGhosting = new CursorGhosting(OsuCursor.CreateTrailVisual) { Depth = 2 },
                    cursorTrail = new CursorTrailContainer
                        { Depth = 1, CreateCursorVisual = OsuCursor.CreateTrailVisual },
                    rippleVisualiser = new CursorRippleVisualiser(),
                    new SkinnableDrawable(new OsuSkinComponentLookup(OsuSkinComponents.CursorParticles),
                        confineMode: ConfineMode.NoScaling),
                }
            };
        }

        [BackgroundDependencyLoader(true)]
        private void load(OsuRulesetConfigManager rulesetConfig)
        {
            rulesetConfig?.BindWith(OsuRulesetSetting.ShowCursorTrail, showTrail);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            showTrail.BindValueChanged(v => cursorTrail.FadeTo(v.NewValue ? 1 : 0, 200), true);

            ActiveCursor.CursorScale.BindValueChanged(e =>
            {
                var newScale = new Vector2(e.NewValue);

                rippleVisualiser.CursorScale = newScale;
                cursorTrail.CursorScale = newScale;
                cursorGhosting.CursorScale = newScale;
            }, true);
        }

        private readonly HashSet<OsuAction> pressed = new HashSet<OsuAction>();

        public override void ResetEffects()
        {
            pressed.Clear();
            ActiveCursor.ResetEffects();
            rippleVisualiser.Reset();
            cursorGhosting.Reset();
            cursorTrail.Reset();
        }

        private void updateExpandedState()
        {
            if (pressed.Count > 0)
                ActiveCursor.Expand();
            else
                ActiveCursor.Contract();
        }

        protected override void Update()
        {
            base.Update();

            cursorTrail.NewPartScale = ActiveCursor.CurrentExpandedScale;
            cursorTrail.PartRotation = ActiveCursor.DeformationRotation;
            cursorTrail.PartInnerRotation = ActiveCursor.InnerRotation;

            cursorGhosting.NewPartScale = ActiveCursor.CurrentExpandedScale;
            cursorGhosting.PartRotation = ActiveCursor.DeformationRotation;
            cursorGhosting.PartInnerRotation = ActiveCursor.InnerRotation;
        }

        public bool OnPressed(KeyBindingPressEvent<OsuAction> e)
        {
            switch (e.Action)
            {
                case OsuAction.LeftButton:
                case OsuAction.RightButton:
                    if (pressed.Add(e.Action))
                        updateExpandedState();
                    break;
            }

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<OsuAction> e)
        {
            switch (e.Action)
            {
                case OsuAction.LeftButton:
                case OsuAction.RightButton:
                    pressed.Remove(e.Action);

                    if (pressed.Count == 0)
                        updateExpandedState();
                    break;
            }
        }

        public override bool HandlePositionalInput =>
            true; // OverlayContainer will set this false when we go hidden, but we always want to receive input.

        protected override void PopIn()
        {
            cursorGhosting.Reset();
            cursorTrail.Reset();

            fadeContainer.FadeTo(1, 300, Easing.OutQuint);
            ActiveCursor.ScaleTo(1f, 400, Easing.OutQuint);
        }

        protected override void PopOut()
        {
            ResetEffects();

            fadeContainer.FadeTo(0.05f, 450, Easing.OutQuint);
            ActiveCursor.ScaleTo(0.8f, 450, Easing.OutQuint);
        }
    }
}
