using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3223: weapons.json holds each weapon type's strikes per blow, tied to the hit look hitfx.json draws.</summary>
    public class WeaponSheetTests
    {
        private static List<string> Problems(ContentDb db)
        {
            var p = new List<string>();
            WeaponSheet.Validate(db, p);
            return p;
        }

        [Test]
        public void The_real_sheet_validates_clean_and_covers_every_weapon_type()
        {
            Assert.That(Problems(Real), Is.Empty, string.Join("\n", Problems(Real)));
            foreach (var t in Real.Items.Values.Select(i => i.WeaponType).Where(t => !string.IsNullOrEmpty(t)).Distinct())
                Assert.That(Real.Weapons.Type(t), Is.Not.Null, t);
        }

        [Test]
        public void Light_blades_strike_three_times_katana_twice_sword_once()
        {
            var w = Real.Weapons;
            Assert.That(w.StrikesOf("Dagger"), Is.EqualTo(3));
            Assert.That(w.StrikesOf("Knife"), Is.EqualTo(3));
            Assert.That(w.StrikesOf("Dart"), Is.EqualTo(3));
            Assert.That(w.StrikesOf("katana"), Is.EqualTo(2));
            Assert.That(w.StrikesOf("Sword"), Is.EqualTo(1));
        }

        [Test]
        public void An_unknown_or_missing_type_strikes_once()
        {
            Assert.That(Real.Weapons.StrikesOf("Nonesuch"), Is.EqualTo(1));
            Assert.That(Real.Weapons.StrikesOf(null), Is.EqualTo(1));
        }

        [Test]
        public void A_hitfx_count_that_disagrees_with_strikes_is_a_validation_error()
        {
            var db = new ContentDb
            {
                HitFx = new HitFxSheet { Profiles = { new HitFxProfile { Id = "dagger", Count = 2 } }, Weapons = { ["Dagger"] = "dagger" } },
                Weapons = new WeaponSheet { Types = { ["Dagger"] = new WeaponTypeDef { Strikes = 3 } } },
            };
            db.Items["d"] = new ItemDef { Id = "d", WeaponType = "Dagger" };
            Assert.That(Problems(db), Has.Some.Contains("Count 2 must equal Strikes 3"));
            db.HitFx.Profiles[0].Count = 3;
            Assert.That(Problems(db), Is.Empty);
        }

        [Test]
        public void An_items_weapon_type_without_an_entry_and_strikes_out_of_range_are_errors()
        {
            var db = new ContentDb { Weapons = new WeaponSheet { Types = { ["Sword"] = new WeaponTypeDef { Strikes = 4 } } } };
            db.Items["s"] = new ItemDef { Id = "s", WeaponType = "Sword" };
            db.Items["a"] = new ItemDef { Id = "a", WeaponType = "Axe" };
            var p = Problems(db);
            Assert.That(p, Has.Some.Contains("'Axe'"));
            Assert.That(p, Has.Some.Contains("Strikes 4 out of range"));
        }

        [Test]
        public void A_hero_strikes_with_the_weapon_in_hand_and_a_monster_or_bare_hand_once()
        {
            var dagger = Real.Items.Values.First(i => i.WeaponType == "Dagger");
            Unit Make(Team team, string weaponId) =>
                new Unit { Id = 1, Team = team, Def = new ClassDef { Id = "x", Team = team }, Level = 1, W = 1, H = 1, WeaponId = weaponId };
            Assert.That(Formulas.StrikesOf(Real, Make(Team.Hero, dagger.Id)), Is.EqualTo(3));
            Assert.That(Formulas.StrikesOf(Real, Make(Team.Hero, null)), Is.EqualTo(1));
            Assert.That(Formulas.StrikesOf(Real, Make(Team.Enemy, null)), Is.EqualTo(1));
        }
    }
}
