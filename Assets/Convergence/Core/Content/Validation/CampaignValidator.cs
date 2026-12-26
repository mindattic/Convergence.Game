using System;
using System.Collections.Generic;
using static Convergence.Core.Content.ContentLoader;

namespace Convergence.Core.Content
{
    /// <summary>The campaign checks: sky, breeds and the Opening, Ending and chapter crawls. Part of <see cref="ContentLoader.Validate"/>.</summary>
    internal static class CampaignValidator
    {
        internal static void Validate(ContentDb db, List<string> p)
        {
            SkyDef.Validate(db, p); // GG-T576
            Breeds.Validate(db, p); // GG-T1774
            ValidateCrawl(db, db.Campaign.Opening, "campaign Opening", p);
            ValidatePages(db, db.Campaign.Opening, "campaign Opening", p);
            ValidateCrawl(db, db.Campaign.Ending, "campaign Ending", p);
            ValidateChapters(db, p);
            ValidateEntries(db, p);
        }

        /// <summary>GG-T2606 (§34.2): every region list entry has an id that resolves for its kind, no entry is listed twice
        /// in the campaign, and every campaign stage has exactly <see cref="ThemeDef.StageWaves"/> waves. An unknown stage id
        /// and a stage in two regions are StageValidator's to report (it walks <see cref="ThemeDef.Stages"/>).</summary>
        internal static void ValidateEntries(ContentDb db, List<string> p)
        {
            var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in db.Campaign.Themes)
            {
                if (t == null) continue;
                for (int i = 0; i < t.Entries.Count; i++)
                {
                    var e = t.Entries[i];
                    string w = $"theme {t.Id} entry {i + 1}";
                    if (e == null) { p.Add($"{w}: null entry"); continue; }
                    // GG-T2745 (§34.4): camps exist only in the save (SaveData.Camps, merged by Checkpoints.Entries).
                    if (e.Kind == EntryKind.Camp) { p.Add($"{w}: a Camping entry is placed in play, never listed in campaign.json"); continue; }
                    if (e.Kind == EntryKind.Stage && e.Id == null) continue; // StageValidator: "a null entry in Stages"
                    if (string.IsNullOrWhiteSpace(e.Id)) { p.Add($"{w}: needs an Id"); continue; }
                    w = $"theme {t.Id} entry {e.Kind} '{e.Id}'";
                    switch (e.Kind)
                    {
                        case EntryKind.Stage:
                            if (db.Stages.TryGetValue(e.Id, out var st) && st.Waves.Count != ThemeDef.StageWaves)
                                p.Add($"{w}: a campaign stage has exactly {ThemeDef.StageWaves} waves, has {st.Waves.Count}");
                            break;
                        case EntryKind.Dialogue:
                            if (!db.Dialogues.ContainsKey(e.Id)) p.Add($"{w}: unknown dialogue");
                            break;
                        case EntryKind.Crawl:
                            if (!CrawlResolves(db, e.Id)) p.Add($"{w}: unknown crawl (a chapter id, or region/<themeId> of a theme with HasCrawl)");
                            else if (db.FullGame != null && !e.Id.StartsWith("region/", StringComparison.OrdinalIgnoreCase))
                            {
                                // GG-T2932: a chapter crawl entry is the road's replay point for the crawl the full game plays
                                // after its stage, so it sits right after that stage.
                                string after = Storylines.ChapterCrawlStage(db, e.Id);
                                var prev = i > 0 ? t.Entries[i - 1] : null;
                                if (after == null || prev == null || prev.Kind != EntryKind.Stage || !string.Equals(prev.Id, after, StringComparison.OrdinalIgnoreCase))
                                    p.Add($"{w}: a chapter crawl entry sits right after the stage that plays it ('{after}')");
                            }
                            break;
                        case EntryKind.Settlement: // GG-T2678: SettlementValidator checks the id and the region
                            break;
                        default:
                            p.Add($"{w}: no {e.Kind} content exists yet");
                            break;
                    }
                    if (e.Kind == EntryKind.Stage) continue; // a stage in two regions is reported by StageValidator
                    string key = e.Kind + "|" + e.Id;
                    if (seen.TryGetValue(key, out var first)) p.Add($"{w}: listed twice (first in theme {first})");
                    else seen[key] = t.Id;
                }
            }
            if (db.FullGame != null) ValidateRegionShape(db, p);
        }

        /// <summary>GG-T2640 (§34.2 items 3 and 9, docs/REGIONS.md rules 3 and 7): in the full game every region lists exactly
        /// <see cref="ThemeDef.RegionStages"/> battle stages, each with a LevelOverride, and levels never fall down a region's
        /// list or from one region to the next. Hand-built fixtures (no full game storyline) are left alone. The wave
        /// authoring rules (rising budgets, no repeated roster) are tools/region_waves.py check.</summary>
        private static void ValidateRegionShape(ContentDb db, List<string> p)
        {
            int last = 0;
            string lastStage = null;
            foreach (var t in db.Campaign.Themes)
            {
                if (t == null) continue;
                int n = 0;
                foreach (var e in t.Entries)
                {
                    if (e?.Kind != EntryKind.Stage || e.Id == null) continue;
                    n++;
                    if (!db.Stages.TryGetValue(e.Id, out var st)) continue;
                    if (!st.LevelOverride.HasValue) { p.Add($"theme {t.Id} stage '{e.Id}': a campaign stage needs a LevelOverride (its region band level)"); continue; }
                    if (st.LevelOverride.Value < last)
                        p.Add($"theme {t.Id} stage '{e.Id}': level {st.LevelOverride.Value} is below {lastStage}'s {last} (levels never fall down the road)");
                    last = st.LevelOverride.Value;
                    if (!(st.FoeHp > 0f) || !(st.FoeStrike > 0f)) p.Add($"theme {t.Id} stage '{e.Id}': FoeHp and FoeStrike must be above 0");
                    lastStage = e.Id;
                }
                if (n != ThemeDef.RegionStages) p.Add($"theme {t.Id}: lists {n} battle stages, a region has exactly {ThemeDef.RegionStages}");
            }
        }

        internal static bool CrawlResolves(ContentDb db, string id)
        {
            const string region = "region/";
            if (id.StartsWith(region, StringComparison.OrdinalIgnoreCase))
                return db.Campaign.Themes.Exists(t => t != null && t.HasCrawl && string.Equals(ThemeDef.RegionCrawlEntry(t.Id), id, StringComparison.OrdinalIgnoreCase));
            return db.Campaign.Chapters.Exists(ch => ch != null && string.Equals(ch.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>GG-T231: a campaign crawl (Opening/Ending) is optional, but one that exists needs text and a known
        /// backdrop theme. The full game storyline says when each plays (GG-T2933, GG-T2934).</summary>
        private static void ValidateCrawl(ContentDb db, CrawlDef crawl, string w, List<string> p)
        {
            if (crawl == null) return;
            if (string.IsNullOrWhiteSpace(crawl.Title)) p.Add($"{w}: needs a Title");
            if (string.IsNullOrWhiteSpace(crawl.Crawl)) p.Add($"{w}: needs Crawl text");
            if (crawl.Backdrop != null && !db.Campaign.Themes.Exists(t => string.Equals(t.Id, crawl.Backdrop, StringComparison.OrdinalIgnoreCase))) p.Add($"{w}: unknown backdrop theme '{crawl.Backdrop}'");
        }

        /// <summary>GG-T1363: the Opening is paged (at least one page, each with a known backdrop theme and words under
        /// its key <c>crawl:opening/&lt;n&gt;</c>); no other crawl has pages.</summary>
        private static void ValidatePages(ContentDb db, CrawlDef opening, string w, List<string> p)
        {
            if (opening != null)
            {
                if (opening.Pages.Count == 0) p.Add($"{w}: needs Pages");
                for (int i = 0; i < opening.Pages.Count; i++)
                {
                    var pg = opening.Pages[i];
                    string wp = $"{w} page {i + 1} ({CrawlDef.OpeningKey(i + 1)})";
                    if (pg == null) { p.Add($"{wp}: null entry"); continue; }
                    if (string.IsNullOrWhiteSpace(pg.Backdrop)) p.Add($"{wp}: needs a Backdrop");
                    else if (!db.Campaign.Themes.Exists(t => string.Equals(t.Id, pg.Backdrop, StringComparison.OrdinalIgnoreCase))) p.Add($"{wp}: unknown backdrop theme '{pg.Backdrop}'");
                    if (string.IsNullOrWhiteSpace(pg.Text) || pg.Text == ProseText.Placeholder(CrawlDef.OpeningKey(i + 1))) p.Add($"{wp}: no text under its key");
                }
            }
            if (db.Campaign.Ending?.Pages.Count > 0) p.Add("campaign Ending: only the Opening has Pages");
            foreach (var ch in db.Campaign.Chapters)
                if (ch?.Pages.Count > 0) p.Add($"campaign chapter '{ch.Id}': only the Opening has Pages");
        }

        /// <summary>GG-T386, GG-T1480, GG-T2932: the chapter crawls. Each has an id, a title, text and a known backdrop. When
        /// the full game storyline is loaded, each is the card of exactly one of its chapters and so plays after the previous
        /// chapter's exit stage (<see cref="Storylines.ChapterCrawls"/>): the last stage of a region (STORY_OUTLINE.md §2),
        /// in campaign order, one chapter to a stage.</summary>
        private static void ValidateChapters(ContentDb db, List<string> p)
        {
            var stages = db.CampaignStages();
            var index = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < stages.Count; i++) index[stages[i].Id] = i;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var ch in db.Campaign.Chapters)
            {
                string w = $"campaign chapter '{ch?.Id}'";
                if (ch == null) { p.Add("campaign Chapters: null entry"); continue; }
                if (string.IsNullOrWhiteSpace(ch.Id) || !System.Text.RegularExpressions.Regex.IsMatch(ch.Id, "^[a-z0-9]+(-[a-z0-9]+)*$"))
                    p.Add($"{w}: needs an Id of lowercase letters, digits and dashes");
                else if (!ids.Add(ch.Id)) p.Add($"{w}: duplicate id");
                if (string.IsNullOrWhiteSpace(ch.Title)) p.Add($"{w}: needs a Title");
                if (string.IsNullOrWhiteSpace(ch.Crawl)) p.Add($"{w}: needs Crawl text");
                if (ch.Backdrop != null && !db.Campaign.Themes.Exists(t => string.Equals(t.Id, ch.Backdrop, StringComparison.OrdinalIgnoreCase)))
                    p.Add($"{w}: unknown backdrop theme '{ch.Backdrop}'");
            }
            if (db.FullGame == null) return; // a content fixture: no storyline places the chapters
            var crawls = Storylines.ChapterCrawls(db);
            foreach (var ch in db.Campaign.Chapters)
                if (ch != null && crawls.FindAll(x => ReferenceEquals(x.Crawl, ch)).Count != 1)
                    p.Add($"campaign chapter '{ch.Id}': must be the card of exactly one full game chapter after the first");
            var byStage = new Dictionary<int, string>();
            int last = -1;
            foreach (var (ch, stage) in crawls)
            {
                string w = $"campaign chapter '{ch.Id}'";
                if (!index.TryGetValue(stage, out int i)) { p.Add($"{w}: follows '{stage}', which is not a campaign stage"); continue; }
                var region = db.ThemeOf(stage);
                if (region == null || !string.Equals(region.Stages[region.Stages.Count - 1], stage, StringComparison.OrdinalIgnoreCase))
                    p.Add($"{w}: follows '{stage}', which is not the last stage of its region");
                if (byStage.TryGetValue(i, out var other)) p.Add($"{w}: '{stage}' already has chapter '{other}'");
                else byStage[i] = ch.Id;
                if (i <= last) p.Add($"{w}: out of campaign order");
                last = Math.Max(last, i);
            }
        }
    }
}
