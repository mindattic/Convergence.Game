using System;

namespace Convergence.Core.Rules
{
    /// <summary>
    /// GG-T2991 (owner 2026-12-11: "turn the camera wobble into an algorithm that has scientific and mathematical
    /// backing"): the "handheld camera" drift of a framed thumbnail, modelled the way human postural sway is.
    ///
    /// <para><b>Model.</b> Holding still is a feedback-stabilised inverted pendulum driven by neuromuscular noise
    /// (Peterka 2002, J Neurophysiol 88; Collins &amp; De Luca 1993, Exp Brain Res 95). Linearised, each axis is a
    /// stochastic damped harmonic oscillator:
    /// <c>x'' + 2ζω₀x' + ω₀²x = σξ(t)</c>, with ξ white Gaussian noise. Unlike sines it never repeats; unlike raw noise
    /// (Brownian or white) its path is smooth (velocity is continuous), because the noise enters as a force, not a
    /// position; and it is mean-reverting, so it always drifts back toward the framing.</para>
    ///
    /// <para><b>Bounds.</b> Its stationary variance is <c>Var(x) = σ²/(4ζω₀³)</c> (and <c>Var(v) = ω₀²Var(x)</c>), so σ
    /// is solved from the wanted spread: one standard deviation is <see cref="Spread"/> of the full amplitude, so a
    /// 3σ excursion (99.7% of the time) stays inside it; a tanh soft limit makes the bound absolute without a visible
    /// kink.</para>
    ///
    /// <para><b>Integration.</b> Euler–Maruyama with semi-implicit (symplectic) Euler for the deterministic part, in
    /// fixed <see cref="Step"/> substeps from an accumulator, so the motion is the same at 30, 60 or 120 fps; the noise
    /// is scaled by √dt as the Wiener increment requires. A new sway starts from a draw of the stationary
    /// distribution, so it is already "in motion" (no ramp-in), and each one has its own seed so a grid of thumbs never
    /// moves in lockstep.</para>
    /// </summary>
    public sealed class HandheldSway
    {
        /// <summary>Natural period of the sway, seconds (ω₀ = 2π / period): a slow, breathing drift, far below the
        /// 8-12 Hz physiological tremor a stabilised camera removes.</summary>
        public const double PeriodSeconds = 8.0;
        /// <summary>Damping ratio ζ: under-damped, as quiet standing sway is, so it eases past centre and back.</summary>
        public const double Damping = 0.6;
        /// <summary>One standard deviation of the drift, as a fraction of the amplitude (3σ = 1).</summary>
        public const double Spread = 1.0 / 3.0;
        /// <summary>Fixed integration step, seconds.</summary>
        public const double Step = 1.0 / 120.0;
        /// <summary>The longest gap one advance integrates (a paused app resumes from where it was).</summary>
        public const double MaxGap = 0.25;

        private static readonly double W0 = 2.0 * Math.PI / PeriodSeconds;
        /// <summary>Noise strength solved from the stationary variance: σ = Spread·√(4ζω₀³).</summary>
        private static readonly double Sigma = Spread * Math.Sqrt(4.0 * Damping * W0 * W0 * W0);

        private double x, vx, y, vy, carry;
        private ulong rng;
        private double spare;
        private bool hasSpare;

        public HandheldSway(int seed)
        {
            rng = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL;
            if (rng == 0) rng = 1;
            // a draw of the stationary distribution: already swaying
            x = Gauss() * Spread; vx = Gauss() * Spread * W0;
            y = Gauss() * Spread; vy = Gauss() * Spread * W0;
        }

        /// <summary>The drift now, each axis in [-1, 1] of the amplitude.</summary>
        public double X => Math.Tanh(x);
        public double Y => Math.Tanh(y);

        /// <summary>Moves the sway on by <paramref name="seconds"/> of real time.</summary>
        public void Advance(double seconds)
        {
            if (!(seconds > 0)) return;
            carry += Math.Min(seconds, MaxGap) / Step; // in steps, so 1/30 s is exactly 4 of them
            double sq = Math.Sqrt(Step);
            while (carry >= 1.0 - 1e-9)
            {
                carry -= 1.0;
                vx += (-2.0 * Damping * W0 * vx - W0 * W0 * x) * Step + Sigma * sq * Gauss();
                x += vx * Step;
                vy += (-2.0 * Damping * W0 * vy - W0 * W0 * y) * Step + Sigma * sq * Gauss();
                y += vy * Step;
            }
        }

        /// <summary>A standard normal draw (Marsaglia polar method on xorshift64*).</summary>
        private double Gauss()
        {
            if (hasSpare) { hasSpare = false; return spare; }
            double u, v, s;
            do
            {
                u = Uniform() * 2.0 - 1.0;
                v = Uniform() * 2.0 - 1.0;
                s = u * u + v * v;
            } while (s >= 1.0 || s == 0.0);
            double m = Math.Sqrt(-2.0 * Math.Log(s) / s);
            spare = v * m; hasSpare = true;
            return u * m;
        }

        private double Uniform()
        {
            rng ^= rng >> 12; rng ^= rng << 25; rng ^= rng >> 27;
            return ((rng * 0x2545F4914F6CDD1DUL) >> 11) * (1.0 / 9007199254740992.0);
        }
    }
}
