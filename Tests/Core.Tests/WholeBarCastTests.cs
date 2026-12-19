using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>
    /// GG-T3493 (owner 2026-12-19, "too many ability casts"): one ability for the whole team per bar. Under the Momentum arm
    /// with <see cref="BattleConfig.AbilityCostsWholeBar"/> on (shipped), every skill or spell costs the whole bar: it is
    /// usable only on a full bar and a cast empties it. Items keep their own price, a SpendsTurn action stays free, and Today
    /// is unchanged. Abilities are forced on here (GG-T3490 ships them off) so the rule is checked as GG-T3524 will play it.
    /// </summary>
    public class WholeBarCastTests
    {
        private bool wholeBar, abilities;

        [SetUp]
        public void WholeBarOn()
        {
            wholeBar = BattleConfig.AbilityCostsWholeBar;
            abilities = BattleConfig.AbilitiesEnabled;
            BattleConfig.AbilityCostsWholeBar = true;
            BattleConfig.AbilitiesEnabled = true;
        }

        [TearDown]
        public void Restore()
        {
            BattleConfig.AbilityCostsWholeBar = wholeBar;
            BattleConfig.AbilitiesEnabled = abilities;
        }

        /// <summary>Mini content plus Weaken Armor, content-priced at 1 segment.</summary>
        private static ContentDb Db()
        {
            var db = Mini();
            db.Abilities["weaken_armor"] = new AbilityDef
            {
                Id = "weaken_armor", Name = "Weaken Armor", Kind = AbilityKind.Skill, AbilityCurrencyCost = 1, BaseDamage = 1,
                DamageType = DamageType.Physical, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly,
            };
            return db;
        }

        private static BattleState Create(ContentDb db, ActionEconomy economy) =>
            BattleEngine.Create(db, new BattleSetup
            {
                Stage = Stage(("tank", 5, 0)), Seed = 7, UnlockedSlots = 5, ActionEconomy = economy,
                Party = { new HeroSpec { ClassId = "knight", Start = new Coord(0, 7) }, new HeroSpec { ClassId = "cleric", Start = new Coord(3, 7) } },
            }, new List<BattleEvent>());

        private static Unit Tank(BattleState s) => s.Units.Single(u => u.Def.Id == "tank");

        private static (BattleState s, Unit k) Board(int points)
        {
            var s = Create(Db(), ActionEconomy.SharedBar);
            var k = Hero(s, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = "weaken_armor" };
            s.SetPartyAbilityCurrency(points);
            return (s, k);
        }

        private static UseSlotCommand Weaken(BattleState s, Unit k) => new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = Tank(s).Pos };

        private static int Full => BattleConfig.AbilityCurrencySegments * BattleConfig.AbilityCurrencySegmentPoints;

        [Test]
        public void Every_skill_and_spell_costs_the_whole_bar()
        {
            var s = Create(Db(), ActionEconomy.SharedBar);
            Assert.That(TurnRules.AbilityCurrencyPrice(s, new AbilityDef { Kind = AbilityKind.Skill, AbilityCurrencyCost = 1 }), Is.EqualTo(BattleConfig.AbilityCurrencySegments));
            Assert.That(TurnRules.AbilityCurrencyPrice(s, new AbilityDef { Kind = AbilityKind.Spell, AbilityCurrencyCost = 3 }), Is.EqualTo(BattleConfig.AbilityCurrencySegments));
            var k = Hero(s, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = "weaken_armor" };
            Assert.That(s.SlotPrice(k, 0), Is.EqualTo(Full), "the slot asks for every point of the bar");
        }

        [Test]
        public void The_kind_dials_are_not_read()
        {
            int skill = BattleConfig.AbilityCurrencyCostSkill;
            try
            {
                BattleConfig.AbilityCurrencyCostSkill = 2;
                var s = Create(Db(), ActionEconomy.SharedBar);
                Assert.That(TurnRules.AbilityCurrencyPrice(s, new AbilityDef { Kind = AbilityKind.Skill }), Is.EqualTo(BattleConfig.AbilityCurrencySegments));
            }
            finally { BattleConfig.AbilityCurrencyCostSkill = skill; }
        }

        [TestCase(0)]
        [TestCase(100)]
        [TestCase(1199)]
        public void Short_of_a_full_bar_it_is_refused(int points)
        {
            var (s, k) = Board(points);
            Assert.That(BattleEngine.GetSlotStatus(s, k.Id, 0), Is.EqualTo(SlotStatus.Unaffordable));
            var ev = BattleEngine.Apply(s, Weaken(s, k));
            Assert.That(ev.OfType<AbilityRefusedEvent>().Single().Reason, Is.EqualTo("no-momentum"));
            Assert.That(s.PartyAbilityCurrency, Is.EqualTo(points), "nothing spent");
        }

        [Test]
        public void A_full_bar_casts_once_and_empties()
        {
            var (s, k) = Board(Full);
            Assert.That(s.PartyAbilityCurrencyFull, Is.True);
            Assert.That(BattleEngine.GetSlotStatus(s, k.Id, 0), Is.EqualTo(SlotStatus.Ready));

            var ev = BattleEngine.Apply(s, Weaken(s, k));
            Assert.That(ev.OfType<AbilityRefusedEvent>().Any(), Is.False);
            Assert.That(ev.OfType<SpellAbilityCurrencySpentEvent>().Sum(e => e.Points), Is.EqualTo(Full), "the whole bar left");
            Assert.That(s.PartyAbilityCurrency, Is.EqualTo(0));

            Assert.That(BattleEngine.GetSlotStatus(s, k.Id, 0), Is.EqualTo(SlotStatus.Unaffordable), "one ability per bar");
            var c = Hero(s, "cleric");
            c.Bar[0] = new AbilitySlot { AbilityId = "weaken_armor" };
            Assert.That(BattleEngine.GetSlotStatus(s, c.Id, 0), Is.EqualTo(SlotStatus.Unaffordable), "for the whole team, not per hero");
        }

        [Test]
        public void The_bar_size_dial_moves_the_price()
        {
            int segments = BattleConfig.AbilityCurrencySegments;
            try
            {
                BattleConfig.AbilityCurrencySegments = 6;
                var (s, k) = Board(6 * BattleConfig.AbilityCurrencySegmentPoints);
                Assert.That(s.SlotPrice(k, 0), Is.EqualTo(6 * BattleConfig.AbilityCurrencySegmentPoints));
                Assert.That(BattleEngine.GetSlotStatus(s, k.Id, 0), Is.EqualTo(SlotStatus.Ready));
            }
            finally { BattleConfig.AbilityCurrencySegments = segments; }
        }

        [Test]
        public void An_item_keeps_its_own_price()
        {
            var s = Create(Db(), ActionEconomy.SharedBar);
            var c = Hero(s, "cleric");
            c.Bar[0] = new AbilitySlot { ItemId = "potion", Charges = 3, MaxCharges = 9 };
            Assert.That(s.SlotPrice(c, 0), Is.EqualTo(BattleConfig.AbilityCurrencySegmentPoints), "one segment, as before");
            Assert.That(TurnRules.CostsWholeBar(new AbilityDef { Kind = AbilityKind.Item }), Is.False);
        }

        [Test]
        public void A_spends_turn_action_stays_free()
        {
            var s = Create(Db(), ActionEconomy.SharedBar);
            Assert.That(TurnRules.AbilityCurrencyPrice(s, new AbilityDef { Kind = AbilityKind.Skill, SpendsTurn = true }), Is.EqualTo(0));
        }

        [Test]
        public void Off_restores_per_ability_prices()
        {
            BattleConfig.AbilityCostsWholeBar = false;
            var (s, k) = Board(BattleConfig.AbilityCurrencySegmentPoints);
            Assert.That(s.SlotPrice(k, 0), Is.EqualTo(BattleConfig.AbilityCurrencySegmentPoints));
            Assert.That(BattleEngine.GetSlotStatus(s, k.Id, 0), Is.EqualTo(SlotStatus.Ready));
        }

        [Test]
        public void Today_is_unchanged()
        {
            var s = Create(Db(), ActionEconomy.Today);
            var k = Hero(s, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = "weaken_armor" };
            Assert.That(s.SlotPrice(k, 0), Is.EqualTo(0), "a Today skill draws nothing from the pool");
        }
    }
}
