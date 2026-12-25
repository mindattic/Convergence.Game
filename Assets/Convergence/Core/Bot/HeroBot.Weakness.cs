using System;
using System.Collections.Generic;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Bot
{
    /// <summary>
    /// GG-T3408 (epic GG-T3399): HeroBot and weaknesses. A kind's weaknesses are known after its first defeat (GG-T3497), in an
    /// earlier battle (<see cref="KnowsKind"/>) or in this one. An ability that hits a known weakness is worth a little more than
    /// its damage; on a kind not known yet, one that shares the board or a later wave with more of its kind, a cheap ability is
    /// worth trying in an element the bot has not tried on it, or to fell the first of them. Only a preference on top of the
    /// damage estimate, which reads the true multiplier for every foe as it always has. Weights are hand-tuned feel (GOLDEN RULE).
    /// </summary>
    public sealed partial class HeroBot
    {
        /// <summary>A hit on a known weakness, beyond its damage.</summary>
        public const float WeakHitWorth = 2f;
        /// <summary>Learning about a kind the party will meet again: enough to break a near tie, never to beat a pincer.</summary>
        public const float ProbeWorth = 1.5f;
        /// <summary>Under the Life rules a probe is cheap only while its caster keeps this share of its Life.</summary>
        public const float ProbeLifeFloor = 0.6f;

        /// <summary>Does the party know this kind's weaknesses from before the battle (the host reads its save's Bestiary)?
        /// Null: only what this battle teaches.</summary>
        public Func<ClassDef, bool> KnowsKind;

        /// <summary>The elements already thrown at each kind this battle, so an unanswered probe is not repeated.</summary>
        private readonly HashSet<(string kind, DamageType type)> probed = new HashSet<(string, DamageType)>();
        private StageDef probedStage;
        private long probedClock;

        private bool WeaknessKnown(BattleState s, ClassDef d) =>
            d.RevealResistances || s.Results.Kills.ContainsKey(d.Id) || (KnowsKind != null && KnowsKind(d));

        /// <summary>What <paramref name="a"/>'s element is worth on foe <paramref name="t"/> beyond the damage it does.</summary>
        private float WeaknessValue(BattleState s, Unit caster, AbilityDef a, Unit t, bool kills, List<Unit> targets)
        {
            if (t.Def == null) return 0f;
            if (WeaknessKnown(s, t.Def))
            {
                if (HitRead.Of(t, a.DamageType) != HitEffectiveness.Weak) return 0f;
                float fills = TurnRules.UsesAbilityCurrency(s)
                    ? AbilityCurrencySegmentWorth * BattleConfig.WeakHitCharge / BattleConfig.AbilityCurrencySegmentPoints * PoolHeadroom(s) : 0f;
                return WeakHitWorth + fills;
            }
            // One lesson a kind, however many of it the shape catches.
            if (targets.Find(u => u.Team == t.Team && u.Def?.Id == t.Def.Id) != t) return 0f;
            bool untried = a.DamageType != DamageType.Physical && !(SameBattle(s) && probed.Contains((t.Def.Id, a.DamageType)));
            return (kills || untried) && ProbeIsCheap(s, caster, a) && MeetsAgain(s, t) ? ProbeWorth : 0f;
        }

        /// <summary>Can the party spare <paramref name="a"/>? Never an item. Under Momentum a segment is left after it; under the
        /// Life rules the caster keeps half its casts and <see cref="ProbeLifeFloor"/> of its Life; with the old pool a skill is
        /// free and a spell waits for a full pool.</summary>
        private static bool ProbeIsCheap(BattleState s, Unit caster, AbilityDef a)
        {
            if (a.Kind == AbilityKind.Item) return false;
            if (TurnRules.UsesAbilityCurrency(s))
                return s.SpendableAbilityCurrency - TurnRules.AbilityCurrencyPrice(s, a) * BattleConfig.AbilityCurrencySegmentPoints >= BattleConfig.AbilityCurrencySegmentPoints;
            if (!LifeRules.On) return a.Kind != AbilityKind.Spell || s.PartyAbilityCurrencyFull;
            int most = BattleConfig.HeroCastsPerBattle;
            return (most <= 0 || (caster.AbilityCasts + 1) * 2 <= most)
                && caster.Hp - LifeRules.LifeCostHp(a, caster) >= caster.MaxHp * ProbeLifeFloor;
        }

        /// <summary>Is there another of <paramref name="t"/>'s kind on the board or in a wave still to come?</summary>
        private static bool MeetsAgain(BattleState s, Unit t)
        {
            foreach (var e in s.LivingList(Team.Enemy))
                if (e != t && !e.IsCorpse && e.Def?.Id == t.Def.Id) return true;
            if (s.Stage != null)
                for (int w = s.Wave + 1; w < s.Stage.Waves.Count; w++)
                    foreach (var e in s.Stage.Waves[w].Enemies)
                        if (string.Equals(e.Class, t.Def.Id, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private bool SameBattle(BattleState s) => s.Stage == probedStage && s.Clock >= probedClock;

        /// <summary>Remembers the element <paramref name="u"/> throws at each foe kind it reaches.</summary>
        private void NoteProbe(BattleState s, UseSlotCommand u)
        {
            if (!SameBattle(s)) probed.Clear();
            probedStage = s.Stage;
            probedClock = s.Clock;
            var caster = s.UnitById(u.HeroId);
            var a = caster == null ? null : BattleEngine.SlotAbility(s, caster, u.Slot);
            if (a == null || a.BaseDamage <= 0) return;
            void Note(Coord anchor)
            {
                foreach (var t in TargetResolver.Collect(s, a, caster, anchor))
                    if (t.Team == Team.Enemy && t.Def != null) probed.Add((t.Def.Id, a.DamageType));
            }
            if (u.Targets != null && u.Targets.Count > 0) foreach (var c in u.Targets) Note(c);
            else Note(u.Target);
        }
    }
}
