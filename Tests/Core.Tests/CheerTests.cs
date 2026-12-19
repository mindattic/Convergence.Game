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
    /// GG-T3264 (epic GG-T3238 decision 9): the Accuracy passive (Cheer!) lends its attacker accuracy points for this
    /// pincer's blows. Each point adds to the hit% (still capped at 95) after Blind's cut, so it offsets Blind, and comes
    /// off the defender's Evasion band before the dodge test. Several add, capped at
    /// <see cref="BattleConfig.PassiveMaxAccuracy"/> (the loan that runs into the cap announces Capped); the loan is gone
    /// once the attackers have struck. The roll keeps its single Rng draw, so seeds replay.
    /// </summary>
    public class CheerTests
    {
        private static BuffDef Evasive(float points) =>
            new BuffDef { Id = "evasive", Name = "Evasive", Kind = BuffKind.Buff, Unit = DurationUnit.Turns, Duration = 99, EvasionBonus = points };

        private static BuffDef Blinded() =>
            new BuffDef { Id = "blinded", Name = "Blinded", Kind = BuffKind.Debuff, Unit = DurationUnit.Turns, Duration = 99, AccuracyMultiplier = 0.5f };

        private static (BattleState s, Unit knight, Unit tank) Duel()
        {
            var db = Mini();
            var (s, _) = Battle(db, Stage(("tank", 0, 0)), ("knight", 5, 7), ("cleric", 4, 7));
            return (s, Hero(s, "knight"), s.Units.First(u => u.Def.Id == "tank"));
        }

        /// <summary>One roll from a fresh <c>Rng(seed)</c> with <paramref name="lent"/> accuracy, and the Rng's next value
        /// after it (to show the draw count is the same).</summary>
        private static (HitKind hit, bool dodged, uint next) Roll(Unit k, Unit t, int seed, float lent, bool dodgeable = false)
        {
            var rng = new Rng(seed);
            k.SupportAccuracy = lent;
            var hit = Formulas.RollHit(k, t, rng, dodgeable, out bool dodged);
            k.SupportAccuracy = 0f;
            return (hit, dodged, rng.NextUInt());
        }

        // ── the roll ──

        [Test]
        public void A_seeded_roll_that_misses_without_Cheer_hits_with_it_and_the_Rng_stream_is_unchanged()
        {
            var (_, k, tank) = Duel();
            int turned = -1;
            for (int seed = 1; seed <= 2000; seed++)
            {
                var without = Roll(k, tank, seed, 0f);
                var with = Roll(k, tank, seed, 15f);
                Assert.That(with.next, Is.EqualTo(without.next), $"seed {seed}: one draw either way");
                if (without.hit != HitKind.Miss) Assert.That(with.hit, Is.Not.EqualTo(HitKind.Miss), $"seed {seed}: Cheer! never turns a hit into a miss");
                if (without.hit == HitKind.Miss && with.hit != HitKind.Miss && turned < 0) turned = seed;
            }
            Assert.That(turned, Is.GreaterThan(0), "some seed misses without Cheer! and hits with it");
            // And it replays: the same seed gives the same answer again.
            Assert.That(Roll(k, tank, turned, 0f).hit, Is.EqualTo(HitKind.Miss));
            Assert.That(Roll(k, tank, turned, 15f).hit, Is.Not.EqualTo(HitKind.Miss));
        }

        [Test]
        public void Cheer_offsets_Blind()
        {
            var (_, k, tank) = Duel();
            int Hits(float lent) { int h = 0; for (int seed = 1; seed <= 3000; seed++) if (Roll(k, tank, seed, lent).hit != HitKind.Miss) h++; return h; }
            int clear = Hits(0f);
            k.Buffs.Add(new BuffInstance { Def = Blinded(), Remaining = 99 });
            Assert.That(k.IsBlinded, Is.True);
            int blind = Hits(0f);
            int cheered = Hits(BattleConfig.PassiveMaxAccuracy);
            Assert.That(blind, Is.LessThan(clear), "Blind cuts the hit chance");
            Assert.That(cheered, Is.GreaterThan(blind), $"Cheer! offsets Blind: {cheered} vs blind {blind} (clear {clear})");
            for (int seed = 1; seed <= 3000; seed++)
                if (Roll(k, tank, seed, 0f).hit != HitKind.Miss)
                    Assert.That(Roll(k, tank, seed, 15f).hit, Is.Not.EqualTo(HitKind.Miss), $"seed {seed}");
        }

        [Test]
        public void Cheer_is_taken_off_the_defenders_Evasion_band()
        {
            var (_, k, tank) = Duel();
            tank.Buffs.Add(new BuffInstance { Def = Evasive(30), Remaining = 99 });
            float evasion = Formulas.Evasion(tank);
            Assert.That(evasion, Is.GreaterThan(20f));
            int dodgedBare = 0, dodgedCheered = 0, dodgedFull = 0;
            for (int seed = 1; seed <= 3000; seed++)
            {
                if (Roll(k, tank, seed, 0f, dodgeable: true).dodged) dodgedBare++;
                if (Roll(k, tank, seed, 15f, dodgeable: true).dodged) dodgedCheered++;
                if (Roll(k, tank, seed, BattleConfig.PassiveMaxAccuracy, dodgeable: true).dodged) dodgedFull++;
            }
            Assert.That(dodgedBare, Is.GreaterThan(0));
            Assert.That(dodgedCheered, Is.LessThan(dodgedBare), "15 points narrow the dodge band");
            Assert.That(dodgedFull, Is.EqualTo(0), $"40 points cover {evasion:0} Evasion entirely");
        }

        [Test]
        public void The_roll_never_reads_more_than_the_cap_and_never_passes_95()
        {
            var (_, k, tank) = Duel();
            for (int seed = 1; seed <= 2000; seed++)
            {
                Assert.That(Roll(k, tank, seed, 500f).hit, Is.EqualTo(Roll(k, tank, seed, BattleConfig.PassiveMaxAccuracy).hit), $"seed {seed}: capped at 40");
            }
            int misses = 0;
            for (int seed = 1; seed <= 4000; seed++) if (Roll(k, tank, seed, BattleConfig.PassiveMaxAccuracy).hit == HitKind.Miss) misses++;
            Assert.That(misses, Is.GreaterThan(0), "hit% stays capped at 95: some rolls still miss");
        }

        // ── the passive in a pincer ──

        private static PassiveDef Cheer(string id, float points) => new PassiveDef
        {
            Id = id, Counters = { "test" },
            Support = new SupportDef { Effect = SupportEffect.Accuracy, Magnitude = points, Target = SupportTarget.Attacker, Projectile = "Shuriken", Sfx = "battle.whoosh" },
        };

        /// <summary>The knight on (1,3) and the cleric dropping onto (3,3) pincer the tank on (2,3); the mage on (1,4)
        /// supports the knight with the passives <paramref name="passives"/> names.</summary>
        private static (BattleState s, List<BattleEvent> ev) Pincer(params string[] passives)
        {
            var db = Mini();
            db.Passives.Add(Cheer("cheer", 15f));
            db.Passives.Add(Cheer("big_cheer", 30f));
            db.UiLines[PassiveDef.NameId("cheer")] = "Cheer!";
            db.UiLines[PassiveDef.NameId("big_cheer")] = "Big Cheer!";
            db.Classes["mage"].Passives.AddRange(passives);
            var setup = new BattleSetup { Stage = Stage(("tank", 2, 3)), Seed = 7, UnlockedSlots = 5 };
            setup.Party.Add(new HeroSpec { ClassId = "knight", Start = new Coord(1, 3) });
            setup.Party.Add(new HeroSpec { ClassId = "cleric", Start = new Coord(3, 4) });
            setup.Party.Add(new HeroSpec { ClassId = "mage", Start = new Coord(1, 4) });
            var s = BattleEngine.Create(db, setup, new List<BattleEvent>());
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((3, 3)) });
            return (s, ev);
        }

        private static string Trace(List<BattleEvent> ev) => string.Join("\n", ev.Select(e => e.ToString()));

        [Test]
        public void Cheer_is_lent_to_the_attacker_in_Prep_and_the_loan_is_gone_after_the_pincer()
        {
            var (s, ev) = Pincer("cheer");
            var knight = Hero(s, "knight");
            var act = ev.OfType<SupportActionEvent>().Single(a => a.PassiveId == "cheer");
            Assert.That(act.Effect, Is.EqualTo(SupportEffect.Accuracy), Trace(ev));
            Assert.That(act.AttackerId, Is.EqualTo(knight.Id));
            Assert.That(act.Targets, Is.EqualTo(new[] { knight.Id }));
            Assert.That(act.Amount, Is.EqualTo(15f).Within(1e-4));
            Assert.That(act.Capped, Is.False);
            Assert.That(act.Step, Is.EqualTo(1));
            Assert.That(ev.IndexOf(act), Is.LessThan(ev.FindIndex(e => e is AttackEvent)), "lent before the blows");
            Assert.That(s.Units.All(u => u.SupportAccuracy == 0f), Is.True, "the loan ends with the pincer");
        }

        [Test]
        public void Two_cheers_stack_to_the_cap_of_40_and_the_one_that_runs_into_it_is_Capped()
        {
            var (s, ev) = Pincer("big_cheer", "cheer");
            var lent = ev.OfType<SupportActionEvent>().Where(a => a.PassiveId != null).ToList();
            Assert.That(lent.Select(a => a.PassiveId), Is.EqualTo(new[] { "big_cheer", "cheer" }), Trace(ev));
            Assert.That(lent[0].Capped, Is.False, "30 fits under 40");
            Assert.That(lent[1].Capped, Is.True, "30 + 15 runs past 40");
            Assert.That(BattleConfig.PassiveMaxAccuracy, Is.EqualTo(40f));
            Assert.That(s.Units.All(u => u.SupportAccuracy == 0f), Is.True, "the loan ends with the pincer");
        }
    }
}
