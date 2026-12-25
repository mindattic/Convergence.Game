using System.Collections;
using System.Collections.Generic;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T1466 (§9.2.2): the Commander's orders on the battle HUD. A row of up to four order buttons with the wave's charge
    /// pips sits in the Commander card's head beside Ask (never over the board or the timeline). A no-target order issues on
    /// tap; Focus and Regroup aim first (glowing foes, then two glowing heroes, picked by tap on the board) and cancel by a
    /// second tap of the order, the card's Cancel or Back. Every order goes through <see cref="Commit"/> like any other
    /// command, and playback shows its callout, the Commander's line, a cue, a feed line and the Focus mark on the foe.
    /// </summary>
    public sealed partial class BattleScreen
    {
        /// <summary>orders.json names <c>order_&lt;id&gt;</c> art that is not drawn yet; until it is, each order shows the
        /// closest UI icon.</summary>
        private static readonly Dictionary<string, string> OrderIconStandIns = new Dictionary<string, string>
        {
            ["rally"] = "battle-turn-start", ["hold"] = "battle-guard", ["focus"] = "battle-region-target-cell", ["regroup"] = "battle-swap",
        };

        /// <summary>The order waiting for its targets, and the units picked so far.</summary>
        private OrderDef orderAim;
        private readonly List<int> orderPicks = new List<int>();
        private readonly HashSet<int> orderGlows = new HashSet<int>();
        private VisualElement focusMark;
        private int focusMarkId = -1;
        /// <summary>The order line pick; its own seed, never the battle RNG.</summary>
        private System.Random orderRng;

        public bool OrderAiming => orderAim != null;
        /// <summary>Automation: the order being aimed, or null.</summary>
        public string OrderAimId => orderAim?.Id;

        /// <summary>The row shows when the stage offers orders and the player commands by hand (on Auto the bot issues them).</summary>
        private bool OrdersShown => !AutoPlay && !Coach.Active && App.Content != null && App.Content.OrderOrder.Count > 0
                                    && State != null && TurnRules.OrdersOffered(State.Stage);

        private static Texture2D OrderIcon(OrderDef o) =>
            Art.UiIcon(o.Icon) ?? (OrderIconStandIns.TryGetValue(o.Id, out var f) ? Art.UiIcon(f) : null) ?? Art.UiIcon("battle-abilities");

        private void OrdersRow(VisualElement head, VisualElement card)
        {
            var row = Ui.El("orders-row", head);
            row.name = "orders-row";
            int charges = State.OrderCharges;
            var legal = CanCommand() ? BattleEngine.LegalOrders(State) : new List<OrderCommand>();
            foreach (var o in App.Content.OrderOrder)
            {
                var def = o;
                var b = RowIcon.IconButton("", RowKind.Ability, () => TapOrder(def), "btn--small order-btn", row, false, OrderIcon(def));
                b.name = "order-" + def.Id;
                b.tooltip = def.Name;
                b.EnableInClassList("order-btn--aiming", orderAim == def);
                Ui.SetEnabled(b, orderAim == def || legal.Exists(c => c.OrderId == def.Id));
            }
            var pips = Ui.El("order-pips", row);
            pips.name = "order-charges";
            Ui.TapTip(pips, () => Ui.WithLive(App.Content.TryTerm("order-charges"),
                UiText.Get("battle/now", ("n", State?.OrderCharges ?? 0), ("max", BattleConfig.OrderChargesPerWave)))); // GG-T2787
            for (int i = 0; i < BattleConfig.OrderChargesPerWave; i++) Ui.El(i < charges ? "order-pip order-pip--full" : "order-pip", pips);
            if (orderAim != null)
            {
                var aim = Ui.Text(OrderPrompt(), "small gold commander-card__line", card);
                aim.name = "order-aim";
                Ui.Button(UiText.Get("battle/cancel"), CancelOrderByPlayer, "btn--small", card).name = "order-cancel";
            }
            else if (charges <= 0) Ui.Text(UiText.Get("orders/used"), "small dim commander-card__line", card).name = "orders-used";
        }

        private string OrderPrompt()
        {
            if (orderAim.Target == OrderTarget.Foe) return UiText.Get("orders/aim-foe", ("order", orderAim.Name));
            return orderPicks.Count == 0 ? UiText.Get("orders/aim-two", ("order", orderAim.Name)) : UiText.Get("orders/aim-swap", ("order", orderAim.Name), ("hero", State.UnitById(orderPicks[0])?.Name));
        }

        private void TapOrder(OrderDef def)
        {
            DropRefusal();
            ClearHint();
            DropAdvice();
            if (orderAim == def) { CancelOrderByPlayer(); return; }
            CancelOrderAim();
            if (!CanCommand()) return;
            ClearTapMove();
            if (TargetingSlot >= 0) { CancelTargeting(); SyncBar(); }
            if (!BattleEngine.LegalOrders(State).Exists(c => c.OrderId == def.Id))
            {
                bool turnOrCharge = State.OrderCharges <= 0 || !TurnRules.OrdersAllowed(State);
                RefuseOrder(turnOrCharge ? OrderRefusalText(BattleEngine.OrderRefusal(State, new OrderCommand { OrderId = def.Id })) : UiText.Get("orders/no-target"));
                return;
            }
            if (def.Target == OrderTarget.None) { Commit(new OrderCommand { OrderId = def.Id }); return; }
            App.Audio.Sfx("ui.select");
            orderAim = def;
            orderPicks.Clear();
            RedrawOrderAim();
            ShowBanner(OrderPrompt());
            SyncPanel();
        }

        /// <summary>An order refusal id worded: ui:orders/refuse/&lt;id&gt;, except "used" (ui:orders/used, the card's own line) and a
        /// Regroup that won't budge (ui:announce/wont-budge, the shove's own callout).</summary>
        private static string OrderRefusalText(string id) =>
            id == "used" ? UiText.Get("orders/used") : id == "wont-budge" ? UiText.Get("announce/wont-budge") : UiText.Get("orders/refuse/" + id);

        private void RefuseOrder(string why)
        {
            App.Audio.Sfx("battle.order.refused");
            ShowBanner(why);
            refusal = why;
            SyncPanel();
        }

        /// <summary>The units the aimed order may still take: every legal target, or once a hero is picked, the heroes it can
        /// swap with (and the picked one, so a second tap unpicks it).</summary>
        private HashSet<int> OrderTargets()
        {
            var ids = new HashSet<int>();
            foreach (var c in BattleEngine.LegalOrders(State))
            {
                if (c.OrderId != orderAim.Id || (orderPicks.Count > 0 && !c.Targets.Contains(orderPicks[0]))) continue;
                foreach (var t in c.Targets) ids.Add(t);
            }
            return ids;
        }

        /// <summary>A board tap while an order aims: picks (or unpicks) a glowing unit; the last pick issues the order.</summary>
        private void OrderTap(Coord tile)
        {
            var u = State.UnitAt(tile);
            if (u == null || !OrderTargets().Contains(u.Id)) { App.Audio.Sfx("ui.error", 0.6f); return; }
            if (orderPicks.Remove(u.Id)) { App.Audio.Sfx("ui.cancel", 0.6f); RedrawOrderAim(); ShowBanner(OrderPrompt()); SyncPanel(); return; }
            orderPicks.Add(u.Id);
            if (orderPicks.Count < (orderAim.Target == OrderTarget.Foe ? 1 : 2))
            {
                App.Audio.Sfx("ui.select");
                RedrawOrderAim();
                ShowBanner(OrderPrompt());
                SyncPanel();
                return;
            }
            var cmd = new OrderCommand { OrderId = orderAim.Id, Targets = new List<int>(orderPicks) };
            Commit(cmd);
        }

        /// <summary>The aimed order's legal targets glow gold on their tiles; picked heroes glow green.</summary>
        private void RedrawOrderAim()
        {
            UnglowOrderTargets();
            board.ClearMarks();
            foreach (var id in OrderTargets())
            {
                var u = State.UnitById(id);
                if (u == null || !board.Units.TryGetValue(id, out var v)) continue;
                bool picked = orderPicks.Contains(id);
                v.SetGlow(picked ? Palette.Good : Palette.Gold, picked ? 0.9f : 0.75f);
                board.Mark(u.Pos, picked ? Palette.Good : Palette.Gold, 0.35f);
                orderGlows.Add(id);
            }
        }

        private void UnglowOrderTargets()
        {
            foreach (var id in orderGlows)
                if (board.Units.TryGetValue(id, out var v)) v.SetGlow(Palette.White, 0f);
            orderGlows.Clear();
            if (board.Units.TryGetValue(SelectedHeroId, out var sv)) sv.SetGlow(Palette.Vfx.SelectGlow, 0.65f);
        }

        /// <summary>Drops an order's aim without a sound (a commit, a slot tap, the clock).</summary>
        private void CancelOrderAim()
        {
            if (orderAim == null) return;
            orderAim = null;
            orderPicks.Clear();
            UnglowOrderTargets();
            board.ClearMarks();
            ShowBanner("");
        }

        /// <summary>The player's cancel of an aimed order (the order re-tapped, the card's Cancel, Back).</summary>
        private void CancelOrderByPlayer()
        {
            if (orderAim == null) return;
            App.Audio.Sfx("ui.cancel", 0.8f);
            CancelOrderAim();
            SyncPanel();
        }

        // ── Playback ──────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>The order's callout over what it names, the Commander's line on the card and in the feed, its cue, and the
        /// units it touches glowing and swelling over the beat (Reduce Motion keeps the text and the glow, drops the swell).</summary>
        private IEnumerator OrderIssuedAnim(OrderIssuedEvent oi)
        {
            var def = App.Content.TryOrder(oi.OrderId);
            string name = def?.Name ?? oi.OrderId;
            App.Audio.Sfx($"battle.order.{oi.OrderId}"); // rally/hold/focus/regroup, mapped in Audio.Cue
            var touched = new List<int>(oi.Targets);
            if (touched.Count == 0)
                foreach (var u in State.Units)
                    if (u.IsHero && u.Alive && u.OnBoard && !u.IsIndependent) touched.Add(u.Id);
            string callout = def?.Target == OrderTarget.Foe && oi.Targets.Count == 1 ? UiText.Get("orders/callout-foe", ("order", name), ("foe", State.UnitById(oi.Targets[0])?.Name)) : UiText.Get("orders/callout", ("order", name));
            Vector2 at = oi.Targets.Count == 0 ? new Vector2(BoardView.Tile * 3, BoardView.Tile * 4)
                       : oi.Targets.Count == 1 ? FloatAt(oi.Targets[0]) : (FloatAt(oi.Targets[0]) + FloatAt(oi.Targets[1])) * 0.5f;
            Text.Show(at, CombatTextKind.Callout, callout, 0.6f, Palette.Gold);
            string line = OrderLine(def);
            Feed(line != null ? $"{Commander.Name(App.Save, App.Profile?.Name)}: {line}" : UiText.Get("orders/log", ("order", name)), Palette.Gold);
            if (line != null) { advice = line; adviceFresh = true; SyncPanel(); }
            var color = def?.Target == OrderTarget.Foe ? Palette.Bad : Palette.Gold;
            foreach (var id in touched)
            {
                if (!board.Units.TryGetValue(id, out var v) || v.Dead) continue;
                v.SetGlow(color, 0.9f);
                if (!ReduceMotion) App.StartCoroutine(Tween.Pop(v.Root, 1.12f, Timing.Standard));
                App.StartCoroutine(UnglowLater(v, Timing.Standard * 2f));
            }
            yield return Tween.Wait(Timing.Standard);
        }

        /// <summary>One of the order's Commander lines, filled; null while its bark has no text yet.</summary>
        private string OrderLine(OrderDef def)
        {
            if (def == null || def.Barks.Count == 0 || def.Barks[0] == ProseText.Placeholder(OrderDef.BarkKey(def.Id))) return null;
            orderRng ??= new System.Random(1466);
            return Commander.Fill(def.Barks[orderRng.Next(def.Barks.Count)], App.Save, App.Profile?.Name);
        }

        private IEnumerator OrderRefusedAnim(OrderRefusedEvent r)
        {
            RefuseOrder(OrderRefusalText(r.Reason));
            return null;
        }

        /// <summary>The Focus mark lands: a red ring on the foe's frame (kept by <see cref="SyncAll"/> while the mark holds),
        /// a cue and the turns it lasts.</summary>
        private IEnumerator FocusMarkedAnim(FocusMarkedEvent f)
        {
            App.Audio.Sfx("battle.focus.mark", 0.7f);
            ShowFocusMark(f.UnitId);
            if (focusMark != null)
            {
                if (ReduceMotion) focusMark.style.opacity = 1f;
                else yield return Tween.Fade(focusMark, 0f, 1f, Timing.Quick);
            }
            yield return FloatText(f.UnitId, CombatTextKind.Debuff, UiText.Get("orders/focused", ("n", f.Turns)), 0.3f, 0.5f, Palette.Bad);
        }

        private IEnumerator FocusClearedAnim(FocusClearedEvent f)
        {
            if (focusMarkId != f.UnitId) yield break;
            App.Audio.Sfx("battle.focus.clear", 0.5f);
            if (focusMark != null && !ReduceMotion) yield return Tween.Fade(focusMark, 1f, 0f, Timing.Quick);
            ShowFocusMark(-1);
            var u = State.UnitById(f.UnitId);
            if (u != null && u.Alive) yield return FloatText(f.UnitId, CombatTextKind.Expire, "<s>" + UiText.Get("orders/focus") + "</s>", 0.25f);
        }

        /// <summary>Puts the Focus ring on <paramref name="unitId"/>'s frame (-1: none).</summary>
        private void ShowFocusMark(int unitId)
        {
            if (focusMarkId == unitId && focusMark?.parent != null) return;
            focusMark?.RemoveFromHierarchy();
            focusMark = null;
            focusMarkId = unitId;
            if (unitId < 0 || !board.Units.TryGetValue(unitId, out var v) || v.Dead) return;
            focusMark = Ui.El("focus-mark", v.Root);
            focusMark.name = "focus-mark";
            focusMark.pickingMode = PickingMode.Ignore;
            Ui.Round(focusMark, Radius.Offset(Radius.Card(BoardView.Tile - 2f * UnitView.CardInset), Space.S4)); // GG-T3803: parallel to the card, 4 px outside it
        }
    }
}
