using System;
using System.Collections.Generic;
using Convergence.App.Dev;
using UnityEngine;

namespace Convergence.App
{
    /// <summary>
    /// GG-T3690 (docs/FEEL_LAB.md "Prop Lab"): the cast cinematic's low-poly props, built in code (no imported models). Owner
    /// 2026-12-19: "simple low poly models for daggers and shurikens and clouds and stuff like that to augment the effect of
    /// the ability". Each prop is one flat-shaded mesh of about 12 to 250 triangles, centred on its bounds, its longest side
    /// <see cref="Size"/> board tiles long (a tile is 1 unit). A blade or shaft points up +Y and a flat prop faces -Z. Vertex
    /// colours carry the prop's own light and dark parts (a darker grip, a brighter core); the tint comes from the material
    /// (<see cref="NewMaterial"/>, Resources/Shaders/CastProp.shader). Run one with <see cref="PropMotion"/>.
    /// </summary>
    public static class CastProps
    {
        public const string ScaleDial = "prop.scale", RimDial = "prop.rim";
        /// <summary>Scale on every prop's size (dial <c>prop.scale</c>).</summary>
        public const float PropScale = 1f;
        /// <summary>Strength of the prop shader's fresnel rim (dial <c>prop.rim</c>).</summary>
        public const float RimStrength = 1f;

        public static float Scale => Mathf.Max(0.05f, FeelDials.Get(ScaleDial, PropScale));
        public static float Rim => Mathf.Max(0f, FeelDials.Get(RimDial, RimStrength));

        private const float Dark = 0.5f, Mid = 0.8f, Lit = 1f;

        private static readonly (string id, float size, Action<PropMesh> build)[] table =
        {
            ("dagger", 0.6f, Dagger),
            ("sword", 0.95f, Sword),
            ("shuriken", 0.45f, Shuriken),
            ("arrow", 0.9f, Arrow),
            ("axe", 0.85f, Axe),
            ("hammer", 0.85f, Hammer),
            ("spear", 1.1f, Spear),
            ("cloud", 0.9f, Cloud),
            ("flame", 0.6f, Flame),
            ("bolt", 0.8f, Bolt),
            ("ice", 0.7f, Ice),
            ("rock", 0.5f, Rock),
            ("leaf", 0.5f, Leaf),
            ("droplet", 0.4f, Droplet),
            ("wave", 0.9f, Wave),
            ("orb", 0.45f, Orb),
            ("shield", 0.6f, Shield),
            ("potion", 0.45f, Potion),
            ("star", 0.45f, Star),
            ("sparkle", 0.4f, Sparkle),
            ("skull", 0.45f, Skull),
            ("feather", 0.6f, Feather),
            ("note", 0.5f, Note),
            ("chain", 0.55f, Chain),
            ("gear", 0.5f, Gear),
            ("fist", 0.55f, Fist),
            ("boot", 0.6f, Boot),
            ("claw", 0.6f, Claw),
            ("bomb", 0.55f, Bomb),
            ("net", 0.9f, Net),
            ("trap", 0.7f, Trap),
            ("parcel", 0.55f, Parcel),
            ("coin", 0.4f, Coin),
            ("crystal", 0.8f, Crystal),
            ("thorn", 0.85f, Thorn),
            ("lantern", 0.6f, Lantern),
            ("bell", 0.5f, Bell),
            ("heart", 0.5f, Heart),
            ("eye", 0.6f, Eye),
            ("hook", 0.65f, Hook),
            ("scythe", 1.05f, Scythe),
            ("banner", 0.95f, Banner),
            ("mask", 0.55f, Mask),
            ("hourglass", 0.55f, Hourglass),
            ("bullet", 0.45f, Bullet),
            ("snowflake", 0.55f, Snowflake),
            ("book", 0.65f, Book),
            ("wing", 0.85f, Wing),
            ("paw", 0.5f, Paw),
            ("card", 0.55f, Card),
        };

        private static readonly Dictionary<string, int> index = BuildIndex();
        private static readonly Dictionary<string, Mesh> shared = new Dictionary<string, Mesh>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> warned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Every prop id, in the Prop Lab's grid order.</summary>
        public static readonly IReadOnlyList<string> Ids = Array.ConvertAll(table, t => t.id);

        public static bool Has(string id) => id != null && index.ContainsKey(id.Trim());

        /// <summary>The prop's longest side in board tiles, before <see cref="Scale"/>; 0 for an unknown id.</summary>
        public static float Size(string id) => Has(id) ? table[index[id.Trim()]].size : 0f;

        /// <summary>A new mesh of the prop (the caller owns it), or null for an unknown id.</summary>
        public static Mesh Build(string id)
        {
            if (!Has(id))
            {
                if (warned.Add(id ?? "")) Debug.LogWarning($"[CastProps] no prop '{id}' (one of {string.Join(", ", Ids)})");
                return null;
            }
            var row = table[index[id.Trim()]];
            var m = new PropMesh();
            row.build(m);
            return m.ToMesh("Prop " + row.id, row.size);
        }

        /// <summary>The prop's mesh, built once and kept (never destroy it); null for an unknown id.</summary>
        public static Mesh Shared(string id)
        {
            if (id != null && shared.TryGetValue(id.Trim(), out var mesh) && mesh != null) return mesh;
            mesh = Build(id);
            if (mesh == null) return null;
            mesh.hideFlags = HideFlags.DontSave;
            shared[id.Trim()] = mesh;
            return mesh;
        }

        /// <summary>A new prop material in <paramref name="tint"/> (Resources/Shaders/CastProp); the caller destroys it.</summary>
        public static Material NewMaterial(Color tint)
        {
            var shader = Resources.Load<Shader>("Shaders/CastProp");
            var mat = new Material(shader != null ? shader : Shader.Find("Hidden/InternalErrorShader")) { name = "CastProp" };
            mat.SetColor("_Tint", tint);
            mat.SetFloat("_Rim", Rim);
            return mat;
        }

        /// <summary>A prop object under <paramref name="parent"/> on <paramref name="layer"/>, <paramref name="tile"/> units to a
        /// board tile (times <see cref="Scale"/>), drawn with <paramref name="material"/>; null for an unknown id.</summary>
        public static GameObject Spawn(string id, Transform parent, Material material, int layer, float tile = 1f)
        {
            var mesh = Shared(id);
            if (mesh == null) return null;
            var go = new GameObject("Prop " + id.Trim()) { layer = layer };
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * (tile * Scale);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rend = go.AddComponent<MeshRenderer>();
            rend.sharedMaterial = material;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return go;
        }

        private static Dictionary<string, int> BuildIndex()
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < table.Length; i++) d[table[i].id] = i;
            return d;
        }

        private static Matrix4x4 M(float x, float y, float z, float rx = 0f, float ry = 0f, float rz = 0f, float sx = 1f, float sy = 1f, float sz = 1f) =>
            Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(rx, ry, rz), new Vector3(sx, sy, sz));

        private static Vector2[] V(params float[] xy)
        {
            var p = new Vector2[xy.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(xy[2 * i], xy[2 * i + 1]);
            return p;
        }

        /// <summary>A star outline: <paramref name="points"/> tips at radius 1 and notches at <paramref name="inner"/>, the
        /// notches turned <paramref name="twist"/> degrees (a pinwheel).</summary>
        private static Vector2[] StarOutline(int points, float inner, float twist = 0f, float start = 90f)
        {
            var p = new Vector2[points * 2];
            for (int i = 0; i < p.Length; i++)
            {
                float r = i % 2 == 0 ? 1f : inner;
                float a = (start + i * 180f / points + (i % 2 == 1 ? twist : 0f)) * Mathf.Deg2Rad;
                p[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }
            return p;
        }

        private static Vector2[] Sphere(int rings, float r = 1f)
        {
            var p = new Vector2[rings + 1];
            for (int i = 0; i <= rings; i++)
            {
                float a = Mathf.PI * i / rings;
                p[i] = new Vector2(i == 0 || i == rings ? 0f : Mathf.Sin(a) * r, -Mathf.Cos(a) * r);
            }
            return p;
        }

        private static void Blade(PropMesh m, float length, float width, float guard)
        {
            m.Shade = Lit;
            m.Lathe(V(width, 0f, width * 0.85f, length * 0.78f, 0f, length), 4, M(0f, 0f, 0f, 0f, 45f, 0f, 1f, 1f, 0.28f));
            m.Shade = Mid;
            m.Box(new Vector3(guard, 0.05f, 0.08f), M(0f, 0f, 0f));
            m.Shade = Dark;
            m.Lathe(V(0.035f, -length * 0.32f, 0.035f, 0f), 5, M(0f, 0f, 0f));
            m.Shade = Mid;
            m.Lathe(Sphere(3, 0.05f), 4, M(0f, -length * 0.32f - 0.03f, 0f));
        }

        private static void Dagger(PropMesh m) => Blade(m, 0.62f, 0.09f, 0.3f);

        private static void Sword(PropMesh m) => Blade(m, 1.15f, 0.1f, 0.45f);

        private static void Shuriken(PropMesh m)
        {
            m.Shade = Lit;
            m.Prism(StarOutline(4, 0.3f, 22f), 0.06f, M(0f, 0f, 0f), 0.07f);
            m.Shade = Dark;
            m.Lathe(V(0f, -0.05f, 0.14f, -0.05f, 0.14f, 0.05f, 0f, 0.05f), 6, M(0f, 0f, 0f, 90f, 0f, 0f));
        }

        private static void Arrow(PropMesh m)
        {
            m.Shade = Mid;
            m.Lathe(V(0.022f, -0.5f, 0.022f, 0.38f), 4, M(0f, 0f, 0f));
            m.Shade = Lit;
            m.Lathe(V(0f, 0.36f, 0.07f, 0.4f, 0f, 0.56f), 4, M(0f, 0f, 0f, 0f, 45f, 0f, 1f, 1f, 0.4f));
            m.Shade = Lit;
            var fin = V(0f, 0f, 0.1f, -0.04f, 0.1f, 0.12f, 0f, 0.2f);
            m.Prism(fin, 0.01f, M(0f, -0.5f, 0f));
            m.Prism(fin, 0.01f, M(0f, -0.5f, 0f, 0f, 120f, 0f));
            m.Prism(fin, 0.01f, M(0f, -0.5f, 0f, 0f, 240f, 0f));
        }

        private static void Axe(PropMesh m)
        {
            m.Shade = Dark;
            m.Lathe(V(0.035f, -0.55f, 0.03f, 0.3f), 5, M(0f, 0f, 0f));
            m.Shade = Lit;
            m.Prism(V(-0.03f, 0.08f, 0.3f, 0.3f, 0.38f, 0.02f, 0.3f, -0.26f, -0.03f, -0.08f), 0.05f, M(0f, 0.18f, 0f), 0.03f);
            m.Shade = Mid;
            m.Prism(V(-0.04f, 0.06f, -0.04f, -0.06f, -0.2f, 0f), 0.06f, M(0f, 0.18f, 0f));
        }

        private static void Hammer(PropMesh m)
        {
            m.Shade = Dark;
            m.Lathe(V(0.035f, -0.55f, 0.03f, 0.2f), 5, M(0f, 0f, 0f));
            m.Shade = Lit;
            m.Box(new Vector3(0.5f, 0.24f, 0.24f), M(0f, 0.3f, 0f));
            m.Shade = Mid;
            m.Box(new Vector3(0.06f, 0.28f, 0.28f), M(-0.17f, 0.3f, 0f));
            m.Box(new Vector3(0.06f, 0.28f, 0.28f), M(0.17f, 0.3f, 0f));
        }

        private static void Spear(PropMesh m)
        {
            m.Shade = Dark;
            m.Lathe(V(0.025f, -0.7f, 0.025f, 0.32f), 5, M(0f, 0f, 0f));
            m.Shade = Lit;
            m.Lathe(V(0f, 0.3f, 0.08f, 0.42f, 0f, 0.7f), 4, M(0f, 0f, 0f, 0f, 45f, 0f, 1f, 1f, 0.3f));
            m.Shade = Mid;
            m.Lathe(V(0.045f, 0.28f, 0.045f, 0.33f), 6, M(0f, 0f, 0f));
        }

        private static void Cloud(PropMesh m)
        {
            m.Shade = Lit;
            m.Lathe(Sphere(4, 0.32f), 6, M(-0.5f, -0.04f, 0f, 0f, 0f, 0f, 1f, 0.85f, 0.75f));
            m.Lathe(Sphere(4, 0.42f), 6, M(-0.12f, 0.14f, 0f, 0f, 30f, 0f, 1f, 0.9f, 0.8f));
            m.Lathe(Sphere(4, 0.38f), 6, M(0.28f, 0.1f, 0.02f, 0f, 10f, 0f, 1f, 0.9f, 0.75f));
            m.Lathe(Sphere(4, 0.28f), 6, M(0.6f, -0.06f, 0f, 0f, 20f, 0f, 1f, 0.85f, 0.7f));
            m.Shade = Mid;
            m.Lathe(Sphere(4, 0.34f), 6, M(0.05f, -0.14f, 0.05f, 0f, 0f, 0f, 1.6f, 0.6f, 0.75f));
        }

        private static void Flame(PropMesh m)
        {
            m.Shade = Mid;
            m.Lathe(V(0f, 0f, 0.22f, 0.06f, 0.28f, 0.22f, 0.2f, 0.45f, 0.1f, 0.68f, 0f, 1f), 6, M(0f, 0f, 0f), 0.05f, 11);
            m.Shade = Lit;
            m.Lathe(V(0f, 0.02f, 0.13f, 0.1f, 0.12f, 0.32f, 0f, 0.62f), 5, M(0.02f, 0f, -0.12f));
            m.Shade = Mid;
            m.Lathe(V(0f, 0f, 0.09f, 0.08f, 0.06f, 0.25f, 0f, 0.5f), 5, M(0.22f, 0.02f, 0f, 0f, 0f, -18f));
        }

        private static void Bolt(PropMesh m)
        {
            m.Shade = Lit;
            m.Prism(V(0.05f, 1f, 0.45f, 1f, 0.14f, 0.45f, 0.4f, 0.45f, -0.25f, -0.6f, 0f, 0.05f, -0.25f, 0.05f), 0.12f, M(0f, 0f, 0f));
        }

        private static void Ice(PropMesh m)
        {
            var crystal = V(0f, 0f, 0.12f, 0.05f, 0.12f, 0.6f, 0f, 0.82f);
            m.Shade = Lit;
            m.Lathe(crystal, 6, M(0f, 0f, 0f));
            m.Shade = Mid;
            m.Lathe(crystal, 6, M(0.1f, 0f, 0.02f, 0f, 15f, -28f, 0.8f, 0.7f, 0.8f));
            m.Lathe(crystal, 6, M(-0.1f, 0f, -0.02f, 0f, 40f, 32f, 0.75f, 0.6f, 0.75f));
        }

        private static void Rock(PropMesh m)
        {
            m.Shade = Mid;
            m.Lathe(Sphere(4, 0.5f), 6, M(0f, 0f, 0f, 0f, 0f, 0f, 1.1f, 0.75f, 1f), 0.12f, 7);
        }

        private static void Leaf(PropMesh m)
        {
            var p = new Vector2[12];
            for (int i = 0; i < p.Length; i++)
            {
                float a = 2f * Mathf.PI * i / p.Length;
                float y = -Mathf.Cos(a) * 0.5f;
                p[i] = new Vector2(Mathf.Sin(a) * 0.22f * Mathf.Pow(Mathf.Sin(Mathf.Acos(-Mathf.Cos(a))), 0.8f), y);
            }
            m.Shade = Lit;
            m.Prism(p, 0.02f, M(0f, 0f, 0f), 0.05f);
            m.Shade = Dark;
            m.Box(new Vector3(0.025f, 0.18f, 0.025f), M(0f, -0.58f, 0f));
        }

        private static void Droplet(PropMesh m)
        {
            m.Shade = Lit;
            m.Lathe(V(0f, 0f, 0.2f, 0.06f, 0.26f, 0.22f, 0.2f, 0.42f, 0.08f, 0.62f, 0f, 0.78f), 7, M(0f, 0f, 0f));
        }

        private static void Wave(PropMesh m)
        {
            m.Shade = Lit;
            m.Prism(V(-1f, 0f, 1f, 0f, 1f, 0.25f, 0.7f, 0.55f, 0.35f, 0.75f, 0.05f, 0.7f, -0.12f, 0.5f, 0.05f, 0.42f, 0.22f, 0.5f,
                0.28f, 0.38f, 0.1f, 0.25f, -0.4f, 0.2f, -1f, 0.12f), 0.3f, M(0f, 0f, 0f));
            m.Shade = Mid;
            m.Prism(V(-0.9f, 0f, 0.9f, 0f, 0.9f, 0.12f, 0.2f, 0.2f, -0.9f, 0.08f), 0.3f, M(0f, 0f, 0.3f));
        }

        private static void Orb(PropMesh m)
        {
            m.Shade = Lit;
            m.Lathe(Sphere(5, 0.32f), 8, M(0f, 0f, 0f));
            m.Shade = Mid;
            m.Torus(0.45f, 0.03f, 10, 3, M(0f, 0f, 0f, 70f, 0f, 15f));
        }

        private static void Shield(PropMesh m)
        {
            m.Shade = Mid;
            m.Prism(V(-0.5f, 0.5f, 0f, 0.55f, 0.5f, 0.5f, 0.5f, 0.05f, 0.32f, -0.35f, 0f, -0.6f, -0.32f, -0.35f, -0.5f, 0.05f), 0.06f,
                M(0f, 0f, 0f), 0.08f);
            m.Shade = Lit;
            m.Lathe(V(0f, 0f, 0.12f, 0f, 0.08f, 0.06f, 0f, 0.08f), 6, M(0f, 0f, -0.08f, -90f, 0f, 0f));
        }

        private static void Potion(PropMesh m)
        {
            m.Shade = Mid;
            m.Lathe(V(0f, 0f, 0.2f, 0f, 0.3f, 0.12f, 0.3f, 0.3f, 0.12f, 0.45f, 0.08f, 0.5f, 0.08f, 0.62f, 0f, 0.62f), 8, M(0f, 0f, 0f));
            m.Shade = Lit;
            m.Lathe(V(0f, 0.01f, 0.25f, 0.06f, 0.26f, 0.24f, 0f, 0.26f), 8, M(0f, 0f, 0f, 0f, 22f, 0f));
            m.Shade = Dark;
            m.Lathe(V(0.06f, 0.6f, 0.07f, 0.72f, 0f, 0.72f), 5, M(0f, 0f, 0f));
        }

        private static void Star(PropMesh m)
        {
            m.Shade = Lit;
            m.Prism(StarOutline(5, 0.42f), 0.08f, M(0f, 0f, 0f), 0.12f);
        }

        private static void Sparkle(PropMesh m)
        {
            m.Shade = Lit;
            m.Prism(StarOutline(4, 0.2f), 0.04f, M(0f, 0f, 0f), 0.1f);
        }

        private static void Skull(PropMesh m)
        {
            m.Shade = Lit;
            m.Lathe(Sphere(5, 0.3f), 7, M(0f, 0.08f, 0f, 0f, 0f, 0f, 1f, 0.95f, 1.05f));
            m.Shade = Mid;
            m.Box(new Vector3(0.32f, 0.14f, 0.26f), M(0f, -0.2f, -0.06f));
            m.Shade = 0.15f;
            m.Box(new Vector3(0.1f, 0.09f, 0.06f), M(-0.1f, 0.03f, -0.27f, 0f, 15f, 0f));
            m.Box(new Vector3(0.1f, 0.09f, 0.06f), M(0.1f, 0.03f, -0.27f, 0f, -15f, 0f));
            m.Prism(V(-0.04f, -0.04f, 0.04f, -0.04f, 0f, 0.04f), 0.04f, M(0f, -0.07f, -0.29f));
        }

        private static void Feather(PropMesh m)
        {
            var p = new Vector2[12];
            for (int i = 0; i < p.Length; i++)
            {
                float a = 2f * Mathf.PI * i / p.Length;
                float w = Mathf.Sin(a) >= 0f ? 0.17f : 0.12f;
                p[i] = new Vector2(Mathf.Sin(a) * w, -Mathf.Cos(a) * 0.5f + Mathf.Sin(a) * 0.04f);
            }
            m.Shade = Lit;
            m.Prism(p, 0.015f, M(0f, 0.05f, 0f, 0f, 0f, -8f), 0.03f);
            m.Shade = Mid;
            m.Lathe(V(0.015f, -0.6f, 0.012f, 0.5f), 4, M(0f, 0f, 0f, 0f, 0f, -8f));
        }

        private static void Note(PropMesh m)
        {
            m.Shade = Lit;
            m.Lathe(Sphere(4, 0.13f), 6, M(-0.08f, -0.35f, 0f, 0f, 0f, 70f, 0.75f, 1.2f, 0.6f));
            m.Shade = Mid;
            m.Box(new Vector3(0.04f, 0.7f, 0.04f), M(0.06f, 0f, 0f));
            m.Shade = Lit;
            m.Prism(V(0f, 0f, 0.04f, 0f, 0.24f, -0.2f, 0.22f, -0.28f, 0f, -0.14f), 0.04f, M(0.04f, 0.35f, 0f));
        }

        private static void Chain(PropMesh m)
        {
            m.Shade = Mid;
            m.Torus(0.18f, 0.04f, 10, 4, M(0f, 0.14f, 0f, 0f, 0f, 0f, 0.75f, 1.2f, 1f));
            m.Shade = Lit;
            m.Torus(0.18f, 0.04f, 10, 4, M(0f, -0.14f, 0f, 0f, 90f, 0f, 0.75f, 1.2f, 1f));
        }

        private static void Gear(PropMesh m)
        {
            const int teeth = 8;
            var p = new Vector2[teeth * 4];
            for (int i = 0; i < teeth; i++)
            {
                float a0 = 2f * Mathf.PI * i / teeth, step = 2f * Mathf.PI / teeth;
                float[] at = { a0, a0 + step * 0.18f, a0 + step * 0.5f, a0 + step * 0.68f };
                float[] r = { 0.38f, 0.5f, 0.5f, 0.38f };
                for (int k = 0; k < 4; k++) p[i * 4 + k] = new Vector2(Mathf.Cos(at[k]) * r[k], Mathf.Sin(at[k]) * r[k]);
            }
            m.Shade = Mid;
            m.Prism(p, 0.12f, M(0f, 0f, 0f), 0f);
            m.Shade = Lit;
            m.Lathe(V(0f, -0.09f, 0.14f, -0.09f, 0.14f, 0.09f, 0f, 0.09f), 6, M(0f, 0f, 0f, 90f, 0f, 0f));
        }

        private static Vector2[] Ellipse(int points, float rx, float ry)
        {
            var p = new Vector2[points];
            for (int i = 0; i < points; i++)
            {
                float a = 2f * Mathf.PI * i / points;
                p[i] = new Vector2(Mathf.Sin(a) * rx, Mathf.Cos(a) * ry);
            }
            return p;
        }

        /// <summary>A heart about 1 wide, its notch at the first point.</summary>
        private static Vector2[] HeartOutline(int points)
        {
            var p = new Vector2[points];
            for (int i = 0; i < points; i++)
            {
                float a = 2f * Mathf.PI * i / points, s = Mathf.Sin(a);
                p[i] = new Vector2(16f * s * s * s, 13f * Mathf.Cos(a) - 5f * Mathf.Cos(2f * a) - 2f * Mathf.Cos(3f * a) - Mathf.Cos(4f * a)) / 32f;
            }
            return p;
        }

        private static void Fist(PropMesh m)
        {
            m.Shade = Dark;
            m.Lathe(V(0f, -0.62f, 0.2f, -0.62f, 0.17f, -0.2f), 6, M(0f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 0.8f));
            m.Box(new Vector3(0.6f, 0.46f, 0.26f), M(0f, 0f, 0.06f));
            m.Shade = Mid;
            for (int i = 0; i < 4; i++)
            {
                float h = i == 1 ? 0.42f : i == 3 ? 0.34f : 0.39f;
                m.Prism(V(-0.065f, 0f, 0.065f, 0f, 0.065f, h - 0.05f, 0.035f, h, -0.035f, h, -0.065f, h - 0.05f), 0.32f, M(-0.24f + i * 0.16f, -0.1f, -0.08f));
            }
            m.Shade = Lit;
            m.Prism(V(-0.24f, -0.07f, 0.16f, -0.08f, 0.23f, 0f, 0.16f, 0.08f, -0.24f, 0.09f), 0.16f, M(-0.1f, -0.08f, -0.29f, 0f, 0f, 12f));
        }

        private static void Boot(PropMesh m)
        {
            m.Shade = Mid;
            m.Prism(V(-0.28f, 0.45f, -0.25f, 0f, -0.3f, -0.36f, 0.52f, -0.36f, 0.52f, -0.22f, 0.4f, -0.1f, 0.14f, -0.02f, 0.1f, 0.45f), 0.3f, M(0f, 0f, 0f));
            m.Shade = Lit;
            m.Box(new Vector3(0.46f, 0.14f, 0.36f), M(-0.09f, 0.46f, 0f));
            m.Box(new Vector3(0.44f, 0.06f, 0.33f), M(-0.07f, 0.02f, 0f));
            m.Shade = Dark;
            m.Prism(V(-0.33f, -0.36f, -0.33f, -0.52f, -0.08f, -0.52f, -0.04f, -0.44f, 0.56f, -0.44f, 0.56f, -0.36f), 0.35f, M(0f, 0f, 0f));
        }

        private static void Claw(PropMesh m)
        {
            for (int i = 0; i < 3; i++)
            {
                var at = M(-0.27f + i * 0.25f, i == 1 ? 0.05f : 0f, 0f, 0f, 0f, 10f - i * 10f);
                m.Shade = Lit;
                m.Tube(new[] { new Vector3(0f, -0.3f, 0f), new Vector3(-0.05f, -0.02f, 0f), new Vector3(-0.02f, 0.24f, 0f), new Vector3(0.09f, 0.46f, 0f), new Vector3(0.28f, 0.62f, 0f) },
                    new[] { 0.1f, 0.105f, 0.085f, 0.055f, 0f }, 5, at);
                m.Shade = Dark;
                m.Lathe(Sphere(3, 0.15f), 6, at * M(0f, -0.32f, 0f));
            }
        }

        private static void Bomb(PropMesh m)
        {
            m.Shade = Dark;
            m.Lathe(Sphere(6, 0.4f), 9, M(0f, 0f, 0f));
            m.Shade = Mid;
            m.Lathe(V(0.13f, 0.34f, 0.13f, 0.48f, 0f, 0.48f), 7, M(0f, 0f, 0f, 0f, 0f, -25f));
            m.Shade = Lit;
            m.Tube(new[] { new Vector3(0.2f, 0.43f, 0f), new Vector3(0.27f, 0.56f, 0f), new Vector3(0.38f, 0.6f, 0f), new Vector3(0.47f, 0.54f, 0f) },
                new[] { 0.03f, 0.03f, 0.03f, 0.03f }, 4, M(0f, 0f, 0f));
            m.Prism(StarOutline(5, 0.4f), 0.04f, M(0.5f, 0.52f, 0f, 0f, 0f, 0f, 0.14f, 0.14f, 1f), 0.04f);
        }

        private static void Net(PropMesh m)
        {
            const int strands = 5;
            // A square web pinned at its corners: the sides bow in and the middle sags back.
            Vector3 Knot(int i, int j)
            {
                float x = 2f * i / (strands - 1) - 1f, y = 2f * j / (strands - 1) - 1f;
                float bow = 0.2f;
                return new Vector3(x * (1f - bow * (1f - y * y)), y * (1f - bow * (1f - x * x)), 0.45f * (1f - x * x) * (1f - y * y)) * 0.5f;
            }
            var thick = new float[strands];
            for (int i = 0; i < strands; i++)
            {
                bool rim = i == 0 || i == strands - 1;
                for (int k = 0; k < strands; k++) thick[k] = rim ? 0.024f : 0.016f;
                Vector3[] across = new Vector3[strands], up = new Vector3[strands];
                for (int j = 0; j < strands; j++)
                {
                    across[j] = Knot(j, i);
                    up[j] = Knot(i, j);
                }
                m.Shade = rim ? Lit : Mid;
                m.Tube(across, thick, 3, M(0f, 0f, 0f));
                m.Tube(up, thick, 3, M(0f, 0f, 0f));
            }
        }

        private static void Trap(PropMesh m)
        {
            // One jaw: an arc from the hinge at the bottom up the right side, its inner edge cut into teeth.
            const int teeth = 5;
            var jaw = new List<Vector2>();
            Vector2 At(float t, float r)
            {
                float a = Mathf.Lerp(-82f, 58f, t) * Mathf.Deg2Rad;
                return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }
            for (int i = 0; i <= 6; i++) jaw.Add(At(i / 6f, 0.5f));
            for (int i = teeth; i > 0; i--)
            {
                jaw.Add(At((float)i / teeth, 0.4f));
                jaw.Add(At((i - 0.5f) / teeth, 0.2f));
            }
            jaw.Add(At(0f, 0.4f));
            m.Shade = Lit;
            m.Prism(jaw, 0.1f, M(0.04f, 0f, 0f));
            m.Prism(jaw, 0.1f, M(-0.04f, 0f, 0f, 0f, 180f, 0f));
            m.Shade = Dark;
            m.Box(new Vector3(0.6f, 0.1f, 0.26f), M(0f, -0.52f, 0f));
            m.Shade = Mid;
            m.Lathe(V(0.16f, -0.47f, 0.1f, -0.36f, 0f, -0.36f), 6, M(0f, 0f, 0f));
        }

        private static void Parcel(PropMesh m)
        {
            m.Shade = Mid;
            m.Box(new Vector3(0.8f, 0.58f, 0.56f), M(0f, 0f, 0f));
            m.Shade = Dark;
            m.Box(new Vector3(0.09f, 0.62f, 0.6f), M(0f, 0f, 0f));
            m.Box(new Vector3(0.84f, 0.09f, 0.6f), M(0f, 0f, 0f));
            m.Shade = Lit;
            var loop = V(0f, 0f, 0.1f, 0.13f, 0.24f, 0.16f, 0.27f, 0.06f, 0.16f, 0f);
            m.Prism(loop, 0.07f, M(0f, 0.3f, 0f));
            m.Prism(loop, 0.07f, M(0f, 0.3f, 0f, 0f, 180f, 0f));
        }

        private static void Coin(PropMesh m)
        {
            m.Shade = Mid;
            m.Lathe(V(0f, -0.04f, 0.46f, -0.04f, 0.46f, 0.04f, 0f, 0.04f), 14, M(0f, 0f, 0f, 90f, 0f, 0f));
            m.Shade = Lit;
            m.Torus(0.45f, 0.06f, 14, 4, M(0f, 0f, 0f));
            m.Shade = Dark;
            m.Prism(V(0f, 0.27f, 0.17f, 0f, 0f, -0.27f, -0.17f, 0f), 0.1f, M(0f, 0f, 0f), 0.04f);
        }

        private static void Crystal(PropMesh m)
        {
            m.Shade = Lit;
            m.Lathe(V(0.2f, 0.12f, 0.24f, 0.2f, 0f, 0.62f), 6, M(0f, 0f, 0f, 0f, 15f, 0f));
            m.Shade = Mid;
            m.Lathe(V(0f, -0.62f, 0.13f, -0.4f, 0.2f, 0.12f), 6, M(0f, 0f, 0f, 0f, 15f, 0f));
        }

        private static void Thorn(PropMesh m)
        {
            const int joints = 11;
            var path = new Vector3[joints];
            var thick = new float[joints];
            for (int i = 0; i < joints; i++)
            {
                float t = i / (joints - 1f), a = t * 3.2f * Mathf.PI;
                path[i] = new Vector3(Mathf.Sin(a) * 0.17f, t * 1.2f - 0.6f, Mathf.Cos(a) * 0.12f);
                thick[i] = i == joints - 1 ? 0f : Mathf.Lerp(0.08f, 0.04f, t);
            }
            m.Shade = Mid;
            m.Tube(path, thick, 5, M(0f, 0f, 0f));
            m.Shade = Lit;
            for (int i = 1; i < joints - 1; i++)
            {
                var p = path[i];
                m.Lathe(V(0.055f, 0f, 0f, 0.23f), 4, M(p.x, p.y, p.z, 0f, 0f, i % 2 == 0 ? 62f : -62f));
            }
        }

        private static void Lantern(PropMesh m)
        {
            m.Shade = Lit;
            m.Lathe(V(0.2f, -0.3f, 0.25f, -0.05f, 0.2f, 0.2f), 6, M(0f, 0f, 0f));
            m.Shade = Dark;
            m.Lathe(V(0f, -0.42f, 0.3f, -0.42f, 0.27f, -0.3f, 0f, -0.3f), 6, M(0f, 0f, 0f));
            m.Lathe(V(0f, 0.2f, 0.33f, 0.2f, 0.1f, 0.38f, 0.1f, 0.44f, 0f, 0.44f), 6, M(0f, 0f, 0f));
            for (int i = 0; i < 6; i++) m.Box(new Vector3(0.035f, 0.52f, 0.035f), M(0f, 0f, 0f, 0f, i * 60f, 0f) * M(0.26f, -0.05f, 0f));
            m.Shade = Mid;
            m.Torus(0.13f, 0.025f, 8, 3, M(0f, 0.54f, 0f));
        }

        private static void Bell(PropMesh m)
        {
            m.Shade = Lit;
            m.Lathe(V(0.36f, -0.24f, 0.25f, -0.06f, 0.22f, 0.18f, 0.14f, 0.34f, 0f, 0.38f), 9, M(0f, 0f, 0f));
            m.Shade = Mid;
            m.Lathe(V(0f, -0.3f, 0.43f, -0.34f, 0.43f, -0.28f, 0.36f, -0.24f), 9, M(0f, 0f, 0f));
            m.Torus(0.08f, 0.028f, 7, 3, M(0f, 0.43f, 0f));
            m.Shade = Dark;
            m.Lathe(Sphere(4, 0.11f), 6, M(0f, -0.39f, 0f));
        }

        private static void Heart(PropMesh m)
        {
            m.Shade = Lit;
            m.Prism(HeartOutline(18), 0.14f, M(0f, 0f, 0f), 0.14f);
        }

        private static void Eye(PropMesh m)
        {
            var lid = V(-0.55f, 0f, -0.34f, 0.2f, -0.12f, 0.3f, 0.12f, 0.3f, 0.34f, 0.2f, 0.55f, 0f, 0.34f, -0.2f, 0.12f, -0.28f, -0.12f, -0.28f, -0.34f, -0.2f);
            m.Shade = Dark;
            m.Prism(lid, 0.12f, M(0f, 0f, 0.03f, 0f, 0f, 0f, 1.16f, 1.2f, 1f));
            m.Shade = Lit;
            m.Prism(lid, 0.1f, M(0f, 0f, -0.02f), 0.08f);
            m.Shade = Dark;
            m.Lathe(V(0.21f, 0f, 0.18f, 0.08f, 0f, 0.1f), 10, M(0f, 0f, -0.09f, -90f, 0f, 0f));
            m.Shade = 0.12f;
            m.Lathe(V(0.1f, 0f, 0.09f, 0.04f, 0f, 0.05f), 8, M(0f, 0f, -0.17f, -90f, 0f, 0f));
        }

        private static void Hook(PropMesh m)
        {
            var path = new Vector3[11];
            var thick = new float[11];
            path[0] = new Vector3(0.25f, 0.5f, 0f);
            path[1] = new Vector3(0.25f, 0.1f, 0f);
            for (int i = 0; i < 8; i++)
            {
                float a = -i / 7f * Mathf.PI;
                path[i + 2] = new Vector3(Mathf.Cos(a) * 0.25f, Mathf.Sin(a) * 0.27f - 0.2f, 0f);
            }
            path[10] = new Vector3(-0.25f, 0f, 0f);
            for (int i = 0; i < 11; i++) thick[i] = 0.05f;
            m.Shade = Mid;
            m.Tube(path, thick, 5, M(0f, 0f, 0f));
            m.Shade = Lit;
            m.Prism(V(-0.31f, -0.04f, -0.24f, 0.24f, -0.02f, -0.1f, -0.2f, -0.03f), 0.08f, M(0f, 0f, 0f));
            m.Shade = Dark;
            m.Torus(0.1f, 0.035f, 8, 4, M(0.25f, 0.6f, 0f));
        }

        private static void Scythe(PropMesh m)
        {
            m.Shade = Dark;
            m.Lathe(V(0.035f, -0.7f, 0.03f, 0.55f), 5, M(0.2f, 0f, 0f));
            m.Box(new Vector3(0.18f, 0.05f, 0.05f), M(0.28f, -0.1f, 0f));
            m.Shade = Mid;
            m.Box(new Vector3(0.14f, 0.18f, 0.12f), M(0.2f, 0.5f, 0f));
            m.Shade = Lit;
            m.Prism(V(0.2f, 0.6f, -0.1f, 0.64f, -0.36f, 0.56f, -0.56f, 0.38f, -0.68f, 0.1f, -0.48f, 0.28f, -0.28f, 0.38f, -0.06f, 0.42f, 0.2f, 0.42f), 0.05f, M(0f, 0f, 0f));
        }

        private static void Banner(PropMesh m)
        {
            m.Shade = Dark;
            m.Lathe(V(0.03f, -0.7f, 0.03f, 0.6f), 5, M(-0.35f, 0f, 0f));
            m.Shade = Lit;
            m.Lathe(V(0f, 0.58f, 0.065f, 0.65f, 0f, 0.78f), 4, M(-0.35f, 0f, 0f));
            const int folds = 7;
            // The flag at t along its length and v up its height; the fly end is cut into a swallowtail.
            Vector3 At(int i, float v)
            {
                float t = (float)i / folds, a = t * 3f * Mathf.PI;
                float x = t * 0.85f - (i == folds && v == 0f ? 0.2f : 0f);
                return new Vector3(x - 0.33f, 0.3f + v * 0.24f + Mathf.Sin(a) * 0.035f, Mathf.Sin(a) * 0.09f * Mathf.Min(1f, 2f * t));
            }
            for (int i = 0; i < folds; i++)
            {
                m.Shade = i % 2 == 0 ? Lit : Mid;
                m.Quad(At(i, 0f), At(i, 1f), At(i + 1, 1f), At(i + 1, 0f));
                m.Quad(At(i, -1f), At(i, 0f), At(i + 1, 0f), At(i + 1, -1f));
            }
        }

        private static void Mask(PropMesh m)
        {
            m.Shade = Lit;
            m.Prism(V(-0.42f, 0.5f, -0.2f, 0.43f, 0f, 0.41f, 0.2f, 0.43f, 0.42f, 0.5f, 0.42f, 0.05f, 0.33f, -0.28f, 0.14f, -0.5f, -0.14f, -0.5f, -0.33f, -0.28f, -0.42f, 0.05f), 0.08f,
                M(0f, 0f, 0f), 0.1f);
            m.Shade = 0.12f;
            var eye = V(-0.13f, -0.03f, -0.07f, 0.07f, 0.07f, 0.07f, 0.13f, -0.03f, 0f, 0.015f);
            m.Prism(eye, 0.14f, M(-0.19f, 0.15f, -0.08f, 0f, 0f, 8f));
            m.Prism(eye, 0.14f, M(0.19f, 0.15f, -0.08f, 0f, 0f, -8f));
            m.Prism(V(-0.26f, -0.06f, -0.13f, -0.13f, 0.13f, -0.13f, 0.26f, -0.06f, 0.16f, -0.29f, 0f, -0.36f, -0.16f, -0.29f), 0.14f, M(0f, 0f, -0.08f));
            m.Shade = Mid;
            m.Prism(V(-0.05f, -0.06f, 0.05f, -0.06f, 0f, 0.14f), 0.1f, M(0f, 0f, -0.14f));
        }

        private static void Hourglass(PropMesh m)
        {
            m.Shade = Mid;
            m.Lathe(V(0.2f, -0.2f, 0.04f, 0f), 8, M(0f, 0f, 0f));
            m.Lathe(V(0.2f, 0.2f, 0.24f, 0.4f), 8, M(0f, 0f, 0f));
            m.Shade = Lit;
            m.Lathe(V(0.24f, -0.4f, 0.2f, -0.2f), 8, M(0f, 0f, 0f));
            m.Lathe(V(0.04f, 0f, 0.2f, 0.2f), 8, M(0f, 0f, 0f));
            m.Shade = Dark;
            var plate = V(0f, -0.05f, 0.34f, -0.05f, 0.34f, 0.05f, 0f, 0.05f);
            m.Lathe(plate, 8, M(0f, 0.44f, 0f));
            m.Lathe(plate, 8, M(0f, -0.44f, 0f));
            for (int i = 0; i < 4; i++) m.Box(new Vector3(0.045f, 0.8f, 0.045f), M(0f, 0f, 0f, 0f, 20f + i * 90f, 0f) * M(0.29f, 0f, 0f));
        }

        private static void Bullet(PropMesh m)
        {
            m.Shade = Mid;
            m.Lathe(V(0.15f, -0.36f, 0.15f, 0.12f), 9, M(0f, 0f, 0f));
            m.Shade = Dark;
            m.Lathe(V(0f, -0.48f, 0.18f, -0.48f, 0.18f, -0.4f, 0.12f, -0.36f, 0.15f, -0.32f), 9, M(0f, 0f, 0f));
            m.Shade = Lit;
            m.Lathe(V(0.13f, 0.12f, 0.12f, 0.26f, 0.075f, 0.42f, 0f, 0.52f), 9, M(0f, 0f, 0f));
        }

        private static void Snowflake(PropMesh m)
        {
            m.Shade = Lit;
            for (int i = 0; i < 3; i++) m.Box(new Vector3(0.07f, 1f, 0.06f), M(0f, 0f, 0f, 0f, 0f, i * 60f));
            for (int i = 0; i < 6; i++)
            {
                var arm = M(0f, 0f, 0f, 0f, 0f, i * 60f);
                m.Box(new Vector3(0.055f, 0.22f, 0.05f), arm * M(0.075f, 0.36f, 0f, 0f, 0f, -48f));
                m.Box(new Vector3(0.055f, 0.22f, 0.05f), arm * M(-0.075f, 0.36f, 0f, 0f, 0f, 48f));
            }
            m.Shade = Mid;
            m.Prism(Ellipse(6, 0.13f, 0.13f), 0.08f, M(0f, 0f, 0f), 0.03f);
        }

        private static void Book(PropMesh m)
        {
            var page = V(0f, -0.3f, 0.14f, -0.24f, 0.34f, -0.24f, 0.5f, -0.3f, 0.5f, 0.3f, 0.34f, 0.36f, 0.14f, 0.36f, 0f, 0.3f);
            for (int side = 0; side < 2; side++)
            {
                // The right page, then the same turned over the spine.
                var half = M(0f, 0f, 0f, 0f, side == 0 ? -20f : 200f, 0f);
                float front = side == 0 ? -1f : 1f;
                m.Shade = Dark;
                m.Box(new Vector3(0.56f, 0.72f, 0.04f), half * M(0.28f, 0f, -0.05f * front));
                m.Shade = Lit;
                m.Prism(page, 0.08f, half);
                m.Shade = Dark;
                for (int i = 0; i < 3; i++) m.Box(new Vector3(0.3f, 0.035f, 0.02f), half * M(0.25f, 0.18f - i * 0.13f, 0.045f * front));
            }
        }

        private static void Wing(PropMesh m)
        {
            var plume = V(0f, -0.07f, 0.6f, -0.13f, 0.9f, -0.09f, 1f, 0.02f, 0.7f, 0.11f, 0f, 0.07f);
            // Long flight feathers fan from the wing's tip back to its root, short coverts lie over them.
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f;
                m.Shade = i % 2 == 0 ? Lit : Mid;
                m.Prism(plume, 0.025f, M(Mathf.Lerp(-0.12f, -0.4f, t), Mathf.Lerp(0.3f, -0.22f, t), 0.012f * i, 0f, 0f, Mathf.Lerp(52f, -38f, t), Mathf.Lerp(0.85f, 0.42f, t), 1f, 1f));
            }
            for (int i = 0; i < 4; i++)
            {
                float t = i / 3f;
                m.Shade = i % 2 == 0 ? Mid : Lit;
                m.Prism(plume, 0.025f, M(Mathf.Lerp(-0.14f, -0.4f, t), Mathf.Lerp(0.28f, -0.14f, t), -0.03f, 0f, 0f, Mathf.Lerp(40f, -25f, t), Mathf.Lerp(0.42f, 0.28f, t), 1f, 1f));
            }
            m.Shade = Dark;
            m.Tube(new[] { new Vector3(-0.44f, -0.34f, -0.03f), new Vector3(-0.42f, 0f, -0.03f), new Vector3(-0.28f, 0.26f, -0.03f), new Vector3(-0.02f, 0.46f, -0.03f) },
                new[] { 0.06f, 0.08f, 0.075f, 0f }, 5, M(0f, 0f, 0f));
        }

        private static void Paw(PropMesh m)
        {
            m.Shade = Mid;
            m.Prism(V(0f, 0.12f, 0.15f, 0.06f, 0.27f, -0.12f, 0.31f, -0.28f, 0.2f, -0.38f, 0f, -0.33f, -0.2f, -0.38f, -0.31f, -0.28f, -0.27f, -0.12f, -0.15f, 0.06f), 0.06f,
                M(0f, 0f, 0f), 0.06f);
            m.Shade = Lit;
            var toe = Ellipse(8, 0.1f, 0.145f);
            m.Prism(toe, 0.06f, M(-0.37f, 0.1f, 0f, 0f, 0f, 24f), 0.05f);
            m.Prism(toe, 0.06f, M(-0.14f, 0.31f, 0f, 0f, 0f, 7f), 0.05f);
            m.Prism(toe, 0.06f, M(0.14f, 0.31f, 0f, 0f, 0f, -7f), 0.05f);
            m.Prism(toe, 0.06f, M(0.37f, 0.1f, 0f, 0f, 0f, -24f), 0.05f);
        }

        private static void Card(PropMesh m)
        {
            m.Shade = Lit;
            m.Prism(V(-0.3f, -0.5f, 0.3f, -0.5f, 0.35f, -0.45f, 0.35f, 0.45f, 0.3f, 0.5f, -0.3f, 0.5f, -0.35f, 0.45f, -0.35f, -0.45f), 0.03f, M(0f, 0f, 0f));
            m.Shade = 0.2f;
            m.Prism(HeartOutline(14), 0.05f, M(0f, 0.03f, 0f, 0f, 0f, 180f, 0.4f, 0.42f, 1f));
            m.Prism(V(-0.08f, -0.22f, 0.08f, -0.22f, 0f, 0f), 0.05f, M(0f, 0f, 0f));
            var pip = V(0f, 0.07f, 0.05f, 0f, 0f, -0.07f, -0.05f, 0f);
            m.Prism(pip, 0.05f, M(-0.25f, 0.38f, 0f));
            m.Prism(pip, 0.05f, M(0.25f, -0.38f, 0f));
        }

        /// <summary>A flat-shaded mesh in progress: every triangle has its own three vertices, so each face reads as a facet.</summary>
        private sealed class PropMesh
        {
            private readonly List<Vector3> verts = new List<Vector3>();
            private readonly List<Color> colors = new List<Color>();
            public float Shade = 1f;

            public void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                verts.Add(a);
                verts.Add(b);
                verts.Add(c);
                var col = new Color(Shade, Shade, Shade, 1f);
                colors.Add(col);
                colors.Add(col);
                colors.Add(col);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Tri(a, b, c);
                Tri(a, c, d);
            }

            public void Box(Vector3 size, Matrix4x4 m)
            {
                var h = size * 0.5f;
                Vector3 P(float x, float y, float z) => m.MultiplyPoint3x4(new Vector3(x * h.x, y * h.y, z * h.z));
                Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1));
                Quad(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1));
                Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1));
                Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1));
                Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));
                Quad(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1));
            }

            /// <summary>The outline <paramref name="pts"/> (XY) extruded <paramref name="depth"/> along Z. With
            /// <paramref name="bulge"/> above 0 each face is a fan to a centre point raised that far (a faceted, bladed look;
            /// the outline must be star-shaped round its centroid); at 0 the faces are flat and the outline may be any simple
            /// polygon.</summary>
            public void Prism(IList<Vector2> pts, float depth, Matrix4x4 m, float bulge = 0f)
            {
                int n = pts.Count;
                float z = depth * 0.5f;
                Vector3 P(Vector2 p, float pz) => m.MultiplyPoint3x4(new Vector3(p.x, p.y, pz));
                for (int i = 0; i < n; i++)
                {
                    var a = pts[i];
                    var b = pts[(i + 1) % n];
                    Quad(P(a, -z), P(b, -z), P(b, z), P(a, z));
                }
                if (bulge > 0f)
                {
                    var c = Vector2.zero;
                    foreach (var p in pts) c += p;
                    c /= n;
                    for (int i = 0; i < n; i++)
                    {
                        var a = pts[i];
                        var b = pts[(i + 1) % n];
                        Tri(P(c, -z - bulge), P(a, -z), P(b, -z));
                        Tri(P(c, z + bulge), P(b, z), P(a, z));
                    }
                    return;
                }
                foreach (var (i, j, k) in Triangulate(pts))
                {
                    Tri(P(pts[i], -z), P(pts[j], -z), P(pts[k], -z));
                    Tri(P(pts[k], z), P(pts[j], z), P(pts[i], z));
                }
            }

            /// <summary>The profile <paramref name="prof"/> (x = radius, y = height, bottom to top) turned round Y in
            /// <paramref name="sides"/> steps; a point at radius 0 is a pole. <paramref name="jitter"/> moves each vertex by up
            /// to that much, the same for the same <paramref name="seed"/> (a rock, a flame).</summary>
            public void Lathe(IList<Vector2> prof, int sides, Matrix4x4 m, float jitter = 0f, int seed = 0)
            {
                int rings = prof.Count;
                var grid = new Vector3[rings, sides];
                for (int i = 0; i < rings; i++)
                for (int j = 0; j < sides; j++)
                {
                    float a = 2f * Mathf.PI * j / sides;
                    var p = new Vector3(Mathf.Cos(a) * prof[i].x, prof[i].y, Mathf.Sin(a) * prof[i].x);
                    if (jitter > 0f)
                    {
                        int jj = prof[i].x <= 0f ? 0 : j;
                        p += new Vector3(PropMotion.Hash(seed, i * 64 + jj, 1) - 0.5f, PropMotion.Hash(seed, i * 64 + jj, 2) - 0.5f,
                            PropMotion.Hash(seed, i * 64 + jj, 3) - 0.5f) * (2f * jitter);
                    }
                    grid[i, j] = m.MultiplyPoint3x4(p);
                }
                for (int i = 0; i < rings - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int k = (j + 1) % sides;
                    bool bottomPole = prof[i].x <= 0f, topPole = prof[i + 1].x <= 0f;
                    if (bottomPole && topPole) continue;
                    if (bottomPole) Tri(grid[i, 0], grid[i + 1, k], grid[i + 1, j]);
                    else if (topPole) Tri(grid[i, j], grid[i, k], grid[i + 1, 0]);
                    else Quad(grid[i, j], grid[i, k], grid[i + 1, k], grid[i + 1, j]);
                }
            }

            /// <summary>A ring of radius <paramref name="major"/> in the XY plane, its tube <paramref name="minor"/> thick.</summary>
            public void Torus(float major, float minor, int segments, int tube, Matrix4x4 m)
            {
                var g = new Vector3[segments, tube];
                for (int i = 0; i < segments; i++)
                for (int j = 0; j < tube; j++)
                {
                    float a = 2f * Mathf.PI * i / segments, b = 2f * Mathf.PI * j / tube;
                    float r = major + Mathf.Cos(b) * minor;
                    g[i, j] = m.MultiplyPoint3x4(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, Mathf.Sin(b) * minor));
                }
                for (int i = 0; i < segments; i++)
                for (int j = 0; j < tube; j++)
                {
                    int i2 = (i + 1) % segments, j2 = (j + 1) % tube;
                    Quad(g[i, j], g[i2, j], g[i2, j2], g[i, j2]);
                }
            }

            /// <summary>A tube of <paramref name="sides"/> sides along <paramref name="path"/>, <paramref name="radius"/> thick at
            /// each point; a radius of 0 ends it in a point. The ends are otherwise open.</summary>
            public void Tube(IList<Vector3> path, IList<float> radius, int sides, Matrix4x4 m)
            {
                int n = path.Count;
                var g = new Vector3[n, sides];
                var normal = Vector3.zero;
                for (int i = 0; i < n; i++)
                {
                    var along = (path[Mathf.Min(i + 1, n - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                    if (i == 0) normal = Vector3.Cross(along, Mathf.Abs(along.z) < 0.9f ? Vector3.forward : Vector3.up);
                    normal = (normal - along * Vector3.Dot(normal, along)).normalized;
                    var side = Vector3.Cross(along, normal);
                    for (int j = 0; j < sides; j++)
                    {
                        float a = 2f * Mathf.PI * j / sides;
                        g[i, j] = m.MultiplyPoint3x4(path[i] + (normal * Mathf.Cos(a) + side * Mathf.Sin(a)) * radius[i]);
                    }
                }
                for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int k = (j + 1) % sides;
                    if (radius[i + 1] <= 0f) Tri(g[i, j], g[i, k], g[i + 1, 0]);
                    else Quad(g[i, j], g[i, k], g[i + 1, k], g[i + 1, j]);
                }
            }

            /// <summary>Centred on its bounds, the longest side <paramref name="size"/> long.</summary>
            public Mesh ToMesh(string name, float size)
            {
                var b = new Bounds(verts.Count > 0 ? verts[0] : Vector3.zero, Vector3.zero);
                foreach (var v in verts) b.Encapsulate(v);
                float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                float k = longest > 0f ? size / longest : 1f;
                var pos = new Vector3[verts.Count];
                var tris = new int[verts.Count];
                for (int i = 0; i < pos.Length; i++)
                {
                    pos[i] = (verts[i] - b.center) * k;
                    tris[i] = i;
                }
                var mesh = new Mesh { name = name };
                mesh.SetVertices(pos);
                mesh.SetColors(colors);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }

            /// <summary>Ear clipping of a simple polygon (either winding); falls back to a fan if it cannot finish.</summary>
            private static IEnumerable<(int, int, int)> Triangulate(IList<Vector2> pts)
            {
                int n = pts.Count;
                var idx = new List<int>(n);
                for (int i = 0; i < n; i++) idx.Add(i);
                float area = 0f;
                for (int i = 0; i < n; i++)
                {
                    var a = pts[i];
                    var b = pts[(i + 1) % n];
                    area += a.x * b.y - b.x * a.y;
                }
                float sign = area >= 0f ? 1f : -1f;
                var result = new List<(int, int, int)>();
                int guard = n * n;
                while (idx.Count > 3 && guard-- > 0)
                {
                    bool clipped = false;
                    for (int i = 0; i < idx.Count; i++)
                    {
                        int ia = idx[(i + idx.Count - 1) % idx.Count], ib = idx[i], ic = idx[(i + 1) % idx.Count];
                        Vector2 a = pts[ia], b = pts[ib], c = pts[ic];
                        if (Cross(a, b, c) * sign <= 0f) continue;
                        bool inside = false;
                        foreach (int o in idx)
                        {
                            if (o == ia || o == ib || o == ic) continue;
                            if (Inside(pts[o], a, b, c, sign)) { inside = true; break; }
                        }
                        if (inside) continue;
                        result.Add((ia, ib, ic));
                        idx.RemoveAt(i);
                        clipped = true;
                        break;
                    }
                    if (!clipped) break;
                }
                if (idx.Count == 3) result.Add((idx[0], idx[1], idx[2]));
                else for (int i = 1; i < idx.Count - 1; i++) result.Add((idx[0], idx[i], idx[i + 1]));
                return result;
            }

            private static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

            private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c, float sign) =>
                Cross(a, b, p) * sign >= 0f && Cross(b, c, p) * sign >= 0f && Cross(c, a, p) * sign >= 0f;
        }
    }
}
