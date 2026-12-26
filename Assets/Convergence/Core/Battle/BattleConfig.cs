namespace Convergence.Core.Battle
{
    /// <summary>
    /// Every tuning number of the battle simulation in one place (bible §2, §3, §13).
    /// Time is integer ticks (1 tick = 0.1 "game seconds"); the timeline bar is BarLength IP.
    /// The clock only advances when the player commits an action (bible §2, act-advanced amendment).
    /// </summary>
    public static class BattleConfig
    {
        public const int Cols = 6;
        public const int Rows = 8;

        /// <summary>
        /// Terra Battle-style skill tech: a fast, precise ~45° drag can slip a hero diagonally into an open
        /// tile, skipping the usual cardinal-only path instead of a softened "corner" rule. Player drags only
        /// (see <c>BattleScreen.Input.ExtendPath</c>) — enemies/bots never submit a diagonal step. Mutable, not
        /// const, so it's trivially flippable (`-noDiagonalSlip` at the command line).
        /// </summary>
        public static bool DiagonalSlipEnabled = true;

        // ── The resource rework (GG-T3627, BIBLE §3.0, docs/design/RESOURCE_REWORK.md) ─────────────────
        /// <summary>RESOURCE_REWORK decision 4: false (shipped) switches the team bar off: the party pool neither fills nor
        /// spends, ActionEconomy.SharedBar and the GG-T3493 whole-bar check are not read, and the Life rules (<see cref="LifeRules"/>)
        /// apply instead. True brings back the bar and its rules as they were. Turn Lab dial <c>core.team-bar</c>.</summary>
        public static bool AbilityCurrencyEnabled = false;
        /// <summary>Decision 1: a skill's recharge is <c>SkillRechargeBase + SkillRechargePerTier x P</c> seconds of battle time
        /// (rounded to 5 s) unless its row sets <see cref="Content.AbilityDef.RechargeSeconds"/>. Turn Lab dials <c>core.recharge-*</c>.</summary>
        public static float SkillRechargeBase = 45f;
        public static float SkillRechargePerTier = 30f;
        /// <summary>Decision 1: the share of its recharge a skill starts each battle with. Turn Lab dial <c>core.recharge-start</c>.</summary>
        public static float SkillStartCharge = 0.5f;
        /// <summary>GG-T3723: share of a full recharge a foe's charge (<c>ClassDef.ChargeAbility</c>) starts the battle with. Full:
        /// a telegraphed charge is how a foe teaches its lesson, and from half no 90 s charge could start before 45 s. Only the
        /// first one comes early; each use still empties it, so the rhythm after it is the row's own recharge.</summary>
        public static float FoeChargeStart = 1f;
        /// <summary>GG-T3668: a spell also recharges over battle time, <c>SpellRechargeBase + SpellRechargePerTier x P</c> seconds
        /// (rounded to 5 s) unless its row sets <see cref="Content.AbilityDef.RechargeSeconds"/>, on top of its Life cost: Life comes
        /// back from pincers, hits taken and heals, so Life alone never capped a caster. It starts at <see cref="SkillStartCharge"/>
        /// as a skill does. Turn Lab dials <c>core.spell-recharge-*</c>.</summary>
        public static float SpellRechargeBase = 60f;
        public static float SpellRechargePerTier = 30f;
        /// <summary>GG-T3667: the most skills plus spells one hero may use in a battle under the Life rules; an Echo's copy does
        /// not count and foes are not capped. 0 turns the ceiling off. Turn Lab dial <c>core.hero-casts-max</c>.</summary>
        public static int HeroCastsPerBattle = 6;
        /// <summary>GG-T3685 (BIBLE 22.10): seconds of battle time a lone hero has to fell a foe (or take a plate pip off one) before it tires.
        /// Longer than the slowest recharge (150 s, a tier 3 spell), so a hero waiting for its one attack never tires; in seconds,
        /// not turns, because every foe's arrival is a turn and a crowd would use the turns up before anything recharged.
        /// 0 = never tires. Turn Lab dial <c>core.lone-tire-seconds</c>.</summary>
        public static float LoneHeroTireSeconds = 180f;
        /// <summary>GG-T3685: seconds of battle time before it tires that the lone hero is warned.</summary>
        public const float LoneHeroTireWarning = 60f;
        /// <summary>GG-T3685: share of max HP the first tired turn costs; each one after costs this much more again.
        /// Turn Lab dial <c>core.lone-tire-share</c>.</summary>
        public static float LoneHeroTireShare = 0.05f;
        /// <summary>Decision 2: a spell's Life cost is <c>SpellLifeBase + SpellLifePerTier x P</c> of its caster's max Life unless its
        /// row sets <see cref="Content.AbilityDef.LifeCost"/>. Turn Lab dials <c>core.spell-life-*</c>.</summary>
        public static float SpellLifeBase = 0.10f;
        public static float SpellLifePerTier = 0.05f;
        /// <summary>Decision 3: share of max Life a landed pincer blow gives its attacker, once per action. Turn Lab dial <c>core.life-on-strike</c>.</summary>
        public static float LifeOnStrike = 0.02f;
        /// <summary>Decision 3: share of the Life a hit took that the unit hit regains. Turn Lab dial <c>core.life-on-hit</c>.</summary>
        public static float LifeOnHitTaken = 0.10f;
        /// <summary>Decision 3: the most Life a spell may return to its own party, as a share of the Life it cost. Turn Lab dial <c>core.spell-restore</c>.</summary>
        public static float SpellRestoreShare = 1f;
        /// <summary>Decision 3: a passive's mana charge of N points heals N / this of max Life (10 -> 2.5%). Turn Lab dial <c>core.passive-life</c>.</summary>
        public static float PassiveChargeLifeDivisor = 400f;
        /// <summary>GG-T3722: the most points of battle charges (kill, crit, stagger, Clutch, amplifier, Shard Combo, a charging
        /// support) one hero turns into Life in one action, at N / <see cref="PassiveChargeLifeDivisor"/> of max (30 = 7.5%), so
        /// one great action is a breath, not a refill. Turn Lab dial <c>core.life-charge-cap</c>.</summary>
        public static float LifeChargeCap = 30f;
        /// <summary>GG-T3744: the share of max Life battle-start gear heals its wearer per 100 points. A tenth, not the passive rule's
        /// quarter: wounds carry between battles, and a robe that healed 75% before every one would cancel them.</summary>
        public static float StartGearLifePer100 = 0.10f;
        /// <summary>GG-T3654: share of a hero's max Life a foe's siphon draws into itself per orb it would have taken from the bar.</summary>
        public static float SiphonLifeShare = 0.10f;
        /// <summary>GG-T3682 (§14.2): share of a blow an armored snake member takes while a later member lives (0 = immune).
        /// Turn Lab dial <c>core.armored-share</c>.</summary>
        public static float ArmoredDamageShare = 0.25f;
        /// <summary>Decision 5: share of max Life Focus draws, never raising Life past <see cref="FocusLifeCeiling"/> of max.
        /// Turn Lab dials <c>core.focus-life</c>, <c>core.focus-ceiling</c>.</summary>
        public static float FocusLifeShare = 0.05f;
        public static float FocusLifeCeiling = 0.5f;

        // ── Timeline ────────────────────────────────────────────────────────────────
        public const int TicksPerSecond = 10;
        /// <summary>GG-T3526: the buff a flier hit by a <c>GroundsFliers</c> ability wears.</summary>
        public const string GroundedBuffId = "grounded";
        /// <summary>A turn icon fills IP up to BarLength, then acts. At <see cref="BaseIpPerTick"/> a full load is 10 s, so a
        /// HastenU of 0.15 is 1.5 s.</summary>
        public const int BarLength = 2000;
        /// <summary>GG-T318: every turn icon gains this much IP per tick, whatever its Speed. Tempo, buffs (Slowed, Frozen), Rally
        /// and the difficulty dial's EnemySpeed scale it (<see cref="BattleEngine.TimelineScale"/>). Speed sets where an icon
        /// re-enters the bar instead (<see cref="BattleEngine.EntrySeconds"/>).</summary>
        public const int BaseIpPerTick = 20;
        /// <summary>
        /// Seconds the drawn bar spans (GG-T286, Resonance-style). An icon sits at u = secondsUntilAct / BarSeconds, so u = 0
        /// is the LEFT edge (acting now). Anything further off waits at the right end.
        /// GG-T318: 10 → 6, the latest a foe re-enters.
        /// </summary>
        public static float BarSeconds = 6f;

        // ── Re-entry (GG-T318, owner: "the average time to move is 4 seconds … they start a little more to the left the
        //    faster they are"). After acting, a foe recovers off the bar, then re-enters at a place set by its Speed. ──
        /// <summary>Seconds from re-entry to acting for a foe of exactly average Speed for its level.</summary>
        public static float EntryBaseSeconds = 4f;
        /// <summary>How strongly Speed moves the entry: EntryBase × (ReferenceSpeed / Speed)^this.</summary>
        public static float EntrySpeedExponent = 0.6f;
        public static float EntryMinSeconds = 2f;
        public static float EntryMaxSeconds = 6f;
        /// <summary>Seconds a foe spends off the bar after acting, before it re-enters (plus its action's RecoverSeconds and
        /// any spacing delay from the difficulty row).</summary>
        public static float RecoverBaseSeconds = 1f;
        /// <summary>Most extra recovery one action's RecoverSeconds keyword may add (validated).</summary>
        public const float RecoverMaxSeconds = 3f;
        /// <summary>
        /// Clock a spent window takes when no enemy turn icon can arrive at all (none left, all Frozen, a wave still
        /// waiting on reinforcements). Otherwise a window always runs to the next enemy arrival (GG-T188/GG-T308, §2.0).
        /// </summary>
        public const int ActionTicks = 20;
        /// <summary>Safety cap on one run of the clock to the next enemy turn (200 game seconds): nothing real waits that long,
        /// so hitting it means no enemy icon could arrive and the window ends anyway.</summary>
        public const int MaxAdvanceTicks = 2000;
        /// <summary>
        /// GG-T308 (§2.0): game seconds an Ability, Item, Spell or Talk spends from the party's window (a drag spends the
        /// time it was held instead), so an instant action still costs budget. A spell's cast time rides the bar separately.
        /// </summary>
        public static float HeroActionSeconds = 1f;
        /// <summary>
        /// GG-T1171 (§2.13.3): game seconds a hero gets to move or act under HeroTimeline once its icon reaches the front.
        /// The timeline is frozen for the whole turn; the action resolves, then the clock runs on.
        /// </summary>
        public static float HeroTimelineTurnSeconds = 4f;

        // ── Minimum action time (GG-T311, §2.0): a hero action can only start in a gap at least as long as it takes ──
        /// <summary>Seconds a drag costs before the hero has moved at all: picking it up (part of every drag's minimum).</summary>
        public static float DragPickupSeconds = 0.5f;
        /// <summary>Seconds a drag costs per tile walked. The shortest drag that does anything is pickup + one tile: a gap
        /// shorter than that can't start a drag (and every drag spends at least that much of the window).</summary>
        public static float DragSecondsPerTile = 0.35f;
        /// <summary>The party opens every wave: no enemy turn icon reaches the left edge sooner than this after the wave
        /// spawns (a fast foe's head start is trimmed), so the heroes always act first (GG-T311).</summary>
        public static float OpeningWindowSeconds = 3f;
        /// <summary>GG-T311: most rally stacks — forced Guards in a row (no action fitted the gap), each one tempo step slower for
        /// every enemy icon (×0.8, ×0.64, ×0.51, ×0.41, ×0.33, outside the tempo clamp) — so even foes whose turns all fall too close together leave a gap
        /// wide enough to act in after a few sacrifices. The next hero action resets it.</summary>
        public static int RallyMaxStacks = 5;

        // ── Party tempo (GG-T268, §2.11): hero haste slows enemy icons, Slow on heroes speeds them ─────────
        /// <summary>Each net tempo point scales every enemy turn icon's rate by this factor (+1 → ×0.8, −1 → ×1.25).</summary>
        public static float TempoStep = 1.25f;
        /// <summary>Clamp on the enemy icon multiplier so neither side ever freezes or runs away.</summary>
        public static float TempoMinMultiplier = 0.5f;
        public static float TempoMaxMultiplier = 2f;
        /// <summary>A hero haste ability of HastenU gives max(1, round(HastenU / this)) tempo points.</summary>
        public static float HastenUPerTempo = 0.15f;
        /// <summary>Party turns a tempo effect lasts when its source names none.</summary>
        public static int DefaultTempoTurns = 2;

        // ── Held turn (GG-T188, §2.0): picking up a hero runs the timeline in real time ──────────────────
        // GG-T311: no real-time floor any more (MinTurnSeconds 2 s let a 0.1 s gap play as a 2 s drag) — a hold runs at
        // 1 tick per 0.1 s, and a gap too short for any action is a forced Guard instead. The bot driver's drag time is
        // the human model DragPickupSeconds + DragSecondsPerTile × tiles (+ its think time, HeroBot.ThinkSeconds).
        /// <summary>Bot driver (GG-T191): a best move scoring under this is not worth a turn; the bot may Guard instead.</summary>
        public const float BotForfeitTurnForAbilityCurrencyBelowScore = 0.5f;
        /// <summary>Bot driver (GG-T191): chance of Guarding on such a turn (a lone hero always does).</summary>
        public const float BotForfeitTurnForAbilityCurrencyChance = 0.2f;

        // ── Pushback (§2.3, GG-T286): only an ability/item carrying the Pushback keyword (seconds) moves an icon, anywhere
        //    on the bar; plain hits never push. One push per foe per action, capped. ──
        /// <summary>Seconds a pincer shoves back every foe it lands a blow on (the pincer attack carries the keyword).
        /// GG-T306: 1 → 1.5 s, paying the party back for foes that now engineer their own pincers.</summary>
        public static float PincerPushbackSeconds = 1.5f;
        /// <summary>Cap on one push, whatever its source.</summary>
        public static float PushbackMaxSeconds = 2f;
        /// <summary>GG-T533: how far (tiles, Manhattan) a guardian may stand from the ally it guards and still take the blow.</summary>
        public static int GuardReach = 2;
        /// <summary>GG-T873: the share of a blow on a Linked foe (Curse Link) that echoes to its partner (min 1).</summary>
        public static float LinkEchoFraction = 0.5f;

        // ── Buffs (§8.3) ────────────────────────────────────────────────────────────
        public const int BuffTickInterval = 10;            // one tick-unit step per 1.0 s of timeline
        public const float LightningWhenWetMultiplier = 1.5f;
        public const float SleepWhenWarmMultiplier = 1.5f;
        public const float LightningBlindChance = 0.30f;
        /// <summary>Spells never miss but crit at this fraction of the caster's physical crit chance (US-115 decision).</summary>
        public const float SpellCritFraction = 0.5f;
        public const float SpellCritMultiplier = 1.6f;

        // ── Casting (§2.6 / §13.4) ─────────────────────────────────────────────────
        public const int MaxHeroCastsInFlight = 4;
        public const float DefaultChargeCastSeconds = 2.5f;
        public const float BaseInterruptDelaySeconds = 0.6f;
        public const float InterruptStrengthScale = 20f;
        public const float InterruptWisdomDelayScale = 15f;
        public const float WisdomResistPerPoint = 0.015f;
        public const float MaxResistChance = 0.60f;
        public const float ClutchChancePerLuck = 1f / 200f;
        public const float ClutchMaxChance = 0.20f;
        /// <summary>The Clutch! bonus (GG-T566): mana charge every Clutch grants, whatever earned it (a hero's cast forced
        /// through an interrupt, a crit landed while Blind; more kinds may follow, GG-T571). One shared knob.</summary>
        public const int ClutchCharge = 20;
        /// <summary>GG-T571 (§13.4.1): LastStand — the killer is at or below this share of its max HP (0 turns the kind off).</summary>
        public static float ClutchLastStandHpFraction = 0.15f;
        /// <summary>GG-T571: DoublePincer — this many pincers closed by one move (below 2 turns the kind off).</summary>
        public static int ClutchPincersInOneMove = 2;
        /// <summary>GG-T571, GG-T3435: LastTickDelay — the staggered foe charge had at most this much timeline left (0 turns it off).</summary>
        public static float ClutchLastTickSeconds = 0.5f;
        /// <summary>GG-T571: Clutch kinds switched off (no flash, no float, no bonus). Empty = every kind on. A switched-off
        /// CastThroughInterrupt still forces the cast through (that is the interrupt rule); only the Clutch bonus goes.</summary>
        public static readonly System.Collections.Generic.HashSet<ClutchKind> ClutchDisabled = new System.Collections.Generic.HashSet<ClutchKind>();
        public static bool ClutchEnabled(ClutchKind k) => !ClutchDisabled.Contains(k);

        // ── Supporters (§1.2.3) ─────────────────────────────────────────────────────
        public const float SupporterDamageFraction = 0.5f;
        /// <summary>Largest Haste one support may give, in seconds (GG-T298; validated on SupportDef.Magnitude).</summary>
        public const float SupportMaxHasteSeconds = 3f;
        /// <summary>Largest crit chance one Crit support may add (0.5 = +50 points, GG-T298)…</summary>
        public const float SupportMaxCritBonus = 0.5f;
        /// <summary>…and the cap on the attacker's total crit percent while supported.</summary>
        public const float SupportMaxSupportedCritPercent = 75f;
        /// <summary>Largest spell power fraction a Cast support may use (GG-T298).</summary>
        public const float SupportMaxCastPower = 1f;
        /// <summary>GG-T3259 (§1.2.3 Supporter passives): Grant Extra Attack from several supporters stacks to this many extra
        /// strikes per attacker per pincer; a further one announces Capped and does nothing.</summary>
        public const int PassiveMaxExtraStrikes = 2;
        /// <summary>GG-T3259: Accuracy passives add, capped at this many points per attacker per pincer (also the most one
        /// Accuracy passive may give).</summary>
        public const float PassiveMaxAccuracy = 40f;
        /// <summary>GG-T3259: the most pips one Sunder passive (Crack Armor) may knock off.</summary>
        public const int PassiveMaxSunderPips = 3;
        /// <summary>GG-T3272 (decision 10): the share of an Agile defender's Evasion that applies to pincer, supporter and
        /// extra blows (plain foes never dodge those, §13.1.0). The Telemetry knob: 1.0 = its full Evasion.</summary>
        public const float AgilePincerEvasionFactor = 1.0f;

        // ── Shield (§2.5) ───────────────────────────────────────────────────────────
        public const string ShieldBuffId = "protection";
        /// <summary>New Game+: enemy levels rise by this per cycle; coin rewards scale by NgPlusCoinBonus per cycle.</summary>
        public const int NgPlusLevelStep = 10;
        public const float NgPlusCoinBonus = 0.5f;
        /// <summary>GG-T3789: up to this foe level a kill's gold is <see cref="CoinXpShare"/> of its XP; above it the share falls as this over the level.
        /// A foe's XP keeps growing with its level and what a party spends doesn't, so at a flat half it ended with 175,000 unspent.</summary>
        public const float CoinParLevel = 9f;

        /// <summary>GG-T3789: gold a foe drops per XP it is worth, up to <see cref="CoinParLevel"/>.</summary>
        public const float CoinXpShare = 0.4f;
        /// <summary>GG-T3789: the share of its sale price a full bag gets for loot it can't hold: enough to notice, not a wage.</summary>
        public const float OverflowSaleShare = 0.2f;

        // ── Bounty targets (§22.4, GG-T431): the marked, tougher variant of a stage's foe ────
        /// <summary>A bounty target fights this many levels above the wave it joins.</summary>
        public const int BountyLevelBonus = 2;
        /// <summary>Its HP is this multiple of an ordinary foe of its class and level.</summary>
        public const float BountyHpScale = 2.5f;
        /// <summary>Every stat but Speed is scaled by this (Speed is left alone so the timeline reads the same).</summary>
        public const float BountyStatScale = 1.3f;

        // ── Time bank (§3.1.8, act-advanced amendment: drag-timer remainder) ────────
        public const float DragTimerSeconds = 4f;
        public const float SecondsPerTimeBankAbilityCurrency100 = 1.25f;
        public const int MaxTimeBankAbilityCurrency100s = 3;
        /// <summary>GG-T782 (§2.13.1): the time bank's cap under AnyHeroEveryTurn. There every drop is the turn's only
        /// action and is always followed by an enemy turn, so each one would mint the full <see cref="MaxTimeBankAbilityCurrency100s"/>;
        /// PartyWindow mints that once per window, shared by every hero's action in it (about 100 points per action).</summary>
        public const int AnyHeroMaxTimeBankAbilityCurrency100s = 1;

        // ── Guard bank (§2.5 / §3.1.9, GG-T189, owner 2026-10-21): Guard ends the turn early and the turn time it
        //    gives up is earned as mana points on the party bar, proportional to the time left ──
        /// <summary>Mana points per real second of turn left when Guard is pressed (damped like any earned gain).</summary>
        public const float ForfeitTurnForAbilityCurrencyChargePerSecond = 10f;
        /// <summary>Most charge one Guard can bank — Guard ends the turn, so this is also the per-turn limit.</summary>
        public const int ForfeitTurnForAbilityCurrencyMaxCharge = 40;

        // ── Wall facing (§13.5, GG-T3289): PlateFacing weighs each hero's threat on a plated foe's walls ──
        /// <summary>Threat of a hero touching the foe's footprint: the blows that are coming next.</summary>
        public const float WallThreatTouching = 4f;
        /// <summary>Threat of a hero further off, divided by (1 + footprint distance): two tiles away counts 2, five counts 1.</summary>
        public const float WallThreatNear = 6f;
        /// <summary>Extra threat of the hero the foe means to attack (EnemyPlanner.PickTarget), so a taunt swings its shield.</summary>
        public const float WallThreatTarget = 3f;

        // ── Steal (§6 stage 8) ──────────────────────────────────────────────────────
        public const float StealDivisor = 50f;

        // ── Weapon durability (§24.5) ───────────────────────────────────────────────
        public const float ShatterTargetMultiplier = 1.5f;
        public const float ShatterSelfDamageFraction = 0.15f;

        // ── Enemy AI (§14.1) ────────────────────────────────────────────────────────
        public const float RetreatHpThreshold = 0.30f;
        /// <summary>GG-T306 (§14.1.3) tuning, static so a soak can sweep them (CONVERGENCE_TUNE): a foe's pincer planner takes Setup
        /// and Support walks (not only Complete ones), and may swap places with a hero on its walk.</summary>
        public static bool EnemyPincerSetups = true;
        public static bool EnemyPincerSwapsHeroes = true;
        /// <summary>GG-T306: a wounded, fleeing foe's step score against a corner tile (no pincer axis reaches it).</summary>
        public static float FleeCornerPenalty = 3f;
        /// <summary>GG-T3680: the same against a fighting foe that regenerates (EnemyPlanner.Regenerates, GG-T3684), above the adjacency pull (2) so a foe beside its target in a
        /// corner steps out rather than camp where it cannot be pincered (RESOURCE_REWORK "Stalls after the ceiling").</summary>
        public static float HoldCornerPenalty = 3f;

        // ── Voluntary retreat (§22.2, FFIV-style partial loss, owner direction 2026-10-11) ──
        /// <summary>A voluntary Retreat (BattlePhase.Retreated) keeps this fraction of the battle's
        /// as-yet-uncommitted Results.Coins and each item stack (floored). A true party wipe (Defeat)
        /// still keeps nothing but hard-won XP, unchanged.</summary>
        public const float RetreatKeepFraction = 0.5f;

        // ── Catch-up XP (GG-T474, owner pick 5b) ─────────────────────────────────────
        /// <summary>Foes above this level (the last main-campaign level) pay a hero below them extra XP, so a party that
        /// fell behind in the main run closes the postgame gap by hunting instead of grinding.</summary>
        public const int CatchUpFromFoeLevel = 24;
        /// <summary>Extra XP per level the hero is behind the strongest foe: +50% a level.</summary>
        public const float CatchUpPerLevelBehind = 0.5f;
        /// <summary>The catch-up multiplier never passes this.</summary>
        public const float CatchUpMaxMultiplier = 4f;

        // ── Power Amplifier (owner request 2026-10-10, from Terra Battle) ────────────
        /// <summary>Chance per player action that an amplifier appears (when none is on the board)…</summary>
        public const float AmplifierBaseChance = 0.12f;
        /// <summary>…plus this per point of the living party's combined Luck…</summary>
        public const float AmplifierChancePerLuck = 0.003f;
        /// <summary>…capped here.</summary>
        public const float AmplifierMaxChance = 0.45f;
        /// <summary>
        /// Every hero blow on a foe in an amplified attack sequence (both attackers, chained pincers, supporters and
        /// follow-ups) lands this much harder (GG-T2424; was ×1.75 on the aligned attacker's own blow only).
        /// </summary>
        public const float AmplifierDamageMultiplier = 1.5f;
        /// <summary>The most charge an amplifier can hold; each amplified sequence drains one (GG-T2424).</summary>
        public const int AmplifierMaxCharge = 3;
        /// <summary>A spawn starts with 1 charge and rolls for each more, stopping at the first miss: this base chance…</summary>
        public const float AmplifierExtraChargeBaseChance = 0.2f;
        /// <summary>…plus this per point of the living party's combined Luck…</summary>
        public const float AmplifierExtraChargePerLuck = 0.002f;
        /// <summary>…capped here.</summary>
        public const float AmplifierExtraChargeMaxChance = 0.5f;

        // ── Bonded pincer partners (§25.20, GG-T1308) ────────────────────────────────
        /// <summary>A hero pincer whose two attackers are bonded deals this much more damage per cohesion tier
        /// (<see cref="BattleSetup.Cohesion"/>).</summary>
        public const float PincerDamagePerCohesionTier = 0.03f;

        // ── Somnolith shards (§14.26, GG-T3111) ───────────────────────────────────────
        /// <summary>The chance a party turn of a campaign battle telegraphs a shard, in region 1…</summary>
        public const float ShardChanceBase = 0.008f; // GG-T3489: was 0.08, cut 90% (owner)
        /// <summary>…plus this for each region past the first (region 8: 0.036).</summary>
        public const float ShardChancePerRegion = 0.004f; // GG-T3489: was 0.04
        /// <summary>The campaign's regions; a higher index plays as the last.</summary>
        public const int ShardRegions = 8;
        /// <summary>Shards on the board at once, telegraphed ones included.</summary>
        public const int ShardMaxOnBoard = 2;
        /// <summary>The rows a shard is telegraphed on (the no-man's-land between the starts), inclusive.</summary>
        public const int ShardMinRow = 2;
        public const int ShardMaxRow = 5;
        /// <summary>Party turns a landed shard stays before it dissolves.</summary>
        public const int ShardLifetime = 3;
        /// <summary>A landing shard crushes whoever stands on its tile for this share of its max HP (it can kill)…</summary>
        public const float ShardCrushDamage = 0.60f;
        /// <summary>…and a multi-tile unit (a 2x2 boss) touching the tile for this share.</summary>
        public const float ShardCrushBossDamage = 0.15f;
        /// <summary>A Shard Combo: the pincer blows of an attacker aligned with a shard deal this much more for that pincer…</summary>
        public const float ShardAttackBonus = 0.5f;
        /// <summary>…and every supporter chained to it supports at x(1 + this) (damage, heal, crit lent, haste, mana…).</summary>
        public const float ShardSupportBonus = 0.5f;
        /// <summary>The Shard Combos a common shard holds: its first one shatters it (GG-T3124).</summary>
        public const int ShardCharges = 1;
        /// <summary>A magic shard (stronger, GG-T3124): the chance a telegraphed shard is one in region 1…</summary>
        public const float ShardMagicChanceBase = 0.10f;
        /// <summary>…plus this for each region past the first…</summary>
        public const float ShardMagicChancePerRegion = 0.05f;
        /// <summary>…never more than this.</summary>
        public const float ShardMagicChanceCap = 0.40f;
        /// <summary>The Shard Combos a magic shard holds before it shatters.</summary>
        public const int ShardMagicCharges = 3;
        /// <summary>A magic shard's Shard Combo: the aligned attacker's pincer blows deal this much more…</summary>
        public const float ShardMagicAttackBonus = 0.75f;
        /// <summary>…and its chained supporters support at x(1 + this).</summary>
        public const float ShardMagicSupportBonus = 0.75f;
        /// <summary>A Shard Combo charges the party pool this many points (earned, §3.1.9) for each empowered attacker…</summary>
        public const int ShardComboAbilityCurrency = 50;
        /// <summary>…plus this trickle for each supporter chained to it…</summary>
        public const int ShardSupporterAbilityCurrency = 15;
        /// <summary>…both times this from a magic shard.</summary>
        public const int ShardMagicAbilityCurrencyFactor = 2;
        /// <summary>HeroBot: the worth of each pincer end a Shard Combo empowers, on top of the pincer's own worth (a magic
        /// shard's scaled by its stronger bonus).</summary>
        public const float ShardComboValue = 6f;
        /// <summary>HeroBot: the worth of each 100 mana points a Shard Combo would add to the party pool.</summary>
        public const float ShardAbilityCurrencyValuePer100 = 4f;
        /// <summary>HeroBot: the worth of each charge a magic shard keeps after a combo (it can empower again).</summary>
        public const float ShardChargeKeepValue = 1.5f;
        /// <summary>HeroBot: the cost of leaving a hero under a telegraphed shard (a heavy penalty)…</summary>
        public const float ShardCrushAvoidValue = 40f;
        /// <summary>…and the worth of shoving a foe under one.</summary>
        public const float ShardCrushShoveValue = 8f;
        /// <summary>EnemyPlanner: what a foe's step costs when it ends under a telegraphed shard, so it steps off when it can.</summary>
        public const float ShardFoeAvoidValue = 30f;
        /// <summary>GG-T1309: from this cohesion tier with the attacker it would support, a supporter reaches
        /// <see cref="BondedReachBonus"/> tiles further along the chain (<see cref="Rules.PincerDetector.FindSupporters"/>).</summary>
        public const int BondedReachTier = 3;
        public const int BondedReachBonus = 1;
        /// <summary>GG-T1309: from this cohesion tier with its attacker, a supporter's support magnitude is
        /// ×(1 + <see cref="BondedSupportBonus"/>).</summary>
        public const int BondedSupportTier = 4;
        public const float BondedSupportBonus = 0.10f;

        // ── Trust payoffs (§25.20, GG-T1581) ─────────────────────────────────────────
        /// <summary>Crit chance (0.02 = +2 points) a hero gains per Trust tier (<see cref="Unit.TrustTier"/>).</summary>
        public const float CritPerTrustTier = 0.02f;
        /// <summary>Evasion (0.02 = +2 points) a hero gains per Trust tier.</summary>
        public const float EvasionPerTrustTier = 0.02f;
        /// <summary>Trust tier that grants Resolve: once per battle, survive a lethal blow at <see cref="ResolveHp"/>.</summary>
        public const int ResolveTier = 5;
        public const int ResolveHp = 1;

        // ── Mana charge (§3.1.9, owner direction 2026-10-11: "mana needs to be a more rare resource … the number of
        //    participants in the attack increases the multiplier needed to earn mana") ──────────────────────────────
        /// <summary>Mana points per point of spell cost (§3.1.0): a spell's price from the party bar is Cost x this, and a
        /// whole grant (a Mana Potion, a battle-start bonus, the time bank) adds this much per unit to the bar.</summary>
        public const int AbilityCurrencyPointsPerCost = 100;
        /// <summary>The party mana pool's capacity in points (§3.1.0, GG-T1915), fixed for the battle. Pending owner.</summary>
        public const int PartyAbilityCurrencyCapacity = 1000;
        /// <summary>Charge for a pincer that takes away a whole enemy's worth of HP (scaled by the share removed).
        /// GG-T247: 120 → 105 (the bar sat full on 17% of a skilled player's turns and ~half of all mana faded at the cap).</summary>
        public const float PincerChargePerHp = 105f;
        /// <summary>GG-T247: earned charge × (1 − this × pool / capacity): an empty pool fills at full rate, a nearly full one at 30%.</summary>
        public const float ChargeFullnessDamping = 0.7f;
        /// <summary>GG-T247: scales the Mana pincer-support action (Red Mage, Ritualist, …) — the second-biggest source.</summary>
        public const float SupportAbilityCurrencyFactor = 0.5f;
        /// <summary>Each participant beyond the two attackers raises the divisor by this much (2 heroes ×1, 4 heroes ×2).</summary>
        public const float ChargeParticipantPenalty = 0.5f;
        /// <summary>Each link deeper in a chain earns this much more (chain ×2 → ×1.25, ×3 → ×1.5).</summary>
        public const float ChargeChainBonus = 0.25f;
        /// <summary>Any pincer that lands at least this much (chip damage on a giant still counts for something).</summary>
        public const int MinPincerCharge = 2;
        public const int CritCharge = 10;
        /// <summary>GG-T3435: points each delay on a foe's cast pays into the bar (a hit that staggers it, an EMP jam). Casts
        /// never cancel, so this replaces the one-off 25 a cancel paid; feel-tuned in the lab, starting at a tenth of a segment.</summary>
        public const int StaggerCharge = 10;
        public const int AmplifierCharge = 30;
        // ── Mana income (GG-T673, owner 2026-11-22: mana regenerates "with time and more so with actions"; it is earned
        //    "by striking enemies, killing enemies, doing 'clutch' things") ────────────────────────────────────────────
        /// <summary>The highest spell Cost (x <see cref="AbilityCurrencyPointsPerCost"/> points), few enough to show as pips on the slot.</summary>
        public const int MaxSpellCost = 4;
        /// <summary>Charge for a hero felling a real foe (not remains, eggs, corpses, snake segments or a revived foe).</summary>
        public const int KillCharge = 15;
        /// <summary>Charge per foe a hero's skill (not a spell, so mana never feeds itself) strikes for damage. Pincers keep
        /// their own HP-scaled charge.</summary>
        public const int StrikeCharge = 5;
        /// <summary>Time regen: this many points every <see cref="RegenIntervalSeconds"/> of the battle clock, about 100 points
        /// per 50 clock seconds at an empty bar (the fullness damping slows it as the bar fills).</summary>
        public const int RegenCharge = 10;
        public const int RegenIntervalSeconds = 5;

        // ── Momentum arm (GG-T3340, epic GG-T3335 decisions 3-4; ActionEconomy.SharedBar only, feel dials for the Turn Lab) ──
        /// <summary>Segments in the bar (owner, GG-T3434): 12 splits evenly into 2, 3, 4 and 6 for cost tiers. Only whole
        /// segments pay (<see cref="TurnRules.Spendable"/>) and any spend drains the partial one.</summary>
        // GG-T3351: a static field, not a const, so the Turn Lab's <c>core.momentum-segments</c> dial can drive it (docs/FEEL_LAB.md).
        public static int AbilityCurrencySegments = 12;
        /// <summary>Points per segment: the same 100 a spell cost unit and a whole grant use, so Ether and the like still fill one.</summary>
        public const int AbilityCurrencySegmentPoints = 100;
        /// <summary>Segments the bar opens with before battle-start grants: one, so the first turn can already act.</summary>
        // GG-T3351: static for the Turn Lab dial <c>core.momentum-start</c>.
        public static int AbilityCurrencyStartSegments = 1;
        /// <summary>Points a hero's blow on a weakness earns: half a segment, so exploiting a weakness feeds the bar.</summary>
        // GG-T3351: static for the Turn Lab dial <c>core.momentum-weak-hit</c>.
        public static int WeakHitCharge = 50;
        /// <summary>GG-T3351: points a hero's kill earns under Momentum (Today keeps <see cref="KillCharge"/>); ships at the same 15.
        /// Turn Lab dial <c>core.momentum-kill</c>.</summary>
        public static int AbilityCurrencyKillCharge = KillCharge;
        /// <summary>GG-T3351: Momentum's scale on a pincer's HP-share charge (<see cref="PincerChargePerHp"/>); 1 = Today's
        /// amount. Turn Lab dial <c>core.momentum-pincer</c>.</summary>
        public static float AbilityCurrencyPincerChargeScale = 1f;
        /// <summary>GG-T3351: Momentum's scale on what Guard banks (<see cref="ForfeitTurnForAbilityCurrencyChargePerSecond"/>,
        /// capped as Today); 1 = Today's amount. Turn Lab dial <c>core.momentum-guard</c>.</summary>
        public static float AbilityCurrencyGuardChargeScale = 1f;
        /// <summary>GG-T3351: segments every Skill / Spell / Item costs under Momentum, whatever its content price; 0 (shipped)
        /// keeps each ability's own <see cref="Content.AbilityDef.AbilityCurrencyCost"/>. Turn Lab dials <c>core.momentum-cost-*</c>.</summary>
        public static int AbilityCurrencyCostSkill;
        public static int AbilityCurrencyCostSpell;
        public static int AbilityCurrencyCostItem;
        /// <summary>GG-T3493 (owner 2026-12-19, "too many ability casts"): one ability for the whole team per bar. While true every
        /// skill or spell (gear moves and innates included) costs the whole bar (<see cref="AbilityCurrencySegments"/>), so it is
        /// usable only on a full bar and a cast empties it; the kind dials and each ability's own price are not read. Items keep
        /// their own price (a consumable is already limited by its stacks, and an Ether that cost the bar it fills would net
        /// nothing), and a <see cref="Content.AbilityDef.SpendsTurn"/> action stays free. False restores per-ability segment
        /// prices. A static field so the Turn Lab can flip it; ActionEconomy.SharedBar only, like every Momentum dial.</summary>
        public static bool AbilityCostsWholeBar = true;
        /// <summary>GG-T3341: the most segments one ability may cost (<see cref="Content.AbilityDef.AbilityCurrencyCost"/>). The pricing
        /// rule: 1 for a skill, item, innate or gear move; 2 for a heavy move (Hits 3+, a Square, Diamond or whole-party area,
        /// base damage 21+, a revive, or CooldownTurns 5+); 2 for a spell of Cost 1-2 and 3 for Cost 3-4. GG-T3434: the cap is the
        /// full bar; content keeps those prices until the lab tunes them.</summary>
        public static int MaxAbilityCurrencyCost => AbilityCurrencySegments;

        /// <summary>Global weight on enemy physical strikes (difficulty knob; tuned with BalanceReport after the brains, §14.6).</summary>
        public static float EnemyStrikeMultiplier = 1.2f;
        /// <summary>Enemy MaxHP at spawn, as a share of the stat formula (GG-T262: waves ran a median 34 player actions
        /// against POL-G6's 6–20).</summary>
        public static float EnemyHpScale = 0.45f;
        /// <summary>GG-T321: the party size enemies are designed against (the starting three)…</summary>
        public const int PartyScaleBaseHeroes = 3;
        /// <summary>…and how much stronger (strike and MaxHP) foes get for each hero fielded beyond it (<see cref="BattleEngine.PartyScale"/>).</summary>
        public static float EnemyScalePerExtraHero = 0.3f;
        /// <summary>An Ambusher lies in wait for at most this many of its own turns, then comes out (GG-T262: a lone
        /// ambushing naga held the Arkgrave's second stage's last wave to a median 116 player actions).</summary>
        public const int AmbushPatienceTurns = 3;
        /// <summary>GG-T3834: a coil's head that has neither moved nor had a hero beside it for this many turns turns its body
        /// round, head to tail: boxed in by its own body in a corner no pincer reaches, it held the last wave open for ever.</summary>
        public const int CoilTurnsRoundAfter = 3;
        /// <summary>GG-T3835: a foe idle this many turns (<see cref="Unit.IdleTurns"/>) stops steering round hazards: penned in by a risen
        /// tide it never stepped, and the party had no reason to wade in.</summary>
        public const int HazardPatienceTurns = 6;
        /// <summary>GG-T3834: the last foe standing retreats wounded for this many turns, then turns and fights: two heroes can't
        /// trap one foe that only runs, and the chase went on for ever.</summary>
        public const int LastFoeRetreatTurns = 3;

        // ── Masterwork crafting (§24.6.2, GG-T46) ────────────────────────────────────
        /// <summary>A Masterwork piece's durability ceiling over the content baseline.</summary>
        public const float MasterworkDurabilityMultiplier = 1.25f;

        // ── Armor plates (§13.5) and corpses (§14.7) ─────────────────────────────────
        /// <summary>Player actions a corpse lies on the board before it rots away.</summary>
        public const int CorpseDecayActions = 6;
        /// <summary>Gravestone/bone-pile HP as a share of the slain owner's MaxHP (§14.5, GG-T261): a marker to break,
        /// not a second body; at the owner's own level they out-lasted the party in every Halcyon wave.</summary>
        public const float RemainsHpFraction = 0.25f;
        /// <summary>Remains rise on this many of their own turns, not the first (GG-T261): every action runs the clock to
        /// the next enemy turn (§2.0), so a marker left by the last foe standing used to rise inside the killing action.</summary>
        public const int RemainsTurnsToRise = 3;

        // ── Role identity (§13.1.5) ─────────────────────────────────────────────────
        public const float CasterPowerPerPoint = 0.035f;
        public const float CasterPowerMin = 0.7f;
        public const float CasterPowerMax = 1.6f;

        // ── Pickups (§13.3.1) ──────────────────────────────────────────────────────
        /// <summary>Chance a fallen enemy leaves a pickup…</summary>
        public const float PickupDropChance = 0.2f;
        /// <summary>…plus this per point of the killer's Luck…</summary>
        public const float PickupDropChancePerLuck = 0.004f;
        /// <summary>…capped here.</summary>
        public const float PickupMaxChance = 0.4f;
        /// <summary>Player actions a pickup stays on the board before it fades.</summary>
        public const int PickupLifetimeActions = 4;
        /// <summary>Never more than this many pickups on the board at once.</summary>
        public const int MaxPickups = 3;

        // ── Wanderers (§25.11.2, GG-T342): the trust gauge, in one place ───────────
        /// <summary>A wanderer's full trust gauge.</summary>
        public const int WandererTrustNeeded = 6;
        /// <summary>Trust when a hero pincer includes the wanderer (an end or a flanking supporter): three pincers fill it.</summary>
        public const int TrustPerPincer = 2;
        /// <summary>Trust when a commanded hero restores some of the wanderer's HP.</summary>
        public const int TrustPerHeal = 1;

        /// <summary>Knockback into another unit: both take this (+ half the blow).</summary>
        public const int KnockbackCrashDamage = 8;
        /// <summary>Knockback into stone or the board edge: the target takes this (+ the full blow).</summary>
        public const int KnockbackSlamDamage = 18;

        // ── Training prices (GG-T215, §25.6, MetaServices.Abilities.Price) ──────────
        /// <summary>A spell's trainer price is this plus <see cref="SpellTrainPricePerCost"/> × its Cost, so a
        /// cheap spell and a bank-emptying one are priced apart (Fireball 240G, Meteor 920G at cost 10).</summary>
        public const int SpellTrainBasePrice = 120;
        public const int SpellTrainPricePerCost = 80;
        /// <summary>GG-T215: a skill used to be a flat 300G regardless of what it did. Skills don't carry a mana
        /// cost to price by; GG-T3341 prices them by their Momentum segments (cooldowns are leaving): a 1-segment skill
        /// trains for 300G (the old flat price, and most skills), a 2-segment heavy move for 400G.</summary>
        public const int SkillTrainBasePrice = 200;
        public const int SkillTrainPricePerAbilityCurrency = 100;

        // ── The Crucible horde ramp (§22.10, GG-T430): every wave number in one place ─────────
        /// <summary>Waves generated per run. Effectively endless: levels, counts and elites climb every wave, so a
        /// party falls long before the last one (clearing them all would be a victory, committed the same way).</summary>
        public const int CrucibleMaxWaves = 99;
        /// <summary>Enemy levels gained per wave cleared (wave 1 is at the party's own level).</summary>
        public const int CrucibleLevelStep = 1;
        /// <summary>Foes in wave 1, and the cap.</summary>
        public const int CrucibleFirstWaveEnemies = 2;
        public const int CrucibleMaxWaveEnemies = 5;
        /// <summary>Every this many waves, one more foe joins each wave (up to <see cref="CrucibleMaxWaveEnemies"/>).</summary>
        public const int CrucibleWavesPerExtraEnemy = 3;
        /// <summary>The first wave (0-based) with an elite: a foe <see cref="CrucibleEliteLevelBonus"/> levels above its wave.</summary>
        public const int CrucibleFirstEliteWave = 4;
        /// <summary>After the first elite, one more elite every this many waves (up to <see cref="CrucibleMaxElites"/>).</summary>
        public const int CrucibleWavesPerElite = 5;
        public const int CrucibleMaxElites = 3;
        public const int CrucibleEliteLevelBonus = 3;
        /// <summary>Gold banked for clearing a wave: base + per-wave × wave number (1-based) — wave 1 pays 15, wave 10 pays 60.
        /// Kept however the run ends, on top of every coin the foes drop.</summary>
        public const int CrucibleWaveGoldBase = 10;
        public const int CrucibleWaveGoldPerWave = 5;

        // ── Endless-run stall guard (GG-T61, GG-T588; App/Boot/EndlessStability) ─────────
        /// <summary>A `-demo -endless` encounter that has taken more than this many player actions ends as "stalled"
        /// (one -demo battle needed 412). `-stallTurns N` overrides it for a run.</summary>
        public const int StallActionCap = 600;

        // ── Combo (§1.2.8, GG-T849): no battle rule reads it; a win pays its bonus (below). First-pass numbers (balance: GG-T276) ─────────
        public static int ComboPincerPoints = 10;
        public static int ComboChainLinkPoints = 15;
        public static int ComboSupportPoints = 8;
        public static int ComboFollowUpPoints = 10;
        public static int ComboStatusPoints = 6;
        public static int ComboKillPoints = 12;
        public static int ComboTileKillPoints = 18;
        /// <summary>§25.20 (GG-T1309): a supporter bonded to the attacker it backs earns this on top of its Support credit.</summary>
        public static int ComboBondPoints = 6;
        /// <summary>Variety: a contributor, a kind, or an effect new to the window adds these (not on the first credit).</summary>
        public static int ComboNewContributorBonus = 6;
        public static int ComboNewKindBonus = 4;
        public static int ComboNewEffectBonus = 3;
        /// <summary>Scores reaching D, C, B, A, S, SS, SSS (a repeat of the same unit/kind/effect halves each time).</summary>
        public static readonly int[] ComboRankThresholds = { 10, 30, 60, 100, 150, 220, 300 };
        /// <summary>GG-T3407: what one combo that ended at a rank adds to a win, in percent of the battle's XP and gold
        /// (<see cref="ComboBonus"/>). A rank not listed adds nothing. Telemetry decides the numbers.</summary>
        public static readonly (ComboRank Rank, int Xp, int Gold)[] ComboBonusTable =
        {
            (ComboRank.C, 2, 1), (ComboRank.B, 5, 3), (ComboRank.A, 8, 5), (ComboRank.S, 12, 8), (ComboRank.SS, 16, 10), (ComboRank.SSS, 20, 12),
        };
        /// <summary>Only this many of the battle's best combos count, so dragging a won fight out earns nothing more.</summary>
        public const int ComboBonusBest = 3;
        /// <summary>The most a battle's combos add together, in percent.</summary>
        public const int ComboBonusXpCap = 30;
        public const int ComboBonusGoldCap = 20;
        /// <summary>…or that has run longer than this many real seconds (`-stallSeconds S` overrides it).</summary>
        public const float StallRealSecondsCap = 900f;
        /// <summary>…or that has sat this many real seconds with no action taken and nothing animating.</summary>
        public const float StallIdleSecondsCap = 75f;

        // ── The Commander's orders (§9.2.2, GG-T1465): first-pass numbers, the owner's to retune ──────────
        /// <summary>The most orders orders.json may hold: the HUD's row has this many buttons.</summary>
        public const int MaxOrders = 4;
        /// <summary>Order charges the party gets at each wave's start (the first included); an unspent one does not carry over.</summary>
        public static int OrderChargesPerWave = 1;
        /// <summary>Rally: a party tempo effect of this many steps (slowing every enemy icon)…</summary>
        public static int RallyTempo = 1;
        /// <summary>…for this many party turns.</summary>
        public static int RallyTurns = 2;
        /// <summary>Hold: every hero gains Protection for this many turns.</summary>
        public static int HoldTurns = 1;
        /// <summary>Focus: a pincer blow on the marked foe deals this much more…</summary>
        public static float FocusBonus = 0.25f;
        /// <summary>…for this many party turns, the current one counting (the mark also ends when the foe dies).</summary>
        public static int FocusTurns = 2;
    }
}
