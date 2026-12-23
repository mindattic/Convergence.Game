using System;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>GG-T2748 (BIBLE §34.7): true wounds made visible. A wounded hero's HP shows a small "−20%" pip and a dark
    /// segment at the bar's end (the max HP the wounds took); tapping either opens a term card naming the hero's wound count
    /// and the max HP lost, then the <c>glossary:true-wound</c> definition. Tap, not hover, and no pointing-hand cursor.</summary>
    internal static class TrueWoundUi
    {
        /// <summary>The glossary seed term (Content/Text/glossary.json).</summary>
        public const string Term = "true-wound";

        /// <summary>The share of base max HP <paramref name="wounds"/> have taken, as a whole percent (20, 40, 60).</summary>
        public static int LostPercent(int wounds) => (int)Math.Round((1f - TrueWoundRules.Scale(wounds)) * 100f);

        /// <summary>The pip's text: "−20%".</summary>
        public static string Badge(int wounds) => $"−{LostPercent(wounds)}%";

        /// <summary>The hero's own term card: its count and the max HP lost, then the glossary's definition.
        /// <paramref name="maxHp"/> is the lowered max (<see cref="Progression.Preview"/>).</summary>
        public static GlossaryEntry Entry(ContentDb c, HeroSave h, int maxHp)
        {
            int n = h?.TrueWounds ?? 0;
            float scale = TrueWoundRules.Scale(n);
            int baseMax = scale > 0f ? (int)Math.Round(maxHp / scale) : maxHp;
            string name = HeroNames.Own(h) ?? (h == null ? null : c?.TryClass(h.ClassId)?.Name) ?? UiText.Get("wound/this-hero");
            string line = n <= 0 ? UiText.Get("wound/none", ("hero", name))
                : UiText.Get(n == 1 ? "wound/some-one" : "wound/some", ("hero", name), ("n", n), ("hp", maxHp), ("max", baseMax), ("badge", Badge(n)), ("lost", baseMax - maxHp));
            var g = c?.TryTerm(Term);
            return new GlossaryEntry
            {
                Id = Term,
                Term = g?.Term ?? UiText.Get("combat/true-wound"),
                Text = g == null ? line : line + " " + g.Text,
            };
        }

        /// <summary>Makes <paramref name="el"/> open the hero's true-wound card on tap (the tap goes no further).</summary>
        public static void Tip(VisualElement el, ContentDb c, HeroSave h, int maxHp)
        {
            if (el == null || h == null) return;
            Ui.TapTip(el, () => Entry(c, h, maxHp), acts: false); // GG-T2766
        }

        /// <summary>The pip after an HP line: "−20%" in the bad tone, tappable. Null when the hero has no wounds.</summary>
        public static Label Pip(VisualElement parent, ContentDb c, HeroSave h, int maxHp)
        {
            int n = h?.TrueWounds ?? 0;
            if (n <= 0 || parent == null) return null;
            var pip = Ui.Caption(Badge(n), parent, "bad");
            pip.name = "true-wound-pip";
            Ui.Margin(pip, left: Space.S8);
            Tip(pip, c, h, maxHp);
            return pip;
        }

        /// <summary>An HP gauge for a hero: the fill against the base max, the wounds' share a dark segment at its end
        /// (tappable). <paramref name="hp"/> and <paramref name="maxHp"/> are against the lowered max.</summary>
        public static VisualElement Gauge(VisualElement parent, ContentDb c, HeroSave h, int hp, int maxHp)
        {
            int n = h?.TrueWounds ?? 0;
            float frac = maxHp > 0 ? hp / (float)maxHp : 0f;
            if (n <= 0) // GG-T2791: an unwounded hero's bar still says what it is, with the HP it stands at
                return Ui.TapTip(Ui.Gauge(frac, parent), () => Ui.WithLive(c?.TryTerm("hp"), $"{hp} / {maxHp}."), acts: false);
            float scale = TrueWoundRules.Scale(n);
            var g = Ui.Gauge(frac * scale, parent);
            TrueWoundUi.Tip(g, c, h, maxHp); // the dark segment is unpickable: the bar's tap covers it
            g.style.overflow = Overflow.Hidden;
            var seg = new VisualElement { name = "true-wound-segment", pickingMode = PickingMode.Ignore };
            seg.style.position = Position.Absolute;
            seg.style.right = 0; seg.style.top = 0; seg.style.bottom = 0;
            seg.style.width = Length.Percent((1f - scale) * 100f);
            seg.style.backgroundColor = new Color(0.22f, 0.05f, 0.06f, 0.9f);
            g.Add(seg);
            return g;
        }
    }
}
