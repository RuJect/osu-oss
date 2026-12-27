// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using Jint.Native;
using osu.Game.Events;
using osu.Game.API.Events;
using osu.Game.API.Plugins;

namespace osu.Game.API.Scripting
{
    /// <summary>
    /// Adapter that exposes the shared event bus (through the plugin's <see cref="PluginEventService"/>) to
    /// scripts as string-named subscriptions.
    /// Well-known names map to typed events published on the bus; unknown names resolve to custom
    /// <see cref="ScriptEvent"/>s emitted via <c>osu.emit</c>.
    /// </summary>
    public class ScriptEventBus
    {
        private static readonly Dictionary<string, EventMapping> mappings = new Dictionary<string, EventMapping>
        {
            ["screen"] = new EventMapping(typeof(ScreenChangedEvent), e => new object?[] { ((ScreenChangedEvent)e).Name }),
            ["scriptStarted"] = new EventMapping(typeof(ScriptStartedEvent), e => new object?[] { ((ScriptStartedEvent)e).Name }),
            ["scriptStopped"] = new EventMapping(typeof(ScriptStoppedEvent), e => new object?[] { ((ScriptStoppedEvent)e).Name }),
            ["scriptError"] = new EventMapping(typeof(ScriptErrorEvent), e => new object?[] { ((ScriptErrorEvent)e).Name, ((ScriptErrorEvent)e).Message }),
            ["beatmapSelected"] = new EventMapping(typeof(BeatmapSelectedEvent), e => new object?[] { ((BeatmapSelectedEvent)e).Beatmap }),
            ["selectedModsChanged"] = new EventMapping(typeof(SelectedModsChangedEvent), e => new object?[] { ((SelectedModsChangedEvent)e).Mods }),
            ["rulesetChanged"] = new EventMapping(typeof(RulesetChangedEvent), e => new object?[] { ((RulesetChangedEvent)e).Ruleset }),
            ["beatmapDownloaded"] = new EventMapping(typeof(BeatmapDownloadedEvent), e => new object?[] { ((BeatmapDownloadedEvent)e).BeatmapSet }),
            ["beatmapDeleted"] = new EventMapping(typeof(BeatmapDeletedEvent), e => new object?[] { ((BeatmapDeletedEvent)e).BeatmapSet }),
            ["gameplayLoading"] = new EventMapping(typeof(GameplayLoadingEvent), e => new object?[] { ((GameplayLoadingEvent)e).Player }),
            ["gameplayLoaded"] = new EventMapping(typeof(GameplayLoadedEvent), e => new object?[] { ((GameplayLoadedEvent)e).Player }),
            ["gameplayPaused"] = new EventMapping(typeof(GameplayPausedEvent), e => new object?[] { ((GameplayPausedEvent)e).Player }),
            ["gameplayResumed"] = new EventMapping(typeof(GameplayResumedEvent), e => new object?[] { ((GameplayResumedEvent)e).Player }),
            ["gameplayExited"] = new EventMapping(typeof(GameplayExitedEvent), e => new object?[] { ((GameplayExitedEvent)e).Player }),
            ["gameplayRestarted"] = new EventMapping(typeof(GameplayRestartedEvent), e => new object?[] { ((GameplayRestartedEvent)e).Player }),
            ["gameplayPassed"] = new EventMapping(typeof(GameplayPassedEvent), e => new object?[] { ((GameplayPassedEvent)e).Player, ((GameplayPassedEvent)e).Score }),
            ["gameplayFailed"] = new EventMapping(typeof(GameplayFailedEvent), e => new object?[] { ((GameplayFailedEvent)e).Player, ((GameplayFailedEvent)e).Score }),
        };

        private readonly PluginEventService eventService;
        private readonly Dictionary<ScriptInstance, List<Subscription>> subscriptions = new Dictionary<ScriptInstance, List<Subscription>>();

        /// <summary>Invoked when a script handler throws; set by <see cref="ScriptRunner"/>.</summary>
        public Action<ScriptInstance, Exception>? OnHandlerError { get; set; }

        public ScriptEventBus(PluginEventService eventService)
        {
            this.eventService = eventService;
        }

        public void Subscribe(ScriptInstance instance, string eventName, JsValue handler) => subscribe(instance, eventName, handler, false);

        /// <summary>Subscribes <paramref name="handler"/> for a single invocation, after which it is removed.</summary>
        public void SubscribeOnce(ScriptInstance instance, string eventName, JsValue handler) => subscribe(instance, eventName, handler, true);

        private void subscribe(ScriptInstance instance, string eventName, JsValue handler, bool once)
        {
            if (!eventService.IsEnabled)
                return;

            if (mappings.TryGetValue(eventName, out EventMapping? mapping))
                track(instance, handler, eventService.SubscribeAll(e => dispatch(instance, handler, e.GetType() == mapping.Type ? mapping.Project(e) : null, once)));
            else
                track(instance, handler, eventService.Subscribe<ScriptEvent>(e => dispatch(instance, handler, e.Name == eventName ? e.Args : null, once)));
        }

        private void dispatch(ScriptInstance instance, JsValue handler, object?[]? args, bool once)
        {
            if (args == null || instance.State != ScriptExecutionState.Running)
                return;

            instance.EnterExecution();

            try
            {
                try
                {
                    object?[] converted = new object?[args.Length];

                    for (int i = 0; i < args.Length; i++)
                        converted[i] = Api.ScriptValueConverter.ToJs(instance.Engine, args[i], instance.AllowClrAccess, nullAsUndefined: false);

                    instance.Engine.Invoke(handler, converted);
                    instance.Engine.Advanced.ProcessTasks();
                }
                catch (Exception e)
                {
                    OnHandlerError?.Invoke(instance, e);
                }

                if (once)
                    unsubscribe(instance, handler);
            }
            finally
            {
                instance.ExitExecution();
            }
        }

        public void Unsubscribe(ScriptInstance instance, string eventName, JsValue handler) => unsubscribe(instance, handler);

        private void unsubscribe(ScriptInstance instance, JsValue handler)
        {
            if (!subscriptions.TryGetValue(instance, out List<Subscription>? list))
                return;

            Subscription[] matches = list.Where(s => s.Handler == handler).ToArray();

            if (matches.Length == 0)
                return;

            foreach (Subscription subscription in matches)
                list.Remove(subscription);

            if (list.Count == 0)
                subscriptions.Remove(instance);

            foreach (Subscription subscription in matches)
                dispose(subscription);
        }

        /// <summary>Removes every subscription belonging to <paramref name="instance"/>.</summary>
        public void RemoveFor(ScriptInstance instance)
        {
            if (!subscriptions.Remove(instance, out List<Subscription>? list))
                return;

            Subscription[] snapshot = list.ToArray();
            list.Clear();

            foreach (Subscription subscription in snapshot)
                dispose(subscription);
        }

        /// <summary>Whether <paramref name="instance"/> currently has any event subscriptions.</summary>
        public bool HasSubscriptions(ScriptInstance instance)
            => subscriptions.TryGetValue(instance, out List<Subscription>? list) && list.Count > 0;

        /// <summary>Number of script instances currently tracked by this bus. Exposed internally for lifecycle tests.</summary>
        internal int TrackedInstanceCount => subscriptions.Count;

        private void dispose(Subscription subscription)
        {
            try
            {
                subscription.Token.Dispose();
            }
            catch (Exception e)
            {
                eventService.LogCleanupError("script event subscription", e);
            }
        }

        /// <summary>Publishes a custom script event (from <c>osu.emit</c>).</summary>
        public void Emit(string eventName, object?[] args) => eventService.Publish(new ScriptEvent(eventName, args));

        public void PublishScreen(string name) => eventService.Publish(new ScreenChangedEvent(name));

        public void PublishScriptStarted(string name) => eventService.Publish(new ScriptStartedEvent(name));

        public void PublishScriptStopped(string name) => eventService.Publish(new ScriptStoppedEvent(name));

        public void PublishScriptError(string name, string message) => eventService.Publish(new ScriptErrorEvent(name, message));

        private void track(ScriptInstance instance, JsValue handler, IDisposable token)
        {
            if (!subscriptions.TryGetValue(instance, out List<Subscription>? list))
                subscriptions[instance] = list = new List<Subscription>();

            list.Add(new Subscription(handler, token));
        }

        private sealed class EventMapping
        {
            public readonly Type Type;
            public readonly Func<OsuApiEvent, object?[]> Project;

            public EventMapping(Type type, Func<OsuApiEvent, object?[]> project)
            {
                Type = type;
                Project = project;
            }
        }

        private readonly struct Subscription
        {
            public readonly JsValue Handler;
            public readonly IDisposable Token;

            public Subscription(JsValue handler, IDisposable token)
            {
                Handler = handler;
                Token = token;
            }
        }
    }
}
