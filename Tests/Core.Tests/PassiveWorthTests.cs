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
    /// GG-T3269 (epic GG-T3238 decision 18): <see cref="PincerPlanner.PassiveWorth"/> prices a supporter's passives by the
    /// board and joins <see cref="PincerPlanner.SupportWorth(BattleState, Unit, Pincer)"/>, which HeroBot weighs supporters
    /// by. A Crack Armor supporter is worth more against a plated line than an open one; Cheer! more for a Blind attacker.
    /// </summary>
    public class PassiveWorthTests
    {
        private static readonly Coord West = new Coord(-1, 0), East = new Coord(1, 0);

        /// <summary>The knight on (1,3) and the cleric on (3,3) pincer the tank on (2,3) (plated on its front, facing
        /// <paramref name="facing"/>); the mage on (1,4) supports the knight and lends <paramref name="passive"/>.</summary>
        private static (BattleState s, Pincer p, Unit mage) Board(string passive, SupportDef support, Coord facing, bool plated = true, bool unyielding = false)
        {
            var db = Mini();
            if (plated) db.Classes["tank"].Plate(5, unyielding);
            db.Passives.Add(new PassiveDef { Id = passive, Support = support });
            db.UiLines[PassiveDef.NameId(passive)] = passive;
            db.Classes["mage"].Passives.Add(passive);
            if (!db.Buffs.ContainsKey("blinded"))
                db.Buffs["blinded"] = new BuffDef { Id = "blinded", Name = "Blinded", Kind = BuffKind.Debuff, Duration = 2, AccuracyMultiplier = 0.5f };
            var setup = new BattleSetup { Stage = Stage(("tank", 2, 3)), Seed = 7, UnlockedSlots = 5 };
            setup.Party.Add(new HeroSpec { ClassId = "knight", Start = new Coord(1, 3) });
            setup.Party.Add(new HeroSpec { ClassId = "cleric", Start = new Coord(3, 3) });
            setup.Party.Add(new HeroSpec { ClassId = "mage", Start = new Coord(1, 4) });
            var s = BattleEngine.Create(db, setup, new List<BattleEvent>());
            s.Units.First(u => u.Def.Id == "tank").Facing = facing;
            var pincer = PincerDetector.Detect(s, Team.Hero, null).Single();
            return (s, pincer, Hero(s, "mage"));
        }

        private static readonly SupportDef Crack = new SupportDef { Effect = SupportEffect.Sunder, Magnitude = 1f, Target = SupportTarget.Attacker };
        private static readonly SupportDef Cheer = new SupportDef { Effect = SupportEffect.Accuracy, Magnitude = 15f, Target = SupportTarget.Attacker };

        [Test]
        public void Crack_Armor_is_worth_more_against_a_plated_line_than_an_open_one()
        {
            var (plated, pp, pm) = Board("crack_armor", Crack, West);
            var (open, op, om) = Board("crack_armor", Crack, West, plated: false);
            Assume.That(pp.AttackerOf(pm), Is.EqualTo(Hero(plated, "knight")), "the mage backs the knight");
            float onPlate = PincerPlanner.PassiveWorth(plated, pm, pp);
            float onFlesh = PincerPlanner.PassiveWorth(open, om, op);
            Assert.That(onPlate, Is.GreaterThan(onFlesh));
            Assert.That(onFlesh, Is.EqualTo(0f));
            Assert.That(PincerPlanner.SupportWorth(plated, pm, pp), Is.EqualTo(PincerPlanner.SupportWorth(pm) + onPlate).Within(0.001f),
                "the passive joins SupportWorth");
        }

        [Test]
        public void Crack_Armor_is_worth_nothing_on_an_unyielding_wall_or_the_open_side()
        {
            var (s, p, m) = Board("crack_armor", Crack, West, unyielding: true);
            Assert.That(PincerPlanner.PassiveWorth(s, m, p), Is.EqualTo(0f), "an unyielding wall clangs");
            var (s2, p2, m2) = Board("crack_armor", Crack, East);
            Assert.That(PincerPlanner.PassiveWorth(s2, m2, p2), Is.EqualTo(0f), "the knight strikes the tank's open back");
        }

        [Test]
        public void Cheer_is_worth_more_for_a_Blind_attacker()
        {
            var (s, p, m) = Board("cheer", Cheer, West, plated: false);
            float sighted = PincerPlanner.PassiveWorth(s, m, p);
            var knight = Hero(s, "knight");
            knight.Buffs.Add(new BuffInstance { Def = s.Content.Buffs["blinded"], Remaining = 2 });
            Assume.That(knight.AccuracyMultiplier, Is.LessThan(1f));
            Assert.That(PincerPlanner.PassiveWorth(s, m, p), Is.GreaterThan(sighted));
        }

        [Test]
        public void Cheer_is_worth_more_against_an_evasive_Agile_foe_GG_T3274()
        {
            var (s, p, m) = Board("cheer", Cheer, West, plated: false);
            var tank = s.Units.First(u => u.Def.Id == "tank");
            tank.Buffs.Add(new BuffInstance { Def = new BuffDef { Id = "evasive", Name = "Evasive", Kind = BuffKind.Buff, Duration = 99, EvasionBonus = 30 }, Remaining = 99 });
            float plain = PincerPlanner.PassiveWorth(s, m, p);
            tank.Def.Tags.Add(ClassDef.AgileTag);
            Assume.That(Formulas.Evasion(tank), Is.GreaterThan(0f));
            float agile = PincerPlanner.PassiveWorth(s, m, p);
            Assert.That(agile, Is.GreaterThan(plain), "HeroBot (via SupportWorth) weighs Cheer! by the Agile foe's Evasion");
            Assert.That(PincerPlanner.SupportWorth(s, m, p), Is.EqualTo(PincerPlanner.SupportWorth(m) + agile).Within(0.001f));
        }

        [Test]
        public void An_attacker_lends_nothing_and_PassiveWorth_draws_no_Rng()
        {
            var (s, p, m) = Board("cheer", Cheer, West, plated: false);
            var probe = s.Rng.Clone();
            Assert.That(PincerPlanner.PassiveWorth(s, p.A, p), Is.EqualTo(0f));
            PincerPlanner.PassiveWorth(s, m, p);
            Assert.That(s.Rng.NextUInt(), Is.EqualTo(probe.NextUInt()), "no draw");
        }
    }
}
