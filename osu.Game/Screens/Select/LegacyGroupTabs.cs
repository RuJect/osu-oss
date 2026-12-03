// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.
// Ported from ShikkesoraSIM/torii-osu, commit 8d7f1f25b737263dd140bbe59b0d51b999a7fc24.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics.Containers;
using osu.Game.Graphics.UserInterface;
using osu.Game.Screens.Select.Filter;
using osu.Game.Skinning;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select
{
    /// <summary>
    /// The legacy song select grouping tabs: a right-to-left tab collection of crimson, skinnable
    /// It sits at the first tab's centre and handles the shared <see cref="GroupMode"/>.
    /// </summary>
    public partial class LegacyGroupTabs : CompositeDrawable
    {
        private const float u = LegacySkin.STABLE_MAGIC_SCALE_FACTOR;

        public Bindable<GroupMode> Current { get; } = new Bindable<GroupMode>();

        private static readonly (GroupMode mode, string text)[] tab_definitions =
        {
            (GroupMode.None, @"No Grouping"),
            (GroupMode.Difficulty, @"By Difficulty"),
            (GroupMode.Artist, @"By Artist"),
            (GroupMode.LastPlayed, @"Recently Played"),
            (GroupMode.Collections, @"Collections"),
        };

        private readonly List<LegacySelectionTab> tabs = new List<LegacySelectionTab>();

        [BackgroundDependencyLoader]
        private void load()
        {
            for (int i = 0; i < tab_definitions.Length; i++)
            {
                var (mode, text) = tab_definitions[i];

                var tab = new LegacySelectionTab(text, Color4.Crimson)
                {
                    Tag = mode,
                    Index = i,
                    X = -i * 74 * u,
                    Depth = i,
                    Action = () => Current.Value = mode,
                };

                tabs.Add(tab);
                AddInternal(tab);
            }
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            Current.BindValueChanged(_ => updateSelection(), true);
        }

        private void updateSelection()
        {
            foreach (var tab in tabs)
            {
                tab.Selected = (GroupMode)tab.Tag! == Current.Value;
                ChangeInternalChildDepth(tab, tab.Selected ? -1 : tab.Index);
            }
        }

        // the collection has no size of its own; it takes input wherever one of its tabs does.
        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos) => tabs.Any(t => t.ReceivePositionalInputAt(screenSpacePos));
    }
}
