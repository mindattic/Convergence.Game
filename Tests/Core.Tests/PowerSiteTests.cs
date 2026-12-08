using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Bot;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>Places of power and leylines (BIBLE 14.26, GG-T2441): the boost on an ability cast from a site and off it,
    /// the school bonus, the leyline pincer, a foe shoved off its site losing the boost, spawn (authored and rolled), the
    /// content check, and what the hero bot and the foes make of a site. Written, not run.</summary>
    public class PowerSiteTests
    {
        private static PowerSiteDef Site(PowerSiteKind kind, DamageType? school, params (int x, int y)[] tiles)
        {
            var site = new PowerSiteDef { Kind = kind, School = school };
            foreach (var t in tiles) site.Tiles.Add(new Coord(t.x, t.y));
            return site;
        }

        private static StageDef With(StageDef stage, params PowerSiteDef[] sites)
        {
            stage.PowerSites.AddRange(sites);
            return stage;
        }

        private static Unit Enemy(BattleState s, string cls) => s.Units.First(u => u.Def.Id == cls && u.Alive);

        /// <summary>The knight at (2,4) casts Fireball at the tank at (2,0); returns the events and the damage it took.</summary>
        private static (List<BattleEvent> ev, int damage, Unit knight) Fireball(params PowerSiteDef[] sites)
        {
            var db = Mini();
            var (s, _) = Battle(db, With(Stage(("tank", 2, 0)), sites), ("knight", 2, 4), ("cleric", 5, 7));
            var k = Hero(s, "knight");
            var tank = Enemy(s, "tank");
            k.Bar[0] = new AbilitySlot { AbilityId = "fireball" };
            GrantMana(s, 3);
            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = new Coord(2, 0) });
            return (ev, ev.OfType<DamagedEvent>().First(d => d.TargetId == tank.Id && d.SourceId == k.Id).Amount, k);
        }

        private static int FireballDamage(Unit k, float bonus) =>
            (int)Math.Round(18 * Formulas.CasterPower(Mini().Abilities["fireball"], k) * k.OutgoingDamageMultiplier * (1f + bonus));

        // ── the boost ──────────────────────────────────────────────────────────

        [Test]
        public void A_spell_cast_off_every_site_is_not_boosted()
        {
            var (ev, damage, k) = Fireball(Site(PowerSiteKind.Place, null, (4, 4)));
            Assert.That(ev.OfType<PowerBoostEvent>(), Is.Empty);
            Assert.That(damage, Is.EqualTo(FireballDamage(k, 0f)));
        }

        [Test]
        public void A_spell_cast_from_a_place_of_power_deals_more_and_says_so()
        {
            var (ev, damage, k) = Fireball(Site(PowerSiteKind.Place, null, (2, 4)));
            var boost = ev.OfType<PowerBoostEvent>().Single();
            Assert.That(boost.UnitId, Is.EqualTo(k.Id));
            Assert.That(boost.AbilityId, Is.EqualTo("fireball"));
            Assert.That(boost.Kind, Is.EqualTo(PowerSiteKind.Place));
            Assert.That(boost.Percent, Is.EqualTo(25));
            Assert.That(boost.SchoolMatch, Is.False);
            Assert.That(boost.Pincer, Is.False);
            Assert.That(boost.SiteIndex, Is.EqualTo(0));
            Assert.That(damage, Is.EqualTo(FireballDamage(k, BattleConfig.PowerPlaceBonus)));
            Assert.That(ev.IndexOf(boost), Is.LessThan(ev.FindIndex(e => e is DamagedEvent)), "announced before the boosted hit");
        }

        [Test]
        public void A_leyline_boosts_less_than_a_place_and_a_place_outranks_it_on_a_shared_tile()
        {
            var (ev, damage, k) = Fireball(Site(PowerSiteKind.Leyline, null, (2, 4), (3, 4)));
            Assert.That(ev.OfType<PowerBoostEvent>().Single().Percent, Is.EqualTo(10));
            Assert.That(damage, Is.EqualTo(FireballDamage(k, BattleConfig.PowerLeylineBonus)));

            var (ev2, damage2, k2) = Fireball(Site(PowerSiteKind.Leyline, null, (2, 4), (3, 4)), Site(PowerSiteKind.Place, null, (2, 4)));
            var boost = ev2.OfType<PowerBoostEvent>().Single();
            Assert.That(boost.Kind, Is.EqualTo(PowerSiteKind.Place));
            Assert.That(boost.SiteIndex, Is.EqualTo(1));
            Assert.That(damage2, Is.EqualTo(FireballDamage(k2, BattleConfig.PowerPlaceBonus)), "the bonuses never add");
        }

        [Test]
        public void A_site_of_the_abilitys_school_adds_the_school_bonus_and_another_school_does_not()
        {
            var (ev, damage, k) = Fireball(Site(PowerSiteKind.Place, DamageType.Fire, (2, 4)));
            var boost = ev.OfType<PowerBoostEvent>().Single();
            Assert.That(boost.SchoolMatch, Is.True);
            Assert.That(boost.School, Is.EqualTo(DamageType.Fire));
            Assert.That(boost.Percent, Is.EqualTo(40));
            Assert.That(damage, Is.EqualTo(FireballDamage(k, BattleConfig.PowerPlaceBonus + BattleConfig.PowerSchoolBonus)));

            var (ev2, damage2, k2) = Fireball(Site(PowerSiteKind.Place, DamageType.Ice, (2, 4)));
            Assert.That(ev2.OfType<PowerBoostEvent>().Single().SchoolMatch, Is.False);
            Assert.That(damage2, Is.EqualTo(FireballDamage(k2, BattleConfig.PowerPlaceBonus)));
        }

        [Test]
        public void A_heal_cast_from_a_place_of_power_mends_more()
        {
            int Mend(bool onSite, out int expected)
            {
                var db = Mini();
                var stage = With(Stage(("tank", 2, 0)), Site(PowerSiteKind.Place, null, onSite ? (4, 6) : (0, 3)));
                var (s, _) = Battle(db, stage, ("knight", 4, 7), ("cleric", 4, 6));
                var c = Hero(s, "cleric");
                var k = Hero(s, "knight");
                k.Hp = 1;
                c.Bar[0] = new AbilitySlot { AbilityId = "heal" };
                GrantMana(s, 3);
                var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = c.Id, Slot = 0, Target = k.Pos });
                Assert.That(ev.OfType<PowerBoostEvent>().Count(), Is.EqualTo(onSite ? 1 : 0));
                int raw = Math.Max(1, (int)Math.Round(25 * Formulas.HealPower(c) * (onSite ? 1f + BattleConfig.PowerPlaceBonus : 1f)));
                expected = Math.Min(k.MaxHp - 1, raw);
                return ev.OfType<HealedEvent>().First(h => h.TargetId == k.Id).Amount;
            }
            int off = Mend(false, out int offExpected);
            int on = Mend(true, out int onExpected);
            Assert.That(off, Is.EqualTo(offExpected));
            Assert.That(on, Is.EqualTo(onExpected));
            Assert.That(on, Is.GreaterThanOrEqualTo(off));
        }

        [Test]
        public void An_item_and_an_ability_that_neither_harms_nor_heals_gain_nothing()
        {
            var place = Site(PowerSiteKind.Place, DamageType.Fire, (2, 4));
            Assert.That(PowerSites.AbilityBonus(place, new AbilityDef { Id = "tonic", Kind = AbilityKind.Item, BaseHeal = 30 }), Is.EqualTo(0f));
            Assert.That(PowerSites.AbilityBonus(null, Mini().Abilities["fireball"]), Is.EqualTo(0f));

            var db = Mini();
            var (s, _) = Battle(db, With(Stage(("tank", 2, 0)), place), ("knight", 2, 4), ("cleric", 5, 7));
            var k = Hero(s, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = "quicken" };
            GrantMana(s, 3);
            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = new Coord(5, 7) });
            Assert.That(ev.OfType<AbilityResolvedEvent>().Any(r => r.AbilityId == "quicken"), Is.True);
            Assert.That(ev.OfType<PowerBoostEvent>(), Is.Empty);
        }

        [Test]
        public void A_two_by_two_unit_draws_on_a_site_any_of_its_tiles_touches_and_a_body_draws_nothing()
        {
            var db = Mini();
            var (s, _) = Battle(db, With(Stage(("boss", 2, 1), ("goblin", 0, 0)), Site(PowerSiteKind.Place, null, (3, 2))), ("knight", 0, 7), ("cleric", 5, 7));
            var boss = Enemy(s, "boss");
            Assert.That(PowerSites.Under(s, boss), Is.Not.Null, "its far corner is on the place");
            Assert.That(PowerSites.Under(s, Enemy(s, "goblin")), Is.Null);
            Assert.That(PowerSites.StandValue(s, boss, boss.Pos), Is.EqualTo(PowerSites.PlaceStandValue));
            Assert.That(PowerSites.At(s, new Coord(3, 2)), Is.SameAs(s.PowerSites[0]));
            Assert.That(PowerSites.At(s, new Coord(2, 1)), Is.Null);
        }

        // ── the leyline pincer ─────────────────────────────────────────────────

        /// <summary>The cleric at (2,3) and the knight walking to (4,3) pincer the goblin at (3,3); returns the events and
        /// the first blow's damage.</summary>
        private static (List<BattleEvent> ev, int firstBlow, int knightId, int clericId) Pincer(params PowerSiteDef[] sites)
        {
            var db = Mini();
            var (s, _) = Battle(db, With(Stage(("goblin", 3, 3), ("tank", 0, 0)), sites), ("cleric", 2, 3), ("knight", 5, 3));
            var knight = Hero(s, "knight");
            int goblin = Enemy(s, "goblin").Id;
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = knight.Id, Path = P((4, 3)) });
            Assert.That(ev.OfType<PincerFormedEvent>().Count(), Is.EqualTo(1));
            return (ev, ev.OfType<DamagedEvent>().First(d => d.TargetId == goblin).Amount, knight.Id, Hero(s, "cleric").Id);
        }

        [Test]
        public void A_pincer_with_both_ends_on_one_leyline_hits_harder_and_says_so_once()
        {
            var plain = Pincer();
            Assert.That(plain.ev.OfType<PowerBoostEvent>(), Is.Empty);

            var lined = Pincer(Site(PowerSiteKind.Leyline, null, (2, 3), (3, 3), (4, 3)));
            var boost = lined.ev.OfType<PowerBoostEvent>().Single();
            Assert.That(boost.Pincer, Is.True);
            Assert.That(boost.Kind, Is.EqualTo(PowerSiteKind.Leyline));
            Assert.That(boost.Percent, Is.EqualTo(20));
            Assert.That(boost.AbilityId, Is.Null);
            Assert.That(new[] { boost.UnitId, boost.PartnerId }, Is.EquivalentTo(new[] { lined.knightId, lined.clericId }));
            Assert.That(lined.firstBlow, Is.GreaterThan(plain.firstBlow));
        }

        [Test]
        public void A_pincer_with_one_end_off_the_leyline_or_on_two_leylines_or_on_places_gets_nothing()
        {
            var oneEnd = Pincer(Site(PowerSiteKind.Leyline, null, (3, 3), (4, 3), (4, 4)));
            Assert.That(oneEnd.ev.OfType<PowerBoostEvent>(), Is.Empty);

            var twoLines = Pincer(Site(PowerSiteKind.Leyline, null, (2, 3), (2, 4)), Site(PowerSiteKind.Leyline, null, (4, 3), (4, 4)));
            Assert.That(twoLines.ev.OfType<PowerBoostEvent>(), Is.Empty);

            var places = Pincer(Site(PowerSiteKind.Place, null, (2, 3)), Site(PowerSiteKind.Place, null, (4, 3)));
            Assert.That(places.ev.OfType<PowerBoostEvent>(), Is.Empty, "a place of power does nothing for plain blows");
            Assert.That(places.firstBlow, Is.EqualTo(Pincer().firstBlow));
        }

        // ── foes use them too, until they are shoved off ───────────────────────

        /// <summary>Guards until the witch's charge resolves; returns every event from then back to the start.</summary>
        private static List<BattleEvent> UntilTheChargeLands(BattleState s, Unit witch, List<BattleEvent> soFar)
        {
            var all = new List<BattleEvent>(soFar);
            for (int i = 0; i < 40 && !s.IsOver && !all.Any(e => e is AbilityResolvedEvent r && r.CasterId == witch.Id); i++)
                all.AddRange(Turn(s, new ShieldCommand()));
            Assert.That(all.Any(e => e is AbilityResolvedEvent r && r.CasterId == witch.Id), Is.True, "the witch's charge resolved");
            return all;
        }

        [Test]
        public void A_foes_charge_loosed_from_a_place_of_power_is_boosted()
        {
            var db = Mini();
            var (s, _) = Battle(db, With(Stage(("witch", 2, 3)), Site(PowerSiteKind.Place, null, (2, 3))), ("knight", 2, 7), ("cleric", 5, 7));
            var witch = Enemy(s, "witch");
            Assert.That(PowerSites.Under(s, witch), Is.Not.Null);
            var all = UntilTheChargeLands(s, witch, new List<BattleEvent>());
            var boost = all.OfType<PowerBoostEvent>().First(b => b.UnitId == witch.Id);
            Assert.That(boost.AbilityId, Is.EqualTo("charge_bolt"));
            Assert.That(boost.Percent, Is.EqualTo(25));
        }

        [Test]
        public void Shoving_a_foe_off_its_place_of_power_removes_its_boost()
        {
            var db = Mini();
            var (s, _) = Battle(db, With(Stage(("witch", 2, 3)), Site(PowerSiteKind.Place, null, (2, 3))), ("knight", 2, 4), ("cleric", 5, 7));
            var witch = Enemy(s, "witch");
            var k = Hero(s, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = "shield_bash" };
            Assert.That(PowerSites.Under(s, witch), Is.Not.Null, "it starts on the place");

            var ev = Turn(s, new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = new Coord(2, 3) });

            Assert.That(ev.OfType<DisplacedEvent>().Any(d => d.UnitId == witch.Id), Is.True);
            Assert.That(witch.Alive, Is.True);
            Assert.That(witch.Pos, Is.Not.EqualTo(new Coord(2, 3)));
            Assert.That(PowerSites.Under(s, witch), Is.Null);
            Assert.That(PowerSites.AbilityBonus(PowerSites.Under(s, witch), db.Abilities["charge_bolt"]), Is.EqualTo(0f));
            var all = UntilTheChargeLands(s, witch, ev);
            Assert.That(all.OfType<PowerBoostEvent>().Any(b => b.UnitId == witch.Id), Is.False, "off the place, its charge is plain");
        }

        // ── spawn ──────────────────────────────────────────────────────────────

        [Test]
        public void Authored_sites_are_copied_at_setup_less_tiles_off_the_board_or_under_a_block()
        {
            var db = Mini();
            var stage = With(Stage(("tank", 2, 0)),
                Site(PowerSiteKind.Place, DamageType.Holy, (3, 3)),
                Site(PowerSiteKind.Leyline, null, (0, 4), (1, 4), (2, 4), (9, 9)),
                Site(PowerSiteKind.Place, null, (1, 2)));
            stage.Blocks.Add(new Coord(1, 4));
            stage.Blocks.Add(new Coord(1, 2));
            var (s, _) = Battle(db, stage, ("knight", 0, 7), ("cleric", 5, 7));

            Assert.That(s.PowerSites.Count, Is.EqualTo(2), "the place under a block is dropped whole");
            Assert.That(s.PowerSites[0].Kind, Is.EqualTo(PowerSiteKind.Place));
            Assert.That(s.PowerSites[0].School, Is.EqualTo(DamageType.Holy));
            Assert.That(s.PowerSites[0], Is.Not.SameAs(stage.PowerSites[0]), "the battle holds its own copy");
            Assert.That(s.PowerSites[1].Tiles, Is.EquivalentTo(new[] { new Coord(0, 4), new Coord(2, 4) }));
        }

        private static BattleState Rolled(StageDef stage, int seed, bool roll)
        {
            var setup = new BattleSetup { Stage = stage, Seed = seed, UnlockedSlots = 5, PowerSiteRoll = roll };
            setup.Party.Add(new HeroSpec { ClassId = "knight", Start = new Coord(0, 7) });
            setup.Party.Add(new HeroSpec { ClassId = "cleric", Start = new Coord(5, 7) });
            return BattleEngine.Create(Mini(), setup, new List<BattleEvent>());
        }

        [Test]
        public void A_stage_with_no_sites_rolls_at_most_one_place_of_power_on_a_free_middle_tile()
        {
            int rolled = 0;
            for (int seed = 0; seed < 200; seed++)
            {
                var stage = Stage(("tank", 2, 0));
                stage.Blocks.Add(new Coord(2, 3));
                var s = Rolled(stage, seed, roll: true);
                Assert.That(s.PowerSites.Count, Is.LessThanOrEqualTo(1), $"seed {seed}");
                if (s.PowerSites.Count == 0) continue;
                rolled++;
                var site = s.PowerSites[0];
                Assert.That(site.Kind, Is.EqualTo(PowerSiteKind.Place), $"seed {seed}");
                Assert.That(site.Tiles.Count, Is.EqualTo(1), $"seed {seed}");
                Assert.That(site.Tiles[0].Y, Is.InRange(BattleConfig.PowerSiteRollMinRow, BattleConfig.PowerSiteRollMaxRow), $"seed {seed}");
                Assert.That(site.Tiles[0], Is.Not.EqualTo(new Coord(2, 3)), $"seed {seed}: never under a block");
                var again = Rolled(stage, seed, roll: true);
                Assert.That(again.PowerSites.Count, Is.EqualTo(1), $"seed {seed}: the same on a replay");
                Assert.That(again.PowerSites[0].Tiles[0], Is.EqualTo(site.Tiles[0]), $"seed {seed}");
                Assert.That(again.PowerSites[0].School, Is.EqualTo(site.School), $"seed {seed}");
            }
            Assert.That(rolled, Is.GreaterThan(0), "some battles roll one");
            Assert.That(rolled, Is.LessThan(200), "most do not");
        }

        [Test]
        public void No_roll_without_the_setups_say_so_and_none_on_a_stage_that_authors_sites()
        {
            for (int seed = 0; seed < 50; seed++)
            {
                Assert.That(Rolled(Stage(("tank", 2, 0)), seed, roll: false).PowerSites, Is.Empty, $"seed {seed}");
                var authored = Rolled(With(Stage(("tank", 2, 0)), Site(PowerSiteKind.Leyline, null, (0, 4), (1, 4))), seed, roll: true);
                Assert.That(authored.PowerSites.Count, Is.EqualTo(1), $"seed {seed}");
                Assert.That(authored.PowerSites[0].Kind, Is.EqualTo(PowerSiteKind.Leyline), $"seed {seed}");
            }
        }

        // ── the content check ──────────────────────────────────────────────────

        private static List<string> Problems(params PowerSiteDef[] sites)
        {
            var db = Mini();
            var stage = With(Stage(("goblin", 2, 0)), sites);
            stage.Id = "sited";
            stage.Blocks.Add(new Coord(5, 5));
            db.Stages[stage.Id] = stage;
            return ContentLoader.Validate(db).Where(p => p.Contains("power site")).ToList();
        }

        [Test]
        public void Well_formed_sites_pass_the_content_check()
        {
            Assert.That(Problems(
                Site(PowerSiteKind.Place, DamageType.Fire, (1, 3)),
                Site(PowerSiteKind.Place, null, (3, 3), (4, 3), (3, 4), (4, 4)),
                Site(PowerSiteKind.Leyline, null, (1, 3), (2, 3), (3, 3)), // a leyline may cross a place
                Site(PowerSiteKind.Leyline, DamageType.Ice, (0, 5), (0, 6), (1, 6))), Is.Empty);
        }

        [Test]
        public void Malformed_sites_fail_the_content_check()
        {
            Assert.That(Problems(Site(PowerSiteKind.Place, null)), Has.Some.Contains("needs Tiles"));
            Assert.That(Problems(Site(PowerSiteKind.Place, null, (1, 3), (2, 3))), Has.Some.Contains("a place of power is one tile or a 2x2"));
            Assert.That(Problems(Site(PowerSiteKind.Place, null, (1, 3), (2, 3), (3, 3), (4, 3))), Has.Some.Contains("a place of power is one tile or a 2x2"));
            Assert.That(Problems(Site(PowerSiteKind.Leyline, null, (1, 3))), Has.Some.Contains("a leyline needs two or more tiles"));
            Assert.That(Problems(Site(PowerSiteKind.Leyline, null, (1, 3), (3, 3))), Has.Some.Contains("must join edge to edge"));
            Assert.That(Problems(Site(PowerSiteKind.Leyline, null, (1, 3), (2, 4))), Has.Some.Contains("must join edge to edge"), "a diagonal is no join");
            Assert.That(Problems(Site(PowerSiteKind.Place, null, (6, 3))), Has.Some.Contains("is off the board"));
            Assert.That(Problems(Site(PowerSiteKind.Place, null, (5, 5))), Has.Some.Contains("is under a block"));
            Assert.That(Problems(Site(PowerSiteKind.Leyline, null, (1, 3), (2, 3), (1, 3))), Has.Some.Contains("listed twice"));
            Assert.That(Problems(Site(PowerSiteKind.Place, null, (1, 3)), Site(PowerSiteKind.Place, null, (1, 3))), Has.Some.Contains("already belongs to another"));
        }

        // ── the bots ───────────────────────────────────────────────────────────

        [Test]
        public void The_hero_bot_values_parking_on_a_site_and_loses_it_by_leaving()
        {
            var db = Mini();
            var stage = With(Stage(("tank", 0, 0)), Site(PowerSiteKind.Place, null, (2, 4)), Site(PowerSiteKind.Leyline, null, (4, 5), (5, 5)));
            var (s, _) = Battle(db, stage, ("knight", 2, 5), ("cleric", 4, 5));
            var k = Hero(s, "knight");
            var c = Hero(s, "cleric");

            Assert.That(HeroBot.PowerSiteValue(s, BattleEngine.PreviewMove(s, k.Id, P((2, 4))), k), Is.EqualTo(PowerSites.PlaceStandValue));
            Assert.That(HeroBot.PowerSiteValue(s, BattleEngine.PreviewMove(s, k.Id, P((2, 6))), k), Is.EqualTo(0f));
            Assert.That(HeroBot.PowerSiteValue(s, BattleEngine.PreviewMove(s, c.Id, P((4, 6))), c), Is.EqualTo(-PowerSites.LeylineStandValue));
            Assert.That(HeroBot.PowerSiteValue(s, BattleEngine.PreviewMove(s, c.Id, P((5, 5))), c), Is.EqualTo(0f), "along the leyline is no gain");
            Assert.That(PowerSites.PlaceStandValue, Is.GreaterThan(PowerSites.LeylineStandValue));
            Assert.That(PowerSites.PlaceStandValue, Is.LessThan(10f), "below a pincer's worth");
        }

        [Test]
        public void The_hero_bot_values_a_drag_that_swaps_a_foe_off_its_site()
        {
            var db = Mini();
            var (s, _) = Battle(db, With(Stage(("tank", 2, 4)), Site(PowerSiteKind.Place, null, (2, 4))), ("knight", 2, 5), ("cleric", 5, 7));
            var k = Hero(s, "knight");
            var tank = Enemy(s, "tank");
            var pv = BattleEngine.PreviewMove(s, k.Id, P((2, 4), (2, 3)));
            Assume.That(pv.Positions.TryGetValue(tank.Id, out var to) && to != tank.Pos, "the drag displaces the tank");
            Assert.That(HeroBot.PowerSiteValue(s, pv, k), Is.EqualTo(PowerSites.PlaceStandValue), "the foe lost its place; the knight walked on through");
        }

        [Test]
        public void A_shove_is_worth_what_the_foe_loses_by_leaving_its_site()
        {
            var db = Mini();
            var stage = With(Stage(("tank", 2, 3), ("goblin", 4, 3)), Site(PowerSiteKind.Place, null, (2, 3)), Site(PowerSiteKind.Leyline, null, (2, 2), (3, 2)),
                Site(PowerSiteKind.Place, null, (4, 3), (5, 3), (4, 4), (5, 4)));
            var (s, _) = Battle(db, stage, ("knight", 2, 7), ("cleric", 5, 7));
            var tank = Enemy(s, "tank");
            var goblin = Enemy(s, "goblin");

            Assert.That(PowerSites.ShoveOffValue(s, tank, new Coord(0, 1), 2), Is.EqualTo(PowerSites.PlaceStandValue), "onto bare floor");
            Assert.That(PowerSites.ShoveOffValue(s, tank, new Coord(0, -1), 1), Is.EqualTo(PowerSites.PlaceStandValue - PowerSites.LeylineStandValue), "onto a leyline");
            Assert.That(PowerSites.ShoveOffValue(s, goblin, new Coord(1, 0), 1), Is.EqualTo(0f), "still on the 2x2 place");
            Assert.That(PowerSites.ShoveOffValue(s, goblin, new Coord(-1, 0), 1), Is.EqualTo(PowerSites.PlaceStandValue));
            Assert.That(PowerSites.ShoveOffValue(s, goblin, new Coord(-1, 0), 3), Is.EqualTo(PowerSites.PlaceStandValue), "it stops short of the tank, off the place");
            Assert.That(PowerSites.ShoveOffValue(s, Hero(s, "knight"), new Coord(0, -1), 2), Is.EqualTo(0f), "a unit on no site has nothing to lose");
        }

        [Test]
        public void A_foe_steps_onto_a_place_of_power_beside_its_path()
        {
            Coord Step(bool site)
            {
                var db = Mini();
                var stage = Stage(("wolf", 2, 2));
                if (site) With(stage, Site(PowerSiteKind.Place, null, (1, 2)));
                var (s, _) = Battle(db, stage, ("knight", 2, 7), ("cleric", 5, 7));
                return EnemyPlanner.PlanStep(s, Enemy(s, "wolf"));
            }
            Assert.That(Step(site: false), Is.Not.EqualTo(new Coord(1, 2)), "with no site it closes on the knight");
            Assert.That(Step(site: true), Is.EqualTo(new Coord(1, 2)));
        }

        [Test]
        public void A_foe_whose_charge_shoves_aims_it_at_the_hero_on_a_site()
        {
            var db = Mini();
            var (s, _) = Battle(db, With(Stage(("wolf", 2, 1)), Site(PowerSiteKind.Place, null, (2, 4))), ("knight", 2, 4), ("cleric", 3, 2));
            var wolf = Enemy(s, "wolf");
            var knight = Hero(s, "knight");
            var heroes = s.LivingList(Team.Hero);
            var ram = new AbilityDef { Id = "ram", Name = "Ram", Kind = AbilityKind.Spell, Knockback = 2, Shape = TargetShape.SingleActor };
            var hook = new AbilityDef { Id = "hook", Name = "Hook", Kind = AbilityKind.Spell, Pull = 2, Shape = TargetShape.SingleActor };
            var bolt = db.Abilities["charge_bolt"];

            Assert.That(EnemyPlanner.ShoveOffTarget(s, wolf, ram, heroes), Is.SameAs(knight));
            Assert.That(EnemyPlanner.ShoveOffTarget(s, wolf, hook, heroes), Is.SameAs(knight));
            Assert.That(EnemyPlanner.ShoveOffTarget(s, wolf, bolt, heroes), Is.Null, "a charge that moves nobody picks by personality");

            s.PowerSites.Clear();
            Assert.That(EnemyPlanner.ShoveOffTarget(s, wolf, ram, heroes), Is.Null, "no site, no preference");
        }
    }
}
