using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>A page under a hero's Equipment page (GG-T3818): the hero and the gear slot it is about.</summary>
    public abstract class EquipPage : HeroTrailPage
    {
        public readonly EquipmentSlot Slot;

        protected EquipPage(string heroId, EquipmentSlot slot) { HeroId = heroId; Slot = slot; }

        public override string RouteKey => base.RouteKey + ":" + Slot;
        protected Crumb EquipCrumb
        {
            get
            {
                string id = HeroId;
                return new Crumb("equip", UiText.Get("hero/page/equipment"), () => new EquipScreen(id));
            }
        }
        protected Crumb SlotCrumb
        {
            get
            {
                string id = HeroId;
                return new Crumb("equip-slot", ItemUi.SlotName(Slot), () => new EquipSlotPage(id, Slot));
            }
        }

        protected sealed override void Arrive() => HeroId = Hero?.ClassId;
    }

    /// <summary>One gear slot of a hero (GG-T3818): the piece worn there, Remove, then everything in the bag that fits. A piece opens
    /// its own page (<see cref="EquipItemPage"/>), which is where it is put on.</summary>
    public sealed class EquipSlotPage : EquipPage
    {
        public EquipSlotPage(string heroId, EquipmentSlot slot) : base(heroId, slot) { }

        public override string Id => "equip-slot";
        protected override string PageName => ItemUi.SlotName(Slot);
        protected override IEnumerable<Crumb> Above => new[] { RootCrumb, HeroCrumb, EquipCrumb };

        protected override void BuildPage(VisualElement body)
        {
            var h = Hero;
            if (h == null) return;
            string id = h.ClassId;
            var list = Ui.ListPanel(body, null, out var scroll, "equip-slot-list");
            Ui.TopAligned(scroll); // GG-T3839: a few rows stay together under their heading
            string wornId = Equipment.Equipped(h, Slot);
            if (wornId != null)
            {
                EquipTab.WornRow(C, h, Slot, UiText.Get("equip/worn"), () => App.Router.Push(new EquipItemPage(id, Slot, wornId, worn: true)), list).name = "equip-worn";
                var off = Ui.MenuRow(UiText.Get("equip/remove"), "", () => Done(Equipment.Unequip(C, S, h, Slot), cue: "ui.equip"), list);
                off.name = "equip-remove";
                off.KindIcon(RowKind.Close);
            }
            Ui.Section(UiText.Get("equip/bag", ("slot", ItemUi.SlotName(Slot))), list).name = "equip-bag";
            // GG-T52: the list is by shape only, so a piece the hero owns but can't wear yet stays in it, locked, with the
            // passive that opens it.
            var fits = Equipment.Candidates(C, S, Slot);
            if (fits.Count == 0) Ui.Empty(UiText.Get("equip/no-fit"), list);
            foreach (var item in fits)
            {
                string itemId = item.Id, gate = Equipment.ProficiencyGate(C, h, item);
                var row = ItemUi.Row(item, gate ?? $"×{S.Count(itemId)}", () => App.Router.Push(new EquipItemPage(id, Slot, itemId)), list,
                    gate == null, Equipment.IsMasterwork(S, itemId), rowName: (gate == null ? "equip-ok-" : "equip-locked-") + itemId);
                if (gate != null) RowIcon.Prefix(row.Q<Label>("value"), "chrome-locked");
            }
        }
    }
}
