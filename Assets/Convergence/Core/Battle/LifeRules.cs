using System;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Battle
{
    /// <summary>
    /// The resource rework's rules (GG-T3627, BIBLE §3.0, docs/design/RESOURCE_REWORK.md): skills recharge over battle time,
    /// spells cost their caster's Life, and Life comes back from pincers, hits taken and Focus. They apply while the team bar
    /// is off (<see cref="BattleConfig.AbilityCurrencyEnabled"/> false). Battle time is the engine clock
    /// (<see cref="BattleState.Clock"/>), which runs only while the timeline runs, so recharge is deterministic and never
    /// moves while the game is paused, a menu is open or the player is looking or aiming.
    /// </summary>
    public static class LifeRules
    {
        /// <summary>Do the Life rules apply (the team bar is off)?</summary>
        public static bool On => !BattleConfig.AbilityCurrencyEnabled;

        /// <summary>The power tier P: the ability's <see cref="AbilityDef.AbilityCurrencyCost"/>, 0 reading as 1, clamped 1-3.</summary>
        public static int Tier(AbilityDef a) => Math.Max(1, Math.Min(3, a?.AbilityCurrencyCost ?? 1));

        /// <summary>Decision 1: the row's <see cref="AbilityDef.RechargeSeconds"/>, else base + per-tier x P rounded to 5 s; a
        /// spell reads the <c>SpellRecharge*</c> dials (GG-T3668), a skill the <c>SkillRecharge*</c> ones.</summary>
        public static float RechargeSeconds(AbilityDef a)
        {
            if (a == null) return 0f;
            if (a.RechargeSeconds > 0f) return a.RechargeSeconds;
            float s = a.Kind == AbilityKind.Spell
                ? BattleConfig.SpellRechargeBase + BattleConfig.SpellRechargePerTier * Tier(a)
                : BattleConfig.SkillRechargeBase + BattleConfig.SkillRechargePerTier * Tier(a);
            return Math.Max(5f, (float)Math.Round(s / 5f) * 5f);
        }

        /// <summary>Clock ticks a full recharge takes (at least 1).</summary>
        public static int RechargeTicks(AbilityDef a) =>
            Math.Max(1, (int)Math.Round(RechargeSeconds(a) * BattleConfig.TicksPerSecond));

        /// <summary>Does <paramref name="a"/> recharge: a Skill, or a Spell (GG-T3668: its recharge comes on top of its Life
        /// cost), not an item's synthesized ability?</summary>
        public static bool Recharges(AbilityDef a) => On && a != null && (a.Kind == AbilityKind.Skill || a.Kind == AbilityKind.Spell);

        /// <summary>The ticks of charge <paramref name="u"/> holds for <paramref name="a"/>; one it has not charged yet starts
        /// at <see cref="BattleConfig.SkillStartCharge"/> of a full recharge.</summary>
        public static int ChargeTicks(Unit u, AbilityDef a)
        {
            if (u == null || a == null) return 0;
            return u.SkillCharge.TryGetValue(a.Id, out var t) ? t : StartTicks(u, a);
        }

        /// <summary>The charge a skill starts a battle with.</summary>
        public static int StartTicks(AbilityDef a) =>
            Math.Max(0, Math.Min(RechargeTicks(a), (int)Math.Round(RechargeTicks(a) * (double)BattleConfig.SkillStartCharge)));

        /// <summary>The charge <paramref name="u"/> starts a battle with: a foe's telegraphed charge at
        /// <see cref="BattleConfig.FoeChargeStart"/> (GG-T3723), anything else at <see cref="StartTicks(AbilityDef)"/>.</summary>
        public static int StartTicks(Unit u, AbilityDef a) =>
            u != null && u.Team == Team.Enemy && u.Def?.ChargeAbility == a.Id
                ? Math.Max(0, Math.Min(RechargeTicks(a), (int)Math.Round(RechargeTicks(a) * (double)BattleConfig.FoeChargeStart)))
                : StartTicks(a);

        /// <summary>0..1, how far <paramref name="u"/>'s recharge of <paramref name="a"/> has come (1 = ready). For the HUD.</summary>
        public static float RechargeFraction(Unit u, AbilityDef a) =>
            a == null ? 0f : Math.Min(1f, ChargeTicks(u, a) / (float)RechargeTicks(a));

        /// <summary>Is the skill charged (one charge at most)?</summary>
        public static bool Charged(Unit u, AbilityDef a) => ChargeTicks(u, a) >= RechargeTicks(a);

        /// <summary>Seconds of battle time until the skill is ready (0 when it is).</summary>
        public static float SecondsUntilReady(Unit u, AbilityDef a) =>
            a == null ? 0f : Math.Max(0, RechargeTicks(a) - ChargeTicks(u, a)) / (float)BattleConfig.TicksPerSecond;

        /// <summary>A use empties the charge and, for a hero, counts against its battle's cast ceiling (GG-T3672).</summary>
        public static void Spend(Unit u, AbilityDef a)
        {
            if (u == null || a == null) return;
            u.SkillCharge[a.Id] = 0;
            if (u.IsHero) u.AbilityCasts++;
        }

        /// <summary>GG-T3672: has hero <paramref name="u"/> used its <see cref="BattleConfig.HeroCastsPerBattle"/> skills plus
        /// spells this battle? Never for a foe, never while the ceiling is 0, and never for the last hero standing: a lone hero
        /// cannot pincer, so its bar is its only damage and the battle must close (BIBLE 22.10, <see cref="EnemyPlanner.LoneHero"/>; GG-T3678).</summary>
        public static bool CastsSpent(BattleState s, Unit u) =>
            On && u != null && u.IsHero && BattleConfig.HeroCastsPerBattle > 0 && u.AbilityCasts >= BattleConfig.HeroCastsPerBattle
            && !EnemyPlanner.LoneHero(s);

        /// <summary>Starts tracking <paramref name="a"/> on <paramref name="u"/> at its start charge (no-op once tracked).</summary>
        public static void Track(Unit u, AbilityDef a)
        {
            if (u != null && Recharges(a) && !u.SkillCharge.ContainsKey(a.Id)) u.SkillCharge[a.Id] = StartTicks(u, a);
        }

        /// <summary>One clock tick of recharge for every skill <paramref name="u"/> tracks (a downed unit's charge holds).</summary>
        public static void TickRecharge(BattleState s, Unit u)
        {
            if (u == null || !u.Alive || u.SkillCharge.Count == 0 || s.Content == null) return;
            foreach (var id in new System.Collections.Generic.List<string>(u.SkillCharge.Keys))
            {
                var a = s.Content.TryAbility(id);
                int full = a == null ? 1 : RechargeTicks(a);
                if (u.SkillCharge[id] < full) u.SkillCharge[id]++;
            }
        }

        /// <summary>Decision 2: share of max Life a spell costs: its row's <see cref="AbilityDef.LifeCost"/>, else base + per-tier x P.</summary>
        public static float LifeCostShare(AbilityDef a) =>
            a == null ? 0f : a.LifeCost > 0f ? a.LifeCost : BattleConfig.SpellLifeBase + BattleConfig.SpellLifePerTier * Tier(a);

        /// <summary>Is <paramref name="a"/> a spell paid in Life?</summary>
        public static bool CostsLife(AbilityDef a) => On && a != null && a.Kind == AbilityKind.Spell;

        /// <summary>The Life <paramref name="caster"/> pays to cast <paramref name="a"/>: max(1, ceil(MaxHp x share)); 0 for anything but a spell.</summary>
        public static int LifeCostHp(AbilityDef a, Unit caster)
        {
            if (!CostsLife(a) || caster == null) return 0;
            return Math.Max(1, (int)Math.Ceiling(caster.MaxHp * (double)LifeCostShare(a) - 1e-6));
        }

        /// <summary>The spell can be paid: its cost is less than current Life, so it never brings its caster to 0.</summary>
        public static bool CanPayLife(AbilityDef a, Unit caster) => caster != null && LifeCostHp(a, caster) < caster.Hp;

        /// <summary>Decision 3: Life a landed pincer blow gives its attacker (at least 1).</summary>
        public static int StrikeLife(Unit attacker) =>
            attacker == null ? 0 : Math.Max(1, (int)Math.Round(attacker.MaxHp * (double)BattleConfig.LifeOnStrike));

        /// <summary>Decision 3: Life a unit hit for <paramref name="lost"/> regains.</summary>
        public static int HitTakenLife(int lost) => lost <= 0 ? 0 : (int)Math.Floor(lost * (double)BattleConfig.LifeOnHitTaken);

        /// <summary>Decision 5: Life Focus draws, never past <see cref="BattleConfig.FocusLifeCeiling"/> of max.</summary>
        public static int FocusLife(Unit u)
        {
            if (u == null || !u.Alive) return 0;
            int ceiling = (int)Math.Floor(u.MaxHp * (double)BattleConfig.FocusLifeCeiling);
            int gain = Math.Max(1, (int)Math.Round(u.MaxHp * (double)BattleConfig.FocusLifeShare));
            return Math.Max(0, Math.Min(gain, ceiling - u.Hp));
        }

        /// <summary>GG-T3744: the share of max Life gear with <paramref name="hundreds"/> x 100 points heals as the battle starts.</summary>
        public static float StartGearShare(int hundreds) => Math.Max(0, hundreds) * BattleConfig.StartGearLifePer100;

        /// <summary>Decision 3: Life a passive's mana charge of <paramref name="amount"/> points becomes (N/400 of max, at least 1).</summary>
        public static int PassiveLife(Unit u, float amount) =>
            u == null || !(amount > 0f) ? 0 : Math.Max(1, (int)Math.Round(u.MaxHp * (double)amount / BattleConfig.PassiveChargeLifeDivisor));

        /// <summary>The share of max Life <paramref name="points"/> of charge are worth, for the text that states it.</summary>
        public static float ChargeShare(float points) => Math.Max(0f, points) / BattleConfig.PassiveChargeLifeDivisor;

        /// <summary>The points an <see cref="SupportEffect.AbilityCurrency"/> support of <paramref name="magnitude"/> gives.</summary>
        public static int SupportPoints(float magnitude) => Math.Max(1, (int)Math.Round(magnitude * BattleConfig.SupportAbilityCurrencyFactor));

        /// <summary>GG-T3722: does an earned charge of this reason pay its hero Life? Not a pincer (<see cref="StrikeLife"/>) or
        /// Focus (<see cref="FocusLife"/>), which pay Life their own way, and not a skill's strike or idle regen, which nothing caps.</summary>
        public static bool ChargePaysLife(string reason)
        {
            switch (reason)
            {
                case "kill": case "critical": case "clutch": case "amplifier": case "shard combo": case "shard trickle": case "support":
                case TurnRules.StaggerReason: return true;
                default: return false;
            }
        }

        /// <summary>GG-T3654: Life a foe's siphon of <paramref name="orbs"/> draws from <paramref name="u"/>
        /// (<see cref="BattleConfig.SiphonLifeShare"/> of max per orb, at least 1).</summary>
        public static int SiphonLife(Unit u, int orbs) =>
            u == null || orbs <= 0 ? 0 : Math.Max(1, (int)Math.Round(u.MaxHp * (double)BattleConfig.SiphonLifeShare * orbs));

        /// <summary>Decision 3, no farming: the most Life a spell that cost <paramref name="cost"/> may return to its own party.</summary>
        public static int RestoreCap(int cost) => Math.Max(0, (int)Math.Floor(cost * (double)BattleConfig.SpellRestoreShare));
    }
}
