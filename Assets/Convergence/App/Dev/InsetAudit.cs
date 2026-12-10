#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App.Dev
{
    /// <summary>
    /// GG-T2836: with faked insets in force (<c>-safeArea top,bottom[,left,right]</c> or the automation <c>safearea</c>
    /// endpoint), lists every shown <see cref="Button"/> under the stage whose worldBound overlaps a top, bottom, left or
    /// right inset band (bible 8 DoD item 10, DESIGN_SYSTEM R10). Veils, backdrops and art may bleed under the bands; a
    /// control may not. The automation <c>insetaudit</c> route and <c>tools/harness.py insets</c> call it.
    /// </summary>
    public static class InsetAudit
    {
        public sealed class Hit
        {
            public string Band; // top, bottom, left, right (the worst overlap first)
            public string Name;
            public string Text;
            public string Path;
            public float Over;  // design px the control reaches into the band
        }

        private const float Tolerance = 1f;

        public static List<Hit> Scan(VisualElement stage)
        {
            var hits = new List<Hit>();
            if (stage == null) return hits;
            var sb = stage.worldBound;
            if (sb.width < 1 || sb.height < 1) return hits;
            float k = sb.width / Mathf.Max(1f, GameApp.StageWidth); // design px -> panel px
            float t = GameApp.SafeTop * k, b = GameApp.SafeBottom * k, l = GameApp.SafeLeft * k, r = GameApp.SafeRight * k;
            if (t + b + l + r <= 0f) return hits;
            foreach (var e in stage.Query<Button>().ToList())
            {
                if (!Shown(e)) continue;
                var w = e.worldBound;
                var over = new (string, float)[]
                {
                    ("top", sb.yMin + t - w.yMin), ("bottom", w.yMax - (sb.yMax - b)),
                    ("left", sb.xMin + l - w.xMin), ("right", w.xMax - (sb.xMax - r)),
                };
                string band = null; float worst = Tolerance;
                foreach (var (n, o) in over)
                    if (o > worst) { worst = o; band = n; }
                if (band == null) continue;
                hits.Add(new Hit { Band = band, Name = e.name, Text = e.text, Path = PathOf(e, stage), Over = worst / k });
            }
            return hits;
        }

        private static bool Shown(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden || p.resolvedStyle.opacity <= 0.01f) return false;
            return e.worldBound.width >= 1 && e.worldBound.height >= 1;
        }

        private static string PathOf(VisualElement e, VisualElement root)
        {
            var parts = new List<string>();
            for (var p = e; p != null && p != root && parts.Count < 4; p = p.parent)
                if (!string.IsNullOrEmpty(p.name)) parts.Add(p.name);
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
#endif
