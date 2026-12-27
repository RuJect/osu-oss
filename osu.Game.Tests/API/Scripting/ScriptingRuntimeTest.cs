// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using osu.Framework.Bindables;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input;
using osu.Framework.Input.Handlers;
using osu.Game.API.Events;
using osu.Game.API.Plugins;
using osu.Game.API.Scripting;
using osu.Game.API.Scripting.Api;
using osu.Game.API.Services;
using osu.Game.Configuration;
using osu.Game.Events;
using osu.Game.Overlays;
using osu.Game.Overlays.Notifications;
using osuTK;
using osuTK.Input;
using osu.Game.Testing;

namespace osu.Game.Tests.API.Scripting
{
    [TestFixture]
    public partial class ScriptingRuntimeTest
    {
        private ScriptManager manager = null!;
        private ScriptingTestFixture fixture = null!;
        private TestInputManager inputManager = null!;
        private InputManagerProvider inputProvider = null!;
        private OsuEventBus eventBus = null!;

        [SetUp]
        public void SetUp()
        {
            fixture = new ScriptingTestFixture();

            eventBus = new OsuEventBus();
            inputManager = new TestInputManager();
            inputProvider = new InputManagerProvider { Value = inputManager };

            manager = new ScriptManager(createSystemContext(eventBus, new StorageService(new FileStore(fixture.DataRoot)), inputProvider));
            manager.AttachStorage(new ScriptStorage(fixture.ScriptsRoot));
        }

        [TearDown]
        public void TearDown()
        {
            manager.Runner.StopAll();
            fixture.Dispose();
        }

        [Test]
        public void TestToolbarButtonKeepsScriptRunningAndUnregistersOnStop()
        {
            using var toolbar = new osu.Game.Overlays.Toolbar.Toolbar();
            using var widgets = new ToolbarWidgetService(toolbar, PluginManifest.SYSTEM_ID, new PluginManifest.PluginPermissions { Toolbar = true });
            using var context = createSystemContext(eventBus, new StorageService(new FileStore(fixture.DataRoot)), inputProvider, toolbar: widgets);
            var scriptManager = new ScriptManager(context);
            scriptManager.AttachStorage(new ScriptStorage(fixture.ScriptsRoot));

            var instance = scriptManager.Runner.Run(new ScriptDefinition("toolbar", "toolbar.js",
                "const button = osu.ui.toolbarButton('status', 'Status', () => {}, { group: 'Start', index: 0 }); "
                + "button.move('Center', 0); button.setVisible(false);"));

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Running));
            Assert.That(toolbar.WidgetLayout.Items.Single(item => item.Id.StartsWith("plugin:", StringComparison.Ordinal)), Is.EqualTo(new osu.Game.Overlays.Toolbar.ToolbarWidgetLayout(
                $"plugin:{PluginManifest.SYSTEM_ID}:script:toolbar.js:status", osu.Game.Overlays.Toolbar.ToolbarGroup.Center, 0, false)));

            scriptManager.Runner.Stop(instance);
            Assert.That(toolbar.WidgetLayout.Items.Any(item => item.Id.StartsWith("plugin:", StringComparison.Ordinal)), Is.False);
        }

        [Test]
        public void TestEveryReturnsIdAndCancel()
        {
            ScriptInstance instance = run("let id = osu.every(100, () => osu.log('tick')); osu.log('id=' + id); osu.cancel(id);");

            ClassicAssert.AreEqual(ScriptExecutionState.Completed, instance.State);
            ClassicAssert.IsTrue(logged("id=1"));
            ClassicAssert.IsFalse(logged("tick"));
        }

        [Test]
        public void TestOnceFiresOnlyOnce()
        {
            run("let n = 0; osu.once('x', () => { n++; osu.log('n=' + n); });");

            manager.Runner.Emit("x", Array.Empty<object?>());
            manager.Runner.Emit("x", Array.Empty<object?>());

            ClassicAssert.IsTrue(logged("n=1"));
            ClassicAssert.IsFalse(logged("n=2"));
        }

        [Test]
        public void TestRunReturnsHandleWithStop()
        {
            manager.Repository.CreateAnonymous("osu.every(1000, () => {});");

            run("let h = osu.run('anonymous-1'); osu.log('name=' + h.name); h.stop();");

            ClassicAssert.IsTrue(logged("name=anonymous-1"));
            ClassicAssert.IsFalse(manager.Runner.Running.Any(i => i.Name == "anonymous-1"));
        }

        [Test]
        public void TestStopByName()
        {
            manager.Repository.CreateAnonymous("osu.every(1000, () => {});");
            manager.Runner.RunByName("anonymous-1");

            run("osu.stop('anonymous-1');");

            ClassicAssert.IsFalse(manager.Runner.Running.Any(i => i.Name == "anonymous-1"));
        }

        [Test]
        public void TestDisabledScriptingDoesNotRun()
        {
            manager.Runner.Enabled = false;
            manager.Repository.CreateAnonymous("osu.log('should not run');");

            ScriptInstance? instance = manager.RunByName("anonymous-1");

            ClassicAssert.IsNotNull(instance);
            ClassicAssert.AreEqual(ScriptExecutionState.Stopped, instance!.State);
            ClassicAssert.IsFalse(manager.Runner.Running.Any(i => i.Name == "anonymous-1"));
            ClassicAssert.IsFalse(logged("should not run"));
        }

        [Test]
        public void TestClrAccessIsDisabledByDefault()
        {
            ClassicAssert.IsFalse(manager.AllowClrAccess);

            run("osu.log('system=' + (typeof System !== 'undefined')); osu.log('type=' + (osu.type('System.String') === undefined));");

            ClassicAssert.IsTrue(logged("system=false"));
            ClassicAssert.IsTrue(logged("type=true"));
        }

        [Test]
        public void TestDisablingClrAccessStopsRunningScriptsAndBlocksNewOnes()
        {
            manager.AllowClrAccess = true;

            ScriptInstance instance = run("osu.log('clr=' + (typeof System !== 'undefined')); osu.every(1000, () => {});", "clr");

            ClassicAssert.IsTrue(logged("clr=true"));
            ClassicAssert.IsTrue(manager.Runner.Running.Contains(instance));

            manager.AllowClrAccess = false;

            ClassicAssert.AreEqual(ScriptExecutionState.Stopped, instance.State);
            ClassicAssert.IsFalse(manager.Runner.Running.Contains(instance));

            run("osu.log('next=' + (typeof System !== 'undefined')); osu.log('type=' + (osu.type('System.String') === undefined));", "next");

            ClassicAssert.IsTrue(logged("next=false"));
            ClassicAssert.IsTrue(logged("type=true"));
        }

        [Test]
        public void TestWriteAndReadJson()
        {
            run("osu.storage.writeJson('data.json', { a: 1, b: 'x' }); let o = osu.storage.readJson('data.json'); osu.log('a=' + o.a + ',b=' + o.b);");

            ClassicAssert.IsTrue(logged("a=1,b=x"));
        }

        [Test]
        public void TestMkdirAndRecursiveDelete()
        {
            run("osu.storage.mkdir('dir/sub'); osu.storage.write('dir/sub/f.txt', 'hi'); osu.log('exists=' + osu.storage.exists('dir/sub/f.txt')); osu.storage.delete('dir'); osu.log('gone=' + !osu.storage.exists('dir/sub/f.txt'));");

            ClassicAssert.IsTrue(logged("exists=true"));
            ClassicAssert.IsTrue(logged("gone=true"));
        }

        [Test]
        public void TestStorageTraversalIsRejected()
        {
            string outsideFile = Path.Combine(fixture.DataRoot.GetFullPath(string.Empty), "..", $"outside-{Guid.NewGuid():N}.txt");
            string name = Path.GetFileName(outsideFile);
            File.WriteAllText(outsideFile, "secret");

            try
            {
                run($"osu.storage.write('../{name}', 'overwritten'); osu.storage.append('../{name}', 'appended'); osu.storage.delete('../{name}'); osu.kv.set('../{name}', 'value'); osu.log('exists=' + osu.storage.exists('../{name}')); osu.log('read=' + osu.storage.read('../{name}')); osu.log('list=' + osu.storage.list('../').join(''));");

                ClassicAssert.IsTrue(logged("exists=false"));
                ClassicAssert.IsTrue(logged("read=undefined"));
                ClassicAssert.IsTrue(logged("list="));
                ClassicAssert.IsTrue(File.Exists(outsideFile));
                ClassicAssert.AreEqual("secret", File.ReadAllText(outsideFile));
            }
            finally
            {
                if (File.Exists(outsideFile))
                    File.Delete(outsideFile);
            }
        }

        [Test]
        public void TestScriptLifecycleEvents()
        {
            run("osu.on('scriptStarted', n => osu.log('started:' + n)); osu.on('scriptStopped', n => osu.log('stopped:' + n));", "observer");

            ScriptInstance worker = run("osu.every(1000, () => {});", "worker");
            manager.Runner.Stop(worker);

            ClassicAssert.IsTrue(logged("started:worker"));
            ClassicAssert.IsTrue(logged("stopped:worker"));
        }

        [Test]
        public void TestSetTimeoutFires()
        {
            ScriptInstance instance = run("osu.setTimeout(() => osu.log('fired'), 100);", "timer");

            ClassicAssert.AreEqual(ScriptExecutionState.Running, instance.State);

            manager.Runner.Tick(0);
            manager.Runner.Tick(200);

            ClassicAssert.IsTrue(logged("fired"));
        }

        [Test]
        public void TestClearTimeout()
        {
            ScriptInstance instance = run("let id = osu.setTimeout(() => osu.log('never'), 100); osu.clearTimeout(id);", "timer");

            ClassicAssert.AreEqual(ScriptExecutionState.Completed, instance.State);

            manager.Runner.Tick(0);
            manager.Runner.Tick(200);

            ClassicAssert.IsFalse(logged("never"));
        }

        [Test]
        public void TestSetIntervalRepeats()
        {
            run("let n = 0; osu.setInterval(() => { n++; osu.log('n=' + n); }, 100);", "timer");

            manager.Runner.Tick(0);
            manager.Runner.Tick(150);
            manager.Runner.Tick(250);

            ClassicAssert.IsTrue(logged("n=1"));
            ClassicAssert.IsTrue(logged("n=2"));
            ClassicAssert.IsFalse(logged("n=3"));
        }

        [Test]
        public void TestSleep()
        {
            run("(async () => { osu.log('before'); await osu.sleep(100); osu.log('after'); })();", "sleeper");

            ClassicAssert.IsTrue(logged("before"));

            manager.Runner.Tick(0);
            manager.Runner.Tick(200);

            ClassicAssert.IsTrue(logged("after"));
        }

        [Test]
        public void TestApiProviderStateIsPerScriptInstance()
        {
            run("osu.setTimeout(() => osu.log('from-first'), 100);", "first");
            run(string.Empty, "second");

            manager.Runner.Tick(0);
            manager.Runner.Tick(200);

            ClassicAssert.IsTrue(manager.Output.History.Any(o => o.Text == "from-first" && o.Source == "first"));
        }

        [Test]
        public void TestKvStore()
        {
            run("osu.kv.set('name', 'osu'); osu.kv.set('count', 42); osu.log('name=' + osu.kv.get('name')); osu.log('count=' + osu.kv.get('count')); osu.kv.delete('count'); osu.log('deleted=' + (osu.kv.get('count') === undefined));");

            ClassicAssert.IsTrue(logged("name=osu"));
            ClassicAssert.IsTrue(logged("count=42"));
            ClassicAssert.IsTrue(logged("deleted=true"));
        }

        [Test]
        public void TestEach()
        {
            run("let sum = 0; osu.each([1, 2, 3], n => sum += n); osu.log('sum=' + sum);");

            ClassicAssert.IsTrue(logged("sum=6"));
        }

        [Test]
        public void TestConfigGetAndSet()
        {
            useServices(config: new ConfigService(new OsuConfigManager(new TemporarySpecialStorage("config"))));

            run("osu.config.set('Username', 'player'); osu.log('name=' + osu.config.get('Username')); osu.config.set('ShowConvertedBeatmaps', false); osu.log('conv=' + osu.config.get('ShowConvertedBeatmaps'));");

            ClassicAssert.IsTrue(logged("name=player"));
            ClassicAssert.IsTrue(logged("conv=false"));
        }

        [Test]
        public void TestNotifyProgress()
        {
            var overlay = new TestNotificationOverlay();
            useServices(notifications: new NotificationService(overlay));

            run("let p = osu.notify.progress('Loading'); osu.log('type=' + typeof p.setProgress); p.setProgress(0.5); p.complete();");

            ClassicAssert.IsTrue(logged("type=function"));
            ClassicAssert.AreEqual(1, overlay.Posted.Count);
        }

        [Test]
        public void TestMusicNoOpWhenUnavailable()
        {
            run("osu.log('playing=' + osu.music.isPlaying()); osu.music.play();");

            ClassicAssert.IsTrue(logged("playing=false"));
        }

        [Test]
        public void TestUiNoOpWhenUnavailable()
        {
            run("let o = osu.ui.overlay('Test'); osu.log('overlay=' + (o === undefined));");

            ClassicAssert.IsTrue(logged("overlay=true"));
        }

        [Test]
        public void TestCursorMoveToInstant()
        {
            run("osu.cursor.moveTo(100, 200); osu.log('pos=' + osu.cursor.position().x + ',' + osu.cursor.position().y);");

            ClassicAssert.IsTrue(logged("pos=100,200"));
            ClassicAssert.AreEqual(new Vector2(100, 200), inputManager.CurrentState.Mouse.Position);
        }

        [Test]
        public void TestCursorMoveOverDuration()
        {
            run("osu.cursor.moveTo(100, 0, 100);", "cursor");

            manager.Runner.Tick(0);
            ClassicAssert.AreEqual(0, inputManager.CurrentState.Mouse.Position.X);

            manager.Runner.Tick(50);
            ClassicAssert.AreEqual(50, inputManager.CurrentState.Mouse.Position.X, 1);

            manager.Runner.Tick(100);
            ClassicAssert.AreEqual(100, inputManager.CurrentState.Mouse.Position.X);
        }

        [Test]
        public void TestCursorMoveAtSpeed()
        {
            run("osu.cursor.moveAtSpeed(100, 0, 1000);", "cursor");

            manager.Runner.Tick(0);
            manager.Runner.Tick(50);

            ClassicAssert.AreEqual(50, inputManager.CurrentState.Mouse.Position.X, 1);

            manager.Runner.Tick(100);
            ClassicAssert.AreEqual(100, inputManager.CurrentState.Mouse.Position.X);
        }

        [Test]
        public void TestKeyboardDownAndUp()
        {
            run("osu.keyboard.down(['ctrl', 's']); osu.log('down=' + osu.keyboard.isDown('ctrl+s')); osu.keyboard.up('ctrl+s'); osu.log('up=' + osu.keyboard.isDown('ctrl+s'));");

            ClassicAssert.IsTrue(logged("down=true"));
            ClassicAssert.IsTrue(logged("up=false"));
            ClassicAssert.IsFalse(inputManager.CurrentState.Keyboard.Keys.IsPressed(Key.S));
            ClassicAssert.IsFalse(inputManager.CurrentState.Keyboard.Keys.IsPressed(Key.LControl));
        }

        [Test]
        public void TestKeyboardPressDuration()
        {
            run("osu.keyboard.press('a', 100);", "keyboard");

            manager.Runner.Tick(0);
            ClassicAssert.IsTrue(inputManager.CurrentState.Keyboard.Keys.IsPressed(Key.A));

            manager.Runner.Tick(50);
            ClassicAssert.IsTrue(inputManager.CurrentState.Keyboard.Keys.IsPressed(Key.A));

            manager.Runner.Tick(100);
            ClassicAssert.IsFalse(inputManager.CurrentState.Keyboard.Keys.IsPressed(Key.A));
        }

        [Test]
        public void TestKeyboardListeners()
        {
            run("osu.keyboard.onPress(k => osu.log('pressed:' + k)); osu.keyboard.onRelease(k => osu.log('released:' + k));", "keyboard");

            manager.Runner.Tick(0);

            inputManager.CurrentState.Keyboard.Keys.SetPressed(Key.A, true);
            manager.Runner.Tick(50);
            ClassicAssert.IsTrue(logged("pressed:A"));

            inputManager.CurrentState.Keyboard.Keys.SetPressed(Key.A, false);
            manager.Runner.Tick(100);
            ClassicAssert.IsTrue(logged("released:A"));
        }

        [Test]
        public void TestKeyboardReleasesOwnedKeysOnStop()
        {
            ScriptInstance instance = run("osu.keyboard.down('a'); osu.every(1000, () => {});", "keyboard");

            ClassicAssert.IsTrue(inputManager.CurrentState.Keyboard.Keys.IsPressed(Key.A));

            manager.Runner.Stop(instance);

            ClassicAssert.IsFalse(inputManager.CurrentState.Keyboard.Keys.IsPressed(Key.A));
        }

        [Test]
        public void TestKeyboardNoOpWhenUnavailable()
        {
            inputProvider.Value = null;

            run("osu.keyboard.down('a'); osu.log('down=' + osu.keyboard.isDown('a')); osu.log('pos=' + (osu.cursor.position() === undefined));");

            ClassicAssert.IsTrue(logged("down=false"));
            ClassicAssert.IsTrue(logged("pos=true"));
        }

        [Test]
        public void TestEmptyScriptCompletes()
        {
            ScriptInstance instance = run(string.Empty, "empty");

            ClassicAssert.AreEqual(ScriptExecutionState.Completed, instance.State);
        }

        [Test]
        public void TestTopLevelAwaitSleep()
        {
            ScriptInstance instance = run("osu.log('before'); await osu.sleep(100); osu.log('after');", "async");

            ClassicAssert.AreEqual(ScriptExecutionState.Running, instance.State);
            ClassicAssert.IsTrue(logged("before"));

            manager.Runner.Tick(0);
            manager.Runner.Tick(200);

            ClassicAssert.IsTrue(logged("after"));
            ClassicAssert.AreEqual(ScriptExecutionState.Completed, instance.State);
        }

        [Test]
        public void TestTopLevelAwaitCursorMove()
        {
            ScriptInstance instance = run("await osu.cursor.moveTo(100, 0, 100); osu.log('done');", "cursor");

            ClassicAssert.AreEqual(ScriptExecutionState.Running, instance.State);

            manager.Runner.Tick(0);
            ClassicAssert.AreEqual(0, inputManager.CurrentState.Mouse.Position.X);

            manager.Runner.Tick(100);

            ClassicAssert.AreEqual(100, inputManager.CurrentState.Mouse.Position.X);
            ClassicAssert.IsTrue(logged("done"));
            ClassicAssert.AreEqual(ScriptExecutionState.Completed, instance.State);
        }

        [Test]
        public void TestTopLevelAwaitSequentialCursorMoves()
        {
            ScriptInstance instance = run("await osu.cursor.moveTo(100, 0, 100); await osu.cursor.moveTo(200, 0, 100); osu.log('done');", "cursor");

            manager.Runner.Tick(0);
            manager.Runner.Tick(100);
            ClassicAssert.AreEqual(100, inputManager.CurrentState.Mouse.Position.X);

            manager.Runner.Tick(200);
            ClassicAssert.AreEqual(200, inputManager.CurrentState.Mouse.Position.X);
            ClassicAssert.IsTrue(logged("done"));
            ClassicAssert.AreEqual(ScriptExecutionState.Completed, instance.State);
        }

        [Test]
        public void TestTopLevelAwaitMoveAtSpeed()
        {
            ScriptInstance instance = run("await osu.cursor.moveAtSpeed(100, 0, 1000); osu.log('done');", "cursor");

            manager.Runner.Tick(0);
            manager.Runner.Tick(50);
            ClassicAssert.AreEqual(50, inputManager.CurrentState.Mouse.Position.X, 1);

            manager.Runner.Tick(100);
            ClassicAssert.AreEqual(100, inputManager.CurrentState.Mouse.Position.X);
            ClassicAssert.IsTrue(logged("done"));
            ClassicAssert.AreEqual(ScriptExecutionState.Completed, instance.State);
        }

        [Test]
        public void TestSupersededCursorMoveResolvesAwait()
        {
            ScriptInstance instance = run(
                "osu.after(50, () => osu.cursor.moveTo(200, 0, 100)); await osu.cursor.moveTo(100, 0, 1000); osu.log('first'); await osu.cursor.moveTo(300, 0, 100); osu.log('second');",
                "cursor");

            manager.Runner.Tick(0);
            manager.Runner.Tick(50);

            ClassicAssert.IsTrue(logged("first"));

            manager.Runner.Tick(150);

            ClassicAssert.IsTrue(logged("second"));
            ClassicAssert.AreEqual(300, inputManager.CurrentState.Mouse.Position.X);
            ClassicAssert.AreEqual(ScriptExecutionState.Completed, instance.State);
        }

        [Test]
        public void TestTopLevelAwaitKeyboardPress()
        {
            ScriptInstance instance = run("await osu.keyboard.press('a', 100); osu.log('done');", "keyboard");

            ClassicAssert.AreEqual(ScriptExecutionState.Running, instance.State);

            manager.Runner.Tick(0);
            ClassicAssert.IsTrue(inputManager.CurrentState.Keyboard.Keys.IsPressed(Key.A));

            manager.Runner.Tick(100);

            ClassicAssert.IsFalse(inputManager.CurrentState.Keyboard.Keys.IsPressed(Key.A));
            ClassicAssert.IsTrue(logged("done"));
            ClassicAssert.AreEqual(ScriptExecutionState.Completed, instance.State);
        }

        [Test]
        public void TestTopLevelAwaitKeyboardPressEarlyUp()
        {
            ScriptInstance instance = run("osu.after(50, () => osu.keyboard.up('a')); await osu.keyboard.press('a', 1000); osu.log('done');", "keyboard");

            manager.Runner.Tick(0);
            ClassicAssert.IsTrue(inputManager.CurrentState.Keyboard.Keys.IsPressed(Key.A));

            manager.Runner.Tick(50);

            ClassicAssert.IsFalse(inputManager.CurrentState.Keyboard.Keys.IsPressed(Key.A));
            ClassicAssert.IsTrue(logged("done"));
            ClassicAssert.AreEqual(ScriptExecutionState.Completed, instance.State);
        }

        [Test]
        public void TestTopLevelAwaitRejectionFailsScript()
        {
            ScriptInstance instance = run("await osu.sleep(100); throw new Error('boom');", "async");

            manager.Runner.Tick(0);
            manager.Runner.Tick(200);

            ClassicAssert.AreEqual(ScriptExecutionState.Error, instance.State);
            ClassicAssert.IsTrue(manager.Output.History.Any(o => o.Text.Contains("boom")));
        }

        [Test]
        public void TestModuleSyntaxErrorFailsScript()
        {
            ScriptInstance instance = run("await", "bad");

            ClassicAssert.AreEqual(ScriptExecutionState.Error, instance.State);
        }

        [Test]
        public void TestTopLevelAwaitNoInputCompletes()
        {
            inputProvider.Value = null;

            ScriptInstance instance = run("await osu.cursor.moveTo(1, 1); await osu.keyboard.press('a'); osu.log('done');", "async");

            ClassicAssert.IsTrue(logged("done"));
            ClassicAssert.AreEqual(ScriptExecutionState.Completed, instance.State);
        }

        [Test]
        public void TestScreenEventFromSharedBusReachesScript()
        {
            run("osu.on('screen', n => osu.log('screen:' + n));", "observer");

            manager.Events.PublishScreen("SongSelect");

            ClassicAssert.IsTrue(logged("screen:SongSelect"));
        }

        [Test]
        public void TestLifecycleEventIsPublishedOnSharedBus()
        {
            ScriptStartedEvent? received = null;
            using (eventBus.Subscribe<ScriptStartedEvent>(e => received = e))
                run("osu.every(1000, () => {});", "worker");

            ClassicAssert.IsNotNull(received);
            ClassicAssert.AreEqual("worker", received!.Name);
        }

        [Test]
        public void TestScriptErrorEventCarriesMessage()
        {
            ScriptErrorEvent? received = null;

            using (eventBus.Subscribe<ScriptErrorEvent>(e => received = e))
            {
                run("osu.every(50, () => { throw new Error('boom'); });", "faulty");

                manager.Runner.Tick(0);
                manager.Runner.Tick(100);
            }

            ClassicAssert.IsNotNull(received);
            ClassicAssert.AreEqual("faulty", received!.Name);
            ClassicAssert.That(received.Message, Does.Contain("runtime error"));
            ClassicAssert.That(received.Message, Does.Contain("boom"));
            ClassicAssert.That(received.Message, Does.Contain("line 1"));
            ClassicAssert.That(manager.Output.History.Any(o => o.Level == OutputLevel.Error && o.Source == "faulty" && o.Text == received.Message), Is.True);
        }

        [Test]
        public void TestDefaultExecutionLimits()
        {
            ClassicAssert.AreEqual(TimeSpan.FromMilliseconds(100), manager.EngineFactory.ExecutionTimeout);
            ClassicAssert.AreEqual(1_000_000, manager.EngineFactory.MaxStatements);
        }

        [Test]
        public void TestInfiniteLoopHitsTimeLimit()
        {
            manager.EngineFactory.ExecutionTimeout = TimeSpan.FromMilliseconds(50);
            manager.EngineFactory.MaxStatements = 100_000_000;
            Stopwatch stopwatch = Stopwatch.StartNew();

            ScriptInstance instance = run("while (true) {}", "loop");

            stopwatch.Stop();

            ClassicAssert.AreEqual(ScriptExecutionState.Error, instance.State);
            ClassicAssert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)));
            ClassicAssert.IsTrue(manager.Output.History.Any(o => o.Level == OutputLevel.Error && o.Source == "loop" && o.Text.Contains("execution timeout")));
        }

        [Test]
        public void TestInfiniteLoopHitsStatementLimit()
        {
            manager.EngineFactory.ExecutionTimeout = TimeSpan.FromSeconds(5);
            manager.EngineFactory.MaxStatements = 10_000;
            Stopwatch stopwatch = Stopwatch.StartNew();

            ScriptInstance instance = run("let x = 0; while (true) { x += 1; }", "statements");

            stopwatch.Stop();

            ClassicAssert.AreEqual(ScriptExecutionState.Error, instance.State);
            ClassicAssert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)));
            ClassicAssert.IsTrue(manager.Output.History.Any(o => o.Level == OutputLevel.Error && o.Source == "statements" && o.Text.Contains("statement limit")));
        }

        [Test]
        public void TestTimerCallbackHitsLimitAndClearsPendingCallbacks()
        {
            manager.EngineFactory.ExecutionTimeout = TimeSpan.FromMilliseconds(50);
            manager.EngineFactory.MaxStatements = 100_000_000;
            ScriptInstance instance = run("osu.every(10, () => { osu.log('before-loop'); while (true) {} });", "timer-limit");

            manager.Runner.Tick(0);
            manager.Runner.Tick(20);

            ClassicAssert.AreEqual(ScriptExecutionState.Error, instance.State);
            ClassicAssert.IsFalse(instance.Scheduler.HasPendingCallbacks);
            ClassicAssert.IsFalse(manager.Runner.Running.Contains(instance));
            ClassicAssert.IsTrue(manager.Output.History.Any(o => o.Level == OutputLevel.Error && o.Source == "timer-limit" && o.Text.Contains("execution timeout")));

            int outputCount = manager.Output.History.Count;
            manager.Runner.Tick(100);
            ClassicAssert.AreEqual(outputCount, manager.Output.History.Count);
        }

        [Test]
        public void TestStopDuringExecutionInterruptsScriptAndClearsQueue()
        {
            ScriptInstance instance = run("osu.every(10, () => { osu.log('stopping'); osu.stopAll(); osu.log('after-stop'); while (true) {} });", "self-stop");

            manager.Runner.Tick(0);
            manager.Runner.Tick(20);

            ClassicAssert.AreEqual(ScriptExecutionState.Stopped, instance.State);
            ClassicAssert.IsFalse(instance.Scheduler.HasPendingCallbacks);
            ClassicAssert.IsFalse(manager.Runner.Running.Contains(instance));
            ClassicAssert.IsTrue(logged("stopping"));
            ClassicAssert.IsFalse(logged("after-stop"));
            ClassicAssert.IsFalse(manager.Output.History.Any(o => o.Level == OutputLevel.Error));
        }

        [Test]
        public void TestCancellationDuringExecutionInterruptsInfiniteLoop()
        {
            manager.EngineFactory.ExecutionTimeout = TimeSpan.FromSeconds(5);
            manager.EngineFactory.MaxStatements = 100_000_000;

            using var enteredLoop = new ManualResetEventSlim();
            manager.RegisterApiProvider(() => new CallbackApiProvider(_ => enteredLoop.Set()));
            ScriptInstance instance = run("osu.every(10, () => { osu.invoke(); while (true) {} });", "canceled");

            manager.Runner.Tick(0);

            var canceler = new Thread(() =>
            {
                if (!enteredLoop.Wait(TimeSpan.FromSeconds(5)))
                    return;

                Thread.Sleep(20);
                instance.Cancellation.Cancel();
            });

            canceler.Start();
            Stopwatch stopwatch = Stopwatch.StartNew();

            manager.Runner.Tick(20);

            stopwatch.Stop();
            canceler.Join();

            ClassicAssert.IsTrue(enteredLoop.IsSet);
            ClassicAssert.AreEqual(ScriptExecutionState.Error, instance.State);
            ClassicAssert.IsFalse(instance.Scheduler.HasPendingCallbacks);
            ClassicAssert.IsFalse(manager.Runner.Running.Contains(instance));
            ClassicAssert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)));
            ClassicAssert.IsTrue(manager.Output.History.Any(o => o.Level == OutputLevel.Error && o.Source == "canceled" && o.Text.Contains("execution canceled")));
        }

        [Test]
        public void TestRestartAfterStopCreatesCleanState()
        {
            var definition = new ScriptDefinition("restart", null, "osu.log('body'); osu.every(1000, () => {});");

            ScriptInstance first = manager.Runner.Run(definition);
            ClassicAssert.IsTrue(manager.Runner.Running.Contains(first));

            manager.Runner.Stop(first);
            ClassicAssert.IsFalse(manager.Runner.Running.Contains(first));

            ScriptInstance second = manager.Runner.Run(definition);

            ClassicAssert.AreNotSame(first, second);
            ClassicAssert.AreEqual(ScriptExecutionState.Running, second.State);
            ClassicAssert.IsTrue(manager.Runner.Running.Contains(second));
            ClassicAssert.AreEqual(2, manager.Output.History.Count(o => o.Source == "restart" && o.Text == "body"));
        }

        [Test]
        public void TestStopReleasesEventSubscriptionsTimersAndProgressNotifications()
        {
            var overlay = new TestNotificationOverlay();
            useServices(notifications: new NotificationService(overlay));

            ScriptInstance instance = run(
                "osu.on('custom', () => osu.log('handled'));"
                + "osu.onUpdate(() => osu.log('frame'));"
                + "osu.every(10, () => osu.log('timer'));"
                + "osu.notify.progress('Working');",
                "lifecycle");

            ProgressNotification progress = overlay.Posted.OfType<ProgressNotification>().Single();

            Assert.That(manager.Events.HasSubscriptions(instance), Is.True);
            Assert.That(manager.Events.TrackedInstanceCount, Is.EqualTo(1));
            Assert.That(manager.Plugin.Events.SubscriptionCount, Is.GreaterThan(0));
            Assert.That(instance.Scheduler.HasPendingCallbacks, Is.True);
            Assert.That(progress.Ongoing, Is.True);

            manager.Runner.Stop(instance);

            Assert.Multiple(() =>
            {
                Assert.That(manager.Events.HasSubscriptions(instance), Is.False);
                Assert.That(manager.Events.TrackedInstanceCount, Is.Zero);
                Assert.That(manager.Plugin.Events.SubscriptionCount, Is.Zero);
                Assert.That(instance.Scheduler.HasPendingCallbacks, Is.False);
                Assert.That(progress.State, Is.EqualTo(ProgressNotificationState.Cancelled));
            });

            int historyCount = manager.Output.History.Count;
            manager.Runner.Emit("custom", Array.Empty<object?>());
            manager.Runner.Tick(0);
            manager.Runner.Tick(1000);

            Assert.That(manager.Output.History.Count, Is.EqualTo(historyCount));
            Assert.That(logged("handled"), Is.False);
            Assert.That(logged("frame"), Is.False);
            Assert.That(logged("timer"), Is.False);
        }

        [Test]
        public void TestCompletedProgressNotificationRemainsCompletedAfterStop()
        {
            var overlay = new TestNotificationOverlay();
            useServices(notifications: new NotificationService(overlay));

            ScriptInstance instance = run(
                "const p = osu.notify.progress('Done'); p.setProgress(0.5); p.complete(); p.cancel(); p.setProgress(1);"
                + "osu.every(1000, () => {});",
                "progress-complete");

            ProgressNotification progress = overlay.Posted.OfType<ProgressNotification>().Single();

            Assert.That(progress.State, Is.EqualTo(ProgressNotificationState.Completed));
            Assert.That(progress.Progress, Is.EqualTo(0.5f));
            Assert.That(progress.Ongoing, Is.False);

            manager.Runner.Stop(instance);

            Assert.That(progress.State, Is.EqualTo(ProgressNotificationState.Completed));
            Assert.That(progress.Progress, Is.EqualTo(0.5f));
        }

        [Test]
        public void TestToolbarCleanupErrorIsLoggedAndOtherCleanupRuns()
        {
            using var toolbar = new osu.Game.Overlays.Toolbar.Toolbar();
            using var widgets = new ToolbarWidgetService(toolbar, PluginManifest.SYSTEM_ID, new PluginManifest.PluginPermissions { Toolbar = true });
            using var context = createSystemContext(eventBus, new StorageService(new FileStore(fixture.DataRoot)), inputProvider, toolbar: widgets);
            var scriptManager = new ScriptManager(context);
            scriptManager.AttachStorage(new ScriptStorage(fixture.ScriptsRoot));

            ScriptInstance instance = scriptManager.Runner.Run(new ScriptDefinition("toolbar-error", "toolbar-error.js",
                "osu.ui.toolbarButton('status', 'Status', () => {}); osu.every(100, () => {}); osu.on('custom', () => {});"));

            toolbar.WidgetLayout.Changed += () => throw new InvalidOperationException("layout boom");

            scriptManager.Runner.Stop(instance);

            Assert.Multiple(() =>
            {
                Assert.That(toolbar.WidgetLayout.Definitions.Any(d => d.Id.StartsWith("plugin:", StringComparison.Ordinal)), Is.False);
                Assert.That(instance.Scheduler.HasPendingCallbacks, Is.False);
                Assert.That(scriptManager.Events.TrackedInstanceCount, Is.Zero);
                Assert.That(context.Events.SubscriptionCount, Is.Zero);
                Assert.That(scriptManager.Runner.Running, Is.Empty);
                Assert.That(scriptManager.Output.History.Any(o => o.Level == OutputLevel.Error
                                                                 && o.Source == "toolbar-error"
                                                                 && o.Text.Contains("cleanup failed (toolbar button)")
                                                                 && o.Text.Contains("layout boom")), Is.True);
            });
        }

        [Test]
        public void TestRestartAfterStopDoesNotCarrySubscriptionsOrCallbacks()
        {
            var definition = new ScriptDefinition("restart-clean", null,
                "osu.on('ping', () => osu.log('ping')); osu.every(10, () => osu.log('tick')); osu.log('body');");

            ScriptInstance first = manager.Runner.Run(definition);
            manager.Runner.Tick(0);
            manager.Runner.Tick(20);
            manager.Runner.Stop(first);

            int outputAfterStop = manager.Output.History.Count;
            manager.Runner.Emit("ping", Array.Empty<object?>());
            manager.Runner.Tick(1000);

            Assert.Multiple(() =>
            {
                Assert.That(manager.Output.History.Count, Is.EqualTo(outputAfterStop));
                Assert.That(manager.Events.TrackedInstanceCount, Is.Zero);
                Assert.That(manager.Plugin.Events.SubscriptionCount, Is.Zero);
            });

            ScriptInstance second = manager.Runner.Run(definition);

            Assert.Multiple(() =>
            {
                Assert.That(manager.Events.TrackedInstanceCount, Is.EqualTo(1));
                Assert.That(manager.Plugin.Events.SubscriptionCount, Is.EqualTo(1));
                Assert.That(manager.Output.History.Count(o => o.Source == "restart-clean" && o.Text == "body"), Is.EqualTo(2));
            });

            manager.Runner.Emit("ping", Array.Empty<object?>());
            Assert.That(manager.Output.History.Count(o => o.Source == "restart-clean" && o.Text == "ping"), Is.EqualTo(1));

            manager.Runner.Stop(second);
        }

        [Test]
        public void TestTeardownErrorIsLoggedAndRemainingCleanupRuns()
        {
            bool secondCleanupRan = false;
            bool lateCleanupRan = false;

            manager.RegisterApiProvider(() => new TeardownActionApiProvider(context =>
                context.Instance.OnTearDown(() => throw new InvalidOperationException("teardown boom"))));
            manager.RegisterApiProvider(() => new TeardownActionApiProvider(context =>
                context.Instance.OnTearDown(() => secondCleanupRan = true)));
            manager.RegisterApiProvider(() => new TeardownActionApiProvider(context =>
                context.Instance.OnTearDown(() => context.Instance.OnTearDown(() => lateCleanupRan = true))));

            ScriptInstance instance = run("osu.on('custom', () => {}); osu.every(1000, () => {});", "dispose-error");

            manager.Runner.Stop(instance);

            bool postStopCleanupRan = false;
            instance.OnTearDown(() => postStopCleanupRan = true);

            Assert.Multiple(() =>
            {
                Assert.That(secondCleanupRan, Is.True);
                Assert.That(lateCleanupRan, Is.True);
                Assert.That(postStopCleanupRan, Is.True);
                Assert.That(manager.Events.HasSubscriptions(instance), Is.False);
                Assert.That(manager.Events.TrackedInstanceCount, Is.Zero);
                Assert.That(manager.Plugin.Events.SubscriptionCount, Is.Zero);
                Assert.That(instance.Scheduler.HasPendingCallbacks, Is.False);
                Assert.That(manager.Output.History.Any(o => o.Level == OutputLevel.Error
                                                           && o.Source == "dispose-error"
                                                           && o.Text.Contains("teardown boom")), Is.True);
            });
        }

        [Test]
        public void TestStorageIsClosedAndReusableAfterStop()
        {
            ScriptInstance instance = run("osu.storage.write('lifecycle.txt', 'first'); osu.every(1000, () => {});", "storage");

            manager.Runner.Stop(instance);

            string path = Path.Combine(fixture.DataRoot.RootPath, "lifecycle.txt");
            Assert.That(File.ReadAllText(path), Is.EqualTo("first"));

            File.WriteAllText(path, "second");
            File.Delete(path);
            Assert.That(File.Exists(path), Is.False);
            Assert.That(Directory.GetFileSystemEntries(fixture.DataRoot.RootPath), Is.Empty);
        }

        [Test]
        public void TestUiButtonCallbackHitsLimitAndStopsScript()
        {
            using var toolbar = new osu.Game.Overlays.Toolbar.Toolbar();
            using var widgets = new ToolbarWidgetService(toolbar, PluginManifest.SYSTEM_ID, new PluginManifest.PluginPermissions { Toolbar = true });
            using var context = createSystemContext(eventBus, new StorageService(new FileStore(fixture.DataRoot)), inputProvider, toolbar: widgets);
            var scriptManager = new ScriptManager(context);
            scriptManager.AttachStorage(new ScriptStorage(fixture.ScriptsRoot));
            scriptManager.EngineFactory.ExecutionTimeout = TimeSpan.FromMilliseconds(50);
            scriptManager.EngineFactory.MaxStatements = 100_000_000;

            ScriptInstance instance = scriptManager.Runner.Run(new ScriptDefinition("button-limit", "button.js",
                "osu.ui.toolbarButton('status', 'Status', () => { osu.log('clicked'); while (true) {} });"));

            string widgetId = $"plugin:{PluginManifest.SYSTEM_ID}:script:button.js:status";
            var definition = toolbar.WidgetLayout.Definitions.Single(d => d.Id == widgetId);
            var button = (BasicButton)definition.Create(new osu.Game.Overlays.Toolbar.ToolbarLayoutContext(
                ToolbarPosition.Top,
                osu.Game.Overlays.Toolbar.ToolbarOrientation.Horizontal,
                false));

            button.Action();

            ClassicAssert.AreEqual(ScriptExecutionState.Error, instance.State);
            ClassicAssert.IsFalse(scriptManager.Runner.Running.Contains(instance));
            ClassicAssert.IsFalse(toolbar.WidgetLayout.Definitions.Any(d => d.Id == widgetId));
            ClassicAssert.IsTrue(scriptManager.Output.History.Any(o => o.Level == OutputLevel.Error
                                                                   && o.Source == "button-limit"
                                                                   && o.Text.Contains("execution timeout")));
        }

        [Test]
        public void TestTimerErrorHasContext()
        {
            ScriptInstance instance = run("osu.setTimeout(() => { throw new Error('timer boom'); }, 10);", "timer-error");

            manager.Runner.Tick(0);
            manager.Runner.Tick(20);

            ClassicAssert.AreEqual(ScriptExecutionState.Error, instance.State);
            ClassicAssert.IsTrue(manager.Output.History.Any(o => o.Level == OutputLevel.Error
                                                             && o.Source == "timer-error"
                                                             && o.Text.Contains("runtime error")
                                                             && o.Text.Contains("timer boom")
                                                             && o.Text.Contains("line 1")));
        }

        private ScriptInstance run(string source, string name = "test") => manager.Runner.Run(new ScriptDefinition(name, null, source));

        private bool logged(string text) => manager.Output.History.Any(o => o.Text == text);

        private void useServices(ConfigService? config = null, NotificationService? notifications = null,
                                                         ToolbarWidgetService? toolbar = null)
        {
            manager.Runner.StopAll();

            var storage = new StorageService(new FileStore(fixture.DataRoot));
            manager = new ScriptManager(createSystemContext(eventBus, storage, inputProvider, config, notifications));
            manager.AttachStorage(new ScriptStorage(fixture.ScriptsRoot));
        }

        private sealed class CallbackApiProvider : ScriptApiProvider
        {
            private readonly Action<ScriptApiContext> callback;

            public CallbackApiProvider(Action<ScriptApiContext> callback)
            {
                this.callback = callback;
            }

            [ScriptApi]
            public void Invoke() => callback(Context);
        }

        private sealed class TeardownActionApiProvider : ScriptApiProvider
        {
            private readonly Action<ScriptApiContext> register;

            public TeardownActionApiProvider(Action<ScriptApiContext> register)
            {
                this.register = register;
            }

            protected override void OnRegistered(ScriptApiContext context) => register(context);
        }

        private partial class TestInputManager : InputManager
        {
            protected override ImmutableArray<InputHandler> InputHandlers => ImmutableArray<InputHandler>.Empty;
        }

        private class TestNotificationOverlay : INotificationOverlay
        {
            public readonly List<Notification> Posted = new();

            public void Post(Notification notification) => Posted.Add(notification);

            public void Hide()
            {
            }

            public IBindable<int> UnreadCount { get; } = new Bindable<int>();

            public IEnumerable<Notification> AllNotifications => Posted;
        }

        private static PluginContext createSystemContext(OsuEventBus bus, StorageService storage, InputManagerProvider input,
                                                         ConfigService? config = null, NotificationService? notifications = null,
                                                         ToolbarWidgetService? toolbar = null)
        {
            var manifest = new PluginManifest
            {
                Id = PluginManifest.SYSTEM_ID,
                Permissions = new PluginManifest.PluginPermissions { Trusted = true },
            };

            var services = new ApiServices(manifest.Permissions, new OsuGame(), null!, new OutputLog(), storage, null, config, notifications,
                input);

            return new PluginContext(
                services,
                new PluginEventService(bus, manifest),
                new SchedulerService(),
                new PluginLogger(PluginManifest.SYSTEM_ID),
                manifest, toolbar: toolbar);
        }
    }
}
