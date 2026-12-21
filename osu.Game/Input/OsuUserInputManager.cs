// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Bindables;
using osu.Framework.Input;
using osu.Framework.Input.StateChanges.Events;
using osu.Framework.Logging;
using osu.Game.Screens.Play;
using osuTK.Input;

namespace osu.Game.Input
{
    public partial class OsuUserInputManager : UserInputManager
    {
        protected override bool AllowRightClickFromLongTouch => PlayingState.Value != LocalUserPlayingState.Playing;

        public readonly IBindable<LocalUserPlayingState> PlayingState = new Bindable<LocalUserPlayingState>();

        internal OsuUserInputManager()
        {
        }

        /// <summary>Observes root keyboard and mouse button transitions before their normal input dispatch.</summary>
        public event Action<InputStateChangeEvent>? InputStateChanged;

        public override void HandleInputStateChange(InputStateChangeEvent inputStateChange)
        {
            if (InputStateChanged != null && inputStateChange is (ButtonStateChangeEvent<Key> or ButtonStateChangeEvent<MouseButton>))
            {
                foreach (Action<InputStateChangeEvent> observer in InputStateChanged.GetInvocationList())
                {
                    try
                    {
                        observer(inputStateChange);
                    }
                    catch (Exception e)
                    {
                        Logger.Error(e, "Root input observer failed");
                    }
                }
            }

            base.HandleInputStateChange(inputStateChange);
        }

        protected override MouseButtonEventManager CreateButtonEventManagerFor(MouseButton button)
        {
            switch (button)
            {
                case MouseButton.Right:
                    return new RightMouseManager(button);
            }

            return base.CreateButtonEventManagerFor(button);
        }

        private class RightMouseManager : MouseButtonEventManager
        {
            public RightMouseManager(MouseButton button)
                : base(button)
            {
            }

            public override bool EnableDrag => true; // allow right-mouse dragging for absolute scroll in scroll containers.
            public override bool EnableClick => false;
            public override bool ChangeFocusOnClick => false;
        }
    }
}
