// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Game.API.Services;
using osuTK.Input;

namespace osu.Game.API.BuiltInPlugins.KeyOverlay
{
    internal sealed class KeyOverlayModel
    {
        private readonly HashSet<Key> keys = new HashSet<Key>();
        private readonly HashSet<MouseButton> buttons = new HashSet<MouseButton>();
        private readonly Dictionary<string, long> pendingPresses = new Dictionary<string, long>();
        private readonly List<KeyOverlayEntry> entries = new List<KeyOverlayEntry>();
        private long sequence;

        public IReadOnlyList<KeyOverlayEntry> Entries => entries;

        public void Observe(RootInputEvent change, double time, bool logPress, bool logRelease, bool showMouse, bool showSpecial, int deduplicationWindow = 0)
        {
            switch (change)
            {
                case RootInputReset:
                    Clear();
                    break;

                case RootKeyChanged key:
                    bool transitioned = key.Pressed ? keys.Add(key.Key) : keys.Remove(key.Key);
                    if (transitioned && key.Key != Key.Unknown)
                        add(keyLabel(key.Key), key.Pressed, time, logPress, logRelease, showSpecial || !IsSpecial(key.Key), deduplicationWindow);
                    break;

                case RootMouseButtonChanged mouse:
                    bool mouseTransitioned = mouse.Pressed ? buttons.Add(mouse.Button) : buttons.Remove(mouse.Button);
                    if (mouseTransitioned)
                        add(mouseLabel(mouse.Button), mouse.Pressed, time, logPress, logRelease, showMouse, deduplicationWindow);
                    break;
            }
        }

        public void Prune(double time, double visibleDuration, double fadeDuration, int limit)
        {
            entries.RemoveAll(entry => time - entry.Time >= visibleDuration + fadeDuration);
            if (entries.Count > limit)
                entries.RemoveRange(limit, entries.Count - limit);
        }

        public static float Alpha(KeyOverlayEntry entry, double time, double visibleDuration, double fadeDuration)
            => time - entry.Time <= visibleDuration ? 1 : fadeDuration <= 0 ? 0 : (float)Math.Clamp(1 - (time - entry.Time - visibleDuration) / fadeDuration, 0, 1);

        public void Clear()
        {
            keys.Clear();
            buttons.Clear();
            entries.Clear();
            pendingPresses.Clear();
        }

        private void add(string label, bool pressed, double time, bool logPress, bool logRelease, bool visible, int deduplicationWindow)
        {
            bool hadPress = pendingPresses.Remove(label, out long previousSequence);

            if (!visible || !(pressed ? logPress : logRelease))
                return;

            if (!pressed && hadPress && deduplicationWindow > 0)
            {
                int index = entries.FindIndex(entry => entry.Sequence == previousSequence);
                if (index >= 0)
                {
                    KeyOverlayEntry prior = entries[index];
                    if (time - prior.Time <= deduplicationWindow)
                    {
                        entries[index] = prior with { IsTap = true, Time = time };
                        return;
                    }
                }
            }

            var entry = new KeyOverlayEntry(++sequence, label, pressed, time);
            entries.Insert(0, entry);
            if (pressed)
                pendingPresses[label] = entry.Sequence;
        }

        internal static bool IsSpecial(Key key)
            => !(key >= Key.A && key <= Key.Z
                 || key >= Key.Number0 && key <= Key.Number9
                 || key >= Key.Keypad0 && key <= Key.Keypad9
                 || key == Key.Space
                 || key.ToString() is "Comma" or "Period" or "Slash" or "BackSlash" or "Semicolon" or "Quote" or "BracketLeft" or "BracketRight" or "Minus" or "Plus" or "Tilde"
                     or "KeypadAdd" or "KeypadSubtract" or "KeypadMultiply" or "KeypadDivide" or "KeypadDecimal");

        private static string keyLabel(Key key)
        {
            if (key >= Key.Number0 && key <= Key.Number9)
                return ((int)(key - Key.Number0)).ToString();

            return key switch
            {
                Key.LControl => "LCtrl",
                Key.RControl => "RCtrl",
                Key.Escape => "Esc",
                Key.BackSpace => "Backspace",
                _ => key.ToString(),
            };
        }

        private static string mouseLabel(MouseButton button) => button switch
        {
            MouseButton.Left => "M1",
            MouseButton.Right => "M2",
            MouseButton.Middle => "M3",
            _ => $"M{(int)button + 1}",
        };
    }
}
