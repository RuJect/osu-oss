// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using Microsoft.AspNetCore.Http.Connections.Client;
using NUnit.Framework;
using osu.Framework.IO.Network;
using osu.Game.Auth.Signing;
using osu.Game.Configuration;
using osu.Game.Online;
using osu.Game.Online.API;

namespace osu.Game.Auth.Tests
{
    [TestFixture]
    public class AuthLoaderTest
    {
        private sealed class FakeSigner : IAuthSigner
        {
            public int DisposeCalls;

            public void Dispose() => DisposeCalls++;
        }

        [Test]
        public void TestOffLeavesSigningDelegatesUntouched()
        {
            Action<WebRequest> previousApiSign = APIRequest.Sign;
            Action<HttpConnectionOptions> previousHubSign = HubClientConnector.Sign;

            using (new AuthLoader(AuthMode.Off, null!, null!))
            {
                Assert.That(APIRequest.Sign, Is.SameAs(previousApiSign));
                Assert.That(HubClientConnector.Sign, Is.SameAs(previousHubSign));
            }

            Assert.That(APIRequest.Sign, Is.SameAs(previousApiSign));
            Assert.That(HubClientConnector.Sign, Is.SameAs(previousHubSign));
        }

        [Test]
        public void TestOffDoesNotCreateSigner()
        {
            int factoryCalls = 0;

            using var loader = new AuthLoader(AuthMode.Off, _ =>
            {
                factoryCalls++;
                return new FakeSigner();
            });

            Assert.That(factoryCalls, Is.Zero);
        }

        [TestCase(AuthMode.Android)]
        [TestCase(AuthMode.Redirect)]
        public void TestProviderModeCreatesAndDisposesSigner(AuthMode mode)
        {
            var signer = new FakeSigner();
            AuthMode requested = (AuthMode)(-1);

            using (new AuthLoader(mode, requestedMode =>
                   {
                       requested = requestedMode;
                       return signer;
                   }))
            {
                Assert.That(requested, Is.EqualTo(mode));
                Assert.That(signer.DisposeCalls, Is.Zero);
            }

            Assert.That(signer.DisposeCalls, Is.EqualTo(1));
        }

        [Test]
        public void TestInvalidModeThrowsWithoutCreatingSigner()
        {
            int factoryCalls = 0;

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new AuthLoader((AuthMode)99, _ =>
                {
                    factoryCalls++;
                    return new FakeSigner();
                }));

            Assert.That(factoryCalls, Is.Zero);
        }
    }
}
