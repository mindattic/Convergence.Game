using Convergence.Core;
using Convergence.Meta;
using UnityEngine;

namespace Convergence.App
{
    /// <summary>
    /// GG-T3525: keeps the filming tour (<c>--tour</c>) moving. A battle with no action or clock tick for
    /// <c>-tourStallSeconds</c> (default <see cref="TourStallWatch.DefaultStallSeconds"/>) is first nudged (its pause menu
    /// closed, the bot switched back on) and, if it is still stuck the next time, ended as "stalled" so the tour goes on
    /// to the next battle the way a withdrawal would. Any other screen left unchanged for
    /// <see cref="OffBattleFactor"/> times as long (a story card plays out on its own well inside that) restarts the loop.
    /// </summary>
    public sealed class TourWatchdog : MonoBehaviour
    {
        /// <summary>How many battle stall periods a non-battle screen may sit unchanged before the tour restarts.</summary>
        private const float OffBattleFactor = 3f;

        private TourStallWatch battleWatch, screenWatch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!DemoMode.Tour || DemoMode.Endless) return;
            var go = new GameObject("Convergence.TourWatchdog") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            go.AddComponent<TourWatchdog>();
        }

        private void Awake()
        {
            float seconds = InvariantParse.TryFloat(CommandLine.RawValue("-tourStallSeconds"), out var s) && s > 0f ? s : TourStallWatch.DefaultStallSeconds;
            battleWatch = new TourStallWatch(seconds);
            screenWatch = new TourStallWatch(seconds * OffBattleFactor);
            Debug.Log($"[Tour] stall watchdog on: {seconds:0}s in a battle, {seconds * OffBattleFactor:0}s on any other screen");
        }

        private void Update()
        {
            var app = GameApp.I;
            if (app == null || app.Router == null || app.Router.Preparing) return;
            var current = app.Router.Current;
            if (current == null) return;
            float now = Time.realtimeSinceStartup;

            if (current is BattleScreen battle && battle.State != null && !battle.StabilityEnded && !battle.State.IsOver)
            {
                var r = battle.State.Results;
                long progress = (long)r.ActionsTaken * 1_000_000L + r.TicksElapsed + battle.State.Wave * 100_000L;
                screenWatch.Observe(current, 0, now);
                if (!battleWatch.Observe(current, progress, now)) return;
                if (battle.Paused || !battle.AutoPlay)
                {
                    Debug.LogWarning($"[Tour] battle idle {battleWatch.StallSeconds:0}s: closing its pause menu and turning the bot back on");
                    if (battle.Paused) battle.OnBack();
                    battle.AutoPlay = true;
                    return;
                }
                string reason = $"tour: idle {battleWatch.StallSeconds:0}s with no action";
                if (!battle.EndStalled(reason, battleWatch.StallSeconds)) return;
                Debug.LogWarning($"[Tour] {battle.State.Stage.Id} STALLED ({reason}), wave {battle.State.Wave + 1}: moving on");
                var report = battle.StalledReport();
                report.Withdrawn = true; // goes on to the next battle like a scripted withdrawal, not back to camp for a retry
                DemoMode.AfterBattle(report, battle.State.Stage.Id);
                return;
            }

            battleWatch.Observe(current, 0, now);
            if (!screenWatch.Observe(current, 0, now)) return;
            Debug.LogWarning($"[Tour] {current.GetType().Name} unchanged for {screenWatch.StallSeconds:0}s: restarting the tour loop");
            DemoMode.Start();
        }
    }
}
