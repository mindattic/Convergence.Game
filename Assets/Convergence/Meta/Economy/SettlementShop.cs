using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Meta
{
    /// <summary>
    /// GG-T2682 (§34.5.5): a settlement's own vendors. Camped at a settlement, the hub lists them beside the caravan's
    /// vendors; each sells its <see cref="SettlementVendorDef.Inventory"/>, items found only there (never on the Merchant's
    /// shelf, <see cref="SettlementValidator"/>). They stay at the settlement when the caravan leaves; what the party bought
    /// is in the bag and stays. Buy only: selling is the Merchant's (§25.1).
    /// </summary>
    public static class SettlementShop
    {
        /// <summary>The settlement the party is camped at in <paramref name="region"/> (<see cref="Checkpoints.SettlementHere"/>),
        /// with its settlements.json record, else null.</summary>
        public static SettlementDef Here(ContentDb c, SaveData s, ThemeDef region)
        {
            var entry = Checkpoints.SettlementHere(c, s, region);
            return entry?.Id != null && c.Settlements.TryGetValue(entry.Id, out var town) ? town : null;
        }

        /// <summary>The vendors of the settlement the party is camped at (empty anywhere else: they never travel with the caravan).</summary>
        public static List<SettlementVendorDef> VendorsHere(ContentDb c, SaveData s, ThemeDef region) =>
            Here(c, s, region)?.Vendors.Where(v => v != null && !string.IsNullOrEmpty(v.Id)).ToList() ?? new List<SettlementVendorDef>();

        /// <summary>What <paramref name="vendor"/> sells: its inventory's priced items, in the Buy list's order.</summary>
        public static List<ItemDef> Stock(ContentDb c, SettlementVendorDef vendor) =>
            vendor == null ? new List<ItemDef>() :
            vendor.Inventory.Select(c.TryItem).Where(i => i != null && i.BaseCost > 0).Distinct()
                .OrderBy(Shop.SectionOf).ThenBy(i => i.BaseCost).ThenBy(i => i.Name).ToList();

        /// <summary>Whether <paramref name="vendor"/> sells <paramref name="item"/>.</summary>
        public static bool Sells(ContentDb c, SettlementVendorDef vendor, ItemDef item) =>
            item != null && Stock(c, vendor).Contains(item);

        /// <summary>The settlement whose vendors sell <paramref name="itemId"/>, else null (the only place it is found).</summary>
        public static SettlementDef SoldIn(ContentDb c, string itemId)
        {
            var item = c.TryItem(itemId);
            return item == null ? null : c.Settlements.Values.FirstOrDefault(t => t != null && t.Vendors.Any(v => Sells(c, v, item)));
        }

        /// <summary>Buys the cart from <paramref name="vendor"/>: every line must be on its shelf and fit the bag
        /// (<see cref="Shop.MaxBuy"/>), and the party must afford the whole cart at <see cref="ItemDef.BaseCost"/>.</summary>
        public static Result Buy(ContentDb c, SaveData s, SettlementVendorDef vendor, Dictionary<string, int> cart)
        {
            if (vendor == null || cart == null) return Result.Fail("No one here sells that");
            var lines = new Dictionary<ItemDef, int>();
            foreach (var kv in cart)
            {
                var i = c.TryItem(kv.Key);
                if (i == null || kv.Value < 0 || (kv.Value > 0 && !Sells(c, vendor, i))) return Result.Fail("No one here sells that");
                lines.TryGetValue(i, out var q);
                lines[i] = q + kv.Value;
            }
            int total = lines.Sum(kv => kv.Value * kv.Key.BaseCost);
            if (total <= 0) return Result.Fail("Nothing to buy");
            if (total > s.Gold) return Result.Fail("Not enough gold");
            foreach (var kv in lines)
                if (kv.Value > Shop.MaxBuy(s, kv.Key)) return Result.Fail($"Can't carry more {kv.Key.Name}");
            s.Gold -= total;
            foreach (var kv in lines) s.AddItem(kv.Key.Id, kv.Value);
            return Result.Success($"Bought for {total}g");
        }

        /// <summary>The vendor's shown name: its Name when it is already words, else its Role made readable (the Prose
        /// key's text is not joined yet).</summary>
        public static string Name(SettlementVendorDef vendor)
        {
            if (vendor == null) return "Vendor";
            if (!string.IsNullOrEmpty(vendor.Title)) return vendor.Title; // GG-T2730: its Prose name
            if (!string.IsNullOrEmpty(vendor.Name) && !vendor.Name.StartsWith(SettlementDef.KeyPrefix, StringComparison.Ordinal)) return vendor.Name;
            string t = (vendor.Role ?? vendor.Id ?? "").Replace('-', ' ').Replace('_', ' ').Trim();
            return t.Length == 0 ? "Vendor" : char.ToUpperInvariant(t[0]) + t.Substring(1);
        }

        /// <summary>The vendor menu (<see cref="VendorMenu"/>): Buy and Exit; a settlement vendor buys nothing back and has no Talk topic.</summary>
        public static VendorMenuSpec Menu(SettlementVendorDef vendor) => new VendorMenuSpec
        {
            Name = Name(vendor),
            BuyCaption = "Wares made here, found nowhere else on the road.",
            ExitCaption = "Back to the settlement.",
        };
    }
}
