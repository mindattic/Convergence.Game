using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T681/GG-T2430: the Moon as a real 3D body, a stage layer like the Somnolith and the same object in every backdrop
    /// (LivingBackdrop places it from sky.json's one Moon entry). It shares the Somnolith's render path
    /// (<see cref="SomnolithRig"/>): the same PBR shader with a faint mana-blue rim, the same key light direction (one sun
    /// for both bodies), an off-screen camera into a transparent texture, and the bloom pass at zero intensity, which only
    /// un-premultiplies the edges for UI Toolkit.
    /// It is not Earth's moon (owner, 2026-12-04): no maria, craters or ray systems. Its own design, built in code from a
    /// fixed seed (docs/SOMNOLITH_VISUAL_SPEC.md, "The Moon"): a pale pearl sphere broken into tilted crystal plates whose
    /// seams glow faint mana blue, one long fracture (the rift) across its face, and a thin tilted ring of Somnolith-rock
    /// shards orbiting it. It turns slowly on a tilted axis and its ring turns slower still; Reduce Motion holds both still.
    /// Model hook: when Resources/Moon/moon-model exists (with moon-00 / moon-metallic-00 / moon-normal-00 maps, the same
    /// layout as Somnolith/somnolith-satellite-*), that model replaces the procedural sphere with no code change.
    /// </summary>
    public sealed class MoonRig : MonoBehaviour
    {
        public const int Layer = 29; // SomnolithRig owns 30, VfxPrefabLayer 31
        /// <summary>The share of the frame's height the Moon's diameter fills (the layer sizes itself by this); the rest of
        /// the frame holds the shard ring.</summary>
        public const float FillHeight = 0.48f;
        public const string ModelKey = "Moon/moon-model";
        private const float FovDegrees = 20f, SpinDegreesPerSecond = 0.8f, AxisTilt = 6.7f;
        private const int Seed = 4217, TexSize = 320, MapW = 512, MapH = 256;
        // The plates and their seams (angles in radians on the unit sphere).
        private const int Plates = 26;
        private const float SeamWidth = 0.035f, SeamDepth = 0.012f, PlateTilt = 0.12f, PlateStep = 0.01f;
        // The rift: one fracture along a great-circle arc, widest in its middle.
        private const float RiftArcDegrees = 110f, RiftWidth = 0.09f, RiftDepth = 0.045f;
        // The shard ring (radii in Moon diameters).
        private const int RingShards = 56;
        private const float RingInner = 0.66f, RingOuter = 0.9f, RingThickness = 0.015f, ShardMin = 0.018f, ShardMax = 0.05f;
        private const float RingGlowShare = 0.2f, RingTilt = 14f, RingRoll = 8f, RingDegreesPerSecond = 2.5f, RingGlow = 1.5f;

        private static MoonRig instance;
        private static readonly List<WeakReference<VisualElement>> users = new List<WeakReference<VisualElement>>();

        private Transform body, ring;
        private Camera cam;
        private RenderTexture rt;
        private float t;

        /// <summary>Shows the live Moon as <paramref name="e"/>'s background; false when the shader is missing (callers
        /// fall back to the flat image, if sky.json names one).</summary>
        public static bool Attach(VisualElement e)
        {
            var rig = Ensure();
            if (rig == null) return false;
            e.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(rig.rt));
            users.Add(new WeakReference<VisualElement>(e));
            return true;
        }

        private static MoonRig Ensure()
        {
            if (instance != null) return instance;
            var shader = Resources.Load<Shader>("Shaders/SomnolithSatellite");
            if (shader == null) return null;
            var go = new GameObject("MoonRig") { hideFlags = HideFlags.DontSave };
            if (Application.isPlaying) DontDestroyOnLoad(go);
            go.transform.position = new Vector3(-60000f, 0f, 0f); // apart from the Somnolith rig and the VFX rig
            instance = go.AddComponent<MoonRig>();
            instance.Build(shader);
            return instance;
        }

        private void Build(Shader shader)
        {
            body = new GameObject("Moon") { layer = Layer }.transform;
            body.SetParent(transform, false);
            var model = Resources.Load<GameObject>(ModelKey);
            if (model != null) BuildModel(model, shader);
            else BuildProcedural(shader);

            var shardShader = Resources.Load<Shader>("Shaders/SomnolithShard");
            if (shardShader != null) BuildRing(shardShader);

            float dist = 1f / FillHeight / (2f * Mathf.Tan(FovDegrees * 0.5f * Mathf.Deg2Rad));
            cam = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.transform.localPosition = new Vector3(0f, 0f, -dist);
            cam.fieldOfView = FovDegrees;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = dist + 2f;
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Clear;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            cam.depth = -61;
            rt = new RenderTexture(TexSize, TexSize, 24, RenderTextureFormat.ARGBHalf) { name = "Moon", antiAliasing = 4 };
            rt.Create();
            cam.targetTexture = rt;
            var edge = cam.gameObject.AddComponent<SomnolithBloom>();
            edge.Intensity = 0f;
            cam.enabled = false;

            var key = new GameObject("Light").AddComponent<Light>();
            key.transform.SetParent(transform, false);
            key.type = LightType.Directional;
            key.color = Palette.White;
            key.intensity = 1f;
            key.shadows = LightShadows.None;
            key.cullingMask = 1 << Layer;
            key.transform.rotation = Quaternion.LookRotation(-SomnolithRig.ViewToWorld(SomnolithRig.KeyFrom));
            Pose();
        }

        private static Material BodyMaterial(Shader shader, Texture albedo, Texture gloss, Texture normal, float bump)
        {
            var mat = new Material(shader);
            if (albedo != null) mat.SetTexture("_MainTex", albedo);
            if (gloss != null) mat.SetTexture("_MetallicGlossMap", gloss);
            if (normal != null) mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", bump);
            // A faint version of the Somnolith's mana-blue rim: kin to it, far quieter.
            mat.SetColor("_RimColor", SomnolithRig.ManaBlue);
            mat.SetFloat("_RimPower", 4f);
            mat.SetFloat("_RimIntensity", 0.6f);
            return mat;
        }

        private void BuildProcedural(Shader shader)
        {
            BuildMaps(out var albedo, out var normal);
            var gloss = new Texture2D(1, 1, TextureFormat.RGBA32, false, true);
            gloss.SetPixel(0, 0, Palette.Black.WithA(0.35f)); // crystal plates: not metallic, a soft sheen
            gloss.Apply();
            body.gameObject.AddComponent<MeshFilter>().sharedMesh = Sphere(64, 32);
            var r = body.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = BodyMaterial(shader, albedo, gloss, normal, 0.8f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>The model hook: the owner's model in place of the sphere, scaled so its longest edge is one Moon diameter
        /// and centred on the body, with its own maps (each optional).</summary>
        private void BuildModel(GameObject model, Shader shader)
        {
            var inst = Instantiate(model, body, false);
            var mat = BodyMaterial(shader, Resources.Load<Texture2D>("Moon/moon-00"),
                Resources.Load<Texture2D>("Moon/moon-metallic-00"), Resources.Load<Texture2D>("Moon/moon-normal-00"), 1f);
            var rs = inst.GetComponentsInChildren<Renderer>();
            foreach (var r in rs)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            foreach (var tr in inst.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = Layer;
            if (rs.Length == 0) return;
            Bounds Box()
            {
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                return b;
            }
            var box = Box();
            float longest = Mathf.Max(box.size.x, Mathf.Max(box.size.y, box.size.z));
            inst.transform.localScale *= 1f / Mathf.Max(1e-5f, longest);
            box = Box();
            inst.transform.position -= box.center - body.position;
        }

        /// <summary>The shard ring: one mesh of small flat-shaded rocks in a tilted annulus, a share of them flagged to glow
        /// mana blue (vertex colour red, read by the Somnolith's shard shader).</summary>
        private void BuildRing(Shader shardShader)
        {
            var mat = new Material(shardShader);
            mat.SetColor("_Color", SomnolithRig.RockColor);
            mat.SetColor("_EmissionColor", SomnolithRig.ManaBlue * RingGlow);
            mat.SetVector("_KeyDir", SomnolithRig.ViewToWorld(SomnolithRig.KeyFrom));
            mat.SetColor("_KeyColor", Palette.White);
            mat.SetColor("_RimLightColor", Palette.Clear);
            mat.SetFloat("_EdgeFade", 0f); // the ring sits inside the frame

            ring = new GameObject("Ring") { layer = Layer }.transform;
            ring.SetParent(transform, false);
            ring.gameObject.AddComponent<MeshFilter>().sharedMesh = RingMesh();
            var r = ring.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private void Pose()
        {
            body.localRotation = Quaternion.Euler(0f, 0f, AxisTilt) * Quaternion.Euler(0f, -SpinDegreesPerSecond * t, 0f);
            if (ring != null)
                ring.localRotation = Quaternion.Euler(-RingTilt, 0f, RingRoll) * Quaternion.Euler(0f, -RingDegreesPerSecond * t, 0f);
        }

        public void Advance(float dt)
        {
            t += dt;
            Pose();
        }

        /// <summary>Renders one frame now (the screenshot tool; at runtime the camera renders itself).</summary>
        public static RenderTexture RenderNow(float seconds, Color background)
        {
            var rig = Ensure();
            if (rig == null) return null;
            rig.Advance(seconds);
            rig.cam.backgroundColor = background;
            rig.cam.Render();
            rig.cam.backgroundColor = Palette.Clear;
            return rig.rt;
        }

        private void Update()
        {
            bool shown = false;
            for (int i = users.Count - 1; i >= 0; i--)
            {
                if (!users[i].TryGetTarget(out var e)) { users.RemoveAt(i); continue; }
                if (e.panel != null) shown = true;
            }
            cam.enabled = shown;
            if (!shown) return;
            var app = GameApp.I;
            if (app != null && app.Settings != null && app.Settings.ReduceMotion) return;
            Advance(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (rt != null) rt.Release();
        }

        /// <summary>Equirectangular direction for a texel or vertex: u = longitude 0-1, v = latitude 0 (south) to 1.</summary>
        private static Vector3 Dir(float u, float v)
        {
            float lon = u * 2f * Mathf.PI, lat = (v - 0.5f) * Mathf.PI;
            return new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
        }

        /// <summary>A UV sphere of diameter 1 whose UVs match <see cref="Dir"/>, wound so its faces point outward.</summary>
        private static Mesh Sphere(int segs, int rings)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            for (int j = 0; j <= rings; j++)
                for (int i = 0; i <= segs; i++)
                {
                    float u = (float)i / segs, v = (float)j / rings;
                    verts.Add(Dir(u, v) * 0.5f);
                    uvs.Add(new Vector2(u, v));
                }
            var tris = new List<int>();
            void Tri(int a, int b, int c)
            {
                var n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                if (n.sqrMagnitude < 1e-12f) return; // the pole rows' degenerate halves
                if (Vector3.Dot(n, verts[a] + verts[b] + verts[c]) > 0f) { tris.Add(a); tris.Add(b); tris.Add(c); }
                else { tris.Add(a); tris.Add(c); tris.Add(b); }
            }
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < segs; i++)
                {
                    int a = j * (segs + 1) + i, b = a + 1, c = a + segs + 1, d = c + 1;
                    Tri(a, b, d);
                    Tri(a, d, c);
                }
            var m = new Mesh { name = "moon" };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>The ring's rocks: jittered icosahedra (flat-shaded, one vertex per face corner) scattered round an
        /// annulus in the ring's local XZ plane; vertex colour red 1 (white) flags a glowing rock, as in SomnolithRig.</summary>
        private static Mesh RingMesh()
        {
            var rnd = new System.Random(Seed + 1);
            float Rand(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            float p = (1f + Mathf.Sqrt(5f)) / 2f;
            var ico = new[]
            {
                new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0),
                new Vector3(0, -1, p), new Vector3(0, 1, p), new Vector3(0, -1, -p), new Vector3(0, 1, -p),
                new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1),
            };
            int[] f =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            var pts = new Vector3[ico.Length];
            for (int k = 0; k < RingShards; k++)
            {
                float ang = (k + Rand(-0.35f, 0.35f)) / RingShards * 2f * Mathf.PI;
                // Two draws averaged lean the rocks toward the ring's middle, so its edges thin out.
                float rad = Mathf.Lerp(RingInner, RingOuter, (Rand(0f, 1f) + Rand(0f, 1f)) * 0.5f);
                var at = new Vector3(Mathf.Cos(ang) * rad, Rand(-RingThickness, RingThickness), Mathf.Sin(ang) * rad);
                float size = Mathf.Lerp(ShardMin, ShardMax, Mathf.Pow(Rand(0f, 1f), 2f)); // many small, a few larger
                var squash = new Vector3(1f, Rand(0.5f, 1f), Rand(0.6f, 1f));
                var turn = Quaternion.Euler(Rand(0f, 360f), Rand(0f, 360f), Rand(0f, 360f));
                for (int i = 0; i < ico.Length; i++)
                    pts[i] = at + turn * Vector3.Scale(ico[i].normalized * 0.5f * size * Rand(0.75f, 1.15f), squash);
                var flag = Rand(0f, 1f) < RingGlowShare ? Palette.White : Palette.Black;
                for (int i = 0; i < f.Length; i++)
                {
                    tris.Add(verts.Count);
                    verts.Add(pts[f[i]]);
                    cols.Add(flag);
                }
            }
            var m = new Mesh { name = "moon-ring" };
            m.SetVertices(verts);
            m.SetColors(cols);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Height, albedo and vein glow on the equirectangular grid, then the normal map from the height's slopes.
        /// The surface is a spherical Voronoi of tilted plates (each its own shade and a small step up or down), grooved
        /// seams between them lit mana blue, and the rift: a deep jagged fracture along a great-circle arc.</summary>
        private static void BuildMaps(out Texture2D albedo, out Texture2D normal)
        {
            var rnd = new System.Random(Seed);
            float Rand(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

            // Plate centres: a jittered Fibonacci sphere, so the plates are about the same size everywhere.
            var centres = new Vector3[Plates];
            var tilts = new Vector3[Plates];
            var tones = new float[Plates];
            var steps = new float[Plates];
            float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
            for (int k = 0; k < Plates; k++)
            {
                float y = 1f - 2f * (k + 0.5f) / Plates, s = Mathf.Sqrt(1f - y * y), turn = golden * k;
                var c = new Vector3(s * Mathf.Cos(turn), y, s * Mathf.Sin(turn)) + new Vector3(Rand(-0.2f, 0.2f), Rand(-0.2f, 0.2f), Rand(-0.2f, 0.2f));
                centres[k] = c.normalized;
                var tangent = Vector3.Cross(centres[k], new Vector3(Rand(-1f, 1f), Rand(-1f, 1f), Rand(-1f, 1f))).normalized;
                tilts[k] = tangent * Rand(0.3f, 1f) * PlateTilt;
                tones[k] = Rand(0f, 1f);
                steps[k] = Rand(-PlateStep, PlateStep);
            }
            // The rift's great circle (normal riftN), its arc measured from riftA toward riftB.
            var riftN = new Vector3(0.35f, 0.9f, -0.25f).normalized;
            var riftA = Vector3.Cross(riftN, Vector3.forward).normalized;
            var riftB = Vector3.Cross(riftN, riftA);
            float halfArc = RiftArcDegrees * 0.5f * Mathf.Deg2Rad;

            var height = new float[MapW * MapH];
            var tone = new float[MapW * MapH];
            var vein = new float[MapW * MapH];
            for (int j = 0; j < MapH; j++)
                for (int i = 0; i < MapW; i++)
                {
                    int idx = j * MapW + i;
                    var d = Dir((i + 0.5f) / MapW, (j + 0.5f) / MapH);
                    float best = -2f, second = -2f;
                    int near = 0;
                    for (int k = 0; k < Plates; k++)
                    {
                        float dot = Vector3.Dot(d, centres[k]);
                        if (dot > best) { second = best; best = dot; near = k; }
                        else if (dot > second) second = dot;
                    }
                    // Half the gap between the two nearest centres' angles: about the angle to the seam.
                    float seam = 0.5f * (Mathf.Acos(Mathf.Clamp(second, -1f, 1f)) - Mathf.Acos(Mathf.Clamp(best, -1f, 1f)));
                    float h = steps[near] + Vector3.Dot(d - centres[near], tilts[near]);
                    float glow = 0f;
                    if (seam < SeamWidth)
                    {
                        float x = 1f - seam / SeamWidth;
                        h -= SeamDepth * x * x;
                        glow = x * x;
                    }
                    // The rift: angle off its great circle, jagged by two sines along it, tapering to nothing at its ends.
                    float along = Mathf.Atan2(Vector3.Dot(d, riftB), Vector3.Dot(d, riftA));
                    if (Mathf.Abs(along) < halfArc)
                    {
                        float off = Mathf.Asin(Mathf.Clamp(Vector3.Dot(d, riftN), -1f, 1f))
                            + 0.025f * Mathf.Sin(along * 9f) + 0.012f * Mathf.Sin(along * 23f + 1.3f);
                        float width = RiftWidth * Mathf.Sin(Mathf.PI * (along / halfArc * 0.5f + 0.5f));
                        float r = width > 1e-4f ? Mathf.Abs(off) / width : 2f;
                        if (r < 1f)
                        {
                            h -= RiftDepth * (1f - r * r);
                            glow = Mathf.Max(glow, 1f - r);
                        }
                    }
                    height[idx] = h;
                    tone[idx] = tones[near];
                    vein[idx] = glow;
                }

            albedo = new Texture2D(MapW, MapH, TextureFormat.RGB24, true, false) { name = "moon-albedo", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp };
            normal = new Texture2D(MapW, MapH, TextureFormat.RGBA32, true, true) { name = "moon-normal", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp };
            var a = new Color32[MapW * MapH];
            var n = new Color32[MapW * MapH];
            // Central differences span two texels of 2π/MapW radians.
            const float slope = MapW / (4f * Mathf.PI);
            for (int j = 0; j < MapH; j++)
            {
                float lonScale = Mathf.Max(0.15f, Mathf.Cos(((j + 0.5f) / MapH - 0.5f) * Mathf.PI)); // texels shrink toward the poles
                for (int i = 0; i < MapW; i++)
                {
                    int idx = j * MapW + i;
                    float grain = (Hash(i, j) - 0.5f) * 0.06f;
                    var plate = Color.Lerp(Palette.Scene.MoonPlate, Palette.Scene.MoonPearl, 0.45f + 0.55f * tone[idx]) * (1f + grain);
                    a[idx] = Color.Lerp(plate, Palette.Scene.MoonVein, 0.85f * vein[idx]).WithA(1f);
                    float hl = height[j * MapW + (i + MapW - 1) % MapW], hr = height[j * MapW + (i + 1) % MapW];
                    float hd = height[Mathf.Max(0, j - 1) * MapW + i], hu = height[Mathf.Min(MapH - 1, j + 1) * MapW + i];
                    var v = new Vector3(-(hr - hl) * slope / lonScale, -(hu - hd) * slope, 1f).normalized;
                    n[idx] = (Color)new Vector4(v.x * 0.5f + 0.5f, v.y * 0.5f + 0.5f, v.z * 0.5f + 0.5f, 1f);
                }
            }
            albedo.SetPixels32(a);
            albedo.Apply(true, true);
            normal.SetPixels32(n);
            normal.Apply(true, true);
        }

        private static float Hash(int x, int y)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + Seed);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
        }
    }
}
