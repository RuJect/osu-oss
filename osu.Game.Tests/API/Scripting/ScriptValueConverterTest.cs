// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Jint;
using Jint.Native;
using NUnit.Framework;
using osu.Game.API.Scripting.Api;

namespace osu.Game.Tests.API.Scripting
{
    [TestFixture]
    public class ScriptValueConverterTest
    {
        private Engine engine = null!;

        [SetUp]
        public void SetUp()
        {
            engine = new Engine();
        }

        [Test]
        public void TestClrObjectsAndTypesAreSuppressedWithoutClrAccess()
        {
            Assert.Multiple(() =>
            {
                Assert.That(ScriptValueConverter.ToJs(engine, new SecretObject(), allowClrAccess: false).IsUndefined(), Is.True);
                Assert.That(ScriptValueConverter.ToJs(engine, typeof(string), allowClrAccess: false).IsUndefined(), Is.True);
                Assert.That(ScriptValueConverter.ToJs(engine, new SecretObject(), allowClrAccess: true).IsUndefined(), Is.False);
                Assert.That(ScriptValueConverter.ToJs(engine, typeof(string), allowClrAccess: true).IsUndefined(), Is.False);
            });
        }

        [Test]
        public void TestNullHandlingIsExplicit()
        {
            Assert.Multiple(() =>
            {
                Assert.That(ScriptValueConverter.ToJs(engine, null, allowClrAccess: false).IsUndefined(), Is.True);
                Assert.That(ScriptValueConverter.ToJs(engine, null, allowClrAccess: false, nullAsUndefined: false).IsNull(), Is.True);
            });
        }

        [Test]
        public void TestSafeValuesAreConverted()
        {
            JsValue enumValue = ScriptValueConverter.ToJs(engine, DayOfWeek.Monday, allowClrAccess: false);
            JsValue bytes = ScriptValueConverter.ToJs(engine, new byte[] { 1, 2, 3 }, allowClrAccess: false);

            Assert.Multiple(() =>
            {
                Assert.That(enumValue.IsString(), Is.True);
                Assert.That(enumValue.AsString(), Is.EqualTo("Monday"));
                Assert.That(bytes.IsArray(), Is.True);
                Assert.That(bytes.AsArray().Length, Is.EqualTo(3));
                Assert.That(bytes.AsArray().Get("2").AsNumber(), Is.EqualTo(3));
            });
        }

        [Test]
        public void TestNestedCollectionsAreConvertedAndCyclesTerminated()
        {
            var list = new List<object?>();
            list.Add(list);

            var dictionary = new Dictionary<string, object?>
            {
                ["secret"] = new SecretObject(),
                ["items"] = new object?[] { 1, new SecretObject(), "x" },
                ["type"] = typeof(string),
            };

            JsValue listValue = ScriptValueConverter.ToJs(engine, list, allowClrAccess: false);
            JsValue dictionaryValue = ScriptValueConverter.ToJs(engine, dictionary, allowClrAccess: false);

            Assert.Multiple(() =>
            {
                Assert.That(listValue.IsArray(), Is.True);
                Assert.That(listValue.AsArray().Length, Is.EqualTo(1));
                Assert.That(listValue.AsArray().Get("0").IsUndefined(), Is.True);
                Assert.That(dictionaryValue.IsObject(), Is.True);
                Assert.That(dictionaryValue.AsObject().Get("secret").IsUndefined(), Is.True);
                Assert.That(dictionaryValue.AsObject().Get("type").IsUndefined(), Is.True);
                Assert.That(dictionaryValue.AsObject().Get("items").IsArray(), Is.True);
                Assert.That(dictionaryValue.AsObject().Get("items").AsArray().Get("0").AsNumber(), Is.EqualTo(1));
                Assert.That(dictionaryValue.AsObject().Get("items").AsArray().Get("1").IsUndefined(), Is.True);
                Assert.That(dictionaryValue.AsObject().Get("items").AsArray().Get("2").AsString(), Is.EqualTo("x"));
            });
        }

        [Test]
        public void TestNestedDepthAndItemLimitsAreEnforced()
        {
            object? nested = "leaf";

            for (int i = 0; i < 20; i++)
                nested = new object?[] { nested };

            JsValue depthValue = ScriptValueConverter.ToJs(engine, nested, allowClrAccess: false);

            JsValue cursor = depthValue;
            int traversed = 0;

            while (cursor.IsArray())
            {
                cursor = cursor.AsArray().Get("0");
                traversed++;
            }

            Assert.That(traversed, Is.LessThanOrEqualTo(20));
            Assert.That(cursor.IsUndefined(), Is.True);

            var many = new List<int>(10_005);

            for (int i = 0; i < 10_005; i++)
                many.Add(i);

            JsValue manyValue = ScriptValueConverter.ToJs(engine, many, allowClrAccess: false);
            Assert.That(manyValue.AsArray().Length, Is.EqualTo(10_000));
        }

        [Test]
        public void TestToSafeClrValueSkipsCallablesAndAccessors()
        {
            JsValue value = engine.Evaluate(@"
                (() => {
                    const o = { a: 1, arr: [2, function() {}], nested: { b: 'x' }, fn: () => 1 };
                    Object.defineProperty(o, 'boom', {
                        enumerable: true,
                        get() { throw new Error('getter must not run'); }
                    });
                    return o;
                })()
            ");

            var result = ScriptValueConverter.ToSafeClrValue(value, allowClrAccess: false) as Dictionary<string, object?>;

            Assert.That(result, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(result!.ContainsKey("boom"), Is.False);
                Assert.That(result.ContainsKey("fn"), Is.False);
                Assert.That(result["a"], Is.EqualTo(1d));
                Assert.That(result["nested"], Is.InstanceOf<Dictionary<string, object?>>());
                Assert.That(((Dictionary<string, object?>)(result["nested"]!))["b"], Is.EqualTo("x"));
                Assert.That(result["arr"], Is.InstanceOf<object?[]>());
                Assert.That(((object?[])result["arr"]!)[0], Is.EqualTo(2d));
                Assert.That(((object?[])result["arr"]!)[1], Is.Null);
            });
        }

        [Test]
        public void TestToSafeClrValueBoundsDepth()
        {
            JsValue value = engine.Evaluate(@"
                (() => {
                    let o = 'leaf';
                    for (let i = 0; i < 20; i++)
                        o = [o];
                    return o;
                })()
            ");

            object? result = ScriptValueConverter.ToSafeClrValue(value, allowClrAccess: false);
            int depth = 0;

            while (result is object?[] array && array.Length > 0)
            {
                result = array[0];
                depth++;
            }

            Assert.That(depth, Is.LessThanOrEqualTo(20));
            Assert.That(result, Is.Null);
        }

        [Test]
        public void TestPublicBinderIsSafeByDefault()
        {
            JsValue jsObject = engine.Evaluate("({ a: 1 })");

            Assert.Multiple(() =>
            {
                Assert.That(ScriptApiBinder.ConvertResult(engine, typeof(object), new SecretObject()).IsUndefined(), Is.True);
                Assert.That(ScriptApiBinder.ConvertArgument(jsObject, typeof(object)), Is.InstanceOf<Dictionary<string, object?>>());
            });
        }

        [Test]
        public void TestTasksArePreservedForTaskInterop()
        {
            JsValue value = ScriptValueConverter.ToJs(engine, Task.CompletedTask, allowClrAccess: false);

            Assert.That(value.IsUndefined(), Is.False);
            Assert.That(value.IsNull(), Is.False);
        }

        [Test]
        public void TestNonGenericEnumerableIsConverted()
        {
            JsValue value = ScriptValueConverter.ToJs(engine, new NonGenericCollection(new object?[] { 1, new SecretObject(), null }), allowClrAccess: false);

            Assert.That(value.IsArray(), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(value.AsArray().Get("0").AsNumber(), Is.EqualTo(1));
                Assert.That(value.AsArray().Get("1").IsUndefined(), Is.True);
                Assert.That(value.AsArray().Get("2").IsNull(), Is.True);
            });
        }

        private sealed class SecretObject
        {
            public string Secret { get; } = "secret";
        }

        private sealed class NonGenericCollection : IEnumerable
        {
            private readonly object?[] items;

            public NonGenericCollection(object?[] items)
            {
                this.items = items;
            }

            public IEnumerator GetEnumerator() => items.GetEnumerator();
        }
    }
}
