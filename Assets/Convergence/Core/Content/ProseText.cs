using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Convergence.Core.Content
{
    /// <summary>
    /// GG-T355 (BIBLE §27.2, docs/PROSE.md): the game handles gameplay and Prose handles narrative. Every story string a
    /// player reads (dialogue lines and choices, crawls, class/item/armor-set/skill-tree/NPC descriptions, quest briefs
    /// and turn-ins, glossary definitions, barks) lives in <c>Resources/Content/Text/&lt;kind&gt;.json</c>, written by
    /// tools/prose_apply.py from published Prose texts (or the one-time seed, tools/prose_text.py). The gameplay JSON keeps
    /// only ids; <see cref="Join"/> resolves each record's key and fills the same model fields consumers always read.
    /// </summary>
    public static class ProseText
    {
        public const string Schema = "gridgame-text/1";
        public const string Seed = "seed";

        /// <summary>Kind → file under Content/Text (tools/prose_apply.py FILES).</summary>
        public static readonly IReadOnlyList<KeyValuePair<string, string>> Files = new[]
        {
            new KeyValuePair<string, string>("conversation", "conversations"),
            new KeyValuePair<string, string>("crawl", "crawls"),
            new KeyValuePair<string, string>("description", "descriptions"),
            new KeyValuePair<string, string>("quest", "quests"),
            new KeyValuePair<string, string>("bark", "barks"),
            new KeyValuePair<string, string>("glossary", "glossary"),
        };

        /// <summary>The narrative fields that may no longer appear in gameplay JSON (file → paths, "*" = every element),
        /// mirrored by tools/prose_text.py NARRATIVE and enforced by TextSourcingTests.</summary>
        public static readonly IReadOnlyDictionary<string, string[]> NarrativeFields = new Dictionary<string, string[]>
        {
            ["classes"] = new[] { "*/Description", "*/Lore", "*/BossPhases/*/Announce" },
            ["dialogues"] = new[] { "*/Crawl", "*/Nodes/*/Text", "*/Nodes/*/Choices/*/Label" },
            ["campaign"] = new[] { "Opening/Crawl", "Opening/Pages/*/Text", "Ending/Crawl", "Themes/*/Crawl", "Chapters/*/Crawl" },
            ["quests"] = new[] { "*/Summary", "*/TurnIn" },
            ["glossary"] = new[] { "*/Text" },
            ["items"] = new[] { "*/Description" },
            ["armorsets"] = new[] { "*/Description" },
            ["caravan"] = new[] { "*/Barks" },
            ["mercenaries"] = new[] { "*/Pitch", "*/Renewal" },
            ["stages"] = new[] { "*/Waves/*/SurpriseLine" },
            ["regionrules"] = new[] { "*/Name", "*/Description" },
            ["orders"] = new[] { "*/Name", "*/Text", "*/Barks" },
            ["duos"] = new[] { "*/Support/Label", "*/Text" },
        };

        /// <summary>The choice tag a conversation puts on the answer the game's logic rewards: the Advice-quiz answer that
        /// grants a skill point.</summary>
        public const string RightAnswerTag = "right-answer";

        /// <summary>What a key with no text shows: visible on screen, never a crash (the problem is reported too).</summary>
        public static string Placeholder(string key) => "(missing text: " + key + ")";

        private static readonly JsonSerializerSettings Lenient = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Ignore, // Prose may add fields; the game reads what it knows
            NullValueHandling = NullValueHandling.Include,
        };

#pragma warning disable CS0649 // filled by Json.NET
        private sealed class TextFile
        {
            public string Schema;
            public string Kind;
            public Dictionary<string, TextEntry> Texts = new Dictionary<string, TextEntry>();
        }

        private sealed class TextEntry
        {
            public string Key;
            public string Id;
            public string Guid;
            public int Version;
            public string Source;
            public string Hash;
            public JObject Payload;
        }
#pragma warning restore CS0649

        /// <summary>Every text key the gameplay data defines → its kind (tools/prose_keys.py game_keys): a key exists
        /// exactly when the record it names does.</summary>
        public static Dictionary<string, string> Keys(ContentDb db)
        {
            var k = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var d in db.DialogueOrder)
            {
                k["dialogue:" + d.Id] = "conversation";
                if (d.HasCrawl) k["crawl:dialogue/" + d.Id] = "crawl";
            }
            if (db.Campaign.Opening != null)
                for (int n = 1; n <= db.Campaign.Opening.Pages.Count; n++) k[CrawlDef.OpeningKey(n)] = "crawl"; // GG-T1363
            if (db.Campaign.Ending != null) k["crawl:ending"] = "crawl";
            foreach (var ch in db.Campaign.Chapters) if (ch?.Id != null) k[CrawlDef.ChapterKey(ch.Id)] = "crawl"; // GG-T386
            foreach (var t in db.Campaign.Themes) if (t?.Id != null && t.HasCrawl) k[ThemeDef.CrawlKey(t.Id)] = "crawl"; // GG-T1478
            foreach (var c in db.Classes.Values)
            {
                k["class:" + c.Id] = "description";
                for (int n = 0; n < c.BossPhases.Count; n++) k[$"bark:bossphase/{c.Id}/{n}"] = "bark";
            }
            foreach (var i in db.Items.Values) k["item:" + i.Id] = "description";
            foreach (var a in db.ArmorSetOrder) k["armorset:" + a.Id] = "description";
            foreach (var npc in DialogueDef.Npcs) k["npc:" + npc] = "description";
            foreach (var b in DialogueDef.ShopBarks) k["bark:shop/" + b] = "bark"; // GG-T570
            foreach (var a in AdviceKinds) k[AdviceKey + a] = "bark"; // GG-T1461
            foreach (var u in UiIds) k[UiKey + u] = "description"; // GG-T3159
            foreach (var u in PassiveDef.UiIds(db.Passives)) k[UiKey + u] = "description"; // GG-T3259: a passive's name, short, tip; its effect's rule
            foreach (var key in DescribedKeys(db).Values) k[key] = "description"; // GG-T374
            k[CommanderKey] = "description"; // GG-T1591
            foreach (var r in db.RegionRuleOrder) k["rule:" + r.Id] = "description"; // GG-T359: payload name + short
            foreach (var o in db.OrderOrder) // GG-T1465: an order's name + short, and the Commander's lines issuing it
            {
                k[OrderDef.TextKey(o.Id)] = "description";
                k[OrderDef.BarkKey(o.Id)] = "bark";
            }
            foreach (var d in db.Duos) if (!string.IsNullOrWhiteSpace(d.Id)) k[DuoDef.TextKey(d.Id)] = "description"; // GG-T1310: label + short
            foreach (var st in db.Settlements.Values) // GG-T2730: a settlement's name and each of its vendors' (payload name + short)
            {
                if (string.IsNullOrWhiteSpace(st?.Id)) continue;
                k[st.TextKey] = "description";
                foreach (var v in st.Vendors) if (!string.IsNullOrWhiteSpace(v?.Id)) k[v.TextKey(st.Id)] = "description";
            }
            foreach (var s in db.StageOrder)
                for (int w = 0; w < s.Waves.Count; w++)
                    if (!string.IsNullOrEmpty(s.Waves[w].SurpriseSpeaker)) k[$"bark:surprise/{s.Id}/{w}"] = "bark";
            foreach (var q in db.QuestOrder) k["quest:" + q.Id] = "quest";
            foreach (var g in db.GlossaryOrder) k["glossary:" + g.Id] = "glossary";
            foreach (var u in db.Caravan.Values) if (!string.IsNullOrEmpty(u.Crew)) k["bark:caravan/" + u.Id] = "bark";
            foreach (var m in db.Mercenaries)
            {
                k[$"bark:merc/{m.Class}/pitch"] = "bark";
                k[$"bark:merc/{m.Class}/renewal"] = "bark";
            }
            foreach (var e in db.CodexOrder) if (!string.IsNullOrWhiteSpace(e?.Key)) k[CodexDef.TextKey(e.Key.Trim())] = "description"; // GG-T936 (optional)
            foreach (var s in db.StorylineOrder) // GG-T2929: a storyline's own crawls (optional until authored)
                foreach (var key in s.CrawlKeys())
                    if (key.StartsWith(Storylines.KeyPrefix, StringComparison.Ordinal)) k[key] = "crawl";
            return k;
        }

        /// <summary>A stable id piece, as tools/prose_keys.py slug: lowercase, each run of other characters one '-', no
        /// edge dashes ("Sister Ilsabet" → "sister-ilsabet").</summary>
        public static string Slug(string s)
        {
            var sb = new System.Text.StringBuilder();
            bool dash = false;
            foreach (var ch in (s ?? "").ToLowerInvariant())
            {
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9')) { if (dash && sb.Length > 0) sb.Append('-'); sb.Append(ch); dash = false; }
                else dash = true;
            }
            return sb.ToString();
        }

        /// <summary>Prefix of the GG-T374 description keys (tools/prose_keys.py description_keys).</summary>
        public const string PlaceKey = "place:", FactionKey = "faction:", CharacterKey = "character:";

        /// <summary>GG-T1591: the Commander's description key (tools/prose_keys.py description_keys); story beats speak
        /// as $commander.</summary>
        public const string CommanderKey = CharacterKey + "commander";
        /// <summary>GG-T1461: prefix of the Commander's battle advice barks, "bark:commander/advice/&lt;kind&gt;" (§9.2.1).</summary>
        public const string AdviceKey = "bark:commander/advice/";
        /// <summary>GG-T1461: the advice kinds (tools/prose_keys.py COMMANDER_ADVICE): move (a positioning move, no pincer
        /// yet), pincer (a pincer is reachable), skill (a spell or skill to use), guard (nothing good to do), tip (set up a trap).</summary>
        public static readonly string[] AdviceKinds = { "move", "pincer", "skill", "guard", "tip" };
        /// <summary>GG-T1461: the tokens an advice line may use, filled by the battle HUD: {hero} and {ability}.</summary>
        public static readonly string[] AdviceTokens = { "hero", "ability" };

        /// <summary>GG-T3159: prefix of the interface's own words, "ui:&lt;id&gt;" (a description, payload "short").</summary>
        public const string UiKey = "ui:";
        /// <summary>GG-T3159: the interface lines (tools/prose_keys.py UI_LINES): toasts, hints and help the App shows. Any
        /// {token} in them is filled where shown.</summary>
        public static readonly string[] UiIds =
        {
            "common/deleted", "save/failed", "settings/save-failed", "settings/how-to-play",
            "settings/how-to-play-text", "battle/wait-turn", "battle/cant-win", "battle/pickup",
            "battle/pickup-dropped", "battle/pickup-grabbed", "mana/points", "mana/from-bar", "mana/fills",
            "mana/gain", "dev/already-on", "dev/on", "feedback/empty", "blacksmith/costs", "shop/restocks",
            "profile/playing-as", "profile/create-failed", "profile/delete-failed", "store/wrong-answer",
            "saves/checking-cloud", "saves/unreadable", "saves/code-copied", "saves/imported", "equip/best-on",
            "equip/tap-again", "travel/ahead", "travel/beat-boss", "travel/nothing-waits", "travel/road-closed",
            "travel/road-quiet", "stage/no-battle", "merc/price-changed", "hunt/no-game", "season/tier",
            "season/need-shards", "wardrobe/not-yours", "crawl/tap-skip", "windows/discarded", "windows/locked",
            "windows/preset-name", "windows/name-taken", "windows/slots-full", "windows/cant-save",
            "hub/meal-malnourished", "hub/meal-fed-one", "hub/meal-fed-many", "hub/meal-next",
            "tutorial/pincer/title", "tutorial/pincer/short", "tutorial/pincer/text", "tutorial/pincer/example",
            "tutorial/pincer/hint", "tutorial/read/title", "tutorial/read/short", "tutorial/read/text",
            "tutorial/read/example", "tutorial/shove/title", "tutorial/shove/short", "tutorial/shove/text",
            "tutorial/shove/example", "tutorial/shove/hint", "tutorial/hold/title", "tutorial/hold/short",
            "tutorial/hold/text", "tutorial/hold/example", "tutorial/chain/title", "tutorial/chain/short",
            "tutorial/chain/text", "tutorial/chain/example", "tutorial/chain/hint", "tutorial/support/title",
            "tutorial/support/short", "tutorial/support/text", "tutorial/support/example", "tutorial/support/hint",
            "tutorial/spell/title", "tutorial/spell/short", "tutorial/spell/text", "tutorial/spell/example",
            "tutorial/buffs/title", "tutorial/buffs/short", "tutorial/buffs/text", "tutorial/buffs/example",
            "tutorial/timeline/title", "tutorial/timeline/short", "tutorial/timeline/text",
            "tutorial/timeline/example", "tutorial/taunt/title", "tutorial/taunt/short", "tutorial/taunt/text",
            "tutorial/taunt/example", "tutorial/guard/title", "tutorial/guard/short", "tutorial/guard/text",
            "tutorial/guard/example", "tutorial/pickup/title", "tutorial/pickup/short", "tutorial/pickup/text",
            "tutorial/pickup/example", "tutorial/pickup/hint", "tutorial/interrupt/title", "tutorial/interrupt/short",
            "tutorial/interrupt/text", "tutorial/interrupt/example", "tutorial/interrupt/hint",
            "tutorial/plate/title", "tutorial/plate/short", "tutorial/plate/text", "tutorial/plate/example",
            "tutorial/immune/title", "tutorial/immune/short", "tutorial/immune/text", "tutorial/immune/example",
            "tutorial/bolt/title", "tutorial/bolt/short", "tutorial/bolt/text", "tutorial/bolt/example",
            "tutorial/pincer-front/hint", "tutorial/move-hint", "common/on", "common/off", "common/open",
            "settings-dev/heading", "settings-dev/cheats", "settings-dev/perf-hud", "settings-dev/gallery",
            "settings-dev/cheats-off", "settings-dev/no-save", "settings-dev/gold", "settings-dev/gold-value",
            "settings-dev/gold-done", "settings-dev/items", "settings-dev/items-value", "settings-dev/items-done",
            "settings-dev/stages", "settings-dev/stages-value", "settings-dev/stages-done", "settings-dev/stations",
            "settings-dev/stations-done", "settings-dev/level", "settings-dev/level-value", "settings-dev/level-done",
            "settings-dev/shards", "settings-dev/shards-value", "settings-dev/shards-done", "settings-dev/story",
            "settings-dev/story-done", "inspect/spell-cost", "inspect/spell-cost-short", "inspect/spell-row",
            "abilities/spell-cost", "abilities/no-mana", "battle/guard-banked", "battle/guard-log",
            "battle/mana-grant-log", "battle/mana-full-log", "hub/road-mana", "hub/road-no-mana",
            "hub/road-mana-wounds", "hub/road-wounds", "items/battle-start-mana",
            "tutorial/drill-of", "tutorial/lesson-of", "tutorial/next-wave", "tutorial/got-it", "tutorial/next",
            "tutorial/skip", "tutorial/new", "tutorial/system/guard/title", "tutorial/system/guard/text",
            "tutorial/system/combo/title", "tutorial/system/combo/text", "tutorial/system/reinforce/title",
            "tutorial/system/reinforce/text", "tutorial/system/heavy/title", "tutorial/system/heavy/text",
            "tutorial/system/tactical/title", "tutorial/system/tactical/text", "tutorial/system/hidden/title",
            "tutorial/system/hidden/text", "tutorial/system/sunder/title", "tutorial/system/sunder/text",
            "tutorial/system/pincer-front/title", "tutorial/system/pincer-front/text", "tutorial/system/potion/title",
            "tutorial/system/potion/text", "tutorial/system/pickup/text", "tutorial/system/amplifier/text",
            "coach/heavy", "coach/mark-holds", "coach/mark-faded", "coach/mark-fading-yours",
            "coach/mark-fading-theirs", "coach/mark/tile", "coach/mark/firewall", "coach/mark/mine",
            "coach/combo-rank", "coach/lift-cancel", "coach/read-card", "coach/tap-info", "coach/immune-card",
            "coach/tap-the", "coach/tap", "coach/aim-unit",
            "coach/aim-tile", "coach/buff-pips", "coach/timeline-next", "coach/timeline-flow", "coach/timeline-ringed",
            "coach/guard-mana", "coach/tap-guard", "coach/mana-bar", "coach/ability-bar", "coach/plate",
            "coach/arrived", "coach/arrived-icon", "coach/pickup", "coach/amplifier", "pickup/heal", "pickup/hasten",
            "amp/name", "amp/kind", "amp/rule", "amp/charge", "amp/shove", "amp/summary", "pause-dev/kill",
            "pause-dev/win", "pause-dev/heal", "pause-dev/shard", "pause-dev/magic-shard", "pause-dev/shard-combo",
            "pause-dev/mana", "pause-dev/speed", "pause-dev/speed-value", "pause-dev/instant", "pause-dev/instant-on",
            "pause-dev/instant-off",
            "coach/lesson", "camp-coach/kicker", "camp-coach/station/shop/title", "camp-coach/station/shop/text",
            "camp-coach/station/blacksmith/title", "camp-coach/station/blacksmith/text",
            "camp-coach/station/alchemist/title", "camp-coach/station/alchemist/text",
            "camp-coach/station/enchantress/title", "camp-coach/station/enchantress/text",
            "camp-coach/station/summon/title", "camp-coach/station/summon/text", "camp-coach/graduate/title",
            "camp-coach/graduate/text", "camp-coach/graduate/text-skipped", "camp-coach/graduate/ok",
            "camp-coach/adventure/title", "camp-coach/adventure/start", "camp-coach/adventure/text",
            "camp-coach/road/kicker", "camp-coach/road/title", "camp-coach/road/text", "camp-coach/road/camp-kit",
            "camp-coach/road/next-stop", "camp-coach/road/here-battle", "camp-coach/road/make-camp",
            "camp-coach/road/here-spot", "camp-coach/road/camp-here", "camp-coach/board/title",
            "camp-coach/board/text", "camp-coach/board/node", "camp-coach/tap-heroes", "camp-coach/tap-abilities",
            "camp-coach/tap-skill-hex", "camp-coach/tap-repair", "camp-coach/tap-buy", "camp-coach/tap-items",
            "camp-coach/tap-equip", "camp-coach/tap-learn", "camp-coach/tap-slot", "camp-coach/cart-potion",
            "camp-coach/repair/title", "camp-coach/repair/text", "camp-coach/repair/all", "camp-coach/potion/title",
            "camp-coach/potion/text", "camp-coach/potion/tap-potion", "camp-coach/codex/title",
            "camp-coach/codex/text", "camp-coach/equip/title", "camp-coach/equip/text", "camp-coach/equip/tap-slot",
            "camp-coach/equip/compare", "camp-coach/equip/again", "camp-coach/sunder/title", "camp-coach/sunder/text",
            "camp-coach/bolt/kicker", "camp-coach/bolt/title", "camp-coach/bolt/text", "camp-coach/tip/recipe",
            "camp-coach/tip/mend", "camp-coach/tip/draw", "camp-coach/tip/auto-equip", "camp-coach/tip/armor",
            "camp-coach/tip/here",
            "vendor/aetherist/name", "vendor/aetherist/refine", "vendor/aetherist/refine-caption",
            "vendor/aetherist/talk", "vendor/aetherist/buy-dust", "vendor/aetherist/buy-panel", "vendor/max",
            "vendor/costs", "vendor/needs", "vendor/aetherist/buy", "vendor/aetherist/buy-commit",
            "vendor/aetherist/refine-panel", "vendor/aetherist/refine-button", "vendor/aetherist/short",
            "vendor/aetherist/refine-commit", "vendor/alchemist/name", "vendor/alchemist/brew-caption",
            "vendor/alchemist/talk", "vendor/blacksmith/name", "vendor/blacksmith/forge",
            "vendor/blacksmith/forge-caption", "vendor/blacksmith/repair", "vendor/blacksmith/repair-caption-workshop",
            "vendor/blacksmith/repair-caption", "vendor/blacksmith/talk", "vendor/blacksmith/upgrade",
            "vendor/blacksmith/salvage", "vendor/enchantress/name", "vendor/enchantress/locked",
            "vendor/enchantress/enchant-caption", "vendor/enchantress/talk", "vendor/merchant/name",
            "vendor/merchant/buy-caption", "vendor/merchant/sell-caption", "vendor/merchant/talk", "camp/verb/brew",
            "camp/verb/enchant", "camp/verb/craft", "camp/verb/learn", "camp/tile/summon-circle", "camp/group/craft",
            "camp/group/journal",
            "panel/no-hero", "panel/trap", "panel/no-trap", "panel/acted", "panel/aim-unit", "panel/aim-multi",
            "panel/aim-direction", "panel/tap-move-one", "panel/tap-move", "panel/examine", "panel/examine-card",
            "panel/hint-use", "panel/hint-guard", "panel/hint-drag", "panel/hint-trap", "panel/info-tip",
            "panel/resting", "panel/resting-row", "panel/vanished", "panel/vanished-row", "panel/tip/repeat",
            "panel/tip/move", "panel/tip/hold", "verb/use", "verb/cast", "verb/perform", "aim/tile", "aim/foe",
            "aim/ally", "aim/unit", "aim/tiles", "aim/foes", "aim/allies", "aim/units", "battle/now", "battle/info", "battle/magnifier", "battle/magnifier-tip",
            "battle/close", "battle/back", "battle/cancel", "battle/move", "battle/ask",
            "hud/crucible-goal", "hud/crucible-wave", "hud/wave", "hud/level", "hud/health", "hud/mana",
            "hud/spells-ready", "hud/speed-only", "hud/charging", "hud/frozen", "hud/acts-next", "hud/acts-in",
            "hud/plate-name", "hud/plate-live",
            "hud/plate-live-unyielding", "hud/side/down", "hud/side/up", "hud/side/right", "hud/side/left", "hud/corpse",
            "hud/corpse-foe", "hud/buff-turns", "hud/buff-secs", "hud/teleport", "hud/no-one", "hud/on-self", "hud/on",
            "hud/skills", "hud/item-left", "hud/skill-ready-in", "hud/skill-recharge", "hud/skill",
            "hud/spell-charges", "hud/instant", "status/stunned", "status/stunned-text", "status/vanished",
            "abilities/ready-charges", "abilities/ready-spell", "abilities/ready", "abilities/ready-in-one",
            "abilities/ready-in", "abilities/none-left", "orders/used", "orders/no-target", "orders/aim-foe",
            "orders/aim-two", "orders/aim-swap", "orders/log", "orders/focused", "combat/respite", "combat/armored",
            "combat/dodge", "combat/resolve", "tap-move/strike", "tap-move/pushed", "timeline/round",
            "timeline/fits-both", "timeline/fits-move", "timeline/fits-skill", "timeline/fits-guard",
            "timeline/one-hero", "timeline/fit-move", "timeline/fit-skill", "timeline/boss", "pause/title", "pause/resume",
            "pause/auto-on", "pause/auto-off", "pause/log", "pause/settings", "pause/note", "pause/how-to-play",
            "pause/leave-crucible", "pause/keep-all", "pause/leave-confirm-one", "pause/leave-confirm", "pause/leave",
            "pause/retreat", "pause/keep-pct", "pause/retreat-confirm", "pause/log-empty",
            "callout/afterimage", "callout/anchored", "callout/braced", "callout/scuffed", "choir/answers",
            "choir/swells", "combo/rank", "callout/float", "callout/linked", "callout/echo", "callout/magnetize",
            "callout/redirect", "callout/sabotaged", "callout/crushed", "callout/substitution", "callout/stolen",
            "tame/tamed", "callout/tamed", "tame/resisted", "tame/bonded", "tame/bond", "tame/breaks-free",
            "callout/vanish", "callout/vault", "wanderer/needs", "wanderer/brought", "wanderer/joins",
            "wanderer/trusts", "wanderer/trust", "tempo/up", "tempo/down", "tempo/slowed", "tempo/hastened",
            "tempo/normal", "recruit/talk", "recruit/wants-more", "recruit/apart", "recruit/wants", "recruit/paid",
            "recruit/joins", "region/rule", "callout/click", "region/hazard-lands", "region/hazard", "region/lands",
            "region/lands-on-one", "region/lands-on", "callout/squish", "callout/broke-through", "callout/blocked",
            "callout/bashed", "callout/down", "callout/hatched", "wave/cleared", "wave/crucible-cleared",
            "wave/cleared-coins", "wave/coins", "wave/loot", "wave/joins", "wave/remains", "wave/rises", "wave/egg",
            "wave/hatches", "wave/unknown-foe", "callout/enraged", "wave/crucible-first", "wave/crucible-level",
            "wave/elites-one", "wave/elites", "wave/float", "wave/foes-one", "wave/foes", "wave/of", "wave/round",
            "wave/round-feed", "callout/revived", "mint/rule", "mint/mana", "callout/pushback", "callout/steady",
            "callout/stagger", "callout/haste", "turn/feed", "turn/banner", "cast/spell", "cast/on", "cast/down-line",
            "cast/charges", "cast/casts", "callout/charging", "callout/casting", "callout/clutch", "cast/clutch-play",
            "cast/targets", "mint/pincer", "mint/critical", "mint/clutch", "mint/amplifier",
            "mint/guard", "mint/support", "mint/passive", "mint/armor", "mint/steal", "mint/item", "mint/aether",
            "mint/battle-start", "mint/carried", "mint/time-bank", "mint/pickup",
            "vendor/build-name", "vendor/no-recipes", "vendor/need-ingredients", "vendor/need-materials",
            "vendor/missing", "vendor/pick-recipe", "vendor/coming-later", "vendor/opens", "vendor/needs-rank",
            "vendor/spend", "vendor/verb-what", "vendor/build-cost", "vendor/the-facility", "vendor/build",
            "vendor/close-to-recipe", "vendor/requires-rank", "vendor/needs-facility", "vendor/blacksmith/first-forge",
            "vendor/blacksmith/first-armor", "vendor/alchemist/rarer", "vendor/blacksmith/upgrade-confirm",
            "vendor/blacksmith/salvage-empty", "vendor/blacksmith/salvage-help", "vendor/blacksmith/broken",
            "vendor/blacksmith/breaks-into", "vendor/blacksmith/salvage-commit", "vendor/blacksmith/repair-help",
            "vendor/blacksmith/repair-help-salvage", "vendor/blacksmith/repair-none", "vendor/blacksmith/repair-all",
            "vendor/blacksmith/repairs-on-one", "vendor/blacksmith/repairs-on", "vendor/blacksmith/all-sound-one",
            "vendor/blacksmith/all-sound", "vendor/blacksmith/no-wear", "vendor/blacksmith/cheaper-wait",
            "vendor/blacksmith/wear-cost", "vendor/blacksmith/salvage-instead",
            "vendor/blacksmith/salvage-over-repair", "vendor/blacksmith/destroy-commit", "vendor/enchantress/armor",
            "vendor/enchantress/weapons", "vendor/enchantress/worn-armor", "vendor/enchantress/no-armor",
            "vendor/enchantress/piece", "vendor/enchantress/bound", "vendor/enchantress/unbound",
            "vendor/enchantress/commit", "vendor/enchantress/pick", "vendor/enchantress/heading", "vendor/have-line",
            "vendor/enchantress/first-free", "vendor/enchantress/wagon", "vendor/enchantress/already",
            "vendor/enchantress/into", "vendor/enchantress/replaces", "vendor/row/buy", "vendor/row/sell",
            "vendor/row/talk", "vendor/row/exit", "shop/bargain", "shop/nothing-to-sell", "shop/sold-out", "shop/own",
            "shop/receive", "shop/pay", "shop/item", "shop/items", "shop/sell-commit", "shop/bare", "shop/sold",
            "shop/pick-piece", "shop/durability", "shop/used-warn", "shop/owned", "shop/buy-for",
            "vendor/aetherist/rate", "vendor/aetherist/rate-shards",
            "pincer/chain", "pincer/support-tag", "pincer-mana/heroes", "pincer-mana/clean", "pincer-mana/chain",
            "pincer-mana/gain", "beat/pincer", "beat/charge", "beat/cast", "beat/ability", "beat/lay-trap",
            "beat/bolt", "beat/strike", "beat/exclaim", "battle/actor-action", "outcome/ko", "outcome/ko-pct",
            "intent/up-to", "intent/a-foe", "intent/will-ko", "intent/ko-chance", "intent/next-hit", "input/wanderer",
            "input/tamed", "input/cant-move", "input/party-acted", "input/drop-marked", "input/heroes",
            "input/can-act-secs", "input/can-act", "input/move-any-secs", "input/move-any", "input/rally",
            "input/for-any-hero", "input/too-little", "input/times-up", "input/hold-secs", "input/shoving",
            "input/shoving-one", "pincer/callout-n", "pincer/callout", "input/shove", "input/shove-n", "input/shatter",
            "input/weapon", "input/shard-combo", "input/shard-combo-n", "input/shard-falls", "inspect/charges-left",
            "inspect/recharging-one", "inspect/recharging", "inspect/tap-to-aim", "inspect/spell-lands",
            "inspect/foe-spell-lands", "inspect/prone", "inspect/row-item", "inspect/row-skill-cd",
            "inspect/row-skill", "inspect/row-spell", "inspect/row", "inspect/empty-tile", "inspect/terrain", "inspect/rule",
            "inspect/region-rule", "inspect/pickup-walk", "inspect/pickup-fades-one", "inspect/pickup-fades",
            "inspect/mark-blocks", "inspect/mark-harmful", "inspect/mark-counter", "inspect/marked-tile",
            "outcome/mana", "outcome/fills-one", "outcome/fills", "inspect/move-cancelled", "battle/shields-up",
            "battle/item-used", "pincer/chain-callout", "pincer/enemy", "pincer/feed", "pincer/feed-chain",
            "pincer/feed-enemy", "pincer/feed-enemy-chain", "pincer/support", "pincer/bond", "pincer/bond-damage",
            "amp/spawned", "amp/shoved", "amp/billboard", "callout/amplified",
            "camp/tile/bounties", "bounty/reward-tome", "bounty/wanted", "bounty/help", "bounty/empty",
            "bounty/variant", "bounty/reward", "bounty/sp-each", "bounty/claim", "bounty/hunting",
            "bounty/stop-confirm", "bounty/stop", "bounty/take", "camp/tile/crucible", "crucible/title",
            "crucible/intro", "crucible/first-wave", "crucible/first-wave-value", "crucible/horde",
            "crucible/horde-value", "crucible/pay", "crucible/pay-value", "crucible/foes", "crucible/families-one",
            "crucible/families", "crucible/show-names", "crucible/hide-names", "crucible/record", "crucible/best",
            "crucible/best-value", "crucible/none-yet", "crucible/runs", "crucible/runs-value", "crucible/team",
            "crucible/change-team", "crucible/cost", "crucible/enter", "camp/tile/bestiary", "bestiary/met",
            "bestiary/elsewhere", "bestiary/region-met", "bestiary/to-meet", "bestiary/tap", "bestiary/unknown",
            "bestiary/unmet-region-one", "bestiary/unmet-region", "bestiary/unmet-outside-one",
            "bestiary/unmet-outside", "bestiary/defeated", "bestiary/known", "bestiary/drops", "bestiary/speed",
            "bestiary/spd", "bestiary/stats", "bestiary/hp-at-1", "bestiary/eva", "bestiary/elements",
            "bestiary/abilities", "bestiary/known-all", "bestiary/known-elements", "bestiary/known-stats",
            "bestiary/known-speed", "bestiary/known-name", "camp/tile/caravan", "caravan/intro", "caravan/level",
            "caravan/now", "caravan/next", "caravan/crew", "caravan/maxed", "caravan/buy-confirm",
            "camp/value/set-up-camp", "camp/value/food", "camp/value/no-meal", "camp/tile/journey", "camp/value/stage",
            "camp/value/train", "camp/value/points", "camp/tile/heroes", "camp/tile/rest", "camp/tile/respec",
            "camp/tile/inn", "camp/tile/items", "camp/value/upgrades", "camp/tile/quests", "camp/value/to-hand-in",
            "camp/value/under-way", "camp/value/to-collect", "camp/value/hunting", "camp/tile/mercenaries",
            "camp/value/hired", "camp/tile/talk", "camp/value/new", "camp/tile/codex", "camp/tile/settings",
            "camp/tile/new-game-plus", "camp/tile/quit", "camp/value/endless", "camp/value/best-one",
            "camp/value/best", "vendor/nothing-to-say", "vendor/talk-to", "vendor/exit-camp", "vendor/exit-settlement",
            "bounty/banner", "bounty/float", "bounty/slain", "bounty/slain-float", "callout/clang", "callout/clang-n",
            "callout/shattered", "callout/armor-broken", "support/bond-tag", "support/feed", "support/feed-what",
            "support/float", "support/float-what", "support/passive-max", "support/passive-max-float", "combat/miss", "combat/feed-hit", "combat/feed-hit-from",
            "combat/crit", "combat/note", "combat/feed-heal", "combat/feed-defeated", "combat/tally-amp",
            "callout/too-heavy", "orders/callout-foe", "orders/callout", "orders/focus", "callout/rage",
            "callout/rule-breaker", "shard/falls", "shard/falls-magic", "shard/combo", "tap-move/cant-reach",
            "tap-move/pincer", "tap-move/pincer-n", "tap-move/secs", "aim/no-target", "slot/locked",
            "slot/too-little", "slot/no-targets", "slot/empty", "aim/picks-full", "aim/picked", "guest/talk",
            "guest/wanderer", "guest/tamed", "guest/guest",
            "abilities/none-yet", "abilities/hp", "abilities/ready-count", "abilities/gear", "abilities/gear-from",
            "abilities/gear-tip", "hud/unknown-hp", "hud/evasion",
            "inspect/skills", "timeline/gap", "timeline/hero-turn", "timeline/you", "timeline/now",
            "common/cancel", "common/skip", "common/continue", "common/play", "common/equip", "common/equipped",
            "charselect/title", "charselect/hint", "charselect/lock-in", "charselect/every-hero",
            "charselect/party-complete", "charselect/locked-in", "charselect/chosen", "charselect/lock-in-ask",
            "charselect/tap-first", "credits/title", "credits/thanks", "demo/full-game", "demo/title-term",
            "demo/title-tip", "demo/skipped", "demo/skipped/lands", "demo/skipped/lands/tip", "demo/skipped/battles",
            "demo/skipped/battles/tip", "demo/skipped/council", "demo/skipped/council/tip", "demo/skipped/road",
            "demo/skipped/road/tip", "demo/buy", "demo/buy-term", "demo/buy-tip", "demo/soon", "demo/pledge",
            "demo/pledge-term", "demo/pledge-tip", "demo/replay", "demo/replay-tip", "demo/chapters", "demo/chapter",
            "demo/chapter-tip", "pioneer/title", "pioneer/thanks", "pioneer/pack", "pioneer/count", "pioneer/camp-kit",
            "pioneer/continue-tip", "pioneer/frame", "pioneer/frame-name", "pioneer/frame-tip", "pioneer/yours",
            "pioneer/equip-tip", "pioneer/frame-equipped", "saves/choose-slot", "saves/choose-save", "saves/slot",
            "saves/slot-damaged", "saves/slot-empty", "saves/slot-value", "saves/slot-note", "saves/restore",
            "saves/restored-none", "saves/restored-one", "saves/restored", "saves/overwrite-ask", "saves/overwrite",
            "saves/overwrite-damaged", "newgame/ask", "newgame/prologue-veteran", "newgame/prologue",
            "newgame/play-prologue", "newgame/drills-veteran", "newgame/drills", "newgame/play-drills",
            "newgame/skip-to-camp", "title/tagline", "title/start", "title/load", "title/profile", "title/settings",
            "title/about", "title/version", "title/continue-line", "title/demo-play", "title/demo-begin",
            "title/demo-play-tip", "title/demo-buy-tip", "about/version", "about/engine", "about/legal", "about/privacy",
            "about/terms", "about/notices", "profile/create-title", "profile/create-ask", "profile/create-name-note",
            "profile/create-settings-note", "profile/create",
            "common/back", "common/buy", "common/delete", "common/ok", "profile/list-title", "profile/choose",
            "profile/list-note", "profile/playing", "profile/rename", "profile/new", "profile/delete-ask",
            "profile/delete-ask-last", "profile/new-title", "profile/rename-title", "profile/name-ask",
            "profile/rename-ask", "profile/name-empty", "profile/name-invalid", "profile/name-taken",
            "profile/create-retry", "profile/rename-retry", "saves/export-title", "saves/export-ask",
            "saves/export-note", "saves/slot-n", "saves/export-empty", "saves/copy-code", "saves/import-title",
            "saves/import-ask", "saves/import-note", "saves/paste", "saves/into-slot", "saves/slot-free",
            "saves/slot-used", "saves/import-full", "saves/import", "saves/import-no-profile", "saves/import-pick",
            "saves/import-in-use", "saves/import-no-space", "settings/px", "store/offer-open", "result/rest-on-road", "paywall/retired", "paywall/lucky-refunded", "tutorial/walls/title", "tutorial/walls/short", "tutorial/walls/text", "tutorial/walls/example", "coach/walls", "coach/walls-open", "panel/hint-walls", "lore/ability-currency-caps", "abilities/price-tip", "mint/stagger", "lore/forfeit-turn-for-ability-currency-caps", "lore/ability-currency", "lore/forfeit-turn-for-ability-currency", "lore/forfeit-turn-for-ability-currency-gerund", "lore/forfeit-turn-for-ability-currency-past", "lore/forfeit-turn-for-ability-currency-third", "hud/side/front", "hud/side/back", "hud/side/flank-left", "hud/side/flank-right", "hud/plate-wall", "hud/plate-wall-unyielding", "hud/plate-open", "hud/plate-sep", "inspect/kind/skill-spends-turn", "iap/busy", "iap/no-account", "iap/not-on-sale", "iap/paid-pending", "iap/refund-reversed", "store/gain-join", "inspect/does/damage-amount", "inspect/does/damage", "inspect/does/damage-stat", "inspect/does/pushback", "common/unknown", "store/paid-summons-awaiting", "store/paid-summons-blocked", "store/lucky-awaiting", "store/lucky-blocked", "store/not-connected", "store/unconnected-status", "store/no-such-product", "store/account-limit", "store/gain-plus", "store/gain-unlocked", "store/gain-cosmetic", "store/gain-cosmetics", "store/gain-delivered", "store/gain-delivered-unnamed", "store/dev-status", "store/dev-restore", "store/dev-granted", "store/dev-no-wallet", "store/dev-grant-failed", "store/limit-off", "store/limit-over", "store/no-limit", "store/limit-default", "store/limit-off-short", "store/band/under-13", "store/band/teen", "store/band/adult", "store/product/starter-pack", "store/product/season-pass-s1", "store/product/cosmetic-frames-1", "store/product/cosmetic-themes-1", "store/product/cosmetic-backdrops-1", "iap/restored-gains", "iap/granted-unsaved", "iap/granted-thanks", "inspect/kind/item", "inspect/kind/passive", "inspect/kind/reactive", "inspect/kind/skill-recharge", "inspect/kind/skill-free", "inspect/kind/spell-charge", "inspect/kind/spell-instant", "inspect/kind/skill-momentum", "inspect/kind/spell-momentum", "inspect/kind/item-momentum", "announce/knocked-back", "keyword/heavy-line", "keyword/heavy-floating-line", "keyword/agile-line", "buff/does/tick-damage", "buff/does/tick-heal", "buff/does/immobile", "buff/does/roots", "buff/does/heavy", "buff/does/braces", "buff/does/ends-on-action", "buff/does/frightens", "buff/does/rages", "buff/does/links", "buff/does/intercepts", "buff/does/taunts", "buff/does/hides", "buff/does/halts-timeline", "buff/does/blocks-spells", "buff/does/deals-more", "buff/does/deals-less", "buff/does/takes-less", "buff/does/takes-more", "buff/does/takes-more-physical", "buff/does/slower", "buff/does/faster", "buff/does/tempo-down", "buff/does/tempo-up", "buff/does/misses", "buff/does/breaks-on-hit", "buff/does/breaks-on-move", "buff/does/floating", "buff/does/plate-chip-one", "buff/does/plate-chip", "buff/does/evasion", "buff/does/beneficial", "buff/does/harmful", "inspect/does/may-apply", "inspect/does/applies", "inspect/status/buff", "inspect/status/debuff", "inspect/status/left-turns", "inspect/status/left-secs", "inspect/status/lasts-turns", "inspect/status/lasts-secs", "inspect/status/row", "inspect/status/row-left", "inspect/status/does-lasts-turns", "inspect/status/does-lasts-secs", "summon/odds/none", "summon/odds/one", "summon/odds/each", "iap/no-answer", "iap/no-answer-yet", "iap/status/connected", "iap/status/connecting", "iap/status/unavailable", "iap/status/unavailable-why", "iap/store/app-store", "iap/store/google-play", "iap/dropped", "iap/no-product", "iap/processing", "iap/already-delivered", "iap/not-sold", "iap/owned", "iap/owned-unnamed", "iap/restored", "iap/restore-failed", "iap/restore-failed-why", "iap/awaiting-approval", "iap/cancelled", "iap/unavailable", "iap/earlier-pending", "iap/declined", "iap/failed", "restock/vendor/blacksmith", "restock/vendor/alchemist", "restock/vendor/enchantress", "restock/for-vendor", "restock/arrived", "craft/loss/enchant", "craft/loss/enchant-masterwork", "craft/loss/masterwork", "stamina/exhausted", "bestiary/learn/speed", "bestiary/learn/stats", "bestiary/learn/elements", "bestiary/learn/abilities", "bestiary/learn/about", "bestiary/element/none", "bestiary/element/only", "bestiary/element/immune", "bestiary/element/weak", "bestiary/element/resists", "bestiary/hint", "coach/loop-line", "forge/armor-locked", "repair/not-here", "demo/not-in-demo", "coach/skip", "coach/stop-drill", "coach/stop", "coach/skip-prologue", "coach/skip-prologue-yes", "coach/turn-off-ask", "coach/turn-off", "codex/none-found", "codex/none-yet", "codex/pick", "codex/see-also", "combat/true-wound", "combat/armor-broken", "skillhex/stat-node", "skillhex/open-slot", "skillhex/open-slot-text", "cosmetic/how/pass", "cosmetic/how/offer", "cosmetic/how/pioneer", "wound/this-hero", "wound/none", "wound/some-one", "wound/some", "app/quit-ask", "app/quit", "tome/teach-to", "tome/teach-to-n", "cloud-save/use", "windows/save-new", "craft/masterwork-odds", "shop/fit/nobody", "shop/fit/upgrade", "shop/fit/upgrade-also", "shop/fit/everyone", "shop/fit/some", "wound/healed", "wound/healed-one", "hero/next-ability", "bounty/clue", "restock/none", "restock/caption", "save-code/empty", "save-code/too-long", "save-code/not-a-code", "save-code/newer", "save-code/damaged", "save-code/too-large", "save-code/no-save", "save-code/other-version", "save-code/unreadable", "cloud-save/empty", "cloud-save/too-large", "cloud-save/damaged", "cloud-save/offer", "cloud-save/offer-replace", "seasonpass/cant/no-save", "seasonpass/cant/no-season", "seasonpass/cant/no-tier", "seasonpass/cant/claimed", "seasonpass/cant/needs-premium", "seasonpass/cant/needs-wallet", "seasonpass/cant/tier", "crucible/cant/no-save", "crucible/cant/on-road", "crucible/cant/no-party", "crucible/cant/no-foes", "quest/defeat", "quest/bring", "quest/flag", "quest/defeat-kin", "quest/recruit", "quest/reach-level", "quest/learn", "quest/pay", "quest/clear", "quest/term/max-heroes", "quest/term/max-heroes-one", "quest/term/none-fallen", "quest/clear-with", "quest/and", "quest/reward/gold", "quest/reward/items", "quest/reward/sp", "quest/reward/hero", "quest/reward/talk", "quest/any-hero", "quest/chain-done", "quest/chain", "objective/reach", "objective/default-hint", "objective/shop", "objective/shop-hint", "objective/equip", "objective/equip-hint", "objective/withdraw", "objective/withdraw-hint", "objective/hamlet", "objective/hamlet-hint", "objective/bridge", "objective/learn-sunder", "objective/rematch", "objective/learn-bolt", "objective/stone", "objective/vault", "objective/hand-in", "objective/quest-progress", "camptip/shop/title", "camptip/shop/text", "camptip/blacksmith/title", "camptip/blacksmith/text", "camptip/blacksmith-forge/title", "camptip/blacksmith-forge/text", "camptip/blacksmith-armor/title", "camptip/blacksmith-armor/text", "camptip/alchemist/title", "camptip/alchemist/text", "camptip/enchantress/title", "camptip/enchantress/text", "camptip/enchantress-weapons/title", "camptip/enchantress-weapons/text", "camptip/abilities/title", "camptip/abilities/text", "camptip/abilities-learn/title", "camptip/abilities-learn/text", "camptip/summon/title", "camptip/summon/text", "camptip/equip/title", "camptip/equip/text", "camptip/bounties/title", "camptip/bounties/text", "camptip/blacksmith/worn", "camptip/alchemist/ready", "camptip/alchemist/no-bottle", "camptip/blacksmith-forge/ready", "camptip/blacksmith-forge/short", "camptip/piece-of-set", "camptip/more-gold", "camptip/more", "camptip/and", "camptip/blacksmith-armor/ready", "camptip/blacksmith-armor/short", "camptip/enchantress/ready", "camptip/enchantress/short", "camptip/abilities-learn/first", "camptip/abilities-learn/first-slot", "inspect/does/revives", "inspect/does/heals", "inspect/does/knockback", "inspect/does/pull", "inspect/does/swap", "inspect/does/step-back", "inspect/does/tempo", "inspect/does/cleanse", "inspect/does/vault", "inspect/does/redirect", "inspect/does/afterimage", "inspect/does/steal-boon", "inspect/unit-title", "inspect/side/wanderer", "inspect/side/tamed-ally", "inspect/side/tamed", "inspect/side/neutral", "inspect/side/enemy", "inspect/bounty", "inspect/hp", "inspect/hp-unknown", "inspect/acts/charging", "inspect/acts/frozen", "inspect/acts/next", "inspect/acts/in-one", "inspect/acts/in", "inspect/tamed-for-good", "inspect/bond", "inspect/bond-full", "inspect/bond-filling", "inspect/trust", "inspect/trust-full", "inspect/trust-filling", "role/tank", "role/healer", "role/mage", "role/striker", "role/support", "role/ranged", "role/tamed", "kit/heavy", "kit/moves", "kit/shoots", "kit/casts", "kit/drains-tempo", "kit/lays", "kit/trail", "kit/on-hit", "kit/death-burst", "kit/immune", "respec/title", "respec/heroes", "respec/intro", "respec/owns-none", "respec/owns-none-one", "respec/value", "respec/hero", "respec/ask", "respec/nodes", "respec/nodes-one", "respec/points", "respec/points-one", "respec/pay", "respec/gear-lost", "respec/unequip-and-respec", "respec/closed-no-innkeeper", "respec/closed-on-road", "seasonpass/claimed", "seasonpass/claimed-one", "common/loading", "common/locked", "blacksmith/more", "blacksmith/at-tier", "settings/title", "settings/difficulty", "settings/spend-limit-value", "settings/spending-limit", "settings/delete-all", "settings/delete-all-erase", "settings/delete-all-ask", "settings/delete-all-delete", "settings/delete-all-ask-paid", "settings/delete-all-confirm", "settings/delete-all-done", "settings/delete-all-partial", "settings/section/accessibility", "settings/section/gameplay", "settings/section/sound", "settings/section/graphics", "settings/section/display", "settings/section/data", "settings/section/about", "settings/text-size", "settings/colorblind", "settings/reduce-motion", "settings/untimed-turns", "settings/windows", "settings/font", "settings/text-wrapping", "settings/battle-speed", "settings/confirm-actions", "settings/pincer-close-ups", "settings/board-grid", "settings/master-volume", "settings/music-volume", "settings/sound-volume", "settings/mute-music", "settings/mute-sound", "settings/mute-unfocused", "settings/quality", "settings/vsync", "settings/screen-shake", "settings/effects", "settings/frame-rate", "settings/window-mode", "settings/resolution", "settings/thumb-margin", "settings/ui-scale", "settings/transfer-save", "settings/import-save", "settings/privacy", "settings/terms", "settings/support", "settings/share-crash-reports", "settings/credits", "settings/drag-timer", "settings/wrap-hyphenate", "settings/wrap-word", "settings/quality-default", "settings/as-launched", "settings/fullscreen", "settings/windowed", "settings/copy-code", "settings/paste-code", "settings/version", "settings/play-drill", "wardrobe/title", "wardrobe/kind/frame",
            "wardrobe/kind/theme", "wardrobe/kind/backdrop", "wardrobe/no-wallet", "wardrobe/empty",
            "wardrobe/take-off", "wardrobe/equipped", "wardrobe/taken-off", "wardrobe/yours", "shop/short",
            "lucky/shards", "lucky/button", "lucky/pay-both", "lucky/spend", "variant/joins", "variant/hint",
            "variant/female", "variant/male", "commit/tap-ok", "commit/confirm", "commit/confirms",
            "common/done", "common/cant", "common/level", "common/begin", "hub/talk-new", "hub/rest-inn",
            "hub/well-rested-one", "hub/well-rested", "hub/break-camp", "hub/gossip", "hub/season-pass",
            "hub/season-claim", "hub/season-tier", "hub/next", "hub/recommended", "hub/progress", "hub/ngp-ask",
            "hub/fight", "hub/fight-cost", "hub/menu", "hub/quit-ask", "hub/quit", "hub/resume", "hub/camped-respec",
            "hub/camped", "hub/road-wounded-one", "hub/road-wounded", "hub/road-wounded-one-heal",
            "hub/road-wounded-heal", "hub/cast/shop/role", "hub/cast/shop/service", "hub/cast/blacksmith/role",
            "hub/cast/blacksmith/service", "hub/cast/alchemist/role", "hub/cast/alchemist/service",
            "hub/cast/aetherist/role", "hub/cast/aetherist/service", "hub/cast/enchantress/role",
            "hub/cast/enchantress/service", "hub/caravan", "hub/no-kit", "hub/inn-rested", "hub/camp-made-one",
            "hub/camp-made", "hub/title-ask", "hub/title", "hub/meals", "hub/meals-tip", "hub/meal-choose",
            "hub/meal-chosen", "hub/meal-tip", "settlement/townsfolk", "settlement/nothing-new", "settlement/new",
            "settlement/talk-tip", "settlement/offer", "settlement/quest-term", "settlement/quest-tip",
            "settlement/quiet", "settlement/replay", "settlement/crawl-term", "settlement/crawl-tip",
            "settlement/ware-one", "settlement/wares", "settlement/vendor-term", "settlement/vendor-tip",
            "settlement/restock-term", "settlement/restock-tip", "settlement/name", "region/cant-rest",
            "region/rested", "stage/battle", "stage/gone", "stage/battle-n", "stage/waves", "stage/enemy-level",
            "stage/state", "stage/cleared-hunt", "stage/cleared", "stage/new", "stage/travel", "stage/sets-out",
            "stage/stamina", "stage/stamina-cost", "stage/bounty", "stage/party", "stage/hero-line", "stage/no-party",
            "stage/change-party", "stage/locked", "stage/party-first", "stage/enter", "stage/bounty-clue",
            "stage/pick-region", "stage/region-cleared", "stage/region-cleared-rec", "stage/region-done", "stage/next",
            "stage/more-one", "stage/more", "stage/all-regions", "stage/completed", "stage/battles", "stage/row-open",
            "stage/row-locked", "stage/scouts", "stage/drops",
            "store/age-ask", "store/gate-ask", "store/rate", "store/about", "store/exchange-title", "store/max",
            "store/costs", "store/can-buy", "store/buy-title", "store/processing", "store/restore", "store/checking",
            "store/note-local", "store/note-flat", "store/quote", "store/exchange", "store/exchange-ask",
            "store/state/restoring", "store/state/processing", "store/no-answer", "season/title", "season/none",
            "season/claim-all", "season/tier-label", "season/all-reached", "season/xp-of", "season/earn",
            "season/premium-title", "season/premium-note", "season/buy", "season/short", "season/tier-n",
            "season/reached", "season/xp", "season/free", "season/premium", "season/claimed", "season/claim",
            "season/cant-claim", "season/unlock-ask", "season/unlocked", "shop/short-any", "shop/title", "shop/offers",
            "shop/tab/pass", "shop/tab/cosmetics", "shop/price", "shop/left", "shop/cosmetic", "shop/cosmetics",
            "shop/no-offers", "shop/no-offers-yet", "shop/got", "paywall/secs", "paywall/refill-ask", "paywall/refill",
            "paywall/resting", "paywall/stamina", "paywall/unlimited", "paywall/next", "paywall/ready-s",
            "paywall/ready-min", "paywall/ready-h", "paywall/no-job", "paywall/not-done", "paywall/fizzled",
            "paywall/refunded", "paywall/rested",
            "common/empty", "abtree/caption", "abtree/none", "abtree/new-folder", "abtree/hint", "abtree/rename",
            "abtree/remove-folder", "abtree/remove-empty", "abtree/remove-loose", "abtree/pinned", "abtree/pin",
            "abtree/pinned-hint", "abtree/file-in", "abtree/top-level", "abtree/up", "abtree/down", "abtree/moves-one",
            "abtree/moves", "abtree/rename-folder", "abtree/make", "abtree/name-count", "abtree/name-ask",
            "abtree/name-taken", "abilities/tab/known", "abilities/tab/items", "abilities/tab/passives",
            "abilities/locked", "abilities/bar", "abilities/slot-empty", "abilities/slot", "abilities/bar-hint",
            "abilities/move-left", "abilities/move-right", "abilities/arrange", "abilities/skill-hex",
            "abilities/clear-slot", "abilities/no-items", "abilities/tome-source",
            "abilities/not-found", "abilities/talents-source", "abilities/not-taught", "abilities/found-quest",
            "abilities/found-bounty", "abilities/found-clearing", "abilities/found-merchant", "abilities/found-drops",
            "abilities/found-drops-more", "abilities/found-chest", "abilities/locked-hint", "abilities/nothing-left",
            "abilities/own-kit", "abilities/roster-head", "abilities/other-head", "abilities/unlocks-at", "abilities/passive", "abilities/passives-on", "abilities/passives-on-next",
            "abilities/passives-hint", "abilities/no-passives", "abilities/on", "abilities/off",
            "abilities/class-passives", "abilities/innate", "abilities/tomes", "abilities/read", "abilities/skill-cd",
            "abilities/cast-secs", "bonds/trust", "bonds/tier-trust", "bonds/now", "bonds/bonds", "bonds/none",
            "bonds/tier", "bonds/per-tier", "bonds/top", "bonds/resolve", "bonds/scene", "bonds/next",
            "bonds/cohesion", "bonds/pair", "equip/best-gear-on", "equip/auto", "equip/plan-line", "equip/now",
            "equip/then", "equip/grants", "equip/enchanted", "equip/bag", "equip/remove", "equip/no-fit", "party/active",
            "party/reserve", "party/hp", "party/passives", "party/passive-count", "hero/change-look", "hero/hp", "hero/level", "hero/next-xp",
            "hero/skill-points", "hero/base", "hero/talents", "hero/gear", "hero/total", "hero/weapon", "hero/lore",
            "hero/armor-sets", "hero/no-sets", "hero/known", "hero/none-learned", "hero/proficiencies",
            "hero/no-profs",
            "results/victory", "results/retreated", "results/escaped", "results/defeat", "results/medic",
            "results/hp-gain", "results/campaign-complete", "results/ngp-unlocked", "results/milestone-cleared",
            "results/milestone", "results/new-stage", "results/new-region", "results/new-region-term",
            "results/new-region-tip", "results/camp-kits", "results/camp-kits-one", "results/camp-kits-held",
            "results/slot-unlocked", "results/joins", "results/new-hero", "results/at-camp", "results/auto-sold",
            "results/dust-mana", "results/bonus", "results/difficulty", "results/difficulty-rewards", "results/bounty",
            "results/quest", "results/retreat-line", "results/escape-line", "results/defeat-line", "results/defeat-xp",
            "results/xp-each-value", "results/clutch", "results/clutch-value", "results/skill-find",
            "results/skill-find-value", "results/true-wound", "results/true-wound-value", "results/fell",
            "results/will-return", "results/gone", "results/ending-line", "results/to-camp", "results/next-entry",
            "results/retry", "results/replay", "results/keep-hunting", "results/keep-hunting-term",
            "results/keep-hunting-tip", "results/meat", "results/meat-food", "results/meat-food-left",
            "results/meat-tip", "results/last-hits", "results/your-hero", "results/a-status", "results/a-foe",
            "results/hit", "results/hit-with", "results/trap-hit", "results/took-blow", "results/hit-hp",
            "results/hit-hp-down", "results/gold", "results/xp-each", "results/pass-xp", "results/best-combo",
            "results/battle-length", "results/carried", "results/party-hp", "results/left", "results/spent",
            "results/well-rested", "results/malnourished-line", "results/malnourished", "results/malnourished-tip",
            "results/wounds-carry", "results/crucible", "results/survived", "results/survived-one", "results/new-best",
            "results/best-waves", "results/crucible-won", "results/crucible-left", "results/crucible-fell",
            "results/gold-banked", "results/best-haul", "results/experience", "results/pass-xp-value", "results/again",
            "results/fall-back", "results/withdraw-line", "results/try-again", "results/drill-cleared",
            "results/drill-of", "results/drill-retry", "results/drill-first", "results/drill-next",
            "results/drill-last", "results/next", "results/next-drill", "results/items", "results/items-one",
            "results/top-supporter", "results/top-supporter-value", "results/split", "results/split-sup",
            "results/split-atk", "results/hero-combo", "results/hero-combo-value", "results/best-combo-value",
            "results/learn", "results/bond-pair", "results/bond-trust", "results/bonds-more", "results/no-drops",
            "results/loot", "results/tame-asks", "results/tame-about", "results/accept", "results/decline",
            "results/tame-declined", "results/won-by-trust", "results/wanderer-left", "results/met-again",
            "results/trust-ended", "results/handed-over", "results/asked-for", "results/request",
            "results/request-tip",
            "items/type/armor", "items/type/jewelry", "items/type/item", "items/type/material", "items/type/recipe",
            "items/type/tome", "items/type/chest", "items/type/key", "items/slot/earring-1", "items/slot/earring-2",
            "items/slot/ring-1", "items/slot/ring-2", "items/atk", "items/heals", "items/durability", "items/pincer",
            "items/evasion", "items/regen", "items/protected", "items/revives", "items/escape", "items/cures-all",
            "items/cures", "items/passive", "items/select", "items/set-head", "items/set-tier", "items/set-worn",
            "items/farm", "items/farm-none", "items/title", "items/tab/all", "items/tab/consumables",
            "items/tab/materials", "items/none", "items/broken-name", "items/broken", "items/learn-recipe",
            "items/use-party", "levelup/title", "levelup/learn", "levelup/stat", "levelup/unlocked", "quests/title", "quests/ready",
            "quests/hand-in", "quests/active", "quests/set-aside", "quests/set-aside-ask", "quests/heard",
            "quests/accept", "quests/ask-around", "quests/none", "quests/giver-party", "quests/giver-talk",
            "quests/giver-unmet", "quests/reward", "quests/at-camp", "quests/go-to", "quests/go-to-giver",
            "quests/go-to-work", "quests/talk", "quests/to-recruit", "quests/to-heroes", "quests/to-journey",
            "quests/complete", "quests/received",
            "summon/history/title", "summon/history/pulls", "summon/history/last", "summon/history/last-one",
            "summon/history/empty", "summon/history/button", "summon/tab/summon", "summon/standard", "summon/recruit",
            "summon/reveal/tap-of", "summon/reveal/tap", "summon/reveal/answered", "summon/reveal/answers",
            "summon/reveal/answers-again", "summon/badge/new", "summon/badge/new-featured", "summon/badge/echo",
            "summon/badge/fragments", "summon/starter", "summon/left/days", "summon/left/hours", "summon/left/minutes",
            "summon/ends-in", "summon/always-open", "summon/echo-note", "summon/echo-note-sp", "summon/short-gold",
            "summon/tickets", "summon/tickets-one", "summon/shards", "summon/shards-one", "summon/pay",
            "summon/pay-one", "summon/reaching", "summon/reaching-one", "summon/rates/none", "summon/rates/share",
            "summon/rates/others", "summon/rates/others-one", "summon/rates/any", "summon/rates/any-one",
            "summon/rates/show", "summon/rates/hide", "summon/odds/hero", "summon/odds/featured", "summon/pool/title",
            "summon/pool/intro", "summon/pool/joined", "summon/pool/summoning", "summon/pool/pay", "drill/title",
            "drill/row", "drill/empty", "dialogue/bond/trust", "dialogue/bond/pair", "dialogue/bond/moved",
            "dialogue/bond/tier-up", "talk/fresh", "talk/new", "talk/nothing-new", "talk/nothing", "talk/empty",
            "talk/topic", "talk/nothing-now", "talk/pair", "talk/pair-titled", "talk/alone", "talk/needs-trust", "talk/needs-cohesion",
            "windows/title", "windows/tab/presets", "windows/tab/colors", "windows/tab/texture", "windows/tab/frame",
            "windows/tab/tone", "windows/corner/top-left", "windows/corner/top-right", "windows/corner/bottom-left",
            "windows/corner/bottom-right", "windows/reset", "windows/save", "windows/preview/magic", "windows/preview/buy", "windows/dirty",
            "windows/preview/sample", "windows/preview/hp", "windows/preview/gold", "windows/preview/caption",
            "windows/yours", "windows/yours-empty", "windows/saved", "windows/gradient", "windows/mode/corners",
            "windows/mode/radial", "windows/mode/linear", "windows/angle", "windows/center-x", "windows/center-y",
            "windows/stops", "windows/stop", "windows/position", "windows/grain", "windows/opacity", "windows/blend",
            "windows/blend-overlay", "windows/scale", "windows/frame-style", "windows/style-classic",
            "windows/frame-colours", "windows/frame/own", "windows/frame/solid", "windows/frame/bevel",
            "windows/frame/bevel-3", "windows/edge/light", "windows/edge/dark", "windows/edge/sides", "windows/accent",
            "windows/accent-derived", "windows/custom", "windows/text-colour", "windows/default", "windows/text",
            "windows/display", "windows/brightness", "windows/contrast", "windows/gamma", "windows/channel-r",
            "windows/channel-g", "windows/channel-b",
            "hex/title", "hex/none", "hex/suggest", "hex/suggest-none", "hex/suggested", "hex/suggest-sub",
            "hex/suggest-text", "hex/suggest-tip-1", "hex/suggest-tip-2", "hex/cart-title", "hex/wanted",
            "hex/wanted-one", "hex/cart-text", "hex/cart-tip-1", "hex/cart-tip-2", "hex/cart-tip-3", "hex/cart-empty",
            "hex/cart-sum", "hex/cart-sum-one", "hex/short", "hex/clear", "hex/cleared", "hex/clear-title",
            "hex/wanted-total", "hex/clear-text", "hex/buy-all-cost", "hex/spend", "hex/spend-one", "hex/buy-all",
            "hex/buy-all-sub", "hex/buy-all-text", "hex/short-tip", "hex/cart-row", "hex/cart-row-one",
            "hex/nodes-cost", "hex/nodes-cost-one", "hex/cart-row-text", "hex/on-way", "hex/taken-off", "hex/take-off",
            "hex/take-off-text", "hex/hero-card", "hex/hero-name", "hex/points", "hex/points-one", "hex/respec",
            "hex/owns", "hex/owns-one", "hex/lesson", "hex/lesson-slot", "hex/learn", "hex/tap-node", "hex/open-text",
            "hex/cant-reach", "hex/owned", "hex/on-list-way", "hex/route", "hex/route-one", "hex/stats", "hex/learns", "hex/active-at", "hex/active-other",
            "hex/remove", "hex/remove-text", "hex/remove-text-one", "hex/add-cost", "hex/add", "hex/added",
            "hex/added-with", "hex/add-text", "hex/passive-text", "hex/node-passive", "hex/open-slot", "merc/title",
            "merc/intro", "merc/hired", "merc/for-hire", "merc/left", "merc/left-one", "merc/none", "merc/walked",
            "merc/haggled-down", "merc/price-up", "merc/offer", "merc/no-terms", "merc/paid", "merc/haggle",
            "merc/haggled", "merc/hire", "merc/hire-cost", "merc/hmm", "merc/tag", "merc/gone", "merc/gone-one",
            "merc/renew-ask", "merc/loyalty", "merc/renew", "merc/finish", "merc/finish-done", "merc/part",
            "camp/hint/make-camp", "camp/value/ability-ready", "camp/hint/opens-at", "camp/hint/opens-after",
            "camp/hint/opens-later", "camp/hint/joins-at", "camp/hint/joins-after", "camp/hint/joins-later",
            "camp/hint/workshop-at", "camp/hint/workshop-after", "camp/hint/workshop", "camp/arrival/joins",
            "camp/arrival/opens", "vendor/settlement/name", "vendor/settlement/buy-caption", "nav/home",
            "result/not-enough-gold", "result/no-save", "result/no-skill-hexagon", "result/cant-carry-more",
            "result/already-owned", "result/cant-be-salvaged", "result/nowhere-to-camp", "result/no-camp-kit",
            "result/pick-an-amount", "result/a-summoning-is-already-under-way", "result/cant-reach-that",
            "result/nothing-equipped", "result/not-on-the-board", "result/settlement-rest",
            "result/the-party-fights-on", "result/nowhere-to-rest", "result/the-party-hasnt-reached-it",
            "result/no-road-here", "result/not-in-test-mode", "result/no-one-is-left-to-answer",
            "result/not-a-term-they-offer", "result/no-such-contract", "result/already-under-way",
            "result/not-under-way", "result/the-party-is-already-rested", "result/not-on-the-board-yet",
            "result/no-hero", "result/the-party-is-fully-rested", "result/missing-materials", "result/none-left",
            "result/nothing-to-salvage", "result/nothing-to-repair", "result/already-in-top-shape",
            "result/nothing-to-buy", "result/you-dont-have-that-many", "result/slot-locked", "result/unequipped",
            "result/the-party-is-rested",
            "travel/region-gone", "travel/wounded", "travel/wounded-none", "travel/wound-line",
            "travel/wound-line-one", "travel/wounds-heal", "travel/wounds-heal-none", "travel/on-road-settlement",
            "travel/on-road-battle", "travel/on-road-boss", "travel/on-to", "travel/beyond", "travel/terrain",
            "travel/terrain-hidden", "travel/visited", "travel/not-reached", "travel/party-here", "travel/camp-made",
            "travel/rest-at", "travel/rest-at-one", "travel/rest-at-none", "travel/rest-camp", "travel/rest-camp-one",
            "travel/rest-camp-none", "travel/camp-kit", "travel/camp-kit-relock", "travel/camp-kit-relock-one",
            "travel/camp-free", "travel/camp-free-relock", "travel/camp-free-relock-one", "travel/replay-level",
            "travel/level-waves", "travel/request-waits", "travel/request-drops", "travel/request",
            "travel/request-held", "travel/request-wait", "travel/request-source", "travel/spoils",
            "travel/food-carried", "travel/woke", "travel/spaces-away", "travel/cant-make-out", "travel/unusual",
            "travel/won-open", "travel/taken", "travel/fight", "travel/explored", "travel/nothing-found",
            "travel/ambush", "travel/ambush-quest", "travel/nothing-left", "travel/regrowing", "travel/xp-each",
            "travel/reached-level", "travel/points-each", "travel/asks-help", "travel/found", "road/true-wound",
            "road/true-wound/text", "road/what-lies-ahead", "road/what-lies-ahead/text", "road/settlement",
            "road/settlement/icon", "road/settlement/sheet", "road/settlement/reach", "road/battle",
            "road/battle/text", "road/battle/icon", "road/battle/icon-at", "road/battle/tag", "road/battle/sheet",
            "road/boss", "road/boss/tag", "road/cleared", "road/cleared/tag", "road/cleared/text", "road/town",
            "road/town/tag", "road/new", "road/new/text", "road/locked", "road/locked/text", "road/locked/region",
            "road/open", "road/open/region", "road/next-region", "road/next-region/open", "road/next-region/shut",
            "road/quest", "road/quest/text", "road/quest-to-hand-in", "road/quest-to-hand-in/text", "road/camp",
            "road/camp/text", "road/you-are-here", "road/you-are-here/text", "road/unexplored", "road/unexplored/text",
            "road/unexplored/spot", "road/wild", "road/wild/text", "road/mystery", "road/mystery/text",
            "road/treasure", "road/treasure/text", "road/gathering-spot", "road/gathering-spot/text",
            "road/training-ground", "road/training-ground/text", "road/side-road", "road/side-road/text",
            "road/set-battle", "road/set-battle/text", "road/story", "road/story/text", "road/road", "road/road/text",
            "road/step-here", "road/step-here/text", "road/step-here/stop", "road/walk-on", "road/walk-on/text",
            "road/walk-on/shut", "road/walk-on/far", "road/replay", "road/replay/text", "road/enter",
            "road/enter/text", "road/rest", "road/rest/text", "road/arrive", "road/arrive/text", "road/rest-at-camp",
            "road/rest-at-camp/text", "road/make-camp", "road/make-camp/text", "road/recommended-level",
            "road/recommended-level/text", "road/drops", "road/drops/text", "road/also-drops", "road/also-drops/text",
            "road/back-a-space", "road/back-a-space/text", "road/play", "road/play/text", "road/explore",
            "road/explore/text", "road/explore/done", "road/move-on", "road/move-on/text", "road/camp-here",
            "road/camp-here/text",
            "result/already-wearing-the-best", "result/nothing-could-be-equipped", "result/not-hunting-that-one",
            "result/not-slain-yet", "result/settlement-is-next", "result/unknown-upgrade", "result/fully-upgraded",
            "result/no-facility-to-build", "result/camp-only-where-the-party-has-reached", "result/no-camp-here",
            "result/that-camp-is-past-the-party", "result/rest-only-at-a-camp-or-a-settlement",
            "result/no-set-piece-here", "result/camp-only-where-the-party-stands", "result/no-room-to-camp-here",
            "result/no-settlement-here", "result/nothing-to-add", "result/no-such-pack", "result/no-such-banner",
            "result/theyve-walked-off-for-now", "result/that-contract-has-already-been-answered",
            "result/not-a-learned-passive", "result/you-dont-have-that-tome", "result/cant-be-opened",
            "result/you-dont-have-one", "result/clear-the-whole-campaign-first", "result/no-such-quest",
            "result/already-done", "result/not-finished-yet", "result/hand-it-in-at-camp", "result/no-road-fight",
            "result/already-on-the-list", "result/already-on-the-board", "result/this-hero-has-no-start-path",
            "result/joined-the-board", "result/not-next-to-a-node-you-own", "result/not-enough-skill-points",
            "result/the-list-is-empty", "result/the-list-no-longer-connects", "result/no-board-nodes-bought-yet",
            "result/nothing-to-enchant", "result/no-armor-worn-there", "result/that-cant-hold-an-enchant",
            "result/not-on-the-shelf", "result/already-sold", "result/cant-use-that-here",
            "result/everyone-is-healthy", "result/pick-a-hero", "result/no-greater-version",
            "result/no-lucky-craft-for-this-recipe", "result/cant-be-read", "result/this-page-leads-nowhere",
            "result/no-one-here-sells-that", "result/nothing-to-sell", "result/same-slot", "result/moved",
            "result/no-such-slot", "result/a-tamed-monster-fights-on-instinct", "result/not-usable-in-battle",
            "result/not-learned",
            "result/a-tamed-monster-wears-no-gear", "result/that-doesnt-go-there", "result/you-dont-own-that",
            "result/not-summonable", "result/fell-in-battle-for-good", "result/already-in-your-roster",
            "result/the-summoning-fizzles", "result/nothing-to-train",
            "result/hunting", "result/stopped-hunting", "result/claimed-sp", "result/claimed",
            "result/caravan-upgraded", "result/shards-short", "result/cant-hold-shards", "result/gold-short-for",
            "result/exchanged", "result/granted", "result/cant-hold-dust", "result/gold-short-for-dust",
            "result/exchanged-dust", "result/dust-short", "result/refined", "result/already-bound", "result/requires",
            "result/enchanted-replacing", "result/enchanted", "result/bought-worn", "result/already-healthy",
            "result/recovers-hp", "result/needs", "result/shards-short-lucky", "result/made-unlucky",
            "result/made-masterwork", "result/made", "result/salvaged", "result/salvaged-broken", "result/made-equips",
            "result/made-wears", "result/repaired", "result/repaired-pieces-one", "result/repaired-pieces",
            "result/cant-carry-more-of", "result/bought-for", "result/merchant-wont-buy", "result/sold-for",
            "result/pull-count", "result/not-proficient", "result/equipped", "result/equipped-mastery",
            "result/not-in-roster", "result/someone-has-to-go", "result/moved-to-reserve", "result/joined-the-party",
            "result/party-full", "result/signs-on", "result/renews", "result/parts-ways", "result/passive-off",
            "result/passive-on", "result/passive-slots-full-next", "result/passive-slots-full", "result/hero-learned",
            "result/hero-learned-off", "result/opened", "result/hero-learned-slot", "result/new-game-plus",
            "result/quest-started", "result/quest-set-aside", "result/quest-complete-paid", "result/quest-complete",
            "result/learned", "result/bought", "result/needs-skill-points", "result/bought-nodes-one",
            "result/bought-nodes", "result/bought-nodes-learned-one", "result/bought-nodes-learned",
            "result/bought-nodes-for-one", "result/bought-nodes-for", "result/respec-gear-lost",
            "result/respec-refunded-one", "result/respec-refunded-one-stowed-one", "result/respec-refunded-one-stowed",
            "result/respec-refunded", "result/respec-refunded-stowed-one", "result/respec-refunded-stowed",
            "result/added-to-the-list", "result/added-with-nodes-one", "result/added-with-nodes",
            "result/joins-the-party", "result/joins-reserve", "result/already-knew", "result/learned-recipe",
            "result/no-such-choice",
            "result/camp-made-fully-rested", "result/the-party-rests-at-camp", "result/rested-news",
            "result/pull-echo", "result/pull-fragments", "result/pull-refunded", "result/paid-gold",
            "result/paid-items", "result/paid-sp-each", "result/paid-joins-you", "settings/replay-tutorials",
            "settings/lessons-reset",
            "announce/missed", "announce/steal", "announce/steam", "announce/escaped", "announce/not-enough-mana",
            "announce/blocked", "announce/blocked-wall", "announce/countermarch", "announce/too-heavy",
            "announce/wont-budge", "announce/nobody-to-revive", "announce/no-mana-to-take", "announce/nothing-to-echo",
            "announce/no-room", "announce/swap", "announce/not-on-the-line", "announce/already-last",
            "announce/dodged", "announce/choir-answers", "announce/choir-swells", "announce/crash", "announce/slam",
            "announce/amplified", "announce/into-the-pit", "announce/braced",
            "announce/clutch", "announce/immune", "announce/jammed", "announce/knocked-aside", "announce/rampage",
            "announce/no-link", "announce/nothing-metal", "announce/guarded", "announce/power-amplifier",
            "announce/warded", "announce/floating", "announce/cleared-away", "announce/laid-to-rest", "note/armored",
            "note/warded", "note/life-price", "note/dev", "note/slam", "note/crash", "note/shatter", "note/fell", "note/shard-crush", "note/blast", "note/echo", "note/immune", "note/guarded",
            "announce/echo", "announce/siphoned", "announce/strikes-afterimage", "announce/ability-called",
            "announce/burrows", "announce/forced-up", "announce/bursts-up-under", "announce/bursts-up",
            "announce/paints-rune", "announce/armor-breaks-off", "announce/armor-shatters", "announce/item-broken",
            "announce/armor-broken", "announce/set-bonus-lost", "announce/self-destructs", "announce/fallen-for-good",
            "announce/fallen", "announce/leaves-remains", "announce/stirs", "announce/flees", "announce/darts-away",
            "announce/maneuvers", "announce/rises-again", "announce/hatches", "announce/bursts-up-below",
            "announce/blinks-beside", "announce/lays-egg", "announce/charging", "announce/foe-ability",
            "announce/pincers", "announce/watches-from-side", "announce/looks-grateful", "announce/fought-beside-you",
            "announce/joins-fight", "announce/stamps-next-turn", "announce/resists", "announce/tamed",
            "announce/breaks-free", "announce/trusts-completely", "announce/banked", "announce/wanderer-arrives",
            "announce/trusts-you", "announce/walled",
            "refuse/no-such-hero", "refuse/silenced", "refuse/still-charging", "refuse/no-momentum", "refuse/too-many-spells",
            "refuse/recharging", "refuse/none-left", "refuse/cant-act", "refuse/locked", "refuse/empty", "refuse/gear-gone",
            "refuse/no-target", "refuse/nobody-to-revive", "refuse/no-room", "refuse/nothing-to-echo",
            "refuse/not-enough-mana", "refuse/cant-move", "refuse/too-frightened", "refuse/acts-on-its-own",
            "refuse/no-move", "refuse/battle-over", "refuse/not-your-hero", "refuse/not-this-heros-turn",
            "refuse/already-acted", "refuse/too-little-time", "refuse/not-tutorial", "refuse/no-such-scene",
            "refuse/not-seated", "refuse/nobody-to-talk-to", "refuse/too-far-to-talk", "rulebreak/arrives-twin-turn",
            "rulebreak/arrives-axis-ward", "rulebreak/arrives-mire-swap", "rulebreak/arrives-gravity-stamp",
            "rulebreak/arrives-undying", "rulebreak/arrives", "rulebreak/marches-again", "rulebreak/trades-places",
            "rulebreak/stamps", "rulebreak/refuses-to-fall", "rulebreak/ward-glances", "rulebreak/ward-shatters",
            "tame/why/nothing-to-tame", "tame/why/not-a-foe", "tame/why/too-mighty", "tame/why/too-clever",
            "tame/why/too-big", "tame/why/cant-be-tamed", "orders/refuse/unknown-order", "orders/refuse/not-now",
            "orders/refuse/takes-no-target", "orders/refuse/choose-a-foe", "orders/refuse/choose-two-heroes",
            "planner/targeting/weakest", "planner/targeting/threat", "planner/targeting/squishy",
            "planner/targeting/erratic", "planner/targeting/caster", "planner/targeting/closest", "planner/brain/pack",
            "planner/brain/ambusher", "planner/brain/skirmisher", "planner/brain/kiter", "planner/brain/guardian",
            "planner/brain/berserker", "planner/brain/scavenger", "planner/brain/trapper", "planner/brain/sluggish",
            "planner/brain/hopper", "planner/brain/blinker", "planner/brain/burrower", "planner/brain/bomber",
            "planner/brain/medic", "planner/brain/commander", "planner/brain/duelist", "planner/brain/stalker",
            "planner/brain/sentinel", "planner/brain/relentless", "planner/brain/flee", "planner/brain/hunter",
            "goal/defeat-every-foe", "goal/test-plate-or-hold", "goal/test-plate", "goal/hold-out", "goal/one-blow",
            "goal/blows", "goal/one-turn", "goal/turns", "domesticate/why/no-such-monster",
            "domesticate/why/already-with-you", "tome/why/not-a-tome", "tome/why/no-such-hero",
            "tome/why/tamed-cant-read", "tome/why/already-knows", "tome/why/cant-cast", "tome/why/only-for",
            "action/move", "action/shield", "action/talk",
            "aim/how/trigger", "aim/how/escape", "aim/how/revives", "aim/how/vanishes", "aim/how/self",
            "aim/how/whole-board", "aim/how/own-tile", "aim/how/own-row", "aim/how/around-you", "aim/how/pick-units",
            "aim/how/way-tile", "aim/how/way-area", "aim/how/unit-alone", "aim/how/unit-area", "aim/how/afterimage",
            "aim/how/vault", "aim/how/empty-adjacent", "aim/how/empty-any", "aim/how/empty-adjacent-area",
            "aim/how/empty-any-area", "aim/how/magnetize-1", "aim/how/magnetize", "aim/how/tile-adjacent",
            "aim/how/tile-any", "aim/how/tile-adjacent-area", "aim/how/tile-any-area", "aim/reach/adjacent",
            "aim/reach/within-1", "aim/reach/within", "aim/reach/anywhere", "aim/area/square", "aim/area/diamond-1",
            "aim/area/diamond", "aim/area/cross-1", "aim/area/cross", "aim/area/plus", "aim/area/row",
            "aim/area/column", "aim/area/wall", "aim/area/tile", "aim/only", "aim/who/trigger", "aim/who/escape",
            "aim/who/revives", "aim/who/vanishes", "aim/who/moves-you", "aim/who/self", "aim/who/every-foe",
            "aim/who/every-ally", "aim/who/mana", "aim/who/tame", "aim/who/steals-boon", "aim/who/redirects-debuff",
            "aim/who/magnetize", "aim/who/picks-foes", "aim/who/picks-allies", "aim/who/picks-units",
            "aim/who/sentence", "aim/who/swaps", "aim/who/one-foe", "aim/who/area-foes", "aim/who/one-ally-beside",
            "aim/who/one-ally", "aim/who/area-allies-you", "aim/who/area-allies", "aim/who/empty-tile",
            "aim/who/empty-area", "aim/who/one-unit", "aim/who/area-all-you", "aim/who/area-all",
            "trigger/kind/passive", "trigger/kind/reactive", "trigger/chance", "trigger/luck", "trigger/while",
            "trigger/when", "trigger/when-if", "trigger/extras", "trigger/and", "trigger/or",
            "trigger/once-per-action", "trigger/once-per-battle", "trigger/rests-one", "trigger/rests",
            "trigger/on/attack", "trigger/on/landed-hit", "trigger/on/damaged", "trigger/on/attacked-direct",
            "trigger/on/attacked-any", "trigger/on/dodge", "trigger/on/surrounded", "trigger/on/status-gained",
            "trigger/on/status-gained-buff", "trigger/on/low-hp", "trigger/on/ally-ko", "trigger/on/kill",
            "trigger/on/pincer-attacker", "trigger/on/pincer-supporter", "trigger/on/turn-start",
            "trigger/on/turn-end", "trigger/on/action-end", "trigger/on/lethal-blow", "trigger/effect/heal",
            "trigger/effect/lifesteal", "trigger/effect/apply-buff", "trigger/effect/counterstrike",
            "trigger/effect/follow-up", "trigger/effect/cast-ability", "trigger/effect/reflect",
            "trigger/effect/cleanse", "trigger/effect/mana-charge", "trigger/effect/pushback",
            "trigger/effect/damage-multiplier", "trigger/effect/no-damage", "trigger/effect/reduction-multiplier",
            "trigger/effect/substitute", "trigger/effect/immunity", "trigger/who/itself", "trigger/who/the-target",
            "trigger/who/the-attacker", "trigger/if/hp-below", "trigger/if/hp-above", "trigger/if/has-status",
            "trigger/if/lacks-status", "trigger/if/foes-adjacent", "trigger/if/foe-tag", "trigger/if/foe-has-status",
            "trigger/if/foe-hp-below", "trigger/if/fallen-family", "trigger/if/damage-type",
            "inspect/how-it-targets", "inspect/who-it-targets", "settings/profile", "codex/new-entries",
            "codex/new-entry", "codex/new-entry-named", "codex/tab/place", "codex/tab/faction", "codex/tab/character",
            "codex/tab/foe", "codex/tab/item", "codex/tab/ability", "codex/tab/keyword", "codex/tab/story",
            "codex/kind/place", "codex/kind/faction", "codex/kind/character", "codex/kind/foe", "codex/kind/item",
            "codex/kind/ability", "codex/kind/keyword", "codex/kind/story", "codex/count-found", "codex/count",
            "terrain/normal", "terrain/slow", "terrain/lava",
            "info/trap-kind", "info/trap-damage", "info/trap-applies", "info/trap-springs", "info/trap-laid-by", "info/clear-elements", "info/clear-item", "terrain/normal-about", "terrain/slow-about", "terrain/lava-about"
        };

        /// <summary>GG-T936: prefix of a Codex entry's body key, "codex:&lt;kind&gt;/&lt;id&gt;" (<see cref="CodexDef.TextKey"/>).</summary>
        public const string CodexKey = "codex:";

        /// <summary>GG-T936: a key whose text may not exist yet (a Codex body, which falls back to the record's own words; a
        /// storyline's own crawl, GG-T2929):
        /// missing it is not a problem. tools/prose_keys.py is_optional mirrors it.</summary>
        public static bool IsOptional(string key) => key != null && (key.StartsWith(CodexKey, StringComparison.Ordinal)
            || key.StartsWith(Storylines.KeyPrefix, StringComparison.Ordinal)); // GG-T2929: storyline crawls until authored

        /// <summary>GG-T374: the description key of every place (campaign region, and each campaign stage that is not a
        /// test stage), hero faction and caravan crew member, keyed "theme:&lt;id&gt;", "stage:&lt;id&gt;", "faction:&lt;id&gt;",
        /// "crew:&lt;upgradeId&gt;" → its Prose key. Mirrors tools/prose_keys.py description_keys, which the mapper checks every
        /// place, faction and character entity against.</summary>
        public static Dictionary<string, string> DescribedKeys(ContentDb db)
        {
            var k = new Dictionary<string, string>(StringComparer.Ordinal);
            var places = new HashSet<string>(StringComparer.Ordinal);
            foreach (var t in db.Campaign.Themes)
                if (!string.IsNullOrEmpty(t.Id) && places.Add(t.Id)) k["theme:" + t.Id] = PlaceKey + t.Id;
            foreach (var t in db.Campaign.Themes)
                foreach (var sid in t.Stages)
                    if (sid != null && db.Stages.TryGetValue(sid, out var s) && !s.IsTest && places.Add(sid)) k["stage:" + sid] = PlaceKey + sid;
            foreach (var f in db.Factions) if (!string.IsNullOrEmpty(f.Id)) k["faction:" + f.Id] = FactionKey + f.Id;
            foreach (var u in db.Caravan.Values)
                if (!string.IsNullOrEmpty(u.Crew)) k["crew:" + u.Id] = CharacterKey + Slug(u.Crew);
            return k;
        }

        private static readonly System.Text.RegularExpressions.Regex TokenPattern = new System.Text.RegularExpressions.Regex(@"\{([^{}]*)\}");
        /// <summary>The {token} for the commander's name (GG-T1618), filled in where it is shown.</summary>
        public const string CommanderToken = "commander";
        /// <summary>GG-T2127: the Commander's pronoun tokens, filled from the save's pick (they/them, she/her, he/him): {they}
        /// {them} {their} {theirs} {themself}, and each capitalized ({They}) for the start of a sentence.</summary>
        public static readonly string[] PronounTokens = { "they", "them", "their", "theirs", "themself" };

        /// <summary>GG-T2127: <paramref name="token"/> (no braces) is a pronoun token, lower case or capitalized.</summary>
        public static bool IsPronounToken(string token) =>
            !string.IsNullOrEmpty(token) && Array.IndexOf(PronounTokens, char.ToLowerInvariant(token[0]) + token.Substring(1)) >= 0;

        /// <summary>Reads Content/Text and fills every narrative field from it. With no text file at all (a hand-built test
        /// fixture) nothing is joined and the records keep whatever they were given. Never throws on a missing or broken
        /// text: the field shows <see cref="Placeholder"/> and <see cref="ContentDb.TextProblems"/> says why.</summary>
        public static void Join(ContentDb db, Func<string, string> readText)
        {
            var texts = new Dictionary<string, TextEntry>(StringComparer.Ordinal);
            var kindOf = new Dictionary<string, string>(StringComparer.Ordinal);
            bool any = false;
            foreach (var f in Files)
            {
                var raw = readText("Text/" + f.Value);
                if (string.IsNullOrWhiteSpace(raw)) { db.TextProblems.Add($"text: Content/Text/{f.Value}.json is missing"); continue; }
                any = true;
                TextFile file;
                try { file = JsonConvert.DeserializeObject<TextFile>(raw, Lenient); }
                catch (Exception e) { db.TextProblems.Add($"text: Content/Text/{f.Value}.json is unreadable ({e.Message})"); continue; }
                if (file == null) continue;
                if (file.Schema != Schema) db.TextProblems.Add($"text: Content/Text/{f.Value}.json schema '{file.Schema}' is not {Schema}");
                foreach (var kv in file.Texts ?? new Dictionary<string, TextEntry>())
                {
                    if (kv.Value == null) continue;
                    texts[kv.Key] = kv.Value;
                    kindOf[kv.Key] = f.Key;
                }
            }
            if (!any) { db.TextProblems.Clear(); return; }
            db.TextJoined = true;

            var keys = Keys(db);
            foreach (var kv in texts)
                foreach (var t in kv.Value.Payload?.DescendantsAndSelf().OfType<JValue>() ?? Enumerable.Empty<JValue>())
                    if (t.Type == JTokenType.String)
                        foreach (System.Text.RegularExpressions.Match m in TokenPattern.Matches((string)t))
                            if (m.Groups[1].Value != CommanderToken && !IsPronounToken(m.Groups[1].Value)
                                && !(kv.Key.StartsWith(AdviceKey, StringComparison.Ordinal) && Array.IndexOf(AdviceTokens, m.Groups[1].Value) >= 0)
                                && !kv.Key.StartsWith(UiKey, StringComparison.Ordinal))
                                db.TextProblems.Add($"text {kv.Key}: unknown token {m.Value} (only {{{CommanderToken}}} and the pronoun tokens are filled in)");

            foreach (var kv in texts)
            {
                if (!keys.TryGetValue(kv.Key, out var kind)) db.TextProblems.Add($"text {kv.Key}: no gameplay record uses it (an orphan; retire it in Prose)");
                else if (kind != kindOf[kv.Key]) db.TextProblems.Add($"text {kv.Key}: is a {kind} key but sits in the {kindOf[kv.Key]} file");
            }

            JObject Get(string key, string kind)
            {
                texts.TryGetValue(key, out var e);
                if (e != null && kindOf[key] != kind) e = null;
                db.Texts[key] = new TextRef
                {
                    Key = key, Kind = kind, Id = e?.Id, Guid = e?.Guid, Version = e?.Version ?? 0, Source = e == null ? null : e.Source ?? "prose",
                    Hash = e?.Hash, Missing = e == null,
                };
                if (e == null) db.TextProblems.Add($"text {key}: no {kind} text in Content/Text (shows a placeholder; draft it in Prose)");
                return e == null ? null : e.Payload ?? new JObject();
            }
            string Str(JObject p, string field) => p?[field]?.Type == JTokenType.String ? (string)p[field] : null;
            string Need(JObject p, string field, string key)
            {
                var s = Str(p, field);
                if (s != null) return s;
                if (p != null) db.TextProblems.Add($"text {key}: payload has no '{field}'");
                return Placeholder(key);
            }
            List<string> Lines(JObject p, string key)
            {
                var list = new List<string>();
                if (p?["lines"] is JArray a) foreach (var x in a) if (x.Type == JTokenType.String) list.Add((string)x);
                if (list.Count == 0)
                {
                    if (p != null) db.TextProblems.Add($"text {key}: bark has no lines");
                    list.Add(Placeholder(key));
                }
                return list;
            }
            string Crawl(JObject p, string key)
            {
                if (p == null) return Placeholder(key);
                var paras = new List<string>();
                if (p["paragraphs"] is JArray a) foreach (var x in a) if (x.Type == JTokenType.String) paras.Add((string)x);
                if (paras.Count == 0) { db.TextProblems.Add($"text {key}: crawl has no paragraphs"); return Placeholder(key); }
                return string.Join("\n\n", paras);
            }
            void Leftover(object value, string where)
            {
                if (value != null) db.TextProblems.Add($"{where}: story text in gameplay JSON (it lives in Prose; tools/prose_text.py check)");
            }

            foreach (var c in db.Classes.Values)
            {
                string key = "class:" + c.Id;
                Leftover(c.Description, $"classes.json {c.Id} Description");
                Leftover(c.Lore, $"classes.json {c.Id} Lore");
                var p = Get(key, "description");
                c.Description = Need(p, "short", key);
                c.Lore = p == null ? Placeholder(key) : Str(p, "long") ?? c.Description;
                for (int n = 0; n < c.BossPhases.Count; n++)
                {
                    var ph = c.BossPhases[n];
                    string bk = $"bark:bossphase/{c.Id}/{n}";
                    Leftover(ph.Announce, $"classes.json {c.Id} BossPhases[{n}] Announce");
                    ph.Announce = Lines(Get(bk, "bark"), bk)[0];
                }
            }
            foreach (var d in db.DialogueOrder) JoinDialogue(db, d, Get, Placeholder, Leftover);
            void JoinCrawl(CrawlDef cd, string key, string where)
            {
                if (cd == null) return;
                Leftover(cd.Crawl, where);
                cd.Crawl = Crawl(Get(key, "crawl"), key);
            }
            if (db.Campaign.Opening is CrawlDef op) // GG-T1363: one key per page; the Crawl is the pages joined
            {
                Leftover(op.Crawl, "campaign.json Opening Crawl");
                for (int n = 1; n <= op.Pages.Count; n++)
                {
                    var pg = op.Pages[n - 1];
                    if (pg == null) continue;
                    string key = CrawlDef.OpeningKey(n);
                    Leftover(pg.Text, $"campaign.json Opening Pages[{n - 1}] Text");
                    pg.Text = Crawl(Get(key, "crawl"), key);
                }
                op.Crawl = string.Join("\n\n", op.Pages.FindAll(x => x != null).ConvertAll(x => x.Text));
            }
            JoinCrawl(db.Campaign.Ending, "crawl:ending", "campaign.json Ending Crawl");
            // GG-T386: a chapter crawl after every fifth stage replaced the per-theme crawls (crawl:<themeId>, retired).
            foreach (var ch in db.Campaign.Chapters)
                if (ch?.Id != null) JoinCrawl(ch, CrawlDef.ChapterKey(ch.Id), $"campaign.json chapter {ch.Id} Crawl");
            foreach (var t in db.Campaign.Themes) // GG-T1478: region-entry crawls (crawl:region/<theme>)
            {
                if (t?.Id == null) continue;
                Leftover(t.Crawl, $"campaign.json theme {t.Id} Crawl");
                t.Crawl = t.HasCrawl ? Crawl(Get(ThemeDef.CrawlKey(t.Id), "crawl"), ThemeDef.CrawlKey(t.Id)) : null;
            }
            foreach (var q in db.QuestOrder)
            {
                string key = "quest:" + q.Id;
                Leftover(q.Summary, $"quests.json {q.Id} Summary");
                Leftover(q.TurnIn, $"quests.json {q.Id} TurnIn");
                var p = Get(key, "quest");
                q.Summary = Need(p, "brief", key);
                q.TurnIn = p == null ? Placeholder(key) : Str(p, "complete");
            }
            foreach (var g in db.GlossaryOrder)
            {
                string key = "glossary:" + g.Id;
                Leftover(g.Text, $"glossary.json {g.Id} Text");
                g.Text = Need(Get(key, "glossary"), "definition", key);
            }
            foreach (var i in db.Items.Values)
            {
                Leftover(i.Description, $"items.json {i.Id} Description");
                i.Description = Need(Get("item:" + i.Id, "description"), "short", "item:" + i.Id);
            }
            foreach (var a in db.ArmorSetOrder)
            {
                Leftover(a.Description, $"armorsets.json {a.Id} Description");
                a.Description = Need(Get("armorset:" + a.Id, "description"), "short", "armorset:" + a.Id);
            }
            foreach (var npc in DialogueDef.Npcs)
                db.NpcBlurbs[npc] = Need(Get("npc:" + npc, "description"), "short", "npc:" + npc);
            foreach (var b in DialogueDef.ShopBarks)
            {
                string key = "bark:shop/" + b; // GG-T570: the Aetherist's refinery lines
                db.ShopBarks[b] = Lines(Get(key, "bark"), key);
            }
            foreach (var u in UiIds) db.UiLines[u] = Need(Get(UiKey + u, "description"), "short", UiKey + u); // GG-T3159
            foreach (var u in PassiveDef.UiIds(db.Passives)) db.UiLines[u] = Need(Get(UiKey + u, "description"), "short", UiKey + u); // GG-T3259
            foreach (var ps in db.Passives)
            {
                // GG-T3259: a passive's support label (cut-in and float) is its Prose name, never the JSON's.
                if (ps?.Support == null || string.IsNullOrWhiteSpace(ps.Id)) continue;
                Leftover(ps.Support.Label, $"passives.json {ps.Id} Support Label");
                ps.Support.Label = db.UiLines[PassiveDef.NameId(ps.Id)];
            }
            foreach (var a in AdviceKinds) db.AdviceBarks[a] = Lines(Get(AdviceKey + a, "bark"), AdviceKey + a); // GG-T1461
            foreach (var kv in DescribedKeys(db))
            {
                // GG-T374: places, factions and the caravan crew; a missing key shows the placeholder like any other.
                var words = Need(Get(kv.Value, "description"), "short", kv.Value);
                int colon = kv.Key.IndexOf(':');
                string what = kv.Key.Substring(0, colon), id = kv.Key.Substring(colon + 1);
                var map = what == "faction" ? db.FactionBlurbs : what == "crew" ? db.CrewBlurbs : db.PlaceBlurbs;
                map[id] = words;
            }
            db.CommanderBlurb = Need(Get(CommanderKey, "description"), "short", CommanderKey); // GG-T1591: the Commander's own description
            foreach (var r in db.RegionRuleOrder)
            {
                // GG-T359: a region rule's name and description are its Prose description ("name", "short").
                string key = "rule:" + r.Id;
                Leftover(r.Name, $"regionrules.json {r.Id} Name");
                Leftover(r.Description, $"regionrules.json {r.Id} Description");
                var p = Get(key, "description");
                r.Name = Need(p, "name", key);
                r.Description = Need(p, "short", key);
            }
            foreach (var o in db.OrderOrder)
            {
                // GG-T1465: an order's name and tooltip are its Prose description ("name", "short"); its barks the Commander's lines.
                string key = OrderDef.TextKey(o.Id), bk = OrderDef.BarkKey(o.Id);
                Leftover(o.Name, $"orders.json {o.Id} Name");
                Leftover(o.Text, $"orders.json {o.Id} Text");
                if (o.Barks.Count > 0) Leftover(o.Barks, $"orders.json {o.Id} Barks");
                var p = Get(key, "description");
                o.Name = Need(p, "name", key);
                o.Text = Need(p, "short", key);
                o.Barks = Lines(Get(bk, "bark"), bk);
            }
            foreach (var d in db.Duos)
            {
                // GG-T1310: a Duo support's label (the cut-in reads "Duo: <Label>") and its line are its Prose description.
                if (string.IsNullOrWhiteSpace(d.Id)) continue;
                string key = DuoDef.TextKey(d.Id);
                Leftover(d.Support?.Label, $"duos.json {d.Id} Support Label");
                Leftover(d.Text, $"duos.json {d.Id} Text");
                var p = Get(key, "description");
                if (d.Support != null) d.Support.Label = Need(p, "name", key);
                d.Text = Need(p, "short", key);
            }
            foreach (var st in db.Settlements.Values)
            {
                // GG-T2730: a settlement's and its vendors' shown names are the "name" of their Prose descriptions; Name keeps the key.
                if (string.IsNullOrWhiteSpace(st?.Id)) continue;
                st.Title = Need(Get(st.TextKey, "description"), "name", st.TextKey);
                foreach (var v in st.Vendors)
                {
                    if (string.IsNullOrWhiteSpace(v?.Id)) continue;
                    string vk = v.TextKey(st.Id);
                    v.Title = Need(Get(vk, "description"), "name", vk);
                }
            }
            foreach (var s in db.StageOrder)
                for (int w = 0; w < s.Waves.Count; w++)
                {
                    var wave = s.Waves[w];
                    Leftover(wave.SurpriseLine, $"stages.json {s.Id} wave {w} SurpriseLine");
                    if (string.IsNullOrEmpty(wave.SurpriseSpeaker)) continue;
                    string key = $"bark:surprise/{s.Id}/{w}";
                    wave.SurpriseLine = Lines(Get(key, "bark"), key)[0];
                }
            foreach (var u in db.Caravan.Values)
            {
                if (u.Barks.Count > 0) Leftover(u.Barks, $"caravan.json {u.Id} Barks");
                if (string.IsNullOrEmpty(u.Crew)) continue;
                string key = "bark:caravan/" + u.Id;
                u.Barks = Lines(Get(key, "bark"), key);
            }
            foreach (var e in db.CodexOrder)
            {
                // GG-T936: a Codex body is optional (no text yet = the record's own words, ContentDb.CodexEntry).
                if (string.IsNullOrWhiteSpace(e?.Key)) continue;
                string key = CodexDef.TextKey(e.Key.Trim());
                Leftover(e.Body, $"codex.json {e.Key} Body");
                texts.TryGetValue(key, out var te);
                if (te != null && kindOf[key] != "description") te = null;
                db.Texts[key] = new TextRef
                {
                    Key = key, Kind = "description", Id = te?.Id, Guid = te?.Guid, Version = te?.Version ?? 0,
                    Source = te == null ? null : te.Source ?? "prose", Hash = te?.Hash, Missing = te == null,
                };
                e.Body = te == null ? null : Str(te.Payload, "long") ?? Str(te.Payload, "short");
                if (te != null && e.Body == null) db.TextProblems.Add($"text {key}: payload has no 'long'");
            }
            foreach (var key in keys.Keys)
            {
                // GG-T2927: a storyline's own crawl (e.g. the demo buy page's words) is optional: no text, no paragraphs.
                if (!key.StartsWith(Storylines.KeyPrefix, StringComparison.Ordinal)) continue;
                texts.TryGetValue(key, out var te);
                if (te != null && kindOf[key] != "crawl") te = null;
                db.Texts[key] = new TextRef
                {
                    Key = key, Kind = "crawl", Id = te?.Id, Guid = te?.Guid, Version = te?.Version ?? 0,
                    Source = te == null ? null : te.Source ?? "prose", Hash = te?.Hash, Missing = te == null,
                };
                if (te == null) continue;
                var paras = new List<string>();
                if (te.Payload?["paragraphs"] is JArray pa) foreach (var x in pa) if (x.Type == JTokenType.String) paras.Add((string)x);
                if (paras.Count == 0) db.TextProblems.Add($"text {key}: crawl has no paragraphs");
                else db.StoryParagraphs[key] = paras;
            }
            foreach (var m in db.Mercenaries)
            {
                Leftover(m.Pitch, $"mercenaries.json {m.Class} Pitch");
                Leftover(m.Renewal, $"mercenaries.json {m.Class} Renewal");
                string pk = $"bark:merc/{m.Class}/pitch", rk = $"bark:merc/{m.Class}/renewal";
                m.Pitch = Lines(Get(pk, "bark"), pk)[0];
                m.Renewal = Lines(Get(rk, "bark"), rk)[0];
            }
        }

        /// <summary>A conversation joins by node id (lines) and choice order (choice texts). The words and the gameplay
        /// shape must agree: a node or choice Prose lacks shows a placeholder, a choice whose "next" differs is reported,
        /// and the <see cref="RightAnswerTag"/> must sit exactly on the choices the game's logic rewards.</summary>
        private static void JoinDialogue(ContentDb db, DialogueDef d, Func<string, string, JObject> get, Func<string, string> placeholder,
                                         Action<object, string> leftover)
        {
            string key = "dialogue:" + d.Id;
            var p = get(key, "conversation");
            var byId = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);
            if (p?["nodes"] is JArray nodes)
                foreach (var x in nodes)
                    if (x is JObject o && o["id"]?.Type == JTokenType.String) byId[(string)o["id"]] = o;
            foreach (var n in d.Nodes)
            {
                if (n == null) continue;
                string where = $"dialogues.json {d.Id} node {n.Id}";
                leftover(n.Text, where + " Text");
                byId.TryGetValue(n.Id ?? "", out var tn);
                if (p != null && tn == null) db.TextProblems.Add($"text {key}: no node '{n.Id}' (shows a placeholder)");
                var line = tn?["line"];
                n.Text = line?.Type == JTokenType.String ? (string)line : placeholder($"{key}#{n.Id}");
                var tc = tn?["choices"] as JArray;
                if (tn != null && n.Choices.Count != (tc?.Count ?? 0))
                    db.TextProblems.Add($"text {key} node {n.Id}: {tc?.Count ?? 0} choices in Prose, {n.Choices.Count} in the game");
                for (int i = 0; i < n.Choices.Count; i++)
                {
                    var ch = n.Choices[i];
                    if (ch == null) continue;
                    leftover(ch.Label, $"{where} choice {i + 1} Label");
                    var tch = tc != null && i < tc.Count ? tc[i] as JObject : null;
                    var text = tch?["text"];
                    ch.Label = text?.Type == JTokenType.String ? (string)text : placeholder($"{key}#{n.Id}/{i + 1}");
                    if (tch == null) continue;
                    var next = tch["next"]?.Type == JTokenType.String ? (string)tch["next"] : "";
                    if (!string.Equals(next, ch.Next ?? "", StringComparison.OrdinalIgnoreCase))
                        db.TextProblems.Add($"text {key} node {n.Id} choice {i + 1}: next '{next}' in Prose, '{ch.Next}' in the game");
                    bool tagged = false;
                    if (tch["tags"] is JArray tags) foreach (var t in tags) tagged |= t.Type == JTokenType.String && (string)t == RightAnswerTag;
                    if (tagged != RewardsRightAnswer(ch))
                        db.TextProblems.Add($"text {key} node {n.Id} choice {i + 1}: '{RightAnswerTag}' tag {(tagged ? "on an answer the game doesn't reward" : "missing from the answer the game rewards")}");
                }
            }
            if (d.HasCrawl)
            {
                leftover(d.Crawl, $"dialogues.json {d.Id} Crawl");
                string ck = "crawl:dialogue/" + d.Id;
                var cp = get(ck, "crawl");
                var paras = new List<string>();
                if (cp?["paragraphs"] is JArray a) foreach (var x in a) if (x.Type == JTokenType.String) paras.Add((string)x);
                d.Crawl = paras.Count > 0 ? string.Join("\n\n", paras) : placeholder(ck);
            }
            else leftover(d.Crawl, $"dialogues.json {d.Id} Crawl (and no HasCrawl marker)");
        }

        /// <summary>Whether the game's logic rewards this answer (what the <see cref="RightAnswerTag"/> must mark): an
        /// answer that grants a skill point.</summary>
        public static bool RewardsRightAnswer(DialogueChoice ch)
        {
            foreach (var e in ch.Effects) if (e?.Type == DialogueEffectType.GrantSkillPoint) return true;
            return false;
        }
    }

    /// <summary>One story text as the game resolved it (GG-T355), for debugging and telemetry: the readable key, the
    /// Prose text id, its GUID (null until Prose exports it), the applied version (0 = the seed), and whether it was
    /// missing (the field then shows <see cref="ProseText.Placeholder"/>).</summary>
    public sealed class TextRef
    {
        public string Key;
        public string Kind;
        public string Id;
        public string Guid;
        public int Version;
        /// <summary>"prose" (applied from a published Prose text) or "seed" (the one-time snapshot, never approved).</summary>
        public string Source;
        public string Hash;
        public bool Missing;

        public override string ToString() => Missing ? $"{Key} (missing)" : $"{Key} {Id} v{Version} {Source}{(Guid != null ? " " + Guid : "")}";
    }
}
