#if CONVERGENCE_DEV || UNITY_EDITOR
using System.Globalization;
using Convergence.Core.Content;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App.Dev
{
    /// <summary>
    /// GG-T3348: the lab's dial panel, sliding in from the right over the room (the room stays live on its left, so a dial
    /// can be turned and felt at once). One row per <see cref="FeelDials.All"/> dial: its label (a tap-tip says what it
    /// drives, its range and its shipped value), a − / + stepper by the dial's step and a slider track to drag. Copy values
    /// puts the set on the clipboard and in the log as C# (<see cref="FeelDials.CopyValues"/>); Shipped puts every dial back.
    /// Values save to this device's dev prefs as they change. Dev text, English only.
    /// </summary>
    public sealed class FeelDialPanel
    {
        /// <summary>The panel's share of the stage width.</summary>
        public const float WidthPct = 72f;

        private VisualElement window;
        private readonly string room;

        public bool IsOpen => window != null && window.parent != null;

        private FeelDialPanel(string room) { this.room = room; }

        public static FeelDialPanel Open(string room)
        {
            var p = new FeelDialPanel(room);
            p.Build();
            return p;
        }

        private void Build()
        {
            var app = GameApp.I;
            window = Ui.Window("Feel dials", app.Overlay, "window--compact");
            window.name = "feel-dial-panel";
            window.style.position = Position.Absolute;
            window.style.right = Space.S0;
            window.style.top = GameApp.SafeTop + Space.S16;
            window.style.bottom = GameApp.SafeBottom + Space.S16;
            window.style.width = Fit.W(WidthPct);
            var list = Ui.List(window);
            list.name = "feel-dial-list";
            foreach (var d in FeelDials.All) Row(d, list);
            var actions = Ui.Actions(window);
            Ui.Button("Copy values", () =>
            {
                FeelDials.CopyValues(room);
                app.Toast("Dial values copied (also in the log)");
            }, "btn--primary btn--small", actions).name = "feel-dial-copy";
            Ui.Button("Shipped", () => { FeelDials.ResetAll(); Rebuild(list); }, "btn--small", actions).name = "feel-dial-shipped";
            Ui.Button("Close", () => Close(true), "btn--small", actions).name = "feel-dial-close";

            if (!Tween.Calm)
            {
                float w = Fit.W(WidthPct);
                window.style.translate = new Translate(w, 0);
                app.StartCoroutine(Tween.Run(Timing.Standard, k => window.style.translate = new Translate(w * (1f - k), 0), Ease.Out));
            }
        }

        private void Rebuild(VisualElement list)
        {
            list.Clear();
            foreach (var d in FeelDials.All) Row(d, list);
        }

        public void Close(bool animate)
        {
            var w = window;
            window = null;
            if (w == null || w.parent == null) return;
            if (!animate || Tween.Calm) { w.RemoveFromHierarchy(); return; }
            float width = w.layout.width > 0 ? w.layout.width : Fit.W(WidthPct);
            GameApp.I.StartCoroutine(Tween.Run(Timing.Quick, k =>
            {
                w.style.translate = new Translate(width * k, 0);
                if (k >= 1f) w.RemoveFromHierarchy();
            }));
        }

        private static string Fmt(FeelDial d, float v) =>
            d.Whole ? Mathf.RoundToInt(v).ToString(CultureInfo.InvariantCulture) : v.ToString("0.###", CultureInfo.InvariantCulture);

        private static void Row(FeelDial d, VisualElement list)
        {
            var block = Ui.El("col", list);
            block.name = "dial-" + d.Id;
            block.style.marginBottom = Space.S16;
            var head = Ui.El("row", block);
            head.style.alignItems = Align.Center;
            var label = Ui.Text(d.Label + (d.Kind == FeelDialKind.Core ? " (core)" : ""), "small", head);
            label.style.flexGrow = 1;
            Ui.TapTip(label, new GlossaryEntry
            {
                Id = "dial:" + d.Id, Term = d.Label,
                Text = $"{d.Drives} Range {Fmt(d, d.Min)} to {Fmt(d, d.Max)}, step {Fmt(d, d.Step)}; shipped {Fmt(d, d.Default)} ({d.Constant}).",
            });

            var controls = Ui.El("row", block);
            controls.style.alignItems = Align.Center;
            var track = Ui.El(null, controls);
            track.name = "dial-" + d.Id + "-track";
            track.style.flexGrow = 1; track.style.flexShrink = 1;
            track.style.height = Size.Target;
            track.style.justifyContent = Justify.Center;
            track.style.marginRight = Space.S16;
            var bar = Ui.El(null, track);
            bar.pickingMode = PickingMode.Ignore;
            bar.style.height = Size.Crack;
            bar.style.backgroundColor = Palette.Ink.WithA(0.85f);
            Ui.Round(bar, Size.Bar);
            bar.style.overflow = Overflow.Hidden;
            var fill = Ui.El(null, bar);
            fill.pickingMode = PickingMode.Ignore;
            fill.style.height = Length.Percent(100);
            fill.style.backgroundColor = d.Kind == FeelDialKind.Core ? Palette.Mana : Palette.Neutral;
            var mark = Ui.El(null, track);
            mark.pickingMode = PickingMode.Ignore;
            mark.style.position = Position.Absolute;
            mark.style.top = mark.style.bottom = Space.S8;
            mark.style.width = Size.Hairline;
            mark.style.backgroundColor = Palette.Text;
            mark.style.left = Length.Percent(Share(d, d.Default) * 100f);

            Label value = null;
            void Show(float v)
            {
                value.text = Fmt(d, v);
                value.EnableInClassList("gold", !Mathf.Approximately(v, d.Default));
                fill.style.width = Length.Percent(Share(d, v) * 100f);
            }
            void Set(float v) => Show(FeelDials.Set(d.Id, v));
            value = Ui.Stepper(controls, "", () => Set(FeelDials.Value(d) - d.Step), () => Set(FeelDials.Value(d) + d.Step), out var minus, out var plus);
            minus.name = "dial-" + d.Id + "-down";
            plus.name = "dial-" + d.Id + "-up";
            value.name = "dial-" + d.Id + "-value";
            Show(FeelDials.Value(d));

            void FromPointer(Vector2 local)
            {
                float w = track.contentRect.width;
                if (w <= 0) return;
                Set(d.Min + Mathf.Clamp01(local.x / w) * (d.Max - d.Min));
            }
            track.RegisterCallback<PointerDownEvent>(e => { track.CapturePointer(e.pointerId); FromPointer(e.localPosition); e.StopPropagation(); });
            track.RegisterCallback<PointerMoveEvent>(e => { if (track.HasPointerCapture(e.pointerId)) { FromPointer(e.localPosition); e.StopPropagation(); } });
            track.RegisterCallback<PointerUpEvent>(e => { if (track.HasPointerCapture(e.pointerId)) track.ReleasePointer(e.pointerId); });
        }

        private static float Share(FeelDial d, float v) => d.Max > d.Min ? Mathf.Clamp01((v - d.Min) / (d.Max - d.Min)) : 1f;
    }
}
#endif
