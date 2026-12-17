using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2678 (§34.5): settlements.json (SettlementDef) and SettlementValidator. The real file starts empty, so
    /// the sample settlement lives here.</summary>
    public class SettlementContentTests
    {
        private static ContentDb Db()
        {
            var db = new ContentDb();
            db.Items["ore"] = new ItemDef { Id = "ore", Type = ItemType.CraftingMaterial };
            db.Items["herb"] = new ItemDef { Id = "herb", Type = ItemType.CraftingMaterial };
            db.Items["far_ore"] = new ItemDef { Id = "far_ore", Type = ItemType.CraftingMaterial };
            db.Items["salve"] = new ItemDef { Id = "salve", Type = ItemType.Consumable, BaseCost = 10 };
            db.Items["potion"] = new ItemDef { Id = "potion", Type = ItemType.Consumable, BaseCost = 10, SoldByVendor = true };
            db.DropTables["wolves"] = new DropTableDef { Id = "wolves", Entries = { new DropEntry { Item = "ore" }, new DropEntry { Item = "herb" } } };
            db.Classes["wolf"] = new ClassDef { Id = "wolf", DropTable = "wolves" };
            db.Stages["s1"] = new StageDef { Id = "s1", Name = "S1" };
            for (int w = 0; w < 5; w++) db.Stages["s1"].Waves.Add(new WaveDef { Enemies = { new SpawnDef { Class = "wolf" } } }); // a campaign stage has exactly 5 waves
            var t1 = new ThemeDef { Id = "t1", Name = "T1" };
            t1.Entries.Add(new EntryDef { Kind = EntryKind.Stage, Id = "s1" });
            t1.Entries.Add(new EntryDef { Kind = EntryKind.Settlement, Id = "millbrook" });
            db.Campaign.Themes.Add(t1);
            db.Campaign.Themes.Add(new ThemeDef { Id = "t2", Name = "T2" });
            db.Dialogues["talk_miller"] = new DialogueDef { Id = "talk_miller", Trigger = new DialogueTrigger { Kind = DialogueTriggerKind.Talk, Id = "party" } };
            db.Quests["lost_cart"] = new QuestDef { Id = "lost_cart" };
            db.Settlements["millbrook"] = new SettlementDef
            {
                Id = "millbrook", Name = SettlementDef.NameKey("millbrook"), Region = "t1", Inn = true,
                Npcs = { "talk_miller" }, QuestGivers = { "lost_cart" },
                Restock = { [CraftStation.Forge] = new List<string> { "ore" }, [CraftStation.Alchemy] = new List<string> { "herb" } },
                Vendors = { new SettlementVendorDef { Id = "herbwife", Name = SettlementDef.VendorKey("millbrook", "herbwife"), Role = "herbalist", Inventory = { "salve" } } },
            };
            return db;
        }

        private static List<string> Problems(ContentDb db)
        {
            var p = new List<string>();
            SettlementValidator.Validate(db, p);
            return p;
        }

        [Test]
        public void Sample_settlement_is_clean()
        {
            Assert.That(Problems(Db()), Is.Empty);
            var p = new List<string>();
            ContentLoader.ValidateEntries(Db(), p);
            Assert.That(p, Is.Empty);
        }

        [Test]
        public void Real_settlements_file_loads_and_validates()
        {
            Assert.That(Problems(TestKit.Real), Is.Empty);
        }

        [Test]
        public void Settlement_json_round_trips()
        {
            const string json = "[{\"Id\":\"a\",\"Name\":\"settlement:a\",\"Region\":\"t1\",\"Inn\":true,\"Restock\":{\"Forge\":[\"ore\"]},"
                + "\"Vendors\":[{\"Id\":\"v\",\"Name\":\"settlement:a/vendor/v\",\"Role\":\"smith\",\"Inventory\":[\"salve\"]}]}]";
            var db = ContentLoader.Load(n => n == "settlements" ? json : null);
            var s = db.Settlements["a"];
            Assert.That(s.Inn, Is.True);
            Assert.That(s.Restock[CraftStation.Forge], Is.EqualTo(new[] { "ore" }));
            Assert.That(s.Vendors.Single().Inventory, Is.EqualTo(new[] { "salve" }));
        }

        [Test]
        public void Unknown_ids_are_reported()
        {
            var db = Db();
            var s = db.Settlements["millbrook"];
            s.Npcs.Add("nobody");
            s.QuestGivers.Add("no_quest");
            s.Crawl = "ch99";
            s.Vendors[0].Inventory.Add("ghost");
            var p = Problems(db);
            Assert.That(p, Has.Some.Contains("unknown dialogue 'nobody'"));
            Assert.That(p, Has.Some.Contains("unknown quest 'no_quest'"));
            Assert.That(p, Has.Some.Contains("unknown Crawl 'ch99'"));
            Assert.That(p, Has.Some.Contains("unknown item 'ghost'"));
        }

        [Test]
        public void Literal_names_are_rejected()
        {
            var db = Db();
            db.Settlements["millbrook"].Name = "Millbrook";
            db.Settlements["millbrook"].Vendors[0].Name = "Old Wenna";
            var p = Problems(db);
            Assert.That(p.Count(x => x.Contains("is literal text")), Is.EqualTo(2));
        }

        [Test]
        public void A_placed_settlement_sits_in_its_own_region()
        {
            var db = Db();
            db.Campaign.Themes[1].Entries.Add(new EntryDef { Kind = EntryKind.Settlement, Id = "millbrook" });
            db.Campaign.Themes[1].Entries.Add(new EntryDef { Kind = EntryKind.Settlement, Id = "nowhere" });
            var p = Problems(db);
            Assert.That(p, Has.Some.Contains("theme t2 entry Settlement 'millbrook'"));
            Assert.That(p, Has.Some.Contains("unknown settlement"));
        }

        [Test]
        public void Restock_items_are_the_regions_materials()
        {
            var db = Db();
            db.Settlements["millbrook"].Restock[CraftStation.Forge].Add("far_ore");
            db.Settlements["millbrook"].Restock[CraftStation.Alchemy].Add("salve");
            var p = Problems(db);
            Assert.That(p, Has.Some.Contains("'far_ore' is not a material of region t1"));
            Assert.That(p, Has.Some.Contains("'salve' is not a crafting material"));
        }

        [Test]
        public void Vendor_stock_is_found_only_there()
        {
            var db = Db();
            db.Settlements["millbrook"].Vendors[0].Inventory.Add("potion");
            db.Settlements["otherton"] = new SettlementDef
            {
                Id = "otherton", Name = SettlementDef.NameKey("otherton"), Region = "t1",
                Vendors = { new SettlementVendorDef { Id = "v", Name = SettlementDef.VendorKey("otherton", "v"), Role = "pedlar", Inventory = { "salve" } } },
            };
            var p = Problems(db);
            Assert.That(p, Has.Some.Contains("'potion' is sold by a caravan vendor"));
            Assert.That(p, Has.Some.Contains("'salve' is also sold in settlement millbrook"));
        }
    }
}
