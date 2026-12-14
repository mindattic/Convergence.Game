using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>The Lantern Road (GG-T345, BIBLE §22.3.2, STORY.md §5): the lantern-lit pilgrim road out of the Tithe Moors
    /// toward the Ember Reach, a campaign chapter built from four landscapes the owner made. Existing units only: oni
    /// road-raiders, moon-changed gorge beasts and the militia on the caravan's trail; an oni with Undying at the top.</summary>
    public class LanternRoadTests
    {
        private static bool OnDisk(string resourceKey) =>
            File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", resourceKey.Replace('/', Path.DirectorySeparatorChar) + ".jpg"))
            || File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", resourceKey.Replace('/', Path.DirectorySeparatorChar) + ".png"));

        private static bool PortraitOnDisk(string id) =>
            File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", "Portraits", id + ".png"));

        /// <summary>Drop tables of the road's foes: the oni, the Wild of the gorges, and the militia/Redline chasing the caravan.</summary>
        /// <summary>GG-T2642 (docs/REGIONS.md 3): oni, harpies, mountain trolls, minotaurs, cyclopes and the sword-school ronin
        /// (steppin razors); the Reddenwood's beasts in its first stages and the fen's frogs, lurkers and shamblers at its foot.</summary>
        private static readonly HashSet<string> RoadFoes = new HashSet<string>
            { "oni", "harpy", "herd", "cyclops", "mountaintroll", "steppinrazor", "wolf", "werewolf00", "bat", "desertflyer", "frog", "lurker", "marshshambler" };

        private static readonly string[] RegionStages =
            { "lanternroad-01", "lanternroad-02", "lanternroad-04", "lanternroad-05", "lanternroad-06", "lanternroad-07", "lanternroad-08", "lanternroad-03", "lanternroad-09", "lanternroad-10" };

        [Test]
        public void The_lantern_road_sits_between_the_reddenwood_and_the_arkgrave_and_validates()
        {
            var db = Real;
            var ids = db.Campaign.Themes.Select(t => t.Id).ToList();
            Assert.That(ids.IndexOf("lanternroad"), Is.EqualTo(ids.IndexOf("bloom") + 1));
            Assert.That(ids.IndexOf("swamp"), Is.EqualTo(ids.IndexOf("lanternroad") + 1));
            var road = db.Campaign.Themes.Single(t => t.Id == "lanternroad");
            Assert.That(road.Name, Is.EqualTo("The Lantern Road"));
            Assert.That(db.FullGame.Chapters.Single(c => c.Region == "lanternroad").Card, Does.StartWith("crawl:chapter/"), "GG-T1480, GG-T2932: a chapter crawl opens the Lantern Road");
            Assert.That(road.MilestoneReward, Is.Not.Null);
            Assert.That(road.Stages, Is.EqualTo(RegionStages), "ten stages, the Oni of the Pass at the climb's peak (8th)");

            var problems = ContentLoader.Validate(db, PortraitOnDisk).Where(p => p.Contains("lanternroad") || p.Contains("masks_off")).ToList();
            Assert.That(problems, Is.Empty, string.Join("\n", problems));

            int last = 0;
            foreach (var id in road.Stages)
            {
                var st = db.Stages[id];
                Assert.That(st.Theme, Is.EqualTo("lanternroad"), id);
                Assert.That(st.LevelOverride, Is.InRange(11, 15), $"{id}: the Lantern Road band (rule 7)");
                Assert.That(st.LevelOverride.Value, Is.GreaterThanOrEqualTo(last), $"{id}: levels never fall");
                last = st.LevelOverride.Value;
                Assert.That(st.Waves, Has.Count.EqualTo(5), id);
                foreach (var e in st.Waves.SelectMany(w => w.Enemies))
                    Assert.That(RoadFoes, Does.Contain(db.Classes[e.Class].DropTable), $"{id}: {e.Class} belongs on the road");
            }
            var classes = road.Stages.SelectMany(id => db.Stages[id].Waves).SelectMany(w => w.Enemies).Select(e => e.Class).ToList();
            Assert.That(classes, Does.Contain("oni00").And.Contain("oni01").And.Contain("oni02"), "the oni road-raiders");
            Assert.That(classes.Any(c => c.StartsWith("steppinrazor")), "the gorge's steppin razors");
            var guardian = db.Stages["lanternroad-10"].Waves.Last().Enemies;
            Assert.That(guardian.Any(e => e.Class == "oni02" && e.RuleBreak == RuleBreak.Undying), "the descent's Guardian: the Oni of the Pass again");
        }

        [Test]
        public void The_mask_on_the_pass_gets_back_up_once()
        {
            var db = Real;
            var finale = db.Stages["lanternroad-03"].Waves.Last();
            var boss = finale.Enemies.Single(e => e.RuleBreak != RuleBreak.None);
            Assert.That(boss.Class, Is.EqualTo("oni02"), "an existing unit, reused as the stage boss");
            Assert.That(boss.RuleBreak, Is.EqualTo(RuleBreak.Undying));
            Assert.That(finale.Enemies.Count(e => e.RuleBreak == RuleBreak.None), Is.GreaterThan(0), "Undying needs raiders beside it to rise");
            var intro = db.DialogueOrder.Single(d => d.Id == "boss_intro_lanternroad");
            Assert.That(intro.Trigger.Kind, Is.EqualTo(DialogueTriggerKind.StageStart));
            Assert.That(intro.Trigger.Id, Is.EqualTo("lanternroad-03"));
            var talk = db.DialogueOrder.Single(d => d.Id == "lanternroad_party_talk");
            Assert.That(talk.Trigger.Kind, Is.EqualTo(DialogueTriggerKind.ThemeStart));
            Assert.That(talk.Trigger.Id, Is.EqualTo("lanternroad"));
            Assert.That(db.QuestOrder.Any(q => q.Theme == "lanternroad"), "a side quest like every main theme");
        }

        [Test]
        public void The_road_shows_its_four_landscapes_and_its_own_board_tile()
        {
            var set = Backdrops.Probe("lantern-road", OnDisk);
            Assert.That(set.Count, Is.EqualTo(4), "lantern-road-00 .. lantern-road-03");
            Assert.That(Backdrops.SetOf(Real, "lanternroad"), Is.EqualTo("lantern-road"));
            Assert.That(Backdrops.Resolve("lanternroad", 5, s => Backdrops.Probe(s, OnDisk), t => Backdrops.SetOf(Real, t)), Is.EqualTo("Backgrounds/lantern-road-01"));
            Assert.That(File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", "Tiles", "lanternroad-00.png")), "the road's board tile");
        }
    }
}
