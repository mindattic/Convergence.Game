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
    /// <summary>GG-T2617 (§34.3.2, §34.4.3): HP carries from stage to stage until a camp on every outcome; a retreat or
    /// escape keeps the 25% floor, a wipe falls back to the checkpoint fully healed (owner rule), and the Medic Wagon's
    /// after-win patch is partial, never a rest.</summary>
    public class CarriedHpTests
    {
        static BattleState Play(ContentDb c, SaveData s, string stageId, BattlePhase phase)
        {
            TravelRules.SetOut(s);
            var st = BattleEngine.Create(c, BattleFactory.Build(c, s, stageId, 7), new List<BattleEvent>());
            st.Phase = phase;
            return st;
        }

        static SaveData Veterans(ContentDb c, string name)
        {
            var s = Progression.NewGame(c, name);
            s.Caravan.Remove(CaravanUpgrades.MedicWagon); // no wagon patch muddying the carried HP
            // High enough that a first-region win can't level anyone up (a level-up refreshes to full).
            foreach (var id in s.Party) { var h = s.Hero(id); h.TotalXp = Formulas.TotalXpForLevel(30); h.Hp = 0; }
            return s;
        }

        [Test]
        public void Hp_carries_from_one_won_stage_into_the_next()
        {
            var c = Real;
            var s = Veterans(c, "Carry1");
            var region = c.Campaign.Themes[0];
            var first = Play(c, s, region.Stages[0], BattlePhase.Victory);
            var left = new Dictionary<string, int>();
            foreach (var u in first.Units.Where(u => u.IsHero && !u.IsVisitor && !u.IsGuest))
            {
                u.Hp = System.Math.Max(1, u.MaxHp / 3);
                left[u.Def.Id] = u.Hp;
            }
            var rep = BattleFactory.Commit(c, s, first);
            Assert.That(rep.LevelUps, Is.Empty, "the test needs no level-up refresh");
            Assert.That(left, Is.Not.Empty);
            foreach (var kv in left) Assert.That(s.Hero(kv.Key).Hp, Is.EqualTo(kv.Value), kv.Key + " after the first win");

            // The next stage starts the party with those wounds: no auto-heal between stages.
            var second = BattleEngine.Create(c, BattleFactory.Build(c, s, region.Stages[1], 7), new List<BattleEvent>());
            foreach (var u in second.Units.Where(u => u.IsHero && left.ContainsKey(u.Def.Id)))
                Assert.That(u.Hp, Is.EqualTo(left[u.Def.Id]), u.Def.Id + " enters the second stage wounded");
        }

        [Test]
        public void An_escape_keeps_wounds_with_the_retreat_floor()
        {
            var c = Real;
            var s = Veterans(c, "Carry2");
            var st = Play(c, s, c.Campaign.Themes[0].Stages[0], BattlePhase.Escaped);
            foreach (var u in st.Units.Where(u => u.IsHero && !u.IsVisitor)) u.Hp = 1;
            var rep = BattleFactory.Commit(c, s, st);
            Assert.That(rep.Escaped, Is.True);
            foreach (var id in s.Party)
            {
                var h = s.Hero(id);
                int max = Progression.Preview(c, h).MaxHp;
                int floor = System.Math.Max(1, (int)System.Math.Ceiling(max * CampKits.RetreatFloor));
                Assert.That(h.Hp, Is.Not.EqualTo(0), id + " is not healed to full");
                Assert.That(h.Hp, Is.GreaterThanOrEqualTo(floor), id + " keeps the floor");
            }
        }

        [Test]
        public void A_wipe_falls_back_fully_healed_with_no_kit_spent()
        {
            var c = Real;
            var s = Veterans(c, "Carry3");
            int kits = CampKits.Count(s);
            var st = Play(c, s, c.Campaign.Themes[0].Stages[0], BattlePhase.Defeat);
            foreach (var u in st.Units.Where(u => u.IsHero && !u.IsVisitor)) u.Hp = 0;
            BattleFactory.Commit(c, s, st);
            Assert.That(TravelRules.OnTheRoad(s), Is.False);
            foreach (var id in s.Party) Assert.That(s.Hero(id).Hp, Is.EqualTo(0), id + " is back at full");
            Assert.That(CampKits.Count(s), Is.EqualTo(kits));
        }

        [Test]
        public void The_medic_wagon_patches_only_part_of_the_way_and_never_to_full()
        {
            var c = Real;
            var s = Progression.NewGame(c, "Carry4");
            CaravanUpgrades.Grant(s, CaravanUpgrades.MedicWagon, c.Caravan[CaravanUpgrades.MedicWagon].Levels.Count);
            Assert.That(MedicWagon.Share(c, s), Is.GreaterThan(0f));
            var low = s.Hero(s.Party[0]);
            int lowMax = Progression.Preview(c, low).MaxHp;
            low.Hp = 1;
            HeroSave mid = s.Party.Count > 1 ? s.Hero(s.Party[1]) : null;
            int midMax = mid == null ? 0 : Progression.Preview(c, mid).MaxHp;
            int midHp = mid == null ? 0 : System.Math.Min(midMax - 1, (int)System.Math.Ceiling(midMax * 0.8));
            if (mid != null) mid.Hp = midHp;

            int healed = MedicWagon.Patch(c, s);
            Assert.That(healed, Is.GreaterThan(0));
            Assert.That(low.Hp, Is.GreaterThan(1), "the badly hurt are patched");
            Assert.That(low.Hp, Is.LessThanOrEqualTo((int)System.Math.Floor(lowMax * MedicWagon.Ceiling)), "only up to the ceiling");
            Assert.That(low.Hp, Is.Not.EqualTo(0), "never to full");
            if (mid != null) Assert.That(mid.Hp, Is.EqualTo(midHp), "a hero above the ceiling gets nothing");

            // Win after win it stops at the ceiling: only a camp brings the party back to full.
            for (int i = 0; i < 10; i++) MedicWagon.Patch(c, s);
            Assert.That(low.Hp, Is.EqualTo(System.Math.Min(lowMax - 1, (int)System.Math.Floor(lowMax * MedicWagon.Ceiling))));
        }
    }
}
