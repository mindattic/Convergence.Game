using System;
using Convergence.Core.Battle;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App.Dev
{
    /// <summary>
    /// GG-T1938: the in-app Developer gate, separate from <see cref="CommandLine.DebugOptionsAllowed"/> (launch flags) so the
    /// owner can turn cheats on in a release build on a phone. Tapping the version line seven times (Settings or About,
    /// Android-style) unlocks Settings &gt; Developer; its Cheats switch then adds the pause menu's cheat rows and a DEV
    /// badge in the corner. Both live in this device's PlayerPrefs, never in a save, and both start off. Owner-walkthrough
    /// tools such as the pause menu's feedback Note row (GG-T1939) show while <see cref="Enabled"/>.
    /// GG-T2446: every release build (Play bundle, iOS, Windows, WebGL) compiles with <see cref="StoreDefine"/>, where
    /// <see cref="Available"/> is false: the taps do nothing and nothing here reads as unlocked, whatever PlayerPrefs hold.
    /// </summary>
    public static class DevOptions
    {
        private const string UnlockedKey = "dev.options";
        private const string CheatsKey = "convergence.dev.cheats";
        private const string InstantTurnsKey = "convergence.dev.instant-turns";
        private const string ActionEconomyKey = "convergence.dev.action-economy";

        /// <summary>Every Developer PlayerPrefs key; GG-T2248 copies them across when productName changes.</summary>
        public static readonly string[] PrefKeys = { UnlockedKey, CheatsKey, InstantTurnsKey, ActionEconomyKey, PerfStats.HudKey };
        public const int TapsToUnlock = 7;
        /// <summary>A pause longer than this between taps starts the count again.</summary>
        private const float TapGapSeconds = 2f;
        /// <summary>The pause menu's battle speeds with Cheats on (Settings' own dial stops at ×3).</summary>
        public static readonly float[] CheatSpeeds = { 1f, 2f, 4f, 8f };

        private static int taps;
        private static float lastTap = -10f;
        private static VisualElement stage, badge;

        /// <summary>The scripting define ConvergenceBuild sets on release builds only.</summary>
        public const string StoreDefine = "CONVERGENCE_STORE";
#if CONVERGENCE_STORE
        public static readonly bool Available = false;
#else
        public static readonly bool Available = true;
#endif
        /// <summary>GG-T3613: a dev player (ConvergenceBuild's CONVERGENCE_DEV) or the editor. Dev players are no longer Unity
        /// Development builds, so they don't draw its 'Development Build' watermark and <c>Debug.isDebugBuild</c> is false in
        /// them; dev-only behaviour asks this instead.</summary>
#if CONVERGENCE_DEV || UNITY_EDITOR
        public static readonly bool DevBuild = true;
#else
        public static readonly bool DevBuild = false;
#endif

        public static bool Unlocked => Available && PlayerPrefs.GetInt(UnlockedKey, 0) == 1;
        /// <summary>Developer options are on (unlocked); GG-T1939's name for <see cref="Unlocked"/>.</summary>
        public static bool Enabled => Unlocked;
        /// <summary>Always off in a run that plays itself (GG-T3784, <see cref="SelfPlaying"/>), whatever this device says, so
        /// a filmed tour or fight has no DEV badge, cheat speed or instant turns.</summary>
        public static bool Cheats => Unlocked && !SelfPlaying && PlayerPrefs.GetInt(CheatsKey, 0) == 1;
        /// <summary>GG-T3784: nobody is at the controls: <c>--tour</c>, <c>-demo</c> or <c>-autobattle</c> (fixed at launch).</summary>
        private static bool SelfPlaying => selfPlaying ??= DemoMode.Active || CommandLine.Has("-autobattle");
        private static bool? selfPlaying;
        /// <summary>GG-T1967: battle playback skips its animations (the pause menu's Instant turns), only while Cheats are on.</summary>
        public static bool InstantTurns => Cheats && PlayerPrefs.GetInt(InstantTurnsKey, 0) == 1;
        /// <summary>GG-T3339: the "Action economy" the feel lab rooms build their battles with (epic GG-T3335). Dev only: not in
        /// Settings, never in a save, and always <see cref="Convergence.Core.Battle.ActionEconomy.Today"/> in a store build.</summary>
        public static ActionEconomy ActionEconomy =>
            Available && Enum.TryParse(PlayerPrefs.GetString(ActionEconomyKey, ""), out ActionEconomy e) && Enum.IsDefined(typeof(ActionEconomy), e) ? e : ActionEconomy.Today;

        /// <summary>The pause menu's battle speed for this run (0 = follow Settings); never saved.</summary>
        public static float CheatSpeed;

        /// <summary>The battle speed <see cref="GameApp.ApplySettings"/> uses: the cheat speed while Cheats are on.</summary>
        public static float BattleSpeed(float setting) => Cheats && CheatSpeed > 0f ? CheatSpeed : Mathf.Clamp(setting, 0.5f, 3f);

        /// <summary>One tap on a version line; the seventh in a row unlocks the Developer section.</summary>
        public static void TapVersion()
        {
            if (!Available) return;
            float now = Time.unscaledTime;
            if (now - lastTap > TapGapSeconds) taps = 0;
            lastTap = now;
            if (++taps < TapsToUnlock) return;
            taps = 0;
            if (Unlocked) { GameApp.I.Toast(UiText.Get("dev/already-on")); return; }
            PlayerPrefs.SetInt(UnlockedKey, 1);
            PlayerPrefs.Save();
            GameApp.I.Toast(UiText.Get("dev/on"));
            if (GameApp.I.Router.Current is SettingsScreen settings) settings.Refresh();
        }

        public static void SetCheats(bool on)
        {
            PlayerPrefs.SetInt(CheatsKey, on ? 1 : 0);
            PlayerPrefs.Save();
            if (!on) CheatSpeed = 0f;
            SyncBadge();
        }

        public static void SetInstantTurns(bool on)
        {
            PlayerPrefs.SetInt(InstantTurnsKey, on ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void SetActionEconomy(ActionEconomy economy)
        {
            PlayerPrefs.SetString(ActionEconomyKey, economy.ToString());
            PlayerPrefs.Save();
        }

        /// <summary>Makes the version line <paramref name="label"/> count taps toward the unlock.</summary>
        public static void CountTaps(VisualElement label)
        {
            if (!Available) return;
            label.pickingMode = PickingMode.Position;
            label.RegisterCallback<ClickEvent>(_ => TapVersion());
        }

        /// <summary>Shows the DEV badge on <paramref name="root"/> (the stage, above every screen and overlay) while Cheats
        /// are on, so screenshots show it; hides it when they go off.</summary>
        public static void SyncBadge(VisualElement root = null)
        {
            if (root != null) stage = root;
            if (stage == null) return;
            if (Cheats && badge == null)
            {
                badge = Ui.Text("DEV", "tiny gold", stage);
                badge.name = "dev-badge";
                badge.pickingMode = PickingMode.Ignore;
                badge.style.position = Position.Absolute;
                badge.style.right = Space.S24; badge.style.top = Space.S24;
                badge.style.paddingLeft = Space.TargetHalfGap; badge.style.paddingRight = Space.TargetHalfGap;
                badge.style.backgroundColor = new Color(0.55f, 0.08f, 0.08f, 0.85f);
                badge.style.borderTopLeftRadius = badge.style.borderTopRightRadius = Radius.R8;
                badge.style.borderBottomLeftRadius = badge.style.borderBottomRightRadius = Radius.R8;
            }
            else if (!Cheats && badge != null) { badge.RemoveFromHierarchy(); badge = null; }
            badge?.BringToFront();
        }
    }
}
