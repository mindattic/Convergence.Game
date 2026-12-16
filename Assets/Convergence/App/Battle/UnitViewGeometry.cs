using UnityEngine;

namespace Convergence.App
{
    /// <summary>GG-T3418: where a unit's view sits on the board, written once. (An extension until BoardView.cs, which
    /// holds <see cref="UnitView"/>, is free to take it as a member.)</summary>
    public static class UnitViewGeometry
    {
        /// <summary>The board-space centre of <paramref name="v"/>'s whole footprint.</summary>
        public static Vector2 Center(this UnitView v) => BoardView.CenterOf(v.Tile, v.W, v.H);
    }
}
