using NUnit.Framework;

namespace Convergence.App.Tests
{
    /// <summary>GG-T3820: the pages under Status and Party, and the rename and save-profile pages, go back up to the right place.</summary>
    public class StatusPagesTests
    {
        [Test]
        public void Each_page_under_a_hero_is_its_own_place()
        {
            var pages = new HubPage[]
            {
                new StatusScreen("mage"), new BondsPage("mage"), new BondsPage("knight"), new ArmorSetsPage("mage"), new ProficienciesPage("mage"),
                new LorePage("mage"), new HeroNameScreen("mage"), new ProfileSaveScreen("mage", 0), new ProfileSaveScreen("mage", 1),
                new PartyScreen(), new CohesionPage(), new RumoursPage(),
            };
            Assert.That(System.Array.ConvertAll(pages, p => p.RouteKey), Is.Unique);
        }

        [Test]
        public void A_page_opened_directly_goes_up_to_that_heros_status()
        {
            var bonds = (new BondsPage("mage").RouteKey, true);
            string status = new StatusScreen("mage").RouteKey;
            Assert.That(Crumbs.Plan(new[] { bonds, (status, true), ("hub", false) }, status), Is.EqualTo((1, false)));
            Assert.That(Crumbs.Plan(new[] { bonds, ("hub", false) }, status), Is.EqualTo((1, true)));
        }

        [Test]
        public void A_reserves_page_opened_from_party_keeps_the_stage_card_under_it()
        {
            var stack = new[] { (new HeroPage("mage").RouteKey, true), (new PartyScreen().RouteKey, true), ("stageconfirm", false), ("hub", false) };
            Assert.That(Crumbs.Plan(stack, new PartyScreen().RouteKey), Is.EqualTo((1, false)));
            Assert.That(Crumbs.Plan(stack, new HeroesPage().RouteKey), Is.EqualTo((2, true)));
        }
    }
}
