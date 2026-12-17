using System.Linq;
using Convergence.App.Dev;
using Convergence.Core.Battle;
using NUnit.Framework;

namespace Convergence.App.Tests
{
    /// <summary>GG-T3348: feel dials clamp to their range and step, and fall back to the shipped constant.</summary>
    public class FeelDialsTests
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
            FeelDials.RestoreCore();
            FeelDials.Store = saved;
            FeelDials.LiveOverride = null;
        }

        private static FeelDial Flash => FeelDials.Find("lab.response-flash");

        [Test]
        public void Every_dial_is_well_formed()
        {
            Assert.That(FeelDials.All.Select(d => d.Id).Distinct().Count(), Is.EqualTo(FeelDials.All.Count), "dial ids are unique");
            foreach (var d in FeelDials.All)
            {
                Assert.That(d.Min, Is.LessThan(d.Max), d.Id);
                Assert.That(d.Step, Is.GreaterThan(0f), d.Id);
                Assert.That(d.Default, Is.InRange(d.Min, d.Max), d.Id + ": the shipped value sits inside the range");
                Assert.That(d.Label, Is.Not.Empty, d.Id);
                Assert.That(d.Drives, Is.Not.Empty, d.Id + ": the tap-tip says what it drives");
                if (d.Kind == FeelDialKind.Core) Assert.That(FeelDials.CoreFieldOf(d), Is.Not.Null, d.Id + ": names a tunable BattleConfig field");
            }
        }

        [Test]
        public void A_dial_with_no_tuned_value_reads_the_shipped_constant()
        {
            Assert.That(FeelDials.Get("lab.response-flash"), Is.EqualTo(LabTiming.ResponseFlashSeconds));
            Assert.That(FeelDials.Get("core.pincer-pushback"), Is.EqualTo(BattleConfig.PincerPushbackSeconds));
        }

        [Test]
        public void An_unknown_dial_falls_back_to_the_given_value()
        {
            Assert.That(FeelDials.Get("no.such-dial", 0.75f), Is.EqualTo(0.75f));
        }

        [Test]
        public void With_the_dials_off_a_tuned_value_is_ignored()
        {
            FeelDials.Set("lab.response-flash", 0.3f);
            FeelDials.LiveOverride = false;
            Assert.That(FeelDials.Get("lab.response-flash"), Is.EqualTo(LabTiming.ResponseFlashSeconds));
        }

        [Test]
        public void Set_clamps_to_the_range()
        {
            Assert.That(FeelDials.Set("lab.response-flash", 99f), Is.EqualTo(Flash.Max));
            Assert.That(FeelDials.Get("lab.response-flash"), Is.EqualTo(Flash.Max));
            Assert.That(FeelDials.Set("lab.response-flash", -5f), Is.EqualTo(Flash.Min));
        }

        [Test]
        public void Set_snaps_to_the_step()
        {
            Assert.That(FeelDials.Set("lab.response-flash", 0.234f), Is.EqualTo(0.23f).Within(1e-4f));
            Assert.That(FeelDials.Set("core.pincer-pushback", 1.26f), Is.EqualTo(1.3f).Within(1e-4f));
        }

        [Test]
        public void A_stored_value_out_of_range_is_clamped_on_read()
        {
            FeelDials.Store.Set("lab.response-flash", 42f);
            Assert.That(FeelDials.Get("lab.response-flash"), Is.EqualTo(Flash.Max));
            FeelDials.Store.Set("lab.response-flash", float.NaN);
            Assert.That(FeelDials.Get("lab.response-flash"), Is.EqualTo(Flash.Default));
        }

        [Test]
        public void Setting_the_shipped_value_clears_the_tuned_one()
        {
            FeelDials.Set("lab.response-flash", 0.3f);
            FeelDials.Set("lab.response-flash", Flash.Default);
            Assert.That(FeelDials.Store.TryGet("lab.response-flash", out _), Is.False);
            Assert.That(FeelDials.Tuned(Flash), Is.False);
        }

        [Test]
        public void Core_dials_reach_BattleConfig_only_between_apply_and_restore()
        {
            float shipped = BattleConfig.PincerPushbackSeconds;
            FeelDials.Set("core.pincer-pushback", 2.5f);
            Assert.That(BattleConfig.PincerPushbackSeconds, Is.EqualTo(shipped), "outside a lab the engine plays the shipped value");
            FeelDials.ApplyCore();
            Assert.That(BattleConfig.PincerPushbackSeconds, Is.EqualTo(2.5f).Within(1e-4f));
            FeelDials.RestoreCore();
            Assert.That(BattleConfig.PincerPushbackSeconds, Is.EqualTo(shipped));
        }

        [Test]
        public void The_snippet_names_each_constant_and_marks_the_tuned_ones()
        {
            FeelDials.Set("lab.response-flash", 0.3f);
            var s = FeelDials.Snippet("empty");
            StringAssert.Contains("LabTiming.ResponseFlashSeconds = 0.3f; // lab.response-flash (shipped 0.12f)", s);
            StringAssert.Contains("BattleConfig.PincerPushbackSeconds = ", s);
        }
    }
}
