using System;
using System.Collections.Generic;
using static Convergence.Core.Content.ContentLoader;

namespace Convergence.Core.Content
{
    /// <summary>The armor set checks. Part of <see cref="ContentLoader.Validate"/>.</summary>
    internal static class ArmorSetValidator
    {
        internal static void Validate(ContentDb db, List<string> p)
        {
            foreach (var set in db.ArmorSetOrder) ValidateArmorSet(db, set, p);
        }

        /// <summary>Armor sets (GG-T182): four real gear pieces, one per <see cref="GearSlots.Active"/> slot (GG-T3643: Legs is
        /// retired), all the set's weight, no piece in two sets, and bonuses at distinct piece counts between 2 and 4.</summary>
        private static void ValidateArmorSet(ContentDb db, ArmorSetDef set, List<string> p)
        {
            string w = $"armor set {set.Id}";
            if (string.IsNullOrWhiteSpace(set.Name)) p.Add($"{w}: needs a Name");
            if (set.Pieces.Count != GearSlots.Active.Length) p.Add($"{w}: needs exactly {GearSlots.Active.Length} pieces, has {set.Pieces.Count}");
            var slots = new HashSet<EquipmentSlot>();
            foreach (var id in set.Pieces)
            {
                var item = db.TryItem(id);
                if (item == null) { p.Add($"{w}: unknown item '{id}'"); continue; }
                if (item.Type != ItemType.Equipment || item.IsRetiredGear || item.Slot == EquipmentSlot.None) { p.Add($"{w}: '{id}' isn't a Head/Torso/Gloves/Boots piece"); continue; }
                if (!slots.Add(item.Slot)) p.Add($"{w}: two pieces for {item.Slot}");
                if (item.ArmorWeight != set.Weight) p.Add($"{w}: '{id}' is {item.ArmorWeight}, set is {set.Weight}");
                if (db.TryArmorSetOf(id) != set) p.Add($"{w}: '{id}' already belongs to set '{db.TryArmorSetOf(id)?.Id}'");
            }
            var counts = new HashSet<int>();
            foreach (var b in set.Bonuses)
            {
                if (b == null) { p.Add($"{w}: null bonus"); continue; }
                if (b.Pieces < 2 || b.Pieces > GearSlots.Active.Length) p.Add($"{w}: bonus at {b.Pieces} pieces (must be 2-{GearSlots.Active.Length})");
                if (!counts.Add(b.Pieces)) p.Add($"{w}: two bonuses at {b.Pieces} pieces");
            }
            if (set.Bonuses.Count == 0) p.Add($"{w}: has no bonuses");
        }
    }
}
