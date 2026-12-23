using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Convergence.Core;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>
    /// GG-T3753 (BIBLE 25.6.8): the player's own name and class title for a hero ("Romina, The Cold Blooded Killer"). The name
    /// is free; the title opens once the hero has learned <see cref="TitleAt"/> abilities outside its class. Words only: the
    /// class id, its rules and its content never change.
    /// </summary>
    public static class HeroNames
    {
        /// <summary>Off-path abilities that open the title. Every hero class can learn 9 or more from Tomes
        /// (<see cref="RewardCatalog.AllowedFor"/>), and 10 Tomes are guaranteed rewards.</summary>
        public const int TitleAt = 3;
        public const int MaxName = 16;
        /// <summary>Fits the owner's example, "The Cold Blooded Killer" (23).</summary>
        public const int MaxTitle = 28;

        private static readonly Regex Tag = new Regex("<[^<>]*>");

        /// <summary>How many different abilities this hero knows beyond its class: not one of its
        /// <see cref="Progression.RosterActives"/> and not innate. An id the content no longer has doesn't count.</summary>
        public static int OffPath(ContentDb c, HeroSave h)
        {
            if (h?.Known == null || c == null) return 0;
            var roster = Progression.RosterActives(c, c.TryClass(h.ClassId));
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var id in h.Known)
                if (c.TryAbility(id) is AbilityDef a && !roster.Exists(r => IdMatch.Same(r, a.Id)) && !PassiveLoadout.IsInnate(c, h, a.Id))
                    seen.Add(a.Id);
            return seen.Count;
        }

        /// <summary>May the player write this hero's title? A title already set stays, and stays editable, whatever the count
        /// is now. A tamed monster never has one.</summary>
        public static bool TitleUnlocked(ContentDb c, HeroSave h) =>
            h != null && !h.Domesticated && (Clean(h.CustomTitle, MaxTitle) != null || OffPath(c, h) >= TitleAt);

        /// <summary>The text as it is kept: rich-text tags, their brackets, token braces, backslashes, emoji and invisible
        /// characters dropped, runs of whitespace one space, trimmed, at most <paramref name="max"/> long. Null when nothing is left.</summary>
        public static string Clean(string raw, int max)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var sb = new StringBuilder();
            foreach (char ch in Tag.Replace(raw, ""))
            {
                if (char.IsWhiteSpace(ch)) { if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' '); continue; }
                if ("<>{}\\".IndexOf(ch) >= 0) continue;
                switch (char.GetUnicodeCategory(ch))
                {
                    case UnicodeCategory.Control:
                    case UnicodeCategory.Format:
                    case UnicodeCategory.Surrogate: // emoji: no bundled font draws them (LAW-11)
                    case UnicodeCategory.PrivateUse:
                    case UnicodeCategory.OtherNotAssigned: continue;
                }
                sb.Append(ch);
            }
            if (sb.Length > max) sb.Length = max;
            string s = sb.ToString().TrimEnd();
            return s.Length == 0 ? null : s;
        }

        /// <summary>Names the hero. Blank text, or the class's own name, goes back to the class name.</summary>
        public static Result SetName(ContentDb c, SaveData s, string classId, string raw)
        {
            var h = s?.Hero(classId);
            if (h == null) return Result.Fail(c.Ui("heroname/no-such-hero"));
            string name = Clean(raw, MaxName);
            if (name == null && !string.IsNullOrWhiteSpace(raw)) return Result.Fail(c.Ui("heroname/unreadable"));
            h.CustomName = name == c.ClassName(h.ClassId) ? null : name;
            return Result.Success(c.Ui("heroname/set", ("name", Full(c, s, classId))));
        }

        /// <summary>Titles the hero, once <see cref="TitleUnlocked"/>. Blank text goes back to the class.</summary>
        public static Result SetTitle(ContentDb c, SaveData s, string classId, string raw)
        {
            var h = s?.Hero(classId);
            if (h == null) return Result.Fail(c.Ui("heroname/no-such-hero"));
            if (h.Domesticated) return Result.Fail(c.Ui("heroname/tamed-no-title"));
            if (!TitleUnlocked(c, h)) return Result.Fail(c.Ui("heroname/title-locked", ("need", TitleAt), ("have", OffPath(c, h))));
            string title = Clean(raw, MaxTitle);
            if (title == null && !string.IsNullOrWhiteSpace(raw)) return Result.Fail(c.Ui("heroname/unreadable"));
            h.CustomTitle = title;
            return Result.Success(c.Ui("heroname/set", ("name", Full(c, s, classId))));
        }

        /// <summary>The rename page's Save: the name and the title together, or neither. A null title leaves it as it is (the
        /// page's title box is shut).</summary>
        public static Result Set(ContentDb c, SaveData s, string classId, string rawName, string rawTitle)
        {
            var h = s?.Hero(classId);
            string was = h?.CustomName;
            var named = SetName(c, s, classId, rawName);
            if (!named.Ok || rawTitle == null) return named;
            var titled = SetTitle(c, s, classId, rawTitle);
            if (!titled.Ok) h.CustomName = was;
            return titled;
        }

        /// <summary>Back to the class's own name and title.</summary>
        public static Result Reset(ContentDb c, SaveData s, string classId)
        {
            var h = s?.Hero(classId);
            if (h == null) return Result.Fail(c.Ui("heroname/no-such-hero"));
            h.CustomName = null;
            h.CustomTitle = null;
            return Result.Success(c.Ui("heroname/set", ("name", Full(c, s, classId))));
        }

        /// <summary>The hero's own name, else the class name (also for a class the save doesn't hold). Cleaned on the way out
        /// too, so a hand-edited save can't put markup on screen.</summary>
        public static string Short(ContentDb c, SaveData s, string classId) =>
            Own(s?.Hero(classId)) ?? c.ClassName(classId);

        /// <summary>The name the player gave this hero, cleaned; null when it has none.</summary>
        public static string Own(HeroSave h) => Clean(h?.CustomName, MaxName);

        /// <summary>Stands in front of a custom name while <see cref="Say(string, string, Func{string, string})"/> fills a sentence.</summary>
        private const string Mark = "\u0001";

        /// <summary>GG-T3756: a sentence about a hero. Most are written for a class ("the {hero} equips it"), so a hero with a name
        /// of its own loses the article ("Romina equips it"); without one the sentence is exactly as written.
        /// <paramref name="line"/> fills the sentence with the name it is given.</summary>
        public static string Say(ContentDb c, SaveData s, string classId, Func<string, string> line) =>
            Say(Own(s?.Hero(classId)), c.ClassName(classId), line);

        /// <summary>The same from a name already read, as a battle's unit carries it: <paramref name="own"/> is null when the hero
        /// has no custom name, and <paramref name="cls"/> is said instead.</summary>
        public static string Say(string own, string cls, Func<string, string> line) =>
            own == null ? line(cls) : line(Mark + own)?.Replace("the " + Mark, "").Replace("The " + Mark, "").Replace(Mark, "");

        /// <summary>The hero's own class title, cleaned; null when it has none (a tamed monster never has one).</summary>
        public static string Title(HeroSave h) => h == null || h.Domesticated ? null : Clean(h.CustomTitle, MaxTitle);

        /// <summary>Has the player given this hero a name or a title?</summary>
        public static bool IsCustom(HeroSave h) => Title(h) != null || Own(h) != null;

        /// <summary>GG-T3755: the custom name a battle shows, null when the hero has none. Its spaces don't break, so a battle
        /// sentence that wraps (the log, a hint) keeps the name whole.</summary>
        public static string InBattle(HeroSave h) => Own(h)?.Replace(' ', '\u00A0');

        /// <summary>"Romina, The Cold Blooded Killer"; named but untitled, "Romina, The Alchemist"; neither, the class name.</summary>
        public static string Full(ContentDb c, SaveData s, string classId)
        {
            var h = s?.Hero(classId);
            return Full(c, classId, Own(h), Title(h));
        }

        /// <summary>The same from a cleaned name and title (either may be null), as a battle's unit carries them.</summary>
        public static string Full(ContentDb c, string classId, string name, string title)
        {
            string cls = c.ClassName(classId);
            if (title != null) return c.Ui("heroname/full", ("name", name ?? cls), ("title", title));
            return name == null ? cls : c.Ui("heroname/full-class", ("name", name), ("class", cls));
        }

        /// <summary>"began as an Alchemist": the class under a custom name.</summary>
        public static string Began(ContentDb c, string classId)
        {
            string cls = c.ClassName(classId);
            bool an = !string.IsNullOrEmpty(cls) && "AEIOUaeiou".IndexOf(cls[0]) >= 0;
            return c.Ui(an ? "heroname/began-an" : "heroname/began-a", ("class", cls));
        }
    }
}
