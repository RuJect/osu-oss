// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Reflection;
using Jint;
using Jint.Native;

namespace osu.Game.API.Scripting.Api
{
    /// <summary>
    /// Converts between script arguments/results and CLR values for <see cref="ScriptApiProvider"/>.
    /// </summary>
    public static class ScriptApiBinder
    {
        /// <summary>Converts raw script arguments to the parameter types expected by <paramref name="method"/>.</summary>
        public static object?[] ConvertArguments(MethodInfo method, JsValue[] args)
            => ConvertArguments(method, args, allowClrAccess: false);

        internal static object?[] ConvertArguments(MethodInfo method, JsValue[] args, bool allowClrAccess)
        {
            ParameterInfo[] parameters = method.GetParameters();
            object?[] converted = new object?[parameters.Length];

            for (int i = 0; i < parameters.Length; i++)
            {
                ParameterInfo parameter = parameters[i];

                // A JsValue[] parameter captures the raw argument array (callables, rest arguments, ...).
                if (parameter.ParameterType == typeof(JsValue[]))
                {
                    // The runtime may hand us the arguments as an object[] (array covariance), so reify
                    // a concrete JsValue[] to keep MethodInfo.Invoke's parameter binding happy.
                    JsValue[] values = new JsValue[args.Length];
                    for (int j = 0; j < args.Length; j++)
                        values[j] = args[j];

                    converted[i] = values;
                    continue;
                }

                JsValue value = i < args.Length ? args[i] : JsValue.Undefined;

                try
                {
                    converted[i] = ConvertArgument(value, parameter.ParameterType, allowClrAccess);
                }
                catch (ArgumentException e)
                {
                    throw new ArgumentException($"invalid argument '{parameter.Name}': {e.Message}", e);
                }
            }

            return converted;
        }

        /// <summary>Converts a single script argument to the given CLR <paramref name="type"/>.</summary>
        public static object? ConvertArgument(JsValue value, Type type)
            => ConvertArgument(value, type, allowClrAccess: false);

        internal static object? ConvertArgument(JsValue value, Type type, bool allowClrAccess)
        {
            if (type == typeof(JsValue))
                return value;

            if (type == typeof(string))
            {
                if (value.IsNull() || value.IsUndefined())
                    return null;

                if (value.IsString())
                    return value.AsString();

                throw new ArgumentException("expected a string");
            }

            if (type == typeof(bool))
            {
                if (value.IsBoolean())
                    return value.AsBoolean();

                throw new ArgumentException("expected a boolean");
            }

            if (type == typeof(double))
                return requireFiniteNumber(value);

            if (type == typeof(int))
            {
                double number = requireFiniteNumber(value);

                if (number < int.MinValue || number > int.MaxValue)
                    throw new ArgumentException("number is out of range for a 32-bit integer");

                return (int)number;
            }

            if (type == typeof(long))
            {
                double number = requireFiniteNumber(value);

                if (number < long.MinValue || number > long.MaxValue)
                    throw new ArgumentException("number is out of range for a 64-bit integer");

                return (long)number;
            }

            return ScriptValueConverter.ToSafeClrValue(value, allowClrAccess);
        }

        private static double requireFiniteNumber(JsValue value)
        {
            if (!value.IsNumber())
                throw new ArgumentException("expected a number");

            double number = value.AsNumber();

            if (!double.IsFinite(number))
                throw new ArgumentException("expected a finite number");

            return number;
        }

        /// <summary>Converts a CLR return value back into a <see cref="JsValue"/>.</summary>
        public static JsValue ConvertResult(Engine engine, Type returnType, object? result)
            => ConvertResult(engine, returnType, result, allowClrAccess: false);

        internal static JsValue ConvertResult(Engine engine, Type returnType, object? result, bool allowClrAccess)
        {
            if (returnType == typeof(void))
                return JsValue.Undefined;

            if (result is JsValue jsValue)
                return jsValue;

            if (result == null)
                return JsValue.Undefined;

            return ScriptValueConverter.ToJs(engine, result, allowClrAccess);
        }
    }
}
