using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    // MA:ARCH(GG-T2872 < GG-T3734) Loading veil
    //   Purpose:   says the game is working when a screen change takes longer than a moment.
    //   Shape:     ScreenRouter owns one LoadingVeil, drawn on its fade; three crescents turn over the loading bar.
    //   Flow:      the router's fade is down -> Begin -> shown after Timing.LoadingDelay -> held at least Timing.LoadingMin,
    //              before the new screen mounts -> End, and the fade lifts.
    //   Contracts: a quick change never shows it. Reduce Motion slows the crescents, never stops them (a still spinner reads
    //              as a hang). Automation reads it as state.loading.
    //   Files:     this, ScreenRouter.cs, Tokens.cs (Timing).

    /// <summary>GG-T2872: the loading veil and its three-crescent spinner.</summary>
    public sealed class LoadingVeil
    {
        /// <summary>Seconds a crescent takes to turn once, outer to inner; the middle one turns the other way. Reduce Motion
        /// multiplies them by <see cref="CalmSlowdown"/>.</summary>
        private static readonly float[] TurnSeconds = { 1.6f, -1.2f, 0.9f };
        private const float CalmSlowdown = 3f;

        private readonly VisualElement root;
        private readonly VisualElement[] crescents = new VisualElement[TurnSeconds.Length];
        private readonly VisualElement bar, fill;
        private readonly IVisualElementScheduledItem tick;
        private float beganAt, shownAt;

        /// <summary>The spinner is up (automation reads it as <c>state.loading</c>).</summary>
        public bool Shown { get; private set; }

        /// <summary>Shown, but not yet for long enough to be read: the router waits, so it never blinks past.</summary>
        public bool Holding => Shown && Time.realtimeSinceStartup - shownAt < Timing.LoadingMin;

        public LoadingVeil(VisualElement fade)
        {
            root = Ui.El("fill col center loading-veil", fade);
            root.name = "loading-veil";
            root.pickingMode = PickingMode.Ignore;
            float size = Size.Cell;
            var spinner = Ui.NoTip(Ui.El(null, root), "says only that the game is loading, under a word that says so");
            spinner.name = "loading-spinner";
            spinner.style.width = spinner.style.height = size;
            for (int i = 0; i < crescents.Length; i++)
            {
                var c = crescents[i] = Ui.El("fill", spinner);
                float radius = size * (0.46f - 0.15f * i);
                c.pickingMode = PickingMode.Ignore;
                c.generateVisualContent += ctx => DrawCrescent(ctx, radius);
            }
            var label = Ui.Text(UiText.Get("common/loading"), "kit-caption", root);
            label.style.color = Palette.GoldLight;
            label.style.marginTop = Space.S24;
            label.style.marginBottom = Space.S8;
            bar = Ui.El(null, root);
            bar.name = "loading-track";
            bar.style.width = Length.Percent(50);
            bar.style.height = Size.Track;
            bar.style.backgroundColor = Palette.White.WithA(0.12f);
            bar.style.overflow = Overflow.Hidden;
            Ui.Round(bar, Radius.R3);
            fill = Ui.El(null, bar);
            fill.name = "loading-fill";
            fill.style.height = Length.Percent(100);
            fill.style.backgroundColor = Palette.Gold;
            root.style.display = DisplayStyle.None;
            tick = root.schedule.Execute(Tick).Every(16);
            tick.Pause();
        }

        /// <summary>A screen change is under way behind the fade; the spinner shows if it is still going after a moment.</summary>
        public void Begin()
        {
            beganAt = Time.realtimeSinceStartup;
            Shown = false;
            bar.style.visibility = Visibility.Hidden;
            root.style.display = DisplayStyle.Flex;
            root.RemoveFromClassList("loading-veil--on");
            tick.Resume();
        }

        /// <summary>How far a screen's own loading has got, 0..1; a change that reports none shows no bar.</summary>
        public void Progress(float k)
        {
            bar.style.visibility = Visibility.Visible;
            fill.style.width = Length.Percent(Mathf.Clamp01(k) * 100f);
        }

        public void End()
        {
            tick.Pause();
            Shown = false;
            root.style.display = DisplayStyle.None;
        }

        private void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (!Shown && now - beganAt >= Timing.LoadingDelay)
            {
                Shown = true;
                shownAt = now;
                root.AddToClassList("loading-veil--on");
            }
            if (!Shown) return;
            for (int i = 0; i < crescents.Length; i++)
                crescents[i].style.rotate = new Rotate(now / (TurnSeconds[i] * (Tween.Calm ? CalmSlowdown : 1f)) % 1f * 360f);
        }

        /// <summary>Three quarters of a ring, like the MindAttic spinner's.</summary>
        private static void DrawCrescent(MeshGenerationContext ctx, float radius)
        {
            var p = ctx.painter2D;
            p.strokeColor = Palette.Gold;
            p.lineWidth = Size.Bar;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.Arc(ctx.visualElement.contentRect.center, radius, 0f, 270f);
            p.Stroke();
        }
    }
}
