using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2681 (§34.5.4): a settlement visit restocks its regional materials into the right caravan vendor, held
    /// on the save; an unvisited settlement adds nothing.</summary>
    public class RestockTests
    {
        private static ContentDb Db()
        {
            var db = new ContentDb();
            db.Items["ore"] = new ItemDef { Id = "ore", Name = "Moor Ore", Type = ItemType.CraftingMaterial, BaseCost = 8, MaxStack = 20 };
            db.Items["herb"] = new ItemDef { Id = "herb", Name = "Bog Myrtle", Type = ItemType.CraftingMaterial, BaseCost = 4, MaxStack = 20 };
            db.Items["salt"] = new ItemDef { Id = "salt", Name = "Fen Salt", Type = ItemType.CraftingMaterial, BaseCost = 6, MaxStack = 20 };
            db.Settlements["millbrook"] = new SettlementDef
            {
                Id = "millbrook", Name = SettlementDef.NameKey("millbrook"), Region = "t1",
                Restock = { [CraftStation.Forge] = new List<string> { "ore" }, [CraftStation.Alchemy] = new List<string> { "herb" } },
            };
            db.Settlements["fenwick"] = new SettlementDef
            {
                Id = "fenwick", Name = SettlementDef.NameKey("fenwick"), Region = "t1",
                Restock = { [CraftStation.Alchemy] = new List<string> { "salt" } },
            };
            return db;
        }

        [Test]
        public void A_visit_adds_its_regional_stock_to_the_right_vendor()
        {
            var db = Db();
            var s = new SaveData();
            var arrived = Restock.Visit(db, s, "millbrook");
            Assert.That(arrived.Select(a => (a.Station, a.Item.Id)), Is.EquivalentTo(new[] { (CraftStation.Forge, "ore"), (CraftStation.Alchemy, "herb") }));
            Assert.That(Restock.Stock(db, s, CraftStation.Forge).Select(i => i.Id), Is.EqualTo(new[] { "ore" }), "ore goes to the Blacksmith");
            Assert.That(Restock.Stock(db, s, CraftStation.Alchemy).Select(i => i.Id), Is.EqualTo(new[] { "herb" }), "herbs go to the Alchemist");
            Assert.That(Restock.Has(s, CraftStation.Alchemy, "ore"), Is.False, "never to the wrong vendor");
            Assert.That(Restock.ArrivedLine(TestKit.Real, arrived), Does.Contain("Moor Ore for the Blacksmith").And.Contain("Bog Myrtle for the Alchemist"));
            Assert.That(Restock.Visit(db, s, "millbrook"), Is.Empty, "a second visit brings nothing new");
            Assert.That(Restock.Stock(db, s, CraftStation.Forge), Has.Count.EqualTo(1), "the stock stays after leaving");
        }

        [Test]
        public void An_unvisited_settlement_adds_nothing()
        {
            var db = Db();
            var s = new SaveData();
            Restock.Visit(db, s, "millbrook");
            Assert.That(Restock.Has(s, CraftStation.Alchemy, "salt"), Is.False, "fenwick was never reached");
            Assert.That(s.RestockedFrom, Does.Not.Contain("fenwick"));
        }

        [Test]
        public void Buying_from_a_restocked_shelf_takes_only_its_stock()
        {
            var db = Db();
            var s = new SaveData { Gold = 50 };
            Restock.Visit(db, s, "millbrook");
            Assert.That(Restock.Buy(db, s, CraftStation.Forge, new Dictionary<string, int> { ["herb"] = 1 }).Ok, Is.False, "the Blacksmith has no herbs");
            var r = Restock.Buy(db, s, CraftStation.Forge, new Dictionary<string, int> { ["ore"] = 2 });
            Assert.That(r.Ok, Is.True, r.Message);
            Assert.That(s.Gold, Is.EqualTo(34));
            Assert.That(s.Count("ore"), Is.EqualTo(2));
        }

        /// <summary>GG-T2966: a recipe drawing on a restocked material opens early, only at the station the material was
        /// restocked at, and only when its other inputs are reachable at the save's progress tier.</summary>
        [Test]
        public void A_restocked_material_opens_its_recipes_only_at_the_right_station()
        {
            var db = Db();
            db.Items["coal"] = new ItemDef { Id = "coal", Name = "Coal", Type = ItemType.CraftingMaterial, BaseCost = 3, MaxStack = 20, SoldByVendor = true, ShopTier = 1 };
            db.Items["gem"] = new ItemDef { Id = "gem", Name = "Gem", Type = ItemType.CraftingMaterial, BaseCost = 30, MaxStack = 20, SoldByVendor = true, ShopTier = 3 };
            foreach (var id in new[] { "blade", "tonic", "brooch", "crown" })
                db.Items[id] = new ItemDef { Id = id, Name = id, Rarity = id == "crown" ? ItemRarity.Legendary : ItemRarity.Common };
            RecipeDef R(string id, CraftStation st, string result, params string[] inputs) =>
                db.Recipes[id] = new RecipeDef { Id = id, Station = st, Result = result, Inputs = inputs.Select(i => new ItemCount { Item = i }).ToList() };
            var blade = R("r_blade", CraftStation.Forge, "blade", "ore", "coal");
            var tonic = R("r_tonic", CraftStation.Alchemy, "tonic", "ore", "coal");
            var brooch = R("r_brooch", CraftStation.Forge, "brooch", "ore", "gem");
            var crown = R("r_crown", CraftStation.Forge, "crown", "ore", "coal");

            var s = new SaveData();
            Assert.That(VendorTiers.RecipeOpen(db, s, blade), Is.False, "the ore drops nowhere: closed before the restock");
            Restock.Visit(db, s, "millbrook");
            Assert.That(VendorTiers.RecipeOpen(db, s, blade), Is.True, "ore restocked at the Blacksmith opens the forge recipe");
            Assert.That(VendorTiers.RecipeOpen(db, s, tonic), Is.False, "ore restocked at the Blacksmith never opens a brew");
            Assert.That(VendorTiers.RecipeOpen(db, s, brooch), Is.False, "its other input (tier 3) isn't reachable yet");
            Assert.That(VendorTiers.RecipeOpen(db, s, crown), Is.False, "a Legendary result keeps its own rarity band");
        }

        /// <summary>GG-T2965: a station vendor's Buy row is there only once its shelf holds restocked stock; the Blacksmith
        /// with Buy, Forge, Repair, Talk and Exit stays at the menu's five rows.</summary>
        [Test]
        public void A_station_vendor_gets_a_Buy_row_only_once_restocked()
        {
            var db = Db();
            var s = new SaveData();
            VendorMenuSpec Smith() => new VendorMenuSpec
            {
                Name = "Blacksmith", BuyCaption = Restock.BuyCaption(db, s, CraftStation.Forge),
                Services = { new VendorService { Id = "forge", Label = "Forge" }, new VendorService { Id = "repair", Label = "Repair" } },
            };
            VendorMenuSpec Alchemist() => new VendorMenuSpec
            {
                Name = "Alchemist", BuyCaption = Restock.BuyCaption(db, s, CraftStation.Alchemy),
                Services = { new VendorService { Id = "brew", Label = "Brew" } },
            };
            Assert.That(VendorMenu.Build(Smith(), VendorTalk.Seen).Select(r => r.Id), Is.EqualTo(new[] { "forge", "repair", VendorMenu.Talk, VendorMenu.Exit }),
                "nothing restocked: no Buy row");
            Assert.That(Restock.BuyCaption(db, s, CraftStation.Enchant), Is.Null);

            Restock.Visit(db, s, "millbrook");
            var smith = VendorMenu.Build(Smith(), VendorTalk.Seen);
            Assert.That(smith.Select(r => r.Id), Is.EqualTo(new[] { VendorMenu.Buy, "forge", "repair", VendorMenu.Talk, VendorMenu.Exit }));
            Assert.That(smith, Has.Count.EqualTo(VendorMenu.MaxRows), "the Blacksmith stays at five rows");
            Assert.That(VendorMenu.Build(Alchemist(), VendorTalk.Seen).First().Kind, Is.EqualTo(VendorRowKind.Buy));
            Assert.That(Restock.BuyCaption(db, s, CraftStation.Enchant), Is.Null, "millbrook brought the Enchantress nothing");
        }

        [Test]
        public void The_hub_names_a_settlements_restock_per_vendor()
        {
            var db = Db();
            var by = Restock.FromByVendor(db, db.Settlements["millbrook"]);
            Assert.That(by.Select(g => g.Station), Is.EqualTo(new[] { CraftStation.Forge, CraftStation.Alchemy }));
            Assert.That(by[0].Items.Select(i => i.Name), Is.EqualTo(new[] { "Moor Ore" }));
            Assert.That(by[1].Items.Select(i => i.Name), Is.EqualTo(new[] { "Bog Myrtle" }));
        }
    }
}
