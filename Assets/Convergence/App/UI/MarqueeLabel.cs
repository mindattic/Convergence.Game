using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2611 — a one-line name that never wraps or shrinks: text wider than its box is the shared <see cref="Marquee"/>
    /// (GG-T2810: starts left-aligned, scrolls left at a steady 90 px/s until the last letter shows, holds one second,
    /// blinks three times, snaps back to the left and starts over; paused while offscreen); text that fits stays still.
    /// Unlike other one-line text it keeps its own type size (no shrink-to-fit, <see cref="TextFit.NoFitClass"/>), so every
    /// row of a list reads at one size. With Reduce Motion it holds still, left-aligned and clipped, like every other
    /// marquee: never wrapped, never cut with an ellipsis (GG-T1902). Used for every entry name on <see cref="RegionTravelScreen"/> bars.
    /// </summary>
    public class MarqueeLabel : Label
    {
        /// <summary>The label's own class (Theme.uss: one line, free to shrink below its text, grows into its row).</summary>
        public const string UssClass = "marquee-label";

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
