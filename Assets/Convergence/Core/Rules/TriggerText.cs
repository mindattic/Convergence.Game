using System;
using System.Collections.Generic;
using System.Globalization;
using Convergence.Core.Content;

namespace Convergence.Core.Rules
{
    /// <summary>
    /// A Passive or Reactive ability's rule as one generated sentence (§4.1, GG-T296), e.g.
    /// "When [attacked directly]: 15% chance to [Counterstrike] (×0.5)". Keyword terms sit in [brackets] so the
    /// glossary (GG-T300) can make them tappable. Built from the trigger data alone, so text never drifts from rules.
    /// </summary>
    public static class TriggerText
    {
        /// <summary>"Passive" or "Reactive" (ui:trigger/kind/&lt;kind&gt;), or null for an Active ability.</summary>
        public static string KindLabel(ContentDb c, AbilityDef a) =>
            a == null ? null : a.Kind == AbilityKind.Reactive ? U(c, "trigger/kind/reactive") : a.Kind == AbilityKind.Passive ? U(c, "trigger/kind/passive") : null;

        /// <summary>The rule worded from ui:trigger/* templates (GG-T3203); a null <paramref name="c"/> reads placeholders.</summary>
        public static string Describe(ContentDb c, AbilityDef a)
        {
            var t = a?.Trigger;
            if (t == null) return a?.Description ?? "";
            var effects = new List<string>();
            foreach (var e in t.Effects) effects.Add(Effect(c, e));
            string what = Join(c, "trigger/and", effects);
            if (t.Chance < 1f) what = U(c, "trigger/chance", ("pct", RulesText.Pct1(t.Chance)), ("what", what));
            if (t.ChancePerLuck > 0f) what = U(c, "trigger/luck", ("what", what));
            string when = When(c, t);
            string cond = Condition(c, t.Condition);
            string rule = when == null
                ? (cond == null ? Cap(what) : U(c, "trigger/while", ("cond", cond), ("what", what)))
                : (cond == null ? U(c, "trigger/when", ("when", when), ("what", what)) : U(c, "trigger/when-if", ("when", when), ("cond", cond), ("what", what)));
            var extras = new List<string>();
            if (t.OncePerAction) extras.Add(U(c, "trigger/once-per-action"));
            if (t.OncePerBattle) extras.Add(U(c, "trigger/once-per-battle"));
            if (t.Cooldown > 0) extras.Add(t.Cooldown == 1 ? U(c, "trigger/rests-one") : U(c, "trigger/rests", ("n", t.Cooldown)));
            if (extras.Count > 0) rule = U(c, "trigger/extras", ("rule", rule), ("extras", string.Join(", ", extras)));
            return rule + ".";
        }

        private static string When(ContentDb c, TriggerDef t)
        {
            switch (t.On)
            {
                case TriggerOn.Always: return null;
                case TriggerOn.OnAttack: return U(c, "trigger/on/attack");
                case TriggerOn.OnLandedHit: return U(c, "trigger/on/landed-hit");
                case TriggerOn.OnDamaged: return U(c, "trigger/on/damaged");
                case TriggerOn.OnAttackedDirect: return U(c, "trigger/on/attacked-direct");
                case TriggerOn.OnAttackedAny: return U(c, "trigger/on/attacked-any");
                case TriggerOn.OnDodge: return U(c, "trigger/on/dodge");
                case TriggerOn.OnSurrounded: return U(c, "trigger/on/surrounded", ("count", t.Count));
                case TriggerOn.OnStatusGained: return string.IsNullOrEmpty(t.Status) ? U(c, "trigger/on/status-gained") : U(c, "trigger/on/status-gained-buff", ("buff", RulesText.BuffName(c, t.Status)));
                case TriggerOn.OnLowHp: return U(c, "trigger/on/low-hp", ("pct", RulesText.Pct1(t.Threshold)));
                case TriggerOn.OnAllyKO: return U(c, "trigger/on/ally-ko");
                case TriggerOn.OnKill: return U(c, "trigger/on/kill");
                case TriggerOn.OnPincerAsAttacker: return U(c, "trigger/on/pincer-attacker");
                case TriggerOn.OnPincerAsSupporter: return U(c, "trigger/on/pincer-supporter");
                case TriggerOn.TurnStart: return U(c, "trigger/on/turn-start");
                case TriggerOn.TurnEnd: return U(c, "trigger/on/turn-end");
                case TriggerOn.ActionEnd: return U(c, "trigger/on/action-end");
                case TriggerOn.OnLethalBlow: return U(c, "trigger/on/lethal-blow"); // GG-T862
                case TriggerOn.OnHealed: return U(c, "trigger/on/healed"); // GG-T3860
                default: return t.On.ToString();
            }
        }

        private static string Effect(ContentDb c, TriggerEffect e)
        {
            switch (e.Kind)
            {
                case TriggerEffectKind.Heal: return U(c, "trigger/effect/heal", ("who", Who(c, e, "itself")), ("pct", RulesText.Pct1(e.Amount)));
                case TriggerEffectKind.Lifesteal: return U(c, "trigger/effect/lifesteal", ("pct", RulesText.Pct1(e.Amount)));
                case TriggerEffectKind.ApplyBuff: return U(c, "trigger/effect/apply-buff", ("who", Who(c, e, "itself")), ("buff", RulesText.BuffName(c, e.Buff)));
                case TriggerEffectKind.Counterstrike: return U(c, "trigger/effect/counterstrike", ("x", Num(e.Amount, "0.##")));
                case TriggerEffectKind.FollowUp: return U(c, "trigger/effect/follow-up", ("x", Num(e.Amount, "0.##")));
                case TriggerEffectKind.CastAbility: return U(c, "trigger/effect/cast-ability", ("ability", c?.TryAbility(e.Ability)?.Name ?? e.Ability));
                case TriggerEffectKind.Reflect: return U(c, "trigger/effect/reflect", ("pct", RulesText.Pct1(e.Amount)));
                case TriggerEffectKind.Cleanse: return U(c, "trigger/effect/cleanse", ("who", Who(c, e, "itself")));
                case TriggerEffectKind.AbilityCurrencyCharge: return U(c, "trigger/effect/mana-charge", ("n", Num(e.Amount, "0")));
                case TriggerEffectKind.Pushback: return U(c, "trigger/effect/pushback", ("who", Who(c, e, "the-attacker")), ("secs", Num(e.Amount, "0.#")));
                case TriggerEffectKind.DamageMultiplier: return U(c, "trigger/effect/damage-multiplier", ("x", Num(e.Amount, "0.##")));
                case TriggerEffectKind.ReductionMultiplier: return e.Amount <= 0f ? U(c, "trigger/effect/no-damage") : U(c, "trigger/effect/reduction-multiplier", ("x", Num(e.Amount, "0.##")));
                case TriggerEffectKind.Substitute: return U(c, "trigger/effect/substitute"); // GG-T862
                case TriggerEffectKind.Immunity:
                    var names = new List<string>();
                    if (e.Statuses != null) foreach (var s in e.Statuses) names.Add("[" + RulesText.BuffName(c, s) + "]");
                    return U(c, "trigger/effect/immunity", ("statuses", Join(c, "trigger/or", names)));
                default: return e.Kind.ToString();
            }
        }

        private static string Condition(ContentDb c, TriggerCondition k)
        {
            if (k == null) return null;
            var parts = new List<string>();
            if (k.SelfHpBelow > 0f) parts.Add(U(c, "trigger/if/hp-below", ("pct", RulesText.Pct1(k.SelfHpBelow))));
            if (k.SelfHpAbove > 0f) parts.Add(U(c, "trigger/if/hp-above", ("pct", RulesText.Pct1(k.SelfHpAbove))));
            if (k.HasStatus != null) parts.Add(U(c, "trigger/if/has-status", ("buff", RulesText.BuffName(c, k.HasStatus))));
            if (k.LacksStatus != null) parts.Add(U(c, "trigger/if/lacks-status", ("buff", RulesText.BuffName(c, k.LacksStatus))));
            if (k.AdjacentFoesAtLeast > 0) parts.Add(U(c, "trigger/if/foes-adjacent", ("n", k.AdjacentFoesAtLeast)));
            if (k.OtherTag != null) parts.Add(U(c, "trigger/if/foe-tag", ("tag", k.OtherTag)));
            if (k.OtherHasStatus != null) parts.Add(U(c, "trigger/if/foe-has-status", ("buff", RulesText.BuffName(c, k.OtherHasStatus))));
            if (k.OtherHpBelow > 0f) parts.Add(U(c, "trigger/if/foe-hp-below", ("pct", RulesText.Pct1(k.OtherHpBelow))));
            if (k.FallenFamily != null) parts.Add(U(c, "trigger/if/fallen-family", ("family", k.FallenFamily))); // GG-T897: "...of the herd"
            if (k.DamageType.HasValue) parts.Add(U(c, "trigger/if/damage-type", ("type", k.DamageType.Value)));
            return parts.Count == 0 ? null : Join(c, "trigger/and", parts);
        }

        private static string Who(ContentDb c, TriggerEffect e, string fallback) =>
            U(c, "trigger/who/" + (e.Who == EffectTarget.Self ? "itself" : e.Who == EffectTarget.Target ? "the-target" : e.Who == EffectTarget.Attacker ? "the-attacker" : fallback));

        /// <summary>The parts folded through a two-slot {a}/{b} template ("trigger/and", "trigger/or").</summary>
        private static string Join(ContentDb c, string id, List<string> parts)
        {
            if (parts.Count == 0) return "";
            string s = parts[0];
            for (int i = 1; i < parts.Count; i++) s = U(c, id, ("a", s), ("b", parts[i]));
            return s;
        }

        private static string Num(float v, string format) => v.ToString(format, CultureInfo.InvariantCulture);

        private static string U(ContentDb c, string id, params (string token, object value)[] fill) =>
            c != null ? c.Ui(id, fill) : ProseText.Placeholder(ProseText.UiKey + id);

        private static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
