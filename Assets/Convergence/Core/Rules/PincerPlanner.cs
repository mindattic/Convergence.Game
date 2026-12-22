using System;
using System.Collections.Generic;
using Convergence.Core.Battle;
using Convergence.Core.Content;

namespace Convergence.Core.Rules
{
    /// <summary>What a <see cref="PincerPlan"/> achieves (GG-T306).</summary>
    public enum PincerPlanKind { None, Complete, Setup, Support }

    /// <summary>A planned walk for a pincer-capable unit: the steps (each enters an empty tile or swaps with the occupant),
    /// what it achieves and its score.</summary>
    public sealed class PincerPlan
    {
        public List<Coord> Path = new List<Coord>();
        public PincerPlanKind Kind;
        public float Score;
        public Coord End;
        /// <summary>Units the walk swaps with (the occupant of an entered tile takes the tile just left), in order.</summary>
        public List<int> Swapped = new List<int>();
        public override string ToString() => $"{Kind} {Score:0.0} via [{string.Join(" ", Path)}]";
    }

    /// <summary>
    /// The shared pincer planner (bible §14.1.3, GG-T306). A unit with the Pincer keyword (heroes, Sentient enemies, tamed
    /// monsters: <see cref="Unit.CanPincer"/>) does not only line itself up: it searches every walk it can make this turn —
    /// up to its steps, each entering an empty tile or <b>swapping</b> with the one-tile unit standing there (friend or foe,
    /// exactly like a hero drag, §1.1) — and scores the board each walk leaves:
    /// <list type="number">
    /// <item><b>Complete</b>: it is now an end of a pincer with live opponents (worth each opponent, plus every supporter's
    /// own <see cref="SupportDef"/> effect, so an ally swapped into a chain counts).</item>
    /// <item><b>Setup</b>: no pincer yet, but it stands at one end of an opponent line whose far end is open and a
    /// pincer-capable ally can reach that tile on its next action.</item>
    /// <item><b>Support</b>: it (or the ally it swapped) joins the chain of an ally pincer already on the board.</item>
    /// </list>
    /// A walk that leaves it, or any ally, trapped in an opponent pincer is penalised. Pure and deterministic: it moves
    /// units' <c>Pos</c> to look and restores them, never draws from the Rng, and walks are tried in a fixed order
    /// (<see cref="Coord.Cardinals"/>; the first of equal scores wins). Bounded: at most <see cref="MaxSearchSteps"/> steps
    /// (4 × 3 × 3 = 52 walks at most per unit).
    /// </summary>
    public static class PincerPlanner
    {
        public const int MaxSearchSteps = 3;

        // Score weights (§14.1.3 cheat sheet).
        public const float OpponentValue = 10f, WeakOpponentBonus = 3f, SetupBase = 6f, SetupPerOpponent = 1f,
            SupportJoinFactor = 0.6f, TrappedSelfPenalty = 40f, TrappedAllyPenalty = 12f, StepCost = 0.25f, SwapCost = 0.25f,
            TrapStepPenalty = 8f;

        /// <summary>GG-T904 (§14.24): a foe's set-up is worth this much more per Rooted, unarmored hero in the line - a pinned
        /// hero can't be dragged out before an ally closes the far end. Kept below the gap to a Complete pincer (10 vs 6 + 1 + 2.5)
        /// so a pincer it can close now still wins over a single pinned set-up.</summary>
        public const float PinnedOpponentBonus = 2.5f;

        /// <summary>The best walk for <paramref name="mover"/> of at most <paramref name="maxSteps"/> steps (capped at
        /// <see cref="MaxSearchSteps"/>); the empty walk is always a candidate. Kind None when nothing is worth it.</summary>
        public static PincerPlan Plan(BattleState s, Unit mover, int maxSteps)
        {
            if (mover == null) return new PincerPlan();
            var best = new PincerPlan { End = mover.Pos };
            if (!mover.Alive || !mover.CanPincer || mover.IsMultiTile || mover.IsSnakeMember) return best;
            int depth = Math.Max(0, Math.Min(maxSteps, MaxSearchSteps));
            int trappedBefore = TrappedAllies(s, mover.Team, out _, mover);
            var origin = mover.Pos;
            var path = new List<Coord>();
            var swapped = new List<int>();
            var undo = new List<(Unit u, Coord at)>();
            float bestScore = float.NegativeInfinity;

            void Consider()
            {
                var (kind, score) = Evaluate(s, mover, trappedBefore);
                score -= StepCost * path.Count + SwapCost * swapped.Count;
                if (kind == PincerPlanKind.None) return;
                if (score > bestScore + 0.001f)
                {
                    bestScore = score;
                    best = new PincerPlan { Path = new List<Coord>(path), Kind = kind, Score = score, End = mover.Pos, Swapped = new List<int>(swapped) };
                }
            }

            void Walk(int left)
            {
                Consider();
                if (left <= 0) return;
                foreach (var d in Coord.Cardinals)
                {
                    var next = mover.Pos + d;
                    if (!s.Walkable(next) || path.Contains(next) || next == origin) continue;
                    var occ = s.UnitAt(next);
                    if (occ != null && !Swappable(occ, mover, mover.Pos)) continue;
                    if (occ != null && occ.IsHero && mover.Team == Team.Enemy && !BattleConfig.EnemyPincerSwapsHeroes) continue;
                    if (mover.Team == Team.Hero && s.TrapAt(next) != null) continue; // traps bite the hero team only
                    if (s.Region.Rules.Count > 0 && RegionBoard.DangerAt(s, next, mover) > 0f) continue; // GG-T359: no walk through a rule's hazard
                    var from = mover.Pos;
                    undo.Add((mover, from));
                    if (occ != null) { undo.Add((occ, occ.Pos)); occ.Pos = from; swapped.Add(occ.Id); }
                    mover.Pos = next;
                    path.Add(next);
                    Walk(left - 1);
                    path.RemoveAt(path.Count - 1);
                    if (occ != null) { swapped.RemoveAt(swapped.Count - 1); var o = undo[undo.Count - 1]; o.u.Pos = o.at; undo.RemoveAt(undo.Count - 1); }
                    var m = undo[undo.Count - 1]; m.u.Pos = m.at; undo.RemoveAt(undo.Count - 1);
                }
            }

            try { Walk(depth); }
            finally
            {
                for (int i = undo.Count - 1; i >= 0; i--) undo[i].u.Pos = undo[i].at;
                mover.Pos = origin;
            }
            return best;
        }

        /// <summary>The occupant of a tile a walk may enter by swapping: one tile big, alive, not a snake member, remains,
        /// corpse or neutral (§1.1: the same units a hero drag slides through, minus the ones a foe has no business moving).</summary>
        public static bool Swappable(Unit occ, Unit mover) =>
            occ != null && occ != mover && occ.Alive && !occ.WontBudge && !occ.IsRooted && !occ.IsCorpse && !occ.IsNeutral; // GG-T891: never a Heavy one; GG-T920: nor a Rooted one

        /// <summary><see cref="Swappable(Unit, Unit)"/> for a step in from <paramref name="from"/> (the mover's tile): a standing
        /// wall on that side refuses it, any team's (GG-T3288).</summary>
        public static bool Swappable(Unit occ, Unit mover, Coord from) => Swappable(occ, mover) && !ArmorWalls.Blocks(occ, from);

        /// <summary>Scores the board as it stands (the mover already on its candidate tile).</summary>
        public static (PincerPlanKind kind, float score) Evaluate(BattleState s, Unit mover, int trappedBefore)
        {
            var team = mover.Team;
            bool boardWide = mover.IsCommandable; // a hero's drop resolves every hero pincer; a foe or a tamed beast only its own
            float complete = 0f, support = 0f;
            foreach (var p in PincerDetector.Detect(s, team, mover))
            {
                bool mine = p.A == mover || p.B == mover;
                float v = PincerValue(s, p);
                if (v <= 0f) continue;
                if (mine || boardWide) complete += v;
                else if (p.SupportersA.Contains(mover) || p.SupportersB.Contains(mover)) support += SupportJoinFactor * SupportWorth(s, mover, p); // GG-T3269: with its passives
            }
            int trapped = TrappedAllies(s, team, out bool selfTrapped, mover);
            float danger = TrappedAllyPenalty * Math.Max(0, trapped - trappedBefore);
            var brain = mover.Def?.Brain ?? Brain.Hunter;
            if (selfTrapped && !(team == Team.Enemy && (brain == Brain.Berserker || brain == Brain.Bomber))) danger += TrappedSelfPenalty;

            if (complete > 0f) return (PincerPlanKind.Complete, complete + support - danger);
            float setup = SetupValue(s, mover);
            if (setup > 0f) return (PincerPlanKind.Setup, setup + support - danger);
            if (support > 0f) return (PincerPlanKind.Support, support - danger);
            return (PincerPlanKind.None, -danger);
        }

        /// <summary>A pincer's worth: each live, unarmored opponent, more for a weak one, plus every supporter's effect.</summary>
        public static float PincerValue(BattleState s, Pincer p)
        {
            float v = 0f;
            foreach (var o in p.Opponents)
            {
                if (!o.Alive || o.IsCorpse || BattleEngine.IsArmored(s, o)) continue;
                v += OpponentValue + (o.HpFraction < 0.4f ? WeakOpponentBonus : 0f);
            }
            if (v <= 0f) return 0f;
            foreach (var su in p.SupportersA) v += SupportWorth(s, su, p);
            foreach (var su in p.SupportersB) if (!p.SupportersA.Contains(su)) v += SupportWorth(s, su, p);
            return v;
        }

        /// <summary>GG-T3269 (epic GG-T3238 decision 18): a supporter's class support effect (<see cref="SupportWorth(Unit)"/>)
        /// plus every passive it lends this pincer (<see cref="PassiveWorth"/>), priced by the board.</summary>
        public static float SupportWorth(BattleState s, Unit sup, Pincer p) => SupportWorth(sup) + PassiveWorth(s, sup, p);

        // GG-T3269 passive weights: hand-tuned feel on SupportWorth's scale (a class support is worth 2..5), not damage math.
        public const float PassivePip = 1.5f, PassiveBreak = 1f, PassiveExtraStrikePerFoe = 4f, PassiveAccuracyPoint = 0.1f,
            PassiveDebuff = 1.5f, PassiveCancel = 2f, PassiveThreat = 1.5f, PassiveFlat = 1f, PassiveWard = 2.5f;

        /// <summary>
        /// GG-T3269 (decision 18): what the passives <paramref name="sup"/> lends (its class's <see cref="ClassDef.Passives"/>)
        /// are worth to this pincer, read off the board. ExtraStrike: a share of a blow per trapped foe plus a pip on each
        /// yielding wall facing the attacker (0 past <see cref="BattleConfig.PassiveMaxExtraStrikes"/> earlier stacks).
        /// Accuracy: the hit points it wins back from the attacker's Blind and from each Agile trapped foe's Evasion (0 past
        /// <see cref="BattleConfig.PassiveMaxAccuracy"/>). Hone: each weapon debuff on the attacker, plus the honed buff. Status
        /// (Mark): each trapped foe's protection or ward it cancels, plus the extra damage taken. Sunder: each pip it knocks off
        /// a yielding wall facing the attacker, 0 on an unyielding one or an open side. Cleanse: each debuff on the attacker.
        /// Buff: a ward flat; a buff that wards statuses (Steady) flat plus each living foe able to inflict one. Aura: like a
        /// Mana support, 0 when the meter is full or the team is not the party's. An attacker or a dead supporter lends nothing.
        /// Pure: no Rng, no state change.
        /// </summary>
        public static float PassiveWorth(BattleState s, Unit sup, Pincer p)
        {
            var c = s?.Content;
            if (c == null || p == null || sup == null || !sup.Alive || sup == p.A || sup == p.B) return 0f;
            var ids = sup.Def?.Passives;
            if (ids == null || ids.Count == 0) return 0f;
            var attacker = p.AttackerOf(sup);
            if (attacker == null || !attacker.Alive) return 0f;
            float v = 0f;
            foreach (var id in ids)
            {
                var sd = c.TryPassive(id)?.Support;
                if (sd != null) v += PassiveEffectWorth(s, sd, sup, attacker, p);
            }
            return v;
        }

        private static float PassiveEffectWorth(BattleState s, SupportDef sd, Unit sup, Unit attacker, Pincer p)
        {
            var c = s.Content;
            float m = sd.Magnitude, v = 0f;
            switch (sd.Effect)
            {
                case SupportEffect.ExtraStrike:
                    if (m <= 0f || PriorLent(s, p, sup, attacker, SupportEffect.ExtraStrike, true) >= BattleConfig.PassiveMaxExtraStrikes) return 0f;
                    foreach (var o in LiveTrapped(p, attacker))
                    {
                        v += PassiveExtraStrikePerFoe * Math.Min(1f, m);
                        v += WallWorth(o, attacker, 1);
                    }
                    return v;
                case SupportEffect.Accuracy:
                {
                    float room = Math.Max(0f, BattleConfig.PassiveMaxAccuracy - PriorLent(s, p, sup, attacker, SupportEffect.Accuracy, false));
                    float lend = Math.Min(Math.Max(0f, m), room);
                    if (lend <= 0f) return 0f;
                    float acc = attacker.AccuracyMultiplier, blindGain = 0f;
                    if (acc < 1f)
                    {
                        float hit = MathUtil.Clamp(Formulas.HitPercent(attacker.Effective) * acc, 5f, 95f);
                        blindGain = MathUtil.Clamp(hit + lend, 5f, 95f) - hit;
                    }
                    foreach (var o in LiveTrapped(p, attacker))
                    {
                        float evade = o.Def != null && o.Def.HasTag(ClassDef.AgileTag) ? Formulas.Evasion(o) * BattleConfig.AgilePincerEvasionFactor : 0f;
                        v += PassiveAccuracyPoint * (blindGain + Math.Min(lend, Math.Max(0f, evade)));
                    }
                    return v;
                }
                case SupportEffect.Hone:
                    foreach (var b in attacker.Buffs) if (b.Def != null && b.Def.WeaponDebuff) v += PassiveDebuff;
                    return v + (c.TryBuff(sd.Buff) != null ? PassiveFlat : 0f);
                case SupportEffect.Status:
                {
                    var buff = c.TryBuff(sd.Buff);
                    if (buff == null) return 0f;
                    float chance = MathUtil.Clamp01(m);
                    foreach (var o in LiveTrapped(p, attacker))
                    {
                        float w = Math.Max(0f, buff.IncomingDamageMultiplier - 1f) * OpponentValue;
                        foreach (var b in o.Buffs) if (b.Def != null && buff.Cancels.Contains(b.Def.Id)) w += PassiveCancel;
                        v += chance * w;
                    }
                    return v;
                }
                case SupportEffect.Sunder:
                {
                    int pips = Math.Max(0, Math.Min(BattleConfig.PassiveMaxSunderPips, (int)Math.Round(m)));
                    foreach (var o in LiveTrapped(p, attacker)) v += WallWorth(o, attacker, pips);
                    return v;
                }
                case SupportEffect.Cleanse:
                    foreach (var b in attacker.Buffs) if (b.Def != null && b.Def.Kind == BuffKind.Debuff) v += PassiveDebuff;
                    return v;
                case SupportEffect.Buff:
                {
                    var buff = c.TryBuff(sd.Buff);
                    if (buff == null) return 0f;
                    if (buff.Wards.Count > 0 || buff.Braces)
                    {
                        v = PassiveFlat;
                        foreach (var foe in s.Living(sup.Team.Opposite()))
                            if (Inflicts(c, foe, buff.Wards)) v += PassiveThreat;
                        return v;
                    }
                    return buff.IncomingDamageMultiplier < 1f ? PassiveWard : PassiveFlat;
                }
                case SupportEffect.AbilityCurrency when LifeRules.On: // GG-T3722: a small heal, nothing for a hero at full Life
                    return sup.Team != Team.Hero || attacker.Hp >= attacker.MaxHp ? 0f : 2f + 10f * LifeRules.ChargeShare(LifeRules.SupportPoints(m));
                case SupportEffect.AbilityCurrency:
                    return sup.Team != Team.Hero || s.PartyAbilityCurrencyFull ? 0f : 2f + m / 25f;
                default:
                    return 0f;
            }
        }

        /// <summary>The live, non-corpse trapped foes of <paramref name="attacker"/>'s pincer.</summary>
        private static IEnumerable<Unit> LiveTrapped(Pincer p, Unit attacker)
        {
            foreach (var o in p.Opponents)
                if (o.Alive && !o.IsCorpse && o.Team != attacker.Team) yield return o;
        }

        /// <summary>What knocking <paramref name="pips"/> off <paramref name="o"/>'s wall facing <paramref name="attacker"/> is
        /// worth: <see cref="PassivePip"/> each (more when it breaks the wall); 0 on an open side or an unyielding wall.</summary>
        private static float WallWorth(Unit o, Unit attacker, int pips)
        {
            if (pips <= 0 || !o.HasPlate) return 0f;
            var w = o.WallOn(BattleRunner.SideOf(o, attacker));
            if (w == null || w.Unyielding) return 0f;
            return Math.Min(pips, w.Pips) * PassivePip + (pips >= w.Pips ? PassiveBreak : 0f);
        }

        /// <summary>What the supporters lending before <paramref name="sup"/> (the Prep order, A's then B's) already lend
        /// <paramref name="attacker"/> through <paramref name="effect"/>: stacks when <paramref name="count"/>, else magnitude.</summary>
        private static float PriorLent(BattleState s, Pincer p, Unit sup, Unit attacker, SupportEffect effect, bool count)
        {
            float lent = 0f;
            var order = new List<Unit>(p.SupportersA);
            foreach (var u in p.SupportersB) if (!order.Contains(u)) order.Add(u);
            foreach (var u in order)
            {
                if (u == sup) break;
                if (!u.Alive || u == p.A || u == p.B || p.AttackerOf(u) != attacker || u.Def?.Passives == null) continue;
                foreach (var id in u.Def.Passives)
                {
                    var sd = s.Content.TryPassive(id)?.Support;
                    if (sd != null && sd.Effect == effect) lent += count ? 1f : sd.Magnitude;
                }
            }
            return lent;
        }

        /// <summary>Can <paramref name="foe"/> put any of <paramref name="statuses"/> on a hero: its class's abilities'
        /// ApplyBuff, or its on-hit buff.</summary>
        private static bool Inflicts(ContentDb c, Unit foe, List<string> statuses)
        {
            if (statuses == null || statuses.Count == 0 || foe.Def == null) return false;
            if (foe.Def.OnHitBuff != null && statuses.Contains(foe.Def.OnHitBuff)) return true;
            if (foe.Def.Abilities != null)
                foreach (var id in foe.Def.Abilities)
                {
                    var a = c.TryAbility(id);
                    if (a == null) continue;
                    if (a.ApplyBuff != null && statuses.Contains(a.ApplyBuff)) return true;
                }
            return false;
        }

        /// <summary>What one supporter brings to a pincer, by its class's support effect (§1.2.3) — the planner's reason to
        /// put a healer behind an attacker rather than a second striker.</summary>
        public static float SupportWorth(Unit u)
        {
            var sd = PincerDetector.SupportOf(u);
            float m = sd.Magnitude;
            switch (sd.Effect)
            {
                case SupportEffect.Strike: return 2f + 4f * m;            // 0.5 → 4
                case SupportEffect.Heal: return 2f + 10f * m;             // 0.12 → 3.2
                case SupportEffect.Buff: return 3f;
                case SupportEffect.Haste: return 2f + m;                  // 1 s → 3
                case SupportEffect.AbilityCurrency: return LifeRules.On ? 2f + 10f * LifeRules.ChargeShare(LifeRules.SupportPoints(m)) : 2f + m / 25f;
                case SupportEffect.Cleanse: return 2f;
                case SupportEffect.Crit: return 2f + 6f * m;              // +25% → 3.5
                case SupportEffect.Cast: return 2f + 4f * m;
                case SupportEffect.Status: return 2f + 3f * m;            // 40% → 3.2
                case SupportEffect.Pushback: return 2f + 2f * m;          // 0.5 s → 3
                case SupportEffect.Volley: return 2f + 4f * m + (sd.Buff != null ? 3f * sd.Chance : 0f); // 30% + 50% → 4.7
                default: return 2f;
            }
        }

        /// <summary>
        /// Setup: the mover stands at one end of an unbroken line of opponents whose far end is an open tile (empty, or held
        /// by a one-tile unit a pincer-capable ally could swap out) that such an ally can reach on its next action. A foe's
        /// set-up gains <see cref="PinnedOpponentBonus"/> per Rooted hero in the line (GG-T904).
        /// </summary>
        public static float SetupValue(BattleState s, Unit mover)
        {
            float best = 0f;
            bool pinFoe = mover.Team == Team.Enemy; // GG-T904: foes prefer the hero a tree golem has rooted
            foreach (var d in Coord.Cardinals)
            {
                int n = 0, pinned = 0; bool real = false;
                var c = mover.Pos + d;
                while (BattleState.InBounds(c))
                {
                    var occ = s.UnitAt(c);
                    if (occ == null || occ.IsNeutral || occ.Team == mover.Team) break;
                    n++;
                    if (!occ.IsCorpse && !BattleEngine.IsArmored(s, occ))
                    {
                        real = true;
                        if (pinFoe && occ.IsRooted) pinned++; // GG-T904: a Rooted hero stays put for the ally to close on
                    }
                    c = c + d;
                }
                if (n == 0 || !real || !s.Walkable(c)) continue;
                var at = s.UnitAt(c);
                if (at != null && (at.Team != mover.Team || !Swappable(at, mover))) continue;
                if (at != null && at.CanPincer) continue; // it would already be a pincer
                foreach (var ally in s.Units)
                {
                    if (!ally.Alive || ally == mover || ally == at || ally.Team != mover.Team || !ally.CanPincer || ally.IsMultiTile) continue;
                    int reach = NextReach(s, ally);
                    if (reach <= 0 || ally.Pos.Manhattan(c) > reach) continue;
                    best = Math.Max(best, SetupBase + SetupPerOpponent * n + PinnedOpponentBonus * pinned);
                    break;
                }
            }
            return best;
        }

        /// <summary>How far an ally can walk on its next action: a foe or tamed beast its MoveRange; a commanded hero that
        /// may still act this window the drag that fits it, else a full drag next window.</summary>
        private static int NextReach(BattleState s, Unit ally)
        {
            if (ally.IsImmobile) return 0;
            if (ally.IsCommandable)
            {
                int r = BattleEngine.MaxDragSteps(s);
                return r == int.MaxValue ? 99 : Math.Max(r, 1);
            }
            return Math.Max(0, ally.Def.MoveRange);
        }

        /// <summary>Allies of <paramref name="team"/> standing trapped in an opponent pincer right now (and whether the mover is).</summary>
        public static int TrappedAllies(BattleState s, Team team, out bool moverTrapped, Unit mover)
        {
            moverTrapped = false;
            var other = team.Opposite();
            var seen = new HashSet<Unit>();
            foreach (var p in PincerDetector.Detect(s, other, null))
                foreach (var o in p.Opponents)
                    if (o.Alive && seen.Add(o) && o == mover) moverTrapped = true;
            return seen.Count;
        }
    }
}
