// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

namespace osu.Game.Online.API
{
    /// <summary>
    /// An API request targeting the <c>private</c> route of a g0v0-compatible server.
    /// </summary>
    public abstract class PrivateAPIRequest : APIRequest
    {
        protected override string Route => @"private";
    }

    /// <summary>
    /// An API request with a well-defined response type, targeting the <c>private</c> route.
    /// </summary>
    /// <typeparam name="T">Type of the response (used for deserialisation).</typeparam>
    public abstract class PrivateAPIRequest<T> : APIRequest<T> where T : class
    {
        protected override string Route => @"private";
    }

    /// <summary>
    /// A download request targeting the <c>private</c> route.
    /// </summary>
    public abstract class PrivateAPIDownloadRequest : APIDownloadRequest
    {
        protected override string Route => @"private";
    }
}
