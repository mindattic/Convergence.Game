using Convergence.Core.World;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>The Somnolith step per woken waystone (GG-T1693).</summary>
    public class WaystoneDustTests
    {
        [Test]
        public void Somnolith_shrinks_per_woken_stone_and_clamps_at_the_floor()
        {
            var cfg = new WaystoneDustConfig { SomnolithStepPerStone = 0.01f, MinSizeFactor = 0.7f };
            Assert.That(WaystoneDust.SomnolithSize(0.5f, 0, cfg), Is.EqualTo(0.5f).Within(1e-6));
            Assert.That(WaystoneDust.SomnolithSize(0.5f, 10, cfg), Is.EqualTo(0.45f).Within(1e-6));
            Assert.That(WaystoneDust.SomnolithSize(0.5f, 10, cfg), Is.LessThan(WaystoneDust.SomnolithSize(0.5f, 5, cfg)));
            Assert.That(WaystoneDust.SomnolithSize(0.5f, 1000, cfg), Is.EqualTo(0.35f).Within(1e-6));
            Assert.That(WaystoneDust.SomnolithSize(0.5f, -3, cfg), Is.EqualTo(0.5f).Within(1e-6));
        }
    }
}
