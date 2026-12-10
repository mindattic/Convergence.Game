#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace Convergence.App.Dev
{
    /// <summary>
    /// GG-T2766 (GG-T2708): walks the open screen for the elements a player may want explained (icons, stats, badges,
    /// gauges, resource chips, named by their existing USS classes) and lists those not wired by <see cref="Ui.TapTip"/>
    /// (no <see cref="Ui.TapTipClass"/> on them or on an ancestor; a deliberate exception carries <see cref="Ui.NoTipClass"/>). The automation server's <c>taptipaudit</c> route and
    /// <c>tools/harness.py taptip</c> call it; docs/TAPTIP_AUDIT.md holds the per-screen gap list.
    /// </summary>
    public static class TapTipAudit
    {
        /// <summary>The classes that mark something worth a tap-tip. A tappable chip (<c>kit-chip--tap</c>) acts on tap
        /// and is left out; a gauge inside a kit progress bar counts once, as the bar.</summary>
        public static readonly string[] Targets =
        {
            "kit-chip", "kit-badge", "role-badge", "gauge", "kit-progress", "icon-line", "icon-inline",
            "order-pips", "kind-icon__badge", "true-wound-pip",
        };

        public sealed class Gap
        {
            public string Class;
            public string Name;
            public string Text;
            public string Path;
        }

        /// <summary>Every shown target under <paramref name="root"/> lacking the tap-tip class (itself or an ancestor).</summary>
        public static List<Gap> Scan(VisualElement root)
        {
            var gaps = new List<Gap>();
            if (root == null) return gaps;
            foreach (var e in root.Query<VisualElement>().ToList())
            {
                string cls = Targets.FirstOrDefault(e.ClassListContains);
                if (cls == null || !Shown(e) || Covered(e) || Skip(e, cls)) continue;
                gaps.Add(new Gap
                {
                    Class = cls,
                    Name = e.name,
                    Text = (e as TextElement)?.text ?? e.Q<TextElement>()?.text,
                    Path = PathOf(e, root),
                });
            }
            return gaps;
        }

        private static bool Skip(VisualElement e, string cls) =>
            (cls == "kit-chip" && e.ClassListContains("kit-chip--tap"))
            || (cls == "gauge" && e.parent != null && e.parent.ClassListContains("kit-progress"))
            // An icon inside a menu row or button labels that row's action; the row itself is the thing tapped.
            || (cls == "icon-inline" && InAction(e));

        private static bool InAction(VisualElement e)
        {
            for (var p = e.parent; p != null; p = p.parent)
                if (p is Button || p.ClassListContains("menu-row")) return true;
            return false;
        }

        private static bool Covered(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent)
                if (p.ClassListContains(Ui.TapTipClass) || p.ClassListContains(Ui.NoTipClass)) return true;
            return false;
        }

        private static bool Shown(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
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
