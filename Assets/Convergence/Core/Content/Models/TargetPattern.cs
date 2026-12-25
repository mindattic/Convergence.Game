namespace Convergence.Core.Content
{
    /// <summary>Where a <see cref="TargetPattern"/>'s shape is set down. None: nowhere, the shape is a whole team. Caster: the
    /// caster's own tile, nothing to pick. Tile: any tile in reach. Unit: a unit in reach. Direction: one of the four tiles
    /// beside the caster, as an arrow that says which way the shape runs. AdjacentSide: one of the same four tiles, as the
    /// side the caster turns to (a raised shield).</summary>
    public enum PatternAnchor { None, Caster, Tile, Unit, Direction, AdjacentSide }

    /// <summary>The tiles a <see cref="TargetPattern"/> covers around its anchor tile; Size is <see cref="TargetPattern.Size"/>.
    /// Single: the anchor. Square: Chebyshev distance up to Size. Diamond: Manhattan distance up to Size. Cross: arms of Size
    /// tiles. Plus: the anchor's whole row and column. Row, Column: the anchor's whole one. AdjacentRow: the whole row just
    /// above or below the caster. AdjacentColumn: the whole column just left or right. LineToEdge: from the tile beside the
    /// caster straight on to the board edge, stopping before a wall or other blocking tile (units do not stop it). Ring: Chebyshev distance of exactly Size (a Square's
    /// rim). AllEnemies, AllAllies: every tile that team stands on. Wall: 2 × Size + 1 tiles across the caster's line to the
    /// anchor.</summary>
    public enum PatternShape { Single, Square, Diamond, Cross, Plus, Row, Column, AdjacentRow, AdjacentColumn, LineToEdge, Ring, AllEnemies, AllAllies, Wall }

    /// <summary>One way to aim (GG-T3382, patterns.json, BIBLE §5.5): what the player picks and which tiles that pick covers.
    /// An ability names one by id (<see cref="AbilityDef.Pattern"/>); <see cref="Rules.TargetPatterns"/> resolves it.</summary>
    public sealed class TargetPattern
    {
        /// <summary>The most units one pattern may pick (<see cref="Picks"/>).</summary>
        public const int MaxPicks = 6;

        public string Id;
        public PatternAnchor Anchor;
        public PatternShape Shape;
        /// <summary>The reach of a sized shape (Square, Diamond, Cross, Ring, Wall): 1 or more. 0 on every other shape.</summary>
        public int Size;
        /// <summary>How far from the caster a Tile or Unit anchor may be (Manhattan, nearest footprint tiles); 0 = anywhere.</summary>
        public int Range;
        /// <summary>Whom the shape is for. EnemyOnly, AllyOnly: a picked unit must be one, and a picked tile must catch one.
        /// EmptyOnly: the picked tile must be free. Any: any unit, or any tile, caught or not.</summary>
        public TargetFilter Filter;
        /// <summary>How many different units are picked, each covering its own tiles; above 1 only for a Unit anchor.</summary>
        public int Picks = 1;
    }
}
