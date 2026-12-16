using System;
using System.Collections.Generic;

namespace Convergence.Core.Content
{
    /// <summary>One weapon type in weapons.json (GG-T3223): how many strikes a blow with it lands, and the moves it grants
    /// the hero who carries it into battle.</summary>
    public sealed class WeaponTypeDef
    {
        /// <summary>Strikes per blow: each one that lands from a plated side knocks one pip off the plate.</summary>
        public int Strikes = 1;
        /// <summary>Ability ids the weapon grants while worn.</summary>
        public List<string> Grants = new List<string>();
    }

    /// <summary>
    /// weapons.json (GG-T3223): the rules for each <see cref="ItemDef.WeaponType"/>. hitfx.json only draws a hit, so a
    /// visual retune can never change balance; validation ties the two so a weapon's profile shows exactly
    /// <see cref="WeaponTypeDef.Strikes"/> strokes.
    /// </summary>
    public sealed class WeaponSheet
    {
        public const int MaxStrikes = 3;

        // Keyed case-insensitively like the other sheets; the loader's Replace handling builds a plain dictionary.
        public Dictionary<string, WeaponTypeDef> Types = new Dictionary<string, WeaponTypeDef>(StringComparer.OrdinalIgnoreCase);

        [System.Runtime.Serialization.OnDeserialized]
        private void IgnoreKeyCase(System.Runtime.Serialization.StreamingContext _)
        {
            var ci = new Dictionary<string, WeaponTypeDef>(StringComparer.OrdinalIgnoreCase);
            if (Types != null) foreach (var kv in Types) if (!ci.ContainsKey(kv.Key)) ci[kv.Key] = kv.Value;
            Types = ci;
        }

        public WeaponTypeDef Type(string weaponType) => weaponType != null && Types.TryGetValue(weaponType, out var t) ? t : null;

        /// <summary>Strikes per blow for a weapon type; 1 when it is null or not in the table.</summary>
        public int StrikesOf(string weaponType) => Type(weaponType)?.Strikes ?? 1;

        public static void Validate(ContentDb db, List<string> p)
        {
            var s = db.Weapons;
            if (s == null || s.Types.Count == 0) return; // fixtures without the table
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var it in db.Items.Values)
                if (!string.IsNullOrEmpty(it.WeaponType) && used.Add(it.WeaponType) && !s.Types.ContainsKey(it.WeaponType))
                    p.Add($"weapons: weapon type '{it.WeaponType}' (item {it.Id}) has no entry");
            foreach (var kv in s.Types)
            {
                var w = $"weapons {kv.Key}";
                if (kv.Value == null) { p.Add($"{w}: empty entry"); continue; }
                if (!used.Contains(kv.Key)) p.Add($"{w}: no item has this weapon type");
                if (kv.Value.Strikes < 1 || kv.Value.Strikes > MaxStrikes) p.Add($"{w}: Strikes {kv.Value.Strikes} out of range [1, {MaxStrikes}]");
                foreach (var g in kv.Value.Grants ?? new List<string>())
                    if (g == null || !db.Abilities.ContainsKey(g)) p.Add($"{w}: grants unknown ability '{g}'");
                // What the player sees is the pips that fall: the weapon's own hit look draws one stroke per strike.
                var fx = db.HitFx?.ForWeapon(kv.Key);
                if (fx != null && fx.Count != kv.Value.Strikes)
                    p.Add($"{w}: hitfx profile '{fx.Id}' Count {fx.Count} must equal Strikes {kv.Value.Strikes}");
            }
        }
    }
}
