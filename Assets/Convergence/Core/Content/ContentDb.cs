using System;
using System.Collections.Generic;

namespace Convergence.Core.Content
{
    /// <summary>All loaded content, indexed by id. Immutable after load.</summary>
    public sealed class ContentDb
    {
        public readonly Dictionary<string, ClassDef> Classes = new Dictionary<string, ClassDef>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, AbilityDef> Abilities = new Dictionary<string, AbilityDef>(StringComparer.OrdinalIgnoreCase);
        /// <summary>patterns.json (GG-T3382): the targeting patterns abilities name (<see cref="AbilityDef.Pattern"/>).</summary>
        public readonly Dictionary<string, TargetPattern> Patterns = new Dictionary<string, TargetPattern>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, BuffDef> Buffs = new Dictionary<string, BuffDef>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, ItemDef> Items = new Dictionary<string, ItemDef>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, RecipeDef> Recipes = new Dictionary<string, RecipeDef>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, DropTableDef> DropTables = new Dictionary<string, DropTableDef>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, StageDef> Stages = new Dictionary<string, StageDef>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, TrapDef> Traps = new Dictionary<string, TrapDef>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, PickupDef> Pickups = new Dictionary<string, PickupDef>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, BountyDef> Bounties = new Dictionary<string, BountyDef>(StringComparer.OrdinalIgnoreCase);
        /// <summary>offers.json (GG-T1450): the Shop's offers, in file order (Offers tab order), and by id.</summary>
        public readonly List<OfferDef> OfferOrder = new List<OfferDef>();
        public readonly Dictionary<string, OfferDef> Offers = new Dictionary<string, OfferDef>(StringComparer.OrdinalIgnoreCase);
        /// <summary>banners.json (GG-T1418, §25.10.3): the summon banners, in file order, and by id.</summary>
        public readonly List<BannerDef> BannerOrder = new List<BannerDef>();
        public readonly Dictionary<string, BannerDef> Banners = new Dictionary<string, BannerDef>(StringComparer.OrdinalIgnoreCase);
        public BannerDef TryBanner(string id) => id != null && Banners.TryGetValue(id, out var b) ? b : null;
        /// <summary>seasons.json (GG-T1462): the season pass seasons, in file order, and by id.</summary>
        public readonly List<SeasonDef> SeasonOrder = new List<SeasonDef>();
        public readonly Dictionary<string, SeasonDef> Seasons = new Dictionary<string, SeasonDef>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, EnchantDef> Enchants = new Dictionary<string, EnchantDef>(StringComparer.OrdinalIgnoreCase);
        /// <summary>armorenchants.json (GG-T179): passive-granting armor enchants, in file order, and by id.</summary>
        public readonly List<ArmorEnchantDef> ArmorEnchantOrder = new List<ArmorEnchantDef>();
        public readonly Dictionary<string, ArmorEnchantDef> ArmorEnchants = new Dictionary<string, ArmorEnchantDef>(StringComparer.OrdinalIgnoreCase);
        public ArmorEnchantDef TryArmorEnchant(string id) => id != null && ArmorEnchants.TryGetValue(id, out var e) ? e : null;
        public readonly List<StageDef> StageOrder = new List<StageDef>();
        public CampaignDef Campaign = new CampaignDef();
        /// <summary>vfxstyle.json (GG-T253): the element/status look table.</summary>
        public VfxStyleSheet Vfx = new VfxStyleSheet();
        /// <summary>attacktypes.json (GG-T556): which hit sound a physical blow makes (weapon, monster, skill).</summary>
        public AttackTypeSheet AttackTypes = new AttackTypeSheet();
        /// <summary>hitfx.json (GG-T3129): how each weapon and attack type's hit is drawn.</summary>
        public HitFxSheet HitFx = new HitFxSheet();
        /// <summary>cinematics.json (GG-T3715): each castable ability's 3D cast effect.</summary>
        public CastEffectSheet CastEffects = new CastEffectSheet();
        /// <summary>weapons.json (GG-T3223): strikes per blow and granted moves, per weapon type.</summary>
        public WeaponSheet Weapons = new WeaponSheet();
        /// <summary>vfx.json (GG-T269): the effect prefabs vfxstyle.json points at.</summary>
        public VfxCatalog VfxPrefabs = new VfxCatalog();
        /// <summary>sky.json (GG-T576): the living backdrop's Moon, Somnolith (per region), shards and parallax. Null in a
        /// database built in memory (fixtures, generators), which has no sky to validate; ContentLoader always sets one.</summary>
        public SkyDef Sky;
        /// <summary>products.json (GG-T3078, docs/PRODUCTS.md): the products this codebase builds, Prologue and Fall of
        /// Somnolith. Empty in a database built in memory, which skips its checks.</summary>
        public ProductSheet Products = new ProductSheet();
        /// <summary>backdroplayers.json (GG-T576, tools/split_backdrops.py): which backdrops are split into sky and
        /// foreground plates, keyed by file stem (<c>halcyon-00</c>).</summary>
        public Dictionary<string, BackdropLayerDef> BackdropLayers = new Dictionary<string, BackdropLayerDef>(StringComparer.OrdinalIgnoreCase);
        /// <summary>elements.json (GG-T371): the elemental interaction table (counters, statuses, tile reactions).</summary>
        public ElementTableDef Elements = new ElementTableDef();
        /// <summary>True when <see cref="ContentLoader.Load"/> found no elements.json (GG-T416): only then is a missing element
        /// table a content error; a hand-built ContentDb (tests, tools) has none and simply skips the GG-T371 checks.</summary>
        public bool ElementsFileMissing;
        /// <summary>What <see cref="ContentLoader.Load"/> had to drop while reading (e.g. a wave naming both a Group and its own
        /// Enemies keeps the Enemies); <see cref="ContentLoader.Validate"/> reports each.</summary>
        public List<string> LoadProblems = new List<string>();
        /// <summary>mercenaries.json (GG-T233), in file order.</summary>
        public readonly List<MercenaryDef> Mercenaries = new List<MercenaryDef>();
        public MercenaryDef TryMercenary(string classId) => Mercenaries.Find(m => string.Equals(m.Class, classId, StringComparison.OrdinalIgnoreCase));
        /// <summary>breeds.json (GG-T1774): creature breeds by id, and in file order (the roll walks the order).</summary>
        public readonly Dictionary<string, BreedDef> Breeds = new Dictionary<string, BreedDef>(StringComparer.OrdinalIgnoreCase);
        public readonly List<BreedDef> BreedOrder = new List<BreedDef>();
        /// <summary>GG-T1774: whether a class's art has a breed region mask, so its foes may roll a breed
        /// (<see cref="Content.Breeds.Roll"/>). Set by the App (Core can't see the art); null, as in tests and tools, means none.</summary>
        public Func<string, bool> HasBreedMask;
        /// <summary>factions.json (GG-T342): the STORY.md factions and the hero classes in each, in file order.</summary>
        public readonly List<FactionDef> Factions = new List<FactionDef>();
        /// <summary>requests.json (GG-T2621): heroes met at a Stage entry who ask for an item found later, in file order.</summary>
        public readonly List<RequestDef> Requests = new List<RequestDef>();
        /// <summary>families.json (GG-T971, BIBLE §25.6.6): the hero families, in file order.</summary>
        public readonly List<FamilyDef> Families = new List<FamilyDef>();
        /// <summary>True when <see cref="ContentLoader.Load"/> found no families.json; a hand-built ContentDb has none and
        /// simply skips the family checks.</summary>
        public bool FamiliesFileMissing;
        /// <summary>GG-T2983: the meals a rest can serve (meals.json), by id and in file order.</summary>
        public Dictionary<string, MealDef> Meals = new Dictionary<string, MealDef>(StringComparer.OrdinalIgnoreCase);
        public List<MealDef> MealOrder = new List<MealDef>();
        /// <summary>GG-T2982: the names a quiet road space may go by, per terrain ("moor" → "Peaceful Moor", ...;
        /// roadspots.json, optional).</summary>
        public Dictionary<string, List<string>> RoadSpots = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        /// <summary>storylines/*.json (GG-T2929): each storyline by id, and in storylines/index.json order. Empty when the
        /// index is absent; <see cref="ContentLoader.Validate"/> checks them.</summary>
        public readonly Dictionary<string, StorylineDef> Storylines = new Dictionary<string, StorylineDef>(StringComparer.OrdinalIgnoreCase);
        public readonly List<StorylineDef> StorylineOrder = new List<StorylineDef>();
        public StorylineDef TryStoryline(string id) => id != null && Storylines.TryGetValue(id, out var s) ? s : null;
        /// <summary>GG-T2925: the full game's storyline id. Its chapters, one per region, are the campaign's region order.
        /// "cdos" is kept from the old title; the full game is Fall of Somnolith since GG-T3083 (ids and Prose keys stay).</summary>
        public const string FullGameId = "cdos";
        /// <summary>GG-T2925: the full game as a storyline (storylines/cdos.json), or null when not loaded (test fixtures).</summary>
        public StorylineDef FullGame => TryStoryline(FullGameId);
        /// <summary>The battle library (GG-T1709, BIBLE §28.9): every battle of battles/index.json's files, in file order.</summary>
        public readonly List<World.LibraryBattle> Battles = new List<World.LibraryBattle>();
        public FamilyDef TryFamily(string id) => id == null ? null : Families.Find(f => f != null && string.Equals(f.Id, id, StringComparison.OrdinalIgnoreCase));
        /// <summary>The family a hero class belongs to (its <see cref="ClassDef.Family"/>), or null.</summary>
        public FamilyDef FamilyOf(string classId) => TryFamily(TryClass(classId)?.Family);
        /// <summary>Every hero class id in a family, by id.</summary>
        public List<string> FamilyMembers(string familyId)
        {
            var ids = new List<string>();
            foreach (var c in Classes.Values)
                if (c.Team == Team.Hero && familyId != null && string.Equals(c.Family, familyId, StringComparison.OrdinalIgnoreCase)) ids.Add(c.Id);
            ids.Sort(StringComparer.OrdinalIgnoreCase);
            return ids;
        }
        /// <summary>The faction a hero class belongs to, or null.</summary>
        public FactionDef FactionOf(string classId) => classId == null ? null : Factions.Find(f => f.Heroes.Exists(h => string.Equals(h, classId, StringComparison.OrdinalIgnoreCase)));
        public readonly Dictionary<string, CaravanUpgradeDef> Caravan = new Dictionary<string, CaravanUpgradeDef>(StringComparer.OrdinalIgnoreCase);
        /// <summary>GG-T2678: settlements.json (§34.5), by id.</summary>
        public readonly Dictionary<string, SettlementDef> Settlements = new Dictionary<string, SettlementDef>(StringComparer.OrdinalIgnoreCase);
        /// <summary>dialogues.json in file order (§27.1, GG-T117) — the first matching beat wins, so order matters.</summary>
        public readonly List<DialogueDef> DialogueOrder = new List<DialogueDef>();
        public readonly Dictionary<string, DialogueDef> Dialogues = new Dictionary<string, DialogueDef>(StringComparer.OrdinalIgnoreCase);

        /// <summary>armorsets.json (GG-T182), in file order (campaign level order).</summary>
        public readonly List<ArmorSetDef> ArmorSetOrder = new List<ArmorSetDef>();
        public readonly Dictionary<string, ArmorSetDef> ArmorSets = new Dictionary<string, ArmorSetDef>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Armor piece item id → the set it belongs to (built at load; a piece is in at most one set).</summary>
        public readonly Dictionary<string, ArmorSetDef> SetByItem = new Dictionary<string, ArmorSetDef>(StringComparer.OrdinalIgnoreCase);

        /// <summary>encounters.json (GG-T184), in file order, and by id.</summary>
        public readonly List<EncounterGroupDef> EncounterOrder = new List<EncounterGroupDef>();
        public readonly Dictionary<string, EncounterGroupDef> Encounters = new Dictionary<string, EncounterGroupDef>(StringComparer.OrdinalIgnoreCase);
        public EncounterGroupDef TryEncounter(string id) => id != null && Encounters.TryGetValue(id, out var g) ? g : null;

        /// <summary>quests.json (§22.11, GG-T237), in file order (journal order), and by id.</summary>
        public readonly List<QuestDef> QuestOrder = new List<QuestDef>();
        public readonly Dictionary<string, QuestDef> Quests = new Dictionary<string, QuestDef>(StringComparer.OrdinalIgnoreCase);
        public QuestDef TryQuest(string id) => id != null && Quests.TryGetValue(id, out var q) ? q : null;

        /// <summary>glossary.json (GG-T300), in file order, and by every Id/Term/Alias (case-insensitive).</summary>
        public readonly List<GlossaryEntry> GlossaryOrder = new List<GlossaryEntry>();
        public readonly Unity.Shared.Core.Glossary.TermRegistry<GlossaryEntry> GlossaryIndex = new Unity.Shared.Core.Glossary.TermRegistry<GlossaryEntry>();
        /// <summary>The entry a bracketed <c>[term]</c> names, or null.</summary>
        public GlossaryEntry TryTerm(string term) => GlossaryIndex.TryGet(term);

        /// <summary>orders.json (§9.2.2, GG-T1465): the Commander's orders, in file order (the HUD's order), and by id.</summary>
        public readonly List<OrderDef> OrderOrder = new List<OrderDef>();
        public readonly Dictionary<string, OrderDef> Orders = new Dictionary<string, OrderDef>(StringComparer.OrdinalIgnoreCase);
        public OrderDef TryOrder(string id) => id != null && Orders.TryGetValue(id, out var o) ? o : null;

        /// <summary>duos.json (§1.2.3, GG-T1310): the Duo supports, in file order.</summary>
        public readonly List<DuoDef> Duos = new List<DuoDef>();

        /// <summary>The Duo support classes <paramref name="a"/> and <paramref name="b"/> perform together at cohesion
        /// <paramref name="tier"/>, or null (no duo names them, or their bond is not there yet).</summary>
        public SupportDef DuoSupport(string a, string b, int tier)
        {
            foreach (var d in Duos)
                if (d.Support != null && tier >= d.Tier && d.Names(a, b)) return d.Support;
            return null;
        }

        /// <summary>passives.json (§1.2.3 Supporter passives, GG-T3259): the supporter passive catalogue, in file order.</summary>
        public readonly List<PassiveDef> Passives = new List<PassiveDef>();
        /// <summary>The passive with id <paramref name="id"/> (case-insensitive), or null.</summary>
        public PassiveDef TryPassive(string id) =>
            id == null ? null : Passives.Find(x => string.Equals(x?.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>regionrules.json (GG-T359), in file order, and by id; their tile states and events by id (ids are
        /// shared across rules), each with the rule that owns it.</summary>
        public readonly List<RegionRuleDef> RegionRuleOrder = new List<RegionRuleDef>();
        public readonly Dictionary<string, RegionRuleDef> RegionRules = new Dictionary<string, RegionRuleDef>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, TileStateDef> TileStates = new Dictionary<string, TileStateDef>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, RuleEventDef> RuleEvents = new Dictionary<string, RuleEventDef>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, string> TileStateRule = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, string> RuleEventRule = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public RegionRuleDef TryRegionRule(string id) => id != null && RegionRules.TryGetValue(id, out var r) ? r : null;
        public TileStateDef TryTileState(string id) => id != null && TileStates.TryGetValue(id, out var t) ? t : null;
        public RuleEventDef TryRuleEvent(string id) => id != null && RuleEvents.TryGetValue(id, out var e) ? e : null;

        public ArmorSetDef TryArmorSetOf(string itemId) => itemId != null && SetByItem.TryGetValue(itemId, out var a) ? a : null;

        public ClassDef Class(string id) => Get(Classes, id, "class");
        public AbilityDef Ability(string id) => Get(Abilities, id, "ability");
        public BuffDef Buff(string id) => Get(Buffs, id, "buff");
        public ItemDef Item(string id) => Get(Items, id, "item");
        public StageDef Stage(string id) => Get(Stages, id, "stage");
        public RecipeDef Recipe(string id) => Get(Recipes, id, "recipe");

        public AbilityDef TryAbility(string id) => id != null && Abilities.TryGetValue(id, out var a) ? a : null;
        public TargetPattern TryPattern(string id) => id != null && Patterns.TryGetValue(id, out var t) ? t : null;
        public ItemDef TryItem(string id) => id != null && Items.TryGetValue(id, out var a) ? a : null;
        public string ItemName(string id) => TryItem(id)?.Name ?? id;
        public BuffDef TryBuff(string id) => id != null && Buffs.TryGetValue(id, out var a) ? a : null;
        public ClassDef TryClass(string id) => id != null && Classes.TryGetValue(id, out var a) ? a : null;
        public string ClassName(string id) => TryClass(id)?.Name ?? id;
        public RecipeDef TryRecipe(string id) => id != null && Recipes.TryGetValue(id, out var a) ? a : null;
        /// <summary>GG-T3664: a recipe scroll whose recipe makes retired-slot gear; the row stays so saves load, but nothing hands it out.</summary>
        public bool IsRetiredScroll(ItemDef i) => i.Type == ItemType.RecipeScroll && TryRecipe(i.TeachesRecipe) is RecipeDef r && TryItem(r.Result) is ItemDef made && made.IsRetiredGear;

        /// <summary>GG-T355: every story text key the join resolved (key → its Prose id, GUID, version, source), for
        /// debugging and telemetry. Empty when no Content/Text was loaded (a hand-built fixture).</summary>
        public readonly Dictionary<string, TextRef> Texts = new Dictionary<string, TextRef>(StringComparer.Ordinal);
        public TextRef TryText(string key) => key != null && Texts.TryGetValue(key, out var t) ? t : null;

        /// <summary>GG-T2927: a storyline's own crawl words (<see cref="Storylines.KeyPrefix"/> keys) by key, their payload
        /// paragraphs in order, filled by <see cref="ProseText.Join"/> when Content/Text holds them (optional until authored).</summary>
        public readonly Dictionary<string, List<string>> StoryParagraphs = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        /// <summary>GG-T2927: paragraph <paramref name="index"/> of a storyline's own crawl, or null when the key has no text
        /// (or not that many paragraphs).</summary>
        public string StoryParagraph(string key, int index) =>
            key != null && index >= 0 && StoryParagraphs.TryGetValue(key, out var p) && index < p.Count ? p[index] : null;
        /// <summary>Whether Content/Text was joined onto the records (<see cref="ProseText.Join"/>).</summary>
        public bool TextJoined;
        /// <summary>What the join found wrong (missing keys, orphans, story text left in gameplay JSON, tag drift);
        /// <see cref="ContentLoader.Validate"/> reports them.</summary>
        public readonly List<string> TextProblems = new List<string>();
        /// <summary>The camp NPCs' blurbs (Prose "npc:&lt;id&gt;" descriptions), by NPC id.</summary>
        public readonly Dictionary<string, string> NpcBlurbs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>GG-T570: a Camp shop keeper's barks by occasion ("aetherist/refine", <see cref="DialogueDef.ShopBarks"/>),
        /// the lines of the Prose bark <c>bark:shop/&lt;npc&gt;/&lt;occasion&gt;</c>; a missing text is one placeholder line.</summary>
        public readonly Dictionary<string, List<string>> ShopBarks = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        /// <summary>GG-T1461: the Commander's battle advice by kind (<see cref="ProseText.AdviceKinds"/>), the lines of the Prose
        /// bark <c>bark:commander/advice/&lt;kind&gt;</c>; a missing text is one placeholder line.</summary>
        public readonly Dictionary<string, List<string>> AdviceBarks = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        /// <summary>GG-T3159: the interface's own words (toasts, hints, help), the Prose description "ui:&lt;id&gt;" by id
        /// (<see cref="ProseText.UiIds"/>); {tokens} are filled where shown. A missing text is the placeholder.</summary>
        public readonly Dictionary<string, string> UiLines = new Dictionary<string, string>(StringComparer.Ordinal);
        /// <summary>GG-T3431: each lore token's friendly name as this content was filled with (<see cref="Lore"/>).</summary>
        public readonly Dictionary<string, string> LoreNames = new Dictionary<string, string>(StringComparer.Ordinal);
        /// <summary>GG-T3173: the line <see cref="UiLines"/> holds for <paramref name="id"/>, each (token, value) pair filling its
        /// {token}; the placeholder when it is missing.</summary>
        public string Ui(string id, params (string token, object value)[] fill)
        {
            string s = UiLines.TryGetValue(id, out var line) ? line : ProseText.Placeholder(ProseText.UiKey + id);
            foreach (var (token, value) in fill) s = s.Replace("{" + token + "}", value?.ToString() ?? "");
            return s;
        }
        /// <summary>GG-T374: each campaign region's and stage's description (Prose "place:&lt;theme|stage&gt;"), by theme or stage id.</summary>
        public readonly Dictionary<string, string> PlaceBlurbs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>GG-T374: each hero faction's description (Prose "faction:&lt;id&gt;"), by faction id.</summary>
        public readonly Dictionary<string, string> FactionBlurbs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>GG-T374: each caravan crew member's description (Prose "character:&lt;slug&gt;"), by caravan upgrade id.</summary>
        public readonly Dictionary<string, string> CrewBlurbs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>GG-T1591: the Commander's description (Prose "character:commander"); null in a hand-built fixture.</summary>
        public string CommanderBlurb;
        /// <summary>A described thing's words, or null when the map has none (a hand-built fixture).</summary>
        public static string Blurb(Dictionary<string, string> map, string id) => id != null && map.TryGetValue(id, out var b) ? b : null;

        /// <summary>GG-T936: codex.json (the Codex's entries, GG-T924), in file order, and by key ("&lt;kind&gt;:&lt;id&gt;").</summary>
        public readonly List<CodexDef> CodexOrder = new List<CodexDef>();
        public readonly Dictionary<string, CodexDef> Codex = new Dictionary<string, CodexDef>(StringComparer.OrdinalIgnoreCase);
        public CodexDef TryCodex(string key) => key != null && Codex.TryGetValue(key.Trim(), out var c) ? c : null;

        private ThemeDef TryTheme(string id) => id == null ? null : Campaign.Themes.Find(t => IdMatch.Same(t?.Id, id));
        private FactionDef TryFaction(string id) => id == null ? null : Factions.Find(f => IdMatch.Same(f?.Id, id));
        private GlossaryEntry TryGlossary(string id) => id == null ? null : GlossaryOrder.Find(g => IdMatch.Same(g?.Id, id));
        private static bool IsNpc(string id) => id != null && Array.Exists(DialogueDef.Npcs, n => IdMatch.Same(n, id));
        private CaravanUpgradeDef TryCrew(string slug)
        {
            foreach (var u in Caravan.Values)
                if (!string.IsNullOrEmpty(u.Crew) && IdMatch.Same(ProseText.Slug(u.Crew), slug)) return u;
            return null;
        }
        private CrawlDef TryStory(string id)
        {
            if (id == null) return null;
            if (id.StartsWith("chapter/", StringComparison.OrdinalIgnoreCase))
                return Campaign.Chapters.Find(c => IdMatch.Same(c?.Id, id.Substring("chapter/".Length)));
            if (IdMatch.Same(id, "ending")) return Campaign.Ending;
            if (IdMatch.Same(id, "opening") || IdMatch.Same(id, "prologue")) return Campaign.Opening; // GG-T1363: the Codex's prologue is the Opening
            return null;
        }

        /// <summary>GG-T2933: the campaign crawl record a storyline crawl key names (its title, backdrop and words):
        /// <c>crawl:ending</c> is the Ending, <c>crawl:opening/&lt;n&gt;</c> the paged Opening (any page names the whole
        /// crawl, which plays from page 1), <c>crawl:chapter/&lt;id&gt;</c> that chapter; else null.</summary>
        public CrawlDef CrawlRecord(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (key == "crawl:ending") return Campaign.Ending;
            if (key.StartsWith("crawl:opening/", StringComparison.Ordinal)) return Campaign.Opening;
            if (key.StartsWith("crawl:chapter/", StringComparison.Ordinal))
                return Campaign.Chapters.Find(c => IdMatch.Same(c?.Id, key.Substring("crawl:chapter/".Length)));
            return null;
        }

        /// <summary>GG-T936: whether a Codex entry's record exists: a known <see cref="CodexKinds"/> kind naming a campaign
        /// region or stage, a faction, a hero class / Camp NPC / caravan crew slug, any class (a foe), an item, an ability, a
        /// glossary id, or a story beat ("chapter/&lt;id&gt;", "dialogue/&lt;id&gt;", "ending", "opening" or "prologue").</summary>
        public bool CodexRecordExists(string kind, string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            id = id.Trim();
            switch (kind)
            {
                case CodexKinds.Place: return TryTheme(id) != null || TryStage(id) != null;
                case CodexKinds.Faction: return TryFaction(id) != null;
                case CodexKinds.Character: return TryClass(id)?.Team == Team.Hero || IsNpc(id) || TryCrew(id) != null;
                case CodexKinds.Foe: return TryClass(id) != null; // a Bestiary entry: any class met as a foe (a hero class can be a boss)
                case CodexKinds.Item: return Items.ContainsKey(id);
                case CodexKinds.Ability: return Abilities.ContainsKey(id);
                case CodexKinds.Keyword: return TryGlossary(id) != null;
                case CodexKinds.Story:
                    if (id.StartsWith("dialogue/", StringComparison.OrdinalIgnoreCase)) return Dialogues.ContainsKey(id.Substring("dialogue/".Length));
                    return TryStory(id) != null;
                default: return false;
            }
        }

        /// <summary>GG-T936: a Codex entry's title, body and links. codex.json's <see cref="CodexDef.Title"/> and its Prose
        /// body win; otherwise the record's own words: a foe or hero its class Name and Lore, a Camp NPC its blurb, a crew
        /// member theirs, an item or ability its Description, a keyword its glossary Term and Text, a place or faction its
        /// blurb, a chapter its crawl. A body still missing shows <see cref="ProseText.Placeholder"/>; never throws.</summary>
        public CodexEntryView CodexEntry(string kind, string id)
        {
            string key = CodexKinds.Key(kind, id);
            var v = new CodexEntryView { Kind = kind, Id = (id ?? "").Trim().ToLowerInvariant(), Key = key, Exists = CodexRecordExists(kind, id) };
            id = (id ?? "").Trim(); // the same trimmed id CodexRecordExists checked, so every Try* lookup below finds what Exists promised (GG-T1236)
            string title = null, body = null;
            if (v.Exists)
                switch (kind)
                {
                    case CodexKinds.Place:
                        title = TryTheme(id)?.Name ?? TryStage(id)?.Name;
                        body = Blurb(PlaceBlurbs, v.Id);
                        break;
                    case CodexKinds.Faction:
                        { var f = TryFaction(id); title = f.Name; body = Blurb(FactionBlurbs, f.Id); }
                        break;
                    case CodexKinds.Character:
                        if (TryClass(id) is ClassDef hero && hero.Team == Team.Hero) { title = hero.Name; body = hero.Lore; }
                        else if (IsNpc(id)) { title = char.ToUpperInvariant(v.Id[0]) + v.Id.Substring(1); body = Blurb(NpcBlurbs, v.Id); }
                        else { var u = TryCrew(id); title = u.Crew; body = Blurb(CrewBlurbs, u.Id); }
                        break;
                    case CodexKinds.Foe:
                        { var c = TryClass(id); title = c.Name; body = c.Lore; }
                        break;
                    case CodexKinds.Item:
                        { var i = TryItem(id); title = i.Name; body = i.Description; }
                        break;
                    case CodexKinds.Ability:
                        { var a = TryAbility(id); title = a.Name; body = a.Description; }
                        break;
                    case CodexKinds.Keyword:
                        { var g = TryGlossary(id); title = g.Term; body = g.Text; }
                        break;
                    case CodexKinds.Story:
                        if (v.Id.StartsWith("dialogue/", StringComparison.Ordinal))
                        {
                            var d = Dialogues[v.Id.Substring("dialogue/".Length)];
                            title = string.IsNullOrWhiteSpace(d.Title) ? d.Id : d.Title; // GG-T3836: a scene's own title, never its id
                            body = d.HasCrawl ? d.Crawl : null;
                        }
                        else { var cr = TryStory(id); title = cr.Title; body = cr.Crawl; }
                        break;
                }
            var def = TryCodex(key);
            if (def != null)
            {
                if (!string.IsNullOrWhiteSpace(def.Title)) title = def.Title;
                if (!string.IsNullOrWhiteSpace(def.Body)) body = def.Body;
                foreach (var r in def.Related)
                    if (CodexKinds.TrySplit(r, out var rk, out var rid) && CodexRecordExists(rk, rid)) v.Related.Add(CodexKinds.Key(rk, rid));
            }
            v.Title = string.IsNullOrWhiteSpace(title) ? v.Id : title;
            v.Body = string.IsNullOrWhiteSpace(body) ? ProseText.Placeholder(CodexDef.TextKey(key)) : body;
            return v;
        }

        private static T Get<T>(Dictionary<string, T> map, string id, string kind)
        {
            if (id != null && map.TryGetValue(id, out var v)) return v;
            throw new KeyNotFoundException($"Unknown {kind} '{id}'");
        }

        /// <summary>GG-T2925: the campaign's regions in play order: the regions of the full game storyline's
        /// (<see cref="FullGame"/>) chapters, in chapter order, each once. Without that storyline (a content fixture with no
        /// storylines) campaign.json's theme order. Storylines.Validate requires every theme with stages to be a chapter.</summary>
        public List<ThemeDef> CampaignRegions()
        {
            var game = FullGame;
            if (game == null) return Campaign.Themes;
            var list = new List<ThemeDef>();
            foreach (var ch in game.Chapters)
            {
                var t = TryTheme(ch?.Region);
                if (t != null && !list.Contains(t)) list.Add(t);
            }
            return list;
        }

        /// <summary>Campaign stages in play order (regions in <see cref="CampaignRegions"/> order, stages in order).</summary>
        public List<StageDef> CampaignStages()
        {
            var list = new List<StageDef>();
            foreach (var t in CampaignRegions())
                foreach (var s in t.Stages)
                    if (s != null && Stages.TryGetValue(s, out var def)) list.Add(def); // a null entry is Validate's to report
            return list;
        }

        public StageDef TryStage(string id) => id != null && Stages.TryGetValue(id, out var st) ? st : null;

        public ThemeDef ThemeOf(string stageId)
        {
            // Stages/Validate both key stage ids case-insensitively (StringComparer.OrdinalIgnoreCase) —
            // List<string>.Contains here was ordinal-exact, so a theme's stage id differing only in case
            // from its StageDef.Id passed Validate but silently resolved to no theme (test/standalone stage
            // tracking: no expedition progress, no carried mana, no post-battle bookkeeping for that stage).
            if (stageId == null) return null;
            foreach (var t in Campaign.Themes)
                foreach (var s in t.Stages)
                    if (string.Equals(s, stageId, StringComparison.OrdinalIgnoreCase)) return t;
            return null;
        }
    }
}
