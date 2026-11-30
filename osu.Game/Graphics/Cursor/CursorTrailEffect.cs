// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Localisation;

namespace osu.Game.Graphics.Cursor
{
    /// <summary>
    /// Describes a cursor trail style that can be selected from the trail settings.
    /// </summary>
    public class CursorTrailEffect
    {
        /// <summary>
        /// A stable identifier used to persist the user's selection.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// The name displayed to the user.
        /// </summary>
        public LocalisableString DisplayName { get; }

        /// <summary>
        /// Creates a new instance of the trail.
        /// </summary>
        public Func<CursorTrail> CreateTrail { get; }

        public CursorTrailEffect(string id, LocalisableString displayName, Func<CursorTrail> createTrail)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("Effect id must not be empty.", nameof(id));

            Id = id;
            DisplayName = displayName;
            CreateTrail = createTrail ?? throw new ArgumentNullException(nameof(createTrail));
        }

        public override string ToString() => DisplayName.ToString();
    }
}
