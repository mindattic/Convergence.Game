using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Battle
{
    internal sealed partial class BattleRunner
    {
        /// <summary>The ability a bar slot fires. A plain consumable becomes a synthesized single-target heal/damage. An
        /// ability that takes its caster's element (GG-T1134) comes back in <paramref name="caster"/>'s.</summary>
        public static AbilityDef AbilityForSlot(ContentDb c, AbilitySlot slot, Unit caster = null)
        {
            if (slot == null || slot.IsEmpty) return null;
            if (!slot.IsItem) return c.TryAbility(slot.AbilityId)?.ForCaster(caster?.Def);
            return ItemAbility(c, c.TryItem(slot.ItemId));
        }

        /// <summary>A consumable's battle effect as an ability: its OnUseAbility, or one synthesized from the item's knobs.</summary>
        public static AbilityDef ItemAbility(ContentDb c, ItemDef item)
        {
            if (item == null || item.OutOfBattleOnly) return null;
            var onUse = c.TryAbility(item.OnUseAbility);
            if (onUse != null) return onUse;
            var a = new AbilityDef
            {
                Id = "item:" + item.Id, Name = item.Name, Kind = AbilityKind.Item, Icon = item.Icon,
                Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.AllyOnly,
            };
            if (item.Escape) { a.Escape = true; a.Shape = TargetShape.Self; a.Mode = TargetMode.Auto; return a; }
            if (item.Revives) { a.Revives = true; a.BaseHeal = Math.Max(1, item.BaseHealing); a.Shape = TargetShape.Self; a.Mode = TargetMode.Auto; return a; }
            if (LifeRules.On && item.HealMaxLifeShare > 0f) // GG-T3722: the bar draughts heal a share of max Life
            {
                a.HealMaxLifeShare = item.HealMaxLifeShare; a.Shape = item.HealsParty ? TargetShape.AllAllies : TargetShape.Self; a.Mode = TargetMode.Auto;
                return a;
            }
            if (item.GrantsAbilityCurrency100s > 0) { a.GrantsAbilityCurrency100s = item.GrantsAbilityCurrency100s; a.Shape = TargetShape.Self; a.Mode = TargetMode.Auto; return a; }
            if (item.BaseDamage > 0)
            {
                a.BaseDamage = item.BaseDamage; a.DamageType = item.DamageType; a.Filter = TargetFilter.EnemyOnly;
                a.Motion = ProjectileMotion.Bezier; a.BonusVsTag = item.BonusVsTag; a.BonusMultiplier = item.BonusMultiplier;
                return a;
            }
            if (item.BaseHealing > 0 || item.CuresBuff != null || item.CuresAll)
            {
                a.BaseHeal = item.BaseHealing; a.RemovesBuff = item.CuresBuff; a.RemovesDebuffs = item.CuresAll;
                return a;
            }
            return null;
        }

        private bool Refuse(Unit caster, string reason)
        {
            Emit(new AbilityRefusedEvent { CasterId = caster?.Id ?? -1, Reason = reason });
            if (caster != null) Emit(new AnnounceEvent { Id = reason, UnitId = caster.Id, Refusal = true });
            return false;
        }

        private bool DoUseSlot(UseSlotCommand cmd)
        {
            var hero = S.UnitById(cmd.HeroId);
            if (hero == null || !hero.Alive || !hero.IsHero) return Refuse(null, "no-such-hero");
            var status = BattleEngine.GetSlotStatus(S, hero.Id, cmd.Slot);
            switch (status)
            {
                case SlotStatus.Ready: break;
                case SlotStatus.Silenced: return Refuse(hero, "silenced");
                case SlotStatus.Unaffordable: return Refuse(hero, TurnRules.UsesAbilityCurrency(S) ? "no-momentum" : "still-charging");
                case SlotStatus.CastCapReached: return Refuse(hero, "too-many-spells");
                case SlotStatus.Cooldown: return Refuse(hero, "recharging");
                case SlotStatus.Recharging: return Refuse(hero, "recharging"); // GG-T3627
                case SlotStatus.NotEnoughLife: return Refuse(hero, "not-enough-mana"); // GG-T3627: Life is the mana
                case SlotStatus.OutOfCharges: return Refuse(hero, "none-left");
                case SlotStatus.CannotAct: return Refuse(hero, "cant-act");
                case SlotStatus.Locked: return Refuse(hero, "locked");
                case SlotStatus.GearGone: return Refuse(hero, "gear-gone");
                case SlotStatus.NoTargets: return Refuse(hero, "no-target"); // nothing on the board it could act on (GG-T413)
                default: return Refuse(hero, "empty");
            }

            var slot = hero.Bar[cmd.Slot];
            var a = AbilityForSlot(C, slot, hero);
            if (a == null) return Refuse(hero, "empty");

            bool auto = TargetPatterns.IsAuto(a);
            var picks = TargetPatterns.Of(a).Picks > 1 ? cmd.Picks : null; // GG-T2141
            Coord anchor = auto ? TargetResolver.AutoAnchor(hero) : picks?[0] ?? cmd.Target;
            if (picks != null ? !TargetResolver.IsValidPicks(S, a, hero, picks)
                : !auto &&!TargetResolver.IsValidPick(S, a, hero, anchor)) return Refuse(hero, "no-target");
            if (a.Revives && !S.Units.Exists(u => u.IsHero && !u.Alive && u.Hp <= 0 && !u.IsWildTamed)) return Refuse(hero, "nobody-to-revive");
            if (a.Revives && ReviveSpot(hero) == null) return Refuse(hero, "no-room");
            if (a.Vanishes && SmokeVanish.Landings(S, hero, hero.Pos).Count == 0) return Refuse(hero, "no-room"); // GG-T861
            if (!a.IsTeleport && !a.Vanishes && !a.Revives && !a.Escape && a.GrantsAbilityCurrency100s <= 0 && TargetResolver.Collect(S, a, hero, anchor).Count == 0 && auto)
                return Refuse(hero, "no-target");
            if (a.Echoes)
            {
                // GG-T388: an Echo with nothing to repeat, or a copied spell the bank can't pay for, costs nothing.
                var plan = Echo.For(S, hero, S.UnitAt(anchor));
                if (plan == null) return Refuse(hero, "nothing-to-echo");
                if (!TurnRules.UsesAbilityCurrency(S) && !Echo.CanPay(S, hero, plan.Value.Ability)) return Refuse(hero, "not-enough-mana"); // GG-T3340: the Echo's own price paid
            }

            Emit(new ActionBeganEvent { ActorId = hero.Id, Label = a.Name });
            if (!slot.IsItem && !a.Echoes) Remember(hero, a, anchor); // what an Echo would copy (GG-T388)
            // §3.1.0: the price leaves the party pool as the action starts; an interrupted cast refunds nothing. Today only a
            // costed spell has one; Momentum (GG-T3340) prices every menu action, paid in whole segments with the partial one
            // drained (GG-T3434).
            int points = S.PayAbilityCurrency(Math.Min(S.SpendableAbilityCurrency, S.SlotPrice(hero, cmd.Slot)));
            if (points > 0)
                Emit(new SpellAbilityCurrencySpentEvent { UnitId = hero.Id, Slot = cmd.Slot, AbilityId = a.Id, Points = points });
            if (!slot.IsItem) PayResource(hero, a); // GG-T3627: a skill's charge, a spell's Life, as the action starts

            if (slot.IsItem)
            {
                slot.Charges--;
                if (slot.FromInventory) Add(S.Results.ItemsConsumed, slot.ItemId, 1);
                Emit(new ItemUsedEvent { UserId = hero.Id, ItemId = slot.ItemId, ChargesLeft = slot.Charges });
                ResolvePicks(hero, a, anchor, picks, item: true);
            }
            else if (a.Kind == AbilityKind.Skill)
            {
                if (a.CooldownTurns > 0 && TurnRules.HeroCooldowns(S)) hero.Cooldowns[a.Id] = a.CooldownTurns;
                ResolvePicks(hero, a, anchor, picks);
            }
            else
            {
                if (a.CastTime > 0f)
                {
                    int ticks = Formulas.SecondsToTicks(Formulas.CastTime(a.CastTime, hero.Effective));
                    var target = TargetUnitAt(anchor, a);
                    var entry = new TimelineEntry
                    {
                        Id = S.NextEntryId++,
                        Kind = TimelineKind.Cast,
                        OwnerId = hero.Id,
                        AbilityId = a.Id,
                        CasterTeam = Team.Hero,
                        TargetUnitId = target?.Id ?? -1,
                        TargetTile = anchor,
                        TotalCastTicks = ticks,
                        RemainingTicks = ticks,
                    };
                    S.Timeline.Add(entry);
                    Emit(new CastQueuedEvent { EntryId = entry.Id, CasterId = hero.Id, AbilityId = a.Id, Ticks = ticks, TargetUnitId = entry.TargetUnitId, TargetTile = anchor });
                }
                else
                {
                    ResolvePicks(hero, a, anchor, picks);
                }
            }
            CheckEnd();
            return true;
        }

        private Unit TargetUnitAt(Coord anchor, AbilityDef a) =>
            TargetResolver.PicksUnit(a) ? S.UnitAt(anchor) : null;

        /// <summary>GG-T2141: a multi-pick resolves on each picked unit in pick order (the units named before the first
        /// resolves, so a knockback never moves a later pick onto someone else; one already down is skipped); every other
        /// mode resolves once at its anchor.</summary>
        private void ResolvePicks(Unit hero, AbilityDef a, Coord anchor, IReadOnlyList<Coord> picks, bool item = false)
        {
            if (picks == null) { ResolveAbility(hero, a, anchor, TargetUnitAt(anchor, a), item); return; }
            var units = new List<Unit>();
            foreach (var c in picks) units.Add(S.UnitAt(c));
            foreach (var u in units)
            {
                if (S.IsOver || !hero.Alive) return;
                if (u != null && u.Alive) ResolveAbility(hero, a, u.Pos, u, item);
            }
        }

        /// <summary>A cast icon reached the trigger (or a Clutch forced it): resolve and remove it.</summary>
        private void ResolveCast(TimelineEntry cast)
        {
            S.Timeline.Remove(cast);
            var caster = S.UnitById(cast.OwnerId);
            var a = C.TryAbility(cast.AbilityId)?.ForCaster(caster?.Def); // GG-T1134
            if (caster == null || !caster.Alive || a == null)
            {
                Emit(new CastCancelledEvent { EntryId = cast.Id, CasterId = cast.OwnerId, AbilityId = cast.AbilityId, Reason = "caster down" });
                return;
            }
            if (cast.IsCharge) { ResolveCharge(caster, a, cast); CheckEnd(); return; }
            Coord anchor = cast.TargetTile;
            var tu = cast.TargetUnitId >= 0 ? S.UnitById(cast.TargetUnitId) : null;
            if (tu != null && tu.Alive) anchor = tu.Pos;
            if (TargetPatterns.IsAuto(a)) anchor = caster.Pos;
            ResolveAbility(caster, a, anchor, tu != null && tu.Alive ? tu : null);
            CheckEnd();
        }

        /// <summary>The dispatcher (§6): per target, cleanse → fire×wet/frozen → steal → damage → blind roll → heal → hasten → buff.</summary>
        private void ResolveAbility(Unit caster, AbilityDef a, Coord anchor, Unit pickedUnit, bool item = false)
        {
            a = a.ForCaster(caster?.Def); // GG-T1134: a ninja move lands in its caster's element, with that element's rider
            // GG-T3627: a spell moves Life, it doesn't make it: what it returns to its own party is capped at what it cost.
            int outerLeft = spellRestoreLeft; Team outerTeam = spellRestoreTeam;
            if (!item && caster != null && LifeRules.CostsLife(a)) { spellRestoreLeft = LifeRules.RestoreCap(LifeRules.LifeCostHp(a, caster)); spellRestoreTeam = caster.Team; }
            try { ResolveAbilityBody(caster, a, anchor, pickedUnit); }
            finally { spellRestoreLeft = outerLeft; spellRestoreTeam = outerTeam; }
        }

        private void ResolveAbilityBody(Unit caster, AbilityDef a, Coord anchor, Unit pickedUnit)
        {
            abilityDepth++; // GG-T3388: the pincers its forced moves close wait until all of it has resolved
            try
            {
                if (ResolveTileReactions(caster, a, anchor)) { } // GG-T371: a hero's tool or element on the traps it covers
                else if (a.Vanishes) ResolveVanish(caster, a); // GG-T861: its smoke goes down first, then it vanishes
                else
                {
                    ResolveAbilityEffects(caster, a, anchor, pickedUnit);
                    RegionAbility(caster, a, anchor); // GG-T359: its region rule effects, once it has resolved
                }
            }
            finally { abilityDepth--; }
            ResolvePlatePushes(); // GG-T3245
        }

        /// <summary>
        /// Smokebomb (GG-T861, GG-T1916, §7; <see cref="SmokeVanish"/>): the ability's rule effects (the smoke cloud) are laid
        /// around the caster's tile, then it vanishes: off the board and untargetable, its turn kept on the timeline, every
        /// foe's charge locked on it re-planned. It reappears on its next turn (<see cref="Reappear"/>). Rooted, it stays in
        /// its smoke.
        /// </summary>
        private void ResolveVanish(Unit caster, AbilityDef a)
        {
            NoteRecover(caster, a);
            var from = caster.Pos;
            Emit(new AbilityResolvedEvent { CasterId = caster.Id, AbilityId = a.Id, Anchor = from, Tiles = { from } });
            RegionAbility(caster, a, from); // the smoke, on the tile it is about to leave and its neighbours
            if (S.IsOver || !caster.Alive) return;
            if (RootsHold(caster, from)) return; // GG-T912: rooted, it can't blink away
            if (SmokeVanish.Landings(S, caster, from).Count == 0) { Callout("blocked", caster.Id); return; }
            caster.Vanished = true;
            caster.OnBoard = false;
            Emit(new VanishedEvent { UnitId = caster.Id, From = from, AbilityId = a.Id });
            ReplanChargesOn(caster, from);
        }

        /// <summary>GG-T1916: a vanished unit's next turn has come (or its wave was cleared): it reappears on a random
        /// <see cref="SmokeVanish.Landings"/> tile (one battle Rng draw; the nearest free tile when none is left), springs what
        /// lies there and resolves any pincer it closes, as Teleport does. <paramref name="quiet"/> only places it (the wave
        /// is over, nothing left to spring or trap).</summary>
        private void Reappear(Unit u, bool quiet = false)
        {
            if (u == null || !u.Vanished) return;
            var from = u.Pos;
            var lands = SmokeVanish.Landings(S, u, from);
            var to = lands.Count > 0 ? lands[S.Rng.Range(0, lands.Count)] : SpawnLanding(from, u.W, u.H) ?? from;
            u.Vanished = false;
            u.OnBoard = true;
            u.Pos = to;
            Emit(new ReappearedEvent { UnitId = u.Id, From = from, To = to });
            Emit(new TeleportedEvent { UnitId = u.Id, From = from, To = to });
            if (quiet) return;
            ShovePickupsUnder(u, from);
            TriggerTrap(u);
            if (u.Alive && u.IsHero) ResolvePincers(Team.Hero, u);
        }

        /// <summary>GG-T1916: every vanished hero reappears (a party window opened, or the wave was cleared).</summary>
        private void ReappearHeroes(bool quiet = false)
        {
            foreach (var u in S.Units.ToArray())
                if (u.Vanished && u.Team == Team.Hero && u.Hp > 0 && !S.IsOver) Reappear(u, quiet);
        }

        /// <summary>GG-T861: every foe's charge locked on <paramref name="gone"/> loses it in the smoke and re-plans onto the
        /// nearest other hero, or, with none, onto <paramref name="left"/> (the smoke).</summary>
        private void ReplanChargesOn(Unit gone, Coord left)
        {
            foreach (var e in S.Timeline)
            {
                if (!SmokeVanish.LockedOn(e, gone)) continue;
                var next = SmokeVanish.Replan(S, e, gone);
                e.TargetUnitId = next?.Id ?? -1;
                e.TargetTile = next?.Pos ?? left;
                Emit(new ChargeReplannedEvent { EntryId = e.Id, CasterId = e.OwnerId, OldTargetId = gone.Id, NewTargetId = e.TargetUnitId, TargetTile = e.TargetTile });
            }
        }

        private void ResolveAbilityEffects(Unit caster, AbilityDef a, Coord anchor, Unit pickedUnit)
        {
            NoteRecover(caster, a);
            if (a.Echoes) { ResolveEcho(caster, a, pickedUnit ?? S.UnitAt(anchor)); return; }
            if (a.Magnetizes > 0) { ResolveMagnetize(caster, a, anchor); return; } // GG-T878: the Tinkerer's Magnetize
            if (a.RedirectsDebuffs) { ResolveRedirect(caster, a, pickedUnit ?? S.UnitAt(anchor)); return; } // GG-T887: the Monk's Redirect Flow
            if (a.Afterimage > 0) { ResolveAfterimage(caster, a, anchor); return; } // GG-T867: the Speedster's Afterimage dash
            if (a.StealsBoon) { ResolveSwipe(caster, a, pickedUnit ?? S.UnitAt(anchor)); return; } // GG-T866: the Thief's Swipe Boon
            if (a.Vaults) { ResolveVault(caster, a, anchor); return; } // GG-T868: the Lancer's Pole Vault
            if (a.IsTeleport)
            {
                // The whole footprint must land on open tiles — never onto a unit, a movable, a block or off the board.
                var from = caster.Pos;
                if (RootsHold(caster, anchor)) return; // GG-T912: rooted, it can't blink away
                if (!FootprintOpen(caster, anchor) || !Relocate(caster, anchor)) { Callout("blocked", caster.Id); return; }
                Emit(new AbilityResolvedEvent { CasterId = caster.Id, AbilityId = a.Id, Anchor = anchor, Tiles = { anchor } });
                Emit(new TeleportedEvent { UnitId = caster.Id, From = from, To = anchor });
                ShovePickupsUnder(caster, from); // a non-hero lands and shoves the pickup aside (GG-T228)
                TriggerTrap(caster);
                if (a.HastenU > 0f && caster.Alive) Hasten(caster, a.HastenU, a.Id, a.TempoTurns); // Fade Step: arrive already ahead (GG-T183)
                if (caster.Alive && caster.IsHero) ResolvePincers(Team.Hero, caster);
                return;
            }

            if (a.Escape)
            {
                Emit(new AbilityResolvedEvent { CasterId = caster.Id, AbilityId = a.Id, Anchor = caster.Pos });
                Callout("escaped");
                S.Phase = BattlePhase.Escaped;
                Emit(new BattleEndedEvent { Victory = false, Escaped = true });
                return;
            }
            if (a.Revives)
            {
                Emit(new AbilityResolvedEvent { CasterId = caster.Id, AbilityId = a.Id, Anchor = caster.Pos });
                Revive(caster, a.BaseHeal);
                return;
            }
            if (a.GrantsAbilityCurrency100s > 0 && !a.PoursAbilityCurrency)
            {
                Emit(new AbilityResolvedEvent { CasterId = caster.Id, AbilityId = a.Id, Anchor = caster.Pos, Targets = { caster.Id } });
                GrantAbilityCurrency100s(a.GrantsAbilityCurrency100s, caster.Id, "item");
                return;
            }

            var targets = TargetResolver.Collect(S, a, caster, anchor);
            var resolved = new AbilityResolvedEvent { CasterId = caster.Id, AbilityId = a.Id, Anchor = anchor };
            resolved.Tiles.AddRange(TileReactions.Area(a, anchor, caster.Pos));
            foreach (var t in targets) resolved.Targets.Add(t.Id);
            Emit(resolved);
            if (targets.Count == 0) { if (a.RuleEffects.Count == 0) Callout("missed", caster.Id); return; } // a board-only ability (GG-T359) misses nobody

            // A beneficial buff on a foe-targeting ability is the caster's own (War Stomp/Battle Cry taunt, Opening Jab
            // empowers the next strike), granted once per cast however many foes are caught (GG-T266).
            bool selfGift = false;
            // The ability's forced moves on one target, after its hit (or after a wall took the hit, GG-T3288).
            void Displace(Unit t, bool friend)
            {
                if (a.Knockback > 0 && t.Alive && !friend) Knockback(caster, t, a.Knockback, a.BaseDamage);
                if (a.Pull > 0 && t.Alive && t != caster) Pull(caster, t, a.Pull);
                // GG-T865: a ranged swap (Shadow Swap) is a blink: once both have landed, the party's pincers are scanned
                // as after a Teleport, so a foe dropped into a pincer line is caught at once.
                if (a.SwapsPlaces && t.Alive && t != caster && caster.Alive && SwapPlaces(caster, t)
                    && !a.AdjacentOnly && TargetPatterns.Of(a).Range > 0 && caster.Alive && caster.IsHero && !S.IsOver) ResolvePincers(Team.Hero, caster, pushed: new List<Unit> { t }, boardWide: true);
            }
            foreach (var t in targets)
            {
                if (S.IsOver) return;
                if (!t.Alive) continue;

                if (a.RemovesDebuffs) RemoveBuffsWhere(t, b => b.Def.Kind == BuffKind.Debuff, "cleansed");
                if (a.RemovesBuff != null) RemoveBuffsWhere(t, b => b.Def.Id == a.RemovesBuff, "cured");
                if (a.Snuffs) Snuff(t, caster); // GG-T3296

                // An ability that both harms and heals harms only foes and mends only friends (GG-T183: Harm into Hope
                // was scorching allies and knitting enemies).
                bool friend = t.Team == caster.Team || (t.IsNeutral && caster.IsHero); // a recruitable is mended, never hurt (GG-T132)
                bool deals = a.BaseDamage > 0 && !(a.BaseHeal > 0 && friend);
                bool payoff = !friend && a.BonusVsBuffs.Exists(t.HasBuff); // GG-T1220: read before this hit thaws or lays a status
                if ((a.ShattersPlate || a.SunderPips > 0) && !friend && PlateGuards(t, StruckSide(t, caster))) // GG-T3230: the struck side's wall only
                {
                    var wall = t.WallOn(StruckSide(t, caster));
                    if (a.ShattersPlate) ShatterPlate(t, wall, caster, a.Id); // GG-T2069: before the hit, so it lands on the body
                    else StripPips(t, wall, caster.Id, a.SunderPips, PlateSource.Sunder, a.Id, false); // then its hit meets what is left
                }
                if (deals && a.DamageType == DamageType.Fire)
                {
                    if (t.HasBuff("frozen")) ForceExpire(t, "frozen");
                    if (t.HasBuff("wet")) { RemoveBuffsWhere(t, b => b.Def.Id == "wet", "steam"); Callout("steam", t.Id); }
                }

                if (a.StealsAbilityCurrency)
                {
                    var cs = caster.Effective;
                    float chance = MathUtil.Clamp01((cs.Luck + 0.5f * cs.Agility) / BattleConfig.StealDivisor);
                    if (!S.Rng.Chance(chance)) Callout("missed", t.Id);
                    else if (!LifeRules.On) { GrantAbilityCurrency100s(1, t.Id, "steal"); Callout("steal", t.Id); }
                    else Callout(DropPickup(t, t.Pos) ? "steal" : "missed", t.Id); // GG-T3652: the foe drops a pickup beside it
                    // Mug = Steal + its BaseDamage physical hit, handled by the damage step below.
                }

                if (deals && t.Alive)
                {
                    bool wet = a.DamageType == DamageType.Lightning && t.HasBuff("wet");
                    int dmg = Formulas.SpellDamage(a, t, wet);
                    if (a.Kind != AbilityKind.Item) dmg = (int)Math.Round(dmg * Formulas.CasterPower(a, caster) * caster.OutgoingDamageMultiplier);
                    if (caster.StrikeScale != 1f && t.Team != caster.Team) dmg = (int)Math.Round(dmg * caster.StrikeScale); // GG-T3788
                    if (a.BonusVsTag != null && t.Def.HasTag(a.BonusVsTag)) dmg = (int)Math.Round(dmg * a.BonusMultiplier);
                    if (payoff) dmg = (int)Math.Round(dmg * a.BonusVsBuffsMultiplier);
                    // Blind cuts the crit chance with the accuracy, as for a blow (GG-T566); same single draw.
                    float spellCrit = Formulas.CritPercent(caster.Effective) / 100f * BattleConfig.SpellCritFraction;
                    spellCrit += RegionBoard.CritTakenBonus(S, caster, t); // GG-T888: a foe in the party's flare light
                    if (caster.IsBlinded) spellCrit *= caster.AccuracyMultiplier;
                    bool crit = dmg > 0 && S.Rng.Chance(spellCrit);
                    if (crit) dmg = (int)Math.Round(dmg * BattleConfig.SpellCritMultiplier);
                    // GG-T3225 (§13.5): skills and spells meet the plate from the caster's side like any blow, one pip per hit.
                    if (PlateAbsorbs(t, caster, ref dmg, a.Hits, a.Id))
                    {
                        // GG-T864: a rending skill (the Ripper's Flay) still lays its plate-chipping debuff on a blow the
                        // plate took; GG-T3287: Shredded chips the same struck wall.
                        var rend = C.TryBuff(a.ApplyBuff);
                        if (rend != null && rend.Kind == BuffKind.Debuff && rend.PlateChip > 0 && t.Alive && S.Rng.Chance(a.ApplyBuffChance <= 0f ? 1f : a.ApplyBuffChance))
                            ApplyBuff(t, rend, rend.Duration, caster.Id);
                        // GG-T3288: the wall takes the blow, not the shove: a pull or swap still moves the foe, and a
                        // knockback meets the wall (Knockback refuses it with "walled" while the struck side stands).
                        Displace(t, friend);
                        continue;
                    }
                    int hpBefore = t.Hp;
                    Damage(t, dmg, caster, crit ? HitKind.Critical : HitKind.Normal, a.DamageType, wet ? "Shock!" : null);
                    SkillWound(caster, a, t, hpBefore); // GG-T2686 (§34.7.1)
                    if (a.AdjacentOnly && a.DamageType == DamageType.Physical) Scorch(caster, t); // GG-T3296: a close skill touches the flames too
                    // GG-T673: a hero's skill striking a foe earns mana (spells don't, so mana never feeds itself).
                    if (dmg > 0 && caster.IsHero && t.Team == Team.Enemy && a.Kind == AbilityKind.Skill && BattleConfig.StrikeCharge > 0)
                        EarnAbilityCurrency(BattleConfig.StrikeCharge, caster.Id, "strike");
                    if (crit && caster.IsHero) EarnAbilityCurrency(BattleConfig.CritCharge, caster.Id, "critical");
                    if (crit && caster.IsHero && caster.IsBlinded) Clutch(caster, ClutchKind.BlindCrit); // GG-T566
                    if (t.Alive && a.DamageType == DamageType.Lightning && S.Rng.Chance(BattleConfig.LightningBlindChance))
                    {
                        var blind = C.TryBuff("blinded");
                        if (blind != null) ApplyBuff(t, blind, blind.Duration);
                    }
                }

                Displace(t, friend);

                // A heal aimed at a foe (Soul Feast, Blood Harvest) is a drain: it mends the caster, never the foe (GG-T183).
                if (a.BaseHeal > 0)
                {
                    var mended = friend ? t : a.Filter == TargetFilter.EnemyOnly ? caster : null;
                    if (mended != null && mended.Alive)
                        Heal(mended, a.Kind == AbilityKind.Item ? a.BaseHeal : Math.Max(1, (int)Math.Round(a.BaseHeal * Formulas.HealPower(caster))), caster);
                }
                if (a.HealMaxLifeShare > 0f && friend && t.Alive) Heal(t, Triggers.FloorScaled(t.MaxHp, a.HealMaxLifeShare), caster);

                if (a.HastenU > 0f && t.Alive) Hasten(t, a.HastenU, a.Id, a.TempoTurns);
                if (a.GroundsFliers && !friend && t.Alive && !t.IsNeutral && t.Def.HasTag(ClassDef.FlyingTag) && C.TryBuff(BattleConfig.GroundedBuffId) is BuffDef down)
                    ApplyBuff(t, down, down.Duration, caster.Id); // GG-T3526
                float push = a.Pushback + (payoff ? a.BonusVsBuffsPushback : 0f);
                if (push > 0f && t.Alive && !friend) Pushback(t, push); // the Pushback keyword (GG-T286)
                if (a.CastStagger > 0f && t.Alive && !friend) JamCast(caster, t, a.CastStagger); // GG-T879: EMP Pulse staggers a tech foe's cast
                if (a.SwapsTurns && t.Alive && !friend) DoCountermarch(t); // GG-T336: the Tactician reorders the foes' turns

                var buff = C.TryBuff(a.ApplyBuff);
                if (buff != null && buff.Kind == BuffKind.Buff && !friend && !FloatSpell.Is(a)) // GG-T872: Float lifts the foe itself
                {
                    if (!selfGift && caster.Alive) { selfGift = true; ApplyBuff(caster, buff, buff.Duration); }
                }
                else if (buff != null && buff.Links) { if (t.Alive && !friend) LinkFoes(caster, t, buff); } // GG-T873: Curse Link binds a pair
                else if (buff != null && t.Alive && S.Rng.Chance(a.ApplyBuffChance <= 0f ? 1f : a.ApplyBuffChance))
                {
                    int dur = buff.Duration;
                    if (buff.Id == "sleep" && t.HasBuff("warm")) dur = (int)Math.Ceiling(dur * BattleConfig.SleepWhenWarmMultiplier);
                    ApplyBuff(t, buff, dur, caster.Id);
                }

                if (a.Tame > 0f && t.Alive && !friend) TryTame(caster, t, a); // the Tame effect (GG-T303), last: it changes sides
            }

            if (a.DrainsAbilityCurrency100s > 0 && targets.Find(t => t.IsHero && t.Team != caster.Team) is Unit drained) DrainAbilityCurrency(caster, a, drained);
            if (a.LifeCost > 0f && !LifeRules.CostsLife(a) && caster.Alive && !S.IsOver) GiveEssence(caster, a); // GG-T3627: a spell paid at cast start
            // GG-T337: Aether Pour (the Sister's since the Aetherist hero was retired, GG-T570) pours aether in — a mana grant riding a heal lands once it has reached someone.
            if (a.PoursAbilityCurrency && !S.IsOver) GrantAbilityCurrency100s(a.GrantsAbilityCurrency100s, caster.Id, "aether");
            if (a.StepBack > 0 && caster.Alive && !S.IsOver) StepAway(caster, a.StepBack);
        }

        /// <summary>GG-T2686 (§34.7.1): a tagged enemy skill's hit that left a hero standing gives it a true wound.</summary>
        private void SkillWound(Unit caster, AbilityDef a, Unit t, int hpBefore)
        {
            if (!SkillWounds.Wounds(S, caster, a, t, hpBefore)) return;
            // GG-T3528: a Ward takes the wound and breaks, so a prepared ward answers a true-wound charge as an interrupt does.
            if (t.Buffs.Exists(b => b.Def.TakesTrueWound))
            {
                RemoveBuffsWhere(t, b => b.Def.TakesTrueWound, "took-wound");
                Callout("ward-breaks", t.Id, ("name", Ref(t)));
                return;
            }
            if (SkillWounds.Take(S, caster, a, t, hpBefore))
                Emit(new TrueWoundEvent { UnitId = t.Id, ById = caster.Id, AbilityId = a.Id });
        }

        /// <summary>GG-T388: note the Active ability a unit just used and where it aimed it, for an Echo to repeat.</summary>
        private void Remember(Unit u, AbilityDef a, Coord anchor)
        {
            if (u == null || a == null) return;
            u.LastAbilityId = a.Id;
            u.LastAnchor = anchor;
            var t = TargetResolver.PicksUnit(a) ? S.UnitAt(anchor) : null;
            u.LastTargetUnitId = t?.Id ?? -1;
        }

        /// <summary>GG-T388: an Echo resolves. It repeats the last Active ability <paramref name="source"/> used, cast by the
        /// echoer from where it stands at the target <see cref="Echo.For"/> chose; a hero echoer pays a copied spell's price from
        /// the party pool (§3.1.0; a foe's charge copies for free); under <see cref="LifeRules"/> any echoer pays its Life. Nothing to repeat is a miss.</summary>
        private void ResolveEcho(Unit caster, AbilityDef a, Unit source)
        {
            var plan = Echo.For(S, caster, source);
            Emit(new AbilityResolvedEvent { CasterId = caster.Id, AbilityId = a.Id, Anchor = source?.Pos ?? caster.Pos, Targets = { source?.Id ?? caster.Id } });
            if (plan == null) { Callout("nothing-to-echo", caster.Id); return; }
            var copy = plan.Value.Ability;
            int points = TurnRules.UsesAbilityCurrency(S) ? 0 : Echo.Price(caster, copy); // GG-T3340: the Echo paid its own Momentum
            if (points > 0)
            {
                if (!Echo.CanPay(S, caster, copy)) { Callout("not-enough-mana", caster.Id); return; }
                int slot = Echo.PayingSlot(S, caster, copy);
                S.SetPartyAbilityCurrency(S.PartyAbilityCurrency - points);
                Emit(new SpellAbilityCurrencySpentEvent { UnitId = caster.Id, Slot = slot, AbilityId = copy.Id, Points = points });
            }
            if (LifeRules.CostsLife(copy)) // GG-T3646: under the Life rules the echoer, hero or foe, pays the copied spell's Life
            {
                if (!LifeRules.CanPayLife(copy, caster)) { Callout("not-enough-mana", caster.Id); return; }
                PayLife(caster, copy); // GG-T3668: the echo's own charge was the price of the copy's recharge
            }
            Callout("echo", caster.Id, ("ability", copy.Name));
            Remember(caster, copy, plan.Value.Anchor);
            var anchor = plan.Value.Anchor;
            ResolveAbility(caster, copy, anchor, TargetResolver.PicksUnit(copy) ? S.UnitAt(anchor) : null);
        }

        /// <summary>GG-T336 (§25.11.2.1): Countermarch. The foe's turn icon and the furthest-off foe's trade their times to
        /// act exactly: the one about to act goes to the back, the straggler steps up. Played back with the existing
        /// Pushback and Haste glides (both icons are on the bar), so each move has its float and its cue.</summary>
        private void DoCountermarch(Unit foe)
        {
            var mine = Countermarch.OnBar(S, foe);
            var theirs = mine == null ? null : Countermarch.Partner(S, foe);
            if (theirs == null) { Callout(mine == null ? "not-on-the-line" : "already-last", foe.Id); return; }
            var other = S.UnitById(theirs.OwnerId);
            int myAt = BattleEngine.TicksUntilAct(S, mine), theirAt = BattleEngine.TicksUntilAct(S, theirs);
            float myFrom = BattleEngine.BarU(S, mine), theirFrom = BattleEngine.BarU(S, theirs);
            Countermarch.SetTicksUntilAct(S, mine, foe, theirAt);
            Countermarch.SetTicksUntilAct(S, theirs, other, myAt);
            Emit(new PushedBackEvent { UnitId = foe.Id, FromU = myFrom, ToU = BattleEngine.BarU(S, mine), StunTicks = mine.StunTicks, Ticks = Math.Max(0, theirAt - myAt) });
            Emit(new HastenedEvent { EntryId = theirs.Id, UnitId = other.Id, FromU = theirFrom, ToU = BattleEngine.BarU(S, theirs) });
            Callout("countermarch", foe.Id);
        }

        /// <summary>GG-T3627 (RESOURCE_REWORK decisions 1, 2, 6): a use empties a skill's charge; a spell's Life cost leaves its
        /// caster as the cast starts (never its last Life: castable only when the cost is under current Life) and an interrupted
        /// cast refunds nothing. A price, not a blow, shown as GiveEssence's is. GG-T3668: a spell pays both, its recharge
        /// and its Life.</summary>
        private void PayResource(Unit caster, AbilityDef a)
        {
            if (caster == null || a == null) return;
            if (LifeRules.Recharges(a)) LifeRules.Spend(caster, a);
            PayLife(caster, a);
        }

        /// <summary>GG-T3627: a spell's Life cost leaves <paramref name="caster"/> (the life-price float); nothing for a skill.</summary>
        private void PayLife(Unit caster, AbilityDef a)
        {
            int cost = LifeRules.LifeCostHp(a, caster);
            if (cost <= 0) return;
            caster.Hp = Math.Max(1, caster.Hp - cost);
            Emit(new DamagedEvent { TargetId = caster.Id, SourceId = -1, Amount = cost, Hit = HitKind.Normal, Type = DamageType.Holy, HpAfter = caster.Hp, NoteId = "life-price" });
        }

        /// <summary>GG-T3722: the points of charge each hero has turned into Life this action (<see cref="BattleConfig.LifeChargeCap"/>).</summary>
        private readonly Dictionary<int, int> lifeCharged = new Dictionary<int, int>();

        /// <summary>GG-T3722: the one place a battle charge becomes Life while the team bar is off: N points heal the hero who earned
        /// them N / <see cref="BattleConfig.PassiveChargeLifeDivisor"/> of max Life, up to <see cref="BattleConfig.LifeChargeCap"/> points
        /// a hero an action. <see cref="Heal"/> keeps a spell's own charges inside its restore cap. Points that mend nothing
        /// (a full hero) are not counted.</summary>
        private void ChargeLife(int points, int heroId, string reason)
        {
            var hero = LifeRules.ChargePaysLife(reason) ? S.UnitById(heroId) : null;
            if (hero == null || !hero.IsHero || !hero.Alive || hero.Hp >= hero.MaxHp) return;
            lifeCharged.TryGetValue(heroId, out int used);
            points = Math.Min(points, (int)BattleConfig.LifeChargeCap - used);
            if (points <= 0) return;
            int before = hero.Hp;
            Heal(hero, LifeRules.PassiveLife(hero, points), hero);
            if (hero.Hp > before) lifeCharged[heroId] = used + points;
        }

        /// <summary>GG-T3627: Life a spell may still return to <see cref="spellRestoreTeam"/> while it resolves; -1 = no spell resolving.</summary>
        private int spellRestoreLeft = -1;
        private Team spellRestoreTeam;

        /// <summary>GG-T333 (§25.11.2.1): the Herald heals with her own essence. Once the heal has landed she pays
        /// <see cref="AbilityDef.LifeCost"/> of her max HP — never her last one, so a gift can't kill her. It is a price,
        /// not a blow: no attacker, no damage triggers, no cast stagger; the -N float and a debuff cue show it.</summary>
        private void GiveEssence(Unit caster, AbilityDef a)
        {
            int cost = Formulas.LifeCostHp(a, caster);
            if (cost <= 0) return;
            caster.Hp -= cost;
            Emit(new DamagedEvent { TargetId = caster.Id, SourceId = -1, Amount = cost, Hit = HitKind.Normal, Type = DamageType.Holy, HpAfter = caster.Hp, NoteId = "life-price" });
        }

        /// <summary>GG-T332 (§14.15): a foe's siphon that touched a hero draws up to <see cref="AbilityDef.DrainsAbilityCurrency100s"/>
        /// hundreds of points out of the party's mana — the Bulwark's aether pack is a portable Still. Under the party pool (§3.1.0) it takes
        /// N x <see cref="BattleConfig.AbilityCurrencyPointsPerCost"/> points from the pool, floored at 0. Spend them first, or interrupt it.
        /// GG-T3654: with the Life rules on it draws <see cref="LifeRules.SiphonLife"/> out of <paramref name="hero"/> into the caster.</summary>
        private void DrainAbilityCurrency(Unit caster, AbilityDef a, Unit hero)
        {
            if (S.IsOver || caster.Team != Team.Enemy) return;
            int n = a.DrainsAbilityCurrency100s;
            if (LifeRules.On) { DrainLife(caster, a, hero, n); return; }
            if (n <= 0 || !GainAbilityCurrency(-n * BattleConfig.AbilityCurrencyPointsPerCost, caster.Id, "siphon", e => e.AbilityCurrency100s = n)) { Callout("no-mana-to-take", caster.Id); return; }
            Callout("siphoned", caster.Id, ("mana", n * BattleConfig.AbilityCurrencyPointsPerCost));
        }

        /// <summary>GG-T3654: the siphon's Life draw. A price, not a blow (no attacker triggers, no Life back for a hit taken), and
        /// never the hero's last Life, so a hero who spent Life on spells first loses less; the foe heals by what it took.</summary>
        private void DrainLife(Unit caster, AbilityDef a, Unit hero, int n)
        {
            if (hero == null || !hero.Alive || !hero.IsHero || !caster.Alive) return;
            int take = Math.Min(LifeRules.SiphonLife(hero, n), hero.Hp - 1);
            if (take <= 0) return;
            hero.Hp -= take;
            Emit(new DamagedEvent { TargetId = hero.Id, SourceId = caster.Id, Amount = take, Hit = HitKind.Normal, Type = a.DamageType, HpAfter = hero.Hp, Note = a.Name });
            Heal(caster, take, caster);
        }

        /// <summary>Movers an ability may shove about: one-tile, living, not a snake segment or remains.</summary>
        private static bool Budges(Unit u) => u.Alive && !u.WontBudge;
        /// <summary>A one-tile mover moving itself (step back, its own half of a swap): Heavy does not stop its own legs (GG-T891).</summary>
        private static bool MovesItself(Unit u) => u.Alive && !u.IsMultiTile && !u.IsSnakeMember && !u.IsRemains;

        /// <summary>Pull (GG-T183): drag <paramref name="t"/> toward the caster a tile at a time onto free ground, stopping beside it.</summary>
        private void Pull(Unit caster, Unit t, int tiles)
        {
            if (HeldFast(t, t.Pos, caster)) return; // GG-T912; GG-T882: a hook can't tear a braced ally loose
            if (!Budges(t)) { Callout(t.IsHeavy ? "too-heavy" : "wont-budge", t.Id); return; }
            for (int i = 0; i < tiles && t.Alive && !S.IsOver; i++)
            {
                if (caster.IsAdjacentTo(t)) return;
                if (!(t.Pos.StepToward(caster.Pos) is Coord dir)) return;
                var next = t.Pos + dir;
                if (TryShoveIntoPit(t, next, caster)) return; // GG-T368: dragged into an open hole
                if (!S.FreeToEnterFor(next, t)) return; // GG-T859: a floater crosses a hole
                if (!StepShoved(t, next, caster)) return;
            }
        }

        /// <summary>Swap (GG-T183): caster and target trade tiles — both one-tile, so the board stays one actor per tile.
        /// GG-T865: a foe is dropped where the caster stood (into a firewall, onto a mine, beside a pit) and both run the
        /// EnterTile hooks; a swap with a foe calls "Swap!". False when it didn't happen (Rooted, Heavy unless Floating).</summary>
        private bool SwapPlaces(Unit caster, Unit t)
        {
            if (HeldFast(t, t.Pos, caster) || RootsHold(caster, caster.Pos)) return false; // GG-T912: neither half of a swap is uprooted (GG-T882: nor a braced target)
            if (!Budges(t) || !MovesItself(caster)) { Callout(t.IsHeavy ? "too-heavy" : "wont-budge", t.Id); return false; }
            Coord a = caster.Pos, b = t.Pos;
            if (!S.WalkableFor(b, caster) || !S.WalkableFor(a, t)) { Callout("wont-budge", t.Id); return false; } // GG-T1250: a swap with a floater over a hole never drops the other on the pit
            caster.Pos = b;
            t.Pos = a;
            Emit(new DisplacedEvent { UnitId = caster.Id, From = a, To = b, ByUnitId = caster.Id });
            Emit(new DisplacedEvent { UnitId = t.Id, From = b, To = a, ByUnitId = caster.Id });
            if (t.Team != caster.Team && !t.IsNeutral) Callout("swap", caster.Id); // GG-T865
            if (t.Team != caster.Team) NoteShove(caster, t); // GG-T865: a region danger that kills it now is a HazardKill
            NotePush(caster, t); // GG-T3388
            TriggerTrap(caster); // heroes spring traps; anyone runs the EnterTile hooks (GG-T368)
            if (t.Alive) TriggerTrap(t);
            return true;
        }

        /// <summary>Step back (GG-T183): the caster backs straight away from the nearest foe onto free, trap-free ground.</summary>
        private void StepAway(Unit u, int tiles)
        {
            if (RootsHold(u, u.Pos)) return; // GG-T912
            if (!MovesItself(u)) return;
            var nearest = S.Nearest(o => o.Alive && o.OnBoard && o.Team != u.Team && !o.IsNeutral, o => o.DistanceTo(u));
            if (nearest == null) return;
            if (!(nearest.Pos.StepToward(u.Pos) is Coord away)) return;
            for (int i = 0; i < tiles && u.Alive && !S.IsOver; i++)
            {
                var next = u.Pos + away;
                if (!S.FreeToEnter(next) || S.TrapAt(next) != null) return;
                var from = u.Pos;
                if (!Relocate(u, next)) return;
                Emit(new DisplacedEvent { UnitId = u.Id, From = from, To = next, ByUnitId = u.Id });
                ShovePickupsUnder(u, from);
                if (u.IsHero) CollectPickup(u); // a hero backing onto a pickup collects it like any entry (GG-T228)
            }
        }

        /// <summary>Revival Charm: the first fallen hero returns on the free tile nearest the user.</summary>
        /// <summary>
        /// Where a Revival Charm would bring the fallen hero back: the free tile (no unit, movable, block or trap)
        /// nearest the user — never the tile it fell on if anyone stands there now. Null = the board is full, and the
        /// charm is refused before it's spent (GG-T97).
        /// </summary>
        private Coord? ReviveSpot(Unit user) => BattleState.NearestTile(user.Pos, S.FreeForItem);

        private void Revive(Unit user, int hp)
        {
            // The caster's own fallen (an enemy echoing a revive raises a foe, never a hero — Echo.For plans on caster.Team).
            // A wild tamed beast stays down (GG-T303); a corpse/remains marker is never "revived".
            var fallen = S.Units.Find(u => u.Team == user.Team && !u.Alive && u.Hp <= 0 && !u.IsWildTamed && !u.IsCorpse && !u.IsRemains && !u.IsEgg && !u.IsSnakeSegment && !u.IsMultiTile);
            if (fallen == null) { Callout("nobody-to-revive"); return; }
            var spot = ReviveSpot(user);
            if (spot == null || !Relocate(fallen, spot.Value)) { Callout("no-room"); return; }
            fallen.OnBoard = true;
            fallen.Hp = Math.Min(fallen.MaxHp, Math.Max(1, hp));
            fallen.LoneLowestHp = fallen.Hp; // GG-T3779
            if (fallen.IsIndependent || fallen.Team == Team.Enemy) EnsureTurnEntry(fallen); // a domesticated monster / a raised foe gets its turn icon back (GG-T303)
            else if (TurnRules.IsHeroIcon(S, fallen)) ScheduleHeroIcons(onlyMissing: true); // GG-T1075: back on the timeline mid-wave
            Emit(new RevivedEvent { UnitId = fallen.Id, At = fallen.Pos, Hp = fallen.Hp });
            CreditPair(user, fallen);
        }

        /// <summary>Hasten/Quicken (§2.7.1): slide a turn icon forward, or rush a cast. A hasted hero also raises the
        /// party's tempo (§2.11, GG-T268), which slows every enemy icon: heroes have no turn icons under the held turn.
        /// GG-T1102 (§2.13.3): under HeroTimeline a hero has its own icon, so the haste rushes that icon alone; party tempo
        /// would count it twice (its icon sooner and every foe slower).</summary>
        private void Hasten(Unit t, float amountU, string source = null, int turns = 0)
        {
            // A tamed ally has its own icon: it is hastened like any icon, not via party tempo (GG-T303); so is a hero
            // under HeroTimeline (GG-T1102).
            if (t.IsCommandable && !TurnRules.IsHeroIcon(S, t))
                AddTempo(source ?? "haste", Math.Max(1, (int)Math.Round(amountU / BattleConfig.HastenUPerTempo)),
                    turns > 0 ? turns : BattleConfig.DefaultTempoTurns);
            var turn = S.TurnEntryOf(t.Id);
            if (turn != null)
            {
                float from = BattleEngine.BarU(S, turn);
                turn.StunTicks = 0;
                RushTurn(turn, t, (int)Math.Round(amountU * BattleConfig.BarLength / BattleConfig.BaseIpPerTick));
                Emit(new HastenedEvent { EntryId = turn.Id, UnitId = t.Id, FromU = from, ToU = BattleEngine.BarU(S, turn) });
                return;
            }
            var cast = S.CastEntryOf(t.Id);
            if (cast != null)
            {
                float from = BattleEngine.BarU(S, cast);
                int ticks = (int)Math.Round(amountU * BattleConfig.BarLength / BattleConfig.BaseIpPerTick);
                cast.RemainingTicks = Math.Max(0, cast.RemainingTicks - ticks);
                Emit(new HastenedEvent { EntryId = cast.Id, UnitId = t.Id, FromU = from, ToU = BattleEngine.BarU(S, cast) });
            }
        }

        /// <summary>GG-T318: a turn icon acts <paramref name="ticks"/> sooner. Recovery is eaten first; the rest moves it
        /// along the bar at its current rate (never past a full load).</summary>
        private void RushTurn(TimelineEntry turn, Unit owner, int ticks)
        {
            int fromRecovery = Math.Min(Math.Max(0, turn.RecoverTicks), Math.Max(0, ticks));
            turn.RecoverTicks -= fromRecovery;
            ticks -= fromRecovery;
            if (ticks > 0) turn.Ip = Math.Min(BattleConfig.BarLength, turn.Ip + ticks * BattleEngine.TurnRatePerTick(S, owner));
        }

        /// <summary>Does the ability pick units and strike each alone?</summary>
        private static bool IsOneUnit(AbilityDef a) =>
            TargetPatterns.Of(a) is TargetPattern p && p.Anchor == PatternAnchor.Unit && p.Shape == PatternShape.Single;

        /// <summary>Enemy charge resolution (§13.4, §14.2): a magic hit on the target, or every hero still on the locked line.</summary>
        private void ResolveCharge(Unit caster, AbilityDef a, TimelineEntry cast)
        {
            // GG-T388: the Mocking Echo's charge turns the targeted hero's own last move on the party.
            if (a.Echoes)
            {
                var src = S.UnitById(cast.TargetUnitId);
                ResolveEcho(caster, a, src != null && src.Alive ? src : null);
                return;
            }
            // Support and area charges (howl, rally, mend, poison cloud) resolve through the shared dispatcher.
            if (a.Filter == TargetFilter.AllyOnly || (cast.ChargeShape != ChargeShape.Line && !IsOneUnit(a)))
            {
                var t = S.UnitById(cast.TargetUnitId);
                var anchor = t != null && t.Alive ? t.Pos : cast.TargetTile;
                if (TargetPatterns.IsAuto(a)) anchor = caster.Pos;
                ResolveAbility(caster, a, anchor, t != null && t.Alive ? t : null);
                return;
            }
            ResolveDirectCharge(caster, a, cast);
            RegionAbility(caster, a, cast.TargetTile); // GG-T359
        }

        private void ResolveDirectCharge(Unit caster, AbilityDef a, TimelineEntry cast)
        {
            if (RagingRush(caster, a, cast)) return; // GG-T897 (§14.18): a raging bull runs its own line
            var victims = new List<Unit>();
            Coord? wall = null;
            if (cast.ChargeShape == ChargeShape.Line && cast.LineTiles != null)
            {
                foreach (var tile in cast.LineTiles)
                {
                    // GG-T934 (§14.23): a wall raised on the line since it was marked (the Machinist's barricade) stops
                    // the charge there; whoever stands beyond it is spared.
                    if (RegionBoard.StopsCharge(S, tile)) { wall = tile; break; }
                    var u = S.UnitAt(tile);
                    // GG-T2573: a prone hero is face down; the charge runs over it, neither hitting it nor stopping.
                    if (u != null && u.IsHero && !u.IsProne && !victims.Contains(u)) victims.Add(u);
                }
            }
            else
            {
                var t = S.UnitById(cast.TargetUnitId);
                if (t != null && t.Alive && !t.IsProne) victims.Add(t);
            }
            var resolved = new AbilityResolvedEvent { CasterId = caster.Id, AbilityId = a.Id, Anchor = cast.TargetTile };
            if (cast.LineTiles != null)
                foreach (var tile in cast.LineTiles) { if (wall == tile) break; resolved.Tiles.Add(tile); }
            foreach (var v in victims) resolved.Targets.Add(v.Id);
            Emit(resolved);
            if (wall.HasValue) BashWall(wall.Value, caster);
            if (victims.Count == 0) { if (!wall.HasValue) Callout("dodged", caster.Id); return; }
            TrampleVictims(caster, a, victims);
        }

        /// <summary>A direct charge's blow on each of <paramref name="victims"/> in turn: a magic roll each (Evasion slips
        /// it, OnDodge answers), the spell's damage, its buff, and the Bulwark's mana siphon when any blow landed.</summary>
        private void TrampleVictims(Unit caster, AbilityDef a, List<Unit> victims)
        {
            Unit landed = null;
            foreach (var v in victims)
            {
                if (!v.Alive) continue;
                caster.AimMultiplier = RegionBoard.ObscuredAim(S, caster, v); // GG-T861: a charge aimed into smoke is Blind
                var roll = Formulas.Magic(caster, v, a.DamageType, S.Rng);
                caster.AimMultiplier = 1f;
                if (roll.Dodged)
                {
                    // Evasion slips a charged spell too (GG-T297); the dodger's OnDodge reactives answer it.
                    Emit(new DodgedEvent { UnitId = v.Id, AttackerId = caster.Id });
                    if (Triggers.Foes(v, caster)) Fire(TriggerOn.OnDodge, v, new TriggerContext { Attacker = caster, Type = a.DamageType });
                    continue;
                }
                int dmg = roll.Damage + (roll.Hit == HitKind.Miss ? 0 : (int)Math.Round(Formulas.SpellDamage(a, v, false) * caster.StrikeScale));
                int hpBefore = v.Hp;
                Damage(v, dmg, caster, roll.Hit, a.DamageType);
                if (roll.Hit != HitKind.Miss) { if (landed == null || (v.IsHero && !landed.IsHero)) landed = v; SkillWound(caster, a, v, hpBefore); } // GG-T2686 (§34.7.1)
                if (roll.Hit == HitKind.Miss && v.Alive && Triggers.Foes(v, caster))
                    Fire(TriggerOn.OnDodge, v, new TriggerContext { Attacker = caster, Type = a.DamageType });
                var buff = C.TryBuff(a.ApplyBuff);
                if (buff != null && v.Alive && roll.Hit != HitKind.Miss) ApplyBuff(v, buff, buff.Duration);
                // GG-T997: a hook (Hook Line) hauls its victim toward the caster like any Pull: Pull() honours Rooted, braced (HeldFast),
                // Heavy ("Too heavy!") and Floating (crosses a hole), so a direct charge no longer just damages.
                if (a.Pull > 0 && v.Alive && v != caster && roll.Hit != HitKind.Miss) Pull(caster, v, a.Pull);
            }
            if (landed != null && a.DrainsAbilityCurrency100s > 0) DrainAbilityCurrency(caster, a, landed); // GG-T332: the Bulwark's siphon
        }

        /// <summary>GG-T934 (§14.23): a line charge runs into the wall at <paramref name="at"/>: "Blocked!", and the wall
        /// takes one hit on its counter (a ModifyTiles +1, so a barricade with Threshold 3 gives after three).</summary>
        private void BashWall(Coord at, Unit caster)
        {
            var m = S.Region.At(at);
            if (m == null) return;
            Callout("blocked-wall", caster.Id);
            var hit = new RuleEffectDef { Kind = RuleEffectKind.ModifyTiles, Area = RuleArea.Tiles, State = m.State, Amount = 1 };
            hit.Tiles.Add(at);
            ModifyTiles(hit, new RuleCtx { Rule = m.Rule, State = m.State, Subject = caster, At = at, Owner = m.OwnerTeam, OwnerId = m.OwnerId, Mark = m });
        }
    }
}
