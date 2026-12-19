using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Convergence.Core.Content
{
    /// <summary>
    /// GG-T3078: one product built from this codebase (products.json; docs/PRODUCTS.md section 1 decides every value). The
    /// App picks the running one (<c>Product.Current</c>) by the compiled CONVERGENCE_PROLOGUE define. The names here are
    /// store and build identity, not story text. GG-T3106: the title screen, credits, About, buy page and Windows title bar
    /// read <see cref="Series"/>, <see cref="Subtitle"/>, <see cref="Title"/> and <see cref="Credits"/> from here
    /// (through <c>GameApp.Series</c>/<c>Subtitle</c>/<c>Title</c>), so a sequel ships its names as data, not engine code.
    /// </summary>
    public sealed class ProductDef
    {
        /// <summary>Kebab-case data id (<see cref="ProductSheet.PrologueId"/>, <see cref="ProductSheet.FullGameId"/>); never shown.</summary>
        public string Id;
        /// <summary>Store, title, credits and About name ("Convergence: Prologue"); at most 30 characters (Play and App Store).</summary>
        public string Name;
        /// <summary>GG-T3106: the series name, the title screen's wordmark and the new-game prompt's ("Convergence").</summary>
        public string Series;
        /// <summary>GG-T3106: this entry's name under the series, the title screen's second line ("Fall of Somnolith").
        /// <see cref="Name"/> is always "Series: Subtitle".</summary>
        public string Subtitle;
        /// <summary>GG-T3106: the credits roll's display title, and the first line Credits.txt may open with; null =
        /// <see cref="Name"/>.</summary>
        public string CreditsTitle;
        /// <summary>Up-front price in US dollars; 0 = free.</summary>
        public decimal PriceUsd;
        /// <summary>Android package id; permanent once uploaded.</summary>
        public string AndroidPackage;
        /// <summary>iOS bundle id (the same as <see cref="AndroidPackage"/> for both products today).</summary>
        public string IosBundleId;
        /// <summary>Home-screen label (Android app_name, iOS CFBundleDisplayName); at most 12 characters, so no launcher cuts it.</summary>
        public string LauncherLabel;
        /// <summary>Unity productName: window title, CFBundleName and the Windows data folder, so no colon or other
        /// character Windows forbids in a folder name.</summary>
        public string ProductName;
        /// <summary>The storyline id this product plays (storylines/&lt;id&gt;.json).</summary>
        public string Storyline;
        /// <summary>The product this one's buy page sells (the Prologue sells Fall of Somnolith), or null.</summary>
        public string Sells;
        /// <summary>The buy page's store link per platform (<see cref="ProductSheet.Platforms"/>: Android, Ios, Steam), to
        /// <see cref="Sells"/>'s own store page. A platform not listed, or null, has no listing yet and the button hides.</summary>
        public Dictionary<string, string> StoreLinks = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>GG-T3055's per-product switch: Diamonds, IAP, season pass, offers and paywalls. False in both products
        /// (owner 2026-12-15, two products, no IAP); the code stays, never deleted.</summary>
        public bool Monetized;

        [System.Runtime.Serialization.OnDeserialized]
        private void IgnoreKeyCase(System.Runtime.Serialization.StreamingContext _) => StoreLinks = AttackTypeSheet.IgnoreCase(StoreLinks);

        public bool Free => PriceUsd <= 0m;

        /// <summary>GG-T3106: the shipping title (title screen, About, buy page, window title): <see cref="Name"/>.</summary>
        public string Title => Name;

        /// <summary>GG-T3106: the credits' title: <see cref="CreditsTitle"/>, else <see cref="Name"/>.</summary>
        public string Credits => string.IsNullOrWhiteSpace(CreditsTitle) ? Name : CreditsTitle;

        /// <summary>"$4.99"; null for a free product (the App words "free" through Prose, not here).</summary>
        public string PriceText => Free ? null : "$" + PriceUsd.ToString("0.00", CultureInfo.InvariantCulture);

        /// <summary>The store link for <paramref name="platform"/> (Android, Ios, Steam), or null where there is none.</summary>
        public string StoreLink(string platform) =>
            platform != null && StoreLinks != null && StoreLinks.TryGetValue(platform, out var url) && !string.IsNullOrWhiteSpace(url) ? url : null;
    }

    /// <summary>GG-T3078: products.json, the products this codebase builds (docs/PRODUCTS.md). Empty in a database built in
    /// memory (fixtures, tools), which then skips its checks.</summary>
    public sealed class ProductSheet
    {
        public const string PrologueId = "prologue";
        public const string FullGameId = "fall-of-somnolith";
        /// <summary>The store platforms a <see cref="ProductDef.StoreLinks"/> key may name.</summary>
        public static readonly string[] Platforms = { "Android", "Ios", "Steam" };
        /// <summary>Play and App Store's name limit.</summary>
        public const int MaxNameLength = 30;
        /// <summary>About what a home screen shows before it cuts the label.</summary>
        public const int MaxLauncherLabelLength = 12;

        public List<ProductDef> Products = new List<ProductDef>();

        public ProductDef Find(string id) =>
            id == null ? null : Products.FirstOrDefault(x => x != null && string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));

        public ProductDef Prologue => Find(PrologueId);
        public ProductDef FullGame => Find(FullGameId);

        private static readonly Regex KebabId = new Regex("^[a-z0-9]+(-[a-z0-9]+)*$");
        private static readonly Regex ReverseDns = new Regex("^[a-z][a-z0-9_]*(\\.[a-z][a-z0-9_]*)+$");
        // Apple 2.2 (docs/PRODUCTS.md section 3): the name never says demo, trial or lite.
        private static readonly Regex TrialWords = new Regex("\\b(demo|trial|lite)\\b", RegexOptions.IgnoreCase);
        private static readonly char[] FolderForbidden = { '<', '>', ':', '"', '/', '\\', '|', '?', '*' };

        public static void Validate(ContentDb db, List<string> p)
        {
            var s = db.Products;
            if (s == null || s.Products.Count == 0) return; // fixtures without the table
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var packages = new HashSet<string>(StringComparer.Ordinal);
            var bundles = new HashSet<string>(StringComparer.Ordinal);
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var x in s.Products)
            {
                if (x == null) { p.Add("products: a null product"); continue; }
                if (string.IsNullOrEmpty(x.Id)) { p.Add("products: a product with no Id"); continue; }
                string at = $"products {x.Id}";
                if (!ids.Add(x.Id)) p.Add($"products: duplicate id '{x.Id}'");
                if (!KebabId.IsMatch(x.Id)) p.Add($"{at}: id must be kebab-case");

                if (string.IsNullOrWhiteSpace(x.Name)) p.Add($"{at}: no Name");
                else
                {
                    if (x.Name.Length > MaxNameLength) p.Add($"{at}: Name '{x.Name}' is over the store's {MaxNameLength} characters");
                    if (TrialWords.IsMatch(x.Name)) p.Add($"{at}: Name '{x.Name}' must not say demo, trial or lite (Apple 2.2)");
                }
                // GG-T3106: the title screen shows Series over Subtitle, everything else shows Name; they must agree.
                if (string.IsNullOrWhiteSpace(x.Series)) p.Add($"{at}: no Series");
                if (string.IsNullOrWhiteSpace(x.Subtitle)) p.Add($"{at}: no Subtitle");
                else if (!string.IsNullOrWhiteSpace(x.Series) && x.Name != null && x.Name != x.Series + ": " + x.Subtitle)
                    p.Add($"{at}: Name '{x.Name}' is not Series: Subtitle ('{x.Series}: {x.Subtitle}')");

                if (x.PriceUsd < 0m) p.Add($"{at}: PriceUsd below 0");
                if (decimal.Round(x.PriceUsd, 2) != x.PriceUsd) p.Add($"{at}: PriceUsd must be whole cents");

                if (string.IsNullOrEmpty(x.AndroidPackage) || !ReverseDns.IsMatch(x.AndroidPackage))
                    p.Add($"{at}: AndroidPackage '{x.AndroidPackage}' is not a package id (com.company.app)");
                else if (!packages.Add(x.AndroidPackage)) p.Add($"{at}: AndroidPackage '{x.AndroidPackage}' is another product's");
                if (string.IsNullOrEmpty(x.IosBundleId) || !ReverseDns.IsMatch(x.IosBundleId))
                    p.Add($"{at}: IosBundleId '{x.IosBundleId}' is not a bundle id (com.company.app)");
                else if (!bundles.Add(x.IosBundleId)) p.Add($"{at}: IosBundleId '{x.IosBundleId}' is another product's");

                if (string.IsNullOrWhiteSpace(x.LauncherLabel)) p.Add($"{at}: no LauncherLabel");
                else if (x.LauncherLabel.Length > MaxLauncherLabelLength)
                    p.Add($"{at}: LauncherLabel '{x.LauncherLabel}' is over {MaxLauncherLabelLength} characters (launchers cut it)");

                if (string.IsNullOrWhiteSpace(x.ProductName)) p.Add($"{at}: no ProductName");
                else
                {
                    if (x.ProductName.IndexOfAny(FolderForbidden) >= 0 || x.ProductName != x.ProductName.Trim() || x.ProductName.EndsWith("."))
                        p.Add($"{at}: ProductName '{x.ProductName}' cannot name a Windows folder");
                    if (!folders.Add(x.ProductName)) p.Add($"{at}: ProductName '{x.ProductName}' is another product's (they would share a data folder)");
                }

                if (string.IsNullOrEmpty(x.Storyline)) p.Add($"{at}: no Storyline");
                else if (db.StorylineOrder.Count > 0 && db.TryStoryline(x.Storyline) == null) p.Add($"{at}: unknown storyline '{x.Storyline}'");

                foreach (var kv in x.StoreLinks ?? new Dictionary<string, string>())
                {
                    if (!Platforms.Contains(kv.Key, StringComparer.OrdinalIgnoreCase))
                        p.Add($"{at}: StoreLinks platform '{kv.Key}' is not one of {string.Join(", ", Platforms)}");
                    if (kv.Value != null && !kv.Value.StartsWith("https://", StringComparison.Ordinal))
                        p.Add($"{at}: StoreLinks {kv.Key} '{kv.Value}' must be an https store page");
                }
                if (x.Sells == null)
                {
                    if (x.StoreLinks != null && x.StoreLinks.Values.Any(v => v != null)) p.Add($"{at}: StoreLinks with nothing it Sells");
                }
                else if (string.Equals(x.Sells, x.Id, StringComparison.OrdinalIgnoreCase)) p.Add($"{at}: Sells itself");
            }
            foreach (var x in s.Products)
                if (x?.Sells != null && s.Find(x.Sells) == null) p.Add($"products {x.Id}: Sells unknown product '{x.Sells}'");
            if (s.Prologue == null) p.Add($"products: no '{PrologueId}' product (Product.Current's compiled choice)");
            if (s.FullGame == null) p.Add($"products: no '{FullGameId}' product (Product.Current's default)");
        }
    }
}
