using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T1462: the season pass: XP from play only, tiers, free and premium claims, premium from the pass product
    /// or Shards, a new season starting over, seasons.json validation and the v32 save migration.</summary>
    public class SeasonPassTests
    {
        private static readonly DateTime When = new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

        private static SeasonDef Season => SeasonPass.Current(Real, When);

        // GG-T3055: the pass exists only in a monetized product; these tests exercise it with the switch on.
        private bool wasMonetized;
        [SetUp] public void MonetizedOn() { wasMonetized = Features.Monetized; Features.Monetized = true; }
        [TearDown] public void MonetizedBack() => Features.Monetized = wasMonetized;

        private static SaveData Fresh() => new SaveData { Version = SaveData.CurrentVersion };

        private static List<CosmeticDef> RealCosmetics() =>
            Cosmetics.Parse(File.ReadAllText(Path.Combine(ContentDir, "..", "UI", "cosmetics.json")), out _);

        [Test]
        public void Real_seasons_json_is_valid_against_content_store_and_cosmetics()
        {
            Assert.That(Real.SeasonOrder, Is.Not.Empty);
            var p = new List<string>();
            SeasonContent.Validate(Real, p);
            Assert.That(p, Is.Empty);
            Assert.That(SeasonPass.Validate(Real, RealCosmetics()), Is.Empty);
            Assert.That(Season, Is.Not.Null);
            Assert.That(Season.ProductId, Is.EqualTo(StoreCatalog.SeasonPassS1Id));
        }

        [Test]
        public void Validation_catches_bad_tiers_rewards_and_cosmetics()
        {
            var db = new ContentDb();
            db.Items["mat_iron_ore"] = new ItemDef { Id = "mat_iron_ore", Type = ItemType.CraftingMaterial };
            db.SeasonOrder.Add(new SeasonDef
            {
                Id = "bad", Name = "Bad", ProductId = "nope", PremiumShards = 0, XpPerWin = 0, XpPerCrucibleWave = 1,
                Tiers =
                {
                    new SeasonTierDef { Xp = 100, Free = new SeasonRewardDef(), Premium = new SeasonRewardDef { Item = "mat_iron_ore" } },
                    new SeasonTierDef { Xp = 100, Free = new SeasonRewardDef { Gold = 5 }, Premium = new SeasonRewardDef { Cosmetic = "frame_silver" } },
                },
            });
            var p = new List<string>();
            SeasonContent.Validate(db, p);
            Assert.That(p, Has.Some.Contains("PremiumShards"));
            Assert.That(p, Has.Some.Contains("XpPerWin"));
            Assert.That(p, Has.Some.Contains("pays nothing"));
            Assert.That(p, Has.Some.Contains("Count go together"));
            Assert.That(p, Has.Some.Contains("must rise"));
            var meta = SeasonPass.Validate(db, RealCosmetics());
            Assert.That(meta, Has.Some.Contains("not a non-consumable store product"));
            Assert.That(meta, Has.Some.Contains("frame_silver"));
            Assert.That(meta, Has.Some.Contains("no season tier pays it"));
        }

        [Test]
        public void Battles_earn_xp_from_wins_first_clears_and_crucible_waves_only()
        {
            var s = Fresh();
            var season = Season;
            Assert.That(SeasonPass.AfterBattle(Real, s, new BattleReport { Victory = true }, When), Is.EqualTo(season.XpPerWin));
            Assert.That(SeasonPass.AfterBattle(Real, s, new BattleReport { Victory = true, FirstClear = true }, When),
                Is.EqualTo(season.XpPerWin + season.XpFirstClear));
            Assert.That(SeasonPass.AfterBattle(Real, s, new BattleReport { Escaped = true }, When), Is.EqualTo(0));
            Assert.That(SeasonPass.AfterBattle(Real, s, new BattleReport { Crucible = true, CrucibleWaves = 4 }, When),
                Is.EqualTo(4 * season.XpPerCrucibleWave));
            Assert.That(s.Pass.Season, Is.EqualTo(season.Id));
            Assert.That(s.Pass.Xp, Is.EqualTo(2 * season.XpPerWin + season.XpFirstClear + 4 * season.XpPerCrucibleWave));
        }

        [Test]
        public void Free_rewards_need_the_tier_and_pay_once()
        {
            var s = Fresh();
            var season = SeasonPass.Sync(Real, s, When);
            Assert.That(SeasonPass.CantClaim(Real, s, null, 1, PassTrack.Free, When), Does.StartWith("Reach tier"));
            s.Pass.Xp = season.Tiers[0].Xp;
            Assert.That(SeasonPass.Tier(season, s.Pass.Xp), Is.EqualTo(1));
            int gold = s.Gold;
            var r = SeasonPass.Claim(Real, s, null, 1, PassTrack.Free, When);
            Assert.That(r, Is.Not.Null);
            Assert.That(s.Gold, Is.EqualTo(gold + r.Gold));
            Assert.That(SeasonPass.Claim(Real, s, null, 1, PassTrack.Free, When), Is.Null, "claimed once");
            Assert.That(SeasonPass.CantClaim(Real, s, null, 1, PassTrack.Free, When), Is.EqualTo("Already claimed"));
        }

        [Test]
        public void Premium_needs_the_pass_product_from_the_store_grant()
        {
            var s = Fresh();
            var season = SeasonPass.Sync(Real, s, When);
            s.Pass.Xp = season.Tiers.Last().Xp;
            var w = new AccountWallet();
            Assert.That(SeasonPass.CantClaim(Real, s, w, 1, PassTrack.Premium, When), Is.EqualTo("Needs the premium pass"));
            Assert.That(AccountWallets.Grant(w, "tx-pass", season.ProductId, When, "GooglePlay", out _), Is.EqualTo(GrantOutcome.Granted));
            Assert.That(SeasonPass.IsPremium(w, season), Is.True);
            int n = SeasonPass.ClaimAll(Real, s, w, When);
            Assert.That(n, Is.EqualTo(2 * season.Tiers.Count));
            foreach (var id in season.Tiers.Select(t => t.Premium.Cosmetic).Where(id => id != null))
                Assert.That(StoreCatalog.OwnsCosmetic(w, id), Is.True, id);
            Assert.That(s.Pass.Xp, Is.EqualTo(season.Tiers.Last().Xp), "money never moves XP");
        }

        [Test]
        public void Premium_can_be_bought_with_shards_once_and_the_store_then_wont_sell_it()
        {
            var season = Season;
            var w = new AccountWallet { Diamonds = season.PremiumShards - 1 };
            Assert.That(SeasonPass.BuyPremiumWithShards(w, season, When), Is.False);
            w.Diamonds = season.PremiumShards + 5;
            Assert.That(SeasonPass.BuyPremiumWithShards(w, season, When), Is.True);
            Assert.That(w.Diamonds, Is.EqualTo(5));
            Assert.That(SeasonPass.IsPremium(w, season), Is.True);
            Assert.That(SeasonPass.BuyPremiumWithShards(w, season, When), Is.False, "already premium");
            Assert.That(StoreCatalog.CanBuy(w, StoreCatalog.Of(season.ProductId)), Is.False);
        }

        [Test]
        public void A_new_season_starts_the_pass_over_and_none_open_leaves_it()
        {
            var db = new ContentDb();
            var tiers = new List<SeasonTierDef> { new SeasonTierDef { Xp = 10, Free = new SeasonRewardDef { Gold = 1 }, Premium = new SeasonRewardDef { Gold = 2 } } };
            db.SeasonOrder.Add(new SeasonDef { Id = "a", EndUtc = When, XpPerWin = 10, XpPerCrucibleWave = 1, Tiers = tiers });
            db.SeasonOrder.Add(new SeasonDef { Id = "b", StartUtc = When.AddDays(1), XpPerWin = 10, XpPerCrucibleWave = 1, Tiers = tiers });
            var s = Fresh();
            SeasonPass.AfterBattle(db, s, new BattleReport { Victory = true }, When.AddHours(-1));
            SeasonPass.Claim(db, s, null, 1, PassTrack.Free, When.AddHours(-1));
            Assert.That(s.Pass.ClaimedFree, Is.EquivalentTo(new[] { 1 }));
            Assert.That(SeasonPass.AfterBattle(db, s, new BattleReport { Victory = true }, When.AddHours(1)), Is.EqualTo(0), "between seasons");
            Assert.That(s.Pass.Season, Is.EqualTo("a"));
            SeasonPass.AfterBattle(db, s, new BattleReport { Victory = true }, When.AddDays(2));
            Assert.That(s.Pass.Season, Is.EqualTo("b"));
            Assert.That(s.Pass.Xp, Is.EqualTo(10));
            Assert.That(s.Pass.ClaimedFree, Is.Empty);
        }

        [Test]
        public void A_save_without_a_pass_loads_an_empty_one()
        {
            var s = new SaveData { Pass = null };
            SaveSync.Sync(s);
            Assert.That(s.Pass, Is.Not.Null);
            Assert.That(s.Pass.Xp, Is.EqualTo(0));
            Assert.That(s.Pass.ClaimedFree, Is.Empty);
            Assert.That(s.Pass.ClaimedPremium, Is.Empty);
        }
    }
}
