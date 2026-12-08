using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>Hero side stories (bible §28.11, GG-T1756): a Meeting dialogue at a hero's node on a region map their faction
    /// roams starts the story; the chain's RewardHero brings them.</summary>
    public class SideStoriesTests
    {
        private static ContentDb Fresh() =>
            ContentLoader.Load(name => { var f = Path.Combine(ContentDir, name + ".json"); return File.Exists(f) ? File.ReadAllText(f) : null; });

        private static QuestDef AddQuest(ContentDb db, string id, string requires, string rewardHero)
        {
            var q = new QuestDef
            {
                Id = id, Name = id, Summary = "x", RewardGold = rewardHero == null ? 1 : 0, RewardHero = rewardHero, Requires = requires,
                Objective = new QuestObjective { Kind = QuestObjectiveKind.Flag, Id = "flag_" + id },
            };
            db.QuestOrder.Add(q);
            db.Quests[q.Id] = q;
            return q;
        }

        private static DialogueDef AddMeeting(ContentDb db, string id, string hero, string region, string node, string quest)
        {
            var d = new DialogueDef
            {
                Id = id,
                Trigger = new DialogueTrigger { Kind = DialogueTriggerKind.Meeting, Id = hero, Region = region, Node = node },
                Speakers = new List<DialogueSpeaker> { new DialogueSpeaker { Id = "them", Class = "$hero" } },
                Start = "hello",
                Nodes = new List<DialogueNode>
                {
                    new DialogueNode { Id = "hello", Speaker = "them", Text = "You noticed me.", Effects = new List<DialogueEffect> { new DialogueEffect { Type = DialogueEffectType.StartQuest, Id = quest } } },
                },
            };
            db.DialogueOrder.Add(d);
            db.Dialogues[d.Id] = d;
            return d;
        }

        /// <summary>A hero of a faction that roams a world.json region, and that region with one of its nodes.</summary>
        private static (string Hero, RegionDef Region, NodeDef Node) Roamer(ContentDb db, SaveData s = null)
        {
            foreach (var r in db.World.Regions)
            {
                var f = db.Factions.FirstOrDefault(x => x.Regions.Contains(r.Id));
                var hero = f?.Heroes.FirstOrDefault(h => s == null || s.Hero(h) == null);
                if (hero != null && r.Nodes.Count > 0) return (hero, r, r.Nodes[0]);
            }
            Assert.Fail("no faction roams a world region");
            return default;
        }

        private static List<string> MeetingProblems(ContentDb db, string id) =>
            ContentLoader.Validate(db).Where(x => x.StartsWith($"dialogue {id}:") && x.Contains("Meeting")).ToList();

        [Test]
        public void Validation_wants_a_faction_region_node_and_a_story_ending_in_the_hero()
        {
            var db = Fresh();
            var (hero, region, node) = Roamer(db);
            var first = AddQuest(db, "ss_first", null, null);
            AddQuest(db, "ss_last", first.Id, hero);
            AddMeeting(db, "ss_good", hero, region.Id, node.Id, first.Id);
            Assert.That(MeetingProblems(db, "ss_good"), Is.Empty);

            AddMeeting(db, "ss_nonode", hero, region.Id, "no-such-node", first.Id);
            Assert.That(MeetingProblems(db, "ss_nonode"), Has.Some.Contains("unknown Meeting node"));

            var away = db.World.Regions.FirstOrDefault(r => r.Nodes.Count > 0 && !(db.FactionOf(hero)?.Regions.Contains(r.Id) ?? false));
            if (away != null)
            {
                AddMeeting(db, "ss_away", hero, away.Id, away.Nodes[0].Id, first.Id);
                Assert.That(MeetingProblems(db, "ss_away"), Has.Some.Contains("faction roams"));
            }

            var lone = AddQuest(db, "ss_lone", null, null);
            AddMeeting(db, "ss_nostory", hero, region.Id, node.Id, lone.Id);
            Assert.That(MeetingProblems(db, "ss_nostory"), Has.Some.Contains("RewardHero"));

            AddMeeting(db, "ss_middle", hero, region.Id, node.Id, "ss_last");
            Assert.That(MeetingProblems(db, "ss_middle"), Has.Some.Contains("first quest"));
        }

        [Test]
        public void The_meeting_waits_at_the_node_until_the_story_starts_and_the_last_quest_brings_the_hero()
        {
            var db = Fresh();
            var s = Progression.NewGame(db, "SideStories");
            var (hero, region, node) = Roamer(db, s);
            var first = AddQuest(db, "ss_first", null, null);
            var last = AddQuest(db, "ss_last", first.Id, hero);
            var meet = AddMeeting(db, "ss_meet", hero, region.Id, node.Id, first.Id);

            Assert.That(SideStories.Meeting(db, s, region.Id, node.Id), Is.SameAs(meet));
            Assert.That(SideStories.Meetings(db, s, region.Id), Does.Contain(meet));
            var other = region.Nodes.FirstOrDefault(n => n != node);
            if (other != null) Assert.That(SideStories.Meeting(db, s, region.Id, other.Id), Is.Null);

            var runner = SideStories.Begin(db, s, meet);
            Assert.That(runner.Hero, Is.EqualTo(hero));
            Assert.That(Quests.Start(db, s, first.Id).Ok, Is.True);
            Assert.That(SideStories.Meeting(db, s, region.Id, node.Id), Is.Null, "taken: the journal carries the story now");

            s.Flags.Add(first.Objective.Id);
            Assert.That(Quests.TurnIn(db, s, first.Id).Ok, Is.True);
            Assert.That(Quests.Start(db, s, last.Id).Ok, Is.True);
            s.Flags.Add(last.Objective.Id);
            Assert.That(Quests.TurnIn(db, s, last.Id).Ok, Is.True);
            Assert.That(s.Hero(hero), Is.Not.Null);
            Assert.That(SideStories.Meetings(db, s, region.Id), Does.Not.Contain(meet));
        }
    }
}
