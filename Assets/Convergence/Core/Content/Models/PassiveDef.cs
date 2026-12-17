using System.Collections.Generic;

namespace Convergence.Core.Content
{
    /// <summary>
    /// A supporter passive (passives.json, §1.2.3 "Supporter passives", GG-T3259): what a hero lends the pincer attacker it
    /// supports, beside its class's own Support action. It is a <see cref="SupportDef"/> aimed at the attacker (or the chain
    /// to it), resolved in the Prep phase through the same path as a class support; it carries no range of its own (the
    /// class Support's reach decides). A class names its passives in <see cref="ClassDef.Passives"/>.
    /// The words come from Prose, never the JSON: <c>ui:passive/&lt;id&gt;/name</c> (also the support's Label),
    /// <c>ui:passive/&lt;id&gt;/short</c> (the float) and <c>ui:passive/&lt;id&gt;/tip</c> (what it counters), plus one rule
    /// template per effect, <c>ui:passive/rule/&lt;effect&gt;</c>.
    /// </summary>
    public sealed class PassiveDef
    {
        /// <summary>The most passives one class may lend (one each ships; Telemetry may add a second).</summary>
        public const int MaxPerClass = 2;

        /// <summary>Prefix of the passive Prose lines under <see cref="ProseText.UiKey"/> ("ui:passive/...").</summary>
        public const string UiPrefix = "passive/";

        public string Id;
        public SupportDef Support;
        /// <summary>What it answers, as short tags (a buff id such as <c>blinded</c>, or a mechanic such as <c>plates</c>,
        /// <c>evasion</c>, <c>shove</c>, <c>siphon</c>): read by HeroBot valuation and intel, never shown as words.</summary>
        public List<string> Counters = new List<string>();

        /// <summary>The ui line ids (without "ui:") of a passive's name, float and tip.</summary>
        public static string NameId(string id) => UiPrefix + id + "/name";
        public static string ShortId(string id) => UiPrefix + id + "/short";
        public static string TipId(string id) => UiPrefix + id + "/tip";
        /// <summary>The ui line id of the rule sentence for <paramref name="e"/> ("passive/rule/extrastrike").</summary>
        public static string RuleId(SupportEffect e) => UiPrefix + "rule/" + e.ToString().ToLowerInvariant();

        /// <summary>The effects a passive may use: the four passive-only ones and the attacker-helping reuses.</summary>
        public static readonly SupportEffect[] Effects =
        {
            SupportEffect.ExtraStrike, SupportEffect.Accuracy, SupportEffect.Hone, SupportEffect.Sunder,
            SupportEffect.Cleanse, SupportEffect.Buff, SupportEffect.Status, SupportEffect.AbilityCurrency,
        };

        /// <summary>Every ui line id the catalogue <paramref name="passives"/> needs: each passive's three, then one rule
        /// per effect any of them uses (in <see cref="Effects"/> order).</summary>
        public static List<string> UiIds(IEnumerable<PassiveDef> passives)
        {
            var ids = new List<string>();
            var used = new HashSet<SupportEffect>();
            foreach (var p in passives)
            {
                if (p == null || string.IsNullOrWhiteSpace(p.Id)) continue;
                ids.Add(NameId(p.Id));
                ids.Add(ShortId(p.Id));
                ids.Add(TipId(p.Id));
                if (p.Support != null) used.Add(p.Support.Effect);
            }
            foreach (var e in Effects) if (used.Contains(e)) ids.Add(RuleId(e));
            return ids;
        }
    }

    /// <summary>passives.json's shape (GG-T3259): <c>{ "Passives": [ ... ] }</c>, loaded into <see cref="ContentDb.Passives"/>.</summary>
    public sealed class PassiveSheet
    {
        public List<PassiveDef> Passives = new List<PassiveDef>();
    }
}
