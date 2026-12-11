using System;
using Convergence.Core.Rules;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2991: the handheld sway is bounded, centred, smooth and frame-rate independent.</summary>
    public class HandheldSwayTests
    {
        [Test]
        public void Stays_inside_the_amplitude_and_centred()
        {
            var s = new HandheldSway(7);
            double sum = 0, sumSq = 0; int n = 0;
            for (int i = 0; i < 60 * 600; i++) // ten minutes at 60 fps
            {
                s.Advance(1.0 / 60.0);
                Assert.That(Math.Abs(s.X), Is.LessThan(1.0));
                Assert.That(Math.Abs(s.Y), Is.LessThan(1.0));
                sum += s.X; sumSq += s.X * s.X; n++;
            }
            double mean = sum / n, sd = Math.Sqrt(sumSq / n - mean * mean);
            Assert.That(Math.Abs(mean), Is.LessThan(0.15), "mean-reverting: centred on the framing");
            Assert.That(sd, Is.InRange(0.15, 0.5), "spread near Spread (1/3), squeezed a little by the soft limit");
        }

        [Test]
        public void Moves_smoothly_frame_to_frame()
        {
            var s = new HandheldSway(11);
            double prev = s.X, maxJump = 0;
            for (int i = 0; i < 60 * 60; i++)
            {
                s.Advance(1.0 / 60.0);
                maxJump = Math.Max(maxJump, Math.Abs(s.X - prev));
                prev = s.X;
            }
            Assert.That(maxJump, Is.LessThan(0.05), "no jitter: a frame moves a small fraction of the amplitude");
        }

        [Test]
        public void Same_path_at_any_frame_rate()
        {
            var a = new HandheldSway(3);
            var b = new HandheldSway(3);
            for (int i = 0; i < 120; i++) a.Advance(1.0 / 120.0);
            for (int i = 0; i < 30; i++) b.Advance(1.0 / 30.0);
            Assert.That(b.X, Is.EqualTo(a.X).Within(1e-9));
            Assert.That(b.Y, Is.EqualTo(a.Y).Within(1e-9));
        }
    }
}
