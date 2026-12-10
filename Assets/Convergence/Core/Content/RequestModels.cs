using System;
using System.Collections.Generic;

namespace Convergence.Core.Content
{
    /// <summary>
    /// A request (requests.json, GG-T2621): a hero met at a campaign Stage entry (<see cref="Entry"/>) asks for an item
    /// (<see cref="Item"/>) that drops only further on, at a later Stage entry (<see cref="Source"/>). The player carries the
    /// item back to the same entry, meets the hero again, fills their trust gauge in that battle (the wanderer trust,
    /// GG-T2712) and hands the item over at the victory: the hero joins. Meta <c>Requests</c> runs the state; while a request
    /// is open its item is held back from crafting.
    /// </summary>
    public sealed class RequestDef
    {
        public string Id;
        /// <summary>The hero class who asks (and joins).</summary>
        public string Hero;
        /// <summary>The Stage entry the hero is met at, both times.</summary>
        public string Entry;
        /// <summary>The item asked for (one of it).</summary>
        public string Item;
        /// <summary>The later Stage entry the item drops at (a foe fielded there drops it).</summary>
        public string Source;
    }

    public static class RequestCatalog
    {
        /// <summary>Campaign order of the Stage entries: regions in campaign.json order, then entries in list order.
        /// Stage id → position; a stage listed twice keeps its first place.</summary>
        public static Dictionary<string, int> StageOrder(ContentDb db)
        {
            var order = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (db?.Campaign?.Themes == null) return order;
            int i = 0;
            foreach (var t in db.Campaign.Themes)
                if (t?.Entries != null)
                    foreach (var e in t.Entries)
                        if (e != null && e.Kind == EntryKind.Stage && !string.IsNullOrEmpty(e.Id) && !order.ContainsKey(e.Id)) order[e.Id] = i++;
            return order;
        }

        /// <summary>Does a foe <paramref name="stage"/> fields (any wave) drop <paramref name="itemId"/> from its drop table?</summary>
        public static bool Drops(ContentDb db, StageDef stage, string itemId)
        {
            if (stage?.Waves == null || string.IsNullOrEmpty(itemId)) return false;
            foreach (var wave in stage.Waves)
                if (wave?.Enemies != null)
                    foreach (var en in wave.Enemies)
                    {
                        var table = en == null ? null : db.TryClass(en.Class)?.DropTable;
                        if (table == null || !db.DropTables.TryGetValue(table, out var dt) || dt?.Entries == null) continue;
                        foreach (var de in dt.Entries)
                            if (de != null && de.Chance > 0f && string.Equals(de.Item, itemId, StringComparison.OrdinalIgnoreCase)) return true;
                    }
            return false;
        }

        /// <summary>requests.json: unique ids; a known hero class asked by one request at most; <see cref="RequestDef.Entry"/>
        /// and <see cref="RequestDef.Source"/> both campaign Stage entries, the Source later in campaign order than the Entry
        /// and dropping the item; and the item dropping at no Stage entry up to and including the Entry, so it really is found
        /// only further on.</summary>
        public static void Validate(ContentDb db, List<string> p)
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var heroes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var order = StageOrder(db);
            foreach (var r in db.Requests)
            {
                if (r == null || string.IsNullOrWhiteSpace(r.Id)) { p.Add("request with empty Id"); continue; }
                string w = $"request {r.Id}";
                if (!ids.Add(r.Id)) p.Add($"{w}: duplicate id");
                if (db.TryClass(r.Hero)?.Team != Team.Hero) p.Add($"{w}: '{r.Hero}' is not a hero class");
                else if (heroes.TryGetValue(r.Hero, out var other)) p.Add($"{w}: hero '{r.Hero}' already asks in request {other}");
                else heroes[r.Hero] = r.Id;
                if (db.TryItem(r.Item) == null) p.Add($"{w}: unknown item '{r.Item}'");
                bool entryOk = order.TryGetValue(r.Entry ?? "", out int at);
                if (!entryOk) p.Add($"{w}: entry '{r.Entry}' is not a Stage entry of any campaign region");
                if (!order.TryGetValue(r.Source ?? "", out int from)) { p.Add($"{w}: source '{r.Source}' is not a Stage entry of any campaign region"); continue; }
                if (entryOk && from <= at) p.Add($"{w}: source '{r.Source}' is not later in the campaign than entry '{r.Entry}'");
                if (db.TryItem(r.Item) == null) continue;
                if (!Drops(db, db.TryStage(r.Source), r.Item)) p.Add($"{w}: source '{r.Source}' never drops '{r.Item}'");
                if (!entryOk) continue;
                foreach (var kv in order)
                    if (kv.Value <= at && Drops(db, db.TryStage(kv.Key), r.Item)) { p.Add($"{w}: '{r.Item}' already drops at '{kv.Key}', not later than entry '{r.Entry}'"); break; }
            }
        }
    }
}
