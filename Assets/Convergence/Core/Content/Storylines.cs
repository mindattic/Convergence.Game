using System;
using System.Collections.Generic;

namespace Convergence.Core.Content
{
    /// <summary>GG-T2918/GG-T2929: a screen or system a storyline chapter may open. A chapter whose
    /// <see cref="ChapterDef.Opens"/> is empty opens everything; otherwise what it does not list stays shut for that
    /// chapter (Camp, the world list, other regions).</summary>
    public enum StorySystem { Road, Battle, Settlement, Inn, Shop, Forge, Summon, Camp }

    /// <summary>What happens after a storyline's last chapter: the demo's buy page, the credits, or the next storyline.</summary>
    public enum StoryEndAction { BuyPage, Credits, Next }

    /// <summary>One party hero of a chapter preset: its class, its weapon (null: an empty slot, e.g. a forge target), the
    /// armor set worn in every slot the set covers, an optional armor enchant on each piece, and true wounds.</summary>
    public sealed class StoryHeroDef
    {
        public string Class;
        public string Weapon;
        public string ArmorSet;
        public string ArmorEnchant;
        public int TrueWounds;
    }

    /// <summary>A chapter's preset save (GG-T2918's demo presets, folded in): the runner builds a fresh save from it.
    /// <see cref="Level"/> is the start stage's REGIONS.md band level (its <c>LevelOverride</c>, GG-T2915) or up to
    /// <see cref="MaxLevelLead"/> above it.</summary>
    public sealed class StoryPresetDef
    {
        /// <summary>GG-T3783: a preset party has none of the campaign's growth (forged gear, bonds, learned abilities), and at
        /// the stage's own level it won 0 to 59% of first tries in chapters 1 to 4; two levels over, 84 to 97%.</summary>
        public const int MaxLevelLead = 2;
        /// <summary>The game's party size (Meta's Progression.MaxPartySize).</summary>
        public const int MaxParty = 6;
        public int Level;
        public List<StoryHeroDef> Party = new List<StoryHeroDef>();
        public int Gold;
        /// <summary>Item id to count, into the bag.</summary>
        public Dictionary<string, int> Bag = new Dictionary<string, int>();
        /// <summary>Recipes already open (e.g. the town's forge recipe).</summary>
        public List<string> Recipes = new List<string>();
        public int CampKits;
        public int Food;
        /// <summary>The party's HP as a percent of max; 100 unless the chapter starts hurt.</summary>
        public int HpPercent = 100;
        /// <summary>The party mana bar starts full.</summary>
        public bool FullAbilityCurrency;
        /// <summary>Every ability slot is filled so the late kit shows.</summary>
        public bool FullBar;
        /// <summary>GG-T3790: scales foe MaxHP and foe blows in this chapter, on top of the stage's own <see cref="StageDef.FoeHp"/>
        /// and <see cref="StageDef.FoeStrike"/>: those are tuned for the campaign's grown party of six, not for a preset one.</summary>
        public float FoeHp = 1f;
        public float FoeStrike = 1f;
    }

    /// <summary>One chapter of a storyline: a run through one campaign region (a campaign.json theme) from
    /// <see cref="Start"/> to the win at <see cref="Exit"/>.</summary>
    public sealed class ChapterDef
    {
        public string Id;
        /// <summary>A campaign.json theme id.</summary>
        public string Region;
        /// <summary>A stage in the region's Entries; null = the region's first stage entry.</summary>
        public string Start;
        /// <summary>The stage whose win ends the chapter; null = the region's last stage entry.</summary>
        public string Exit;
        /// <summary>The crawl key of the card before the chapter (optional).</summary>
        public string Card;
        /// <summary>A preset save to start from (optional; null carries the running save).</summary>
        public StoryPresetDef Preset;
        /// <summary>The systems the chapter opens; empty = everything.</summary>
        public List<StorySystem> Opens = new List<StorySystem>();

        public bool Allows(StorySystem system) => Opens == null || Opens.Count == 0 || Opens.Contains(system);
    }

    /// <summary>How a storyline ends.</summary>
    public sealed class StoryEndDef
    {
        public StoryEndAction Action;
        /// <summary>The crawl key of the last card (optional).</summary>
        public string Card;
        /// <summary>GG-T2927: <see cref="StoryEndAction.BuyPage"/> only: the crawl key of the buy page's own words (optional;
        /// payload paragraphs: the waking line, then the Pioneer Pack line).</summary>
        public string Page;
        /// <summary><see cref="StoryEndAction.Next"/>: the storyline that follows.</summary>
        public string Next;
    }

    /// <summary>GG-T2929: a storyline (Resources/Content/storylines/&lt;id&gt;.json): an opening crawl, chapters in play
    /// order, an end, and the flags that carry over into what follows (e.g. PioneerPack).</summary>
    public sealed class StorylineDef
    {
        public string Id;
        /// <summary>The opening crawl key (optional).</summary>
        public string Open;
        public List<ChapterDef> Chapters = new List<ChapterDef>();
        public StoryEndDef End = new StoryEndDef();
        public List<string> CarryOver = new List<string>();
        /// <summary>GG-T2937: the crawl key of the Pioneer Pack thank-you words shown when the pack is claimed in this
        /// storyline (optional; the full game's own, e.g. crawl:story/cdos/pioneer; payload paragraphs in order). The "cdos" in
        /// keys and storyline ids is kept from the old title; the full game is Fall of Somnolith (GG-T3083).</summary>
        public string Pioneer;

        /// <summary>Every crawl key the storyline names (opening, chapter cards, last card, buy page, Pioneer Pack
        /// thank-you), nulls skipped.</summary>
        public IEnumerable<string> CrawlKeys()
        {
            if (!string.IsNullOrWhiteSpace(Open)) yield return Open;
            foreach (var c in Chapters)
                if (!string.IsNullOrWhiteSpace(c?.Card)) yield return c.Card;
            if (!string.IsNullOrWhiteSpace(End?.Card)) yield return End.Card;
            if (!string.IsNullOrWhiteSpace(End?.Page)) yield return End.Page; // GG-T2927: the buy page's words
            if (!string.IsNullOrWhiteSpace(Pioneer)) yield return Pioneer; // GG-T2937: the Pioneer Pack thank-you
        }
    }

    /// <summary>GG-T2929: reads storylines/index.json and each file it names, and checks them against the content.
    /// Engine-free; the text source is injected like <see cref="ContentLoader.Load"/>'s. Resources cannot list a folder,
    /// so the index names the files (as battles/index does).</summary>
    public static class Storylines
    {
        public const string Folder = "storylines";
        public const string IndexFile = Folder + "/index";
        /// <summary>A storyline's own crawl keys: "crawl:story/&lt;storylineId&gt;/&lt;name&gt;" (optional until authored).</summary>
        public const string KeyPrefix = "crawl:story/";

        public static string Key(string storylineId, string name) => KeyPrefix + storylineId + "/" + name;

        public static void Load(ContentDb db, Func<string, string> readText)
        {
            foreach (var (file, name, s) in ContentLoader.ReadIndexed<StorylineDef>(db, readText, Folder))
            {
                if (s == null) { db.LoadProblems.Add($"{name}.json: empty storyline"); continue; }
                if (!string.Equals(s.Id, file, StringComparison.OrdinalIgnoreCase)) db.LoadProblems.Add($"storyline {s.Id}: its file is {name}.json");
                if (string.IsNullOrWhiteSpace(s.Id) || db.Storylines.ContainsKey(s.Id)) { db.LoadProblems.Add($"{name}.json: empty or repeated storyline id '{s.Id}'"); continue; }
                db.Storylines[s.Id] = s;
                db.StorylineOrder.Add(s);
            }
        }

        /// <summary>GG-T3724: <paramref name="chapterId"/> of <paramref name="storylineId"/> starts from its own preset save (a
        /// Prologue chapter), so losing in it costs nothing.</summary>
        public static bool HasPreset(ContentDb db, string storylineId, string chapterId) => chapterId != null
            && db.TryStoryline(storylineId)?.Chapters?.Find(ch => ch != null && string.Equals(ch.Id, chapterId, StringComparison.OrdinalIgnoreCase))?.Preset != null;

        /// <summary>The region's stage entries, in order (empty for an unknown region).</summary>
        public static List<string> RegionStages(ContentDb db, string region)
        {
            var list = new List<string>();
            var theme = db.Campaign?.Themes?.Find(t => t != null && string.Equals(t.Id, region, StringComparison.OrdinalIgnoreCase));
            if (theme?.Entries == null) return list;
            foreach (var e in theme.Entries)
                if (e != null && e.Kind == EntryKind.Stage && !string.IsNullOrWhiteSpace(e.Id)) list.Add(e.Id);
            return list;
        }

        /// <summary>The chapter's start stage: its <see cref="ChapterDef.Start"/>, else its region's first stage entry.</summary>
        public static string StartStage(ContentDb db, ChapterDef c)
        {
            if (c == null) return null;
            if (c.Start != null) return c.Start;
            var s = RegionStages(db, c.Region);
            return s.Count > 0 ? s[0] : null;
        }

        /// <summary>The chapter's exit stage: its <see cref="ChapterDef.Exit"/>, else its region's last stage entry.</summary>
        public static string ExitStage(ContentDb db, ChapterDef c)
        {
            if (c == null) return null;
            if (c.Exit != null) return c.Exit;
            var s = RegionStages(db, c.Region);
            return s.Count > 0 ? s[s.Count - 1] : null;
        }

        /// <summary>GG-T2932: the chapter crawls the full game (<see cref="ContentDb.FullGame"/>) plays, in chapter order, each
        /// with the stage whose first victory plays it: a chapter's <see cref="ChapterDef.Card"/> naming a campaign chapter
        /// crawl (<c>crawl:chapter/&lt;id&gt;</c>) plays after the previous chapter's exit stage (<see cref="ExitStage"/>).
        /// Empty without the full game (a content fixture).</summary>
        public static List<(CrawlDef Crawl, string Stage)> ChapterCrawls(ContentDb db)
        {
            var list = new List<(CrawlDef Crawl, string Stage)>();
            var chapters = db?.FullGame?.Chapters;
            if (chapters == null) return list;
            for (int i = 1; i < chapters.Count; i++)
            {
                var card = chapters[i]?.Card;
                if (card == null || !card.StartsWith("crawl:chapter/", StringComparison.Ordinal)) continue;
                var crawl = db.CrawlRecord(card);
                string stage = ExitStage(db, chapters[i - 1]);
                if (crawl != null && stage != null) list.Add((crawl, stage));
            }
            return list;
        }

        /// <summary>GG-T2932: the stage whose first victory plays chapter crawl <paramref name="crawlId"/> (see
        /// <see cref="ChapterCrawls"/>), or null when no full game chapter opens with it.</summary>
        public static string ChapterCrawlStage(ContentDb db, string crawlId)
        {
            foreach (var (crawl, stage) in ChapterCrawls(db))
                if (string.Equals(crawl.Id, crawlId, StringComparison.OrdinalIgnoreCase)) return stage;
            return null;
        }

        /// <summary>GG-T2932: true when <paramref name="stageId"/>'s first victory plays a chapter crawl.</summary>
        public static bool EndsChapter(ContentDb db, string stageId)
        {
            if (stageId == null) return false;
            foreach (var (_, stage) in ChapterCrawls(db))
                if (string.Equals(stage, stageId, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Every id resolves, chapters sit in their regions in order, presets match the start stage's band, crawl
        /// keys are real or storyline-owned, and the numbers are sane.</summary>
        public static void Validate(ContentDb db, List<string> problems)
        {
            if (db.StorylineOrder.Count == 0) return;
            var keys = ProseText.Keys(db);
            foreach (var s in db.StorylineOrder)
            {
                string at = $"storyline {s.Id}";
                foreach (var key in s.CrawlKeys()) CheckCrawl(s, key, keys, at, problems);
                if (s.Chapters == null || s.Chapters.Count == 0) problems.Add($"{at}: no chapters");
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var c in s.Chapters ?? new List<ChapterDef>())
                {
                    if (c == null) { problems.Add($"{at}: a null chapter"); continue; }
                    if (string.IsNullOrWhiteSpace(c.Id) || !seen.Add(c.Id)) problems.Add($"{at}: empty or repeated chapter id '{c.Id}'");
                    ValidateChapter(db, c, $"{at} chapter {c.Id}", problems);
                }
                var end = s.End ?? new StoryEndDef();
                if (end.Action == StoryEndAction.Next)
                {
                    if (string.IsNullOrWhiteSpace(end.Next) || !db.Storylines.ContainsKey(end.Next)) problems.Add($"{at}: End.Next '{end.Next}' is not a storyline");
                }
                else if (end.Next != null) problems.Add($"{at}: End.Next is set but End.Action is {end.Action}");
                if (end.Page != null && end.Action != StoryEndAction.BuyPage) problems.Add($"{at}: End.Page is set but End.Action is {end.Action}"); // GG-T2927
                if (s.Pioneer != null && !s.Pioneer.StartsWith(Key(s.Id, ""), StringComparison.Ordinal))
                    problems.Add($"{at}: Pioneer '{s.Pioneer}' is not one of its own crawls ({Key(s.Id, "")}<name>)"); // GG-T2937
                foreach (var f in s.CarryOver ?? new List<string>())
                    if (string.IsNullOrWhiteSpace(f)) problems.Add($"{at}: an empty CarryOver flag");
            }
            ValidateFullGame(db, problems);
        }

        /// <summary>GG-T2931: the full game (<see cref="ContentDb.FullGameId"/>) is the whole campaign: every campaign theme with
        /// stage entries is exactly one chapter, in a whole-region shape (Id = Region; no Start, Exit, Preset or Opens), the
        /// storyline ends on the Credits, and each chapter's card is a campaign chapter crawl (none on the first chapter: it
        /// plays after the previous chapter's exit stage, GG-T2932). Nothing to check when the full game is not loaded (test fixtures).</summary>
        private static void ValidateFullGame(ContentDb db, List<string> problems)
        {
            var s = db.FullGame;
            if (s == null) return;
            string at = $"storyline {s.Id}";
            var chapters = s.Chapters ?? new List<ChapterDef>();
            var covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in chapters)
            {
                if (c == null) continue;
                string cat = $"{at} chapter {c.Id}";
                if (!string.Equals(c.Id, c.Region, StringComparison.OrdinalIgnoreCase)) problems.Add($"{cat}: the full game's chapter id must be its region '{c.Region}'");
                if (c.Start != null || c.Exit != null) problems.Add($"{cat}: the full game plays whole regions (no Start or Exit)");
                if (c.Preset != null) problems.Add($"{cat}: the full game has no presets");
                if (c.Opens != null && c.Opens.Count > 0) problems.Add($"{cat}: the full game opens every system (Opens must be empty)");
                if (c.Region != null && !covered.Add(c.Region)) problems.Add($"{cat}: region '{c.Region}' is already a chapter");
            }
            foreach (var t in db.Campaign?.Themes ?? new List<ThemeDef>())
                if (t != null && RegionStages(db, t.Id).Count > 0 && !covered.Contains(t.Id))
                    problems.Add($"{at}: campaign region '{t.Id}' is not a chapter");
            if ((s.End ?? new StoryEndDef()).Action != StoryEndAction.Credits) problems.Add($"{at}: the full game must end on the Credits");
            for (int i = 0; i < chapters.Count; i++)
            {
                var card = chapters[i]?.Card;
                if (card == null) continue;
                string cat = $"{at} chapter {chapters[i].Id}";
                if (i == 0) problems.Add($"{cat}: the first chapter has no card (the Open plays before it)");
                else if (!card.StartsWith("crawl:chapter/", StringComparison.Ordinal) || db.CrawlRecord(card) == null)
                    problems.Add($"{cat}: card '{card}' is not a campaign chapter crawl");
            }
        }

        private static void CheckCrawl(StorylineDef s, string key, Dictionary<string, string> keys, string at, List<string> problems)
        {
            if (!key.StartsWith("crawl:", StringComparison.Ordinal)) { problems.Add($"{at}: '{key}' is not a crawl key"); return; }
            string own = KeyPrefix + s.Id + "/";
            if (key.StartsWith(KeyPrefix, StringComparison.Ordinal))
            {
                if (key.StartsWith(own, StringComparison.Ordinal) && key.Length > own.Length) return;
            }
            else if (keys.TryGetValue(key, out var kind) && kind == "crawl") return;
            problems.Add($"{at}: crawl key '{key}' is neither an existing crawl nor one of its own ({KeyPrefix}{s.Id}/<name>)");
        }

        private static void ValidateChapter(ContentDb db, ChapterDef c, string at, List<string> problems)
        {
            var stages = RegionStages(db, c.Region);
            if (!db.Campaign.Themes.Exists(t => t != null && string.Equals(t.Id, c.Region, StringComparison.OrdinalIgnoreCase)))
                problems.Add($"{at}: Region '{c.Region}' is not a theme");
            else
            {
                int start = c.Start == null ? 0 : stages.FindIndex(x => string.Equals(x, c.Start, StringComparison.OrdinalIgnoreCase));
                int exit = c.Exit == null ? stages.Count - 1 : stages.FindIndex(x => string.Equals(x, c.Exit, StringComparison.OrdinalIgnoreCase));
                if (stages.Count == 0) problems.Add($"{at}: region '{c.Region}' has no stage entries");
                if (c.Start != null && start < 0) problems.Add($"{at}: Start '{c.Start}' is not a stage entry of {c.Region}");
                if (c.Exit != null && exit < 0) problems.Add($"{at}: Exit '{c.Exit}' is not a stage entry of {c.Region}");
                if (start >= 0 && exit >= 0 && exit < start) problems.Add($"{at}: Exit '{c.Exit}' comes before Start '{c.Start}' in {c.Region}");
            }
            if (c.Opens != null && c.Opens.Count > 0 && !c.Opens.Contains(StorySystem.Battle)) problems.Add($"{at}: opens no battle");
            if (c.Preset != null) ValidatePreset(db, c.Preset, StartStage(db, c), at, problems);
        }

        private static void ValidatePreset(ContentDb db, StoryPresetDef p, string startStage, string at, List<string> problems)
        {
            if (startStage != null && db.Stages.TryGetValue(startStage, out var stage) && stage.LevelOverride is int band && (p.Level < band || p.Level > band + StoryPresetDef.MaxLevelLead))
                problems.Add($"{at}: preset level {p.Level} is not within {StoryPresetDef.MaxLevelLead} levels above start stage {startStage}'s band level {band}");
            if (startStage != null && !db.Stages.ContainsKey(startStage)) problems.Add($"{at}: unknown start stage '{startStage}'");
            if (p.Level < 1) problems.Add($"{at}: level {p.Level} below 1");
            if (!(p.FoeHp > 0f) || !(p.FoeStrike > 0f)) problems.Add($"{at}: preset FoeHp and FoeStrike must be above 0");
            if (p.Party == null || p.Party.Count == 0 || p.Party.Count > StoryPresetDef.MaxParty) problems.Add($"{at}: party must hold 1-{StoryPresetDef.MaxParty} heroes");
            foreach (var h in p.Party ?? new List<StoryHeroDef>())
            {
                if (!new ValidationRefs(db, problems).RequiredClass(h?.Class, at)) continue;
                if (h.Weapon != null && db.TryItem(h.Weapon) == null) problems.Add($"{at} {h.Class}: unknown weapon '{h.Weapon}'");
                else if (h.Weapon != null && db.TryItem(h.Weapon).IsRetiredGear) problems.Add($"{at} {h.Class}: weapon '{h.Weapon}' is retired gear (GG-T3643)");
                if (h.ArmorSet != null && !db.ArmorSets.ContainsKey(h.ArmorSet)) problems.Add($"{at} {h.Class}: unknown armor set '{h.ArmorSet}'");
                if (h.ArmorEnchant != null && db.TryArmorEnchant(h.ArmorEnchant) == null) problems.Add($"{at} {h.Class}: unknown armor enchant '{h.ArmorEnchant}'");
                if (h.TrueWounds < 0) problems.Add($"{at} {h.Class}: negative true wounds");
            }
            foreach (var kv in p.Bag ?? new Dictionary<string, int>())
            {
                if (db.TryItem(kv.Key) == null) problems.Add($"{at}: unknown bag item '{kv.Key}'");
                if (kv.Value < 1) problems.Add($"{at}: bag item '{kv.Key}' count below 1");
            }
            foreach (var r in p.Recipes ?? new List<string>())
                if (db.TryRecipe(r) == null) problems.Add($"{at}: unknown recipe '{r}'");
            if (p.Gold < 0 || p.CampKits < 0 || p.Food < 0) problems.Add($"{at}: negative gold, camp kits or food");
            if (p.HpPercent < 1 || p.HpPercent > 100) problems.Add($"{at}: HpPercent {p.HpPercent} outside 1-100");
        }
    }
}
