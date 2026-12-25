using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Battle
{
    /// <summary>
    /// Pincers from forced moves (§1.2.2, GG-T3388; owner 2026-12-16: a pushback "might actually trigger a Pincer Attack if
    /// two other heroes suddenly find themselves to the right and left of an enemy"). When the party moves a foe against its
    /// will and heroes now flank it, a Pincer Attack fires. Decisions, recorded:
    /// <list type="bullet">
    /// <item>What counts: a knockback, a pull, a magnet's or a Gravity Well's drag, a swap, a broken plate's shove, a foe
    /// carried into a pit that climbs out elsewhere. Only when the party did it: the board's own drags (tides, falling
    /// shards) and a foe moving its friends fire nothing. A drag's displacements are not forced moves: the drag's own
    /// pincer scan already covers them.</item>
    /// <item>When: once the whole attack is over (the ability and its board effects, or the pincer chain), on where everyone
    /// ended up, so a foe never leaves between two hits. Only pincers holding a foe that was moved fire, never one that
    /// merely stood there.</item>
    /// <item>It is not the turn's pincer. It comes from an action, so it marks nobody as having acted, spends no time and
    /// leaves the free move free; the drag still fires its own. Otherwise the clever push would cost the party its slide.</item>
    /// <item>It is a chain: the push is the first link, so its pincer starts at chain index 1 (or carries on the chain that
    /// pushed the foe). The combo credits a ChainLink rather than a Pincer, and its mana and kill XP take the chain bonus:
    /// setting it up took a push and two placed heroes.</item>
    /// <item>A foe is caught by a push once per action, so shoves that set off shoves always end.</item>
    /// </list>
    /// No Rng draw of its own: replay-safe. This class is the hero bot's look-ahead; the runner's half is below.
    /// </summary>
    public static class PushPincer
    {
        /// <summary>What each foe a push drops into a pincer is worth to the hero bot: a trapped foe on a drag's scale.</summary>
        public const float TrappedValue = 10f;
        /// <summary>The share of it a spell with a cast time keeps: the foe may have moved by the time it lands.</summary>
        public const float CastTimeShare = 0.3f;

        /// <summary>What the pincers <paramref name="a"/>'s forced moves would close are worth. A swap is priced by
        /// <c>HeroBot.SwapValue</c> instead. Pure: it moves the units' <c>Pos</c> to look and puts them back.</summary>
        public static float Value(BattleState s, Unit caster, AbilityDef a, Coord anchor)
        {
            if (s == null || caster == null || a == null || caster.Team != Team.Hero) return 0f;
            bool well = GravityWell.Is(a);
            if (a.Knockback <= 0 && a.Pull <= 0 && a.Magnetizes <= 0 && !well) return 0f;
            var moved = new HashSet<Unit>();
            float v;
            if (a.Magnetizes > 0)
            {
                var undo = Magnetize.Simulate(s, a, caster, anchor);
                try { foreach (var (u, pos, _) in undo) if (u.Pos != pos) moved.Add(u); v = Caught(s, caster, moved); }
                finally { Magnetize.Restore(undo); }
            }
            else if (well)
            {
                var undo = GravityWell.Simulate(s, a, anchor);
                try { foreach (var (u, _) in undo) if (u.Team == Team.Enemy) moved.Add(u); v = Caught(s, caster, moved); }
                finally { GravityWell.Restore(undo); }
            }
            else
            {
                var undo = new List<(Unit u, Coord from)>();
                try
                {
                    foreach (var t in TargetResolver.Collect(s, a, caster, anchor))
                    {
                        if (t.Team != Team.Enemy || !t.Alive || Dies(a, caster, t)) continue;
                        var from = t.Pos;
                        undo.Add((t, from));
                        if (Shove(s, caster, t, a) && t.Pos != from) moved.Add(t);
                    }
                    v = Caught(s, caster, moved);
                }
                finally { for (int i = undo.Count - 1; i >= 0; i--) undo[i].u.Pos = undo[i].from; }
            }
            return a.Kind == AbilityKind.Spell && a.CastTime > 0f ? v * CastTimeShare : v;
        }

        /// <summary>Moves <paramref name="t"/> as the ability's knockback and pull would. False when it ends in a pit, whose
        /// landing tile is drawn at random.</summary>
        private static bool Shove(BattleState s, Unit caster, Unit t, AbilityDef a)
        {
            if (t.WontBudge || AnchorStance.Holds(s, t, caster)) return true;
            if (a.Knockback > 0 && !BattleRunner.PlateGuards(t, BattleRunner.SideOf(t, caster)) && caster.Pos.StepToward(t.Pos) is Coord away)
                for (int i = 0; i < a.Knockback; i++)
                {
                    var next = t.Pos + away;
                    if (RegionBoard.IsPitFor(s, next, t)) return false;
                    if (!s.FreeToEnterFor(next, t)) break;
                    t.Pos = next;
                }
            for (int i = 0; i < a.Pull && !caster.IsAdjacentTo(t); i++)
            {
                if (!(t.Pos.StepToward(caster.Pos) is Coord dir)) break;
                var next = t.Pos + dir;
                if (RegionBoard.IsPitFor(s, next, t)) return false;
                if (!s.FreeToEnterFor(next, t)) break;
                t.Pos = next;
            }
            return true;
        }

        /// <summary>The ability's own hit fells the foe, so nobody is left to pincer.</summary>
        private static bool Dies(AbilityDef a, Unit caster, Unit t) =>
            a.BaseDamage > 0 && t.Hp <= (int)Math.Round(Formulas.SpellDamage(a, t, false) * Formulas.CasterPower(a, caster) * caster.OutgoingDamageMultiplier);

        private static float Caught(BattleState s, Unit caster, HashSet<Unit> moved)
        {
            if (moved.Count == 0) return 0f;
            float v = 0f;
            foreach (var p in PincerDetector.Detect(s, Team.Hero, caster))
            {
                if (!Holds(p, moved) || PincerPlanner.PincerValue(s, p) <= 0f) continue;
                foreach (var o in p.Opponents)
                    if (o.Alive && !o.IsCorpse && !BattleEngine.IsArmored(s, o)) v += TrappedValue;
            }
            return v;
        }

        /// <summary>Is one of <paramref name="moved"/> (still alive) among the foes <paramref name="p"/> traps?</summary>
        public static bool Holds(Pincer p, ICollection<Unit> moved) => p.Opponents.Exists(o => o.Alive && moved.Contains(o));
    }

    internal sealed partial class BattleRunner
    {
        /// <summary>Foes the party moved in the attack now resolving, waiting for it to end.</summary>
        private readonly List<Unit> pushedFoes = new List<Unit>();
        /// <summary>Who moved the last of them: the pincer order starts from this unit.</summary>
        private Unit pusher;
        /// <summary>Foes a push already dropped into a pincer this action.</summary>
        private readonly HashSet<Unit> pushTrapped = new HashSet<Unit>();
        /// <summary>Hero pincers so far in this action's chain: a push pincer carries on from it.</summary>
        private int chainLinks;
        /// <summary>How deep in resolving abilities the runner is: a triggered one inside another waits for the outer one.</summary>
        private int abilityDepth;

        /// <summary>A new action, or an arrival on the timeline, starts a new chain.</summary>
        private void ResetPushPincers() { pushTrapped.Clear(); chainLinks = 0; }

        /// <summary><paramref name="by"/> just moved <paramref name="t"/> against its will.</summary>
        private void NotePush(Unit by, Unit t)
        {
            if (PreviewOnly || by == null || by.Team != Team.Hero || t == null || t.Team != Team.Enemy || t.IsMarker || !t.Alive) return;
            pusher = by;
            if (!pushTrapped.Contains(t) && !pushedFoes.Contains(t)) pushedFoes.Add(t);
        }

        /// <summary>The attack is over: any foe the party moved in it that heroes now flank is pincered.</summary>
        private void ResolvePushPincers()
        {
            if (pushedFoes.Count == 0 || pincerDepth > 0 || abilityDepth > 0) return;
            var moved = pushedFoes.FindAll(u => u.Alive && u.OnBoard && u.Team == Team.Enemy);
            pushedFoes.Clear();
            if (moved.Count == 0 || S.IsOver) return;
            ResolvePincers(Team.Hero, pusher.Alive && pusher.OnBoard ? pusher : null, pushed: moved);
        }
    }
}
