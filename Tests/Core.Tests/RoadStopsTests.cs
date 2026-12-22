using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2818: what road dots pay (RoadStops.Pay/Reach).</summary>
    public class RoadStopsTests
    {
        private const string Region = "rs";

        private static ContentDb Db()
        {
            var db = new ContentDb();
            var t = new ThemeDef { Id = Region, Name = "RS" };
            t.Entries.Add(new EntryDef { Kind = EntryKind.Stage, Id = "s1" });
            t.Entries.Add(new EntryDef { Kind = EntryKind.Settlement, Id = "town" });
            db.Campaign.Themes.Add(t);
            var stage = new StageDef { Id = "s1" };
            var wave = new WaveDef();
            wave.Enemies.Add(new SpawnDef { Class = "toad" });
            stage.Waves.Add(wave);
            db.Stages["s1"] = stage;
            db.Classes["toad"] = new ClassDef { Id = "toad", DropTable = "toad" };
            db.Items["mat_cap"] = new ItemDef { Id = "mat_cap", Type = ItemType.CraftingMaterial };
            db.Items["mat_gland"] = new ItemDef { Id = "mat_gland", Type = ItemType.CraftingMaterial };
            var dt = new DropTableDef { Id = "toad", CoinsMin = 4, CoinsMax = 8 };
            dt.Entries.Add(new DropEntry { Item = "mat_cap", Chance = 0.5f });
            dt.Entries.Add(new DropEntry { Item = "mat_gland", Chance = 0.5f, Min = 1, Max = 2 });
            db.DropTables["toad"] = dt;
            return db;
        }

        private static SaveData Save()
        {
            var s = new SaveData { Gold = 0 };
            s.Roster.Add(new HeroSave { ClassId = "knight", TotalXp = 0, Hp = 4 });
            s.Party.Add("knight");
            return s;
        }

        private static ThemeDef Theme(ContentDb c) => Progression.Region(c, Region);
        private static RoadDot Dot(string id, RoadDotKind kind, bool mystery = false) => new RoadDot { Id = id, Kind = kind, Mystery = mystery };
        private static int Bag(SaveData s) => s.Inventory.Values.Sum();

        [Test]
        public void Treasure_pays_gold_and_a_region_drop_once()
        {
            var c = Db(); var s = Save();
            var p = RoadStops.Pay(c, s, Theme(c), Dot("a~0", RoadDotKind.Treasure));
            Assert.That(p.Kind, Is.EqualTo(RoadDotKind.Treasure));
            Assert.That(p.Gold, Is.GreaterThanOrEqualTo(RoadStops.TreasureMinGold));
            Assert.That(s.Gold, Is.EqualTo(p.Gold));
            Assert.That(p.Items.Count, Is.EqualTo(1));
            Assert.That(new[] { "mat_cap", "mat_gland" }, Does.Contain(p.Items[0].Item));
            Assert.That(s.Count(p.Items[0].Item), Is.EqualTo(p.Items[0].Count));

            var again = RoadStops.Pay(c, s, Theme(c), Dot("a~0", RoadDotKind.Treasure));
            Assert.That(again.Taken, Is.True);
            Assert.That(again.IsEmpty, Is.True);
            Assert.That(s.Gold, Is.EqualTo(p.Gold));
        }

        [Test]
        public void Treasure_gold_rises_along_the_road()
        {
            var c = Db(); var region = Theme(c);
            Assert.That(RoadStops.TreasureFloor(c, region), Is.EqualTo(RoadStops.TreasureMinGold));
            c.Campaign.Themes.Insert(0, new ThemeDef { Id = "before", Name = "Before" });
            Assert.That(RoadStops.TreasureFloor(c, region), Is.EqualTo(RoadStops.TreasureMinGold * 2));
            Assert.That(RoadStops.Pay(c, Save(), region, Dot("a~0", RoadDotKind.Treasure)).Gold, Is.GreaterThanOrEqualTo(RoadStops.TreasureMinGold * 2));
        }

        [Test]
        public void Treasure_is_deterministic_per_dot()
        {
            var c = Db();
            var a = RoadStops.Pay(c, Save(), Theme(c), Dot("a~1", RoadDotKind.Treasure));
            var b = RoadStops.Pay(c, Save(), Theme(c), Dot("a~1", RoadDotKind.Treasure));
            Assert.That(b.Gold, Is.EqualTo(a.Gold));
            Assert.That(b.Items[0].Item, Is.EqualTo(a.Items[0].Item));
            Assert.That(b.Items[0].Count, Is.EqualTo(a.Items[0].Count));
        }

        [Test]
        public void Treasure_with_no_drop_tables_still_pays_gold()
        {
            var c = Db(); c.DropTables.Clear(); var s = Save();
            var p = RoadStops.Pay(c, s, Theme(c), Dot("a~0", RoadDotKind.Treasure));
            Assert.That(p.Gold, Is.EqualTo(RoadStops.TreasureMinGold));
            Assert.That(p.Items, Is.Empty);
        }

        [Test]
        public void Gather_pays_a_region_material_and_regrows_after_steps()
        {
            var c = Db(); var s = Save();
            var dot = Dot("a~2", RoadDotKind.Gather);
            var p = RoadStops.Pay(c, s, Theme(c), dot);
            Assert.That(p.Kind, Is.EqualTo(RoadDotKind.Gather));
            Assert.That(p.Items.Count, Is.EqualTo(1));
            Assert.That(p.Items[0].Count, Is.InRange(RoadStops.GatherMin, RoadStops.GatherMax));
            int bag = Bag(s);

            for (int i = 1; i < RoadStops.RegrowSteps; i++)
            {
                var early = RoadStops.Pay(c, s, Theme(c), dot);
                Assert.That(early.Regrowing, Is.True, "step " + i);
                Assert.That(early.IsEmpty, Is.True);
            }
            Assert.That(Bag(s), Is.EqualTo(bag));

            var regrown = RoadStops.Pay(c, s, Theme(c), dot);
            Assert.That(regrown.Kind, Is.EqualTo(RoadDotKind.Gather));
            Assert.That(Bag(s), Is.GreaterThan(bag));
        }

        [Test]
        public void Gather_with_no_region_materials_is_empty()
        {
            var c = Db(); c.DropTables.Clear(); var s = Save();
            var p = RoadStops.Pay(c, s, Theme(c), Dot("a~2", RoadDotKind.Gather));
            Assert.That(p.Kind, Is.EqualTo(RoadDotKind.Empty));
            Assert.That(p.IsEmpty, Is.True);
        }

        [Test]
        public void Grind_gives_each_party_hero_small_xp_and_repeats_after_regrowth()
        {
            var c = Db(); var s = Save();
            var dot = Dot("a~3", RoadDotKind.Grind);
            var p = RoadStops.Pay(c, s, Theme(c), dot);
            Assert.That(p.XpEach, Is.EqualTo(RoadStops.GrindXp));
            Assert.That(s.Hero("knight").TotalXp, Is.EqualTo(RoadStops.GrindXp));

            // Shuttling to a neighbour and back pays only after the regrow steps.
            var other = Dot("a~4", RoadDotKind.Empty);
            RoadStops.Pay(c, s, Theme(c), other);
            Assert.That(RoadStops.Pay(c, s, Theme(c), dot).Regrowing, Is.True);
            RoadStops.Pay(c, s, Theme(c), other);
            Assert.That(RoadStops.Pay(c, s, Theme(c), dot).XpEach, Is.EqualTo(RoadStops.GrindXp));
            Assert.That(s.Hero("knight").TotalXp, Is.EqualTo(2 * RoadStops.GrindXp));
        }

        [Test]
        public void SideQuest_offers_an_unmet_request_of_the_region_once()
        {
            var c = Db(); var s = Save();
            c.Requests.Add(new RequestDef { Id = "req_toad", Hero = "ranger", Entry = "s1", Item = "mat_cap" });
            c.Requests.Add(new RequestDef { Id = "req_far", Hero = "bard", Entry = "elsewhere", Item = "mat_cap" });
            var p = RoadStops.Pay(c, s, Theme(c), Dot("a~5", RoadDotKind.SideQuest));
            Assert.That(p.Kind, Is.EqualTo(RoadDotKind.SideQuest));
            Assert.That(p.Request?.Id, Is.EqualTo("req_toad"));
            Assert.That(RoadStops.Pay(c, s, Theme(c), Dot("a~5", RoadDotKind.SideQuest)).Taken, Is.True);
        }

        [Test]
        public void SideQuest_with_nothing_on_offer_is_empty_and_can_offer_later()
        {
            var c = Db(); var s = Save();
            var p = RoadStops.Pay(c, s, Theme(c), Dot("a~5", RoadDotKind.SideQuest));
            Assert.That(p.Kind, Is.EqualTo(RoadDotKind.Empty));
            Assert.That(p.Taken, Is.False);

            c.Requests.Add(new RequestDef { Id = "req_toad", Hero = "ranger", Entry = "s1", Item = "mat_cap" });
            Assert.That(RoadStops.Pay(c, s, Theme(c), Dot("a~5", RoadDotKind.SideQuest)).Request?.Id, Is.EqualTo("req_toad"));
        }

        [Test]
        public void Story_and_set_piece_dots_pay_nothing()
        {
            var c = Db(); var s = Save();
            Assert.That(RoadStops.Pay(c, s, Theme(c), Dot("a~6", RoadDotKind.Story, true)).IsEmpty, Is.True);
            Assert.That(RoadStops.Pay(c, s, Theme(c), Dot("a~7", RoadDotKind.SetPiece, true)).IsEmpty, Is.True);
            Assert.That(s.Gold, Is.Zero);
            Assert.That(s.Hero("knight").TotalXp, Is.Zero);
        }

        [Test]
        public void Skill_find_is_rare_rolled_once_and_paid_to_the_party()
        {
            var c = Db();
            // A dot id whose skill roll hits, and one whose roll misses.
            string hit = Enumerable.Range(0, 2000).Select(i => "m~" + i).First(id => RoadStops.Roll(Region, id, "skill") < RoadStops.SkillFindChance);
            string miss = Enumerable.Range(0, 2000).Select(i => "m~" + i).First(id => RoadStops.Roll(Region, id, "skill") >= RoadStops.SkillFindChance);

            var s = Save();
            var p = RoadStops.Pay(c, s, Theme(c), Dot(hit, RoadDotKind.Empty, mystery: true));
            int found = Convergence.Core.Rules.Formulas.XpForPoints(1, RoadStops.SkillFindPoints); // GG-T3640: a Lv 1 knight's share
            Assert.That(p.FindPoints, Is.EqualTo(RoadStops.SkillFindPoints));
            Assert.That(s.Hero("knight").TotalXp, Is.EqualTo(found));
            Assert.That(RoadStops.Pay(c, s, Theme(c), Dot(hit, RoadDotKind.Empty, mystery: true)).FindPoints, Is.Zero);
            Assert.That(s.Hero("knight").TotalXp, Is.EqualTo(found));

            Assert.That(RoadStops.Pay(c, Save(), Theme(c), Dot(miss, RoadDotKind.Treasure)).FindPoints, Is.Zero);
            // A plain (not Mystery) Gather dot never finds one.
            Assert.That(RoadStops.Pay(c, Save(), Theme(c), Dot(hit, RoadDotKind.Gather)).FindPoints, Is.Zero);
            // Rare: well under a quarter of dots.
            int finds = Enumerable.Range(0, 1000).Count(i => RoadStops.Roll(Region, "r~" + i, "skill") < RoadStops.SkillFindChance);
            Assert.That(finds, Is.InRange(40, 200));
        }

        [Test]
        public void Reach_pays_a_generated_road_dot_and_ignores_majors()
        {
            var c = Db(); var s = Save();
            var road = RegionRoad.Build(c, s, Region);
            var dot = road.AllChains.SelectMany(ch => ch.Dots).First();
            var p = RoadStops.Reach(c, s, Region, dot.Id);
            Assert.That(p.DotId, Is.EqualTo(dot.Id));
            Assert.That(RoadStops.Reach(c, s, Region, "Stage:s1").IsEmpty, Is.True);
            Assert.That(RegionRoad.State(s, Region).Steps, Is.EqualTo(1));
        }
    }
}
