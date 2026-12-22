using Convergence.App.Dev;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    // MA:ARCH(GG-T3737 < GG-T3701) Aura ribbon
    //   Purpose:   energy visibly flows from a supporter, or a shard, into the unit it empowers (GG-T3240).
    //   Shape:     one VisualElement and one mesh per ribbon: a solid translucent band with oil-on-water colour.
    //   Flow:      PrepBeat / ShardComboAnim / ShardAbilityCurrencyStream -> new AuraRibbon -> Show(head, tail, alpha) each
    //              frame -> removed by its beat, or by DropShardFx when a playback is stopped.
    //   Contracts: no particles. Still (Reduce Motion) draws a straight band with nothing moving. The feel numbers are
    //              dials (aura.*, docs/FEEL_LAB.md).
    //   Files:     this, BattleScreen.PincerBeats.cs, BattleScreen.Shards.cs, FeelDials.cs.

    /// <summary>GG-T3240: a band of flowing energy from one point to another. Its middle is solid and translucent, its edges
    /// soften over a few pixels, and thin-film colour (<see cref="LifeSheen"/>'s) drifts toward the target over the
    /// supporter's own colour. <see cref="Show"/> says how much of it is out: the head runs to the target, then the tail
    /// follows it in as the target absorbs it.</summary>
    public sealed class AuraRibbon : VisualElement
    {
        /// <summary>The band's full width at its middle (board px, a tile is 180) and how far its gentle wave swings.</summary>
        public const float BandWidth = 46f, WaveSwing = 16f;
        /// <summary>How solid the band is: 1 hides what is under it.</summary>
        public const float BandOpacity = 0.78f;
        /// <summary>Seconds a supporter's ribbon takes to arrive, which is when the next supporter starts.</summary>
        public const float StepSeconds = 0.24f;
        /// <summary>Semitones each supporter's charge sound climbs over the one before it, and the most it climbs in all.</summary>
        public const float PitchSemitones = 2f, MaxSemitones = 14f;
        public const string WidthDial = "aura.width", WaveDial = "aura.wave", OpacityDial = "aura.opacity", StepDial = "aura.step", PitchDial = "aura.pitch";

        /// <summary>Seconds between one supporter and the next.</summary>
        public static float Step => FeelDials.Get(StepDial, StepSeconds);

        /// <summary>The charge sound's pitch for the <paramref name="step"/>th supporter of a pincer (1 = the first).</summary>
        public static float PitchOf(int step) =>
            Mathf.Pow(2f, Mathf.Min(MaxSemitones, Mathf.Max(0, step - 1) * FeelDials.Get(PitchDial, PitchSemitones)) / 12f);

        private const int Samples = 28;
        /// <summary>Px over which each end of the band rounds off, and how narrow it leaves its source and meets its target.</summary>
        private const float Cap = 46f, EndWidth = 0.5f;
        /// <summary>Px of band per full turn of the film's colours, and how fast they run along it (turns per second).</summary>
        private const float FilmLength = 420f, FilmDrift = 0.55f;
        /// <summary>Across the band: where each row of vertices sits (-1 to 1), how solid it is, and how white (the sheen).</summary>
        private static readonly float[] Across = { -1f, -0.74f, -0.4f, -0.08f, 0.74f, 1f };
        private static readonly float[] Solid = { 0f, 1f, 0.92f, 0.86f, 1f, 0f };
        private static readonly float[] Sheen = { 0.1f, 0.15f, 0.6f, 0.2f, 0.05f, 0f };

        private readonly Vector2 span;
        private readonly Color light;
        private readonly float width, wave, solidity;
        private readonly bool still;
        private float head, tail, alpha;

        /// <param name="scale">Scale on the band's width: a shard's stream to a supporter is thinner than its attackers'.</param>
        /// <param name="still">Reduce Motion: a straight band whose colours do not move.</param>
        public AuraRibbon(Vector2 from, Vector2 to, Color light, float scale, bool still)
        {
            name = "aura-ribbon";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = from.x; style.top = from.y;
            style.width = style.height = Size.Hairline; // it draws past its box, from its own corner
            span = to - from;
            this.light = light;
            this.still = still;
            width = FeelDials.Get(WidthDial, BandWidth) * scale;
            wave = still ? 0f : Mathf.Min(FeelDials.Get(WaveDial, WaveSwing), span.magnitude * 0.12f);
            solidity = FeelDials.Get(OpacityDial, BandOpacity);
            generateVisualContent += Draw;
        }

        /// <summary>Draws the band from <paramref name="tail"/> to <paramref name="head"/> (0 at the source, 1 at the target).</summary>
        public void Show(float head, float tail, float alpha)
        {
            this.head = Mathf.Clamp01(head); this.tail = Mathf.Clamp01(tail); this.alpha = Mathf.Clamp01(alpha);
            MarkDirtyRepaint();
        }

        /// <summary>The middle of the band <paramref name="u"/> of the way along: a wave that is still at both ends.</summary>
        private Vector2 At(float u, Vector2 normal, float clock) =>
            span * u + normal * (wave * Mathf.Sin(Mathf.PI * u) * Mathf.Sin(2f * Mathf.PI * (u * 1.25f - clock * 0.9f)));

        private void Draw(MeshGenerationContext ctx)
        {
            float length = span.magnitude;
            if (alpha <= 0f || length < 1f || (head - tail) * length < 2f) return;
            float clock = still ? 0f : Tween.Clock;
            var dir = span / length;
            var side = new Vector2(-dir.y, dir.x);
            int rows = Across.Length;
            var mesh = ctx.Allocate((Samples + 1) * rows, Samples * (rows - 1) * 6);
            for (int i = 0; i <= Samples; i++)
            {
                float u = Mathf.Lerp(tail, head, i / (float)Samples);
                var p = At(u, side, clock);
                var tan = (At(u + 0.01f, side, clock) - At(u - 0.01f, side, clock)).normalized;
                var normal = new Vector2(-tan.y, tan.x);
                float toEnd = Mathf.Clamp01(Mathf.Min(u - tail, head - u) * length / Cap);
                float half = 0.5f * width * Mathf.Lerp(EndWidth, 1f, Mathf.Sin(Mathf.PI * u)) * Mathf.Sqrt(1f - (1f - toEnd) * (1f - toEnd));
                for (int r = 0; r < rows; r++)
                {
                    var c = LifeSheen.FilmAt(u * length / FilmLength + Across[r] * 0.14f - clock * FilmDrift);
                    c = Color.Lerp(Color.Lerp(c, light, 0.4f), Palette.White, Sheen[r]).WithA(alpha * solidity * Solid[r]);
                    var v = p + normal * (half * Across[r]);
                    mesh.SetNextVertex(new Vertex { position = new Vector3(v.x, v.y, Vertex.nearZ), tint = c });
                }
            }
            for (int i = 0; i < Samples; i++)
                for (int r = 0; r < rows - 1; r++)
                {
                    ushort a = (ushort)(i * rows + r), b = (ushort)(a + rows), c = (ushort)(a + 1), d = (ushort)(b + 1);
                    mesh.SetNextIndex(a); mesh.SetNextIndex(b); mesh.SetNextIndex(c);
                    mesh.SetNextIndex(c); mesh.SetNextIndex(b); mesh.SetNextIndex(d);
                }
        }
    }
}
