using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Bot;
using Convergence.Core.Content;

namespace Convergence.Core.Battle
{
    /// <summary>
    /// GG-T59: per-encounter telemetry. Watches one battle's event stream (every command's events, fed through
    /// <see cref="Observe"/>) and builds the single structured summary record the telemetry session appends once
    /// the encounter is over (<see cref="Build"/>) — one JSONL line per encounter: seed, location, level band, each
    /// wave's family and enemy classes, the party's classes/levels/gear score, difficulty tags, outcome, and the
    /// per-wave/per-hero/per-ability tallies. Engine-free and clock-agnostic: the host passes its own real-time
    /// seconds, so the same accumulator runs under the Unity view or a headless soak.
    ///
    /// Damage by ability is attributed from event context, since <see cref="DamagedEvent"/> carries no ability id:
    /// the most recent <see cref="AbilityResolvedEvent"/> (its ability id), <see cref="AttackEvent"/> ("attack" /
    /// "support-attack"), <see cref="TrapTriggeredEvent"/> ("trap:id"), <see cref="BuffTickedEvent"/> ("buff:id")
    /// or <see cref="WeaponShatteredEvent"/> ("shatter") sets the key, and a turn or timeline boundary clears it
    /// (anything left over is "other").
    ///
    /// GG-T3233: plates. When any foe with plate walls takes the board, the record gains <c>plates</c>, one object per
    /// plated foe, and each hero in <c>party</c> gains <c>weaponType</c> (the weapon type in hand at the start); a battle
    /// with no plate writes neither (nulls are not serialized):
    /// <code>
    /// "plates": [{ "unitId": 7, "classId": "ceramicknight00", "platePipsMax": 11, "unyielding": false,
    ///              "stripped": { "strike:Dagger": 3, "shred": 1, "sunder:sundering_blow": 2, "shatter": 5 },
    ///              "clangs": 0, "spill": 14, "actionsToBreak": 4,
    ///              "walls": [{ "side": "Front", "max": 5, "stripped": { "shatter": 5 }, "broken": true, "actionsToBreak": 4, "clangs": 0 },
    ///                        { "side": "Left", "max": 3, "stripped": { "strike:Dagger": 3 }, "broken": true, "actionsToBreak": 1, "clangs": 0 },
    ///                        { "side": "Right", "max": 3, "stripped": {}, "broken": false, "clangs": 0 }],
    ///              "bodyHits": { "Back": 3, "Left": 1 }, "refusedSlides": 2, "knockbacksHeld": 1, "turns": 3 }]
    /// </code>
    /// GG-T3295: per foe, <c>walls</c> lists each wall by its side relative to the foe's facing (Front/Right/Back/Left)
    /// with its max pips, pips stripped by source (the same keys; there is no crack source yet), whether it broke, the party
    /// actions from arrival to its break, and its clangs (from <see cref="PlateHitEvent.Side"/> and
    /// <see cref="PlateBrokenEvent.Side"/>; a shatter counts through its Source Shatter hit). <c>bodyHits</c> counts the
    /// party's landed hits on the body by the relative side they came from (the open side the party used, or a wall's side
    /// once it broke; a breaking strike's spill is not a body hit), its facing tracked through
    /// <see cref="FacingChangedEvent"/> and the striker's tile after the command. <c>refusedSlides</c> counts slides its
    /// walls refused (<see cref="StepBlockedEvent"/> "plate" whose "walled" callout names another mover: a hero drag or a
    /// pushback swap), <c>knockbacksHeld</c> the shoves its wall held (the callout names the foe itself), <c>turns</c> its
    /// facing changes. The knobs these read against: classes.json <c>Plates</c> per side and BattleConfig's PlateFacing
    /// weights (<see cref="BattleConfig.WallThreatTouching"/>, <see cref="BattleConfig.WallThreatNear"/>,
    /// <see cref="BattleConfig.WallThreatTarget"/>).
    /// <c>stripped</c> counts pips knocked off by source (<see cref="PlateHitEvent.Source"/>: <c>strike:&lt;WeaponType&gt;</c>
    /// of the striker's weapon, <c>shred</c>, <c>sunder:&lt;abilityId&gt;</c>, <c>shatter</c>); <c>clangs</c> the blows an
    /// unyielding wall turned for 0; <c>spill</c> the damage that reached the body from strikes left over when a wall broke;
    /// <c>actionsToBreak</c> the party actions (<see cref="BattleResults.ActionsTaken"/>) from its arrival until its last
    /// wall fell, absent if it never broke. Granted abilities (weapon Grants) tally by their id in <c>byAbility</c> like
    /// any other, since a granted slot resolves through the same <see cref="AbilityResolvedEvent"/>. The tuning knobs these
    /// read against: classes.json <c>Plates</c> (pips per wall), weapons' <c>Strikes</c> and <c>Grants</c> (items.json),
    /// sundering_blow's <c>SunderPips</c>, <c>BaseDamage</c> and <c>CooldownTurns</c> (abilities.json), and the shredded
    /// buff's <c>PlateChip</c> (buffs.json).
    ///
    /// GG-T3270 / GG-T3537: supporter passives. When any supporter lends a passive, the record gains <c>passives</c>, one
    /// object per passives.json id (a battle with none writes nothing):
    /// <code>
    /// "passives": { "grant_extra_attack": { "grants": 3, "capped": 1, "extraStrikes": 2, "extraStrikeDamage": 41, "extraStrikePips": 1 },
    ///               "crack_armor": { "grants": 2, "crackPips": 2, "clangs": 1 },
    ///               "purify": { "grants": 1, "cleansed": 2 }, "mark_weakness": { "grants": 1, "bonusDamage": 12.5 },
    ///               "shield_ally": { "grants": 1, "damagePrevented": 9 }, "steady_nerves": { "grants": 1, "wards": 1 } }
    /// </code>
    /// The knobs these read against: each passive's <c>Support.Magnitude</c> (passives.json: Grant Extra Attack's blow
    /// fraction, Cheer!'s accuracy points, Crack Armor's pips, Aura Well's mana) and its lent buff (buffs.json: marked's
    /// <c>IncomingDamageMultiplier</c>, honed's <c>PhysicalDamageDealtBonus</c>, ward's multiplier, steadfast's
    /// <c>Wards</c>); the per-pincer caps <see cref="BattleConfig.PassiveMaxExtraStrikes"/>,
    /// <see cref="BattleConfig.PassiveMaxAccuracy"/> and <see cref="BattleConfig.PassiveMaxSunderPips"/> (a high
    /// <c>capped</c> share means the cap, or a crowd of the same passive, is what binds); and which classes carry it
    /// (classes.json <c>Passives</c>). Per hero class the same lends that did something are in
    /// <see cref="BattleResults.PassiveGrants"/>. <c>tools/telemetry_report.py</c> prints the totals beside those knobs.
    ///
    /// GG-T3274 (epic GG-T3238 decisions 10 and 19): Agile foes. When a pincer, supporter or extra blow is struck at a foe
    /// whose class carries <see cref="ClassDef.AgileTag"/>, the record gains <c>agile</c>, one <see cref="AgileTally"/> per
    /// foe class id (a battle with none writes nothing):
    /// <code>
    /// "agile": { "shade_stalker": { "blows": 9, "pincerDodged": 2, "supportDodged": 1, "extraDodged": 0, "cheerSaved": 1 } }
    /// </code>
    /// <c>blows</c> counts those normally undodgeable blows (<see cref="AttackEvent.IsPincer"/> or
    /// <see cref="AttackEvent.IsSupport"/>), the three <c>*Dodged</c> the ones its Evasion slipped (a
    /// <see cref="DodgedEvent"/> right after the blow; an extra strike counts as extra, not pincer), and <c>cheerSaved</c>
    /// those Cheer! turned into hits (<see cref="AttackEvent.SavedByAccuracy"/>); the same saves also land on the lending
    /// passive's <see cref="PassiveTally.SavedVsAgile"/>. The knobs these read against:
    /// <see cref="BattleConfig.AgilePincerEvasionFactor"/>, the class's AGI/Luck (<see cref="Rules.Formulas.Evasion(Unit)"/>),
    /// Cheer!'s Magnitude and <see cref="BattleConfig.PassiveMaxAccuracy"/>.
    ///
    /// GG-T3408 (epic GG-T3399): weaknesses. <c>elements</c> (absent when the party landed no hit) counts the party's landed
    /// hits by how the foe's multiplier met them, the weak share of them, and the kinds whose weaknesses this battle's first
    /// defeat revealed (GG-T3497). Status ticks are not hits. The combo bonus paid is in <c>stage.result</c> (BalanceLog).
    /// <code>
    /// "elements": { "hits": 40, "weak": 9, "resisted": 4, "immune": 1, "weakShare": 0.23, "reveals": ["slime00"] }
    /// </code>
    /// The knobs these read against: classes.json <c>Resistances</c> and <see cref="BattleConfig.WeakHitCharge"/>.
    /// </summary>
    public sealed class EncounterTelemetry
    {
        /// <summary>The record's outcome when the battle was left before it resolved.</summary>
        public const string Stalled = "stalled";

        private readonly ContentDb db;
        private readonly EncounterRecord record;
        private readonly double startSeconds;
        private readonly Dictionary<int, UnitInfo> units = new Dictionary<int, UnitInfo>();
        private readonly Dictionary<int, HeroTally> heroes = new Dictionary<int, HeroTally>();
        private readonly Dictionary<int, WaveTally> waves = new Dictionary<int, WaveTally>();
        private readonly Dictionary<int, PlateTally> plates = new Dictionary<int, PlateTally>();
        private readonly Dictionary<int, int> plateSince = new Dictionary<int, int>();
        private readonly Dictionary<int, string> weaponTypes = new Dictionary<int, string>();
        private (int unit, int attacker)? spillFrom;
        private readonly Dictionary<int, Coord> facings = new Dictionary<int, Coord>();
        private (int mover, Coord at)? refusal;
        private int currentWave;
        private string context;
        private bool built;
        // GG-T3270: supporter passives. passiveCtx is the passive whose announcement's effects are landing now; extraFrom
        // the Grant Extra Attack lent to each attacker; lentBuffs the buffs a passive put on a unit, still worn.
        private readonly Dictionary<string, PassiveTally> passives = new Dictionary<string, PassiveTally>();
        private readonly Dictionary<int, string> extraFrom = new Dictionary<int, string>();
        // GG-T3536: the Accuracy passive (Cheer!) last lent to each attacker, credited with its saved blows.
        private readonly Dictionary<int, string> accuracyFrom = new Dictionary<int, string>();
        private readonly Dictionary<(int unit, string buff), string> lentBuffs = new Dictionary<(int, string), string>();
        private string passiveCtx;
        private (int attacker, string passive)? extraBlow;
        // GG-T3274: per Agile foe class; agileBlow is the undodgeable blow just struck at one, awaiting its DodgedEvent.
        private readonly Dictionary<string, AgileTally> agile = new Dictionary<string, AgileTally>();
        private (int attacker, int target, AgileBlow kind)? agileBlow;

        // GG-T3408: how the party's hits met weaknesses; knowsKind is what the party knew before the battle.
        private readonly ElementTally elements = new ElementTally();
        private readonly HashSet<string> felled = new HashSet<string>();
        private readonly Func<ClassDef, bool> knowsKind;

        private enum AgileBlow { Pincer, Support, Extra }

        private sealed class UnitInfo { public string ClassId; public Team Team; public bool IsHero; }

        /// <summary><paramref name="knowsKind"/>: does the save already know this kind's weaknesses? Asked at the first defeat
        /// of each kind, before the battle is committed. Null: nothing was known.</summary>
        public EncounterTelemetry(ContentDb db, BattleSetup setup, BattleState state, IEnumerable<BattleEvent> initial,
            IDictionary<string, object> difficultyTags, double nowSeconds, Func<ClassDef, bool> knowsKind = null)
        {
            this.db = db;
            this.knowsKind = knowsKind;
            startSeconds = nowSeconds;
            var stage = state.Stage ?? setup?.Stage;
            record = new EncounterRecord
            {
                Seed = setup?.Seed ?? 0,
                StageId = stage?.Id,
                Location = stage?.Name,
                Theme = stage?.Theme,
                RecommendedLevel = setup?.RecommendedLevel ?? 1,
                StageLevel = stage?.LevelOverride,
                NewGamePlus = setup?.NewGamePlus ?? 0,
                TotalWaves = stage?.Waves.Count ?? 0,
                Difficulty = difficultyTags != null ? new Dictionary<string, object>(difficultyTags) : new Dictionary<string, object>(),
            };

            // The planned waves (what the stage authored/generated); actual spawns are filled in as each wave starts.
            if (stage != null)
            {
                for (int i = 0; i < stage.Waves.Count; i++)
                {
                    var w = stage.Waves[i];
                    var classes = w.Enemies.Select(e => e.Class).ToList();
                    var levels = w.Enemies.Select(e => e.Level).ToList();
                    waves[i] = new WaveTally
                    {
                        Index = i,
                        Group = w.Group,
                        Families = Families(classes),
                        EnemyClasses = classes,
                        EnemyLevels = levels,
                    };
                }
            }

            Remember(state);
            foreach (var u in state.Units.Where(u => u.IsHero))
            {
                heroes[u.Id] = new HeroTally
                {
                    UnitId = u.Id,
                    ClassId = u.Def?.Id,
                    Level = u.Level,
                    GearScore = GearScore(u),
                    MaxHp = u.MaxHp,
                    HpStart = u.Hp,
                };
                weaponTypes[u.Id] = db?.TryItem(u.WeaponId)?.WeaponType;
            }
            NotePlates(state);

            currentWave = state.Wave;
            Wave(currentWave).StartedSeconds = 0;
            Wave(currentWave).Started = true;
            if (initial != null) Tally(initial, state, nowSeconds);
        }

        /// <summary>Folds one applied command's events into the tallies. <paramref name="state"/> is the state after it.</summary>
        public void Observe(IEnumerable<BattleEvent> events, BattleState state, double nowSeconds)
        {
            if (built) return;
            Remember(state);
            NotePlates(state);
            Wave(currentWave).Turns++;
            record.Turns++;
            Tally(events, state, nowSeconds);
        }

        /// <summary>The finished record. <paramref name="outcome"/> null = read it from the battle's phase
        /// (victory / defeat / escaped / retreated, or <see cref="Stalled"/> if it never resolved).</summary>
        public EncounterRecord Build(BattleState state, double nowSeconds, string outcome = null)
        {
            Remember(state);
            built = true;
            double elapsed = Math.Max(0, nowSeconds - startSeconds);
            record.Outcome = outcome ?? OutcomeOf(state);
            record.Waves = waves.Values.OrderBy(w => w.Index).ToList();
            foreach (var w in record.Waves)
                if (w.Started && w.EndedSeconds == null) w.Seconds = Round(elapsed - w.StartedSeconds);
            record.WavesCleared = record.Waves.Count(w => w.Cleared);
            record.WaveReached = state.Wave + 1;
            record.Seconds = Round(elapsed);
            record.Ticks = state.Results?.TicksElapsed ?? 0;
            record.Actions = state.Results?.ActionsTaken ?? 0;
            record.PartyTurns = state.Results?.PartyTurns ?? 0;
            record.Rounds = state.Results?.Rounds ?? 0;
            record.HeroTurns = state.Results?.HeroTurns ?? 0;
            foreach (var h in heroes.Values)
            {
                var u = state.UnitById(h.UnitId);
                h.HpLeft = u != null && u.Alive ? u.Hp : 0;
                if (u != null) h.MaxHp = u.MaxHp;
                h.Alive = u != null && u.Alive;
            }
            record.Party = heroes.Values.OrderBy(h => h.UnitId).ToList();
            if (passives.Count > 0)
            {
                foreach (var p in passives.Values) { p.BonusDamage = Round(p.BonusDamage); p.DamagePrevented = Round(p.DamagePrevented); }
                record.Passives = passives;
            }
            if (agile.Count > 0) record.Agile = agile;
            if (elements.Hits > 0 || elements.Reveals.Count > 0)
            {
                elements.WeakShare = elements.Hits > 0 ? Round(elements.Weak / (double)elements.Hits) : 0f;
                record.Elements = elements;
            }
            if (plates.Count > 0)
            {
                record.Plates = plates.Values.OrderBy(p => p.UnitId).ToList();
                foreach (var h in record.Party) h.WeaponType = weaponTypes.TryGetValue(h.UnitId, out var wt) ? wt : null;
            }
            record.PartyGearScore = Round(record.Party.Sum(h => h.GearScore));
            record.PartyLevelMin = record.Party.Count > 0 ? record.Party.Min(h => h.Level) : 0;
            record.PartyLevelMax = record.Party.Count > 0 ? record.Party.Max(h => h.Level) : 0;
            var enemyLevels = record.Waves.SelectMany(w => w.EnemyLevels).ToList();
            record.LevelBandMin = enemyLevels.Count > 0 ? enemyLevels.Min() : 0;
            record.LevelBandMax = enemyLevels.Count > 0 ? enemyLevels.Max() : 0;
            return record;
        }

        public static string OutcomeOf(BattleState state)
        {
            switch (state.Phase)
            {
                case BattlePhase.Victory: return "victory";
                case BattlePhase.Defeat: return "defeat";
                case BattlePhase.Escaped: return "escaped";
                case BattlePhase.Retreated: return "retreated";
                case BattlePhase.Withdrawn: return "withdrawn";
                default: return Stalled;
            }
        }

        /// <summary>A hero's gear score: <see cref="MetaHeuristics.Score"/> summed over its weapon, armor and equipped items.</summary>
        public float GearScore(Unit u)
        {
            if (db == null || u == null) return 0f;
            float s = MetaHeuristics.Score(db.TryItem(u.WeaponId));
            foreach (var piece in u.Gear.Values) s += MetaHeuristics.Score(db.TryItem(piece?.ItemId));
            return Round(s);
        }

        private BattleState lastState;

        private void Tally(IEnumerable<BattleEvent> events, BattleState state, double nowSeconds)
        {
            lastState = state;
            int heroChain = 0, enemyChain = 0;
            foreach (var e in events)
            {
                switch (e)
                {
                    case TurnStartedEvent _:
                    case TimelineAdvancedEvent _:
                    case PlayerControlEvent _:
                        context = null;
                        spillFrom = null;
                        passiveCtx = null;
                        extraBlow = null;
                        agileBlow = null;
                        break;
                    case SupportActionEvent sa: SupportAction(sa); break;
                    case PincerPhaseEvent _: passiveCtx = null; break;
                    case BuffAppliedEvent ba:
                        if (passiveCtx != null) lentBuffs[(ba.UnitId, ba.BuffId)] = passiveCtx;
                        break;
                    case BuffRemovedEvent br: BuffRemoved(br); break;
                    case AnnounceEvent im when im.Id == "immune":
                        if (WardingPassive(im.UnitId) is string warder) Passive(warder).Wards++;
                        break;
                    case PlateHitEvent ph: PassivePips(ph); PlateHit(ph, state); break;
                    case PlateBrokenEvent pb:
                        if (plates.TryGetValue(pb.UnitId, out var broke))
                        {
                            int taken = (state.Results?.ActionsTaken ?? 0) - (plateSince.TryGetValue(pb.UnitId, out var since) ? since : 0);
                            if (broke.Walls.Find(w => w.Side == pb.Side) is WallTally bw && !bw.Broken) { bw.Broken = true; bw.ActionsToBreak = taken; }
                            if (broke.ActionsToBreak == null && broke.Walls.All(w => w.Broken)) broke.ActionsToBreak = taken;
                        }
                        break;
                    case FacingChangedEvent fc:
                        if (plates.TryGetValue(fc.UnitId, out var turned)) { turned.Turns++; facings[fc.UnitId] = fc.Facing; }
                        break;
                    case StepBlockedEvent sb:
                        refusal = sb.Reason == "plate" ? (sb.UnitId, sb.At) : ((int, Coord)?)null;
                        break;
                    case AnnounceEvent an when an.Id == "walled" && refusal is (int mover, Coord _):
                        if (plates.TryGetValue(an.UnitId, out var walled))
                        {
                            if (an.UnitId == mover) walled.KnockbacksHeld++;
                            else walled.RefusedSlides++;
                        }
                        refusal = null;
                        break;
                    case AbilityResolvedEvent ar: context = ar.AbilityId; break;
                    case AttackEvent at:
                        context = at.IsSupport ? "support-attack" : "attack";
                        extraBlow = null;
                        if (at.IsExtra && extraFrom.TryGetValue(at.AttackerId, out var lent))
                        {
                            Passive(lent).ExtraStrikes++;
                            extraBlow = (at.AttackerId, lent);
                            context = "passive:" + lent;
                        }
                        if (at.SavedByAccuracy && accuracyFrom.TryGetValue(at.AttackerId, out var cheer)) Passive(cheer).SavedBlows++;
                        AgileAttack(at, state);
                        break;
                    case DodgedEvent dg:
                        AgileDodge(dg);
                        break;
                    case TrapTriggeredEvent tt: context = "trap:" + tt.TrapId; break;
                    case BuffTickedEvent bt: context = "buff:" + bt.BuffId; break;
                    case PincerFormedEvent p:
                        if (p.Team == Team.Hero) { record.Pincers.Hero++; heroChain = Math.Max(heroChain, p.ChainIndex + 1); }
                        else if (p.Team == Team.Enemy) { record.Pincers.Enemy++; enemyChain = Math.Max(enemyChain, p.ChainIndex + 1); }
                        Wave(currentWave).Pincers++;
                        break;
                    case DamagedEvent d: PassiveDamage(d); Damage(d); break;
                    case HealedEvent h:
                        if (heroes.TryGetValue(h.TargetId, out var healed)) healed.HealingReceived += h.Amount;
                        if (heroes.TryGetValue(h.SourceId, out var healer)) healer.HealingDone += h.Amount;
                        break;
                    case DiedEvent died:
                        if (heroes.TryGetValue(died.UnitId, out var fallen)) { fallen.Deaths++; record.HeroDeaths++; }
                        else if (died.Team == Team.Enemy) { record.EnemyDeaths++; Wave(currentWave).Kills++; }
                        break;
                    case RevivedEvent rv:
                        if (heroes.TryGetValue(rv.UnitId, out var revived)) revived.Revives++;
                        break;
                    case SpellAbilityCurrencySpentEvent sp: record.AbilityCurrencySpent += sp.Points; break; // §3.1.0: points a cast paid from the pool (a siphon isn't spending)
                    case AbilityCurrencyGainedEvent mg:
                        if (mg.Amount > 0)
                        {
                            record.AbilityCurrencyGained += mg.Amount;
                            if (mg.Kind == AbilityCurrencyGainKind.Earned) record.AbilityCurrencyCharged += mg.Amount;
                        }
                        record.AbilityCurrencyWasted += mg.Wasted;
                        break;
                    case WeaponShatteredEvent ws:
                        context = "shatter";
                        record.WeaponShatters.Add(new WeaponShatter { UnitId = ws.UnitId, ClassId = ClassOf(ws.UnitId), WeaponId = ws.WeaponId, Wave = currentWave });
                        break;
                    case ItemUsedEvent iu:
                        if (iu.ItemId != null) record.ItemsUsed[iu.ItemId] = (record.ItemsUsed.TryGetValue(iu.ItemId, out var n) ? n : 0) + 1;
                        if (heroes.TryGetValue(iu.UserId, out var user)) user.ItemsUsed++;
                        break;
                    case WaveClearedEvent wc:
                        {
                            var w = Wave(wc.Wave);
                            w.Cleared = true;
                            w.EndedSeconds = Round(nowSeconds - startSeconds);
                            w.Seconds = Round(w.EndedSeconds.Value - w.StartedSeconds);
                            w.EndClock = state.Clock;
                        }
                        break;
                    case WaveStartedEvent ws2:
                        {
                            currentWave = ws2.Wave;
                            var w = Wave(ws2.Wave);
                            w.Started = true;
                            w.StartedSeconds = Round(nowSeconds - startSeconds);
                            w.StartClock = state.Clock;
                            var spawned = ws2.Spawned.Select(id => state.UnitById(id)).Where(u => u != null).ToList();
                            if (spawned.Count > 0)
                            {
                                w.EnemyClasses = spawned.Select(u => u.Def?.Id).ToList();
                                w.EnemyLevels = spawned.Select(u => u.Level).ToList();
                                w.Families = Families(w.EnemyClasses);
                            }
                        }
                        break;
                }
            }
            NoteReveals(state);
            if (heroChain > 0) record.Pincers.HeroChains.Add(heroChain);
            if (enemyChain > 0) record.Pincers.EnemyChains.Add(enemyChain);
            record.Pincers.LongestHeroChain = Math.Max(record.Pincers.LongestHeroChain, heroChain);
            record.Pincers.LongestEnemyChain = Math.Max(record.Pincers.LongestEnemyChain, enemyChain);
        }

        /// <summary>GG-T3233: every plated foe on the board gets its tally the first time it is seen, stamped with the party
        /// actions so far.</summary>
        private void NotePlates(BattleState state)
        {
            foreach (var u in state.Units)
            {
                if (u.Walls.Count == 0 || u.IsHero || plates.ContainsKey(u.Id)) continue;
                plates[u.Id] = new PlateTally
                {
                    UnitId = u.Id, ClassId = u.Def?.Id, PlatePipsMax = u.PlatePipsMax, Unyielding = u.Walls.Exists(w => w.Unyielding),
                    Walls = u.Walls.Select(w => new WallTally { Side = w.Side, Max = w.Max }).ToList(),
                };
                plateSince[u.Id] = state.Results?.ActionsTaken ?? 0;
                facings[u.Id] = u.Facing;
            }
        }

        private void PlateHit(PlateHitEvent ph, BattleState state)
        {
            spillFrom = null;
            if (!plates.TryGetValue(ph.UnitId, out var t))
            {
                NotePlates(state);
                if (!plates.TryGetValue(ph.UnitId, out t)) return;
            }
            var wall = t.Walls.Find(w => w.Side == ph.Side);
            if (ph.Amount == 0) { t.Clangs++; if (wall != null) wall.Clangs++; return; }
            Add(t.Stripped, PlateSourceKey(ph), ph.Amount);
            if (wall != null) Add(wall.Stripped, PlateSourceKey(ph), ph.Amount);
            if (ph.Source == PlateSource.Strike && ph.Left == 0 && ph.Strikes > ph.Amount) spillFrom = (ph.UnitId, ph.AttackerId);
        }

        /// <summary>GG-T3233: what took the pips: <c>strike:&lt;WeaponType&gt;</c> of the striker's weapon ("none" without
        /// one), <c>shred</c>, <c>sunder:&lt;abilityId&gt;</c> or <c>shatter</c>.</summary>
        private string PlateSourceKey(PlateHitEvent ph)
        {
            switch (ph.Source)
            {
                case PlateSource.Strike:
                    var type = weaponTypes.TryGetValue(ph.AttackerId, out var wt) ? wt : null;
                    return "strike:" + (type ?? "none");
                case PlateSource.Shred: return "shred";
                case PlateSource.Sunder: return "sunder:" + ph.AbilityId;
                default: return "shatter";
            }
        }

        private void Damage(DamagedEvent d)
        {
            if (spillFrom is (int su, int sa) && d.TargetId == su && d.SourceId == sa)
            {
                if (d.Hit != HitKind.Miss && d.Amount > 0 && plates.TryGetValue(su, out var spilled)) spilled.Spill += d.Amount;
                spillFrom = null;
            }
            else BodyHit(d);
            ElementHit(d);
            if (d.Hit == HitKind.Miss || d.Amount <= 0) return;
            string key = context ?? "other";
            bool byHero = heroes.ContainsKey(d.SourceId);
            bool onHero = heroes.TryGetValue(d.TargetId, out var target);
            var wave = Wave(currentWave);
            if (byHero && !onHero)
            {
                var src = heroes[d.SourceId];
                src.DamageDealt += d.Amount;
                Add(src.DealtByAbility, key, d.Amount);
                Ability(key).Dealt += d.Amount;
                record.DamageDealt += d.Amount;
                wave.DamageDealt += d.Amount;
            }
            if (onHero)
            {
                target.DamageTaken += d.Amount;
                Add(target.TakenByAbility, key, d.Amount);
                Ability(key).Taken += d.Amount;
                record.DamageTaken += d.Amount;
                wave.DamageTaken += d.Amount;
            }
        }

        /// <summary>GG-T3408: a party hit on a foe, by how its element met the foe (an immune foe's 0 still counts).</summary>
        private void ElementHit(DamagedEvent d)
        {
            bool immune = d.Effectiveness == HitEffectiveness.Immune;
            if (d.Hit == HitKind.Miss || (d.Amount <= 0 && !immune) || !heroes.ContainsKey(d.SourceId)) return;
            if (!units.TryGetValue(d.TargetId, out var foe) || foe.Team != Team.Enemy) return;
            if (context != null && context.StartsWith("buff:", StringComparison.Ordinal)) return;
            elements.Hits++;
            if (immune) elements.Immune++;
            else if (d.Effectiveness == HitEffectiveness.Weak) elements.Weak++;
            else if (d.Effectiveness == HitEffectiveness.Resist) elements.Resisted++;
        }

        /// <summary>GG-T3408: the kinds this battle's first defeat of them taught (<see cref="BattleResults.Kills"/>).</summary>
        private void NoteReveals(BattleState state)
        {
            if (state.Results == null) return;
            foreach (var id in state.Results.Kills.Keys)
            {
                if (!felled.Add(id) || !(db?.TryClass(id) is ClassDef d) || d.RevealResistances) continue;
                if (knowsKind == null || !knowsKind(d)) elements.Reveals.Add(id);
            }
        }

        /// <summary>GG-T3295: a party hit that landed on a plated foe's body, by the side of the foe (relative to its facing
        /// then) the striker stands on after the command.</summary>
        private void BodyHit(DamagedEvent d)
        {
            if (d.Hit == HitKind.Miss || d.Amount <= 0 || !heroes.ContainsKey(d.SourceId) || !plates.TryGetValue(d.TargetId, out var t)) return;
            var target = lastState?.UnitById(d.TargetId);
            var src = lastState?.UnitById(d.SourceId);
            if (target == null || src == null || src.Pos == target.Pos) return;
            var facing = facings.TryGetValue(d.TargetId, out var f) ? f : target.Facing;
            var edge = BattleRunner.SideOf(target, src, facing);
            foreach (PlateSide side in Enum.GetValues(typeof(PlateSide)))
                if (ArmorWalls.Edge(facing, side) == edge) { Add(t.BodyHits, side.ToString(), 1); return; }
        }

        // ── GG-T3270: supporter passives (epic GG-T3238 decision 19) ──

        /// <summary>GG-T3274: a pincer, supporter or extra blow struck at an Agile foe: counted on its class, a Cheer! save
        /// credited there and to the lending passive, and remembered for the <see cref="DodgedEvent"/> that may follow.</summary>
        private void AgileAttack(AttackEvent at, BattleState state)
        {
            agileBlow = null;
            if (!at.IsPincer && !at.IsSupport) return;
            var cls = AgileClassOf(at.TargetId, state);
            if (cls == null) return;
            var t = Agile(cls);
            t.Blows++;
            if (at.SavedByAccuracy)
            {
                t.CheerSaved++;
                if (accuracyFrom.TryGetValue(at.AttackerId, out var cheer)) Passive(cheer).SavedVsAgile++;
            }
            agileBlow = (at.AttackerId, at.TargetId, at.IsSupport ? AgileBlow.Support : at.IsExtra ? AgileBlow.Extra : AgileBlow.Pincer);
        }

        private void AgileDodge(DodgedEvent dg)
        {
            if (!(agileBlow is (int attacker, int target, AgileBlow kind)) || attacker != dg.AttackerId || target != dg.UnitId) return;
            agileBlow = null;
            var cls = ClassOf(target);
            if (cls == null || !agile.TryGetValue(cls, out var t)) return;
            if (kind == AgileBlow.Pincer) t.PincerDodged++;
            else if (kind == AgileBlow.Support) t.SupportDodged++;
            else t.ExtraDodged++;
        }

        /// <summary>The class id of <paramref name="unitId"/> when it carries <see cref="ClassDef.AgileTag"/> (the live
        /// unit's class, else the content's), else null.</summary>
        private string AgileClassOf(int unitId, BattleState state)
        {
            var def = state?.UnitById(unitId)?.Def ?? db?.TryClass(ClassOf(unitId));
            return def != null && def.HasTag(ClassDef.AgileTag) ? def.Id : null;
        }

        private AgileTally Agile(string classId)
        {
            if (!agile.TryGetValue(classId, out var t)) agile[classId] = t = new AgileTally();
            return t;
        }

        private PassiveTally Passive(string id)
        {
            if (!passives.TryGetValue(id, out var t)) passives[id] = t = new PassiveTally();
            return t;
        }

        /// <summary>A passive's announcement: one grant (Capped ones also count as capped); its effects follow until the
        /// next announcement, phase or turn. An ExtraStrike grant is remembered per attacker for its extra blows.</summary>
        private void SupportAction(SupportActionEvent sa)
        {
            passiveCtx = sa.PassiveId;
            if (sa.PassiveId == null) return;
            var t = Passive(sa.PassiveId);
            t.Grants++;
            if (sa.Capped) t.Capped++;
            else if (sa.Effect == SupportEffect.ExtraStrike) extraFrom[sa.AttackerId] = sa.PassiveId;
            // GG-T3536: an Accuracy loan, remembered per lent attacker; one already at the cap lent nothing, so it only
            // takes over an attacker no other Cheer! has been lent to.
            if (sa.Effect == SupportEffect.Accuracy)
                foreach (int id in sa.Targets.Count > 0 ? sa.Targets : new List<int> { sa.AttackerId })
                    if (!sa.Capped || !accuracyFrom.ContainsKey(id)) accuracyFrom[id] = sa.PassiveId;
        }

        /// <summary>A plate pip a passive knocked off (<see cref="PlateHitEvent.AbilityId"/> "passive:&lt;id&gt;"): Crack
        /// Armor's Sunder, or an extra strike's one pip; a 0 is an unyielding clang.</summary>
        private void PassivePips(PlateHitEvent ph)
        {
            const string prefix = "passive:";
            if (ph.AbilityId == null || !ph.AbilityId.StartsWith(prefix, StringComparison.Ordinal)) return;
            var t = Passive(ph.AbilityId.Substring(prefix.Length));
            if (ph.Amount == 0) t.Clangs++;
            else if (ph.Source == PlateSource.Sunder) t.CrackPips += ph.Amount;
            else t.ExtraStrikePips += ph.Amount;
        }

        /// <summary>Purify's and Whetstone's cleanses (removed inside their announcement), steadfast lifting a status it wards
        /// ("warded by steadfast"), and a passive-lent buff wearing off.</summary>
        private void BuffRemoved(BuffRemovedEvent br)
        {
            if (passiveCtx != null && (br.Reason == "cleansed" || br.Reason == "honed")) Passive(passiveCtx).Cleansed++;
            const string warded = "warded by ";
            if (br.Reason != null && br.Reason.StartsWith(warded, StringComparison.Ordinal))
            {
                // GG-T3551: a fresh steadfast lifts before its own BuffAppliedEvent, so the lend being announced is the credit.
                if (!lentBuffs.TryGetValue((br.UnitId, br.Reason.Substring(warded.Length)), out var by)) by = passiveCtx;
                if (by != null) Passive(by).Wards++;
            }
            lentBuffs.Remove((br.UnitId, br.BuffId));
        }

        /// <summary>The passive whose lent buff on <paramref name="unitId"/> wards statuses (steadfast), or null.</summary>
        private string WardingPassive(int unitId)
        {
            foreach (var kv in lentBuffs)
                if (kv.Key.unit == unitId && db?.TryBuff(kv.Key.buff)?.Wards is List<string> w && w.Count > 0) return kv.Value;
            return null;
        }

        /// <summary>An extra strike's damage, and the share of a landed blow a passive-lent buff added (marked's
        /// IncomingDamageMultiplier above 1, honed's PhysicalDamageDealtBonus) or took off (ward's below 1).</summary>
        private void PassiveDamage(DamagedEvent d)
        {
            if (d.Hit == HitKind.Miss || d.Amount <= 0) return;
            if (extraBlow is (int ea, string ep) && d.SourceId == ea)
            {
                Passive(ep).ExtraStrikeDamage += d.Amount;
                extraBlow = null;
            }
            if (lentBuffs.Count == 0 || db == null) return;
            foreach (var kv in lentBuffs)
            {
                var def = db.TryBuff(kv.Key.buff);
                if (def == null) continue;
                if (kv.Key.unit == d.TargetId && def.IncomingDamageMultiplier > 0f && def.IncomingDamageMultiplier != 1f)
                {
                    float m = def.IncomingDamageMultiplier;
                    if (m > 1f) Passive(kv.Value).BonusDamage += d.Amount - d.Amount / m;
                    else Passive(kv.Value).DamagePrevented += d.Amount / m - d.Amount;
                }
                if (kv.Key.unit == d.SourceId && d.Type == DamageType.Physical && def.PhysicalDamageDealtBonus > 0f)
                    Passive(kv.Value).BonusDamage += d.Amount - d.Amount / (1f + def.PhysicalDamageDealtBonus);
            }
        }

        private AbilityTally Ability(string key)
        {
            if (!record.ByAbility.TryGetValue(key, out var t)) record.ByAbility[key] = t = new AbilityTally();
            return t;
        }

        private static void Add(Dictionary<string, int> map, string key, int amount) =>
            map[key] = (map.TryGetValue(key, out var n) ? n : 0) + amount;

        private WaveTally Wave(int index)
        {
            if (!waves.TryGetValue(index, out var w)) waves[index] = w = new WaveTally { Index = index };
            return w;
        }

        private void Remember(BattleState state)
        {
            foreach (var u in state.Units)
                if (!units.ContainsKey(u.Id)) units[u.Id] = new UnitInfo { ClassId = u.Def?.Id, Team = u.Team, IsHero = u.IsHero };
        }

        private string ClassOf(int unitId) => units.TryGetValue(unitId, out var i) ? i.ClassId : null;

        private List<string> Families(IEnumerable<string> classIds) =>
            classIds.Select(id => db?.TryClass(id)?.DropTable).Where(f => !string.IsNullOrEmpty(f))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        private static float Round(double v) => (float)Math.Round(v, 2);
    }

    /// <summary>One encounter's telemetry summary (GG-T59) — serialized as-is into the session's JSONL.</summary>
    public sealed class EncounterRecord
    {
        public int Seed;
        public string StageId;
        public string Location;
        public string Theme;
        public int? StageLevel;
        public int RecommendedLevel;
        public int NewGamePlus;
        public int LevelBandMin;
        public int LevelBandMax;
        public Dictionary<string, object> Difficulty = new Dictionary<string, object>();
        /// <summary>victory / defeat / escaped / retreated / stalled.</summary>
        public string Outcome;
        public int TotalWaves;
        public int WavesCleared;
        public int WaveReached;
        /// <summary>Commands observed (one per <see cref="EncounterTelemetry.Observe"/> call), not party turns: see <see cref="PartyTurns"/>.</summary>
        public int Turns;
        /// <summary><see cref="BattleResults.ActionsTaken"/>: every accepted command, Guards included.</summary>
        public int Actions;
        /// <summary>GG-T944: <see cref="BattleResults.PartyTurns"/>, the party turns the battle took in either turn mode.</summary>
        public int PartyTurns;
        /// <summary>GG-T1095: <see cref="BattleResults.Rounds"/>, rounds played; 0 outside UnmovedThisRound.</summary>
        public int Rounds;
        /// <summary>GG-T1111: <see cref="BattleResults.HeroTurns"/>, hero turns taken; 0 outside HeroTimeline.</summary>
        public int HeroTurns;
        public int Ticks;
        public float Seconds;
        public List<WaveTally> Waves = new List<WaveTally>();
        public List<HeroTally> Party = new List<HeroTally>();
        public float PartyGearScore;
        public int PartyLevelMin;
        public int PartyLevelMax;
        public int HeroDeaths;
        public int EnemyDeaths;
        public int DamageDealt;
        public int DamageTaken;
        public Dictionary<string, AbilityTally> ByAbility = new Dictionary<string, AbilityTally>();
        public PincerTally Pincers = new PincerTally();
        /// <summary>Mana points casts paid from the party pool (§3.1.0).</summary>
        public int AbilityCurrencySpent;
        /// <summary>Earned mana points that landed in the pool, after damping.</summary>
        public int AbilityCurrencyCharged;
        /// <summary>Every mana point that landed in the pool (earned and whole grants).</summary>
        public int AbilityCurrencyGained;
        /// <summary>Mana points of gains lost past the pool's capacity.</summary>
        public int AbilityCurrencyWasted;
        public List<WeaponShatter> WeaponShatters = new List<WeaponShatter>();
        public Dictionary<string, int> ItemsUsed = new Dictionary<string, int>();
        /// <summary>GG-T3233: one tally per plated foe; null (not written) when no plated foe took the board.</summary>
        public List<PlateTally> Plates;
        /// <summary>GG-T3270: what each supporter passive did, by passives.json id; null (not written) when none announced.
        /// The knobs these read against: passives.json Magnitude, BattleConfig PassiveMax* caps, classes.json Passives.</summary>
        public Dictionary<string, PassiveTally> Passives;
        /// <summary>GG-T3274: pincer, supporter and extra blows struck at Agile foes, by foe class id; null (not written)
        /// when none was. The knobs these read against: BattleConfig.AgilePincerEvasionFactor, the class's AGI/Luck.</summary>
        public Dictionary<string, AgileTally> Agile;
        /// <summary>GG-T3408: how the party's hits met weaknesses; null (not written) when it landed none.</summary>
        public ElementTally Elements;
    }

    /// <summary>GG-T3408 (epic GG-T3399): the party's landed hits by <see cref="HitEffectiveness"/>, and what the battle revealed.</summary>
    public sealed class ElementTally
    {
        public int Hits;
        public int Weak;
        public int Resisted;
        public int Immune;
        /// <summary><see cref="Weak"/> over <see cref="Hits"/>, 0..1.</summary>
        public float WeakShare;
        /// <summary>Class ids whose weaknesses the battle's first defeat of them revealed.</summary>
        public List<string> Reveals = new List<string>();
    }

    /// <summary>GG-T3274 (epic GG-T3238 decisions 10 and 19): one Agile foe class over the battle.</summary>
    public sealed class AgileTally
    {
        /// <summary>Pincer, supporter and extra blows struck at it (the ones only an Agile foe can dodge).</summary>
        public int Blows;
        /// <summary>Of those, the pincer blows (the attacker's own and its follow-ups) its Evasion slipped.</summary>
        public int PincerDodged;
        /// <summary>Supporter blows it dodged.</summary>
        public int SupportDodged;
        /// <summary>Extra strikes (Grant Extra Attack) it dodged.</summary>
        public int ExtraDodged;
        /// <summary>Blows that hit it only because of a Cheer! loan (<see cref="AttackEvent.SavedByAccuracy"/>).</summary>
        public int CheerSaved;
    }

    /// <summary>GG-T3270 (epic GG-T3238 decision 19): one supporter passive over the battle.</summary>
    public sealed class PassiveTally
    {
        /// <summary>Announcements (every lend, capped ones included).</summary>
        public int Grants;
        /// <summary>Announcements that had nothing to do (at a PassiveMax* cap, nothing to cleanse, no wall...).</summary>
        public int Capped;
        /// <summary>Grant Extra Attack: extra blows struck, their landed damage, and plate pips they knocked off.</summary>
        public int ExtraStrikes;
        public int ExtraStrikeDamage;
        public int ExtraStrikePips;
        /// <summary>Crack Armor: plate pips stripped.</summary>
        public int CrackPips;
        /// <summary>Strips or strikes an unyielding wall turned for 0.</summary>
        public int Clangs;
        /// <summary>Purify / Whetstone: statuses removed.</summary>
        public int Cleansed;
        /// <summary>Damage its lent buffs added (marked on the foe, honed on the attacker).</summary>
        public float BonusDamage;
        /// <summary>Damage its lent buffs took off (ward).</summary>
        public float DamagePrevented;
        /// <summary>Steady Nerves: statuses its steadfast refused or lifted.</summary>
        public int Wards;
        /// <summary>GG-T3536: Cheer!: blows that hit only because of its accuracy loan (the same roll without it missed or
        /// was dodged; <see cref="AttackEvent.SavedByAccuracy"/>).</summary>
        public int SavedBlows;
        /// <summary>GG-T3274: of <see cref="SavedBlows"/>, those struck at an Agile foe (its Evasion band is what the loan
        /// narrowed; see <see cref="EncounterRecord.Agile"/>).</summary>
        public int SavedVsAgile;
    }

    /// <summary>GG-T3233: one plated foe's armor over the battle (see <see cref="EncounterTelemetry"/>'s summary).</summary>
    public sealed class PlateTally
    {
        public int UnitId;
        public string ClassId;
        /// <summary>Pips over every wall at arrival.</summary>
        public int PlatePipsMax;
        /// <summary>Any of its walls is unyielding.</summary>
        public bool Unyielding;
        /// <summary>Pips knocked off by source key.</summary>
        public Dictionary<string, int> Stripped = new Dictionary<string, int>();
        public int Clangs;
        /// <summary>Damage strikes left over carried to the body when a wall broke.</summary>
        public int Spill;
        /// <summary>Party actions from its arrival until its last wall fell; null if it never broke.</summary>
        public int? ActionsToBreak;
        /// <summary>GG-T3295: each wall by its side relative to the foe's facing.</summary>
        public List<WallTally> Walls = new List<WallTally>();
        /// <summary>GG-T3295: the party's landed body hits by the relative side they came from.</summary>
        public Dictionary<string, int> BodyHits = new Dictionary<string, int>();
        /// <summary>GG-T3295: slides its walls refused (a hero drag, a pushback swap).</summary>
        public int RefusedSlides;
        /// <summary>GG-T3295: shoves a standing wall held.</summary>
        public int KnockbacksHeld;
        /// <summary>GG-T3295: facing changes (<see cref="FacingChangedEvent"/>).</summary>
        public int Turns;
    }

    /// <summary>GG-T3295: one wall of a plated foe over the battle.</summary>
    public sealed class WallTally
    {
        public PlateSide Side;
        public int Max;
        /// <summary>Pips knocked off by source key.</summary>
        public Dictionary<string, int> Stripped = new Dictionary<string, int>();
        public bool Broken;
        /// <summary>Party actions from the foe's arrival until this wall broke; null while it stands.</summary>
        public int? ActionsToBreak;
        public int Clangs;
    }

    public sealed class WaveTally
    {
        public int Index;
        public string Group;
        public List<string> Families = new List<string>();
        public List<string> EnemyClasses = new List<string>();
        public List<int> EnemyLevels = new List<int>();
        public bool Started;
        public bool Cleared;
        public int Turns;
        public float StartedSeconds;
        public float? EndedSeconds;
        public float Seconds;
        public long StartClock;
        public long EndClock;
        public int Kills;
        public int Pincers;
        public int DamageDealt;
        public int DamageTaken;
    }

    public sealed class HeroTally
    {
        public int UnitId;
        public string ClassId;
        public int Level;
        public float GearScore;
        public int MaxHp;
        public int HpStart;
        public int HpLeft;
        public bool Alive;
        public int Deaths;
        public int Revives;
        public int DamageDealt;
        public int DamageTaken;
        public int HealingDone;
        public int HealingReceived;
        public int ItemsUsed;
        /// <summary>GG-T3233: the weapon type in hand at the start; set only when the battle had plate.</summary>
        public string WeaponType;
        public Dictionary<string, int> DealtByAbility = new Dictionary<string, int>();
        public Dictionary<string, int> TakenByAbility = new Dictionary<string, int>();
    }

    public sealed class AbilityTally
    {
        /// <summary>Damage heroes dealt with it.</summary>
        public int Dealt;
        /// <summary>Damage heroes took from it.</summary>
        public int Taken;
    }

    public sealed class PincerTally
    {
        public int Hero;
        public int Enemy;
        /// <summary>One entry per command that formed any hero pincer: the chain length it reached.</summary>
        public List<int> HeroChains = new List<int>();
        public List<int> EnemyChains = new List<int>();
        public int LongestHeroChain;
        public int LongestEnemyChain;
    }

    public sealed class WeaponShatter
    {
        public int UnitId;
        public string ClassId;
        public string WeaponId;
        public int Wave;
    }
}
