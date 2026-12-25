using System;
using System.Collections.Generic;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>
    /// One save slot (bible §15). Plain data, JSON-serialized by the app's save store.
    /// One shape, <see cref="CurrentVersion"/>: no save is migrated (GG-T2942); <see cref="SaveSync"/> null-fills and syncs it on load.
    /// </summary>

    /// <summary>GG-T2675 (§34.4): a camp placed on a region's list (<see cref="SaveData.Camps"/>).</summary>
    public sealed class PlacedCamp
    {
        public string Region;
        /// <summary>The <see cref="Progression.EntryKey"/> of the entry the camp follows; "" = the region's start.</summary>
        public string After = "";
    }

    /// <summary>GG-T2846: a road fight launched but not yet settled, kept on <see cref="RoadSave.Fight"/> so closing the app
    /// mid-fight loses nothing: on load <see cref="RoadBattles.Resume"/> rebuilds the same battle (its rolls are deterministic).</summary>
    public sealed class RoadFightSave
    {
        public string DotId = "";
        public bool SetPiece;
        /// <summary>The arrival that sprang it was right after a wipe (an encounter's input).</summary>
        public bool AfterWipe;
        /// <summary>GG-T2993: the link of a hunting chain (0 = the encounter that sprang; 1+ = Keep hunting's waves).</summary>
        public int Chain;
        /// <summary>GG-T2993: the road arrival the chain began on (keys its deterministic rolls).</summary>
        public int Visit;
        /// <summary>GG-T3809: the library battle a road meeting started (null = an encounter or set piece), and what a win pays.</summary>
        public string BattleId;
        public string Reward;
        public int RewardCount;
    }

    /// <summary>GG-T2817 (§34.4): the party's place on one region's road (<see cref="RegionRoad"/>), beside
    /// <see cref="SaveData.RegionReach"/> (which the entry screens still read). Ids are <see cref="RegionRoad"/> position ids: a
    /// major's <see cref="RoadMajor.Key"/> or a dot's <see cref="RoadDot.Id"/>; "" is the region's start.</summary>
    public sealed class RoadSave
    {
        /// <summary>Where the party stands: a major key or a dot id; "" = the region's start (before its first position).</summary>
        public string At = "";
        /// <summary>Dots ever stepped on (Gather and Grind dots stay revisitable; their payouts are not stored here).</summary>
        public HashSet<string> Visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Set-piece dots ever won: they no longer gate the road.</summary>
        public HashSet<string> Won = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>The dot a Camp Kit made camp on (a mini waypoint); null = none. Resting there again is free.</summary>
        public string Camp;
        /// <summary>The latest road checkpoint (a Settlement reached, a set piece won, a camp made): a wipe returns the party
        /// here. null = none yet: the region's checkpoint entry (<see cref="SaveData.RegionCheckpoint"/>), else its start.</summary>
        public string Checkpoint;
        /// <summary>GG-T2818: dots whose one-time payout is taken (<see cref="RoadStops"/>): a Treasure opened, a SideQuest
        /// offered, a Mystery dot's skill find rolled. Gather and Grind keep paying (see <see cref="Harvested"/>).</summary>
        public HashSet<string> Paid = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>GG-T2818: dot arrivals on this road so far (<see cref="RoadStops.Reach"/>): the clock Gather and Grind
        /// dots regrow by.</summary>
        public int Steps;
        /// <summary>GG-T2818: each Gather or Grind dot's <see cref="Steps"/> when it last paid.</summary>
        public Dictionary<string, int> Harvested = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        /// <summary>GG-T2846: the last road fight on this road wiped the party: the next arrival passes rightAfterWipe.</summary>
        public bool AfterWipe;
        /// <summary>GG-T2846: the road fight under way (null = none); resumed or settled on load.</summary>
        public RoadFightSave Fight;
        /// <summary>GG-T2993: meat taken home (as Food) in the hunting chain under way, against
        /// <see cref="RoadBattles.CarryLimit"/>; a new chain starts it at 0.</summary>
        public int ChainMeat;
        /// <summary>GG-T2885: prologue stops passed on this road (greenvalley's approach), by dot id ("Stage:prologue-vault",
        /// "Cutscene:prologue-learn-sunder"; <see cref="RegionRoad.PassPrologue"/>). Additive: save v41 kept.</summary>
        public HashSet<string> Prologue = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>GG-T2980 (owner): spaces (dot ids, stage keys) where the party beat foes since its last rest: an ambush
        /// there is rare (<see cref="RegionRoad.QuelledAmbushChance"/>) until a rest at a camp or settlement clears them all.</summary>
        public HashSet<string> Quelled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>GG-T2621: one request's progress (<see cref="SaveData.Requests"/>).</summary>
    public sealed class RequestSave
    {
        /// <summary>The item asked for, copied from the <see cref="RequestDef"/> at the meeting so crafting can hold it back
        /// without the content.</summary>
        public string Item;
        /// <summary>The hero took the item and joined: the request is done.</summary>
        public bool Joined;
    }

    public sealed class SaveData
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;
        public string Name = "Lightbearer";
        /// <summary>The player's own name (GG-T1342): what <see cref="Commander.Name"/> and the {commander} text token say.</summary>
        public string CommanderName;
        /// <summary>GG-T2127: the Commander's pronouns; story text says them through the pronoun tokens
        /// (<see cref="Commander.Fill"/>). GG-T2189: no longer asked (the Commander
        /// has no portrait and no look to pick), so every save is they/them unless hand-edited.</summary>
        public CommanderPronouns CommanderPronouns = CommanderPronouns.TheyThem;
        public DateTime CreatedUtc = DateTime.UtcNow;
        public DateTime UpdatedUtc = DateTime.UtcNow;
        public double PlaySeconds;
        /// <summary>GG-T2947: the storyline and chapter StorylineRunner.Enter last made the running ones (null: none, or
        /// between chapters); Continue and a slot Load put them back.</summary>
        public string StorylineId, ChapterId;

        public int Gold;
        public int LifetimeCoins;
        /// <summary>Campaign index of the furthest cleared stage (-1 = none).</summary>
        public int HighestClearedStage = -1;
        public HashSet<string> ClearedStages = new HashSet<string>();
        public HashSet<string> SeenCrawls = new HashSet<string>();
        /// <summary>Story flags set by dialogue (§27.1, GG-T117) — the same idea as SeenCrawls. A joined Camp NPC
        /// is the flag "npc:&lt;id&gt;" (JoinNpc), which ClearFlag can't touch.</summary>
        public HashSet<string> Flags = new HashSet<string>();
        /// <summary>Dialogue ids played to the end: story beats never replay; Talk dialogues marked Once don't either.</summary>
        public HashSet<string> SeenDialogues = new HashSet<string>();
        public string LastStage;
        /// <summary>GG-T2607 (§34.2): story-beat entries (Dialogue, Crawl, Cutscene) seen, by <see cref="Progression.EntryKey"/>.
        /// Ever-seen: a checkpoint reset never empties it (only New Game+ does).</summary>
        public HashSet<string> SeenEntries = new HashSet<string>();
        /// <summary>GG-T2607 (§34.4): what is open now, per region: region id → the <see cref="Progression.EntryKey"/> of the
        /// furthest entry passed this run ("" = none; entries open through the one after it). A camp or settlement rest or a
        /// wipe moves it back (<see cref="Progression.Relock"/>); what was ever cleared or seen is kept apart, in
        /// <see cref="ClearedStages"/> and <see cref="SeenEntries"/>. A region with no value reads its frontier from what it ever
        /// cleared.</summary>
        public Dictionary<string, string> RegionReach = new Dictionary<string, string>();
        /// <summary>GG-T2675 (§34.4): camps placed, each a region and the <see cref="Progression.EntryKey"/> of the entry it
        /// follows; <see cref="Checkpoints.Entries"/> merges them into the region's list as Camping entries. Kept through
        /// resets.</summary>
        public List<PlacedCamp> Camps = new List<PlacedCamp>();
        /// <summary>GG-T2675 (§34.4): per region, the <see cref="Progression.EntryKey"/> of the camp or settlement last rested
        /// at, the checkpoint a wipe falls back to. A region with none falls back to its start.</summary>
        public Dictionary<string, string> RegionCheckpoint = new Dictionary<string, string>();
        /// <summary>GG-T2817 (§34.4): per region id, the party's road state (<see cref="RoadSave"/>): position, visited dots,
        /// won set pieces, camp dot, latest checkpoint. A region with none stands at its start.</summary>
        public Dictionary<string, RoadSave> Roads = new Dictionary<string, RoadSave>(StringComparer.OrdinalIgnoreCase);

        public List<HeroSave> Roster = new List<HeroSave>();
        public List<string> Party = new List<string>();
        public Dictionary<string, int> Inventory = new Dictionary<string, int>();
        public int Recruits;
        /// <summary>Caravan upgrade id → level bought (§25.12).</summary>
        public Dictionary<string, int> Caravan = new Dictionary<string, int>();
        /// <summary>Crafting station id ("blacksmith"/"alchemist") → accumulated XP (§24.6.1, GG-T35).</summary>
        public Dictionary<string, int> StationXp = new Dictionary<string, int>();
        /// <summary>Guest allies lost for good (§25.11) — only ever recorded or honored with <see cref="Permadeath"/> on
        /// (a future Ironman mode); in the normal game it stays empty (GG-T114).</summary>
        public HashSet<string> LostGuests = new HashSet<string>();
        /// <summary>Recipe ids discovered early, before the crafting station reached their tier — by reading a
        /// recipe scroll or first-ever pickup of the recipe's rarest input (§24.6.2, GG-T36). A recipe whose
        /// tier the station has already reached is always discovered regardless of this set.</summary>
        public HashSet<string> DiscoveredRecipes = new HashSet<string>();
        /// <summary>GG-T538: Merchant items this save has bought. One stays on the shelf whatever its stock tier
        /// (<see cref="VendorTiers.OnShelf"/>), so nothing a player once bought goes away.</summary>
        public HashSet<string> ShopBought = new HashSet<string>();
        /// <summary>GG-T2681 (§34.5.4): regional materials settlements have restocked into the caravan vendors, by the station
        /// whose vendor holds them (<see cref="Restock"/>). Kept after leaving: a restock never goes away.</summary>
        public Dictionary<CraftStation, HashSet<string>> Restocked = new Dictionary<CraftStation, HashSet<string>>();
        /// <summary>GG-T2681: settlement ids whose restock the caravan has taken on.</summary>
        public HashSet<string> RestockedFrom = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>GG-T538: Forge and Alchemy recipes this save has made. One stays in its station's list whatever its
        /// progress tier (<see cref="VendorTiers.RecipeOpen"/>).</summary>
        public HashSet<string> CraftedRecipes = new HashSet<string>();
        /// <summary>GG-T2621: requests (<see cref="RequestDef"/>) under way, by request id: present once the hero has been met
        /// at its entry. While one is open its item is held back from crafting (<see cref="Convergence.Meta.Requests.Reserved"/>).</summary>
        public Dictionary<string, RequestSave> Requests = new Dictionary<string, RequestSave>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Spare equipment that has been used: item id → its worn copies (per-instance durability, US-246).</summary>
        public Dictionary<string, List<WornGear>> Worn = new Dictionary<string, List<WornGear>>();
        /// <summary>GG-T3630 (RESOURCE_REWORK decision 8): for a stack item (<see cref="ItemDef.IsStack"/>) <see cref="Inventory"/>
        /// counts stacks, and this lists the uses left of each part-used one; a stack not listed is full. Stacks never merge
        /// or refill. See <see cref="ItemStacks"/>.</summary>
        public Dictionary<string, List<int>> ItemUses = new Dictionary<string, List<int>>();
        /// <summary>GG-T3630: <see cref="ItemStacks.Format"/> once the bag counts stacks; a save written before has none and
        /// reads 0 (<see cref="BeforeLoad"/>), so <see cref="SaveSync.Sync"/> turns its counts into stacks once (<see cref="ItemStacks.Migrate"/>).
        /// A new save starts at the current format (GG-T3663): <see cref="Progression.NewGame"/> already grants stacks.</summary>
        public int ItemFormat = ItemStacks.Format;

        [System.Runtime.Serialization.OnDeserializing]
        private void BeforeLoad(System.Runtime.Serialization.StreamingContext _) => ItemFormat = 0;
        /// <summary>Shattered/broken gear kept as salvage fodder instead of lost outright: item id → count of
        /// Broken copies. Broken pieces can't be equipped or repaired — only scrapped at the Blacksmith (GG-T41).</summary>
        public Dictionary<string, int> Broken = new Dictionary<string, int>();
        /// <summary>Advances once per finished battle; seeds the Merchant's "Used / Bargain" shelf so it
        /// turns over on every return to camp but replays identically from the same save (GG-T38).</summary>
        public int BargainRotation;
        /// <summary>GG-T2570: this rotation's Bargain offers already bought (item ids). Each offer sells once per rotation;
        /// <see cref="Bargains.Rotate"/> empties it. Older saves load it empty.</summary>
        public HashSet<string> BargainsBought = new HashSet<string>();
        /// <summary>Chests opened so far (GG-T301): seeds each chest's roll, so a save replays its chests identically.</summary>
        public int ChestsOpened;
        /// <summary>Themes whose campaign milestone reward has been paid (GG-T301, <see cref="ThemeDef.MilestoneReward"/>).</summary>
        public HashSet<string> Milestones = new HashSet<string>();
        /// <summary>GG-T677: Halcyon-ruin stages whose find has been made (each holds one; <see cref="AbilityCurrencyRewards.AfterVictory"/>).</summary>
        public HashSet<string> RuinFinds = new HashSet<string>();
        /// <summary>GG-T677: Halcyon-ruin rolls made so far: seeds each find/drop roll, so a save replays its rolls identically.</summary>
        public int RuinRolls;
        public bool TutorialDone;
        /// <summary>Camp stations whose first-use tip has been shown (GG-T173, <see cref="CampTips"/>).</summary>
        public HashSet<string> SeenCampTips = new HashSet<string>();
        /// <summary>Bag pieces already shown as upgrades on Heroes › Equip, so the Heroes tab's New badge clears (GG-T2061,
        /// <see cref="AutoEquip.FirstNew"/>).</summary>
        public HashSet<string> SeenGear = new HashSet<string>();
        /// <summary>A `-testmode` throwaway save (GG-T93): enemy levels follow the party (Progression.StageRecommendedLevel).</summary>
        public bool TestMode;
        /// <summary>New Game+ cycle (0 = first run). Unlocked by clearing the last campaign stage (US-332).</summary>
        public int NewGamePlus;
        /// <summary>The turn mode this save is locked to (§2.13, GG-T773), chosen at New Game; null = unlocked, every battle
        /// plays the profile's <see cref="SettingsSave.TurnMode"/>. <see cref="TurnModeSetting.Resolve"/> picks between them.</summary>
        public TurnMode? TurnModeLock;

        public BountySave Bounty = new BountySave();
        /// <summary>Optional side quests (§22.11, GG-T237): under way (with progress) and handed in.</summary>
        public QuestSave Quests = new QuestSave();
        /// <summary>Crucible record (§22.10): best waves survived and runs fought on this save.</summary>
        public CrucibleSave Crucible = new CrucibleSave();
        /// <summary>Mercenary contracts and the hiring board (GG-T233, <see cref="Mercenaries"/>).</summary>
        public MercenarySave Mercenaries = new MercenarySave();
        /// <summary>Party-wide energy spent per stage launch (§25.18, <see cref="RestedPool"/>).</summary>
        public RestedSave Rested = new RestedSave();
        /// <summary>Paid, timed paywall jobs still running (§25.18, <see cref="Paywall"/>).</summary>
        public List<PaywallJob> Jobs = new List<PaywallJob>();
        public Dictionary<string, BestiaryEntry> Bestiary = new Dictionary<string, BestiaryEntry>();
        /// <summary>GG-T923: Codex entries unlocked, "&lt;kind&gt;:&lt;id&gt;" (<see cref="Convergence.Meta.Codex"/>). Each load's
        /// <see cref="Convergence.Meta.Codex.Sync"/> unlocks everything the save already shows it has reached.</summary>
        public HashSet<string> Codex = new HashSet<string>();
        /// <summary>GG-T923: Codex entries the player has opened; unlocked and not in here is "new".</summary>
        public HashSet<string> CodexRead = new HashSet<string>();
        /// <summary>GG-T1292: each hero's Trust in the Commander, 0-100, by class id (§25.20, <see cref="Bonds"/>).</summary>
        public Dictionary<string, int> Trust = new Dictionary<string, int>();
        /// <summary>GG-T1292: cohesion between two heroes, 0-100, by <see cref="Bonds.PairKey"/> ("a|b", sorted).</summary>
        public Dictionary<string, int> Cohesion = new Dictionary<string, int>();
        /// <summary>GG-T1292: the highest Trust tier each hero has reached; Trust never drops below its floor.</summary>
        public Dictionary<string, int> TrustTierReached = new Dictionary<string, int>();
        /// <summary>GG-T1292: the highest cohesion tier each pair has reached; cohesion never drops below its floor.</summary>
        public Dictionary<string, int> CohesionTierReached = new Dictionary<string, int>();
        /// <summary>GG-T1292: bond-paying dialogue choices already paid, "dialogueId/choiceId". Kept through New Game+.</summary>
        public HashSet<string> BondChoices = new HashSet<string>();
        /// <summary>GG-T1592: heroes (class id, lower case) whose meeting the story has told: the starting party and story
        /// recruits (<see cref="Bonds.Joined"/>).</summary>
        public HashSet<string> MetHeroes = new HashSet<string>();
        /// <summary>GG-T1419: summon pity per banner kind and the pull history (<see cref="Gacha"/>).</summary>
        public SummonState Summon = new SummonState();
        /// <summary>GG-T1626: tutorial drills won (<see cref="Drills"/>).</summary>
        public HashSet<string> ClearedDrills = new HashSet<string>();
        /// <summary>GG-T1392: the onboarding step this campaign is on (<see cref="Convergence.Meta.Onboarding"/>).</summary>
        public OnboardingSave Onboarding = new OnboardingSave();
        /// <summary><see cref="Convergence.Core.World.WorldClock.Minutes"/> (GG-T2943: moved off the retired WorldSave).</summary>
        public long ClockMinutes;
        /// <summary>The camp night (<see cref="Convergence.Core.World.CampNight"/>, <see cref="TravelRules.Rest"/>): Food on
        /// hand, whether tonight's meal is eaten and when the party lay down (-1 awake).</summary>
        public int Food = 10;
        public bool AteMeal;
        public long SleptFrom = -1;
        /// <summary>GG-T2680 (§34.5.3): stages of Well Rested left, set by a night at a settlement Inn
        /// (<see cref="CampRestService.InnNight"/>) and counted down per stage fought (<see cref="CampRestService.AfterStage"/>).</summary>
        public int WellRested;
        /// <summary>GG-T2983 (<see cref="Meals"/>): the meal the party eats at its next rest; the one it is fed on (null =
        /// none) and for how many more battles; battles fought since it last ate (Malnourished at
        /// <see cref="Meals.MalnourishedAfter"/>).</summary>
        public string Meal = Meals.Default;
        public string FedOn;
        public int FedBattles;
        public int Hungry;
        /// <summary>Hunts taken per region, keyed by region id (<see cref="LibraryBattles"/>).</summary>
        public Dictionary<string, int> HuntCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        /// <summary>GG-T3087: battles fought per stage id, every outcome, this one included (<see cref="BattleFactory.CountAttempt"/>):
        /// the balance <c>stage.result.attempt</c> (docs/BALANCE_DATA.md), so first-try win rate survives a relaunch.</summary>
        public Dictionary<string, int> StageAttempts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        /// <summary>At camp, off the road (<see cref="TravelRules.OnTheRoad"/>). GG-T1790: a new game starts at camp.</summary>
        public bool Camped = true;
        /// <summary>GG-T1785, GG-T1927: the party mana pool's points after the last battle won on the road (§3.1.0); they start
        /// the next battle while the caravan stays on the road (<see cref="TravelRules.StartAbilityCurrency"/>). 0 at camp.</summary>
        public int CarriedAbilityCurrency;
        /// <summary>GG-T2616 (§34.3): Camp Kits held, 0..<see cref="CampKits.Cap"/>. Placing a new camp spends one
        /// (<see cref="CampKits.MakeCamp"/>). Save v35: an older save starts with <see cref="CampKits.MigratedStart"/>.</summary>
        public int CampKitCount;
        /// <summary>GG-T2616: Camp Kit earns already paid, by key ("region:&lt;id&gt;", "milestone:&lt;stage&gt;"), so a
        /// replay or a checkpoint reset never pays one twice.</summary>
        public HashSet<string> CampKitsEarned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>GG-T2616: replay drop rolls made so far: seeds each roll, so a save replays its drops identically.</summary>
        public int CampKitRolls;
        /// <summary>GG-T1462: the season pass (<see cref="SeasonPass"/>).</summary>
        public PassSave Pass = new PassSave();
        // Settings no longer live in a save slot (GG-T99): they belong to the player profile's settings.json
        // (PlayerProfiles.cs). An older slot's "Settings" block is ignored on load; LegacySaveMigration reads it once.

        public HeroSave Hero(string classId) => Roster.Find(h => IdMatch.Same(h.ClassId, classId));

        /// <summary>The hero <paramref name="classId"/>, else the first on the roster.</summary>
        public HeroSave HeroOrFirst(string classId) => Hero(classId) ?? (Roster.Count > 0 ? Roster[0] : null);

        /// <summary>The roster in party order first, then the reserves in roster order.</summary>
        public List<HeroSave> PartyFirst()
        {
            var list = new List<HeroSave>();
            foreach (var id in Party)
                if (Hero(id) is HeroSave h) list.Add(h);
            foreach (var h in Roster)
                if (h != null && !Party.Contains(h.ClassId)) list.Add(h);
            return list;
        }

        /// <summary>Every roster hero back to full HP.</summary>
        public void HealRoster() { foreach (var h in Roster) h?.FullHeal(); }

        /// <summary>Every party member back to full HP.</summary>
        public void HealParty() { foreach (var id in Party) Hero(id)?.FullHeal(); }

        public int Count(string itemId) => itemId != null && Inventory.TryGetValue(itemId, out var n) ? n : 0;

        public void AddItem(string itemId, int n)
        {
            if (itemId == null || n == 0) return;
            int v = Count(itemId) + n;
            if (v <= 0) Inventory.Remove(itemId); else Inventory[itemId] = v;
            if (n > 0) Convergence.Meta.Codex.Unlock(this, CodexKinds.Item, itemId); // GG-T923: a gained item unlocks its Codex entry
            // Worn copies can't outnumber owned copies; when copies leave the bag the most-worn go first (an enchanted
            // copy, GG-T179, last).
            if (Worn.TryGetValue(itemId, out var worn))
            {
                worn.Sort((a, b) => { int e = (b.Enchant != null).CompareTo(a.Enchant != null); return e != 0 ? e : b.Durability.CompareTo(a.Durability); });
                while (worn.Count > Count(itemId)) worn.RemoveAt(worn.Count - 1);
                if (worn.Count == 0) Worn.Remove(itemId);
            }
            // GG-T3630: part-used stacks can't outnumber owned stacks; the most-spent go first.
            if (ItemUses != null && ItemUses.TryGetValue(itemId, out var part) && part.Count > Count(itemId))
            {
                part.Sort();
                while (part.Count > Count(itemId)) part.RemoveAt(0);
                if (part.Count == 0) ItemUses.Remove(itemId);
            }
        }

        public int BrokenCount(string itemId) => itemId != null && Broken.TryGetValue(itemId, out var n) ? n : 0;

        public void AddBroken(string itemId, int n)
        {
            if (itemId == null || n == 0) return;
            int v = BrokenCount(itemId) + n;
            if (v <= 0) Broken.Remove(itemId); else Broken[itemId] = v;
        }
    }
}
