using Unity.Shared.Core;
using UnityEngine;

namespace Convergence.App
{
    // GG-T205: Convergence doesn't read its sound settings from Unity.Shared profiles yet (that migration is
    // GG-T99, separate and out of scope here); this is the narrow slice that still lets a CLI or agent
    // launching the game silence it. Unity.Shared.SessionSwitchesBootstrap turns on SessionSwitches.Muted before
    // the first scene loads when launched with -muted or MINDATTIC_CLI_MUTED=1 (session-only: nothing is
    // ever written to this game's own settings). Mirrors Unity.QuickDuel's SessionAudio.
    public static class SessionAudio
    {
        // True once Apply found the session muted (the CLI mute only; Convergence has no player-facing mute
        // setting of its own yet).
        public static bool Muted { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void OnLoad() => Apply();

        // Zeroes the listener for this run if SessionSwitches.Muted is on. Never unmutes what something
        // else muted. Returns Muted.
        public static bool Apply()
        {
            Muted = SessionSwitches.Muted;
            if (Muted)
            {
                AudioListener.volume = 0f;
                Debug.Log("Convergence: audio muted for this session (Unity.Shared CLI mute; -muted / MINDATTIC_CLI_MUTED=1).");
            }
            return Muted;
        }

        // GG-T2582: a release player without debug options discards the session mute (GameApp.Awake); the listener
        // Apply zeroed comes back to full with it.
        public static void Discard()
        {
            SessionSwitches.Muted = false;
            if (!Muted) return;
            Muted = false;
            AudioListener.volume = 1f;
        }
    }
}
