using System;
using System.Collections.Generic;
using System.Linq;
using static Convergence.Core.Content.ContentLoader;

namespace Convergence.Core.Content
{
    /// <summary>The hero and enemy class checks: the class rows themselves, their Supporter effects and how each joins the roster. Part of <see cref="ContentLoader.Validate"/>.</summary>
    internal static class ClassValidator
    {
        private static bool Open(ClassDef c, DamageType t) => c.Resistances == null || !c.Resistances.TryGetValue(t, out var m) || m > 0f;

        internal static void Validate(ContentDb db, Func<string, bool> portraitExists, List<string> p)
        {
            var need = new ValidationRefs(db, p);
            foreach (var c in db.Classes.Values)
            {
                if (c.DropTable != null && !db.DropTables.ContainsKey(c.DropTable)) p.Add($"class {c.Id}: unknown drop table '{c.DropTable}'");
                // GG-T1063: Luck is flat per level (Formulas.LuckAtLevel, GG-T1028), never a class stat.
                if (c.BaseStats != null && c.BaseStats.Luck != 0f) p.Add($"class {c.Id}: BaseStats Luck {c.BaseStats.Luck} (Luck is flat per level, not a class stat)");
                if (c.Growth != null && c.Growth.Luck != 0f) p.Add($"class {c.Id}: Growth Luck {c.Growth.Luck} (Luck is flat per level, not a class stat)");
                if (c.Milestones != null)
                    foreach (var m in c.Milestones)
                        if (m?.Growth != null && m.Growth.Luck != 0f) p.Add($"class {c.Id}: milestone {m.Level} Luck {m.Growth.Luck} (Luck is flat per level, not a class stat)");
                var th = c.Thumbnail;
                if (th == null) p.Add($"class {c.Id}: no Thumbnail (frame it in tools/ThumbnailStudio)");
                else if (!(th.Zoom >= Thumbnail.MinZoom && th.Zoom <= Thumbnail.MaxZoom) || !(th.X >= Thumbnail.MinOffset && th.X <= Thumbnail.MaxOffset)
                         || !(th.Y >= Thumbnail.MinOffset && th.Y <= Thumbnail.MaxOffset))
                    p.Add($"class {c.Id}: Thumbnail out of range (Zoom {Thumbnail.MinZoom}..{Thumbnail.MaxZoom}, X/Y {Thumbnail.MinOffset}..{Thumbnail.MaxOffset})");
                if (c.Figure == null) p.Add($"class {c.Id}: no Figure (tools/import_art.py writes it when the portrait is imported)");
                else if (!c.Figure.IsValid) p.Add($"class {c.Id}: Figure must be a box with area inside the portrait (fractions 0..1)");
                // GG-T532: the male art's own framing is optional (it falls back to the female one), but must be sane when set.
                if (c.MaleFigure != null && !c.MaleFigure.IsValid) p.Add($"class {c.Id}: MaleFigure must be a box with area inside the portrait (fractions 0..1)");
                // GG-T557/GG-T561: portrait files follow the asset naming rule, and exist when the caller can look.
                foreach (var male in c.HasMalePortrait ? new[] { false, true } : new[] { false })
                {
                    string file;
                    try { file = c.PortraitFile(male); }
                    catch (ArgumentOutOfRangeException) { p.Add($"class {c.Id}: PortraitVariant {c.PortraitVariant} out of 0..99"); continue; }
                    if (!AssetNames.IsValid(file)) p.Add($"class {c.Id}: portrait '{file}' doesn't follow the asset naming rule (word-word-00)");
                    else if (portraitExists != null && !portraitExists(file)) p.Add($"class {c.Id}: missing portrait Portraits/{file}");
                }
                var mth = c.MaleThumbnail;
                if (mth != null && (!(mth.Zoom >= Thumbnail.MinZoom && mth.Zoom <= Thumbnail.MaxZoom) || !(mth.X >= Thumbnail.MinOffset && mth.X <= Thumbnail.MaxOffset)
                                    || !(mth.Y >= Thumbnail.MinOffset && mth.Y <= Thumbnail.MaxOffset)))
                    p.Add($"class {c.Id}: MaleThumbnail out of range (Zoom {Thumbnail.MinZoom}..{Thumbnail.MaxZoom}, X/Y {Thumbnail.MinOffset}..{Thumbnail.MaxOffset})");
                foreach (var a in c.Abilities) need.Ability(a, $"class {c.Id} abilities");
                foreach (var s in c.DefaultLoadout)
                {
                    if (s == null) { p.Add($"class {c.Id} loadout: null entry"); continue; }
                    if (s.StartsWith("item:")) need.Item(s.Substring(5), $"class {c.Id} loadout");
                    else need.Ability(s, $"class {c.Id} loadout");
                }
                need.Ability(c.ChargeAbility, $"class {c.Id} charge");
                if (c.Trap != null && !db.Traps.ContainsKey(c.Trap)) p.Add($"class {c.Id}: unknown trap '{c.Trap}'");
                if (c.Trail != null && !db.Traps.ContainsKey(c.Trail)) p.Add($"class {c.Id}: unknown trail '{c.Trail}'");
                need.Buff(c.OnHitBuff, $"class {c.Id} on-hit buff");
                need.Buff(c.Cloak, $"class {c.Id} Cloak");
                if (db.TryBuff(c.Cloak) is BuffDef cloak && !(cloak.ScorchShare > 0f)) p.Add($"class {c.Id}: Cloak {c.Cloak} has no ScorchShare (GG-T3296)");
                if (c.OnHitTurns < 0 || (c.OnHitTurns > 0 && string.IsNullOrEmpty(c.OnHitBuff))) p.Add($"class {c.Id}: OnHitTurns {c.OnHitTurns} needs an OnHitBuff and can't be negative (GG-T904)");
                need.Class(c.Remains, $"class {c.Id} remains");
                need.Class(c.LaysEgg, $"class {c.Id} egg");
                if (c.TameBond < 0) p.Add($"class {c.Id}: TameBond can't be negative (GG-T303)");
                // GG-T3272: Agile is a foe's trait (its Evasion slips pincer blows); a hero never carries it.
                if (c.HasTag(ClassDef.AgileTag) && c.Team != Team.Enemy) p.Add($"class {c.Id}: tag {ClassDef.AgileTag} is for enemy classes only (GG-T3272)");
                if (c.Plates.Count > 4) p.Add($"class {c.Id}: {c.Plates.Count} plate walls, at most 4 (GG-T3286)");
                foreach (var w in c.Plates)
                    if (w.Pips < 1 || w.Pips > 6) p.Add($"class {c.Id}: {w.Side} plate Pips {w.Pips} out of range [1, 6] (GG-T3286)");
                foreach (var g in c.Plates.GroupBy(w => w.Side).Where(g => g.Count() > 1))
                    p.Add($"class {c.Id}: plate side {g.Key} repeated (GG-T3286)");
                // GG-T3679: no foe is immune to Physical and to every other element but one (prepare-or-brute-force: a party without that one element must still win, at a cost).
                if (c.Team == Team.Enemy && !(Open(c, DamageType.Physical)) && Enum.GetValues(typeof(DamageType)).Cast<DamageType>().Count(t => t != DamageType.Physical && Open(c, t)) <= 1)
                    p.Add($"class {c.Id}: immune to Physical and to every other element but one (give Physical a small multiplier so brute force stays possible, GG-T3679)");
                foreach (var ph in c.BossPhases) need.Ability(ph.OnEnterAbility, $"class {c.Id} boss phase");
            }
        }

        internal static void ValidateSupports(ContentDb db, List<string> p)
        {
            foreach (var c in db.Classes.Values)
            {
                if (c.Team == Team.Hero && (c.Role == null || !HeroRoles.Contains(c.Role))) p.Add($"class {c.Id}: hero needs a Role (Tank/Healer/Mage/Striker/Support/Ranged), has '{c.Role}'");
                // GG-T306 (§14.1.3): pincer-capable foes engineer pincers with their kin as supporters, and any monster can be
                // tamed into the party's chains, so every enemy class brings its own support (no silent default strike).
                if (c.Team == Team.Enemy && c.Support == null) p.Add($"class {c.Id}: an enemy needs its own Support (every monster supports a pincer)");
                // GG-T187 (§1.2.3): a class's support action must be playable.
                if (c.Support != null) CheckSupport(db, c.Support, c.Team, new[] { c }, $"class {c.Id}", p);
            }
        }

        internal static void ValidateRoster(ContentDb db, List<string> p)
        {
            // GG-T1416: every hero class says how it joins the roster.
            foreach (var c in db.Classes.Values)
                if (c.Team == Team.Hero && c.Acquire == Acquire.None) p.Add($"class {c.Id}: a hero class needs Acquire set");
            // GG-T1037: a cut class becomes a placed hero, and nobody meets it again (summon pool, guests, recruitables).
            foreach (var c in db.Classes.Values)
            {
                if (!c.IsCut) continue;
                if (c.Team != Team.Hero) p.Add($"class {c.Id}: only a hero class can be cut");
                if (!db.Classes.TryGetValue(c.CutInto, out var into) || into.Team != Team.Hero || into.IsCut)
                    p.Add($"class {c.Id}: CutInto '{c.CutInto}' must be a hero class still in play");
            }
            bool Cut(string id) => id != null && db.Classes.TryGetValue(id, out var cd) && cd.IsCut;
            foreach (var c in db.Classes.Values) if (c.IsCut && c.Acquire == Acquire.Summon) p.Add($"class {c.Id}: a cut class can't be Acquire Summon (GG-T1037)");
            foreach (var st in db.Stages.Values)
                foreach (var w in st.Waves)
                {
                    foreach (var g in w.Guests) if (Cut(g?.Class)) p.Add($"stage {st.Id}: guest '{g.Class}' is a cut class (GG-T1037)");
                    foreach (var r in w.Recruitables) if (Cut(r?.Class)) p.Add($"stage {st.Id}: recruitable '{r.Class}' is a cut class (GG-T1037)");
                }
        }

        /// <summary>The Skill/Spell actives every hero class in play owns (GG-T3496, docs/ABILITY_ROSTER.md rule 1).</summary>
        internal const int HeroActives = 4;

        /// <summary>The loadout slots a hero brings to battle (GG-T3520, owner 2026-12-19): actives and item stacks share them,
        /// so carrying an item costs an ability slot. Meta's Progression.MaxBarSlots is the same number.</summary>
        internal const int LoadoutSlots = 4;

        /// <summary>
        /// GG-T3519 (epic GG-T3496): every hero class in play has exactly <see cref="HeroActives"/> Skill/Spell actives in
        /// <see cref="ClassDef.Abilities"/> (its Passive/Reactive entries are not counted), no active is on two hero classes,
        /// and its <see cref="ClassDef.DefaultLoadout"/> holds at most <see cref="LoadoutSlots"/> entries, each one of its own
        /// actives or an <c>item:</c> slot (GG-T3520). Enemy classes
        /// (and the monsters tamed from them) are exempt, as are cut classes (<see cref="ClassDef.IsCut"/>): a cut class is
        /// out of play and its saves become its CutInto hero, the same scope as the GG-T3260 passive rule. An id that is not
        /// in abilities.json or items.json is reported by <see cref="Validate"/>, so a kit or loadout holding one is not
        /// counted here again (one root cause, one problem).
        /// </summary>
        internal static void ValidateActives(ContentDb db, List<string> p)
        {
            var owner = new Dictionary<string, string>();
            foreach (var c in db.Classes.Values)
            {
                if (c.Team != Team.Hero || c.IsCut) continue;
                if (c.Abilities.Any(id => id == null || !db.Abilities.ContainsKey(id))) continue;
                var actives = c.Abilities.Where(id => db.Abilities[id].Kind == AbilityKind.Skill || db.Abilities[id].Kind == AbilityKind.Spell).ToList();
                if (actives.Count != HeroActives)
                    p.Add($"class {c.Id}: a hero class has exactly {HeroActives} Skill/Spell actives, has {actives.Count} ({string.Join(", ", actives)}) (GG-T3519)");
                foreach (var id in actives.Distinct())
                {
                    if (owner.TryGetValue(id, out var first)) p.Add($"class {c.Id}: active {id} is also on hero class {first}; an active belongs to one hero (GG-T3519)");
                    else owner[id] = c.Id;
                }
                var slots = c.DefaultLoadout;
                if (slots.Any(s => s == null || (s.StartsWith("item:") ? !db.Items.ContainsKey(s.Substring(5)) : !db.Abilities.ContainsKey(s)))) continue;
                if (slots.Count > LoadoutSlots || slots.Any(s => !s.StartsWith("item:") && !actives.Contains(s)))
                    p.Add($"class {c.Id}: DefaultLoadout holds at most {LoadoutSlots} entries, each one of its own actives or an item: slot, has [{string.Join(", ", slots)}] (GG-T3519)");
            }
        }

        /// <summary>
        /// The checks every <see cref="SupportDef"/> gets (§1.2.3), a class's own or a Duo's (GG-T1310): it must be playable
        /// (GG-T187), the widened effects stay in their sane ranges (GG-T298), and the generated "As a Supporter" sentence
        /// only uses glossary terms. <paramref name="casters"/> are the classes that may perform it (a Cast needs a damaging
        /// spell in each kit); <paramref name="who"/> starts each problem ("class knight", "duo x").
        /// </summary>
        internal static void CheckSupport(ContentDb db, SupportDef s, Team team, IList<ClassDef> casters, string who, List<string> p)
        {
            // Reach 0 would read as unlimited to PincerDetector yet "reach 1" on the card: at least 1.
            if (s.Range < 1) p.Add($"{who}: support range must be at least 1");
            if (s.Magnitude < 0f) p.Add($"{who}: support magnitude can't be negative");
            if (s.Effect == SupportEffect.Buff)
            {
                if (string.IsNullOrEmpty(s.Buff)) p.Add($"{who}: a Buff support needs a Buff id");
                else new ValidationRefs(db, p).Buff(s.Buff, $"{who} support");
            }
            if ((s.Effect == SupportEffect.Heal || s.Effect == SupportEffect.Haste || s.Effect == SupportEffect.AbilityCurrency) && s.Magnitude <= 0f)
                p.Add($"{who}: a {s.Effect} support needs a positive magnitude");
            float m = s.Magnitude;
            string w = $"{who} support";
            switch (s.Effect)
            {
                case SupportEffect.Haste:
                    if (m > SupportDef.MaxHasteSeconds) p.Add($"{w}: Haste {m}s is over {SupportDef.MaxHasteSeconds}s (seconds sooner, not a bar fraction)");
                    break;
                case SupportEffect.Crit:
                    if (!(m > 0f && m <= SupportDef.MaxCritBonus)) p.Add($"{w}: Crit {m} outside (0, {SupportDef.MaxCritBonus}] (crit chance fraction)");
                    break;
                case SupportEffect.Cast:
                    if (!(m > 0f && m <= SupportDef.MaxCastPower)) p.Add($"{w}: Cast power {m} outside (0, {SupportDef.MaxCastPower}]");
                    foreach (var c in casters)
                    {
                        bool any = false;
                        foreach (var id in c.Abilities)
                            if (db.TryAbility(id) is AbilityDef a && a.Kind == AbilityKind.Spell && a.BaseDamage > 0 && a.Filter != TargetFilter.AllyOnly) any = true;
                        if (!any) p.Add($"{w}: a Cast support needs a damaging spell in the class kit{(casters.Count > 1 ? " of " + c.Id : "")}");
                    }
                    break;
                case SupportEffect.Status:
                    if (!(m > 0f && m <= 1f)) p.Add($"{w}: Status chance {m} outside (0, 1]");
                    if (string.IsNullOrEmpty(s.Buff)) p.Add($"{w}: a Status support needs a Buff id");
                    else if (db.TryBuff(s.Buff) is BuffDef b) { if (b.Kind != BuffKind.Debuff) p.Add($"{w}: Status {s.Buff} is not a debuff"); }
                    else p.Add($"{w}: unknown status {s.Buff}");
                    break;
                case SupportEffect.Volley:
                    // GG-T834: a thrown hit, plus an optional status rider that only rolls where the hit lands.
                    if (!(m > 0f && m <= 1f)) p.Add($"{w}: Volley damage {m} outside (0, 1]");
                    if (string.IsNullOrEmpty(s.Buff)) { if (s.Chance != 0f) p.Add($"{w}: a Volley Chance needs a Buff id"); }
                    else
                    {
                        if (!(s.Chance > 0f && s.Chance <= 1f)) p.Add($"{w}: Volley chance {s.Chance} outside (0, 1]");
                        if (db.TryBuff(s.Buff) is BuffDef vb) { if (vb.Kind != BuffKind.Debuff) p.Add($"{w}: Volley status {s.Buff} is not a debuff"); }
                        else p.Add($"{w}: unknown status {s.Buff}");
                    }
                    break;
                case SupportEffect.Pushback:
                    if (!(m > 0f && m <= Battle.BattleConfig.PushbackMaxSeconds)) p.Add($"{w}: Pushback {m}s outside (0, {Battle.BattleConfig.PushbackMaxSeconds}]s");
                    break;
                case SupportEffect.AbilityCurrency:
                    // GG-T307: the mana meter is the party's; an enemy supporter would charge nothing.
                    if (team != Team.Hero) p.Add($"{w}: a Mana support is hero-only (an enemy would do nothing)");
                    break;
            }
            if (s.Chance != 0f && s.Effect != SupportEffect.Volley) p.Add($"{w}: Chance is only read by a Volley support");
            if (s.Projectile != null && db.VfxPrefabs != null && db.VfxPrefabs.Find(s.Projectile) == null)
                p.Add($"{w}: Projectile '{s.Projectile}' is not in vfx.json");
            if (s.Sfx != null && !SupportSfxCues.Contains(s.Sfx))
                p.Add($"{w}: Sfx '{s.Sfx}' is not a battle/element/status cue in the sound taxonomy (Resources/Audio/Sfx)");
            if (db.GlossaryIndex.Count > 0)
                foreach (var t in Glossary.Terms(Rules.SupportText.Describe(db, s)))
                    if (db.TryTerm(t) == null) p.Add($"{w}: unknown glossary term [{t}] in its supporter sentence");
        }
    }
}
