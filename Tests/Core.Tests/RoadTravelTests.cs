using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2838: walking a region's road (RegionRoad.Positions/CanMove/Move).</summary>
    public class RoadTravelTests
    {
        // s1 (0), s2 (1), the settlement (2), s3 (3): majors s1, s2, town, s3.
        private static string _regionId;

        /// <summary>A region id whose first generated chain (leaving s1) holds a set piece.</summary>
        private static string RegionId()
        {
            if (_regionId != null) return _regionId;
            for (int i = 0; i < 1000; i++)
                if (RegionRoad.Dots("rt" + i, "Stage:s1").Any(d => d.Kind == RoadDotKind.SetPiece)) return _regionId = "rt" + i;
            Assert.Fail("no region id gives a set piece after s1");
            return null;
        }

        private static ContentDb Db()
        {
            var db = new ContentDb();
            var t = new ThemeDef { Id = RegionId(), Name = "RT" };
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

        private static void WinEverySetPiece(RegionRoad road, RoadSave st)
        {
            foreach (var ch in road.AllChains)
                foreach (var d in ch.Dots.Where(d => d.Kind == RoadDotKind.SetPiece)) st.Won.Add(d.Id);
        }

        /// <summary>Steps forward (or back) one position at a time until the party stands on <paramref name="target"/>.</summary>
        private static void WalkTo(ContentDb c, SaveData s, RegionRoad road, string target)
        {
            var st = RegionRoad.State(s, RegionId());
            var pos = road.Positions();
            int at = road.PositionIndex(st.At), goal = road.PositionIndex(target);
            while (at != goal)
            {
                at += goal > at ? 1 : -1;
                string next = at < 0 ? "" : pos[at];
                Assert.That(RegionRoad.Move(c, s, RegionId(), next).Ok, Is.True, "step to " + next);
            }
        }

        [Test]
        public void Positions_walk_each_major_then_the_chain_leaving_it()
        {
            var c = Db(); var s = Save();
            var road = RegionRoad.Build(c, s, RegionId());
            var pos = road.Positions();
            Assert.That(pos[0], Is.EqualTo("Stage:s1"));
            Assert.That(pos[1], Is.EqualTo(road.Chains[0].Dots[0].Id));
            Assert.That(pos.IndexOf("Stage:s2"), Is.EqualTo(1 + road.Chains[0].Dots.Count));
            Assert.That(road.PositionIndex(""), Is.EqualTo(-1));
            Assert.That(road.PositionIndex(null), Is.EqualTo(-1));
            Assert.That(road.PositionIndex("nowhere"), Is.EqualTo(-2));
            Assert.That(road.Major("Settlement:town").Kind, Is.EqualTo(RoadNodeKind.Settlement));
        }

        [Test]
        public void Moving_records_the_spot_and_the_dots_visited()
        {
            var c = Db(); var s = Save();
            var road = RegionRoad.Build(c, s, RegionId());
            Assert.That(RegionRoad.Move(c, s, RegionId(), "Stage:s1").Ok, Is.True, "the start is always passable");
            string dot0 = road.Chains[0].Dots[0].Id;
            Assert.That(RegionRoad.Move(c, s, RegionId(), dot0).Ok, Is.False, "an unfought battle holds the party");
            Clear(c, s, "s1");
            Assert.That(RegionRoad.Move(c, s, RegionId(), dot0.ToUpperInvariant()).Ok, Is.True);
            var st = RegionRoad.State(s, RegionId());
            Assert.That(st.At, Is.EqualTo(dot0), "stored canonically");
            Assert.That(st.Visited, Does.Contain(dot0));
            Assert.That(st.Visited, Does.Not.Contain("Stage:s1"), "majors are not dots");
        }

        [Test]
        public void Back_is_always_open_but_only_one_step_at_a_time()
        {
            var c = Db(); var s = Save();
            var road = RegionRoad.Build(c, s, RegionId());
            Clear(c, s, "s1");
            WinEverySetPiece(road, RegionRoad.State(s, RegionId()));
            WalkTo(c, s, road, road.Chains[0].Dots[1].Id);
            s.ClearedStages.Clear();
            Assert.That(RegionRoad.Move(c, s, RegionId(), "Stage:s1").Ok, Is.False, "not adjacent");
            Assert.That(RegionRoad.Move(c, s, RegionId(), road.Chains[0].Dots[0].Id).Ok, Is.True);
            Assert.That(RegionRoad.Move(c, s, RegionId(), "Stage:s1").Ok, Is.True);
            Assert.That(RegionRoad.Move(c, s, RegionId(), "").Ok, Is.True, "back to the start");
            Assert.That(RegionRoad.State(s, RegionId()).At, Is.EqualTo(""));
        }

        [Test]
        public void An_unknown_saved_spot_counts_as_the_start()
        {
            var c = Db(); var s = Save();
            RegionRoad.State(s, RegionId()).At = "gone~9";
            Assert.That(RegionRoad.Move(c, s, RegionId(), "Stage:s1").Ok, Is.True);
        }

        [Test]
        public void A_set_piece_must_be_won_to_walk_past()
        {
            var c = Db(); var s = Save();
            var road = RegionRoad.Build(c, s, RegionId());
            var chain = road.Chains[0];
            int k = chain.Dots.FindIndex(d => d.Kind == RoadDotKind.SetPiece);
            Clear(c, s, "s1");
            var st = RegionRoad.State(s, RegionId());
            for (int i = 0; i < k; i++) if (chain.Dots[i].Kind == RoadDotKind.SetPiece) st.Won.Add(chain.Dots[i].Id);
            WalkTo(c, s, road, chain.Dots[k].Id);
            string beyond = k + 1 < chain.Dots.Count ? chain.Dots[k + 1].Id : "Stage:s2";
            Assert.That(RegionRoad.Move(c, s, RegionId(), beyond).Ok, Is.False, "the set piece holds the party");
            st.Won.Add(chain.Dots[k].Id);
            Assert.That(RegionRoad.Move(c, s, RegionId(), beyond).Ok, Is.True);
        }

        [Test]
        public void Reaching_a_settlement_makes_it_the_checkpoint_and_walking_back_never_arrives_again()
        {
            var c = Db(); var s = Save();
            var road = RegionRoad.Build(c, s, RegionId());
            Clear(c, s, "s1"); Clear(c, s, "s2");
            var st = RegionRoad.State(s, RegionId());
            WinEverySetPiece(road, st);
            WalkTo(c, s, road, "Settlement:town");
            Assert.That(s.RegionCheckpoint[RegionId()], Is.EqualTo("Settlement:town"));
            Assert.That(st.Checkpoint, Is.EqualTo("Settlement:town"));

            long clock = s.World.ClockMinutes;
            var pos = road.Positions();
            int town = road.PositionIndex("Settlement:town");
            WalkTo(c, s, road, pos[town - 1]);
            WalkTo(c, s, road, "Settlement:town");
            Assert.That(s.World.ClockMinutes, Is.EqualTo(clock), "no second night at the inn");
            Assert.That(Progression.IsPassed(c, s, c.Campaign.Themes[0], 1), Is.True, "s2 never relocked");
        }
    }
}
