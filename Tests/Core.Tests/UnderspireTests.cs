using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>The Street markets (GG-T349, BIBLE §22.3.4, STORY.md §5): the owner's nine neon underspire night-market
    /// landscapes once backed the Underspire; its two stages, cityruins-04/05, are folded into Halcyon (<c>cityruins</c>) by
    /// the 8-region campaign (GG-T2780) and stay the Street's home turf: Redline, the Murder, the Herd, the Chromed Hollow and the Choir, everyone who wants
    /// the spire now the Hierarch is gone.</summary>
    public class UnderspireTests
    {
        /// <summary>The Street (Redline, the Murder, the Herd), the Concord's Chromed Hollow and the Choir.</summary>
        private static bool UnderspireFoe(string cls) =>
            cls.StartsWith("ganger") || cls.StartsWith("harpy") || cls.StartsWith("minotaur") || cls.StartsWith("cyberzombie") || cls.StartsWith("cultist")
            || UnderspireMonsters.Contains(cls); // GG-T361

        private static readonly string[] UnderspireMonsters = { "spireburrower", "pitlurker", "spireshover" };

        [Test]
        public void Its_stages_are_the_street_the_hollow_and_the_choir()
        {
            var db = Real;
            var all = new[] { "cityruins-04", "cityruins-05" }.SelectMany(id => db.Stages[id].Waves).SelectMany(w => w.Enemies).Select(e => e.Class).ToList();
            // The regions' levels are composed by GG-T2645's curves; the Underspire climbs from the street to the Choir.
            Assert.That(db.Stages["cityruins-05"].LevelOverride, Is.GreaterThanOrEqualTo(db.Stages["cityruins-04"].LevelOverride));
            var ids = new[] { "cityruins-04", "cityruins-05" };
            for (int i = 0; i < ids.Length; i++)
            {
                var id = ids[i];
                var st = db.Stages[id];
                Assert.That(st.Theme, Is.EqualTo("cityruins"), $"{id}: a Halcyon stage (GG-T2780)");
                Assert.That(st.LevelOverride, Is.Not.Null, id);
                Assert.That(st.Waves, Has.Count.EqualTo(5), id);
                foreach (var e in st.Waves.SelectMany(w => w.Enemies))
                {
                    Assert.That(UnderspireFoe(e.Class), $"{id}: {e.Class} belongs in the underspire");
                    Assert.That(e.RuleBreak, Is.EqualTo(RuleBreak.None), $"{id}: rule-breakers are main finales only");
                }
            }
            foreach (var family in new[] { "ganger", "harpy", "minotaur", "cyberzombie", "cultist" })
                Assert.That(all.Any(c => c.StartsWith(family)), $"the {family} family fights here");
            Assert.That(all, Does.Not.Contain("vampire").And.Not.Contain("mannequin"), "no playable hero or training dummy fielded as a foe");
            Assert.That(db.Stages["cityruins-05"].Waves.Last().Enemies.Select(e => e.Class), Is.SupersetOf(new[] { "minotaur01", "cultist01", "ganger06" }),
                "everyone who wants the spire: the Herd Boss (with his herd, GG-T2647), the Choir and Redline");

            var talk = db.DialogueOrder.Single(d => d.Id == "cityruins2_party_talk");
            Assert.That((talk.Trigger.Kind, talk.Trigger.Id), Is.EqualTo((DialogueTriggerKind.StageStart, "cityruins-04")));
        }

        [Test]
        public void The_underspire_floor_cracks_under_its_own_monsters()
        {
            var db = Real;
            foreach (var id in new[] { "cityruins-04", "cityruins-05" })
            {
                Assert.That(RegionRuleCatalog.ActiveFor(db, db.Stages[id]).Select(r => r.Id), Does.Contain("crackingfloor"), id);
                var classes = db.Stages[id].Waves.SelectMany(w => w.Enemies).Select(e => e.Class).ToList();
                foreach (var m in UnderspireMonsters) Assert.That(classes, Does.Contain(m), $"{id} fields the {m}");
            }
            Assert.That(db.Classes["spireburrower"].TrailRule.Single().State, Is.EqualTo("cracked"));
            Assert.That(db.Classes["spireburrower"].RuleImmune, Does.Contain("crackingfloor"));
            Assert.That(db.Classes["pitlurker"].RuleImmune, Does.Contain("crackingfloor"));
            Assert.That(db.Classes["pitlurker"].OnDeathRule.Single().State, Is.EqualTo("crumbling"), "it caves the floor in where it dies");
            var shove = db.TryAbility(db.Classes["spireshover"].ChargeAbility);
            Assert.That((shove.Knockback, shove.RuleEffects.Single().State), Is.EqualTo((2, "cracked")));
            foreach (var m in UnderspireMonsters)
                Assert.That(db.Classes[m].Portrait, Is.EqualTo("mannequin"), $"{m}: placeholder art until its portrait lands");
        }
    }
}
