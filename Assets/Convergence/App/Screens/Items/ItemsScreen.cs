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
    internal static class ItemUi
    {
        public static string TypeLabel(ItemDef i)
        {
            switch (i.Type)
            {
                case ItemType.Equipment: return i.Slot == EquipmentSlot.Weapon ? UiText.Get("hero/weapon") : Array.IndexOf(BattleEngine.ArmorSlots, i.Slot) >= 0 ? UiText.Get("items/type/armor") : UiText.Get("items/type/jewelry");
                case ItemType.Consumable: return UiText.Get("items/type/item");
                case ItemType.CraftingMaterial: return UiText.Get("items/type/material");
                case ItemType.RecipeScroll: return UiText.Get("items/type/recipe");
                case ItemType.Tome: return UiText.Get("items/type/tome");
                case ItemType.Chest: return UiText.Get("items/type/chest");
                default: return UiText.Get("items/type/key");
            }
        }

        public static string SlotName(EquipmentSlot s) =>
            s == EquipmentSlot.Earring1 ? UiText.Get("items/slot/earring-1") : s == EquipmentSlot.Earring2 ? UiText.Get("items/slot/earring-2") :
            s == EquipmentSlot.Ring1 ? UiText.Get("items/slot/ring-1") : s == EquipmentSlot.Ring2 ? UiText.Get("items/slot/ring-2") : s.ToString();

        public static string StatsText(ItemDef i)
        {
            var parts = new List<string>();
            var s = i.Stats;
            foreach (var (id, _) in Stats.Ids)
            {
                float v = s.Get(id);
                if (Math.Abs(v) > 0.01f) parts.Add($"{id} {(v > 0 ? "+" : "")}{v:0}");
            }
            if (i.BaseDamage > 0) parts.Add(UiText.Get("items/atk", ("n", i.BaseDamage)));
            if (i.BaseHealing > 0) parts.Add(UiText.Get("items/heals", ("n", i.BaseHealing)));
            if (i.Durability > 0) parts.Add(UiText.Get("items/durability", ("n", i.Durability)));
            if (i.BattleStartAbilityCurrency100s > 0 && LifeRules.On) // GG-T3722
                parts.Add(UiText.Get("items/battle-start-life", ("pct", RulesText.Pct(LifeRules.StartGearShare(i.BattleStartAbilityCurrency100s)))));
            else if (i.BattleStartAbilityCurrency100s > 0) parts.Add(UiText.Get("items/battle-start-mana", ("mana", AbilityCurrencyText.Points(i.BattleStartAbilityCurrency100s * 100))));
            if (i.PincerDamageBonus > 0) parts.Add(UiText.Get("items/pincer", ("pct", FormattableString.Invariant($"{i.PincerDamageBonus:0%}"))));
            if (i.EvasionBonus > 0) parts.Add(UiText.Get("items/evasion", ("n", i.EvasionBonus.ToString("0")))); // GG-T297
            if (i.RegenPerTurn > 0) parts.Add(UiText.Get("items/regen", ("n", i.RegenPerTurn)));
            if (i.StartsProtected) parts.Add(UiText.Get("items/protected"));
            if (LifeRules.On && i.HealMaxLifeShare > 0f) parts.Add(UiText.Get(i.HealsParty ? "items/heals-share-party" : "items/heals-share", ("pct", RulesText.Pct(i.HealMaxLifeShare))));
            else if (i.GrantsAbilityCurrency100s > 0) parts.Add(UiText.Get("mana/gain", ("mana", AbilityCurrencyText.Points(i.GrantsAbilityCurrency100s * 100))));
            if (i.Revives) parts.Add(UiText.Get("items/revives"));
            if (i.Escape) parts.Add(UiText.Get("items/escape"));
            if (i.CuresAll) parts.Add(UiText.Get("items/cures-all"));
            else if (i.CuresBuff != null) parts.Add(UiText.Get("items/cures", ("name", i.CuresBuff)));
            foreach (var kv in i.Resistances) parts.Add(FormattableString.Invariant($"{kv.Key} ×{kv.Value:0.##}"));
            if (!string.IsNullOrEmpty(i.PassiveName)) parts.Add(UiText.Get("items/passive", ("name", i.PassiveName), ("text", i.PassiveDescription)));
            return string.Join("   ", parts);
        }

        /// <summary>Standard item row: icon · rarity-colored name · right value. <paramref name="masterwork"/> prefixes the masterwork icon (GG-T46).
        /// <paramref name="nameOverride"/> replaces the item's own name in the label (GG-T198: lets a recipe row show
        /// "Result — key inputs" instead of the bare item name, e.g. when two recipes share a result).</summary>
        public static VisualElement Row(ItemDef i, string value, Action onClick, VisualElement parent, bool enabled = true, bool masterwork = false, string nameOverride = null, string rowName = null)
        {
            string label = nameOverride ?? i.Name;
            var row = Ui.MenuRow(label, value, onClick, parent, null, enabled);
            row.KindIcon(RowKind.Item, Art.ItemIcon(i.Id)); // GG-T717 (§26.7): its pixel icon, else the Item emblem
            if (masterwork) RowIcon.Prefix(row.Q<Label>("label"), "cur-masterwork");
            if (rowName != null) row.name = rowName; // GG-T448: an automation id for screens (e.g. Equip) that otherwise have none
            row.Q<Label>("label").AddToClassList(Ui.RarityClass(i.Rarity));
            // Hold any item row to read the whole item — stats, set, slot — without selecting it (GG-T252); a row whose
            // tap does nothing else reads on a tap too (GG-T450).
            InspectCard.Attach(row, b => { Detail(b, i, GameApp.I?.Content); return true; }, tap: onClick == null);
            return row;
        }

        /// <summary>GG-T3663: what the bag holds of <paramref name="i"/>: each stack as "n / max left" (ui:inspect/charges-left),
        /// most-spent first; any other item as its count.</summary>
        public static string Owned(ItemDef i, SaveData s)
        {
            if (i == null || s == null) return "";
            if (!i.IsStack) return $"×{s.Count(i.Id)}";
            var stacks = ItemStacks.Of(i, s);
            if (stacks.Count > MaxStacksListed) return UiText.Get("inspect/stacks-summary", ("stacks", stacks.Count), ("uses", stacks.Sum()));
            return string.Join("  ·  ", stacks.Select(u => UiText.Get("inspect/charges-left", ("n", u), ("max", i.StackSize))));
        }

        /// <summary>GG-T3665: past this many stacks the value column shows a "stacks · uses" total instead of one entry each, so it never overflows; two full stacks read as a doubled "3 / 3 left · 3 / 3 left" (GG-T3827).</summary>
        private const int MaxStacksListed = 1;

        /// <summary>GG-T3665: the stack a bar slot carries into battle (the most-spent, as <see cref="ItemStacks.ForBattle"/> takes it) as "n / max left";
        /// a non-stack item, or none owned, as its count.</summary>
        public static string Slotted(ItemDef i, SaveData s)
        {
            if (i == null || s == null) return "";
            var stacks = i.IsStack ? ItemStacks.Of(i, s) : null;
            if (stacks == null || stacks.Count == 0) return $"×{s.Count(i.Id)}";
            return UiText.Get("inspect/charges-left", ("n", stacks[0]), ("max", i.StackSize));
        }

        public static void Detail(VisualElement w, ItemDef i, ContentDb c = null)
        {
            w.Clear();
            if (i == null) { Ui.Empty(UiText.Get("items/select"), w); return; }
            // The kit's detail pane (GG-T454): heading + one caption of meta, then body sentences.
            var top = Ui.El("row", w);
            Ui.Heading(i.Name, top, "grow " + Ui.RarityClass(i.Rarity));
            Ui.TapTip(Ui.Caption($"{i.Rarity} {TypeLabel(i)}", top, "dim"), "rarity"); // GG-T2786
            if (i.IsRetiredGear) Ui.Para(UiText.Get("items/retired-gear"), w, "gold"); // GG-T3642
            GlossaryText.Create(string.IsNullOrEmpty(i.Description) ? "—" : i.Description, "kit-text", w);
            var st = StatsText(i);
            if (st.Length > 0) GlossaryText.Create(st, "kit-text gold", w);
            // GG-T301: a Tome names the passive it teaches as its generated rule sentence.
            if (RewardCatalog.TaughtBy(c, i) is AbilityDef taught) GlossaryText.Create(TomeUi.Sentence(c, taught), "kit-text gold", w);
            Grants(w, i, c, "gold");
            var set = c?.TryArmorSetOf(i.Id);
            if (set != null)
            {
                Ui.Section(UiText.Get("items/set-head", ("name", set.Name), ("weight", set.Weight), ("level", set.Level)), w);
                foreach (var b in set.Bonuses) Ui.Para(UiText.Get("items/set-tier", ("n", b.Pieces), ("text", ArmorSets.Describe(b, c))), w, "dim");
            }
            WhereToFarm(w, i, c);
        }

        /// <summary>GG-T3231: "Grants: Sundering Blow", one line per ability a piece of gear gives while worn
        /// (<see cref="AbilitySources.Granted"/>: its weapon type's grants, then its own). A tap reads the ability's card,
        /// which names the piece it comes from. A piece that grants nothing shows nothing.</summary>
        public static void Grants(VisualElement w, ItemDef i, ContentDb c, string tone = null)
        {
            if (i == null || c == null || i.Type != ItemType.Equipment) return;
            foreach (var id in AbilitySources.Granted(c, i))
            {
                if (!(c.TryAbility(id) is AbilityDef a)) continue;
                var line = Ui.Caption(UiText.Get("equip/grants", ("name", a.Name)), w, tone);
                line.name = "grants-" + a.Id;
                line.style.whiteSpace = WhiteSpace.Normal;
                InspectCard.Attach(line, body => InspectCard.Ability(body, a, note: UiText.Get("abilities/gear-from", ("item", i.Name))), tap: true);
            }
        }

        /// <summary>GG-T2626: for an item some campaign stage's foes drop (<see cref="RequestCatalog.Drops"/>), "Where to
        /// farm" lists the cleared stages that drop it in campaign order, each a row opening its region's road at that stage
        /// (<see cref="RegionTravelScreen"/> at the stage's bar, GG-T2843); none cleared yet reads "Not found yet". An item no stage drops shows nothing.</summary>
        public static void WhereToFarm(VisualElement w, ItemDef i, ContentDb c)
        {
            var app = GameApp.I;
            var s = app?.Save;
            if (i == null || s == null || c?.Campaign?.Themes == null) return;
            bool anywhere = false;
            var spots = new List<(ThemeDef region, int at, StageDef st, string name)>();
            foreach (var t in c.Campaign.Themes)
            {
                if (t?.Entries == null) continue;
                for (int j = 0; j < t.Entries.Count; j++)
                {
                    var e = t.Entries[j];
                    var st = e != null && e.Kind == EntryKind.Stage ? c.TryStage(e.Id) : null;
                    if (st == null || !RequestCatalog.Drops(c, st, i.Id)) continue;
                    anywhere = true;
                    if (s.ClearedStages.Contains(st.Id) && !spots.Exists(x => x.st.Id == st.Id)) spots.Add((t, j, st, e.Name ?? st.Name));
                }
            }
            if (!anywhere) return;
            Ui.Section(UiText.Get("items/farm"), w);
            if (spots.Count == 0) { Ui.Para(UiText.Get("items/farm-none"), w, "dim").name = "farm-none"; return; }
            foreach (var (region, at, st, name) in spots)
            {
                string rid = region.Id;
                string focus = Progression.EntryKey(region.Entries[at]);
                var row = Ui.MenuRow(name, region.Name, () =>
                {
                    InspectCard.Hide();
                    // From a region page's own drop icon the road re-opens at the entry instead of stacking a second one
                    // (GG-T2843: the road, RegionTravelScreen, scrolled to the stage's bar).
                    var top = app.Router.Stack.FirstOrDefault();
                    if (top is RegionTravelScreen) app.Router.Replace(new RegionTravelScreen(rid, focus));
                    else app.Router.Push(new RegionTravelScreen(rid, focus));
                }, w);
                row.name = "farm-" + st.Id;
                row.AddToClassList("menu-row--compact");
                row.KindIcon(RowKind.Stage, rid);
            }
        }

        /// <summary>Armor set progress lines (GG-T182): "Wayfarer's set 2/5" (or "2/5 → 3/5" for an Equip preview)
        /// then one line per bonus tier, with the cleared icon and green once that many pieces are worn.</summary>
        /// <remarks><paramref name="compact"/> folds the tiers onto one wrapped line so the Equip screen's bag list
        /// keeps its room (GG-T193).</remarks>
        public static void SetLines(VisualElement parent, SetProgress progress, int nowWorn, bool compact = false)
        {
            int worn = progress.Worn;
            var set = progress.Set;
            string count = nowWorn == worn ? $"{worn}/5" : $"{nowWorn}/5 → {worn}/5";
            string tone = worn > nowWorn ? "good" : worn < nowWorn ? "bad" : "gold";
            string Tier(SetBonusDef b) => (worn >= b.Pieces ? "✔ " : "") + UiText.Get("items/set-tier", ("n", b.Pieces), ("text", ArmorSets.Describe(b, GameApp.I?.Content)));
            if (compact)
            {
                Ui.Para(UiText.Get("items/set-worn", ("name", set.Name), ("count", count)) + "   ·   " + string.Join("   ·   ", set.Bonuses.Select(Tier)), parent, tone);
                return;
            }
            Ui.Para(UiText.Get("items/set-worn", ("name", set.Name), ("count", count)), parent, tone);
            foreach (var b in set.Bonuses) Ui.Para(UiText.Get("items/set-tier", ("n", b.Pieces), ("text", ArmorSets.Describe(b, GameApp.I?.Content))), worn >= b.Pieces ? RowIcon.Line("chrome-cleared", parent) : parent, worn >= b.Pieces ? "good" : "dim");
        }
    }

    // ── Items (inventory) ─────────────────────────────────────────────────────────

    public sealed class ItemsScreen : HubPage
    {
        private int tab;
        private ItemDef selected;
        private bool selectedBroken;
        public override string Id => "items";
        protected override string Title => UiText.Get("items/title");
        private static string[] Tabs => new[] { UiText.Get("items/tab/all"), UiText.Get("items/tab/consumables"), UiText.Get("hero/gear"), UiText.Get("items/tab/materials") };

        public ItemsScreen() { }

        /// <summary>GG-T2381: opens with <paramref name="select"/>'s detail showing (the Bolt lesson's Tome).</summary>
        public ItemsScreen(ItemDef select) { selected = select; }

        protected override void BuildBody(VisualElement body)
        {
            Ui.Tabs(Tabs, tab, i => { tab = i; selected = null; Refresh(); }, body);
            // Rows keep their own height at the top of the panel, the spare height left below them (GG-T1882).
            var list = Ui.List(Ui.Panel(body, fill: true)).contentContainer;
            var items = S.Inventory.Where(kv => kv.Value > 0).Select(kv => (item: C.TryItem(kv.Key), n: kv.Value)).Where(x => x.item != null)
                .Where(x => tab == 0 || (tab == 1 && (x.item.Type == ItemType.Consumable || x.item.Type == ItemType.Tome || x.item.Type == ItemType.Chest)) || (tab == 2 && x.item.Type == ItemType.Equipment) || (tab == 3 && x.item.Type == ItemType.CraftingMaterial))
                .OrderBy(x => x.item.Type).ThenByDescending(x => x.item.Rarity).ThenBy(x => x.item.Name).ToList();
            // Broken gear fragments (GG-T41): shown alongside gear, but can't be equipped or repaired — salvage only.
            var broken = (tab == 0 || tab == 2)
                ? S.Broken.Where(kv => kv.Value > 0).Select(kv => (item: C.TryItem(kv.Key), n: kv.Value)).Where(x => x.item != null)
                    .OrderByDescending(x => x.item.Rarity).ThenBy(x => x.item.Name).ToList()
                : new List<(ItemDef item, int n)>();
            var detail = Ui.DetailPanel(body);
            if (items.Count == 0 && broken.Count == 0) Ui.Empty(UiText.Get("items/none"), list);
            foreach (var (item, n) in items)
            {
                var it = item;
                var row = ItemUi.Row(it, ItemUi.Owned(it, S), () => { }, list, true, Equipment.IsMasterwork(S, it.Id));
                Pick(row, detail, it, false);
            }
            foreach (var (item, n) in broken)
            {
                var it = item;
                var row = Ui.MenuRow(UiText.Get("items/broken-name", ("name", it.Name)), $"×{n}", null, list);
                row.KindIcon(RowKind.Item, Art.ItemIcon(it.Id)); // GG-T717
                row.Q<Label>("label").AddToClassList("dim");
                Pick(row, detail, it, true);
            }
            var fallback = selected;
            bool fallbackBroken = selectedBroken;
            if (fallback == null)
            {
                fallback = items.Select(x => x.item).FirstOrDefault();
                fallbackBroken = false;
                if (fallback == null) { fallback = broken.Select(x => x.item).FirstOrDefault(); fallbackBroken = fallback != null; }
            }
            ShowDetail(detail, fallback, fallbackBroken);
            if (selected == null && list.childCount > 0 && (items.Count > 0 || broken.Count > 0)) Ui.Select(list[0]);
        }

        /// <summary>A 132-px kit row (GG-T2019): the first tap selects it and shows its detail at once; the Use and Learn
        /// buttons in the detail are the confirm (GG-T1942), so a second tap on the row runs nothing more.</summary>
        private void Pick(VisualElement row, VisualElement detail, ItemDef it, bool broken)
        {
            row.AddToClassList("menu-row--compact");
            row.RegisterCallback<ClickEvent>(_ => { selected = it; selectedBroken = broken; ShowDetail(detail, it, broken); });
            if (selected == it && selectedBroken == broken) Ui.Select(row);
        }

        private void ShowDetail(VisualElement detail, ItemDef it, bool broken)
        {
            ItemUi.Detail(detail, it, C);
            if (broken)
            {
                Ui.Para(UiText.Get("items/broken"), detail, "bad");
                return;
            }
            if (it != null && it.Type == ItemType.RecipeScroll)
            {
                RowIcon.IconButton(UiText.Get("items/learn-recipe"), RowKind.Confirm, () => { selected = it; Done(RecipeDiscovery.Learn(C, S, it.Id)); }, "btn--small btn--primary", Ui.Actions(detail));
                return;
            }
            // GG-T301: read a Tome to a hero, or open a Chest.
            if (it != null && it.Type == ItemType.Tome)
            {
                var teach = TomeUi.Offer(detail, it, r => { if (r.Ok) { selected = S.Count(it.Id) > 0 ? it : null; Refresh(); } }, false);
                Ui.Margin(teach, left: Space.S0);
                return;
            }
            if (it != null && it.Type == ItemType.Chest)
            {
                TomeUi.OpenButton(Ui.Actions(detail), it, (r, haul) => { selected = r.Ok && haul != null ? C.TryItem(haul.Items.Keys.FirstOrDefault(k => C.TryItem(k)?.Type == ItemType.Tome) ?? it.Id) : it; if (selected != null && S.Count(selected.Id) <= 0) selected = null; Refresh(); });
                return;
            }
            if (!Camp.UsableAtCamp(it)) return;
            var row = Ui.Actions(detail);
            if (Camp.HealsWholeParty(it))
            {
                RowIcon.IconButton(UiText.Get("items/use-party"), RowKind.Confirm, () => Done(Camp.Use(C, S, it.Id, null)), "btn--small btn--primary", row);
                return;
            }
            // One button per party hero; a party of six (GG-T291) wraps into equal thirds instead of running off the window.
            foreach (var id in S.Party)
            {
                var hero = id;
                var b = RowIcon.IconButton(HeroNames.Short(C, S, id), RowKind.Hero, () => { selected = it; Done(Camp.Use(C, S, it.Id, hero)); }, "btn--small", row);
                var face = b.KindIcon(RowKind.Hero, id); // GG-T750 (§26.7): the hero's own thumbnail, else the Hero emblem
                face.style.width = face.style.height = Size.IconS; Ui.Margin(face, right: Space.S8);
                Ui.Shrink(b, grow: true).style.flexBasis = Length.Percent(25);
                b.name = "use-on-" + id;
            }
        }
    }
}
