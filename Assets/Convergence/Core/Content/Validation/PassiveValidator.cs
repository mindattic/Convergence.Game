using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;

namespace Convergence.Core.Content
{
    /// <summary>
    /// The passives.json checks (§1.2.3 Supporter passives, GG-T3259). Part of <see cref="ContentLoader.Validate"/>. Each
    /// passive has a unique id and a Support that passes the checks a class's own gets (<see cref="ClassValidator.CheckSupport"/>)
    /// plus the passive ones: a passive effect (<see cref="PassiveDef.Effects"/>) in its range (ExtraStrike 0..1 damage,
    /// Accuracy 1..<see cref="BattleConfig.PassiveMaxAccuracy"/> points, Sunder 1..<see cref="BattleConfig.PassiveMaxSunderPips"/>
    /// pips), aimed at the Attacker or its Chain, with a projectile in vfx.json and a support sound cue, and every Prose line
    /// present. Every class's <see cref="ClassDef.Passives"/> names known passives, at most <see cref="PassiveDef.MaxPerClass"/>,
    /// and a Mana (AbilityCurrency) passive only on a hero class; every hero class in play names at least one once the
    /// catalogue has any (GG-T3260), enemy classes may name none.
    /// </summary>
    internal static class PassiveValidator
    {
        internal static void Validate(ContentDb db, List<string> p)
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var ps in db.Passives)
            {
                if (ps == null || string.IsNullOrWhiteSpace(ps.Id)) { p.Add("passives.json: a passive needs an Id"); continue; }
                string w = $"passive {ps.Id}";
                if (!ids.Add(ps.Id.Trim())) p.Add($"{w}: duplicate id");
                if (ps.Counters == null || ps.Counters.Count == 0 || ps.Counters.Any(string.IsNullOrWhiteSpace))
                    p.Add($"{w}: needs Counters (the tags of what it answers), none blank");
                var s = ps.Support;
                if (s == null) { p.Add($"{w}: needs a Support"); continue; }
                CheckPassive(db, s, w, p);
                // Every passive is a hero's in content; a Mana passive on an enemy is caught at the class below.
                ClassValidator.CheckSupport(db, s, Team.Hero, new List<ClassDef>(), w, p);
                if (db.TextJoined)
                    foreach (var u in PassiveDef.UiIds(new[] { ps }))
                        if (!db.Texts.TryGetValue(ProseText.UiKey + u, out var t) || t.Missing)
                            p.Add($"{w}: no Prose text {ProseText.UiKey}{u}");
            }
            // The rule sentences are per effect, so they are checked once (not under each passive).
            if (db.TextJoined)
                foreach (var e in PassiveDef.Effects)
                {
                    string key = ProseText.UiKey + PassiveDef.RuleId(e);
                    if (db.Passives.Any(x => x?.Support?.Effect == e) && (!db.Texts.TryGetValue(key, out var t) || t.Missing))
                        p.Add($"passives.json: no Prose text {key} for the {e} effect");
                }

            foreach (var c in db.Classes.Values)
            {
                // GG-T3260 (decision 15): every hero in play lends 1..2 passives, so a party is built from what each hero
                // lends as much as from its own kit; enemy classes may name none. A content set with no catalogue (an old
                // fixture) has nothing to name, so the rule waits for one.
                if ((c.Passives == null || c.Passives.Count == 0) && c.Team == Team.Hero && !c.IsCut && db.Passives.Count > 0)
                    p.Add($"class {c.Id}: a hero class lends 1..{PassiveDef.MaxPerClass} passives (passives.json ids), names none");
                // GG-T3860 (owner 2026-12-26): every hero has 4 active abilities, at least one Passive and at least one Reactive;
                // what it lends as a supporter answers a pincer, so it counts as a Reactive.
                if (c.Team == Team.Hero && !c.IsCut && db.Passives.Count > 0 && c.Abilities != null)
                {
                    var kit = c.Abilities.Select(db.TryAbility).Where(a => a != null).ToList();
                    int active = kit.Count(a => a.Kind == AbilityKind.Skill || a.Kind == AbilityKind.Spell);
                    if (active != 4) p.Add($"class {c.Id}: a hero has 4 active abilities, has {active}");
                    if (!kit.Any(a => a.Kind == AbilityKind.Passive)) p.Add($"class {c.Id}: a hero has at least one Passive ability, has none");
                    if (!kit.Any(a => a.Kind == AbilityKind.Reactive) && (c.Passives == null || c.Passives.Count == 0)) p.Add($"class {c.Id}: a hero has at least one Reactive ability or supporter effect, has none");
                }
                if (c.Passives == null || c.Passives.Count == 0) continue;
                string w = $"class {c.Id}";
                if (c.Passives.Count > PassiveDef.MaxPerClass) p.Add($"{w}: {c.Passives.Count} passives, at most {PassiveDef.MaxPerClass}");
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var id in c.Passives)
                {
                    var ps = db.TryPassive(id);
                    if (ps == null) { p.Add($"{w}: unknown passive '{id}'"); continue; }
                    if (!seen.Add(ps.Id)) p.Add($"{w}: passive '{id}' listed twice");
                    // GG-T307: the Aura meter is the party's; an enemy lending Mana would charge nothing.
                    if (ps.Support?.Effect == SupportEffect.AbilityCurrency && c.Team != Team.Hero)
                        p.Add($"{w}: passive '{id}' is a Mana passive, hero classes only");
                }
            }
        }

        /// <summary>The passive-only checks on a passive's Support (the rest are <see cref="ClassValidator.CheckSupport"/>'s).</summary>
        private static void CheckPassive(ContentDb db, SupportDef s, string w, List<string> p)
        {
            float m = s.Magnitude;
            if (Array.IndexOf(PassiveDef.Effects, s.Effect) < 0)
                p.Add($"{w}: {s.Effect} is not a passive effect ({string.Join(", ", PassiveDef.Effects)})");
            // Passives help the attacker they are lent to: Status and Sunder land on the trapped foes whatever the Target says.
            if (s.Target != SupportTarget.Attacker && s.Target != SupportTarget.Chain)
                p.Add($"{w}: Target {s.Target} (a passive is lent to the Attacker or its Chain)");
            switch (s.Effect)
            {
                case SupportEffect.ExtraStrike:
                    if (!(m > 0f && m <= 1f)) p.Add($"{w}: ExtraStrike damage {m} outside (0, 1]");
                    break;
                case SupportEffect.Accuracy:
                    if (!(m >= 1f && m <= BattleConfig.PassiveMaxAccuracy)) p.Add($"{w}: Accuracy {m} outside 1..{BattleConfig.PassiveMaxAccuracy} points");
                    break;
                case SupportEffect.Sunder:
                    if (!(m >= 1f && m <= BattleConfig.PassiveMaxSunderPips) || m != (float)Math.Round(m))
                        p.Add($"{w}: Sunder {m} pips is not a whole 1..{BattleConfig.PassiveMaxSunderPips}");
                    break;
                case SupportEffect.Hone:
                    // Whetstone: the buff it gives after stripping the weapon debuffs.
                    if (string.IsNullOrEmpty(s.Buff)) p.Add($"{w}: a Hone passive needs a Buff id (the buff it gives)");
                    else if (db.TryBuff(s.Buff) is BuffDef hb) { if (hb.Kind != BuffKind.Buff) p.Add($"{w}: Hone buff {s.Buff} is not a buff"); }
                    else p.Add($"{w}: unknown buff '{s.Buff}'");
                    break;
                case SupportEffect.Buff:
                    if (db.TryBuff(s.Buff) is BuffDef bb && bb.Kind != BuffKind.Buff) p.Add($"{w}: Buff {s.Buff} is a debuff (a passive helps the attacker)");
                    break;
            }
            if (string.IsNullOrEmpty(s.Projectile)) p.Add($"{w}: needs a Projectile (vfx.json)");
            if (string.IsNullOrEmpty(s.Sfx)) p.Add($"{w}: needs an Sfx (a support cue)"); // an unknown cue is CheckSupport's
        }
    }
}
