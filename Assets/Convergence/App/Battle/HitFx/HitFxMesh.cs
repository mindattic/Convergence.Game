using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T3131: the hit-FX draw batch. Every stroke, flash, mark and particle of every live hit is a vertex-coloured
    /// triangle built here and sent as one mesh from the layer's generateVisualContent, so gradients run per vertex (a
    /// white-hot core into the tint into a transparent glow edge) instead of flat Painter2D fills. Buffers are reused
    /// frame to frame; nothing is allocated per hit.
    /// </summary>
    internal sealed class HitFxMesh
    {
        private const int MaxVerts = 60000;
        private const int Segments = 20;
        private readonly List<Vertex> verts = new List<Vertex>(4096);
        private readonly List<ushort> tris = new List<ushort>(12288);

        public void Clear() { verts.Clear(); tris.Clear(); }

        public void Flush(MeshGenerationContext ctx)
        {
            if (tris.Count == 0) return;
            var m = ctx.Allocate(verts.Count, tris.Count);
            for (int i = 0; i < verts.Count; i++) m.SetNextVertex(verts[i]);
            for (int i = 0; i < tris.Count; i++) m.SetNextIndex(tris[i]);
        }

        private bool Room(int n) => verts.Count + n <= MaxVerts;

        private int V(Vector2 p, Color c)
        {
            verts.Add(new Vertex { position = new Vector3(p.x, p.y, Vertex.nearZ), tint = c });
            return verts.Count - 1;
        }

        /// <summary>One triangle, wound clockwise on screen (y down) whichever order it is given in.</summary>
        private void T(int a, int b, int c)
        {
            Vector2 pa = verts[a].position, pb = verts[b].position, pc = verts[c].position;
            float cross = (pb.x - pa.x) * (pc.y - pa.y) - (pb.y - pa.y) * (pc.x - pa.x);
            if (cross < 0f) { int s = b; b = c; c = s; }
            tris.Add((ushort)a); tris.Add((ushort)b); tris.Add((ushort)c);
        }

        private void Q(int a, int b, int c, int d) { T(a, b, c); T(a, c, d); }

        private static Color A(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }

        /// <summary>A tapered stroke through <paramref name="n"/> points: per point a width and an alpha; across it six
        /// columns run transparent glow edge, tint body, white-hot core, core, body, glow edge. <paramref name="glow"/> is the
        /// glow's reach as a multiple of the body's half-width.</summary>
        public void Ribbon(Vector2[] pts, float[] w, float[] a, int n, Color hot, Color body, float glow)
        {
            if (n < 2 || !Room(n * 6)) return;
            int b0 = verts.Count;
            for (int i = 0; i < n; i++)
            {
                var t = pts[Mathf.Min(i + 1, n - 1)] - pts[Mathf.Max(i - 1, 0)];
                var nr = new Vector2(-t.y, t.x).normalized;
                float h = w[i] * 0.5f, al = a[i];
                V(pts[i] - nr * h * glow, A(body, 0f));
                V(pts[i] - nr * h, A(body, al * body.a));
                V(pts[i] - nr * h * 0.3f, A(hot, al));
                V(pts[i] + nr * h * 0.3f, A(hot, al));
                V(pts[i] + nr * h, A(body, al * body.a));
                V(pts[i] + nr * h * glow, A(body, 0f));
            }
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < 5; k++)
                {
                    int r0 = b0 + i * 6 + k, r1 = b0 + (i + 1) * 6 + k;
                    Q(r0, r0 + 1, r1 + 1, r1);
                }
        }

        /// <summary>A filled fan from <paramref name="c"/> out to the points: the swept area behind a stroke, clear at the
        /// pivot and <paramref name="rim"/> at the edge.</summary>
        public void Fan(Vector2 c, Vector2[] pts, float[] a, int n, Color rim)
        {
            if (n < 2 || !Room(n + 1)) return;
            int hub = V(c, A(rim, 0f));
            int b0 = verts.Count;
            for (int i = 0; i < n; i++) V(pts[i], A(rim, rim.a * a[i]));
            for (int i = 0; i < n - 1; i++) T(hub, b0 + i, b0 + i + 1);
        }

        /// <summary>A soft disc: <paramref name="inner"/> at the centre fading to <paramref name="outer"/> at the rim.</summary>
        public void Disc(Vector2 c, float r, Color inner, Color outer)
        {
            if (r <= 0.5f || !Room(Segments + 1)) return;
            int hub = V(c, inner);
            int b0 = verts.Count;
            for (int i = 0; i < Segments; i++)
            {
                float t = i * Mathf.PI * 2f / Segments;
                V(c + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * r, outer);
            }
            for (int i = 0; i < Segments; i++) T(hub, b0 + i, b0 + (i + 1) % Segments);
        }

        /// <summary>A ring of radius <paramref name="r"/>, brightest on its line and soft to <paramref name="w"/> either side;
        /// <paramref name="squash"/> below 1 flattens it into an ellipse lying on the ground.</summary>
        public void Ring(Vector2 c, float r, float w, Color col, float squash = 1f)
        {
            if (r <= 1f || w <= 0.2f || !Room(Segments * 3)) return;
            int b0 = verts.Count;
            for (int i = 0; i < Segments; i++)
            {
                float t = i * Mathf.PI * 2f / Segments;
                var d = new Vector2(Mathf.Cos(t), Mathf.Sin(t) * squash);
                V(c + d * Mathf.Max(0f, r - w), A(col, 0f));
                V(c + d * r, col);
                V(c + d * (r + w), A(col, 0f));
            }
            for (int i = 0; i < Segments; i++)
            {
                int a = b0 + i * 3, b = b0 + ((i + 1) % Segments) * 3;
                Q(a, a + 1, b + 1, b);
                Q(a + 1, a + 2, b + 2, b + 1);
            }
        }

        /// <summary>A square frame round <paramref name="c"/>: solid from <paramref name="half"/> out to half + w, soft for
        /// another w beyond (a portrait's rim lit by a blow, its face left clear).</summary>
        public void Frame(Vector2 c, float half, float w, Color col)
        {
            if (w <= 0.2f || !Room(12)) return;
            int b0 = verts.Count;
            for (int ring = 0; ring < 3; ring++)
            {
                float r = half + ring * w;
                var tint = ring == 2 ? A(col, 0f) : col;
                V(c + new Vector2(-r, -r), tint); V(c + new Vector2(r, -r), tint);
                V(c + new Vector2(r, r), tint); V(c + new Vector2(-r, r), tint);
            }
            for (int ring = 0; ring < 2; ring++)
                for (int k = 0; k < 4; k++)
                {
                    int a = b0 + ring * 4 + k, b = b0 + ring * 4 + (k + 1) % 4;
                    Q(a, b, b + 4, a + 4);
                }
        }

        /// <summary>A streak along <paramref name="dir"/> (unit): a bright head at <paramref name="p"/>, a tail fading out
        /// <paramref name="len"/> behind it.</summary>
        public void Streak(Vector2 p, Vector2 dir, float len, float wid, Color head)
        {
            if (!Room(4)) return;
            var nr = new Vector2(-dir.y, dir.x) * (wid * 0.5f);
            int tail = V(p - dir * len, A(head, 0f));
            int l = V(p - dir * (len * 0.2f) + nr, A(head, head.a * 0.8f));
            int tip = V(p + dir * wid, head);
            int r = V(p - dir * (len * 0.2f) - nr, A(head, head.a * 0.8f));
            Q(tail, l, tip, r);
        }

        /// <summary>A small rotated chip (wood, stone): a quad <paramref name="size"/> long, <paramref name="aspect"/> as wide.</summary>
        public void Chip(Vector2 c, float size, float aspect, float rot, Color col)
        {
            if (!Room(4)) return;
            var u = new Vector2(Mathf.Cos(rot), Mathf.Sin(rot)) * (size * 0.5f);
            var v = new Vector2(-u.y, u.x) * aspect;
            var dark = Color.Lerp(col, Color.black, 0.35f);
            dark.a = col.a;
            Q(V(c - u - v, col), V(c + u - v, col), V(c + u + v, dark), V(c - u + v, dark));
        }

        /// <summary>A four-point glint: two long rays, two short, a white-hot heart.</summary>
        public void Star(Vector2 c, float r, float rot, Color col)
        {
            if (r <= 1f || !Room(4 * 4 + Segments + 1)) return;
            for (int k = 0; k < 4; k++)
            {
                float t = rot + k * Mathf.PI * 0.5f, len = k % 2 == 0 ? r : r * 0.55f;
                var d = new Vector2(Mathf.Cos(t), Mathf.Sin(t));
                var nr = new Vector2(-d.y, d.x) * (r * 0.09f);
                Q(V(c, col), V(c + d * (len * 0.3f) + nr, A(col, col.a * 0.8f)), V(c + d * len, A(col, 0f)),
                  V(c + d * (len * 0.3f) - nr, A(col, col.a * 0.8f)));
            }
            Disc(c, r * 0.3f, A(Color.white, col.a), A(col, 0f));
        }
    }
}
