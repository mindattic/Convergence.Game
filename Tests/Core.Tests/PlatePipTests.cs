using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3224 (§13.5): an armor plate is a count of pips. Each blow from the plated side knocks one pip off,
    /// whatever its damage; plates never scale with level or difficulty.</summary>
    public class PlatePipTests
    {
        private static ContentDb Plated(int pips)
        {
            var db = Mini();
            db.Classes["goblin"].PlatePips = pips;
            db.Classes["goblin"].BaseStats.Vitality = 60;
            db.Classes["goblin"].DropTable = null;
            return db;
        }

        [Test]
        public void Every_real_plated_class_has_one_to_six_pips()
        {
            var plated = Real.Classes.Values.Where(c => c.PlatePips > 0).ToList();
            Assert.That(plated, Is.Not.Empty);
            foreach (var c in plated) Assert.That(c.PlatePips, Is.InRange(1, 6), c.Id);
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
        public void Shredded_knocks_one_pip_off_from_any_side()
        {
            Assert.That(Real.Buffs["shredded"].PlateChip, Is.EqualTo(1));
        }

        [Test]
        public void An_unyielding_plate_clangs_for_zero_pips()
        {
            var db = Plated(4);
            db.Classes["goblin"].PlateUnyielding = true;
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
            Assert.That(ContentLoader.Validate(db).Any(p => p.Contains("PlatePips 7 out of range")), Is.True);
        }
    }
}
