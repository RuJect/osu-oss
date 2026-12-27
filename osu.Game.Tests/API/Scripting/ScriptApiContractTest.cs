// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Bindables;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input;
using osu.Game.API.Plugins;
using osu.Game.API.Scripting;
using osu.Game.API.Services;
using osu.Game.Configuration;
using osu.Game.Events;
using osu.Game.Overlays;
using osu.Game.Overlays.Notifications;
using osu.Game.Testing;
using osuTK;

namespace osu.Game.Tests.API.Scripting
{
    /// <summary>
    /// Table-driven contract tests for the public <c>osu.*</c> surface. Each provider is exercised from
    /// JavaScript with argument conversion, result serialization, argument errors, service absence and
    /// lifecycle behaviour asserted consistently.
    /// </summary>
    [TestFixture]
    public class ScriptApiContractTest
    {
        private ScriptingTestFixture fixture = null!;
        private TemporarySpecialStorage resourceRoot = null!;
        private TemporarySpecialStorage configRoot = null!;
        private OsuEventBus bus = null!;
        private PassThroughInputManager inputManager = null!;
        private InputManagerProvider inputProvider = null!;
        private OsuConfigManager configManager = null!;
        private ConfigService configService = null!;
        private RecordingNotificationOverlay notificationOverlay = null!;
        private ScriptManager manager = null!;
        private osu.Game.Overlays.Toolbar.Toolbar toolbar = null!;

        [SetUp]
        public void SetUp()
        {
            fixture = new ScriptingTestFixture();
            resourceRoot = new TemporarySpecialStorage("script-contract-resources");
            configRoot = new TemporarySpecialStorage("script-contract-config");
            bus = new OsuEventBus();
            inputManager = new PassThroughInputManager();
            inputProvider = new InputManagerProvider { Value = inputManager };

            var resourceFiles = new FileStore(resourceRoot);
            resourceFiles.Write("file.txt", "hello resources");
            resourceFiles.WriteBytes("nested/data.bin", new byte[] { 1, 2, 3, 4 });

            configManager = new OsuConfigManager(new TemporarySpecialStorage("script-contract-global-config"));
            configService = new ConfigService(configManager);
            notificationOverlay = new RecordingNotificationOverlay();
            toolbar = new osu.Game.Overlays.Toolbar.Toolbar();

            manager = createManager(trusted: true);
        }

        [TearDown]
        public void TearDown()
        {
            manager?.Runner.StopAll();
            toolbar?.Dispose();
            configManager?.Dispose();
            resourceRoot?.Dispose();
            configRoot?.Dispose();
            fixture?.Dispose();
        }

        [Test]
        public void TestCoreProviderContract()
        {
            manager.Repository.CreateAnonymous("osu.every(100000, () => {});");

            ScriptInstance instance = run(
                "osu.log('version=' + typeof osu.version + ',' + (osu.version.length > 0));"
                + "osu.log('scripts=' + Array.isArray(osu.scripts()));"
                + "let h = osu.run('anonymous-1');"
                + "osu.log('handle=' + h.name + ',' + h.state);"
                + "h.stop();"
                + "let missing = osu.run('no-such-script');"
                + "osu.log('missing=' + (missing === null));");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("version=string,true"), Is.True);
                Assert.That(logged("scripts=true"), Is.True);
                Assert.That(logged("handle=anonymous-1,Running"), Is.True);
                Assert.That(logged("missing=true"), Is.True);
            });
            Assert.That(manager.Runner.Running, Is.Empty);
        }

        [Test]
        public void TestCoreProviderInvalidNameThrowsTypeError()
        {
            ScriptInstance instance = run(
                "try { osu.run(''); } catch (e) { osu.log('run=' + e.name + ',' + (e instanceof TypeError) + ',' + e.message); }"
                + "try { osu.stop(null); } catch (e) { osu.log('stop=' + e.name); }");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.That(logged("run=TypeError,true,run: name must be a non-empty string"), Is.True);
            Assert.That(logged("stop=TypeError"), Is.True);
        }

        [Test]
        public void TestConsoleProviderRoutesOutputAndLevels()
        {
            ScriptInstance instance = run(
                "console.log('a'); console.info('b'); console.warn('c'); console.error('d'); console.debug('e'); osu.log('f');");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(hasOutput(OutputLevel.Log, "script-contract", "a"), Is.True);
                Assert.That(hasOutput(OutputLevel.Info, "script-contract", "b"), Is.True);
                Assert.That(hasOutput(OutputLevel.Warn, "script-contract", "c"), Is.True);
                Assert.That(hasOutput(OutputLevel.Error, "script-contract", "d"), Is.True);
                Assert.That(hasOutput(OutputLevel.Log, "script-contract", "e"), Is.True);
                Assert.That(hasOutput(OutputLevel.Log, "script-contract", "f"), Is.True);
            });
        }

        [Test]
        public void TestConsoleTableSerializesValues()
        {
            ScriptInstance instance = run("console.table({ a: 1, b: 'x' });");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.That(manager.Output.History.Any(o => o.Source == "script-contract" && o.Text.Contains("\"a\"") && o.Text.Contains('1')), Is.True);
        }

        [Test]
        public void TestSchedulerProviderRegistersAndRunsCallbacks()
        {
            ScriptInstance instance = run(
                "let frames = 0; osu.onUpdate(() => frames++);"
                + "osu.after(10, () => osu.log('after:' + frames));"
                + "osu.every(1000, () => {});"
                + "osu.log('fns=' + typeof osu.setTimeout + ',' + typeof osu.clearInterval + ',' + typeof osu.cancel);"
                + "let id = osu.every(100, () => {}); osu.cancel(id);", "scheduler");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Running));

            manager.Runner.Tick(0);
            manager.Runner.Tick(20);

            Assert.Multiple(() =>
            {
                Assert.That(logged("fns=function,function,function"), Is.True);
                Assert.That(manager.Output.History.Any(o => o.Source == "scheduler" && o.Text.StartsWith("after:", StringComparison.Ordinal)), Is.True);
            });

            manager.Runner.Stop(instance);
        }

        [Test]
        public void TestSchedulerProviderInvalidArgumentsThrowTypeError()
        {
            ScriptInstance instance = run(
                "try { osu.onUpdate('x'); } catch (e) { osu.log('update=' + e.name); }"
                + "try { osu.every(0, 'x'); } catch (e) { osu.log('every=' + e.name); }"
                + "try { osu.after(10, 'x'); } catch (e) { osu.log('after=' + e.name); }"
                + "try { osu.setTimeout(() => {}, 'x'); } catch (e) { osu.log('timeout=' + e.name); }"
                + "try { osu.cancel(NaN); } catch (e) { osu.log('cancel=' + e.name); }");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("update=TypeError"), Is.True);
                Assert.That(logged("every=TypeError"), Is.True);
                Assert.That(logged("after=TypeError"), Is.True);
                Assert.That(logged("timeout=TypeError"), Is.True);
                Assert.That(logged("cancel=TypeError"), Is.True);
            });
        }

        [Test]
        public void TestEventsProviderContract()
        {
            ScriptInstance instance = run(
                "osu.on('x', tag => osu.log('on:' + tag));"
                + "osu.once('x', tag => osu.log('once:' + tag));"
                + "let h = tag => osu.log('offtest:' + tag);"
                + "osu.on('x', h); osu.off('x', h);", "observer");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Running));

            manager.Runner.Emit("x", new object?[] { "1" });
            manager.Runner.Emit("x", new object?[] { "2" });

            Assert.Multiple(() =>
            {
                Assert.That(logged("on:1"), Is.True);
                Assert.That(logged("once:1"), Is.True);
                Assert.That(logged("on:2"), Is.True);
                Assert.That(logged("offtest:1"), Is.False);
                Assert.That(logged("offtest:2"), Is.False);
            });

            manager.Runner.Stop(instance);
        }

        [Test]
        public void TestEventsProviderInvalidArgumentsThrowTypeError()
        {
            ScriptInstance instance = run(
                "try { osu.on('', () => {}); } catch (e) { osu.log('onName=' + e.name); }"
                + "try { osu.on('x', 42); } catch (e) { osu.log('onHandler=' + e.name); }"
                + "try { osu.emit(); } catch (e) { osu.log('emit=' + e.name); }"
                + "try { osu.emit(42); } catch (e) { osu.log('emitName=' + e.name); }");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("onName=TypeError"), Is.True);
                Assert.That(logged("onHandler=TypeError"), Is.True);
                Assert.That(logged("emit=TypeError"), Is.True);
                Assert.That(logged("emitName=TypeError"), Is.True);
            });
        }

        [Test]
        public void TestStorageProviderContract()
        {
            ScriptInstance instance = run(
                "osu.storage.write('a.txt', 'hello');"
                + "osu.log('read=' + osu.storage.read('a.txt'));"
                + "osu.storage.append('a.txt', '!');"
                + "osu.log('appended=' + osu.storage.read('a.txt'));"
                + "osu.storage.writeJson('j.json', { n: 5 });"
                + "osu.log('json=' + osu.storage.readJson('j.json').n);"
                + "osu.storage.writeBytes('b.bin', [1, 2, 3]);"
                + "osu.log('bytes=' + osu.storage.readBytes('b.bin').join(','));"
                + "osu.storage.mkdir('d');"
                + "osu.log('exists=' + osu.storage.exists('a.txt') + ',' + osu.storage.exists('missing'));"
                + "osu.log('list=' + osu.storage.list('').sort().join('|'));"
                + "osu.storage.delete('a.txt');"
                + "osu.log('deleted=' + !osu.storage.exists('a.txt'));"
                + "osu.log('directory=' + (osu.storage.directory === undefined));");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("read=hello"), Is.True);
                Assert.That(logged("appended=hello!"), Is.True);
                Assert.That(logged("json=5"), Is.True);
                Assert.That(logged("bytes=1,2,3"), Is.True);
                Assert.That(logged("exists=true,false"), Is.True);
                Assert.That(logged("deleted=true"), Is.True);
                Assert.That(logged("directory=true"), Is.True);
            });
            Assert.That(manager.Output.History.Any(o => o.Text.StartsWith("list=", StringComparison.Ordinal)
                                                        && o.Text.Contains("j.json")
                                                        && o.Text.Contains("b.bin")), Is.True);
        }

        [Test]
        public void TestStorageProviderRejectsTraversal()
        {
            string outsideFile = Path.Combine(fixture.DataRoot.GetFullPath(string.Empty), "..", $"outside-{Guid.NewGuid():N}.txt");
            File.WriteAllText(outsideFile, "secret");

            try
            {
                ScriptInstance instance = run(
                    "osu.storage.write('../x.txt', 'nope');"
                    + "osu.log('exists=' + osu.storage.exists('../x.txt'));"
                    + "osu.log('read=' + osu.storage.read('../x.txt'));"
                    + "osu.log('list=' + osu.storage.list('../').join('|'));");

                Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
                Assert.Multiple(() =>
                {
                    Assert.That(logged("exists=false"), Is.True);
                    Assert.That(logged("read=undefined"), Is.True);
                    Assert.That(logged("list="), Is.True);
                });
                Assert.That(File.Exists(outsideFile), Is.True);
                Assert.That(File.ReadAllText(outsideFile), Is.EqualTo("secret"));
            }
            finally
            {
                if (File.Exists(outsideFile))
                    File.Delete(outsideFile);
            }
        }

        [Test]
        public void TestStorageProviderInvalidArgumentsThrowTypeError()
        {
            ScriptInstance instance = run(
                "try { osu.storage.write('x'); } catch (e) { osu.log('write=' + e.name + ',' + e.message); }"
                + "try { osu.storage.writeBytes('x', 'nope'); } catch (e) { osu.log('bytes=' + e.name); }"
                + "try { osu.storage.writeJson('x', undefined); } catch (e) { osu.log('json=' + e.name); }"
                + "try { osu.storage.writeBytes('x', [1, NaN]); } catch (e) { osu.log('nan=' + e.name); }");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("write=TypeError,write: content must be a string"), Is.True);
                Assert.That(logged("bytes=TypeError"), Is.True);
                Assert.That(logged("json=TypeError"), Is.True);
                Assert.That(logged("nan=TypeError"), Is.True);
            });
        }

        [Test]
        public void TestResourceProviderContract()
        {
            ScriptInstance instance = run(
                "osu.log('read=' + osu.res.read('file.txt'));"
                + "osu.log('exists=' + osu.res.exists('file.txt') + ',' + osu.res.exists('missing'));"
                + "osu.log('missing=' + (osu.res.read('missing') === undefined));"
                + "osu.log('list=' + osu.res.list().sort().join('|'));"
                + "osu.log('bytes=' + osu.res.readBytes('nested/data.bin').join(','));"
                + "osu.log('bytesMissing=' + (osu.res.readBytes('missing') === undefined));");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("read=hello resources"), Is.True);
                Assert.That(logged("exists=true,false"), Is.True);
                Assert.That(logged("missing=true"), Is.True);
                Assert.That(logged("list=file.txt|nested/data.bin"), Is.True);
                Assert.That(logged("bytes=1,2,3,4"), Is.True);
                Assert.That(logged("bytesMissing=true"), Is.True);
            });
        }

        [Test]
        public void TestTypeProviderRequiresClrAccess()
        {
            ScriptInstance off = run("osu.log('off=' + (osu.type('System.String') === undefined));");
            Assert.That(off.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.That(logged("off=true"), Is.True);

            manager.Runner.StopAll();
            manager.AllowClrAccess = true;

            ScriptInstance on = run(
                "let t = osu.type('System.String');"
                + "osu.log('on=' + (t !== undefined));"
                + "osu.log('unknown=' + (osu.type('No.Such.Type') === undefined));");

            Assert.That(on.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("on=true"), Is.True);
                Assert.That(logged("unknown=true"), Is.True);
            });
        }

        [Test]
        public void TestTypeProviderInvalidArgumentThrowsTypeError()
        {
            ScriptInstance instance = run("try { osu.type(42); } catch (e) { osu.log('type=' + e.name); }");
            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.That(logged("type=TypeError"), Is.True);
        }

        [Test]
        public void TestNotificationProviderContract()
        {
            ScriptInstance instance = run(
                "osu.notify.post('simple');"
                + "osu.notify.post('error', 'error');"
                + "let p = osu.notify.progress('Working');"
                + "osu.log('handle=' + typeof p.setProgress + ',' + typeof p.complete + ',' + typeof p.cancel);"
                + "p.setProgress(0.5); p.complete();");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.That(logged("handle=function,function,function"), Is.True);

            ProgressNotification progress = notificationOverlay.Posted.OfType<ProgressNotification>().Single();
            Assert.Multiple(() =>
            {
                Assert.That(notificationOverlay.Posted.Count, Is.EqualTo(3));
                Assert.That(progress.Progress, Is.EqualTo(0.5f));
                Assert.That(progress.State, Is.EqualTo(ProgressNotificationState.Completed));
            });
        }

        [Test]
        public void TestNotificationProviderInvalidArgumentsThrowTypeError()
        {
            ScriptInstance instance = run(
                "try { osu.notify.post(null); } catch (e) { osu.log('post=' + e.name); }"
                + "try { osu.notify.progress(42); } catch (e) { osu.log('progress=' + e.name); }");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("post=TypeError"), Is.True);
                Assert.That(logged("progress=TypeError"), Is.True);
            });
        }

        [Test]
        public void TestInternalProviderRequiresClrAndServices()
        {
            ScriptInstance off = run("osu.log('offGame=' + (internal.game === undefined));");
            Assert.That(off.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.That(logged("offGame=true"), Is.True);

            manager.Runner.StopAll();
            manager.AllowClrAccess = true;

            ScriptInstance on = run(
                "osu.log('onGame=' + (internal.game !== undefined));"
                + "osu.log('onHost=' + (internal.host === undefined));");

            Assert.That(on.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("onGame=true"), Is.True);
                Assert.That(logged("onHost=true"), Is.True);
            });
        }

        [Test]
        public void TestUtilityProviderContract()
        {
            ScriptInstance instance = run(
                "let sum = 0; osu.each([1, 2, 3], n => sum += n); osu.log('sum=' + sum);"
                + "osu.log('sleep=' + typeof osu.sleep(10).then);"
                + "await osu.sleep(10);"
                + "osu.log('slept=true');"
                + "osu.kv.set('name', 'osu'); osu.kv.set('count', 42);"
                + "osu.log('kv=' + osu.kv.get('name') + ',' + osu.kv.get('count'));"
                + "osu.kv.delete('count');"
                + "osu.log('deleted=' + (osu.kv.get('count') === undefined));"
                + "osu.log('keys=' + osu.kv.keys().join(','));");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Running));

            // The first tick anchors the scheduler clock; the second fires the sleep timer, settles the
            // promise and lets the awaited continuation complete the module.
            manager.Runner.Tick(30);
            manager.Runner.Tick(60);

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("sum=6"), Is.True);
                Assert.That(logged("sleep=function"), Is.True);
                Assert.That(logged("slept=true"), Is.True);
                Assert.That(logged("kv=osu,42"), Is.True);
                Assert.That(logged("deleted=true"), Is.True);
                Assert.That(logged("keys=name"), Is.True);
            });
        }

        [Test]
        public void TestUtilityProviderInvalidArgumentsThrowTypeError()
        {
            ScriptInstance instance = run(
                "try { osu.each(null, () => {}); } catch (e) { osu.log('eachNull=' + e.name); }"
                + "try { osu.each([1], 'x'); } catch (e) { osu.log('eachFn=' + e.name); }"
                + "try { osu.each(42, () => {}); } catch (e) { osu.log('eachCol=' + e.name); }"
                + "try { osu.sleep('x'); } catch (e) { osu.log('sleep=' + e.name); }"
                + "try { osu.kv.set('k', () => {}); } catch (e) { osu.log('kv=' + e.name); }");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("eachNull=TypeError"), Is.True);
                Assert.That(logged("eachFn=TypeError"), Is.True);
                Assert.That(logged("eachCol=TypeError"), Is.True);
                Assert.That(logged("sleep=TypeError"), Is.True);
                Assert.That(logged("kv=TypeError"), Is.True);
            });
        }

        [Test]
        public void TestConfigProviderContract()
        {
            ScriptInstance instance = run(
                "osu.config.set('Username', 'player');"
                + "osu.log('name=' + osu.config.get('Username'));"
                + "osu.log('unknown=' + (osu.config.get('NoSuchSetting') === undefined));"
                + "osu.log('keys=' + osu.config.keys().includes('Username'));");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("name=player"), Is.True);
                Assert.That(logged("unknown=true"), Is.True);
                Assert.That(logged("keys=true"), Is.True);
            });
            Assert.That(configService.GetValue(OsuSetting.Username), Is.EqualTo("player"));
        }

        [Test]
        public void TestConfigProviderInvalidArgumentsThrowTypeError()
        {
            ScriptInstance instance = run(
                "try { osu.config.set('Username', null); } catch (e) { osu.log('set=' + e.name); }"
                + "try { osu.config.set('Username', undefined); } catch (e) { osu.log('setUndef=' + e.name); }");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("set=TypeError"), Is.True);
                Assert.That(logged("setUndef=TypeError"), Is.True);
            });
        }

        [Test]
        public void TestPluginConfigProviderContract()
        {
            ScriptInstance instance = run(
                "osu.log('defaults=' + osu.pluginConfig.get('Enabled') + ',' + osu.pluginConfig.get('Volume'));"
                + "osu.pluginConfig.set('Volume', 0.75);"
                + "osu.log('set=' + osu.pluginConfig.get('Volume'));"
                + "osu.pluginConfig.reset('Volume');"
                + "osu.log('reset=' + osu.pluginConfig.get('Volume'));"
                + "osu.pluginConfig.set('Volume', 0.9); osu.pluginConfig.set('Volume', undefined);"
                + "osu.log('undef=' + osu.pluginConfig.get('Volume'));"
                + "osu.log('missing=' + (osu.pluginConfig.get('Missing') === undefined));"
                + "osu.log('keys=' + osu.pluginConfig.keys('General').join(','));"
                + "osu.log('sections=' + osu.pluginConfig.sections().join(','));");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("defaults=true,0.5"), Is.True);
                Assert.That(logged("set=0.75"), Is.True);
                Assert.That(logged("reset=0.5"), Is.True);
                Assert.That(logged("undef=0.5"), Is.True);
                Assert.That(logged("missing=true"), Is.True);
                Assert.That(logged("keys=Enabled,Volume"), Is.True);
                Assert.That(logged("sections=General"), Is.True);
            });
        }

        [Test]
        public void TestMusicProviderNoOpsWhenServiceUnavailable()
        {
            // The contract fixture intentionally does not provide a MusicService: every call must be a
            // no-op and return false/undefined rather than throw.
            ScriptInstance instance = run(
                "osu.music.play(); osu.music.pause(); osu.music.togglePause(); osu.music.stop(); osu.music.next(); osu.music.previous(); osu.music.seek(1000);"
                + "osu.log('playing=' + osu.music.isPlaying());"
                + "osu.log('track=' + (osu.music.currentTrack() === undefined));");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("playing=false"), Is.True);
                Assert.That(logged("track=true"), Is.True);
            });
        }

        [Test]
        public void TestMusicProviderInvalidArgumentThrowsTypeError()
        {
            ScriptInstance instance = run("try { osu.music.seek('x'); } catch (e) { osu.log('seek=' + e.name); }");
            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.That(logged("seek=TypeError"), Is.True);
        }

        [Test]
        public void TestUiToolbarProviderValidation()
        {
            ScriptInstance instance = run(
                "try { osu.ui.toolbarButton('', 'L', () => {}); } catch (e) { osu.log('id=' + e.name); }"
                + "try { osu.ui.toolbarButton('x', '', () => {}); } catch (e) { osu.log('label=' + e.name); }"
                + "try { osu.ui.toolbarButton('x', 'L', 42); } catch (e) { osu.log('fn=' + e.name); }"
                + "try { osu.ui.toolbarButton('x', 'L', () => {}, 'opts'); } catch (e) { osu.log('opts=' + e.name); }"
                + "try { osu.ui.toolbarButton('x', 'L', () => {}, { group: 5 }); } catch (e) { osu.log('group=' + e.name); }"
                + "let b = osu.ui.toolbarButton('status', 'Status', () => {}, { group: 'Start', index: 1 });"
                + "osu.log('button=' + (b !== undefined));");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Running));
            Assert.Multiple(() =>
            {
                Assert.That(logged("id=TypeError"), Is.True);
                Assert.That(logged("label=TypeError"), Is.True);
                Assert.That(logged("fn=TypeError"), Is.True);
                Assert.That(logged("opts=TypeError"), Is.True);
                Assert.That(logged("group=TypeError"), Is.True);
                Assert.That(logged("button=true"), Is.True);
            });

            manager.Runner.StopAll();
        }

        [Test]
        public void TestCursorProviderContract()
        {
            ScriptInstance instance = run(
                "osu.cursor.moveTo(100, 200);"
                + "osu.log('pos=' + osu.cursor.position().x + ',' + osu.cursor.position().y);"
                + "osu.cursor.moveAtSpeed(300, 0, 0);"
                + "osu.log('moved=' + osu.cursor.position().x);");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("pos=100,200"), Is.True);
                Assert.That(logged("moved=300"), Is.True);
            });
        }

        [Test]
        public void TestCursorProviderUnitReturnsUndefinedWithoutInput()
        {
            inputProvider.Value = null;

            ScriptInstance instance = run("osu.cursor.moveTo(100, 200); osu.log('pos=' + (osu.cursor.position() === undefined));");
            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.That(logged("pos=true"), Is.True);
        }

        [Test]
        public void TestCursorProviderInvalidArgumentsThrowTypeError()
        {
            ScriptInstance instance = run(
                "try { osu.cursor.moveTo(0, 0, 'x'); } catch (e) { osu.log('move=' + e.name); }"
                + "try { osu.cursor.moveTo(0, 0, NaN); } catch (e) { osu.log('nan=' + e.name); }"
                + "try { osu.cursor.moveAtSpeed(0, 0, NaN); } catch (e) { osu.log('speed=' + e.name); }");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("move=TypeError"), Is.True);
                Assert.That(logged("nan=TypeError"), Is.True);
                Assert.That(logged("speed=TypeError"), Is.True);
            });
        }

        [Test]
        public void TestKeyboardProviderContract()
        {
            ScriptInstance instance = run(
                "osu.keyboard.down(['ctrl', 's']);"
                + "osu.log('down=' + osu.keyboard.isDown('ctrl+s'));"
                + "osu.keyboard.up('ctrl+s');"
                + "osu.log('up=' + osu.keyboard.isDown('ctrl+s'));"
                + "osu.keyboard.press('a', 0);"
                + "osu.log('press=' + osu.keyboard.isDown('a'));");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("down=true"), Is.True);
                Assert.That(logged("up=false"), Is.True);
                Assert.That(logged("press=false"), Is.True);
            });
        }

        [Test]
        public void TestKeyboardProviderInvalidArgumentsThrowTypeError()
        {
            ScriptInstance instance = run(
                "try { osu.keyboard.down('no-such-key'); } catch (e) { osu.log('key=' + e.name); }"
                + "try { osu.keyboard.press('a', 'x'); } catch (e) { osu.log('press=' + e.name); }"
                + "try { osu.keyboard.onPress('x'); } catch (e) { osu.log('on=' + e.name); }");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(logged("key=TypeError"), Is.True);
                Assert.That(logged("press=TypeError"), Is.True);
                Assert.That(logged("on=TypeError"), Is.True);
            });
        }

        [Test]
        public void TestUncaughtProviderErrorFailsScriptCleanly()
        {
            ScriptInstance instance = run("osu.each(null, () => {});", "faulty");

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Error));
            Assert.That(manager.Output.History.Any(o => o.Level == OutputLevel.Error
                                                        && o.Source == "faulty"
                                                        && o.Text.Contains("each:")
                                                        && o.Text.Contains("collection")), Is.True);
        }

        [Test]
        public void TestNoServiceSurfacesReturnEmptyResultsNotErrors()
        {
            // Rebuild without any optional services (only the script host itself) and verify every
            // read-oriented provider yields its documented "empty" result instead of throwing.
            var output = new OutputLog();
            var manifest = new PluginManifest
            {
                Id = PluginManifest.SYSTEM_ID,
                Permissions = new PluginManifest.PluginPermissions { Trusted = true },
            };

            var services = new ApiServices(manifest.Permissions, new OsuGame(), null!, output);
            using var context = new PluginContext(
                services,
                new PluginEventService(bus, manifest),
                new SchedulerService(),
                fixture.CreateLogger(PluginManifest.SYSTEM_ID),
                manifest);

            var bare = new ScriptManager(context);
            bare.AttachStorage(fixture.CreateScriptStorage());

            ScriptInstance instance = bare.Runner.Run(new ScriptDefinition("bare", null,
                "osu.log('storage=' + (osu.storage.read('x') === undefined) + ',' + osu.storage.list('x').length);"
                + "osu.log('kv=' + (osu.kv.get('x') === undefined));"
                + "osu.log('config=' + (osu.config.get('Username') === undefined));"
                + "osu.log('notify=' + (typeof osu.notify.post === 'function'));"
                + "osu.log('music=' + osu.music.isPlaying());"
                + "osu.log('res=' + (osu.res.read('x') === undefined));"
                + "osu.log('resList=' + osu.res.list().length);"
                + "osu.log('pluginConfig=' + (typeof osu.pluginConfig.get === 'function'));"));

            Assert.That(instance.State, Is.EqualTo(ScriptExecutionState.Completed));
            Assert.Multiple(() =>
            {
                Assert.That(haveOutput(output, "storage=true,0"), Is.True);
                Assert.That(haveOutput(output, "kv=true"), Is.True);
                Assert.That(haveOutput(output, "config=true"), Is.True);
                Assert.That(haveOutput(output, "notify=true"), Is.True);
                Assert.That(haveOutput(output, "music=false"), Is.True);
                Assert.That(haveOutput(output, "res=true"), Is.True);
                Assert.That(haveOutput(output, "resList=0"), Is.True);
                Assert.That(haveOutput(output, "pluginConfig=true"), Is.True);
            });
        }

        private ScriptManager createManager(bool trusted)
        {
            var manifest = new PluginManifest
            {
                Id = PluginManifest.SYSTEM_ID,
                Permissions = new PluginManifest.PluginPermissions { Trusted = trusted },
            };

            var storage = new StorageService(new FileStore(fixture.DataRoot));
            var toolbarService = new ToolbarWidgetService(toolbar, PluginManifest.SYSTEM_ID, manifest.Permissions);
            var resources = new ResourceStore(new FileStore(resourceRoot));

            var services = new ApiServices(
                manifest.Permissions,
                new OsuGame(),
                null!,
                fixture.Output,
                storage,
                null,
                configService,
                new NotificationService(notificationOverlay),
                inputProvider,
                resources: resources);

            var context = new PluginContext(
                services,
                new PluginEventService(bus, manifest),
                new SchedulerService(),
                fixture.CreateLogger(PluginManifest.SYSTEM_ID),
                manifest,
                toolbar: toolbarService,
                configStorage: configRoot);

            context.CreateConfig<ContractSetting>(config =>
            {
                config.SetDefault(ContractSetting.Enabled, true);
                config.SetDefault(ContractSetting.Volume, 0.5f);
            });

            var manager = new ScriptManager(context);
            manager.AttachStorage(fixture.CreateScriptStorage());
            return manager;
        }

        private ScriptInstance run(string source, string name = "script-contract")
            => manager.Runner.Run(new ScriptDefinition(name, null, source));

        private bool logged(string text) => manager.Output.History.Any(o => o.Text == text);

        private bool hasOutput(OutputLevel level, string source, string text)
            => manager.Output.History.Any(o => o.Level == level && o.Source == source && o.Text == text);

        private static bool haveOutput(OutputLog output, string text) => output.History.Any(o => o.Text == text);

        private enum ContractSetting
        {
            [PluginConfigSection("General")]
            Enabled,

            [PluginConfigSection("General")]
            Volume,
        }

        private sealed class RecordingNotificationOverlay : INotificationOverlay
        {
            public List<Notification> Posted { get; } = new List<Notification>();

            public void Post(Notification notification) => Posted.Add(notification);

            public void Hide()
            {
            }

            public IBindable<int> UnreadCount { get; } = new Bindable<int>();

            public IEnumerable<Notification> AllNotifications => Posted;
        }
    }
}
