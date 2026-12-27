// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Cursor;
using osu.Game.Localisation;
using osu.Game.Overlays.Settings;
using osu.Game.Overlays.Settings.Sections;
using osu.Game.Overlays.Settings.Sections.Input;
using osu.Game.Overlays.Settings.Sections.Special;
using osu.Game.Rulesets;
using osuTK.Graphics;

namespace osu.Game.Overlays
{
    public partial class SettingsOverlay : SettingsPanel, INamedOverlayComponent
    {
        public IconUsage Icon => OsuIcon.Settings;
        public LocalisableString Title => SettingsStrings.HeaderTitle;
        public LocalisableString Description => SettingsStrings.HeaderDescription;

        private readonly List<SettingsSubPanel> subPanels = new List<SettingsSubPanel>();

        private SettingsSubPanel? lastOpenedSubPanel;

        [Resolved(canBeNull: true)]
        private SpecialConfigManager? specialConfig { get; set; }

        [Resolved(canBeNull: true)]
        private OsuGame? game { get; set; }

        private IBindable<bool>? iconOnlySidebar;

        protected override Drawable CreateHeader() => new SettingsHeader(Title, Description);

        protected override Drawable CreateFooter() => new OsuContextMenuContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Child = new SettingsFooter()
        };

        public SettingsOverlay()
            : base(false)
        {
        }

        protected override bool ApplyScreenDocking => true;

        protected override void OnPanelPositionChanged()
        {
            foreach (var panel in subPanels)
                updateSubPanelPosition(panel);
        }

        private void updateSubPanelPosition(SettingsSubPanel panel)
        {
            if (PanelPosition == SettingsPanelPosition.Right)
                panel.Anchor = panel.Origin = Anchor.TopRight;
            else
            {
                panel.Anchor = Anchor.TopRight;
                panel.Origin = Anchor.TopLeft;
            }

            panel.HostPosition = PanelPosition;
        }

        public override bool AcceptsFocus => lastOpenedSubPanel == null || lastOpenedSubPanel.State.Value == Visibility.Hidden;

        public void ShowAtControl<T>() where T : Drawable
        {
            // if search isn't cleared then the target control won't be visible if it doesn't match the query
            SearchTextBox.Current.SetDefault();

            Show();

            // wait for load of sections
            if (!SectionsContainer.Any())
            {
                Scheduler.Add(ShowAtControl<T>);
                return;
            }

            SectionsContainer.ScrollTo(SectionsContainer.ChildrenOfType<T>().Single());
        }

        protected override float ExpandedPosition => PanelPosition == SettingsPanelPosition.Left && lastOpenedSubPanel?.State.Value == Visibility.Visible
            ? -PANEL_WIDTH
            : base.ExpandedPosition;

        [BackgroundDependencyLoader]
        private void load(RulesetStore rulesets)
        {
            var sections = new List<SettingsSection>
            {
                // This list should be kept in sync with ScreenBehaviour.
                new GeneralSection(),
                new SkinSection(),
                new InputSection(createSubPanel(new KeyBindingPanel())),
                new UserInterfaceSection(),
                new GameplaySection()
            };

            foreach (Ruleset ruleset in rulesets.AvailableRulesets.Select(info => info.CreateInstance()))
            {
                try
                {
                    SettingsSubsection? section = ruleset.CreateSettings();

                    if (section != null)
                        sections.Add(new RulesetSection(ruleset, section));
                }
                catch (Exception e)
                {
                    RulesetStore.LogRulesetFailure(ruleset.RulesetInfo, e);
                }
            }

            sections.AddRange(new SettingsSection[]
            {
                new AudioSection(),
                new GraphicsSection(),
                new OnlineSection(),
                new MaintenanceSection(),
                new SpecialSection(@"Special", OsuIcon.Star,
                    new SettingsNote
                    {
                        RelativeSizeAxes = Axes.X,
                        Current =
                        {
                            Value = new SettingsNote.Data(
                                @"Settings specific to osu!oss. Use the categories below to configure them.",
                                SettingsNote.Type.Informational)
                        },
                    }),
                new SpecialSection(@"Interface", FontAwesome.Solid.Palette,
                    new InterfaceLayoutSettings(),
                    new NotificationSettings(),
                    new ThemeSettingsSubsection(),
                    new VisualEffectsSettings())
                {
                    UseSmallerSidebarButton = true,
                },
                new SpecialSection(@"Skinning", OsuIcon.SkinA,
                    new SkinningSettings(),
                    new FontSettingsSubsection())
                {
                    UseSmallerSidebarButton = true,
                },
                new SpecialSection(@"Gameplay", OsuIcon.Play,
                    new GameplaySettings(),
                    new ModsSettings(),
                    new GameplayCameraSettingsSubsection(),
                    new AudioOffsetSettings())
                {
                    UseSmallerSidebarButton = true,
                },
                new SpecialSection(@"Cursor", OsuIcon.GameplayA,
                    new CursorTrailSettingsSubsection(),
                    new GhostingSettingsSubsection(),
                    new CursorEffectsSettingsSubsection(),
                    new TrailMotionBlurSettingsSubsection())
                {
                    UseSmallerSidebarButton = true,
                },
                new SpecialSection(@"Songs", OsuIcon.Music,
                    new SongSelectSettings(),
                    new LegacySongSelectSettings())
                {
                    UseSmallerSidebarButton = true,
                },
                new SpecialSection(@"Online", OsuIcon.Global,
                    new ServerSettingsSubsection(),
                    new IntegrityModeSettings(),
                    new ScoreSubmissionSettings())
                {
                    UseSmallerSidebarButton = true,
                },
                createExtrasSection(),
                new DebugSection()
            });

            var today = DateTimeOffset.Now;
            if (today.Month == 4 && today.Day == 1)
                sections.Insert(9, new AfToggleSection());

            foreach (var s in sections)
                AddSection(s);

            foreach (var s in subPanels)
                ContentContainer.Add(s);

            iconOnlySidebar = specialConfig?.GetBindable<bool>(SpecialSetting.IconOnlySettingsSidebar);
            iconOnlySidebar?.BindValueChanged(_ => updateSidebarExpansion());
            updateSidebarExpansion();
        }

        private SpecialSection createExtrasSection()
        {
            var children = new List<Drawable>
            {
                new LocalOptionsSettings(),
                new PluginSettings(),
                new BanchoAuthorizationSettings(),
                new MaintenanceSettings(),
            };

            if (game?.IntegrityModeActive != true)
                children.Insert(1, new ScriptingSettings());

            return new SpecialSection(@"Extras", OsuIcon.Folder, children.ToArray())
            {
                UseSmallerSidebarButton = true,
            };
        }

        private T createSubPanel<T>(T subPanel)
            where T : SettingsSubPanel
        {
            subPanel.Depth = 1;
            updateSubPanelPosition(subPanel);
            subPanel.State.ValueChanged += e => subPanelStateChanged(subPanel, e);

            subPanels.Add(subPanel);

            return subPanel;
        }

        private void subPanelStateChanged(SettingsSubPanel panel, ValueChangedEvent<Visibility> state)
        {
            switch (state.NewValue)
            {
                case Visibility.Visible:
                    lastOpenedSubPanel = panel;
                    updateSidebarExpansion();
                    Sidebar.FadeColour(Color4.DarkGray, 300, Easing.OutQuint);

                    SectionsContainer.FadeOut(300, Easing.OutQuint);

                    if (PanelPosition == SettingsPanelPosition.Left)
                        ContentContainer.MoveToX(ExpandedPosition, 500, Easing.OutQuint);

                    break;

                case Visibility.Hidden:
                    updateSidebarExpansion();
                    Sidebar.FadeColour(Color4.White, 300, Easing.OutQuint);

                    SectionsContainer.FadeIn(500, Easing.OutQuint);

                    if (PanelPosition == SettingsPanelPosition.Left)
                        ContentContainer.MoveToX(0, 500, Easing.OutQuint);

                    break;
            }
        }

        private bool isSubPanelVisible => lastOpenedSubPanel?.State.Value == Visibility.Visible;

        private void updateSidebarExpansion() => Sidebar.Expanded.Value = !isSubPanelVisible && iconOnlySidebar?.Value != true;

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            if (PanelPosition == SettingsPanelPosition.Right)
                Width = isSubPanelVisible ? WIDTH : PANEL_WIDTH + Sidebar.DrawWidth;
        }
    }
}
