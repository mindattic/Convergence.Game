using System;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>GG-T2679 (§34.5): the camped hub grown for a settlement. Camped at a Settlement entry
    /// (<see cref="SettlementHere"/>) the hub keeps the caravan's cast and adds this section: the settlement's NPCs to talk
    /// to (<see cref="SettlementDef.Npcs"/>) and its quest givers' offers (<see cref="DialogueRunner.QuestOffer"/>). The
    /// services host (<c>settlement-services</c>) holds the Inn and the settlement's own vendors (GG-T2682, <see cref="SettlementVendorPage"/>).
    /// Break camp here returns to the road on the stop after the settlement (<see cref="NextStopAfter"/>).</summary>
    public sealed partial class HubScreen
    {
        /// <summary>The settlement section, when the party is camped at one with a settlements.json record.</summary>
        private static void SettlementWindow(VisualElement page, ContentDb c, SaveData s)
        {
            var entry = SettlementHere(c, s);
            if (entry == null || entry.Id == null || !c.Settlements.TryGetValue(entry.Id, out var town) || town == null) return;
            var w = Ui.Window(null, page);
            w.name = "camp-settlement";
            w.style.flexShrink = 0;
            string name = SettlementName(entry, town);
            var head = Ui.Section(name, w);
            Ui.TapTip(head, new GlossaryEntry { Id = "settlement:" + town.Id, Term = name,
                Text = "A settlement on the road: the party rests here, and its people have things to say and work to offer." }, acts: false);

            int rows = 0;
            foreach (var id in town.Npcs)
            {
                if (id == null || !c.Dialogues.TryGetValue(id, out var d) || d?.Trigger == null) continue;
                string partner = d.Trigger.Id;
                bool npc = partner != null && partner.StartsWith(ContentLoader.NpcFlagPrefix);
                bool townsfolk = partner != null && partner.StartsWith(ContentLoader.TownTalkPrefix); // GG-T2999
                string who = npc ? DialogueRunner.Npc(c, partner.Substring(ContentLoader.NpcFlagPrefix.Length))
                    : townsfolk ? d.Title ?? UiText.Get("settlement/townsfolk") : c.TryClass(partner) != null ? HeroNames.Short(c, s, partner) : d.Title ?? partner;
                bool open = !(d.Once && s.SeenDialogues.Contains(d.Id)) && DialogueRunner.All(c, s, d.Conditions);
                string value = !open ? UiText.Get("settlement/nothing-new") : s.SeenDialogues.Contains(d.Id) ? d.Title ?? UiText.Get("camp/tile/talk") : UiText.Get("settlement/new");
                var row = Ui.MenuRow(who, value, open ? (Action)(() => App.Router.Push(new DialogueScreen(d, npc || townsfolk ? null : partner, null))) : null, w, null, open);
                row.name = "settlement-talk-" + id;
                row.AddToClassList("menu-row--compact");
                Ui.TapTip(row.KindIcon(RowKind.Talk), new GlossaryEntry { Id = "settlement-talk", Term = UiText.Get("camp/tile/talk"), Text = UiText.Get("settlement/talk-tip", ("name", who)) }, acts: false);
                rows++;
            }
            foreach (var qid in town.QuestGivers)
            {
                var q = qid == null ? null : c.TryQuest(qid);
                if (q == null || Quests.State(c, s, q) != QuestState.Available) continue;
                var offer = DialogueRunner.QuestOffer(c, s, ContentLoader.TownTalkPrefix + town.Id, q.Id) ?? QuestOfferIn(c, s, q); // GG-T2999: a townsperson's offer first
                if (offer == null) continue;
                var row = Ui.MenuRow(q.Name ?? q.Id, UiText.Get("settlement/offer"), () => App.Router.Push(new DialogueScreen(offer, (string)null, (GameScreen)null)), w);
                row.name = "settlement-quest-" + q.Id;
                row.AddToClassList("menu-row--compact");
                Ui.TapTip(row.KindIcon(RowKind.Quest), new GlossaryEntry { Id = "settlement-quest", Term = UiText.Get("settlement/quest-term"),
                    Text = UiText.Get("settlement/quest-tip") }, acts: false);
                rows++;
            }
            if (rows == 0) Ui.Note(UiText.Get("settlement/quiet"), w).name = "settlement-quiet";

            // GG-T2962: replay the settlement's arrival crawl
            var crawl = SettlementCrawl(c, town, out var mark);
            if (crawl != null)
            {
                var replay = Ui.MenuRow(crawl.Title ?? name, UiText.Get("settlement/replay"), () => PlaySettlementCrawl(crawl, mark, false), w);
                replay.name = "settlement-crawl";
                replay.AddToClassList("menu-row--compact");
                Ui.TapTip(replay.KindIcon(RowKind.Lore), new GlossaryEntry { Id = "settlement-crawl", Term = UiText.Get("settlement/crawl-term"),
                    Text = UiText.Get("settlement/crawl-tip") }, acts: false);
            }

            // The Inn and the settlement's own vendors fill this. GG-T2682: each vendor sells wares found only here; the
            // section (and they) are gone once the caravan leaves, what was bought stays in the bag.
            var services = Ui.El("col", w);
            services.name = "settlement-services";
            foreach (var v in town.Vendors)
            {
                if (v == null || string.IsNullOrEmpty(v.Id)) continue;
                var vendor = v;
                string label = SettlementShop.Name(c, vendor);
                int wares = SettlementShop.Stock(c, vendor).Count;
                var row = Ui.MenuRow(label, UiText.Get(wares == 1 ? "settlement/ware-one" : "settlement/wares", ("n", wares)), () => App.Router.Push(new SettlementVendorPage(town, vendor)), services);
                row.name = "settlement-vendor-" + vendor.Id;
                row.AddToClassList("menu-row--compact");
                Ui.TapTip(row.KindIcon(RowKind.Shop), new GlossaryEntry { Id = "settlement-vendor", Term = UiText.Get("settlement/vendor-term"),
                    Text = UiText.Get("settlement/vendor-tip", ("vendor", label), ("name", name)) }, acts: false);
            }

            // GG-T2965: what this settlement restocked, per caravan vendor (Restock.From); the row opens that vendor's
            // restocked shelf. Unlike the settlement's own vendors, the restock travels on with the caravan.
            foreach (var (station, items) in Restock.FromByVendor(c, town))
            {
                var st = station;
                string vendorName = Restock.VendorName(c, st);
                string wares = string.Join(", ", items.Select(i => i.Name ?? i.Id));
                var row = Ui.MenuRow(vendorName, wares, () => App.Router.Push(new ShopScreen(st)), services);
                row.name = "settlement-restock-" + st.ToString().ToLowerInvariant();
                row.AddToClassList("menu-row--compact");
                Ui.TapTip(row.KindIcon(RowKind.Shop), new GlossaryEntry { Id = "settlement-restock", Term = UiText.Get("settlement/restock-term"),
                    Text = UiText.Get("settlement/restock-tip", ("name", name), ("vendor", vendorName), ("wares", wares)) }, acts: false);
            }
        }

        /// <summary>GG-T2962: <paramref name="town"/>'s arrival crawl (<see cref="SettlementDef.Crawl"/>, resolved as a Crawl
        /// entry is), with the <see cref="SaveData.SeenCrawls"/> mark it records; null when it has none.</summary>
        internal static CrawlDef SettlementCrawl(ContentDb c, SettlementDef town, out string mark)
        {
            mark = null;
            return string.IsNullOrEmpty(town?.Crawl) ? null : RegionScreen.Crawl(c, town.Crawl, out mark);
        }

        /// <summary>GG-T2962: plays a settlement's crawl, then lands on the camped hub as the only screen (no second
        /// <see cref="HubScreen"/> stacked), recording its seen mark.</summary>
        internal static void PlaySettlementCrawl(CrawlDef crawl, string mark, bool firstViewing)
        {
            var app = GameApp.I;
            app.Router.ResetTo(new StoryCrawlScreen(crawl, () =>
            {
                if (mark != null && app.Save.SeenCrawls.Add(mark)) app.Persist();
                return new HubScreen();
            }, firstViewing));
        }

        /// <summary>The conversation offering quest <paramref name="q"/>: its giver's offer as a caravan NPC ("npc:&lt;id&gt;"),
        /// else as a partner named by the giver's last word.</summary>
        private static DialogueDef QuestOfferIn(ContentDb c, SaveData s, QuestDef q)
        {
            var words = (q.Giver ?? "").ToLowerInvariant().Split(' ');
            string id = words[words.Length - 1];
            if (string.IsNullOrEmpty(id)) return null;
            return DialogueRunner.QuestOffer(c, s, ContentLoader.NpcFlagPrefix + id, q.Id) ?? DialogueRunner.QuestOffer(c, s, id, q.Id);
        }

        /// <summary>The settlement's shown name: the entry's own Name, else its record's Prose name (GG-T2730), else its id made
        /// readable.</summary>
        internal static string SettlementName(EntryDef entry, SettlementDef town)
        {
            if (!string.IsNullOrEmpty(entry?.Name)) return entry.Name;
            if (!string.IsNullOrEmpty(town?.Title)) return town.Title;
            string id = town?.Id ?? entry?.Id ?? "";
            if (id.Length == 0) return UiText.Get("settlement/name");
            var t = id.Replace('-', ' ').Replace('_', ' ');
            return char.ToUpperInvariant(t[0]) + t.Substring(1);
        }

        /// <summary>The road position past the settlement the party is camped at, for Break camp to open the road on;
        /// null when not at one (or it is the road's last stop: the road opens on the party's spot).</summary>
        private static (string Region, string Key) NextStopAfter(ContentDb c, SaveData s)
        {
            var region = RegionScreen.NextRegion(c, s);
            var entry = region != null ? Checkpoints.SettlementHere(c, s, region) : null;
            if (entry == null) return (null, null);
            var road = RegionRoad.Build(c, s, region.Id);
            var positions = road?.Positions();
            int at = road?.PositionIndex(Progression.EntryKey(entry)) ?? -2;
            string next = positions != null && at >= 0 && at + 1 < positions.Count ? positions[at + 1] : null;
            return (region.Id, next);
        }
    }
}
