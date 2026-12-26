using System.Collections.Generic;
using Convergence.Core.Content;

namespace Convergence.Core.Battle
{
    public enum BattlePhase { PlayerInput, Victory, Defeat, Escaped, Retreated, Withdrawn }

    public sealed class Trap
    {
        public Coord At;
        public string TrapId;
        public int OwnerId;
        public Trap Clone() => (Trap)MemberwiseClone();
    }

    /// <summary>Everything a battle needs to know about one party member, supplied by the meta layer.</summary>
    public sealed class HeroSpec
    {
        public string ClassId;
        /// <summary>GG-T3755 (BIBLE 25.6.8): the player's own name and class title for the hero, cleaned; null = the class name / no title.</summary>
        public string CustomName, CustomTitle;
        public int Level = 1;
        /// <summary>Current HP carried between battles; 0 or less = full.</summary>
        public int Hp;
        public string WeaponId;
        public int WeaponDurability;
        /// <summary>Masterwork stat multiplier carried from the save (§24.6.2, GG-T46); 1 = normal.</summary>
        public float WeaponMastery = 1f;
        /// <summary>Armor equipped per slot (Head/Torso/Legs/Gloves/Boots), each with its own durability/mastery (§24.2, GG-T89).</summary>
        public Dictionary<EquipmentSlot, ArmorPieceSpec> Armor = new Dictionary<EquipmentSlot, ArmorPieceSpec>();
        public List<string> EquippedItemIds = new List<string>();
        /// <summary>Ability bar entries: ability id, or "item:id". Null/empty = empty slot.</summary>
        public List<string> Bar = new List<string>();
        /// <summary>GG-T1917: the hero's saved Abilities sheet arrangement (<c>HeroSave.Actions</c>); null = the default tree.</summary>
        public Convergence.Core.Rules.ActionLayout Layout;
        /// <summary>Item id → owned count, used to size bar item stacks.</summary>
        public Dictionary<string, int> ItemCounts = new Dictionary<string, int>();
        public Coord? Start;
        /// <summary>Passive/Reactive ability ids the hero knows beyond its class kit — skill-tree grants, rewards (GG-T296).
        /// The meta layer fills it from <c>HeroSave.Known</c>; the battle's trigger engine reads it.</summary>
        public List<string> Passives = new List<string>();
        /// <summary>A domesticated monster (GG-T303): fights for the party on its own AI with its own timeline icon.</summary>
        public bool Domesticated;
        /// <summary>The hero's level-up stat picks (GG-T591), added to its level stats. Null = none.</summary>
        public Stats StatBonus;
        /// <summary>GG-T1581: the hero's Trust tier from the save (0 = none or no Trust).</summary>
        public int TrustTier;
        /// <summary>GG-T2685 (BIBLE §34.7): the share of max HP the hero's true wounds leave (1 = unwounded). The meta layer
        /// sets it from <c>HeroSave.TrueWounds</c>, raised while the party is Well Rested (GG-T3721); the battle's max HP is scaled by it (at least 1).</summary>
        public float MaxHpScale = 1f;
        /// <summary>GG-T2983: the meal the hero is fed on (null = none): its resistances, regen and strike buff.</summary>
        public MealDef Meal;
    }

    /// <summary>One equipped armor piece carried from the save into a battle (§24.2, GG-T89).</summary>
    public sealed class ArmorPieceSpec
    {
        public string ItemId;
        public int Durability;
        public float Mastery = 1f;
        /// <summary>Armor enchant id (GG-T179): the piece grants that enchant's passive while intact; null = none.</summary>
        public string Enchant;
    }

    public sealed class BattleSetup
    {
        public StageDef Stage;
        public List<HeroSpec> Party = new List<HeroSpec>();
        public int Seed = 1;
        public int UnlockedSlots = 2;
        /// <summary>Enemy levels are floored to this (campaign difficulty curve, §22.3).</summary>
        public int RecommendedLevel = 1;
        /// <summary>New Game+ cycle (0 = first playthrough): enemies +10 levels and coins +50% per cycle.</summary>
        public int NewGamePlus;
        /// <summary>The difficulty dial 1..10 (§22.9, GG-T309; <see cref="DifficultyTable"/>): enemy HP/damage/level at spawn
        /// and coins/XP/drop chance per kill. 0 = <see cref="DifficultyTable.Neutral"/>, the raw rules (tests, hand-built setups).</summary>
        public int Difficulty = DifficultyTable.Neutral;
        /// <summary>GG-T3790: a story chapter's scale on foe MaxHP and foe blows (<see cref="StoryPresetDef.FoeHp"/>), on top of
        /// the stage's own; 1 = none.</summary>
        public float FoeHp = 1f, FoeStrike = 1f;
        /// <summary>The turn mode (§2.13, GG-T767): who on the party may act, and when. Default <see cref="TurnMode.PartyWindow"/>.</summary>
        public TurnMode TurnMode = TurnMode.PartyWindow;
        /// <summary>The action economy (GG-T3339): what abilities spend. Default <see cref="ActionEconomy.Today"/>.</summary>
        public ActionEconomy ActionEconomy = ActionEconomy.Today;
        /// <summary>GG-T3111 (§14.26): the campaign region (1..8) whose odds drop Somnolith shards (<see cref="Shards.Chance"/>);
        /// 0 = none. <c>BattleFactory</c> sets it for every battle but the drills and the Crucible; a hand-built setup (a
        /// test, a preview) leaves it 0, so its board is exactly what it authored.</summary>
        public int ShardRegion;
        /// <summary>Dev (GG-T3111): telegraph a shard on the first turn whatever the odds, for screenshots and checks.</summary>
        public bool ForceShard;
        /// <summary>Points granted to the party mana pool before wave 1 (§3.1.0): mana carried on the road, Mana Casks and
        /// Well Rested; past <see cref="BattleConfig.PartyAbilityCurrencyCapacity"/> they are lost.</summary>
        public int StartAbilityCurrency;
        /// <summary>Guest classes that must not appear (already recruited, or — only with permadeath on — lost).</summary>
        public HashSet<string> ExcludedGuests = new HashSet<string>();
        /// <summary>Permadeath for this battle — set only from the meta layer's single rule (<c>Permadeath.Enabled</c>,
        /// GG-T114), which is always off in the normal game; a planned opt-in Ironman mode is the only thing meant to
        /// turn it on. Off: a fallen unit is just down (revivable, back next battle).</summary>
        public bool Permadeath;
        /// <summary>Gold the caravan has banked going in — a recruitable's PayGold is paid from it (§25.11.1, GG-T132).</summary>
        public int Purse;
        /// <summary>A rolled wanderer who fights beside the party on its own (§25.11.2, GG-T342; was the GG-T236 captive); null = none.</summary>
        public WandererSpec Wanderer;
        /// <summary>Bounty targets the player has taken for this stage (§22.4, GG-T431); empty = none.</summary>
        public List<BountyMark> Bounties = new List<BountyMark>();
        /// <summary>GG-T542: the guided first battle. Its lessons may stage their situations (<see cref="TutorialSceneCommand"/>);
        /// nothing else changes. Off for every other battle.</summary>
        public bool Tutorial;
        /// <summary>§25.20 (GG-T1308): the party's cohesion tier per hero pair, keyed "a|b" as <see cref="BattleResults.PairCredits"/>;
        /// a pair missing is tier 0. A hero pincer whose two ends are bonded deals
        /// <see cref="BattleConfig.PincerDamagePerCohesionTier"/> more per tier.</summary>
        public Dictionary<string, int> Cohesion = new Dictionary<string, int>();
    }

    /// <summary>Totals the meta layer commits after the battle (XP, coins, drops, kills, bestiary).</summary>
    public sealed class BattleResults
    {
        public int Coins;
        public int Xp;
        public Dictionary<string, int> Items = new Dictionary<string, int>();
        public Dictionary<string, int> Kills = new Dictionary<string, int>();
        public HashSet<string> Seen = new HashSet<string>();
        /// <summary>Item uses that came from inventory stacks (deducted on commit).</summary>
        public Dictionary<string, int> ItemsConsumed = new Dictionary<string, int>();
        /// <summary>Hero class → weapon durability after battle (-1 = shattered/removed).</summary>
        public Dictionary<string, int> WeaponDurability = new Dictionary<string, int>();
        /// <summary>Hero class → armor slot → durability after battle (-1 = that slot broke/was never equipped, GG-T89).</summary>
        public Dictionary<string, Dictionary<EquipmentSlot, int>> ArmorDurability = new Dictionary<string, Dictionary<EquipmentSlot, int>>();
        /// <summary>Hero class → weapon item ids that shattered during this battle (the hero then fights
        /// bare-handed to the end: gear is fixed at battle start, GG-T3237) — so Commit turns each into a Broken fragment instead of
        /// discarding it or handing it back to the bag whole (GG-T41).</summary>
        public Dictionary<string, List<string>> BrokenWeapons = new Dictionary<string, List<string>>();
        /// <summary>Hero class → armor item ids that broke during this battle (GG-T41).</summary>
        public Dictionary<string, List<string>> BrokenArmors = new Dictionary<string, List<string>>();
        /// <summary>Every accepted command, Guards included. Under AnyHeroEveryTurn each one is a whole party turn; under
        /// PartyWindow several heroes act in one turn, so this is not a turn count (see <see cref="PartyTurns"/>).</summary>
        public int ActionsTaken;
        public int TicksElapsed;
        /// <summary>GG-T944 (§2.13.1): party-turn boundaries passed (an enemy arrival or a cleared wave), bumped beside
        /// <c>TurnRules.ResetTurn</c>, and <see cref="ActionsTaken"/> as it stood at the last one. Pure counters: no rule reads them.</summary>
        public int TurnsEnded;
        public int ActionsAtTurnEnd;
        /// <summary>Party turns the battle took: every boundary passed, plus the turn it ended in when an action was taken
        /// after the last boundary (a winning action ends the battle before any boundary fires).</summary>
        public int PartyTurns => TurnsEnded + (ActionsTaken > ActionsAtTurnEnd ? 1 : 0);
        /// <summary>GG-T1095 (§2.13.2): rounds played (<c>TurnRules.RoundsPlayed</c>), set beside <see cref="TicksElapsed"/>
        /// after each command; 0 outside UnmovedThisRound. Display only.</summary>
        public int Rounds;
        /// <summary>GG-T1111 (§2.13.3): hero turns taken — bumped when the active hero's action lands under
        /// <c>TurnRules.HeroesOnTimeline</c> (a winning action included); 0 in every other mode. Display only.</summary>
        public int HeroTurns;
        /// <summary>GG-T2070: blows that clanged off an unyielding plate's front for 0, toward a stage's
        /// <see cref="WithdrawDef.AfterPlateClangs"/>.</summary>
        public int PlateClangs;
        /// <summary>Banked gold paid out mid-battle (a recruitable's PayGold, GG-T132): the meta layer deducts it whatever the outcome.</summary>
        public int CoinsSpent;
        /// <summary>§1.2.8 (GG-T849): the best combo this battle.</summary>
        public ComboRank BestComboRank;
        public int BestComboScore;
        /// <summary>GG-T3407: how many combos ended at each rank this battle, indexed by <see cref="ComboRank"/>
        /// (every <see cref="ComboEndedEvent"/>); a win's <see cref="ComboBonus"/> reads it.</summary>
        public int[] ComboRanks = new int[(int)ComboRank.SSS + 1];
        /// <summary>Hero class → combo points earned as a pincer attacker / as a supporter, summed over every combo window.</summary>
        public Dictionary<string, int> ComboAttackerPoints = new Dictionary<string, int>();
        public Dictionary<string, int> ComboSupporterPoints = new Dictionary<string, int>();
        /// <summary>§25.20 (GG-T1301): fighting together per commanded hero pair, keyed "a|b" (class ids, lower case, sorted
        /// ordinal, as Meta's Bonds.PairKey): +1 per hero pincer both were part of and +1 each time one healed, shielded,
        /// buffed, revived or Guarded the other. Raw counts; the meta layer applies the per-battle cap.</summary>
        public Dictionary<string, int> PairCredits = new Dictionary<string, int>();
        /// <summary>GG-T2686 (§34.7.1): hero class → true wounds taken from tagged enemy skills this battle (no knock-out);
        /// the meta layer adds them to the hero on commit, beside the knock-out wound.</summary>
        public Dictionary<string, int> TrueWounds = new Dictionary<string, int>();
        /// <summary>GG-T2858: the clutch plays earned this battle (hero class, move), already capped at
        /// <see cref="Convergence.Core.Rules.Formulas.ClutchPlaysPerBattle"/>; the meta layer pays each one's XP.</summary>
        public List<(string HeroClass, ClutchPlay Play)> ClutchPlays = new List<(string, ClutchPlay)>();
        /// <summary>GG-T3537 (GG-T3270, epic GG-T3238 decision 19): hero class → supporter passive id (passives.json) → times
        /// that hero lent it and it did something (Capped announcements are not counted). Bumped by PerformSupport; a pure
        /// counter for Telemetry and the meta layer, no rule reads it.</summary>
        public Dictionary<string, Dictionary<string, int>> PassiveGrants = new Dictionary<string, Dictionary<string, int>>();

        private static Dictionary<string, List<string>> CloneListMap(Dictionary<string, List<string>> map)
        {
            var copy = new Dictionary<string, List<string>>();
            foreach (var kv in map) copy[kv.Key] = new List<string>(kv.Value);
            return copy;
        }

        private static Dictionary<string, Dictionary<string, int>> CloneCountMap(Dictionary<string, Dictionary<string, int>> map)
        {
            var copy = new Dictionary<string, Dictionary<string, int>>();
            foreach (var kv in map) copy[kv.Key] = new Dictionary<string, int>(kv.Value);
            return copy;
        }

        private static Dictionary<string, Dictionary<EquipmentSlot, int>> CloneArmorMap(Dictionary<string, Dictionary<EquipmentSlot, int>> map)
        {
            var copy = new Dictionary<string, Dictionary<EquipmentSlot, int>>();
            foreach (var kv in map) copy[kv.Key] = new Dictionary<EquipmentSlot, int>(kv.Value);
            return copy;
        }

        public BattleResults Clone()
        {
            return new BattleResults
            {
                Coins = Coins, Xp = Xp, ActionsTaken = ActionsTaken, TicksElapsed = TicksElapsed, CoinsSpent = CoinsSpent,
                TurnsEnded = TurnsEnded, ActionsAtTurnEnd = ActionsAtTurnEnd, Rounds = Rounds, HeroTurns = HeroTurns, PlateClangs = PlateClangs,
                BestComboRank = BestComboRank, BestComboScore = BestComboScore, ComboRanks = (int[])ComboRanks.Clone(),
                ComboAttackerPoints = new Dictionary<string, int>(ComboAttackerPoints),
                ComboSupporterPoints = new Dictionary<string, int>(ComboSupporterPoints),
                PairCredits = new Dictionary<string, int>(PairCredits),
                TrueWounds = new Dictionary<string, int>(TrueWounds),
                ClutchPlays = new List<(string, ClutchPlay)>(ClutchPlays),
                Items = new Dictionary<string, int>(Items),
                Kills = new Dictionary<string, int>(Kills),
                Seen = new HashSet<string>(Seen),
                ItemsConsumed = new Dictionary<string, int>(ItemsConsumed),
                WeaponDurability = new Dictionary<string, int>(WeaponDurability),
                ArmorDurability = CloneArmorMap(ArmorDurability),
                BrokenWeapons = CloneListMap(BrokenWeapons),
                BrokenArmors = CloneListMap(BrokenArmors),
                PassiveGrants = CloneCountMap(PassiveGrants),
            };
        }
    }

    /// <summary>GG-T2686 (BIBLE §34.7.1): true wounds from enemy skills tagged <see cref="AbilityDef.TrueWound"/>. A tagged
    /// hit that takes HP off one of the party's own heroes (not a guest or a visitor) and leaves it standing marks a wound
    /// in <see cref="BattleResults.TrueWounds"/>; a blow that knocks it out is the knock-out's wound instead. Deterministic
    /// (no Rng), so a replay marks the same wounds.</summary>
    public static class SkillWounds
    {
        /// <summary>Skill wounds a hero can take in one battle (owner-delegated call, GG-T2686): one, so a long fight
        /// against a bleeder can't floor a hero by itself; a knock-out in the same battle still adds its own.</summary>
        public const int PerBattle = 1;

        /// <summary>Marks a wound on <paramref name="t"/> when <paramref name="a"/>'s hit from <paramref name="caster"/>
        /// took HP off it (<paramref name="hpBefore"/> is its HP before the hit) and it stands. True when it took one.</summary>
        public static bool Take(BattleState s, Unit caster, AbilityDef a, Unit t, int hpBefore)
        {
            if (!Wounds(s, caster, a, t, hpBefore)) return false;
            s.Results.TrueWounds.TryGetValue(t.Def.Id, out var n);
            s.Results.TrueWounds[t.Def.Id] = n + 1;
            return true;
        }

        /// <summary>Would <paramref name="a"/>'s hit wound <paramref name="t"/>? Marks nothing.</summary>
        public static bool Wounds(BattleState s, Unit caster, AbilityDef a, Unit t, int hpBefore)
        {
            if (s == null || a == null || !a.TrueWound || t == null || caster == null) return false;
            if (!t.IsHero || t.IsGuest || t.IsVisitor || !t.Alive || t.Hp >= hpBefore) return false;
            if (caster.Team == t.Team) return false;
            return !s.Results.TrueWounds.TryGetValue(t.Def.Id, out var n) || n < PerBattle;
        }
    }

    public enum MovableKind { Amplifier }

    /// <summary>A pickup lying on a tile (§13.3.1). Doesn't block; the first hero to enter the tile collects it.</summary>
    public sealed class Pickup
    {
        public int Id;
        public string PickupId;
        public Coord At;
        public int ActionsLeft;
        public Pickup Clone() => (Pickup)MemberwiseClone();
    }

    /// <summary>A pushable board object (§1.1.2). Occupies its tile; displaced like an actor; never an attacker or a target.</summary>
    public sealed class MovableTile
    {
        public MovableKind Kind;
        public Coord Pos;
        /// <summary>The amplifier's charge left (§1.2.6, GG-T2424): one drains per amplified sequence; gone at 0.</summary>
        public int Charge;
        public MovableTile Clone() => (MovableTile)MemberwiseClone();
    }

    /// <summary>A delayed mid-wave spawn (§14.8), queued at wave start and resolved once the clock reaches its trigger tick.</summary>
    public sealed class PendingSpawn
    {
        public int Wave;
        public SpawnDef Spawn;
        public long TriggerClock;
        public bool Consumed;
        public PendingSpawn Clone() => (PendingSpawn)MemberwiseClone();
    }

    public sealed class BattleState
    {
        public ContentDb Content;
        public StageDef Stage;
        public int RecommendedLevel = 1;
        public int NewGamePlus;
        /// <summary>The difficulty dial (GG-T309), copied from <see cref="BattleSetup.Difficulty"/>.</summary>
        public int Difficulty;
        /// <summary>The turn mode (§2.13, GG-T767), copied from <see cref="BattleSetup.TurnMode"/>; Clone()'s shallow copy keeps it.</summary>
        public TurnMode TurnMode;
        /// <summary>The action economy (GG-T3339), copied from <see cref="BattleSetup.ActionEconomy"/>; Clone()'s shallow copy keeps it.</summary>
        public ActionEconomy ActionEconomy;
        /// <summary>GG-T794 (§2.13.2): the current round under UnmovedThisRound, from 1; <c>TurnRules.ResetTurn</c> bumps it
        /// when every able hero has acted (or a new wave begins). Stays 1 in other modes. Clone()'s shallow copy keeps it.</summary>
        public int Round = 1;
        /// <summary>GG-T1074 (§2.13.3): under HeroTimeline, the commanded hero whose own turn icon has arrived and who
        /// alone may act now; -1 with none (other modes, or the clock running on between hero turns). Set as the icon
        /// arrives, cleared as its action resolves. Clone()'s shallow copy keeps it.</summary>
        public int ActiveHeroId = -1;
        /// <summary>GG-T321: heroes the party fielded (<see cref="BattleSetup.Party"/>); enemy strength scales with it
        /// (<see cref="BattleEngine.PartyScale"/>).</summary>
        public int PartySize;
        /// <summary><see cref="BattleSetup.FoeHp"/> and <see cref="BattleSetup.FoeStrike"/> (GG-T3790).</summary>
        public float FoeHp = 1f, FoeStrike = 1f;
        /// <summary>Banked gold going in (<see cref="BattleSetup.Purse"/>); what's left is Purse − Results.CoinsSpent.</summary>
        public int Purse;
        /// <summary>The class of the wanderer met this battle (GG-T342), or null.</summary>
        public string Wanderer;
        // Setup-only inputs a later wave still needs (copied from BattleSetup in BattleRunner.Setup). They live here, not on
        // the runner, because BattleEngine.Apply builds a fresh runner per command. Never mutated after setup, so
        // Clone()'s shallow copy may share them.
        /// <summary>The rolled wanderer spec (<see cref="BattleSetup.Wanderer"/>); spawns when its wave arrives.</summary>
        public WandererSpec WandererSpec;
        /// <summary><see cref="BattleSetup.ExcludedGuests"/>: guest/recruitable/wanderer classes that must not appear.</summary>
        public HashSet<string> ExcludedGuests = new HashSet<string>();
        /// <summary><see cref="BattleSetup.UnlockedSlots"/>: bar slots a mid-battle guest/recruitable/wanderer is built with.</summary>
        public int UnlockedSlots = 2;
        /// <summary><see cref="BattleSetup.Permadeath"/>.</summary>
        public bool Permadeath;
        /// <summary><see cref="BattleSetup.Cohesion"/>, copied at setup (GG-T1308).</summary>
        public Dictionary<string, int> Cohesion = new Dictionary<string, int>();
        public Rng Rng;
        /// <summary>GG-T1774: the battle's seed (<see cref="BattleSetup.Seed"/>), for rolls kept off <see cref="Rng"/>'s stream (a foe's breed).</summary>
        public int Seed;
        public List<Unit> Units = new List<Unit>();
        public List<TimelineEntry> Timeline = new List<TimelineEntry>();
        public List<Trap> Traps = new List<Trap>();
        public List<Pickup> Pickups = new List<Pickup>();
        public int NextPickupId = 1;

        public Pickup PickupAt(Coord c)
        {
            foreach (var p in Pickups) if (p.At == c) return p;
            return null;
        }
        /// <summary>
        /// Movable tile objects (§1.1.2): they occupy a tile like an actor — nothing spawns or lands on them — but anyone
        /// can push them around exactly like an actor. Physical blocks (<see cref="Blocks"/>) are the immovable kind.
        /// </summary>
        public List<MovableTile> Movables = new List<MovableTile>();

        public MovableTile MovableAt(Coord c)
        {
            foreach (var m in Movables) if (m.Pos == c) return m;
            return null;
        }

        /// <summary>The Power Amplifier's tile, if one is on the board (§1.2.6). Setting it places/moves/removes it.</summary>
        public Coord? Amplifier
        {
            get { foreach (var m in Movables) if (m.Kind == MovableKind.Amplifier) return m.Pos; return null; }
            set
            {
                var amp = Movables.Find(m => m.Kind == MovableKind.Amplifier);
                if (!value.HasValue) { if (amp != null) Movables.Remove(amp); return; }
                if (amp == null) Movables.Add(new MovableTile { Kind = MovableKind.Amplifier, Pos = value.Value, Charge = 1 });
                else amp.Pos = value.Value;
            }
        }

        /// <summary>GG-T3847 (§1.2.6, owner 2026-12-26: "any linear adjacent at any tiles away with no intervening tiles"):
        /// is <paramref name="u"/> in line with the Power Amplifier: in its row or column, at any distance, with no unit
        /// and no wall between them? A pickup, trap or ground mark lying in the line doesn't break it. Shared by the
        /// rule and the move preview.</summary>
        public bool InLineWithAmplifier(Unit u)
        {
            if (u == null || !u.OnBoard || !(Amplifier is Coord amp)) return false;
            foreach (var d in Coord.Cardinals)
                for (var c = amp + d; Walkable(c); c = c + d)
                {
                    var occ = UnitAt(c);
                    if (occ == u) return true;
                    if (occ != null) break;
                }
            return false;
        }

        /// <summary>The amplifier's charge left (GG-T2424), 0 with none on the board. A newly placed one holds 1.</summary>
        public int AmplifierCharge
        {
            get { foreach (var m in Movables) if (m.Kind == MovableKind.Amplifier) return m.Charge; return 0; }
            set { foreach (var m in Movables) if (m.Kind == MovableKind.Amplifier) m.Charge = value; }
        }

        /// <summary>Free for something new to appear (spawn, wave, reinforcement, egg, guest, recruitable, snake segment,
        /// blink/burrow surfacing, revive, trap, trail): walkable, no unit, and no board item — no movable tile and, since
        /// GG-T227, no pickup either (owner: "make sure nothing spawns on a tile that's already occupied").</summary>
        public bool FreeForSpawn(Coord c) => Walkable(c) && UnitAt(c) == null && ItemFree(c);

        /// <summary>Free for a unit already on the board to be pushed/pulled/stepped onto (Pull, Step back, knockback beyond):
        /// walkable, no unit, no movable. A pickup doesn't stop it — a hero collects it on entry (§13.3.1).</summary>
        public bool FreeToEnter(Coord c) => Walkable(c) && UnitAt(c) == null && MovableAt(c) == null;

        /// <summary>GG-T3410: <see cref="FreeToEnter"/> for <paramref name="u"/> being moved there: a floater is carried over a
        /// hole (<see cref="WalkableFor"/>). Every shove, pull, magnet and rule drag, and the bot's previews of them, ask here.</summary>
        public bool FreeToEnterFor(Coord c, Unit u) => WalkableFor(c, u) && UnitAt(c) == null && MovableAt(c) == null;

        /// <summary>No board item on the tile: no pickup and no movable tile (§1.1.3, GG-T129 — at most one item per tile, ever).</summary>
        public bool ItemFree(Coord c) => PickupAt(c) == null && MovableAt(c) == null;

        /// <summary>Free for a new board item to appear (a pickup drop, the Power Amplifier): walkable, nobody standing
        /// there, no trap, and no other item (§1.1.3, GG-T129). Every item placement goes through this one check.</summary>
        public bool FreeForItem(Coord c) => Walkable(c) && UnitAt(c) == null && TrapAt(c) == null && ItemFree(c);
        /// <summary>The party mana pool (§3.1.0, GG-LAW-6): one integer of points, 0..<see cref="BattleConfig.PartyAbilityCurrencyCapacity"/>,
        /// belonging to the party rather than a hero or a spell.</summary>
        public int PartyAbilityCurrency;
        public int Wave;
        /// <summary>Delayed mid-wave spawns (§14.8) queued by <c>SpawnWave</c>, resolved as the clock reaches their trigger tick.</summary>
        public List<PendingSpawn> PendingSpawns = new List<PendingSpawn>();
        /// <summary>This battle's bounty targets (§22.4, GG-T431): which have spawned and which have fallen.</summary>
        public List<BountyMark> Bounties = new List<BountyMark>();
        public BattlePhase Phase = BattlePhase.PlayerInput;
        public int NextUnitId = 1;
        public int NextEntryId = 1;
        public long Clock;
        /// <summary>Seconds of drag timer left at the last hero drop (the time bank, §3.1.8).</summary>
        public float PendingTimeBankSeconds;
        public BattleResults Results = new BattleResults();
        /// <summary>The hero combo of the current window (§1.2.8, GG-T849).</summary>
        public ComboTracker Combo = new ComboTracker();
        /// <summary>Signed party tempo effects (GG-T268, §2.11): hero haste adds, Slow on heroes subtracts; they stack.</summary>
        public List<TempoEffect> Tempo = new List<TempoEffect>();
        /// <summary>GG-T311 (§2.0): forced Guards in a row (no action fitted the gap, or a tight window given up whole). Each slows every enemy
        /// icon by one tempo step (<see cref="BattleEngine.EnemyTempoMultiplier"/>), capped at BattleConfig.RallyMaxStacks,
        /// so a lock of too-short gaps always opens; the next hero action resets it.</summary>
        public int Rally;
        /// <summary>§9.2.2 (GG-T1465): orders issued in wave <see cref="OrdersSpentWave"/>. Charges come back with each wave, so
        /// a wave other than that one has all of <see cref="BattleConfig.OrderChargesPerWave"/>.</summary>
        public int OrdersSpent;
        public int OrdersSpentWave = -1;
        /// <summary>GG-T3685 (BIBLE 22.10): the clock when the lone hero's count began (it was left alone, a wave arrived, or a foe
        /// last fell or lost plate), -1 with none running; whether it has been warned, and the tired turns it has paid for.</summary>
        public long LoneQuietSince = -1;
        public bool LoneWarned;
        public int LoneTiredTurns;
        /// <summary>Orders the party may still issue this wave.</summary>
        public int OrderCharges => OrdersSpentWave == Wave ? System.Math.Max(0, BattleConfig.OrderChargesPerWave - OrdersSpent) : BattleConfig.OrderChargesPerWave;
        /// <summary>The foe the Focus order marked (-1: none) and the party turns its mark has left.</summary>
        public int FocusId = -1;
        public int FocusTurnsLeft;

        public int NetTempo
        {
            get { int t = 0; foreach (var e in Tempo) t += e.Amount; return t; }
        }

        public bool IsOver => Phase != BattlePhase.PlayerInput;
        /// <summary>GG-T542: the guided first battle (<see cref="BattleSetup.Tutorial"/>): <see cref="TutorialSceneCommand"/> is accepted.</summary>
        public bool Tutorial;

        /// <summary>Per-battle override of <see cref="BattleEngine.StrictTiles"/> (null = follow it) — lets one test
        /// exercise the release self-heal while the rest of the suite runs strict (GG-T97).</summary>
        public bool? StrictTilesOverride;

        public Unit UnitById(int id)
        {
            foreach (var u in Units) if (u.Id == id) return u;
            return null;
        }

        public Unit UnitAt(Coord c)
        {
            foreach (var u in Units) if (u.Alive && u.Occupies(c)) return u;
            return null;
        }

        public static bool InBounds(Coord c) => c.X >= 0 && c.X < BattleConfig.Cols && c.Y >= 0 && c.Y < BattleConfig.Rows;

        /// <summary>GG-T3498: the terrain of tile <paramref name="c"/> (the stage's <see cref="StageDef.Terrain"/>, else Normal),
        /// for Info mode to name. No rule reads it: terrain has no gameplay effect yet.</summary>
        public TerrainType TerrainAt(Coord c) => Terrain.At(Stage, c);

        /// <summary>Physical blocks on this board (from the stage). Immutable during a battle, so clones share it.</summary>
        public HashSet<Coord> Blocks = new HashSet<Coord>();

        /// <summary>A wall: a stage block or a landed Somnolith shard (§14.26, GG-T3123: "it's a wall as far as rules are
        /// concerned"). Movement, displacement, spawns, pincer and shard lines and line of sight all ask this.</summary>
        public bool IsBlock(Coord c)
        {
            if (Blocks.Contains(c)) return true;
            foreach (var sh in Shards) if (sh.Landed && sh.At == c) return true;
            return false;
        }

        /// <summary>Somnolith shards on the board (§14.26, GG-T3111), telegraphed and landed, in drop order.</summary>
        public List<Shard> Shards = new List<Shard>();
        public int NextShardId;
        /// <summary>The setup's <see cref="BattleSetup.ShardRegion"/>.</summary>
        public int ShardRegion;

        /// <summary>Region rules in play (GG-T359): painted tiles, anchors, flags. A blocking tile state is a block too.</summary>
        public RegionState Region = new RegionState();

        /// <summary>The collider check: on the board, not a wall (<see cref="IsBlock"/>: a stage block or a landed shard) and
        /// not a blocking region tile (GG-T359). Every enter/land/displace/spawn goes through it.</summary>
        public bool Walkable(Coord c) => InBounds(c) && !IsBlock(c) && !Region.BlocksAt(c);

        /// <summary><see cref="Walkable"/> for <paramref name="u"/>: a one-tile Floating unit (GG-T859) may also hover over an
        /// open hole (a <see cref="TileStateDef.Pit"/> mark) - it passes over it and never falls while it floats.</summary>
        public bool WalkableFor(Coord c, Unit u)
        {
            if (Walkable(c)) return true;
            if (u == null || !u.IsFloating || u.IsMultiTile || !InBounds(c) || IsBlock(c)) return false;
            var m = Region.At(c);
            return m != null && (Content?.TryTileState(m.State)?.Pit ?? false);
        }

        public IEnumerable<Unit> Living(Team team)
        {
            foreach (var u in Units) if (u.Alive && u.Team == team) yield return u;
        }

        /// <summary>GG-T3411: the tile <paramref name="open"/> accepts nearest <paramref name="near"/> (Manhattan; ties to the
        /// lower row, then the lower column), or null. Every "nearest free tile" scan (a revive, a spawn, a shoved item or
        /// movable, a crush survivor, an echo) asks here.</summary>
        public static Coord? NearestTile(Coord near, System.Func<Coord, bool> open)
        {
            Coord? best = null; int bestD = int.MaxValue;
            for (int y = 0; y < BattleConfig.Rows; y++)
                for (int x = 0; x < BattleConfig.Cols; x++)
                {
                    var c = new Coord(x, y);
                    if (!open(c)) continue;
                    int d = c.Manhattan(near);
                    if (d < bestD) { bestD = d; best = c; }
                }
            return best;
        }

        /// <summary>GG-T3417: the unit <paramref name="pick"/> accepts at the smallest <paramref name="distance"/>, ties to the
        /// lowest id (so list order never decides); null when none qualifies. Every "nearest foe / swap / target" asks here.</summary>
        public Unit Nearest(System.Func<Unit, bool> pick, System.Func<Unit, int> distance)
        {
            Unit best = null; int bestD = int.MaxValue;
            foreach (var o in Units)
            {
                if (!pick(o)) continue;
                int d = distance(o);
                if (d < bestD || (d == bestD && best != null && o.Id < best.Id)) { best = o; bestD = d; }
            }
            return best;
        }

        public List<Unit> LivingList(Team team)
        {
            var l = new List<Unit>();
            foreach (var u in Units) if (u.Alive && u.Team == team) l.Add(u);
            return l;
        }

        public TimelineEntry TurnEntryOf(int unitId)
        {
            foreach (var e in Timeline) if (e.Kind == TimelineKind.Turn && e.OwnerId == unitId) return e;
            return null;
        }

        public TimelineEntry CastEntryOf(int unitId)
        {
            foreach (var e in Timeline) if (e.Kind == TimelineKind.Cast && e.OwnerId == unitId) return e;
            return null;
        }

        public int HeroCastsInFlight
        {
            get
            {
                int n = 0;
                foreach (var e in Timeline) if (e.Kind == TimelineKind.Cast && e.CasterTeam == Team.Hero) n++;
                return n;
            }
        }

        public Trap TrapAt(Coord c)
        {
            foreach (var t in Traps) if (t.At == c) return t;
            return null;
        }

        /// <summary>The spell in <paramref name="slot"/> of <paramref name="h"/>'s bar when it costs mana (an unlocked Spell
        /// slot with a cost), else null (§3.1.0).</summary>
        public AbilityDef MeteredSpell(Unit h, int slot)
        {
            if (h == null || slot < 0 || slot >= h.Bar.Count || slot >= h.UnlockedSlots) return null;
            var sl = h.Bar[slot];
            if (sl.IsEmpty || sl.IsItem) return null;
            var a = Content?.TryAbility(sl.AbilityId);
            return a != null && a.Kind == AbilityKind.Spell && a.Cost > 0 ? a : null;
        }

        /// <summary>The slot's price from the party pool: the spell's cost x <see cref="BattleConfig.AbilityCurrencyPointsPerCost"/>; 0
        /// for a slot that isn't a costed spell.</summary>
        public int SpellPrice(Unit h, int slot)
        {
            if (!BattleConfig.AbilityCurrencyEnabled) return 0; // GG-T3627: the team bar is off; spells cost Life (LifeRules)
            var a = MeteredSpell(h, slot);
            return a == null ? 0 : a.Cost * BattleConfig.AbilityCurrencyPointsPerCost;
        }

        /// <summary>The slot's spell can be paid: the pool holds at least its price (§3.1.0).</summary>
        public bool SpellReady(Unit h, int slot) => PartyAbilityCurrency >= SpellPrice(h, slot);

        /// <summary>GG-T3340: what using the slot takes from the pool. Momentum: every live menu action (gear move, innate,
        /// skill, spell or item) costs <see cref="TurnRules.AbilityCurrencyPrice"/> segments; Today: <see cref="SpellPrice"/>.</summary>
        public int SlotPrice(Unit h, int slot)
        {
            if (!BattleConfig.AbilityCurrencyEnabled) return 0; // GG-T3627: the team bar is off
            if (!TurnRules.UsesAbilityCurrency(this)) return SpellPrice(h, slot);
            if (h == null || slot < 0 || slot >= h.Bar.Count || h.Bar[slot].IsEmpty || Content == null) return 0;
            return TurnRules.AbilityCurrencyPrice(this, BattleRunner.AbilityForSlot(Content, h.Bar[slot], h)) * BattleConfig.AbilityCurrencySegmentPoints;
        }

        /// <summary>GG-T3434: the points a price can draw on. SharedBar: whole segments only, the partial segment never pays
        /// (<see cref="TurnRules.Spendable"/>); Today: the whole pool.</summary>
        public int SpendableAbilityCurrency => TurnRules.Spendable(this, PartyAbilityCurrency);

        /// <summary>GG-T3434: the pool can pay <paramref name="price"/> points.</summary>
        public bool CanAfford(int price) => SpendableAbilityCurrency >= price;

        /// <summary>GG-T3434: takes <paramref name="price"/> from the pool and returns the points that left it. Under SharedBar
        /// any spend also drains the partial segment (6.7 segments, cast 6: 0 left); a 0 price spends nothing.</summary>
        public int PayAbilityCurrency(int price)
        {
            if (price <= 0) return 0;
            int before = PartyAbilityCurrency;
            SetPartyAbilityCurrency(SpendableAbilityCurrency - price);
            return before - PartyAbilityCurrency;
        }

        /// <summary>The pool's capacity in points (<see cref="TurnRules.PoolCapacity"/>).</summary>
        public int PartyAbilityCurrencyCapacity => TurnRules.PoolCapacity(this);

        /// <summary>The pool is at capacity: earning stops (§3.1.0).</summary>
        public bool PartyAbilityCurrencyFull => PartyAbilityCurrency >= PartyAbilityCurrencyCapacity;

        /// <summary>Sets the pool, clamped to 0..capacity.
        /// GG-T3627: held at 0 while the team bar is off, so no source fills it.</summary>
        public void SetPartyAbilityCurrency(int points) =>
            PartyAbilityCurrency = !BattleConfig.AbilityCurrencyEnabled ? 0 : System.Math.Max(0, System.Math.Min(PartyAbilityCurrencyCapacity, points));

        public BattleState Clone()
        {
            var s = (BattleState)MemberwiseClone();
            s.Rng = Rng.Clone();
            s.Units = new List<Unit>(Units.Count);
            foreach (var u in Units) s.Units.Add(u.Clone());
            s.Timeline = new List<TimelineEntry>(Timeline.Count);
            foreach (var e in Timeline) s.Timeline.Add(e.Clone());
            s.Movables = new List<MovableTile>(Movables.Count);
            foreach (var m in Movables) s.Movables.Add(m.Clone());
            s.Traps = new List<Trap>(Traps.Count);
            foreach (var t in Traps) s.Traps.Add(t.Clone());
            s.Pickups = new List<Pickup>(Pickups.Count);
            foreach (var p in Pickups) s.Pickups.Add(p.Clone());
            s.PendingSpawns = new List<PendingSpawn>(PendingSpawns.Count);
            foreach (var p in PendingSpawns) s.PendingSpawns.Add(p.Clone());
            s.Bounties = Bounties.ConvertAll(b => b.Clone());
            s.Results = Results.Clone();
            s.Combo = Combo.Clone();
            s.Tempo = new List<TempoEffect>(Tempo.Count);
            foreach (var t in Tempo) s.Tempo.Add(t.Clone());
            s.Region = Region.Clone();
            s.Shards = Shards.ConvertAll(sh => sh.Clone());
            return s;
        }

        /// <summary>GG-T2362: the narrow copy a move preview walks on (<see cref="BattleEngine.PreviewMove"/>). A PreviewOnly
        /// walk moves units and movable tiles and may drop a movable, and writes nothing else, so only those are copied
        /// (units shallowly); the rest is shared with this state and must not be written through the copy.</summary>
        public BattleState CloneForMovePreview()
        {
            var s = (BattleState)MemberwiseClone();
            s.Rng = Rng.Clone();
            s.Units = new List<Unit>(Units.Count);
            foreach (var u in Units) s.Units.Add(u.ShallowClone());
            s.Movables = new List<MovableTile>(Movables.Count);
            foreach (var m in Movables) s.Movables.Add(m.Clone());
            return s;
        }
    }

    /// <summary>One stacking party tempo effect: +N slows every enemy turn icon, −N speeds them (GG-T268).</summary>
    public sealed class TempoEffect
    {
        public string Source;
        public int Amount;
        public int TurnsLeft;
        /// <summary>Skips the turn boundary of the command that applied it, so "N turns" means N turns after this one.</summary>
        public bool Fresh = true;
        public TempoEffect Clone() => (TempoEffect)MemberwiseClone();
    }
}
