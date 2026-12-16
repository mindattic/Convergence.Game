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
    /// <summary>GG-T864: the Ripper's Flay (bible §7): a hit that lays Shredded on, chipping the wall on the side it strikes
    /// (GG-T3287) — the answer to plated and Heavy foes — and the HeroBot's reason to reach for it.</summary>
    public class FlayTests
    {
        /// <summary>Mini plus the shipped Flay and Shredded, a goblin with a thick plate and the body to survive the cut.</summary>
        private static ContentDb WithFlay(int plate = 6, float vit = 60f, bool heavy = false)
        {
            var db = Mini();
            db.Buffs["shredded"] = Real.Buffs["shredded"];
            db.Abilities["ripper_flay"] = Real.Ability("ripper_flay");
            var gob = db.Classes["goblin"];
            gob.Plate(plate);
            gob.BaseStats.Vitality = vit;
            gob.DropTable = null;
            gob.Heavy = heavy;
            return db;
        }

        private static List<BattleEvent> Flay(BattleState s, Unit hero, Unit target)
        {
            hero.Bar[0] = new AbilitySlot { AbilityId = "ripper_flay" };
            hero.ActedThisWindow = false; // one action a window (GG-T308); these tests are about the skill
            return BattleEngine.Apply(s, new UseSlotCommand { HeroId = hero.Id, Slot = 0, Target = target.Pos });
        }

        private static Unit Goblin(BattleState s) => s.Units.First(u => u.Def.Id == "goblin" && u.Alive);

        [Test]
        public void Flay_is_the_rippers_adjacent_physical_skill_that_shreds()
        {
            var a = Real.Ability("ripper_flay");
            Assert.That(a.Kind, Is.EqualTo(AbilityKind.Skill));
            Assert.That(a.DamageType, Is.EqualTo(DamageType.Physical));
            Assert.That(a.BaseDamage, Is.GreaterThan(0));
            Assert.That(a.AdjacentOnly, Is.True);
            Assert.That(a.ApplyBuff, Is.EqualTo("shredded"));
            Assert.That(a.ApplyBuffChance, Is.EqualTo(1f));
            Assert.That(Real.Buffs[a.ApplyBuff].PlateChip, Is.GreaterThan(0));
            Assert.That(Real.Classes["ripper"].Abilities, Does.Contain("ripper_flay"));
        }

        [Test]
        public void A_flay_the_plate_takes_head_on_still_shreds_and_chips_it()
        {
            var db = WithFlay();
            var (s, _) = Battle(db, Stage(("goblin", 2, 3), ("tank", 0, 0)), ("knight", 2, 4), ("mage", 5, 7));
            var gob = Goblin(s);
            gob.Facing = new Coord(0, 1); // its plate faces the knight below it
            var k = Hero(s, "knight");
            int hp = gob.Hp, plate = gob.PlatePips, chip = db.Buffs["shredded"].PlateChip;

            var ev = Flay(s, k, gob);

            Assert.That(gob.Hp, Is.EqualTo(hp), "the plate took the blow");
            Assert.That(gob.HasBuff("shredded"), Is.True, "but the flay still shreds");
            var hits = ev.OfType<PlateHitEvent>().Where(p => p.UnitId == gob.Id).ToList();
            Assert.That(hits.Count, Is.EqualTo(2), "the blow dents the plate, then Shredded bites it");
            Assert.That(hits.Last().Amount, Is.EqualTo(chip));
            Assert.That(gob.PlatePips, Is.EqualTo(plate - hits.Sum(p => p.Amount)));
        }

        [Test]
        public void A_flay_from_an_open_flank_cuts_the_body_and_leaves_the_plate_whole()
        {
            var db = WithFlay();
            var (s, _) = Battle(db, Stage(("goblin", 2, 3), ("tank", 0, 0)), ("knight", 3, 3), ("mage", 5, 7));
            var gob = Goblin(s);
            gob.Facing = new Coord(0, 1); // plate faces down; the knight stands at its side
            var k = Hero(s, "knight");
            int hp = gob.Hp, plate = gob.PlatePips;

            var ev = Flay(s, k, gob);

            Assert.That(gob.Hp, Is.LessThan(hp));
            Assert.That(gob.HasBuff("shredded"), Is.True);
            Assert.That(gob.PlatePips, Is.EqualTo(plate), "GG-T3287: Shredded chips only the wall on the side it strikes");
            Assert.That(ev.OfType<PlateHitEvent>().Any(p => p.UnitId == gob.Id), Is.False);
            Assert.That(ev.Any(e => e is BuffAppliedEvent b && b.UnitId == gob.Id && b.BuffId == "shredded"), Is.True);
        }

        [Test]
        public void The_bot_values_a_shred_on_plated_tough_and_heavy_foes_and_not_on_a_soft_fully_shredded_one()
        {
            var d = Real.Buffs["shredded"];
            Unit Foe(ContentDb db)
            {
                var (s, _) = Battle(db, Stage(("goblin", 2, 3)), ("knight", 2, 5));
                return Goblin(s);
            }
            float Shred(Unit u) => HeroBot.ShredValue(u, d, u.Facing); // struck into its plated front
            float plated = Shred(Foe(WithFlay(plate: 5, vit: 10f)));
            float bare = Shred(Foe(WithFlay(plate: 0, vit: 10f)));
            float tough = Shred(Foe(WithFlay(plate: 0, vit: 60f)));
            float heavy = Shred(Foe(WithFlay(plate: 0, vit: 60f, heavy: true)));
            Assert.That(plated, Is.GreaterThan(bare), "a plate to bite");
            Assert.That(tough, Is.GreaterThan(bare), "high VIT");
            Assert.That(heavy, Is.GreaterThan(tough), "Heavy");
            var side = Foe(WithFlay(plate: 5, vit: 10f));
            Assert.That(HeroBot.ShredValue(side, d, new Coord(side.Facing.Y, side.Facing.X)), Is.EqualTo(bare), "GG-T3287: no wall on the struck side, no bite");

            var full = Foe(WithFlay(plate: 0, vit: 10f));
            for (int i = 0; i < d.MaxStacks; i++) full.Buffs.Add(new BuffInstance { Def = d, Remaining = d.Duration });
            Assert.That(Shred(full), Is.EqualTo(0f), "fully shredded and no plate: nothing left to gain");
        }
    }
}
