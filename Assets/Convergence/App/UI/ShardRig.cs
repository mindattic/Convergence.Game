using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T3112 (BIBLE §14.26): the Somnolith shards' crystal sculptures, one shared off-screen rig for the whole board.
    /// Each sculpture is built in code from its shard's seed (no art files): a twisted, faceted core spire with branching,
    /// twisting spires (some facets folded inward, shaded from the wrong side), and fragments orbiting the core without
    /// touching it, on the <c>ShardCrystal</c> shader's thin-film colour and breathing inner light. The core and its
    /// branches turn against each other on tilted axes, slowly and unevenly: a wrong rotation. The orthographic camera
    /// sees <see cref="Slots"/> sculptures side by side, each in a 1x2 half of one small texture; a board element shows its
    /// half (<see cref="Attach"/>). Meshes are cached by seed.
    /// </summary>
    public sealed class ShardRig : OffscreenRig<ShardRig>
    {
        public const int Layer = 28; // MoonRig 29, SomnolithRig 30, VfxPrefabLayer 31
        /// <summary>How many sculptures the rig shows at once (the rules allow at most 2 shards on the board).</summary>
        public const int Slots = 2;
        private const float OffsetX = -70000f;
        private const int TexSize = 512;
        private const float Bloom = 0.85f;
        private static readonly Vector3 KeyFrom = new Vector3(-0.5f, 0.8f, 0.6f);
        /// <summary>A common shard's crystal (the shader's defaults) and a magic one's (GG-T3125, GG-T3143): the same
        /// sculpture made deeper and stranger, an indigo-black body whose oily film (tinted, more banded, kept to the
        /// grazing facets) shifts teal and violet, a violet inner light breathing slower with pale veins crawling up it,
        /// all under a soft ceiling so it never clips to white. GG-T3145: the body near-black indigo (the violet kept to a
        /// low inner light and a dim rim) and broad teal veins that read at board size.</summary>
        internal static readonly Color CommonDeep = new Color(0.07f, 0.01f, 0.16f), CommonInner = new Color(0.55f, 0.75f, 1.3f);
        private static readonly Color MagicDeep = new Color(0.018f, 0.012f, 0.05f), MagicInner = new Color(0.14f, 0.08f, 0.38f), MagicRim = new Color(0.2f, 0.22f, 0.48f);
        private static readonly Color MagicFilm = new Color(0.16f, 0.3f, 0.4f), MagicVein = new Color(0.25f, 0.95f, 0.82f);
        internal const float CommonFilm = 2.4f, CommonFilmMix = 0.25f;
        private const float MagicFilmBands = 3.6f, MagicFilmMix = 0.07f, MagicVeins = 1.5f, MagicCeiling = 0.9f;
        /// <summary>How much slower a magic shard's inner light breathes.</summary>
        private const float MagicBreath = 0.55f;
        /// <summary>A magic shard's charge fragments: their ring's radius, tilt and height in the slot, and each one's
        /// size (a slim faceted splinter) and soft halo's (GG-T3145).</summary>
        private const float ChargeRing = 0.38f, ChargeTilt = 24f, ChargeY = 0.12f, ChargeHalo = 0.24f;
        private static readonly Vector3 ChargeSize = new Vector3(0.06f, 0.15f, 0.06f);
        private static readonly Color ChargeDeep = new Color(0.12f, 0.06f, 0.01f), ChargeInner = new Color(1.05f, 0.72f, 0.22f),
            ChargeRim = new Color(1f, 0.86f, 0.5f), ChargeFilm = new Color(1f, 0.8f, 0.45f), HaloLight = new Color(1f, 0.45f, 0.06f);
        private static Mesh haloQuad;

        private readonly Slot[] slots = new Slot[Slots];
        private static readonly Dictionary<int, Mesh[]> meshes = new Dictionary<int, Mesh[]>();
        private Shader shader;

        protected override int CullLayer => Layer;

        private sealed class Slot
        {
            public Transform Root, Core, Branches;
            public MeshFilter CoreMesh, BranchMesh;
            public readonly List<(Transform t, Vector3 axis, float speed, float radius, float phase, Vector3 spin)> Orbit =
                new List<(Transform, Vector3, float, float, float, Vector3)>();
            public readonly List<Transform> Charges = new List<Transform>(), Halos = new List<Transform>();
            public Material Mat, ChargeMat, HaloMat;
            public int Seed = int.MinValue, ChargesShown;
            public bool Magic;
            public Vector3 Axis;
            public float Wobble, Hz = 0.35f;
        }

        /// <summary>Shows sculpture <paramref name="slot"/> as <paramref name="e"/>'s background (its half of the texture);
        /// false when there is no rig (the shader is missing).</summary>
        public static bool Attach(VisualElement e, int slot)
        {
            var rig = Ensure();
            if (!Attach(rig, e)) return false;
            e.style.backgroundSize = new BackgroundSize(Length.Percent(100f * Slots), Length.Percent(100f));
            e.style.backgroundPositionX = new BackgroundPosition(slot == 0 ? BackgroundPositionKeyword.Left : BackgroundPositionKeyword.Right);
            e.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            return true;
        }

        /// <summary>Builds (or reuses) the sculpture for <paramref name="seed"/> in <paramref name="slot"/>.</summary>
        public static void Show(int slot, int seed)
        {
            var rig = Ensure();
            if (rig == null || slot < 0 || slot >= Slots) return;
            rig.Dress(rig.slots[slot], seed);
            rig.slots[slot].Root.gameObject.SetActive(true);
            Look(slot, 1f, 0.35f, 0f);
        }

        public static void Hide(int slot)
        {
            if (instance == null || slot < 0 || slot >= Slots) return;
            instance.slots[slot].Root.gameObject.SetActive(false);
        }

        /// <summary>Sculpture <paramref name="slot"/>'s inner light: its strength, its breaths a second (faster as the
        /// shard's time runs out) and how far it has dissolved (0..1).</summary>
        public static void Look(int slot, float glow, float breathsPerSecond, float dissolve)
        {
            if (instance == null || slot < 0 || slot >= Slots) return;
            var s = instance.slots[slot];
            s.Hz = breathsPerSecond * (s.Magic ? MagicBreath : 1f);
            s.Mat.SetFloat("_Glow", glow);
            s.Mat.SetFloat("_Breathe", s.Hz);
            s.Mat.SetFloat("_Dissolve", dissolve);
        }

        /// <summary>GG-T3125: sculpture <paramref name="slot"/> as a common or a magic shard; a magic one shows one
        /// fragment orbiting its heart for each of its <paramref name="charges"/> left.</summary>
        public static void Kind(int slot, bool magic, int charges)
        {
            if (instance == null || slot < 0 || slot >= Slots) return;
            var s = instance.slots[slot];
            if (!meshes.TryGetValue(s.Seed, out var m)) return;
            s.Mat.SetColor("_DeepColor", magic ? MagicDeep : CommonDeep);
            s.Mat.SetColor("_InnerColor", magic ? MagicInner : CommonInner);
            s.Mat.SetColor("_RimColor", magic ? MagicRim : SomnolithRig.ManaBlue);
            s.Mat.SetColor("_FilmTint", magic ? MagicFilm : Color.white);
            s.Mat.SetColor("_VeinColor", MagicVein);
            s.Mat.SetFloat("_Film", magic ? MagicFilmBands : CommonFilm);
            s.Mat.SetFloat("_FilmMix", magic ? MagicFilmMix : CommonFilmMix);
            s.Mat.SetFloat("_Veins", magic ? MagicVeins : 0f);
            s.Mat.SetFloat("_Ceiling", magic ? MagicCeiling : 0f);
            if (s.Magic != magic) s.Hz *= magic ? MagicBreath : 1f / MagicBreath;
            s.Magic = magic;
            s.Mat.SetFloat("_Breathe", s.Hz);
            int n = magic ? Mathf.Max(0, charges) : 0;
            while (s.Charges.Count < n)
            {
                s.Charges.Add(instance.Part("Charge", s.Root, s.ChargeMat, out _));
                s.Halos.Add(instance.Part("ChargeHalo", s.Root, s.HaloMat, out var hf));
                hf.sharedMesh = HaloQuad();
            }
            for (int i = 0; i < s.Charges.Count; i++)
            {
                s.Charges[i].GetComponent<MeshFilter>().sharedMesh = m[m.Length - 1];
                s.Charges[i].localScale = ChargeSize;
                s.Charges[i].gameObject.SetActive(i < n);
                s.Halos[i].localScale = Vector3.one * ChargeHalo;
                s.Halos[i].gameObject.SetActive(i < n);
            }
            s.ChargesShown = n;
            instance.Pose(s);
        }

        private static ShardRig Ensure()
        {
            if (instance != null) return instance;
            var sh = Resources.Load<Shader>("Shaders/ShardCrystal");
            if (sh == null) return null;
            Spawn("ShardRig", OffsetX).Build(sh);
            return instance;
        }

        private void Build(Shader sh)
        {
            shader = sh;
            var bloom = BuildCamera("Shards", 30f, 0.5f, 5f, -61f, TexSize);
            bloom.Threshold = Bloom;
            cam.orthographic = true;
            cam.orthographicSize = 1f; // 2 units tall, 2 wide: one 1x2 half per slot
            for (int i = 0; i < Slots; i++)
            {
                var s = slots[i] = new Slot();
                s.Root = new GameObject("Slot" + i).transform;
                s.Root.SetParent(transform, false);
                s.Root.localPosition = new Vector3(i == 0 ? -0.5f : 0.5f, 0f, 0f);
                s.Mat = new Material(sh);
                s.Mat.SetVector("_KeyDir", SomnolithRig.ViewToWorld(KeyFrom));
                s.Mat.SetColor("_RimColor", SomnolithRig.ManaBlue);
                s.ChargeMat = new Material(sh);
                s.ChargeMat.SetVector("_KeyDir", SomnolithRig.ViewToWorld(KeyFrom));
                s.ChargeMat.SetColor("_DeepColor", ChargeDeep);
                s.ChargeMat.SetColor("_InnerColor", ChargeInner);
                s.ChargeMat.SetColor("_RimColor", ChargeRim);
                s.ChargeMat.SetColor("_FilmTint", ChargeFilm);
                s.ChargeMat.SetFloat("_FilmMix", 0.3f);
                s.ChargeMat.SetFloat("_Glow", 1.3f);
                s.ChargeMat.SetFloat("_Ceiling", 1.15f);
                s.HaloMat = new Material(sh) { renderQueue = 3000 };
                s.HaloMat.SetFloat("_Halo", 1f);
                s.HaloMat.SetColor("_InnerColor", HaloLight);
                s.HaloMat.SetFloat("_Glow", 0.9f);
                s.HaloMat.SetFloat("_Breathe", 0.6f);
                s.HaloMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                s.HaloMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                s.HaloMat.SetFloat("_ZWrite", 0f);
                s.Core = Part("Core", s.Root, s.Mat, out s.CoreMesh);
                s.Branches = Part("Branches", s.Core, s.Mat, out s.BranchMesh);
                s.Root.gameObject.SetActive(false);
            }
        }

        private Transform Part(string name, Transform parent, Material mat, out MeshFilter mf)
        {
            var go = new GameObject(name) { layer = Layer };
            go.transform.SetParent(parent, false);
            mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            NoShadows(mr);
            return go.transform;
        }

        private void Dress(Slot s, int seed)
        {
            if (s.Seed == seed) return;
            s.Seed = seed;
            if (!meshes.TryGetValue(seed, out var m)) meshes[seed] = m = ShardSculpture.Build(seed);
            s.CoreMesh.sharedMesh = m[0];
            s.BranchMesh.sharedMesh = m[1];
            foreach (var o in s.Orbit) Destroy(o.t.gameObject);
            s.Orbit.Clear();
            foreach (var c in s.Charges) c.gameObject.SetActive(false);
            foreach (var h in s.Halos) h.gameObject.SetActive(false);
            s.ChargesShown = 0;
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            s.Axis = new Vector3(R() * 0.5f - 0.25f, 1f, R() * 0.5f - 0.25f).normalized;
            s.Wobble = R() * 6.28f;
            int count = 5 + rng.Next(4);
            for (int i = 0; i < count; i++)
            {
                var t = Part("Fragment", s.Root, s.Mat, out var mf);
                mf.sharedMesh = m[2 + rng.Next(m.Length - 2)];
                t.localScale = Vector3.one * (0.08f + R() * 0.08f);
                var axis = Quaternion.Euler(R() * 70f - 35f, R() * 360f, R() * 70f - 35f) * Vector3.up;
                float dir = R() < 0.35f ? -1f : 1f; // some orbit against the rest
                s.Orbit.Add((t, axis, dir * (0.25f + R() * 0.35f), 0.24f + R() * 0.14f, R() * 6.28f,
                    new Vector3(R() * 90f, R() * 90f, R() * 90f)));
            }
            Pose(s);
        }

        protected override void Step(float dt)
        {
            t += dt;
            foreach (var s in slots)
                if (s.Root.gameObject.activeSelf) Pose(s);
        }

        private void Pose(Slot s)
        {
            s.Mat.SetFloat("_Phase", t);
            s.ChargeMat.SetFloat("_Phase", t);
            s.HaloMat.SetFloat("_Phase", t);
            // A slow turn that stutters (it eases nearly to a stop and on again), the core one way and its branches the
            // other about a tilted axis, so the sculpture never quite turns as a solid would.
            float turn = t * 11f + Mathf.Sin(t * 0.43f + s.Wobble) * 28f;
            s.Core.localRotation = Quaternion.AngleAxis(turn, s.Axis) * Quaternion.AngleAxis(Mathf.Sin(t * 0.29f + s.Wobble) * 6f, Vector3.right);
            s.Branches.localRotation = Quaternion.AngleAxis(-turn * 1.7f, new Vector3(0.2f, 1f, -0.1f).normalized);
            s.Core.localPosition = new Vector3(0f, -0.08f, 0f);
            float breath = 1f + 0.08f * Mathf.Sin(t * s.Hz * 6.283f);
            for (int i = 0; i < s.Orbit.Count; i++)
            {
                var o = s.Orbit[i];
                var basis = Quaternion.FromToRotation(Vector3.up, o.axis);
                float a = o.phase + t * o.speed;
                var p = basis * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * o.radius * breath;
                o.t.localPosition = p + new Vector3(0f, 0.05f + 0.25f * Mathf.Sin(a * 0.5f + o.phase), 0f);
                o.t.localRotation = Quaternion.Euler(o.spin * t);
            }
            // A magic shard's charges: evenly spaced on a tilted ring round its heart, turning steadily (held still
            // under Reduce Motion), each spinning on itself, upright-ish, in a soft halo that always faces the camera.
            float ring = Tween.Calm ? 0f : t * 0.7f;
            var tilt = Quaternion.Euler(ChargeTilt, 0f, -8f);
            for (int i = 0; i < s.ChargesShown; i++)
            {
                float a = ring + i * Mathf.PI * 2f / s.ChargesShown;
                var at = tilt * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * ChargeRing * breath + new Vector3(0f, ChargeY, 0f);
                s.Charges[i].localPosition = at;
                s.Charges[i].localRotation = Quaternion.Euler(18f * Mathf.Sin(t * 0.8f + i), 60f * t + 40f * i, 12f);
                s.Halos[i].localPosition = at;
                s.Halos[i].rotation = cam.transform.rotation;
            }
        }

        /// <summary>A unit quad facing -z, uv 0..1 across it: a charge's halo, turned to the camera each frame.</summary>
        private static Mesh HaloQuad()
        {
            if (haloQuad != null) return haloQuad;
            haloQuad = new Mesh { name = "Shard charge halo" };
            haloQuad.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) });
            haloQuad.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            haloQuad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            haloQuad.RecalculateNormals();
            haloQuad.RecalculateBounds();
            return haloQuad;
        }
    }

    /// <summary>
    /// GG-T3112: the seeded geometry of one shard sculpture: [0] the core spire, [1] its branches, [2..] orbiting
    /// fragments. Flat-shaded (each facet its own vertices); uv.x a per-facet random, uv.y the height (0 base .. 1 top).
    /// Spires are rings of 4-6 sides, twisted as they rise, some rings folded inward; branches split again.
    /// </summary>
    public static class ShardSculpture
    {
        internal const float Base = -0.82f, Top = 0.92f;

        public static Mesh[] Build(int seed)
        {
            var rng = new System.Random(seed);
            var core = new Builder(rng);
            int sides = 4 + rng.Next(3);
            float lean = (float)rng.NextDouble() * 0.25f - 0.125f;
            core.Spire(new Vector3(0f, Base, 0f), new Vector3(lean, 1f, -lean * 0.5f).normalized, Top - Base - 0.12f, 0.2f, sides, 1.4f + (float)rng.NextDouble() * 1.6f, 5);
            core.Spire(new Vector3(0f, Base + 0.1f, 0f), Vector3.down, 0.2f, 0.12f, sides, 0.5f, 2); // the embedded root
            core.Spire(new Vector3(0f, Top + 0.08f, 0f), Vector3.down, 0.22f, 0.09f, sides, -2f, 2); // an inverted spire hanging over the tip, touching nothing

            var branches = new Builder(rng);
            AddBranches(branches, rng);

            var list = new List<Mesh> { core.Mesh("core"), branches.Mesh("branches") };
            for (int i = 0; i < 3; i++)
            {
                var f = new Builder(rng);
                f.Spire(new Vector3(0f, -0.5f, 0f), Vector3.up, 1f, 0.45f, 3 + i, (float)rng.NextDouble() * 2f, 2);
                list.Add(f.Mesh("fragment" + i));
            }
            return list.ToArray();
        }

        /// <summary>GG-T3150: the sculpture as one grounded crystal for the Somnolith's crust: the core spire, its
        /// embedded root and its branches in one mesh, leaving out the inverted spire over the tip and the orbiting
        /// fragments (both float free of it).</summary>
        public static Mesh Cluster(int seed)
        {
            var rng = new System.Random(seed);
            var b = new Builder(rng);
            int sides = 4 + rng.Next(3);
            float lean = (float)rng.NextDouble() * 0.25f - 0.125f;
            b.Spire(new Vector3(0f, Base, 0f), new Vector3(lean, 1f, -lean * 0.5f).normalized, Top - Base - 0.12f, 0.2f, sides, 1.4f + (float)rng.NextDouble() * 1.6f, 5);
            b.Spire(new Vector3(0f, Base + 0.1f, 0f), Vector3.down, 0.2f, 0.12f, sides, 0.5f, 2);
            AddBranches(b, rng);
            return b.Mesh("cluster");
        }

        /// <summary>GG-T3845: a small whole crystal attached to nothing, for the pieces that fall from the Somnolith: a
        /// twisted spire pointed at both ends (two spires growing out of each other's middle, so neither shows an open
        /// base) with <paramref name="branches"/> small ones, centred on the point it turns about. Seeded.</summary>
        public static Mesh Bit(int seed, int branches)
        {
            var rng = new System.Random(seed);
            var b = new Builder(rng);
            int sides = 4 + rng.Next(3);
            b.Spire(new Vector3(0f, -0.12f, 0f), Vector3.up, 0.8f, 0.3f, sides, 0.8f + (float)rng.NextDouble(), 3);
            b.Spire(new Vector3(0f, 0.12f, 0f), Vector3.down, 0.6f + (float)rng.NextDouble() * 0.15f, 0.28f, sides, 0.6f, 3);
            for (int i = 0; i < branches; i++)
            {
                var dir = Quaternion.Euler(0f, i * 360f / branches + (float)rng.NextDouble() * 60f, 0f) * new Vector3(0.8f, i % 2 == 0 ? 0.7f : -0.5f, 0f);
                b.Branch(new Vector3(0f, i % 2 == 0 ? 0.05f : -0.1f, 0f), dir.normalized, 0.42f + (float)rng.NextDouble() * 0.14f, 0.13f, 0);
            }
            return b.Mesh("bit");
        }

        /// <summary>The 3 to 5 branches climbing the core spire, spread round it (the sculpture and the grounded cluster).</summary>
        private static void AddBranches(Builder b, System.Random rng)
        {
            int n = 3 + rng.Next(3);
            for (int i = 0; i < n; i++)
            {
                float h = Mathf.Lerp(0.05f, 0.75f, (i + (float)rng.NextDouble()) / n);
                float ang = i * (360f / n) + (float)rng.NextDouble() * 50f;
                var dir = Quaternion.Euler(0f, ang, 0f) * new Vector3(0.8f + (float)rng.NextDouble() * 0.4f, 0.6f, 0f);
                var at = new Vector3(0f, Base + h * (Top - Base) * 0.8f, 0f);
                b.Branch(at, dir.normalized, 0.28f + (float)rng.NextDouble() * 0.14f, 0.09f, 2);
            }
        }

        private sealed class Builder
        {
            private readonly System.Random rng;
            private readonly List<Vector3> v = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();

            public Builder(System.Random r) { rng = r; }

            private float R() => (float)rng.NextDouble();

            /// <summary>A spire whose branches split: each end of a twisted spire may fork into two thinner ones.</summary>
            public void Branch(Vector3 from, Vector3 dir, float len, float radius, int depth)
            {
                var tip = Spire(from, dir, len, radius, 3 + rng.Next(3), R() * 3f - 1.5f, 3);
                if (depth <= 0) return;
                int forks = R() < 0.7f ? 2 : 1;
                for (int i = 0; i < forks; i++)
                {
                    var d = Quaternion.AngleAxis(R() * 360f, dir) * Quaternion.AngleAxis(25f + R() * 30f, Vector3.Cross(dir, Mathf.Abs(dir.z) > 0.9f ? Vector3.right : Vector3.forward).normalized) * dir;
                    var at = Vector3.Lerp(from, tip, 0.55f + R() * 0.3f);
                    Branch(at, d, len * (0.5f + R() * 0.2f), radius * 0.6f, depth - 1);
                }
            }

            /// <summary>A faceted spire from <paramref name="from"/> along <paramref name="dir"/>: <paramref name="rings"/>
            /// rings twisting <paramref name="twist"/> radians over its length, bulging then tapering to a point, with the
            /// odd ring folded in so its facets crease the wrong way. Returns the tip.</summary>
            public Vector3 Spire(Vector3 from, Vector3 dir, float len, float radius, int sides, float twist, int rings)
            {
                var side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                var up = Vector3.Cross(side, dir);
                var prev = new Vector3[sides];
                var cur = new Vector3[sides];
                float spin0 = R() * 6.28f;
                for (int r = 0; r <= rings; r++)
                {
                    float k = (float)r / rings;
                    float bulge = Mathf.Sin(Mathf.Lerp(0.35f, Mathf.PI, k)) * (r == 0 ? 0.8f : 1f);
                    float fold = r > 0 && R() < 0.3f ? -0.45f : 1f;
                    for (int s = 0; s < sides; s++)
                    {
                        float a = spin0 + twist * k + s * 6.283f / sides;
                        float rad = radius * bulge * (s % 2 == 0 ? fold : 1f) * (0.75f + R() * 0.5f);
                        cur[s] = from + dir * (len * k) + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * rad;
                    }
                    if (r > 0)
                        for (int s = 0; s < sides; s++)
                        {
                            int t2 = (s + 1) % sides;
                            Quad(prev[s], prev[t2], cur[t2], cur[s]);
                        }
                    (prev, cur) = (cur, prev);
                }
                var tip = from + dir * (len * (1.12f + R() * 0.15f));
                for (int s = 0; s < sides; s++) Tri(prev[s], prev[(s + 1) % sides], tip);
                return tip;
            }

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Tri(a, b, c);
                Tri(a, c, d);
            }

            private void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                float f = R();
                foreach (var p in new[] { a, b, c })
                {
                    v.Add(p);
                    uv.Add(new Vector2(f, Mathf.InverseLerp(Base, Top, p.y)));
                }
            }

            public Mesh Mesh(string name)
            {
                var m = new Mesh { name = "Shard " + name };
                m.SetVertices(v);
                m.SetUVs(0, uv);
                var idx = new int[v.Count];
                for (int i = 0; i < idx.Length; i++) idx[i] = i;
                m.SetTriangles(idx, 0);
                m.RecalculateNormals(); // each facet has its own vertices, so this is flat shading
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
