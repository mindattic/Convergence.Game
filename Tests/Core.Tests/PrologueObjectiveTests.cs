using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2888 (GG-T2882 part 4): the prologue's objective line names the next prologue stop on greenvalley's
    /// road (Objective.RoadKey), so its tap opens the road there; steps played off the road keep a line with no target.</summary>
    public class PrologueObjectiveTests
    {
        private static string Stage(ContentDb c, int n) => "Stage:" + c.Campaign.Prologue[n];
        private static string Beat(string id) => "Cutscene:" + id;

        [Test]
        public void EachRoadStep_NamesItsFirstStopOnGreenvalleysRoad()
        {
            var c = TestKit.Real;
            var s = new SaveData();
            var expected = new (OnboardingStep step, string key)[]
            {
                (OnboardingStep.FirstFight, Stage(c, 0)),
                (OnboardingStep.Road, Stage(c, 1)),
                (OnboardingStep.Bridge, Stage(c, 2)),
                (OnboardingStep.Learn, Beat(RegionRoad.LearnSunderBeat)),
                (OnboardingStep.Rematch, Stage(c, RegionRoad.PrologueRematch)),
                (OnboardingStep.Stone, Beat(RegionRoad.LearnBoltBeat)),
            };
            var road = RegionRoad.Build(c, s, RegionRoad.PrologueRegion);
            foreach (var (step, key) in expected)
            {
                var o = Objectives.Prologue(c, s, step);
                Assert.That(o, Is.Not.Null, step.ToString());
                Assert.That(o.RoadKey, Is.EqualTo(key), step.ToString());
                Assert.That(o.RegionId, Is.EqualTo(RegionRoad.PrologueRegion), step.ToString());
                Assert.That(o.NodeId, Is.Null, step + ": no world-map node");
                Assert.That(road.Dot(o.RoadKey)?.Prologue, Is.True, step + ": the key is a prologue dot on the road");
                Assert.That(string.IsNullOrWhiteSpace(o.Text), Is.False, step.ToString());
            }
        }

        [Test]
        public void BattleSteps_ReadAsTheirStageName_AndAuthoredStepsKeepTheirLine()
        {
            var c = TestKit.Real;
            var s = new SaveData();
            Assert.That(Objectives.Prologue(c, s, OnboardingStep.FirstFight).Text, Is.EqualTo(c.TryStage(c.Campaign.Prologue[0]).Name));
            Assert.That(Objectives.Prologue(c, s, OnboardingStep.Road).Text, Is.EqualTo(c.TryStage(c.Campaign.Prologue[1]).Name));
            Assert.That(Objectives.Prologue(c, s, OnboardingStep.Bridge).Text, Is.EqualTo("Cross the Tithe Bridge"));
            Assert.That(Objectives.Prologue(c, s, OnboardingStep.Learn).Text, Is.EqualTo("Learn Sunder"));
            Assert.That(Objectives.Prologue(c, s, OnboardingStep.Rematch).Text, Is.EqualTo("Face the Collector at the bridge"));
            Assert.That(Objectives.Prologue(c, s, OnboardingStep.Stone).Text, Is.EqualTo("Learn Bolt"));
        }

        [Test]
        public void PassedStops_MoveTheLineToTheStepsNextStop()
        {
            var c = TestKit.Real;
            var s = new SaveData();
            RegionRoad.PassPrologue(s, Stage(c, 2));
            Assert.That(Objectives.Prologue(c, s, OnboardingStep.Bridge).RoadKey, Is.EqualTo(Stage(c, 3)), "skirmish passed: the bridge fight");

            RegionRoad.PassPrologue(s, Beat(RegionRoad.LearnBoltBeat));
            var stone = Objectives.Prologue(c, s, OnboardingStep.Stone);
            Assert.That(stone.RoadKey, Is.EqualTo(Beat(RegionRoad.StoneBeat)));
            Assert.That(stone.Text, Is.EqualTo("Wake the Sleeping Stone"));

            RegionRoad.PassPrologue(s, Beat(RegionRoad.StoneBeat));
            var ward = Objectives.Prologue(c, s, OnboardingStep.Stone);
            Assert.That(ward.RoadKey, Is.EqualTo(Stage(c, RegionRoad.PrologueWard)), "the ward, the road's waystone");
            Assert.That(RegionRoad.Build(c, s, RegionRoad.PrologueRegion).Dot(ward.RoadKey).Waystone, Is.True);

            RegionRoad.PassPrologue(s, Stage(c, RegionRoad.PrologueWard));
            var done = Objectives.Prologue(c, s, OnboardingStep.Stone);
            Assert.That(done.RoadKey, Is.Null, "every stop passed: nothing left to point at");
            Assert.That(done.RegionId, Is.Null);
        }

        [Test]
        public void OffRoadSteps_KeepALine_WithNoPlaceToShow()
        {
            var c = TestKit.Real;
            var s = new SaveData();
            foreach (var step in new[] { OnboardingStep.Wake, OnboardingStep.Crawl, OnboardingStep.Hamlet, OnboardingStep.Shop, OnboardingStep.Equip, OnboardingStep.Withdraw })
            {
                var o = Objectives.Prologue(c, s, step);
                Assert.That(o, Is.Not.Null, step.ToString());
                Assert.That(string.IsNullOrWhiteSpace(o.Text), Is.False, step.ToString());
                Assert.That(new[] { o.RegionId, o.NodeId, o.RoadKey, o.QuestId }.All(x => x == null), Is.True, step + ": no target, no dead map tap");
            }
            Assert.That(Objectives.Prologue(c, s, OnboardingStep.Done), Is.Null);
        }

        [Test]
        public void PrologueStepStops_FollowTheRoadsPrologueOrder()
        {
            var c = TestKit.Real;
            var s = new SaveData();
            var steps = new[] { OnboardingStep.FirstFight, OnboardingStep.Road, OnboardingStep.Bridge, OnboardingStep.Learn, OnboardingStep.Rematch, OnboardingStep.Stone };
            var all = steps.SelectMany(st => RegionRoad.PrologueStepStops(c, s, st)).ToList();
            var road = RegionRoad.Build(c, s, RegionRoad.PrologueRegion);
            Assert.That(all, Is.EqualTo(road.Approach.Dots.Where(d => d.Prologue).Select(d => d.Id).ToList()), "every prologue dot, once, in walking order");
            Assert.That(RegionRoad.PrologueStepStops(c, s, OnboardingStep.Shop), Is.Empty);
        }
    }
}
