using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3078: products.json carries docs/PRODUCTS.md's two products, and its validator holds them to the
    /// store rules that page decides (name length, no "demo" in a name, ids, launcher label, data folder).</summary>
    public class ProductsTests
    {
        private static ProductDef Prologue() => new ProductDef
        {
            Id = ProductSheet.PrologueId, Name = "Convergence: Prologue", PriceUsd = 0m,
            AndroidPackage = "com.mindattic.convergence.prologue", IosBundleId = "com.mindattic.convergence.prologue",
            LauncherLabel = "Prologue", ProductName = "Convergence Prologue", Storyline = "cdos-demo",
            Sells = ProductSheet.FullGameId,
            StoreLinks = { ["Android"] = "https://play.google.com/store/apps/details?id=com.mindattic.convergence" },
        };

        private static ProductDef Full() => new ProductDef
        {
            Id = ProductSheet.FullGameId, Name = "Convergence: Fall of Somnolith", PriceUsd = 4.99m,
            AndroidPackage = "com.mindattic.convergence", IosBundleId = "com.mindattic.convergence",
            LauncherLabel = "Convergence", ProductName = "Convergence", Storyline = "cdos",
        };

        private static List<string> Problems(params ProductDef[] products)
        {
            var db = new ContentDb();
            db.Products.Products.AddRange(products);
            var p = new List<string>();
            ProductSheet.Validate(db, p);
            return p;
        }

        [Test]
        public void The_real_products_json_is_valid()
        {
            var p = new List<string>();
            ProductSheet.Validate(Real, p);
            Assert.That(p, Is.Empty);
            Assert.That(ContentLoader.Validate(Real).Where(x => x.StartsWith("products")), Is.Empty);
        }

        [Test]
        public void The_real_products_match_PRODUCTS_md()
        {
            var pro = Real.Products.Prologue;
            var full = Real.Products.FullGame;
            Assert.That(pro, Is.Not.Null);
            Assert.That(full, Is.Not.Null);
            Assert.That(pro.Name, Is.EqualTo("Convergence: Prologue"));
            Assert.That(full.Name, Is.EqualTo("Convergence: Fall of Somnolith"));
            Assert.That(pro.Free, Is.True);
            Assert.That(full.PriceText, Is.EqualTo("$4.99"));
            Assert.That(pro.AndroidPackage, Is.EqualTo("com.mindattic.convergence.prologue"));
            Assert.That(full.AndroidPackage, Is.EqualTo("com.mindattic.convergence"));
            Assert.That(pro.IosBundleId, Is.EqualTo(pro.AndroidPackage));
            Assert.That(full.IosBundleId, Is.EqualTo(full.AndroidPackage));
            Assert.That(pro.LauncherLabel, Is.EqualTo("Prologue"));
            Assert.That(full.LauncherLabel, Is.EqualTo("Convergence"));
            Assert.That(pro.ProductName, Is.EqualTo("Convergence Prologue"));
            Assert.That(full.ProductName, Is.EqualTo("Convergence"));
            Assert.That(pro.Storyline, Is.EqualTo("cdos-demo"));
            Assert.That(full.Storyline, Is.EqualTo(ContentDb.FullGameId));
            Assert.That(pro.Sells, Is.EqualTo(ProductSheet.FullGameId));
            Assert.That(full.Sells, Is.Null);
            Assert.That(pro.Monetized, Is.False);
            Assert.That(full.Monetized, Is.False);
        }

        [Test]
        public void The_Prologue_links_to_the_full_games_own_store_page_per_platform()
        {
            var pro = Real.Products.Prologue;
            Assert.That(pro.StoreLink("Android"), Is.EqualTo("https://play.google.com/store/apps/details?id=com.mindattic.convergence"));
            Assert.That(pro.StoreLink("android"), Is.EqualTo(pro.StoreLink("Android")), "platform keys ignore case");
            Assert.That(pro.StoreLink("Ios"), Is.Null, "no App Store listing yet");
            Assert.That(pro.StoreLink("Steam"), Is.Null, "no Steam listing yet");
            Assert.That(Real.Products.FullGame.StoreLink("Android"), Is.Null, "the full game sells nothing");
        }

        [Test]
        public void A_fixture_pair_is_valid()
        {
            Assert.That(Problems(Prologue(), Full()), Is.Empty);
        }

        [Test]
        public void A_database_without_products_skips_the_checks()
        {
            Assert.That(Problems(), Is.Empty);
        }

        [Test]
        public void Both_products_must_exist()
        {
            Assert.That(Problems(Full()), Has.Some.Contains("no 'prologue' product"));
        }

        [Test]
        public void A_name_over_30_characters_or_saying_demo_is_refused()
        {
            var a = Prologue(); a.Name = "Convergence: The Long Prologue Edition";
            Assert.That(Problems(a, Full()), Has.Some.Contains("over the store's 30"));
            var b = Prologue(); b.Name = "Convergence Demo";
            Assert.That(Problems(b, Full()), Has.Some.Contains("Apple 2.2"));
        }

        [Test]
        public void Two_products_cannot_share_a_package_bundle_or_data_folder()
        {
            var a = Prologue(); a.AndroidPackage = "com.mindattic.convergence"; a.IosBundleId = "com.mindattic.convergence"; a.ProductName = "Convergence";
            var p = Problems(a, Full());
            Assert.That(p, Has.Some.Contains("AndroidPackage 'com.mindattic.convergence' is another product's"));
            Assert.That(p, Has.Some.Contains("IosBundleId 'com.mindattic.convergence' is another product's"));
            Assert.That(p, Has.Some.Contains("share a data folder"));
        }

        [Test]
        public void A_product_name_with_a_colon_cannot_name_a_windows_folder()
        {
            var a = Prologue(); a.ProductName = "Convergence: Prologue";
            Assert.That(Problems(a, Full()), Has.Some.Contains("cannot name a Windows folder"));
        }

        [Test]
        public void A_long_launcher_label_is_refused()
        {
            var a = Prologue(); a.LauncherLabel = "Convergence Prologue";
            Assert.That(Problems(a, Full()), Has.Some.Contains("launchers cut it"));
        }

        [Test]
        public void Store_links_name_known_platforms_over_https_and_something_sold()
        {
            var a = Prologue(); a.StoreLinks["Xbox"] = "http://example.com";
            var p = Problems(a, Full());
            Assert.That(p, Has.Some.Contains("platform 'Xbox'"));
            Assert.That(p, Has.Some.Contains("must be an https store page"));
            var b = Full(); b.StoreLinks["Android"] = "https://play.google.com/store/apps/details?id=x";
            Assert.That(Problems(Prologue(), b), Has.Some.Contains("StoreLinks with nothing it Sells"));
            var c = Prologue(); c.Sells = "missing";
            Assert.That(Problems(c, Full()), Has.Some.Contains("Sells unknown product 'missing'"));
        }

        [Test]
        public void An_unknown_storyline_is_refused_when_storylines_are_loaded()
        {
            var db = new ContentDb();
            db.Storylines["cdos"] = new StorylineDef { Id = "cdos" };
            db.StorylineOrder.Add(db.Storylines["cdos"]);
            db.Products.Products.AddRange(new[] { Prologue(), Full() });
            var p = new List<string>();
            ProductSheet.Validate(db, p);
            Assert.That(p, Has.Some.Contains("unknown storyline 'cdos-demo'"));
            Assert.That(p, Has.None.Contains("unknown storyline 'cdos'"));
        }

        [Test]
        public void Price_text_is_whole_cents_in_dollars_and_null_when_free()
        {
            Assert.That(Full().PriceText, Is.EqualTo("$4.99"));
            Assert.That(Prologue().PriceText, Is.Null);
            var a = Full(); a.PriceUsd = 4.995m;
            Assert.That(Problems(Prologue(), a), Has.Some.Contains("whole cents"));
        }
    }
}
