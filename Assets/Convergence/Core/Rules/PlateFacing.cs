using System.Collections.Generic;
using Convergence.Core.Battle;
using Convergence.Core.Content;

namespace Convergence.Core.Rules
{
    /// <summary>
    /// GG-T3289 (GG-T3275 decision 7): which way a plated foe turns at its own turn end so its standing walls meet the most
    /// dangerous heroes. Pure and deterministic: no Rng, no state change. Each living, on-board, not-prone hero-team unit
    /// (heroes and tamed allies) threatens <see cref="BattleConfig.WallThreatTouching"/> when it touches the foe's footprint,
    /// else <see cref="BattleConfig.WallThreatNear"/> / (1 + footprint distance); the hero <see cref="EnemyPlanner.PickTarget"/>
    /// picks adds <see cref="BattleConfig.WallThreatTarget"/> (so a taunt swings the shield). A facing scores the threat that
    /// lands on standing walls under it; the best wins, ties keeping the current facing, then the one whose Front points at
    /// the target, then <see cref="Coord.Cardinals"/> order.
    /// </summary>
    public static class PlateFacing
    {
        /// <summary>The facing that puts the most threat on <paramref name="u"/>'s standing walls, or null when it has none.</summary>
        public static Coord? Best(BattleState s, Unit u)
        {
            if (s == null || u == null || !u.HasPlate) return null;
            var target = EnemyPlanner.PickTarget(s, u);
            var threats = new List<(Unit Hero, float Weight)>();
            foreach (var h in s.Units)
            {
                if (!h.Alive || !h.OnBoard || h.Team != Team.Hero || h.IsProne || h.IsRemains || h.IsEgg || h.IsCorpse) continue;
                int d = u.DistanceTo(h);
                float w = d <= 1 ? BattleConfig.WallThreatTouching : BattleConfig.WallThreatNear / (1f + d);
                if (h == target) w += BattleConfig.WallThreatTarget;
                threats.Add((h, w));
            }
            Coord best = u.Facing;
            var bestKey = Key(u, u.Facing, threats, target, -1);
            for (int i = 0; i < Coord.Cardinals.Length; i++)
            {
                var f = Coord.Cardinals[i];
                if (f == u.Facing) continue;
                var key = Key(u, f, threats, target, i);
                if (Better(key, bestKey)) { best = f; bestKey = key; }
            }
            return best;
        }

        /// <summary>The threat on standing walls under <paramref name="facing"/>.</summary>
        public static float Score(Unit u, Coord facing, IEnumerable<(Unit Hero, float Weight)> threats)
        {
            float score = 0f;
            foreach (var (h, w) in threats)
                if (StandingOn(u, facing, BattleRunner.SideOf(u, h, facing))) score += w;
            return score;
        }

        private static bool StandingOn(Unit u, Coord facing, Coord edge)
        {
            foreach (var wall in u.Walls)
                if (wall.Standing && ArmorWalls.Edge(facing, wall.Side) == edge) return true;
            return false;
        }

        private static (float Score, bool Current, bool FrontOnTarget, int Order) Key(Unit u, Coord f, List<(Unit, float)> threats, Unit target, int order) =>
            (Score(u, f, threats), f == u.Facing, target != null && BattleRunner.SideOf(u, target, f) == f, order < 0 ? -1 : order);

        private static bool Better((float Score, bool Current, bool FrontOnTarget, int Order) a, (float Score, bool Current, bool FrontOnTarget, int Order) b)
        {
            const float eps = 1e-4f;
            if (a.Score > b.Score + eps) return true;
            if (a.Score < b.Score - eps) return false;
            if (a.Current != b.Current) return a.Current;
            if (a.FrontOnTarget != b.FrontOnTarget) return a.FrontOnTarget;
            return a.Order < b.Order;
        }
    }
}
