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
        /// one its last win earned (the app closed on the results), or End once the last is won. None for a save of another
        /// storyline, or of a chapter this one does not have.</summary>
        public static StoryStep Resume(ContentDb c, StorylineDef storyline, SaveData s, out ChapterDef chapter)
        {
            chapter = null;
            if (storyline == null || s == null || !Same(s.StorylineId, storyline.Id)) return StoryStep.None;
            if (s.ChapterId == null) return StoryStep.End; // between chapters: only the end leaves a save there
            var running = storyline.Chapters.Find(ch => ch != null && Same(ch.Id, s.ChapterId));
            if (running == null) return StoryStep.None;
            var exit = Storylines.ExitStage(c, running);
            if (exit != null && s.ClearedStages.Contains(exit)) return After(storyline, running, out chapter);
            chapter = running;
            return StoryStep.Stay;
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
