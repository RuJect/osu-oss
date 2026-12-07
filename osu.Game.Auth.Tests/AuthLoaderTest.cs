// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Net.Http;
using Microsoft.AspNetCore.Http.Connections.Client;
using NUnit.Framework;
using osu.Framework.IO.Network;
using osu.Game.Configuration;
using osu.Game.Online;
using osu.Game.Online.API;

namespace osu.Game.Auth.Tests
{
    [TestFixture]
    public class AuthLoaderTest
    {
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
    }
}
