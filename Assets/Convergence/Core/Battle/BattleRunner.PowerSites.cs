using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Battle
{
    /// <summary>Places of power and leylines (§14.26, GG-T2441): the boost a site lends an ability cast from it, and a
    /// pincer held along one leyline. See <see cref="PowerSites"/>.</summary>
    internal sealed partial class BattleRunner
    {
        /// <summary>The fraction <paramref name="caster"/>'s <paramref name="a"/> gains from the site it stands on (0 off
        /// every site, for an item, or for an ability that neither harms nor heals), announced with a
        /// <see cref="PowerBoostEvent"/> when it is more. <paramref name="charge"/>: a foe's direct charge, whose blow is
        /// the caster's own magic roll, so it is boosted whatever its BaseDamage.</summary>
        private float PowerBoost(Unit caster, AbilityDef a, bool charge = false)
        {
            if (S.PowerSites.Count == 0 || (!charge && a.BaseDamage <= 0 && a.BaseHeal <= 0)) return 0f;
            var site = PowerSites.Under(S, caster);
            float bonus = PowerSites.AbilityBonus(site, a);
            if (bonus <= 0f) return 0f;
            Emit(new PowerBoostEvent
            {
                UnitId = caster.Id, AbilityId = a.Id, Kind = site.Kind, School = site.School, SiteIndex = S.PowerSites.IndexOf(site),
                Percent = (int)System.Math.Round(bonus * 100f), SchoolMatch = site.School is DamageType d && d == a.DamageType,
            });
            return bonus;
        }

        /// <summary>The extra a pincer's blows deal when both ends stand on one leyline (each end where it formed, an
        /// afterimage end at its afterimage), announced once for the pair; 0 otherwise.</summary>
        private float LeylinePincerBonus(Pincer p)
        {
            if (S.PowerSites.Count == 0 || p.A == p.B) return 0f;
            var line = PowerSites.SharedLeyline(S, p.A, p.APos, p.B, p.BPos);
            if (line == null) return 0f;
            Emit(new PowerBoostEvent
            {
                UnitId = p.A.Id, PartnerId = p.B.Id, Kind = PowerSiteKind.Leyline, School = line.School, SiteIndex = S.PowerSites.IndexOf(line),
                Percent = (int)System.Math.Round(BattleConfig.PowerLeylinePincerBonus * 100f), Pincer = true,
            });
            return BattleConfig.PowerLeylinePincerBonus;
        }
    }
}
