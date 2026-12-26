using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>The Merchant's Buy or Sell list, opened from his vendor menu (<see cref="MerchantPage"/>, GG-T2223); GG-T2682: or a
    /// settlement vendor's Buy list (<see cref="SettlementVendorPage"/>), its own shelf only; GG-T2965: or a crafting station's
    /// restocked shelf (<see cref="Restock.Stock"/>), opened from the Blacksmith/Alchemist/Enchantress Buy row.</summary>
    public sealed class ShopScreen : HubPage
    {
        /// <summary>The Bargain shelf's place in <see cref="buyCategory"/>: the first of Buy's sections (§3.1).</summary>
        private const int BargainShelf = -2;
        private readonly bool selling;
        private string bargainSelected;
        private int buyCategory = -1;
        private readonly Dictionary<string, int> buyCart = new Dictionary<string, int>();
        private readonly Dictionary<string, int> sellCart = new Dictionary<string, int>();
        private ScrollView cartScroll;
        private float keepScroll;

        /// <summary>GG-T2682: the settlement vendor whose shelf this is, or null: the Merchant's.</summary>
        private readonly SettlementVendorDef vendor;

        public ShopScreen(bool selling = false) { this.selling = selling; }
        public ShopScreen(SettlementVendorDef vendor) { this.vendor = vendor; }
        /// <summary>GG-T2965: <paramref name="station"/>'s restocked shelf (<see cref="Restock.Stock"/>), bought via <see cref="Restock.Buy"/>.</summary>
        public ShopScreen(CraftStation station) { restock = station; }

        /// <summary>GG-T2965: the crafting station whose restocked shelf this is, or null.</summary>
        private readonly CraftStation? restock;
        /// <summary>A single shelf of its own (a settlement vendor's or a station's restock): no Merchant tabs or tiers.</summary>
        private bool OwnShelf => vendor != null || restock != null;

        public override string Id => restock != null ? "shop-restock" : vendor != null ? "shop-settlement" : selling ? "shop-sell" : "shop";
        protected override string Title => selling ? UiText.Get("vendor/row/sell") : UiText.Get("vendor/row/buy");

        protected override void BuildBody(VisualElement body)
        {
            // GG-T538 (§25.0.10): the shelf grows with progress; a fresh Merchant shows the first stock tier only.
            var items = selling ? Shop.Sellable(C, S) : restock is CraftStation st ? Restock.Stock(C, S, st)
                : vendor != null ? SettlementShop.Stock(C, vendor) : Shop.Stock(C, S).Where(i => Features.Offers(i.Id)).ToList();
            if (!selling && !OwnShelf)
            {
                // GG-T1161 (§25.1): one category at a time (about 110 rows in one list was a wall); the first non-empty one
                // opens. GG-T2223: the Bargain shelf is the first section, ahead of the stock.
                var cats = items.Select(Shop.SectionOf).Distinct().OrderBy(c => c).ToList();
                // Until the Merchant lesson is done the list opens on the Healing Potion's section: its ring waits on that
                // row's +, and on another tab it found nothing and gave up.
                if (buyCategory == -1 && CampTips.Pending(S, "shop") != null && items.FirstOrDefault(i => i.Id == CampCoach.PotionId) is ItemDef potion)
                    buyCategory = Shop.SectionOf(potion);
                if (buyCategory != BargainShelf && !cats.Contains(buyCategory)) buyCategory = cats.Count > 0 ? cats[0] : BargainShelf;
                var names = new[] { UiText.Get("shop/bargain") }.Concat(cats.Select(c => Shop.Sections[c])).ToArray();
                Ui.Tabs(names, buyCategory == BargainShelf ? 0 : cats.IndexOf(buyCategory) + 1, i =>
                {
                    buyCategory = i == 0 ? BargainShelf : cats[i - 1];
                    bargainSelected = null;
                    keepScroll = 0f;
                    Refresh();
                }, body);
                if (buyCategory == BargainShelf) { BuildBargain(body); return; }
                items = items.Where(i => Shop.SectionOf(i) == buyCategory).ToList();
            }
            var list = Ui.ListPanel(body, null, out cartScroll);
            // A −/+ tap rebuilds the page: keep the list where the player had scrolled it, not back at the top.
            float restore = keepScroll; keepScroll = 0f;
            var sv = cartScroll;
            if (restore > 0f) sv.RegisterCallback<GeometryChangedEvent>(_ => { if (restore > 0f) { sv.scrollOffset = new Vector2(0f, restore); restore = 0f; } });
            var cart = selling ? sellCart : buyCart;
            if (!selling && !OwnShelf && Shop.NextStock(C, S) is var next && next.tier > 0)
            {
                // The next stock tier, signposted at the head of the list: "More stock after The Lantern Road III · +14 items".
                string when = VendorTiers.OpensHint(C, next.tier);
                var more = Ui.MenuRow($"More stock {when}", $"+{next.count} items", () => { App.Toast(UiText.Get("shop/restocks", ("when", when))); }, list, null, false);
                more.KindIcon(RowKind.Locked); // GG-T750 (§26.7): stock not open yet
                more.name = "shop-next";
            }
            if (items.Count == 0) Ui.Empty(selling ? UiText.Get("shop/nothing-to-sell") : UiText.Get("shop/sold-out"), list);
            var detail = Ui.DetailPanel(body);
            ItemUi.Detail(detail, null);
            int section = -1;
            foreach (var it in items)
            {
                var item = it;
                if (!selling && Shop.SectionOf(item) != section)
                {
                    section = Shop.SectionOf(item);
                    Ui.Section(Shop.Sections[section], list).name = "shop-section-" + Shop.Sections[section].ToLowerInvariant();
                }
                cart.TryGetValue(item.Id, out var q);
                int price = selling ? Shop.SellValue(S, item, 1) : item.BaseCost;
                int max = selling ? S.Count(item.Id) : Shop.MaxBuy(S, item);
                // The value is the price, with "own 2" in small type under it once you have some (GG-T454). GG-T515: one
                // line "250 G · own 15" was wide enough, beside the −/0/+ counter, to squeeze names onto three hyphenated
                // lines ("Bram- blehide Grips") and clip its own count; stacked, the value column is only as wide as the price.
                int own = S.Count(item.Id);
                var row = ItemUi.Row(item, Ui.Gold(price), () => ItemUi.Detail(detail, item, C), list);
                if (own > 0)
                {
                    var v = row.Q<Label>("value");
                    var stack = Ui.El("col", row);
                    stack.name = "shop-value";
                    stack.style.flexShrink = 0f;
                    stack.style.alignItems = Align.FlexEnd;
                    stack.style.justifyContent = Justify.Center;
                    row.Insert(row.IndexOf(v), stack);
                    stack.Add(v);
                    var ownLabel = Ui.Caption(item.IsStack ? ItemUi.Owned(item, S) : UiText.Get("shop/own", ("n", own)), stack, "dim");
                    ownLabel.name = "shop-own";
                    ownLabel.style.whiteSpace = WhiteSpace.NoWrap;
                }
                Ui.Stepper(row, q.ToString(), () => { Step(cart, item.Id, -1, max); }, () => { Step(cart, item.Id, +1, max); }, out var minus, out var plus);
                plus.name = "cart-plus-" + item.Id;
                Ui.SetEnabled(minus, q > 0);
                Ui.SetEnabled(plus, q < max);
                // GG-T520: under a gear row, which party heroes can equip it and whom it upgrades.
                if (!selling && Shop.GearFitLine(C, S, item, out bool upgrade) is string fit)
                    Ui.Note(fit, list, upgrade ? "good" : "dim").name = "shop-fit-" + item.Id;
            }
            var fr = Ui.Footer(body, "shop-footer");
            int total = Shop.CartTotal(C, cart, selling, S);
            Ui.Heading(selling ? UiText.Get("shop/receive", ("gold", Ui.Gold(total))) : UiText.Get("shop/pay", ("gold", Ui.Gold(total))), fr, "grow " + (!selling && total > S.Gold ? "bad" : "gold"));
            var commit = RowIcon.IconButton(selling ? UiText.Get("vendor/row/sell") : UiText.Get("vendor/row/buy"), RowKind.Confirm, () =>
            {
                var r = selling ? Shop.Sell(C, S, cart) : restock is CraftStation rs ? Restock.Buy(C, S, rs, cart)
                    : vendor != null ? SettlementShop.Buy(C, S, vendor, cart) : Shop.Buy(C, S, cart);
                if (r.Ok) cart.Clear();
                Done(r);
            }, "btn--primary", fr);
            commit.name = "shop-commit";
            int pieces = cart.Values.Sum();
            string what = cart.Count == 1 ? $"{C.TryItem(cart.Keys.First())?.Name ?? UiText.Get("shop/item")}{(pieces > 1 ? $" ×{pieces}" : "")}" : UiText.Get("shop/items", ("n", pieces));
            Ui.Commit(commit, () => selling ? UiText.Get("shop/sell-commit", ("what", what), ("gold", Ui.Gold(total))) : UiText.Get("vendor/spend", ("gold", Ui.Gold(total)), ("what", what))); // GG-T2764
            Ui.SetEnabled(commit, total > 0 && (selling || total <= S.Gold));
        }

        private void Step(Dictionary<string, int> cart, string id, int d, int max)
        {
            cart.TryGetValue(id, out var q);
            q = Mathf.Clamp(q + d, 0, max);
            if (q == 0) cart.Remove(id); else cart[id] = q;
            keepScroll = cartScroll != null ? cartScroll.scrollOffset.y : 0f;
            Refresh();
        }

        // ── "Used / Bargain" shelf, Buy's first section: rotating worn weapons/armor at a discount (US-246) ──

        private void BuildBargain(VisualElement body)
        {
            var list = Ui.ListPanel(body);
            var detail = Ui.DetailPanel(body);
            var offers = Bargains.Shelf(C, S);
            if (offers.Count == 0) Ui.Empty(UiText.Get("shop/bare"), list);
            foreach (var o in offers)
            {
                var offer = o;
                var row = ItemUi.Row(offer.Item, offer.Sold ? UiText.Get("shop/sold") : Ui.Gold(offer.Price), () => { bargainSelected = offer.Item.Id; Refresh(); }, list);
                if (bargainSelected == offer.Item.Id) Ui.Select(row);
            }
            var sel = offers.FirstOrDefault(o => o.Item.Id == bargainSelected);
            if (sel != null) ShowBargain(detail, sel);
            else Ui.Empty(UiText.Get("shop/pick-piece"), detail);
        }

        private void ShowBargain(VisualElement w, BargainOffer offer)
        {
            ItemUi.Detail(w, offer.Item, C);
            Ui.TapTip(Ui.Caption(UiText.Get("shop/durability", ("n", offer.Durability), ("max", offer.Item.Durability)), w, "dim"), "durability"); // GG-T2786
            Ui.TapTip(Ui.Gauge((float)offer.Durability / offer.Item.Durability, w, 320), "durability");
            Ui.Para(UiText.Get("shop/used-warn"), w, "warn");
            bool owned = S.Count(offer.Item.Id) >= offer.Item.MaxStack;
            var btn = RowIcon.IconButton(offer.Sold ? UiText.Get("shop/sold") : owned ? UiText.Get("shop/owned") : UiText.Get("shop/buy-for", ("gold", Ui.Gold(offer.Price))), RowKind.Confirm, () =>
            {
                bargainSelected = null;
                Done(Bargains.Buy(C, S, offer.Item.Id));
            }, "btn--primary", Ui.Actions(w));
            Ui.Commit(btn, () => UiText.Get("vendor/spend", ("gold", Ui.Gold(offer.Price)), ("what", offer.Item.Name))); // GG-T2764
            Ui.SetEnabled(btn, !offer.Sold && !owned && S.Gold >= offer.Price);
        }
    }
}
