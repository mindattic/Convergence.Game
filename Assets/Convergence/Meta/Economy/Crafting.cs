using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Meta
{
    // ─────────────────────────────────────────────────────────────────────────────
    // Blacksmith & Alchemist crafting (§24.6, §25.2–25.3)
    // ─────────────────────────────────────────────────────────────────────────────

    public static class Crafting
    {
        public const int CraftXp = 15;
        public const int SalvageXp = 8;

        // ── Masterwork variants (§24.6.2, GG-T46) ────────────────────────────────
        /// <summary>Chance a Forge/Upgrade craft rolls Masterwork, before party Luck and station level…</summary>
        public const float MasterworkBaseChance = 0.05f;
        /// <summary>…plus this per point of the active party's combined Luck…</summary>
        public const float MasterworkChancePerLuck = 0.002f;
        /// <summary>…plus this per Blacksmith station level above Apprentice…</summary>
        public const float MasterworkChancePerStationLevel = 0.05f;
        /// <summary>…capped here.</summary>
        public const float MasterworkMaxChance = 0.35f;
        public const float MasterworkStatBonusMin = 0.10f;
        public const float MasterworkStatBonusMax = 0.20f;

        // ── Lucky craft (§24.6.5, GG-T235): a Diamond spent on a Forge craft ─────────────────────
        public const string DiamondId = "mat_diamond";
        /// <summary>Diamonds a lucky craft costs: 50 = $0.50 = 300 g at the exchange (GG-T455), paid through the exchange
        /// (Diamonds first, any shortfall in gold on top of the recipe's own gold).</summary>
        public const int LuckyDiamondCost = 50;
        /// <summary>A lucky craft adds this to the Masterwork chance…</summary>
        public const float LuckyChanceBonus = 0.40f;
        /// <summary>…and lifts the cap to this…</summary>
        public const float LuckyMaxChance = 0.75f;
        /// <summary>…and a lucky Masterwork's stat bonus never rolls below this.</summary>
        public const float LuckyStatBonusMin = 0.15f;

        private static int masterworkSeed = Environment.TickCount;

        public static StationKind StationFor(CraftStation station) => station == CraftStation.Forge ? StationKind.Blacksmith : StationKind.Alchemist;

        public static List<RecipeDef> Recipes(ContentDb c, CraftStation station) =>
            c.Recipes.Values.Where(r => r.Station == station && c.TryItem(r.Result) != null)
                .OrderBy(r => r.BaseItem != null).ThenBy(r => r.Gold).ThenBy(r => c.Item(r.Result).Name).ToList();

        public static bool HasInputs(SaveData s, RecipeDef r) => HasInputs(s, r, r.Inputs);

        private static bool HasInputs(SaveData s, RecipeDef r, List<ItemCount> inputs)
        {
            // GG-T2621: an open request's item is held back (Requests.Spare).
            foreach (var ic in inputs) if (Requests.Spare(s, ic.Item) < ic.Count) return false;
            if (r.BaseItem != null && Requests.Spare(s, r.BaseItem) < 1) return false;
            return true;
        }

        public static bool IsUnlocked(SaveData s, RecipeDef r) => StationProgress.IsUnlocked(s, StationFor(r.Station), r.Tier);

        /// <summary>The recipe is open to craft: the station's skill tier (§24.6.1) and its facility's material tier
        /// (§25.12.2, GG-T432) both reach it. Inputs and gold are separate checks.</summary>
        public static bool CanMake(ContentDb c, SaveData s, RecipeDef r) => IsUnlocked(s, r) && Facilities.Allows(c, s, r);

        /// <summary>The recipe can be made right now: <see cref="CanMake"/> (unlocked recipes are discovered,
        /// <see cref="RecipeDiscovery.IsDiscovered"/>), its armor is open (<see cref="Forging.ArmorOpen"/>), the inputs are
        /// spare and the gold is there.</summary>
        public static bool CanCraftNow(ContentDb c, SaveData s, RecipeDef r) =>
            CanMake(c, s, r) && Forging.ArmorOpen(c, s, r) && CanAffordNow(s, r);

        /// <summary>The recipe's inputs are spare and its gold is there.</summary>
        public static bool CanAffordNow(SaveData s, RecipeDef r) => HasInputs(s, r) && s.Gold >= r.Gold;

        private static float PartyLuck(ContentDb c, SaveData s)
        {
            float luck = 0f;
            foreach (var id in s.Party)
            {
                var h = s.Hero(id);
                var def = h != null ? c.TryClass(h.ClassId) : null;
                if (def != null) luck += Formulas.StatsAtLevel(def, Progression.Level(h)).Luck;
            }
            return luck;
        }

        /// <summary>Chance this save's next Forge/Upgrade craft rolls a Masterwork result (party Luck + Blacksmith level).</summary>
        public static float MasterworkChance(ContentDb c, SaveData s, bool lucky = false)
        {
            int stationLevel = StationProgress.Level(s, StationKind.Blacksmith);
            float chance = MasterworkBaseChance + PartyLuck(c, s) * MasterworkChancePerLuck + (stationLevel - 1) * MasterworkChancePerStationLevel;
            if (lucky) return MathUtil.Clamp(chance + LuckyChanceBonus, 0f, LuckyMaxChance);
            return MathUtil.Clamp(chance, 0f, MasterworkMaxChance);
        }

        /// <summary>The lucky craft's odds, disclosed before purchase (GG-T503): this save's Masterwork chance without the
        /// Diamond and with it — <see cref="MasterworkChance"/>, the very function <see cref="Craft"/> rolls against.</summary>
        public static (float plain, float lucky) MasterworkOdds(ContentDb c, SaveData s) =>
            (MasterworkChance(c, s), MasterworkChance(c, s, lucky: true));

        /// <summary>"Masterwork chance: 15% without Shards, 55% with them" for the forge's lucky-craft window (GG-T568).</summary>
        public static string LuckyOddsLine(ContentDb c, SaveData s)
        {
            var (plain, lucky) = MasterworkOdds(c, s);
            return c.Ui("craft/masterwork-odds", ("plain", RulesText.Pct1(plain)), ("shards", ShardText.Plural), ("lucky", RulesText.Pct1(lucky)));
        }

        /// <summary>A lucky craft fits this recipe: a Forge recipe whose result can roll Masterwork.</summary>
        public static bool LuckyEligible(ContentDb c, RecipeDef r) =>
            r != null && r.Station == CraftStation.Forge && r.ResultCount == 1 && c.TryItem(r.Result) is ItemDef it && MasterworkEligible(it);

        /// <summary>A lucky craft is on offer: an eligible recipe, and <see cref="LuckyDiamondCost"/> Diamonds payable (in
        /// Diamonds, or gold through the exchange beyond the recipe's own gold), where paid random items are sold
        /// (<see cref="LootBoxPolicy.AllowsLuckyCraft"/>, GG-T1433).</summary>
        public static bool CanLucky(ContentDb c, SaveData s, RecipeDef r) =>
            LuckyEligible(c, r) && LootBoxPolicy.AllowsLuckyCraft(c).Ok && DiamondExchange.CanPay(c, s, LuckyDiamondCost, r.Gold).Ok;

        private static bool MasterworkEligible(ItemDef item) =>
            item.Type == ItemType.Equipment && item.Durability > 0 && (item.Slot == EquipmentSlot.Weapon || Array.IndexOf(BattleEngine.ArmorSlots, item.Slot) >= 0);

        /// <summary>Whether this recipe has a reagent-quality variant (GG-T45) and the player holds its
        /// higher-rarity inputs — e.g. a Pure Slime Gel in place of a plain one brews a Greater Healing Potion.</summary>
        public static bool HasPotencyInputs(SaveData s, RecipeDef r) => r.PotencyResult != null && HasInputs(s, r, r.PotencyInputs);

        /// <summary>GG-T3087: the balance <c>craft.station</c> of a recipe (an Alchemy recipe is a brew).</summary>
        static string CraftStationId(RecipeDef r) =>
            r.Station == CraftStation.Forge ? "forge" : r.Station == CraftStation.Enchant ? "enchant" : "brew";

        public static Result Craft(ContentDb c, SaveData s, RecipeDef r, bool potency = false, Rng rng = null, bool lucky = false)
        {
            if (!IsUnlocked(s, r)) return Result.Fail(c.Ui("result/requires", ("rank", StationProgress.TierName(r.Tier))));
            if (!Facilities.Allows(c, s, r)) return Result.Fail(c.Ui("result/needs", ("name", Facilities.NeededName(c, r))));
            if (!Forging.ArmorOpen(c, s, r)) return Result.Fail(c.Ui("forge/armor-locked"));
            if (potency && r.PotencyResult == null) return Result.Fail(c.Ui("result/no-greater-version"));
            if (lucky && (potency || !LuckyEligible(c, r))) return Result.Fail(c.Ui("result/no-lucky-craft-for-this-recipe"));
            if (lucky && LootBoxPolicy.AllowsLuckyCraft(c) is var luckyAllowed && !luckyAllowed.Ok) return luckyAllowed;
            if (lucky && DiamondExchange.CanPay(c, s, LuckyDiamondCost, r.Gold) is var luckyPay && !luckyPay.Ok) return luckyPay;
            var inputs = potency ? r.PotencyInputs : r.Inputs;
            var resultId = potency ? r.PotencyResult : r.Result;
            var resultCount = potency ? r.PotencyResultCount : r.ResultCount;
            if (Purse.CanPay(c, s, r.Gold) is var gold && !gold.Ok) return gold;
            if (!HasInputs(s, r, inputs)) return Result.Fail(c.Ui("result/missing-materials"));
            var result = c.Item(resultId);
            if (s.Count(result.Id) + resultCount > result.MaxStack) return Result.Fail(c.Ui("result/cant-carry-more"));
            // The chance is fixed before anything changes (GG-T503): the craft's own station XP must not move the odds the
            // player was shown.
            float masterworkChance = MasterworkChance(c, s, lucky);
            if (lucky && !DiamondExchange.Pay(c, s, LuckyDiamondCost, r.Gold).Ok) return Result.Fail(c.Ui("result/shards-short-lucky", ("shards", ShardText.Plural)));
            s.Gold -= r.Gold;
            BalanceLog.GoldSpent(c, s, r.Gold, "craft", r.Id);
            foreach (var ic in inputs) s.AddItem(ic.Item, -ic.Count);
            if (r.BaseItem != null) s.AddItem(r.BaseItem, -1);
            s.AddItem(result.Id, resultCount);
            s.CraftedRecipes?.Add(r.Id); // GG-T538: a recipe once made stays in its station's list
            StationProgress.Gain(s, StationFor(r.Station), CraftXp);
            bool masterwork = false;
            if (!potency && r.Station == CraftStation.Forge && resultCount == 1 && MasterworkEligible(result))
            {
                rng ??= new Rng(masterworkSeed++);
                if (rng.Chance(masterworkChance))
                {
                    masterwork = true;
                    float mastery = rng.Range(1f + (lucky ? LuckyStatBonusMin : MasterworkStatBonusMin), 1f + MasterworkStatBonusMax);
                    int durability = (int)Math.Round(result.Durability * BattleConfig.MasterworkDurabilityMultiplier);
                    if (!s.Worn.TryGetValue(result.Id, out var list)) s.Worn[result.Id] = list = new List<WornGear>();
                    list.Add(new WornGear { Durability = durability, Repairs = 0, Mastery = mastery });
                }
            }
            if (BalanceLog.Enabled)
            {
                var used = new Dictionary<string, int>();
                foreach (var ic in inputs) { used.TryGetValue(ic.Item, out var n); used[ic.Item] = n + ic.Count; }
                if (r.BaseItem != null) { used.TryGetValue(r.BaseItem, out var n); used[r.BaseItem] = n + 1; }
                BalanceLog.Craft(c, s, CraftStationId(r), r.Id, result.Id, resultCount, r.Tier, used, r.Gold,
                    lucky ? LuckyDiamondCost : 0, potency, lucky, masterwork);
            }
            if (lucky && !masterwork) return Result.Success(c.Ui("result/made-unlucky", ("name", result.Name), ("shards", ShardText.Plural)));
            return Result.Success(c.Ui(masterwork ? "result/made-masterwork" : "result/made", ("name", result.Name)));
        }

        /// <summary>Junk..Legendary materials for any armor piece (Head/Torso/Legs/Gloves/Boots) without its own
        /// Forge recipe (GG-T89, extends GG-T42's fallback table to five slots instead of one).</summary>
        private static readonly (string Item, int Count)[][] ArmorFallbackTiers =
        {
            new[] { ("mat_tattered_cloth", 1) },
            new[] { ("mat_leather", 2), ("mat_cloth", 1) },
            new[] { ("mat_leather", 3), ("mat_arcane_dust", 1) },
            new[] { ("mat_troll_hide", 2), ("mat_leather", 2) },
            new[] { ("mat_demon_shard", 2), ("mat_troll_hide", 2) },
            new[] { ("mat_dragon_scale", 1), ("mat_demon_shard", 1) },
        };

        /// <summary>Junk..Legendary materials for any jewelry piece (Necklace/Earring/Ring) without its own recipe.</summary>
        private static readonly (string Item, int Count)[][] JewelryFallbackTiers =
        {
            new[] { ("mat_cracked_fang", 1) },
            new[] { ("mat_iron_ore", 1), ("mat_undead_bone", 1) },
            new[] { ("mat_arcane_dust", 2) },
            new[] { ("mat_naga_scale", 1), ("mat_arcane_dust", 1) },
            new[] { ("mat_ghost_ectoplasm", 2) },
            new[] { ("mat_dragon_scale", 1) },
        };

        /// <summary>Pieces without a base Forge recipe (upgrades, enchants, jewelry) fall back to a flat
        /// materials-by-type-and-rarity table, so every equipment piece is salvageable (GG-T42).</summary>
        private static readonly Dictionary<(EquipmentSlot Slot, ItemRarity Rarity), (string Item, int Count)[]> FallbackSalvage = BuildFallbackSalvage();

        private static Dictionary<(EquipmentSlot, ItemRarity), (string, int)[]> BuildFallbackSalvage()
        {
            var map = new Dictionary<(EquipmentSlot, ItemRarity), (string, int)[]>
            {
                [(EquipmentSlot.Weapon, ItemRarity.Junk)] = new[] { ("mat_broken_blade", 1) },
                [(EquipmentSlot.Weapon, ItemRarity.Common)] = new[] { ("mat_iron_ore", 2), ("mat_wood_plank", 1) },
                [(EquipmentSlot.Weapon, ItemRarity.Uncommon)] = new[] { ("mat_iron_ore", 3), ("mat_arcane_dust", 1) },
                [(EquipmentSlot.Weapon, ItemRarity.Rare)] = new[] { ("mat_iron_ore", 4), ("mat_arcane_dust", 2) },
                [(EquipmentSlot.Weapon, ItemRarity.Epic)] = new[] { ("mat_demon_shard", 2), ("mat_arcane_dust", 2) },
                [(EquipmentSlot.Weapon, ItemRarity.Legendary)] = new[] { ("mat_dragon_scale", 1), ("mat_demon_shard", 2) },
            };
            var rarities = (ItemRarity[])Enum.GetValues(typeof(ItemRarity)); // declared order: Junk..Legendary
            void Fill(EquipmentSlot slot, (string, int)[][] tiers)
            {
                for (int i = 0; i < rarities.Length && i < tiers.Length; i++) map[(slot, rarities[i])] = tiers[i];
            }
            foreach (var slot in BattleEngine.ArmorSlots) Fill(slot, ArmorFallbackTiers);
            // Only the canonical instance of each multi-slot jewelry category needs an entry (see the
            // bucket redirect in FullSalvageYield below) — Necklace has just the one slot either way.
            foreach (var slot in new[] { EquipmentSlot.Necklace, EquipmentSlot.Earring1, EquipmentSlot.Ring1 }) Fill(slot, JewelryFallbackTiers);
            return map;
        }

        private static List<ItemCount> FullSalvageYield(ContentDb c, ItemDef item)
        {
            var recipe = c.Recipes.Values.FirstOrDefault(r => r.Result == item.Id && r.Station == CraftStation.Forge && r.BaseItem == null);
            if (recipe != null)
                return recipe.Inputs.Select(ic => new ItemCount { Item = ic.Item, Count = Math.Max(1, ic.Count / 2) }).ToList();
            var bucket = item.Slot == EquipmentSlot.Earring2 ? EquipmentSlot.Earring1 : item.Slot == EquipmentSlot.Ring2 ? EquipmentSlot.Ring1 : item.Slot;
            if (!FallbackSalvage.TryGetValue((bucket, item.Rarity), out var fallback)) return new List<ItemCount>();
            return fallback.Select(f => new ItemCount { Item = f.Item, Count = f.Count }).ToList();
        }

        /// <summary>Salvage yield for a piece at <paramref name="durability"/> out of its max: a near-dead or
        /// Broken item returns proportionally less (floor), but never less than 1 of the cheapest input (GG-T42).</summary>
        public static List<ItemCount> SalvageYield(ContentDb c, ItemDef item, int durability)
        {
            var full = FullSalvageYield(c, item);
            if (full.Count == 0 || item.Durability <= 0) return full;
            float frac = MathUtil.Clamp01((float)durability / item.Durability);
            var scaled = full.Select(ic => new ItemCount { Item = ic.Item, Count = (int)Math.Floor(ic.Count * frac) })
                .Where(ic => ic.Count > 0).ToList();
            if (scaled.Count == 0)
            {
                var cheapest = full.OrderBy(ic => c.TryItem(ic.Item)?.BaseCost ?? int.MaxValue).First();
                scaled.Add(new ItemCount { Item = cheapest.Item, Count = 1 });
            }
            return scaled;
        }

        /// <summary>GG-T2584: what an upgrade recipe would throw away with its base item: null when a plain copy goes
        /// (a fresh or unremarkable worn one), else a short phrase such as "enchant" or "Masterwork finish" for the
        /// copy <see cref="SaveData.AddItem"/> would remove because every bag copy is special.</summary>
        public static string UpgradeLoss(ContentDb c, SaveData s, RecipeDef r)
        {
            if (r?.BaseItem == null || s == null || s.Count(r.BaseItem) < 1) return null;
            if (!s.Worn.TryGetValue(r.BaseItem, out var worn) || worn.Count < s.Count(r.BaseItem)) return null;
            var order = worn.ToList();
            order.Sort((a, b) => { int e = (b.Enchant != null).CompareTo(a.Enchant != null); return e != 0 ? e : b.Durability.CompareTo(a.Durability); });
            var gone = order[order.Count - 1];
            if (gone.Enchant != null) return c.Ui(gone.Mastery > 1f ? "craft/loss/enchant-masterwork" : "craft/loss/enchant");
            return gone.Mastery > 1f ? c.Ui("craft/loss/masterwork") : null;
        }

        /// <summary>Preview of what salvaging the bag's worst (most-worn) copy of this item would yield, without consuming it.</summary>
        public static List<ItemCount> SalvagePreview(ContentDb c, SaveData s, string itemId)
        {
            var item = c.TryItem(itemId);
            return item == null ? new List<ItemCount>() : SalvageYield(c, item, PeekWorstDurability(s, item));
        }

        /// <summary>GG-T2583: which bag copy salvage eats: the most-worn plain tracked copy, else a factory-fresh one,
        /// else the most-worn Masterwork, and an enchanted copy only when nothing else is left (the same "best kept
        /// last" rule as selling and <see cref="SaveData.AddItem"/>). Returns the <see cref="SaveData.Worn"/> index,
        /// or -1 for a fresh copy.</summary>
        private static int WorstCopy(SaveData s, ItemDef item)
        {
            if (!s.Worn.TryGetValue(item.Id, out var worn) || worn.Count == 0) return -1;
            int Pick(System.Func<WornGear, bool> ok)
            {
                int idx = -1;
                for (int i = 0; i < worn.Count; i++)
                    if (ok(worn[i]) && (idx < 0 || worn[i].Durability < worn[idx].Durability)) idx = i;
                return idx;
            }
            int plain = Pick(w => w.Enchant == null && w.Mastery <= 1f);
            if (plain >= 0) return plain;
            if (s.Count(item.Id) > worn.Count) return -1;
            int master = Pick(w => w.Enchant == null);
            return master >= 0 ? master : Pick(w => true);
        }

        private static int PeekWorstDurability(SaveData s, ItemDef item)
        {
            if (item.Durability <= 0) return item.Durability;
            int i = WorstCopy(s, item);
            return i < 0 ? item.Durability : s.Worn[item.Id][i].Durability;
        }

        /// <summary>Removes and returns the durability of the copy <see cref="WorstCopy"/> picks (full durability
        /// for a fresh copy, whose removal is left to the caller's <c>AddItem(-1)</c>).</summary>
        private static int TakeWorstDurability(SaveData s, ItemDef item)
        {
            if (item.Durability <= 0) return item.Durability;
            int idx = WorstCopy(s, item);
            if (idx < 0) return item.Durability;
            var worn = s.Worn[item.Id];
            int dur = worn[idx].Durability;
            worn.RemoveAt(idx);
            if (worn.Count == 0) s.Worn.Remove(item.Id);
            return dur;
        }

        /// <summary>GG-T2585: true when every material in <paramref name="yield"/> fits under its MaxStack, so salvage
        /// never pushes a stack past its cap (the same rule as a craft's result, "Can't carry more").</summary>
        private static bool RoomFor(ContentDb c, SaveData s, List<ItemCount> yield)
        {
            foreach (var g in yield.GroupBy(ic => ic.Item))
            {
                var it = c.TryItem(g.Key);
                if (it != null && it.MaxStack > 0 && s.Count(g.Key) + g.Sum(ic => ic.Count) > it.MaxStack) return false;
            }
            return true;
        }

        /// <summary>Salvages one bag copy of <paramref name="itemId"/> — the worst (most-worn) tracked copy first.</summary>
        public static Result Salvage(ContentDb c, SaveData s, string itemId)
        {
            var item = c.TryItem(itemId);
            if (item == null || s.Count(itemId) < 1) return Result.Fail(c.Ui("result/nothing-to-salvage"));
            // Peek first: a failed salvage must not consume the copy's tracked wear (it would silently turn fresh).
            var yield = CaravanUpgrades.LedgerYield(c, s, SalvageYield(c, item, PeekWorstDurability(s, item)));
            if (yield.Count == 0) return Result.Fail(c.Ui("result/cant-be-salvaged"));
            if (!RoomFor(c, s, yield)) return Result.Fail(c.Ui("result/cant-carry-more")); // GG-T2585
            TakeWorstDurability(s, item);
            s.AddItem(itemId, -1);
            foreach (var ic in yield) s.AddItem(ic.Item, ic.Count);
            StationProgress.Gain(s, StationKind.Blacksmith, SalvageXp);
            return Result.Success(c.Ui("result/salvaged", ("name", item.Name)));
        }

        /// <summary>Salvages a hero's currently equipped weapon/armor directly (the "Salvage instead" offer on
        /// an uneconomical repair, §25.2) — the piece is destroyed, not returned to the bag (GG-T42).</summary>
        public static Result SalvageEquipped(ContentDb c, SaveData s, HeroSave h, EquipmentSlot slot)
        {
            var itemId = Equipment.Equipped(h, slot);
            var item = itemId != null ? c.TryItem(itemId) : null;
            if (item == null) return Result.Fail(c.Ui("result/nothing-equipped"));
            int durability = slot == EquipmentSlot.Weapon ? h.WeaponDurability : h.Armor.TryGetValue(slot, out var ap) ? ap.Durability : 0;
            var yield = CaravanUpgrades.LedgerYield(c, s, SalvageYield(c, item, durability));
            if (yield.Count == 0) return Result.Fail(c.Ui("result/cant-be-salvaged"));
            if (!RoomFor(c, s, yield)) return Result.Fail(c.Ui("result/cant-carry-more")); // GG-T2585
            switch (slot)
            {
                case EquipmentSlot.Weapon: h.ClearWeapon(); break;
                case var armorSlot when Array.IndexOf(BattleEngine.ArmorSlots, armorSlot) >= 0: h.Armor.Remove(armorSlot); break;
                default: return Result.Fail(c.Ui("result/cant-be-salvaged"));
            }
            foreach (var ic in yield) s.AddItem(ic.Item, ic.Count);
            StationProgress.Gain(s, StationKind.Blacksmith, SalvageXp);
            return Result.Success(c.Ui("result/salvaged", ("name", item.Name)));
        }

        /// <summary>Preview of what salvaging one Broken fragment of <paramref name="itemId"/> would yield
        /// (durability 0 — the floor: 1 of the cheapest input) (GG-T41).</summary>
        public static List<ItemCount> SalvageBrokenPreview(ContentDb c, string itemId)
        {
            var item = c.TryItem(itemId);
            return item == null ? new List<ItemCount>() : SalvageYield(c, item, 0);
        }

        /// <summary><see cref="SalvageBrokenPreview(ContentDb, string)"/> with this save's Quartermaster's Ledger bonus (GG-T75).</summary>
        public static List<ItemCount> SalvageBrokenPreview(ContentDb c, SaveData s, string itemId) =>
            CaravanUpgrades.LedgerYield(c, s, SalvageBrokenPreview(c, itemId));

        /// <summary>Scraps one Broken fragment of <paramref name="itemId"/> for materials — Broken pieces
        /// can't be equipped or repaired, so salvage is their only use (GG-T41).</summary>
        public static Result SalvageBroken(ContentDb c, SaveData s, string itemId)
        {
            var item = c.TryItem(itemId);
            if (item == null || s.BrokenCount(itemId) < 1) return Result.Fail(c.Ui("result/nothing-to-salvage"));
            var yield = CaravanUpgrades.LedgerYield(c, s, SalvageYield(c, item, 0));
            if (yield.Count == 0) return Result.Fail(c.Ui("result/cant-be-salvaged"));
            if (!RoomFor(c, s, yield)) return Result.Fail(c.Ui("result/cant-carry-more")); // GG-T2585
            s.AddBroken(itemId, -1);
            foreach (var ic in yield) s.AddItem(ic.Item, ic.Count);
            StationProgress.Gain(s, StationKind.Blacksmith, SalvageXp);
            return Result.Success(c.Ui("result/salvaged-broken", ("name", item.Name)));
        }
    }
}
