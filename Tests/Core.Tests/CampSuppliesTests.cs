using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T2616 (§34.3): Camp Kits: earned on region entry, milestone stages and rare replay drops, capped at 3,
    /// spent to place a camp, and never a soft lock without one.</summary>
    public class CampSuppliesTests
    {
        static BattleState Won(ContentDb c, SaveData s, string stageId, BattlePhase phase = BattlePhase.Victory)
        {
            TravelRules.SetOut(s);
            var st = BattleEngine.Create(c, BattleFactory.Build(c, s, stageId, 7), new List<BattleEvent>());
            st.Phase = phase;
            return st;
        }

        [Test]
        public void Earning_never_goes_past_the_cap()
        {
            var s = new SaveData();
            Assert.That(CampKits.Earn(s, 2), Is.EqualTo(2));
            Assert.That(CampKits.Earn(s, 5), Is.EqualTo(CampKits.Cap - 2));
            Assert.That(CampKits.Count(s), Is.EqualTo(CampKits.Cap));
            Assert.That(CampKits.Earn(s), Is.EqualTo(0));
        }

        [Test]
        public void Entering_a_region_pays_one_free_kit_once()
        {
            var s = new SaveData();
            Assert.That(CampKits.EnterRegion(s, "tithe_moors"), Is.EqualTo(1));
            Assert.That(CampKits.EnterRegion(s, "tithe_moors"), Is.EqualTo(0));
            Assert.That(CampKits.Count(s), Is.EqualTo(1));
        }

        [Test]
        public void Every_fifth_stage_of_a_region_is_a_milestone_paid_once()
        {
            var c = Real;
            var region = c.Campaign.Themes.First(t => t.Stages.Count >= CampKits.MilestoneEvery);
            for (int i = 0; i < region.Stages.Count; i++)
                Assert.That(CampKits.IsMilestone(c, region.Stages[i]), Is.EqualTo((i + 1) % CampKits.MilestoneEvery == 0), region.Stages[i]);
            var s = new SaveData();
            string fifth = region.Stages[CampKits.MilestoneEvery - 1];
            CampKits.EnterRegion(s, region.Id);
            Assert.That(CampKits.AfterVictory(c, s, fifth, firstClear: true), Is.EqualTo(1));
            Assert.That(s.CampKitsEarned, Does.Contain("milestone:" + fifth));
            Assert.That(CampKits.AfterVictory(c, s, fifth, firstClear: true), Is.EqualTo(0), "a milestone pays once");
        }

        [Test]
        public void Replays_drop_a_kit_rarely_and_reproducibly()
        {
            var c = Real;
            string stage = c.Campaign.Themes[0].Stages[0];
            var a = new SaveData();
            var b = new SaveData();
            int drops = 0;
            for (int i = 0; i < 400; i++)
            {
                bool da = CampKits.RollReplayDrop(a, stage);
                Assert.That(CampKits.RollReplayDrop(b, stage), Is.EqualTo(da));
                if (da) drops++;
            }
            Assert.That(drops, Is.GreaterThan(0));
            Assert.That(drops, Is.LessThan(400 * 0.3), "rare, not guaranteed");
        }

        [Test]
        public void Making_camp_on_the_road_spends_a_kit_and_fully_heals()
        {
            var c = Real;
            var s = Progression.NewGame(c, "Kits1");
            TravelRules.SetOut(s);
            s.CampKitCount = 2;
            var h = s.Hero(s.Party[0]);
            h.Hp = 1;
            Assert.That(CampKits.MakeCamp(s).Ok, Is.True);
            Assert.That(s.CampKitCount, Is.EqualTo(1));
            Assert.That(h.Hp, Is.EqualTo(0), "0 is full HP");
            Assert.That(TravelRules.OnTheRoad(s), Is.False);
        }

        [Test]
        public void Resting_again_at_the_camp_already_made_is_free()
        {
            var c = Real;
            var s = Progression.NewGame(c, "Kits2");
            TravelRules.MakeCamp(s);
            s.CampKitCount = 0;
            s.Hero(s.Party[0]).Hp = 1;
            Assert.That(CampKits.MakeCamp(s).Ok, Is.True);
            Assert.That(s.CampKitCount, Is.EqualTo(0));
            Assert.That(s.Hero(s.Party[0]).Hp, Is.EqualTo(0));
        }

        [Test]
        public void No_kit_on_the_road_refuses_a_new_camp_and_heals_nothing()
        {
            var c = Real;
            var s = Progression.NewGame(c, "Kits3");
            TravelRules.SetOut(s);
            s.CampKitCount = 0;
            s.Hero(s.Party[0]).Hp = 1;
            Assert.That(CampKits.MakeCamp(s).Ok, Is.False);
            Assert.That(s.Hero(s.Party[0]).Hp, Is.EqualTo(1));
            Assert.That(TravelRules.OnTheRoad(s), Is.True);
        }

        [Test]
        public void Without_a_kit_a_retreat_keeps_the_party_at_the_hp_floor()
        {
            var c = Real;
            var s = Progression.NewGame(c, "Kits4");
            s.CampKitCount = 0;
            var st = Won(c, s, c.Campaign.Themes[0].Stages[0], BattlePhase.Retreated);
            foreach (var u in st.Units.Where(u => u.IsHero && !u.IsVisitor)) u.Hp = 1;
            BattleFactory.Commit(c, s, st);
            foreach (var id in s.Party)
            {
                var h = s.Hero(id);
                int max = Progression.Preview(c, h).MaxHp;
                int hp = h.Hp == 0 ? max : h.Hp;
                Assert.That(hp, Is.GreaterThanOrEqualTo((int)System.Math.Ceiling(max * CampKits.RetreatFloor)), id);
            }
        }

        [Test]
        public void Without_a_kit_a_wipe_falls_back_to_camp_at_full_hp()
        {
            var c = Real;
            var s = Progression.NewGame(c, "Kits5");
            s.CampKitCount = 0;
            BattleFactory.Commit(c, s, Won(c, s, c.Campaign.Themes[0].Stages[0], BattlePhase.Defeat));
            Assert.That(TravelRules.OnTheRoad(s), Is.False);
            foreach (var id in s.Party) Assert.That(s.Hero(id).Hp, Is.EqualTo(0));
            Assert.That(s.CampKitCount, Is.EqualTo(0), "the fallback costs nothing");
        }

        [Test]
        public void A_first_win_in_a_region_pays_its_free_kit()
        {
            var c = Real;
            var s = Progression.NewGame(c, "Kits6");
            var region = c.Campaign.Themes[0];
            var rep = BattleFactory.Commit(c, s, Won(c, s, region.Stages[0]));
            Assert.That(rep.CampKitsEarned, Is.GreaterThanOrEqualTo(1));
            Assert.That(s.CampKitsEarned, Does.Contain("region:" + region.Id));
        }

        [Test]
        public void An_older_save_is_migrated_with_the_starting_count()
        {
            var s = new SaveData { Version = 34, CampKitCount = 0 };
            SaveMigrations.Migrate(s, null);
            Assert.That(s.Version, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(s.CampKitCount, Is.EqualTo(CampKits.MigratedStart));
        }
    }
}
