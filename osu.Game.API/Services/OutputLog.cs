// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Logging;

namespace osu.Game.API.Services
{
    /// <summary>
    /// Accumulates the output history of every running script and plugin and raises an event for each
    /// appended line. Safe to call from any thread.
    /// </summary>
    public class OutputLog
    {
        private const int max_history = 5000;

        private static readonly Logger logger = Logger.GetLogger("scripts");

        private readonly List<OutputEntry> history = new List<OutputEntry>();
        private readonly object historyLock = new object();

        public event Action<OutputEntry>? OutputAppended;

        public IReadOnlyList<OutputEntry> History
        {
            get
            {
                lock (historyLock)
                    return history.ToArray();
            }
        }

        public void Log(OutputLevel level, string source, string text)
        {
            var entry = new OutputEntry(level, source, text);

            lock (historyLock)
            {
                history.Add(entry);

                while (history.Count > max_history)
                    history.RemoveAt(0);

                foreach (Action<OutputEntry> handler in OutputAppended?.GetInvocationList() ?? Array.Empty<Delegate>())
                {
                    try
                    {
                        handler(entry);
                    }
                    catch (Exception e)
                    {
                        logger.Add($"output subscriber failed: {e.Message}", LogLevel.Error);
                    }
                }

                logger.Add($"[{source}] {text}", level == OutputLevel.Error ? LogLevel.Error : LogLevel.Verbose);
            }
        }
    }
}
