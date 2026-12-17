using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;

namespace Convergence.Core.Rules
{
    /// <summary>Where a hero's ability comes from (GG-T3228, epic GG-T3210 decision 11). Skill board covers skills and spells,
    /// the class kit and the guided first skill; Tome covers <see cref="ItemDef.TeachesAbility"/>; Weapon and Equipment cover
    /// gear grants; Consumable covers <see cref="ItemDef.OnUseAbility"/> and <c>item:</c> bar entries.</summary>
    public enum AbilitySource { SkillBoard, Tome, Weapon, Equipment, Consumable }

    /// <summary>One ability and what gives it: the item for Weapon, Equipment, Consumable and Tome, null for the skill board.</summary>
    public sealed class AbilityGrant
    {
        public string AbilityId;
        public string ItemId;
        public AbilitySource Source;
    }

    /// <summary>
    /// What gear grants (GG-T3228): a weapon's type grants (weapons.json <see cref="WeaponTypeDef.Grants"/>) plus the item's own
    /// <see cref="ItemDef.GrantsAbilities"/>. A granted ability is always a hero-usable Skill: spells stay learned (board,
    /// Tomes), consumables keep their charges, and a cooldown skill is the clean shape for a move that comes with gear.
    /// </summary>
    public static class AbilitySources
    {
        /// <summary>Abilities only an enemy fires: boss-phase moves (an <c>OnEnterAbility</c>, free) and enemy kit skills no hero
        /// class, hex node, tome or weapon offers (the Choir's rune, the scorpion's burrow, the spire burrower's charge, the
        /// gremlin's sabotage).</summary>
        private static readonly HashSet<string> EnemyOnly = new HashSet<string>
        {
            "enrage", "chrono_rewind", "lich_soul_harvest", "stampede_rush", "hierarch_open_reservoir",
            "choir_rune", "scorpion_burrow", "sapper_buried_charge", "gremlin_sabotage",
        };

        /// <summary>A Skill or Spell a hero can put on the bar: no passives, no charge-ups, no enemy-only boss moves.</summary>
        public static bool IsHeroUsable(AbilityDef a) => a.Kind != AbilityKind.Passive &&
            (a.Kind == AbilityKind.Spell || a.Kind == AbilityKind.Skill) && !a.Id.StartsWith("charge_") && !EnemyOnly.Contains(a.Id);

        /// <summary>The abilities one piece grants: its weapon type's grants, then its own, distinct, in that order.</summary>
        public static List<string> Granted(ContentDb db, ItemDef item)
        {
            var ids = new List<string>();
            if (item == null) return ids;
            var type = string.IsNullOrEmpty(item.WeaponType) ? null : db?.Weapons?.Type(item.WeaponType);
            foreach (var id in (type?.Grants ?? new List<string>()).Concat(item.GrantsAbilities ?? new List<string>()))
                if (!string.IsNullOrEmpty(id) && !ids.Contains(id)) ids.Add(id);
            return ids;
        }

        /// <summary>Every ability the held pieces grant, one entry per ability; the first piece to grant it wins, so pass them
        /// weapon in hand first, then worn gear in <see cref="EquipmentSlot"/> order.</summary>
        public static List<AbilityGrant> GrantedBy(ContentDb db, IEnumerable<ItemDef> held)
        {
            var list = new List<AbilityGrant>();
            if (held == null) return list;
            foreach (var item in held)
            {
                if (item == null) continue;
                var source = item.Slot == EquipmentSlot.Weapon ? AbilitySource.Weapon : AbilitySource.Equipment;
                foreach (var id in Granted(db, item))
                    if (!list.Any(g => g.AbilityId == id)) list.Add(new AbilityGrant { AbilityId = id, ItemId = item.Id, Source = source });
            }
            return list;
        }

        /// <summary>A grant must name a real, hero-usable Skill.</summary>
        public static void CheckGrant(ContentDb db, string abilityId, string where, List<string> p)
        {
            if (abilityId == null || !db.Abilities.TryGetValue(abilityId, out var a)) { p.Add($"{where}: grants unknown ability '{abilityId}'"); return; }
            if (a.Kind != AbilityKind.Skill || !IsHeroUsable(a))
                p.Add($"{where}: grants '{abilityId}', which isn't a hero-usable Skill (gear grants Skills only)");
        }
    }
}
