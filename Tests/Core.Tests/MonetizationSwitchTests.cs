using System;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T3055: the per-product monetization switch. Off (both products today), no real money can be spent, the
    /// Camp has no Shard Store row, no offer shows and no season runs (so a battle earns no pass XP); on, they return.</summary>
    public class MonetizationSwitchTests
    {
        private static readonly DateTime When = new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);
        private bool wasMonetized, wasStore;

        [SetUp] public void Remember() { wasMonetized = Features.Monetized; wasStore = Features.DiamondStore; }
        [TearDown] public void Restore() { Features.Monetized = wasMonetized; Features.DiamondStore = wasStore; }

        [Test]
        public void Both_products_ship_with_the_switch_off_and_it_starts_off()
        {
            Assert.That(TestKit.Real.Products.Products, Is.Not.Empty);
            Assert.That(TestKit.Real.Products.Products.All(p => !p.Monetized), Is.True, "owner 2026-12-15: off in both products");
            Assert.That(new ProductDef().Monetized, Is.False);
        }

        [Test]
        public void Real_money_needs_both_the_product_switch_and_the_store()
        {
            Features.DiamondStore = true;
            Features.Monetized = false;
            Assert.That(Features.RealMoney, Is.False);
            Features.Monetized = true;
            Assert.That(Features.RealMoney, Is.True);
            Features.DiamondStore = false;
            Assert.That(Features.RealMoney, Is.False);
        }

        [Test]
        public void EnableAll_never_turns_monetization_on()
        {
            bool enchanter = Features.Enchanter, taming = Features.Taming, crucible = Features.Crucible, bounties = Features.Bounties,
                caravan = Features.Caravan, looks = Features.LookPresets, rename = Features.HeroRename;
            try
            {
                Features.Monetized = false;
                Features.EnableAll();
                Assert.That(Features.Monetized, Is.False);
            }
            finally
            {
                Features.Enchanter = enchanter; Features.Taming = taming; Features.Crucible = crucible; Features.Bounties = bounties;
                Features.Caravan = caravan; Features.LookPresets = looks; Features.HeroRename = rename;
            }
        }

        [Test]
        public void Off_the_camp_has_no_shard_store_row()
        {
            Features.DiamondStore = true;
            var save = new SaveData { TestMode = true, HighestClearedStage = 99 };
            Features.Monetized = false;
            Assert.That(CampMenu.Build(TestKit.Real, save, new SettingsSave()).Select(d => d.Id), Does.Not.Contain(CampMenu.Diamonds));
            Features.Monetized = true;
            Assert.That(CampMenu.Build(TestKit.Real, save, new SettingsSave()).Select(d => d.Id), Does.Contain(CampMenu.Diamonds));
        }

        [Test]
        public void Off_no_offer_shows()
        {
            var w = new AccountWallet();
            var save = new SaveData { TestMode = true, HighestClearedStage = 99 };
            Features.Monetized = true;
            Assert.That(Offers.AvailableIn(TestKit.Real, w, save, When), Is.Not.Empty, "the real offers show while monetized");
            Features.Monetized = false;
            Assert.That(Offers.AvailableIn(TestKit.Real, w, save, When), Is.Empty);
            Assert.That(TestKit.Real.OfferOrder.Any(o => Offers.Available(o, w, save, When)), Is.False);
        }

        [Test]
        public void Off_no_season_runs_and_a_win_earns_no_pass_xp()
        {
            Features.Monetized = true;
            Assert.That(SeasonPass.Current(TestKit.Real, When), Is.Not.Null, "a season runs while monetized");
            Features.Monetized = false;
            Assert.That(SeasonPass.Current(TestKit.Real, When), Is.Null);
            var s = new SaveData { Version = SaveData.CurrentVersion };
            Assert.That(SeasonPass.AfterBattle(TestKit.Real, s, new BattleReport { Victory = true, FirstClear = true }, When), Is.Zero);
            Assert.That(s.Pass?.Xp ?? 0, Is.Zero);
            Assert.That(SeasonPass.Claimable(TestKit.Real, s, new AccountWallet(), When), Is.Zero);
        }
    }
}
