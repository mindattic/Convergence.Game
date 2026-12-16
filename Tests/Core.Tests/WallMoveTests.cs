using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3288 (GG-T3275 decision 6, owner: "an actor can not slide through a side of an actor that has an armored
    /// side, but they can swap through a side that doesn't even if the other side does so like this |_| a actor can slide
    /// from top down to shift the armored foe up one square"). The fixture is a |_| goblin (Front 5, Left 3, Right 3, open
    /// back) at (2,3) facing down: its front is (2,4), its left (3,3), its right (1,3) and its open back (2,2).</summary>
    public class WallMoveTests
    {
        private static readonly Coord Down = new Coord(0, 1);
        private static readonly Coord FrontTile = new Coord(2, 4), LeftTile = new Coord(3, 3), RightTile = new Coord(1, 3), BackTile = new Coord(2, 2);

        private static AbilityDef Shove(int knock, int pull, bool swap) => new AbilityDef
        {
            Id = "shove", Name = "Shove", Kind = AbilityKind.Skill, BaseDamage = 1, DamageType = DamageType.Physical,
            Knockback = knock, Pull = pull, SwapsPlaces = swap, AdjacentOnly = knock > 0 || swap,
            Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly,
        };

        private static ContentDb Cup(int frontPips = 5, bool frontOnly = false)
        {
            var db = Mini();
            var gob = db.Classes["goblin"];
            gob.Plates = frontOnly
                ? new List<PlateDef> { new PlateDef { Side = PlateSide.Front, Pips = frontPips } }
                : new List<PlateDef>
                {
                    new PlateDef { Side = PlateSide.Front, Pips = frontPips },
                    new PlateDef { Side = PlateSide.Left, Pips = 3 },
                    new PlateDef { Side = PlateSide.Right, Pips = 3 },
                };
            gob.BaseStats.Vitality = 60;
            gob.DropTable = null;
            return db;
        }

        private static (BattleState s, Unit gob, Unit knight) Setup(Coord knightAt, int frontPips = 5, bool frontOnly = false, AbilityDef skill = null)
        {
            var db = Cup(frontPips, frontOnly);
            if (skill != null) db.Abilities[skill.Id] = skill;
            var (s, _) = Battle(db, Stage(("goblin", 2, 3), ("tank", 0, 0)), ("knight", knightAt.X, knightAt.Y), ("mage", 0, 5), ("cleric", 5, 5));
            var gob = s.Units.First(u => u.Def.Id == "goblin" && u.Alive);
            gob.Facing = Down;
            var knight = Hero(s, "knight");
            if (skill != null)
            {
                knight.Bar[0] = new AbilitySlot { AbilityId = skill.Id };
                knight.ActedThisWindow = false;
            }
            return (s, gob, knight);
        }

        private static List<BattleEvent> Drag(BattleState s, Unit hero, Coord to) =>
            BattleEngine.Apply(s, new MoveCommand { HeroId = hero.Id, Path = new List<Coord> { to } });

        private static bool Walled(List<BattleEvent> ev) =>
            ev.Any(e => e is StepBlockedEvent b && b.Reason == "plate") && ev.OfType<AnnounceEvent>().Any(a => a.Id == "walled");

        private static bool Displaced(List<BattleEvent> ev, Unit u, Coord to) => ev.OfType<DisplacedEvent>().Any(d => d.UnitId == u.Id && d.To == to);

        [Test]
        public void Blocks_reads_the_wall_on_the_side_the_slide_comes_from()
        {
            var (_, gob, _) = Setup(new Coord(5, 0));
            Assert.That(ArmorWalls.Blocks(gob, FrontTile), Is.True);
            Assert.That(ArmorWalls.Blocks(gob, LeftTile), Is.True);
            Assert.That(ArmorWalls.Blocks(gob, RightTile), Is.True);
            Assert.That(ArmorWalls.Blocks(gob, BackTile), Is.False, "the open top of the |_|");
        }

        [Test]
        public void A_drag_into_a_walled_side_is_refused([Values(0, 1, 2)] int side)
        {
            var from = new[] { FrontTile, LeftTile, RightTile }[side];
            var (s, gob, knight) = Setup(from);
            var ev = Drag(s, knight, gob.Pos);
            Assert.That(Walled(ev), Is.True);
            Assert.That(ev.OfType<SteppedEvent>().Any(e => e.UnitId == knight.Id), Is.False, "the drag stops at the wall");
            Assert.That(ev.OfType<DisplacedEvent>().Any(d => d.UnitId == gob.Id && d.ByUnitId == knight.Id), Is.False);
        }

        [Test]
        public void A_drag_from_the_open_top_swaps_the_foe_up_one_square()
        {
            var (s, gob, knight) = Setup(BackTile);
            var ev = Drag(s, knight, new Coord(2, 3));
            Assert.That(Walled(ev), Is.False);
            Assert.That(ev.OfType<SteppedEvent>().Any(e => e.UnitId == knight.Id && e.To == new Coord(2, 3)), Is.True);
            Assert.That(Displaced(ev, gob, BackTile), Is.True, "the foe lands on the tile the hero left");
        }

        [Test]
        public void The_drag_preview_stops_at_the_wall_and_swaps_through_the_open_side()
        {
            var (s, gob, knight) = Setup(FrontTile);
            var held = BattleEngine.PreviewMove(s, knight.Id, new List<Coord> { gob.Pos, BackTile });
            Assert.That(held.Blocked, Is.True);
            Assert.That(held.StepsTaken, Is.Empty);
            Assert.That(held.Positions[gob.Id], Is.EqualTo(new Coord(2, 3)));
            Assert.That(held.Positions[knight.Id], Is.EqualTo(FrontTile));

            (s, gob, knight) = Setup(BackTile);
            var swap = BattleEngine.PreviewMove(s, knight.Id, new List<Coord> { gob.Pos });
            Assert.That(swap.Blocked, Is.False);
            Assert.That(swap.Positions[gob.Id], Is.EqualTo(BackTile));
            Assert.That(swap.Positions[knight.Id], Is.EqualTo(new Coord(2, 3)));
        }

        [Test]
        public void A_front_only_soldier_is_refused_from_the_front_only()
        {
            var (s, gob, knight) = Setup(FrontTile, frontOnly: true);
            Assert.That(BattleEngine.PreviewMove(s, knight.Id, new List<Coord> { gob.Pos }).Blocked, Is.True);
            foreach (var from in new[] { LeftTile, RightTile, BackTile })
            {
                (s, gob, knight) = Setup(from, frontOnly: true);
                var p = BattleEngine.PreviewMove(s, knight.Id, new List<Coord> { gob.Pos });
                Assert.That(p.Blocked, Is.False, "from " + from);
                Assert.That(p.Positions[gob.Id], Is.EqualTo(from));
            }
        }

        [Test]
        public void A_foe_pincer_walk_will_not_swap_through_an_allied_foes_wall()
        {
            var (s, gob, _) = Setup(new Coord(5, 0));
            var tank = s.Units.First(u => u.Def.Id == "tank" && u.Alive);
            Assert.That(PincerPlanner.Swappable(gob, tank), Is.True, "the plain rule is unchanged");
            Assert.That(PincerPlanner.Swappable(gob, tank, FrontTile), Is.False);
            Assert.That(PincerPlanner.Swappable(gob, tank, LeftTile), Is.False);
            Assert.That(PincerPlanner.Swappable(gob, tank, BackTile), Is.True);
        }

        [Test]
        public void The_walled_foes_own_step_still_swaps_a_hero()
        {
            var (_, gob, knight) = Setup(FrontTile);
            Assert.That(PincerPlanner.Swappable(knight, gob, gob.Pos), Is.True, "its own walls never stop its own step");
        }

        [Test]
        public void Knockback_into_a_standing_wall_holds()
        {
            var (s, gob, knight) = Setup(FrontTile, skill: Shove(2, 0, false));
            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = knight.Id, Slot = 0, Target = gob.Pos });
            Assert.That(Walled(ev), Is.True);
            Assert.That(ev.OfType<DisplacedEvent>().Any(d => d.UnitId == gob.Id && d.ByUnitId == knight.Id), Is.False);
        }

        [Test]
        public void Knockback_from_the_open_back_shoves()
        {
            var (s, gob, knight) = Setup(BackTile, skill: Shove(1, 0, false));
            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = knight.Id, Slot = 0, Target = gob.Pos });
            Assert.That(Walled(ev), Is.False);
            Assert.That(Displaced(ev, gob, FrontTile), Is.True);
        }

        [Test]
        public void Knockback_goes_through_once_the_blow_breaks_the_wall()
        {
            var (s, gob, knight) = Setup(FrontTile, frontPips: 1, skill: Shove(1, 0, false));
            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = knight.Id, Slot = 0, Target = gob.Pos });
            Assert.That(ev.OfType<PlateBrokenEvent>().Any(), Is.True);
            Assert.That(Walled(ev), Is.False);
            Assert.That(Displaced(ev, gob, BackTile), Is.True);
        }

        [Test]
        public void Pull_still_moves_a_walled_foe()
        {
            var (s, gob, knight) = Setup(new Coord(2, 5), skill: Shove(0, 1, false));
            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = knight.Id, Slot = 0, Target = gob.Pos });
            Assert.That(Walled(ev), Is.False);
            Assert.That(Displaced(ev, gob, FrontTile), Is.True);
        }

        [Test]
        public void Swap_places_still_moves_a_walled_foe()
        {
            var (s, gob, knight) = Setup(FrontTile, skill: Shove(0, 0, true));
            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = knight.Id, Slot = 0, Target = gob.Pos });
            Assert.That(Walled(ev), Is.False);
            Assert.That(Displaced(ev, gob, FrontTile), Is.True);
        }
    }
}
