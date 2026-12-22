using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace Convergence.Core.Content
{
    /// <summary>
    /// GG-T3431: lore names. A game concept the player reads about has a technical name in code and a token in text
    /// ({AbilityCurrency}, {ForfeitTurnForAbilityCurrency}); the word on screen is its friendly lore name, one Prose line
    /// (ui:lore/&lt;id&gt;). Renaming a mechanic is then one line in Prose, never a pass over every text.
    /// Inflections are their own entries ({ForfeitTurnForAbilityCurrencyGerund} "Focusing"), so code never inflects a friendly name.
    /// Every content and text file is filled as it is read (<see cref="ContentLoader.Load"/>), so ability names,
    /// glossary terms and Prose lines all show the same word; code that needs a name reads <c>ui:lore/&lt;id&gt;</c>.
    /// </summary>
    public static class Lore
    {
        /// <summary>Each token and the ui id of its friendly name.</summary>
        public static readonly (string Token, string Id)[] Terms =
        {
            ("AbilityCurrency", "lore/ability-currency"),  // the shared bar spent on menu actions ("Essence")
            ("AbilityCurrencyCaps", "lore/ability-currency-caps"),  // "ESSENCE", the unit card's bar label
            ("ForfeitTurnForAbilityCurrency", "lore/forfeit-turn-for-ability-currency"),  // the action that gives up a turn to fill it ("Focus")
            ("ForfeitTurnForAbilityCurrencyGerund", "lore/forfeit-turn-for-ability-currency-gerund"),  // "Focusing"
            ("ForfeitTurnForAbilityCurrencyPast", "lore/forfeit-turn-for-ability-currency-past"),  // "Focused"
            ("ForfeitTurnForAbilityCurrencyThird", "lore/forfeit-turn-for-ability-currency-third"),  // "Focuses"
            ("ForfeitTurnForAbilityCurrencyCaps", "lore/forfeit-turn-for-ability-currency-caps"),  // "FOCUS", the battle button and hints naming it
            ("Life", "lore/life"),  // GG-T3626/GG-T3629: a unit's one resource, its health and its spells' price ("Life")
        };

        /// <summary>The text file holding the friendly names (Content/Text/descriptions.json).</summary>
        public const string NamesFile = "Text/descriptions";

        private static readonly Regex Entry = new Regex("\"ui:(lore/[a-z0-9-]+)\"\\s*:\\s*\\{.*?\"short\"\\s*:\\s*(\"(?:[^\"\\\\]|\\\\.)*\")",
            RegexOptions.Singleline | RegexOptions.CultureInvariant);

        /// <summary>Token -> friendly name, read from the descriptions text without parsing the whole file. A missing name
        /// fills as its Prose placeholder, so a gap shows on screen instead of a raw token.</summary>
        public static Dictionary<string, string> Read(string descriptionsJson)
        {
            var byId = new Dictionary<string, string>(StringComparer.Ordinal);
            if (!string.IsNullOrEmpty(descriptionsJson))
                foreach (Match m in Entry.Matches(descriptionsJson))
                    byId[m.Groups[1].Value] = JsonConvert.DeserializeObject<string>(m.Groups[2].Value);
            var names = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (token, id) in Terms)
                names[token] = byId.TryGetValue(id, out var n) && !string.IsNullOrWhiteSpace(n) ? n : ProseText.Placeholder(ProseText.UiKey + id);
            return names;
        }

        /// <summary>Replaces every {Token} in <paramref name="text"/> with its friendly name. Inside a JSON file the name is
        /// escaped as JSON string content.</summary>
        public static string Fill(string text, IReadOnlyDictionary<string, string> names, bool json = false)
        {
            if (string.IsNullOrEmpty(text) || names == null || text.IndexOf('{') < 0) return text;
            foreach (var kv in names)
            {
                string token = "{" + kv.Key + "}";
                if (text.IndexOf(token, StringComparison.Ordinal) < 0) continue;
                string value = json ? JsonConvert.ToString(kv.Value).Trim('"') : kv.Value;
                text = text.Replace(token, value);
            }
            return text;
        }

        /// <summary>The friendly name <paramref name="c"/> was filled with for <paramref name="token"/>, or the token's
        /// Prose placeholder when there is no content (a hand-built fixture).</summary>
        public static string Name(ContentDb c, string token)
        {
            if (c != null && c.LoreNames.TryGetValue(token, out var n)) return n;
            foreach (var (t, id) in Terms) if (t == token) return ProseText.Placeholder(ProseText.UiKey + id);
            return "{" + token + "}";
        }

        public const string AbilityCurrency = "AbilityCurrency";
        public const string Life = "Life";
        public const string ForfeitTurnForAbilityCurrency = "ForfeitTurnForAbilityCurrency";

        /// <summary>Wraps a content reader so every file it returns comes back filled (<see cref="ContentLoader.Load"/>).</summary>
        public static Func<string, string> Filling(Func<string, string> readText, out Dictionary<string, string> names)
        {
            var n = Read(readText(NamesFile));
            names = n;
            return name => Fill(readText(name), n, json: true);
        }
    }
}
