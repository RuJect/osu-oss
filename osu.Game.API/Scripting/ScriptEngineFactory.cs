// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using Jint;
using Jint.Native;
using Jint.Runtime.Modules;
using osu.Game.API.Plugins;
using osu.Game.API.Scripting.Api;

namespace osu.Game.API.Scripting
{
    /// <summary>
    /// Creates Jint <see cref="Engine"/>s for script instances, wiring up the CLR access policy and the
    /// global API objects (<c>osu</c>, <c>console</c>, <c>internal</c>).
    /// </summary>
    public class ScriptEngineFactory
    {
        internal static readonly TimeSpan DefaultExecutionTimeout = TimeSpan.FromMilliseconds(100);
        internal const int DefaultMaxStatements = 1_000_000;

        private readonly PluginContext plugin;
        private readonly ScriptManager manager;
        private readonly Func<IReadOnlyList<IScriptApiProvider>> providerFactory;

        /// <summary>
        /// Whether created engines may access arbitrary .NET types via the CLR bridge. Disabled by default;
        /// <see cref="PluginScriptHost"/> applies the explicit scripting preference to each host.
        /// </summary>
        public bool AllowClr { get; set; }

        /// <summary>
        /// Wall-clock budget for each entry into the script engine (module evaluation, task processing,
        /// timer/event/button callbacks). Configurable for tests; production uses
        /// <see cref="DefaultExecutionTimeout"/>.
        /// </summary>
        internal TimeSpan ExecutionTimeout { get; set; } = DefaultExecutionTimeout;

        /// <summary>
        /// Maximum number of statements executed in a single engine entry. Configurable for tests;
        /// production uses <see cref="DefaultMaxStatements"/>.
        /// </summary>
        internal int MaxStatements { get; set; } = DefaultMaxStatements;

        public ScriptEngineFactory(PluginContext plugin, ScriptManager manager,
                                   Func<IReadOnlyList<IScriptApiProvider>> providerFactory)
        {
            this.plugin = plugin;
            this.manager = manager;
            this.providerFactory = providerFactory;
        }

        public Engine Create(ScriptInstance instance, ScriptRunner runner)
        {
            bool allowClr = AllowClr && plugin.Permissions.CanUseJs;
            instance.AllowClrAccess = allowClr;

            Options options = new Options()
                              .CatchClrExceptions(exception => !ScriptErrorFormatter.IsControlException(exception))
                              .EnableModules(new InlineModuleLoader())
                              .CancellationToken(instance.StopToken)
                              .TimeoutInterval(ExecutionTimeout)
                              .MaxStatements(MaxStatements);

            if (allowClr)
            {
                options.AllowClr(AppDomain.CurrentDomain.GetAssemblies());
                options.AllowClrWrite();
            }

            // Enable Task -> Promise interop so provider methods can return awaitable Tasks (e.g. osu.sleep).
            options.ExperimentalFeatures = ExperimentalFeature.TaskInterop;

            var engine = new Engine(options);
            instance.Engine = engine;

            JsObject api = new ScriptApiBuilder(engine, plugin, manager, runner, instance, providerFactory()).Build();

            engine.SetValue("osu", api);

            return engine;
        }

        // Scripts run as modules so they can use top-level await. Imports are not supported; only the
        // inline module registered for the script can be loaded.
        private sealed class InlineModuleLoader : IModuleLoader
        {
            public ResolvedSpecifier Resolve(string? referencingModuleLocation, ModuleRequest moduleRequest)
                => new ResolvedSpecifier(moduleRequest, moduleRequest.Specifier, Uri: null, SpecifierType.Bare);

            public Module LoadModule(Engine engine, ResolvedSpecifier resolved)
                => throw new InvalidOperationException($"Module '{resolved.Key}' is not registered.");
        }
    }
}
