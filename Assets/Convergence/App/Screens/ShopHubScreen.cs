using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// The Shop (GG-T1637): the Shard Store, the Offers, the Season Pass (GG-T1463) and the Cosmetics (the Wardrobe, GG-T1458) as tabs
    /// (the Offers and the Pass only while the product is monetized, GG-T3543). The Shard Store is hosted, not copied: one instance
    /// lives as long as the hub, so the exchange amount and the purchase status survive a tab switch. The Merchant left
    /// for his own vendor screen (<see cref="MerchantPage"/>, GG-T2223); this page is where the Shop goes until he joins.
    /// </summary>
    public sealed class ShopHubScreen : HubPage
    {
        private const int ShardsTab = 0, OffersTab = 1, PassTab = 2, CosmeticsTab = 3;

        /// <summary>GG-T3543: the tabs on show, in order. With the product's monetization switch off (Features.Monetized,
        /// GG-T3055) the Offers and the Season Pass have nothing to show, so only the Shard Store (the gold exchange) and the
        /// Cosmetics stay; the code behind the hidden tabs is kept, never deleted.</summary>
        private static int[] Visible => Features.Monetized ? new[] { ShardsTab, OffersTab, PassTab, CosmeticsTab } : new[] { ShardsTab, CosmeticsTab };

        private static string TabName(int t) => t == ShardsTab ? ShardText.Plural : t == OffersTab ? UiText.Get("shop/offers")
            : t == PassTab ? UiText.Get("shop/tab/pass") : UiText.Get("shop/tab/cosmetics");

        internal readonly DiamondStoreScreen Shards = new DiamondStoreScreen();
        private readonly SeasonPassScreen pass = new SeasonPassScreen();
        private readonly WardrobeScreen wardrobe = new WardrobeScreen();
        private int tab = ShardsTab;

        /// <summary>The Shop opened on its Shard Store tab: the Camp's currency strip goes here (GG-T1963).</summary>
        internal static ShopHubScreen OnShards() => new ShopHubScreen { tab = ShardsTab };

        public override string Id => "shop-hub";
        protected override string Title => UiText.Get("shop/title");
        protected override string Backdrop => "cityruins";
        protected override string TipStation => tab == ShardsTab ? Shards.Id : Id;
        protected override Action ShardsTap => tab == ShardsTab ? null : () => Pick(ShardsTab);

        protected override void BuildBody(VisualElement body)
        {
            var visible = Visible;
            if (Array.IndexOf(visible, tab) < 0) tab = ShardsTab; // a hidden tab is never the open one
            Ui.Tabs(visible.Select(TabName).ToArray(), Array.IndexOf(visible, tab), i => Pick(visible[i]), body);
            if (tab == ShardsTab) Shards.BuildAsTab(this, body);
            else if (tab == PassTab) pass.BuildAsTab(this, body);
            else if (tab == CosmeticsTab) wardrobe.BuildAsTab(this, body);
            else BuildOffers(body);
        }

        private void Pick(int i)
        {
            if (i == tab) return;
            tab = i;
            Refresh();
        }

        /// <summary>GG-T1638: one card per offer on show, with its contents, each price it has, the claims left and Buy.</summary>
        private void BuildOffers(VisualElement body)
        {
            var w = DiamondExchange.Wallet;
            var offers = Offers.AvailableIn(C, w, S, DateTime.UtcNow);
            if (offers.Count == 0)
            {
                var panel = Ui.Panel(body, UiText.Get("shop/offers"), false, "offers-panel");
                Ui.EmptyState(panel, RowKind.Diamond, EmptyLine(w), "offers-empty");
                return;
            }
            var store = DiamondStores.Current;
            bool busy = DiamondStores.InFlight != null;
            foreach (var offer in offers)
            {
                var o = offer;
                var card = Ui.Panel(body, o.Name, false, "offer-" + o.Id);
                ContentChips(o, card);
                var product = Offers.ForMoney(o) ? StoreCatalog.Of(o.ProductId) : null;
                if (product != null)
                    Ui.Field(UiText.Get("shop/price"), DiamondStores.InFlight == product.Id ? UiText.Get("store/processing") : store.PriceOf(product) ?? product.Price, card, null, "offer-price-" + o.Id);
                if (o.ShardPrice > 0)
                    Ui.Field(UiText.Get("shop/price"), ShardText.Of(o.ShardPrice), card, AccountWallets.CanSpend(w, o.ShardPrice) ? null : "bad", "offer-shard-price-" + o.Id);
                int left = Offers.Remaining(w, o);
                if (left != int.MaxValue) Ui.Field(UiText.Get("shop/left"), Ui.Count(left), card, "dim", "offer-left-" + o.Id);
                var act = Ui.Actions(card);
                var buy = RowIcon.IconButton(UiText.Get("common/buy"), RowKind.Diamond, () => BuyOffer(o), "btn--primary", act);
                buy.name = "offer-buy-" + o.Id;
                Ui.SetEnabled(buy, product != null ? store.Connected && !busy : AccountWallets.CanSpend(w, o.ShardPrice));
            }
        }

        /// <summary>What the offer holds, one currency chip per kind (Shards, Summon Tickets, cosmetics).</summary>
        private static void ContentChips(OfferDef o, VisualElement card)
        {
            var chips = Ui.Actions(card);
            chips.name = "offer-contents-" + o.Id;
            if (o.Shards > 0) Ui.TapTip(Ui.Chip(ShardText.Of(o.Shards), chips, RowKind.Diamond, tone: "gold"), "aetherite_shard", acts: false); // GG-T2769
            if (o.Tickets > 0) Ui.TapTip(Ui.Chip(TicketText.Of(o.Tickets), chips, RowKind.Summon), "summon_ticket", acts: false);
            int looks = o.Cosmetics?.Count ?? 0;
            if (looks > 0) Ui.TapTip(Ui.Chip(looks == 1 ? UiText.Get("shop/cosmetic") : UiText.Get("shop/cosmetics", ("n", looks)), chips, RowKind.Item), "cosmetic", acts: false); // GG-T2789
        }

        private static string Contents(OfferDef o)
        {
            var parts = new List<string>();
            if (o.Shards > 0) parts.Add(ShardText.Of(o.Shards));
            if (o.Tickets > 0) parts.Add(TicketText.Of(o.Tickets));
            int looks = o.Cosmetics?.Count ?? 0;
            if (looks > 0) parts.Add(looks == 1 ? UiText.Get("shop/cosmetic") : UiText.Get("shop/cosmetics", ("n", looks)));
            return string.Join(" · ", parts);
        }

        /// <summary>Why the tab is empty and when the next offer opens (the soonest one this save hasn't reached).</summary>
        private string EmptyLine(AccountWallet w)
        {
            var utc = DateTime.UtcNow;
            var next = C.OfferOrder
                .Where(o => o != null && (o.EndUtc == null || utc < o.EndUtc.Value) && Offers.Remaining(w, o) > 0
                    && S.HighestClearedStage + 1 < o.ShowsAfter)
                .OrderBy(o => o.ShowsAfter).FirstOrDefault();
            return next == null ? UiText.Get("shop/no-offers") : UiText.Get("shop/no-offers-yet", ("hint", CampUnlocks.MilestoneHint(C, next.ShowsAfter)));
        }

        private void BuyOffer(OfferDef o)
        {
            var w = DiamondExchange.Wallet;
            if (!Offers.ForMoney(o))
            {
                bool ok = Offers.BuyWithShards(o, w, S, DateTime.UtcNow);
                if (ok)
                {
                    DiamondExchange.WalletDirty = true;
                    App.PersistWallet();
                }
                App.Toast(ok ? UiText.Get("shop/got", ("name", o.Name), ("what", Contents(o))) : UiText.Get("shop/short", ("shards", ShardText.Plural), ("name", o.Name)), ok ? 2.2f : 3f);
                App.Audio.Sfx(ok ? "ui.diamond" : "ui.error");
                Refresh();
                return;
            }
            var store = DiamondStores.Current;
            var product = StoreCatalog.Of(o.ProductId);
            if (DiamondStores.InFlight != null || product == null) return;
            SpendGate.Buy(store, product, () => BuyOffer(o), () => Purchase(store, product), Answer);
        }

        /// <summary>The store counts the offer's claim when it grants the product (Offers.ClaimOnGrant), so a deferred or
        /// restored purchase counts too.</summary>
        private void Purchase(IDiamondStore store, StoreProduct product)
            => DiamondStores.Buy(store, product, Refresh, Answer);

        private void Answer(PurchaseResult r)
        {
            if (r == null) return;
            DiamondStores.Announce(r);
            if (r.Ok && DiamondExchange.WalletDirty) App.PersistWallet();
            if (App.Router.Current == this) Refresh();
        }

        /// <summary>The Shard Store's clock (store connection, prices, a stuck purchase) keeps running off its own tab.</summary>
        public override void Tick(float dt)
        {
            base.Tick(dt);
            Shards.Tick(dt);
        }
    }
}
