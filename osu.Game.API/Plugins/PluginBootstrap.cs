// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.API.BuiltInPlugins;
using osu.Game.API.Scripting;
using osu.Game.API.Services;
using osu.Game.Configuration;
using osu.Game.Graphics.Cursor;
using osu.Game.IO;
using osu.Game.Online.Server;
using osu.Game.Overlays;

namespace osu.Game.API.Plugins
{
    /// <summary>
    /// Composition root of the plugin subsystem. Constructed from <c>osu.Desktop/Program.cs</c> around
    /// <c>host.Run(game)</c>; once the game has loaded, resolves the game services, registers the built-in
    /// "system" plugin (which the scripting subsystem runs against), activates built-in plugins, and discovers plugins from
    /// <c>osu-oss/plugins</c> in the background for activation on the update thread.
    /// </summary>
    /// <remarks>
    /// Does not need to be constructed before <c>ScriptingBootstrap</c>; scripting consumers observe
    /// <see cref="SystemPluginLoaded"/> and <see cref="Initialised"/> and also check <see cref="IsInitialised"/>
    /// when attaching late.
    /// </remarks>
    public class PluginBootstrap : IPluginManager, IDisposable
    {
        private static readonly Logger logger = Logger.GetLogger("plugins");

        private readonly OsuGame game;
        private readonly GameHost host;
        private readonly bool discoverExternalPlugins;
        private readonly IReadOnlyList<PluginRegistration> builtInPlugins;

        private readonly ConcurrentQueue<PendingPluginLoad> pendingLoads = new ConcurrentQueue<PendingPluginLoad>();
        private readonly Dictionary<string, PluginRegistration> discoveredPlugins = new Dictionary<string, PluginRegistration>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> pendingLoadIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, PluginToggleResult> lastToggleResults = new Dictionary<string, PluginToggleResult>(StringComparer.OrdinalIgnoreCase);

        private InputManagerProvider? input;
        private Storage? storageRoot;
        private ScriptingSettings? scriptingSettings;
        private SpecialConfigManager? specialConfig;
        private PluginSettingsStore? pluginSettings;
        private PluginLoader? pluginLoader;
        private PluginToggleController? toggleController;
        private Bindable<bool>? scriptingEnabledBindable;
        private Bindable<bool>? allowClrAccessBindable;
        private CancellationTokenSource? loadCancellation;
        private volatile bool discoveryCompleted;
        private bool initialised;
        private bool disposed;
        private bool shutdown;
        private bool pluginsLoadedRaised;

        /// <summary>The plugin host, or <c>null</c> if initialisation failed.</summary>
        public PluginHost? Host { get; private set; }

        /// <summary>The resolved game services, or <c>null</c> if initialisation failed.</summary>
        public GameServices? Services { get; private set; }

        /// <summary>The built-in system plugin, or <c>null</c> if it could not be loaded.</summary>
        public LoadedPlugin? SystemPlugin { get; private set; }

        /// <summary>Whether the initialisation attempt has completed.</summary>
        public bool IsInitialised { get; private set; }

        /// <summary>
        /// Every discovered plugin, including disabled ones and the built-in system plugin.
        /// Must be read on the update thread.
        /// </summary>
        public IReadOnlyList<PluginInfo> Plugins
        {
            get
            {
                var result = new List<PluginInfo>(discoveredPlugins.Count + 1);

                if (SystemPlugin != null)
                    result.Add(createInfo(SystemPlugin.Manifest, PluginOrigin.BuiltIn));

                foreach (PluginRegistration registration in discoveredPlugins.Values)
                    result.Add(createInfo(registration.Manifest, registration.Origin));

                return result;
            }
        }

        /// <summary>Whether background discovery has finished and every discovered plugin has been activated.</summary>
        public bool IsDiscoveryComplete => pluginsLoadedRaised;

        internal bool IntegrityModeActive => game.IntegrityModeActive;

        internal IBindable<bool>? ScriptingEnabledBindable => scriptingEnabledBindable;

        internal bool IsScriptingEnabled => !game.IntegrityModeActive && scriptingEnabledBindable?.Value == true;

        /// <summary>Raised on the update thread immediately after the system plugin has been activated.</summary>
        public event Action<LoadedPlugin>? SystemPluginLoaded;

        /// <summary>Raised once after the initialisation attempt, regardless of success or failure.</summary>
        public event Action? Initialised;

        /// <summary>Raised once on the update thread when background discovery has finished and every discovered plugin has been activated.</summary>
        public event Action? PluginsLoaded;

        /// <summary>Raised on the update thread when the plugin list or a plugin's state changes.</summary>
        public event Action? PluginsChanged;

        public PluginBootstrap(OsuGame game, GameHost host)
            : this(game, host, true)
        {
        }

        public PluginBootstrap(OsuGame game, GameHost host, bool discoverExternalPlugins)
            : this(game, host, discoverExternalPlugins, BuiltInPluginRegistry.Create())
        {
        }

        internal PluginBootstrap(OsuGame game, GameHost host, bool discoverExternalPlugins, IReadOnlyList<PluginRegistration> builtInPlugins)
        {
            this.game = game;
            this.host = host;
            this.discoverExternalPlugins = discoverExternalPlugins;
            this.builtInPlugins = builtInPlugins;

            if (game.IsLoaded)
                initialise();
            else
                game.OnLoadComplete += _ => initialise();
        }

        private void initialise()
        {
            if (initialised || disposed || shutdown)
                return;

            initialised = true;

            if (game.IntegrityModeActive)
            {
                logger.Add("Plugin subsystem is disabled in Integrity Mode.");
                IsInitialised = true;
                Initialised?.Invoke();
                return;
            }

            try
            {
                Storage storage = game.Dependencies.Get<Storage>();
                storageRoot = storage;
                input = new InputManagerProvider();

                Services = new GameServices(
                    game, host, new OutputLog(),
                    storage,
                    SpecialStorage.GetScripts(storage),
                    game.Dependencies.Get<MusicController>(),
                    game.Dependencies.Get<OsuConfigManager>(),
                    game.Dependencies.Get<INotificationOverlay>(),
                    game.Dependencies.Get(typeof(IServerRegistry)) as IServerRegistry,
                    input,
                    game.Dependencies.Get<CursorTrailEffectRegistry>());

                specialConfig = game.Dependencies.Get<SpecialConfigManager>();
                scriptingSettings = new ScriptingSettings();

                scriptingEnabledBindable = specialConfig.GetBindable<bool>(SpecialConfigManager.ScriptingEnabledSetting);
                allowClrAccessBindable = specialConfig.GetBindable<bool>(SpecialConfigManager.AllowClrAccessSetting);

                scriptingSettings.Update(scriptingEnabledBindable.Value, allowClrAccessBindable.Value);

                scriptingEnabledBindable.BindValueChanged(_ => updateScriptingSettings());
                allowClrAccessBindable.BindValueChanged(_ => updateScriptingSettings());

                Host = new PluginHost(game.Events, Services.CreatePluginServices, Services.CreatePluginLogger, createScriptHost, Services.CreatePluginConfigStorage);

                Host.LoadedPluginsChanged += () => PluginsChanged?.Invoke();

                Storage pluginsStorage = SpecialStorage.GetPlugins(storage);
                pluginSettings = new PluginSettingsStore(pluginsStorage, Services.CreateLogFallback());
                pluginLoader = new PluginLoader(Services.Output, Services.CreatePluginLogger);
                toggleController = new PluginToggleController(Host, pluginSettings, requestRuntimeLoad);

                game.Add(new PluginRuntimeComponent(Host, input, activateNextPlugin));

                loadSystemPlugin(storage);
                loadBuiltInPlugins(storage);

                if (discoverExternalPlugins)
                    startDiscovery(pluginsStorage);
                else
                    discoveryCompleted = true;
            }
            catch (Exception e)
            {
                logger.Add($"failed to initialise plugins: {e.Message}", LogLevel.Error);
            }
            finally
            {
                IsInitialised = true;
                Initialised?.Invoke();
            }
        }

        private void updateScriptingSettings()
        {
            if (scriptingSettings == null || scriptingEnabledBindable == null || allowClrAccessBindable == null)
                return;

            scriptingSettings.Update(scriptingEnabledBindable.Value, allowClrAccessBindable.Value);
            Host?.ApplyScriptingSettings(scriptingSettings);
        }

        private PluginScriptHost? createScriptHost(PluginManifest manifest, string? jsEntryPoint, PluginContext context)
        {
            bool global = manifest.Id == PluginManifest.SYSTEM_ID;

            if (!global && string.IsNullOrEmpty(jsEntryPoint))
                return null;

            if (!context.Permissions.CanUseJs)
            {
                context.Logger.Warn("javascript entry ignored: missing js permission");
                return null;
            }

            if (storageRoot == null || scriptingSettings == null)
                return null;

            Storage storage = global ? SpecialStorage.GetScripts(storageRoot) : SpecialStorage.GetPluginScripts(storageRoot, manifest.Id);
            string? entryPoint = global ? null : Path.GetFileName(jsEntryPoint);

            return new PluginScriptHost(context, new ScriptStorage(storage), game.ScreenStack, global, entryPoint, scriptingSettings);
        }

        private void loadSystemPlugin(Storage storage)
        {
            if (Host == null)
                return;

            var manifest = new PluginManifest
            {
                Id = PluginManifest.SYSTEM_ID,
                Name = "System (Scripting)",
                Description = "Built-in plugin that hosts the JavaScript scripting runtime.",
                Version = PluginApi.VERSION,
                ApiVersion = PluginApi.VERSION,
                Permissions = new PluginManifest.PluginPermissions { Trusted = true },
                DirectoryPath = SpecialStorage.GetPluginRoot(storage, PluginManifest.SYSTEM_ID).GetFullPath(string.Empty),
            };

            LoadedPlugin entry;

            try
            {
                entry = Host.LoadSystemPlugin(manifest);
            }
            catch (Exception e)
            {
                logger.Add($"failed to load system plugin: {e.Message}", LogLevel.Error);
                return;
            }

            SystemPlugin = entry;
            SystemPluginLoaded?.Invoke(entry);
        }

        private void loadBuiltInPlugins(Storage storage)
        {
            foreach (PluginRegistration registration in builtInPlugins)
            {
                PluginManifest manifest = registration.Manifest;

                if (!manifest.TryValidate(out string? error))
                {
                    logger.Add($"invalid built-in plugin '{manifest.Id}': {error}", LogLevel.Error);
                    continue;
                }

                if (manifest.Id == PluginManifest.SYSTEM_ID || discoveredPlugins.ContainsKey(manifest.Id))
                {
                    logger.Add($"duplicate built-in plugin id '{manifest.Id}'", LogLevel.Error);
                    continue;
                }

                manifest.DirectoryPath = SpecialStorage.GetPluginRoot(storage, manifest.Id).GetFullPath(string.Empty);
                discoveredPlugins.Add(manifest.Id, registration);
            }

            foreach (PluginRegistration registration in discoveredPlugins.Values.ToArray())
                loadAtStartup(registration);
        }

        private void startDiscovery(Storage pluginsStorage)
        {
            GameServices services = Services!;
            PluginSettingsStore settings = pluginSettings!;
            PluginLoader loader = pluginLoader!;

            loadCancellation = new CancellationTokenSource();
            CancellationToken token = loadCancellation.Token;

            IReadOnlyList<PluginRegistration> registrations;

            try
            {
                registrations = new PluginRepository(pluginsStorage, services.CreateLogFallback()).EnumeratePlugins(discoveredPlugins.Keys).Select(loader.Register).ToArray();
            }
            catch (Exception e)
            {
                logger.Add($"failed to discover plugins: {e.Message}", LogLevel.Error);
                discoveryCompleted = true;
                return;
            }

            // Harmony plugins are loaded on the update thread before UI components start loading so their
            // patches apply to startup code and already-created drawables. Everything else stays backgrounded.
            foreach (PluginRegistration registration in registrations)
            {
                if (token.IsCancellationRequested)
                    break;

                if (registration.Manifest.Permissions.CanUseHarmony && hasCSharpEntryPoint(registration.Manifest))
                {
                    discoveredPlugins.Add(registration.Manifest.Id, registration);
                    loadAtStartup(registration);
                }
            }

            Task.Run(() =>
            {
                try
                {
                    foreach (PluginRegistration registration in registrations)
                    {
                        if (token.IsCancellationRequested)
                            break;

                        if (registration.Manifest.Permissions.CanUseHarmony && hasCSharpEntryPoint(registration.Manifest))
                            continue;

                        PluginLoadResult? result = settings.IsEnabled(registration.Manifest)
                            ? prepare(registration)
                            : null;

                        if (!token.IsCancellationRequested)
                            pendingLoads.Enqueue(new PendingPluginLoad(registration, result));
                    }
                }
                catch (Exception e)
                {
                    logger.Add($"failed to discover plugins: {e.Message}", LogLevel.Error);
                }
                finally
                {
                    if (!token.IsCancellationRequested)
                        discoveryCompleted = true;
                }
            }, token);
        }

        private void loadAtStartup(PluginRegistration registration)
        {
            if (pluginSettings?.IsEnabled(registration.Manifest) != true)
                return;

            try
            {
                PluginLoadResult? result = prepare(registration);

                if (result != null && !shutdown && !disposed)
                    Host?.Load(result);
            }
            catch (Exception e)
            {
                logger.Add($"failed to load plugin '{registration.Manifest.Id}': {e.Message}", LogLevel.Error);
            }
        }

        private PluginLoadResult? prepare(PluginRegistration registration)
        {
            try
            {
                return registration.CreateLoadResult();
            }
            catch (Exception e)
            {
                Services?.CreatePluginLogger(registration.Manifest).Error($"failed to prepare plugin: {e.Message}");
                return null;
            }
        }

        private static bool hasCSharpEntryPoint(PluginManifest manifest)
            => !string.IsNullOrEmpty(manifest.CSharpEntryPoint)
               || File.Exists(Path.Combine(manifest.DirectoryPath, "bin", $"{manifest.Id}.dll"));

        private void activateNextPlugin()
        {
            if (shutdown || disposed)
                return;

            bool processedPending = false;
            bool wasDiscoveryComplete = pluginsLoadedRaised;

            if (pendingLoads.TryDequeue(out PendingPluginLoad? pending))
            {
                processedPending = true;

                string id = pending.Registration.Manifest.Id;
                discoveredPlugins[id] = pending.Registration;
                pendingLoadIds.Remove(id);

                if (lastToggleResults.TryGetValue(id, out PluginToggleResult lastResult) && lastResult == PluginToggleResult.Pending)
                    lastToggleResults.Remove(id);

                if (pending.LoadResult != null && pluginSettings?.IsEnabled(pending.Registration.Manifest) == true)
                    Host?.Load(pending.LoadResult);
            }

            if (discoveryCompleted && pendingLoads.IsEmpty && !pluginsLoadedRaised)
            {
                pluginsLoadedRaised = true;
                PluginsChanged?.Invoke();
                PluginsLoaded?.Invoke();
            }
            else if (processedPending && wasDiscoveryComplete)
                PluginsChanged?.Invoke();
        }

        private void requestRuntimeLoad(PluginManifest manifest)
        {
            if (shutdown || disposed || !discoveredPlugins.TryGetValue(manifest.Id, out PluginRegistration? registration))
                return;

            if (!pendingLoadIds.Add(manifest.Id))
                return;

            if (registration.Origin == PluginOrigin.BuiltIn)
            {
                pendingLoads.Enqueue(new PendingPluginLoad(registration, prepare(registration)));
                return;
            }

            Task.Run(() =>
            {
                PluginLoadResult? result = prepare(registration);

                if (!shutdown && !disposed)
                    pendingLoads.Enqueue(new PendingPluginLoad(registration, result));
            });
        }

        /// <summary>Returns whether <paramref name="id"/> is enabled. Unknown plugins return <c>false</c>.</summary>
        public bool IsEnabled(string id)
        {
            if (SystemPlugin != null && string.Equals(id, SystemPlugin.Manifest.Id, StringComparison.OrdinalIgnoreCase))
                return true;

            return discoveredPlugins.TryGetValue(id, out PluginRegistration? registration) && pluginSettings?.IsEnabled(registration.Manifest) == true;
        }

        /// <summary>
        /// Saves a new enabled state for <paramref name="id"/> and applies it if the plugin supports
        /// doing so at runtime. Must be called on the update thread.
        /// </summary>
        public PluginToggleResult SetEnabled(string id, bool enabled)
        {
            if (shutdown || disposed || toggleController == null || pluginSettings == null || !discoveredPlugins.TryGetValue(id, out PluginRegistration? registration))
                return PluginToggleResult.NotFound;

            PluginManifest manifest = registration.Manifest;

            // Re-enabling an already-enabled plugin that failed to load retries the load instead of
            // reporting that no change was requested.
            if (enabled && pluginSettings.IsEnabled(manifest))
            {
                if (createInfo(manifest, registration.Origin).Status != PluginRuntimeStatus.Error)
                    return PluginToggleResult.AlreadyInState;

                if (!manifest.CanLoadAtRuntime)
                    return PluginToggleResult.RestartRequired;

                lastToggleResults.Remove(id);
                if (Host?.GetLoaded(id) is { } failed)
                    Host.Unload(failed, () =>
                    {
                        if (pluginSettings.IsEnabled(manifest))
                            requestRuntimeLoad(manifest);
                    });
                else
                    requestRuntimeLoad(manifest);
                lastToggleResults[id] = PluginToggleResult.Pending;
                PluginsChanged?.Invoke();

                return PluginToggleResult.Pending;
            }

            PluginToggleResult result = toggleController.SetEnabled(manifest, enabled);

            if (result != PluginToggleResult.AlreadyInState)
            {
                lastToggleResults[id] = result;
                PluginsChanged?.Invoke();
            }

            return result;
        }

        /// <summary>
        /// Reloads <paramref name="id"/> at runtime if the plugin supports both unloading and loading.
        /// Must be called on the update thread.
        /// </summary>
        public PluginToggleResult Reload(string id)
        {
            if (shutdown || disposed || toggleController == null || !discoveredPlugins.TryGetValue(id, out PluginRegistration? registration))
                return PluginToggleResult.NotFound;

            PluginManifest manifest = registration.Manifest;

            PluginToggleResult result = toggleController.Reload(manifest);

            if (result != PluginToggleResult.AlreadyInState)
            {
                lastToggleResults[id] = result;
                PluginsChanged?.Invoke();
            }

            return result;
        }

        public Drawable? CreateSettings(string id)
        {
            LoadedPlugin? entry = Host?.GetLoaded(id);
            if (entry?.State != PluginState.Running)
                return null;

            try
            {
                return entry.Context.Settings.CreateView();
            }
            catch (Exception e)
            {
                entry.Logger.Error($"failed to create settings: {e.Message}");
                return null;
            }
        }

        private PluginInfo createInfo(PluginManifest manifest, PluginOrigin origin)
        {
            bool isSystem = origin == PluginOrigin.BuiltIn && manifest.Id == PluginManifest.SYSTEM_ID;
            bool enabled = isSystem || (pluginSettings?.IsEnabled(manifest) ?? false);
            LoadedPlugin? loaded = Host?.GetLoaded(manifest.Id);
            bool isLoaded = loaded != null;
            bool pending = pendingLoadIds.Contains(manifest.Id);
            PluginToggleResult? lastResult = lastToggleResults.TryGetValue(manifest.Id, out PluginToggleResult stored) ? stored : null;

            PluginRuntimeStatus status;

            if (isSystem)
                status = loaded?.State == PluginState.Error ? PluginRuntimeStatus.Error : PluginRuntimeStatus.Loaded;
            else if (loaded?.State == PluginState.Unloading || loaded?.UnloadRequested == true)
                status = PluginRuntimeStatus.Unloading;
            else if (!enabled)
                status = isLoaded ? PluginRuntimeStatus.RestartRequired : PluginRuntimeStatus.Disabled;
            else if (pending)
                status = PluginRuntimeStatus.Pending;
            else if (lastResult == PluginToggleResult.RestartRequired)
                status = PluginRuntimeStatus.RestartRequired;
            else if (loaded?.State == PluginState.Error)
                status = PluginRuntimeStatus.Error;
            else if (isLoaded)
                status = PluginRuntimeStatus.Loaded;
            else if (!discoveryCompleted)
                status = PluginRuntimeStatus.Pending;
            else
                status = PluginRuntimeStatus.Error;

            return new PluginInfo(manifest, enabled, isLoaded, origin, status, lastResult);
        }

        /// <summary>
        /// Stops discovery and unloads all plugins. Must be called on the update thread; subsequent
        /// calls are no-ops.
        /// </summary>
        public void Shutdown()
        {
            if (shutdown)
                return;

            shutdown = true;

            try
            {
                loadCancellation?.Cancel();
                loadCancellation?.Dispose();
            }
            catch (Exception e)
            {
                logger.Add($"failed to cancel plugin discovery: {e.Message}", LogLevel.Error);
            }
            finally
            {
                loadCancellation = null;
            }

            while (pendingLoads.TryDequeue(out _))
            {
            }

            pendingLoadIds.Clear();
            lastToggleResults.Clear();

            Host?.Shutdown();
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            if (!shutdown)
            {
                logger.Add("shutdown hook did not run; unloading plugins from Dispose (best effort)", LogLevel.Important);
                Shutdown();
            }
        }

        private sealed record PendingPluginLoad(PluginRegistration Registration, PluginLoadResult? LoadResult);
    }
}
