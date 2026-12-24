// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Runtime.InteropServices;
using NUnit.Framework;
using osu.Game.Auth.Redirect.Isolation;

namespace osu.Game.Auth.Tests.Isolation
{
    [TestFixture]
    public class ControlProtocolTest
    {
        [Test]
        public void TestMessageLayoutMatchesWireFormat()
        {
            Assert.That(ControlProtocol.RANGE_MESSAGE_SIZE, Is.EqualTo(24));
            Assert.That(Marshal.SizeOf<ControlProtocol.RangeMessage>(), Is.EqualTo(ControlProtocol.RANGE_MESSAGE_SIZE));
        }

        [Test]
        public void TestCreateRejectsEmptyAndReversedRanges()
        {
            Assert.That(ControlProtocol.TryCreateRange(10, 10, out _), Is.False);
            Assert.That(ControlProtocol.TryCreateRange(20, 10, out _), Is.False);
            Assert.That(ControlProtocol.TryCreateRange(10, 11, out ControlProtocol.RangeMessage message), Is.True);
            Assert.That(message.Magic, Is.EqualTo(ControlProtocol.RANGE_MAGIC));
            Assert.That(message.Base, Is.EqualTo(10));
            Assert.That(message.End, Is.EqualTo(11));
            Assert.That(message.IsValid, Is.True);
        }

        [Test]
        public void TestRoundTrip()
        {
            Assert.That(ControlProtocol.TryCreateRange(0x7f00_0000_1000, 0x7f00_0000_2000, out ControlProtocol.RangeMessage message), Is.True);

            byte[] buffer = new byte[ControlProtocol.RANGE_MESSAGE_SIZE];
            Assert.That(ControlProtocol.TryWriteRange(buffer, in message), Is.True);
            Assert.That(ControlProtocol.TryParseRange(buffer, out ControlProtocol.RangeMessage parsed), Is.True);
            Assert.That(parsed.Magic, Is.EqualTo(message.Magic));
            Assert.That(parsed.Reserved, Is.EqualTo(message.Reserved));
            Assert.That(parsed.Base, Is.EqualTo(message.Base));
            Assert.That(parsed.End, Is.EqualTo(message.End));
        }

        [Test]
        public void TestTruncatedMessageIsRejected()
        {
            Assert.That(ControlProtocol.TryCreateRange(1, 2, out ControlProtocol.RangeMessage message), Is.True);

            byte[] full = new byte[ControlProtocol.RANGE_MESSAGE_SIZE];
            Assert.That(ControlProtocol.TryWriteRange(full, in message), Is.True);

            for (int length = 0; length < ControlProtocol.RANGE_MESSAGE_SIZE; length++)
            {
                Assert.That(ControlProtocol.TryParseRange(full.AsSpan(0, length), out _), Is.False, $"length={length}");
            }
        }

        [Test]
        public void TestInvalidMagicIsRejected()
        {
            Assert.That(ControlProtocol.TryCreateRange(1, 2, out ControlProtocol.RangeMessage message), Is.True);

            byte[] buffer = new byte[ControlProtocol.RANGE_MESSAGE_SIZE];
            Assert.That(ControlProtocol.TryWriteRange(buffer, in message), Is.True);
            buffer[0] ^= 0xFF;

            Assert.That(ControlProtocol.TryParseRange(buffer, out _), Is.False);
        }

        [Test]
        public void TestEmptyOrReversedWireRangeIsRejected()
        {
            var invalid = new ControlProtocol.RangeMessage
            {
                Magic = ControlProtocol.RANGE_MAGIC,
                Base = 20,
                End = 20,
            };

            byte[] buffer = new byte[ControlProtocol.RANGE_MESSAGE_SIZE];
            MemoryMarshal.Write(buffer, in invalid);

            Assert.That(ControlProtocol.TryParseRange(buffer, out _), Is.False);
            Assert.That(ControlProtocol.TryWriteRange(buffer, in invalid), Is.False);
        }

        [Test]
        public void TestWriteRejectsSmallDestination()
        {
            Assert.That(ControlProtocol.TryCreateRange(1, 2, out ControlProtocol.RangeMessage message), Is.True);
            Assert.That(ControlProtocol.TryWriteRange(new byte[ControlProtocol.RANGE_MESSAGE_SIZE - 1], in message), Is.False);
        }

        [Test]
        public void TestRandomBytesNeverThrow()
        {
            var random = new Random(0xC0DE);

            for (int length = 0; length <= 48; length++)
            {
                for (int i = 0; i < 50; i++)
                {
                    byte[] data = new byte[length];
                    random.NextBytes(data);

                    bool parsed = false;
                    ControlProtocol.RangeMessage message = default;

                    Assert.DoesNotThrow(() => parsed = ControlProtocol.TryParseRange(data, out message));

                    if (parsed)
                    {
                        Assert.That(message.Magic, Is.EqualTo(ControlProtocol.RANGE_MAGIC));
                        Assert.That(message.End, Is.GreaterThan(message.Base));
                    }
                }
            }
        }

        [Test]
        public void TestRandomValidRangesRoundTrip()
        {
            var random = new Random(0xBEEF);
            byte[] buffer = new byte[ControlProtocol.RANGE_MESSAGE_SIZE];
            byte[] randomBytes = new byte[sizeof(ulong)];

            for (int i = 0; i < 200; i++)
            {
                random.NextBytes(randomBytes);
                ulong a = BitConverter.ToUInt64(randomBytes);
                random.NextBytes(randomBytes);
                ulong b = BitConverter.ToUInt64(randomBytes);

                if (a == b)
                    b = a == ulong.MaxValue ? a - 1 : a + 1;

                bool expected = b > a;
                bool created = ControlProtocol.TryCreateRange(a, b, out ControlProtocol.RangeMessage message);
                Assert.That(created, Is.EqualTo(expected));

                if (!created)
                    continue;

                Assert.That(ControlProtocol.TryWriteRange(buffer, in message), Is.True);
                Assert.That(ControlProtocol.TryParseRange(buffer, out ControlProtocol.RangeMessage parsed), Is.True);
                Assert.That(parsed.Base, Is.EqualTo(a));
                Assert.That(parsed.End, Is.EqualTo(b));
            }
        }
    }
}
