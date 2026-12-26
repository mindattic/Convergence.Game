using System;
using System.Collections.Generic;
using Convergence.Core.Battle;
using Convergence.Core.Content;

namespace Convergence.Core.Rules
{
    public struct AttackRoll
    {
        public int Damage;
        public HitKind Hit;
        /// <summary>The blow would have landed but the defender's <see cref="Formulas.Evasion"/> slipped it (GG-T297);
        /// <see cref="Hit"/> is then <see cref="HitKind.Miss"/> and <see cref="Damage"/> 0.</summary>
        public bool Dodged;
    }

    /// <summary>Combat math (bible §3.2, §13.1). Ported from the old Formulas with engine types removed.</summary>
    public static class Formulas
    {
        private const float HitShiftPerLevel = 3f;
        private const float DamageScalePerLevel = 1.07f;
        private const float CritMultiplier = 1.60f;
        private const float DefenseMitigation = 0.35f;
        private const float PenetrationFromAttack = 0.25f;
        private const float OffenseFloorFraction = 0.20f;

        /// <summary>Unarmed Mastery (GG-T86): flat part of the bare-handed offense bonus.</summary>
        public const float UnarmedMasteryFlat = 2f;
        /// <summary>Unarmed Mastery (GG-T86): bare-handed offense per point of AGI.</summary>
        public const float UnarmedMasteryPerAgility = 0.5f;
        /// <summary>Tag a class carries in content to fight bare-handed with Unarmed Mastery.</summary>
        public const string UnarmedTag = "Unarmed";

        /// <summary>Hero classes built around unarmed / martial-arts fighting (signature moves like
        /// martialartist_palm, counterpunch, monk_redirectflow). They get Unarmed Mastery even before their
        /// content carries the <see cref="UnarmedTag"/> tag.</summary>
        public static readonly HashSet<string> UnarmedMasteryClasses = new HashSet<string>(StringComparer.Ordinal)
        {
            "monk", "martialartist", "pugilist", "streetfighter",
        };

        /// <summary>Whether this class fights with Unarmed Mastery (GG-T86).</summary>
        public static bool HasUnarmedMastery(ClassDef def) =>
            def != null && def.Team == Team.Hero && (UnarmedMasteryClasses.Contains(def.Id) || def.HasTag(UnarmedTag));

        /// <summary>Strikes one blow lands (GG-T3223): the weapon in hand gives its type's weapons.json Strikes; a hero
        /// bare-handed or whose weapon shattered, and every monster, strikes once.</summary>
        public static int StrikesOf(ContentDb db, Unit u)
        {
            if (u == null || !u.IsHero || u.WeaponId == null) return 1;
            return db?.Weapons?.StrikesOf(db.TryItem(u.WeaponId)?.WeaponType) ?? 1;
        }

        /// <summary>
        /// Unarmed Mastery (GG-T86): a hero of an unarmed class with an empty weapon hand adds
        /// <c>2 + 0.5·AGI</c> to physical offense in place of a weapon (≈8 at level 1, growing with AGI, on par
        /// with what a Common–Rare weapon's stats add), and never has a weapon to wear down or shatter. Holding
        /// a weapon switches it off, so these classes are rewarded for fighting bare-handed. Every other class
        /// and every enemy gets 0, keeping a weapon the better choice for them.
        /// </summary>
        public static float UnarmedPower(Unit u)
        {
            if (u == null || !u.IsHero || !string.IsNullOrEmpty(u.WeaponId) || !HasUnarmedMastery(u.Def)) return 0f;
            return UnarmedMasteryFlat + UnarmedMasteryPerAgility * Math.Max(0f, u.Effective.Agility);
        }

        public static int MaxHp(Stats s, int level) => (int)Math.Floor(12f + s.Vitality * 5f + level * 1f);

        /// <summary>Luck at level 1 for every unit (GG-T1028): Luck is no longer a class stat.</summary>
        public const float LuckBase = 12f;
        /// <summary>Luck every unit gains per level past 1 (GG-T1028).</summary>
        public const float LuckPerLevel = 0.6f;

        /// <summary>
        /// The flat, class-independent Luck a unit has at <paramref name="level"/> (GG-T1028, owner 2026-11-24: "flat base per
        /// level for everyone plus gear Luck"): <c>floor(12 + 0.6·(level − 1))</c>, 12 at Lv1, 29 at Lv30. Gear Luck adds on top
        /// in <c>Unit.Effective</c>; crit, hit, evasion, clutch, triggers, steal, tame, drops and the amplifier all read that.
        /// </summary>
        public static float LuckAtLevel(int level) => (float)Math.Floor(LuckBase + LuckPerLevel * (Math.Max(1, level) - 1));

        /// <summary>Level-derived stats: base + per-level growth + instant milestone bonuses, floored (old ActorData.GetStatsWithOptions).
        /// Luck ignores the class (GG-T1028): it is always <see cref="LuckAtLevel"/>.</summary>
        public static Stats StatsAtLevel(ClassDef def, int level)
        {
            if (level < 1) level = 1;
            var s = def.BaseStats.Clone();
            var milestones = new Dictionary<int, Stats>();
            foreach (var m in def.Milestones) if (m != null) milestones[m.Level] = m.Growth;
            for (int l = 2; l <= level; l++)
            {
                s = s + def.Growth;
                if (milestones.TryGetValue(l, out var bonus)) s = s + bonus;
            }
            s.Strength = (float)Math.Floor(s.Strength);
            s.Vitality = (float)Math.Floor(s.Vitality);
            s.Agility = (float)Math.Floor(s.Agility);
            s.Speed = (float)Math.Floor(s.Speed);
            s.Intelligence = (float)Math.Floor(s.Intelligence);
            s.Wisdom = (float)Math.Floor(s.Wisdom);
            s.Luck = LuckAtLevel(level);
            return s;
        }

        /// <summary>GG-T318: the median enemy SPD at <paramref name="level"/> across classes.json (11 at Lv1, ~17.75 at Lv10, ~33
        /// at Lv30). Speed is judged against it, so a fast foe stays fast relative to its peers at every level.</summary>
        public static float ReferenceEnemySpeed(int level) => 11f + 0.75f * (Math.Max(1, level) - 1);

        /// <summary>GG-T807 (§2.13.3): the median hero SPD at <paramref name="level"/> across classes.json's hero classes (base 12,
        /// growth 0.7 per level). A hero's own turn icon (HeroTimeline) enters by its Speed against this, as a foe's does
        /// against <see cref="ReferenceEnemySpeed"/>, so a fast hero is fast among heroes at every level.</summary>
        public static float ReferenceHeroSpeed(int level) => 12f + 0.7f * (Math.Max(1, level) - 1);

        public static float HitPercent(Stats s) => MathUtil.Clamp(80f + s.Speed * 0.5f + s.Luck * 0.2f, 5f, 95f);
        public static float CritPercent(Stats s) => MathUtil.Clamp(8f + s.Luck * 0.4f, 0f, 50f);

        /// <summary>Evasion from AGI per point (GG-T297, §13.1.0): percentage points shaved off an attacker's hit chance.</summary>
        public const float EvasionPerAgility = 0.2f;
        /// <summary>Evasion from Luck per point (GG-T297).</summary>
        public const float EvasionPerLuck = 0.1f;
        /// <summary>Cap on the stat-derived part of Evasion (a high-level AGI build tops out here before buffs/gear).</summary>
        public const float EvasionStatCap = 25f;
        /// <summary>Hard cap on Evasion including buffs and gear (GG-T297).</summary>
        public const float EvasionCap = 40f;

        /// <summary>
        /// Defender Evasion (GG-T297, §13.1.0), in percentage points: <c>0.2·AGI + 0.1·Luck</c> (capped at 25) plus every
        /// <see cref="BuffDef.EvasionBonus"/> and gear <see cref="ItemDef.EvasionBonus"/> it carries, clamped 0..40.
        /// A level-1 hero sits near 3.6 (AGI 12, Luck 12), a ninja near 5, a level-30 skirmisher near 9–12.
        /// </summary>
        public static float Evasion(Unit defender) => defender == null ? 0f
            : Evasion(defender.Effective, defender.EvasionBonus + defender.TrustTier * BattleConfig.EvasionPerTrustTier * 100f);

        /// <summary>Evasion from bare stats plus <paramref name="bonus"/> points (the Bestiary reads a class's base stats).</summary>
        public static float Evasion(Stats d, float bonus = 0f)
        {
            float stat = MathUtil.Clamp(Math.Max(0f, d.Agility) * EvasionPerAgility + Math.Max(0f, d.Luck) * EvasionPerLuck, 0f, EvasionStatCap);
            return MathUtil.Clamp(stat + bonus, 0f, EvasionCap);
        }

        public static HitKind RollHit(Unit attacker, Unit defender, Rng rng) => RollHit(attacker, defender, rng, true, out _);

        /// <summary>
        /// One hit roll, one Rng draw (GG-T297 keeps the draw count so seeded replays only differ where Evasion bites).
        /// The attacker's own hit band is as before; a would-be hit whose roll falls in the top <see cref="Evasion"/>
        /// points of that band is <paramref name="dodged"/> instead (returned as a Miss). <paramref name="dodgeable"/>
        /// false (pincer and supporter blows, §13.1.0) skips Evasion entirely.
        /// </summary>
        public static HitKind RollHit(Unit attacker, Unit defender, Rng rng, bool dodgeable, out bool dodged)
            => RollHit(attacker, defender, rng, dodgeable, 1f, out dodged);

        /// <summary>GG-T3272 (decision 10): the share of <paramref name="defender"/>'s Evasion that slips a pincer, supporter
        /// or extra blow: <see cref="BattleConfig.AgilePincerEvasionFactor"/> for a class tagged
        /// <see cref="ClassDef.AgileTag"/>, else 0 (§13.1.0: those blows are never dodged); 0 too while it is Grounded (GG-T3526).</summary>
        public static float AgileEvasionShare(Unit defender) =>
            defender?.Def != null && defender.Def.HasTag(ClassDef.AgileTag) && !defender.IsGrounded ? BattleConfig.AgilePincerEvasionFactor : 0f;

        /// <summary>As above, with the defender's Evasion scaled by <paramref name="evasionScale"/> before Cheer!'s loan
        /// comes off it (GG-T3272: an Agile foe dodges pincer, supporter and extra blows with
        /// <see cref="BattleConfig.AgilePincerEvasionFactor"/> of its Evasion). Still one Rng draw.</summary>
        public static HitKind RollHit(Unit attacker, Unit defender, Rng rng, bool dodgeable, float evasionScale, out bool dodged)
        {
            dodged = false;
            var a = attacker.Effective;
            int adv = attacker.Level - defender.Level;
            float hit = MathUtil.Clamp(HitPercent(a) + adv * HitShiftPerLevel, 5f, 95f);
            float acc = attacker.AccuracyMultiplier;
            if (acc < 1f) hit = MathUtil.Clamp(hit * acc, 5f, 95f);
            // GG-T3264 (decision 9): a Cheer! loan adds its points after Blind's cut (so it offsets Blind), still capped at
            // 95, and below narrows the defender's Evasion band by the same points. No extra draw, so seeds replay.
            float lent = MathUtil.Clamp(attacker.SupportAccuracy, 0f, BattleConfig.PassiveMaxAccuracy);
            if (lent > 0f) hit = MathUtil.Clamp(hit + lent, 5f, 95f);
            float crit = CritPercent(a) + attacker.TrustTier * BattleConfig.CritPerTrustTier * 100f; // GG-T1581
            if (attacker.SupportCritBonus > 0f) crit = MathUtil.Clamp(crit + attacker.SupportCritBonus * 100f, 0f, SupportDef.MaxSupportedCritPercent); // GG-T298
            // Blind cuts the crit chance by the same factor as the hit chance (GG-T566, owner: "if a character is blind their
            // chance to crit is lower"). Hit-before-crit alone only caps crit at the Blind hit chance, which a crit below it
            // never feels; a crit that lands anyway is a Clutch (BattleRunner.Strike). No extra draw.
            if (acc < 1f) crit *= acc;
            float roll = rng.Range(0f, 100f);
            // Hit before crit (GG-T566): the hit band is checked first, so Blind/level penalties can't be bypassed by a
            // crit chance above the hit chance; a crit only happens on a roll that already hit (crit is effectively min(crit, hit)).
            HitKind kind = roll > hit ? HitKind.Miss : roll <= crit ? HitKind.Critical : HitKind.Normal;
            // GG-T2587: the dodge band never takes the final hit chance below the 5% floor.
            if (kind != HitKind.Miss && dodgeable && roll > Math.Max(5f, hit - Math.Max(0f, Evasion(defender) * Math.Max(0f, evasionScale) - lent)))
            {
                dodged = true;
                return HitKind.Miss;
            }
            return kind;
        }

        private static float Variance(Stats s, Rng rng, float range)
        {
            float lo = 1f - range, hi = 1f + range;
            float roll = rng.Range(lo, hi);
            float tilt = 0.99f + 0.02f * MathUtil.Clamp(s.Luck / 100f, 0f, 1f);
            return MathUtil.Clamp(roll * tilt, lo, hi);
        }

        private static float Mitigate(float off, float def)
        {
            float pen = off * PenetrationFromAttack;
            float effDef = Math.Max(0f, def - pen);
            float reduced = off - effDef * DefenseMitigation;
            float floor = off * OffenseFloorFraction;
            return Math.Max(1f, Math.Max(reduced, floor));
        }

        /// <summary>Everything the bearer's buffs do to damage of <paramref name="type"/> it takes: the plain
        /// <see cref="Unit.IncomingDamageMultiplier"/>, and for Physical each Shredded stack's
        /// <see cref="BuffDef.PhysicalDamageTakenBonus"/> on top, summed (GG-T857, §8.1: 3 stacks = ×1.3).</summary>
        public static float TakenMultiplier(Unit u, DamageType type)
        {
            float m = u.IncomingDamageMultiplier;
            if (type != DamageType.Physical) return m;
            float bonus = 0f;
            foreach (var b in u.Buffs) bonus += b.Def.PhysicalDamageTakenBonus;
            return bonus == 0f ? m : m * Math.Max(0f, 1f + bonus);
        }

        /// <summary>GG-T3265 (honed): the scale on the physical damage <paramref name="u"/> deals, 1 + the sum of its buffs'
        /// <see cref="BuffDef.PhysicalDamageDealtBonus"/>. Spells and other damage types never read it.</summary>
        public static float PhysicalDealtMultiplier(Unit u)
        {
            float bonus = 0f;
            foreach (var b in u.Buffs) bonus += b.Def.PhysicalDamageDealtBonus;
            return Math.Max(0f, 1f + bonus); // GG-T3239: Corroded stacks take from it
        }

        /// <summary>Physical pincer / melee attack (§13.1.1).</summary>
        /// <remarks><paramref name="evasionScale"/> (GG-T3272) scales the defender's Evasion for this blow.</remarks>
        public static AttackRoll Physical(Unit attacker, Unit defender, Rng rng, float multiplier = 1f, bool dodgeable = true, float evasionScale = 1f)
        {
            var a = attacker.Effective;
            var d = defender.Effective;
            float off = (a.Strength + attacker.WeaponPower + UnarmedPower(attacker)) * attacker.StrikeScale;
            float def = d.Vitality;
            float raw = Mitigate(off, def);
            raw *= defender.ResistanceMultiplier(DamageType.Physical);
            float varied = raw * Variance(a, rng, 0.10f);
            var hit = RollHit(attacker, defender, rng, dodgeable, evasionScale, out bool dodged);
            if (hit == HitKind.Miss) return new AttackRoll { Damage = 0, Hit = HitKind.Miss, Dodged = dodged };
            float typeMult = hit == HitKind.Critical ? CritMultiplier : 1f;
            float levelMult = LevelFactor(attacker, defender);
            int dmg = Math.Max(1, (int)Math.Floor(varied * typeMult * levelMult * multiplier * PhysicalDealtMultiplier(attacker)));
            float inc = TakenMultiplier(defender, DamageType.Physical);
            if (inc != 1f) dmg = Math.Max(1, (int)Math.Floor(dmg * inc));
            if (defender.ResistanceMultiplier(DamageType.Physical) <= 0f) dmg = 0;
            return new AttackRoll { Damage = dmg, Hit = hit };
        }

        /// <summary>A blow's scale for the level gap: x<see cref="DamageScalePerLevel"/> per level the attacker is above
        /// the defender (and the inverse below). Every damage formula reads it here.</summary>
        public static float LevelFactor(Unit attacker, Unit defender) =>
            (float)Math.Pow(DamageScalePerLevel, attacker.Level - defender.Level);

        /// <summary>GG-T3413: what <paramref name="foe"/>'s next weapon blow on <paramref name="hero"/> does on average, with
        /// every multiplier the real blow carries (the enemy strike and party scale, the trigger passives, its outgoing
        /// buffs: <see cref="BattleRunner.KitMultiplier"/>), for planners deciding whether a hero survives it.</summary>
        public static float ExpectedBlow(BattleState s, Unit foe, Unit hero) =>
            ExpectedPhysical(foe, hero, BattleRunner.KitMultiplier(s, foe, hero) * foe.OutgoingDamageMultiplier);

        /// <summary>GG-T356: the damage a landing, non-critical <see cref="Physical"/> blow does on average (no roll, no
        /// Rng draw): for planners that weigh what a foe's next blow would do.</summary>
        public static float ExpectedPhysical(Unit attacker, Unit defender, float multiplier = 1f)
        {
            float raw = Mitigate((attacker.Effective.Strength + attacker.WeaponPower + UnarmedPower(attacker)) * attacker.StrikeScale, defender.Effective.Vitality);
            float res = defender.ResistanceMultiplier(DamageType.Physical);
            if (res <= 0f) return 0f;
            float levelMult = LevelFactor(attacker, defender);
            return Math.Max(1f, raw * res * levelMult * multiplier * PhysicalDealtMultiplier(attacker) * TakenMultiplier(defender, DamageType.Physical));
        }

        /// <summary>GG-T356: the same for an enemy charge landing on <paramref name="target"/>: the <see cref="Magic"/>
        /// hit plus the ability's flat <see cref="SpellDamage"/>, as charge resolution adds them.</summary>
        public static float ExpectedCharge(AbilityDef charge, Unit caster, Unit target)
        {
            if (charge == null) return 0f;
            float res = target.ResistanceMultiplier(charge.DamageType);
            if (res <= 0f) return 0f;
            float levelMult = LevelFactor(caster, target);
            float magic = Mitigate(caster.Effective.Intelligence * caster.StrikeScale, target.Effective.Wisdom) * res * levelMult * TakenMultiplier(target, charge.DamageType);
            return magic + SpellDamage(charge, target, false) * caster.StrikeScale;
        }

        /// <summary>Enemy magic hit (charge resolution): INT vs WIS, same mitigation shape (§13.1).</summary>
        public static AttackRoll Magic(Unit caster, Unit target, DamageType type, Rng rng)
        {
            var a = caster.Effective;
            var d = target.Effective;
            float raw = Mitigate(a.Intelligence * caster.StrikeScale, d.Wisdom);
            float res = target.ResistanceMultiplier(type);
            raw *= res;
            float varied = raw * Variance(a, rng, 0.10f);
            var hit = RollHit(caster, target, rng, true, out bool dodged);
            if (hit == HitKind.Miss) return new AttackRoll { Damage = 0, Hit = HitKind.Miss, Dodged = dodged };
            float typeMult = hit == HitKind.Critical ? CritMultiplier : 1f;
            float levelMult = LevelFactor(caster, target);
            int dmg = res <= 0f ? 0 : Math.Max(1, (int)Math.Floor(varied * typeMult * levelMult));
            float inc = TakenMultiplier(target, type);
            if (dmg > 0 && inc != 1f) dmg = Math.Max(1, (int)Math.Floor(dmg * inc));
            return new AttackRoll { Damage = dmg, Hit = hit };
        }

        /// <summary>Dispatcher spell damage (§13.1.2): flat base × resistance × wet bonus × incoming mult, min 1 unless immune.</summary>
        public static int SpellDamage(AbilityDef spell, Unit target, bool wetBonus)
        {
            float res = target.ResistanceMultiplier(spell.DamageType);
            float elem = wetBonus ? BattleConfig.LightningWhenWetMultiplier : 1f;
            float final = (float)Math.Round(spell.BaseDamage * res * elem * TakenMultiplier(target, spell.DamageType));
            if (spell.BaseDamage > 0 && res > 0f) final = Math.Max(1f, final);
            return (int)final;
        }

        /// <summary>
        /// Role identity (§13.1.5): a hero's move lands harder the higher the stat of the Skill Hex wedge corner it sits in
        /// (GG-T2968, <see cref="PowerStatId"/>: an INT-wedge move with INT, a STR-wedge move with STR; off the board, INT
        /// for spells and STR for physical skills), and its heals
        /// mend more the higher its INT too (<see cref="HealPower"/>) — so a Red Mage's Fireball outclasses a Fighter's. 12 is par; ±3.5% per point.
        /// </summary>
        public static float CasterPower(AbilityDef a, Unit caster)
        {
            if (caster == null || !caster.IsHero || a == null) return 1f;
            var s = caster.Effective;
            float stat = PowerStatValue(a, s);
            return MathUtil.Clamp(1f + (stat - 12f) * BattleConfig.CasterPowerPerPoint, BattleConfig.CasterPowerMin, BattleConfig.CasterPowerMax);
        }

        /// <summary>GG-T2968: the stat id an ability's power scales with: its Skill Hex home corner
        /// (<see cref="AbilityDef.PowerStat"/>), else STR for Physical and INT for every other damage type.</summary>
        public static string PowerStatId(AbilityDef a) =>
            !string.IsNullOrEmpty(a?.PowerStat) ? a.PowerStat : a != null && a.DamageType == DamageType.Physical ? "STR" : "INT";

        /// <summary>GG-T2968: the caster's value of <see cref="PowerStatId"/>.</summary>
        public static float PowerStatValue(AbilityDef a, Stats s) => s.Get(PowerStatId(a));

        /// <summary>How much harder a hero's heals mend: INT drives healing (GG-T1025, owner: healing moved off WIS onto INT).
        /// 12 is par; ±3.5% per point, clamped like <see cref="CasterPower"/>. Non-heroes heal at 1.</summary>
        public static float HealPower(Unit caster)
        {
            if (caster == null || !caster.IsHero) return 1f;
            return MathUtil.Clamp(1f + (caster.Effective.Intelligence - 12f) * BattleConfig.CasterPowerPerPoint, BattleConfig.CasterPowerMin, BattleConfig.CasterPowerMax);
        }

        /// <summary>Essence (GG-T333): the HP a <see cref="AbilityDef.LifeCost"/> heal takes from its caster, at least 1 and
        /// never its last HP (0 when it has none to spare).</summary>
        public static int LifeCostHp(AbilityDef a, Unit caster)
        {
            if (a == null || caster == null || !(a.LifeCost > 0f)) return 0;
            int cost = Math.Max(1, (int)Math.Round(caster.MaxHp * a.LifeCost));
            return Math.Max(0, Math.Min(cost, caster.Hp - 1));
        }

        /// <summary>WIS+INT shortens cast time, floored at 25% of base (old Formulas.CastTime).</summary>
        public static float CastTime(float baseSeconds, Stats s)
        {
            if (baseSeconds <= 0f) return 0f;
            float skill = Math.Max(0f, s.Wisdom + s.Intelligence);
            float scale = 50f / (50f + skill * 0.5f);
            return Math.Max(baseSeconds * 0.25f, baseSeconds * scale);
        }

        public static int SecondsToTicks(float seconds) => Math.Max(1, (int)Math.Round(seconds * BattleConfig.TicksPerSecond));

        /// <summary>XP awarded for defeating an enemy (old ExperienceHelper.Calculate shape).</summary>
        public static int XpReward(Unit enemy) => XpReward(enemy.Def, enemy.Level, enemy.Effective);

        /// <summary>A foe's XP from its class, level and stats (GG-T3724: a skipped story battle's, which has no unit).</summary>
        public static int XpReward(ClassDef def, int level, Stats s)
        {
            float phys = s.Strength + s.Vitality;
            float magic = s.Intelligence + s.Wisdom;
            float reward = def.XpReward + level * 2f + phys * 0.10f + magic * 0.08f;
            return Math.Max(1, (int)Math.Round(reward));
        }

        /// <summary>Catch-up XP (GG-T474): past <see cref="BattleConfig.CatchUpFromFoeLevel"/> a hero below the foe's level earns
        /// +<see cref="BattleConfig.CatchUpPerLevelBehind"/> of the battle's XP per level behind, up to
        /// <see cref="BattleConfig.CatchUpMaxMultiplier"/>x; a hero at or above the foe, or a foe at or below the
        /// threshold, earns the XP unchanged.</summary>
        public static int CatchUpXp(int xp, int heroLevel, int foeLevel)
        {
            if (xp <= 0 || foeLevel <= BattleConfig.CatchUpFromFoeLevel || heroLevel >= foeLevel) return xp;
            float mult = Math.Min(BattleConfig.CatchUpMaxMultiplier, 1f + BattleConfig.CatchUpPerLevelBehind * (foeLevel - heroLevel));
            return Math.Max(1, (int)Math.Round(xp * mult));
        }

        /// <summary>GG-T3090: a multiplier on <see cref="XpToNext"/> for the balance simulator's <c>--overrides</c> (in memory
        /// only); always 1 in the game.</summary>
        public static float XpToNextScale = 1f;

        /// <summary>Total XP needed to go from <paramref name="level"/> to level+1. GG-T3787: fitted to what a simulated campaign
        /// earns, so the party gains about five levels a region and ends near 40 (docs/BALANCE_TARGETS.md section 2). Levels 1
        /// and 2 are cheap (<see cref="EarlyXp"/>), so the opening drills bring the party to level 3 for the first stage.</summary>
        public static int XpToNext(int level)
        {
            int xp = level <= EarlyXp.Length ? EarlyXp[Math.Max(1, level) - 1] : XpCurveBase + XpCurvePerLevel * level;
            return XpToNextScale == 1f ? xp : Math.Max(1, (int)Math.Round(xp * XpToNextScale, MidpointRounding.AwayFromZero));
        }

        /// <summary>GG-T3787: the XP curve's numbers.</summary>
        public const int XpCurveBase = 2000, XpCurvePerLevel = 310;
        static readonly int[] EarlyXp = { 60, 150, 2000, 2600, 3000 };

        public static (int level, int intoLevel) LevelFromTotalXp(int totalXp)
        {
            int level = 1, remaining = Math.Max(0, totalXp);
            while (level < 99 && remaining >= XpToNext(level)) { remaining -= XpToNext(level); level++; }
            return (level, remaining);
        }

        public static int TotalXpForLevel(int level)
        {
            int total = 0;
            for (int l = 1; l < level; l++) total += XpToNext(l);
            return total;
        }

        /// <summary>GG-T3640: the share of a hero's own <see cref="XpToNext"/> one XP point pays (BIBLE 3.0). An old skill point
        /// became a point here: a tenth of a level at every level, so a quest or a find moves a Lv 1 hero as much as a Lv 20
        /// one (GG-T3638's flat 400 jumped a Lv 1-5 hero several levels, since those levels cost 60-300).</summary>
        public const float XpPointShare = 0.1f;
        /// <summary>GG-T3640: the least one XP point pays, a guard for a scaled XP curve (XpToNext(1) is 60, so it never binds
        /// on the shipped curve).</summary>
        public const int XpPointFloor = 5;

        /// <summary>GG-T3640: the XP <paramref name="points"/> XP points pay a hero at <paramref name="level"/>, worked out at
        /// payout for each receiving hero: <see cref="XpPointShare"/> of its XpToNext a point, rounded, at least
        /// <see cref="XpPointFloor"/>.</summary>
        public static int XpForPoints(int level, int points) => points <= 0 ? 0
            : points * Math.Max(XpPointFloor, (int)Math.Round(XpToNext(Math.Max(1, level)) * XpPointShare, MidpointRounding.AwayFromZero));

        /// <summary>GG-T2858 (GG-T2829 b): XP points one clutch play pays its hero at battle end (GG-T3638: was 1 skill point;
        /// GG-T3640: <see cref="XpForPoints"/>). A felt bonus, never income.</summary>
        public const int ClutchPlayPoints = 1;
        /// <summary>GG-T2858: clutch plays paid per battle, and each move at most once. Three of the four moves can land in one
        /// heroic battle (three bonuses); the cap keeps a long multi-wave stage from becoming an XP farm.</summary>
        public const int ClutchPlaysPerBattle = 3;
        /// <summary>GG-T2859 (GG-T2829 c): XP points one find pays each hero it reaches (a chest's or a replay's find, like a
        /// road dot's, Meta's RoadStops.SkillFindPoints; GG-T3638: was 1 skill point; GG-T3640: <see cref="XpForPoints"/>).
        /// A pleasant surprise, never income.</summary>
        public const int FoundPoints = 1;
        /// <summary>GG-T2859: chance an opened chest (a chest_* item from a drop table) also holds an XP find, rolled on the
        /// chest's own seeded roll (SaveData.ChestsOpened) after its haul, so the haul itself is unchanged. Why 5%: chests
        /// drop at about 1.5% a foe, roughly one or two a 10-stage region, so this is about 0.05-0.1 finds a hero a region,
        /// a rare "oh nice" next to the road's finds (RoadStops.SkillFindChance 0.1 on ~15-20 eligible dots, about 1.5-2 finds
        /// a region).</summary>
        public const float ChestSkillFindChance = 0.05f;
        /// <summary>GG-T2859: chance a replayed clear (a won stage already cleared) finds XP for each hero who
        /// fought, seeded from the battle's own seed and stage (BattleFactory.RollReplaySkillFind) so a replay of the same
        /// battle rolls the same. Why 3%: replays are unbounded, so the rate must stay low enough that grinding a stage is
        /// never the way to level: ten replays in a region average 0.3 finds a hero. Below the Camp Kit replay drop
        /// (12.5%), which is a resource spent constantly.</summary>
        public const float ReplaySkillFindChance = 0.03f;
        /// <summary>GG-T2858: an ally below this share of max HP is "about to fall" for <see cref="ClutchPlay.Rescue"/>.</summary>
        public const float ClutchPlayRescueHpFraction = 0.10f;

        /// <summary>GG-T2858: the clutch plays and why each pays XP (detected by ClutchPlayTracker from the battle's
        /// own events, recorded in BattleResults.ClutchPlays, paid by Meta's BattleFactory.Commit).</summary>
        public static readonly IReadOnlyList<(ClutchPlay Play, string Why)> ClutchPlays = new[]
        {
            (ClutchPlay.Rescue, "a finishing blow while an ally is under 10% HP: the turn that pulls a teammate back from the edge"),
            (ClutchPlay.LoneVictor, "winning with one hero standing from a party of two or more: the battle carried on one pair of shoulders"),
            (ClutchPlay.CritFinale, "a critical hit that kills the last foe: the luck and the timing both landed when it mattered most"),
            (ClutchPlay.Brink, "blocking a blow that would take a hero from full HP to zero (Substitution or Resolve): survival that no healer bought"),
        };

        /// <summary>Per-action chance that a Power Amplifier appears, from the living party's combined Luck (§1.2.6).</summary>
        public static float AmplifierChance(float partyLuck) =>
            MathUtil.Clamp(BattleConfig.AmplifierBaseChance + partyLuck * BattleConfig.AmplifierChancePerLuck, 0f, BattleConfig.AmplifierMaxChance);

        /// <summary>Chance a spawning amplifier holds one more charge, from the living party's combined Luck (§1.2.6, GG-T2424).</summary>
        public static float AmplifierExtraChargeChance(float partyLuck) =>
            MathUtil.Clamp(BattleConfig.AmplifierExtraChargeBaseChance + partyLuck * BattleConfig.AmplifierExtraChargePerLuck, 0f, BattleConfig.AmplifierExtraChargeMaxChance);
    }
}
