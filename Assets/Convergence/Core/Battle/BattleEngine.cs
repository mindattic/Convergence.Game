using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Battle
{
    public enum SlotStatus { Ready, Empty, Locked, Unaffordable, OutOfCharges, Cooldown, Silenced, CastCapReached, CannotAct, NoTargets, Acted, TooLittleTime, GearGone, Recharging, NotEnoughLife }

    public sealed class MovePreview
    {
        public Dictionary<int, Coord> Positions = new Dictionary<int, Coord>();
        public List<Coord> StepsTaken = new List<Coord>();
        public List<Pincer> Pincers = new List<Pincer>();
        public bool Blocked;
        /// <summary>The Power Amplifier's tile after the walk (a hero walking into it shoves it), or null (GG-T2423).</summary>
        public Coord? Amplifier;
        /// <summary>A live pincer attacker has a clear line to the amplifier after the walk (<see cref="BattleState.InLineWithAmplifier"/>).</summary>
        public bool Amplified;
    }

    /// <summary>
    /// The battle rules engine. The only way a battle changes is <see cref="Apply"/>: one committed
    /// player command → the action resolves → the clock advances → enemies/casts that arrive act →
    /// control returns to the player. Every consequence is returned as an ordered event list.
    /// Deterministic for a given (content, setup, seed, command sequence).
    /// </summary>
    public static class BattleEngine
    {
        /// <summary>The five armor-piece slots, in the order §24.2's equip screen lists them (GG-T89).</summary>
        public static readonly EquipmentSlot[] ArmorSlots =
        {
            EquipmentSlot.Head, EquipmentSlot.Torso, EquipmentSlot.Legs, EquipmentSlot.Gloves, EquipmentSlot.Boots,
        };

        /// <summary>
        /// GG-T97 strict board mode: any moment two actors share a tile (unit/unit, unit/movable, or anything off the
        /// walkable board) throws <see cref="TileConflictException"/> instead of the release build's last-resort
        /// self-heal. The test suite turns it on for every test (and the bot soak); a shipped game leaves it off.
        /// </summary>
        public static bool StrictTiles;

        public static BattleState Create(ContentDb content, BattleSetup setup, List<BattleEvent> events)
        {
            var r = new BattleRunner(new BattleState
            {
                Content = content,
                Stage = setup.Stage,
                RecommendedLevel = setup.RecommendedLevel,
                NewGamePlus = setup.NewGamePlus,
                Difficulty = setup.Difficulty,
                TurnMode = setup.TurnMode,
                ActionEconomy = setup.ActionEconomy,
                PartySize = setup.Party.Count,
                FoeHp = setup.FoeHp,
                FoeStrike = setup.FoeStrike,
                Rng = new Rng(setup.Seed),
                Seed = setup.Seed,
                Blocks = new HashSet<Coord>(setup.Stage?.Blocks ?? new List<Coord>()),
                Tutorial = setup.Tutorial,
            }, events);
            r.Setup(setup);
            r.EnforceTileInvariant("Setup");
            return r.S;
        }

        /// <summary>GG-T807: runs the shared clock <paramref name="ticks"/> ticks forward with no command, resolving every
        /// arrival on the way exactly as a command's advance does (a test and headless-soak hook; the game never calls it).</summary>
        public static List<BattleEvent> RunClock(BattleState s, int ticks)
        {
            var events = new List<BattleEvent>();
            new BattleRunner(s, events).RunClock(ticks);
            return events;
        }

        public static List<BattleEvent> Apply(BattleState s, BattleCommand cmd)
        {
            var events = new List<BattleEvent>();
            new BattleRunner(s, events).Apply(cmd);
            return events;
        }

        /// <summary>The hero a command acts for (-1 for party-wide commands like Guard).</summary>
        public static int CommandHeroId(BattleCommand cmd) => cmd switch
        {
            MoveCommand m => m.HeroId,
            UseSlotCommand u => u.HeroId,
            TalkCommand t => t.HeroId, // the talking hero acts (spends the turn), so its seat must own it
            _ => -1,
        };

        /// <summary>
        /// GG-LAW-13 ownership: a command that acts for a hero must come from that hero's seat. Party-wide commands
        /// (Guard) are open to every seat. An unknown hero id is left to the rules, which already refuse it.
        /// </summary>
        public static bool IsAuthorized(BattleState s, BattleCommand cmd)
        {
            int heroId = CommandHeroId(cmd);
            if (heroId < 0) return true;
            var h = s.UnitById(heroId);
            return h == null || h.Owner == cmd.Player;
        }

        // ── The Commander's orders (§9.2.2, GG-T1465) ─────────────────────────────────────────────────

        /// <summary>Why <paramref name="cmd"/> can't be issued now, or null when it can: an order orders.json holds, while the
        /// player holds control (<see cref="TurnRules.OrdersAllowed"/>), with a charge left this wave, aimed as its
        /// <see cref="OrderDef.Target"/> says (one living foe on the board, or two different heroes the player commands). The reason is an
        /// id, worded ui:orders/refuse/&lt;id&gt;; "used" is ui:orders/used (GG-T3198).</summary>
        public static string OrderRefusal(BattleState s, OrderCommand cmd)
        {
            var def = s.Content.TryOrder(cmd?.OrderId);
            if (def == null) return "unknown-order";
            if (!TurnRules.OrdersAllowed(s)) return "not-now";
            if (s.OrderCharges <= 0) return "used";
            var t = cmd.Targets;
            switch (def.Target)
            {
                case OrderTarget.None:
                    return t.Count == 0 ? null : "takes-no-target";
                case OrderTarget.Foe:
                    return t.Count == 1 && s.UnitById(t[0]) is Unit foe && foe.Alive && foe.OnBoard && foe.Team == Team.Enemy ? null : "choose-a-foe";
                case OrderTarget.HeroPair:
                    return t.Count == 2 && t[0] != t[1] && OrderHero(s, t[0]) && OrderHero(s, t[1]) ? null : "choose-two-heroes";
                default:
                    return "unknown-order";
            }
        }

        private static bool OrderHero(BattleState s, int id) =>
            s.UnitById(id) is Unit h && h.IsHero && h.Alive && h.OnBoard && !h.IsIndependent;

        /// <summary>Every order the party could issue now with every target it could name (empty with no charge left): the
        /// HUD's lit buttons and targets, and the bot's choices.</summary>
        public static List<OrderCommand> LegalOrders(BattleState s)
        {
            var list = new List<OrderCommand>();
            if (!TurnRules.OrdersAllowed(s) || s.OrderCharges <= 0) return list;
            foreach (var def in s.Content.OrderOrder)
            {
                if (def.Target == OrderTarget.None) list.Add(new OrderCommand { OrderId = def.Id });
                else if (def.Target == OrderTarget.Foe)
                {
                    foreach (var u in s.Units)
                        if (u.Alive && u.OnBoard && u.Team == Team.Enemy) list.Add(new OrderCommand { OrderId = def.Id, Targets = { u.Id } });
                }
                else
                    for (int i = 0; i < s.Units.Count; i++)
                        for (int j = i + 1; j < s.Units.Count; j++)
                            if (OrderHero(s, s.Units[i].Id) && OrderHero(s, s.Units[j].Id))
                                list.Add(new OrderCommand { OrderId = def.Id, Targets = { s.Units[i].Id, s.Units[j].Id } });
            }
            return list;
        }

        public static bool CanMove(BattleState s, int heroId)
        {
            var h = s.UnitById(heroId);
            return s.Phase == BattlePhase.PlayerInput && h != null && TurnRules.MayAct(s, h) // §2.13: the mode decides who
                && ActionFits(s, MinDragSeconds); // GG-T311: no drag starts in a gap too short for one
        }

        // ── Minimum action time (GG-T311, §2.0) ──────────────────────────────────────────────────────
        // Owner: "Heroes go first in the round, but unless they can get in a pincer between the intervals between enemies
        // hitting left they have to sacrifice their turn, and that could lead to several enemy attacks in a row before a
        // window wide enough for the player to act becomes available."

        /// <summary>Clock ticks <paramref name="seconds"/> of action needs (rounded up, at least 1).</summary>
        public static int NeedTicks(float seconds) =>
            System.Math.Max(1, (int)System.Math.Ceiling(seconds * BattleConfig.TicksPerSecond - 0.001f));

        /// <summary>The shortest drag that does anything: pick the hero up and walk one tile.</summary>
        public static float MinDragSeconds => DragSeconds(1);

        /// <summary>The human drag model: <see cref="BattleConfig.DragPickupSeconds"/> + <see cref="BattleConfig.DragSecondsPerTile"/> × tiles.</summary>
        public static float DragSeconds(int tiles) =>
            BattleConfig.DragPickupSeconds + BattleConfig.DragSecondsPerTile * System.Math.Max(1, tiles);

        /// <summary>The least time a command needs from the gap before it may start: a drag the minimum drag, an
        /// Ability/Item/Spell/Talk its use time (<see cref="BattleConfig.HeroActionSeconds"/>); Guard nothing.</summary>
        public static float MinActionSeconds(BattleCommand cmd)
        {
            switch (cmd)
            {
                case MoveCommand _: return MinDragSeconds;
                case UseSlotCommand _:
                case TalkCommand _: return BattleConfig.HeroActionSeconds;
                default: return 0f;
            }
        }

        /// <summary>Does an action of <paramref name="seconds"/> fit in the gap (the time until the next enemy reaches the
        /// left of the bar)? Always, when no enemy icon can arrive.</summary>
        public static bool ActionFits(BattleState s, float seconds)
        {
            if (!(seconds > 0f)) return true;
            int gap = TurnTicks(s);
            return gap < 0 || gap >= NeedTicks(seconds);
        }

        /// <summary>
        /// GG-T311: heroes are left to act but the gap is too short for any of their actions (the cheapest is a minimum
        /// drag or a skill's use time) — the party can only Guard, giving the window up, and the enemy acts.
        /// </summary>
        public static bool TooLittleTime(BattleState s) => TurnRules.TooLittleTime(s); // §2.13 seam

        // ── The party's window (GG-T308, §2.0) ────────────────────────────────────────────────────────

        /// <summary>Living, able heroes (not Immobile) who have not acted yet in this window. Empty = the window is spent.</summary>
        public static List<Unit> HeroesLeftToAct(BattleState s) => TurnRules.HeroesLeftToAct(s); // §2.13 seam

        /// <summary>
        /// Clock ticks a hero command spends from the window: a drag the share of the window it was held (the view plays
        /// the bar at the same rate; a forced drop spends all of it; never under 1 tick), an Ability/Item/Spell/Talk the
        /// fixed <see cref="BattleConfig.HeroActionSeconds"/>. Guard spends the rest of the window instead (0 here).
        /// </summary>
        public static int CommandTicks(BattleState s, BattleCommand cmd) => TurnRules.CommandTicks(s, cmd); // §2.13 seam

        /// <summary>Clock ticks a hold of <paramref name="heldSeconds"/> real seconds stands for (see <see cref="CommandTicks"/>).</summary>
        public static int HoldTicks(BattleState s, float heldSeconds)
        {
            if (!(heldSeconds > 0f)) return 1;
            int turn = TurnTicks(s);
            if (turn < 0) return Formulas.SecondsToTicks(heldSeconds);
            if (IsTimeUp(s, heldSeconds)) return turn;
            float w = TurnWindowSeconds(s);
            int t = (int)System.Math.Floor(heldSeconds / w * turn + 0.0001f);
            return System.Math.Max(1, System.Math.Min(turn, t));
        }

        public static SlotStatus GetSlotStatus(BattleState s, int heroId, int slot)
        {
            var h = s.UnitById(heroId);
            if (h == null || !h.Alive) return SlotStatus.CannotAct;
            if (slot < 0 || slot >= h.Bar.Count) return SlotStatus.Empty;
            if (slot < BattleRunner.MaxSlots && slot >= h.UnlockedSlots) return SlotStatus.Locked;
            if (slot >= BattleRunner.MaxSlots && !h.Bar[slot].IsGranted) return SlotStatus.Empty;
            if (h.Bar[slot].IsEmpty) return SlotStatus.Empty;
            if (!SlotLive(s, h, slot)) return SlotStatus.GearGone; // GG-T3229: its granting piece shattered or broke
            if (h.IsImmobile || h.IsIndependent) return SlotStatus.CannotAct; // a tamed ally acts on its own (GG-T303)
            if (TurnRules.HasActed(s, h)) return SlotStatus.Acted; // GG-T308: one action per hero per window
            if (!ActionFits(s, BattleConfig.HeroActionSeconds)) return SlotStatus.TooLittleTime; // GG-T311
            var sl = h.Bar[slot];
            if (sl.IsItem)
            {
                if (sl.Charges <= 0) return SlotStatus.OutOfCharges;
                if (!s.CanAfford(s.SlotPrice(h, slot))) return SlotStatus.Unaffordable; // GG-T3340: Momentum prices items too
                return SlotStatus.Ready;
            }
            var a = s.Content.TryAbility(sl.AbilityId);
            if (a == null) return SlotStatus.Empty;
            if (a.Kind == AbilityKind.Skill && TurnRules.HeroCooldowns(s) && h.Cooldowns.TryGetValue(a.Id, out var cd) && cd > 0) return SlotStatus.Cooldown;
            if (LifeRules.Recharges(a) && LifeRules.CastsSpent(s, h)) return SlotStatus.OutOfCharges; // GG-T3672: the battle's cast ceiling
            if (LifeRules.Recharges(a) && !LifeRules.Charged(h, a)) return SlotStatus.Recharging; // GG-T3627: battle-time recharge
            if (h.IsSilenced && (a.Kind == AbilityKind.Skill || a.Kind == AbilityKind.Spell)) return SlotStatus.Silenced; // GG-T3723: skills too (RESOURCE_REWORK decision 1)
            // GG-T413: a move that needs something on the board says so up front, so the bar greys it instead of offering a
            // tap the engine then refuses: a revive with nobody fallen, an Encore with no ally move it could copy.
            if (a.Revives && !s.Units.Exists(u => u.IsHero && !u.Alive && u.Hp <= 0 && !u.IsWildTamed)) return SlotStatus.NoTargets;
            if (a.Echoes && !s.Units.Exists(u => u.IsHero && u.Alive && u != h && Echo.For(s, h, u) != null)) return SlotStatus.NoTargets;
            if (a.Kind == AbilityKind.Spell)
            {
                if (!TurnRules.UsesAbilityCurrency(s) && !s.SpellReady(h, slot)) return SlotStatus.Unaffordable; // §3.1.0: its own meter is still charging
                if (LifeRules.CostsLife(a) && !LifeRules.CanPayLife(a, h)) return SlotStatus.NotEnoughLife; // GG-T3627: cost must be under current Life
                if (a.CastTime > 0f && s.HeroCastsInFlight >= BattleConfig.MaxHeroCastsInFlight) return SlotStatus.CastCapReached;
            }
            if (TurnRules.UsesAbilityCurrency(s) && !s.CanAfford(s.SlotPrice(h, slot))) return SlotStatus.Unaffordable; // GG-T3340, whole segments (GG-T3434)
            // GG-T413 for the other conditional moves: a Swipe Boon with no boon to take, a Redirect Flow with no debuff to move,
            // an EMP with no tech foe, a Magnetize with nothing it can pull: greyed, not offered. Only these pay for the scan.
            if (NeedsSomethingOnBoard(a) && (TargetPatterns.IsAuto(a)
                ? TargetResolver.Collect(s, a, h, TargetResolver.AutoAnchor(h)).Count == 0 // GG-T3785: Turn Undead with no undead, the engine's own refusal
                : ValidTargets(s, heroId, slot).Count == 0)) return SlotStatus.NoTargets;
            return SlotStatus.Ready;
        }

        /// <summary>GG-T3627, for the HUD (<c>BattleScreen.SlotCellReady</c>): the slot's skill or spell recharge (0..1, 1 = ready) and
        /// its spell's Life cost (0 for anything else). A slot that is neither reads (1, 0).</summary>
        public static (float Recharge, int LifeCost) SlotResource(BattleState s, int heroId, int slot)
        {
            var h = s.UnitById(heroId);
            if (h == null || slot < 0 || slot >= h.Bar.Count || h.Bar[slot].IsEmpty || h.Bar[slot].IsItem) return (1f, 0);
            var a = s.Content?.TryAbility(h.Bar[slot].AbilityId);
            return (LifeRules.Recharges(a) ? LifeRules.RechargeFraction(h, a) : 1f, LifeRules.LifeCostHp(a, h)); // GG-T3668: a spell has both
        }

        private static bool NeedsSomethingOnBoard(AbilityDef a) =>
            a.StealsBoon || a.RedirectsDebuffs || a.Magnetizes > 0 || !string.IsNullOrEmpty(a.OnlyVsTag);

        // ── The one timeline model (GG-T286, Resonance-style): every icon moves at one linear rate; where it is drawn is
        //    the seconds until it acts. No Zone, no crawl. ──

        /// <summary>IP a turn icon gains per tick right now: <see cref="BattleConfig.BaseIpPerTick"/> × tempo × status × the
        /// difficulty dial (never under 1). GG-T318: Speed is not in it; it sets where the icon re-enters
        /// (<see cref="EntrySeconds"/>). Halting (Frozen) is not applied here — the clock simply skips a halted icon.</summary>
        public static int TurnRatePerTick(BattleState s, Unit u) =>
            System.Math.Max(1, (int)System.Math.Round(BattleConfig.BaseIpPerTick * TimelineScale(s, u) * DialSpeed(s, u)));

        /// <summary>GG-T311: the difficulty dial's enemy pace (1.0 at level 10, on test stages and for anyone not an enemy).</summary>
        private static float DialSpeed(BattleState s, Unit u) =>
            u.Team != Team.Enemy || s.Stage == null || s.Stage.IsTest ? 1f : DifficultyTable.At(s.Difficulty).EnemySpeed;

        /// <summary>
        /// GG-T321 (§22.9): enemy strike and MaxHP grow with the party fielded. On the 4 s timeline every extra hero is
        /// another action per window, so a six-hero party out-acts its foes about 2.4 to 1 where the starting three manage
        /// 1.3. The starting party (<see cref="BattleConfig.PartyScaleBaseHeroes"/>) fights foes as designed; each hero
        /// beyond it adds <see cref="BattleConfig.EnemyScalePerExtraHero"/>. Test stages and hand-built setups are unscaled.
        /// </summary>
        public static float PartyScale(BattleState s) =>
            s.Stage == null || s.Stage.IsTest ? 1f
                : 1f + BattleConfig.EnemyScalePerExtraHero * System.Math.Max(0, s.PartySize - BattleConfig.PartyScaleBaseHeroes);

        /// <summary>GG-T3788: the authored scale on foe MaxHP at spawn: the stage's times the chapter's. Test stages are unscaled.</summary>
        public static float FoeHpScale(BattleState s) => s.Stage == null || s.Stage.IsTest ? 1f : s.Stage.FoeHp * s.FoeHp;

        /// <summary>GG-T3788: the authored scale on a foe's offence (<see cref="Unit.StrikeScale"/>): the stage's times the chapter's. Test stages are unscaled.</summary>
        public static float FoeStrikeScale(BattleState s) => s.Stage == null || s.Stage.IsTest ? 1f : s.Stage.FoeStrike * s.FoeStrike;

        /// <summary>GG-T318: the difficulty row whose spacing columns apply. Test stages and hand-built setups use the
        /// neutral row (no spacing, no jitter), so their timing stays exact.</summary>
        public static DifficultyRow SpacingRow(BattleState s) =>
            s.Stage == null || s.Stage.IsTest ? DifficultyTable.At(DifficultyTable.Neutral) : DifficultyTable.At(s.Difficulty);

        /// <summary>
        /// GG-T318 (§2.1): seconds from re-entering the bar to acting, at base pace. It is set by Speed against the average
        /// Speed for the unit's level: <c>EntryBase × (ReferenceSpeed / Speed)^EntrySpeedExponent</c>, clamped to
        /// EntryMin..EntryMax. An average foe enters <see cref="BattleConfig.EntryBaseSeconds"/> (4 s) out, and a faster one
        /// further left.
        /// </summary>
        public static float EntrySeconds(Unit u)
        {
            float speed = System.Math.Max(1f, u.Effective.Speed);
            // GG-T807: a commanded hero's icon (HeroTimeline only; no other mode gives one an icon) is judged against heroes.
            float reference = u.IsCommandable ? Formulas.ReferenceHeroSpeed(u.Level) : Formulas.ReferenceEnemySpeed(u.Level);
            float secs = BattleConfig.EntryBaseSeconds * (float)System.Math.Pow(reference / speed, BattleConfig.EntrySpeedExponent);
            return System.Math.Max(BattleConfig.EntryMinSeconds, System.Math.Min(BattleConfig.EntryMaxSeconds, secs));
        }

        /// <summary>The IP a turn icon re-enters the bar at: <see cref="EntrySeconds"/> short of a full load, at base pace.</summary>
        public static int EntryIp(Unit u) =>
            System.Math.Max(0, BattleConfig.BarLength - (int)System.Math.Round(EntrySeconds(u) * BattleConfig.TicksPerSecond * BattleConfig.BaseIpPerTick));

        /// <summary>
        /// Clock ticks until this icon acts (a turn reaches the end of its load, a cast lands) at today's rates. Recovery
        /// and stun are included; no future pushback, haste or buff change is assumed. -1 when it never will: its owner is
        /// gone, or (unless <paramref name="ignoreHalt"/>) halted by Frozen.
        /// </summary>
        public static int TicksUntilAct(BattleState s, TimelineEntry e, bool ignoreHalt = false)
        {
            if (e.Kind == TimelineKind.Hazard) return System.Math.Max(0, e.RemainingTicks); // a rule event has no owner (GG-T359)
            var u = s.UnitById(e.OwnerId);
            if (u == null || !u.Alive) return -1;
            if (!ignoreHalt && u.IsTimelineHalted) return -1;
            if (e.Kind == TimelineKind.Cast) return System.Math.Max(0, e.RemainingTicks);
            int left = System.Math.Max(0, BattleConfig.BarLength - e.Ip);
            int rate = TurnRatePerTick(s, u);
            return System.Math.Max(0, e.RecoverTicks) + System.Math.Max(0, e.StunTicks) + (left + rate - 1) / rate;
        }

        /// <summary>GG-T318: is this turn icon off the bar, recovering after its last action?</summary>
        public static bool InRecovery(TimelineEntry e) => e.Kind == TimelineKind.Turn && e.RecoverTicks > 0;

        /// <summary>GG-T319: recovery ticks left <paramref name="ticks"/> from now (a Frozen owner's recovery holds).</summary>
        public static int RecoverTicksAfter(BattleState s, TimelineEntry e, int ticks)
        {
            if (e.Kind != TimelineKind.Turn || e.RecoverTicks <= 0) return 0;
            var u = s.UnitById(e.OwnerId);
            if (u == null || !u.Alive || u.IsTimelineHalted) return e.RecoverTicks;
            return System.Math.Max(0, e.RecoverTicks - System.Math.Max(0, ticks));
        }

        /// <summary>GG-T319: where on the bar a recovering icon will re-enter (u of its entry: stun and the trip from its Ip,
        /// recovery excluded). For an icon already on the bar this is just <see cref="BarU"/>.</summary>
        public static float EntryBarU(BattleState s, TimelineEntry e)
        {
            int t = TicksUntilAct(s, e, ignoreHalt: true);
            return t < 0 ? 1f : UForTicks(System.Math.Max(0, t - System.Math.Max(0, e.Kind == TimelineKind.Turn ? e.RecoverTicks : 0)));
        }

        /// <summary>Seconds until this icon (turn or cast) acts at today's rates; +∞ when it never will (gone/Frozen).</summary>
        public static float SecondsUntilAct(BattleState s, TimelineEntry e)
        {
            int t = TicksUntilAct(s, e);
            return t < 0 ? float.PositiveInfinity : t / (float)BattleConfig.TicksPerSecond;
        }

        /// <summary>
        /// Where the icon sits on the drawn bar: clamp01(secondsUntilAct / <see cref="BattleConfig.BarSeconds"/>). 0 = the
        /// LEFT edge (acting now); a cast is born at castSeconds / BarSeconds. A Frozen icon holds where it was; a gone one
        /// sits at the right end.
        /// </summary>
        public static float BarU(BattleState s, TimelineEntry e) => UForTicks(TicksUntilAct(s, e, ignoreHalt: true));

        private static float UForTicks(int ticks) =>
            ticks < 0 ? 1f : System.Math.Max(0f, System.Math.Min(1f, ticks / (BattleConfig.TicksPerSecond * BattleConfig.BarSeconds)));

        /// <summary>Clock ticks until this unit's turn icon acts (see <see cref="TicksUntilAct"/>); -1 with no icon or Frozen.</summary>
        public static int TicksUntilTurn(BattleState s, int unitId)
        {
            var e = s.TurnEntryOf(unitId);
            return e == null ? -1 : TicksUntilAct(s, e);
        }

        /// <summary>Enemy turn-icon rate factor from the party's net tempo (GG-T268, §2.11): TempoStep^−net, clamped.</summary>
        public static float EnemyTempoMultiplier(BattleState s)
        {
            // GG-T311: the party's rally (forced Guards in a row) slows foes a further tempo step each, outside the tempo
            // clamp, so even a lock at the slowest tempo still opens.
            float rally = s.Rally > 0 ? (float)System.Math.Pow(BattleConfig.TempoStep, -s.Rally) : 1f;
            int net = s.NetTempo;
            if (net == 0) return rally;
            float m = (float)System.Math.Pow(BattleConfig.TempoStep, -net);
            return rally * System.Math.Max(BattleConfig.TempoMinMultiplier, System.Math.Min(BattleConfig.TempoMaxMultiplier, m));
        }

        /// <summary>A unit's turn-icon rate factor: its own buffs, times the party tempo for anyone not on the hero team.</summary>
        public static float TimelineScale(BattleState s, Unit u) =>
            u.TimelineSpeedMultiplier * (u.IsHero ? 1f : EnemyTempoMultiplier(s));

        /// <summary>
        /// Player turns until this enemy acts (Terra Battle-style countdown badge). 0 = it acts at the end of your next
        /// turn. GG-T188 (§2.0): every turn ends at the next enemy arrival, so this counts the distinct arrival ticks of
        /// the other enemies that land before this one's. GG-T318: after acting, each one recovers, then re-enters at its
        /// entry. The estimate uses base recovery and no spacing.
        /// </summary>
        public static int ActionsUntilTurn(BattleState s, int unitId)
        {
            return ActionsUntilTicks(s, unitId, TicksUntilTurn(s, unitId));
        }

        /// <summary>GG-T918: like <see cref="ActionsUntilTurn"/> for the unit's pending cast landing (-1 with no cast or Frozen).</summary>
        public static int ActionsUntilCast(BattleState s, int unitId)
        {
            var c = s.CastEntryOf(unitId);
            return c == null ? -1 : ActionsUntilTicks(s, unitId, TicksUntilAct(s, c));
        }

        private static int ActionsUntilTicks(BattleState s, int unitId, int t)
        {
            if (t < 0) return -1;
            var earlier = new HashSet<int>();
            foreach (var e in s.Timeline)
            {
                if (e.Kind != TimelineKind.Turn || e.OwnerId == unitId) continue;
                var o = s.UnitById(e.OwnerId);
                int first = TicksUntilAct(s, e);
                if (o == null || first < 0) continue;
                if (o.IsIndependent) continue; // GG-T1241: RunAllyTurn never ends the party's turn
                int rate = TurnRatePerTick(s, o);
                int lap = System.Math.Max(1, NeedTicks(BattleConfig.RecoverBaseSeconds) + (BattleConfig.BarLength - EntryIp(o) + rate - 1) / rate);
                for (int tick = first; tick < t; tick += lap) if (tick >= 1) earlier.Add(tick);
            }
            return earlier.Count;
        }

        // ── The held turn (GG-T188, §2.0) ─────────────────────────────────────────────────────────────

        /// <summary>
        /// What is left of the party's window in clock ticks: until the next enemy turn icon reaches the left edge (no
        /// pushback/hasten assumed). Each hero action spends some of it and a Pushback or Slow lengthens it (GG-T308). -1 when no enemy icon can arrive (none left, or every one halted) — the hold then has no limit.
        /// </summary>
        public static int TurnTicks(BattleState s) => TurnRules.TurnTicks(s); // §2.13 seam

        /// <summary>Real seconds a held hero has before the forced drop: the gap's ticks at TicksPerSecond (GG-T311: no
        /// floor — a gap too short to drag in can't start a drag at all). -1 = unlimited (no enemy icon can arrive).</summary>
        public static float TurnWindowSeconds(BattleState s)
        {
            int t = TurnTicks(s);
            if (t < 0) return -1f;
            return t / (float)BattleConfig.TicksPerSecond;
        }

        /// <summary>
        /// Guard bank (GG-T189, §2.5): the mana charge a Guard pressed after <paramref name="heldSeconds"/> of the turn
        /// earns — the turn's window minus the time already used, at <see cref="BattleConfig.ForfeitTurnForAbilityCurrencyChargePerSecond"/>,
        /// capped at <see cref="BattleConfig.ForfeitTurnForAbilityCurrencyMaxCharge"/>. With no enemy icon able to arrive the turn is the fixed
        /// <see cref="BattleConfig.ActionTicks"/> it would spend.
        /// </summary>
        public static int ForfeitTurnForAbilityCurrencyCharge(BattleState s, float heldSeconds = 0f) => TurnRules.ForfeitTurnForAbilityCurrencyCharge(s, heldSeconds); // §2.13 seam

        /// <summary>Fullness damping (§3.1.0, GG-T247): earned mana is scaled down by how full the party pool is.</summary>
        public static float ChargeDamping(BattleState s) =>
            1f - BattleConfig.ChargeFullnessDamping * (s.PartyAbilityCurrency / (float)s.PartyAbilityCurrencyCapacity);

        /// <summary>An earned charge after fullness damping; a positive amount never rounds to nothing.</summary>
        public static int DampedCharge(BattleState s, int amount) =>
            amount <= 0 ? 0 : System.Math.Max(1, (int)System.Math.Round(amount * ChargeDamping(s)));

        /// <summary>
        /// A mana gain (§3.1.0, GG-LAW-6): <paramref name="points"/> go into the party pool, capped at
        /// <see cref="BattleConfig.PartyAbilityCurrencyCapacity"/> (a negative amount is a siphon, floored at 0). Callers damp earned
        /// gains first (<see cref="DampedCharge"/>). Returns the change, or null when the pool didn't move. No RNG.
        /// </summary>
        public static AbilityCurrencyGainedEvent GainAbilityCurrency(BattleState s, int points, string reason, int sourceId = -1)
        {
            if (points == 0) return null;
            int before = s.PartyAbilityCurrency;
            s.SetPartyAbilityCurrency(before + points);
            int after = s.PartyAbilityCurrency;
            if (after == before) return null;
            var e = new AbilityCurrencyGainedEvent
            {
                SourceId = sourceId, Amount = after - before, Reason = reason, Kind = points < 0 ? AbilityCurrencyGainKind.Siphon : AbilityCurrencyGainKind.Grant,
                Before = before, After = after, Capacity = s.PartyAbilityCurrencyCapacity, Wasted = points > 0 ? points - (after - before) : 0,
            };
            return e;
        }

        /// <summary>The conversion maths alone: <paramref name="secondsLeft"/> of unused turn → mana charge (0..ForfeitTurnForAbilityCurrencyMaxCharge).</summary>
        public static int ForfeitTurnForAbilityCurrencyChargeFor(float secondsLeft)
        {
            if (!(secondsLeft > 0f)) return 0;
            double raw = System.Math.Round(secondsLeft * (double)BattleConfig.ForfeitTurnForAbilityCurrencyChargePerSecond);
            return (int)System.Math.Min(BattleConfig.ForfeitTurnForAbilityCurrencyMaxCharge, raw);
        }

        /// <summary>Did a hold of <paramref name="heldSeconds"/> run out the turn (a forced drop)?</summary>
        public static bool IsTimeUp(BattleState s, float heldSeconds)
        {
            if (heldSeconds <= 0f) return false;
            float w = TurnWindowSeconds(s);
            return w > 0f && heldSeconds >= w - 0.001f;
        }

        /// <summary>How many tiles a drag by the human model (<see cref="DragSeconds"/>, plus <paramref name="thinkSeconds"/>
        /// of hesitation while held) covers before the window runs out; int.MaxValue when unlimited, 0 when not even one.</summary>
        public static int MaxDragSteps(BattleState s, float thinkSeconds = 0f)
        {
            float w = TurnWindowSeconds(s);
            if (w < 0f) return int.MaxValue;
            float left = w - BattleConfig.DragPickupSeconds - System.Math.Max(0f, thinkSeconds);
            if (left <= 0f || BattleConfig.DragSecondsPerTile <= 0f) return left > 0f ? int.MaxValue : 0;
            return System.Math.Max(0, (int)System.Math.Floor(left / BattleConfig.DragSecondsPerTile + 0.0001f));
        }

        /// <summary>
        /// Where every timeline icon would sit on the bar (<see cref="BarU"/>, 0 = left/acting) <paramref name="ticks"/>
        /// into the held turn, by entry id, for the view to run the bar in real time while a hero is held. Icons stop at
        /// the left edge; a Frozen icon holds; nothing resolves (the hold always ends at or before the first arrival).
        /// </summary>
        public static Dictionary<int, float> TimelineUAfter(BattleState s, int ticks)
        {
            var at = new Dictionary<int, float>();
            foreach (var e in s.Timeline)
            {
                var o = s.UnitById(e.OwnerId);
                int left = TicksUntilAct(s, e, ignoreHalt: true);
                if (left >= 0 && (o == null || !o.IsTimelineHalted)) left = System.Math.Max(0, left - System.Math.Max(0, ticks));
                at[e.Id] = UForTicks(left);
            }
            return at;
        }

        /// <summary>Writes every hero's end-of-battle gear state (weapon/armor durability, final weapon, bar weapons)
        /// into <see cref="BattleState.Results"/> for the meta layer to commit. Victory does this as the battle ends;
        /// the Crucible (§22.10) also calls it after a wipe or retreat, since it keeps that battle's wear too.</summary>
        public static void SnapshotGear(BattleState s)
        {
            foreach (var h in s.Units)
            {
                if (!h.IsHero) continue;
                s.Results.WeaponDurability[h.Def.Id] = h.WeaponId != null ? h.WeaponDurability : -1;
                var armorDur = new Dictionary<EquipmentSlot, int>();
                foreach (var slot in ArmorSlots) armorDur[slot] = h.Gear.TryGetValue(slot, out var piece) ? piece.Durability : -1;
                s.Results.ArmorDurability[h.Def.Id] = armorDur;
            }
        }

        /// <summary>Snake members are armored (immune) while a later chain member lives (§14.2).</summary>
        public static bool IsArmored(BattleState s, Unit u)
        {
            if (!u.IsSnakeMember) return false;
            foreach (var o in s.Units)
                if (o.Alive && o.SnakeHeadId == u.SnakeHeadId && o.SnakeIndex > u.SnakeIndex) return true;
            return false;
        }

        /// <summary>The ability behind an id as events report it: a content ability, or "item:&lt;id&gt;" for a consumable's synthesized effect.</summary>
        public static AbilityDef ResolveAbilityId(ContentDb c, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id.StartsWith("item:")) return BattleRunner.ItemAbility(c, c.TryItem(id.Substring(5)));
            return c.TryAbility(id);
        }

        /// <summary>GG-T3229: a bar slot is always live; a gear move is live while one of the pieces that grant it is still
        /// held and intact (a shattered weapon or broken armor takes its move for the rest of the battle).</summary>
        public static bool SlotLive(BattleState s, Unit hero, int slot)
        {
            if (hero == null || slot < 0 || slot >= hero.Bar.Count) return false;
            var sl = hero.Bar[slot];
            if (!sl.IsGranted) return true;
            foreach (var id in sl.GrantedBy)
                if (Holds(hero, s.Content?.TryItem(id))) return true;
            return false;
        }

        /// <summary>GG-T3229: is <paramref name="item"/> on <paramref name="hero"/> and intact: the weapon in hand, a worn armor
        /// piece (a broken one leaves <see cref="Unit.Gear"/>), or jewelry (which never breaks).</summary>
        public static bool Holds(Unit hero, ItemDef item)
        {
            if (hero == null || item == null) return false;
            if (item.Slot == EquipmentSlot.Weapon) return hero.WeaponId == item.Id;
            if (System.Array.IndexOf(ArmorSlots, item.Slot) >= 0)
            {
                foreach (var piece in hero.Gear.Values) if (piece?.ItemId == item.Id) return true;
                return false;
            }
            return item.Slot != EquipmentSlot.None;
        }

        /// <summary>The ability a slot will fire (items resolve to their on-use ability or a synthesized heal/damage).</summary>
        public static AbilityDef SlotAbility(BattleState s, Unit hero, int slot)
        {
            if (slot < 0 || slot >= hero.Bar.Count) return null;
            return BattleRunner.AbilityForSlot(s.Content, hero.Bar[slot], hero);
        }

        /// <summary>All legal anchor tiles for a slot (empty list for Auto abilities — they need no pick).</summary>
        public static List<Coord> ValidTargets(BattleState s, int heroId, int slot)
        {
            var list = new List<Coord>();
            var h = s.UnitById(heroId);
            if (h == null) return list;
            var a = SlotAbility(s, h, slot);
            if (a == null || TargetPatterns.IsAuto(a)) return list;
            for (int y = 0; y < BattleConfig.Rows; y++)
                for (int x = 0; x < BattleConfig.Cols; x++)
                {
                    var c = new Coord(x, y);
                    if (TargetResolver.IsValidPick(s, a, h, c)) list.Add(c);
                }
            return list;
        }

        /// <summary>Applies only the movement of a drag to a copy of the state (no time, no damage) for the live ghost preview.</summary>
        public static MovePreview PreviewMove(BattleState s, int heroId, List<Coord> path)
        {
            var copy = s.CloneForMovePreview();
            var r = new BattleRunner(copy, new List<BattleEvent>()) { PreviewOnly = true };
            var preview = new MovePreview();
            var hero = copy.UnitById(heroId);
            if (hero == null) return preview;
            preview.Blocked = !r.WalkPath(hero, path, preview.StepsTaken);
            foreach (var u in copy.Units) if (u.Alive) preview.Positions[u.Id] = u.Pos;
            preview.Pincers = PincerDetector.Detect(copy, Team.Hero, hero);
            preview.Amplifier = copy.Amplifier;
            if (copy.Amplifier.HasValue)
                foreach (var p in preview.Pincers)
                    if ((p.A.Alive && copy.InLineWithAmplifier(p.A)) || (p.B.Alive && copy.InLineWithAmplifier(p.B))) { preview.Amplified = true; break; }
            return preview;
        }
    }
}
