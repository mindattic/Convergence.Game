using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Convergence.Core.Content
{
    /// <summary>
    /// Builds a <see cref="ContentDb"/> from the JSON documents. The text source is injected
    /// (Unity: Resources TextAssets; tests: files on disk) so the loader stays engine-free.
    /// </summary>
    public static class ContentLoader
    {
        public static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Converters = { new StringEnumConverter() },
            MissingMemberHandling = MissingMemberHandling.Error,
            NullValueHandling = NullValueHandling.Ignore,
            // Replace (not append to) collections that have initializers, e.g. HeroSave.Bar's five empty slots.
            ObjectCreationHandling = ObjectCreationHandling.Replace,
        };

        /// <summary>GG-T1037 (skill-hex, owner 2026-11-25; skillhex.json marks them Status Cut): the hero classes cut from the
        /// roster and the placed hero each becomes (<see cref="ClassDef.CutInto"/>). They stay in classes.json for the Codex,
        /// but leave recruit pools, stage guests and drops.</summary>
        public static readonly IReadOnlyDictionary<string, string> CutClasses = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "basher", "bruiser" }, { "operative", "drifter" }, { "technician", "engineer" }, { "tinkerer", "engineer" },
        };

        /// <param name="readText">Returns the JSON text for a file name (no extension), or null if absent.</param>
        public static ContentDb Load(Func<string, string> readText)
        {
            var db = new ContentDb();
            readText = Lore.Filling(readText, out var lore); // GG-T3431: {AbilityCurrency} and the rest read as their lore names
            foreach (var kv in lore) db.LoreNames[kv.Key] = kv.Value;
            AddAll(db.Classes, ReadList<ClassDef>(readText, "classes"), c => c.Id);
            foreach (var kv in CutClasses) // GG-T1037: a class row's own CutInto wins
                if (db.Classes.TryGetValue(kv.Key, out var cut) && !cut.IsCut) cut.CutInto = kv.Value;
            AddAll(db.Abilities, ReadList<AbilityDef>(readText, "abilities"), c => c.Id);
            AddAll(db.Buffs, ReadList<BuffDef>(readText, "buffs"), c => c.Id);
            AddAll(db.Items, ReadList<ItemDef>(readText, "items"), c => c.Id);
            AddAll(db.Recipes, ReadList<RecipeDef>(readText, "recipes"), c => c.Id);
            AddAll(db.DropTables, ReadList<DropTableDef>(readText, "droptables"), c => c.Id);
            AddOrdered(db.Encounters, db.EncounterOrder, ReadList<EncounterGroupDef>(readText, "encounters"), x => x.Id);
            var stages = ReadList<StageDef>(readText, "stages");
            foreach (var st in stages) ResolveGroups(db, st, $"stage {st.Id}");
            AddOrdered(db.Stages, db.StageOrder, stages, x => x.Id);
            AddAll(db.Traps, ReadList<TrapDef>(readText, "traps"), c => c.Id);
            AddAll(db.Bounties, ReadList<BountyDef>(readText, "bounties"), c => c.Id);
            AddOrdered(db.Offers, db.OfferOrder, ReadList<OfferDef>(readText, "offers"), x => x.Id);
            AddOrdered(db.Banners, db.BannerOrder, ReadList<BannerDef>(readText, "banners"), x => x.Id); // GG-T1418
            AddOrdered(db.Seasons, db.SeasonOrder, ReadList<SeasonDef>(readText, "seasons"), x => x.Id); // GG-T1462
            AddAll(db.Enchants, ReadList<EnchantDef>(readText, "enchants"), c => c.Id);
            AddOrdered(db.ArmorEnchants, db.ArmorEnchantOrder, ReadList<ArmorEnchantDef>(readText, "armorenchants"), x => x.Id);
            db.Campaign = ReadOne<CampaignDef>(readText, "campaign") ?? new CampaignDef();
            db.Vfx = ReadOne<VfxStyleSheet>(readText, "vfxstyle") ?? new VfxStyleSheet();
            db.VfxPrefabs = ReadOne<VfxCatalog>(readText, "vfx") ?? new VfxCatalog();
            db.AttackTypes = ReadOne<AttackTypeSheet>(readText, "attacktypes") ?? new AttackTypeSheet(); // GG-T556
            db.HitFx = ReadOne<HitFxSheet>(readText, "hitfx") ?? new HitFxSheet(); // GG-T3129
            db.Weapons = ReadOne<WeaponSheet>(readText, "weapons") ?? new WeaponSheet(); // GG-T3223
            db.Sky = ReadOne<SkyDef>(readText, "sky") ?? new SkyDef(); // GG-T576
            db.Products = ReadOne<ProductSheet>(readText, "products") ?? new ProductSheet(); // GG-T3078
            var layers = ReadOne<Dictionary<string, BackdropLayerDef>>(readText, "backdroplayers");
            if (layers != null)
                foreach (var kv in layers) db.BackdropLayers[kv.Key] = kv.Value;
            var elements = ReadOne<ElementTableDef>(readText, "elements"); // GG-T371
            db.ElementsFileMissing = elements == null; // GG-T416: only a missing file is reported, not a hand-built ContentDb
            db.Elements = elements ?? new ElementTableDef();
            db.Mercenaries.AddRange(ReadList<MercenaryDef>(readText, "mercenaries"));
            db.Factions.AddRange(ReadList<FactionDef>(readText, "factions"));
            db.Requests.AddRange(ReadList<RequestDef>(readText, "requests")); // GG-T2621
            AddOrdered(db.Breeds, db.BreedOrder, ReadList<BreedDef>(readText, "breeds"), x => x.Id); // GG-T1774
            var families = readText("families"); // GG-T971: only a missing file is reported, not a hand-built ContentDb
            db.FamiliesFileMissing = string.IsNullOrWhiteSpace(families);
            db.Families.AddRange(ReadList<FamilyDef>(readText, "families"));
            db.SkillHex = ReadOne<SkillHexDef>(readText, "skillhex"); // GG-T1022: optional; null skips its checks
            SkillHexContent.AssignPowerStats(db); // GG-T2968: each hex ability scales with its wedge's corner stat
            if (ReadOne<Dictionary<string, List<string>>>(readText, "roadspots") is Dictionary<string, List<string>> spots) // GG-T2982
                foreach (var kv in spots) if (kv.Value != null && kv.Value.Count > 0) db.RoadSpots[kv.Key] = kv.Value;
            foreach (var meal in ReadList<MealDef>(readText, "meals")) // GG-T2983
                if (meal?.Id != null && !db.Meals.ContainsKey(meal.Id)) { db.Meals[meal.Id] = meal; db.MealOrder.Add(meal); }
            Storylines.Load(db, readText); // GG-T2929: optional; empty skips its checks
            BattleLibrary.Load(db, readText); // GG-T1709
            AddAll(db.Caravan, ReadList<CaravanUpgradeDef>(readText, "caravan"), x => x.Id);
            AddAll(db.Settlements, ReadList<SettlementDef>(readText, "settlements"), x => x.Id); // GG-T2678
            AddAll(db.Pickups, ReadList<PickupDef>(readText, "pickups"), x => x.Id);
            AddOrdered(db.Dialogues, db.DialogueOrder, ReadList<DialogueDef>(readText, "dialogues"), x => x.Id);
            AddOrdered(db.Quests, db.QuestOrder, ReadList<QuestDef>(readText, "quests"), x => x.Id);
            var sets = AddOrdered(db.ArmorSets, db.ArmorSetOrder, ReadList<ArmorSetDef>(readText, "armorsets"), x => x.Id);
            db.GlossaryOrder.AddRange(ReadList<GlossaryEntry>(readText, "glossary"));
            AddOrdered(db.Orders, db.OrderOrder, ReadList<OrderDef>(readText, "orders"), x => x.Id); // GG-T1465
            db.Duos.AddRange(ReadList<DuoDef>(readText, "duos")); // GG-T1310
            if (ReadOne<PassiveSheet>(readText, "passives")?.Passives is List<PassiveDef> passives) db.Passives.AddRange(passives); // GG-T3259
            RegionRuleCatalog.Index(db, ReadList<RegionRuleDef>(readText, "regionrules")); // GG-T359
            // GG-T936: the Codex's entries; a key listed twice keeps the first, Validate reports the clash.
            foreach (var e in ReadList<CodexDef>(readText, "codex"))
            {
                if (e == null) continue;
                e.Related ??= new List<string>();
                db.CodexOrder.Add(e);
                if (!string.IsNullOrWhiteSpace(e.Key) && !db.Codex.ContainsKey(e.Key.Trim())) db.Codex[e.Key.Trim()] = e;
            }
            // GG-T355: the story words come from Prose (Content/Text/<kind>.json), joined onto the records by key.
            ProseText.Join(db, readText);
            Glossary.Index(db);
            // First set wins a piece listed twice; Validate reports the clash.
            foreach (var set in sets)
                foreach (var piece in set.Pieces)
                    if (piece != null && !db.SetByItem.ContainsKey(piece)) db.SetByItem[piece] = set;
            return db;
        }

        /// <summary>GG-T1022: reads skillhex.json text the way <see cref="Load"/> does (null for empty text); a file that
        /// doesn't parse throws <see cref="FormatException"/>.</summary>
        public static SkillHexDef ParseSkillHex(string text) => ReadOne<SkillHexDef>(_ => text, "skillhex");

        /// <summary>GG-T1022: <see cref="ContentDb.SkillHex"/> against tools/skillhex/validate.py's rules
        /// (<see cref="SkillHexContent.Validate"/>); skipped when the board is absent.</summary>
        public static void ValidateSkillHex(ContentDb db, List<string> p) => SkillHexContent.Validate(db, db.SkillHex, p);

        /// <summary>GG-T2606: the region stage-list entries (<see cref="ThemeDef.Entries"/>), part of <see cref="Validate"/>.</summary>
        public static void ValidateEntries(ContentDb db, List<string> p) => CampaignValidator.ValidateEntries(db, p);

        /// <summary>A wave that names a group (GG-T184) gets the group's foes, formation and level; Validate reports a bad id.</summary>
        internal static void ResolveGroups(ContentDb db, StageDef st, string where)
        {
            for (int wi = 0; wi < st.Waves.Count; wi++)
            {
                var w = st.Waves[wi];
                if (w.Group != null && w.Enemies.Count > 0)
                    db.LoadProblems.Add($"{where} wave {wi + 1}: names both Group '{w.Group}' and its own Enemies (the Group is ignored; use one)");
                else if (w.Group != null && db.TryEncounter(w.Group) is EncounterGroupDef g)
                    w.Enemies = EncounterCatalog.Spawns(g, g.Level);
            }
        }

        internal static List<T> ReadList<T>(Func<string, string> readText, string name)
        {
            var text = readText(name);
            if (string.IsNullOrWhiteSpace(text)) return new List<T>();
            return Parse<List<T>>(text, name) ?? new List<T>();
        }

        internal static T ReadOne<T>(Func<string, string> readText, string name) where T : class
        {
            var text = readText(name);
            if (string.IsNullOrWhiteSpace(text)) return null;
            return Parse<T>(text, name);
        }

        /// <summary>The files &lt;folder&gt;/index.json names (Resources cannot list a folder), each read as a
        /// <typeparamref name="T"/> (null for JSON null). An empty entry or a missing or empty file is a load problem and
        /// is skipped; a file that doesn't parse throws <see cref="FormatException"/>.</summary>
        internal static IEnumerable<(string File, string Name, T Value)> ReadIndexed<T>(ContentDb db, Func<string, string> readText, string folder) where T : class
        {
            var indexFile = folder + "/index";
            foreach (var file in ReadList<string>(readText, indexFile))
            {
                if (string.IsNullOrWhiteSpace(file)) { db.LoadProblems.Add($"{indexFile}.json: an empty entry"); continue; }
                var name = $"{folder}/{file}";
                var text = readText(name);
                if (string.IsNullOrWhiteSpace(text)) { db.LoadProblems.Add($"{indexFile}.json: '{file}' is missing or empty"); continue; }
                yield return (file, name, Parse<T>(text, name));
            }
        }

        private static T Parse<T>(string text, string name)
        {
            try { return JsonConvert.DeserializeObject<T>(text, Settings); }
            catch (Exception e) { throw new FormatException($"Content file '{name}.json' is invalid: {e.Message}", e); }
        }

        private static List<T> AddOrdered<T>(Dictionary<string, T> map, List<T> order, List<T> items, Func<T, string> key)
        {
            AddAll(map, items, key);
            order.AddRange(items);
            return items;
        }

        private static void AddAll<T>(Dictionary<string, T> map, List<T> items, Func<T, string> key)
        {
            foreach (var item in items)
            {
                if (item == null) throw new FormatException($"{typeof(T).Name}: null entry");
                var k = key(item);
                if (string.IsNullOrEmpty(k)) throw new FormatException($"{typeof(T).Name} with empty Id");
                if (map.ContainsKey(k)) throw new FormatException($"Duplicate {typeof(T).Name} id '{k}'");
                map[k] = item;
            }
        }

        /// <summary>Cross-reference check; returns human-readable problems (empty = valid).</summary>
        /// <param name="portraitExists">Whether Resources/Portraits/&lt;file&gt; exists (a <see cref="ClassDef.PortraitFile"/>); null skips that
        /// art check (Core can't see the art — the app and the dotnet tests pass their own lookup).</param>
        public static List<string> Validate(ContentDb db, Func<string, bool> portraitExists = null)
        {
            var p = new List<string>();
            p.AddRange(db.LoadProblems);
            ClassValidator.Validate(db, portraitExists, p);
            AbilityValidator.Validate(db, p);
            BuffValidator.Validate(db, p);
            ItemValidator.Validate(db, p);
            StageValidator.Validate(db, p);
            CampaignValidator.Validate(db, p);
            TrapValidator.Validate(db, p);
            ElementCounters.Validate(db, p); // GG-T371: there is always a way (campaign foes, rule-breakers, traps, GG-T359 hazard tiles)
            RegionRuleCatalog.Validate(db, p); // GG-T359
            PickupValidator.Validate(db, p);
            ClassValidator.ValidateSupports(db, p);
            BountyValidator.Validate(db, p);
            ClassValidator.ValidateRoster(db, p);
            ClassValidator.ValidateActives(db, p); // GG-T3519: 4 unique actives per hero
            EnchantValidator.Validate(db, p);
            DialogueValidator.Validate(db, portraitExists, p);
            ArmorSetValidator.Validate(db, p);
            EncounterCatalog.Validate(db, p);
            MercenaryContent.Validate(db, p);
            BannerContent.Validate(db, p); // GG-T1418
            SeasonContent.Validate(db, p); // GG-T1462
            WandererContent.ValidateFactions(db, p);
            BattleLibrary.Validate(db, p); // GG-T1709
            FamilyContent.Validate(db, p); // GG-T971
            ValidateSkillHex(db, p); // GG-T1022
            RoadPlaces.Validate(db, p); // GG-T2973
            QuestCatalog.Validate(db, p);
            RequestCatalog.Validate(db, p); // GG-T2621
            RewardCatalog.Validate(db, p); // Tomes, Chests, campaign milestones (GG-T301)
            VfxStyleSheet.Validate(db, p);
            VfxCatalog.Validate(db, p);
            AttackTypeSheet.Validate(db, p); // GG-T556
            HitFxSheet.Validate(db, p); // GG-T3129
            WeaponSheet.Validate(db, p); // GG-T3223
            p.AddRange(Convergence.Core.Battle.DifficultyTable.Problems()); // the 1..10 dial (GG-T309)
            Glossary.Validate(db, p);
            Glossary.ValidateKeywords(db, p); // GG-T907
            CodexValidator.Validate(db, p); // GG-T936
            OrderValidator.Validate(db, p); // GG-T1465
            DuoValidator.Validate(db, p); // GG-T1310
            PassiveValidator.Validate(db, p); // GG-T3259
            SettlementValidator.Validate(db, p); // GG-T2678
            Storylines.Validate(db, p); // GG-T2929: storylines' regions, stages, presets and crawl keys
            ProductSheet.Validate(db, p); // GG-T3078: docs/PRODUCTS.md's two products
            p.AddRange(db.TextProblems); // GG-T355: every key resolves, no story text in gameplay JSON, right-answer tags
            return p;
        }

        /// <summary>GG-T837: the cues a class's <see cref="SupportDef.Sfx"/> may name — every battle/element/status cue that
        /// has a file under Resources/Audio/Sfx (App Audio maps <c>battle.crucible_wave</c> to <c>battle-crucible-wave-00</c>).
        /// A new cue goes here once its file is made (Convergence.Studio/tools/make_sfx.py).</summary>
        public static readonly HashSet<string> SupportSfxCues = new HashSet<string>
        {
            "battle.cast", "battle.channel", "battle.clang", "battle.crit", "battle.dash", "battle.explosion",
            "battle.fizzle", "battle.glass", "battle.glug", "battle.heal", "battle.hit", "battle.miss", "battle.orb",
            "battle.pickup", "battle.pincer", "battle.powerup", "battle.shatter", "battle.slide", "battle.taunt",
            "battle.trap", "battle.warcry", "battle.whoosh",
            "element.arcane", "element.fire", "element.ice", "element.lightning", "element.poison", "element.steam",
            "element.water",
            "status.bubble", "status.debuff", "status.sleep",
        };

        /// <summary>GG-T296 (§4.1): a trigger lives only on a Passive or Reactive ability, a Reactive must have one that
        /// reacts to an event, and every knob is in range and names real content. Public so a trigger built outside
        /// abilities.json (a reward-granted one, GG-T301) can be checked the same way.</summary>
        public static void ValidateTrigger(ContentDb db, AbilityDef a, List<string> p) => AbilityValidator.ValidateTrigger(db, a, p);

        public const string NpcFlagPrefix = "npc:";
        /// <summary>GG-T2999: a Talk trigger "town:&lt;settlementId&gt;" is one of that settlement's townsfolk (listed in its
        /// <see cref="SettlementDef.Npcs"/>); camp chat never offers it, and the hub names them by the dialogue's Title.</summary>
        public const string TownTalkPrefix = "town:";
        /// <summary>GG-T1575: the speaker class of the Commander (the player); a speaker only, never a bond hero.</summary>
        public const string CommanderToken = "$commander";
        /// <summary>GG-T1575: "$party_N" is the Nth party member (1-based) when the dialogue opens.</summary>
        public const string PartyTokenPrefix = "$party_";
        /// <summary>GG-T1575: the party hero who trusts the Commander most when the dialogue opens.</summary>
        public const string TrustedToken = "$trusted";
        /// <summary>The highest N a "$party_N" token may name: the party cap (Meta's Progression.MaxPartySize).</summary>
        public const int MaxPartySlots = 6;

        /// <summary>N for a "$party_N" token with N in 1..<see cref="MaxPartySlots"/>, else 0.</summary>
        public static int PartySlot(string token) =>
            token != null && token.StartsWith(PartyTokenPrefix, StringComparison.Ordinal)
            && int.TryParse(token.Substring(PartyTokenPrefix.Length), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int n)
            && n >= 1 && n <= MaxPartySlots ? n : 0;
        /// <summary>GG-T1293: the most one AddTrust / AddCohesion effect may move a bond, either way.</summary>
        public const int DialogueBondMax = 20;
        /// <summary>GG-T1298: the highest bond tier a Trust / Cohesion scene may need (Meta's BondsConfig.MaxTier).</summary>
        public const int MaxBondTier = 5;

        /// <summary>GG-T1623: Cohesion trigger selectors. "role:&lt;Role&gt;" a hero of that Role, "faction:&lt;id&gt;" a hero
        /// of that faction, "faction:same" / "faction:other" a pair that shares / doesn't share a faction, "any" anyone.</summary>
        public const string CohesionRolePrefix = "role:";
        public const string CohesionFactionPrefix = "faction:";
        public const string CohesionSameFaction = "faction:same";
        public const string CohesionOtherFaction = "faction:other";
        public const string CohesionAny = "any";
        /// <summary>GG-T1623: save-flag prefix marking a generic Cohesion scene told for one pair
        /// ("pair:&lt;dialogue&gt;:&lt;a|b&gt;"); ClearFlag can't touch it.</summary>
        public const string PairSceneFlagPrefix = "pair:";

        /// <summary>A Cohesion trigger Id / Other that's a selector rather than a hero class.</summary>
        public static bool IsCohesionSelector(string id) => id != null
            && (id == CohesionAny || id.StartsWith(CohesionRolePrefix, StringComparison.Ordinal) || id.StartsWith(CohesionFactionPrefix, StringComparison.Ordinal));

        /// <summary>GG-T1623: a Cohesion scene with a selector on either side, played by any matching pair ("$with" the
        /// first hero, "$hero" the second) rather than one named pair.</summary>
        public static bool IsGenericCohesion(DialogueDef d) => d?.Trigger?.Kind == DialogueTriggerKind.Cohesion
            && (IsCohesionSelector(d.Trigger.Id) || IsCohesionSelector(d.Trigger.Other));

        /// <summary>GG-T570: a speaker Portrait that names a Portraits/ file rather than a class (<c>aetherist-00</c>: an
        /// asset stem plus its two-digit number), accepted as such when validation can't look on disk.</summary>
        public static readonly System.Text.RegularExpressions.Regex OwnPortraitName =
            new System.Text.RegularExpressions.Regex(@"^[a-z0-9]+(-[a-z0-9]+)*-\d\d$");

        /// <summary>The Merchant's cheap Empty Bottle (GG-T176): an Alchemy recipe that takes one is a "bottle recipe",
        /// brewed from it plus looted monster trophies.</summary>
        public const string EmptyBottle = "empty_bottle";

        /// <summary>Every hero Role a class (or a dialogue's JoinHero) may name.</summary>
        public static readonly HashSet<string> HeroRoles = new HashSet<string> { "Tank", "Healer", "Mage", "Striker", "Support", "Ranged" };
    }
}
