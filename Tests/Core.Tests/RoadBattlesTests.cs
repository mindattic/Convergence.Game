using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.World;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2819: road fights (RoadBattles): bias-weighted, family-kept, deterministic picks and short encounters.</summary>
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
            var dot = new RoadDot { Id = "x~0", Kind = RoadDotKind.Empty, EncounterCapable = true };
            Assert.That(RoadBattles.Springs("r", dot, 3, true, rightAfterWipe: true), Is.False);
            Assert.That(RoadBattles.FamilyOf("wolf03"), Is.EqualTo("wolf"));
        }

        [Test]
        public void A_fight_under_way_and_a_wipe_survive_a_save_round_trip()
        {
            var s = new SaveData();
            var st = RegionRoad.State(s, "r");
            st.AfterWipe = true;
            RoadBattles.Begin(s, new RoadBattle { RegionId = "r", DotId = "r~3", FirstVisit = true, AfterWipe = true });
            var back = SaveFiles.Deserialize(SaveFiles.Serialize(s));
            var b = back.Roads["r"];
            Assert.That(b.AfterWipe, Is.True);
            Assert.That(b.Fight, Is.Not.Null);
            Assert.That(b.Fight.DotId, Is.EqualTo("r~3"));
            Assert.That(b.Fight.SetPiece, Is.False);
            Assert.That(b.Fight.FirstVisit && b.Fight.AfterWipe, Is.True);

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
    }
}
