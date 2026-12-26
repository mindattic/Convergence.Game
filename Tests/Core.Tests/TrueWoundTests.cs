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
    /// <summary>GG-T2685 (BIBLE §34.7): a knock-out gives a true wound; each cuts max HP by 20%, stacking to the 40% floor;
    /// a camp heals only to the lowered max; a settlement clears them; an older save starts with none.</summary>
    public class TrueWoundTests
    {
        static SaveData Veterans(ContentDb c, string name)
        {
            var s = Progression.NewGame(c, name);
            s.Caravan.Remove(CaravanUpgrades.MedicWagon);
            foreach (var id in s.Party) { var h = s.Hero(id); h.TotalXp = Formulas.TotalXpForLevel(30); h.Hp = 0; }
            return s;
        }

        [Test]
        public void A_knocked_out_hero_takes_a_true_wound_that_lowers_max_hp()
        {
            var c = Real;
            var s = Veterans(c, "Wound1");
            var hero = s.Hero(s.Party[0]);
            int baseMax = Progression.Preview(c, hero).MaxHp;
            TravelRules.SetOut(s);
            var st = BattleEngine.Create(c, BattleFactory.Build(c, s, c.Campaign.Themes[0].Stages[0], 7), new List<BattleEvent>());
            st.Units.First(u => u.IsHero && u.Def.Id == hero.ClassId).Hp = 0;
            st.Phase = BattlePhase.Victory;
            var rep = BattleFactory.Commit(c, s, st);
            Assert.That(rep.TrueWounded, Does.Contain(hero.ClassId));
            Assert.That(hero.TrueWounds, Is.EqualTo(1));
            Assert.That(Progression.Preview(c, hero).MaxHp, Is.EqualTo(System.Math.Max(1, (int)System.Math.Round(baseMax * 0.8f))).Within(1));
        }

        /// <summary>GG-T3788: a loss costs only that fight, so the next try is never harder than the last.</summary>
        [Test]
        public void A_lost_battle_wounds_nobody()
        {
            var c = Real;
            var s = Veterans(c, "WoundLoss");
            var hero = s.Hero(s.Party[0]);
            TravelRules.SetOut(s);
            var st = BattleEngine.Create(c, BattleFactory.Build(c, s, c.Campaign.Themes[0].Stages[0], 7), new List<BattleEvent>());
            foreach (var u in st.Units.Where(u => u.IsHero)) u.Hp = 0;
            st.Results.TrueWounds[hero.ClassId] = 1;
            st.Phase = BattlePhase.Defeat;
            var rep = BattleFactory.Commit(c, s, st);
            Assert.That(rep.TrueWounded, Is.Empty);
            Assert.That(s.Roster.Sum(h => h.TrueWounds), Is.EqualTo(0));
        }

        /// <summary>GG-T3788: winning a region's last stage for the first time sends the party on whole.</summary>
        [Test]
        public void Winning_a_region_heals_true_wounds()
        {
            var c = Real;
            var s = Veterans(c, "WoundRegion");
            var hero = s.Hero(s.Party[0]);
            string last = c.Campaign.Themes[0].Stages.Last();
            foreach (var id in c.Campaign.Themes[0].Stages.Where(id => id != last)) { s.ClearedStages.Add(id); Progression.ClearStage(c, s, id); }
            hero.TrueWounds = 1;
            TravelRules.SetOut(s);
            var st = BattleEngine.Create(c, BattleFactory.Build(c, s, last, 7), new List<BattleEvent>());
            st.Units.First(u => u.IsHero && u.Def.Id == hero.ClassId).Hp = 0;
            st.Phase = BattlePhase.Victory;
            var rep = BattleFactory.Commit(c, s, st);
            Assert.That(rep.UnlockedRegion, Is.Not.Null);
            Assert.That(rep.TrueWounded, Is.Empty);
            Assert.That(hero.TrueWounds, Is.EqualTo(0));
            Assert.That(hero.Hp, Is.EqualTo(0), "0 is full");
        }

        [Test]
        public void Wounds_stack_down_to_the_floor()
        {
            Assert.That(TrueWoundRules.Scale(1), Is.EqualTo(0.8f).Within(1e-4));
            Assert.That(TrueWoundRules.Scale(2), Is.EqualTo(0.6f).Within(1e-4));
            Assert.That(TrueWoundRules.Scale(3), Is.EqualTo(TrueWoundRules.Floor).Within(1e-4));
            Assert.That(TrueWoundRules.MaxCount, Is.EqualTo(2));
            var h = new HeroSave();
            for (int i = 0; i < 6; i++) TrueWoundRules.Wound(h);
            Assert.That(h.TrueWounds, Is.EqualTo(TrueWoundRules.MaxCount));
            Assert.That(TrueWoundRules.Scale(h), Is.EqualTo(TrueWoundRules.Floor).Within(1e-4));
        }

        [Test]
        public void Camp_heals_only_to_the_lowered_max_and_a_settlement_clears_wounds()
        {
            var c = Real;
            var s = Veterans(c, "Wound2");
            var hero = s.Hero(s.Party[0]);
            int baseMax = Progression.Preview(c, hero).MaxHp;
            hero.TrueWounds = 2;
            hero.Hp = 5;
            s.CampKitCount = 1;
            Assert.That(CampKits.MakeCamp(Real, s).Ok, Is.True);
            Assert.That(hero.Hp, Is.EqualTo(0), "camp heals to full");
            int lowered = Progression.Preview(c, hero).MaxHp;
            Assert.That(lowered, Is.LessThan(baseMax));
            Assert.That(hero.TrueWounds, Is.EqualTo(2), "a camp leaves true wounds");
            var battle = BattleEngine.Create(c, BattleFactory.Build(c, s, c.Campaign.Themes[0].Stages[0], 7), new List<BattleEvent>());
            var u = battle.Units.First(x => x.IsHero && x.Def.Id == hero.ClassId);
            Assert.That(u.Hp, Is.EqualTo(u.MaxHp));
            Assert.That(u.MaxHp, Is.EqualTo(lowered), "full is the lowered max");

            var region = c.Campaign.Themes[0];
            int town = region.Entries.FindIndex(e => e.Kind == EntryKind.Settlement);
            Assume.That(town, Is.GreaterThanOrEqualTo(0), "the first region holds a settlement");
            for (int i = 0; i < town; i++)
                if (region.Entries[i].Kind == EntryKind.Stage) { s.ClearedStages.Add(region.Entries[i].Id); Progression.ClearStage(c, s, region.Entries[i].Id); }
                else Progression.MarkSeen(c, s, region.Id, i);
            Assert.That(Checkpoints.Arrive(c, s, region.Id, town).Ok, Is.True);
            Assert.That(hero.TrueWounds, Is.EqualTo(0), "a settlement heals true wounds");
            Assert.That(Progression.Preview(c, hero).MaxHp, Is.EqualTo(baseMax));
        }

        /// <summary>GG-T2686 (§34.7.1): a tagged enemy skill's hit that leaves the hero standing marks one true wound
        /// (one per battle), which Commit adds to the hero; an untagged skill's hit marks none.</summary>
        static (SaveData s, HeroSave hero, BattleState st, Unit unit, Unit foe) Hit(ContentDb c, string name, string ability)
        {
            var s = Veterans(c, name);
            var hero = s.Hero(s.Party[0]);
            TravelRules.SetOut(s);
            var st = BattleEngine.Create(c, BattleFactory.Build(c, s, c.Campaign.Themes[0].Stages[0], 7), new List<BattleEvent>());
            var unit = st.Units.First(u => u.IsHero && u.Def.Id == hero.ClassId);
            var foe = st.Units.First(u => u.Team == Team.Enemy);
            var a = c.Ability(ability);
            int before = unit.Hp;
            unit.Hp = before - 1;
            SkillWounds.Take(st, foe, a, unit, before);
            unit.Hp = before - 2;
            SkillWounds.Take(st, foe, a, unit, before - 1); // a second tagged hit the same battle adds nothing
            return (s, hero, st, unit, foe);
        }

        [Test]
        public void A_tagged_enemy_skill_gives_a_true_wound_without_a_knock_out()
        {
            var c = Real;
            Assert.That(c.Ability("charge_hook_line").TrueWound, Is.True);
            var (s, hero, st, unit, _) = Hit(c, "Wound5", "charge_hook_line");
            Assert.That(unit.Alive, Is.True);
            st.Phase = BattlePhase.Victory;
            var rep = BattleFactory.Commit(c, s, st);
            Assert.That(rep.TrueWounded, Does.Contain(hero.ClassId));
            Assert.That(hero.TrueWounds, Is.EqualTo(SkillWounds.PerBattle));
        }

        [Test]
        public void An_untagged_enemy_skill_gives_no_true_wound()
        {
            var c = Real;
            Assert.That(c.Ability("charge_bull_rush").TrueWound, Is.False);
            var (s, hero, st, _, _) = Hit(c, "Wound6", "charge_bull_rush");
            st.Phase = BattlePhase.Victory;
            var rep = BattleFactory.Commit(c, s, st);
            Assert.That(rep.TrueWounded, Does.Not.Contain(hero.ClassId));
            Assert.That(hero.TrueWounds, Is.EqualTo(0));
        }
    }
}
