using System;
using System.Collections.Generic;
using Convergence.Core.Content;

namespace Convergence.Core.World
{
    /// <summary>A path <see cref="TravelLine.Find"/> found: the drawn line in art pixels and how much of it is road.</summary>
    public sealed class TravelLineResult
    {
        /// <summary>The line from the start to the end, simplified and smoothed, first point at the start, last at the end.</summary>
        public WorldPoint[] Points;
        /// <summary>The drawn line's length in art pixels.</summary>
        public float Length;
        /// <summary>Of the walked cells, the art pixels on an established road, and those across open country or over a
        /// crossing. RoadLength + CrossLength is the walk on the grid, a little longer than <see cref="Length"/>.</summary>
        public float RoadLength, CrossLength;
        /// <summary>The grid cells walked, in order (y * width + x); a jump between two that don't touch is a crossing.</summary>
        public int[] Cells;
        /// <summary>How many water crossings (bridges, fords, ferries) the line takes.</summary>
        public int Crossings;
    }

    /// <summary>
    /// The believable path between two points on a region's <see cref="TerrainGrid"/> (GG-T2512, owner 2026-12-09: the
    /// caravan and the heroes "slip through canyons and fjord rivers ... a circuitous route"). An eight-way least-cost
    /// search over the grid: a step costs the mean of the two cells times its length, so the line bends round steep
    /// ground and threads canyons and valley floors; cells an established road runs through cost <see cref="RoadDiscount"/>
    /// of their own, so the line keeps to a road where one goes its way; water is never entered and a diagonal may not
    /// cut a water corner, so rivers and fjords are followed until a <see cref="TerrainCrossing"/> takes the line over.
    /// The cell path is then simplified (Douglas-Peucker) and smoothed (centripetal Catmull-Rom), and if the smoothing
    /// would cut over water it is retried tighter, down to the raw cells. A port of tools/world_map.py route_graph,
    /// trace, douglas_peucker, catmull_rom and smooth_stretch. Deterministic: ties break by cell index. No UnityEngine.
    /// </summary>
    public static class TravelLine
    {
        /// <summary>A road cell costs this share of its terrain (GG-T2512 default; the owner may retune it).</summary>
        public const float RoadDiscount = 0.35f;
        /// <summary>Douglas-Peucker tolerance, in cells.</summary>
        public const float SimplifyCells = 1.0f;
        /// <summary>About one spline sample per this many cells.</summary>
        public const float SplineStepCells = 1.0f;

        static readonly (int Dx, int Dy, float Len)[] Moves =
        {
            (-1, -1, 1.41421356f), (0, -1, 1f), (1, -1, 1.41421356f),
            (-1, 0, 1f), (1, 0, 1f),
            (-1, 1, 1.41421356f), (0, 1, 1f), (1, 1, 1.41421356f),
        };

        /// <summary>
        /// The least-cost line from <paramref name="from"/> to <paramref name="to"/> (art pixels), or null when water cuts
        /// them apart with no crossing. A point on water starts or ends at the nearest land cell.
        /// <paramref name="roads"/> are established roads' polylines (authored <c>EdgeDef.Points</c>), or null.
        /// </summary>
        public static TravelLineResult Find(TerrainGrid grid, WorldPoint from, WorldPoint to, IEnumerable<IList<WorldPoint>> roads = null)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (from == null) throw new ArgumentNullException(nameof(from));
            if (to == null) throw new ArgumentNullException(nameof(to));
            int w = grid.Width, h = grid.Height, n = w * h;
            var road = RoadCells(grid, roads);

            var startCell = grid.CellAt(from.X, from.Y);
            var endCell = grid.CellAt(to.X, to.Y);
            int src = NearestLand(grid, startCell.X, startCell.Y), dst = NearestLand(grid, endCell.X, endCell.Y);
            if (src < 0 || dst < 0) return null;

            // Per-cell step cost, road discounted.
            var c = new float[n];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    c[i] = grid.IsLand(x, y) ? grid.Cost(x, y) * (road[i] ? RoadDiscount : 1f) : float.PositiveInfinity;
                }

            // Crossing jumps, both ways, the cheapest per pair.
            var jumps = new Dictionary<int, List<(int To, double W)>>();
            foreach (var k in grid.Crossings)
            {
                if (Math.Max(Math.Abs(k.AX - k.BX), Math.Abs(k.AY - k.BY)) <= 1) continue;
                if (!grid.IsLand(k.AX, k.AY) || !grid.IsLand(k.BX, k.BY)) continue;
                int u = k.AY * w + k.AX, v = k.BY * w + k.BX;
                double len = Math.Sqrt((k.AX - k.BX) * (double)(k.AX - k.BX) + (k.AY - k.BY) * (double)(k.AY - k.BY));
                double wgt = len + Math.Max(0, k.Cost);
                AddJump(jumps, u, v, wgt);
                AddJump(jumps, v, u, wgt);
            }

            var dist = new double[n];
            var prev = new int[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++) { dist[i] = double.PositiveInfinity; prev[i] = -1; }
            dist[src] = 0;
            var heap = new MinHeap();
            heap.Push(0, src);
            while (heap.Count > 0)
            {
                var (d, u) = heap.Pop();
                if (done[u] || d > dist[u]) continue;
                done[u] = true;
                if (u == dst) break;
                int ux = u % w, uy = u / w;
                foreach (var (dx, dy, len) in Moves)
                {
                    int vx = ux + dx, vy = uy + dy;
                    if (!grid.InBounds(vx, vy)) continue;
                    int v = vy * w + vx;
                    if (done[v] || float.IsInfinity(c[v])) continue;
                    if (dx != 0 && dy != 0 && (float.IsInfinity(c[uy * w + vx]) || float.IsInfinity(c[vy * w + ux]))) continue; // no cutting a water corner
                    double nd = d + 0.5 * (c[u] + c[v]) * len;
                    if (nd < dist[v]) { dist[v] = nd; prev[v] = u; heap.Push(nd, v); }
                }
                if (jumps.TryGetValue(u, out var js))
                    foreach (var (v, wgt) in js)
                    {
                        if (done[v]) continue;
                        double nd = d + wgt;
                        if (nd < dist[v]) { dist[v] = nd; prev[v] = u; heap.Push(nd, v); }
                    }
            }
            if (double.IsPositiveInfinity(dist[dst])) return null;

            var cells = new List<int>();
            for (int at = dst; ; at = prev[at])
            {
                cells.Add(at);
                if (at == src) break;
                if (prev[at] < 0) return null;
            }
            cells.Reverse();

            var result = new TravelLineResult { Cells = cells.ToArray() };
            // Road and open-country walk on the grid.
            for (int i = 1; i < cells.Count; i++)
            {
                int a = cells[i - 1], b = cells[i];
                double step = Math.Sqrt(Sq(a % w - b % w) + Sq(a / w - b / w)) * grid.Cell;
                bool jump = IsJump(a, b, w);
                if (jump) result.Crossings++;
                if (!jump && road[a] && road[b]) result.RoadLength += (float)step;
                else result.CrossLength += (float)step;
            }

            // Smooth each land stretch between crossings; a crossing is drawn straight across.
            var points = new List<WorldPoint>();
            int stretchStart = 0;
            for (int i = 1; i <= cells.Count; i++)
            {
                if (i < cells.Count && !IsJump(cells[i - 1], cells[i], w)) continue;
                var raw = new List<WorldPoint>();
                for (int k = stretchStart; k < i; k++) raw.Add(grid.Centre(cells[k] % w, cells[k] / w));
                if (stretchStart == 0 && cells[0] == startCell.Y * w + startCell.X) raw[0] = Copy(from);
                if (i == cells.Count && cells[cells.Count - 1] == endCell.Y * w + endCell.X) raw[raw.Count - 1] = Copy(to);
                var smooth = SmoothStretch(raw, grid);
                foreach (var p in smooth)
                    if (points.Count == 0 || !Same(points[points.Count - 1], p)) points.Add(p);
                stretchStart = i;
            }
            if (points.Count == 1) points.Add(Copy(points[0]));
            result.Points = points.ToArray();
            for (int i = 1; i < points.Count; i++) result.Length += (float)Math.Sqrt(Sq(points[i].X - points[i - 1].X) + Sq(points[i].Y - points[i - 1].Y));
            return result;
        }

        static void AddJump(Dictionary<int, List<(int, double)>> jumps, int u, int v, double wgt)
        {
            if (!jumps.TryGetValue(u, out var list)) jumps[u] = list = new List<(int, double)>();
            for (int i = 0; i < list.Count; i++)
                if (list[i].Item1 == v) { if (wgt < list[i].Item2) list[i] = (v, wgt); return; }
            list.Add((v, wgt));
        }

        static bool IsJump(int a, int b, int w) => Math.Max(Math.Abs(a % w - b % w), Math.Abs(a / w - b / w)) > 1;

        static double Sq(double v) => v * v;

        static WorldPoint Copy(WorldPoint p) => new WorldPoint { X = p.X, Y = p.Y };

        static bool Same(WorldPoint a, WorldPoint b) => Math.Abs(a.X - b.X) < 1e-4f && Math.Abs(a.Y - b.Y) < 1e-4f;

        /// <summary>The cells an established road runs through: each polyline sampled every half cell.</summary>
        static bool[] RoadCells(TerrainGrid grid, IEnumerable<IList<WorldPoint>> roads)
        {
            var road = new bool[grid.Width * grid.Height];
            if (roads == null) return road;
            float step = Math.Max(1f, grid.Cell * 0.5f);
            foreach (var line in roads)
            {
                if (line == null || line.Count == 0) continue;
                for (int s = 0; s < line.Count; s++)
                {
                    var a = line[s];
                    if (a == null) continue;
                    var b = s + 1 < line.Count && line[s + 1] != null ? line[s + 1] : a;
                    double len = Math.Sqrt(Sq(b.X - a.X) + Sq(b.Y - a.Y));
                    int k = Math.Max(1, (int)Math.Ceiling(len / step));
                    for (int t = 0; t <= k; t++)
                    {
                        float x = a.X + (b.X - a.X) * t / k, y = a.Y + (b.Y - a.Y) * t / k;
                        if (x < 0 || y < 0 || x >= grid.Width * grid.Cell || y >= grid.Height * grid.Cell) continue;
                        var cell = grid.CellAt(x, y);
                        road[cell.Y * grid.Width + cell.X] = true;
                    }
                }
            }
            return road;
        }

        /// <summary>The nearest land cell to (x, y) by rings outward, scanned in a fixed order; -1 when the grid has none.</summary>
        static int NearestLand(TerrainGrid grid, int x, int y)
        {
            if (grid.IsLand(x, y)) return y * grid.Width + x;
            int maxR = Math.Max(grid.Width, grid.Height);
            for (int r = 1; r <= maxR; r++)
            {
                int best = -1;
                double bestD = double.PositiveInfinity;
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        int cx = x + dx, cy = y + dy;
                        if (!grid.IsLand(cx, cy)) continue;
                        double d = dx * dx + dy * dy;
                        if (d < bestD) { bestD = d; best = cy * grid.Width + cx; }
                    }
                if (best >= 0) return best;
            }
            return -1;
        }

        /// <summary>Simplify then spline one land stretch; if a sample lands on water, retry with half the tolerance, then a
        /// quarter, then none, then keep the raw cells (tools/world_map.py smooth_stretch).</summary>
        static List<WorldPoint> SmoothStretch(List<WorldPoint> raw, TerrainGrid grid)
        {
            float eps = SimplifyCells * grid.Cell, step = Math.Max(1f, SplineStepCells * grid.Cell);
            foreach (float e in new[] { eps, eps / 2, eps / 4, 0f })
            {
                var simple = DouglasPeucker(raw, e);
                var spline = CatmullRom(simple, step);
                bool dry = true;
                foreach (var p in spline)
                {
                    var cell = grid.CellAt(p.X, p.Y);
                    if (!grid.IsLand(cell.X, cell.Y)) { dry = false; break; }
                }
                if (dry) return spline;
            }
            return raw;
        }

        public static List<WorldPoint> DouglasPeucker(IList<WorldPoint> pts, float eps)
        {
            if (eps <= 0 || pts.Count < 3) return new List<WorldPoint>(pts);
            var a = pts[0];
            var b = pts[pts.Count - 1];
            double abx = b.X - a.X, aby = b.Y - a.Y, len = Math.Sqrt(abx * abx + aby * aby);
            int worst = -1;
            double worstD = -1;
            for (int i = 1; i < pts.Count - 1; i++)
            {
                double rx = pts[i].X - a.X, ry = pts[i].Y - a.Y;
                double d = len > 0 ? Math.Abs(abx * ry - aby * rx) / len : Math.Sqrt(rx * rx + ry * ry);
                if (d > worstD) { worstD = d; worst = i; }
            }
            if (worstD <= eps) return new List<WorldPoint> { a, b };
            var left = DouglasPeucker(Slice(pts, 0, worst + 1), eps);
            var right = DouglasPeucker(Slice(pts, worst, pts.Count), eps);
            left.RemoveAt(left.Count - 1);
            left.AddRange(right);
            return left;
        }

        static List<WorldPoint> Slice(IList<WorldPoint> pts, int from, int toExclusive)
        {
            var list = new List<WorldPoint>(toExclusive - from);
            for (int i = from; i < toExclusive; i++) list.Add(pts[i]);
            return list;
        }

        /// <summary>Centripetal Catmull-Rom through <paramref name="pts"/>, about one sample per <paramref name="step"/>
        /// pixels, ends included; centripetal so it makes no overshoot loops.</summary>
        public static List<WorldPoint> CatmullRom(IList<WorldPoint> pts, float step)
        {
            if (pts.Count < 3) return new List<WorldPoint>(pts);
            var p = new List<(double X, double Y)>(pts.Count + 2);
            p.Add((2 * pts[0].X - pts[1].X, 2 * pts[0].Y - pts[1].Y));
            foreach (var q in pts) p.Add((q.X, q.Y));
            int m = pts.Count;
            p.Add((2 * pts[m - 1].X - pts[m - 2].X, 2 * pts[m - 1].Y - pts[m - 2].Y));
            var output = new List<WorldPoint> { Copy(pts[0]) };
            for (int i = 1; i < p.Count - 2; i++)
            {
                var p0 = p[i - 1];
                var p1 = p[i];
                var p2 = p[i + 1];
                var p3 = p[i + 2];
                double t1 = Math.Sqrt(Dist(p0, p1)) + 1e-6;
                double t2 = t1 + Math.Sqrt(Dist(p1, p2)) + 1e-6;
                double t3 = t2 + Math.Sqrt(Dist(p2, p3)) + 1e-6;
                int k = Math.Max(2, (int)Math.Ceiling(Dist(p1, p2) / step));
                for (int s = 1; s <= k; s++)
                {
                    double t = t1 + (t2 - t1) * s / k;
                    var a1 = Lerp(p0, p1, (t1 - t) / t1, t / t1);
                    var a2 = Lerp(p1, p2, (t2 - t) / (t2 - t1), (t - t1) / (t2 - t1));
                    var a3 = Lerp(p2, p3, (t3 - t) / (t3 - t2), (t - t2) / (t3 - t2));
                    var b1 = Lerp(a1, a2, (t2 - t) / t2, t / t2);
                    var b2 = Lerp(a2, a3, (t3 - t) / (t3 - t1), (t - t1) / (t3 - t1));
                    var c = Lerp(b1, b2, (t2 - t) / (t2 - t1), (t - t1) / (t2 - t1));
                    output.Add(new WorldPoint { X = (float)c.X, Y = (float)c.Y });
                }
            }
            output[output.Count - 1] = Copy(pts[m - 1]); // land exactly on the end
            return output;
        }

        static double Dist((double X, double Y) a, (double X, double Y) b) => Math.Sqrt(Sq(a.X - b.X) + Sq(a.Y - b.Y));

        static (double X, double Y) Lerp((double X, double Y) a, (double X, double Y) b, double wa, double wb) =>
            (wa * a.X + wb * b.X, wa * a.Y + wb * b.Y);

        /// <summary>A binary min-heap of (distance, cell) that breaks ties by the lower cell, so the search is deterministic.</summary>
        sealed class MinHeap
        {
            readonly List<(double D, int I)> items = new List<(double, int)>();
            public int Count => items.Count;

            static bool Less((double D, int I) a, (double D, int I) b) => a.D < b.D || (a.D == b.D && a.I < b.I);

            public void Push(double d, int i)
            {
                items.Add((d, i));
                int k = items.Count - 1;
                while (k > 0)
                {
                    int parent = (k - 1) / 2;
                    if (!Less(items[k], items[parent])) break;
                    (items[k], items[parent]) = (items[parent], items[k]);
                    k = parent;
                }
            }

            public (double D, int I) Pop()
            {
                var top = items[0];
                int last = items.Count - 1;
                items[0] = items[last];
                items.RemoveAt(last);
                int k = 0;
                while (true)
                {
                    int l = 2 * k + 1, r = l + 1, s = k;
                    if (l < items.Count && Less(items[l], items[s])) s = l;
                    if (r < items.Count && Less(items[r], items[s])) s = r;
                    if (s == k) break;
                    (items[k], items[s]) = (items[s], items[k]);
                    k = s;
                }
                return top;
            }
        }
    }
}
