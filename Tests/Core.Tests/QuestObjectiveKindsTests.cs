using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.World;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>Side-story objective kinds (bible §22.11, GG-T1755): PayGold, Defend, SlayBoss, Treasure and Escort —
    /// validation, progress and hand-in.</summary>
    public class QuestObjectiveKindsTests
    {
        private static ContentDb Fresh() =>
            ContentLoader.Load(name => { var f = Path.Combine(ContentDir, name + ".json"); return File.Exists(f) ? File.ReadAllText(f) : null; });

        private static QuestDef Add(ContentDb db, string id, QuestObjective o)
        {
            var q = new QuestDef { Id = id, Name = id, Summary = "x", RewardGold = 1, Objective = o };
            db.QuestOrder.Add(q);
            db.Quests[q.Id] = q;
            return q;
        }

        private static (RegionDef Region, NodeDef Node) NodeOf(ContentDb db, NodeKind kind)
        {
            var r = db.World.Regions.First(x => x.Nodes.Any(n => n.Kind == kind));
            return (r, r.Nodes.First(n => n.Kind == kind));
        }

        private static (RegionDef Region, NodeDef Node) OtherNode(ContentDb db, NodeKind notKind)
        {
            var r = db.World.Regions.First(x => x.Nodes.Any(n => n.Kind != notKind));
            return (r, r.Nodes.First(n => n.Kind != notKind));
        }

        /// <summary>A won battle whose stage reads as the given library battle (its Kind decides Defend and SlayBoss).</summary>
        private static BattleState WonLibrary(ContentDb db, SaveData s, LibraryBattle lib)
        {
            var stage = db.CampaignStages()[0];
            var b = BattleEngine.Create(db, BattleFactory.Build(db, s, stage, 7), new List<BattleEvent>());
            b.Phase = BattlePhase.Victory;
            b.Stage = new StageDef { Id = LibraryBattles.IdPrefix + lib.Id };
            return b;
        }

        private static string BossFamily(ContentDb db, LibraryBattle lib) =>
            lib.Stage.Waves.SelectMany(w => w.Enemies).Select(e => db.TryClass(e.Class)?.DropTable).First(f => f != null);

        [Test]
        public void Validation_checks_each_new_kind_against_the_world_the_library_and_the_roster()
        {
            var db = Fresh();
            var settlement = NodeOf(db, NodeKind.Settlement);
            var other = OtherNode(db, NodeKind.Settlement);
            var boss = db.Battles.First(b => b.Kind == BattleKind.WildBoss);
            var nonBossFamily = db.Classes.Values.Where(c => c.Team == Team.Enemy && c.DropTable != null).Select(c => c.DropTable).Distinct()
                .First(f => !db.Battles.Any(b => b.Kind == BattleKind.WildBoss && QuestCatalog.Fields(db, b.Stage, f)));

            Add(db, "q_ok_pay", new QuestObjective { Kind = QuestObjectiveKind.PayGold, Count = 200 });
            Add(db, "q_ok_defend", new QuestObjective { Kind = QuestObjectiveKind.Defend, Region = settlement.Region.Id, Id = settlement.Node.Id });
            Add(db, "q_ok_boss", new QuestObjective { Kind = QuestObjectiveKind.SlayBoss, Id = BossFamily(db, boss) });
            Add(db, "q_ok_dig", new QuestObjective { Kind = QuestObjectiveKind.Treasure, Region = other.Region.Id, Id = other.Node.Id });
            Add(db, "q_ok_escort", new QuestObjective { Kind = QuestObjectiveKind.Escort, Region = other.Region.Id, Id = other.Node.Id, Hero = "paladin" });

            Add(db, "q_bad_pay", new QuestObjective { Kind = QuestObjectiveKind.PayGold, Count = 0, Id = "gold" });
            Add(db, "q_bad_defend", new QuestObjective { Kind = QuestObjectiveKind.Defend, Region = other.Region.Id, Id = other.Node.Id });
            Add(db, "q_bad_boss", new QuestObjective { Kind = QuestObjectiveKind.SlayBoss, Id = nonBossFamily });
            Add(db, "q_bad_dig", new QuestObjective { Kind = QuestObjectiveKind.Treasure, Region = other.Region.Id, Id = "no_such_node" });
            Add(db, "q_bad_escort", new QuestObjective { Kind = QuestObjectiveKind.Escort, Region = "no_such_region", Id = other.Node.Id });
            Add(db, "q_bad_region", new QuestObjective { Kind = QuestObjectiveKind.Flag, Id = "f", Region = other.Region.Id });

            var p = ContentLoader.Validate(db);
            foreach (var ok in new[] { "q_ok_pay", "q_ok_defend", "q_ok_boss", "q_ok_dig", "q_ok_escort" })
                Assert.That(p.Where(x => x.StartsWith($"quest {ok}:") && !x.Contains("no dialogue offers it")), Is.Empty, ok);
            List<string> Of(string id) => p.Where(x => x.StartsWith($"quest {id}:")).ToList();
            Assert.That(Of("q_bad_pay"), Has.Some.Contains("Count must be positive"));
            Assert.That(Of("q_bad_pay"), Has.Some.Contains("PayGold names its amount in Count"));
            Assert.That(Of("q_bad_defend"), Has.Some.Contains("Defend needs a Settlement node"));
            Assert.That(Of("q_bad_boss"), Has.Some.Contains("no Wild boss battle fields"));
            Assert.That(Of("q_bad_dig"), Has.Some.Contains("unknown node 'no_such_node'"));
            Assert.That(Of("q_bad_escort"), Has.Some.Contains("Escort needs the guest hero in Hero"));
            Assert.That(Of("q_bad_escort"), Has.Some.Contains("unknown node"));
            Assert.That(Of("q_bad_region"), Has.Some.Contains("Region only fits a Defend, Treasure or Escort objective"));
        }

        [Test]
        public void PayGold_reads_the_purse_live_and_takes_the_gold_on_hand_in()
        {
            var db = Fresh();
            var q = Add(db, "q_pay", new QuestObjective { Kind = QuestObjectiveKind.PayGold, Count = 300 });
            var s = Progression.NewGame(db, "Quests");
            s.Gold = 100;
            Assert.That(Quests.Start(db, s, q.Id).Ok, Is.True);
            Assert.That(Quests.Progress(s, q), Is.EqualTo(100));
            Assert.That(Quests.IsReady(db, s, q), Is.False);
            Assert.That(Quests.TurnIn(db, s, q.Id).Ok, Is.False, "not enough gold yet");
            s.Gold = 450;
            Assert.That(Quests.IsReady(db, s, q), Is.True);
            Assert.That(Quests.TurnIn(db, s, q.Id).Ok, Is.True);
            Assert.That(s.Gold, Is.EqualTo(450 - 300 + q.RewardGold), "the asked gold is paid, then the reward");
            Assert.That(Quests.Describe(db, q), Is.EqualTo("Pay 300g"));
        }

        [Test]
        public void Defend_counts_a_won_Defend_battle_only_at_its_settlement()
        {
            var db = Fresh();
            var at = NodeOf(db, NodeKind.Settlement);
            var q = Add(db, "q_defend", new QuestObjective { Kind = QuestObjectiveKind.Defend, Region = at.Region.Id, Id = at.Node.Id });
            var s = Progression.NewGame(db, "Quests");
            Quests.Start(db, s, q.Id);
            var defend = db.Battles.First(b => b.Kind == BattleKind.Defend);
            var ambush = db.Battles.First(b => b.Kind == BattleKind.Ambush);

            s.World.RegionId = at.Region.Id;
            s.World.NodeId = "elsewhere";
            Quests.RecordBattle(db, s, WonLibrary(db, s, defend));
            Assert.That(Quests.IsReady(db, s, q), Is.False, "a Defend battle somewhere else");

            s.World.NodeId = at.Node.Id;
            Quests.RecordBattle(db, s, WonLibrary(db, s, ambush));
            Assert.That(Quests.IsReady(db, s, q), Is.False, "an ambush at the settlement");

            var lost = WonLibrary(db, s, defend);
            lost.Phase = BattlePhase.Defeat;
            Quests.RecordBattle(db, s, lost);
            Assert.That(Quests.IsReady(db, s, q), Is.False, "a lost defence");

            var notes = Quests.RecordBattle(db, s, WonLibrary(db, s, defend));
            Assert.That(Quests.IsReady(db, s, q), Is.True);
            Assert.That(notes, Has.Some.Contains("ready to hand in"));
        }

        [Test]
        public void SlayBoss_needs_a_won_Wild_boss_battle_that_felled_the_family()
        {
            var db = Fresh();
            var lib = db.Battles.First(b => b.Kind == BattleKind.WildBoss);
            var family = BossFamily(db, lib);
            var kin = QuestCatalog.FamilyClasses(db, family)[0].Id;
            var q = Add(db, "q_boss", new QuestObjective { Kind = QuestObjectiveKind.SlayBoss, Id = family });
            var s = Progression.NewGame(db, "Quests");
            Quests.Start(db, s, q.Id);

            var hunt = WonLibrary(db, s, db.Battles.First(b => b.Kind == BattleKind.Hunt));
            hunt.Results.Kills[kin] = 3;
            Quests.RecordBattle(db, s, hunt);
            Assert.That(Quests.IsReady(db, s, q), Is.False, "the family felled outside a Wild boss battle");

            var empty = WonLibrary(db, s, lib);
            empty.Results.Kills.Clear();
            Quests.RecordBattle(db, s, empty);
            Assert.That(Quests.IsReady(db, s, q), Is.False, "nobody of the family fell");

            var won = WonLibrary(db, s, lib);
            won.Results.Kills[kin] = 1;
            Quests.RecordBattle(db, s, won);
            Assert.That(Quests.IsReady(db, s, q), Is.True);
            Assert.That(Quests.Goal(q), Is.EqualTo(1));
        }

        [Test]
        public void Treasure_is_found_by_digging_at_its_node()
        {
            var db = Fresh();
            var at = OtherNode(db, NodeKind.Settlement);
            var q = Add(db, "q_dig", new QuestObjective { Kind = QuestObjectiveKind.Treasure, Region = at.Region.Id, Id = at.Node.Id });
            var s = Progression.NewGame(db, "Quests");
            Assert.That(Quests.RecordDig(db, s, at.Region.Id, at.Node.Id), Is.Empty, "not under way yet");
            Quests.Start(db, s, q.Id);
            Assert.That(Quests.RecordDig(db, s, at.Region.Id, "elsewhere"), Is.Empty);
            Assert.That(Quests.RecordArrival(db, s, at.Region.Id, at.Node.Id), Is.Empty, "arriving is not digging");
            Assert.That(Quests.RecordDig(db, s, at.Region.Id, at.Node.Id), Has.Count.EqualTo(1));
            Assert.That(Quests.IsReady(db, s, q), Is.True);
            Assert.That(Quests.RecordDig(db, s, at.Region.Id, at.Node.Id), Is.Empty, "found once");
            Assert.That(Quests.Describe(db, q), Is.EqualTo($"Dig at {at.Node.Name ?? at.Node.Id}"));
        }

        [Test]
        public void Escort_is_delivered_on_arrival_while_the_guest_is_still_with_you()
        {
            var db = Fresh();
            var at = OtherNode(db, NodeKind.Settlement);
            var q = Add(db, "q_escort", new QuestObjective { Kind = QuestObjectiveKind.Escort, Region = at.Region.Id, Id = at.Node.Id, Hero = "paladin" });
            var s = Progression.NewGame(db, "Quests");
            Quests.Start(db, s, q.Id);

            s.LostGuests.Add("paladin");
            Assert.That(Quests.RecordArrival(db, s, at.Region.Id, at.Node.Id), Is.Empty, "the guest was lost on the way");
            s.LostGuests.Remove("paladin");
            Assert.That(Quests.RecordDig(db, s, at.Region.Id, at.Node.Id), Is.Empty, "digging is not arriving");
            Assert.That(Quests.RecordArrival(db, s, "no_such_region", at.Node.Id), Is.Empty);
            Assert.That(Quests.RecordArrival(db, s, at.Region.Id, at.Node.Id), Has.Count.EqualTo(1));
            Assert.That(Quests.IsReady(db, s, q), Is.True);
            Assert.That(Quests.Describe(db, q), Does.StartWith("Escort "));
        }
    }
}
