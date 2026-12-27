// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Game.API.Events;
using osu.Game.API.Plugins;
using osu.Game.API.Scripting;
using osu.Game.API.Services;
using osu.Game.Events;
using osu.Game.Graphics.Cursor;
using osu.Game.Overlays.Toolbar;
using osu.Game.Screens.Ranking;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Online.API;
using osu.Framework.Localisation;
using osu.Game.Scoring;
using osu.Game.Utils;
using osu.Game.Testing;

#pragma warning disable IDE1006 // Harmony patch methods must be named Prefix/Postfix/Transpiler/Finalizer.

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    [NonParallelizable]
    public class PluginHostTest
    {
        private OutputLog output = null!;
        private OsuEventBus bus = null!;
        private PluginHost host = null!;
        private PluginTestFixture fixture = null!;
        private string logsRoot = null!;
        private CursorTrailEffectRegistry cursorTrails = null!;
        private ResultsActionRegistry resultsActions = null!;

        [SetUp]
        public void SetUp()
        {
            output = new OutputLog();
            bus = new OsuEventBus();
            fixture = new PluginTestFixture();
            logsRoot = fixture.LogsStorage.GetFullPath(string.Empty);

            var game = new OsuGame();
            resultsActions = game.ResultsActions;
            cursorTrails = new CursorTrailEffectRegistry();
            host = new PluginHost(bus, manifest => new ApiServices(manifest.Permissions, game, null!, output, cursorTrails: new CursorTrailService(cursorTrails)),
                manifest => fixture.CreateLogger(manifest.Id));
        }

        [TearDown]
        public void TearDown()
        {
            host.Shutdown();
            fixture.Dispose();
        }

        [Test]
        public void TestExistingPluginApiBinaryValues()
        {
            Assert.Multiple(() =>
            {
                Assert.That((int)PluginState.Error, Is.EqualTo(2));
                Assert.That((int)PluginRuntimeStatus.RestartRequired, Is.EqualTo(3));
                Assert.That((int)PluginRuntimeStatus.Error, Is.EqualTo(4));
                Assert.That(typeof(UnknownMod).GetConstructor(new[] { typeof(string) }), Is.Not.Null);
            });
        }

        [Test]
        public void TestModRegistrationIsPublishedAfterLoadAndRemovedOnUnload()
        {
            var ruleset = new OsuRuleset();
            const string id = "plugin:test:example:1";
            var entry = load(new RecordingPlugin
            {
                OnLoad = context =>
                {
                    context.Mods.Register<ExampleMod>("example", "osu", 1);
                    Assert.That(ruleset.CreateModFromAcronym(id), Is.Null);
                },
            });

            var mod = ruleset.CreateModFromAcronym(id);
            Assert.That(mod, Is.TypeOf<ExampleMod>());
            Assert.That(new APIMod(mod!).Acronym, Is.EqualTo(id));
            Assert.That(mod!.DeepClone().SerializationAcronym, Is.EqualTo(id));
            Assert.That(ruleset.CreateModFromAcronym("HD"), Is.Not.TypeOf<ExampleMod>());
            host.Unload(entry);
            Assert.That(ruleset.CreateModFromAcronym(id), Is.Null);
        }

        [Test]
        public void TestFailedLoadDoesNotPublishMods()
        {
            load(new RecordingPlugin
            {
                OnLoad = context =>
                {
                    context.Mods.Register<ExampleMod>("example", "osu", 1);
                    throw new InvalidOperationException();
                },
            });
            Assert.That(new OsuRuleset().CreateModFromAcronym("plugin:test:example:1"), Is.Null);
        }

        [Test]
        public void TestUnloadWaitsForModUseButRejectsNewSessions()
        {
            var plugin = new RecordingPlugin { OnLoad = context => context.Mods.Register<ExampleMod>("example", "osu", 1) };
            var entry = load(plugin);
            var mod = new OsuRuleset().CreateModFromAcronym("plugin:test:example:1")!;
            using (PluginModRegistry.AcquireUsage(new[] { mod }, "osu"))
            {
                host.Unload(entry);
                Assert.That(plugin.Unloaded, Is.False);
                Assert.That(entry.State, Is.EqualTo(PluginState.Unloading));
                Assert.That(new OsuRuleset().CreateModFromAcronym(mod.SerializationAcronym), Is.Null);
                Assert.Throws<InvalidOperationException>(() => PluginModRegistry.AcquireUsage(new[] { mod }, "osu"));
            }

            host.Tick(0);
            Assert.That(plugin.Unloaded, Is.True);
        }

        [Test]
        public void TestMissingPluginModRetainsConfiguration()
        {
            var configured = new APIMod { Acronym = "plugin:test:example:1", Settings = { ["value"] = 42 } };
            var missing = configured.ToMod(new OsuRuleset());
            Assert.That(missing, Is.TypeOf<UnknownMod>());
            Assert.That(new APIMod(missing), Is.EqualTo(configured));
            Assert.That(new APIMod(missing.DeepClone()), Is.EqualTo(configured));
        }

        [Test]
        public void TestPluginModCannotBeUsedInPlaylist()
        {
            load(new RecordingPlugin { OnLoad = context => context.Mods.Register<ExampleMod>("example", "osu", 1) });
            var mod = new OsuRuleset().CreateModFromAcronym("plugin:test:example:1")!;
            Assert.That(ModUtils.IsValidModForMatch(mod, true, osu.Game.Online.Rooms.MatchType.Playlists, false), Is.False);
        }

        [Test]
        public void TestPluginModAcronymCollisionBetweenPlugins()
        {
            load(new RecordingPlugin { OnLoad = context => context.Mods.Register<ExampleMod>("example", "osu", 1) });
            load(new RecordingPlugin { OnLoad = context => context.Mods.Register<ExampleMod>("example", "osu", 1) }, id: "other");
            var ruleset = new OsuRuleset();
            var first = ruleset.CreateModFromAcronym("plugin:test:example:1")!;
            var second = ruleset.CreateModFromAcronym("plugin:other:example:1")!;
            Assert.That(first.Acronym, Is.EqualTo(second.Acronym));
            Assert.That(first, Is.Not.EqualTo(second));
            Assert.That(new APIMod { Acronym = "plugin:test:example:2" }.ToMod(ruleset), Is.TypeOf<UnknownMod>());
        }

        [Test]
        public void TestPluginFailureInvalidatesActiveModUsage()
        {
            var plugin = new RecordingPlugin
            {
                OnLoad = context =>
                {
                    context.Mods.Register<ExampleMod>("example", "osu", 1);
                    context.Scheduler.AddUpdateHandler(() => throw new InvalidOperationException("failed"));
                },
            };
            var entry = load(plugin);
            var mod = new OsuRuleset().CreateModFromAcronym("plugin:test:example:1")!;
            using (var usage = PluginModRegistry.AcquireUsage(new[] { mod }, "osu"))
            {
                host.Tick(1);
                Assert.That(entry.State, Is.EqualTo(PluginState.Error));
                Assert.That(usage.IsFaulted, Is.True);
                Assert.That(plugin.Unloaded, Is.False);
                Assert.That(new OsuRuleset().CreateModFromAcronym(mod.SerializationAcronym), Is.Null);
            }
            host.Tick(2);
            Assert.That(plugin.Unloaded, Is.True);
        }

        private class ExampleMod : PluginMod, IApplicableAfterBeatmapConversion
        {
            public override string Name => "Example";
            public override string Acronym => "HD";
            public override LocalisableString Description => "Example mod";
            public void ApplyToBeatmap(osu.Game.Beatmaps.IBeatmap beatmap) { }
        }

        [Test]
        public void TestLoadInvokesPluginWithContext()
        {
            var plugin = new RecordingPlugin();

            LoadedPlugin entry = load(plugin);

            ClassicAssert.AreSame(plugin, entry.Plugin);
            ClassicAssert.IsNotNull(plugin.Context);
            ClassicAssert.AreEqual(PluginState.Running, entry.State);
            ClassicAssert.IsTrue(host.Loaded.Contains(entry));
            ClassicAssert.AreEqual("test", entry.Name);
        }

        [Test]
        public void TestDuplicateLoadReturnsExistingEntry()
        {
            var first = new RecordingPlugin();
            var second = new RecordingPlugin();
            var received = new System.Collections.Generic.List<OsuApiEvent>();

            LoadedPlugin entry;
            LoadedPlugin duplicate;

            using (bus.SubscribeAll(received.Add))
            {
                entry = load(first);
                duplicate = load(second);
            }

            ClassicAssert.AreSame(entry, duplicate);
            ClassicAssert.AreEqual(1, host.Loaded.Count);
            ClassicAssert.AreEqual(1, first.LoadCount);
            ClassicAssert.AreEqual(0, second.LoadCount);
            ClassicAssert.AreEqual(2, received.Count);
        }

        [Test]
        public void TestDuplicateLoadIsCaseInsensitive()
        {
            var first = new RecordingPlugin();
            var second = new RecordingPlugin();

            LoadedPlugin entry = load(first);
            LoadedPlugin duplicate = load(second, id: "TEST");

            ClassicAssert.AreSame(entry, duplicate);
            ClassicAssert.AreEqual(1, host.Loaded.Count);
            ClassicAssert.AreEqual(0, second.LoadCount);
        }

        [Test]
        public void TestDuplicateSystemLoadReturnsExistingEntry()
        {
            var manifest = new PluginManifest
            {
                Id = PluginManifest.SYSTEM_ID,
                Version = PluginApi.VERSION,
                ApiVersion = PluginApi.VERSION,
                Permissions = new PluginManifest.PluginPermissions { Trusted = true },
            };

            LoadedPlugin first = host.LoadSystemPlugin(manifest);
            LoadedPlugin duplicate = host.LoadSystemPlugin(manifest);

            ClassicAssert.AreSame(first, duplicate);
            ClassicAssert.AreEqual(1, host.Loaded.Count);
        }

        [Test]
        public void TestLoadAfterUnloadCreatesNewEntry()
        {
            var first = new RecordingPlugin();
            var second = new RecordingPlugin();

            LoadedPlugin entry = load(first);
            host.Unload(entry);

            LoadedPlugin reloaded = load(second);

            ClassicAssert.AreNotSame(entry, reloaded);
            ClassicAssert.AreEqual(1, host.Loaded.Count);
            ClassicAssert.AreEqual(1, second.LoadCount);
        }

        [Test]
        public void TestContextExposesServicesAndVersion()
        {
            var plugin = new RecordingPlugin();
            load(plugin);

            ClassicAssert.IsNotNull(plugin.Context);
            ClassicAssert.IsNotNull(plugin.Context!.Services.Output);
            ClassicAssert.IsNotNull(plugin.Context.Events);
            ClassicAssert.IsNotNull(plugin.Context.Scheduler);
            ClassicAssert.IsNotNull(plugin.Context.Logger);
            ClassicAssert.IsNotNull(plugin.Context.Manifest);
        }

        [Test]
        public void TestLoadPublishesLifecycleEvents()
        {
            var received = new System.Collections.Generic.List<OsuApiEvent>();
            using (bus.SubscribeAll(received.Add))
                load(new RecordingPlugin());

            ClassicAssert.AreEqual(2, received.Count);
            ClassicAssert.IsInstanceOf<PluginLoadingEvent>(received[0]);
            ClassicAssert.IsInstanceOf<PluginLoadedEvent>(received[1]);
        }

        [Test]
        public void TestUnloadPublishesLifecycleEvents()
        {
            LoadedPlugin entry = load(new RecordingPlugin());

            var received = new System.Collections.Generic.List<OsuApiEvent>();
            using (bus.SubscribeAll(received.Add))
                host.Unload(entry);

            ClassicAssert.AreEqual(2, received.Count);
            ClassicAssert.IsInstanceOf<PluginUnloadingEvent>(received[0]);
            ClassicAssert.IsInstanceOf<PluginUnloadedEvent>(received[1]);
        }

        [Test]
        public void TestTickAdvancesPluginScheduler()
        {
            var plugin = new RecordingPlugin();
            plugin.OnLoad = context => context.Scheduler.AddUpdateHandler(() => plugin.Ticks++);
            load(plugin);

            host.Tick(0);
            host.Tick(16);

            ClassicAssert.AreEqual(2, plugin.Ticks);
        }

        [Test]
        public void TestSchedulerIsPerPlugin()
        {
            var first = new RecordingPlugin();
            var second = new RecordingPlugin();
            first.OnLoad = c => c.Scheduler.AddUpdateHandler(() => first.Ticks++);
            second.OnLoad = c => c.Scheduler.AddUpdateHandler(() => second.Ticks++);

            load(first, id: "first");
            load(second, id: "second");

            host.Tick(0);

            ClassicAssert.AreEqual(1, first.Ticks);
            ClassicAssert.AreEqual(1, second.Ticks);
        }

        [Test]
        public void TestUnloadInvokesUnloadAndRemoves()
        {
            var plugin = new RecordingPlugin();
            LoadedPlugin entry = load(plugin);

            host.Unload(entry);

            ClassicAssert.IsTrue(plugin.Unloaded);
            ClassicAssert.AreEqual(PluginState.Stopped, entry.State);
            ClassicAssert.IsFalse(host.Loaded.Contains(entry));
        }

        [Test]
        public void TestLoadFailureIsRecordedAndLogged()
        {
            var plugin = new RecordingPlugin { OnLoad = _ => throw new InvalidOperationException("boom") };

            LoadedPlugin entry = load(plugin);

            ClassicAssert.AreEqual(PluginState.Error, entry.State);
            ClassicAssert.IsTrue(output.History.Any(o => o.Text.Contains("boom")));
        }

        [Test]
        public void TestTickFailureStopsSchedulingFurtherTicks()
        {
            var plugin = new RecordingPlugin();
            plugin.OnLoad = c => c.Scheduler.AddUpdateHandler(() => throw new InvalidOperationException("boom"));
            LoadedPlugin entry = load(plugin);

            host.Tick(0);

            ClassicAssert.AreEqual(PluginState.Error, entry.State);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestFailureReleasesResourcesAndUnloadsOnce(bool failDuringTick)
        {
            int received = 0;
            int callbacks = 0;
            var plugin = new RecordingPlugin
            {
                OnLoad = context =>
                {
                    context.Events.Subscribe<TestEvent>(_ => received++);
                    context.CursorTrails!.Register("test_trail", "Test trail", () => new DefaultCursorTrail());
                    context.ResultsActions.Register(new ResultsActionDefinition("test_action", "Test action", FontAwesome.Solid.Play, _ => true, _ => { }));
                    context.Scheduler.AddUpdateHandler(() => throw new InvalidOperationException("tick boom"));
                    context.Scheduler.AddUpdateHandler(() => callbacks++);

                    if (!failDuringTick)
                        throw new InvalidOperationException("load boom");
                },
                OnUnload = () => throw new InvalidOperationException("unload boom"),
            };

            var failures = new List<PluginLoadFailedEvent>();
            using var subscription = bus.Subscribe<PluginLoadFailedEvent>(failures.Add);

            LoadedPlugin entry = load(plugin, new PluginManifest.PluginPermissions { Bus = true, CursorTrails = true, ResultsActions = true });

            if (failDuringTick)
                host.Tick(0);

            ClassicAssert.AreEqual(PluginState.Error, entry.State);
            ClassicAssert.AreEqual(1, plugin.UnloadCount);
            ClassicAssert.IsNull(cursorTrails.Get("test_trail"));
            Assert.That(resultsActions.Actions, Is.Empty);
            ClassicAssert.IsFalse(entry.Context.Scheduler.HasPendingCallbacks);
            bus.Publish(new TestEvent());
            ClassicAssert.AreEqual(0, received);
            ClassicAssert.AreEqual(0, callbacks);
            ClassicAssert.AreEqual(1, failures.Count);
            ClassicAssert.AreSame(entry, host.GetLoaded(entry.Name));
            ClassicAssert.IsTrue(output.History.Any(o => o.Text.Contains("unload boom")));
            Assert.Throws<ObjectDisposedException>(() => entry.Context.Events.Subscribe<TestEvent>(_ => { }));
            Assert.Throws<ObjectDisposedException>(() => entry.Context.CursorTrails!.Register("test_trail", "Test trail", () => new DefaultCursorTrail()));
            Assert.Throws<ObjectDisposedException>(() => entry.Context.CreateConfig<SystemPluginSetting>());

            host.Unload(entry);

            ClassicAssert.AreEqual(1, plugin.UnloadCount);
            ClassicAssert.IsNull(host.GetLoaded(entry.Name));
        }

        [Test]
        public void TestFailureContinuesCleanupWhenResourceAndOutputCallbacksThrow()
        {
            var plugin = new RecordingPlugin
            {
                OnLoad = context =>
                {
                    context.CursorTrails!.Register("first_trail", "First trail", () => new DefaultCursorTrail());
                    context.CursorTrails.Register("second_trail", "Second trail", () => new DefaultCursorTrail());
                    context.Scheduler.AddUpdateHandler(() => throw new InvalidOperationException("tick boom"));
                },
                OnUnload = () => throw new InvalidOperationException("unload boom"),
            };
            LoadedPlugin entry = load(plugin);

            cursorTrails.EffectsChanged += () => throw new InvalidOperationException("registry listener boom");
            output.OutputAppended += _ => throw new InvalidOperationException("output listener boom");

            host.Tick(0);

            ClassicAssert.AreEqual(PluginState.Error, entry.State);
            ClassicAssert.IsNull(cursorTrails.Get("first_trail"));
            ClassicAssert.IsNull(cursorTrails.Get("second_trail"));
            ClassicAssert.IsFalse(entry.Context.Scheduler.HasPendingCallbacks);
        }

        [Test]
        public void TestFailedRegistrationRollsBackCursorTrail()
        {
            cursorTrails.EffectsChanged += () => throw new InvalidOperationException("registry listener boom");
            var plugin = new RecordingPlugin
            {
                OnLoad = context => context.CursorTrails!.Register("test_trail", "Test trail", () => new DefaultCursorTrail()),
            };

            LoadedPlugin entry = load(plugin);

            ClassicAssert.AreEqual(PluginState.Error, entry.State);
            ClassicAssert.IsNull(cursorTrails.Get("test_trail"));
        }

        [Test]
        public void TestToolbarDisposalRemovesAllWidgetsWhenLayoutCallbackThrows()
        {
            using var toolbar = new Toolbar();
            using var widgets = new ToolbarWidgetService(toolbar, "test", new PluginManifest.PluginPermissions { Toolbar = true });
            widgets.RegisterWidget(new ToolbarWidgetDefinition("first", "First", ToolbarGroup.Start, _ => new Box()));
            widgets.RegisterWidget(new ToolbarWidgetDefinition("second", "Second", ToolbarGroup.Start, _ => new Box()));

            toolbar.WidgetLayout.Changed += () => throw new InvalidOperationException("layout listener boom");

            Assert.Throws<AggregateException>(widgets.Dispose);
            ClassicAssert.IsFalse(toolbar.WidgetLayout.Definitions.Any(d => d.Id.StartsWith("plugin:test:", StringComparison.Ordinal)));
        }

        [Test]
        public void TestTimerFailureStopsRemainingCallbacks()
        {
            int ticks = 0;
            var plugin = new RecordingPlugin
            {
                OnLoad = context =>
                {
                    context.Scheduler.AddTimer(() => ticks++, 0, true);
                    context.Scheduler.AddTimer(() => throw new InvalidOperationException("timer boom"), 0, true);
                },
            };
            LoadedPlugin entry = load(plugin);

            host.Tick(0);

            ClassicAssert.AreEqual(PluginState.Error, entry.State);
            ClassicAssert.AreEqual(0, ticks);
            ClassicAssert.IsFalse(entry.Context.Scheduler.HasPendingCallbacks);
            ClassicAssert.AreEqual(1, plugin.UnloadCount);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestTickFailureStopsScriptsAndPreventsRestart(bool scriptingEnabled)
        {
            var storage = new ScriptStorage(fixture.LogsStorage);
            storage.Write("test.js", "osu.every(100, () => osu.log('tick'));");
            var settings = new ScriptingSettings();
            settings.Update(scriptingEnabled, false);
            var game = new OsuGame();
            host = new PluginHost(bus, manifest => new ApiServices(manifest.Permissions, game, null!, output),
                manifest => fixture.CreateLogger(manifest.Id),
                (_, _, context) => new PluginScriptHost(context, storage, null, false, "test.js", settings));
            var plugin = new RecordingPlugin
            {
                OnLoad = context => context.Scheduler.AddUpdateHandler(() => throw new InvalidOperationException("tick boom")),
            };

            LoadedPlugin entry = load(plugin, new PluginManifest.PluginPermissions { Js = true });
            PluginScriptHost scripts = entry.Scripts!;

            if (scriptingEnabled)
                scripts.Manager.RunFile("test.js");

            ClassicAssert.AreEqual(scriptingEnabled ? 2 : 0, scripts.Manager.Runner.Running.Count);
            scripts.Manager.Runner.RunningScriptsChanged += () => throw new InvalidOperationException("script listener boom");

            host.Tick(0);

            ClassicAssert.IsEmpty(scripts.Manager.Runner.Running);

            settings.Update(true, false);
            host.ApplyScriptingSettings(settings);
            scripts.ApplySettings(settings);
            scripts.Start();

            ClassicAssert.AreEqual(ScriptExecutionState.Stopped, scripts.Manager.RunFile("test.js")?.State);
            ClassicAssert.IsEmpty(scripts.Manager.Runner.Running);
        }

        [Test]
        public void TestPluginUnloadStopsScriptsAndReleasesSubscriptions()
        {
            var storage = new ScriptStorage(fixture.LogsStorage);
            storage.Write("test.js",
                "osu.on('probe', () => osu.log('event'));"
                + "osu.every(10, () => osu.log('tick'));"
                + "osu.log('started');");
            var settings = new ScriptingSettings();
            settings.Update(true, false);
            var game = new OsuGame();
            host = new PluginHost(bus, manifest => new ApiServices(manifest.Permissions, game, null!, output),
                manifest => fixture.CreateLogger(manifest.Id),
                (_, _, context) => new PluginScriptHost(context, storage, null, false, "test.js", settings));
            LoadedPlugin entry = load(new RecordingPlugin(), new PluginManifest.PluginPermissions { Js = true, Bus = true });
            PluginScriptHost scripts = entry.Scripts!;
            ScriptInstance instance = scripts.Manager.Runner.Running.Single();

            host.Tick(0);
            host.Tick(20);

            ClassicAssert.IsTrue(output.History.Any(o => o.Text == "started"));
            ClassicAssert.AreEqual(1, entry.Context.Events.SubscriptionCount);
            ClassicAssert.AreEqual(1, scripts.Manager.Events.TrackedInstanceCount);

            host.Unload(entry);

            ClassicAssert.IsEmpty(scripts.Manager.Runner.Running);
            ClassicAssert.AreEqual(0, entry.Context.Events.SubscriptionCount);
            ClassicAssert.AreEqual(0, scripts.Manager.Events.TrackedInstanceCount);
            ClassicAssert.IsFalse(instance.Scheduler.HasPendingCallbacks);

            int historyCount = output.History.Count;
            scripts.Tick(1000);
            bus.Publish(new ScriptEvent("probe", Array.Empty<object?>()));

            ClassicAssert.IsFalse(output.History.Skip(historyCount).Any(o => o.Text == "event" || o.Text == "tick"));
        }

        [Test]
        public void TestUnloadAll()
        {
            var first = new RecordingPlugin();
            var second = new RecordingPlugin();

            load(first, id: "first");
            load(second, id: "second");
            host.UnloadAll();

            ClassicAssert.IsTrue(first.Unloaded);
            ClassicAssert.IsTrue(second.Unloaded);
            ClassicAssert.IsEmpty(host.Loaded);
        }

        [Test]
        public void TestShutdownUnloadsInReverseOrder()
        {
            var order = new System.Collections.Generic.List<string>();

            using (bus.Subscribe<PluginUnloadingEvent>(e => order.Add(e.Manifest.Id)))
            {
                host.LoadSystemPlugin(new PluginManifest
                {
                    Id = PluginManifest.SYSTEM_ID,
                    Version = PluginApi.VERSION,
                    ApiVersion = PluginApi.VERSION,
                    Permissions = new PluginManifest.PluginPermissions { Trusted = true },
                });

                load(new RecordingPlugin());

                host.Shutdown();
            }

            ClassicAssert.AreEqual(new[] { "test", PluginManifest.SYSTEM_ID }, order);
            ClassicAssert.IsEmpty(host.Loaded);
        }

        [Test]
        public void TestShutdownIsIdempotent()
        {
            var plugin = new RecordingPlugin();
            load(plugin);

            host.Shutdown();
            host.Shutdown();

            ClassicAssert.AreEqual(1, plugin.UnloadCount);
            ClassicAssert.IsTrue(plugin.Unloaded);
            ClassicAssert.IsEmpty(host.Loaded);
        }

        [Test]
        public void TestSubscriptionRequiresBusPermission()
        {
            var receiver = new RecordingPlugin();
            receiver.OnLoad = context => context.Events.Subscribe<TestEvent>(_ => receiver.EventsReceived++);

            load(receiver);

            bus.Publish(new TestEvent());

            ClassicAssert.AreEqual(0, receiver.EventsReceived);
        }

        [Test]
        public void TestPublishRequiresBusPermission()
        {
            var receiver = new RecordingPlugin();
            LoadedPlugin entry = load(receiver);

            using (bus.Subscribe<TestEvent>(_ => receiver.EventsReceived++))
                entry.Context.Events.Publish(new TestEvent());

            ClassicAssert.AreEqual(0, receiver.EventsReceived);
        }

        [Test]
        public void TestBusPermissionGrantsSubscriptionsAndPublishing()
        {
            var receiver = new RecordingPlugin();

            receiver.OnLoad = context =>
            {
                context.Events.Subscribe<TestEvent>(_ => receiver.EventsReceived++);
                context.Events.Publish(new TestEvent());
            };

            load(receiver, new PluginManifest.PluginPermissions { Bus = true });

            ClassicAssert.AreEqual(1, receiver.EventsReceived);
        }

        [Test]
        public void TestSubscriptionsAreDetachedOnUnload()
        {
            var plugin = new RecordingPlugin();
            plugin.OnLoad = context => context.Events.Subscribe<TestEvent>(_ => plugin.EventsReceived++);

            LoadedPlugin entry = load(plugin, new PluginManifest.PluginPermissions { Trusted = true });

            bus.Publish(new TestEvent());
            ClassicAssert.AreEqual(1, plugin.EventsReceived);

            host.Unload(entry);
            bus.Publish(new TestEvent());

            ClassicAssert.AreEqual(1, plugin.EventsReceived);
        }

        [Test]
        public void TestEventHandlerExceptionIsLoggedAndPublished()
        {
            var plugin = new RecordingPlugin();
            plugin.OnLoad = context => context.Events.Subscribe<TestEvent>(_ => throw new InvalidOperationException("handler boom"));
            LoadedPlugin entry = load(plugin, new PluginManifest.PluginPermissions { Bus = true });

            var errors = new System.Collections.Generic.List<PluginErrorEvent>();

            using (bus.Subscribe<PluginErrorEvent>(errors.Add))
                bus.Publish(new TestEvent());

            ClassicAssert.AreEqual(PluginState.Running, entry.State);
            ClassicAssert.AreEqual(1, errors.Count);
            ClassicAssert.AreEqual("test", errors[0].Manifest.Id);
            ClassicAssert.IsTrue(errors[0].Message.Contains("handler boom"));
            ClassicAssert.IsTrue(File.ReadAllText(Path.Combine(logsRoot, "plugin.log")).Contains("handler boom"));
        }

        [Test]
        public void TestJsOnlyResultYieldsRunningEntry()
        {
            var manifest = new PluginManifest
            {
                Id = "test",
                Version = "1.0.0",
            };

            LoadedPlugin? entry = host.Load(new PluginLoadResult(manifest, null, "/tmp/test.js"));

            ClassicAssert.IsNotNull(entry);
            ClassicAssert.AreEqual(PluginState.Running, entry!.State);
            ClassicAssert.IsNull(entry.Plugin);
            ClassicAssert.IsTrue(host.Loaded.Contains(entry));
            ClassicAssert.IsTrue(File.ReadAllText(Path.Combine(logsRoot, "plugin.log")).Contains("javascript entry registered"));
        }

        [Test]
        public void TestHarmonyPatchesAppliedAfterLoad()
        {
            var plugin = new RecordingPlugin { HarmonyPatches = new[] { typeof(HostEchoPatch) } };

            LoadedPlugin entry = load(plugin, harmony_permissions);

            ClassicAssert.AreEqual(PluginState.Running, entry.State);
            ClassicAssert.IsNotNull(entry.Harmony);
            ClassicAssert.AreEqual("original patched", HostHarmonyTarget.Echo("original"));

            host.Unload(entry);
        }

        [Test]
        public void TestHarmonyPatchesRemovedOnUnload()
        {
            var plugin = new RecordingPlugin { HarmonyPatches = new[] { typeof(HostEchoPatch) } };
            LoadedPlugin entry = load(plugin, harmony_permissions);

            ClassicAssert.AreEqual("original patched", HostHarmonyTarget.Echo("original"));

            host.Unload(entry);

            ClassicAssert.AreEqual("original", HostHarmonyTarget.Echo("original"));
        }

        [Test]
        public void TestHarmonyPatchesRemovedBeforePluginUnload()
        {
            bool asserted = false;
            var plugin = new RecordingPlugin { HarmonyPatches = new[] { typeof(HostEchoPatch) } };

            plugin.OnUnload = () =>
            {
                ClassicAssert.AreEqual("original", HostHarmonyTarget.Echo("original"));
                asserted = true;
            };

            LoadedPlugin entry = load(plugin, harmony_permissions);
            ClassicAssert.AreEqual("original patched", HostHarmonyTarget.Echo("original"));

            host.Unload(entry);

            ClassicAssert.IsTrue(asserted);
        }

        [Test]
        public void TestHarmonyPermissionIsRequired()
        {
            var plugin = new RecordingPlugin { HarmonyPatches = new[] { typeof(HostEchoPatch) } };

            LoadedPlugin entry = load(plugin);

            ClassicAssert.AreEqual(PluginState.Error, entry.State);
            ClassicAssert.AreEqual("original", HostHarmonyTarget.Echo("original"));
            ClassicAssert.IsTrue(File.ReadAllText(Path.Combine(logsRoot, "plugin.log")).Contains("harmony"));
        }

        [Test]
        public void TestHarmonyApplyFailureSetsErrorAndRollsBack()
        {
            var plugin = new RecordingPlugin
            {
                HarmonyPatches = new[] { typeof(HostEchoPatch), typeof(HostMissingTargetPatch) },
            };

            var failed = new List<PluginLoadFailedEvent>();
            LoadedPlugin entry;

            using (bus.Subscribe<PluginLoadFailedEvent>(failed.Add))
                entry = load(plugin, harmony_permissions);

            ClassicAssert.AreEqual(PluginState.Error, entry.State);
            ClassicAssert.AreEqual(1, failed.Count);
            ClassicAssert.AreEqual("original", HostHarmonyTarget.Echo("original"));
        }

        [Test]
        public void TestTickFailureRemovesHarmonyPatches()
        {
            var plugin = new RecordingPlugin { HarmonyPatches = new[] { typeof(HostEchoPatch) } };
            plugin.OnLoad = context => context.Scheduler.AddUpdateHandler(() => throw new InvalidOperationException("tick boom"));

            LoadedPlugin entry = load(plugin, harmony_permissions);
            ClassicAssert.AreEqual("original patched", HostHarmonyTarget.Echo("original"));

            host.Tick(0);

            ClassicAssert.AreEqual(PluginState.Error, entry.State);
            ClassicAssert.AreEqual("original", HostHarmonyTarget.Echo("original"));
        }

        [Test]
        public void TestTwoPluginsPatchSameTargetIndependently()
        {
            var first = new RecordingPlugin { HarmonyPatches = new[] { typeof(HostFirstPatch) } };
            var second = new RecordingPlugin { HarmonyPatches = new[] { typeof(HostSecondPatch) } };

            LoadedPlugin firstEntry = load(first, harmony_permissions, "first");
            LoadedPlugin secondEntry = load(second, harmony_permissions, "second");

            ClassicAssert.AreEqual("original first second", HostHarmonyTarget.Echo("original"));

            host.Unload(secondEntry);

            ClassicAssert.AreEqual("original first", HostHarmonyTarget.Echo("original"));

            host.Unload(firstEntry);

            ClassicAssert.AreEqual("original", HostHarmonyTarget.Echo("original"));
        }

        private static readonly PluginManifest.PluginPermissions harmony_permissions = new PluginManifest.PluginPermissions { Harmony = true };

        private LoadedPlugin load(PluginBase plugin, PluginManifest.PluginPermissions? permissions = null, string id = "test")
        {
            var manifest = new PluginManifest
            {
                Id = id,
                Version = "1.0.0",
                Permissions = permissions ?? new PluginManifest.PluginPermissions { Mods = true, CursorTrails = true },
            };

            return host.Load(new PluginLoadResult(manifest, plugin, null))!;
        }

        private sealed record TestEvent : OsuApiEvent;

        private class RecordingPlugin : PluginBase
        {
            public PluginContext? Context { get; private set; }
            public bool Unloaded { get; private set; }
            public int LoadCount { get; private set; }
            public int UnloadCount { get; private set; }
            public int Ticks { get; set; }
            public int EventsReceived { get; set; }

            public IReadOnlyList<Type> HarmonyPatches { get; set; } = Array.Empty<Type>();

            public Action<PluginContext>? OnLoad { get; set; }

            public Action? OnUnload { get; set; }

            public override void Load(PluginContext context)
            {
                LoadCount++;
                Context = context;
                OnLoad?.Invoke(context);
            }

            public override void Unload()
            {
                Unloaded = true;
                UnloadCount++;
                OnUnload?.Invoke();
            }

            public override IEnumerable<Type> GetHarmonyPatches() => HarmonyPatches;
        }

        private static class HostHarmonyTarget
        {
            public static string Echo(string value) => value;
        }

        [HarmonyPatch(typeof(HostHarmonyTarget), nameof(HostHarmonyTarget.Echo))]
        [HarmonyWrapSafe]
        private static class HostEchoPatch
        {
            private static void Postfix(ref string __result) => __result += " patched";
        }

        [HarmonyPatch(typeof(HostHarmonyTarget), nameof(HostHarmonyTarget.Echo))]
        [HarmonyWrapSafe]
        private static class HostFirstPatch
        {
            private static void Postfix(ref string __result) => __result += " first";
        }

        [HarmonyPatch(typeof(HostHarmonyTarget), nameof(HostHarmonyTarget.Echo))]
        [HarmonyWrapSafe]
        private static class HostSecondPatch
        {
            private static void Postfix(ref string __result) => __result += " second";
        }

        [HarmonyPatch(typeof(HostHarmonyTarget), "MissingMethod")]
        [HarmonyWrapSafe]
        private static class HostMissingTargetPatch
        {
            private static void Postfix()
            {
            }
        }
    }
}
