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
    /// GG-T3536 (parent GG-T3270): <see cref="AttackEvent.SavedByAccuracy"/> marks a blow that hit only because of the
    /// attacker's Cheer! loan (the same roll without it would have missed), decided at roll time on a clone of the battle
    /// Rng so seeded replays are unchanged, and <see cref="EncounterTelemetry"/> credits it to the Accuracy passive last
    /// lent to that attacker (<see cref="PassiveTally.SavedBlows"/>).
    /// </summary>
    public class CheerSavedTests
    {
        private static BuffDef Blinded() =>
            new BuffDef { Id = "blinded", Name = "Blinded", Kind = BuffKind.Debuff, Unit = DurationUnit.Turns, Duration = 99, AccuracyMultiplier = 0.5f };

        private static PassiveDef Cheer(string id, float points) => new PassiveDef
        {
            Id = id, Counters = { "test" },
            Support = new SupportDef { Effect = SupportEffect.Accuracy, Magnitude = points, Target = SupportTarget.Attacker, Projectile = "Shuriken", Sfx = "battle.whoosh" },
        };

        private sealed class Run
        {
            public BattleState S;
            public List<BattleEvent> Ev;
            public EncounterTelemetry Telemetry;
            public Unit Knight;
        }

        /// <summary>As <c>CheerTests.Pincer</c>: the knight on (1,3) and the cleric dropping onto (3,3) pincer the tank on
        /// (2,3); the mage on (1,4) supports the knight with <paramref name="passives"/>. The knight is Blind (half its hit
        /// chance), so a Cheer! loan has misses to turn into hits.</summary>
        private static Run Pincer(int seed, params string[] passives)
        {
            var db = Mini();
            db.Passives.Add(Cheer("cheer", BattleConfig.PassiveMaxAccuracy));
            db.UiLines[PassiveDef.NameId("cheer")] = "Cheer!";
            db.Classes["mage"].Passives.AddRange(passives);
            var setup = new BattleSetup { Stage = Stage(("tank", 2, 3)), Seed = seed, UnlockedSlots = 5 };
            setup.Party.Add(new HeroSpec { ClassId = "knight", Start = new Coord(1, 3) });
            setup.Party.Add(new HeroSpec { ClassId = "cleric", Start = new Coord(3, 4) });
            setup.Party.Add(new HeroSpec { ClassId = "mage", Start = new Coord(1, 4) });
            var initial = new List<BattleEvent>();
            var s = BattleEngine.Create(db, setup, initial);
            var knight = Hero(s, "knight");
            knight.Buffs.Add(new BuffInstance { Def = Blinded(), Remaining = 99 });
            var t = new EncounterTelemetry(db, setup, s, initial, null, 0);
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((3, 3)) });
            t.Observe(ev, s, 1);
            return new Run { S = s, Ev = ev, Telemetry = t, Knight = knight };
        }

        private static List<AttackEvent> Saved(Run r) => r.Ev.OfType<AttackEvent>().Where(a => a.SavedByAccuracy).ToList();

        private static string Trace(List<BattleEvent> ev) => string.Join("\n", ev.Select(e => e.ToString()));

        /// <summary>The first seed in 1..400 whose pincer has a blow Cheer! saved.</summary>
        private static int SavingSeed()
        {
            for (int seed = 1; seed <= 400; seed++)
                if (Saved(Pincer(seed, "cheer")).Count > 0) return seed;
            return -1;
        }

        [Test]
        public void Some_seed_has_a_blow_Cheer_saved_and_only_the_cheered_attacker_is_marked()
        {
            int seed = SavingSeed();
            Assert.That(seed, Is.GreaterThan(0), "a Blind knight cheered to +40 lands some blow it would have missed");
            var r = Pincer(seed, "cheer");
            foreach (var a in Saved(r))
            {
                Assert.That(a.AttackerId, Is.EqualTo(r.Knight.Id), "only the knight was lent accuracy");
                int at = r.Ev.IndexOf(a);
                var next = r.Ev.Skip(at + 1).FirstOrDefault(e => e is AttackEvent || e is DamagedEvent || e is DodgedEvent);
                Assert.That(next, Is.InstanceOf<DamagedEvent>(), $"a saved blow lands\n{Trace(r.Ev)}");
                Assert.That(((DamagedEvent)next).Hit, Is.Not.EqualTo(HitKind.Miss), Trace(r.Ev));
            }
        }

        [Test]
        public void Without_Cheer_no_blow_is_ever_marked_saved()
        {
            for (int seed = 1; seed <= 200; seed++)
                Assert.That(Saved(Pincer(seed)), Is.Empty, $"seed {seed}");
        }

        [Test]
        public void A_seed_replays_identically_and_the_check_does_not_advance_the_battle_Rng()
        {
            int seed = SavingSeed();
            Assert.That(seed, Is.GreaterThan(0));
            var a = Pincer(seed, "cheer");
            var b = Pincer(seed, "cheer");
            Assert.That(Trace(b.Ev), Is.EqualTo(Trace(a.Ev)));
            Assert.That(b.Ev.OfType<AttackEvent>().Select(e => e.SavedByAccuracy), Is.EqualTo(a.Ev.OfType<AttackEvent>().Select(e => e.SavedByAccuracy)));
            Assert.That(b.S.Rng.NextUInt(), Is.EqualTo(a.S.Rng.NextUInt()), "the same Rng state after the pincer");
        }

        [Test]
        public void Telemetry_credits_each_saved_blow_to_the_Cheer_passive_lent_to_its_attacker()
        {
            int seed = SavingSeed();
            Assert.That(seed, Is.GreaterThan(0));
            var r = Pincer(seed, "cheer");
            var record = r.Telemetry.Build(r.S, 2);
            Assert.That(record.Passives, Is.Not.Null);
            Assert.That(record.Passives["cheer"].Grants, Is.EqualTo(1));
            Assert.That(record.Passives["cheer"].SavedBlows, Is.EqualTo(Saved(r).Count).And.GreaterThan(0));
        }
    }
}
