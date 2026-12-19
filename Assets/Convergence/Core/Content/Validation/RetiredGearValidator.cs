using System.Collections.Generic;

namespace Convergence.Core.Content
{
    /// <summary>GG-T3643: gear for a retired slot (<see cref="GearSlots.IsRetired"/>) keeps its item row so saves load, but no
    /// content source may hand it out again: drop tables (chests open these too), settlement stock, quest, bounty and
    /// milestone rewards, nor a recipe scroll teaching a recipe that makes it (GG-T3648). The Merchant's stock, the Bargain
    /// shelf and the Forge/Enchant lists (<c>Crafting.Recipes</c>) leave it out in code. Part of
    /// <see cref="ContentLoader.Validate"/>.</summary>
    internal static class RetiredGearValidator
    {
        internal static void Validate(ContentDb db, List<string> p)
        {
            void Check(string id, string where)
            {
                if (id == null || !(db.TryItem(id) is ItemDef i)) return;
                if (i.IsRetiredGear) p.Add($"{where}: hands out '{id}', {i.Slot} gear (a retired slot)");
                else if (i.Type == ItemType.RecipeScroll && db.TryRecipe(i.TeachesRecipe) is RecipeDef r && db.TryItem(r.Result) is ItemDef made && made.IsRetiredGear)
                    p.Add($"{where}: hands out '{id}', which teaches '{r.Id}' for {made.Slot} gear (a retired slot)");
            }
            foreach (var d in db.DropTables.Values)
                foreach (var e in d.Entries) Check(e?.Item, $"droptable {d.Id}");
            foreach (var s in db.Settlements.Values)
                foreach (var v in s.Vendors)
                    if (v != null) foreach (var id in v.Inventory) Check(id, $"settlement {s.Id} vendor {v.Id}");
            foreach (var q in db.Quests.Values) Check(q.RewardItem, $"quest {q.Id}");
            foreach (var b in db.Bounties.Values) Check(b.RewardItem, $"bounty {b.Id}");
            foreach (var t in db.Campaign.Themes) Check(t.MilestoneReward, $"theme {t.Id} milestone");
        }
    }
}
