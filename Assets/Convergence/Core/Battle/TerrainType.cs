using System.Collections.Generic;
using Convergence.Core.Content;

namespace Convergence.Core.Battle
{
    /// <summary>GG-T3498 (epic GG-T3499): the ground a board tile is made of, so Info mode can name a tile's terrain (actor,
    /// then ground things, then terrain). Every tile is <see cref="Normal"/> today. The other members are RESERVED names for
    /// later terrain and are not used yet: no stage sets them and no rule reads them, so terrain has no gameplay effect.
    /// Values are stable (stages may name them in JSON); add new members at the end.</summary>
    public enum TerrainType
    {
        /// <summary>Plain ground: the default for every tile.</summary>
        Normal = 0,
        /// <summary>RESERVED, not yet used: ground that slows a unit crossing it (mud, snow, shallows).</summary>
        Slow = 1,
        /// <summary>RESERVED, not yet used: ground that burns a unit standing on it.</summary>
        Lava = 2,
    }

    /// <summary>GG-T3498: one tile's terrain in a stage (<see cref="StageDef.Terrain"/>); a tile not listed is Normal.</summary>
    public sealed class TerrainTileDef
    {
        public int X;
        public int Y;
        public TerrainType Type;
    }

    /// <summary>GG-T3498: a terrain's id and its player-facing name, worded in Prose as ui:terrain/&lt;id&gt; (never hard-coded).</summary>
    public static class Terrain
    {
        /// <summary>Every terrain in enum order (the reserved ones too: each has its Prose name ready).</summary>
        public static readonly IReadOnlyList<TerrainType> All = new[] { TerrainType.Normal, TerrainType.Slow, TerrainType.Lava };

        /// <summary>The terrain's key segment: its enum name in lower case ("normal", "slow", "lava").</summary>
        public static string Id(TerrainType t) => t.ToString().ToLowerInvariant();

        /// <summary>The ui id of the terrain's name, "terrain/&lt;id&gt;" (<see cref="ProseText.UiIds"/>).</summary>
        public static string NameId(TerrainType t) => "terrain/" + Id(t);

        /// <summary>The terrain's name from Prose (ui:terrain/&lt;id&gt;); the placeholder when the text is missing.</summary>
        public static string Name(ContentDb c, TerrainType t) => c.Ui(NameId(t));

        /// <summary>GG-T3538: the ui id of the terrain's one-line rule, "terrain/&lt;id&gt;-about" (<see cref="ProseText.UiIds"/>).</summary>
        public static string AboutId(TerrainType t) => NameId(t) + "-about";

        /// <summary>GG-T3538: the terrain's one-line rule from Prose (ui:terrain/&lt;id&gt;-about), shown on Info mode's terrain
        /// card; the placeholder when the text is missing.</summary>
        public static string About(ContentDb c, TerrainType t) => c.Ui(AboutId(t));

        /// <summary>The terrain of <paramref name="at"/> on <paramref name="stage"/>: its <see cref="StageDef.Terrain"/> entry,
        /// else Normal (also off the board or with no stage).</summary>
        public static TerrainType At(StageDef stage, Coord at)
        {
            if (stage?.Terrain == null || !BattleState.InBounds(at)) return TerrainType.Normal;
            foreach (var t in stage.Terrain)
                if (t != null && t.X == at.X && t.Y == at.Y) return t.Type;
            return TerrainType.Normal;
        }
    }
}
