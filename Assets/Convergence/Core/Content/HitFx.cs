using System;
using System.Collections.Generic;
using System.Linq;

namespace Convergence.Core.Content
{
    /// <summary>The shape a hit-FX profile draws (GG-T3128): one parameterised renderer reads it, no per-weapon code.</summary>
    public enum HitFxMotion { Arc, Chop, Reap, Sweep, Thrust, Flurry, Prongs, Jab, Projectile, Spin, Crush, Crack, Swing, Rake, Bite, Pummel, Burst }

    /// <summary>
    /// One look in hitfx.json (GG-T3129): how a physical blow is drawn, so a Katana, a Hammer and a wolf's bite each
    /// read as themselves rather than one red slash. Sizes are in tiles (<see cref="Radius"/>) and design px
    /// (<see cref="Thickness"/>); <see cref="HitStop"/> and <see cref="Shake"/> scale the hit's tier values (POL-E6).
    /// </summary>
    public sealed class HitFxProfile
    {
        public string Id;
        public HitFxMotion Motion;
        /// <summary>The sweep of an arc-shaped motion, in degrees (0 for straight lines and rings).</summary>
        public float ArcDegrees;
        /// <summary>Reach of the stroke or ring, in tiles.</summary>
        public float Radius = 1f;
        /// <summary>Stroke width at its thickest, in design px.</summary>
        public float Thickness = 6f;
        /// <summary>Strokes drawn (a Dagger's stabs, a claw's three rakes), <see cref="Stagger"/> seconds apart.</summary>
        public int Count = 1;
        public float Stagger;
        /// <summary>A timing token (<see cref="VfxStyleSheet.Times"/>) and an easing token (<see cref="HitFxSheet.Eases"/>).</summary>
        public string Duration = "Quick";
        public string Ease = "Out";
        /// <summary>How much of the stroke lingers behind its head, 0..1.</summary>
        public float Trail;
        /// <summary>Debris thrown at the impact: one of <see cref="HitFxSheet.ParticleKinds"/>, <see cref="ParticleCount"/> of them.</summary>
        public string Particles = "none";
        public int ParticleCount;
        /// <summary>What is left on the target: one of <see cref="HitFxSheet.Marks"/>.</summary>
        public string Mark = "none";
        /// <summary>Impact flash strength, 0..1.</summary>
        public float Flash;
        public float HitStop = 1f, Shake = 1f;
        /// <summary>"steel", "white", "element" (the hit's DamageType colour) or #RRGGBB; <see cref="Accent"/> likewise.</summary>
        public string Tint = "steel";
        public string Accent;
        /// <summary>A vfx.json effect id layered on the drawn stroke, or null.</summary>
        public string Prefab;
    }

    /// <summary>
    /// hitfx.json (GG-T3129): the hit-FX profiles and who uses which. A weapon may own a profile (<see cref="Weapons"/>,
    /// by <see cref="ItemDef.WeaponType"/>); every attack type in attacktypes.json has one (<see cref="Types"/>), so
    /// every monster, skill and collision note is covered through <see cref="AttackTypeSheet.ForHit"/>.
    /// </summary>
    public sealed class HitFxSheet
    {
        public static readonly string[] Eases = { "Out", "InOut", "Smooth", "Back", "Snap", "Arc" };
        public static readonly string[] ParticleKinds = { "none", "sparks", "chips", "dust", "embers", "motes", "splinters" };
        public static readonly string[] Marks = { "none", "split", "glint", "snap", "shockwave", "crescent" };
        public static readonly string[] Tints = { "steel", "white", "element" };

        /// <summary>Profile id for a hit nothing else resolves.</summary>
        public string Default = "default";
        /// <summary>Size of the battle's pooled particle emitter: debris from every live hit shares it, and a burst that
        /// finds it full is cut short. Four simultaneous monster hits fit inside it (GG-T3139).</summary>
        public int ParticleCap = 48;
        public List<HitFxProfile> Profiles = new List<HitFxProfile>();
        public Dictionary<string, string> Weapons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> Types = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        [System.Runtime.Serialization.OnDeserialized]
        private void IgnoreKeyCase(System.Runtime.Serialization.StreamingContext _)
        {
            Weapons = AttackTypeSheet.IgnoreCase(Weapons); Types = AttackTypeSheet.IgnoreCase(Types);
        }

        public HitFxProfile Profile(string id) => id == null ? null : Profiles.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));

        public HitFxProfile DefaultProfile => Profile(Default);

        public HitFxProfile ForWeapon(string weaponType) => weaponType != null && Weapons.TryGetValue(weaponType, out var id) ? Profile(id) : null;

        public HitFxProfile ForType(string attackType) => attackType != null && Types.TryGetValue(attackType, out var id) ? Profile(id) : null;

        /// <summary>The look of one physical hit. A collision note's type wins; a skill's type comes next, but when it is
        /// the attacker's own weapon's type the weapon's profile draws it (Cleave with a Katana still looks like the
        /// Katana); with neither, the weapon's profile, else the type <see cref="AttackTypeSheet.ForHit"/> resolves (the
        /// weapon's, the class's natural one); else <see cref="Default"/>.</summary>
        public HitFxProfile ForHit(AttackTypeSheet types, string classId, string weaponType, string abilityId, string note)
        {
            string type = types?.ForHit(classId, weaponType, abilityId, note);
            bool noted = note != null && types != null && types.Notes.ContainsKey(note);
            bool skilled = !noted && abilityId != null && types != null && types.Abilities.ContainsKey(abilityId);
            var weapon = noted ? null : ForWeapon(weaponType);
            if (weapon != null && (!skilled || string.Equals(type, types.ForWeapon(weaponType), StringComparison.OrdinalIgnoreCase)))
                return weapon;
            return ForType(type) ?? DefaultProfile;
        }

        public static void Validate(ContentDb db, List<string> p)
        {
            var s = db.HitFx;
            if (s == null || s.Profiles.Count == 0) return; // fixtures without the table
            if (s.ParticleCap < 16 || s.ParticleCap > 128) p.Add($"hitfx: ParticleCap {s.ParticleCap} out of range [16, 128]");
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in s.Profiles)
            {
                if (f == null || string.IsNullOrEmpty(f.Id)) { p.Add("hitfx: a profile with no Id"); continue; }
                string w = $"hitfx {f.Id}";
                if (!ids.Add(f.Id)) p.Add($"{w}: duplicate Id");
                if (!Enum.IsDefined(typeof(HitFxMotion), f.Motion)) p.Add($"{w}: unknown Motion '{f.Motion}'");
                void Range(float v, float lo, float hi, string name) { if (!(v >= lo && v <= hi)) p.Add($"{w}: {name} {v} out of range [{lo}, {hi}]"); }
                Range(f.ArcDegrees, 0f, 360f, "ArcDegrees");
                if (!(f.Radius > 0f && f.Radius <= 4f)) p.Add($"{w}: Radius {f.Radius} out of range (0, 4]");
                if (!(f.Thickness > 0f && f.Thickness <= 48f)) p.Add($"{w}: Thickness {f.Thickness} out of range (0, 48]");
                if (f.Count < 1 || f.Count > 6) p.Add($"{w}: Count {f.Count} out of range [1, 6]");
                Range(f.Stagger, 0f, 0.5f, "Stagger");
                Range(f.Trail, 0f, 1f, "Trail");
                Range(f.Flash, 0f, 1f, "Flash");
                Range(f.HitStop, 0f, 3f, "HitStop");
                Range(f.Shake, 0f, 3f, "Shake");
                if (f.Duration == null || !VfxStyleSheet.Times.Contains(f.Duration)) p.Add($"{w}: Duration '{f.Duration}' is not a timing token");
                if (f.Ease == null || !Eases.Contains(f.Ease)) p.Add($"{w}: Ease '{f.Ease}' is not an easing token");
                if (f.Particles == null || !ParticleKinds.Contains(f.Particles)) p.Add($"{w}: unknown Particles '{f.Particles}'");
                else if ((f.Particles == "none") != (f.ParticleCount == 0)) p.Add($"{w}: Particles '{f.Particles}' with ParticleCount {f.ParticleCount}");
                if (f.ParticleCount < 0 || f.ParticleCount > s.ParticleCap) p.Add($"{w}: ParticleCount {f.ParticleCount} out of range [0, {s.ParticleCap}]");
                if (f.Mark == null || !Marks.Contains(f.Mark)) p.Add($"{w}: unknown Mark '{f.Mark}'");
                if (!IsTint(f.Tint)) p.Add($"{w}: Tint '{f.Tint}' is not steel, white, element or #RRGGBB");
                if (f.Accent != null && !IsTint(f.Accent)) p.Add($"{w}: Accent '{f.Accent}' is not steel, white, element or #RRGGBB");
                if (f.Prefab != null && db.VfxPrefabs?.Find(f.Prefab) == null) p.Add($"{w}: Prefab '{f.Prefab}' is not in vfx.json");
            }
            void Need(string id, string where) { if (!ids.Contains(id ?? "")) p.Add($"hitfx {where}: unknown profile '{id}'"); }
            Need(s.Default, "Default");
            foreach (var kv in s.Weapons) Need(kv.Value, $"weapon {kv.Key}");
            foreach (var kv in s.Types) Need(kv.Value, $"type {kv.Key}");
            // Every weapon in the game draws its own look, never just its attack type's (GG-T3130).
            var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var it in db.Items.Values)
                if (!string.IsNullOrEmpty(it.WeaponType) && !s.Weapons.ContainsKey(it.WeaponType) && missing.Add(it.WeaponType))
                    p.Add($"hitfx: weapon type '{it.WeaponType}' (item {it.Id}) has no profile of its own");
            var types = db.AttackTypes;
            if (types == null || types.Types.Count == 0) return;
            foreach (var kv in s.Types)
                if (types.Type(kv.Key) == null) p.Add($"hitfx: '{kv.Key}' is no attack type in attacktypes.json");
            foreach (var kv in s.Weapons)
                if (types.ForWeapon(kv.Key) == null) p.Add($"hitfx: '{kv.Key}' is no weapon type in attacktypes.json");
            // Every monster, skill and note resolves to an attack type, so a profile per type covers them all.
            foreach (var t in types.Types)
                if (t.Id != null && !s.Types.ContainsKey(t.Id)) p.Add($"hitfx: attack type '{t.Id}' has no profile");
        }

        private static bool IsTint(string t) =>
            t != null && (Tints.Contains(t) || (t.Length == 7 && t[0] == '#' && t.Skip(1).All(Uri.IsHexDigit)));
    }
}
