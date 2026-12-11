using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>Mana Orbs retired as progression (GG-T1811, BIBLE §3.1.0) and the unspent party pool settling into Mana Dust
    /// (GG-T676, §3.1.4.2).</summary>
    public class ManaOrbsTests
    {
        [Test]
        public void A_new_game_owns_no_orbs()
        {
            var c = Real;
            var s = Progression.NewGame(c, "T");
            Assert.That(s.OwnedOrbs, Is.EqualTo(0));
        }

        [Test]
        public void A_halcyon_find_pays_dust_and_one_wearable_piece_of_gear_a_tier_above_the_ruins_shelf()
        {
            var c = Real;
            var s = Progression.NewGame(c, "T");
            var theme = c.Campaign.Themes.First(t => t.OrbFindChance > 0f);
            var stage = theme.Stages[0];
            var rep = new BattleReport();
            int dust = DustEconomy.Have(s);
            for (int i = 0; i < 200 && !s.OrbFinds.Contains(stage); i++) ManaOrbs.AfterVictory(c, s, rep, stage, null);
            Assert.That(s.OrbFinds, Does.Contain(stage), "a find turns up within 200 victories");
            Assert.That(DustEconomy.Have(s) - dust, Is.EqualTo(ManaOrbs.HalcyonFindDust));
            var gear = rep.Items.Keys.Select(c.TryItem).Single(i => i.Type == ItemType.Equipment);
            int tier = System.Math.Min(VendorTiers.Count, VendorTiers.RegionTier(c, theme.Id) + ManaOrbs.HalcyonGearTiersAbove);
            Assert.That(VendorTiers.RarityTier(gear.Rarity), Is.LessThanOrEqualTo(tier));
            Assert.That(s.Party.Select(s.Hero).Any(h => Equipment.ProficiencyGate(c, h, gear) == null), "someone in the party can wear it");
            Assert.That(rep.OrbRewards.Single(), Does.Contain(gear.Name), "the Bonus row names it");

            var again = Progression.NewGame(c, "T");
            again.OrbRolls = 7;
            var a = ManaOrbs.HalcyonGear(c, again, theme, new Convergence.Core.Rng(42));
            Assert.That(ManaOrbs.HalcyonGear(c, again, theme, new Convergence.Core.Rng(42)), Is.SameAs(a), "seeded: the same roll picks the same piece");
        }

        [Test]
        public void Unspent_mana_settles_into_one_dust_per_whole_100_points()
        {
            Assert.That(DustEconomy.SettleMana(500), Is.EqualTo(5 * DustEconomy.DustPerOrbLeft));
            Assert.That(DustEconomy.SettleMana(599), Is.EqualTo(5 * DustEconomy.DustPerOrbLeft), "a part-100 remainder pays nothing");
            Assert.That(DustEconomy.SettleMana(99), Is.EqualTo(0));
            Assert.That(DustEconomy.SettleMana(-1), Is.EqualTo(0));
        }
    }
}
