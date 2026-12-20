using System;
using System.Collections.Generic;
using System.Text;
using Unity.Shared.Core.Glossary;

namespace Convergence.Core.Content
{
    /// <summary>What a glossary entry can point at for richer detail on its term card (GG-T300).</summary>
    public enum GlossaryLinkKind { None, Buff, Ability, Stat, Item }

    /// <summary>
    /// One glossary.json entry (GG-T300, owner: "anything in brackets is a tap tooltip"): a description marks a keyword
    /// as <c>[term]</c>; the term resolves (case-insensitive) to the entry whose <see cref="Id"/>, <see cref="Term"/> or
    /// one of its <see cref="Aliases"/> matches, and tapping it shows <see cref="Text"/>.
    /// </summary>
    public sealed class GlossaryEntry
    {
        public string Id;
        /// <summary>The headword shown on the term card.</summary>
        public string Term;
        /// <summary>Other spellings a description may bracket (plurals, verbs: "Burn" for Burning).</summary>
        public List<string> Aliases = new List<string>();
        /// <summary>The definition, one or two short sentences. May itself bracket other terms.</summary>
        public string Text;
        public GlossaryLinkKind LinkKind = GlossaryLinkKind.None;
        /// <summary>The buff/ability/item id, or the <see cref="Stats.Ids"/> stat name, <see cref="LinkKind"/> names.</summary>
        public string LinkId;
    }

    /// <summary>A piece of parsed text: plain text, or a bracketed term (brackets removed).</summary>
    public readonly struct GlossaryRun
    {
        public readonly string Text;
        public readonly bool IsTerm;
        public GlossaryRun(string text, bool isTerm) { Text = text; IsTerm = isTerm; }
        public override string ToString() => IsTerm ? "[" + Text + "]" : Text;
    }

    /// <summary>The bracket grammar, the chance bands and the glossary's validation (GG-T300). Pure C#.</summary>
    public static class Glossary
    {
        /// <summary>
        /// The one definition of the chance words (BIBLE §9): a description that doesn't print a number says how likely
        /// with one of these, and a number maps back to its word with <see cref="ChanceWord"/>. Upper bounds are
        /// inclusive percentages; each band's typical value is what glossary.json quotes.
        /// </summary>
        public static readonly (string Word, int Typical, int Max)[] ChanceBands =
        {
            ("slight", 10, 15),
            ("small", 20, 27),
            ("fair", 35, 42),
            ("good", 50, 62),
            ("likely", 75, 100),
        };

        /// <summary>The chance word for a 0..1 probability, bracketed ("[slight]"), or null for 0.</summary>
        public static string ChanceWord(float chance)
        {
            int pct = (int)Math.Round(chance * 100f);
            if (pct <= 0) return null;
            foreach (var b in ChanceBands) if (pct <= b.Max) return "[" + b.Word + "]";
            return "[" + ChanceBands[ChanceBands.Length - 1].Word + "]";
        }

        /// <summary>
        /// Splits <paramref name="text"/> into plain and term runs (the shared <see cref="TermMarkup.Parse"/> grammar):
        /// anything that is not <c>[word]</c> stays literal, so "[a [b] c]" is "[a ", term "b", " c]".
        /// </summary>
        public static List<GlossaryRun> Parse(string text) => Runs(TermMarkup.Parse(text));

        public static bool HasTerms(string text) => TermMarkup.HasTerms(text);

        /// <summary>Every bracketed term in <paramref name="text"/>, in order.</summary>
        public static IEnumerable<string> Terms(string text) => TermMarkup.Terms(text);

        /// <summary>The text without its brackets — what the player reads.</summary>
        public static string Plain(string text) => TermMarkup.Plain(text);

        /// <summary>
        /// GG-T2417: <paramref name="text"/> with at most <paramref name="max"/> of its terms still bracketed (so still
        /// tap tooltips): the first ones not already in <paramref name="seen"/> (which records them). Every other term reads
        /// as plain text, so a list of descriptions links each word once instead of reading as a wall of links.
        /// </summary>
        public static string LimitTerms(string text, ISet<string> seen, int max = 1) => TermMarkup.LimitTerms(text, seen, max);

        /// <summary>
        /// Layout words for a wrapping row of labels (<see cref="TermMarkup.Words"/>): each inner list is one unbreakable
        /// word, its plain and term pieces in order, and an empty list is a forced line break.
        /// </summary>
        public static List<List<GlossaryRun>> Words(string text)
        {
            var words = new List<List<GlossaryRun>>();
            foreach (var w in TermMarkup.Words(text)) words.Add(Runs(w));
            return words;
        }

        private static List<GlossaryRun> Runs(List<TermRun> runs)
        {
            var list = new List<GlossaryRun>(runs.Count);
            foreach (var r in runs) list.Add(new GlossaryRun(r.Text, r.IsTerm));
            return list;
        }

        /// <summary>Every key an entry answers to: its Id, Term and Aliases.</summary>
        public static IEnumerable<string> Keys(GlossaryEntry e)
        {
            if (!string.IsNullOrWhiteSpace(e.Id)) yield return e.Id.Trim();
            if (!string.IsNullOrWhiteSpace(e.Term)) yield return e.Term.Trim();
            if (e.Aliases != null) foreach (var a in e.Aliases) if (!string.IsNullOrWhiteSpace(a)) yield return a.Trim();
        }

        /// <summary>Builds <see cref="ContentDb.GlossaryIndex"/> (first entry wins a clashing key; Validate reports it).</summary>
        public static void Index(ContentDb db)
        {
            db.GlossaryIndex.Clear();
            foreach (var e in db.GlossaryOrder) db.GlossaryIndex.Add(e, Keys(e));
        }

        /// <summary>
        /// glossary.json is well formed, every link resolves, every buff name has an entry, and every [term] in a
        /// player-facing description (abilities, items incl. relic passives, classes, skill trees, the glossary itself)
        /// resolves to an entry or alias. Text with no brackets is always fine.
        /// </summary>
        public static void Validate(ContentDb db, List<string> p)
        {
            var owner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in db.GlossaryOrder)
            {
                string w = $"glossary {e.Id}";
                if (string.IsNullOrWhiteSpace(e.Id)) { p.Add("glossary: entry with empty Id"); continue; }
                if (string.IsNullOrWhiteSpace(e.Term)) p.Add($"{w}: empty Term");
                if (string.IsNullOrWhiteSpace(e.Text)) p.Add($"{w}: empty Text");
                foreach (var k in Keys(e))
                {
                    if (k.IndexOf('[') >= 0 || k.IndexOf(']') >= 0) p.Add($"{w}: key '{k}' has a bracket");
                    if (owner.TryGetValue(k, out var other) && !string.Equals(other, e.Id, StringComparison.OrdinalIgnoreCase))
                        p.Add($"{w}: '{k}' is already a key of glossary {other}");
                    else owner[k] = e.Id;
                }
                switch (e.LinkKind)
                {
                    case GlossaryLinkKind.Buff: new ValidationRefs(db, p).RequiredBuff(e.LinkId, w); break;
                    case GlossaryLinkKind.Ability: new ValidationRefs(db, p).RequiredAbility(e.LinkId, w); break;
                    case GlossaryLinkKind.Item: new ValidationRefs(db, p).RequiredItem(e.LinkId, w); break;
                    case GlossaryLinkKind.Stat: if (!Stats.IsName(e.LinkId)) p.Add($"{w}: unknown stat '{e.LinkId}'"); break;
                    default: if (e.LinkId != null) p.Add($"{w}: LinkId without a LinkKind"); break;
                }
                Need(db, e.Text, w, p);
            }
            // A content set with a glossary covers every status by name (fixtures without one are exempt).
            if (db.GlossaryOrder.Count > 0)
                foreach (var b in db.Buffs.Values)
                    if (!string.IsNullOrEmpty(b.Name) && db.TryTerm(b.Name) == null) p.Add($"buff {b.Id}: no glossary entry for '{b.Name}'");

            foreach (var a in db.Abilities.Values) Need(db, a.Description, $"ability {a.Id}", p);
            foreach (var i in db.Items.Values)
            {
                Need(db, i.Description, $"item {i.Id}", p);
                Need(db, i.PassiveDescription, $"item {i.Id} passive", p);
            }
            foreach (var c in db.Classes.Values)
            {
                Need(db, c.Description, $"class {c.Id}", p);
                Need(db, c.Lore, $"class {c.Id} lore", p);
                Need(db, c.Card, $"class {c.Id} card", p);
            }
        }

        /// <summary>
        /// GG-T907: a content set with a glossary defines every battle-feel keyword the cards and the generated sentences
        /// print (<see cref="Rules.KeywordText.Keywords"/>: Heavy, Floating, Rooted, Shredded, Frightened, Linked, Volley,
        /// the tactical tiles), and the keyword lines themselves resolve. Fixtures without a glossary are exempt.
        /// </summary>
        public static void ValidateKeywords(ContentDb db, List<string> p)
        {
            if (db.GlossaryOrder.Count == 0) return;
            foreach (var k in Rules.KeywordText.Keywords)
                if (db.TryTerm(k) == null) p.Add($"glossary: no entry for the keyword '{k}'");
            Need(db, Rules.KeywordText.HeavyLine(db), "keyword line Heavy", p);
            Need(db, Rules.KeywordText.HeavyFloatingLine(db), "keyword line Heavy (floating)", p);
            Need(db, Rules.KeywordText.AgileLine(db), "keyword line Agile", p);
        }

        private static void Need(ContentDb db, string text, string where, List<string> p)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('[') < 0) return;
            foreach (var t in Terms(text))
                if (db.TryTerm(t) == null) p.Add($"{where}: unknown glossary term [{t}]");
        }
    }
}
