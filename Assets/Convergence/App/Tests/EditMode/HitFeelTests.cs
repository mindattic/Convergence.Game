using Convergence.App.Dev;
using Convergence.Core.Battle;
using NUnit.Framework;

namespace Convergence.App.Tests
{
    /// <summary>GG-T3349: the Hit Lab's dials play the shipped feel until tuned, and a tuned one reaches HitFeel.</summary>
    public class HitFeelTests
    {
        private IFeelDialStore saved;

        [SetUp]
        public void SetUp()
        {
            saved = FeelDials.Store;
            FeelDials.Store = new MemoryFeelDialStore();
            FeelDials.LiveOverride = true;
        }

        [TearDown]
        public void TearDown()
        {
            FeelDials.Store = saved;
            FeelDials.LiveOverride = null;
        }

        [Test]
        public void Every_hit_kind_has_a_stop_and_a_gain_dial()
        {
            foreach (HitFeelKind k in System.Enum.GetValues(typeof(HitFeelKind)))
            {
                Assert.That(FeelDials.Find(HitFeel.StopDial(k)), Is.Not.Null, k + " stop");
                Assert.That(FeelDials.Find(HitFeel.GainDial(k)), Is.Not.Null, k + " gain");
            }
            foreach (var id in new[] { HitFeel.ShakeDial, HitFeel.PopScaleDial, HitFeel.PopHoldDial, HitFeel.SpacingDial, HitFeel.WallThickDial, HitFeel.ShrapnelDial, HitFeel.ShrapnelLifeDial,
                HitFeel.WeakScaleDial, HitFeel.WeakSecondsDial, HitFeel.FlipDial, HitFeel.ChimeDial,
                AuraRibbon.WidthDial, AuraRibbon.WaveDial, AuraRibbon.OpacityDial, AuraRibbon.StepDial, AuraRibbon.PitchDial })
                Assert.That(FeelDials.Find(id), Is.Not.Null, id);
        }

        [Test]
        public void Untuned_dials_play_the_battle_as_shipped()
        {
            foreach (HitFeelKind k in System.Enum.GetValues(typeof(HitFeelKind)))
            {
                Assert.That(HitFeel.StopSeconds(k, 3), Is.EqualTo(k == HitFeelKind.Weak ? HitFeel.WeakStopMs / 1000f : 0f).Within(1e-5f), k + ": only a weak hit holds longer");
                Assert.That(HitFeel.Gain(k), Is.EqualTo(1f), k + ": sound as mixed");
            }
            Assert.That(HitFeel.Shake, Is.EqualTo(1f));
            Assert.That(HitFeel.Pop, Is.EqualTo(Impact.StrikeScale));
            Assert.That(HitFeel.PopHold, Is.EqualTo(1f));
            Assert.That(HitFeel.Spacing, Is.EqualTo(1f));
        }

        [Test]
        public void Each_supporter_charges_a_step_higher_up_to_the_cap()
        {
            Assert.That(AuraRibbon.PitchOf(0), Is.EqualTo(1f), "outside Prep");
            Assert.That(AuraRibbon.PitchOf(1), Is.EqualTo(1f));
            for (int i = 1; i < 8; i++) Assert.That(AuraRibbon.PitchOf(i + 1), Is.GreaterThan(AuraRibbon.PitchOf(i)));
            Assert.That(AuraRibbon.PitchOf(40), Is.EqualTo(AuraRibbon.PitchOf(8)), "capped");
        }

        [Test]
        public void A_tuned_weak_stop_and_gain_reach_the_weak_hit()
        {
            FeelDials.Set(HitFeel.StopDial(HitFeelKind.Weak), 60f);
            FeelDials.Set(HitFeel.GainDial(HitFeelKind.Weak), 1.4f);
            Assert.That(HitFeel.StopSeconds(HitFeelKind.Weak), Is.EqualTo(0.06f).Within(1e-5f));
            Assert.That(HitFeel.Gain(HitFeelKind.Weak), Is.EqualTo(1.4f).Within(1e-5f));
            Assert.That(HitFeel.StopSeconds(HitFeelKind.Normal), Is.EqualTo(0f), "other kinds keep theirs");
            StringAssert.Contains("HitFeel.WeakStopMs = 60;", FeelDials.Snippet("hit"));
        }

        [Test]
        public void A_weak_hit_ships_with_a_longer_stop_and_a_bigger_callout()
        {
            Assert.That(HitFeel.StopSeconds(HitFeelKind.Weak), Is.GreaterThan(HitFeel.StopSeconds(HitFeelKind.Normal)));
            Assert.That(HitFeel.WeakScale, Is.GreaterThan(1f));
            Assert.That(HitFeel.WeakSeconds, Is.GreaterThan(CombatText.StyleOf(CombatTextKind.Weak).Duration));
            FeelDials.Set(HitFeel.WeakSecondsDial, 1.5f);
            Assert.That(HitFeel.WeakSeconds, Is.EqualTo(1.5f).Within(1e-5f));
        }

        [Test]
        public void A_multi_hit_holds_its_step_once_per_stroke_after_the_first()
        {
            FeelDials.Set(HitFeel.StopDial(HitFeelKind.MultiHit), 20f);
            Assert.That(HitFeel.StopSeconds(HitFeelKind.MultiHit, 1), Is.EqualTo(0f));
            Assert.That(HitFeel.StopSeconds(HitFeelKind.MultiHit, 3), Is.EqualTo(0.04f).Within(1e-5f));
        }

        [Test]
        public void A_kill_reads_over_a_weak_hit_over_a_multi_hit()
        {
            Assert.That(HitFeel.KindOf(true, HitEffectiveness.Weak, 3), Is.EqualTo(HitFeelKind.Kill));
            Assert.That(HitFeel.KindOf(false, HitEffectiveness.Weak, 3), Is.EqualTo(HitFeelKind.Weak));
            Assert.That(HitFeel.KindOf(false, HitEffectiveness.Resist, 3), Is.EqualTo(HitFeelKind.MultiHit));
            Assert.That(HitFeel.KindOf(false, HitEffectiveness.Normal, 1), Is.EqualTo(HitFeelKind.Normal));
        }
    }
}
