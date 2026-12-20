using Convergence.Core.Content;
using Convergence.Meta;
using Unity.Shared.Glossary;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// Text whose bracketed keywords are tap tooltips (GG-T300, owner: "anything in brackets is a tap tooltip"):
    /// "[Counterstrike]" renders as a highlighted, underlined "Counterstrike" (brackets hidden) and a tap on it opens a
    /// small definition card from glossary.json; holding the element around it still opens its InspectCard.
    /// UI Toolkit can't hit-test words inside one Label, so text with terms becomes a wrapping row of word labels in the
    /// same classes (same font, size and line height); a term's label is padded out to a finger-sized hit area and
    /// pulled back by the same negative margin, so the layout doesn't move. Text without terms stays one plain Label.
    /// </summary>
    public static class GlossaryText
    {
        public const string UssClass = "glossary-text";
        /// <summary>Hit-area bleed around a term (POL-C2): a ~40 px line becomes ~88 px tall, a word ~32 px wider.</summary>
        public const float HitPadV = 24f, HitPadH = 16f;

        /// <summary>Convergence's look and wiring for the shared <see cref="LinkedText"/>: Ui.Text labels in the
        /// <c>glossary-*</c> classes, terms from glossary.json, the InspectCard term card on tap (never hover, BIBLE R4).</summary>
        private static readonly LinkedTextStyle<GlossaryEntry> Style = new LinkedTextStyle<GlossaryEntry>
        {
            ClassPrefix = "glossary",
            MakeLabel = (text, classes, parent) => Ui.Text(text, classes, parent),
            Resolve = term => GameApp.I?.Content?.TryTerm(term),
            IdOf = entry => entry.Id,
            // GG-T929: a keyword read in the game's own text unlocks its Codex entry.
            OnShown = entry => { if (entry.Id != null) Codex.Unlock(GameApp.I?.Save, CodexKinds.Keyword, entry.Id); },
            // The tap reads the word; LinkedText stops it reaching the row/button around it.
            OnTap = (term, entry) => InspectCard.ShowTerm(term, entry),
            UnderlineHeight = Size.Underline,
            HitPadV = HitPadV,
            HitPadH = HitPadH,
        };

        /// <summary>
        /// Renders <paramref name="text"/> in <paramref name="classes"/>. <paramref name="tappable"/> false draws the terms
        /// highlighted but inert (inside a hold card, which closes on release anyway).
        /// </summary>
        public static VisualElement Create(string text, string classes, VisualElement parent = null, bool tappable = true, Color? color = null)
        {
            Style.TermColor = Palette.Term;
            // GG-T770: every GUI text class draws at the one size.
            Style.FontSizeEstimate = TypeScale.Base;
            return LinkedText.Create(text, classes, Style, parent, tappable, color);
        }

        /// <summary>For text that stays a plain Label: terms tinted (brackets hidden) but not tappable.</summary>
        public static string Highlight(string text)
        {
            if (!Glossary.HasTerms(text)) return text;
            var sb = new System.Text.StringBuilder();
            foreach (var r in Glossary.Parse(text))
                sb.Append(r.IsTerm ? Palette.Tag(r.Text, Palette.Term) : r.Text);
            return sb.ToString();
        }
    }
}
