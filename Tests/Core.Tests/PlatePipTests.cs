using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3224 (§13.5): an armor plate is a count of pips; plates never scale with level or difficulty.
    /// GG-T3225: each strike of a hit from the plated side knocks one pip off, whatever its damage (a dagger's 3, a
    /// two-hit skill's 2, a spell's 1); strikes left over when the plate breaks spill their share onto the body.</summary>
    public class PlatePipTests
    {
        private static ContentDb Plated(int pips)
        {
            var db = Mini();
            db.Classes["goblin"].Plate(pips);
            db.Classes["goblin"].BaseStats.Vitality = 60;
            db.Classes["goblin"].DropTable = null;
            return db;
        }

        [Test]
        public void Every_real_plated_class_has_one_to_six_pips()
        {
            var plated = Real.Classes.Values.Where(c => c.Plates.Count > 0).ToList();
            Assert.That(plated, Is.Not.Empty);
            foreach (var c in plated) foreach (var w in c.Plates) Assert.That(w.Pips, Is.InRange(1, 6), c.Id);
        }

        [Test]
        public void Pips_come_from_data_with_no_level_scaling()
        {
            var db = Plated(3);
            var stage = Stage(("goblin", 2, 3), ("tank", 0, 0));
            foreach (var w in stage.Waves) foreach (var e in w.Enemies) e.Level = 12;
            var (s, _) = Battle(db, stage, ("knight", 2, 4), ("cleric", 2, 0));
            var gob = s.Units.Single(u => u.Def.Id == "goblin");
            Assert.That(gob.Level, Is.EqualTo(12));
            Assert.That(gob.PlatePips, Is.EqualTo(3));
            Assert.That(gob.PlatePipsMax, Is.EqualTo(3));
        }

        [Test]
        public void A_front_blow_knocks_one_pip_off_and_the_body_takes_nothing()
        {
            var (s, _) = Battle(Plated(3), Stage(("goblin", 2, 3), ("tank", 0, 0)), ("knight", 2, 4), ("cleric", 2, 0));
            var gob = s.Units.Single(u => u.Def.Id == "goblin");
            Assert.That(gob.Facing, Is.EqualTo(new Coord(0, 1)));
            int hp = gob.Hp;
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((2, 1), (2, 2)) });
            var knight = Hero(s, "knight");
            var hit = ev.OfType<PlateHitEvent>().Single(p => p.AttackerId == knight.Id);
            Assert.That(hit.Amount, Is.EqualTo(1), "one pip per blow, whatever its damage");
            Assert.That(hit.Left, Is.EqualTo(2));
            Assert.That(hit.Max, Is.EqualTo(3));
            Assert.That(ev.Any(e => e is DamagedEvent d && d.TargetId == gob.Id && d.SourceId == knight.Id), Is.False);
            Assert.That(gob.PlatePips, Is.EqualTo(2));
        }

        [Test]
        public void A_flank_blow_hits_the_body_and_leaves_the_pips()
        {
            var (s, _) = Battle(Plated(3), Stage(("goblin", 2, 3), ("tank", 0, 0)), ("knight", 2, 4), ("cleric", 3, 3), ("mage", 0, 3));
            var gob = s.Units.Single(u => u.Def.Id == "goblin");
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "mage").Id, Path = P((1, 3)) });
            Assert.That(ev.Any(e => e is PlateHitEvent), Is.False);
            Assert.That(ev.Any(e => e is DamagedEvent d && d.TargetId == gob.Id && d.Amount > 0), Is.True);
            Assert.That(gob.PlatePips, Is.EqualTo(3));
        }

        [Test]
        public void Shredded_knocks_one_pip_off_the_struck_side()
        {
            Assert.That(Real.Buffs["shredded"].PlateChip, Is.EqualTo(1));
        }

        [Test]
        public void An_unyielding_plate_clangs_for_zero_pips()
        {
            var db = Plated(4);
            db.Classes["goblin"].Unyield();
            var (s, _) = Battle(db, Stage(("goblin", 2, 3), ("tank", 0, 0)), ("knight", 2, 4), ("cleric", 2, 0));
            var gob = s.Units.Single(u => u.Def.Id == "goblin");
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((2, 1), (2, 2)) });
            Assert.That(ev.OfType<PlateHitEvent>().All(p => p.Amount == 0), Is.True);
            Assert.That(gob.PlatePips, Is.EqualTo(4));
        }

        [Test]
        public void Validation_rejects_more_than_six_pips()
        {
            var db = Plated(7);
            Assert.That(ContentLoader.Validate(db).Any(p => p.Contains("Pips 7 out of range")), Is.True);
        }

        // ── GG-T3225: strike counts and spill ──

        private static ContentDb Armed(int pips)
        {
            var db = Plated(pips);
            foreach (var (type, strikes) in new[] { ("Dagger", 3), ("Katana", 2), ("Sword", 1) })
            {
                db.Weapons.Types[type] = new WeaponTypeDef { Strikes = strikes };
                db.Items["test_" + type.ToLowerInvariant()] = new ItemDef { Id = "test_" + type.ToLowerInvariant(), Name = type, WeaponType = type };
            }
            db.Abilities["jab"] = new AbilityDef { Id = "jab", Name = "Jab", Kind = AbilityKind.Skill, CooldownTurns = 1, BaseDamage = 8, AdjacentOnly = true, DamageType = DamageType.Physical, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly };
            db.Abilities["sunder"] = new AbilityDef { Id = "sunder", Name = "Sunder", Kind = AbilityKind.Skill, CooldownTurns = 3, BaseDamage = 8, AdjacentOnly = true, ShattersPlate = true, DamageType = DamageType.Physical, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly };
            return db;
        }

        /// <summary>The goblin at (2,3) faces the knight below it; the cleric's move closes a pincer, so the knight's blow
        /// meets the plate head-on with <paramref name="weapon"/> in hand.</summary>
        private static (BattleState s, List<BattleEvent> ev, Unit gob, Unit knight) KnightBlow(ContentDb db, string weapon, int? seed = null)
        {
            var (s, _) = Battle(db, Stage(("goblin", 2, 3), ("tank", 0, 0)), ("knight", 2, 4), ("cleric", 2, 0));
            var knight = Hero(s, "knight");
            knight.WeaponId = weapon;
            if (seed is int n) s.Rng = new Rng(n);
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((2, 1), (2, 2)) });
            return (s, ev, s.Units.Single(u => u.Def.Id == "goblin"), knight);
        }

        private static List<BattleEvent> Use(BattleState s, Unit hero, string ability, Unit target)
        {
            hero.Bar[0] = new AbilitySlot { AbilityId = ability };
            hero.ActedThisWindow = false;
            return BattleEngine.Apply(s, new UseSlotCommand { HeroId = hero.Id, Slot = 0, Target = target.Pos });
        }

        [TestCase("test_dagger", 3)]
        [TestCase("test_katana", 2)]
        [TestCase("test_sword", 1)]
        public void Each_weapon_strike_knocks_a_pip_off(string weapon, int strikes)
        {
            var (_, ev, gob, knight) = KnightBlow(Armed(4), weapon);
            var hit = ev.OfType<PlateHitEvent>().Single(p => p.AttackerId == knight.Id);
            Assert.That(hit.Amount, Is.EqualTo(strikes));
            Assert.That(hit.Strikes, Is.EqualTo(strikes));
            Assert.That(hit.Source, Is.EqualTo(PlateSource.Strike));
            Assert.That(gob.PlatePips, Is.EqualTo(4 - strikes));
            Assert.That(ev.Any(e => e is DamagedEvent d && d.TargetId == gob.Id && d.SourceId == knight.Id), Is.False, "the plate took the whole blow");
        }

        [Test]
        public void A_dagger_breaks_a_three_pip_plate_in_one_blow_with_nothing_to_spill()
        {
            var (_, ev, gob, knight) = KnightBlow(Armed(3), "test_dagger");
            Assert.That(ev.OfType<PlateHitEvent>().Single(p => p.AttackerId == knight.Id).Amount, Is.EqualTo(3));
            Assert.That(ev.Any(e => e is PlateBrokenEvent b && b.UnitId == gob.Id), Is.True);
            Assert.That(gob.HasPlate, Is.False);
            Assert.That(ev.Any(e => e is DamagedEvent d && d.TargetId == gob.Id && d.SourceId == knight.Id), Is.False);
        }

        [Test]
        public void A_dagger_on_a_two_pip_plate_breaks_it_and_a_third_spills_onto_the_body()
        {
            var (_, bare, g0, k0) = KnightBlow(Armed(0), "test_dagger");
            int full = bare.OfType<DamagedEvent>().First(d => d.TargetId == g0.Id && d.SourceId == k0.Id).Amount;

            var (_, ev, gob, knight) = KnightBlow(Armed(2), "test_dagger");
            var hit = ev.OfType<PlateHitEvent>().Single(p => p.AttackerId == knight.Id);
            Assert.That(hit.Amount, Is.EqualTo(2));
            Assert.That(hit.Strikes, Is.EqualTo(3));
            Assert.That(gob.HasPlate, Is.False);
            var spill = ev.OfType<DamagedEvent>().First(d => d.TargetId == gob.Id && d.SourceId == knight.Id);
            Assert.That(spill.Amount, Is.GreaterThanOrEqualTo(1));
            Assert.That(spill.Amount, Is.LessThanOrEqualTo(System.Math.Max(1, (int)System.Math.Round(full / 3.0)) + 1), "one strike of three spills its share");
            Assert.That(ev.IndexOf(spill), Is.GreaterThan(ev.IndexOf(hit)));
        }

        [Test]
        public void A_miss_strips_nothing()
        {
            var db = Armed(3);
            bool sawMiss = false;
            for (int seed = 0; seed < 200 && !sawMiss; seed++)
            {
                var stage = Stage(("goblin", 2, 3), ("tank", 0, 0));
                foreach (var w in stage.Waves) foreach (var e in w.Enemies) e.Level = 30; // the knight's hit chance hits the 5% floor
                var (s, _) = Battle(db, stage, ("knight", 2, 4), ("cleric", 2, 0));
                var knight = Hero(s, "knight");
                knight.WeaponId = "test_dagger";
                s.Rng = new Rng(seed);
                var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((2, 1), (2, 2)) });
                var gob = s.Units.Single(u => u.Def.Id == "goblin");
                if (!ev.Any(e => e is DamagedEvent d && d.TargetId == gob.Id && d.SourceId == knight.Id && d.Hit == HitKind.Miss)) continue;
                sawMiss = true;
                Assert.That(ev.Any(e => e is PlateHitEvent p && p.AttackerId == knight.Id), Is.False);
                Assert.That(gob.PlatePips, Is.EqualTo(3));
            }
            Assert.That(sawMiss, Is.True, "no seed missed");
        }

        [Test]
        public void A_physical_skill_strips_one_pip_whatever_the_weapon()
        {
            var (s, _, gob, knight) = KnightBlow(Armed(4), "test_dagger");
            int before = gob.PlatePips;
            var ev = Use(s, knight, "jab", gob);
            var hit = ev.OfType<PlateHitEvent>().Single(p => p.AttackerId == knight.Id);
            Assert.That(hit.Amount, Is.EqualTo(1));
            Assert.That(hit.Strikes, Is.EqualTo(1));
            Assert.That(hit.AbilityId, Is.EqualTo("jab"));
            Assert.That(gob.PlatePips, Is.EqualTo(before - 1));
        }

        [Test]
        public void An_ability_with_two_hits_strips_two_pips()
        {
            var db = Armed(4);
            db.Abilities["jab"].Hits = 2;
            var (s, _) = Battle(db, Stage(("goblin", 2, 3), ("tank", 0, 0)), ("knight", 2, 4), ("cleric", 0, 0));
            var gob = s.Units.Single(u => u.Def.Id == "goblin");
            var ev = Use(s, Hero(s, "knight"), "jab", gob);
            var hit = ev.OfType<PlateHitEvent>().Single();
            Assert.That(hit.Amount, Is.EqualTo(2));
            Assert.That(hit.Strikes, Is.EqualTo(2));
            Assert.That(gob.PlatePips, Is.EqualTo(2));
        }

        [Test]
        public void A_spell_from_the_plated_side_strips_a_pip_and_the_body_takes_nothing()
        {
            var (s, _) = Battle(Armed(4), Stage(("goblin", 2, 3), ("tank", 0, 0)), ("mage", 2, 5), ("knight", 5, 7));
            var gob = s.Units.Single(u => u.Def.Id == "goblin");
            Assert.That(gob.Facing, Is.EqualTo(new Coord(0, 1)));
            var m = Hero(s, "mage");
            m.Bar[0] = new AbilitySlot { AbilityId = "fireball" };
            GrantAbilityCurrency(s, 3);
            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = m.Id, Slot = 0, Target = gob.Pos });
            var hit = ev.OfType<PlateHitEvent>().Single(p => p.AttackerId == m.Id);
            Assert.That(hit.Amount, Is.EqualTo(1));
            Assert.That(hit.AbilityId, Is.EqualTo("fireball"));
            Assert.That(ev.Any(e => e is DamagedEvent d && d.TargetId == gob.Id && d.SourceId == m.Id), Is.False);
            Assert.That(gob.PlatePips, Is.EqualTo(3));
        }

        [Test]
        public void An_unyielding_plate_counts_one_clang_per_blow_not_per_strike()
        {
            var db = Armed(4);
            db.Classes["goblin"].Unyield();
            var (s, ev, gob, knight) = KnightBlow(db, "test_dagger");
            var clang = ev.OfType<PlateHitEvent>().Single(p => p.AttackerId == knight.Id);
            Assert.That(clang.Amount, Is.EqualTo(0));
            Assert.That(clang.Strikes, Is.EqualTo(3));
            Assert.That(s.Results.PlateClangs, Is.EqualTo(1));
            Assert.That(gob.PlatePips, Is.EqualTo(4));
        }

        [Test]
        public void A_shatter_goes_through_the_same_pip_path_with_its_source()
        {
            var (s, _) = Battle(Armed(3), Stage(("goblin", 2, 3), ("tank", 0, 0)), ("knight", 2, 4), ("cleric", 0, 0));
            var gob = s.Units.Single(u => u.Def.Id == "goblin");
            var ev = Use(s, Hero(s, "knight"), "sunder", gob);
            var hit = ev.OfType<PlateHitEvent>().Single();
            Assert.That(hit.Source, Is.EqualTo(PlateSource.Shatter));
            Assert.That(hit.Amount, Is.EqualTo(3));
            Assert.That(hit.AbilityId, Is.EqualTo("sunder"));
            Assert.That(ev.IndexOf(ev.OfType<PlateShatteredEvent>().Single()), Is.LessThan(ev.IndexOf(hit)));
            Assert.That(ev.IndexOf(ev.OfType<PlateBrokenEvent>().Single()), Is.GreaterThan(ev.IndexOf(hit)));
        }

        [Test]
        public void One_two_flurry_lands_two_hits_and_validation_bounds_hits()
        {
            Assert.That(Real.Abilities["combobrawler_onetwoflurry"].Hits, Is.EqualTo(2));
            var db = Armed(3);
            db.Abilities["jab"].Hits = 0;
            Assert.That(ContentLoader.Validate(db).Any(p => p.Contains("ability jab: Hits must be in [1, 6]")), Is.True);
        }
    }
}
