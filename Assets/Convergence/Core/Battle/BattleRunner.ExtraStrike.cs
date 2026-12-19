using System;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Battle
{
    /// <summary>
    /// GG-T3262 (Grant Extra Attack, epic GG-T3238 decisions 7 and 8): the ExtraStrike passive. Lent in the Prep phase,
    /// each stack (several supporters add, capped at <see cref="BattleConfig.PassiveMaxExtraStrikes"/>; a further one
    /// announces Capped) gives the attacker one more strike on every trapped foe, right after its own blow on that foe in
    /// the Blows phase: physical, at the passive's Magnitude x the blow's damage, <see cref="AttackEvent.IsExtra"/>, under
    /// the pincer-blow rules (never dodged, can crit with the lent crit, Cheer!'s accuracy counts). Whatever the weapon's
    /// strike count, a landed extra strike from the plated side knocks exactly one pip through <see cref="StripPips"/>
    /// (AbilityId "passive:&lt;id&gt;"); a miss strips none and a flank hit goes to the body. The loan clears with the
    /// crit loan once the attackers have struck.
    /// </summary>
    internal sealed partial class BattleRunner
    {
        /// <summary>The PlateHitEvent.AbilityId of the extra strike being struck now (null for any other blow).</summary>
        private string extraStrikeSource;

        /// <summary>Lends one ExtraStrike stack to <paramref name="attacker"/>, up to the cap. A stack past the cap does
        /// nothing (its announcement was already marked Capped by <see cref="ExtraStrikesCapped"/>).</summary>
        private static void LendExtraStrike(Unit attacker, float magnitude, PassiveDef passive)
        {
            if (!attacker.Alive || magnitude <= 0f || attacker.SupportExtraStrikes >= BattleConfig.PassiveMaxExtraStrikes) return;
            attacker.SupportExtraStrikes++;
            attacker.SupportExtraStrikeDamage = Math.Max(attacker.SupportExtraStrikeDamage, Math.Min(1f, magnitude));
            attacker.SupportExtraStrikeSource = passive != null ? "passive:" + passive.Id : null;
        }

        /// <summary>True when this ExtraStrike lend would add nothing: its attacker already holds the cap.</summary>
        private static bool ExtraStrikesCapped(Unit attacker) =>
            attacker.SupportExtraStrikes >= BattleConfig.PassiveMaxExtraStrikes;

        /// <summary>The attacker's lent extra strikes on <paramref name="target"/>, struck right after its own pincer blow
        /// on that foe. <paramref name="mult"/> is the blow's own multiplier (bond, shard, focus...); each extra strike
        /// lands at it x the lent Magnitude.</summary>
        private void ExtraStrikes(Unit attacker, Unit target, float mult)
        {
            int n = Math.Min(attacker.SupportExtraStrikes, BattleConfig.PassiveMaxExtraStrikes);
            if (n <= 0 || attacker.SupportExtraStrikeDamage <= 0f) return;
            var outer = extraStrikeSource;
            extraStrikeSource = attacker.SupportExtraStrikeSource;
            try
            {
                for (int i = 0; i < n; i++)
                {
                    if (S.IsOver || !attacker.Alive || !target.Alive || wardedThisPincer.Contains(target)) break;
                    Strike(attacker, target, mult * attacker.SupportExtraStrikeDamage, BlowKind.Pincer, followUp: true, extra: true);
                }
            }
            finally { extraStrikeSource = outer; }
        }

        /// <summary>Ends the ExtraStrike loan (with the crit loan, after the Blows phase).</summary>
        private static void ClearExtraStrikes(Unit u)
        {
            u.SupportExtraStrikes = 0;
            u.SupportExtraStrikeDamage = 0f;
            u.SupportExtraStrikeSource = null;
        }
    }
}
