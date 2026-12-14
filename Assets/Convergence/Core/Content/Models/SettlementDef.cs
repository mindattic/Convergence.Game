using System;
using System.Collections.Generic;

namespace Convergence.Core.Content
{
    /// <summary>A settlement (§34.5, GG-T2678): a region list entry (<see cref="EntryKind.Settlement"/>) that is a natural
    /// camp with NPCs, quest givers, a crawl, an Inn, regional restocks and its own vendors. settlements.json. Player-facing
    /// words (<see cref="Name"/>, a vendor's Name) are Prose keys (docs/PROSE.md), never literal text; a settlement is a place
    /// of the wider world (§34.1.1), never named after the Somnolith or its shards.</summary>
    public sealed class SettlementDef
    {
        public string Id;
        /// <summary>The settlement's name: a Prose key, <see cref="NameKey"/>.</summary>
        public string Name;
        /// <summary>GG-T2730: the shown name, the "name" of <see cref="Name"/>'s Prose text, filled at load by ProseText.Join
        /// (a placeholder when Prose has no text yet). Never authored in settlements.json.</summary>
        public string Title;
        /// <summary>The campaign theme (region) whose list it stands in.</summary>
        public string Region;
        /// <summary>Talk dialogue ids of the settlement's NPCs.</summary>
        public List<string> Npcs = new List<string>();
        /// <summary>Quest ids its quest givers offer.</summary>
        public List<string> QuestGivers = new List<string>();
        /// <summary>A crawl played on arrival (a chapter id or region/&lt;themeId&gt;, like a Crawl entry); null for none.</summary>
        public string Crawl;
        /// <summary>Whether it has an Inn (Well Rested, §34.5.3).</summary>
        public bool Inn;
        /// <summary>Regional restocks (§34.5.4): per caravan crafting station, the region's material item ids it brings.</summary>
        public Dictionary<CraftStation, List<string>> Restock = new Dictionary<CraftStation, List<string>>();
        /// <summary>The settlement's own vendors (§34.5.5), each with stock found only there.</summary>
        public List<SettlementVendorDef> Vendors = new List<SettlementVendorDef>();

        /// <summary>The Prose prefix every settlement word key starts with.</summary>
        public const string KeyPrefix = "settlement:";
        /// <summary>A settlement's name key.</summary>
        public static string NameKey(string id) => KeyPrefix + id;
        /// <summary>GG-T2730: the Prose key this settlement's name is read from: its authored <see cref="Name"/> when that is
        /// a key, else <see cref="NameKey"/> (tools/prose_keys.py settlement_key mirrors it).</summary>
        public string TextKey => Name != null && Name.StartsWith(KeyPrefix, StringComparison.Ordinal) ? Name : NameKey(Id);
        /// <summary>A settlement vendor's name key.</summary>
        public static string VendorKey(string id, string vendorId) => KeyPrefix + id + "/vendor/" + vendorId;
    }

    /// <summary>A settlement's own vendor (GG-T2678).</summary>
    public sealed class SettlementVendorDef
    {
        public string Id;
        /// <summary>A Prose key, <see cref="SettlementDef.VendorKey"/>.</summary>
        public string Name;
        /// <summary>GG-T2730: the shown name, the "name" of the vendor's Prose text, filled at load by ProseText.Join.</summary>
        public string Title;
        /// <summary>GG-T2730: the Prose key the vendor's name is read from: its authored <see cref="Name"/> when that is a key,
        /// else <see cref="SettlementDef.VendorKey"/> (tools/prose_keys.py vendor_key mirrors it).</summary>
        public string TextKey(string settlementId) =>
            Name != null && Name.StartsWith(SettlementDef.KeyPrefix, StringComparison.Ordinal) ? Name : SettlementDef.VendorKey(settlementId, Id);
        /// <summary>The vendor's trade (an id such as "herbalist").</summary>
        public string Role;
        /// <summary>A class id or a Portraits/ file stem; null for none.</summary>
        public string Portrait;
        /// <summary>Item ids sold here and nowhere else.</summary>
        public List<string> Inventory = new List<string>();
    }

    /// <summary>GG-T2678: settlements.json checks, part of <see cref="ContentLoader.Validate"/>.</summary>
    public static class SettlementValidator
    {
        public static void Validate(ContentDb db, List<string> p)
        {
            var placed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in db.Campaign.Themes)
                if (t != null)
                    foreach (var e in t.Entries)
                        if (e != null && e.Kind == EntryKind.Settlement && e.Id != null)
                        {
                            if (!db.Settlements.TryGetValue(e.Id, out var s)) p.Add($"theme {t.Id} entry Settlement '{e.Id}': unknown settlement");
                            else if (!string.Equals(s.Region, t.Id, StringComparison.OrdinalIgnoreCase))
                                p.Add($"theme {t.Id} entry Settlement '{e.Id}': the settlement's Region is '{s.Region}', so it stands in that region's list");
                            placed[e.Id] = t.Id;
                        }

            var soldBy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in db.Settlements.Values)
            {
                string w = $"settlement {s.Id}";
                if (string.IsNullOrWhiteSpace(s.Name)) p.Add($"{w}: needs a Name (Prose key {SettlementDef.NameKey(s.Id)})");
                else if (!s.Name.StartsWith(SettlementDef.KeyPrefix, StringComparison.Ordinal)) p.Add($"{w}: Name '{s.Name}' is literal text; name the Prose key {SettlementDef.NameKey(s.Id)}");
                var theme = db.Campaign.Themes.Find(t => t != null && string.Equals(t.Id, s.Region, StringComparison.OrdinalIgnoreCase));
                if (theme == null) p.Add($"{w}: unknown Region '{s.Region}'");
                foreach (var d in s.Npcs)
                {
                    if (d == null || !db.Dialogues.TryGetValue(d, out var dd)) p.Add($"{w} Npcs: unknown dialogue '{d}'");
                    else if (dd.Trigger?.Kind != DialogueTriggerKind.Talk) p.Add($"{w} Npcs: dialogue '{d}' is not a Talk dialogue");
                    else if (dd.Trigger.Id != null && dd.Trigger.Id.StartsWith(ContentLoader.TownTalkPrefix, StringComparison.Ordinal)
                        && !string.Equals(dd.Trigger.Id, ContentLoader.TownTalkPrefix + s.Id, StringComparison.OrdinalIgnoreCase))
                        p.Add($"{w} Npcs: dialogue '{d}' is another settlement's townsperson ({dd.Trigger.Id})");
                }
                foreach (var q in s.QuestGivers)
                    if (q == null || !db.Quests.ContainsKey(q)) p.Add($"{w} QuestGivers: unknown quest '{q}'");
                if (s.Crawl != null && !CampaignValidator.CrawlResolves(db, s.Crawl)) p.Add($"{w}: unknown Crawl '{s.Crawl}'");
                if (s.Restock.Count > 0)
                {
                    var materials = theme == null ? null : RegionMaterials(db, theme);
                    foreach (var kv in s.Restock)
                        foreach (var id in kv.Value ?? new List<string>())
                        {
                            if (id == null || !db.Items.TryGetValue(id, out var it)) p.Add($"{w} Restock {kv.Key}: unknown item '{id}'");
                            else if (it.Type != ItemType.CraftingMaterial) p.Add($"{w} Restock {kv.Key}: '{id}' is not a crafting material");
                            else if (materials != null && !materials.Contains(id)) p.Add($"{w} Restock {kv.Key}: '{id}' is not a material of region {theme.Id} (no foe of its stages drops it)");
                        }
                }
                var vendorIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var v in s.Vendors)
                {
                    if (v == null) { p.Add($"{w}: null vendor"); continue; }
                    string vw = $"{w} vendor {v.Id}";
                    if (string.IsNullOrWhiteSpace(v.Id)) p.Add($"{w}: a vendor needs an Id");
                    else if (!vendorIds.Add(v.Id)) p.Add($"{vw}: listed twice");
                    if (string.IsNullOrWhiteSpace(v.Name)) p.Add($"{vw}: needs a Name (Prose key)");
                    else if (!v.Name.StartsWith(SettlementDef.KeyPrefix, StringComparison.Ordinal)) p.Add($"{vw}: Name '{v.Name}' is literal text; name the Prose key {SettlementDef.VendorKey(s.Id, v.Id)}");
                    if (string.IsNullOrWhiteSpace(v.Role)) p.Add($"{vw}: needs a Role");
                    if (v.Inventory.Count == 0) p.Add($"{vw}: sells nothing");
                    foreach (var id in v.Inventory)
                    {
                        if (id == null || !db.Items.TryGetValue(id, out var it)) { p.Add($"{vw}: unknown item '{id}'"); continue; }
                        if (it.SoldByVendor) p.Add($"{vw}: '{id}' is sold by a caravan vendor (a settlement's stock is found only there)");
                        if (soldBy.TryGetValue(id, out var other)) { if (!string.Equals(other, s.Id, StringComparison.OrdinalIgnoreCase)) p.Add($"{vw}: '{id}' is also sold in settlement {other}"); }
                        else soldBy[id] = s.Id;
                    }
                }
            }
        }

        /// <summary>A region's materials: the crafting materials the drop tables of its stages' foes can drop.</summary>
        public static HashSet<string> RegionMaterials(ContentDb db, ThemeDef theme)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var sid in theme.Stages)
            {
                if (sid == null || !db.Stages.TryGetValue(sid, out var st)) continue;
                foreach (var wave in st.Waves)
                    foreach (var en in wave.Enemies)
                    {
                        var table = en == null ? null : db.TryClass(en.Class)?.DropTable;
                        if (table == null || !db.DropTables.TryGetValue(table, out var dt)) continue;
                        foreach (var de in dt.Entries)
                            if (de?.Item != null && db.Items.TryGetValue(de.Item, out var it) && it.Type == ItemType.CraftingMaterial) set.Add(de.Item);
                    }
            }
            return set;
        }
    }
}
