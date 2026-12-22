using Convergence.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    // MA:ARCH(GG-T3737 < GG-T3701) Wall break burst
    //   Purpose:   an armor wall breaking throws shrapnel you can see at phone size (GG-T3297).
    //   Shape:     one VisualElement and one mesh for the whole burst: a flash on the broken edge, then plates with streaks.
    //   Flow:      PlateBrokenAnim and the Hit Lab's Strip -> WallBurst.Play(host, layer, at, edge) -> removes itself.
    //   Contracts: runs on its own and never holds the playback. Callers skip it under Reduce Motion. Size and life are
    //              dials (hit.shrapnel-*, docs/FEEL_LAB.md).
    //   Files:     this, BattleScreen.Fx.cs, HitLabRoom.cs, HitFeel.cs.

    /// <summary>GG-T3297: the shrapnel of one broken armor wall: a white-hot flash along the edge that broke, then jagged
    /// steel thrown out from it, spinning and falling, each piece with a streak behind it and an ink rim so it reads on a
    /// bright board and a dark one.</summary>
    public sealed class WallBurst : VisualElement
    {
        private const int Pieces = 18;
        /// <summary>Px a second squared the pieces fall at, and the seconds the flash lasts.</summary>
        private const float Fall = 1100f, FlashSeconds = 0.14f;
        /// <summary>Seconds of flight each streak trails.</summary>
        private const float StreakSeconds = 0.07f;

        private struct Piece { public Vector2 Start, Velocity; public float Long, Wide, Angle, Spin; public Color Color; }

        private readonly Piece[] pieces = new Piece[Pieces];
        private readonly Vector2 along, outward;
        private readonly float seconds;
        private float age;

        private WallBurst(Vector2 at, Coord edge)
        {
            name = "wall-burst";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = at.x; style.top = at.y;
            style.width = style.height = Size.Hairline; // it draws past its box, from its own corner
            outward = new Vector2(edge.X, edge.Y);
            along = new Vector2(-outward.y, outward.x);
            seconds = HitFeel.ShrapnelLife;
            float scale = HitFeel.Shrapnel;
            for (int i = 0; i < Pieces; i++)
            {
                float place = (i + Random.value) / Pieces - 0.5f; // spread along the edge, thrown out fanwise
                pieces[i] = new Piece
                {
                    Start = along * (place * BoardView.Tile * 0.85f),
                    Velocity = outward * Random.Range(260f, 620f) + along * (place * 700f + Random.Range(-90f, 90f)) + new Vector2(0f, Random.Range(-420f, -140f)),
                    Long = Random.Range(28f, 58f) * scale, Wide = Random.Range(12f, 26f) * scale,
                    Angle = Random.Range(0f, 360f), Spin = Random.Range(-620f, 620f),
                    Color = i % 4 == 0 ? Palette.Vfx.WallSteel : i % 4 == 1 ? Palette.White : Palette.Vfx.Shard,
                };
            }
            generateVisualContent += Draw;
        }

        /// <summary>Throws the burst from <paramref name="at"/> on <paramref name="layer"/>, out from <paramref name="edge"/>.</summary>
        public static void Play(MonoBehaviour host, VisualElement layer, Vector2 at, Coord edge)
        {
            var burst = new WallBurst(at, edge);
            layer.Add(burst);
            host.StartCoroutine(Tween.Run(burst.seconds, k =>
            {
                burst.age = k * burst.seconds;
                burst.MarkDirtyRepaint();
                if (k >= 1f) burst.RemoveFromHierarchy();
            }));
        }

        private void Draw(MeshGenerationContext ctx)
        {
            bool flash = age < FlashSeconds;
            int quads = flash ? 2 : 0;
            var mesh = ctx.Allocate((quads + Pieces * 2) * 4 + Pieces * 3, (quads + Pieces * 2) * 6 + Pieces * 3);
            int n = 0;
            if (flash)
            {
                float f = 1f - age / FlashSeconds, reach = BoardView.Tile * 0.55f;
                var clear = Palette.Vfx.Spark.WithA(0f);
                var hot = Palette.White.WithA(f);
                Vector2 a = along * reach, o = outward * (BoardView.Tile * 0.3f);
                n = Quad(mesh, n, -a - o, a - o, a, -a, clear, hot);
                n = Quad(mesh, n, -a, a, a + o, -a + o, hot, clear);
            }
            // Solid for most of its flight, then gone: a slow fade is what made the old burst hard to see.
            float alpha = Mathf.Clamp01((seconds - age) / (seconds * 0.35f));
            foreach (var p in pieces)
            {
                var at = p.Start + p.Velocity * age + new Vector2(0f, 0.5f * Fall * age * age);
                var speed = p.Velocity + new Vector2(0f, Fall * age);
                var dir = speed.normalized;
                var cross = new Vector2(-dir.y, dir.x) * (p.Wide * 0.45f);
                n = Triangle(mesh, n, at + cross, at - cross, at - speed * Mathf.Min(age, StreakSeconds), Palette.Vfx.Spark.WithA(0.75f * alpha), Palette.Vfx.Spark.WithA(0f));
                float ang = (p.Angle + p.Spin * age) * Mathf.Deg2Rad;
                Vector2 x = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)), y = new Vector2(-x.y, x.x);
                n = Shard(mesh, n, at, x * (p.Long * 0.5f + 4f), y * (p.Wide * 0.5f + 4f), Palette.Ink.WithA(0.85f * alpha));
                n = Shard(mesh, n, at, x * (p.Long * 0.5f), y * (p.Wide * 0.5f), p.Color.WithA(alpha));
            }
        }

        /// <summary>A jagged plate: a quad with one short corner.</summary>
        private static int Shard(MeshWriteData mesh, int n, Vector2 at, Vector2 x, Vector2 y, Color c) =>
            Quad(mesh, n, at - x - y * 0.5f, at + x * 0.7f - y, at + x + y * 0.6f, at - x * 0.8f + y, c, c);

        /// <summary>Corners clockwise on screen (UI Toolkit culls the other side); the first two take
        /// <paramref name="first"/>, the last two <paramref name="second"/>. A mirrored quad is turned back round.</summary>
        private static int Quad(MeshWriteData mesh, int n, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color first, Color second)
        {
            Put(mesh, a, first); Put(mesh, b, first); Put(mesh, c, second); Put(mesh, d, second);
            Face(mesh, a, b, c, n, n + 1, n + 2);
            Face(mesh, a, c, d, n, n + 2, n + 3);
            return n + 4;
        }

        private static int Triangle(MeshWriteData mesh, int n, Vector2 a, Vector2 b, Vector2 tip, Color wide, Color end)
        {
            Put(mesh, a, wide); Put(mesh, b, wide); Put(mesh, tip, end);
            Face(mesh, a, b, tip, n, n + 1, n + 2);
            return n + 3;
        }

        private static void Put(MeshWriteData mesh, Vector2 p, Color c) =>
            mesh.SetNextVertex(new Vertex { position = new Vector3(p.x, p.y, Vertex.nearZ), tint = c });

        private static void Face(MeshWriteData mesh, Vector2 a, Vector2 b, Vector2 c, int ia, int ib, int ic)
        {
            bool clockwise = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) >= 0f;
            mesh.SetNextIndex((ushort)ia); mesh.SetNextIndex((ushort)(clockwise ? ib : ic)); mesh.SetNextIndex((ushort)(clockwise ? ic : ib));
        }
    }
}
