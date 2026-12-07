using Convergence.Core.Bot;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Battle
{
    /// <summary>
    /// Prone (GG-T2440, the stealthy kits' Prone; the owner's "certain moves like 'Prone' make a character unattackable,
    /// because their tile is flipped for that round"): a Self / Auto skill that lays a <see cref="Content.BuffDef.Hides"/>
    /// buff on the hero. Its tile turns face down until its next command starts (<see cref="Content.BuffDef.EndsOnAction"/>),
    /// and meanwhile no foe targets, pincers or catches it (<see cref="Unit.IsProne"/>). This class prices a cast for the
    /// hero bot: worth it only when the blows coming at the hero before it acts again would kill it.
    /// </summary>
    public static class Prone
    {
        /// <summary>What lying prone is worth to the bot: <see cref="LethalValue"/> when <see cref="Incoming"/> would kill
        /// <paramref name="hero"/>, else 0 (it is never cast for its own sake).</summary>
        public const float LethalValue = 30f;

        public static float Value(BattleState s, Unit hero)
        {
            if (s == null || hero == null || !hero.Alive || hero.IsProne) return 0f;
            return Incoming(s, hero) >= hero.Hp ? LethalValue : 0f;
        }

        /// <summary>The damage the foes' next actions should deal <paramref name="hero"/>: every foe charge locked on it
        /// (<see cref="Formulas.ExpectedCharge"/>), plus a blow (<see cref="Formulas.ExpectedPhysical"/>) from each foe that
        /// can reach it this turn and would pick it (<see cref="EnemyPlanner.PickTarget"/>). Reads state only, no Rng.</summary>
        public static float Incoming(BattleState s, Unit hero)
        {
            float sum = 0f;
            foreach (var e in s.Timeline)
            {
                if (!SmokeVanish.LockedOn(e, hero)) continue;
                var caster = s.UnitById(e.OwnerId);
                if (caster != null) sum += Formulas.ExpectedCharge(s.Content.TryAbility(e.AbilityId), caster, hero);
            }
            foreach (var f in s.LivingList(Team.Enemy))
            {
                if (f.IsCorpse || f.IsNeutral || s.CastEntryOf(f.Id) != null || !HeroBot.Threatens(s, f, hero)) continue;
                if (EnemyPlanner.PickTarget(s, f) == hero) sum += Formulas.ExpectedPhysical(f, hero);
            }
            return sum;
        }
    }
}
