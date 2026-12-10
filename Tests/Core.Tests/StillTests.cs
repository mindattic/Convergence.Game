using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>The Still (GG-T344, BIBLE §22.3, STORY.md §5): the great tithe-dome at the foot of Halcyon's spire. Its
    /// three stages (still-01..03) are folded into the Hoarfrost (<c>cave</c>) by the 8-region campaign (GG-T2780); the
    /// backdrop lookup that lets a set show more than four landscapes is tested on its six.</summary>
    public class StillTests
    {
        private static bool OnDisk(string resourceKey) =>
            File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", resourceKey.Replace('/', Path.DirectorySeparatorChar) + ".jpg"))
            || File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", resourceKey.Replace('/', Path.DirectorySeparatorChar) + ".png"));

        private static bool PortraitOnDisk(string id) =>
            File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", "Portraits", id + ".png"));

        private static readonly HashSet<string> Concord = new HashSet<string> { "bulwark", "choir", "templar", "undead", "cyberzombie", "cyclops", "ceramicknight", "hag" };

        [Test]
        public void The_still_stages_are_hoarfrost_stages_of_the_concord_and_validate()
        {
            var db = Real;
            var stills = new[] { "still-01", "still-02", "still-03" };
            var cave = db.Campaign.Themes.Single(t => t.Id == "cave");
            Assert.That(cave.Stages, Is.SupersetOf(stills), "folded into the Hoarfrost (GG-T2780)");

            var problems = ContentLoader.Validate(db, PortraitOnDisk).Where(p => p.Contains("still") || p.Contains("hymn_stops")).ToList();
            Assert.That(problems, Is.Empty, string.Join("\n", problems));

            foreach (var id in stills)
            {
                var st = db.Stages[id];
                Assert.That(st.Theme, Is.EqualTo("cave"), id);
                Assert.That(st.Waves, Has.Count.EqualTo(5), id);
                foreach (var e in st.Waves.SelectMany(w => w.Enemies))
                    Assert.That(Concord, Does.Contain(db.Classes[e.Class].DropTable), $"{id}: {e.Class} is the Concord's (or its Hollow)");
            }
        }

        [Test]
        public void The_keeper_of_the_clocks_breaks_the_turn_order_and_tells_the_crew_what_the_tanks_hold()
        {
            var db = Real;
            var finale = db.Stages["still-03"].Waves.Last();
            var boss = finale.Enemies.Single(e => e.RuleBreak != RuleBreak.None);
            Assert.That(boss.Class, Is.EqualTo("chronomancer"), "an existing Concord unit, reused as the stage boss");
            Assert.That(boss.RuleBreak, Is.EqualTo(RuleBreak.TwinTurn));
            var intro = db.DialogueOrder.Single(d => d.Id == "boss_intro_still");
            Assert.That(intro.Trigger.Kind, Is.EqualTo(DialogueTriggerKind.StageStart));
            Assert.That(intro.Trigger.Id, Is.EqualTo("still-03"));
            Assert.That(intro.Nodes.Count, Is.GreaterThan(0), "the boss speaks before the fight"); // its words are lorem until Prose (GG-T387, GG-T411)
            var talk = db.DialogueOrder.Single(d => d.Id == "still_party_talk");
            Assert.That(talk.Trigger.Kind, Is.EqualTo(DialogueTriggerKind.StageStart));
            Assert.That(talk.Trigger.Id, Is.EqualTo("still-01"), "GG-T2780: retriggered on the folded stages' first");
            Assert.That(db.QuestOrder.Any(q => q.Unlock == "still-01"), "the Still still opens a side quest");
        }

        [Test]
        public void A_set_shows_as_many_backgrounds_as_it_has_numbered_from_01()
        {
            BackdropSet Probe(string set) => Backdrops.Probe(set, OnDisk);
            string SetOf(string theme) => Backdrops.SetOf(Real, theme);
            string Resolve(string theme, int i) => Backdrops.Resolve(theme, i, Probe, SetOf);

            var still = Probe("still");
            Assert.That(still.Count, Is.EqualTo(6), "the six landscapes");
            Assert.That(Resolve("still", 0), Is.EqualTo("Backgrounds/still-00"));
            Assert.That(Resolve("still", 4), Is.EqualTo("Backgrounds/still-04"), "no longer wrapped at four");
            Assert.That(Resolve("still", 6), Is.EqualTo("Backgrounds/still-00"));
            Assert.That(Resolve("still", -1), Is.EqualTo("Backgrounds/still-05"));

            // GG-T353 renamed the first five themes' sets after their regions (cave -> anchor-wastes-00..04).
            Assert.That(Resolve("cave", 5), Is.EqualTo("Backgrounds/anchor-wastes-01"), "a four-image set wraps at four");
            Assert.That(Resolve("cave9", 1), Is.EqualTo("Backgrounds/anchor-wastes-01"), "a numbered variant with no art borrows its base theme's");
            Assert.That(Resolve("nowhere", 2), Is.EqualTo("Backgrounds/tithe-moors-02"), "an unknown theme falls to the default theme's set");
            Assert.That(Resolve(null, 0), Is.EqualTo("Backgrounds/tithe-moors-00"));
            Assert.That(OnDisk(Backdrops.Fallback), "the last-resort backdrop exists");
            Assert.That(Backdrops.Resolve("x", 0, _ => default(BackdropSet)), Is.EqualTo(Backdrops.Fallback), "no art at all");

            // A theme's set name maps it onto differently named files.
            var renamed = new HashSet<string> { "Backgrounds/tithe-moors-00", "Backgrounds/tithe-moors-01" };
            Assert.That(Backdrops.Resolve("greenvalley", 3, set => Backdrops.Probe(set, renamed.Contains), t => t == "greenvalley" ? "tithe-moors" : t),
                Is.EqualTo("Backgrounds/tithe-moors-01"));
            Assert.That(Backdrops.Key("still", 9), Is.EqualTo("Backgrounds/still-09"));
            Assert.That(Backdrops.BaseTheme("lanternroad2"), Is.EqualTo("lanternroad"));

            foreach (var theme in Real.Campaign.Themes.Select(t => t.Id).Concat(Real.CampaignStages().Select(s => s.Theme)).Distinct())
                Assert.That(Probe(SetOf(theme)).Count > 0 || Probe(SetOf(Backdrops.BaseTheme(theme))).Count > 0, $"{theme} has art of its own or its base theme's");
            Assert.That(File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", "Tiles", "still-00.png")), "the Still's board tile");
        }
    }
}
