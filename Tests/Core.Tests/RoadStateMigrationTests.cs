using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2817 (save v40): an older save stands on each region road at its frontier major, every dot on the chains
    /// before it visited and every set piece there won, so no existing player is blocked.</summary>
    public class RoadStateMigrationTests
    {
        private static ContentDb Real => TestKit.Real;

        private static SaveData Old() => new SaveData { Version = 39 };

        private static SaveData RoundTrip(SaveData s) => SaveMigrations.Migrate(SaveFiles.Deserialize(SaveFiles.Serialize(s)), Real);

        [Test]
        public void A_fresh_v39_save_has_no_road_state()
        {
            var m = RoundTrip(Old());
            Assert.That(m.Version, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(m.Roads, Is.Empty);
        }

        [Test]
        public void A_region_with_clears_stands_at_its_frontier_major_with_the_chains_before_it_walked()
        {
            var s = Old();
            foreach (var id in new[] { "greenvalley-01", "greenvalley-02" }) s.ClearedStages.Add(id);
            var m = RoundTrip(s);
            Assert.That(m.Roads.ContainsKey("greenvalley"), Is.True);
            var r = m.Roads["greenvalley"];
            var road = RegionRoad.Build(Real, m, "greenvalley");
            int at = road.Majors.FindIndex(x => x.Key == r.At);
            Assert.That(at, Is.GreaterThanOrEqualTo(1), "past the first cleared stage");
            for (int k = 0; k < at; k++)
                foreach (var d in road.Chains[k].Dots)
                {
                    Assert.That(r.Visited, Does.Contain(d.Id));
                    if (d.Kind == RoadDotKind.SetPiece) Assert.That(r.Won, Does.Contain(d.Id));
                }
            if (at < road.Chains.Count)
                foreach (var d in road.Chains[at].Dots.Where(d => d.Kind != RoadDotKind.Story))
                    Assert.That(r.Visited, Does.Not.Contain(d.Id), "nothing past the frontier major is walked");
        }

        [Test]
        public void Placing_on_roads_is_idempotent()
        {
            var s = Old();
            s.ClearedStages.Add("greenvalley-01");
            var m = RoundTrip(s);
            var before = SaveFiles.Serialize(m);
            SaveMigrations.PlaceOnRoads(m, Real);
            Assert.That(SaveFiles.Serialize(m), Is.EqualTo(before));
            var again = RoundTrip(m);
            Assert.That(again.Roads["greenvalley"].At, Is.EqualTo(m.Roads["greenvalley"].At));
        }
    }
}
