using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>The Free Holds (GG-T346, BIBLE §22.3.4, STORY.md §5): greenvalley-04/05, folded into the Tithe Moors
    /// (<c>greenvalley</c>) by the 8-region campaign (GG-T2780): militia behind the palisades, the Captain's people,
    /// Redline, and holds whose Hollow never got their aether back.</summary>
    public class FreeHoldsTests
    {
        [Test]
        public void Its_stages_are_the_free_holds_militia_redline_and_the_hollow()
        {
            var db = Real;
            var levels = new[] { 2, 3 }; // GG-T2641: the Tithe Moors band, levels 1-5 (docs/REGIONS.md rule 7)
            var ids = new[] { "greenvalley-04", "greenvalley-05" };
            for (int i = 0; i < ids.Length; i++)
            {
                var id = ids[i];
                var st = db.Stages[id];
                Assert.That(st.Theme, Is.EqualTo("greenvalley"), $"{id}: a Tithe Moors stage (GG-T2780)");
                Assert.That(st.LevelOverride, Is.EqualTo(levels[i]), id);
                Assert.That(st.Waves, Has.Count.EqualTo(5), id);
                var classes = st.Waves.SelectMany(w => w.Enemies).Select(e => e.Class).ToList();
                Assert.That(classes.Count(c => c.StartsWith("soldier")), Is.GreaterThanOrEqualTo(4), $"{id}: hold militia");
                Assert.That(classes.Any(c => c.StartsWith("ganger")), $"{id}: Redline, selling the Reddenwood");
                Assert.That(st.Waves.SelectMany(w => w.Enemies).All(e => e.RuleBreak == RuleBreak.None), $"{id}: rule-breakers are main finales only");
            }
            Assert.That(db.Stages["greenvalley-04"].Waves.SelectMany(w => w.Enemies).Count(e => e.Class.StartsWith("undead")), Is.EqualTo(2), // GG-T357, GG-T2641: two undead in the Free Holds stage
                "a hold whose Hollow never got their aether back");
            Assert.That(db.Stages["greenvalley-05"].Waves.Last().Enemies.Select(e => e.Class), Does.Contain("captain"), "the Captain's people, and the Captain");

            var talk = db.DialogueOrder.Single(d => d.Id == "greenvalley2_party_talk");
            Assert.That((talk.Trigger.Kind, talk.Trigger.Id), Is.EqualTo((DialogueTriggerKind.StageStart, "greenvalley-04")));
            Assert.That(db.ThemeOf("greenvalley-04").Id, Is.EqualTo("greenvalley"));
        }

        [Test]
        public void The_free_holds_fight_behind_barricades_with_their_own_builders_rams_and_marksmen()
        {
            var db = Real;
            foreach (var id in new[] { "greenvalley-04", "greenvalley-05" })
                Assert.That(RegionRuleCatalog.ActiveFor(db, db.Stages[id]).Select(r => r.Id), Is.EqualTo(new[] { "holds-barricades" }), id);

            var barricade = db.TryTileState("barricade");
            Assert.That((barricade.Blocks, barricade.Threshold, barricade.Becomes), Is.EqualTo((true, 3, "rubble")), "three hero turns beside it break it");
            var pickup = db.TryRegionRule("holds-barricades").Hooks.Single(h => h.On == RuleHook.EnterTile);
            Assert.That((pickup.Team, pickup.State, pickup.Effects[0].Buff), Is.EqualTo((RuleTeam.Hero, "rubble", "empowered")), "the rubble is the pickup");

            Assert.That(db.TryAbility(db.Classes["holdwright"].ChargeAbility).RuleEffects.Select(e => e.Kind),
                Is.EqualTo(new[] { RuleEffectKind.MarkTiles, RuleEffectKind.ModifyTiles }), "raises and repairs");
            Assert.That(db.TryAbility(db.Classes["holdram"].ChargeAbility).RuleEffects.Single().Amount, Is.EqualTo(3), "one charge smashes a barricade outright");
            Assert.That(db.Classes["holdmarksman"].OnDeathRule.Single().State, Is.EqualTo("barricade"), "a wall where they fall");
            foreach (var id in new[] { "holdwright", "holdram", "holdmarksman" })
                Assert.That(db.Classes[id].Portrait, Is.EqualTo("mannequin"), $"{id}: placeholder art until its portrait lands");

            foreach (var id in new[] { "greenvalley-04", "greenvalley-05" })
            {
                var classes = db.Stages[id].Waves.SelectMany(w => w.Enemies).Select(e => e.Class).ToList();
                foreach (var m in new[] { "holdwright", "holdram", "holdmarksman" })
                    Assert.That(classes, Does.Contain(m), $"{id} fields the {m}");
            }
        }
    }
}
