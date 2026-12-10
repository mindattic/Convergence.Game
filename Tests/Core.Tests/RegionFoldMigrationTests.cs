using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2782 (save v39): the 15 themes folded into 8 regions; an older save lands in the absorbing region and its
    /// furthest clear is re-read from its cleared stage ids under the new order.</summary>
    public class RegionFoldMigrationTests
    {
        private static ContentDb Real => TestKit.Real;

        private static SaveData Old() => new SaveData { Version = 38 };

        private static SaveData RoundTrip(SaveData s) => SaveMigrations.Migrate(SaveFiles.Deserialize(SaveFiles.Serialize(s)), Real);

        [Test]
        public void Retired_theme_keys_move_to_the_absorbing_region()
        {
            var s = Old();
            s.SeenCrawls.Add("region:still");
            s.CampKitsEarned.Add("region:cathedral");
            s.SeenEntries.Add("Crawl:region/greenvalley2");
            s.Camps.Add(new PlacedCamp { Region = "swamp2", After = "" });
            s.RegionCheckpoint["desert2"] = "Stage:desert-04";
            var m = RoundTrip(s);
            Assert.That(m.Version, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(m.SeenCrawls, Does.Contain("region:cave").And.Not.Contain("region:still"));
            Assert.That(m.CampKitsEarned, Does.Contain("region:cityruins").And.Not.Contain("region:cathedral"));
            Assert.That(m.SeenEntries, Does.Contain("Crawl:region/greenvalley").And.Not.Contain("Crawl:region/greenvalley2"));
            Assert.That(m.Camps.Single().Region, Is.EqualTo("swamp"));
            Assert.That(m.RegionCheckpoint.ContainsKey("desert2"), Is.False);
            Assert.That(m.RegionCheckpoint["desert"], Is.EqualTo("Stage:desert-04"));
            foreach (var id in SaveMigrations.RetiredRegions.Keys) Assert.That(m.RegionReach.ContainsKey(id), Is.False);
        }

        [Test]
        public void Merged_reach_takes_the_furthest_entry_under_the_new_order()
        {
            var cave = Progression.Region(Real, "cave");
            int Idx(string key) => cave.Entries.FindIndex(e => Progression.EntryKey(e) == key);
            var s = Old();
            s.ClearedStages.Add("cave-01");
            s.RegionReach["cave"] = "Stage:cave-01";
            s.RegionReach["still"] = "Stage:still-02";
            s.RegionReach["cave2"] = "Stage:cave-02";
            var m = RoundTrip(s);
            Assert.That(Idx("Stage:still-02"), Is.GreaterThan(Idx("Stage:cave-02")));
            Assert.That(m.RegionReach["cave"], Is.EqualTo("Stage:still-02"));
            Assert.That(m.RegionReach.ContainsKey("still") || m.RegionReach.ContainsKey("cave2"), Is.False);
        }

        [Test]
        public void A_merged_reach_behind_the_derived_frontier_does_not_lock_it()
        {
            var s = Old();
            foreach (var id in new[] { "greenvalley-01", "greenvalley-02", "greenvalley-03" }) s.ClearedStages.Add(id);
            s.RegionReach["greenvalley2"] = "";
            var m = RoundTrip(s);
            Assert.That(m.RegionReach.ContainsKey("greenvalley"), Is.False);
        }

        [Test]
        public void Frontier_is_rederived_from_cleared_ids_not_the_old_index()
        {
            var stages = Real.CampaignStages();
            var s = Old();
            s.HighestClearedStage = 40; // an index into the old 15-theme order
            s.ClearedStages.Add("greenvalley-01");
            s.ClearedStages.Add("bloom-02");
            var m = RoundTrip(s);
            Assert.That(m.HighestClearedStage, Is.EqualTo(stages.FindIndex(x => x.Id == "bloom-02")));
            var none = RoundTrip(Old());
            Assert.That(none.HighestClearedStage, Is.EqualTo(-1));
        }

        [Test]
        public void A_v38_save_with_no_retired_state_is_unchanged()
        {
            var stages = Real.CampaignStages();
            var s = Old();
            for (int i = 0; i < 4; i++) s.ClearedStages.Add(stages[i].Id);
            s.HighestClearedStage = 3;
            s.RegionReach["greenvalley"] = "Stage:" + stages[3].Id;
            s.SeenCrawls.Add("region:greenvalley");
            s.CampKitsEarned.Add("region:greenvalley");
            s.Camps.Add(new PlacedCamp { Region = "greenvalley", After = "" });
            var m = RoundTrip(s);
            Assert.That(m.HighestClearedStage, Is.EqualTo(3));
            Assert.That(m.RegionReach, Is.EquivalentTo(s.RegionReach));
            Assert.That(m.SeenCrawls, Is.EquivalentTo(s.SeenCrawls));
            Assert.That(m.CampKitsEarned, Is.EquivalentTo(s.CampKitsEarned));
            Assert.That(m.Camps.Single().Region, Is.EqualTo("greenvalley"));
        }

        [Test]
        public void Migrating_twice_is_a_no_op()
        {
            var s = Old();
            s.ClearedStages.Add("cave-01");
            s.HighestClearedStage = 30;
            s.RegionReach["still"] = "Stage:still-02";
            s.SeenCrawls.Add("region:cathedral");
            s.Camps.Add(new PlacedCamp { Region = "cave2", After = "" });
            s.Camps.Add(new PlacedCamp { Region = "cave", After = "" });
            var once = RoundTrip(s);
            SaveMigrations.FoldRetiredRegions(once, Real);
            var twice = RoundTrip(once);
            Assert.That(once.Camps, Has.Count.EqualTo(1));
            Assert.That(twice.HighestClearedStage, Is.EqualTo(once.HighestClearedStage));
            Assert.That(twice.RegionReach, Is.EquivalentTo(once.RegionReach));
            Assert.That(twice.SeenCrawls, Is.EquivalentTo(once.SeenCrawls));
        }
    }
}
