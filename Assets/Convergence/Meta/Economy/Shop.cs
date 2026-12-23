using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Meta
{
    // ─────────────────────────────────────────────────────────────────────────────
    // Merchant (§25.1)
    // ─────────────────────────────────────────────────────────────────────────────

    public static class Shop
    {
        /// <summary>Everything the Merchant ever sells, every stock tier (the catalogue the content checks read).</summary>
        public static List<ItemDef> Stock(ContentDb c) =>
            c.Items.Values.Where(i => i.SoldByVendor && i.BaseCost > 0 && !i.IsRetiredGear).OrderBy(i => i.Type).ThenBy(i => i.BaseCost).ThenBy(i => i.Name).ToList();

        /// <summary>GG-T538: this save's shelf, the stock tiers its progress has opened plus anything it bought before
        /// (<see cref="VendorTiers.OnShelf"/>).</summary>
        public static List<ItemDef> Stock(ContentDb c, SaveData s) => Stock(c).Where(i => VendorTiers.OnShelf(c, s, i)).ToList();

        /// <summary>GG-T538: the next stock tier this save hasn't opened, and how many items it brings (0 when every tier is open).</summary>
        public static (int tier, int count) NextStock(ContentDb c, SaveData s)
        {
            int now = VendorTiers.ProgressTier(c, s);
            for (int t = now + 1; t <= VendorTiers.Count; t++)
            {
                int n = Stock(c).Count(i => VendorTiers.ShopTier(i) == t && !VendorTiers.OnShelf(c, s, i));
                if (n > 0) return (t, n);
            }
            return (0, 0);
        }

        /// <summary>What the Merchant pays for one: <see cref="ItemDef.EffectiveSellValue"/> (half the base cost unless the item
        /// sets its own; an explicit SellValue of 0, e.g. Diamonds, means it can't be sold).</summary>
        public static int SellPrice(ItemDef i) => i == null ? 0 : Math.Max(0, i.EffectiveSellValue);

        /// <summary>The Merchant takes it: it has a price, isn't a quest item, and isn't marked unsellable (SellValue 0).</summary>
        public static bool CanSell(ItemDef i) => i != null && i.BaseCost > 0 && i.Type != ItemType.QuestItem && SellPrice(i) > 0;

        public static List<ItemDef> Sellable(ContentDb c, SaveData s) =>
            s.Inventory.Where(kv => kv.Value > 0).Select(kv => c.TryItem(kv.Key)).Where(CanSell)
                .OrderBy(i => i.Type).ThenBy(i => i.Name).ToList();

        public static int MaxBuy(SaveData s, ItemDef i) => Math.Max(0, i.MaxStack - s.Count(i.Id));

        /// <summary>GG-T2570: what a worn copy (§24.5) with <paramref name="durability"/> left fetches: its share of
        /// <see cref="SellPrice"/>, at least 1. A factory-fresh copy, gear without durability, or retired gear (GG-T3632), fetches the full price.</summary>
        public static int WornSellPrice(ItemDef i, int durability)
        {
            int unit = SellPrice(i);
            if (unit <= 0 || i.Durability <= 0 || durability >= i.Durability || i.IsRetiredGear) return unit;
            return Math.Max(1, (int)((long)unit * Math.Max(0, durability) / i.Durability));
        }

        /// <summary>GG-T2570: the gold <paramref name="n"/> bag copies of <paramref name="i"/> fetch. The bag keeps its least-worn
        /// copies (<see cref="SaveData.AddItem"/>), so fresh copies leave first, then the most-worn, each at <see cref="WornSellPrice"/>.
        /// A stack item sells its most-spent stacks first, each at <see cref="ItemStacks.SellPrice"/>.</summary>
        public static int SellValue(SaveData s, ItemDef i, int n)
        {
            if (i == null || n <= 0) return 0;
            if (s != null && i.IsStack) return ItemStacks.SellValue(s, i, n); // GG-T3656: each stack at its uses-left share
            int unit = SellPrice(i);
            if (s == null || i.Durability <= 0 || i.IsRetiredGear || !s.Worn.TryGetValue(i.Id, out var worn) || worn.Count == 0) return n * unit;
            int wornLeaving = Math.Min(n, Math.Max(0, worn.Count - (s.Count(i.Id) - n)));
            var leaving = worn.OrderBy(w => w.Enchant != null).ThenBy(w => w.Durability).Take(wornLeaving);
            return (n - wornLeaving) * unit + leaving.Sum(w => WornSellPrice(i, w.Durability));
        }

        /// <summary>GG-T2570: a cart keyed by each item's own id, so "potion" and "Potion" (one item, <see cref="ContentDb.TryItem"/>)
        /// count together; null when a key names no item or a quantity is negative.</summary>
        private static Dictionary<ItemDef, int> Lines(ContentDb c, Dictionary<string, int> cart)
        {
            var lines = new Dictionary<ItemDef, int>();
            foreach (var kv in cart)
            {
                var i = c.TryItem(kv.Key);
                if (i == null || kv.Value < 0) return null;
                lines.TryGetValue(i, out var q);
                lines[i] = q + kv.Value;
            }
            return lines;
        }

        /// <summary>The cart's price: <see cref="ItemDef.BaseCost"/> each to buy, <see cref="SellValue"/> to sell (worn copies at their
        /// durability share, GG-T2570).</summary>
        public static int CartTotal(ContentDb c, Dictionary<string, int> cart, bool selling, SaveData s = null) =>
            Lines(c, cart)?.Sum(kv => selling ? SellValue(s, kv.Key, kv.Value) : kv.Value * kv.Key.BaseCost) ?? 0;

        public static Result Buy(ContentDb c, SaveData s, Dictionary<string, int> cart) =>
            BuyLines(c, s, cart, "The Merchant doesn't sell that",
                i => VendorTiers.OnShelf(c, s, i) ? null : $"{i.Name} isn't in stock yet ({VendorTiers.OpensHint(c, VendorTiers.ShopTier(i))})",
                i => s.ShopBought?.Add(i.Id), Merchant);

        /// <summary>GG-T3087: the Merchant's vendor id on the balance <c>shop.purchase</c> (its gold is the <c>shop</c> sink).</summary>
        public const string Merchant = "merchant";

        /// <summary>Buys a cart at <see cref="ItemDef.BaseCost"/> each, for every vendor: <paramref name="unknown"/> when a key names
        /// no item or a quantity is negative; <paramref name="offShelf"/> gives the refusal for a line this vendor doesn't stock
        /// (null when it does); every line must fit the bag (<see cref="MaxBuy"/>). <paramref name="bought"/> sees each item bought.
        /// GG-T3087: <paramref name="vendor"/> names the vendor on the balance <c>gold.spent</c> and <c>shop.purchase</c>.</summary>
        internal static Result BuyLines(ContentDb c, SaveData s, Dictionary<string, int> cart, string unknown,
            Func<ItemDef, string> offShelf, Action<ItemDef> bought = null, string vendor = Merchant)
        {
            var lines = Lines(c, cart);
            if (lines == null) return Result.Fail(unknown);
            int total = CartTotal(c, cart, false);
            if (total <= 0) return Result.Fail(c.Ui("result/nothing-to-buy"));
            if (Purse.CanPay(c, s, total) is var gold && !gold.Ok) return gold;
            foreach (var kv in lines)
            {
                var i = kv.Key;
                string refusal = kv.Value > 0 ? offShelf(i) : null;
                if (refusal != null) return Result.Fail(refusal);
                if (kv.Value > MaxBuy(s, i)) return Result.Fail(c.Ui("result/cant-carry-more-of", ("name", i.Name)));
            }
            s.Gold -= total;
            foreach (var kv in lines) { s.AddItem(kv.Key.Id, kv.Value); if (kv.Value > 0) bought?.Invoke(kv.Key); }
            BalanceLog.GoldSpent(c, s, total, vendor == Merchant ? "shop" : "vendor", vendor);
            if (BalanceLog.Enabled)
                BalanceLog.ShopPurchase(c, s, vendor, lines.Where(kv => kv.Value > 0).Select(kv => (kv.Key.Id, kv.Value, kv.Key.BaseCost)), total);
            return Result.Success(c.Ui("result/bought-for", ("gold", total)));
        }

        public static Result Sell(ContentDb c, SaveData s, Dictionary<string, int> cart)
        {
            var lines = Lines(c, cart);
            if (lines == null) return Result.Fail(c.Ui("result/you-dont-have-that-many"));
            foreach (var kv in lines)
            {
                if (kv.Value > s.Count(kv.Key.Id)) return Result.Fail(c.Ui("result/you-dont-have-that-many"));
                if (kv.Value > 0 && !CanSell(kv.Key)) return Result.Fail(c.Ui("result/merchant-wont-buy", ("name", kv.Key.Name)));
            }
            int total = CartTotal(c, cart, true, s);
            if (total <= 0) return Result.Fail(c.Ui("result/nothing-to-sell"));
            foreach (var kv in lines) s.AddItem(kv.Key.Id, -kv.Value);
            s.Gold += total;
            BalanceLog.GoldEarned(c, s, total, "sell", string.Join(",", lines.Where(kv => kv.Value > 0).Select(kv => kv.Key.Id)));
            return Result.Success(c.Ui("result/sold-for", ("gold", total)));
        }

        // ── GG-T520: the Buy list in sections, each gear row naming who it fits and whom it upgrades ──

        /// <summary>The Buy list's sections, in the order they are listed (§25.1).</summary>
        public static readonly string[] Sections = { "Weapons", "Armor", "Jewelry", "Consumables", "Materials", "Other" };

        /// <summary>The index into <see cref="Sections"/> an item is listed under.</summary>
        public static int SectionOf(ItemDef i)
        {
            if (i == null) return Sections.Length - 1;
            switch (i.Type)
            {
                case ItemType.Equipment:
                    return i.Slot == EquipmentSlot.Weapon ? 0 : Array.IndexOf(BattleEngine.ArmorSlots, i.Slot) >= 0 ? 1 : 2;
                case ItemType.Consumable: return 3;
                case ItemType.CraftingMaterial: return 4;
                default: return 5;
            }
        }

        /// <summary>The slots a piece can go in: both of a ring's or an earring's pair, else its own slot.</summary>
        private static EquipmentSlot[] SlotsFor(ItemDef i) =>
            i.IsRing ? new[] { EquipmentSlot.Ring1, EquipmentSlot.Ring2 } :
            i.IsEarring ? new[] { EquipmentSlot.Earring1, EquipmentSlot.Earring2 } : new[] { i.Slot };

        /// <summary>Every party hero who can equip <paramref name="i"/> today (shape and proficiency, <see cref="Equipment.Fits(ContentDb, HeroSave, ItemDef, EquipmentSlot)"/>),
        /// in party order, and whether it is an upgrade for them: its gear score (<c>MetaHeuristics.Score</c>, the camp
        /// routine's and the Forge's measure) beats what they have in that slot, or in the weaker of a ring or earring pair
        /// (an empty slot scores 0). Empty for anything that isn't equipment.</summary>
        public static List<(HeroSave hero, bool upgrade)> GearFit(ContentDb c, SaveData s, ItemDef i)
        {
            var fits = new List<(HeroSave, bool)>();
            if (c == null || s == null || i == null || i.Type != ItemType.Equipment) return fits;
            float score = Convergence.Core.Bot.MetaHeuristics.Score(i);
            var slots = SlotsFor(i);
            foreach (var h in s.Party.Select(s.Hero))
            {
                if (h == null || !Equipment.Fits(c, h, i, slots[0])) continue;
                float worst = slots.Min(slot => Equipment.WornScore(c, h, slot));
                fits.Add((h, score > worst));
            }
            return fits;
        }

        /// <summary>The note under a gear row on the Buy list ("Upgrade for Warden · also fits Ranger"), or null for
        /// anything that isn't equipment; <paramref name="upgrade"/> is true when it beats some hero's current piece.</summary>
        public static string GearFitLine(ContentDb c, SaveData s, ItemDef i, out bool upgrade)
        {
            upgrade = false;
            if (i == null || i.Type != ItemType.Equipment) return null;
            var fits = GearFit(c, s, i);
            string Names(IEnumerable<(HeroSave hero, bool upgrade)> xs) => string.Join(", ", xs.Select(x => HeroNames.Short(c, s, x.hero.ClassId)));
            if (fits.Count == 0) return c.Ui("shop/fit/nobody");
            var ups = fits.Where(x => x.upgrade).ToList();
            var rest = fits.Where(x => !x.upgrade).ToList();
            upgrade = ups.Count > 0;
            if (upgrade) return rest.Count > 0 ? c.Ui("shop/fit/upgrade-also", ("heroes", Names(ups)), ("others", Names(rest))) : c.Ui("shop/fit/upgrade", ("heroes", Names(ups)));
            bool everyone = fits.Count == s.Party.Select(s.Hero).Count(h => h != null);
            return everyone && fits.Count > 1 ? c.Ui("shop/fit/everyone") : c.Ui("shop/fit/some", ("heroes", Names(fits)));
        }
    }
}
