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
            Assert.That(Restock.ArrivedLine(arrived), Does.Contain("Moor Ore for the Blacksmith").And.Contain("Bog Myrtle for the Alchemist"));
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
    }
}
