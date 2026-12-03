// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable disable

using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Online.Server;

namespace osu.Game.Overlays.Settings.Sections.Special
{
    public partial class ServerSettingsSubsection : SettingsSubsection
    {
        protected override LocalisableString Header => OnlineSettingsStrings.ServerHeader;

        private FormDropdown<IServer> dropdown;
        private readonly Bindable<IServer> selectedServer = new Bindable<IServer>();

        [BackgroundDependencyLoader(true)]
        private void load(OsuConfigManager config, IServerRegistry registry, IServerManager serverManager)
        {
            // The server subsystem is only wired on builds that reference osu.Game.API
            // (e.g. the desktop game). In other contexts (tests, tournament client) the
            // dependencies are not registered, so we simply don't render the dropdown.
            if (registry == null || serverManager == null)
                return;

            var availableServers = registry.AvailableServers
                .OrderBy(s => s.Name)
                .ToList();

            IServer initialServer = serverManager.ActiveServer.Value;

            selectedServer.Value = initialServer;

            dropdown = new FormDropdown<IServer>
            {
                Caption = OnlineSettingsStrings.ActiveServerLabel,
                HintText = OnlineSettingsStrings.ActiveServerTooltip,
                Items = availableServers,
                Current = selectedServer,
            };

            selectedServer.ValueChanged += e => serverManager.SelectServer(e.NewValue.Id);
            serverManager.ActiveServerChanged += server =>
            {
                if (!ReferenceEquals(selectedServer.Value, server))
                    selectedServer.Value = server;
            };

            var item = new SettingsItemV2(dropdown)
            {
                ShowRevertToDefaultButton = false,
            };

            // Online clients capture their endpoints at construction time and proprietary auth
            // cannot be unloaded, so a switch only takes full effect after a restart.
            item.ShowRestartRequiredNoteWhenChanged(selectedServer, server => server != null && server.Id == initialServer.Id, OnlineSettingsStrings.RestartRequiredTooltip);

            var integrityNote = new SettingsNote
            {
                RelativeSizeAxes = Axes.X,
                Margin = new MarginPadding { Top = -SettingsSection.ITEM_SPACING_V2 },
            };

            selectedServer.BindValueChanged(e => integrityNote.Current.Value = e.NewValue?.Capabilities.RequiresIntegrityMode == true
                ? new SettingsNote.Data("This server requires Integrity Mode, which disables plugins and JavaScript for the session.", SettingsNote.Type.Informational)
                : null, true);

            Children = new Drawable[]
            {
                item,
                new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = SettingsPanel.CONTENT_PADDING,
                    Child = integrityNote,
                },
            };
        }
    }
}
