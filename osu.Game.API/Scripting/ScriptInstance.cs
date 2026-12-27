// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Threading;
using Jint;
using Jint.Runtime.Modules;
using osu.Game.API.Services;

namespace osu.Game.API.Scripting
{
    /// <summary>
    /// A live, running script. Owns its own Jint <see cref="Engine"/> and callback scheduler.
    /// </summary>
    public class ScriptInstance
    {
        public ScriptDefinition Definition { get; }

        public ScriptExecutionState State { get; internal set; } = ScriptExecutionState.Running;

        public DateTimeOffset StartedAt { get; } = DateTimeOffset.Now;

        public string Name => Definition.Name;

        internal Engine Engine = null!;
        internal bool AllowClrAccess { get; set; }
        internal CancellationTokenSource Cancellation { get; } = new CancellationTokenSource();
        internal CancellationToken StopToken { get; }
        internal SchedulerService Scheduler { get; } = new SchedulerService();
        internal ModuleImportOperation? ModuleImport;

        private readonly List<Action> teardownActions = new List<Action>();

        private int executionDepth;
        private bool disposePending;
        private bool tornDown;

        internal int ToolbarButtonCount { get; set; }

        /// <summary>Invoked when a teardown action or engine cleanup throws. Set by <see cref="ScriptRunner"/>.</summary>
        internal Action<string, Exception>? CleanupError { get; set; }

        internal ScriptInstance(ScriptDefinition definition)
        {
            Definition = definition;
            StopToken = Cancellation.Token;
        }

        /// <summary>
        /// Registers an action invoked when the script is torn down (stopped, completed or failed).
        /// Used by API providers to release resources that live outside the script engine, such as overlays.
        /// </summary>
        internal void OnTearDown(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);

            if (tornDown)
            {
                runTeardownAction(action);
                return;
            }

            teardownActions.Add(action);
        }

        internal void ReportCleanupError(string resource, Exception exception) => CleanupError?.Invoke(resource, exception);

        /// <summary>
        /// Marks the start of a top-level entry into the script engine. Teardown requests made while
        /// script code is executing (for example a script stopping or a host shutting down from a
        /// callback) are deferred until the entry unwinds, so the engine is never disposed mid-execution.
        /// </summary>
        internal void EnterExecution()
        {
            // Each top-level entry gets a fresh time/statement budget. Jint arms its timeout constraint
            // only when ResetConstraints runs, and module evaluation/ProcessTasks bypass the host entry
            // path that normally performs that reset.
            if (executionDepth == 0 && Engine != null)
                Engine.Constraints.Reset();

            executionDepth++;
        }

        /// <summary>Marks the end of a top-level entry into the script engine.</summary>
        internal void ExitExecution()
        {
            if (executionDepth <= 0)
                return;

            executionDepth--;

            if (executionDepth == 0 && disposePending)
            {
                disposePending = false;
                disposeEngine();
            }
        }

        /// <summary>
        /// Cancels any pending execution and disposes the underlying JavaScript engine.
        /// Safe to call more than once.
        /// </summary>
        internal void TearDown()
        {
            if (tornDown)
                return;

            tornDown = true;

            Action[] actions = teardownActions.ToArray();
            teardownActions.Clear();

            foreach (Action action in actions)
                runTeardownAction(action);

            ModuleImport = null;

            try
            {
                Cancellation.Cancel();
            }
            catch (Exception e)
            {
                ReportCleanupError("cancellation", e);
            }

            Scheduler.Clear();

            if (executionDepth > 0)
            {
                disposePending = true;
                return;
            }

            disposeEngine();
        }

        private void runTeardownAction(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                ReportCleanupError("teardown action", e);
            }
        }

        private void disposeEngine()
        {
            Engine? engine = Engine;
            Engine = null!;

            try
            {
                engine?.Dispose();
            }
            catch (Exception e)
            {
                ReportCleanupError("engine", e);
            }

            try
            {
                Cancellation.Dispose();
            }
            catch (Exception e)
            {
                ReportCleanupError("cancellation token", e);
            }
        }
    }
}
