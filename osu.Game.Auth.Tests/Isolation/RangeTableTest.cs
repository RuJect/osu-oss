// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

extern alias supervisor;

using System;
using System.Collections.Generic;
using NUnit.Framework;
using RangeTable = supervisor::osu.Game.Auth.Supervisor.RangeTable;

namespace osu.Game.Auth.Tests.Isolation
{
    [TestFixture]
    public class RangeTableTest
    {
        [Test]
        public void TestHalfOpenBoundaries()
        {
            var table = new RangeTable();
            table.Add(10, 20);

            Assert.That(table.Contains(9), Is.False);
            Assert.That(table.Contains(10), Is.True);
            Assert.That(table.Contains(19), Is.True);
            Assert.That(table.Contains(20), Is.False);
        }

        [Test]
        public void TestEmptyAndReversedRangesAreIgnored()
        {
            var table = new RangeTable();
            table.Add(10, 10);
            table.Add(20, 10);
            table.Add(0, 0);

            Assert.That(table.Contains(0), Is.False);
            Assert.That(table.Contains(10), Is.False);
            Assert.That(table.Contains(20), Is.False);
        }

        [Test]
        public void TestOverlappingRangesMerge()
        {
            var table = new RangeTable();
            table.Add(10, 20);
            table.Add(15, 25);

            Assert.That(table.Contains(10), Is.True);
            Assert.That(table.Contains(24), Is.True);
            Assert.That(table.Contains(25), Is.False);
        }

        [Test]
        public void TestRangeBridgingTwoExistingRangesMergesBoth()
        {
            var table = new RangeTable();
            table.Add(0, 10);
            table.Add(30, 40);
            table.Add(10, 30);

            Assert.That(table.Contains(0), Is.True);
            Assert.That(table.Contains(20), Is.True);
            Assert.That(table.Contains(39), Is.True);
            Assert.That(table.Contains(40), Is.False);
        }

        [Test]
        public void TestContainedRangeDoesNotShrinkExistingRange()
        {
            var table = new RangeTable();
            table.Add(10, 30);
            table.Add(15, 20);

            Assert.That(table.Contains(10), Is.True);
            Assert.That(table.Contains(29), Is.True);
            Assert.That(table.Contains(30), Is.False);
        }

        [Test]
        public void TestAdjacentRangesMerge()
        {
            var table = new RangeTable();
            table.Add(10, 20);
            table.Add(20, 30);

            Assert.That(table.Contains(19), Is.True);
            Assert.That(table.Contains(20), Is.True);
            Assert.That(table.Contains(29), Is.True);
            Assert.That(table.Contains(30), Is.False);
        }

        [Test]
        public void TestRangeLimit()
        {
            var table = new RangeTable();

            for (int i = 0; i < RangeTable.max_ranges; i++)
                table.Add((ulong)(i * 10), (ulong)(i * 10 + 5));

            table.Add(10_000, 10_010);
            Assert.That(table.Contains(10_000), Is.False);

            // Merging existing ranges frees slots and must still be accepted.
            table.Add(4, 16);
            Assert.That(table.Contains(0), Is.True);
            Assert.That(table.Contains(7), Is.True);
            Assert.That(table.Contains(14), Is.True);
        }

        [Test]
        public void TestGeneratedRangesMatchNaiveModel()
        {
            var random = new Random(0x10_02);
            var table = new RangeTable();
            var added = new List<(ulong Base, ulong End)>();
            ulong limit = 4096;

            for (int i = 0; i < 400; i++)
            {
                ulong a = (ulong)random.NextInt64(0, (long)limit);
                ulong b = (ulong)random.NextInt64(0, (long)limit);

                table.Add(a, b);

                if (b > a)
                    added.Add((a, b));

                for (int j = 0; j < 20; j++)
                {
                    ulong ip = (ulong)random.NextInt64(0, (long)limit + 32);
                    bool expected = naiveContains(added, ip);
                    Assert.That(table.Contains(ip), Is.EqualTo(expected), $"ip={ip} iteration={i}");
                }
            }
        }

        private static bool naiveContains(List<(ulong Base, ulong End)> ranges, ulong ip)
        {
            foreach ((ulong @base, ulong end) in ranges)
            {
                if (ip >= @base && ip < end)
                    return true;
            }

            return false;
        }
    }
}
