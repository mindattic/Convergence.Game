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
                var majors = entries.Where(e => RegionRoad.IsMajor(e.Kind)).ToList();
                Assert.That(road.Majors.Select(m => m.Entry), Is.EqualTo(majors), region.Id);
                Assert.That(road.Chains.Count, Is.EqualTo(System.Math.Max(0, majors.Count - 1)), region.Id);
                var story = road.AllChains.SelectMany(ch => ch.Dots).Where(d => d.Kind == RoadDotKind.Story && !d.Prologue).Select(d => d.Entry);
                Assert.That(story, Is.EqualTo(entries.Where(e => !RegionRoad.IsMajor(e.Kind) && e.Kind != EntryKind.Camp)), region.Id + " beats in order");
                for (int i = 0; i < road.Chains.Count; i++)
                {
                    var ch = road.Chains[i];
                    Assert.That(ch.From, Is.SameAs(road.Majors[i]));
                    Assert.That(ch.To, Is.SameAs(road.Majors[i + 1]));
                    Assert.That(ch.FromKey, Is.EqualTo(road.Majors[i].Key));
                    Assert.That(ch.Dots.Count(d => d.Kind != RoadDotKind.Story), Is.InRange(RegionRoad.MinDots, RegionRoad.MaxDots), region.Id + " " + ch.FromKey);
                    Assert.That(ch.Dots.Count(d => d.Kind == RoadDotKind.SetPiece), Is.LessThanOrEqualTo(1));
                    Assert.That(ch.Dots[0].Kind, Is.Not.EqualTo(RoadDotKind.SetPiece));
                    if (ch.To.Kind == RoadNodeKind.Settlement)
                        Assert.That(ch.Dots.Any(d => d.Kind == RoadDotKind.SetPiece), Is.False, ch.FromKey + ": a beaten party can reach the settlement (GG-T3783)");
                    foreach (var d in ch.Dots)
                    {
                        Assert.That(d.Bend, Is.InRange(-1f, 1f));
                        Assert.That(System.Math.Abs(d.Bend), Is.GreaterThanOrEqualTo(RegionRoad.MinBend - 1e-6f));
                        if (d.Kind == RoadDotKind.SetPiece) { Assert.That(d.EncounterCapable, Is.False); Assert.That(d.CanCamp, Is.False); }
                        else Assert.That(d.CanCamp, Is.True);
                    }
                }
                var ids = road.AllChains.SelectMany(ch => ch.Dots).Select(d => d.Id).ToList();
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
            var dots = c.Campaign.Themes.SelectMany(r => RegionRoad.Build(c, new SaveData(), r.Id).AllChains).SelectMany(ch => ch.Dots).ToList();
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
            Assert.That(RegionRoad.NodeKind(EntryKind.Camp), Is.Null);
            Assert.That(RegionRoad.NodeKind(EntryKind.Dialogue), Is.Null);
            Assert.That(RegionRoad.NodeKind(EntryKind.Crawl), Is.Null);
            Assert.That(RegionRoad.NodeKind(EntryKind.Cutscene), Is.Null);

            var road = RegionRoad.Build(Db(), new SaveData(), "t1");
            Assert.That(road.Majors.Select(m => m.Kind), Is.EqualTo(new[]
                { RoadNodeKind.Battle, RoadNodeKind.Battle, RoadNodeKind.Settlement, RoadNodeKind.Battle }));
            Assert.That(road.Majors.Select(m => m.EntryIndex), Is.EqualTo(new[] { 0, 2, 3, 4 }));
            Assert.That(road.Majors[0].Waves, Is.EqualTo(ThemeDef.StageWaves));
            Assert.That(road.Majors[2].Waves, Is.EqualTo(0));
            Assert.That(road.Majors[2].IsCheckpoint, Is.True);
            Assert.That(road.Majors[0].IsCheckpoint, Is.False);
            Assert.That(road.Chains[0].Dots[0].Id, Is.EqualTo("Stage:s1~0"));
            Assert.That(road.Dot("Stage:s1~0"), Is.SameAs(road.Chains[0].Dots[0]));
            Assert.That(road.ChainOf("Settlement:town~1"), Is.SameAs(road.Chains[2]));
            // The dialogue between s1 and s2 is the last dot of the chain into s2, its id its entry key.
            var talk = road.Chains[0].Dots.Last();
            Assert.That(talk.Kind, Is.EqualTo(RoadDotKind.Story));
            Assert.That(talk.Id, Is.EqualTo("Dialogue:talk"));
            Assert.That(talk.EntryKey, Is.EqualTo("Dialogue:talk"));
            Assert.That(talk.Blocking, Is.False);
            Assert.That(talk.EncounterCapable, Is.False);
            Assert.That(talk.CanCamp, Is.True);
            Assert.That(road.Dot("Dialogue:talk"), Is.SameAs(talk));
            Assert.That(RegionRoad.CanPass(talk, null), Is.True, "a non-blocking beat never holds the party");
            Assert.That(RegionRoad.CanPass(new RoadDot { Kind = RoadDotKind.Story, Blocking = true, Id = "Dialogue:x" }, null), Is.False);
            Assert.That(road.Chains[0].Dots.Take(road.Chains[0].Dots.Count - 1).Select(d => d.Id),
                Is.EqualTo(RegionRoad.Dots("t1", "Stage:s1").Select(d => d.Id)), "a beat never renumbers the generated dots");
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

            Assert.That(camped.Majors.Count, Is.EqualTo(bare.Majors.Count), "a camp is never a bar");
            Assert.That(camped.Majors[0].Camp, Is.Not.Null, "start camp with no approach beats marks the first major");
            Assert.That(camped.Majors[0].IsCheckpoint, Is.True);
            var campDot = camped.Chains[1].Dots[0];
            Assert.That(camped.Chains[1].FromKey, Is.EqualTo("Stage:s2"));
            Assert.That(campDot.HasCamp, Is.True, "a camp after a major marks the first dot leaving it");
            Assert.That(campDot.IsCheckpoint(false), Is.True);
            Assert.That(camped.AllChains.SelectMany(ch => ch.Dots).Count(d => d.HasCamp), Is.EqualTo(1));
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
        public void AmbushOdds_EveryPass_RareWhereQuelled_ZeroAfterWipe() // GG-T2980
        {
            var d = new RoadDot { Id = "k~0", Kind = RoadDotKind.Gather, EncounterCapable = true };
            Assert.That(RegionRoad.EncounterChance(d, false, false), Is.EqualTo(RegionRoad.AmbushChance));
            Assert.That(RegionRoad.EncounterChance(d, true, false), Is.EqualTo(RegionRoad.QuelledAmbushChance));
            Assert.That(RegionRoad.QuelledAmbushChance, Is.LessThan(RegionRoad.AmbushChance));
            Assert.That(RegionRoad.AmbushChance, Is.LessThan(0.5));
            Assert.That(RegionRoad.EncounterChance(d, false, true), Is.EqualTo(0));
            Assert.That(RegionRoad.EncounterChance(new RoadDot { Kind = RoadDotKind.Empty }, false, false), Is.EqualTo(0));
            Assert.That(RegionRoad.EncounterChance(new RoadDot { Kind = RoadDotKind.SetPiece, EncounterCapable = true }, false, false), Is.EqualTo(0));
            Assert.That(RegionRoad.StageEncounterChance(false, false, false), Is.EqualTo(0), "an unwon stage is fought, not ambushed");
            Assert.That(RegionRoad.StageEncounterChance(true, false, false), Is.EqualTo(RegionRoad.StageAmbushChance));
            Assert.That(RegionRoad.StageEncounterChance(true, true, false), Is.EqualTo(RegionRoad.QuelledAmbushChance));
            Assert.That(RegionRoad.StageEncounterChance(true, false, true), Is.EqualTo(0));
        }

        [Test]
        public void Dots_WearTheirBiomesTerrain_AndMysteryBadges()
        {
            var c = TestKit.Real;
            var all = new List<RoadDot>();
            foreach (var region in c.Campaign.Themes)
            {
                Assert.That(RegionRoad.TerrainsOf(region.Id), Is.Not.SameAs(RegionRoad.TerrainsOf("nowhere")), region.Id + " has its own biome list");
                foreach (var d in RegionRoad.Build(c, new SaveData(), region.Id).AllChains.SelectMany(ch => ch.Dots))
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
        public void MajorRevealed_ReachedAndOpen_NextHidden()
        {
            Assert.That(RegionRoad.MajorRevealed(0, 0), Is.True, "the current open one");
            Assert.That(RegionRoad.MajorRevealed(1, 0), Is.False);
            Assert.That(RegionRoad.MajorHidden(1, 0), Is.True, "the next shows as ???");
            Assert.That(RegionRoad.MajorHidden(2, 0), Is.False, "further ones aren't drawn");
            Assert.That(RegionRoad.MajorRevealed(0, 3), Is.True, "reached stays revealed");
            Assert.That(RegionRoad.MajorRevealed(0, -1), Is.False);
            Assert.That(RegionRoad.MajorHidden(0, -1), Is.True);
            Assert.That(RegionRoad.MajorRevealed(-1, 2), Is.False);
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
            r.AllChains.SelectMany(ch => ch.Dots).Select(d => d.Id + "/" + d.Kind + "/" + d.EncounterCapable + "/" + d.Bend + "/" + d.Terrain + "/" + d.Mystery).ToList();

        // GG-T2885: campaign.json's Prologue on greenvalley's approach.

        [Test]
        public void Greenvalley_ApproachOpensWithThePrologueInOrder_AheadOfItsFirstStage()
        {
            var c = TestKit.Real;
            var s = new SaveData();
            var road = RegionRoad.Build(c, s, RegionRoad.PrologueRegion);
            var prologue = road.Approach.Dots.TakeWhile(d => d.Prologue).Select(d => d.Id).ToList();
            var p = c.Campaign.Prologue;
            Assert.That(prologue, Is.EqualTo(new[]
            {
                "Stage:" + p[0], "Stage:" + p[1], "Stage:" + p[2], "Stage:" + p[3],
                "Cutscene:" + RegionRoad.LearnSunderBeat, "Stage:" + p[4],
                "Cutscene:" + RegionRoad.LearnBoltBeat, "Cutscene:" + RegionRoad.StoneBeat, "Stage:" + p[5],
            }));
            Assert.That(p[0], Is.EqualTo("prologue-vault"));
            Assert.That(p[5], Is.EqualTo("prologue-ward"));
            Assert.That(road.Approach.Dots.Skip(prologue.Count).Any(d => d.Prologue), Is.False, "the prologue is one run at the head");
            Assert.That(road.Majors[0].Key, Is.EqualTo("Stage:greenvalley-01"));
            Assert.That(road.Approach.To, Is.SameAs(road.Majors[0]));
            var positions = road.Positions();
            Assert.That(road.PositionIndex("Stage:prologue-ward"), Is.LessThan(road.PositionIndex("Stage:greenvalley-01")));
            Assert.That(positions.Take(prologue.Count), Is.EqualTo(prologue));
            for (int i = 0; i < road.Approach.Dots.Count; i++) Assert.That(road.Approach.Dots[i].Index, Is.EqualTo(i));
            foreach (var d in road.Approach.Dots.Take(prologue.Count))
            {
                Assert.That(d.Kind, Is.EqualTo(d.Id.StartsWith("Stage:") ? RoadDotKind.Stage : RoadDotKind.Story), d.Id);
                Assert.That(road.Dot(d.Id), Is.SameAs(d), "a RoadKey can name it");
                Assert.That(RegionRoad.EncounterChance(d, true, false), Is.Zero);
            }
            Assert.That(road.Approach.Dots.Select(d => d.Id), Is.Unique);
        }

        [Test]
        public void OtherRegions_HaveNoPrologueStops()
        {
            var c = TestKit.Real;
            var s = new SaveData();
            foreach (var region in c.Campaign.Themes.Where(t => t.Id != RegionRoad.PrologueRegion))
                Assert.That(RegionRoad.Build(c, s, region.Id).AllChains.SelectMany(ch => ch.Dots).Any(d => d.Prologue), Is.False, region.Id);
        }

        [Test]
        public void PrologueEntries_PlaceTheBeatsBeforeTheRematchAndTheWard()
        {
            var e = RegionRoad.PrologueEntries(new[] { "a", "b", "c", "d", "e", "f" });
            Assert.That(e.Select(x => x.Kind + ":" + x.Id), Is.EqualTo(new[]
            {
                "Stage:a", "Stage:b", "Stage:c", "Stage:d", "Cutscene:" + RegionRoad.LearnSunderBeat, "Stage:e",
                "Cutscene:" + RegionRoad.LearnBoltBeat, "Cutscene:" + RegionRoad.StoneBeat, "Stage:f",
            }));
            Assert.That(RegionRoad.PrologueEntries(new[] { "a", null, "c" }).Select(x => x.Id), Is.EqualTo(new[] { "a", "c" }));
            Assert.That(RegionRoad.PrologueEntries(null), Is.Empty);
        }

        [Test]
        public void ProloguePassed_RoundTripsThroughTheSave()
        {
            var c = TestKit.Real;
            var s = new SaveData { Onboarding = new OnboardingSave { Step = OnboardingStep.Learn } };
            Assert.That(RegionRoad.ProloguePassed(s, "Cutscene:" + RegionRoad.LearnSunderBeat), Is.False);
            RegionRoad.PassPrologue(s, "Stage:prologue-vault");
            RegionRoad.PassPrologue(s, "Cutscene:" + RegionRoad.LearnSunderBeat);
            var back = Newtonsoft.Json.JsonConvert.DeserializeObject<SaveData>(Newtonsoft.Json.JsonConvert.SerializeObject(s));
            Assert.That(back.Version, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(RegionRoad.ProloguePassed(back, "Stage:prologue-vault"), Is.True);
            Assert.That(RegionRoad.ProloguePassed(back, "Cutscene:" + RegionRoad.LearnSunderBeat), Is.True);
            Assert.That(RegionRoad.ProloguePassed(back, "Stage:prologue-ward"), Is.False);
            Assert.That(RegionRoad.State(back, RegionRoad.PrologueRegion).Prologue.Contains("STAGE:PROLOGUE-VAULT"), Is.True, "case-folded");
            back.Onboarding.Step = OnboardingStep.Done;
            Assert.That(RegionRoad.ProloguePassed(back, "Stage:prologue-ward"), Is.True, "a finished onboarding passed them all");
            var road = RegionRoad.Build(c, back, RegionRoad.PrologueRegion);
            Assert.That(road.Approach.Dots.Where(d => d.Prologue).All(d => RegionRoad.CanPass(d, road.Passed(back))), Is.True);
            Assert.That(road.Approach.Dots.Where(d => d.Prologue).Any(d => RegionRoad.CanPass(d, null)), Is.False, "GG-T2887: an unpassed stop blocks");
        }

        private static string Describe(RegionRoad r) =>
            string.Join(";", r.Majors.Select(m => m.ToString())) + "|" + string.Join(";", Ids(r));
    }
}
