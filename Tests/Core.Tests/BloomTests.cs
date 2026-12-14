using System.IO;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>The Reddenwood (GG-T347, BIBLE §22.3.4, STORY.md §5): the campaign's second region
    /// (docs/REGIONS.md), from the owner's eight red-blossom-over-white-ruins landscapes. Where the Hierarch's stolen aether came
    /// down, the Reddenwood grows over broken Concord stone; Redline harvest it, the last Red Seal wardens and the Bulwark burn
    /// it, and moss golems and moon-changed Wild guard it.</summary>
    public class BloomTests
    {
        /// <summary>The hand-crafted Reddenwood stages the roster checks cover.</summary>
        private static readonly string[] Stages = { "bloom-01", "bloom-02", "bloom-03" };

        /// <summary>The region's campaign order: the warden's stage (bloom-03) sits after bloom-07.</summary>
        private static readonly string[] RegionStages =
            { "bloom-01", "bloom-02", "bloom-04", "bloom-05", "bloom-06", "bloom-07", "bloom-03", "bloom-08", "bloom-09", "bloom-10" };

        private static bool OnDisk(string resourceKey) =>
            File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", resourceKey.Replace('/', Path.DirectorySeparatorChar) + ".jpg"))
            || File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", resourceKey.Replace('/', Path.DirectorySeparatorChar) + ".png"));

        private static bool PortraitOnDisk(string id) =>
            File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", "Portraits", id + ".png"));

        /// <summary>GG-T2649 (docs/REGIONS.md 2): tree golems, werewolves, flying monkeys, phantoms and the Rooted Templars,
        /// with the moors' wolves and goblins still about in its first stages.</summary>
        private static bool BloomFoe(string cls) =>
            cls.StartsWith("templar") || cls.StartsWith("treegolem") || cls.StartsWith("werewolf") || cls.StartsWith("phantom")
            || cls.StartsWith("flyingmonkey") || cls.StartsWith("wolf") || cls.StartsWith("goblinthug");

        [Test]
        public void The_reddenwood_is_the_second_region_ten_stages_long_and_validates()
        {
            var db = Real;
            var ids = db.Campaign.Themes.Select(t => t.Id).ToList();
            Assert.That(ids.IndexOf("bloom"), Is.EqualTo(1), "the second region of docs/REGIONS.md");
            Assert.That(ids[0], Is.EqualTo("greenvalley"), "right after the green valley");

            var bloom = db.Campaign.Themes.Single(t => t.Id == "bloom");
            Assert.That(bloom.Name, Is.EqualTo("The Reddenwood"));
            Assert.That(bloom.Backgrounds, Is.EqualTo("bloom"));
            Assert.That(bloom.MilestoneReward, Is.EqualTo("chest_gilded"));
            Assert.That(bloom.Stages, Is.EqualTo(RegionStages), "ten stages, the red seal's warden (bloom-03) after bloom-07");
            Assert.That(Storylines.ChapterCrawlStage(db, "ch01"), Is.EqualTo("bloom-10"), "the chapter crawl follows the region's last stage");

            foreach (var id in RegionStages)
            {
                var st = db.Stages[id];
                Assert.That(st.Theme, Is.EqualTo("bloom"), id);
                Assert.That(st.Waves, Has.Count.EqualTo(5), id);
                Assert.That(st.Waves.SelectMany(w => w.Enemies).All(e => e.RuleBreak == RuleBreak.None), $"{id}: rule-breakers are main finales only");
            }

            var problems = ContentLoader.Validate(db, PortraitOnDisk).Where(p => p.Contains("bloom")).ToList();
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void Its_first_stages_are_its_own_foes_and_bloom_03_ends_on_the_rooted_templar()
        {
            var db = Real;
            foreach (var id in Stages)
            {
                var st = db.Stages[id];
                Assert.That(st.Theme, Is.EqualTo("bloom"), id);
                Assert.That(st.Waves, Has.Count.EqualTo(5), id);
                Assert.That(st.Blocks, Is.Not.Empty, $"{id}: broken white stone as blocks");
                foreach (var e in st.Waves.SelectMany(w => w.Enemies))
                {
                    Assert.That(BloomFoe(e.Class), $"{id}: {e.Class} belongs in the Reddenwood");
                    Assert.That(e.RuleBreak, Is.EqualTo(RuleBreak.None), $"{id}: rule-breakers are main finales only");
                }
            }
            var classes = Stages.SelectMany(id => db.Stages[id].Waves).SelectMany(w => w.Enemies).Select(e => e.Class).ToList();
            foreach (var family in new[] { "templar", "treegolem", "werewolf", "phantom" })
                Assert.That(classes.Any(c => c.StartsWith(family)), $"the {family} family fights here");

            var finale = db.Stages["bloom-03"].Waves.Last().Enemies.Select(e => e.Class).ToList();
            Assert.That(finale[0], Is.EqualTo("templar05"), "the mid-region boss: the Rooted Templar");
            Assert.That(finale.Skip(1).All(BloomFoe), "with his order and the forest beside him");

            var talk = db.DialogueOrder.Single(d => d.Id == "bloom_party_talk");
            Assert.That((talk.Trigger.Kind, talk.Trigger.Id), Is.EqualTo((DialogueTriggerKind.ThemeStart, "bloom")));
        }

        [Test]
        public void The_bloom_shows_its_eight_landscapes_and_its_own_board_tile()
        {
            var set = Backdrops.Probe("bloom", OnDisk);
            Assert.That(set.Count, Is.EqualTo(8), "bloom-00 .. bloom-07");
            Assert.That(Backdrops.Resolve("bloom", 9, s => Backdrops.Probe(s, OnDisk), t => Backdrops.SetOf(Real, t)), Is.EqualTo("Backgrounds/bloom-01"));
            Assert.That(File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", "Tiles", "bloom-00.png")), "the Reddenwood's board tile");
        }
    }
}
