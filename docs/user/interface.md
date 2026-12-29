# Interface

osu!oss lets you rearrange parts of the desktop interface that are fixed in osu!lazer. The options are under **Settings -> Interface**, in the **Layout** and **Notifications** sections.

## Toolbar

Open **Settings -> Interface -> Layout** to control where the toolbar sits and which widgets it shows.

**Toolbar position** moves the toolbar to the top, bottom, left, or right edge of the screen. On the left and right edges the toolbar is drawn vertically. **Invert toolbar contents** mirrors the toolbar along its main axis, swapping the groups and reversing their contents.

The **Toolbar layout** list shows every available widget grouped under **Start**, **Center**, and **End**. Use the eye button to hide or show a widget, the up and down buttons to change its order, and the group dropdown to move it to another group. **Reset toolbar layout** restores the default layout. Toolbar buttons added by plugins and scripts also appear in this list.

![Toolbar layout settings](images/interface/toolbar-layout.png)

<!-- Screenshot: Settings -> Interface -> Layout with toolbar position and the Toolbar layout list visible. -->

The layout is saved in `config.ini` inside the `osu-oss` storage folder, so it survives restarts and updates.

## Notifications

Open **Settings -> Interface -> Notifications** to control where notifications appear.

**Notification panel position** docks the notification history panel to the left or right edge. **Notification display position** chooses the corner used for temporary notifications: top-left, top-right, bottom-left, or bottom-right.

**Mute pop-up notifications** stops temporary notifications from appearing on screen; new notifications still appear in the notification panel. **Notification transparency** makes notifications become transparent while they fade out.

![Notification settings](images/interface/notifications-settings.png)

<!-- Screenshot: Settings -> Interface -> Notifications with all four notification options visible. -->

## Settings panel

Open **Settings -> Interface -> Layout** to choose the side used by the settings panel. Set **Settings panel position** to **Left** or **Right**.

**Icon-only settings sidebar** removes the category labels from the settings sidebar and leaves only their icons. Hovering an icon shows its label. The setting applies to all settings screens.

![Settings panel on the right](images/interface/settings-layout.png)

<!-- Screenshot: Settings panel docked to the right edge with the icon-only sidebar enabled. -->

You can search for a setting by its name from the search box at the top of the settings panel. The search works across the osu!oss sections, including the detailed cursor, font, and theme options.

## Command palette

Press `Ctrl+Space` on desktop to open the command palette. It can switch rulesets, set mods, search beatmaps, select skins, open a profile, or exit the client. Type part of a command name, use `Tab` to accept a suggestion, and press `Enter` to run it.

![Command palette](images/interface/command-palette.png)

<!-- Screenshot: Command palette open with a short query and suggestions. -->

See [Command palette](extending/commands.md) for the full command list and argument syntax.

## Related interface options

The **Theme** section controls colors and glass effects. See [Themes](appearance/themes.md). **Visual Effects** controls gameplay parallax and beat-synced background flashes. See [Gameplay](gameplay.md). The **Skins** section controls the menu skin cursor and other skin options. See [Skins](appearance/skins.md).
