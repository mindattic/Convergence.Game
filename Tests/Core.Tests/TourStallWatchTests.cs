using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T3525: the tour's stall watchdog fires only after the set seconds without a change, then re-arms.</summary>
    public class TourStallWatchTests
    {
        private static readonly object Battle = new object(), Other = new object();

        [Test]
        public void Unchanged_screen_and_progress_stalls_after_the_set_seconds()
        {
            var w = new TourStallWatch(10f);
            Assert.That(w.Observe(Battle, 5, 0f), Is.False);
            Assert.That(w.Observe(Battle, 5, 9.9f), Is.False);
            Assert.That(w.Observe(Battle, 5, 10f), Is.True);
        }

        [Test]
        public void Progress_or_a_new_screen_restarts_the_clock()
        {
            var w = new TourStallWatch(10f);
            w.Observe(Battle, 1, 0f);
            Assert.That(w.Observe(Battle, 2, 8f), Is.False);
            Assert.That(w.Observe(Battle, 2, 17f), Is.False);
            Assert.That(w.Observe(Other, 2, 18f), Is.False);
            Assert.That(w.Observe(Other, 2, 27f), Is.False);
            Assert.That(w.Observe(Other, 2, 28f), Is.True);
        }

        [Test]
        public void After_a_stall_it_fires_again_only_a_full_period_later()
        {
            var w = new TourStallWatch(10f);
            w.Observe(Battle, 0, 0f);
            Assert.That(w.Observe(Battle, 0, 10f), Is.True);
            Assert.That(w.Observe(Battle, 0, 15f), Is.False);
            Assert.That(w.Observe(Battle, 0, 20f), Is.True);
        }

        [Test]
        public void A_non_positive_setting_falls_back_to_the_default()
        {
            Assert.That(new TourStallWatch(0f).StallSeconds, Is.EqualTo(TourStallWatch.DefaultStallSeconds));
        }
    }
}
