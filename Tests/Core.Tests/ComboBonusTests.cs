using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3407 (§1.2.8): a win pays extra XP and gold for the battle's best combo ranks.</summary>
    public class ComboBonusTests
    {
        private static int[] Ranks(params ComboRank[] ended)
        {
            var ranks = new BattleResults().ComboRanks;
            foreach (var r in ended) ranks[(int)r]++;
            return ranks;
        }

        private static (SaveData s, BattleReport rep, BattleState b) Commit(BattlePhase phase, int[] ranks, int xp = 200, int coins = 100)
        {
            var c = Real;
            var s = Progression.NewGame(c, "Combo");
            TravelRules.SetOut(s);
            var b = BattleEngine.Create(c, BattleFactory.Build(c, s, c.CampaignStages()[0].Id, 5), new List<BattleEvent>());
            b.Phase = phase;
            b.Results.Xp = xp;
            b.Results.Coins = coins;
            b.Results.ComboRanks = ranks;
            return (s, BattleFactory.Commit(c, s, b), b);
        }

        [Test]
        public void The_table_grows_with_the_rank_and_a_D_adds_nothing()
        {
            Assert.That(ComboBonus.Of(ComboRank.None), Is.EqualTo((0, 0)));
            Assert.That(ComboBonus.Of(ComboRank.D), Is.EqualTo((0, 0)));
            Assert.That(ComboBonus.Of(ComboRank.S), Is.EqualTo((12, 8)));
            var paying = new[] { ComboRank.C, ComboRank.B, ComboRank.A, ComboRank.S, ComboRank.SS, ComboRank.SSS }.Select(ComboBonus.Of).ToList();
            for (int i = 0; i < paying.Count; i++)
            {
                Assert.That(paying[i].xp, Is.GreaterThan(i == 0 ? 0 : paying[i - 1].xp));
                Assert.That(paying[i].gold, Is.GreaterThan(i == 0 ? 0 : paying[i - 1].gold));
            }
        }

        [Test]
        public void Combos_add_up_best_first_and_only_the_best_few_count()
        {
            Assert.That(ComboBonus.Percents(Ranks(ComboRank.A, ComboRank.C)), Is.EqualTo((10, 6)));
            Assert.That(ComboBonus.Percents(Ranks(ComboRank.C, ComboRank.C, ComboRank.C, ComboRank.C, ComboRank.B, ComboRank.A)),
                Is.EqualTo((15, 9)), "A, B and one C: the other three Cs do not count");
        }

        [Test]
        public void The_sum_is_capped()
        {
            Assert.That(ComboBonus.Percents(Ranks(ComboRank.SSS, ComboRank.SSS, ComboRank.SSS)),
                Is.EqualTo((BattleConfig.ComboBonusXpCap, BattleConfig.ComboBonusGoldCap)));
        }

        [Test]
        public void Every_combo_that_ends_is_counted_at_its_rank_and_cloned_with_the_results()
        {
            var results = new BattleResults();
            var hero = new Unit { Id = 1, Team = Team.Hero, Def = new ClassDef { Id = "knight", Team = Team.Hero }, Level = 1, W = 1, H = 1 };
            var t = new ComboTracker();
            t.Credit(hero, ComboKind.Pincer, "0", "Pincer");
            var ended = t.End(results);
            t.End(results); // an empty window counts nothing
            Assert.That(results.ComboRanks[(int)ended.Rank], Is.EqualTo(1));
            Assert.That(results.ComboRanks.Sum(), Is.EqualTo(1));
            var copy = results.Clone();
            copy.ComboRanks[(int)ComboRank.S]++;
            Assert.That(results.ComboRanks[(int)ComboRank.S], Is.EqualTo(0));
        }

        [Test]
        public void A_win_pays_the_bonus_in_XP_and_gold()
        {
            var (_, rep, _) = Commit(BattlePhase.Victory, Ranks(ComboRank.A));
            Assert.That(rep.ComboBonus, Is.Not.Null);
            Assert.That((rep.ComboBonus.XpPercent, rep.ComboBonus.GoldPercent), Is.EqualTo((8, 5)));
            Assert.That((rep.ComboBonus.Xp, rep.ComboBonus.Gold), Is.EqualTo((16, 5)));
            Assert.That(rep.XpEach, Is.EqualTo(216));
            var (plainSave, plain, _) = Commit(BattlePhase.Victory, Ranks());
            Assert.That(plain.ComboBonus, Is.Null);
            Assert.That(plain.XpEach, Is.EqualTo(200));
            var (paidSave, paid, _) = Commit(BattlePhase.Victory, Ranks(ComboRank.A));
            Assert.That(paidSave.Gold - plainSave.Gold, Is.EqualTo(5));
            Assert.That(paid.Gold - plain.Gold, Is.EqualTo(5));
        }

        [TestCase(BattlePhase.Defeat)]
        [TestCase(BattlePhase.Retreated)]
        [TestCase(BattlePhase.Escaped)]
        public void Nothing_is_added_short_of_a_win(BattlePhase phase)
        {
            var (save, rep, _) = Commit(phase, Ranks(ComboRank.SSS));
            var (plainSave, plain, _) = Commit(phase, Ranks());
            Assert.That(rep.ComboBonus, Is.Null);
            Assert.That(rep.XpEach, Is.EqualTo(plain.XpEach));
            Assert.That(save.Gold, Is.EqualTo(plainSave.Gold));
        }

        [Test]
        public void A_small_battle_rounds_up_and_an_empty_one_pays_nothing()
        {
            var small = ComboBonus.For(Ranks(ComboRank.C), 10, 10);
            Assert.That((small.Xp, small.Gold), Is.EqualTo((1, 1)));
            Assert.That(ComboBonus.For(Ranks(ComboRank.SSS), 0, 0), Is.Null);
        }

        [Test]
        public void The_same_ranks_always_pay_the_same()
        {
            var ranks = Ranks(ComboRank.S, ComboRank.B, ComboRank.C);
            var a = ComboBonus.For(ranks, 137, 59);
            var b = ComboBonus.For(ranks, 137, 59);
            Assert.That((a.XpPercent, a.GoldPercent, a.Xp, a.Gold), Is.EqualTo((b.XpPercent, b.GoldPercent, b.Xp, b.Gold)));
            Assert.That((a.XpPercent, a.GoldPercent), Is.EqualTo((19, 12)));
        }
    }
}
