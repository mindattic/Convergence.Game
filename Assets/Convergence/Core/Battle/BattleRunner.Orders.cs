using System.Collections.Generic;
using Convergence.Core.Content;

namespace Convergence.Core.Battle
{
    /// <summary>
    /// The Commander's orders (§9.2.2, GG-T1465). An order is a free action: no orbs, no clock, no hero's turn, and the
    /// party's window stays open. It spends the wave's charge and resolves through a mechanic that already exists: Rally a
    /// party tempo effect, Hold Protection on every hero, Focus a mark the pincer reads, Regroup the swap.
    /// </summary>
    internal sealed partial class BattleRunner
    {
        /// <summary>Every order id the engine resolves and how it is aimed; orders.json may hold only these (OrderValidator).</summary>
        public static readonly IReadOnlyDictionary<string, OrderTarget> OrderTargets = new Dictionary<string, OrderTarget>
        {
            ["rally"] = OrderTarget.None,
            ["hold"] = OrderTarget.None,
            ["focus"] = OrderTarget.Foe,
            ["regroup"] = OrderTarget.HeroPair,
        };

        private void DoOrder(OrderCommand cmd)
        {
            var refusal = BattleEngine.OrderRefusal(S, cmd);
            if (refusal != null) { Emit(new OrderRefusedEvent { OrderId = cmd.OrderId, Reason = refusal }); return; }
            var def = C.TryOrder(cmd.OrderId);
            int issuedAt = ev.Count;
            switch (def.Id)
            {
                case "rally":
                    AddTempo("order:rally", BattleConfig.RallyTempo, BattleConfig.RallyTurns);
                    break;
                case "hold":
                    var prot = C.TryBuff(BattleConfig.ShieldBuffId);
                    if (prot != null)
                        foreach (var h in S.LivingList(Team.Hero))
                            if (h.OnBoard) ApplyBuff(h, prot, BattleConfig.HoldTurns);
                    break;
                case "focus":
                    MarkFocus(S.UnitById(cmd.Targets[0]));
                    break;
                case "regroup":
                    // A swap that can't happen (rooted, too heavy, unwalkable ground) refuses the order and spends nothing.
                    if (!SwapPlaces(S.UnitById(cmd.Targets[0]), S.UnitById(cmd.Targets[1])))
                    {
                        Emit(new OrderRefusedEvent { OrderId = cmd.OrderId, Reason = "Won't budge" });
                        return;
                    }
                    break;
            }
            if (S.OrdersSpentWave != S.Wave) { S.OrdersSpentWave = S.Wave; S.OrdersSpent = 0; }
            S.OrdersSpent++;
            if (!PreviewOnly) ev.Insert(issuedAt, new OrderIssuedEvent { OrderId = def.Id, Targets = new List<int>(cmd.Targets), ChargesLeft = S.OrderCharges });
            CheckEnd(); // a trap sprung by Regroup can down a hero
        }

        private void MarkFocus(Unit foe)
        {
            if (S.FocusId != foe.Id) ClearFocus();
            S.FocusId = foe.Id;
            S.FocusTurnsLeft = BattleConfig.FocusTurns;
            Emit(new FocusMarkedEvent { UnitId = foe.Id, Turns = S.FocusTurnsLeft });
        }

        private void ClearFocus()
        {
            if (S.FocusId < 0) return;
            int id = S.FocusId;
            S.FocusId = -1;
            S.FocusTurnsLeft = 0;
            Emit(new FocusClearedEvent { UnitId = id });
        }

        /// <summary>At the party's turn boundary the mark counts down; it also ends once its foe is down.</summary>
        private void TickFocus()
        {
            if (S.FocusId < 0) return;
            if (!(S.UnitById(S.FocusId) is Unit foe) || !foe.Alive || --S.FocusTurnsLeft <= 0) ClearFocus();
        }

        /// <summary>A pincer blow on the focused foe deals <see cref="BattleConfig.FocusBonus"/> more.</summary>
        private float FocusMultiplier(Unit target) =>
            S.FocusId >= 0 && target.Id == S.FocusId && target.Alive ? 1f + BattleConfig.FocusBonus : 1f;
    }
}
