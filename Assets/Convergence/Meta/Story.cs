using System;
using System.Collections.Generic;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>
    /// The campaign's bookends (§27, GG-T231): the prologue after a new campaign's party pick, and the ending —
    /// crawl, rolling credits, Title — after the first victory over <c>campaign.json</c>'s <c>Ending.Stage</c>.
    /// The postgame themes stay playable afterwards; New Game+ lets the ending play again.
    /// </summary>
    public static class Story
    {
        /// <summary>Set once the ending has played; New Game+ clears it.</summary>
        public const string EndingFlag = "story:ending";

        /// <summary>True when this result should roll the ending: a victory over the ending stage on a save that
        /// hasn't seen it. Never on a Test Mode save (bots never see story).</summary>
        public static bool EndingDue(ContentDb c, SaveData s, bool victory, string stageId) =>
            victory && s != null && !s.TestMode && c.Campaign.Ending?.Stage != null
            && string.Equals(c.Campaign.Ending.Stage, stageId, StringComparison.OrdinalIgnoreCase)
            && !s.Flags.Contains(EndingFlag);

        public static void MarkEndingSeen(SaveData s)
        {
            s.Flags.Add(EndingFlag);
            Codex.Unlock(s, CodexKinds.Story, "ending"); // GG-T929
        }

        /// <summary>GG-T2344: set once the slice ending has played; New Game+ clears it.</summary>
        public const string SliceEndingFlag = "story:slice-ending";

        /// <summary>GG-T2344: true when this result should roll the slice ending (<see cref="Features.Slice"/> on): a victory
        /// over <c>campaign.json</c>'s <c>SliceEnding.Stage</c> on a save that hasn't seen it. Never on a Test Mode save.</summary>
        public static bool SliceEndingDue(ContentDb c, SaveData s, bool victory, string stageId) =>
            Features.Slice && victory && s != null && !s.TestMode && c.Campaign.SliceEnding?.Stage != null
            && string.Equals(c.Campaign.SliceEnding.Stage, stageId, StringComparison.OrdinalIgnoreCase)
            && !s.Flags.Contains(SliceEndingFlag);

        public static void MarkSliceEndingSeen(SaveData s) => s.Flags.Add(SliceEndingFlag);

        /// <summary>GG-T2268: the chosen ending's flag is this plus its id (one at a time); New Game+ clears it.</summary>
        public const string ChosenEndingPrefix = "story:ending/";

        /// <summary>GG-T2268: the council beat the final choice echoes (<see cref="EndingRows"/>).</summary>
        public const string CouncilBeat = "council_morrowsshadow";

        /// <summary>GG-T2268: true when this result should ask the final choice: a victory over the endings' stage on a save
        /// that hasn't chosen. Never on a Test Mode save.</summary>
        public static bool FinalChoiceDue(ContentDb c, SaveData s, bool victory, string stageId)
        {
            var first = c.Campaign.Endings.Count > 0 ? c.Campaign.Endings[0] : null;
            return victory && s != null && !s.TestMode && first?.Stage != null
                && string.Equals(first.Stage, stageId, StringComparison.OrdinalIgnoreCase) && ChosenEnding(c, s) == null;
        }

        /// <summary>GG-T2268: the ending this save chose, or null.</summary>
        public static CrawlDef ChosenEnding(ContentDb c, SaveData s) =>
            s == null ? null : c.Campaign.Endings.Find(e => e?.Id != null && s.Flags.Contains(ChosenEndingPrefix + e.Id));

        /// <summary>GG-T2268: records <paramref name="ending"/> as the save's choice (replacing any earlier one) and opens
        /// its Codex entry, which outlives New Game+.</summary>
        public static void ChooseEnding(SaveData s, CrawlDef ending)
        {
            s.Flags.RemoveWhere(f => f != null && f.StartsWith(ChosenEndingPrefix, StringComparison.Ordinal));
            s.Flags.Add(ChosenEndingPrefix + ending.Id);
            Codex.Unlock(s, CodexKinds.Story, "ending/" + ending.Id);
        }

        /// <summary>GG-T2268: the final choice as vendor menu rows (docs/DESIGN_SYSTEM.md §3.1), one per ending in campaign
        /// order: its title, and as its caption the council's word for it, the line in <see cref="CouncilBeat"/> that names
        /// the title ("Keep it asleep."), or empty when no line does.</summary>
        public static List<VendorRow> EndingRows(ContentDb c)
        {
            var rows = new List<VendorRow>();
            c.Dialogues.TryGetValue(CouncilBeat, out var beat);
            foreach (var e in c.Campaign.Endings)
            {
                if (e?.Id == null) continue;
                var line = Advocate(beat, e);
                rows.Add(new VendorRow { Kind = VendorRowKind.Service, Id = e.Id, Label = e.Title, Caption = line?.Text ?? "" });
            }
            return rows;
        }

        /// <summary>GG-T2268: the line in the council beat that argues for <paramref name="ending"/>, or null.</summary>
        public static DialogueNode Advocate(DialogueDef beat, CrawlDef ending) =>
            beat == null || string.IsNullOrEmpty(ending?.Title) ? null
                : beat.Nodes.Find(n => n?.Text != null && n.Text.IndexOf(ending.Title, StringComparison.OrdinalIgnoreCase) >= 0);

        /// <summary>GG-T386: the chapter crawl due on this save, or null: the latest chapter whose stage the save has
        /// cleared and which hasn't played. Never on a Test Mode save (bots never see story). Earlier unplayed chapters
        /// are skipped, not queued (<see cref="MarkChapterSeen"/>), so a save never sees two scrolls in a row.</summary>
        public static CrawlDef ChapterDue(ContentDb c, SaveData s)
        {
            if (c == null || s == null || s.TestMode) return null;
            CrawlDef due = null;
            foreach (var ch in c.Campaign.Chapters)
                if (ch?.Id != null && ch.Stage != null && s.ClearedStages.Contains(ch.Stage) && !s.SeenCrawls.Contains(ch.SeenMark)) due = ch;
            return due;
        }

        /// <summary>Marks <paramref name="chapter"/> and every chapter before it as played (GG-T386).</summary>
        public static void MarkChapterSeen(ContentDb c, SaveData s, CrawlDef chapter)
        {
            foreach (var ch in c.Campaign.Chapters)
            {
                if (ch?.Id == null) continue;
                s.SeenCrawls.Add(ch.SeenMark);
                Codex.Unlock(s, CodexKinds.Story, "chapter/" + ch.Id); // GG-T929
                if (ReferenceEquals(ch, chapter)) break;
            }
        }

        /// <summary>Marks every chapter crawl played (Test Mode saves, GG-T386).</summary>
        public static void MarkAllChaptersSeen(ContentDb c, SaveData s)
        {
            foreach (var ch in c.Campaign.Chapters) if (ch?.Id != null) s.SeenCrawls.Add(ch.SeenMark);
        }

        /// <summary>GG-T1478: the theme whose region-entry crawl is due on this save, or null: one with a crawl that
        /// hasn't played. Never on a Test Mode save (bots never see story).</summary>
        public static ThemeDef RegionDue(ContentDb c, SaveData s, string themeId)
        {
            if (c == null || s == null || s.TestMode || themeId == null) return null;
            foreach (var t in c.Campaign.Themes)
                if (t != null && string.Equals(t.Id, themeId, StringComparison.OrdinalIgnoreCase))
                    return t.HasCrawl && !string.IsNullOrEmpty(t.Crawl) && !s.SeenCrawls.Contains(t.SeenMark) ? t : null;
            return null;
        }

        /// <summary>GG-T1478: the theme that follows <paramref name="stageId"/>'s theme in campaign order when the stage is
        /// its theme's last (the stop that opens the next region), else null.</summary>
        public static ThemeDef RegionOpenedBy(ContentDb c, string stageId)
        {
            if (c == null || stageId == null) return null;
            var themes = c.Campaign.Themes;
            for (int i = 0; i < themes.Count - 1; i++)
            {
                var st = themes[i]?.Stages;
                if (st != null && st.Count > 0 && string.Equals(st[st.Count - 1], stageId, StringComparison.OrdinalIgnoreCase))
                    return themes[i + 1];
            }
            return null;
        }

        public static void MarkRegionSeen(SaveData s, ThemeDef region) => s.SeenCrawls.Add(region.SeenMark);
    }
}
