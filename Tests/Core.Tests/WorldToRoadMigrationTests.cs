using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2634 (save v42): an older save's world-map place (the moors route in greenvalley) moves onto entry
    /// progress and the road, never back, floored at the region's start.</summary>
    public class WorldToRoadMigrationTests
    {
        private static ContentDb Real => TestKit.Real;

        /// <summary>A v41 save as the moors map wrote it: the caravan at <paramref name="node"/>, with the route behind it visited.</summary>
        private static string Fixture(string node, string visited, string cleared) => @"{
  ""Version"": 41,
  ""ClearedStages"": [" + cleared + @"],
  ""HighestClearedStage"": -1,
  ""World"": {
    ""RegionId"": ""greenvalley"",
    ""NodeId"": """ + node + @""",
    ""Regions"": { ""greenvalley"": { ""Visited"": [" + visited + @"], ""RevealedEdges"": [""moors-2-moors-3""] } }
  }
}";

        private static SaveData Load(string json) => SaveMigrations.Migrate(SaveFiles.Deserialize(json), Real);

        private static int MajorAt(SaveData m)
        {
            var road = RegionRoad.Build(Real, m, "greenvalley");
            return road.Majors.FindIndex(x => x.Key == m.Roads["greenvalley"].At);
        }

        [Test]
        public void Standing_at_a_moors_stage_opens_it_and_stands_the_road_at_its_major()
        {
            var m = Load(Fixture("moors-2", @"""vault"",""tithe-bridge"",""tithe"",""moors-1"",""drovers-rest"",""shepherds-stone""", @"""greenvalley-01"""));
            Assert.That(m.Version, Is.EqualTo(SaveData.CurrentVersion));
            var region = Progression.Region(Real, "greenvalley");
            int stage = region.Entries.FindIndex(e => e.Kind == EntryKind.Stage && e.Id == "greenvalley-02");
            Assert.That(Progression.IsStageEntryOpen(Real, m, region, stage), Is.True);
            Assert.That(m.Roads["greenvalley"].At, Is.EqualTo("Stage:greenvalley-02"));
            var road = RegionRoad.Build(Real, m, "greenvalley");
            foreach (var d in road.Chains[0].Dots) Assert.That(m.Roads["greenvalley"].Visited, Does.Contain(d.Id));
            Assert.That(m.ClearedStages, Does.Not.Contain("greenvalley-02"), "a map position never fakes a clear");
        }

        [Test]
        public void A_stage_past_an_uncleared_one_opens_nothing_beyond_it()
        {
            var m = Load(Fixture("moors-3", @"""moors-1"",""moors-2""", ""));
            Assert.That(m.Roads.TryGetValue("greenvalley", out var r) ? r.At : "", Is.Not.EqualTo("Stage:greenvalley-03"));
            var region = Progression.Region(Real, "greenvalley");
            int third = region.Entries.FindIndex(e => e.Kind == EntryKind.Stage && e.Id == "greenvalley-03");
            Assert.That(Progression.IsStageEntryOpen(Real, m, region, third), Is.False);
        }

        [Test]
        public void A_caravan_before_any_stage_is_floored_at_the_region_start()
        {
            var m = Load(Fixture("tithe", @"""vault"",""tithe-bridge""", ""));
            Assert.That(m.RegionReach.ContainsKey("greenvalley"), Is.False);
            Assert.That(!m.Roads.ContainsKey("greenvalley") || m.Roads["greenvalley"].At == "", Is.True);
        }

        [Test]
        public void A_road_already_further_on_is_never_moved_back()
        {
            var s = SaveFiles.Deserialize(Fixture("moors-1", @"""moors-1""", @"""greenvalley-01"",""greenvalley-02"",""greenvalley-03"""));
            s.Roads["greenvalley"] = new RoadSave { At = "Stage:greenvalley-03" };
            var m = SaveMigrations.Migrate(s, Real);
            Assert.That(m.Roads["greenvalley"].At, Is.EqualTo("Stage:greenvalley-03"));
            Assert.That(MajorAt(m), Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void Mapping_again_changes_nothing()
        {
            var m = Load(Fixture("moors-2", @"""moors-1""", @"""greenvalley-01"""));
            var before = SaveFiles.Serialize(m);
            SaveMigrations.MapWorldToRoad(m, Real);
            Assert.That(SaveFiles.Serialize(m), Is.EqualTo(before));
        }
    }
}
