using System.Collections.Generic;

namespace Convergence.Core.Content
{
    /// <summary>A caravan upgrade (§25.12): bought with gold, one value per level.</summary>
    public sealed class CaravanUpgradeDef
    {
        public string Id;
        public string Name;
        public string Description;
        public string Icon;
        public List<CaravanLevel> Levels = new List<CaravanLevel>();
        /// <summary>The crew member who runs this wagon (GG-T75), e.g. "Brannoc".</summary>
        public string Crew;
        /// <summary>Their job on the caravan, e.g. "cask-keeper".</summary>
        public string CrewRole;
        /// <summary>One-line flavor barks shown on Camp and the Caravan screen — never dialogue: no branching, no choices (§27).</summary>
        public List<string> Barks = new List<string>();

        // ── Facility upgrades (§25.12.2, GG-T432) ──────────────────────────────────────────────
        // A crafting station's facility is a caravan upgrade whose levels gate material tiers: each level lets the
        // station make a rarer result. Only the ids below may be facilities (ContentLoader.Validate).

        /// <summary>The Blacksmith's forge (Copper → Iron → Steel → Mythril).</summary>
        public const string ForgeFacilityId = "forge";
        /// <summary>The Alchemist's still (Clay Still → Glass Alembic → Silver Alembic).</summary>
        public const string AlchemyFacilityId = "alembic";

        /// <summary>The facility id of a crafting station, or null when the station has none (the Enchant station).</summary>
        public static string FacilityId(CraftStation station) =>
            station == CraftStation.Forge ? ForgeFacilityId : station == CraftStation.Alchemy ? AlchemyFacilityId : null;

        /// <summary>A facility's name before any level is bought ("Copper Forge").</summary>
        public string BaseName;
        /// <summary>The rarest result the unbought facility can make; set only on a facility.</summary>
        public ItemRarity? BaseRarity;

        public bool IsFacility => BaseRarity.HasValue;
    }

    public sealed class CaravanLevel
    {
        public int Cost;
        public float Value;
        public string Text;
        /// <summary>A facility level's name ("Iron Forge", GG-T432); null on an ordinary upgrade.</summary>
        public string Name;
        /// <summary>The rarest result a facility at this level can make (GG-T432); null on an ordinary upgrade.</summary>
        public ItemRarity? Rarity;
    }

    /// <summary>What a region stage-list entry is (§34.2.2, GG-T2606). GG-T2675 (§34.4): a Camp entry is never listed in
    /// campaign.json; it is a camp the player placed (SaveData.Camps), merged into the region's view by Meta's
    /// Checkpoints.Entries, its Id the EntryKey of the entry it follows ("" = the region's start).</summary>
    public enum EntryKind { Stage, Dialogue, Crawl, Cutscene, Settlement, Camp }

    /// <summary>One entry of a region's stage list (§34.2, GG-T2606), in <see cref="ThemeDef.Entries"/>.</summary>
    public sealed class EntryDef
    {
        /// <summary>A Stage entry is a stage of exactly <see cref="ThemeDef.StageWaves"/> waves; a Dialogue entry a story beat.</summary>
        public EntryKind Kind;
        /// <summary>Stage: a stage id. Dialogue: a dialogue id. Crawl: a chapter crawl's id (<c>ch01</c>) or
        /// <c>region/&lt;themeId&gt;</c> for a region's entry crawl (<see cref="ThemeDef.HasCrawl"/>). Cutscene: no content
        /// type yet. Settlement: a settlements.json id (GG-T2678). A new campaign stage's id is <c>&lt;regionId&gt;-sNN</c> (<see cref="ThemeDef.NewStageId"/>), never the
        /// older <c>greenvalley-04</c> style, so the two can't collide.</summary>
        public string Id;
        /// <summary>The entry button's label; null shows the target's own name (stage Name, dialogue Title, crawl Title).</summary>
        public string Name;
        /// <summary>GG-T2973: what kind of place a Stage or Settlement entry is on the road map (one of
        /// <see cref="RoadPlaces.Known"/>: cave, keep, ruin, shrine...), drawn as its large node's icon. Null: the
        /// region's default (<see cref="RoadPlaces.Of"/>).</summary>
        public string Place;

        public override string ToString() => $"{Kind} {Id}";
    }

    public sealed class ThemeDef
    {
        public string Id;
        public string Name;
        /// <summary>GG-T2606 (§34.2): the region's stage list, in order: its stages and the story beats between them.</summary>
        public List<EntryDef> Entries = new List<EntryDef>();
        /// <summary>The region's stages in list order: a live view of its <see cref="EntryKind.Stage"/> entries, so callers
        /// that predate <see cref="Entries"/> still work (Add appends a Stage entry; setting one renames that entry).</summary>
        [Newtonsoft.Json.JsonIgnore] public ThemeStages Stages => new ThemeStages(this);

        /// <summary>A campaign stage has exactly this many waves (§34.2.2).</summary>
        public const int StageWaves = 5;
        /// <summary>A region lists exactly this many battle stages (§34.2.3, docs/REGIONS.md rule 3, GG-T2640).</summary>
        public const int RegionStages = 10;
        /// <summary>The id of a new campaign stage of a region: <c>&lt;regionId&gt;-sNN</c>, numbered from 01 (GG-T2606).</summary>
        public static string NewStageId(string regionId, int n) => $"{regionId}-s{n:00}";
        /// <summary>A region entry crawl's <see cref="EntryDef.Id"/>.</summary>
        public static string RegionCrawlEntry(string id) => "region/" + id;
        /// <summary>Campaign milestone (GG-T301): an item granted once, the first time the theme's last stage is won
        /// (a Tome, so a story beat can teach a passive). Null = none.</summary>
        public string MilestoneReward;
        /// <summary>GG-T677/GG-T1811: the theme's first full clear also pays <c>AbilityCurrencyRewards.MilestoneShards</c> Mana Shards.</summary>
        public bool MilestoneShards;
        /// <summary>GG-T3793: relics the region's road Treasure spaces turn up, one per space opened, in this order, each
        /// once per save. Empty = none.</summary>
        public List<string> RoadRelics = new List<string>();
        /// <summary>GG-T3793: a material every one of the region's Gather spaces yields 1 of, beside its own find. Null = none.</summary>
        public string RoadGather;
        /// <summary>GG-T677: a Halcyon ruin. Each of its stages holds one find, made on a victory with this chance (0 = none)
        /// until found; every stage's find is collected at most once. It pays <c>AbilityCurrencyRewards.HalcyonFindDust</c> Mana Dust
        /// (GG-T1811).</summary>
        public float RuinFindChance;
        /// <summary>GG-T344: the theme's background set, <c>Backgrounds/&lt;set&gt;-00..NN</c> (owner rule: named after the
        /// story region, its words hyphenated, numbered from 00, GG-T561). Null = the theme id (<see cref="Backdrops.SetOf"/>).</summary>
        public string Backgrounds;
        /// <summary>Region rule ids (regionrules.json, GG-T359) every stage of this theme plays under.</summary>
        public List<string> Rules = new List<string>();
        /// <summary>GG-T456: the region's own battle tracks (Resources/Audio/Music/&lt;name&gt;), drawn one per stage from a
        /// shuffle bag so none repeats until the whole playlist has played.</summary>
        public List<string> Music = new List<string>();
        /// <summary>GG-T456: the closest-sounding tracks from other regions, added to the bag while the region has fewer
        /// than <c>MusicPlaylist.MinSize</c> tracks of its own. Drop them as the region gets its own music.</summary>
        public List<string> MusicBorrow = new List<string>();
        /// <summary>GG-T1478: the region has an entry crawl, Prose key <see cref="CrawlKey"/>, played once on the first
        /// arrival (merged with a chapter crawl due at the same stop).</summary>
        public bool HasCrawl;
        /// <summary>The region-entry crawl's words, joined from Prose at load (never in gameplay JSON).</summary>
        public string Crawl;

        /// <summary>A region-entry crawl's Prose key (GG-T1478).</summary>
        public static string CrawlKey(string id) => "crawl:region/" + id;

        /// <summary>What <c>SaveData.SeenCrawls</c> records once the region-entry crawl has played (GG-T1478).</summary>
        public string SeenMark => "region:" + Id;
    }

    /// <summary>The Stage entries of a <see cref="ThemeDef"/>, as a list of stage ids (GG-T2606).</summary>
    public sealed class ThemeStages : IList<string>, IReadOnlyList<string>
    {
        private readonly ThemeDef theme;
        internal ThemeStages(ThemeDef theme) { this.theme = theme; }

        private IEnumerable<EntryDef> StageEntries()
        {
            foreach (var e in theme.Entries)
                if (e != null && e.Kind == EntryKind.Stage) yield return e;
        }

        private EntryDef At(int index)
        {
            if (index >= 0)
                foreach (var e in StageEntries())
                    if (index-- == 0) return e;
            throw new System.ArgumentOutOfRangeException(nameof(index));
        }

        public int Count { get { int n = 0; foreach (var _ in StageEntries()) n++; return n; } }
        public bool IsReadOnly => false;
        public string this[int index] { get => At(index).Id; set => At(index).Id = value; }
        public void Add(string id) => theme.Entries.Add(new EntryDef { Kind = EntryKind.Stage, Id = id });
        public bool Contains(string id) => IndexOf(id) >= 0;
        public int IndexOf(string id)
        {
            int i = 0;
            foreach (var e in StageEntries()) { if (e.Id == id) return i; i++; }
            return -1;
        }
        public void CopyTo(string[] array, int at) { foreach (var id in this) array[at++] = id; }
        public IEnumerator<string> GetEnumerator() { foreach (var e in StageEntries()) yield return e.Id; }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

        public void Insert(int index, string id)
        {
            int at = index == Count ? theme.Entries.Count : theme.Entries.IndexOf(At(index));
            theme.Entries.Insert(at, new EntryDef { Kind = EntryKind.Stage, Id = id });
        }
        public void RemoveAt(int index) => theme.Entries.Remove(At(index));
        public bool Remove(string id)
        {
            int i = IndexOf(id);
            if (i < 0) return false;
            RemoveAt(i);
            return true;
        }
        public void Clear() => theme.Entries.RemoveAll(e => e != null && e.Kind == EntryKind.Stage);
    }

    public sealed class CampaignDef
    {
        /// <summary>GG-T456: the Camp's peaceful tracks, one per return from the field.</summary>
        public List<string> HubMusic = new List<string>();
        /// <summary>GG-T458: playlists for the non-battle moments, keyed by <c>MusicPlaylist.MomentKeys</c> (title, story,
        /// victory, defeat, levelup, crucible, boss, finalboss, charselect, credits). Each draws from its own shuffle bag;
        /// an empty or missing list keeps the screen's fallback.</summary>
        public Dictionary<string, List<string>> MomentMusic = new Dictionary<string, List<string>>();
        public List<ThemeDef> Themes = new List<ThemeDef>();
        /// <summary>GG-T1374: the tutorial drill stages, in play order. Never in a theme, so campaign order,
        /// HighestClearedStage, CampUnlocks, chapter crawls and the Codex do not see them.</summary>
        public List<string> Tutorial = new List<string>();
        /// <summary>GG-T2075: the prologue battles a new game plays in place of <see cref="Tutorial"/> (drills like it, never in a
        /// theme); the Tutorial drills stay in Play a drill. Empty = a new game plays the Tutorial drills.</summary>
        public List<string> Prologue = new List<string>();
        /// <summary>GG-T231: the crawl records behind <c>crawl:opening/&lt;n&gt;</c> (GG-T1363: the Opening, paged) and
        /// <c>crawl:ending</c>: title, backdrop and words. When they play is the full game storyline's (<c>Open</c>,
        /// <c>End</c>; GG-T2933), so neither names a stage.</summary>
        public CrawlDef Opening;
        public CrawlDef Ending;
        /// <summary>GG-T386: the chapter crawls, in campaign order, one after every fifth campaign stage (each names the
        /// stage it follows). They replace the per-theme crawls, so the player never sees two scrolls back to back.</summary>
        public List<CrawlDef> Chapters = new List<CrawlDef>();
    }

    /// <summary>A bounty (§22.4, GG-T431): a marked, tougher variant of an existing enemy class, with its own title, that
    /// roams one campaign stage. Taken at the board, it joins <see cref="Wave"/> of <see cref="Stage"/>; slain, its reward
    /// is collected back at the board. Gold scales with the stage (<c>Bounties.RewardGold</c>).</summary>
    public sealed class BountyDef
    {
        public string Id;
        /// <summary>The target's title, its name in battle: "Grimjaw the Mauler".</summary>
        public string Name;
        /// <summary>The enemy class it is a variant of (no new art).</summary>
        public string TargetClass;
        /// <summary>The campaign stage it roams; the clue names it ("Seen wandering …").</summary>
        public string Stage;
        /// <summary>0-based wave it joins (the next wave with room if that one is full).</summary>
        public int Wave;
        /// <summary>An optional extra trait: a rule-breaking boss's rule (§14.9). None = only the stat buff.</summary>
        public RuleBreak RuleBreak;
        public string RewardItem;
        /// <summary>Optional XP payout in XP points (GG-T134; GG-T3638 was skill points; GG-T3640: a point is a tenth of each
        /// hero's level, Formulas.XpForPoints at payout): on Claim every hero in the active party gains it. 0 (the default)
        /// pays none.</summary>
        public int RewardXpPoints;
    }

    /// <summary>An offer in the Shop's Offers tab (offers.json, GG-T1450): sold either for real money as a store product
    /// (<see cref="ProductId"/>, a <c>StoreCatalog</c> id whose contents these must match) or for Shards
    /// (<see cref="ShardPrice"/>), never both. Rules in <c>Meta/Offers</c>.</summary>
    public sealed class OfferDef
    {
        public string Id;
        public string Name;
        /// <summary>The real-money product it sells, or null for a Shard offer.</summary>
        public string ProductId;
        /// <summary>The Shards it costs; 0 for a real-money offer.</summary>
        public int ShardPrice;
        /// <summary>Shards paid into the account wallet.</summary>
        public int Shards;
        /// <summary>Summon Tickets paid into the account wallet.</summary>
        public int Tickets;
        /// <summary>Cosmetic ids the account owns once it is claimed.</summary>
        public List<string> Cosmetics = new List<string>();
        /// <summary>How many times one account may claim it; 0 is no limit.</summary>
        public int AccountLimit;
        /// <summary>Campaign stages the save must have cleared before it shows (0 shows from the start).</summary>
        public int ShowsAfter;
        /// <summary>When it leaves the Shop (UTC); null never ends.</summary>
        public System.DateTime? EndUtc;
    }
}
