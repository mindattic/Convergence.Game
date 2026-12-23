using System;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>What a storyline played chapter by chapter does next.</summary>
    public enum StoryStep
    {
        /// <summary>Nothing of the storyline's own: the usual flow (the full game, a loss, another storyline's save).</summary>
        None,
        /// <summary>The running chapter is still to be won.</summary>
        Stay,
        /// <summary>The next chapter plays.</summary>
        Chapter,
        /// <summary>The storyline ends (its last card, then its End).</summary>
        End,
    }

    /// <summary>
    /// GG-T3770: where a storyline of chapters (the Prologue) goes, engine-free, so every screen asks the same rule: after a
    /// win the next chapter or the end, never the campaign's next stage; on Continue the chapter the save stopped in, or the
    /// one a win already earned; and which stages and regions a running chapter opens. The full game runs no
    /// <see cref="ChapterDef"/> (its chapters play through the road), so it always gets <see cref="StoryStep.None"/>.
    /// </summary>
    public static class StoryRoute
    {
        /// <summary>After a battle on <paramref name="stageId"/> with <paramref name="running"/> the running chapter (null:
        /// none): winning its exit stage plays <paramref name="next"/> or ends the storyline; anything else is None.</summary>
        public static StoryStep AfterBattle(ContentDb c, StorylineDef storyline, ChapterDef running, bool victory, string stageId, out ChapterDef next)
        {
            next = null;
            if (!victory || storyline == null || running == null || stageId == null) return StoryStep.None;
            if (!Same(Storylines.ExitStage(c, running), stageId)) return StoryStep.None;
            return After(storyline, running, out next);
        }

        /// <summary>Where a saved run of <paramref name="storyline"/> stands: Stay with the chapter it is in, Chapter with the
        /// one its last win earned (the app closed on the results), or End once the last is won. A chapter this storyline does
        /// not have (GG-T3780: renamed or cut since the save) plays the first chapter not yet won. None for a save of another
        /// storyline, or of none.</summary>
        public static StoryStep Resume(ContentDb c, StorylineDef storyline, SaveData s, out ChapterDef chapter)
        {
            chapter = null;
            if (storyline == null || s == null || !Same(s.StorylineId, storyline.Id)) return StoryStep.None;
            if (s.ChapterId == null) return StoryStep.End; // between chapters: only the end leaves a save there
            var running = storyline.Chapters.Find(ch => ch != null && Same(ch.Id, s.ChapterId));
            bool Won(ChapterDef ch) => Storylines.ExitStage(c, ch) is string exit && s.ClearedStages.Contains(exit);
            if (running == null)
            {
                chapter = storyline.Chapters.Find(ch => ch != null && !Won(ch));
                return chapter != null ? StoryStep.Chapter : StoryStep.End;
            }
            if (Won(running)) return After(storyline, running, out chapter);
            chapter = running;
            return StoryStep.Stay;
        }

        /// <summary>GG-T3777: <paramref name="s"/> is a run of <paramref name="storyline"/> its End has not played, so a new
        /// start over it loses something. A finished run (between chapters) loses nothing.</summary>
        public static bool InProgress(StorylineDef storyline, SaveData s) =>
            storyline != null && s?.ChapterId != null && Same(s.StorylineId, storyline.Id);

        /// <summary>GG-T3777: how many chapters of <paramref name="storyline"/> the run <paramref name="s"/> is past.</summary>
        public static int ChaptersWon(ContentDb c, StorylineDef storyline, SaveData s)
        {
            switch (Resume(c, storyline, s, out var at))
            {
                case StoryStep.Stay: case StoryStep.Chapter: return storyline.Chapters.IndexOf(at);
                case StoryStep.End: return storyline.Chapters.Count;
                default: return 0;
            }
        }

        /// <summary>GG-T3777: the save slot a new run of <paramref name="storyline"/> goes in. The run Continue shows
        /// (<paramref name="shown"/>: the slot in play, else the most recent) is started over; else the first free slot; with
        /// every slot taken, a finished run's, else the shown one. <paramref name="ask"/>: the slot holds a run in progress or
        /// a save that is not this storyline's (or can't be read), so the player must agree first.</summary>
        /// <param name="saves">Each slot's save; null for an empty slot or one that can't be read.</param>
        /// <param name="used">Whether each slot holds a file.</param>
        public static int SlotFor(StorylineDef storyline, int shown, SaveData[] saves, bool[] used, out bool ask)
        {
            bool Run(int i) => storyline != null && Same(saves[i]?.StorylineId, storyline.Id);
            bool valid = shown >= 0 && shown < saves.Length;
            ask = false;
            if (valid && Run(shown)) { ask = InProgress(storyline, saves[shown]); return shown; }
            int free = Array.IndexOf(used, false);
            if (free >= 0) return free;
            for (int i = 0; i < saves.Length; i++)
                if (Run(i) && !InProgress(storyline, saves[i])) return i;
            ask = true;
            return valid ? shown : 0;
        }

        /// <summary>May <paramref name="stageId"/> be fought in <paramref name="running"/>? Only the campaign stages of its
        /// region from its start to its exit; a stage no region lists (a road fight, a drill) is not the campaign's and is
        /// left to the systems the chapter opens. Between chapters (null) no campaign stage is.</summary>
        public static bool StageOpen(ContentDb c, ChapterDef running, string stageId)
        {
            if (c?.ThemeOf(stageId) == null) return true;
            if (running == null) return false;
            var stages = Storylines.RegionStages(c, running.Region);
            int At(string id) => stages.FindIndex(x => Same(x, id));
            int at = At(stageId);
            return at >= 0 && at >= At(Storylines.StartStage(c, running)) && at <= At(Storylines.ExitStage(c, running));
        }

        /// <summary>May <paramref name="regionId"/>'s road be walked in <paramref name="running"/>? Only its own region's.</summary>
        public static bool RegionOpen(ChapterDef running, string regionId) => running != null && Same(running.Region, regionId);

        private static StoryStep After(StorylineDef storyline, ChapterDef running, out ChapterDef next)
        {
            int at = storyline.Chapters.IndexOf(running);
            next = at + 1 < storyline.Chapters.Count ? storyline.Chapters[at + 1] : null;
            return next != null ? StoryStep.Chapter : StoryStep.End;
        }

        private static bool Same(string a, string b) => a != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
