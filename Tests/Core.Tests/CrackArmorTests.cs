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
    /// GG-T3263 (Crack Armor, epic GG-T3238 decisions 7 and 13; owner GG-T3275 "armor protects a side"): the Sunder
    /// passive, lent in the Prep phase, knocks its pips off each trapped foe's wall on the side its attacker strikes from,
    /// before the blows. An open side is left alone (no event, the announcement Capped); an unyielding wall clangs for 0;
    /// two Crack Armor supporters strip twice; no Rng draw.
    /// </summary>
    public class CrackArmorTests
    {
        private static readonly Coord West = new Coord(-1, 0), East = new Coord(1, 0);

        /// <summary>Mini, a scout class, the tank plated on its front (<paramref name="pips"/>) and crack_armor as shipped
        /// (Sunder 1 to the attacker).</summary>
        private static ContentDb Db(int pips, bool unyielding)
        {
            var db = Mini();
            db.Classes["scout"] = new ClassDef { Id = "scout", Name = "Scout", Team = Team.Hero, Tags = { "Humanoid" }, BaseStats = db.Classes["knight"].BaseStats };
            db.Classes["tank"].Plate(pips, unyielding);
            db.Passives.Add(new PassiveDef
            {
                Id = "crack_armor", Counters = { "plates" },
                Support = new SupportDef { Effect = SupportEffect.Sunder, Magnitude = 1f, Target = SupportTarget.Attacker, Projectile = "RotaryKnife", Sfx = "battle.shatter" },
            });
            db.UiLines[PassiveDef.NameId("crack_armor")] = "Crack Armor";
            return db;
        }

        /// <summary>The knight on (1,3) and the cleric dropping from (3,4) onto (3,3) pincer the tank on (2,3), which faces
        /// <paramref name="facing"/> (its plate on that edge). The mage on (1,4) supports the knight; a scout stands at
        /// <paramref name="scoutAt"/> when given ((1,2) backs the knight, (4,3) the cleric).</summary>
        private static (BattleState s, List<BattleEvent> ev) Pincer(Coord facing, System.Action<ContentDb> kit, int pips = 5,
            bool unyielding = false, Coord? scoutAt = null, int seed = 7)
        {
            var db = Db(pips, unyielding);
            kit?.Invoke(db);
            var setup = new BattleSetup { Stage = Stage(("tank", 2, 3)), Seed = seed, UnlockedSlots = 5 };
            setup.Party.Add(new HeroSpec { ClassId = "knight", Start = new Coord(1, 3) });
            setup.Party.Add(new HeroSpec { ClassId = "cleric", Start = new Coord(3, 4) });
            setup.Party.Add(new HeroSpec { ClassId = "mage", Start = new Coord(1, 4) });
            if (scoutAt.HasValue) setup.Party.Add(new HeroSpec { ClassId = "scout", Start = scoutAt.Value });
            var s = BattleEngine.Create(db, setup, new List<BattleEvent>());
            Tank(s).Facing = facing;
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((3, 3)) });
            return (s, ev);
        }

        private static Unit Tank(BattleState s) => s.Units.First(u => u.Def.Id == "tank");

        private static List<PlateHitEvent> Cracks(List<BattleEvent> ev) => ev.OfType<PlateHitEvent>().Where(h => h.Source == PlateSource.Sunder).ToList();

        private static List<SupportActionEvent> Lent(List<BattleEvent> ev) => ev.OfType<SupportActionEvent>().Where(a => a.PassiveId == "crack_armor").ToList();

        private static string Trace(List<BattleEvent> ev) => string.Join("\n", ev.Select(e => e.ToString()));

        private static int FirstBlow(List<BattleEvent> ev) => ev.FindIndex(e => e is AttackEvent);

        [Test]
        public void It_strips_one_pip_off_the_wall_facing_its_attacker_before_the_blows()
        {
            var (s, ev) = Pincer(West, db => db.Classes["mage"].Passives.Add("crack_armor"));
            var tank = Tank(s);
            var act = Lent(ev).Single();
            Assert.That(act.Effect, Is.EqualTo(SupportEffect.Sunder));
            Assert.That(act.AttackerId, Is.EqualTo(Hero(s, "knight").Id));
            Assert.That(act.Targets, Is.EqualTo(new[] { tank.Id }), "it lands on the trapped foe");
            Assert.That(act.Capped, Is.False, act.ToString());

            var crack = Cracks(ev).Single();
            Assert.That(crack.UnitId, Is.EqualTo(tank.Id));
            Assert.That(crack.AttackerId, Is.EqualTo(Hero(s, "mage").Id), "the supporter cracks it");
            Assert.That(crack.Amount, Is.EqualTo(1));
            Assert.That(crack.Left, Is.EqualTo(4));
            Assert.That(crack.Edge, Is.EqualTo(West), "the wall on the knight's side");
            Assert.That(crack.AbilityId, Is.EqualTo("passive:crack_armor"));
            Assert.That(ev.IndexOf(crack), Is.GreaterThan(ev.IndexOf(act)));
            Assert.That(ev.IndexOf(crack), Is.LessThan(FirstBlow(ev)), "before the blows\n" + Trace(ev));
        }

        [Test]
        public void An_open_side_is_left_alone_and_the_announcement_is_capped()
        {
            // The plate faces the cleric; the mage's crack is lent to the knight, who strikes the tank's open back.
            var (s, ev) = Pincer(East, db => db.Classes["mage"].Passives.Add("crack_armor"));
            Assert.That(Lent(ev).Single().Capped, Is.True);
            Assert.That(Cracks(ev), Is.Empty, "nothing reaches a plate from an open side\n" + Trace(ev));
        }

        [Test]
        public void It_cracks_from_either_attackers_side_only_where_that_side_is_plated()
        {
            // The plate faces the cleric (east): the scout backing the cleric cracks it, the mage backing the knight cannot.
            var (s, ev) = Pincer(East, db =>
            {
                db.Classes["mage"].Passives.Add("crack_armor");
                db.Classes["scout"].Passives.Add("crack_armor");
            }, scoutAt: new Coord(4, 3));
            var scout = Hero(s, "scout");
            var lent = Lent(ev);
            Assert.That(lent.Single(a => a.SupporterId == Hero(s, "mage").Id).Capped, Is.True);
            var scoutAct = lent.Single(a => a.SupporterId == scout.Id);
            Assert.That(scoutAct.AttackerId, Is.EqualTo(Hero(s, "cleric").Id));
            Assert.That(scoutAct.Capped, Is.False);
            var crack = Cracks(ev).Single();
            Assert.That(crack.AttackerId, Is.EqualTo(scout.Id));
            Assert.That(crack.Edge, Is.EqualTo(East));
            Assert.That(crack.Amount, Is.EqualTo(1));
        }

        [Test]
        public void Two_crack_armor_supporters_strip_two()
        {
            var (s, ev) = Pincer(West, db =>
            {
                db.Classes["mage"].Passives.Add("crack_armor");
                db.Classes["scout"].Passives.Add("crack_armor");
            }, scoutAt: new Coord(1, 2));
            var knight = Hero(s, "knight");
            var lent = Lent(ev);
            Assert.That(lent.Count, Is.EqualTo(2), Trace(ev));
            Assert.That(lent.All(a => a.AttackerId == knight.Id && !a.Capped), Is.True);
            var cracks = Cracks(ev);
            Assert.That(cracks.Select(c => c.Amount), Is.EqualTo(new[] { 1, 1 }));
            Assert.That(cracks.Select(c => c.Left), Is.EqualTo(new[] { 4, 3 }));
            Assert.That(cracks.All(c => ev.IndexOf(c) < FirstBlow(ev)), Is.True, "both before the blows");
        }

        [Test]
        public void An_unyielding_wall_clangs_for_zero()
        {
            var (s, ev) = Pincer(West, db => db.Classes["mage"].Passives.Add("crack_armor"), unyielding: true);
            var crack = Cracks(ev).Single();
            Assert.That(crack.Amount, Is.EqualTo(0));
            Assert.That(crack.Left, Is.EqualTo(5));
            Assert.That(Lent(ev).Single().Capped, Is.True, "nothing it can take");
            Assert.That(Tank(s).PlatePips, Is.EqualTo(5), "the knight's blow clangs too");
        }

        [Test]
        public void An_unplated_foe_is_untouched_with_no_event()
        {
            var (s, ev) = Pincer(West, db => db.Classes["mage"].Passives.Add("crack_armor"), pips: 0);
            Assert.That(ev.OfType<PlateHitEvent>(), Is.Empty, Trace(ev));
            Assert.That(Lent(ev).Single().Capped, Is.True);
        }

        [Test]
        public void It_draws_nothing_from_the_Rng()
        {
            for (int seed = 1; seed <= 5; seed++)
            {
                var (s, _) = Pincer(East, db => db.Classes["mage"].Passives.Add("crack_armor"), seed: seed);
                var (b, _) = Pincer(East, null, seed: seed);
                Assert.That(s.Rng.Clone().NextUInt(), Is.EqualTo(b.Rng.Clone().NextUInt()), $"seed {seed}");
            }
        }
    }
}
