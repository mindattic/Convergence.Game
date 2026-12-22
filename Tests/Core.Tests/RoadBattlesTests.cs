using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.World;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T2819: road fights (RoadBattles): bias-weighted, family-kept, deterministic picks and short encounters;
    /// GG-T2993: one wave each, and chain hunting.</summary>
    public class RoadBattlesTests
    {
        private static LibraryBattle Battle(string id, BattleKind kind, string foe, int tier = 1, string region = "r")
        {
            var stage = new StageDef();
            for (int i = 0; i < 3; i++)
            {
                var w = new WaveDef();
                w.Enemies.Add(new SpawnDef { Class = foe + "0" + i });
                stage.Waves.Add(w);
            }
            return new LibraryBattle { Id = id, Kind = kind, Region = region, Tier = tier, Stage = stage };
        }

        private static ClassDef Class(string id)
        {
            var c = new ClassDef { Id = id };
            if (id.StartsWith("wolf")) c.Tags.Add("Beast");
            if (id.StartsWith("ganger")) c.Tags.Add("Humanoid");
            return c;
        }

        private static readonly List<LibraryBattle> Library = new List<LibraryBattle>
        {
            Battle("a-wolves", BattleKind.Hunt, "wolf"),
            Battle("b-gangers", BattleKind.Ambush, "ganger"),
            Battle("c-guardian", BattleKind.Guardian, "wolf"),
            Battle("d-elsewhere", BattleKind.Ambush, "wolf", region: "other"),
        };

        [Test]
        public void Pick_is_deterministic_and_keeps_to_kinds_and_region()
        {
            for (double roll = 0; roll < 1; roll += 0.05)
            {
                var a = RoadBattles.Pick(Library, "r", RoadBattles.EncounterKinds, 0, 0, null, RoadEncounterBias.Mixed, Class, roll);
                var b = RoadBattles.Pick(Library, "r", RoadBattles.EncounterKinds, 0, 0, null, RoadEncounterBias.Mixed, Class, roll);
                Assert.That(a, Is.SameAs(b));
                Assert.That(a.Id, Is.AnyOf("a-wolves", "b-gangers"));
            }
            Assert.That(RoadBattles.Pick(Library, "r", RoadBattles.SetPieceKinds, 0, 0, null, RoadEncounterBias.Mixed, Class, 0.5).Id,
                Is.EqualTo("c-guardian"));
        }

        [Test]
        public void Bias_weights_the_pick_and_families_filter_it()
        {
            int wolves = 0;
            for (int i = 0; i < 100; i++)
                if (RoadBattles.Pick(Library, "r", RoadBattles.EncounterKinds, 0, 0, null, RoadEncounterBias.Beasts, Class, i / 100.0).Id == "a-wolves") wolves++;
            Assert.That(wolves, Is.GreaterThan(70));

            var families = new HashSet<string> { "ganger" };
            Assert.That(RoadBattles.Pick(Library, "r", RoadBattles.EncounterKinds, 0, 0, families, RoadEncounterBias.Beasts, Class, 0.1).Id,
                Is.EqualTo("b-gangers"));
        }

        [Test]
        public void Encounter_roll_is_fixed_per_arrival()
        {
            Assert.That(RoadBattles.EncounterRoll("r", "x~0", 3), Is.EqualTo(RoadBattles.EncounterRoll("r", "x~0", 3)));
            Assert.That(RoadBattles.FamilyOf("wolf03"), Is.EqualTo("wolf"));
        }

        [Test]
        public void A_fight_under_way_and_a_wipe_survive_a_save_round_trip()
        {
            var s = new SaveData();
            var st = RegionRoad.State(s, "r");
            st.AfterWipe = true;
            RoadBattles.Begin(s, new RoadBattle { RegionId = "r", DotId = "r~3", AfterWipe = true });
            var back = SaveFiles.Deserialize(SaveFiles.Serialize(s));
            var b = back.Roads["r"];
            Assert.That(b.AfterWipe, Is.True);
            Assert.That(b.Fight, Is.Not.Null);
            Assert.That(b.Fight.DotId, Is.EqualTo("r~3"));
            Assert.That(b.Fight.SetPiece, Is.False);
            Assert.That(b.Fight.AfterWipe, Is.True);

            RoadBattles.End(back, new RoadBattle { RegionId = "r" });
            Assert.That(SaveFiles.Deserialize(SaveFiles.Serialize(back)).Roads["r"].Fight, Is.Null);
        }

        [Test]
        public void Resume_with_no_fight_or_content_gone_is_null_and_clears_the_record()
        {
            var s = new SaveData();
            Assert.That(RoadBattles.Resume(new ContentDb(), s, "r"), Is.Null);
            RoadBattles.Begin(s, new RoadBattle { RegionId = "r", DotId = "gone", SetPiece = true });
            Assert.That(RoadBattles.Resume(new ContentDb(), s, "r"), Is.Null);
            Assert.That(RegionRoad.State(s, "r").Fight, Is.Null);
        }

        /// <summary>GG-T3725: no region borrows another's fights: each has every kind, and enough of it is made of its own
        /// stage foes that the picker's family filter keeps to them.</summary>
        [Test]
        public void Every_region_has_its_own_road_battles_of_every_kind()
        {
            var c = Real;
            foreach (var t in c.Campaign.Themes)
            {
                var families = RoadBattles.RegionFamilies(c, t);
                foreach (var kind in RoadBattles.EncounterKinds.Concat(RoadBattles.SetPieceKinds))
                {
                    var own = c.Battles.Where(b => b.Kind == kind && b.Region == t.Id).ToList();
                    Assert.That(own, Is.Not.Empty, $"{t.Id} {kind}");
                    if (kind == BattleKind.GameAnimals) continue; // game never stands on a stage
                    Assert.That(own.Any(b => b.Stage.Waves.All(w => w.Enemies.All(e => families.Contains(RoadBattles.FamilyOf(e.Class))))),
                        Is.True, $"{t.Id} {kind} from its own foes");
                }
            }
        }

        // ── GG-T2993: one-wave open-world fights and chain hunting ──

        [Test]
        public void Chain_xp_rises_a_tenth_a_link_up_to_half_again()
        {
            Assert.That(RoadBattles.MaxEncounterWaves, Is.EqualTo(1), "every open-world fight is one wave");
            Assert.That(RoadBattles.ChainXp(0), Is.EqualTo(1f));
            Assert.That(RoadBattles.ChainXp(1), Is.EqualTo(1.1f).Within(1e-4));
            Assert.That(RoadBattles.ChainXp(3), Is.EqualTo(1.3f).Within(1e-4));
            Assert.That(RoadBattles.ChainXp(9), Is.EqualTo(1.5f).Within(1e-4), "capped");
        }

        [Test]
        public void Keep_hunting_draws_one_wave_of_the_spots_game_at_the_chain_bonus_and_resumes_the_same_link()
        {
            var c = Real;
            var region = c.Campaign.Themes.FirstOrDefault(t => c.Battles.Any(b => b?.Kind == BattleKind.GameAnimals && b.Region == t.Id));
            Assume.That(region, Is.Not.Null, "a region with game");
            var s = new SaveData();
            var won = new RoadBattle { RegionId = region.Id, DotId = "spot", Visit = 4 };
            Assert.That(RoadBattles.CanKeepHunting(c, won), Is.True);
            Assert.That(RoadBattles.CanKeepHunting(c, new RoadBattle { RegionId = region.Id, DotId = "spot", SetPiece = true }), Is.False,
                "a set piece is no hunting ground");

            var link = RoadBattles.KeepHunting(c, s, won);
            Assert.That(link, Is.Not.Null);
            Assert.That(link.Chain, Is.EqualTo(1));
            Assert.That(link.Source.Kind, Is.EqualTo(BattleKind.GameAnimals));
            Assert.That(link.Stage.Waves.Count, Is.EqualTo(1));
            Assert.That(link.Stage.XpMultiplier, Is.EqualTo(RoadBattles.ChainXp(1)));
            Assert.That(RoadBattles.KeepHunting(c, s, link).Stage.XpMultiplier, Is.EqualTo(RoadBattles.ChainXp(2)));

            RoadBattles.Begin(s, link);
            var back = SaveFiles.Deserialize(SaveFiles.Serialize(s));
            var again = RoadBattles.Resume(c, back, region.Id);
            Assert.That(again, Is.Not.Null, "a restart mid-chain resumes the link");
            Assert.That(again.Chain, Is.EqualTo(1));
            Assert.That(again.Source.Id, Is.EqualTo(link.Source.Id), "the same wave");
        }

        [Test]
        public void A_chains_meat_comes_home_as_food_up_to_the_carry_limit()
        {
            var s = new SaveData();
            int food = s.Food, limit = RoadBattles.CarryLimit(s);
            var first = new RoadBattle { RegionId = "r", DotId = "spot" };
            RoadBattles.Won(new ContentDb(), s, first, limit - 1);
            Assert.That(first.MeatCarried, Is.EqualTo(limit - 1));
            var second = new RoadBattle { RegionId = "r", DotId = "spot", Chain = 1 };
            RoadBattles.Won(new ContentDb(), s, second, 3);
            Assert.That(second.MeatCarried, Is.EqualTo(1));
            Assert.That(second.MeatLeft, Is.EqualTo(2), "too much to carry");
            Assert.That(s.Food, Is.EqualTo(food + limit));
        }
    }
}
