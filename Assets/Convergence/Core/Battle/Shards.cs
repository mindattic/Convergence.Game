using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Battle
{
    /// <summary>
    /// GG-T3111 (BIBLE §14.26): a Somnolith shard on the board. Telegraphed for a party turn on its target tile, then
    /// landed (<see cref="Landed"/>) for <see cref="BattleConfig.ShardLifetime"/> party turns.
    /// </summary>
    public sealed class Shard
    {
        public int Id;
        /// <summary>Where it is: the tile it is telegraphed on, then the tile it landed on.</summary>
        public Coord At;
        public bool Landed;
        /// <summary>Party turns it has left once landed (counts down at each party turn's start; 0 = it dissolves).</summary>
        public int TurnsLeft;
        /// <summary>A per-shard seed for the view's look, so no two shards match.</summary>
        public int Seed;
        public Shard Clone() => (Shard)MemberwiseClone();
    }

    /// <summary>
    /// GG-T3111 (BIBLE §14.26): pure reads of the falling Somnolith shards: where one may fall, who stands on one,
    /// whom a landing crushes and where the survivor goes, whether a pincer is aligned with one, and what the bots make of it. The runner drops, lands, spends and dissolves
    /// them (<c>BattleRunner.Shards</c>).
    /// </summary>
    public static class Shards
    {
        /// <summary>The chance a party turn of a battle in region <paramref name="region"/> (1..8; 0 = no shards, a drill
        /// or the Crucible) telegraphs a shard, rising from <see cref="BattleConfig.ShardChanceBase"/> by
        /// <see cref="BattleConfig.ShardChancePerRegion"/> a region.</summary>
        public static float Chance(int region)
        {
            if (region <= 0) return 0f;
            int r = Math.Min(region, BattleConfig.ShardRegions);
            return BattleConfig.ShardChanceBase + BattleConfig.ShardChancePerRegion * (r - 1);
        }

        /// <summary>A tile a shard may be telegraphed on: walkable, with no board item, trap, painted region tile or other
        /// shard (telegraphed or landed). A unit may stand there: the telegraph is the warning, and the shard crushes it.</summary>
        public static bool Free(BattleState s, Coord c, Shard except = null)
        {
            if (!s.Walkable(c) || !s.ItemFree(c) || s.Region.At(c) != null || s.Traps.Exists(t => t.At == c)) return false;
            foreach (var sh in s.Shards) if (sh != except && sh.At == c) return false;
            return true;
        }

        /// <summary>The target tiles of rows <see cref="BattleConfig.ShardMinRow"/>..<see cref="BattleConfig.ShardMaxRow"/>,
        /// row by row, left to right.</summary>
        public static List<Coord> Targets(BattleState s)
        {
            var free = new List<Coord>();
            for (int y = BattleConfig.ShardMinRow; y <= BattleConfig.ShardMaxRow; y++)
                for (int x = 0; x < BattleConfig.Cols; x++)
                {
                    var c = new Coord(x, y);
                    if (Free(s, c)) free.Add(c);
                }
            return free;
        }

        /// <summary>The share of its max HP a unit crushed by a landing shard loses: <see cref="BattleConfig.ShardCrushBossDamage"/>
        /// for a multi-tile unit (a 2x2 boss touching the tile), else <see cref="BattleConfig.ShardCrushDamage"/>.</summary>
        public static float CrushFraction(Unit u) => u.IsMultiTile ? BattleConfig.ShardCrushBossDamage : BattleConfig.ShardCrushDamage;

        /// <summary>The crush damage a landing shard deals <paramref name="u"/> (at least 1).</summary>
        public static int CrushDamage(Unit u) => Math.Max(1, (int)Math.Round(u.MaxHp * CrushFraction(u)));

        /// <summary>Where a one-tile survivor of a crush on <paramref name="from"/> is shoved: the nearest tile it may stand
        /// on with no unit, movable or landed shard (Manhattan), ties to the lower row, then the lower column. Null: none.</summary>
        public static Coord? ShoveTile(BattleState s, Unit u, Coord from)
        {
            Coord? best = null; int bestD = int.MaxValue;
            for (int y = 0; y < BattleConfig.Rows; y++)
                for (int x = 0; x < BattleConfig.Cols; x++)
                {
                    var c = new Coord(x, y);
                    int d = c.Manhattan(from);
                    if (d == 0 || d >= bestD || !s.WalkableFor(c, u) || s.UnitAt(c) != null || s.MovableAt(c) != null) continue;
                    bool shard = false;
                    foreach (var sh in s.Shards) if (sh.At == c) shard = true;
                    if (shard) continue;
                    best = c; bestD = d;
                }
            return best;
        }

        /// <summary>The telegraphed (not yet landed) shard under <paramref name="u"/>'s footprint were it anchored at
        /// <paramref name="anchor"/>, or null: the tile it will crush.</summary>
        public static Shard TelegraphedUnder(BattleState s, Unit u, Coord anchor)
        {
            if (s.Shards.Count == 0 || u == null) return null;
            foreach (var sh in s.Shards)
                if (!sh.Landed && Covers(u, anchor, sh.At)) return sh;
            return null;
        }

        /// <summary>The landed shard on <paramref name="c"/>, or null.</summary>
        public static Shard At(BattleState s, Coord c)
        {
            foreach (var sh in s.Shards) if (sh.Landed && sh.At == c) return sh;
            return null;
        }

        /// <summary>The landed shard under <paramref name="u"/>'s footprint were it anchored at <paramref name="anchor"/>
        /// (the first in drop order). A body, egg, bone pile or burrowed unit stands on none.</summary>
        public static Shard Under(BattleState s, Unit u, Coord anchor)
        {
            if (s.Shards.Count == 0 || u == null || u.IsCorpse || u.IsRemains || u.IsEgg || u.Burrowed) return null;
            foreach (var sh in s.Shards)
                if (sh.Landed && Covers(u, anchor, sh.At)) return sh;
            return null;
        }

        public static Shard Under(BattleState s, Unit u) => u == null || !u.OnBoard ? null : Under(s, u, u.Pos);

        /// <summary>The fraction a hero's Skill or Spell cast from a shard gains on its damage and healing
        /// (<see cref="BattleConfig.ShardCastBonus"/>); 0 off every shard, for a foe and for an Item.</summary>
        public static float CastBonus(Shard shard, Unit caster, AbilityDef a) =>
            shard == null || caster == null || caster.Team != Team.Hero || a == null || a.Kind == AbilityKind.Item ? 0f : BattleConfig.ShardCastBonus;

        /// <summary>The landed shard a pincer attacker standing at <paramref name="at"/> is aligned with, like a supporter: on
        /// it, or level with it (same row or column, any distance) with no actor and no wall between. Actors are units of
        /// either team, bodies, bone piles, eggs and burrowed units (<paramref name="u"/> itself excepted); walls are tiles
        /// that block movement (stage blocks, blocking region tiles). Items, traps and painted floor never block.
        /// <paramref name="positions"/>: where a move preview leaves units (others stand where they are). The first in drop
        /// order; null when none.</summary>
        public static Shard AlignedTo(BattleState s, Unit u, Coord at, Dictionary<int, Coord> positions = null)
        {
            if (s.Shards.Count == 0 || u == null) return null;
            foreach (var sh in s.Shards)
                if (sh.Landed && Linear(s, u, at, sh.At, positions)) return sh;
            return null;
        }

        /// <summary>The ends of a pincer whose ends stand at <paramref name="aAt"/> and <paramref name="bAt"/> a Shard Combo
        /// empowers, each with the shard it is aligned with (<see cref="AlignedTo"/>): both ends aligned are both empowered,
        /// once each, by one shard (spent once) or two (both spent). A Speedster holding both ends is one end.</summary>
        public static List<(Unit End, Shard Shard)> Empowered(BattleState s, Unit a, Coord aAt, Unit b, Coord bAt, Dictionary<int, Coord> positions = null)
        {
            var list = new List<(Unit End, Shard Shard)>();
            if (s.Shards.Count == 0) return list;
            var sa = AlignedTo(s, a, aAt, positions);
            if (sa != null) list.Add((a, sa));
            if (b == a && sa != null) return list;
            var sb = AlignedTo(s, b, bAt, positions);
            if (sb != null) list.Add((b, sb));
            return list;
        }

        /// <summary>The ends the hero pincers of a move preview would empower with a Shard Combo (an afterimage end at its
        /// afterimage, every other end where the walk leaves it), in pincer order; a shard an earlier pincer spends empowers
        /// no later one. What the drag preview names "Shard Combo".</summary>
        public static List<(Unit End, Shard Shard)> PreviewEmpowered(BattleState s, MovePreview pv)
        {
            var list = new List<(Unit End, Shard Shard)>();
            if (s.Shards.Count == 0 || pv == null) return list;
            var spent = new List<Shard>();
            foreach (var p in pv.Pincers)
            {
                if (p.A == null || !p.A.IsHero) continue;
                var aAt = p.AAfterimage ?? (pv.Positions.TryGetValue(p.A.Id, out var a) ? a : p.A.Pos);
                var bAt = p.BAfterimage ?? (pv.Positions.TryGetValue(p.B.Id, out var b) ? b : p.B.Pos);
                var ends = Empowered(s, p.A, aAt, p.B, bAt, pv.Positions);
                foreach (var e in ends) if (!spent.Contains(e.Shard)) list.Add(e);
                foreach (var e in ends) if (!spent.Contains(e.Shard)) spent.Add(e.Shard);
            }
            return list;
        }

        private static bool Linear(BattleState s, Unit u, Coord at, Coord shard, Dictionary<int, Coord> positions)
        {
            if (Covers(u, at, shard)) return true;
            bool row = shard.Y >= at.Y && shard.Y < at.Y + u.H, col = shard.X >= at.X && shard.X < at.X + u.W;
            if (!row && !col) return false;
            Coord step = row ? new Coord(shard.X < at.X ? -1 : 1, 0) : new Coord(0, shard.Y < at.Y ? -1 : 1);
            var c = row ? new Coord(shard.X < at.X ? at.X - 1 : at.X + u.W, shard.Y) : new Coord(shard.X, shard.Y < at.Y ? at.Y - 1 : at.Y + u.H);
            for (; c != shard; c = c + step)
                if (!s.Walkable(c) || ActorOn(s, c, u, positions)) return false;
            return true;
        }

        private static bool ActorOn(BattleState s, Coord c, Unit except, Dictionary<int, Coord> positions)
        {
            foreach (var o in s.Units)
            {
                if (o == except || !(o.Alive || o.IsCorpse || o.IsRemains || o.IsEgg || o.Burrowed)) continue;
                var at = positions != null && positions.TryGetValue(o.Id, out var p) ? p : o.Pos;
                if (Covers(o, at, c)) return true;
            }
            return false;
        }

        /// <summary>The bots' worth of a hero standing at <paramref name="anchor"/>: <see cref="BattleConfig.ShardStandValue"/>
        /// on a landed shard, less <see cref="BattleConfig.ShardCrushAvoidValue"/> under a telegraphed one.</summary>
        public static float StandValue(BattleState s, Unit u, Coord anchor)
        {
            if (u == null || u.Team != Team.Hero) return 0f;
            return (Under(s, u, anchor) != null ? BattleConfig.ShardStandValue : 0f) - (TelegraphedUnder(s, u, anchor) != null ? BattleConfig.ShardCrushAvoidValue : 0f);
        }

        private static bool Covers(Unit u, Coord anchor, Coord c) =>
            c.X >= anchor.X && c.X < anchor.X + u.W && c.Y >= anchor.Y && c.Y < anchor.Y + u.H;
    }
}
