// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using HarmonyLib;
using osu.Framework.Logging;
using osu.Game.API.Services;
using FrameworkLogger = osu.Framework.Logging.Logger;
using HarmonyLogger = HarmonyLib.Tools.Logger;

namespace osu.Game.API.Plugins
{
    /// <summary>
    /// Owns the Harmony instance for a single plugin. Patch classes are applied after the plugin loads and
    /// removed before it unloads; runtime patch errors are routed to the owning plugin's log.
    /// </summary>
    public sealed class PluginHarmony : IDisposable
    {
        /// <summary>Prefix used to namespace every plugin's Harmony id.</summary>
        public const string ID_PREFIX = "osu-oss.";

        private static readonly string[] patch_type_names = { "Prefix", "Postfix", "Transpiler", "Finalizer", "ReversePatch", "ILManipulator" };

        private readonly PluginManifest manifest;
        private readonly PluginManifest.PluginPermissions permissions;
        private readonly PluginLogger logger;
        private readonly OutputLog? output;
        private readonly object sync = new object();
        private readonly List<Type> applied = new List<Type>();

        private Harmony? harmony;

        public PluginHarmony(PluginManifest manifest, PluginLogger logger, OutputLog? output = null)
            : this(manifest, logger, output, manifest.Permissions)
        {
        }

        internal PluginHarmony(PluginManifest manifest, PluginLogger logger, OutputLog? output, PluginManifest.PluginPermissions permissions)
        {
            this.manifest = manifest;
            this.permissions = permissions?.Clone() ?? new PluginManifest.PluginPermissions();
            this.logger = logger;
            this.output = output;
        }

        /// <summary>Whether Harmony patches can be applied on the current runtime (dynamic code must be available).</summary>
        public static bool IsRuntimeSupported => RuntimeFeature.IsDynamicCodeSupported && RuntimeFeature.IsDynamicCodeCompiled;

        /// <summary>The applied patch classes, in application order.</summary>
        public IReadOnlyList<Type> AppliedPatchClasses
        {
            get
            {
                lock (sync)
                    return applied.ToArray();
            }
        }

        /// <summary>
        /// Applies every patch class in <paramref name="patchClasses"/>. If any class fails, all patches applied
        /// by this instance are rolled back and a <see cref="PluginHarmonyException"/> is thrown.
        /// </summary>
        public void Apply(IEnumerable<Type>? patchClasses)
        {
            if (patchClasses == null)
                return;

            Type[] types = patchClasses.Where(t => t != null).Distinct().ToArray();

            if (types.Length == 0)
                return;

            if (!permissions.CanUseHarmony)
                throw new PluginHarmonyException($"plugin '{manifest.Id}' declares Harmony patches but does not have the 'harmony' permission");

            if (!IsRuntimeSupported)
                throw new PluginHarmonyException($"Harmony patches are not supported on this runtime (dynamic code is disabled)");

            lock (sync)
            {
                if (applied.Count > 0)
                    throw new InvalidOperationException("Harmony patches are already applied");

                Harmony instance = harmony ??= new Harmony(ID_PREFIX + manifest.Id);
                var appliedNow = new List<Type>();
                Type? failing = null;

                try
                {
                    foreach (Type type in types)
                    {
                        failing = type;
                        validate(type);

                        instance.CreateClassProcessor(type, true).Patch();
                        appliedNow.Add(type);
                        register(type);
                    }
                }
                catch (Exception e)
                {
                    foreach (Type type in appliedNow)
                        unregister(type);

                    try
                    {
                        instance.UnpatchSelf();
                    }
                    catch (Exception rollback)
                    {
                        logError($"failed to roll back Harmony patches: {describe(rollback)}");
                    }

                    throw new PluginHarmonyException($"failed to apply Harmony patch class '{failing?.FullName ?? "unknown"}': {describe(e)}", e);
                }

                applied.AddRange(appliedNow);
            }
        }

        /// <summary>Removes every patch applied by this plugin. Safe to call more than once.</summary>
        public void Unapply()
        {
            lock (sync)
            {
                if (harmony != null)
                {
                    try
                    {
                        harmony.UnpatchSelf();
                    }
                    catch (Exception e)
                    {
                        logError($"failed to remove Harmony patches: {describe(e)}");
                    }
                }

                foreach (Type type in applied)
                    unregister(type);

                applied.Clear();
            }
        }

        public void Dispose() => Unapply();

        private void validate(Type type)
        {
            if (!type.IsClass)
                throw new PluginHarmonyException($"patch type '{type.FullName}' is not a class");

            HarmonyMethod container = HarmonyMethodExtensions.GetMergedFromType(type);
            bool hasPatchMethod = false;

            foreach (MethodInfo method in type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                string? patchType = getPatchType(method);

                if (patchType == null)
                    continue;

                hasPatchMethod = true;

                // Transpilers and reverse patches run at apply time, not alongside the patched method.
                if (patchType is "Transpiler" or "ReversePatch")
                    continue;

                HarmonyMethod info = container.Merge(HarmonyMethodExtensions.GetMergedFromMethod(method));

                if (info.wrapTryCatch != true)
                    throw new PluginHarmonyException($"patch method '{method.FullDescription()}' is not wrapped; add [HarmonyWrapSafe] to the method or its class");
            }

            if (!hasPatchMethod)
                throw new PluginHarmonyException($"patch class '{type.FullName}' does not declare any Harmony patch methods");
        }

        private void register(Type type)
        {
            foreach (MethodInfo method in getPatchMethods(type))
                HarmonyPatchLogRouter.Register(method.FullDescription(), manifest.Id, logger, output);
        }

        private void unregister(Type type)
        {
            foreach (MethodInfo method in getPatchMethods(type))
                HarmonyPatchLogRouter.Unregister(method.FullDescription(), logger);
        }

        private static IEnumerable<MethodInfo> getPatchMethods(Type type)
            => type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                   .Where(method => getPatchType(method) != null);

        private static string? getPatchType(MethodInfo method)
        {
            object[] attributes = method.GetCustomAttributes(true);

            foreach (string name in patch_type_names)
            {
                if (method.Name == name)
                    return name;

                foreach (object attribute in attributes)
                {
                    if (attribute.GetType().Name == "Harmony" + name)
                        return name;
                }
            }

            return null;
        }

        private void logError(string message)
        {
            logger.Error(message);
            output?.Log(OutputLevel.Error, manifest.Id, message);
        }

        private static string describe(Exception exception)
            => exception is HarmonyException && exception.InnerException != null ? exception.InnerException.Message : exception.Message;
    }

    /// <summary>Raised when a plugin's Harmony patches cannot be applied.</summary>
    public sealed class PluginHarmonyException : Exception
    {
        public PluginHarmonyException(string message)
            : base(message)
        {
        }

        public PluginHarmonyException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }

    /// <summary>
    /// Routes HarmonyX's runtime patch errors to the plugin which owns the patch. HarmonyX reports exceptions
    /// thrown by wrapped patch methods as <c>Error while running {patch}. Error: {exception}</c>; the patch
    /// description is registered when the patch is applied.
    /// </summary>
    internal static class HarmonyPatchLogRouter
    {
        private const string error_prefix = "Error while running ";
        private const string error_separator = ". Error: ";
        private const int report_every = 100;

        private static readonly object sync = new object();
        private static readonly Dictionary<string, Registration> handlers = new Dictionary<string, Registration>(StringComparer.Ordinal);
        private static readonly FrameworkLogger fallback = FrameworkLogger.GetLogger("plugins/harmony");
        private static readonly Registration fallback_registration = new Registration("harmony", new PluginLogger("harmony"), null);

        private static bool initialised;

        public static void Register(string description, string pluginId, PluginLogger logger, OutputLog? output)
        {
            ensureInitialised();

            lock (sync)
            {
                if (handlers.TryGetValue(description, out Registration? existing))
                {
                    if (ReferenceEquals(existing.Logger, logger))
                        return;

                    fallback.Add($"patch description collision for '{description}' between '{existing.PluginId}' and '{pluginId}'", LogLevel.Important);
                }

                handlers[description] = new Registration(pluginId, logger, output);
            }
        }

        public static void Unregister(string description, PluginLogger logger)
        {
            lock (sync)
            {
                if (handlers.TryGetValue(description, out Registration? existing) && ReferenceEquals(existing.Logger, logger))
                    handlers.Remove(description);
            }
        }

        private static void ensureInitialised()
        {
            lock (sync)
            {
                if (initialised)
                    return;

                HarmonyLogger.ChannelFilter |= HarmonyLogger.LogChannel.Error;
                HarmonyLogger.MessageReceived += onMessage;
                initialised = true;
            }
        }

        private static void onMessage(object? sender, HarmonyLogger.LogEventArgs e)
        {
            if (e.LogChannel != HarmonyLogger.LogChannel.Error)
                return;

            string message = e.Message;

            if (!message.StartsWith(error_prefix, StringComparison.Ordinal))
            {
                report(fallback_registration, message);
                return;
            }

            string rest = message.Substring(error_prefix.Length);
            int separator = rest.IndexOf(error_separator, StringComparison.Ordinal);

            if (separator < 0)
            {
                report(fallback_registration, message);
                return;
            }

            string description = rest.Substring(0, separator);
            string error = rest.Substring(separator + error_separator.Length);

            Registration? registration;

            lock (sync)
                handlers.TryGetValue(description, out registration);

            if (registration == null)
            {
                report(fallback_registration, message);
                return;
            }

            report(registration, $"Harmony patch '{description}' failed: {error}");
        }

        private static void report(Registration registration, string message)
        {
            long count = Interlocked.Increment(ref registration.Count);

            if (count != 1 && count % report_every != 0)
                return;

            string suffix = count == 1 ? string.Empty : $" (repeated {count} times)";
            registration.Logger.Error(message + suffix);
            registration.Output?.Log(OutputLevel.Error, registration.PluginId, message + suffix);
        }

        private sealed class Registration
        {
            public readonly string PluginId;
            public readonly PluginLogger Logger;
            public readonly OutputLog? Output;
            public long Count;

            public Registration(string pluginId, PluginLogger logger, OutputLog? output)
            {
                PluginId = pluginId;
                Logger = logger;
                Output = output;
            }
        }
    }
}
