using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    // ─────────────────────────────────────────────────────────────────────────────
    // Party builds: each hero's battle bar (GG-T1044, GG-T1891)
    // ─────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// A Party tab card's build row: the hero's battle loadout (<see cref="HeroSave.Bar"/>, <see cref="Progression.MaxBarSlots"/> abilities, spells or item stacks) as icons at a legible size,
    /// GG-T1891: this replaced a strip of miniature boards whose labels and icons were far under the type and icon floors;
    /// GG-T3634 dropped its Board button with the skill hexagon. The bar cells are read-only; the card around the row opens
    /// the hero (GG-T3820).
    /// </summary>
    internal static class PartyBoards
    {
        public static void Row(ContentDb c, SaveData s, HeroSave h, VisualElement parent)
        {
            var row = Ui.El("row", parent);
            row.name = "party-bar-" + h.ClassId;
            row.style.alignItems = Align.Center;
            row.style.flexWrap = Wrap.Wrap;
            Ui.Margin(row, top: Space.S8);
            int unlocked = Progression.UnlockedSlots(s);
            for (int i = 0; i < Progression.MaxBarSlots; i++)
            {
                // Each slot at the row icon size (docs/ICONS.md): its ability or item, an empty slot the Ability emblem and a
                // locked one the padlock, both dimmed.
                bool open = i < unlocked;
                var entry = open && h.Bar != null && i < h.Bar.Count ? h.Bar[i] : null;
                var cell = Ui.El(null, row);
                cell.pickingMode = PickingMode.Ignore;
                var icon = cell.KindIcon(open ? RowKind.Ability : RowKind.Locked, open ? EntryIcon(c, entry) : null);
                Ui.Margin(icon, right: Space.S8, bottom: Space.S8);
                if (entry == null) icon.style.opacity = Dim.Row;
            }
        }

        private static Texture2D EntryIcon(ContentDb c, string entry)
        {
            if (string.IsNullOrEmpty(entry)) return null;
            if (entry.StartsWith("item:")) return Art.ItemIcon(entry.Substring(5));
            return Art.AbilityIcon(c.TryAbility(entry));
        }
    }
}
