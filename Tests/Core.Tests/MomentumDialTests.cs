using System.Collections.Generic;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>
    /// GG-T3351: the Turn Lab's Momentum Core dials (docs/FEEL_LAB.md) are BattleConfig static fields the lab writes while
    /// it is open. Shipped, they change nothing; set, they move the Momentum arm only, never Today. Each test puts the
    /// fields back.
    /// </summary>
    [NonParallelizable] // sets the Momentum dials (process-wide): no other fixture may run while it does (GG-T3480)
    public class MomentumDialTests
    {
        // GG-T3493: these pin the per-ability segment prices, which only apply with the whole-bar rule off.
        private bool wholeBar;
        [SetUp] public void PerAbilityPrices() { wholeBar = BattleConfig.AbilityCostsWholeBar; BattleConfig.AbilityCostsWholeBar = false; }
        [TearDown] public void RestoreWholeBar() => BattleConfig.AbilityCostsWholeBar = wholeBar;

        private static BattleState Create(ActionEconomy economy) =>
            BattleEngine.Create(Mini(), new BattleSetup
            {
                Stage = Stage(("tank", 5, 0)), Seed = 7, UnlockedSlots = 5, ActionEconomy = economy,
                Party = { new HeroSpec { ClassId = "knight", Start = new Coord(0, 7) }, new HeroSpec { ClassId = "cleric", Start = new Coord(3, 7) } },
            }, new List<BattleEvent>());

        [Test]
        public void Shipped_dials_leave_every_charge_as_it_was()
        {
            var s = Create(ActionEconomy.SharedBar);
            Assert.That(TurnRules.EarnedCharge(s, "kill", BattleConfig.KillCharge), Is.EqualTo(BattleConfig.KillCharge));
            Assert.That(TurnRules.EarnedCharge(s, "pincer", 37), Is.EqualTo(37));
            Assert.That(TurnRules.EarnedCharge(s, "guard", 22), Is.EqualTo(22));
            Assert.That(TurnRules.EarnedCharge(s, TurnRules.WeakHitReason, BattleConfig.WeakHitCharge), Is.EqualTo(BattleConfig.WeakHitCharge));
        }

        [Test]
        public void Fill_dials_move_Momentum_only()
        {
            int kill = BattleConfig.AbilityCurrencyKillCharge;
            float pincer = BattleConfig.AbilityCurrencyPincerChargeScale, guard = BattleConfig.AbilityCurrencyGuardChargeScale;
            try
            {
                BattleConfig.AbilityCurrencyKillCharge = 40;
                BattleConfig.AbilityCurrencyPincerChargeScale = 2f;
                BattleConfig.AbilityCurrencyGuardChargeScale = 0.5f;
                var m = Create(ActionEconomy.SharedBar);
                Assert.That(TurnRules.EarnedCharge(m, "kill", BattleConfig.KillCharge), Is.EqualTo(40));
                Assert.That(TurnRules.EarnedCharge(m, "pincer", 30), Is.EqualTo(60));
                Assert.That(TurnRules.EarnedCharge(m, "guard", 30), Is.EqualTo(15));
                Assert.That(TurnRules.EarnedCharge(m, "stagger", 10), Is.EqualTo(10), "other reasons keep their amount");
                var t = Create(ActionEconomy.Today);
                Assert.That(TurnRules.EarnedCharge(t, "kill", BattleConfig.KillCharge), Is.EqualTo(BattleConfig.KillCharge), "Today is untouched");
                Assert.That(TurnRules.EarnedCharge(t, "pincer", 30), Is.EqualTo(30));
            }
            finally
            {
                BattleConfig.AbilityCurrencyKillCharge = kill;
                BattleConfig.AbilityCurrencyPincerChargeScale = pincer;
                BattleConfig.AbilityCurrencyGuardChargeScale = guard;
            }
        }

        [Test]
        public void Cost_per_kind_overrides_the_content_price_and_zero_keeps_it()
        {
            int skill = BattleConfig.AbilityCurrencyCostSkill, spell = BattleConfig.AbilityCurrencyCostSpell;
            var s = Create(ActionEconomy.SharedBar);
            var bash = new AbilityDef { Id = "bash", Kind = AbilityKind.Skill, AbilityCurrencyCost = 2 };
            var bolt = new AbilityDef { Id = "bolt", Kind = AbilityKind.Spell, AbilityCurrencyCost = 3 };
            try
            {
                Assert.That(TurnRules.AbilityCurrencyPrice(s, bash), Is.EqualTo(2));
                BattleConfig.AbilityCurrencyCostSkill = 4;
                Assert.That(TurnRules.AbilityCurrencyPrice(s, bash), Is.EqualTo(4));
                Assert.That(TurnRules.AbilityCurrencyPrice(s, bolt), Is.EqualTo(3), "the spell dial is still 0");
                BattleConfig.AbilityCurrencyCostSpell = 1;
                Assert.That(TurnRules.AbilityCurrencyPrice(s, bolt), Is.EqualTo(1));
            }
            finally
            {
                BattleConfig.AbilityCurrencyCostSkill = skill;
                BattleConfig.AbilityCurrencyCostSpell = spell;
            }
        }

        [Test]
        public void Segment_and_start_dials_shape_a_new_bar()
        {
            int segments = BattleConfig.AbilityCurrencySegments, start = BattleConfig.AbilityCurrencyStartSegments;
            try
            {
                BattleConfig.AbilityCurrencySegments = 6;
                BattleConfig.AbilityCurrencyStartSegments = 3;
                var s = Create(ActionEconomy.SharedBar);
                Assert.That(s.PartyAbilityCurrencyCapacity, Is.EqualTo(6 * BattleConfig.AbilityCurrencySegmentPoints));
                Assert.That(s.PartyAbilityCurrency, Is.EqualTo(3 * BattleConfig.AbilityCurrencySegmentPoints));
                Assert.That(BattleConfig.MaxAbilityCurrencyCost, Is.EqualTo(6), "the price cap follows the bar");
            }
            finally
            {
                BattleConfig.AbilityCurrencySegments = segments;
                BattleConfig.AbilityCurrencyStartSegments = start;
            }
        }
    }
}
