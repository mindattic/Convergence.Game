using System;
using Convergence.App.Dev;
using Convergence.Core.Battle;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T1938: the pause menu's Developer cheats, shown only while Settings &gt; Developer &gt; Cheats is on. Kill all enemies
    /// and Full heal go through the battle engine (<see cref="DevCheatCommand"/>) and play out like any command, so the
    /// last foe's fall runs the normal victory flow; Win battle is <see cref="DevWin"/>; Fill mana is <see cref="DevGiveAbilityCurrency"/>.
    /// Instant turns (GG-T1967) sets <see cref="Tween.Instant"/> for each playback beat (see Play): only the visuals skip, the
    /// engine's events are the same and the end-of-playback SyncAll draws the true state.
    /// </summary>
    public sealed partial class BattleScreen
    {
        /// <summary>Hundreds of points Fill mana pours in: more than any meter holds, so every spell meter tops out.</summary>
        private const int DevFillAbilityCurrency100s = 999;

        /// <summary>GG-T2758 (scenario <c>open: "win:trust"</c>): fills the standing wanderer's trust gauge. False while no
        /// wanderer stands on the board yet.</summary>
        public bool DevFillTrust()
        {
            var w = State?.Units.Find(u => u.Wanderer && u.Alive && u.IsHero);
            if (w == null || w.TrustNeeded <= 0) return false;
            w.Trust = w.TrustNeeded;
            SyncAll();
            return true;
        }

        /// <summary>GG-T2762 (scenario <c>open: "callout"</c>): once the intro has played out, says the standing wanderer's
        /// arrival line (<see cref="Callout"/>) again and pins it, so a shot catches what is otherwise a 1.6 s billboard that
        /// plays before the scenario's screenshot. False while no wanderer stands or the turn is still playing.</summary>
        public bool DevCallout()
        {
            if (!CanCommand()) return false;
            var w = State?.Units.Find(u => u.Wanderer && u.Alive && u.IsHero);
            if (w == null) return false;
            Billboard(Callout(w), null, Palette.Wanderer);
            var rows = BillboardRows(billboard);
            if (rows.Count > 0) rows[rows.Count - 1].userData = new object(); // RetireBillboardRow's token no longer matches
            return true;
        }

        private void DevCheatRows(VisualElement w, Action close)
        {
            Ui.Section(UiText.Get("settings-dev/heading"), w).name = "pause-dev";
            void Row(string label, string value, string name, Action act)
            {
                var row = Ui.MenuRow(label, value, () => { close(); act(); }, w);
                row.name = name;
                row.KindIcon(RowKind.Settings);
            }
            void Engine(DevCheat cheat)
            {
                if (!CanCommand()) { App.Toast(UiText.Get("battle/wait-turn")); return; }
                Commit(new DevCheatCommand { Cheat = cheat });
            }
            Row(UiText.Get("pause-dev/kill"), "", "pause-dev-kill", () => Engine(DevCheat.KillAllEnemies));
            Row(UiText.Get("pause-dev/win"), "", "pause-dev-win", () => { if (!DevWin()) App.Toast(UiText.Get("battle/cant-win")); });
            Row(UiText.Get("pause-dev/heal"), "", "pause-dev-heal", () => Engine(DevCheat.HealParty));
            Row(UiText.Get("pause-dev/shard"), "", "pause-dev-shard", () => Engine(DevCheat.DropShard)); // GG-T3111
            Row(UiText.Get("pause-dev/magic-shard"), "", "pause-dev-magic-shard", () => Engine(DevCheat.DropMagicShard)); // GG-T3125
            Row(UiText.Get("pause-dev/shard-combo"), "", "pause-dev-shard-combo", () => Engine(DevCheat.ShardComboRig)); // GG-T3145
            Row(UiText.Get("pause-dev/mana"), "", "pause-dev-mana", () => DevGiveAbilityCurrency(DevFillAbilityCurrency100s));
            float speed = Tween.Speed;
            int at = Array.FindIndex(DevOptions.CheatSpeeds, v => Math.Abs(v - speed) < 0.01f);
            float next = DevOptions.CheatSpeeds[(at + 1) % DevOptions.CheatSpeeds.Length];
            Row(UiText.Get("pause-dev/speed"), UiText.Get("pause-dev/speed-value", ("speed", speed.ToString("0.#")), ("next", next.ToString("0.#"))), "pause-dev-speed", () =>
            {
                DevOptions.CheatSpeed = next;
                Tween.Speed = DevOptions.BattleSpeed(App.Settings.BattleSpeed);
                OpenMenu();
            });
            bool instant = DevOptions.InstantTurns;
            Row(UiText.Get("pause-dev/instant"), UiText.Get(instant ? "pause-dev/instant-on" : "pause-dev/instant-off"), "pause-dev-instant", () =>
            {
                DevOptions.SetInstantTurns(!instant);
                OpenMenu();
            });
        }
    }
}
