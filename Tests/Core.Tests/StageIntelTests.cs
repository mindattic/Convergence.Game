using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T3236, GG-T3273: the stage card names armored and agile foes only once met or lost to.</summary>
    public class StageIntelTests
    {
        private static StageDef Fielding(System.Func<ClassDef, bool> foe) =>
            TestKit.Real.CampaignStages().First(st => ElementCounters.Foes(TestKit.Real, st).Any(foe));

        [Test]
        public void An_unknown_stage_says_nothing()
        {
            var st = Fielding(d => d.Plates.Count > 0);
            Assert.That(StageIntel.Armored(TestKit.Real, new SaveData(), st), Is.Null);
            Assert.That(StageIntel.Agile(TestKit.Real, new SaveData(), Fielding(d => d.HasTag(ClassDef.AgileTag))), Is.Null);
        }

        [Test]
        public void A_met_foe_is_named_with_its_walls()
        {
            var st = Fielding(d => d.Id == "templar00" || d.Id == "soldier00");
            var s = new SaveData();
            s.Bestiary["templar00"] = new BestiaryEntry { Seen = true };
            s.Bestiary["soldier00"] = new BestiaryEntry { Seen = true };
            Assert.That(StageIntel.Armored(TestKit.Real, s, st), Does.Contain("(front "));
        }

        [Test]
        public void A_lost_stage_names_every_agile_foe_and_a_cleared_one_only_those_met()
        {
            var st = Fielding(d => d.HasTag(ClassDef.AgileTag));
            var s = new SaveData();
            s.StageAttempts[st.Id] = 1;
            Assert.That(StageIntel.Agile(TestKit.Real, s, st), Is.Not.Null);
            s.ClearedStages.Add(st.Id);
            Assert.That(StageIntel.Agile(TestKit.Real, s, st), Is.Null);
        }

        [Test]
        public void A_foe_card_keeps_its_weakness_back_until_it_is_known()
        {
            var frog = TestKit.Real.Class("frog00");
            Assert.That(BestiaryKnowledge.CardText(frog, true), Is.EqualTo(frog.Card));
            var met = BestiaryKnowledge.CardText(frog, false);
            Assert.That(met, Does.Not.Contain("Lightning"));
            Assert.That(met, Is.Not.Empty);
        }
    }
}
