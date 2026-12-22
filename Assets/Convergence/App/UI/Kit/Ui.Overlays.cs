using System;
using System.Collections;
using System.Collections.Generic;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>The kit's overlay surfaces (docs/DESIGN_SYSTEM.md §4, GG-T2048): the modal window, the bottom and full-screen
    /// sheet, and the toast. Each sits on <see cref="GameApp.Overlay"/>; a modal or sheet stands on a <c>.veil</c> named
    /// <see cref="ModalVeil"/>, so Android Back answers the topmost one (<see cref="Confirm.CancelTop"/>) and a navigation
    /// clears it (<see cref="Confirm.DismissStale"/>).</summary>
    public static partial class Ui
    {
        /// <summary>The name every modal and sheet veil carries.</summary>
        public const string ModalVeil = "confirm-veil";

        /// <summary>Pads <paramref name="el"/> by the safe-area insets (<see cref="GameApp.SafeTop"/> etc.) plus
        /// <paramref name="extra"/>, and re-pads it whenever they change; stops listening once it leaves the panel. Put an
        /// overlay's controls in such an element and leave its veil / backdrop full-screen (GG-T2833).</summary>
        public static T SafeArea<T>(T el, float extra = 0f) where T : VisualElement
        {
            void Apply()
            {
                el.style.paddingTop = GameApp.SafeTop + extra;
                el.style.paddingBottom = GameApp.SafeBottom + extra;
                el.style.paddingLeft = GameApp.SafeLeft + extra;
                el.style.paddingRight = GameApp.SafeRight + extra;
            }
            Apply();
            el.RegisterCallback<AttachToPanelEvent>(_ => { Apply(); GameApp.SafeAreaChanged += Apply; });
            el.RegisterCallback<DetachFromPanelEvent>(_ => GameApp.SafeAreaChanged -= Apply);
            if (el.panel != null) GameApp.SafeAreaChanged += Apply;
            return el;
        }

        /// <summary>A modal window's share of the stage width.</summary>
        public const float ModalWidthPct = 76f;

        /// <summary>A bottom sheet's share of the usable stage height (the Abilities sheet's, GG-T1914).</summary>
        public const float SheetHeightPct = 62f;

        /// <summary>A centred modal window over the veil: <paramref name="title"/> as a wrapping heading when given, then the
        /// caller's content; put its answers in <see cref="ModalActions"/>. <paramref name="onCancel"/> is what Android Back
        /// answers (by default it just closes). It fades in unless Reduce Motion is on or <paramref name="animate"/> is false.
        /// Returns the window; its parent is the veil, which <see cref="CloseModal"/> takes away.</summary>
        public static VisualElement Modal(string title = null, Action onCancel = null, string name = null, bool animate = true)
        {
            var app = GameApp.I;
            var veil = El("fill veil col center", app.Overlay);
            veil.name = ModalVeil;
            veil.pickingMode = PickingMode.Position;
            SafeArea(veil); // the veil stays full-screen; the window stands inside the insets
            var w = Panel(veil, null, false, name);
            w.style.width = Length.Percent(ModalWidthPct);
            if (title != null) Heading(title, w); // one line (.kit-heading is nowrap): shrinks, then marquees (GG-T2811)
            veil.userData = onCancel ?? (Action)(() => veil.RemoveFromHierarchy());
            if (animate && !Tween.Calm) { veil.style.opacity = 0f; app.StartCoroutine(Tween.Fade(veil, 0f, 1f, Timing.Quick)); }
            return w;
        }

        /// <summary>A modal's answer row, right-aligned (Cancel, then the answer).</summary>
        public static VisualElement ModalActions(VisualElement modal)
        {
            var row = Actions(modal);
            row.style.justifyContent = Justify.FlexEnd;
            return row;
        }

        /// <summary>Takes away the modal holding <paramref name="modal"/> (its veil), or the veil itself.</summary>
        public static void CloseModal(VisualElement modal)
        {
            var veil = modal;
            while (veil != null && veil.name != ModalVeil) veil = veil.parent;
            (veil ?? modal)?.RemoveFromHierarchy();
        }

        /// <summary>The kit's sheet (§4), shaped like the Abilities sheet (GG-T1914): a compact window, full column width,
        /// rising from the thumb zone to <paramref name="heightPct"/> of the usable stage height; <paramref name="full"/>
        /// stretches it up to the safe top. A tap on the veil, Android Back or <see cref="CloseSheet"/> drops it away and
        /// runs <paramref name="onClose"/>. It rises over <see cref="Timing.Standard"/> and falls over <see cref="Timing.Quick"/>,
        /// held still under Reduce Motion. Returns the sheet window, named <paramref name="name"/>.</summary>
        public static VisualElement Sheet(string name, Action onClose = null, bool full = false, float heightPct = SheetHeightPct)
        {
            var app = GameApp.I;
            var veil = El("fill veil", app.Overlay);
            veil.name = ModalVeil;
            veil.pickingMode = PickingMode.Position;
            var sheet = Window(null, veil, "window--compact kit-sheet" + (full ? " kit-sheet--full" : ""));
            sheet.name = name;
            sheet.style.position = Position.Absolute;
            sheet.style.left = GameApp.SafeLeft + Fit.Inset + Fit.Edge;
            sheet.style.right = GameApp.SafeRight + Fit.Inset + Fit.Edge;
            sheet.style.bottom = GameApp.SafeBottom + Space.S16;
            if (full) sheet.style.top = GameApp.SafeTop + Space.S16;
            else sheet.style.height = Fit.H(heightPct);
            sheet.userData = onClose;
            veil.userData = (Action)(() => CloseSheet(sheet));
            veil.RegisterCallback<ClickEvent>(e => { if (e.target == veil) CloseSheet(sheet); });
            app.Audio?.Sfx("ui.menu.open"); // GG-T2900
            if (!Tween.Calm)
            {
                float h = (full ? Fit.Height : Fit.H(heightPct)) + GameApp.SafeBottom + Space.S16;
                sheet.style.translate = new Translate(0, h);
                veil.style.opacity = 0f;
                app.StartCoroutine(Tween.Run(Timing.Standard, k =>
                {
                    sheet.style.translate = new Translate(0, h * (1f - k));
                    veil.style.opacity = k;
                }, Ease.Out));
            }
            return sheet;
        }

        /// <summary>Drops <paramref name="sheet"/> away and runs its close action; at once when Reduce Motion is on or
        /// <paramref name="animate"/> is false. Nothing when it is already gone.</summary>
        public static void CloseSheet(VisualElement sheet, bool animate = true)
        {
            var veil = sheet?.parent;
            if (veil == null || veil.parent == null) return;
            var onClose = sheet.userData as Action;
            sheet.userData = null;
            veil.name = null; // no longer a Back target while it falls
            if (animate) GameApp.I?.Audio?.Sfx("ui.menu.close"); // GG-T2900: a player close, not a silent teardown
            if (!animate || Tween.Calm) { veil.RemoveFromHierarchy(); onClose?.Invoke(); return; }
            veil.pickingMode = PickingMode.Ignore;
            float h = sheet.layout.height + GameApp.SafeBottom + Space.S16;
            GameApp.I.StartCoroutine(Tween.Run(Timing.Quick, k =>
            {
                sheet.style.translate = new Translate(0, h * k);
                veil.style.opacity = 1f - k;
                if (k >= 1f) veil.RemoveFromHierarchy();
            }));
            onClose?.Invoke();
        }

        /// <summary>The kit's toast (§4): a small pane named <c>toast</c>, for <paramref name="seconds"/>, in the one toast lane
        /// (GG-T2415). Its home is the band just under the header (<see cref="Size.ToastTop"/> below the safe top, the same
        /// place on every screen, out of the thumb zone, GG-T2156); when a tab, button or other tappable (any
        /// <c>.pressable</c>), the battle board or another live toast is in that band, it takes the nearest free band instead,
        /// so it never covers a control, and it steers clear of text where a band allows (<see cref="LaneTop"/>).
        /// It lets taps through, and drops in and lifts out over time (a fade only under Reduce Motion).</summary>
        public static void Toast(string text, float seconds = 1.8f) => GameApp.I.StartCoroutine(ToastRoutine(text, seconds, null));

        /// <summary>GG-T2865: a toast that explains itself: a tap on it opens the glossary card for <paramref name="glossaryKey"/>
        /// (<see cref="TapTip{T}(T, string, bool?)"/>). No entry: a plain toast.</summary>
        public static void Toast(string text, float seconds, string glossaryKey) => GameApp.I.StartCoroutine(ToastRoutine(text, seconds, glossaryKey));

        /// <summary>Toasts an action's result and voices it: <paramref name="cue"/> on success, <c>ui.error</c> on a refusal; a
        /// success is saved unless <paramref name="persist"/> is off. No message: "Done." or "Can't do that." (GG-T3421).</summary>
        public static void Voice(Result r, string cue, float seconds = 1.8f, bool persist = true) => Voice(r.Ok, r.Message, cue, seconds, persist);

        /// <summary><see cref="Voice(Result, string, float, bool)"/> for an outcome that isn't a <see cref="Result"/>.</summary>
        public static void Voice(bool ok, string message, string cue, float seconds = 1.8f, bool persist = true)
        {
            Toast(message ?? UiText.Get(ok ? "common/done" : "common/cant"), seconds);
            GameApp.I.Audio?.Sfx(ok ? cue : "ui.error");
            if (ok && persist) GameApp.I.Persist();
        }

        private static IEnumerator ToastRoutine(string text, float seconds, string glossaryKey)
        {
            var t = Text(text, "toast shadow", GameApp.I.Overlay);
            t.name = "toast";
            t.pickingMode = PickingMode.Ignore;
            if (glossaryKey != null) TapTip(t, glossaryKey);
            float home = GameApp.SafeTop + Size.ToastTop;
            var lifted = new Translate(0, Tween.Calm ? 0f : -Kit.Gap);
            t.style.top = home;
            t.style.opacity = 0;
            t.style.translate = lifted;
            yield return null; // one layout pass sizes the pane
            if (t.panel != null) t.style.top = LaneTop(t, home);
            t.style.opacity = 1;
            t.style.translate = new Translate(0, 0);
            yield return new WaitForSecondsRealtime(seconds);
            t.style.opacity = 0;
            t.style.translate = lifted;
            yield return new WaitForSecondsRealtime(Timing.Standard);
            t.RemoveFromHierarchy();
        }

        /// <summary>GG-T2415: the top (in overlay px) of the band nearest <paramref name="home"/> that fits
        /// <paramref name="toast"/> between the safe top and the safe bottom, across the pane's width, without covering a shown
        /// tappable, the battle board (every tile counts, actors or not) or another toast, and, where a band allows it,
        /// without covering text (pane headers, labels) either: failing that it takes the free band over the least text, so
        /// background art before words. <paramref name="home"/> itself when it is clear or nothing fits.</summary>
        private static float LaneTop(VisualElement toast, float home)
        {
            var overlay = GameApp.I.Overlay;
            float h = toast.layout.height, left = toast.layout.xMin, right = toast.layout.xMax;
            if (float.IsNaN(h) || h <= 0f || float.IsNaN(left)) return home;
            float floor = GameApp.SafeTop, ceil = GameApp.StageHeight - GameApp.SafeBottom;
            var blocked = new List<Vector2>();
            var worded = new List<Vector2>();
            void Block(List<Vector2> into, float top, float bottom, float xMin, float xMax)
            {
                if (xMax > left && xMin < right && bottom > top) into.Add(new Vector2(top, bottom));
            }
            void Shown(List<Vector2> into, VisualElement e)
            {
                if (!ShownRect(e, out var world)) return;
                var r = overlay.WorldToLocal(world);
                Block(into, r.yMin, r.yMax, r.xMin, r.xMax);
            }
            GameApp.I.Stage.Query(className: "pressable").ForEach(e => Shown(blocked, e));
            GameApp.I.Stage.Query("board").ForEach(e => Shown(blocked, e));
            GameApp.I.Stage.Query<TextElement>().ForEach(e =>
            {
                if (e.name != "toast" && !string.IsNullOrWhiteSpace(e.text)) Shown(worded, e);
            });
            overlay.Query("toast").ForEach(o =>
            {
                if (o == toast || o.style.top.keyword != StyleKeyword.Undefined) return;
                float oh = o.layout.height;
                if (float.IsNaN(oh)) return;
                Block(blocked, o.style.top.value.value, o.style.top.value.value + oh, o.layout.xMin, o.layout.xMax);
            });
            bool Free(float top) =>
                top >= floor && top + h <= ceil && !blocked.Exists(b => top < b.y && top + h > b.x);
            float Words(float top)
            {
                float covered = 0f;
                foreach (var w in worded) covered += Mathf.Max(0f, Mathf.Min(top + h, w.y) - Mathf.Max(top, w.x));
                return covered;
            }
            if (Free(home) && Words(home) <= 0f) return home;
            float best = home, bestWords = Free(home) ? Words(home) : float.MaxValue, bestDist = 0f;
            foreach (var list in new[] { blocked, worded })
                foreach (var b in list)
                    foreach (float top in new[] { b.y + Kit.Gap, b.x - Kit.Gap - h })
                    {
                        if (!Free(top)) continue;
                        float words = Words(top), dist = Mathf.Abs(top - home);
                        if (words < bestWords || (words == bestWords && dist < bestDist)) { best = top; bestWords = words; bestDist = dist; }
                    }
            return best;
        }

        /// <summary>Whether <paramref name="e"/> is drawn (it and every ancestor displayed, visible and not transparent) and
        /// its world rect clipped to any scroll view it sits in (a row scrolled out of view covers nothing).</summary>
        private static bool ShownRect(VisualElement e, out Rect world)
        {
            world = e.worldBound;
            for (var a = e; a != null; a = a.hierarchy.parent)
            {
                var rs = a.resolvedStyle;
                if (rs.display == DisplayStyle.None || rs.visibility == Visibility.Hidden || rs.opacity <= 0f) return false;
                if (a != e && a is ScrollView sv)
                {
                    var v = sv.contentViewport.worldBound;
                    float xMin = Mathf.Max(world.xMin, v.xMin), yMin = Mathf.Max(world.yMin, v.yMin);
                    float xMax = Mathf.Min(world.xMax, v.xMax), yMax = Mathf.Min(world.yMax, v.yMax);
                    if (xMax <= xMin || yMax <= yMin) return false;
                    world = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
                }
            }
            return world.width > 0f && world.height > 0f && !float.IsNaN(world.width);
        }
    }
}
