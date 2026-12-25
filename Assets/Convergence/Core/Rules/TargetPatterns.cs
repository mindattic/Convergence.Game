using System;
using System.Collections.Generic;
using Convergence.Core.Battle;
using Convergence.Core.Content;

namespace Convergence.Core.Rules
{
    /// <summary>Resolves a <see cref="TargetPattern"/> on a board (GG-T3382, BIBLE §5.5): which anchors can be picked and which
    /// tiles a pick covers. Pure: reads the state, changes nothing, and the same input gives the same list in the same order.
    /// Rules of one ability (a tame, a vault, a trap its element clears) are not a pattern's business.</summary>
    public static class TargetPatterns
    {
        /// <summary>The pickable anchor tiles, row by row. A Unit anchor lists every tile of a legal unit's footprint. A Caster
        /// or None anchor has nothing to pick and gives the caster's own tile, so a caller always has one to pass to
        /// <see cref="Affected"/>. A wall tile can be picked unless the filter is EmptyOnly.</summary>
        public static List<Coord> Anchors(BattleState s, Unit caster, TargetPattern pattern)
        {
            var list = new List<Coord>();
            if (pattern.Anchor == PatternAnchor.Caster || pattern.Anchor == PatternAnchor.None)
            {
                list.Add(caster.Pos);
                return list;
            }
            foreach (var c in Board())
                if (InReach(s, caster, pattern, c) && Accepts(s, caster, pattern, c)) list.Add(c);
            return list;
        }

        /// <summary>The tiles the pattern covers when set down on <paramref name="anchor"/>, clipped to the board: row by row,
        /// except a LineToEdge, which runs outward from the caster. Walls are covered like any tile; only a LineToEdge stops at
        /// them. The filter is not applied, so a preview can draw an anchor that catches nobody. Empty for an anchor off the
        /// board, or a Direction or AdjacentSide anchor that is not beside the caster (on the axis the shape needs).</summary>
        public static List<Coord> Affected(BattleState s, Unit caster, TargetPattern pattern, Coord anchor)
        {
            var list = new List<Coord>();
            if (pattern.Shape == PatternShape.AllEnemies || pattern.Shape == PatternShape.AllAllies)
            {
                var team = pattern.Shape == PatternShape.AllAllies ? caster.Team : caster.Team.Opposite();
                foreach (var c in Board())
                {
                    var u = s.UnitAt(c);
                    if (u != null && u.Team == team && TargetResolver.Passes(pattern.Filter, caster, u)) list.Add(c);
                }
                return list;
            }
            if (!BattleState.InBounds(anchor)) return list;
            Coord? dir = null;
            if (IsBeside(pattern.Anchor))
            {
                dir = DirectionOf(caster, pattern.Shape, anchor);
                if (dir == null) return list;
            }
            if (pattern.Shape == PatternShape.LineToEdge)
            {
                if (dir == null) return list;
                for (var c = anchor; s.Walkable(c); c += dir.Value) list.Add(c);
                return list;
            }
            foreach (var c in Board())
                if (Covers(pattern, caster.Pos, anchor, c)) list.Add(c);
            return list;
        }

        /// <summary>The pattern <paramref name="a"/> aims with (GG-T3383): the catalogue entry it names, or, for an ability built
        /// in code (a consumable's), one read from its own fields. Null for no ability.</summary>
        public static TargetPattern Of(AbilityDef a) =>
            a == null ? null : a.Pattern != null && a.NamedPattern != null ? a.NamedPattern : FromFields(a);

        /// <summary>The pattern an ability's Shape, Radius, Mode, Filter, MaxRange, MaxPicks and AdjacentOnly describe.
        /// AdjacentOnly gives a range of 1 to a picked unit or a picked empty tile; the resolver still asks for the side.</summary>
        public static TargetPattern FromFields(AbilityDef a)
        {
            var t = new TargetPattern { Id = a.Pattern, Shape = ShapeOf(a.Shape), Filter = a.Filter };
            if (a.Shape == TargetShape.Self) // the caster, whatever the filter says
            {
                t.Anchor = PatternAnchor.Caster;
                t.Filter = TargetFilter.Any;
                return t;
            }
            if (IsTeam(t)) { t.Anchor = PatternAnchor.None; return t; }
            if (IsSized(t.Shape)) t.Size = a.Radius;
            switch (a.Mode)
            {
                case TargetMode.Auto: t.Anchor = PatternAnchor.Caster; break;
                case TargetMode.PickDirection: t.Anchor = PatternAnchor.Direction; break;
                case TargetMode.PickTile:
                    t.Anchor = PatternAnchor.Tile;
                    t.Range = a.AdjacentOnly && a.Filter == TargetFilter.EmptyOnly && !a.Vaults && a.Afterimage <= 0 ? 1 : a.MaxRange;
                    break;
                default:
                    t.Anchor = PatternAnchor.Unit;
                    t.Range = a.AdjacentOnly ? 1 : a.MaxRange;
                    if (a.Mode == TargetMode.PickMulti) t.Picks = Math.Max(1, a.MaxPicks);
                    break;
            }
            return t;
        }

        private static PatternShape ShapeOf(TargetShape shape)
        {
            switch (shape)
            {
                case TargetShape.Square: return PatternShape.Square;
                case TargetShape.Diamond: return PatternShape.Diamond;
                case TargetShape.Cross: return PatternShape.Cross;
                case TargetShape.Plus: return PatternShape.Plus;
                case TargetShape.Row: return PatternShape.Row;
                case TargetShape.Column: return PatternShape.Column;
                case TargetShape.Wall: return PatternShape.Wall;
                case TargetShape.AllEnemies: return PatternShape.AllEnemies;
                case TargetShape.AllAllies: return PatternShape.AllAllies;
                default: return PatternShape.Single;
            }
        }

        /// <summary>Do the two patterns aim alike, whatever their ids?</summary>
        public static bool SameAim(TargetPattern a, TargetPattern b) =>
            a.Anchor == b.Anchor && a.Shape == b.Shape && a.Size == b.Size && a.Range == b.Range && a.Filter == b.Filter && a.Picks == b.Picks;

        internal static string Describe(TargetPattern t) => $"{t.Anchor} {t.Shape} size {t.Size} range {t.Range} {t.Filter} x{t.Picks}";

        /// <summary>Nothing to pick: the ability resolves on the caster's tile or on a whole team.</summary>
        public static bool IsAuto(TargetPattern t) => t.Anchor == PatternAnchor.None || t.Anchor == PatternAnchor.Caster;

        public static bool IsAuto(AbilityDef a) => IsAuto(Of(a));

        /// <summary>The caster alone.</summary>
        public static bool IsSelf(TargetPattern t) => t.Anchor == PatternAnchor.Caster && t.Shape == PatternShape.Single && t.Filter == TargetFilter.Any;

        /// <summary>A whole team, wherever it stands.</summary>
        public static bool IsTeam(TargetPattern t) => t.Shape == PatternShape.AllEnemies || t.Shape == PatternShape.AllAllies;

        /// <summary>One picked unit and nothing around it.</summary>
        public static bool IsOneUnit(TargetPattern t) => t.Anchor == PatternAnchor.Unit && t.Shape == PatternShape.Single && t.Picks == 1;

        /// <summary>One picked tile that must be empty, whatever is covered around it.</summary>
        public static bool IsEmptyTile(TargetPattern t) => t.Anchor == PatternAnchor.Tile && t.Filter == TargetFilter.EmptyOnly;

        /// <summary>The tiles the shape covers around <paramref name="anchor"/>, clipped to the board, row by row, wherever the
        /// caster now stands (a cast can land after it moved, so unlike <see cref="Affected"/> a Direction anchor need not be
        /// beside it). <paramref name="from"/>, the caster's tile, orients a Wall; without it the wall is a row. Empty for a
        /// whole team and for a LineToEdge, which need the board: use <see cref="Affected"/>.</summary>
        public static List<Coord> Tiles(TargetPattern pattern, Coord anchor, Coord? from = null)
        {
            var list = new List<Coord>();
            foreach (var c in Board())
                if (Covers(pattern, from ?? anchor, anchor, c)) list.Add(c);
            return list;
        }

        /// <summary>Can <paramref name="shape"/> be set down on <paramref name="anchor"/>? The validator refuses the rest.</summary>
        public static bool Supports(PatternShape shape, PatternAnchor anchor)
        {
            switch (shape)
            {
                case PatternShape.AllEnemies:
                case PatternShape.AllAllies: return anchor == PatternAnchor.None;
                case PatternShape.AdjacentRow:
                case PatternShape.AdjacentColumn:
                case PatternShape.LineToEdge: return anchor == PatternAnchor.Direction;
                case PatternShape.Wall: return anchor == PatternAnchor.Tile || anchor == PatternAnchor.Unit || anchor == PatternAnchor.Direction;
                case PatternShape.Single: return anchor != PatternAnchor.None;
                default: return anchor != PatternAnchor.None && anchor != PatternAnchor.AdjacentSide;
            }
        }

        /// <summary>Does <paramref name="shape"/> read <see cref="TargetPattern.Size"/>?</summary>
        public static bool IsSized(PatternShape shape) =>
            shape == PatternShape.Square || shape == PatternShape.Diamond || shape == PatternShape.Cross
            || shape == PatternShape.Ring || shape == PatternShape.Wall;

        private static bool IsBeside(PatternAnchor a) => a == PatternAnchor.Direction || a == PatternAnchor.AdjacentSide;

        /// <summary>Every board tile, row by row.</summary>
        private static IEnumerable<Coord> Board()
        {
            for (int y = 0; y < BattleConfig.Rows; y++)
                for (int x = 0; x < BattleConfig.Cols; x++)
                    yield return new Coord(x, y);
        }

        /// <summary>Is tile <paramref name="c"/> near enough to pick: beside the caster on the shape's axis, or within Range?</summary>
        public static bool InReach(BattleState s, Unit caster, TargetPattern pattern, Coord c)
        {
            if (IsBeside(pattern.Anchor)) return DirectionOf(caster, pattern.Shape, c) != null;
            if (pattern.Range <= 0) return true;
            if (pattern.Anchor != PatternAnchor.Unit) return caster.DistanceTo(c) <= pattern.Range;
            var u = s.UnitAt(c);
            return u != null && caster.DistanceTo(u) <= pattern.Range;
        }

        private static bool Accepts(BattleState s, Unit caster, TargetPattern pattern, Coord c)
        {
            var u = s.UnitAt(c);
            if (pattern.Anchor == PatternAnchor.Unit) return u != null && TargetResolver.Passes(pattern.Filter, caster, u);
            if (pattern.Filter == TargetFilter.Any) return true;
            if (pattern.Filter == TargetFilter.EmptyOnly) return u == null && s.TrapAt(c) == null && s.Walkable(c);
            foreach (var t in Affected(s, caster, pattern, c))
            {
                var hit = s.UnitAt(t);
                if (hit != null && TargetResolver.Passes(pattern.Filter, caster, hit)) return true;
            }
            return false;
        }

        /// <summary>The step from the caster to <paramref name="anchor"/> when it is one of its four neighbour tiles
        /// (<see cref="TargetResolver.DirectionTile"/>) on an axis the shape allows; else null.</summary>
        private static Coord? DirectionOf(Unit caster, PatternShape shape, Coord anchor)
        {
            foreach (var d in Coord.Cardinals)
            {
                if (shape == PatternShape.AdjacentRow && d.Y == 0) continue;
                if (shape == PatternShape.AdjacentColumn && d.X == 0) continue;
                if (TargetResolver.DirectionTile(caster, d) == anchor) return d;
            }
            return null;
        }

        private static bool Covers(TargetPattern pattern, Coord from, Coord anchor, Coord c)
        {
            int dx = Math.Abs(c.X - anchor.X), dy = Math.Abs(c.Y - anchor.Y), size = pattern.Size;
            switch (pattern.Shape)
            {
                case PatternShape.Single: return dx == 0 && dy == 0;
                case PatternShape.Square: return Math.Max(dx, dy) <= size;
                case PatternShape.Diamond: return dx + dy <= size;
                case PatternShape.Cross: return (dx == 0 && dy <= size) || (dy == 0 && dx <= size);
                case PatternShape.Plus: return dx == 0 || dy == 0;
                case PatternShape.Row:
                case PatternShape.AdjacentRow: return dy == 0;
                case PatternShape.Column:
                case PatternShape.AdjacentColumn: return dx == 0;
                case PatternShape.Ring: return Math.Max(dx, dy) == size;
                case PatternShape.Wall: // across the line from the caster: a column when that line runs mostly sideways
                    return Math.Abs(anchor.X - from.X) > Math.Abs(anchor.Y - from.Y) ? dx == 0 && dy <= size : dy == 0 && dx <= size;
                default: return false;
            }
        }
    }
}
