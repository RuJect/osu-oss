// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using NUnit.Framework;
using osu.Game.Auth.Redirect;
using osu.Game.Auth.Redirect.Isolation;

namespace osu.Game.Auth.Tests.Redirect
{
    [TestFixture]
    public class TransplantSignerTest
    {
        private sealed class FakeIsolation : IIsolationController, IDisposable
        {
            public Exception? StartException;
            public int StartCalls;
            public bool Disposed;

            public IDisposable? Start(IsolationOptions options)
            {
                StartCalls++;

                if (StartException != null)
                    throw StartException;

                return this;
            }

            public void Dispose() => Disposed = true;
        }

        [Test]
        public void TestIsolationStartsBeforePathResolution()
        {
            var isolation = new FakeIsolation { StartException = new IsolationException("isolation failed") };
            int envCalls = 0;

            IsolationException? exception = Assert.Throws<IsolationException>(() =>
                new TransplantSigner(
                    null!,
                    null!,
                    "/auth",
                    isolation,
                    name =>
                    {
                        envCalls++;
                        return null;
                    },
                    _ => false,
                    _ => { }));

            Assert.That(exception!.Message, Is.EqualTo("isolation failed"));
            Assert.That(isolation.StartCalls, Is.EqualTo(1));
            Assert.That(envCalls, Is.Zero);
        }

        [Test]
        public void TestMissingModuleDisposesIsolation()
        {
            var isolation = new FakeIsolation();

            Assert.Throws<FileNotFoundException>(() =>
                new TransplantSigner(
                    null!,
                    null!,
                    "/auth",
                    isolation,
                    _ => null,
                    _ => false,
                    _ => { }));

            Assert.That(isolation.StartCalls, Is.EqualTo(1));
            Assert.That(isolation.Disposed, Is.True);
        }

        [Test]
        public void TestMissingOverrideModuleDisposesIsolation()
        {
            var isolation = new FakeIsolation();

            FileNotFoundException? exception = Assert.Throws<FileNotFoundException>(() =>
                new TransplantSigner(
                    null!,
                    null!,
                    "/auth",
                    isolation,
                    name => name == "OSU_AUTH_TRANSPLANT" ? "/override/missing.dll" : null,
                    File.Exists,
                    _ => { }));

            Assert.That(exception!.FileName, Is.EqualTo(Path.GetFullPath("/override/missing.dll")));
            Assert.That(isolation.Disposed, Is.True);
        }

        [Test]
        public void TestInvalidModuleDisposesIsolation()
        {
            string path = Path.GetTempFileName();

            try
            {
                File.WriteAllText(path, "not an assembly");
                var isolation = new FakeIsolation();

                Assert.Catch<Exception>(() =>
                    new TransplantSigner(
                        null!,
                        null!,
                        "/auth",
                        isolation,
                        name => name == "OSU_AUTH_TRANSPLANT" ? path : null,
                        File.Exists,
                        _ => { }));

                Assert.That(isolation.Disposed, Is.True);
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
