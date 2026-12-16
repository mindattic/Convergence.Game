using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3245: a broken plate wall shoves its foe one tile straight away from the blow, swapping with a unit
    /// behind; Heavy foes shatter but hold still. The goblin stands at (2,3) with its Front facing +Y, the knight strikes
    /// from (2,4), so the shove is toward (2,2).</summary>
    public class PlatePushTests
    {
        private static readonly Coord Behind = new Coord(2, 2), Gob = new Coord(2, 3);

        private static ContentDb Plated(int front, bool heavy = false, int back = 0)
        {
            var db = Mini();
            var gob = db.Classes["goblin"];
            gob.Plates = new List<PlateDef> { new PlateDef { Side = PlateSide.Front, Pips = front } };
            if (back > 0) gob.Plates.Add(new PlateDef { Side = PlateSide.Back, Pips = back });
            gob.Heavy = heavy;
            gob.BaseStats.Vitality = 60;
            gob.DropTable = null;
            db.Classes["wolf"].BaseStats.Vitality = 60;
            db.Classes["wolf"].DropTable = null;
            db.Abilities["sundering_blow"] = new AbilityDef { Id = "sundering_blow", Name = "Sundering Blow", Kind = AbilityKind.Skill, CooldownTurns = 3, BaseDamage = 6, SunderPips = 3, AdjacentOnly = true, DamageType = DamageType.Physical, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly };
            return db;
        }

        private static (BattleState s, Unit gob, Unit knight) Setup(ContentDb db, bool wolfBehind = false)
        {
            var foes = wolfBehind ? Stage(("goblin", 2, 3), ("wolf", 2, 2)) : Stage(("goblin", 2, 3), ("tank", 0, 0));
            var (s, _) = Battle(db, foes, ("knight", 2, 4), ("mage", 5, 7));
            var gob = s.Units.Single(u => u.Def.Id == "goblin");
            gob.Facing = new Coord(0, 1);
            return (s, gob, Hero(s, "knight"));
        }

        private static List<BattleEvent> Sunder(BattleState s, Unit hero, Unit target)
        {
            hero.Bar[0] = new AbilitySlot { AbilityId = "sundering_blow" };
            hero.ActedThisWindow = false;
            return BattleEngine.Apply(s, new UseSlotCommand { HeroId = hero.Id, Slot = 0, Target = target.Pos });
        }

        private static IEnumerable<DisplacedEvent> ShovedBy(List<BattleEvent> ev, Unit by) =>
            ev.OfType<DisplacedEvent>().Where(d => d.ByUnitId == by.Id);

        [Test]
        public void A_sunder_that_breaks_the_wall_shoves_the_foe_away_from_the_blow()
        {
            var (s, gob, knight) = Setup(Plated(3));
            var ev = Sunder(s, knight, gob);
            Assert.That(ev.OfType<PlateBrokenEvent>().Any(b => b.UnitId == gob.Id), Is.True);
            var shove = ShovedBy(ev, knight).Single(d => d.UnitId == gob.Id);
            Assert.That((shove.From, shove.To), Is.EqualTo((Gob, Behind)));
            Assert.That(ev.OfType<AnnounceEvent>().Any(a => a.Id == "knocked-back" && a.UnitId == gob.Id), Is.True);
            int broke = ev.FindIndex(e => e is PlateBrokenEvent), moved = ev.IndexOf(shove);
            Assert.That(moved, Is.GreaterThan(broke), "the shove comes once the blow is over");
        }

        [Test]
        public void A_sunder_that_leaves_the_wall_standing_shoves_nothing()
        {
            var (s, gob, knight) = Setup(Plated(5));
            var ev = Sunder(s, knight, gob);
            Assert.That(ShovedBy(ev, knight), Is.Empty);
            Assert.That(ev.OfType<AnnounceEvent>().Any(a => a.Id == "knocked-back"), Is.False);
        }

        [Test]
        public void A_unit_behind_swaps_places_with_the_shoved_foe()
        {
            var (s, gob, knight) = Setup(Plated(3), wolfBehind: true);
            var wolf = s.Units.Single(u => u.Def.Id == "wolf");
            var ev = Sunder(s, knight, gob);
            var moves = ShovedBy(ev, knight).ToList();
            Assert.That(moves.Any(d => d.UnitId == gob.Id && d.From == Gob && d.To == Behind), Is.True);
            Assert.That(moves.Any(d => d.UnitId == wolf.Id && d.From == Behind && d.To == Gob), Is.True);
        }

        [Test]
        public void A_standing_wall_on_the_far_edge_stops_the_swap()
        {
            var (s, gob, knight) = Setup(Plated(3, back: 4), wolfBehind: true);
            var ev = Sunder(s, knight, gob);
            Assert.That(ShovedBy(ev, knight), Is.Empty);
            Assert.That(ev.OfType<AnnounceEvent>().Any(a => a.Id == "walled" && a.UnitId == gob.Id), Is.True);
        }

        [Test]
        public void A_heavy_foe_shatters_but_holds_its_ground()
        {
            var (s, gob, knight) = Setup(Plated(3, heavy: true), wolfBehind: true);
            var ev = Sunder(s, knight, gob);
            Assert.That(ev.OfType<PlateBrokenEvent>().Any(b => b.UnitId == gob.Id), Is.True, "the plate still breaks");
            Assert.That(ShovedBy(ev, knight), Is.Empty, "no shove and no swap");
            Assert.That(ev.OfType<AnnounceEvent>().Any(a => a.Id == "too-heavy" && a.UnitId == gob.Id), Is.True);
        }

        [Test]
        public void The_same_blow_always_shoves_the_same_way()
        {
            string Run()
            {
                var (s, gob, knight) = Setup(Plated(3), wolfBehind: true);
                return string.Join("|", Sunder(s, knight, gob).Select(e => e.ToString()));
            }
            Assert.That(Run(), Is.EqualTo(Run()));
        }
    }
}
