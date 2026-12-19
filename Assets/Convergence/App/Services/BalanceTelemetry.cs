using System;
using System.Collections.Generic;
using Convergence.Core.Battle;
using Convergence.Meta;
using MindAttic.Telemetry;
using MindAttic.Telemetry.Unity;
using UnityEngine;

namespace Convergence.App
{
    /// <summary>
    /// GG-T3088 (docs/BALANCE_DATA.md 1-2): the App adapter that forwards Meta's balance events (<see cref="IBalanceLog"/>,
    /// GG-T3087) to <see cref="TelemetryUnity.RecordEvent"/>. Installed at boot in the editor, development players and
    /// playtest players (<c>MINDATTIC_TELEMETRY</c>), i.e. wherever <see cref="TelemetryUnity.IsTelemetryBuild"/> holds; a
    /// release player keeps the null sink and pays nothing.
    ///
    /// An event recorded while a battle session is open goes into it. One recorded while no session is open opens a
    /// <b>meta</b> session tagged like every balance session (<see cref="Tags"/>), which stays open until the next battle's
    /// Begin closes it or the app quits. Every session of one launch carries the same <c>run</c> tag, so the report joins
    /// them. Nothing here throws: telemetry must never disturb play.
    /// </summary>
    public sealed class BalanceTelemetry : IBalanceLog
    {
        /// <summary>The meta session this adapter opened, so quitting finishes only that one, never a battle's.</summary>
        private static ITelemetrySession metaSession;
        private static bool installed;

        /// <summary>One play run: from this launch to the app quitting (BALANCE_DATA.md 2, <c>run</c>).</summary>
        public static string RunId { get; private set; } = Guid.NewGuid().ToString("N");

        /// <summary>Sets <see cref="BalanceLog.Sink"/> to the adapter in a telemetry build; a no-op elsewhere. Runs itself
        /// before the first scene loads, so it is in place before GameApp boots.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Install()
        {
            try
            {
                if (installed || !TelemetryUnity.IsTelemetryBuild) return;
                installed = true;
                BalanceLog.Sink = new BalanceTelemetry();
                Application.quitting += FinishMeta;
            }
            catch (Exception e) { Debug.Log("[Telemetry] balance log off: " + e.Message); }
        }

        public void Record(string name, IReadOnlyDictionary<string, object> fields)
        {
            try
            {
                if (!TelemetryUnity.Current.Enabled)
                {
                    GameTelemetry.Begin(null, Application.version, Tags("meta"));
                    metaSession = TelemetryUnity.Current;
                }
                var data = new TelemetryData();
                if (fields != null)
                    foreach (var kv in fields) data[kv.Key] = kv.Value;
                TelemetryUnity.RecordEvent(name, data);
            }
            catch (Exception e) { Debug.Log("[Telemetry] balance event dropped: " + e.Message); }
        }

        /// <summary>The section 2 tags every balance session starts with. <paramref name="scope"/> is <c>battle</c> or
        /// <c>meta</c>; a battle merges these into its own tags (<see cref="AddTags"/>).</summary>
        public static TelemetryData Tags(string scope) => AddTags(new TelemetryData(), scope);

        /// <summary>Adds the section 2 tags to <paramref name="tags"/> (overwriting <c>source</c> with the adapter's own; a
        /// <c>difficulty</c> already there is kept) and returns it.</summary>
        public static TelemetryData AddTags(TelemetryData tags, string scope)
        {
            tags ??= new TelemetryData();
            try
            {
                var app = GameApp.I;
                var product = Product.Current;
                tags["product"] = Product.CurrentId;
                if (!tags.ContainsKey("difficulty")) // a battle keeps the level it was set up at
                    tags["difficulty"] = DifficultyTable.Clamp(app?.Settings?.Difficulty?.Level ?? DifficultyTable.Default);
                tags["build"] = Build;
                tags["source"] = Source;
                tags["monetized"] = product?.Monetized ?? false;
                tags["run"] = RunId;
                tags["storyline"] = app?.Save?.StorylineId;
                tags["scope"] = scope;
                tags["balanceSchema"] = BalanceLog.Schema;
            }
            catch (Exception e) { Debug.Log("[Telemetry] balance tags incomplete: " + e.Message); }
            return tags;
        }

        /// <summary><c>editor</c>, <c>development</c> or <c>playtest</c> (a release player with MINDATTIC_TELEMETRY).</summary>
        public static string Build => Application.isEditor ? "editor" : Dev.DevOptions.DevBuild ? "development" : "playtest";

        /// <summary><c>bot</c> when the game's own bots drive the player (the self-play loop, <c>-autobattle</c>,
        /// <c>-automation</c>, <c>-testmode</c>, <c>-endless</c>), else <c>player</c>: autoplay a person switches on for
        /// one battle does not change it (BALANCE_DATA.md 2).</summary>
        public static string Source =>
            DemoMode.Active || TestMode.Active || CommandLine.Has("-autobattle") || CommandLine.Has("-endless")
            || !string.IsNullOrEmpty(CommandLine.Value("-automation"))
                ? "bot" : "player";

        private static void FinishMeta()
        {
            try
            {
                if (metaSession != null && ReferenceEquals(TelemetryUnity.Current, metaSession) && metaSession.Enabled)
                    TelemetryUnity.Finish(new { scope = "meta", events = BalanceLog.Count });
                metaSession = null;
            }
            catch (Exception) { /* quitting: nothing to tell */ }
        }
    }
}
