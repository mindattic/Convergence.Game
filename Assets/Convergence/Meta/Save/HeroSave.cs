using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Meta
{
    public sealed class HeroSave
    {
        public string ClassId;
        public int TotalXp;
        /// <summary>Current HP; 0 = full (wounds carry between battles, §15.1).</summary>
        public int Hp;

        /// <summary>Back to full HP (<see cref="Hp"/> = 0).</summary>
        public void FullHeal() => Hp = 0;
        /// <summary>GG-T2685 (BIBLE §34.7): true wounds this hero carries, each taken by a knock-out in battle. Each cuts max HP
        /// by <see cref="TrueWoundRules.Share"/>, down to <see cref="TrueWoundRules.Floor"/>; only a settlement clears them. A save from
        /// before v37 has none.</summary>
        public int TrueWounds;
        public List<string> Known = new List<string>();
        /// <summary>Five ability-bar entries: ability id, "item:id", or null.</summary>
        public List<string> Bar = new List<string> { null, null, null, null, null };
        /// <summary>Unspent skill points (§15.1, GG-T49), earned per level plus milestone bonuses
        /// (<see cref="Formulas.SkillPointsForLevelUp"/>). Spent on skill-tree nodes (GG-T50).</summary>
        public int SkillPoints;
        /// <summary>The ability id whose "New ability ready" badge the player has seen by opening this hero's Board
        /// (GG-T1407, <see cref="NextAbility.MarkSeen"/>). An older save simply has none.</summary>
        public string AbilityReadySeen;
        /// <summary>Duplicate summons of this hero (§25.10.3, GG-T1421, <see cref="Gacha.Echo"/>), each worth
        /// <see cref="Gacha.EchoSp"/> SP, up to <see cref="Gacha.EchoCap"/>. An older save simply has none.</summary>
        public int Echoes;
        /// <summary>Skill hexagon nodes this hero owns, as "q,r" (GG-T1031, <see cref="SkillHexProgress"/>), bought with
        /// <see cref="SkillPoints"/>. An older save simply has none. Null-safe: may be missing.</summary>
        public List<string> HexNodes = new List<string>();
        /// <summary>Learned passives the player has switched on (GG-T301, <see cref="PassiveLoadout"/>), read only once
        /// <see cref="PassivesChosen"/> is set; until then the first <see cref="PassiveLoadout.Slots"/> learned are on.</summary>
        public List<string> ActivePassives = new List<string>();
        /// <summary>The player has picked which learned passives are on (GG-T301). An older save has not.</summary>
        public bool PassivesChosen;
        /// <summary>A domesticated monster (GG-T303, <see cref="Domestication"/>): <see cref="ClassId"/> is an enemy class. It
        /// fights on its own AI, wears no gear, has no skill tree, and grows slowly up to <see cref="Domestication.LevelCap"/>.</summary>
        public bool Domesticated;
        /// <summary>GG-T532: which version of the class this hero is: the female art (the default) or the male art
        /// (the class's MalePortrait, GG-T557). Looks only: stats, kit and story are the same either way.</summary>
        public HeroVariant Variant;
        /// <summary>GG-T532: the player hasn't picked <see cref="Variant"/> yet. Every new hero joins with it set
        /// (<see cref="Progression.NewHero"/>); the game asks at its next quiet moment and clears it, or clears it silently
        /// (Female) when the class has no male art yet. A save from before v14 has it clear.</summary>
        public bool VariantPending;
        /// <summary>GG-T1917: the player's arrangement of this hero's Abilities sheet (folders, order, pins), laid over the
        /// default tree by <see cref="ActionTree.Arrange"/>. A save from before v31 has an empty one (the default tree).</summary>
        public ActionLayout Actions = new ActionLayout();

        public string WeaponId;
        public int WeaponDurability;
        public int WeaponRepairs;
        /// <summary>Masterwork stat multiplier (§24.6.2, GG-T46); 1 = normal gear.</summary>
        public float WeaponMastery = 1f;
        /// <summary>Armor equipped in Head/Torso/Legs/Gloves/Boots, each with its own durability/repairs/mastery —
        /// the same per-piece tracking Weapon already had (§24.2, GG-T89).</summary>
        public Dictionary<EquipmentSlot, EquippedArmor> Armor = new Dictionary<EquipmentSlot, EquippedArmor>();
        /// <summary>Jewelry equipped in Necklace/Earring1/Earring2/Ring1/Ring2 — plain item ids, no durability
        /// (the same no-wear rule the old Relic slots had, GG-T89).</summary>
        public Dictionary<EquipmentSlot, string> Jewelry = new Dictionary<EquipmentSlot, string>();

        /// <summary>GG-T3332: empty hands: no weapon, and its wear, repairs and mastery reset with it. The one place a weapon
        /// comes off a hero's save (unequip, salvage, a shatter in battle), so a new weapon field is cleared everywhere.</summary>
        public void ClearWeapon() { WeaponId = null; WeaponDurability = 0; WeaponRepairs = 0; WeaponMastery = 1f; }

        /// <summary>GG-T3334: a copy that can be changed without touching this hero: every list and dictionary is new and every
        /// worn armor piece is copied, so a preview (<see cref="Equipment.Compare"/>, the respec check) reads exactly the stats
        /// the real hero has: board nodes, true wounds, passives, enchants and wear included. <see cref="Actions"/> is shared,
        /// since no preview edits it.</summary>
        public HeroSave Clone()
        {
            var c = (HeroSave)MemberwiseClone();
            c.Known = Known == null ? null : new List<string>(Known);
            c.Bar = Bar == null ? null : new List<string>(Bar);
            c.HexNodes = HexNodes == null ? null : new List<string>(HexNodes);
            c.ActivePassives = ActivePassives == null ? null : new List<string>(ActivePassives);
            c.Jewelry = Jewelry == null ? null : new Dictionary<EquipmentSlot, string>(Jewelry);
            if (Armor != null)
            {
                c.Armor = new Dictionary<EquipmentSlot, EquippedArmor>(Armor.Count);
                foreach (var kv in Armor)
                    c.Armor[kv.Key] = kv.Value == null ? null : new EquippedArmor
                    {
                        ItemId = kv.Value.ItemId, Durability = kv.Value.Durability, Repairs = kv.Value.Repairs,
                        Mastery = kv.Value.Mastery, Enchant = kv.Value.Enchant,
                    };
            }
            return c;
        }
    }

    /// <summary>GG-T532: a hero's version, picked when they join (owner 2026-11-21: "when they finally join your party you
    /// get to choose the gender ... no change to story or mechanics makes everything equal").</summary>
    public enum HeroVariant
    {
        Female = 0,
        Male = 1,
    }

    /// <summary>GG-T532: the rules of hero variants that need no art: the portrait id a variant reads, the heroes still
    /// waiting for the player's pick, and picking. Whether the art exists is the app's question (Art.HasMaleArt).</summary>
    public static class HeroVariants
    {
        /// <summary>The Portraits/ file <paramref name="def"/> draws as <paramref name="v"/> (GG-T557,
        /// <see cref="Convergence.Core.Content.ClassDef.PortraitFile"/>): its male art when male and it has one, else its
        /// default art; <paramref name="variant"/> picks a numbered alternate (a costume), default the class's own.</summary>
        public static string PortraitFile(Convergence.Core.Content.ClassDef def, HeroVariant v, int? variant = null) =>
            def?.PortraitFile(v == HeroVariant.Male, variant);

        /// <summary>The owned hero's variant; Female for a class the save doesn't hold.</summary>
        public static HeroVariant Of(SaveData s, string classId) =>
            s?.Roster == null || string.IsNullOrEmpty(classId) ? HeroVariant.Female : s.Hero(classId)?.Variant ?? HeroVariant.Female;

        /// <summary>Roster heroes still waiting for the player's pick, in join order.</summary>
        public static List<HeroSave> Pending(SaveData s) =>
            s?.Roster == null ? new List<HeroSave>() : s.Roster.FindAll(h => h != null && h.VariantPending && !h.Domesticated);

        /// <summary>Sets the hero's variant and ends the wait. Picking again later (the hero screen) works the same way.</summary>
        public static void Choose(HeroSave h, HeroVariant v)
        {
            if (h == null) return;
            h.Variant = v == HeroVariant.Male ? HeroVariant.Male : HeroVariant.Female;
            h.VariantPending = false;
        }

        /// <summary>A wanderer's look on the board (either, evenly), from a seed so a battle replays the same.</summary>
        public static HeroVariant Roll(int seed) => new Random(seed).Next(2) == 0 ? HeroVariant.Female : HeroVariant.Male;
    }

    /// <summary>One equipped armor piece (§24.2, GG-T89): mirrors <see cref="WornGear"/>'s shape plus the item id,
    /// since (unlike the bag's Worn list, keyed by item id already) a hero's Armor dict is keyed by slot.</summary>
    public sealed class EquippedArmor
    {
        public string ItemId;
        public int Durability;
        public int Repairs;
        public float Mastery = 1f;
        /// <summary>Armor enchant id (armorenchants.json, GG-T179) bound into this piece by the Enchantress; null = none.
        /// It grants its passive while the piece is worn and intact, and is lost if the piece breaks.</summary>
        public string Enchant;
    }

    public sealed class WornGear
    {
        public int Durability;
        public int Repairs;
        /// <summary>Masterwork stat multiplier this specific copy rolled at craft time (§24.6.2, GG-T46); 1 = normal.</summary>
        public float Mastery = 1f;
        /// <summary>Armor enchant this copy carries (GG-T179), kept while it sits in the bag; null = none.</summary>
        public string Enchant;
    }
}
