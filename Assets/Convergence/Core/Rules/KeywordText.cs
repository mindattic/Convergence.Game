using System;
using System.Collections.Generic;
using Convergence.Core.Battle;
using Convergence.Core.Content;

namespace Convergence.Core.Rules
{
    /// <summary>
    /// GG-T907: the words the cards print for the battle-feel keywords (Heavy, Floating, Rooted, Shredded, Frightened,
    /// Linked, Volley, the tactical tiles). <see cref="Buff"/> is what a status does, built from its mechanics so it never
    /// drifts from the numbers (Ui.BuffEffect: the InspectCard, the battle tooltip): plain words, no [brackets], since
    /// some callers print it on a plain label. The Heavy lines are bracketed for <c>GlossaryText</c> (the unit card and
    /// the Bestiary). <see cref="Keywords"/> are the terms every content set with a glossary must define
    /// (<see cref="Glossary.Validate"/>).
    /// </summary>
    public static class KeywordText
    {
        /// <summary>Glossary terms the cards and generated sentences use that no buff name brings in on its own.</summary>
        public static readonly string[] Keywords = { "Heavy", "Floating", "Rooted", "Shredded", "Frightened", "Linked", "Volley", "Firewall", "Mine", "Hidden", "Oil", "Slime Glob", "Agile" };

        /// <summary>GG-T892: the Heavy keyword line (§1.1.3, §14.2) the unit card and the Bestiary show, with its counters.</summary>
        public static string HeavyLine(ContentDb c) => c.Ui("keyword/heavy-line");

        /// <summary>GG-T892: a Heavy unit while it is <see cref="Unit.IsFloating"/>.</summary>
        public static string HeavyFloatingLine(ContentDb c) => c.Ui("keyword/heavy-floating-line");

        /// <summary>GG-T3547: the Agile keyword line (a foe class tagged <see cref="ClassDef.AgileTag"/>, GG-T3272) the unit card and
        /// the Bestiary show: it dodges pincer, supporter and extra blows, and Cheer! narrows the dodge.</summary>
        public static string AgileLine(ContentDb c) => c.Ui("keyword/agile-line");

        /// <summary>What a buff does, in words, lower-case, no full stop, from Prose (ui:buff/does/*, GG-T3311) ("can't move or be moved, but still acts").</summary>
        public static string Buff(ContentDb c, BuffDef d)
        {
            if (d == null) return "";
            var parts = new List<string>();
            if (d.DamagePerTick > 0) parts.Add(c.Ui("buff/does/tick-damage", ("n", d.DamagePerTick)));
            if (d.HealPerTick > 0) parts.Add(c.Ui("buff/does/tick-heal", ("n", d.HealPerTick)));
            if (d.Immobile) parts.Add(c.Ui("buff/does/immobile"));
            if (d.Roots) parts.Add(c.Ui("buff/does/roots")); // GG-T920
            if (d.Heavy) parts.Add(c.Ui("buff/does/heavy")); // GG-T882
            if (d.Braces) parts.Add(c.Ui("buff/does/braces")); // GG-T882
            if (d.EndsOnAction) parts.Add(c.Ui("buff/does/ends-on-action")); // GG-T882
            if (d.Frightens) parts.Add(c.Ui("buff/does/frightens")); // GG-T917
            if (string.Equals(d.Id, Unit.FloatingBuffId, StringComparison.OrdinalIgnoreCase))
                parts.Add(c.Ui("buff/does/floating"));
            if (d.Rages) parts.Add(c.Ui("buff/does/rages"));
            if (d.Links) parts.Add(c.Ui("buff/does/links", ("pct", RulesText.Pct(BattleConfig.LinkEchoFraction))));
            if (d.Intercepts) parts.Add(c.Ui("buff/does/intercepts", ("n", BattleConfig.GuardReach)));
            if (d.Taunts) parts.Add(c.Ui("buff/does/taunts"));
            if (d.Hides) parts.Add(c.Ui("buff/does/hides")); // GG-T2440
            if (d.HaltsTimeline) parts.Add(c.Ui("buff/does/halts-timeline"));
            if (d.Grounds) parts.Add(c.Ui("buff/does/grounds")); // GG-T3526
            if (d.TakesTrueWound) parts.Add(c.Ui("buff/does/takes-true-wound")); // GG-T3528
            if (d.BlocksSpells) parts.Add(c.Ui("buff/does/blocks-spells"));
            if (d.OutgoingDamageMultiplier > 1f) parts.Add(c.Ui("buff/does/deals-more", ("pct", RulesText.Pct(d.OutgoingDamageMultiplier - 1f))));
            if (d.OutgoingDamageMultiplier < 1f) parts.Add(c.Ui("buff/does/deals-less", ("pct", RulesText.Pct(1f - d.OutgoingDamageMultiplier))));
            if (d.IncomingDamageMultiplier < 1f) parts.Add(c.Ui("buff/does/takes-less", ("pct", RulesText.Pct(1f - d.IncomingDamageMultiplier))));
            if (d.IncomingDamageMultiplier > 1f) parts.Add(c.Ui("buff/does/takes-more", ("pct", RulesText.Pct(d.IncomingDamageMultiplier - 1f))));
            if (d.PhysicalDamageTakenBonus > 0f) parts.Add(c.Ui("buff/does/takes-more-physical", ("pct", RulesText.Pct(d.PhysicalDamageTakenBonus)))); // GG-T857
            if (d.PhysicalDamageDealtBonus < 0f) parts.Add(c.Ui("buff/does/blunts-blows", ("pct", RulesText.Pct(-d.PhysicalDamageDealtBonus)))); // GG-T3239
            if (d.Festers) parts.Add(c.Ui("buff/does/festers", ("n", d.MaxStacks))); // GG-T3239
            if (d.ScorchShare > 0f) parts.Add(c.Ui("buff/does/scorches", ("pct", RulesText.Pct(d.ScorchShare)), ("status", c.TryBuff(d.ScorchBuff)?.Name))); // GG-T3296
            if (d.PlateChip > 0) parts.Add(c.Ui(d.PlateChip == 1 ? "buff/does/plate-chip-one" : "buff/does/plate-chip", ("n", d.PlateChip)));
            if (d.TimelineSpeedMultiplier < 1f) parts.Add(c.Ui("buff/does/slower"));
            if (d.TimelineSpeedMultiplier > 1f) parts.Add(c.Ui("buff/does/faster"));
            if (d.Tempo < 0) parts.Add(c.Ui("buff/does/tempo-down", ("n", d.Tempo)));
            if (d.Tempo > 0) parts.Add(c.Ui("buff/does/tempo-up", ("n", d.Tempo)));
            if (d.AccuracyMultiplier < 1f) parts.Add(c.Ui("buff/does/misses"));
            if (d.EvasionBonus != 0f) parts.Add(c.Ui("buff/does/evasion", ("n", FormattableString.Invariant($"{(d.EvasionBonus > 0f ? "+" : "")}{d.EvasionBonus:0}")))); // GG-T297
            if (d.BreaksOnDamage) parts.Add(c.Ui("buff/does/breaks-on-hit"));
            if (d.BreaksOnMove) parts.Add(c.Ui("buff/does/breaks-on-move"));
            return parts.Count == 0 ? c.Ui(d.Kind == BuffKind.Buff ? "buff/does/beneficial" : "buff/does/harmful") : string.Join(", ", parts);
        }
    }
}
