// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using osu.Framework.Graphics.Shaders;
using osu.Framework.IO.Stores;
using Veldrid.SPIRV;

namespace osu.Game.Rulesets.Osu.Tests
{
    [TestFixture]
    public class GameplayCameraShaderTest
    {
        [TestCase(CrossCompileTarget.GLSL)]
        [TestCase(CrossCompileTarget.ESSL)]
        [TestCase(CrossCompileTarget.HLSL)]
        [TestCase(CrossCompileTarget.MSL)]
        public void TestOfflineCompilation(CrossCompileTarget target)
        {
            using var framework =
                new NamespacedResourceStore<byte[]>(new DllResourceStore(typeof(Framework.Game).Assembly),
                    "Resources/Shaders");
            using var ruleset = new NamespacedResourceStore<byte[]>(new DllResourceStore(typeof(OsuGameBase).Assembly), "Resources/Shaders");

            string expand(string name)
            {
                byte[] bytes = ruleset.Get(name) ?? framework.Get(name) ??
                    throw new InvalidOperationException($"Missing shader include: {name}");
                string text = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
                return Regex.Replace(text, "^\\s*#include \\\"([^\\\"]+)\\\"", m => expand(m.Groups[1].Value) + "\n",
                    RegexOptions.Multiline);
            }

            string prepare(string name)
            {
                // Match framework's global include and descriptor-set relocation without opening a graphics device.
                string text = "#version 450\n" + expand("Internal/sh_GlobalUniforms.h") + "\n" + expand(name);
                var sets = new Regex(@"set\s*=\s*(-?\d+)");
                int minimum = sets.Matches(text).Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture))
                                  .Min();
                return sets.Replace(text,
                    m => $"set = {int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) - minimum}");
            }

            var compiled = new ShaderCompilationStore().CompileVertexFragment(prepare("sh_Texture2D.vs"),
                prepare("sh_GameplayCamera.fs"), target);
            Assert.That(compiled.VertexBytes, Is.Not.Empty);
            Assert.That(compiled.FragmentBytes, Is.Not.Empty);
        }
    }
}
