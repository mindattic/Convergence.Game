#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Convergence.App.Dev
{
    /// <summary>What the dev audits and the automation layout checks ask of the visual tree: is an element on screen, and a
    /// short name path for a report line.</summary>
    public static class VisualTreeQuery
    {
        /// <summary>No ancestor is display:none or hidden and, when <paramref name="countOpacity"/>, none is all but
        /// transparent.</summary>
        public static bool Visible(VisualElement e, bool countOpacity = true)
        {
            for (var p = e; p != null; p = p.parent)
            {
                var s = p.resolvedStyle;
                if (s.display == DisplayStyle.None || s.visibility == Visibility.Hidden || countOpacity && s.opacity <= 0.01f) return false;
            }
            return true;
        }

        /// <summary><see cref="Visible"/> and at least a pixel each way.</summary>
        public static bool Shown(VisualElement e, bool countOpacity = true) =>
            Visible(e, countOpacity) && e.worldBound.width >= 1 && e.worldBound.height >= 1;

        /// <summary>Up to four named ancestors below <paramref name="root"/>, outermost first: "panel/list/row".</summary>
        public static string PathOf(VisualElement e, VisualElement root)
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
