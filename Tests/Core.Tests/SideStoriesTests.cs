using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>Hero side stories (bible §28.11, GG-T1756): a Meeting dialogue on the road of a region a hero's faction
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

        private static DialogueDef AddMeeting(ContentDb db, string id, string hero, string region, string quest)
        {
            var d = new DialogueDef
            {
                Id = id,
                Trigger = new DialogueTrigger { Kind = DialogueTriggerKind.Meeting, Id = hero, Region = region },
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

        /// <summary>A hero of a faction that roams a campaign region, and that region.</summary>
        private static (string Hero, ThemeDef Region) Roamer(ContentDb db, SaveData s = null)
        {
            foreach (var r in db.Campaign.Themes)
            {
                var f = db.Factions.FirstOrDefault(x => x.Regions.Contains(r.Id));
                var hero = f?.Heroes.FirstOrDefault(h => s == null || s.Hero(h) == null);
                if (hero != null) return (hero, r);
            }
            Assert.Fail("no faction roams a campaign region");
            return default;
        }

        private static List<string> MeetingProblems(ContentDb db, string id) =>
            ContentLoader.Validate(db).Where(x => x.StartsWith($"dialogue {id}:") && x.Contains("Meeting")).ToList();

        [Test]
        public void Validation_wants_a_faction_region_and_a_story_ending_in_the_hero()
        {
            var db = Fresh();
            var (hero, region) = Roamer(db);
            var first = AddQuest(db, "ss_first", null, null);
            AddQuest(db, "ss_last", first.Id, hero);
            AddMeeting(db, "ss_good", hero, region.Id, first.Id);
            Assert.That(MeetingProblems(db, "ss_good"), Is.Empty);

            AddMeeting(db, "ss_noregion", hero, "no-such-region", first.Id);
            Assert.That(MeetingProblems(db, "ss_noregion"), Has.Some.Contains("unknown Meeting region"));

            var away = db.Campaign.Themes.FirstOrDefault(r => !(db.FactionOf(hero)?.Regions.Contains(r.Id) ?? false));
            if (away != null)
            {
                AddMeeting(db, "ss_away", hero, away.Id, first.Id);
                Assert.That(MeetingProblems(db, "ss_away"), Has.Some.Contains("faction roams"));
            }

            var lone = AddQuest(db, "ss_lone", null, null);
            AddMeeting(db, "ss_nostory", hero, region.Id, lone.Id);
            Assert.That(MeetingProblems(db, "ss_nostory"), Has.Some.Contains("RewardHero"));

            AddMeeting(db, "ss_middle", hero, region.Id, "ss_last");
            Assert.That(MeetingProblems(db, "ss_middle"), Has.Some.Contains("first quest"));
        }

        [Test]
        public void The_meeting_waits_on_the_road_until_the_story_starts_and_the_last_quest_brings_the_hero()
        {
            var db = Fresh();
            var s = Progression.NewGame(db, "SideStories");
            var (hero, region) = Roamer(db, s);
            var first = AddQuest(db, "ss_first", null, null);
            var last = AddQuest(db, "ss_last", first.Id, hero);
            var meet = AddMeeting(db, "ss_meet", hero, region.Id, first.Id);

            Assert.That(SideStories.Meetings(db, s, region.Id), Does.Contain(meet));

            var runner = SideStories.Begin(db, s, meet);
            Assert.That(runner.Hero, Is.EqualTo(hero));
            Assert.That(Quests.State(db, s, first), Is.EqualTo(QuestState.Active), "the meeting's opening line starts the first quest");
            Assert.That(SideStories.Meetings(db, s, region.Id), Does.Not.Contain(meet), "taken: the journal carries the story now");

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
