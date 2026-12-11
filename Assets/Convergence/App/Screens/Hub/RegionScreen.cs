using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2608 (BIBLE §34.2): what is left of the region stage list once its road (<see cref="RegionTravelScreen"/>)
    /// replaced it (GG-T2845): the region helpers the road, the hub and the results share - which region is next, where
    /// a battle's results return to, the results' Next entry (a stage or a beat), a beat entry's playback, a rest's
    /// outcome and a stage's farmable drops.
    /// </summary>
    public static class RegionScreen
    {
        private static GameApp App => GameApp.I;

        /// <summary>The region the next entry is in: the region of <see cref="HubScreen.NextStage"/>, else the last open one.</summary>
        public static ThemeDef NextRegion(ContentDb c, SaveData s)
        {
            var next = HubScreen.NextStage(c, s);
            var t = next == null ? null : c.ThemeOf(next);
            if (t != null && t.Entries.Count > 0) return t;
            return c?.Campaign?.Themes.LastOrDefault(r => r != null && r.Entries.Count > 0 && Progression.IsRegionOpen(c, s, r));
        }

        /// <summary>GG-T2610: where a battle's results return to: its region's road at the stage's bar
        /// (<see cref="RegionTravelScreen.After(ContentDb, string, bool)"/>). Null when no region lists it.</summary>
        public static System.Func<GameScreen> After(ContentDb c, string stageId, bool advance) =>
            RegionTravelScreen.After(c, stageId, advance);

        /// <summary>GG-T2610: the results' Next entry: the stage entry right after <paramref name="stageId"/> in its region
        /// (past any beats, which play on the way in), when it can be fought; null otherwise.</summary>
        public static string NextStageEntry(ContentDb c, SaveData s, string stageId)
        {
            var region = stageId == null ? null : c?.ThemeOf(stageId);
            int at = region == null ? -1 : region.Entries.FindIndex(e => e != null && e.Kind == EntryKind.Stage && e.Id == stageId);
            if (at < 0) return null;
            for (int j = at + 1; j < region.Entries.Count; j++)
            {
                var e = region.Entries[j];
                if (e == null || e.Kind != EntryKind.Stage) continue;
                return c.TryStage(e.Id) != null && Progression.IsStageEntryOpen(c, s, region, j) ? e.Id : null;
            }
            return null;
        }

        /// <summary>After a camp or settlement rest: a refusal toasts why; a rest saves, says so and opens the caravan hub
        /// for that visit (GG-T2618, §34.3.1: the caravan is reached at a camp or settlement). The hub's Break camp brings
        /// the road back; <paramref name="back"/> is what replaces the page when there is no hub to go home to.</summary>
        internal static void Rested(Result r, System.Func<GameScreen> back)
        {
            if (!r.Ok) { App.Toast(r.Message ?? "Can't rest here"); App.Audio.Sfx("ui.error"); return; }
            App.Persist();
            App.Toast(r.Message ?? "The party is fully rested");
            if (!App.Router.Home()) App.Router.Replace(back());
        }

        /// <summary>GG-T2718: plays (or replays) a beat entry: a Dialogue entry its conversation (its own crawl first,
        /// <see cref="StoryBeats.Play"/>), a Crawl entry its chapter or region-entry crawl. When it ends,
        /// <see cref="Progression.MarkSeen"/> records it (opening the entry below) and <paramref name="back"/> (by default the
        /// region's road) comes back. A Cutscene (no content yet) or a beat whose content is gone stays inert (null).</summary>
        /// <remarks>GG-T2732: the results' Next entry plays a beat entry directly; <paramref name="show"/> puts the beat's
        /// first screen up (the road replaces itself; the results land it over Camp).</remarks>
        public static System.Action BeatPlay(ContentDb c, ThemeDef region, int index, bool seen, System.Action<GameScreen> show,
            System.Func<GameScreen> back = null)
        {
            var e = region.Entries[index];
            string rid = region.Id;
            string mark = null; // a crawl's own seen-mark, recorded with the entry once it ends
            GameScreen Done()
            {
                var app = GameApp.I;
                if (mark != null) app.Save.SeenCrawls.Add(mark);
                Progression.MarkSeen(app.Content, app.Save, rid, index);
                app.Persist();
                return back?.Invoke() ?? new RegionTravelScreen(rid); // GG-T2845: the road, on the party's spot
            }
            switch (e.Kind)
            {
                case EntryKind.Dialogue:
                    if (e.Id == null || !c.Dialogues.TryGetValue(e.Id, out var beat)) return null;
                    return () => show(StoryBeats.Play(beat, Done, rid));
                case EntryKind.Crawl:
                    var crawl = Crawl(c, e.Id, out mark);
                    if (crawl == null) return null;
                    return () => show(new StoryCrawlScreen(crawl, Done, !seen));
                default: return null;
            }
        }

        /// <summary>GG-T2732: the results' Next entry when the entry right after <paramref name="stageId"/> in its region is
        /// an open beat (talk or crawl): plays it, landed over Camp (<see cref="StoryBeats.Land"/>, any chapter crawl due
        /// first), and its end returns to the region's road. Null when that entry is a stage, locked or inert.</summary>
        public static System.Action NextBeat(ContentDb c, SaveData s, string stageId)
        {
            var region = stageId == null ? null : c?.ThemeOf(stageId);
            int at = region == null ? -1 : region.Entries.FindIndex(e => e != null && e.Kind == EntryKind.Stage && e.Id == stageId);
            int j = at + 1;
            if (at < 0 || j >= region.Entries.Count) return null;
            var next = region.Entries[j];
            if (next == null || next.Kind == EntryKind.Stage || !Progression.IsEntryOpen(c, s, region, j)) return null;
            return BeatPlay(c, region, j, Progression.IsSeen(s, next), first => StoryBeats.Land(StoryBeats.WithChapter(first), true));
        }

        /// <summary>A Crawl entry's crawl: a chapter's (<c>ch01</c>), or <c>region/&lt;themeId&gt;</c> for that region's
        /// entry crawl; <paramref name="mark"/> is what <see cref="SaveData.SeenCrawls"/> records once it plays. Null when
        /// it resolves to nothing.</summary>
        internal static CrawlDef Crawl(ContentDb c, string id, out string mark)
        {
            mark = null;
            if (string.IsNullOrEmpty(id)) return null;
            const string prefix = "region/";
            if (id.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
            {
                var t = Progression.Region(c, id.Substring(prefix.Length));
                if (t == null || string.IsNullOrEmpty(t.Crawl)) return null;
                mark = t.SeenMark;
                return new CrawlDef { Title = t.Name, Crawl = t.Crawl, Backdrop = t.Id };
            }
            var ch = c.Campaign?.Chapters.Find(x => x != null && string.Equals(x.Id, id, System.StringComparison.OrdinalIgnoreCase));
            if (ch == null) return null;
            mark = ch.SeenMark;
            return ch;
        }

        /// <summary>GG-T2626/GG-T2772: the crafting materials and quest items a stage's wave enemies can drop (their classes'
        /// drop tables, chance above 0), each once, most likely first (its best chance across the tables; ties keep wave and
        /// table order). Gear, consumables and currency rolls are left out: the strip is for what is worth farming.
        /// The per-item test for "Where to farm" is <see cref="RequestCatalog.Drops"/>.</summary>
        public static List<string> StageDrops(ContentDb c, StageDef st)
        {
            var ids = new List<string>();
            var best = new Dictionary<string, float>();
            if (c == null || st?.Waves == null) return ids;
            foreach (var w in st.Waves)
                if (w?.Enemies != null)
                    foreach (var en in w.Enemies)
                    {
                        var table = en == null ? null : c.TryClass(en.Class)?.DropTable;
                        if (table == null || !c.DropTables.TryGetValue(table, out var dt) || dt?.Entries == null) continue;
                        foreach (var de in dt.Entries)
                        {
                            if (de == null || de.Chance <= 0f) continue;
                            var it = c.TryItem(de.Item);
                            if (it == null || (it.Type != ItemType.CraftingMaterial && it.Type != ItemType.QuestItem)) continue;
                            if (!best.TryGetValue(de.Item, out var prev)) ids.Add(de.Item);
                            if (de.Chance > prev) best[de.Item] = de.Chance;
                        }
                    }
            return ids.OrderByDescending(id => best[id]).ToList();
        }
    }
}
