using System;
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
    /// <summary>The targeting patterns (GG-T3382, BIBLE §5.5): patterns.json, the anchors each pattern lets the caster pick
    /// (<see cref="TargetPatterns.Anchors"/>), the tiles a pick covers (<see cref="TargetPatterns.Affected"/>, one drawn board
    /// per catalogue entry) and the validator.</summary>
    public class TargetPatternTests
    {
        private static Coord C(int x, int y) => new Coord(x, y);

        /// <summary>The '#' tiles of a drawn board, one string per row from the top.</summary>
        private static List<Coord> Grid(params string[] rows)
        {
            Assert.That(rows.Length, Is.EqualTo(BattleConfig.Rows), "a fixture draws every row");
            var list = new List<Coord>();
            for (int y = 0; y < rows.Length; y++)
            {
                Assert.That(rows[y].Length, Is.EqualTo(BattleConfig.Cols), "a fixture draws every column");
                for (int x = 0; x < rows[y].Length; x++) if (rows[y][x] == '#') list.Add(C(x, y));
            }
            return list;
        }

        /// <summary>The knight (the caster) on (2,3), the cleric on (0,6), a goblin on (2,1), a 2×2 boss on (4,5)..(5,6).</summary>
        private static BattleState Board(params Coord[] blocks) =>
            Fight(blocks, new[] { ("goblin", 2, 1), ("boss", 4, 5) }, ("knight", 2, 3), ("cleric", 0, 6));

        private static BattleState Fight(Coord[] blocks, (string cls, int x, int y)[] foes, params (string cls, int x, int y)[] heroes)
        {
            var stage = Stage(foes);
            stage.Blocks.AddRange(blocks);
            return Battle(Mini(), stage, heroes).state;
        }

        private static BattleState Duel((int x, int y) knight, (int x, int y) goblin, params Coord[] blocks) =>
            Fight(blocks, new[] { ("goblin", goblin.x, goblin.y) }, ("knight", knight.x, knight.y));

        private static Unit Knight(BattleState s) => Hero(s, "knight");

        private static TargetPattern Make(PatternAnchor anchor, PatternShape shape, TargetFilter filter = TargetFilter.Any, int size = 0, int range = 0) =>
            new TargetPattern { Id = "test", Anchor = anchor, Shape = shape, Filter = filter, Size = size, Range = range };

        private static List<Coord> Anchors(BattleState s, TargetPattern p) => TargetPatterns.Anchors(s, Knight(s), p);
        private static List<Coord> Affected(BattleState s, TargetPattern p, int x, int y) => TargetPatterns.Affected(s, Knight(s), p, C(x, y));

        // ── One drawn board per catalogue entry ──────────────────────────────────────────────────

        private static IEnumerable<(string Id, Coord Anchor, string[] Rows)> Fixtures()
        {
            yield return ("self", C(2, 3), new[] { "......", "......", "......", "..#...", "......", "......", "......", "......" });
            yield return ("self-burst-1", C(2, 3), new[] { "......", "......", ".###..", ".###..", ".###..", "......", "......", "......" });
            yield return ("self-cross-1", C(2, 3), new[] { "......", "......", "..#...", ".###..", "..#...", "......", "......", "......" });
            yield return ("self-aura-2", C(2, 3), new[] { "......", "..#...", ".###..", "#####.", ".###..", "..#...", "......", "......" });
            yield return ("self-ring-2", C(2, 3), new[] { "......", "#####.", "#...#.", "#...#.", "#...#.", "#####.", "......", "......" });
            yield return ("unit-single", C(2, 1), new[] { "......", "..#...", "......", "......", "......", "......", "......", "......" });
            yield return ("unit-single-ally", C(0, 6), new[] { "......", "......", "......", "......", "......", "......", "#.....", "......" });
            yield return ("unit-adjacent", C(2, 1), new[] { "......", "..#...", "......", "......", "......", "......", "......", "......" });
            yield return ("unit-multi-3", C(5, 6), new[] { "......", "......", "......", "......", "......", "......", ".....#", "......" });
            yield return ("unit-row", C(2, 1), new[] { "......", "######", "......", "......", "......", "......", "......", "......" });
            yield return ("unit-column", C(2, 1), new[] { "..#...", "..#...", "..#...", "..#...", "..#...", "..#...", "..#...", "..#..." });
            yield return ("tile-empty", C(5, 0), new[] { ".....#", "......", "......", "......", "......", "......", "......", "......" });
            yield return ("tile-square-1", C(5, 7), new[] { "......", "......", "......", "......", "......", "......", "....##", "....##" });
            yield return ("tile-diamond-2", C(5, 3), new[] { "......", ".....#", "....##", "...###", "....##", ".....#", "......", "......" });
            yield return ("tile-cross-1", C(0, 0), new[] { "##....", "#.....", "......", "......", "......", "......", "......", "......" });
            yield return ("tile-plus", C(4, 5), new[] { "....#.", "....#.", "....#.", "....#.", "....#.", "######", "....#.", "....#." });
            yield return ("tile-wall-1", C(2, 5), new[] { "......", "......", "......", "......", "......", ".###..", "......", "......" });
            yield return ("tile-wall-1", C(4, 3), new[] { "......", "......", "....#.", "....#.", "....#.", "......", "......", "......" });
            yield return ("tile-wall-1", C(3, 4), new[] { "......", "......", "......", "......", "..###.", "......", "......", "......" });
            yield return ("direction-row", C(3, 3), new[] { "......", "......", "......", "######", "......", "......", "......", "......" });
            yield return ("adjacent-row", C(2, 2), new[] { "......", "......", "######", "......", "......", "......", "......", "......" });
            yield return ("adjacent-column", C(3, 3), new[] { "...#..", "...#..", "...#..", "...#..", "...#..", "...#..", "...#..", "...#.." });
            yield return ("line-to-edge", C(3, 3), new[] { "......", "......", "......", "...###", "......", "......", "......", "......" });
            yield return ("line-to-edge", C(2, 4), new[] { "......", "......", "......", "......", "..#...", "..#...", "..#...", "..#..." });
            yield return ("adjacent-side", C(1, 3), new[] { "......", "......", "......", ".#....", "......", "......", "......", "......" });
            yield return ("all-enemies", C(2, 3), new[] { "......", "..#...", "......", "......", "......", "....##", "....##", "......" });
            yield return ("all-allies", C(2, 3), new[] { "......", "......", "......", "..#...", "......", "......", "#.....", "......" });
            // GG-T3383: the entries the abilities brought.
            yield return ("self-burst-1-ally", C(2, 3), new[] { "......", "......", ".###..", ".###..", ".###..", "......", "......", "......" });
            yield return ("self-burst-2-ally", C(2, 3), new[] { "......", "#####.", "#####.", "#####.", "#####.", "#####.", "......", "......" });
            yield return ("self-cross-1-ally", C(2, 3), new[] { "......", "......", "..#...", ".###..", "..#...", "......", "......", "......" });
            yield return ("self-cross-2-ally", C(2, 3), new[] { "......", "..#...", "..#...", "#####.", "..#...", "..#...", "......", "......" });
            yield return ("self-diamond-2", C(2, 3), new[] { "......", "..#...", ".###..", "#####.", ".###..", "..#...", "......", "......" });
            yield return ("unit-single-any", C(0, 6), new[] { "......", "......", "......", "......", "......", "......", "#.....", "......" });
            yield return ("unit-within-2", C(2, 1), new[] { "......", "..#...", "......", "......", "......", "......", "......", "......" });
            yield return ("unit-within-3", C(2, 1), new[] { "......", "..#...", "......", "......", "......", "......", "......", "......" });
            yield return ("unit-adjacent-ally", C(0, 6), new[] { "......", "......", "......", "......", "......", "......", "#.....", "......" });
            yield return ("unit-within-2-ally", C(0, 6), new[] { "......", "......", "......", "......", "......", "......", "#.....", "......" });
            yield return ("unit-within-3-ally", C(0, 6), new[] { "......", "......", "......", "......", "......", "......", "#.....", "......" });
            yield return ("unit-adjacent-row", C(2, 1), new[] { "......", "######", "......", "......", "......", "......", "......", "......" });
            yield return ("unit-square-1", C(5, 6), new[] { "......", "......", "......", "......", "......", "....##", "....##", "....##" });
            yield return ("unit-cross-1", C(2, 1), new[] { "..#...", ".###..", "..#...", "......", "......", "......", "......", "......" });
            yield return ("tile-empty-adjacent", C(2, 4), new[] { "......", "......", "......", "......", "..#...", "......", "......", "......" });
            yield return ("tile-empty-within-2", C(4, 3), new[] { "......", "......", "......", "....#.", "......", "......", "......", "......" });
            yield return ("tile-empty-within-3", C(5, 3), new[] { "......", "......", "......", ".....#", "......", "......", "......", "......" });
            yield return ("tile-square-1-within-3", C(2, 1), new[] { ".###..", ".###..", ".###..", "......", "......", "......", "......", "......" });
            yield return ("tile-square-1-any", C(0, 7), new[] { "......", "......", "......", "......", "......", "......", "##....", "##...." });
            yield return ("tile-diamond-1", C(3, 0), new[] { "..###.", "...#..", "......", "......", "......", "......", "......", "......" });
            yield return ("tile-diamond-3", C(5, 5), new[] { "......", "......", ".....#", "....##", "...###", "..####", "...###", "....##" });
            yield return ("tile-cross-1-within-3", C(2, 1), new[] { "..#...", ".###..", "..#...", "......", "......", "......", "......", "......" });
            yield return ("tile-cross-1-any", C(5, 7), new[] { "......", "......", "......", "......", "......", "......", ".....#", "....##" });
            yield return ("tile-cross-1-empty", C(3, 3), new[] { "......", "......", "...#..", "..###.", "...#..", "......", "......", "......" });
        }

        private static IEnumerable<TestCaseData> Drawn() =>
            Fixtures().Select(f => new TestCaseData(f.Id, f.Anchor, f.Rows).SetName($"Affected_{f.Id}_at_{f.Anchor.X}_{f.Anchor.Y}"));

        [TestCaseSource(nameof(Drawn))]
        public void A_catalogue_pattern_covers_the_drawn_tiles(string id, Coord anchor, string[] rows)
        {
            var pattern = Real.TryPattern(id);
            Assert.That(pattern, Is.Not.Null, id);
            var s = Board();
            Assert.That(TargetPatterns.Affected(s, Knight(s), pattern, anchor), Is.EqualTo(Grid(rows)));
        }

        [Test]
        public void Every_catalogue_pattern_shape_and_anchor_has_a_fixture()
        {
            Assert.That(Fixtures().Select(f => f.Id).Distinct(), Is.EquivalentTo(Real.Patterns.Keys));
            Assert.That(Real.Patterns.Values.Select(t => t.Shape).Distinct(), Is.EquivalentTo(Enum.GetValues(typeof(PatternShape)).Cast<PatternShape>()));
            Assert.That(Real.Patterns.Values.Select(t => t.Anchor).Distinct(), Is.EquivalentTo(Enum.GetValues(typeof(PatternAnchor)).Cast<PatternAnchor>()));
        }

        // ── Edges and blocked tiles ──────────────────────────────────────────────────────────────

        [Test]
        public void A_line_runs_outward_and_stops_before_a_wall_but_not_at_a_unit()
        {
            var line = Make(PatternAnchor.Direction, PatternShape.LineToEdge);
            Assert.That(Affected(Duel((2, 3), (4, 3)), line, 3, 3), Is.EqualTo(P((3, 3), (4, 3), (5, 3))), "through the goblin");
            Assert.That(Affected(Duel((2, 3), (0, 0)), line, 1, 3), Is.EqualTo(P((1, 3), (0, 3))), "nearest tile first");
            Assert.That(Affected(Duel((2, 3), (0, 0), C(4, 3)), line, 3, 3), Is.EqualTo(P((3, 3))), "stops before the wall");
            Assert.That(Affected(Duel((2, 3), (0, 0), C(3, 3)), line, 3, 3), Is.Empty, "a wall right beside the caster");
        }

        [Test]
        public void An_area_covers_walls_and_is_clipped_at_the_edge()
        {
            var s = Duel((2, 3), (5, 7), C(1, 0));
            Assert.That(Affected(s, Make(PatternAnchor.Tile, PatternShape.Square, size: 1), 0, 0), Is.EqualTo(P((0, 0), (1, 0), (0, 1), (1, 1))));
            Assert.That(Affected(s, Make(PatternAnchor.Tile, PatternShape.Ring, size: 1), 0, 0), Is.EqualTo(P((1, 0), (0, 1), (1, 1))));
        }

        [Test]
        public void An_anchor_the_pattern_cannot_use_covers_nothing()
        {
            var s = Board();
            Assert.That(Affected(s, Make(PatternAnchor.Tile, PatternShape.Row), 6, 3), Is.Empty, "off the board");
            Assert.That(Affected(s, Make(PatternAnchor.Direction, PatternShape.Row), 4, 3), Is.Empty, "not beside the caster");
            Assert.That(Affected(s, Make(PatternAnchor.AdjacentSide, PatternShape.Single), 3, 4), Is.Empty, "a diagonal");
            Assert.That(Affected(s, Make(PatternAnchor.Direction, PatternShape.AdjacentRow), 3, 3), Is.Empty, "a side has no adjacent row");
            Assert.That(Affected(s, Make(PatternAnchor.Direction, PatternShape.AdjacentColumn), 2, 2), Is.Empty, "above has no adjacent column");
        }

        // ── Anchors ──────────────────────────────────────────────────────────────────────────────

        [Test]
        public void Caster_and_none_anchors_give_the_casters_tile()
        {
            var s = Board();
            Assert.That(Anchors(s, Real.TryPattern("self-burst-1")), Is.EqualTo(P((2, 3))));
            Assert.That(Anchors(s, Real.TryPattern("all-enemies")), Is.EqualTo(P((2, 3))));
        }

        [Test]
        public void Unit_anchors_are_every_tile_of_the_units_the_filter_passes()
        {
            var s = Board();
            Assert.That(Anchors(s, Make(PatternAnchor.Unit, PatternShape.Single, TargetFilter.EnemyOnly)), Is.EqualTo(P((2, 1), (4, 5), (5, 5), (4, 6), (5, 6))));
            Assert.That(Anchors(s, Make(PatternAnchor.Unit, PatternShape.Single, TargetFilter.AllyOnly)), Is.EqualTo(P((2, 3), (0, 6))));
            Assert.That(Anchors(s, Make(PatternAnchor.Unit, PatternShape.Single)), Is.EqualTo(P((2, 1), (2, 3), (4, 5), (5, 5), (0, 6), (4, 6), (5, 6))));
        }

        [Test]
        public void Range_measures_a_unit_from_its_nearest_tile()
        {
            var foe = Make(PatternAnchor.Unit, PatternShape.Single, TargetFilter.EnemyOnly, range: 1);
            Assert.That(Anchors(Board(), foe), Is.Empty, "the goblin is 2 away");
            var beside = Fight(new Coord[0], new[] { ("boss", 4, 5) }, ("knight", 3, 5));
            Assert.That(Anchors(beside, foe), Is.EqualTo(P((4, 5), (5, 5), (4, 6), (5, 6))), "the boss is beside the knight, so all of it can be tapped");
        }

        [Test]
        public void An_empty_tile_anchor_skips_units_and_walls_and_keeps_to_its_range()
        {
            var s = Board(C(0, 0));
            var free = Anchors(s, Make(PatternAnchor.Tile, PatternShape.Single, TargetFilter.EmptyOnly));
            Assert.That(free.Count, Is.EqualTo(48 - 1 - 2 - 1 - 4), "48 tiles less a wall, two heroes, a goblin and a 2x2 boss");
            Assert.That(free, Has.No.Member(C(0, 0)).And.No.Member(C(2, 1)).And.No.Member(C(5, 6)));
            Assert.That(Anchors(s, Make(PatternAnchor.Tile, PatternShape.Single, TargetFilter.EmptyOnly, range: 2)), Is.EqualTo(Grid(
                "......",
                "......",
                ".###..",
                "##.##.",
                ".###..",
                "..#...",
                "......",
                "......")));
        }

        [Test]
        public void A_tile_anchor_must_catch_someone_unless_the_filter_is_any()
        {
            var s = Duel((2, 3), (2, 1));
            Assert.That(Anchors(s, Make(PatternAnchor.Tile, PatternShape.Square, TargetFilter.EnemyOnly, size: 1)), Is.EqualTo(Grid(
                ".###..",
                ".###..",
                ".###..",
                "......",
                "......",
                "......",
                "......",
                "......")));
            Assert.That(Anchors(s, Make(PatternAnchor.Tile, PatternShape.Square, TargetFilter.Any, size: 1)).Count, Is.EqualTo(48));
        }

        [Test]
        public void Direction_anchors_are_the_tiles_beside_the_caster_that_reach_someone()
        {
            var row = Make(PatternAnchor.Direction, PatternShape.Row, TargetFilter.EnemyOnly);
            Assert.That(Anchors(Duel((2, 3), (5, 2)), row), Is.EqualTo(P((2, 2))));
            Assert.That(Anchors(Duel((2, 3), (5, 3)), row), Is.EqualTo(P((1, 3), (3, 3))));
            var line = Make(PatternAnchor.Direction, PatternShape.LineToEdge);
            Assert.That(Anchors(Duel((2, 3), (5, 3)), line), Is.EqualTo(P((2, 2), (1, 3), (3, 3), (2, 4))));
            Assert.That(Anchors(Duel((0, 0), (5, 3)), line), Is.EqualTo(P((1, 0), (0, 1))), "a corner has two ways out");
        }

        [Test]
        public void An_adjacent_row_is_picked_up_or_down_and_a_column_left_or_right()
        {
            var s = Board();
            Assert.That(Anchors(s, Make(PatternAnchor.Direction, PatternShape.AdjacentRow)), Is.EqualTo(P((2, 2), (2, 4))));
            Assert.That(Anchors(s, Make(PatternAnchor.Direction, PatternShape.AdjacentColumn)), Is.EqualTo(P((1, 3), (3, 3))));
        }

        [Test]
        public void An_adjacent_side_offers_all_four_sides_taken_or_not()
        {
            var side = Make(PatternAnchor.AdjacentSide, PatternShape.Single);
            Assert.That(Anchors(Duel((2, 3), (3, 3), C(2, 2)), side), Is.EqualTo(P((2, 2), (1, 3), (3, 3), (2, 4))));
        }

        [Test]
        public void A_large_casters_directions_start_past_its_own_body()
        {
            var s = Fight(new Coord[0], new[] { ("boss", 2, 2) }, ("knight", 0, 7));
            var boss = At(s, 2, 2);
            var line = Make(PatternAnchor.Direction, PatternShape.LineToEdge);
            Assert.That(TargetPatterns.Anchors(s, boss, line), Is.EqualTo(P((2, 1), (1, 2), (4, 2), (2, 4))));
            Assert.That(TargetPatterns.Affected(s, boss, line, C(4, 2)), Is.EqualTo(P((4, 2), (5, 2))));
        }

        [Test]
        public void The_same_board_always_gives_the_same_lists()
        {
            foreach (var pattern in Real.Patterns.Values)
            {
                var s = Board();
                var anchors = Anchors(s, pattern);
                Assert.That(Anchors(s, pattern), Is.EqualTo(anchors), pattern.Id);
                foreach (var a in anchors)
                    Assert.That(Affected(s, pattern, a.X, a.Y), Is.EqualTo(Affected(Board(), pattern, a.X, a.Y)), $"{pattern.Id} at {a}");
            }
        }

        // ── The validator ────────────────────────────────────────────────────────────────────────

        private static List<string> Problems(TargetPattern pattern)
        {
            var db = Mini();
            db.Patterns[pattern.Id] = pattern;
            return ContentLoader.Validate(db).Where(p => p.StartsWith("pattern ", StringComparison.Ordinal)).ToList();
        }

        [Test]
        public void The_shipped_catalogue_validates() =>
            Assert.That(ContentLoader.Validate(Real).Where(p => p.Contains("pattern")), Is.Empty);

        [Test]
        public void Every_shipped_ability_names_a_pattern_that_aims_as_its_fields_do()
        {
            foreach (var a in Real.Abilities.Values)
            {
                Assert.That(Real.TryPattern(a.Pattern), Is.Not.Null, a.Id);
                Assert.That(TargetPatterns.Of(a), Is.SameAs(Real.TryPattern(a.Pattern)), a.Id);
                Assert.That(TargetPatterns.SameAim(TargetPatterns.Of(a), TargetPatterns.FromFields(a)), Is.True, a.Id);
            }
        }

        [Test]
        public void A_pattern_that_disagrees_with_the_abilitys_fields_is_a_problem()
        {
            var db = Mini();
            db.Patterns["near"] = new TargetPattern { Id = "near", Anchor = PatternAnchor.Unit, Shape = PatternShape.Single, Filter = TargetFilter.EnemyOnly, Range = 2 };
            db.Abilities["far"] = new AbilityDef { Id = "far", Name = "Far", Kind = AbilityKind.Skill, Pattern = "near", MaxRange = 3 };
            db.Abilities["ok"] = new AbilityDef { Id = "ok", Name = "Ok", Kind = AbilityKind.Skill, Pattern = "near", MaxRange = 2 };
            var problems = ContentLoader.Validate(db).Where(p => p.Contains("disagrees")).ToList();
            Assert.That(problems, Has.Count.EqualTo(1));
            Assert.That(problems[0], Does.StartWith("ability far:"));
        }

        [Test]
        public void An_anchor_the_shape_does_not_support_is_a_problem()
        {
            Assert.That(Problems(Make(PatternAnchor.Tile, PatternShape.LineToEdge)), Has.Some.Contains("shape LineToEdge can't be anchored on Tile"));
            Assert.That(Problems(Make(PatternAnchor.AdjacentSide, PatternShape.Row)), Has.Some.Contains("shape Row can't be anchored on AdjacentSide"));
            Assert.That(Problems(Make(PatternAnchor.None, PatternShape.Single)), Has.Some.Contains("shape Single can't be anchored on None"));
            Assert.That(Problems(Make(PatternAnchor.Caster, PatternShape.Wall, size: 1)), Has.Some.Contains("shape Wall can't be anchored on Caster"));
        }

        [Test]
        public void Numbers_out_of_range_or_unused_are_problems()
        {
            Assert.That(Problems(Make(PatternAnchor.Tile, PatternShape.Square)), Has.Some.Contains("Size 0 outside 1..7"));
            Assert.That(Problems(Make(PatternAnchor.Tile, PatternShape.Ring, size: 8)), Has.Some.Contains("Size 8 outside 1..7"));
            Assert.That(Problems(Make(PatternAnchor.Tile, PatternShape.Row, size: 1)), Has.Some.Contains("Size means nothing on a Row"));
            Assert.That(Problems(Make(PatternAnchor.Tile, PatternShape.Row, range: 13)), Has.Some.Contains("Range 13 outside 0..12"));
            Assert.That(Problems(Make(PatternAnchor.Direction, PatternShape.Row, range: 1)), Has.Some.Contains("Range is only for a Tile or Unit anchor"));

            var none = Make(PatternAnchor.Unit, PatternShape.Single); none.Picks = 0;
            Assert.That(Problems(none), Has.Some.Contains("Picks 0 outside 1..6"));
            var tiles = Make(PatternAnchor.Tile, PatternShape.Single); tiles.Picks = 2;
            Assert.That(Problems(tiles), Has.Some.Contains("more than one pick needs a Unit anchor"));
        }

        [Test]
        public void A_filter_that_does_not_fit_is_a_problem()
        {
            Assert.That(Problems(Make(PatternAnchor.Unit, PatternShape.Single, TargetFilter.EmptyOnly)), Has.Some.Contains("EmptyOnly needs an anchor that is a picked tile"));
            Assert.That(Problems(Make(PatternAnchor.None, PatternShape.AllEnemies)), Has.Some.Contains("AllEnemies needs the EnemyOnly filter"));
            Assert.That(Problems(Make(PatternAnchor.None, PatternShape.AllAllies)), Has.Some.Contains("AllAllies needs the AllyOnly filter"));
        }

        [Test]
        public void An_ability_may_name_only_a_known_pattern()
        {
            var db = Mini();
            db.Patterns["unit-single"] = Real.TryPattern("unit-single");
            db.Abilities["fireball"].Pattern = "unit-single";
            db.Abilities["heal"].Pattern = "no-such-pattern";
            var problems = ContentLoader.Validate(db).Where(p => p.Contains("unknown pattern")).ToList();
            Assert.That(problems, Is.EqualTo(new[] { "ability heal: unknown pattern 'no-such-pattern'" }));
        }
    }
}
