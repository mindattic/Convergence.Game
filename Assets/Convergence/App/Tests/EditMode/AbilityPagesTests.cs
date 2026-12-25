using NUnit.Framework;

namespace Convergence.App.Tests
{
    /// <summary>GG-T3819: filling a bar slot goes back up to the same hero's Abilities page, however the page was reached.</summary>
    public class AbilityPagesTests
    {
        [Test]
        public void A_pick_lands_on_that_heros_abilities_page()
        {
            var items = (new BarItemsPage("mage", 1).RouteKey, true);
            var abilities = new AbilitiesScreen("mage", guide: false).RouteKey;
            Assert.That(new AbilitiesScreen("knight", guide: false).RouteKey, Is.Not.EqualTo(abilities));
            Assert.That(Crumbs.Plan(new[] { items, (abilities, true), ("hub", false) }, abilities), Is.EqualTo((1, false)));
            Assert.That(Crumbs.Plan(new[] { items, ("hub", false) }, abilities), Is.EqualTo((1, true)));
        }

        [Test]
        public void Each_page_under_abilities_is_its_own_place()
        {
            var keys = new HubPage[] { new KnownPage("mage", 0), new BarItemsPage("mage", 0), new PassivesPage("mage"), new LockedPage("mage"), new ArrangePage("mage") };
            Assert.That(System.Array.ConvertAll(keys, k => k.RouteKey), Is.Unique);
        }
    }
}
