using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3591: MaxRange limits a PickTile ability's picked tile (footprint Manhattan from the caster, the measure
    /// a unit pick uses), so the Ronin's Drifting Step lands within 2; a tile pick with no MaxRange still lands anywhere.</summary>
    public class TileMaxRangeTests
    {
        private static AbilityDef Step(int maxRange) => new AbilityDef
        {
            Id = "step" + maxRange, Name = "Step", Kind = AbilityKind.Skill, CooldownTurns = 3, Shape = TargetShape.SingleTile,
            Mode = TargetMode.PickTile, Filter = TargetFilter.EmptyOnly, IsTeleport = true, MaxRange = maxRange,
        };

        /// <summary>The knight at (2,6); a goblin far off at (5,0); every tile up the knight's column is free.</summary>
        private static (BattleState s, Unit knight) Board(ContentDb db)
        {
            var (s, _) = Battle(db, Stage(("goblin", 5, 0)), ("knight", 2, 6));
            return (s, Hero(s, "knight"));
        }

        [Test]
        public void A_tile_pick_with_MaxRange_lands_two_tiles_off_but_not_three()
        {
            var db = Mini();
            var a = Step(2);
            db.Abilities[a.Id] = a;
            var (s, k) = Board(db);
            Assert.That(TargetResolver.IsValidPick(s, a, k, new Coord(2, 5)), Is.True, "1 tile off");
            Assert.That(TargetResolver.IsValidPick(s, a, k, new Coord(2, 4)), Is.True, "2 tiles off");
            Assert.That(TargetResolver.IsValidPick(s, a, k, new Coord(3, 5)), Is.True, "2 tiles off, diagonal");
            Assert.That(TargetResolver.IsValidPick(s, a, k, new Coord(2, 3)), Is.False, "3 tiles off");
            Assert.That(TargetResolver.IsValidPick(s, a, k, new Coord(4, 5)), Is.False, "3 tiles off, bent");
            Assert.That(ContentLoader.Validate(db).Where(p => p.Contains(a.Id)), Is.Empty, "MaxRange is valid on a PickTile");
        }

        [Test]
        public void A_tile_pick_without_MaxRange_still_lands_anywhere_free()
        {
            var db = Mini();
            var a = Step(0);
            db.Abilities[a.Id] = a;
            var (s, k) = Board(db);
            Assert.That(TargetResolver.IsValidPick(s, a, k, new Coord(2, 3)), Is.True, "3 tiles off");
            Assert.That(TargetResolver.IsValidPick(s, a, k, new Coord(0, 0)), Is.True, "across the board");
            Assert.That(TargetResolver.IsValidPick(s, a, k, new Coord(5, 0)), Is.False, "still never onto a unit");
        }

        [Test]
        public void Drifting_step_ships_as_a_two_tile_step()
        {
            var a = Real.Abilities["ronin_drifting_step"];
            Assert.That((a.Mode, a.IsTeleport, a.MaxRange), Is.EqualTo((TargetMode.PickTile, true, 2)));
            var mine = ContentLoader.Validate(Real).Where(p => p.Contains("ronin_drifting_step")).ToList();
            Assert.That(mine, Is.Empty, string.Join("\n", mine));
        }
    }
}
