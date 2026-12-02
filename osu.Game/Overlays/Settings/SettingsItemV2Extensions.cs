// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Bindables;
using osu.Framework.Localisation;

namespace osu.Game.Overlays.Settings
{
    public static class SettingsItemV2Extensions
    {
        /// <summary>
        /// Displays a note under the setting while <paramref name="current"/> differs from the value applied at startup.
        /// </summary>
        public static void ShowRestartRequiredNoteWhenChanged<T>(this SettingsItemV2 item, IBindable<T> current, T appliedValue, LocalisableString message)
        {
            item.ShowRestartRequiredNoteWhenChanged(current, value => EqualityComparer<T>.Default.Equals(value, appliedValue), message);
        }

        /// <summary>
        /// Displays a note under the setting while <paramref name="isApplied"/> returns <see langword="false"/>.
        /// </summary>
        public static void ShowRestartRequiredNoteWhenChanged<T>(this SettingsItemV2 item, IBindable<T> current, Func<T, bool> isApplied, LocalisableString message)
        {
            current.BindValueChanged(e => item.Note.Value = isApplied(e.NewValue)
                ? null
                : new SettingsNote.Data(message, SettingsNote.Type.Informational), true);
        }
    }
}
