using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>GG-T3630 (RESOURCE_REWORK decision 8, owner 2026-12-19: "items are in stacks to be used until gone"): a
    /// consumable is owned as stacks. <see cref="SaveData.Inventory"/> counts an item's stacks and <see cref="SaveData.ItemUses"/>
    /// lists the uses left of each part-used one; any other stack is full (<see cref="ItemDef.StackSize"/>). A stack is
    /// spent one use at a time until it is gone; stacks never merge, top up or restock. Selling pays its share of uses left.</summary>
    public static class ItemStacks
    {
        /// <summary>The <see cref="SaveData.ItemFormat"/> of a save whose bag counts stacks.</summary>
        public const int Format = 1;

        /// <summary>Uses left of every stack of <paramref name="itemId"/>, most-spent first; empty when none is owned.</summary>
        public static List<int> Of(ContentDb c, SaveData s, string itemId) => Of(c?.TryItem(itemId), s);

        /// <summary>Uses left of every stack of <paramref name="item"/>, most-spent first.</summary>
        public static List<int> Of(ItemDef item, SaveData s)
        {
            int n = item == null ? 0 : s?.Count(item.Id) ?? 0;
            var list = new List<int>();
            if (item == null || n <= 0) return list;
            if (s.ItemUses != null && s.ItemUses.TryGetValue(item.Id, out var part))
                list.AddRange(part.Where(u => u > 0 && u < item.StackSize).OrderByDescending(u => u).Take(n).OrderBy(u => u));
            while (list.Count < n) list.Add(item.StackSize);
            return list;
        }

        /// <summary>Uses left in all of <paramref name="itemId"/>'s stacks together.</summary>
        public static int UsesLeft(ContentDb c, SaveData s, string itemId) => Of(c, s, itemId).Sum();

        /// <summary>One stack of <paramref name="itemId"/> with <paramref name="from"/> uses left now has <paramref name="to"/>;
        /// at 0 it is gone. False when no such stack is owned or <paramref name="to"/> isn't below <paramref name="from"/>
        /// (a stack never refills).</summary>
        public static bool Spend(ContentDb c, SaveData s, string itemId, int from, int to)
        {
            var item = c?.TryItem(itemId);
            if (item == null || !item.IsStack || to >= from || to < 0 || !Of(c, s, item.Id).Contains(from)) return false;
            s.ItemUses ??= new Dictionary<string, List<int>>();
            if (!s.ItemUses.TryGetValue(item.Id, out var part)) s.ItemUses[item.Id] = part = new List<int>();
            if (from < item.StackSize) part.Remove(from);
            if (to > 0) part.Add(to);
            else Inventory(s, item.Id, -1);
            if (part.Count == 0) s.ItemUses.Remove(item.Id);
            return true;
        }

        /// <summary>GG-T3656: one use out of the bag, from the most-spent stack (a stack item) or one copy (any other); false when
        /// none is owned.</summary>
        public static bool UseOne(ContentDb c, SaveData s, string itemId)
        {
            var item = c?.TryItem(itemId);
            if (item == null || s.Count(item.Id) < 1) return false;
            if (!item.IsStack) { s.AddItem(item.Id, -1); return true; }
            int from = Of(item, s)[0];
            return Spend(c, s, item.Id, from, from - 1);
        }

        /// <summary>GG-T3656: what selling <paramref name="n"/> stacks of <paramref name="i"/> fetches. The bag gives up its most-spent
        /// stacks first (<see cref="SaveData.AddItem"/>), each at its own <see cref="SellPrice(ItemDef, int)"/>.</summary>
        public static int SellValue(SaveData s, ItemDef i, int n) => Of(i, s).Take(Math.Max(0, n)).Sum(u => SellPrice(i, u));

        /// <summary>Takes one stack with <paramref name="usesLeft"/> out of the bag (sold, given); false when none is owned.</summary>
        public static bool Remove(ContentDb c, SaveData s, string itemId, int usesLeft)
        {
            var item = c?.TryItem(itemId);
            if (item == null || !item.IsStack || !Of(c, s, item.Id).Contains(usesLeft)) return false;
            if (usesLeft < item.StackSize && s.ItemUses != null && s.ItemUses.TryGetValue(item.Id, out var part))
            {
                part.Remove(usesLeft);
                if (part.Count == 0) s.ItemUses.Remove(item.Id);
            }
            Inventory(s, item.Id, -1);
            return true;
        }

        /// <summary>What the Merchant pays for a stack with <paramref name="usesLeft"/>: floor(<see cref="Shop.SellPrice"/> x
        /// usesLeft / <see cref="ItemDef.StackSize"/>), at least 1, so a 1/3 is worth a third and buying to resell loses half.
        /// A non-stack item fetches its <see cref="Shop.SellPrice"/>.</summary>
        public static int SellPrice(ItemDef i, int usesLeft)
        {
            int unit = Shop.SellPrice(i);
            if (unit <= 0 || !i.IsStack || usesLeft >= i.StackSize) return unit;
            return Math.Max(1, (int)((long)unit * Math.Max(0, usesLeft) / i.StackSize));
        }

        /// <summary>GG-T3656: gives each "item:&lt;id&gt;" slot on the party's bars one owned stack of its own, most-spent first in
        /// party order ("item:&lt;id&gt;:&lt;uses&gt;:&lt;size&gt;", 0 uses when none is left), so a slot's charges are that stack's uses.</summary>
        public static void ForBattle(ContentDb c, SaveData s, IEnumerable<HeroSpec> party)
        {
            var pools = new Dictionary<string, Queue<int>>(StringComparer.OrdinalIgnoreCase);
            foreach (var spec in party)
                for (int i = 0; i < spec.Bar.Count; i++)
                {
                    var item = BarItem(c, spec.Bar[i]);
                    if (item == null) continue;
                    if (!pools.TryGetValue(item.Id, out var pool)) pools[item.Id] = pool = new Queue<int>(Of(c, s, item.Id));
                    spec.Bar[i] = $"item:{item.Id}:{(pool.Count > 0 ? pool.Dequeue() : 0)}:{item.StackSize}";
                }
        }

        /// <summary>GG-T3656: after a battle, each party hero's owned stack is spent from its start uses to what is left; a
        /// stack used up leaves the bag and empties that hero's bar slot.</summary>
        public static void AfterBattle(ContentDb c, SaveData s, BattleState battle)
        {
            foreach (var u in battle.Units)
            {
                if (!u.IsHero || u.IsGuest || u.IsVisitor || !(s.Hero(u.Def.Id) is HeroSave h)) continue;
                for (int i = 0; i < u.Bar.Count; i++)
                {
                    var slot = u.Bar[i];
                    if (!slot.IsItem || slot.IsGranted || !slot.FromInventory || slot.StackUses <= 0 || slot.Charges >= slot.StackUses) continue;
                    if (!Spend(c, s, slot.ItemId, slot.StackUses, Math.Max(0, slot.Charges)) || slot.Charges > 0) continue;
                    if (i < h.Bar.Count && BarItem(c, h.Bar[i])?.Id == slot.ItemId) h.Bar[i] = null;
                }
            }
        }

        /// <summary>Uses of a non-stack item spent in battle, taken from the bag one by one as before.</summary>
        public static void SpendLoose(ContentDb c, SaveData s, Dictionary<string, int> consumed)
        {
            foreach (var kv in consumed)
                if (c.TryItem(kv.Key)?.IsStack != true) s.AddItem(kv.Key, -kv.Value);
        }

        private static ItemDef BarItem(ContentDb c, string entry)
        {
            if (entry == null || !entry.StartsWith("item:", StringComparison.Ordinal)) return null;
            var parts = entry.Split(':');
            if (parts.Length != 2) return null;
            var item = c.TryItem(parts[1]);
            return item != null && item.IsStack ? item : null;
        }

        /// <summary>The save migration (fix what is broken): a bag written before stacks held N uses of a consumable, which
        /// become floor(N / StackSize) full stacks plus one stack of the rest (7 potions of 3: 3, 3 and 1). Runs once, when
        /// <see cref="SaveData.ItemFormat"/> is below <see cref="Format"/>; never throws.</summary>
        public static void Migrate(ContentDb c, SaveData s)
        {
            if (s == null || c == null) return;
            CashRetired(s);
            if (s.ItemFormat >= Format) return;
            s.Inventory ??= new Dictionary<string, int>();
            s.ItemUses ??= new Dictionary<string, List<int>>();
            foreach (var kv in s.Inventory.ToList())
            {
                var item = c.TryItem(kv.Key);
                if (item == null || !item.IsStack || kv.Value <= 0) continue;
                int size = item.StackSize, full = kv.Value / size, rest = kv.Value % size;
                s.Inventory[kv.Key] = full + (rest > 0 ? 1 : 0);
                s.ItemUses.Remove(kv.Key);
                if (rest > 0) s.ItemUses[kv.Key] = new List<int> { rest };
            }
            s.ItemFormat = Format;
        }

        /// <summary>GG-T3725: two materials nothing hands out or asks for any more. Their rows stay so an old bag loads, and a
        /// copy still held turns into what replaced it: a Broken Aura Orb into a ruin find's Dust
        /// (<see cref="AbilityCurrencyRewards.HalcyonFindDust"/>, GG-T1811), a Ticket fragment into the summon counter.</summary>
        public const string RetiredOrb = "mat_broken_mana_orb", RetiredFragment = "mat_ticket_fragment";

        private static void CashRetired(SaveData s)
        {
            if (s.Inventory == null) return;
            if (s.Inventory.TryGetValue(RetiredOrb, out int orbs))
            {
                s.Inventory.Remove(RetiredOrb);
                if (orbs > 0) s.AddItem(DustEconomy.DustId, orbs * AbilityCurrencyRewards.HalcyonFindDust);
            }
            if (!s.Inventory.TryGetValue(RetiredFragment, out int fragments)) return;
            s.Inventory.Remove(RetiredFragment);
            if (fragments <= 0) return;
            s.Summon ??= new SummonState();
            s.Summon.Fragments += fragments;
            SummonTickets.Earn(s, s.Summon.Fragments / Gacha.FragmentsPerTicket);
            s.Summon.Fragments %= Gacha.FragmentsPerTicket;
        }

        private static void Inventory(SaveData s, string itemId, int n)
        {
            int v = s.Count(itemId) + n;
            if (v <= 0) s.Inventory.Remove(itemId); else s.Inventory[itemId] = v;
            if (s.ItemUses != null && s.ItemUses.TryGetValue(itemId, out var part))
            {
                part.Sort();
                while (part.Count > Math.Max(0, v)) part.RemoveAt(0);
                if (part.Count == 0) s.ItemUses.Remove(itemId);
            }
        }
    }
}
