using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2682 (§34.5.5): a settlement's own vendors sell items found only at that settlement (never on the
    /// Merchant's shelf, never at another settlement), and what the party buys there stays in the bag.</summary>
    public class SettlementVendorTests
    {
        private static ContentDb Db()
        {
            var db = new ContentDb();
            db.Items["salve"] = new ItemDef { Id = "salve", Name = "Millbrook Salve", Type = ItemType.Consumable, BaseCost = 10, MaxStack = 9 };
            db.Items["lantern"] = new ItemDef { Id = "lantern", Name = "Fen Lantern", Type = ItemType.Consumable, BaseCost = 15, MaxStack = 9 };
            db.Items["potion"] = new ItemDef { Id = "potion", Name = "Potion", Type = ItemType.Consumable, BaseCost = 5, MaxStack = 9, SoldByVendor = true };
            var t1 = new ThemeDef { Id = "t1", Name = "T1" };
            t1.Entries.Add(new EntryDef { Kind = EntryKind.Settlement, Id = "millbrook" });
            t1.Entries.Add(new EntryDef { Kind = EntryKind.Settlement, Id = "fenwick" });
            db.Campaign.Themes.Add(t1);
            db.Settlements["millbrook"] = new SettlementDef
            {
                Id = "millbrook", Name = SettlementDef.NameKey("millbrook"), Region = "t1",
                Vendors = { new SettlementVendorDef { Id = "herbwife", Name = SettlementDef.VendorKey("millbrook", "herbwife"), Role = "herbalist", Inventory = { "salve" } } },
            };
            db.Settlements["fenwick"] = new SettlementDef
            {
                Id = "fenwick", Name = SettlementDef.NameKey("fenwick"), Region = "t1",
                Vendors = { new SettlementVendorDef { Id = "chandler", Name = SettlementDef.VendorKey("fenwick", "chandler"), Role = "chandler", Inventory = { "lantern" } } },
            };
            return db;
        }

        private static SettlementVendorDef Vendor(ContentDb db, string town) => db.Settlements[town].Vendors.Single();

        [Test]
        public void Sample_content_is_clean()
        {
            var p = new List<string>();
            SettlementValidator.Validate(Db(), p);
            Assert.That(p, Is.Empty);
        }

        [Test]
        public void A_unique_item_is_sold_only_at_its_settlement()
        {
            var db = Db();
            var salve = db.Items["salve"];
            Assert.That(SettlementShop.Stock(db, Vendor(db, "millbrook")), Is.EqualTo(new[] { salve }));
            Assert.That(SettlementShop.Sells(db, Vendor(db, "fenwick"), salve), Is.False, "another settlement's vendor never sells it");
            Assert.That(SettlementShop.SoldIn(db, "salve")?.Id, Is.EqualTo("millbrook"));
            Assert.That(Shop.Stock(db), Does.Not.Contain(salve), "the caravan's Merchant never sells it");
            Assert.That(SettlementShop.SoldIn(db, "potion"), Is.Null, "a Merchant item is no settlement's");
        }

        [Test]
        public void Buying_takes_only_the_vendors_own_wares_and_they_stay_in_the_bag()
        {
            var db = Db();
            var s = new SaveData { Gold = 100 };
            Assert.That(SettlementShop.Buy(db, s, Vendor(db, "fenwick"), new Dictionary<string, int> { ["salve"] = 1 }).Ok, Is.False,
                "fenwick's chandler doesn't sell millbrook's salve");
            Assert.That(SettlementShop.Buy(db, s, Vendor(db, "millbrook"), new Dictionary<string, int> { ["potion"] = 1 }).Ok, Is.False,
                "a settlement vendor doesn't sell the Merchant's stock");
            Assert.That(s.Gold, Is.EqualTo(100));

            var r = SettlementShop.Buy(db, s, Vendor(db, "millbrook"), new Dictionary<string, int> { ["salve"] = 2 });
            Assert.That(r.Ok, Is.True, r.Message);
            Assert.That(s.Gold, Is.EqualTo(80));
            Assert.That(s.Count("salve"), Is.EqualTo(2), "bought items are the party's, wherever the caravan goes next");

            Assert.That(SettlementShop.Buy(db, s, Vendor(db, "millbrook"), new Dictionary<string, int> { ["salve"] = 9 }).Ok, Is.False, "not enough gold");
            Assert.That(s.Count("salve"), Is.EqualTo(2));
        }

        [Test]
        public void The_vendor_menu_is_buy_and_exit_and_names_the_role()
        {
            var db = Db();
            var v = Vendor(db, "millbrook");
            Assert.That(SettlementShop.Name(db, v), Is.EqualTo("Herbalist"), "a Prose key name falls back to the role, never the raw key");
            var rows = VendorMenu.Build(SettlementShop.Menu(db, v), VendorTalk.Hidden);
            Assert.That(rows.Select(r => r.Kind), Is.EqualTo(new[] { VendorRowKind.Buy, VendorRowKind.Exit }));
        }
    }
}
