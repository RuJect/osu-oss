// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;

namespace osu.Game.Architecture.Tests
{
    public sealed record ArchitectureViolation(string Rule, string Location, string Message)
    {
        public override string ToString() => $"[{Rule}] {Location}: {Message}";
    }

    public static class ArchitectureAssertions
    {
        public static void AssertClean(IEnumerable<ArchitectureViolation> violations)
        {
            ArchitectureViolation[] list = violations.ToArray();

            if (list.Length == 0)
                return;

            throw new InvalidOperationException($"Architecture guards reported {list.Length} violation(s):{Environment.NewLine}{string.Join(Environment.NewLine, list.Select(v => v.ToString()))}");
        }
    }
}
