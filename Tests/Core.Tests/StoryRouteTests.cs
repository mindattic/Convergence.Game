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
        public void A_save_of_another_storyline_or_an_unknown_chapter_is_left_alone()
        {
            Assert.That(StoryRoute.Resume(Real, Prologue, new SaveData(), out _), Is.EqualTo(StoryStep.None), "no storyline recorded");
            Assert.That(StoryRoute.Resume(Real, Prologue, new SaveData { StorylineId = Real.FullGame.Id }, out _), Is.EqualTo(StoryStep.None), "the full game's");
            Assert.That(StoryRoute.Resume(Real, Prologue, new SaveData { StorylineId = Prologue.Id, ChapterId = "gone" }, out _), Is.EqualTo(StoryStep.None), "unknown chapter");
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
