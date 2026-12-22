using System;
using System.Collections.Generic;
using Convergence.Core;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>
    /// The campaign's bookends (§27, GG-T231, GG-T2933): the full game storyline's (<see cref="ContentDb.FullGame"/>)
    /// <c>Open</c> after a new campaign's party pick, and its <c>End</c> — the <c>Credits</c> action's card, rolling
    /// credits, Title — after the first victory over the last chapter's exit stage. The game has one ending, at the
    /// Convergence; New Game+ lets it play again.
    /// <para>The crawl records behind the keys (title, backdrop, words) stay campaign.json's
    /// (<see cref="ContentDb.CrawlRecord"/>).</para>
    /// </summary>
    public static class Story
    {
        /// <summary>Set once the ending has played; New Game+ clears it.</summary>
        public const string EndingFlag = "story:ending";

        /// <summary>GG-T2933: the stage whose first victory rolls the ending: the full game storyline's last chapter's exit
        /// stage when its <c>End</c> is <see cref="StoryEndAction.Credits"/>, else null (no ending).</summary>
        public static string EndingStage(ContentDb c)
        {
            var game = c?.FullGame;
            if (game?.End == null || game.End.Action != StoryEndAction.Credits || game.Chapters.Count == 0) return null;
            return Storylines.ExitStage(c, game.Chapters[game.Chapters.Count - 1]);
        }

        /// <summary>GG-T2933: the ending's crawl record: the full game storyline's <c>End.Card</c> (<c>crawl:ending</c>), or
        /// null when it names none.</summary>
        public static CrawlDef EndingCard(ContentDb c) => c?.CrawlRecord(c.FullGame?.End?.Card);

        /// <summary>GG-T3729: the scene played before the ending's card: the eighth engine wakes, each council voice speaks for
        /// its reading, and the Convergence comes. Null when the content has none. Its FlagNotSet <see cref="EndingFlag"/>
        /// condition keeps a later launch from playing it again.</summary>
        public const string EndingSceneId = "convergence";
        public static DialogueDef EndingScene(ContentDb c) =>
            c != null && c.Dialogues.TryGetValue(EndingSceneId, out var d) ? d : null;

        /// <summary>GG-T2933: the opening's crawl record: the full game storyline's <c>Open</c> (<c>crawl:opening/1</c>, a
        /// paged crawl played page by page), or null when it names none.</summary>
        public static CrawlDef OpeningCard(ContentDb c) => c?.CrawlRecord(c.FullGame?.Open);

        /// <summary>True when this result should roll the ending: a victory over <see cref="EndingStage"/> on a save that
        /// hasn't seen it. Never on a Test Mode save (bots never see story).</summary>
        public static bool EndingDue(ContentDb c, SaveData s, bool victory, string stageId)
        {
            if (!victory || s == null || s.TestMode || s.Flags.Contains(EndingFlag)) return false;
            var stage = EndingStage(c);
            return stage != null && IdMatch.Same(stage, stageId);
        }

        public static void MarkEndingSeen(SaveData s)
        {
            s.Flags.Add(EndingFlag);
            Codex.Unlock(s, CodexKinds.Story, "ending"); // GG-T929
        }

        /// <summary>GG-T386, GG-T2932: the chapter crawl due on this save, or null: the latest of the full game storyline's
        /// chapter crawls (<see cref="Storylines.ChapterCrawls"/>, each played after the previous chapter's exit stage)
        /// whose stage the save has cleared and which hasn't played. Never on a Test Mode save (bots never see story).
        /// Earlier unplayed chapters are skipped, not queued (<see cref="MarkChapterSeen"/>), so a save never sees two
        /// scrolls in a row.</summary>
        public static CrawlDef ChapterDue(ContentDb c, SaveData s)
        {
            if (c == null || s == null || s.TestMode) return null;
            CrawlDef due = null;
            foreach (var (ch, stage) in Storylines.ChapterCrawls(c))
                if (ch.Id != null && s.ClearedStages.Contains(stage) && !s.SeenCrawls.Contains(ch.SeenMark)) due = ch;
            return due;
        }

        /// <summary>Marks <paramref name="chapter"/> and every chapter crawl before it in the full game storyline as played
        /// (GG-T386, GG-T2932).</summary>
        public static void MarkChapterSeen(ContentDb c, SaveData s, CrawlDef chapter)
        {
            foreach (var (ch, _) in Storylines.ChapterCrawls(c))
            {
                if (ch.Id == null) continue;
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
                if (t != null && IdMatch.Same(t.Id, themeId))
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
                if (st != null && st.Count > 0 && IdMatch.Same(st[st.Count - 1], stageId))
                    return themes[i + 1];
            }
            return null;
        }

        public static void MarkRegionSeen(SaveData s, ThemeDef region) => s.SeenCrawls.Add(region.SeenMark);
    }
}
