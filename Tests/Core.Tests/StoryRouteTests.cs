using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T3770: the Prologue's six chapters play in order: a win leads to the next chapter or the end and never to
    /// a campaign stage, Continue picks the run up where it stopped, and a chapter opens only its own stages.</summary>
    public class StoryRouteTests
    {
        private static ContentDb Real => TestKit.Real;
        private static StorylineDef Prologue => Real.TryStoryline(Real.Products.Prologue.Storyline);

        private static SaveData In(ChapterDef chapter, params string[] cleared)
        {
            var s = new SaveData { StorylineId = Prologue.Id, ChapterId = chapter?.Id };
            foreach (var id in cleared) s.ClearedStages.Add(id);
            return s;
        }

        [Test]
        public void Winning_each_chapter_leads_to_the_next_and_the_last_to_the_end()
        {
            var chapters = Prologue.Chapters;
            Assert.That(chapters.Count, Is.EqualTo(6));
            for (int i = 0; i < chapters.Count; i++)
            {
                var step = StoryRoute.AfterBattle(Real, Prologue, chapters[i], true, Storylines.ExitStage(Real, chapters[i]), out var next);
                bool last = i == chapters.Count - 1;
                Assert.That(step, Is.EqualTo(last ? StoryStep.End : StoryStep.Chapter), chapters[i].Id);
                Assert.That(next, Is.SameAs(last ? null : chapters[i + 1]), chapters[i].Id);
            }
        }

        [Test]
        public void A_loss_or_another_stage_does_not_move_the_story()
        {
            var ch = Prologue.Chapters[0];
            Assert.That(StoryRoute.AfterBattle(Real, Prologue, ch, false, ch.Exit, out _), Is.EqualTo(StoryStep.None), "a loss");
            Assert.That(StoryRoute.AfterBattle(Real, Prologue, ch, true, "greenvalley-01", out _), Is.EqualTo(StoryStep.None), "another stage");
            Assert.That(StoryRoute.AfterBattle(Real, Prologue, ch, true, null, out _), Is.EqualTo(StoryStep.None), "no stage");
        }

        [Test]
        public void The_full_game_runs_no_chapter_so_its_results_keep_the_campaign_flow()
        {
            foreach (var stage in Real.CampaignStages())
                Assert.That(StoryRoute.AfterBattle(Real, Real.FullGame, null, true, stage.Id, out _), Is.EqualTo(StoryStep.None), stage.Id);
        }

        [Test]
        public void A_chapter_opens_its_own_stage_and_region_only()
        {
            foreach (var ch in Prologue.Chapters)
            {
                var open = Real.CampaignStages().Where(st => StoryRoute.StageOpen(Real, ch, st.Id)).Select(st => st.Id).ToList();
                Assert.That(open, Is.EqualTo(new[] { ch.Exit }), ch.Id);
                var regions = Real.Campaign.Themes.Where(t => StoryRoute.RegionOpen(ch, t.Id)).Select(t => t.Id).ToList();
                Assert.That(regions, Is.EqualTo(new[] { ch.Region }), ch.Id);
            }
        }

        [Test]
        public void A_chapter_without_a_start_or_exit_opens_its_whole_region()
        {
            var ch = new ChapterDef { Id = "x", Region = "swamp" };
            Assert.That(Storylines.RegionStages(Real, "swamp").All(id => StoryRoute.StageOpen(Real, ch, id)));
            Assert.That(StoryRoute.StageOpen(Real, ch, "greenvalley-04"), Is.False);
        }

        [Test]
        public void Between_chapters_no_campaign_stage_opens_and_a_stage_outside_the_campaign_is_not_refused()
        {
            Assert.That(Real.CampaignStages().Any(st => StoryRoute.StageOpen(Real, null, st.Id)), Is.False);
            Assert.That(StoryRoute.RegionOpen(null, "greenvalley"), Is.False);
            Assert.That(StoryRoute.StageOpen(Real, Prologue.Chapters[0], "a-road-fight"), Is.True, "the chapter's systems decide road fights");
        }

        [Test]
        public void Continue_stays_in_a_chapter_not_yet_won()
        {
            foreach (var ch in Prologue.Chapters)
            {
                Assert.That(StoryRoute.Resume(Real, Prologue, In(ch), out var at), Is.EqualTo(StoryStep.Stay), ch.Id);
                Assert.That(at, Is.SameAs(ch), ch.Id);
            }
        }

        [Test]
        public void Continue_after_closing_the_app_on_a_won_chapters_results_plays_the_next()
        {
            var chapters = Prologue.Chapters;
            for (int i = 0; i < chapters.Count; i++)
            {
                bool last = i == chapters.Count - 1;
                var step = StoryRoute.Resume(Real, Prologue, In(chapters[i], chapters[i].Exit), out var at);
                Assert.That(step, Is.EqualTo(last ? StoryStep.End : StoryStep.Chapter), chapters[i].Id);
                Assert.That(at, Is.SameAs(last ? null : chapters[i + 1]), chapters[i].Id);
            }
        }

        [Test]
        public void Continue_on_a_finished_run_ends_again()
        {
            Assert.That(StoryRoute.Resume(Real, Prologue, In(null), out var at), Is.EqualTo(StoryStep.End));
            Assert.That(at, Is.Null);
        }

        [Test]
        public void A_save_of_another_storyline_or_none_is_left_alone()
        {
            Assert.That(StoryRoute.Resume(Real, Prologue, new SaveData(), out _), Is.EqualTo(StoryStep.None), "no storyline recorded");
            Assert.That(StoryRoute.Resume(Real, Prologue, new SaveData { StorylineId = Real.FullGame.Id }, out _), Is.EqualTo(StoryStep.None), "the full game's");
        }

        /// <summary>GG-T3780: a chapter renamed or cut since the save is not a finished run.</summary>
        [Test]
        public void An_unknown_chapter_plays_the_first_one_not_yet_won()
        {
            var chapters = Prologue.Chapters;
            for (int won = 0; won <= chapters.Count; won++)
            {
                var s = In(null, chapters.Take(won).Select(ch => ch.Exit).ToArray());
                s.ChapterId = "gone";
                bool all = won == chapters.Count;
                Assert.That(StoryRoute.Resume(Real, Prologue, s, out var at), Is.EqualTo(all ? StoryStep.End : StoryStep.Chapter), won + " won");
                Assert.That(at, Is.SameAs(all ? null : chapters[won]), won + " won");
            }
        }

        /// <summary>GG-T3780: why the results offer no Replay on a won chapter: its exit stays cleared, so after a replay
        /// lost the run stands at the next chapter, whose stage the running one can't launch.</summary>
        [Test]
        public void A_won_chapter_replayed_and_lost_would_strand_the_hub_on_the_next_chapters_stage()
        {
            var chapters = Prologue.Chapters;
            for (int i = 0; i < chapters.Count - 1; i++)
            {
                var ch = chapters[i];
                Assert.That(StoryRoute.AfterBattle(Real, Prologue, ch, true, ch.Exit, out _), Is.Not.EqualTo(StoryStep.None), ch.Id + ": the win ends it, so no Replay");
                Assert.That(StoryRoute.AfterBattle(Real, Prologue, ch, false, ch.Exit, out _), Is.EqualTo(StoryStep.None), ch.Id + ": a loss goes to the hub");
                Assert.That(StoryRoute.Resume(Real, Prologue, In(ch, ch.Exit), out var next), Is.EqualTo(StoryStep.Chapter), ch.Id);
                Assert.That(StoryRoute.StageOpen(Real, ch, Storylines.StartStage(Real, next)), Is.False, ch.Id);
            }
        }

        private static int Slot(int shown, SaveData[] saves, out bool ask) =>
            StoryRoute.SlotFor(Prologue, shown, saves, saves.Select(x => x != null).ToArray(), out ask);

        [Test]
        public void A_new_run_asks_only_over_a_run_in_progress()
        {
            var ch = Prologue.Chapters[3];
            Assert.That(Slot(-1, new SaveData[3], out var ask), Is.EqualTo(0));
            Assert.That(ask, Is.False, "no run yet");
            Assert.That(Slot(1, new[] { null, In(ch), null }, out ask), Is.EqualTo(1));
            Assert.That(ask, Is.True, "in chapter 4");
            Assert.That(Slot(1, new[] { null, In(Prologue.Chapters[5], Prologue.Chapters[5].Exit), null }, out ask), Is.EqualTo(1));
            Assert.That(ask, Is.True, "the last chapter won, its ending not yet played");
            Assert.That(Slot(1, new[] { null, In(null), null }, out ask), Is.EqualTo(1));
            Assert.That(ask, Is.False, "a finished run");
        }

        [Test]
        public void A_new_run_never_takes_another_save_unasked()
        {
            var full = new SaveData { StorylineId = Real.FullGame.Id };
            Assert.That(Slot(0, new[] { full, null, full }, out var ask), Is.EqualTo(1), "the free slot");
            Assert.That(ask, Is.False);
            Assert.That(Slot(0, new[] { full, full, In(null) }, out ask), Is.EqualTo(2), "a finished run's slot");
            Assert.That(ask, Is.False);
            Assert.That(Slot(2, new[] { full, In(Prologue.Chapters[0]), full }, out ask), Is.EqualTo(2), "every slot taken");
            Assert.That(ask, Is.True);
            Assert.That(StoryRoute.SlotFor(Prologue, -1, new SaveData[3], new[] { true, true, true }, out ask), Is.EqualTo(0), "none can be read");
            Assert.That(ask, Is.True);
        }

        [Test]
        public void The_hub_counts_chapters_won()
        {
            Assert.That(StoryRoute.ChaptersWon(Real, Prologue, In(Prologue.Chapters[0])), Is.EqualTo(0));
            Assert.That(StoryRoute.ChaptersWon(Real, Prologue, In(Prologue.Chapters[2])), Is.EqualTo(2));
            Assert.That(StoryRoute.ChaptersWon(Real, Prologue, In(Prologue.Chapters[2], Prologue.Chapters[2].Exit)), Is.EqualTo(3));
            Assert.That(StoryRoute.ChaptersWon(Real, Prologue, In(null)), Is.EqualTo(6));
        }

        /// <summary>PRODUCTS.md 3 (Apple 2.2): the Prologue never calls itself a demo, a trial or lite.</summary>
        [Test]
        public void No_player_text_says_demo()
        {
            var word = new System.Text.RegularExpressions.Regex(@"\b(demos?|trial version|lite)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var ui = ProseText.UiIds.Where(id => word.IsMatch(Real.Ui(id) ?? "")).ToList();
            Assert.That(ui, Is.Empty, string.Join(", ", ui));
            var crawls = Prologue.CrawlKeys().Where(k => Real.StoryParagraphs.TryGetValue(k, out var ps) && ps != null && ps.Any(p => word.IsMatch(p ?? ""))).ToList();
            Assert.That(crawls, Is.Empty, string.Join(", ", crawls));
        }
    }
}
