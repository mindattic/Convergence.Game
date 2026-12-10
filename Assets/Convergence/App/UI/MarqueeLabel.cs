using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2611 — a one-line name that never wraps or shrinks: text wider than its box is the shared <see cref="Marquee"/>
    /// (holds at the left, scrolls left at a steady 90 px/s until the end shows, flashes three times, pauses, snaps back
    /// and starts over); text that fits stays still. Unlike other one-line text it keeps its own type size (no
    /// shrink-to-fit, <see cref="TextFit.NoFitClass"/>), so every row of a list reads at one size, and with Reduce Motion
    /// it shows still, cut with an ellipsis (<see cref="StillClass"/>) instead of wrapping onto a second line that would
    /// make its row taller than its neighbours. Used for every entry name on <see cref="RegionScreen"/> rows.
    /// </summary>
    public class MarqueeLabel : Label
    {
        /// <summary>The label's own class (Theme.uss: one line, free to shrink below its text, grows into its row).</summary>
        public const string UssClass = "marquee-label";
        /// <summary>Reduce Motion: shown still with an ellipsis (Theme.uss).</summary>
        public const string StillClass = "marquee-label--still";

        public MarqueeLabel() : this("") { }

        public MarqueeLabel(string text) : base(text)
        {
            enableRichText = true;
            pickingMode = PickingMode.Ignore;
            AddToClassList(UssClass);
            AddToClassList(TextFit.NoFitClass);
        }

        /// <summary>Puts a MarqueeLabel with <paramref name="old"/>'s text, name and classes in its place, and returns it.</summary>
        public static MarqueeLabel Replace(Label old)
        {
            if (old == null) return null;
            var m = new MarqueeLabel(old.text) { name = old.name };
            foreach (var c in old.GetClasses()) m.AddToClassList(c);
            var p = old.parent;
            if (p != null) { p.Insert(p.IndexOf(old), m); old.RemoveFromHierarchy(); }
            return m;
        }
    }
}
