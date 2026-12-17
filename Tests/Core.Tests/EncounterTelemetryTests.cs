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
    /// a battle with no plate writes no block.</summary>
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
            Assert.That(Newtonsoft.Json.JsonConvert.SerializeObject(record, new Newtonsoft.Json.JsonSerializerSettings { NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore }), Does.Not.Contain("Plates"));
        }
    }
}
