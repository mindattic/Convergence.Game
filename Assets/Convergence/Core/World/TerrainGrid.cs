using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Convergence.Core.Content;

namespace Convergence.Core.World
{
    /// <summary>One crossing over water (a bridge, a ford or a ferry) between two land cells of a <see cref="TerrainGrid"/>:
    /// the only way a path may cross water (GG-T2512, BIBLE 28.2).</summary>
    public readonly struct TerrainCrossing
    {
        public readonly int AX, AY, BX, BY;
        /// <summary>Extra cost to take the crossing, on top of its length in cells.</summary>
        public readonly float Cost;
        public TerrainCrossing(int ax, int ay, int bx, int by, float cost) { AX = ax; AY = ay; BX = bx; BY = by; Cost = cost; }
    }

    /// <summary>
    /// A region's travel cost grid (GG-T2512): the map art cut into square cells of <see cref="Cell"/> art pixels, each with
    /// what it costs to walk across it. Steep ground, forest and marsh cost more; a canyon floor or a river bank is cheap;
    /// water is <see cref="float.PositiveInfinity"/> and is never entered except by a <see cref="TerrainCrossing"/>.
    /// Written by <c>tools/world_map.py cost</c> (GG-T2511) as <see cref="ToBytes"/> lays it out. No UnityEngine.
    /// </summary>
    public sealed class TerrainGrid
    {
        /// <summary>The file's first four bytes.</summary>
        public const string Magic = "TGRD";
        public const int Version = 1;

        public readonly int Width, Height;
        /// <summary>Art pixels per cell side.</summary>
        public readonly int Cell;
        readonly float[] cost;
        public readonly List<TerrainCrossing> Crossings = new List<TerrainCrossing>();

        public TerrainGrid(int width, int height, int cell, float[] costs = null)
        {
            if (width <= 0 || height <= 0) throw new ArgumentException("A terrain grid needs at least one cell.");
            if (cell <= 0) throw new ArgumentException("A terrain grid's cell must be at least one pixel.");
            if (costs != null && costs.Length != width * height)
                throw new ArgumentException($"A {width}x{height} terrain grid needs {width * height} costs, not {costs.Length}.");
            Width = width;
            Height = height;
            Cell = cell;
            cost = costs ?? Filled(width * height, 1f);
        }

        static float[] Filled(int n, float v)
        {
            var a = new float[n];
            for (int i = 0; i < n; i++) a[i] = v;
            return a;
        }

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

        /// <summary>The cost of a cell; outside the grid is water.</summary>
        public float Cost(int x, int y) => InBounds(x, y) ? cost[y * Width + x] : float.PositiveInfinity;

        public void SetCost(int x, int y, float value)
        {
            if (!InBounds(x, y)) throw new ArgumentOutOfRangeException(nameof(x));
            cost[y * Width + x] = value;
        }

        /// <summary>Land: any cell with a finite, non-negative cost.</summary>
        public bool IsLand(int x, int y)
        {
            float c = Cost(x, y);
            return !float.IsInfinity(c) && !float.IsNaN(c) && c >= 0;
        }

        /// <summary>The cell an art-pixel point falls in, clamped to the grid.</summary>
        public (int X, int Y) CellAt(float px, float py) =>
            (Math.Min(Width - 1, Math.Max(0, (int)Math.Floor(px / Cell))), Math.Min(Height - 1, Math.Max(0, (int)Math.Floor(py / Cell))));

        /// <summary>The art-pixel centre of a cell.</summary>
        public WorldPoint Centre(int x, int y) => new WorldPoint { X = (x + 0.5f) * Cell, Y = (y + 0.5f) * Cell };

        /// <summary>GG-T2511: null when this grid covers <paramref name="region"/>'s art exactly (its cells reach the art's
        /// right and bottom edges, the last one partly past them), else what is wrong, for the content check.</summary>
        public string CoverageProblem(RegionDef region)
        {
            if (region == null) return "no region";
            if (region.CostCell > 0 && region.CostCell != Cell) return $"region {region.Id} says cell {region.CostCell} but its grid has {Cell}";
            int wantW = (region.Width + Cell - 1) / Cell, wantH = (region.Height + Cell - 1) / Cell;
            if (Width != wantW || Height != wantH)
                return $"region {region.Id}'s art is {region.Width}x{region.Height} px, which needs {wantW}x{wantH} cells of {Cell} px; its grid has {Width}x{Height}";
            return null;
        }

        /// <summary>
        /// The bytes layout, little-endian: "TGRD", int32 version (1), int32 width, int32 height, int32 cell, then
        /// width x height float32 costs row by row from the top (infinity for water), then int32 crossing count and per
        /// crossing int32 ax, ay, bx, by and float32 cost.
        /// </summary>
        public byte[] ToBytes()
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, Encoding.ASCII, true))
            {
                w.Write(Encoding.ASCII.GetBytes(Magic));
                w.Write(Version);
                w.Write(Width);
                w.Write(Height);
                w.Write(Cell);
                foreach (var c in cost) w.Write(c);
                w.Write(Crossings.Count);
                foreach (var k in Crossings) { w.Write(k.AX); w.Write(k.AY); w.Write(k.BX); w.Write(k.BY); w.Write(k.Cost); }
            }
            return ms.ToArray();
        }

        /// <summary>Reads <see cref="ToBytes"/>'s layout. <paramref name="expectedCell"/>, when above 0, must match the file's
        /// cell size (world.json names it, so a stale grid is caught at load).</summary>
        public static TerrainGrid FromBytes(byte[] bytes, int expectedCell = 0)
        {
            if (bytes == null || bytes.Length < 20) throw new InvalidDataException("A terrain grid file is too short.");
            using var r = new BinaryReader(new MemoryStream(bytes), Encoding.ASCII);
            string magic = Encoding.ASCII.GetString(r.ReadBytes(4));
            if (magic != Magic) throw new InvalidDataException($"Not a terrain grid file (starts '{magic}', not '{Magic}').");
            int version = r.ReadInt32();
            if (version != Version) throw new InvalidDataException($"Terrain grid version {version} is not {Version}.");
            int w = r.ReadInt32(), h = r.ReadInt32(), cell = r.ReadInt32();
            if (w <= 0 || h <= 0 || cell <= 0) throw new InvalidDataException($"A terrain grid of {w}x{h} cells of {cell} px is not valid.");
            if (expectedCell > 0 && cell != expectedCell)
                throw new InvalidDataException($"The terrain grid's cell is {cell} px but the region says {expectedCell}; rebuild it with tools/world_map.py cost.");
            if (bytes.Length < 20 + 4L * w * h) throw new InvalidDataException($"A {w}x{h} terrain grid file is cut short.");
            var costs = new float[w * h];
            for (int i = 0; i < costs.Length; i++) costs[i] = r.ReadSingle();
            var grid = new TerrainGrid(w, h, cell, costs);
            if (r.BaseStream.Position + 4 <= r.BaseStream.Length)
            {
                int n = r.ReadInt32();
                for (int i = 0; i < n; i++)
                    grid.Crossings.Add(new TerrainCrossing(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadSingle()));
            }
            return grid;
        }
    }
}
