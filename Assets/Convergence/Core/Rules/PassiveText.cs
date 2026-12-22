using System;
using System.Collections.Generic;
using System.Globalization;
using Convergence.Core.Battle;
using Convergence.Core.Content;

namespace Convergence.Core.Rules
{
    /// <summary>
    /// A supporter passive's words (GG-T3266, epic GG-T3238 decisions 16 and 17), all from Prose, never hard-coded: the
    /// name (<c>ui:passive/&lt;id&gt;/name</c>), the rule sentence (<c>ui:passive/rule/&lt;effect&gt;</c> with {n} and
    /// {buff} filled from the <see cref="PassiveDef.Support"/>, the status as a glossary [term], like
    /// <see cref="SupportText"/>), the float (<c>ui:passive/&lt;id&gt;/short</c>) and the tap-tip line on what it counters
    /// (<c>ui:passive/&lt;id&gt;/tip</c>). Built from the catalogue entry alone, so a card never drifts from the rule.
    /// </summary>
    public static class PassiveText
    {
        /// <summary>The passive's name ("Cheer!"); the placeholder when Prose lacks it.</summary>
        public static string Name(ContentDb c, string id) => U(c, PassiveDef.NameId(id));

        /// <summary>What it counters, for the chip's tap-tip ("Answers Agile foes that dodge, ...").</summary>
        public static string Tip(ContentDb c, string id) => U(c, Ruled(PassiveDef.TipId(id), c?.TryPassive(id)?.Support?.Effect));

        /// <summary>GG-T3722: a team bar passive's line in Life terms ("-life") while the bar is off; any other line as it is.</summary>
        private static string Ruled(string line, SupportEffect? e) => e == SupportEffect.AbilityCurrency && LifeRules.On ? line + "-life" : line;

        /// <summary>The rule sentence: the effect's template with its amount and status filled in ("Gives the attacker
        /// [Steadfast] before it strikes."). The status is a [term] when the glossary has it.</summary>
        public static string Describe(ContentDb c, PassiveDef p)
        {
            if (p?.Support == null) return "";
            var d = p.Support;
            return U(c, Ruled(PassiveDef.RuleId(d.Effect), d.Effect), ("n", Amount(d.Effect, d.Magnitude)), ("buff", BuffTerm(c, d.Buff)));
        }

        /// <summary>The float a landing passive shows ("Cheer! +15 Hit"), <paramref name="amount"/> being the lent
        /// magnitude (bond-scaled where the bond applies, <see cref="SupportActionEvent.Amount"/>).</summary>
        public static string Short(ContentDb c, string id, float amount)
        {
            var p = c?.TryPassive(id);
            var e = p?.Support?.Effect ?? SupportEffect.Buff;
            return U(c, Ruled(PassiveDef.ShortId(p?.Id ?? id), e), ("n", Amount(e, amount)));
        }

        /// <summary>The chip's card text: the rule sentence, then what it counters.</summary>
        public static string Card(ContentDb c, PassiveDef p) => p == null ? "" : Describe(c, p) + " " + Tip(c, p.Id);

        /// <summary>The catalogue passives <paramref name="d"/> lends, in its list order; unknown ids are skipped.</summary>
        public static List<PassiveDef> Of(ContentDb c, ClassDef d)
        {
            var list = new List<PassiveDef>();
            if (c == null || d?.Passives == null) return list;
            foreach (var id in d.Passives)
                if (c.TryPassive(id) is PassiveDef p) list.Add(p);
            return list;
        }

        /// <summary>GG-T3267 (decision 16): the party's coverage, each catalogue passive its heroes lend with how many of
        /// them lend it ("Cheer! x1, Whetstone x2"), in the order the party first lends them. Null classes and unknown ids
        /// are skipped; a class naming the same passive twice counts once.</summary>
        public static List<(PassiveDef Passive, int Count)> Coverage(ContentDb c, IEnumerable<ClassDef> party)
        {
            var list = new List<(PassiveDef Passive, int Count)>();
            if (c == null || party == null) return list;
            foreach (var d in party)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in Of(c, d))
                {
                    if (!seen.Add(p.Id)) continue;
                    int i = list.FindIndex(x => string.Equals(x.Passive.Id, p.Id, StringComparison.OrdinalIgnoreCase));
                    if (i < 0) list.Add((p, 1));
                    else list[i] = (list[i].Passive, list[i].Count + 1);
                }
            }
            return list;
        }

        /// <summary>A coverage chip's words ("Whetstone x2"), from <c>ui:party/passive-count</c>.</summary>
        public static string Count(ContentDb c, string id, int n) =>
            U(c, "party/passive-count", ("name", Name(c, id)), ("n", n.ToString(CultureInfo.InvariantCulture)));

        /// <summary>The first catalogue passive using <paramref name="e"/>, for a float that names only the effect.</summary>
        public static PassiveDef ByEffect(ContentDb c, SupportEffect e) =>
            c?.Passives.Find(p => p?.Support != null && p.Support.Effect == e);

        /// <summary>{n} for an effect: a strike's power as a whole percent (0.5 -> 50), the bar charge after
        /// <see cref="BattleConfig.SupportAbilityCurrencyFactor"/> (20 -> 10; under the Life rules the share of max Life it heals, "2.5%"), otherwise the magnitude rounded.</summary>
        public static string Amount(SupportEffect e, float magnitude)
        {
            switch (e)
            {
                case SupportEffect.ExtraStrike: return Int(magnitude * 100f);
                case SupportEffect.AbilityCurrency:
                    int points = LifeRules.SupportPoints(magnitude);
                    return LifeRules.On ? RulesText.Pct1(LifeRules.ChargeShare(points)) : points.ToString(CultureInfo.InvariantCulture);
                default: return Int(magnitude);
            }
        }

        private static string Int(float v) => ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture);

        private static string BuffTerm(ContentDb c, string buff)
        {
            if (string.IsNullOrEmpty(buff)) return "";
            string name = RulesText.BuffName(c, buff) ?? buff;
            return c?.TryTerm(name) != null ? $"[{name}]" : name;
        }

        private static string U(ContentDb c, string id, params (string token, object value)[] fill) =>
            c != null ? c.Ui(id, fill) : ProseText.Placeholder(ProseText.UiKey + id);
    }
}
