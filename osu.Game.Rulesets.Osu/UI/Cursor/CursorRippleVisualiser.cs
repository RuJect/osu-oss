// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Game.Graphics.Cursor;
using osu.Game.Rulesets.Osu.Configuration;
using osu.Game.Screens.Play;

namespace osu.Game.Rulesets.Osu.UI.Cursor
{
    public partial class CursorRippleVisualiser : CursorRippleLayer, IKeyBindingHandler<OsuAction>
    {
        private readonly Bindable<bool> showRipples = new BindableBool(true);
        private readonly HashSet<OsuAction> pressed = new HashSet<OsuAction>();

        [BackgroundDependencyLoader]
        private void load(OsuRulesetConfigManager? config)
        {
            config?.BindWith(OsuRulesetSetting.ShowCursorRipples, showRipples);
            if (config != null)
                CreateVisual = config.CreateCursorRipple;
        }

        public bool OnPressed(KeyBindingPressEvent<OsuAction> e)
        {
            if (e.Action is not (OsuAction.LeftButton or OsuAction.RightButton) || !pressed.Add(e.Action))
                return false;

            if (showRipples.Value && (Clock as IGameplayClock)?.IsRewinding != true)
                Emit(e.MousePosition);

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<OsuAction> e) => pressed.Remove(e.Action);

        public void Reset() => pressed.Clear();
    }
}
