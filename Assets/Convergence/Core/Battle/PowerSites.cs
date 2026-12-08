using System;
using System.Collections.Generic;
using Convergence.Core.Content;

namespace Convergence.Core.Battle
{
    /// <summary>
    /// Places of power and leylines (BIBLE §14.26, GG-T2441): fixed board tiles that boost the abilities of whoever stands
    /// on them, heroes and foes alike. A place of power outranks a leyline on a shared tile. Pure reads; the runner applies
    /// the boost (<c>BattleRunner.PowerBoost</c>) and the bots price it.
    /// </summary>
    public static class PowerSites
    {
        /// <summary>The bots' worth of ending a move on a place of power (about a third of a pincer), and on a leyline.</summary>
        public const float PlaceStandValue = 3f;
        public const float LeylineStandValue = 1.5f;

        public static bool Covers(PowerSiteDef site, Coord c) => site != null && site.Tiles.Contains(c);

        /// <summary>The strongest site on <paramref name="c"/>: a place of power before a leyline, then authored order.</summary>
        public static PowerSiteDef At(BattleState s, Coord c)
        {
            PowerSiteDef best = null;
            foreach (var site in s.PowerSites)
                if (site.Tiles.Contains(c) && (best == null || (best.Kind == PowerSiteKind.Leyline && site.Kind == PowerSiteKind.Place)))
                    best = site;
            return best;
        }

        /// <summary>The strongest site under <paramref name="u"/>'s footprint were it anchored at <paramref name="anchor"/>.
        /// A body, egg or bone pile draws nothing, nor does a unit under the board.</summary>
        public static PowerSiteDef Under(BattleState s, Unit u, Coord anchor)
        {
            if (s.PowerSites.Count == 0 || u == null || u.IsCorpse || u.IsRemains || u.IsEgg || u.Burrowed) return null;
            PowerSiteDef best = null;
            for (int dx = 0; dx < u.W; dx++)
                for (int dy = 0; dy < u.H; dy++)
                {
                    var site = At(s, new Coord(anchor.X + dx, anchor.Y + dy));
                    if (site != null && (best == null || (best.Kind == PowerSiteKind.Leyline && site.Kind == PowerSiteKind.Place))) best = site;
                }
            return best;
        }

        public static PowerSiteDef Under(BattleState s, Unit u) => u == null || !u.OnBoard ? null : Under(s, u, u.Pos);

        /// <summary>The fraction an ability cast from <paramref name="site"/> gains on its damage and healing: the site's
        /// bonus, plus <see cref="BattleConfig.PowerSchoolBonus"/> when the ability is of the site's school. Items gain nothing.</summary>
        public static float AbilityBonus(PowerSiteDef site, AbilityDef a)
        {
            if (site == null || a == null || a.Kind == AbilityKind.Item) return 0f;
            float bonus = site.Kind == PowerSiteKind.Place ? BattleConfig.PowerPlaceBonus : BattleConfig.PowerLeylineBonus;
            if (site.School is DamageType school && school == a.DamageType) bonus += BattleConfig.PowerSchoolBonus;
            return bonus;
        }

        /// <summary>The leyline both pincer ends stand on (each end's footprint at its tile), or null.</summary>
        public static PowerSiteDef SharedLeyline(BattleState s, Unit a, Coord aAt, Unit b, Coord bAt)
        {
            if (s.PowerSites.Count == 0 || a == null || b == null || a == b) return null;
            foreach (var site in s.PowerSites)
                if (site.Kind == PowerSiteKind.Leyline && Touches(site, a, aAt) && Touches(site, b, bAt)) return site;
            return null;
        }

        private static bool Touches(PowerSiteDef site, Unit u, Coord anchor)
        {
            for (int dx = 0; dx < u.W; dx++)
                for (int dy = 0; dy < u.H; dy++)
                    if (site.Tiles.Contains(new Coord(anchor.X + dx, anchor.Y + dy))) return true;
            return false;
        }

        /// <summary>The bots' worth of <paramref name="u"/> standing at <paramref name="anchor"/> (0 off every site).</summary>
        public static float StandValue(BattleState s, Unit u, Coord anchor)
        {
            var site = Under(s, u, anchor);
            if (site == null) return 0f;
            return site.Kind == PowerSiteKind.Place ? PlaceStandValue : LeylineStandValue;
        }

        /// <summary>The worth of a foe's shove of <paramref name="tiles"/> along <paramref name="dir"/> to the side shoving:
        /// what the foe loses by leaving its site (less what it lands on), walked like <see cref="RegionBoard.ShoveFloorValue"/>.</summary>
        public static float ShoveOffValue(BattleState s, Unit u, Coord dir, int tiles, Unit stopBeside = null)
        {
            if (s.PowerSites.Count == 0 || u == null || u.WontBudge || u.IsMultiTile || (dir.X == 0 && dir.Y == 0)) return 0f;
            float before = StandValue(s, u, u.Pos);
            if (before <= 0f) return 0f;
            var c = u.Pos;
            for (int i = 0; i < tiles; i++)
            {
                if (stopBeside != null && c.Manhattan(stopBeside.Pos) <= 1) break;
                var next = c + dir;
                if (!s.FreeToEnter(next)) break;
                c = next;
            }
            return c == u.Pos ? 0f : Math.Max(0f, before - StandValue(s, u, c));
        }

        /// <summary>The stage's sites, or, a campaign battle with none authored, maybe one rolled place of power
        /// (<see cref="BattleConfig.PowerSiteChance"/>) on a free tile of the middle rows: never on a block, a painted
        /// tile, a trap or a board item. The roll draws from its own stream of the battle's seed, so it is the same on
        /// every replay and moves no other roll.</summary>
        public static List<PowerSiteDef> Spawn(BattleState s, bool roll)
        {
            var sites = new List<PowerSiteDef>();
            foreach (var d in s.Stage?.PowerSites ?? new List<PowerSiteDef>())
            {
                var site = new PowerSiteDef { Kind = d.Kind, School = d.School };
                foreach (var c in d.Tiles) if (BattleState.InBounds(c) && !s.IsBlock(c) && !site.Tiles.Contains(c)) site.Tiles.Add(c);
                if (site.Tiles.Count > 0) sites.Add(site);
            }
            if (sites.Count > 0 || !roll) return sites;
            var rng = new Rng(unchecked(s.Seed ^ 0x50D51735));
            if (!rng.Chance(BattleConfig.PowerSiteChance)) return sites;
            var free = new List<Coord>();
            for (int y = BattleConfig.PowerSiteRollMinRow; y <= BattleConfig.PowerSiteRollMaxRow; y++)
                for (int x = 0; x < BattleConfig.Cols; x++)
                {
                    var c = new Coord(x, y);
                    if (s.Walkable(c) && s.Region.At(c) == null && s.ItemFree(c) && !s.Traps.Exists(t => t.At == c)) free.Add(c);
                }
            if (free.Count == 0) return sites;
            var at = free[rng.Range(0, free.Count)];
            var schools = (DamageType[])Enum.GetValues(typeof(DamageType));
            int pick = rng.Range(0, schools.Length + 1); // one chance in nine of no school
            sites.Add(new PowerSiteDef { Kind = PowerSiteKind.Place, School = pick < schools.Length ? schools[pick] : (DamageType?)null, Tiles = { at } });
            return sites;
        }
    }
}
