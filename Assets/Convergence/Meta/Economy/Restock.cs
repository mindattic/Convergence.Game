using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Meta
{
    /// <summary>
    /// GG-T2681 (§34.5.4): regional restocks. Reaching a settlement (<see cref="Checkpoints.Rest"/> at a Settlement entry)
    /// brings its <see cref="SettlementDef.Restock"/> materials into the caravan vendor of each crafting station (ore for the
    /// Blacksmith, reagents for the Alchemist, the Enchantress's own), held on the save (<see cref="SaveData.Restocked"/>) so
    /// the stock stays after the caravan leaves. A vendor's restocked shelf sells at <see cref="ItemDef.BaseCost"/>.
    /// </summary>
    public static class Restock
    {
        /// <summary>The caravan vendor a station's restock goes to.</summary>
        public static string VendorName(ContentDb c, CraftStation station)
        {
            switch (station)
            {
                case CraftStation.Forge: return c.Ui("restock/vendor/blacksmith");
                case CraftStation.Alchemy: return c.Ui("restock/vendor/alchemist");
                default: return c.Ui("restock/vendor/enchantress");
            }
        }

        /// <summary>The materials <paramref name="town"/> brings, per station: listed, known crafting materials only.</summary>
        public static List<(CraftStation Station, ItemDef Item)> From(ContentDb c, SettlementDef town)
        {
            var list = new List<(CraftStation, ItemDef)>();
            if (c == null || town?.Restock == null) return list;
            foreach (var kv in town.Restock.OrderBy(kv => kv.Key))
                foreach (var id in kv.Value ?? new List<string>())
                    if (c.TryItem(id) is ItemDef it && it.Type == ItemType.CraftingMaterial && !list.Contains((kv.Key, it))) list.Add((kv.Key, it));
            return list;
        }

        /// <summary>A visit to settlement <paramref name="settlementId"/>: its restock joins the save's vendors. Returns what
        /// is new (empty when the town brings nothing the caravan doesn't already stock).</summary>
        public static List<(CraftStation Station, ItemDef Item)> Visit(ContentDb c, SaveData s, string settlementId)
        {
            var added = new List<(CraftStation, ItemDef)>();
            if (c == null || s == null || settlementId == null || !c.Settlements.TryGetValue(settlementId, out var town) || town == null) return added;
            s.Restocked ??= new Dictionary<CraftStation, HashSet<string>>();
            s.RestockedFrom ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            s.RestockedFrom.Add(town.Id);
            foreach (var (station, item) in From(c, town))
            {
                if (!s.Restocked.TryGetValue(station, out var set) || set == null) s.Restocked[station] = set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (set.Add(item.Id)) added.Add((station, item));
            }
            return added;
        }

        /// <summary>Whether <paramref name="station"/>'s vendor holds restocked <paramref name="itemId"/>.</summary>
        public static bool Has(SaveData s, CraftStation station, string itemId) =>
            itemId != null && s?.Restocked != null && s.Restocked.TryGetValue(station, out var set) && set != null
            && set.Contains(itemId, StringComparer.OrdinalIgnoreCase);

        /// <summary>What <paramref name="station"/>'s vendor has had restocked, priced, in the Buy list's order.</summary>
        public static List<ItemDef> Stock(ContentDb c, SaveData s, CraftStation station) =>
            c == null || s?.Restocked == null || !s.Restocked.TryGetValue(station, out var set) || set == null ? new List<ItemDef>() :
            set.Select(c.TryItem).Where(i => i != null && i.BaseCost > 0).Distinct().OrderBy(i => i.BaseCost).ThenBy(i => i.Name).ToList();

        /// <summary>Buys the cart from <paramref name="station"/>'s restocked shelf at <see cref="ItemDef.BaseCost"/>.</summary>
        public static Result Buy(ContentDb c, SaveData s, CraftStation station, Dictionary<string, int> cart)
        {
            if (c == null || s == null || cart == null) return Result.Fail(c.Ui("result/nothing-to-buy"));
            var stock = Stock(c, s, station);
            string none = c.Ui("restock/none", ("vendor", VendorName(c, station)));
            return Shop.BuyLines(c, s, cart, none, i => stock.Contains(i) ? null : none, vendor: "caravan:" + station.ToString().ToLowerInvariant());
        }

        /// <summary>GG-T2965: the station vendor's Buy row caption (<see cref="VendorMenuSpec.BuyCaption"/>), or null while
        /// nothing has been restocked at <paramref name="station"/>: no Buy row then.</summary>
        public static string BuyCaption(ContentDb c, SaveData s, CraftStation station) =>
            Stock(c, s, station).Count == 0 ? null : c.Ui("restock/caption");

        /// <summary>GG-T2965: what <paramref name="town"/> restocks, grouped per vendor in station order, for the camped hub.</summary>
        public static List<(CraftStation Station, List<ItemDef> Items)> FromByVendor(ContentDb c, SettlementDef town) =>
            From(c, town).GroupBy(a => a.Station).OrderBy(g => g.Key).Select(g => (g.Key, g.Select(a => a.Item).ToList())).ToList();

        /// <summary>"Restocked: Iron Ore for the Blacksmith; Moonpetal for the Alchemist", or null when nothing arrived.</summary>
        public static string ArrivedLine(ContentDb c, List<(CraftStation Station, ItemDef Item)> arrived)
        {
            if (arrived == null || arrived.Count == 0) return null;
            var parts = arrived.GroupBy(a => a.Station).OrderBy(g => g.Key)
                .Select(g => c.Ui("restock/for-vendor", ("items", string.Join(", ", g.Select(a => a.Item.Name ?? a.Item.Id))), ("vendor", VendorName(c, g.Key))));
            return c.Ui("restock/arrived", ("parts", string.Join("; ", parts)));
        }
    }
}
