using System.Collections.Generic;
using System.Linq;
using System.Text;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>
    /// GG-T3340 (epic GG-T3335 decisions 3-4): the Momentum arm. Every menu action costs segments of the one party bar,
    /// spending it does not end the turn, heroes have no cooldowns, and only pincers, kills, weak hits and Guard fill it.
    /// The Today arm is unchanged.
    /// </summary>
    [NonParallelizable] // sets AbilityCostsWholeBar (process-wide): no other fixture may run while it does (GG-T3480)
    public class SharedBarArmTests
    {
        // GG-T3493: these pin the per-ability segment prices, which only apply with the whole-bar rule off
        // (WholeBarCastTests covers the rule itself).
        private bool wholeBar;
        [SetUp] public void PerAbilityPrices() { wholeBar = BattleConfig.AbilityCostsWholeBar; BattleConfig.AbilityCostsWholeBar = false; }
        [TearDown] public void RestoreWholeBar() => BattleConfig.AbilityCostsWholeBar = wholeBar;

        /// <summary>Mini content plus Weaken Armor (a 1-segment skill with a cooldown Today) and Scorch (a fire skill).</summary>
        private static ContentDb Db()
        {
            var db = Mini();
            db.Abilities["weaken_armor"] = new AbilityDef
            {
                Id = "weaken_armor", Name = "Weaken Armor", Kind = AbilityKind.Skill, CooldownTurns = 3, AbilityCurrencyCost = 1, BaseDamage = 1,
                DamageType = DamageType.Physical, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly,
            };
            db.Abilities["scorch"] = new AbilityDef
            {
                Id = "scorch", Name = "Scorch", Kind = AbilityKind.Skill, BaseDamage = 4, DamageType = DamageType.Fire,
                Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly,
            };
            return db;
        }

        private static BattleSetup Setup(ActionEconomy economy) =>
            new BattleSetup
            {
                Stage = Stage(("tank", 5, 0)), Seed = 7, UnlockedSlots = 5, ActionEconomy = economy,
                Party = { new HeroSpec { ClassId = "knight", Start = new Coord(0, 7) }, new HeroSpec { ClassId = "cleric", Start = new Coord(3, 7) } },
            };

        private static BattleState Create(ContentDb db, ActionEconomy economy) =>
            BattleEngine.Create(db, Setup(economy), new List<BattleEvent>());

        private static Unit Tank(BattleState s) => s.Units.Single(u => u.Def.Id == "tank");

        private static UseSlotCommand Weaken(BattleState s, Unit k) =>
            new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = Tank(s).Pos };

        private static bool Refused(List<BattleEvent> ev) => ev.OfType<AbilityRefusedEvent>().Any();

        [Test]
        public void The_bar_opens_with_its_start_segments_and_holds_its_segments()
        {
            var s = Create(Db(), ActionEconomy.SharedBar);
            Assert.That(s.PartyAbilityCurrency, Is.EqualTo(BattleConfig.AbilityCurrencyStartSegments * BattleConfig.AbilityCurrencySegmentPoints));
            Assert.That(s.PartyAbilityCurrencyCapacity, Is.EqualTo(BattleConfig.AbilityCurrencySegments * BattleConfig.AbilityCurrencySegmentPoints));
            Assert.That(Create(Db(), ActionEconomy.Today).PartyAbilityCurrencyCapacity, Is.EqualTo(BattleConfig.PartyAbilityCurrencyCapacity));
        }

        [Test]
        public void An_ability_then_a_move_on_the_same_turn()
        {
            var s = Create(Db(), ActionEconomy.SharedBar);
            var k = Hero(s, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = "weaken_armor" };
            int turns = s.Results.TurnsEnded;

            var used = BattleEngine.Apply(s, Weaken(s, k));
            Assert.That(Refused(used), Is.False);
            Assert.That(used.OfType<SpellAbilityCurrencySpentEvent>().Sum(e => e.Points), Is.EqualTo(BattleConfig.AbilityCurrencySegmentPoints), "1 segment");
            Assert.That(TurnRules.HasActed(s, k), Is.False, "spending Momentum is not the hero's action");
            Assert.That(used.OfType<PlayerControlEvent>().Any(p => p.NewWindow), Is.False, "the party turn stays open");

            var moved = BattleEngine.Apply(s, new MoveCommand { HeroId = k.Id, Path = P((0, 6)) });
            Assert.That(Refused(moved), Is.False, "the same hero still moves this turn");
            Assert.That(k.Pos, Is.EqualTo(new Coord(0, 6)));
            Assert.That(TurnRules.HasActed(s, k), Is.True, "the move is its action, as Today");
            Assert.That(s.Results.TurnsEnded, Is.EqualTo(turns), "the cleric is still to act");
        }

        [Test]
        public void Meditate_is_free_and_spends_the_heros_action()
        {
            // GG-T3419: a Momentum grant that also cost Momentum would net nothing; SpendsTurn pays with the action instead.
            var db = Db();
            db.Abilities["meditate"] = new AbilityDef
            {
                Id = "meditate", Name = "Meditate", Kind = AbilityKind.Skill, AbilityCurrencyCost = 1, GrantsAbilityCurrency100s = 1, SpendsTurn = true,
                Shape = TargetShape.Self, Mode = TargetMode.Auto, Filter = TargetFilter.Any,
            };
            var s = Create(db, ActionEconomy.SharedBar);
            var k = Hero(s, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = "meditate" };
            int before = s.PartyAbilityCurrency;

            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = k.Pos });
            Assert.That(Refused(ev), Is.False);
            Assert.That(ev.OfType<SpellAbilityCurrencySpentEvent>().Sum(e => e.Points), Is.EqualTo(0), "costs no Momentum");
            Assert.That(s.PartyAbilityCurrency, Is.EqualTo(before + BattleConfig.AbilityCurrencySegmentPoints), "a full segment");
            Assert.That(TurnRules.HasActed(s, k), Is.True, "it is the hero's action");
        }

        [Test]
        public void Two_abilities_then_a_move()
        {
            var s = Create(Db(), ActionEconomy.SharedBar);
            var k = Hero(s, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = "weaken_armor" };
            GrantAbilityCurrency(s, 1);

            Assert.That(Refused(BattleEngine.Apply(s, Weaken(s, k))), Is.False);
            Assert.That(Refused(BattleEngine.Apply(s, Weaken(s, k))), Is.False, "no cooldown stops the second use");
            Assert.That(s.PartyAbilityCurrency, Is.EqualTo(0));
            Assert.That(Refused(BattleEngine.Apply(s, new MoveCommand { HeroId = k.Id, Path = P((0, 6)) })), Is.False);
            Assert.That(k.Pos, Is.EqualTo(new Coord(0, 6)));
        }

        [Test]
        public void Refused_when_short_of_ability_currency()
        {
            var s = Create(Db(), ActionEconomy.SharedBar);
            var k = Hero(s, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = "weaken_armor" };
            s.SetPartyAbilityCurrency(BattleConfig.AbilityCurrencySegmentPoints - 1);

            Assert.That(BattleEngine.GetSlotStatus(s, k.Id, 0), Is.EqualTo(SlotStatus.Unaffordable));
            var ev = BattleEngine.Apply(s, Weaken(s, k));
            Assert.That(ev.OfType<AbilityRefusedEvent>().Single().Reason, Is.EqualTo("no-momentum"));
            Assert.That(s.PartyAbilityCurrency, Is.EqualTo(BattleConfig.AbilityCurrencySegmentPoints - 1), "nothing spent");
            Assert.That(ProseText.UiIds, Does.Contain("refuse/no-momentum"));
        }

        /// <summary>GG-T3434: Weaken Armor priced <paramref name="segments"/>, on the knight's first slot, with the bar at
        /// <paramref name="points"/>.</summary>
        private static (BattleState s, Unit k) Priced(int segments, int points)
        {
            var db = Db();
            db.Abilities["weaken_armor"].AbilityCurrencyCost = segments;
            var s = Create(db, ActionEconomy.SharedBar);
            var k = Hero(s, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = "weaken_armor" };
            s.SetPartyAbilityCurrency(points);
            return (s, k);
        }

        [TestCase(670, 0)]
        [TestCase(870, 200)]
        public void A_cast_pays_whole_segments_and_drains_the_partial_one(int points, int left)
        {
            var (s, k) = Priced(6, points);
            var ev = BattleEngine.Apply(s, Weaken(s, k));
            Assert.That(Refused(ev), Is.False);
            Assert.That(s.PartyAbilityCurrency, Is.EqualTo(left));
            Assert.That(ev.OfType<SpellAbilityCurrencySpentEvent>().Sum(e => e.Points), Is.EqualTo(points - left), "every point that left the bar");
        }

        [Test]
        public void A_partial_segment_never_pays()
        {
            var (s, k) = Priced(7, 690);
            Assert.That(BattleEngine.GetSlotStatus(s, k.Id, 0), Is.EqualTo(SlotStatus.Unaffordable));
            Assert.That(Refused(BattleEngine.Apply(s, Weaken(s, k))), Is.True);
            Assert.That(s.PartyAbilityCurrency, Is.EqualTo(690), "nothing spent");
        }

        [Test]
        public void An_unseeded_price_reads_as_one_segment()
        {
            var s = Create(Db(), ActionEconomy.SharedBar);
            Assert.That(TurnRules.AbilityCurrencyPrice(s, new AbilityDef { AbilityCurrencyCost = 0 }), Is.EqualTo(1));
            Assert.That(TurnRules.AbilityCurrencyPrice(s, new AbilityDef { AbilityCurrencyCost = 3 }), Is.EqualTo(3));
        }

        [Test]
        public void No_hero_cooldown_is_set()
        {
            var m = Create(Db(), ActionEconomy.SharedBar);
            var k = Hero(m, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = "weaken_armor" };
            BattleEngine.Apply(m, Weaken(m, k));
            Assert.That(k.Cooldowns.ContainsKey("weaken_armor"), Is.False);
            k.Cooldowns["weaken_armor"] = 2; // never read in this arm
            Assert.That(BattleEngine.GetSlotStatus(m, k.Id, 0), Is.Not.EqualTo(SlotStatus.Cooldown));

            var t = Create(Db(), ActionEconomy.Today);
            var tk = Hero(t, "knight");
            tk.Bar[0] = new AbilitySlot { AbilityId = "weaken_armor" };
            BattleEngine.Apply(t, Weaken(t, tk));
            Assert.That(tk.Cooldowns["weaken_armor"], Is.EqualTo(3), "Today keeps its cooldowns");
        }

        [Test]
        public void An_item_still_spends_a_stack()
        {
            var s = Create(Db(), ActionEconomy.SharedBar);
            var c = Hero(s, "cleric");
            c.Bar[0] = new AbilitySlot { ItemId = "potion", Charges = 3, MaxCharges = 9 };
            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = c.Id, Slot = 0, Target = c.Pos });
            Assert.That(Refused(ev), Is.False);
            Assert.That(c.Bar[0].Charges, Is.EqualTo(2), "a stack used");
            Assert.That(s.PartyAbilityCurrency, Is.EqualTo(0), "and its synthesized ability priced 1 segment");
        }

        [Test]
        public void Foe_cooldowns_are_unchanged()
        {
            var setup = new BattleSetup { Stage = Stage(("templar00", 5, 0)), Seed = 7, UnlockedSlots = 5, ActionEconomy = ActionEconomy.SharedBar };
            setup.Party.Add(new HeroSpec { ClassId = "paladin", Start = new Coord(0, 7) });
            setup.Party.Add(new HeroSpec { ClassId = "cleric", Start = new Coord(2, 7) });
            var s = BattleEngine.Create(Real, setup, new List<BattleEvent>());
            var templar = s.Units.Single(u => u.Def.Id == "templar00");
            for (int i = 0; i < 12 && !s.IsOver && !s.Timeline.Any(e => e.IsCharge && e.OwnerId == templar.Id); i++)
                BattleEngine.Apply(s, new ForfeitTurnForAbilityCurrencyCommand());
            Assert.That(s.Timeline.Any(e => e.IsCharge && e.OwnerId == templar.Id), "the templar charged Smite");
            Assert.That(templar.Cooldowns.TryGetValue("charge_smite", out var cd) && cd > 0, "and Smite is recharging");
        }

        [Test]
        public void A_weak_hit_fills_and_a_plain_strike_does_not()
        {
            var db = Db();
            db.Classes["tank"].Resistances[DamageType.Fire] = 1.5f;
            var s = Create(db, ActionEconomy.SharedBar);
            var k = Hero(s, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = "scorch" };
            k.Bar[1] = new AbilitySlot { AbilityId = "weaken_armor" };
            GrantAbilityCurrency(s, 1);

            var weak = BattleEngine.Apply(s, new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = Tank(s).Pos });
            Assert.That(weak.OfType<AbilityCurrencyGainedEvent>().Any(g => g.Reason == TurnRules.WeakHitReason && g.Amount > 0), Is.True);
            var plain = BattleEngine.Apply(s, new UseSlotCommand { HeroId = k.Id, Slot = 1, Target = Tank(s).Pos });
            Assert.That(plain.OfType<AbilityCurrencyGainedEvent>().Any(g => g.Amount > 0), Is.False, "strike charge is 0 in this arm");
        }

        /// <summary>The scripted turn: the knight's skill, then both heroes move, then Guard until the battle has run a while.</summary>
        private static string Play(ContentDb db, ActionEconomy economy, out BattleState s)
        {
            s = Create(db, economy);
            var k = Hero(s, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = "weaken_armor" };
            var log = new StringBuilder();
            var commands = new List<BattleCommand>
            {
                Weaken(s, k),
                new MoveCommand { HeroId = k.Id, Path = P((0, 6)) },
                new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((3, 6)) },
                new ForfeitTurnForAbilityCurrencyCommand(), new ForfeitTurnForAbilityCurrencyCommand(), new ForfeitTurnForAbilityCurrencyCommand(),
            };
            foreach (var cmd in commands)
            {
                if (s.IsOver) break;
                foreach (var e in BattleEngine.Apply(s, cmd)) log.AppendLine(e.ToString());
            }
            log.Append(s.Clock).Append('|').Append(s.PartyAbilityCurrency);
            return log.ToString();
        }

        [Test]
        public void A_today_battle_replays_identically()
        {
            string first = Play(Db(), ActionEconomy.Today, out var a);
            string again = Play(Db(), ActionEconomy.Today, out _);
            Assert.That(again, Is.EqualTo(first));
            Assert.That(a.PartyAbilityCurrencyCapacity, Is.EqualTo(BattleConfig.PartyAbilityCurrencyCapacity));

            // Today's rules held: the skill was the knight's action (its move refused) and set its cooldown.
            var t = Create(Db(), ActionEconomy.Today);
            var k = Hero(t, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = "weaken_armor" };
            BattleEngine.Apply(t, Weaken(t, k));
            Assert.That(TurnRules.HasActed(t, k), Is.True);
            Assert.That(Refused(BattleEngine.Apply(t, new MoveCommand { HeroId = k.Id, Path = P((0, 6)) })), Is.True);
        }

        [Test]
        public void A_shared_bar_battle_replays_deterministically()
        {
            string first = Play(Db(), ActionEconomy.SharedBar, out _);
            string again = Play(Db(), ActionEconomy.SharedBar, out _);
            Assert.That(again, Is.EqualTo(first));
        }

        [Test]
        public void The_preview_reports_what_an_action_spends()
        {
            var s = Create(Db(), ActionEconomy.SharedBar);
            var k = Hero(s, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = "weaken_armor" };
            var p = OutcomePreviewer.Preview(s, Weaken(s, k));
            Assert.That(p.AbilityCurrencySpent, Is.EqualTo(BattleConfig.AbilityCurrencySegmentPoints));
            Assert.That(s.PartyAbilityCurrency, Is.EqualTo(BattleConfig.AbilityCurrencySegmentPoints), "the preview never touches the battle");
        }
    }
}
