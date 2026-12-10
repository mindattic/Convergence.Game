using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T2752/GG-T2753 (bible §22.11): quests are worked at campaign Stage entries and handed in at camp.
    /// Validation of <see cref="QuestObjective.Stage"/> and ClearStage ids, stage-pinned progress, the camp-only hand-in,
    /// <see cref="Quests.TargetEntries"/>, and the one-clear cap on a pinned objective's Count.</summary>
    public class QuestEntryTests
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

        private static List<string> Problems(ContentDb db, string questId) =>
            ContentLoader.Validate(db).Where(p => p.StartsWith($"quest {questId}:")).ToList();

        private static BattleState Won(ContentDb db, SaveData s, string stageId, string killed, int n)
        {
            var b = BattleEngine.Create(db, BattleFactory.Build(db, s, db.Stage(stageId), 7), new List<BattleEvent>());
            b.Phase = BattlePhase.Victory;
            b.Results.Kills[killed] = n;
            return b;
        }

        [Test]
        public void Validation_rejects_a_stage_that_is_not_a_campaign_Stage_entry()
        {
            var db = Fresh();
            var off = db.Stages.Keys.FirstOrDefault(id => !QuestCatalog.IsStageEntry(db, id) && QuestCatalog.FieldsClass(db.Stages[id], "slime02"))
                      ?? db.Stages.Keys.First(id => !QuestCatalog.IsStageEntry(db, id));
            Assert.That(QuestCatalog.IsStageEntry(db, "greenvalley-02"), Is.True);
            Add(db, "q_clear_off", new QuestObjective { Kind = QuestObjectiveKind.ClearStage, Id = off });
            Add(db, "q_pin_off", new QuestObjective { Kind = QuestObjectiveKind.Defeat, Id = "slime02", Stage = off });
            Add(db, "q_pin_nowhere", new QuestObjective { Kind = QuestObjectiveKind.Defeat, Id = "slime02", Stage = "no_such_stage" });
            Assert.That(Problems(db, "q_clear_off"), Has.Some.Contains($"stage '{off}' is not a Stage entry"));
            Assert.That(Problems(db, "q_pin_off"), Has.Some.Contains($"stage '{off}' is not a Stage entry"));
            Assert.That(Problems(db, "q_pin_nowhere"), Has.Some.Contains("stage 'no_such_stage' is not a Stage entry"));
        }

        [Test]
        public void Validation_rejects_a_pinned_stage_that_never_fields_the_foe()
        {
            var db = Fresh();
            Assert.That(QuestCatalog.FieldsClass(db.Stage("greenvalley-02"), "minotaur02"), Is.False);
            Assert.That(QuestCatalog.Fields(db, db.Stage("greenvalley-02"), "soldier"), Is.False);
            Add(db, "q_pin_class", new QuestObjective { Kind = QuestObjectiveKind.Defeat, Id = "minotaur02", Stage = "greenvalley-02" });
            Add(db, "q_pin_family", new QuestObjective { Kind = QuestObjectiveKind.DefeatFamily, Id = "soldier", Stage = "greenvalley-02" });
            Add(db, "q_pin_ok", new QuestObjective { Kind = QuestObjectiveKind.DefeatFamily, Id = "harpy", Stage = "greenvalley-02", Count = 1 });
            Assert.That(Problems(db, "q_pin_class"), Has.Some.Contains("stage 'greenvalley-02' never fields 'minotaur02'"));
            Assert.That(Problems(db, "q_pin_family"), Has.Some.Contains("stage 'greenvalley-02' never fields 'soldier'"));
            Assert.That(Problems(db, "q_pin_ok").Where(p => p.Contains("never fields") || p.Contains("Stage entry")), Is.Empty);
        }

        [Test]
        public void Validation_rejects_Stage_on_a_kind_other_than_Defeat_or_DefeatFamily()
        {
            var db = Fresh();
            Add(db, "q_pin_bring", new QuestObjective { Kind = QuestObjectiveKind.Bring, Id = db.Items.Keys.First(), Stage = "greenvalley-02" });
            Add(db, "q_pin_clear", new QuestObjective { Kind = QuestObjectiveKind.ClearStage, Id = "greenvalley-02", Stage = "greenvalley-02" });
            Assert.That(Problems(db, "q_pin_bring"), Has.Some.Contains("Stage only fits a Defeat or DefeatFamily objective"));
            Assert.That(Problems(db, "q_pin_clear"), Has.Some.Contains("Stage only fits a Defeat or DefeatFamily objective"));
        }

        [Test]
        public void Validation_rejects_a_pinned_Count_above_what_one_clear_fields()
        {
            var db = Fresh();
            var slimes = new QuestObjective { Kind = QuestObjectiveKind.DefeatFamily, Id = "slime", Stage = "greenvalley-02" };
            int fielded = QuestCatalog.FieldedCount(db, db.Stage("greenvalley-02"), slimes);
            Assert.That(fielded, Is.GreaterThan(0));
            slimes.Count = fielded + 1;
            Add(db, "q_too_many", slimes);
            Add(db, "q_just_enough", new QuestObjective { Kind = QuestObjectiveKind.DefeatFamily, Id = "slime", Stage = "greenvalley-02", Count = fielded });
            Add(db, "q_too_many_class", new QuestObjective { Kind = QuestObjectiveKind.Defeat, Id = "werewolf00", Stage = "greenvalley-02", Count = 2 });
            Assert.That(Problems(db, "q_too_many"), Has.Some.Contains($"is more than the {fielded}"));
            Assert.That(Problems(db, "q_just_enough").Where(p => p.Contains("is more than")), Is.Empty);
            Assert.That(Problems(db, "q_too_many_class"), Has.Some.Contains("Count 2 is more than the 1 'werewolf00'"));
            var real = ContentLoader.Validate(Real).Where(p => p.StartsWith("quest") && p.Contains("is more than")).ToList();
            Assert.That(real, Is.Empty, "every pinned quest in content is done in one clear: " + string.Join("\n", real));
        }

        [Test]
        public void A_pinned_objective_counts_only_in_its_stage_battle()
        {
            var db = Fresh();
            var pinned = Add(db, "q_pinned", new QuestObjective { Kind = QuestObjectiveKind.DefeatFamily, Id = "slime", Stage = "greenvalley-02", Count = 2 });
            var loose = Add(db, "q_loose", new QuestObjective { Kind = QuestObjectiveKind.DefeatFamily, Id = "slime", Count = 9 });
            var s = Progression.NewGame(db, "Quests");
            s.Quests.Active[pinned.Id] = 0;
            s.Quests.Active[loose.Id] = 0;

            Quests.RecordBattle(db, s, Won(db, s, "greenvalley-03", "slime02", 1));
            Assert.That(s.Quests.Active[pinned.Id], Is.EqualTo(0), "another stage's slimes don't count");
            Assert.That(s.Quests.Active[loose.Id], Is.EqualTo(1), "an unpinned objective counts anywhere");

            Quests.RecordBattle(db, s, Won(db, s, "greenvalley-02", "slime02", 1));
            Assert.That(s.Quests.Active[pinned.Id], Is.EqualTo(1));
            Assert.That(s.Quests.Active[loose.Id], Is.EqualTo(2));

            var lost = Won(db, s, "greenvalley-02", "slime01", 1);
            lost.Phase = BattlePhase.Defeat;
            Quests.RecordBattle(db, s, lost);
            Assert.That(s.Quests.Active[pinned.Id], Is.EqualTo(1), "victories only");
        }

        [Test]
        public void Hand_in_waits_for_camp()
        {
            var db = Fresh();
            var q = Add(db, "q_camp", new QuestObjective { Kind = QuestObjectiveKind.Defeat, Id = "werewolf00", Stage = "greenvalley-02", Count = 1 });
            var s = Progression.NewGame(db, "Quests");
            s.Quests.Active[q.Id] = 1;
            Assert.That(Quests.IsReady(db, s, q), Is.True);
            s.Camped = false;
            Assert.That(TravelRules.OnTheRoad(s), Is.True);
            var road = Quests.TurnIn(db, s, q.Id);
            Assert.That(road.Ok, Is.False);
            Assert.That(road.Message, Is.EqualTo("Hand it in at camp"));
            Assert.That(s.Quests.Active.ContainsKey(q.Id), Is.True, "nothing handed in on the road");
            s.Camped = true;
            Assert.That(Quests.TurnIn(db, s, q.Id).Ok, Is.True);
            Assert.That(s.Quests.Done, Does.Contain(q.Id));
        }

        [Test]
        public void TargetEntries_name_the_campaign_Stage_entries_where_an_objective_is_worked()
        {
            var db = Fresh();
            var pinned = new QuestDef { Id = "t1", Objective = new QuestObjective { Kind = QuestObjectiveKind.DefeatFamily, Id = "slime", Stage = "greenvalley-02" } };
            Assert.That(Quests.TargetEntries(db, pinned), Is.EqualTo(new List<(string, string)> { ("greenvalley", "greenvalley-02") }));

            var clear = new QuestDef { Id = "t2", Objective = new QuestObjective { Kind = QuestObjectiveKind.ClearStage, Id = "greenvalley-03" } };
            Assert.That(Quests.TargetEntries(db, clear), Is.EqualTo(new List<(string, string)> { ("greenvalley", "greenvalley-03") }));

            var defeat = new QuestDef { Id = "t3", Objective = new QuestObjective { Kind = QuestObjectiveKind.Defeat, Id = "werewolf00" } };
            var d = Quests.TargetEntries(db, defeat);
            Assert.That(d, Does.Contain(("greenvalley", "greenvalley-02")));
            Assert.That(d.All(t => QuestCatalog.IsStageEntry(db, t.stageId) && QuestCatalog.FieldsClass(db.Stage(t.stageId), "werewolf00")), Is.True);

            var family = new QuestDef { Id = "t4", Objective = new QuestObjective { Kind = QuestObjectiveKind.DefeatFamily, Id = "harpy" } };
            var f = Quests.TargetEntries(db, family);
            Assert.That(f, Does.Contain(("greenvalley", "greenvalley-02")));
            Assert.That(f.All(t => QuestCatalog.IsStageEntry(db, t.stageId) && QuestCatalog.Fields(db, db.Stage(t.stageId), "harpy")), Is.True);

            var bring = new QuestDef { Id = "t5", Objective = new QuestObjective { Kind = QuestObjectiveKind.Bring, Id = "antidote" } };
            Assert.That(Quests.TargetEntries(db, bring), Is.Empty);
        }
    }
}
