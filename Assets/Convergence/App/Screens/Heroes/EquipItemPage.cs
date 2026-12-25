using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>One piece for one slot (GG-T3818): what the hero's stats and sets would become and what would be lost, then the piece
    /// itself, and Equip. With <see cref="Worn"/> it shows the piece worn there now, with nothing to equip.
    /// The page checks the bag each time it shows and again on Equip, so a piece sold, used or put on elsewhere meanwhile is said to be
    /// gone and is never put on.</summary>
    public sealed class EquipItemPage : EquipPage
    {
        public readonly string ItemId;
        public readonly bool Worn;
        private bool leaving;

        public EquipItemPage(string heroId, EquipmentSlot slot, string itemId, bool worn = false) : base(heroId, slot)
        {
            ItemId = itemId;
            Worn = worn;
        }

        public override string Id => "equip-item";
        public override string RouteKey => base.RouteKey + ":" + ItemId + (Worn ? ":worn" : "");
        protected override string PageName => C.TryItem(ItemId)?.Name ?? "";
        protected override IEnumerable<Crumb> Above => new[] { RootCrumb, HeroCrumb, EquipCrumb, SlotCrumb };

        protected override void BuildPage(VisualElement body)
        {
            leaving = false;
            var h = Hero;
            var item = C.TryItem(ItemId);
            string wornId = h == null ? null : Equipment.Equipped(h, Slot);
            var list = Ui.ListPanel(body, null, out var scroll, "equip-item-page");
            Ui.TopAligned(scroll);
            if (h == null || item == null || (Worn ? wornId != ItemId : S.Count(ItemId) < 1))
            {
                Ui.EmptyState(list, RowKind.Item, UiText.Get("equip/gone"), "equip-gone");
                return;
            }
            // GG-T2061: a new upgrade opened here (Heroes goes straight to it) has been shown.
            if (!Worn && !S.SeenGear.Contains(ItemId) && AutoEquip.Plan(C, S, h).Any(p => p.Item.Id == ItemId))
            {
                AutoEquip.MarkSeen(C, S, h);
                App.Persist();
            }

            Compare(h, wornId, Ui.El("col", list));
            var detail = Ui.El("col", list);
            detail.name = "equip-detail";
            Ui.Margin(detail, top: Space.S16);
            ItemUi.Detail(detail, item, C);
            if (Worn) return;

            var foot = Ui.Footer(body, "equip-footer");
            var replaced = C.TryItem(wornId);
            var equip = RowIcon.IconButton(UiText.Get("common/equip"), RowKind.Confirm, PutOn, "btn--primary", foot);
            equip.name = "equip-commit";
            equip.style.flexGrow = 1f;
            Ui.Commit(equip, () => replaced == null ? UiText.Get("equip/commit", ("name", item.Name))
                : UiText.Get("equip/commit-swap", ("name", item.Name), ("worn", replaced.Name)));
        }

        /// <summary>The hero's stats with the piece on, then what the worn one gives now and would take along: its passive, the moves
        /// it grants, its enchant, and the sets either belongs to.</summary>
        private void Compare(HeroSave h, string wornId, VisualElement box)
        {
            box.name = "equip-compare";
            var (now, then) = Equipment.Compare(C, h, Slot, ItemId);
            if (Worn) then = now; // the worn piece as it is, not a fresh copy of it
            var grid = Ui.El("row", box);
            grid.style.flexWrap = Wrap.Wrap;
            foreach (var (id, _) in Stats.Ids)
            {
                var cell = Ui.El("row", grid);
                cell.style.width = Length.Percent(25);
                HeroIcons.StatLabel(id, cell, HeroIcons.StatColumn);
                Ui.Caption(Ui.Delta(now.Get(id), then.Get(id)), cell);
            }
            var worn = C.TryItem(wornId);
            if (!Worn)
            {
                if (!string.IsNullOrEmpty(worn?.PassiveName))
                    GlossaryText.Create(UiText.Get("equip/now", ("name", worn.PassiveName), ("text", worn.PassiveDescription)), "kit-text dim", box);
                ItemUi.Grants(box, worn, C, "dim"); // GG-T3231; the piece's own are in its detail below
            }
            // GG-T179: the worn piece's enchant goes with it when it is swapped out.
            if (h.Armor.TryGetValue(Slot, out var cur) && ArmorEnchanting.PassiveOf(C, cur?.Enchant) is AbilityDef ench)
                GlossaryText.Create(UiText.Get("equip/enchanted", ("name", ench.Name), ("text", ench.Description)), "kit-text gold", RowIcon.Line("itemcat-enchanted", box));
            // GG-T182: "2/5 → 3/5" for the sets the worn piece and this one belong to.
            var nowSets = Equipment.WornSets(C, h);
            var thenSets = Equipment.WornSetsWith(C, h, Slot, ItemId);
            foreach (var set in new[] { C.TryArmorSetOf(wornId), C.TryArmorSetOf(ItemId) }.Where(x => x != null).Distinct())
                ItemUi.SetLines(box, thenSets.FirstOrDefault(p => p.Set == set) ?? new SetProgress { Set = set },
                    nowSets.FirstOrDefault(p => p.Set == set)?.Worn ?? 0, compact: true);
        }

        /// <summary>Puts the piece on and goes up to the slot's page, which lists the bag as it is now. A second tap while the page is
        /// leaving does nothing; a refusal (the piece is gone) stays here and shows why.</summary>
        private void PutOn()
        {
            if (leaving || App.Router.Busy) return;
            var h = Hero;
            var r = h == null ? Result.Fail(UiText.Get("equip/gone")) : Equipment.Equip(C, S, h, Slot, ItemId);
            if (!r.Ok) { Done(r); return; }
            leaving = true;
            Ui.Voice(r, "ui.equip", persist: true);
            App.Router.UpTo(new EquipSlotPage(HeroId, Slot));
        }
    }
}
