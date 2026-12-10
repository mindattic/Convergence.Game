using System.IO;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>Side-story objective kind PayGold (bible §22.11, GG-T1755): progress and hand-in. GG-T2752 dropped the
    /// map-node kinds (Defend, SlayBoss, Treasure, Escort).</summary>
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

        [Test]
        public void PayGold_reads_the_purse_live_and_takes_the_gold_on_hand_in()
        {
            var db = Fresh();
            var q = Add(db, "q_pay", new QuestObjective { Kind = QuestObjectiveKind.PayGold, Count = 300 });
            var s = Progression.NewGame(db, "Quests");
            s.Gold = 100;
            s.Camped = true; // GG-T2752: handed in at camp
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
    }
}
