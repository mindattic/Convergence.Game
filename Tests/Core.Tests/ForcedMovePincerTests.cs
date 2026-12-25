using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Bot;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3388 (<see cref="PushPincer"/>): a foe the party forces between two heroes is pincered at once, as a
    /// chain from the push. The knight acts; the cleric and the mage are the two sides.</summary>
    public class ForcedMovePincerTests
    {
        private static AbilityDef Skill(string id) => new AbilityDef
        {
            Id = id, Name = id, Kind = AbilityKind.Skill, BaseDamage = 1, DamageType = DamageType.Physical,
            Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly,
        };

        private static ContentDb Db()
        {
            var db = Mini();
            var bash = Skill("bash"); bash.Knockback = 2; bash.AdjacentOnly = true;
            var hook = Skill("hook"); hook.Pull = 3;
            var fleche = Skill("fleche"); fleche.SwapsPlaces = true; fleche.AdjacentOnly = true;
            var blink = Skill("blink"); blink.SwapsPlaces = true; blink.MaxRange = 3; blink.BaseDamage = 0;
            var sunder = Skill("sunder"); sunder.SunderPips = 3; sunder.AdjacentOnly = true;
            foreach (var a in new[] { bash, hook, fleche, blink, sunder }) db.Abilities[a.Id] = a;
            return db;
        }

        private static Unit Tank(BattleState s) => s.Units.Single(u => u.Def.Id == "tank");

        private static List<BattleEvent> Use(BattleState s, string ability, Unit target)
        {
            var k = Hero(s, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = ability };
            k.ActedThisWindow = false;
            return BattleEngine.Apply(s, new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = target.Pos });
        }

        private static List<PincerFormedEvent> HeroPincers(List<BattleEvent> ev) =>
            ev.OfType<PincerFormedEvent>().Where(p => p.Team == Team.Hero).ToList();

        private static void AssertPushPincer(BattleState s, List<BattleEvent> ev, Unit foe, Coord at)
        {
            var p = HeroPincers(ev).Single();
            Assert.That(p.Opponents, Is.EqualTo(new[] { foe.Id }));
            Assert.That(p.OpponentsAt[0].At, Is.EqualTo(at));
            Assert.That(new[] { p.Attacker1, p.Attacker2 }, Is.EquivalentTo(new[] { Hero(s, "cleric").Id, Hero(s, "mage").Id }));
            Assert.That(p.ByPush, Is.True);
            Assert.That(p.ChainIndex, Is.EqualTo(1), "the push is the chain's first link");
            int moved = ev.FindLastIndex(ev.IndexOf(p), e => e is DisplacedEvent d && d.UnitId == foe.Id);
            int called = ev.FindIndex(e => e is AnnounceEvent a && a.Id == "push-pincer" && a.UnitId == foe.Id);
            Assert.That(moved, Is.GreaterThanOrEqualTo(0));
            Assert.That(called, Is.InRange(moved, ev.IndexOf(p)), "moved, called, then pincered");
            AssertInvariants(s);
        }

        private static (BattleState s, Unit tank) Bash(bool bothSides = true)
        {
            var mage = bothSides ? ("mage", 3, 2) : ("mage", 5, 7);
            var (s, _) = Battle(Db(), Stage(("tank", 2, 4)), ("knight", 2, 5), ("cleric", 1, 2), mage);
            return (s, Tank(s));
        }

        [Test]
        public void A_knockback_between_two_heroes_fires_a_pincer()
        {
            var (s, tank) = Bash();
            AssertPushPincer(s, Use(s, "bash", tank), tank, new Coord(2, 2));
        }

        [Test]
        public void A_pull_between_two_heroes_fires_a_pincer()
        {
            var (s, _) = Battle(Db(), Stage(("tank", 2, 1)), ("knight", 2, 5), ("cleric", 1, 4), ("mage", 3, 4));
            AssertPushPincer(s, Use(s, "hook", Tank(s)), Tank(s), new Coord(2, 4));
        }

        [TestCase("fleche")]
        [TestCase("blink")]
        public void A_swap_between_two_heroes_fires_one_pincer(string swap)
        {
            var (s, _) = Battle(Db(), Stage(("tank", 2, 3)), ("knight", 2, 4), ("cleric", 1, 4), ("mage", 3, 4));
            AssertPushPincer(s, Use(s, swap, Tank(s)), Tank(s), new Coord(2, 4));
        }

        [Test]
        public void A_broken_plates_shove_between_two_heroes_fires_a_pincer()
        {
            var db = Db();
            db.Classes["tank"].Plates = new List<PlateDef> { new PlateDef { Side = PlateSide.Front, Pips = 3 } };
            var (s, _) = Battle(db, Stage(("tank", 2, 3)), ("knight", 2, 4), ("cleric", 1, 2), ("mage", 3, 2));
            var tank = Tank(s);
            tank.Facing = new Coord(0, 1);
            AssertPushPincer(s, Use(s, "sunder", tank), tank, new Coord(2, 2));
        }

        [Test]
        public void No_pincer_when_one_side_is_empty()
        {
            var (s, tank) = Bash(bothSides: false);
            var ev = Use(s, "bash", tank);
            Assert.That(ev.OfType<DisplacedEvent>().Any(d => d.UnitId == tank.Id), Is.True);
            Assert.That(HeroPincers(ev), Is.Empty);
            Assert.That(ev.OfType<AnnounceEvent>().Any(a => a.Id == "push-pincer"), Is.False);
        }

        [Test]
        public void A_foe_that_was_flanked_but_not_moved_is_left_alone()
        {
            var (s, _) = Battle(Db(), Stage(("tank", 2, 4), ("goblin", 4, 6)), ("knight", 2, 5), ("cleric", 3, 6), ("mage", 5, 6));
            Assert.That(HeroPincers(Use(s, "bash", Tank(s))), Is.Empty);
        }

        [Test]
        public void It_scores_as_a_chain_link_and_uses_up_nobodys_turn()
        {
            var (s, tank) = Bash();
            var ev = Use(s, "bash", tank);
            var kinds = ev.OfType<ComboChangedEvent>().Select(c => c.Kind).ToList();
            Assert.That(kinds, Does.Contain(ComboKind.ChainLink));
            Assert.That(kinds, Does.Not.Contain(ComboKind.Pincer));
            Assert.That(Hero(s, "cleric").ActedThisWindow, Is.False);
            Assert.That(Hero(s, "mage").ActedThisWindow, Is.False);
        }

        [Test]
        public void The_same_push_always_plays_the_same_way()
        {
            string Run()
            {
                var (s, tank) = Bash();
                return string.Join("|", Use(s, "bash", tank).Select(e => e.ToString()));
            }
            Assert.That(Run(), Is.EqualTo(Run()));
        }

        [Test]
        public void The_bot_values_a_push_that_closes_a_pincer_and_looking_moves_nothing()
        {
            var (s, tank) = Bash();
            var bash = s.Content.Ability("bash");
            Assert.That(PushPincer.Value(s, Hero(s, "knight"), bash, tank.Pos), Is.EqualTo(PushPincer.TrappedValue));
            Assert.That(tank.Pos, Is.EqualTo(new Coord(2, 4)));
            var (open, far) = Bash(bothSides: false);
            Assert.That(PushPincer.Value(open, Hero(open, "knight"), bash, far.Pos), Is.EqualTo(0f));
        }
    }
}
