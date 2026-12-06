// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shaders;
using osu.Framework.IO.Stores;

namespace osu.Game.Rulesets.UI.Camera
{
    /// <summary>
    /// Owns the camera shader independently of the shader store inherited by the ruleset's loader.
    /// </summary>
    internal sealed class GameplayCameraShaderManager : ShaderManager
    {
        private readonly ShaderManager parent;

        public GameplayCameraShaderManager(IRenderer renderer, ShaderManager parent)
            : base(renderer, new NamespacedResourceStore<byte[]>(new DllResourceStore(typeof(GameplayCameraShaderManager).Assembly), "Resources/Shaders"))
        {
            this.parent = parent;
        }

        public override IShader? GetCachedShader(string vertex, string fragment) => base.GetCachedShader(vertex, fragment) ?? parent.GetCachedShader(vertex, fragment);

        public override IShaderPart? GetCachedShaderPart(string name) => base.GetCachedShaderPart(name) ?? parent.GetCachedShaderPart(name);

        public override byte[]? GetRawData(string fileName) => base.GetRawData(fileName) ?? parent.GetRawData(fileName);
    }
}
