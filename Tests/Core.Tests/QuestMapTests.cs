using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>Quests on the region map (bible §22.11, §28.3; GG-T2055, GG-T2452): the giver node, the target nodes, the
    /// marks a save shows, where "Show on map" goes and hand-in at the giver's node.</summary>
    public class QuestMapTests
    {
        private const string Moors = "greenvalley";
        private const string Tithe = "tithe";

        private static SaveData NewSave() => Progression.NewGame(Real, "QuestMap");

        private static QuestDef Slimes => Real.TryQuest("q_moor_slimes");

        /// <summary>A save with the quest's unlock stage cleared, so it is on offer.</summary>
        private static SaveData Offered(QuestDef q)
        {
            var s = NewSave();
            if (q.Unlock != null) s.ClearedStages.Add(q.Unlock);
            return s;
        }

        private static void Finish(SaveData s, QuestDef q) => s.Quests.Active[q.Id] = Quests.Goal(q);

        private static void Stand(SaveData s, string region, string node) { s.World.RegionId = region; s.World.NodeId = node; }

        [Test]
        public void The_moors_innkeeper_chain_names_a_giver_node_that_is_on_the_map()
        {
            foreach (var id in new[] { "q_moor_slimes", "q_moor_harpies", "q_moor_werewolf" })
            {
                var q = Real.TryQuest(id);
                Assert.That(q, Is.Not.Null, id);
                Assert.That(q.GiverRegion, Is.EqualTo(Moors), id);
                Assert.That(q.GiverNode, Is.EqualTo(Tithe), id);
                Assert.That(Quests.HasGiverNode(Real, q), Is.True, id);
                Assert.That(Quests.GiverPlace(Real, q), Is.EqualTo(Real.Node(Moors, Tithe).Name), id);
            }
            var placeless = Real.QuestOrder.First(q => q.GiverNode == null);
            Assert.That(Quests.HasGiverNode(Real, placeless), Is.False);
            Assert.That(Quests.GiverPlace(Real, placeless), Is.Null);
        }

        [Test]
        public void Validation_rejects_a_giver_node_that_is_not_on_the_map()
        {
            var db = ContentLoader.Load(name => { var f = Path.Combine(ContentDir, name + ".json"); return File.Exists(f) ? File.ReadAllText(f) : null; });
            var clean = new List<string>();
            QuestCatalog.Validate(db, clean);
            Assert.That(clean.Where(x => x.Contains("giver node")), Is.Empty);

            db.TryQuest("q_moor_slimes").GiverNode = "no-such-node";
            var p = new List<string>();
            QuestCatalog.Validate(db, p);
            Assert.That(p, Has.Some.Contains("unknown giver node 'no-such-node'"));
        }

        [Test]
        public void Target_nodes_are_the_stage_nodes_that_field_the_family_or_the_foe_or_hold_the_stage()
        {
            var region = Real.Region(Moors);

            // DefeatFamily: every stage node of the region whose stage fields a slime, in node order.
            var slimeNodes = Quests.TargetNodes(Real, Slimes, Moors);
            var expected = region.Nodes.Where(n => !string.IsNullOrEmpty(n.StageId) && QuestCatalog.Fields(Real, Real.TryStage(n.StageId), "slime")).Select(n => n.Id).ToList();
            Assert.That(expected, Is.Not.Empty, "the moors field slimes");
            Assert.That(slimeNodes, Is.EqualTo(expected));

            // Defeat: the nodes whose stage has the foe in a wave.
            var wolf = Real.TryQuest("q_moor_werewolf");
            var wolfNodes = Quests.TargetNodes(Real, wolf, Moors);
            Assert.That(wolfNodes, Is.Not.Empty);
            foreach (var id in wolfNodes)
                Assert.That(Real.Stage(region.TryNode(id).StageId).Waves.Any(w => w.Enemies.Any(e => e.Class == wolf.Objective.Id)), Is.True, id);

            // ClearStage: the one node holding the stage.
            var light = Real.TryQuest("q_travel_light");
            var lightNodes = Quests.TargetNodes(Real, light, Moors);
            Assert.That(lightNodes, Is.EqualTo(region.Nodes.Where(n => n.StageId == light.Objective.Id).Select(n => n.Id).ToList()));
            Assert.That(lightNodes.Count, Is.EqualTo(1));

            // No place: a Bring quest, an unknown region, no region.
            var bring = Real.QuestOrder.First(q => q.Objective.Kind == QuestObjectiveKind.Bring);
            Assert.That(Quests.TargetNodes(Real, bring, Moors), Is.Empty);
            Assert.That(Quests.TargetNodes(Real, Slimes, "no-such-region"), Is.Empty);
            Assert.That(Quests.TargetNodes(Real, Slimes, null), Is.Empty);
        }

        [Test]
        public void Map_marks_follow_the_quest_from_giver_to_targets_to_turn_in()
        {
            var q = Slimes;
            var s = NewSave();
            Assert.That(Quests.MapMarks(Real, s, Moors).Where(m => m.quest == q), Is.Empty, "locked: no mark");

            s = Offered(q);
            var offered = Quests.MapMarks(Real, s, Moors).Where(m => m.quest == q).ToList();
            Assert.That(offered.Count, Is.EqualTo(1));
            Assert.That(offered[0].node, Is.EqualTo(Tithe));
            Assert.That(offered[0].mark, Is.EqualTo(QuestMark.Giver));

            Assert.That(Quests.Start(Real, s, q.Id).Ok, Is.True);
            var active = Quests.MapMarks(Real, s, Moors).Where(m => m.quest == q).ToList();
            Assert.That(active.Select(m => m.node).ToList(), Is.EqualTo(Quests.TargetNodes(Real, q, Moors)));
            Assert.That(active.All(m => m.mark == QuestMark.Target), Is.True);

            Finish(s, q);
            var ready = Quests.MapMarks(Real, s, Moors).Where(m => m.quest == q).ToList();
            Assert.That(ready.Count, Is.EqualTo(1));
            Assert.That(ready[0].node, Is.EqualTo(Tithe));
            Assert.That(ready[0].mark, Is.EqualTo(QuestMark.TurnIn));

            Stand(s, Moors, Tithe);
            Assert.That(Quests.TurnIn(Real, s, q.Id).Ok, Is.True);
            Assert.That(Quests.MapMarks(Real, s, Moors).Where(m => m.quest == q), Is.Empty, "done: no mark");
        }

        [Test]
        public void Map_marks_stay_on_their_own_region_and_need_a_save()
        {
            var q = Slimes;
            var s = Offered(q);
            var other = Real.World.Regions.First(r => r.Id != Moors);
            Assert.That(Quests.MapMarks(Real, s, other.Id).Where(m => m.quest == q), Is.Empty, "the giver is not on another region's map");
            Assert.That(Quests.MapMarks(Real, s, null), Is.Empty);
            Assert.That(Quests.MapMarks(Real, null, Moors), Is.Empty);
            Assert.That(Quests.MapMarks(null, s, Moors), Is.Empty);
        }

        [Test]
        public void Show_on_map_goes_to_the_giver_then_to_the_first_target_and_nowhere_for_a_quest_with_no_place()
        {
            var q = Slimes;
            var s = Offered(q);
            Assert.That(Quests.MapSpot(Real, s, q), Is.EqualTo((Moors, Tithe)), "on offer: the giver");

            Quests.Start(Real, s, q.Id);
            Stand(s, Moors, Tithe);
            Assert.That(Quests.MapSpot(Real, s, q), Is.EqualTo((Moors, Quests.TargetNodes(Real, q, Moors)[0])), "under way: the first target");

            Finish(s, q);
            Assert.That(Quests.MapSpot(Real, s, q), Is.EqualTo((Moors, Tithe)), "ready: back to the giver");
            Assert.That(Quests.MapSpot(Real, null, q), Is.EqualTo((Moors, Tithe)), "no save: the giver");

            var bring = Real.QuestOrder.First(x => x.Objective.Kind == QuestObjectiveKind.Bring && x.GiverNode == null);
            var t = Offered(bring);
            Quests.Start(Real, t, bring.Id);
            Assert.That(Quests.MapSpot(Real, t, bring), Is.Null);
            Assert.That(Quests.MapSpot(Real, s, null), Is.Null);
        }

        [Test]
        public void A_quest_with_a_giver_node_is_handed_in_only_there()
        {
            var q = Slimes;
            var s = Offered(q);
            Quests.Start(Real, s, q.Id);
            Finish(s, q);

            Stand(s, Moors, "moors-1");
            Assert.That(Quests.AtGiver(Real, s, q), Is.False);
            int gold = s.Gold;
            var away = Quests.TurnIn(Real, s, q.Id);
            Assert.That(away.Ok, Is.False);
            Assert.That(away.Message, Does.Contain(Quests.GiverPlace(Real, q)));
            Assert.That(s.Gold, Is.EqualTo(gold), "nothing is paid away from the giver");
            Assert.That(Quests.State(Real, s, q), Is.EqualTo(QuestState.Ready));

            Stand(s, "GreenValley", "TITHE"); // ids compare without case
            Assert.That(Quests.AtGiver(Real, s, q), Is.True);
            Assert.That(Quests.TurnIn(Real, s, q.Id).Ok, Is.True);
            Assert.That(s.Gold, Is.EqualTo(gold + q.RewardGold));
            Assert.That(Quests.State(Real, s, q), Is.EqualTo(QuestState.Done));
        }

        [Test]
        public void A_quest_with_no_giver_node_or_a_save_off_the_overworld_is_handed_in_anywhere()
        {
            var q = Slimes;
            var s = Offered(q);
            Stand(s, null, null);
            Assert.That(Quests.AtGiver(Real, s, q), Is.True, "not on the overworld yet");

            var placeless = Real.QuestOrder.First(x => x.GiverNode == null);
            Stand(s, Moors, "moors-1");
            Assert.That(Quests.AtGiver(Real, s, placeless), Is.True, "a companion or Camp NPC has no node");
        }
    }
}
