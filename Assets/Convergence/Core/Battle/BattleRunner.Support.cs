using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Battle
{
    /// <summary>
    /// Supporter actions (§1.2.3, GG-T187, widened by GG-T298): what a living ally chained to a pincer attacker does when
    /// the pincer resolves — its class's <see cref="SupportDef"/>. Usable by either team (an enemy class with a Support
    /// gets the same effects; one without strikes at 50%).
    /// </summary>
    internal sealed partial class BattleRunner
    {
        /// <summary>GG-T307: the enemy whose own turn closed the pincer now resolving (null for hero pincers).</summary>
        private Unit supportTurnOwner;

        /// <summary>
        /// GG-T833 (§1.2.4): does <paramref name="def"/> help the attacker, so it resolves in the Prep phase before the
        /// blows (an empowered or healed attacker strikes with it)? Crit, Heal, Haste, Cleanse, Mana and a Buff on anyone
        /// but the supporter itself do; Strike, Cast, Status, Pushback and a Self buff (a taunt) follow up after.
        /// </summary>
        public static bool IsPrepSupport(SupportDef def) =>
            def.Effect == SupportEffect.Crit || def.Effect == SupportEffect.Heal || def.Effect == SupportEffect.Haste
            || def.Effect == SupportEffect.Cleanse || def.Effect == SupportEffect.AbilityCurrency
            || (def.Effect == SupportEffect.Buff && def.Target != SupportTarget.Self);

        /// <summary>
        /// Crit supporters (GG-T298) lend the attacker their chain reaches +Magnitude crit chance for this pincer's blows
        /// (several stack, the total capped at <see cref="SupportDef.MaxSupportedCritPercent"/>). Called from the Prep
        /// phase; <see cref="ResolvePincer"/> clears the loan once both attackers have struck.
        /// </summary>
        private void LendSupportCrit(Pincer p, Unit sup, SupportDef def)
        {
            var attacker = p.AttackerOf(sup);
            if (!attacker.Alive) return;
            int bondTier = CohesionTier(sup, attacker);
            float bonus = Math.Min(SupportDef.MaxCritBonus, Math.Max(0f, def.Magnitude * SupportScale(attacker, bondTier)));
            attacker.SupportCritBonus += bonus;
            var ev = new SupportActionEvent { SupporterId = sup.Id, AttackerId = attacker.Id, Effect = def.Effect, Label = SupportLabel(sup, def), Amount = bonus, BondTier = bondTier, Step = NextPrepStep() };
            ev.Targets.Add(attacker.Id);
            Emit(ev);
            CreditPair(sup, attacker);
        }

        /// <summary>
        /// One pincer phase's supporters (GG-T833): each living supporter whose support belongs to this phase
        /// (<see cref="IsPrepSupport"/>) performs it, then its OnPincerAsSupporter triggers fire. A supporter bonded to its
        /// attacker as a Duo (GG-T1310) performs the Duo's support instead (<see cref="PincerDetector.SupportOf(ContentDb, Unit, Unit, int)"/>).
        /// </summary>
        private void PerformSupports(Pincer p, List<Unit> supporters, Team team, bool prep, Dictionary<Unit, float> push)
        {
            foreach (var sup in supporters)
            {
                if (!sup.Alive || S.IsOver) continue;
                var def = PincerDetector.SupportOf(C, sup, p.AttackerOf(sup), CohesionTier(sup, p.AttackerOf(sup)));
                if (IsPrepSupport(def) != prep) continue;
                if (def.Effect == SupportEffect.Crit) LendSupportCrit(p, sup, def);
                else PerformSupport(p, sup, def, team, push);
                if (sup.Alive) Fire(TriggerOn.OnPincerAsSupporter, sup, new TriggerContext { Target = p.AttackerOf(sup) });
            }
        }

        /// <summary>GG-T3261: the running count of this pincer's Prep announcements (-1 outside a Prep phase).</summary>
        private int prepStep = -1;

        /// <summary>GG-T3261 (§1.2.4): the next Prep Step (1..n across the pincer), or 0 outside the Prep phase.</summary>
        private int NextPrepStep() => prepStep >= 0 ? ++prepStep : 0;

        /// <summary>GG-T3261: passive effects whose runtime has landed (a passive whose effect is not here is skipped,
        /// never announced as doing nothing). ExtraStrike landed with GG-T3262, Sunder with GG-T3263, Accuracy with
        /// GG-T3264, Hone with GG-T3265.</summary>
        private static bool PassiveEffectLive(SupportEffect e) =>
            e == SupportEffect.ExtraStrike || // GG-T3262: Grant Extra Attack (BattleRunner.ExtraStrike.cs)
            e == SupportEffect.Cleanse || e == SupportEffect.Buff || e == SupportEffect.Status || e == SupportEffect.AbilityCurrency
            || e == SupportEffect.Accuracy || e == SupportEffect.Hone
            || e == SupportEffect.Sunder; // GG-T3263: Crack Armor (BattleRunner.CrackArmor.cs)

        /// <summary>
        /// GG-T3261 (§1.2.3 "Supporter passives", §1.2.4): the Prep phase's first beats. Every living supporter (as
        /// <see cref="PincerDetector"/> lists them, A's then B's), never an attacker, lends each passive its class names
        /// (<see cref="ClassDef.Passives"/>, in list order) to the attacker it is chained to, through
        /// <see cref="PerformSupport"/>. A Duo replaces only the Support action, never these. No Rng is drawn here.
        /// </summary>
        private void PerformPassives(Pincer p, List<Unit> supporters, Team team, Dictionary<Unit, float> push)
        {
            foreach (var sup in supporters)
            {
                if (sup == p.A || sup == p.B || sup.Def?.Passives == null || sup.Def.Passives.Count == 0) continue;
                foreach (var id in sup.Def.Passives)
                {
                    if (!sup.Alive || S.IsOver || !p.AttackerOf(sup).Alive) break;
                    var passive = C.TryPassive(id);
                    if (passive?.Support == null || !PassiveEffectLive(passive.Support.Effect)) continue;
                    PerformSupport(p, sup, passive.Support, team, push, passive);
                }
            }
        }

        /// <summary>GG-T3537 (GG-T3270): one passive a hero lent that did something, into
        /// <see cref="BattleResults.PassiveGrants"/> (hero class → passive id → count).</summary>
        private void CountPassiveGrant(string heroClass, string passiveId)
        {
            var byPassive = S.Results.PassiveGrants;
            if (!byPassive.TryGetValue(heroClass, out var counts)) byPassive[heroClass] = counts = new Dictionary<string, int>();
            counts.TryGetValue(passiveId, out var n);
            counts[passiveId] = n + 1;
        }

        /// <summary>
        /// A supporter's class support action (§1.2.3): the classic strike on every trapped opponent, a heal / buff / haste /
        /// mana / cleanse on the attacker it's chained to, the chain itself, the party or itself, or (GG-T298) a spell from
        /// its kit, a status or a shove on the trapped opponents. Pushback is collected into <paramref name="push"/> so the
        /// pincer pushes each foe once. Crit is handled by <see cref="LendSupportCrit"/>. GG-T3261: with
        /// <paramref name="passive"/> it lends that passive instead: the bond (decision 7) scales only Accuracy and Aura
        /// magnitudes, and an effect with nothing to do still announces, Capped.
        /// </summary>
        private void PerformSupport(Pincer p, Unit sup, SupportDef def, Team team, Dictionary<Unit, float> push, PassiveDef passive = null)
        {
            var attacker = p.AttackerOf(sup);
            int bondTier = CohesionTier(sup, attacker);
            bool scaled = passive == null || def.Effect == SupportEffect.Accuracy || def.Effect == SupportEffect.AbilityCurrency;
            float mag = def.Magnitude * (scaled ? SupportScale(attacker, bondTier) : 1f);
            var targets = new List<Unit>();
            AbilityDef spell = null;
            if (HitsTrapped(def.Effect)) { foreach (var o in p.Opponents) if (o.Alive && !wardedThisPincer.Contains(o)) targets.Add(o); }
            else
                switch (def.Target)
                {
                    case SupportTarget.Self: targets.Add(sup); break;
                    case SupportTarget.Chain: foreach (var u in p.ChainOf(sup)) if (u.Alive) targets.Add(u); break;
                    case SupportTarget.Party: foreach (var u in S.Living(team)) targets.Add(u); break;
                    default: if (attacker.Alive) targets.Add(attacker); break;
                }
            if (def.Effect == SupportEffect.Cast)
            {
                spell = PickSupportSpell(sup);
                if (spell == null || targets.Count == 0) return; // no damaging spell in its kit (or silenced): it does nothing
            }
            var ev = new SupportActionEvent
            {
                SupporterId = sup.Id, AttackerId = attacker.Id, Effect = def.Effect,
                Label = passive != null ? C.Ui(PassiveDef.NameId(passive.Id)) : SupportLabel(sup, def),
                AbilityId = spell?.Id, BuffId = def.Effect == SupportEffect.Status || def.Effect == SupportEffect.Volley || (passive != null && (def.Effect == SupportEffect.Buff || def.Effect == SupportEffect.Hone)) ? def.Buff : null, Amount = mag,
                BondTier = bondTier, PassiveId = passive?.Id, Step = NextPrepStep(),
                Capped = passive != null && (PassiveIdle(def, targets, team, mag)
                    || (def.Effect == SupportEffect.Sunder && !CracksAny(attacker, targets, mag))), // GG-T3263: no yielding wall faces the attacker
            };
            foreach (var t in targets) ev.Targets.Add(t.Id);
            Emit(ev);
            if (passive != null && !ev.Capped && sup.IsHero && sup.Def != null) CountPassiveGrant(sup.Def.Id, passive.Id); // GG-T3537
            // §25.20: helping an ally counts once per support; a heal is credited by Heal itself.
            if (!HitsTrapped(def.Effect) && def.Effect != SupportEffect.Heal)
                foreach (var t in targets) CreditPair(sup, t);

            switch (def.Effect)
            {
                case SupportEffect.Strike:
                    float frac = def.Magnitude > 0f ? mag : BattleConfig.SupporterDamageFraction * SupportScale(attacker, bondTier);
                    foreach (var target in targets)
                        if (sup.Alive && target.Alive) Strike(sup, target, frac, BlowKind.Support);
                    break;
                case SupportEffect.Heal:
                    foreach (var t in targets)
                        if (t.Alive && t.Hp < t.MaxHp) Heal(t, Math.Max(1, (int)Math.Round(t.MaxHp * mag)), sup);
                    break;
                case SupportEffect.Buff:
                    var buff = C.TryBuff(def.Buff);
                    if (buff != null)
                        foreach (var t in targets)
                        {
                            // GG-T307: a Turns buff lent to the enemy whose turn this is gets one more turn — now done for
                            // every buff in ApplyBuff (the turn owner is recoverActorId), so it is not added twice here.
                            ApplyBuff(t, buff, buff.Duration);
                        }
                    break;
                case SupportEffect.Haste:
                    foreach (var t in targets) if (t.Alive) HastenSeconds(t, mag, "support:" + sup.Id);
                    break;
                case SupportEffect.ExtraStrike:
                    foreach (var t in targets) LendExtraStrike(t, mag, passive); // GG-T3262: one stack each, capped
                    break;
                case SupportEffect.Sunder:
                    CrackArmor(sup, attacker, targets, mag, passive); // GG-T3263: the wall on the attacker's side only
                    break;
                case SupportEffect.Accuracy:
                    // GG-T3264 (decision 9): Cheer! lends accuracy points for this pincer's blows; several add, the total
                    // capped at PassiveMaxAccuracy (PassiveIdle marks a loan that ran into the cap Capped).
                    foreach (var t in targets)
                        if (t.Alive) t.SupportAccuracy = Math.Min(BattleConfig.PassiveMaxAccuracy, t.SupportAccuracy + Math.Max(0f, mag));
                    break;
                case SupportEffect.AbilityCurrency:
                    if (team != Team.Hero) break;
                    if (LifeRules.On) foreach (var t in targets) EarnAbilityCurrency(LifeRules.SupportPoints(mag), t.Id, "support"); // GG-T3722: Life for whom it backs
                    else EarnAbilityCurrency(LifeRules.SupportPoints(mag), sup.Id, "support");
                    break;
                case SupportEffect.Cleanse:
                    foreach (var t in targets) RemoveBuffsWhere(t, b => b.Def.Kind == BuffKind.Debuff, "cleansed");
                    break;
                case SupportEffect.Hone:
                    // GG-T3265 (Whetstone): strip every weapon-fouling status (acid Corroded), then give the honed buff;
                    // a second Whetstone refreshes it (its own Stacking says how).
                    var honed = C.TryBuff(def.Buff);
                    foreach (var t in targets)
                    {
                        if (!t.Alive) continue;
                        RemoveBuffsWhere(t, b => b.Def.WeaponDebuff, "honed");
                        if (honed != null) ApplyBuff(t, honed, honed.Duration);
                    }
                    break;
                case SupportEffect.Cast:
                    foreach (var t in targets)
                        if (sup.Alive && t.Alive && !S.IsOver) SupportSpellHit(sup, spell, t, mag);
                    break;
                case SupportEffect.Status:
                    var status = C.TryBuff(def.Buff);
                    if (status == null) break;
                    float chance = Math.Min(1f, mag);
                    foreach (var t in targets)
                        if (t.Alive && (chance >= 1f || S.Rng.Chance(chance))) ApplyBuff(t, status, status.Duration);
                    break;
                case SupportEffect.Volley:
                    var rider = C.TryBuff(def.Buff);
                    float odds = MathUtil.Clamp01(def.Chance);
                    foreach (var t in targets)
                    {
                        if (!sup.Alive || !t.Alive || S.IsOver) continue;
                        bool landed = Strike(sup, t, mag, BlowKind.Support, thrown: true);
                        if (landed && rider != null && odds > 0f && t.Alive && (odds >= 1f || S.Rng.Chance(odds))) ApplyBuff(t, rider, rider.Duration);
                    }
                    break;
                case SupportEffect.Pushback:
                    foreach (var t in targets)
                    {
                        push.TryGetValue(t, out var had);
                        push[t] = had + mag;
                    }
                    break;
            }
        }

        /// <summary>GG-T3261 (decision 7): a passive with nothing to do here — no target, nothing to cleanse, Aura full or
        /// an enemy's (the meter is the party's), its buff unknown. It still announces, Capped.</summary>
        private bool PassiveIdle(SupportDef def, List<Unit> targets, Team team, float mag)
        {
            if (targets.Count == 0) return true;
            switch (def.Effect)
            {
                case SupportEffect.Cleanse: return !targets.Exists(t => t.Buffs.Exists(b => b.Def.Kind == BuffKind.Debuff));
                case SupportEffect.ExtraStrike: return targets.TrueForAll(ExtraStrikesCapped); // GG-T3262: already at the cap
                case SupportEffect.AbilityCurrency: return team != Team.Hero || (LifeRules.On ? targets.TrueForAll(t => t.Hp >= t.MaxHp) : S.PartyAbilityCurrencyFull);
                // GG-T3264: an Accuracy loan that would take its attacker beyond PassiveMaxAccuracy is cut there, Capped.
                case SupportEffect.Accuracy: return targets.Exists(t => t.SupportAccuracy + mag > BattleConfig.PassiveMaxAccuracy);
                case SupportEffect.Buff:
                case SupportEffect.Status:
                case SupportEffect.Hone: return C.TryBuff(def.Buff) == null;
                default: return false;
            }
        }

        /// <summary>The cut-in's words: the support's label, or "Duo: &lt;Label&gt;" when it is a Duo's (GG-T1310).</summary>
        private static string SupportLabel(Unit sup, SupportDef def) =>
            ReferenceEquals(def, PincerDetector.SupportOf(sup)) ? def.DisplayLabel : DuoDef.CutInLabel(def);

        /// <summary>§25.20 (GG-T1309): a supporter bonded to its attacker at <see cref="BattleConfig.BondedSupportTier"/>+ supports harder.</summary>
        private static float BondedSupportScale(int bondTier) =>
            bondTier >= BattleConfig.BondedSupportTier ? 1f + BattleConfig.BondedSupportBonus : 1f;

        /// <summary>The one scale on a support's power: the bond's (<see cref="BondedSupportScale"/>), times
        /// 1+<see cref="Shards.SupportBonus"/> when a Shard Combo empowered the attacker it is chained to (§14.26).</summary>
        private float SupportScale(Unit attacker, int bondTier) =>
            BondedSupportScale(bondTier) * ShardSupportScale(attacker);

        /// <summary>Effects aimed at the trapped opponents rather than at allies.</summary>
        public static bool HitsTrapped(SupportEffect e) =>
            e == SupportEffect.Strike || e == SupportEffect.Cast || e == SupportEffect.Status || e == SupportEffect.Pushback
            || e == SupportEffect.Volley || e == SupportEffect.Sunder;

        /// <summary>
        /// The supporter's damaging spells — its class kit, then (heroes) its battle bar, in that order, each once: Spell
        /// kind, BaseDamage &gt; 0, not ally-only. One is drawn with the battle Rng (no draw when there is only one); null
        /// when it has none or is silenced.
        /// </summary>
        private AbilityDef PickSupportSpell(Unit sup)
        {
            if (sup.IsSilenced) return null;
            var list = SupportSpells(C, sup);
            if (list.Count == 0) return null;
            return list.Count == 1 ? list[0] : list[S.Rng.Range(0, list.Count)];
        }

        /// <summary>Every damaging spell <paramref name="u"/> could echo as a Cast supporter (GG-T298), in kit then bar order.</summary>
        public static List<AbilityDef> SupportSpells(ContentDb c, Unit u)
        {
            var list = new List<AbilityDef>();
            void Add(string id)
            {
                var a = c.TryAbility(id);
                if (a == null || a.Kind != AbilityKind.Spell || a.BaseDamage <= 0 || a.Filter == TargetFilter.AllyOnly) return;
                foreach (var x in list) if (x.Id == a.Id) return;
                list.Add(a);
            }
            if (u?.Def?.Abilities != null) foreach (var id in u.Def.Abilities) Add(id);
            if (u?.Bar != null) foreach (var slot in u.Bar) if (slot?.AbilityId != null) Add(slot.AbilityId);
            return list;
        }

        /// <summary>One echoed spell landing on one trapped foe: the spell's own damage (resistances, the caster's INT
        /// power) × <paramref name="power"/>, no crit, no rider status — a support echo, not the real cast.</summary>
        private void SupportSpellHit(Unit sup, AbilityDef spell, Unit t, float power)
        {
            bool wet = spell.DamageType == DamageType.Lightning && t.HasBuff("wet");
            int dmg = Formulas.SpellDamage(spell, t, wet);
            if (dmg <= 0) { Damage(t, 0, sup, HitKind.Normal, spell.DamageType, null, "immune"); return; }
            dmg = Math.Max(1, (int)Math.Round(dmg * Formulas.CasterPower(spell, sup) * sup.OutgoingDamageMultiplier * power));
            Damage(t, dmg, sup, HitKind.Normal, spell.DamageType, wet ? "Shock!" : null);
        }

        /// <summary>
        /// Haste in seconds (GG-T298, §2.3): the target acts <paramref name="seconds"/> sooner — the mirror of
        /// <see cref="Pushback"/>. A turn icon gains that much IP at its current rate (never past a full bar); a cast is
        /// rushed by that many ticks; a hero also lifts party tempo by the bar fraction it covers (§2.11).
        /// </summary>
        private void HastenSeconds(Unit t, float seconds, string source)
        {
            if (!(seconds > 0f) || !t.Alive) return;
            seconds = Math.Min(seconds, SupportDef.MaxHasteSeconds);
            int ticks = Formulas.SecondsToTicks(seconds);
            // Like Hasten: a tamed beast/wanderer, and a hero under HeroTimeline (GG-T1102), has its own icon, hastened
            // directly, not via party tempo.
            if (t.IsCommandable && !TurnRules.IsHeroIcon(S, t))
                AddTempo(source, Math.Max(1, (int)Math.Round(seconds / BattleConfig.BarSeconds / BattleConfig.HastenUPerTempo)), BattleConfig.DefaultTempoTurns);
            var turn = S.TurnEntryOf(t.Id);
            if (turn != null)
            {
                float from = BattleEngine.BarU(S, turn);
                turn.StunTicks = 0;
                RushTurn(turn, t, ticks);
                Emit(new HastenedEvent { EntryId = turn.Id, UnitId = t.Id, FromU = from, ToU = BattleEngine.BarU(S, turn) });
                return;
            }
            var cast = S.CastEntryOf(t.Id);
            if (cast != null)
            {
                float from = BattleEngine.BarU(S, cast);
                cast.RemainingTicks = Math.Max(0, cast.RemainingTicks - ticks);
                Emit(new HastenedEvent { EntryId = cast.Id, UnitId = t.Id, FromU = from, ToU = BattleEngine.BarU(S, cast) });
            }
        }
    }
}
