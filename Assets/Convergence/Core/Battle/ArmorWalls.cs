using Convergence.Core.Content;

namespace Convergence.Core.Battle
{
    /// <summary>One armor plate wall on a unit (§13.5, GG-T3286): its side relative to the unit's facing, the pips left and
    /// its full count, and whether it is unyielding. A wall with no pips left is broken and guards nothing.</summary>
    public sealed class ArmorWall
    {
        public PlateSide Side;
        public int Pips, Max;
        public bool Unyielding;
        public bool Standing => Pips > 0;
        public ArmorWall Clone() => (ArmorWall)MemberwiseClone();
    }

    /// <summary>Plate wall rotation (§13.5, GG-T3286): which absolute edge a side relative to the facing lands on.</summary>
    public static class ArmorWalls
    {
        /// <summary>The absolute edge (a cardinal unit vector) of <paramref name="side"/> for a unit facing
        /// <paramref name="facing"/>. Y grows down, so Right is the unit's own right hand.</summary>
        public static Coord Edge(Coord facing, PlateSide side)
        {
            switch (side)
            {
                case PlateSide.Back: return new Coord(-facing.X, -facing.Y);
                case PlateSide.Right: return new Coord(-facing.Y, facing.X);
                case PlateSide.Left: return new Coord(facing.Y, -facing.X);
                default: return facing;
            }
        }

        /// <summary>GG-T3288 (GG-T3275 decision 6): does a standing wall of <paramref name="occupant"/> refuse a slide in from
        /// <paramref name="from"/>? A hero drag step, its preview, a foe's pincer swap and a knockback ask here; entering
        /// through an open side swaps as usual. One tile only (a 2x2 is already immovable). No Rng draw.</summary>
        public static bool Blocks(Unit occupant, Coord from) =>
            occupant != null && !occupant.IsMultiTile && BattleRunner.PlateGuards(occupant, BattleRunner.SideOf(occupant, from));
    }
}
