using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Bot;
using Convergence.Core.Content;
using Convergence.Meta;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>
    /// GG-T3627 (BIBLE §3.0, docs/design/RESOURCE_REWORK.md): with the team bar off (shipped) skills recharge over battle time
    /// from half, spells cost their caster's Life and need a cost under current Life, Life comes back from pincers, hits taken,
    /// passives and Focus, and a spell never returns more Life to its party than it cost.
    /// The suite plays with the bar on (TestAssemblySetup), so this fixture turns it off and runs alone.
    /// </summary>
    [NonParallelizable]
    public class LifeRulesTests
    {
        private bool bar;
        private int casts;

        [SetUp]
        public void RulesOn()
        {
            bar = BattleConfig.AbilityCurrencyEnabled;
            casts = BattleConfig.HeroCastsPerBattle;
            BattleConfig.AbilityCurrencyEnabled = false;
        }

        [TearDown]
        public void Restore()
        {
            BattleConfig.AbilityCurrencyEnabled = bar;
            BattleConfig.HeroCastsPerBattle = casts;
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
            db.Abilities["encore"] = new AbilityDef
            {
                Id = "encore", Name = "Encore", Kind = AbilityKind.Skill, AbilityCurrencyCost = 1, Echoes = true,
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
            c.SkillCharge["mend"] = LifeRules.RechargeTicks(s.Content.TryAbility("mend")); // GG-T3668: spells recharge too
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
        public void A_spell_recharges_on_its_own_dials_and_a_cast_pays_recharge_and_Life()
        {
            Assert.That(LifeRules.RechargeSeconds(new AbilityDef { Kind = AbilityKind.Spell, AbilityCurrencyCost = 1 }), Is.EqualTo(90f));
            Assert.That(LifeRules.RechargeSeconds(new AbilityDef { Kind = AbilityKind.Spell, AbilityCurrencyCost = 3 }), Is.EqualTo(150f));
            var (s, _, c) = Board();
            var mend = s.Content.TryAbility("mend");
            Assert.That(LifeRules.Recharges(mend), Is.True);
            Assert.That(BattleEngine.GetSlotStatus(s, c.Id, 0), Is.EqualTo(SlotStatus.Ready));
            int hp = c.Hp, cost = LifeRules.LifeCostHp(mend, c);
            var ev = Turn(s, new UseSlotCommand { HeroId = c.Id, Slot = 0, Target = c.Pos });
            Assert.That(ev.OfType<DamagedEvent>().Any(d => d.TargetId == c.Id && d.NoteId == "life-price" && d.Amount == cost), Is.True, "the Life cost is still paid");
            Assert.That(LifeRules.Charged(c, mend), Is.False, "the cast emptied its recharge");
            c.Hp = c.MaxHp;
            Assert.That(BattleEngine.GetSlotStatus(s, c.Id, 0), Is.EqualTo(SlotStatus.Recharging), "full Life does not bring it back: only battle time does");
            Assert.That(BattleEngine.SlotResource(s, c.Id, 0).Recharge, Is.LessThan(1f));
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

        /// <summary>GG-T3646: the knight's Encore, charged, copying the cleric's last Mend on the cleric.</summary>
        private static (BattleState s, Unit k, Unit c) EchoBoard()
        {
            var (s, k, c) = Board();
            k.Bar[0] = new AbilitySlot { AbilityId = "encore" };
            k.SkillCharge["encore"] = LifeRules.RechargeTicks(s.Content.TryAbility("encore"));
            c.LastAbilityId = "mend";
            c.LastAnchor = c.Pos;
            c.LastTargetUnitId = c.Id;
            return (s, k, c);
        }

        [Test]
        public void An_echo_of_a_spell_costs_the_echoer_that_spells_Life()
        {
            var (s, k, c) = EchoBoard();
            int cost = LifeRules.LifeCostHp(s.Content.TryAbility("mend"), k);
            Assert.That(cost, Is.GreaterThan(0));
            var ev = Turn(s, new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = c.Pos });
            var prices = ev.OfType<DamagedEvent>().Where(d => d.NoteId == "life-price").ToList();
            Assert.That(prices.Count(d => d.TargetId == k.Id), Is.EqualTo(1), "the echoer pays the copy, once");
            Assert.That(prices.Single(d => d.TargetId == k.Id).Amount, Is.EqualTo(cost), "the copied Mend's Life cost, at the echoer's max Life");
            Assert.That(prices.Any(d => d.TargetId == c.Id), Is.False, "the cleric whose Mend was copied pays nothing");
            Assert.That(ev.OfType<SpellAbilityCurrencySpentEvent>(), Is.Empty, "nothing leaves the party pool");
        }

        [Test]
        public void An_echo_the_echoer_cannot_pay_in_Life_is_refused()
        {
            var (s, k, c) = EchoBoard();
            k.Hp = LifeRules.LifeCostHp(s.Content.TryAbility("mend"), k);
            int hp = k.Hp;
            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = c.Pos });
            Assert.That(ev.OfType<AbilityRefusedEvent>().Any(r => r.CasterId == k.Id && r.Reason == "not-enough-mana"), Is.True);
            Assert.That(k.Hp, Is.EqualTo(hp), "a refused echo costs nothing");
            Assert.That(LifeRules.Charged(k, s.Content.TryAbility("encore")), Is.True, "and keeps its charge");
        }

        [Test]
        public void A_recorded_battle_replays_with_the_same_skill_charges()
        {
            var c = Real;
            var stage = c.CampaignStages()[0].Id;
            var setup = BattleFactory.Build(c, Progression.NewGame(c, "Rec"), stage, 5);
            var opening = new List<BattleEvent>();
            var s = BattleEngine.Create(c, setup, opening);
            var rec = new BattleRecorder(s, setup, "bot:greedy", opening);
            var bot = new HeroBot(5, 0f);
            for (int i = 0; i < 80 && !s.IsOver; i++) rec.Apply(s, bot.Decide(s));
            var turns = (JArray)rec.Finish(s)["turns"];
            Assert.That(turns.Count, Is.GreaterThan(10));

            var replay = BattleEngine.Create(c, BattleFactory.Build(c, Progression.NewGame(c, "Rec"), stage, 5), new List<BattleEvent>());
            bool charged = false;
            foreach (var t in turns)
            {
                var recorded = Charges((JObject)t["before"]);
                Assert.That(Charges(BattleRecorder.Snapshot(replay)).ToString(), Is.EqualTo(recorded.ToString()), $"turn {t["index"]}");
                charged |= recorded.Any(u => u[1].Type == JTokenType.Object);
                BattleEngine.Apply(replay, CommandCodec.FromJObject((JObject)t["command"]));
            }
            Assert.That(charged, Is.True, "the record carries skill charges");
            Assert.That(Charges(BattleRecorder.Snapshot(replay)).ToString(), Is.EqualTo(Charges(BattleRecorder.Snapshot(s)).ToString()), "the replay ends where the battle did");
        }

        [Test]
        public void A_heros_seventh_cast_of_a_battle_is_refused()
        {
            BattleConfig.HeroCastsPerBattle = 6;
            var (s, k, _) = Board();
            var bash = s.Content.TryAbility("bash");
            k.AbilityCasts = 5;
            k.SkillCharge["bash"] = LifeRules.RechargeTicks(bash);
            Assert.That(BattleEngine.GetSlotStatus(s, k.Id, 0), Is.EqualTo(SlotStatus.Ready), "the sixth cast is allowed");
            Turn(s, new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = Tank(s).Pos });
            Assert.That(k.AbilityCasts, Is.EqualTo(6));
            Assert.That(LifeRules.CastsSpent(s, k), Is.True);
            k.SkillCharge["bash"] = LifeRules.RechargeTicks(bash);
            Assert.That(BattleEngine.GetSlotStatus(s, k.Id, 0), Is.EqualTo(SlotStatus.OutOfCharges), "charged, but the battle's casts are spent");
            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = Tank(s).Pos });
            Assert.That(ev.OfType<AbilityRefusedEvent>().Any(r => r.CasterId == k.Id && r.Reason == "none-left"), Is.True);
            Assert.That(k.AbilityCasts, Is.EqualTo(6), "a refused cast is not counted");
        }

        [Test]
        public void A_lone_hero_is_not_held_to_the_cast_ceiling()
        {
            BattleConfig.HeroCastsPerBattle = 6;
            var (s, k, c) = Board();
            var bash = s.Content.TryAbility("bash");
            k.AbilityCasts = 6;
            k.SkillCharge["bash"] = LifeRules.RechargeTicks(bash);
            Assert.That(BattleEngine.GetSlotStatus(s, k.Id, 0), Is.EqualTo(SlotStatus.OutOfCharges), "two heroes: the ceiling binds");
            c.Hp = 0;
            Assert.That(Convergence.Core.Rules.EnemyPlanner.LoneHero(s), Is.True);
            Assert.That(LifeRules.CastsSpent(s, k), Is.False);
            Assert.That(BattleEngine.GetSlotStatus(s, k.Id, 0), Is.EqualTo(SlotStatus.Ready), "the last hero standing may keep casting");
        }

        /// <summary>GG-T3685: guards at full Life until the battle ends, <paramref name="seconds"/> of battle time pass, or the hero starts to tire (from then on nothing heals it but its own rules).</summary>
        private static List<BattleEvent> GuardAlone(BattleState s, Unit k, float seconds, Action before = null)
        {
            var all = new List<BattleEvent>();
            long end = s.Clock + (long)(seconds * BattleConfig.TicksPerSecond);
            for (int i = 0; i < 2000 && s.Clock < end && !s.IsOver; i++)
            {
                if (s.LoneTiredTurns == 0) k.Hp = k.MaxHp;
                before?.Invoke();
                all.AddRange(BattleEngine.Apply(s, new ForfeitTurnForAbilityCurrencyCommand()));
            }
            return all;
        }

        [Test]
        public void A_lone_hero_that_hurts_nothing_is_warned_then_tires_and_falls()
        {
            var (s, k, c) = Board();
            c.Hp = 0;
            var ev = GuardAlone(s, k, BattleConfig.LoneHeroTireSeconds * 3);
            int warned = ev.FindIndex(e => e is AnnounceEvent a && a.Id == "tiring"), worn = ev.FindIndex(e => e is DamagedEvent d && d.NoteId == "worn-out");
            Assert.That(ev.OfType<AnnounceEvent>().Count(a => a.Id == "tiring"), Is.EqualTo(1), "warned once");
            Assert.That(warned, Is.GreaterThanOrEqualTo(0));
            Assert.That(worn, Is.GreaterThan(warned), "no HP goes before the warning");
            Assert.That(ev.Skip(warned).Take(worn - warned).OfType<PlayerControlEvent>().Any(), Is.True, "the player acts between the two");
            Assert.That(s.Phase, Is.EqualTo(BattlePhase.Defeat), "the battle ends by itself");
        }

        [Test]
        public void Harming_a_foe_or_a_second_hero_keeps_a_lone_hero_from_tiring()
        {
            var (s, k, c) = Board();
            GuardAlone(s, k, 20f);
            Assert.That(s.LoneQuietSince, Is.EqualTo(-1), "two heroes can pincer");
            c.Hp = 0;
            var tank = Tank(s);
            var bash = s.Content.TryAbility("bash");
            var ev = new List<BattleEvent>();
            for (int i = 0; i < 4; i++) // a blow every 150 s, the slowest recharge, on a foe that heals it all back
            {
                ev.AddRange(GuardAlone(s, k, 150f));
                tank.Hp = tank.MaxHp;
                k.SkillCharge["bash"] = LifeRules.RechargeTicks(bash);
                ev.AddRange(BattleEngine.Apply(s, new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = tank.Pos }));
            }
            Assert.That(ev.OfType<DamagedEvent>().Any(d => d.TargetId == tank.Id && d.Amount > 0), Is.True, "the blows land");
            Assert.That(ev.OfType<DamagedEvent>().Any(d => d.NoteId == "worn-out"), Is.False);
            Assert.That(s.IsOver, Is.False);
            s.LoneGainSince = s.Clock - (long)(BattleConfig.LoneHeroFutileSeconds * BattleConfig.TicksPerSecond);
            GuardAlone(s, k, BattleConfig.LoneHeroTireSeconds);
            Assert.That(s.Phase, Is.EqualTo(BattlePhase.Defeat), "harm the foe always heals back holds it off only so long");
        }

        [Test]
        public void A_new_lone_spell_forgets_how_low_a_foe_once_was()
        {
            var (s, k, c) = Board();
            c.Hp = 0;
            GuardAlone(s, k, 20f);
            Tank(s).LoneLowestHp = 1; // GG-T3779: nearly felled in the first spell, healed since
            c.Hp = c.MaxHp;
            GuardAlone(s, k, 20f);
            Assert.That(s.LoneQuietSince, Is.EqualTo(-1), "a second hero ends the spell");
            c.Hp = 0;
            GuardAlone(s, k, 20f);
            Assert.That(s.LoneQuietSince, Is.GreaterThanOrEqualTo(0));
            Assert.That(Tank(s).LoneLowestHp, Is.GreaterThan(1), "new harm counts as progress again");
        }

        [Test]
        public void A_drill_never_tires_a_lone_hero()
        {
            var (s, k, c) = Board();
            s.Stage.Lessons.Add(new StageLessonDef { Id = "hold" });
            c.Hp = 0;
            var ev = GuardAlone(s, k, BattleConfig.LoneHeroTireSeconds * 2);
            Assert.That(ev.OfType<AnnounceEvent>().Any(a => a.Id == "tiring"), Is.False);
            Assert.That(ev.OfType<DamagedEvent>().Any(d => d.NoteId == "worn-out"), Is.False);
        }

        [Test]
        public void An_echos_copy_does_not_count_against_the_cast_ceiling()
        {
            var (s, k, c) = EchoBoard();
            Turn(s, new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = c.Pos });
            Assert.That(k.AbilityCasts, Is.EqualTo(1), "the Encore counts, the Mend it copied does not");
            Assert.That(c.AbilityCasts, Is.EqualTo(0));
        }

        [Test]
        public void Foes_are_not_capped()
        {
            BattleConfig.HeroCastsPerBattle = 1;
            var (s, _, _) = Board();
            var tank = Tank(s);
            for (int i = 0; i < 10; i++) LifeRules.Spend(tank, s.Content.TryAbility("bash"));
            Assert.That(tank.AbilityCasts, Is.EqualTo(0));
            tank.AbilityCasts = 99;
            Assert.That(LifeRules.CastsSpent(s, tank), Is.False);
        }

        [Test]
        public void A_cast_ceiling_of_0_is_off()
        {
            BattleConfig.HeroCastsPerBattle = 0;
            var (s, k, _) = Board();
            k.AbilityCasts = 50;
            k.SkillCharge["bash"] = LifeRules.RechargeTicks(s.Content.TryAbility("bash"));
            Assert.That(LifeRules.CastsSpent(s, k), Is.False);
            Assert.That(BattleEngine.GetSlotStatus(s, k.Id, 0), Is.EqualTo(SlotStatus.Ready));
        }

        /// <summary>Each recorded unit's id and its skill charges (null when it tracks none).</summary>
        private static JArray Charges(JObject snapshot) =>
            new JArray(((JArray)snapshot["units"]).Select(u => new JArray(u["id"], u["skillCharge"]?.DeepClone() ?? JValue.CreateNull())));
    }
}
