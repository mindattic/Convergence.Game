using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>How a store sells a product: a consumable can be bought again and again, a non-consumable is owned once
    /// and restores on a new device.</summary>
    public enum ProductType
    {
        Consumable,
        NonConsumable,
    }

    /// <summary>One real-money product (GG-T1447): its store id, type, what it grants and how many times one account may
    /// buy it. Prices are in US cents at the list price; the store shows its own localized price.</summary>
    public sealed class StoreProduct
    {
        public string Id;
        public string Name;
        public ProductType Type;
        /// <summary>Price in US cents.</summary>
        public int Cents;
        /// <summary>Shards (Diamonds) paid into the account wallet.</summary>
        public int Shards;
        /// <summary>Summon Tickets paid into the account wallet.</summary>
        public int Tickets;
        /// <summary>Cosmetic ids the account owns once it is granted.</summary>
        public string[] Cosmetics = Array.Empty<string>();
        /// <summary>How many times one account may buy it; 0 is no limit. A non-consumable is always 1.</summary>
        public int AccountLimit;

        public string Price => $"${Cents / 100}.{Cents % 100:00}";

        /// <summary>The flat-rate Shard pack as a catalogue product.</summary>
        public static StoreProduct Of(DiamondPack pack) => new StoreProduct
        {
            Id = pack.ProductId,
            Name = ShardText.Of(pack.Diamonds),
            Type = ProductType.Consumable,
            Cents = pack.Cents,
            Shards = pack.Diamonds,
        };
    }

    /// <summary>
    /// Every real-money product (GG-T1446/GG-T1447, docs/design/monetization): the Shard packs at the flat rate, the starter
    /// offer, the season pass and the cosmetic bundles. <see cref="AccountWallets.Grant"/> pays each transaction out from
    /// here exactly once. Offer, pass and cosmetic prices are placeholders until the owner sets them (GG-T1445). A product a
    /// real-money offer sells (the starter pack) takes its contents from that offer in offers.json (<see cref="UseOffers"/>,
    /// GG-T2580), so the Shop and the purchase never disagree.
    /// </summary>
    public static class StoreCatalog
    {
        public const string StarterPackId = "starter_pack";
        public const string SeasonPassS1Id = "season_pass_s1";

        public static readonly IReadOnlyList<StoreProduct> Products = DiamondStore.Packs.Select(StoreProduct.Of).Concat(new[]
        {
            new StoreProduct
            {
                Id = StarterPackId, Type = ProductType.Consumable, Cents = 299, AccountLimit = 1,
            },
            new StoreProduct
            {
                Id = SeasonPassS1Id, Type = ProductType.NonConsumable, Cents = 499, AccountLimit = 1,
            },
            new StoreProduct
            {
                Id = "cosmetic_frames_1", Type = ProductType.NonConsumable, Cents = 199, AccountLimit = 1,
                Cosmetics = new[] { "frame_ember", "frame_tidal", "frame_verdant" },
            },
            new StoreProduct
            {
                Id = "cosmetic_themes_1", Type = ProductType.NonConsumable, Cents = 299, AccountLimit = 1,
                Cosmetics = new[] { "theme_aurora", "theme_ironwood" },
            },
            new StoreProduct
            {
                Id = "cosmetic_backdrops_1", Type = ProductType.NonConsumable, Cents = 199, AccountLimit = 1,
                Cosmetics = new[] { "backdrop_dusk", "backdrop_starfield" },
            },
        }).ToArray();

        /// <summary>GG-T2580: pays every product a real-money offer in <paramref name="c"/> sells (Shard packs aside, which
        /// grant their pack) the offer's Shards, Tickets and cosmetics. Called once content loads, before any purchase is
        /// granted; <see cref="Offers.Validate"/> reports an offer naming no product. Names every product but the packs from
        /// its ui:store/product/* text.</summary>
        public static void UseOffers(ContentDb c)
        {
            if (c != null) foreach (var p in Products.Where(p => !DiamondStore.IsPack(p.Id))) p.Name = c.Ui("store/product/" + p.Id.Replace('_', '-'));
            foreach (var o in c?.OfferOrder.Where(Offers.ForMoney) ?? Enumerable.Empty<OfferDef>())
            {
                var p = Of(o.ProductId);
                if (p == null || DiamondStore.IsPack(p.Id)) continue;
                p.Shards = Math.Max(0, o.Shards);
                p.Tickets = Math.Max(0, o.Tickets);
                p.Cosmetics = (o.Cosmetics ?? new List<string>()).Where(x => !string.IsNullOrEmpty(x)).ToArray();
            }
        }

        public static StoreProduct Of(string productId) =>
            string.IsNullOrEmpty(productId) ? null : Products.FirstOrDefault(p => p.Id == productId);

        /// <summary>The products 1.0 sells for real money (GG-T1445, GG-T2447): the Shard packs and every product a real-money
        /// offer in offers.json names, in catalogue order. The season pass and the cosmetic bundles stay in the catalogue
        /// but are never registered with a store or offered for money.</summary>
        public static List<StoreProduct> OnSale(ContentDb c)
        {
            var offered = new HashSet<string>(c?.OfferOrder.Where(Offers.ForMoney).Select(o => o.ProductId) ?? Enumerable.Empty<string>());
            return Products.Where(p => DiamondStore.IsPack(p.Id) || offered.Contains(p.Id)).ToList();
        }

        public static bool Sells(ContentDb c, string productId) => OnSale(c).Any(p => p.Id == productId);

        /// <summary>How many of <paramref name="p"/> this wallet bought, refunds excluded.</summary>
        public static int Bought(AccountWallet w, StoreProduct p) =>
            p == null ? 0 : w?.Granted?.Values.Count(r => r != null && !r.Refunded && r.ProductId == p.Id) ?? 0;

        /// <summary>How many more of <paramref name="p"/> this wallet may buy (<see cref="int.MaxValue"/> with no limit).</summary>
        public static int Remaining(AccountWallet w, StoreProduct p)
        {
            if (p == null) return 0;
            int limit = p.Type == ProductType.NonConsumable ? 1 : p.AccountLimit;
            if (limit <= 0) return int.MaxValue;
            if (p.Type == ProductType.NonConsumable && Owns(w, p.Id)) return 0;
            return Math.Max(0, limit - Bought(w, p));
        }

        public static bool CanBuy(AccountWallet w, StoreProduct p) => Remaining(w, p) > 0;

        /// <summary>Whether this wallet owns the non-consumable <paramref name="productId"/>.</summary>
        public static bool Owns(AccountWallet w, string productId) =>
            w?.Owned != null && !string.IsNullOrEmpty(productId) && w.Owned.Contains(productId);

        /// <summary>Whether this wallet owns the cosmetic <paramref name="cosmeticId"/>.</summary>
        public static bool OwnsCosmetic(AccountWallet w, string cosmeticId) =>
            w?.Cosmetics != null && !string.IsNullOrEmpty(cosmeticId) && w.Cosmetics.Contains(cosmeticId);
    }
}
