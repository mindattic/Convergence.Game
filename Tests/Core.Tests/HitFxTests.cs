using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3129/GG-T3130: hitfx.json gives every weapon and attack type its own hit look, resolved in one place.</summary>
    public class HitFxTests
    {
        private static AttackTypeSheet Types() => new AttackTypeSheet
        {
            Default = "blunt",
            Types =
            {
                new AttackTypeDef { Id = "slash" }, new AttackTypeDef { Id = "pierce" },
                new AttackTypeDef { Id = "blunt" }, new AttackTypeDef { Id = "slam" }, new AttackTypeDef { Id = "bite" },
            },
            Weapons = { ["Katana"] = "slash", ["Spear"] = "pierce", ["Club"] = "blunt" },
            Enemies = { ["wolf"] = "bite" },
            Abilities = { ["cleave"] = "slash", ["fencer_fleche"] = "pierce" },
            Notes = { ["Slam!"] = "slam" },
        };

        private static HitFxProfile P(string id) => new HitFxProfile { Id = id, Motion = HitFxMotion.Arc, ArcDegrees = 90 };

        private static HitFxSheet Sheet() => new HitFxSheet
        {
            Default = "default",
            Profiles = { P("default"), P("slash"), P("pierce"), P("blunt"), P("slam"), P("bite"), P("katana") },
            Weapons = { ["Katana"] = "katana" },
            Types = { ["slash"] = "slash", ["pierce"] = "pierce", ["blunt"] = "blunt", ["slam"] = "slam", ["bite"] = "bite" },
        };

        private static List<string> Problems(HitFxSheet fx, AttackTypeSheet types = null, VfxCatalog vfx = null, params ItemDef[] items)
        {
            var db = new ContentDb { HitFx = fx, AttackTypes = types ?? Types(), VfxPrefabs = vfx ?? new VfxCatalog() };
            foreach (var it in items) db.Items[it.Id] = it;
            var p = new List<string>();
            HitFxSheet.Validate(db, p);
            return p;
        }

        [Test]
        public void A_collision_note_draws_its_types_profile_even_with_a_weapon()
        {
            Assert.That(Sheet().ForHit(Types(), "hero", "Katana", "cleave", "Slam!").Id, Is.EqualTo("slam"));
        }

        [Test]
        public void A_skill_of_the_weapons_own_type_keeps_the_weapons_look()
        {
            Assert.That(Sheet().ForHit(Types(), "hero", "Katana", "cleave", null).Id, Is.EqualTo("katana"));
        }

        [Test]
        public void A_skill_of_another_type_draws_that_types_profile()
        {
            Assert.That(Sheet().ForHit(Types(), "hero", "Katana", "fencer_fleche", null).Id, Is.EqualTo("pierce"));
        }

        [Test]
        public void A_plain_hit_draws_the_weapons_profile_else_its_types()
        {
            Assert.That(Sheet().ForHit(Types(), "hero", "Katana", null, null).Id, Is.EqualTo("katana"));
            Assert.That(Sheet().ForHit(Types(), "hero", "Spear", null, null).Id, Is.EqualTo("pierce"));
            Assert.That(Sheet().ForHit(Types(), "hero", "katana", "not_mapped", null).Id, Is.EqualTo("katana"), "keys ignore case; an unmapped skill is no skill type");
        }

        [Test]
        public void A_monster_draws_its_natural_types_profile_by_id_or_family()
        {
            Assert.That(Sheet().ForHit(Types(), "wolf", null, null, null).Id, Is.EqualTo("bite"));
            Assert.That(Sheet().ForHit(Types(), "wolf03", null, null, null).Id, Is.EqualTo("bite"));
        }

        [Test]
        public void Anything_unresolved_falls_to_the_attack_default_then_the_hitfx_default()
        {
            Assert.That(Sheet().ForHit(Types(), "nobody", null, null, null).Id, Is.EqualTo("blunt"));
            var types = Types();
            types.Default = "magic";
            Assert.That(Sheet().ForHit(types, "nobody", null, null, null).Id, Is.EqualTo("default"));
            Assert.That(Sheet().ForHit(null, "nobody", null, null, null).Id, Is.EqualTo("default"));
        }

        [Test]
        public void The_real_sheet_validates_clean_and_covers_every_attack_type()
        {
            var p = new List<string>();
            HitFxSheet.Validate(Real, p);
            Assert.That(p, Is.Empty, string.Join("\n", p));
            Assert.That(Real.HitFx.Profiles, Is.Not.Empty);
            foreach (var t in Real.AttackTypes.Types) Assert.That(Real.HitFx.ForType(t.Id), Is.Not.Null, t.Id);
            Assert.That(Real.HitFx.ForType("claw").Count, Is.EqualTo(3));
            Assert.That(Real.HitFx.ForType("magic").Tint, Is.EqualTo("element"));
        }

        [Test]
        public void Every_weapon_type_in_the_game_draws_a_profile_of_its_own()
        {
            foreach (var it in Real.Items.Values)
            {
                if (string.IsNullOrEmpty(it.WeaponType)) continue;
                var own = Real.HitFx.ForWeapon(it.WeaponType);
                Assert.That(own, Is.Not.Null, it.WeaponType);
                Assert.That(own, Is.Not.SameAs(Real.HitFx.ForType(Real.AttackTypes.ForWeapon(it.WeaponType))), it.WeaponType);
            }
            var ids = Real.HitFx.Weapons.Values.ToList();
            Assert.That(ids.Distinct(System.StringComparer.OrdinalIgnoreCase).Count(), Is.EqualTo(ids.Count), "no two weapons share a profile");
        }

        [Test]
        public void Weapons_that_share_a_motion_still_look_different()
        {
            var fx = Real.HitFx.Weapons.Values.Select(Real.HitFx.Profile).ToList();
            foreach (var a in fx)
                foreach (var b in fx.Where(b => b != a && b.Motion == a.Motion))
                {
                    int differ = new[] { a.Thickness != b.Thickness, a.Count != b.Count, a.Duration != b.Duration,
                        a.Tint != b.Tint, a.Particles != b.Particles, a.Mark != b.Mark }.Count(x => x);
                    Assert.That(differ, Is.GreaterThanOrEqualTo(2), $"{a.Id} vs {b.Id}");
                }
        }

        [Test]
        public void Blade_and_polearm_weapons_each_draw_a_colour_of_their_own()
        {
            // GG-T3137: at phone size colour carries as much as shape, so no two of these share a tint, and none falls
            // back to the plain steel/white of the type profiles.
            var blades = new[] { "Axe", "Chakram", "Glaive", "Greatsword", "Halberd", "Hatchet", "Katana", "Knife", "Scythe",
                "Sickle", "Sword", "Dagger", "Pitchfork", "Rapier", "Spear", "Trident" };
            var tints = blades.Select(w => Real.HitFx.ForWeapon(w).Tint.ToUpperInvariant()).ToList();
            Assert.That(tints.Distinct().Count(), Is.EqualTo(blades.Length), string.Join(", ", tints));
            Assert.That(tints, Has.None.EqualTo("STEEL").And.None.EqualTo("WHITE"));
        }

        [Test]
        public void Monster_attack_types_each_draw_a_colour_of_their_own()
        {
            // GG-T3139: monsters read as their natural attack and apart from the hero weapons: each physical attack type
            // has its own tint, none steel/white and none a weapon's; magic keeps the hit's element colour.
            var types = new[] { "slash", "pierce", "blunt", "slam", "claw", "bite", "sting", "lash", "projectile" };
            var tints = types.Select(t => Real.HitFx.ForType(t).Tint.ToUpperInvariant()).ToList();
            Assert.That(tints.Distinct().Count(), Is.EqualTo(types.Length), string.Join(", ", tints));
            Assert.That(tints, Has.None.EqualTo("STEEL").And.None.EqualTo("WHITE").And.None.EqualTo("ELEMENT"));
            var weaponTints = Real.HitFx.Weapons.Values.Select(id => Real.HitFx.Profile(id).Tint.ToUpperInvariant()).ToList();
            Assert.That(tints.Intersect(weaponTints), Is.Empty);
            Assert.That(Real.HitFx.ForType("magic").Tint, Is.EqualTo("element"));
        }

        [Test]
        public void Four_simultaneous_monster_hits_fit_the_particle_cap()
        {
            var fx = Real.HitFx;
            foreach (var t in Real.AttackTypes.Types)
                Assert.That(fx.ForType(t.Id).ParticleCount * 4, Is.LessThanOrEqualTo(fx.ParticleCap), t.Id);
            var p = new List<string>();
            var s = Sheet();
            s.ParticleCap = 8;
            s.Profile("slash").Particles = "sparks";
            s.Profile("slash").ParticleCount = 10;
            p.AddRange(Problems(s));
            Assert.That(p, Has.Some.Contains("ParticleCap 8 out of range"));
            Assert.That(p, Has.Some.Contains("slash: ParticleCount 10 out of range [0, 8]"));
        }

        [Test]
        public void Weapon_profiles_follow_the_design()
        {
            var fx = Real.HitFx;
            Assert.That(fx.ForWeapon("Katana").Count, Is.EqualTo(2), "a delayed second hairline");
            Assert.That(fx.ForWeapon("Katana").Thickness, Is.LessThan(fx.ForWeapon("Greatsword").Thickness));
            Assert.That(fx.ForWeapon("Greatsword").Shake, Is.GreaterThan(fx.ForWeapon("Sword").Shake));
            Assert.That(fx.ForWeapon("Dagger").Count, Is.InRange(2, 3));
            Assert.That(fx.ForWeapon("Trident").Motion, Is.EqualTo(HitFxMotion.Prongs));
            Assert.That(fx.ForWeapon("Axe").Mark, Is.EqualTo("split"));
            Assert.That(fx.ForWeapon("Lantern").Particles, Is.EqualTo("embers"));
            Assert.That(fx.ForWeapon("Chakram").Motion, Is.EqualTo(HitFxMotion.Spin));
            foreach (var w in new[] { "Orb", "Rod", "Scepter", "Skullstaff", "Staff", "Tome", "Totem", "Wand" })
                Assert.That(fx.ForWeapon(w).Tint, Is.EqualTo("element"), w);
            foreach (var w in new[] { "Bow", "Crossbow", "Dart", "Javelin", "Sling" })
                Assert.That(fx.ForWeapon(w).Motion, Is.EqualTo(HitFxMotion.Projectile), w);
            foreach (var w in new[] { "Hammer", "Mace", "Morningstar", "Club" })
                Assert.That(fx.ForWeapon(w).Motion, Is.EqualTo(HitFxMotion.Crush), w);
        }

        [Test]
        public void An_item_weapon_type_without_its_own_profile_is_a_problem()
        {
            var spear = new ItemDef { Id = "ash_spear", WeaponType = "Spear" };
            var spear2 = new ItemDef { Id = "oak_spear", WeaponType = "Spear" };
            var katana = new ItemDef { Id = "blade", WeaponType = "Katana" };
            var p = Problems(Sheet(), null, null, spear, spear2, katana);
            Assert.That(p, Has.Exactly(1).Contains("weapon type 'Spear'"));
            Assert.That(p, Has.Some.Contains("has no profile of its own"));
            Assert.That(p, Has.None.Contains("Katana"));
        }

        [Test]
        public void The_fixture_sheet_is_clean_and_an_empty_sheet_is_skipped()
        {
            Assert.That(Problems(Sheet()), Is.Empty);
            Assert.That(Problems(new HitFxSheet { Default = "missing" }), Is.Empty);
        }

        [Test]
        public void Ids_must_be_present_and_unique()
        {
            var s = Sheet();
            s.Profiles.Add(P("slash"));
            s.Profiles.Add(new HitFxProfile { Motion = HitFxMotion.Arc });
            var p = Problems(s);
            Assert.That(p, Has.Some.Contains("slash: duplicate Id"));
            Assert.That(p, Has.Some.Contains("a profile with no Id"));
        }

        [Test]
        public void Enums_and_tokens_must_be_known()
        {
            var s = Sheet();
            var f = s.Profile("slash");
            f.Motion = (HitFxMotion)99;
            f.Duration = "Slow";
            f.Ease = "Linear";
            f.Particles = "blood";
            f.Mark = "x";
            f.Tint = "red";
            f.Accent = "#12345";
            var p = Problems(s);
            foreach (var want in new[] { "Motion", "Duration 'Slow'", "Ease 'Linear'", "Particles 'blood'", "Mark 'x'", "Tint 'red'", "Accent '#12345'" })
                Assert.That(p, Has.Some.Contains(want), want);
        }

        [Test]
        public void Hex_and_named_tints_pass()
        {
            var s = Sheet();
            s.Profile("slash").Tint = "element";
            s.Profile("slash").Accent = "#A8E05A";
            Assert.That(Problems(s), Is.Empty);
        }

        [Test]
        public void Numbers_must_be_in_range()
        {
            var s = Sheet();
            var f = s.Profile("slash");
            f.ArcDegrees = 400; f.Radius = 0; f.Thickness = 60; f.Count = 0; f.Stagger = -1;
            f.Trail = 2; f.Flash = -0.1f; f.HitStop = 4; f.Shake = 5;
            var p = Problems(s);
            foreach (var want in new[] { "ArcDegrees", "Radius", "Thickness", "Count", "Stagger", "Trail", "Flash", "HitStop", "Shake" })
                Assert.That(p, Has.Some.Contains(want), want);
        }

        [Test]
        public void Particles_and_their_count_must_agree()
        {
            var s = Sheet();
            s.Profile("slash").Particles = "sparks";
            s.Profile("pierce").ParticleCount = 3;
            s.Profile("blunt").Particles = "dust"; s.Profile("blunt").ParticleCount = 99;
            var p = Problems(s);
            Assert.That(p, Has.Some.Contains("slash: Particles 'sparks' with ParticleCount 0"));
            Assert.That(p, Has.Some.Contains("pierce: Particles 'none' with ParticleCount 3"));
            Assert.That(p, Has.Some.Contains("blunt: ParticleCount 99"));
        }

        [Test]
        public void Every_mapped_profile_id_must_exist()
        {
            var s = Sheet();
            s.Default = "nope";
            s.Weapons["Spear"] = "ghost";
            s.Types["bite"] = "fang";
            var p = Problems(s);
            Assert.That(p, Has.Some.Contains("Default: unknown profile 'nope'"));
            Assert.That(p, Has.Some.Contains("weapon Spear: unknown profile 'ghost'"));
            Assert.That(p, Has.Some.Contains("type bite: unknown profile 'fang'"));
        }

        [Test]
        public void Map_keys_must_be_real_attack_and_weapon_types()
        {
            var s = Sheet();
            s.Types["chomp"] = "bite";
            s.Weapons["Banana"] = "katana";
            var p = Problems(s);
            Assert.That(p, Has.Some.Contains("'chomp' is no attack type"));
            Assert.That(p, Has.Some.Contains("'Banana' is no weapon type"));
        }

        [Test]
        public void Every_attack_type_needs_a_profile()
        {
            var s = Sheet();
            s.Types.Remove("slam");
            Assert.That(Problems(s), Has.Some.Contains("attack type 'slam' has no profile"));
        }

        // GG-T3211: a monster's own bite or claw variant, mapped by class id or family.
        private static HitFxSheet Variants()
        {
            var s = Sheet();
            s.Profiles.Add(new HitFxProfile { Id = "bite-snap", Motion = HitFxMotion.Bite, ArcDegrees = 150, Variant = "bite" });
            s.Profiles.Add(new HitFxProfile { Id = "bite-gnaw", Motion = HitFxMotion.Bite, ArcDegrees = 140, Count = 6, Variant = "bite" });
            s.Enemies["wolf"] = "bite-snap";
            s.Enemies["rat02"] = "bite-gnaw";
            return s;
        }

        private static List<string> VariantProblems(HitFxSheet fx, params string[] enemyIds)
        {
            var types = Types();
            types.Enemies["rat"] = "bite";
            var db = new ContentDb { HitFx = fx, AttackTypes = types, VfxPrefabs = new VfxCatalog() };
            foreach (var id in enemyIds) db.Classes[id] = new ClassDef { Id = id, Team = Team.Enemy };
            var p = new List<string>();
            HitFxSheet.Validate(db, p);
            return p;
        }

        [Test]
        public void A_monster_draws_its_own_variant_by_id_or_family()
        {
            var types = Types();
            types.Enemies["rat"] = "bite";
            Assert.That(Variants().ForHit(types, "wolf03", null, null, null).Id, Is.EqualTo("bite-snap"));
            Assert.That(Variants().ForHit(types, "rat02", null, null, null).Id, Is.EqualTo("bite-gnaw"));
            Assert.That(Variants().ForHit(types, "rat01", null, null, null).Id, Is.EqualTo("bite"), "an unmapped id keeps its type's profile");
        }

        [Test]
        public void A_collision_note_or_a_skill_of_another_type_overrides_the_variant()
        {
            Assert.That(Variants().ForHit(Types(), "wolf03", null, null, "Slam!").Id, Is.EqualTo("slam"));
            Assert.That(Variants().ForHit(Types(), "wolf03", null, "cleave", null).Id, Is.EqualTo("slash"));
        }

        [Test]
        public void Mapped_variants_validate_clean()
        {
            Assert.That(VariantProblems(Variants(), "wolf00", "wolf01", "rat02"), Is.Empty);
        }

        [Test]
        public void Every_monster_of_a_type_with_variants_must_draw_one()
        {
            var p = VariantProblems(Variants(), "wolf00", "rat02", "rat05");
            Assert.That(p, Has.Some.Contains("enemy class 'rat05' attacks 'bite' but draws no bite variant"));
        }

        [Test]
        public void Every_variant_must_be_drawn_by_some_monster()
        {
            var p = VariantProblems(Variants(), "wolf00");
            Assert.That(p, Has.Some.Contains("bite-gnaw: no monster draws this variant"));
            Assert.That(p, Has.Some.Contains("enemy 'rat02' is no class id or family"));
        }

        [Test]
        public void A_variant_must_match_the_monsters_attack_type()
        {
            var s = Variants();
            s.Profile("bite-gnaw").Variant = "slash";
            s.Enemies["boar"] = "slash";
            var p = VariantProblems(s, "wolf00", "rat02", "boar");
            Assert.That(p, Has.Some.Contains("class 'rat02' attacks 'bite' but draws 'bite-gnaw', a slash variant"));
            Assert.That(p, Has.Some.Contains("enemy boar: 'slash' is no monster variant"));
        }

        [Test]
        public void Every_real_claw_and_bite_monster_draws_a_variant_and_every_variant_is_drawn()
        {
            var fx = Real.HitFx;
            var variants = fx.Profiles.Where(f => f.Variant != null).ToList();
            Assert.That(variants.Count(f => f.Variant == "claw"), Is.GreaterThanOrEqualTo(5));
            Assert.That(variants.Count(f => f.Variant == "bite"), Is.GreaterThanOrEqualTo(5));
            foreach (var c in Real.Classes.Values.Where(c => c.Team == Team.Enemy))
            {
                string natural = Real.AttackTypes.ForClass(c.Id);
                if (natural != "claw" && natural != "bite") continue;
                var drawn = fx.ForHit(Real.AttackTypes, c.Id, null, null, null);
                Assert.That(drawn.Variant, Is.EqualTo(natural), c.Id);
            }
            var drawnIds = new HashSet<string>(Real.Classes.Values.Select(c => fx.ForEnemy(c.Id)?.Id).Where(id => id != null));
            foreach (var f in variants) Assert.That(drawnIds, Does.Contain(f.Id), f.Id);
            foreach (var f in variants) Assert.That(f.ParticleCount * 4, Is.LessThanOrEqualTo(fx.ParticleCap), f.Id);
        }

        [Test]
        public void A_prefab_must_be_in_the_vfx_catalog()
        {
            var s = Sheet();
            s.Profile("slam").Prefab = "fx_missing";
            s.Profile("blunt").Prefab = "fx_dust";
            var vfx = new VfxCatalog { Effects = { new VfxPrefabDef { Id = "fx_dust" } } };
            var p = Problems(s, vfx: vfx);
            Assert.That(p, Has.Some.Contains("slam: Prefab 'fx_missing' is not in vfx.json"));
            Assert.That(p, Has.None.Contains("fx_dust"));
        }
    }
}
