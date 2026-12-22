using NUnit.Framework;
using UnityEngine;

namespace Convergence.App.Tests
{
    /// <summary>GG-T2714: the safe area after the display's cutouts are taken out of it.</summary>
    public class CutoutsTests
    {
        private static readonly Vector2 Phone = new Vector2(1080, 2400);
        private static readonly Rect Full = new Rect(0, 0, 1080, 2400);

        private static Rect Clear(Rect safe, params Rect[] cutouts) => Cutouts.Clear(safe, cutouts, Phone);

        [Test]
        public void A_cutout_the_safe_area_already_leaves_out_changes_nothing()
        {
            var safe = new Rect(0, 0, 1080, 2300);
            Assert.That(Clear(safe, new Rect(500, 2310, 80, 80)), Is.EqualTo(safe));
        }

        [Test]
        public void A_punch_hole_at_the_top_lowers_the_top_even_in_a_corner()
        {
            Assert.That(Clear(Full, new Rect(500, 2300, 80, 80)), Is.EqualTo(new Rect(0, 0, 1080, 2300)));
            Assert.That(Clear(Full, new Rect(20, 2300, 80, 80)), Is.EqualTo(new Rect(0, 0, 1080, 2300)));
        }

        [Test]
        public void Held_upside_down_the_bottom_gives_way()
        {
            Assert.That(Clear(Full, new Rect(500, 20, 80, 80)), Is.EqualTo(new Rect(0, 100, 1080, 2300)));
        }

        [Test]
        public void A_hole_halfway_down_a_side_moves_that_side()
        {
            Assert.That(Clear(Full, new Rect(1000, 1200, 80, 80)), Is.EqualTo(new Rect(0, 0, 1000, 2400)));
        }

        [Test]
        public void A_rect_in_the_middle_of_the_screen_is_ignored()
        {
            Assert.That(Clear(Full, new Rect(500, 1200, 80, 80)), Is.EqualTo(Full));
        }
    }
}
