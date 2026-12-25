using System;
using System.Collections.Generic;
using Convergence.Core.Battle;
using Convergence.Core.Content;

namespace Convergence.Core.Rules
{
    /// <summary>The aim-mode catalogue (plan abilities-screen-and-info §3, GG-T2141): every ability aims one of these ways.
    /// None: commit casts at once (self, the whole board, a passive, a Smokebomb). Unit: tap a highlighted unit. Multi: tap
    /// up to <see cref="TargetPattern.Picks"/> units, then Confirm. Direction: tap one of 4 arrows around the caster. Tile:
    /// tap a tile, its area previewed.</summary>
    public enum Aim { None, Unit, Multi, Direction, Tile }

    /// <summary>How an ability aims and whom it catches (bible §5, GG-LAW-5): its <see cref="TargetPattern"/>
    /// (<see cref="TargetPatterns.Of"/>) plus the rules of its own that a pattern doesn't carry.</summary>
    public static class TargetResolver
    {
        /// <param name="from">Where the ability comes from (the caster's tile): orients a <see cref="TargetShape.Wall"/>, a line
        /// of 2 × <paramref name="radius"/> + 1 through the anchor across the line from it (|dx| &gt; |dy|: a column, else a
        /// row; no <paramref name="from"/>: a row). Every other shape ignores it.</param>
        public static List<Coord> Tiles(Coord anchor, TargetShape shape, int radius, Coord? from = null)
        {
            var list = new List<Coord>();
            bool wallColumn = shape == TargetShape.Wall && from.HasValue
                && Math.Abs(anchor.X - from.Value.X) > Math.Abs(anchor.Y - from.Value.Y);
            for (int y = 0; y < BattleConfig.Rows; y++)
                for (int x = 0; x < BattleConfig.Cols; x++)
                {
                    var c = new Coord(x, y);
                    int dx = Math.Abs(x - anchor.X), dy = Math.Abs(y - anchor.Y);
                    bool hit;
                    switch (shape)
                    {
                        case TargetShape.Self:
                        case TargetShape.SingleActor:
                        case TargetShape.SingleTile: hit = dx == 0 && dy == 0; break;
                        case TargetShape.Square: hit = Math.Max(dx, dy) <= radius; break;
                        case TargetShape.Diamond: hit = dx + dy <= radius; break;
                        case TargetShape.Cross: hit = (dx == 0 && dy <= radius) || (dy == 0 && dx <= radius); break;
                        case TargetShape.Plus: hit = dx == 0 || dy == 0; break;
                        case TargetShape.Row: hit = dy == 0; break;
                        case TargetShape.Column: hit = dx == 0; break;
                        case TargetShape.Wall: hit = wallColumn ? dx == 0 && dy <= radius : dy == 0 && dx <= radius; break;
                        default: hit = false; break;
                    }
                    if (hit) list.Add(c);
                }
            return list;
        }

        public static bool Passes(TargetFilter filter, Unit caster, Unit u)
        {
            // A neutral recruitable (GG-T132) is nobody's foe: only a hero's ally-only ability (a heal, a ward) reaches it.
            if (u.IsNeutral) return filter == TargetFilter.AllyOnly && caster.IsHero;
            if (u.IsProne && caster != null && u.Team != caster.Team) return false; // GG-T2440: hidden from every foe's ability
            switch (filter)
            {
                case TargetFilter.EnemyOnly: return u.Team != caster.Team;
                case TargetFilter.AllyOnly: return u.Team == caster.Team;
                case TargetFilter.EmptyOnly: return false;
                default: return true;
            }
        }

        /// <summary>Distinct living units affected by an ability anchored at <paramref name="anchor"/>.</summary>
        public static List<Unit> Collect(BattleState s, AbilityDef a, Unit caster, Coord anchor)
        {
            var result = new List<Unit>();
            var p = TargetPatterns.Of(a);
            if (TargetPatterns.IsTeam(p))
            {
                var team = p.Shape == PatternShape.AllAllies ? caster.Team : caster.Team.Opposite();
                foreach (var u in s.Units)
                    if (u.Alive && u.Team == team && Passes(p.Filter, caster, u) && Tagged(a, u)) result.Add(u);
                return result;
            }
            if (TargetPatterns.IsSelf(p))
            {
                if (caster.Alive) result.Add(caster);
                return result;
            }
            foreach (var c in TargetPatterns.Tiles(p, anchor, caster?.Pos))
            {
                var u = s.UnitAt(c);
                if (u != null && !result.Contains(u) && Passes(p.Filter, caster, u) && Tagged(a, u)) result.Add(u);
            }
            return result;
        }

        /// <summary>GG-T879: an ability with <see cref="AbilityDef.OnlyVsTag"/> catches only units whose class carries it.</summary>
        private static bool Tagged(AbilityDef a, Unit u) => a.OnlyVsTag == null || (u.Def != null && u.Def.HasTag(a.OnlyVsTag));

        /// <summary>How the player aims <paramref name="a"/> (<see cref="Aim"/>).</summary>
        public static Aim AimOf(AbilityDef a)
        {
            if (a == null || a.Trigger != null || a.Kind == AbilityKind.Passive || a.Kind == AbilityKind.Reactive) return Aim.None;
            var p = TargetPatterns.Of(a);
            switch (p.Anchor)
            {
                case PatternAnchor.Unit: return p.Picks > 1 ? Aim.Multi : Aim.Unit;
                case PatternAnchor.Direction:
                case PatternAnchor.AdjacentSide: return Aim.Direction;
                case PatternAnchor.Tile: return Aim.Tile;
                default: return Aim.None;
            }
        }

        /// <summary>Does the pick name a unit (each pick does, when there are several)?</summary>
        public static bool PicksUnit(AbilityDef a) => a != null && TargetPatterns.Of(a).Anchor == PatternAnchor.Unit;

        /// <summary>A <see cref="PatternAnchor.Direction"/> pick: the first tile past the caster's footprint from its anchor
        /// tile, stepping <paramref name="dir"/> (a <see cref="Coord.Cardinals"/> entry); null off the board.</summary>
        public static Coord? DirectionTile(Unit caster, Coord dir)
        {
            if (caster == null) return null;
            var c = caster.Pos;
            var own = new HashSet<Coord>(caster.Tiles());
            do c += dir; while (own.Contains(c));
            return BattleState.InBounds(c) ? c : (Coord?)null;
        }

        /// <summary>Is <paramref name="target"/> one of the caster's four <see cref="DirectionTile"/>s?</summary>
        public static bool IsDirectionTile(Unit caster, Coord target)
        {
            foreach (var d in Coord.Cardinals)
                if (DirectionTile(caster, d) == target) return true;
            return false;
        }

        /// <summary>GG-T2141: the picks of a pattern with several: 1 to <see cref="TargetPattern.Picks"/> legal tiles, each a different unit.</summary>
        public static bool IsValidPicks(BattleState s, AbilityDef a, Unit caster, IReadOnlyList<Coord> picks)
        {
            if (picks == null || picks.Count == 0 || picks.Count > TargetPatterns.Of(a).Picks) return false;
            var seen = new HashSet<Unit>();
            foreach (var c in picks)
                if (!IsValidPick(s, a, caster, c) || !seen.Add(s.UnitAt(c))) return false;
            return true;
        }

        /// <summary>Is <paramref name="target"/> a legal pick for this ability (one pick; any tile is when there is nothing to pick)?
        /// Unlike <see cref="TargetPatterns.Anchors"/>, which knows only the pattern, this lets an EmptyOnly pick land on a wall
        /// tile and wants an Any tile pick to catch something (GG-T3383).</summary>
        public static bool IsValidPick(BattleState s, AbilityDef a, Unit caster, Coord target)
        {
            if (!BattleState.InBounds(target)) return false;
            var occ = s.UnitAt(target);
            var p = TargetPatterns.Of(a);
            if (TargetPatterns.IsAuto(p)) return true;
            // GG-T2141: a direction pick is a tile beside the caster. GG-T865, GG-T3591: a unit or tile pick is within Range,
            // footprint Manhattan to the picked unit or tile.
            if (caster == null ? p.Range > 0 : !TargetPatterns.InReach(s, caster, p, target)) return false;
            bool unit = p.Anchor == PatternAnchor.Unit;
            if (a.Afterimage > 0) return Afterimage.CanDash(s, caster, target, a.Afterimage); // GG-T867: a straight dash to an empty tile
            if (p.Filter == TargetFilter.EmptyOnly)
            {
                if (occ != null || s.TrapAt(target) != null) return false;
                if (a.Vaults) return PoleVault.Over(s, caster, target) != null; // GG-T868: the free tile beyond a unit beside the caster
                return !a.AdjacentOnly || caster.IsBesideTile(target);
            }
            if (a.AdjacentOnly && (occ == null || !caster.IsAdjacentTo(occ))) return false;
            if (a.RedirectsDebuffs && !RedirectFlow.Can(s, caster, occ)) return false; // GG-T887: an ally with a debuff, a foe to take it
            if (a.StealsBoon && !SwipeBoon.Can(s, caster, occ, a)) return false; // GG-T866, GG-T3584: a foe in reach wearing a boon
            // A tame (GG-T303) only ever picks a tameable monster: never a Sentient foe, a boss or remains.
            if (a.Tame > 0f && unit && !Taming.Tameable(occ)) return false;
            if (unit) return occ != null && Passes(p.Filter, caster, occ);
            if (a.Magnetizes > 0) return Magnetize.Caught(s, a, caster, target).Count > 0; // GG-T878: a tile some metal foe is gripped toward
            // Any other pick: an in-bounds tile whose shape catches at least one valid unit, or a trap its tile reactions clear (GG-T371).
            return Collect(s, a, caster, target).Count > 0 || TileReactions.ReachesTrap(s, a, caster, target);
        }

        /// <summary>Auto-mode anchor: the caster's own tile (Self / Cross around caster / All*).</summary>
        public static Coord AutoAnchor(Unit caster) => caster.Pos;
    }
}
