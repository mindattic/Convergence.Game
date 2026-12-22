using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2715: every hero has a source, and an unmet one's rumour never gives a story join away.</summary>
    public class HeroRumoursTests
    {
        [Test]
        public void Every_hero_in_the_shipped_content_has_a_source()
        {
            var p = new List<string>();
            HeroSources.Validate(TestKit.Real, p);
            Assert.That(p, Is.Empty);
        }

        [Test]
        public void A_hero_nothing_brings_in_is_a_problem()
        {
            var db = TestKit.FreshReal();
            db.Mercenaries.Clear();
            var p = new List<string>();
            HeroSources.Validate(db, p);
            Assert.That(p, Has.Some.Contains("myrmidon"));
        }

        [Test]
        public void A_story_join_is_only_hinted_at()
        {
            var r = HeroRumours.Of(TestKit.Real, new SaveData(), "sage");
            Assert.That(r.Kind, Is.EqualTo(HeroSourceKind.Story));
            Assert.That(r.CanGo, Is.False);
            Assert.That(r.Line, Does.Not.Contain(TestKit.Real.ClassName("sage")));
        }

        [Test]
        public void A_stop_not_reached_names_its_region_and_offers_no_way_there()
        {
            var src = HeroSources.Of(TestKit.Real, "swordmaster");
            var r = HeroRumours.Of(TestKit.Real, new SaveData(), "swordmaster");
            Assert.That(src.Kind, Is.EqualTo(HeroSourceKind.Request));
            Assert.That(r.CanGo, Is.False);
            Assert.That(r.Line, Does.Not.Contain(TestKit.Real.TryStage(src.StageId).Name));
        }
    }
}
