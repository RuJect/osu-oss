// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using Jint.Runtime;

namespace osu.Game.API.Scripting
{
    /// <summary>
    /// Turns engine and script exceptions into concise, user-facing diagnostics. Only the script-facing
    /// message, JS location and JS stack trace are included; host CLR stack traces and paths are not exposed.
    /// </summary>
    internal static class ScriptErrorFormatter
    {
        /// <summary>
        /// Whether <paramref name="exception"/> is an engine control signal (limit, timeout, cancellation)
        /// rather than an ordinary host error. These must stop execution promptly and must never be
        /// converted into catchable JavaScript errors or logged as recoverable API failures.
        /// </summary>
        public static bool IsControlException(Exception exception)
            => exception is TimeoutException
               or StatementsCountOverflowException
               or ExecutionCanceledException
               or MemoryLimitExceededException
               or RecursionDepthOverflowException
               or OperationCanceledException;

        public static string Format(Exception exception)
        {
            switch (exception)
            {
                case TimeoutException:
                    return "execution timeout: the script exceeded the time limit for a single execution step";

                case StatementsCountOverflowException:
                    return "execution limit: the script exceeded the statement limit for a single execution step";

                case MemoryLimitExceededException:
                    return $"execution limit: {exception.Message}";

                case RecursionDepthOverflowException:
                    return $"execution limit: {exception.Message}";

                case ExecutionCanceledException:
                case OperationCanceledException:
                    return "execution canceled";

                case JavaScriptException javaScriptException:
                    return formatJavaScriptException(javaScriptException);

                case PromiseRejectedException:
                    return $"load error: {exception.Message}";

                default:
                    return $"script error: {exception.Message}";
            }
        }

        private static string formatJavaScriptException(JavaScriptException exception)
        {
            var location = exception.Location;
            string position = location.Start.Line > 0
                ? $"line {location.Start.Line}, column {location.Start.Column + 1}"
                : "unknown location";

            string result = $"runtime error: {exception.Message} ({position})";

            if (!string.IsNullOrWhiteSpace(exception.JavaScriptStackTrace))
                result += Environment.NewLine + exception.JavaScriptStackTrace.TrimEnd();

            return result;
        }
    }
}
