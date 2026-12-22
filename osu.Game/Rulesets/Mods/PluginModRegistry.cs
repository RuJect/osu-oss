// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace osu.Game.Rulesets.Mods
{
    /// <summary>The process-wide catalog of plugin mods, separate from the cached stock mod definitions.</summary>
    public static class PluginModRegistry
    {
        private static readonly object sync = new object();
        private static readonly List<Registration> registrations = new List<Registration>();

        public static event Action? Changed;

        public static IReadOnlyList<PluginMod> GetMods(string ruleset)
        {
            lock (sync)
                return registrations.Where(r => r.Ruleset == ruleset).Select(r => r.Prototype).ToArray();
        }

        public static bool IsPluginIdentifier(string identifier) => identifier.StartsWith("plugin:", StringComparison.OrdinalIgnoreCase);

        internal static Usage AcquireUsage(IEnumerable<Mod> mods, string ruleset)
        {
            var owners = new HashSet<Scope>();
            lock (sync)
            {
                foreach (var mod in mods)
                {
                    if (mod is PluginMod pluginMod)
                    {
                        Registration? registration = pluginMod.Registration;
                        if (registration == null || registration.Ruleset != ruleset || !registrations.Contains(registration))
                            throw new InvalidOperationException($"Plugin mod {mod.Name} is no longer available for {ruleset}.");

                        owners.Add(registration.Owner);
                    }
                    else if (mod is UnknownMod unknown && IsPluginIdentifier(unknown.OriginalAcronym))
                        throw new InvalidOperationException($"Required plugin mod {unknown.OriginalAcronym} is missing or has an incompatible replay version.");
                }

                foreach (var owner in owners)
                    owner.Users++;
            }

            return new Usage(owners);
        }

        internal sealed class Usage : IDisposable
        {
            private HashSet<Scope>? owners;

            public Usage(HashSet<Scope> owners)
            {
                this.owners = owners;
            }

            public bool IsFaulted
            {
                get
                {
                    lock (sync)
                        return owners?.Any(owner => owner.Failure != null) == true;
                }
            }

            public void Dispose()
            {
                lock (sync)
                {
                    if (owners == null)
                        return;

                    foreach (var owner in owners)
                        owner.Users--;
                    owners = null;
                }
            }
        }

        internal static void Invoke(Mod mod, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e) when (mod is PluginMod && e is not OperationCanceledException)
            {
                ((PluginMod)mod).Registration.Owner.Deactivate(e);
                throw;
            }
        }

        internal sealed class Registration
        {
            public readonly Scope Owner;
            public readonly string Ruleset;
            public readonly string Identifier;
            public readonly string RuntimeIdentity = Guid.NewGuid().ToString();
            public readonly PluginMod Prototype;

            public Registration(Scope owner, string ruleset, string identifier, PluginMod prototype)
            {
                Owner = owner;
                Ruleset = ruleset;
                Identifier = identifier;
                Prototype = prototype;
                prototype.Registration = this;
            }
        }

        /// <summary>Registrations staged by a single plugin activation.</summary>
        internal sealed class Scope : IDisposable
        {
            private readonly List<Registration> pending = new List<Registration>();
            private bool accepting;
            private bool registrationClosed;
            internal int Users;
            private Exception? failure;

            public Exception? Failure
            {
                get
                {
                    lock (sync)
                        return failure;
                }
            }

            public bool HasUsers
            {
                get
                {
                    lock (sync)
                        return Users > 0;
                }
            }

            public void BeginRegistration()
            {
                lock (sync)
                {
                    if (registrationClosed)
                        throw new InvalidOperationException("Registration scope is closed.");
                    accepting = true;
                }
            }

            public void EndRegistration()
            {
                lock (sync)
                {
                    accepting = false;
                    registrationClosed = true;
                }
            }
            public string PluginId { get; }

            public Scope(string pluginId)
            {
                PluginId = pluginId;
            }

            public void Register<T>(string modId, string ruleset, int replayVersion) where T : PluginMod, new()
            {
                ArgumentException.ThrowIfNullOrEmpty(ruleset);
                if (!Regex.IsMatch(modId, "^[a-z][a-z0-9_]*$"))
                    throw new ArgumentException("Mod ID must contain lowercase letters, digits and underscores.", nameof(modId));
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(replayVersion);

                lock (sync)
                {
                    if (!accepting)
                        throw new InvalidOperationException("Mods can only be registered during plugin Load().");

                    string identifier = $"plugin:{PluginId}:{modId}:{replayVersion}";
                    if (pending.Any(r => r.Ruleset == ruleset && r.Identifier == identifier))
                        throw new InvalidOperationException($"Duplicate mod registration: {identifier} ({ruleset})");

                    pending.Add(new Registration(this, ruleset, identifier, new T()));
                }
            }

            public void Publish()
            {
                lock (sync)
                {
                    if (!registrationClosed || failure != null)
                        throw new InvalidOperationException("Registration scope is not ready to publish.");

                    if (pending.Any(r => registrations.Any(existing => existing.Identifier == r.Identifier && existing.Ruleset == r.Ruleset)))
                        throw new InvalidOperationException("A plugin mod identifier is already registered.");

                    registrations.AddRange(pending);
                }

                if (pending.Count > 0)
                    Changed?.Invoke();
            }

            public void Deactivate(Exception? error = null)
            {
                bool changed;
                lock (sync)
                {
                    accepting = false;
                    registrationClosed = true;
                    failure ??= error;
                    changed = registrations.RemoveAll(r => r.Owner == this) > 0;
                }

                if (changed)
                    Changed?.Invoke();
            }

            public void Dispose()
            {
                Deactivate();
                lock (sync)
                    pending.Clear();
            }
        }
    }
}
