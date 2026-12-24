// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Platform;
using osu.Game.API.Events;
using osu.Game.API.Scripting;
using osu.Game.API.Services;
using osu.Game.Events;

namespace osu.Game.API.Plugins
{
    /// <summary>
    /// Owns loaded plugin entries: creates their per-plugin context, drives their schedulers on the update
    /// thread and reports lifecycle changes. All mutation happens on the update thread.
    /// </summary>
    public class PluginHost
    {
        private readonly OsuEventBus events;
        private readonly Func<PluginManifest, ApiServices> servicesFactory;
        private readonly Func<PluginManifest, PluginLogger> loggerFactory;
        private readonly Func<PluginManifest, string?, PluginContext, PluginScriptHost?>? scriptFactory;
        private readonly Func<PluginManifest, Storage>? configStorageFactory;
        private readonly List<LoadedPlugin> loaded = new List<LoadedPlugin>();

        public event Action? LoadedPluginsChanged;

        public IReadOnlyList<LoadedPlugin> Loaded => loaded;

        /// <summary>Returns the loaded entry for <paramref name="id"/>, or <c>null</c> if it is not loaded.</summary>
        public LoadedPlugin? GetLoaded(string id) => findLoaded(id);

        public PluginHost(OsuEventBus events, Func<PluginManifest, ApiServices> servicesFactory,
                          Func<PluginManifest, PluginLogger>? loggerFactory = null,
                          Func<PluginManifest, string?, PluginContext, PluginScriptHost?>? scriptFactory = null,
                          Func<PluginManifest, Storage>? configStorageFactory = null)
        {
            this.events = events;
            this.servicesFactory = servicesFactory;
            this.loggerFactory = loggerFactory ?? (manifest => new PluginLogger(manifest.Id));
            this.scriptFactory = scriptFactory;
            this.configStorageFactory = configStorageFactory;
        }

        /// <summary>
        /// Loads a discovered plugin and returns its entry, or <c>null</c> if its context could not be created.
        /// If a plugin with the same id is already loaded, returns the existing entry.
        /// </summary>
        public LoadedPlugin? Load(PluginLoadResult result)
        {
            var manifest = result.Manifest;

            if (findLoaded(manifest.Id) is { } existing)
            {
                existing.Logger.Warn($"duplicate load ignored for '{manifest.Id}'");
                return existing;
            }

            PluginLogger logger = loggerFactory(manifest);

            ApiServices services;
            LoadedPlugin entry;

            try
            {
                services = servicesFactory(manifest);
                var context = new PluginContext(services, new PluginEventService(events, manifest, logger), new SchedulerService(), logger, manifest,
                    configStorageFactory?.Invoke(manifest));
                entry = new LoadedPlugin(result.CSharpPlugin, context, manifest);
            }
            catch (Exception e)
            {
                logger.Error($"failed to create plugin context: {e.Message}");
                return null;
            }

            loaded.Add(entry);

            try
            {
                events.Publish(new PluginLoadingEvent(manifest));

                if (result.CSharpPlugin == null)
                {
                    if (result.HasJavaScript)
                        logger.Info("javascript entry registered");

                    events.Publish(new PluginLoadedEvent(manifest));

                    entry.State = PluginState.Running;
                    services.Output.Log(OutputLevel.Info, entry.Name, "loaded");
                }
                else
                {
                    entry.Context.Mods.Scope.BeginRegistration();
                    try
                    {
                        result.CSharpPlugin.Load(entry.Context);
                    }
                    finally
                    {
                        entry.Context.Mods.Scope.EndRegistration();
                    }
                    applyHarmony(entry);
                    entry.Context.Mods.Scope.Publish();

                    events.Publish(new PluginLoadedEvent(manifest));

                    entry.State = PluginState.Running;
                    services.Output.Log(OutputLevel.Info, entry.Name, "loaded");
                }
            }
            catch (Exception e)
            {
                fail(entry, e);
            }

            if (entry.State == PluginState.Running)
                attachScripts(entry, result.JavaScriptEntryPoint);

            LoadedPluginsChanged?.Invoke();
            return entry;
        }

        /// <summary>
        /// Registers the built-in "system" plugin written into the scripting subsystem. No assembly is loaded;
        /// the entry only holds state and drives the scheduler. If the system plugin is already loaded,
        /// returns the existing entry.
        /// </summary>
        public LoadedPlugin LoadSystemPlugin(PluginManifest manifest)
        {
            if (findLoaded(manifest.Id) is { } existing)
            {
                existing.Logger.Warn($"duplicate load ignored for '{manifest.Id}'");
                return existing;
            }

            PluginLogger logger = loggerFactory(manifest);
            ApiServices services = servicesFactory(manifest);
            Storage? configStorage = configStorageFactory?.Invoke(manifest);
            var context = new PluginContext(services, new PluginEventService(events, manifest, logger), new SchedulerService(), logger, manifest, configStorage);
            var entry = new LoadedPlugin(null, context, manifest);

            if (configStorage != null)
            {
                try
                {
                    context.CreateConfig<SystemPluginSetting>();
                }
                catch (Exception e)
                {
                    logger.Error($"failed to create system plugin config: {e.Message}");
                }
            }

            events.Publish(new PluginLoadingEvent(manifest));

            loaded.Add(entry);

            events.Publish(new PluginLoadedEvent(manifest));

            entry.State = PluginState.Running;
            services.Output.Log(OutputLevel.Info, entry.Name, "loaded (system)");

            attachScripts(entry, null);

            LoadedPluginsChanged?.Invoke();
            return entry;
        }

        /// <summary>Unloads <paramref name="entry"/>, invoking its <see cref="PluginBase.Unload"/>.</summary>
        public void Unload(LoadedPlugin entry) => Unload(entry, null);

        internal void Unload(LoadedPlugin entry, Action? afterUnload)
        {
            if (!loaded.Contains(entry))
                return;

            entry.Context.Mods.Scope.Deactivate();
            entry.AfterUnload = afterUnload;
            entry.UnloadRequested = true;
            if (entry.Context.Mods.Scope.HasUsers)
            {
                if (entry.State != PluginState.Error)
                    entry.State = PluginState.Unloading;
                LoadedPluginsChanged?.Invoke();
                return;
            }

            completeUnload(entry);
        }

        private void completeUnload(LoadedPlugin entry)
        {
            loaded.Remove(entry);
            events.Publish(new PluginUnloadingEvent(entry.Manifest));
            releaseResources(entry);

            entry.State = PluginState.Stopped;
            events.Publish(new PluginUnloadedEvent(entry.Manifest));
            entry.Context.Services.Output.Log(OutputLevel.Info, entry.Name, "unloaded");
            LoadedPluginsChanged?.Invoke();
            entry.AfterUnload?.Invoke();
            entry.AfterUnload = null;
        }

        /// <summary>Unloads every loaded plugin, external plugins first and the built-in system plugin last.</summary>
        public void Shutdown()
        {
            LoadedPlugin[] snapshot = loaded.ToArray();

            for (int i = snapshot.Length - 1; i >= 0; i--)
            {
                snapshot[i].Context.Mods.Scope.Deactivate();
                snapshot[i].AfterUnload = null;
                completeUnload(snapshot[i]);
            }
        }

        public void UnloadAll() => Shutdown();

        /// <summary>Advances every running plugin's frame callbacks and timers. Called on the update thread.</summary>
        public void Tick(double currentTime)
        {
            foreach (LoadedPlugin entry in loaded.ToArray())
            {
                if (entry.Context.Mods.Scope.Failure is { } failure && entry.State != PluginState.Error)
                    fail(entry, failure);

                if (entry.UnloadRequested && !entry.Context.Mods.Scope.HasUsers)
                {
                    completeUnload(entry);
                    continue;
                }

                if (entry.State == PluginState.Error && !entry.Context.Mods.Scope.HasUsers)
                    releaseResources(entry);

                if (entry.State != PluginState.Running && entry.State != PluginState.Unloading)
                    continue;

                entry.Context.Scheduler.Tick(currentTime, e => fail(entry, e));

                if (entry.State != PluginState.Running && entry.State != PluginState.Unloading)
                    continue;

                entry.Scripts?.Tick(currentTime);
            }
        }

        /// <summary>Applies updated global scripting preferences to every loaded plugin.</summary>
        public void ApplyScriptingSettings(ScriptingSettings settings)
        {
            foreach (LoadedPlugin entry in loaded.ToArray())
            {
                if (entry.State == PluginState.Running)
                    entry.Scripts?.ApplySettings(settings);
            }
        }

        private void attachScripts(LoadedPlugin entry, string? jsEntryPoint)
        {
            if (scriptFactory == null)
                return;

            if (!entry.Context.Permissions.CanUseJs)
            {
                if (jsEntryPoint != null)
                    entry.Logger.Warn("javascript entry ignored: missing js permission");

                return;
            }

            try
            {
                PluginScriptHost? scripts = scriptFactory(entry.Manifest, jsEntryPoint, entry.Context);
                entry.Scripts = scripts;
                scripts?.Start();
            }
            catch (Exception e)
            {
                string message = $"failed to initialise plugin scripts: {e.Message}";
                entry.Logger.Error(message);
                entry.Context.Services.Output.Log(OutputLevel.Error, entry.Name, message);
                events.Publish(new PluginErrorEvent(entry.Manifest, message));
            }
        }

        private LoadedPlugin? findLoaded(string id)
        {
            foreach (LoadedPlugin entry in loaded)
            {
                if (string.Equals(entry.Manifest.Id, id, StringComparison.OrdinalIgnoreCase))
                    return entry;
            }

            return null;
        }

        private void applyHarmony(LoadedPlugin entry)
        {
            if (entry.Plugin == null)
                return;

            Type[] patches = entry.Plugin.GetHarmonyPatches()?.Where(type => type != null).ToArray() ?? Array.Empty<Type>();

            if (patches.Length == 0)
                return;

            var harmony = new PluginHarmony(entry.Manifest, entry.Logger, entry.Context.Services.Output, entry.Context.Permissions);
            entry.Harmony = harmony;
            harmony.Apply(patches);
        }

        private void fail(LoadedPlugin entry, Exception e)
        {
            if (entry.CleanupStarted || entry.State == PluginState.Error)
                return;

            bool wasRunning = entry.State == PluginState.Running || entry.State == PluginState.Unloading;
            entry.State = PluginState.Error;
            entry.Context.Mods.Scope.Deactivate(e);
            if (!entry.Context.Mods.Scope.HasUsers)
                releaseResources(entry);

            events.Publish(new PluginLoadFailedEvent(entry.Manifest, e.Message));
            entry.Logger.Error(e.Message);
            entry.Context.Services.Output.Log(OutputLevel.Error, entry.Name, e.Message);

            if (wasRunning)
                LoadedPluginsChanged?.Invoke();
        }

        private void releaseResources(LoadedPlugin entry)
        {
            if (entry.CleanupStarted)
                return;

            entry.CleanupStarted = true;

            tryRelease(entry.Context.Mods.Scope.Dispose, "mod registrations");

            // Remove patches before the plugin is torn down so game code cannot call into it while unloading.
            tryRelease(() => entry.Harmony?.Unapply(), "Harmony patches");
            tryRelease(() => entry.Context.Toolbar?.Dispose(), "toolbar widgets");
            tryRelease(() => entry.Scripts?.Shutdown(), "scripts");
            tryRelease(() => entry.Plugin?.Unload(), "plugin");
            tryRelease(entry.Context.Dispose, "plugin context");

            void tryRelease(Action release, string resource)
            {
                try
                {
                    release();
                }
                catch (Exception e)
                {
                    string message = $"failed to release {resource}: {e.Message}";
                    entry.Logger.Error(message);
                    entry.Context.Services.Output.Log(OutputLevel.Error, entry.Name, message);
                }
            }
        }
    }
}
