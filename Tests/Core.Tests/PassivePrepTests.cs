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
    /// GG-T3502 (runtime GG-T3261, §1.2.3 "Supporter passives", §1.2.4): in the Prep phase every supporter (A's then B's,
    /// never an attacker) lends its class's passives in list order before the Prep supports, each announcement numbered
    /// Step 1..n; a passive with nothing to do still announces, Capped; the bond scales only Aura (and Accuracy); a Status
    /// passive at magnitude 1 lands certain with no Rng draw; steadfast wards and lifts frightened; a Duo keeps the passives.
    /// No shipped class names passives in these fixtures: each test sets <see cref="ClassDef.Passives"/> itself.
    /// </summary>
    public class PassivePrepTests
    {
        private static readonly string[] PassiveIds = { "purify", "aura_well", "mark_weakness", "steady_nerves", "spook" };

        private static PassiveDef Passive(string id, SupportEffect e, float magnitude, string buff = null) => new PassiveDef
        {
            Id = id, Counters = { "test" },
            Support = new SupportDef { Effect = e, Magnitude = magnitude, Buff = buff, Target = SupportTarget.Attacker, Projectile = "Shuriken", Sfx = "battle.whoosh" },
        };

        /// <summary>Mini plus the shipped passives' shapes (purify, aura_well, mark_weakness, steady_nerves), a test-only
        /// "spook" (frightens the attacker, to try steadfast's ward) and the buffs they use. No class lends a passive yet.</summary>
        private static ContentDb Db()
        {
            var db = Mini();
            db.Classes["scout"] = new ClassDef { Id = "scout", Name = "Scout", Team = Team.Hero, Tags = { "Humanoid" }, BaseStats = db.Classes["knight"].BaseStats };
            db.Buffs["ward"] = new BuffDef { Id = "ward", Name = "Ward", Kind = BuffKind.Buff, Unit = DurationUnit.Turns, Duration = 2, IncomingDamageMultiplier = 0.7f };
            db.Buffs["marked"] = new BuffDef { Id = "marked", Name = "Marked", Kind = BuffKind.Debuff, Unit = DurationUnit.Turns, Duration = 2, Stacking = BuffStacking.Refresh, IncomingDamageMultiplier = 1.15f, Cancels = new List<string> { "protection", "ward" } };
            db.Buffs["steadfast"] = new BuffDef { Id = "steadfast", Name = "Steadfast", Kind = BuffKind.Buff, Unit = DurationUnit.Turns, Duration = 2, Stacking = BuffStacking.Refresh, Braces = true, Wards = new List<string> { "frightened", "sleep" } };
            // A plain debuff under frightened's id: Wards match by id, and a real Frightens status would make the knight flee.
            db.Buffs["frightened"] = new BuffDef { Id = "frightened", Name = "Frightened", Kind = BuffKind.Debuff, Unit = DurationUnit.Turns, Duration = 2, Stacking = BuffStacking.Refresh };
            db.Buffs["poisoned"] = new BuffDef { Id = "poisoned", Name = "Poisoned", Kind = BuffKind.Debuff, Unit = DurationUnit.Ticks, Duration = 6, DamagePerTick = 1 };
            db.Passives.Add(Passive("purify", SupportEffect.Cleanse, 0f));
            db.Passives.Add(Passive("aura_well", SupportEffect.AbilityCurrency, 20f));
            db.Passives.Add(Passive("mark_weakness", SupportEffect.Status, 1f, "marked"));
            db.Passives.Add(Passive("steady_nerves", SupportEffect.Buff, 0f, "steadfast"));
            db.Passives.Add(Passive("spook", SupportEffect.Buff, 0f, "frightened"));
            foreach (var id in PassiveIds) db.UiLines[PassiveDef.NameId(id)] = "Name of " + id;
            return db;
        }

        /// <summary>The knight on (1,3) and the cleric dropping from (3,4) onto (3,3) pincer the tank on (2,3). The mage on
        /// (1,4) supports the knight; with <paramref name="scout"/> a scout on (4,3) supports the cleric.</summary>
        private static (BattleState s, List<BattleEvent> ev) Pincer(System.Action<ContentDb> tweak, System.Action<BattleState> before = null,
            bool scout = false, int seed = 7, int? knightMageTier = null)
        {
            var db = Db();
            tweak?.Invoke(db);
            var setup = new BattleSetup { Stage = Stage(("tank", 2, 3)), Seed = seed, UnlockedSlots = 5 };
            if (knightMageTier.HasValue) setup.Cohesion["knight|mage"] = knightMageTier.Value;
            setup.Party.Add(new HeroSpec { ClassId = "knight", Start = new Coord(1, 3) });
            setup.Party.Add(new HeroSpec { ClassId = "cleric", Start = new Coord(3, 4) });
            setup.Party.Add(new HeroSpec { ClassId = "mage", Start = new Coord(1, 4) });
            if (scout) setup.Party.Add(new HeroSpec { ClassId = "scout", Start = new Coord(4, 3) });
            var s = BattleEngine.Create(db, setup, new List<BattleEvent>());
            before?.Invoke(s);
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((3, 3)) });
            return (s, ev);
        }

        private static Unit Tank(BattleState s) => s.Units.First(u => u.Def.Id == "tank");

        private static List<SupportActionEvent> Lent(List<BattleEvent> ev) => ev.OfType<SupportActionEvent>().Where(a => a.PassiveId != null).ToList();

        private static SupportActionEvent Lent(List<BattleEvent> ev, string passive) => ev.OfType<SupportActionEvent>().Single(a => a.PassiveId == passive);

        private static string Trace(List<BattleEvent> ev) => string.Join("\n", ev.Select(e => e.ToString()));

        private static void Wear(BattleState s, Unit u, string buff) => u.Buffs.Add(new BuffInstance { Def = s.Content.TryBuff(buff), Remaining = 2 });

        // ── order and Step ──

        [Test]
        public void Passives_come_first_A_supporters_then_B_supporters_then_the_Prep_supports_numbered_1_to_n()
        {
            var (s, ev) = Pincer(db =>
            {
                db.Classes["mage"].Passives.AddRange(new[] { "purify", "aura_well" });
                db.Classes["scout"].Passives.Add("mark_weakness");
                db.Classes["knight"].Passives.Add("steady_nerves"); // an attacker never lends its passives
                db.Classes["cleric"].Passives.Add("steady_nerves");
                db.Classes["mage"].Support = new SupportDef { Effect = SupportEffect.Crit, Magnitude = 0.3f, Range = 1, Label = "Focus" };
            }, scout: true);
            var formed = ev.OfType<PincerFormedEvent>().First();
            var mage = Hero(s, "mage"); var scout = Hero(s, "scout");
            Assert.That(formed.Supporters, Is.EquivalentTo(new[] { mage.Id, scout.Id }), Trace(ev));

            // The expected passive beats: each supporter in the pincer's order (A's then B's), its passives in list order.
            var expected = new List<(int, string)>();
            foreach (var id in formed.Supporters)
                foreach (var p in s.Units.First(u => u.Id == id).Def.Passives) expected.Add((id, p));
            var lent = Lent(ev);
            Assert.That(lent.Select(a => (a.SupporterId, a.PassiveId)), Is.EqualTo(expected), Trace(ev));
            Assert.That(lent.Any(a => a.SupporterId == Hero(s, "knight").Id || a.SupporterId == Hero(s, "cleric").Id), Is.False, "attackers lend nothing");
            int firstB = lent.FindIndex(a => a.AttackerId == formed.Attacker2);
            Assert.That(firstB, Is.GreaterThan(0), "A's supporter lends first");
            Assert.That(lent.Skip(firstB).All(a => a.AttackerId == formed.Attacker2), Is.True, "then B's, never interleaved");
            foreach (var a in lent)
            {
                Assert.That(a.AttackerId, Is.EqualTo(a.SupporterId == mage.Id ? Hero(s, "knight").Id : Hero(s, "cleric").Id), a.ToString());
                Assert.That(a.Label, Is.EqualTo("Name of " + a.PassiveId), "the cut-in reads the passive's name");
            }

            // Then the Prep support (the mage's Crit loan), all numbered 1..n; the follow-up scout strike sits outside Prep.
            var crit = ev.OfType<SupportActionEvent>().Single(a => a.Effect == SupportEffect.Crit);
            var prep = lent.Concat(new[] { crit }).ToList();
            Assert.That(prep.Select(a => ev.IndexOf(a)), Is.Ordered, "passives before the Prep supports");
            Assert.That(prep.Select(a => a.Step), Is.EqualTo(Enumerable.Range(1, prep.Count)), Trace(ev));
            Assert.That(crit.PassiveId, Is.Null);
            foreach (var other in ev.OfType<SupportActionEvent>().Except(prep))
                Assert.That(other.Step, Is.EqualTo(0), "outside the Prep phase: " + other);
        }

        [Test]
        public void Passives_are_lent_before_a_crit_loan_and_before_the_blows()
        {
            var (s, ev) = Pincer(db =>
            {
                db.Classes["mage"].Passives.Add("mark_weakness");
                db.Classes["mage"].Support = new SupportDef { Effect = SupportEffect.Crit, Magnitude = 0.3f, Range = 1 };
            });
            var mark = Lent(ev, "mark_weakness");
            var crit = ev.OfType<SupportActionEvent>().Single(a => a.Effect == SupportEffect.Crit);
            Assert.That(ev.IndexOf(mark), Is.LessThan(ev.IndexOf(crit)), Trace(ev));
            Assert.That(mark.Step, Is.EqualTo(1));
            Assert.That(crit.Step, Is.EqualTo(2));
            int marked = ev.FindIndex(e => e is BuffAppliedEvent b && b.BuffId == "marked" && b.UnitId == Tank(s).Id);
            Assert.That(marked, Is.GreaterThan(ev.IndexOf(mark)));
            Assert.That(marked, Is.LessThan(ev.FindIndex(e => e is AttackEvent)), "the mark is on before the attackers strike");
            Assert.That(s.Units.All(u => u.SupportCritBonus == 0f), Is.True, "the crit loan still ends with the pincer");
        }

        // ── Capped ──

        [Test]
        public void Purify_with_nothing_to_cleanse_still_announces_capped()
        {
            var (s, ev) = Pincer(db => db.Classes["mage"].Passives.Add("purify"));
            var act = Lent(ev, "purify");
            Assert.That(act.Capped, Is.True, act.ToString());
            Assert.That(act.Targets, Is.EqualTo(new[] { Hero(s, "knight").Id }));
            Assert.That(act.Step, Is.EqualTo(1));
        }

        [Test]
        public void Purify_cleanses_a_worn_debuff_and_is_not_capped()
        {
            var (s, ev) = Pincer(db => db.Classes["mage"].Passives.Add("purify"), st => Wear(st, Hero(st, "knight"), "poisoned"));
            var act = Lent(ev, "purify");
            Assert.That(act.Capped, Is.False, act.ToString());
            Assert.That(ev.Any(e => e is BuffRemovedEvent r && r.UnitId == Hero(s, "knight").Id && r.BuffId == "poisoned" && r.Reason == "cleansed"), Is.True, Trace(ev));
            Assert.That(Hero(s, "knight").Buffs.Any(b => b.Def.Id == "poisoned"), Is.False);
        }

        [Test]
        public void An_aura_passive_with_the_meter_full_still_announces_capped()
        {
            var (_, full) = Pincer(db => db.Classes["mage"].Passives.Add("aura_well"), AbilityCurrencyFull);
            Assert.That(Lent(full, "aura_well").Capped, Is.True);
            var (_, room) = Pincer(db => db.Classes["mage"].Passives.Add("aura_well"));
            Assert.That(Lent(room, "aura_well").Capped, Is.False);
        }

        // ── the bond ──

        [Test]
        public void A_tier_4_bond_scales_only_the_aura_passive()
        {
            void Kit(ContentDb db) => db.Classes["mage"].Passives.AddRange(new[] { "aura_well", "mark_weakness", "steady_nerves" });
            var (_, plain) = Pincer(Kit);
            var (_, three) = Pincer(Kit, knightMageTier: BattleConfig.BondedSupportTier - 1);
            var (_, four) = Pincer(Kit, knightMageTier: BattleConfig.BondedSupportTier);
            Assert.That(Lent(plain, "aura_well").Amount, Is.EqualTo(20f).Within(1e-4));
            Assert.That(Lent(three, "aura_well").Amount, Is.EqualTo(20f).Within(1e-4));
            Assert.That(Lent(four, "aura_well").Amount, Is.EqualTo(20f * (1f + BattleConfig.BondedSupportBonus)).Within(1e-4));
            Assert.That(Lent(four, "aura_well").BondTier, Is.EqualTo(BattleConfig.BondedSupportTier));
            foreach (var id in new[] { "mark_weakness", "steady_nerves" })
            {
                Assert.That(Lent(four, id).Amount, Is.EqualTo(Lent(plain, id).Amount).Within(1e-6), id + ": the bond leaves it be");
                Assert.That(Lent(four, id).BondTier, Is.EqualTo(BattleConfig.BondedSupportTier), id);
            }
            Assert.That(Lent(four, "mark_weakness").Amount, Is.EqualTo(1f), "certain, never past 1");
        }

        // ── mark_weakness ──

        [Test]
        public void Mark_weakness_lands_marked_on_every_trapped_foe_every_time_without_drawing_from_the_Rng()
        {
            for (int seed = 1; seed <= 10; seed++)
            {
                var (s, ev) = Pincer(db => db.Classes["mage"].Passives.Add("mark_weakness"), seed: seed);
                var (b, bev) = Pincer(null, seed: seed);
                var act = Lent(ev, "mark_weakness");
                Assert.That(act.Effect, Is.EqualTo(SupportEffect.Status));
                Assert.That(act.BuffId, Is.EqualTo("marked"));
                Assert.That(act.Targets, Is.EqualTo(new[] { Tank(s).Id }), "it marks the trapped foe");
                Assert.That(ev.Any(e => e is BuffAppliedEvent ap && ap.BuffId == "marked" && ap.UnitId == Tank(s).Id), Is.True, $"seed {seed}: certain");
                // No draw: the blows roll the same hits as without the passive, and the Rng ends in the same place.
                Assert.That(ev.OfType<DamagedEvent>().Select(d => (d.SourceId, d.TargetId, d.Hit)),
                    Is.EqualTo(bev.OfType<DamagedEvent>().Select(d => (d.SourceId, d.TargetId, d.Hit))), $"seed {seed}");
                Assert.That(s.Rng.Clone().NextUInt(), Is.EqualTo(b.Rng.Clone().NextUInt()), $"seed {seed}: no Rng draw");
            }
        }

        [Test]
        public void Marked_cancels_the_trapped_foes_protection_and_ward()
        {
            var (s, ev) = Pincer(db => db.Classes["mage"].Passives.Add("mark_weakness"), st =>
            {
                Wear(st, Tank(st), "protection");
                Wear(st, Tank(st), "ward");
            });
            var tank = Tank(s);
            foreach (var gone in new[] { "protection", "ward" })
                Assert.That(ev.Any(e => e is BuffRemovedEvent r && r.UnitId == tank.Id && r.BuffId == gone && r.Reason == "cancelled by marked"), Is.True, gone + "\n" + Trace(ev));
            Assert.That(tank.Buffs.Any(b => b.Def.Id == "protection" || b.Def.Id == "ward"), Is.False);
        }

        // ── steadfast ──

        [Test]
        public void Steadfast_lifts_a_worn_frightened()
        {
            var (s, ev) = Pincer(db => db.Classes["mage"].Passives.Add("steady_nerves"), st => Wear(st, Hero(st, "knight"), "frightened"));
            var knight = Hero(s, "knight");
            var act = Lent(ev, "steady_nerves");
            Assert.That(act.BuffId, Is.EqualTo("steadfast"));
            Assert.That(act.Capped, Is.False);
            Assert.That(ev.Any(e => e is BuffRemovedEvent r && r.UnitId == knight.Id && r.BuffId == "frightened" && r.Reason == "warded by steadfast"), Is.True, Trace(ev));
            Assert.That(ev.Any(e => e is BuffAppliedEvent ap && ap.UnitId == knight.Id && ap.BuffId == "steadfast"), Is.True);
            Assert.That(knight.Buffs.Any(b => b.Def.Id == "frightened"), Is.False);
        }

        [Test]
        public void Steadfast_wards_frightened_with_the_immune_callout()
        {
            var (s, ev) = Pincer(db => db.Classes["mage"].Passives.AddRange(new[] { "steady_nerves", "spook" }));
            var knight = Hero(s, "knight");
            int spook = ev.IndexOf(Lent(ev, "spook"));
            Assert.That(spook, Is.GreaterThan(ev.IndexOf(Lent(ev, "steady_nerves"))));
            Assert.That(ev.Skip(spook).Any(e => e is AnnounceEvent a && a.Id == "immune" && a.UnitId == knight.Id), Is.True, Trace(ev));
            Assert.That(ev.Any(e => e is BuffAppliedEvent ap && ap.UnitId == knight.Id && ap.BuffId == "frightened"), Is.False, "refused");
            Assert.That(knight.Buffs.Any(b => b.Def.Id == "frightened"), Is.False);

            // Without steadfast the same passive frightens: the ward, not the fixture, refused it.
            var (s2, ev2) = Pincer(db => db.Classes["mage"].Passives.Add("spook"));
            Assert.That(ev2.Any(e => e is BuffAppliedEvent ap && ap.UnitId == Hero(s2, "knight").Id && ap.BuffId == "frightened"), Is.True, Trace(ev2));
        }

        // ── Duo ──

        [Test]
        public void A_duo_supporter_still_lends_its_passives_before_the_duo_support()
        {
            var (s, ev) = Pincer(db =>
            {
                db.Classes["mage"].Passives.Add("purify");
                db.Classes["mage"].Support = new SupportDef { Effect = SupportEffect.Crit, Magnitude = 0.3f, Range = 1, Label = "Focus" };
                db.Duos.Add(new DuoDef
                {
                    Id = "km", Pair = { "knight", "mage" }, Tier = DuoDef.TopTier,
                    Support = new SupportDef { Effect = SupportEffect.Haste, Magnitude = 1f, Label = "Twin Step" },
                });
            }, knightMageTier: DuoDef.TopTier);
            var mage = Hero(s, "mage");
            var purify = Lent(ev, "purify");
            Assert.That(purify.SupporterId, Is.EqualTo(mage.Id));
            var duo = ev.OfType<SupportActionEvent>().Single(a => a.SupporterId == mage.Id && a.PassiveId == null);
            Assert.That(duo.Effect, Is.EqualTo(SupportEffect.Haste), "the Duo replaced the Support action");
            Assert.That(duo.Label, Is.EqualTo("Duo: Twin Step"));
            Assert.That(ev.IndexOf(purify), Is.LessThan(ev.IndexOf(duo)));
            Assert.That(purify.Step, Is.EqualTo(1));
            Assert.That(duo.Step, Is.EqualTo(2));
        }
    }
}
