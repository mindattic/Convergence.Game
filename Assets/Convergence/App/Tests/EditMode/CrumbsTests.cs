using NUnit.Framework;

namespace Convergence.App.Tests
{
    /// <summary>GG-T3817: where a breadcrumb tap (and Back on a page opened directly) goes.</summary>
    public class CrumbsTests
    {
        private static (string, bool) Trail(string key) => (key, true);
        private static (string, bool) Other(string key) => (key, false);

        [Test]
        public void A_level_on_the_stack_is_popped_back_to()
        {
            var stack = new[] { Trail("equip:mage"), Trail("hero:mage"), Trail("heroes"), Other("hub") };
            Assert.That(Crumbs.Plan(stack, "heroes"), Is.EqualTo((2, false)));
            Assert.That(Crumbs.Plan(stack, "hero:mage"), Is.EqualTo((1, false)));
        }

        [Test]
        public void A_page_opened_directly_gives_its_place_to_the_level()
        {
            Assert.That(Crumbs.Plan(new[] { Trail("equip:mage"), Other("hub") }, "hero:mage"), Is.EqualTo((1, true)));
            Assert.That(Crumbs.Plan(new[] { Trail("status:mage"), Trail("hero:mage"), Other("hub") }, "heroes"), Is.EqualTo((2, true)));
        }

        [Test]
        public void Another_heros_page_is_not_the_level()
        {
            var stack = new[] { Trail("equip:mage"), Trail("hero:knight"), Other("hub") };
            Assert.That(Crumbs.Plan(stack, "hero:mage"), Is.EqualTo((2, true)));
        }

        [Test]
        public void Whatever_opened_the_drill_down_stays_under_it()
        {
            Assert.That(Crumbs.Plan(new[] { Trail("party"), Other("crucible"), Other("hub") }, "heroes"), Is.EqualTo((1, true)));
        }
    }
}
