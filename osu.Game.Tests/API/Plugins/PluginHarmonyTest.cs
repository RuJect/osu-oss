// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using osu.Game.API.Plugins;
using osu.Game.Testing;

#pragma warning disable IDE1006 // Harmony patch methods must be named Prefix/Postfix/Transpiler/Finalizer.

namespace osu.Game.Tests.API.Plugins
{
    [TestFixture]
    [NonParallelizable]
    public class PluginHarmonyTest
    {
        private TemporarySpecialStorage logsStorage = null!;
        private string logsRoot = null!;
        private PluginLogger logger = null!;

        [SetUp]
        public void SetUp()
        {
            logsStorage = new TemporarySpecialStorage("plugin-harmony-logs");
            logsRoot = logsStorage.GetFullPath(string.Empty);
            logger = new PluginLogger("test", logsStorage);
        }

        [TearDown]
        public void TearDown()
        {
            logsStorage.Dispose();
        }

        [Test]
        public void TestApplyAndUnapplyPatch()
        {
            using var harmony = createHarmony();

            ClassicAssert.AreEqual("original", HarmonyTestTarget.Echo("original"));

            harmony.Apply(new[] { typeof(EchoPostfixPatch) });

            ClassicAssert.AreEqual("original patched", HarmonyTestTarget.Echo("original"));
            ClassicAssert.AreEqual(1, harmony.AppliedPatchClasses.Count);
            ClassicAssert.AreEqual(typeof(EchoPostfixPatch), harmony.AppliedPatchClasses[0]);

            harmony.Unapply();

            ClassicAssert.AreEqual("original", HarmonyTestTarget.Echo("original"));
            ClassicAssert.IsEmpty(harmony.AppliedPatchClasses);
        }

        [Test]
        public void TestUnapplyIsIdempotent()
        {
            using var harmony = createHarmony();
            harmony.Apply(new[] { typeof(EchoPostfixPatch) });

            harmony.Unapply();
            harmony.Unapply();

            ClassicAssert.AreEqual("original", HarmonyTestTarget.Echo("original"));
        }

        [Test]
        public void TestMissingPermissionIsRejected()
        {
            using var harmony = new PluginHarmony(createManifest(new PluginManifest.PluginPermissions()), logger);

            var exception = Assert.Throws<PluginHarmonyException>(() => harmony.Apply(new[] { typeof(EchoPostfixPatch) }));

            StringAssert.Contains("harmony", exception!.Message);
            ClassicAssert.AreEqual("original", HarmonyTestTarget.Echo("original"));
        }

        [Test]
        public void TestPermissionSnapshotIsNotAffectedByManifestMutation()
        {
            var permissions = new PluginManifest.PluginPermissions();
            using var harmony = new PluginHarmony(createManifest(permissions), logger);

            permissions.Harmony = true;

            Assert.Throws<PluginHarmonyException>(() => harmony.Apply(new[] { typeof(EchoPostfixPatch) }));
            ClassicAssert.AreEqual("original", HarmonyTestTarget.Echo("original"));
        }

        [Test]
        public void TestPatchWithoutWrapSafeIsRejected()
        {
            using var harmony = createHarmony();

            var exception = Assert.Throws<PluginHarmonyException>(() => harmony.Apply(new[] { typeof(UnsafePostfixPatch) }));

            StringAssert.Contains("HarmonyWrapSafe", exception!.Message);
            ClassicAssert.AreEqual("original", HarmonyTestTarget.Echo("original"));
        }

        [Test]
        public void TestMethodLevelWrapSafeIsAccepted()
        {
            using var harmony = createHarmony();

            harmony.Apply(new[] { typeof(MethodWrappedPostfixPatch) });

            ClassicAssert.AreEqual("original patched", HarmonyTestTarget.Echo("original"));
        }

        [Test]
        public void TestTranspilerDoesNotRequireWrapSafe()
        {
            using var harmony = createHarmony();

            harmony.Apply(new[] { typeof(NoOpTranspilerPatch) });

            ClassicAssert.AreEqual("original", HarmonyTestTarget.Echo("original"));
        }

        [Test]
        public void TestThrowingPatchIsIsolatedAndLogged()
        {
            using var harmony = createHarmony();
            harmony.Apply(new[] { typeof(ThrowingPostfixPatch) });

            string? result = null;

            Assert.DoesNotThrow(() => result = HarmonyTestTarget.Echo("original"));

            ClassicAssert.AreEqual("original", result);

            string log = File.ReadAllText(Path.Combine(logsRoot, "plugin.log"));
            StringAssert.Contains("Harmony patch", log);
            StringAssert.Contains("patch boom", log);
        }

        [Test]
        public void TestApplyFailureRollsBackPreviouslyAppliedClasses()
        {
            using var harmony = createHarmony();

            var exception = Assert.Throws<PluginHarmonyException>(() => harmony.Apply(new[]
            {
                typeof(EchoPostfixPatch),
                typeof(MissingTargetPatch),
            }));

            StringAssert.Contains("MissingTargetPatch", exception!.Message);
            ClassicAssert.AreEqual("original", HarmonyTestTarget.Echo("original"));
            ClassicAssert.IsEmpty(harmony.AppliedPatchClasses);
        }

        [Test]
        public void TestClassesWithoutPatchMethodsAreRejected()
        {
            using var harmony = createHarmony();

            Assert.Throws<PluginHarmonyException>(() => harmony.Apply(new[] { typeof(NotAPatchPatch) }));
        }

        [Test]
        public void TestTwoPluginInstancesPatchSameTargetIndependently()
        {
            var firstLogger = new PluginLogger("first", logsStorage);
            var secondLogger = new PluginLogger("second", logsStorage);

            using var first = new PluginHarmony(createManifest(new PluginManifest.PluginPermissions { Harmony = true }, "first"), firstLogger);
            using var second = new PluginHarmony(createManifest(new PluginManifest.PluginPermissions { Harmony = true }, "second"), secondLogger);

            first.Apply(new[] { typeof(FirstPostfixPatch) });
            second.Apply(new[] { typeof(SecondPostfixPatch) });

            ClassicAssert.AreEqual("original first second", HarmonyTestTarget.Echo("original"));

            second.Unapply();

            ClassicAssert.AreEqual("original first", HarmonyTestTarget.Echo("original"));

            first.Unapply();

            ClassicAssert.AreEqual("original", HarmonyTestTarget.Echo("original"));
        }

        [Test]
        public void TestApplyTwiceIsRejected()
        {
            using var harmony = createHarmony();
            harmony.Apply(new[] { typeof(EchoPostfixPatch) });

            Assert.Throws<InvalidOperationException>(() => harmony.Apply(new[] { typeof(FirstPostfixPatch) }));
        }

        private PluginHarmony createHarmony()
            => new PluginHarmony(createManifest(new PluginManifest.PluginPermissions { Harmony = true }), logger);

        private static PluginManifest createManifest(PluginManifest.PluginPermissions permissions, string id = "test")
            => new PluginManifest
            {
                Id = id,
                Version = "1.0.0",
                Permissions = permissions,
            };

        private static class HarmonyTestTarget
        {
            public static string Echo(string value) => value;
        }

        [HarmonyPatch(typeof(HarmonyTestTarget), nameof(HarmonyTestTarget.Echo))]
        [HarmonyWrapSafe]
        private static class EchoPostfixPatch
        {
            private static void Postfix(ref string __result) => __result += " patched";
        }

        [HarmonyPatch(typeof(HarmonyTestTarget), nameof(HarmonyTestTarget.Echo))]
        private static class UnsafePostfixPatch
        {
            private static void Postfix(ref string __result) => __result += " unsafe";
        }

        [HarmonyPatch(typeof(HarmonyTestTarget), nameof(HarmonyTestTarget.Echo))]
        private static class MethodWrappedPostfixPatch
        {
            [HarmonyWrapSafe]
            private static void Postfix(ref string __result) => __result += " patched";
        }

        [HarmonyPatch(typeof(HarmonyTestTarget), nameof(HarmonyTestTarget.Echo))]
        [HarmonyWrapSafe]
        private static class ThrowingPostfixPatch
        {
            private static void Postfix() => throw new InvalidOperationException("patch boom");
        }

        [HarmonyPatch(typeof(HarmonyTestTarget), "MissingMethod")]
        [HarmonyWrapSafe]
        private static class MissingTargetPatch
        {
            private static void Postfix()
            {
            }
        }

        [HarmonyPatch(typeof(HarmonyTestTarget), nameof(HarmonyTestTarget.Echo))]
        private static class NoOpTranspilerPatch
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => instructions;
        }

        private static class NotAPatchPatch
        {
        }

        [HarmonyPatch(typeof(HarmonyTestTarget), nameof(HarmonyTestTarget.Echo))]
        [HarmonyWrapSafe]
        private static class FirstPostfixPatch
        {
            private static void Postfix(ref string __result) => __result += " first";
        }

        [HarmonyPatch(typeof(HarmonyTestTarget), nameof(HarmonyTestTarget.Echo))]
        [HarmonyWrapSafe]
        private static class SecondPostfixPatch
        {
            private static void Postfix(ref string __result) => __result += " second";
        }
    }
}
