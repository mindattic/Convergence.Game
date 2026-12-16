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
    /// <summary>GG-T2625: replaying a cleared stage pays its full XP, gold and drop-table rolls every time, on a fresh battle
    /// seed, at the stage's own recommended level; first-clear-only rewards (milestone item, the next stage's unlock, first-clear
    /// Dust, chapter crawls, a quest's credit) never pay twice, while replays still count for Defeat/Bring quests and the Bestiary.</summary>
    public class ReplayTests
    {
        const string Drop = "mat_frog_gland";

        static SaveData Veterans(ContentDb c, string name)
        {
            var s = Progression.NewGame(c, name);
            s.Caravan.Remove(CaravanUpgrades.MedicWagon);
            // Level 30 against a first-region stage: no catch-up multiplier and no level-up between the two fights.
            foreach (var id in s.Party) { var h = s.Hero(id); h.TotalXp = Formulas.TotalXpForLevel(30); h.Hp = 0; }
            return s;
        }

        /// <summary>A won battle on <paramref name="stageId"/> whose results are the given gold, XP, drops and kills.</summary>
        static BattleState Win(ContentDb c, SaveData s, string stageId, int seed, int coins = 0, int xp = 0,
            Dictionary<string, int> items = null, Dictionary<string, int> kills = null)
        {
            TravelRules.SetOut(s);
            var st = BattleEngine.Create(c, BattleFactory.Build(c, s, stageId, seed), new List<BattleEvent>());
            st.Phase = BattlePhase.Victory;
            st.Results.Coins = coins;
            st.Results.Xp = xp;
            if (items != null) foreach (var kv in items) st.Results.Items[kv.Key] = kv.Value;
            if (kills != null) foreach (var kv in kills) st.Results.Kills[kv.Key] = kv.Value;
            return st;
        }

        static int TotalXp(SaveData s) => s.Party.Sum(id => s.Hero(id).TotalXp);

        [Test]
        public void A_replay_pays_full_xp_gold_drops_and_bestiary_kills_every_time()
        {
            var c = Real;
            var s = Veterans(c, "Replay1");
            var stage = c.Campaign.Themes[0].Stages[0];
            Assert.That(c.TryItem(Drop), Is.Not.Null, "the test's drop is a real item");

            var payouts = new List<(BattleReport rep, int xpGained, int dropsGained)>();
            for (int run = 0; run < 3; run++)
            {
                int xpBefore = TotalXp(s), dropsBefore = s.Count(Drop);
                var rep = BattleFactory.Commit(c, s, Win(c, s, stage, 100 + run, coins: 40, xp: 30,
                    items: new Dictionary<string, int> { [Drop] = 1 }, kills: new Dictionary<string, int> { ["wolf00"] = 2 }));
                payouts.Add((rep, TotalXp(s) - xpBefore, s.Count(Drop) - dropsBefore));
                s.Camped = true;
            }

            Assert.That(payouts[0].rep.FirstClear, Is.True);
            for (int run = 1; run < payouts.Count; run++)
            {
                var (rep, xpGained, dropsGained) = payouts[run];
                Assert.That(rep.FirstClear, Is.False, "replay " + run + " is no first clear");
                Assert.That(rep.Gold, Is.EqualTo(40), "replay " + run + " pays the full gold");
                Assert.That(rep.XpEach, Is.EqualTo(30), "replay " + run + " pays the full XP");
                Assert.That(xpGained, Is.EqualTo(payouts[0].xpGained).And.GreaterThan(0), "replay " + run + " XP matches the first clear's");
                Assert.That(dropsGained, Is.EqualTo(1), "replay " + run + " keeps its drop-table roll");
            }
            Assert.That(s.Bestiary["wolf00"].Defeated, Is.EqualTo(6), "every replay's kills reach the Bestiary");
        }

        [Test]
        public void A_replay_rolls_on_its_own_seed_at_the_stages_own_recommended_level()
        {
            var c = Real;
            var s = Veterans(c, "Replay2");
            var stage = c.Campaign.Themes[0].Stages[0];
            int level = BattleFactory.Build(c, s, stage, 1).RecommendedLevel;
            BattleFactory.Commit(c, s, Win(c, s, stage, 1));
            s.Camped = true;
            s.HighestClearedStage = c.CampaignStages().Count - 2; // far along the campaign, party at 30

            var a = BattleFactory.Build(c, s, stage, 11);
            var b = BattleFactory.Build(c, s, stage, 22);
            Assert.That(a.Seed, Is.EqualTo(11), "a replay plays on the seed it was given");
            Assert.That(b.Seed, Is.EqualTo(22), "each replay rolls a fresh seed, not the first clear's");
            Assert.That(a.RecommendedLevel, Is.EqualTo(level), "a replay fields the stage's own level, not the party's or the frontier's");
            Assert.That(b.RecommendedLevel, Is.EqualTo(level));
        }

        [Test]
        public void First_clear_rewards_never_pay_twice()
        {
            var c = Real;
            var s = Veterans(c, "Replay3");
            var theme = c.Campaign.Themes.First(t => t.MilestoneReward != null && t.Stages.Count > 0);
            var last = theme.Stages[theme.Stages.Count - 1];
            s.HighestClearedStage = c.CampaignStages().FindIndex(x => x.Id == last) - 1;

            var first = BattleFactory.Commit(c, s, Win(c, s, last, 5));
            s.Camped = true;
            int milestoneItems = s.Count(theme.MilestoneReward);
            Assert.That(first.FirstClear, Is.True);
            Assert.That(first.Milestone, Is.EqualTo(theme.Name), "the first full clear pays the milestone");
            Assert.That(milestoneItems, Is.GreaterThan(0));
            Assert.That(first.DustEarned - first.AbilityCurrencyDust, Is.EqualTo(DustEconomy.DustPerVictory + DustEconomy.FirstClearDustBonus));
            int highest = s.HighestClearedStage;

            var replay = BattleFactory.Commit(c, s, Win(c, s, last, 6));
            Assert.That(replay.FirstClear, Is.False);
            Assert.That(replay.Milestone, Is.Null, "the milestone pays once");
            Assert.That(replay.MilestoneItem, Is.Null);
            Assert.That(s.Count(theme.MilestoneReward), Is.EqualTo(milestoneItems), "no second milestone item");
            Assert.That(replay.UnlockedStage, Is.Null, "the next stage unlocks once");
            Assert.That(s.HighestClearedStage, Is.EqualTo(highest));
            Assert.That(replay.DustEarned - replay.AbilityCurrencyDust, Is.EqualTo(DustEconomy.DustPerVictory), "no first-clear Dust bonus on a replay");
        }

        [Test]
        public void A_chapter_crawl_plays_once_however_often_its_stage_is_replayed()
        {
            var c = Real;
            var s = Veterans(c, "Replay4");
            var (chapter, stage) = Storylines.ChapterCrawls(c).First(x => c.TryStage(x.Stage) != null);
            BattleFactory.Commit(c, s, Win(c, s, stage, 1));
            s.Camped = true;
            Assert.That(Story.ChapterDue(c, s), Is.SameAs(chapter), "the first clear makes the chapter due");
            Story.MarkChapterSeen(c, s, chapter);

            BattleFactory.Commit(c, s, Win(c, s, stage, 2));
            Assert.That(Story.ChapterDue(c, s), Is.Not.SameAs(chapter), "a replay never brings the crawl back");
        }

        [Test]
        public void Replays_count_for_stage_pinned_defeat_and_bring_quests()
        {
            var c = Real;
            var s = Veterans(c, "Replay5");
            var wolves = c.TryQuest("q_wells_wolves");
            var glands = c.TryQuest("q_frog_glands");
            Assert.That(wolves?.Objective.Stage, Is.Not.Null, "q_wells_wolves is stage-pinned");
            var pinned = wolves.Objective.Stage;

            // The pinned stage (and the quests' unlock) cleared first, with no wolf felled and no gland found.
            foreach (var id in new[] { wolves.Unlock, glands.Unlock, pinned }.Distinct())
            {
                BattleFactory.Commit(c, s, Win(c, s, id, 1));
                s.Camped = true;
            }
            Assert.That(Quests.Start(c, s, wolves.Id).Ok, Is.True);
            Assert.That(Quests.Start(c, s, glands.Id).Ok, Is.True);

            BattleFactory.Commit(c, s, Win(c, s, pinned, 2, kills: new Dictionary<string, int> { [wolves.Objective.Id] = wolves.Objective.Count },
                items: new Dictionary<string, int> { [glands.Objective.Id] = glands.Objective.Count }));
            s.Camped = true;
            Assert.That(Quests.State(c, s, wolves), Is.EqualTo(QuestState.Ready), "a replay's kills count for a stage-pinned Defeat");
            Assert.That(Quests.State(c, s, glands), Is.EqualTo(QuestState.Ready), "a replay's drops count for a Bring");
        }

        [Test]
        public void A_clear_stage_quest_pays_once_and_a_replay_never_credits_it_again()
        {
            var c = Real;
            var s = Veterans(c, "Replay6");
            var q = c.TryQuest("q_travel_light");
            Assert.That(q?.Objective.Kind, Is.EqualTo(QuestObjectiveKind.ClearStage));
            BattleFactory.Commit(c, s, Win(c, s, q.Unlock, 1));
            s.Camped = true;
            if (q.Objective.MaxHeroes > 0) while (s.Party.Count > q.Objective.MaxHeroes) s.Party.RemoveAt(s.Party.Count - 1);
            Assert.That(Quests.Start(c, s, q.Id).Ok, Is.True);

            BattleFactory.Commit(c, s, Win(c, s, q.Objective.Id, 2));
            s.Camped = true;
            Assert.That(Quests.State(c, s, q), Is.EqualTo(QuestState.Ready));
            var paid = Quests.TurnIn(c, s, q.Id);
            Assert.That(paid.Ok, Is.True, paid.Message);
            int gold = s.Gold;

            var replay = BattleFactory.Commit(c, s, Win(c, s, q.Objective.Id, 3));
            Assert.That(replay.QuestProgress, Is.Empty, "a done quest takes no credit from a replay");
            Assert.That(s.Quests.Active.ContainsKey(q.Id), Is.False);
            Assert.That(s.Gold, Is.EqualTo(gold + replay.Gold), "the quest's reward isn't paid again");
            s.Camped = true;
            Assert.That(Quests.TurnIn(c, s, q.Id).Ok, Is.False, "nothing left to hand in");
        }
    }
}
