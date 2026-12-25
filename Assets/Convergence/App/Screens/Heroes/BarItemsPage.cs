using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>Heroes, a hero, Abilities, Items (GG-T3819): the bag's battle items, each going into the picked bar slot.</summary>
    public sealed class BarItemsPage : BarPickPage
    {
        public BarItemsPage(string heroId, int slot) : base(heroId, slot) { }

        public override string Id => "ability-items";
        protected override string PageName => UiText.Get("abilities/tab/items");

        internal static List<ItemDef> InBag(ContentDb c, SaveData s) =>
            s.Inventory.Where(kv => kv.Value > 0).Select(kv => c.TryItem(kv.Key)).Where(i => i != null && i.Type == ItemType.Consumable).ToList();

        protected override void Picks(HeroSave h, VisualElement list)
        {
            var items = InBag(C, S);
            if (items.Count == 0) Ui.Empty(UiText.Get("abilities/no-items"), list);
            foreach (var item in items)
            {
                string id = item.Id;
                ItemUi.Row(item, ItemUi.Owned(item, S), () => Put("item:" + id), list, SlotOpen, rowName: "item-" + id);
            }
        }
    }
}
