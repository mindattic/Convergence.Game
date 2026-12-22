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
    /// GG-T3540 (story GG-T3537, epic GG-T3270): <see cref="EncounterTelemetry"/> records supporter passives
    /// (<see cref="EncounterRecord.Passives"/>, one <see cref="PassiveTally"/> per passives.json id) from a scripted hero
    /// pincer fed through Observe and Build: Grants and Capped (a lend past <see cref="BattleConfig.PassiveMaxExtraStrikes"/>
    /// is Capped), Grant Extra Attack's strikes, damage and pips, Crack Armor's pips and unyielding clangs, Purify's and
    /// Whetstone's cleanses, marked's and honed's bonus damage, ward's prevented damage and steadfast's wards; and
    /// <see cref="BattleResults.PassiveGrants"/> (hero class -> passive id -> non-capped lends, GG-T3541), which survives
    /// Clone(); and Cheer!'s <see cref="PassiveTally.SavedBlows"/> (GG-T3536). Written, not run.
    /// </summary>
    public class TelemetryPassiveTests
    {
        private sealed class Run
        {
            public BattleState S;
            public List<BattleEvent> Ev;
            public EncounterRecord Record;
            public PassiveTally Tally(string id) =>
                Record.Passives != null && Record.Passives.TryGetValue(id, out var t) ? t : null;
        }

        private static ClassDef Helper(ContentDb db, string id) =>
            db.Classes[id] = new ClassDef { Id = id, Name = id, Team = Team.Hero, Tags = { "Humanoid" }, BaseStats = db.Classes["mage"].BaseStats };

        private static PassiveDef Passive(string id, SupportEffect e, float magnitude, string buff = null) => new PassiveDef
        {
            Id = id, Counters = { "test" },
            Support = new SupportDef { Effect = e, Magnitude = magnitude, Buff = buff, Target = SupportTarget.Attacker, Projectile = "Shuriken", Sfx = "battle.whoosh" },
        };

        /// <summary>Mini plus the shipped passives' shapes and the buffs they lend, a scout and a ranger to stand as more
        /// supporters, and a test-only "spook" (frightens the attacker) for steadfast to refuse. No class lends yet.</summary>
        private static ContentDb Db()
        {
            var db = Mini();
            Helper(db, "scout");
            Helper(db, "ranger");
            db.Classes["goblin"].BaseStats.Vitality = 60;
            db.Classes["goblin"].DropTable = null;
            db.Buffs["ward"] = new BuffDef { Id = "ward", Name = "Ward", Kind = BuffKind.Buff, Unit = DurationUnit.Turns, Duration = 2, IncomingDamageMultiplier = 0.7f };
            db.Buffs["marked"] = new BuffDef { Id = "marked", Name = "Marked", Kind = BuffKind.Debuff, Unit = DurationUnit.Turns, Duration = 2, Stacking = BuffStacking.Refresh, IncomingDamageMultiplier = 1.15f, Cancels = new List<string> { "protection", "ward" } };
            db.Buffs["steadfast"] = new BuffDef { Id = "steadfast", Name = "Steadfast", Kind = BuffKind.Buff, Unit = DurationUnit.Turns, Duration = 2, Stacking = BuffStacking.Refresh, Braces = true, Wards = new List<string> { "frightened", "sleep" } };
            db.Buffs["frightened"] = new BuffDef { Id = "frightened", Name = "Frightened", Kind = BuffKind.Debuff, Unit = DurationUnit.Turns, Duration = 2, Stacking = BuffStacking.Refresh };
            db.Buffs["poisoned"] = new BuffDef { Id = "poisoned", Name = "Poisoned", Kind = BuffKind.Debuff, Unit = DurationUnit.Ticks, Duration = 6, DamagePerTick = 1 };
            db.Buffs["honed"] = new BuffDef { Id = "honed", Name = "Honed", Kind = BuffKind.Buff, Unit = DurationUnit.Turns, Duration = 2, Stacking = BuffStacking.Refresh, PhysicalDamageDealtBonus = 0.15f };
            db.Buffs["fouled"] = new BuffDef { Id = "fouled", Name = "Fouled", Kind = BuffKind.Debuff, Unit = DurationUnit.Turns, Duration = 3, WeaponDebuff = true };
            db.Passives.Add(Passive("grant_extra_attack", SupportEffect.ExtraStrike, 0.5f));
            db.Passives.Add(Passive("crack_armor", SupportEffect.Sunder, 1f));
            db.Passives.Add(Passive("purify", SupportEffect.Cleanse, 0f));
            db.Passives.Add(Passive("whetstone", SupportEffect.Hone, 0f, "honed"));
            db.Passives.Add(Passive("mark_weakness", SupportEffect.Status, 1f, "marked"));
            db.Passives.Add(Passive("shield_ally", SupportEffect.Buff, 0f, "ward"));
            db.Passives.Add(Passive("steady_nerves", SupportEffect.Buff, 0f, "steadfast"));
            db.Passives.Add(Passive("spook", SupportEffect.Buff, 0f, "frightened"));
            db.Passives.Add(Passive("cheer", SupportEffect.Accuracy, BattleConfig.PassiveMaxAccuracy));
            foreach (var p in db.Passives) db.UiLines[PassiveDef.NameId(p.Id)] = "Name of " + p.Id;
            return db;
        }

        /// <summary>The tank pincer (as PassivePrepTests): the knight on (1,3) and the cleric dropping from (3,4) onto (3,3)
        /// trap the tank on (2,3); the mage on (1,4) supports the knight. <paramref name="inject"/> may splice scripted events
        /// into the command's events before the telemetry sees them.</summary>
        private static Run TankPincer(System.Action<ContentDb> kit, System.Action<BattleState> before = null, int seed = 7,
            System.Func<BattleState, List<BattleEvent>, List<BattleEvent>> inject = null)
        {
            var db = Db();
            kit?.Invoke(db);
            var setup = new BattleSetup { Stage = Stage(("tank", 2, 3)), Seed = seed, UnlockedSlots = 5 };
            setup.Party.Add(new HeroSpec { ClassId = "knight", Start = new Coord(1, 3) });
            setup.Party.Add(new HeroSpec { ClassId = "cleric", Start = new Coord(3, 4) });
            setup.Party.Add(new HeroSpec { ClassId = "mage", Start = new Coord(1, 4) });
            return Go(db, setup, before, "cleric", P((3, 3)), inject);
        }

        /// <summary>The goblin pincer (as ExtraStrikeTests): the knight on (2,4) faces the goblin on (2,3); the cleric drops
        /// from (2,0) to (2,2); supporters mage (3,4), scout (1,4), ranger (2,5) as listed.</summary>
        private static Run GoblinPincer(ContentDb db, string[] supporters, string weapon = null, int seed = 7)
        {
            var at = new Dictionary<string, Coord> { ["mage"] = new Coord(3, 4), ["scout"] = new Coord(1, 4), ["ranger"] = new Coord(2, 5) };
            var setup = new BattleSetup { Stage = Stage(("goblin", 2, 3)), Seed = seed, UnlockedSlots = 5 };
            setup.Party.Add(new HeroSpec { ClassId = "knight", Start = new Coord(2, 4) });
            setup.Party.Add(new HeroSpec { ClassId = "cleric", Start = new Coord(2, 0) });
            foreach (var c in supporters) setup.Party.Add(new HeroSpec { ClassId = c, Start = at[c] });
            return Go(db, setup, s => { if (weapon != null) Hero(s, "knight").WeaponId = weapon; }, "cleric", P((2, 1), (2, 2)), null);
        }

        private static Run Go(ContentDb db, BattleSetup setup, System.Action<BattleState> before, string mover, List<Coord> path,
            System.Func<BattleState, List<BattleEvent>, List<BattleEvent>> inject)
        {
            var initial = new List<BattleEvent>();
            var s = BattleEngine.Create(db, setup, initial);
            before?.Invoke(s);
            var t = new EncounterTelemetry(db, setup, s, initial, null, 0);
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, mover).Id, Path = path });
            if (inject != null) ev = inject(s, ev);
            t.Observe(ev, s, 1);
            return new Run { S = s, Ev = ev, Record = t.Build(s, 2) };
        }

        private static Unit Tank(BattleState s) => s.Units.First(u => u.Def.Id == "tank");

        private static void Wear(BattleState s, Unit u, string buff) => u.Buffs.Add(new BuffInstance { Def = s.Content.TryBuff(buff), Remaining = 2 });

        private static string Trace(List<BattleEvent> ev) => string.Join("\n", ev.Select(e => e.ToString()));

        private static bool Landed(DamagedEvent d) => d.Hit != HitKind.Miss && d.Amount > 0;

        /// <summary>The share a buff of multiplier <paramref name="m"/> added to the landed blows matching
        /// <paramref name="match"/> after its BuffAppliedEvent (the telemetry's own sum, rounded the same way).</summary>
        private static double Share(List<BattleEvent> ev, string buff, System.Func<DamagedEvent, bool> match, float m)
        {
            int from = ev.FindIndex(e => e is BuffAppliedEvent b && b.BuffId == buff);
            Assert.That(from, Is.GreaterThanOrEqualTo(0), buff + " lands\n" + Trace(ev));
            return System.Math.Round(ev.Skip(from).OfType<DamagedEvent>().Where(d => Landed(d) && match(d)).Sum(d => (double)d.Amount - d.Amount / m), 2);
        }

        private static Dictionary<string, Dictionary<string, int>> PassiveGrants(BattleResults r) => r.PassiveGrants;

        // ── Grants / Capped, Grant Extra Attack ──

        [Test]
        public void A_battle_with_no_passive_writes_no_passives()
        {
            var r = TankPincer(null);
            Assert.That(r.Record.Passives, Is.Null, Trace(r.Ev));
        }

        [Test]
        public void A_third_Grant_Extra_Attack_past_the_cap_counts_as_a_grant_and_as_Capped()
        {
            Assert.That(BattleConfig.PassiveMaxExtraStrikes, Is.EqualTo(2));
            var db = Db();
            foreach (var c in new[] { "mage", "scout", "ranger" }) db.Classes[c].Passives.Add("grant_extra_attack");
            var r = GoblinPincer(db, new[] { "mage", "scout", "ranger" });
            var knight = Hero(r.S, "knight");
            var t = r.Tally("grant_extra_attack");
            Assert.That(t, Is.Not.Null, Trace(r.Ev));
            Assert.That(t.Grants, Is.EqualTo(3), Trace(r.Ev));
            Assert.That(t.Capped, Is.EqualTo(1), "the one past PassiveMaxExtraStrikes");
            var extras = r.Ev.OfType<AttackEvent>().Where(a => a.IsExtra && a.AttackerId == knight.Id).ToList();
            Assert.That(t.ExtraStrikes, Is.EqualTo(extras.Count));
            Assert.That(t.ExtraStrikes, Is.LessThanOrEqualTo(BattleConfig.PassiveMaxExtraStrikes));

            // Each extra strike's damage is the knight's first landed DamagedEvent before the next blow.
            int damage = 0;
            foreach (var x in extras)
            {
                int i = r.Ev.IndexOf(x), next = r.Ev.FindIndex(i + 1, e => e is AttackEvent);
                var d = r.Ev.Skip(i).Take((next < 0 ? r.Ev.Count : next) - i).OfType<DamagedEvent>()
                    .FirstOrDefault(e => e.SourceId == knight.Id && Landed(e));
                if (d != null) damage += d.Amount;
            }
            Assert.That(t.ExtraStrikeDamage, Is.EqualTo(damage), Trace(r.Ev));
            Assert.That(t.ExtraStrikePips, Is.EqualTo(0), "no plate");
        }

        [Test]
        public void A_landed_extra_strike_on_the_plate_counts_its_pip()
        {
            var db = Db();
            db.Classes["goblin"].Plate(6);
            db.Classes["mage"].Passives.Add("grant_extra_attack");
            for (int seed = 0; seed < 100; seed++)
            {
                var r = GoblinPincer(db, new[] { "mage" }, null, seed);
                int pips = r.Ev.OfType<PlateHitEvent>().Where(p => p.AbilityId == "passive:grant_extra_attack" && p.Source != PlateSource.Sunder).Sum(p => p.Amount);
                if (pips == 0) continue;
                var t = r.Tally("grant_extra_attack");
                Assert.That(t.ExtraStrikePips, Is.EqualTo(pips), Trace(r.Ev));
                Assert.That(t.ExtraStrikes, Is.EqualTo(1));
                Assert.That(t.Grants, Is.EqualTo(1));
                Assert.That(t.Capped, Is.EqualTo(0));
                Assert.That(t.CrackPips, Is.EqualTo(0), "an extra strike's pip is not Crack Armor's");
                return;
            }
            Assert.Fail("no seed landed the extra strike on the plate");
        }

        // ── Crack Armor ──

        [TestCase(false)]
        [TestCase(true)]
        public void Crack_Armor_counts_its_pips_or_an_unyielding_clang(bool unyielding)
        {
            var r = TankPincer(db =>
            {
                db.Classes["tank"].Plate(5, unyielding);
                db.Classes["mage"].Passives.Add("crack_armor");
            }, s => Tank(s).Facing = new Coord(-1, 0));
            var t = r.Tally("crack_armor");
            Assert.That(t, Is.Not.Null, Trace(r.Ev));
            Assert.That(t.Grants, Is.EqualTo(1));
            Assert.That(t.CrackPips, Is.EqualTo(unyielding ? 0 : 1), Trace(r.Ev));
            Assert.That(t.Clangs, Is.EqualTo(unyielding ? 1 : 0));
            Assert.That(t.ExtraStrikePips, Is.EqualTo(0));
        }

        // ── Purify / Whetstone ──

        [Test]
        public void Purify_counts_the_debuff_it_cleansed()
        {
            var r = TankPincer(db => db.Classes["mage"].Passives.Add("purify"), s => Wear(s, Hero(s, "knight"), "poisoned"));
            var t = r.Tally("purify");
            Assert.That(t.Grants, Is.EqualTo(1));
            Assert.That(t.Capped, Is.EqualTo(0));
            Assert.That(t.Cleansed, Is.EqualTo(1), Trace(r.Ev));
        }

        [Test]
        public void Purify_with_nothing_to_cleanse_is_a_capped_grant_and_cleanses_nothing()
        {
            var r = TankPincer(db => db.Classes["mage"].Passives.Add("purify"));
            var t = r.Tally("purify");
            Assert.That((t.Grants, t.Capped, t.Cleansed), Is.EqualTo((1, 1, 0)), Trace(r.Ev));
        }

        [Test]
        public void Whetstone_counts_its_cleanse_and_honed_bonus_damage()
        {
            for (int seed = 1; seed <= 50; seed++)
            {
                var r = TankPincer(db => db.Classes["mage"].Passives.Add("whetstone"), s => Wear(s, Hero(s, "knight"), "fouled"), seed);
                var knight = Hero(r.S, "knight");
                double expected = Share(r.Ev, "honed", d => d.SourceId == knight.Id && d.Type == DamageType.Physical, 1.15f);
                if (expected <= 0) continue;
                var t = r.Tally("whetstone");
                Assert.That(t.Cleansed, Is.EqualTo(1), Trace(r.Ev));
                Assert.That(t.BonusDamage, Is.EqualTo(expected).Within(0.011), Trace(r.Ev));
                Assert.That(t.DamagePrevented, Is.EqualTo(0f));
                return;
            }
            Assert.Fail("no seed landed a honed blow");
        }

        // ── mark_weakness / shield_ally / steady_nerves ──

        [Test]
        public void Mark_Weakness_counts_the_damage_marked_added_on_the_trapped_foe()
        {
            for (int seed = 1; seed <= 50; seed++)
            {
                var r = TankPincer(db => db.Classes["mage"].Passives.Add("mark_weakness"), seed: seed);
                int tank = Tank(r.S).Id;
                double expected = Share(r.Ev, "marked", d => d.TargetId == tank, 1.15f);
                if (expected <= 0) continue;
                var t = r.Tally("mark_weakness");
                Assert.That(t.Grants, Is.EqualTo(1));
                Assert.That(t.BonusDamage, Is.EqualTo(expected).Within(0.011), Trace(r.Ev));
                Assert.That(t.DamagePrevented, Is.EqualTo(0f));
                return;
            }
            Assert.Fail("no seed landed a blow on the marked tank");
        }

        [Test]
        public void Shield_Ally_counts_the_damage_its_ward_prevented()
        {
            // A blow on the warded knight, spliced in right after the ward lands (the pincer itself never hits the knight).
            var r = TankPincer(db => db.Classes["mage"].Passives.Add("shield_ally"), inject: (s, ev) =>
            {
                int at = ev.FindIndex(e => e is BuffAppliedEvent b && b.BuffId == "ward" && b.UnitId == Hero(s, "knight").Id);
                Assert.That(at, Is.GreaterThanOrEqualTo(0), "ward lands on the knight\n" + Trace(ev));
                var spliced = new List<BattleEvent>(ev);
                spliced.Insert(at + 1, new DamagedEvent { TargetId = Hero(s, "knight").Id, SourceId = Tank(s).Id, Amount = 14, Hit = HitKind.Normal, Type = DamageType.Physical });
                return spliced;
            });
            var t = r.Tally("shield_ally");
            Assert.That(t.Grants, Is.EqualTo(1));
            Assert.That(t.DamagePrevented, Is.EqualTo(14 / 0.7 - 14).Within(0.011), "14 taken of 20: ward's 0.7 kept 6 off");
            Assert.That(t.BonusDamage, Is.EqualTo(0f));
        }

        [Test]
        public void Steady_Nerves_counts_a_status_its_steadfast_refused()
        {
            var r = TankPincer(db => db.Classes["mage"].Passives.AddRange(new[] { "steady_nerves", "spook" }));
            var knight = Hero(r.S, "knight");
            Assert.That(r.Ev.Any(e => e is AnnounceEvent a && a.Id == "immune" && a.UnitId == knight.Id), Is.True, Trace(r.Ev));
            var t = r.Tally("steady_nerves");
            Assert.That(t.Grants, Is.EqualTo(1));
            Assert.That(t.Wards, Is.EqualTo(1), Trace(r.Ev));
            Assert.That(r.Tally("spook").Wards, Is.EqualTo(0), "the refused passive is not credited");
        }

        [Test]
        public void Steady_Nerves_counts_a_status_its_steadfast_lifted()
        {
            var r = TankPincer(db => db.Classes["mage"].Passives.Add("steady_nerves"), s => Wear(s, Hero(s, "knight"), "frightened"));
            var knight = Hero(r.S, "knight");
            int lifted = r.Ev.FindIndex(e => e is BuffRemovedEvent b && b.UnitId == knight.Id && b.BuffId == "frightened" && b.Reason == "warded by steadfast");
            int lent = r.Ev.FindIndex(e => e is BuffAppliedEvent b && b.UnitId == knight.Id && b.BuffId == "steadfast");
            Assert.That(lifted, Is.GreaterThanOrEqualTo(0), Trace(r.Ev));
            Assert.That(lent, Is.GreaterThan(lifted), "the lift comes before steadfast itself lands (GG-T3551)");
            var t = r.Tally("steady_nerves");
            Assert.That(t.Grants, Is.EqualTo(1));
            Assert.That(t.Wards, Is.EqualTo(1), Trace(r.Ev));
        }

        // ── BattleResults.PassiveGrants ──

        [Test]
        public void PassiveGrants_counts_each_hero_class_lend_that_did_something_and_skips_capped_ones()
        {
            var db = Db();
            foreach (var c in new[] { "mage", "scout", "ranger" }) db.Classes[c].Passives.Add("grant_extra_attack");
            var r = GoblinPincer(db, new[] { "mage", "scout", "ranger" });
            var grants = PassiveGrants(r.S.Results);
            var capped = r.Ev.OfType<SupportActionEvent>().Single(a => a.PassiveId == "grant_extra_attack" && a.Capped);
            string cappedClass = r.S.UnitById(capped.SupporterId).Def.Id;
            var lenders = new[] { "mage", "scout", "ranger" }.Where(c => c != cappedClass).ToList();
            Assert.That(grants.Keys, Is.EquivalentTo(lenders), Trace(r.Ev));
            foreach (var c in lenders) Assert.That(grants[c], Is.EqualTo(new Dictionary<string, int> { ["grant_extra_attack"] = 1 }), c);
            Assert.That(r.Tally("grant_extra_attack").Grants - r.Tally("grant_extra_attack").Capped,
                Is.EqualTo(grants.Values.Sum(m => m.Values.Sum())), "the same non-capped lends the record counts");
        }

        [Test]
        public void PassiveGrants_skips_a_capped_Purify_and_survives_Clone()
        {
            var empty = TankPincer(db => db.Classes["mage"].Passives.Add("purify"));
            Assert.That(PassiveGrants(empty.S.Results), Is.Empty, "a capped lend did nothing");

            var r = TankPincer(db => db.Classes["mage"].Passives.AddRange(new[] { "purify", "mark_weakness" }), s => Wear(s, Hero(s, "knight"), "poisoned"));
            var grants = PassiveGrants(r.S.Results);
            Assert.That(grants["mage"], Is.EqualTo(new Dictionary<string, int> { ["purify"] = 1, ["mark_weakness"] = 1 }), Trace(r.Ev));

            var copy = r.S.Results.Clone();
            var copied = PassiveGrants(copy);
            Assert.That(copied, Is.Not.SameAs(grants));
            Assert.That(copied["mage"], Is.Not.SameAs(grants["mage"]), "a deep copy");
            Assert.That(copied["mage"], Is.EqualTo(grants["mage"]));
            copied["mage"]["purify"] = 9;
            copied["knight"] = new Dictionary<string, int> { ["purify"] = 1 };
            Assert.That(grants["mage"]["purify"], Is.EqualTo(1), "the original is untouched");
            Assert.That(grants.ContainsKey("knight"), Is.False);
        }

        // ── Cheer! saved blows ──

        [Test]
        public void Cheer_counts_the_blows_its_accuracy_saved()
        {
            var blinded = new BuffDef { Id = "blinded", Name = "Blinded", Kind = BuffKind.Debuff, Unit = DurationUnit.Turns, Duration = 99, AccuracyMultiplier = 0.5f };
            for (int seed = 1; seed <= 400; seed++)
            {
                var r = TankPincer(db => db.Classes["mage"].Passives.Add("cheer"),
                    s => Hero(s, "knight").Buffs.Add(new BuffInstance { Def = blinded, Remaining = 99 }), seed);
                int n = r.Ev.OfType<AttackEvent>().Count(a => a.SavedByAccuracy);
                if (n == 0) continue;
                Assert.That(r.Tally("cheer").SavedBlows, Is.EqualTo(n), Trace(r.Ev));
                return;
            }
            Assert.Fail("no seed had a blow Cheer! saved");
        }

        // ── GG-T3274: Agile foes ──

        [Test]
        public void Agile_foes_tally_pincer_dodges_and_Cheer_saves_by_class()
        {
            var evasive = new BuffDef { Id = "evasive", Name = "Evasive", Kind = BuffKind.Buff, Unit = DurationUnit.Turns, Duration = 99, EvasionBonus = 40 };
            bool dodged = false, saved = false;
            for (int seed = 1; seed <= 600 && !(dodged && saved); seed++)
            {
                var r = TankPincer(db => { db.Classes["tank"].Tags.Add(ClassDef.AgileTag); db.Classes["mage"].Passives.Add("cheer"); },
                    s => Tank(s).Buffs.Add(new BuffInstance { Def = evasive, Remaining = 99 }), seed);
                int tankId = Tank(r.S).Id;
                var blows = r.Ev.OfType<AttackEvent>().Where(a => a.TargetId == tankId && (a.IsPincer || a.IsSupport)).ToList();
                if (blows.Count == 0) continue;
                Assert.That(r.Record.Agile, Is.Not.Null, Trace(r.Ev));
                var t = r.Record.Agile["tank"];
                Assert.That(t.Blows, Is.EqualTo(blows.Count), Trace(r.Ev));
                int dodges = r.Ev.OfType<DodgedEvent>().Count(d => d.UnitId == tankId);
                Assert.That(t.PincerDodged + t.SupportDodged + t.ExtraDodged, Is.EqualTo(dodges), Trace(r.Ev));
                int cheered = blows.Count(a => a.SavedByAccuracy);
                Assert.That(t.CheerSaved, Is.EqualTo(cheered));
                if (cheered > 0) Assert.That(r.Tally("cheer").SavedVsAgile, Is.EqualTo(cheered));
                dodged |= dodges > 0;
                saved |= cheered > 0;
            }
            Assert.That(dodged, Is.True, "some seed: the Agile tank dodged a pincer blow");
            Assert.That(saved, Is.True, "some seed: Cheer! turned an Agile dodge into a hit");
        }

        [Test]
        public void A_plain_foe_writes_no_Agile_tally()
        {
            var r = TankPincer(db => db.Classes["mage"].Passives.Add("cheer"));
            Assert.That(r.Record.Agile, Is.Null);
        }
    }
}
