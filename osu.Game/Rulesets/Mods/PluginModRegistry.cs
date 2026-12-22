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

        public static bool IsPluginIdentifier(string? identifier) => identifier?.StartsWith("plugin:", StringComparison.OrdinalIgnoreCase) == true;

        internal static Usage AcquireUsage(IEnumerable<Mod> mods, string ruleset)
        {
            HashSet<Scope>? owners = null;
            lock (sync)
            {
                foreach (var mod in mods)
                {
                    if (mod is PluginMod pluginMod)
                    {
                        Registration? registration = pluginMod.Registration;
                        if (registration == null || registration.Ruleset != ruleset || registration.Owner.Failure != null ||
                            (!registrations.Contains(registration) && pluginMod.UsagePermit?.Contains(registration.Owner) != true))
                            throw new InvalidOperationException($"Plugin mod {registration?.Identifier ?? mod.GetType().Name} is no longer available for {ruleset}.");

                        (owners ??= new HashSet<Scope>()).Add(registration.Owner);
                    }
                    else if (mod is UnknownMod unknown && IsPluginIdentifier(unknown.OriginalAcronym))
                        throw new InvalidOperationException($"Required plugin mod {unknown.OriginalAcronym} is missing or has an incompatible replay version.");
                }

                if (owners == null)
                    return Usage.EMPTY;

                foreach (var owner in owners)
                    owner.Users++;
            }

            return new Usage(owners);
        }

        internal sealed class Usage : IDisposable
        {
            public static readonly Usage EMPTY = new Usage(null);

            private HashSet<Scope>? owners;

            public Usage(HashSet<Scope>? owners)
            {
                this.owners = owners;
            }

            // Only independent mod instances belonging to an already acquired session or calculation
            // receive a permit. New sessions resolve fresh configured mods from the published catalog.
            public void AuthorizeMods(IEnumerable<Mod> mods)
            {
                lock (sync)
                {
                    foreach (var mod in mods.OfType<PluginMod>())
                    {
                        if (mod.Registration == null || owners?.Contains(mod.Registration.Owner) != true)
                            throw new InvalidOperationException($"No active usage for plugin mod {mod.Registration?.Identifier ?? mod.GetType().Name}.");
                        mod.UsagePermit = this;
                    }
                }
            }

            internal bool Contains(Scope scope) => owners?.Contains(scope) == true;

            public bool IsFaulted
            {
                get
                {
                    if (ReferenceEquals(this, EMPTY))
                        return false;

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
            if (mod is PluginMod plugin && plugin.Registration.Owner.Failure != null)
                throw new InvalidOperationException($"Plugin mod {plugin.SerializationAcronym} has failed.");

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

        /// <summary>
        /// Invokes a mod hook outside beatmap conversion. Plugin faults invalidate the activation and
        /// the player observes the failed usage before continuing gameplay.
        /// </summary>
        public static bool TryInvoke(Mod mod, Action action)
        {
            if (mod is not PluginMod plugin)
            {
                action();
                return true;
            }

            Usage usage;
            try
            {
                usage = AcquireUsage(new[] { mod }, plugin.Registration.Ruleset);
            }
            catch (InvalidOperationException)
            {
                return false;
            }

            using (usage)
            {
                try
                {
                    action();
                    return true;
                }
                catch (Exception e)
                {
                    plugin.Registration.Owner.Deactivate(e);
                    return false;
                }
            }
        }

        /// <summary>Invokes a mod callback, returning the supplied fallback when a plugin is unavailable or fails.</summary>
        public static T InvokeOrDefault<T>(Mod mod, Func<T> action, T fallback)
        {
            if (mod is not PluginMod)
                return action();

            T result = fallback;
            TryInvoke(mod, () => result = action());
            return result;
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
            public string PluginName { get; }

            public Scope(string pluginId, string? pluginName = null)
            {
                PluginId = pluginId;
                PluginName = string.IsNullOrWhiteSpace(pluginName) ? pluginId : pluginName;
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

            public void Reactivate()
            {
                lock (sync)
                {
                    if (pending.Count == 0 || failure != null || registrations.Any(r => r.Owner == this))
                        return;

                    registrations.AddRange(pending);
                }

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
