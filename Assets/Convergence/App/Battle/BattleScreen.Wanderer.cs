using System.Collections;
using Convergence.Core.Battle;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>Wanderers on the board (§25.11.2, GG-T342): a wandering hero pops in with a rose keyline, a WANDERER tag and
    /// its own rose turn icon, and a billboard says what it wants; each time trust grows it floats "Trust n/m", and a full
    /// gauge calls out "Trusts you!".</summary>
    public sealed partial class BattleScreen
    {
        private IEnumerator WandererAnim(WandererJoinedEvent e)
        {
            var u = State.UnitById(e.UnitId);
            if (u == null) yield break;
            var v = board.Units.TryGetValue(u.Id, out var ex) ? ex : board.Add(u);
            board.Place(v, e.At);
            v.SetHp(u.Hp, u.MaxHp);
            v.SetTeamLook(u, true);
            SyncTimeline(null);
            App.Audio.Sfx("battle.pickup", 0.8f);
            // GG-T448: trimmed from "A wandering {u.Name} fights the monsters! Fight beside them to earn their trust."
            Billboard(Callout(u), null, Palette.Wanderer);
            v.Root.style.scale = new Scale(Vector2.zero);
            yield return Tween.Run(Timing.Standard, k => v.Root.style.scale = new Scale(Vector2.one * (k < 0.7f ? k / 0.7f * 1.15f : 1.15f - 0.15f * (k - 0.7f) / 0.3f)));
            v.Root.style.scale = new Scale(Vector2.one);
        }

        /// <summary>GG-T2622: the wanderer's arrival line. A request's hero (GG-T2621) met the first time says what they want;
        /// met again with the item in the bag, that a full trust gauge hands it over. Anyone else asks for trust.</summary>
        private string Callout(Convergence.Core.Battle.Unit u)
        {
            var req = Convergence.Meta.Wanderers.RequestFor(App.Content, State.Stage?.Id, u.Def.Id);
            var st = req == null ? Convergence.Meta.RequestState.Joined : Convergence.Meta.Requests.State(App.Save, req);
            var item = req == null ? null : App.Content.TryItem(req.Item)?.Name ?? req.Item;
            if (st == Convergence.Meta.RequestState.NotMet) return UiText.Get("wanderer/needs", ("name", u.Name), ("item", item));
            if (st == Convergence.Meta.RequestState.Held) return UiText.Get("wanderer/brought", ("item", item), ("name", u.Name));
            return UiText.Get("wanderer/joins", ("name", u.Name));
        }

        private IEnumerator TrustAnim(TrustGrewEvent e)
        {
            RefreshUnit(e.UnitId);
            App.Audio.Sfx(e.Full ? "battle.warcry" : "ui.select", e.Full ? 0.7f : 0.5f);
            string text = e.Full ? UiText.Get("wanderer/trusts") : UiText.Get("wanderer/trust", ("n", e.Trust), ("max", e.TrustNeeded));
            return FloatText(e.UnitId, e.Full ? CombatTextKind.Buff : CombatTextKind.Support, text, e.Full ? 0.5f : 0.25f, 0f, Palette.Wanderer);
        }
    }
}
