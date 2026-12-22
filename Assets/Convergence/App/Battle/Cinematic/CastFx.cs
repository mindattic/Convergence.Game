using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using UnityEngine;

namespace Convergence.App
{
    // MA:ARCH(GG-T3715 < GG-T3699) Cast effect renderer
    //   Purpose:   draws one CastEffectDef inside CastCinematic's 3D rig: ground marks, light, volleys of props, motes.
    //   Shape:     CastFx owns the objects it spawns. A layer whose From or To is a target is drawn once per target.
    //   Flow:      CastCinematic builds the rig and the holograms -> new CastFx(...) -> Tick(u, clock) every frame with u the
    //              share 0..1 of the effect -> Dispose with the rig.
    //   Contracts: every pose is a pure function of (u, seed), so a replay, a still at a chosen moment and slow motion all agree.
    //              Reduce Motion (calm): each layer holds its middle pose and only fades; props, shake and flash are not drawn.
    //              Draw order: board < ground layers < holograms < props < light in front.
    //   Files:     this, CastProps.cs (meshes), PropMotion.cs (prop paths), Resources/Shaders/CastFx.shader (every flat layer).

    /// <summary>GG-T3715: draws one ability's <see cref="CastEffectDef"/> in the cast cinematic's 3D rig.</summary>
    public sealed class CastFx : IDisposable
    {
        /// <summary>One unit in the effect. <see cref="Feet"/> is read every frame, because the board tips under it.</summary>
        public sealed class Body
        {
            public Func<Vector3> Feet;
            public float Height;
            public bool Caster;
        }

        /// <summary>Draw order round the holograms (CastCinematic's 3003 and 3004): the ground under them, light over them.</summary>
        public const int GroundQueue = 3001, PropQueue = 3005, FrontQueue = 3006;
        /// <summary>A layer is drawn on at most this many targets; a wider cast reads from the first ones.</summary>
        public const int MaxTargets = 6;
        private const float AboveTiles = 2.6f, CalmAt = 0.45f, MoteTiles = 0.16f;

        /// <summary>The layers' shader shape numbers, by <see cref="CastLayerKind"/> (Shaders/CastFx.shader).</summary>
        private static int ShapeOf(CastLayerKind k)
        {
            switch (k)
            {
                case CastLayerKind.Ring: return 0;
                case CastLayerKind.Sigil: return 1;
                case CastLayerKind.Crack: return 2;
                case CastLayerKind.Cone: return 3;
                case CastLayerKind.Pillar: return 4;
                case CastLayerKind.Beam: return 5;
                case CastLayerKind.Lightning: return 6;
                case CastLayerKind.Tether: return 7;
                case CastLayerKind.Slash: return 8;
                case CastLayerKind.Dome: return 9;
                case CastLayerKind.Motes: return 10;
                default: return 11;
            }
        }

        private sealed class Part
        {
            public CastLayerDef Def;
            /// <summary>The target this copy of the layer belongs to, or null for a layer drawn once.</summary>
            public Body Target;
            public int Index, Seed;
            public Transform T;
            public Material M;
            public Vector3 BaseScale;
            public Mesh Motes;
        }

        /// <summary>The models that are light, not matter: they shine instead of being lit.</summary>
        private static readonly HashSet<string> Glows = new HashSet<string> { "flame", "bolt", "orb", "star", "sparkle", "heart", "note", "wave", "snowflake", "eye" };

        private readonly CastEffectDef def;
        private readonly Transform root, board;
        private readonly Camera cam;
        private readonly float tile;
        private readonly int layer, seed;
        private readonly bool calm;
        private readonly Body caster;
        private readonly List<Body> targets = new List<Body>();
        private readonly List<Part> parts = new List<Part>();
        private readonly Shader shader;
        private static Mesh quad, dome;
        // Shared scratch for the motes' vertices: one effect draws at a time and each cloud rewrites it.
        private static readonly List<Vector3> verts = new List<Vector3>();
        private static readonly List<Color> cols = new List<Color>();
        private static readonly List<Vector2> uvs = new List<Vector2>();
        private static readonly List<int> tris = new List<int>();

        /// <param name="rig">The rig the effect's objects hang from.</param>
        /// <param name="board">The tipping board; its back faces up out of the ground.</param>
        /// <param name="tile">A board tile in the rig's units.</param>
        /// <param name="calm">Reduce Motion: every layer holds its middle pose and fades, and no prop flies.</param>
        public CastFx(CastEffectDef def, Transform rig, Transform board, Camera cam, float tile, int layer, IEnumerable<Body> bodies, int seed, bool calm)
        {
            this.def = def;
            this.board = board;
            this.cam = cam;
            this.tile = tile;
            this.layer = layer;
            this.seed = seed;
            this.calm = calm;
            shader = Resources.Load<Shader>("Shaders/CastFx");
            root = new GameObject("CastFx") { layer = layer }.transform;
            root.SetParent(rig, false);
            foreach (var b in bodies)
            {
                if (b.Caster && caster == null) caster = b;
                else if (targets.Count < MaxTargets) targets.Add(b);
            }
            // A cast on oneself lands on the caster.
            if (targets.Count == 0 && caster != null) targets.Add(caster);
            if (caster == null && targets.Count > 0) caster = targets[0];
            if (caster == null) return;
            for (int i = 0; i < def.Layers.Count; i++)
            {
                var l = def.Layers[i];
                if (calm && l.Kind == CastLayerKind.Prop) continue;
                if (l.PerTarget)
                    for (int t = 0; t < targets.Count; t++) Add(l, targets[t], seed + i * 31 + t * 7);
                else Add(l, null, seed + i * 31);
            }
        }

        private void Add(CastLayerDef l, Body target, int s)
        {
            int copies = l.Kind == CastLayerKind.Prop || l.Kind == CastLayerKind.Slash ? l.Count : l.Kind == CastLayerKind.Cloud ? Mathf.Max(3, l.Count) : 1;
            for (int i = 0; i < copies; i++)
            {
                var p = new Part { Def = l, Target = target, Index = i, Seed = s };
                if (l.Kind == CastLayerKind.Prop)
                {
                    p.M = CastProps.NewMaterial(ColorOf(l.Color));
                    p.M.renderQueue = PropQueue;
                    p.M.SetFloat("_Glow", Glows.Contains(l.Prop) ? 0.85f : 0f);
                    var go = CastProps.Spawn(l.Prop, root, p.M, layer, tile * l.Size);
                    if (go == null) { UnityEngine.Object.Destroy(p.M); continue; }
                    p.T = go.transform;
                }
                else
                {
                    p.M = new Material(shader != null ? shader : Shader.Find("Hidden/InternalErrorShader")) { name = "CastFx " + l.Kind };
                    var c = ColorOf(l.Color);
                    p.M.SetColor("_Color", c);
                    p.M.SetColor("_Hot", Color.Lerp(c, Palette.White, 0.75f));
                    p.M.SetFloat("_Shape", ShapeOf(l.Kind));
                    p.M.SetFloat("_Seed", PropMotion.Hash(s, i, 9) * 100f);
                    p.M.SetFloat("_Count", l.Count);
                    p.M.SetFloat("_Body", l.Kind == CastLayerKind.Cloud ? 1f : l.Color == "dark" ? 0.85f : 0f);
                    p.M.renderQueue = OnGround(l.Kind) ? GroundQueue : FrontQueue;
                    var go = new GameObject(l.Kind.ToString()) { layer = layer };
                    go.transform.SetParent(root, false);
                    if (l.Kind == CastLayerKind.Motes) p.Motes = new Mesh { name = "Motes", hideFlags = HideFlags.DontSave };
                    go.AddComponent<MeshFilter>().sharedMesh = l.Kind == CastLayerKind.Motes ? p.Motes : l.Kind == CastLayerKind.Dome ? DomeMesh() : QuadMesh();
                    var rend = go.AddComponent<MeshRenderer>();
                    rend.sharedMaterial = p.M;
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                    p.T = go.transform;
                }
                p.BaseScale = p.T.localScale;
                p.T.gameObject.SetActive(false);
                parts.Add(p);
            }
        }

        /// <summary>Poses every layer at share <paramref name="u"/> of the effect (0..1; outside it nothing shows).
        /// <paramref name="fade"/> scales everything, for the calm version's fades.</summary>
        public void Tick(float u, float clock, float fade = 1f)
        {
            foreach (var p in parts)
            {
                var l = p.Def;
                float t = calm ? CalmAt : (u - l.Start) / Mathf.Max(0.01f, l.End - l.Start);
                bool on = u > 0f && u < 1f && (calm || t >= 0f && t < 1f) && fade > 0.001f;
                if (p.T.gameObject.activeSelf != on) p.T.gameObject.SetActive(on);
                if (!on) continue;
                p.M.SetFloat("_Alpha", fade);
                p.M.SetFloat("_Phase", calm ? 0f : clock);
                p.M.SetFloat("_T", Mathf.Clamp01(t));
                Pose(p, Mathf.Clamp01(t), (l.End - l.Start) * def.Seconds, fade);
            }
        }

        private void Pose(Part p, float t, float seconds, float fade)
        {
            var l = p.Def;
            Vector3 from = PointOf(l.From, p.Target), to = PointOf(l.To, p.Target), up = Vector3.up;
            float size = l.Size * tile;
            switch (l.Kind)
            {
                case CastLayerKind.Prop:
                {
                    var mv = MoveOf(l.Move);
                    // Something circling or hanging over a unit belongs to it: its path never reaches back to the caster.
                    if (mv == PropMove.Orbit || mv == PropMove.HoverBob || (from - to).sqrMagnitude < 1f) from = Beside(l.Move, to);
                    // Things that rise, drop or hover in a group stand side by side, so nine flames make a wall and not one flame.
                    if (l.Count > 1 && (mv == PropMove.Rise || mv == PropMove.Slam || mv == PropMove.HoverBob))
                    {
                        float gap = tile * Mathf.Min(0.5f * l.Size, 3.2f / l.Count);
                        var side = cam.transform.right * ((p.Index - (l.Count - 1) * 0.5f) * gap);
                        side.y = 0f;
                        from += side;
                        to += side;
                    }
                    PropMotion.Apply(p.T, PropMotion.Evaluate(MoveOf(l.Move), from, to, t, seconds, p.Index, l.Count, p.Seed, tile, up), p.BaseScale, p.M);
                    // Apply works in the parent's space; the effect's root sits on the rig, whose points these are.
                    p.T.position = p.T.localPosition;
                    break;
                }
                case CastLayerKind.Ring:
                case CastLayerKind.Sigil:
                case CastLayerKind.Crack:
                    Ground(p.T, to, size, size, 0f);
                    break;
                case CastLayerKind.Cone:
                {
                    var g = OnBoard(to) - OnBoard(from);
                    float len = Mathf.Max(size, g.magnitude * 1.15f);
                    var n = Normal;
                    var dir = g.sqrMagnitude > 1f ? g.normalized : Vector3.ProjectOnPlane(Vector3.forward, n).normalized;
                    p.T.rotation = Quaternion.LookRotation(-n, dir);
                    p.T.position = OnBoard(from) + dir * (len * 0.5f) + n * (tile * 0.03f);
                    p.T.localScale = new Vector3(len, len, 1f);
                    break;
                }
                case CastLayerKind.Pillar:
                {
                    float h = size * 3.2f;
                    Upright(p.T, OnBoard(to) + up * (h * 0.5f), size, h);
                    break;
                }
                case CastLayerKind.Beam:
                case CastLayerKind.Lightning:
                case CastLayerKind.Tether:
                    Ray(p, from, to, size * (l.Kind == CastLayerKind.Beam ? 0.35f : 1f));
                    break;
                case CastLayerKind.Slash:
                {
                    float lean = (p.Index % 2 == 0 ? 1f : -1f) * Mathf.Lerp(20f, 55f, PropMotion.Hash(p.Seed, p.Index, 4));
                    // Strokes of a flurry follow one another through the layer's time.
                    float st = l.Count <= 1 ? t : Mathf.Clamp01((t - 0.6f * p.Index / l.Count) / 0.4f);
                    p.M.SetFloat("_T", st);
                    p.M.SetFloat("_Alpha", st > 0f && st < 1f || calm ? fade : 0f);
                    p.T.rotation = cam.transform.rotation * Quaternion.Euler(p.Index % 2 == 0 ? 0f : 180f, 0f, lean);
                    // The blade is the quad's right edge: shift it so the cut crosses the body, not the air beside it.
                    p.T.position = to - cam.transform.forward * (tile * 0.3f) - p.T.right * (size * 1.5f * 0.38f);
                    p.T.localScale = Vector3.one * (size * 1.5f);
                    break;
                }
                case CastLayerKind.Dome:
                    p.T.position = OnBoard(to);
                    p.T.rotation = Quaternion.identity;
                {
                    float r = size * 0.5f, grow = Ease.Out(Mathf.Clamp01(t * 4f)); // as wide as Size, and at least over the head
                    float tall = l.To == CastPoint.Centre ? r : Mathf.Max(r, (l.To == CastPoint.Caster || l.To == CastPoint.CasterFeet || l.To == CastPoint.CasterAbove ? caster : p.Target ?? targets[0]).Height * 1.08f);
                    p.T.localScale = new Vector3(r, tall, r) * grow;
                }
                    break;
                case CastLayerKind.Cloud:
                {
                    float a = PropMotion.Hash(p.Seed, p.Index, 5) * Mathf.PI * 2f, r = PropMotion.Hash(p.Seed, p.Index, 6) * size * 0.45f * (0.4f + 0.6f * Ease.Out(t));
                    var at = to + new Vector3(Mathf.Cos(a) * r, (PropMotion.Hash(p.Seed, p.Index, 7) - 0.3f) * size * 0.4f + size * 0.25f * t, Mathf.Sin(a) * r * 0.5f);
                    p.T.position = at - cam.transform.forward * (tile * 0.15f);
                    p.T.rotation = cam.transform.rotation;
                    p.T.localScale = Vector3.one * (size * Mathf.Lerp(0.45f, 1f, Ease.Out(t)));
                    p.M.SetFloat("_Alpha", 0.75f * fade * Mathf.Clamp01(t * 6f) * Mathf.Clamp01((1f - t) * 2.2f));
                    break;
                }
                case CastLayerKind.Motes:
                    PoseMotes(p, from, to, t);
                    break;
            }
        }

        private void PoseMotes(Part p, Vector3 from, Vector3 to, float t)
        {
            var l = p.Def;
            int n = calm ? Mathf.Min(l.Count, 12) : l.Count;
            float reach = l.Size * tile;
            Vector3 right = cam.transform.right, upCam = cam.transform.up, foot = OnBoard(to);
            string move = l.Move == null ? "rise" : l.Move.ToLowerInvariant();
            verts.Clear(); cols.Clear(); uvs.Clear(); tris.Clear();
            p.T.position = Vector3.zero;
            p.T.rotation = Quaternion.identity;
            p.T.localScale = Vector3.one;
            for (int i = 0; i < n; i++)
            {
                float h0 = PropMotion.Hash(p.Seed, i, 0), h1 = PropMotion.Hash(p.Seed, i, 1), h2 = PropMotion.Hash(p.Seed, i, 2), a = h0 * Mathf.PI * 2f;
                // Each mote runs its own shorter life somewhere inside the layer's.
                float mt = Mathf.Clamp01((t - h2 * 0.45f) / 0.55f), alpha = Mathf.Sin(mt * Mathf.PI);
                var round = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a) * 0.6f);
                Vector3 at;
                switch (move)
                {
                    case "fall":
                        at = foot + round * (reach * 0.6f * Mathf.Sqrt(h1)) + Vector3.up * (reach * 2f * (1f - mt));
                        break;
                    case "gather":
                        at = to + (round + Vector3.up * (h1 - 0.4f)) * (reach * 1.2f * (1f - mt * mt));
                        break;
                    case "burst":
                        mt = Mathf.Clamp01(t * (0.8f + 0.5f * h2));
                        alpha = (1f - mt) * Mathf.Clamp01(t * 20f);
                        at = to + (round + Vector3.up * (h1 * 1.2f - 0.2f)) * (reach * Ease.Out(mt)) + Vector3.down * (reach * 0.35f * mt * mt);
                        break;
                    case "spiral":
                    {
                        float turn = a + mt * Mathf.PI * 3f, r = reach * 0.55f * (1f - 0.5f * mt);
                        at = foot + new Vector3(Mathf.Cos(turn) * r, reach * 1.9f * mt, Mathf.Sin(turn) * r * 0.6f);
                        break;
                    }
                    case "stream":
                    {
                        var mid = Vector3.Lerp(from, to, 0.5f) + Vector3.up * (reach * (0.3f + 0.7f * h1)) + right * (reach * (h0 - 0.5f));
                        float e = Ease.InOut(mt);
                        at = (1f - e) * (1f - e) * from + 2f * (1f - e) * e * mid + e * e * to;
                        break;
                    }
                    default: // rise
                        at = foot + round * (reach * 0.55f * Mathf.Sqrt(h1)) + Vector3.up * (reach * 1.8f * mt);
                        break;
                }
                float s = tile * MoteTiles * (0.6f + 0.8f * h1) * (0.6f + 0.4f * alpha);
                var c = Palette.White.WithA(calm ? 0.8f : alpha);
                int v = verts.Count;
                verts.Add(at - right * s - upCam * s); verts.Add(at + right * s - upCam * s);
                verts.Add(at + right * s + upCam * s); verts.Add(at - right * s + upCam * s);
                for (int k = 0; k < 4; k++) cols.Add(c);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));
                tris.Add(v); tris.Add(v + 2); tris.Add(v + 1); tris.Add(v); tris.Add(v + 3); tris.Add(v + 2);
            }
            var mesh = p.Motes;
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }

        /// <summary>How far the camera is thrown at share <paramref name="u"/>, in rig units: a decaying rattle from the impact on.</summary>
        public Vector3 ShakeAt(float u)
        {
            float since = u - def.Impact;
            if (calm || def.Shake <= 0f || since < 0f || since > 0.3f) return Vector3.zero;
            float k = 1f - since / 0.3f, amp = def.Shake * Tween.ShakeScale * tile * 0.16f * k * k, w = since * def.Seconds * 90f;
            return cam.transform.right * (Mathf.Sin(w + seed) * amp) + cam.transform.up * (Mathf.Sin(w * 1.37f + seed * 0.7f) * amp);
        }

        /// <summary>The impact blink's strength at share <paramref name="u"/>: one short fall, never above 0.45 of full white.</summary>
        public float FlashAt(float u)
        {
            float since = u - def.Impact;
            return calm || since < 0f || since > 0.16f ? 0f : 0.45f * def.Flash * (1f - since / 0.16f);
        }

        public Color Main => ColorOf("main");

        public void Dispose()
        {
            foreach (var p in parts)
            {
                if (p.M != null) UnityEngine.Object.Destroy(p.M);
                if (p.Motes != null) UnityEngine.Object.Destroy(p.Motes);
            }
            parts.Clear();
            if (root != null) UnityEngine.Object.Destroy(root.gameObject);
        }

        private static bool OnGround(CastLayerKind k) => k == CastLayerKind.Ring || k == CastLayerKind.Sigil || k == CastLayerKind.Crack || k == CastLayerKind.Cone;

        private static PropMove MoveOf(string id) => PropMotion.TryParse(id, out var m) ? m : PropMove.FlyTo;

        private Color ColorOf(string c)
        {
            switch (c)
            {
                case "main": case null: return Palette.Hex(def.Color, Palette.Mana);
                case "accent": return Palette.Hex(def.Accent, Palette.White);
                case "white": return Palette.White;
                case "dark": return Color.Lerp(Palette.Hex(def.Color, Palette.Ink), Palette.Ink, 0.75f);
                default: return Palette.Hex(c, Palette.White);
            }
        }

        /// <summary>Out of the ground: the board's face, which points up once the board is tipped back.</summary>
        private Vector3 Normal => -board.forward;

        private Vector3 PointOf(CastPoint p, Body target)
        {
            var t = target ?? targets[0];
            switch (p)
            {
                case CastPoint.Caster: return caster.Feet() + Vector3.up * (caster.Height * 0.5f);
                case CastPoint.CasterFeet: return caster.Feet();
                case CastPoint.CasterAbove: return caster.Feet() + Vector3.up * (caster.Height * 1.15f);
                case CastPoint.Target: return t.Feet() + Vector3.up * (t.Height * 0.5f);
                case CastPoint.TargetFeet: return t.Feet();
                case CastPoint.TargetAbove: return t.Feet() + Vector3.up * (t.Height * 0.5f + AboveTiles * tile);
                default:
                {
                    var sum = Vector3.zero;
                    foreach (var b in targets) sum += b.Feet();
                    return sum / targets.Count;
                }
            }
        }

        /// <summary>Where a prop starts when its two points are the same place (a cast on oneself): a side its motion can use.</summary>
        private Vector3 Beside(string move, Vector3 to)
        {
            switch (MoveOf(move))
            {
                case PropMove.Rain: return to + Vector3.up * (AboveTiles * tile);
                case PropMove.Rise: return to - Vector3.up * (tile * 0.8f);
                case PropMove.HoverBob: return to + Vector3.up * (tile * 0.4f);
                case PropMove.FlyTo: return to + Vector3.right * (tile * 1.6f) + Vector3.up * (tile * 0.6f);
                default: return to + Vector3.right * (tile * 0.9f);
            }
        }

        private Vector3 OnBoard(Vector3 p)
        {
            var n = Normal;
            // Straight down (world) onto the board's plane; along its normal while the board still faces the player.
            var down = Mathf.Abs(n.y) > 0.2f ? Vector3.up : n;
            float d = Vector3.Dot(p - board.position, n) / Vector3.Dot(down, n);
            return p - down * d;
        }

        private void Ground(Transform t, Vector3 at, float w, float h, float turn)
        {
            var n = Normal;
            t.rotation = Quaternion.LookRotation(-n, board.up) * Quaternion.Euler(0f, 0f, turn);
            t.position = OnBoard(at) + n * (tile * 0.03f);
            t.localScale = new Vector3(w * 2f, h * 2f, 1f);
        }

        private void Upright(Transform t, Vector3 at, float w, float h)
        {
            var f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            t.rotation = Quaternion.LookRotation(f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward, Vector3.up);
            t.position = at;
            t.localScale = new Vector3(w, h, 1f);
        }

        /// <summary>A quad from <paramref name="from"/> to <paramref name="to"/>, turned about its length to face the camera.</summary>
        private void Ray(Part p, Vector3 from, Vector3 to, float width)
        {
            var d = to - from;
            float len = d.magnitude;
            if (len < 1f) { d = Vector3.up; len = tile; }
            d /= len;
            var view = Vector3.ProjectOnPlane((from + to) * 0.5f - cam.transform.position, d);
            if (view.sqrMagnitude < 1e-4f) view = Vector3.ProjectOnPlane(cam.transform.up, d);
            p.T.rotation = Quaternion.LookRotation(view.normalized, Vector3.Cross(view.normalized, d));
            p.T.position = (from + to) * 0.5f;
            p.T.localScale = new Vector3(len, width, 1f);
            p.M.SetFloat("_Aspect", len / Mathf.Max(1f, tile));
        }

        private static Mesh QuadMesh()
        {
            if (quad != null) return quad;
            quad = new Mesh { name = "CastFx quad", hideFlags = HideFlags.DontSave };
            quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
            quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            quad.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            return quad;
        }

        /// <summary>A half sphere of radius 1 standing on y = 0; uv.y climbs from its rim to its top.</summary>
        private static Mesh DomeMesh()
        {
            if (dome != null) return dome;
            const int around = 24, rows = 8;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var idx = new List<int>();
            for (int y = 0; y <= rows; y++)
                for (int x = 0; x <= around; x++)
                {
                    float a = x / (float)around * Mathf.PI * 2f, e = y / (float)rows * Mathf.PI * 0.5f;
                    v.Add(new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(a) * Mathf.Cos(e)));
                    uv.Add(new Vector2(x / (float)around, y / (float)rows));
                }
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < around; x++)
                {
                    int i = y * (around + 1) + x;
                    idx.Add(i); idx.Add(i + around + 1); idx.Add(i + 1);
                    idx.Add(i + 1); idx.Add(i + around + 1); idx.Add(i + around + 2);
                }
            dome = new Mesh { name = "CastFx dome", hideFlags = HideFlags.DontSave };
            dome.SetVertices(v);
            dome.SetNormals(v);
            dome.SetUVs(0, uv);
            var white = new Color[v.Count];
            for (int i = 0; i < white.Length; i++) white[i] = Color.white;
            dome.colors = white;
            dome.SetTriangles(idx, 0);
            return dome;
        }
    }
}
