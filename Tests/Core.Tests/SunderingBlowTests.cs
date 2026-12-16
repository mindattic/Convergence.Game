using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Bot;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3230 (epic GG-T3210, owner GG-T3275: "the whole point of armor is that it protects a side"): Sundering
    /// Blow knocks its SunderPips off the plate only when it strikes the plated side, then its hit meets what is left like
    /// any physical skill. From an open side it is a light hit on the body. An unyielding plate clangs for 0.</summary>
    public class SunderingBlowTests
    {
        private static ContentDb Plated(int plate = 5, bool unyielding = false)
        {
            var db = Mini();
            var gob = db.Classes["goblin"];
            gob.Plate(plate, unyielding);
            gob.BaseStats.Vitality = 60;
            gob.DropTable = null;
            db.Abilities["sundering_blow"] = new AbilityDef { Id = "sundering_blow", Name = "Sundering Blow", Kind = AbilityKind.Skill, CooldownTurns = 3, BaseDamage = 6, SunderPips = 3, AdjacentOnly = true, DamageType = DamageType.Physical, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly };
            return db;
        }

        /// <summary>The goblin stands at (2,3) with its plate facing +Y: (2,4) is its plated front, (2,2) its back, (3,3) a flank.</summary>
        private static (BattleState s, Unit gob, Unit knight) Setup(ContentDb db, int kx, int ky)
        {
            var (s, _) = Battle(db, Stage(("goblin", 2, 3), ("tank", 0, 0)), ("knight", kx, ky), ("mage", 5, 7));
            var gob = s.Units.Single(u => u.Def.Id == "goblin");
            gob.Facing = new Coord(0, 1);
            return (s, gob, Hero(s, "knight"));
        }

        private static List<BattleEvent> Blow(BattleState s, Unit hero, Unit target)
        {
            hero.Bar[0] = new AbilitySlot { AbilityId = "sundering_blow" };
            hero.ActedThisWindow = false;
            return BattleEngine.Apply(s, new UseSlotCommand { HeroId = hero.Id, Slot = 0, Target = target.Pos });
        }

        [Test]
        public void Into_the_plated_side_it_strips_three_then_its_hit_takes_one_more()
        {
            var (s, gob, knight) = Setup(Plated(5), 2, 4);
            int hp = gob.Hp;

            var ev = Blow(s, knight, gob);

            var hits = ev.OfType<PlateHitEvent>().Where(p => p.UnitId == gob.Id).ToList();
            Assert.That(hits.Select(h => h.Source), Is.EqualTo(new[] { PlateSource.Sunder, PlateSource.Strike }));
            Assert.That(hits[0].Amount, Is.EqualTo(3));
            Assert.That(hits[0].AbilityId, Is.EqualTo("sundering_blow"));
            Assert.That(hits[1].Amount, Is.EqualTo(1));
            Assert.That(gob.PlatePips, Is.EqualTo(1));
            Assert.That(gob.Hp, Is.EqualTo(hp), "the plate still stands, so it took the hit");
        }

        [Test]
        public void From_behind_or_the_flank_it_strips_nothing_and_hits_the_body()
        {
            foreach (var (x, y) in new[] { (2, 2), (3, 3) })
            {
                var (s, gob, knight) = Setup(Plated(5), x, y);
                int hp = gob.Hp;

                var ev = Blow(s, knight, gob);

                Assert.That(ev.OfType<PlateHitEvent>(), Is.Empty, $"from ({x},{y}): armor protects a side, and this one is open");
                Assert.That(gob.PlatePips, Is.EqualTo(5));
                Assert.That(gob.Hp, Is.LessThan(hp), $"from ({x},{y}): a light hit on the body");
            }
        }

        [Test]
        public void Breaking_a_three_pip_plate_lets_its_hit_land_on_the_body()
        {
            var (s, gob, knight) = Setup(Plated(3), 2, 4);
            int hp = gob.Hp;

            var ev = Blow(s, knight, gob);

            Assert.That(ev.OfType<PlateBrokenEvent>().Count(), Is.EqualTo(1));
            Assert.That(ev.OfType<PlateHitEvent>().Single().Source, Is.EqualTo(PlateSource.Sunder));
            Assert.That(gob.HasPlate, Is.False);
            Assert.That(gob.Hp, Is.LessThan(hp));
        }

        [Test]
        public void An_unyielding_plate_clangs_for_zero_and_counts_one_blow()
        {
            var (s, gob, knight) = Setup(Plated(5, unyielding: true), 2, 4);
            int hp = gob.Hp;

            var ev = Blow(s, knight, gob);

            Assert.That(ev.OfType<PlateHitEvent>().All(p => p.Amount == 0), Is.True);
            Assert.That(ev.OfType<PlateHitEvent>().Any(p => p.Source == PlateSource.Sunder), Is.True, "the sunder clangs");
            Assert.That(gob.PlatePips, Is.EqualTo(5));
            Assert.That(gob.Hp, Is.EqualTo(hp));
            Assert.That(s.Results.PlateClangs, Is.EqualTo(1), "clangs count blows, not the sunder and its hit");
        }

        [Test]
        public void The_bot_values_the_strip_on_a_yielding_plate_only()
        {
            float Sunder(Unit u, int pips) => HeroBot.SunderValue(u, u.Facing, pips); // GG-T3287: the wall on its front
            Assert.That(Sunder(Setup(Plated(5), 2, 4).gob, 3), Is.GreaterThan(0f));
            Assert.That(Sunder(Setup(Plated(3), 2, 4).gob, 3), Is.GreaterThan(Sunder(Setup(Plated(5), 2, 4).gob, 3)), "a break is worth its bonus");
            Assert.That(Sunder(Setup(Plated(5, unyielding: true), 2, 4).gob, 3), Is.EqualTo(0f));
            Assert.That(Sunder(Setup(Plated(0), 2, 4).gob, 3), Is.EqualTo(0f));
        }

        [Test]
        public void Validation_bounds_sunder_pips_and_refuses_it_with_shatters_plate()
        {
            var db = Plated();
            db.Abilities["sundering_blow"].ShattersPlate = true;
            db.Abilities["too_many"] = new AbilityDef { Id = "too_many", Name = "Too Many", Kind = AbilityKind.Skill, BaseDamage = 6, SunderPips = 7, DamageType = DamageType.Physical, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly };
            db.Abilities["fire_sunder"] = new AbilityDef { Id = "fire_sunder", Name = "Fire Sunder", Kind = AbilityKind.Spell, BaseDamage = 6, SunderPips = 2, DamageType = DamageType.Fire, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly };
            var p = ContentLoader.Validate(db).Where(x => x.Contains("GG-T3230")).ToList();
            Assert.That(p.Any(x => x.StartsWith("ability sundering_blow") && x.Contains("ShattersPlate")), Is.True);
            Assert.That(p.Any(x => x.StartsWith("ability too_many")), Is.True);
            Assert.That(p.Any(x => x.StartsWith("ability fire_sunder")), Is.True);
            Assert.That(ContentLoader.Validate(Real).Where(x => x.Contains("GG-T3230")), Is.Empty);
        }

        [Test]
        public void The_heavy_weapon_types_grant_it_and_club_does_not()
        {
            var sb = Real.Abilities["sundering_blow"];
            Assert.That(sb.SunderPips, Is.EqualTo(3));
            Assert.That(sb.BaseDamage, Is.EqualTo(Real.Abilities["sunder"].BaseDamage / 2));
            Assert.That(sb.Cost, Is.EqualTo(0));
            foreach (var t in new[] { "Axe", "Greatsword", "Halberd", "Hammer", "Mace", "Morningstar", "Flail" })
                Assert.That(Real.Weapons.Types[t].Grants, Does.Contain("sundering_blow"), t);
            Assert.That(Real.Weapons.Types["Club"].Grants, Does.Not.Contain("sundering_blow"));
        }
    }
}
