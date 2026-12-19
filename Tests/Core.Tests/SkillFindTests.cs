using System.Linq;
using Convergence.Core.Rules;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T2859 (GG-T2829 c): rare skill finds from chests and replayed clears, deterministic per seed.</summary>
    public class SkillFindTests
    {
        [Test]
        public void Rates_stay_a_rare_surprise_below_the_road_find()
        {
            Assert.That(Formulas.FoundPoints, Is.EqualTo(1));
            Assert.That(Formulas.ChestSkillFindChance, Is.GreaterThan(0f).And.LessThan((float)RoadStops.SkillFindChance));
            Assert.That(Formulas.ReplaySkillFindChance, Is.GreaterThan(0f).And.LessThan(Formulas.ChestSkillFindChance));
        }

        [Test]
        public void Replay_roll_is_deterministic_per_seed_and_near_its_rate()
        {
            int hits = 0;
            for (int seed = 0; seed < 20000; seed++)
            {
                bool a = BattleFactory.RollReplaySkillFind(seed, "stage_1");
                Assert.That(BattleFactory.RollReplaySkillFind(seed, "stage_1"), Is.EqualTo(a));
                if (a) hits++;
            }
            Assert.That(hits / 20000.0, Is.EqualTo(Formulas.ReplaySkillFindChance).Within(0.01));
        }

        [Test]
        public void Replay_find_pays_each_hero_who_fought_once()
        {
            int seed = Enumerable.Range(0, 5000).First(i => BattleFactory.RollReplaySkillFind(i, "stage_1"));
            int miss = Enumerable.Range(0, 5000).First(i => !BattleFactory.RollReplaySkillFind(i, "stage_1"));
            var save = new SaveData { Roster = { new HeroSave { ClassId = "knight", TotalXp = 2 }, new HeroSave { ClassId = "mage" } } };

            var rep = new BattleReport();
            BattleFactory.PayReplaySkillFind(Real, save, seed, "stage_1", new[] { "knight", "ghost" }, rep);
            int found = Formulas.XpForPoints(1, Formulas.FoundPoints); // GG-T3640: a Lv 1 knight's share
            Assert.That(rep.SkillFindEach, Is.EqualTo(Formulas.FoundPoints));
            Assert.That(save.Hero("knight").TotalXp, Is.EqualTo(2 + found));
            Assert.That(save.Hero("mage").TotalXp, Is.EqualTo(0), "didn't fight");

            var none = new BattleReport();
            BattleFactory.PayReplaySkillFind(Real, save, miss, "stage_1", new[] { "knight" }, none);
            Assert.That(none.SkillFindEach, Is.EqualTo(0));
            Assert.That(save.Hero("knight").TotalXp, Is.EqualTo(2 + found));
        }

        [Test]
        public void Chest_skill_find_is_seeded_by_the_save_and_pays_each_party_hero()
        {
            var s = Progression.NewGame(Real, "Finds");
            int expected = s.Party.Sum(id => s.Hero(id).TotalXp);
            var twin = SaveFiles.Deserialize(SaveFiles.Serialize(s));
            int finds = 0;
            for (int i = 0; i < 400; i++)
            {
                s.AddItem("chest_wooden", 1);
                twin.AddItem("chest_wooden", 1);
                var levels = s.Party.Select(id => Progression.Level(s.Hero(id))).ToList();
                var r = Chests.Open(Real, s, "chest_wooden", out var haul);
                var r2 = Chests.Open(Real, twin, "chest_wooden", out var haul2);
                Assert.That(r.Ok, Is.True, r.Message);
                Assert.That(haul2.FindPoints, Is.EqualTo(haul.FindPoints), "same save, same find");
                Assert.That(r2.Message, Is.EqualTo(r.Message));
                if (haul.FindPoints > 0) { finds++; expected += levels.Sum(l => Formulas.XpForPoints(l, haul.FindPoints)); }
            }
            Assert.That(finds, Is.InRange(1, 60), "rare, but it happens");
            Assert.That(s.Party.Sum(id => s.Hero(id).TotalXp), Is.EqualTo(expected), "each hero's find paid at its own level");
        }
    }
}
