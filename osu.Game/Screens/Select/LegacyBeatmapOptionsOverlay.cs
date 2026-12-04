// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Input.Bindings;
using osu.Game.Localisation;
using osu.Game.Overlays;
using WebCommonStrings = osu.Game.Resources.Localisation.Web.CommonStrings;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Screens.Select
{
    public partial class LegacyBeatmapOptionsOverlay : OsuFocusedOverlayContainer
    {
        // the dialog darkens what is behind it itself; lazer's dimming of the screen on top made it near black.
        protected override bool DimMainContent => false;

        private readonly List<(Action action, bool keepOpen)> actions = new List<(Action, bool)>();
        private FillFlowContainer buttons = null!;
        private OsuTextFlowContainer heading = null!;

        [Resolved]
        private BeatmapSetOverlay? beatmapOverlay { get; set; }

        public LegacyBeatmapOptionsOverlay()
        {
            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = Color4.Black, Alpha = 0.85f },
                new DrawSizePreservingFillContainer
                {
                    TargetDrawSize = new Vector2(640, 480),
                    Children = new Drawable[]
                    {
                        heading = new OsuTextFlowContainer(t => t.Font = OsuFont.Inter.With(size: 24))
                        {
                            RelativeSizeAxes = Axes.X,
                            Width = 0.98f,
                            AutoSizeAxes = Axes.Y,
                            Position = new Vector2(6, 2),
                        },
                        buttons = new FillFlowContainer
                        {
                            Anchor = Anchor.TopCentre,
                            Origin = Anchor.TopCentre,
                            Y = 80,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 12),
                        },
                    },
                },
            };
        }

        public void ShowFor(ISongSelect songSelect, BeatmapInfo beatmap)
        {
            buttons.Clear();
            actions.Clear();
            var artist = new RomanisableString(beatmap.Metadata.ArtistUnicode, beatmap.Metadata.Artist);
            var title = new RomanisableString(beatmap.Metadata.TitleUnicode, beatmap.Metadata.Title);
            heading.Text = LocalisableString.Interpolate($"{artist} - {title}");
            heading.NewLine();
            heading.AddText(UserInterfaceStrings.LegacyBeatmapOptionsPrompt);

            var destructive = new Color4(233, 49, 0, 255);
            var purple = new Color4(187, 104, 194, 255);
            var blue = new Color4(31, 160, 222, 255);

            add(CollectionsStrings.ManageCollectionsTitle, new Color4(133, 184, 31, 255), songSelect.ManageCollections);
            if (beatmap.BeatmapSet != null)
                add(CommonStrings.DeleteWithConfirmation, destructive, () => songSelect.Delete(beatmap.BeatmapSet));

            if (beatmap.OnlineID > 0 && beatmapOverlay != null)
                add(CommonStrings.Details, blue, () => beatmapOverlay.FetchAndShowBeatmap(beatmap.OnlineID));

            if (songSelect is SoloSongSelect solo)
            {
                add(UserInterfaceStrings.LegacyBeatmapOptionsRemoveFromUnplayed, purple, () => solo.RemoveFromUnplayed(beatmap));
                add(UserInterfaceStrings.LegacyBeatmapOptionsClearLocalScores, purple, () => solo.ClearLocalScores(beatmap));
                add(ButtonSystemStrings.Edit.ToSentence(), destructive, () => solo.Edit(beatmap));
            }

            add(WebCommonStrings.ButtonsCancel, OsuColour.Gray(107), () => { });

            buttons.Spacing = new Vector2(0, actions.Count > 6 ? 10 : 14);
            Show();
        }

        private void add(LocalisableString text, Color4 colour, Action action, bool keepOpen = false)
        {
            actions.Add((action, keepOpen));
            int index = actions.Count - 1;
            buttons.Add(new LegacyDialogButton(LocalisableString.Interpolate($"{index + 1}. {text}"), colour, () => invoke(index))
            {
                Origin = Anchor.TopLeft,
                LabelSize = 31,
            });
        }

        private void invoke(int index)
        {
            var (action, keepOpen) = actions[index];

            if (!keepOpen)
                Hide();

            action();
        }

        public override bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            // like the mod selection, the key that opened the options closes them again rather than reaching song select's own handling.
            if (e.Action == GlobalAction.ToggleBeatmapOptions)
            {
                if (!e.Repeat)
                    Hide();
                return true;
            }

            return base.OnPressed(e);
        }

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (e.ControlPressed || e.AltPressed || e.SuperPressed)
                return base.OnKeyDown(e);

            if (!e.Repeat && ((e.Key >= Key.Number1 && e.Key <= Key.Number9) || (e.Key >= Key.Keypad1 && e.Key <= Key.Keypad9)))
            {
                int index = e.Key >= Key.Keypad1 ? e.Key - Key.Keypad1 : e.Key - Key.Number1;
                if (index < actions.Count)
                    invoke(index);
                return true;
            }

            return base.OnKeyDown(e);
        }

        protected override void PopIn() => this.FadeIn(200);
        protected override void PopOut() => this.FadeOut(200);
    }
}
