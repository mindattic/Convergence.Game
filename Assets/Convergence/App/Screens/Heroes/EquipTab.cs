using System;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>A hero's Equipment page (§25.4, GG-T3818): a row per slot with its worn piece, each opening that slot's page
    /// (<see cref="EquipSlotPage"/>), then Auto-equip and the swaps it would make.</summary>
    internal sealed class EquipTab : HeroTab
    {
        private EquipmentSlot fresh = EquipmentSlot.None;

        public override string Id => "equip";
        public override void OnHeroChanged() => fresh = EquipmentSlot.None;
        /// <summary>GG-T2061: the Auto-equip tip only while it has something to equip.</summary>
        public override string TipStation => Hero != null && AutoEquip.Plan(C, S, Hero).Count > 0 ? Id : null;

        public override void BuildBody(VisualElement body)
        {
            var h = Hero;
            var plan = AutoEquip.Plan(C, S, h); // none for a tamed monster
            // GG-T2061: an upgrade not shown before has its slot picked; the plan lines below show them all, so they are seen.
            int first = plan.FindIndex(p => !S.SeenGear.Contains(p.Item.Id));
            if (first >= 0)
            {
                fresh = plan[first].Slot;
                AutoEquip.MarkSeen(C, S, h);
                App.Persist();
            }

            var list = Ui.ListPanel(body, null, "equip-slots");
            string id = h.ClassId;
            foreach (var group in AutoEquip.Slots.GroupBy(Kind))
            {
                Ui.Section(group.Key, list);
                foreach (var sl in group)
                {
                    var slot = sl;
                    var row = WornRow(C, h, slot, ItemUi.SlotName(slot), () => App.Router.Push(new EquipSlotPage(id, slot)), list);
                    row.name = "equip-slot-" + slot; // GG-T448: automation and the coach find a slot by it
                    if (slot == fresh) Ui.Select(row);
                }
            }

            if (h.Domesticated) return;
            var auto = Ui.Actions(list);
            auto.name = "equip-auto";
            // GG-T2416: a standard button across the row in both states; with nothing better in the bag a tap says so.
            var autoBtn = plan.Count == 0
                ? Ui.Button(UiText.Get("equip/best-gear-on"), () => App.Toast(UiText.Get("equip/best-on")), null, auto)
                : Ui.Button(UiText.Get("equip/auto", ("n", plan.Count)), () => Done(AutoEquip.Apply(C, S, h), cue: "ui.equip"), null, auto, confirmTap: true);
            autoBtn.name = CampTips.AutoEquipButton;
            autoBtn.style.flexGrow = 1f;
            foreach (var p in plan)
                Ui.Caption(UiText.Get("equip/plan-line", ("slot", ItemUi.SlotName(p.Slot)), ("name", p.Item.Name)), list, "gold");
        }

        private static string Kind(EquipmentSlot slot) => UiText.Get(slot == EquipmentSlot.Weapon ? "hero/weapon"
            : Array.IndexOf(BattleEngine.ArmorSlots, slot) >= 0 ? "items/type/armor" : "items/type/jewelry");

        /// <summary>A row whose value is what <paramref name="h"/> wears in <paramref name="slot"/>, in its rarity colour, with the
        /// Masterwork (GG-T46) and enchanted (GG-T179) marks.</summary>
        internal static VisualElement WornRow(ContentDb c, HeroSave h, EquipmentSlot slot, string label, Action onTap, VisualElement parent)
        {
            var it = c.TryItem(Equipment.Equipped(h, slot));
            var row = Ui.MenuRow(label, it?.Name ?? UiText.Get("common/empty"), onTap, parent);
            row.AddToClassList("menu-row--compact");
            row.KindIcon(RowKind.Item, it != null ? Art.ItemIcon(it.Id) : Art.UiIcon(HeroIcons.Slot(slot))); // GG-T718
            var value = row.Q<Label>("value");
            value.AddToClassList(it != null ? Ui.RarityClass(it.Rarity) : "dim");
            if (it == null) return row;
            h.Armor.TryGetValue(slot, out var worn);
            if (slot == EquipmentSlot.Weapon ? h.WeaponMastery > 1f : worn != null && worn.Mastery > 1f) RowIcon.Prefix(value, "cur-masterwork");
            if (ArmorEnchanting.PassiveOf(c, worn?.Enchant) != null) RowIcon.Prefix(value, "itemcat-enchanted");
            return row;
        }
    }
}
