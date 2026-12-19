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
    /// GG-T3627 (BIBLE §3.0, docs/design/RESOURCE_REWORK.md): with the team bar off (shipped) skills recharge over battle time
    /// from half, spells cost their caster's Life and need a cost under current Life, Life comes back from pincers, hits taken,
    /// passives and Focus, and a spell never returns more Life to its party than it cost. Abilities are forced on here
    /// (GG-T3490 ships them off) so the rules are checked as GG-T3524 will play them.
    /// </summary>
    public class LifeRulesTests
    {
        private bool abilities, bar;

        [SetUp]
        public void RulesOn()
        {
            abilities = BattleConfig.AbilitiesEnabled;
            bar = BattleConfig.AbilityCurrencyEnabled;
            BattleConfig.AbilitiesEnabled = true;
            BattleConfig.AbilityCurrencyEnabled = false;
        }

        [TearDown]
        public void Restore()
        {
            BattleConfig.AbilitiesEnabled = abilities;
            BattleConfig.AbilityCurrencyEnabled = bar;
        }

        private static ContentDb Db()
        {
            var db = Mini();
            db.Abilities["bash"] = new AbilityDef
            {
                Id = "bash", Name = "Bash", Kind = AbilityKind.Skill, AbilityCurrencyCost = 1, BaseDamage = 1,
                DamageType = DamageType.Physical, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly,
            };
            db.Abilities["mend"] = new AbilityDef
            {
                Id = "mend", Name = "Mend", Kind = AbilityKind.Spell, AbilityCurrencyCost = 2, BaseHeal = 999,
                Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.AllyOnly,
            };
            return db;
        }

        private static (BattleState s, Unit k, Unit c) Board()
        {
            var s = BattleEngine.Create(Db(), new BattleSetup
            {
                Stage = Stage(("tank", 5, 0)), Seed = 7, UnlockedSlots = 5,
                Party = { new HeroSpec { ClassId = "knight", Start = new Coord(0, 7) }, new HeroSpec { ClassId = "cleric", Start = new Coord(3, 7) } },
            }, new List<BattleEvent>());
            var k = Hero(s, "knight");
            var c = Hero(s, "cleric");
            k.Bar[0] = new AbilitySlot { AbilityId = "bash" };
            c.Bar[0] = new AbilitySlot { AbilityId = "mend" };
            return (s, k, c);
        }

        private static Unit Tank(BattleState s) => s.Units.Single(u => u.Def.Id == "tank");

        [Test]
        public void Recharge_comes_from_the_power_tier_or_the_row()
        {
            Assert.That(LifeRules.RechargeSeconds(new AbilityDef { Kind = AbilityKind.Skill, AbilityCurrencyCost = 0 }), Is.EqualTo(75f));
            Assert.That(LifeRules.RechargeSeconds(new AbilityDef { Kind = AbilityKind.Skill, AbilityCurrencyCost = 2 }), Is.EqualTo(105f));
            Assert.That(LifeRules.RechargeSeconds(new AbilityDef { Kind = AbilityKind.Skill, AbilityCurrencyCost = 9 }), Is.EqualTo(135f), "P clamps at 3");
            Assert.That(LifeRules.RechargeSeconds(new AbilityDef { Kind = AbilityKind.Skill, AbilityCurrencyCost = 3, RechargeSeconds = 40f }), Is.EqualTo(40f));
        }

        [Test]
        public void A_skill_starts_half_charged_and_is_not_ready()
        {
            var (s, k, _) = Board();
            var bash = s.Content.TryAbility("bash");
            Assert.That(LifeRules.RechargeFraction(k, bash), Is.EqualTo(0.5f).Within(0.01f));
            Assert.That(BattleEngine.GetSlotStatus(s, k.Id, 0), Is.EqualTo(SlotStatus.Recharging));
            Assert.That(BattleEngine.SlotResource(s, k.Id, 0).Recharge, Is.EqualTo(0.5f).Within(0.01f));
        }

        [Test]
        public void Recharge_follows_the_battle_clock_only()
        {
            var (s, k, _) = Board();
            var bash = s.Content.TryAbility("bash");
            int before = LifeRules.ChargeTicks(k, bash);
            long clock = s.Clock;
            for (int i = 0; i < 50; i++) BattleEngine.GetSlotStatus(s, k.Id, 0); // looking, aiming, a paused game: no command, no clock
            Assert.That(LifeRules.ChargeTicks(k, bash), Is.EqualTo(before), "no clock, no recharge");
            Turn(s, new ForfeitTurnForAbilityCurrencyCommand());
            long ran = s.Clock - clock;
            Assert.That(ran, Is.GreaterThan(0));
            if (k.Alive) Assert.That(LifeRules.ChargeTicks(k, bash), Is.EqualTo(System.Math.Min(LifeRules.RechargeTicks(bash), before + ran)));
        }

        [Test]
        public void A_charged_skill_is_ready_holds_one_charge_and_a_use_empties_it()
        {
            var (s, k, _) = Board();
            var bash = s.Content.TryAbility("bash");
            k.SkillCharge["bash"] = LifeRules.RechargeTicks(bash);
            for (int i = 0; i < 100; i++) LifeRules.TickRecharge(s, k);
            Assert.That(LifeRules.ChargeTicks(k, bash), Is.EqualTo(LifeRules.RechargeTicks(bash)), "one charge at most");
            Assert.That(BattleEngine.GetSlotStatus(s, k.Id, 0), Is.EqualTo(SlotStatus.Ready));
            Turn(s, new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = Tank(s).Pos });
            Assert.That(LifeRules.ChargeTicks(k, bash), Is.LessThan(LifeRules.RechargeTicks(bash) / 2), "the use emptied it");
        }

        [Test]
        public void A_spell_costs_Life_and_needs_more_Life_than_it_costs()
        {
            var (s, _, c) = Board();
            var mend = s.Content.TryAbility("mend");
            int cost = LifeRules.LifeCostHp(mend, c);
            Assert.That(cost, Is.EqualTo(System.Math.Max(1, (int)System.Math.Ceiling(c.MaxHp * 0.20))), "P2 = 20%");
            c.Hp = cost;
            Assert.That(BattleEngine.GetSlotStatus(s, c.Id, 0), Is.EqualTo(SlotStatus.NotEnoughLife), "cost equal to Life: refused");
            Assert.That(BattleEngine.SlotResource(s, c.Id, 0).LifeCost, Is.EqualTo(cost));
            c.Hp = cost + 1;
            Assert.That(BattleEngine.GetSlotStatus(s, c.Id, 0), Is.EqualTo(SlotStatus.Ready));
        }

        [Test]
        public void A_heal_spell_returns_at_most_what_it_cost()
        {
            var (s, k, c) = Board();
            var mend = s.Content.TryAbility("mend");
            int cost = LifeRules.LifeCostHp(mend, c);
            k.Hp = 1;
            int partyBefore = k.Hp + c.Hp;
            Turn(s, new UseSlotCommand { HeroId = c.Id, Slot = 0, Target = k.Pos });
            Assert.That(k.Hp, Is.LessThanOrEqualTo(1 + cost), "a 999 heal is capped at the Life it cost");
            Assert.That(k.Hp + c.Hp, Is.LessThanOrEqualTo(partyBefore), "a cast never raises the party's Life");
        }

        [Test]
        public void Life_gains_follow_the_plan()
        {
            var (s, k, _) = Board();
            Assert.That(LifeRules.HitTakenLife(25), Is.EqualTo(2), "10% of the Life a hit took, floored");
            Assert.That(LifeRules.StrikeLife(k), Is.EqualTo(System.Math.Max(1, (int)System.Math.Round(k.MaxHp * 0.02))));
            Assert.That(LifeRules.PassiveLife(k, 10f), Is.EqualTo(System.Math.Max(1, (int)System.Math.Round(k.MaxHp * 10 / 400.0))));
            k.Hp = k.MaxHp / 2;
            Assert.That(LifeRules.FocusLife(k), Is.EqualTo(0), "Focus never lifts Life past half");
            k.Hp = 1;
            Assert.That(LifeRules.FocusLife(k), Is.EqualTo(System.Math.Max(1, (int)System.Math.Round(k.MaxHp * 0.05))));
        }

        [Test]
        public void Focus_draws_Life_under_the_ceiling()
        {
            var (s, k, _) = Board();
            k.Hp = 1;
            Turn(s, new ForfeitTurnForAbilityCurrencyCommand());
            if (k.Alive) Assert.That(k.Hp, Is.GreaterThan(1).And.LessThanOrEqualTo(System.Math.Max(1, k.MaxHp / 2)));
        }

        [Test]
        public void The_team_bar_is_off()
        {
            var (s, k, c) = Board();
            s.SetPartyAbilityCurrency(500);
            BattleEngine.GainAbilityCurrency(s, 300, "test");
            Assert.That(s.PartyAbilityCurrency, Is.EqualTo(0), "the pool neither fills nor spends");
            Assert.That(s.SlotPrice(c, 0), Is.EqualTo(0));
            Assert.That(TurnRules.UsesAbilityCurrency(BattleEngine.Create(Db(), new BattleSetup
            {
                Stage = Stage(("tank", 5, 0)), Seed = 7, ActionEconomy = ActionEconomy.SharedBar,
                Party = { new HeroSpec { ClassId = "knight", Start = new Coord(0, 7) } },
            }, new List<BattleEvent>())), Is.False, "SharedBar is not read");
            Assert.That(TurnRules.CostsWholeBar(s.Content.TryAbility("bash")), Is.False, "the GG-T3493 whole-bar check is skipped");
        }
    }
}
