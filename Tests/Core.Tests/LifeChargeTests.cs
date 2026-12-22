using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>
    /// GG-T3722 (docs/design/RESOURCE_REWORK.md, decision 11): with the team bar off, every battle charge pays Life at N/400 of
    /// max, capped per hero per action, and the bar draughts and battle-start gear heal.
    /// The suite plays with the bar on (TestAssemblySetup), so this fixture turns it off and runs alone.
    /// </summary>
    [NonParallelizable]
    public class LifeChargeTests
    {
        private bool bar;
        private float cap;

        [SetUp]
        public void RulesOn()
        {
            bar = BattleConfig.AbilityCurrencyEnabled;
            cap = BattleConfig.LifeChargeCap;
            BattleConfig.AbilityCurrencyEnabled = false;
        }

        [TearDown]
        public void Restore()
        {
            BattleConfig.AbilityCurrencyEnabled = bar;
            BattleConfig.LifeChargeCap = cap;
        }

        /// <summary>Knight and cleric trap the tank with every hero at half Life; the mage behind the knight supports.</summary>
        private static (BattleState s, List<BattleEvent> ev) Pincer(int tankHp = 0)
        {
            var db = Mini();
            db.Classes["mage"].Support = new SupportDef { Effect = SupportEffect.AbilityCurrency, Magnitude = 30f, Range = 2, Label = "Focus" };
            var (s, _) = Battle(db, Stage(("tank", 2, 3), ("tank", 5, 0)), ("knight", 1, 3), ("cleric", 3, 4), ("mage", 1, 4));
            foreach (var u in s.Units) if (u.IsHero) u.Hp = u.MaxHp / 2;
            if (tankHp > 0) s.UnitAt(new Coord(2, 3)).Hp = tankHp;
            return (s, BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((3, 3)) }));
        }

        private static int[] Heals(List<BattleEvent> ev, Unit u) =>
            ev.OfType<HealedEvent>().Where(e => e.TargetId == u.Id).Select(e => e.Amount).ToArray();

        [Test]
        public void A_charging_support_heals_the_attacker_it_backs()
        {
            var (s, ev) = Pincer();
            var knight = Hero(s, "knight");
            Assert.That(Heals(ev, knight), Does.Contain(LifeRules.PassiveLife(knight, 15f)), "30 x SupportAbilityCurrencyFactor = 15 points");
            Assert.That(Heals(ev, Hero(s, "mage")), Is.Empty, "the supporter keeps none of it");
        }

        [Test]
        public void A_kill_heals_its_killer_and_a_cap_of_0_turns_charges_off()
        {
            var (s, ev) = Pincer(1);
            var killer = s.UnitById(ev.OfType<DamagedEvent>().First(e => e.HpAfter == 0).SourceId);
            int charged = Heals(ev, killer).Sum();
            Assert.That(charged, Is.GreaterThan(LifeRules.StrikeLife(killer)), "more than the pincer blow's own Life");

            BattleConfig.LifeChargeCap = 0f;
            var (s0, ev0) = Pincer(1);
            Assert.That(Heals(ev0, s0.UnitById(killer.Id)).Sum(), Is.LessThan(charged));
        }

        [Test]
        public void One_action_never_charges_a_hero_past_the_cap()
        {
            BattleConfig.LifeChargeCap = 5f;
            var (s, ev) = Pincer(1);
            foreach (var h in s.Units.Where(u => u.IsHero))
            {
                int most = LifeRules.StrikeLife(h) + LifeRules.PassiveLife(h, 5f);
                Assert.That(Heals(ev, h).Sum(), Is.LessThanOrEqualTo(most), h.Def.Id);
            }
        }

        [Test]
        public void Only_the_listed_charges_pay_Life()
        {
            foreach (var r in new[] { "kill", "critical", TurnRules.StaggerReason, "clutch", "amplifier", "shard combo", "shard trickle", "support" })
                Assert.That(LifeRules.ChargePaysLife(r), Is.True, r);
            foreach (var r in new[] { "pincer", "guard", "strike", "regen", TurnRules.WeakHitReason })
                Assert.That(LifeRules.ChargePaysLife(r), Is.False, r);
        }

        [Test]
        public void Battle_start_gear_heals_its_wounded_wearer_only()
        {
            var db = Mini();
            db.Items["robe"] = new ItemDef { Id = "robe", Name = "Robe", Type = ItemType.Equipment, Slot = EquipmentSlot.Torso, BattleStartAbilityCurrency100s = 1 };
            var s = BattleEngine.Create(db, new BattleSetup
            {
                Stage = Stage(("tank", 5, 0)), Seed = 7,
                Party =
                {
                    new HeroSpec { ClassId = "knight", Start = new Coord(0, 7), Hp = 1, EquippedItemIds = { "robe" } },
                    new HeroSpec { ClassId = "cleric", Start = new Coord(2, 7), Hp = 1 },
                },
            }, new List<BattleEvent>());
            var k = Hero(s, "knight");
            Assert.That(k.Hp, Is.EqualTo(1 + (int)System.Math.Round(k.MaxHp * 0.10)), "100 points = a tenth of max Life");
            Assert.That(Hero(s, "cleric").Hp, Is.EqualTo(1));
        }

        [Test]
        public void The_draughts_heal_a_share_of_max_Life()
        {
            foreach (var (id, share, shape) in new[] { ("mana_potion_basic", 0.5f, TargetShape.Self), ("ether", 0.2f, TargetShape.AllAllies), ("hi_ether", 0.4f, TargetShape.AllAllies) })
            {
                var a = BattleEngine.ResolveAbilityId(Real, "item:" + id);
                Assert.That(a.HealMaxLifeShare, Is.EqualTo(share).Within(1e-5f), id);
                Assert.That(a.Shape, Is.EqualTo(shape), id);
                Assert.That(a.GrantsAbilityCurrency100s, Is.Zero, id);
            }
        }

        [Test]
        public void The_words_state_the_Life()
        {
            Assert.That(PassiveText.Amount(SupportEffect.AbilityCurrency, 20f), Is.EqualTo("2.5%"));
            Assert.That(PassiveText.Describe(Real, Real.TryPassive("aura_well")), Does.Contain("2.5%"));
        }
    }
}
