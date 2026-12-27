// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Jint;
using Jint.Native;

namespace osu.Game.API.Scripting.Api
{
    /// <summary>
    /// Converts values across the script/CLR boundary. Engines without CLR access only ever receive
    /// primitives, arrays and plain objects; arbitrary CLR objects are suppressed instead of being wrapped.
    /// </summary>
    internal static class ScriptValueConverter
    {
        private const int max_depth = 16;
        private const int max_collection_items = 10_000;

        public static JsValue ToJs(Engine engine, object? value, bool allowClrAccess, bool nullAsUndefined = true)
        {
            if (value is JsValue jsValue)
                return jsValue;

            if (value == null)
                return nullAsUndefined ? JsValue.Undefined : JsValue.Null;

            // Awaitable API methods return Tasks. Jint's TaskInterop turns these into JS promises.
            if (value is System.Threading.Tasks.Task task)
                return JsValue.FromObject(engine, task);

            return convertToJs(engine, value, allowClrAccess, new HashSet<object>(ReferenceEqualityComparer.Instance), 0);
        }

        public static object? ToSafeClrValue(JsValue value, bool allowClrAccess = false)
        {
            if (allowClrAccess)
            {
                try
                {
                    return value.ToObject();
                }
                catch
                {
                    return null;
                }
            }

            return toSafeClrValue(value, new HashSet<object>(ReferenceEqualityComparer.Instance), 0);
        }

        private static JsValue convertToJs(Engine engine, object value, bool allowClrAccess, HashSet<object> visited, int depth)
        {
            if (depth > max_depth)
                return JsValue.Undefined;

            switch (value)
            {
                case string text:
                    return JsValue.FromObject(engine, text);

                case char character:
                    return JsValue.FromObject(engine, character.ToString());

                case bool boolean:
                    return JsValue.FromObject(engine, boolean);

                case sbyte number:
                    return JsValue.FromObject(engine, (double)number);

                case byte number:
                    return JsValue.FromObject(engine, (double)number);

                case short number:
                    return JsValue.FromObject(engine, (double)number);

                case ushort number:
                    return JsValue.FromObject(engine, (double)number);

                case int number:
                    return JsValue.FromObject(engine, (double)number);

                case uint number:
                    return JsValue.FromObject(engine, (double)number);

                case long number:
                    return JsValue.FromObject(engine, (double)number);

                case ulong number:
                    return JsValue.FromObject(engine, (double)number);

                case float number:
                    return JsValue.FromObject(engine, (double)number);

                case double number:
                    return JsValue.FromObject(engine, number);

                case decimal number:
                    return JsValue.FromObject(engine, (double)number);

                case Enum enumeration:
                    return JsValue.FromObject(engine, enumeration.ToString());

                case Type type:
                    return allowClrAccess ? JsValue.FromObject(engine, type) : JsValue.Undefined;

                case byte[] bytes:
                {
                    int length = Math.Min(bytes.Length, max_collection_items);
                    JsValue[] values = new JsValue[length];

                    for (int i = 0; i < length; i++)
                        values[i] = JsValue.FromObject(engine, (double)bytes[i]);

                    return new JsArray(engine, values);
                }

                case IDictionary dictionary:
                {
                    if (!visited.Add(value))
                        return JsValue.Undefined;

                    try
                    {
                        var result = new JsObject(engine);
                        int count = 0;

                        foreach (DictionaryEntry entry in dictionary)
                        {
                            if (count++ >= max_collection_items)
                                break;

                            string? key = entry.Key?.ToString();

                            if (key == null)
                                continue;

                            result.Set(key, entry.Value == null
                                ? JsValue.Null
                                : convertToJs(engine, entry.Value, allowClrAccess, visited, depth + 1));
                        }

                        return result;
                    }
                    finally
                    {
                        visited.Remove(value);
                    }
                }

                case IEnumerable enumerable:
                {
                    if (!visited.Add(value))
                        return JsValue.Undefined;

                    try
                    {
                        var values = new List<JsValue>();

                        foreach (object? item in enumerable)
                        {
                            if (values.Count >= max_collection_items)
                                break;

                            values.Add(item == null ? JsValue.Null : convertToJs(engine, item, allowClrAccess, visited, depth + 1));
                        }

                        return new JsArray(engine, values.ToArray());
                    }
                    finally
                    {
                        visited.Remove(value);
                    }
                }

                default:
                    // Never wrap an arbitrary CLR object for a script without CLR access.
                    return allowClrAccess ? JsValue.FromObject(engine, value) : JsValue.Undefined;
            }
        }

        private static object? toSafeClrValue(JsValue value, HashSet<object> visited, int depth)
        {
            if (depth > max_depth)
                return null;

            if (value.IsNull() || value.IsUndefined())
                return null;

            if (value.IsString())
                return value.AsString();

            if (value.IsBoolean())
                return value.AsBoolean();

            if (value.IsNumber())
                return value.AsNumber();

            if (value.IsDate())
                return value.AsDate().ToDateTime().ToString("O", CultureInfo.InvariantCulture);

            if (value.IsArray())
            {
                var instance = value.AsObject();

                if (!visited.Add(instance))
                    return null;

                try
                {
                    JsArray array = value.AsArray();
                    int length = (int)Math.Min(array.Length, max_collection_items);
                    object?[] result = new object?[length];

                    for (int i = 0; i < length; i++)
                    {
                        JsValue item = array.Get(i.ToString());

                        if (item.IsCallable())
                            continue;

                        result[i] = toSafeClrValue(item, visited, depth + 1);
                    }

                    return result;
                }
                finally
                {
                    visited.Remove(instance);
                }
            }

            if (value.IsObject())
            {
                var instance = value.AsObject();

                if (!visited.Add(instance))
                    return null;

                try
                {
                    var result = new Dictionary<string, object?>();
                    int count = 0;

                    foreach ((JsValue key, Jint.Runtime.Descriptors.PropertyDescriptor descriptor) in instance.GetOwnProperties())
                    {
                        if (count++ >= max_collection_items)
                            break;

                        if (!key.IsString() || descriptor.IsAccessorDescriptor())
                            continue;

                        JsValue propertyValue = descriptor.Value;

                        if (propertyValue.IsNull() || propertyValue.IsUndefined() || propertyValue.IsCallable())
                            continue;

                        result[key.AsString()] = toSafeClrValue(propertyValue, visited, depth + 1);
                    }

                    return result;
                }
                finally
                {
                    visited.Remove(instance);
                }
            }

            return null;
        }
    }
}
