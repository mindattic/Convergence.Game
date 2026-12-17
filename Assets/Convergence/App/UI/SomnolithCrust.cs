using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Convergence.App
{
    /// <summary>One seeded spot on the Somnolith's surface where a crystal cluster grows (GG-T3149), in pivot space
    /// (D = 1): <see cref="Point"/> on the surface, unit outward <see cref="Normal"/>, <see cref="Seam"/> 0..1 how
    /// deep in a concave seam it sits, <see cref="Size"/> in D, and its own <see cref="Seed"/> for the cluster.</summary>
    public readonly struct CrustAnchor
    {
        public readonly Vector3 Point, Normal;
        public readonly float Seam, Size;
        public readonly int Seed;

        public CrustAnchor(Vector3 point, Vector3 normal, float seam, float size, int seed)
        {
            Point = point;
            Normal = normal;
            Seam = seam;
            Size = size;
            Seed = seed;
        }
    }

    /// <summary>
    /// GG-T3149 (part of GG-T3114): where the crystal crust grows on the Midnight Geode. Area-weighted points on the
    /// fitted model's surface, kept more often in concave seams, at least <see cref="MinSpacing"/> apart. One pass with
    /// no per-frame cost; the caller computes it once (the rig is a singleton). Deterministic for a seed.
    /// </summary>
    public static class SomnolithCrust
    {
        public const int Count = 30, MaxTries = 4000;
        public const float MinSpacing = 0.13f, SizeMin = 0.16f, SizeMax = 0.3f, BaseKeep = 0.25f;
        /// <summary>GG-T3194: the first <see cref="HeroCount"/> anchors kept grow to <see cref="HeroSize"/>, so a few
        /// crystals read from across the screen at phone size.</summary>
        public const int HeroCount = 3;
        public const float HeroSize = 0.42f;
        /// <summary>Fixed, so the Somnolith is the same in every picture.</summary>
        public const int Seed = SomnolithRig.Seed + 1;
        /// <summary>How far a full seam pushes an anchor's size toward <see cref="SizeMax"/>.</summary>
        private const float SeamGrowth = 0.5f;
        private const float WeldDistance = 1e-4f;
        /// <summary>GG-T3150: the share of a cluster's height (from the sculpture's base) sunk into the rock, the most a
        /// cluster leans off its normal (none deeper in a seam than <see cref="SeamUpright"/>), and the crust's vertex budget
        /// (GG-T3154: within 16-bit indices, which Android GPUs draw fastest).</summary>
        public const float RootSink = 0.18f, MaxLean = 18f, SeamUpright = 0.6f;
        public const int MaxVertices = 65535;
        /// <summary>GG-T3151: lumps in each root's flesh collar, and the sculpture's core radius at its base
        /// (<see cref="ShardSculpture.Cluster"/>'s main spire), which the collar rings.</summary>
        public const int LumpsMin = 5, LumpsMax = 8;
        private const float CoreRadius = 0.2f;
        private const int CollarSalt = 0x5F1E5;

        /// <summary>The anchors on <paramref name="parts"/> (each mesh with its transform into pivot space).</summary>
        public static CrustAnchor[] Anchors(IReadOnlyList<(Mesh mesh, Matrix4x4 toPivot)> parts, int seed)
        {
            var pos = new List<Vector3>();
            var nrm = new List<Vector3>();
            var tris = new List<int>();
            foreach (var (mesh, toPivot) in parts)
            {
                if (mesh == null) continue;
                var nm = toPivot.inverse.transpose;
                var v = mesh.vertices;
                var n = mesh.normals;
                var t = mesh.triangles;
                int b = pos.Count;
                for (int i = 0; i < v.Length; i++)
                {
                    pos.Add(toPivot.MultiplyPoint3x4(v[i]));
                    nrm.Add(n.Length == v.Length ? nm.MultiplyVector(n[i]).normalized : Vector3.zero);
                }
                for (int i = 0; i < t.Length; i++) tris.Add(b + t[i]);
            }
            int triCount = tris.Count / 3;
            if (triCount == 0) return new CrustAnchor[0];

            // Weld split vertices (UV and hard-edge seams) so the concavity sees the real neighbours.
            var weldOf = new int[pos.Count];
            var welded = new List<Vector3>();
            var byKey = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < pos.Count; i++)
            {
                var p = pos[i];
                var key = new Vector3Int(Mathf.RoundToInt(p.x / WeldDistance), Mathf.RoundToInt(p.y / WeldDistance),
                    Mathf.RoundToInt(p.z / WeldDistance));
                if (!byKey.TryGetValue(key, out int w))
                {
                    w = welded.Count;
                    welded.Add(p);
                    byKey.Add(key, w);
                }
                weldOf[i] = w;
            }

            // Face normals follow the winding; an inside-out mesh (negative signed volume) flips them all.
            var faceN = new Vector3[triCount];
            var cumArea = new float[triCount];
            float total = 0f, volume = 0f;
            for (int f = 0; f < triCount; f++)
            {
                Vector3 a = pos[tris[3 * f]], b = pos[tris[3 * f + 1]], c = pos[tris[3 * f + 2]];
                var cross = Vector3.Cross(b - a, c - a);
                faceN[f] = cross;
                total += cross.magnitude * 0.5f;
                cumArea[f] = total;
                volume += Vector3.Dot(a, Vector3.Cross(b, c));
            }
            if (total <= 0f) return new CrustAnchor[0];
            float outward = volume < 0f ? -1f : 1f;

            // Per welded vertex: area-weighted normal, unique-edge neighbour mean, mean edge length.
            var wN = new Vector3[welded.Count];
            var nSum = new Vector3[welded.Count];
            var nCount = new int[welded.Count];
            var edgeSum = new float[welded.Count];
            var edges = new HashSet<long>();
            for (int f = 0; f < triCount; f++)
            {
                var fn = faceN[f] * outward;
                for (int k = 0; k < 3; k++)
                {
                    int i = weldOf[tris[3 * f + k]], j = weldOf[tris[3 * f + (k + 1) % 3]];
                    wN[i] += fn;
                    if (i == j) continue;
                    long key = i < j ? ((long)i << 32) | (uint)j : ((long)j << 32) | (uint)i;
                    if (!edges.Add(key)) continue;
                    float len = Vector3.Distance(welded[i], welded[j]);
                    nSum[i] += welded[j]; nCount[i]++; edgeSum[i] += len;
                    nSum[j] += welded[i]; nCount[j]++; edgeSum[j] += len;
                }
            }
            var seamAt = new float[welded.Count];
            for (int i = 0; i < welded.Count; i++)
            {
                if (nCount[i] == 0) continue;
                float meanEdge = edgeSum[i] / nCount[i];
                if (meanEdge <= 0f) continue;
                var d = nSum[i] / nCount[i] - welded[i];
                seamAt[i] = Mathf.Clamp01(Vector3.Dot(wN[i].normalized, d) / meanEdge);
            }

            var rnd = new System.Random(seed);
            var anchors = new List<CrustAnchor>(Count);
            var grid = new Dictionary<Vector3Int, List<Vector3>>();
            float minSq = MinSpacing * MinSpacing;
            for (int tryNo = 0; tryNo < MaxTries && anchors.Count < Count; tryNo++)
            {
                int f = Triangle(cumArea, (float)rnd.NextDouble() * total);
                float r1 = Mathf.Sqrt((float)rnd.NextDouble()), r2 = (float)rnd.NextDouble();
                float u = 1f - r1, v = r1 * (1f - r2), w = r1 * r2;
                int ia = tris[3 * f], ib = tris[3 * f + 1], ic = tris[3 * f + 2];
                var p = pos[ia] * u + pos[ib] * v + pos[ic] * w;
                float seam = seamAt[weldOf[ia]] * u + seamAt[weldOf[ib]] * v + seamAt[weldOf[ic]] * w;
                float keepRoll = (float)rnd.NextDouble(), sizeRoll = (float)rnd.NextDouble();
                int anchorSeed = rnd.Next();
                if (keepRoll >= Mathf.Lerp(BaseKeep, 1f, seam)) continue;

                var cell = Cell(p);
                if (Crowded(grid, cell, p, minSq)) continue;

                var fn = (faceN[f] * outward).normalized;
                var n = nrm[ia] * u + nrm[ib] * v + nrm[ic] * w;
                n = n.sqrMagnitude > 1e-12f ? n.normalized : fn;
                if (Vector3.Dot(n, fn) < 0f) n = -n;

                float size = anchors.Count < HeroCount ? HeroSize
                    : Mathf.Lerp(SizeMin, SizeMax, sizeRoll + (1f - sizeRoll) * seam * SeamGrowth);
                anchors.Add(new CrustAnchor(p, n, seam, size, anchorSeed));
                if (!grid.TryGetValue(cell, out var list)) grid.Add(cell, list = new List<Vector3>());
                list.Add(p);
            }
            return anchors.ToArray();
        }

        /// <summary>GG-T3150: the crystal crust as one mesh in pivot space: a <see cref="ShardSculpture.Cluster"/> on each
        /// anchor, scaled to its Size, upright along its Normal with a seeded twist and lean, its root and the lowest
        /// <see cref="RootSink"/> of it sunk into the rock, ringed by its flesh <see cref="Collar"/> (GG-T3151). Past
        /// <see cref="MaxVertices"/> (collars included) the smallest clusters are left out.</summary>
        public static Mesh BuildMesh(CrustAnchor[] anchors, out int clusters)
        {
            var order = new int[anchors.Length];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            System.Array.Sort(order, (a, b) =>
            {
                int c = anchors[b].Size.CompareTo(anchors[a].Size);
                return c != 0 ? c : a.CompareTo(b);
            });
            float sinkY = ShardSculpture.Base + RootSink * (ShardSculpture.Top - ShardSculpture.Base);
            var parts = new List<CombineInstance>(anchors.Length);
            int verts = 0;
            foreach (int i in order)
            {
                var a = anchors[i];
                var m = ShardSculpture.Cluster(a.Seed);
                float scale = a.Size / Mathf.Max(1e-5f, m.bounds.size.y);
                var collar = Collar(a.Seed, CoreRadius * scale);
                if (verts + m.vertexCount + collar.vertexCount > MaxVertices)
                {
                    Discard(m);
                    Discard(collar);
                    break;
                }
                verts += m.vertexCount + collar.vertexCount;
                var rnd = new System.Random(~a.Seed);
                float twist = (float)rnd.NextDouble() * 360f, lean = a.Seam > SeamUpright ? 0f : (float)rnd.NextDouble() * MaxLean;
                float leanDir = (float)rnd.NextDouble() * 360f;
                var upright = Quaternion.FromToRotation(Vector3.up, a.Normal) * Quaternion.AngleAxis(twist, Vector3.up);
                var tilt = Quaternion.AngleAxis(lean, upright * (Quaternion.AngleAxis(leanDir, Vector3.up) * Vector3.right));
                var place = Matrix4x4.TRS(a.Point, tilt * upright, Vector3.one * scale) * Matrix4x4.Translate(new Vector3(0f, -sinkY, 0f));
                parts.Add(new CombineInstance { mesh = m, transform = place });
                parts.Add(new CombineInstance { mesh = collar, transform = Matrix4x4.TRS(a.Point, upright, Vector3.one) });
            }
            var crust = new Mesh { name = "Somnolith crust" };
            crust.CombineMeshes(parts.ToArray(), true, true);
            crust.RecalculateBounds();
            foreach (var p in parts) Discard(p.mesh);
            clusters = parts.Count / 2;
            return crust;
        }

        /// <summary>GG-T3151: the flesh collar round one cluster's root, in the anchor's frame (y along its Normal, D units):
        /// <see cref="LumpsMin"/>..<see cref="LumpsMax"/> bulbous lumps ringing a crystal core of radius
        /// <paramref name="core"/>, each a jittered, squashed icosahedron with shared (smooth) normals, overlapping the
        /// core so no gap shows and half sunk into the rock. uv.y 0, so ShardCrystal's flesh band shades them all.</summary>
        public static Mesh Collar(int seed, float core)
        {
            var rnd = new System.Random(seed ^ CollarSalt);
            int lumps = LumpsMin + rnd.Next(LumpsMax - LumpsMin + 1);
            var verts = new List<Vector3>(lumps * Icosahedron.Vertices.Length);
            var uvs = new List<Vector2>(lumps * Icosahedron.Vertices.Length);
            var tris = new List<int>(lumps * Icosahedron.Faces.Length);
            float step = 360f / lumps;
            for (int k = 0; k < lumps; k++)
            {
                float ang = k * step + Range(rnd, -0.35f, 0.35f) * step;
                float r = core * Range(rnd, 0.85f, 1.25f), ring = core * Range(rnd, 1f, 1.45f);
                var size = new Vector3(r * Range(rnd, 1f, 1.35f), r * Range(rnd, 0.55f, 0.75f), r);
                var turn = Quaternion.AngleAxis(ang, Vector3.up);
                var centre = turn * new Vector3(0f, -size.y * Range(rnd, 0f, 0.25f), ring);
                float film = (float)rnd.NextDouble();
                int b = verts.Count;
                foreach (var p in Icosahedron.Vertices)
                {
                    verts.Add(centre + turn * Vector3.Scale(p * Range(rnd, 0.85f, 1.12f), size));
                    uvs.Add(new Vector2(film, 0f));
                }
                foreach (int t in Icosahedron.Faces) tris.Add(b + t);
            }
            var m = new Mesh { name = "collar" };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static float Range(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        private static void Discard(Mesh m)
        {
            if (Application.isPlaying) Object.Destroy(m);
            else Object.DestroyImmediate(m);
        }

        /// <summary>The first triangle whose cumulative area reaches <paramref name="target"/> (binary search).</summary>
        private static int Triangle(float[] cumArea, float target)
        {
            int lo = 0, hi = cumArea.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (cumArea[mid] < target) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }

        private static Vector3Int Cell(Vector3 p) => new Vector3Int(Mathf.FloorToInt(p.x / MinSpacing),
            Mathf.FloorToInt(p.y / MinSpacing), Mathf.FloorToInt(p.z / MinSpacing));

        private static bool Crowded(Dictionary<Vector3Int, List<Vector3>> grid, Vector3Int cell, Vector3 p, float minSq)
        {
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            for (int z = -1; z <= 1; z++)
            {
                if (!grid.TryGetValue(new Vector3Int(cell.x + x, cell.y + y, cell.z + z), out var list)) continue;
                for (int i = 0; i < list.Count; i++)
                    if ((list[i] - p).sqrMagnitude < minSq) return true;
            }
            return false;
        }
    }

    /// <summary>The regular icosahedron every low-poly rock is cut from (the Crust's lumps, the Somnolith's rocks, the moon's
    /// ring shards): its 12 vertices on the unit sphere and its 20 faces as index triples.</summary>
    internal static class Icosahedron
    {
        public static readonly Vector3[] Vertices = Build();

        public static readonly int[] Faces =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };

        private static Vector3[] Build()
        {
            float p = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new[]
            {
                new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0),
                new Vector3(0, -1, p), new Vector3(0, 1, p), new Vector3(0, -1, -p), new Vector3(0, 1, -p),
                new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1),
            };
            for (int i = 0; i < v.Length; i++) v[i] = v[i].normalized;
            return v;
        }
    }
}
