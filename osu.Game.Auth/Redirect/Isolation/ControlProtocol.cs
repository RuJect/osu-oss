// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Runtime.InteropServices;

namespace osu.Game.Auth.Redirect.Isolation
{
    /// <summary>
    /// Wire format of the game &lt;-&gt; supervisor control channel.
    /// </summary>
    public static class ControlProtocol
    {
        /// <summary>Magic of a published mapping range message (<c>"AUR0"</c>).</summary>
        public const uint RANGE_MAGIC = 0x41555230u;

        /// <summary>Size of a serialized <see cref="RangeMessage"/> in bytes.</summary>
        public const int RANGE_MESSAGE_SIZE = 24;

        /// <summary>A single mapping (<c>[base, end)</c>) of a proprietary module.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct RangeMessage
        {
            public uint Magic;
            public uint Reserved;
            public ulong Base;
            public ulong End;

            public bool IsValid => Magic == RANGE_MAGIC && End > Base;
        }

        /// <summary>Creates a validated range message for the half-open interval <c>[base, end)</c>.</summary>
        public static bool TryCreateRange(ulong @base, ulong end, out RangeMessage message)
        {
            if (end <= @base)
            {
                message = default;
                return false;
            }

            message = new RangeMessage
            {
                Magic = RANGE_MAGIC,
                Reserved = 0,
                Base = @base,
                End = end,
            };

            return true;
        }

        /// <summary>Serializes a range message into <paramref name="destination"/>.</summary>
        public static bool TryWriteRange(Span<byte> destination, in RangeMessage message)
        {
            if (destination.Length < RANGE_MESSAGE_SIZE || !message.IsValid)
                return false;

            MemoryMarshal.Write(destination, in message);
            return true;
        }

        /// <summary>
        /// Parses a single control message. Truncated messages, invalid magic values and empty or
        /// reversed ranges are rejected.
        /// </summary>
        public static bool TryParseRange(ReadOnlySpan<byte> buffer, out RangeMessage message)
        {
            if (buffer.Length < RANGE_MESSAGE_SIZE)
            {
                message = default;
                return false;
            }

            RangeMessage candidate = MemoryMarshal.Read<RangeMessage>(buffer);

            if (!candidate.IsValid)
            {
                message = default;
                return false;
            }

            message = candidate;
            return true;
        }
    }
}
