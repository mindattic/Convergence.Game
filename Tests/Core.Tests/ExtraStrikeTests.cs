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
    /// GG-T3262 (Grant Extra Attack, epic GG-T3238 decisions 7 and 8): each ExtraStrike stack a supporter lends gives the
    /// attacker one more strike on every trapped foe, right after its own blow on that foe, at the passive's Magnitude
    /// (0.5) x damage; stacks cap at <see cref="BattleConfig.PassiveMaxExtraStrikes"/> (a further one announces Capped); a
    /// landed extra strike from the plated side knocks exactly one pip (AbilityId "passive:grant_extra_attack") whatever
    /// the weapon's strike count, a miss strips nothing and a flank hit goes to the body. Written, not run.
    /// </summary>
    public class ExtraStrikeTests
    {
        private const string Source = "passive:grant_extra_attack";

        /// <summary>Mini with plated goblins, the test weapons and the shipped grant_extra_attack shape; a "scout" class
        /// to stand as a second or third supporter.</summary>
        private static ContentDb Db(int pips = 0)
        {
            var db = Mini();
            db.Classes["goblin"].Plate(pips);
            db.Classes["goblin"].BaseStats.Vitality = 60;
            db.Classes["goblin"].DropTable = null;
            db.Classes["scout"] = new ClassDef { Id = "scout", Name = "Scout", Team = Team.Hero, Tags = { "Humanoid" }, BaseStats = db.Classes["mage"].BaseStats };
            foreach (var (type, strikes) in new[] { ("Dagger", 3), ("Sword", 1) })
            {
                db.Weapons.Types[type] = new WeaponTypeDef { Strikes = strikes };
                db.Items["test_" + type.ToLowerInvariant()] = new ItemDef { Id = "test_" + type.ToLowerInvariant(), Name = type, WeaponType = type };
            }
            db.Passives.Add(new PassiveDef
            {
                Id = "grant_extra_attack", Counters = { "plates", "tough" },
                Support = new SupportDef { Effect = SupportEffect.ExtraStrike, Magnitude = 0.5f, Target = SupportTarget.Attacker, Projectile = "Shuriken", Sfx = "battle.whoosh" },
            });
            db.UiLines[PassiveDef.NameId("grant_extra_attack")] = "Grant Extra Attack";
            return db;
        }

        private static void Lends(ContentDb db, params string[] classes)
        {
            foreach (var c in classes) db.Classes[c].Passives.Add("grant_extra_attack");
        }

        /// <summary>The knight on (2,4) faces the goblin(s) above it; the cleric drops from (2,0) to close the pincer. The
        /// supporters stand beside the knight (mage (3,4), scout (1,4), a second scout (2,5)) or the cleric.</summary>
        private static (BattleState s, List<BattleEvent> ev) Pincer(ContentDb db, StageDef stage, (string, int, int)[] heroes,
            List<Coord> clericPath, string weapon = null, int seed = 7)
        {
            var (s, _) = Battle(db, stage, heroes);
            if (weapon != null) Hero(s, "knight").WeaponId = weapon;
            s.Rng = new Rng(seed);
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = clericPath });
            return (s, ev);
        }

        private static List<AttackEvent> Extras(List<BattleEvent> ev, Unit attacker) =>
            ev.OfType<AttackEvent>().Where(a => a.IsExtra && a.AttackerId == attacker.Id).ToList();

        /// <summary>The events an extra strike caused: from its AttackEvent up to the next AttackEvent.</summary>
        private static List<BattleEvent> Segment(List<BattleEvent> ev, AttackEvent extra)
        {
            int from = ev.IndexOf(extra), to = ev.FindIndex(from + 1, e => e is AttackEvent);
            return ev.GetRange(from, (to < 0 ? ev.Count : to) - from);
        }

        private static bool Missed(List<BattleEvent> seg, Unit attacker) =>
            seg.Any(e => e is DamagedEvent d && d.SourceId == attacker.Id && d.Hit == HitKind.Miss);

        private static string Trace(List<BattleEvent> ev) => string.Join("\n", ev.Select(e => e.ToString()));

        [Test]
        public void One_extra_strike_per_trapped_foe_right_after_the_attackers_own_blow()
        {
            var db = Db();
            Lends(db, "mage");
            var (s, ev) = Pincer(db, Stage(("goblin", 2, 3), ("goblin", 2, 2)),
                new[] { ("knight", 2, 4), ("cleric", 2, 0), ("mage", 3, 4) }, P((2, 1)));
            var knight = Hero(s, "knight");
            var gobs = s.Units.Where(u => u.Def.Id == "goblin").ToList();
            var extras = Extras(ev, knight);
            Assert.That(extras.Select(a => a.TargetId), Is.EquivalentTo(gobs.Select(g => g.Id)), Trace(ev));
            foreach (var x in extras)
            {
                var own = ev.OfType<AttackEvent>().Single(a => !a.IsExtra && a.AttackerId == knight.Id && a.TargetId == x.TargetId);
                Assert.That(ev.IndexOf(own), Is.LessThan(ev.IndexOf(x)), "the extra strike follows the attacker's own blow");
                var between = ev.Skip(ev.IndexOf(own) + 1).Take(ev.IndexOf(x) - ev.IndexOf(own) - 1);
                Assert.That(between.OfType<AttackEvent>().Any(), Is.False, "right after it, before any other blow");
            }
            Assert.That(Extras(ev, Hero(s, "cleric")), Is.Empty, "only the supported attacker strikes again");
            var lent = ev.OfType<SupportActionEvent>().Single(a => a.PassiveId == "grant_extra_attack");
            Assert.That(lent.Capped, Is.False);
            Assert.That(lent.AttackerId, Is.EqualTo(knight.Id));
            Assert.That(s.Units.All(u => u.SupportExtraStrikes == 0), Is.True, "the loan ends with the Blows");
        }

        [Test]
        public void Two_supporters_stack_two_extra_strikes()
        {
            var db = Db();
            Lends(db, "mage", "scout");
            var (s, ev) = Pincer(db, Stage(("goblin", 2, 3)),
                new[] { ("knight", 2, 4), ("cleric", 2, 0), ("mage", 3, 4), ("scout", 1, 4) }, P((2, 1), (2, 2)));
            Assert.That(Extras(ev, Hero(s, "knight")).Count, Is.EqualTo(2), Trace(ev));
            Assert.That(ev.OfType<SupportActionEvent>().Where(a => a.PassiveId == "grant_extra_attack").All(a => !a.Capped), Is.True);
        }

        [Test]
        public void Stacks_cap_at_two_and_the_third_announces_Capped()
        {
            Assert.That(BattleConfig.PassiveMaxExtraStrikes, Is.EqualTo(2));
            var db = Db();
            Lends(db, "mage", "scout");
            db.Classes["ranger"] = new ClassDef { Id = "ranger", Name = "Scout", Team = Team.Hero, Tags = { "Humanoid" }, BaseStats = db.Classes["mage"].BaseStats };
            Lends(db, "ranger");
            var (s, ev) = Pincer(db, Stage(("goblin", 2, 3)),
                new[] { ("knight", 2, 4), ("cleric", 2, 0), ("mage", 3, 4), ("scout", 1, 4), ("ranger", 2, 5) }, P((2, 1), (2, 2)));
            var lent = ev.OfType<SupportActionEvent>().Where(a => a.PassiveId == "grant_extra_attack").ToList();
            Assert.That(lent.Count, Is.EqualTo(3), Trace(ev));
            Assert.That(lent.Count(a => a.Capped), Is.EqualTo(1));
            Assert.That(lent.Last().Capped, Is.True, "the one past the cap");
            Assert.That(Extras(ev, Hero(s, "knight")).Count, Is.EqualTo(2));
        }

        /// <summary>GG-T3539 (GG-T3268's outcome): a ninja lending Grant Extra Attack and a warchief lending Cheer! beside the
        /// knight. Both announce in the Prep phase before any blow, and the knight strikes each trapped goblin twice (its own
        /// blow, then the extra strike), which playback draws as two strokes per foe.</summary>
        [Test]
        public void A_ninja_and_a_warchief_announce_before_the_blows_and_give_two_strikes_per_foe()
        {
            var db = Db();
            db.Passives.Add(new PassiveDef
            {
                Id = "cheer", Counters = { "evasion", "blinded" },
                Support = new SupportDef { Effect = SupportEffect.Accuracy, Magnitude = 15, Target = SupportTarget.Attacker, Projectile = "GoldSparkle", Sfx = "battle.warcry" },
            });
            db.UiLines[PassiveDef.NameId("cheer")] = "Cheer!";
            foreach (var (id, name, passive) in new[] { ("ninja", "Ninja", "grant_extra_attack"), ("warchief", "Warchief", "cheer") })
                db.Classes[id] = new ClassDef { Id = id, Name = name, Team = Team.Hero, Tags = { "Humanoid" }, BaseStats = db.Classes["mage"].BaseStats, Passives = { passive } };
            var (s, ev) = Pincer(db, Stage(("goblin", 2, 3), ("goblin", 2, 2)),
                new[] { ("knight", 2, 4), ("cleric", 2, 0), ("ninja", 3, 4), ("warchief", 1, 4) }, P((2, 1)));
            var knight = Hero(s, "knight");
            int firstBlow = ev.FindIndex(e => e is AttackEvent);
            foreach (var id in new[] { "grant_extra_attack", "cheer" })
            {
                var lent = ev.OfType<SupportActionEvent>().Single(a => a.PassiveId == id);
                Assert.That(lent.AttackerId, Is.EqualTo(knight.Id), id);
                Assert.That(ev.IndexOf(lent), Is.LessThan(firstBlow), id + " announces before the blows\n" + Trace(ev));
            }
            foreach (var gob in s.Units.Where(u => u.Def.Id == "goblin"))
            {
                var strikes = ev.OfType<AttackEvent>().Where(a => a.AttackerId == knight.Id && a.TargetId == gob.Id).ToList();
                Assert.That(strikes.Count, Is.EqualTo(2), Trace(ev));
                Assert.That(strikes.Count(a => a.IsExtra), Is.EqualTo(1), "its own blow, then one extra strike");
                Assert.That(strikes.Last().IsExtra, Is.True);
            }
        }

        /// <summary>GG-T3539: an extra strike draws one stroke of the attacker's look, whatever the weapon's count.</summary>
        [Test]
        public void An_extra_strike_draws_one_stroke_of_the_profile()
        {
            var dagger = new HitFxProfile { Id = "dagger", Motion = HitFxMotion.Thrust, Count = 3, Stagger = 0.06f, Radius = 0.7f, Prefab = "x" };
            var one = dagger.OneStroke();
            Assert.That(one, Is.Not.SameAs(dagger));
            Assert.That(one.Count, Is.EqualTo(1));
            Assert.That(one.Stagger, Is.EqualTo(0f));
            Assert.That((one.Id, one.Motion, one.Radius, one.Prefab), Is.EqualTo((dagger.Id, dagger.Motion, dagger.Radius, dagger.Prefab)), "the same look");
            Assert.That(dagger.Count, Is.EqualTo(3), "the weapon's own profile is untouched");
            Assert.That(dagger.OneStroke(), Is.SameAs(one), "made once");
            var sword = new HitFxProfile { Id = "sword", Count = 1 };
            Assert.That(sword.OneStroke(), Is.SameAs(sword));
        }

        [TestCase("test_dagger")]
        [TestCase("test_sword")]
        public void A_landed_extra_strike_knocks_one_pip_whatever_the_weapon(string weapon)
        {
            var db = Db(6);
            Lends(db, "mage");
            for (int seed = 0; seed < 100; seed++)
            {
                var (s, ev) = Pincer(db, Stage(("goblin", 2, 3)), new[] { ("knight", 2, 4), ("cleric", 2, 0), ("mage", 3, 4) },
                    P((2, 1), (2, 2)), weapon, seed);
                var knight = Hero(s, "knight");
                var x = Extras(ev, knight).Single();
                var seg = Segment(ev, x);
                if (Missed(seg, knight) || ev.Any(e => e is DamagedEvent d && d.SourceId == knight.Id && d.Hit == HitKind.Miss)) continue;
                var pip = seg.OfType<PlateHitEvent>().Single(p => p.AbilityId == Source);
                Assert.That(pip.Amount, Is.EqualTo(1));
                Assert.That(pip.Strikes, Is.EqualTo(1));
                Assert.That(pip.AttackerId, Is.EqualTo(knight.Id));
                Assert.That(pip.Source, Is.EqualTo(PlateSource.Strike));
                int own = weapon == "test_dagger" ? 3 : 1;
                Assert.That(s.Units.Single(u => u.Def.Id == "goblin").PlatePips, Is.EqualTo(6 - own - 1), Trace(ev));
                return;
            }
            Assert.Fail("no seed landed both blows");
        }

        [Test]
        public void A_missed_extra_strike_strips_nothing()
        {
            var db = Db(4);
            Lends(db, "mage");
            for (int seed = 0; seed < 200; seed++)
            {
                var stage = Stage(("goblin", 2, 3));
                foreach (var w in stage.Waves) foreach (var e in w.Enemies) e.Level = 30; // the knight's hit chance at the 5% floor
                var (s, ev) = Pincer(db, stage, new[] { ("knight", 2, 4), ("cleric", 2, 0), ("mage", 3, 4) }, P((2, 1), (2, 2)), null, seed);
                var knight = Hero(s, "knight");
                var x = Extras(ev, knight).SingleOrDefault();
                if (x == null) continue; // the goblin fell first
                var seg = Segment(ev, x);
                if (!Missed(seg, knight)) continue;
                Assert.That(seg.OfType<PlateHitEvent>().Any(), Is.False, Trace(ev));
                Assert.That(ev.OfType<PlateHitEvent>().Any(p => p.AbilityId == Source), Is.False);
                return;
            }
            Assert.Fail("no seed missed the extra strike");
        }

        [Test]
        public void A_flank_extra_strike_goes_to_the_body()
        {
            // The goblin's one plate faces the knight below it; the cleric strikes from behind, and its supporter lends it.
            var db = Db(4);
            Lends(db, "mage");
            for (int seed = 0; seed < 100; seed++)
            {
                var (s, ev) = Pincer(db, Stage(("goblin", 2, 3)), new[] { ("knight", 2, 4), ("cleric", 2, 0), ("mage", 3, 2) },
                    P((2, 1), (2, 2)), null, seed);
                var cleric = Hero(s, "cleric");
                var gob = s.Units.Single(u => u.Def.Id == "goblin");
                var x = Extras(ev, cleric).Single();
                var seg = Segment(ev, x);
                if (Missed(seg, cleric)) continue;
                Assert.That(seg.OfType<PlateHitEvent>().Any(), Is.False, Trace(ev));
                Assert.That(seg.Any(e => e is DamagedEvent d && d.TargetId == gob.Id && d.SourceId == cleric.Id && d.Amount > 0), Is.True);
                Assert.That(ev.OfType<PlateHitEvent>().Any(p => p.AbilityId == Source), Is.False, "nothing reaches the plate from an open side");
                return;
            }
            Assert.Fail("no seed landed the flank extra strike");
        }
    }
}
