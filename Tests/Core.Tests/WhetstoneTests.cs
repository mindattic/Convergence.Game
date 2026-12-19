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
    /// GG-T3265 (Whetstone, §1.2.3 "Supporter passives"): the Hone passive strips every <see cref="BuffDef.WeaponDebuff"/>
    /// status from the attacker it supports, leaves its other statuses be, then gives it honed (+15% physical damage
    /// dealt, 2 turns), which raises physical blows but never spells; a second Whetstone refreshes honed, never stacks it.
    /// A fixture "fouled" weapon debuff stands in for acid Corroded (GG-T3239 tests the real one).
    /// </summary>
    public class WhetstoneTests
    {
        private static ContentDb Db()
        {
            var db = Mini();
            db.Buffs["honed"] = new BuffDef { Id = "honed", Name = "Honed", Kind = BuffKind.Buff, Unit = DurationUnit.Turns, Duration = 2, Stacking = BuffStacking.Refresh, PhysicalDamageDealtBonus = 0.15f };
            db.Buffs["fouled"] = new BuffDef { Id = "fouled", Name = "Fouled", Kind = BuffKind.Debuff, Unit = DurationUnit.Turns, Duration = 3, WeaponDebuff = true };
            db.Buffs["weakened"] = new BuffDef { Id = "weakened", Name = "Weakened", Kind = BuffKind.Debuff, Unit = DurationUnit.Turns, Duration = 3 };
            db.Passives.Add(new PassiveDef
            {
                Id = "whetstone", Counters = { "weapon-debuff" },
                Support = new SupportDef { Effect = SupportEffect.Hone, Magnitude = 0f, Buff = "honed", Target = SupportTarget.Attacker, Projectile = "Shuriken", Sfx = "battle.clang" },
            });
            db.UiLines[PassiveDef.NameId("whetstone")] = "Whetstone";
            return db;
        }

        /// <summary>The knight on (1,3) and the cleric dropping from (3,4) onto (3,3) pincer the tank on (2,3); the mage on
        /// (1,4) supports the knight.</summary>
        private static (BattleState s, List<BattleEvent> ev) Pincer(System.Action<ContentDb> tweak, System.Action<BattleState> before = null)
        {
            var db = Db();
            tweak?.Invoke(db);
            var setup = new BattleSetup { Stage = Stage(("tank", 2, 3)), Seed = 7, UnlockedSlots = 5 };
            setup.Party.Add(new HeroSpec { ClassId = "knight", Start = new Coord(1, 3) });
            setup.Party.Add(new HeroSpec { ClassId = "cleric", Start = new Coord(3, 4) });
            setup.Party.Add(new HeroSpec { ClassId = "mage", Start = new Coord(1, 4) });
            var s = BattleEngine.Create(db, setup, new List<BattleEvent>());
            before?.Invoke(s);
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((3, 3)) });
            return (s, ev);
        }

        private static void Wear(BattleState s, Unit u, string buff) => u.Buffs.Add(new BuffInstance { Def = s.Content.TryBuff(buff), Remaining = 3 });

        private static string Trace(List<BattleEvent> ev) => string.Join("\n", ev.Select(e => e.ToString()));

        [Test]
        public void Whetstone_cleanses_a_weapon_debuff_and_hones_the_attacker()
        {
            var (s, ev) = Pincer(db => db.Classes["mage"].Passives.Add("whetstone"), st => Wear(st, Hero(st, "knight"), "fouled"));
            var knight = Hero(s, "knight");
            var act = ev.OfType<SupportActionEvent>().Single(a => a.PassiveId == "whetstone");
            Assert.That(act.Effect, Is.EqualTo(SupportEffect.Hone));
            Assert.That(act.Targets, Is.EqualTo(new[] { knight.Id }));
            Assert.That(act.BuffId, Is.EqualTo("honed"));
            Assert.That(act.Capped, Is.False, act.ToString());
            int removed = ev.FindIndex(e => e is BuffRemovedEvent r && r.UnitId == knight.Id && r.BuffId == "fouled" && r.Reason == "honed");
            int honed = ev.FindIndex(e => e is BuffAppliedEvent b && b.UnitId == knight.Id && b.BuffId == "honed");
            Assert.That(removed, Is.GreaterThan(ev.IndexOf(act)), Trace(ev));
            Assert.That(honed, Is.GreaterThan(removed), "the cleanse comes first, then honed");
            Assert.That(honed, Is.LessThan(ev.FindIndex(e => e is AttackEvent)), "honed is on before the attackers strike");
            Assert.That(knight.Buffs.Any(b => b.Def.Id == "fouled"), Is.False);
            Assert.That(knight.Buffs.Any(b => b.Def.Id == "honed"), Is.True);
        }

        [Test]
        public void Whetstone_leaves_debuffs_that_do_not_foul_the_weapon()
        {
            var (s, ev) = Pincer(db => db.Classes["mage"].Passives.Add("whetstone"), st =>
            {
                Wear(st, Hero(st, "knight"), "fouled");
                Wear(st, Hero(st, "knight"), "weakened");
            });
            var knight = Hero(s, "knight");
            Assert.That(knight.Buffs.Any(b => b.Def.Id == "weakened"), Is.True, Trace(ev));
            Assert.That(ev.Any(e => e is BuffRemovedEvent r && r.BuffId == "weakened"), Is.False);
            Assert.That(knight.Buffs.Any(b => b.Def.Id == "fouled"), Is.False);
        }

        [Test]
        public void Whetstone_with_no_weapon_debuff_still_hones()
        {
            var (s, ev) = Pincer(db => db.Classes["mage"].Passives.Add("whetstone"));
            Assert.That(ev.Any(e => e is BuffAppliedEvent b && b.UnitId == Hero(s, "knight").Id && b.BuffId == "honed"), Is.True, Trace(ev));
            Assert.That(ev.OfType<SupportActionEvent>().Single(a => a.PassiveId == "whetstone").Capped, Is.False);
        }

        [Test]
        public void Honed_raises_physical_damage_dealt_but_not_spell_damage()
        {
            var (s, _) = Pincer(null);
            var knight = Hero(s, "knight");
            var cleric = Hero(s, "cleric");
            var fireball = s.Content.TryAbility("fireball");

            float physBefore = Formulas.ExpectedPhysical(knight, cleric);
            int rolledBefore = Formulas.Physical(knight, cleric, new Rng(11), dodgeable: false).Damage;
            int magicBefore = Formulas.Magic(knight, cleric, DamageType.Fire, new Rng(11)).Damage;
            float powerBefore = Formulas.CasterPower(fireball, knight);
            Assert.That(Formulas.PhysicalDealtMultiplier(knight), Is.EqualTo(1f));

            knight.Buffs.Add(new BuffInstance { Def = s.Content.TryBuff("honed"), Remaining = 2 });
            Assert.That(Formulas.PhysicalDealtMultiplier(knight), Is.EqualTo(1.15f).Within(1e-5));
            Assert.That(Formulas.ExpectedPhysical(knight, cleric), Is.EqualTo(physBefore * 1.15f).Within(1e-3));
            Assert.That(Formulas.Physical(knight, cleric, new Rng(11), dodgeable: false).Damage, Is.GreaterThanOrEqualTo(rolledBefore));
            Assert.That(Formulas.Magic(knight, cleric, DamageType.Fire, new Rng(11)).Damage, Is.EqualTo(magicBefore), "spells are not honed");
            Assert.That(Formulas.CasterPower(fireball, knight), Is.EqualTo(powerBefore), "spells are not honed");
            Assert.That(knight.OutgoingDamageMultiplier, Is.EqualTo(1f), "honed is physical-only, not a blanket damage buff");
        }

        [Test]
        public void A_second_Whetstone_refreshes_honed_and_never_stacks_it()
        {
            var (s, ev) = Pincer(db => db.Classes["mage"].Passives.AddRange(new[] { "whetstone", "whetstone" }));
            var knight = Hero(s, "knight");
            Assert.That(ev.OfType<SupportActionEvent>().Count(a => a.PassiveId == "whetstone"), Is.EqualTo(2), Trace(ev));
            Assert.That(ev.Count(e => e is BuffAppliedEvent b && b.UnitId == knight.Id && b.BuffId == "honed"), Is.EqualTo(2));
            Assert.That(knight.Buffs.Count(b => b.Def.Id == "honed"), Is.EqualTo(1), "refreshed, one instance");
            Assert.That(Formulas.PhysicalDealtMultiplier(knight), Is.EqualTo(1.15f).Within(1e-5), "+15%, not +30%");
        }
    }
}
