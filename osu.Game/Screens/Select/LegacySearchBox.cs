// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.
// Ported from ShikkesoraSIM/torii-osu, commit 8d7f1f25b737263dd140bbe59b0d51b999a7fc24.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Screens.Select
{
    /// <summary>
    /// Search field for the top bar of legacy song select.
    /// A yellow-green "Search:" label followed by an inline text box over a soft dark background (so
    /// it still reads over the beatmap background, like the faint menu-button-background). It is
    /// bound two-way to the shared filter query, so typing filters the carousel just like the modern
    /// search (which is hidden).
    /// </summary>
    public partial class LegacySearchBox : CompositeDrawable
    {
        public Bindable<string> Current { get; } = new Bindable<string>();

        private const float font_size = 13 * 1.6f;
        private const float line_height = font_size * 1.25f;

        [BackgroundDependencyLoader]
        private void load()
        {
            AutoSizeAxes = Axes.Both;

            InternalChild = new Container
            {
                AutoSizeAxes = Axes.Both,
                Masking = true,
                Children = new Drawable[]
                {
                    // their top through selection-mode often cover the label, leaving the text box's start as the edge to line up with.
                    new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.X,
                        Height = line_height,
                        Direction = FillDirection.Horizontal,
                        Children = new Drawable[]
                        {
                            new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = @"Search:",
                                Font = LegacyFonts.Get(font_size, FontWeight.Bold),
                                Colour = Color4.GreenYellow,
                                Shadow = true,
                            },
                            new SearchTextBox
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Width = 174 * 1.6f,
                                Height = line_height,
                                FontSize = font_size,
                                Current = { BindTarget = Current },
                            },
                        },
                    },
                },
            };
        }

        private partial class SearchTextBox : FocusedTextBox
        {
            // Left / right arrows stay free for the carousel (previous / next group),
            public override bool HandleLeftRightArrows => false;

            protected override float LeftRightPadding => 0;

            protected override FontUsage Font => LegacyFonts.Get(FontSize, FontWeight.Bold);

            protected override SpriteText CreatePlaceholder() => new OsuSpriteText { Font = LegacyFonts.Get(font_size, FontWeight.Bold) };

            private Caret caret = null!;
            private bool caretSuppressed;

            protected override Caret CreateCaret() => caret = base.CreateCaret();

            protected override void Update()
            {
                base.Update();

                // pTextBox draws no cursor while it shows its default text ("Type to search!"), only once something is typed.
                bool suppress = string.IsNullOrEmpty(Text);

                if (suppress)
                {
                    caret.ClearTransforms(targetMember: nameof(Alpha));
                    caret.Alpha = 0;
                }
                else if (caretSuppressed && HasFocus)
                    caret.Show();

                caretSuppressed = suppress;
            }

            public SearchTextBox()
            {
                PlaceholderText = @"Type to search!";
                // As in lazer: it takes and holds focus so you can type directly without clicking.
                // It is only present in legacy mode, so it does not steal focus elsewhere.
                HoldFocus = true;
                DrawBorder = false;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                BackgroundUnfocused = Color4.Transparent;
                BackgroundFocused = Color4.Transparent;
                Placeholder.Colour = Color4.White;
            }

            protected override bool OnKeyDown(KeyDownEvent e)
            {
                // Don't consume Enter: FocusedTextBox would commit it and swallow it, and then
                // GlobalAction.Select (start the beatmap) would never fire. Let it through, the same way
                // FocusedTextBox already does with Escape for GlobalAction.Back. The search filters live through the
                // two-way binding, so no commit is needed.
                if (e.Key == Key.Enter || e.Key == Key.KeypadEnter)
                    return false;

                return base.OnKeyDown(e);
            }
        }
    }
}
