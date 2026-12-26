using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T3847 (owner 2026-12-26: "a carved piece of crystal in a rough sphere like the Somnolith crystal was turned into a
    /// jewel for a ring"; "the radial band around it should be a ring shaped disc that allows the power crystal sphere to
    /// rotate slowly around Y-axis and Z-axis"): the Power Amplifier's off-screen rig. A roughly spherical gem, cut in
    /// facets from the Somnolith's crystal (its own <c>ShardCrystal</c> material), turns about Y and Z inside a flat gold
    /// ring disc it never touches. The disc is three arcs, one a charge: lit gold while held, dark once spent.
    /// </summary>
    public sealed class AmpJewel : OffscreenRig<AmpJewel>
    {
        public const int Layer = 25; // ShardBits 26, CastCinematic 27, ShardRig 28, MoonRig 29, SomnolithRig 30, VfxPrefabLayer 31
        /// <summary>The share of the picture's width the ring disc spans; the rest is room for the glow.</summary>
        public const float Fill = 0.8f;
        private const int Seed = 3847, TexSize = 256, Arcs = Convergence.Core.Battle.BattleConfig.AmplifierMaxCharge;
        private const float OffsetX = -90000f, Bloom = 0.9f, SpinY = 26f, SpinZ = 11f;
        /// <summary>In the camera's units (the picture is 2 across): the gem's radius, the disc's inner and outer radii and
        /// half thickness, the gap between arcs in degrees, and how far the disc leans so it reads as a disc, not a circle.</summary>
        private const float GemRadius = 0.53f, DiscIn = 0.62f, DiscOut = 0.8f, DiscHalf = 0.035f, ArcGap = 9f, DiscTilt = 24f;
        private static readonly Color GoldDeep = new Color(0.85f, 0.5f, 0.12f), GoldInner = new Color(1.35f, 0.8f, 0.26f), GoldRim = new Color(1f, 0.86f, 0.5f),
            SpentDeep = new Color(0.26f, 0.17f, 0.09f), SpentRim = new Color(0.55f, 0.42f, 0.26f);

        private Transform gem;
        private Material gemMat;
        private readonly Material[] arcs = new Material[Arcs];

        protected override int CullLayer => Layer;

        /// <summary>Shows the jewel as <paramref name="e"/>'s background; false when the crystal shader is missing.</summary>
        public static bool Attach(VisualElement e) => Attach(Ensure(), e);

        /// <summary>Lights the ring disc for <paramref name="charge"/> charges (a fraction dims the arc it is draining).</summary>
        public static void SetCharge(float charge)
        {
            if (instance == null) return;
            for (int i = 0; i < Arcs; i++)
            {
                float k = Mathf.Clamp01(charge - i);
                var m = instance.arcs[i];
                m.SetColor("_DeepColor", Color.Lerp(SpentDeep, GoldDeep, k));
                m.SetColor("_InnerColor", Color.Lerp(SpentDeep, GoldInner, k));
                m.SetColor("_RimColor", Color.Lerp(SpentRim, GoldRim, k));
                m.SetFloat("_FilmMix", 0.06f * k);
            }
        }

        private static AmpJewel Ensure()
        {
            if (instance != null) return instance;
            var shader = Resources.Load<Shader>("Shaders/ShardCrystal");
            if (shader == null) return null;
            Spawn("AmpJewel", OffsetX).Build(shader);
            return instance;
        }

        private void Build(Shader shader)
        {
            BuildCamera("Amplifier", 30f, 0.5f, 5f, -63f, TexSize).Threshold = Bloom;
            cam.orthographic = true;
            cam.orthographicSize = 1f;
            gemMat = SomnolithRig.CrystalMaterial(shader);
            gemMat.SetFloat("_Breathe", 0.5f);
            gem = Part("Gem", transform, Gem(Seed), gemMat);
            gem.localScale = Vector3.one * GemRadius;
            var disc = new GameObject("Disc").transform;
            disc.SetParent(transform, false);
            disc.localRotation = Quaternion.Euler(DiscTilt, -DiscTilt * 0.5f, 0f);
            for (int i = 0; i < Arcs; i++)
            {
                var m = arcs[i] = new Material(shader);
                m.SetVector("_KeyDir", SomnolithRig.ViewToWorld(new Vector3(-0.5f, 0.8f, 0.6f)));
                m.SetColor("_FilmTint", new Color(1f, 0.8f, 0.45f));
                m.SetFloat("_Glow", 1.3f);
                m.SetFloat("_Breathe", 0.2f);
                m.SetFloat("_Ceiling", 1.1f);
                float span = 360f / Arcs;
                Part("Arc" + i, disc, Arc(90f - i * span - ArcGap * 0.5f, -(span - ArcGap)), m); // clockwise from the top
            }
            SetCharge(Arcs);
            Pose();
        }

        private static Transform Part(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name) { layer = Layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            NoShadows(r);
            return go.transform;
        }

        private void Pose()
        {
            gemMat.SetFloat("_Phase", t);
            foreach (var m in arcs) m.SetFloat("_Phase", t);
            gem.localRotation = Quaternion.AngleAxis(SpinZ * t, Vector3.forward) * Quaternion.AngleAxis(SpinY * t, Vector3.up);
        }

        protected override void Step(float dt)
        {
            t += dt;
            Pose();
        }

        /// <summary>A hand-cut gem close to a unit sphere: rings of flat facets, each ring turned half a facet from the last
        /// and every corner a little off true, between a small flat table and its underside.</summary>
        internal static Mesh Gem(int seed)
        {
            const int sides = 9;
            var lat = new[] { 64f, 34f, 4f, -28f, -60f };
            var rng = new System.Random(seed);
            float Off(float by) => 1f + by * ((float)rng.NextDouble() * 2f - 1f);
            var ring = new Vector3[lat.Length][];
            for (int r = 0; r < lat.Length; r++)
            {
                ring[r] = new Vector3[sides];
                for (int s = 0; s < sides; s++)
                {
                    float a = (s + (r % 2) * 0.5f + 0.12f * (Off(1f) - 1f)) * Mathf.PI * 2f / sides, b = lat[r] * Off(0.05f) * Mathf.Deg2Rad;
                    ring[r][s] = new Vector3(Mathf.Cos(b) * Mathf.Cos(a), Mathf.Sin(b), Mathf.Cos(b) * Mathf.Sin(a)) * (0.97f * Off(0.03f));
                }
            }
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            void Tri(Vector3 a, Vector3 b, Vector3 c, float film)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0f) (b, c) = (c, b); // every facet faces out
                foreach (var p in new[] { a, b, c }) { v.Add(p); uv.Add(new Vector2(film, p.y * 0.5f + 0.5f)); }
            }
            float F() => (float)rng.NextDouble();
            for (int r = 0; r + 1 < lat.Length; r++)
                for (int s = 0; s < sides; s++)
                {
                    int n = (s + 1) % sides, lean = r % 2 == 0 ? s : n;
                    Tri(ring[r][s], ring[r][n], ring[r + 1][lean], F());
                    Tri(ring[r + 1][s], ring[r + 1][n], ring[r][r % 2 == 0 ? n : s], F());
                }
            foreach (int r in new[] { 0, lat.Length - 1 })
            {
                float film = F();
                var mid = Vector3.zero;
                foreach (var p in ring[r]) mid += p / sides;
                for (int s = 0; s < sides; s++) Tri(ring[r][s], ring[r][(s + 1) % sides], mid, film);
            }
            return Flat("Amplifier gem", v, uv);
        }

        /// <summary>One arc of the ring disc, from <paramref name="from"/> degrees over <paramref name="sweep"/>: a flat slab
        /// with its two faces, its rims and its ends.</summary>
        private static Mesh Arc(float from, float sweep)
        {
            const int steps = 20;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            Vector3 At(int i, float r, float z)
            {
                float a = (from + sweep * i / steps) * Mathf.Deg2Rad;
                return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
            }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
            {
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), facing) < 0f;
                foreach (var p in flip ? new[] { a, c, b, a, d, c } : new[] { a, b, c, a, c, d }) { v.Add(p); uv.Add(new Vector2(0.35f, 0.6f)); }
            }
            for (int i = 0; i < steps; i++)
            {
                var outward = At(i, 1f, 0f);
                foreach (float z in new[] { -DiscHalf, DiscHalf })
                    Quad(At(i, DiscIn, z), At(i, DiscOut, z), At(i + 1, DiscOut, z), At(i + 1, DiscIn, z), new Vector3(0f, 0f, z));
                Quad(At(i, DiscOut, -DiscHalf), At(i, DiscOut, DiscHalf), At(i + 1, DiscOut, DiscHalf), At(i + 1, DiscOut, -DiscHalf), outward);
                Quad(At(i, DiscIn, -DiscHalf), At(i, DiscIn, DiscHalf), At(i + 1, DiscIn, DiscHalf), At(i + 1, DiscIn, -DiscHalf), -outward);
            }
            foreach (int i in new[] { 0, steps })
                Quad(At(i, DiscIn, -DiscHalf), At(i, DiscOut, -DiscHalf), At(i, DiscOut, DiscHalf), At(i, DiscIn, DiscHalf), (At(i, 1f, 0f) - At(steps / 2, 1f, 0f)));
            return Flat("Amplifier ring arc", v, uv);
        }

        private static Mesh Flat(string name, List<Vector3> v, List<Vector2> uv)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            var idx = new int[v.Count];
            for (int i = 0; i < idx.Length; i++) idx[i] = i;
            m.SetTriangles(idx, 0);
            m.RecalculateNormals(); // each facet has its own corners, so this is flat shading
            m.RecalculateBounds();
            return m;
        }
    }
}
