using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T679/GG-T680: the Somnolith as a real 3D satellite, a self-contained layer any backdrop can show. One shared rig
    /// (off-screen, on its own layer) holds the Midnight Geode model tumbling slowly, the debris it sheds, its two lights
    /// and a camera that renders all of it, with bloom, into one transparent <see cref="Texture"/>. A layer shows that
    /// texture as its background (<see cref="Attach"/>); the rig renders only while an attached layer is on a panel.
    /// Every number comes from docs/SOMNOLITH_VISUAL_SPEC.md, shared with SpaceGod (US-T458), in satellite diameters D
    /// (D = the model's longest bounding-box edge, scaled here to 1 unit). Reduce Motion holds pose and debris still.
    /// </summary>
    public sealed class SomnolithRig : OffscreenRig<SomnolithRig>
    {
        public const int Layer = 30; // VfxPrefabLayer owns 31
        public const string ModelKey = "Somnolith/somnolith-satellite-00";
        /// <summary>The share of the frame's height the satellite's diameter fills (the layer sizes itself by this).</summary>
        public const float FillHeight = 0.7f;
        public const float FovDegrees = 30f;
        public const int Seed = 1337;

        public static readonly Color ManaBlue = Palette.GlassLit;
        public static readonly Color RockColor = Palette.SomnolithRock;
        /// <summary>GG-T3151: the crust's flesh band (uv.y) and its colours from the Somnolith palette (BIBLE 27.3): lit
        /// red-violet #974B72 and deep #2D346C, whose wrap-lit middle passes through plum #6B3C6A. Gamma: used as given.</summary>
        public const float FleshBand = 0.4f;
        public static readonly Color FleshLit = new Color(0x97 / 255f, 0x4B / 255f, 0x72 / 255f);
        public static readonly Color FleshDeep = new Color(0x2D / 255f, 0x34 / 255f, 0x6C / 255f);
        /// <summary>GG-T3194: the crust's inner light, vein light, film on facing facets and soft ceiling, raised so the
        /// crystals glow against the dark rock at phone size without clipping to white.</summary>
        private const float CrustGlow = 1.8f, CrustVeins = 0.9f, CrustFilmMix = 0.45f, CrustCeiling = 1.6f;

        /// <summary>GG-T3152: the body's vein ridges (strength), their cells across the model's longest edge, and their faint
        /// inner light, the flesh's red-violet dimmed so it glows in the creases without blooming (GG-T3154: 6 cells and 0.9,
        /// up from 7 and 0.7, so the smoothed lines still read at phone size).</summary>
        private const float BodyVeins = 1f, VeinCells = 6f;
        private static readonly Color VeinLight = FleshLit * 0.9f;

        private static readonly Vector3 StartEuler = new Vector3(15f, 0f, 25f);
        private static readonly Vector3 TumbleRate = new Vector3(3f, 7f, 1.7f); // deg/s about local X, Y, Z
        private const float WobbleDegrees = 4f, WobbleSeconds = 40f;
        /// <summary>GG-T2190: the debris shed smaller and denser, with no discrete chunk bursts, so it reads as a soft
        /// continuous tail (still the Somnolith's disintegrating mass) rather than falling rocks.</summary>
        private const float ShardsPerSecond = 16f, ShellRadius = 0.45f;
        /// <summary>GG-T3153: the glowing share of the wake is crystal splinters on their own seed, a little larger than
        /// the rock and lit harder than the crust so the film and inner light still read at a few pixels.
        /// GG-T3154: larger, half as many again and lit past the crust's ceiling, so they glint as a sparse trail.</summary>
        private const float SplinterMin = 0.006f, SplinterMax = 0.016f, SplinterGlow = 4f, SplinterCeiling = 2.4f, SplinterShare = 0.3f;
        private const int SplinterSeed = 3153;
        private const float ShardMin = 0.003f, ShardMax = 0.012f;
        private const float Speed = 0.02f, SpeedSpread = 0.5f, Fall = 0.05f, SpinMin = 30f, SpinMax = 180f;
        private const float Life = 6f, FadeSeconds = 1.5f;
        /// <summary>GG-T743: the fine dust: tiny shards on their own seed, shed faster and pushed harder down the wake
        /// the closer the Somnolith comes (rate DustRateMin..DustRateMax/s, push DustPushMin..DustPushMax D/s^2).</summary>
        private const float DustMin = 0.002f, DustMax = 0.006f, DustRateMin = 15f, DustRateMax = 70f;
        private const float DustPushMin = 0.01f, DustPushMax = 0.08f;
        private const int DustSeed = 7331, DustMaxParticles = 512;
        /// <summary>The particle systems' loop duration; kept short since GG-T684: a 600 s loop with many hand-stepped
        /// entries crashed the player inside ParticleSystem.Simulate.</summary>
        private const float LoopSeconds = 120f;
        private const float GlowIntensity = 2f, RimLightIntensity = 0.4f, BloomThreshold = 1f;
        /// <summary>View space: +x right, +y up, +z toward the viewer (the camera sits on +z looking at the satellite).</summary>
        /// <summary>The key light is shared with <see cref="MoonRig"/>, so both bodies are lit by the same sun.</summary>
        internal static readonly Vector3 KeyFrom = new Vector3(-0.5f, 0.7f, 0.5f), RimFrom = new Vector3(0.4f, 0.3f, -1f);
        private const int TexSize = 768;
        private const float OffsetX = -50000f; // far from the Moon rig, the VFX rig and anything else

        private Transform pivot;
        private ParticleSystem debris, dust, splinters;
        /// <summary>GG-T3150: the crystal crust's anchors, computed once, and its material (null without a crust).</summary>
        private CrustAnchor[] anchors;
        private Material crustMat, bodyMat, splinterMat, debrisMat;
        private bool started;

        protected override int CullLayer => Layer;

        /// <summary>The rig's live render, or null when the model is missing (callers fall back to the flat art).</summary>
        public static Texture Texture => Ensure() != null ? instance.rt : null;

        /// <summary>Shows the live Somnolith as <paramref name="e"/>'s background; the rig renders while it is on a panel.</summary>
        public static bool Attach(VisualElement e) => Attach(Ensure(), e);

        private static SomnolithRig Ensure()
        {
            if (instance != null) return instance;
            var model = Resources.Load<GameObject>(ModelKey);
            var satShader = Resources.Load<Shader>("Shaders/SomnolithSatellite");
            if (model == null || satShader == null) return null;
            Spawn("SomnolithRig", OffsetX).Build(model, satShader);
            return instance;
        }

        /// <summary>Builds everything in code (no prefabs, law 3).</summary>
        private void Build(GameObject model, Shader satShader)
        {
            pivot = new GameObject("Pivot").transform;
            pivot.SetParent(transform, false);
            var inst = Instantiate(model, pivot, false);
            var mat = SatelliteMaterial(satShader, Resources.Load<Texture2D>("Somnolith/somnolith-satellite-00"),
                Resources.Load<Texture2D>("Somnolith/somnolith-satellite-metallic-00"),
                Resources.Load<Texture2D>("Somnolith/somnolith-satellite-normal-00"), 1f, 3f, 1.5f);
            FitModel(inst, pivot, mat);
            Crust(inst);
            Veins(inst, mat);

            // Camera on +z (view space), looking back at the satellite. Unity is left-handed, so view-space +z = world -z.
            var bloom = BuildCamera("Somnolith", FovDegrees, FillHeight, 5f, -60f, TexSize);
            bloom.Threshold = BloomThreshold;

            AddLight(KeyFrom, Palette.White, 1f);
            AddLight(RimFrom, ManaBlue, RimLightIntensity);

            var shardShader = Resources.Load<Shader>("Shaders/SomnolithShard");
            var shardMat = ShardMaterial(shardShader, ManaBlue * GlowIntensity);
            var rocks = RockMeshes(4);
            var crystal = Resources.Load<Shader>("Shaders/ShardCrystal");
            var bits = crystal != null ? Bits() : null;
            debris = SteadyDebris(crystal, bits, shardMat, rocks);
            dust = Dust(shardMat, rocks);
            splinters = Splinters(crystal, bits);
            Pose();
        }

        /// <summary>GG-T3150 (part of GG-T3114): crystal clusters grown from the Geode's surface in one mesh under
        /// <see cref="pivot"/>, so they tumble rigidly with it, on the battle shards' ShardCrystal look. Skipped (the bare
        /// Geode still shows) when the model's meshes are unreadable or the shader is missing.</summary>
        private void Crust(GameObject inst)
        {
            var shader = Resources.Load<Shader>("Shaders/ShardCrystal");
            if (shader == null) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var parts = new List<(Mesh, Matrix4x4)>();
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh;
                if (m == null) continue;
                if (!m.isReadable)
                {
                    Debug.LogWarning($"[Somnolith] crust skipped: mesh {m.name} is not readable");
                    return;
                }
                parts.Add((m, pivot.worldToLocalMatrix * mf.transform.localToWorldMatrix));
            }
            anchors = SomnolithCrust.Anchors(parts, SomnolithCrust.Seed);
            var mesh = SomnolithCrust.BuildMesh(anchors, out int clusters);

            var go = new GameObject("Crust") { layer = Layer };
            go.transform.SetParent(pivot, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            crustMat = CrystalMaterial(shader);
            crustMat.SetFloat("_Flesh", FleshBand);
            crustMat.SetColor("_FleshColor", FleshLit);
            crustMat.SetColor("_FleshDeep", FleshDeep);
            r.sharedMaterial = crustMat;
            NoShadows(r);
            Debug.Log($"[Somnolith] crust: {anchors.Length} anchors, {clusters} clusters, {mesh.vertexCount} verts, " +
                $"{mesh.GetIndexCount(0) / 3} tris, {watch.ElapsedMilliseconds} ms");
        }

        /// <summary>The crust's crystal look: the common shard colours with the crust's glow, veins, film and ceiling.</summary>
        internal static Material CrystalMaterial(Shader shader)
        {
            var m = new Material(shader);
            m.SetColor("_DeepColor", ShardRig.CommonDeep);
            m.SetColor("_InnerColor", ShardRig.CommonInner);
            m.SetFloat("_Film", ShardRig.CommonFilm);
            m.SetFloat("_FilmMix", CrustFilmMix);
            m.SetFloat("_Glow", CrustGlow);
            m.SetFloat("_Veins", CrustVeins);
            m.SetFloat("_Ceiling", CrustCeiling);
            m.SetColor("_RimColor", ManaBlue);
            m.SetVector("_KeyDir", ViewToWorld(KeyFrom));
            return m;
        }

        /// <summary>GG-T3152: turns on the body's vein ridges and their pulse, breathing at the crust's own rate on the same
        /// clock (<see cref="Pose"/>), so the rock and its crystals breathe together.</summary>
        private void Veins(GameObject inst, Material mat)
        {
            float longest = 0f;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null)
                {
                    var size = mf.sharedMesh.bounds.size;
                    longest = Mathf.Max(longest, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
                }
            if (longest <= 0f) return;
            bodyMat = mat;
            mat.SetFloat("_Veins", BodyVeins);
            mat.SetFloat("_VeinScale", VeinCells / longest);
            mat.SetColor("_VeinColor", VeinLight);
            if (crustMat != null) mat.SetFloat("_Pulse", crustMat.GetFloat("_Breathe"));
        }

        /// <summary>View-space direction (+z toward the viewer) to world (Unity's +z points away from this camera).</summary>
        internal static Vector3 ViewToWorld(Vector3 v) => new Vector3(v.x, v.y, -v.z).normalized;

        private Material ShardMaterial(Shader s, Color emission)
        {
            var m = new Material(s);
            m.SetColor("_Color", RockColor);
            m.SetColor("_EmissionColor", emission);
            m.SetVector("_KeyDir", ViewToWorld(KeyFrom));
            m.SetColor("_KeyColor", Palette.White);
            m.SetVector("_RimDir", ViewToWorld(RimFrom));
            m.SetColor("_RimLightColor", ManaBlue * RimLightIntensity);
            return m;
        }

        /// <summary>GG-T3845: the loose crystals the body sheds, four plain (unbranched) <see cref="ShardSculpture.Bit"/>s.</summary>
        private static Mesh[] Bits()
        {
            var m = new Mesh[4];
            for (int i = 0; i < m.Length; i++) m[i] = ShardSculpture.Bit(SplinterSeed + i, 0);
            return m;
        }

        /// <summary>The steady debris: small whole crystals on the crust's look (GG-T3845), or the old dark rock when the
        /// crystal shader is missing; the brighter ones are the <see cref="Splinters"/>.</summary>
        private ParticleSystem SteadyDebris(Shader crystal, Mesh[] bits, Material rock, Mesh[] rocks)
        {
            if (crystal != null) debrisMat = CrystalMaterial(crystal);
            var ps = Shards("Debris", debrisMat != null ? debrisMat : rock, bits ?? rocks, ShardMin, ShardMax, new ParticleSystem.MinMaxGradient(Palette.Black));
            if (debrisMat != null) ShrinkAway(ps);
            var em = ps.emission;
            em.rateOverTime = ShardsPerSecond;
            return ps;
        }

        /// <summary>The opaque crystal shader ignores particle alpha, so each crystal shrinks to nothing over its last
        /// FadeSeconds instead of fading.</summary>
        private static void ShrinkAway(ParticleSystem ps)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f),
                new Keyframe(1f - FadeSeconds / Life, 1f), new Keyframe(1f, 0f)));
        }

        /// <summary>GG-T3153: the crystal splinters, the same loose crystals larger and lit harder, shed at SplinterShare of
        /// the shard rate. Null when the shader is missing.</summary>
        private ParticleSystem Splinters(Shader shader, Mesh[] fragments)
        {
            if (shader == null) return null;
            splinterMat = CrystalMaterial(shader);
            splinterMat.SetFloat("_Glow", SplinterGlow);
            splinterMat.SetFloat("_Ceiling", SplinterCeiling);
            var ps = Shards("Splinters", splinterMat, fragments, SplinterMin, SplinterMax, new ParticleSystem.MinMaxGradient(Palette.White));
            ps.randomSeed = SplinterSeed;
            var em = ps.emission;
            em.rateOverTime = ShardsPerSecond * SplinterShare;
            ShrinkAway(ps);
            return ps;
        }

        /// <summary>GG-T743: the fine dust, tiny unglowing shards on their own seed; <see cref="SetApproach"/> scales its
        /// rate and its push along the wake (it starts as if far off, still in the wake's default direction).</summary>
        private ParticleSystem Dust(Material mat, Mesh[] rocks)
        {
            var ps = Shards("Dust", mat, rocks, DustMin, DustMax, new ParticleSystem.MinMaxGradient(Palette.Black));
            ps.randomSeed = DustSeed;
            var main = ps.main;
            main.maxParticles = DustMaxParticles;
            ApplyDust(ps, 0f, new Convergence.Core.Content.DebrisDef().Angle);
            return ps;
        }

        /// <summary>Sets the dust's rate and its wake push for <paramref name="approach"/>; the wake's screen angle a
        /// (degrees clockwise from right) is the world direction (cos a, -sin a, 0) seen by this camera.</summary>
        private static void ApplyDust(ParticleSystem ps, float approach, float wakeAngle)
        {
            approach = Mathf.Clamp01(approach);
            var em = ps.emission;
            em.rateOverTime = Mathf.Lerp(DustRateMin, DustRateMax, approach);
            float a = wakeAngle * Mathf.Deg2Rad, push = Mathf.Lerp(DustPushMin, DustPushMax, approach);
            var force = ps.forceOverLifetime;
            force.x = Mathf.Cos(a) * push;
            force.y = -Mathf.Sin(a) * push - Fall;
            force.z = 0f;
        }

        private ParticleSystem Shards(string name, Material mat, Mesh[] rocks, float minSize, float maxSize, ParticleSystem.MinMaxGradient color)
        {
            var go = new GameObject(name) { layer = Layer };
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.useAutoRandomSeed = false;
            ps.randomSeed = (uint)Seed;
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = LoopSeconds;
            main.loop = true;
            main.startLifetime = Life;
            main.startSpeed = new ParticleSystem.MinMaxCurve(Speed * (1f - SpeedSpread), Speed * (1f + SpeedSpread));
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = color;
            main.startRotation3D = true;
            var full = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
            main.startRotationX = full; main.startRotationY = full; main.startRotationZ = full;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true; // the sky keeps moving while the game is paused, like the rest of the backdrop
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.maxParticles = 256;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = ShellRadius;
            shape.radiusThickness = 0f; // the shell itself
            var force = ps.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = 0f; force.y = -Fall; force.z = 0f;
            // Per-axis spin in ±SpinMax/√3: a random axis whose rate is up to about SpinMax (Unity has no "random axis,
            // rate in [min, max]" option; see the spec's engine notes).
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            float s = SpinMax / Mathf.Sqrt(3f) * Mathf.Deg2Rad;
            var spin = new ParticleSystem.MinMaxCurve(-s, s);
            rot.x = spin; rot.y = spin; rot.z = spin;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Palette.White, 0f), new GradientColorKey(Palette.White, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f - FadeSeconds / Life), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.SetMeshes(rocks);
            r.sharedMaterial = mat;
            r.alignment = ParticleSystemRenderSpace.World;
            NoShadows(r);
            return ps;
        }

        /// <summary>Irregular low-poly rocks: icosahedra with jittered radii, flat-shaded, about 1 unit across.</summary>
        private static Mesh[] RockMeshes(int n)
        {
            var rnd = new System.Random(Seed);
            var v = Icosahedron.Vertices;
            var f = Icosahedron.Faces;
            var meshes = new Mesh[n];
            for (int k = 0; k < n; k++)
            {
                var squash = new Vector3(1f, Range(rnd, 0.6f, 1f), Range(rnd, 0.7f, 1f));
                var pts = new Vector3[v.Length];
                for (int i = 0; i < v.Length; i++)
                    pts[i] = Vector3.Scale(v[i] * 0.5f * Range(rnd, 0.75f, 1.15f), squash);
                var verts = new Vector3[f.Length];
                var tris = new int[f.Length];
                for (int i = 0; i < f.Length; i++) { verts[i] = pts[f[i]]; tris[i] = i; }
                var m = new Mesh { name = "rock-" + k, vertices = verts, triangles = tris };
                m.RecalculateNormals();
                m.RecalculateBounds();
                meshes[k] = m;
            }
            return meshes;
        }

        private static float Range(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        /// <summary>The tumble, closed-form so every engine and frame rate lands on the same pose at time t: a constant
        /// body-frame angular velocity (3, 7, 1.7) deg/s from the start pose, then a ±4° X wobble on a 40 s sine.</summary>
        public static Quaternion PoseAt(float t) =>
            Quaternion.Euler(StartEuler)
            * Quaternion.AngleAxis(TumbleRate.magnitude * t, TumbleRate.normalized)
            * Quaternion.Euler(WobbleDegrees * Mathf.Sin(2f * Mathf.PI * t / WobbleSeconds), 0f, 0f);

        private void Pose()
        {
            pivot.localRotation = PoseAt(t);
            if (crustMat != null) crustMat.SetFloat("_Phase", t);
            if (bodyMat != null) bodyMat.SetFloat("_Phase", t);
            if (splinterMat != null) splinterMat.SetFloat("_Phase", t);
            if (debrisMat != null) debrisMat.SetFloat("_Phase", t);
        }

        /// <summary>Moves the satellite and its debris on by <paramref name="dt"/> seconds with hand-stepped particles, so
        /// a fixed step from t = 0 is repeatable (the screenshot tool only: GG-T684, at runtime the systems play).</summary>
        public void Advance(float dt)
        {
            t += dt;
            Pose();
            debris.Simulate(dt, true, !started, false);
            dust.Simulate(dt, true, !started, false);
            if (splinters != null) splinters.Simulate(dt, true, !started, false);
            started = true;
        }

        /// <summary>Renders one frame now into <see cref="rt"/> (the screenshot tool; at runtime the camera renders itself).</summary>
        public static RenderTexture RenderNow(float seconds, float step, Color background)
        {
            var rig = Ensure();
            if (rig == null) return null;
            int frames = Mathf.RoundToInt(seconds / step);
            for (int i = 0; i < frames; i++) rig.Advance(step);
            Debug.Log($"[Build] Somnolith t={rig.t:0.00}s: {rig.debris.particleCount} shards, {rig.dust.particleCount} dust, " +
                $"{(rig.splinters != null ? rig.splinters.particleCount : 0)} splinters alive");
            return rig.RenderFrame(background);
        }

        /// <summary>GG-T684: at runtime the particle systems play on their own (unscaled) clock, paused while no layer shows
        /// the rig or Reduce Motion holds the sky still.</summary>
        protected override void Hold(bool held)
        {
            if (held != debris.isPlaying) return;
            if (held) { debris.Pause(true); dust.Pause(true); if (splinters != null) splinters.Pause(true); }
            else { debris.Play(true); dust.Play(true); if (splinters != null) splinters.Play(true); }
        }

        protected override void Step(float dt)
        {
            t += dt;
            Pose();
        }

        /// <summary>GG-T734: how close the Somnolith has come (0 far off .. 1 at its fullest, from story progress): the closer,
        /// the harder it sheds (up to 2.5x the steady shard rate). <paramref name="wakeAngle"/> is the backdrop's wake
        /// direction (screen degrees clockwise from right): GG-T743 streams the fine dust along it, faster and denser as it nears.</summary>
        public static void SetApproach(float approach, float wakeAngle)
        {
            var rig = Ensure();
            if (rig == null) return;
            var em = rig.debris.emission;
            float shed = Mathf.Lerp(1f, 2.5f, Mathf.Clamp01(approach));
            em.rateOverTime = ShardsPerSecond * shed;
            if (rig.splinters != null)
            {
                var sem = rig.splinters.emission;
                sem.rateOverTime = ShardsPerSecond * SplinterShare * shed;
            }
            ApplyDust(rig.dust, approach, wakeAngle);
        }
    }

    /// <summary>The rig camera's bloom (Hidden/Convergence/SomnolithBloom): threshold, four box down/up steps, combine.
    /// GG-T3049: an explicit pass the rig runs on its camera's render (URP never calls OnRenderImage).</summary>
    public sealed class SomnolithBloom
    {
        public float Threshold = 1f, Intensity = 1f;
        private const int Steps = 4;
        private Material mat;
        private readonly RenderTexture[] chain = new RenderTexture[Steps];

        /// <summary>Writes <paramref name="src"/> with its bloom into <paramref name="dst"/>.</summary>
        public void Apply(RenderTexture src, RenderTexture dst)
        {
            if (mat == null)
            {
                var s = Resources.Load<Shader>("Shaders/SomnolithBloom");
                if (s == null) { Graphics.Blit(src, dst); return; }
                mat = new Material(s) { hideFlags = HideFlags.DontSave };
            }
            mat.SetFloat("_Threshold", Threshold);
            mat.SetFloat("_Intensity", Intensity);
            int w = src.width / 2, h = src.height / 2;
            var fmt = src.format;
            var cur = chain[0] = RenderTexture.GetTemporary(w, h, 0, fmt);
            Graphics.Blit(src, cur, mat, 0);
            int n = 1;
            for (; n < Steps; n++)
            {
                w /= 2; h /= 2;
                if (w < 2 || h < 2) break;
                chain[n] = RenderTexture.GetTemporary(w, h, 0, fmt);
                Graphics.Blit(cur, chain[n], mat, 1);
                cur = chain[n];
            }
            for (int i = n - 2; i >= 0; i--)
            {
                Graphics.Blit(cur, chain[i], mat, 2);
                cur = chain[i];
            }
            mat.SetTexture("_BloomTex", cur);
            Graphics.Blit(src, dst, mat, 3);
            for (int i = 0; i < n; i++) { RenderTexture.ReleaseTemporary(chain[i]); chain[i] = null; }
        }
    }
}
