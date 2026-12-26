using Convergence.Core;
using UnityEngine;

namespace Convergence.App
{
    /// <summary>
    /// GG-T3784: <c>-quitAfterResults [seconds]</c> closes the game that long (default <see cref="DefaultSeconds"/>) after a
    /// battle's results come up, won or lost, so self-playing fights (<c>-scenario boss:3 -autobattle -quitAfterResults</c>)
    /// can be filmed one after another. A debug launch option like <c>-scenario</c> itself (GG-T566).
    /// </summary>
    public sealed class ResultsQuit : MonoBehaviour
    {
        public const string Flag = "-quitAfterResults";
        public const float DefaultSeconds = 6f;

        private float seconds, shown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!CommandLine.Has(Flag)) return;
            var go = new GameObject("Convergence.ResultsQuit") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            go.AddComponent<ResultsQuit>();
        }

        private void Awake() =>
            seconds = InvariantParse.TryFloat(CommandLine.Value(Flag), out var s) && s >= 0f ? s : DefaultSeconds;

        private void Update()
        {
            // GG-T3800: once results have come up it keeps counting, so a -demo or --tour run that moves on early still
            // closes on time instead of adding up results time over several battles.
            if (shown <= 0f && !(GameApp.I?.Router?.Current is PostBattleScreen)) return;
            shown += Time.unscaledDeltaTime;
            if (shown < seconds) return;
            enabled = false;
            Debug.Log($"[ResultsQuit] results shown for {seconds:0.#}s: closing");
            Application.Quit();
        }
    }
}
