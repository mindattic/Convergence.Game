using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Convergence.App.Tests
{
    /// <summary>GG-T3149: the Somnolith's crust anchors on synthetic spheres (D = 1).</summary>
    public class SomnolithCrustTests
    {
        private const int Rings = 48, Segments = 64;
        private const float Radius = 0.5f, GrooveDepth = 0.07f;
        private readonly List<Mesh> meshes = new List<Mesh>();

        [TearDown]
        public void TearDown()
        {
            foreach (var m in meshes) Object.DestroyImmediate(m);
            meshes.Clear();
        }

        [Test]
        public void SameSeed_GivesIdenticalAnchors()
        {
            var parts = Parts(Sphere(false));
            var a = SomnolithCrust.Anchors(parts, SomnolithCrust.Seed);
            var b = SomnolithCrust.Anchors(parts, SomnolithCrust.Seed);
            Assert.That(a.Length, Is.GreaterThan(0));
            Assert.AreEqual(a.Length, b.Length);
            for (int i = 0; i < a.Length; i++)
            {
                Assert.AreEqual(a[i].Point, b[i].Point);
                Assert.AreEqual(a[i].Normal, b[i].Normal);
                Assert.AreEqual(a[i].Seam, b[i].Seam);
                Assert.AreEqual(a[i].Size, b[i].Size);
                Assert.AreEqual(a[i].Seed, b[i].Seed);
            }
        }

        [Test]
        public void SameAnchors_GiveIdenticalCrustWithinBudget()
        {
            var a = SomnolithCrust.Anchors(Parts(Sphere(true)), SomnolithCrust.Seed);
            var x = SomnolithCrust.BuildMesh(a, out int cx);
            var y = SomnolithCrust.BuildMesh(a, out int cy);
            meshes.Add(x);
            meshes.Add(y);
            Assert.That(cx, Is.GreaterThan(0));
            Assert.AreEqual(cx, cy);
            Assert.That(x.vertexCount, Is.LessThanOrEqualTo(SomnolithCrust.MaxVertices));
            Assert.AreEqual(UnityEngine.Rendering.IndexFormat.UInt16, x.indexFormat);
            CollectionAssert.AreEqual(x.vertices, y.vertices);
            CollectionAssert.AreEqual(x.triangles, y.triangles);
        }

        [Test]
        public void EveryCluster_IsRootedInTheRock()
        {
            // Each cluster's lowest point sinks below the sphere's surface: nothing floats.
            var a = SomnolithCrust.Anchors(Parts(Sphere(false)), SomnolithCrust.Seed);
            var crust = SomnolithCrust.BuildMesh(a, out _);
            meshes.Add(crust);
            float inside = 0f;
            foreach (var v in crust.vertices) inside = Mathf.Min(inside, v.magnitude - Radius);
            Assert.That(inside, Is.LessThan(-0.002f));
            foreach (var v in crust.vertices) Assert.That(v.magnitude, Is.GreaterThan(Radius * 0.6f), "a root pokes too deep");
        }

        [Test]
        public void EveryPair_IsAtLeastMinSpacingApart()
        {
            var a = SomnolithCrust.Anchors(Parts(Sphere(true)), SomnolithCrust.Seed);
            for (int i = 0; i < a.Length; i++)
            for (int j = i + 1; j < a.Length; j++)
                Assert.That(Vector3.Distance(a[i].Point, a[j].Point), Is.GreaterThanOrEqualTo(SomnolithCrust.MinSpacing),
                    $"anchors {i} and {j}");
        }

        [Test]
        public void EveryPoint_LiesOnTheSourceSurface()
        {
            var mesh = Sphere(true);
            var move = Matrix4x4.TRS(new Vector3(0.1f, -0.2f, 0.3f), Quaternion.Euler(10f, 20f, 30f), Vector3.one * 0.8f);
            var a = SomnolithCrust.Anchors(new List<(Mesh, Matrix4x4)> { (mesh, move) }, SomnolithCrust.Seed);
            var v = mesh.vertices;
            var t = mesh.triangles;
            for (int i = 0; i < v.Length; i++) v[i] = move.MultiplyPoint3x4(v[i]);
            foreach (var anchor in a)
            {
                float best = float.MaxValue;
                for (int f = 0; f < t.Length; f += 3)
                    best = Mathf.Min(best, DistanceToTriangle(anchor.Point, v[t[f]], v[t[f + 1]], v[t[f + 2]]));
                Assert.That(best, Is.LessThanOrEqualTo(1e-3f));
            }
        }

        /// <summary>GG-T3152: the satellite shader's veins are off unless a rig turns them on, so MoonRig's body is unchanged.</summary>
        /// <summary>GG-T3153: and GG-T3845: a loose shard is a whole crystal, the same every run for its seed, reaching both ways
        /// from the point it turns about.</summary>
        [Test]
        public void LooseShards_AreSeededAndWhole()
        {
            for (int i = 0; i < ShardBits.Count; i++)
            {
                var a = ShardSculpture.Bit(i, i % 3);
                var b = ShardSculpture.Bit(i, i % 3);
                meshes.Add(a);
                meshes.Add(b);
                CollectionAssert.AreEqual(a.vertices, b.vertices);
                Assert.Greater(a.bounds.max.y, 0.4f);
                Assert.Less(a.bounds.min.y, -0.3f);
            }
        }

        [Test]
        public void SatelliteVeins_DefaultOff()
        {
            var shader = Resources.Load<Shader>("Shaders/SomnolithSatellite");
            Assert.IsNotNull(shader);
            var mat = new Material(shader);
            try
            {
                Assert.IsTrue(mat.HasProperty("_Veins"));
                Assert.AreEqual(0f, mat.GetFloat("_Veins"));
            }
            finally { Object.DestroyImmediate(mat); }
        }

        [Test]
        public void Normals_AreUnitAndPointOutward()
        {
            var a = SomnolithCrust.Anchors(Parts(Sphere(false)), SomnolithCrust.Seed);
            Assert.That(a.Length, Is.GreaterThan(0));
            foreach (var anchor in a)
            {
                Assert.That(anchor.Normal.magnitude, Is.EqualTo(1f).Within(1e-4f));
                Assert.That(Vector3.Dot(anchor.Normal, anchor.Point.normalized), Is.GreaterThan(0.5f));
            }
        }

        [Test]
        public void Groove_HoldsMoreAnchorsPerArea()
        {
            var mesh = Sphere(true);
            var parts = Parts(mesh);
            // The groove is the band of triangles touching the carved equator ring: |y| up to the next ring.
            float band = Radius * Mathf.Sin(Mathf.PI / Rings) + 1e-5f;
            var v = mesh.vertices;
            var t = mesh.triangles;
            float grooveArea = 0f, restArea = 0f;
            for (int f = 0; f < t.Length; f += 3)
            {
                Vector3 a = v[t[f]], b = v[t[f + 1]], c = v[t[f + 2]];
                float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
                if (Mathf.Abs(a.y) <= band && Mathf.Abs(b.y) <= band && Mathf.Abs(c.y) <= band) grooveArea += area;
                else restArea += area;
            }
            int inGroove = 0, elsewhere = 0;
            for (int seed = 0; seed < 10; seed++)
                foreach (var anchor in SomnolithCrust.Anchors(parts, SomnolithCrust.Seed + seed))
                    if (Mathf.Abs(anchor.Point.y) < band - 2e-5f) inGroove++;
                    else elsewhere++;
            Assert.That(inGroove, Is.GreaterThan(0));
            Assert.That(inGroove / grooveArea, Is.GreaterThan(elsewhere / restArea));
        }

        private static List<(Mesh, Matrix4x4)> Parts(Mesh mesh) =>
            new List<(Mesh, Matrix4x4)> { (mesh, Matrix4x4.identity) };

        /// <summary>A UV sphere of radius 0.5 with shared vertices; <paramref name="groove"/> sinks the equator ring by
        /// GrooveDepth, carving a V-groove one ring wide on each side.</summary>
        private Mesh Sphere(bool groove)
        {
            var v = new List<Vector3> { Vector3.up * Radius };
            for (int r = 1; r < Rings; r++)
            {
                float lat = Mathf.PI * r / Rings;
                float rad = groove && r == Rings / 2 ? Radius - GrooveDepth : Radius;
                for (int s = 0; s < Segments; s++)
                {
                    float lon = 2f * Mathf.PI * s / Segments;
                    v.Add(new Vector3(Mathf.Sin(lat) * Mathf.Cos(lon), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Sin(lon)) * rad);
                }
            }
            v.Add(Vector3.down * Radius);
            int Ring(int r, int s) => 1 + (r - 1) * Segments + (s % Segments);
            int bottom = v.Count - 1;
            var t = new List<int>();
            for (int s = 0; s < Segments; s++)
            {
                t.AddRange(new[] { 0, Ring(1, s + 1), Ring(1, s) });
                for (int r = 1; r < Rings - 1; r++)
                {
                    t.AddRange(new[] { Ring(r, s), Ring(r, s + 1), Ring(r + 1, s) });
                    t.AddRange(new[] { Ring(r, s + 1), Ring(r + 1, s + 1), Ring(r + 1, s) });
                }
                t.AddRange(new[] { bottom, Ring(Rings - 1, s), Ring(Rings - 1, s + 1) });
            }
            var mesh = new Mesh();
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            meshes.Add(mesh);
            return mesh;
        }

        private static float DistanceToTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            var q = p - Vector3.Dot(p - a, n) * n;
            if (Vector3.Dot(Vector3.Cross(b - a, q - a), n) >= 0f && Vector3.Dot(Vector3.Cross(c - b, q - b), n) >= 0f &&
                Vector3.Dot(Vector3.Cross(a - c, q - c), n) >= 0f)
                return Vector3.Distance(p, q);
            return Mathf.Min(DistanceToSegment(p, a, b), Mathf.Min(DistanceToSegment(p, b, c), DistanceToSegment(p, c, a)));
        }

        private static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            float k = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-12f, ab.sqrMagnitude));
            return Vector3.Distance(p, a + ab * k);
        }
    }
}
