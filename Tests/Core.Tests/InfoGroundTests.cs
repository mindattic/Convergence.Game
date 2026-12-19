using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3538: Info mode's trap and terrain cards read their clear line and terrain rule from Core:
    /// ElementCounters.ClearerOf / ElementsClearing name how every shipped trap is cleared, and every terrain has its
    /// one-line rule in Prose (ui:terrain/&lt;id&gt;-about).</summary>
    public class InfoGroundTests
    {
        [Test]
        public void Every_trap_has_a_Merchant_clearer_and_elements_match_its_tile_reactions()
        {
            var db = Real;
            Assert.That(db.Traps, Is.Not.Empty);
            foreach (var id in db.Traps.Keys)
            {
                var item = ElementCounters.ClearerOf(db, id);
                Assert.That(item, Is.Not.Null, id + ": the Merchant sells a clearer (always a way)");
                Assert.That(item.SoldByVendor && item.Type == ItemType.Consumable, id);
                var cheaper = ElementCounters.Purchasable(db).TakeWhile(p => p.Item != item)
                    .Where(p => ElementCounters.Match(ElementCounters.ReactionsOf(db, p.Ability), id) != null);
                Assert.That(cheaper, Is.Empty, id + ": ClearerOf is the cheapest clearer");
                foreach (var t in ElementCounters.ElementsClearing(db, id))
                    Assert.That(ElementCounters.Match(db.Elements.Of(t).Tiles, id), Is.Not.Null, id + " / " + t);
            }
        }

        [Test]
        public void ClearerOf_and_ElementsClearing_are_empty_for_nothing()
        {
            Assert.That(ElementCounters.ClearerOf(Real, null), Is.Null);
            Assert.That(ElementCounters.ClearerOf(null, "x"), Is.Null);
            Assert.That(ElementCounters.ClearerOf(Real, "no-such-trap"), Is.Null);
            Assert.That(ElementCounters.ElementsClearing(Real, "no-such-trap"), Is.Empty);
            Assert.That(ElementCounters.ElementsClearing(new ContentDb(), "x"), Is.Empty, "no element table");
        }

        [Test]
        public void Every_terrain_has_its_rule_in_Prose()
        {
            var db = Real;
            foreach (var t in Terrain.All)
            {
                Assert.That(Terrain.AboutId(t), Is.EqualTo("terrain/" + Terrain.Id(t) + "-about"));
                Assert.That(ProseText.UiIds, Does.Contain(Terrain.AboutId(t)), t.ToString());
                var about = Terrain.About(db, t);
                Assert.That(about, Is.Not.Null.And.Not.Empty, t.ToString());
                Assert.That(about, Is.Not.EqualTo(ProseText.Placeholder(ProseText.UiKey + Terrain.AboutId(t))), t.ToString());
            }
        }
    }
}
