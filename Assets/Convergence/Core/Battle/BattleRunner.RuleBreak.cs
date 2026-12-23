using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Battle
{
    /// <summary>A finale boss broke a standard rule (§14.9, GG-T234). <see cref="Arrived"/> marks the entrance banner
    /// naming the rule and its counterplay; every other one marks the rule biting.</summary>
    public sealed class RuleBrokenEvent : BattleEvent
    {
        public int UnitId; public RuleBreak Rule; public bool Arrived;
        /// <summary>The banner's id, worded ui:rulebreak/&lt;id&gt; filled from <see cref="Args"/> like an AnnounceEvent's (GG-T3197).</summary>
        public string Id; public (string Token, object Value)[] Args = System.Array.Empty<(string, object)>();
        public override string ToString() => $"RuleBroken {UnitId} {Rule}{(Arrived ? " arrives" : "")}";
    }

    /// <summary>Rule-break queries shared by the engine and the bot (§14.9).</summary>
    public static class RuleBreakRules
    {
        /// <summary>Row pincers an AxisWard turns aside; the last of them shatters it.</summary>
        public const int AxisWardCracks = 3;
        /// <summary>A GravityStamp boss stamps on every Nth own turn…</summary>
        public const int StampEvery = 2;
        /// <summary>…dragging every hero within this many tiles (Manhattan)…</summary>
        public const int StampReach = 3;
        /// <summary>…this many tiles toward itself.</summary>
        public const int StampPull = 2;

        /// <summary>Does <paramref name="target"/>'s ward turn aside a hero pincer whose attackers stand at <paramref name="a"/>
        /// and <paramref name="b"/>? A side-to-side (same row) pincer glances off until the ward has cracked
        /// <see cref="AxisWardCracks"/> times; a top-to-bottom pincer always lands.</summary>
        public static bool WardsPincer(Unit target, Coord a, Coord b) =>
            target != null && target.RuleBreak == RuleBreak.AxisWard && target.RuleBreakCount < AxisWardCracks && a.Y == b.Y;

        /// <summary>Undying: does a thrall that lets <paramref name="boss"/> rise still stand? Any other living foe, or only those
        /// carrying its class's <see cref="ClassDef.UndyingKin"/> tag (GG-T3723: the Hierarch's Choir).</summary>
        public static bool HasThrall(BattleState s, Unit boss) => s.Units.Exists(e => Raises(e, boss));

        /// <summary>Is <paramref name="u"/> a thrall of a living Undying boss that has not risen yet? For the bot.</summary>
        public static bool IsThrall(BattleState s, Unit u) =>
            s.Units.Exists(b => b.Alive && b.Team == Team.Enemy && b.RuleBreak == RuleBreak.Undying && b.RuleBreakCount == 0 && Raises(u, b));

        private static bool Raises(Unit e, Unit boss) =>
            e != boss && e.Alive && e.Team == Team.Enemy && !e.IsMarker
            && (string.IsNullOrEmpty(boss.Def.UndyingKin) || e.Def.HasTag(boss.Def.UndyingKin));

        /// <summary>Is this own turn (already counted in <see cref="Unit.TurnsTaken"/>) a stamp turn?</summary>
        public static bool StampDue(Unit u) => u.RuleBreak == RuleBreak.GravityStamp && u.TurnsTaken > 0 && u.TurnsTaken % StampEvery == 0;
    }

    internal sealed partial class BattleRunner
    {
        /// <summary>Foes whose ward turned aside the pincer resolving now: they take no attacker or supporter strike.</summary>
        private readonly HashSet<Unit> wardedThisPincer = new HashSet<Unit>();

        private static void ArmRuleBreak(Unit u, RuleBreak r)
        {
            if (u != null) u.RuleBreak = r;
        }

        /// <summary>The entrance banner for every rule-breaker among <paramref name="spawned"/>.</summary>
        private void AnnounceRuleBreaks(List<int> spawned)
        {
            if (spawned == null) return;
            foreach (var id in spawned)
            {
                var u = S.UnitById(id);
                if (u == null || u.RuleBreak == RuleBreak.None) continue;
                Emit(new RuleBrokenEvent { UnitId = u.Id, Rule = u.RuleBreak, Arrived = true, Id = RuleBreaks.BannerId(u.RuleBreak), Args = new (string, object)[] { ("name", Ref(u)) } });
            }
        }

        private void RuleBroken(Unit u, string id, params (string Token, object Value)[] args) => Emit(new RuleBrokenEvent { UnitId = u.Id, Rule = u.RuleBreak, Id = id, Args = args });

        /// <summary>Start of a mobile rule-breaker's own turn: MireSwap and GravityStamp bite here. True = the turn is over
        /// (the battle ended or the boss fell).</summary>
        private bool RuleBreakBeforeTurn(Unit enemy)
        {
            if (enemy.RuleBreak == RuleBreak.MireSwap) MireSwap(enemy);
            else if (RuleBreakRules.StampDue(enemy)) GravityStamp(enemy);
            return S.IsOver || !enemy.Alive;
        }

        /// <summary>End of a rule-breaker's own turn: TwinTurn's second turn, GravityStamp's warning.</summary>
        private void RuleBreakAfterTurn(Unit enemy)
        {
            if (S.IsOver || !enemy.Alive || enemy.IsImmobile) return;
            if (enemy.RuleBreak == RuleBreak.TwinTurn && !EnemyPlanner.HeroAdjacent(S, enemy)) TwinTurn(enemy);
            else if (enemy.RuleBreak == RuleBreak.GravityStamp && (enemy.TurnsTaken + 1) % RuleBreakRules.StampEvery == 0)
                Callout("stamps-next-turn", enemy.Id, ("name", Ref(enemy)));
        }

        /// <summary>TwinTurn: a second march and strike — no cast, trap or brain trick, and its buffs don't tick twice.</summary>
        private void TwinTurn(Unit enemy)
        {
            RuleBroken(enemy, "marches-again", ("name", Ref(enemy)));
            Emit(new TurnStartedEvent { UnitId = enemy.Id });
            MarchEnemy(enemy);
            if (!enemy.Alive || S.IsOver) return;
            EnemyAttack(enemy);
            if (CheckEnd() || !enemy.Alive) return;
            TurnWalls(enemy);
        }

        /// <summary>MireSwap: cornered (a hero beside it), it trades tiles with the ally standing farthest from any hero.</summary>
        private void MireSwap(Unit boss)
        {
            if (!MovesItself(boss) || !EnemyPlanner.HeroAdjacent(S, boss)) return;
            if (RootsHold(boss, boss.Pos)) return; // GG-T912
            Unit best = null; int bestD = -1;
            foreach (var e in S.Living(Team.Enemy))
            {
                if (e == boss || e.IsRooted || e.IsCorpse || e.IsEgg || !Budges(e) || EnemyPlanner.HeroAdjacent(S, e)) continue;
                int d = int.MaxValue;
                foreach (var h in S.Living(Team.Hero)) d = Math.Min(d, e.DistanceTo(h));
                if (d > bestD) { bestD = d; best = e; }
            }
            if (best == null) return;
            RuleBroken(boss, "trades-places", ("name", Ref(boss)), ("ally", Ref(best)));
            SwapPlaces(boss, best);
        }

        /// <summary>GravityStamp: every hero within reach (and not already beside it) is dragged toward the boss, nearest first.</summary>
        private void GravityStamp(Unit boss)
        {
            RuleBroken(boss, "stamps", ("name", Ref(boss)));
            var pulled = new List<Unit>();
            foreach (var h in S.Living(Team.Hero))
                if (!boss.IsAdjacentTo(h) && boss.DistanceTo(h) <= RuleBreakRules.StampReach) pulled.Add(h);
            pulled.Sort((a, b) => boss.DistanceTo(a) != boss.DistanceTo(b) ? boss.DistanceTo(a).CompareTo(boss.DistanceTo(b)) : a.Id.CompareTo(b.Id));
            foreach (var h in pulled)
                if (h.Alive && boss.Alive && !S.IsOver) Pull(boss, h, RuleBreakRules.StampPull);
        }

        /// <summary>AxisWard: called as a hero pincer resolves — each warded foe turns this pincer aside and cracks.</summary>
        private void WardPincer(Pincer p, Team team)
        {
            wardedThisPincer.Clear();
            if (team != Team.Hero) return;
            foreach (var o in p.Opponents)
            {
                if (!o.Alive || !RuleBreakRules.WardsPincer(o, p.APos, p.BPos)) continue;
                wardedThisPincer.Add(o);
                o.RuleBreakCount++;
                int left = RuleBreakRules.AxisWardCracks - o.RuleBreakCount;
                Emit(new DamagedEvent { TargetId = o.Id, SourceId = p.A.Id, Amount = 0, Hit = HitKind.Normal, Type = DamageType.Physical, HpAfter = o.Hp, NoteId = "warded" });
                if (left > 0) RuleBroken(o, "ward-glances", ("name", Ref(o)), ("left", left));
                else RuleBroken(o, "ward-shatters", ("name", Ref(o)));
            }
        }

        /// <summary>Undying: the first fall while a thrall still stands (<see cref="RuleBreakRules.HasThrall"/>) is refused — it rises at half HP, debuffs shed.</summary>
        private bool DefiesDeath(Unit u)
        {
            if (u.RuleBreak != RuleBreak.Undying || u.RuleBreakCount > 0 || u.Team != Team.Enemy) return false;
            if (!RuleBreakRules.HasThrall(S, u)) return false;
            u.RuleBreakCount = 1;
            u.Hp = u.HalfMaxHp;
            u.LoneLowestHp = u.Hp; // GG-T3779: the refused blow marked 0, which no later harm could beat
            RemoveBuffsWhere(u, b => b.Def.Kind == BuffKind.Debuff, "rose");
            RuleBroken(u, "refuses-to-fall", ("name", Ref(u)));
            Emit(new HealedEvent { TargetId = u.Id, SourceId = u.Id, Amount = u.Hp, HpAfter = u.Hp });
            return true;
        }
    }
}
