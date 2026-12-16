using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T1804: the full-art preview. Heroes are drawn as their thumbnail everywhere outside the story and reveals; tapping
    /// one calls <see cref="Open"/> to see the whole figure (the look the player picked, <see cref="Art.PortraitFigure(string)"/>)
    /// in a veil over the page: wheel or pinch zooms, a drag pans (clamped to the art), a double tap zooms in or back out,
    /// the +/- buttons do the same for anyone without a wheel or two fingers, and Close or Back dismisses it.
    /// </summary>
    public static class ArtPreview
    {
        public const string VeilName = "art-preview";
        private const float MaxZoom = 4f;
        private const float ButtonStep = 1.4f;
        private const float DoubleTapZoom = 2.5f;

        public static bool IsOpen => GameApp.I?.Overlay?.Q(VeilName) != null;

        /// <summary>Opens the preview for <paramref name="classId"/>; no art or one already open does nothing.</summary>
        public static void Open(string classId)
        {
            var app = GameApp.I;
            if (app?.Overlay == null || IsOpen) return;
            var fig = Art.PortraitFigure(classId);
            if (fig == null) return;
            app.Audio?.Sfx("ui.click");

            var veil = Ui.El("fill veil", app.Overlay);
            veil.name = VeilName;
            veil.pickingMode = PickingMode.Position;
            veil.style.backgroundColor = Palette.Ink.WithA(0.94f);

            var view = new PanZoomView { MinScale = 1f, MaxScale = MaxZoom };
            view.style.position = Position.Absolute;
            view.style.left = view.style.top = view.style.right = view.style.bottom = Space.S0;
            veil.Add(view);

            var art = Ui.El(null, view);
            art.name = "art-preview-image";
            art.pickingMode = PickingMode.Ignore;
            art.style.backgroundImage = new StyleBackground(fig);
            art.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            float aspect = fig.rect.width / Mathf.Max(1f, fig.rect.height);
            view.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                var v = view.layout.size;
                if (float.IsNaN(v.x) || v.x <= 0f || v.y <= 0f) return;
                float w = Mathf.Min(v.x, v.y * aspect);
                art.style.width = w;
                art.style.height = w / aspect;
            });

            view.RegisterCallback<ClickEvent>(e =>
            {
                if (e.clickCount < 2) return;
                view.ZoomTo(view.Scale > 1.05f ? 1f : DoubleTapZoom);
            });

            // Controls live in an inset layer so the Dynamic Island / home bar never cover them (GG-T2833); the veil stays full-screen.
            var layer = Ui.SafeArea(Ui.El(null, veil), Space.S16);
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.top = layer.style.right = layer.style.bottom = Space.S0;
            layer.pickingMode = PickingMode.Ignore;
            layer.style.flexDirection = FlexDirection.Row;
            layer.style.justifyContent = Justify.SpaceBetween;
            layer.style.alignItems = Align.FlexStart;
            var back = RowIcon.IconButton(UiText.Get("common/back"), RowKind.Close, () => Close(), "btn--small", layer);
            back.name = "art-close";
            var bar = Ui.El("row", layer);
            Ui.Button("-", () => view.ZoomTo(view.Scale / ButtonStep), "btn--small", bar).name = "art-zoom-out";
            Ui.Button("+", () => view.ZoomTo(view.Scale * ButtonStep), "btn--small", bar).name = "art-zoom-in";
        }

        /// <summary>Closes the preview if it is up (Back and Escape); true when it was.</summary>
        public static bool Close()
        {
            var veil = GameApp.I?.Overlay?.Q(VeilName);
            if (veil == null) return false;
            GameApp.I.Audio?.Sfx("ui.cancel");
            veil.RemoveFromHierarchy();
            return true;
        }
    }
}
