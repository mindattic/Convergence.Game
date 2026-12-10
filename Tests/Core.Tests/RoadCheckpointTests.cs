using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2839: road checkpoints (Checkpoints.RoadPosition/RoadAnchor/WinSetPiece/MakeCampOnDot and the road-aware
    /// Wipe): a won set piece is a checkpoint (no heal), a camp on a dot spends a Camp Kit once, and a wipe returns to the
    /// latest checkpoint fully healed.</summary>
    public class RoadCheckpointTests
    {
        // s1 (0), s2 (1), the settlement (2), s3 (3): majors s1, s2, town, s3.
        private static string _regionId;

        /// <summary>A region id whose first generated chain (leaving s1) holds a set piece.</summary>
        private static string RegionId()
        {
            if (_regionId != null) return _regionId;
            for (int i = 0; i < 1000; i++)
                if (RegionRoad.Dots("rc" + i, "Stage:s1").Any(d => d.Kind == RoadDotKind.SetPiece)) return _regionId = "rc" + i;
            Assert.Fail("no region id gives a set piece after s1");
            return null;
        }

        private static ContentDb Db()
        {
            var db = new ContentDb();
            var t = new ThemeDef { Id = RegionId(), Name = "RC" };
            t.Entries.Add(new EntryDef { Kind = EntryKind.Stage, Id = "s1" });
            t.Entries.Add(new EntryDef { Kind = EntryKind.Stage, Id = "s2" });
            t.Entries.Add(new EntryDef { Kind = EntryKind.Settlement, Id = "town" });
            t.Entries.Add(new EntryDef { Kind = EntryKind.Stage, Id = "s3" });
            db.Campaign.Themes.Add(t);
            return db;
        }

        private static SaveData Save()
        {
            var s = new SaveData { Gold = 50 };
            s.Roster.Add(new HeroSave { ClassId = "knight", TotalXp = 300, Hp = 4 });
            s.Party.Add("knight");
            return s;
        }

        private static void Clear(ContentDb c, SaveData s, string id)
        {
            s.ClearedStages.Add(id);
            Progression.ClearStage(c, s, id);
        }

        private static ThemeDef Region(ContentDb c) => Progression.Region(c, RegionId());

        [Test]
        public void A_won_set_piece_is_a_checkpoint_without_a_heal_and_a_wipe_returns_there_healed()
        {
            var c = Db(); var s = Save();
            Clear(c, s, "s1");
            Clear(c, s, "s2");
            var road = RegionRoad.Build(c, s, RegionId());
            var piece = road.Chains[0].Dots.First(d => d.Kind == RoadDotKind.SetPiece);
            var st = RegionRoad.State(s, RegionId());
            st.At = piece.Id;

            var won = Checkpoints.WinSetPiece(c, s, RegionId(), piece.Id);
            Assert.That(won.Ok, Is.True, won.Message);
            Assert.That(st.Won, Does.Contain(piece.Id));
            Assert.That(st.Visited, Does.Contain(piece.Id));
            Assert.That(st.Checkpoint, Is.EqualTo(piece.Id));
            Assert.That(s.Roster[0].Hp, Is.EqualTo(4), "a won set piece does not heal");
            Assert.That(Checkpoints.WinSetPiece(c, s, RegionId(), road.Majors[0].Key).Ok, Is.False, "only a set piece dot");

            st.At = "Stage:s2";
            s.Roster[0].Hp = 9;
            Checkpoints.Wipe(c, s, RegionId());

            Assert.That(st.At, Is.EqualTo(piece.Id), "back on the set piece");
            Assert.That(s.Roster[0].Hp, Is.EqualTo(0), "fully healed");
            Assert.That(TravelRules.OnTheRoad(s), Is.False);
            Assert.That(Checkpoints.RoadAnchor(Region(c), road, piece.Id), Is.EqualTo(0), "a generated dot anchors at the major it leaves");
            Assert.That(Progression.IsEntryOpen(c, s, Region(c), 1), Is.True, "the entry after s1 is open");
            Assert.That(Progression.IsEntryOpen(c, s, Region(c), 2), Is.False, "the settlement locks again");
        }

        [Test]
        public void Camping_on_a_dot_spends_a_kit_once_and_re_camping_there_is_free()
        {
            var c = Db(); var s = Save();
            s.CampKitCount = 2;
            Clear(c, s, "s1");
            var road = RegionRoad.Build(c, s, RegionId());
            var spot = road.Chains[0].Dots.First(d => d.Kind != RoadDotKind.SetPiece);
            var piece = road.Chains[0].Dots.First(d => d.Kind == RoadDotKind.SetPiece);
            var st = RegionRoad.State(s, RegionId());

            st.At = "Stage:s1";
            Assert.That(Checkpoints.MakeCampOnDot(c, s, RegionId(), spot.Id).Ok, Is.False, "only where the party stands");
            st.At = piece.Id;
            Assert.That(Checkpoints.MakeCampOnDot(c, s, RegionId(), piece.Id).Ok, Is.False, "no camping on a set piece");
            Assert.That(CampKits.Count(s), Is.EqualTo(2));

            st.At = spot.Id;
            var made = Checkpoints.MakeCampOnDot(c, s, RegionId(), spot.Id);
            Assert.That(made.Ok, Is.True, made.Message);
            Assert.That(CampKits.Count(s), Is.EqualTo(1), "a kit is spent");
            Assert.That(st.Camp, Is.EqualTo(spot.Id));
            Assert.That(st.Checkpoint, Is.EqualTo(spot.Id));
            Assert.That(s.Roster[0].Hp, Is.EqualTo(0), "fully healed");
            Assert.That(TravelRules.OnTheRoad(s), Is.False);

            s.Roster[0].Hp = 6;
            var again = Checkpoints.MakeCampOnDot(c, s, RegionId(), spot.Id);
            Assert.That(again.Ok, Is.True, again.Message);
            Assert.That(CampKits.Count(s), Is.EqualTo(1), "re-camping is free");
            Assert.That(s.Roster[0].Hp, Is.EqualTo(0));

            s.CampKitCount = 0;
            st.Checkpoint = piece.Id; // a won set piece is a checkpoint: resting there is free
            st.At = piece.Id;
            Assert.That(Checkpoints.MakeCampOnDot(c, s, RegionId(), piece.Id).Ok, Is.True, "free at the checkpoint");
        }

        [Test]
        public void A_legacy_wipe_with_no_road_checkpoint_falls_back_to_the_region_checkpoint_as_before()
        {
            var c = Db(); var s = Save();
            s.CampKitCount = 1;
            Clear(c, s, "s1");
            var made = Checkpoints.MakeCamp(c, s, RegionId(), 0); // a camp after s1
            Assert.That(made.Ok, Is.True, made.Message);
            var road = RegionRoad.Build(c, s, RegionId());
            string campSpot = Checkpoints.RoadPosition(road, s.RegionCheckpoint[RegionId()]);
            Assert.That(campSpot, Is.EqualTo(road.Chains[0].Dots[0].Id), "the camp marks the first dot leaving s1");
            Assert.That(RegionRoad.State(s, RegionId()).Checkpoint, Is.EqualTo(campSpot), "a rest sets the road's checkpoint");

            s.Roads.Remove(RegionId()); // an older save: no road state at all
            Clear(c, s, "s2");
            s.Roster[0].Hp = 8;
            Checkpoints.Wipe(c, s, RegionId());

            var st = RegionRoad.State(s, RegionId());
            Assert.That(st.At, Is.EqualTo(campSpot));
            Assert.That(s.Roster[0].Hp, Is.EqualTo(0));
            Assert.That(Progression.IsEntryOpen(c, s, Region(c), 1), Is.True);
            Assert.That(Progression.IsEntryOpen(c, s, Region(c), 2), Is.False);
            Assert.That(Checkpoints.RoadPosition(road, "Settlement:town"), Is.EqualTo("Settlement:town"));
        }
    }
}
