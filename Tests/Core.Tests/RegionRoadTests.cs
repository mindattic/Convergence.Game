using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2816 (GG-T2804): a region's road derived from its entries (Meta/RegionRoad.cs).</summary>
    public class RegionRoadTests
    {
        private static ContentDb Db()
        {
            var db = new ContentDb();
            var t = new ThemeDef { Id = "t1", Name = "T1" };
            t.Entries.Add(new EntryDef { Kind = EntryKind.Stage, Id = "s1" });
            t.Entries.Add(new EntryDef { Kind = EntryKind.Dialogue, Id = "talk" });
            t.Entries.Add(new EntryDef { Kind = EntryKind.Stage, Id = "s2" });
            t.Entries.Add(new EntryDef { Kind = EntryKind.Settlement, Id = "town" });
            t.Entries.Add(new EntryDef { Kind = EntryKind.Stage, Id = "s3" });
            db.Campaign.Themes.Add(t);
            return db;
        }

        [Test]
        public void EveryRealRegion_MajorsFollowEntries_ChainsJoinThem()
        {
            var c = TestKit.Real;
            var s = new SaveData();
            Assert.That(c.Campaign.Themes, Is.Not.Empty);
            foreach (var region in c.Campaign.Themes)
            {
                var entries = Checkpoints.Entries(c, s, region);
                var road = RegionRoad.Build(c, s, region.Id);
                Assert.That(road.Majors.Select(m => m.Entry), Is.EqualTo(entries), region.Id);
                Assert.That(road.Chains.Count, Is.EqualTo(System.Math.Max(0, entries.Count - 1)), region.Id);
                for (int i = 0; i < road.Chains.Count; i++)
                {
                    var ch = road.Chains[i];
                    Assert.That(ch.From, Is.SameAs(road.Majors[i]));
                    Assert.That(ch.To, Is.SameAs(road.Majors[i + 1]));
                    Assert.That(ch.Dots.Count, Is.InRange(RegionRoad.MinDots, RegionRoad.MaxDots), region.Id + " " + ch.FromKey);
                    Assert.That(ch.Dots.Count(d => d.Kind == RoadDotKind.SetPiece), Is.LessThanOrEqualTo(1));
                    Assert.That(ch.Dots[0].Kind, Is.Not.EqualTo(RoadDotKind.SetPiece));
                    foreach (var d in ch.Dots)
                    {
                        Assert.That(d.Bend, Is.InRange(-1f, 1f));
                        Assert.That(System.Math.Abs(d.Bend), Is.GreaterThanOrEqualTo(RegionRoad.MinBend - 1e-6f));
                        if (d.Kind == RoadDotKind.SetPiece) { Assert.That(d.EncounterCapable, Is.False); Assert.That(d.CanCamp, Is.False); }
                        else Assert.That(d.CanCamp, Is.True);
                    }
                }
                var ids = road.Chains.SelectMany(ch => ch.Dots).Select(d => d.Id).ToList();
                Assert.That(ids, Is.Unique, region.Id);
            }
        }

        [Test]
        public void Build_IsDeterministic()
        {
            var c = TestKit.Real;
            foreach (var region in c.Campaign.Themes)
            {
                var a = RegionRoad.Build(c, new SaveData(), region.Id);
                var b = RegionRoad.Build(c, new SaveData(), region.Id);
                Assert.That(Describe(a), Is.EqualTo(Describe(b)), region.Id);
            }
        }

        [Test]
        public void RealRoads_UseEveryDotKind_AndSomeEncounters()
        {
            var c = TestKit.Real;
            var dots = c.Campaign.Themes.SelectMany(r => RegionRoad.Build(c, new SaveData(), r.Id).Chains).SelectMany(ch => ch.Dots).ToList();
            foreach (RoadDotKind k in System.Enum.GetValues(typeof(RoadDotKind)))
                Assert.That(dots.Any(d => d.Kind == k), Is.True, k.ToString());
            Assert.That(dots.Any(d => d.EncounterCapable), Is.True);
            Assert.That(dots.Any(d => !d.EncounterCapable), Is.True);
            Assert.That(dots.Any(d => d.Bend < 0) && dots.Any(d => d.Bend > 0), Is.True);
        }

        [Test]
        public void NodeKinds_MapFromEntryKinds()
        {
            Assert.That(RegionRoad.NodeKind(EntryKind.Stage), Is.EqualTo(RoadNodeKind.Battle));
            Assert.That(RegionRoad.NodeKind(EntryKind.Settlement), Is.EqualTo(RoadNodeKind.Settlement));
            Assert.That(RegionRoad.NodeKind(EntryKind.Camp), Is.EqualTo(RoadNodeKind.Campsite));
            Assert.That(RegionRoad.NodeKind(EntryKind.Dialogue), Is.EqualTo(RoadNodeKind.Conversation));
            Assert.That(RegionRoad.NodeKind(EntryKind.Crawl), Is.EqualTo(RoadNodeKind.Conversation));
            Assert.That(RegionRoad.NodeKind(EntryKind.Cutscene), Is.EqualTo(RoadNodeKind.Conversation));

            var road = RegionRoad.Build(Db(), new SaveData(), "t1");
            Assert.That(road.Majors.Select(m => m.Kind), Is.EqualTo(new[]
                { RoadNodeKind.Battle, RoadNodeKind.Conversation, RoadNodeKind.Battle, RoadNodeKind.Settlement, RoadNodeKind.Battle }));
            Assert.That(road.Majors[0].Waves, Is.EqualTo(ThemeDef.StageWaves));
            Assert.That(road.Majors[1].Waves, Is.EqualTo(0));
            Assert.That(road.Majors[3].IsCheckpoint, Is.True);
            Assert.That(road.Majors[0].IsCheckpoint, Is.False);
            Assert.That(road.Chains[0].Dots[0].Id, Is.EqualTo("Stage:s1~0"));
            Assert.That(road.Dot("Stage:s1~0"), Is.SameAs(road.Chains[0].Dots[0]));
            Assert.That(road.ChainOf("Settlement:town~1"), Is.SameAs(road.Chains[3]));
            Assert.That(road.Dot("nope~0"), Is.Null);
        }

        [Test]
        public void UnknownRegion_OrNoEntries_IsEmpty()
        {
            var road = RegionRoad.Build(Db(), new SaveData(), "nowhere");
            Assert.That(road.Majors, Is.Empty);
            Assert.That(road.Chains, Is.Empty);
            Assert.That(RegionRoad.Build("t1", new List<EntryDef>()).Chains, Is.Empty);
            var one = RegionRoad.Build("t1", new List<EntryDef> { new EntryDef { Kind = EntryKind.Settlement, Id = "town" } });
            Assert.That(one.Majors.Count, Is.EqualTo(1));
            Assert.That(one.Chains, Is.Empty);
        }

        [Test]
        public void PlacingACamp_KeepsEveryDot()
        {
            var c = Db();
            var bare = RegionRoad.Build(c, new SaveData(), "t1");
            var s = new SaveData();
            s.Camps.Add(new PlacedCamp { Region = "t1", After = "" });
            s.Camps.Add(new PlacedCamp { Region = "t1", After = "Stage:s2" });
            var camped = RegionRoad.Build(c, s, "t1");

            Assert.That(camped.Majors.Count, Is.EqualTo(bare.Majors.Count + 2));
            Assert.That(camped.Majors[0].Kind, Is.EqualTo(RoadNodeKind.Campsite));
            Assert.That(camped.Majors[0].IsCheckpoint, Is.True);
            Assert.That(camped.Chains[0].Dots, Is.Empty, "start camp to the first entry");
            int campAt = camped.Majors.FindIndex(m => m.Kind == RoadNodeKind.Campsite && m.Entry.Id == "Stage:s2");
            Assert.That(camped.Chains[campAt - 1].Dots, Is.Empty, "entry to the camp right after it");
            Assert.That(camped.Chains[campAt].FromKey, Is.EqualTo("Stage:s2"));
            Assert.That(Ids(camped), Is.EqualTo(Ids(bare)));
        }

        [Test]
        public void Seed_IsStable_AndCaseBlind()
        {
            Assert.That(RegionRoad.Seed("greenvalley", "Stage:a"), Is.EqualTo(RegionRoad.Seed("GreenValley", "stage:A")));
            Assert.That(RegionRoad.Seed("greenvalley", "Stage:a"), Is.Not.EqualTo(RegionRoad.Seed("greenvalley", "Stage:b")));
            Assert.That(RegionRoad.Seed("a", "b"), Is.GreaterThanOrEqualTo(0));
            // FNV-1a over "a|b": pinned so a change to the hash (and so every road) is deliberate.
            uint h = 2166136261;
            foreach (char ch in "a|b") { h ^= ch; h *= 16777619; }
            Assert.That(RegionRoad.Seed("a", "b"), Is.EqualTo((int)(h & 0x7FFFFFFF)));
        }

        private static RoadChain Chain(params RoadDotKind[] kinds)
        {
            var ch = new RoadChain { FromKey = "Stage:x" };
            for (int i = 0; i < kinds.Length; i++)
                ch.Dots.Add(new RoadDot { Id = RegionRoad.DotId("Stage:x", i), Index = i, Kind = kinds[i] });
            return ch;
        }

        [Test]
        public void Walking_StepsOneAtATime_SetPieceMustBeWon()
        {
            var ch = Chain(RoadDotKind.Empty, RoadDotKind.SetPiece, RoadDotKind.Treasure);
            var won = new HashSet<string>();
            bool Won(string id) => won.Contains(id);

            Assert.That(RegionRoad.CanEnter(ch, 0, -1, Won), Is.True);
            Assert.That(RegionRoad.CanEnter(ch, 1, -1, Won), Is.False, "can't skip a dot");
            Assert.That(RegionRoad.CanEnter(ch, 1, 0, Won), Is.True, "can step onto the set piece to fight it");
            Assert.That(RegionRoad.CanEnter(ch, 2, 1, Won), Is.False, "can't pass an unwon set piece");
            Assert.That(RegionRoad.UnlocksNext(ch, 1, Won), Is.False);
            won.Add("Stage:x~1");
            Assert.That(RegionRoad.CanEnter(ch, 2, 1, Won), Is.True);
            Assert.That(RegionRoad.UnlocksNext(ch, 1, Won), Is.False, "not at the end yet");
            Assert.That(RegionRoad.UnlocksNext(ch, 2, Won), Is.True);
            Assert.That(RegionRoad.CanEnter(ch, 0, 2, Won), Is.True, "walk back freely");
            Assert.That(RegionRoad.CanEnter(ch, 3, 2, Won), Is.False);
            Assert.That(ch.Dots[1].IsCheckpoint(true), Is.True);
            Assert.That(ch.Dots[1].IsCheckpoint(false), Is.False);
            Assert.That(ch.Dots[0].IsCheckpoint(true), Is.False);

            Assert.That(RegionRoad.UnlocksNext(new RoadChain(), -1, Won), Is.True, "an empty chain unlocks straight away");
            Assert.That(RegionRoad.UnlocksNext(Chain(RoadDotKind.Empty), 0, null), Is.True);
        }

        [Test]
        public void EncounterOdds_LowFirst_LowerAfter_ZeroAfterWipe()
        {
            var d = new RoadDot { Id = "k~0", Kind = RoadDotKind.Gather, EncounterCapable = true };
            Assert.That(RegionRoad.EncounterChance(d, true, false), Is.EqualTo(RegionRoad.FirstVisitEncounterChance));
            Assert.That(RegionRoad.EncounterChance(d, false, false), Is.EqualTo(RegionRoad.RevisitEncounterChance));
            Assert.That(RegionRoad.RevisitEncounterChance, Is.LessThan(RegionRoad.FirstVisitEncounterChance));
            Assert.That(RegionRoad.FirstVisitEncounterChance, Is.LessThan(0.5));
            Assert.That(RegionRoad.EncounterChance(d, true, true), Is.EqualTo(0));
            Assert.That(RegionRoad.EncounterChance(new RoadDot { Kind = RoadDotKind.Empty }, true, false), Is.EqualTo(0));
            Assert.That(RegionRoad.EncounterChance(new RoadDot { Kind = RoadDotKind.SetPiece, EncounterCapable = true }, true, false), Is.EqualTo(0));
            Assert.That(RegionRoad.RollsEncounter(d, true, false, 0.1), Is.True);
            Assert.That(RegionRoad.RollsEncounter(d, false, false, 0.1), Is.False);
            Assert.That(RegionRoad.RollsEncounter(d, true, true, 0.0), Is.False);
        }

        [Test]
        public void Dots_WearTheirBiomesTerrain_AndMysteryBadges()
        {
            var c = TestKit.Real;
            var all = new List<RoadDot>();
            foreach (var region in c.Campaign.Themes)
            {
                Assert.That(RegionRoad.TerrainsOf(region.Id), Is.Not.SameAs(RegionRoad.TerrainsOf("nowhere")), region.Id + " has its own biome list");
                foreach (var d in RegionRoad.Build(c, new SaveData(), region.Id).Chains.SelectMany(ch => ch.Dots))
                {
                    Assert.That(RegionRoad.TerrainsOf(region.Id), Does.Contain(d.Terrain), region.Id);
                    Assert.That(d.EncounterBias, Is.EqualTo(RegionRoad.BiasOf(d.Terrain)));
                    if (d.Kind == RoadDotKind.SideQuest) Assert.That(d.Mystery, Is.True, d.Id);
                    if (d.Kind == RoadDotKind.SetPiece) Assert.That(d.Mystery, Is.False, d.Id);
                    all.Add(d);
                }
            }
            Assert.That(all.Any(d => d.Mystery && d.Kind != RoadDotKind.SideQuest), Is.True, "some other dots are mysteries too");
            Assert.That(all.Select(d => d.Terrain).Distinct().Count(), Is.GreaterThan(8));
            Assert.That(RegionRoad.BiasOf("forest"), Is.EqualTo(RoadEncounterBias.Beasts));
            Assert.That(RegionRoad.BiasOf("ruin"), Is.EqualTo(RoadEncounterBias.Restless));
            Assert.That(RegionRoad.BiasOf("farmstead"), Is.EqualTo(RoadEncounterBias.Brigands));
            Assert.That(RegionRoad.BiasOf("ford"), Is.EqualTo(RoadEncounterBias.Mixed));
            Assert.That(RegionRoad.BiasOf("nowhere"), Is.EqualTo(RoadEncounterBias.Mixed));
            foreach (var region in c.Campaign.Themes)
                foreach (var t in RegionRoad.TerrainsOf(region.Id))
                    Assert.That(t == "ford" || t == "oasis" || RegionRoad.BiasOf(t) != RoadEncounterBias.Mixed, Is.True, t + " has a bias");
        }

        [Test]
        public void Revealed_VisitedOrTwoAhead()
        {
            Assert.That(RegionRoad.Revealed(0, -1, false), Is.True);
            Assert.That(RegionRoad.Revealed(1, -1, false), Is.True);
            Assert.That(RegionRoad.Revealed(2, -1, false), Is.False);
            Assert.That(RegionRoad.Revealed(3, 1, false), Is.True);
            Assert.That(RegionRoad.Revealed(4, 1, false), Is.False);
            Assert.That(RegionRoad.Revealed(4, 1, true), Is.True, "visited stays revealed");
            Assert.That(RegionRoad.Revealed(0, 3, false), Is.False, "behind and never visited");
            Assert.That(RegionRoad.Revealed(0, 3, true), Is.True);
        }

        private static List<string> Ids(RegionRoad r) =>
            r.Chains.SelectMany(ch => ch.Dots).Select(d => d.Id + "/" + d.Kind + "/" + d.EncounterCapable + "/" + d.Bend + "/" + d.Terrain + "/" + d.Mystery).ToList();

        private static string Describe(RegionRoad r) =>
            string.Join(";", r.Majors.Select(m => m.ToString())) + "|" + string.Join(";", Ids(r));
    }
}
