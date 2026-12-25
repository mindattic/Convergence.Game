using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3233: the encounter record's <c>plates</c> block says what broke each plated foe's plate and how fast;
    /// a battle with no plate writes no block. GG-T3295: per wall by relative side, body hits by side, refused slides.</summary>
    public class EncounterTelemetryTests
    {
        private static ContentDb Plated(int pips)
        {
            var db = Mini();
            var gob = db.Classes["goblin"];
            gob.Plate(pips);
            gob.BaseStats.Vitality = 60;
            gob.DropTable = null;
            db.Weapons.Types["Dagger"] = new WeaponTypeDef { Strikes = 3 };
            db.Items["test_dagger"] = new ItemDef { Id = "test_dagger", Name = "Dagger", WeaponType = "Dagger" };
            db.Abilities["sundering_blow"] = new AbilityDef { Id = "sundering_blow", Name = "Sundering Blow", Kind = AbilityKind.Skill, CooldownTurns = 3, BaseDamage = 6, SunderPips = 3, AdjacentOnly = true, DamageType = DamageType.Physical, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly };
            return db;
        }

        /// <summary>The goblin at (2,3) faces the knight below it (its plated front); the cleric's move closes a pincer.</summary>
        private static (BattleState s, EncounterTelemetry t, Unit gob, Unit knight) Fight(ContentDb db, string weapon)
        {
            var (s, initial) = Battle(db, Stage(("goblin", 2, 3), ("tank", 0, 0)), ("knight", 2, 4), ("cleric", 2, 0));
            var knight = Hero(s, "knight");
            knight.WeaponId = weapon;
            var gob = s.Units.Single(u => u.Def.Id == "goblin");
            gob.Facing = new Coord(0, 1);
            return (s, new EncounterTelemetry(db, null, s, initial, null, 0), gob, knight);
        }

        [Test]
        public void A_dagger_break_records_three_pips_by_strike_dagger_in_one_action()
        {
            var (s, t, gob, _) = Fight(Plated(3), "test_dagger");
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((2, 1), (2, 2)) });
            t.Observe(ev, s, 1);
            var plate = t.Build(s, 2).Plates.Single(p => p.UnitId == gob.Id);
            Assert.That(plate.ClassId, Is.EqualTo("goblin"));
            Assert.That(plate.PlatePipsMax, Is.EqualTo(3));
            Assert.That(plate.Stripped["strike:Dagger"], Is.EqualTo(3));
            Assert.That(plate.ActionsToBreak, Is.EqualTo(1));
            Assert.That(plate.Clangs, Is.EqualTo(0));
        }

        [Test]
        public void A_sundering_blow_records_its_pips_by_sunder_and_its_id()
        {
            var (s, t, gob, knight) = Fight(Plated(5), null);
            knight.Bar[0] = new AbilitySlot { AbilityId = "sundering_blow" };
            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = knight.Id, Slot = 0, Target = gob.Pos });
            t.Observe(ev, s, 1);
            var record = t.Build(s, 2);
            var plate = record.Plates.Single(p => p.UnitId == gob.Id);
            Assert.That(plate.Stripped["sunder:sundering_blow"], Is.EqualTo(3));
            Assert.That(plate.ActionsToBreak, Is.Null, "two pips still stand");
            Assert.That(record.Party.Single(h => h.UnitId == knight.Id).WeaponType, Is.Null, "bare hands");
        }

        [Test]
        public void A_plateless_battle_writes_no_plates_block()
        {
            var (s, initial) = Battle(Mini(), Stage(("goblin", 2, 3), ("tank", 0, 0)), ("knight", 2, 4), ("cleric", 2, 0));
            var t = new EncounterTelemetry(Mini(), null, s, initial, null, 0);
            t.Observe(BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((2, 1), (2, 2)) }), s, 1);
            var record = t.Build(s, 2);
            Assert.That(record.Plates, Is.Null);
            Assert.That(record.Party.All(h => h.WeaponType == null), Is.True);
            string json = Newtonsoft.Json.JsonConvert.SerializeObject(record, new Newtonsoft.Json.JsonSerializerSettings { NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore });
            Assert.That(json, Does.Not.Contain("Plates"));
            Assert.That(json, Does.Not.Contain("Walls"));
        }

        // ── GG-T3408: weaknesses ──

        [TestCase(false)]
        [TestCase(true)]
        public void A_felling_weak_hit_counts_as_weak_and_reveals_a_kind_the_party_did_not_know(bool known)
        {
            var db = Mini();
            db.Classes["goblin"].Resistances[DamageType.Fire] = 1.5f;
            db.Classes["goblin"].DropTable = null;
            db.Abilities["scorch"] = new AbilityDef { Id = "scorch", Name = "Scorch", Kind = AbilityKind.Skill, BaseDamage = 8, DamageType = DamageType.Fire, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly };
            var (s, initial) = Battle(db, Stage(("goblin", 2, 3), ("tank", 0, 0)), ("knight", 2, 5), ("cleric", 5, 7));
            var gob = s.Units.Single(u => u.Def.Id == "goblin");
            gob.Hp = 1;
            var knight = Hero(s, "knight");
            knight.Bar[0] = new AbilitySlot { AbilityId = "scorch" };
            var t = new EncounterTelemetry(db, null, s, initial, null, 0, d => known);
            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = knight.Id, Slot = 0, Target = gob.Pos });
            t.Observe(ev, s, 1);
            var e = t.Build(s, 2).Elements;
            Assert.That(e.Weak, Is.EqualTo(1));
            Assert.That(e.WeakShare, Is.EqualTo(e.Weak / (float)e.Hits).Within(0.01f));
            Assert.That(e.Reveals, Is.EqualTo(known ? new string[0] : new[] { "goblin" }));
        }

        // ── GG-T3295: per side ──

        /// <summary>The goblin at (2,3) faces +Y with the given walls: its Front edge is (2,4), Left (3,3), Right (1,3), Back (2,2).</summary>
        private static (BattleState s, EncounterTelemetry t, Unit gob) Walled(ContentDb db, PlateDef[] walls, params (string cls, int x, int y)[] heroes)
        {
            db.Classes["goblin"].Plates = walls.ToList();
            var (s, initial) = Battle(db, Stage(("goblin", 2, 3), ("tank", 0, 0)), heroes);
            var gob = s.Units.Single(u => u.Def.Id == "goblin");
            gob.Facing = new Coord(0, 1);
            return (s, new EncounterTelemetry(db, null, s, initial, null, 0), gob);
        }

        private static PlateDef W(PlateSide side, int pips) => new PlateDef { Side = side, Pips = pips };

        [Test]
        public void A_left_flank_dagger_break_records_the_left_wall_stripped_by_strike_dagger_in_one_action()
        {
            var db = Plated(0);
            var (s, t, gob) = Walled(db, new[] { W(PlateSide.Front, 3), W(PlateSide.Left, 3) }, ("knight", 3, 3), ("cleric", 1, 0));
            Hero(s, "knight").WeaponId = "test_dagger";
            t = new EncounterTelemetry(db, null, s, new List<BattleEvent>(), null, 0); // the dagger is in hand at the start
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((1, 1), (1, 2), (1, 3)) });
            t.Observe(ev, s, 1);
            var plate = t.Build(s, 2).Plates.Single(p => p.UnitId == gob.Id);
            var left = plate.Walls.Single(w => w.Side == PlateSide.Left);
            Assert.That(left.Max, Is.EqualTo(3));
            Assert.That(left.Stripped["strike:Dagger"], Is.EqualTo(3));
            Assert.That(left.Broken, Is.True);
            Assert.That(left.ActionsToBreak, Is.EqualTo(1));
            var front = plate.Walls.Single(w => w.Side == PlateSide.Front);
            Assert.That(front.Broken, Is.False);
            Assert.That(front.Stripped, Is.Empty);
            Assert.That(plate.ActionsToBreak, Is.Null, "the front still stands");
            Assert.That(plate.BodyHits.TryGetValue("Right", out var right) ? right : 0, Is.GreaterThan(0), "the cleric came in from the open right");
        }

        [Test]
        public void A_hit_from_behind_counts_a_back_body_hit()
        {
            var (s, t, gob) = Walled(Plated(0), new[] { W(PlateSide.Front, 3) }, ("knight", 2, 2), ("cleric", 3, 4));
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((2, 4)) });
            t.Observe(ev, s, 1);
            var plate = t.Build(s, 2).Plates.Single(p => p.UnitId == gob.Id);
            Assert.That(plate.BodyHits["Back"], Is.GreaterThanOrEqualTo(1));
            Assert.That(plate.BodyHits.ContainsKey("Front"), Is.False, "the front blow met the wall");
        }

        [Test]
        public void A_refused_drag_counts_one_refused_slide()
        {
            var (s, t, gob) = Walled(Plated(0), new[] { W(PlateSide.Front, 3) }, ("knight", 5, 7), ("cleric", 2, 5));
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((2, 4), (2, 3)) });
            Assert.That(ev.Any(e => e is StepBlockedEvent b && b.Reason == "plate"), Is.True);
            t.Observe(ev, s, 1);
            var plate = t.Build(s, 2).Plates.Single(p => p.UnitId == gob.Id);
            Assert.That(plate.RefusedSlides, Is.EqualTo(1));
            Assert.That(plate.KnockbacksHeld, Is.EqualTo(0));
        }
    }
}
