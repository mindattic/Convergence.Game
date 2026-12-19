using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T3096: the shipped content holds together. Every content reference resolves, products.json and every
    /// storyline validate on their own, and everything a shop sells or a recipe makes can be had for gold: a Merchant or
    /// settlement item buys at its price once its tier is open, and every recipe's materials drop, sell or can be made.</summary>
    public class ContentIntegrityTests
    {
        private static ContentDb Real => TestKit.Real;

        /// <summary>A save that has cleared the whole campaign: every Merchant tier open, nothing bought yet.</summary>
        private static SaveData Finished(ContentDb c, int gold) =>
            new SaveData { HighestClearedStage = c.CampaignStages().Count - 1, Gold = gold };

        // ── References ───────────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void Real_content_loads_without_problems()
        {
            Assert.That(Real.LoadProblems, Is.Empty, string.Join("\n", Real.LoadProblems));
        }

        [Test]
        public void Every_content_reference_resolves()
        {
            var problems = ContentLoader.Validate(Real);
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        // ── Products ─────────────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void Products_json_validates_and_every_product_names_a_loaded_storyline()
        {
            var c = Real;
            var p = new List<string>();
            ProductSheet.Validate(c, p);
            Assert.That(p, Is.Empty, string.Join("\n", p));
            Assert.That(c.Products.Products, Is.Not.Empty);
            foreach (var product in c.Products.Products)
                Assert.That(c.TryStoryline(product.Storyline), Is.Not.Null, $"product {product.Id}: storyline '{product.Storyline}'");
        }

        // ── Storylines ───────────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void Every_storyline_file_is_indexed_and_loaded()
        {
            var c = Real;
            var folder = Path.Combine(TestKit.ContentDir, Storylines.Folder);
            var files = Directory.GetFiles(folder, "*.json")
                .Select(Path.GetFileNameWithoutExtension)
                .Where(n => !string.Equals(n, "index", StringComparison.OrdinalIgnoreCase))
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            var loaded = c.StorylineOrder.Select(s => s.Id).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            Assert.That(files, Is.Not.Empty);
            Assert.That(loaded, Is.EqualTo(files).Using((IEqualityComparer<string>)StringComparer.OrdinalIgnoreCase),
                "every storylines/*.json is named in storylines/index.json and loads");
            Assert.That(c.FullGame, Is.Not.Null, "the full game's storyline");
        }

        [Test]
        public void Every_storyline_validates()
        {
            var c = Real;
            var p = new List<string>();
            Storylines.Validate(c, p);
            Assert.That(c.StorylineOrder, Is.Not.Empty);
            foreach (var s in c.StorylineOrder)
            {
                var own = p.Where(x => x.StartsWith($"storyline {s.Id}:", StringComparison.Ordinal)
                    || x.StartsWith($"storyline {s.Id} ", StringComparison.Ordinal)).ToList();
                Assert.That(own, Is.Empty, $"storyline {s.Id}:\n" + string.Join("\n", own));
                Assert.That(s.Chapters, Is.Not.Empty, $"storyline {s.Id} has chapters");
                foreach (var ch in s.Chapters)
                {
                    Assert.That(c.TryStage(Storylines.StartStage(c, ch)), Is.Not.Null, $"storyline {s.Id} chapter {ch.Id}: start stage");
                    Assert.That(c.TryStage(Storylines.ExitStage(c, ch)), Is.Not.Null, $"storyline {s.Id} chapter {ch.Id}: exit stage");
                }
            }
            Assert.That(p, Is.Empty, string.Join("\n", p));
        }

        // ── The Merchant ─────────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void Every_vendor_item_has_a_gold_price_and_a_real_tier()
        {
            var c = Real;
            var bad = c.Items.Values.Where(i => i.SoldByVendor && (i.BaseCost <= 0 || i.ShopTier < 0 || i.ShopTier > VendorTiers.Count))
                .Select(i => $"{i.Id} (BaseCost {i.BaseCost}, ShopTier {i.ShopTier})").ToList();
            Assert.That(bad, Is.Empty, "SoldByVendor items the Merchant can never sell: " + string.Join(", ", bad));
        }

        [Test]
        public void Every_vendor_tier_opens_on_a_campaign_stage()
        {
            var c = Real;
            for (int t = 2; t <= VendorTiers.Count; t++)
                Assert.That(VendorTiers.ClearsFor(c, t), Is.LessThan(int.MaxValue),
                    $"tier {t} opens after '{VendorTiers.OpensAfter[t - 1]}', which is not a campaign stage");
        }

        [Test]
        public void Every_merchant_item_buys_for_its_price_once_its_tier_is_open()
        {
            var c = Real;
            var stock = Shop.Stock(c);
            Assert.That(stock, Is.Not.Empty);
            foreach (var item in stock)
            {
                var s = Finished(c, item.BaseCost);
                Assert.That(VendorTiers.OnShelf(c, s, item), Is.True, $"{item.Id} on the shelf after the campaign");
                var r = Shop.Buy(c, s, new Dictionary<string, int> { [item.Id] = 1 });
                Assert.That(r.Ok, Is.True, $"{item.Id}: {r.Message}");
                Assert.That(s.Count(item.Id), Is.EqualTo(1), item.Id);
                Assert.That(s.Gold, Is.EqualTo(0), $"{item.Id} costs exactly its BaseCost {item.BaseCost}");
            }
        }

        [Test]
        public void Every_settlement_vendor_item_buys_for_its_price()
        {
            var c = Real;
            foreach (var town in c.Settlements.Values.Where(t => t != null))
                foreach (var vendor in town.Vendors.Where(v => v != null))
                    foreach (var id in vendor.Inventory)
                    {
                        string at = $"settlement {town.Id} vendor {vendor.Id} item '{id}'";
                        var item = c.TryItem(id);
                        Assert.That(item, Is.Not.Null, at + " is not an item");
                        Assert.That(item.BaseCost, Is.GreaterThan(0), at + " has no gold price, so it never shows");
                        var s = Finished(c, item.BaseCost);
                        var r = SettlementShop.Buy(c, s, vendor, new Dictionary<string, int> { [id] = 1 });
                        Assert.That(r.Ok, Is.True, $"{at}: {r.Message}");
                        Assert.That(s.Gold, Is.EqualTo(0), at + " costs exactly its BaseCost");
                    }
        }

        // ── Recipes ──────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>An item the player can get: dropped, sold or made (<see cref="VendorTiers.ItemTier"/>), or sold at a settlement.</summary>
        private static bool Obtainable(ContentDb c, string id) =>
            id != null && (VendorTiers.ItemTier(c, id) >= 1 || SettlementShop.SoldIn(c, id) != null);

        [Test]
        public void Every_recipe_costs_gold_it_can_pay_and_makes_a_real_item()
        {
            var c = Real;
            var bad = c.Recipes.Values.Where(r => r.Gold < 0 || c.TryItem(r.Result) == null || r.ResultCount < 1)
                .Select(r => $"{r.Id} (Gold {r.Gold}, Result '{r.Result}' x{r.ResultCount})").ToList();
            Assert.That(bad, Is.Empty, string.Join(", ", bad));
        }

        [Test]
        public void Every_recipe_material_can_be_had_so_the_recipe_is_obtainable_with_gold()
        {
            var c = Real;
            var missing = new List<string>();
            foreach (var r in c.Recipes.Values)
            {
                foreach (var ic in r.Inputs)
                    if (!Obtainable(c, ic?.Item)) missing.Add($"{r.Id}: input '{ic?.Item}'");
                if (r.BaseItem != null && !Obtainable(c, r.BaseItem)) missing.Add($"{r.Id}: base item '{r.BaseItem}'");
            }
            Assert.That(missing, Is.Empty, "recipe materials that never drop, sell or can be made:\n" + string.Join("\n", missing));
        }

        [Test]
        public void Every_gated_recipe_opens_by_the_end_of_the_campaign()
        {
            var c = Real;
            var s = Finished(c, 0);
            var shut = c.Recipes.Values.Where(r => VendorTiers.Gated(r) && !VendorTiers.RecipeOpen(c, s, r)).Select(r => r.Id).ToList();
            Assert.That(shut, Is.Empty, "recipes still shut after the whole campaign: " + string.Join(", ", shut));
        }

        [Test]
        public void Every_recipe_scroll_teaches_a_real_recipe_and_can_be_had()
        {
            var c = Real;
            foreach (var scroll in c.Items.Values.Where(i => i.TeachesRecipe != null && !c.IsRetiredScroll(i)))
            {
                Assert.That(c.TryRecipe(scroll.TeachesRecipe), Is.Not.Null, $"{scroll.Id} teaches '{scroll.TeachesRecipe}'");
                Assert.That(Obtainable(c, scroll.Id), Is.True, $"{scroll.Id} never drops, sells or can be made");
            }
        }
    }
}
