// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;

namespace osu.Game.Testing
{
    /// <summary>
    /// Temporarily changes environment variables and restores their previous values on disposal.
    /// </summary>
    public sealed class EnvironmentScope : IDisposable
    {
        private readonly List<(string Name, string? OriginalValue)> variables = new List<(string Name, string? OriginalValue)>();
        private bool disposed;

        public EnvironmentScope Track(string name)
        {
            if (!variables.Any(v => v.Name == name))
                variables.Add((name, Environment.GetEnvironmentVariable(name)));

            return this;
        }

        public EnvironmentScope Set(string name, string? value)
        {
            Track(name);
            Environment.SetEnvironmentVariable(name, value);
            return this;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            for (int i = variables.Count - 1; i >= 0; i--)
                Environment.SetEnvironmentVariable(variables[i].Name, variables[i].OriginalValue);
        }
    }
}
