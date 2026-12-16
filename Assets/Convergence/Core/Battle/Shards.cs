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
        /// <summary>A magic shard (GG-T3124): rolled at the telegraph, it holds <see cref="BattleConfig.ShardMagicCharges"/>
        /// Shard Combos and empowers them harder.</summary>
        public bool Magic;
        /// <summary>Shard Combos left in it; the one that spends the last shatters it.</summary>
        public int Charges;
        public Shard Clone() => (Shard)MemberwiseClone();
    }

    /// <summary>
    /// GG-T3111 (BIBLE §14.26): pure reads of the falling Somnolith shards: where one may fall, whom a landing crushes and
    /// where the survivor goes, whether a pincer is aligned with one, and what the bots make of it. A landed shard is a wall
    /// (<see cref="BattleState.IsBlock"/>, GG-T3123): nobody stands on one. The runner drops, lands, spends and dissolves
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

        /// <summary>The chance a shard telegraphed in region <paramref name="region"/> is magic (GG-T3124):
        /// <see cref="BattleConfig.ShardMagicChanceBase"/> plus <see cref="BattleConfig.ShardMagicChancePerRegion"/> a region
        /// past the first, at most <see cref="BattleConfig.ShardMagicChanceCap"/>. A battle without a region (a dev drop)
        /// rolls region 1's.</summary>
        public static float MagicChance(int region)
        {
            int r = Math.Min(Math.Max(1, region), BattleConfig.ShardRegions);
            return Math.Min(BattleConfig.ShardMagicChanceCap, BattleConfig.ShardMagicChanceBase + BattleConfig.ShardMagicChancePerRegion * (r - 1));
        }

        /// <summary>The Shard Combos a shard holds when it is telegraphed.</summary>
        public static int Charges(bool magic) => magic ? BattleConfig.ShardMagicCharges : BattleConfig.ShardCharges;

        /// <summary>What a Shard Combo from <paramref name="sh"/> adds to an empowered attacker's pincer blows.</summary>
        public static float AttackBonus(Shard sh) => sh.Magic ? BattleConfig.ShardMagicAttackBonus : BattleConfig.ShardAttackBonus;

        /// <summary>What a Shard Combo from <paramref name="sh"/> adds to its supporters' support (x(1 + this)).</summary>
        public static float SupportBonus(Shard sh) => sh.Magic ? BattleConfig.ShardMagicSupportBonus : BattleConfig.ShardSupportBonus;

        /// <summary>The points a Shard Combo from <paramref name="sh"/> charges the party pool for each empowered attacker,
        /// before damping.</summary>
        public static int ComboMana(Shard sh) => BattleConfig.ShardComboMana * (sh.Magic ? BattleConfig.ShardMagicManaFactor : 1);

        /// <summary>The trickle each supporter chained to an empowered attacker adds, before damping.</summary>
        public static int SupporterMana(Shard sh) => BattleConfig.ShardSupporterMana * (sh.Magic ? BattleConfig.ShardMagicManaFactor : 1);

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

        /// <summary>Where a survivor of a crush anchored at <paramref name="from"/> is shoved (GG-T3123): the nearest anchor
        /// (Manhattan) whose whole footprint it may stand on, off every wall (the landed shard included), with no other
        /// unit, movable or shard, telegraphed or landed; ties to the lower row, then the lower column. A 2x2 boss needs a
        /// whole 2x2 footprint. Null: none fits (the shard then shatters).</summary>
        public static Coord? ShoveTile(BattleState s, Unit u, Coord from)
        {
            Coord? best = null; int bestD = int.MaxValue;
            for (int y = 0; y < BattleConfig.Rows; y++)
                for (int x = 0; x < BattleConfig.Cols; x++)
                {
                    var c = new Coord(x, y);
                    int d = c.Manhattan(from);
                    if (d == 0 || d >= bestD || !Fits(s, u, c)) continue;
                    best = c; bestD = d;
                }
            return best;
        }

        private static bool Fits(BattleState s, Unit u, Coord anchor)
        {
            for (int dy = 0; dy < u.H; dy++)
                for (int dx = 0; dx < u.W; dx++)
                {
                    var t = new Coord(anchor.X + dx, anchor.Y + dy);
                    if (!s.WalkableFor(t, u) || s.MovableAt(t) != null) return false;
                    foreach (var sh in s.Shards) if (sh.At == t) return false;
                    foreach (var o in s.Units) if (o != u && o.Alive && o.Occupies(t)) return false;
                }
            return true;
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

        /// <summary>The landed shard a pincer attacker standing at <paramref name="at"/> is aligned with, like a supporter:
        /// level with it (same row or column, any distance) with no actor and no wall between (nobody stands on a shard,
        /// GG-T3123). Actors are units of
        /// either team, bodies, bone piles, eggs and burrowed units (<paramref name="u"/> itself excepted); walls are tiles
        /// that block movement (stage blocks, other landed shards, blocking region tiles). Items, traps and painted floor never block.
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
        /// afterimage, every other end where the walk leaves it), in pincer order; each pincer spends one charge of each shard
        /// it uses (GG-T3124), and a shard an earlier pincer emptied empowers no later one. What the drag preview names
        /// "Shard Combo". <paramref name="chargesLeft"/>: each shard used and the charges it keeps after the move.</summary>
        public static List<(Unit End, Shard Shard)> PreviewEmpowered(BattleState s, MovePreview pv, Dictionary<Shard, int> chargesLeft = null)
        {
            var list = new List<(Unit End, Shard Shard)>();
            if (s.Shards.Count == 0 || pv == null) return list;
            var left = chargesLeft ?? new Dictionary<Shard, int>();
            foreach (var p in pv.Pincers)
            {
                if (p.A == null || !p.A.IsHero) continue;
                var aAt = p.AAfterimage ?? (pv.Positions.TryGetValue(p.A.Id, out var a) ? a : p.A.Pos);
                var bAt = p.BAfterimage ?? (pv.Positions.TryGetValue(p.B.Id, out var b) ? b : p.B.Pos);
                var ends = Empowered(s, p.A, aAt, p.B, bAt, pv.Positions);
                ends.RemoveAll(e => left.TryGetValue(e.Shard, out var k) && k <= 0);
                list.AddRange(ends);
                var used = new HashSet<Shard>();
                foreach (var e in ends)
                    if (used.Add(e.Shard)) left[e.Shard] = (left.TryGetValue(e.Shard, out var n) ? n : e.Shard.Charges) - 1;
            }
            return list;
        }

        private static bool Linear(BattleState s, Unit u, Coord at, Coord shard, Dictionary<int, Coord> positions)
        {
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

        /// <summary>The bots' worth of a hero standing at <paramref name="anchor"/>: less
        /// <see cref="BattleConfig.ShardCrushAvoidValue"/> under a telegraphed shard, else 0.</summary>
        public static float StandValue(BattleState s, Unit u, Coord anchor) =>
            u == null || u.Team != Team.Hero || TelegraphedUnder(s, u, anchor) == null ? 0f : -BattleConfig.ShardCrushAvoidValue;

        private static bool Covers(Unit u, Coord anchor, Coord c) =>
            c.X >= anchor.X && c.X < anchor.X + u.W && c.Y >= anchor.Y && c.Y < anchor.Y + u.H;
    }
}
