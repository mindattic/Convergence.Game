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
    // Equip (§24.2, §25.4)
    // ─────────────────────────────────────────────────────────────────────────────

    public static class Equipment
    {
        /// <summary>The five jewelry slots, in the order §24.2's equip screen lists them (GG-T89).</summary>
        public static readonly EquipmentSlot[] JewelrySlots =
        {
            EquipmentSlot.Necklace, EquipmentSlot.Earring1, EquipmentSlot.Earring2, EquipmentSlot.Ring1, EquipmentSlot.Ring2,
        };

        /// <summary>The weapon, then the armor (worn gear that wears and breaks, §24.2).</summary>
        public static readonly EquipmentSlot[] WornSlots = new[] { EquipmentSlot.Weapon }.Concat(BattleEngine.ArmorSlots).ToArray();

        /// <summary>Every slot a hero can wear gear in, in the equip screen's order: Head, Torso, Gloves, Boots (GG-T3632).
        /// <see cref="WornSlots"/> and <see cref="JewelrySlots"/> still name the retired ones so old gear can come off.</summary>
        public static readonly EquipmentSlot[] AllSlots = GearSlots.Active;

        private static bool IsArmorSlot(EquipmentSlot slot) => Array.IndexOf(BattleEngine.ArmorSlots, slot) >= 0;
        private static bool IsJewelrySlot(EquipmentSlot slot) => Array.IndexOf(JewelrySlots, slot) >= 0;

        public static string Equipped(HeroSave h, EquipmentSlot slot)
        {
            if (slot == EquipmentSlot.Weapon) return h.WeaponId;
            if (IsArmorSlot(slot)) return h.Armor.TryGetValue(slot, out var a) ? a?.ItemId : null;
            if (IsJewelrySlot(slot)) return h.Jewelry.TryGetValue(slot, out var id) ? id : null;
            return null;
        }

        /// <summary>The gear score (<c>MetaHeuristics.Score</c>) of what <paramref name="h"/> has in <paramref name="slot"/>, an
        /// empty slot scoring 0: the bar an upgrade there must beat.</summary>
        public static float WornScore(ContentDb c, HeroSave h, EquipmentSlot slot) =>
            Convergence.Core.Bot.MetaHeuristics.Score(c.TryItem(Equipped(h, slot)));

        /// <summary>GG-T3839: what <paramref name="item"/> is worth to this hero, for every piece of advice the player reads
        /// (Auto-equip, the equip lesson, the shop's and forge's upgrade lines): each stat counts by how much the hero's class
        /// grows it beside its best stat, so an Intelligence robe is worth little to a Knight. Vitality counts for everyone and
        /// Luck, which no class grows, counts half. The camp routine keeps the plain <c>MetaHeuristics.Score</c>.</summary>
        public static float ScoreFor(ContentDb c, HeroSave h, ItemDef item)
        {
            if (item == null) return 0f;
            var g = c.TryClass(h?.ClassId)?.Growth;
            float best = g == null ? 0f : Math.Max(g.Strength, Math.Max(g.Vitality, Math.Max(g.Agility, Math.Max(g.Speed, Math.Max(g.Intelligence, g.Wisdom)))));
            if (best <= 0f) return Convergence.Core.Bot.MetaHeuristics.Score(item);
            var s = item.Stats;
            return (s.Strength * g.Strength + s.Vitality * Math.Max(g.Vitality, best * VitalityFloor) + s.Agility * g.Agility + s.Speed * g.Speed
                + s.Intelligence * g.Intelligence + s.Wisdom * g.Wisdom) / best + s.Luck * LuckWeight + item.BaseDamage * 0.5f;
        }
        private const float VitalityFloor = 0.6f, LuckWeight = 0.5f;

        /// <summary>GG-T3839: <see cref="ScoreFor"/> of what the hero has in <paramref name="slot"/>; an empty slot scores 0.</summary>
        public static float WornScoreFor(ContentDb c, HeroSave h, EquipmentSlot slot) => ScoreFor(c, h, c.TryItem(Equipped(h, slot)));

        /// <summary>How far <paramref name="item"/>'s gear score beats what <paramref name="h"/> has in <paramref name="slot"/> when
        /// they can wear it there (<see cref="Fits(ContentDb, HeroSave, ItemDef, EquipmentSlot)"/>); 0 or less is no upgrade.</summary>
        public static float UpgradeFor(ContentDb c, HeroSave h, ItemDef item, EquipmentSlot slot) =>
            Fits(c, h, item, slot) ? ScoreFor(c, h, item) - WornScoreFor(c, h, slot) : 0f;

        /// <summary>The pieces this hero carries into battle (GG-T3228): the weapon in hand, then worn armor and jewelry, in
        /// <see cref="EquipmentSlot"/> order, the order <see cref="AbilitySources.GrantedBy"/> credits a grant.</summary>
        public static List<ItemDef> Held(ContentDb c, HeroSave h)
        {
            var held = new List<ItemDef>();
            foreach (var (_, id) in Worn(h))
                if (c.TryItem(id) is ItemDef item) held.Add(item);
            return held;
        }

        /// <summary>GG-T3332: every filled slot and the item id in it, in <see cref="EquipmentSlot"/> order: the one walk over a
        /// hero's gear, so a new slot kind is seen everywhere at once. Ids need not be known items.</summary>
        public static IEnumerable<(EquipmentSlot Slot, string ItemId)> Worn(HeroSave h)
        {
            if (h == null) yield break;
            foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot)))
                if (slot != EquipmentSlot.None && Equipped(h, slot) is string id) yield return (slot, id);
        }

        /// <summary>The abilities this hero's gear grants, one per ability, with the piece that grants it.</summary>
        public static List<AbilityGrant> Granted(ContentDb c, HeroSave h) => AbilitySources.GrantedBy(c, Held(c, h));

        public static bool Fits(ItemDef item, EquipmentSlot slot)
        {
            if (item == null || item.Type != ItemType.Equipment || GearSlots.IsRetired(slot)) return false;
            if (slot == EquipmentSlot.Earring1 || slot == EquipmentSlot.Earring2) return item.IsEarring;
            if (slot == EquipmentSlot.Ring1 || slot == EquipmentSlot.Ring2) return item.IsRing;
            return item.Slot == slot;
        }

        /// <summary>GG-T52: shape fit (above) plus proficiency — refuses gear <paramref name="h"/> isn't
        /// trained to use. The shape-only overload still drives the Equip screen's bag listing (so a locked
        /// piece the hero owns stays visible with a lock badge instead of disappearing), and bot/shop code
        /// that should never pick gear it can't use calls this one instead.</summary>
        public static bool Fits(ContentDb c, HeroSave h, ItemDef item, EquipmentSlot slot) =>
            Fits(item, slot) && ProficiencyGate(c, h, item) == null;

        /// <summary>Null if <paramref name="h"/> can equip <paramref name="item"/> today; otherwise the name
        /// of the proficiency-unlock passive that would let them (GG-T52) — e.g. "Heavy Armor Proficiency".
        /// Only armor weight is ever gated: <c>WeaponClass</c> went with the weapon slot (GG-T3642).</summary>
        public static string ProficiencyGate(ContentDb c, HeroSave h, ItemDef item)
        {
            if (item == null || item.Type != ItemType.Equipment) return null;
            if (IsArmorSlot(item.Slot))
            {
                if (item.ArmorWeight <= Progression.EffectiveArmorProficiency(c, h)) return null;
                return c.TryAbility("heavy_armor_proficiency")?.Name ?? "Heavy Armor Proficiency";
            }
            return null;
        }

        /// <summary>Everything in the bag that shape-fits this slot (locked gear included, GG-T52) — the Equip
        /// screen's bag listing. Pass <paramref name="h"/> to additionally drop anything the hero isn't
        /// proficient in (bot/shop shopping lists, which should never pick gear it can't wear).</summary>
        public static List<ItemDef> Candidates(ContentDb c, SaveData s, EquipmentSlot slot, HeroSave h = null) =>
            s.Inventory.Where(kv => kv.Value > 0).Select(kv => c.TryItem(kv.Key))
                .Where(i => Fits(i, slot) && (h == null || ProficiencyGate(c, h, i) == null))
                .OrderByDescending(i => i.Rarity).ThenBy(i => i.Name).ToList();

        /// <summary>True if the one owned (unequipped) copy of this item id is a Masterwork roll (§24.6.2, GG-T46).</summary>
        public static bool IsMasterwork(SaveData s, string itemId) =>
            itemId != null && s.Worn.TryGetValue(itemId, out var list) && list.Any(w => w.Mastery > 1f);

        public static Result Equip(ContentDb c, SaveData s, HeroSave h, EquipmentSlot slot, string itemId)
        {
            var item = c.TryItem(itemId);
            if (h != null && h.Domesticated) return Result.Fail(c.Ui("result/a-tamed-monster-wears-no-gear")); // GG-T303
            if (!Fits(item, slot)) return Result.Fail(c.Ui("result/that-doesnt-go-there"));
            var gate = ProficiencyGate(c, h, item);
            if (gate != null) return Result.Fail(c.Ui("result/not-proficient", ("gate", gate)));
            if (s.Count(itemId) < 1) return Result.Fail(c.Ui("result/you-dont-own-that"));
            Unequip(c, s, h, slot);
            if (IsJewelrySlot(slot))
            {
                s.AddItem(itemId, -1);
                h.Jewelry[slot] = itemId;
                return Result.Success(c.Ui("result/equipped", ("name", item.Name)));
            }
            // Fresh copies first; otherwise the best of the worn ones (per-instance durability, US-246).
            var copy = TakeCopy(s, item);
            s.AddItem(itemId, -1);
            if (slot == EquipmentSlot.Weapon) { h.WeaponId = itemId; h.WeaponDurability = copy.Durability; h.WeaponRepairs = copy.Repairs; h.WeaponMastery = copy.Mastery; }
            else h.Armor[slot] = new EquippedArmor { ItemId = itemId, Durability = copy.Durability, Repairs = copy.Repairs, Mastery = copy.Mastery, Enchant = copy.Enchant };
            return Result.Success(c.Ui(copy.Mastery > 1f ? "result/equipped-mastery" : "result/equipped", ("name", item.Name)));
        }

        private static WornGear TakeCopy(SaveData s, ItemDef item)
        {
            s.Worn.TryGetValue(item.Id, out var worn);
            int fresh = s.Count(item.Id) - (worn?.Count ?? 0);
            // An enchanted copy (GG-T179) is put on before a fresh one, so taking a piece off and back on keeps its enchant.
            bool enchanted = worn != null && worn.Any(w => w.Enchant != null);
            if (!enchanted && (fresh > 0 || worn == null || worn.Count == 0)) return new WornGear { Durability = item.Durability, Repairs = 0 };
            worn.Sort((a, b) => { int e = (b.Enchant != null).CompareTo(a.Enchant != null); return e != 0 ? e : b.Durability.CompareTo(a.Durability); });
            var best = worn[0];
            worn.RemoveAt(0);
            if (worn.Count == 0) s.Worn.Remove(item.Id);
            return best;
        }

        /// <summary>Returns the piece to the bag, remembering its wear, repairs and Masterwork roll if it isn't factory-fresh.</summary>
        public static Result Unequip(ContentDb c, SaveData s, HeroSave h, EquipmentSlot slot)
        {
            var id = Equipped(h, slot);
            if (id == null) return Result.Fail(c.Ui("result/nothing-equipped"));
            var item = c.TryItem(id);
            if (IsJewelrySlot(slot))
            {
                s.AddItem(id, 1);
                h.Jewelry.Remove(slot);
                return Result.Success(c.Ui("result/unequipped"));
            }
            int dur = 0, reps = 0; float mastery = 1f; string enchant = null;
            if (slot == EquipmentSlot.Weapon) { dur = h.WeaponDurability; reps = h.WeaponRepairs; mastery = h.WeaponMastery; }
            else if (h.Armor.TryGetValue(slot, out var a)) { dur = a.Durability; reps = a.Repairs; mastery = a.Mastery; enchant = a.Enchant; }
            s.AddItem(id, 1);
            if (item != null && item.Durability > 0 && (dur < item.Durability || reps > 0 || mastery > 1f || enchant != null))
            {
                if (!s.Worn.TryGetValue(id, out var list)) s.Worn[id] = list = new List<WornGear>();
                list.Add(new WornGear { Durability = dur, Repairs = reps, Mastery = mastery, Enchant = enchant });
            }
            if (slot == EquipmentSlot.Weapon) h.ClearWeapon();
            else h.Armor.Remove(slot);
            return Result.Success(c.Ui("result/unequipped"));
        }

        /// <summary>Stat preview: the hero's effective stats if <paramref name="itemId"/> replaced the slot.</summary>
        public static (Stats now, Stats then) Compare(ContentDb c, HeroSave h, EquipmentSlot slot, string itemId)
        {
            var now = Progression.Preview(c, h).Effective;
            // GG-T3334: the whole hero, so "then" differs from "now" only by the slot (a hand-built copy used to drop board
            // stats, true wounds, passives, enchants and wear, showing drops that weren't real).
            // The candidate is previewed as a fresh piece: full durability, no mastery, no enchant.
            var copy = h.Clone();
            int fresh = itemId != null && c.Items.TryGetValue(itemId, out var cand) ? cand.Durability : 0;
            if (slot == EquipmentSlot.Weapon) { copy.WeaponId = itemId; copy.WeaponDurability = fresh; copy.WeaponRepairs = 0; copy.WeaponMastery = 1f; }
            else if (IsJewelrySlot(slot)) copy.Jewelry[slot] = itemId;
            else if (itemId == null) copy.Armor.Remove(slot);
            else copy.Armor[slot] = new EquippedArmor { ItemId = itemId, Durability = fresh, Mastery = 1f };
            return (now, Progression.Preview(c, copy).Effective);
        }

        /// <summary>The armor sets this hero is wearing pieces of, most pieces first (GG-T182, Status/Equip screens).</summary>
        public static List<SetProgress> WornSets(ContentDb c, HeroSave h) =>
            ArmorSets.Progress(c, h.Armor.Values.Where(a => a?.ItemId != null).Select(a => a.ItemId));

        /// <summary>Set progress if <paramref name="itemId"/> (null = empty) replaced whatever is in <paramref name="slot"/>
        /// — the Equip screen's "3/5 → 4/5" preview.</summary>
        public static List<SetProgress> WornSetsWith(ContentDb c, HeroSave h, EquipmentSlot slot, string itemId)
        {
            var ids = h.Armor.Where(kv => kv.Key != slot && kv.Value?.ItemId != null).Select(kv => kv.Value.ItemId).ToList();
            if (itemId != null && IsArmorSlot(slot)) ids.Add(itemId);
            return ArmorSets.Progress(c, ids);
        }
    }
}
